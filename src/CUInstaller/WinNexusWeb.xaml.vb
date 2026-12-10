Imports System.IO
Imports System.Windows
Imports System.Windows.Media
Imports Microsoft.Web.WebView2.Core

''' <summary>
''' Nexus 网页下载窗口：用户在这里登录并点 Slow Download，
''' 下载由 WebView2 接管，完成自动安装。
''' </summary>
Public Class WinNexusWeb
    Private ReadOnly _modName As String
    Private ReadOnly _onFileReady As Func(Of String, Boolean)
    Private ReadOnly _url As String
    Private _downloading As Boolean
    Private _inited As Boolean

    Public Sub New(url As String, modName As String, onFileReady As Func(Of String, Boolean))
        InitializeComponent()
        _url = url
        _modName = If(modName, "")
        _onFileReady = onFileReady
        Title = "Nexus 网页下载 · " & _modName
        AddHandler Loaded, Async Sub(s As Object, e As RoutedEventArgs)
                                  If _inited Then Return
                                  _inited = True
                                  Await InitAsync()
                              End Sub
    End Sub

    Private Async Function InitAsync() As Task
        Try
            Dim env = Await ModNexusWebSession.EnsureEnvAsync()
            Await Browser.EnsureCoreWebView2Async(env)
            AddHandler Browser.CoreWebView2.DownloadStarting, AddressOf OnDownloadStarting
            ' Nexus 的 Slow download 会开新窗口，必须收回到主控件，否则下载抓不到
            AddHandler Browser.CoreWebView2.NewWindowRequested, AddressOf OnNewWindow
            AddHandler Browser.CoreWebView2.NavigationCompleted, AddressOf OnNavDone
            Browser.CoreWebView2.Settings.AreDevToolsEnabled = False
            Browser.CoreWebView2.Settings.IsStatusBarEnabled = False
            Browser.CoreWebView2.Navigate(_url)
        Catch ex As Exception
            ModBase.LogWarn("WebView2 初始化失败：" & ex.ToString())
            If LoadingMask IsNot Nothing Then LoadingMask.Visibility = Visibility.Collapsed
            LabTip.Text = "内嵌浏览器启动失败：" & ex.Message & "（可以在系统浏览器里下载后拖进窗口）"
        End Try
    End Function

    Private Sub OnNavDone(sender As Object, e As CoreWebView2NavigationCompletedEventArgs)
        Try
            If Browser.CoreWebView2.Source.IndexOf("nexusmods.com", StringComparison.OrdinalIgnoreCase) >= 0 Then
                If LoadingMask IsNot Nothing Then LoadingMask.Visibility = Visibility.Collapsed
            End If
        Catch ex As Exception
        End Try
    End Sub


    ''' <summary>
    ''' 把弹窗请求收回到同一个控件里：用 e.NewWindow 承接（不重新导航，避免递归），
    ''' 这样弹窗里的下载仍然会触发同一个 CoreWebView2 的 DownloadStarting。
    ''' </summary>
    Private Sub OnNewWindow(sender As Object, e As CoreWebView2NewWindowRequestedEventArgs)
        Try
            e.Handled = True
            If Browser.CoreWebView2 IsNot Nothing Then
                e.NewWindow = Browser.CoreWebView2
                ModBase.LogInfo("弹窗改由主控件承接：" & e.Uri)
            End If
        Catch ex As Exception
            ModBase.LogWarn("处理弹窗失败：" & ex.Message)
        End Try
    End Sub
    Private Sub OnDownloadStarting(sender As Object, e As CoreWebView2DownloadStartingEventArgs)
        Try
            If _downloading Then
                e.Cancel = True
                Return
            End If
            ' 先拿原始扩展名：N 网不少包是 .7z / .rar，改成 .zip 会解压失败
            Dim ext As String = ".zip"
            Try
                Dim orig As String = Path.GetExtension(If(e.ResultFilePath, ""))
                If orig IsNot Nothing AndAlso orig.Length >= 2 AndAlso orig.Length <= 6 Then ext = orig.ToLowerInvariant()
            Catch
            End Try
            Dim dir As String = Path.Combine(ModBase.DataDir(), "downloads")
            Directory.CreateDirectory(dir)
            Dim target As String = Path.Combine(dir, "nexus-web-" & DateTime.Now.ToString("yyyyMMdd-HHmmss") & "-" & Guid.NewGuid().ToString("N").Substring(0, 6) & ext)
            _downloading = True
            e.Handled = True
            e.ResultFilePath = target
            LabTip.Text = "正在下载，完成后自动安装…"
            Dim op As CoreWebView2DownloadOperation = e.DownloadOperation
            AddHandler op.BytesReceivedChanged, Sub(s2 As Object, a2 As Object)
                                                  Try
                                                      If op.TotalBytesToReceive.GetValueOrDefault() > 0 Then
                                                          Dispatcher.BeginInvoke(Sub() LabProgress.Text = ModBase.HumanSize(op.BytesReceived) & " / " & ModBase.HumanSize(Convert.ToInt64(op.TotalBytesToReceive.GetValueOrDefault())))
                                                      End If
                                                  Catch ex2 As Exception
                                                  End Try
                                              End Sub
            AddHandler op.StateChanged, Sub(s2 As Object, a2 As Object)
                                            If op.State = CoreWebView2DownloadState.Completed Then
                                                Dispatcher.BeginInvoke(Sub() FinishInstall(target))
                                            ElseIf op.State = CoreWebView2DownloadState.Interrupted Then
                                                Dispatcher.BeginInvoke(Sub()
                                                                           LabTip.Text = "下载被中断：" & op.InterruptReason.ToString()
                                                                           _downloading = False
                                                                       End Sub)
                                            End If
                                        End Sub
        Catch ex As Exception
            _downloading = False
            ModBase.LogWarn("接管下载失败：" & ex.ToString())
            Try
                LabTip.Text = "接管下载失败：" & ex.Message & "（可以手动下载后拖进安装器）"
            Catch
            End Try
        End Try
    End Sub

    Private Sub FinishInstall(filePath As String)
        LabTip.Text = "下载完成，正在安装…"
        LabProgress.Text = ""
        Try
            Dim ok As Boolean = _onFileReady(filePath)
            If ok Then
                LabTip.Text = "已安装完成，可以关掉这个窗口了"
            Else
                LabTip.Text = "安装没成功，文件在：" & filePath
            End If
        Catch ex As Exception
            LabTip.Text = "安装失败：" & ModBase.FriendlyException(ex)
        Finally
            _downloading = False
        End Try
    End Sub
    Private Sub Win_Closed(sender As Object, e As EventArgs) Handles Me.Closed
        Try
            If Browser IsNot Nothing Then Browser.Dispose()
        Catch ex As Exception
        End Try
    End Sub

End Class