Imports System.IO
Imports System.Net.Http

''' <summary>GitHub 上的一个发行版信息。</summary>
Public Class ReleaseInfo
    Public Property Tag As String = ""
    Public Property Name As String = ""
    Public Property Body As String = ""
    Public Property PublishedAt As String = ""
    Public Property AssetName As String = ""
    Public Property AssetUrl As String = ""
    Public Property AssetSize As Long = 0
    Public Property PageUrl As String = ""
End Class

''' <summary>
''' 程序自身的更新：从 GitHub Releases 取最新版，比对版本号，
''' 下载 zip → 解压到数据目录 → 用一个脚本在程序退出后覆盖并重启。
''' </summary>
Public Module ModSelfUpdate

    ''' <summary>仓库（更新源）。</summary>
    Public Const RepoOwner As String = "ss2295981866"
    Public Const RepoName As String = "cu-installer-win"

    Public Function ApiLatestUrl() As String
        Return "https://api.github.com/repos/" & RepoOwner & "/" & RepoName & "/releases/latest"
    End Function

    Public Function ReleasePageUrl() As String
        Return "https://github.com/" & RepoOwner & "/" & RepoName & "/releases/latest"
    End Function

    ''' <summary>解析 GitHub 的 release JSON（纯逻辑，方便自检）。</summary>
    Public Function ParseRelease(json As String) As ReleaseInfo
        Dim info As New ReleaseInfo()
        If String.IsNullOrWhiteSpace(json) Then Return info
        Dim parsed As Object = Nothing
        Try
            parsed = ModJson.Parse(json)
        Catch ex As Exception
            ModBase.LogWarn("GitHub 返回的内容解析失败：" & ex.Message)
            Return info
        End Try
        Dim root As Dictionary(Of String, Object) = TryCast(parsed, Dictionary(Of String, Object))
        If root Is Nothing Then Return info

        info.Tag = ModNexus.GetText(root, "tag_name")
        info.Name = ModNexus.GetText(root, "name")
        info.Body = ModNexus.GetText(root, "body")
        info.PublishedAt = ModNexus.GetText(root, "published_at")
        info.PageUrl = ModNexus.GetText(root, "html_url")

        Dim assetsObj As Object = Nothing
        If root.TryGetValue("assets", assetsObj) Then
            Dim arr As List(Of Object) = TryCast(assetsObj, List(Of Object))
            If arr IsNot Nothing Then
                Dim best As Dictionary(Of String, Object) = Nothing
                Dim bestScore As Integer = -1
                For Each item As Object In arr
                    Dim a As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
                    If a Is Nothing Then Continue For
                    Dim fileName As String = ModNexus.GetText(a, "name")
                    Dim url As String = ModNexus.GetText(a, "browser_download_url")
                    If url.Length = 0 Then Continue For
                    Dim score As Integer = 0
                    If fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) Then score += 10
                    If fileName.IndexOf("win64", StringComparison.OrdinalIgnoreCase) >= 0 Then score += 5
                    If fileName.IndexOf("CUInstaller", StringComparison.OrdinalIgnoreCase) >= 0 Then score += 3
                    If score > bestScore Then
                        bestScore = score
                        best = a
                    End If
                Next
                If best IsNot Nothing AndAlso bestScore > 0 Then
                    info.AssetName = ModNexus.GetText(best, "name")
                    info.AssetUrl = ModNexus.GetText(best, "browser_download_url")
                    info.AssetSize = CLng(ModNexus.GetNumber(best, "size"))
                End If
            End If
        End If
        Return info
    End Function

    ''' <summary>最新版是否比当前版本新。</summary>
    Public Function IsNewer(latestTag As String, currentVersion As String) As Boolean
        If String.IsNullOrWhiteSpace(latestTag) Then Return False
        Return ModVersions.Compare(latestTag, currentVersion) > 0
    End Function

    ''' <summary>拉取最新发行版信息（失败抛异常，交给界面提示）。</summary>
    Public Function FetchLatest() As ReleaseInfo
        Using client As New HttpClient()
            client.Timeout = TimeSpan.FromSeconds(15)
            client.DefaultRequestHeaders.UserAgent.ParseAdd(ModBase.UserAgentTag())
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json")
            Dim json As String = client.GetStringAsync(ApiLatestUrl()).Result
            Dim info As ReleaseInfo = ParseRelease(json)
            If info.Tag.Length = 0 Then Throw New IOException("GitHub 返回的内容里没有版本信息")
            Return info
        End Using
    End Function

    ''' <summary>下载发行包（直连失败自动换镜像）。</summary>
    Public Function DownloadPackage(info As ReleaseInfo, targetPath As String,
                                    progress As Action(Of Long, Long)) As String
        If info Is Nothing OrElse info.AssetUrl.Length = 0 Then Throw New IOException("这个发行版没有可下载的 zip")
        Dim urls As New List(Of String)()
        urls.Add(info.AssetUrl)
        urls.Add("https://gh-proxy.com/" & info.AssetUrl)
        urls.Add("https://ghfast.top/" & info.AssetUrl)
        Dim lastError As Exception = Nothing
        For Each u As String In urls
            Try
                ModOnline.Download(u, targetPath, progress)
                If File.Exists(targetPath) AndAlso New FileInfo(targetPath).Length > 100000 Then Return u
            Catch ex As Exception
                lastError = ex
                ModBase.LogWarn("更新包下载失败（" & u & "）：" & ex.Message)
            End Try
        Next
        Throw New IOException("更新包下载失败：" & If(lastError Is Nothing, "未知原因", lastError.Message))
    End Function

    ''' <summary>把更新包解压到 数据目录\update\<tag>\。</summary>
    Public Function ExtractPackage(zipPath As String, tag As String) As String
        Dim safeTag As String = ModArchive.SanitizeFolderName(If(tag, "latest"))
        Dim dir As String = Path.Combine(ModBase.DataDir(), "update", safeTag)
        Dim tmp As String = ModArchive.ExtractToTemp(zipPath)
        Try
            If Directory.Exists(dir) Then Directory.Delete(dir, True)
            Directory.CreateDirectory(dir)
            For Each f As String In Directory.GetFiles(tmp, "*", SearchOption.AllDirectories)
                Dim rel As String = f.Substring(tmp.Length).TrimStart(Path.DirectorySeparatorChar)
                Dim dest As String = SafeJoin(dir, rel)
                Dim parent As String = Path.GetDirectoryName(dest)
                If Not String.IsNullOrEmpty(parent) Then Directory.CreateDirectory(parent)
                File.Copy(f, dest, True)
            Next
        Finally
            ModBase.DeleteTree(tmp)
        End Try
        Return dir
    End Function

    Private Function SafeJoin(baseDir As String, rel As String) As String
        Dim full As String = Path.GetFullPath(Path.Combine(baseDir, rel))
        Dim root As String = Path.GetFullPath(baseDir).TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar
        If Not full.StartsWith(root, StringComparison.OrdinalIgnoreCase) Then
            Throw New IOException("更新包里有非法路径：" & rel)
        End If
        Return full
    End Function

    ''' <summary>
    ''' 生成「等旧进程退出 → 覆盖文件 → 重启」的更新脚本。
    ''' 用 PowerShell 脚本而不是 .cmd：路径里有中文时，cmd 会按 ANSI 代码页解析导致失败；
    ''' PowerShell 文件带 UTF-8 BOM 就能正确处理中文路径。
    ''' </summary>
    Public Function WriteUpdaterScript(stagingDir As String, appDir As String, exeName As String,
                                       Optional waitPid As Integer = 0) As String
        Dim script As String = Path.Combine(ModBase.DataDir(), "update", "apply-update.ps1")
        Directory.CreateDirectory(Path.GetDirectoryName(script))
        Dim targetExe As String = Path.Combine(appDir, exeName)
        Dim sb As New Text.StringBuilder()
        sb.AppendLine("$ErrorActionPreference = 'Continue'")
        sb.AppendLine("$staging = " & PsQuote(stagingDir))
        sb.AppendLine("$appDir  = " & PsQuote(appDir))
        sb.AppendLine("$exe     = " & PsQuote(targetExe))
        sb.AppendLine("$log     = " & PsQuote(Path.Combine(ModBase.DataDir(), "update", "apply-update.log")))
        sb.AppendLine("function Log($m) { ""$(Get-Date -Format 'HH:mm:ss') $m"" | Out-File -FilePath $log -Append -Encoding UTF8 }")
        sb.AppendLine("Log '更新脚本启动'")
        If waitPid > 0 Then
            sb.AppendLine("$deadline = (Get-Date).AddSeconds(120)")
            sb.AppendLine("while ((Get-Process -Id " & waitPid & " -ErrorAction SilentlyContinue) -and ((Get-Date) -lt $deadline)) { Start-Sleep -Milliseconds 300 }")
            sb.AppendLine("Log '旧进程已退出'")
        Else
            sb.AppendLine("Start-Sleep -Seconds 2")
        End If
        sb.AppendLine("Start-Sleep -Milliseconds 800")
        sb.AppendLine("$src = Join-Path $staging '" & exeName & "'")
        sb.AppendLine("$expected = (Get-FileHash $src -Algorithm SHA256).Hash")
        sb.AppendLine("for ($i = 1; $i -le 10; $i++) {")
        sb.AppendLine("  robocopy $staging $appDir /E /IS /IT /R:3 /W:1 /NFL /NDL /NJH /NJS | Out-Null")
        sb.AppendLine("  $actual = if (Test-Path $exe) { (Get-FileHash $exe -Algorithm SHA256).Hash } else { '' }")
        sb.AppendLine("  if ($actual -eq $expected) { Log ""覆盖成功（第 $i 次）""; break }")
        sb.AppendLine("  Log ""第 $i 次覆盖未生效，重试…""")
        sb.AppendLine("  Start-Sleep -Milliseconds 700")
        sb.AppendLine("}")
        sb.AppendLine("Get-ChildItem $appDir -Recurse -File | Unblock-File -ErrorAction SilentlyContinue")
        sb.AppendLine("Log '启动新版本'")
        sb.AppendLine("Start-Process -FilePath $exe -WorkingDirectory $appDir")
        sb.AppendLine("Start-Sleep -Seconds 3")
        sb.AppendLine("Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue")
        sb.AppendLine("Remove-Item $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue")
        File.WriteAllText(script, sb.ToString(), New Text.UTF8Encoding(True))
        Return script
    End Function

    ''' <summary>PowerShell 单引号字符串转义。</summary>
    Private Function PsQuote(value As String) As String
        Return "'" & If(value, "").Replace("'", "''") & "'"
    End Function

End Module