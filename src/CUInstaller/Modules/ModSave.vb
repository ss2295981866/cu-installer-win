Imports System.IO
Imports System.IO.Compression
Imports System.Text

''' <summary>一份存档备份。</summary>
Public Class SaveBackup
    Public Property Name As String = ""
    Public Property FullPath As String = ""
    Public Property Created As DateTime = DateTime.MinValue
    Public Property SizeBytes As Long = 0
    Public Property Note As String = ""
    Public Property HasSlots As Boolean = False
    Public Property HasSaveSv As Boolean = False
End Class

''' <summary>
''' 存档备份/恢复。
''' 备份内容：BepInEx\plugins\slots 目录 + （若存在）LocalLow 的 save.sv，
''' 打成 %LOCALAPPDATA%\CUInstaller\backups\yyyyMMdd_HHmmss.zip，备注写在同名 .note。
''' </summary>
Public Module ModSave

    Public Const SlotsEntryPrefix As String = "slots/"
    Public Const SaveSvEntry As String = "save.sv"


    ''' <summary>
    ''' 备份单个存档（含它的 .meta 和 sidecar .json）。
    ''' 输出到 backups\save-<文件名>-<时间>\，返回备份目录；失败抛异常。
    ''' </summary>
    Public Function BackupOneSave(info As SaveSlotInfo, Optional note As String = "") As String
        If info Is Nothing OrElse Not File.Exists(info.FilePath) Then
            Throw New FileNotFoundException("存档文件不存在：" & If(info Is Nothing, "", info.FilePath))
        End If
        Dim stamp As String = DateTime.Now.ToString("yyyyMMdd_HHmmss")
        Dim baseName As String = "save-" & Path.GetFileNameWithoutExtension(info.FileName) & "-" & stamp
        Dim dir As String = Path.Combine(ModBase.BackupDir(), baseName)
        Dim n As Integer = 1
        While Directory.Exists(dir)
            dir = Path.Combine(ModBase.BackupDir(), baseName & "_" & n)
            n += 1
        End While
        Directory.CreateDirectory(dir)

        ' 主文件
        Dim target As String = Path.Combine(dir, Path.GetFileName(info.FilePath))
        File.Copy(info.FilePath, target, False)
        Dim bytes As Long = New FileInfo(target).Length

        ' 伴随文件：.sv.meta / .sv.json（有就一起备，恢复时用得上）
        For Each suffix As String In New String() {".meta", ".json"}
            Dim side As String = info.FilePath & suffix
            If File.Exists(side) Then
                File.Copy(side, Path.Combine(dir, Path.GetFileName(side)), False)
                bytes += New FileInfo(side).Length
            End If
        Next

        ' 说明文件
        Dim sb As New StringBuilder()
        sb.AppendLine("来源：" & info.FilePath)
        sb.AppendLine("备份于：" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
        sb.AppendLine("大小：" & bytes & " 字节")
        If info.LocationName.Length > 0 Then sb.AppendLine("地点：" & info.LocationName)
        If info.BiomeIndex >= 0 Then sb.AppendLine("群系：" & info.BiomeIndex)
        If info.SeedInput.Length > 0 Then sb.AppendLine("种子：" & info.SeedInput)
        If note.Length > 0 Then sb.AppendLine("备注：" & note)
        File.WriteAllText(Path.Combine(dir, "info.txt"), sb.ToString(), New UTF8Encoding(False))
        Return dir
    End Function

    Public Function ScanBackups() As List(Of SaveBackup)
        Dim list As New List(Of SaveBackup)()
        Dim dir As String = ModBase.BackupDir()
        If Not Directory.Exists(dir) Then Return list
        For Each f As String In Directory.GetFiles(dir, "*.zip")
            Dim b As New SaveBackup()
            b.FullPath = f
            b.Name = Path.GetFileName(f)
            Try
                Dim fi As New FileInfo(f)
                b.SizeBytes = fi.Length
                b.Created = fi.LastWriteTime
            Catch ex As Exception
            End Try
            b.Note = ReadNote(f)
            Try
                Using zip As New ZipArchive(New FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read), ZipArchiveMode.Read)
                    For Each e As ZipArchiveEntry In zip.Entries
                        Dim n As String = e.FullName.Replace("\"c, "/"c)
                        If n.StartsWith(SlotsEntryPrefix, StringComparison.OrdinalIgnoreCase) Then b.HasSlots = True
                        If n.Equals(SaveSvEntry, StringComparison.OrdinalIgnoreCase) Then b.HasSaveSv = True
                    Next
                End Using
            Catch ex As Exception
                ModBase.LogWarn("读取备份内容失败：" & b.Name & " — " & ex.Message)
            End Try
            list.Add(b)
        Next
        list.Sort(Function(x As SaveBackup, y As SaveBackup) As Integer
                      Return y.Created.CompareTo(x.Created)
                  End Function)
        Return list
    End Function

    Private Function NotePath(zipPath As String) As String
        Return zipPath & ".note"
    End Function

    Private Function ReadNote(zipPath As String) As String
        Try
            Dim p As String = NotePath(zipPath)
            If File.Exists(p) Then Return File.ReadAllText(p, Encoding.UTF8).Trim()
        Catch ex As Exception
        End Try
        Return ""
    End Function

    Public Sub SetNote(b As SaveBackup, note As String)
        If b Is Nothing Then Return
        Try
            Dim p As String = NotePath(b.FullPath)
            If String.IsNullOrWhiteSpace(note) Then
                If File.Exists(p) Then File.Delete(p)
            Else
                File.WriteAllText(p, note.Trim(), New UTF8Encoding(False))
            End If
            b.Note = If(note, "").Trim()
        Catch ex As Exception
            ModBase.LogWarn("写备注失败：" & ex.Message)
        End Try
    End Sub

    ''' <summary>创建备份，返回生成的备份。</summary>
    Public Function CreateBackup(game As GameInfo, note As String) As SaveBackup
        If game Is Nothing OrElse Not game.HasDir Then Throw New InvalidOperationException("请先选择游戏目录。")
        Dim hasSlots As Boolean = Directory.Exists(game.SlotsDir) AndAlso HasAnyFile(game.SlotsDir)
        Dim svPath As String = ModGame.LocalLowSavePath()
        Dim hasSv As Boolean = File.Exists(svPath)
        If Not hasSlots AndAlso Not hasSv Then
            Throw New FileNotFoundException("没有找到可备份的存档。" & vbCrLf &
                                           "检查过：" & game.SlotsDir & vbCrLf & "还有：" & svPath)
        End If

        Dim stamp As String = DateTime.Now.ToString("yyyyMMdd_HHmmss")
        Dim fileName As String = stamp & ".zip"
        Dim target As String = Path.Combine(ModBase.BackupDir(), fileName)
        Dim n As Integer = 2
        While File.Exists(target)
            target = Path.Combine(ModBase.BackupDir(), stamp & "_" & n & ".zip")
            n += 1
        End While

        Using fs As New FileStream(target, FileMode.CreateNew, FileAccess.Write)
            Using zip As New ZipArchive(fs, ZipArchiveMode.Create)
                If hasSlots Then AddDirectory(zip, game.SlotsDir, SlotsEntryPrefix)
                If hasSv Then zip.CreateEntryFromFile(svPath, SaveSvEntry, CompressionLevel.Optimal)
            End Using
        End Using

        Dim b As New SaveBackup()
        b.FullPath = target
        b.Name = Path.GetFileName(target)
        b.Created = DateTime.Now
        b.HasSlots = hasSlots
        b.HasSaveSv = hasSv
        Try
            b.SizeBytes = New FileInfo(target).Length
        Catch ex As Exception
        End Try
        If Not String.IsNullOrWhiteSpace(note) Then SetNote(b, note)
        ModBase.LogInfo("已创建存档备份：" & b.Name)
        Return b
    End Function

    Private Function HasAnyFile(dir As String) As Boolean
        Try
            Return Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length > 0
        Catch ex As Exception
            Return False
        End Try
    End Function

    Private Sub AddDirectory(zip As ZipArchive, sourceDir As String, entryPrefix As String)
        Dim rootLen As Integer = sourceDir.Length
        For Each f As String In Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories)
            Dim rel As String = f.Substring(rootLen).TrimStart(Path.DirectorySeparatorChar).Replace("\"c, "/"c)
            zip.CreateEntryFromFile(f, entryPrefix & rel, CompressionLevel.Optimal)
        Next
        ' 空目录也留一条记录，恢复时目录结构不丢
        For Each d As String In Directory.GetDirectories(sourceDir, "*", SearchOption.AllDirectories)
            Dim rel As String = d.Substring(rootLen).TrimStart(Path.DirectorySeparatorChar).Replace("\"c, "/"c)
            zip.CreateEntry(entryPrefix & rel & "/")
        Next
    End Sub

    ''' <summary>恢复备份，覆盖到原位置。调用方必须先确认。</summary>
    Public Sub Restore(game As GameInfo, b As SaveBackup)
        If game Is Nothing OrElse Not game.HasDir Then Throw New InvalidOperationException("请先选择游戏目录。")
        If b Is Nothing OrElse Not File.Exists(b.FullPath) Then Throw New FileNotFoundException("备份文件不存在。")
        Directory.CreateDirectory(game.PluginsDir)
        Dim svDir As String = Path.GetDirectoryName(ModGame.LocalLowSavePath())
        Using zip As New ZipArchive(New FileStream(b.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read), ZipArchiveMode.Read)
            For Each e As ZipArchiveEntry In zip.Entries
                Dim n As String = e.FullName.Replace("\"c, "/"c)
                If n.Length = 0 Then Continue For
                If n.Equals(SaveSvEntry, StringComparison.OrdinalIgnoreCase) Then
                    Directory.CreateDirectory(svDir)
                    e.ExtractToFile(ModGame.LocalLowSavePath(), True)
                ElseIf n.StartsWith(SlotsEntryPrefix, StringComparison.OrdinalIgnoreCase) Then
                    Dim rel As String = n.Substring(SlotsEntryPrefix.Length)
                    If rel.Length = 0 Then Continue For
                    Dim target As String = Path.Combine(game.SlotsDir, rel.Replace("/"c, Path.DirectorySeparatorChar))
                    If n.EndsWith("/") Then
                        Directory.CreateDirectory(target)
                    Else
                        Dim parent As String = Path.GetDirectoryName(target)
                        If Not String.IsNullOrEmpty(parent) Then Directory.CreateDirectory(parent)
                        e.ExtractToFile(target, True)
                    End If
                End If
            Next
        End Using
        ModBase.LogInfo("已恢复存档备份：" & b.Name)
    End Sub

    Public Sub DeleteBackup(b As SaveBackup)
        If b Is Nothing Then Return
        If File.Exists(b.FullPath) Then File.Delete(b.FullPath)
        Dim p As String = NotePath(b.FullPath)
        If File.Exists(p) Then File.Delete(p)
        ModBase.LogInfo("删除存档备份：" & b.Name)
    End Sub

    Public Sub ExportBackup(b As SaveBackup, targetPath As String)
        If b Is Nothing Then Return
        File.Copy(b.FullPath, targetPath, True)
    End Sub

    Public Function DescribeContent(b As SaveBackup) As String
        If b Is Nothing Then Return ""
        Dim parts As New List(Of String)()
        If b.HasSlots Then parts.Add("slots 存档栏")
        If b.HasSaveSv Then parts.Add("save.sv 本体存档")
        If parts.Count = 0 Then Return "内容未知"
        Return String.Join("、", parts.ToArray())
    End Function

End Module
