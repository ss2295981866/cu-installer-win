Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

''' <summary>单个肢体的详细编辑：数值右键改，状态勾选切换。</summary>
Public Class WinLimbEdit

    Private ReadOnly _session As SaveEditSession
    Private ReadOnly _index As Integer

    Private Shared ReadOnly NumFields As Object()() = New Object()() {
        New Object() {"skinHealth", "皮肤健康", 0.0, 100.0},
        New Object() {"muscleHealth", "肌肉健康", 0.0, 100.0},
        New Object() {"pain", "疼痛", 0.0, 100.0},
        New Object() {"bleedAmount", "出血量", 0.0, 100.0},
        New Object() {"infectionAmount", "感染量", 0.0, 100.0},
        New Object() {"shrapnel", "碎石数量", 0.0, 50.0},
        New Object() {"disinfectionTime", "消毒时间", 0.0, 1000.0},
        New Object() {"bandageSlowAmount", "绷带减速", 0.0, 100.0},
        New Object() {"skinHealAmount", "皮肤愈合量", 0.0, 100.0},
        New Object() {"furBloodAmount", "毛上血量", 0.0, 100.0}
    }

    Private Shared ReadOnly BoolFields As Object()() = New Object()() {
        New Object() {"broken", "骨折"},
        New Object() {"dislocated", "脱臼"},
        New Object() {"splinted", "已包扎"},
        New Object() {"infected", "感染"},
        New Object() {"blockedBleeding", "已止血"},
        New Object() {"dismembered", "截肢"}
    }

    Public Sub New(session As SaveEditSession, index As Integer)
        InitializeComponent()
        _session = session
        _index = index
        Title = ModLimbNames.Name(index)
        LabTitle.Text = ModLimbNames.Tag(index) & "　·　" & ModLimbNames.Raw(index)
        BuildRows()
    End Sub

    Private Function Limb() As Dictionary(Of String, Object)
        If _session Is Nothing OrElse _index < 0 OrElse _index >= _session.Limbs.Count Then Return Nothing
        Return _session.Limbs(_index)
    End Function

    Private Shared Function Dbl(d As Dictionary(Of String, Object), key As String) As Double
        If d Is Nothing OrElse Not d.ContainsKey(key) Then Return 0
        Try
            Return Convert.ToDouble(d(key), Globalization.CultureInfo.InvariantCulture)
        Catch ex As Exception
            Return 0
        End Try
    End Function

    Private Shared Function Bln(d As Dictionary(Of String, Object), key As String) As Boolean
        If d Is Nothing OrElse Not d.ContainsKey(key) Then Return False
        Try
            Return CBool(d(key))
        Catch ex As Exception
            Return False
        End Try
    End Function

    Private Sub BuildRows()
        PanelRows.Children.Clear()
        Dim ld As Dictionary(Of String, Object) = Limb()

        Dim head As New TextBlock()
        head.Text = "数值（右键改）"
        head.FontSize = 11
        head.Margin = New Thickness(0, 0, 0, 6)
        head.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        PanelRows.Children.Add(head)

        For Each f As Object() In NumFields
            Dim key As String = CStr(f(0))
            Dim label As String = CStr(f(1))
            Dim lo As Double = CDbl(f(2))
            Dim hi As Double = CDbl(f(3))
            Dim val As Double = Dbl(ld, key)

            Dim card As New MyCard()
            card.Padding = New Thickness(10, 6, 10, 6)
            card.Margin = New Thickness(0, 0, 0, 5)
            Dim g As New Grid()
            g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
            g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
            Dim t As New TextBlock()
            t.Text = label
            t.FontSize = 12
            t.VerticalAlignment = VerticalAlignment.Center
            g.Children.Add(t)
            Dim v As New TextBlock()
            v.Text = If(Math.Abs(val - Math.Round(val)) < 0.01, Math.Round(val).ToString(), Math.Round(val, 2).ToString())
            v.FontSize = 12
            v.FontWeight = FontWeights.SemiBold
            v.VerticalAlignment = VerticalAlignment.Center
            v.SetResourceReference(TextBlock.ForegroundProperty, If(val > 0, "BrushAccent", "BrushSub"))
            Grid.SetColumn(v, 1)
            g.Children.Add(v)
            card.Child = g

            Dim cm As New ContextMenu()
            Dim mi As New MenuItem()
            mi.Header = "修改数值…"
            Dim kk As String = key
            Dim ll As String = label
            Dim l2 As Double = lo
            Dim h2 As Double = hi
            AddHandler mi.Click, Sub(s As Object, e As RoutedEventArgs)
                                       Dim cur As Double = Dbl(Limb(), kk)
                                       Dim dlg As New WinValueEdit(ll & "（" & kk & "）", cur, l2, h2)
                                       dlg.Owner = Me
                                       If dlg.ShowDialog() = True Then
                                           _session.SetLimb(_index, kk, dlg.Result)
                                           BuildRows()
                                       End If
                                   End Sub
            cm.Items.Add(mi)
            Dim miZero As New MenuItem()
            miZero.Header = "归零"
            AddHandler miZero.Click, Sub(s As Object, e As RoutedEventArgs)
                                         _session.SetLimb(_index, kk, 0.0)
                                         BuildRows()
                                     End Sub
            cm.Items.Add(miZero)
            card.ContextMenu = cm
            PanelRows.Children.Add(card)
        Next

        Dim head2 As New TextBlock()
        head2.Text = "状态（点一下切换）"
        head2.FontSize = 11
        head2.Margin = New Thickness(0, 12, 0, 6)
        head2.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        PanelRows.Children.Add(head2)

        Dim flagWrap As New WrapPanel()
        For Each f As Object() In BoolFields
            Dim key As String = CStr(f(0))
            Dim label As String = CStr(f(1))
            Dim cb As New CheckBox()
            cb.Content = label
            cb.Margin = New Thickness(0, 0, 18, 8)
            cb.IsChecked = Bln(ld, key)
            Dim kk As String = key
            AddHandler cb.Click, Sub(s As Object, e As RoutedEventArgs)
                                     Dim c As CheckBox = CType(s, CheckBox)
                                     SetLimbFlag(kk, If(c.IsChecked, True))
                                 End Sub
            flagWrap.Children.Add(cb)
        Next
        PanelRows.Children.Add(flagWrap)
    End Sub

    ''' <summary>勾状态时同步把计时器写成正值，否则加载后会被自动修好（实测：骨折/脱臼必须这么做才会显示）。</summary>
    Private Sub SetLimbFlag(key As String, value As Boolean)
        _session.SetLimb(_index, key, value)
        If value Then
            If key.Equals("broken", StringComparison.OrdinalIgnoreCase) Then
                _session.SetLimb(_index, "boneHealTimer", 600.0)
                If Not Limb().ContainsKey("pain") OrElse Dbl(Limb(), "pain") < 40 Then _session.SetLimb(_index, "pain", 60.0)
            ElseIf key.Equals("dislocated", StringComparison.OrdinalIgnoreCase) Then
                _session.SetLimb(_index, "dislocationTimer", 300.0)
                If Not Limb().ContainsKey("pain") OrElse Dbl(Limb(), "pain") < 30 Then _session.SetLimb(_index, "pain", 40.0)
            ElseIf key.Equals("splinted", StringComparison.OrdinalIgnoreCase) Then
                ' 包扎要有出血才显示得出来，绷带减速给个值
                If Not Limb().ContainsKey("bandageSlowAmount") OrElse Dbl(Limb(), "bandageSlowAmount") <= 0 Then _session.SetLimb(_index, "bandageSlowAmount", 60.0)
                If Not Limb().ContainsKey("bleedAmount") OrElse Dbl(Limb(), "bleedAmount") <= 0 Then _session.SetLimb(_index, "bleedAmount", 50.0)
            End If
        End If
        BuildRows()
    End Sub

    Private Sub BtnClose_Click(sender As Object, e As RoutedEventArgs)
        DialogResult = True
    End Sub
End Class
