Imports System.IO

''' <summary>BepInEx/plugins 下的一个模组条目。</summary>
Public Class PluginInfo
    Public Property Name As String = ""
    Public Property FullPath As String = ""
    ''' <summary>生效状态：文件看后缀，文件夹还要求里面有 dll。</summary>
    Public Property Enabled As Boolean = True
    ''' <summary>名字本身是否没带 .disabled 后缀。</summary>
    Public Property RawEnabled As Boolean = True
    Public Property IsFolder As Boolean = False
    ''' <summary>文件夹里**生效中**的 dll 数量（.disabled 的不算）。</summary>
    Public Property DllCount As Integer = 0
    ''' <summary>文件夹里已改名为 .dll.disabled 的 dll 数量。</summary>
    Public Property DisabledDllCount As Integer = 0
    Public Property SizeBytes As Long = 0
    ''' <summary>文件夹里的文件总数（递归，不含目录）。</summary>
    Public Property FileCount As Integer = 0
    ''' <summary>plugins 根是否存在同名 dll（如 prosthetics.dll 配 prosthetics\ 目录）。</summary>
    Public Property CompanionDll As String = ""

    ''' <summary>文件夹里一个文件都没有（真的是空目录）。</summary>
    Public ReadOnly Property IsEmptyFolder As Boolean
        Get
            Return IsFolder AndAlso DllCount = 0 AndAlso DisabledDllCount = 0 AndAlso FileCount = 0
        End Get
    End Property

    ''' <summary>有文件但没有 dll：资源目录（贴图/配置/文档），不是插件。</summary>
    Public ReadOnly Property IsResourceFolder As Boolean
        Get
            Return IsFolder AndAlso DllCount = 0 AndAlso DisabledDllCount = 0 AndAlso FileCount > 0
        End Get
    End Property

    ''' <summary>资源目录，且 plugins 根有同名 dll（平铺布局模组的配套资源）。</summary>
    Public ReadOnly Property HasCompanionDll As Boolean
        Get
            Return IsResourceFolder AndAlso CompanionDll.Length > 0
        End Get
    End Property

    ''' <summary>文件夹里只剩已禁用的 dll。</summary>
    Public ReadOnly Property HasOnlyDisabledDlls As Boolean
        Get
            Return IsFolder AndAlso DllCount = 0 AndAlso DisabledDllCount > 0
        End Get
    End Property
End Class

''' <summary>
''' 模组扫描与启用/禁用。
''' 规则（照交接文档 4.3 / 6.2）：
'''   - 只认 *.dll、*.dll.disabled 和目录
'''   - 启用/禁用 = 改名，绝不删除
'''   - readme.txt / CHANGELOG.txt.dll 这类不算模组
''' </summary>
Public Module ModPlugins

    Private Const DisabledSuffix As String = ".disabled"

    Public Function Scan(game As GameInfo) As List(Of PluginInfo)
        Dim list As New List(Of PluginInfo)()
        If game Is Nothing OrElse Not game.HasDir Then Return list
        Dim dir As String = game.PluginsDir
        If Not Directory.Exists(dir) Then Return list

        Try
            For Each f As String In Directory.GetFiles(dir)
                Dim name As String = Path.GetFileName(f)
                If name Is Nothing OrElse name.Length = 0 Then Continue For
                If Not IsPluginFile(name) Then Continue For
                Dim p As New PluginInfo()
                p.FullPath = f
                p.Name = StripDisabled(name)
                p.RawEnabled = Not IsDisabledName(name)
                p.Enabled = p.RawEnabled
                p.IsFolder = False
                p.DllCount = 1
                Try
                    p.SizeBytes = New FileInfo(f).Length
                Catch ex As Exception
                End Try
                list.Add(p)
            Next
        Catch ex As Exception
            ModBase.LogWarn("扫描模组文件失败：" & ex.Message)
        End Try

        Try
            For Each d As String In Directory.GetDirectories(dir)
                Dim name As String = Path.GetFileName(d)
                If name Is Nothing OrElse name.Length = 0 Then Continue For
                ' 存档目录不是模组
                If name.Equals("slots", StringComparison.OrdinalIgnoreCase) Then Continue For
                If name.Equals("slots" & DisabledSuffix, StringComparison.OrdinalIgnoreCase) Then Continue For
                Dim p As New PluginInfo()
                p.FullPath = d
                p.Name = StripDisabled(name)
                p.RawEnabled = Not IsDisabledName(name)
                p.IsFolder = True
                p.DllCount = CountDll(d)
                p.DisabledDllCount = CountDisabledDll(d)
                p.FileCount = CountFiles(d)
                ' 目录可能被改成 X.disabled，配套 dll 仍叫 X.dll
                Dim baseName As String = StripDisabled(name)
                Dim compA As String = Path.Combine(dir, baseName & ".dll")
                Dim compB As String = Path.Combine(dir, baseName & ".dll" & DisabledSuffix)
                If File.Exists(compA) Then
                    p.CompanionDll = Path.GetFileName(compA)
                ElseIf File.Exists(compB) Then
                    p.CompanionDll = Path.GetFileName(compB)
                End If
                ' 生效条件：名字没带 .disabled 后缀，且里面有生效中的 dll
                p.Enabled = p.RawEnabled AndAlso p.DllCount > 0
                ' 空文件夹（误导入）仍然列出，但显示为没有 dll
                list.Add(p)
            Next
        Catch ex As Exception
            ModBase.LogWarn("扫描模组目录失败：" & ex.Message)
        End Try

        list.Sort(Function(x As PluginInfo, y As PluginInfo) As Integer
                      If x.IsResourceFolder <> y.IsResourceFolder Then Return If(x.IsResourceFolder, 1, -1)
                      If x.Enabled <> y.Enabled Then Return If(x.Enabled, -1, 1)
                      Return String.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase)
                  End Function)
        Return list
    End Function

    ''' <summary>名字是否像「.dll」或「.dll.disabled」，且不是 xxx.txt.dll 这种假 dll。</summary>
    Public Function IsPluginFile(name As String) As Boolean
        If String.IsNullOrEmpty(name) Then Return False
        Dim n As String = name
        If IsDisabledName(n) Then n = n.Substring(0, n.Length - DisabledSuffix.Length)
        If Not n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) Then Return False
        Dim stem As String = n.Substring(0, n.Length - 4)
        If stem.Length = 0 Then Return False
        ' 过滤 CHANGELOG.txt.dll / readme.md.dll 之类的假 dll
        If stem.IndexOf(".dll", StringComparison.OrdinalIgnoreCase) >= 0 Then Return False
        Dim ext As String = Path.GetExtension(stem)
        If ext.Length > 0 Then
            Dim e As String = ext.ToLowerInvariant()
            If e = ".txt" OrElse e = ".md" OrElse e = ".json" OrElse e = ".log" OrElse
               e = ".ini" OrElse e = ".cfg" OrElse e = ".dat" OrElse e = ".bak" OrElse
               e = ".disabled" OrElse e = ".png" OrElse e = ".jpg" OrElse e = ".zip" Then
                Return False
            End If
        End If
        Return True
    End Function

    Private Function IsPluginFileName(name As String) As Boolean
        Return IsPluginFile(name)
    End Function

    Public Function StripDisabled(name As String) As String
        If String.IsNullOrEmpty(name) Then Return ""
        If IsDisabledName(name) Then Return name.Substring(0, name.Length - DisabledSuffix.Length)
        Return name
    End Function

    Private Function IsDisabledName(name As String) As Boolean
        If String.IsNullOrEmpty(name) Then Return False
        Return name.EndsWith(DisabledSuffix, StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>文件夹里**生效中**的 dll 数量（递归，BepInEx 会加载任意深度的 dll）。</summary>
    ''' <summary>文件夹里的文件总数（递归）。</summary>
    Public Function CountFiles(dir As String) As Integer
        Try
            If Not Directory.Exists(dir) Then Return 0
            Return Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length
        Catch ex As Exception
            Return 0
        End Try
    End Function
    Public Function CountDll(dir As String) As Integer
        Return CountDllCore(dir, False)
    End Function

    ''' <summary>文件夹里已改名为 .disabled 的 dll 数量。</summary>
    Public Function CountDisabledDll(dir As String) As Integer
        Return CountDllCore(dir, True)
    End Function

    Private Function CountDllCore(dir As String, countDisabled As Boolean) As Integer
        Dim n As Integer = 0
        Try
            For Each f As String In Directory.GetFiles(dir)
                Dim fileName As String = Path.GetFileName(f)
                If Not IsPluginFileName(fileName) Then Continue For
                Dim isDisabled As Boolean = IsDisabledName(fileName)
                If countDisabled = isDisabled Then n += 1
            Next
            For Each subDir As String In Directory.GetDirectories(dir)
                n += CountDllCore(subDir, countDisabled)
            Next
        Catch ex As Exception
        End Try
        Return n
    End Function

    ''' <summary>
    ''' 找出 plugins 下重复出现的 dll（同一文件名出现在多个位置）。
    ''' 这类重复库（比如两份 CUCoreLib.dll、不同版本）会互相顶掉，模组可能直接不加载。
    ''' </summary>
    Public Function FindDuplicateDlls(game As GameInfo) As List(Of String)
        Dim result As New List(Of String)()
        If game Is Nothing OrElse Not game.IsValid Then Return result
        Dim dirs As New List(Of String)()
        dirs.Add(game.PluginsDir)
        Try
            For Each d As String In Directory.GetDirectories(game.PluginsDir)
                dirs.Add(d)
            Next
        Catch ex As Exception
        End Try
        Dim seen As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        For Each d As String In dirs
            Try
                For Each f As String In Directory.GetFiles(d, "*.dll", SearchOption.TopDirectoryOnly)
                    Dim key As String = Path.GetFileName(f)
                    If seen.ContainsKey(key) Then seen(key) = seen(key) + 1 Else seen(key) = 1
                Next
            Catch ex As Exception
            End Try
        Next
        For Each kv As KeyValuePair(Of String, Integer) In seen
            If kv.Value > 1 Then result.Add(kv.Key & "（" & kv.Value & " 份）")
        Next
        result.Sort()
        Return result
    End Function

    ''' <summary>
    ''' 真正删除一个模组条目（文件或文件夹）。
    ''' 只允许删 pluginsDir 下的一级子项，防止误删别处；返回删掉的文件数。
    ''' </summary>
    Public Function DeleteEntry(pluginsDir As String, fullPath As String) As Integer
        If String.IsNullOrWhiteSpace(pluginsDir) Then Throw New ArgumentException("没有 plugins 目录")
        If String.IsNullOrWhiteSpace(fullPath) Then Throw New ArgumentException("没有要删除的路径")
        Dim root As String = IO.Path.GetFullPath(pluginsDir).TrimEnd(IO.Path.DirectorySeparatorChar)
        Dim target As String = IO.Path.GetFullPath(fullPath).TrimEnd(IO.Path.DirectorySeparatorChar)
        Dim parent As String = IO.Path.GetDirectoryName(target)
        If parent Is Nothing OrElse Not String.Equals(parent.TrimEnd(IO.Path.DirectorySeparatorChar), root, StringComparison.OrdinalIgnoreCase) Then
            Throw New InvalidOperationException("只允许删除 BepInExplugins 下面直接放着的东西：" & target)
        End If

        Dim removed As Integer = 0
        If Directory.Exists(target) Then
            For Each f As String In Directory.GetFiles(target, "*", IO.SearchOption.AllDirectories)
                removed += 1
            Next
            Directory.Delete(target, True)
        ElseIf File.Exists(target) Then
            File.Delete(target)
            removed = 1
        End If
        ModBase.LogInfo("已删除：" & target & "（" & removed & " 个文件）")
        Return removed
    End Function

    ''' <summary>
    ''' 把一个模组切换为启用/禁用（只改名，绝不删文件）。
    ''' 文件夹模组必须**同时**改内部 dll 的名字：BepInEx 只认 .dll，
    ''' 光把文件夹改成 xxx.disabled 里面的 dll 照样会被加载。
    ''' 操作是幂等的，重复调用不会报错。
    ''' </summary>
    Public Sub SetEnabled(p As PluginInfo, enabled As Boolean)
        If p Is Nothing Then Return
        Dim current As String = p.FullPath
        If String.IsNullOrEmpty(current) Then Return

        Dim folder As Boolean = p.IsFolder OrElse Directory.Exists(current)
        Dim currentName As String = Path.GetFileName(current)
        Dim innerChanged As Integer = 0

        If enabled Then
            ' 先把文件夹名恢复，再恢复内部 dll（顺序反过来也行，先目录后文件更稳）
            Dim target As String = current
            If folder AndAlso IsDisabledName(currentName) Then
                target = current.Substring(0, current.Length - DisabledSuffix.Length)
                If ExistsAny(target) Then Throw New IOException("已经存在同名条目，无法恢复为启用：" & Path.GetFileName(target))
                Directory.Move(current, target)
            ElseIf Not folder AndAlso IsDisabledName(currentName) Then
                target = current.Substring(0, current.Length - DisabledSuffix.Length)
                If ExistsAny(target) Then Throw New IOException("已经存在同名条目，无法恢复为启用：" & Path.GetFileName(target))
                File.Move(current, target)
            End If

            If folder Then innerChanged = SetInnerDllsEnabled(target, True)

            p.FullPath = target
            p.RawEnabled = True
            p.Name = StripDisabled(Path.GetFileName(target))
            If folder Then
                p.DllCount = CountDll(target)
                p.DisabledDllCount = CountDisabledDll(target)
                p.Enabled = p.DllCount > 0
            Else
                p.Enabled = True
            End If
            ModBase.LogInfo("模组「" & p.Name & "」已启用" &
                            If(folder, "（内部 " & innerChanged & " 个 dll 一并恢复）", ""))
        Else
            ' 先禁内部 dll，再改文件夹名（这样中途失败也不会留下"文件夹名像禁用、dll 还在加载"的状态）
            If folder Then innerChanged = SetInnerDllsEnabled(current, False)

            Dim target As String = current
            If Not IsDisabledName(currentName) Then
                target = current & DisabledSuffix
                If ExistsAny(target) Then Throw New IOException("已经存在同名条目，无法禁用：" & Path.GetFileName(target))
                If folder Then
                    Directory.Move(current, target)
                Else
                    File.Move(current, target)
                End If
            End If

            p.FullPath = target
            p.RawEnabled = False
            p.Enabled = False
            p.Name = StripDisabled(Path.GetFileName(target))
            If folder Then
                p.DllCount = 0
                p.DisabledDllCount = CountDisabledDll(target)
            End If
            ModBase.LogInfo("模组「" & p.Name & "」已禁用" &
                            If(folder, "（内部 " & innerChanged & " 个 dll 一并改名）", ""))
        End If
    End Sub

    ''' <summary>
    ''' 递归把文件夹里生效中的 dll 改成 .dll.disabled（enabled=False），或反过来恢复。
    ''' 返回实际改名的文件数；遇到同名冲突就跳过该文件并记日志，不中断整批。
    ''' </summary>
    Public Function SetInnerDllsEnabled(folderPath As String, enabled As Boolean) As Integer
        Dim changed As Integer = 0
        If String.IsNullOrEmpty(folderPath) OrElse Not Directory.Exists(folderPath) Then Return 0
        Try
            For Each f As String In Directory.GetFiles(folderPath)
                Dim fileName As String = Path.GetFileName(f)
                If Not IsPluginFileName(fileName) Then Continue For
                Dim isDisabled As Boolean = IsDisabledName(fileName)
                If enabled = Not isDisabled Then Continue For

                If enabled Then
                    Dim target As String = f.Substring(0, f.Length - DisabledSuffix.Length)
                    If File.Exists(target) Then
                        ModBase.LogWarn("恢复 dll 时发现同名文件，跳过：" & target)
                        Continue For
                    End If
                    File.Move(f, target)
                Else
                    Dim target As String = f & DisabledSuffix
                    If File.Exists(target) Then
                        ModBase.LogWarn("禁用 dll 时发现同名文件，跳过：" & target)
                        Continue For
                    End If
                    File.Move(f, target)
                End If
                changed += 1
            Next
            For Each subDir As String In Directory.GetDirectories(folderPath)
                changed += SetInnerDllsEnabled(subDir, enabled)
            Next
        Catch ex As Exception
            ModBase.LogWarn("批量改名 dll 失败：" & folderPath & " — " & ex.Message)
            Throw
        End Try
        Return changed
    End Function

    ''' <summary>把条目切换到目标状态后应有的路径（纯计算，不碰文件）。</summary>
    Public Function PlannedRename(p As PluginInfo, enabled As Boolean) As String
        If p Is Nothing Then Return ""
        Dim current As String = p.FullPath
        If String.IsNullOrEmpty(current) Then Return ""
        If enabled Then
            If IsDisabledName(Path.GetFileName(current)) Then
                Return current.Substring(0, current.Length - DisabledSuffix.Length)
            End If
            Return current
        End If
        If IsDisabledName(Path.GetFileName(current)) Then Return current
        Return current & DisabledSuffix
    End Function

    Private Function ExistsAny(path As String) As Boolean
        Return File.Exists(path) OrElse Directory.Exists(path)
    End Function

    ''' <summary>把外部文件/文件夹导入 plugins。</summary>
    Public Function Import(game As GameInfo, sources As IEnumerable(Of String)) As List(Of String)
        Dim imported As New List(Of String)()
        If game Is Nothing OrElse Not game.HasDir Then Throw New InvalidOperationException("请先选择游戏目录。")
        Directory.CreateDirectory(game.PluginsDir)
        For Each s As String In sources
            If String.IsNullOrEmpty(s) Then Continue For
            Try
                If Directory.Exists(s) Then
                    Dim target As String = UniquePath(game.PluginsDir, Path.GetFileName(s))
                    CopyDirectory(s, target)
                    imported.Add(Path.GetFileName(target))
                ElseIf File.Exists(s) Then
                    Dim target As String = UniquePath(game.PluginsDir, Path.GetFileName(s))
                    File.Copy(s, target, False)
                    imported.Add(Path.GetFileName(target))
                End If
            Catch ex As Exception
                ModBase.LogWarn("导入模组失败：" & s & " — " & ex.Message)
                Throw New IOException("导入失败：" & Path.GetFileName(s) & "（" & ModBase.FriendlyException(ex) & "）")
            End Try
        Next
        If imported.Count > 0 Then ModBase.LogInfo("已导入 " & imported.Count & " 个模组")
        Return imported
    End Function

    Private Function UniquePath(dir As String, name As String) As String
        Dim target As String = Path.Combine(dir, name)
        If Not ExistsAny(target) Then Return target
        Dim baseName As String = Path.GetFileNameWithoutExtension(name)
        Dim ext As String = Path.GetExtension(name)
        If name.EndsWith(DisabledSuffix, StringComparison.OrdinalIgnoreCase) Then
            baseName = name.Substring(0, name.Length - DisabledSuffix.Length)
            ext = DisabledSuffix
        End If
        For i As Integer = 2 To 999
            Dim candidate As String = baseName & " (" & i & ")" & ext
            Dim t As String = Path.Combine(dir, candidate)
            If Not ExistsAny(t) Then Return t
        Next
        Throw New IOException("同名条目太多了，无法自动改名。")
    End Function

    Private Sub CopyDirectory(source As String, target As String)
        Directory.CreateDirectory(target)
        For Each f As String In Directory.GetFiles(source)
            File.Copy(f, Path.Combine(target, Path.GetFileName(f)), False)
        Next
        For Each d As String In Directory.GetDirectories(source)
            CopyDirectory(d, Path.Combine(target, Path.GetFileName(d)))
        Next
    End Sub

End Module
