Imports System.IO
Imports System.IO.Compression

Public Enum ArchiveInstallKind
    Unknown = 0
    ''' <summary>压缩包里只有 dll：装到 BepInEx\plugins\<模组名>\ 下（可整体禁用/删除）。</summary>
    PluginFiles = 1
    ''' <summary>压缩包里自带 BepInEx 目录结构：按游戏根目录铺开。</summary>
    GameRootLayout = 2
End Enum

Public Class ArchiveInstallResult
    Public Property Kind As ArchiveInstallKind = ArchiveInstallKind.Unknown
    Public Property Written As Integer = 0
    Public Property TargetDir As String = ""
    Public Property Skipped As New List(Of String)()
    Public Property Message As String = ""
End Class

''' <summary>
''' 把下载到的模组包装进游戏目录。
''' zip 直接解；7z/rar 借助系统自带 tar.exe（Win10 1803+ 的 bsdtar）尽力解，
''' 解不出来就老实告诉用户「已下载到某处，请手动解压后导入」。
''' </summary>
Public Module ModArchive

    Public ReadOnly SupportedDirectExt As String() = {".zip"}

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

    ''' <summary>安装一个下载好的压缩包。</summary>
    Public Function InstallArchive(game As GameInfo, archivePath As String, displayName As String,
                                   Optional folderId As String = "") As ArchiveInstallResult
        If game Is Nothing OrElse Not game.HasDir Then Throw New InvalidOperationException("请先选择游戏目录。")
        If Not game.IsValid Then Throw New InvalidOperationException("目录里没有 " & ModGame.ExeName & "，无法安装。")
        If String.IsNullOrEmpty(archivePath) OrElse Not File.Exists(archivePath) Then Throw New FileNotFoundException("文件不存在：" & archivePath)

        Dim ext As String = ExtensionOf(archivePath)
        If ext = ".zip" Then
            Dim tmp As String = NewTempDir("cu-mod")
            Try
                ExtractZip(archivePath, tmp)
                Return InstallFolder(game, tmp, displayName, folderId)
            Finally
                ModBase.DeleteTree(tmp)
            End Try
        End If

        If ext = ".7z" OrElse ext = ".rar" Then
            Dim tmp As String = NewTempDir("cu-mod")
            Try
                If TryExtractWithTar(archivePath, tmp) Then
                    Dim r As ArchiveInstallResult = InstallFolder(game, tmp, displayName, folderId)
                    r.Message &= "（" & ext.TrimStart("."c) & " 由系统 tar 解出）"
                    Return r
                End If
                Throw New NotSupportedException("这个是 " & ext & " 压缩包，系统 tar 也解不开。" & vbCrLf &
                                                "文件已下载到：" & archivePath & vbCrLf &
                                                "请用 7-Zip/WinRAR 解压，然后把 dll 拖进 BepInEx\plugins。")
            Finally
                ModBase.DeleteTree(tmp)
            End Try
        End If

        Throw New NotSupportedException("不支持的压缩格式：" & ext & "（支持 zip，7z/rar 会尝试用系统 tar 解）")
    End Function

    ''' <summary>Release 里直接给 dll 的情况：装进 plugins\<名字>\。</summary>
    Public Function InstallSingleFile(game As GameInfo, filePath As String, displayName As String,
                                      Optional fileNameOverride As String = "",
                                      Optional folderId As String = "") As ArchiveInstallResult
        If game Is Nothing OrElse Not game.HasDir Then Throw New InvalidOperationException("请先选择游戏目录。")
        If Not game.IsValid Then Throw New InvalidOperationException("目录里没有 " & ModGame.ExeName & "，无法安装。")
        If String.IsNullOrEmpty(filePath) OrElse Not File.Exists(filePath) Then Throw New FileNotFoundException("文件不存在：" & filePath)
        Dim ext As String = ExtensionOf(filePath)
        If ext <> ".dll" Then Throw New NotSupportedException("只支持单个 .dll 或 zip/7z/rar 压缩包，这个是 " & ext)

        Dim target As String = UniqueFolder(Path.Combine(game.PluginsDir, DiskFolderName(displayName, folderId)))
        Directory.CreateDirectory(target)
        Dim wanted As String = If(String.IsNullOrWhiteSpace(fileNameOverride), Path.GetFileName(filePath), fileNameOverride.Trim())
        wanted = SanitizeFolderName(Path.GetFileName(wanted))
        If Not wanted.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) AndAlso
           Not wanted.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) Then
            wanted &= ".dll"
        End If
        Dim dest As String = Path.Combine(target, wanted)
        File.Copy(filePath, dest, True)
        Dim result As New ArchiveInstallResult()
        result.Kind = ArchiveInstallKind.PluginFiles
        result.Written = 1
        result.TargetDir = target
        result.Message = "单个 dll 装进 plugins 子文件夹"
        ModBase.LogInfo("安装单个 dll：" & dest)
        Return result
    End Function

    ''' <summary>把压缩包解到临时目录（调用方负责删）。给「只替换 dll」的更新流程用。</summary>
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
            If TryExtractWithTar(archivePath, tmp) Then Return tmp
            ModBase.DeleteTree(tmp)
            Throw New NotSupportedException("这个 " & ext & " 解不开，请手动更新。")
        End If
        ModBase.DeleteTree(tmp)
        Throw New NotSupportedException("不支持的压缩格式：" & ext)
    End Function

    ''' <summary>把一个已经解开的目录装进游戏。</summary>
    Public Function InstallFolder(game As GameInfo, folder As String, displayName As String,
                                  Optional folderId As String = "") As ArchiveInstallResult
        If Not Directory.Exists(folder) Then Throw New DirectoryNotFoundException("解压目录不存在：" & folder)
        Dim result As New ArchiveInstallResult()

        ' 1) 自带 BepInEx 结构 → 按游戏根目录铺开
        '    注意：BepInEx 不一定在包根目录，很多作者会包一层 mod 或 <模组名>。
        '    这里在任意层级找 BepInEx 段，把它前面的目录当作「外壳前缀」切掉。
        Dim sep As String = Path.DirectorySeparatorChar.ToString()
        Dim hasBepInEx As Boolean = False
        Dim shellPrefix As String = ""

        ' 包里有多个 BepInEx 段时，优先选「后面紧跟 plugins/patchers/core/config」的那个，
        ' 因为另一处可能只是作者放的说明/备份目录。没有可靠的再退回第一处。
        Dim counts As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        Dim firstPrefix As String = Nothing
        For Each f As String In Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            Dim rel As String = Relative(folder, f)
            Dim idx As Integer = rel.IndexOf("bepinex" & sep, StringComparison.OrdinalIgnoreCase)
            If idx < 0 Then Continue For
            If firstPrefix Is Nothing Then firstPrefix = rel.Substring(0, idx)
            Dim inner As String = rel.Substring(idx + "bepinex".Length + sep.Length)
            Dim looksReal As Boolean = inner.StartsWith("plugins" & sep, StringComparison.OrdinalIgnoreCase) OrElse
                                       inner.StartsWith("patchers" & sep, StringComparison.OrdinalIgnoreCase) OrElse
                                       inner.StartsWith("core" & sep, StringComparison.OrdinalIgnoreCase) OrElse
                                       inner.StartsWith("config" & sep, StringComparison.OrdinalIgnoreCase)
            If looksReal Then
                Dim pfx As String = rel.Substring(0, idx)
                If counts.ContainsKey(pfx) Then counts(pfx) = counts(pfx) + 1 Else counts(pfx) = 1
            End If
        Next

        If counts.Count > 0 Then
            Dim best As String = Nothing
            Dim bestCount As Integer = -1
            For Each kv As KeyValuePair(Of String, Integer) In counts
                If kv.Value > bestCount Then
                    best = kv.Key
                    bestCount = kv.Value
                End If
            Next
            shellPrefix = best
            hasBepInEx = True
            If counts.Count > 1 Then
                ModBase.LogInfo("包里有多处 BepInEx 目录，选用「" & If(best.Length = 0, "<根目录>", best) & "」那一处（" & bestCount & " 个文件）")
            End If
        ElseIf firstPrefix IsNot Nothing Then
            shellPrefix = firstPrefix
            hasBepInEx = True
        End If

        If hasBepInEx Then
            result.Kind = ArchiveInstallKind.GameRootLayout
            For Each f As String In Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                Dim rel As String = Relative(folder, f)
                Dim inner As String = rel
                If shellPrefix.Length > 0 AndAlso rel.StartsWith(shellPrefix, StringComparison.OrdinalIgnoreCase) Then
                    inner = rel.Substring(shellPrefix.Length)
                End If
                Dim take As Boolean = inner.StartsWith("bepinex" & sep, StringComparison.OrdinalIgnoreCase) OrElse
                                      inner.StartsWith("casualtiesunknown_data" & sep & "lang" & sep, StringComparison.OrdinalIgnoreCase)
                If Not take Then
                    result.Skipped.Add(rel)
                    Continue For
                End If
                Dim target As String = SafeCombine(game.Dir, inner)
                Dim parent As String = Path.GetDirectoryName(target)
                If Not String.IsNullOrEmpty(parent) Then Directory.CreateDirectory(parent)
                File.Copy(f, target, True)
                result.Written += 1
            Next
            result.TargetDir = game.Dir
            result.Message = "按游戏根目录结构安装（自带 BepInEx" &
                             If(shellPrefix.Length > 0, "，已去掉外壳目录 " & shellPrefix.TrimEnd(sep.ToCharArray()), "") & "）"
            ModBase.LogInfo("安装模组包：" & result.Message & "，" & result.Written & " 个文件")
            Return result
        End If

        ' 2) 没有 BepInEx 结构 → 整包收进 plugins\<模组名>\
        '    注意：不能在只拿 dll。很多模组把资源放在 dll 旁边的同名文件夹里
        '    （如 NewFirearms.dll 需要同级的 NewFirearms/ 资源目录），
        '    只拷 dll 会让模组启动时报 “NewFirearms/ is missing”。
        Dim payload As New List(Of String)()
        Dim dllCount As Integer = 0
        For Each f As String In Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            Dim rel As String = Relative(folder, f)
            If IsJunkEntry(rel) Then
                result.Skipped.Add(rel)
                Continue For
            End If
            payload.Add(f)
            If ModPlugins.IsPluginFile(Path.GetFileName(f)) Then dllCount += 1
        Next
        If dllCount = 0 Then
            Throw New IOException("这个包里没找到 .dll，可能不是模组包。")
        End If
        result.Kind = ArchiveInstallKind.PluginFiles

        ' dll 直接躺在包根目录（没有外壳目录）时，按作者意图整包铺进 plugins：
        ' 这类模组常按 “plugins\<名字>\” 找资源（如 New Firearms 的 NewFirearms/），
        ' 塞进 plugins\<id>\ 反而会报 “unpacked too deep”。
        Dim atRoot As Boolean = True
        Dim hasSubFolder As Boolean = False
        For Each f As String In payload
            Dim d As String = Relative(folder, f)
            If d.IndexOf(Path.DirectorySeparatorChar) >= 0 Then hasSubFolder = True
            If ModPlugins.IsPluginFile(Path.GetFileName(f)) AndAlso d.IndexOf(Path.DirectorySeparatorChar) >= 0 Then atRoot = False
        Next
        ' 只有「dll 都在根 + 根下还有子目录（资源文件夹）」才铺平；
        ' 单个 dll 仍然收进 plugins<id> 方便整体禁用。
        atRoot = atRoot AndAlso hasSubFolder
        If atRoot Then
            result.Kind = ArchiveInstallKind.PluginFiles
            For Each f As String In payload
                Dim rel As String = Relative(folder, f)
                Dim target As String = SafeCombine(game.PluginsDir, rel)
                Dim parent As String = Path.GetDirectoryName(target)
                If Not String.IsNullOrEmpty(parent) Then Directory.CreateDirectory(parent)
                File.Copy(f, target, True)
                result.Written += 1
            Next
            result.TargetDir = game.PluginsDir
            result.Message = "直接铺到 plugins（模组按此布局找资源）"
            ModBase.LogInfo("安装模组包：" & result.Message & "，" & result.Written & " 个文件（其中 " & dllCount & " 个 dll）")
            Return result
        End If

        Dim stripPrefix As String = CommonTopFolder(folder, payload)
        Dim target2 As String = UniqueFolder(Path.Combine(game.PluginsDir, DiskFolderName(displayName, folderId)))
        Directory.CreateDirectory(target2)

        For Each f As String In payload
            Dim rel As String = Relative(folder, f)
            If stripPrefix.Length > 0 AndAlso rel.StartsWith(stripPrefix, StringComparison.OrdinalIgnoreCase) Then
                rel = rel.Substring(stripPrefix.Length)
            End If
            rel = rel.TrimStart(Path.DirectorySeparatorChar)
            If rel.Length = 0 Then Continue For
            Dim target As String = SafeCombine(target2, rel)
            Dim parent As String = Path.GetDirectoryName(target)
            If Not String.IsNullOrEmpty(parent) Then Directory.CreateDirectory(parent)
            File.Copy(f, target, True)
            result.Written += 1
        Next
        result.TargetDir = target2
        result.Message = "装进 plugins 子文件夹（含模组数据文件）"
        ModBase.LogInfo("安装模组包：" & result.Message & "，" & result.Written & " 个文件（其中 " & dllCount & " 个 dll）")
        Return result
    End Function

    ' ---------------- 内部工具 ----------------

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
                    Directory.CreateDirectory(dest)
                Else
                    Dim parent As String = Path.GetDirectoryName(dest)
                    If Not String.IsNullOrEmpty(parent) Then Directory.CreateDirectory(parent)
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
                If Not p.WaitForExit(90000) Then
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

    Private Function Relative(root As String, full As String) As String
        Return full.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar)
    End Function

    ''' <summary>打包时误带进来的系统垃圾文件，安装时跳过。</summary>
    Private Function IsJunkEntry(rel As String) As Boolean
        Dim name As String = Path.GetFileName(rel)
        If name.Length = 0 Then Return False
        If name = ".DS_Store" OrElse name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase) OrElse
           name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) Then Return True
        Dim lower As String = rel.Replace("/"c, Path.DirectorySeparatorChar).ToLowerInvariant()
        Return lower.StartsWith("__macosx" & Path.DirectorySeparatorChar.ToString()) OrElse lower.Contains(Path.DirectorySeparatorChar.ToString() & "__macosx" & Path.DirectorySeparatorChar.ToString())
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

    ''' <summary>
    ''' 装到磁盘上的目录名要尽量 ASCII：Unity/Mono 对非 ASCII 路径不友好，
    ''' 有些模组按自身目录找资源，中文目录名会直接报错。
    ''' 优先用索引 id（纯英文 slug）；没有 id 才退回原显示名。
    ''' </summary>
    Public Function DiskFolderName(displayName As String, idOrSlug As String) As String
        Dim cand As String = If(idOrSlug, "").Trim()
        If cand.Length > 0 AndAlso IsAsciiName(cand) Then Return SanitizeFolderName(cand)

        Dim s As String = If(displayName, "").Trim()
        If IsAsciiName(s) AndAlso s.Length > 0 Then Return SanitizeFolderName(s)

        ' 没有 id、名字又是中文（本地拖进来的包）：保持原名，别硬凑成 mod/mod2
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

End Module