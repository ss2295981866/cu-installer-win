Imports System.Windows.Controls

Public Class MyPageLeft

    Public Event NavChanged(index As Integer)

    Private _suppress As Boolean = False

    Public Sub New()
        InitializeComponent()
        LabVersion.Text = "v" & AppVersion
        AddHandler ListNav.SelectionChanged, AddressOf ListNav_SelectionChanged
    End Sub

    Public ReadOnly Property VersionText As String
        Get
            Return AppVersion
        End Get
    End Property

    Private Sub ListNav_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If _suppress Then Return
        Dim i As Integer = ListNav.SelectedIndex
        If i < 0 Then Return
        RaiseEvent NavChanged(i)
    End Sub

    ''' <summary>外部设置选中项（不触发事件时可配合 RestoreSelection）。</summary>
    Public Sub SelectIndex(index As Integer, fireEvent As Boolean)
        _suppress = Not fireEvent
        Try
            ListNav.SelectedIndex = index
        Finally
            _suppress = False
        End Try
    End Sub

End Class