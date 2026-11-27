Imports System.Windows
Imports System.Windows.Controls

''' <summary>圆角卡片（PCL 的 MyCard 风格）。</summary>
Public Class MyCard
    Inherits Border

    Public Sub New()
        CornerRadius = New CornerRadius(8)
        BorderThickness = New Thickness(1)
        Padding = New Thickness(16)
        SnapsToDevicePixels = True
        SetResourceReference(BackgroundProperty, "BrushCard")
        SetResourceReference(BorderBrushProperty, "BrushLine")
    End Sub

End Class
