Imports System.Windows
Imports System.Windows.Input
Imports System.Windows.Controls
Imports System.Windows.Media

''' <summary>
''' 存档详情：身体状态 / 背包 / 地图数据 / 其他 四个板块。
''' 背包里每个容器占一行，行上直接显示容器自身耐久，点开才看里面的东西。
''' </summary>
Public Class WinSaveDetail
    Private ReadOnly _s As SaveSlotInfo
    Private _session As SaveEditSession = Nothing
    Private _clip As List(Of Dictionary(Of String, Object)) = Nothing
    Private _clipComps As List(Of Dictionary(Of String, Object)) = Nothing
    Private ReadOnly _editEnabled As Boolean = (ModMain.Config IsNot Nothing AndAlso ModMain.Config.AllowSaveEdit AndAlso ModMain.Config.SaveEditUnlocked())
    Private _status As TextBlock = Nothing

    Private Class Spec
        Public Key As String = ""
        Public Label As String = ""
        Public Unit As String = ""
        Public Max As Double = 100
        Public OkLow As Double = -1
        Public OkHigh As Double = -1
    End Class

    Public Sub New(s As SaveSlotInfo)
        InitializeComponent()
        _s = s
        If _s Is Nothing Then Return
        Title = "存档详情 · " & _s.DisplayName()
        LabTitle.Text = _s.DisplayName()
        Dim head As String = _s.FileName & "　·　" & ModBase.HumanSize(_s.SizeBytes)
        If _s.LastWrite > DateTime.MinValue Then head &= "　·　修改于 " & _s.LastWrite.ToString("yyyy-MM-dd HH:mm")
        If _s.ParseError.Length > 0 Then head &= "　·　解析问题：" & _s.ParseError
        LabPath.Text = head
        BuildBody()
        BuildBag()
        BuildMap()
        If _editEnabled Then BuildOtherEditable() Else BuildOther(True)
    End Sub

    ' ======================= 通用 =======================

    Private Shared Function SectionTitle(text As String) As FrameworkElement
        Dim t As New TextBlock()
        t.Text = text
        t.FontSize = 12
        t.FontWeight = FontWeights.SemiBold
        t.Margin = New Thickness(0, 16, 0, 8)
        Return t
    End Function

    Private Shared Function Hint(text As String) As FrameworkElement
        Dim t As New TextBlock()
        t.Text = text
        t.FontSize = 11
        t.TextWrapping = TextWrapping.Wrap
        t.Margin = New Thickness(0, 4, 0, 0)
        t.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        Return t
    End Function

    Private Shared Sub AddField(parent As Panel, label As String, value As String, Optional width As Double = 150, Optional accent As Boolean = False)
        Dim box As New StackPanel()
        box.Width = width
        box.Margin = New Thickness(0, 0, 12, 14)
        Dim l As New TextBlock()
        l.Text = label
        l.FontSize = 10
        l.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        box.Children.Add(l)
        Dim v As New TextBlock()
        v.Text = If(String.IsNullOrEmpty(value), "—", value)
        v.FontSize = If(accent, 14, 13)
        v.Margin = New Thickness(0, 3, 0, 0)
        v.TextTrimming = TextTrimming.CharacterEllipsis
        If accent Then v.FontWeight = FontWeights.SemiBold
        box.Children.Add(v)
        parent.Children.Add(box)
    End Sub

    Private Shared Function Chip(text As String, fgKey As String, bgKey As String) As FrameworkElement
        Dim b As New Border()
        b.CornerRadius = New CornerRadius(4)
        b.Padding = New Thickness(8, 3, 8, 3)
        b.Margin = New Thickness(0, 0, 6, 6)
        b.SetResourceReference(Border.BackgroundProperty, bgKey)
        Dim t As New TextBlock()
        t.FontSize = 11
        t.Text = text
        t.SetResourceReference(TextBlock.ForegroundProperty, fgKey)
        b.Child = t
        Return b
    End Function

    Private Shared Function MakeBar(value As Double, max As Double, brushKey As String) As ProgressBar
        Dim pb As New ProgressBar()
        pb.Height = 4
        pb.Margin = New Thickness(0, 4, 0, 0)
        pb.Minimum = 0
        pb.Maximum = If(max <= 0, 100, max)
        pb.Value = Math.Max(0, Math.Min(pb.Maximum, value))
        pb.Foreground = CType(Application.Current.Resources(brushKey), Brush)
        pb.Background = CType(Application.Current.Resources("BrushHover"), Brush)
        pb.BorderThickness = New Thickness(0)
        Return pb
    End Function

    Private Shared Function BrushFor(value As Double, sp As Spec) As String
        If sp.OkLow < 0 AndAlso sp.OkHigh < 0 Then Return "BrushAccent"
        Dim lowOk As Boolean = (sp.OkLow < 0) OrElse (value >= sp.OkLow)
        Dim highOk As Boolean = (sp.OkHigh < 0) OrElse (value <= sp.OkHigh)
        If lowOk AndAlso highOk Then Return "BrushAccent"
        Dim dev As Double = 0
        If Not lowOk Then dev = (sp.OkLow - value) / Math.Max(1, sp.OkLow)
        If Not highOk Then dev = Math.Max(dev, (value - sp.OkHigh) / Math.Max(1, sp.OkHigh))
        Return If(dev > 0.3, "BrushWarn", "BrushAccent")
    End Function

    Private Shared Function FormatNum(v As Double) As String
        If Math.Abs(v) >= 100 Then Return Math.Round(v).ToString()
        If Math.Abs(v - Math.Round(v)) < 0.05 Then Return Math.Round(v).ToString()
        Return Math.Round(v, 1).ToString()
    End Function

    Private Shared Function GaugeRow(sp As Spec, value As Double) As FrameworkElement
        Dim box As New StackPanel()
        box.Width = 200
        box.Margin = New Thickness(0, 0, 16, 14)
        Dim head As New Grid()
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        Dim l As New TextBlock()
        l.Text = sp.Label
        l.FontSize = 11
        l.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        head.Children.Add(l)
        Dim v As New TextBlock()
        v.Text = FormatNum(value) & sp.Unit
        v.FontSize = 12
        v.FontWeight = FontWeights.SemiBold
        Grid.SetColumn(v, 1)
        v.SetResourceReference(TextBlock.ForegroundProperty, BrushFor(value, sp))
        head.Children.Add(v)
        box.Children.Add(head)
        box.Children.Add(MakeBar(value, sp.Max, BrushFor(value, sp)))
        Return box
    End Function

    ' ======================= 身体状态 =======================

    Private Shared Function VitalSpecs() As Spec()
        Return New Spec() {
            New Spec With {.Key = "bloodOxygen", .Label = "血氧", .Unit = "%", .Max = 100, .OkLow = 90},
            New Spec With {.Key = "heartRate", .Label = "心率", .Unit = " bpm", .Max = 200, .OkLow = 50, .OkHigh = 130},
            New Spec With {.Key = "bloodPressure", .Label = "血压", .Max = 220, .OkLow = 80, .OkHigh = 150},
            New Spec With {.Key = "temperature", .Label = "体温", .Unit = " °C", .Max = 45, .OkLow = 35, .OkHigh = 38},
            New Spec With {.Key = "consciousness", .Label = "意识", .Max = 100, .OkLow = 60},
            New Spec With {.Key = "bloodVolume", .Label = "血量", .Max = 120, .OkLow = 60}
        }
    End Function

    Private Shared Function VitalCard(sp As Spec, value As Double) As FrameworkElement
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 8, 12, 8)
        card.Margin = New Thickness(0, 0, 8, 10)
        card.Width = 140
        Dim box As New StackPanel()
        Dim l As New TextBlock()
        l.Text = sp.Label
        l.FontSize = 10
        l.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        box.Children.Add(l)
        Dim v As New TextBlock()
        v.Text = FormatNum(value) & sp.Unit
        v.FontSize = 17
        v.FontWeight = FontWeights.Bold
        v.Margin = New Thickness(0, 1, 0, 0)
        v.SetResourceReference(TextBlock.ForegroundProperty, BrushFor(value, sp))
        box.Children.Add(v)
        box.Children.Add(MakeBar(value, sp.Max, BrushFor(value, sp)))
        card.Child = box
        Return card
    End Function

    Private Sub BuildBody()
        If _editEnabled AndAlso BuildBodyEditable() Then Return
        If Not _s.Parsed Then
            PanelBody.Children.Add(Hint("这个存档没有解析出身体数据（可能存档结构变了，或者文件不完整）。"))
            Return
        End If

        PanelBody.Children.Add(SectionTitle("生命体征"))
        Dim vitals As New WrapPanel()
        For Each sp As Spec In VitalSpecs()
            If _s.Body.ContainsKey(sp.Key) Then vitals.Children.Add(VitalCard(sp, _s.Body(sp.Key)))
        Next
        PanelBody.Children.Add(vitals)

        AddGroup("循环系统", New Spec() {
            New Spec With {.Key = "bloodVolume", .Label = "血量", .Max = 120, .OkLow = 60},
            New Spec With {.Key = "heartRate", .Label = "心率", .Unit = " bpm", .Max = 200, .OkLow = 50, .OkHigh = 130},
            New Spec With {.Key = "bloodPressure", .Label = "血压", .Max = 220, .OkLow = 80, .OkHigh = 150},
            New Spec With {.Key = "fibrillationProgress", .Label = "心室颤动", .Max = 100, .OkLow = 0, .OkHigh = 5},
            New Spec With {.Key = "bloodViscosity", .Label = "血液黏度", .Max = 100},
            New Spec With {.Key = "internalBleeding", .Label = "内出血", .Max = 100, .OkLow = 0, .OkHigh = 5},
            New Spec With {.Key = "hemothorax", .Label = "血胸", .Max = 100, .OkLow = 0, .OkHigh = 5},
            New Spec With {.Key = "septicShock", .Label = "感染性休克", .Max = 100, .OkLow = 0, .OkHigh = 5},
            New Spec With {.Key = "strokeAmount", .Label = "中风", .Max = 100, .OkLow = 0, .OkHigh = 5}
        })
        AddGroup("呼吸系统", New Spec() {
            New Spec With {.Key = "bloodOxygen", .Label = "血氧", .Unit = "%", .Max = 100, .OkLow = 90},
            New Spec With {.Key = "respiratoryRate", .Label = "呼吸频率", .Max = 200}
        })
        AddGroup("神经系统", New Spec() {
            New Spec With {.Key = "brainHealth", .Label = "脑健康", .Max = 100, .OkLow = 60},
            New Spec With {.Key = "consciousness", .Label = "意识", .Max = 100, .OkLow = 60},
            New Spec With {.Key = "shock", .Label = "休克", .Max = 100, .OkLow = 0, .OkHigh = 10},
            New Spec With {.Key = "painShock", .Label = "疼痛休克", .Max = 100, .OkLow = 0, .OkHigh = 10},
            New Spec With {.Key = "hearingLoss", .Label = "听力损失", .Max = 100, .OkLow = 0, .OkHigh = 20},
            New Spec With {.Key = "desensitizedMult", .Label = "麻木程度", .Max = 1}
        })
        AddGroup("代谢与状态", New Spec() {
            New Spec With {.Key = "hunger", .Label = "饥饿", .Max = 150},
            New Spec With {.Key = "thirst", .Label = "口渴", .Max = 150},
            New Spec With {.Key = "stamina", .Label = "体力", .Max = 120},
            New Spec With {.Key = "energy", .Label = "精力", .Max = 100},
            New Spec With {.Key = "adrenaline", .Label = "肾上腺素", .Max = 100},
            New Spec With {.Key = "caffeinated", .Label = "咖啡因", .Max = 100},
            New Spec With {.Key = "weightOffset", .Label = "体重偏差", .Max = 50}
        })
        AddGroup("免疫与感染", New Spec() {
            New Spec With {.Key = "sicknessAmount", .Label = "疾病", .Max = 100, .OkLow = 0, .OkHigh = 20},
            New Spec With {.Key = "immunity", .Label = "免疫力", .Max = 300},
            New Spec With {.Key = "radiationSickness", .Label = "辐射病", .Max = 100, .OkLow = 0, .OkHigh = 5},
            New Spec With {.Key = "venomCurrent", .Label = "毒素", .Max = 100, .OkLow = 0, .OkHigh = 5},
            New Spec With {.Key = "traumaAmount", .Label = "创伤", .Max = 100, .OkLow = 0, .OkHigh = 10},
            New Spec With {.Key = "antibioticImmunityTime", .Label = "抗生素耐受", .Max = 100}
        })
        AddGroup("精神与环境", New Spec() {
            New Spec With {.Key = "happiness", .Label = "心情", .Max = 100},
            New Spec With {.Key = "corpsesSeen", .Label = "见过尸体", .Max = 100},
            New Spec With {.Key = "wetness", .Label = "潮湿", .Max = 100},
            New Spec With {.Key = "dirtyness", .Label = "脏污", .Max = 100},
            New Spec With {.Key = "snowAmount", .Label = "积雪", .Max = 100}
        })

        PanelBody.Children.Add(SectionTitle("异常标记"))
        Dim flags As New List(Of String)()
        For Each kv As KeyValuePair(Of String, Boolean) In _s.BodyFlags
            If Not kv.Value Then Continue For
            If kv.Key.Equals("strokes", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim label As String = If(FlagNames.ContainsKey(kv.Key), FlagNames(kv.Key), kv.Key)
            If Not flags.Contains(label) Then flags.Add(label)
        Next
        Dim flagWrap As New WrapPanel()
        If flags.Count = 0 Then
            flagWrap.Children.Add(Chip("无", "BrushAccent", "BrushAccentSoft"))
        Else
            For Each name As String In flags
                flagWrap.Children.Add(Chip(name, "BrushWarn", "BrushHover"))
            Next
        End If
        PanelBody.Children.Add(flagWrap)

        If _s.Limbs.Count > 0 Then
            Dim bad As Integer = 0
            For Each lb As LimbInfo In _s.Limbs
                If lb.Severity() > 0 Then bad += 1
            Next
            PanelBody.Children.Add(SectionTitle("肢体（" & _s.Limbs.Count & " 个部位）" & If(bad = 0, "　全部正常", "　" & bad & " 个有伤")))
            Dim limbWrap As New WrapPanel()
            For Each lb As LimbInfo In _s.Limbs
                limbWrap.Children.Add(BuildLimb(lb))
            Next
            PanelBody.Children.Add(limbWrap)
            PanelBody.Children.Add(Hint("部位编号是存档里的顺序；游戏没有把部位名称写进存档。"))
        End If
    End Sub

    Private Sub AddGroup(title As String, specs As Spec())
        Dim present As New List(Of Spec)()
        For Each sp As Spec In specs
            If _s.Body.ContainsKey(sp.Key) Then present.Add(sp)
        Next
        If present.Count = 0 Then Return
        PanelBody.Children.Add(SectionTitle(title))
        Dim wrap As New WrapPanel()
        For Each sp As Spec In present
            wrap.Children.Add(GaugeRow(sp, _s.Body(sp.Key)))
        Next
        PanelBody.Children.Add(wrap)
    End Sub

    Private Shared ReadOnly FlagNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase) From {
        {"fibrillationForced", "心室颤动（强制）"}, {"disfigured", "已毁容"},
        {"eyeGone", "一只眼失明"}, {"bothEyesGone", "双目失明"},
        {"hasPulmonaryEmbolism", "肺栓塞"}, {"usedNeuralBooster", "用过神经增强剂"},
        {"succesfullyRolledLastStand", "触发过背水一战"}, {"triedRollingLastStand", "尝试过背水一战"}
    }

    Private Shared Function BuildLimb(lb As LimbInfo) As FrameworkElement
        Dim card As New MyCard()
        card.Width = 92
        card.Padding = New Thickness(8, 6, 8, 6)
        card.Margin = New Thickness(0, 0, 8, 8)
        Dim box As New StackPanel()
        Dim top As New Grid()
        top.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        top.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        Dim n As New TextBlock()
        n.Text = ModLimbNames.Tag(lb.Index)
        n.ToolTip = ModLimbNames.Raw(lb.Index)
        n.FontSize = 11
        n.FontWeight = FontWeights.SemiBold
        top.Children.Add(n)
        Dim dot As New Border()
        dot.Width = 6
        dot.Height = 6
        dot.CornerRadius = New CornerRadius(3)
        dot.VerticalAlignment = VerticalAlignment.Center
        dot.Background = CType(Application.Current.Resources(If(lb.Severity() >= 2, "BrushWarn", "BrushAccent")), Brush)
        Grid.SetColumn(dot, 1)
        top.Children.Add(dot)
        box.Children.Add(top)
        Dim issue As String = If(lb.Dismembered, "截肢", lb.WorstIssue())
        Dim s As New TextBlock()
        s.Text = If(issue.Length > 0, issue, "正常")
        s.FontSize = 10
        s.Margin = New Thickness(0, 2, 0, 0)
        s.SetResourceReference(TextBlock.ForegroundProperty, If(issue.Length > 0, "BrushWarn", "BrushSub"))
        box.Children.Add(s)
        Dim hp As New TextBlock()
        hp.Text = "皮 " & Math.Round(lb.SkinHealth) & " 肉 " & Math.Round(lb.MuscleHealth)
        hp.FontSize = 9
        hp.Margin = New Thickness(0, 3, 0, 0)
        hp.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        box.Children.Add(hp)
        card.Child = box
        Return card
    End Function

    ' ======================= 身体状态（编辑模式） =======================

    Private ReadOnly _specByKey As New Dictionary(Of String, Spec)(StringComparer.OrdinalIgnoreCase)

    Private Function BuildBodyEditable() As Boolean
        If _session Is Nothing Then
            Try
                _session = SaveEditSession.Open(_s.FilePath)
            Catch ex As Exception
                PanelBody.Children.Add(Hint("打开存档失败：" & ex.Message))
                Return True
            End Try
        End If
        PanelBody.Children.Clear()
        _specByKey.Clear()

        Dim head As New WrapPanel()
        head.Margin = New Thickness(0, 0, 0, 4)
        head.Children.Add(Chip("右键任意数值：修改", "BrushSub", "BrushHover"))
        Dim btnFlags As New Button()
        btnFlags.Content = "＋ 管理异常状态"
        btnFlags.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btnFlags.Margin = New Thickness(0, 0, 0, 4)
        AddHandler btnFlags.Click, Sub(s As Object, e As RoutedEventArgs) ShowBodyFlagsDialog()
        head.Children.Add(btnFlags)
        If _session.Dirty Then head.Children.Add(Chip("未保存 " & _session.ChangeCount & " 处", "BrushWarn", "BrushHover"))
        PanelBody.Children.Add(head)

        ' 「空洞」两个来源都要提示：bodyComponents 里的 MindwipeScript（喝药/补脑剂）与 runSettings.mindwiped（本局修饰）
        If _session.MindwipeActive() Then
            Dim wipeBar As New WrapPanel()
            wipeBar.Margin = New Thickness(0, 4, 0, 6)
            wipeBar.Children.Add(Chip("检测到 MindwipeScript.active = 真 → 这就是「空洞」", "BrushWarn", "BrushHover"))
            Dim btnClear As New Button()
            btnClear.Content = "清除空洞（删掉洗脑组件）"
            btnClear.Style = CType(Application.Current.Resources("BtnSmall"), Style)
            btnClear.Margin = New Thickness(0, 0, 0, 4)
            AddHandler btnClear.Click, Sub(s As Object, e As RoutedEventArgs)
                                          If _session.ClearMindwipe() Then
                                              MyHint.Show("已清掉洗脑组件，保存后空洞消失（智力要另外补）", "ok")
                                          Else
                                              MyHint.Show("没找到可清的组件", "warn")
                                          End If
                                          RefreshFooterAndBody()
                                      End Sub
            wipeBar.Children.Add(btnClear)
            PanelBody.Children.Add(wipeBar)
        End If

        If _session.GetRunBool("mindwiped") Then
            Dim warnBar As New WrapPanel()
            warnBar.Margin = New Thickness(0, 4, 0, 6)
            warnBar.Children.Add(Chip("检测到 mindwiped = 开 → 每层世界生成都会挂上「空洞」", "BrushWarn", "BrushHover"))
            Dim btnWipe As New Button()
            btnWipe.Content = "关掉 mindwiped（去除空洞）"
            btnWipe.Style = CType(Application.Current.Resources("BtnSmall"), Style)
            btnWipe.Margin = New Thickness(0, 0, 0, 4)
            AddHandler btnWipe.Click, Sub(s As Object, e As RoutedEventArgs)
                                          _session.SetRunSetting("mindwiped", False)
                                          MyHint.Show("已关闭 mindwiped，保存后重进一层即可消失", "ok")
                                          RefreshFooterAndBody()
                                      End Sub
            warnBar.Children.Add(btnWipe)
            PanelBody.Children.Add(warnBar)
        End If

        ' 生命体征
        PanelBody.Children.Add(SectionTitle("生命体征"))
        Dim vitals As New WrapPanel()
        For Each sp As Spec In VitalSpecs()
            _specByKey(sp.Key) = sp
            If Not _session.Body.ContainsKey(sp.Key) Then Continue For
            Dim v As Double = SafeDbl(_session.Body(sp.Key))
            Dim card As FrameworkElement = VitalCard(sp, v)
            AttachBodyMenu(card, sp.Key, sp.Label, If(sp.OkHigh > 0, sp.OkHigh * 2, sp.Max))
            vitals.Children.Add(card)
        Next
        PanelBody.Children.Add(vitals)

        AddGroupEdit("循环系统", New Spec() {
            New Spec With {.Key = "bloodVolume", .Label = "血量", .Max = 120},
            New Spec With {.Key = "heartRate", .Label = "心率", .Max = 200},
            New Spec With {.Key = "bloodPressure", .Label = "血压", .Max = 220},
            New Spec With {.Key = "fibrillationProgress", .Label = "心室颤动", .Max = 100},
            New Spec With {.Key = "bloodViscosity", .Label = "血液黏度", .Max = 100},
            New Spec With {.Key = "internalBleeding", .Label = "内出血", .Max = 100},
            New Spec With {.Key = "hemothorax", .Label = "血胸", .Max = 100},
            New Spec With {.Key = "septicShock", .Label = "感染性休克", .Max = 100},
            New Spec With {.Key = "strokeAmount", .Label = "中风", .Max = 100}
        })
        AddGroupEdit("呼吸系统", New Spec() {
            New Spec With {.Key = "bloodOxygen", .Label = "血氧", .Max = 100},
            New Spec With {.Key = "respiratoryRate", .Label = "呼吸频率", .Max = 200}
        })
        AddGroupEdit("神经系统", New Spec() {
            New Spec With {.Key = "brainHealth", .Label = "脑健康", .Max = 100},
            New Spec With {.Key = "consciousness", .Label = "意识", .Max = 100},
            New Spec With {.Key = "shock", .Label = "休克", .Max = 100},
            New Spec With {.Key = "painShock", .Label = "疼痛休克", .Max = 100},
            New Spec With {.Key = "hearingLoss", .Label = "听力损失", .Max = 100},
            New Spec With {.Key = "desensitizedMult", .Label = "麻木程度", .Max = 1}
        })
        AddGroupEdit("代谢与状态", New Spec() {
            New Spec With {.Key = "hunger", .Label = "饥饿", .Max = 150},
            New Spec With {.Key = "thirst", .Label = "口渴", .Max = 150},
            New Spec With {.Key = "stamina", .Label = "体力", .Max = 120},
            New Spec With {.Key = "energy", .Label = "精力", .Max = 100},
            New Spec With {.Key = "adrenaline", .Label = "肾上腺素", .Max = 100},
            New Spec With {.Key = "caffeinated", .Label = "咖啡因", .Max = 100},
            New Spec With {.Key = "weightOffset", .Label = "体重偏差", .Max = 50}
        })
        AddGroupEdit("免疫与感染", New Spec() {
            New Spec With {.Key = "sicknessAmount", .Label = "疾病", .Max = 100},
            New Spec With {.Key = "immunity", .Label = "免疫力", .Max = 300},
            New Spec With {.Key = "radiationSickness", .Label = "辐射病", .Max = 100},
            New Spec With {.Key = "venomCurrent", .Label = "毒素", .Max = 100},
            New Spec With {.Key = "traumaAmount", .Label = "创伤", .Max = 100},
            New Spec With {.Key = "antibioticImmunityTime", .Label = "抗生素耐受", .Max = 100}
        })
        AddGroupEdit("精神与环境", New Spec() {
            New Spec With {.Key = "happiness", .Label = "心情", .Max = 100},
            New Spec With {.Key = "corpsesSeen", .Label = "见过尸体", .Max = 100},
            New Spec With {.Key = "wetness", .Label = "潮湿", .Max = 100},
            New Spec With {.Key = "dirtyness", .Label = "脏污", .Max = 100},
            New Spec With {.Key = "snowAmount", .Label = "积雪", .Max = 100}
        })

        ' 布尔状态
        Dim flags As New List(Of KeyValuePair(Of String, Object))()
        For Each kv As KeyValuePair(Of String, Object) In _session.Body
            If TypeOf kv.Value Is Boolean AndAlso CBool(kv.Value) Then flags.Add(kv)
        Next
        PanelBody.Children.Add(SectionTitle("异常标记（右键关掉单个）"))
        Dim flagWrap As New WrapPanel()
        If flags.Count = 0 Then
            flagWrap.Children.Add(Chip("无", "BrushAccent", "BrushAccentSoft"))
        Else
            For Each kv As KeyValuePair(Of String, Object) In flags
                Dim label As String = If(FlagNames.ContainsKey(kv.Key), FlagNames(kv.Key), kv.Key)
                Dim chipEl As FrameworkElement = Chip(label, "BrushWarn", "BrushHover")
                Dim keyName As String = kv.Key
                Dim cm As New ContextMenu()
                Dim mi As New MenuItem()
                mi.Header = "关掉这个状态"
                AddHandler mi.Click, Sub(s As Object, e As RoutedEventArgs)
                                           _session.SetBody(keyName, False)
                                           RefreshFooterAndBody()
                                       End Sub
                cm.Items.Add(mi)
                chipEl.ContextMenu = cm
                flagWrap.Children.Add(chipEl)
            Next
        End If
        PanelBody.Children.Add(flagWrap)

        ' 肢体
        If _session.Limbs.Count > 0 Then
            PanelBody.Children.Add(SectionTitle("肢体（" & _session.Limbs.Count & " 个部位，点卡片编辑）"))
            Dim wrap As New WrapPanel()
            For i As Integer = 0 To _session.Limbs.Count - 1
                wrap.Children.Add(BuildLimbEdit(i))
            Next
            PanelBody.Children.Add(wrap)
        End If

        RefreshEditFooter()
        Return True
    End Function

    Private Shared Function SafeDbl(v As Object) As Double
        Try
            Return Convert.ToDouble(v, Globalization.CultureInfo.InvariantCulture)
        Catch ex As Exception
            Return 0
        End Try
    End Function

    ''' <summary>实测过的游戏内表现（写进勾选框后面，避免用户以为是开关）。</summary>
    Private Shared Function FlagEffect(key As String) As String
        Select Case key.ToLowerInvariant()
            Case "disfigured" : Return "　· 游戏内可见：下巴/脸部断裂"
            Case "eyegone" : Return "　· 游戏内可见：单眼变橙"
            Case "botheyesgone" : Return "　· 游戏内可见：双眼变橙、画面变暗"
            Case "fibrillationforced" : Return "　· 不直接触发室颤（要搭配 fibrillationProgress）"
            Case "haspulmonaryembolism" : Return "　· 实测无可见变化"
            Case "usedneuralbooster" : Return "　· 历史记录，无可见变化"
            Case "succesfullyrolledlaststand" : Return "　· 历史记录，无可见变化"
            Case "triedrollinglaststand" : Return "　· 历史记录，无可见变化"
            Case Else : Return ""
        End Select
    End Function

    ''' <summary>打开「管理异常状态」窗口：8 个可存档的布尔标记，勾选即可开关。</summary>
    Private Sub ShowBodyFlagsDialog()
        Dim w As New Window()
        w.Title = "异常状态"
        w.Width = 360
        w.SizeToContent = SizeToContent.Height
        w.WindowStartupLocation = WindowStartupLocation.CenterOwner
        w.Owner = Me
        w.Background = CType(Application.Current.Resources("BrushBg"), Brush)
        w.Foreground = CType(Application.Current.Resources("BrushText"), Brush)

        Dim root As New StackPanel()
        root.Margin = New Thickness(16)
        w.Content = root

        Dim tip As New TextBlock()
        tip.Text = "勾上 = 打开该状态，取消 = 关掉。这些是存档里真正存着的布尔字段。"
        tip.FontSize = 10
        tip.TextWrapping = TextWrapping.Wrap
        tip.Margin = New Thickness(0, 0, 0, 10)
        tip.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        root.Children.Add(tip)

        Dim checks As New List(Of Object())
        For Each kv As KeyValuePair(Of String, String) In FlagNames
            Dim cb As New CheckBox()
            cb.Content = kv.Value & "　(" & kv.Key & ")" & FlagEffect(kv.Key)
            cb.ToolTip = kv.Key & FlagEffect(kv.Key).Replace("　· ", vbLf)
            cb.Margin = New Thickness(0, 4, 0, 4)
            cb.FontSize = 12
            Dim cur As Boolean = False
            If _session.Body.ContainsKey(kv.Key) Then
                Try : cur = CBool(_session.Body(kv.Key)) : Catch ex As Exception : End Try
            End If
            cb.IsChecked = cur
            root.Children.Add(cb)
            checks.Add(New Object() {kv.Key, cb})
        Next

        Dim bar As New StackPanel()
        bar.Orientation = Orientation.Horizontal
        bar.HorizontalAlignment = HorizontalAlignment.Right
        bar.Margin = New Thickness(0, 12, 0, 0)
        Dim btnCancel As New Button()
        btnCancel.Content = "取消"
        btnCancel.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btnCancel.Margin = New Thickness(0, 0, 8, 0)
        AddHandler btnCancel.Click, Sub(s As Object, e As RoutedEventArgs) w.Close()
        bar.Children.Add(btnCancel)
        Dim btnOk As New Button()
        btnOk.Content = "应用"
        btnOk.Style = CType(Application.Current.Resources("BtnSmall"), Style)
        AddHandler btnOk.Click, Sub(s As Object, e As RoutedEventArgs)
                                     For Each it As Object() In checks
                                         Dim key As String = CStr(it(0))
                                         Dim cb As CheckBox = CType(it(1), CheckBox)
                                         Dim want As Boolean = If(cb.IsChecked, False)
                                         Dim had As Boolean = False
                                         If _session.Body.ContainsKey(key) Then
                                             Try : had = CBool(_session.Body(key)) : Catch ex As Exception : End Try
                                         End If
                                         If want <> had Then _session.SetBody(key, want)
                                     Next
                                     w.Close()
                                     RefreshFooterAndBody()
                                 End Sub
        bar.Children.Add(btnOk)
        root.Children.Add(bar)
        w.ShowDialog()
    End Sub

    Private Sub AddGroupEdit(title As String, specs As Spec())
        Dim present As New List(Of Spec)()
        For Each sp As Spec In specs
            _specByKey(sp.Key) = sp
            If _session.Body.ContainsKey(sp.Key) Then present.Add(sp)
        Next
        If present.Count = 0 Then Return
        PanelBody.Children.Add(SectionTitle(title))
        Dim wrap As New WrapPanel()
        For Each sp As Spec In present
            Dim v As Double = SafeDbl(_session.Body(sp.Key))
            Dim row As FrameworkElement = GaugeRow(sp, v)
            AttachBodyMenu(row, sp.Key, sp.Label, If(sp.Max > 0, sp.Max, 1000))
            wrap.Children.Add(row)
        Next
        PanelBody.Children.Add(wrap)
    End Sub

    Private Sub AttachBodyMenu(el As FrameworkElement, key As String, label As String, max As Double)
        Dim cm As New ContextMenu()
        Dim mi As New MenuItem()
        mi.Header = "修改数值…"
        AddHandler mi.Click, Sub(s As Object, e As RoutedEventArgs)
                                   Dim cur As Double = SafeDbl(_session.Body(key))
                                   Dim dlg As New WinValueEdit(label & "（" & key & "）", cur, 0, If(max <= 0, 1000, max))
                                   dlg.Owner = Me
                                   If dlg.ShowDialog() = True Then
                                       _session.SetBody(key, dlg.Result)
                                       RefreshFooterAndBody()
                                   End If
                               End Sub
        cm.Items.Add(mi)

        Dim miHalf As New MenuItem()
        miHalf.Header = "减半"
        AddHandler miHalf.Click, Sub(s As Object, e As RoutedEventArgs)
                                     _session.SetBody(key, Math.Round(SafeDbl(_session.Body(key)) / 2, 2))
                                     RefreshFooterAndBody()
                                 End Sub
        cm.Items.Add(miHalf)
        el.ContextMenu = cm
    End Sub

    Private Function BuildLimbEdit(index As Integer) As FrameworkElement
        Dim ld As Dictionary(Of String, Object) = _session.Limbs(index)
        Dim card As New MyCard()
        card.Width = 118
        card.Padding = New Thickness(8, 6, 8, 6)
        card.Margin = New Thickness(0, 0, 8, 8)

        Dim box As New StackPanel()
        Dim t As New TextBlock()
        t.Text = ModLimbNames.Tag(index)
        t.ToolTip = ModLimbNames.Raw(index)
        t.FontSize = 11
        t.FontWeight = FontWeights.SemiBold
        box.Children.Add(t)

        Dim skin As Double = SafeDbl(If(ld.ContainsKey("skinHealth"), ld("skinHealth"), 0))
        Dim muscle As Double = SafeDbl(If(ld.ContainsKey("muscleHealth"), ld("muscleHealth"), 0))
        Dim broken As Boolean = (ld.ContainsKey("broken") AndAlso CBool(ld("broken")))
        Dim infected As Boolean = (ld.ContainsKey("infected") AndAlso CBool(ld("infected")))

        Dim dismembered As Boolean = (ld.ContainsKey("dismembered") AndAlso CBool(ld("dismembered")))
        Dim splinted As Boolean = (ld.ContainsKey("splinted") AndAlso CBool(ld("splinted")))
        Dim bleed As Double = SafeDbl(If(ld.ContainsKey("bleedAmount"), ld("bleedAmount"), 0))
        Dim stateText As String = "正常"
        If dismembered Then
            stateText = "截肢"
        ElseIf broken Then
            stateText = "骨折"
        ElseIf infected Then
            stateText = "感染"
        ElseIf bleed > 0.05 AndAlso Not splinted Then
            stateText = "出血 " & Math.Round(bleed)
        ElseIf splinted Then
            stateText = "已包扎"
        End If
        Dim s As New TextBlock()
        s.Text = stateText & "　点击编辑 ›"
        s.FontSize = 10
        s.Margin = New Thickness(0, 2, 0, 0)
        s.SetResourceReference(TextBlock.ForegroundProperty, If(dismembered OrElse broken OrElse infected, "BrushWarn", "BrushSub"))
        box.Children.Add(s)

        Dim hp As New TextBlock()
        hp.Text = "皮 " & Math.Round(skin) & " 肉 " & Math.Round(muscle)
        hp.FontSize = 9
        hp.Margin = New Thickness(0, 3, 0, 0)
        hp.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        box.Children.Add(hp)

        card.Child = box

        Dim cm As New ContextMenu()
        Dim nums As New List(Of Object)()
        nums.Add(New Object() {"皮健康", "skinHealth", 0.0, 100.0})
        nums.Add(New Object() {"肉健康", "muscleHealth", 0.0, 100.0})
        nums.Add(New Object() {"疼痛", "pain", 0.0, 100.0})
        nums.Add(New Object() {"出血量", "bleedAmount", 0.0, 100.0})
        nums.Add(New Object() {"感染量", "infectionAmount", 0.0, 100.0})
        nums.Add(New Object() {"碎石", "shrapnel", 0.0, 50.0})
        For Each item As Object() In nums
            Dim mi As New MenuItem()
            mi.Header = "改" & CStr(item(0)) & "…"
            Dim key As String = CStr(item(1))
            Dim lo As Double = CDbl(item(2))
            Dim hi As Double = CDbl(item(3))
            AddHandler mi.Click, Sub(s2 As Object, e2 As RoutedEventArgs)
                                      Dim cur As Double = SafeDbl(If(ld.ContainsKey(key), ld(key), 0))
                                      Dim dlg As New WinValueEdit("肢体 #" & (index + 1) & " · " & CStr(item(0)), cur, lo, hi)
                                      dlg.Owner = Me
                                      If dlg.ShowDialog() = True Then
                                          _session.SetLimb(index, key, dlg.Result)
                                          RefreshFooterAndBody()
                                      End If
                                  End Sub
            cm.Items.Add(mi)
        Next
        cm.Items.Add(New Separator())
        For Each b As Object() In New Object()() {
                New Object() {"骨折", "broken"}, New Object() {"脱臼", "dislocated"},
                New Object() {"已包扎", "splinted"}, New Object() {"感染", "infected"},
                New Object() {"已止血", "blockedBleeding"}, New Object() {"截肢", "dismembered"}}
            Dim mi2 As New MenuItem()
            mi2.Header = CStr(b(0))
            Dim key2 As String = CStr(b(1))
            Dim cur2 As Boolean = (ld.ContainsKey(key2) AndAlso CBool(ld(key2)))
            mi2.IsCheckable = True
            mi2.IsChecked = cur2
            AddHandler mi2.Click, Sub(s3 As Object, e3 As RoutedEventArgs)
                                       _session.SetLimb(index, key2, Not cur2)
                                       RefreshFooterAndBody()
                                   End Sub
            cm.Items.Add(mi2)
        Next
        card.ContextMenu = cm
        card.Cursor = System.Windows.Input.Cursors.Hand
        AddHandler card.MouseLeftButtonUp, Sub(sender As Object, e As System.Windows.Input.MouseButtonEventArgs)
                                               Dim dlg As New WinLimbEdit(_session, index)
                                               dlg.Owner = Me
                                               dlg.ShowDialog()
                                               RefreshFooterAndBody()
                                           End Sub
        Return card
    End Function

    Private Sub RefreshFooterAndBody()
        RefreshEditFooter()
        If _editEnabled Then
            BuildBodyEditable()
        End If
    End Sub

    ' ======================= 背包 =======================

    Private Shared ReadOnly WearNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase) From {
        {"back", "背部"}, {"hands", "双手"}, {"thighback", "大腿后"}, {"thigh", "大腿"},
        {"head", "头部"}, {"torso", "躯干"}, {"feet", "脚部"}, {"shoulder", "肩部"},
        {"hand", "手部"}, {"waist", "腰部"}
    }

    Private Shared Function WearLabel(slotName As String) As String
        If Not String.IsNullOrEmpty(slotName) AndAlso WearNames.ContainsKey(slotName) Then Return WearNames(slotName)
        Return If(String.IsNullOrEmpty(slotName), "未知部位", slotName)
    End Function

    Private Shared Function IsContainerId(id As String) As Boolean
        If String.IsNullOrEmpty(id) Then Return False
        Return ModItemCaps.IsContainer(id)
    End Function

    Private Shared Function ItemName(it As ItemInfo) As String
        If it Is Nothing Then Return ""
        If it.Label IsNot Nothing AndAlso it.Label.Length > 0 Then Return it.Label
        Return ModGameText.LangText(it.Id)
    End Function

    Private Shared Function CompareItems(a As ItemInfo, b As ItemInfo) As Integer
        ' 穿戴的排前面，其次按耐久从低到高
        If a.Worn <> b.Worn Then Return If(a.Worn, -1, 1)
        Return a.Condition.CompareTo(b.Condition)
    End Function

    ''' <summary>整行一件物品：名字 + 耐久条 + 百分比。</summary>
    Private Shared Function BuildItemRow(it As ItemInfo) As FrameworkElement
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 7, 12, 7)
        card.Margin = New Thickness(0, 0, 0, 5)
        Dim g As New Grid()
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(160)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim rowLeft As New StackPanel()
        rowLeft.Orientation = Orientation.Horizontal
        Dim icon As FrameworkElement = ModGameIcon.MakeIcon(it.Id, 30)
        icon.VerticalAlignment = VerticalAlignment.Center
        icon.Margin = New Thickness(0, 0, 10, 0)
        rowLeft.Children.Add(icon)
        Dim textBox As New StackPanel()
        Dim t As New TextBlock()
        t.Text = If(it.Favourited, "★ " & ItemName(it), ItemName(it))
        t.FontSize = 12
        t.TextTrimming = TextTrimming.CharacterEllipsis
        t.ToolTip = it.Id
        textBox.Children.Add(t)
        Dim sub_ As New TextBlock()
        sub_.Text = it.Id & If(it.Worn, " · 穿在" & WearLabel(it.WearSlot), "")
        sub_.FontSize = 9
        sub_.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        textBox.Children.Add(sub_)
        rowLeft.Children.Add(textBox)
        g.Children.Add(rowLeft)

        Dim cond As Double = Math.Max(0, Math.Min(1, it.Condition))
        Dim barHolder As New StackPanel()
        barHolder.VerticalAlignment = VerticalAlignment.Center
        barHolder.Children.Add(MakeBar(cond, 1, If(cond < 0.5, "BrushWarn", "BrushAccent")))
        Grid.SetColumn(barHolder, 1)
        g.Children.Add(barHolder)

        Dim pct As New TextBlock()
        pct.Text = Math.Round(cond * 100) & "%"
        pct.FontSize = 11
        pct.VerticalAlignment = VerticalAlignment.Center
        pct.Margin = New Thickness(8, 0, 0, 0)
        pct.SetResourceReference(TextBlock.ForegroundProperty, If(cond < 0.5, "BrushWarn", "BrushSub"))
        Grid.SetColumn(pct, 2)
        g.Children.Add(pct)

        card.Child = g
        Return card
    End Function

    ''' <summary>容器整行：行上直接显示容器自身耐久，点一下展开里面的东西。</summary>
    Private Function ContainerRow(name As String, posText As String, inner As List(Of ItemInfo), boxItem As ItemInfo) As FrameworkElement
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 8, 12, 8)
        card.Margin = New Thickness(0, 0, 0, 6)

        Dim box As New StackPanel()
        Dim head As New Grid()
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(140)})
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim left As New StackPanel()
        left.Orientation = Orientation.Horizontal
        Dim cIcon As FrameworkElement = ModGameIcon.MakeIcon(boxItem.Id, 34)
        cIcon.VerticalAlignment = VerticalAlignment.Center
        cIcon.Margin = New Thickness(0, 0, 10, 0)
        left.Children.Add(cIcon)
        Dim textBox As New StackPanel()
        Dim t As New TextBlock()
        t.Text = name
        t.FontSize = 12
        t.FontWeight = FontWeights.SemiBold
        textBox.Children.Add(t)
        Dim subT As New TextBlock()
        subT.Text = posText & If(inner.Count > 0, " · 里面 " & inner.Count & " 件", "")
        subT.FontSize = 10
        subT.Margin = New Thickness(0, 2, 0, 0)
        subT.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        textBox.Children.Add(subT)
        left.Children.Add(textBox)
        head.Children.Add(left)

        Dim cond As Double = Math.Max(0, Math.Min(1, boxItem.Condition))
        Dim barHolder As New StackPanel()
        barHolder.VerticalAlignment = VerticalAlignment.Center
        barHolder.Children.Add(MakeBar(cond, 1, If(cond < 0.5, "BrushWarn", "BrushAccent")))
        Grid.SetColumn(barHolder, 1)
        head.Children.Add(barHolder)

        Dim pct As New TextBlock()
        pct.Text = Math.Round(cond * 100) & "%"
        pct.FontSize = 11
        pct.VerticalAlignment = VerticalAlignment.Center
        pct.Margin = New Thickness(8, 0, 0, 0)
        pct.SetResourceReference(TextBlock.ForegroundProperty, If(cond < 0.5, "BrushWarn", "BrushSub"))
        Grid.SetColumn(pct, 2)
        head.Children.Add(pct)

        Dim expandHint As New TextBlock()
        expandHint.Text = "展开"
        expandHint.FontSize = 10
        expandHint.VerticalAlignment = VerticalAlignment.Center
        expandHint.Margin = New Thickness(14, 0, 0, 0)
        expandHint.SetResourceReference(TextBlock.ForegroundProperty, "BrushAccent")
        Grid.SetColumn(expandHint, 3)
        head.Children.Add(expandHint)

        box.Children.Add(head)

        Dim detail As New StackPanel()
        detail.Visibility = Visibility.Collapsed
        detail.Margin = New Thickness(0, 8, 0, 0)
        If inner.Count = 0 Then detail.Children.Add(Hint("（空的）"))
        For Each it As ItemInfo In inner
            detail.Children.Add(BuildItemRow(it))
        Next
        box.Children.Add(detail)

        card.Child = box
        card.Cursor = Cursors.Hand
        AddHandler card.MouseLeftButtonUp, Sub(sender As Object, args As System.Windows.Input.MouseButtonEventArgs)
                                               Dim src As DependencyObject = TryCast(args.OriginalSource, DependencyObject)
                                               If src IsNot Nothing AndAlso detail.IsAncestorOf(src) Then Return
                                               Dim show As Boolean = (detail.Visibility <> Visibility.Visible)
                                               detail.Visibility = If(show, Visibility.Visible, Visibility.Collapsed)
                                               expandHint.Text = If(show, "收起", "展开")
                                           End Sub
        Return card
    End Function

    Private Sub BuildBag()
        If _editEnabled AndAlso BuildBagEditable() Then Return
        If _s.Items.Count = 0 Then
            PanelBag.Children.Add(Hint("这个存档里没有物品数据。"))
            Return
        End If

        Dim summary As New WrapPanel()
        summary.Children.Add(Chip("共 " & _s.Items.Count & " 件", "BrushAccent", "BrushAccentSoft"))
        summary.Children.Add(Chip("穿戴 " & _s.WornCount & " 件", "BrushSub", "BrushHover"))
        summary.Children.Add(Chip("平均耐久 " & Math.Round(_s.ItemAvgCondition * 100) & "%", "BrushSub", "BrushHover"))
        If _s.ItemLowCount > 0 Then summary.Children.Add(Chip(_s.ItemLowCount & " 件低于 50%", "BrushWarn", "BrushHover"))
        PanelBag.Children.Add(summary)

        Dim used As New HashSet(Of Integer)()
        Dim rows As New List(Of Object())
        For i As Integer = 0 To _s.Items.Count - 1
            If used.Contains(i) Then Continue For
            Dim it As ItemInfo = _s.Items(i)
            If Not IsContainerId(it.Id) Then Continue For
            used.Add(i)
            Dim inner As New List(Of ItemInfo)()
            For j As Integer = 0 To _s.Items.Count - 1
                If j = i OrElse used.Contains(j) Then Continue For
                Dim other As ItemInfo = _s.Items(j)
                Dim samePos As Boolean
                If it.Slot >= 0 Then
                    samePos = (other.Slot = it.Slot) AndAlso Not other.Worn
                ElseIf it.Worn Then
                    samePos = other.Worn AndAlso String.Equals(If(other.WearSlot, ""), If(it.WearSlot, ""), StringComparison.OrdinalIgnoreCase)
                Else
                    samePos = False
                End If
                If samePos Then
                    inner.Add(other)
                    used.Add(j)
                End If
            Next
            inner.Sort(AddressOf CompareItems)
            Dim posText As String = If(it.Slot >= 0, "格位 " & it.Slot, "穿在" & WearLabel(it.WearSlot))
            rows.Add(New Object() {ItemName(it), posText, inner, it})
        Next

        PanelBag.Children.Add(SectionTitle("容器（" & rows.Count & " 个）"))
        For Each r As Object() In rows
            PanelBag.Children.Add(ContainerRow(CStr(r(0)), CStr(r(1)), CType(r(2), List(Of ItemInfo)), CType(r(3), ItemInfo)))
        Next

        Dim loose As New List(Of ItemInfo)()
        For i As Integer = 0 To _s.Items.Count - 1
            If Not used.Contains(i) Then loose.Add(_s.Items(i))
        Next
        If loose.Count > 0 Then
            loose.Sort(AddressOf CompareItems)
            PanelBag.Children.Add(SectionTitle("随身（" & loose.Count & " 件）"))
            For Each it As ItemInfo In loose
                PanelBag.Children.Add(BuildItemRow(it))
            Next
        End If
    End Sub

    ' ======================= 编辑模式（右键菜单） =======================

    Private Function BuildBagEditable() As Boolean
        If _session Is Nothing Then
            Try
                _session = SaveEditSession.Open(_s.FilePath)
            Catch ex As Exception
                PanelBag.Children.Add(Hint("打开存档失败，无法编辑：" & ex.Message))
                Return True
            End Try
        End If

        PanelBag.Children.Clear()

        Dim summary As New WrapPanel()
        summary.Children.Add(Chip("物品 " & _session.Items.Count & " 件", "BrushAccent", "BrushAccentSoft"))
        If _session.Dirty Then summary.Children.Add(Chip("未保存 " & _session.ChangeCount & " 处", "BrushWarn", "BrushHover"))
        If _clip IsNot Nothing AndAlso _clip.Count > 0 Then summary.Children.Add(Chip("剪贴板 " & _clip.Count & " 件", "BrushSub", "BrushAccentSoft"))
        PanelBag.Children.Add(summary)

        ' 工具条：不用右键也能加/贴
        Dim bar As New WrapPanel()
        bar.Margin = New Thickness(0, 2, 0, 4)
        Dim btnAdd As New Button()
        btnAdd.Content = "＋ 添加物品"
        btnAdd.Style = CType(Application.Current.Resources("BtnSmall"), Style)
        btnAdd.Margin = New Thickness(0, 0, 6, 6)
        btnAdd.Tag = "tb"
        AddHandler btnAdd.Click, Sub(s As Object, e As RoutedEventArgs) AddItemDialog(-1)
        bar.Children.Add(btnAdd)

        Dim btnPaste As New Button()
        btnPaste.Content = "粘贴"
        btnPaste.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btnPaste.Margin = New Thickness(0, 0, 6, 6)
        btnPaste.Tag = "tb"
        AddHandler btnPaste.Click, Sub(s As Object, e As RoutedEventArgs)
                                     If _clip Is Nothing OrElse _clip.Count = 0 Then
                                         MyHint.Show("先右键复制一个格子", "warn")
                                         Return
                                     End If
                                     _session.Paste(_clip, -1, False, _clipComps)
                                     MyHint.Show("已粘贴到主格", "ok")
                                     BuildBag()
                                 End Sub
        bar.Children.Add(btnPaste)

        Dim btnDrop As New Button()
        btnDrop.Content = "放弃改动"
        btnDrop.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btnDrop.Margin = New Thickness(0, 0, 6, 6)
        btnDrop.IsEnabled = _session.Dirty
        btnDrop.Tag = "tb"
        AddHandler btnDrop.Click, Sub(s As Object, e As RoutedEventArgs)
                                      If Not MyMsg.Confirm(Me, "放弃所有改动？", "还没写进存档的改动会全部丢掉，文件不受影响。", "放弃", "继续编辑", MyMsg.MsgKind.Warning) Then Return
                                      _session = Nothing
                                      MyHint.Show("已放弃改动，重新读取存档", "ok")
                                      BuildBag()
                                  End Sub
        bar.Children.Add(btnDrop)

        Dim tip As New TextBlock()
        tip.Text = "也可以右键格子"
        tip.FontSize = 10
        tip.VerticalAlignment = VerticalAlignment.Center
        tip.Margin = New Thickness(6, 0, 0, 6)
        tip.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        bar.Children.Add(tip)
        PanelBag.Children.Add(bar)

        ' 找容器（同 read-only 的判据）
        Dim used As New HashSet(Of Integer)()
        Dim containers As New List(Of Object())
        For i As Integer = 0 To _session.Items.Count - 1
            If used.Contains(i) Then Continue For
            Dim d As Dictionary(Of String, Object) = _session.Items(i)
            If Not IsContainerId(SaveEditSession.StrOf(d, "id")) Then Continue For
            used.Add(i)
            Dim inner As New List(Of Integer)()
            For Each j As Integer In _session.ContentsOf(i)
                If Not used.Contains(j) Then
                    inner.Add(j)
                    used.Add(j)
                End If
            Next
            containers.Add(New Object() {i, inner})
        Next

        PanelBag.Children.Add(SectionTitle("容器（" & containers.Count & " 个）"))
        For Each c As Object() In containers
            Dim idx As Integer = CInt(c(0))
            Dim inner As List(Of Integer) = CType(c(1), List(Of Integer))
            Dim d As Dictionary(Of String, Object) = _session.Items(idx)
            Dim posText As String = If(SaveEditSession.IntOf(d, "slot", -1) >= 0,
                                       "格位 " & SaveEditSession.IntOf(d, "slot", -1),
                                       "穿在" & WearLabel(SaveEditSession.StrOf(d, "wearSlot")))
            ' 容器卡片（内容嵌在卡片里）
            PanelBag.Children.Add(ContainerCardEdit(idx, inner))
        Next

        Dim loose As New List(Of Integer)()
        For i As Integer = 0 To _session.Items.Count - 1
            If Not used.Contains(i) Then loose.Add(i)
        Next
        If loose.Count > 0 Then
            PanelBag.Children.Add(SectionTitle("随身（" & loose.Count & " 件）"))
            For Each j As Integer In loose
                Dim jd As Dictionary(Of String, Object) = _session.Items(j)
                Dim ir As FrameworkElement = BuildItemRow(InfoOf(jd))
                AttachMenu(ir, j, -1)
                Dim jj As Integer = j
                AddHandler ir.MouseLeftButtonDown, Sub(s As Object, e As System.Windows.Input.MouseButtonEventArgs)
                                                       If e.ClickCount >= 2 Then
                                                           e.Handled = True
                                                           ModifyItemDialog(jj)
                                                       End If
                                                   End Sub
                PanelBag.Children.Add(ir)
            Next
        End If

        RefreshEditFooter()
        Return True
    End Function

    Private Shared Function InfoOf(d As Dictionary(Of String, Object)) As ItemInfo
        Dim it As New ItemInfo()
        it.Id = SaveEditSession.StrOf(d, "id")
        it.Condition = SaveEditSession.DblOf(d, "condition")
        it.Slot = SaveEditSession.IntOf(d, "slot", -1)
        it.WearSlot = SaveEditSession.StrOf(d, "wearSlot")
        it.Label = SaveEditSession.StrOf(d, "label")
        Return it
    End Function

    Private Shared Function ItemNameOf(d As Dictionary(Of String, Object)) As String
        Return ItemName(InfoOf(d))
    End Function

    Private Sub RefreshEditFooter()
        If FooterBar Is Nothing Then Return
        ' 清掉上次动态加的东西
        For i As Integer = FooterBar.Children.Count - 1 To 0 Step -1
            Dim el As FrameworkElement = TryCast(FooterBar.Children(i), FrameworkElement)
            If el IsNot Nothing AndAlso el.Tag IsNot Nothing AndAlso CStr(el.Tag) = "edit" Then FooterBar.Children.RemoveAt(i)
        Next
        If _session Is Nothing Then Return
        Dim st As New TextBlock()
        st.Text = If(_session.Dirty, "未保存改动 " & _session.ChangeCount & " 处", "没有改动")
        st.FontSize = 11
        st.VerticalAlignment = VerticalAlignment.Center
        st.Margin = New Thickness(0, 0, 10, 0)
        st.Tag = "edit"
        st.SetResourceReference(TextBlock.ForegroundProperty, If(_session.Dirty, "BrushWarn", "BrushSub"))
        FooterBar.Children.Insert(0, st)

        Dim btnSave As New Button()
        btnSave.Content = "保存改动"
        btnSave.Style = CType(Application.Current.Resources("BtnSmall"), Style)
        btnSave.Margin = New Thickness(0, 0, 8, 0)
        btnSave.Tag = "edit"
        btnSave.IsEnabled = _session.Dirty
        AddHandler btnSave.Click, Sub(sender As Object, args As RoutedEventArgs) SaveEdits()
        FooterBar.Children.Insert(0, btnSave)
    End Sub

    Private Sub SaveEdits()
        If _session Is Nothing OrElse Not _session.Dirty Then Return
        If Not MyMsg.Confirm(Me, "写回存档？",
                             "会把改动直接写进：" & vbCrLf & _s.FilePath & vbCrLf & vbCrLf &
                             "写之前会自动备份一份到：" & vbCrLf & ModBase.BackupDir() & vbCrLf & vbCrLf &
                             "如果游戏正在运行，请先关掉游戏再保存。", "写回", "算了", MyMsg.MsgKind.Warning) Then Return
        Try
            _session.Save()
            MyHint.Show("已写回存档（备份：" & _session.LastBackup & "）", "ok")
            _session = Nothing
            BuildBag()
        Catch ex As Exception
            MyMsg.Info(Me, "写回失败", ModBase.FriendlyException(ex))
        End Try
    End Sub

    Private Sub AttachMenu(el As FrameworkElement, index As Integer, containerIndex As Integer)
        If Not _editEnabled Then Return
        Dim cm As New ContextMenu()

        Dim targetId As String = ""
        If index >= 0 AndAlso index < _session.Items.Count Then targetId = SaveEditSession.StrOf(_session.Items(index), "id")
        Dim ico As FrameworkElement = If(targetId.Length > 0, ModGameIcon.MakeIcon(targetId, 18), Nothing)

        Dim miCopy As New MenuItem()
        miCopy.Header = "复制"
        If ico IsNot Nothing Then miCopy.Icon = ico
        AddHandler miCopy.Click, Sub(sender As Object, args As RoutedEventArgs)
                                     _clip = _session.CopyAt(index)
                                     _clipComps = _session.CopyCompsAt(index)
                                     MyHint.Show("已复制 " & _clip.Count & " 件", "ok")
                                 End Sub
        cm.Items.Add(miCopy)

        Dim clipIcon As String = ""
        If _clip IsNot Nothing AndAlso _clip.Count > 0 Then clipIcon = SaveEditSession.StrOf(_clip(0), "id")

        Dim miPaste As New MenuItem()
        miPaste.Header = "粘贴"   ' 复制之后菜单不会重建，所以这里始终可点，点了没内容再提示
        If clipIcon.Length > 0 Then miPaste.Icon = ModGameIcon.MakeIcon(clipIcon, 18)
        AddHandler miPaste.Click, Sub(sender As Object, args As RoutedEventArgs)
                                      If _clip Is Nothing OrElse _clip.Count = 0 Then
                                          MyHint.Show("先右键一个格子点「复制」", "warn")
                                          Return
                                      End If
                                      Try
                                          Dim into As Boolean = (containerIndex >= 0)
                                          Dim added As Integer = _session.Paste(_clip, If(into, containerIndex, index), into, _clipComps)
                                          MyHint.Show("已粘贴 " & added & " 件", "ok")
                                          BuildBag()
                                      Catch ex As Exception
                                          MyMsg.Info(Me, "粘贴失败", ModBase.FriendlyException(ex))
                                      End Try
                                  End Sub
        cm.Items.Add(miPaste)

        ' 容器行：还可以直接贴进容器里（不用先展开）
        If containerIndex < 0 AndAlso ModItemCaps.IsContainer(SaveEditSession.StrOf(_session.Items(index), "id")) Then
            Dim miPasteIn As New MenuItem()
            miPasteIn.Header = "粘贴到容器内"
            If clipIcon.Length > 0 Then miPasteIn.Icon = ModGameIcon.MakeIcon(clipIcon, 18)
            AddHandler miPasteIn.Click, Sub(sender As Object, args As RoutedEventArgs)
                                            If _clip Is Nothing OrElse _clip.Count = 0 Then
                                                MyHint.Show("先右键一个格子点「复制」", "warn")
                                                Return
                                            End If
                                            Dim added As Integer = _session.Paste(_clip, index, True, _clipComps)
                                            MyHint.Show("已放进容器 " & added & " 件", "ok")
                                            BuildBag()
                                        End Sub
            cm.Items.Add(miPasteIn)
        End If

        Dim miAdd As New MenuItem()
        miAdd.Header = "添加物品…"
        ' 右键的是容器本体（containerIndex = -1 且该物品本身是容器）→ 加进它里面
        Dim addTarget As Integer = containerIndex
        If addTarget < 0 AndAlso targetId.Length > 0 AndAlso ModItemCaps.IsContainer(targetId) Then addTarget = index
        AddHandler miAdd.Click, Sub(sender As Object, args As RoutedEventArgs) AddItemDialog(addTarget)
        cm.Items.Add(miAdd)

        Dim miMod As New MenuItem()
        miMod.Header = "修改…"
        If targetId.Length > 0 Then miMod.Icon = ModGameIcon.MakeIcon(targetId, 18)
        AddHandler miMod.Click, Sub(sender As Object, args As RoutedEventArgs) ModifyItemDialog(index)
        cm.Items.Add(miMod)

        cm.Items.Add(New Separator())
        Dim miDel As New MenuItem()
        miDel.Header = "删除（含内容）"
        If targetId.Length > 0 Then miDel.Icon = ModGameIcon.MakeIcon(targetId, 18)
        miDel.Foreground = CType(Application.Current.Resources("BrushDanger"), Brush)
        AddHandler miDel.Click, Sub(sender As Object, args As RoutedEventArgs)
                                     If Not MyMsg.Confirm(Me, "删除物品？", "会从存档里删掉这个格子和它里面的东西。写回前不会动文件。", "删除", "取消", MyMsg.MsgKind.Warning) Then Return
                                     Try
                                         _session.DeleteAt(index, True)
                                         BuildBag()
                                     Catch ex As Exception
                                         MyMsg.Info(Me, "删除失败", ModBase.FriendlyException(ex))
                                     End Try
                                 End Sub
        cm.Items.Add(miDel)

        el.ContextMenu = cm
    End Sub

    Private Sub AddItemDialog(containerIndex As Integer)
        Try
            Dim dlg As New WinItemEdit("添加物品", "", 1.0, "", "")
            dlg.Owner = Me
            If dlg.ShowDialog() <> True Then Return
            Dim slot As Integer = -1
            Dim wear As String = dlg.ResultWear
            If containerIndex >= 0 Then
                Dim box As Dictionary(Of String, Object) = _session.Items(containerIndex)
                slot = SaveEditSession.IntOf(box, "slot", -1)
                If slot < 0 Then
                    wear = SaveEditSession.StrOf(box, "wearSlot")
                Else
                    wear = ""   ' 进格位容器时不能再带穿戴位，否则既不在容器里也不算穿上
                End If
            End If
            _session.AddItem(dlg.ResultId, dlg.ResultCondition, dlg.ResultLabel, wear, slot, dlg.ResultComp)
            BuildBag()
        Catch ex As Exception
            MyMsg.Info(Me, "添加失败", ModBase.FriendlyException(ex))
        End Try
    End Sub

    Private Sub ModifyItemDialog(index As Integer)
        Try
            Dim d As Dictionary(Of String, Object) = _session.Items(index)
            Dim dlg As New WinItemEdit("修改物品", SaveEditSession.StrOf(d, "id"),
                                       SaveEditSession.DblOf(d, "condition"),
                                       SaveEditSession.StrOf(d, "label"),
                                       SaveEditSession.StrOf(d, "wearSlot"), _session.CompAt(index))
            dlg.Owner = Me
            If dlg.ShowDialog() <> True Then Return
            _session.ModifyItem(index, dlg.ResultId, dlg.ResultCondition, dlg.ResultLabel, dlg.ResultWear, dlg.ResultComp)
            BuildBag()
        Catch ex As Exception
            MyMsg.Info(Me, "修改失败", ModBase.FriendlyException(ex))
        End Try
    End Sub

    ''' <summary>编辑模式下的容器卡片：里面的东西嵌在卡片里，缩进显示。</summary>
    Private Function ContainerCardEdit(containerIndex As Integer, innerIndices As List(Of Integer)) As FrameworkElement
        Dim d As Dictionary(Of String, Object) = _session.Items(containerIndex)
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 8, 12, 8)
        card.Margin = New Thickness(0, 0, 0, 8)

        Dim box As New StackPanel()
        Dim head As New Grid()
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(140)})
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim left As New StackPanel()
        left.Orientation = Orientation.Horizontal
        Dim cIcon As FrameworkElement = ModGameIcon.MakeIcon(SaveEditSession.StrOf(d, "id"), 34)
        cIcon.VerticalAlignment = VerticalAlignment.Center
        cIcon.Margin = New Thickness(0, 0, 10, 0)
        left.Children.Add(cIcon)
        Dim textBox As New StackPanel()
        Dim t As New TextBlock()
        t.Text = ItemNameOf(d)
        t.FontSize = 12
        t.FontWeight = FontWeights.SemiBold
        textBox.Children.Add(t)
        Dim posText As String = If(SaveEditSession.IntOf(d, "slot", -1) >= 0,
                                   "格位 " & SaveEditSession.IntOf(d, "slot", -1),
                                   "穿在" & WearLabel(SaveEditSession.StrOf(d, "wearSlot")))
        Dim subT As New TextBlock()
        subT.Text = posText & " · 里面 " & innerIndices.Count & " 件"
        subT.FontSize = 10
        subT.Margin = New Thickness(0, 2, 0, 0)
        subT.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        textBox.Children.Add(subT)
        left.Children.Add(textBox)
        head.Children.Add(left)

        Dim cond As Double = Math.Max(0, Math.Min(1, SaveEditSession.DblOf(d, "condition")))
        Dim barHolder As New StackPanel()
        barHolder.VerticalAlignment = VerticalAlignment.Center
        barHolder.Children.Add(MakeBar(cond, 1, If(cond < 0.5, "BrushWarn", "BrushAccent")))
        Grid.SetColumn(barHolder, 1)
        head.Children.Add(barHolder)

        Dim pct As New TextBlock()
        pct.Text = Math.Round(cond * 100) & "%"
        pct.FontSize = 11
        pct.VerticalAlignment = VerticalAlignment.Center
        pct.Margin = New Thickness(8, 0, 0, 0)
        pct.SetResourceReference(TextBlock.ForegroundProperty, If(cond < 0.5, "BrushWarn", "BrushSub"))
        Grid.SetColumn(pct, 2)
        head.Children.Add(pct)

        Dim tip As New TextBlock()
        tip.Text = "展开"
        tip.FontSize = 10
        tip.VerticalAlignment = VerticalAlignment.Center
        tip.Margin = New Thickness(14, 0, 0, 0)
        tip.SetResourceReference(TextBlock.ForegroundProperty, "BrushAccent")
        Grid.SetColumn(tip, 3)
        head.Children.Add(tip)
        box.Children.Add(head)

        ' 内容：缩进显示，默认收起（和只读视图一致）
        Dim detail As New StackPanel()
        detail.Visibility = Visibility.Collapsed
        detail.Margin = New Thickness(22, 8, 0, 0)
        For Each j As Integer In innerIndices
            Dim jd As Dictionary(Of String, Object) = _session.Items(j)
            Dim ir As FrameworkElement = BuildItemRow(InfoOf(jd))
            ir.Margin = New Thickness(0, 0, 0, 5)
            AttachMenu(ir, j, containerIndex)
            Dim jj As Integer = j
            AddHandler ir.MouseLeftButtonDown, Sub(s As Object, e As System.Windows.Input.MouseButtonEventArgs)
                                                   If e.ClickCount >= 2 Then
                                                       e.Handled = True
                                                       ModifyItemDialog(jj)
                                                   End If
                                               End Sub
            detail.Children.Add(ir)
        Next
        If innerIndices.Count = 0 Then detail.Children.Add(Hint("（空的）"))
        box.Children.Add(detail)

        card.Child = box
        card.Cursor = System.Windows.Input.Cursors.Hand
        AddHandler card.MouseLeftButtonUp, Sub(sender As Object, args As System.Windows.Input.MouseButtonEventArgs)
                                               ' 点在内容行上时不要收起容器
                                               Dim src As DependencyObject = TryCast(args.OriginalSource, DependencyObject)
                                               If src IsNot Nothing AndAlso detail.IsAncestorOf(src) Then Return
                                               Dim show As Boolean = (detail.Visibility <> Visibility.Visible)
                                               detail.Visibility = If(show, Visibility.Visible, Visibility.Collapsed)
                                               tip.Text = If(show, "收起", "展开")
                                           End Sub
        AttachMenu(card, containerIndex, -1)
        Return card
    End Function

    ' ======================= 地图数据 =======================


    Private Sub BuildMap()
        PanelMap.Children.Add(SectionTitle("世界信息"))
        Dim wrap As New WrapPanel()
        AddField(wrap, "地点", _s.LocationName, 170, True)
        AddField(wrap, "种子", _s.SeedInput, 150, True)
        AddField(wrap, "群系", ModLayerNames.Display(_s.BiomeIndex), 150)
        AddField(wrap, "世界引擎", _s.WorldEngine, 120)
        AddField(wrap, "存档类型", _s.SaveKind, 130)
        AddField(wrap, "多人进度", If(_s.Multiplayer, "是", "否"), 110)
        PanelMap.Children.Add(wrap)

        PanelMap.Children.Add(SectionTitle("行程"))
        Dim wrap2 As New WrapPanel()
        AddField(wrap2, "游戏内时长", ModSaveMeta.HumanDuration(_s.IgtSeconds), 130, True)
        AddField(wrap2, "实际时长", ModSaveMeta.HumanDuration(_s.RtaSeconds), 130)
        AddField(wrap2, "移动距离", If(_s.TotalTraveled > 0, Math.Round(_s.TotalTraveled, 0) & " m", ""), 130, True)
        AddField(wrap2, "时间戳", _s.MetaTimestamp, 170)
        AddField(wrap2, "存档时间", If(_s.LastWrite > DateTime.MinValue, _s.LastWrite.ToString("yyyy-MM-dd HH:mm"), ""), 170)
        PanelMap.Children.Add(wrap2)

    End Sub

    ' ======================= 其他 =======================

    ''' <summary>编辑模式下的「其他」页：本局设置可以右键切换/改数值。</summary>
    Private Sub BuildOtherEditable()
        If _session Is Nothing Then
            Try
                _session = SaveEditSession.Open(_s.FilePath)
            Catch ex As Exception
            End Try
        End If
        BuildOther(False)

        If _session Is Nothing Then Return
        AddSkillsEditable()
        PanelOther.Children.Add(SectionTitle("本局设置（可改，共 " & _session.RunSettings.Count & " 项）"))
        Dim tip As New TextBlock()
        tip.Text = "右键布尔项切换开/关，右键数值项改数值。mindwiped = 「空洞」判据。"
        tip.FontSize = 10
        tip.Margin = New Thickness(0, 0, 0, 6)
        tip.TextWrapping = TextWrapping.Wrap
        tip.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        PanelOther.Children.Add(tip)

        Dim wrap As New WrapPanel()
        Dim keys As New List(Of String)()
        For Each d As Dictionary(Of String, Object) In _session.RunSettings
            keys.Add(SaveEditSession.StrOf(d, "Item1"))
        Next
        keys.Sort(StringComparer.OrdinalIgnoreCase)
        For Each k As String In keys
            Dim label As String = If(SettingNames.ContainsKey(k), SettingNames(k), k)
            Dim val As Object = Nothing
            For Each d As Dictionary(Of String, Object) In _session.RunSettings
                If String.Equals(SaveEditSession.StrOf(d, "Item1"), k, StringComparison.OrdinalIgnoreCase) Then
                    If d.ContainsKey("Item2") Then val = d("Item2")
                    Exit For
                End If
            Next
            Dim chipEl As FrameworkElement = Chip(label & "：" & FormatSetting(val), If(k.Equals("mindwiped", StringComparison.OrdinalIgnoreCase) AndAlso val IsNot Nothing AndAlso TypeOf val Is Boolean AndAlso CBool(val), "BrushWarn", "BrushSub"), "BrushHover")
            Dim cm As New ContextMenu()
            If val IsNot Nothing AndAlso TypeOf val Is Boolean Then
                Dim onNow As Boolean = CBool(val)
                Dim mi As New MenuItem()
                mi.Header = If(onNow, "关掉（设为 关）", "打开（设为 开）")
                Dim kk As String = k
                Dim cur As Boolean = onNow
                AddHandler mi.Click, Sub(s As Object, e As RoutedEventArgs)
                                           _session.SetRunSetting(kk, Not cur)
                                           RefreshOtherTab()
                                       End Sub
                cm.Items.Add(mi)
            Else
                Dim mi As New MenuItem()
                mi.Header = "修改数值…"
                Dim kk As String = k
                Dim cur2 As Double = 0
                Double.TryParse(Convert.ToString(val, Globalization.CultureInfo.InvariantCulture), Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, cur2)
                AddHandler mi.Click, Sub(s As Object, e As RoutedEventArgs)
                                           Dim dlg As New WinValueEdit(label & "（" & kk & "）", cur2, 0, 100000)
                                           dlg.Owner = Me
                                           If dlg.ShowDialog() = True Then
                                               _session.SetRunSetting(kk, dlg.Result)
                                               RefreshOtherTab()
                                           End If
                                       End Sub
                cm.Items.Add(mi)
            End If
            chipEl.ContextMenu = cm
            wrap.Children.Add(chipEl)
        Next
        PanelOther.Children.Add(wrap)
    End Sub

    ''' <summary>可编辑的技能区：STR/RES/INT 与经验都能右键改。</summary>
    Private Sub AddSkillsEditable()
        If _session Is Nothing Then Return
        Dim sk As Dictionary(Of String, Object) = _session.SkillDict()
        If sk Is Nothing Then Return
        PanelOther.Children.Add(SectionTitle("技能（可改，右键改数值）"))
        Dim wrap As New WrapPanel()
        Dim keys As New List(Of String)()
        For Each k As String In New String() {"STR", "RES", "INT", "expSTR", "expRES", "expINT"}
            If sk.ContainsKey(k) Then keys.Add(k)
        Next
        For Each k As String In keys
            Dim isExp As Boolean = k.StartsWith("exp")
            Dim label As String = If(isExp, "经验 " & k.Substring(3), k)
            Dim cur As Double = SafeDbl(sk(k))
            Dim chipEl As FrameworkElement = Chip(label & " " & Math.Round(cur, 1), If(isExp, "BrushSub", "BrushAccent"), If(isExp, "BrushHover", "BrushAccentSoft"))
            Dim cm As New ContextMenu()
            Dim mi As New MenuItem()
            mi.Header = "修改数值…"
            Dim kk As String = k
            Dim hi As Double = If(isExp, 100000, 30)
            AddHandler mi.Click, Sub(s As Object, e As RoutedEventArgs)
                                       Dim now As Double = SafeDbl(sk(kk))
                                       Dim dlg As New WinValueEdit(label & "（" & kk & "）", now, 0, hi)
                                       dlg.Owner = Me
                                       If dlg.ShowDialog() = True Then
                                           _session.SetSkill(kk, dlg.Result)
                                           RefreshOtherTab()
                                       End If
                                   End Sub
            cm.Items.Add(mi)
            Dim mi10 As New MenuItem()
            mi10.Header = "设为 10"
            AddHandler mi10.Click, Sub(s As Object, e As RoutedEventArgs)
                                        _session.SetSkill(kk, 10)
                                        RefreshOtherTab()
                                    End Sub
            cm.Items.Add(mi10)
            chipEl.ContextMenu = cm
            wrap.Children.Add(chipEl)
        Next
        PanelOther.Children.Add(wrap)
    End Sub

    Private Sub RefreshOtherTab()
        PanelOther.Children.Clear()
        BuildOtherEditable()
        RefreshEditFooter()
    End Sub

    Private Sub BuildOther(Optional includeExtra As Boolean = True)
        PanelOther.Children.Add(SectionTitle("存档信息"))
        Dim wrap As New WrapPanel()
        AddField(wrap, "文件名", _s.FileName, 200)
        AddField(wrap, "大小", ModBase.HumanSize(_s.SizeBytes), 120)
        AddField(wrap, "作弊标记", If(_s.Cheated, "是", "否"), 110)
        AddField(wrap, "自动存档", If(_s.AutoSave, "是", "否"), 110)
        AddField(wrap, "置顶", If(_s.Pinned, "是", "否"), 100)
        AddField(wrap, "解析状态", If(_s.Parsed, "正常", "失败"), 110)
        PanelOther.Children.Add(wrap)

        If includeExtra AndAlso _s.Skills.Count > 0 Then
            PanelOther.Children.Add(SectionTitle("技能"))
            Dim sk As New WrapPanel()
            For Each k As String In New String() {"STR", "RES", "INT"}
                If _s.Skills.ContainsKey(k) Then
                    sk.Children.Add(Chip(k & " " & Math.Round(_s.Skills(k)), "BrushAccent", "BrushAccentSoft"))
                End If
            Next
            For Each k As String In New String() {"expSTR", "expRES", "expINT"}
                If _s.Skills.ContainsKey(k) Then
                    sk.Children.Add(Chip(k.Replace("exp", "经验 ") & " " & Math.Round(_s.Skills(k)), "BrushSub", "BrushHover"))
                End If
            Next
            PanelOther.Children.Add(sk)
        End If

        If includeExtra AndAlso _s.RunSettings.Count > 0 Then
            PanelOther.Children.Add(SectionTitle("本局设置（" & _s.RunSettings.Count & " 项）"))
            Dim wrap2 As New WrapPanel()
            Dim keys As New List(Of String)(_s.RunSettings.Keys)
            keys.Sort(StringComparer.OrdinalIgnoreCase)
            For Each k As String In keys
                Dim label As String = If(SettingNames.ContainsKey(k), SettingNames(k), k)
                wrap2.Children.Add(Chip(label & "：" & FormatSetting(_s.RunSettings(k)), "BrushSub", "BrushHover"))
            Next
            PanelOther.Children.Add(wrap2)
        End If
    End Sub

    Private Shared ReadOnly SettingNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase) From {
        {"unchipped", "无芯片"}, {"endless", "无尽模式"}, {"baselootdensity", "基础战利品密度"},
        {"lootmultiplier", "战利品倍率"}, {"basetrapdensity", "基础陷阱密度"}, {"trapincrease", "陷阱增长"},
        {"ambientlight", "环境光"}, {"timelimit", "时间限制"}, {"startingsupplies", "初始补给"},
        {"enemystrength", "敌人强度"}, {"xpgain", "经验倍率"}, {"metabolismrate", "代谢速度"},
        {"healingrate", "愈合速度"}, {"fracturepain", "骨折疼痛"}, {"bleedrate", "出血速度"},
        {"infectionspeed", "感染速度"}, {"infectionchance", "感染几率"}, {"fibrillationrate", "心室颤动率"},
        {"moodnormalizationrate", "心情恢复"}, {"bonuslimbarmor", "肢体护甲加成"}, {"staminaregen", "体力恢复"},
        {"attackdamage", "攻击伤害"}, {"minigamehandshake", "小游戏难度"}, {"sleepcyclespeed", "睡眠周期"},
        {"encumbrancecap", "负重上限"}, {"insulationmultiplier", "保温倍率"}, {"temperatureoffset", "温度偏移"},
        {"oreamount", "矿物产量"}, {"traderchance", "商人出现率"}, {"traderitemamount", "商人货量"},
        {"itemdecayrate", "物品腐蚀"}, {"lockpickprecision", "开锁精度"}, {"layermodifierchance", "层修饰出现率"},
        {"timebetweenearthquakes", "地震间隔"}
    }

    Private Shared Function FormatSetting(v As Object) As String
        If v Is Nothing Then Return "—"
        If TypeOf v Is Boolean Then Return If(CBool(v), "开", "关")
        Dim d As Double
        If Double.TryParse(Convert.ToString(v, Globalization.CultureInfo.InvariantCulture), Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, d) Then
            If Math.Abs(d - Math.Round(d)) < 0.0001 Then Return Math.Round(d).ToString()
            Return Math.Round(d, 2).ToString()
        End If
        Return Convert.ToString(v)
    End Function

    Private Sub BtnOpen_Click(sender As Object, e As RoutedEventArgs)
        Try
            ModBase.OpenInExplorer(_s.FilePath)
        Catch ex As Exception
        End Try
    End Sub

    Private Sub BtnClose_Click(sender As Object, e As RoutedEventArgs)
        Close()
    End Sub

    ''' <summary>有没保存的改动时，关窗口先问一句。</summary>
    Protected Overrides Sub OnClosing(e As ComponentModel.CancelEventArgs)
        If _session IsNot Nothing AndAlso _session.Dirty Then
            Dim ok As Boolean = MyMsg.Confirm(Me, "还有没保存的改动",
                                              "现在关掉，这些改动会丢掉（存档文件不会动）。", "直接关掉", "回去保存", MyMsg.MsgKind.Warning)
            If Not ok Then
                e.Cancel = True
                Return
            End If
        End If
        MyBase.OnClosing(e)
    End Sub
End Class
