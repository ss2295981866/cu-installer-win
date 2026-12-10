Imports System.IO
Imports System.IO.Compression
Imports System.Text
Imports System.Text.RegularExpressions

Public Enum BepInExState
    NotInstalled = 0
    Latest = 1
    Outdated = 2
    UnknownVersion = 3
End Enum

''' <summary>
''' BepInEx 5.4.23.6 的安装、版本识别与更新判断。
''' </summary>
Public Module ModBepInEx

    Public Const BundledVersion As String = "5.4.23.6"
    Public Const MarkerName As String = ".cu_version"

    Public Function IsInstalled(game As GameInfo) As Boolean
        If game Is Nothing OrElse Not game.HasDir Then Return False
        Return File.Exists(Path.Combine(game.CoreDir, "BepInEx.dll"))
    End Function

    ''' <summary>已安装版本：先看 .cu_version，再看 LogOutput.log 首行的 BepInEx x.y.z。</summary>
    Public Function InstalledVersion(game As GameInfo) As String
        If game Is Nothing OrElse Not game.HasDir Then Return ""
        Try
            Dim marker As String = Path.Combine(game.BepInExDir, MarkerName)
            If File.Exists(marker) Then
                Dim txt As String = File.ReadAllText(marker, Encoding.UTF8).Trim()
                Dim m As Match = Regex.Match(txt, "\d+(?:\.\d+){1,3}")
                If m.Success Then Return m.Value
            End If
        Catch ex As Exception
            ModBase.LogWarn("读取 BepInEx 版本标记失败：" & ex.Message)
        End Try
        Try
            Dim log As String = game.LogPath
            If File.Exists(log) Then
                Using reader As New StreamReader(log, Encoding.UTF8, True)
                    For i As Integer = 0 To 2
                        Dim line As String = reader.ReadLine()
                        If line Is Nothing Then Exit For
                        Dim m As Match = Regex.Match(line, "BepInEx\s+v?(\d+(?:\.\d+){1,3})", RegexOptions.IgnoreCase)
                        If m.Success Then Return m.Groups(1).Value
                    Next
                End Using
            End If
        Catch ex As Exception
            ModBase.LogWarn("从日志读取 BepInEx 版本失败：" & ex.Message)
        End Try
        Return ""
    End Function

    ''' <summary>
    ''' 版本比较，按最多 4 段数值比较；a &gt; b 返回 1，a &lt; b 返回 -1，相等返回 0。
    ''' （Android 版曾因只比 3 段导致 5.4.23.5 / 5.4.23.6 判等，这里必须比到 4 段）
    ''' </summary>
    Public Function CompareVersion(a As String, b As String) As Integer
        Dim pa As String() = SplitVersion(a)
        Dim pb As String() = SplitVersion(b)
        For i As Integer = 0 To 3
            Dim va As Integer = PartAt(pa, i)
            Dim vb As Integer = PartAt(pb, i)
            If va > vb Then Return 1
            If va < vb Then Return -1
        Next
        Return 0
    End Function

    Private Function SplitVersion(v As String) As String()
        If String.IsNullOrWhiteSpace(v) Then Return New String() {}
        Dim s As String = v.Trim().TrimStart("v"c, "V"c)
        Dim parts As String() = s.Split("."c)
        Return parts
    End Function

    Private Function PartAt(parts As String(), index As Integer) As Integer
        If parts Is Nothing OrElse index >= parts.Length Then Return 0
        Dim raw As String = parts(index)
        Dim digits As New StringBuilder()
        For Each c As Char In raw
            If Char.IsDigit(c) Then
                digits.Append(c)
            Else
                Exit For
            End If
        Next
        Dim n As Integer
        If Integer.TryParse(digits.ToString(), n) Then Return n
        Return 0
    End Function

    Public Function GetState(game As GameInfo) As BepInExState
        If Not IsInstalled(game) Then Return BepInExState.NotInstalled
        Dim v As String = InstalledVersion(game)
        If String.IsNullOrEmpty(v) Then Return BepInExState.UnknownVersion
        If CompareVersion(v, BundledVersion) < 0 Then Return BepInExState.Outdated
        Return BepInExState.Latest
    End Function

    ''' <summary>
    ''' 外部 bepinex.zip：程序目录或 Resources 子目录。
    ''' （不再内嵌到 exe 里释放——那是最容易被启发式判成 dropper 的行为，也满足 LGPL 可替换。）
    ''' </summary>
    Public Function ExternalZipPath() As String
        Dim candidates As String() = {
            Path.Combine(ModBase.AppDir(), "bepinex.zip"),
            Path.Combine(Path.Combine(ModBase.AppDir(), "Resources"), "bepinex.zip")
        }
        For Each p As String In candidates
            If File.Exists(p) Then Return p
        Next
        Return ""
    End Function

    ''' <summary>有没有可用的安装包（外部优先，其次才是嵌入资源）。</summary>
    Public Function HasPackage() As Boolean
        If ExternalZipPath().Length > 0 Then Return True
        Return EmbeddedPackageName() IsNot Nothing
    End Function

    Private Function EmbeddedPackageName() As String
        Try
            Dim asm As System.Reflection.Assembly = System.Reflection.Assembly.GetExecutingAssembly()
            For Each name As String In asm.GetManifestResourceNames()
                If name.EndsWith(".bepinex.zip", StringComparison.OrdinalIgnoreCase) Then Return name
            Next
        Catch ex As Exception
        End Try
        Return Nothing
    End Function

    ''' <summary>打开内置（或外部）BepInEx 安装包。调用方负责释放。</summary>
    Public Function OpenPackage() As Stream
        Dim ext As String = ExternalZipPath()
        If ext.Length > 0 Then
            ModBase.LogInfo("使用外部 BepInEx 包：" & ext)
            Return New FileStream(ext, FileMode.Open, FileAccess.Read, FileShare.Read)
        End If
        Dim embedded As String = EmbeddedPackageName()
        If embedded IsNot Nothing Then
            Return System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(embedded)
        End If
        Throw New FileNotFoundException("程序目录里没有 bepinex.zip。" & vbCrLf &
                                       "把它放到 CUInstaller.exe 旁边（或 Resources 子目录）再试一次。")
    End Function

    ''' <summary>
    ''' 解压内置的 BepInEx 到游戏根目录，并写入版本标记。
    ''' 进度回调 (已完成条目, 总条目, 当前文件) 。
    ''' </summary>
    Public Function Install(game As GameInfo, progress As Action(Of Integer, Integer, String)) As Integer
        If game Is Nothing OrElse Not game.HasDir Then Throw New InvalidOperationException("请先选择游戏目录。")
        If Not game.IsValid Then Throw New InvalidOperationException("目录里没有 " & ModGame.ExeName & "，无法安装。")

        Dim count As Integer = 0
        Dim total As Integer = 0
        ' 注意：整个解压过程里流和 ZipArchive 都只在外面释放一次，
        ' 绝不能在循环里提前关闭（Android 版正是这么踩到「Stream closed」的）。
        Using stream As Stream = OpenPackage()
            If stream Is Nothing Then Throw New FileNotFoundException("内置安装包读取失败。")
            Using zip As New ZipArchive(stream, ZipArchiveMode.Read, True)
                total = zip.Entries.Count
                For Each entry As ZipArchiveEntry In zip.Entries
                    Dim rel As String = entry.FullName.Replace("/"c, Path.DirectorySeparatorChar)
                    Dim target As String = Path.Combine(game.Dir, rel)
                    If entry.FullName.EndsWith("/") Then
                        Directory.CreateDirectory(target)
                    Else
                        Dim parent As String = Path.GetDirectoryName(target)
                        If Not String.IsNullOrEmpty(parent) Then Directory.CreateDirectory(parent)
                        entry.ExtractToFile(target, True)
                    End If
                    count += 1
                    If progress IsNot Nothing Then progress(count, total, rel)
                Next
            End Using
        End Using

        WriteMarker(game)
        ' 顺带装上「注入记录」插件（用户能自查模组有没有生效）
        Try
            If InstallReporter(game) Then count += 1
        Catch ex2 As Exception
        End Try
        ModBase.LogInfo("BepInEx 安装完成，共写入 " & count & " 个条目到 " & game.Dir)
        Return count
    End Function

    Private Sub WriteMarker(game As GameInfo)
        Try
            Directory.CreateDirectory(game.BepInExDir)
            File.WriteAllText(Path.Combine(game.BepInExDir, MarkerName), BundledVersion & vbLf, New UTF8Encoding(False))
        Catch ex As Exception
            ModBase.LogWarn("写入版本标记失败：" & ex.Message)
        End Try
    End Sub

    ''' <summary>安装后自检：core/BepInEx.dll 是否存在。</summary>
    Public Function VerifyInstall(game As GameInfo) As Boolean
        Return File.Exists(Path.Combine(game.CoreDir, "BepInEx.dll"))
    End Function

    Public Function StateText(state As BepInExState, installedVersion As String) As String
        Select Case state
            Case BepInExState.NotInstalled
                Return "未安装"
            Case BepInExState.Latest
                Return "已安装 " & installedVersion & "（最新）"
            Case BepInExState.Outdated
                Return "已安装 " & installedVersion & "，可更新到 " & BundledVersion
            Case Else
                Return "已安装，版本未知"
        End Select
    End Function


    ''' <summary>当前已装的 BepInEx 是否满足模组要求的最低版本（空要求视为满足）。</summary>
    Public Function MeetsMin(game As GameInfo, minVersion As String) As Boolean
        If String.IsNullOrWhiteSpace(minVersion) Then Return True
        If game Is Nothing OrElse Not game.IsValid Then Return False
        If Not IsInstalled(game) Then Return False
        Return CompareVersion(InstalledVersion(game), minVersion) >= 0
    End Function

    ''' <summary>官方 BepInEx 压缩包下载地址（x64）。</summary>
    Public Const DownloadUrl As String = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip"

    ''' <summary>本地没有 bepinex.zip 时，从 GitHub 下载到 Resources 目录。</summary>
    Public Function DownloadPackage(progress As Action(Of Long, Long, String)) As String
        Dim dir As String = Path.Combine(ModBase.AppDir(), "Resources")
        If Not IO.Directory.Exists(dir) Then IO.Directory.CreateDirectory(dir)
        Dim target As String = Path.Combine(dir, "bepinex.zip")
        Dim tmp As String = target & ".part"
        Using wc As New Net.WebClient()
            wc.Headers("User-Agent") = "CUInstaller/1.5"
            If progress IsNot Nothing Then
                AddHandler wc.DownloadProgressChanged,
                    Sub(s As Object, e As Net.DownloadProgressChangedEventArgs)
                        Try
                            progress(e.BytesReceived, e.TotalBytesToReceive, "BepInEx")
                        Catch ex As Exception
                        End Try
                    End Sub
            End If
            wc.DownloadFile(New Uri(DownloadUrl), tmp)
        End Using
        If IO.File.Exists(target) Then IO.File.Delete(target)
        IO.File.Move(tmp, target)
        ModBase.LogInfo("已从 GitHub 下载 BepInEx：" & target)
        Return target
    End Function

    ''' <summary>注入记录插件的 dll 位置（优先 Resources，其次程序目录）。</summary>
    Public Function ReporterSourcePath() As String
        For Each p As String In New String() {
            Path.Combine(Path.Combine(ModBase.AppDir(), "Resources"), "CUInjectReporter.dll"),
            Path.Combine(ModBase.AppDir(), "CUInjectReporter.dll")
        }
            If File.Exists(p) Then Return p
        Next
        Return ""
    End Function

    ''' <summary>把注入记录插件装进 plugins\cu-injectreporter\，返回是否成功。</summary>
    Public Function InstallReporter(game As GameInfo) As Boolean
        Try
            If game Is Nothing OrElse Not game.HasDir Then Return False
            Dim src As String = ReporterSourcePath()
            If src.Length = 0 Then
                ModBase.LogWarn("没找到 CUInjectReporter.dll，跳过注入记录插件")
                Return False
            End If
            Dim dir As String = Path.Combine(game.PluginsDir, "cu-injectreporter")
            Directory.CreateDirectory(dir)
            File.Copy(src, Path.Combine(dir, "CUInjectReporter.dll"), True)
            ModBase.LogInfo("已安装注入记录插件：" & dir)
            Return True
        Catch ex As Exception
            ModBase.LogWarn("安装注入记录插件失败：" & ex.Message)
            Return False
        End Try
    End Function
End Module
