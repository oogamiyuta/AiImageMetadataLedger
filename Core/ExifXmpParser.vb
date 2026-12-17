Imports System.Collections.Generic
Imports System.Text
Imports System.Text.RegularExpressions

''' <summary>EXIF(TIFF)から説明文系タグを取り出す自前パーサー。</summary>
Public Module ExifParser

    ''' <summary>TIFFデータ(dataのoffset位置から)内の ImageDescription / XPComment / UserComment / XMLPacket を返す。</summary>
    Public Function ExtractTexts(data As Byte(), offset As Integer) As List(Of String)
        Dim texts As New List(Of String)()
        Try
            If data Is Nothing OrElse data.Length < offset + 8 Then Return texts
            Dim littleEndian As Boolean
            If data(offset) = AscW("I"c) AndAlso data(offset + 1) = AscW("I"c) Then
                littleEndian = True
            ElseIf data(offset) = AscW("M"c) AndAlso data(offset + 1) = AscW("M"c) Then
                littleEndian = False
            Else
                Return texts
            End If
            Dim ifd0 = offset + CInt(Read32(data, offset + 4, littleEndian))
            Dim exifIfd = ParseIfd(data, offset, ifd0, littleEndian, texts)
            If exifIfd > 0 Then ParseIfd(data, offset, exifIfd, littleEndian, texts)
        Catch
            ' 壊れたEXIFは無視
        End Try
        Return texts
    End Function

    ''' <returns>ExifIFDの絶対位置(無ければ0)</returns>
    Private Function ParseIfd(data As Byte(), tiffStart As Integer, ifdPos As Integer,
                              littleEndian As Boolean, texts As List(Of String)) As Integer
        Dim exifIfdPos = 0
        If ifdPos < 0 OrElse ifdPos + 2 > data.Length Then Return 0
        Dim count = Read16(data, ifdPos, littleEndian)
        For i = 0 To count - 1
            Dim entryPos = ifdPos + 2 + i * 12
            If entryPos + 12 > data.Length Then Exit For
            Dim tag = Read16(data, entryPos, littleEndian)
            Dim typeId = Read16(data, entryPos + 2, littleEndian)
            Dim num = Read32(data, entryPos + 4, littleEndian)
            Dim byteCount = CLng(num) * TypeSize(typeId)
            Dim valuePos As Integer
            If byteCount <= 4 Then
                valuePos = entryPos + 8
            Else
                valuePos = tiffStart + CInt(Read32(data, entryPos + 8, littleEndian))
            End If
            If valuePos < 0 OrElse valuePos >= data.Length Then Continue For
            Dim avail = CInt(Math.Min(byteCount, data.Length - valuePos))
            Select Case tag
                Case &H8769 ' ExifIFD pointer
                    exifIfdPos = tiffStart + CInt(Read32(data, entryPos + 8, littleEndian))
                Case &H10E, &H2BC ' ImageDescription / XMLPacket(XMP)
                    Dim t = PngMetadataReader.DecodeText(data, valuePos, avail).TrimEnd(ChrW(0), " "c)
                    If t.Trim() <> "" Then texts.Add(t)
                Case &H9C9C ' XPComment (UCS-2LE)
                    Dim t = Encoding.Unicode.GetString(data, valuePos, avail).TrimEnd(ChrW(0))
                    If t.Trim() <> "" Then texts.Add(t)
                Case &H9286 ' UserComment
                    Dim t = DecodeUserComment(data, valuePos, avail)
                    If t.Trim() <> "" Then texts.Add(t)
            End Select
        Next
        Return exifIfdPos
    End Function

    Private Function DecodeUserComment(data As Byte(), pos As Integer, count As Integer) As String
        If count > 8 Then
            Dim prefix = Encoding.ASCII.GetString(data, pos, 8)
            If prefix.StartsWith("UNICODE") Then
                ' UNICODE\0 の後はUCS-2(BEが多い。BOMで判定)
                Dim start = pos + 8
                Dim len = count - 8
                If len >= 2 AndAlso data(start) = &HFF AndAlso data(start + 1) = &HFE Then
                    Return Encoding.Unicode.GetString(data, start + 2, len - 2).TrimEnd(ChrW(0))
                ElseIf len >= 2 AndAlso data(start) = &HFE AndAlso data(start + 1) = &HFF Then
                    Return Encoding.BigEndianUnicode.GetString(data, start + 2, len - 2).TrimEnd(ChrW(0))
                End If
                Return Encoding.BigEndianUnicode.GetString(data, start, len).TrimEnd(ChrW(0))
            ElseIf prefix.StartsWith("ASCII") Then
                Return PngMetadataReader.DecodeText(data, pos + 8, count - 8).TrimEnd(ChrW(0))
            End If
        End If
        Return PngMetadataReader.DecodeText(data, pos, count).TrimEnd(ChrW(0))
    End Function

    Private Function TypeSize(typeId As Integer) As Integer
        Select Case typeId
            Case 1, 2, 6, 7 : Return 1
            Case 3, 8 : Return 2
            Case 4, 9, 11 : Return 4
            Case 5, 10, 12 : Return 8
            Case Else : Return 1
        End Select
    End Function

    Private Function Read16(data As Byte(), pos As Integer, littleEndian As Boolean) As Integer
        If littleEndian Then Return data(pos) Or (CInt(data(pos + 1)) << 8)
        Return (CInt(data(pos)) << 8) Or data(pos + 1)
    End Function

    Private Function Read32(data As Byte(), pos As Integer, littleEndian As Boolean) As UInteger
        If littleEndian Then
            Return CUInt(data(pos)) Or (CUInt(data(pos + 1)) << 8) Or
                   (CUInt(data(pos + 2)) << 16) Or (CUInt(data(pos + 3)) << 24)
        End If
        Return (CUInt(data(pos)) << 24) Or (CUInt(data(pos + 1)) << 16) Or
               (CUInt(data(pos + 2)) << 8) Or CUInt(data(pos + 3))
    End Function
End Module

''' <summary>XMPパケットから読めるテキストを取り出す。</summary>
Public Module XmpParser
    Public Function ExtractText(xmp As String) As String
        If String.IsNullOrWhiteSpace(xmp) Then Return ""
        Dim lines As New List(Of String)()
        ' rdf:li や dc:description 等の要素テキスト
        For Each m As Match In Regex.Matches(xmp, ">([^<>]{2,})<")
            Dim t = System.Net.WebUtility.HtmlDecode(m.Groups(1).Value).Trim()
            If t <> "" AndAlso Not lines.Contains(t) Then lines.Add(t)
        Next
        ' 属性値(生成パラメータが入ることがある)
        For Each m As Match In Regex.Matches(xmp, "(?:parameters|prompt|description|UserComment)\s*=\s*""([^""]{2,})""",
                                              RegexOptions.IgnoreCase)
            Dim t = System.Net.WebUtility.HtmlDecode(m.Groups(1).Value).Trim()
            If t <> "" AndAlso Not lines.Contains(t) Then lines.Add(t)
        Next
        Return String.Join(vbLf, lines)
    End Function
End Module
