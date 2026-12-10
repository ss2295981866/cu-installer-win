
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

Public Class PageDiag

    Private _report As InjectReport = Nothing

    Public Overrides ReadOnly Property Title As String
        Get
            Return "注入检查"
        End Get
    End Property

    Public Sub New()
        InitializeComponent()
    End Sub

    Public Overrides Sub RefreshPage()
        If PanelEmpty IsNot Nothing Then PanelEmpty.Visibility = If(_report Is Nothing, Visibility.Visible, Visibility.Collapsed)
    End Sub

    Private Sub BtnCheck_Click(sender As Object, e As RoutedEventArgs)
        Try
            Dim game As GameInfo = ModMain.Game
            _report = ModInjectCheck.Run(game)
            Render(_report)
        Catch ex As Exception
            MyHint.Show("检查失败：" & ModBase.FriendlyException(ex), "error")
        End Try
    End Sub

    Private Sub Render(r As InjectReport)
        If r Is Nothing OrElse ListResult Is Nothing Then Return
        ListResult.Children.Clear()
        PanelEmpty.Visibility = Visibility.Collapsed
        LabSummary.Text = "BepInEx " & If(r.BepInExVersion.Length > 0, r.BepInExVersion, "（未知）") &
                          "　·　磁盘插件 " & r.OnDisk.Count & " 个　·　日志已加载 " & r.Loaded.Count & " 个　·　未加载 " & r.NotLoaded.Count &
                          " 个　·　错误 " & r.ErrorCount & "　警告 " & r.WarnCount

        For Each it As InjectItem In r.Items
            ListResult.Children.Add(BuildItemCard(it))
        Next
    End Sub

    Private Function BuildItemCard(it As InjectItem) As FrameworkElement
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 10, 12, 10)
        card.Margin = New Thickness(0, 0, 0, 6)

        Dim g As New Grid()
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})

        Dim dot As New Border()
        dot.Width = 10
        dot.Height = 10
        dot.CornerRadius = New CornerRadius(5)
        dot.Margin = New Thickness(0, 4, 10, 0)
        dot.VerticalAlignment = VerticalAlignment.Top
        Select Case it.Level
            Case InjectLevel.Ok
                dot.SetResourceReference(Border.BackgroundProperty, "BrushOk")
            Case InjectLevel.Warn
                dot.SetResourceReference(Border.BackgroundProperty, "BrushWarn")
            Case InjectLevel.Critical
                dot.SetResourceReference(Border.BackgroundProperty, "BrushError")
            Case Else
                dot.SetResourceReference(Border.BackgroundProperty, "BrushSub")
        End Select
        Grid.SetColumn(dot, 0)
        g.Children.Add(dot)

        Dim right As New StackPanel()
        Dim title As New TextBlock()
        title.Text = it.Title
        title.FontWeight = FontWeights.SemiBold
        title.TextWrapping = TextWrapping.Wrap
        right.Children.Add(title)

        If it.Detail.Trim().Length > 0 Then
            Dim det As New TextBlock()
            det.Text = it.Detail
            det.FontSize = 12
            det.TextWrapping = TextWrapping.Wrap
            det.Margin = New Thickness(0, 4, 0, 0)
            det.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
            right.Children.Add(det)
        End If

        Grid.SetColumn(right, 1)
        g.Children.Add(right)
        card.Child = g
        Return card
    End Function


    Private Sub BtnInstallReporter_Click(sender As Object, e As RoutedEventArgs)
        Try
            Dim game As GameInfo = ModMain.Game
            If game Is Nothing OrElse Not game.HasDir Then
                MyHint.Show("先选游戏目录", "warn")
                Return
            End If
            If ModBepInEx.InstallReporter(game) Then
                MyHint.Show("已安装「注入记录」插件，进一次游戏就会生成报告", "ok")
            Else
                MyHint.Show("安装失败：程序目录里缺 CUInjectReporter.dll", "error")
            End If
        Catch ex As Exception
            MyHint.Show("安装失败：" & ModBase.FriendlyException(ex), "error")
        End Try
    End Sub
    Private Sub BtnOpenLog_Click(sender As Object, e As RoutedEventArgs)
        Try
            Dim game As GameInfo = ModMain.Game
            If game Is Nothing OrElse Not game.HasDir Then
                MyHint.Show("先选游戏目录", "warn")
                Return
            End If
            If IO.File.Exists(game.LogPath) Then
                ModBase.OpenInExplorer(game.LogPath)
            Else
                MyHint.Show("还没有日志，进一次游戏再看", "warn")
            End If
        Catch ex As Exception
            MyHint.Show("打开失败：" & ModBase.FriendlyException(ex), "error")
        End Try
    End Sub

    Private Sub BtnOpenPlugins_Click(sender As Object, e As RoutedEventArgs)
        Try
            Dim game As GameInfo = ModMain.Game
            If game Is Nothing OrElse Not game.HasDir Then Return
            If IO.Directory.Exists(game.PluginsDir) Then
                ModBase.OpenInExplorer(game.PluginsDir)
            Else
                MyHint.Show("还没有 plugins 目录", "warn")
            End If
        Catch ex As Exception
        End Try
    End Sub

    Private Sub BtnCopy_Click(sender As Object, e As RoutedEventArgs)
        Try
            If _report Is Nothing Then
                MyHint.Show("先点「开始检查」", "warn")
                Return
            End If
            Clipboard.SetText(_report.ToText())
            MyHint.Show("报告已复制到剪贴板", "ok")
        Catch ex As Exception
            MyHint.Show("复制失败：" & ModBase.FriendlyException(ex), "error")
        End Try
    End Sub
End Class
