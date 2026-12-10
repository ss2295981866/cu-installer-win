Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

Public Class PageSave

    Public Overrides ReadOnly Property Title As String
        Get
            Return "存档"
        End Get
    End Property

    Public Sub New()
        InitializeComponent()
    End Sub

    Public Overrides Sub RefreshPage()
        If ListBackups Is Nothing Then Return
        ListBackups.Children.Clear()

        RefreshSlots()

        Dim g As GameInfo = ModMain.Game
        Dim hasSlots As Boolean = g IsNot Nothing AndAlso g.HasDir AndAlso IO.Directory.Exists(g.SlotsDir) AndAlso HasFiles(g.SlotsDir)
        Dim hasSv As Boolean = IO.File.Exists(ModGame.LocalLowSavePath())
        Dim parts As New List(Of String)()
        If hasSlots Then parts.Add("slots 存档栏（BepInEx\plugins\slots）")
        If hasSv Then parts.Add("游戏本体存档 save.sv")
        If parts.Count = 0 Then
            LabWhat.Text = "还没找到存档。进游戏存一次档，或者先装好存档模组。"
        Else
            LabWhat.Text = "会打包：" & String.Join("、", parts.ToArray())
        End If
        BtnBackup.IsEnabled = parts.Count > 0

        Dim list As List(Of SaveBackup) = ModSave.ScanBackups()
        LabSummary.Text = "共 " & list.Count & " 份备份　·　位置：" & ModBase.BackupDir()

        For Each b As SaveBackup In list
            ListBackups.Children.Add(BuildRow(b))
        Next

        If list.Count = 0 Then
            LabEmptyTitle.Text = "还没有备份"
            LabEmptyHint.Text = "点上面的「立即备份」就能把当前存档存下来；以后换设备、装坏模组前都可以先备一份。"
            PanelEmpty.Visibility = Visibility.Visible
        Else
            PanelEmpty.Visibility = Visibility.Collapsed
        End If
    End Sub

    ''' <summary>存档状态：一行一个存档，点「详情」看具体数据。</summary>
    Private Sub RefreshSlots()
        If PanelSlots Is Nothing Then Return
        PanelSlots.Children.Clear()

        Dim slots As List(Of SaveSlotInfo)
        Try
            slots = ModSaveMeta.Scan()
        Catch ex As Exception
            ModBase.LogWarn("扫描存档失败：" & ex.Message)
            slots = New List(Of SaveSlotInfo)()
        End Try

        If slots.Count = 0 Then
            Dim hint As New TextBlock()
            hint.Text = "没找到存档文件。进游戏存一次档，或者确认游戏目录 / 用户目录对不对。"
            hint.Style = CType(Application.Current.Resources("TxtSub"), Style)
            hint.Margin = New Thickness(2, 6, 0, 0)
            PanelSlots.Children.Add(hint)
            Return
        End If

        For Each s As SaveSlotInfo In slots
            PanelSlots.Children.Add(BuildSlotRow(s))
        Next
    End Sub

    Private Function BuildSlotRow(s As SaveSlotInfo) As FrameworkElement
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 9, 12, 9)
        card.Margin = New Thickness(0, 0, 0, 6)

        Dim g As New Grid()
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim left As New StackPanel()

        Dim titleRow As New StackPanel()
        titleRow.Orientation = Orientation.Horizontal
        Dim title As New TextBlock()
        title.Text = s.DisplayName()
        title.FontWeight = FontWeights.SemiBold
        title.VerticalAlignment = VerticalAlignment.Center
        titleRow.Children.Add(title)
        If s.Kind.Equals("save", StringComparison.OrdinalIgnoreCase) Then titleRow.Children.Add(MakeChip("当前存档", "BrushAccent", "BrushAccentSoft"))
        If s.Kind.Equals("autosave", StringComparison.OrdinalIgnoreCase) Then titleRow.Children.Add(MakeChip("自动", "BrushSub", "BrushHover"))
        If s.Multiplayer Then titleRow.Children.Add(MakeChip("多人", "BrushSub", "BrushHover"))
        If s.Cheated Then titleRow.Children.Add(MakeChip("作弊", "BrushWarn", "BrushHover"))
        If s.ParseError.Length > 0 Then titleRow.Children.Add(MakeChip("解析异常", "BrushWarn", "BrushHover"))
        left.Children.Add(titleRow)

        Dim sub_ As New TextBlock()
        sub_.FontSize = 11
        sub_.Margin = New Thickness(0, 3, 0, 0)
        sub_.TextTrimming = TextTrimming.CharacterEllipsis
        sub_.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        Dim bits As New List(Of String)()
        If s.LocationName.Length > 0 Then bits.Add(s.LocationName)
        If s.BiomeIndex >= 0 Then bits.Add(ModLayerNames.Compact(s.BiomeIndex))
        If s.SeedInput.Length > 0 Then bits.Add("种子 " & s.SeedInput)
        If s.IgtSeconds > 0 Then bits.Add("游戏内 " & ModSaveMeta.HumanDuration(s.IgtSeconds))
        bits.Add(ModBase.HumanSize(s.SizeBytes))
        If s.LastWrite > DateTime.MinValue Then bits.Add(s.LastWrite.ToString("MM-dd HH:mm"))
        sub_.Text = String.Join("　·　", bits.ToArray())
        left.Children.Add(sub_)
        g.Children.Add(left)

        Dim actions As New StackPanel()
        actions.Orientation = Orientation.Horizontal
        actions.VerticalAlignment = VerticalAlignment.Center
        Grid.SetColumn(actions, 1)

        Dim btnDetail As New Button()
        btnDetail.Content = "详情"
        btnDetail.Style = CType(Application.Current.Resources("BtnSmall"), Style)
        btnDetail.MinWidth = 58
        AddHandler btnDetail.Click, Sub(sender As Object, e As RoutedEventArgs) ShowDetail(s)
        actions.Children.Add(btnDetail)

        Dim btnBackupOne As New Button()
        btnBackupOne.Content = "备份"
        btnBackupOne.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btnBackupOne.Margin = New Thickness(4, 0, 0, 0)
        btnBackupOne.ToolTip = "只备份这一份存档（含 .meta / .json）"
        Dim captured As SaveSlotInfo = s
        AddHandler btnBackupOne.Click, Sub(sender As Object, e As RoutedEventArgs) BackupOne(captured)
        actions.Children.Add(btnBackupOne)

        Dim btnOpen As New Button()
        btnOpen.Content = "定位"
        btnOpen.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btnOpen.Margin = New Thickness(4, 0, 0, 0)
        AddHandler btnOpen.Click, Sub(sender As Object, e As RoutedEventArgs) ModBase.OpenInExplorer(s.FilePath)
        actions.Children.Add(btnOpen)

        g.Children.Add(actions)
        card.Child = g
        Return card
    End Function

    ''' <summary>单独备份这一份存档。</summary>
    Private Sub BackupOne(s As SaveSlotInfo)
        Try
            Dim dir As String = ModSave.BackupOneSave(s)
            MyHint.Show("已备份 " & s.FileName & " → " & IO.Path.GetFileName(dir), "ok")
            RefreshPage()
        Catch ex As Exception
            ShowError("备份这份存档失败", ex)
        End Try
    End Sub

    Private Sub ShowDetail(s As SaveSlotInfo)
        Try
            Dim w As New WinSaveDetail(s)
            w.Owner = FormMain.Current
            w.ShowDialog()
        Catch ex As Exception
            ShowError("打开存档详情失败", ex)
        End Try
    End Sub

    Private Shared Function MakeChip(text As String, fgKey As String, bgKey As String) As FrameworkElement
        Dim b As New Border()
        b.CornerRadius = New CornerRadius(4)
        b.Padding = New Thickness(6, 1, 6, 1)
        b.Margin = New Thickness(8, 0, 0, 0)
        b.VerticalAlignment = VerticalAlignment.Center
        b.SetResourceReference(Border.BackgroundProperty, bgKey)
        Dim t As New TextBlock()
        t.FontSize = 10
        t.Text = text
        t.SetResourceReference(TextBlock.ForegroundProperty, fgKey)
        b.Child = t
        Return b
    End Function

    Private Function HasFiles(dir As String) As Boolean
        Try
            Return IO.Directory.GetFiles(dir, "*", IO.SearchOption.AllDirectories).Length > 0
        Catch ex As Exception
            Return False
        End Try
    End Function

    Private Function BuildRow(b As SaveBackup) As FrameworkElement
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 9, 12, 9)
        card.Margin = New Thickness(0, 0, 0, 6)

        Dim g As New Grid()
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim left As New StackPanel()
        Dim title As New TextBlock()
        title.Text = b.Created.ToString("yyyy-MM-dd HH:mm:ss")
        title.FontWeight = FontWeights.SemiBold
        left.Children.Add(title)

        Dim sub_ As New TextBlock()
        sub_.FontSize = 11
        sub_.Margin = New Thickness(0, 3, 0, 0)
        sub_.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        Dim line2 As String = ModSave.DescribeContent(b) & "　·　" & ModBase.HumanSize(b.SizeBytes)
        If Not String.IsNullOrEmpty(b.Note) Then line2 = line2 & "　·　备注：" & b.Note
        sub_.Text = line2
        sub_.TextWrapping = TextWrapping.Wrap
        left.Children.Add(sub_)
        g.Children.Add(left)

        Dim actions As New StackPanel()
        actions.Orientation = Orientation.Horizontal
        actions.VerticalAlignment = VerticalAlignment.Center
        Grid.SetColumn(actions, 1)

        Dim btnRestore As New Button()
        btnRestore.Content = "恢复"
        btnRestore.Style = CType(Application.Current.Resources("BtnSmall"), Style)
        AddHandler btnRestore.Click, Sub(s As Object, e As RoutedEventArgs) Restore(b)
        actions.Children.Add(btnRestore)

        Dim btnNote As New Button()
        btnNote.Content = "备注"
        btnNote.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        AddHandler btnNote.Click, Sub(s As Object, e As RoutedEventArgs) EditNote(b)
        actions.Children.Add(btnNote)

        Dim btnExport As New Button()
        btnExport.Content = "导出"
        btnExport.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        AddHandler btnExport.Click, Sub(s As Object, e As RoutedEventArgs) Export(b)
        actions.Children.Add(btnExport)

        Dim btnDel As New Button()
        btnDel.Content = "删除"
        btnDel.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        AddHandler btnDel.Click, Sub(s As Object, e As RoutedEventArgs) Delete(b)
        actions.Children.Add(btnDel)

        g.Children.Add(actions)
        card.Child = g
        Return card
    End Function

    Private Sub BtnBackup_Click(sender As Object, e As RoutedEventArgs)
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then
            MyMsg.Info(FormMain.Current, "先选游戏目录", "存档栏位置依赖游戏目录，请先在「主页」选好。")
            Return
        End If
        Try
            Dim b As SaveBackup = ModSave.CreateBackup(ModMain.Game, TxtNote.Text)
            TxtNote.Text = ""
            RefreshPage()
            MyHint.Show("备份完成：" & b.Name, "ok")
        Catch ex As Exception
            ShowError("备份存档失败", ex)
        End Try
    End Sub

    Private Sub BtnOpenBackupDir_Click(sender As Object, e As RoutedEventArgs)
        ModBase.OpenInExplorer(ModBase.BackupDir())
    End Sub

    Private Sub Restore(b As SaveBackup)
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then
            MyMsg.Info(FormMain.Current, "先选游戏目录", "请先在「主页」选好游戏目录。")
            Return
        End If
        Dim msg As String = "把这份备份（" & b.Created.ToString("yyyy-MM-dd HH:mm:ss") & "）恢复到游戏里？" & vbCrLf &
                            "当前存档会被覆盖，建议先给现在的存档也备一份。" & vbCrLf & vbCrLf &
                            "内容：" & ModSave.DescribeContent(b)
        If Not MyMsg.Confirm(FormMain.Current, "恢复存档", msg, "恢复", "算了", MyMsg.MsgKind.Warning) Then Return
        Try
            ModSave.Restore(ModMain.Game, b)
            RefreshPage()
            MyHint.Show("存档已恢复", "ok")
        Catch ex As Exception
            ShowError("恢复存档失败", ex)
        End Try
    End Sub

    Private Sub EditNote(b As SaveBackup)
        Dim t As String = MyMsg.Input(FormMain.Current, "备注", "给这份备份写个备注（留空就是清除）：", b.Note)
        If t Is Nothing Then Return
        Try
            ModSave.SetNote(b, t)
            RefreshPage()
        Catch ex As Exception
            ShowError("写备注失败", ex)
        End Try
    End Sub

    Private Sub Export(b As SaveBackup)
        Try
            Dim dlg As New Microsoft.Win32.SaveFileDialog()
            dlg.Title = "导出存档备份"
            dlg.FileName = b.Name
            dlg.Filter = "Zip 压缩包 (*.zip)|*.zip"
            If dlg.ShowDialog(FormMain.Current) = True Then
                ModSave.ExportBackup(b, dlg.FileName)
                MyHint.Show("已导出到 " & dlg.FileName, "ok")
            End If
        Catch ex As Exception
            ShowError("导出备份失败", ex)
        End Try
    End Sub

    Private Sub Delete(b As SaveBackup)
        If Not MyMsg.Confirm(FormMain.Current, "删除备份", "确定删除 " & b.Name & "？删了就找不回来了。",
                             "删除", "取消", MyMsg.MsgKind.Warning) Then Return
        Try
            ModSave.DeleteBackup(b)
            RefreshPage()
            MyHint.Show("已删除", "ok")
        Catch ex As Exception
            ShowError("删除备份失败", ex)
        End Try
    End Sub

End Class