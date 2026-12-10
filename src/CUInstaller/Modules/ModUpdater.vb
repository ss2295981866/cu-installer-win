Imports System.IO

Public Class UpdateApplyResult
    Public Property Written As Integer = 0
    Public Property BackedUp As Integer = 0
    Public Property Target As String = ""
    Public Property Message As String = ""
    ''' <summary>本次实际写下的文件（绝对路径），用于平铺安装补台账。</summary>
    Public Property WrittenFiles As New List(Of String)()
End Class

''' <summary>
''' 把下载好的新版本「只替换 dll」地覆盖到已安装目录：
''' 保留用户的配置/资源文件，被覆盖的 dll 先备份，已禁用状态继续保持。
''' </summary>
Public Module ModUpdater

    Private Function BackupDirFor(name As String) As String
        Dim stamp As String = DateTime.Now.ToString("yyyyMMdd-HHmmss")
        Dim d As String = Path.Combine(ModBase.BackupDir(), "update-" & stamp & "-" & ModArchive.SanitizeFolderName(name))
        Directory.CreateDirectory(d)
        Return d
    End Function

    ''' <summary>写一个文件；目标已存在就先备份。返回是否备份过。</summary>
    Private Function PlaceFile(src As String, dest As String, backup As String) As Boolean
        Dim backed As Boolean = False
        If File.Exists(dest) Then
            Directory.CreateDirectory(backup)
            File.Copy(dest, Path.Combine(backup, Path.GetFileName(dest)), True)
            backed = True
        End If
        Directory.CreateDirectory(Path.GetDirectoryName(dest))
        File.Copy(src, dest, True)
        Return backed
    End Function

    ''' <summary>
    ''' 这个模组现在的 dll 是不是都处于禁用（.disabled）状态。
    ''' 平铺安装时 Target 是 plugins 根，必须按台账记录的「属于它的文件」判断，
    ''' 否则会把别的模组的 dll 算进来，导致禁用状态判断永远错。
    ''' </summary>
    Private Function WasDisabled(ref As ModInstallRef, folder As String) As Boolean
        If ModInstalls.TargetIsPluginsRoot(folder) Then
            Try
                Dim act As Integer = 0
                Dim dis As Integer = 0
                For Each p As String In ModInstalls.OwnedPaths(ref)
                    If p.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) Then Continue For
                    If Not p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) Then Continue For
                    If File.Exists(p & ".disabled") Then
                        dis += 1
                    ElseIf File.Exists(p) Then
                        act += 1
                    End If
                Next
                Return act = 0 AndAlso dis > 0
            Catch ex As Exception
                Return False
            End Try
        End If
        Try
            Dim act As Integer = 0
            Dim dis As Integer = 0
            For Each f As String In Directory.GetFiles(folder, "*.dll*", SearchOption.AllDirectories)
                Dim n As String = Path.GetFileName(f)
                If n.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) Then dis += 1 Else act += 1
            Next
            Return act = 0 AndAlso dis > 0
        Catch ex As Exception
            Return False
        End Try
    End Function

    ''' <summary>
    ''' ref：安装台账里的记录（决定装到哪）；downloaded：刚下载并校验过的文件。
    ''' 只覆盖 dll（及 zip 里的 dll），不动别的文件。
    ''' </summary>
    Public Function ApplyDllUpdate(ref As ModInstallRef, downloaded As String, displayName As String,
                                   Optional singleFileName As String = "") As UpdateApplyResult
        Dim result As New UpdateApplyResult()
        If ref Is Nothing OrElse String.IsNullOrEmpty(ref.Target) Then
            Throw New InvalidOperationException("这条记录没有安装目录，无法自动更新，请手动重装。")
        End If
        Dim target As String = ref.Target
        If Not Directory.Exists(target) Then
            ' 目录被删了：退化为「按原名字重新装一个」
            Dim parent As String = Path.GetDirectoryName(target)
            If Not Directory.Exists(parent) Then Throw New IOException("安装目录不存在：" & target)
            Directory.CreateDirectory(target)
        End If
        Dim keepDisabled As Boolean = WasDisabled(ref, target)
        Dim flat As Boolean = ModInstalls.TargetIsPluginsRoot(target)
        Dim backup As String = BackupDirFor(displayName)
        result.Target = target

        Dim dlls As New List(Of String)()
        Dim tmpToClean As String = ""

        Dim isSingle As Boolean = Path.GetExtension(downloaded).Equals(".dll", StringComparison.OrdinalIgnoreCase)
        Dim singleName As String = ""
        If isSingle Then
            Dim wanted As String = If(String.IsNullOrWhiteSpace(singleFileName), Path.GetFileName(downloaded), singleFileName)
            singleName = ModArchive.SanitizeFolderName(Path.GetFileName(wanted))
            If Not singleName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) Then singleName &= ".dll"
            dlls.Add(downloaded)
            result.Message = "单个 dll 已替换"
        Else
            tmpToClean = ModArchive.ExtractToTemp(downloaded)
            For Each f As String In Directory.GetFiles(tmpToClean, "*.dll", SearchOption.AllDirectories)
                dlls.Add(f)
            Next
            If dlls.Count = 0 Then
                ModBase.DeleteTree(tmpToClean)
                Throw New IOException("这个压缩包里没有 dll，无法只替换 dll（可能结构特殊）。")
            End If
            result.Message = "压缩包里的 " & dlls.Count & " 个 dll 已替换"
        End If

        For Each srcDll As String In dlls
            Dim dest As String = Path.Combine(target, If(isSingle, singleName, Path.GetFileName(srcDll)))
            If PlaceFile(srcDll, dest, backup) Then result.BackedUp += 1
            result.Written += 1
            result.WrittenFiles.Add(dest)
            ' 原来禁用的，替换后继续禁用
            If keepDisabled AndAlso Not dest.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) Then
                Dim dis1 As String = dest & ".disabled"
                If File.Exists(dis1) Then File.Delete(dis1)
                File.Move(dest, dis1)
            End If
        Next

        ' 单 dll 更新：老版本可能叫别的名字，替换后把同目录里多出来的旧 dll 收走，避免出现两份。
        ' 但平铺安装的 target 就是 plugins 根——这里绝不能扫，否则会把别的模组的 dll 收走。
        If isSingle AndAlso flat Then
            ModBase.LogInfo("平铺安装的单 dll 更新：跳过旧 dll 清理（plugins 根下还有别的模组）")
        ElseIf isSingle Then
            Try
                For Each oldFile As String In Directory.GetFiles(target, "*.dll*", SearchOption.TopDirectoryOnly)
                    Dim oldName As String = Path.GetFileName(oldFile)
                    If oldName.Equals(singleName, StringComparison.OrdinalIgnoreCase) Then Continue For
                    If oldName.Equals(singleName & ".disabled", StringComparison.OrdinalIgnoreCase) Then Continue For
                    Directory.CreateDirectory(backup)
                    File.Copy(oldFile, Path.Combine(backup, oldName), True)
                    File.Delete(oldFile)
                    result.BackedUp += 1
                    ModBase.LogInfo("旧 dll 已收进备份：" & oldName)
                Next
            Catch ex As Exception
                ModBase.LogWarn("清理旧 dll 失败：" & ex.Message)
            End Try
        End If

        If result.BackedUp > 0 Then
            result.Message &= "（旧文件备份在 " & backup & "）"
        End If
        If tmpToClean.Length > 0 Then ModBase.DeleteTree(tmpToClean)
        ModBase.LogInfo("更新落地：" & displayName & " → " & result.Written & " 个 dll，备份 " & result.BackedUp & " 个")
        Return result
    End Function
End Module