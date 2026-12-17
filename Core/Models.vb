Imports System.Collections.Generic
Imports System.Text

''' <summary>画像1件分のメタデータ。元画像は読み取りのみで、変更は一切しない。</summary>
Public Class ImageMetadataEntry
    Public Property FilePath As String = ""
    Public Property FileName As String = ""
    Public Property Extension As String = ""
    Public Property FileSize As Long
    Public Property ModifiedUtc As DateTime
    Public Property Width As Integer
    Public Property Height As Integer
    ''' <summary>Stable Diffusion / ComfyUI / NovelAI形式 / EXIF・XMP / メタデータなし 等</summary>
    Public Property SourceKind As String = "メタデータなし"
    Public Property Prompt As String = ""
    Public Property NegativePrompt As String = ""
    Public Property Seed As String = ""
    Public Property Model As String = ""
    Public Property Sampler As String = ""
    Public Property Steps As String = ""
    Public Property CfgScale As String = ""
    Public Property SizeText As String = ""
    ''' <summary>その他の項目(モデルハッシュ、VAE、Clip skip等)</summary>
    Public Property ExtraFields As New Dictionary(Of String, String)()
    ''' <summary>読み取った生メタデータ全文(検索・詳細表示用)</summary>
    Public Property RawText As String = ""
    ''' <summary>有料版の台帳保存時に記録するファイルのSHA-256(無料版では空)</summary>
    Public Property FileHash As String = ""

    Public ReadOnly Property DimensionText As String
        Get
            If Width > 0 AndAlso Height > 0 Then Return Width.ToString() & "x" & Height.ToString()
            Return SizeText
        End Get
    End Property

    Public Function SearchText() As String
        Dim sb As New StringBuilder()
        sb.AppendLine(FileName)
        sb.AppendLine(SourceKind)
        sb.AppendLine(Prompt)
        sb.AppendLine(NegativePrompt)
        sb.AppendLine(Seed)
        sb.AppendLine(Model)
        sb.AppendLine(Sampler)
        For Each kv In ExtraFields
            sb.AppendLine(kv.Key & ": " & kv.Value)
        Next
        sb.AppendLine(RawText)
        Return sb.ToString()
    End Function

    Public Function DetailText() As String
        Dim sb As New StringBuilder()
        sb.AppendLine("ファイル名: " & FileName)
        sb.AppendLine("種別: " & SourceKind)
        If DimensionText <> "" Then sb.AppendLine("画像サイズ: " & DimensionText)
        If Model <> "" Then sb.AppendLine("モデル: " & Model)
        If Seed <> "" Then sb.AppendLine("シード: " & Seed)
        If Sampler <> "" Then sb.AppendLine("サンプラー: " & Sampler)
        If Steps <> "" Then sb.AppendLine("Steps: " & Steps)
        If CfgScale <> "" Then sb.AppendLine("CFG scale: " & CfgScale)
        For Each kv In ExtraFields
            sb.AppendLine(kv.Key & ": " & kv.Value)
        Next
        sb.AppendLine()
        sb.AppendLine("【プロンプト】")
        sb.AppendLine(If(Prompt = "", "(なし)", Prompt))
        sb.AppendLine()
        sb.AppendLine("【ネガティブプロンプト】")
        sb.AppendLine(If(NegativePrompt = "", "(なし)", NegativePrompt))
        If RawText <> "" Then
            sb.AppendLine()
            sb.AppendLine("【生メタデータ】")
            sb.AppendLine(RawText)
        End If
        Return sb.ToString()
    End Function
End Class
