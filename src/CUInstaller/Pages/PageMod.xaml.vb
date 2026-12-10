Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media

Public Class PageMod

    ''' <summary>已装目录 → 中文显示名（磁盘目录名是英文 slug，界面仍显示中文名）。</summary>
    Private _displayNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)

    Private Sub ReloadDisplayNames()
        Try
            _displayNames = New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
            For Each r As ModInstallRef In ModInstalls.Load()
                If r IsNot Nothing AndAlso Not String.IsNullOrEmpty(r.Target) AndAlso Not String.IsNullOrEmpty(r.Name) Then
                    Dim key As String = IO.Path.GetFullPath(r.Target).TrimEnd(IO.Path.DirectorySeparatorChar)
                    _displayNames(key) = r.Name
                End If
            Next
        Catch ex As Exception
            _displayNames = New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        End Try
    End Sub

    Public Overrides ReadOnly Property Title As String
        Get
            Return "模组"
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

        ' 整页都接受拖放
        Me.AllowDrop = True
        AddHandler Me.DragEnter, AddressOf OnDragOverPage
        AddHandler Me.DragOver, AddressOf OnDragOverPage
        AddHandler Me.DragLeave, AddressOf OnDragLeavePage
        AddHandler Me.Drop, AddressOf OnDropPage
    End Sub

    ' ---------------- 拖放安装 ----------------

    Private Sub OnDragOverPage(sender As Object, e As DragEventArgs)
        Dim ok As Boolean = e.Data IsNot Nothing AndAlso e.Data.GetDataPresent(DataFormats.FileDrop)
        e.Effects = If(ok, DragDropEffects.Copy, DragDropEffects.None)
        If DropOverlay IsNot Nothing Then DropOverlay.Visibility = If(ok, Visibility.Visible, Visibility.Collapsed)
        e.Handled = True
    End Sub

    Private Sub OnDragLeavePage(sender As Object, e As DragEventArgs)
        If DropOverlay IsNot Nothing Then DropOverlay.Visibility = Visibility.Collapsed
    End Sub

    Private Sub OnDropPage(sender As Object, e As DragEventArgs)
        If DropOverlay IsNot Nothing Then DropOverlay.Visibility = Visibility.Collapsed
        Try
            If e.Data Is Nothing OrElse Not e.Data.GetDataPresent(DataFormats.FileDrop) Then Return
            Dim paths As String() = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
            If paths Is Nothing OrElse paths.Length = 0 Then Return
            InstallDropped(paths)
        Catch ex As Exception
            ShowError("处理拖入的文件失败", ex)
        End Try
    End Sub

    Private Sub InstallDropped(paths As String())
        ModDropUi.Install(FormMain.Current, ModMain.Game, paths)
        BuildRows()
        Dim fm As FormMain = FormMain.Current
        If fm IsNot Nothing Then fm.RefreshAll()
    End Sub
    Private Sub UpdateSearchHint()
        If LabSearchHint Is Nothing Then Return
        LabSearchHint.Visibility = If(String.IsNullOrEmpty(TxtSearch.Text), Visibility.Visible, Visibility.Collapsed)
    End Sub

    Public Overrides Sub RefreshPage()
        If TxtSearch IsNot Nothing AndAlso Not TxtSearch.IsKeyboardFocusWithin Then
            If String.IsNullOrEmpty(TxtSearch.Text) Then TxtSearch.Text = ""
        End If
        BuildRows()
    End Sub

    Private Function Keyword() As String
        Return If(TxtSearch.Text, "").Trim()
    End Function

    Private Sub BuildRows()
        If ListMods Is Nothing Then Return
        ListMods.Children.Clear()
        ReloadDisplayNames()

        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then
            LabSummary.Text = ""
            ShowEmpty("先选好游戏目录", "回到「主页」，选择包含 CasualtiesUnknown.exe 的文件夹。")
            Return
        End If

        Dim mods As New List(Of PluginInfo)()
        Try
            mods = ModPlugins.Scan(ModMain.Game)
        Catch ex As Exception
            ShowError("扫描模组失败", ex)
            Return
        End Try

        Dim enabled As Integer = 0
        Dim resCount As Integer = 0
        Dim modCount As Integer = 0
        For Each m As PluginInfo In mods
            If m.IsResourceFolder Then
                resCount += 1
            Else
                modCount += 1
                If m.Enabled Then enabled += 1
            End If
        Next
        LabSummary.Text = "共 " & modCount & " 个模组，启用 " & enabled & " 个，禁用 " & (modCount - enabled) & " 个。" &
                          If(resCount > 0, "　另有 " & resCount & " 个资源目录（贴图/配置，不是插件）。", "") &
                          If(modCount > 0, "　禁用只是改名，不会删文件。", "")

        Try
            Dim dupes As List(Of String) = ModPlugins.FindDuplicateDlls(ModMain.Game)
            If dupes.Count > 0 Then
                LabSummary.Text &= "　·　发现重复库：" & String.Join("、", dupes.ToArray()) & "（可能互相冲突）"
            End If
        Catch ex As Exception
        End Try
        If LabDropHint IsNot Nothing Then
            If ModBase.IsElevated() Then
                LabDropHint.Text = "管理员运行中：从资源管理器拖文件可能被系统拦截，请用「导入模组」"
                LabDropHint.Foreground = CType(Application.Current.Resources("BrushWarn"), Brush)
            Else
                LabDropHint.Text = "可以把 zip / 7z / rar / dll / 文件夹直接拖进来"
                LabDropHint.Foreground = CType(Application.Current.Resources("BrushSub"), Brush)
            End If
        End If

        Dim kw As String = Keyword().ToLowerInvariant()
        Dim shown As Integer = 0
        For Each m As PluginInfo In mods
            If kw.Length > 0 AndAlso Not m.Name.ToLowerInvariant().Contains(kw) Then Continue For
            ListMods.Children.Add(BuildRow(m))
            shown += 1
        Next

        If mods.Count = 0 Then
            ShowEmpty("还没有模组", "把模组（.dll 或模组文件夹）放进 BepInEx\plugins，或点「导入模组」。")
        ElseIf shown = 0 Then
            ShowEmpty("没有匹配的模组", "换个关键词试试。")
        Else
            PanelEmpty.Visibility = Visibility.Collapsed
        End If
    End Sub

    Private Sub ShowEmpty(title As String, hint As String)
        LabEmptyTitle.Text = title
        LabEmptyHint.Text = hint
        PanelEmpty.Visibility = Visibility.Visible
    End Sub

    Private Function BuildRow(m As PluginInfo) As FrameworkElement
        Dim card As New MyCard()
        card.Padding = New Thickness(12, 9, 12, 9)
        card.Margin = New Thickness(0, 0, 0, 6)

        Dim g As New Grid()
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})

        Dim left As New StackPanel()
        Dim titleRow As New StackPanel()
        titleRow.Orientation = Orientation.Horizontal

        Dim name As New TextBlock()
        Dim shownName As String = m.Name
        Try
            Dim key As String = IO.Path.GetFullPath(m.FullPath).TrimEnd(IO.Path.DirectorySeparatorChar)
            Dim mapped As String = ""
            If _displayNames.TryGetValue(key, mapped) AndAlso mapped.Length > 0 Then shownName = mapped
        Catch ex As Exception
        End Try
        name.Text = shownName
        name.FontWeight = FontWeights.SemiBold
        name.VerticalAlignment = VerticalAlignment.Center
        titleRow.Children.Add(name)

        Dim chip As New Border()
        chip.CornerRadius = New CornerRadius(4)
        chip.Padding = New Thickness(6, 1, 6, 1)
        chip.Margin = New Thickness(8, 0, 0, 0)
        chip.VerticalAlignment = VerticalAlignment.Center
        Dim chipText As New TextBlock()
        chipText.FontSize = 10
        If m.IsResourceFolder Then
            chip.SetResourceReference(Border.BackgroundProperty, "BrushHover")
            chipText.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
            chipText.Text = "资源目录"
        ElseIf m.IsEmptyFolder Then
            chip.SetResourceReference(Border.BackgroundProperty, "BrushHover")
            chipText.SetResourceReference(TextBlock.ForegroundProperty, "BrushWarn")
            chipText.Text = "空文件夹"
        ElseIf m.Enabled Then
            chip.SetResourceReference(Border.BackgroundProperty, "BrushAccentSoft")
            chipText.SetResourceReference(TextBlock.ForegroundProperty, "BrushAccent")
            chipText.Text = "已启用"
        Else
            chip.SetResourceReference(Border.BackgroundProperty, "BrushHover")
            chipText.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
            chipText.Text = "已禁用"
        End If
        chip.Child = chipText
        titleRow.Children.Add(chip)
        left.Children.Add(titleRow)

        Dim sub_ As New TextBlock()
        sub_.FontSize = 11
        sub_.Margin = New Thickness(0, 3, 0, 0)
        sub_.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
        sub_.Text = Describe(m)
        left.Children.Add(sub_)
        g.Children.Add(left)

        Dim actions As New StackPanel()
        actions.Orientation = Orientation.Horizontal
        actions.VerticalAlignment = VerticalAlignment.Center
        Grid.SetColumn(actions, 1)

        Dim btnToggle As New Button()
        ' 文案跟随「真实生效状态」，避免按钮写的和做的不一致
        btnToggle.Content = If(m.Enabled, "禁用", "启用")
        ' 资源目录不能改名：改了模组就找不到贴图/配置
        btnToggle.Visibility = If(m.IsResourceFolder, Visibility.Collapsed, Visibility.Visible)
        btnToggle.Style = CType(Application.Current.Resources("BtnSmall"), Style)
        btnToggle.MinWidth = 58
        AddHandler btnToggle.Click, Sub(s As Object, e As RoutedEventArgs) Toggle(m)
        actions.Children.Add(btnToggle)

        Dim btnOpen As New Button()
        btnOpen.Content = "定位"
        btnOpen.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btnOpen.Margin = New Thickness(4, 0, 0, 0)
        AddHandler btnOpen.Click, Sub(s As Object, e As RoutedEventArgs) ModBase.OpenInExplorer(m.FullPath)
        actions.Children.Add(btnOpen)

        Dim btnDelete As New Button()
        btnDelete.Content = "删除"
        btnDelete.Style = CType(Application.Current.Resources("BtnGhost"), Style)
        btnDelete.Margin = New Thickness(4, 0, 0, 0)
        btnDelete.Foreground = CType(Application.Current.Resources("BrushDanger"), Brush)
        btnDelete.SetResourceReference(Button.ForegroundProperty, "BrushDanger")
        ' 配套资源目录不能单独删：删了目录，dll 还在，模组会报资源缺失
        btnDelete.Visibility = If(m.HasCompanionDll, Visibility.Collapsed, Visibility.Visible)
        AddHandler btnDelete.Click, Sub(s As Object, e As RoutedEventArgs) DeleteMod(m)
        actions.Children.Add(btnDelete)

        g.Children.Add(actions)
        card.Child = g
        Return card
    End Function


    ''' <summary>删除一个模组（真的删文件）。先弹窗确认，且只允许删 plugins 目录下的条目。</summary>
    Private Sub DeleteMod(m As PluginInfo)
        If m Is Nothing OrElse String.IsNullOrEmpty(m.FullPath) Then Return
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then Return

        ' 安全检查：只删 BepInEx\plugins 下面的一级子项
        Dim pluginsDir As String = IO.Path.GetFullPath(ModMain.Game.PluginsDir).TrimEnd(IO.Path.DirectorySeparatorChar)
        Dim targetPath As String = IO.Path.GetFullPath(m.FullPath).TrimEnd(IO.Path.DirectorySeparatorChar)
        Dim parent As String = IO.Path.GetDirectoryName(targetPath)
        If parent Is Nothing OrElse Not String.Equals(parent.TrimEnd(IO.Path.DirectorySeparatorChar), pluginsDir, StringComparison.OrdinalIgnoreCase) Then
            MyMsg.Info(FormMain.Current, "不能删除这个位置", "只允许删除 BepInEx\plugins 下面直接放着的东西：" & vbCrLf & targetPath)
            Return
        End If

        ' 统计一下要删掉什么，让确认弹窗说得清楚
        Dim fileCount As Integer = 0
        Dim size As Long = 0
        Try
            If Directory.Exists(targetPath) Then
                For Each f As String In Directory.GetFiles(targetPath, "*", IO.SearchOption.AllDirectories)
                    fileCount += 1
                    size += New IO.FileInfo(f).Length
                Next
            ElseIf File.Exists(targetPath) Then
                fileCount = 1
                size = New IO.FileInfo(targetPath).Length
            End If
        Catch ex As Exception
        End Try

        Dim detail As String = m.Name & "（" & If(m.IsFolder, "文件夹", "dll") & "）" & vbCrLf &
                               "位置：" & targetPath & vbCrLf &
                               "内容：" & fileCount & " 个文件 · " & ModBase.HumanSize(size) & vbCrLf & vbCrLf &
                               "删除会把文件真正删掉，不能靠改回来恢复。" & vbCrLf &
                               "如果只是想让它不加载，点「禁用」就行（只改名，不删文件）。"
        If Not MyMsg.Confirm(FormMain.Current, "确定删除这个模组？", detail, "删除", "取消") Then Return

        Try
            Dim removed As Integer = ModPlugins.DeleteEntry(pluginsDir, targetPath)
            PruneInstallRecords()
            BuildRows()
            MyHint.Show("已删除：" & m.Name & "（" & removed & " 个文件）", "ok")
        Catch ex As Exception
            ShowError("删除失败（可能有文件被占用）", ex)
        End Try
    End Sub

    ''' <summary>删掉台账里那些目标已经不存在的记录，避免「检查更新」报一堆已下架。</summary>
    Private Sub PruneInstallRecords()
        Try
            Dim refs As List(Of ModInstallRef) = ModInstalls.Load()
            Dim keep As New List(Of ModInstallRef)()
            Dim changed As Boolean = False
            For Each r As ModInstallRef In refs
                Dim alive As Boolean = False
                If ModInstalls.TargetIsPluginsRoot(r.Target) Then
                    ' 平铺安装：Target 永远是 plugins 根，只能看它自己的文件还在不在
                    For Each p As String In ModInstalls.OwnedPaths(r)
                        If File.Exists(p) OrElse File.Exists(p & ".disabled") Then
                            alive = True
                            Exit For
                        End If
                    Next
                Else
                    alive = r.Target.Length > 0 AndAlso Directory.Exists(r.Target)
                End If
                If alive Then keep.Add(r) Else changed = True
            Next
            If changed Then
                ModInstalls.Save(keep)
                ModBase.LogInfo("已清理 " & (refs.Count - keep.Count) & " 条失效的安装记录")
            End If
        Catch ex As Exception
        End Try
    End Sub

    Private Function Describe(m As PluginInfo) As String
        If m.IsFolder Then
            If m.IsResourceFolder Then
                Dim extra As String = If(m.HasCompanionDll, "，配合 " & m.CompanionDll & " 使用", "")
                Return "资源目录 · " & m.FileCount & " 个文件" & extra & "（不是插件，不要单独禁用）"
            End If
            If m.IsEmptyFolder Then Return "空文件夹 · 里面一个文件都没有，可以删掉"
            Dim parts As New List(Of String)()
            If m.DllCount > 0 Then parts.Add("生效中 " & m.DllCount & " 个 dll")
            If m.DisabledDllCount > 0 Then parts.Add("已改名 " & m.DisabledDllCount & " 个")
            Return "文件夹 · " & String.Join("、", parts.ToArray())
        End If
        Return "dll · " & ModBase.HumanSize(m.SizeBytes)
    End Function

    Private Sub Toggle(m As PluginInfo)
        Try
            Dim target As Boolean = Not m.Enabled
            ModPlugins.SetEnabled(m, target)
            BuildRows()
            MyHint.Show((If(target, "已启用：", "已禁用：")) & m.Name &
                        If(m.IsFolder AndAlso Not target, "（内部 dll 已一并改名）", ""), "ok")
        Catch ex As Exception
            ShowError("切换模组失败", ex)
        End Try
    End Sub

    Private Sub BtnImport_Click(sender As Object, e As RoutedEventArgs)
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then
            MyMsg.Info(FormMain.Current, "先选游戏目录", "回到「主页」选择包含 CasualtiesUnknown.exe 的文件夹。")
            Return
        End If
        Dim files As String() = MyMsg.PickFiles(FormMain.Current, "选择要导入的模组（可多选）",
                                                "模组文件 (*.dll)|*.dll|所有文件 (*.*)|*.*", True)
        If files Is Nothing OrElse files.Length = 0 Then Return
        Try
            Dim imported As List(Of String) = ModPlugins.Import(ModMain.Game, files)
            BuildRows()
            MyHint.Show("已导入 " & imported.Count & " 个模组", "ok")
        Catch ex As Exception
            ShowError("导入模组失败", ex)
        End Try
    End Sub

    Private Sub BtnOpenPlugins_Click(sender As Object, e As RoutedEventArgs)
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.HasDir Then
            MyHint.Show("还没有选择游戏目录")
            Return
        End If
        Dim dir As String = ModMain.Game.PluginsDir
        Try
            If Not IO.Directory.Exists(dir) Then IO.Directory.CreateDirectory(dir)
        Catch ex As Exception
        End Try
        ModBase.OpenInExplorer(dir)
    End Sub

    Private Sub SetAll(target As Boolean)
        If ModMain.Game Is Nothing OrElse Not ModMain.Game.IsValid Then
            MyMsg.Info(FormMain.Current, "先选游戏目录", "回到「主页」选择包含 CasualtiesUnknown.exe 的文件夹。")
            Return
        End If
        ReloadDisplayNames()
        Dim mods As List(Of PluginInfo) = ModPlugins.Scan(ModMain.Game)
        Dim changed As Integer = 0
        Dim failed As Integer = 0
        For Each m As PluginInfo In mods
            ' 资源目录不能改名，跳过
            If m.IsResourceFolder Then Continue For
            If m.RawEnabled = target Then Continue For
            Try
                ModPlugins.SetEnabled(m, target)
                changed += 1
            Catch ex As Exception
                failed += 1
                ModBase.LogWarn("批量切换失败：" & m.Name & " — " & ex.Message)
            End Try
        Next
        BuildRows()
        If failed = 0 Then
            MyHint.Show(If(target, "已全部启用", "已全部禁用") & "（" & changed & " 个）", "ok")
        Else
            MyHint.Show("完成，但有 " & failed & " 个没成功（可能有同名冲突）", "warn")
        End If
    End Sub

    Private Sub BtnEnableAll_Click(sender As Object, e As RoutedEventArgs)
        SetAll(True)
    End Sub

    Private Sub BtnDisableAll_Click(sender As Object, e As RoutedEventArgs)
        SetAll(False)
    End Sub


    ' ---------------- 检查更新 ----------------

    Private Sub Ui(action As Action)
        If Dispatcher.CheckAccess() Then
            action()
        Else
            Dispatcher.BeginInvoke(action)
        End If
    End Sub

    Private Sub BtnHideUpdates_Click(sender As Object, e As RoutedEventArgs)
        If CardUpdates IsNot Nothing Then CardUpdates.Visibility = Visibility.Collapsed
    End Sub

    Private Sub BtnCheckUpdates_Click(sender As Object, e As RoutedEventArgs)
        If BtnCheckUpdates Is Nothing OrElse Not BtnCheckUpdates.IsEnabled Then Return
        Dim refs As List(Of ModInstallRef) = ModInstalls.Load()
        If refs.Count = 0 Then
            MyMsg.Info(FormMain.Current, "还没有可检查的模组",
                       "目前只检查「从若白模组网安装」的模组。" & vbCrLf & vbCrLf &
                       "在「在线模组 → 若白模组网」里点「下载并安装」，之后这里就能查更新；" & vbCrLf &
                       "手动丢进 plugins 的模组没有来源信息，没法判断版本。")
            Return
        End If
        BtnCheckUpdates.IsEnabled = False
        BtnCheckUpdates.Content = "检查中…"
        Task.Run(Sub()
                     Dim items As List(Of UpdateItem) = Nothing
                     Dim err As String = ""
                     Try
                         Dim index As CommunityIndex = ModCommunity.FetchIndex(ModCommunity.ConfigUrl(), True)
                         items = ModUpdates.Check(index, refs)
                     Catch ex As Exception
                         err = ModBase.FriendlyException(ex)
                     End Try
                     Ui(Sub()
                            BtnCheckUpdates.IsEnabled = True
                            BtnCheckUpdates.Content = "检查更新"
                            If err.Length > 0 Then
                                MyMsg.Info(FormMain.Current, "检查更新失败", err)
                                Return
                            End If
                            RenderUpdates(items)
                        End Sub)
                 End Sub)
    End Sub

    Private Function VersionText(it As UpdateItem) As String
        Dim oldRaw As String = If(it.Ref Is Nothing, "", it.Ref.Version)
        Dim newRaw As String = If(it.Latest Is Nothing, "", it.Latest.Version)
        Dim oldV As String = If(ModVersions.IsUnknownVersion(oldRaw), "版本未知", oldRaw)
        Dim newV As String = If(ModVersions.IsUnknownVersion(newRaw), "版本未知", newRaw)
        If oldV = "版本未知" AndAlso newV = "版本未知" Then Return "有更新"
        Return oldV & " → " & newV
    End Function

    Private Sub RenderUpdates(items As List(Of UpdateItem))
        If CardUpdates Is Nothing OrElse UpdateList Is Nothing Then Return
        UpdateList.Children.Clear()
        If items Is Nothing Then Return

        Dim actionable As Integer = ModUpdates.CountActionable(items)
        Dim upToDate As Integer = 0
        For Each it As UpdateItem In items
            If it.Status = UpdateStatus.UpToDate OrElse it.Status = UpdateStatus.Skipped OrElse it.Status = UpdateStatus.Unknown Then
                upToDate += 1
            End If
        Next

        If BtnUpdateAll IsNot Nothing Then
            BtnUpdateAll.Visibility = If(actionable > 0, Visibility.Visible, Visibility.Collapsed)
        End If

        If actionable = 0 Then
            LabUpdatesTitle.Text = "已是最新（检查了 " & items.Count & " 个模组）"
        Else
            LabUpdatesTitle.Text = "发现 " & actionable & " 个更新"
        End If

        For Each it As UpdateItem In items
            If it.Status = UpdateStatus.UpToDate OrElse it.Status = UpdateStatus.Skipped OrElse it.Status = UpdateStatus.Unknown Then
                Continue For
            End If
            UpdateList.Children.Add(BuildUpdateRow(it))
        Next

        If upToDate > 0 Then
            Dim foot As New TextBlock()
            foot.Text = "其余 " & upToDate & " 个已是最新（或已跳过）"
            foot.FontSize = 11
            foot.Margin = New Thickness(0, 6, 0, 0)
            foot.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
            UpdateList.Children.Add(foot)
        End If

        CardUpdates.Visibility = Visibility.Visible
    End Sub

    Private Function BuildUpdateRow(it As UpdateItem) As FrameworkElement
        Dim card As New Border()
        card.BorderThickness = New Thickness(1)
        card.CornerRadius = New CornerRadius(6)
        card.Padding = New Thickness(10, 8, 10, 8)
        card.Margin = New Thickness(0, 0, 0, 6)
        card.SetResourceReference(Border.BorderBrushProperty, "BrushLine")

        Dim g As New Grid()
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        g.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        card.Child = g

        Dim left As New StackPanel()
        left.SetValue(Grid.ColumnProperty, 0)
        Dim titleRow As New StackPanel()
        titleRow.Orientation = Orientation.Horizontal

        Dim name As New TextBlock()
        name.Text = it.DisplayName
        name.FontSize = 13
        name.FontWeight = FontWeights.SemiBold
        name.VerticalAlignment = VerticalAlignment.Center
        titleRow.Children.Add(name)

        Dim chip As New Border()
        chip.CornerRadius = New CornerRadius(4)
        chip.Padding = New Thickness(6, 1, 6, 1)
        chip.Margin = New Thickness(8, 0, 0, 0)
        chip.Background = Res(If(it.Status = UpdateStatus.UpdateAvailable, "BrushAccentSoft",
                                If(it.Status = UpdateStatus.FileChanged, "BrushHover", "BrushHover")))
        Dim chipText As New TextBlock()
        chipText.FontSize = 10
        chipText.Text = If(it.Status = UpdateStatus.UpdateAvailable, VersionText(it),
                           If(it.Status = UpdateStatus.FileChanged, "文件已变化",
                              If(it.Status = UpdateStatus.Replaced, "已迁移",
                                 If(it.Status = UpdateStatus.Missing, "已下架", "无法判断"))))
        chipText.SetResourceReference(TextBlock.ForegroundProperty,
                                      If(it.Status = UpdateStatus.UpdateAvailable, "BrushAccent", "BrushSub"))
        chip.Child = chipText
        titleRow.Children.Add(chip)
        left.Children.Add(titleRow)

        Dim detail As String = it.Note
        If detail.Length = 0 AndAlso it.Latest IsNot Nothing Then detail = it.Latest.Changelog
        If detail.Length = 0 AndAlso it.Latest IsNot Nothing Then detail = it.Latest.Summary
        If detail.Length > 0 Then
            Dim sub_ As New TextBlock()
            sub_.Text = detail
            sub_.FontSize = 11
            sub_.TextWrapping = TextWrapping.Wrap
            sub_.Margin = New Thickness(0, 3, 0, 0)
            sub_.SetResourceReference(TextBlock.ForegroundProperty, "BrushSub")
            left.Children.Add(sub_)
        End If
        g.Children.Add(left)

        Dim right As New StackPanel()
        right.Orientation = Orientation.Horizontal
        right.VerticalAlignment = VerticalAlignment.Center
        right.SetValue(Grid.ColumnProperty, 1)

        If it.Status = UpdateStatus.UpdateAvailable OrElse it.Status = UpdateStatus.FileChanged Then
            Dim btn As New Button()
            btn.Content = "更新"
            btn.Style = CType(Application.Current.Resources("BtnSmall"), Style)
            AddHandler btn.Click, Sub(s As Object, e As RoutedEventArgs) UpdateOne(it)
            right.Children.Add(btn)

            Dim skip As New Button()
            skip.Content = "跳过"
            skip.Style = CType(Application.Current.Resources("BtnGhost"), Style)
            skip.Margin = New Thickness(6, 0, 0, 0)
            AddHandler skip.Click, Sub(s As Object, e As RoutedEventArgs)
                                       If it.Latest IsNot Nothing Then ModInstalls.SkipVersion(it.Ref.Id, it.Latest.Version)
                                       MyHint.Show("已跳过 v" & it.Latest.Version & "，下次有新版本还会提醒")
                                       BtnCheckUpdates_Click(Nothing, Nothing)
                                   End Sub
            right.Children.Add(skip)
        End If

        If it.Latest IsNot Nothing AndAlso it.Latest.PageUrl.Length > 0 Then
            Dim page As New Button()
            page.Content = "网页"
            page.Style = CType(Application.Current.Resources("BtnGhost"), Style)
            page.Margin = New Thickness(6, 0, 0, 0)
            AddHandler page.Click, Sub(s As Object, e As RoutedEventArgs)
                                       Try
                                           Process.Start(New ProcessStartInfo(it.Latest.PageUrl) With {.UseShellExecute = True})
                                       Catch ex As Exception
                                       End Try
                                   End Sub
            right.Children.Add(page)
        End If
        g.Children.Add(right)
        Return card
    End Function

    Private Function Res(key As String) As Brush
        Return CType(Application.Current.Resources(key), Brush)
    End Function

    ''' <summary>执行一次更新（在后台线程里跑），返回空串=成功，否则是错误说明。</summary>
    Private Function ApplyUpdateSync(it As UpdateItem) As String
        If it Is Nothing OrElse it.Latest Is Nothing OrElse it.Ref Is Nothing Then Return "记录不完整"
        Dim latest As CommunityMod = it.Latest
        Dim ref_ As ModInstallRef = it.Ref
        Try
            Dim dl As OnlineDownload = ModOnline.ResolveDownload(OnlineSource.Community, latest.Id)
            Dim ext As String = Path.GetExtension(dl.FileName)
            If String.IsNullOrEmpty(ext) Then ext = ".zip"
            Dim dir As String = Path.Combine(ModBase.DataDir(), "downloads")
            Directory.CreateDirectory(dir)
            Dim file As String = Path.Combine(dir, ModArchive.SanitizeFolderName(latest.Name) & "_" & latest.Id & ext)
            ModOnline.Download(dl.Url, file, Nothing)
            If Not ModCommunity.SizeMatches(file, dl.SizeBytes) Then
                Return "下载的文件大小和索引不一致"
            End If
            If latest.Sha256.Length = 64 AndAlso Not ModCommunity.VerifyFileSha256(file, latest.Sha256) Then
                Return "sha256 和索引不一致，已放弃本次更新"
            End If
            Dim applied As UpdateApplyResult = ModUpdater.ApplyDllUpdate(ref_, file, latest.Name, dl.FileName)
            ' 平铺安装：把这次更新写的 dll 补进台账，卸载时才认得出哪些文件属于它
            If applied IsNot Nothing AndAlso ModInstalls.TargetIsPluginsRoot(ref_.Target) Then
                ref_.Files = ModInstalls.AppendFiles(ref_.Files, applied.WrittenFiles)
            End If
            ref_.Version = latest.Version
            ref_.Sha256 = latest.Sha256
            ref_.Name = latest.Name
            ref_.InstalledAt = DateTime.Now.ToString("yyyy-MM-dd")
            ModInstalls.Record(ref_)
            Return ""
        Catch ex As Exception
            Return ModBase.FriendlyException(ex)
        End Try
    End Function

    Private Sub UpdateOne(it As UpdateItem)
        If it Is Nothing OrElse it.Latest Is Nothing Then Return
        Dim latest As CommunityMod = it.Latest
        BtnCheckUpdates.IsEnabled = False
        BtnCheckUpdates.Content = "更新中…"
        Task.Run(Sub()
                     Dim msg As String = ApplyUpdateSync(it)
                     Ui(Sub()
                            BtnCheckUpdates.IsEnabled = True
                            BtnCheckUpdates.Content = "检查更新"
                            If msg.Length = 0 Then
                                MyHint.Show("已更新 " & latest.Name & " → v" & latest.Version, "ok")
                                BuildRows()
                                BtnCheckUpdates_Click(Nothing, Nothing)
                            Else
                                MyMsg.Info(FormMain.Current, "更新失败：" & latest.Name, msg)
                            End If
                        End Sub)
                 End Sub)
    End Sub

    Private Sub BtnUpdateAll_Click(sender As Object, e As RoutedEventArgs)
        If BtnUpdateAll IsNot Nothing AndAlso Not BtnUpdateAll.IsEnabled Then Return
        Dim refs As List(Of ModInstallRef) = ModInstalls.Load()
        If refs.Count = 0 Then Return
        If BtnCheckUpdates IsNot Nothing Then BtnCheckUpdates.IsEnabled = False
        If BtnUpdateAll IsNot Nothing Then BtnUpdateAll.IsEnabled = False
        Task.Run(Sub()
                     Dim todo As New List(Of UpdateItem)()
                     Dim err As String = ""
                     Try
                         Dim index As CommunityIndex = ModCommunity.FetchIndex(ModCommunity.ConfigUrl(), True)
                         For Each it As UpdateItem In ModUpdates.Check(index, refs)
                             If it.Status = UpdateStatus.UpdateAvailable OrElse it.Status = UpdateStatus.FileChanged Then
                                 todo.Add(it)
                             End If
                         Next
                     Catch ex As Exception
                         err = ModBase.FriendlyException(ex)
                     End Try

                     Dim ok As Integer = 0
                     Dim failed As Integer = 0
                     Dim firstError As String = ""
                     For Each it As UpdateItem In todo
                         Dim msg As String = ApplyUpdateSync(it)
                         If msg.Length = 0 Then
                             ok += 1
                         Else
                             failed += 1
                             If firstError.Length = 0 Then firstError = it.DisplayName & "：" & msg
                         End If
                     Next

                     Ui(Sub()
                            If BtnCheckUpdates IsNot Nothing Then
                                BtnCheckUpdates.IsEnabled = True
                                BtnCheckUpdates.Content = "检查更新"
                            End If
                            If BtnUpdateAll IsNot Nothing Then BtnUpdateAll.IsEnabled = True
                            If err.Length > 0 Then
                                MyMsg.Info(FormMain.Current, "检查更新失败", err)
                                Return
                            End If
                            If todo.Count = 0 Then
                                MyHint.Show("没有需要更新的模组")
                                Return
                            End If
                            BuildRows()
                            If failed = 0 Then
                                MyHint.Show("已更新 " & ok & " 个模组", "ok")
                            Else
                                MyMsg.Info(FormMain.Current, "更新完成（部分失败）",
                                           "成功 " & ok & " 个，失败 " & failed & " 个。" & vbCrLf & vbCrLf &
                                           "第一个失败原因：" & firstError & vbCrLf & vbCrLf &
                                           "成功的已经更新，失败的保持原样（旧文件都在备份目录里）。")
                            End If
                            BtnCheckUpdates_Click(Nothing, Nothing)
                        End Sub)
                 End Sub)
    End Sub
End Class