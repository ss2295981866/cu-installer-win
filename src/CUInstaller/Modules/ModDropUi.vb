Imports System.IO
Imports System.Windows

''' <summary>
''' 拖放安装的共用流程：无论从哪个页面拖进来，都走这里。
''' 负责解压、按结构铺到游戏目录、语言包询问、结果提示。
''' </summary>
Public Module ModDropUi

    Public Function Install(owner As Window, game As GameInfo, paths As String()) As DropOutcome
        Dim outcome As New DropOutcome()
        If game Is Nothing OrElse Not game.IsValid Then
            MyMsg.Info(owner, "先选游戏目录", "回到「主页」选择包含 CasualtiesUnknown.exe 的文件夹，再拖文件进来。")
            Return outcome
        End If
        If paths Is Nothing OrElse paths.Length = 0 Then Return outcome

        Dim prevCursor As System.Windows.Input.Cursor = System.Windows.Input.Mouse.OverrideCursor
        System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait
        Try
            outcome = ModDrop.Route(game, paths)
        Catch ex As Exception
            outcome.Errors.Add(ModBase.FriendlyException(ex))
        Finally
            System.Windows.Input.Mouse.OverrideCursor = prevCursor
        End Try

        ' json 可能是语言包 → 问一下再导
        If outcome.LangJsonFiles.Count > 0 Then
            Dim names As New List(Of String)()
            For Each f As String In outcome.LangJsonFiles
                names.Add(Path.GetFileName(f))
            Next
            If MyMsg.Confirm(owner, "这些像是语言包",
                             "发现 " & outcome.LangJsonFiles.Count & " 个 json：" & vbCrLf &
                             String.Join("、", names.ToArray()) & vbCrLf & vbCrLf &
                             "要导入到游戏的语言目录吗？", "导入语言包", "先不管") Then
                Dim errors As New List(Of String)()
                Dim ok As Integer = ModLang.Import(game, outcome.LangJsonFiles, errors)
                outcome.Installed += ok
                outcome.LangJsonFiles.Clear()
                For Each err As String In errors
                    outcome.Errors.Add(err)
                Next
                If ok > 0 Then MyHint.Show("已导入 " & ok & " 个语言包", "ok")
            End If
        End If

        If outcome.HasError OrElse outcome.Skipped.Count > 0 Then
            MyMsg.Info(owner, "拖入结果", outcome.Summary)
        ElseIf outcome.Installed > 0 Then
            MyHint.Show(outcome.Summary.Replace(vbCrLf, " "), "ok")
        Else
            MyHint.Show("没有可安装的内容")
        End If
        Return outcome
    End Function
End Module
