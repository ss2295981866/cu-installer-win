Imports System.Windows
Imports System.Windows.Input
Imports System.Windows.Media.Imaging

Public Class FormMain

    Public Shared Current As FormMain

    ' 页面顺序（导航栏与 PageHost 必须一致）
    Public Const PageHomeIndex As Integer = 0
    Public Const PageModIndex As Integer = 1
    Public Const PageOnlineIndex As Integer = 2
    Public Const PageLangIndex As Integer = 3
    Public Const PageSaveIndex As Integer = 4
    Public Const PageLogIndex As Integer = 5
    Public Const PageSetupIndex As Integer = 6

    Public Sub New()
        InitializeComponent()
        Current = Me
        MyHint.Overlay = OverlayLayer
        Try
            ImgIcon.Source = BitmapFrame.Create(New Uri("pack://application:,,,/Resources/icon.ico"))
            Me.Icon = ImgIcon.Source
        Catch ex As Exception
            ModBase.LogWarn("加载图标失败：" & ex.Message)
        End Try

        BuildPages()

        AddHandler Nav.NavChanged, AddressOf OnNavChanged
        AddHandler PageHost.PageChanged, AddressOf OnPageChanged
        AddHandler Me.StateChanged, AddressOf OnWindowStateChanged

        Nav.SelectIndex(0, True)
        ModBase.LogInfo("主窗口已就绪")
    End Sub

    Private Sub BuildPages()
        PageHost.AddPage(New PageHome())
        PageHost.AddPage(New PageMod())
        PageHost.AddPage(New PageOnline())
        PageHost.AddPage(New PageLang())
        PageHost.AddPage(New PageSave())
        PageHost.AddPage(New PageLog())
        PageHost.AddPage(New PageSetup())
    End Sub

    Private Sub OnNavChanged(index As Integer)
        Try
            PageHost.NavigateTo(index)
        Catch ex As Exception
            ModBase.LogError("切换页面失败：" & ex.ToString())
        End Try
    End Sub

    Private Sub OnPageChanged(index As Integer, page As PageBase)
        If page Is Nothing Then Return
        LabPageTitle.Text = page.Title
        LabPageHint.Text = ""
    End Sub

    ''' <summary>刷新当前页（任何操作之后调用）。</summary>
    Public Sub RefreshAll()
        PageHost.RefreshCurrent()
    End Sub

    ''' <summary>跳到指定页面并刷新（用 PageXxxIndex 常量，别写死数字）。</summary>
    Public Sub GoToPage(index As Integer)
        Nav.SelectIndex(index, True)
    End Sub

    Public Sub SetPageHint(text As String)
        LabPageHint.Text = If(text, "")
    End Sub

    ''' <summary>给页面用的窗口标题（未选中目录时提示）。</summary>
    Public Sub SetTitleSuffix(text As String)
        If String.IsNullOrEmpty(text) Then
            Me.Title = "CU Installer"
        Else
            Me.Title = "CU Installer · " & text
        End If
    End Sub

    Private Sub TitleBar_MouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs)
        Try
            If e.ClickCount = 2 Then
                ToggleMaximize()
                Return
            End If
            Me.DragMove()
        Catch ex As Exception
        End Try
    End Sub

    Private Sub ToggleMaximize()
        If Me.WindowState = WindowState.Maximized Then
            Me.WindowState = WindowState.Normal
        Else
            Me.WindowState = WindowState.Maximized
        End If
    End Sub

    Private Sub OnWindowStateChanged(sender As Object, e As EventArgs)
        Try
            If Me.WindowState = WindowState.Maximized Then
                BtnMax.Content = ChrW(&HE923)
                BtnMax.ToolTip = "还原"
                RootBorder.CornerRadius = New CornerRadius(0)
            Else
                BtnMax.Content = ChrW(&HE922)
                BtnMax.ToolTip = "最大化"
                RootBorder.CornerRadius = New CornerRadius(0)
            End If
        Catch ex As Exception
        End Try
    End Sub

    Private Sub BtnMin_Click(sender As Object, e As RoutedEventArgs)
        Me.WindowState = WindowState.Minimized
    End Sub

    Private Sub BtnMax_Click(sender As Object, e As RoutedEventArgs)
        ToggleMaximize()
    End Sub

    Private Sub BtnClose_Click(sender As Object, e As RoutedEventArgs)
        Try
            If ModMain.Config IsNot Nothing Then ModMain.SaveConfig()
        Catch ex As Exception
        End Try
        Me.Close()
    End Sub

End Class