Imports System.IO
Imports System.Text

''' <summary>
''' 物品的默认液体（例如血袋默认装 redblood、盐水袋默认装 saline）。
''' 数据来自 Item.SetupItems 里 LiquidItemInfo.defaultContents，由 tools/assets 的提取脚本生成。
''' </summary>
Public Module ModItemDefaults

    Private ReadOnly _map As New Dictionary(Of String, List(Of String))(StringComparer.OrdinalIgnoreCase)
    Private _loaded As Boolean = False

    Private Sub Load()
        If _loaded Then Return
        _loaded = True
        Try
            Dim st = System.Windows.Application.GetResourceStream(New Uri("pack://application:,,,/Resources/itemdefaultliquids.tsv", UriKind.Absolute))
            If st Is Nothing Then Return
            Using sr As New StreamReader(st.Stream, Encoding.UTF8)
                Dim line As String = sr.ReadLine()
                While line IsNot Nothing
                    Dim p As String() = line.Split(CChar(vbTab))
                    If p.Length >= 2 Then
                        Dim item As String = p(0).Trim()
                        Dim liq As String = p(1).Trim()
                        If item.Length > 0 AndAlso liq.Length > 0 Then
                            Dim lst As List(Of String) = Nothing
                            If Not _map.TryGetValue(item, lst) Then
                                lst = New List(Of String)()
                                _map(item) = lst
                            End If
                            lst.Add(liq)
                        End If
                    End If
                    line = sr.ReadLine()
                End While
            End Using
        Catch ex As Exception
            ModBase.LogWarn("读取默认液体表失败：" & ex.Message)
        End Try
    End Sub

    ''' <summary>
    ''' 这件物品默认装什么液体：优先同 id，其次第一个非 water，最后回退 water。
    ''' </summary>
    Public Function DefaultLiquid(itemId As String) As String
        Load()
        If String.IsNullOrEmpty(itemId) Then Return "water"
        Dim lst As List(Of String) = Nothing
        If Not _map.TryGetValue(itemId, lst) OrElse lst.Count = 0 Then Return "water"
        For Each l As String In lst
            If String.Equals(l, itemId, StringComparison.OrdinalIgnoreCase) Then Return l
        Next
        For Each l As String In lst
            If Not String.Equals(l, "water", StringComparison.OrdinalIgnoreCase) Then Return l
        Next
        Return lst(0)
    End Function

    ''' <summary>物品默认装的全部液体（多液体的药品可能有好几条）。</summary>
    Public Function Defaults(itemId As String) As List(Of String)
        Load()
        Dim lst As List(Of String) = Nothing
        If itemId IsNot Nothing AndAlso _map.TryGetValue(itemId, lst) Then Return lst
        Return New List(Of String)()
    End Function
End Module
