Imports System.Windows
Imports System.Windows.Threading

Public Class App

    Public Sub New()
        MyBase.New()
    End Sub

    Protected Overrides Sub OnStartup(e As StartupEventArgs)
        MyBase.OnStartup(e)
        AddHandler DispatcherUnhandledException, AddressOf OnUnhandledException
        AddHandler AppDomain.CurrentDomain.UnhandledException, AddressOf OnDomainUnhandled
        Try
            ModMain.Init()
        Catch ex As Exception
            ModBase.LogError("启动初始化失败：" & ex.ToString())
        End Try

        ModBase.LogInfo("权限：" & If(ModBase.IsElevated(), "管理员", "普通") & "（数据目录=" & ModBase.DataDir() & "）")

        ' 默认以管理员身份运行：没有管理员权限时用 runas 重启自己
        ' （可用设置里的开关关掉，或命令行加 --no-admin 临时跳过）
        Try
            Dim argv As String() = If(e.Args Is Nothing, New String() {}, e.Args)
            ' 命令行注入检查：--diag [--gamedir "游戏目录"]，报告写到 %TEMP%\cu-diag.txt
            Dim diagIdx As Integer = Array.FindIndex(argv, Function(a) String.Equals(a, "--diag", StringComparison.OrdinalIgnoreCase))
            If diagIdx >= 0 Then
                Dim gIdx2 As Integer = Array.FindIndex(argv, Function(a) String.Equals(a, "--gamedir", StringComparison.OrdinalIgnoreCase))
                Dim g2 As GameInfo = ModMain.Game
                If gIdx2 >= 0 AndAlso gIdx2 + 1 < argv.Length Then g2 = New GameInfo(argv(gIdx2 + 1))
                Dim rep As InjectReport = ModInjectCheck.Run(g2)
                Try
                    IO.File.WriteAllText(IO.Path.Combine(IO.Path.GetTempPath(), "cu-diag.txt"), rep.ToText(), Text.Encoding.UTF8)
                Catch ex As Exception
                End Try
                Shutdown()
                Return
            End If
            ' 命令行安装（给批量/自动化用）：--install "包路径" [--gamedir "游戏目录"]
            Dim installIdx As Integer = Array.FindIndex(argv, Function(a) String.Equals(a, "--install", StringComparison.OrdinalIgnoreCase))
            If installIdx >= 0 AndAlso installIdx + 1 < argv.Length Then
                Dim pkg As String = argv(installIdx + 1)
                Dim gIdx As Integer = Array.FindIndex(argv, Function(a) String.Equals(a, "--gamedir", StringComparison.OrdinalIgnoreCase))
                Dim game As GameInfo = ModMain.Game
                If gIdx >= 0 AndAlso gIdx + 1 < argv.Length Then game = New GameInfo(argv(gIdx + 1))
                Dim report As New Text.StringBuilder()
                report.AppendLine("GAMEDIR " & game.Dir)
                Dim r As ArchiveInstallResult = Nothing
                Try
                    ' 单个 dll 走单文件安装，压缩包走 InstallArchive
                    If IO.Path.GetExtension(pkg).Equals(".dll", StringComparison.OrdinalIgnoreCase) Then
                        r = ModArchive.InstallSingleFile(game, pkg, IO.Path.GetFileNameWithoutExtension(pkg), IO.Path.GetFileName(pkg), "")
                    Else
                        r = ModArchive.InstallArchive(game, pkg, IO.Path.GetFileNameWithoutExtension(pkg), "")
                    End If
                    report.AppendLine("OK " & r.Kind.ToString() & " written=" & r.Written & " target=" & r.TargetDir)
                    report.AppendLine("MSG " & r.Message)
                    For Each s As String In r.Skipped
                        report.AppendLine("SKIP " & s)
                    Next
                    ModBase.LogInfo("命令行安装完成：" & r.Message)
                Catch ex As Exception
                    report.AppendLine("FAIL " & ModBase.FriendlyException(ex))
                    ModBase.LogError("命令行安装失败：" & ex.ToString())
                End Try
                Try
                    IO.File.WriteAllText(IO.Path.Combine(IO.Path.GetTempPath(), "cu-install-result.txt"), report.ToString(), Text.Encoding.UTF8)
                Catch ex2 As Exception
                End Try
                Shutdown()
                Return
            End If
            Dim skip As Boolean = argv.Any(Function(a) String.Equals(a, "--no-admin", StringComparison.OrdinalIgnoreCase))
            If Not skip AndAlso ModMain.Config IsNot Nothing AndAlso ModMain.Config.RunAsAdmin AndAlso Not ModBase.IsElevated() Then
                If ModBase.RelaunchElevated("") Then
                    Shutdown()
                    Return
                End If
            End If
        Catch ex As Exception
            ModBase.LogWarn("管理员权限检查失败：" & ex.ToString())
        End Try
    End Sub

    Private Sub OnUnhandledException(sender As Object, e As DispatcherUnhandledExceptionEventArgs)
        ModBase.LogError("未处理异常：" & e.Exception.ToString())
        Try
            MyHint.Show("出错了：" & ModBase.FriendlyException(e.Exception), "error")
        Catch ex As Exception
        End Try
        Try
            MessageBox.Show(ModBase.FriendlyException(e.Exception), "CU Installer 出错了",
                            MessageBoxButton.OK, MessageBoxImage.Warning)
        Catch ex As Exception
        End Try
        e.Handled = True
    End Sub

    Private Sub OnDomainUnhandled(sender As Object, e As UnhandledExceptionEventArgs)
        Try
            Dim ex As Exception = TryCast(e.ExceptionObject, Exception)
            If ex IsNot Nothing Then ModBase.LogError("严重未处理异常：" & ex.ToString())
        Catch ex2 As Exception
        End Try
    End Sub

End Class
