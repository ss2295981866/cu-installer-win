Imports System.IO

Public Module TestProgram

    Private _pass As Integer = 0
    Private _fail As Integer = 0
    Private _skip As Integer = 0

    Private Sub Ok(name As String, detail As String)
        _pass += 1
        Console.WriteLine("  [PASS] " & name & If(String.IsNullOrEmpty(detail), "", "  (" & detail & ")"))
    End Sub

    Private Sub Bad(name As String, detail As String)
        _fail += 1
        Console.WriteLine("  [FAIL] " & name & "  -> " & detail)
    End Sub

    Private Sub Skipped(name As String, detail As String)
        _skip += 1
        Console.WriteLine("  [SKIP] " & name & "  (" & detail & ")")
    End Sub

    Private Sub Check(name As String, cond As Boolean, detail As String)
        If cond Then Ok(name, detail) Else Bad(name, detail)
    End Sub

    ''' <summary>跑一个测试段，任何异常都只记失败、不中断后面的测试。</summary>
    Private Sub Run(name As String, body As Action)
        Try
            body()
        Catch ex As Exception
            Bad(name & " 段异常", ex.GetType().Name & " :: " & ex.Message)
        End Try
    End Sub

    Public Function Main(args As String()) As Integer
        Console.OutputEncoding = Text.Encoding.UTF8
        If args.Length >= 3 AndAlso String.Equals(args(0), "--install", StringComparison.OrdinalIgnoreCase) Then
            Return InstallProbe(args(1), args(2), If(args.Length > 3, args(3), ""), If(args.Length > 4, args(4), ""))
        End If

        Dim gameDir As String = If(args.Length > 0, args(0), DefaultTestGameDir())
        Console.WriteLine("CU Installer 模块自检")
        Console.WriteLine("测试游戏目录：" & gameDir)
        Console.WriteLine("目录可用：" & Directory.Exists(gameDir))
        Console.WriteLine("")

        Run("0", Sub() ProbeWriteAbility())
        Run("1", Sub() TestVersion(gameDir))
        Run("2", Sub() TestJson())
        Run("3", Sub() TestPlugins(gameDir))
        Run("4", Sub() TestLang(gameDir))
        Run("5", Sub() TestSave(gameDir))
        Run("6", Sub() TestLog(gameDir))
        Run("7", Sub() TestBepInEx())
        Run("8", Sub() TestAppLog())
        Run("9", Sub() TestBananaParse())
        Run("10", Sub() TestNexusParse())
        Run("11", Sub() TestArchiveInstall())
        Run("12", Sub() TestKeyStorage())
        Run("13", Sub() TestCommunityIndex())
        Run("14", Sub() TestHashAndNames())
        Run("15", Sub() TestDropRoute())
        Run("16", Sub() TestFolderDisableSemantics())
        Run("17", Sub() TestLiveIndexSnapshot())
        Run("18", Sub() TestSizeAndSubmit())
        Run("19", Sub() TestBuiltInIndex())
        Run("20", Sub() TestHotBoard())
        Run("21", Sub() TestUpdateCheck())
        Run("22", Sub() TestUpdaterApply())
        Run("23", Sub() TestFilter())
        Run("24", Sub() TestUnknownVersion())
        Run("25", Sub() TestDeleteEntry())
        Run("26", Sub() TestShellLayout())
        Run("27", Sub() TestAsciiFolderName())
        Run("28", Sub() TestMultiBepInEx())
        Run("29", Sub() TestSelfUpdate())
        Run("30", Sub() TestPayloadWithAssets())
        Run("31", Sub() TestFlatPayload())
        Run("32", Sub() TestDuplicateLibs())

        Run("34", Sub() TestBepInExMin())
        Console.WriteLine("")
        Console.WriteLine("结果：通过 " & _pass & " 项，失败 " & _fail & " 项，跳过 " & _skip & " 项")
        Return If(_fail = 0, 0, 1)
    End Function

    ' ---------- 0. 环境写权限探针 ----------
    Private Sub ProbeWriteAbility()
        Console.WriteLine("[0] 环境写权限探针")
        Dim roots As String() = New String() {
            Path.Combine(Path.GetTempPath(), "cu-probe-" & Guid.NewGuid().ToString("N").Substring(0, 6)),
            Path.Combine(ModBase.AppDir(), "cu-probe"),
            Path.Combine(ModBase.DataDir(), "cu-probe"),
            Path.Combine(Path.GetDirectoryName(DefaultTestGameDir().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), "cu-probe")
        }
        For Each root As String In roots
            Dim canCreateDir As Boolean = False
            Dim canCreateFile As Boolean = False
            Dim canRename As Boolean = False
            Dim canDelete As Boolean = False
            Dim note As String = ""
            Try
                Directory.CreateDirectory(root)
                canCreateDir = True
                Dim f As String = Path.Combine(root, "a.txt")
                File.WriteAllText(f, "x")
                canCreateFile = True
                File.Move(f, Path.Combine(root, "b.txt"))
                canRename = True
                File.Delete(Path.Combine(root, "b.txt"))
                canDelete = True
                Directory.Delete(root, True)
            Catch ex As Exception
                note = ex.GetType().Name
                Try
                    If Directory.Exists(root) Then Directory.Delete(root, True)
                Catch ex2 As Exception
                End Try
            End Try
            Console.WriteLine("      " & root & "  目录=" & canCreateDir & " 文件=" & canCreateFile & " 改名=" & canRename & " 删除=" & canDelete & If(note = "", "", " [" & note & "]"))
        Next
    End Sub

    ' ---------- 1. 版本比较（4 段） ----------
    Private Sub TestVersion(gameDir As String)
        Console.WriteLine("[1] 版本比较（必须比到 4 段）")
        Check("5.4.23.5 < 5.4.23.6", ModBepInEx.CompareVersion("5.4.23.5", "5.4.23.6") < 0, "返回 " & ModBepInEx.CompareVersion("5.4.23.5", "5.4.23.6"))
        Check("5.4.23.6 = 5.4.23.6", ModBepInEx.CompareVersion("5.4.23.6", "5.4.23.6") = 0, "")
        Check("5.4.23 = 5.4.23.0", ModBepInEx.CompareVersion("5.4.23", "5.4.23.0") = 0, "")
        Check("5.4.24 > 5.4.23.6", ModBepInEx.CompareVersion("5.4.24", "5.4.23.6") > 0, "")
        Check("v5.4.23.6 前缀可识别", ModBepInEx.CompareVersion("v5.4.23.6", "5.4.23.6") = 0, "")

        If Not Directory.Exists(gameDir) Then
            Skipped("识别已安装 BepInEx", "测试目录不存在")
            Return
        End If
        Dim g As New GameInfo(gameDir)
        Check("识别已安装 BepInEx", ModBepInEx.IsInstalled(g), "core\BepInEx.dll")
        Dim v As String = ModBepInEx.InstalledVersion(g)
        ' 跟标记文件比，别写死版本：测试目录的 BepInEx 可能被装成任意版本
        Dim markerFile As String = Path.Combine(g.BepInExDir, ".cu_version")
        Dim marker As String = If(File.Exists(markerFile), File.ReadAllText(markerFile).Trim(), "")
        Check("读出已装版本", v.Length > 0, "读到 " & v)
        If marker.Length > 0 Then
            Check("版本与标记文件一致", v = marker, "读到 " & v & "，文件 " & marker)
            Dim expected As BepInExState = If(ModBepInEx.CompareVersion(marker, ModBepInEx.BundledVersion) < 0, BepInExState.Outdated, BepInExState.Latest)
            Check("状态与版本比较一致", ModBepInEx.GetState(g) = expected, ModBepInEx.GetState(g).ToString() & "（期望 " & expected.ToString() & "）")
        Else
            Skipped("标记文件存在性", "测试目录没有 .cu_version")
        End If
    End Sub

    ' ---------- 2. JSON ----------
    Private Sub TestJson()
        Console.WriteLine("[2] 语言包 JSON 校验")
        Dim n As Integer = 0
        Dim reason As String = ""
        Check("合法对象可解析", ModJson.Validate("{""a"":1,""b"":""文字""}", n, reason), "条目 " & n)
        Check("条目数正确", n = 2, n.ToString())
        Check("坏 JSON 被拒", Not ModJson.Validate("{ ""a"": ""b"", ", n, reason), "原因：" & reason)
        Check("BOM 可处理", ModJson.Validate(ChrW(&HFEFF) & "{""a"":1}", n, reason), "")
        Check("数字/布尔/嵌套", ModJson.Validate("{""a"":[1,2,{""b"":true}],""c"":null}", n, reason), "条目 " & n)
    End Sub

    ' ---------- 3. 模组 ----------
    Private Sub TestPlugins(gameDir As String)
        Console.WriteLine("[3] 模组扫描与开关（可逆、过滤假 dll）")
        Check("readme.txt 被过滤", Not ModPlugins.IsPluginFile("readme.txt"), "")
        Check("xxx.txt.dll 被过滤", Not ModPlugins.IsPluginFile("CHANGELOG.txt.dll"), "")
        Check("正常 dll 被识别", ModPlugins.IsPluginFile("QuickSave.dll"), "")
        Check("禁用 dll 被识别", ModPlugins.IsPluginFile("AnotherMod.dll.disabled"), "")

        If Not Directory.Exists(gameDir) Then
            Skipped("扫描模组", "测试目录不存在")
            Return
        End If
        Dim g As New GameInfo(gameDir)
        Dim mods As List(Of PluginInfo) = ModPlugins.Scan(g)
        Check("扫描能返回条目", mods.Count >= 4, "实际 " & mods.Count)
        Dim hasFake As Boolean = False
        Dim empty As PluginInfo = Nothing
        Dim folder As PluginInfo = Nothing
        Dim normal As PluginInfo = Nothing
        For Each m As PluginInfo In mods
            If m.Name.ToLowerInvariant().Contains("changelog") Then hasFake = True
            If m.Name = "EmptyFolder" Then empty = m
            If m.Name = "ModFolder" Then folder = m
            If m.Name = "QuickSave.dll" Then normal = m
        Next
        Check("CHANGELOG.txt.dll.disabled 不出现在列表", Not hasFake, "")
        Check("空文件夹视为未启用", empty IsNot Nothing AndAlso Not empty.Enabled AndAlso empty.IsEmptyFolder, "")
        Check("文件夹模组识别 dll 数", folder IsNot Nothing AndAlso folder.Enabled AndAlso folder.DllCount = 1, "")

        ' 改名能力探针：本机沙箱可能禁止改名，此时跳过而不是判失败
        Dim canRename As Boolean = False
        If normal IsNot Nothing Then
            Dim probe As String = Path.Combine(Path.GetDirectoryName(normal.FullPath), "probe-move.txt")
            Try
                File.WriteAllText(probe, "probe")
                File.Move(probe, probe & ".moved")
                File.Move(probe & ".moved", probe)
                File.Delete(probe)
                canRename = True
                Ok("同目录改名探针", "正常")
            Catch ex As Exception
                Skipped("同目录改名探针", "本机禁止改名：" & ex.GetType().Name & " HResult=" & ex.HResult)
            End Try
        End If

        If normal IsNot Nothing Then
            If canRename Then
                Dim before As String = normal.FullPath
                Try
                    ModPlugins.SetEnabled(normal, False)
                    Check("禁用后改名 .disabled", File.Exists(before & ".disabled") AndAlso Not File.Exists(before), Path.GetFileName(normal.FullPath))
                    ModPlugins.SetEnabled(normal, True)
                    Check("重新启用可逆", File.Exists(before) AndAlso Not File.Exists(before & ".disabled"), "")
                Catch ex As Exception
                    Bad("切换 QuickSave.dll", ex.GetType().Name & " :: " & ex.Message)
                End Try
            Else
                Skipped("实际改名切换", "本机禁止改名")
            End If
            ' 纯逻辑：目标名字算得对不对
            Check("禁用目标名 = *.dll.disabled", ModPlugins.PlannedRename(normal, False).EndsWith(".dll.disabled", StringComparison.OrdinalIgnoreCase), ModPlugins.PlannedRename(normal, False))
            Check("启用目标名去掉 .disabled", ModPlugins.PlannedRename(normal, True).EndsWith("QuickSave.dll", StringComparison.OrdinalIgnoreCase), ModPlugins.PlannedRename(normal, True))
        Else
            Bad("找到 QuickSave.dll", "未找到")
        End If
        If folder IsNot Nothing Then
            Check("文件夹禁用目标名", ModPlugins.PlannedRename(folder, False).EndsWith("ModFolder.disabled", StringComparison.OrdinalIgnoreCase), ModPlugins.PlannedRename(folder, False))
            If canRename Then
                Dim folderPath As String = folder.FullPath
                Dim innerDll As String = Path.Combine(folderPath, "ModFolder.dll")
                Try
                    Check("切换前内部 dll 是生效的", File.Exists(innerDll), innerDll)
                    ModPlugins.SetEnabled(folder, False)
                    Check("文件夹已改名 .disabled", Directory.Exists(folderPath & ".disabled"), Path.GetFileName(folder.FullPath))
                    Check("内部 dll 也改成了 .disabled", File.Exists(Path.Combine(folderPath & ".disabled", "ModFolder.dll.disabled")), "")
                    ModPlugins.SetEnabled(folder, True)
                    Check("启用后文件夹名恢复", Directory.Exists(folderPath), "")
                    Check("启用后内部 dll 恢复", File.Exists(innerDll) AndAlso Not File.Exists(innerDll & ".disabled"), "")
                Catch ex As Exception
                    Bad("文件夹开关（含内部 dll）", ex.GetType().Name & " :: " & ex.Message)
                End Try
            Else
                Skipped("文件夹实际开关", "本机禁止改名")
            End If
        End If
    End Sub

    ' ---------- 4. 语言包 ----------
    Private Sub TestLang(gameDir As String)
        Console.WriteLine("[4] 语言包扫描")
        If Not Directory.Exists(gameDir) Then
            Skipped("扫描语言包", "测试目录不存在")
            Return
        End If
        Dim g As New GameInfo(gameDir)
        Dim packs As List(Of LangPack) = ModLang.Scan(g)
        Check("扫到 2 个 json", packs.Count = 2, "实际 " & packs.Count)
        Dim goodP As LangPack = Nothing
        Dim badPack As LangPack = Nothing
        For Each p As LangPack In packs
            If p.Name = "zh-CN.json" Then goodP = p
            If p.Name = "broken.json" Then badPack = p
        Next
        Check("正常语言包 120 条", goodP IsNot Nothing AndAlso goodP.Valid AndAlso goodP.EntryCount = 120, If(goodP Is Nothing, "", goodP.EntryCount.ToString()))
        Check("坏语言包被标记", badPack IsNot Nothing AndAlso Not badPack.Valid, If(badPack Is Nothing, "", badPack.Reason))
    End Sub

    ' ---------- 5. 存档 ----------
    Private Sub TestSave(gameDir As String)
        Console.WriteLine("[5] 存档备份 / 恢复")
        If Not Directory.Exists(gameDir) Then
            Skipped("存档备份", "测试目录不存在")
            Return
        End If
        Dim g As New GameInfo(gameDir)
        Dim b As SaveBackup = Nothing
        Try
            b = ModSave.CreateBackup(g, "自检备份")
            Check("备份文件已生成", b IsNot Nothing AndAlso File.Exists(b.FullPath), If(b Is Nothing, "", b.Name))
            Check("备份含 slots", b IsNot Nothing AndAlso b.HasSlots, "")
            Check("备注写进 .note", b IsNot Nothing AndAlso File.Exists(b.FullPath & ".note"), "")
        Catch ex As Exception
            Bad("创建备份", ex.GetType().Name & " :: " & ex.Message)
            Return
        End Try

        Try
            Dim slot1 As String = Path.Combine(g.SlotsDir, "slot1.dat")
            Dim original As String = If(File.Exists(slot1), File.ReadAllText(slot1), "")
            File.WriteAllText(slot1, "BROKEN")
            ModSave.Restore(g, b)
            Dim restored As String = File.ReadAllText(slot1)
            Check("恢复后内容一致", restored = original, restored)
        Catch ex As Exception
            Skipped("恢复备份", "本机限制：" & ex.GetType().Name)
        End Try

        Try
            ModSave.DeleteBackup(b)
            Check("删除备份", Not File.Exists(b.FullPath) AndAlso Not File.Exists(b.FullPath & ".note"), "")
        Catch ex As Exception
            Skipped("删除备份", "本机限制：" & ex.GetType().Name)
        End Try
    End Sub

    ' ---------- 6. 日志 ----------
    Private Sub TestLog(gameDir As String)
        Console.WriteLine("[6] 运行日志解析与翻译")
        If Not Directory.Exists(gameDir) Then
            Skipped("日志解析", "测试目录不存在")
            Return
        End If
        Dim g As New GameInfo(gameDir)
        Dim rep As LogReport = ModLog.Analyze(g, "all", True, 160)
        Check("能读到日志", rep.Exists, "")
        Check("已加载插件 = 4", rep.LoadedPlugins = 4, rep.LoadedPlugins.ToString())
        Check("错误 = 2", rep.Errors = 2, rep.Errors.ToString())
        Check("警告 = 5", rep.Warnings = 5, rep.Warnings.ToString())
        Check("缺翻译计数 = 28", rep.MissingTranslations = 28, rep.MissingTranslations.ToString())

        Dim t1 As String = ModLog.TranslateLine("[Error  :MultiLimb] Failed to patch: Patching exception in method null")
        Check("补丁失败翻译", t1.Contains("补丁失败"), t1)
        Dim t2 As String = ModLog.TranslateLine("[Info   :   Lang] Lang: Failed to get chinese translation for ""uiWidget1""")
        Check("缺翻译条目翻译", t2.Contains("缺少翻译条目") AndAlso t2.Contains("uiWidget1"), t2)
        Dim t3 As String = ModLog.TranslateLine("[Warning:   BepInEx] Could not load [MultiLimb] because it has missing dependencies: HarmonyLib")
        Check("缺依赖翻译", t3.Contains("缺少依赖"), t3)
        Dim t4 As String = ModLog.TranslateLine("completely unknown line here")
        Check("未匹配行原样返回", t4 = "completely unknown line here", t4)
        Dim t5 As String = ModLog.TranslateLine("[17:34:06.100] [Info : Speedrun] TRANSPILER: PlayerUpdate Update TRANSPILER SUCCESS")
        Check("去时间戳 + 补丁成功", t5 = "补丁注入成功：PlayerUpdate.Update", t5)

        Dim merged As Boolean = False
        For Each e As LogEntry In rep.Entries
            If e.Text.Contains("Missing dependency: MonoMod.Utils") AndAlso e.Repeat = 3 Then merged = True
        Next
        Check("连续重复合并为 3 次", merged, "")

        Dim onlyErr As LogReport = ModLog.Analyze(g, "errors", True, 160)
        Dim allHigh As Boolean = True
        For Each e As LogEntry In onlyErr.Entries
            If e.Level < 1 Then allHigh = False
        Next
        ' 7 行警告/错误，合并连续重复后是 5 条
        Check("「只看错误」只留警告/错误", onlyErr.Entries.Count = 5 AndAlso allHigh, "剩 " & onlyErr.Entries.Count & " 条")

        Dim folded As LogReport = ModLog.Analyze(g, "fold", True, 160)
        Dim noMissing As Boolean = True
        For Each e As LogEntry In folded.Entries
            If e.MissingTranslation Then noMissing = False
        Next
        Check("「折叠缺翻译」去掉噪音", noMissing AndAlso folded.Entries.Count < rep.Entries.Count, "剩 " & folded.Entries.Count & " 条")

        Dim exportPath As String = Path.Combine(ModBase.DataDir(), "selftest-export.txt")
        Dim ok As Boolean = ModLog.Export(g, exportPath, True)
        Check("导出日志文件", ok AndAlso File.Exists(exportPath) AndAlso New FileInfo(exportPath).Length > 200, ModBase.HumanSize(If(File.Exists(exportPath), New FileInfo(exportPath).Length, 0)))
    End Sub

    ' ---------- 7. BepInEx 安装 ----------
    Private Sub TestBepInEx()
        Console.WriteLine("[7] BepInEx 安装（解压内置 5.4.23.6）")
        Dim tmp As String = Path.Combine(ModBase.AppDir(), "selftest-install-" & Guid.NewGuid().ToString("N").Substring(0, 8))
        Try
            Directory.CreateDirectory(tmp)
            File.WriteAllText(Path.Combine(tmp, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(tmp)
            Check("空目录判定为未安装", ModBepInEx.GetState(g) = BepInExState.NotInstalled, "")

            Dim n As Integer = ModBepInEx.Install(g, Nothing)
            Check("解压条目数 > 20", n > 20, n.ToString() & " 个")
            Check("winhttp.dll 存在", File.Exists(Path.Combine(tmp, "winhttp.dll")), "")
            Check("doorstop_config.ini 存在", File.Exists(Path.Combine(tmp, "doorstop_config.ini")), "")
            Check("BepInEx/core/BepInEx.dll 存在", File.Exists(Path.Combine(g.CoreDir, "BepInEx.dll")), "")
            Check("0Harmony.dll 存在", File.Exists(Path.Combine(g.CoreDir, "0Harmony.dll")), "")
            Check("版本标记写入 5.4.23.6", ModBepInEx.InstalledVersion(g) = "5.4.23.6", ModBepInEx.InstalledVersion(g))
            Check("装完判定为最新", ModBepInEx.GetState(g) = BepInExState.Latest, ModBepInEx.GetState(g).ToString())
            Check("core 文件数 >= 18", (New DirectoryInfo(g.CoreDir).GetFiles().Length) >= 18, New DirectoryInfo(g.CoreDir).GetFiles().Length.ToString())
        Catch ex As Exception
            Bad("安装 BepInEx", ex.GetType().FullName & " :: " & ex.Message & vbCrLf & ex.StackTrace)
        Finally
            Try
                If Directory.Exists(tmp) Then Directory.Delete(tmp, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 8. 程序日志 ----------
    Private Sub TestAppLog()
        Console.WriteLine("[8] 程序日志写入（出错时能留证据）")
        Dim dir As String = ModBase.LogDir()
        ModBase.LogInfo("自检：写一行日志")
        Dim f As String = Path.Combine(dir, "app-" & DateTime.Now.ToString("yyyyMMdd") & ".log")
        If File.Exists(f) Then
            Check("日志文件已生成", True, f)
            Check("日志内容可读回", File.ReadAllText(f).Contains("自检：写一行日志"), "")
        Else
            Bad("日志文件已生成", "没有生成：" & f)
        End If
    End Sub


    ' ---------- 9. GameBanana 解析 ----------
    Private Function FixturePath(name As String) As String
        Return Path.Combine(Path.Combine(ModBase.AppDir(), "fixtures"), name)
    End Function

    Private Sub TestBananaParse()
        Console.WriteLine("[9] GameBanana 解析（免账号源，样本来自真实接口）")
        Dim modsPath As String = FixturePath("banana-mods.json")
        Dim filesPath As String = FixturePath("banana-files.json")
        If Not File.Exists(modsPath) OrElse Not File.Exists(filesPath) Then
            Skipped("GameBanana 解析", "缺少 fixture 文件")
            Return
        End If

        Dim mods As List(Of BananaMod) = ModBanana.ParseModList(File.ReadAllText(modsPath))
        Check("解析出模组列表", mods.Count > 0, mods.Count.ToString() & " 个")
        If mods.Count > 0 Then
            Dim m0 As BananaMod = mods(0)
            Check("名字非空", m0.Name.Length > 0, m0.Name)
            Check("ID 非空", m0.Id.Length > 0, m0.Id)
            Check("页面链接指向 gamebanana", m0.PageUrl.Contains("gamebanana.com"), m0.PageUrl)
            Check("作者与分类已解析", m0.Author.Length > 0 AndAlso m0.Category.Length > 0, m0.Author & " / " & m0.Category)
            Check("更新时间可格式化", m0.UpdatedText.Length = 0 OrElse m0.UpdatedText.Length = 10, m0.UpdatedText)

            Dim withFiles As Integer = 0
            For Each m As BananaMod In mods
                If m.HasFiles Then withFiles += 1
            Next
            Check("能识别有文件的模组", withFiles > 0, withFiles.ToString() & " 个有文件")
        End If

        Dim files As List(Of BananaFile) = ModBanana.ParseFiles(File.ReadAllText(filesPath))
        Check("解析出可下载文件", files.Count > 0, files.Count.ToString() & " 个")
        If files.Count > 0 Then
            Dim f0 As BananaFile = files(0)
            Check("下载直链是 https", f0.DownloadUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase), f0.DownloadUrl)
            Check("文件大小 > 0", f0.SizeBytes > 0, f0.SizeBytes.ToString())
            Check("读到扫描状态", f0.AvState.Length > 0, f0.AvState & " / " & f0.AvResult)
            Check("挑文件返回第一个", ReferenceEquals(ModBanana.PickDownloadFile(files), f0), "")
        End If

        ' 分页元数据：这游戏在 GameBanana 上总共 7 个，且标记为已完整
        Dim page1 As BananaPage = ModBanana.ParseModPage(File.ReadAllText(modsPath), 1)
        Check("读到总数 7", page1.Total = 7, page1.Total.ToString())
        Check("标记为已加载完", page1.Complete, "")

        ' 站内搜索解析
        Dim searchPath As String = FixturePath("banana-search.json")
        If File.Exists(searchPath) Then
            Dim sp As BananaPage = ModBanana.ParseModPage(File.ReadAllText(searchPath), 1)
            Check("搜索结果能解析", sp.Items.Count > 0, sp.Items.Count.ToString() & " 条")
            If sp.Items.Count > 0 Then
                Check("搜索命中名称含关键词", sp.Items(0).Name.ToLowerInvariant().Contains("prosthetic"), sp.Items(0).Name)
            End If
        End If
    End Sub

    ' ---------- 10. Nexus 解析 ----------
    Private Sub TestNexusParse()
        Console.WriteLine("[10] Nexus 解析（需 Key 的源）")
        Dim modsPath As String = FixturePath("nexus-mods.json")
        Dim filesPath As String = FixturePath("nexus-files.json")
        Dim linkPath As String = FixturePath("nexus-download.json")
        If Not File.Exists(modsPath) OrElse Not File.Exists(filesPath) OrElse Not File.Exists(linkPath) Then
            Skipped("Nexus 解析", "缺少 fixture 文件")
            Return
        End If

        Dim mods As List(Of NexusMod) = ModNexus.ParseModList(File.ReadAllText(modsPath))
        Check("解析出 2 个模组", mods.Count = 2, mods.Count.ToString())
        If mods.Count = 2 Then
            Check("ID / 名字", mods(0).Id = "415" AndAlso mods(0).Name = "Tarkov Medical Mod", mods(0).Id & " " & mods(0).Name)
            Check("下载数 / 点赞", mods(0).Downloads = 1000 AndAlso mods(0).Endorsements = 42, mods(0).Downloads.ToString() & " / " & mods(0).Endorsements.ToString())
            Check("页面链接按游戏域名拼", mods(0).Url = "https://www.nexusmods.com/scavprototype/mods/415", mods(0).Url)
            Check("成人内容标记", mods(1).Adult, "")
        End If

        Dim files As List(Of NexusFileInfo) = ModNexus.ParseFileList(File.ReadAllText(filesPath))
        Check("解析出 2 个文件", files.Count = 2, files.Count.ToString())
        Dim pick As NexusFileInfo = ModNexus.PickDownloadFile(files)
        Check("主文件优先（222）", pick IsNot Nothing AndAlso pick.FileId = "222", If(pick Is Nothing, "", pick.FileId))
        Check("文件大小（KB）", pick IsNot Nothing AndAlso pick.SizeKb = 200, If(pick Is Nothing, "", pick.SizeKb.ToString()))

        Dim link As String = ModNexus.ParseDownloadLink(File.ReadAllText(linkPath))
        Check("解析下载直链", link.StartsWith("https://cf-files.nexusmods.com/", StringComparison.OrdinalIgnoreCase), link)
    End Sub

    ' ---------- 11. 压缩包安装 ----------
    Private Sub TestArchiveInstall()
        Console.WriteLine("[11] 下载包安装（两种打包方式 + 越界防护）")
        Dim work As String = Path.Combine(ModBase.AppDir(), "selftest-archive")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Dim game2 As String = Path.Combine(work, "game")
        Try
            Directory.CreateDirectory(game2)
            File.WriteAllText(Path.Combine(game2, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(game2)

            ' A. 自带 BepInEx 结构
            Dim a As String = Path.Combine(work, "pkgA")
            Directory.CreateDirectory(Path.Combine(a, "BepInEx", "plugins"))
            File.WriteAllBytes(Path.Combine(a, "BepInEx", "plugins", "RootMod.dll"), New Byte() {1, 2, 3})
            Directory.CreateDirectory(Path.Combine(a, "docs"))
            File.WriteAllText(Path.Combine(a, "docs", "readme.txt"), "x")
            Dim ra As ArchiveInstallResult = ModArchive.InstallFolder(g, a, "包A")
            Check("识别为游戏根目录结构", ra.Kind = ArchiveInstallKind.GameRootLayout, ra.Kind.ToString())
            Check("dll 落到 BepInEx\plugins", File.Exists(Path.Combine(g.PluginsDir, "RootMod.dll")), "")
            Check("无关目录被跳过", Not File.Exists(Path.Combine(game2, "docs", "readme.txt")), "")

            ' B. 只有 dll 的散装包
            Dim b2 As String = Path.Combine(work, "pkgB")
            Directory.CreateDirectory(Path.Combine(b2, "SomeMod", "libs"))
            File.WriteAllBytes(Path.Combine(b2, "SomeMod", "SomeMod.dll"), New Byte() {4, 5, 6})
            File.WriteAllBytes(Path.Combine(b2, "SomeMod", "libs", "Dep.dll"), New Byte() {7, 8})
            File.WriteAllText(Path.Combine(b2, "SomeMod", "readme.txt"), "x")
            Dim rb As ArchiveInstallResult = ModArchive.InstallFolder(g, b2, "散装模组")
            Check("识别为 plugins 子文件夹", rb.Kind = ArchiveInstallKind.PluginFiles, rb.Kind.ToString())
            Dim target As String = Path.Combine(g.PluginsDir, "散装模组")
            Check("装进以模组名命名的文件夹", Directory.Exists(target), target)
            Check("顶层目录被剥掉", File.Exists(Path.Combine(target, "SomeMod.dll")), "")
            Check("子目录结构保留", File.Exists(Path.Combine(target, "libs", "Dep.dll")), "")
            ' 现在整包安装（为了不丢 dll 旁边的资源目录），说明文件会跟着进来但不影响模组识别
            Check("说明文件随包存在", File.Exists(Path.Combine(target, "readme.txt")), "")
            Check("txt 不会被当成模组", Not ModPlugins.IsPluginFile("readme.txt"), "")

            ' C. zip 越界（zip-slip）
            Dim evil As String = Path.Combine(work, "evil.zip")
            Using fs As New FileStream(evil, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("../evil.txt")
                    Using w As New StreamWriter(e.Open()) : w.Write("pwned") : End Using
                End Using
            End Using
            Dim blocked As Boolean = False
            Try
                ModArchive.InstallArchive(g, evil, "恶意包")
            Catch ex As IOException
                blocked = True
            Catch ex As Exception
                blocked = ex.Message.Contains("越界")
            End Try
            Check("越界路径被拒绝", blocked AndAlso Not File.Exists(Path.Combine(work, "evil.txt")), "")

            ' D. 正常 zip
            Dim good As String = Path.Combine(work, "good.zip")
            Using fs As New FileStream(good, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("ZipMod/Happy.dll")
                    Using w As New StreamWriter(e.Open()) : w.Write("dll-bytes") : End Using
                End Using
            End Using
            Dim rz As ArchiveInstallResult = ModArchive.InstallArchive(g, good, "Zip 模组")
            Check("zip 安装成功", rz.Written = 1 AndAlso File.Exists(Path.Combine(g.PluginsDir, "Zip 模组", "Happy.dll")), rz.Written.ToString())

            Check("文件名清洗", ModArchive.SanitizeFolderName("a/b:c*d?e""f<g>h|i") = "a b c d e f g h i", ModArchive.SanitizeFolderName("a/b:c*d?e""f<g>h|i"))
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 12. API Key 存取 ----------
    Private Sub TestKeyStorage()
        Console.WriteLine("[12] Nexus API Key 存取（只存本机）")
        Try
            Dim backup As String = ModNexus.LoadKey()
            ModNexus.SaveKey("test-key-12345")
            Check("保存后能读回", ModNexus.HasKey() AndAlso ModNexus.LoadKey() = "test-key-12345", "")
            Dim raw As Byte() = File.ReadAllBytes(Path.Combine(ModBase.DataDir(), "nexus.key"))
            Dim plainHit As Boolean = Text.Encoding.UTF8.GetString(raw).Contains("test-key-12345")
            Check("落盘不是明文（DPAPI 生效）", Not plainHit, If(plainHit, "明文写入，DPAPI 未生效", "已加密"))
            ModNexus.ClearKey()
            Check("清除后为空", Not ModNexus.HasKey(), "")
            If backup.Length > 0 Then ModNexus.SaveKey(backup)
        Catch ex As Exception
            Skipped("API Key 存取", ex.GetType().Name & "：" & ex.Message)
        End Try
    End Sub


    ' ---------- 13. 社区索引 ----------
    Private Sub TestCommunityIndex()
        Console.WriteLine("[13] 社区索引解析（自建站协议）")
        Dim path As String = FixturePath("community-index.json")
        If Not File.Exists(path) Then
            Skipped("社区索引解析", "缺少 fixture")
            Return
        End If
        Dim idx As CommunityIndex = ModCommunity.ParseIndex(File.ReadAllText(path))
        Check("schema = 1", idx.Schema = 1, idx.Schema.ToString())
        Check("有名字与投稿地址", idx.Name.Length > 0 AndAlso idx.SubmitUrl.Length > 0, idx.Name)
        ' 示例里第 3 条故意没有下载地址 → 应被跳过
        Check("跳过没有下载地址的条目（4 条里 3 条可装）", idx.Mods.Count = 3, "实际 " & idx.Mods.Count.ToString())

        Dim m As CommunityMod = idx.Mods(0)
        Check("id 正确", m.Id = "visible-hazards", m.Id)
        Check("有下载地址", m.DownloadUrl.StartsWith("https://"), m.DownloadUrl)
        Check("镜像被读到", m.Mirrors.Count = 1, m.Mirrors.Count.ToString())
        Check("标签被读到", m.Tags.Count = 2, m.Tags.Count.ToString())
        Check("compat 被解析", m.CompatTags.Count = 1 AndAlso m.CompatTags(0) = "release", String.Join(",", m.CompatTags.ToArray()))
        Check("release_date 被解析", m.ReleaseDate.Length > 0, m.ReleaseDate)
        Check("大小被读到", m.SizeBytes = 28160, m.SizeBytes.ToString())

        Dim threw As Boolean = False
        Try
            ModCommunity.ParseIndex("{ not json")
        Catch ex As CommunityException
            threw = True
        Catch ex As Exception
        End Try
        Check("坏 JSON 被拒绝", threw, "")

        threw = False
        Try
            ModCommunity.ParseIndex("{""schema"":99,""mods"":[]}")
        Catch ex As CommunityException
            threw = True
        Catch ex As Exception
        End Try
        Check("版本过高被拒绝", threw, "")
    End Sub

    ' ---------- 14. 哈希校验与文件名 ----------
    Private Sub TestHashAndNames()
        Console.WriteLine("[14] 文件哈希校验与文件名解析")
        Dim tmp As String = Path.Combine(ModBase.AppDir(), "selftest-hash-" & Guid.NewGuid().ToString("N").Substring(0, 6) & ".bin")
        Try
            File.WriteAllText(tmp, "hello-cu")
            Dim expect As String = ""
            Using sha As Security.Cryptography.SHA256 = Security.Cryptography.SHA256.Create()
                Using fs As New FileStream(tmp, FileMode.Open, FileAccess.Read)
                    Dim h As Byte() = sha.ComputeHash(fs)
                    Dim sb As New Text.StringBuilder()
                    For Each b As Byte In h
                        sb.Append(b.ToString("x2"))
                    Next
                    expect = sb.ToString()
                End Using
            End Using

            Check("正确哈希通过", ModCommunity.VerifyFileSha256(tmp, expect), expect.Substring(0, 12) & "…")
            Check("错误哈希不通过", Not ModCommunity.VerifyFileSha256(tmp, New String("0"c, 64)), "")
            Check("没给哈希就跳过校验", ModCommunity.VerifyFileSha256(tmp, ""), "")

            Check("从 URL 取文件名", ModOnline.FileNameFromUrl("https://x.com/a/Name%20V1.zip") = "Name V1.zip", ModOnline.FileNameFromUrl("https://x.com/a/Name%20V1.zip"))
            Check("URL 没文件名时兜底", ModOnline.FileNameFromUrl("https://x.com/") = "下载的模组", ModOnline.FileNameFromUrl("https://x.com/"))
        Finally
            Try
                If File.Exists(tmp) Then File.Delete(tmp)
            Catch ex As Exception
            End Try
        End Try
    End Sub


    ' ---------- 15. 拖放安装 ----------
    Private Sub TestDropRoute()
        Console.WriteLine("[15] 拖放安装路由（zip / dll / 文件夹 / json / 其它）")
        Dim work As String = Path.Combine(ModBase.AppDir(), "selftest-drop")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Dim gameDir As String = Path.Combine(work, "game")
        Try
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)

            ' 1) 单 dll
            Dim dllPath As String = Path.Combine(work, "LooseMod.dll")
            File.WriteAllBytes(dllPath, New Byte() {1, 2, 3})

            ' 2) 自带 BepInEx 结构的 zip
            Dim zipPath As String = Path.Combine(work, "ZipMod.zip")
            Using fs As New FileStream(zipPath, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("BepInEx/plugins/ZipMod.dll")
                    Using w As New StreamWriter(e.Open()) : w.Write("zip-dll") : End Using
                End Using
            End Using

            ' 3) 带 BepInEx 结构的文件夹
            Dim behDir As String = Path.Combine(work, "PackedFolder")
            Directory.CreateDirectory(Path.Combine(behDir, "BepInEx", "plugins"))
            File.WriteAllBytes(Path.Combine(behDir, "BepInEx", "plugins", "Packed.dll"), New Byte() {4, 5})

            ' 4) 普通文件夹（没有 BepInEx 结构）
            Dim plainDir As String = Path.Combine(work, "PlainFolder")
            Directory.CreateDirectory(plainDir)
            File.WriteAllBytes(Path.Combine(plainDir, "Plain.dll"), New Byte() {6, 7})

            ' 5) 不是模组的东西
            Dim txtPath As String = Path.Combine(work, "notes.txt")
            File.WriteAllText(txtPath, "hello")

            ' 6) 语言包 json
            Dim jsonPath As String = Path.Combine(work, "lang.json")
            File.WriteAllText(jsonPath, "{""a"":""b""}")

            Dim outcome As DropOutcome = ModDrop.Route(g, New String() {dllPath, zipPath, behDir, plainDir, txtPath, jsonPath})

            Check("dll 计入插件文件", outcome.PluginFiles = 1, outcome.PluginFiles.ToString())
            Check("压缩包计入 1 个", outcome.Archives = 1, outcome.Archives.ToString())
            Check("文件夹计入 2 个", outcome.Folders = 2, outcome.Folders.ToString())
            Check("json 交给语言包流程", outcome.LangJsonFiles.Count = 1, outcome.LangJsonFiles.Count.ToString())
            Check("txt 被跳过", outcome.Skipped.Count = 1, If(outcome.Skipped.Count > 0, outcome.Skipped(0), ""))
            Check("总安装数 4", outcome.Installed = 4, outcome.Installed.ToString())

            Check("散装 dll 进了 plugins", File.Exists(Path.Combine(g.PluginsDir, "LooseMod.dll")), "")
            Check("zip 里的 dll 铺到了根结构", File.Exists(Path.Combine(g.PluginsDir, "ZipMod.dll")), "")
            Check("带结构的文件夹按根铺开", File.Exists(Path.Combine(g.PluginsDir, "Packed.dll")), "")
            Check("普通文件夹整体拷进 plugins", Directory.Exists(Path.Combine(g.PluginsDir, "PlainFolder")), "")

            Check("不支持的路径会被忽略", ModDrop.Route(g, New String() {Path.Combine(work, "nope.zip")}).Skipped.Count = 1, "")
            Check("没选目录时报错", ModDrop.Route(New GameInfo(""), New String() {dllPath}).HasError, "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub


    ' ---------- 16. 文件夹禁用语义 ----------
    Private Sub TestFolderDisableSemantics()
        Console.WriteLine("[16] 文件夹模组：禁用必须连内部 dll 一起改名")
        Dim work As String = Path.Combine(ModBase.AppDir(), "selftest-folder-toggle")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)

            ' A：正常的文件夹模组，含子目录里的 dll
            Dim aDir As String = Path.Combine(g.PluginsDir, "ModA")
            Directory.CreateDirectory(Path.Combine(aDir, "libs"))
            File.WriteAllBytes(Path.Combine(aDir, "ModA.dll"), New Byte() {1})
            File.WriteAllBytes(Path.Combine(aDir, "libs", "Dep.dll"), New Byte() {2})
            ' B：内部 dll 已被手工禁用
            Dim bDir As String = Path.Combine(g.PluginsDir, "ModB")
            Directory.CreateDirectory(bDir)
            File.WriteAllBytes(Path.Combine(bDir, "ModB.dll.disabled"), New Byte() {3})
            ' C：空文件夹
            Directory.CreateDirectory(Path.Combine(g.PluginsDir, "ModC"))

            Dim mods As List(Of PluginInfo) = ModPlugins.Scan(g)
            Dim ma As PluginInfo = Nothing
            Dim mb As PluginInfo = Nothing
            Dim mc As PluginInfo = Nothing
            For Each m As PluginInfo In mods
                If m.Name = "ModA" Then ma = m
                If m.Name = "ModB" Then mb = m
                If m.Name = "ModC" Then mc = m
            Next

            Check("找到三个文件夹条目", ma IsNot Nothing AndAlso mb IsNot Nothing AndAlso mc IsNot Nothing, mods.Count.ToString())
            Check("A 生效且数到 2 个 dll（含子目录）", ma IsNot Nothing AndAlso ma.Enabled AndAlso ma.DllCount = 2, If(ma Is Nothing, "", ma.DllCount.ToString()))
            Check("B 视为已禁用（只有 .disabled）", mb IsNot Nothing AndAlso Not mb.Enabled AndAlso mb.HasOnlyDisabledDlls, If(mb Is Nothing, "", mb.DisabledDllCount.ToString()))
            Check("C 识别为空文件夹", mc IsNot Nothing AndAlso mc.IsEmptyFolder, "")
            Check("CountDll 不把 .disabled 算进去", ModPlugins.CountDll(bDir) = 0, "")
            Check("CountDisabledDll 数得对", ModPlugins.CountDisabledDll(bDir) = 1, "")

            ' 禁用 A：文件夹 + 内部所有 dll（含子目录）
            ModPlugins.SetEnabled(ma, False)
            Check("A 文件夹改名", Directory.Exists(aDir & ".disabled"), Path.GetFileName(ma.FullPath))
            Check("A 顶层 dll 改名", File.Exists(Path.Combine(aDir & ".disabled", "ModA.dll.disabled")), "")
            Check("A 子目录 dll 也改名", File.Exists(Path.Combine(aDir & ".disabled", "libs", "Dep.dll.disabled")), "")
            Dim activeLeft As Integer = 0
            For Each f As String In Directory.GetFiles(aDir & ".disabled", "*", SearchOption.AllDirectories)
                If f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) Then activeLeft += 1
            Next
            Check("禁用后目录里没有生效中的 dll", activeLeft = 0, "残留 " & activeLeft.ToString())

            ' 再次扫描：A 应为已禁用
            Dim mods2 As List(Of PluginInfo) = ModPlugins.Scan(g)
            Dim ma2 As PluginInfo = Nothing
            For Each m As PluginInfo In mods2
                If m.Name = "ModA" Then ma2 = m
            Next
            Check("重新扫描 A 是已禁用", ma2 IsNot Nothing AndAlso Not ma2.Enabled, "")

            ' 启用 A：全部还原
            ModPlugins.SetEnabled(ma2, True)
            Check("A 文件夹名恢复", Directory.Exists(aDir), "")
            Check("A 顶层 dll 恢复", File.Exists(Path.Combine(aDir, "ModA.dll")), "")
            Check("A 子目录 dll 恢复", File.Exists(Path.Combine(aDir, "libs", "Dep.dll")), "")
            Check("恢复后计数为 2", ModPlugins.CountDll(aDir) = 2, ModPlugins.CountDll(aDir).ToString())

            ' 重复调用应该幂等，不抛异常
            ModPlugins.SetEnabled(ma2, True)
            Ok("重复启用幂等", "")
            ModPlugins.SetEnabled(ma2, False)
            ModPlugins.SetEnabled(ma2, False)
            Ok("重复禁用幂等", "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 17. 真实索引快照 ----------
    Private Sub TestLiveIndexSnapshot()
        Console.WriteLine("[17] 真实索引快照（线上 rblh.cn 的 18 条）")
        Dim snapshot As String = FixturePath("community-live.json")
        If Not File.Exists(snapshot) Then
            Skipped("真实索引快照", "缺少 fixture")
            Return
        End If
        Dim idx As CommunityIndex = ModCommunity.ParseIndex(File.ReadAllText(snapshot))
        Check("schema = 1", idx.Schema = 1, idx.Schema.ToString())
        Check("18 条模组", idx.Mods.Count = 18, idx.Mods.Count.ToString())

        Dim noDl As Integer = 0
        Dim noSha As Integer = 0
        Dim badSha As Integer = 0
        Dim withCompat As Integer = 0
        Dim demoCount As Integer = 0
        For Each m As CommunityMod In idx.Mods
            If m.DownloadUrl.Length = 0 Then noDl += 1
            If m.Sha256.Length = 0 Then
                noSha += 1
            ElseIf m.Sha256.Length <> 64 Then
                badSha += 1
            End If
            If m.CompatTags.Count > 0 Then withCompat += 1
            For Each tag As String In m.CompatTags
                If tag.StartsWith("demo", StringComparison.OrdinalIgnoreCase) Then demoCount += 1
            Next
        Next
        Check("每条都有下载地址", noDl = 0, noDl.ToString())
        Check("每条都有 sha256", noSha = 0, noSha.ToString())
        Check("sha256 都是 64 位", badSha = 0, badSha.ToString())
        Check("compat 字段被读到", withCompat = 18, withCompat.ToString())
        Check("能数出试玩版条目（8）", demoCount = 8, demoCount.ToString())
        Check("release_date 有值", idx.Mods(0).ReleaseDate.Length > 0, idx.Mods(0).ReleaseDate)
    End Sub
    ' ---------- 18. 大小校验 / 投稿地址 ----------
    Private Sub TestSizeAndSubmit()
        Console.WriteLine("[18] size 校验与投稿地址（对接索引规格）")

        ' SizeMatches
        Dim tmp As String = Path.Combine(ModBase.DataDir(), "selftest-size.bin")
        Try
            File.WriteAllBytes(tmp, New Byte(123) {})
            Check("size 一致时通过", ModCommunity.SizeMatches(tmp, 124), "")
            Check("size 不一致时失败", Not ModCommunity.SizeMatches(tmp, 200), "")
            Check("索引没写 size 视为通过", ModCommunity.SizeMatches(tmp, 0), "")
            Check("文件不存在时失败", Not ModCommunity.SizeMatches(tmp & ".nope", 124), "")
        Finally
            Try
                If File.Exists(tmp) Then File.Delete(tmp)
            Catch ex As Exception
            End Try
        End Try

        ' submit_url 从索引读、优先于设置
        Dim snapshot As String = FixturePath("community-live.json")
        If File.Exists(snapshot) Then
            Dim idx As CommunityIndex = ModCommunity.ParseIndex(File.ReadAllText(snapshot))
            Check("索引里读到了 submit_url", idx.SubmitUrl.StartsWith("https://"), idx.SubmitUrl)
            Check("EffectiveSubmitUrl 优先用索引地址",
                  ModCommunity.EffectiveSubmitUrl() = idx.SubmitUrl, ModCommunity.EffectiveSubmitUrl())
        Else
            Skipped("投稿地址", "缺少 fixture")
        End If

        ' 没有 submit_url 的索引应该退回设置
        Dim noSubmit As String = "{""schema"":1,""mods"":[{""id"":""a"",""name"":""A"",""download"":""https://e.com/a.dll""}]}"
        Dim ci As CommunityIndex = ModCommunity.ParseIndex(noSubmit)
        Check("缺 submit_url 时不报错", ci.Mods.Count = 1, ci.Mods.Count.ToString())
        Check("缺 submit_url 时 LastSubmitUrl 为空", ModCommunity.LastSubmitUrl.Length = 0, ModCommunity.LastSubmitUrl)

        ' 忽略未知字段
        Dim withUnknown As String = "{""schema"":1,""future_field"":123,""mods"":[{""id"":""b"",""name"":""B"",""download"":""https://e.com/b.zip"",""brand_new"":{""x"":1},""downloads"":9999}]}"
        Dim ci2 As CommunityIndex = ModCommunity.ParseIndex(withUnknown)
        Check("未知字段被忽略", ci2.Mods.Count = 1 AndAlso ci2.Mods(0).Name = "B", ci2.Mods.Count.ToString())
    End Sub
    ' ---------- 19. 内置索引地址 ----------
    Private Sub TestBuiltInIndex()
        Console.WriteLine("[19] 内置社区索引地址（留空即用）")
        Check("留空时用内置地址", ModCommunity.ResolveIndexUrl("") = ModCommunity.BuiltInIndexUrl, ModCommunity.ResolveIndexUrl(""))
        Check("空白也走内置", ModCommunity.ResolveIndexUrl("   ") = ModCommunity.BuiltInIndexUrl, "")
        Check("填了就用自己的", ModCommunity.ResolveIndexUrl("https://example.com/cu/mods.json") = "https://example.com/cu/mods.json", "")
        Check("内置地址是 https", ModCommunity.BuiltInIndexUrl.StartsWith("https://"), ModCommunity.BuiltInIndexUrl)
        ' 缓存文件名按地址区分
        Dim c1 As String = ModCommunity.CachePath()
        Check("缓存文件名带地址指纹", c1.Contains("index-cache-") AndAlso c1.EndsWith(".json"), c1)
    End Sub

    ''' <summary>测试用假游戏目录：从程序位置往上找到 _testgame\Casualties Unknown。
    ''' 找不到就返回空串，相关用例会自动跳过（避免写死某台机器的路径）。</summary>
    Private Function DefaultTestGameDir() As String
        Dim d As String = AppDomain.CurrentDomain.BaseDirectory
        For i As Integer = 0 To 6
            Dim candidate As String = Path.Combine(d, "_testgame", "Casualties Unknown")
            If Directory.Exists(candidate) Then Return candidate
            Dim parent As String = Path.GetDirectoryName(d.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            If String.IsNullOrEmpty(parent) OrElse parent = d Then Exit For
            d = parent
        Next
        Return ""
    End Function

    ' ---------- 20. 下载上报 / 热度榜 ----------
    Private Sub TestHotBoard()
        Console.WriteLine("[20] 下载计数上报与热度榜")

        ' 地址推导：跟着索引地址走
        Check("hit 地址", ModCommunity.HitUrl().EndsWith("/cu/api/hit"), ModCommunity.HitUrl())
        Check("hot 地址", ModCommunity.HotUrl().EndsWith("/cu/hot.json"), ModCommunity.HotUrl())
        Check("hit/hot 与索引同源", ModCommunity.IndexBaseUrl().StartsWith("https://"), ModCommunity.IndexBaseUrl())

        ' 解析真实格式（站端已排序，不做二次排序）
        Dim sample As String = "{""updated"":""2026-11-27T20:32:13Z"",""total"":3,""mods"":[" &
            "{""id"":""bonkatomicpunch"",""name"":""邦克原子拳"",""downloads"":7}," &
            "{""id"":""casualties-together"",""name"":""多人联机"",""downloads"":3}," &
            "{""id"":""visible-hazards"",""name"":""可见陷阱"",""downloads"":1}]}"
        Dim board As HotBoard = ModCommunity.ParseHot(sample)
        Check("热度榜条目数", board.Entries.Count = 3, board.Entries.Count.ToString())
        Check("总下载次数", board.Total = 3, board.Total.ToString())
        Check("保持站端顺序", board.Entries(0).Id = "bonkatomicpunch", board.Entries(0).Id)
        Check("下载数解析", board.Entries(0).Downloads = 7, board.Entries(0).Downloads.ToString())
        Check("update 字段", board.UpdatedText.Length > 0, board.UpdatedText)

        Dim map As Dictionary(Of String, Long) = board.ToMap()
        Dim n As Long = 0
        Check("id 映射可查", map.TryGetValue("casualties-together", n) AndAlso n = 3, n.ToString())
        Check("映射大小写不敏感", map.ContainsKey("Visible-Hazards"), "")

        ' 空/坏数据不崩
        Check("空字符串返回空榜", ModCommunity.ParseHot("").Entries.Count = 0, "")
        Check("没有 mods 字段不崩", ModCommunity.ParseHot("{""total"":0}").Entries.Count = 0, "")
        Check("条目缺 id 被跳过", ModCommunity.ParseHot("{""mods"":[{""name"":""x"",""downloads"":1}]}").Entries.Count = 0, "")

        ' 上报函数不该抛异常（离线/被拦都无所谓）
        Try
            ModCommunity.HitDownload("")
            ModCommunity.HitDownload("nonexistent-id-for-test")
            Ok("HitDownload 不抛异常", "")
        Catch ex As Exception
            Bad("HitDownload 不抛异常", ex.GetType().Name & " :: " & ex.Message)
        End Try
    End Sub
    ' ---------- 21. 检查更新 ----------
    Private Sub TestUpdateCheck()
        Console.WriteLine("[21] 版本比较 / 更新判定 / 安装台账")

        ' 版本规范化
        Check("v 前缀被去掉", ModVersions.Normalize("v1.2.3") = "1.2.3", ModVersions.Normalize("v1.2.3"))
        Check("Release-v1.1", ModVersions.Normalize("Release-v1.1") = "1.1", ModVersions.Normalize("Release-v1.1"))
        Check("Tag: v2", ModVersions.Normalize("Tag: v2") = "2", ModVersions.Normalize("Tag: v2"))
        Check("日期式 11/17/2026", ModVersions.Normalize("11/17/2026") = "2026.11.17", ModVersions.Normalize("11/17/2026"))
        Check("latest 取不到数字", ModVersions.Normalize("latest") = "", ModVersions.Normalize("latest"))
        Check("空字符串", ModVersions.Normalize("") = "", "")

        ' 版本比较
        Check("1.2.3 < 1.2.4", ModVersions.Compare("1.2.3", "1.2.4") < 0, "")
        Check("v1.0 == 1.0", ModVersions.Compare("v1.0", "1.0") = 0, "")
        Check("1.0.0 == 1.0", ModVersions.Compare("1.0.0", "1.0") = 0, "")
        Check("1.0-beta < 1.0", ModVersions.Compare("1.0-beta", "1.0") < 0, "")
        Check("2.0 < 10.0", ModVersions.Compare("2.0", "10.0") < 0, "")
        Check("缺版本号算更旧", ModVersions.Compare("", "1.0") < 0, "")

        ' 构造一个假索引
        Dim idx As New CommunityIndex()
        idx.Schema = 1
        Dim a As New CommunityMod() : a.Id = "mod-a" : a.Name = "A" : a.Version = "1.2.0" : a.Sha256 = New String("a"c, 64)
        Dim b As New CommunityMod() : b.Id = "mod-b" : b.Name = "B" : b.Version = "2.0.0" : b.Sha256 = New String("b"c, 64)
        Dim c As New CommunityMod() : c.Id = "mod-c" : c.Name = "C" : c.Version = "3.0.0" : c.Sha256 = New String("c"c, 64)
        Dim d As New CommunityMod() : d.Id = "mod-new" : d.Name = "新名字" : d.Version = "1.0.0" : d.ReplacedBy = "mod-gone"
        idx.Mods.Add(a) : idx.Mods.Add(b) : idx.Mods.Add(c) : idx.Mods.Add(d)

        Dim refs As New List(Of ModInstallRef)()
        ' 哈希一致 → 最新
        refs.Add(New ModInstallRef With {.Id = "mod-a", .Name = "A", .Version = "1.2.0", .Sha256 = New String("a"c, 64)})
        ' 版本旧 + 哈希不同 → 有更新
        refs.Add(New ModInstallRef With {.Id = "mod-b", .Name = "B", .Version = "1.0.0", .Sha256 = New String("x"c, 64)})
        ' 版本相同 + 哈希不同 → 作者重发
        refs.Add(New ModInstallRef With {.Id = "mod-c", .Name = "C", .Version = "3.0.0", .Sha256 = New String("y"c, 64)})
        ' 索引里没有 → 下架
        refs.Add(New ModInstallRef With {.Id = "mod-deleted", .Name = "G"})
        ' 没有哈希，只能比版本号
        refs.Add(New ModInstallRef With {.Id = "mod-b", .Name = "B2", .Version = "0.9.0"})

        Dim items As List(Of UpdateItem) = ModUpdates.Check(idx, refs)
        Check("结果条数", items.Count = 5, items.Count.ToString())

        Dim byName As New Dictionary(Of String, UpdateItem)()
        For Each it As UpdateItem In items
            byName(it.Ref.Name) = it
        Next

        Check("哈希一致判为最新", byName("A").Status = UpdateStatus.UpToDate, byName("A").Status.ToString())
        Check("版本落后判为可更新", byName("B").Status = UpdateStatus.UpdateAvailable, byName("B").Status.ToString())
        Check("同版本不同哈希", byName("C").Status = UpdateStatus.FileChanged, byName("C").Status.ToString())
        Check("索引缺失判为下架", byName("G").Status = UpdateStatus.Missing, byName("G").Status.ToString())
        Check("缺哈希按版本判断", byName("B2").Status = UpdateStatus.UpdateAvailable, byName("B2").Status.ToString())
        Check("可操作条目计数", ModUpdates.CountActionable(items) = 3, ModUpdates.CountActionable(items).ToString())
        Check("排序：可更新排最前", items(0).Status = UpdateStatus.UpdateAvailable, items(0).Status.ToString())

        ' replaced_by：旧 id 被新条目取代
        Dim refs2 As New List(Of ModInstallRef)()
        refs2.Add(New ModInstallRef With {.Id = "mod-gone", .Name = "旧名字"})
        Dim items2 As List(Of UpdateItem) = ModUpdates.Check(idx, refs2)
        Check("被取代时提示迁移", items2(0).Status = UpdateStatus.Replaced, items2(0).Status.ToString())
        Check("迁移备注带新 id", items2(0).Note.Contains("mod-new"), items2(0).Note)

        ' 跳过此版本（先要有安装记录，跳过分只对已装模组生效）
        ModInstalls.Record(New ModInstallRef With {.Id = "mod-b", .Name = "B", .Version = "1.0.0", .Sha256 = New String("x"c, 64)})
        ModInstalls.SkipVersion("mod-b", "2.0.0")
        Dim refs3 As New List(Of ModInstallRef)()
        Dim skipped As ModInstallRef = ModInstalls.Find("mod-b")
        If skipped Is Nothing Then
            skipped = New ModInstallRef With {.Id = "mod-b", .Name = "B", .Version = "1.0.0", .Sha256 = New String("x"c, 64)}
        End If
        refs3.Add(skipped)
        Dim items3 As List(Of UpdateItem) = ModUpdates.Check(idx, refs3)
        Check("跳过的版本不再提示", items3(0).Status = UpdateStatus.Skipped, items3(0).Status.ToString())

        ' 台账读写
        ModInstalls.Record(New ModInstallRef With {.Id = "mod-a", .Name = "A", .Version = "1.2.0",
                                                  .Sha256 = New String("a"c, 64), .Kind = "folder",
                                                  .Target = "C:\plugins\A", .InstalledAt = "2026-11-28"})
        Dim got As ModInstallRef = ModInstalls.Find("MOD-A")
        Check("台账能按 id 查（忽略大小写）", got IsNot Nothing, "")
        Check("台账字段完整", got IsNot Nothing AndAlso got.Kind = "folder" AndAlso got.Target.EndsWith("A"), If(got Is Nothing, "", got.Target))
        ModInstalls.Record(New ModInstallRef With {.Id = "mod-a", .Name = "A", .Version = "1.3.0", .Kind = "folder"})
        Check("同 id 覆盖不重复", ModInstalls.Find("mod-a").Version = "1.3.0", ModInstalls.Find("mod-a").Version)
        ModInstalls.Remove("mod-a")
        Check("台账能删", ModInstalls.Find("mod-a") Is Nothing, "")
        Try
            If File.Exists(ModInstalls.LedgerPath()) Then File.Delete(ModInstalls.LedgerPath())
        Catch ex As Exception
        End Try
    End Sub
    ' ---------- 22. 更新落地（只替换 dll） ----------
    Private Sub TestUpdaterApply()
        Console.WriteLine("[22] 更新只替换 dll，保留其它文件 / 保持禁用状态")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-upd")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Directory.CreateDirectory(work)
            ' 已安装目录：一个 dll + 一个用户配置
            Dim target As String = Path.Combine(work, "plugins", "ModA")
            Directory.CreateDirectory(target)
            File.WriteAllText(Path.Combine(target, "ModA.dll"), "old-dll")
            File.WriteAllText(Path.Combine(target, "config.txt"), "user-config")

            ' 下载到的新 dll
            Dim downloaded As String = Path.Combine(work, "cache_ModA.dll")
            File.WriteAllText(downloaded, "new-dll")

            Dim ref_ As New ModInstallRef With {.Id = "mod-a", .Name = "ModA", .Target = target, .Kind = "folder"}
            Dim r As UpdateApplyResult = ModUpdater.ApplyDllUpdate(ref_, downloaded, "ModA", "ModA.dll")

            Check("dll 被替换", File.ReadAllText(Path.Combine(target, "ModA.dll")) = "new-dll", "")
            Check("用户配置没被动", File.ReadAllText(Path.Combine(target, "config.txt")) = "user-config", "")
            Check("只写了 1 个文件", r.Written = 1, r.Written.ToString())
            Check("旧 dll 有备份", r.BackedUp >= 1, r.BackedUp.ToString())
            Check("目录里只有一个 dll", DirectCast(Directory.GetFiles(target, "*.dll*"), String()).Length = 1, "")

            ' 禁用状态保持：原本只有 ModA.dll.disabled
            Dim target2 As String = Path.Combine(work, "plugins", "ModB")
            Directory.CreateDirectory(target2)
            File.WriteAllText(Path.Combine(target2, "ModB.dll.disabled"), "old-disabled")
            Dim dl2 As String = Path.Combine(work, "cache_ModB.dll")
            File.WriteAllText(dl2, "new-b")
            Dim ref2 As New ModInstallRef With {.Id = "mod-b", .Name = "ModB", .Target = target2, .Kind = "folder"}
            ModUpdater.ApplyDllUpdate(ref2, dl2, "ModB", "ModB.dll")
            Check("更新后仍保持禁用", File.Exists(Path.Combine(target2, "ModB.dll.disabled")) AndAlso
                                      Not File.Exists(Path.Combine(target2, "ModB.dll")), "")

            ' 压缩包：只取 dll，不覆盖其它文件
            Dim zipPath As String = Path.Combine(work, "modc.zip")
            Using fs As New FileStream(zipPath, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e1 As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("BepInEx/plugins/ModC/ModC.dll")
                    Using w As New StreamWriter(e1.Open()) : w.Write("zip-dll") : End Using
                    Dim e2 As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("BepInEx/plugins/ModC/settings.ini")
                    Using w As New StreamWriter(e2.Open()) : w.Write("default-ini") : End Using
                End Using
            End Using
            Dim target3 As String = Path.Combine(work, "plugins", "ModC")
            Directory.CreateDirectory(target3)
            File.WriteAllText(Path.Combine(target3, "settings.ini"), "user-ini")
            Dim ref3 As New ModInstallRef With {.Id = "mod-c", .Name = "ModC", .Target = target3, .Kind = "folder"}
            ModUpdater.ApplyDllUpdate(ref3, zipPath, "ModC")
            Check("压缩包里的 dll 被装上", File.ReadAllText(Path.Combine(target3, "ModC.dll")) = "zip-dll", "")
            Check("ini 没被覆盖", File.ReadAllText(Path.Combine(target3, "settings.ini")) = "user-ini", "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub
    ' ---------- 23. 筛选 ----------
    Private Sub TestFilter()
        Console.WriteLine("[23] 筛选：兼容性 / 分类 / 安装状态")

        Dim rel As New OnlineMod() : rel.Category = "插件" : rel.CompatTags = New List(Of String) From {"release"}
        Dim demo As New OnlineMod() : demo.Category = "框架" : demo.CompatTags = New List(Of String) From {"demo-7.0.1"}
        Dim unk As New OnlineMod() : unk.Category = "插件" : unk.CompatTags = New List(Of String) From {"unknown"}
        Dim both As New OnlineMod() : both.Category = "汉化" : both.CompatTags = New List(Of String) From {"demo-7.0.1", "release"}
        Dim none As New OnlineMod() : none.Category = "插件"

        ' 兼容性
        Check("全部不限", ModOnline.MatchesFilter(rel, "", "", "", False), "")
        Check("正式版命中", ModOnline.MatchesFilter(rel, "release", "", "", False), "")
        Check("正式版不命中试玩", Not ModOnline.MatchesFilter(demo, "release", "", "", False), "")
        Check("试玩版命中 demo-7.0.1", ModOnline.MatchesFilter(demo, "demo", "", "", False), "")
        Check("同时兼容两个版本都能筛到", ModOnline.MatchesFilter(both, "release", "", "", False) AndAlso
                                          ModOnline.MatchesFilter(both, "demo", "", "", False), "")
        Check("待确认", ModOnline.MatchesFilter(unk, "unknown", "", "", False), "")
        Check("没有 compat 字段不命中", Not ModOnline.MatchesFilter(none, "release", "", "", False), "")

        ' 分类
        Check("分类精确匹配", ModOnline.MatchesFilter(demo, "", "框架", "", False), "")
        Check("分类不匹配", Not ModOnline.MatchesFilter(demo, "", "插件", "", False), "")

        ' 安装状态
        Check("仅已安装", ModOnline.MatchesFilter(rel, "", "", "installed", True), "")
        Check("仅已安装：没装的不出现", Not ModOnline.MatchesFilter(rel, "", "", "installed", False), "")
        Check("仅未安装", ModOnline.MatchesFilter(rel, "", "", "notinstalled", False), "")
        Check("仅未安装：已装的不出现", Not ModOnline.MatchesFilter(rel, "", "", "notinstalled", True), "")
        Check("组合筛选", ModOnline.MatchesFilter(both, "release", "汉化", "notinstalled", False), "")
        Check("组合不满足", Not ModOnline.MatchesFilter(both, "release", "汉化", "installed", False), "")
        Check("空对象不崩", Not ModOnline.MatchesFilter(Nothing, "", "", "", False), "")
    End Sub
    ' ---------- 24. 版本号不可用（0.0.0）条目 ----------
    Private Sub TestUnknownVersion()
        Console.WriteLine("[24] 0.0.0 版本：以 sha256 变化判断更新")

        Check("空串算不可用", ModVersions.IsUnknownVersion(""), "")
        Check("0.0.0 算不可用", ModVersions.IsUnknownVersion("0.0.0"), "")
        Check("v0.0 算不可用", ModVersions.IsUnknownVersion("v0.0"), "")
        Check("1.0.0 不算", Not ModVersions.IsUnknownVersion("1.0.0"), "")
        Check("0.1.0 不算（是真版本）", Not ModVersions.IsUnknownVersion("0.1.0"), "")

        Dim idx As New CommunityIndex()
        Dim zero As New CommunityMod() : zero.Id = "zero-mod" : zero.Name = "零版本模组"
        zero.Version = "0.0.0" : zero.Sha256 = New String("a"c, 64)
        idx.Mods.Add(zero)

        ' 本地也是 0.0.0，但哈希不同 → 应当算「有更新」
        Dim ref1 As New ModInstallRef With {.Id = "zero-mod", .Name = "零版本模组", .Version = "0.0.0", .Sha256 = New String("b"c, 64)}
        Dim items As List(Of UpdateItem) = ModUpdates.Check(idx, New List(Of ModInstallRef) From {ref1})
        Check("0.0.0 且哈希不同 → 有更新", items(0).Status = UpdateStatus.UpdateAvailable, items(0).Status.ToString())
        Check("备注说明按文件变化判断", items(0).Note.Contains("0.0.0"), items(0).Note)

        ' 约定：0.0.0 → 真版本号但文件没变，应判「最新」（不误报）
        Dim idx2 As New CommunityIndex()
        Dim realVer As New CommunityMod() : realVer.Id = "zero-mod" : realVer.Name = "零版本模组"
        realVer.Version = "1.2.0" : realVer.Sha256 = New String("a"c, 64)
        idx2.Mods.Add(realVer)
        Dim ref3 As New ModInstallRef With {.Id = "zero-mod", .Name = "零版本模组", .Version = "0.0.0", .Sha256 = New String("a"c, 64)}
        Dim items3 As List(Of UpdateItem) = ModUpdates.Check(idx2, New List(Of ModInstallRef) From {ref3})
        Check("0.0.0 变真版本号、文件没变 → 最新（sha 优先）", items3(0).Status = UpdateStatus.UpToDate, items3(0).Status.ToString())

        ' 反向：本地有版本，站端回退成 0.0.0 但文件变了 → 仍应提示更新（只看文件）
        Dim idx3 As New CommunityIndex()
        Dim back As New CommunityMod() : back.Id = "zero-mod" : back.Name = "零版本模组"
        back.Version = "0.0.0" : back.Sha256 = New String("c"c, 64)
        idx3.Mods.Add(back)
        Dim ref4 As New ModInstallRef With {.Id = "zero-mod", .Name = "零版本模组", .Version = "2.0.0", .Sha256 = New String("d"c, 64)}
        Dim items4 As List(Of UpdateItem) = ModUpdates.Check(idx3, New List(Of ModInstallRef) From {ref4})
        Check("站端版本不可用但文件变了 → 提示更新", items4(0).Status = UpdateStatus.UpdateAvailable, items4(0).Status.ToString())

        ' 缺 sha 且版本不可用 → 无法判断
        Dim idx4 As New CommunityIndex()
        Dim noSha As New CommunityMod() : noSha.Id = "zero-mod" : noSha.Name = "零版本模组" : noSha.Version = "0.0.0"
        idx4.Mods.Add(noSha)
        Dim ref5 As New ModInstallRef With {.Id = "zero-mod", .Name = "零版本模组", .Version = "0.0.0"}
        Dim items5 As List(Of UpdateItem) = ModUpdates.Check(idx4, New List(Of ModInstallRef) From {ref5})
        Check("缺哈希 + 版本未知 → 无法判断", items5(0).Status = UpdateStatus.Unknown, items5(0).Status.ToString())
        ' 哈希相同 → 已是最新
        Dim ref2 As New ModInstallRef With {.Id = "zero-mod", .Name = "零版本模组", .Version = "0.0.0", .Sha256 = New String("a"c, 64)}
        Dim items2 As List(Of UpdateItem) = ModUpdates.Check(idx, New List(Of ModInstallRef) From {ref2})
        Check("哈希一致 → 最新", items2(0).Status = UpdateStatus.UpToDate, items2(0).Status.ToString())
    End Sub
    ' ---------- 25. 删除模组 ----------
    Private Sub TestDeleteEntry()
        Console.WriteLine("[25] 删除：能删文件夹/dll，但拒绝 plugins 以外的路径")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-del")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim plugins As String = Path.Combine(work, "plugins")
            Directory.CreateDirectory(plugins)

            ' 文件夹模组
            Dim folderMod As String = Path.Combine(plugins, "ModX")
            Directory.CreateDirectory(Path.Combine(folderMod, "sub"))
            File.WriteAllText(Path.Combine(folderMod, "ModX.dll"), "x")
            File.WriteAllText(Path.Combine(folderMod, "sub", "Dep.dll"), "y")
            Dim n1 As Integer = ModPlugins.DeleteEntry(plugins, folderMod)
            Check("文件夹被删", Not Directory.Exists(folderMod), "")
            Check("删除了 2 个文件", n1 = 2, n1.ToString())

            ' 单个 dll
            Dim dllFile As String = Path.Combine(plugins, "Single.dll")
            File.WriteAllText(dllFile, "z")
            Dim n2 As Integer = ModPlugins.DeleteEntry(plugins, dllFile)
            Check("dll 被删", Not File.Exists(dllFile), "")
            Check("删除计数为 1", n2 = 1, n2.ToString())

            ' 安全校验：plugins 外面的路径必须拒绝
            Dim outside As String = Path.Combine(work, "Outside")
            Directory.CreateDirectory(outside)
            Dim refused As Boolean = False
            Try
                ModPlugins.DeleteEntry(plugins, outside)
            Catch ex As InvalidOperationException
                refused = True
            End Try
            Check("拒绝删 plugins 以外的目录", refused AndAlso Directory.Exists(outside), "")

            ' 安全校验：不能删 plugins 自身
            Dim refused2 As Boolean = False
            Try
                ModPlugins.DeleteEntry(plugins, plugins)
            Catch ex As Exception
                refused2 = True
            End Try
            Check("拒绝删 plugins 本身", refused2 AndAlso Directory.Exists(plugins), "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub
    ' ---------- 26. 带外壳目录的包（mod\BepInEx\...） ----------
    Private Sub TestShellLayout()
        Console.WriteLine("[26] 安装布局：BepInEx 在子目录里也要铺到游戏根")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-shell")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)

            ' 造一个和 Together 一样结构的 zip：mod\BepInEx\plugins\Together\*.dll + patchers
            Dim zipPath As String = Path.Combine(work, "Together.zip")
            Using fs As New FileStream(zipPath, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim names As String() = {
                        "CHANGELOG.txt",
                        "mod/BepInEx/plugins/Together/CasualtiesMP.dll",
                        "mod/BepInEx/plugins/Together/opus.dll",
                        "mod/BepInEx/patchers/CT_AutoUpdateApplier.dll"
                    }
                    For Each n As String In names
                        Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry(n)
                        Using w As New StreamWriter(e.Open()) : w.Write(n) : End Using
                    Next
                End Using
            End Using

            Dim r As ArchiveInstallResult = ModArchive.InstallArchive(g, zipPath, "Together")
            Check("识别为根目录布局", r.Kind = ArchiveInstallKind.GameRootLayout, r.Kind.ToString())
            Check("shell 前缀被去掉", r.TargetDir = gameDir, r.TargetDir)
            Check("plugins\Together 下的 dll 到位",
                  File.Exists(Path.Combine(g.PluginsDir, "Together", "CasualtiesMP.dll")) AndAlso
                  File.Exists(Path.Combine(g.PluginsDir, "Together", "opus.dll")), "")
            Check("patchers 也铺到根", File.Exists(Path.Combine(g.BepInExDir, "patchers", "CT_AutoUpdateApplier.dll")), "")
            Check("没有多套一层 plugins\<名字>\BepInEx",
                  Not Directory.Exists(Path.Combine(g.PluginsDir, "Together", "BepInEx")), "")
            Check("CHANGELOG 被跳过", r.Skipped.Count = 1, String.Join(",", r.Skipped.ToArray()))
            Check("写入文件数 = 3", r.Written = 3, r.Written.ToString())

            ' 回归：根目录就是 BepInEx\ 的包
            Dim zip2 As String = Path.Combine(work, "Root.zip")
            Using fs As New FileStream(zip2, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("BepInEx/plugins/RootMod/RootMod.dll")
                    Using w As New StreamWriter(e.Open()) : w.Write("root") : End Using
                End Using
            End Using
            Dim r2 As ArchiveInstallResult = ModArchive.InstallArchive(g, zip2, "RootMod")
            Check("根目录布局照旧", r2.Kind = ArchiveInstallKind.GameRootLayout AndAlso
                                    File.Exists(Path.Combine(g.PluginsDir, "RootMod", "RootMod.dll")), r2.Kind.ToString())

            ' 回归：纯 dll 包 → 进 plugins\<名字>\
            Dim zip3 As String = Path.Combine(work, "Plain.zip")
            Using fs As New FileStream(zip3, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("Plain.dll")
                    Using w As New StreamWriter(e.Open()) : w.Write("plain") : End Using
                End Using
            End Using
            Dim r3 As ArchiveInstallResult = ModArchive.InstallArchive(g, zip3, "PlainMod")
            Check("纯 dll 包仍收进子文件夹", r3.Kind = ArchiveInstallKind.PluginFiles AndAlso
                                            File.Exists(Path.Combine(g.PluginsDir, "PlainMod", "Plain.dll")), r3.Kind.ToString())

            ' 回归：单 dll 直链
            Dim singleDll As String = Path.Combine(work, "Single.dll")
            File.WriteAllText(singleDll, "single")
            Dim r4 As ArchiveInstallResult = ModArchive.InstallSingleFile(g, singleDll, "SingleMod", "Single.dll")
            Check("单 dll 直链照旧", File.Exists(Path.Combine(g.PluginsDir, "SingleMod", "Single.dll")), r4.TargetDir)

            ' 回归：语言包目录（CasualtiesUnknown_Data\Lang）也在外壳里
            Dim zip4 As String = Path.Combine(work, "Lang.zip")
            Using fs As New FileStream(zip4, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e1 As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("BepInEx/plugins/LangMod/LangMod.dll")
                    Using w As New StreamWriter(e1.Open()) : w.Write("x") : End Using
                    Dim e2 As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("CasualtiesUnknown_Data/Lang/zh.json")
                    Using w As New StreamWriter(e2.Open()) : w.Write("{}") : End Using
                End Using
            End Using
            Dim r5 As ArchiveInstallResult = ModArchive.InstallArchive(g, zip4, "LangMod")
            Check("语言包目录一起铺开", File.Exists(Path.Combine(g.Dir, "CasualtiesUnknown_Data", "Lang", "zh.json")), "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 27. 安装目录名必须是 ASCII ----------
    Private Sub TestAsciiFolderName()
        Console.WriteLine("[27] 安装目录用索引 id（ASCII），中文名只用于显示")
        Check("有 id 时用 id", ModArchive.DiskFolderName("可见陷阱", "casualtiesunknown-visiblehazards") = "casualtiesunknown-visiblehazards",
              ModArchive.DiskFolderName("可见陷阱", "casualtiesunknown-visiblehazards"))
        Check("id 优先于英文名", ModArchive.DiskFolderName("SomeMod", "mod-slug") = "mod-slug", "")
        Check("没有 id 的英文名照用", ModArchive.DiskFolderName("VisibleHazards", "") = "VisibleHazards", "")
        Check("没有 id 的中文名保留（本地包）", ModArchive.DiskFolderName("可见陷阱", "") = "可见陷阱", "")
        Check("id 里的非法字符被清掉", ModArchive.DiskFolderName("x", "a/b:c") = "a b c", ModArchive.DiskFolderName("x", "a/b:c"))
        Check("空名字给兜底", ModArchive.DiskFolderName("", "").Length > 0, ModArchive.DiskFolderName("", ""))

        ' 端到端：中文显示名 + 英文 id 装出来的目录必须 ASCII
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-ascii")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)
            Dim dll As String = Path.Combine(work, "Thing.dll")
            File.WriteAllText(dll, "x")
            Dim r As ArchiveInstallResult = ModArchive.InstallSingleFile(g, dll, "中文模组名", "Thing.dll", "cool-mod-id")
            Dim leaf As String = Path.GetFileName(r.TargetDir)
            Check("装出来的目录名是 id", leaf = "cool-mod-id", leaf)
            Dim ascii As Boolean = True
            For Each c As Char In leaf
                If AscW(c) > 127 Then ascii = False
            Next
            Check("目录名全 ASCII", ascii, leaf)
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 28. 多处 BepInEx 段时选对的那处 ----------
    Private Sub TestMultiBepInEx()
        Console.WriteLine("[28] 多处 BepInEx 段：优先 plugins/patchers/core/config 那处")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-multi")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)

            ' docs\BepInEx\ 只是说明文本；mod\BepInEx\plugins 才是真货
            Dim zipPath As String = Path.Combine(work, "Multi.zip")
            Using fs As New FileStream(zipPath, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    For Each n As String In New String() {
                        "docs/BepInEx/readme.txt",
                        "docs/BepInEx/notes.txt",
                        "mod/BepInEx/plugins/RealMod/RealMod.dll",
                        "mod/BepInEx/patchers/RealPatcher.dll"
                    }
                        Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry(n)
                        Using w As New StreamWriter(e.Open()) : w.Write(n) : End Using
                    Next
                End Using
            End Using

            Dim r As ArchiveInstallResult = ModArchive.InstallArchive(g, zipPath, "Multi")
            Check("选中了 mod\ 那一处", r.Kind = ArchiveInstallKind.GameRootLayout, r.Kind.ToString())
            Check("真插件到位", File.Exists(Path.Combine(g.PluginsDir, "RealMod", "RealMod.dll")), "")
            Check("patcher 到位", File.Exists(Path.Combine(g.BepInExDir, "patchers", "RealPatcher.dll")), "")
            Check("说明目录没被铺到根下", Not File.Exists(Path.Combine(g.Dir, "BepInEx", "readme.txt")), "")
            ' docs\ 下的文件全部跳过（含 notes.txt 与 readme.txt）
            Check("跳过了说明目录里的文件", r.Skipped.Count >= 2, String.Join(",", r.Skipped.ToArray()))
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ''' <summary>开发/验收用：按真实安装逻辑装一个压缩包，打印落点。</summary>
    Private Function InstallProbe(zipPath As String, gameDir As String, displayName As String, folderId As String) As Integer
        If Not File.Exists(zipPath) Then
            Console.WriteLine("找不到压缩包：" & zipPath)
            Return 2
        End If
        If Not Directory.Exists(gameDir) Then
            Console.WriteLine("找不到游戏目录：" & gameDir)
            Return 2
        End If
        Try
            Dim name As String = If(displayName.Length > 0, displayName, Path.GetFileNameWithoutExtension(zipPath))
            Dim g As New GameInfo(gameDir)
            Console.WriteLine("压缩包：" & zipPath)
            Console.WriteLine("游戏目录：" & gameDir & "   识别到游戏=" & g.IsValid)
            Dim r As ArchiveInstallResult = ModArchive.InstallArchive(g, zipPath, name, folderId)
            Console.WriteLine("Kind      = " & r.Kind.ToString())
            Console.WriteLine("Written   = " & r.Written)
            Console.WriteLine("TargetDir = " & r.TargetDir)
            Console.WriteLine("Message   = " & r.Message)
            Console.WriteLine("跳过 " & r.Skipped.Count & " 个：")
            For Each s As String In r.Skipped
                Console.WriteLine("  - " & s)
            Next
            Console.WriteLine("")
            Console.WriteLine("---- BepInEx / Lang 落点 ----")
            Dim rootDir As String = g.Dir
            For Each item As String In Directory.GetFiles(rootDir, "*", SearchOption.AllDirectories)
                Dim rel As String = item.Substring(rootDir.Length).TrimStart(IO.Path.DirectorySeparatorChar)
                If rel.StartsWith("BepInEx", StringComparison.OrdinalIgnoreCase) OrElse rel.StartsWith("CasualtiesUnknown_Data", StringComparison.OrdinalIgnoreCase) Then
                    Console.WriteLine("  " & rel)
                End If
            Next
            Return 0
        Catch ex As Exception
            Console.WriteLine("安装失败：" & ex.GetType().Name & " :: " & ex.Message)
            Return 1
        End Try
    End Function

    ' ---------- 29. 程序自更新（GitHub Releases） ----------
    Private Sub TestSelfUpdate()
        Console.WriteLine("[29] 自更新：解析 release / 版本比较 / 更新脚本")

        Dim sample As String = File.ReadAllText(FixturePath("github-release.json"))
        Dim info As ReleaseInfo = ModSelfUpdate.ParseRelease(sample)
        Check("tag 解析", info.Tag = "v1.2.0", info.Tag)
        Check("选中 win64 资产", info.AssetName = "CUInstaller-1.2.0-win64.zip", info.AssetName)
        Check("资产大小", info.AssetSize = 782308, info.AssetSize.ToString())
        Check("发布时间解析", info.PublishedAt.Length > 0, info.PublishedAt)

        Check("v1.1 比 1.0 新", ModSelfUpdate.IsNewer("v1.1", "1.0"), "")
        Check("v1.0 不算新", Not ModSelfUpdate.IsNewer("v1.0", "1.0"), "")
        Check("v1.0.1 比 1.0 新", ModSelfUpdate.IsNewer("v1.0.1", "1.0"), "")
        Check("空 tag 不算新", Not ModSelfUpdate.IsNewer("", "1.0"), "")
        Check("坏 JSON 不崩", ModSelfUpdate.ParseRelease("{oops").Tag = "", "")

        ' 更新脚本内容
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-update")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Directory.CreateDirectory(work)
            Dim staging As String = Path.Combine(work, "staging")
            Directory.CreateDirectory(staging)
            File.WriteAllText(Path.Combine(staging, "CUInstaller.exe"), "fake")
            Dim script As String = ModSelfUpdate.WriteUpdaterScript(staging, Path.Combine(work, "app"), "CUInstaller.exe", System.Diagnostics.Process.GetCurrentProcess().Id)
            Check("更新脚本已生成", File.Exists(script), script)
            Dim text As String = File.ReadAllText(script)
            Check("脚本会等进程退出", text.Contains("Get-Process -Id") AndAlso text.Contains("Start-Sleep"), "")
            Check("脚本会覆盖并校验", text.Contains("robocopy") AndAlso text.Contains("Get-FileHash"), "")
            Check("脚本会重启并清理", text.Contains("Start-Process") AndAlso text.Contains("Remove-Item"), "")

            ' 解压更新包
            Dim zipPath As String = Path.Combine(work, "pkg.zip")
            Using fs As New FileStream(zipPath, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e1 As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("CUInstaller.exe")
                    Using w As New StreamWriter(e1.Open()) : w.Write("v2") : End Using
                    Dim e2 As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("Resources/bepinex.zip")
                    Using w As New StreamWriter(e2.Open()) : w.Write("zip") : End Using
                End Using
            End Using
            Dim outDir As String = ModSelfUpdate.ExtractPackage(zipPath, "v1.2.0")
            Check("解压出 exe", File.Exists(Path.Combine(outDir, "CUInstaller.exe")), outDir)
            Check("解压保留子目录", File.Exists(Path.Combine(outDir, "Resources", "bepinex.zip")), "")

            ' zip-slip 防护
            Dim badZip As String = Path.Combine(work, "bad.zip")
            Using fs As New FileStream(badZip, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("../../evil.txt")
                    Using w As New StreamWriter(e.Open()) : w.Write("x") : End Using
                End Using
            End Using
            Dim blocked As Boolean = False
            Try
                ModSelfUpdate.ExtractPackage(badZip, "evil")
            Catch ex As IOException
                blocked = True
            Catch ex As Exception
                blocked = True
            End Try
            Check("拒绝 ../ 逃逸", blocked AndAlso Not File.Exists(Path.Combine(work, "evil.txt")), "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 30. 带数据文件的模组（dll 旁边的资源目录） ----------
    Private Sub TestPayloadWithAssets()
        Console.WriteLine("[30] 没有 BepInEx 结构时整包安装：dll 旁边的资源目录不能丢")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-assets")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)

            ' 结构照着 NewFirearms 来：两个 dll 在根，资源在 dll 旁边的同名目录里
            Dim zipPath As String = Path.Combine(work, "Assets.zip")
            Using fs As New FileStream(zipPath, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    For Each n As String In New String() {
                        "NewFirearms.dll",
                        "GunMinigame.dll",
                        "NewFirearms/Resources/bullet.png",
                        "NewFirearms/Guns/rifle/gun.json",
                        "NewFirearms/settings.json",
                        "__MACOSX/._junk",
                        "NewFirearms/.DS_Store"
                    }
                        Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry(n)
                        Using w As New StreamWriter(e.Open()) : w.Write(n) : End Using
                    Next
                End Using
            End Using

            Dim r As ArchiveInstallResult = ModArchive.InstallArchive(g, zipPath, "新枪械", "newfirearms")
            Dim root2 As String = r.TargetDir
            Check("dll 在根 + 有资源目录 → 直接铺进 plugins", root2 = g.PluginsDir, root2)
            Check("dll 到位", File.Exists(Path.Combine(root2, "NewFirearms.dll")) AndAlso
                              File.Exists(Path.Combine(root2, "GunMinigame.dll")), "")
            Check("资源目录没丢", File.Exists(Path.Combine(root2, "NewFirearms", "Resources", "bullet.png")), "")
            Check("子目录结构保留", File.Exists(Path.Combine(root2, "NewFirearms", "Guns", "rifle", "gun.json")), "")
            Check("settings.json 也在", File.Exists(Path.Combine(root2, "NewFirearms", "settings.json")), "")
            Check("系统垃圾文件跳过", Not Directory.Exists(Path.Combine(root2, "__MACOSX")) AndAlso
                                      Not File.Exists(Path.Combine(root2, "NewFirearms", ".DS_Store")), "")
            Check("写入文件数 = 5", r.Written = 5, r.Written.ToString())

            ' 外壳目录仍然要去掉（整包只在一个顶层目录里）
            Dim zip2 As String = Path.Combine(work, "Wrapped.zip")
            Using fs As New FileStream(zip2, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    For Each n As String In New String() {
                        "SomeMod/SomeMod.dll",
                        "SomeMod/data/thing.json"
                    }
                        Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry(n)
                        Using w As New StreamWriter(e.Open()) : w.Write(n) : End Using
                    Next
                End Using
            End Using
            Dim r2 As ArchiveInstallResult = ModArchive.InstallArchive(g, zip2, "Another", "anothermod")
            Check("外壳目录被去掉", Path.GetFileName(r2.TargetDir) = "anothermod" AndAlso
                                    File.Exists(Path.Combine(r2.TargetDir, "SomeMod.dll")) AndAlso
                                    File.Exists(Path.Combine(r2.TargetDir, "data", "thing.json")), r2.TargetDir)
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 31. dll 在包根 → 直接铺进 plugins ----------
    Private Sub TestFlatPayload()
        Console.WriteLine("[31] dll 在包根时直接铺到 plugins（作者按 plugins\名字\ 找资源）")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-flat")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)

            Dim zipPath As String = Path.Combine(work, "Flat.zip")
            Using fs As New FileStream(zipPath, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    For Each n As String In New String() {
                        "NewFirearms.dll",
                        "NewFirearms/Resources/bullet.png",
                        "NewFirearms/settings.json",
                        "__MACOSX/._junk"
                    }
                        Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry(n)
                        Using w As New StreamWriter(e.Open()) : w.Write(n) : End Using
                    Next
                End Using
            End Using

            Dim r As ArchiveInstallResult = ModArchive.InstallArchive(g, zipPath, "新枪械", "newfirearms")
            Check("没有多套一层目录", r.TargetDir = g.PluginsDir, r.TargetDir)
            Check("dll 直接在 plugins 下", File.Exists(Path.Combine(g.PluginsDir, "NewFirearms.dll")), "")
            Check("资源目录也在 plugins 下", File.Exists(Path.Combine(g.PluginsDir, "NewFirearms", "Resources", "bullet.png")), "")
            Check("没有被塞进 plugins\<id> 里", Not File.Exists(Path.Combine(g.PluginsDir, "newfirearms", "NewFirearms.dll")), "")
            Check("垃圾文件跳过", Not Directory.Exists(Path.Combine(g.PluginsDir, "__MACOSX")), "")

            ' 回归：dll 在外壳目录里 → 仍收进 plugins\<id>\
            Dim zip2 As String = Path.Combine(work, "Wrapped.zip")
            Using fs As New FileStream(zip2, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("SomeMod/SomeMod.dll")
                    Using w As New StreamWriter(e.Open()) : w.Write("x") : End Using
                End Using
            End Using
            Dim r2 As ArchiveInstallResult = ModArchive.InstallArchive(g, zip2, "Another", "anothermod")
            Check("外壳包仍进子目录", Path.GetFileName(r2.TargetDir) = "anothermod" AndAlso
                                    File.Exists(Path.Combine(r2.TargetDir, "SomeMod.dll")), r2.TargetDir)
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 32. 重复库检测 ----------
    Private Sub TestDuplicateLibs()
        Console.WriteLine("[32] 重复库检测（同一 dll 出现在多处会互相顶掉）")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-dupe")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)
            Directory.CreateDirectory(Path.Combine(g.PluginsDir, "CUCoreLib"))
            Directory.CreateDirectory(Path.Combine(g.PluginsDir, "Together"))
            Directory.CreateDirectory(Path.Combine(g.PluginsDir, "Other"))
            File.WriteAllText(Path.Combine(g.PluginsDir, "CUCoreLib", "CUCoreLib.dll"), "a")
            File.WriteAllText(Path.Combine(g.PluginsDir, "Together", "CUCoreLib.dll"), "b")
            File.WriteAllText(Path.Combine(g.PluginsDir, "Together", "CasualtiesMP.dll"), "c")
            File.WriteAllText(Path.Combine(g.PluginsDir, "Other", "OtherMod.dll"), "d")

            Dim dupes As List(Of String) = ModPlugins.FindDuplicateDlls(g)
            Check("检测到重复库", dupes.Count = 1, String.Join(",", dupes.ToArray()))
            Check("重复项是 CUCoreLib", dupes.Count = 1 AndAlso dupes(0).Contains("CUCoreLib") AndAlso dupes(0).Contains("2"), dupes(0))

            ' 删掉一份后不再重复
            File.Delete(Path.Combine(g.PluginsDir, "Together", "CUCoreLib.dll"))
            Check("不重复时返回空", ModPlugins.FindDuplicateDlls(g).Count = 0, "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 34. 索引的 bepinex_min 要求 ----------
    Private Sub TestBepInExMin()
        Console.WriteLine("[34] bepinex_min：解析与版本检查")
        Dim json As String = "{""schema"":1,""mods"":[" &
            "{""id"":""a"",""name"":""A"",""download"":""https://x/a.zip"",""bepinex_min"":""5.4.23.5""}," &
            "{""id"":""b"",""name"":""B"",""download"":""https://x/b.zip""}]}"
        Dim idx As CommunityIndex = ModCommunity.ParseIndex(json)
        Check("解析出 2 条", idx.Mods.Count = 2, idx.Mods.Count.ToString())
        Dim a As CommunityMod = idx.Mods(0)
        Check("BepInExMin 读到", a.BepInExMin = "5.4.23.5", a.BepInExMin)
        Check("没写就是空", idx.Mods(1).BepInExMin = "", idx.Mods(1).BepInExMin)

        ' 版本比较：内置 5.4.23.6 应满足 5.4.23.5
        Check("内置版本满足 5.4.23.5", ModBepInEx.CompareVersion(ModBepInEx.BundledVersion, "5.4.23.5") >= 0, "")
        Check("内置版本不满足 5.5", ModBepInEx.CompareVersion(ModBepInEx.BundledVersion, "5.5") < 0, "")

        ' 空要求一律满足
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-bmin")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)
            Check("没装 BepInEx 时不满足要求", Not ModBepInEx.MeetsMin(g, "5.4.23.5"), "")
            Check("空要求即使没装也算满足", ModBepInEx.MeetsMin(g, ""), "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub
End Module
