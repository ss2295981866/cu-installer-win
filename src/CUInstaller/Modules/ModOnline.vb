Imports System.IO

''' <summary>在线模组来源。</summary>
Public Enum OnlineSource
    GameBanana = 0
    GitHub = 1
    Nexus = 2
    ''' <summary>站长自建索引：一份 JSON 列出所有模组与下载地址。</summary>
    Community = 3
End Enum

''' <summary>两个来源统一后的模组条目（界面只认这个）。</summary>
Public Class OnlineMod
    Public Property Source As OnlineSource = OnlineSource.GameBanana
    Public Property Id As String = ""
    Public Property Name As String = ""
    Public Property Version As String = ""
    Public Property Author As String = ""
    Public Property Category As String = ""
    Public Property Summary As String = ""
    Public Property PageUrl As String = ""
    Public Property Downloads As Long = 0
    Public Property Likes As Long = 0
    Public Property UpdatedStamp As Long = 0
    Public Property Adult As Boolean = False
    Public Property HasFiles As Boolean = True
    Public Property AvText As String = ""
    ''' <summary>社区索引里的兼容性标记（release / demo-7.0.1 / unknown）。</summary>
    Public Property CompatTags As New List(Of String)()
    '' <summary>索引里写的 bepinex_min，空表示没要求。</summary>
    Public Property BepInExMin As String = ""
    '' <summary>被哪个新 id 取代（索引 replaced_by），空表示没有。</summary>
    Public Property ReplacedBy As String = ""
    Public Property ReleaseDate As String = ""

    Public ReadOnly Property UpdatedText As String
        Get
            Return ModNexus.StampToText(UpdatedStamp)
        End Get
    End Property
End Class

''' <summary>一页在线模组（统一两个来源）。</summary>
Public Class OnlinePage
    Public Property Items As New List(Of OnlineMod)()
    Public Property Total As Integer = 0
    Public Property Complete As Boolean = True
    ''' <summary>这个来源不支持服务端搜索（只能过滤已加载的列表）。</summary>
    Public Property SearchUnsupported As Boolean = False
End Class

''' <summary>解析出来的可下载文件。</summary>
Public Class OnlineDownload
    Public Property FileName As String = ""
    Public Property Url As String = ""
    Public Property SizeBytes As Long = 0
    ''' <summary>备用下载地址（索引里可以写多个镜像）。</summary>
    Public Property Mirrors As New List(Of String)()
    ''' <summary>索引里给的 SHA256（有就校验）。</summary>
    Public Property Sha256 As String = ""
End Class

''' <summary>
''' 在线模组的统一入口：GameBanana（免账号直连）为主，Nexus Mods（需 Key，免费账号不能直连）为辅。
''' </summary>
Public Module ModOnline

    Public Function SourceName(source As OnlineSource) As String
        If source = OnlineSource.Nexus Then Return "Nexus Mods"
        If source = OnlineSource.GitHub Then Return "GitHub"
        If source = OnlineSource.Community Then Return "若白模组网"
        Return "GameBanana"
    End Function

    ''' <summary>
    ''' 筛选判定：compat 取 release / demo / unknown；category 精确匹配；installFilter 取 installed / notinstalled。
    ''' 空串表示「不限」。
    ''' </summary>
    Public Function MatchesFilter(m As OnlineMod, compat As String, category As String,
                                  installFilter As String, isInstalled As Boolean) As Boolean
        If m Is Nothing Then Return False

        If compat.Length > 0 Then
            Dim hit As Boolean = False
            If m.CompatTags IsNot Nothing Then
                For Each t As String In m.CompatTags
                    Dim v As String = If(t, "").Trim().ToLowerInvariant()
                    If compat = "release" AndAlso v = "release" Then hit = True
                    If compat = "demo" AndAlso v.StartsWith("demo") Then hit = True
                    If compat = "unknown" AndAlso v = "unknown" Then hit = True
                Next
            End If
            If Not hit Then Return False
        End If

        If category.Length > 0 AndAlso Not String.Equals(m.Category, category, StringComparison.OrdinalIgnoreCase) Then
            Return False
        End If

        If installFilter = "installed" AndAlso Not isInstalled Then Return False
        If installFilter = "notinstalled" AndAlso isInstalled Then Return False

        Return True
    End Function

    Public Function NeedsKey(source As OnlineSource) As Boolean
        Return source = OnlineSource.Nexus
    End Function

    ''' <summary>这个来源需要先配置地址（社区索引）。</summary>
    Public Function NeedsConfig(source As OnlineSource) As Boolean
        Return source = OnlineSource.Community
    End Function

    ''' <summary>列表：GameBanana 支持分页；Nexus 接口一次只给最近一批。</summary>
    Public Function FetchPage(source As OnlineSource, sortIndex As Integer, page As Integer) As OnlinePage
        Dim result As New OnlinePage()
        If source = OnlineSource.Nexus Then
            result.Items = FetchList(source, sortIndex)
            result.Total = result.Items.Count
            result.Complete = True
            result.SearchUnsupported = True
            Return result
        End If
        If source = OnlineSource.Community Then
            Dim idx As CommunityIndex = ModCommunity.FetchIndex(ModCommunity.ConfigUrl())
            For Each m As CommunityMod In idx.Mods
                result.Items.Add(ToOnlineFromCommunity(m))
            Next
            result.Total = result.Items.Count
            result.Complete = True
            Return result
        End If
        If source = OnlineSource.GitHub Then
            Dim gp As ModGitHub.GitHubPage = ModGitHub.SearchRepoPage("", page)
            For Each r As GitHubRepo In gp.Items
                result.Items.Add(ToOnlineFromGitHub(r))
            Next
            result.Total = gp.Total
            result.Complete = gp.Complete
            Return result
        End If
        Dim bp As BananaPage = ModBanana.FetchMods(sortIndex, page)
        For Each b As BananaMod In bp.Items
            result.Items.Add(ToOnline(b))
        Next
        result.Total = bp.Total
        result.Complete = bp.Complete
        Return result
    End Function

    ''' <summary>搜索：GameBanana 走站内搜索；Nexus 只能本地过滤。</summary>
    Public Function SearchPage(source As OnlineSource, keyword As String, page As Integer) As OnlinePage
        Dim result As New OnlinePage()
        If source = OnlineSource.Nexus Then
            result.SearchUnsupported = True
            Return result
        End If
        If source = OnlineSource.Community Then
            ' 索引一般不大，直接整份拿回来交给界面过滤
            Return FetchPage(OnlineSource.Community, 0, 1)
        End If
        If source = OnlineSource.GitHub Then
            Dim gp As ModGitHub.GitHubPage = ModGitHub.SearchRepoPage(keyword, page)
            For Each r As GitHubRepo In gp.Items
                result.Items.Add(ToOnlineFromGitHub(r))
            Next
            result.Total = gp.Total
            result.Complete = gp.Complete
            Return result
        End If
        Dim bp As BananaPage = ModBanana.SearchMods(keyword, page)
        For Each b As BananaMod In bp.Items
            result.Items.Add(ToOnline(b))
        Next
        result.Total = bp.Total
        result.Complete = bp.Complete
        Return result
    End Function

    Private Function ToOnlineFromCommunity(m As CommunityMod) As OnlineMod
        Dim o As New OnlineMod()
        o.Source = OnlineSource.Community
        o.Id = m.Id
        o.Name = m.Name
        o.Version = m.Version
        o.Author = m.Author
        o.Category = m.Category
        o.Summary = m.Summary
        o.PageUrl = m.PageUrl
        o.UpdatedStamp = ModGitHub.IsoToUnix(m.UpdatedText)
        o.CompatTags = m.CompatTags
        o.BepInExMin = m.BepInExMin
        o.ReplacedBy = m.ReplacedBy
        o.ReleaseDate = m.ReleaseDate
        Return o
    End Function

    Private Function ToOnlineFromGitHub(r As GitHubRepo) As OnlineMod
        Dim o As New OnlineMod()
        o.Source = OnlineSource.GitHub
        o.Id = r.FullName
        o.Name = r.Name
        o.Author = r.Owner
        o.Category = "GitHub"
        o.Summary = r.Description
        o.PageUrl = r.PageUrl
        o.Likes = r.Stars
        o.UpdatedStamp = r.UpdatedStamp
        Return o
    End Function

    Private Function ToOnline(m As BananaMod) As OnlineMod
        Dim o As New OnlineMod()
        o.Source = OnlineSource.GameBanana
        o.Id = m.Id
        o.Name = m.Name
        o.Version = m.Version
        o.Author = m.Author
        o.Category = m.Category
        o.PageUrl = m.PageUrl
        o.Downloads = m.Views
        o.Likes = m.Likes
        o.UpdatedStamp = m.DateStamp
        o.HasFiles = m.HasFiles
        Return o
    End Function

    Public Function FetchList(source As OnlineSource, sortIndex As Integer) As List(Of OnlineMod)
        If source = OnlineSource.Nexus Then
            Dim sort As NexusSort = NexusSort.Latest
            If sortIndex = 1 Then sort = NexusSort.Trending
            If sortIndex = 2 Then sort = NexusSort.Updated
            Dim result As New List(Of OnlineMod)()
            For Each m As NexusMod In ModNexus.FetchMods(sort)
                Dim o As New OnlineMod()
                o.Source = OnlineSource.Nexus
                o.Id = m.Id
                o.Name = m.Name
                o.Version = m.Version
                o.Author = m.Author
                o.Summary = m.Summary
                o.PageUrl = m.Url
                o.Downloads = m.Downloads
                o.Likes = m.Endorsements
                o.UpdatedStamp = m.UpdatedStamp
                o.Adult = m.Adult
                result.Add(o)
            Next
            Return result
        End If

        Dim list As New List(Of OnlineMod)()
        For Each m As BananaMod In ModBanana.FetchMods(sortIndex, 1).Items
            Dim o As New OnlineMod()
            o.Source = OnlineSource.GameBanana
            o.Id = m.Id
            o.Name = m.Name
            o.Version = m.Version
            o.Author = m.Author
            o.Category = m.Category
            o.PageUrl = m.PageUrl
            o.Downloads = m.Views
            o.Likes = m.Likes
            o.UpdatedStamp = m.DateStamp
            o.HasFiles = m.HasFiles
            list.Add(o)
        Next
        Return list
    End Function

    ''' <summary>选中模组最该下载的那个文件。</summary>
    Public Function ResolveDownload(source As OnlineSource, modId As String) As OnlineDownload
        Dim dl As New OnlineDownload()

        ' 社区索引：下载地址就在索引里（可带镜像与哈希）
        If source = OnlineSource.Community Then
            Dim m As CommunityMod = ModCommunity.FindMod(modId)
            If m Is Nothing Then Throw New CommunityException("索引里找不到这个条目（可能刚被站长删掉），刷新一下列表。", 0)
            Dim url As String = If(m.DownloadUrl.Length > 0, m.DownloadUrl, If(m.Mirrors.Count > 0, m.Mirrors(0), ""))
            If url.Length = 0 Then Throw New CommunityException("这个条目没有下载地址。", 0)
            dl.Url = url
            dl.FileName = FileNameFromUrl(url)
            dl.SizeBytes = m.SizeBytes
            dl.Sha256 = m.Sha256
            dl.Mirrors = m.Mirrors
            Return dl
        End If

        ' GitHub：找最新 Release 里能装的资产
        If source = OnlineSource.GitHub Then
            Dim assets As List(Of GitHubAsset) = ModGitHub.FetchAssets(modId)
            If assets.Count = 0 Then
                Throw New GitHubException("这个仓库没有 Release（可能只放源码），需要自己编译。" & vbCrLf &
                                          "点「网页」去仓库看 README。", 404)
            End If
            Dim ghPick As GitHubAsset = ModGitHub.PickAsset(assets)
            If ghPick Is Nothing Then Throw New GitHubException("Release 里没有 zip/7z/rar/dll 文件。", 0)
            dl.FileName = ghPick.Name
            dl.SizeBytes = ghPick.SizeBytes
            dl.Url = ghPick.DownloadUrl
            Return dl
        End If

        If source = OnlineSource.Nexus Then
            Dim files As List(Of NexusFileInfo) = ModNexus.FetchFiles(modId)
            Dim pick As NexusFileInfo = ModNexus.PickDownloadFile(files)
            If pick Is Nothing Then Throw New NexusException("这个模组没有可下载的文件。", 0)
            dl.FileName = pick.FileName
            dl.SizeBytes = pick.SizeKb * 1024
            dl.Url = ModNexus.GetDownloadUrl(modId, pick.FileId)
            Return dl
        End If

        Dim list As List(Of BananaFile) = ModBanana.FetchFiles(modId)
        Dim f As BananaFile = ModBanana.PickDownloadFile(list)
        If f Is Nothing Then Throw New BananaException("这个模组没有可下载的文件（可能作者只放了外链）。", 0)
        If f.AvState.Length > 0 AndAlso Not f.AvState.Equals("clean", StringComparison.OrdinalIgnoreCase) Then
            ModBase.LogWarn("GameBanana 扫描状态：" & f.AvState & " / " & f.AvResult)
        End If
        dl.FileName = f.FileName
        dl.SizeBytes = f.SizeBytes
        dl.Url = f.DownloadUrl
        Return dl
    End Function

    ''' <summary>
    ''' GitHub 直连在部分网络下会卡住（Release 走 objects.githubusercontent.com）。
    ''' 这些镜像会把地址透传，实测可用；直连失败就按顺序回退。
    ''' </summary>
    Public ReadOnly GitHubMirrors As String() = {
        "https://gh-proxy.com/",
        "https://ghfast.top/"
    }

    ''' <summary>多久没有任何新数据就判定为「卡住」（毫秒）。</summary>
    Public Const StallTimeoutMs As Integer = 20000

    ''' <summary>统一下载：三个来源都用这一个（自动跟随 302 跳 CDN；GitHub 有镜像回退）。</summary>
    Public Function Download(url As String, targetPath As String, progress As Action(Of Long, Long)) As Long
        If url Is Nothing Then Throw New InvalidOperationException("下载链接为空")

        If url.StartsWith("https://gamebanana.com/", StringComparison.OrdinalIgnoreCase) Then
            Return DownloadVia(ModBanana.DownloadClient(), url, targetPath, progress)
        End If

        If IsGitHubDownload(url) Then
            Dim client As Net.Http.HttpClient = ModGitHub.DownloadClient()
            Dim firstError As Exception = Nothing
            Try
                Return DownloadVia(client, url, targetPath, progress)
            Catch ex As Exception
                firstError = ex
                ModBase.LogWarn("GitHub 直连下载失败，尝试镜像：" & ex.Message)
            End Try
            For Each mirror As String In GitHubMirrors
                Try
                    ModBase.LogInfo("改用镜像下载：" & mirror & url)
                    Return DownloadVia(client, mirror & url, targetPath, progress)
                Catch ex As Exception
                    ModBase.LogWarn("镜像 " & mirror & " 也失败：" & ex.Message)
                End Try
            Next
            Throw New GitHubException("GitHub 下载失败（直连与镜像都不通）：" & If(firstError Is Nothing, "", firstError.Message) & vbCrLf &
                                      "可以点「网页」用浏览器下载，再用「导入模组」装。", 0)
        End If

        Return ModNexusDownload(url, targetPath, progress)
    End Function

    ''' <summary>从下载地址猜文件名（索引没给文件名时用）。</summary>
    Public Function FileNameFromUrl(url As String) As String
        Try
            Dim u As New Uri(url)
            Dim name As String = IO.Path.GetFileName(u.AbsolutePath)
            If String.IsNullOrEmpty(name) Then name = "下载的模组"
            Return Uri.UnescapeDataString(name)
        Catch ex As Exception
            Return "下载的模组"
        End Try
    End Function

    Private Function IsGitHubDownload(url As String) As Boolean
        Return url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) OrElse
               url.StartsWith("https://objects.githubusercontent.com/", StringComparison.OrdinalIgnoreCase) OrElse
               url.StartsWith("https://codeload.github.com/", StringComparison.OrdinalIgnoreCase)
    End Function

    Private Function ModNexusDownload(url As String, targetPath As String, progress As Action(Of Long, Long)) As Long
        Return ModNexus.DownloadTo(url, targetPath, progress)
    End Function

    Private Function DownloadVia(client As Net.Http.HttpClient, url As String, targetPath As String, progress As Action(Of Long, Long)) As Long
        Try
            Using req As New Net.Http.HttpRequestMessage(Net.Http.HttpMethod.Get, url)
                Using resp As Net.Http.HttpResponseMessage = client.SendAsync(req, Net.Http.HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult()
                    If Not resp.IsSuccessStatusCode Then
                        Throw New BananaException("下载失败：HTTP " & CInt(resp.StatusCode), CInt(resp.StatusCode))
                    End If
                    Dim total As Long = If(resp.Content.Headers.ContentLength.HasValue, resp.Content.Headers.ContentLength.Value, 0L)
                    Dim parent As String = Path.GetDirectoryName(targetPath)
                    If Not String.IsNullOrEmpty(parent) Then Directory.CreateDirectory(parent)
                    Using srcStream As Stream = resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
                        Using dst As New FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None)
                            Dim buf(65535) As Byte
                            Dim done As Long = 0
                            While True
                                ' 卡死检测：一段时间完全没有新数据就放弃，交给上层换镜像/报错
                                Dim readTask As Task(Of Integer) = srcStream.ReadAsync(buf, 0, buf.Length)
                                If Not readTask.Wait(StallTimeoutMs) Then
                                    Throw New TimeoutException("下载卡住了（" & (StallTimeoutMs \ 1000) & " 秒没有新数据），已下载 " & ModBase.HumanSize(done))
                                End If
                                Dim n As Integer = readTask.Result
                                If n <= 0 Then Exit While
                                dst.Write(buf, 0, n)
                                done += n
                                If progress IsNot Nothing Then progress(done, total)
                            End While
                            If total > 0 AndAlso done <> total Then
                                Throw New IOException("下载不完整（" & ModBase.HumanSize(done) & " / " & ModBase.HumanSize(total) & "）")
                            End If
                            Return done
                        End Using
                    End Using
                End Using
            End Using
        Catch ex As BananaException
            Throw
        Catch ex As Exception
            ModBase.LogWarn("下载失败：" & ex.ToString())
            Throw New BananaException("下载中断：" & ex.Message, 0)
        End Try
    End Function

End Module