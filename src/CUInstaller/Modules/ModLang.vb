Imports System.IO

''' <summary>一个语言包 json。</summary>
Public Class LangPack
    Public Property Name As String = ""
    Public Property FullPath As String = ""
    Public Property EntryCount As Integer = 0
    Public Property Valid As Boolean = False
    Public Property Reason As String = ""
    Public Property SizeBytes As Long = 0
    Public Property Modified As DateTime = DateTime.MinValue
    Public Property InUse As Boolean = False
    Public Property BaseName As String = ""
End Class

''' <summary>语言包：CasualtiesUnknown_Data\Lang\*.json。</summary>
Public Module ModLang

    Public Function Scan(game As GameInfo) As List(Of LangPack)
        Dim list As New List(Of LangPack)()
        If game Is Nothing OrElse Not game.HasDir Then Return list
        Dim dir As String = game.LangDir
        If Not Directory.Exists(dir) Then Return list
        Try
            For Each f As String In Directory.GetFiles(dir, "*.json")
                Dim p As New LangPack()
                p.Name = Path.GetFileName(f)
                p.FullPath = f
                Try
                    Dim fi As New FileInfo(f)
                    p.SizeBytes = fi.Length
                    p.Modified = fi.LastWriteTime
                Catch ex As Exception
                End Try
                p.BaseName = Path.GetFileNameWithoutExtension(p.Name)
                Dim count As Integer = 0
                Dim reason As String = ""
                Try
                    Dim txt As String = File.ReadAllText(f, System.Text.Encoding.UTF8)
                    p.Valid = ModJson.Validate(txt, count, reason)
                    p.EntryCount = count
                    p.Reason = reason
                Catch ex As Exception
                    p.Valid = False
                    p.Reason = "读取失败：" & ModBase.FriendlyException(ex)
                End Try
                list.Add(p)
            Next
        Catch ex As Exception
            ModBase.LogWarn("扫描语言包失败：" & ex.Message)
        End Try
        list.Sort(Function(x As LangPack, y As LangPack) As Integer
                      Return String.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase)
                  End Function)
        Return list
    End Function

    ''' <summary>导入前先校验 JSON，再复制进 Lang。</summary>
    Public Function Import(game As GameInfo, sourceFiles As IEnumerable(Of String), ByRef errors As List(Of String)) As Integer
        errors = New List(Of String)()
        If game Is Nothing OrElse Not game.HasDir Then Throw New InvalidOperationException("请先选择游戏目录。")
        Directory.CreateDirectory(game.LangDir)
        Dim ok As Integer = 0
        For Each f As String In sourceFiles
            If String.IsNullOrEmpty(f) Then Continue For
            Try
                If Not File.Exists(f) Then Continue For
                Dim txt As String = File.ReadAllText(f, System.Text.Encoding.UTF8)
                Dim count As Integer = 0
                Dim reason As String = ""
                If Not ModJson.Validate(txt, count, reason) Then
                    errors.Add(Path.GetFileName(f) & "：" & reason)
                    Continue For
                End If
                Dim target As String = Path.Combine(game.LangDir, Path.GetFileName(f))
                If File.Exists(target) Then
                    Dim baseName As String = Path.GetFileNameWithoutExtension(f)
                    For i As Integer = 2 To 999
                        target = Path.Combine(game.LangDir, baseName & " (" & i & ").json")
                        If Not File.Exists(target) Then Exit For
                    Next
                End If
                File.Copy(f, target, False)
                ok += 1
                ModBase.LogInfo("导入语言包：" & Path.GetFileName(target) & "（" & count & " 条）")
            Catch ex As Exception
                errors.Add(Path.GetFileName(f) & "：" & ModBase.FriendlyException(ex))
            End Try
        Next
        Return ok
    End Function

    Public Sub Delete(pack As LangPack)
        If pack Is Nothing Then Return
        If File.Exists(pack.FullPath) Then File.Delete(pack.FullPath)
        ModBase.LogInfo("删除语言包：" & pack.Name)
    End Sub

End Module
