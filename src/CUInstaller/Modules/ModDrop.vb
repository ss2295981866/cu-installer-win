Imports System.IO

''' <summary>一次拖放/导入的结果汇总。</summary>
Public Class DropOutcome
    Public Property Installed As Integer = 0
    Public Property PluginFiles As Integer = 0
    Public Property Archives As Integer = 0
    Public Property Folders As Integer = 0
    Public Property Skipped As New List(Of String)()
    Public Property Errors As New List(Of String)()
    ''' <summary>看起来是语言包的 json（交给界面问用户要不要导到 Lang）。</summary>
    Public Property LangJsonFiles As New List(Of String)()

    Public ReadOnly Property HasError As Boolean
        Get
            Return Errors.Count > 0
        End Get
    End Property

    Public ReadOnly Property Summary As String
        Get
            Dim parts As New List(Of String)()
            If PluginFiles > 0 Then parts.Add("dll " & PluginFiles & " 个")
            If Archives > 0 Then parts.Add("压缩包 " & Archives & " 个")
            If Folders > 0 Then parts.Add("文件夹 " & Folders & " 个")
            Dim head As String = If(Installed = 0, "什么都没装进去", "已安装 " & Installed & " 项")
            If parts.Count > 0 Then head &= "（" & String.Join("、", parts.ToArray()) & "）"
            If Skipped.Count > 0 Then head &= vbCrLf & "跳过 " & Skipped.Count & " 项：" & String.Join("；", Skipped.ToArray())
            If Errors.Count > 0 Then head &= vbCrLf & "失败 " & Errors.Count & " 项：" & String.Join("；", Errors.ToArray())
            Return head
        End Get
    End Property
End Class

''' <summary>
''' 处理「把东西拖到模组页」：按扩展名/目录结构决定怎么装。
''' 纯逻辑，不碰界面，方便自检。
''' </summary>
Public Module ModDrop

    ''' <summary>支持拖入的类型（给界面提示用）。</summary>
    Public ReadOnly SupportedExtensions As String() = {".zip", ".7z", ".rar", ".dll", ".disabled", ".json"}

    Public Function LooksLikeDroppable(inputPath As String) As Boolean
        If String.IsNullOrEmpty(inputPath) Then Return False
        Try
            If Directory.Exists(inputPath) Then Return True
            Dim ext As String = Path.GetExtension(inputPath).ToLowerInvariant()
            Return Array.IndexOf(SupportedExtensions, ext) >= 0
        Catch ex As Exception
        End Try
        Return False
    End Function

    ''' <summary>
    ''' 逐个处理拖进来的路径。
    ''' dll → 放进 plugins；压缩包 → 识别布局后安装；文件夹 → 有 BepInEx 结构就铺开，否则整体拷进 plugins；
    ''' json → 暂存起来交给界面问「是不是语言包」；其它类型 → 记到 Skipped。
    ''' </summary>
    Public Function Route(game As GameInfo, droppedPaths As IEnumerable(Of String)) As DropOutcome
        Dim result As New DropOutcome()
        If game Is Nothing OrElse Not game.HasDir Then
            result.Errors.Add("还没有选择游戏目录")
            Return result
        End If
        If Not game.IsValid Then
            result.Errors.Add("这个目录里没有 " & ModGame.ExeName & "，无法安装")
            Return result
        End If
        If droppedPaths Is Nothing Then
            result.Errors.Add("没有收到文件")
            Return result
        End If

        For Each raw As String In droppedPaths
            If String.IsNullOrWhiteSpace(raw) Then Continue For
            Dim fullPath As String = raw.Trim()
            Try
                If Directory.Exists(fullPath) Then
                    HandleFolder(game, fullPath, result)
                ElseIf File.Exists(fullPath) Then
                    HandleFile(game, fullPath, result)
                Else
                    result.Skipped.Add(Path.GetFileName(fullPath) & "（路径不存在）")
                End If
            Catch ex As Exception
                ModBase.LogError("拖入失败：" & fullPath & " — " & ex.ToString())
                result.Errors.Add(Path.GetFileName(fullPath) & "：" & ModBase.FriendlyException(ex))
            End Try
        Next
        ModBase.LogInfo("拖放安装完成：" & result.Summary.Replace(vbCrLf, " / "))
        Return result
    End Function

    Private Sub HandleFile(game As GameInfo, filePath As String, result As DropOutcome)
        Dim fileName As String = Path.GetFileName(filePath)
        Dim ext As String = Path.GetExtension(filePath).ToLowerInvariant()

        Select Case ext
            Case ".dll", ".disabled"
                Dim imported As List(Of String) = ModPlugins.Import(game, New String() {filePath})
                result.Installed += imported.Count
                result.PluginFiles += imported.Count

            Case ".zip", ".7z", ".rar"
                Dim display As String = Path.GetFileNameWithoutExtension(fileName)
                ModArchive.InstallArchive(game, filePath, display)
                result.Installed += 1
                result.Archives += 1

            Case ".json"
                result.LangJsonFiles.Add(filePath)

            Case Else
                result.Skipped.Add(fileName & "（不支持的类型 " & ext & "，模组请用 dll 或 zip）")
        End Select
    End Sub

    Private Sub HandleFolder(game As GameInfo, folderPath As String, result As DropOutcome)
        Dim folderName As String = Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar))
        Dim hasBepInEx As Boolean = False
        Try
            For Each subDir As String In Directory.GetDirectories(folderPath)
                If Path.GetFileName(subDir).Equals("BepInEx", StringComparison.OrdinalIgnoreCase) Then
                    hasBepInEx = True
                    Exit For
                End If
            Next
        Catch ex As Exception
        End Try

        If hasBepInEx Then
            ModArchive.InstallFolder(game, folderPath, folderName)
            result.Installed += 1
            result.Folders += 1
        Else
            Dim imported As List(Of String) = ModPlugins.Import(game, New String() {folderPath})
            result.Installed += imported.Count
            result.Folders += imported.Count
        End If
    End Sub

End Module
