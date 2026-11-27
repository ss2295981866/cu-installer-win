Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Effects

''' <summary>PCL 风格的模态对话框。</summary>
Public Class MyMsg
    Inherits Window

    Public Enum MsgKind
        Information = 0
        Question = 1
        Warning = 2
    End Enum

    Public Property Result As Boolean = False

    Public Sub New(owner As Window, title As String, message As String, okText As String, cancelText As String, kind As MsgKind)
        Me.WindowStyle = WindowStyle.None
        Me.AllowsTransparency = True
        Me.Background = Brushes.Transparent
        Me.ShowInTaskbar = False
        Me.WindowStartupLocation = WindowStartupLocation.CenterOwner
        Me.ResizeMode = ResizeMode.NoResize
        Me.SizeToContent = SizeToContent.Height
        Me.Width = 420
        If owner IsNot Nothing Then Me.Owner = owner

        Dim outer As New Border()
        outer.CornerRadius = New CornerRadius(10)
        outer.Background = TryBrush("BrushCard", Colors.White)
        outer.BorderBrush = TryBrush("BrushLine", Colors.Gray)
        outer.BorderThickness = New Thickness(1)
        outer.Padding = New Thickness(20, 16, 20, 16)
        outer.Effect = New DropShadowEffect() With {.BlurRadius = 18, .ShadowDepth = 3, .Opacity = 0.22, .Color = Colors.Black}

        Dim root As New StackPanel()

        Dim tbTitle As New TextBlock()
        tbTitle.Text = title
        tbTitle.FontSize = 15
        tbTitle.FontWeight = FontWeights.SemiBold
        tbTitle.Foreground = TryBrush("BrushText", Colors.Black)
        tbTitle.Margin = New Thickness(0, 0, 0, 8)
        root.Children.Add(tbTitle)

        Dim tbMsg As New TextBlock()
        tbMsg.Text = message
        tbMsg.FontSize = 13
        tbMsg.TextWrapping = TextWrapping.Wrap
        tbMsg.Foreground = TryBrush("BrushText", Colors.Black)
        tbMsg.Margin = New Thickness(0, 0, 0, 16)
        root.Children.Add(tbMsg)

        Dim buttons As New StackPanel()
        buttons.Orientation = Orientation.Horizontal
        buttons.HorizontalAlignment = HorizontalAlignment.Right

        If Not String.IsNullOrEmpty(cancelText) Then
            Dim btnCancel As New Button()
            btnCancel.Content = cancelText
            btnCancel.Style = TryStyle("BtnNormal")
            btnCancel.Margin = New Thickness(0, 0, 8, 0)
            btnCancel.MinWidth = 76
            AddHandler btnCancel.Click, Sub(s As Object, e As RoutedEventArgs) Me.Close()
            buttons.Children.Add(btnCancel)
        End If

        Dim btnOk As New Button()
        btnOk.Content = okText
        btnOk.MinWidth = 76
        If kind = MsgKind.Warning Then
            btnOk.Style = TryStyle("BtnDanger")
        Else
            btnOk.Style = TryStyle("BtnPrimary")
        End If
        AddHandler btnOk.Click,
            Sub(s As Object, e As RoutedEventArgs)
                Result = True
                Me.Close()
            End Sub
        buttons.Children.Add(btnOk)

        root.Children.Add(buttons)
        outer.Child = root
        Me.Content = outer
        AddHandler Me.PreviewKeyDown,
            Sub(s As Object, e As Windows.Input.KeyEventArgs)
                If e.Key = Windows.Input.Key.Escape Then
                    Me.Close()
                ElseIf e.Key = Windows.Input.Key.Enter Then
                    Result = True
                    Me.Close()
                End If
            End Sub
    End Sub

    Private Shared Function TryBrush(key As String, fallback As Color) As Brush
        Try
            If Application.Current IsNot Nothing AndAlso Application.Current.Resources.Contains(key) Then
                Return CType(Application.Current.Resources(key), Brush)
            End If
        Catch ex As Exception
        End Try
        Return New SolidColorBrush(fallback)
    End Function

    Private Shared Function TryStyle(key As String) As Style
        Try
            If Application.Current IsNot Nothing AndAlso Application.Current.Resources.Contains(key) Then
                Return CType(Application.Current.Resources(key), Style)
            End If
        Catch ex As Exception
        End Try
        Return Nothing
    End Function

    ''' <summary>确认对话框，返回是否点了「确定」。</summary>
    Public Shared Function Confirm(owner As Window, title As String, message As String,
                                   Optional okText As String = "确定",
                                   Optional cancelText As String = "取消",
                                   Optional kind As MsgKind = MsgKind.Question) As Boolean
        Dim dlg As New MyMsg(owner, title, message, okText, cancelText, kind)
        dlg.ShowDialog()
        Return dlg.Result
    End Function

    ''' <summary>选择文件夹，取消返回空字符串。</summary>
    Public Shared Function PickFolder(owner As Window, description As String, initial As String) As String
        Try
            Using dlg As New System.Windows.Forms.FolderBrowserDialog()
                dlg.Description = description
                dlg.ShowNewFolderButton = False
                dlg.RootFolder = Environment.SpecialFolder.MyComputer
                If Not String.IsNullOrEmpty(initial) AndAlso IO.Directory.Exists(initial) Then dlg.SelectedPath = initial
                If dlg.ShowDialog(New Win32Window(owner)) = System.Windows.Forms.DialogResult.OK Then
                    Return dlg.SelectedPath
                End If
            End Using
        Catch ex As Exception
            ModBase.LogWarn("选择文件夹失败：" & ex.Message)
        End Try
        Return ""
    End Function

    ''' <summary>选择文件，取消返回空数组。</summary>
    Public Shared Function PickFiles(owner As Window, title As String, filter As String, multi As Boolean) As String()
        Try
            Using dlg As New System.Windows.Forms.OpenFileDialog()
                dlg.Title = title
                dlg.Filter = filter
                dlg.Multiselect = multi
                dlg.CheckFileExists = True
                If dlg.ShowDialog(New Win32Window(owner)) = System.Windows.Forms.DialogResult.OK Then
                    Return dlg.FileNames
                End If
            End Using
        Catch ex As Exception
            ModBase.LogWarn("选择文件失败：" & ex.Message)
        End Try
        Return New String() {}
    End Function

    ''' <summary>包一层 IWin32Window，让 WinForms 对话框跟随 WPF 窗口。</summary>
    Private Class Win32Window
        Implements System.Windows.Forms.IWin32Window
        Private ReadOnly _handle As IntPtr
        Public Sub New(owner As Window)
            If owner IsNot Nothing Then
                Try
                    _handle = New System.Windows.Interop.WindowInteropHelper(owner).Handle
                Catch ex As Exception
                End Try
            End If
        End Sub
        Public ReadOnly Property Handle As IntPtr Implements System.Windows.Forms.IWin32Window.Handle
            Get
                Return _handle
            End Get
        End Property
    End Class

    ''' <summary>只是通知一下。</summary>
    Public Shared Sub Info(owner As Window, title As String, message As String)
        Dim dlg As New MyMsg(owner, title, message, "知道了", "", MsgKind.Information)
        dlg.ShowDialog()
    End Sub

    ''' <summary>要求输入一行文本；取消时返回 Nothing。</summary>
    Public Shared Function Input(owner As Window, title As String, message As String, defaultValue As String,
                                 Optional okText As String = "确定",
                                 Optional cancelText As String = "取消") As String
        Dim dlg As New MyInputDlg(owner, title, message, defaultValue, okText, cancelText)
        dlg.ShowDialog()
        Return dlg.Value
    End Function

End Class

''' <summary>一行文本输入框。</summary>
Public Class MyInputDlg
    Inherits Window

    Public Property Value As String = Nothing

    Private ReadOnly _box As TextBox

    Public Sub New(owner As Window, title As String, message As String, defaultValue As String,
                   okText As String, cancelText As String)
        Me.WindowStyle = WindowStyle.None
        Me.AllowsTransparency = True
        Me.Background = Brushes.Transparent
        Me.ShowInTaskbar = False
        Me.WindowStartupLocation = WindowStartupLocation.CenterOwner
        Me.ResizeMode = ResizeMode.NoResize
        Me.SizeToContent = SizeToContent.Height
        Me.Width = 420
        If owner IsNot Nothing Then Me.Owner = owner

        Dim outer As New Border()
        outer.CornerRadius = New CornerRadius(10)
        outer.Background = ResBrush("BrushCard", Colors.White)
        outer.BorderBrush = ResBrush("BrushLine", Colors.Gray)
        outer.BorderThickness = New Thickness(1)
        outer.Padding = New Thickness(20, 16, 20, 16)
        outer.Effect = New DropShadowEffect() With {.BlurRadius = 18, .ShadowDepth = 3, .Opacity = 0.22, .Color = Colors.Black}

        Dim root As New StackPanel()

        Dim tbTitle As New TextBlock()
        tbTitle.Text = title
        tbTitle.FontSize = 15
        tbTitle.FontWeight = FontWeights.SemiBold
        tbTitle.Foreground = ResBrush("BrushText", Colors.Black)
        tbTitle.Margin = New Thickness(0, 0, 0, 8)
        root.Children.Add(tbTitle)

        Dim tbMsg As New TextBlock()
        tbMsg.Text = message
        tbMsg.FontSize = 13
        tbMsg.TextWrapping = TextWrapping.Wrap
        tbMsg.Foreground = ResBrush("BrushText", Colors.Black)
        tbMsg.Margin = New Thickness(0, 0, 0, 10)
        root.Children.Add(tbMsg)

        _box = New TextBox()
        _box.Text = If(defaultValue, "")
        _box.Style = ResStyle("InputBox")
        _box.Margin = New Thickness(0, 0, 0, 16)
        AddHandler _box.KeyDown,
            Sub(s As Object, e As Windows.Input.KeyEventArgs)
                If e.Key = Windows.Input.Key.Enter Then
                    Value = _box.Text
                    Me.Close()
                End If
            End Sub
        root.Children.Add(_box)

        Dim buttons As New StackPanel()
        buttons.Orientation = Orientation.Horizontal
        buttons.HorizontalAlignment = HorizontalAlignment.Right

        Dim btnCancel As New Button()
        btnCancel.Content = cancelText
        btnCancel.Style = ResStyle("BtnNormal")
        btnCancel.MinWidth = 76
        btnCancel.Margin = New Thickness(0, 0, 8, 0)
        AddHandler btnCancel.Click, Sub(s As Object, e As RoutedEventArgs) Me.Close()
        buttons.Children.Add(btnCancel)

        Dim btnOk As New Button()
        btnOk.Content = okText
        btnOk.Style = ResStyle("BtnPrimary")
        btnOk.MinWidth = 76
        AddHandler btnOk.Click,
            Sub(s As Object, e As RoutedEventArgs)
                Value = _box.Text
                Me.Close()
            End Sub
        buttons.Children.Add(btnOk)

        root.Children.Add(buttons)
        outer.Child = root
        Me.Content = outer
        AddHandler Me.Loaded, Sub(s As Object, e As RoutedEventArgs) _box.Focus()
    End Sub

    Private Shared Function ResBrush(key As String, fallback As Color) As Brush
        Try
            If Application.Current IsNot Nothing AndAlso Application.Current.Resources.Contains(key) Then
                Return CType(Application.Current.Resources(key), Brush)
            End If
        Catch ex As Exception
        End Try
        Return New SolidColorBrush(fallback)
    End Function

    Private Shared Function ResStyle(key As String) As Style
        Try
            If Application.Current IsNot Nothing AndAlso Application.Current.Resources.Contains(key) Then
                Return CType(Application.Current.Resources(key), Style)
            End If
        Catch ex As Exception
        End Try
        Return Nothing
    End Function

End Class
