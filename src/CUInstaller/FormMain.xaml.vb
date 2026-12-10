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
    Public Const PageDiagIndex As Integer = 6
    Public Const PageSetupIndex As Integer = 7

    Public Sub New()
        ' 整窗接受拖放：拖进来就自动解压安装（任何页面都行）
        Me.AllowDrop = True
        AddHandler Me.DragEnter, AddressOf OnDropDragOverMain
        AddHandler Me.DragOver, AddressOf OnDropDragOverMain
        AddHandler Me.DragLeave, AddressOf OnDropLeaveMain
        AddHandler Me.Drop, AddressOf OnDropFilesMain
        AddHandler Me.Loaded, Sub(s As Object, ev As RoutedEventArgs)
                                  Try
                                      ModBase.AllowElevatedDrop(New System.Windows.Interop.WindowInteropHelper(Me).Handle)
                                  Catch ex As Exception
                                  End Try
                              End Sub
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
        PageHost.AddPage(New PageDiag())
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


    ' ---------------- 全窗口拖放 ----------------

    Private Sub OnDropDragOverMain(sender As Object, e As DragEventArgs)
        Dim ok As Boolean = e.Data IsNot Nothing AndAlso e.Data.GetDataPresent(DataFormats.FileDrop)
        e.Effects = If(ok, DragDropEffects.Copy, DragDropEffects.None)
        If DropOverlayMain Is Nothing Then Return
        DropOverlayMain.Visibility = If(ok, Visibility.Visible, Visibility.Collapsed)
        If Not ok OrElse LabDropFiles Is Nothing Then Return
        Try
            Dim paths As String() = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
            If paths Is Nothing Then Return
            Dim names As New List(Of String)()
            For Each p As String In paths
                If names.Count >= 6 Then
                    names.Add("…")
                    Exit For
                End If
                names.Add(IO.Path.GetFileName(p))
            Next
            LabDropFiles.Text = String.Join("、", names.ToArray())
        Catch ex As Exception
        End Try
    End Sub

    Private Sub OnDropLeaveMain(sender As Object, e As DragEventArgs)
        If DropOverlayMain IsNot Nothing Then DropOverlayMain.Visibility = Visibility.Collapsed
    End Sub

    Private Sub OnDropFilesMain(sender As Object, e As DragEventArgs)
        If DropOverlayMain IsNot Nothing Then DropOverlayMain.Visibility = Visibility.Collapsed
        Try
            If e.Data Is Nothing OrElse Not e.Data.GetDataPresent(DataFormats.FileDrop) Then Return
            Dim paths As String() = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
            If paths Is Nothing OrElse paths.Length = 0 Then Return
            ' 装完后跳到「模组」页看结果
            Dim outcome As DropOutcome = ModDropUi.Install(Me, ModMain.Game, paths)
            If outcome.Installed > 0 OrElse outcome.PluginFiles > 0 OrElse outcome.Archives > 0 OrElse outcome.Folders > 0 Then
                GoToPage(1)
                RefreshAll()
            End If
        Catch ex As Exception
            MyMsg.Info(Me, "处理拖入的文件失败", ModBase.FriendlyException(ex))
        End Try
    End Sub
End Class