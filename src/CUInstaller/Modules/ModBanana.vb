Imports System.IO
Imports System.Net
Imports System.Net.Http

''' <summary>GameBanana 上的一个模组。</summary>
Public Class BananaMod
    Public Property Id As String = ""
    Public Property Name As String = ""
    Public Property Version As String = ""
    Public Property Author As String = ""
    Public Property Category As String = ""
    Public Property Views As Long = 0
    Public Property Likes As Long = 0
    Public Property DateStamp As Long = 0
    Public Property HasFiles As Boolean = True
    Public Property ImageUrl As String = ""
    Public Property PageUrl As String = ""

    Public ReadOnly Property UpdatedText As String
        Get
            Return ModNexus.StampToText(DateStamp)
        End Get
    End Property
End Class

''' <summary>一页模组数据（带总数与是否还有下一页）。</summary>
    Public Class BananaPage
        Public Property Items As New List(Of BananaMod)()
        Public Property Total As Integer = 0
        Public Property Complete As Boolean = True
        Public Property Page As Integer = 1
    End Class

''' <summary>GameBanana 模组下的一个文件。</summary>
Public Class BananaFile
    Public Property FileId As String = ""
    Public Property FileName As String = ""
    Public Property SizeBytes As Long = 0
    Public Property DownloadUrl As String = ""
    Public Property Md5 As String = ""
    ''' <summary>GameBanana 自己的扫描结论（_sAvState / _sAvResult），可以直接展示给用户。</summary>
    Public Property AvState As String = ""
    Public Property AvResult As String = ""
    Public Property DownloadCount As Long = 0
End Class

Public Class BananaException
    Inherits Exception

    Public Property Status As Integer

    Public Sub New(message As String, status As Integer)
        MyBase.New(message)
        Me.Status = status
    End Sub
End Class

''' <summary>
''' GameBanana（免账号、直连下载）：
''' 游戏页 https://gamebanana.com/games/24260 ——《Casualties: Unknown》。
''' 只读公开接口，不需要 Key，不代替用户点赞/收藏。
''' </summary>
Public Module ModBanana

    Public Const GameId As Integer = 24260
    Public Const GameName As String = "Casualties: Unknown"
    Public Const GameUrl As String = "https://gamebanana.com/games/24260"
    Public Const ApiBase As String = "https://gamebanana.com/apiv11"

    Private _client As HttpClient
    Private ReadOnly _lock As New Object()

    ''' <summary>给下载复用（GameBanana 的文件走 302 跳 CDN，用同一个客户端即可）。</summary>
    Public Function DownloadClient() As HttpClient
        Return Client()
    End Function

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
                _client.DefaultRequestHeaders.UserAgent.ParseAdd(ModBase.UserAgentTag())
            End If
            Return _client
        End SyncLock
    End Function

    Public Function SortQuery(sortIndex As Integer) As String
        Select Case sortIndex
            Case 1
                Return "&_sSort=default"
            Case 2
                Return "&_sSort=updated"
            Case Else
                Return "&_sSort=new"
        End Select
    End Function

    Public Function FetchMods(sortIndex As Integer, page As Integer) As BananaPage
        If page < 1 Then page = 1
        Dim url As String = ApiBase & "/Game/" & GameId & "/Subfeed?_nPage=" & page & SortQuery(sortIndex)
        Return ParseModPage(HttpGet(url), page)
    End Function

    ''' <summary>站内搜索（只搜本游戏的模组；关键词至少 2 个字符）。</summary>
    Public Function SearchMods(keyword As String, page As Integer) As BananaPage
        Dim kw As String = If(keyword, "").Trim()
        If kw.Length < 2 Then Throw New BananaException("搜索关键词至少 2 个字符", 0)
        If page < 1 Then page = 1
        Dim url As String = ApiBase & "/Util/Search/Results?_sSearchString=" & Uri.EscapeDataString(kw) &
                            "&_sModelName=Mod&_idGameRow=" & GameId & "&_nPage=" & page & "&_nPerpage=50"
        Return ParseModPage(HttpGet(url), page)
    End Function

    ''' <summary>解析带 _aMetadata 的列表响应。</summary>
    Public Function ParseModPage(json As String, page As Integer) As BananaPage
        Dim result As New BananaPage()
        result.Page = page
        result.Items = ParseModList(json)
        Try
            Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
            If root IsNot Nothing Then
                Dim meta As Dictionary(Of String, Object) = Nothing
                Dim metaObj As Object = Nothing
                If root.TryGetValue("_aMetadata", metaObj) Then meta = TryCast(metaObj, Dictionary(Of String, Object))
                If meta IsNot Nothing Then
                    result.Total = CInt(ModNexus.GetNumber(meta, "_nRecordCount"))
                    result.Complete = ModNexus.GetBool(meta, "_bIsComplete")
                End If
            End If
        Catch ex As Exception
            ModBase.LogWarn("解析分页信息失败：" & ex.Message)
        End Try
        If result.Total = 0 Then result.Total = result.Items.Count
        ' 兜底：拿到的比总数少、又没有下一页标记，也不要误判成「已完」
        If result.Items.Count = 0 Then result.Complete = True
        Return result
    End Function

    Public Function FetchFiles(modId As String) As List(Of BananaFile)
        Dim url As String = ApiBase & "/Mod/" & modId & "/ProfilePage"
        Return ParseFiles(HttpGet(url))
    End Function

    Public Function HttpGet(url As String) As String
        Try
            Using req As New HttpRequestMessage(HttpMethod.Get, url)
                req.Headers.Add("Accept", "application/json")
                Using resp As HttpResponseMessage = Client().SendAsync(req).GetAwaiter().GetResult()
                    Dim body As String = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                    If resp.IsSuccessStatusCode Then Return body
                    Dim friendly As String
                    Select Case CInt(resp.StatusCode)
                        Case 403
                            friendly = "GameBanana 拒绝了请求（可能需要人机验证，稍后再试）"
                        Case 404
                            friendly = "GameBanana 上找不到这个内容（可能已被删除）"
                        Case 429
                            friendly = "请求太频繁：等一会儿再试"
                        Case Else
                            friendly = "GameBanana 返回了 HTTP " & CInt(resp.StatusCode)
                    End Select
                    Throw New BananaException(friendly, CInt(resp.StatusCode))
                End Using
            End Using
        Catch ex As BananaException
            Throw
        Catch ex As Exception
            ModBase.LogWarn("GameBanana 请求失败：" & ex.ToString())
            Throw New BananaException("连不上 GameBanana：" & ex.Message, 0)
        End Try
    End Function

    ' ---------------- 纯解析 ----------------

    Public Function ParseModList(json As String) As List(Of BananaMod)
        Dim list As New List(Of BananaMod)()
        Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
        If root Is Nothing Then Return list
        Dim records As List(Of Object) = Nothing
        Dim obj As Object = Nothing
        If root.TryGetValue("_aRecords", obj) Then records = TryCast(obj, List(Of Object))
        If records Is Nothing Then Return list

        For Each item As Object In records
            Dim d As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
            If d Is Nothing Then Continue For
            ' 只要模组（也兼容整合包/贴图等 submit 类型）
            Dim name As String = ModNexus.GetText(d, "_sName")
            If name.Length = 0 Then Continue For
            Dim m As New BananaMod()
            m.Id = ModNexus.GetText(d, "_idRow")
            m.Name = name
            m.Version = ModNexus.GetText(d, "_sVersion")
            m.PageUrl = ModNexus.GetText(d, "_sProfileUrl")
            Dim submitter As Dictionary(Of String, Object) = Nothing
            Dim subObj As Object = Nothing
            If d.TryGetValue("_aSubmitter", subObj) Then submitter = TryCast(subObj, Dictionary(Of String, Object))
            If submitter IsNot Nothing Then m.Author = ModNexus.GetText(submitter, "_sName")
            Dim cat As Dictionary(Of String, Object) = Nothing
            Dim catObj As Object = Nothing
            If d.TryGetValue("_aRootCategory", catObj) Then cat = TryCast(catObj, Dictionary(Of String, Object))
            If cat IsNot Nothing Then m.Category = ModNexus.GetText(cat, "_sName")
            m.Views = CLng(ModNexus.GetNumber(d, "_nViewCount"))
            m.Likes = CLng(ModNexus.GetNumber(d, "_nLikeCount"))
            m.HasFiles = ModNexus.GetBool(d, "_bHasFiles")
            Dim stamp As Long = CLng(ModNexus.GetNumber(d, "_tsDateUpdated"))
            If stamp = 0 Then stamp = CLng(ModNexus.GetNumber(d, "_tsDateAdded"))
            m.DateStamp = stamp
            m.ImageUrl = FirstImageUrl(d)
            list.Add(m)
        Next
        Return list
    End Function

    Public Function ParseFiles(json As String) As List(Of BananaFile)
        Dim list As New List(Of BananaFile)()
        Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
        If root Is Nothing Then Return list
        Dim arr As List(Of Object) = Nothing
        Dim obj As Object = Nothing
        If root.TryGetValue("_aFiles", obj) Then arr = TryCast(obj, List(Of Object))
        If arr Is Nothing Then Return list
        For Each item As Object In arr
            Dim d As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
            If d Is Nothing Then Continue For
            Dim f As New BananaFile()
            f.FileId = ModNexus.GetText(d, "_idRow")
            f.FileName = ModNexus.GetText(d, "_sFile")
            f.SizeBytes = CLng(ModNexus.GetNumber(d, "_nFilesize"))
            f.DownloadUrl = ModNexus.GetText(d, "_sDownloadUrl")
            f.Md5 = ModNexus.GetText(d, "_sMd5Checksum")
            f.AvState = ModNexus.GetText(d, "_sAvState")
            f.AvResult = ModNexus.GetText(d, "_sAvResult")
            f.DownloadCount = CLng(ModNexus.GetNumber(d, "_nDownloadCount"))
            If f.DownloadUrl.Length = 0 Then Continue For
            If f.FileName.Length = 0 Then f.FileName = "文件" & f.FileId
            list.Add(f)
        Next
        Return list
    End Function

    Private Function FirstImageUrl(d As Dictionary(Of String, Object)) As String
        Try
            Dim media As Dictionary(Of String, Object) = Nothing
            Dim mediaObj As Object = Nothing
            If Not d.TryGetValue("_aPreviewMedia", mediaObj) Then Return ""
            media = TryCast(mediaObj, Dictionary(Of String, Object))
            If media Is Nothing Then Return ""
            Dim imgs As List(Of Object) = Nothing
            Dim imgsObj As Object = Nothing
            If Not media.TryGetValue("_aImages", imgsObj) Then Return ""
            imgs = TryCast(imgsObj, List(Of Object))
            If imgs Is Nothing Then Return ""
            For Each item As Object In imgs
                Dim img As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
                If img Is Nothing Then Continue For
                Dim baseUrl As String = ModNexus.GetText(img, "_sBaseUrl")
                Dim file As String = ModNexus.GetText(img, "_sFile")
                If baseUrl.Length > 0 AndAlso file.Length > 0 Then Return baseUrl & "/" & file
                Dim direct As String = ModNexus.GetText(img, "_sUrl")
                If direct.Length > 0 Then Return direct
            Next
        Catch ex As Exception
        End Try
        Return ""
    End Function

    Public Function PickDownloadFile(files As List(Of BananaFile)) As BananaFile
        If files Is Nothing OrElse files.Count = 0 Then Return Nothing
        Return files(0)
    End Function

End Module