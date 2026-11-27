Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

Public Class PageLang

    Public Overrides ReadOnly Property Title As String
        Get
            Return "语言包"
        End Get
    End Property

    Public Sub New()
        InitializeComponent()
    End Sub

    Public Overrides Sub RefreshPage()
        If ListLang Is Nothing Then Return
        ListLang.Children.Clear()

        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then
            LabSummary.Text = ""
            LabEmptyTitle.Text = "先选好游戏目录"
            LabEmptyHint.Text = "回到「主页」选择包含 CasualtiesUnknown.exe 的文件夹。"
            PanelEmpty.Visibility = Visibility.Visible
            Return
        End If

        Dim packs As List(Of LangPack) = ModLang.Scan(ModMain.Game)
        Dim dir As String = ModMain.Game.LangDir
        LabSummary.Text = "位置：" & dir & "　·　共 " & packs.Count & " 个 json"

        For Each p As LangPack In packs
            ListLang.Children.Add(BuildRow(p))
        Next

        If packs.Count = 0 Then
            LabEmptyTitle.Text = "这里还没有语言包"
            LabEmptyHint.Text = "把语言包 json 放进 " & dir & "，或点「导入语言包」。导入前会先校验 JSON 是否合法。"
            PanelEmpty.Visibility = Visibility.Visible
        Else
            PanelEmpty.Visibility = Visibility.Collapsed
        End If
    End Sub

    Private Function BuildRow(p As LangPack) As FrameworkElement
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 9, 12, 9)
        card.Margin = New Thickness(0, 0, 0, 6)

        Dim g As New Grid()
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim left As New StackPanel()
        Dim titleRow As New StackPanel()
        titleRow.Orientation = Orientation.Horizontal

        Dim name As New TextBlock()
        name.Text = p.Name
        name.FontWeight = FontWeights.SemiBold
        name.VerticalAlignment = VerticalAlignment.Center
        titleRow.Children.Add(name)

        Dim chip As New Border()
        chip.CornerRadius = New CornerRadius(4)
        chip.Padding = New Thickness(6, 1, 6, 1)
        chip.Margin = New Thickness(8, 0, 0, 0)
        chip.VerticalAlignment = VerticalAlignment.Center
        Dim chipText As New TextBlock()
        chipText.FontSize = 10
        If p.Valid Then
            chip.SetResourceReference(Border.BackgroundProperty, "BrushAccentSoft")
            chipText.SetResourceReference(TextBlock.ForegroundProperty, "BrushAccent")
            chipText.Text = p.EntryCount & " 条"
        Else
            chip.SetResourceReference(Border.BackgroundProperty, "BrushHover")
            chipText.SetResourceReference(TextBlock.ForegroundProperty, "BrushDanger")
            chipText.Text = "格式有问题"
        End If
        chip.Child = chipText
        titleRow.Children.Add(chip)
        left.Children.Add(titleRow)

        Dim sub_ As New TextBlock()
        sub_.FontSize = 11
        sub_.Margin = New Thickness(0, 3, 0, 0)
        sub_.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        Dim parts As New List(Of String)()
        parts.Add(ModBase.HumanSize(p.SizeBytes))
        If p.Modified > DateTime.MinValue Then parts.Add(p.Modified.ToString("yyyy-MM-dd HH:mm"))
        If Not p.Valid AndAlso Not String.IsNullOrEmpty(p.Reason) Then parts.Add("原因：" & p.Reason)
        sub_.Text = String.Join("　·　", parts.ToArray())
        left.Children.Add(sub_)
        g.Children.Add(left)

        Dim actions As New StackPanel()
        actions.Orientation = Orientation.Horizontal
        actions.VerticalAlignment = VerticalAlignment.Center
        Grid.SetColumn(actions, 1)

        Dim btnOpen As New Button()
        btnOpen.Content = "定位"
        btnOpen.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        AddHandler btnOpen.Click, Sub(s As Object, e As RoutedEventArgs) ModBase.OpenInExplorer(p.FullPath)
        actions.Children.Add(btnOpen)

        Dim btnDel As New Button()
        btnDel.Content = "删除"
        btnDel.Style = CType(Application.Current.Resources("BtnSmall"), Style)
        btnDel.Margin = New Thickness(4, 0, 0, 0)
        AddHandler btnDel.Click, Sub(s As Object, e As RoutedEventArgs) DeletePack(p)
        actions.Children.Add(btnDel)

        g.Children.Add(actions)
        card.Child = g
        Return card
    End Function

    Private Sub DeletePack(p As LangPack)
        If Not MyMsg.Confirm(FormMain.Current, "删除语言包", "确定删除「" & p.Name & "」吗？" & vbCrLf & "删了就找不回来了（可以先在文件管理器里备份）。",
                             "删除", "取消", MyMsg.MsgKind.Warning) Then Return
        Try
            ModLang.Delete(p)
            RefreshPage()
            MyHint.Show("已删除：" & p.Name, "ok")
        Catch ex As Exception
            ShowError("删除语言包失败", ex)
        End Try
    End Sub

    Private Sub BtnImport_Click(sender As Object, e As RoutedEventArgs)
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then
            MyMsg.Info(FormMain.Current, "先选游戏目录", "回到「主页」选择包含 CasualtiesUnknown.exe 的文件夹。")
            Return
        End If
        Dim files As String() = MyMsg.PickFiles(FormMain.Current, "选择语言包 json（可多选）",
                                                "语言包 (*.json)|*.json|所有文件 (*.*)|*.*", True)
        If files Is Nothing OrElse files.Length = 0 Then Return
        Try
            Dim errors As New List(Of String)()
            Dim ok As Integer = ModLang.Import(ModMain.Game, files, errors)
            RefreshPage()
            If errors.Count = 0 Then
                MyHint.Show("已导入 " & ok & " 个语言包", "ok")
            Else
                MyMsg.Info(FormMain.Current, "部分语言包没导入",
                           "成功 " & ok & " 个，失败 " & errors.Count & " 个：" & vbCrLf & vbCrLf &
                           String.Join(vbCrLf, errors.ToArray()))
            End If
        Catch ex As Exception
            ShowError("导入语言包失败", ex)
        End Try
    End Sub

    Private Sub BtnOpenLang_Click(sender As Object, e As RoutedEventArgs)
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.HasDir Then
            MyHint.Show("还没有选择游戏目录")
            Return
        End If
        Dim dir As String = ModMain.Game.LangDir
        Try
            If Not IO.Directory.Exists(dir) Then IO.Directory.CreateDirectory(dir)
        Catch ex As Exception
        End Try
        ModBase.OpenInExplorer(dir)
    End Sub

    Private Sub BtnRefresh_Click(sender As Object, e As RoutedEventArgs)
        RefreshPage()
    End Sub

End Class
