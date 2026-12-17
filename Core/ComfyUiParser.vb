Imports System.Collections.Generic
Imports System.Text.Json

''' <summary>
''' ComfyUIの prompt(JSON) / workflow(JSON) からプロンプト・シード・モデル等を取り出す。
''' System.Text.Json(.NET標準)使用、外部ライブラリなし。
''' </summary>
Public Module ComfyUiParser

    ''' <summary>prompt形式(ノードID -> class_type/inputs)をentryへ反映する。</summary>
    Public Function ApplyPromptJson(json As String, entry As ImageMetadataEntry) As Boolean
        Try
            Using doc = JsonDocument.Parse(json)
                Dim root = doc.RootElement
                If root.ValueKind <> JsonValueKind.Object Then Return False
                Dim prompts As New List(Of String)()
                Dim negatives As New List(Of String)()
                Dim found = False
                For Each nodeProp In root.EnumerateObject()
                    Dim node = nodeProp.Value
                    If node.ValueKind <> JsonValueKind.Object Then Continue For
                    Dim classType = GetString(node, "class_type")
                    Dim inputs As JsonElement
                    If Not node.TryGetProperty("inputs", inputs) OrElse
                       inputs.ValueKind <> JsonValueKind.Object Then Continue For
                    Dim title = ""
                    Dim meta As JsonElement
                    If node.TryGetProperty("_meta", meta) AndAlso meta.ValueKind = JsonValueKind.Object Then
                        title = GetString(meta, "title")
                    End If
                    Select Case classType
                        Case "CLIPTextEncode", "CLIPTextEncodeSDXL"
                            Dim text = GetString(inputs, "text")
                            If text = "" Then text = GetString(inputs, "text_g")
                            If text <> "" Then
                                found = True
                                If title.IndexOf("negative", StringComparison.OrdinalIgnoreCase) >= 0 Then
                                    negatives.Add(text)
                                Else
                                    prompts.Add(text)
                                End If
                            End If
                        Case "KSampler", "KSamplerAdvanced"
                            found = True
                            SetIfEmpty(entry.Seed, GetScalar(inputs, "seed"), Sub(v) entry.Seed = v)
                            SetIfEmpty(entry.Steps, GetScalar(inputs, "steps"), Sub(v) entry.Steps = v)
                            SetIfEmpty(entry.CfgScale, GetScalar(inputs, "cfg"), Sub(v) entry.CfgScale = v)
                            SetIfEmpty(entry.Sampler, GetString(inputs, "sampler_name"), Sub(v) entry.Sampler = v)
                            Dim sched = GetString(inputs, "scheduler")
                            If sched <> "" Then entry.ExtraFields("Scheduler") = sched
                        Case "CheckpointLoaderSimple", "CheckpointLoader"
                            Dim ckpt = GetString(inputs, "ckpt_name")
                            If ckpt <> "" Then entry.Model = ckpt : found = True
                        Case "UNETLoader"
                            Dim unet = GetString(inputs, "unet_name")
                            If unet <> "" AndAlso entry.Model = "" Then entry.Model = unet : found = True
                        Case "EmptyLatentImage", "EmptySD3LatentImage"
                            Dim w = GetScalar(inputs, "width")
                            Dim h = GetScalar(inputs, "height")
                            If w <> "" AndAlso h <> "" Then entry.SizeText = w & "x" & h
                    End Select
                Next
                ' ネガティブ判定が付かなかった2件目はネガティブ扱いにする(典型構成: positive/negativeの2ノード)
                If negatives.Count = 0 AndAlso prompts.Count >= 2 Then
                    negatives.Add(prompts(1))
                    prompts.RemoveAt(1)
                End If
                If prompts.Count > 0 Then entry.Prompt = String.Join(vbLf & "---" & vbLf, prompts)
                If negatives.Count > 0 Then entry.NegativePrompt = String.Join(vbLf & "---" & vbLf, negatives)
                Return found
            End Using
        Catch
            Return False
        End Try
    End Function

    ''' <summary>workflow形式(nodes配列、widgets_values)をentryへ反映する(promptが無い場合の補助)。</summary>
    Public Function ApplyWorkflowJson(json As String, entry As ImageMetadataEntry) As Boolean
        Try
            Using doc = JsonDocument.Parse(json)
                Dim root = doc.RootElement
                Dim nodes As JsonElement
                If root.ValueKind <> JsonValueKind.Object OrElse
                   Not root.TryGetProperty("nodes", nodes) OrElse
                   nodes.ValueKind <> JsonValueKind.Array Then Return False
                Dim prompts As New List(Of String)()
                Dim found = False
                For Each node In nodes.EnumerateArray()
                    If node.ValueKind <> JsonValueKind.Object Then Continue For
                    Dim nodeType = GetString(node, "type")
                    Dim widgets As JsonElement
                    Dim hasWidgets = node.TryGetProperty("widgets_values", widgets) AndAlso
                                     widgets.ValueKind = JsonValueKind.Array
                    Select Case nodeType
                        Case "CLIPTextEncode"
                            If hasWidgets AndAlso widgets.GetArrayLength() > 0 Then
                                Dim text = ScalarToString(widgets(0))
                                If text <> "" Then prompts.Add(text) : found = True
                            End If
                        Case "CheckpointLoaderSimple"
                            If hasWidgets AndAlso widgets.GetArrayLength() > 0 Then
                                Dim ckpt = ScalarToString(widgets(0))
                                If ckpt <> "" AndAlso entry.Model = "" Then entry.Model = ckpt : found = True
                            End If
                        Case "KSampler"
                            ' widgets: seed, control_after_generate, steps, cfg, sampler_name, scheduler, denoise
                            If hasWidgets AndAlso widgets.GetArrayLength() >= 6 Then
                                If entry.Seed = "" Then entry.Seed = ScalarToString(widgets(0))
                                If entry.Steps = "" Then entry.Steps = ScalarToString(widgets(2))
                                If entry.CfgScale = "" Then entry.CfgScale = ScalarToString(widgets(3))
                                If entry.Sampler = "" Then entry.Sampler = ScalarToString(widgets(4))
                                found = True
                            End If
                    End Select
                Next
                If entry.Prompt = "" AndAlso prompts.Count > 0 Then
                    entry.Prompt = prompts(0)
                    If prompts.Count > 1 AndAlso entry.NegativePrompt = "" Then
                        entry.NegativePrompt = prompts(1)
                    End If
                End If
                Return found
            End Using
        Catch
            Return False
        End Try
    End Function

    ''' <summary>NovelAI形式のComment JSON(prompt/seed/steps/scale/sampler)を反映する。</summary>
    Public Function ApplyNovelAiCommentJson(json As String, entry As ImageMetadataEntry) As Boolean
        Try
            Using doc = JsonDocument.Parse(json)
                Dim root = doc.RootElement
                If root.ValueKind <> JsonValueKind.Object Then Return False
                Dim prompt = GetString(root, "prompt")
                If prompt = "" Then Return False
                entry.Prompt = prompt
                entry.NegativePrompt = GetString(root, "uc")
                entry.Seed = GetScalar(root, "seed")
                entry.Steps = GetScalar(root, "steps")
                entry.CfgScale = GetScalar(root, "scale")
                entry.Sampler = GetString(root, "sampler")
                Return True
            End Using
        Catch
            Return False
        End Try
    End Function

    Private Sub SetIfEmpty(current As String, value As String, setter As Action(Of String))
        If current = "" AndAlso value <> "" Then setter(value)
    End Sub

    Private Function GetString(obj As JsonElement, name As String) As String
        Dim el As JsonElement
        If obj.TryGetProperty(name, el) AndAlso el.ValueKind = JsonValueKind.String Then
            Return el.GetString()
        End If
        Return ""
    End Function

    Private Function GetScalar(obj As JsonElement, name As String) As String
        Dim el As JsonElement
        If obj.TryGetProperty(name, el) Then Return ScalarToString(el)
        Return ""
    End Function

    Private Function ScalarToString(el As JsonElement) As String
        Select Case el.ValueKind
            Case JsonValueKind.String : Return el.GetString()
            Case JsonValueKind.Number : Return el.GetRawText()
            Case JsonValueKind.True : Return "true"
            Case JsonValueKind.False : Return "false"
            Case Else : Return ""
        End Select
    End Function
End Module
