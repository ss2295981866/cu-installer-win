Imports System.Windows.Media
Imports System.Windows.Media.Imaging

''' <summary>
''' 物品图标：从游戏 resources.assets 导出的 PNG 内嵌在程序里，按物品 id 取。
''' 没有图标的（模组自制物品）返回 Nothing，界面自己画占位。
''' </summary>
Public Module ModGameIcon

    Private ReadOnly _cache As New Dictionary(Of String, BitmapImage)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly _missing As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

    Public Function TryGetIcon(id As String) As ImageSource
        If String.IsNullOrEmpty(id) Then Return Nothing
        Dim key As String = id.Trim().ToLowerInvariant()
        If _missing.Contains(key) Then Return Nothing
        Dim hit As BitmapImage = Nothing
        If _cache.TryGetValue(key, hit) Then Return hit
        Try
            Dim uri As New Uri("pack://application:,,,/Resources/itemicons/" & key & ".png", UriKind.Absolute)
            Dim st = System.Windows.Application.GetResourceStream(uri)
            If st Is Nothing Then
                _missing.Add(key)
                Return Nothing
            End If
            Dim img As New BitmapImage()
            Using src As IO.Stream = st.Stream
                img.BeginInit()
                img.StreamSource = src
                img.CacheOption = BitmapCacheOption.OnLoad
                img.EndInit()
            End Using
            img.Freeze()
            _cache(key) = img
            Return img
        Catch ex As Exception
            _missing.Add(key)
            Return Nothing
        End Try
    End Function

    ''' <summary>界面用：有图就显示图，没图给个方块占位。</summary>
    Public Function MakeIcon(id As String, size As Double) As System.Windows.FrameworkElement
        Dim src As ImageSource = TryGetIcon(id)
        If src IsNot Nothing Then
            Dim im As New System.Windows.Controls.Image()
            im.Source = src
            im.Width = size
            im.Height = size
            im.Stretch = Stretch.Uniform
            System.Windows.Media.RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.NearestNeighbor)
            Return im
        End If
        Dim box As New System.Windows.Controls.Border()
        box.Width = size
        box.Height = size
        box.CornerRadius = New System.Windows.CornerRadius(4)
        box.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "BrushHover")
        Dim letter As New System.Windows.Controls.TextBlock()
        Dim ch As String = If(id.Length > 0, id.Substring(0, 1).ToUpperInvariant(), "?")
        letter.Text = ch
        letter.FontSize = size * 0.45
        letter.HorizontalAlignment = System.Windows.HorizontalAlignment.Center
        letter.VerticalAlignment = System.Windows.VerticalAlignment.Center
        letter.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "BrushSub")
        box.Child = letter
        Return box
    End Function
End Module
