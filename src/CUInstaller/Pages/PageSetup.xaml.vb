Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

Public Class PageSetup

    Private _ready As Boolean = False

    Public Overrides ReadOnly Property Title As String
        Get
            Return "设置"
        End Get
    End Property

    Public Sub New()
        InitializeComponent()
        CmbTheme.Items.Clear()
        CmbTheme.Items.Add("跟随系统")
        CmbTheme.Items.Add("浅色")
        CmbTheme.Items.Add("深色")
        CmbTheme.SelectedIndex = 0
        _ready = True
    End Sub

    Public Overrides Sub RefreshPage()
        LoadTransSettings()
        _ready = False
        Try
            Dim t As String = If(ModMain.Config IsNot Nothing, ModMain.Config.Theme, "auto")
            Select Case t.ToLowerInvariant()
                Case "light"
                    CmbTheme.SelectedIndex = 1
                Case "dark"
                    CmbTheme.SelectedIndex = 2
                Case Else
                    CmbTheme.SelectedIndex = 0
            End Select
            If ModMain.Config IsNot Nothing Then
                _loadingSetup = True
                If ChkRunAsAdmin IsNot Nothing Then ChkRunAsAdmin.IsChecked = ModMain.Config.RunAsAdmin
                UpdateKeyUi()
                If ChkAllowSaveEdit IsNot Nothing Then ChkAllowSaveEdit.IsChecked = ModMain.Config.AllowSaveEdit
                _loadingSetup = False
                If LabAdminState IsNot Nothing Then
                    If ModBase.IsElevated() Then
                        LabAdminState.Text = "当前：已以管理员身份运行"
                        LabAdminState.Foreground = CType(Application.Current.Resources("BrushOk"), Brush)
                    Else
                        LabAdminState.Text = "当前：普通权限运行（如果游戏装在 Program Files，可能写不进去）"
                        LabAdminState.Foreground = CType(Application.Current.Resources("BrushWarn"), Brush)
                    End If
                End If
            End If
        Catch ex As Exception
        End Try
        _ready = True
        BuildPaths()
        LabAbout.Text = "CU Installer v" & AppVersion & vbCrLf & "作者　若白令狐"
    End Sub

    Private Sub BuildPaths()
        Dim sp As New StackPanel()
        AddPathRow(sp, "游戏目录", If(ModMain.Game IsNot Nothing AndAlso ModMain.Game.HasDir, ModMain.Game.Dir, "（未选择）"))
        AddPathRow(sp, "BepInEx", If(ModMain.Game IsNot Nothing AndAlso ModMain.Game.HasDir, ModMain.Game.BepInExDir, "（未选择）"))
        AddPathRow(sp, "数据目录", ModBase.DataDir())
        AddPathRow(sp, "备份目录", ModBase.BackupDir())
        PathList.Content = sp
    End Sub

    Private Sub AddPathRow(parent As StackPanel, label As String, value As String)
        Dim g As New Grid()
        g.Margin = New Thickness(0, 0, 0, 4)
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(84)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim lb As New TextBlock()
        lb.Text = label
        lb.FontSize = 12
        lb.VerticalAlignment = VerticalAlignment.Center
        lb.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        g.Children.Add(lb)

        Dim tb As New TextBlock()
        tb.Text = value
        tb.FontSize = 12
        tb.TextTrimming = TextTrimming.CharacterEllipsis
        tb.VerticalAlignment = VerticalAlignment.Center
        tb.ToolTip = value
        Grid.SetColumn(tb, 1)
        g.Children.Add(tb)

        Dim btn As New Button()
        btn.Content = "打开"
        btn.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btn.Tag = value
        AddHandler btn.Click,
            Sub(s As Object, e As RoutedEventArgs)
                Dim b As Button = TryCast(s, Button)
                If b Is Nothing Then Return
                ModBase.OpenInExplorer(If(b.Tag Is Nothing, "", b.Tag.ToString()))
            End Sub
        Grid.SetColumn(btn, 2)
        g.Children.Add(btn)
        parent.Children.Add(g)
    End Sub

    Private Sub CmbTheme_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If Not _ready Then Return
        Dim t As String = "auto"
        Select Case CmbTheme.SelectedIndex
            Case 1
                t = "light"
            Case 2
                t = "dark"
        End Select
        Try
            If ModMain.Config Is Nothing Then Return
            ModMain.Config.Theme = t
            ModMain.SaveConfig()
            ModTheme.Apply(t)
            MyHint.Show("已切换主题")
        Catch ex As Exception
            ShowError("切换主题失败", ex)
        End Try
    End Sub

    Private Sub OpenDataDir(sender As Object, e As RoutedEventArgs)
        ModBase.OpenInExplorer(ModBase.DataDir())
    End Sub

    Private Sub OpenAppLog(sender As Object, e As RoutedEventArgs)
        ModBase.OpenInExplorer(ModBase.LogDir())
    End Sub

    ''' <summary>作者主页（想换成别的地址改这里）。</summary>
    Private Const AuthorHomeUrl As String = "https://b23.tv/Gtdt3jP"

    Private Sub OpenAuthorHome(sender As Object, e As RoutedEventArgs)
        Try
            Process.Start(New ProcessStartInfo(AuthorHomeUrl) With {.UseShellExecute = True})
        Catch ex As Exception
            ShowError("打开作者主页失败：" & AuthorHomeUrl, ex)
        End Try
    End Sub

    ''' <summary>爱发电主页（赞助作者用）。</summary>
    Private Const AfdianUrl As String = "https://afdian.com/a/rblh2295981866"

    Private Sub OpenAfdian(sender As Object, e As RoutedEventArgs)
        Try
            Process.Start(New ProcessStartInfo(AfdianUrl) With {.UseShellExecute = True})
            MyHint.Show("已在浏览器打开爱发电页面", "ok")
        Catch ex As Exception
            ShowError("打开爱发电页面失败：" & AfdianUrl, ex)
        End Try
    End Sub

    ''' <summary>问题反馈页（想换成别的地址改这里）。</summary>
    Private Const FeedbackUrl As String = "https://rblh.cn/feedback/"

    Private Sub OpenFeedback(sender As Object, e As RoutedEventArgs)
        Try
            Process.Start(New ProcessStartInfo(FeedbackUrl) With {.UseShellExecute = True})
            MyHint.Show("已在浏览器打开反馈页", "ok")
        Catch ex As Exception
            ShowError("打开反馈页失败：" & FeedbackUrl, ex)
        End Try
    End Sub

    ''' <summary>把自身哈希摊给用户看——怀疑被掉包或被误报时用得上。</summary>
    Private Sub ShowSignatureInfo(sender As Object, e As RoutedEventArgs)
        Try
            Dim exePath As String = System.Reflection.Assembly.GetExecutingAssembly().Location
            Dim hash As String = ModBase.FileSha256(exePath)
            Dim sb As New Text.StringBuilder()
            sb.AppendLine("版本：v" & AppVersion)
            sb.AppendLine("发行/维护：若白令狐")
            sb.AppendLine("SHA256：" & If(hash.Length > 0, GroupHash(hash), "计算失败"))
            sb.AppendLine("文件：" & exePath)
            sb.AppendLine()
            sb.AppendLine("和发布页的 SHA256SUMS.txt 对一下，一致就说明没被改动。")
            MyMsg.Info(FormMain.Current, "本程序的文件 SHA256", sb.ToString())
            If hash.Length > 0 Then
                Try
                    Clipboard.SetText(hash)
                    MyHint.Show("SHA256 已复制到剪贴板", "ok")
                Catch ex As Exception
                End Try
            End If
        Catch ex As Exception
            ShowError("读取文件哈希失败", ex)
        End Try
    End Sub

    ''' <summary>哈希太长了，按 8 位一组显示；复制到剪贴板的仍是完整串。</summary>
    Private Function GroupHash(hash As String) As String
        If String.IsNullOrEmpty(hash) Then Return ""
        Dim sb As New Text.StringBuilder()
        For i As Integer = 0 To hash.Length - 1
            sb.Append(hash(i))
            If (i + 1) Mod 8 = 0 AndAlso i + 1 < hash.Length Then sb.Append(" "c)
        Next
        Return sb.ToString()
    End Function

    ''' <summary>存档修改开关：开启要过两道警告。</summary>
    ''' <summary>同步密钥区：已解锁就显示已解锁并隐藏输入，没解锁则禁用勾选框。</summary>
    Private Sub UpdateKeyUi()
        If LabKeyState Is Nothing Then Return
        Dim unlocked As Boolean = ModMain.Config IsNot Nothing AndAlso ModMain.Config.SaveEditUnlocked()
        If unlocked Then
            PanelKey.Visibility = Visibility.Collapsed
            LabKeyState.Text = ""
        Else
            PanelKey.Visibility = Visibility.Visible
            LabKeyState.Text = "未解锁"
            If TxtKey IsNot Nothing AndAlso TxtKey.Text.Length = 0 Then TxtKey.Text = ""
        End If
        If ChkAllowSaveEdit IsNot Nothing Then
            ChkAllowSaveEdit.IsEnabled = unlocked
            If Not unlocked Then
                ChkAllowSaveEdit.ToolTip = "需要赞助密钥解锁后才能开启"
                _loadingSetup = True
                ChkAllowSaveEdit.IsChecked = False
                _loadingSetup = False
            Else
                ChkAllowSaveEdit.ToolTip = Nothing
            End If
        End If
    End Sub

    Private Sub BtnUnlock_Click(sender As Object, e As RoutedEventArgs)
        Dim key As String = If(TxtKey.Text, "").Trim()
        If key.Length = 0 Then
            MyHint.Show("先输入赞助密钥", "warn")
            Return
        End If
        If ModMain.Config.UnlockSaveEdit(key) Then
            ModMain.Config.Save()
            MyHint.Show("解锁成功，勾上下面的开关就能用了", "ok")
            UpdateKeyUi()
        Else
            MyHint.Show("密钥不对。赞助作者后可获得密钥。", "error")
            TxtKey.SelectAll()
            TxtKey.Focus()
        End If
    End Sub
    Private _loadingSetup As Boolean = False

    Private Sub ChkAllowSaveEdit_Changed(sender As Object, e As RoutedEventArgs)
        If _loadingSetup Then Return
        Dim want As Boolean = If(ChkAllowSaveEdit.IsChecked, False)
        If want Then
            Dim ok1 As Boolean = MyMsg.Confirm(FormMain.Current, "开启存档修改？",
                "这个功能会直接改写存档文件（.sv）。" & vbCrLf & vbCrLf &
                "· 存档格式没有官方文档，字段是反推出来的" & vbCrLf &
                "· 改错可能让这一局读不出来" & vbCrLf &
                "· 每次写回前会自动备份，但备份也可能被你自己删掉" & vbCrLf & vbCrLf &
                "确认要开启吗？", "我了解，开启", "取消", MyMsg.MsgKind.Warning)
            If Not ok1 Then
                ChkAllowSaveEdit.IsChecked = False
                Return
            End If
            Dim ok2 As Boolean = MyMsg.Confirm(FormMain.Current, "再确认一次",
                "开启后，存档详情窗口里右键格子就能改物品（复制 / 粘贴 / 添加 / 修改 / 删除）。" & vbCrLf & vbCrLf &
                "改之前请先关闭游戏——游戏运行中写入可能失败或写坏。", "确认开启", "取消", MyMsg.MsgKind.Warning)
            If Not ok2 Then
                ChkAllowSaveEdit.IsChecked = False
                Return
            End If
        End If
        ModMain.Config.AllowSaveEdit = want
        ModMain.Config.Save()
        MyHint.Show(If(want, "已开启存档修改（详情窗口右键可用）", "已关闭存档修改"), If(want, "warn", "ok"))
    End Sub

    Private Sub ChkRunAsAdmin_Changed(sender As Object, e As RoutedEventArgs)
        If Not _ready Then Return
        Try
            If ModMain.Config Is Nothing Then Return
            ModMain.Config.RunAsAdmin = If(ChkRunAsAdmin.IsChecked, False)
            ModMain.SaveConfig()
            If ModMain.Config.RunAsAdmin AndAlso Not ModBase.IsElevated() Then
                MyHint.Show("已保存，下次启动会请求管理员权限", "ok")
            Else
                MyHint.Show("已保存", "ok")
            End If
        Catch ex As Exception
            ShowError("保存权限设置失败", ex)
        End Try
    End Sub

    Private Sub RestartAsAdmin(sender As Object, e As RoutedEventArgs)
        If ModBase.IsElevated() Then
            MyMsg.Info(FormMain.Current, "已经是管理员", "当前就是以管理员身份运行的，不需要再提权。")
            Return
        End If
        If Not MyMsg.Confirm(FormMain.Current, "以管理员身份重启",
                             "会关闭当前窗口并弹出 UAC 确认，确认后以管理员权限重新打开。" & vbCrLf &
                             "注意：管理员运行时从资源管理器拖文件可能被系统拦截，用「导入模组」即可。", "重启", "取消") Then Return
        Try
            If ModMain.Config IsNot Nothing Then
                ModMain.Config.RunAsAdmin = True
                ModMain.SaveConfig()
            End If
            If ModBase.RelaunchElevated("") Then
                Application.Current.Shutdown()
            Else
                MyMsg.Info(FormMain.Current, "没有提权成功", "可能你在 UAC 里点了「否」。可以再试一次，或右键 exe → 以管理员身份运行。")
            End If
        Catch ex As Exception
            ShowError("提权重启失败", ex)
        End Try
    End Sub

    Private Sub OpenNotice(sender As Object, e As RoutedEventArgs)
        OpenResourceFile("NOTICE.txt")
    End Sub

    Private Sub OpenBepLicence(sender As Object, e As RoutedEventArgs)
        OpenResourceFile("LICENCE-BepInEx.txt")
    End Sub

    Private Sub OpenPclLicence(sender As Object, e As RoutedEventArgs)
        OpenResourceFile("LICENCE-PCL.txt")
    End Sub

    Private Sub OpenResourceFile(name As String)
        Dim p As String = IO.Path.Combine(IO.Path.Combine(ModBase.AppDir(), "Resources"), name)
        If IO.File.Exists(p) Then
            ModBase.OpenInExplorer(p)
        Else
            Dim p2 As String = IO.Path.Combine(ModBase.AppDir(), name)
            If IO.File.Exists(p2) Then
                ModBase.OpenInExplorer(p2)
            Else
                MyMsg.Info(FormMain.Current, "找不到文件", "没有找到 " & name & "，可能安装包不完整。" & vbCrLf & "预期位置：" & p)
            End If
        End If
    End Sub

    Private Sub ResetConfig(sender As Object, e As RoutedEventArgs)
        If Not MyMsg.Confirm(FormMain.Current, "清空设置", "会恢复默认设置（游戏目录需要重新选）。" & vbCrLf &
                             "游戏文件、模组、存档备份都不会动。继续吗？", "清空", "取消", MyMsg.MsgKind.Warning) Then Return
        Try
            IO.File.Delete(ModConfig.ConfigPath())
        Catch ex As Exception
        End Try
        ModMain.Config = New ModConfig()
        ModMain.Config.Save()
        ModMain.SetGameDir("", False)
        ModTheme.Apply("auto")
        RefreshPage()
        FormMain.Current.RefreshAll()
        MyHint.Show("设置已重置", "ok")
    End Sub


    ' ---------------- 程序自身的更新（GitHub Releases）----------------

    Private _latestRelease As ReleaseInfo = Nothing

    Private Sub CheckUpdate_Click(sender As Object, e As RoutedEventArgs)
        If BtnCheckUpdate Is Nothing OrElse Not BtnCheckUpdate.IsEnabled Then Return
        BtnCheckUpdate.IsEnabled = False
        BtnCheckUpdate.Content = "检查中…"
        If BtnDoUpdate IsNot Nothing Then BtnDoUpdate.Visibility = Visibility.Collapsed
        If LabUpdateState IsNot Nothing Then LabUpdateState.Text = "正在查询 GitHub…"

        Task.Run(Sub()
                     Dim info As ReleaseInfo = Nothing
                     Dim err As String = ""
                     Try
                         info = ModSelfUpdate.FetchLatest()
                     Catch ex As Exception
                         err = ModBase.FriendlyException(ex)
                     End Try
                     Ui(Sub()
                            BtnCheckUpdate.IsEnabled = True
                            BtnCheckUpdate.Content = "检查更新"
                            If err.Length > 0 Then
                                LabUpdateState.Text = "检查失败：" & err
                                LabUpdateState.SetResourceReference(TextBlock.ForegroundProperty, "BrushWarn")
                                Return
                            End If
                            _latestRelease = info
                            Dim newer As Boolean = ModSelfUpdate.IsNewer(info.Tag, AppVersion)
                            If newer Then
                                LabUpdateState.SetResourceReference(TextBlock.ForegroundProperty, "BrushAccent")
                                Dim when_ As String = ""
                                Try
                                    If info.PublishedAt.Length > 0 Then when_ = " · " & DateTime.Parse(info.PublishedAt).ToLocalTime().ToString("yyyy-MM-dd")
                                Catch ex As Exception
                                End Try
                                Dim sizeText As String = If(info.AssetSize > 0, "（" & ModBase.HumanSize(info.AssetSize) & "）", "")
                                LabUpdateState.Text = "发现新版本 " & info.Tag & "（当前 v" & AppVersion & "）" & when_ & sizeText & vbCrLf &
                                                      "点「立即更新」会下载并替换当前程序，替换期间程序会重启。"
                                BtnDoUpdate.Visibility = Visibility.Visible
                            Else
                                LabUpdateState.SetResourceReference(TextBlock.ForegroundProperty, "BrushOk")
                                LabUpdateState.Text = "已是最新版本（v" & AppVersion & "）"
                            End If
                        End Sub)
                 End Sub)
    End Sub

    Private Sub DoUpdate_Click(sender As Object, e As RoutedEventArgs)
        Dim info As ReleaseInfo = _latestRelease
        If info Is Nothing Then Return
        If Not MyMsg.Confirm(FormMain.Current, "更新到 " & info.Tag & "？",
                             "会下载 " & If(info.AssetName, "更新包") & "，解压后关闭本程序、覆盖文件再自动打开。" & vbCrLf & vbCrLf &
                             "你的设置、安装记录、模组都不会被影响（它们不在程序目录里）。", "立即更新", "取消") Then Return

        If BtnDoUpdate IsNot Nothing Then BtnDoUpdate.IsEnabled = False
        If BtnCheckUpdate IsNot Nothing Then BtnCheckUpdate.IsEnabled = False

        Task.Run(Sub()
                     Dim staging As String = ""
                     Dim err As String = ""
                     Try
                         Dim pkgDir As String = IO.Path.Combine(ModBase.DataDir(), "update")
                         IO.Directory.CreateDirectory(pkgDir)
                         Dim pkg As String = IO.Path.Combine(pkgDir, "pkg-" & info.Tag & ".zip")
                         Ui(Sub()
                                LabUpdateState.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
                                LabUpdateState.Text = "正在下载更新包…"
                            End Sub)
                         Dim progress As Action(Of Long, Long) = Sub(done As Long, total As Long)
                                                                   If total > 0 Then
                                                                       Ui(Sub() LabUpdateState.Text = "正在下载更新包 " & ModBase.HumanSize(done) & " / " & ModBase.HumanSize(total) & "…")
                                                                   End If
                                                               End Sub
                         ModSelfUpdate.DownloadPackage(info, pkg, progress)
                         Ui(Sub() LabUpdateState.Text = "正在解压…")
                         staging = ModSelfUpdate.ExtractPackage(pkg, info.Tag)
                     Catch ex As Exception
                         err = ModBase.FriendlyException(ex)
                     End Try

                     If err.Length > 0 Then
                         Ui(Sub()
                                LabUpdateState.SetResourceReference(TextBlock.ForegroundProperty, "BrushWarn")
                                LabUpdateState.Text = "更新失败：" & err
                                If BtnDoUpdate IsNot Nothing Then BtnDoUpdate.IsEnabled = True
                                If BtnCheckUpdate IsNot Nothing Then BtnCheckUpdate.IsEnabled = True
                            End Sub)
                         Return
                     End If

                     Dim scriptPath As String = ""
                     Try
                         Dim me_ As Process = Process.GetCurrentProcess()
                         scriptPath = ModSelfUpdate.WriteUpdaterScript(staging, ModBase.AppDir(), IO.Path.GetFileName(me_.MainModule.FileName), me_.Id)
                     Catch ex As Exception
                         err = ModBase.FriendlyException(ex)
                     End Try
                     If err.Length > 0 Then
                         Ui(Sub()
                                LabUpdateState.SetResourceReference(TextBlock.ForegroundProperty, "BrushWarn")
                                LabUpdateState.Text = "生成更新脚本失败：" & err & "（新版本已解压在 " & staging & "）"
                            End Sub)
                         Return
                     End If

                     Ui(Sub()
                            LabUpdateState.Text = "正在退出并替换程序…"
                            Try
                                Dim psi As New ProcessStartInfo("powershell.exe",
                                    "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File """ & scriptPath & """")
                                psi.UseShellExecute = False
                                psi.CreateNoWindow = True
                                Process.Start(psi)
                            Catch ex As Exception
                            End Try
                            Application.Current.Shutdown()
                        End Sub)
                 End Sub)
    End Sub

    Private Sub Ui(action As Action)
        If Dispatcher.CheckAccess() Then
            action()
        Else
            Dispatcher.BeginInvoke(action)
        End If
    End Sub


    ' ---------------- 翻译 ----------------
    Private ReadOnly TransValues As String() = {"free", "openai", "baidu"}
    Private ReadOnly TransLabels As String() = {"免费（MyMemory，不用 Key）", "OpenAI 兼容（DeepSeek 等）", "百度翻译"}

    Private Sub LoadTransSettings()
        If CmbTrans Is Nothing Then Return
        CmbTrans.Items.Clear()
        For Each s As String In TransLabels
            CmbTrans.Items.Add(s)
        Next
        Dim c As ModConfig = ModConfig.Load()
        Dim idx As Integer = Array.IndexOf(TransValues, If(c.TransProvider, "free"))
        If idx < 0 Then idx = 0
        CmbTrans.SelectedIndex = idx
        TxtTransBase.Text = c.TransBase
        TxtTransModel.Text = c.TransModel
        If TxtTransKey IsNot Nothing Then TxtTransKey.Password = c.TransKey
        TxtBaiduId.Text = c.BaiduAppId
        If TxtBaiduSecret IsNot Nothing Then TxtBaiduSecret.Password = c.BaiduSecret
        UpdateTransPanels()
        LabTransState.Text = "当前：" & TransLabels(idx)
    End Sub

    Private Sub UpdateTransPanels()
        If PanOpenAi Is Nothing Then Return
        Dim isOpenAi As Boolean = (CmbTrans.SelectedIndex = 1)
        Dim isBaidu As Boolean = (CmbTrans.SelectedIndex = 2)
        PanOpenAi.Visibility = If(isOpenAi, Visibility.Visible, Visibility.Collapsed)
        PanOpenAi2.Visibility = PanOpenAi.Visibility
        PanOpenAi3.Visibility = PanOpenAi.Visibility
        PanBaidu.Visibility = If(isBaidu, Visibility.Visible, Visibility.Collapsed)
    End Sub

    Private Sub CmbTrans_Changed(sender As Object, e As SelectionChangedEventArgs)
        UpdateTransPanels()
    End Sub

    Private Function CollectTransConfig() As ModConfig
        Dim c As ModConfig = ModConfig.Load()
        Dim i As Integer = If(CmbTrans.SelectedIndex < 0, 0, CmbTrans.SelectedIndex)
        c.TransProvider = TransValues(i)
        c.TransBase = If(TxtTransBase.Text, "").Trim()
        c.TransKey = If(TxtTransKey.Password, "").Trim()
        c.TransModel = If(TxtTransModel.Text, "").Trim()
        c.BaiduAppId = If(TxtBaiduId.Text, "").Trim()
        c.BaiduSecret = If(TxtBaiduSecret.Password, "").Trim()
        Return c
    End Function

    Private Sub SaveTrans(sender As Object, e As RoutedEventArgs)
        Try
            Dim c As ModConfig = CollectTransConfig()
            c.Save()
            LabTransState.Text = "已保存"
            MyHint.Show("翻译设置已保存", "ok")
        Catch ex As Exception
            LabTransState.Text = "保存失败：" & ModBase.FriendlyException(ex)
        End Try
    End Sub

    Private Sub TestTrans(sender As Object, e As RoutedEventArgs)
        Try
            Dim c As ModConfig = CollectTransConfig()
            c.Save()
        Catch ex As Exception
            LabTransState.Text = "保存失败：" & ModBase.FriendlyException(ex)
            Return
        End Try
        If Not ModTrans.Enabled() Then
            LabTransState.Text = "当前服务商还没填好 Key"
            Return
        End If
        LabTransState.Text = "正在测试…"
        Task.Run(Sub()
                     Try
                         Dim r As String = ModTrans.Translate("A definitive open-source modding library with documentation and examples.")
                         Dispatcher.BeginInvoke(Sub() LabTransState.Text = "译文：" & r)
                     Catch ex As Exception
                         Dispatcher.BeginInvoke(Sub() LabTransState.Text = "失败：" & ModBase.FriendlyException(ex))
                     End Try
                 End Sub)
    End Sub
End Class