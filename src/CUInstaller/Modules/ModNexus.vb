Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Security.Cryptography
Imports System.Text

Public Enum NexusSort
    Latest = 0
    Trending = 1
    Updated = 2
End Enum

''' <summary>Nexus Mods 上的一个模组（列表接口返回的字段够用了）。</summary>
Public Class NexusMod
    Public Property Id As String = ""
    Public Property Name As String = ""
    Public Property Author As String = ""
    Public Property Summary As String = ""
    Public Property Version As String = ""
    Public Property Endorsements As Integer = 0
    Public Property Downloads As Long = 0
    Public Property PictureUrl As String = ""
    Public Property Adult As Boolean = False
    Public Property UpdatedStamp As Long = 0
    Public Property FileName As String = ""

    Public ReadOnly Property Url As String
        Get
            Return ModNexus.PageUrl(Id)
        End Get
    End Property

    Public ReadOnly Property UpdatedText As String
        Get
            Return ModNexus.StampToText(UpdatedStamp)
        End Get
    End Property
End Class

''' <summary>Nexus 模组下的一个文件。</summary>
Public Class NexusFileInfo
    Public Property FileId As String = ""
    Public Property FileName As String = ""
    Public Property CategoryName As String = ""
    Public Property IsPrimary As Boolean = False
    Public Property SizeKb As Long = 0
    Public Property ModVersion As String = ""
End Class

''' <summary>Nexus API 调用失败（带 HTTP 状态码，便于给人话）。</summary>
Public Class NexusException
    Inherits Exception

    Public Property Status As Integer

    Public Sub New(message As String, status As Integer)
        MyBase.New(message)
        Me.Status = status
    End Sub
End Class

''' <summary>
''' Nexus Mods（N 网）API：只读调用 + 下载，不自动点赞/收藏。
''' 游戏域名固定为 scavprototype（《Casualties Unknown》，原名 Scav Prototype）。
''' </summary>
Public Module ModNexus

    Public Const GameDomain As String = "scavprototype"
    Public Const ApiBase As String = "https://api.nexusmods.com/v1"
    Public Const KeyPageUrl As String = "https://www.nexusmods.com/users/myaccount?tab=api"
    Public Const SiteGameUrl As String = "https://www.nexusmods.com/games/scavprototype"

    Private Const KeyFileName As String = "nexus.key"

    Private _client As HttpClient
    Private ReadOnly _clientLock As New Object()

    ' ---------------- API Key（DPAPI 加密存本机） ----------------

    Private Function KeyFile() As String
        Return Path.Combine(ModBase.DataDir(), KeyFileName)
    End Function

    Public Function HasKey() As Boolean
        Return LoadKey().Length > 0
    End Function

    Public Function LoadKey() As String
        Try
            Dim f As String = KeyFile()
            If Not File.Exists(f) Then Return ""
            Dim raw As Byte() = File.ReadAllBytes(f)
            If raw.Length = 0 Then Return ""
            Dim plain As Byte()
            Try
                plain = ProtectedData.Unprotect(raw, Nothing, DataProtectionScope.CurrentUser)
            Catch ex As Exception
                ' 旧格式 / DPAPI 失效：按普通 UTF-8 读
                plain = raw
            End Try
            Return Encoding.UTF8.GetString(plain).Trim()
        Catch ex As Exception
            ModBase.LogWarn("读取 Nexus API Key 失败：" & ex.Message)
            Return ""
        End Try
    End Function

    Public Sub SaveKey(key As String)
        Dim k As String = If(key, "").Trim()
        If k.Length = 0 Then
            ClearKey()
            Return
        End If
        Dim plain As Byte() = Encoding.UTF8.GetBytes(k)
        Dim data As Byte()
        Try
            data = ProtectedData.Protect(plain, Nothing, DataProtectionScope.CurrentUser)
        Catch ex As Exception
            ModBase.LogWarn("DPAPI 加密失败，改为明文存储：" & ex.Message)
            data = plain
        End Try
        File.WriteAllBytes(KeyFile(), data)
        ModBase.LogInfo("已保存 Nexus API Key（仅存本机）")
    End Sub

    Public Sub ClearKey()
        Try
            Dim f As String = KeyFile()
            If File.Exists(f) Then File.Delete(f)
        Catch ex As Exception
            ModBase.LogWarn("删除 Nexus API Key 失败：" & ex.Message)
        End Try
    End Sub

    ' ---------------- HTTP ----------------

    Private Function Client() As HttpClient
        SyncLock _clientLock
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

    Private Function ApiGet(relativePath As String) As String
        Dim key As String = LoadKey()
        If key.Length = 0 Then Throw New NexusException("还没有填写 Nexus API Key", 0)
        Try
            Using req As New HttpRequestMessage(HttpMethod.Get, ApiBase & relativePath)
                req.Headers.Add("apikey", key)
                req.Headers.Add("Accept", "application/json")
                Using resp As HttpResponseMessage = Client().SendAsync(req).GetAwaiter().GetResult()
                    Dim body As String = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                    If resp.IsSuccessStatusCode Then Return body
                    Throw MakeApiError(CInt(resp.StatusCode), body)
                End Using
            End Using
        Catch ex As NexusException
            Throw
        Catch ex As Exception
            ModBase.LogWarn("Nexus 请求失败 " & relativePath & "：" & ex.ToString())
            Throw New NexusException("连不上 Nexus（检查网络或代理）：" & ex.Message, 0)
        End Try
    End Function

    Private Function MakeApiError(status As Integer, body As String) As NexusException
        Dim server As String = ""
        Try
            Dim d As Dictionary(Of String, Object) = TryCast(ModJson.Parse(body), Dictionary(Of String, Object))
            If d IsNot Nothing Then server = ModNexus.GetText(d, "message")
        Catch ex As Exception
        End Try
        Dim friendly As String
        Select Case status
            Case 401
                friendly = "API Key 无效或已过期：去 Nexus 账号页重新生成一个"
            Case 403
                friendly = "Nexus 拒绝了这个请求（免费账号不能直连下载，或这个文件需要 Premium）"
            Case 404
                friendly = "Nexus 上找不到这个内容（可能已被作者删除）"
            Case 429
                friendly = "请求太频繁：Nexus 有频率限制，等一会儿再试"
            Case 500, 502, 503, 504
                friendly = "Nexus 服务器出问题了，稍后再试"
            Case Else
                friendly = "Nexus 返回了 HTTP " & status
        End Select
        If server.Length > 0 Then friendly &= vbCrLf & "（Nexus 原话：" & server & "）"
        Return New NexusException(friendly, status)
    End Function

    ' ---------------- 列表 / 文件 / 下载 ----------------

    Public Function SortPath(sort As NexusSort) As String
        Select Case sort
            Case NexusSort.Trending
                Return "/games/" & GameDomain & "/mods/trending.json"
            Case NexusSort.Updated
                Return "/games/" & GameDomain & "/mods/updated.json"
            Case Else
                Return "/games/" & GameDomain & "/mods/latest_added.json"
        End Select
    End Function

    Public Function FetchMods(sort As NexusSort) As List(Of NexusMod)
        Return ParseModList(ApiGet(SortPath(sort)))
    End Function

    Public Function FetchFiles(modId As String) As List(Of NexusFileInfo)
        Return ParseFileList(ApiGet("/games/" & GameDomain & "/mods/" & modId & "/files.json"))
    End Function

    ''' <summary>拿直链（Premium 账号才行；免费账号会抛 403）。</summary>
    Public Function GetDownloadUrl(modId As String, fileId As String) As String
        Return ParseDownloadLink(ApiGet("/games/" & GameDomain & "/mods/" & modId & "/files/" & fileId & "/download_link.json"))
    End Function

    Public Function DownloadTo(url As String, targetPath As String, progress As Action(Of Long, Long)) As Long
        Try
            Using req As New HttpRequestMessage(HttpMethod.Get, url)
                Using resp As HttpResponseMessage = Client().SendAsync(req, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult()
                    If Not resp.IsSuccessStatusCode Then
                        Throw New NexusException("下载失败：HTTP " & CInt(resp.StatusCode) & "（链接可能已过期，重试一次）", CInt(resp.StatusCode))
                    End If
                    Dim total As Long = If(resp.Content.Headers.ContentLength.HasValue, resp.Content.Headers.ContentLength.Value, 0L)
                    Dim parent As String = Path.GetDirectoryName(targetPath)
                    If Not String.IsNullOrEmpty(parent) Then Directory.CreateDirectory(parent)
                    Using src2 As Stream = resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
                        Using dst As New FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None)
                            Dim buf(65535) As Byte
                            Dim done As Long = 0
                            Dim n As Integer = src2.Read(buf, 0, buf.Length)
                            While n > 0
                                dst.Write(buf, 0, n)
                                done += n
                                If progress IsNot Nothing Then progress(done, total)
                                n = src2.Read(buf, 0, buf.Length)
                            End While
                            Return done
                        End Using
                    End Using
                End Using
            End Using
        Catch ex As NexusException
            Throw
        Catch ex As Exception
            ModBase.LogWarn("下载失败：" & ex.ToString())
            Throw New NexusException("下载中断：" & ex.Message, 0)
        End Try
    End Function

    ' ---------------- 纯解析（自检可直接测） ----------------

    Public Function ParseModList(json As String) As List(Of NexusMod)
        Dim list As New List(Of NexusMod)()
        Dim arr As List(Of Object) = TryCast(ModJson.Parse(json), List(Of Object))
        If arr Is Nothing Then Return list
        For Each item As Object In arr
            Dim d As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
            If d Is Nothing Then Continue For
            Dim m As New NexusMod()
            m.Id = GetText(d, "mod_id")
            If m.Id.Length = 0 Then Continue For
            m.Name = GetText(d, "name")
            m.Author = GetText(d, "author")
            m.Summary = GetText(d, "summary")
            m.Version = GetText(d, "version")
            m.Endorsements = CInt(GetNumber(d, "endorsement_count"))
            m.Downloads = CLng(GetNumber(d, "mod_downloads"))
            m.PictureUrl = GetText(d, "picture_url")
            m.Adult = GetBool(d, "contains_adult_content")
            Dim stamp As Long = CLng(GetNumber(d, "latest_file_update"))
            If stamp = 0 Then stamp = CLng(GetNumber(d, "updated_timestamp"))
            m.UpdatedStamp = stamp
            m.FileName = GetText(d, "file_name")
            If m.Name.Length = 0 Then m.Name = "（未命名模组 " & m.Id & "）"
            list.Add(m)
        Next
        Return list
    End Function

    Public Function ParseFileList(json As String) As List(Of NexusFileInfo)
        Dim result As New List(Of NexusFileInfo)()
        Dim root As Dictionary(Of String, Object) = TryCast(ModJson.Parse(json), Dictionary(Of String, Object))
        If root Is Nothing Then Return result
        Dim arr As List(Of Object) = Nothing
        Dim filesObj As Object = Nothing
        If root.TryGetValue("files", filesObj) Then arr = TryCast(filesObj, List(Of Object))
        If arr Is Nothing Then Return result
        For Each item As Object In arr
            Dim d As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
            If d Is Nothing Then Continue For
            Dim f As New NexusFileInfo()
            f.FileId = GetText(d, "file_id")
            f.FileName = GetText(d, "file_name")
            f.CategoryName = GetText(d, "category_name")
            f.IsPrimary = GetBool(d, "is_primary")
            f.SizeKb = CLng(GetNumber(d, "size"))
            f.ModVersion = GetText(d, "mod_version")
            If f.FileId.Length > 0 AndAlso f.FileName.Length > 0 Then result.Add(f)
        Next
        Return result
    End Function

    Public Function ParseDownloadLink(json As String) As String
        Dim arr As List(Of Object) = TryCast(ModJson.Parse(json), List(Of Object))
        If arr Is Nothing OrElse arr.Count = 0 Then Throw New NexusException("Nexus 没有返回下载直链（可能这个文件只允许网页下载）", 0)
        For Each item As Object In arr
            Dim d As Dictionary(Of String, Object) = TryCast(item, Dictionary(Of String, Object))
            If d Is Nothing Then Continue For
            Dim uri As String = GetText(d, "URI")
            If uri.Length > 0 Then Return uri
        Next
        Throw New NexusException("Nexus 没有返回下载直链（可能这个文件只允许网页下载）", 0)
    End Function

    ''' <summary>挑一个最该下的文件：主文件优先，其次 MAIN，最后第一个。</summary>
    Public Function PickDownloadFile(files As List(Of NexusFileInfo)) As NexusFileInfo
        If files Is Nothing OrElse files.Count = 0 Then Return Nothing
        For Each f As NexusFileInfo In files
            If f.IsPrimary Then Return f
        Next
        For Each f As NexusFileInfo In files
            If f.CategoryName.Equals("MAIN", StringComparison.OrdinalIgnoreCase) Then Return f
        Next
        Return files(0)
    End Function

    ' ---------------- 杂项 ----------------

    Public Function PageUrl(modId As String) As String
        If String.IsNullOrEmpty(modId) Then Return SiteGameUrl
        Return "https://www.nexusmods.com/" & GameDomain & "/mods/" & modId
    End Function

    Public Function StampToText(stamp As Long) As String
        If stamp <= 0 Then Return ""
        Try
            Return DateTimeOffset.FromUnixTimeSeconds(stamp).ToLocalTime().ToString("yyyy-MM-dd")
        Catch ex As Exception
            Return ""
        End Try
    End Function

    Public Function GetText(d As Dictionary(Of String, Object), key As String) As String
        If d Is Nothing Then Return ""
        Dim v As Object = Nothing
        If Not d.TryGetValue(key, v) Then Return ""
        If v Is Nothing Then Return ""
        Return Convert.ToString(v).Trim()
    End Function

    Public Function GetNumber(d As Dictionary(Of String, Object), key As String) As Double
        If d Is Nothing Then Return 0
        Dim v As Object = Nothing
        If Not d.TryGetValue(key, v) Then Return 0
        If v Is Nothing Then Return 0
        Dim n As Double
        If Double.TryParse(Convert.ToString(v), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, n) Then Return n
        Return 0
    End Function

    Public Function GetBool(d As Dictionary(Of String, Object), key As String) As Boolean
        If d Is Nothing Then Return False
        Dim v As Object = Nothing
        If Not d.TryGetValue(key, v) Then Return False
        If v Is Nothing Then Return False
        If TypeOf v Is Boolean Then Return CBool(v)
        Dim s As String = Convert.ToString(v).Trim().ToLowerInvariant()
        Return s = "true" OrElse s = "1" OrElse s = "yes"
    End Function

End Module