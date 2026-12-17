Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Security.Cryptography
Imports System.Text

''' <summary>ダミー画像にメタデータを埋めて読み取りを検証するselftest(0=全合格)。</summary>
Public Module SelfTestRunner

    Private _passed As Integer
    Private _failed As Integer
    Private ReadOnly _lines As New List(Of String)()

    Public Function Run(outputDir As String) As Integer
        _passed = 0
        _failed = 0
        _lines.Clear()
        Directory.CreateDirectory(outputDir)
        Dim dummyDir = Path.Combine(outputDir, "dummy-images")
        Dim files = DummyImageFactory.CreateDummySet(dummyDir)

        ' 元画像が変更されないことの確認用ハッシュ
        Dim hashBefore As New Dictionary(Of String, String)()
        For Each f In files
            hashBefore(f) = Sha256Hex(f)
        Next

        Dim entries = MetadataScanner.ScanFolder(dummyDir, False)
        Check("フォルダ走査で5件", entries.Count = 5, "count=" & entries.Count.ToString())

        Dim sd = entries.FirstOrDefault(Function(e) e.FileName = "sample_sd.png")
        Check("SD画像が見つかる", sd IsNot Nothing)
        If sd IsNot Nothing Then
            Check("SD種別判定", sd.SourceKind = "Stable Diffusion", sd.SourceKind)
            Check("SDプロンプト", sd.Prompt = DummyImageFactory.SdPrompt, sd.Prompt)
            Check("SDネガティブ", sd.NegativePrompt = DummyImageFactory.SdNegative, sd.NegativePrompt)
            Check("SDシード", sd.Seed = DummyImageFactory.SdSeed, sd.Seed)
            Check("SDモデル", sd.Model = DummyImageFactory.SdModel, sd.Model)
            Check("SDサンプラー", sd.Sampler = "DPM++ 2M Karras", sd.Sampler)
            Check("SD Steps", sd.Steps = "28", sd.Steps)
            Check("SD CFG", sd.CfgScale = "7.5", sd.CfgScale)
            Check("SD画像サイズ", sd.Width = 832 AndAlso sd.Height = 1216,
                  sd.Width.ToString() & "x" & sd.Height.ToString())
            Check("SD追加項目(Model hash)", sd.ExtraFields.ContainsKey("Model hash"))
        End If

        Dim comfy = entries.FirstOrDefault(Function(e) e.FileName = "sample_comfy.png")
        Check("ComfyUI画像が見つかる", comfy IsNot Nothing)
        If comfy IsNot Nothing Then
            Check("ComfyUI種別判定", comfy.SourceKind = "ComfyUI", comfy.SourceKind)
            Check("ComfyUIプロンプト", comfy.Prompt = DummyImageFactory.ComfyPrompt, comfy.Prompt)
            Check("ComfyUIネガティブ", comfy.NegativePrompt = DummyImageFactory.ComfyNegative,
                  comfy.NegativePrompt)
            Check("ComfyUIシード", comfy.Seed = DummyImageFactory.ComfySeed, comfy.Seed)
            Check("ComfyUIモデル", comfy.Model = DummyImageFactory.ComfyModel, comfy.Model)
            Check("ComfyUIサンプラー", comfy.Sampler = "euler", comfy.Sampler)
        End If

        Dim xmp = entries.FirstOrDefault(Function(e) e.FileName = "sample_xmp.png")
        Check("XMP(iTXt)読み取り", xmp IsNot Nothing AndAlso
              xmp.Prompt.Contains("sample xmp description"),
              If(xmp Is Nothing, "(なし)", xmp.Prompt))

        Dim plain = entries.FirstOrDefault(Function(e) e.FileName = "sample_plain.png")
        Check("メタデータなし判定", plain IsNot Nothing AndAlso plain.SourceKind = "メタデータなし",
              If(plain Is Nothing, "(なし)", plain.SourceKind))

        Dim jpg = entries.FirstOrDefault(Function(e) e.FileName = "sample_exif.jpg")
        Check("JPEG XMP読み取り", jpg IsNot Nothing AndAlso
              jpg.Prompt.Contains("sample jpeg xmp prompt"),
              If(jpg Is Nothing, "(なし)", jpg.Prompt))
        Check("JPEG画像サイズ", jpg IsNot Nothing AndAlso jpg.Width = 640 AndAlso jpg.Height = 480)

        Dim hits = MetadataScanner.KeywordSearch(entries, "robot drinking")
        Check("キーワード検索ヒット", hits.Count = 1 AndAlso hits(0).FileName = "sample_comfy.png",
              "count=" & hits.Count.ToString())
        Dim noHits = MetadataScanner.KeywordSearch(entries, "no-such-keyword-xyz")
        Check("キーワード検索0件", noHits.Count = 0, "count=" & noHits.Count.ToString())
        Dim seedHits = MetadataScanner.KeywordSearch(entries, DummyImageFactory.SdSeed)
        Check("シードで検索", seedHits.Count = 1, "count=" & seedHits.Count.ToString())

        Dim unchanged = True
        For Each f In files
            If Sha256Hex(f) <> hashBefore(f) Then unchanged = False
        Next
        Check("元画像が変更されていない", unchanged)

        Dim summary = "selftest (" & Edition.EditionName & "): passed=" & _passed.ToString() &
                      " failed=" & _failed.ToString()
        _lines.Insert(0, summary)
        File.WriteAllLines(Path.Combine(outputDir, "selftest-report.txt"),
                           _lines, New UTF8Encoding(False))
        Console.WriteLine(summary)
        Return If(_failed = 0, 0, 1)
    End Function

    Private Sub Check(name As String, condition As Boolean, Optional detail As String = "")
        If condition Then
            _passed += 1
            _lines.Add("[PASS] " & name)
        Else
            _failed += 1
            _lines.Add("[FAIL] " & name & If(detail = "", "", " / " & detail))
        End If
    End Sub

    Private Function Sha256Hex(path As String) As String
        Using sha = SHA256.Create()
            Using fs As New FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
                Return Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant()
            End Using
        End Using
    End Function
End Module
