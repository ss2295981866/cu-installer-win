Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input

Public Class PageHome

    Public Overrides ReadOnly Property Title As String
        Get
            Return "未知伤亡管理器"
        End Get
    End Property

    Public Sub New()
        InitializeComponent()
        AddHandler TxtDir.LostFocus, AddressOf TxtDir_LostFocus
        AddHandler TxtDir.KeyDown, AddressOf TxtDir_KeyDown
    End Sub

    Protected Overrides Sub OnFirstLoad()
        Try
            If ModMain.Config IsNot Nothing AndAlso ModMain.Config.FirstRun Then
                ModMain.Config.FirstRun = False
                ModMain.SaveConfig()
                MyHint.Show("欢迎使用 CU Installer：先在上面选好游戏目录")
            End If
        Catch ex As Exception
            ModBase.LogWarn("首次运行提示失败：" & ex.Message)
        End Try
    End Sub

    Public Overrides Sub RefreshPage()
        Dim g As GameInfo = ModMain.Game
        If g Is Nothing Then g = New GameInfo("")
        If TxtDir IsNot Nothing Then
            If String.IsNullOrEmpty(TxtDir.Text) OrElse Not TxtDir.IsKeyboardFocusWithin Then
                TxtDir.Text = g.Dir
            End If
        End If

        Dim reason As String = ModGame.Recognize(g.Dir)
        Dim valid As Boolean = reason.Length = 0
        If valid Then
            LabDirState.Text = "已识别：CasualtiesUnknown.exe 就在这个目录里"
            LabDirState.Foreground = Res("BrushOk")
        Else
            LabDirState.Text = If(String.IsNullOrWhiteSpace(g.Dir), "还没有选择游戏目录", reason)
            LabDirState.Foreground = Res("BrushWarn")
        End If

        ' 安装包是否就位
        Dim hasPackage As Boolean = ModBepInEx.HasPackage()

        ' BepInEx 状态
        Dim canWork As Boolean = valid
        If canWork AndAlso Not hasPackage Then
            LabBepState.Text = "缺少安装包：把 bepinex.zip 放到 CUInstaller.exe 旁边"
            LabBepState.Foreground = Res("BrushDanger")
            BtnInstall.Content = "缺少 bepinex.zip"
            BtnInstall.IsEnabled = False
            BtnInstall.Visibility = Visibility.Visible
            BtnOpenBep.IsEnabled = True
        ElseIf Not canWork Then
            LabBepState.Text = "先选好游戏目录，才能安装。"
            LabBepState.Foreground = Res("BrushSub")
            BtnInstall.IsEnabled = False
            BtnInstall.Content = "一键安装 BepInEx"
            BtnOpenBep.IsEnabled = False
        Else
            Dim st As BepInExState = ModBepInEx.GetState(g)
            Dim ver As String = ModBepInEx.InstalledVersion(g)
            LabBepState.Text = ModBepInEx.StateText(st, ver)
            BtnOpenBep.IsEnabled = True
            Select Case st
                Case BepInExState.NotInstalled
                    LabBepState.Foreground = Res("BrushWarn")
                    BtnInstall.Content = "一键安装 BepInEx " & ModBepInEx.BundledVersion
                    BtnInstall.IsEnabled = True
                    BtnInstall.Visibility = Visibility.Visible
                Case BepInExState.Outdated
                    LabBepState.Foreground = Res("BrushWarn")
                    BtnInstall.Content = "更新到 " & ModBepInEx.BundledVersion
                    BtnInstall.IsEnabled = True
                    BtnInstall.Visibility = Visibility.Visible
                Case BepInExState.Latest
                    LabBepState.Foreground = Res("BrushOk")
                    BtnInstall.Content = "已是最新，重新安装"
                    BtnInstall.IsEnabled = True
                    BtnInstall.Visibility = Visibility.Visible
                Case Else
                    LabBepState.Foreground = Res("BrushWarn")
                    BtnInstall.Content = "重新安装 " & ModBepInEx.BundledVersion
                    BtnInstall.IsEnabled = True
                    BtnInstall.Visibility = Visibility.Visible
            End Select
        End If

        ' 概览数字
        Try
            If canWork Then
                Dim mods As List(Of PluginInfo) = ModPlugins.Scan(g)
                Dim enabled As Integer = 0
                For Each m As PluginInfo In mods
                    If m.Enabled Then enabled += 1
                Next
                LabModCount.Text = mods.Count.ToString() & " 个"
                If mods.Count > 0 Then LabModCount.Text = mods.Count.ToString() & " 个（启用 " & enabled & "）"
                LabLangCount.Text = ModLang.Scan(g).Count.ToString() & " 个"
            Else
                LabModCount.Text = "—"
                LabLangCount.Text = "—"
            End If
            LabBackupCount.Text = ModSave.ScanBackups().Count.ToString() & " 份"
        Catch ex As Exception
            ModBase.LogWarn("刷新主页统计失败：" & ex.Message)
        End Try

        Dim hint As String = ModMain.QuickStatus()
        If FormMain.Current IsNot Nothing Then FormMain.Current.SetTitleSuffix(If(valid, g.Dir, ""))
        If FormMain.Current IsNot Nothing Then FormMain.Current.SetPageHint(hint)
    End Sub

    Private Function Res(key As String) As Windows.Media.Brush
        Try
            Return CType(Application.Current.Resources(key), Windows.Media.Brush)
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    Private Function EnsureGame() As Boolean
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then
            MyMsg.Info(FormMain.Current, "还没选好游戏目录",
                       "请先选择一个含 CasualtiesUnknown.exe 的游戏根目录。")
            Return False
        End If
        Return True
    End Function

    Private Sub ApplyDir(dir As String)
        If String.IsNullOrWhiteSpace(dir) Then Return
        Dim clean As String = ModGame.CleanPath(dir)
        Dim reason As String = ModGame.Recognize(clean)
        If reason.Length > 0 Then
            MyMsg.Info(FormMain.Current, "这个目录不能用", reason)
            Return
        End If
        ModMain.SetGameDir(clean, True)
        TxtDir.Text = ModMain.Game.Dir
        FormMain.Current.RefreshAll()
        MyHint.Show("游戏目录已更新", "ok")
    End Sub

    Private Sub BtnPick_Click(sender As Object, e As RoutedEventArgs)
        Dim start As String = If(ModMain.Game IsNot Nothing AndAlso ModMain.Game.HasDir, ModMain.Game.Dir, "")
        Dim d As String = MyMsg.PickFolder(FormMain.Current, "选择《Casualties Unknown》游戏根目录（里面有 CasualtiesUnknown.exe）", start)
        If d.Length > 0 Then ApplyDir(d)
    End Sub

    Private Sub BtnOpenDir_Click(sender As Object, e As RoutedEventArgs)
        If ModMain.Game IsNot Nothing AndAlso ModMain.Game.HasDir Then
            ModBase.OpenInExplorer(ModMain.Game.Dir)
        Else
            MyHint.Show("还没有选择目录")
        End If
    End Sub

    Private Sub BtnOpenBep_Click(sender As Object, e As RoutedEventArgs)
        If Not EnsureGame() Then Return
        ModBase.OpenInExplorer(ModMain.Game.BepInExDir)
    End Sub

    Private Sub TxtDir_LostFocus(sender As Object, e As RoutedEventArgs)
        If TxtDir.Text.Trim().Length = 0 Then Return
        If ModMain.Game IsNot Nothing AndAlso String.Equals(ModGame.CleanPath(TxtDir.Text), ModMain.Game.Dir, StringComparison.OrdinalIgnoreCase) Then Return
        ApplyDir(TxtDir.Text)
    End Sub

    Private Sub TxtDir_KeyDown(sender As Object, e As KeyEventArgs)
        If e.Key = Key.Enter Then
            ApplyDir(TxtDir.Text)
            e.Handled = True
        End If
    End Sub

    Private Sub BtnInstall_Click(sender As Object, e As RoutedEventArgs)
        If Not EnsureGame() Then Return
        Dim g As GameInfo = ModMain.Game
        Dim st As BepInExState = ModBepInEx.GetState(g)
        If st <> BepInExState.NotInstalled Then
            If Not MyMsg.Confirm(FormMain.Current, "重新写入 BepInEx",
                                 "会覆盖游戏目录里的 BepInEx 核心文件（core 目录、winhttp.dll、doorstop 配置）。" & vbCrLf &
                                 "你的模组（plugins）和配置（config）不会被删除。继续吗？") Then Return
        End If

        BtnInstall.IsEnabled = False
        BarInstall.Visibility = Visibility.Visible
        BarInstall.IsIndeterminate = True
        Dim oldText As Object = BtnInstall.Content
        BtnInstall.Content = "正在安装…"
        Mouse.OverrideCursor = Cursors.Wait
        Try
            If Not ModBepInEx.HasPackage() Then
                If Not MyMsg.Confirm(FormMain.Current, "缺少 BepInEx 压缩包",
                                     "程序目录里没找到 bepinex.zip。" & vbCrLf & vbCrLf &
                                     "可以从 GitHub 下载官方 BepInEx 5.4.23.6（x64）。" & vbCrLf &
                                     "下载完成后会自动继续安装。现在下载吗？") Then
                    BtnInstall.Content = oldText
                    BtnInstall.IsEnabled = True
                    BarInstall.Visibility = Visibility.Collapsed
                    Mouse.OverrideCursor = Nothing
                    Return
                End If
                BtnInstall.Content = "正在从 GitHub 下载 BepInEx…"
                ModBepInEx.DownloadPackage(
                    Sub(done As Long, total As Long, name As String)
                        Dispatcher.BeginInvoke(Sub()
                                                   If total > 0 Then
                                                       BarInstall.IsIndeterminate = False
                                                       BarInstall.Maximum = total
                                                       BarInstall.Value = done
                                                   End If
                                               End Sub)
                    End Sub)
                BarInstall.Value = 0
                BarInstall.IsIndeterminate = True
                MyHint.Show("BepInEx 已下载，正在安装…", "ok")
            End If

            Dim n As Integer = ModBepInEx.Install(g, Nothing)
            If ModBepInEx.VerifyInstall(g) Then
                MyHint.Show("BepInEx " & ModBepInEx.BundledVersion & " 安装完成（" & n & " 个文件）", "ok")
            Else
                MyHint.Show("安装结束了，但没找到 BepInEx/core/BepInEx.dll，请检查游戏目录权限", "error")
            End If
        Catch ex As Exception
            ShowError("安装 BepInEx 失败", ex)
        Finally
            Mouse.OverrideCursor = Nothing
            BarInstall.IsIndeterminate = False
            BarInstall.Visibility = Visibility.Collapsed
            BtnInstall.Content = oldText
            BtnInstall.IsEnabled = True
        End Try
        FormMain.Current.RefreshAll()
    End Sub

    Private Sub GoModPage(sender As Object, e As RoutedEventArgs)
        FormMain.Current.GoToPage(FormMain.PageModIndex)
    End Sub

    Private Sub GoLangPage(sender As Object, e As RoutedEventArgs)
        FormMain.Current.GoToPage(FormMain.PageLangIndex)
    End Sub

    Private Sub GoSavePage(sender As Object, e As RoutedEventArgs)
        FormMain.Current.GoToPage(FormMain.PageSaveIndex)
    End Sub

End Class