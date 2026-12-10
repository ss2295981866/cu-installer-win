Imports System.IO
Imports System.Net.Http

''' <summary>
''' Nexus 的「免 API Key 浏览」：走官网前端自己在用的公开 GraphQL v2 接口。
''' 注意这是内部接口，没有正式文档，字段可能变；下载仍然需要 Key 或走网页。
''' </summary>
Public Module ModNexusGql

    Public Const Endpoint As String = "https://api.nexusmods.com/v2/graphql"
    ' 《Casualties: Unknown》在 N 网的站点域（gameId 运行时解析，解析不到用兜底值）
    Public Const GameDomain As String = "scavprototype"
    Private Const FallbackGameId As Long = 8391
    Private _gameId As Long = 0

    ' ---------------- 查询构造（纯函数，便于自检） ----------------

    ''' <summary>GraphQL 字符串转义。</summary>
    Public Function EscapeText(s As String) As String
        If String.IsNullOrEmpty(s) Then Return ""
        Dim sb As New Text.StringBuilder()
        For Each c As Char In s
            Select Case c
                Case "\"c
                    sb.Append("\\")
                Case """"c
                    sb.Append("\""")
                Case ControlChars.Lf, ControlChars.Cr
                    sb.Append(" ")
                Case Else
                    sb.Append(c)
            End Select
        Next
        Return sb.ToString()
    End Function

    ''' <summary>列表查询：sortField 取 downloads / updatedAt。</summary>
    Public Function BuildModsQuery(keyword As String, sortField As String, count As Integer, offset As Integer) As String
        Dim nameFilter As String = ""
        If Not String.IsNullOrWhiteSpace(keyword) Then
            nameFilter = ", name: [{ value: """ & EscapeText(keyword.Trim()) & """, op: WILDCARD }]"
        End If
        Dim sort As String = "downloads"
        If sortField = "updatedAt" Then sort = "updatedAt"
        If sortField = "endorsements" Then sort = "endorsements"
        Return "{ mods(filter: { gameDomainName: [{ value: """ & GameDomain & """, op: EQUALS }]" & nameFilter & " }, " &
               "sort: [{ " & sort & ": { direction: DESC } }], count: " & Math.Max(1, Math.Min(count, 40)) &
               ", offset: " & Math.Max(0, offset) & ") { totalCount nodes { modId gameId name summary author " &
               "downloads endorsements updatedAt version modCategory { name } } } }"
    End Function

    Public Function BuildFilesQuery(modId As Long, gameId As Long) As String
        Return "{ modFiles(modId: " & modId & ", gameId: " & gameId & ") { fileId name version sizeInBytes category } }"
    End Function

    ' ---------------- 解析（纯函数） ----------------

    Public Function ParseTotal(json As String) As Integer
        Try
            Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
            Dim data As Dictionary(Of String, Object) = GetDict(root, "data")
            Dim mods As Dictionary(Of String, Object) = GetDict(data, "mods")
            Return CInt(ModNexus.GetNumber(mods, "totalCount"))
        Catch ex As Exception
            Return 0
        End Try
    End Function

    Public Function ParseMods(json As String) As List(Of NexusMod)
        Dim list As New List(Of NexusMod)()
        Dim nodes As List(Of Object) = GetNodes(json, "mods")
        If nodes Is Nothing Then Return list
        For Each o As Object In nodes
            Dim n As Dictionary(Of String, Object) = TryCast(o, Dictionary(Of String, Object))
            If n Is Nothing Then Continue For
            Dim m As New NexusMod()
            m.Id = CStr(CLng(ModNexus.GetNumber(n, "modId")))
            m.Name = ModNexus.GetText(n, "name")
            m.Author = ModNexus.GetText(n, "author")
            m.Summary = ModNexus.GetText(n, "summary")
            m.Version = ModNexus.GetText(n, "version")
            m.Downloads = CLng(ModNexus.GetNumber(n, "downloads"))
            m.Endorsements = CInt(ModNexus.GetNumber(n, "endorsements"))
            Dim cat As Dictionary(Of String, Object) = GetDict(n, "modCategory")
            If cat IsNot Nothing Then m.Adult = False
            Dim categoryName As String = If(cat Is Nothing, "", ModNexus.GetText(cat, "name"))
            If categoryName.Length > 0 Then m.FileName = categoryName   ' 借用字段放分类名
            Dim stamp As String = ModNexus.GetText(n, "updatedAt")
            m.UpdatedStamp = IsoToStamp(stamp)
            If m.Name.Length = 0 Then Continue For
            list.Add(m)
        Next
        Return list
    End Function

    Public Function ParseFiles(json As String) As List(Of NexusFileInfo)
        Dim list As New List(Of NexusFileInfo)()
        ' modFiles 直接是数组（不像 mods/games 那样再包一层 nodes）
        Dim nodes As List(Of Object) = GetArray(json, "modFiles")
        If nodes Is Nothing Then Return list
        For Each o As Object In nodes
            Dim n As Dictionary(Of String, Object) = TryCast(o, Dictionary(Of String, Object))
            If n Is Nothing Then Continue For
            Dim f As New NexusFileInfo()
            f.FileId = CStr(CLng(ModNexus.GetNumber(n, "fileId")))
            f.FileName = ModNexus.GetText(n, "name")
            f.ModVersion = ModNexus.GetText(n, "version")
            f.CategoryName = ModNexus.GetText(n, "category")
            Dim size As Double = ModNexus.GetNumber(n, "sizeInBytes")
            f.SizeKb = CLng(Math.Round(size / 1024.0))
            If f.FileName.Length = 0 Then Continue For
            list.Add(f)
        Next
        Return list
    End Function

    ' ---------------- 网络 ----------------

    Public Function PostQuery(query As String) As String
        Dim body As String = "{""query"":""" & EscapeText(query).Replace(ControlChars.CrLf, " ") & """}"
        Using client As New HttpClient()
            client.Timeout = TimeSpan.FromSeconds(20)
            client.DefaultRequestHeaders.UserAgent.ParseAdd(ModBase.UserAgentTag())
            Using content As New StringContent(body, Text.Encoding.UTF8, "application/json")
                Dim resp As HttpResponseMessage = client.PostAsync(Endpoint, content).Result
                Dim text As String = resp.Content.ReadAsStringAsync().Result
                If Not resp.IsSuccessStatusCode Then
                    Throw New NexusException("Nexus 接口返回 HTTP " & CInt(resp.StatusCode) & "：" & Shorten(text, 160), CInt(resp.StatusCode))
                End If
                If text.IndexOf("""errors""") >= 0 AndAlso text.IndexOf("""data""") < 0 Then
                    Throw New NexusException("Nexus 接口报错：" & Shorten(text, 200), 0)
                End If
                Return text
            End Using
        End Using
    End Function

    ''' <summary>拉一页 Nexus 模组（不需要 Key）。</summary>
    Public Function FetchPage(sortIndex As Integer, page As Integer, Optional keyword As String = "") As OnlinePage
        Dim result As New OnlinePage()
        Dim count As Integer = 20
        Dim offset As Integer = (Math.Max(1, page) - 1) * count
        ' 0=下载最多 1=点赞最多 2=最近更新
        Dim sortField As String = "downloads"
        If sortIndex = 1 Then sortField = "endorsements"
        If sortIndex = 2 Then sortField = "updatedAt"
        Dim json As String = PostQuery(BuildModsQuery(keyword, sortField, count, offset))
        Dim mods As List(Of NexusMod) = ParseMods(json)
        result.Total = ParseTotal(json)
        result.Complete = mods.Count < count
        For Each m As NexusMod In mods
            Dim o As New OnlineMod()
            o.Source = OnlineSource.Nexus
            o.Id = m.Id
            o.Name = m.Name
            o.Version = m.Version
            o.Author = m.Author
            o.Summary = m.Summary
            o.Category = If(m.FileName, "")
            o.Downloads = m.Downloads
            o.Likes = m.Endorsements
            o.UpdatedStamp = m.UpdatedStamp
            o.PageUrl = ModNexus.PageUrl(m.Id)
            o.HasFiles = True
            result.Items.Add(o)
        Next
        Return result
    End Function

    ''' <summary>某个模组的文件列表（不需要 Key）。</summary>
    Public Function FetchFiles(modId As String) As List(Of NexusFileInfo)
        Dim mid As Long = 0
        If Not Long.TryParse(If(modId, "").Trim(), mid) Then Return New List(Of NexusFileInfo)()
        Dim json As String = PostQuery(BuildFilesQuery(mid, ResolveGameId()))
        Return ParseFiles(json)
    End Function

    '' <summary>游戏 id（《未知伤亡》在 N 网是 8391，运行时解析）。</summary>
    Public Function GameId() As Long
        Return ResolveGameId()
    End Function

    Private Function ResolveGameId() As Long
        If _gameId > 0 Then Return _gameId
        _gameId = FallbackGameId
        Try
            Dim q As String = "{ games(filter: { domainName: [{ value: """ & GameDomain & """, op: EQUALS }] }, count: 1) { nodes { id } } }"
            Dim nodes As List(Of Object) = GetNodes(PostQuery(q), "games")
            If nodes IsNot Nothing AndAlso nodes.Count > 0 Then
                Dim n As Dictionary(Of String, Object) = TryCast(nodes(0), Dictionary(Of String, Object))
                If n IsNot Nothing Then
                    Dim id As Double = ModNexus.GetNumber(n, "id")
                    If id > 0 Then _gameId = CLng(id)
                End If
            End If
        Catch ex As Exception
            ModBase.LogWarn("解析 Nexus gameId 失败，用兜底值：" & ex.Message)
        End Try
        Return _gameId
    End Function

    ' ---------------- 小工具 ----------------

    Private Function GetDict(d As Dictionary(Of String, Object), key As String) As Dictionary(Of String, Object)
        If d Is Nothing Then Return Nothing
        Dim v As Object = Nothing
        If Not d.TryGetValue(key, v) Then Return Nothing
        Return TryCast(v, Dictionary(Of String, Object))
    End Function

    Private Function GetArray(json As String, container As String) As List(Of Object)
        Try
            Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
            Dim data As Dictionary(Of String, Object) = GetDict(root, "data")
            If data Is Nothing Then Return Nothing
            Dim v As Object = Nothing
            If Not data.TryGetValue(container, v) Then Return Nothing
            Return TryCast(v, List(Of Object))
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    Private Function GetNodes(json As String, container As String) As List(Of Object)
        Try
            Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
            Dim data As Dictionary(Of String, Object) = GetDict(root, "data")
            Dim box As Dictionary(Of String, Object) = GetDict(data, container)
            If box Is Nothing Then Return Nothing
            Dim v As Object = Nothing
            If Not box.TryGetValue("nodes", v) Then Return Nothing
            Return TryCast(v, List(Of Object))
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    Private Function IsoToStamp(iso As String) As Long
        If String.IsNullOrWhiteSpace(iso) Then Return 0
        Dim dt As DateTime
        If DateTime.TryParse(iso, Globalization.CultureInfo.InvariantCulture,
                             Globalization.DateTimeStyles.AdjustToUniversal Or Globalization.DateTimeStyles.AssumeUniversal, dt) Then
            Return dt.ToUniversalTime().Ticks
        End If
        Return 0
    End Function

    Private Function Shorten(s As String, n As Integer) As String
        If String.IsNullOrEmpty(s) Then Return ""
        Return If(s.Length <= n, s, s.Substring(0, n) & "…")
    End Function

    ''' <summary>
    ''' 全量翻页把所有模组过一遍，收集出现的分类（N 网没有分类列表接口）。
    ''' 每页 40 条，最多 maxPages 页，页间稍作停顿避免限流。
    ''' </summary>
    Public Function FetchAllCategories(Optional maxPages As Integer = 25,
                                       Optional progress As Action(Of Integer, Integer) = Nothing) As List(Of String)
        Dim cats As New List(Of String)()
        Dim offset As Integer = 0
        Dim total As Integer = 0
        For pageIdx As Integer = 1 To maxPages
            Dim json As String = PostQuery(BuildModsQuery("", "downloads", 40, offset))
            Dim mods As List(Of NexusMod) = ParseMods(json)
            If pageIdx = 1 Then total = ParseTotal(json)
            For Each m As NexusMod In mods
                Dim cat As String = If(m.FileName, "")
                If cat.Length > 0 AndAlso Not cats.Contains(cat) Then cats.Add(cat)
            Next
            If progress IsNot Nothing Then progress(pageIdx, maxPages)
            If mods.Count = 0 Then Exit For
            offset += 40
            If total > 0 AndAlso offset >= total Then Exit For
            Threading.Thread.Sleep(250)
        Next
        cats.Sort()
        Return cats
    End Function
End Module
