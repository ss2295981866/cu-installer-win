Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions

''' <summary>日志里的一行（可能已合并重复）。</summary>
Public Class LogEntry
    Public Property Level As Integer = 0          ' 2=错误 1=警告 0=其它
    Public Property LevelText As String = ""
    Public Property ModName As String = ""
    Public Property Text As String = ""           ' 原文（已去掉时间戳）
    Public Property Translated As String = ""     ' 中文
    Public Property MissingTranslation As Boolean = False
    Public Property Repeat As Integer = 1
End Class

''' <summary>一次日志分析的结果。</summary>
Public Class LogReport
    Public Property Exists As Boolean = False
    Public Property FilePath As String = ""
    Public Property TotalLines As Integer = 0
    Public Property LoadedPlugins As Integer = 0
    Public Property Errors As Integer = 0
    Public Property Warnings As Integer = 0
    Public Property MissingTranslations As Integer = 0
    Public Property Entries As New List(Of LogEntry)()
    Public Property Hidden As Integer = 0
    Public Property Message As String = ""
End Class

''' <summary>
''' 运行日志解析 + 中文翻译。
''' 翻译表照搬 Android 版（MIT）；没匹配到的行原样显示，不做逐词替换。
''' </summary>
Public Module ModLog

    Public Const MaxReadLines As Integer = 8000
    Public Const DefaultShowLines As Integer = 160

    Private ReadOnly Q As String = ChrW(34)

    Private _rules As List(Of TranslationRule)

    Private ReadOnly Property Rules As List(Of TranslationRule)
        Get
            If _rules Is Nothing Then _rules = BuildRules()
            Return _rules
        End Get
    End Property

    Private Class TranslationRule
        Public Property Pattern As Regex
        Public Property Build As Func(Of Match, String)
    End Class

    Private Sub AddRule(list As List(Of TranslationRule), pattern As String, builder As Func(Of Match, String))
        list.Add(New TranslationRule With {.Pattern = New Regex(pattern, RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant), .Build = builder})
    End Sub

    Private Function BuildRules() As List(Of TranslationRule)
        Dim t As New List(Of TranslationRule)()

        AddRule(t, "^" & Q & "(.+?)" & Q & "\s*wasnt found.*",
                Function(m) "缺少 UI 资源：" & m.Groups(1).Value & "（可能是自定义界面未加载）")
        AddRule(t, "^called unregisterallobjects.*",
                Function(m) "已重置全部注册对象（UnregisterAllObjects）")
        AddRule(t, "^transpiler:\s*(\S+)\s+(\S+)\s+transpiler\s+success.*",
                Function(m) "补丁注入成功：" & m.Groups(1).Value & "." & m.Groups(2).Value)
        AddRule(t, "^transpiler:\s*(\S+)\s+(\S+)\s+transpiler\s+found\s+(?:the\s+)?(?:building if statement|teh body damage part)\s*(\d+)?",
                Function(m)
                    Dim off As String = If(m.Groups(3).Success, "（偏移 " & m.Groups(3).Value & "）", "")
                    Return "补丁定位：" & m.Groups(1).Value & "." & m.Groups(2).Value & " 找到目标代码" & off
                End Function)
        AddRule(t, "^dev:\s*generating type ids:?\s*base:?\s*(\S+)\s*--\s*(\d+)\s*->\s*(\S+)",
                Function(m) "注册类型 ID：" & m.Groups(2).Value & " -> " & m.Groups(3).Value & "（基类 " & m.Groups(1).Value & "）")
        AddRule(t, "mismatching version detected:?\s*target:?\s*(.+?)\s*-\s*current:?\s*(.+)",
                Function(m) "版本不匹配：模组需要 " & m.Groups(1).Value.Trim() & "，当前 " & m.Groups(2).Value.Trim())
        AddRule(t, "discord rpc onconnectionfailed.*",
                Function(m) "Discord RPC 连接失败（不影响游戏）")
        AddRule(t, "(?:lang:\s*)?failed to get (.+?) translation for " & Q & "(.+?)" & Q,
                Function(m) "缺少翻译条目：" & m.Groups(2).Value & "（语言包 " & m.Groups(1).Value.Trim() & " 未覆盖）")
        AddRule(t, "could not load \[(.+?)\] because it has missing dependencies[:\s]+(.+)",
                Function(m) "无法加载 [" & m.Groups(1).Value.Trim() & "]：缺少依赖 " & m.Groups(2).Value.Trim())
        AddRule(t, "failed to load plugin[:\s]+(.+)",
                Function(m) "插件加载失败：" & m.Groups(1).Value.Trim())
        AddRule(t, "could not load file or assembly\s*'?([^',]+)'?.*",
                Function(m) "缺少程序集/依赖：" & m.Groups(1).Value.Trim())
        AddRule(t, "missing dependency[:\s]+(.+)",
                Function(m) "缺少依赖：" & m.Groups(1).Value.Trim())
        AddRule(t, "could not resolve dependency[:\s]+(.+)",
                Function(m) "依赖解析失败：" & m.Groups(1).Value.Trim())
        AddRule(t, "(?:accesstools\.declaredmethod:?\s*)?could not find method for type\s+(\S+)\s*(?:and name\s+(\S+))?.*",
                Function(m)
                    Dim ty As String = m.Groups(1).Value.Trim()
                    Dim nm As String = ""
                    If m.Groups(2).Success Then nm = Regex.Replace(m.Groups(2).Value.Trim(), "[,\s]+$", "")
                    Return "找不到方法：" & ty & If(nm.Length > 0, "." & nm, "") & "（模组与游戏版本不匹配）"
                End Function)
        AddRule(t, "(?:accesstools\.typebyname:?\s*)?could not find type named\s+(.+)",
                Function(m) "找不到类型：" & m.Groups(1).Value.Trim() & "（模组与游戏版本不匹配）")
        AddRule(t, "patch skipped\s+(\S+?):?\s*patching exception in method null.*",
                Function(m) "跳过补丁 " & Regex.Replace(m.Groups(1).Value, "[:,]$", "") & "：目标方法不存在（模组与游戏版本不匹配）")
        AddRule(t, "failed to patch:?\s*(.*)",
                Function(m)
                    Dim rest As String = m.Groups(1).Value.Trim()
                    If rest.Length = 0 OrElse rest.ToLowerInvariant().Contains("patching exception in method null") Then
                        Return "补丁失败：目标方法不存在（模组与游戏版本不匹配）"
                    End If
                    Return "补丁失败：" & rest
                End Function)
        AddRule(t, "patching exception in method null",
                Function(m) "补丁异常：目标方法不存在（模组与游戏版本不匹配）")
        AddRule(t, "body cache missed\s+(\S+)",
                Function(m) "肢体缓存缺失：" & m.Groups(1).Value)
        AddRule(t, "accessory\s+(.+?)\s+sprite\s+(.+?)\s+not loaded",
                Function(m) "配件资源未加载：" & m.Groups(2).Value.Trim())
        AddRule(t, "sprite\s+(.+?)\s+not loaded",
                Function(m) "资源未加载：" & m.Groups(1).Value.Trim())
        AddRule(t, "type initializer for '(.+)' threw",
                Function(m) "类型初始化失败：" & m.Groups(1).Value)
        AddRule(t, "could not load type '(.+)'",
                Function(m) "找不到类型：" & m.Groups(1).Value)

        Return t
    End Function

    ''' <summary>去掉行首的 [HH:MM:SS.mmm] 时间戳。</summary>
    Public Function StripTimestamp(s As String) As String
        If String.IsNullOrEmpty(s) Then Return ""
        Dim m As Match = Regex.Match(s, "^\[\d{1,2}:\d{2}:\d{2}(?:\.\d+)?\]\s*")
        If m.Success Then Return s.Substring(m.Length).Trim()
        Return s.Trim()
    End Function

    ''' <summary>把一行日志翻译成中文；匹配不到就原样返回（不做逐词替换）。</summary>
    Public Function TranslateLine(line As String) As String
        Dim s As String = StripTimestamp(If(line, ""))
        If s.Length = 0 Then Return ""
        ' 也接受整行原文（[Level : Mod] message 或带时间戳的整行）
        Dim head As Match = Regex.Match(s, "^\[[^\]]*\]\s*(.*)$")
        If head.Success AndAlso head.Groups(1).Value.Trim().Length > 0 Then s = head.Groups(1).Value.Trim()
        Try
            For Each r As TranslationRule In Rules
                Dim m As Match = r.Pattern.Match(s)
                If m.Success Then Return r.Build(m)
            Next
            Dim low As String = s.ToLowerInvariant()
            If low.Contains("gunsaw") AndAlso low.Contains("multi-limb") Then
                Return "提示：可能启用了多肢体/基因类模组，导致肢体数据异常"
            End If
            If low.Contains("steamworks") AndAlso low.Contains("init failed") Then
                Return "Steamworks 联机组件初始化失败"
            End If
            If low.Contains("init failed") Then Return "初始化失败"
            If low.Contains("deprecated") Then Return "插件已过时，建议更新"
            If low.Contains("missingmethod") OrElse low.Contains("method not found") Then
                Return "找不到方法（模组与游戏版本不匹配）"
            End If
            If low.Contains("nullreference") Then Return "空引用异常（模组可能不兼容）"
            If low.Contains("filenotfound") Then Return "找不到文件（模组文件缺失）"
            If low.Contains("directorynotfound") Then Return "找不到目录"
            If low.Contains("typeloadexception") Then Return "类型加载失败（模组与游戏版本不匹配）"
            If low.Contains("unauthorizedaccess") Then Return "没有文件访问权限"
            If low.Contains("badimageformat") Then Return "文件格式不正确（可能不是有效的 dll）"
            If low.Contains("outofmemory") Then Return "内存不足"
            If low.Contains("not compatible") OrElse low.Contains("incompatible") Then Return "不兼容"
        Catch ex As Exception
            ModBase.LogWarn("翻译日志行失败：" & ex.Message)
        End Try
        Return s
    End Function

    Public Function IsMissingTranslationLine(line As String) As Boolean
        Try
            Return Regex.IsMatch(If(line, ""), "failed to get .+? translation for ", RegexOptions.IgnoreCase)
        Catch ex As Exception
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 分析日志。
    ''' filter: all=全部 / errors=只看错误和警告 / fold=折叠「缺少翻译条目」噪音
    ''' maxEntries: 最多返回多少条（0 = 不限制，导出时用）
    ''' </summary>
    Public Function Analyze(game As GameInfo, filter As String, translate As Boolean, maxEntries As Integer) As LogReport
        Dim rep As New LogReport()
        If game Is Nothing OrElse Not game.HasDir Then
            rep.Message = "还没有选择游戏目录"
            Return rep
        End If
        rep.FilePath = game.LogPath
        If Not File.Exists(rep.FilePath) Then
            rep.Message = "还没有日志。启动一次游戏后，BepInEx 会自动在游戏目录生成 LogOutput.log。"
            Return rep
        End If
        rep.Exists = True

        Dim lines As New List(Of String)()
        Try
            Using reader As New StreamReader(rep.FilePath, Encoding.UTF8, True)
                While lines.Count < MaxReadLines
                    Dim line As String = reader.ReadLine()
                    If line Is Nothing Then Exit While
                    lines.Add(line)
                End While
            End Using
        Catch ex As Exception
            rep.Message = "日志读取失败：" & ModBase.FriendlyException(ex)
            Return rep
        End Try
        rep.TotalLines = lines.Count

        Dim f As String = If(filter, "all").ToLowerInvariant()
        For Each line As String In lines
            rep.LoadedPlugins += If(line.Contains("] Loading ["), 1, 0)
        Next

        Dim all As New List(Of LogEntry)()
        For Each line As String In lines
            If line Is Nothing Then Continue For
            Dim t As String = line.Trim()
            If t.Length = 0 Then Continue For
            Dim e As New LogEntry()
            Dim stripped As String = StripTimestamp(t)

            Dim m As Match = Regex.Match(stripped, "^\[([^\]]*)\]\s*(.*)$")
            If m.Success Then
                Dim head As String = m.Groups(1).Value
                Dim rest As String = m.Groups(2).Value
                Dim p As Integer = head.IndexOf(":"c)
                If p >= 0 Then
                    e.LevelText = head.Substring(0, p).Trim()
                    e.ModName = head.Substring(p + 1).Trim()
                Else
                    e.LevelText = head.Trim()
                    e.ModName = ""
                End If
                e.Text = rest
            Else
                e.LevelText = ""
                e.ModName = ""
                e.Text = stripped
            End If

            Select Case e.LevelText.ToLowerInvariant()
                Case "error"
                    e.Level = 2
                    rep.Errors += 1
                Case "warning"
                    e.Level = 1
                    rep.Warnings += 1
                Case Else
                    e.Level = 0
            End Select

            e.Translated = TranslateLine(e.Text)
            e.MissingTranslation = IsMissingTranslationLine(e.Text)
            If e.MissingTranslation Then rep.MissingTranslations += 1
            all.Add(e)
        Next

        ' 合并连续重复行
        Dim merged As New List(Of LogEntry)()
        For Each e As LogEntry In all
            If merged.Count > 0 Then
                Dim last As LogEntry = merged(merged.Count - 1)
                If last.Level = e.Level AndAlso last.LevelText = e.LevelText AndAlso
                   last.ModName = e.ModName AndAlso last.Text = e.Text Then
                    last.Repeat += 1
                    Continue For
                End If
            End If
            merged.Add(e)
        Next

        ' 过滤
        Dim shown As New List(Of LogEntry)()
        For Each e As LogEntry In merged
            Select Case f
                Case "errors"
                    If e.Level < 1 Then Continue For
                Case "fold"
                    If e.MissingTranslation Then Continue For
            End Select
            shown.Add(e)
        Next

        If maxEntries > 0 AndAlso shown.Count > maxEntries Then
            rep.Hidden = shown.Count - maxEntries
            rep.Entries = shown.GetRange(0, maxEntries)
        Else
            rep.Entries = shown
        End If

        If rep.Entries.Count = 0 Then
            If rep.TotalLines = 0 Then
                rep.Message = "日志是空的。启动一次游戏后再来看。"
            Else
                rep.Message = "当前筛选下没有内容。试试切到「全部」。"
            End If
        End If
        Return rep
    End Function

    ''' <summary>导出成 txt。</summary>
    Public Function Export(game As GameInfo, targetPath As String, translate As Boolean) As Boolean
        Dim rep As LogReport = Analyze(game, "all", translate, 0)
        If Not rep.Exists Then Return False
        Dim sb As New StringBuilder()
        sb.AppendLine("CU Installer 运行日志导出")
        sb.AppendLine("来源：" & rep.FilePath)
        sb.AppendLine("导出时间：" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
        sb.AppendLine("总行数：" & rep.TotalLines & "　已加载插件：" & rep.LoadedPlugins &
                      "　错误：" & rep.Errors & "　警告：" & rep.Warnings)
        sb.AppendLine(New String("-"c, 60))
        For Each e As LogEntry In rep.Entries
            Dim head As String = "[" & e.LevelText & If(e.ModName.Length > 0, " : " & e.ModName, "") & "] "
            sb.AppendLine(head & (If(translate, e.Translated, e.Text)))
            If e.Repeat > 1 Then sb.AppendLine("（上面这行重复了 " & e.Repeat & " 次）")
        Next
        File.WriteAllText(targetPath, sb.ToString(), New UTF8Encoding(True))
        Return True
    End Function

    Public Function SummaryText(rep As LogReport) As String
        If rep Is Nothing Then Return ""
        If Not rep.Exists Then Return rep.Message
        Return "已加载插件 " & rep.LoadedPlugins & " 个　·　错误 " & rep.Errors & "　·　警告 " & rep.Warnings &
               "　·　缺翻译 " & rep.MissingTranslations
    End Function

End Module
