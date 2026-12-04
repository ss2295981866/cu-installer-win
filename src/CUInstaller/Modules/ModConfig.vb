Imports System.IO
Imports System.Text

''' <summary>
''' 简单的 ini 配置持久化（手动可读可改）。
''' </summary>
Public Class ModConfig

    Public Property GameDir As String = ""
    Public Property Theme As String = "auto"
    Public Property LogFilter As String = "all"
    Public Property LogTranslated As Boolean = True
    Public Property FirstRun As Boolean = True
    ''' <summary>默认以管理员身份运行（启动时自我提权）。</summary>
    Public Property RunAsAdmin As Boolean = True
    ''' <summary>社区索引 JSON 地址（自建站）。</summary>
    Public Property IndexUrl As String = ""
    ''' <summary>投稿页地址（自建站），留空则不显示投稿按钮。</summary>
    Public Property IndexSubmitUrl As String = ""
    ' 翻译：provider 取 off / openai / baidu
    Public Property TransProvider As String = "free"
    Public Property TransBase As String = "https://api.deepseek.com/v1/chat/completions"
    Public Property TransKey As String = ""
    Public Property TransModel As String = "deepseek-chat"
    Public Property BaiduAppId As String = ""
    Public Property BaiduSecret As String = ""

    Public Shared Function ConfigPath() As String
        Return IO.Path.Combine(ModBase.DataDir(), "config.ini")
    End Function

    ''' <summary>游戏目录单独存一个纯文本文件（避免转义吃掉路径里的反斜杠）。</summary>
    Public Shared Function GameDirFile() As String
        Return IO.Path.Combine(ModBase.DataDir(), "gamedir.txt")
    End Function

    Private Shared Function ReadGameDirFile() As String
        Try
            Dim f As String = GameDirFile()
            If File.Exists(f) Then Return File.ReadAllText(f, Encoding.UTF8).Trim()
        Catch ex As Exception
            ModBase.LogWarn("读取游戏目录失败：" & ex.Message)
        End Try
        Return ""
    End Function

    Private Shared Sub WriteGameDirFile(dir As String)
        Try
            Dim f As String = GameDirFile()
            If String.IsNullOrWhiteSpace(dir) Then
                If File.Exists(f) Then File.Delete(f)
            Else
                File.WriteAllText(f, dir.Trim(), New UTF8Encoding(False))
            End If
        Catch ex As Exception
            ModBase.LogWarn("保存游戏目录失败：" & ex.Message)
        End Try
    End Sub

    Public Shared Function Load() As ModConfig
        Dim c As New ModConfig()
        Try
            Dim f As String = ConfigPath()
            If File.Exists(f) Then
                For Each line As String In File.ReadAllLines(f, Encoding.UTF8)
                    Dim t As String = line.Trim()
                    If t.Length = 0 Then Continue For
                    If t.StartsWith("#") OrElse t.StartsWith(";") Then Continue For
                    Dim p As Integer = t.IndexOf("="c)
                    If p <= 0 Then Continue For
                    Dim k As String = t.Substring(0, p).Trim().ToLowerInvariant()
                    Dim v As String = Unescape(t.Substring(p + 1).Trim())
                    Select Case k
                        Case "theme"
                            c.Theme = v
                        Case "logfilter"
                            c.LogFilter = v
                        Case "logtranslated"
                            c.LogTranslated = (v = "1" OrElse v.Equals("true", StringComparison.OrdinalIgnoreCase))
                        Case "runasadmin"
                            c.RunAsAdmin = (v = "1" OrElse v.Equals("true", StringComparison.OrdinalIgnoreCase))
                        Case "indexurl"
                            c.IndexUrl = v
                        Case "indexsubmiturl"
                            c.IndexSubmitUrl = v
                        Case "transprovider"
                            c.TransProvider = v
                        Case "transbase"
                            c.TransBase = v
                        Case "transkey"
                            c.TransKey = v
                        Case "transmodel"
                            c.TransModel = v
                        Case "baiduappid"
                            c.BaiduAppId = v
                        Case "baidusecret"
                            c.BaiduSecret = v
                        Case "firstrun"
                            c.FirstRun = (v = "1" OrElse v.Equals("true", StringComparison.OrdinalIgnoreCase))
                    End Select
                Next
            End If
        Catch ex As Exception
            ModBase.LogWarn("读取配置失败：" & ex.Message)
        End Try
        c.GameDir = ReadGameDirFile()
        Return c
    End Function

    Public Sub Save()
        Try
            Dim sb As New StringBuilder()
            sb.AppendLine("# CU Installer 配置，可直接编辑")
            sb.AppendLine("# 游戏目录不在这里，存在同目录的 gamedir.txt 里")
            sb.AppendLine("# theme：auto / light / dark")
            sb.AppendLine("theme=" & Escape(Theme))
            sb.AppendLine("# logfilter：all / errors / fold")
            sb.AppendLine("logfilter=" & Escape(LogFilter))
            sb.AppendLine("logtranslated=" & If(LogTranslated, "1", "0"))
            sb.AppendLine("firstrun=" & If(FirstRun, "1", "0"))
            sb.AppendLine("# 默认以管理员身份运行（1/0）；启动时用 runas 自我提权")
            sb.AppendLine("runasadmin=" & If(RunAsAdmin, "1", "0"))
            sb.AppendLine("# 社区索引（自建站）地址，留空则「社区索引」源不可用")
            sb.AppendLine("indexurl=" & Escape(IndexUrl))
            sb.AppendLine("indexsubmiturl=" & Escape(IndexSubmitUrl))
            sb.AppendLine("# 翻译：off 关闭 / openai 任意 OpenAI 兼容接口 / baidu 百度翻译")
            sb.AppendLine("transprovider=" & Escape(TransProvider))
            sb.AppendLine("# openai 兼容：接口地址、Key、模型名")
            sb.AppendLine("transbase=" & Escape(TransBase))
            sb.AppendLine("transkey=" & Escape(TransKey))
            sb.AppendLine("transmodel=" & Escape(TransModel))
            sb.AppendLine("# 百度翻译")
            sb.AppendLine("baiduappid=" & Escape(BaiduAppId))
            sb.AppendLine("baidusecret=" & Escape(BaiduSecret))
            File.WriteAllText(ConfigPath(), sb.ToString(), New UTF8Encoding(False))
            WriteGameDirFile(GameDir)
        Catch ex As Exception
            ModBase.LogWarn("保存配置失败：" & ex.Message)
        End Try
    End Sub

    Private Shared Function Escape(s As String) As String
        If s Is Nothing Then Return ""
        Return s.Replace("\", "\\").Replace(vbCr, "\r").Replace(vbLf, "\n")
    End Function

    Private Shared Function Unescape(s As String) As String
        If String.IsNullOrEmpty(s) Then Return ""
        Return s.Replace("\n", vbLf).Replace("\r", vbCr).Replace("\\", "\")
    End Function

End Class
