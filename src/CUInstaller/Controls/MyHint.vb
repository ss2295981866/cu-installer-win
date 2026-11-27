Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Animation
Imports System.Windows.Threading

''' <summary>屏幕中间偏下的轻提示（PCL 的 MyHint）。</summary>
Public Module MyHint

    Public Overlay As Panel = Nothing

    Private ReadOnly queueLock As New Object()

    Public Sub Show(message As String)
        Show(message, "info")
    End Sub

    Public Sub Show(message As String, kind As String)
        If Overlay Is Nothing Then
            ModBase.LogInfo("提示：" & message)
            Return
        End If
        Try
            Dim disp As Dispatcher = Overlay.Dispatcher
            If Not disp.CheckAccess() Then
                disp.BeginInvoke(New Action(Sub() Show(message, kind)), DispatcherPriority.Normal)
                Return
            End If

            Dim bg As Brush
            Dim fg As Brush
            Select Case If(kind, "info").ToLowerInvariant()
                Case "error"
                    bg = New SolidColorBrush(Color.FromRgb(&HE0, &H52, &H52))
                    fg = Brushes.White
                Case "ok"
                    bg = New SolidColorBrush(Color.FromRgb(&H36, &HA9, &H6A))
                    fg = Brushes.White
                Case "warn"
                    bg = New SolidColorBrush(Color.FromRgb(&HE0, &HA0, &H30))
                    fg = Brushes.White
                Case Else
                    bg = New SolidColorBrush(Color.FromArgb(&HCC, &H30, &H36, &H40))
                    fg = Brushes.White
            End Select

            Dim card As New Border()
            card.Background = bg
            card.CornerRadius = New CornerRadius(6)
            card.Padding = New Thickness(16, 10, 16, 10)
            card.MaxWidth = 560
            card.HorizontalAlignment = HorizontalAlignment.Center
            card.VerticalAlignment = VerticalAlignment.Bottom
            card.Margin = New Thickness(0, 0, 0, 40)
            card.Opacity = 0
            card.IsHitTestVisible = False

            Dim tb As New TextBlock()
            tb.Text = message
            tb.Foreground = fg
            tb.FontFamily = New FontFamily("Microsoft YaHei UI")
            tb.FontSize = 13
            tb.TextWrapping = TextWrapping.Wrap
            tb.TextAlignment = TextAlignment.Center
            card.Child = tb

            Dim trans As New TranslateTransform(0, 10)
            card.RenderTransform = trans
            Overlay.Children.Add(card)

            Dim fadeIn As New DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))
            card.BeginAnimation(UIElement.OpacityProperty, fadeIn)
            Dim slide As New DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(170))
            slide.EasingFunction = New QuadraticEase() With {.EasingMode = EasingMode.EaseOut}
            trans.BeginAnimation(TranslateTransform.YProperty, slide)

            Dim timer As New DispatcherTimer()
            timer.Interval = TimeSpan.FromMilliseconds(2200)
            AddHandler timer.Tick,
                Sub(s As Object, e As EventArgs)
                    timer.Stop()
                    Dim fadeOut As New DoubleAnimation(card.Opacity, 0, TimeSpan.FromMilliseconds(180))
                    AddHandler fadeOut.Completed,
                        Sub(s2 As Object, e2 As EventArgs)
                            Try
                                Overlay.Children.Remove(card)
                            Catch ex As Exception
                            End Try
                        End Sub
                    card.BeginAnimation(UIElement.OpacityProperty, fadeOut)
                End Sub
            timer.Start()
        Catch ex As Exception
            ModBase.LogWarn("显示提示失败：" & ex.Message)
        End Try
    End Sub

End Module
