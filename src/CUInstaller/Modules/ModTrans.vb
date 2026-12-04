Imports System.IO
Imports System.Net
Imports System.Security.Cryptography
Imports System.Text
Imports System.Web.Script.Serialization

''' <summary>
''' 模组翻译：支持任意 OpenAI 兼容接口与百度翻译，结果缓存到本地。
''' </summary>
Public Module ModTrans
    Private ReadOnly _cache As New Dictionary(Of String, String)()
    Private ReadOnly _cacheLock As New Object()
    Private _cacheLoaded As Boolean = False

    Public Function CachePath() As String
        Return Path.Combine(ModBase.DataDir(), "trans-cache.ini")
    End Function

    Public Function Enabled() As Boolean
        Dim c As ModConfig = ModConfig.Load()
        If c.TransProvider = "off" Then Return False
        If c.TransProvider = "free" Then Return True
        If c.TransProvider = "baidu" Then Return c.BaiduAppId.Length > 0 AndAlso c.BaiduSecret.Length > 0
        Return c.TransKey.Length > 0 AndAlso c.TransBase.Length > 0
    End Function

    Private Sub EnsureCache()
        If _cacheLoaded Then Return
        _cacheLoaded = True
        Try
            If File.Exists(CachePath()) Then
                For Each line As String In File.ReadAllLines(CachePath(), Encoding.UTF8)
                    Dim p As Integer = line.IndexOf("|"c)
                    If p > 0 Then _cache(line.Substring(0, p)) = line.Substring(p + 1)
                Next
            End If
        Catch ex As Exception
            ModBase.LogWarn("读取翻译缓存失败：" & ex.Message)
        End Try
    End Sub

    Private Function CacheKey(text As String) As String
        Using sha As SHA1 = SHA1.Create()
            Dim bytes As Byte() = sha.ComputeHash(Encoding.UTF8.GetBytes(text))
            Dim sb As New StringBuilder()
            For Each b As Byte In bytes
                sb.Append(b.ToString("x2"))
            Next
            Return sb.ToString()
        End Using
    End Function

    Private Sub SaveCache(key As String, value As String)
        Try
            SyncLock _cacheLock
                File.AppendAllText(CachePath(), key & "|" & value.Replace(vbCrLf, " ").Replace(vbLf, " ").Replace(vbCr, " ") & vbLf, Encoding.UTF8)
            End SyncLock
        Catch ex As Exception
        End Try
    End Sub

    ''' <summary>翻译一段文本（带缓存）；失败抛异常，由调用方提示。</summary>
    Public Function Translate(text As String) As String
        If String.IsNullOrWhiteSpace(text) Then Return ""
        EnsureCache()
        Dim key As String = CacheKey(text)
        SyncLock _cacheLock
            If _cache.ContainsKey(key) Then Return _cache(key)
        End SyncLock

        Dim c As ModConfig = ModConfig.Load()
        Dim result As String = ""
        If c.TransProvider = "free" Then
            result = TranslateFree(text)
        ElseIf c.TransProvider = "baidu" Then
            result = TranslateBaidu(c, text)
        Else
            result = TranslateOpenAi(c, text)
        End If
        If result.Length > 0 Then
            SyncLock _cacheLock
                _cache(key) = result
            End SyncLock
            SaveCache(key, result)
        End If
        Return result
    End Function

    Private Function TranslateOpenAi(c As ModConfig, text As String) As String
        Dim payload As New Dictionary(Of Object, Object)()
        payload("model") = c.TransModel
        payload("temperature") = 0.2
        Dim msgs As New List(Of Object)()
        msgs.Add(New Dictionary(Of Object, Object)() From {{"role", "system"}, {"content", "你是游戏模组介绍的中译英→中译者。把用户给的文本翻译成简体中文，保留专有名词和数字，只输出译文，不要解释。"}})
        msgs.Add(New Dictionary(Of Object, Object)() From {{"role", "user"}, {"content", text}})
        payload("messages") = msgs
        Dim body As String = New JavaScriptSerializer().Serialize(payload)

        Dim wc As New WebClient()
        wc.Encoding = Encoding.UTF8
        wc.Headers("Content-Type") = "application/json"
        wc.Headers("Authorization") = "Bearer " & c.TransKey
        Dim resp As String = wc.UploadString(c.TransBase, "POST", body)
        Dim obj As Object = New JavaScriptSerializer().DeserializeObject(resp)
        Dim root As Dictionary(Of String, Object) = CType(obj, Dictionary(Of String, Object))
        Dim choices As ArrayList = CType(root("choices"), ArrayList)
        Dim first As Dictionary(Of String, Object) = CType(choices(0), Dictionary(Of String, Object))
        Dim msg As Dictionary(Of String, Object) = CType(first("message"), Dictionary(Of String, Object))
        Return Convert.ToString(msg("content")).Trim()
    End Function

    Private Function TranslateBaidu(c As ModConfig, text As String) As String
        Dim salt As String = DateTime.Now.Ticks.ToString()
        Dim sign As String = Md5Hex(c.BaiduAppId & text & salt & c.BaiduSecret)
        Dim q As String = "appid=" & c.BaiduAppId & "&q=" & Uri.EscapeDataString(text) & "&from=auto&to=zh&salt=" & salt & "&sign=" & sign
        Dim wc As New WebClient()
        wc.Encoding = Encoding.UTF8
        Dim resp As String = wc.DownloadString("https://fanyi-api.baidu.com/api/trans/vip/translate?" & q)
        Dim root As Dictionary(Of String, Object) = CType(New JavaScriptSerializer().DeserializeObject(resp), Dictionary(Of String, Object))
        If root.ContainsKey("trans_result") Then
            Dim arr As ArrayList = CType(root("trans_result"), ArrayList)
            Dim sb As New StringBuilder()
            For Each it As Object In arr
                Dim d As Dictionary(Of String, Object) = CType(it, Dictionary(Of String, Object))
                If sb.Length > 0 Then sb.Append(vbLf)
                sb.Append(Convert.ToString(d("dst")))
            Next
            Return sb.ToString().Trim()
        End If
        Return ""
    End Function

    Public Function Md5Hex(s As String) As String
        Using md5 As MD5 = MD5.Create()
            Dim bytes As Byte() = md5.ComputeHash(Encoding.UTF8.GetBytes(s))
            Dim sb As New StringBuilder()
            For Each b As Byte In bytes
                sb.Append(b.ToString("x2"))
            Next
            Return sb.ToString()
        End Using
    End Function

    ''' <summary>免 Key 免费翻译（MyMemory）：长文本按句切块。</summary>
    Public Function TranslateFree(text As String) As String
        Dim sb As New StringBuilder()
        For Each part As String In SplitForFree(text)
            Dim r As String = TranslateFreeOne(part)
            If sb.Length > 0 AndAlso r.Length > 0 Then sb.Append(" ")
            sb.Append(r)
        Next
        Return sb.ToString().Trim()
    End Function

    Private Function SplitForFree(text As String) As List(Of String)
        Dim list As New List(Of String)()
        Dim rest As String = text.Trim()
        While rest.Length > 450
            Dim cut As Integer = -1
            For Each sep As Char In New Char() {"."c, "!"c, "?"c, ";"c, ControlChars.Lf}
                Dim p As Integer = rest.LastIndexOf(sep, 450)
                If p > cut Then cut = p
            Next
            If cut < 100 Then cut = 450
            list.Add(rest.Substring(0, cut + 1).Trim())
            rest = rest.Substring(cut + 1).Trim()
        End While
        If rest.Length > 0 Then list.Add(rest)
        Return list
    End Function

    Private Function TranslateFreeOne(text As String) As String
        Dim url As String = "https://api.mymemory.translated.net/get?q=" & Uri.EscapeDataString(text) & "&langpair=en|zh-CN&de=cuinstaller@example.com"
        Dim wc As New WebClient()
        wc.Encoding = Encoding.UTF8
        wc.Headers("User-Agent") = "CUInstaller/1.3"
        Dim resp As String = wc.DownloadString(url)
        Dim root As Dictionary(Of String, Object) = CType(New JavaScriptSerializer().DeserializeObject(resp), Dictionary(Of String, Object))
        If root.ContainsKey("responseData") Then
            Dim d As Dictionary(Of String, Object) = CType(root("responseData"), Dictionary(Of String, Object))
            Dim txt As String = Convert.ToString(d("translatedText"))
            If txt IsNot Nothing AndAlso txt.Length > 0 AndAlso txt.IndexOf("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase) < 0 Then
                Return txt.Trim()
            End If
        End If
        Return ""
    End Function
End Module