Imports System.Windows
Imports System.Windows.Input

''' <summary>通用数值编辑框：用于改身体数值、肢体数值。</summary>
Public Class WinValueEdit

    Public Property Result As Double = 0
    Private _min As Double = -1.0E+9
    Private _max As Double = 1.0E+9
    Private _isInt As Boolean = False

    Public Sub New(name As String, value As Double, Optional min As Double = -1.0E+9, Optional max As Double = 1.0E+9, Optional isInt As Boolean = False, Optional unit As String = "")
        InitializeComponent()
        _min = min
        _max = max
        _isInt = isInt
        LabName.Text = name
        Dim range As String = ""
        If min > -1.0E+9 OrElse max < 1.0E+9 Then
            range = "范围 " & Fmt(min) & " ~ " & Fmt(max)
        End If
        If unit.Length > 0 Then range &= If(range.Length > 0, "，", "") & "单位 " & unit
        LabRange.Text = range
        TxtValue.Text = Fmt(value)
        Result = value
    End Sub

    Private Shared Function Fmt(v As Double) As String
        If Math.Abs(v - Math.Round(v)) < 0.0001 Then Return Math.Round(v).ToString()
        Return Math.Round(v, 3).ToString()
    End Function

    Private Sub Win_Loaded(sender As Object, e As RoutedEventArgs)
        Try
            TxtValue.Focus()
            TxtValue.SelectAll()
        Catch ex As Exception
        End Try
    End Sub

    Private Sub Win_KeyDown(sender As Object, e As KeyEventArgs)
        If e.Key = Key.Escape Then
            DialogResult = False
            e.Handled = True
        ElseIf e.Key = Key.Enter Then
            BtnOk_Click(Me, New RoutedEventArgs())
            e.Handled = True
        End If
    End Sub

    Private Sub BtnOk_Click(sender As Object, e As RoutedEventArgs)
        Dim d As Double
        If Not Double.TryParse(TxtValue.Text.Trim(), Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, d) Then
            MyMsg.Info(Me, "数值不对", "请输入一个数字。")
            Return
        End If
        If d < _min Then d = _min
        If d > _max Then d = _max
        If _isInt Then d = Math.Round(d)
        Result = d
        DialogResult = True
    End Sub

    Private Sub BtnCancel_Click(sender As Object, e As RoutedEventArgs)
        DialogResult = False
    End Sub
End Class
