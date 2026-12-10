Imports System.IO
Imports System.Text
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

''' <summary>添加 / 修改一件物品：可搜索的中英文清单 + 图标。</summary>
Public Class WinItemEdit

    Public Property ResultId As String = ""
    Public Property ResultCondition As Double = 1
    Public Property ResultLabel As String = ""
    Public Property ResultWear As String = ""
    ''' <summary>确定后带回：组件（电池 / 液体），空字典表示没有。</summary>
    Public Property ResultComp As New Dictionary(Of String, Object)()

    Private Const KeyBattery As String = "BatteryItem, Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null"
    Private Const KeyLiquid As String = "WaterContainerItem, Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null"
    Private ReadOnly _extra As New Dictionary(Of String, Object)()   ' 不认识的组件原样保留
    Private _batteryCap As TextBlock = Nothing
    Private _batteryType As ComboBox = Nothing
    Private ReadOnly _liquidRows As New List(Of Object())()

    Private Class Entry
        Public Id As String = ""
        Public Zh As String = ""
        Public En As String = ""
        Public ReadOnly Property Icon As ImageSource
            Get
                Return ModGameIcon.TryGetIcon(Id)
            End Get
        End Property
        Public ReadOnly Property Display As String
            Get
                Dim name As String = If(Zh.Length > 0, Zh, En)
                If name.Length = 0 Then Return Id
                If Zh.Length > 0 AndAlso En.Length > 0 Then Return Zh & "　" & En & "　·　" & Id
                Return name & "　·　" & Id
            End Get
        End Property
    End Class

    Private Shared _all As List(Of Entry) = Nothing

    Public Sub New(title As String, id As String, condition As Double, label As String, wear As String, Optional comp As Dictionary(Of String, Object) = Nothing)
        InitializeComponent()
        Title = title
        LoadAll()
        CmbWear.Items.Add("（不穿戴 / 放格位）")
        For Each it As Object() In ModWearSlots.Items
            CmbWear.Items.Add(CStr(it(1)) & " " & CStr(it(0)))
        Next
        CmbWear.SelectedIndex = 0
        If Not String.IsNullOrEmpty(wear) Then
            If ModWearSlots.Known(wear) Then
                For i As Integer = 1 To CmbWear.Items.Count - 1
                    If CStr(CmbWear.Items(i)).EndsWith(" " & wear, StringComparison.OrdinalIgnoreCase) Then
                        CmbWear.SelectedIndex = i
                        Exit For
                    End If
                Next
            Else
                ' 未知穿戴位：插一条“保留原值”，默认选中，避免一改就被清空
                CmbWear.Items.Add("保留原值 " & wear)
                CmbWear.SelectedIndex = CmbWear.Items.Count - 1
            End If
        End If
        SldCond.Value = Math.Max(0, Math.Min(100, condition * 100))
        TxtLabel.Text = If(label, "")
        CmbWear_SelectById(wear)
        _initId = If(id, "")
        _initComp = comp
        SetupState(If(id, ""), comp)
        Fill(If(id, ""), id)
        If Not String.IsNullOrEmpty(id) Then TxtSearch.Text = id
        UpdateCond()
    End Sub

    Private Sub CmbWear_SelectById(wear As String)
        If String.IsNullOrEmpty(wear) Then Return
        For i As Integer = 1 To CmbWear.Items.Count - 1
            If CStr(CmbWear.Items(i)).EndsWith(" " & wear, StringComparison.OrdinalIgnoreCase) Then
                CmbWear.SelectedIndex = i
                Return
            End If
        Next
    End Sub

    Private Shared Sub LoadAll()
        If _all IsNot Nothing Then Return
        _all = New List(Of Entry)()
        Dim names As New Dictionary(Of String, Entry)(StringComparer.OrdinalIgnoreCase)
        Try
            Dim st = Application.GetResourceStream(New Uri("pack://application:,,,/Resources/itemnames.tsv", UriKind.Absolute))
            If st IsNot Nothing Then
                Using sr As New StreamReader(st.Stream, Encoding.UTF8)
                    Dim line As String = sr.ReadLine()
                    While line IsNot Nothing
                        Dim p As String() = line.Split(CChar(vbTab))
                        If p.Length >= 1 AndAlso p(0).Trim().Length > 0 Then
                            Dim e As New Entry()
                            e.Id = p(0).Trim()
                            If p.Length > 1 Then e.Zh = p(1).Trim()
                            If p.Length > 2 Then e.En = p(2).Trim()
                            names(e.Id) = e
                        End If
                        line = sr.ReadLine()
                    End While
                End Using
            End If
        Catch ex As Exception
            ModBase.LogWarn("读取物品名表失败：" & ex.Message)
        End Try
        ' 再补上只有 id、没有名字的
        Try
            Dim st2 = Application.GetResourceStream(New Uri("pack://application:,,,/Resources/itemids.txt", UriKind.Absolute))
            If st2 IsNot Nothing Then
                Using sr As New StreamReader(st2.Stream, Encoding.UTF8)
                    Dim line As String = sr.ReadLine()
                    While line IsNot Nothing
                        Dim id As String = line.Trim()
                        If id.Length > 0 AndAlso Not names.ContainsKey(id) Then
                            Dim e As New Entry()
                            e.Id = id
                            names(id) = e
                        End If
                        line = sr.ReadLine()
                    End While
                End Using
            End If
        Catch ex As Exception
        End Try
        ' 只保留游戏里真正带 Item 组件的物品（prefab 实证），其余（建筑/敌人/UI/状态）全部剔除
        Dim knownTotal As Integer = ModItemCaps.Count()
        For Each kv As KeyValuePair(Of String, Entry) In names
            Dim e As Entry = kv.Value
            If knownTotal > 0 AndAlso Not ModItemCaps.Known(e.Id) Then Continue For
            ' 名字太长的多半是整段描述，丢掉名字只留 id
            Dim nm As String = If(e.Zh.Length > 0, e.Zh, e.En)
            If nm.Length > 30 OrElse nm.Contains("<") OrElse nm.Contains("欢迎") Then
                e.Zh = ""
                e.En = ""
            End If
            _all.Add(e)
        Next
        ' 表里有、图标清单里没有的物品也补进来
        If knownTotal > 0 Then
            Dim have As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            For Each e As Entry In _all
                have.Add(e.Id)
            Next
            For Each idv As String In ModItemCaps.AllIds()
                If Not have.Contains(idv) Then
                    Dim e2 As New Entry()
                    e2.Id = idv
                    _all.Add(e2)
                End If
            Next
        End If
        _all.Sort(AddressOf CompareEntries)
    End Sub

    Public Shared Function AllIds() As List(Of String)
        LoadAll()
        Dim res As New List(Of String)()
        For Each e As Entry In _all
            res.Add(e.Id)
        Next
        Return res
    End Function

    Private Shared Function CompareEntries(a As Entry, b As Entry) As Integer
        Return String.Compare(a.Display, b.Display, StringComparison.OrdinalIgnoreCase)
    End Function

    Private Sub Fill(keyword As String, selectId As String)
        LstItems.Items.Clear()
        Dim k As String = If(keyword, "").Trim().ToLowerInvariant()
        For Each e As Entry In _all
            If k.Length > 0 Then
                Dim hit As Boolean = e.Id.ToLowerInvariant().Contains(k) OrElse
                                    (e.Zh.Length > 0 AndAlso e.Zh.ToLowerInvariant().Contains(k)) OrElse
                                    (e.En.Length > 0 AndAlso e.En.ToLowerInvariant().Contains(k))
                If Not hit Then Continue For
            End If
            LstItems.Items.Add(e)
        Next
        If Not String.IsNullOrEmpty(selectId) Then
            For i As Integer = 0 To LstItems.Items.Count - 1
                Dim e As Entry = CType(LstItems.Items(i), Entry)
                If String.Equals(e.Id, selectId, StringComparison.OrdinalIgnoreCase) Then
                    LstItems.SelectedIndex = i
                    Exit For
                End If
            Next
        End If
        If LstItems.SelectedIndex < 0 AndAlso LstItems.Items.Count > 0 Then LstItems.SelectedIndex = 0
    End Sub

    Private Function SelectedEntry() As Entry
        Return TryCast(LstItems.SelectedItem, Entry)
    End Function

    Private Sub UpdateIcon()
        Dim e As Entry = SelectedEntry()
        IconHost.Content = ModGameIcon.MakeIcon(If(e Is Nothing, "", e.Id), 34)
    End Sub

    Private Sub UpdateCond()
        If LabCond IsNot Nothing Then LabCond.Text = Math.Round(SldCond.Value) & "%"
    End Sub

    Private Sub TxtSearch_TextChanged(sender As Object, e As TextChangedEventArgs)
        Fill(TxtSearch.Text, "")
        UpdateIcon()
    End Sub

    Private Sub LstItems_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        UpdateIcon()
        Dim ent As Entry = SelectedEntry()
        If ent IsNot Nothing Then
            Dim same As Boolean = String.Equals(ent.Id, _initId, StringComparison.OrdinalIgnoreCase)
            SetupState(ent.Id, If(same, _initComp, Nothing))
        End If
    End Sub

    Private Sub SldCond_ValueChanged(sender As Object, e As System.Windows.RoutedPropertyChangedEventArgs(Of Double))
        UpdateCond()
        UpdateCondTitle()
    End Sub

    ' ---------- 状态（电池 / 液体） ----------

    Private Shared Function DblOf2(d As Dictionary(Of String, Object), key As String, def As Double) As Double
        If d Is Nothing OrElse Not d.ContainsKey(key) OrElse d(key) Is Nothing Then Return def
        Try
            Return Convert.ToDouble(d(key), Globalization.CultureInfo.InvariantCulture)
        Catch ex As Exception
            Return def
        End Try
    End Function

    Private Shared Function StrOf2(d As Dictionary(Of String, Object), key As String, def As String) As String
        If d Is Nothing OrElse Not d.ContainsKey(key) OrElse d(key) Is Nothing Then Return def
        Dim s As String = Convert.ToString(d(key))
        Return If(s.Length = 0, def, s)
    End Function

    ''' <summary>液体清单条目：中文名 / 英文名 / id。</summary>
    Private Class LiquidEntry
        Public Id As String = ""
        Public Zh As String = ""
        Public En As String = ""
        Public ReadOnly Property Display As String
            Get
                Dim nm As String = If(Zh.Length > 0, Zh, En)
                If nm.Length = 0 Then Return Id
                Return nm & "  ·  " & Id
            End Get
        End Property
        Public Overrides Function ToString() As String
            Return Display
        End Function
    End Class

    Private Shared _liquidList As List(Of LiquidEntry) = Nothing
    Private _initId As String = ""
    Private _initComp As Dictionary(Of String, Object) = Nothing

    Private Shared Sub LoadLiquids()
        If _liquidList IsNot Nothing Then Return
        _liquidList = New List(Of LiquidEntry)()
        Try
            Dim st = Application.GetResourceStream(New Uri("pack://application:,,,/Resources/liquidnames.tsv", UriKind.Absolute))
            If st IsNot Nothing Then
                Using sr As New StreamReader(st.Stream, Encoding.UTF8)
                    Dim line As String = sr.ReadLine()
                    While line IsNot Nothing
                        Dim p As String() = line.Split(CChar(vbTab))
                        If p.Length >= 1 AndAlso p(0).Trim().Length > 0 Then
                            Dim e As New LiquidEntry()
                            e.Id = p(0).Trim()
                            If p.Length > 1 Then e.Zh = p(1).Trim()
                            If p.Length > 2 Then e.En = p(2).Trim()
                            _liquidList.Add(e)
                        End If
                        line = sr.ReadLine()
                    End While
                End Using
            End If
        Catch ex As Exception
        End Try
        _liquidList.Sort(AddressOf CompareLiquids)
    End Sub

    Private Shared Function CompareLiquids(a As LiquidEntry, b As LiquidEntry) As Integer
        Return String.Compare(a.Display, b.Display, StringComparison.OrdinalIgnoreCase)
    End Function

    Private Shared Function FindLiquid(id As String) As LiquidEntry
        LoadLiquids()
        If _liquidList Is Nothing Then Return Nothing
        For Each e As LiquidEntry In _liquidList
            If String.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase) Then Return e
        Next
        Return Nothing
    End Function

    ''' <summary>电池类设备（存档里见过 / id 明显是电池的）。</summary>
    Private Shared Function LooksLikeBatteryDevice(id As String) As Boolean
        If String.IsNullOrEmpty(id) Then Return False
        Dim s As String = id.ToLowerInvariant()
        If s.Contains("battery") Then Return True
        For Each k As String In New String() {"manualdefibrillator", "autopump", "defibrillator", "flashlight", "radio", "drill", "saw", "lamp"}
            If s = k Then Return True
        Next
        Return False
    End Function

    ''' <summary>按物品类型布置状态区：有组件就照抄，没有就按类型给默认值；都不是就隐藏。</summary>
    Private Sub SetupState(id As String, comp As Dictionary(Of String, Object))
        LoadLiquids()
        PnlState.Children.Clear()
        If BdState IsNot Nothing Then BdState.Visibility = Visibility.Visible
        _liquidRows.Clear()
        _batteryType = Nothing
        _batteryCap = Nothing
        _extra.Clear()

        Dim hasComp As Boolean = (comp IsNot Nothing AndAlso comp.Count > 0)
        If hasComp Then
            LoadComp(comp)
            LabState.Text = "状态（这件物品原有的）"
            Return
        End If

        Dim canBattery As Boolean = ModItemCaps.HasBattery(id)
        Dim canLiquid As Boolean = ModItemCaps.HasLiquid(id)
        If canBattery Then AddBatteryRow(100, "mediumbattery")
        If canLiquid Then
            ' 用物品自己的默认液体（血袋→redblood、盐水袋→saline），查不到才退 water
            Dim defLiq As String = ModItemDefaults.DefaultLiquid(id)
            AddLiquidRow(defLiq, 100)
        End If
        If canBattery AndAlso canLiquid Then
            LabState.Text = "状态：电池 + 液体（游戏里两项都能装）"
        ElseIf canBattery Then
            LabState.Text = "状态：电池（游戏里这件物品带 BatteryItem）"
        ElseIf canLiquid Then
            LabState.Text = "状态：液体（游戏里这件物品带 WaterContainerItem）"
        Else
            LabState.Text = "状态：这件物品没有电池 / 液体状态"
        End If
    End Sub
    Private Sub LoadComp(comp As Dictionary(Of String, Object))
        If comp Is Nothing OrElse comp.Count = 0 Then Return
        For Each kv As KeyValuePair(Of String, Object) In comp
            Dim d As Dictionary(Of String, Object) = TryCast(kv.Value, Dictionary(Of String, Object))
            If kv.Key.StartsWith("BatteryItem", StringComparison.OrdinalIgnoreCase) Then
                AddBatteryRow(DblOf2(d, "maxCharge", 100), StrOf2(d, "batteryType", "mediumbattery"))
            ElseIf kv.Key.StartsWith("WaterContainerItem", StringComparison.OrdinalIgnoreCase) Then
                Dim arr As Object() = Nothing
                If d IsNot Nothing AndAlso d.ContainsKey("stack") Then arr = TryCast(d("stack"), Object())
                If arr IsNot Nothing Then
                    For Each o As Object In arr
                        Dim s As Dictionary(Of String, Object) = TryCast(o, Dictionary(Of String, Object))
                        AddLiquidRow(StrOf2(s, "liquidId", "water"), DblOf2(s, "amount", 100))
                    Next
                End If
            Else
                _extra(kv.Key) = kv.Value
            End If
        Next
    End Sub

    Private Sub AddBatteryRow(maxCharge As Double, btype As String)
        If _batteryType IsNot Nothing Then Return
        Dim g As New Grid()
        g.Margin = New Thickness(0, 0, 0, 6)
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(64)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim lab As New TextBlock()
        lab.Text = "电池规格"
        lab.FontSize = 11
        lab.VerticalAlignment = VerticalAlignment.Center
        lab.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        g.Children.Add(lab)

        _batteryType = New ComboBox()
        _batteryType.MinHeight = 28
        _batteryType.Items.Add("小号电池 · 容量 50")
        _batteryType.Items.Add("中号电池 · 容量 100")
        _batteryType.Items.Add("大号电池 · 容量 300")
        Dim wi As Integer = 1
        If btype.Equals("smallbattery", StringComparison.OrdinalIgnoreCase) Then wi = 0
        If btype.Equals("largebattery", StringComparison.OrdinalIgnoreCase) Then wi = 2
        _batteryType.SelectedIndex = wi
        _batteryType.ToolTip = "电池规格决定容量：小 50 / 中 100 / 大 300（游戏里 maxCharge）"
        Grid.SetColumn(_batteryType, 1)
        g.Children.Add(_batteryType)

        Dim cap As New TextBlock()
        cap.FontSize = 10
        cap.VerticalAlignment = VerticalAlignment.Center
        cap.Margin = New Thickness(10, 0, 10, 0)
        cap.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        Grid.SetColumn(cap, 2)
        g.Children.Add(cap)

        Dim del As New Button()
        del.Content = "×"
        del.Width = 26
        del.MinHeight = 26
        del.Margin = New Thickness(6, 0, 0, 0)
        del.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        AddHandler del.Click, Sub(s As Object, e As RoutedEventArgs)
                                  PnlState.Children.Remove(g)
                                  _batteryType = Nothing
                                  _batteryCap = Nothing
                                  UpdateCondTitle()
                              End Sub
        Grid.SetColumn(del, 3)
        g.Children.Add(del)

        _batteryCap = cap
        AddHandler _batteryType.SelectionChanged, Sub(s As Object, e As SelectionChangedEventArgs) UpdateCondTitle()
        UpdateCondTitle()
        PnlState.Children.Add(g)
    End Sub

    ''' <summary>电池设备：耐久滑块其实就是电量，标题和单位跟着变。</summary>
    Private Sub UpdateCondTitle()
        If LabCondTitle Is Nothing Then Return
        If _batteryType Is Nothing Then
            LabCondTitle.Text = "耐久"
            If _batteryCap IsNot Nothing Then _batteryCap.Text = ""
            Return
        End If
        Dim capp As Double = BatteryCapacity()
        Dim pct As Double = If(SldCond Is Nothing, 100, SldCond.Value)
        LabCondTitle.Text = "电量（耐久同一字段）"
        If _batteryCap IsNot Nothing Then _batteryCap.Text = "当前约 " & Math.Round(capp * pct / 100) & " / " & capp
    End Sub

    ''' <summary>规格对应的容量，来自游戏：小 50 / 中 100 / 大 300。</summary>
    Private Function BatteryCapacity() As Double
        If _batteryType Is Nothing Then Return 100
        Select Case _batteryType.SelectedIndex
            Case 0 : Return 50
            Case 2 : Return 300
            Case Else : Return 100
        End Select
    End Function

    Private Function BatteryTypeId() As String
        If _batteryType Is Nothing Then Return "mediumbattery"
        Select Case _batteryType.SelectedIndex
            Case 0 : Return "smallbattery"
            Case 2 : Return "largebattery"
            Case Else : Return "mediumbattery"
        End Select
    End Function
    Private Sub AddLiquidRow(liquidId As String, amount As Double)
        Dim g As New Grid()
        g.Margin = New Thickness(0, 0, 0, 6)
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(70)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(52)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(80)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim lab As New TextBlock()
        lab.Text = "液体"
        lab.FontSize = 11
        lab.VerticalAlignment = VerticalAlignment.Center
        lab.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        g.Children.Add(lab)

        Dim cmb As New ComboBox()
        cmb.MinHeight = 28
        cmb.ItemsSource = _liquidList
        cmb.ToolTip = "点开挑液体；默认就是这件物品本身的液体"
        Dim sel As LiquidEntry = FindLiquid(liquidId)
        If sel Is Nothing AndAlso Not String.IsNullOrEmpty(liquidId) Then
            ' 名单里没有（模组液体/新液体）：临时插一条，原样保留，别悄悄改成水
            Dim unknown As New LiquidEntry()
            unknown.Id = liquidId
            unknown.Zh = liquidId & "（名单外）"
            _liquidList.Add(unknown)
            sel = unknown
        End If
        If sel Is Nothing Then sel = FindLiquid("water")
        If sel IsNot Nothing Then
            cmb.SelectedItem = sel
        ElseIf _liquidList IsNot Nothing AndAlso _liquidList.Count > 0 Then
            cmb.SelectedIndex = 0
        End If
        Grid.SetColumn(cmb, 1)
        g.Children.Add(cmb)

        Dim unit As New TextBlock()
        unit.Text = "量"
        unit.FontSize = 10
        unit.Margin = New Thickness(4, 0, 6, 0)
        unit.VerticalAlignment = VerticalAlignment.Center
        unit.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        Grid.SetColumn(unit, 2)
        g.Children.Add(unit)

        Dim amtBox As New TextBox()
        amtBox.Text = amount.ToString("0")
        amtBox.MinHeight = 26
        amtBox.ToolTip = "毫升"
        Grid.SetColumn(amtBox, 3)
        g.Children.Add(amtBox)

        Dim del As New Button()
        del.Content = "×"
        del.Width = 26
        del.MinHeight = 26
        del.Margin = New Thickness(6, 0, 0, 0)
        del.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        AddHandler del.Click, Sub(s As Object, e As RoutedEventArgs)
                                  PnlState.Children.Remove(g)
                                  _liquidRows.RemoveAll(Function(r) r(0) Is g)
                              End Sub
        Grid.SetColumn(del, 4)
        g.Children.Add(del)

        _liquidRows.Add(New Object() {g, cmb, amtBox})
        PnlState.Children.Add(g)
    End Sub



    Private Function BuildComp() As Dictionary(Of String, Object)
        Dim res As New Dictionary(Of String, Object)()
        For Each kv As KeyValuePair(Of String, Object) In _extra
            res(kv.Key) = kv.Value
        Next
        If _batteryType IsNot Nothing Then
            Dim d As New Dictionary(Of String, Object)()
            d("maxCharge") = BatteryCapacity()
            d("batteryType") = BatteryTypeId()
            d("batteryWasFavourited") = False
            res(KeyBattery) = d
        End If
        If _liquidRows.Count > 0 Then
            Dim arr As New List(Of Object)()
            For Each r As Object() In _liquidRows
                Dim cmb As ComboBox = CType(r(1), ComboBox)
                Dim amtBox As TextBox = CType(r(2), TextBox)
                Dim ent As LiquidEntry = TryCast(cmb.SelectedItem, LiquidEntry)
                Dim lid As String = If(ent Is Nothing, "", ent.Id.Trim())
                If lid.Length = 0 Then Continue For
                Dim amt As Double = 0
                Double.TryParse(amtBox.Text.Trim(), Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, amt)
                Dim e1 As New Dictionary(Of String, Object)()
                e1("liquidId") = lid
                e1("amount") = amt
                arr.Add(e1)
            Next
            If arr.Count > 0 Then
                Dim d As New Dictionary(Of String, Object)()
                d("stack") = arr.ToArray()
                res(KeyLiquid) = d
            End If
        End If
        Return res
    End Function

    Private Sub BtnOk_Click(sender As Object, e As RoutedEventArgs)
        Dim ent As Entry = SelectedEntry()
        Dim id As String = If(ent Is Nothing, "", ent.Id)
        If id.Length = 0 AndAlso TxtSearch.Text.Trim().Length > 0 Then id = TxtSearch.Text.Trim()
        If id.Length = 0 Then
            MyMsg.Info(Me, "还没选物品", "在列表里挑一个，或者直接输入 id。")
            Return
        End If
        ResultId = id
        ResultCondition = SldCond.Value / 100.0
        ResultLabel = If(TxtLabel.Text, "").Trim()
        Dim w As String = ""
        If CmbWear.SelectedIndex > 0 Then
            Dim s As String = CStr(CmbWear.Items(CmbWear.SelectedIndex))
            If s.StartsWith("保留原值 ", StringComparison.Ordinal) Then
                w = s.Substring("保留原值 ".Length).Trim()
            Else
                Dim p As Integer = s.LastIndexOf(" "c)
                If p > 0 Then w = s.Substring(p + 1).Trim()
            End If
        End If
        ResultWear = w
        ResultComp = BuildComp()
        DialogResult = True
    End Sub

    Private Sub BtnCancel_Click(sender As Object, e As RoutedEventArgs)
        DialogResult = False
    End Sub

    Private Sub Win_Loaded(sender As Object, e As RoutedEventArgs)
        ' 打开就把光标放到搜索框，直接打字即可
        Try
            TxtSearch.Focus()
            TxtSearch.SelectAll()
        Catch ex As Exception
        End Try
    End Sub

    Private Sub Win_KeyDown(sender As Object, e As System.Windows.Input.KeyEventArgs)
        If e.Key = System.Windows.Input.Key.Escape Then
            DialogResult = False
            e.Handled = True
        ElseIf e.Key = System.Windows.Input.Key.Enter Then
            ' 在列表里按回车 = 点确定
            If TypeOf System.Windows.Input.Keyboard.FocusedElement Is ListBox OrElse TypeOf System.Windows.Input.Keyboard.FocusedElement Is ComboBox Then
                BtnOk_Click(Me, New RoutedEventArgs())
                e.Handled = True
            End If
        End If
    End Sub

    Private Sub LstItems_DoubleClick(sender As Object, e As System.Windows.Input.MouseButtonEventArgs)
        BtnOk_Click(Me, New RoutedEventArgs())
        e.Handled = True
    End Sub
End Class
