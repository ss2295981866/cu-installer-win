Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Animation

''' <summary>
''' 右侧页面容器（对应 PCL 的 MyPageRight）：负责页面切换、进出场动画、
''' 以及统一的「刷新当前页」入口。
''' </summary>
Public Class MyPageRight
    Inherits Grid

    Public Event PageChanged(index As Integer, page As PageBase)

    Private ReadOnly _pages As New List(Of PageBase)()
    Private _index As Integer = -1

    Public Sub AddPage(page As PageBase)
        If page Is Nothing Then Return
        page.Visibility = Visibility.Collapsed
        page.Opacity = 0
        _pages.Add(page)
        Children.Add(page)
    End Sub

    Public ReadOnly Property Count As Integer
        Get
            Return _pages.Count
        End Get
    End Property

    Public ReadOnly Property CurrentIndex As Integer
        Get
            Return _index
        End Get
    End Property

    Public ReadOnly Property CurrentPage As PageBase
        Get
            If _index >= 0 AndAlso _index < _pages.Count Then Return _pages(_index)
            Return Nothing
        End Get
    End Property

    Public Sub NavigateTo(index As Integer)
        If index < 0 OrElse index >= _pages.Count Then Return
        If index = _index Then
            RefreshCurrent()
            Return
        End If

        Dim oldPage As PageBase = Nothing
        If _index >= 0 AndAlso _index < _pages.Count Then oldPage = _pages(_index)
        If oldPage IsNot Nothing Then
            Try
                oldPage.OnPageExit()
            Catch ex As Exception
                ModBase.LogWarn("页面退出出错：" & ex.Message)
            End Try
            oldPage.Visibility = Visibility.Collapsed
        End If

        _index = index
        Dim page As PageBase = _pages(_index)
        page.Visibility = Visibility.Visible
        Try
            page.EnsureInitialized()
            page.OnPageEnter()
        Catch ex As Exception
            ModBase.LogWarn("页面进入出错：" & ex.Message)
        End Try
        RefreshCurrent()
        PlayEnterAnimation(page)
        RaiseEvent PageChanged(_index, page)
    End Sub

    Public Sub RefreshCurrent()
        Dim page As PageBase = CurrentPage
        If page Is Nothing Then Return
        Try
            page.RefreshPage()
        Catch ex As Exception
            ModBase.LogWarn("刷新页面出错：" & ex.Message)
        End Try
    End Sub

    Private Sub PlayEnterAnimation(page As PageBase)
        Try
            Dim trans As New TranslateTransform(14, 0)
            page.RenderTransform = trans
            Dim fade As New DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170))
            page.BeginAnimation(UIElement.OpacityProperty, fade)
            Dim slide As New DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(200))
            slide.EasingFunction = New QuadraticEase() With {.EasingMode = EasingMode.EaseOut}
            trans.BeginAnimation(TranslateTransform.XProperty, slide)
        Catch ex As Exception
        End Try
    End Sub

End Class
