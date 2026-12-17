Imports System.IO
Imports System.Text

Public Module Diagnostics
    ''' <summary>クラッシュログをローカルに保存してパスを返す。失敗時は空文字。</summary>
    Public Function SaveCrashLog(ex As Exception) As String
        Try
            Dim dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                   "AiImageMetadataLedger")
            Directory.CreateDirectory(dir)
            Dim logPath = Path.Combine(dir, "crash-" & DateTime.Now.ToString("yyyyMMdd-HHmmss") & ".txt")
            Dim sb As New StringBuilder()
            sb.AppendLine(Edition.AppName & " (" & Edition.EditionName & ") v" & Edition.Version)
            sb.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
            sb.AppendLine(ex.ToString())
            File.WriteAllText(logPath, sb.ToString(), New UTF8Encoding(False))
            Return logPath
        Catch
            Return ""
        End Try
    End Function
End Module
