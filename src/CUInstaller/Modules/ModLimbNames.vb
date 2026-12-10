Imports System.IO
Imports System.Text

''' <summary>肢体编号 → 部位名（来自游戏场景里 Limbs 节点下的 15 个子物体顺序）。</summary>
Public Module ModLimbNames

    Private ReadOnly _zh As New Dictionary(Of Integer, String)
    Private ReadOnly _raw As New Dictionary(Of Integer, String)
    Private _loaded As Boolean = False

    Private Sub Load()
        If _loaded Then Return
        _loaded = True
        Try
            Dim st = System.Windows.Application.GetResourceStream(New Uri("pack://application:,,,/Resources/limbnames.tsv", UriKind.Absolute))
            If st Is Nothing Then Return
            Using sr As New StreamReader(st.Stream, Encoding.UTF8)
                Dim line As String = sr.ReadLine()
                While line IsNot Nothing
                    Dim p As String() = line.Split(CChar(vbTab))
                    If p.Length >= 2 Then
                        Dim idx As Integer
                        If Integer.TryParse(p(0).Trim(), idx) Then
                            _zh(idx) = p(1).Trim()
                            If p.Length > 2 Then _raw(idx) = p(2).Trim()
                        End If
                    End If
                    line = sr.ReadLine()
                End While
            End Using
        Catch ex As Exception
            ModBase.LogWarn("读取肢体名表失败：" & ex.Message)
        End Try
    End Sub

    ''' <summary>中文部位名；没有就返回 "肢体 #N"。</summary>
    Public Function Name(index As Integer) As String
        Load()
        Dim s As String = ""
        If _zh.TryGetValue(index, s) AndAlso s.Length > 0 Then Return s
        Return "肢体 #" & (index + 1)
    End Function

    ''' <summary>游戏内部的物体名（ArmR / CrusL …），用来核对。</summary>
    Public Function Raw(index As Integer) As String
        Load()
        Dim s As String = ""
        If _raw.TryGetValue(index, s) Then Return s
        Return ""
    End Function

    ''' <summary>卡片上用的短标签，例如「#4 右前臂」。</summary>
    Public Function Tag(index As Integer) As String
        Dim nm As String = Name(index)
        If nm.StartsWith("肢体 #") Then Return "#" & (index + 1)
        Return "#" & (index + 1) & " " & nm
    End Function
End Module
