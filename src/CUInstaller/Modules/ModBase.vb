Imports System.IO
Imports System.Text
Imports System.Diagnostics

''' <summary>
''' 全局基础：路径、日志、错误人话化、外部打开。
''' </summary>
Public Module ModBase

    Private ReadOnly LogLock As New Object()


    ''' <summary>程序所在目录（不含末尾分隔符）</summary>
    Public Function AppDir() As String
        Return AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)
    End Function

    Private _dataDir As String = Nothing

    ''' <summary>
    ''' 数据目录：优先 %LOCALAPPDATA%\CUInstaller；不可写时依次退到
    ''' %APPDATA%\CUInstaller、程序目录\CUInstallerData、临时目录。
    ''' （受限账户 / 只读配置下不能让日志和备份直接失败）
    ''' </summary>
    Public Function DataDir() As String
        If _dataDir IsNot Nothing Then Return _dataDir
        Dim candidates As New List(Of String)()
        Dim localAppData As String = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        If Not String.IsNullOrEmpty(localAppData) Then candidates.Add(Path.Combine(localAppData, "CUInstaller"))
        Dim roaming As String = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
        If Not String.IsNullOrEmpty(roaming) Then candidates.Add(Path.Combine(roaming, "CUInstaller"))
        candidates.Add(Path.Combine(AppDir(), "CUInstallerData"))
        Try
            candidates.Add(Path.Combine(Path.GetTempPath(), "CUInstaller"))
        Catch ex As Exception
        End Try
        For Each d As String In candidates
            If CanUseDir(d) Then
                _dataDir = d
                Return d
            End If
        Next
        _dataDir = candidates(0)
        Return _dataDir
    End Function

    ''' <summary>能否创建并写入（这里不打日志，避免和 DataDir 互相递归）。</summary>
    Private Function CanUseDir(d As String) As Boolean
        Try
            If Not Directory.Exists(d) Then Directory.CreateDirectory(d)
            Dim probe As String = Path.Combine(d, ".cu-write-test-" & Guid.NewGuid().ToString("N").Substring(0, 8))
            File.WriteAllText(probe, "ok")
            Try
                File.Delete(probe)
            Catch ex As Exception
            End Try
            Return True
        Catch ex As Exception
            Return False
        End Try
    End Function

    Public Function LogDir() As String
        Dim d As String = Path.Combine(DataDir(), "logs")
        Try
            If Not Directory.Exists(d) Then Directory.CreateDirectory(d)
        Catch ex As Exception
        End Try
        Return d
    End Function

    Public Function BackupDir() As String
        Dim d As String = Path.Combine(DataDir(), "backups")
        Try
            If Not Directory.Exists(d) Then Directory.CreateDirectory(d)
        Catch ex As Exception
        End Try
        Return d
    End Function

    Public Sub LogInfo(message As String)
        WriteLog("INFO", message)
    End Sub

    Public Sub LogWarn(message As String)
        WriteLog("WARN", message)
    End Sub

    Public Sub LogError(message As String)
        WriteLog("ERROR", message)
    End Sub

    ''' <summary>写程序日志（同时输出到调试器），失败时静默。</summary>
    Public Sub WriteLog(level As String, message As String)
        Try
            Debug.WriteLine("[" & level & "] " & message)
        Catch ex As Exception
        End Try
        SyncLock LogLock
            Try
                Dim f As String = Path.Combine(LogDir(), "app-" & DateTime.Now.ToString("yyyyMMdd") & ".log")
                Dim line As String = "[" & DateTime.Now.ToString("HH:mm:ss.fff") & "] [" & level & "] " & message & vbCrLf
                File.AppendAllText(f, line, New UTF8Encoding(False))
            Catch ex As Exception
            End Try
        End SyncLock
    End Sub

    ''' <summary>把异常翻译成「人话 + 建议」。</summary>
    Public Function FriendlyException(ex As Exception) As String
        Dim e As Exception = ex.GetBaseException()
        If TypeOf e Is UnauthorizedAccessException OrElse TypeOf e Is Security.SecurityException Then
            Return "没有写入权限：目标文件夹不可写。" & vbCrLf & "建议：把工具和游戏放在非系统盘（例如 D:\），或右键「以管理员身份运行」。"
        End If
        If TypeOf e Is DirectoryNotFoundException Then
            Return "文件夹不存在，可能已被移动或删除。" & vbCrLf & "建议：重新选择游戏目录后再试。"
        End If
        If TypeOf e Is FileNotFoundException Then
            Return "文件不存在，可能已被移动或删除。" & vbCrLf & "建议：刷新后重试。"
        End If
        If TypeOf e Is PathTooLongException Then
            Return "路径太长，Windows 无法处理。" & vbCrLf & "建议：把游戏目录移到更短的路径（例如 D:\CU）后重试。"
        End If
        If TypeOf e Is IO.IOException Then
            Dim code As Integer = (e.HResult And &HFFFF)
            If code = 32 OrElse code = 33 Then
                Return "文件被占用（可能游戏正在运行）。" & vbCrLf & "建议：先关闭游戏，再重试。"
            End If
            If code = 112 OrElse code = 39 Then
                Return "磁盘空间不足。" & vbCrLf & "建议：清理一下磁盘再重试。"
            End If
            Return "读写文件失败：" & e.Message
        End If
        If TypeOf e Is ArgumentException Then
            Return "路径或参数不正确：" & e.Message
        End If
        Return e.Message
    End Function

    ''' <summary>在资源管理器中打开文件或文件夹。</summary>
    Public Sub OpenInExplorer(path As String)
        Try
            If String.IsNullOrEmpty(path) Then Return
            If File.Exists(path) Then
                Process.Start("explorer.exe", "/select,""" & path & """")
            ElseIf Directory.Exists(path) Then
                Process.Start("explorer.exe", """" & path & """")
            Else
                ' 路径不存在时退回打开上一级
                Dim parent As String = IO.Path.GetDirectoryName(path)
                If Not String.IsNullOrEmpty(parent) AndAlso Directory.Exists(parent) Then
                    Process.Start("explorer.exe", """" & parent & """")
                End If
            End If
        Catch ex As Exception
            LogWarn("打开资源管理器失败：" & ex.Message)
        End Try
    End Sub

    ''' <summary>统一的 UA（版本号跟着 AppVersion 走，别写死）。</summary>
    Public Function UserAgentTag() As String
        Return "CUInstaller/" & ModMain.AppVersion & " (Windows desktop; mod manager)"
    End Function

    ''' <summary>当前进程是否以管理员身份运行。</summary>
    Public Function IsElevated() As Boolean
        Try
            Dim id As Security.Principal.WindowsIdentity = Security.Principal.WindowsIdentity.GetCurrent()
            Dim p As New Security.Principal.WindowsPrincipal(id)
            Return p.IsInRole(Security.Principal.WindowsBuiltInRole.Administrator)
        Catch ex As Exception
            LogWarn("检测管理员权限失败：" & ex.Message)
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 以管理员身份重新启动自己。成功返回 True（调用方应随后退出当前实例）。
    ''' 用户在 UAC 里点"否"时返回 False，不抛异常。
    ''' </summary>
    Public Function RelaunchElevated(extraArgs As String) As Boolean
        Try
            Dim exe As String = System.Reflection.Assembly.GetExecutingAssembly().Location
            If String.IsNullOrEmpty(exe) OrElse Not File.Exists(exe) Then Return False
            Dim psi As New ProcessStartInfo(exe)
            psi.UseShellExecute = True
            psi.Verb = "runas"
            If Not String.IsNullOrWhiteSpace(extraArgs) Then psi.Arguments = extraArgs
            psi.WorkingDirectory = AppDir()
            Process.Start(psi)
            LogInfo("已请求以管理员身份重启")
            Return True
        Catch ex As ComponentModel.Win32Exception
            ' 1223 = 用户在 UAC 提示里取消了
            If ex.NativeErrorCode = 1223 Then
                LogInfo("用户取消了 UAC 提权，继续以普通权限运行")
            Else
                LogWarn("提权重启失败：" & ex.Message)
            End If
            Return False
        Catch ex As Exception
            LogWarn("提权重启失败：" & ex.Message)
            Return False
        End Try
    End Function

    ''' <summary>读取 exe 的 Authenticode 签名主体；未签名返回空字符串。</summary>
    Public Function SignatureSubject(path As String) As String
        Try
            If String.IsNullOrEmpty(path) OrElse Not File.Exists(path) Then Return ""
            Dim cert As Security.Cryptography.X509Certificates.X509Certificate = Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(path)
            Return cert.Subject
        Catch ex As Security.Cryptography.CryptographicException
            Return ""
        Catch ex As Exception
            LogWarn("读取签名失败：" & ex.Message)
            Return ""
        End Try
    End Function

    ''' <summary>文件 SHA256（小写十六进制）。</summary>
    Public Function FileSha256(path As String) As String
        Try
            If String.IsNullOrEmpty(path) OrElse Not File.Exists(path) Then Return ""
            Using sha As Security.Cryptography.SHA256 = Security.Cryptography.SHA256.Create()
                Using fs As New FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
                    Dim hash As Byte() = sha.ComputeHash(fs)
                    Dim sb As New Text.StringBuilder()
                    For Each b As Byte In hash
                        sb.Append(b.ToString("x2"))
                    Next
                    Return sb.ToString()
                End Using
            End Using
        Catch ex As Exception
            LogWarn("计算 SHA256 失败：" & ex.Message)
            Return ""
        End Try
    End Function

    ''' <summary>把字节数格式化成好读的大小。</summary>
    Public Function HumanSize(bytes As Long) As String
        If bytes < 1024 Then Return bytes.ToString() & " B"
        If bytes < 1024L * 1024L Then Return (bytes / 1024.0).ToString("0.0") & " KB"
        If bytes < 1024L * 1024L * 1024L Then Return (bytes / 1024.0 / 1024.0).ToString("0.0") & " MB"
        Return (bytes / 1024.0 / 1024.0 / 1024.0).ToString("0.00") & " GB"
    End Function

    ''' <summary>递归删除目录，吞掉异常并返回是否成功。</summary>
    Public Function DeleteTree(path As String) As Boolean
        Try
            If Directory.Exists(path) Then Directory.Delete(path, True)
            Return True
        Catch ex As Exception
            LogWarn("删除目录失败 " & path & "：" & ex.Message)
            Return False
        End Try
    End Function

    ''' <summary>路径是否位于另一路径下（不区分大小写）。</summary>
    Public Function IsUnderPath(child As String, parent As String) As Boolean
        If String.IsNullOrEmpty(child) OrElse String.IsNullOrEmpty(parent) Then Return False
        Dim c As String = Path.GetFullPath(child).TrimEnd(Path.DirectorySeparatorChar)
        Dim p As String = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar)
        Return c.Equals(p, StringComparison.OrdinalIgnoreCase) OrElse
               c.StartsWith(p & Path.DirectorySeparatorChar.ToString(), StringComparison.OrdinalIgnoreCase)
    End Function



    ' ---------------- 拖放（管理员运行也能拖） ----------------

    Private Const WM_DROPFILES As UInteger = &H233
    Private Const WM_COPYDATA As UInteger = &H4A
    Private Const WM_COPYGLOBALDATA As UInteger = &H49
    Private Const MSGFLT_ALLOW As UInteger = 1

    <Runtime.InteropServices.DllImport("user32.dll", SetLastError:=True)>
    Private Function ChangeWindowMessageFilterEx(hWnd As IntPtr, msg As UInteger, action As UInteger,
                                                ByRef filter As IntPtr) As Boolean
    End Function

    ''' <summary>
    ''' 程序以管理员运行时，Windows 的 UIPI 会拦掉资源管理器拖来的文件消息。
    ''' 这里显式放行拖放相关的三条消息，否则「拖进去」在提权下完全没反应。
    ''' </summary>
    Public Sub AllowElevatedDrop(hWnd As IntPtr)
        If hWnd = IntPtr.Zero Then Return
        Try
            Dim dummy As IntPtr = IntPtr.Zero
            ChangeWindowMessageFilterEx(hWnd, WM_DROPFILES, MSGFLT_ALLOW, dummy)
            ChangeWindowMessageFilterEx(hWnd, WM_COPYDATA, MSGFLT_ALLOW, dummy)
            ChangeWindowMessageFilterEx(hWnd, WM_COPYGLOBALDATA, MSGFLT_ALLOW, dummy)
            LogInfo("已放行拖放消息（提权运行也能拖文件进来）")
        Catch ex As Exception
            LogWarn("放行拖放消息失败：" & ex.Message)
        End Try
    End Sub
End Module
