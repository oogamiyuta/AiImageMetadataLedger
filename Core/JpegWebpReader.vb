Imports System.Collections.Generic
Imports System.IO
Imports System.Text

''' <summary>JPEG(APP1 EXIF/XMP・COM・SOF)とWebP(EXIF/XMP チャンク)の自前読み取り。</summary>
Public Module JpegWebpReader

    Public Class ContainerResult
        Public Property Width As Integer
        Public Property Height As Integer
        Public Property Texts As New List(Of String)()
        Public Property XmpText As String = ""
    End Class

    Public Function ReadJpeg(path As String) As ContainerResult
        Dim result As New ContainerResult()
        Dim data = ReadHead(path, 4 * 1024 * 1024)
        If data.Length < 4 OrElse data(0) <> &HFF OrElse data(1) <> &HD8 Then Return result
        Dim pos = 2
        While pos + 4 <= data.Length
            If data(pos) <> &HFF Then Exit While
            Dim marker = data(pos + 1)
            If marker = &HDA OrElse marker = &HD9 Then Exit While ' SOS / EOI
            If marker >= &HD0 AndAlso marker <= &HD7 Then
                pos += 2
                Continue While
            End If
            Dim segLen = (CInt(data(pos + 2)) << 8) Or data(pos + 3)
            If segLen < 2 OrElse pos + 2 + segLen > data.Length + 2 Then Exit While
            Dim segStart = pos + 4
            Dim segDataLen = Math.Min(segLen - 2, data.Length - segStart)
            Select Case marker
                Case &HE1 ' APP1
                    If segDataLen > 6 AndAlso Encoding.ASCII.GetString(data, segStart, 6) = "Exif" & ChrW(0) & ChrW(0) Then
                        Dim exifData(segDataLen - 7) As Byte
                        Array.Copy(data, segStart + 6, exifData, 0, segDataLen - 6)
                        result.Texts.AddRange(ExifParser.ExtractTexts(exifData, 0))
                    ElseIf segDataLen > 29 AndAlso
                           Encoding.ASCII.GetString(data, segStart, 29) = "http://ns.adobe.com/xap/1.0/" & ChrW(0) Then
                        Dim xmp = Encoding.UTF8.GetString(data, segStart + 29, segDataLen - 29)
                        result.XmpText = XmpParser.ExtractText(xmp)
                    End If
                Case &HFE ' COM
                    Dim t = PngMetadataReader.DecodeText(data, segStart, segDataLen).TrimEnd(ChrW(0))
                    If t.Trim() <> "" Then result.Texts.Add(t)
                Case &HC0, &HC1, &HC2 ' SOF0/1/2
                    If segDataLen >= 5 Then
                        result.Height = (CInt(data(segStart + 1)) << 8) Or data(segStart + 2)
                        result.Width = (CInt(data(segStart + 3)) << 8) Or data(segStart + 4)
                    End If
            End Select
            pos += 2 + segLen
        End While
        Return result
    End Function

    Public Function ReadWebp(path As String) As ContainerResult
        Dim result As New ContainerResult()
        Dim data = ReadHead(path, 8 * 1024 * 1024)
        If data.Length < 12 Then Return result
        If Encoding.ASCII.GetString(data, 0, 4) <> "RIFF" OrElse
           Encoding.ASCII.GetString(data, 8, 4) <> "WEBP" Then Return result
        Dim pos = 12
        While pos + 8 <= data.Length
            Dim chunkType = Encoding.ASCII.GetString(data, pos, 4)
            Dim size = BitConverter.ToInt32(data, pos + 4)
            If size < 0 Then Exit While
            Dim chunkStart = pos + 8
            Dim avail = Math.Min(size, data.Length - chunkStart)
            If avail < 0 Then Exit While
            Select Case chunkType
                Case "EXIF"
                    Dim exifData(avail - 1) As Byte
                    Array.Copy(data, chunkStart, exifData, 0, avail)
                    result.Texts.AddRange(ExifParser.ExtractTexts(exifData, 0))
                Case "XMP "
                    Dim xmp = Encoding.UTF8.GetString(data, chunkStart, avail)
                    result.XmpText = XmpParser.ExtractText(xmp)
                Case "VP8X"
                    If avail >= 10 Then
                        result.Width = 1 + (data(chunkStart + 4) Or (CInt(data(chunkStart + 5)) << 8) Or (CInt(data(chunkStart + 6)) << 16))
                        result.Height = 1 + (data(chunkStart + 7) Or (CInt(data(chunkStart + 8)) << 8) Or (CInt(data(chunkStart + 9)) << 16))
                    End If
            End Select
            pos = chunkStart + size + (size Mod 2)
        End While
        Return result
    End Function

    Private Function ReadHead(path As String, maxBytes As Integer) As Byte()
        Using fs As New FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Dim len = CInt(Math.Min(fs.Length, maxBytes))
            Dim buf(len - 1) As Byte
            Dim readTotal = 0
            While readTotal < len
                Dim n = fs.Read(buf, readTotal, len - readTotal)
                If n <= 0 Then Exit While
                readTotal += n
            End While
            If readTotal < len Then Array.Resize(buf, readTotal)
            Return buf
        End Using
    End Function
End Module
