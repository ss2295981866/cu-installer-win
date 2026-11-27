Imports System.IO
Imports System.Net
Imports System.Net.Http

''' <summary>GitHub 上的一个模组仓库。</summary>
Public Class GitHubRepo
    Public Property FullName As String = ""
    Public Property Name As String = ""
    Public Property Description As String = ""
    Public Property Owner As String = ""
    Public Property Stars As Long = 0
    Public Property UpdatedStamp As Long = 0
    Public Property PageUrl As String = ""
    Public Property HasReleases As Boolean = True
End Class

''' <summary>GitHub Release 里的一个文件。</summary>
Public Class GitHubAsset
    Public Property Name As String = ""
    Public Property SizeBytes As Long = 0
    Public Property DownloadUrl As String = ""
    Public Property Tag As String = ""
End Class

Public Class GitHubException
    Inherits Exception

    Public Property Status As Integer

    Public Sub New(message As String, status As Integer)
        MyBase.New(message)
        Me.Status = status
    End Sub
End Class

''' <summary>
''' GitHub 作为第三个模组来源：免账号、公开 API、Release 直连下载。
''' 对这个游戏很有用——不少作者把模组放在 GitHub Releases（含中文插件），
''' 而 GameBanana 上目前只有个位数。
''' </summary>
Public Module ModGitHub

    ''' <summary>基础检索词：只要和这个游戏相关的模组仓库。</summary>
    Public Const BaseQuery As String = "casualties unknown mod"
    Public Const PerPage As Integer = 30

    Private _client As HttpClient
    Private ReadOnly _lock As New Object()

    Private Function Client() As HttpClient
        SyncLock _lock
            If _client Is Nothing Then
                Try
                    Net.ServicePointManager.SecurityProtocol = Net.SecurityProtocolType.Tls12
                Catch ex As Exception
                End Try
                Dim handler As New HttpClientHandler()
                handler.AutomaticDecompression = DecompressionMethods.GZip Or DecompressionMethods.Deflate
                _client = New HttpClient(handler)
                _client.Timeout = TimeSpan.FromSeconds(45)
                ' GitHub 要求带 UA；不带会被 403
                _client.DefaultRequestHeaders.UserAgent.ParseAdd(ModBase.UserAgentTag())
                _client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json")
            End If
            Return _client
        End SyncLock
    End Function

    Public Function DownloadClient() As HttpClient
        Return Client()
    End Function

    ''' <summary>一页仓库搜索结果。</summary>
    Public Class GitHubPage
        Public Property Items As New List(Of GitHubRepo)()
        Public Property Total As Integer = 0
        Public Property Complete As Boolean = True
        Public Property Page As Integer = 1
    End Class

    ''' <summary>搜索模组仓库；keyword 为空时用基础检索词。</summary>
    Public Function SearchRepoPage(keyword As String, page As Integer) As GitHubPage
        Dim q As String = BaseQuery
        Dim kw As String = If(keyword, "").Trim()
        If kw.Length > 0 Then q = "casualties unknown " & kw
        If page < 1 Then page = 1
        Dim url As String = "https://api.github.com/search/repositories?q=" & Uri.EscapeDataString(q) &
                            "&sort=updated&order=desc&per_page=" & PerPage & "&page=" & page
        Dim json As String = HttpGet(url)
        Dim result As New GitHubPage()
        result.Page = page
        result.Items = ParseRepos(json)
        Try
            Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
            If root IsNot Nothing Then result.Total = CInt(ModNexus.GetNumber(root, "total_count"))
        Catch ex As Exception
        End Try
        If result.Total = 0 Then result.Total = result.Items.Count
        result.Complete = (page * PerPage) >= result.Total OrElse result.Items.Count = 0
        Return result
    End Function

    ''' <summary>某个仓库最新 Release 里的文件；没有 Release 返回空列表。</summary>
    Public Function FetchAssets(fullName As String) As List(Of GitHubAsset)
        Dim url As String = "https://api.github.com/repos/" & fullName & "/releases/latest"
        Try
            Return ParseAssets(HttpGet(url), fullName)
        Catch ex As GitHubException
            ' 404 = 没有发布，属于正常情况（只有源码）
            If ex.Status = 404 Then Return New List(Of GitHubAsset)()
            Throw
        End Try
    End Function

    Public Function HttpGet(url As String) As String
        Try
            Using req As New HttpRequestMessage(HttpMethod.Get, url)
                Using resp As HttpResponseMessage = Client().SendAsync(req).GetAwaiter().GetResult()
                    Dim body As String = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                    If resp.IsSuccessStatusCode Then Return body
                    Dim friendly As String
                    Select Case CInt(resp.StatusCode)
                        Case 403, 429
                            friendly = "GitHub 限流了（未登录的公开接口：搜索 10 次/分钟、其它 60 次/小时）。等一会儿再试。" & vbCrLf &
                                       "（浏览列表和下载文件都不受影响，只有调用接口计数）"
                        Case 404
                            friendly = "GitHub 上找不到这个内容（仓库或 Release 可能已删除）"
                        Case Else
                            friendly = "GitHub 返回了 HTTP " & CInt(resp.StatusCode)
                    End Select
                    Throw New GitHubException(friendly, CInt(resp.StatusCode))
                End Using
            End Using
        Catch ex As GitHubException
            Throw
        Catch ex As Exception
            ModBase.LogWarn("GitHub 请求失败：" & ex.ToString())
            Throw New GitHubException("连不上 GitHub（检查网络或代理）：" & ex.Message, 0)
        End Try
    End Function

    ' ---------------- 纯解析 ----------------

    Public Function ParseRepos(json As String) As List(Of GitHubRepo)
        Dim list As New List(Of GitHubRepo)()
        Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
        If root Is Nothing Then Return list
        Dim arr As List(Of Object) = Nothing
        Dim obj As Object = Nothing
        If root.TryGetValue("items", obj) Then arr = TryCast(obj, List(Of Object))
        If arr Is Nothing Then Return list
        For Each item As Object In arr
            Dim d As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
            If d Is Nothing Then Continue For
            Dim full As String = ModNexus.GetText(d, "full_name")
            If full.Length = 0 Then Continue For
            Dim r As New GitHubRepo()
            r.FullName = full
            r.Name = ModNexus.GetText(d, "name")
            If r.Name.Length = 0 Then r.Name = full
            r.Description = ModNexus.GetText(d, "description")
            Dim owner As Dictionary(Of String, Object) = Nothing
            Dim ownerObj As Object = Nothing
            If d.TryGetValue("owner", ownerObj) Then owner = TryCast(ownerObj, Dictionary(Of String, Object))
            If owner IsNot Nothing Then r.Owner = ModNexus.GetText(owner, "login")
            r.Stars = CLng(ModNexus.GetNumber(d, "stargazers_count"))
            r.PageUrl = ModNexus.GetText(d, "html_url")
            If r.PageUrl.Length = 0 Then r.PageUrl = "https://github.com/" & full
            r.UpdatedStamp = IsoToUnix(ModNexus.GetText(d, "pushed_at"))
            list.Add(r)
        Next
        Return list
    End Function

    Public Function ParseAssets(json As String, fullName As String) As List(Of GitHubAsset)
        Dim list As New List(Of GitHubAsset)()
        Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
        If root Is Nothing Then Return list
        Dim tag As String = ModNexus.GetText(root, "tag_name")
        Dim arr As List(Of Object) = Nothing
        Dim obj As Object = Nothing
        If root.TryGetValue("assets", obj) Then arr = TryCast(obj, List(Of Object))
        If arr Is Nothing Then Return list
        For Each item As Object In arr
            Dim d As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
            If d Is Nothing Then Continue For
            Dim url As String = ModNexus.GetText(d, "browser_download_url")
            Dim name As String = ModNexus.GetText(d, "name")
            If url.Length = 0 OrElse name.Length = 0 Then Continue For
            Dim a As New GitHubAsset()
            a.Name = name
            a.SizeBytes = CLng(ModNexus.GetNumber(d, "size"))
            a.DownloadUrl = url
            a.Tag = tag
            list.Add(a)
        Next
        Return list
    End Function

    ''' <summary>挑最该下的：zip &gt; 7z/rar &gt; dll &gt; 第一个可执行/压缩文件。</summary>
    Public Function PickAsset(assets As List(Of GitHubAsset)) As GitHubAsset
        If assets Is Nothing OrElse assets.Count = 0 Then Return Nothing
        For Each a As GitHubAsset In assets
            If a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) Then Return a
        Next
        For Each a As GitHubAsset In assets
            If a.Name.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) OrElse a.Name.EndsWith(".rar", StringComparison.OrdinalIgnoreCase) Then Return a
        Next
        For Each a As GitHubAsset In assets
            If a.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) Then Return a
        Next
        Return Nothing
    End Function

    ''' <summary>ISO8601 → unix 秒（失败返回 0）。</summary>
    Public Function IsoToUnix(iso As String) As Long
        If String.IsNullOrEmpty(iso) Then Return 0
        Dim dt As DateTime
        If DateTime.TryParse(iso, Globalization.CultureInfo.InvariantCulture,
                             Globalization.DateTimeStyles.AdjustToUniversal Or Globalization.DateTimeStyles.AssumeUniversal, dt) Then
            Return (New DateTimeOffset(dt)).ToUnixTimeSeconds()
        End If
        Return 0
    End Function

End Module