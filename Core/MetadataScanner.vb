Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Text

''' <summary>画像ファイル/フォルダを読み取り専用で走査してメタデータ一覧を作る。</summary>
Public Module MetadataScanner

    Public ReadOnly SupportedExtensions As String() = {".png", ".jpg", ".jpeg", ".webp"}

    Public Function IsSupported(path As String) As Boolean
        Dim ext = System.IO.Path.GetExtension(path).ToLowerInvariant()
        Return SupportedExtensions.Contains(ext)
    End Function

    Public Function ScanFolder(folder As String, recursive As Boolean) As List(Of ImageMetadataEntry)
        Dim entries As New List(Of ImageMetadataEntry)()
        If Not Directory.Exists(folder) Then Return entries
        Dim optionValue = If(recursive, SearchOption.AllDirectories, SearchOption.TopDirectoryOnly)
        Dim files As New List(Of String)()
        Try
            For Each f In Directory.EnumerateFiles(folder, "*.*", optionValue)
                If IsSupported(f) Then files.Add(f)
            Next
        Catch
            ' アクセスできないフォルダは途中までで返す
        End Try
        files.Sort(StringComparer.OrdinalIgnoreCase)
        For Each f In files
            entries.Add(ScanFile(f))
        Next
        Return entries
    End Function

    Public Function ScanFile(path As String) As ImageMetadataEntry
        Dim entry As New ImageMetadataEntry With {
            .FilePath = path,
            .FileName = System.IO.Path.GetFileName(path),
            .Extension = System.IO.Path.GetExtension(path).ToLowerInvariant()
        }
        Try
            Dim info As New FileInfo(path)
            entry.FileSize = info.Length
            entry.ModifiedUtc = info.LastWriteTimeUtc
        Catch
        End Try
        Try
            Select Case entry.Extension
                Case ".png" : ScanPng(path, entry)
                Case ".jpg", ".jpeg" : ScanContainer(JpegWebpReader.ReadJpeg(path), entry)
                Case ".webp" : ScanContainer(JpegWebpReader.ReadWebp(path), entry)
            End Select
        Catch ex As Exception
            entry.ExtraFields("読み取りエラー") = ex.Message
        End Try
        Return entry
    End Function

    Private Sub ScanPng(path As String, entry As ImageMetadataEntry)
        Dim png = PngMetadataReader.Read(path)
        entry.Width = png.Width
        entry.Height = png.Height
        Dim raw As New StringBuilder()
        For Each kv In png.TextChunks
            raw.AppendLine("[" & kv.Key & "]")
            raw.AppendLine(kv.Value)
        Next
        For Each t In png.ExifTexts
            raw.AppendLine("[EXIF]")
            raw.AppendLine(t)
        Next
        entry.RawText = raw.ToString().Trim()

        Dim value As String = Nothing
        If png.TextChunks.TryGetValue("parameters", value) AndAlso SdParametersParser.Apply(value, entry) Then
            entry.SourceKind = "Stable Diffusion"
            Return
        End If
        Dim comfyFound = False
        If png.TextChunks.TryGetValue("prompt", value) Then
            comfyFound = ComfyUiParser.ApplyPromptJson(value, entry)
        End If
        If png.TextChunks.TryGetValue("workflow", value) Then
            comfyFound = ComfyUiParser.ApplyWorkflowJson(value, entry) OrElse comfyFound
        End If
        If comfyFound Then
            entry.SourceKind = "ComfyUI"
            Return
        End If
        If png.TextChunks.TryGetValue("Comment", value) AndAlso
           ComfyUiParser.ApplyNovelAiCommentJson(value, entry) Then
            entry.SourceKind = "NovelAI形式"
            Dim src As String = Nothing
            If png.TextChunks.TryGetValue("Source", src) Then entry.Model = src
            Return
        End If
        ' Description / XMP / EXIF の汎用テキスト
        Dim generic As New List(Of String)()
        If png.TextChunks.TryGetValue("Description", value) AndAlso value.Trim() <> "" Then generic.Add(value)
        If png.TextChunks.TryGetValue("XML:com.adobe.xmp", value) Then
            Dim xmpText = XmpParser.ExtractText(value)
            If xmpText <> "" Then generic.Add(xmpText)
        End If
        generic.AddRange(png.ExifTexts)
        ApplyGenericTexts(generic, entry)
    End Sub

    Private Sub ScanContainer(container As JpegWebpReader.ContainerResult, entry As ImageMetadataEntry)
        entry.Width = container.Width
        entry.Height = container.Height
        Dim raw As New StringBuilder()
        For Each t In container.Texts
            raw.AppendLine(t)
        Next
        If container.XmpText <> "" Then raw.AppendLine(container.XmpText)
        entry.RawText = raw.ToString().Trim()
        Dim generic As New List(Of String)(container.Texts)
        If container.XmpText <> "" Then generic.Add(container.XmpText)
        ApplyGenericTexts(generic, entry)
    End Sub

    Private Sub ApplyGenericTexts(texts As List(Of String), entry As ImageMetadataEntry)
        For Each t In texts
            If SdParametersParser.LooksLikeParameters(t) AndAlso SdParametersParser.Apply(t, entry) Then
                entry.SourceKind = "Stable Diffusion"
                Return
            End If
        Next
        Dim joined = String.Join(vbLf, texts.Where(Function(t) t.Trim() <> "")).Trim()
        If joined <> "" Then
            entry.Prompt = joined
            entry.SourceKind = "EXIF・XMP"
        Else
            entry.SourceKind = "メタデータなし"
        End If
    End Sub

    ''' <summary>キーワード検索(部分一致、大文字小文字を区別しない)。空キーワードは全件。</summary>
    Public Function KeywordSearch(entries As IEnumerable(Of ImageMetadataEntry),
                                  keyword As String) As List(Of ImageMetadataEntry)
        Dim result As New List(Of ImageMetadataEntry)()
        If String.IsNullOrWhiteSpace(keyword) Then
            result.AddRange(entries)
            Return result
        End If
        Dim kw = keyword.Trim()
        For Each e In entries
            If e.SearchText().IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0 Then
                result.Add(e)
            End If
        Next
        Return result
    End Function
End Module
