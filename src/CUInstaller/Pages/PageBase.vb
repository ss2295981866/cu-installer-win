Imports System.Windows.Controls

''' <summary>
''' 所有页面的基类（对应 PCL 的 PageBase）。
''' 页面只负责摆放控件，数据与文件操作都交给 Modules 里的模块。
''' </summary>
Public Class PageBase
    Inherits UserControl

    Private _initialized As Boolean = False

    ''' <summary>导航栏与标题栏显示的名字。</summary>
    Public Overridable ReadOnly Property Title As String
        Get
            Return ""
        End Get
    End Property

    ''' <summary>页面第一次被切换进来时调用一次。</summary>
    Public Overridable Sub OnPageEnter()
    End Sub

    ''' <summary>页面被切走时调用。</summary>
    Public Overridable Sub OnPageExit()
    End Sub

    ''' <summary>刷新界面数据（进页面、以及任何操作之后都会调用）。</summary>
    Public Overridable Sub RefreshPage()
    End Sub

    ''' <summary>首次进入的钩子，内部保证只跑一次。</summary>
    Public Sub EnsureInitialized()
        If _initialized Then Return
        _initialized = True
        Try
            OnFirstLoad()
        Catch ex As Exception
            ModBase.LogError("页面初始化失败：" & ex.ToString())
        End Try
    End Sub

    Protected Overridable Sub OnFirstLoad()
    End Sub

    ''' <summary>出错时统一的人话提示。</summary>
    Protected Sub ShowError(title As String, ex As Exception)
        ModBase.LogError(title & " — " & ex.ToString())
        MyMsg.Info(FormMain.Current, title, ModBase.FriendlyException(ex))
    End Sub

    Protected Sub Tip(message As String)
        MyHint.Show(message)
    End Sub

End Class
