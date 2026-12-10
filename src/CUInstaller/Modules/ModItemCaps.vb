Imports System.IO
Imports System.Text

''' <summary>
''' 物品能力表：从游戏 resources.assets 的预fab里读出来的组件类型。
''' 有 BatteryItem = 能装电池；有 WaterContainerItem = 能装液体；有 Container = 是容器。
''' 表由 tools/assets/build_item_caps.py 生成。
''' </summary>
Public Module ModItemCaps

    Public Class Caps
        Public Id As String = ""
        Public Battery As Boolean = False
        Public Liquid As Boolean = False
        Public Container As Boolean = False
    End Class

    Private ReadOnly _map As New Dictionary(Of String, Caps)(StringComparer.OrdinalIgnoreCase)
    Private _loaded As Boolean = False

    Private Sub Load()
        If _loaded Then Return
        _loaded = True
        Try
            Dim st = System.Windows.Application.GetResourceStream(New Uri("pack://application:,,,/Resources/itemcaps.tsv", UriKind.Absolute))
            If st Is Nothing Then Return
            Using sr As New StreamReader(st.Stream, Encoding.UTF8)
                Dim line As String = sr.ReadLine()
                While line IsNot Nothing
                    Dim p As String() = line.Split(CChar(vbTab))
                    If p.Length >= 4 AndAlso p(0).Trim().Length > 0 Then
                        Dim c As New Caps()
                        c.Id = p(0).Trim()
                        c.Battery = (p(1).Trim() = "1")
                        c.Liquid = (p(2).Trim() = "1")
                        c.Container = (p(3).Trim() = "1")
                        _map(c.Id) = c
                    End If
                    line = sr.ReadLine()
                End While
            End Using
        Catch ex As Exception
            ModBase.LogWarn("读取物品能力表失败：" & ex.Message)
        End Try
    End Sub

    Public Function TryGetCaps(id As String) As Caps
        Load()
        If String.IsNullOrEmpty(id) Then Return Nothing
        Dim c As Caps = Nothing
        If _map.TryGetValue(id.Trim(), c) Then Return c
        Return Nothing
    End Function

    Public Function Known(id As String) As Boolean
        Return TryGetCaps(id) IsNot Nothing
    End Function

    ''' <summary>全部真实物品 id（来自游戏 prefab 的 Item 组件）。</summary>
    Public Function AllIds() As List(Of String)
        Load()
        Dim res As New List(Of String)()
        For Each kv As KeyValuePair(Of String, Caps) In _map
            res.Add(kv.Key)
        Next
        res.Sort(StringComparer.OrdinalIgnoreCase)
        Return res
    End Function

    Public Function Count() As Integer
        Load()
        Return _map.Count
    End Function

    ''' <summary>能装电池（游戏里 prefab 带 BatteryItem）。</summary>
    Public Function HasBattery(id As String) As Boolean
        Dim c As Caps = TryGetCaps(id)
        Return c IsNot Nothing AndAlso c.Battery
    End Function

    ''' <summary>能装液体（prefab 带 WaterContainerItem）。</summary>
    Public Function HasLiquid(id As String) As Boolean
        Dim c As Caps = TryGetCaps(id)
        Return c IsNot Nothing AndAlso c.Liquid
    End Function

    ''' <summary>是容器（prefab 带 Container）；表里没有时退回关键字猜测。</summary>
    Public Function IsContainer(id As String) As Boolean
        Dim c As Caps = TryGetCaps(id)
        If c IsNot Nothing Then Return c.Container
        ' 能力表没加载成功（例如控制台/自检环境）时退回关键字，否则一律不猜，
        ' 免得把模组里的 boxcutter/backpackpart 之类当成容器，误吞同格位物品
        If _map.Count = 0 Then Return GuessContainer(id)
        Return False
    End Function

    Public Function GuessContainer(id As String) As Boolean
        If String.IsNullOrEmpty(id) Then Return False
        Dim s As String = id.ToLowerInvariant()
        For Each k As String In New String() {"bag", "pouch", "case", "box", "pack", "container", "duffel", "satchel", "basket", "crate", "tote"}
            If s.Contains(k) Then Return True
        Next
        Return False
    End Function
End Module
