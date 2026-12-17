Imports System.Collections.Generic
Imports System.IO
Imports System.IO.Compression
Imports System.Text

''' <summary>
''' selftest・画面確認用のダミー画像生成(実在のプロンプトや個人情報は含めない)。
''' PNGは最小構成(IHDR + tEXt/iTXt/zTXt + IDAT + IEND)を自前で組み立てる。
''' </summary>
Public Module DummyImageFactory

    Public Const SdPrompt As String = "a cat sitting on a chair, sample illustration, soft light"
    Public Const SdNegative As String = "blurry, low quality, sample negative"
    Public Const SdSeed As String = "123456789"
    Public Const SdModel As String = "sample-model-v1.safetensors"
    Public Const ComfyPrompt As String = "a robot drinking tea, sample comfy prompt"
    Public Const ComfyNegative As String = "dark, sample comfy negative"
    Public Const ComfySeed As String = "987654321"
    Public Const ComfyModel As String = "sample-comfy-model.safetensors"

    Public Function SdParametersText() As String
        Return SdPrompt & vbLf &
               "Negative prompt: " & SdNegative & vbLf &
               "Steps: 28, Sampler: DPM++ 2M Karras, CFG scale: 7.5, Seed: " & SdSeed &
               ", Size: 832x1216, Model hash: abcdef0123, Model: " & SdModel & ", Clip skip: 2, Version: v1.10.0"
    End Function

    Public Function ComfyPromptJson() As String
        Return "{" &
            """3"":{""class_type"":""KSampler"",""inputs"":{""seed"":" & ComfySeed &
            ",""steps"":30,""cfg"":8.0,""sampler_name"":""euler"",""scheduler"":""normal""}}," &
            """4"":{""class_type"":""CheckpointLoaderSimple"",""inputs"":{""ckpt_name"":""" & ComfyModel & """}}," &
            """6"":{""class_type"":""CLIPTextEncode"",""inputs"":{""text"":""" & ComfyPrompt &
            """},""_meta"":{""title"":""CLIP Text Encode (Positive)""}}," &
            """7"":{""class_type"":""CLIPTextEncode"",""inputs"":{""text"":""" & ComfyNegative &
            """},""_meta"":{""title"":""CLIP Text Encode (Negative)""}}," &
            """5"":{""class_type"":""EmptyLatentImage"",""inputs"":{""width"":1024,""height"":1024}}" &
            "}"
    End Function

    ''' <summary>ダミー画像一式をフォルダへ作り、ファイルパス一覧を返す。</summary>
    Public Function CreateDummySet(folder As String) As List(Of String)
        Directory.CreateDirectory(folder)
        Dim files As New List(Of String)()

        Dim sdPng = Path.Combine(folder, "sample_sd.png")
        WritePng(sdPng, 832, 1216, New List(Of Tuple(Of String, String, String)) From {
            Tuple.Create("tEXt", "parameters", SdParametersText())})
        files.Add(sdPng)

        Dim comfyPng = Path.Combine(folder, "sample_comfy.png")
        WritePng(comfyPng, 1024, 1024, New List(Of Tuple(Of String, String, String)) From {
            Tuple.Create("tEXt", "prompt", ComfyPromptJson()),
            Tuple.Create("zTXt", "workflow", "{""nodes"":[]}")})
        files.Add(comfyPng)

        Dim xmpPng = Path.Combine(folder, "sample_xmp.png")
        Dim xmp = "<x:xmpmeta xmlns:x=""adobe:ns:meta/""><rdf:RDF " &
                  "xmlns:rdf=""http://www.w3.org/1999/02/22-rdf-syntax-ns#"">" &
                  "<rdf:Description xmlns:dc=""http://purl.org/dc/elements/1.1/"">" &
                  "<dc:description><rdf:Alt><rdf:li xml:lang=""x-default"">" &
                  "a sample xmp description prompt</rdf:li></rdf:Alt></dc:description>" &
                  "</rdf:Description></rdf:RDF></x:xmpmeta>"
        WritePng(xmpPng, 512, 512, New List(Of Tuple(Of String, String, String)) From {
            Tuple.Create("iTXt", "XML:com.adobe.xmp", xmp)})
        files.Add(xmpPng)

        Dim plainPng = Path.Combine(folder, "sample_plain.png")
        WritePng(plainPng, 256, 256, New List(Of Tuple(Of String, String, String))())
        files.Add(plainPng)

        Dim jpg = Path.Combine(folder, "sample_exif.jpg")
        WriteJpegWithXmp(jpg, "a sample jpeg xmp prompt")
        files.Add(jpg)

        Return files
    End Function

    ''' <summary>textChunks: (チャンク種別, キーワード, テキスト) の一覧。</summary>
    Public Sub WritePng(path As String, width As Integer, height As Integer,
                        textChunks As List(Of Tuple(Of String, String, String)))
        Using fs As New FileStream(path, FileMode.Create, FileAccess.Write)
            fs.Write(New Byte() {137, 80, 78, 71, 13, 10, 26, 10}, 0, 8)
            Dim ihdr(12) As Byte
            WriteBE32(ihdr, 0, width)
            WriteBE32(ihdr, 4, height)
            ihdr(8) = 8   ' bit depth
            ihdr(9) = 2   ' color type RGB
            WriteChunk(fs, "IHDR", ihdr)
            For Each tc In textChunks
                WriteChunk(fs, tc.Item1, BuildTextChunkData(tc.Item1, tc.Item2, tc.Item3))
            Next
            ' IDAT: 1行分のダミー画素(フィルタ0 + RGB)をzlib圧縮
            Dim rawRow(width * 3) As Byte
            For i = 1 To rawRow.Length - 1
                rawRow(i) = 200
            Next
            Dim idat As Byte()
            Using ms As New MemoryStream()
                Using zs As New ZLibStream(ms, CompressionLevel.Optimal, True)
                    ' 高さ分は書かず1行のみ(メタデータ検証用ダミー。表示用ではない)
                    zs.Write(rawRow, 0, rawRow.Length)
                End Using
                idat = ms.ToArray()
            End Using
            WriteChunk(fs, "IDAT", idat)
            WriteChunk(fs, "IEND", New Byte() {})
        End Using
    End Sub

    Private Function BuildTextChunkData(chunkType As String, keyword As String, text As String) As Byte()
        Dim keyBytes = Encoding.ASCII.GetBytes(keyword)
        Dim textBytes = Encoding.UTF8.GetBytes(text)
        Using ms As New MemoryStream()
            ms.Write(keyBytes, 0, keyBytes.Length)
            ms.WriteByte(0)
            Select Case chunkType
                Case "tEXt"
                    ms.Write(textBytes, 0, textBytes.Length)
                Case "zTXt"
                    ms.WriteByte(0) ' compression method
                    Using zs As New ZLibStream(ms, CompressionLevel.Optimal, True)
                        zs.Write(textBytes, 0, textBytes.Length)
                    End Using
                Case "iTXt"
                    ms.WriteByte(0) ' compression flag
                    ms.WriteByte(0) ' compression method
                    ms.WriteByte(0) ' language terminator
                    ms.WriteByte(0) ' translated terminator
                    ms.Write(textBytes, 0, textBytes.Length)
            End Select
            Return ms.ToArray()
        End Using
    End Function

    ''' <summary>APP1(XMP)+SOF0だけの最小JPEG(メタデータ検証用ダミー)。</summary>
    Public Sub WriteJpegWithXmp(path As String, description As String)
        Dim xmp = "<x:xmpmeta xmlns:x=""adobe:ns:meta/""><rdf:RDF " &
                  "xmlns:rdf=""http://www.w3.org/1999/02/22-rdf-syntax-ns#"">" &
                  "<rdf:Description xmlns:dc=""http://purl.org/dc/elements/1.1/"">" &
                  "<dc:description><rdf:Alt><rdf:li xml:lang=""x-default"">" &
                  description & "</rdf:li></rdf:Alt></dc:description>" &
                  "</rdf:Description></rdf:RDF></x:xmpmeta>"
        Using fs As New FileStream(path, FileMode.Create, FileAccess.Write)
            fs.Write(New Byte() {&HFF, &HD8}, 0, 2) ' SOI
            Dim header = Encoding.ASCII.GetBytes("http://ns.adobe.com/xap/1.0/" & ChrW(0))
            Dim xmpBytes = Encoding.UTF8.GetBytes(xmp)
            Dim segLen = 2 + header.Length + xmpBytes.Length
            fs.Write(New Byte() {&HFF, &HE1, CByte(segLen >> 8), CByte(segLen And &HFF)}, 0, 4)
            fs.Write(header, 0, header.Length)
            fs.Write(xmpBytes, 0, xmpBytes.Length)
            ' SOF0: 640x480
            Dim sof = New Byte() {&HFF, &HC0, 0, 17, 8, 1, &HE0, 2, &H80, 3,
                                  1, &H22, 0, 2, &H11, 1, 3, &H11, 1}
            fs.Write(sof, 0, sof.Length)
            fs.Write(New Byte() {&HFF, &HD9}, 0, 2) ' EOI
        End Using
    End Sub

    Private Sub WriteChunk(fs As FileStream, chunkType As String, data As Byte())
        Dim lenBytes(3) As Byte
        WriteBE32(lenBytes, 0, data.Length)
        fs.Write(lenBytes, 0, 4)
        Dim typeBytes = Encoding.ASCII.GetBytes(chunkType)
        fs.Write(typeBytes, 0, 4)
        If data.Length > 0 Then fs.Write(data, 0, data.Length)
        Dim crcData(typeBytes.Length + data.Length - 1) As Byte
        Array.Copy(typeBytes, crcData, typeBytes.Length)
        If data.Length > 0 Then Array.Copy(data, 0, crcData, typeBytes.Length, data.Length)
        Dim crc = Crc32(crcData)
        Dim crcBytes(3) As Byte
        WriteBE32(crcBytes, 0, CInt(crc And &H7FFFFFFF))
        If (crc And &H80000000UI) <> 0 Then crcBytes(0) = CByte(crcBytes(0) Or &H80)
        fs.Write(crcBytes, 0, 4)
    End Sub

    Private Sub WriteBE32(buf As Byte(), offset As Integer, value As Integer)
        buf(offset) = CByte((value >> 24) And &HFF)
        buf(offset + 1) = CByte((value >> 16) And &HFF)
        buf(offset + 2) = CByte((value >> 8) And &HFF)
        buf(offset + 3) = CByte(value And &HFF)
    End Sub

    Private ReadOnly CrcTable As UInteger() = BuildCrcTable()

    Private Function BuildCrcTable() As UInteger()
        Dim table(255) As UInteger
        For n = 0 To 255
            Dim c = CUInt(n)
            For k = 0 To 7
                If (c And 1UI) <> 0 Then
                    c = &HEDB88320UI Xor (c >> 1)
                Else
                    c >>= 1
                End If
            Next
            table(n) = c
        Next
        Return table
    End Function

    Private Function Crc32(data As Byte()) As UInteger
        Dim c = &HFFFFFFFFUI
        For Each b In data
            c = CrcTable(CInt((c Xor b) And &HFFUI)) Xor (c >> 8)
        Next
        Return c Xor &HFFFFFFFFUI
    End Function
End Module
