Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

Public Class PageLog

    Private _ready As Boolean = False

    Public Overrides ReadOnly Property Title As String
        Get
            Return "运行日志"
        End Get
    End Property

    Public Sub New()
        InitializeComponent()
        CmbFilter.Items.Clear()
        CmbFilter.Items.Add("全部")
        CmbFilter.Items.Add("只看错误和警告")
        CmbFilter.Items.Add("折叠「缺翻译」")
        CmbFilter.SelectedIndex = 0
        ChkTranslate.IsChecked = True
        _ready = True
    End Sub

    Private Function TranslateOn() As Boolean
        Return If(ChkTranslate.IsChecked, False)
    End Function

    Private Function CurrentFilter() As String
        Select Case CmbFilter.SelectedIndex
            Case 1
                Return "errors"
            Case 2
                Return "fold"
            Case Else
                Return "all"
        End Select
    End Function

    Public Overrides Sub RefreshPage()
        If ListLog Is Nothing Then Return
        _ready = False
        Try
            If ModMain.Config IsNot Nothing Then
                Select Case If(ModMain.Config.LogFilter, "all").ToLowerInvariant()
                    Case "errors"
                        CmbFilter.SelectedIndex = 1
                    Case "fold"
                        CmbFilter.SelectedIndex = 2
                    Case Else
                        CmbFilter.SelectedIndex = 0
                End Select
                ChkTranslate.IsChecked = ModMain.Config.LogTranslated
            End If
        Catch ex As Exception
        End Try
        _ready = True
        LoadLog()
    End Sub

    Private Sub LoadLog()
        ListLog.Children.Clear()

        If ModMain.Game Is Nothing OrElse Not ModMain.Game.HasDir Then
            LabSummary.Text = ""
            ShowEmpty("先选好游戏目录", "日志在 BepInEx\LogOutput.log，需要先知道游戏装在哪里。")
            Return
        End If

        Dim translate As Boolean = TranslateOn()
        Dim rep As LogReport = ModLog.Analyze(ModMain.Game, CurrentFilter(), translate, ModLog.DefaultShowLines)

        If Not rep.Exists Then
            LabSummary.Text = ""
            ShowEmpty("还没有日志", rep.Message)
            Return
        End If

        Dim summary As String = ModLog.SummaryText(rep)
        If rep.Hidden > 0 Then summary = summary & "　·　还有 " & rep.Hidden & " 行没显示，用「导出日志」看完整内容"
        LabSummary.Text = summary

        If rep.Entries.Count = 0 Then
            ShowEmpty("当前筛选下没有内容", rep.Message)
            Return
        End If
        PanelEmpty.Visibility = Visibility.Collapsed

        For Each en As LogEntry In rep.Entries
            ListLog.Children.Add(BuildRow(en, translate))
        Next
    End Sub

    Private Sub ShowEmpty(title As String, hint As String)
        LabEmptyTitle.Text = title
        LabEmptyHint.Text = hint
        PanelEmpty.Visibility = Visibility.Visible
    End Sub

    Private Function LevelBrush(level As Integer) As Brush
        Try
            If level = 2 Then Return CType(Application.Current.Resources("BrushDanger"), Brush)
            If level = 1 Then Return CType(Application.Current.Resources("BrushWarn"), Brush)
            Return CType(Application.Current.Resources("BrushLine"), Brush)
        Catch ex As Exception
            Return Brushes.Gray
        End Try
    End Function

    Private Function BuildRow(en As LogEntry, translate As Boolean) As FrameworkElement
        Dim card As New Border()
        card.CornerRadius = New CornerRadius(5)
        card.Padding = New Thickness(9, 6, 9, 6)
        card.Margin = New Thickness(0, 0, 0, 4)
        card.BorderThickness = New Thickness(3, 0, 0, 0)
        card.BorderBrush = LevelBrush(en.Level)
        card.SetResourceReference(Border.BackgroundProperty, "BrushInput")

        Dim sp As New StackPanel()

        Dim head As String = ""
        If Not String.IsNullOrEmpty(en.LevelText) Then head = en.LevelText
        If Not String.IsNullOrEmpty(en.ModName) Then
            If head.Length > 0 Then head = head & " · "
            head = head & en.ModName
        End If

        If head.Length > 0 Then
            Dim tbHead As New TextBlock()
            tbHead.Text = head
            tbHead.FontSize = 10
            tbHead.Margin = New Thickness(0, 0, 0, 2)
            tbHead.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
            sp.Children.Add(tbHead)
        End If

        Dim tb As New TextBlock()
        tb.Text = If(translate, en.Translated, en.Text)
        tb.TextWrapping = TextWrapping.Wrap
        tb.FontSize = 12
        If en.Level = 2 Then tb.SetResourceReference(TextBlock.ForegroundProperty, "BrushDanger")
        sp.Children.Add(tb)

        If en.Repeat > 1 Then
            Dim tbRep As New TextBlock()
            tbRep.Text = "（上面这行重复了 " & en.Repeat & " 次）"
            tbRep.FontSize = 10
            tbRep.Margin = New Thickness(0, 2, 0, 0)
            tbRep.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
            sp.Children.Add(tbRep)
        End If

        card.Child = sp
        Return card
    End Function

    Private Sub SavePrefs()
        If ModMain.Config Is Nothing Then Return
        ModMain.Config.LogFilter = CurrentFilter()
        ModMain.Config.LogTranslated = TranslateOn()
        ModMain.SaveConfig()
    End Sub

    Private Sub CmbFilter_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If Not _ready Then Return
        SavePrefs()
        LoadLog()
    End Sub

    Private Sub ChkTranslate_Changed(sender As Object, e As RoutedEventArgs)
        If Not _ready Then Return
        SavePrefs()
        LoadLog()
    End Sub

    Private Sub BtnRefresh_Click(sender As Object, e As RoutedEventArgs)
        LoadLog()
        MyHint.Show("已重新读取日志")
    End Sub

    Private Sub BtnExport_Click(sender As Object, e As RoutedEventArgs)
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.HasDir Then
            MyMsg.Info(FormMain.Current, "先选游戏目录", "日志在 BepInEx\LogOutput.log。")
            Return
        End If
        If Not IO.File.Exists(ModMain.Game.LogPath) Then
            MyMsg.Info(FormMain.Current, "还没有日志", "启动一次游戏后会自动生成 LogOutput.log。")
            Return
        End If
        Try
            Dim dlg As New Microsoft.Win32.SaveFileDialog()
            dlg.Title = "导出运行日志"
            dlg.FileName = "CU日志_" & DateTime.Now.ToString("yyyyMMdd_HHmmss") & ".txt"
            dlg.Filter = "文本文件 (*.txt)|*.txt"
            If dlg.ShowDialog(FormMain.Current) = True Then
                ModLog.Export(ModMain.Game, dlg.FileName, TranslateOn())
                MyHint.Show("已导出到 " & dlg.FileName, "ok")
            End If
        Catch ex As Exception
            ShowError("导出日志失败", ex)
        End Try
    End Sub

    Private Sub BtnOpenLog_Click(sender As Object, e As RoutedEventArgs)
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.HasDir Then
            MyHint.Show("还没有选择游戏目录")
            Return
        End If
        ModBase.OpenInExplorer(ModMain.Game.LogPath)
    End Sub

End Class
