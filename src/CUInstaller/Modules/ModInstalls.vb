Imports System.IO

''' <summary>装过的一个模组（用来做「检查更新」）。</summary>
Public Class ModInstallRef
    Public Property Id As String = ""
    Public Property Source As String = "community"
    Public Property Name As String = ""
    Public Property Version As String = ""
    Public Property Sha256 As String = ""
    ''' <summary>dll / folder</summary>
    Public Property Kind As String = "dll"
    ''' <summary>安装到的目录（绝对路径）。</summary>
    Public Property Target As String = ""
    Public Property InstalledAt As String = ""
    ''' <summary>用户主动「跳过此版本」时记下的版本号。</summary>
    Public Property SkipVersion As String = ""
End Class

''' <summary>
''' 安装台账：记下「这个模组是从哪条索引记录装的、装的哪个版本、哈希多少」。
''' 存成制表符分隔的文本，方便人工查看和迁移（不写 JSON 是为了减少依赖）。
''' </summary>
Public Module ModInstalls

    Public Function LedgerPath() As String
        Return Path.Combine(ModBase.DataDir(), "installs.txt")
    End Function

    Private Function Clean(value As String) As String
        If value Is Nothing Then Return ""
        Return value.Replace(vbTab, " ").Replace(vbCr, " ").Replace(vbLf, " ").Trim()
    End Function

    Public Function Load() As List(Of ModInstallRef)
        Dim list As New List(Of ModInstallRef)()
        Try
            If Not File.Exists(LedgerPath()) Then Return list
            For Each line As String In File.ReadAllLines(LedgerPath(), Text.Encoding.UTF8)
                If String.IsNullOrWhiteSpace(line) OrElse line.StartsWith("#") Then Continue For
                Dim parts As String() = line.Split(ChrW(9))
                If parts.Length < 6 Then Continue For
                Dim r As New ModInstallRef()
                r.Id = parts(0).Trim()
                r.Source = parts(1).Trim()
                r.Name = parts(2).Trim()
                r.Version = parts(3).Trim()
                r.Sha256 = parts(4).Trim()
                r.Kind = parts(5).Trim()
                If parts.Length > 6 Then r.Target = parts(6).Trim()
                If parts.Length > 7 Then r.InstalledAt = parts(7).Trim()
                If parts.Length > 8 Then r.SkipVersion = parts(8).Trim()
                If r.Id.Length > 0 Then list.Add(r)
            Next
        Catch ex As Exception
            ModBase.LogWarn("读安装记录失败：" & ex.Message)
        End Try
        Return list
    End Function

    Public Sub Save(refs As IEnumerable(Of ModInstallRef))
        Try
            Dim sb As New Text.StringBuilder()
            sb.AppendLine("# CU Installer 安装记录（每行一条，制表符分隔）")
            sb.AppendLine("# id	source	name	version	sha256	kind	target	installedAt	skipVersion")
            For Each r As ModInstallRef In refs
                If r Is Nothing OrElse String.IsNullOrWhiteSpace(r.Id) Then Continue For
                sb.AppendLine(String.Join(ChrW(9).ToString(), New String() {
                    Clean(r.Id), Clean(r.Source), Clean(r.Name), Clean(r.Version), Clean(r.Sha256),
                    Clean(r.Kind), Clean(r.Target), Clean(r.InstalledAt), Clean(r.SkipVersion)}))
            Next
            Directory.CreateDirectory(ModBase.DataDir())
            File.WriteAllText(LedgerPath(), sb.ToString(), New Text.UTF8Encoding(False))
        Catch ex As Exception
            ModBase.LogWarn("写安装记录失败：" & ex.Message)
        End Try
    End Sub

    ''' <summary>新增或更新一条记录（同一个 id 只留一条）。</summary>
    Public Sub Record(ref_ As ModInstallRef)
        If ref_ Is Nothing OrElse String.IsNullOrWhiteSpace(ref_.Id) Then Return
        Dim all As List(Of ModInstallRef) = Load()
        all.RemoveAll(Function(x) String.Equals(x.Id, ref_.Id, StringComparison.OrdinalIgnoreCase))
        all.Add(ref_)
        Save(all)
        ModBase.LogInfo("已记录安装来源：" & ref_.Id & " v" & ref_.Version)
    End Sub

    Public Sub Remove(id As String)
        If String.IsNullOrWhiteSpace(id) Then Return
        Dim all As List(Of ModInstallRef) = Load()
        all.RemoveAll(Function(x) String.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))
        Save(all)
    End Sub

    Public Function Find(id As String) As ModInstallRef
        If String.IsNullOrWhiteSpace(id) Then Return Nothing
        For Each r As ModInstallRef In Load()
            If String.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase) Then Return r
        Next
        Return Nothing
    End Function

    ''' <summary>记下「跳过这个版本」。</summary>
    Public Sub SkipVersion(id As String, version As String)
        Dim all As List(Of ModInstallRef) = Load()
        For Each r As ModInstallRef In all
            If String.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase) Then
                r.SkipVersion = If(version, "")
            End If
        Next
        Save(all)
    End Sub
End Module
