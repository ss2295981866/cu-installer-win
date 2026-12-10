Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Security.Cryptography
Imports System.Text

''' <summary>社区索引里的一个模组条目。</summary>
Public Class CommunityMod
    Public Property Id As String = ""
    Public Property Name As String = ""
    Public Property Version As String = ""
    Public Property Author As String = ""
    Public Property Summary As String = ""
    Public Property Category As String = ""
    Public Property PageUrl As String = ""
    Public Property DownloadUrl As String = ""
    Public Property Mirrors As New List(Of String)()
    Public Property Sha256 As String = ""
    Public Property SizeBytes As Long = 0
    Public Property UpdatedText As String = ""
    Public Property Tags As New List(Of String)()
    ''' <summary>兼容性标记，例如 release / demo-7.0.1 / unknown（索引里的 compat 字段）。</summary>
    Public Property CompatTags As New List(Of String)()
    '' <summary>要求的最低 BepInEx 版本（站点可选的 bepinex_min 字段）。</summary>
    Public Property BepInExMin As String = ""
    Public Property ReleaseDate As String = ""
    ''' <summary>被哪个 id 取代（站长改 id / 合并条目时用）。</summary>
    Public Property ReplacedBy As String = ""
    ''' <summary>本次更新说明（可选）。</summary>
    Public Property Changelog As String = ""
End Class

''' <summary>整份索引文件。</summary>
Public Class CommunityIndex
    Public Property Schema As Integer = 0
    Public Property Name As String = ""
    Public Property Updated As String = ""
    Public Property SubmitUrl As String = ""
    Public Property Mods As New List(Of CommunityMod)()
End Class

Public Class CommunityException
    Inherits Exception

    Public Property Status As Integer

    Public Sub New(message As String, status As Integer)
        MyBase.New(message)
        Me.Status = status
    End Sub
End Class


''' <summary>热度榜里的一条。</summary>
Public Class HotEntry
    Public Property Id As String = ""
    Public Property Name As String = ""
    Public Property Downloads As Long = 0
End Class

''' <summary>热度榜：站端已按下载量排好序，客户端只负责显示。</summary>
Public Class HotBoard
    Public Property UpdatedText As String = ""
    Public Property Total As Long = 0
    Public Property Entries As New List(Of HotEntry)()

    Public Function ToMap() As Dictionary(Of String, Long)
        Dim map As New Dictionary(Of String, Long)(StringComparer.OrdinalIgnoreCase)
        For Each e As HotEntry In Entries
            If e IsNot Nothing AndAlso Not String.IsNullOrEmpty(e.Id) Then map(e.Id) = e.Downloads
        Next
        Return map
    End Function
End Class

''' <summary>
''' 社区索引源：读站长自己维护的一份 JSON（模组清单 + 下载地址），
''' 谁都能投稿，客户端只负责「读索引 → 下载 → 校验 → 安装」。
''' 协议见 docs/社区索引协议.md。
''' </summary>
Public Module ModCommunity

    Public Const SupportedSchema As Integer = 1

    Private _client As HttpClient
    Private ReadOnly _lock As New Object()

    ''' <summary>最近一次成功解析的索引（进程内缓存，切源/搜索时不用重复拉）。</summary>
    Private _lastIndex As CommunityIndex = Nothing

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
                _client.Timeout = TimeSpan.FromSeconds(30)
                _client.DefaultRequestHeaders.UserAgent.ParseAdd(ModBase.UserAgentTag())
            End If
            Return _client
        End SyncLock
    End Function

    ''' <summary>内置的社区索引地址：设置里留空就用它，开箱即用。</summary>
    Public Const BuiltInIndexUrl As String = "https://rblh.cn/cu/mods.json"

    ''' <summary>设置里填了就用填的，没填用内置地址。</summary>
    Public Function ResolveIndexUrl(configured As String) As String
        Dim v As String = If(configured, "").Trim()
        If v.Length > 0 Then Return v
        Return BuiltInIndexUrl
    End Function

    Public Function ConfigUrl() As String
        If ModMain.Config Is Nothing Then Return BuiltInIndexUrl
        Return ResolveIndexUrl(ModMain.Config.IndexUrl)
    End Function

    ''' <summary>地址指纹：换索引地址时缓存不会串。</summary>
    Private Function UrlTag() As String
        Try
            Dim sha As System.Security.Cryptography.SHA256 = System.Security.Cryptography.SHA256.Create()
            Dim bytes As Byte() = System.Text.Encoding.UTF8.GetBytes(ConfigUrl().ToLowerInvariant())
            Dim hash As Byte() = sha.ComputeHash(bytes)
            Return BitConverter.ToString(hash).Replace("-", "").Substring(0, 8).ToLowerInvariant()
        Catch ex As Exception
            Return "default"
        End Try
    End Function

    Public Function ConfigSubmitUrl() As String
        If ModMain.Config Is Nothing Then Return ""
        Return If(ModMain.Config.IndexSubmitUrl, "").Trim()
    End Function

    ''' <summary>缓存文件：站点挂了也能列出上次的清单（按索引地址分开存）。</summary>
    Public Function CachePath() As String
        Return Path.Combine(ModBase.DataDir(), "index-cache-" & UrlTag() & ".json")
    End Function

    Private Function MetaPath() As String
        Return Path.Combine(ModBase.DataDir(), "index-cache-" & UrlTag() & ".meta")
    End Function

    ''' <summary>自动加载最短间隔：避免用户反复切页把索引打爆（手动刷新不受限）。</summary>
    Public Const AutoMinIntervalSeconds As Integer = 300

    private Function ReadMeta(key As String) As String
        Try
            If Not File.Exists(MetaPath()) Then Return ""
            For Each line As String In File.ReadAllLines(MetaPath(), Encoding.UTF8)
                Dim p As Integer = line.IndexOf("="c)
                If p > 0 AndAlso line.Substring(0, p) = key Then Return line.Substring(p + 1)
            Next
        Catch ex As Exception
        End Try
        Return ""
    End Function

    private Sub WriteMeta(etag As String, lastModified As String, url As String)
        Try
            Dim sb As New StringBuilder()
            sb.AppendLine("etag=" & If(etag, ""))
            sb.AppendLine("lastmodified=" & If(lastModified, ""))
            sb.AppendLine("url=" & If(url, ""))
            File.WriteAllText(MetaPath(), sb.ToString(), New UTF8Encoding(False))
        Catch ex As Exception
        End Try
    End Sub

    Private Function CacheAgeSeconds() As Long
        Try
            If Not File.Exists(CachePath()) Then Return Long.MaxValue
            Return CLng((DateTime.Now - File.GetLastWriteTime(CachePath())).TotalSeconds)
        Catch ex As Exception
            Return Long.MaxValue
        End Try
    End Function

    ''' <summary>
    ''' 拉取并解析索引；网络失败时回退到本地缓存。
    ''' force=False 表示自动加载：会用 ETag 做条件请求，且 5 分钟内不重复请求（与站点 Cache-Control: max-age=300 一致），
    ''' 免得用户每切一次页就多打一次站长的服务器（站长也能少挨打）。
    ''' </summary>
    Public Function FetchIndex(url As String, Optional force As Boolean = False) As CommunityIndex
        Dim u As String = If(url, "").Trim()
        If u.Length = 0 Then Throw New CommunityException("没有可用的模组网地址", 0)
        If Not u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) AndAlso
           Not u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) Then
            Throw New CommunityException("索引地址必须是 http(s) 链接：" & u, 0)
        End If

        ' 自动加载且缓存还很新 → 直接用缓存，不发请求
        If Not force AndAlso CacheAgeSeconds() < AutoMinIntervalSeconds AndAlso File.Exists(CachePath()) Then
            Dim cachedFresh As String = File.ReadAllText(CachePath(), Encoding.UTF8)
            If cachedFresh.Trim().Length > 0 Then
                Dim ciFresh As CommunityIndex = ParseIndex(cachedFresh)
                _lastIndex = ciFresh
                Return ciFresh
            End If
        End If

        Dim json As String = ""
        Dim netError As String = ""
        Dim notModified As Boolean = False
        Dim retryAfter As String = ""
        Try
            Using req As New HttpRequestMessage(HttpMethod.Get, u)
                req.Headers.Add("Accept", "application/json")
                ' 条件请求：没变就让站长回 304，省流量
                If ReadMeta("url") = u Then
                    Dim etag As String = ReadMeta("etag")
                    Dim lm As String = ReadMeta("lastmodified")
                    If etag.Length > 0 Then
                        Try
                            req.Headers.TryAddWithoutValidation("If-None-Match", etag)
                        Catch ex As Exception
                        End Try
                    End If
                    If lm.Length > 0 Then
                        Try
                            req.Headers.TryAddWithoutValidation("If-Modified-Since", lm)
                        Catch ex As Exception
                        End Try
                    End If
                End If
                Using resp As HttpResponseMessage = Client().SendAsync(req).GetAwaiter().GetResult()
                    Dim code As Integer = CInt(resp.StatusCode)
                    If code = 304 Then
                        notModified = True
                    ElseIf resp.IsSuccessStatusCode Then
                        json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                        Dim newEtag As String = ""
                        Dim newLm As String = ""
                        Try
                            If resp.Headers.ETag IsNot Nothing Then newEtag = resp.Headers.ETag.ToString()
                            If resp.Content.Headers.LastModified.HasValue Then newLm = resp.Content.Headers.LastModified.Value.ToString("R")
                        Catch ex As Exception
                        End Try
                        WriteMeta(newEtag, newLm, u)
                    Else
                        If code = 429 OrElse code = 503 Then
                            Try
                                If resp.Headers.RetryAfter IsNot Nothing Then
                                    retryAfter = resp.Headers.RetryAfter.ToString()
                                End If
                            Catch ex As Exception
                            End Try
                        End If
                        netError = "HTTP " & code
                    End If
                End Using
            End Using
        Catch ex As Exception
            netError = ex.Message
        End Try

        ' 304：内容没变，直接用缓存
        If notModified Then
            Try
                Dim cached304 As String = File.ReadAllText(CachePath(), Encoding.UTF8)
                If cached304.Trim().Length > 0 Then
                    Dim ci304 As CommunityIndex = ParseIndex(cached304)
                    _lastIndex = ci304
                    ModBase.LogInfo("索引未变化（304），使用缓存")
                    Return ci304
                End If
            Catch ex As Exception
            End Try
            ' 缓存被清掉了却还带着条件头：这次不带条件重新拉一遍
            ModBase.LogInfo("304 但本地缓存不在，改为无条件重新拉取")
            ClearCache()
            Return FetchIndex(url, True)
        End If

        If netError.Length > 0 OrElse json.Trim().Length = 0 Then
            ' 回退缓存
            Dim cached As String = ""
            Try
                If File.Exists(CachePath()) Then cached = File.ReadAllText(CachePath(), Encoding.UTF8)
            Catch ex As Exception
            End Try
            If cached.Trim().Length > 0 Then
                ModBase.LogWarn("索引拉取失败（" & netError & "），使用缓存")
                Dim ci As CommunityIndex = ParseIndex(cached)
                ci.Name = ci.Name & "（离线缓存）"
                _lastIndex = ci
                Return ci
            End If
            Dim hint As String = ""
            If netError.StartsWith("HTTP 429") OrElse netError.StartsWith("HTTP 503") Then
                hint = "服务器在限流/维护，稍后再试"
                If retryAfter.Length > 0 Then hint &= "（建议等待 " & retryAfter & "）"
            Else
                hint = "内置索引地址连不上时可以稍后再试，或检查网络"
            End If
            Throw New CommunityException("拉不到若白模组网：" & netError & vbCrLf & hint, 0)
        End If

        Dim index As CommunityIndex = ParseIndex(json)
        _lastIndex = index
        Try
            File.WriteAllText(CachePath(), json, New UTF8Encoding(False))
        Catch ex As Exception
            ModBase.LogWarn("写索引缓存失败：" & ex.Message)
        End Try
        Return index
    End Function

    ''' <summary>纯解析（自检直接测）。</summary>
    Public Function ParseIndex(json As String) As CommunityIndex
        Dim idx As New CommunityIndex()
        Dim root As Dictionary(Of String, Object) = Nothing
        Try
            root = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
        Catch ex As Exception
            Throw New CommunityException("索引不是合法的 JSON：" & ex.Message & vbCrLf &
                                         "检查一下站点有没有返回错误页（比如 404 的 HTML）。", 0)
        End Try
        If root Is Nothing Then Throw New CommunityException("索引顶层必须是 JSON 对象", 0)

        idx.Schema = CInt(ModNexus.GetNumber(root, "schema"))
        idx.Name = ModNexus.GetText(root, "name")
        idx.Updated = ModNexus.GetText(root, "updated")
        idx.SubmitUrl = ModNexus.GetText(root, "submit_url")

        If idx.Schema > SupportedSchema Then
            Throw New CommunityException("索引版本 " & idx.Schema & " 比本工具支持的 " & SupportedSchema & " 新，请更新程序。", 0)
        End If

        Dim arr As List(Of Object) = Nothing
        Dim modsObj As Object = Nothing
        If root.TryGetValue("mods", modsObj) Then arr = TryCast(modsObj, List(Of Object))
        If arr Is Nothing Then Throw New CommunityException("索引里没有 mods 数组", 0)

        For Each item As Object In arr
            Dim d As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
            If d Is Nothing Then Continue For
            Dim m As New CommunityMod()
            m.Id = ModNexus.GetText(d, "id")
            m.Name = ModNexus.GetText(d, "name")
            m.Version = ModNexus.GetText(d, "version")
            m.Author = ModNexus.GetText(d, "author")
            m.Summary = ModNexus.GetText(d, "summary")
            m.Category = ModNexus.GetText(d, "category")
            m.PageUrl = ModNexus.GetText(d, "page")
            m.DownloadUrl = ModNexus.GetText(d, "download")
            m.Sha256 = ModNexus.GetText(d, "sha256").ToLowerInvariant()
            m.SizeBytes = CLng(ModNexus.GetNumber(d, "size"))
            m.UpdatedText = ModNexus.GetText(d, "updated")
            m.Mirrors = ReadStringList(d, "mirrors")
            m.Tags = ReadStringList(d, "tags")
            m.CompatTags = ReadStringList(d, "compat")
            m.BepInExMin = ModNexus.GetText(d, "bepinex_min")
            m.ReleaseDate = ModNexus.GetText(d, "release_date")
            m.ReplacedBy = ModNexus.GetText(d, "replaced_by")
            m.Changelog = ModNexus.GetText(d, "changelog")
            If m.Id.Length = 0 Then m.Id = m.Name
            If m.Name.Length = 0 Then Continue For
            If m.DownloadUrl.Length = 0 AndAlso m.Mirrors.Count = 0 Then Continue For
            idx.Mods.Add(m)
        Next
        LastSubmitUrl = If(idx.SubmitUrl, "")
        Return idx
    End Function

    ''' <summary>投稿地址：优先用索引里的 submit_url，没写就退回设置里的。</summary>
    Public Function EffectiveSubmitUrl() As String
        Dim fromIndex As String = If(LastSubmitUrl, "").Trim()
        If fromIndex.Length > 0 Then Return fromIndex
        Return ConfigSubmitUrl()
    End Function

    Private Function ReadStringList(d As Dictionary(Of String, Object), key As String) As List(Of String)
        Dim result As New List(Of String)()
        Dim obj As Object = Nothing
        If Not d.TryGetValue(key, obj) Then Return result
        Dim arr As List(Of Object) = TryCast(obj, List(Of Object))
        If arr Is Nothing Then Return result
        For Each o As Object In arr
            Dim s As String = Convert.ToString(o)
            If s IsNot Nothing AndAlso s.Trim().Length > 0 Then result.Add(s.Trim())
        Next
        Return result
    End Function

    Public Function LastIndex() As CommunityIndex
        Return _lastIndex
    End Function

    Public Sub ClearCache()
        _lastIndex = Nothing
        Try
            If File.Exists(CachePath()) Then File.Delete(CachePath())
        Catch ex As Exception
        End Try
        ' 条件请求头也跟着清：否则下次会拿 304 但没有内容可用
        Try
            If File.Exists(MetaPath()) Then File.Delete(MetaPath())
        Catch ex As Exception
        End Try
    End Sub

    ''' <summary>按 id 找条目。</summary>
    Public Function FindMod(id As String) As CommunityMod
        If _lastIndex Is Nothing Then Return Nothing
        For Each m As CommunityMod In _lastIndex.Mods
            If String.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase) Then Return m
        Next
        Return Nothing
    End Function

    ''' <summary>校验下载文件的 SHA256（索引里没写就跳过）。</summary>
    ''' <summary>索引给了 size 就核对文件大小；没给（0）视为通过。</summary>
    Public Function SizeMatches(path As String, expected As Long) As Boolean
        If expected <= 0 Then Return True
        Try
            If Not File.Exists(path) Then Return False
            Return (New FileInfo(path)).Length = expected
        Catch ex As Exception
            Return False
        End Try
    End Function

    ''' <summary>最近一次解析出来的索引（投稿地址等元信息从这里取）。</summary>
    Public Property LastSubmitUrl As String = ""

    Public Function VerifyFileSha256(path As String, expected As String) As Boolean
        If String.IsNullOrEmpty(expected) Then Return True
        Try
            Using sha As SHA256 = SHA256.Create()
                Using fs As New FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)
                    Dim hash As Byte() = sha.ComputeHash(fs)
                    Dim sb As New StringBuilder()
                    For Each b As Byte In hash
                        sb.Append(b.ToString("x2"))
                    Next
                    Return String.Equals(sb.ToString(), expected.Trim().ToLowerInvariant(), StringComparison.OrdinalIgnoreCase)
                End Using
            End Using
        Catch ex As Exception
            ModBase.LogWarn("校验哈希失败：" & ex.Message)
            Return False
        End Try
    End Function


    ' ---------------- 下载上报 / 热度榜 ----------------

    ''' <summary>索引站点根地址（跟着索引地址走，换域名不用改代码）。</summary>
    Public Function IndexBaseUrl() As String
        Try
            Dim u As New Uri(ConfigUrl())
            Return u.GetLeftPart(UriPartial.Authority)
        Catch ex As Exception
            Return "https://rblh.cn"
        End Try
    End Function

    Public Function HitUrl() As String
        Return IndexBaseUrl().TrimEnd("/"c) & "/cu/api/hit"
    End Function

    Public Function HotUrl() As String
        Return IndexBaseUrl().TrimEnd("/"c) & "/cu/hot.json"
    End Function

    ''' <summary>
    ''' 开始下载时报一次下载计数。fire-and-forget：不重试、不弹窗、失败完全忽略，
    ''' 绝不影响下载本身。同 IP 同一天同一模组由服务端去重。
    ''' </summary>
    Public Sub HitDownload(modId As String)
        If String.IsNullOrWhiteSpace(modId) Then Return
        Dim id As String = modId.Trim()
        Dim url As String = HitUrl()
        Task.Run(Sub()
                     Try
                         Using client As New HttpClient()
                             client.Timeout = TimeSpan.FromSeconds(5)
                             client.DefaultRequestHeaders.UserAgent.ParseAdd(ModBase.UserAgentTag())
                             Dim json As String = "{""id"":""" & id.Replace("\", "\\").Replace("""", "\""") & """}"
                             Using body As New StringContent(json, Text.Encoding.UTF8, "application/json")
                                 Using resp As HttpResponseMessage = client.PostAsync(url, body).Result
                                     ' 结果不关心：{"ok":true} 或任何错误都无所谓
                                     If Not resp.IsSuccessStatusCode Then
                                         ModBase.LogInfo("下载计数上报未被接受（忽略）：HTTP " & CInt(resp.StatusCode).ToString())
                                     End If
                                 End Using
                             End Using
                         End Using
                     Catch ex As Exception
                         ' 离线、被拦、超时——全部忽略
                     End Try
                 End Sub)
    End Sub

    ''' <summary>解析 hot.json。纯逻辑，方便自检。</summary>
    Public Function ParseHot(json As String) As HotBoard
        Dim board As New HotBoard()
        If String.IsNullOrWhiteSpace(json) Then Return board
        Dim root As Object = ModJson.Parse(json)
        Dim d As Dictionary(Of String, Object) = TryCast(root, Dictionary(Of String, Object))
        If d Is Nothing Then Return board
        board.UpdatedText = ModNexus.GetText(d, "updated")
        board.Total = CLng(ModNexus.GetNumber(d, "total"))
        Dim modsObj As Object = Nothing
        If d.TryGetValue("mods", modsObj) Then
            Dim arr As List(Of Object) = TryCast(modsObj, List(Of Object))
            If arr IsNot Nothing Then
                For Each item As Object In arr
                    Dim md As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
                    If md Is Nothing Then Continue For
                    Dim e As New HotEntry()
                    e.Id = ModNexus.GetText(md, "id")
                    e.Name = ModNexus.GetText(md, "name")
                    e.Downloads = CLng(ModNexus.GetNumber(md, "downloads"))
                    If e.Id.Length > 0 Then board.Entries.Add(e)
                Next
            End If
        End If
        Return board
    End Function

    Private _hot As HotBoard = Nothing
    Private _hotAt As DateTime = DateTime.MinValue
    Public Const HotMinIntervalSeconds As Integer = 300

    ''' <summary>拉热度榜：5 分钟内复用内存结果；失败返回上次的或空榜，不抛异常。</summary>
    Public Function FetchHot(Optional force As Boolean = False) As HotBoard
        If Not force AndAlso _hot IsNot Nothing AndAlso
           (DateTime.Now - _hotAt).TotalSeconds < HotMinIntervalSeconds Then Return _hot
        Try
            Using client As New HttpClient()
                client.Timeout = TimeSpan.FromSeconds(8)
                client.DefaultRequestHeaders.UserAgent.ParseAdd(ModBase.UserAgentTag())
                Dim json As String = client.GetStringAsync(HotUrl()).Result
                Dim board As HotBoard = ParseHot(json)
                _hot = board
                _hotAt = DateTime.Now
                Return board
            End Using
        Catch ex As Exception
            ModBase.LogInfo("热度榜拉取失败（忽略）：" & ex.Message)
            If _hot IsNot Nothing Then Return _hot
            Return New HotBoard()
        End Try
    End Function

End Module