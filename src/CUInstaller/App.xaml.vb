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