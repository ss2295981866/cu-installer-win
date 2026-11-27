Imports System.Windows
Imports System.Windows.Media

''' <summary>浅色 / 深色 / 跟随系统。</summary>
Public Module ModTheme

    Public Function IsSystemDark() As Boolean
        Try
            Using key As Microsoft.Win32.RegistryKey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    "Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")
                If key IsNot Nothing Then
                    Dim v As Object = key.GetValue("AppsUseLightTheme")
                    If v IsNot Nothing Then Return Convert.ToInt32(v) = 0
                End If
            End Using
        Catch ex As Exception
            ModBase.LogWarn("读取系统主题失败：" & ex.Message)
        End Try
        Return False
    End Function

    Public Function ResolveDark(themeName As String) As Boolean
        Select Case If(themeName, "auto").ToLowerInvariant()
            Case "dark"
                Return True
            Case "light"
                Return False
            Case Else
                Return IsSystemDark()
        End Select
    End Function

    Public Sub Apply(themeName As String)
        Dim dark As Boolean = ResolveDark(themeName)
        If dark Then
            SetBrush("BrushBg", "#14161A")
            SetBrush("BrushCard", "#1C1F25")
            SetBrush("BrushLine", "#2C3138")
            SetBrush("BrushText", "#E8EBF0")
            SetBrush("BrushSub", "#8D97A3")
            SetBrush("BrushAccent", "#4C8DFF")
            SetBrush("BrushAccentSoft", "#1E2A3C")
            SetBrush("BrushHover", "#242932")
            SetBrush("BrushInput", "#22262E")
            SetBrush("BrushDanger", "#E86A6A")
            SetBrush("BrushWarn", "#E5B04C")
            SetBrush("BrushOk", "#45B87A")
        Else
            SetBrush("BrushBg", "#EEF2F8")
            SetBrush("BrushCard", "#FFFFFF")
            SetBrush("BrushLine", "#E1E7EF")
            SetBrush("BrushText", "#21262D")
            SetBrush("BrushSub", "#78838F")
            SetBrush("BrushAccent", "#3C7BF6")
            SetBrush("BrushAccentSoft", "#E8F0FE")
            SetBrush("BrushHover", "#EAEFF7")
            SetBrush("BrushInput", "#F7F9FC")
            SetBrush("BrushDanger", "#E05252")
            SetBrush("BrushWarn", "#E0A030")
            SetBrush("BrushOk", "#36A96A")
        End If
    End Sub

    Private Sub SetBrush(key As String, hex As String)
        Try
            If Application.Current Is Nothing Then Return
            Dim c As Color = CType(ColorConverter.ConvertFromString(hex), Color)
            Dim b As New SolidColorBrush(c)
            b.Freeze()
            Application.Current.Resources(key) = b
        Catch ex As Exception
            ModBase.LogWarn("设置配色失败 " & key & "：" & ex.Message)
        End Try
    End Sub

End Module
