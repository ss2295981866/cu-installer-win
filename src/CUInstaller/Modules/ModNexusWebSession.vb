Imports System.IO
Imports System.Threading
Imports Microsoft.Web.WebView2.Core

''' <summary>WebView2 会话：profile 放程序目录下，整个进程共用一个环境。</summary>
Public Module ModNexusWebSession
    Private _env As CoreWebView2Environment = Nothing
    Private ReadOnly _envLock As New SemaphoreSlim(1, 1)

    Public Function ProfileDir() As String
        Dim d As String = Path.Combine(ModBase.AppDir(), "webview2")
        If Not Directory.Exists(d) Then Directory.CreateDirectory(d)
        Return d
    End Function

    Public Async Function EnsureEnvAsync() As Task(Of CoreWebView2Environment)
        Await _envLock.WaitAsync()
        Try
            If _env IsNot Nothing Then Return _env
            Dim opts As New CoreWebView2EnvironmentOptions()
            _env = Await CoreWebView2Environment.CreateAsync(Nothing, ProfileDir(), opts)
            Return _env
        Finally
            _envLock.Release()
        End Try
    End Function
End Module