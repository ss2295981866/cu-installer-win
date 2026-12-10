Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions

''' <summary>
''' 读游戏自带的语言表（CasualtiesUnknown_Data\Lang\*.json），用于把 id 变成中文名。
''' 只读、懒加载、全容错：解析不出来就返回 id 本身。
''' </summary>
Public Module ModGameText

    Private _table As Dictionary(Of String, String) = Nothing
    Private _loadedFor As String = ""

    ''' <summary>取一条文本；找不到就返回 fallback（默认原 id）。</summary>
    Public Function LangText(id As String, Optional fallback As String = "") As String
        If String.IsNullOrEmpty(id) Then Return fallback
        Dim t As Dictionary(Of String, String) = Table()
        If t IsNot Nothing AndAlso t.ContainsKey(id) Then Return t(id)
        Return If(fallback.Length > 0, fallback, id)
    End Function

    Private Function Table() As Dictionary(Of String, String)
        Try
            Dim g As GameInfo = ModMain.Game
            If g Is Nothing OrElse Not g.HasDir Then Return Nothing
            Dim langDir As String = g.LangDir
            If _table IsNot Nothing AndAlso _loadedFor = langDir Then Return _table
            _table = New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
            _loadedFor = langDir
            If Not Directory.Exists(langDir) Then Return _table
            ' 优先简体中文，其次英文
            Dim order As New List(Of String)()
            For Each name As String In New String() {"zh-CN.json", "EN.json"}
                Dim p As String = Path.Combine(langDir, name)
                If File.Exists(p) Then order.Add(p)
            Next
            If order.Count = 0 Then Return _table
            For Each p As String In order
                Try
                    Dim txt As String = File.ReadAllText(p, Encoding.UTF8)
                    For Each m As Match In Regex.Matches(txt, """([A-Za-z0-9_\.\-]+)""\s*:\s*""((?:[^""\\]|\\.)*)""")
                        Dim key As String = m.Groups(1).Value
                        If Not _table.ContainsKey(key) Then
                            _table(key) = Unescape(m.Groups(2).Value)
                        End If
                    Next
                Catch ex As Exception
                    ModBase.LogWarn("读语言表失败：" & Path.GetFileName(p) & " — " & ex.Message)
                End Try
            Next
            Return _table
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    Private Function Unescape(s As String) As String
        If String.IsNullOrEmpty(s) Then Return ""
        Return s.Replace("\n", " ").Replace("\r", "").Replace("\""", """").Replace("\\", "\")
    End Function

    ''' <summary>清空缓存（换游戏目录后调用）。</summary>
    Public Sub Reset()
        _table = Nothing
        _loadedFor = ""
    End Sub
End Module
