Imports System.IO

''' <summary>全局状态。</summary>
Public Module ModMain

    ''' <summary>对外版本号。用户指定固定为 1.0，未经要求不要改。</summary>
    Public Const AppVersion As String = "1.0"

    Public Config As ModConfig
    Public Game As GameInfo

    Public Sub Init()
        Config = ModConfig.Load()
        Game = New GameInfo(Config.GameDir)
        Try
            ModTheme.Apply(Config.Theme)
        Catch ex As Exception
            ModBase.LogWarn("应用主题失败：" & ex.Message)
        End Try
        ModBase.LogInfo("CU Installer 启动，游戏目录=" & If(Game.HasDir, Game.Dir, "(未选择)"))
    End Sub

    ''' <summary>设置当前游戏目录。save=True 时写入配置。</summary>
    Public Sub SetGameDir(dir As String, save As Boolean)
        Game = New GameInfo(ModGame.CleanPath(dir))
        If save Then
            If Config Is Nothing Then Config = ModConfig.Load()
            Config.GameDir = If(Game.IsValid, Game.Dir, "")
            Config.Save()
        End If
    End Sub

    Public Sub SaveConfig()
        If Config Is Nothing Then Return
        Config.Save()
    End Sub

    ''' <summary>当前状态的一句话描述（给主页用）。</summary>
    Public Function QuickStatus() As String
        If Game Is Nothing OrElse Not Game.IsValid Then Return "请选择游戏目录"
        If Not ModBepInEx.IsInstalled(Game) Then Return "还没装 BepInEx"
        Return "准备好开玩"
    End Function

End Module