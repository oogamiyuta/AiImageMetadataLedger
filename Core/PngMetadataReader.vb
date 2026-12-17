Imports System.Collections.Generic
Imports System.IO
Imports System.IO.Compression
Imports System.Text

''' <summary>
''' PNGチャンクを自前解析してテキスト系メタデータを読み取る(外部ライブラリ不使用)。
''' tEXt / zTXt / iTXt / eXIf に対応。元ファイルは読み取り専用で開く。
''' </summary>
Public Module PngMetadataReader

    Public Class PngResult
        Public Property Width As Integer
        Public Property Height As Integer
        ''' <summary>キーワード -> テキスト(parameters, prompt, workflow, Comment, Description, Source, XML:com.adobe.xmp 等)</summary>
        Public Property TextChunks As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Public Property ExifTexts As New List(Of String)()
    End Class

    Public Function Read(path As String) As PngResult
        Dim result As New PngResult()
        Using fs As New FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Dim sig(7) As Byte
            If fs.Read(sig, 0, 8) < 8 Then Return result
            Dim expected = New Byte() {137, 80, 78, 71, 13, 10, 26, 10}
            For i = 0 To 7
                If sig(i) <> expected(i) Then Return result
            Next
            Dim header(7) As Byte
            While fs.Read(header, 0, 8) = 8
                Dim length = ReadBE32(header, 0)
                Dim chunkType = Encoding.ASCII.GetString(header, 4, 4)
                If length < 0 OrElse length > 268435456 Then Exit While
                If chunkType = "IHDR" AndAlso length >= 8 Then
                    Dim data = ReadExact(fs, length)
                    result.Width = ReadBE32(data, 0)
                    result.Height = ReadBE32(data, 4)
                    SkipExact(fs, 4) ' CRC
                ElseIf chunkType = "tEXt" OrElse chunkType = "zTXt" OrElse chunkType = "iTXt" Then
                    Dim data = ReadExact(fs, length)
                    SkipExact(fs, 4)
                    ParseTextChunk(chunkType, data, result)
                ElseIf chunkType = "eXIf" Then
                    Dim data = ReadExact(fs, length)
                    SkipExact(fs, 4)
                    result.ExifTexts.AddRange(ExifParser.ExtractTexts(data, 0))
                Else
                    SkipExact(fs, CLng(length) + 4)
                End If
                If chunkType = "IEND" Then Exit While
            End While
        End Using
        Return result
    End Function

    Private Sub ParseTextChunk(chunkType As String, data As Byte(), result As PngResult)
        Try
            Dim nul = Array.IndexOf(data, CByte(0))
            If nul <= 0 Then Return
            Dim keyword = Encoding.ASCII.GetString(data, 0, nul)
            Dim text As String = ""
            Select Case chunkType
                Case "tEXt"
                    text = DecodeText(data, nul + 1, data.Length - nul - 1)
                Case "zTXt"
                    If data.Length < nul + 2 Then Return
                    text = Inflate(data, nul + 2, data.Length - nul - 2)
                Case "iTXt"
                    ' keyword\0 compressionFlag(1) compressionMethod(1) language\0 translated\0 text(UTF-8)
                    If data.Length < nul + 3 Then Return
                    Dim compressed = data(nul + 1) <> 0
                    Dim pos = nul + 3
                    Dim langEnd = Array.IndexOf(data, CByte(0), pos)
                    If langEnd < 0 Then Return
                    Dim transEnd = Array.IndexOf(data, CByte(0), langEnd + 1)
                    If transEnd < 0 Then Return
                    pos = transEnd + 1
                    If compressed Then
                        text = Inflate(data, pos, data.Length - pos)
                    Else
                        text = Encoding.UTF8.GetString(data, pos, data.Length - pos)
                    End If
            End Select
            If text <> "" Then result.TextChunks(keyword) = text.TrimEnd(ChrW(0))
        Catch
            ' 壊れたチャンクは読み飛ばす
        End Try
    End Sub

    Friend Function Inflate(data As Byte(), offset As Integer, count As Integer) As String
        Using ms As New MemoryStream(data, offset, count)
            Using zs As New ZLibStream(ms, CompressionMode.Decompress)
                Using outMs As New MemoryStream()
                    zs.CopyTo(outMs)
                    Return Encoding.UTF8.GetString(outMs.ToArray())
                End Using
            End Using
        End Using
    End Function

    Friend Function DecodeText(data As Byte(), offset As Integer, count As Integer) As String
        ' A1111等はUTF-8で書くことが多い。UTF-8として不正ならLatin1として読む。
        Try
            Dim strict As New UTF8Encoding(False, True)
            Return strict.GetString(data, offset, count)
        Catch
            Return Encoding.Latin1.GetString(data, offset, count)
        End Try
    End Function

    Friend Function ReadBE32(data As Byte(), offset As Integer) As Integer
        Return (CInt(data(offset)) << 24) Or (CInt(data(offset + 1)) << 16) Or
               (CInt(data(offset + 2)) << 8) Or CInt(data(offset + 3))
    End Function

    Private Function ReadExact(fs As FileStream, count As Integer) As Byte()
        Dim buf(count - 1) As Byte
        Dim readTotal = 0
        While readTotal < count
            Dim n = fs.Read(buf, readTotal, count - readTotal)
            If n <= 0 Then Exit While
            readTotal += n
        End While
        If readTotal < count Then Array.Resize(buf, readTotal)
        Return buf
    End Function

    Private Sub SkipExact(fs As FileStream, count As Long)
        If count <= 0 Then Return
        If fs.CanSeek Then
            fs.Seek(count, SeekOrigin.Current)
        Else
            Dim buf(8191) As Byte
            Dim remain = count
            While remain > 0
                Dim n = fs.Read(buf, 0, CInt(Math.Min(remain, buf.Length)))
                If n <= 0 Then Exit While
                remain -= n
            End While
        End If
    End Sub
End Module
