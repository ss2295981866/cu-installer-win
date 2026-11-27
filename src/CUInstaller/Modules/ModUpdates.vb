''' <summary>一条更新检查的结果。</summary>
Public Enum UpdateStatus
    UpToDate = 0
    UpdateAvailable = 1
    ''' <summary>版本号一样但文件哈希变了（作者重发过文件）。</summary>
    FileChanged = 2
    ''' <summary>索引里找不到这个 id（可能下架了）。</summary>
    Missing = 3
    ''' <summary>被别的 id 取代了（索引里给了 replaced_by）。</summary>
    Replaced = 4
    ''' <summary>用户主动跳过了这个版本。</summary>
    Skipped = 5
    ''' <summary>信息不足（缺 sha256 又缺版本号）。</summary>
    Unknown = 6
End Enum

Public Class UpdateItem
    Public Property Ref As ModInstallRef = Nothing
    ''' <summary>索引里对应的条目（Missing 时为 Nothing）。</summary>
    Public Property Latest As CommunityMod = Nothing
    Public Property Status As UpdateStatus = UpdateStatus.Unknown
    Public Property Note As String = ""

    Public ReadOnly Property DisplayName As String
        Get
            If Latest IsNot Nothing AndAlso Latest.Name.Length > 0 Then Return Latest.Name
            Return If(Ref Is Nothing, "", Ref.Name)
        End Get
    End Property
End Class

''' <summary>
''' 版本号比较：容忍 v 前缀、点/横线分段、预发布标记。
''' 返回 >0 表示 a 比 b 新。
''' </summary>
Public Module ModVersions

    ''' <summary>规范化版本号：去 v 前缀、日期式 11/17/2026 → 2026.11.17、取不到数字就返回 ""。</summary>
    Public Function Normalize(raw As String) As String
        If String.IsNullOrWhiteSpace(raw) Then Return ""
        Dim s As String = raw.Trim()
        ' 日期式 2026-11-27 / 11/17/2026
        If System.Text.RegularExpressions.Regex.IsMatch(s, "^\d{1,2}/\d{1,2}/\d{4}$") Then
            Dim p As String() = s.Split("/"c)
            Return p(2) & "." & p(0).PadLeft(2, "0"c) & "." & p(1).PadLeft(2, "0"c)
        End If
        If s.StartsWith("v", StringComparison.OrdinalIgnoreCase) Then s = s.Substring(1)
        If s Like "release*" Then s = s.Substring(7).TrimStart("-"c, " "c, "_"c)
        If s Like "version*" Then s = s.Substring(7).TrimStart("-"c, " "c, "_"c)
        If s Like "tag:*" Then s = s.Substring(4).TrimStart("-"c, " "c, "_"c)
        ' 只保留数字、点、横线
        Dim sb As New Text.StringBuilder()
        For Each ch As Char In s
            If Char.IsDigit(ch) OrElse ch = "."c OrElse ch = "-"c OrElse ch = "+"c Then sb.Append(ch)
        Next
        Dim clean As String = sb.ToString().Trim("."c, "-"c, "+"c)
        If clean.Length = 0 Then Return ""
        ' 去掉开头的非数字（例如 "beta1.2" -> "1.2"）
        Dim i As Integer = 0
        While i < clean.Length AndAlso Not Char.IsDigit(clean(i))
            i += 1
        End While
        If i >= clean.Length Then Return ""
        clean = clean.Substring(i)
        If clean.Length = 0 Then Return ""
        Return clean
    End Function

    Private Function Segments(v As String) As List(Of Integer)
        Dim list As New List(Of Integer)()
        Dim core As String = v
        Dim dash As Integer = core.IndexOf("-"c)
        If dash >= 0 Then core = core.Substring(0, dash)   ' 只比数字段，预发布不参与
        For Each part As String In core.Split("."c)
            Dim n As Integer = 0
            If Integer.TryParse(part, n) Then list.Add(n) Else list.Add(0)
        Next
        Return list
    End Function

    ''' <summary>版本号是否「不可用」（空 / 0.0.0 / 0.0）。这种条目只能靠 sha256 判断更新。</summary>
    Public Function IsUnknownVersion(v As String) As Boolean
        Dim n As String = Normalize(v)
        If n.Length = 0 Then Return True
        If n = "0" OrElse n = "0.0" OrElse n = "0.0.0" OrElse n = "0.0.0.0" Then Return True
        Return False
    End Function

    Public Function Compare(a As String, b As String) As Integer
        Dim na As String = Normalize(a)
        Dim nb As String = Normalize(b)
        If na.Length = 0 AndAlso nb.Length = 0 Then Return 0
        If na.Length = 0 Then Return -1
        If nb.Length = 0 Then Return 1
        Dim sa As List(Of Integer) = Segments(na)
        Dim sb As List(Of Integer) = Segments(nb)
        Dim n As Integer = Math.Max(sa.Count, sb.Count)
        For i As Integer = 0 To n - 1
            Dim x As Integer = If(i < sa.Count, sa(i), 0)
            Dim y As Integer = If(i < sb.Count, sb(i), 0)
            If x <> y Then Return If(x > y, 1, -1)
        Next
        ' 数字段相同：正式版 > 预发布（用原始串判断：规范化会吃掉 -beta 后缀）
        Dim preA As Boolean = If(a, "").Contains("-")
        Dim preB As Boolean = If(b, "").Contains("-")
        If preA = preB Then Return 0
        Return If(preA, -1, 1)
    End Function
End Module

''' <summary>把「装了什么」和「索引里现在是什么」对一遍，得出要不要更新。</summary>
Public Module ModUpdates

    ''' <summary>对每条安装记录判断一次（纯逻辑，方便自检）。</summary>
    Public Function Check(index As CommunityIndex, refs As IEnumerable(Of ModInstallRef)) As List(Of UpdateItem)
        Dim result As New List(Of UpdateItem)()
        If index Is Nothing OrElse refs Is Nothing Then Return result

        Dim byId As New Dictionary(Of String, CommunityMod)(StringComparer.OrdinalIgnoreCase)
        For Each m As CommunityMod In index.Mods
            If m IsNot Nothing AndAlso m.Id.Length > 0 Then byId(m.Id) = m
        Next

        For Each r As ModInstallRef In refs
            If r Is Nothing OrElse r.Id.Length = 0 Then Continue For
            Dim it As New UpdateItem()
            it.Ref = r

            Dim latest As CommunityMod = Nothing
            If Not byId.TryGetValue(r.Id, latest) Then
                ' 找不到：看有没有 replaced_by 指向它
                Dim successor As CommunityMod = Nothing
                For Each m As CommunityMod In index.Mods
                    If String.Equals(m.ReplacedBy, r.Id, StringComparison.OrdinalIgnoreCase) Then successor = m : Exit For
                Next
                If successor IsNot Nothing Then
                    it.Status = UpdateStatus.Replaced
                    it.Latest = successor
                    it.Note = "已迁移到 " & successor.Name & "（" & successor.Id & "）"
                Else
                    it.Status = UpdateStatus.Missing
                    it.Note = "索引里已经没有这条记录（可能下架或改名）"
                End If
                result.Add(it)
                Continue For
            End If

            it.Latest = latest

            ' 用户跳过过这个版本
            If r.SkipVersion.Length > 0 AndAlso String.Equals(r.SkipVersion, latest.Version, StringComparison.OrdinalIgnoreCase) Then
                it.Status = UpdateStatus.Skipped
                it.Note = "已跳过 v" & latest.Version
                result.Add(it)
                Continue For
            End If

            ' 第一判据：sha256 一致就是最新（版本号写错也不影响）
            Dim haveRefSha As Boolean = r.Sha256.Length = 64
            Dim haveIdxSha As Boolean = latest.Sha256.Length = 64
            If haveRefSha AndAlso haveIdxSha Then
                If String.Equals(r.Sha256, latest.Sha256, StringComparison.OrdinalIgnoreCase) Then
                    it.Status = UpdateStatus.UpToDate
                Else
                    Dim cmp As Integer = ModVersions.Compare(latest.Version, r.Version)
                    Dim unknownVer As Boolean = ModVersions.IsUnknownVersion(latest.Version) OrElse
                                                ModVersions.IsUnknownVersion(r.Version)
                    If unknownVer Then
                        ' 约定：0.0.0 = 版本未知，不参与版本比较，只按 sha256 判断
                        it.Status = UpdateStatus.UpdateAvailable
                        it.Note = "版本号未知（0.0.0），按文件变化判断为有更新"
                    ElseIf cmp > 0 Then
                        it.Status = UpdateStatus.UpdateAvailable
                    ElseIf cmp = 0 Then
                        it.Status = UpdateStatus.FileChanged
                        it.Note = "版本号没变，但文件变了（作者重发），建议重装"
                    Else
                        it.Status = UpdateStatus.UpToDate
                        it.Note = "索引版本比本地旧，可能刚回滚"
                    End If
                End If
                result.Add(it)
                Continue For
            End If

            ' 缺哈希：只能比版本号；版本号也不可用就老实说不知道
            If ModVersions.IsUnknownVersion(r.Version) OrElse ModVersions.IsUnknownVersion(latest.Version) Then
                it.Status = UpdateStatus.Unknown
                it.Note = "缺 sha256，版本号也是 0.0.0，没法判断（建议手动重装一次）"
                result.Add(it)
                Continue For
            End If
            it.Status = If(ModVersions.Compare(latest.Version, r.Version) > 0, UpdateStatus.UpdateAvailable, UpdateStatus.UpToDate)
            result.Add(it)
        Next

        result.Sort(Function(x As UpdateItem, y As UpdateItem) As Integer
                        Dim rank As Func(Of UpdateStatus, Integer) =
                            Function(s As UpdateStatus) As Integer
                                Select Case s
                                    Case UpdateStatus.UpdateAvailable : Return 0
                                    Case UpdateStatus.FileChanged : Return 1
                                    Case UpdateStatus.Replaced : Return 2
                                    Case UpdateStatus.Missing : Return 3
                                    Case UpdateStatus.Unknown : Return 4
                                    Case Else : Return 5
                                End Select
                            End Function
                        Dim d As Integer = rank(x.Status).CompareTo(rank(y.Status))
                        If d <> 0 Then Return d
                        Return String.Compare(x.DisplayName, y.DisplayName, StringComparison.OrdinalIgnoreCase)
                    End Function)
        Return result
    End Function

    Public Function CountActionable(items As IEnumerable(Of UpdateItem)) As Integer
        Dim n As Integer = 0
        For Each it As UpdateItem In items
            If it.Status = UpdateStatus.UpdateAvailable OrElse it.Status = UpdateStatus.FileChanged Then n += 1
        Next
        Return n
    End Function
End Module