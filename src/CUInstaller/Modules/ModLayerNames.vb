Imports System.IO
Imports System.Text

''' <summary>层（群系）编号 → 名称，数据来自游戏语言表 layertitle0..12。</summary>
Public Module ModLayerNames

    Private ReadOnly _zh As New Dictionary(Of Integer, String)
    Private ReadOnly _en As New Dictionary(Of Integer, String)
    Private _loaded As Boolean = False

    Private Sub Load()
        If _loaded Then Return
        _loaded = True
        Try
            Dim st = System.Windows.Application.GetResourceStream(New Uri("pack://application:,,,/Resources/layernames.tsv", UriKind.Absolute))
            If st Is Nothing Then Return
            Using sr As New StreamReader(st.Stream, Encoding.UTF8)
                Dim line As String = sr.ReadLine()
                While line IsNot Nothing
                    Dim p As String() = line.Split(CChar(vbTab))
                    If p.Length >= 2 Then
                        Dim idx As Integer
                        If Integer.TryParse(p(0).Trim(), idx) Then
                            _zh(idx) = p(1).Trim()
                            If p.Length > 2 Then _en(idx) = p(2).Trim()
                        End If
                    End If
                    line = sr.ReadLine()
                End While
            End Using
        Catch ex As Exception
            ModBase.LogWarn("读取层名表失败：" & ex.Message)
        End Try
    End Sub

    ''' <summary>层名（中文）；查不到就返回空串。</summary>
    Public Function Name(index As Integer) As String
        Load()
        Dim s As String = ""
        If _zh.TryGetValue(index, s) Then Return s
        Return ""
    End Function

    ''' <summary>显示用：例如「8 晶蚀空穴」；查不到就只有「8」。</summary>
    Public Function Display(index As Integer) As String
        If index < 0 Then Return ""
        Dim nm As String = Name(index)
        If nm.Length = 0 Then Return index.ToString()
        Return index & "　" & nm
    End Function

    ''' <summary>存档列表里的紧凑写法：群系 8 晶蚀空穴。</summary>
    Public Function Compact(index As Integer) As String
        If index < 0 Then Return ""
        Dim nm As String = Name(index)
        If nm.Length = 0 Then Return "群系#" & index
        Return "群系 " & index & " " & nm
    End Function
End Module
