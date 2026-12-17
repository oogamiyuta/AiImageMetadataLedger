Imports System.Collections.Generic
Imports System.Text.RegularExpressions

''' <summary>
''' Stable Diffusion WebUI(A1111)形式の parameters 文字列を分解する。
''' 例: プロンプト / Negative prompt: ... / Steps: 20, Sampler: Euler a, CFG scale: 7, Seed: 123, Size: 512x768, Model: xxx
''' </summary>
Public Module SdParametersParser

    Private ReadOnly KnownKeys As String() = {
        "Steps", "Sampler", "Schedule type", "CFG scale", "Seed", "Size", "Model hash", "Model",
        "VAE hash", "VAE", "Clip skip", "ENSD", "Denoising strength", "Hires upscale",
        "Hires steps", "Hires upscaler", "Version", "Template", "Negative Template"}

    Public Function LooksLikeParameters(text As String) As Boolean
        If String.IsNullOrEmpty(text) Then Return False
        Return text.Contains("Steps:") AndAlso (text.Contains("Seed:") OrElse text.Contains("Sampler:"))
    End Function

    ''' <summary>parameters文字列をentryへ反映する。反映できたらTrue。</summary>
    Public Function Apply(text As String, entry As ImageMetadataEntry) As Boolean
        If String.IsNullOrWhiteSpace(text) Then Return False
        Dim normalized = text.Replace(vbCrLf, vbLf).Replace(vbCr, vbLf)
        Dim lines = normalized.Split(vbLf)
        Dim paramsLine = ""
        Dim paramsIndex = -1
        For i = lines.Length - 1 To 0 Step -1
            If lines(i).Contains("Steps:") Then
                paramsLine = lines(i).Trim()
                paramsIndex = i
                Exit For
            End If
        Next
        Dim bodyLines As New List(Of String)()
        For i = 0 To lines.Length - 1
            If i <> paramsIndex Then bodyLines.Add(lines(i))
        Next
        Dim promptParts As New List(Of String)()
        Dim negativeParts As New List(Of String)()
        Dim inNegative = False
        For Each line In bodyLines
            Dim trimmed = line.TrimStart()
            If trimmed.StartsWith("Negative prompt:", StringComparison.OrdinalIgnoreCase) Then
                inNegative = True
                negativeParts.Add(trimmed.Substring("Negative prompt:".Length).Trim())
            ElseIf inNegative Then
                negativeParts.Add(line)
            Else
                promptParts.Add(line)
            End If
        Next
        entry.Prompt = String.Join(vbLf, promptParts).Trim()
        entry.NegativePrompt = String.Join(vbLf, negativeParts).Trim()

        If paramsLine = "" Then Return entry.Prompt <> ""
        Dim fields = ParseParamsLine(paramsLine)
        For Each kv In fields
            Select Case kv.Key
                Case "Seed" : entry.Seed = kv.Value
                Case "Model" : entry.Model = kv.Value
                Case "Sampler" : entry.Sampler = kv.Value
                Case "Steps" : entry.Steps = kv.Value
                Case "CFG scale" : entry.CfgScale = kv.Value
                Case "Size" : entry.SizeText = kv.Value
                Case Else : entry.ExtraFields(kv.Key) = kv.Value
            End Select
        Next
        Return True
    End Function

    ''' <summary>「Key: value, Key2: value2」形式を、既知キーの位置で区切って分解する(値内のカンマに強い)。</summary>
    Public Function ParseParamsLine(line As String) As Dictionary(Of String, String)
        Dim fields As New Dictionary(Of String, String)()
        Dim hits As New List(Of Tuple(Of Integer, String))()
        For Each key In KnownKeys
            Dim m = Regex.Match(line, "(?:^|,\s*)" & Regex.Escape(key) & ":\s*")
            If m.Success Then
                Dim keyStart = line.IndexOf(key & ":", m.Index, StringComparison.Ordinal)
                hits.Add(Tuple.Create(keyStart, key))
            End If
        Next
        hits.Sort(Function(a, b) a.Item1.CompareTo(b.Item1))
        For i = 0 To hits.Count - 1
            Dim valueStart = hits(i).Item1 + hits(i).Item2.Length + 1
            Dim valueEnd = If(i + 1 < hits.Count, hits(i + 1).Item1, line.Length)
            Dim value = line.Substring(valueStart, valueEnd - valueStart).Trim()
            If value.EndsWith(",") Then value = value.Substring(0, value.Length - 1).Trim()
            fields(hits(i).Item2) = value
        Next
        Return fields
    End Function
End Module
