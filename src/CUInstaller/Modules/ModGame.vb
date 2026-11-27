Imports System.IO

''' <summary>一个游戏目录（实例）的所有约定路径。</summary>
Public Class GameInfo

    Public ReadOnly Property Dir As String

    Public Sub New(dir As String)
        Dim d As String = If(dir, "").Trim()
        If d.Length > 1 Then d = d.TrimEnd(Path.DirectorySeparatorChar)
        Me.Dir = d
    End Sub

    Public ReadOnly Property HasDir As Boolean
        Get
            Return Not String.IsNullOrEmpty(Dir)
        End Get
    End Property

    Public ReadOnly Property ExePath As String
        Get
            Return If(HasDir, Path.Combine(Dir, "CasualtiesUnknown.exe"), "")
        End Get
    End Property

    Public ReadOnly Property DataDir As String
        Get
            Return If(HasDir, Path.Combine(Dir, "CasualtiesUnknown_Data"), "")
        End Get
    End Property

    Public ReadOnly Property LangDir As String
        Get
            Return If(HasDir, Path.Combine(DataDir, "Lang"), "")
        End Get
    End Property

    Public ReadOnly Property BepInExDir As String
        Get
            Return If(HasDir, Path.Combine(Dir, "BepInEx"), "")
        End Get
    End Property

    Public ReadOnly Property CoreDir As String
        Get
            Return If(HasDir, Path.Combine(BepInExDir, "core"), "")
        End Get
    End Property

    Public ReadOnly Property PluginsDir As String
        Get
            Return If(HasDir, Path.Combine(BepInExDir, "plugins"), "")
        End Get
    End Property

    Public ReadOnly Property SlotsDir As String
        Get
            Return If(HasDir, Path.Combine(PluginsDir, "slots"), "")
        End Get
    End Property

    Public ReadOnly Property LogPath As String
        Get
            Return If(HasDir, Path.Combine(BepInExDir, "LogOutput.log"), "")
        End Get
    End Property

    ''' <summary>游戏本体存档（LocalLow）。</summary>
    Public ReadOnly Property SaveSvPath As String
        Get
            Return ModGame.LocalLowSavePath()
        End Get
    End Property

    ''' <summary>目录里确实有 CasualtiesUnknown.exe。</summary>
    Public ReadOnly Property IsValid As Boolean
        Get
            Return HasDir AndAlso File.Exists(ExePath)
        End Get
    End Property

    Public Overrides Function ToString() As String
        Return Dir
    End Function

End Class

''' <summary>游戏目录识别与常见路径。</summary>
Public Module ModGame

    Public Const ExeName As String = "CasualtiesUnknown.exe"

    ''' <summary>校验并返回「人话」原因；可用时返回空字符串。</summary>
    Public Function Recognize(dir As String) As String
        If String.IsNullOrWhiteSpace(dir) Then Return "还没有选择游戏目录"
        Try
            If Not Directory.Exists(dir) Then Return "这个文件夹不存在，可能已被移动或删除"
            If Not File.Exists(Path.Combine(dir, ExeName)) Then
                Return "这里没有 " & ExeName & "，请选择游戏根目录（直接包含 exe 的那一层）"
            End If
            Return ""
        Catch ex As Exception
            Return ModBase.FriendlyException(ex)
        End Try
    End Function

    ''' <summary>%USERPROFILE%\AppData\LocalLow\Orsoniks\CasualtiesUnknown\save.sv</summary>
    Public Function LocalLowSavePath() As String
        Dim up As String = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        Return Path.Combine(up, "AppData", "LocalLow", "Orsoniks", "CasualtiesUnknown", "save.sv")
    End Function

    ''' <summary>把用户粘贴的路径清理干净（去掉引号、\\?\ 前缀等）。</summary>
    Public Function CleanPath(input As String) As String
        If input Is Nothing Then Return ""
        Dim s As String = input.Trim()
        If s.StartsWith("""") AndAlso s.EndsWith("""") AndAlso s.Length >= 2 Then s = s.Substring(1, s.Length - 2)
        If s.StartsWith("'") AndAlso s.EndsWith("'") AndAlso s.Length >= 2 Then s = s.Substring(1, s.Length - 2)
        s = s.Trim()
        If s.StartsWith("\\?\") Then s = s.Substring(4)
        If s.Length > 1 Then s = s.TrimEnd(Path.DirectorySeparatorChar)
        Return s
    End Function

    ''' <summary>在给定目录的一层子目录里找游戏（用于「自动搜索」）。</summary>
    Public Function FindGameUnder(root As String, ByRef cancelled As Boolean) As String
        cancelled = False
        If String.IsNullOrWhiteSpace(root) OrElse Not Directory.Exists(root) Then Return ""
        Try
            If File.Exists(Path.Combine(root, ExeName)) Then Return root
        Catch ex As Exception
        End Try
        Dim found As String = ""
        Try
            For Each d As String In Directory.GetDirectories(root)
                If cancelled Then Return found
                Try
                    If File.Exists(Path.Combine(d, ExeName)) Then
                        found = d
                        Return found
                    End If
                Catch ex As Exception
                End Try
            Next
        Catch ex As Exception
            ModBase.LogWarn("搜索游戏目录失败：" & ex.Message)
        End Try
        Return found
    End Function

End Module
