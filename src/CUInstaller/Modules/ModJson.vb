''' <summary>
''' 一个够用的 JSON 解析器：用于校验语言包、统计条目数。
''' 支持对象/数组/字符串/数字/true/false/null，出错时抛 FormatException。
''' </summary>
Public Module ModJson

    Public Function Parse(text As String) As Object
        Dim p As New JsonParser(text)
        Dim v As Object = p.ParseValue()
        p.SkipWs()
        If Not p.IsEnd Then Throw New FormatException("JSON 末尾存在多余内容")
        Return v
    End Function

    ''' <summary>校验并返回顶层条目数。</summary>
    Public Function Validate(text As String, ByRef entryCount As Integer, ByRef reason As String) As Boolean
        entryCount = 0
        reason = ""
        Try
            Dim v As Object = Parse(text)
            Dim d As Dictionary(Of String, Object) = TryCast(v, Dictionary(Of String, Object))
            If d IsNot Nothing Then
                entryCount = d.Count
                Return True
            End If
            Dim l As List(Of Object) = TryCast(v, List(Of Object))
            If l IsNot Nothing Then
                entryCount = l.Count
                Return True
            End If
            reason = "顶层不是对象或数组"
            Return False
        Catch ex As Exception
            reason = ex.Message
            Return False
        End Try
    End Function

    Private Class JsonParser

        Private ReadOnly s As String
        Private pos As Integer

        Public Sub New(text As String)
            If text Is Nothing Then text = ""
            s = text
            pos = 0
            ' 去掉 UTF-8 BOM
            If s.Length > 0 AndAlso AscW(s(0)) = &HFEFF Then pos = 1
        End Sub

        Public ReadOnly Property IsEnd As Boolean
            Get
                Return pos >= s.Length
            End Get
        End Property

        Public Sub SkipWs()
            While pos < s.Length
                Dim c As Char = s(pos)
                If c = " "c OrElse c = ControlChars.Tab OrElse c = ControlChars.Cr OrElse c = ControlChars.Lf Then
                    pos += 1
                Else
                    Exit While
                End If
            End While
        End Sub

        Public Function ParseValue() As Object
            SkipWs()
            If pos >= s.Length Then Throw New FormatException("数据不完整")
            Dim c As Char = s(pos)
            Select Case c
                Case "{"c
                    Return ParseObject()
                Case "["c
                    Return ParseArray()
                Case """"c
                    Return ParseString()
                Case "t"c
                    ExpectWord("true")
                    Return True
                Case "f"c
                    ExpectWord("false")
                    Return False
                Case "n"c
                    ExpectWord("null")
                    Return Nothing
                Case Else
                    Return ParseNumber()
            End Select
        End Function

        Private Function ParseObject() As Dictionary(Of String, Object)
            Dim d As New Dictionary(Of String, Object)(StringComparer.OrdinalIgnoreCase)
            pos += 1 ' {
            SkipWs()
            If pos < s.Length AndAlso s(pos) = "}"c Then
                pos += 1
                Return d
            End If
            Do
                SkipWs()
                If pos >= s.Length Then Throw New FormatException("对象没有结尾")
                If s(pos) <> """"c Then Throw New FormatException("对象键必须是字符串")
                Dim key As String = ParseString()
                SkipWs()
                If pos >= s.Length OrElse s(pos) <> ":"c Then Throw New FormatException("缺少冒号")
                pos += 1
                d(key) = ParseValue()
                SkipWs()
                If pos >= s.Length Then Throw New FormatException("对象没有结尾")
                If s(pos) = ","c Then
                    pos += 1
                    Continue Do
                End If
                If s(pos) = "}"c Then
                    pos += 1
                    Exit Do
                End If
                Throw New FormatException("对象成员之间缺少逗号")
            Loop
            Return d
        End Function

        Private Function ParseArray() As List(Of Object)
            Dim l As New List(Of Object)()
            pos += 1 ' [
            SkipWs()
            If pos < s.Length AndAlso s(pos) = "]"c Then
                pos += 1
                Return l
            End If
            Do
                l.Add(ParseValue())
                SkipWs()
                If pos >= s.Length Then Throw New FormatException("数组没有结尾")
                If s(pos) = ","c Then
                    pos += 1
                    Continue Do
                End If
                If s(pos) = "]"c Then
                    pos += 1
                    Exit Do
                End If
                Throw New FormatException("数组元素之间缺少逗号")
            Loop
            Return l
        End Function

        Private Function ParseString() As String
            pos += 1 ' "
            Dim sb As New StringBuilder()
            While pos < s.Length
                Dim c As Char = s(pos)
                If c = """"c Then
                    pos += 1
                    Return sb.ToString()
                End If
                If c = "\"c Then
                    pos += 1
                    If pos >= s.Length Then Exit While
                    Dim e As Char = s(pos)
                    Select Case e
                        Case """"c
                            sb.Append(""""c)
                        Case "\"c
                            sb.Append("\"c)
                        Case "/"c
                            sb.Append("/"c)
                        Case "b"c
                            sb.Append(ChrW(8))
                        Case "f"c
                            sb.Append(ChrW(12))
                        Case "n"c
                            sb.Append(vbLf)
                        Case "r"c
                            sb.Append(vbCr)
                        Case "t"c
                            sb.Append(vbTab)
                        Case "u"c
                            If pos + 4 >= s.Length Then Throw New FormatException("Unicode 转义不完整")
                            Dim hex As String = s.Substring(pos + 1, 4)
                            Dim code As Integer
                            If Not Integer.TryParse(hex, Globalization.NumberStyles.HexNumber, Globalization.CultureInfo.InvariantCulture, code) Then
                                Throw New FormatException("Unicode 转义不合法：" & hex)
                            End If
                            sb.Append(ChrW(code))
                            pos += 4
                        Case Else
                            Throw New FormatException("不支持的转义序列：" & e)
                    End Select
                    pos += 1
                ElseIf AscW(c) < 32 Then
                    Throw New FormatException("字符串中出现控制字符")
                Else
                    sb.Append(c)
                    pos += 1
                End If
            End While
            Throw New FormatException("字符串没有结尾")
        End Function

        Private Function ParseNumber() As Object
            Dim start As Integer = pos
            While pos < s.Length
                Dim c As Char = s(pos)
                If (c >= "0"c AndAlso c <= "9"c) OrElse c = "-"c OrElse c = "+"c OrElse c = "."c OrElse c = "e"c OrElse c = "E"c Then
                    pos += 1
                Else
                    Exit While
                End If
            End While
            Dim raw As String = s.Substring(start, pos - start)
            If raw.Length = 0 Then Throw New FormatException("无法识别的值")
            Dim dv As Double
            If Double.TryParse(raw, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, dv) Then
                Return dv
            End If
            Dim iv As Long
            If Long.TryParse(raw, Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture, iv) Then
                Return iv
            End If
            Throw New FormatException("数字不合法：" & raw)
        End Function

        Private Sub ExpectWord(word As String)
            If pos + word.Length > s.Length Then Throw New FormatException("无法识别的值")
            If String.CompareOrdinal(s, pos, word, 0, word.Length) <> 0 Then Throw New FormatException("无法识别的值")
            pos += word.Length
        End Sub

    End Class

End Module
