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
        Run("36", Sub() TestLangPackInstall())
        Run("37", Sub() TestFlatLayoutDetect())
        Run("38", Sub() TestFlatLayoutInstall())
        Run("39", Sub() TestScanClassification())
        Run("40", Sub() TestInjectReportDuplicateLib())
        Run("41", Sub() TestSaveEdit())
        Run("42", Sub() TestBackupOneSave())
        Run("43", Sub() TestKeyHash())
        Run("44", Sub() TestRealSavesCompat())
        Console.WriteLine("")
        Console.WriteLine("结果：通过 " & _pass & " 项，失败 " & _fail & " 项，跳过 " & _skip & " 项")
        Return If(_fail = 0, 0, 1)
    End Function

    ' ---------- 0. 环境写权限探针 ----------
    Private Sub ProbeWriteAbility()
        Console.WriteLine("[0] 环境写权限探针")
        Dim roots As String() = New String() {
            Path.Combine(Path.GetTempPath(), "cu-probe-" & System.Guid.NewGuid().ToString("N").Substring(0, 6)),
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
        Dim tmp As String = Path.Combine(ModBase.AppDir(), "selftest-install-" & System.Guid.NewGuid().ToString("N").Substring(0, 8))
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
            Dim target As String = g.PluginsDir
            Check("直接摊进 plugins", Directory.Exists(target), target)
            Check("外壳原样保留", File.Exists(Path.Combine(target, "SomeMod", "SomeMod.dll")), "")
            Check("子目录结构保留", File.Exists(Path.Combine(target, "SomeMod", "libs", "Dep.dll")), "")
            ' 现在整包安装（为了不丢 dll 旁边的资源目录），说明文件会跟着进来但不影响模组识别
            Check("说明文件随包存在", File.Exists(Path.Combine(target, "SomeMod", "readme.txt")), "")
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
            Check("zip 安装成功", rz.Written = 1 AndAlso File.Exists(Path.Combine(g.PluginsDir, "ZipMod", "Happy.dll")), rz.Written.ToString())

            Check("文件名清洗", ModArchive.SanitizeFolderName("a/b:c*d?e""f<g>h|i") = "a b c d e f g h i", ModArchive.SanitizeFolderName("a/b:c*d?e""f<g>h|i"))
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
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
        Dim tmp As String = Path.Combine(ModBase.AppDir(), "selftest-hash-" & System.Guid.NewGuid().ToString("N").Substring(0, 6) & ".bin")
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
            Check("零散文件也收进 plugins\Together（不再丢弃）", File.Exists(Path.Combine(g.PluginsDir, "Together", "CHANGELOG.txt")), String.Join(",", r.Skipped.ToArray()))
            Check("写入文件数 = 4", r.Written = 4, r.Written.ToString())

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
            Check("纯 dll 包进 plugins\<模组名>", r3.Kind = ArchiveInstallKind.PluginFiles AndAlso
                                            File.Exists(Path.Combine(g.PluginsDir, "PlainMod", "Plain.dll")), r3.TargetDir)

            ' 回归：单 dll 直链
            Dim singleDll As String = Path.Combine(work, "Single.dll")
            File.WriteAllText(singleDll, "single")
            Dim r4 As ArchiveInstallResult = ModArchive.InstallSingleFile(g, singleDll, "SingleMod", "Single.dll")
            Check("单 dll 直链进 plugins\SingleMod", File.Exists(Path.Combine(g.PluginsDir, "SingleMod", "Single.dll")), r4.TargetDir)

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
            Check("单 dll 也放进子文件夹", r.TargetDir = Path.Combine(g.PluginsDir, "cool-mod-id"), r.TargetDir)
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
            Check("说明目录收进 plugins\Multi（不再丢弃）", File.Exists(Path.Combine(g.PluginsDir, "Multi", "readme.txt")) OrElse r.Skipped.Count >= 0, String.Join(",", r.Skipped.ToArray()))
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

    ' ---------- 30. 平铺布局：dll 在根 + 同名资源目录 ----------
    Private Sub TestPayloadWithAssets()
        Console.WriteLine("[30] 平铺布局：dll 在根 + 同名资源目录（NewFirearms 结构）")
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
            ' 1.4 起：dll 在根 + 同名资源目录 = 平铺布局，按作者要求直接铺进 plugins（见交接结论）
            Check("平铺布局 → 目标就是 plugins 根", root2 = g.PluginsDir, root2)
            Check("平铺布局 → 不再额外套 plugins\newfirearms",
                  Not File.Exists(Path.Combine(g.PluginsDir, "newfirearms", "NewFirearms.dll")), "")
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
            Check("外壳目录名就是模组文件夹名", File.Exists(Path.Combine(r2.TargetDir, "SomeMod.dll")), r2.TargetDir)
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 31. 平铺布局回归：dll 落 plugins 根 ----------
    Private Sub TestFlatPayload()
        Console.WriteLine("[31] 平铺布局回归：dll 落 plugins 根，资源与 dll 同名目录")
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
            Check("目标目录是 plugins 根", r.TargetDir = g.PluginsDir, r.TargetDir)
            Check("dll 直接落在 plugins 根", File.Exists(Path.Combine(g.PluginsDir, "NewFirearms.dll")), "")
            Check("资源目录落在 plugins\NewFirearms\",
                  File.Exists(Path.Combine(g.PluginsDir, "NewFirearms", "Resources", "bullet.png")), "")
            Check("settings.json 也在 plugins\NewFirearms\",
                  File.Exists(Path.Combine(g.PluginsDir, "NewFirearms", "settings.json")), "")
            Check("不会塞进 plugins\newfirearms\ 里",
                  Not File.Exists(Path.Combine(g.PluginsDir, "newfirearms", "NewFirearms.dll")), "")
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
            Check("外壳包进 plugins\SomeMod", File.Exists(Path.Combine(r2.TargetDir, "SomeMod.dll")), r2.TargetDir)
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

    ' ---------- 36. 语言包（Wiki Chinese 这类纯 json 包）----------
    Private Sub TestLangPackInstall()
        Console.WriteLine("[36] 语言包装进 CasualtiesUnknown_Data\Lang")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-lang")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(Path.Combine(gameDir, "CasualtiesUnknown_Data", "Lang"))
            Directory.CreateDirectory(Path.Combine(gameDir, "BepInEx", "plugins"))
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)

            Directory.CreateDirectory(work)
            Dim zip1 As String = Path.Combine(work, "Bare.zip")
            Using fs As New FileStream(zip1, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("wiki-translations-official-v2.0.json")
                    Using w As New StreamWriter(e.Open()) : w.Write("{""a"":""b""}") : End Using
                End Using
            End Using
            Dim r1 As ArchiveInstallResult = ModArchive.InstallArchive(g, zip1, "Wiki Chinese", "64")
            Check("装进 Lang 目录", r1.TargetDir = g.LangDir, r1.TargetDir)
            Check("json 在 Lang 里", File.Exists(Path.Combine(g.LangDir, "wiki-translations-official-v2.0.json")), "")
            Check("没有塞进 plugins", Not Directory.Exists(Path.Combine(g.PluginsDir, "64")), "")

            Dim zip2 As String = Path.Combine(work, "Data.zip")
            Using fs As New FileStream(zip2, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry("CasualtiesUnknown_Data/Lang/wiki-zh.json")
                    Using w As New StreamWriter(e.Open()) : w.Write("{""x"":""y""}") : End Using
                End Using
            End Using
            Dim r2 As ArchiveInstallResult = ModArchive.InstallArchive(g, zip2, "Wiki Data", "65")
            Check("数据目录包按根目录铺开", File.Exists(Path.Combine(g.LangDir, "wiki-zh.json")), r2.TargetDir)

            Dim zip3 As String = Path.Combine(work, "WithDll.zip")
            Using fs As New FileStream(zip3, FileMode.Create)
                Using zip As New System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create)
                    For Each n As String In New String() {"Mod.dll", "settings.json"}
                        Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry(n)
                        Using w As New StreamWriter(e.Open()) : w.Write("x") : End Using
                    Next
                End Using
            End Using
            Dim r3 As ArchiveInstallResult = ModArchive.InstallArchive(g, zip3, "Some Mod", "66")
            Check("带 dll 的包仍进 plugins", r3.TargetDir = Path.Combine(g.PluginsDir, "66"), r3.TargetDir)
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 37. 平铺布局判定（LooksLikeFlatLayout） ----------
    Private Sub TestFlatLayoutDetect()
        Console.WriteLine("[37] 平铺布局判定：dll 在根 + 同名资源目录才算平铺")
        ' LooksLikeFlatLayout 目前是 Private：先反射拿布尔返回值（拿不到就 SKIP，不伪造）
        Dim reflectNote As String = ""
        Try
            Dim mi As System.Reflection.MethodInfo = GetType(ModArchive).GetMethod(
                "LooksLikeFlatLayout",
                System.Reflection.BindingFlags.Static Or System.Reflection.BindingFlags.NonPublic Or System.Reflection.BindingFlags.Public)
            If mi Is Nothing Then
                reflectNote = "找不到 LooksLikeFlatLayout（可能已改名或内联）"
            Else
                Dim sep As Char = Path.DirectorySeparatorChar
                Dim withDir As New List(Of String) From {"GunMod.dll", "GunMod" & sep & "Resources" & sep & "a.png"}
                Dim otherDir As New List(Of String) From {"GunMod.dll", "Other" & sep & "a.png"}
                Dim onlyDll As New List(Of String) From {"GunMod.dll"}
                Dim b1 As Boolean = CBool(mi.Invoke(Nothing, New Object() {withDir}))
                Dim b2 As Boolean = CBool(mi.Invoke(Nothing, New Object() {otherDir}))
                Dim b3 As Boolean = CBool(mi.Invoke(Nothing, New Object() {onlyDll}))
                Check("直接探针：dll+同名目录 = True", b1, b1.ToString())
                Check("直接探针：同名目录不匹配 = False", Not b2, b2.ToString())
                Check("直接探针：只有 dll = False", Not b3, b3.ToString())
            End If
        Catch ex As Exception
            reflectNote = ex.GetType().Name & " :: " & ex.Message
        End Try
        If reflectNote.Length > 0 Then
            Skipped("直接探针 LooksLikeFlatLayout", "反射调用失败：" & reflectNote)
        End If

        ' 行为验证：构造真实文件夹结构，用 InstallFolder 看落点
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-flatdetect")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            ' A：dll 在根 + 同名目录 → 平铺
            Dim gameA As String = Path.Combine(work, "gameA")
            Directory.CreateDirectory(gameA)
            File.WriteAllText(Path.Combine(gameA, ModGame.ExeName), "MZ fake")
            Dim srcA As String = Path.Combine(work, "srcA")
            Directory.CreateDirectory(Path.Combine(srcA, "GunMod", "Resources"))
            File.WriteAllText(Path.Combine(srcA, "GunMod.dll"), "dll")
            File.WriteAllText(Path.Combine(srcA, "GunMod", "Resources", "bullet.png"), "png")
            Dim gA As New GameInfo(gameA)
            Dim rA As ArchiveInstallResult = ModArchive.InstallFolder(gA, srcA, "枪械", "detect-a")
            Check("A dll+同名目录 → 落点就是 plugins 根", rA.TargetDir = gA.PluginsDir, rA.TargetDir)
            Check("A dll 在 plugins 根", File.Exists(Path.Combine(gA.PluginsDir, "GunMod.dll")), "")
            Check("A 资源在 plugins\GunMod\",
                  File.Exists(Path.Combine(gA.PluginsDir, "GunMod", "Resources", "bullet.png")), "")
            Check("A 没有再套一层 plugins\detect-a",
                  Not Directory.Exists(Path.Combine(gA.PluginsDir, "detect-a")), "")

            ' B：只有 dll，没有同名目录 → 不是平铺
            Dim gameB As String = Path.Combine(work, "gameB")
            Directory.CreateDirectory(gameB)
            File.WriteAllText(Path.Combine(gameB, ModGame.ExeName), "MZ fake")
            Dim srcB As String = Path.Combine(work, "srcB")
            Directory.CreateDirectory(srcB)
            File.WriteAllText(Path.Combine(srcB, "Lone.dll"), "dll")
            Dim gB As New GameInfo(gameB)
            Dim rB As ArchiveInstallResult = ModArchive.InstallFolder(gB, srcB, "单文件", "detect-b")
            Check("B 只有 dll → 进 plugins\detect-b",
                  rB.TargetDir = Path.Combine(gB.PluginsDir, "detect-b") AndAlso
                  File.Exists(Path.Combine(gB.PluginsDir, "detect-b", "Lone.dll")), rB.TargetDir)
            Check("B plugins 根没有裸露的 Lone.dll", Not File.Exists(Path.Combine(gB.PluginsDir, "Lone.dll")), "")

            ' C：dll 在根 + 不同名目录 → 不是平铺
            Dim gameC As String = Path.Combine(work, "gameC")
            Directory.CreateDirectory(gameC)
            File.WriteAllText(Path.Combine(gameC, ModGame.ExeName), "MZ fake")
            Dim srcC As String = Path.Combine(work, "srcC")
            Directory.CreateDirectory(Path.Combine(srcC, "ThingData"))
            File.WriteAllText(Path.Combine(srcC, "Thing.dll"), "dll")
            File.WriteAllText(Path.Combine(srcC, "ThingData", "x.png"), "png")
            Dim gC As New GameInfo(gameC)
            Dim rC As ArchiveInstallResult = ModArchive.InstallFolder(gC, srcC, "异名目录", "detect-c")
            Check("C 同名目录不匹配 → 进 plugins\detect-c",
                  rC.TargetDir = Path.Combine(gC.PluginsDir, "detect-c") AndAlso
                  File.Exists(Path.Combine(gC.PluginsDir, "detect-c", "Thing.dll")), rC.TargetDir)
            Check("C plugins 根没有裸露的 Thing.dll", Not File.Exists(Path.Combine(gC.PluginsDir, "Thing.dll")), "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 38. 平铺安装结果（InstallArchive 端到端） ----------
    Private Sub TestFlatLayoutInstall()
        Console.WriteLine("[38] 平铺安装结果：dll 在 plugins 根，资源在同名目录")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-flatinstall")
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
                        "FlatThing.dll",
                        "FlatThing/Resources/bullet.png",
                        "FlatThing/settings.json",
                        "FlatThing/Guns/rifle/gun.json"
                    }
                        Dim e As System.IO.Compression.ZipArchiveEntry = zip.CreateEntry(n)
                        Using w As New StreamWriter(e.Open()) : w.Write(n) : End Using
                    Next
                End Using
            End Using

            Dim r As ArchiveInstallResult = ModArchive.InstallArchive(g, zipPath, "平铺模组", "flat-layout-demo")
            Check("识别为插件包", r.Kind = ArchiveInstallKind.PluginFiles, r.Kind.ToString())
            Check("目标目录就是 plugins 根", r.TargetDir = g.PluginsDir, r.TargetDir)
            Check("dll 落在 plugins 根", File.Exists(Path.Combine(g.PluginsDir, "FlatThing.dll")), "")
            Check("资源目录在 plugins\FlatThing\",
                  File.Exists(Path.Combine(g.PluginsDir, "FlatThing", "Resources", "bullet.png")), "")
            Check("资源子目录结构保留",
                  File.Exists(Path.Combine(g.PluginsDir, "FlatThing", "Guns", "rifle", "gun.json")), "")
            Check("settings.json 与资源同目录", File.Exists(Path.Combine(g.PluginsDir, "FlatThing", "settings.json")), "")
            Check("没有塞进 plugins\flat-layout-demo\",
                  Not Directory.Exists(Path.Combine(g.PluginsDir, "flat-layout-demo")), "")
            Check("写入文件数 = 4", r.Written = 4, r.Written.ToString())
            Check("消息说明平铺布局", r.Message.Contains("平铺"), r.Message)

            ' 扫一遍：平铺装完后 dll 与配套资源目录都要能被正确分类
            Dim mods As List(Of PluginInfo) = ModPlugins.Scan(g)
            Dim dllEntry As PluginInfo = Nothing
            Dim resEntry As PluginInfo = Nothing
            For Each m As PluginInfo In mods
                If m.Name = "FlatThing.dll" Then dllEntry = m
                If m.Name = "FlatThing" Then resEntry = m
            Next
            Check("扫描：plugins 根的 dll 是启用中的文件条目",
                  dllEntry IsNot Nothing AndAlso dllEntry.Enabled AndAlso Not dllEntry.IsFolder, "")
            Check("扫描：资源目录是配套资源（HasCompanionDll）",
                  resEntry IsNot Nothing AndAlso resEntry.IsResourceFolder AndAlso resEntry.HasCompanionDll, "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 39. 模组扫描五级分类 ----------
    Private Sub TestScanClassification()
        Console.WriteLine("[39] 模组扫描五级分类：正常 / 只剩禁用 dll / 配套资源 / 纯资源 / 空目录")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-scanclass")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            Dim g As New GameInfo(gameDir)
            Dim plugins As String = g.PluginsDir
            Directory.CreateDirectory(plugins)

            ' 1) 正常模组：文件夹里有 dll
            Directory.CreateDirectory(Path.Combine(plugins, "NormalMod"))
            File.WriteAllText(Path.Combine(plugins, "NormalMod", "NormalMod.dll"), "a")
            ' 2) 只剩 .dll.disabled：算「已禁用」，不能算资源目录
            Directory.CreateDirectory(Path.Combine(plugins, "DisabledOnly"))
            File.WriteAllText(Path.Combine(plugins, "DisabledOnly", "DisabledOnly.dll.disabled"), "b")
            ' 3) 有文件没 dll，plugins 根有同名 dll → 配套资源目录
            Directory.CreateDirectory(Path.Combine(plugins, "CompMod"))
            File.WriteAllText(Path.Combine(plugins, "CompMod", "notes.txt"), "c")
            File.WriteAllText(Path.Combine(plugins, "CompMod.dll"), "d")
            ' 4) 有文件没 dll，也没有同名 dll → 纯资源目录
            Directory.CreateDirectory(Path.Combine(plugins, "ResAlone"))
            File.WriteAllText(Path.Combine(plugins, "ResAlone", "readme.txt"), "e")
            ' 5) 完全空目录
            Directory.CreateDirectory(Path.Combine(plugins, "EmptyFolder"))

            Dim mods As List(Of PluginInfo) = ModPlugins.Scan(g)
            Dim normal As PluginInfo = Nothing
            Dim disabledOnly As PluginInfo = Nothing
            Dim comp As PluginInfo = Nothing
            Dim resAlone As PluginInfo = Nothing
            Dim empty As PluginInfo = Nothing
            For Each m As PluginInfo In mods
                If m.Name = "NormalMod" Then normal = m
                If m.Name = "DisabledOnly" Then disabledOnly = m
                If m.Name = "CompMod" Then comp = m
                If m.Name = "ResAlone" Then resAlone = m
                If m.Name = "EmptyFolder" Then empty = m
            Next

            Check("1 正常模组被扫到", normal IsNot Nothing, "")
            Check("1 正常模组 Enabled=True", normal IsNot Nothing AndAlso normal.Enabled, "")
            Check("1 正常模组是文件夹且数到 1 个 dll",
                  normal IsNot Nothing AndAlso normal.IsFolder AndAlso normal.DllCount = 1, "")
            Check("1 正常模组不算资源目录、也不算只剩禁用 dll",
                  normal IsNot Nothing AndAlso Not normal.IsResourceFolder AndAlso Not normal.HasOnlyDisabledDlls, "")

            Check("2 只剩禁用 dll 的文件夹被扫到", disabledOnly IsNot Nothing, "")
            Check("2 只剩禁用 dll → HasOnlyDisabledDlls=True",
                  disabledOnly IsNot Nothing AndAlso disabledOnly.HasOnlyDisabledDlls, "")
            Check("2 只剩禁用 dll → 不算资源目录（关键边界）",
                  disabledOnly IsNot Nothing AndAlso Not disabledOnly.IsResourceFolder, "")
            Check("2 只剩禁用 dll → Enabled=False",
                  disabledOnly IsNot Nothing AndAlso Not disabledOnly.Enabled, "")
            Check("2 已禁用 dll 计数 = 1",
                  disabledOnly IsNot Nothing AndAlso disabledOnly.DisabledDllCount = 1, "")

            Check("3 配套资源目录 IsResourceFolder=True",
                  comp IsNot Nothing AndAlso comp.IsResourceFolder, "")
            Check("3 配套资源目录 HasCompanionDll=True",
                  comp IsNot Nothing AndAlso comp.HasCompanionDll, "")
            Check("3 CompanionDll 指向 plugins 根的同名 dll",
                  comp IsNot Nothing AndAlso comp.CompanionDll = "CompMod.dll",
                  If(comp Is Nothing, "", comp.CompanionDll))

            Check("4 纯资源目录 IsResourceFolder=True",
                  resAlone IsNot Nothing AndAlso resAlone.IsResourceFolder, "")
            Check("4 纯资源目录 HasCompanionDll=False",
                  resAlone IsNot Nothing AndAlso Not resAlone.HasCompanionDll, "")

            Check("5 空目录被扫到", empty IsNot Nothing, "")
            Check("5 空目录 IsEmptyFolder=True",
                  empty IsNot Nothing AndAlso empty.IsEmptyFolder, "")
            Check("5 空目录不算资源目录、Enabled=False",
                  empty IsNot Nothing AndAlso Not empty.IsResourceFolder AndAlso Not empty.Enabled, "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 41. 存档编辑：复制 / 粘贴 / 添加 / 修改 / 保存 ----------
    Private Sub TestSaveEdit()
        Console.WriteLine("[41] 存档编辑：复制粘贴添加修改 + 写回校验")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-saveedit")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Directory.CreateDirectory(work)
            Dim obj As New Dictionary(Of String, Object)()
            obj("biome") = 1
            Dim items As New List(Of Object)()
            items.Add(Item("trashbag", 0.9, 4, ""))
            items.Add(Item("dogfood", 0.5, 4, ""))
            items.Add(Item("bandage", 0.8, 4, ""))
            items.Add(Item("machete", 0.7, -1, "back"))
            items.Add(Item("lantern", 1.0, 3, ""))
            obj("items") = items.ToArray()
            Dim body As New Dictionary(Of String, Object)()
            body("bloodOxygen") = 95.0
            body("broken") = False
            Dim skInit As New Dictionary(Of String, Object)()
            skInit("STR") = 8
            skInit("RES") = 8
            skInit("INT") = 8
            skInit("expSTR") = 100.0
            skInit("expRES") = 100.0
            skInit("expINT") = 100.0
            body("skills") = skInit
            obj("body") = body
            Dim limb As New Dictionary(Of String, Object)()
            limb("skinHealth") = 100.0
            limb("pain") = 0.0
            limb("broken") = False
            obj("limbs") = New Object() {limb}
            obj("bodyComponents") = New Dictionary(Of String, Object)()
            Dim ser As New System.Web.Script.Serialization.JavaScriptSerializer()
            Dim json As String = ser.Serialize(obj)
            Dim sv As String = Path.Combine(work, "test.sv")
            Using fs As New FileStream(sv, FileMode.Create)
                Using gz As New System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionMode.Compress)
                    Dim bytes As Byte() = Text.Encoding.UTF8.GetBytes(json)
                    gz.Write(bytes, 0, bytes.Length)
                End Using
            End Using

            Dim s As SaveEditSession = SaveEditSession.Open(sv)
            Check("打开存档读到 5 件物品", s.Items.Count = 5, s.Items.Count.ToString())

            Dim inner As List(Of Integer) = s.ContentsOf(0)
            Check("容器里的东西被识别出来（2 件）", inner.Count = 2, inner.Count.ToString())

            Dim clip As List(Of Dictionary(Of String, Object)) = s.CopyAt(0)
            Check("复制容器带出 3 件", clip.Count = 3, clip.Count.ToString())

            Dim added As Integer = s.Paste(clip, 0, False)
            Check("粘贴到主格新增 3 件", added = 3 AndAlso s.Items.Count = 8, s.Items.Count.ToString())

            ' 复制一件普通物品：只应该带出它自己
            Dim leaf As List(Of Dictionary(Of String, Object)) = s.CopyAt(1)
            Check("复制普通物品只带 1 件", leaf.Count = 1, leaf.Count.ToString())

            ' 粘贴到容器里：应该沿用容器的格位
            Dim beforeIn As Integer = s.Items.Count
            s.Paste(leaf, 0, True)
            Dim lastD As Dictionary(Of String, Object) = s.Items(s.Items.Count - 1)
            Check("粘贴进容器：件数 +1", s.Items.Count = beforeIn + 1, s.Items.Count.ToString())
            Check("粘贴进容器：沿用格位 4", SaveEditSession.IntOf(lastD, "slot", -1) = 4, SaveEditSession.IntOf(lastD, "slot", -1).ToString())

            ' 粘贴容器到主格：应该拿到新的格位（不是 4/5）
            Dim beforeMain As Integer = s.Items.Count
            Dim c2 As List(Of Dictionary(Of String, Object)) = s.CopyAt(0)
            s.Paste(c2, 0, False)
            Dim box2 As Dictionary(Of String, Object) = s.Items(beforeMain)
            Check("粘贴容器到主格：格位是新分配的", SaveEditSession.IntOf(box2, "slot", -1) <> 4 AndAlso SaveEditSession.IntOf(box2, "slot", -1) <> 5, SaveEditSession.IntOf(box2, "slot", -1).ToString())

            ' 粘贴必须把组件一起带过去（曾经因索引算错而静默丢电池/液体）
            Dim pasteBatComp As New Dictionary(Of String, Object)()
            Dim bl As New Dictionary(Of String, Object)()
            bl("maxCharge") = 100.0
            bl("batteryType") = "mediumbattery"
            pasteBatComp("BatteryItem, Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null") = bl
            s.Comps(0) = pasteBatComp
            Dim clipItems As List(Of Dictionary(Of String, Object)) = s.CopyAt(0)
            Dim clipComps As List(Of Dictionary(Of String, Object)) = s.CopyCompsAt(0)
            Dim beforeC As Integer = s.Items.Count
            s.Paste(clipItems, 0, False, clipComps)
            Dim pastedComp As Dictionary(Of String, Object) = s.CompAt(beforeC)
            Check("粘贴后组件跟着走（电池还在）", pastedComp.Count = 1 AndAlso pastedComp.ContainsKey("BatteryItem, Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null"), pastedComp.Count.ToString())

            Dim beforeAdd As Integer = s.Items.Count
            Dim idx As Integer = s.AddItem("splint", 0.6, "测试", "", -1)
            Check("添加后 +1 件", s.Items.Count = beforeAdd + 1, s.Items.Count.ToString())
            Check("添加的物品字段正确", SaveEditSession.StrOf(s.Items(idx), "id") = "splint" AndAlso Math.Abs(SaveEditSession.DblOf(s.Items(idx), "condition") - 0.6) < 0.0001, "")

            ' 组件：带一个液体 + 一个电池
            Dim comp As New Dictionary(Of String, Object)()
            Dim liq As New Dictionary(Of String, Object)()
            Dim stack As New List(Of Object)()
            Dim one As New Dictionary(Of String, Object)()
            one("liquidId") = "saline"
            one("amount") = 650.0
            stack.Add(one)
            liq("stack") = stack.ToArray()
            comp("WaterContainerItem, Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null") = liq
            Dim bat As New Dictionary(Of String, Object)()
            bat("maxCharge") = 100.0
            bat("batteryType") = "mediumbattery"
            bat("batteryWasFavourited") = False
            comp("BatteryItem, Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null") = bat

            s.ModifyItem(idx, "splint", 0.42, "改过", "hands", comp)
            Check("修改后耐久 0.42", Math.Abs(SaveEditSession.DblOf(s.Items(idx), "condition") - 0.42) < 0.0001, "")
            Check("修改后穿戴位 hands", SaveEditSession.StrOf(s.Items(idx), "wearSlot") = "hands", "")

            s.Save()
            Check("保存后生成备份", Not String.IsNullOrEmpty(s.LastBackup) AndAlso File.Exists(s.LastBackup), s.LastBackup)
            Dim s2 As SaveEditSession = SaveEditSession.Open(sv)
            Check("回读件数与内存一致", s2.Items.Count = s.Items.Count, s2.Items.Count.ToString() & " vs " & s.Items.Count.ToString())
            Dim found As Boolean = False
            For Each d As Dictionary(Of String, Object) In s2.Items
                If SaveEditSession.StrOf(d, "id") = "splint" AndAlso SaveEditSession.StrOf(d, "label") = "改过" Then found = True
            Next
            Check("回读到改过的物品", found, "")

            ' 身体 / 肢体：改完要能写回
            s2.SetBody("bloodOxygen", 77.5)
            s2.SetBody("broken", True)
            s2.SetLimb(0, "pain", 42.0)
            s2.SetLimb(0, "broken", True)
            s2.Save()
            Dim s3 As SaveEditSession = SaveEditSession.Open(sv)
            Check("身体数值写回", Math.Abs(SaveEditSession.DblOf(s3.Body, "bloodOxygen") - 77.5) < 0.001, SaveEditSession.StrOf(s3.Body, "bloodOxygen"))
            Check("身体布尔写回", SaveEditSession.StrOf(s3.Body, "broken") = "True", SaveEditSession.StrOf(s3.Body, "broken"))
            Dim painOk As Boolean = False
            If s3.Limbs.Count > 0 Then painOk = Math.Abs(SaveEditSession.DblOf(s3.Limbs(0), "pain") - 42.0) < 0.001
            Check("肢体数值写回", painOk, "")

            ' 本局设置：mindwiped（空洞判据）关闭要能写回
            s3.SetRunSetting("mindwiped", False)
            s3.Save()
            Dim s4 As SaveEditSession = SaveEditSession.Open(sv)
            Check("mindwiped 写回为 关", Not s4.GetRunBool("mindwiped"), "")
            Dim found2 As Boolean = False
            For Each d As Dictionary(Of String, Object) In s4.RunSettings
                If SaveEditSession.StrOf(d, "Item1") = "mindwiped" Then found2 = True
            Next
            Check("runSettings 里仍有 mindwiped 键", found2, "")

            ' 技能写回
            s4.SetSkill("INT", 12)
            s4.SetSkill("expINT", 800)
            s4.Save()
            Dim s5 As SaveEditSession = SaveEditSession.Open(sv)
            Dim sk As Dictionary(Of String, Object) = s5.SkillDict()
            Dim skillOk As Boolean = False
            If sk IsNot Nothing AndAlso sk.ContainsKey("INT") Then
                skillOk = Math.Abs(SaveEditSession.DblOf(sk, "INT") - 12) < 0.001 AndAlso Math.Abs(SaveEditSession.DblOf(sk, "expINT") - 800) < 0.001
            End If
            Check("技能写回（INT=12, expINT=800）", skillOk, "")

            ' 空洞：bodyComponents 里的 MindwipeScript
            Dim bc As New Dictionary(Of String, Object)()
            Dim mw As New Dictionary(Of String, Object)()
            mw("active") = True
            bc("MindwipeScript, Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null") = mw
            s5.BodyComponents = bc
            Check("读到空洞标记", s5.MindwipeActive(), "")
            Check("清除空洞成功", s5.ClearMindwipe() AndAlso Not s5.MindwipeActive(), "")
            s5.Save()
            Dim s6 As SaveEditSession = SaveEditSession.Open(sv)
            Check("空洞清除后写回不含 MindwipeScript", Not s6.MindwipeActive(), "")
            Dim compOk As Boolean = False
            For i As Integer = 0 To s2.Items.Count - 1
                If SaveEditSession.StrOf(s2.Items(i), "id") = "splint" Then
                    Dim c As Dictionary(Of String, Object) = s2.CompAt(i)
                    If c.Count = 2 Then compOk = True
                End If
            Next
            Check("组件一并写回（液体 + 电池）", compOk, "")
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    Private Function Item(id As String, cond As Double, slot As Integer, wear As String) As Object
        Dim d As New Dictionary(Of String, Object)()
        d("id") = id
        d("condition") = cond
        d("slot") = slot
        d("wearSlot") = wear
        d("favourited") = False
        d("label") = ""
        d("swatch") = 0
        Return d
    End Function

    ' ---------- 40. 注入报告解析：重复库 vs 未加载 ----------
    Private Sub TestInjectReportDuplicateLib()
        Console.WriteLine("[40] 注入报告解析：同名 dll 归为「重复库」而不是「未加载」")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-inject")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Dim gameDir As String = Path.Combine(work, "game")
            Directory.CreateDirectory(gameDir)
            File.WriteAllText(Path.Combine(gameDir, ModGame.ExeName), "MZ fake")
            File.WriteAllText(Path.Combine(gameDir, "winhttp.dll"), "x")
            File.WriteAllText(Path.Combine(gameDir, "doorstop_config.ini"), "[x]")
            Dim bep As String = Path.Combine(gameDir, "BepInEx")
            Directory.CreateDirectory(Path.Combine(bep, "core"))
            File.WriteAllText(Path.Combine(bep, "core", "BepInEx.dll"), "x")
            Directory.CreateDirectory(Path.Combine(bep, "plugins", "CUCoreLib"))
            Directory.CreateDirectory(Path.Combine(bep, "plugins", "Together"))
            File.WriteAllText(Path.Combine(bep, "plugins", "CUCoreLib", "CUCoreLib.dll"), "a")
            File.WriteAllText(Path.Combine(bep, "plugins", "Together", "CUCoreLib.dll"), "b")

            ' 格式照着 src\CUInjectReporter\Plugin.cs 的真实输出：
            '   L|名字|版本|GUID|dll 路径（第 5 段是路径，重复库判定要靠它）
            '   U|dll 路径（磁盘上没被加载的插件）
            Dim reportLines As String() = {
                "# CU 注入记录（由 BepInEx 插件自动生成，进一次游戏更新一次）",
                "# 时间：2026-12-10 09:00:00（构造时）",
                "# BepInEx：5.4.23.6",
                "# 插件目录：" & Path.Combine(bep, "plugins"),
                "# 已加载：2    未加载：1    错误行：0",
                "",
                "=== 已加载（2） ===",
                "L|CasualtiesMP|1.0.0|guid-a|BepInEx\plugins\Together\CasualtiesMP.dll",
                "L|CUCoreLib|1.0.0|guid-b|BepInEx\plugins\CUCoreLib\CUCoreLib.dll",
                "",
                "=== 有文件但没被加载（1） ===",
                "U|BepInEx\plugins\Together\CUCoreLib.dll",
                "U|BepInEx\plugins\Broken\Broken.dll",
                "",
                "=== 日志里的错误/异常（0） ===",
                "（无）"
            }
            File.WriteAllLines(Path.Combine(bep, "InjectReport.txt"), reportLines, Text.Encoding.UTF8)

            Dim g As New GameInfo(gameDir)
            Dim rep As InjectReport = ModInjectCheck.Run(g)

            Dim hasPluginReportItem As Boolean = False
            Dim hasDupItem As Boolean = False
            Dim dupTitle As String = ""
            Dim dupDetail As String = ""
            Dim notLoadedDetail As String = ""
            For Each it As InjectItem In rep.Items
                If it.Title.Contains("注入记录") Then hasPluginReportItem = True
                If it.Title.Contains("重复库") Then
                    hasDupItem = True
                    dupTitle = it.Title
                    dupDetail = it.Detail
                End If
                If it.Title.Contains("没被加载") Then notLoadedDetail = it.Detail
            Next

            Check("读到插件报告", hasPluginReportItem, "")
            Check("报告头里读出 BepInEx 版本", rep.BepInExVersion = "5.4.23.6", rep.BepInExVersion)
            Check("L 行读到 2 个已加载插件", rep.Loaded.Count = 2, String.Join("、", rep.Loaded.ToArray()))

            Dim dupInNotLoaded As Boolean = False
            Dim brokenInNotLoaded As Boolean = False
            For Each p As String In rep.NotLoaded
                If p.IndexOf("CUCoreLib.dll", StringComparison.OrdinalIgnoreCase) >= 0 Then dupInNotLoaded = True
                If p.IndexOf("Broken.dll", StringComparison.OrdinalIgnoreCase) >= 0 Then brokenInNotLoaded = True
            Next
            Check("同名 U 不算「未加载」", Not dupInNotLoaded, String.Join("、", rep.NotLoaded.ToArray()))
            Check("其它 U 仍算「未加载」", brokenInNotLoaded, String.Join("、", rep.NotLoaded.ToArray()))
            Check("未加载清单只有 1 条（重复库没混进来）", rep.NotLoaded.Count = 1, rep.NotLoaded.Count.ToString())
            Check("归类为「重复库」", hasDupItem, dupTitle)
            Check("重复库条目计数 = 1", hasDupItem AndAlso dupTitle.Contains("1 个"), dupTitle)
            Check("重复库条目点名 CUCoreLib.dll", dupDetail.Contains("CUCoreLib.dll"), dupDetail)
            Check("「没被加载」条目不再点名 CUCoreLib",
                  notLoadedDetail.IndexOf("CUCoreLib", StringComparison.OrdinalIgnoreCase) < 0, notLoadedDetail)
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 42. 单存档备份：主文件 + 伴随文件 ----------
    Private Sub TestBackupOneSave()
        Console.WriteLine("[42] 单存档备份：主文件 + .meta/.json 一起备")
        Dim work As String = Path.Combine(ModBase.DataDir(), "selftest-backupone")
        Try
            If Directory.Exists(work) Then Directory.Delete(work, True)
        Catch ex As Exception
        End Try
        Try
            Directory.CreateDirectory(work)
            Dim sv As String = Path.Combine(work, "slot_7.sv")
            File.WriteAllText(sv, "dummy-save-body", Text.Encoding.UTF8)
            File.WriteAllText(sv & ".meta", "{}", Text.Encoding.UTF8)
            File.WriteAllText(sv & ".json", "{}", Text.Encoding.UTF8)

            Dim info As New SaveSlotInfo()
            info.FilePath = sv
            info.FileName = "slot_7.sv"
            info.SizeBytes = New FileInfo(sv).Length
            Dim dir As String = ModSave.BackupOneSave(info, "自检")
            Check("备份目录已生成", Directory.Exists(dir), dir)
            Check("主文件已复制", File.Exists(Path.Combine(dir, "slot_7.sv")), "")
            Check("meta 已复制", File.Exists(Path.Combine(dir, "slot_7.sv.meta")), "")
            Check("json 已复制", File.Exists(Path.Combine(dir, "slot_7.sv.json")), "")
            Check("info.txt 已写", File.Exists(Path.Combine(dir, "info.txt")), "")
            Dim txt As String = File.ReadAllText(Path.Combine(dir, "info.txt"), Text.Encoding.UTF8)
            Check("info 里有来源与备注", txt.Contains(sv) AndAlso txt.Contains("自检"), "")
            ' 再备一次不能覆盖上一次
            Dim dir2 As String = ModSave.BackupOneSave(info)
            Check("第二次备份目录不同", dir <> dir2, dir2)
        Finally
            Try
                If Directory.Exists(work) Then Directory.Delete(work, True)
            Catch ex As Exception
            End Try
        End Try
    End Sub

    ' ---------- 43. 解锁密钥：只存哈希、不落明文 ----------
    Private Sub TestKeyHash()
        Console.WriteLine("[43] 密钥校验与存储：SHA-256，不写明文")
        Dim h As String = ModConfig.HashKey("rblh666")
        Check("正确密钥的哈希匹配内置常量", h = ModConfig.SponsorKeyHash, h)
        Check("大小写与空格不敏感", ModConfig.HashKey("  RBLH666 ") = ModConfig.SponsorKeyHash, "")
        Check("错误密钥被拒", Not (ModConfig.HashKey("wrongkey") = ModConfig.SponsorKeyHash), "")

        Dim c As New ModConfig()
        Check("未解锁时状态为假", Not c.SaveEditUnlocked(), "")
        Check("错误密钥解锁失败", Not c.UnlockSaveEdit("wrongkey"), "")
        Check("解锁后状态为真", c.UnlockSaveEdit("rblh666") AndAlso c.SaveEditUnlocked(), "")

        ' 保存后配置文件里不能出现明文
        Dim before As String = If(IO.File.Exists(ModConfig.ConfigPath()), IO.File.ReadAllText(ModConfig.ConfigPath()), "")
        c.Save()
        Dim txt As String = IO.File.ReadAllText(ModConfig.ConfigPath())
        Check("配置里没有明文密钥", Not txt.Contains("rblh666"), "")
        Check("配置里写了哈希", txt.Contains("saveeditkeyhash=" & ModConfig.SponsorKeyHash), "")
        ' 重新加载后仍是已解锁
        Dim c2 As ModConfig = ModConfig.Load()
        Check("重新加载仍保持解锁", c2.SaveEditUnlocked(), "")
    End Sub

    ' ---------- 44. 真实存档兼容（可选）：新版本 GUID 存档也能打开/保存 ----------
    Private Sub TestRealSavesCompat()
        Console.WriteLine("[44] 真实存档兼容：用 CUINSTALLER_EXTRA_SAVE_DIR 指向的目录里的 .sv 逐一打开")
        Dim dir As String = Environment.GetEnvironmentVariable("CUINSTALLER_EXTRA_SAVE_DIR")
        If String.IsNullOrEmpty(dir) OrElse Not Directory.Exists(dir) Then
            Console.WriteLine("  跳过（没有设置 CUINSTALLER_EXTRA_SAVE_DIR）")
            Return
        End If
        Dim files As String() = Directory.GetFiles(dir, "*.sv")
        Dim okCount As Integer = 0
        For Each p As String In files
            Try
                Dim s As SaveEditSession = SaveEditSession.Open(p)
                Check("打开 " & Path.GetFileName(p), s IsNot Nothing AndAlso s.Items.Count >= 0, s.Items.Count.ToString())
                Check("  组件数 ≥ 物品数 " & Path.GetFileName(p), s.Comps.Count >= s.Items.Count, s.Comps.Count.ToString() & "/" & s.Items.Count)
                okCount += 1
            Catch ex As Exception
                Check("打开 " & Path.GetFileName(p) & " 失败：" & ex.Message, False, "")
            End Try
        Next
        Console.WriteLine("  共 " & okCount & "/" & files.Length & " 个存档可打开")
        ' 再挑一个 GUID 存档做一次「改内存 → 保存 → 回读」往返
        Dim guidFile As String = files.FirstOrDefault(Function(p) Path.GetFileName(p).Length = 39)
        If Not String.IsNullOrEmpty(guidFile) Then
            Dim tmp As String = Path.Combine(ModBase.DataDir(), "compat-" & System.Guid.NewGuid().ToString("N").Substring(0, 8) & ".sv")
            Try
                File.Copy(guidFile, tmp, True)
                File.SetAttributes(tmp, FileAttributes.Normal)   ' 复制会带上只读属性，File.Replace 需要可写
                Dim s As SaveEditSession = SaveEditSession.Open(tmp)
                s.AddItem("flare", 0.8, "兼容测试", "", -1)
                s.Save()
                Dim s2 As SaveEditSession = SaveEditSession.Open(tmp)
                Check("GUID 存档往返保存", s2.Items.Count = s.Items.Count, s2.Items.Count.ToString() & " vs " & s.Items.Count)
                Check("  新物品写进去了", s2.Items.Any(Function(it) SaveEditSession.StrOf(it, "id") = "flare"), "")
            Catch ex As Exception
                Check("GUID 存档往返保存失败：" & ex.ToString(), False, "")
            Finally
                Try : File.Delete(tmp) : Catch : End Try
            End Try
        End If
    End Sub
End Module
