
Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions

Public Enum InjectLevel
    Ok = 0
    Info = 1
    Warn = 2
    Critical = 3
End Enum

''' <summary>检查结果里的一条。</summary>
Public Class InjectItem
    Public Property Level As InjectLevel = InjectLevel.Info
    Public Property Title As String = ""
    Public Property Detail As String = ""
End Class

''' <summary>一次注入检查的结果。</summary>
Public Class InjectReport
    Public Property BepInExVersion As String = ""
    Public Property LogPath As String = ""
    Public Property LogTime As String = ""
    Public Property GameDir As String = ""
    ''' <summary>日志里声明加载成功的插件名。</summary>
    Public Property Loaded As New List(Of String)()
    ''' <summary>磁盘上找到的插件 dll（全路径）。</summary>
    Public Property OnDisk As New List(Of String)()
    ''' <summary>磁盘有、日志里没出现 Loading 的 dll。</summary>
    Public Property NotLoaded As New List(Of String)()
    Public Property Items As New List(Of InjectItem)()

    Public ReadOnly Property ErrorCount As Integer
        Get
            Dim n As Integer = 0
            For Each it As InjectItem In Items
                If it.Level = InjectLevel.Critical Then n += 1
            Next
            Return n
        End Get
    End Property

    Public ReadOnly Property WarnCount As Integer
        Get
            Dim n As Integer = 0
            For Each it As InjectItem In Items
                If it.Level = InjectLevel.Warn Then n += 1
            Next
            Return n
        End Get
    End Property

    Public Function ToText() As String
        Dim sb As New StringBuilder()
        sb.AppendLine("CU Installer 注入检查")
        sb.AppendLine("游戏目录：" & GameDir)
        sb.AppendLine("BepInEx：" & If(BepInExVersion.Length > 0, BepInExVersion, "(未知)"))
        sb.AppendLine("日志：" & LogPath & If(LogTime.Length > 0, "（最后更新 " & LogTime & "）", ""))
        sb.AppendLine("磁盘插件 dll：" & OnDisk.Count & " 个；日志加载：" & Loaded.Count & " 个；未加载：" & NotLoaded.Count & " 个")
        sb.AppendLine("")
        For Each it As InjectItem In Items
            Dim tag As String = "信息"
            Select Case it.Level
                Case InjectLevel.Ok : tag = "正常"
                Case InjectLevel.Warn : tag = "警告"
                Case InjectLevel.Critical : tag = "错误"
            End Select
            sb.AppendLine("[" & tag & "] " & it.Title)
            If it.Detail.Length > 0 Then sb.AppendLine("        " & it.Detail.Replace(vbCrLf, vbCrLf & "        "))
        Next
        If NotLoaded.Count > 0 Then
            sb.AppendLine("")
            sb.AppendLine("未加载的 dll：")
            For Each f As String In NotLoaded
                sb.AppendLine("  - " & f)
            Next
        End If
        Return sb.ToString()
    End Function
End Class

''' <summary>
''' 判断「模组到底有没有被 BepInEx 加载」。
''' 数据来源是 BepInEx 自己写的 BepInEx\LogOutput.log（官方唯一权威来源），
''' 再跟磁盘上的 plugins 对比，找出「有文件但没被加载」的插件。
''' </summary>
Public Module ModInjectCheck

    Private ReadOnly RxVersion As New Regex("BepInEx\s+(\d+\.\d+\.\d+(?:\.\d+)?)", RegexOptions.IgnoreCase)
    Private ReadOnly RxLoading As New Regex("Loading\s+\[([^\]]+)\]", RegexOptions.IgnoreCase)
    Private ReadOnly RxPlugins As New Regex("(\d+)\s+plugin\(s\)\s+loaded", RegexOptions.IgnoreCase)

    Public Function Run(game As GameInfo) As InjectReport
        Dim report As New InjectReport()
        Try
            If game Is Nothing OrElse Not game.HasDir Then
                report.Items.Add(MakeItem(InjectLevel.Critical, "还没有选择游戏目录", "先在主页选好 Casualties Unknown 的安装目录。"))
                Return report
            End If
            report.GameDir = game.Dir

            ' ---- 1. BepInEx 本体是否就位 ----
            Dim exe As String = game.ExePath
            If Not File.Exists(exe) Then
                report.Items.Add(MakeItem(InjectLevel.Critical, "游戏目录不对", "这里没有 " & ModGame.ExeName & "。"))
                Return report
            End If

            Dim doorstop As String = Path.Combine(game.Dir, "winhttp.dll")
            Dim doorstopCfg As String = Path.Combine(game.Dir, "doorstop_config.ini")
            Dim core As String = Path.Combine(game.CoreDir, "BepInEx.dll")
            Dim missing As New List(Of String)()
            If Not File.Exists(doorstop) Then missing.Add("winhttp.dll（doorstop 引导）")
            If Not File.Exists(core) Then missing.Add("BepInEx\core\BepInEx.dll")
            If missing.Count > 0 Then
                report.Items.Add(MakeItem(InjectLevel.Critical, "BepInEx 没装全，模组不可能生效",
                    "缺少：" & String.Join("、", missing.ToArray()) & vbCrLf & "去主页点「一键安装 BepInEx」。"))
            Else
                report.Items.Add(MakeItem(InjectLevel.Ok, "BepInEx 本体就位", "winhttp.dll 与 BepInEx\core\BepInEx.dll 都在。"))
            End If
            If Not File.Exists(doorstopCfg) Then
                report.Items.Add(MakeItem(InjectLevel.Warn, "缺少 doorstop_config.ini", "BepInEx 可能不会自动启动，重装一次 BepInEx 即可。"))
            End If

            ' ---- 2. 读日志 ----
            report.LogPath = game.LogPath
            Dim logText As String = ""
            Dim logInfo As New FileInfo(game.LogPath)
            If logInfo.Exists Then
                report.LogTime = logInfo.LastWriteTime.ToString("yyyy-MM-dd HH:mm")
                Try
                    logText = File.ReadAllText(game.LogPath, Encoding.UTF8)
                Catch ex As Exception
                    logText = ""
                End Try
            End If
            If logText.Length = 0 AndAlso Not File.Exists(Path.Combine(game.BepInExDir, "InjectReport.txt")) Then
                report.Items.Add(MakeItem(InjectLevel.Warn, "还没有 BepInEx 日志",
                    "路径：" & game.LogPath & vbCrLf & "进一次游戏再回来检查，就能看到真实的加载记录。"))
            End If

            ' ---- 3. 数据来源：优先读「注入记录」插件写的报告（最权威）----
            Dim loadedSet As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            Dim errLines As New List(Of String)()
            Dim warnCount As Integer = 0
            Dim pluginReportUsed As Boolean = False
            Dim loadedNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
            Dim dupLibs As New List(Of String)()
            Dim pluginReportTime As String = ""
            Dim pluginReportPath As String = Path.Combine(game.BepInExDir, "InjectReport.txt")
            If File.Exists(pluginReportPath) Then
                Try
                    Dim repLines As String() = File.ReadAllLines(pluginReportPath, Encoding.UTF8)
                    For Each raw As String In repLines
                        Dim line As String = If(raw, "").Trim()
                        If line.Length = 0 Then Continue For
                        If line.StartsWith("#") Then
                            If line.IndexOf("时间：", StringComparison.Ordinal) >= 0 Then pluginReportTime = line.Substring(line.IndexOf("时间：", StringComparison.Ordinal) + 3).Trim()
                            If line.IndexOf("BepInEx：", StringComparison.Ordinal) >= 0 AndAlso report.BepInExVersion.Length = 0 Then
                                report.BepInExVersion = line.Substring(line.IndexOf("BepInEx：", StringComparison.Ordinal) + 8).Trim()
                            End If
                            Continue For
                        End If
                        Dim parts As String() = line.Split(CChar("|"))
                        If parts.Length < 2 Then Continue For
                        Select Case parts(0)
                            Case "L"
                                Dim nm As String = If(parts.Length > 1, parts(1), "").Trim()
                                If parts.Length > 4 Then
                                    Dim lp As String = parts(4).Trim()
                                    If lp.Length > 0 Then loadedNames(IO.Path.GetFileName(lp)) = lp
                                End If
                                If nm.Length > 0 AndAlso Not loadedSet.Contains(nm) Then
                                    loadedSet.Add(nm)
                                    report.Loaded.Add(nm)
                                End If
                            Case "U"
                                Dim path2 As String = If(parts.Length > 1, parts(1), "").Trim()
                                If path2.Length > 0 Then
                                    If loadedNames.ContainsKey(IO.Path.GetFileName(path2)) Then
                                        dupLibs.Add(path2)
                                    Else
                                        report.NotLoaded.Add(path2)
                                    End If
                                End If
                            Case "E"
                                Dim msg As String = If(parts.Length > 1, line.Substring(2), "").Trim()
                                If msg.Length > 0 AndAlso errLines.Count < 40 Then errLines.Add(msg)
                        End Select
                    Next
                    pluginReportUsed = True
                    report.Items.Add(MakeItem(InjectLevel.Ok, "已读取「注入记录」插件生成的报告" & If(pluginReportTime.Length > 0, "（" & pluginReportTime & "）", ""),
                        pluginReportPath))
                Catch ex As Exception
                    pluginReportUsed = False
                End Try
            End If

            If Not pluginReportUsed AndAlso logText.Length > 0 Then
                Dim lines As String() = logText.Replace(vbCrLf, vbLf).Replace(vbCr, vbLf).Split(CChar(vbLf))
                For Each raw As String In lines
                    Dim line As String = raw.Trim()
                    If line.Length = 0 Then Continue For
                    If report.BepInExVersion.Length = 0 Then
                        Dim mv As Match = RxVersion.Match(line)
                        If mv.Success Then report.BepInExVersion = mv.Groups(1).Value
                    End If
                    Dim ml As Match = RxLoading.Match(line)
                    If ml.Success Then
                        Dim nm As String = ml.Groups(1).Value.Trim()
                        If nm.Length > 0 AndAlso Not loadedSet.Contains(nm) Then
                            loadedSet.Add(nm)
                            report.Loaded.Add(nm)
                        End If
                    End If
                    If line.IndexOf("[Error", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                       line.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                       line.IndexOf("Failed to load", StringComparison.OrdinalIgnoreCase) >= 0 Then
                        If errLines.Count < 40 Then errLines.Add(line)
                    ElseIf line.IndexOf("[Warning", StringComparison.OrdinalIgnoreCase) >= 0 Then
                        warnCount += 1
                    End If
                Next
            End If

            ' ---- 4. 磁盘上的插件 ----
            If Directory.Exists(game.PluginsDir) Then
                For Each f As String In Directory.GetFiles(game.PluginsDir, "*.dll", SearchOption.AllDirectories)
                    report.OnDisk.Add(f)
                Next
            End If
            Dim disabledCount As Integer = 0
            If Directory.Exists(game.PluginsDir) Then
                disabledCount = Directory.GetFiles(game.PluginsDir, "*.disabled", SearchOption.AllDirectories).Length
            End If

            ' ---- 5. 对比：哪些没被加载（插件报告已给结果时跳过）----
            If Not pluginReportUsed Then
                For Each f As String In report.OnDisk
                    Dim stem As String = Path.GetFileNameWithoutExtension(f)
                    If Not IsLoaded(stem, loadedSet) Then report.NotLoaded.Add(f)
                Next
            End If

            ' ---- 6. 汇总条目 ----
            If loadedSet.Count > 0 Then
                report.Items.Add(MakeItem(InjectLevel.Ok, "已加载 " & loadedSet.Count & " 个插件",
                    Shorten(String.Join("、", report.Loaded.ToArray()), 400)))
            ElseIf logText.Length > 0 Then
                report.Items.Add(MakeItem(InjectLevel.Warn, "日志里没有插件加载记录",
                    "这通常意味着 BepInEx 起来了但没有插件，或者日志是旧的。"))
            End If

            If report.NotLoaded.Count > 0 AndAlso loadedSet.Count > 0 Then
                Dim names As New List(Of String)()
                For Each f As String In report.NotLoaded
                    names.Add(Path.GetFileName(f))
                    If names.Count >= 12 Then Exit For
                Next
                report.Items.Add(MakeItem(InjectLevel.Warn,
                    report.NotLoaded.Count & If(pluginReportUsed, " 个 dll 有文件但没被加载", " 个 dll 没在日志里出现"),
                    String.Join("、", names.ToArray()) & If(report.NotLoaded.Count > names.Count, " …", "") & vbCrLf &
                    "可能是：没进过游戏、插件抛异常没加载成功、或者被同名 dll 覆盖了。"))
            End If

            If Not pluginReportUsed Then
                report.Items.Add(MakeItem(InjectLevel.Info, "建议装「注入记录」插件",
                    "它会在每次启动游戏时自动把注入结果写进 BepInEx\InjectReport.txt，比事后翻日志准。点下面按钮即可安装。"))
            End If

            If dupLibs.Count > 0 Then
                ' 只按文件名相等不足以说「同内容」：同名不同版本才是经典事故，必须比大小+哈希
                Dim sameNames As New List(Of String)()
                Dim unknownNames As New List(Of String)()
                Dim diffNames As New List(Of String)()
                For Each f2 As String In dupLibs
                    Dim nm As String = IO.Path.GetFileName(f2)
                    Select Case CompareWithLoaded(f2, loadedNames)
                        Case 1 : sameNames.Add(nm)
                        Case 0 : diffNames.Add(nm)
                        Case Else : unknownNames.Add(nm)
                    End Select
                Next
                Dim okNames As New List(Of String)()
                okNames.AddRange(sameNames)
                okNames.AddRange(unknownNames)
                If okNames.Count > 0 Then
                    Dim detail As String = "BepInEx 只会加载其中一份，一般不影响使用。"
                    If sameNames.Count > 0 AndAlso unknownNames.Count = 0 Then
                        detail = "和已加载的那份大小、内容都相同，BepInEx 只留一份，不影响使用。"
                    ElseIf unknownNames.Count > 0 Then
                        detail = "同名重复，但文件读不到，没能比对内容；通常可忽略，拿不准就只留一个。"
                    End If
                    report.Items.Add(MakeItem(InjectLevel.Info, okNames.Count & " 个重复库（可忽略）",
                        String.Join("、", okNames.ToArray()) & vbCrLf & detail))
                End If
                If diffNames.Count > 0 Then
                    report.Items.Add(MakeItem(InjectLevel.Warn, diffNames.Count & " 个同名但内容不同的库",
                        String.Join("、", diffNames.ToArray()) & vbCrLf &
                        "同名 dll 只有一份会生效，版本不一致时可能出现奇怪报错，建议只留一个。"))
                End If
            End If

            If disabledCount > 0 Then
                report.Items.Add(MakeItem(InjectLevel.Info, "有 " & disabledCount & " 个文件处于禁用状态", "后缀是 .disabled 的不会被加载；需要的话在「模组」页启用。"))
            End If

            ' ---- 7. 常见错误 ----
            If logText.IndexOf("unpacked too deep", StringComparison.OrdinalIgnoreCase) >= 0 Then
                report.Items.Add(MakeItem(InjectLevel.Critical, "检测到「unpacked too deep」",
                    "插件目录层级太深，BepInEx 不认。把 plugins 里的模组文件夹压平一层再试。"))
            End If
            If logText.IndexOf("Could not load file or assembly", StringComparison.OrdinalIgnoreCase) >= 0 Then
                report.Items.Add(MakeItem(InjectLevel.Critical, "有依赖程序集缺失",
                    "日志里出现 Could not load file or assembly，通常是别的模组缺前置（如 CUCoreLib / Bark）。"))
            End If
            If logText.IndexOf("TypeLoadException", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
               logText.IndexOf("MissingMethodException", StringComparison.OrdinalIgnoreCase) >= 0 Then
                report.Items.Add(MakeItem(InjectLevel.Critical, "游戏版本与模组不匹配",
                    "出现 TypeLoadException / MissingMethodException，通常是模组要求正式版而你在试玩版（或反之）。"))
            End If

            If errLines.Count > 0 Then
                Dim tail As New List(Of String)()
                Dim start As Integer = Math.Max(0, errLines.Count - 6)
                For i As Integer = start To errLines.Count - 1
                    tail.Add(Shorten(errLines(i), 220))
                Next
                report.Items.Add(MakeItem(InjectLevel.Critical, "日志里有 " & errLines.Count & " 条错误/异常",
                    String.Join(vbCrLf, tail.ToArray())))
            ElseIf logText.Length > 0 Then
                report.Items.Add(MakeItem(InjectLevel.Ok, "日志里没有错误和异常", If(warnCount > 0, "有 " & warnCount & " 条警告，一般不影响。", "")))
            End If

            ' ---- 8. 重复 dll（报告已归类过就跳过，避免重复提示）----
            If dupLibs.Count = 0 Then
            Try
                Dim dups As List(Of String) = ModPlugins.FindDuplicateDlls(game)
                If dups IsNot Nothing AndAlso dups.Count > 0 Then
                    report.Items.Add(MakeItem(InjectLevel.Warn, "有重名 dll（" & dups.Count & " 组）",
                        Shorten(String.Join("、", dups.ToArray()), 300) & vbCrLf & "同名 dll 只有一份会生效，建议只留一个。"))
                End If
            Catch ex As Exception
            End Try
            End If

            ' ---- 9. 日志时效 ----
            If logInfo.Exists AndAlso logInfo.LastWriteTime < DateTime.Now.AddDays(-1) Then
                report.Items.Add(MakeItem(InjectLevel.Info, "日志是 " & report.LogTime & " 的",
                    "可能不是这次启动记录的，进一次游戏再看更准。"))
            End If
        Catch ex As Exception
            report.Items.Add(MakeItem(InjectLevel.Critical, "检查过程出错", ModBase.FriendlyException(ex)))
        End Try
        Return report
    End Function

    ''' <summary>dll 名（不含扩展名）是否能在日志的已加载列表里对上。</summary>
    Private Function IsLoaded(stem As String, loaded As HashSet(Of String)) As Boolean
        If String.IsNullOrEmpty(stem) Then Return False
        For Each nm As String In loaded
            If String.Equals(nm, stem, StringComparison.OrdinalIgnoreCase) Then Return True
            ' 日志里的名字可能是 "显示名 1.0.0" 或 "插件名"，取第一个词比较
            Dim first As String = nm
            Dim sp As Integer = nm.IndexOf(" "c)
            If sp > 0 Then first = nm.Substring(0, sp)
            If String.Equals(first, stem, StringComparison.OrdinalIgnoreCase) Then Return True
            If nm.IndexOf(stem, StringComparison.OrdinalIgnoreCase) >= 0 Then Return True
        Next
        Return False
    End Function

    Private Function MakeItem(level As InjectLevel, title As String, detail As String) As InjectItem
        Dim it As New InjectItem()
        it.Level = level
        it.Title = If(title, "")
        it.Detail = If(detail, "")
        Return it
    End Function

    ''' <summary>
    ''' 与「已加载」的同名 dll 比对内容：1=相同，0=不同，-1=无法比对（文件不存在/读不了）。
    ''' </summary>
    Private Function CompareWithLoaded(dupPath As String, loaded As Dictionary(Of String, String)) As Integer
        Try
            Dim key As String = IO.Path.GetFileName(dupPath)
            If Not loaded.ContainsKey(key) Then Return -1
            Dim other As String = loaded(key)
            If Not IO.File.Exists(dupPath) OrElse Not IO.File.Exists(other) Then Return -1
            Dim a As New IO.FileInfo(dupPath)
            Dim b As New IO.FileInfo(other)
            If a.Length <> b.Length Then Return 0
            Return If(HashOf(dupPath) = HashOf(other), 1, 0)
        Catch ex As Exception
            Return -1
        End Try
    End Function

    Private Function HashOf(path As String) As String
        Using sha As Security.Cryptography.SHA256 = Security.Cryptography.SHA256.Create()
            Using fs As New IO.FileStream(path, IO.FileMode.Open, IO.FileAccess.Read, IO.FileShare.ReadWrite)
                Return Convert.ToBase64String(sha.ComputeHash(fs))
            End Using
        End Using
    End Function

    Private Function Shorten(s As String, max As Integer) As String
        If s Is Nothing Then Return ""
        If s.Length <= max Then Return s
        Return s.Substring(0, max) & "…"
    End Function
End Module
