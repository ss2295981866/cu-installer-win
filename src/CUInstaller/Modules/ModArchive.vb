
Imports System.IO
Imports System.IO.Compression
Imports SharpCompress.Archives
Imports SharpCompress.Common

Public Enum ArchiveInstallKind
    Unknown = 0
    ''' <summary>装到 BepInEx\plugins\ 下。</summary>
    PluginFiles = 1
    ''' <summary>按游戏根目录铺开（自带 BepInEx 结构）。</summary>
    GameRootLayout = 2
    ''' <summary>没有 dll，只有资源（贴图/音效/数据）——照样装进 plugins 子目录。</summary>
    ResourceOnly = 3
End Enum

Public Class ArchiveInstallResult
    Public Property Kind As ArchiveInstallKind = ArchiveInstallKind.Unknown
    Public Property Written As Integer = 0
    Public Property TargetDir As String = ""
    ''' <summary>没装的文件 + 原因。</summary>
    Public Property Skipped As New List(Of String)()
    ''' <summary>实际写进磁盘的绝对路径。</summary>
    Public Property Files As New List(Of String)()
    Public Property BackupDir As String = ""
    Public Property Message As String = ""
End Class

''' <summary>
''' 把下载到的模组包装进游戏目录。
''' 规则（按优先级）：
'''   1. 包里带 BepInEx 结构  → 按游戏根目录铺开，多余的东西收进 plugins\&lt;模组&gt;
'''   2. 根目录就是 plugins/patchers/config（且里面有 dll）→ 映射到 BepInEx 下
'''   3. 其它情况            → 整包装进 plugins\<模组名>\（一个模组一个文件夹）
'''   4. 其它（含贴图/音效/文档）→ 整个包进 plugins\&lt;模组名&gt;\，结构原样保留
''' 覆盖已有文件前会备份到 数据目录\backups\。
''' </summary>
Public Module ModArchive

    Public ReadOnly SupportedDirectExt As String() = {".zip"}

    ''' <summary>绝不安装的危险文件（安装器/脚本）。</summary>
    Private ReadOnly DangerousExt As String() = {".exe", ".msi", ".bat", ".cmd", ".ps1", ".vbs", ".lnk", ".scr", ".jar"}

    ''' <summary>由本程序管理的 BepInEx 引导文件，模组包里的不覆盖。</summary>
    Private ReadOnly DoorstopNames As String() = {"winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt"}

    Public Function ExtensionOf(path As String) As String
        If String.IsNullOrEmpty(path) Then Return ""
        Return IO.Path.GetExtension(path).ToLowerInvariant()
    End Function

    Public Function IsZip(path As String) As Boolean
        Return ExtensionOf(path) = ".zip"
    End Function

    Public Function IsMaybeExtractable(path As String) As Boolean
        Dim e As String = ExtensionOf(path)
        Return e = ".zip" OrElse e = ".7z" OrElse e = ".rar"
    End Function

    ' ---------------- 对外入口 ----------------

    ''' <summary>安装一个下载好的压缩包。</summary>
    Public Function InstallArchive(game As GameInfo, archivePath As String, displayName As String,
                                   Optional folderId As String = "") As ArchiveInstallResult
        CheckGame(game)
        If String.IsNullOrEmpty(archivePath) OrElse Not File.Exists(archivePath) Then Throw New FileNotFoundException("文件不存在：" & archivePath)

        Dim ext As String = ExtensionOf(archivePath)
        Dim tmp As String = NewTempDir("cu-mod")
        Try
            If ext = ".zip" Then
                ExtractZip(archivePath, tmp)
            ElseIf ext = ".7z" OrElse ext = ".rar" Then
                If Not TryExtractWithSharp(archivePath, tmp) AndAlso Not TryExtractWithTar(archivePath, tmp) Then
                    Throw New NotSupportedException("这个是 " & ext & " 压缩包，系统 tar 也解不开。" & vbCrLf &
                                                    "文件已下载到：" & archivePath & vbCrLf &
                                                    "请用 7-Zip/WinRAR 解压后，把里面的文件夹拖进程序窗口。")
                End If
            Else
                Throw New NotSupportedException("不支持的压缩格式：" & ext & "（支持 zip，7z/rar 会尝试用系统 tar 解）")
            End If

            Dim r As ArchiveInstallResult = InstallFolder(game, tmp, displayName, folderId)
            CheckDuplicateDlls(game, r)
            If ext <> ".zip" Then r.Message &= "（" & ext.TrimStart("."c) & " 包）"
            Return r
        Finally
            ModBase.DeleteTree(tmp)
        End Try
    End Function

    ''' <summary>Release 里直接给单个 dll 的情况。</summary>
    Public Function InstallSingleFile(game As GameInfo, filePath As String, displayName As String,
                                      Optional fileNameOverride As String = "",
                                      Optional folderId As String = "") As ArchiveInstallResult
        CheckGame(game)
        If String.IsNullOrEmpty(filePath) OrElse Not File.Exists(filePath) Then Throw New FileNotFoundException("文件不存在：" & filePath)
        Dim ext As String = ExtensionOf(filePath)
        If ext <> ".dll" Then Throw New NotSupportedException("只支持单个 .dll 或 zip/7z/rar 压缩包，这个是 " & ext)

        Dim result As New ArchiveInstallResult()
        Dim target As String = Path.Combine(game.PluginsDir, DiskFolderName(displayName, folderId))
        Directory.CreateDirectory(target)
        Dim wanted As String = If(String.IsNullOrWhiteSpace(fileNameOverride), Path.GetFileName(filePath), fileNameOverride.Trim())
        wanted = SanitizeFolderName(Path.GetFileName(wanted))
        If Not wanted.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) AndAlso
           Not wanted.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) Then
            wanted &= ".dll"
        End If
        Dim dest As String = Path.Combine(target, wanted)
        CopyFileWithBackup(game, filePath, dest, result)
        result.Kind = ArchiveInstallKind.PluginFiles
        result.TargetDir = target
        result.Message = "单个 dll 装进 plugins\" & DiskFolderName(displayName, folderId)
        ModBase.LogInfo("安装单个 dll：" & dest)
        Return result
    End Function

    ''' <summary>把压缩包解到临时目录（调用方负责删）。</summary>
    Public Function ExtractToTemp(archivePath As String) As String
        If String.IsNullOrEmpty(archivePath) OrElse Not File.Exists(archivePath) Then
            Throw New FileNotFoundException("文件不存在：" & archivePath)
        End If
        Dim ext As String = ExtensionOf(archivePath)
        Dim tmp As String = NewTempDir("cu-upd")
        If ext = ".zip" Then
            ExtractZip(archivePath, tmp)
            Return tmp
        End If
        If ext = ".7z" OrElse ext = ".rar" Then
            If TryExtractWithSharp(archivePath, tmp) Then Return tmp
            If TryExtractWithTar(archivePath, tmp) Then Return tmp
            ModBase.DeleteTree(tmp)
            Throw New NotSupportedException("这个 " & ext & " 解不开，请手动更新。")
        End If
        ModBase.DeleteTree(tmp)
        Throw New NotSupportedException("不支持的压缩格式：" & ext)
    End Function

    ' ---------------- 核心：把解开的目录装进游戏 ----------------

    Public Function InstallFolder(game As GameInfo, folder As String, displayName As String,
                                  Optional folderId As String = "") As ArchiveInstallResult
        CheckGame(game)
        If Not Directory.Exists(folder) Then Throw New DirectoryNotFoundException("解压目录不存在：" & folder)

        Dim result As New ArchiveInstallResult()
        Try
            InstallFolderCore(game, folder, displayName, folderId, result)
            Return result
        Catch ex As Exception
            RollbackInstall(game, result)
            Throw
        End Try
    End Function

    ''' <summary>真正的安装流程；失败时由 InstallFolder 回滚。</summary>
    Private Sub InstallFolderCore(game As GameInfo, folder As String, displayName As String,
                                  folderId As String, result As ArchiveInstallResult)

        ' 1) 下钻「只有一层外壳目录」的包（最多 3 层，且不穿透 BepInEx / 数据目录）
        Dim base As String = folder
        Dim wrapper As String = ""
        Dim guard As Integer = 0
        While guard < 3
            guard += 1
            Dim w As String = SingleWrapperName(base)
            If w.Length = 0 Then Exit While
            Dim wl As String = w.ToLowerInvariant()
            If wl = "bepinex" OrElse wl = "casualtiesunknown_data" Then Exit While
            base = Path.Combine(base, w)
            wrapper = w
        End While

        ' 2) 收集文件（跳过系统垃圾）
        Dim files As New List(Of String)()
        For Each f As String In Directory.GetFiles(base, "*", SearchOption.AllDirectories)
            Dim rel As String = Relative(base, f)
            If IsJunkEntry(rel) Then
                result.Skipped.Add("系统垃圾：" & rel)
            Else
                files.Add(rel)
            End If
        Next
        If files.Count = 0 Then Throw New IOException("压缩包里没有可安装的文件（或只有系统垃圾）。")

        ' 3) 自带 BepInEx 结构？
        Dim bepPrefixOrg As String = DetectBepInExPrefix(files)
        Dim bepPrefix As String = bepPrefixOrg
        If bepPrefix IsNot Nothing Then
            InstallGameRootLayout(game, base, files, bepPrefix, displayName, folderId, result)
            Return
        End If

        ' 4) 根目录就是 plugins/patchers/config，且里面有 dll → 当作 BepInEx 相对路径
        Dim rootFolder As String = RootPluginFolder(files)
        If rootFolder.Length > 0 Then
            InstallBepInExRelative(game, base, files, rootFolder, displayName, folderId, result)
            Return
        End If

        ' 4.5) 游戏数据目录（语言包等）：按游戏根目录铺开
        If HasGameDataFiles(files) Then
            InstallGameDataLayout(game, base, files, bepPrefixOrg, displayName, folderId, result)
            Return
        End If

        ' 4.6) 纯语言包（没有 dll，全是 json）→ 装进 CasualtiesUnknown_Data\Lang
        If LooksLikeLangPack(files) Then
            InstallLangFiles(game, base, files, result)
            Return
        End If

        Dim dlls As Integer = 0
        For Each rel As String In files
            If ModPlugins.IsPluginFile(Path.GetFileName(rel)) Then dlls += 1
        Next

        ' 5) 一律用文件夹包住：一个模组一个文件夹，便于禁用/卸载

        ' 5.5) 平铺布局的模组（dll 在根 + 同名资源目录）必须平铺，否则模组自己找不到资源
        '      实测：New Firearms 会报「NewFirearms/ is missing! Did you unpacked too deep?」
        If LooksLikeFlatLayout(files) Then
            For Each rel As String In files
                If IsDangerous(rel) Then
                    result.Skipped.Add("可执行/脚本，跳过：" & rel)
                    Continue For
                End If
                CopyFileWithBackup(game, Path.Combine(base, rel), SafeCombine(game.PluginsDir, rel), result)
            Next
            result.Kind = If(dlls > 0, ArchiveInstallKind.PluginFiles, ArchiveInstallKind.ResourceOnly)
            result.TargetDir = game.PluginsDir
            result.Message = "这个模组要求平铺布局（dll 在根 + 同名资源目录），已按作者要求铺进 plugins"
            ModBase.LogInfo("安装模组包：" & result.Message)
            Return
        End If        ' 6) 常规：整包进 plugins\<模组名>\
        Dim modFolder As String = If(wrapper.Length > 0, SanitizeFolderName(wrapper), DiskFolderName(displayName, folderId))
        Dim bad As String = modFolder.ToLowerInvariant()
        If bad = "bepinex" OrElse bad = "plugins" OrElse bad = "patchers" OrElse bad = "config" OrElse bad = "core" Then
            modFolder = DiskFolderName(displayName, folderId)
        End If
        Dim targetRoot As String = Path.Combine(game.PluginsDir, modFolder)

        For Each rel As String In files
            If IsDangerous(rel) Then
                result.Skipped.Add("可执行/脚本，跳过：" & rel)
                Continue For
            End If
            CopyFileWithBackup(game, Path.Combine(base, rel), SafeCombine(targetRoot, rel), result)
        Next

        result.Kind = If(dlls > 0, ArchiveInstallKind.PluginFiles, ArchiveInstallKind.ResourceOnly)
        result.TargetDir = targetRoot
        ' 目录名是纯数字时，消息里带上模组名，免得用户看不懂 plugins\828 是什么
        Dim folderLabel As String = modFolder
        If IsAllDigits(modFolder) AndAlso displayName.Trim().Length > 0 AndAlso
           Not String.Equals(displayName.Trim(), modFolder, StringComparison.OrdinalIgnoreCase) Then
            folderLabel = modFolder & "（" & displayName.Trim() & "）"
        End If
        If dlls = 0 Then
            result.Message = "包里没有 dll，作为资源包装进 plugins\" & folderLabel
        Else
            result.Message = "装进 plugins\" & folderLabel & "（" & dlls & " 个 dll，共 " & result.Written & " 个文件）"
        End If
        ' 这类模组原来是「dll 在 plugins 根 + 同名资源目录」，可能写死了 plugins\名字\

        ModBase.LogInfo("安装模组包：" & result.Message)
    End Sub

    ''' <summary>BepInEx 结构：BepInEx\ 与 数据目录 铺到游戏根，其余收进 plugins\&lt;模组&gt;。</summary>
    Private Sub InstallGameRootLayout(game As GameInfo, base As String, files As List(Of String),
                                      bepPrefix As String, displayName As String, folderId As String,
                                      result As ArchiveInstallResult)
        result.Kind = ArchiveInstallKind.GameRootLayout
        Dim sep As Char = Path.DirectorySeparatorChar
        Dim modFolder As String = DiskFolderName(displayName, folderId)
        Dim extras As New List(Of String)()

        For Each rel As String In files
            ' 危险文件一律不装：放在最前面，任何分支（含 extras、BepInEx 前缀）都拦得住
            If IsDangerous(rel) Then
                result.Skipped.Add("可执行/脚本，跳过：" & rel)
                Continue For
            End If
            Dim inner As String = rel
            If bepPrefix.Length > 0 Then
                If Not rel.StartsWith(bepPrefix, StringComparison.OrdinalIgnoreCase) Then
                    extras.Add(rel)
                    Continue For
                End If
                inner = rel.Substring(bepPrefix.Length)
            End If

            If IsBepInExCore(inner) Then
                result.Skipped.Add("BepInEx 核心文件（由本程序管理，跳过）：" & rel)
            ElseIf inner.StartsWith("bepinex" & sep, StringComparison.OrdinalIgnoreCase) OrElse
               inner.StartsWith("casualtiesunknown_data" & sep, StringComparison.OrdinalIgnoreCase) Then
                CopyFileWithBackup(game, Path.Combine(base, rel), SafeCombine(game.Dir, inner), result)
            ElseIf IsDangerous(inner) Then
                result.Skipped.Add("可执行/脚本，跳过：" & rel)
            ElseIf IsDoorstop(inner) Then
                result.Skipped.Add("BepInEx 引导文件（本程序已管理）：" & rel)
            Else
                extras.Add(rel)
            End If
        Next

        ' 附加文件（文档、图标、作者放错位置的资源）统一收进 plugins\<模组>\，不丢也不污染根目录
        If extras.Count > 0 Then
            Dim extraRoot As String = Path.Combine(game.PluginsDir, modFolder)
            For Each rel As String In extras
                If IsDangerous(rel) Then
                    result.Skipped.Add("可执行/脚本，跳过：" & rel)
                    Continue For
                End If
                Dim inner2 As String = rel
                If bepPrefix.Length > 0 AndAlso rel.StartsWith(bepPrefix, StringComparison.OrdinalIgnoreCase) Then
                    inner2 = rel.Substring(bepPrefix.Length)
                End If
                CopyFileWithBackup(game, Path.Combine(base, rel), SafeCombine(extraRoot, inner2), result)
            Next
            result.Message = "按 BepInEx 结构安装（" & result.Written & " 个文件）；另有 " & extras.Count &
                             " 个附加文件放进 plugins\" & modFolder
        Else
            result.Message = "按 BepInEx 结构安装（" & result.Written & " 个文件）"
        End If
        If bepPrefix.Length > 0 Then
            result.Message &= "，已去掉外壳目录 " & bepPrefix.TrimEnd(sep)
        End If
        result.TargetDir = game.Dir
        ModBase.LogInfo("安装模组包：" & result.Message)
    End Sub

    ''' <summary>根目录是 plugins/patchers/config：映射到 BepInEx\ 下。</summary>
    Private Sub InstallBepInExRelative(game As GameInfo, base As String, files As List(Of String),
                                       rootFolder As String, displayName As String, folderId As String,
                                       result As ArchiveInstallResult)
        result.Kind = ArchiveInstallKind.GameRootLayout
        Dim sep As Char = Path.DirectorySeparatorChar
        Dim modFolder As String = DiskFolderName(displayName, folderId)
        For Each rel As String In files
            If IsDangerous(rel) Then
                result.Skipped.Add("可执行/脚本，跳过：" & rel)
                Continue For
            End If
            Dim inner As String
            If rel.StartsWith(rootFolder & sep, StringComparison.OrdinalIgnoreCase) Then
                inner = "bepinex" & sep & rel
            Else
                inner = "bepinex" & sep & "plugins" & sep & modFolder & sep & rel
            End If
            If IsBepInExCore(inner) Then
                result.Skipped.Add("BepInEx 核心文件（由本程序管理，跳过）：" & rel)
            Else
                CopyFileWithBackup(game, Path.Combine(base, rel), SafeCombine(game.Dir, inner), result)
            End If
        Next
        result.TargetDir = game.Dir
        result.Message = "按 BepInEx 结构安装（根目录已是 " & rootFolder & "，共 " & result.Written & " 个文件）"
        ModBase.LogInfo("安装模组包：" & result.Message)
    End Sub

    ' ---------------- 探测 ----------------

    ''' <summary>找 BepInEx 段；返回外壳前缀（可能为 ""），没有则返回 Nothing。</summary>
    Public Function DetectBepInExPrefix(files As List(Of String)) As String
        Dim sep As Char = Path.DirectorySeparatorChar
        Dim counts As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        Dim anyPrefix As String = Nothing
        For Each rel As String In files
            Dim idx As Integer = rel.IndexOf("bepinex" & sep, StringComparison.OrdinalIgnoreCase)
            If idx < 0 AndAlso rel.StartsWith("bepinex" & sep, StringComparison.OrdinalIgnoreCase) Then idx = 0
            If idx < 0 Then Continue For
            Dim pfx As String = rel.Substring(0, idx)
            If anyPrefix Is Nothing Then anyPrefix = pfx
            Dim inner As String = rel.Substring(idx + "bepinex".Length + 1)
            Dim looksReal As Boolean =
                inner.StartsWith("plugins" & sep, StringComparison.OrdinalIgnoreCase) OrElse
                inner.StartsWith("patchers" & sep, StringComparison.OrdinalIgnoreCase) OrElse
                inner.StartsWith("core" & sep, StringComparison.OrdinalIgnoreCase) OrElse
                inner.StartsWith("config" & sep, StringComparison.OrdinalIgnoreCase) OrElse
                inner.StartsWith("monomod" & sep, StringComparison.OrdinalIgnoreCase)
            If looksReal Then
                If counts.ContainsKey(pfx) Then counts(pfx) = counts(pfx) + 1 Else counts(pfx) = 1
            End If
        Next
        If counts.Count = 0 Then
            If anyPrefix Is Nothing Then Return Nothing
            Return anyPrefix
        End If
        Dim best As String = Nothing
        Dim bestCount As Integer = -1
        For Each kv As KeyValuePair(Of String, Integer) In counts
            If kv.Value > bestCount Then
                best = kv.Key
                bestCount = kv.Value
            End If
        Next
        If counts.Count > 1 Then
            ModBase.LogInfo("包里有 " & counts.Count & " 处 BepInEx，选用「" & If(best.Length = 0, "<根>", best) & "」")
        End If
        Return If(best, "")
    End Function

    ''' <summary>根目录直接是 plugins/patchers/config 且含 dll 时，返回那个目录名。</summary>
    Private Function RootPluginFolder(files As List(Of String)) As String
        Dim sep As Char = Path.DirectorySeparatorChar
        For Each name As String In New String() {"plugins", "patchers", "config"}
            Dim hasDll As Boolean = False
            For Each rel As String In files
                If rel.StartsWith(name & sep, StringComparison.OrdinalIgnoreCase) AndAlso
                   rel.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) Then
                    hasDll = True
                    Exit For
                End If
            Next
            If hasDll Then Return name
        Next
        Return ""
    End Function

    ''' <summary>根目录只有一个子目录（没有文件）时返回它的名字。</summary>
    Private Function SingleWrapperName(folder As String) As String
        If Not Directory.Exists(folder) Then Return ""
        Dim dirs As String() = Directory.GetDirectories(folder)
        Dim fs As String() = Directory.GetFiles(folder)
        If dirs.Length <> 1 OrElse fs.Length <> 0 Then Return ""
        Return Path.GetFileName(dirs(0))
    End Function

    Private Function IsDangerous(rel As String) As Boolean
        Dim e As String = ExtensionOf(rel)
        If Array.IndexOf(DangerousExt, e) >= 0 Then Return True
        Dim lower As String = rel.Replace("/"c, Path.DirectorySeparatorChar).ToLowerInvariant()
        Return lower.Contains("tools" & Path.DirectorySeparatorChar) AndAlso e = ".exe"
    End Function


    ''' <summary>
    ''' BepInEx 核心/引导文件：由本程序统一管理，模组包里的不覆盖，
    ''' 否则不同模组带的旧/新版本会把玩家的 BepInEx 装坏。
    ''' </summary>
    Private Function IsBepInExCore(inner As String) As Boolean
        Dim sep As Char = Path.DirectorySeparatorChar
        Dim lower As String = inner.Replace("/"c, sep).ToLowerInvariant()
        If lower.StartsWith("bepinex" & sep & "core" & sep) Then Return True
        If lower = "bepinex" & sep & "bepinex.dll" Then Return True
        If lower = "bepinex" & sep & "bepinex.preloader.dll" Then Return True
        If lower = "bepinex" & sep & "winhttp.dll" Then Return True
        If lower = "bepinex" & sep & "doorstop_config.ini" Then Return True
        If lower = "bepinex" & sep & ".doorstop_version" Then Return True
        ' 全局配置：模组自带的会覆盖玩家的 BepInEx 设置
        If lower = "bepinex" & sep & "config" & sep & "bepinex.cfg" Then Return True
        Return False
    End Function
    Private Function IsDoorstop(rel As String) As Boolean
        Dim n As String = Path.GetFileName(rel).ToLowerInvariant()
        Return Array.IndexOf(DoorstopNames, n) >= 0
    End Function

    ' ---------------- 拷贝与备份 ----------------


    ''' <summary>确保目录存在；如果同名位置是文件（有些压缩包把目录存成空文件），先删掉。</summary>
    Private Sub EnsureDict(path As String)
        If String.IsNullOrEmpty(path) Then Return
        If IO.File.Exists(path) Then
            Try
                IO.File.Delete(path)
            Catch ex As Exception
            End Try
        End If
        If Not IO.Directory.Exists(path) Then IO.Directory.CreateDirectory(path)
    End Sub
    Private Sub CopyFileWithBackup(game As GameInfo, src As String, dest As String, result As ArchiveInstallResult)
        Dim parent As String = Path.GetDirectoryName(dest)
        EnsureDict(parent)

        If File.Exists(dest) Then
            Try
                If result.BackupDir.Length = 0 Then
                    result.BackupDir = Path.Combine(ModBase.DataDir(), "backups", DateTime.Now.ToString("yyyyMMdd-HHmmss"))
                End If
                Dim rel As String = ""
                Try
                    rel = dest.Substring(game.Dir.Length).TrimStart(Path.DirectorySeparatorChar)
                Catch ex As Exception
                    rel = Path.GetFileName(dest)
                End Try
                If rel.Length = 0 Then rel = Path.GetFileName(dest)
                Dim bak As String = SafeCombine(result.BackupDir, rel)
                Dim bakParent As String = Path.GetDirectoryName(bak)
                If Not String.IsNullOrEmpty(bakParent) Then Directory.CreateDirectory(bakParent)
                File.Copy(dest, bak, True)
            Catch ex As Exception
                ModBase.LogWarn("备份失败（继续安装）：" & dest & " -> " & ex.Message)
            End Try
        End If

        File.Copy(src, dest, True)
        result.Written += 1
        result.Files.Add(dest)
    End Sub

    Private Sub CheckGame(game As GameInfo)
        If game Is Nothing OrElse Not game.HasDir Then Throw New InvalidOperationException("请先选择游戏目录。")
        If Not game.IsValid Then Throw New InvalidOperationException("目录里没有 " & ModGame.ExeName & "，无法安装。")
    End Sub

    ' ---------------- 解压 ----------------

    Private Function NewTempDir(prefix As String) As String
        Dim d As String = Path.Combine(ModBase.DataDir(), "tmp", prefix & "-" & Guid.NewGuid().ToString("N").Substring(0, 8))
        Directory.CreateDirectory(d)
        Return d
    End Function

    Private Sub ExtractZip(zipPath As String, targetDir As String)
        Using zip As New ZipArchive(New FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read), ZipArchiveMode.Read)
            For Each e As ZipArchiveEntry In zip.Entries
                Dim rel As String = e.FullName.Replace("\"c, "/"c)
                If rel.Length = 0 Then Continue For
                Dim dest As String = SafeCombine(targetDir, rel)
                If e.FullName.EndsWith("/") Then
                    EnsureDict(dest)
                Else
                    If IsJunkEntry(rel) Then Continue For
                    EnsureDict(Path.GetDirectoryName(dest))
                    If IO.File.Exists(dest) Then IO.File.Delete(dest)
                    e.ExtractToFile(dest, True)
                End If
            Next
        End Using
    End Sub

    ''' <summary>用系统 tar.exe（bsdtar）尽力解 7z/rar。</summary>
    Private Function TryExtractWithTar(archivePath As String, targetDir As String) As Boolean
        Try
            Dim tar As String = Path.Combine(Environment.SystemDirectory, "tar.exe")
            If Not File.Exists(tar) Then Return False
            Dim psi As New ProcessStartInfo(tar)
            psi.Arguments = "-xf """ & archivePath & """ -C """ & targetDir & """"
            psi.UseShellExecute = False
            psi.CreateNoWindow = True
            Using p As Process = Process.Start(psi)
                If p Is Nothing Then Return False
                If Not p.WaitForExit(180000) Then
                    Try
                        p.Kill()
                    Catch ex As Exception
                    End Try
                    Return False
                End If
                If p.ExitCode <> 0 Then
                    ModBase.LogWarn("tar 解压失败，退出码 " & p.ExitCode)
                    Return False
                End If
            End Using
            Return Directory.GetFiles(targetDir, "*", SearchOption.AllDirectories).Length > 0
        Catch ex As Exception
            ModBase.LogWarn("调用 tar 解压失败：" & ex.Message)
            Return False
        End Try
    End Function

    ' ---------------- 路径工具 ----------------

    Private Function Relative(root As String, full As String) As String
        Return full.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar)
    End Function

    ''' <summary>打包时误带进来的系统垃圾文件。</summary>
    Private Function IsJunkEntry(rel As String) As Boolean
        Dim name As String = Path.GetFileName(rel)
        If name.Length = 0 Then Return False
        If name = ".DS_Store" OrElse name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase) OrElse
           name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) Then Return True
        Dim lower As String = rel.Replace("/"c, Path.DirectorySeparatorChar).ToLowerInvariant()
        Return lower.StartsWith("__macosx" & Path.DirectorySeparatorChar.ToString()) OrElse
               lower.Contains(Path.DirectorySeparatorChar.ToString() & "__macosx" & Path.DirectorySeparatorChar.ToString())
    End Function

    ''' <summary>所有 dll 是否共用一个顶层目录，是则返回该目录前缀（带分隔符）。</summary>
    Public Function CommonTopFolder(folder As String, files As List(Of String)) As String
        If files Is Nothing OrElse files.Count = 0 Then Return ""
        Dim first As String = Relative(folder, files(0))
        Dim sep As Integer = first.IndexOf(Path.DirectorySeparatorChar)
        If sep <= 0 Then Return ""
        Dim top As String = first.Substring(0, sep + 1)
        For Each f As String In files
            If Not Relative(folder, f).StartsWith(top, StringComparison.OrdinalIgnoreCase) Then Return ""
        Next
        Return top
    End Function

    Private Function SafeCombine(root As String, relative As String) As String
        Dim rel As String = relative.Replace("/"c, Path.DirectorySeparatorChar)
        If Path.IsPathRooted(rel) Then Throw New IOException("包含绝对路径，已拒绝：" & relative)
        Dim full As String = Path.GetFullPath(Path.Combine(root, rel))
        Dim rootFull As String = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar.ToString()
        If Not full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) Then
            Throw New IOException("包含越界路径，已拒绝：" & relative)
        End If
        Return full
    End Function

    Private Function UniqueFolder(basePath As String) As String
        If Not Directory.Exists(basePath) AndAlso Not File.Exists(basePath) Then Return basePath
        For i As Integer = 2 To 999
            Dim candidate As String = basePath & " (" & i & ")"
            If Not Directory.Exists(candidate) AndAlso Not File.Exists(candidate) Then Return candidate
        Next
        Return basePath & " (" & Guid.NewGuid().ToString("N").Substring(0, 4) & ")"
    End Function

    ''' <summary>装到磁盘上的目录名尽量 ASCII：Unity/Mono 对非 ASCII 路径不友好。</summary>
    Public Function DiskFolderName(displayName As String, idOrSlug As String) As String
        Dim cand As String = If(idOrSlug, "").Trim()
        If cand.Length > 0 AndAlso IsAsciiName(cand) Then Return SanitizeFolderName(cand)
        Dim s As String = If(displayName, "").Trim()
        If s.Length > 0 AndAlso IsAsciiName(s) Then Return SanitizeFolderName(s)
        Return SanitizeFolderName(s)
    End Function

    Private Function IsAsciiName(s As String) As Boolean
        If String.IsNullOrEmpty(s) Then Return False
        For Each c As Char In s
            If AscW(c) > 127 Then Return False
        Next
        Return True
    End Function

    Public Function SanitizeFolderName(name As String) As String
        Dim s As String = If(name, "").Trim()
        If s.Length = 0 Then s = "在线模组"
        Dim invalid As String = "\/:*?""<>|"
        Dim sb As New Text.StringBuilder()
        For Each c As Char In s
            If invalid.IndexOf(c) >= 0 OrElse AscW(c) < 32 Then
                sb.Append(" "c)
            Else
                sb.Append(c)
            End If
        Next
        Dim cleaned As String = sb.ToString().Trim()
        While cleaned.Contains("  ")
            cleaned = cleaned.Replace("  ", " ")
        End While
        If cleaned.Length > 60 Then cleaned = cleaned.Substring(0, 60).Trim()
        If cleaned.Length = 0 Then cleaned = "在线模组"
        Return cleaned
    End Function


    ''' <summary>用 SharpCompress 解 7z/rar/tar（纯托管，不依赖外部 exe）。</summary>
    Private Function TryExtractWithSharp(archivePath As String, targetDir As String) As Boolean
        Try
            Dim count As Integer = 0
            Using archive As IArchive = ArchiveFactory.Open(archivePath)
                For Each entry As IArchiveEntry In archive.Entries
                    If entry.IsDirectory Then Continue For
                    Dim rel As String = entry.Key.Replace("/"c, Path.DirectorySeparatorChar)
                    If IsJunkEntry(rel) Then Continue For
                    Dim dest As String = SafeCombine(targetDir, rel)
                    EnsureDict(Path.GetDirectoryName(dest))
                    If IO.File.Exists(dest) Then IO.File.Delete(dest)
                    entry.WriteToFile(dest, New ExtractionOptions() With {.Overwrite = True, .ExtractFullPath = False})
                    count += 1
                Next
            End Using
            ModBase.LogInfo("SharpCompress 解出 " & count & " 个文件：" & Path.GetFileName(archivePath))
            Return count > 0
        Catch ex As Exception
            ModBase.LogWarn("SharpCompress 解压失败：" & ex.Message)
            Return False
        End Try
    End Function

    ''' <summary>装完后检查是否与已有插件重名（同一 dll 出现在多处会互相覆盖）。</summary>
    Private Sub CheckDuplicateDlls(game As GameInfo, result As ArchiveInstallResult)
        Try
            Dim mine As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            For Each f As String In result.Files
                If f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) Then mine.Add(IO.Path.GetFileName(f))
            Next
            If mine.Count = 0 Then Return
            Dim written As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            For Each f As String In result.Files
                Try
                    written.Add(IO.Path.GetFullPath(f))
                Catch ex As Exception
                End Try
            Next
            Dim dup As New List(Of String)()
            If IO.Directory.Exists(game.PluginsDir) Then
                For Each f As String In IO.Directory.GetFiles(game.PluginsDir, "*.dll", SearchOption.AllDirectories)
                    Dim n As String = IO.Path.GetFileName(f)
                    If mine.Contains(n) AndAlso Not written.Contains(IO.Path.GetFullPath(f)) Then
                        If Not dup.Contains(n) Then dup.Add(n)
                    End If
                Next
            End If
            If dup.Count > 0 Then
                result.Message &= "；注意：以下 dll 在 plugins 里已存在同名文件，可能冲突：" & String.Join("、", dup.ToArray())
                ModBase.LogWarn("重复 dll：" & String.Join("、", dup.ToArray()))
            End If
        Catch ex As Exception
        End Try
    End Sub

    ''' <summary>
    ''' 把安装结果里「本次写过的文件」转成相对游戏根目录的串（分号分隔），供台账记录。
    ''' 平铺安装时这是唯一能说清「这个模组占了哪些文件」的凭据。
    ''' </summary>
    Public Function RelativeFileList(gameDir As String, files As List(Of String)) As String
        If files Is Nothing OrElse files.Count = 0 Then Return ""
        Dim sb As New Text.StringBuilder()
        Dim n As Integer = 0
        For Each p As String In files
            If n >= 500 Then Exit For
            Try
                Dim full As String = Path.GetFullPath(p)
                Dim rootFull As String = Path.GetFullPath(gameDir).TrimEnd(Path.DirectorySeparatorChar)
                If full.StartsWith(rootFull & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) Then
                    If sb.Length > 0 Then sb.Append(";"c)
                    sb.Append(full.Substring(rootFull.Length + 1))
                    n += 1
                End If
            Catch ex As Exception
            End Try
        Next
        Return sb.ToString()
    End Function

    ''' <summary>是否「根目录有 dll + 同名资源目录」（作者按平铺布局写的模组）。</summary>
    Private Function LooksLikeFlatLayout(files As List(Of String)) As Boolean
        Dim sep As Char = Path.DirectorySeparatorChar
        For Each rel As String In files
            If rel.IndexOf(sep) >= 0 Then Continue For
            If Not ModPlugins.IsPluginFile(Path.GetFileName(rel)) Then Continue For
            ' X.dll.disabled 的 stem 要剥掉 .disabled 再比，否则禁用态的平铺包认不出来
            Dim stem As String = Path.GetFileNameWithoutExtension(ModPlugins.StripDisabled(Path.GetFileName(rel)))
            For Each rel2 As String In files
                If rel2.StartsWith(stem & sep, StringComparison.OrdinalIgnoreCase) Then Return True
            Next
        Next
        Return False
    End Function

    Private Function IsAllDigits(s As String) As Boolean
        If String.IsNullOrEmpty(s) Then Return False
        For Each c As Char In s
            If c < "0"c OrElse c > "9"c Then Return False
        Next
        Return True
    End Function

    ''' <summary>安装失败时回滚：删掉本次新写入的文件，还原被覆盖的原文件。</summary>
    Private Sub RollbackInstall(game As GameInfo, result As ArchiveInstallResult)
        If result Is Nothing Then Return
        Dim removed As Integer = 0
        Dim stuck As New List(Of String)()
        For i As Integer = result.Files.Count - 1 To 0 Step -1
            Try
                If File.Exists(result.Files(i)) Then
                    File.Delete(result.Files(i))
                    removed += 1
                End If
            Catch ex As Exception
                If stuck.Count < 10 Then stuck.Add(result.Files(i))
            End Try
        Next
        result.Files.Clear()
        If stuck.Count > 0 Then
            ModBase.LogWarn("回滚时有 " + stuck.Count.ToString() + " 个文件删不掉（游戏可能正在运行）：" + String.Join("、", stuck.ToArray()))
        End If
        If result.BackupDir.Length > 0 AndAlso Directory.Exists(result.BackupDir) Then
            Try
                Dim n As Integer = 0
                For Each bak As String In Directory.GetFiles(result.BackupDir, "*", SearchOption.AllDirectories)
                    Dim rel As String = bak.Substring(result.BackupDir.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar)
                    Dim dest As String = SafeCombine(game.Dir, rel)
                    EnsureDict(Path.GetDirectoryName(dest))
                    File.Copy(bak, dest, True)
                    n += 1
                Next
                ModBase.LogWarn("安装失败，已回滚：删除新文件 " & removed & " 个，还原备份 " & n & " 个")
            Catch ex As Exception
                ModBase.LogWarn("回滚备份失败：" & ex.Message)
            End Try
        Else
            ModBase.LogWarn("安装失败，已回滚：删除新文件 " & removed & " 个（无备份需要还原）")
        End If
    End Sub

    ''' <summary>包里是否带游戏数据目录（CasualtiesUnknown_Data）。</summary>
    Private Function HasGameDataFiles(files As List(Of String)) As Boolean
        Dim sep As Char = Path.DirectorySeparatorChar
        For Each rel As String In files
            If rel.IndexOf("casualtiesunknown_data" & sep, StringComparison.OrdinalIgnoreCase) >= 0 Then Return True
        Next
        Return False
    End Function

    ''' <summary>没有 dll、全是 json 的包，基本可以断定是语言包。</summary>
    Private Function LooksLikeLangPack(files As List(Of String)) As Boolean
        If files Is Nothing OrElse files.Count = 0 Then Return False
        For Each rel As String In files
            If ModPlugins.IsPluginFile(Path.GetFileName(rel)) Then Return False
            If Not rel.EndsWith(".json", StringComparison.OrdinalIgnoreCase) Then Return False
        Next
        Return True
    End Function

    ''' <summary>带 CasualtiesUnknown_Data 的包：按游戏根目录铺开，其余进 plugins\模组。</summary>
    Private Sub InstallGameDataLayout(game As GameInfo, base As String, files As List(Of String),
                                      bepPrefix As String, displayName As String, folderId As String,
                                      result As ArchiveInstallResult)
        result.Kind = ArchiveInstallKind.GameRootLayout
        Dim sep As Char = Path.DirectorySeparatorChar
        Dim modFolder As String = DiskFolderName(displayName, folderId)
        Dim extras As New List(Of String)()
        For Each rel As String In files
            Dim idx As Integer = rel.IndexOf("casualtiesunknown_data" & sep, StringComparison.OrdinalIgnoreCase)
            If idx < 0 Then
                extras.Add(rel)
                Continue For
            End If
            Dim inner As String = rel.Substring(idx)
            If IsDangerous(inner) Then
                result.Skipped.Add("可执行/脚本，跳过：" & rel)
                Continue For
            End If
            CopyFileWithBackup(game, Path.Combine(base, rel), SafeCombine(game.Dir, inner), result)
        Next
        If extras.Count > 0 Then
            Dim extraRoot As String = Path.Combine(game.PluginsDir, modFolder)
            For Each rel As String In extras
                If IsDangerous(rel) Then
                    result.Skipped.Add("可执行/脚本，跳过：" & rel)
                    Continue For
                End If
                CopyFileWithBackup(game, Path.Combine(base, rel), SafeCombine(extraRoot, rel), result)
            Next
        End If
        result.TargetDir = game.Dir
        result.Message = "按游戏数据目录安装（" & result.Written & " 个文件）"
        ModBase.LogInfo("安装模组包：" & result.Message)
    End Sub

    ''' <summary>纯语言包：json 全部放进 CasualtiesUnknown_Data\Lang。</summary>
    Private Sub InstallLangFiles(game As GameInfo, base As String, files As List(Of String),
                                 result As ArchiveInstallResult)
        result.Kind = ArchiveInstallKind.ResourceOnly
        Dim langDir As String = game.LangDir
        Directory.CreateDirectory(langDir)
        For Each rel As String In files
            Dim name As String = Path.GetFileName(rel)
            If name.Length = 0 Then
                result.Skipped.Add("目录项，跳过：" & rel)
                Continue For
            End If
            CopyFileWithBackup(game, Path.Combine(base, rel), SafeCombine(langDir, name), result)
        Next
        result.TargetDir = langDir
        result.Message = "作为语言包装进 CasualtiesUnknown_Data\Lang（" & result.Written & " 个文件）"
        ModBase.LogInfo("安装模组包：" & result.Message)
    End Sub
End Module
