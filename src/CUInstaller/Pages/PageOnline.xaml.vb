Imports System.Windows.Input
Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

Public Class PageOnline

    Private _source As OnlineSource = OnlineSource.Community
    Private _sortIndex As Integer = 0
    ' 累积见过的分类：N 网没分类列表接口，只能边翻页边收集
    Private _seenCats As New List(Of String)()
    Private _catsFetched As Boolean = False
    Private _keyword As String = ""
    Private _nextPage As Integer = 1
    Private _total As Integer = 0
    Private _complete As Boolean = True
    '' <summary>当前页码（1 起）。翻页时整页替换，不再累加。</summary>
    Private _pageNo As Integer = 1
    Private Const PageSize As Integer = 20
    Private _mods As New List(Of OnlineMod)()
    Private _busy As Boolean = False
    Private _loadedOnce As Boolean = False
    ''' <summary>筛选状态：空串表示不限。</summary>
    Private _fCompat As String = ""
    Private _fCategory As String = ""
    Private _fInstall As String = ""
    ''' <summary>状态行基础文案（筛选后要追加计数）。</summary>
    Private _statusText As String = ""
    ''' <summary>正在下载/安装的模组 id（列表里把那一行显示成「安装中」）。</summary>
    Private _installingId As String = ""

    Public Overrides ReadOnly Property Title As String
        Get
            Return "在线模组"
        End Get
    End Property

    Public Sub New()
        InitializeComponent()
        TxtSearch.Text = ""
        UpdateSearchHint()
        AddHandler TxtSearch.TextChanged,
            Sub(s As Object, e As TextChangedEventArgs)
                UpdateSearchHint()
                BuildRows()
            End Sub
        AddHandler TxtSearch.KeyDown, AddressOf TxtSearch_KeyDown
        UpdateSourceUi()
        UpdateSortButtons()
    End Sub

    Public Overrides Sub RefreshPage()
        UpdateSourceUi()
        If ModOnline.NeedsConfig(_source) AndAlso ModCommunity.ConfigUrl().Length = 0 Then
            ShowEmpty("若白模组网暂时不可用",
                      "「社区索引」是站长自己维护的一份 JSON 清单（谁都能投稿）：把地址填到「设置 → 社区索引」，" & vbCrLf &
                      "这里就能列出社区收录的模组并直接安装。协议见仓库里的 docs社区索引协议.md。")
            Return
        End If
        If Not _loadedOnce AndAlso Not _busy Then LoadPage(True)
    End Sub

    ' ---------------- 状态与提示 ----------------

    Private Sub Ui(action As Action)
        If Dispatcher.CheckAccess() Then
            action()
        Else
            Dispatcher.BeginInvoke(action)
        End If
    End Sub

    Private Function Res(key As String) As Brush
        Try
            Return CType(Application.Current.Resources(key), Brush)
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    Private Sub SetStatus(text As String, Optional kind As String = "sub")
        _statusText = If(text, "")
        Ui(Sub()
               LabStatus.Text = FilteredStatus(If(text, ""))
               Select Case If(kind, "sub").ToLowerInvariant()
                   Case "error"
                       LabStatus.Foreground = Res("BrushDanger")
                   Case "ok"
                       LabStatus.Foreground = Res("BrushOk")
                   Case "warn"
                       LabStatus.Foreground = Res("BrushWarn")
                   Case Else
                       LabStatus.Foreground = Res("BrushSub")
               End Select
           End Sub)
    End Sub

    Private Sub UpdateSourceUi()
        Try
            BtnSrcBanana.Style = CType(Application.Current.Resources(If(_source = OnlineSource.GameBanana, "BtnSmall", "BtnGhost")), Style)
            BtnSrcNexus.Style = CType(Application.Current.Resources(If(_source = OnlineSource.Nexus, "BtnSmall", "BtnGhost")), Style)
            BtnSrcCommunity.Style = CType(Application.Current.Resources(If(_source = OnlineSource.Community, "BtnSmall", "BtnGhost")), Style)
            UpdateSubmitVisibility()
            Select Case _source
                Case OnlineSource.Nexus
                    BtnSite.Content = "打开 N 网"
                Case OnlineSource.Community
                    BtnSite.Content = "打开若白模组网"
                Case Else
                    BtnSite.Content = "打开 GameBanana"
            End Select
        Catch ex As Exception
        End Try
    End Sub

    ''' <summary>投稿入口：索引里给了 submit_url 才显示（社区索引加载完后才知道，所以要重算）。</summary>
    Private Sub UpdateSubmitVisibility()
        Try
            If BtnSubmit Is Nothing Then Return
            Dim u As String = ModCommunity.EffectiveSubmitUrl()
            BtnSubmit.Visibility = If(_source = OnlineSource.Community AndAlso u.Length > 0, Visibility.Visible, Visibility.Collapsed)
        Catch ex As Exception
        End Try
    End Sub

    Private Sub UpdateSearchHint()
        If LabSearchHint Is Nothing Then Return
        LabSearchHint.Visibility = If(String.IsNullOrEmpty(TxtSearch.Text), Visibility.Visible, Visibility.Collapsed)
    End Sub

    Private Sub UpdateSortButtons()
        Try
            ' 排序按钮文案按来源变化：Nexus 用「下载最多 / 点赞最多 / 最近更新」
            If BtnTrending IsNot Nothing Then
                BtnTrending.Content = If(_source = OnlineSource.Nexus, "点赞最多", "热门")
                BtnLatest.Content = If(_source = OnlineSource.Nexus, "下载最多", "最新发布")
            End If
            BtnLatest.Style = CType(Application.Current.Resources(If(_sortIndex = 0, "BtnSmall", "BtnGhost")), Style)
            BtnTrending.Style = CType(Application.Current.Resources(If(_sortIndex = 1, "BtnSmall", "BtnGhost")), Style)
            BtnUpdated.Style = CType(Application.Current.Resources(If(_sortIndex = 2, "BtnSmall", "BtnGhost")), Style)
        Catch ex As Exception
        End Try
    End Sub

    Private Sub SetBusy(busy As Boolean)
        _busy = busy
        Ui(Sub()
               BtnLatest.IsEnabled = Not busy
               BtnTrending.IsEnabled = Not busy
               BtnUpdated.IsEnabled = Not busy
               BtnReload.IsEnabled = Not busy
               BtnSearch.IsEnabled = Not busy
               BtnSrcBanana.IsEnabled = Not busy
                  BtnSrcNexus.IsEnabled = Not busy
               BtnSrcCommunity.IsEnabled = Not busy
           End Sub)
    End Sub

    Private Sub ShowEmpty(title As String, hint As String)
        LabEmptyTitle.Text = title
        LabEmptyHint.Text = hint
        PanelEmpty.Visibility = Visibility.Visible
    End Sub

    Private Function SortName() As String
        Select Case _sortIndex
            Case 1
                Return "热门"
            Case 2
                Return "最近更新"
            Case Else
                Return "最新发布"
        End Select
    End Function

    ' ---------------- 列表加载（分页 + 站内搜索） ----------------

    Private Sub LoadPage(reset As Boolean)
        If _busy Then Return
        If reset Then
            _pageNo = 1
            _total = 0
            _complete = True
            _mods.Clear()
            _seenCats.Clear()
        End If


        SetBusy(True)
        Dim src As OnlineSource = _source
        Dim sortIdx As Integer = _sortIndex
        Dim page As Integer = _pageNo

        Dim kw As String = _keyword
        If kw.Length >= 2 AndAlso src = OnlineSource.GameBanana Then
            SetStatus("正在 GameBanana 搜索「" & kw & "」…")
        Else
            SetStatus("正在向 " & ModOnline.SourceName(src) & " 拉取列表…")
        End If

        Task.Run(Sub()
                     Try
                         Dim result As OnlinePage
                         If src = OnlineSource.Nexus Then
                             ' Nexus 浏览统一走公开 GraphQL：v1 列表接口一次只给 10 条，还不支持分页和搜索
                             result = ModNexusGql.FetchPage(sortIdx, page, kw)
                         ElseIf kw.Length >= 2 AndAlso src = OnlineSource.GameBanana Then
                             result = ModOnline.SearchPage(src, kw, page)
                         Else
                             result = ModOnline.FetchPage(src, sortIdx, page)
                         End If
                         Ui(Sub()
                                _mods = result.Items
                                If _source = OnlineSource.Community AndAlso page = 1 Then ApplyHotAsync()
                                _total = result.Total
                                _complete = If(result.Items.Count = 0, True, result.Complete)
                                _loadedOnce = True
                                BuildRows()
                                SetStatus(StatusText(src, kw, result), If(result.Items.Count = 0, "warn", "ok"))
                            End Sub)
                     Catch ex As NexusException
                         Ui(Sub()
                                SetStatus(ex.Message, "error")
                                ShowEmpty("拿不到列表", ex.Message)
                            End Sub)
                     Catch ex As BananaException
                         Ui(Sub()
                                SetStatus(ex.Message, "error")
                                ShowEmpty("拿不到列表", ex.Message)
                            End Sub)
                     Catch ex As Exception
                         Ui(Sub()
                                Dim msg As String = ModBase.FriendlyException(ex)
                                SetStatus(msg, "error")
                                ' 已经有列表就别用错误面板盖住它，改成角标提示
                                If _mods.Count > 0 AndAlso page > 1 Then
                                    MyHint.Show("加载下一页失败：" & msg, "warn")
                                ElseIf _mods.Count > 0 Then
                                    MyHint.Show("刷新失败，仍在显示上次的内容：" & msg, "warn")
                                Else
                                    ShowEmpty("出错了", msg)
                                End If
                            End Sub)
                     Finally
                         Ui(Sub() SetBusy(False))
                     End Try
                 End Sub)
    End Sub

    Private Function StatusText(src As OnlineSource, kw As String, result As OnlinePage) As String
        Dim head As String
        If kw.Length >= 2 AndAlso src = OnlineSource.GameBanana Then
            head = "搜索「" & kw & "」："
        Else
            head = ModOnline.SourceName(src) & " · " & SortName() & "："
        End If
        Dim tail As String
        If src = OnlineSource.Nexus Then
            tail = "共 " & _total & " 个 · 第 " & _pageNo & " / " & PageCount() & " 页 · 本页 " & _mods.Count & " 个"
        Else
            tail = "共 " & _total & " 个 · 第 " & _pageNo & " / " & PageCount() & " 页 · 本页 " & _mods.Count & " 个"
        End If
        If result.Items.Count = 0 AndAlso kw.Length >= 2 Then
            Return head & "没有找到匹配的模组"
        End If
        Return head & tail
    End Function


    ''' <summary>拉热度榜，把下载数填进社区条目，再按当前排序重画。</summary>
    Private Sub ApplyHotAsync()
        Task.Run(Sub()
                     Dim board As HotBoard = Nothing
                     Try
                         board = ModCommunity.FetchHot()
                     Catch ex As Exception
                     End Try
                     If board Is Nothing OrElse board.Entries.Count = 0 Then Return
                     Ui(Sub()
                            Dim map As Dictionary(Of String, Long) = board.ToMap()
                            For Each m As OnlineMod In _mods
                                If m.Source <> OnlineSource.Community Then Continue For
                                Dim n As Long = 0
                                If map.TryGetValue(m.Id, n) Then m.Downloads = n
                            Next
                            BuildRows()
                            If board.Total > 0 Then
                                SetStatus(ModOnline.SourceName(_source) & " · 热度榜：总下载 " & FormatCount(board.Total) & " 次（点「热门」按下载量排）", "ok")
                            End If
                        End Sub)
                 End Sub)
    End Sub

    ''' <summary>已安装记录（id → 记录），渲染列表时用来把按钮换成「已安装」。</summary>
    Private _installed As New Dictionary(Of String, ModInstallRef)(StringComparer.OrdinalIgnoreCase)

    Private Sub ReloadInstalled()
        Try
            _installed = New Dictionary(Of String, ModInstallRef)(StringComparer.OrdinalIgnoreCase)
            For Each r As ModInstallRef In ModInstalls.Load()
                If r IsNot Nothing AndAlso r.Id.Length > 0 Then _installed(r.Id) = r
            Next
        Catch ex As Exception
            _installed = New Dictionary(Of String, ModInstallRef)(StringComparer.OrdinalIgnoreCase)
        End Try
    End Sub

    ''' <summary>筛选生效时，在状态行末尾补一句「筛选后 N / M」。</summary>
    Private Function FilteredStatus(baseText As String) As String
        If Not HasFilter() Then Return baseText
        Dim total As Integer = If(_mods Is Nothing, 0, _mods.Count)
        Dim shown As Integer = 0
        If _mods IsNot Nothing Then
            For Each m As OnlineMod In _mods
                If MatchesCurrentFilters(m) Then shown += 1
            Next
        End If
        Return baseText & "　·　筛选后 " & shown & " / " & total
    End Function

    ''' <summary>N 网分类名转中文（只影响显示，筛选仍用原值）。</summary>
    Private Function CatText(cat As String) As String
        Select Case If(cat, "").Trim().ToLowerInvariant()
            Case "miscellaneous" : Return "杂项"
            Case "utilities" : Return "工具"
            Case "audio" : Return "音效"
            Case "gameplay" : Return "玩法"
            Case "models and textures" : Return "模型与贴图"
            Case "user interface" : Return "界面"
            Case "visuals and graphics" : Return "画面"
            Case "weapons" : Return "武器"
            Case "armour" : Return "护甲"
            Case "items" : Return "物品"
            Case "environment" : Return "环境"
            Case "balance" : Return "平衡"
            Case "bug fixes" : Return "修复"
            Case "cheats" : Return "作弊"
            Case "buildings" : Return "建筑"
            Case "locales" : Return "语言"
            Case "maps" : Return "地图"
            Case "quests and adventures" : Return "任务"
            Case Else : Return cat
        End Select
    End Function
    Private Function HasFilter() As Boolean
        Return _fCompat.Length > 0 OrElse _fCategory.Length > 0 OrElse _fInstall.Length > 0
    End Function

    Private Function IsInstalledNow(m As OnlineMod) As Boolean
        If m Is Nothing OrElse m.Source <> OnlineSource.Community Then Return False
        Return _installed.ContainsKey(m.Id)
    End Function

    Private Function MatchesCurrentFilters(m As OnlineMod) As Boolean
        Return ModOnline.MatchesFilter(m, _fCompat, _fCategory, _fInstall, IsInstalledNow(m))
    End Function


    ''' <summary>按当前来源生成筛选条（兼容性 / 分类 / 安装状态）。</summary>
    Private Sub BuildFilterBar()
        If FilterBar Is Nothing Then Return
        FilterBar.Children.Clear()
        Dim isCommunity As Boolean = (_source = OnlineSource.Community)
        Dim isNexus As Boolean = (_source = OnlineSource.Nexus)
        If Not isCommunity AndAlso Not isNexus Then Return

        If isNexus Then
            ' Nexus 没有兼容标记与安装台账，清掉不适用的筛选项
            _fCompat = ""
            _fInstall = ""
        End If

        ' 兼容性（只有社区索引有）
        If isCommunity Then
            AddFilterGroup(FilterBar, "兼容", _fCompat, New String() {"", "release", "demo", "unknown"},
                           Function(v As String) As String
                               Select Case v
                                   Case "" : Return "全部"
                                   Case "release" : Return "正式版"
                                   Case "demo" : Return "试玩版"
                                   Case Else : Return "待确认"
                               End Select
                           End Function,
                           Sub(v As String)
                               _fCompat = v
                               BuildRows()
                           End Sub)
        End If

        ' 分类（只列当前列表里出现过的）
        Dim cats As New List(Of String)()
        For Each m As OnlineMod In _mods
            If Not String.IsNullOrEmpty(m.Category) AndAlso Not cats.Contains(m.Category) Then cats.Add(m.Category)
        Next
        cats.Sort()
        Dim catValues As New List(Of String)()
        catValues.Add("")
        catValues.AddRange(cats)
        AddFilterGroup(FilterBar, "分类", _fCategory, catValues.ToArray(),
                       Function(v As String) As String
                           If v.Length = 0 Then Return "全部"
                           Return CatText(v)
                       End Function,
                       Sub(v As String)
                           _fCategory = v
                           BuildRows()
                       End Sub)

        ' 安装状态（只有社区索引有台账）
        If isCommunity Then
            AddFilterGroup(FilterBar, "安装", _fInstall, New String() {"", "installed", "notinstalled"},
                           Function(v As String) As String
                               Select Case v
                                   Case "" : Return "全部"
                                   Case "installed" : Return "已安装"
                                   Case Else : Return "未安装"
                               End Select
                           End Function,
                           Sub(v As String)
                               _fInstall = v
                               BuildRows()
                           End Sub)
        End If
    End Sub

    Private Sub AddFilterGroup(parent As StackPanel, label As String, current As String,
                               values As String(), textOf As Func(Of String, String), onPick As Action(Of String))
        Dim group As New StackPanel()
        group.Orientation = Orientation.Horizontal
        group.Margin = New Thickness(0, 0, 14, 0)

        Dim lab As New TextBlock()
        lab.Text = label
        lab.FontSize = 11
        lab.VerticalAlignment = VerticalAlignment.Center
        lab.Margin = New Thickness(0, 0, 6, 0)
        lab.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        group.Children.Add(lab)

        For Each v As String In values
            Dim btn As New Button()
            btn.Content = textOf(v)
            btn.Style = CType(Application.Current.Resources(If(v = current, "BtnSmall", "BtnGhost")), Style)
            btn.Margin = New Thickness(4, 0, 0, 0)
            btn.Padding = New Thickness(8, 3, 8, 3)
            btn.FontSize = 11
            Dim captured As String = v
            AddHandler btn.Click, Sub(s As Object, e As RoutedEventArgs) onPick(captured)
            group.Children.Add(btn)
        Next
        parent.Children.Add(group)
    End Sub

    Private Sub BuildRows()
        If ListMods Is Nothing Then Return
        UpdateSubmitVisibility()
        ReloadInstalled()
        For Each mc As OnlineMod In _mods
            If Not String.IsNullOrEmpty(mc.Category) AndAlso Not _seenCats.Contains(mc.Category) Then _seenCats.Add(mc.Category)
        Next


        ' 预取全部模组：后台把 793 个都过一遍，拿到完整分类再重建筛选条
        If _source = OnlineSource.Nexus AndAlso Not _catsFetched AndAlso _mods IsNot Nothing AndAlso _mods.Count > 0 Then
            _catsFetched = True
            SetStatus("正在预取全部分类（约 20 页，首次稍慢）…", "info")
            Task.Run(Sub()
                         Try
                             Dim all As List(Of String) = ModNexusGql.FetchAllCategories()
                             Ui(Sub()
                                    For Each c As String In all
                                        If Not _seenCats.Contains(c) Then _seenCats.Add(c)
                                    Next
                                    ModBase.LogInfo("分类预取完成：" & _seenCats.Count & " 个 -> " & String.Join("/", _seenCats))
                                    BuildFilterBar()
                                    BuildRows()
                                End Sub)
                         Catch ex As Exception
                             ModBase.LogWarn("分类预取失败：" & ex.Message)
                         End Try
                     End Sub)
        End If
        BuildFilterBar()
        If BtnTrending IsNot Nothing Then
            If _source = OnlineSource.Nexus Then
                BtnLatest.Content = "下载最多"
                BtnTrending.Content = "点赞最多"
                BtnUpdated.Content = "最近更新"
            Else
                BtnLatest.Content = "最新发布"
                BtnTrending.Content = "热门"
                BtnUpdated.Content = "最近更新"
            End If
        End If
        ListMods.Children.Clear()
        Dim kw As String = If(TxtSearch Is Nothing, "", TxtSearch.Text).Trim().ToLowerInvariant()
        Dim shown As Integer = 0
        For Each m As OnlineMod In _mods
            If kw.Length > 0 AndAlso
               Not (m.Name.ToLowerInvariant().Contains(kw) OrElse
                    m.Summary.ToLowerInvariant().Contains(kw) OrElse
                    m.Author.ToLowerInvariant().Contains(kw) OrElse
                    m.Category.ToLowerInvariant().Contains(kw) OrElse
                    CompatText(m).Contains(kw)) Then
                Continue For
            End If
            If Not MatchesCurrentFilters(m) Then Continue For
            ListMods.Children.Add(BuildRow(m))
            shown += 1
        Next

        ' 列表底部：翻页条（上一页 / 第 N 页 / 下一页）
        If _mods.Count > 0 Then ListMods.Children.Add(BuildPager())

        If LabStatus IsNot Nothing Then LabStatus.Text = FilteredStatus(_statusText)

        If _mods.Count = 0 Then
            ShowEmpty("列表是空的", "换一个分类、换个关键词，或者稍后刷新。")
        ElseIf shown = 0 Then
            ShowEmpty("没有匹配的模组", "换个关键词或放宽筛选条件试试；想搜全站就点「搜索」。")
        Else
            PanelEmpty.Visibility = Visibility.Collapsed
        End If
    End Sub

    ''' <summary>列表到底了：说清楚「没有下一页」，并给出到网站核对的入口。</summary>
    ''' <summary>翻页条：上一页 / 第 N 页 / 下一页；只有一页时退回「到底了」。</summary>
    Private Function BuildPager() As FrameworkElement
        Dim pages As Integer = PageCount()
        If pages <= 1 Then Return BuildEndOfList()

        Dim panel As New StackPanel()
        panel.Orientation = Orientation.Horizontal
        panel.HorizontalAlignment = HorizontalAlignment.Center
        panel.Margin = New Thickness(0, 6, 0, 10)

        Dim prevBtn As New Button()
        prevBtn.Content = "上一页"
        prevBtn.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        prevBtn.MinWidth = 88
        prevBtn.IsEnabled = _pageNo > 1
        AddHandler prevBtn.Click, Sub(s As Object, e As RoutedEventArgs) GoPage(_pageNo - 1)
        panel.Children.Add(prevBtn)

        Dim lab As New TextBlock()
        lab.Text = "第 " & _pageNo & " / " & pages & " 页　共 " & _total & " 个"
        lab.FontSize = 12
        lab.VerticalAlignment = VerticalAlignment.Center
        lab.Margin = New Thickness(14, 0, 14, 0)
        lab.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        panel.Children.Add(lab)

        Dim jumpAsm As New TextBox()
        jumpAsm.Style = CType(Application.Current.Resources("InputBox"), Style)
        jumpAsm.Width = 54
        jumpAsm.Height = 30
        jumpAsm.Margin = New Thickness(12, 0, 6, 0)
        jumpAsm.VerticalContentAlignment = VerticalAlignment.Center
        jumpAsm.TextAlignment = TextAlignment.Center
        jumpAsm.Text = CStr(_pageNo)
        jumpAsm.ToolTip = "输入页码后点跳转，回车也行"
        AddHandler jumpAsm.PreviewMouseLeftButtonDown, Sub(s As Object, e As MouseButtonEventArgs)
                                                          jumpAsm.SelectAll()
                                                      End Sub
        AddHandler jumpAsm.KeyDown, Sub(s As Object, e As KeyEventArgs)
                                        If e.Key = Key.Enter Then
                                            e.Handled = True
                                            JumpToPage(jumpAsm.Text)
                                        End If
                                    End Sub
        panel.Children.Add(jumpAsm)

        Dim goBtn As New Button()
        goBtn.Content = "跳转"
        goBtn.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        goBtn.MinWidth = 60
        goBtn.Margin = New Thickness(0, 0, 14, 0)
        AddHandler goBtn.Click, Sub(s As Object, e As RoutedEventArgs) JumpToPage(jumpAsm.Text)
        panel.Children.Add(goBtn)

        Dim nextBtn As New Button()
        nextBtn.Content = "下一页"
        nextBtn.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        nextBtn.MinWidth = 88
        nextBtn.IsEnabled = _pageNo < pages
        AddHandler nextBtn.Click, Sub(s As Object, e As RoutedEventArgs) GoPage(_pageNo + 1)
        panel.Children.Add(nextBtn)
        Return panel
    End Function

    Private Function PageCount() As Integer
        If _total <= 0 Then Return If(_complete, 1, _pageNo + 1)
        Return Math.Max(1, CInt(Math.Ceiling(_total / CDbl(PageSize))))
    End Function

    ''' <summary>跳到指定页（输入框回车或点「跳转」）。</summary>
    Private Sub JumpToPage(text As String)
        Dim n As Integer = 0
        Dim s As String = If(text, "").Trim()
        If s.Length = 0 OrElse Not Integer.TryParse(s, n) Then
            MyHint.Show("页码要填数字", "warn")
            Return
        End If
        Dim pages As Integer = PageCount()
        If n < 1 OrElse n > pages Then
            MyHint.Show("只有 1 ~ " & pages & " 页", "warn")
            Return
        End If
        GoPage(n)
    End Sub
    Private Sub GoPage(target As Integer)
        Dim pages As Integer = PageCount()
        Dim n As Integer = Math.Max(1, Math.Min(target, pages))
        If n = _pageNo Then Return
        _pageNo = n
        _loadedOnce = False
        LoadPage(False)
    End Sub
    Private Function BuildEndOfList() As FrameworkElement
        Dim panel As New StackPanel()
        panel.Orientation = Orientation.Horizontal
        panel.HorizontalAlignment = HorizontalAlignment.Center
        panel.Margin = New Thickness(0, 6, 0, 10)

        Dim line As New TextBlock()
        Dim where As String = ModOnline.SourceName(_source)
        If _keyword.Length >= 2 AndAlso _source = OnlineSource.GameBanana Then
            line.Text = "搜索「" & _keyword & "」已经到底了 · 共 " & _mods.Count & " 个"
        ElseIf _source = OnlineSource.Nexus Then
            line.Text = "已显示 " & _mods.Count & " 个" & If(_complete, "", "（点下面的「加载更多」继续，或直接搜索）")
        ElseIf _source = OnlineSource.GitHub Then
            line.Text = "已经到底了 · 仓库库共 " & _total & " 个（GitHub 搜索按最近更新排序，可换关键词）"
        ElseIf _source = OnlineSource.Community Then
            If HasFilter() Then
                Dim shownNow As Integer = 0
                For Each m As OnlineMod In _mods
                    If MatchesCurrentFilters(m) Then shownNow += 1
                Next
                line.Text = "筛选结果就这 " & shownNow & " 个（总共 " & _total & " 个）"
            Else
                line.Text = "已经到底了 · 共 " & _total & " 个（来自若白模组网，可点右边打开核对）"
            End If
        Else
            line.Text = "已经到底了 · 共 " & _total & " 个（" & where & " 上这个游戏目前就这些，可点右边核对）"
        End If
        line.FontSize = 11
        line.VerticalAlignment = VerticalAlignment.Center
        line.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        panel.Children.Add(line)

        Dim btn As New Button()
        btn.Content = If(_source = OnlineSource.Community, "打开索引", "去 " & where & " 核对")
        btn.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btn.Margin = New Thickness(6, 0, 0, 0)
        AddHandler btn.Click,
            Sub(s As Object, e As RoutedEventArgs)
                Select Case _source
                    Case OnlineSource.Nexus
                        OpenUrl(ModNexus.SiteGameUrl)
                    Case OnlineSource.Community
                        OpenUrl(ModCommunity.ConfigUrl())
                    Case Else
                        OpenUrl(ModBanana.GameUrl)
                End Select
            End Sub
        panel.Children.Add(btn)
        Return panel
    End Function

    Private Function BuildRow(m As OnlineMod) As FrameworkElement
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 10, 12, 10)
        card.Margin = New Thickness(0, 0, 0, 6)

        Dim g As New Grid()
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim left As New StackPanel()
        Dim titleRow As New StackPanel()
        titleRow.Orientation = Orientation.Horizontal
        Dim name As New TextBlock()
        name.Text = m.Name
        name.FontWeight = FontWeights.SemiBold
        name.VerticalAlignment = VerticalAlignment.Center
        titleRow.Children.Add(name)

        If Not String.IsNullOrEmpty(m.Version) Then
            Dim ver As New TextBlock()
            ver.Text = m.Version
            ver.FontSize = 11
            ver.Margin = New Thickness(8, 0, 0, 0)
            ver.VerticalAlignment = VerticalAlignment.Center
            ver.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
            titleRow.Children.Add(ver)
        End If
        If m.Adult Then titleRow.Children.Add(MakeChip("成人内容", "BrushWarn"))
        If Not m.HasFiles Then titleRow.Children.Add(MakeChip("无文件", "BrushSub"))
        AddCompatChips(titleRow, m)
        If m.ReplacedBy.Length > 0 Then
            titleRow.Children.Add(MakeChip("已被取代", "BrushWarn"))
        End If
        If m.BepInExMin.Length > 0 AndAlso Not ModBepInEx.MeetsMin(ModMain.Game, m.BepInExMin) Then
            titleRow.Children.Add(MakeChip("需 BepInEx " & m.BepInExMin, "BrushWarn"))
        End If
        left.Children.Add(titleRow)

        Dim meta As New TextBlock()
        meta.FontSize = 11
        meta.Margin = New Thickness(0, 3, 0, 0)
        meta.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        Dim parts As New List(Of String)()
        If Not String.IsNullOrEmpty(m.Author) Then parts.Add("作者 " & m.Author)
        If Not String.IsNullOrEmpty(m.Category) Then parts.Add(CatText(m.Category))
        If m.Source = OnlineSource.GameBanana Then
            parts.Add("浏览 " & FormatCount(m.Downloads))
        ElseIf m.Source = OnlineSource.Community AndAlso m.Downloads <= 0 Then
            ' 热度榜还没拉到就不显示，免得一排「下载 0」
        Else
            parts.Add("下载 " & FormatCount(m.Downloads))
        End If
        If m.Likes > 0 Then parts.Add("赞 " & FormatCount(m.Likes))
        If m.UpdatedText.Length > 0 Then parts.Add("更新于 " & m.UpdatedText)
        If Not String.IsNullOrEmpty(m.ReleaseDate) Then parts.Add("发布 " & m.ReleaseDate)
        meta.Text = String.Join("　·　", parts.ToArray())
        left.Children.Add(meta)

        Dim sumBlock As TextBlock = Nothing
        If Not String.IsNullOrEmpty(m.Summary) Then
            Dim sum2 As New TextBlock()
            sumBlock = sum2
            sum2.Text = m.Summary
            sum2.FontSize = 12
            sum2.TextWrapping = TextWrapping.Wrap
            sum2.Margin = New Thickness(0, 4, 0, 0)
            sum2.MaxHeight = 34
            sum2.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
            left.Children.Add(sum2)
        End If

        ' 译文行（点「译」后显示）
        Dim transText As New TextBlock()
        transText.FontSize = 12
        transText.TextWrapping = TextWrapping.Wrap
        transText.Margin = New Thickness(0, 3, 0, 0)
        transText.MaxHeight = 46
        transText.Visibility = Visibility.Collapsed
        transText.SetResourceReference(TextBlock.ForegroundProperty, "BrushAccent")
        left.Children.Add(transText)
        g.Children.Add(left)

        Dim actions As New StackPanel()
        actions.Orientation = Orientation.Horizontal
        actions.VerticalAlignment = VerticalAlignment.Center
        Grid.SetColumn(actions, 1)

        Dim installing As Boolean = _installingId.Length > 0 AndAlso
                                    String.Equals(m.Id, _installingId, StringComparison.OrdinalIgnoreCase)
        Dim installedRef As ModInstallRef = Nothing
        Dim isInstalled As Boolean = m.Source = OnlineSource.Community AndAlso _installed.TryGetValue(m.Id, installedRef)

        If installing Then
            ' 正在下载/安装这一行：显示进度态，不再是按钮
            Dim busyChip As New Border()
            busyChip.CornerRadius = New CornerRadius(4)
            busyChip.Padding = New Thickness(8, 4, 8, 4)
            busyChip.MinWidth = 92
            busyChip.SetResourceReference(Border.BackgroundProperty, "BrushAccentSoft")
            Dim busyText As New TextBlock()
            busyText.FontSize = 12
            busyText.HorizontalAlignment = HorizontalAlignment.Center
            busyText.SetResourceReference(TextBlock.ForegroundProperty, "BrushAccent")
            busyText.FontWeight = FontWeights.SemiBold
            busyText.Text = "安装中…"
            busyChip.Child = busyText
            actions.Children.Add(busyChip)
        ElseIf isInstalled Then
            ' 已装过：显示绿色「已安装」，不再是按钮
            Dim done As New Border()
            done.CornerRadius = New CornerRadius(4)
            done.Padding = New Thickness(8, 4, 8, 4)
            done.Background = Res("BrushCard")
            done.MinWidth = 92
            Dim doneText As New TextBlock()
            doneText.FontSize = 12
            doneText.HorizontalAlignment = HorizontalAlignment.Center
            doneText.SetResourceReference(TextBlock.ForegroundProperty, "BrushOk")
            doneText.FontWeight = FontWeights.SemiBold
            Dim newer As Boolean = False
            If m.Version.Length > 0 AndAlso installedRef IsNot Nothing AndAlso installedRef.Version.Length > 0 Then
                newer = ModVersions.Compare(m.Version, installedRef.Version) > 0
            End If
            doneText.Text = If(newer, "已安装（有更新）", "已安装")
            done.Child = doneText
            actions.Children.Add(done)
        Else
            Dim btnInstall As New Button()
            btnInstall.Content = "下载并安装"
            btnInstall.Style = CType(Application.Current.Resources("BtnSmall"), Style)
            btnInstall.IsEnabled = m.HasFiles
            AddHandler btnInstall.Click, Sub(s As Object, e As RoutedEventArgs) InstallMod(m)
            actions.Children.Add(btnInstall)
        End If

        If ModTrans.Enabled() Then
            Dim btnTrans As New Button()
            btnTrans.Content = "译"
            btnTrans.Style = CType(Application.Current.Resources("BtnGhost"), Style)
            btnTrans.Margin = New Thickness(4, 0, 0, 0)
            btnTrans.ToolTip = "把名称和简介翻成中文，再点一次切回原文"
            AddHandler btnTrans.Click, Sub(s3 As Object, e3 As RoutedEventArgs)
                                           TranslateRow(m, transText, btnTrans)
                                       End Sub
            actions.Children.Add(btnTrans)
        End If

        Dim btnPage As New Button()
        btnPage.Content = "网页"
        btnPage.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btnPage.Margin = New Thickness(4, 0, 0, 0)
        AddHandler btnPage.Click, Sub(s As Object, e As RoutedEventArgs) OpenUrl(m.PageUrl)
        actions.Children.Add(btnPage)

        g.Children.Add(actions)
        card.Child = g
        Return card
    End Function

    ''' <summary>兼容性标签的可搜索文本（搜「正式」「试玩」也能过滤）。</summary>
    Private Function CompatText(m As OnlineMod) As String
        If m.CompatTags Is Nothing Then Return ""
        Dim sb As New Text.StringBuilder()
        For Each t As String In m.CompatTags
            Dim lower As String = If(t, "").Trim().ToLowerInvariant()
            If lower = "release" Then sb.Append(" 正式版")
            If lower.StartsWith("demo") Then sb.Append(" 试玩版")
            If lower = "unknown" Then sb.Append(" 兼容待确认")
            sb.Append(" ").Append(lower)
        Next
        Return sb.ToString()
    End Function

    ''' <summary>把索引里的 compat 值翻成人话标签。</summary>
    Private Sub AddCompatChips(titleRow As StackPanel, m As OnlineMod)
        If m.CompatTags Is Nothing OrElse m.CompatTags.Count = 0 Then Return
        For Each raw As String In m.CompatTags
            Dim tag As String = If(raw, "").Trim()
            If tag.Length = 0 Then Continue For
            Dim lower As String = tag.ToLowerInvariant()
            If lower = "release" Then
                titleRow.Children.Add(MakeChip("正式版", "BrushAccent"))
            ElseIf lower = "unknown" Then
                titleRow.Children.Add(MakeChip("兼容待确认", "BrushSub"))
            ElseIf lower.StartsWith("demo") Then
                Dim ver As String = tag.Substring(4).TrimStart("-"c, " "c, "_"c)
                titleRow.Children.Add(MakeChip("试玩版" & If(ver.Length > 0, " " & ver, ""), "BrushWarn"))
            Else
                titleRow.Children.Add(MakeChip(tag, "BrushSub"))
            End If
        Next
    End Sub

    Private Function MakeChip(text As String, colorKey As String) As FrameworkElement
        Dim chip As New Border()
        chip.CornerRadius = New CornerRadius(4)
        chip.Padding = New Thickness(6, 1, 6, 1)
        chip.Margin = New Thickness(8, 0, 0, 0)
        chip.VerticalAlignment = VerticalAlignment.Center
        chip.SetResourceReference(Border.BackgroundProperty, "BrushHover")
        Dim t As New TextBlock()
        t.Text = text
        t.FontSize = 10
        t.SetResourceReference(TextBlock.ForegroundProperty, colorKey)
        chip.Child = t
        Return chip
    End Function

    Private Function FormatCount(n As Long) As String
        If n >= 1000000 Then Return (n / 1000000.0).ToString("0.0") & "M"
        If n >= 1000 Then Return (n / 1000.0).ToString("0.0") & "k"
        Return n.ToString()
    End Function

    ' ---------------- 下载安装 ----------------

    Private Sub InstallMod(m As OnlineMod)
        If m Is Nothing OrElse _busy Then Return
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then
            MyMsg.Info(FormMain.Current, "先选游戏目录", "回到「主页」选择包含 CasualtiesUnknown.exe 的文件夹，再回来下载。")
            Return
        End If
        ' 索引标记了 replaced_by：提醒用户改用新条目
        If m.ReplacedBy.Length > 0 Then
            Dim goOn As Boolean = MyMsg.Confirm(FormMain.Current, "这个条目已被取代",
                                                 "「" & m.Name & "」已被新条目取代（id：" & m.ReplacedBy & "）。" & vbCrLf & vbCrLf &
                                                 "建议改用它，作者一般不再更新这个版本。仍然安装吗？", "仍然安装", "去找新的")
            If Not goOn Then Return
        End If

        ' 检查 BepInEx 版本要求（索引里的 bepinex_min）
        If m.BepInExMin.Length > 0 AndAlso Not ModBepInEx.MeetsMin(ModMain.Game, m.BepInExMin) Then
            Dim ask As Boolean = MyMsg.Confirm(FormMain.Current, "需要的 BepInEx 版本更高",
                                                "「" & m.Name & "」要求 BepInEx ≥ " & m.BepInExMin & "，" & vbCrLf &
                                                "你现在装的是 " & ModBepInEx.InstalledVersion(ModMain.Game) & "。" & vbCrLf & vbCrLf &
                                                "建议先去「主页」把 BepInEx 装/更新到最新，再回来安装。" & vbCrLf &
                                                "仍然继续安装吗？", "仍然安装", "先去更新")
            If Not ask Then
                Dim fm As FormMain = FormMain.Current
                If fm IsNot Nothing Then fm.GoToPage(0)
                Return
            End If
        End If

        ' 免 Key 浏览：直接尝试自动下载；需要登录才弹窗口
        If m.Source = OnlineSource.Nexus Then
            OpenNexusWeb(m)
            MyHint.Show("正在尝试自动下载，需要登录时会弹窗", "warn")
            Return
        End If

        SetBusy(True)
        _installingId = m.Id
        BuildRows()
        SetStatus("正在读取「" & m.Name & "」的文件…")
        Dim game As GameInfo = ModMain.Game
        Dim item As OnlineMod = m
        Task.Run(Sub()
                     Try
                         ' 下载一开始就上报一次（fire-and-forget，失败不影响下载）
                         If item.Source = OnlineSource.Community Then ModCommunity.HitDownload(item.Id)
                         Dim dl As OnlineDownload = ModOnline.ResolveDownload(item.Source, item.Id)
                         Dim ext As String = Path.GetExtension(dl.FileName)
                         If String.IsNullOrEmpty(ext) Then ext = ".zip"
                         Dim dir As String = Path.Combine(ModBase.DataDir(), "downloads")
                         Directory.CreateDirectory(dir)
                         Dim target As String = Path.Combine(dir, ModArchive.SanitizeFolderName(item.Name) & "_" & item.Id & ext)
                         SetStatus("正在下载 " & dl.FileName & If(dl.SizeBytes > 0, "（" & ModBase.HumanSize(dl.SizeBytes) & "）", "") & "…")
                         Dim downloaded As Boolean = False
                         Dim progressCb As Action(Of Long, Long) = Sub(done As Long, total As Long)
                                                                      If total > 0 Then
                                                                          Ui(Sub() SetStatus("正在下载 " & ModBase.HumanSize(done) & " / " & ModBase.HumanSize(total) & "…"))
                                                                      End If
                                                                  End Sub
                         Dim sizeText As String = If(dl.SizeBytes > 0, dl.SizeBytes.ToString() & " 字节", "未知")
                         Try
                             ModOnline.Download(dl.Url, target, progressCb)
                             If Not ModCommunity.SizeMatches(target, dl.SizeBytes) Then
                                 Throw New CommunityException("文件大小和索引不一致（索引写 " & sizeText & "，实际下了 " &
                                                              ModBase.HumanSize(New IO.FileInfo(target).Length) & "），换镜像重试。", 0)
                             End If
                             downloaded = True
                         Catch firstEx As Exception
                             If dl.Mirrors Is Nothing OrElse dl.Mirrors.Count = 0 Then Throw
                             ModBase.LogWarn("主下载地址失败，尝试索引镜像：" & firstEx.Message)
                             For Each mirror As String In dl.Mirrors
                                 Try
                                     Ui(Sub() SetStatus("换镜像下载：" & mirror))
                                     ModOnline.Download(mirror, target, progressCb)
                                     If Not ModCommunity.SizeMatches(target, dl.SizeBytes) Then
                                         ModBase.LogWarn("镜像文件大小不符，继续下一个：" & mirror)
                                         Continue For
                                     End If
                                     downloaded = True
                                     Exit For
                                 Catch ex2 As Exception
                                     ModBase.LogWarn("镜像失败 " & mirror & "：" & ex2.Message)
                                 End Try
                             Next
                             If Not downloaded Then Throw
                         End Try

                         ' 索引给了 size 再核一次（下载时已核过，这里防镜像换文件）
                         If Not ModCommunity.SizeMatches(target, dl.SizeBytes) Then
                             Try
                                 IO.File.Delete(target)
                             Catch ex As Exception
                             End Try
                             Throw New CommunityException("文件大小和索引不一致，已删除。", 0)
                         End If
                         ModBase.LogInfo("大小校验通过：" & ModBase.HumanSize(New IO.FileInfo(target).Length))

                         ' 索引给了哈希就校验，防止被掉包
                         If Not String.IsNullOrEmpty(dl.Sha256) Then
                             Ui(Sub() SetStatus("正在校验文件哈希…"))
                             If Not ModCommunity.VerifyFileSha256(target, dl.Sha256) Then
                                 Try
                                     IO.File.Delete(target)
                                 Catch ex As Exception
                                 End Try
                                 Throw New CommunityException("文件哈希和索引里不一致，已删除。" & vbCrLf &
                                                              "可能是下载被中间人改动，或站长更新了文件但没更新 sha256。", 0)
                             End If
                             ModBase.LogInfo("sha256 校验通过：" & dl.Sha256.Substring(0, 12) & "…")
                         End If

                         Dim isDll As Boolean = Path.GetExtension(target).Equals(".dll", StringComparison.OrdinalIgnoreCase)
                         If Not isDll AndAlso Not ModArchive.IsMaybeExtractable(target) Then
                             Ui(Sub()
                                    SetStatus("已下载到：" & target, "warn")
                                    OpenFolderOf(target)
                                    MyMsg.Info(FormMain.Current, "下载完成，需要手动安装",
                                               "这个文件不是压缩包也不是 dll（" & Path.GetExtension(target) & "），工具不会自动装。" & vbCrLf &
                                               "已为你打开所在文件夹。" & vbCrLf & vbCrLf & target)
                                End Sub)
                             Return
                         End If

                         Ui(Sub() SetStatus("下载完成，正在安装…"))
                         ' 重装同一个模组时先清掉旧的那份，避免 plugins 里堆出「可见陷阱 (2)(3)…」
                         Dim previous As ModInstallRef = ModInstalls.Find(item.Id)
                         If previous IsNot Nothing AndAlso Not String.IsNullOrEmpty(previous.Target) Then
                             Try
                                 If ModInstalls.TargetIsPluginsRoot(previous.Target) Then
                                     ' 平铺安装：只能删这条记录自己写过的文件，整个 plugins 不能动
                                     Dim removed As Integer = ModInstalls.DeleteOwnedFiles(previous)
                                     ModBase.LogInfo("重装前已移除旧的平铺文件：" & removed & " 个")
                                 ElseIf IO.Directory.Exists(previous.Target) OrElse IO.File.Exists(previous.Target) Then
                                     ModPlugins.DeleteEntry(game.PluginsDir, previous.Target)
                                     ModBase.LogInfo("重装前已移除旧版本：" & previous.Target)
                                 End If
                             Catch ex As Exception
                                 ModBase.LogWarn("移除旧版本失败（继续安装）：" & ex.Message)
                             End Try
                         End If
                         Dim result As ArchiveInstallResult
                         If isDll Then
                             result = ModArchive.InstallSingleFile(game, target, item.Name, dl.FileName, item.Id)
                         Else
                             result = ModArchive.InstallArchive(game, target, item.Name, item.Id)
                         End If
                         Ui(Sub()
                                ' 记账：之后「模组 → 检查更新」靠这个判断版本
                                If item.Source = OnlineSource.Community Then
                                    ModInstalls.Record(New ModInstallRef With {
                                        .Id = item.Id, .Source = "community", .Name = item.Name,
                                        .Version = item.Version, .Sha256 = If(dl.Sha256, ""),
                                        .Kind = If(ModInstalls.TargetIsPluginsRoot(result.TargetDir), "flat", "folder"),
                                        .Target = result.TargetDir,
                                        .Files = ModArchive.RelativeFileList(game.Dir, result.Files),
                                        .InstalledAt = DateTime.Now.ToString("yyyy-MM-dd")})
                                End If
                                SetStatus("装好了：" & result.Written & " 个文件 · " & result.Message, "ok")
                                MyHint.Show("已安装：" & item.Name, "ok")
                                ' 列表里把这一行的按钮换成绿色「已安装」
                                BuildRows()
                                Dim fm As FormMain = FormMain.Current
                                If fm IsNot Nothing Then fm.RefreshAll()
                            End Sub)
                     Catch ex As NexusException
                         Ui(Sub()
                                SetStatus(ex.Message, "error")
                                If ex.Status = 403 Then
                                    ' Nexus 只给 Premium 账号 API 直链；免费账号要人到网页上点
                                    OpenNexusWeb(item)
                                    MyMsg.Info(FormMain.Current, "Nexus 不给免费账号直链",
                                               "这是 N 网的限制，不是 Key 填错了：" & vbCrLf &
                                               "· API 直链只发给 Premium 账号（401/403 都是这个原因）" & vbCrLf & vbCrLf &
                                               "已经帮你打开这个模组的「Files 文件页」，可以：" & vbCrLf &
                                               "1. 点 Mod Manager Download（如果你装过 MO2/Vortex），或" & vbCrLf &
                                               "2. 点 Slow Download 下载（免费账号等 5 秒）" & vbCrLf &
                                               "3. 下好的文件直接拖进本窗口，会自动解压安装")
                                End If
                            End Sub)
                     Catch ex As BananaException
                         Ui(Sub() SetStatus(ex.Message, "error"))
                     Catch ex As Exception
                         ModBase.LogError("在线安装失败：" & ex.ToString())
                         Ui(Sub() SetStatus(ModBase.FriendlyException(ex), "error"))
                     Finally
                         Ui(Sub()
                                _installingId = ""
                                SetBusy(False)
                                BuildRows()
                            End Sub)
                     End Try
                 End Sub)
    End Sub

    Private Sub OpenUrl(url As String)
        Try
            If String.IsNullOrEmpty(url) Then Return
            Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
        Catch ex As Exception
            ModBase.LogWarn("打开链接失败：" & ex.Message)
        End Try
    End Sub

    Private Sub OpenFolderOf(path As String)
        ModBase.OpenInExplorer(path)
    End Sub

    ' ---------------- 交互 ----------------

    Private Sub SwitchSource(source As OnlineSource)
        If _busy Then Return
        If source = _source Then Return
        _source = source
        _keyword = ""
        _mods.Clear()
        _loadedOnce = False
        _complete = True
        _nextPage = 1
        BuildRows()
        UpdateSourceUi()
        SetStatus("")
        LoadPage(True)
    End Sub

    Private Sub BtnSrcBanana_Click(sender As Object, e As RoutedEventArgs)
        SwitchSource(OnlineSource.GameBanana)
    End Sub


    Private Sub BtnSrcCommunity_Click(sender As Object, e As RoutedEventArgs)
        SwitchSource(OnlineSource.Community)
    End Sub

    Private Sub BtnSubmit_Click(sender As Object, e As RoutedEventArgs)
        Dim u As String = ModCommunity.EffectiveSubmitUrl()
        If u.Length = 0 Then
            MyHint.Show("还没有设置投稿地址", "warn")
            Return
        End If
        OpenUrl(u)
        MyMsg.Info(FormMain.Current, "投稿模组",
                   "已经打开了投稿页。一般需要填：" & vbCrLf &
                   "· 模组名称 / 版本 / 作者" & vbCrLf &
                   "· 简介" & vbCrLf &
                   "· 下载地址（GitHub Release、蓝奏云等直链都行）" & vbCrLf &
                   "· 可选：SHA256（填了客户端会校验，更安全）" & vbCrLf & vbCrLf &
                   "审核通过后，所有人打开「社区索引」就能看到。")
    End Sub

    Private Sub BtnSrcNexus_Click(sender As Object, e As RoutedEventArgs)
        SwitchSource(OnlineSource.Nexus)
    End Sub

    Private Sub TxtSearch_KeyDown(sender As Object, e As Windows.Input.KeyEventArgs)
        If e.Key = Windows.Input.Key.Enter Then
            StartSearch()
            e.Handled = True
        End If
    End Sub

    Private Sub BtnSearch_Click(sender As Object, e As RoutedEventArgs)
        StartSearch()
    End Sub

    Private Sub StartSearch()
        Dim kw As String = If(TxtSearch.Text, "").Trim()
        If _source = OnlineSource.Nexus Then
            ' Nexus 没有站内搜索接口：只做本地过滤，并说清楚
            _keyword = ""
            BuildRows()
            SetStatus("正在 Nexus 搜索「" & kw & "」…")
            Return
        End If
        If kw.Length < 2 Then
            MyHint.Show("至少输入 2 个字符再搜", "warn")
            Return
        End If
        _keyword = kw
        _loadedOnce = True
        LoadPage(True)
    End Sub


    Private Sub BtnSite_Click(sender As Object, e As RoutedEventArgs)
        Select Case _source
            Case OnlineSource.Nexus
                OpenUrl(ModNexus.SiteGameUrl)
            Case OnlineSource.Community
                OpenUrl(ModCommunity.EffectiveSubmitUrl())
            Case Else
                OpenUrl(ModBanana.GameUrl)
        End Select
    End Sub

    Private Sub BtnReload_Click(sender As Object, e As RoutedEventArgs)
        _keyword = ""
        _loadedOnce = False
        If _source = OnlineSource.Community Then ModCommunity.ClearCache()
        LoadPage(True)
    End Sub

    Private Sub ChangeSort(index As Integer)
        _sortIndex = index
        _keyword = ""
        UpdateSortButtons()
        _loadedOnce = False
        LoadPage(True)
    End Sub

    Private Sub BtnLatest_Click(sender As Object, e As RoutedEventArgs)
        ChangeSort(0)
    End Sub

    Private Sub BtnTrending_Click(sender As Object, e As RoutedEventArgs)
        ChangeSort(1)
    End Sub

    Private Sub BtnUpdated_Click(sender As Object, e As RoutedEventArgs)
        ChangeSort(2)
    End Sub


    ''' <summary>用内嵌 WebView2 打开模组的 Files 页，用户点下载后自动接管并安装。</summary>
    Private Sub OpenNexusWeb(item As OnlineMod)
        Dim modName As String = item.Name
        Dim modId As String = item.Id
        Dim game As GameInfo = ModMain.Game
        Dim targetUrl As String = ModNexus.FilesTabUrl(modId)

        Dim callback As New Func(Of String, Boolean)(
            Function(path As String) As Boolean
                Try
                    Dim res As ArchiveInstallResult
                    If IO.Path.GetExtension(path).Equals(".dll", StringComparison.OrdinalIgnoreCase) Then
                        res = ModArchive.InstallSingleFile(game, path, modName, IO.Path.GetFileName(path), modId)
                    Else
                        res = ModArchive.InstallArchive(game, path, modName, modId)
                    End If
                    ModBase.LogInfo("网页下载安装：" & modName & "，" & res.Written & " 个文件")
                    Dispatcher.BeginInvoke(Sub()
                                               BuildRows()
                                               Dim fm As FormMain = FormMain.Current
                                               If fm IsNot Nothing Then fm.RefreshAll()
                                           End Sub)
                    Return True
                Catch ex As Exception
                    ModBase.LogWarn("网页下载安装失败：" & ex.Message)
                    Return False
                End Try
            End Function)

        Try
            Dim w As New WinNexusWeb(targetUrl, modName, callback)
            Dim ownerWin As Window = FormMain.Current
            If ownerWin IsNot Nothing Then w.Owner = ownerWin
            w.Show()
        Catch ex As Exception
            ModBase.LogWarn("内嵌浏览器打不开，改用系统浏览器：" & ex.Message)
            OpenUrl(targetUrl)
            MyHint.Show("内嵌浏览器打不开，已用系统浏览器打开网页", "warn")
        End Try
    End Sub

    ''' <summary>翻译当前行的名称+简介（有缓存，不会重复请求）。</summary>
    Private Sub TranslateRow(m As OnlineMod, transText As TextBlock, btn As Button)
        If transText Is Nothing Then Return
        If transText.Visibility = Visibility.Visible Then
            transText.Visibility = Visibility.Collapsed
            btn.Content = "译"
            Return
        End If
        btn.IsEnabled = False
        btn.Content = "…"
        Dim srcName As String = m.Name
        Dim srcSummary As String = m.Summary
        Task.Run(Sub()
                     Try
                         Dim zhName As String = ModTrans.Translate(srcName)
                         Dim zhSum As String = ""
                         If Not String.IsNullOrWhiteSpace(srcSummary) Then zhSum = ModTrans.Translate(srcSummary)
                         Ui(Sub()
                                Dim sb As New TextBlock()
                                Dim parts As New List(Of String)()
                                If zhName.Length > 0 Then parts.Add(zhName)
                                If zhSum.Length > 0 Then parts.Add(zhSum)
                                transText.Text = String.Join(vbCrLf, parts.ToArray())
                                transText.Visibility = Visibility.Visible
                                btn.Content = "中文"
                                btn.IsEnabled = True
                            End Sub)
                     Catch ex As Exception
                         Ui(Sub()
                                btn.Content = "译"
                                btn.IsEnabled = True
                                MyHint.Show("翻译失败：" & ModBase.FriendlyException(ex), "warn")
                            End Sub)
                     End Try
                 End Sub)
    End Sub
End Class
