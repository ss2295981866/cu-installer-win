Imports System.IO
Imports System.IO.Compression
Imports System.Text
Imports System.Web.Script.Serialization

''' <summary>
''' 存档编辑会话：把 .sv 解开成可变的 JSON 结构，改完再写回（写前备份、写后校验）。
''' 改动只在内存里，调用 Save() 才落盘。
''' </summary>
Public Class SaveEditSession

    Public Property FilePath As String = ""
    Public Property Root As Dictionary(Of String, Object) = Nothing
    Public Property Items As New List(Of Dictionary(Of String, Object))()
    ''' <summary>和 Items 平行的组件表（电池、液体等），空的就是 {}。</summary>
    Public Property Comps As New List(Of Dictionary(Of String, Object))()
    ''' <summary>身体数值（Root("body")）。</summary>
    Public Property Body As Dictionary(Of String, Object) = Nothing
    ''' <summary>四肢（Root("limbs") 数组）。</summary>
    Public Property Limbs As New List(Of Dictionary(Of String, Object))()
    ''' <summary>本局设置：存档里是 [{Item1:key, Item2:value}] 的列表。</summary>
    Public Property RunSettings As New List(Of Dictionary(Of String, Object))()
    ''' <summary>身体上的组件数据（存档里唯一会持久化「空洞」的地方：MindwipeScript.active）。</summary>
    Public Property BodyComponents As Dictionary(Of String, Object) = Nothing
    Public Property Dirty As Boolean = False
    ''' <summary>本次会话累计的改动条数。</summary>
    Public Property ChangeCount As Integer = 0
    ''' <summary>上次保存的备份路径。</summary>
    Public Property LastBackup As String = ""

    Private Shared ReadOnly Ser As New JavaScriptSerializer()

    Public Shared Function Open(path As String) As SaveEditSession
        If String.IsNullOrEmpty(path) OrElse Not File.Exists(path) Then
            Throw New FileNotFoundException("存档文件不存在：" & path)
        End If
        Dim s As New SaveEditSession()
        s.FilePath = path
        Dim txt As String = ModSaveMeta.ReadSvText(path)
        Dim o As Object = Ser.DeserializeObject(txt)
        Dim root As Dictionary(Of String, Object) = TryCast(o, Dictionary(Of String, Object))
        If root Is Nothing Then Throw New InvalidDataException("存档不是 JSON 对象，无法编辑。")
        s.Root = root
        Dim arr As Object() = Nothing
        If root.ContainsKey("items") Then arr = TryCast(root("items"), Object())
        If arr IsNot Nothing Then
            For Each it As Object In arr
                Dim d As Dictionary(Of String, Object) = TryCast(it, Dictionary(Of String, Object))
                If d Is Nothing Then
                    ' 有非对象条目时不能编辑：跳过它会让 items 与 itemComponents 整体错位
                    Throw New InvalidDataException("存档里有无法识别的物品条目（不是对象），为避免错位已禁止编辑。")
                End If
                s.Items.Add(d)
            Next
        End If
        Dim carr As Object() = Nothing
        If root.ContainsKey("itemComponents") Then carr = TryCast(root("itemComponents"), Object())
        If carr IsNot Nothing Then
            For Each c As Object In carr
                Dim cd As Dictionary(Of String, Object) = TryCast(c, Dictionary(Of String, Object))
                s.Comps.Add(If(cd, New Dictionary(Of String, Object)()))
            Next
        End If
        ' 两个数组长度可能不一致（存档本身就有这种情况），补齐
        While s.Comps.Count < s.Items.Count
            s.Comps.Add(New Dictionary(Of String, Object)())
        End While
        While s.Items.Count < s.Comps.Count
            s.Items.Add(New Dictionary(Of String, Object)())
        End While
        If root.ContainsKey("body") Then s.Body = TryCast(root("body"), Dictionary(Of String, Object))
        If s.Body Is Nothing Then s.Body = New Dictionary(Of String, Object)()
        Dim larr As Object() = Nothing
        If root.ContainsKey("limbs") Then larr = TryCast(root("limbs"), Object())
        If larr IsNot Nothing Then
            For Each lo As Object In larr
                Dim ld As Dictionary(Of String, Object) = TryCast(lo, Dictionary(Of String, Object))
                If ld IsNot Nothing Then s.Limbs.Add(ld)
            Next
        End If
        Dim rs As Object() = Nothing
        If root.ContainsKey("runSettings") Then rs = TryCast(root("runSettings"), Object())
        If rs IsNot Nothing Then
            For Each ro As Object In rs
                Dim rd As Dictionary(Of String, Object) = TryCast(ro, Dictionary(Of String, Object))
                If rd IsNot Nothing Then s.RunSettings.Add(rd)
            Next
        End If
        If root.ContainsKey("bodyComponents") Then s.BodyComponents = TryCast(root("bodyComponents"), Dictionary(Of String, Object))
        If s.BodyComponents Is Nothing Then s.BodyComponents = New Dictionary(Of String, Object)()
        Return s
    End Function

    ''' <summary>存档里是否存着「正在洗脑」（空洞的唯一持久化标记）。</summary>
    Public Function MindwipeActive() As Boolean
        If BodyComponents Is Nothing Then Return False
        For Each kv As KeyValuePair(Of String, Object) In BodyComponents
            If kv.Key.StartsWith("MindwipeScript", StringComparison.OrdinalIgnoreCase) Then
                Dim d As Dictionary(Of String, Object) = TryCast(kv.Value, Dictionary(Of String, Object))
                If d IsNot Nothing AndAlso d.ContainsKey("active") Then
                    Try
                        Return CBool(d("active"))
                    Catch ex As Exception
                        Return False
                    End Try
                End If
            End If
        Next
        Return False
    End Function

    ''' <summary>清掉空洞：删掉 MindwipeScript 这段组件数据。</summary>
    Public Function ClearMindwipe() As Boolean
        If BodyComponents Is Nothing Then Return False
        Dim doomed As New List(Of String)()
        For Each kv As KeyValuePair(Of String, Object) In BodyComponents
            If kv.Key.StartsWith("MindwipeScript", StringComparison.OrdinalIgnoreCase) Then doomed.Add(kv.Key)
        Next
        For Each k As String In doomed
            BodyComponents.Remove(k)
        Next
        If doomed.Count > 0 Then
            ' 洗脑的即时后遗症一起清掉：听力损失与脑增生 sickness（实测残留会持续耳鸣音效）
            If Body IsNot Nothing Then
                If Body.ContainsKey("hearingLoss") Then Body("hearingLoss") = 0.0
                If Body.ContainsKey("brainGrowSickness") Then Body("brainGrowSickness") = 0.0
            End If
            Dirty = True
            ChangeCount += 1
            Return True
        End If
        Return False
    End Function

    ''' <summary>读一条本局设置（布尔）。</summary>
    Public Function GetRunBool(key As String) As Boolean
        For Each d As Dictionary(Of String, Object) In RunSettings
            If String.Equals(StrOf(d, "Item1"), key, StringComparison.OrdinalIgnoreCase) Then
                Dim v As Object = Nothing
                If d.ContainsKey("Item2") Then v = d("Item2")
                If v IsNot Nothing AndAlso TypeOf v Is Boolean Then Return CBool(v)
                Return False
            End If
        Next
        Return False
    End Function

    ''' <summary>改一条本局设置。</summary>
    Public Sub SetRunSetting(key As String, value As Object)
        For Each d As Dictionary(Of String, Object) In RunSettings
            If String.Equals(StrOf(d, "Item1"), key, StringComparison.OrdinalIgnoreCase) Then
                d("Item2") = value
                Dirty = True
                ChangeCount += 1
                Return
            End If
        Next
        Dim n As New Dictionary(Of String, Object)()
        n("Item1") = key
        n("Item2") = value
        RunSettings.Add(n)
        Dirty = True
        ChangeCount += 1
    End Sub

    ''' <summary>改一个身体数值 / 布尔。</summary>
    Public Sub SetBody(key As String, value As Object)
        If Body Is Nothing OrElse String.IsNullOrEmpty(key) Then Return
        Body(key) = value
        Dirty = True
        ChangeCount += 1
    End Sub

    ''' <summary>技能字典（body.skills）。</summary>
    Public Function SkillDict() As Dictionary(Of String, Object)
        If Body Is Nothing OrElse Not Body.ContainsKey("skills") Then Return Nothing
        Return TryCast(Body("skills"), Dictionary(Of String, Object))
    End Function

    ''' <summary>改一项技能 / 经验。</summary>
    Public Sub SetSkill(key As String, value As Double)
        Dim sk As Dictionary(Of String, Object) = SkillDict()
        If sk Is Nothing Then Return
        sk(key) = value
        Dirty = True
        ChangeCount += 1
    End Sub

    ''' <summary>改某个肢体的字段。</summary>
    Public Sub SetLimb(index As Integer, key As String, value As Object)
        If index < 0 OrElse index >= Limbs.Count Then Return
        Limbs(index)(key) = value
        Dirty = True
        ChangeCount += 1
    End Sub

    ' ---------- 取值小工具 ----------

    Public Shared Function StrOf(d As Dictionary(Of String, Object), key As String) As String
        If d Is Nothing OrElse Not d.ContainsKey(key) OrElse d(key) Is Nothing Then Return ""
        Return Convert.ToString(d(key))
    End Function

    Public Shared Function DblOf(d As Dictionary(Of String, Object), key As String) As Double
        If d Is Nothing OrElse Not d.ContainsKey(key) OrElse d(key) Is Nothing Then Return 0
        Try
            Return Convert.ToDouble(d(key), Globalization.CultureInfo.InvariantCulture)
        Catch ex As Exception
            Return 0
        End Try
    End Function

    Public Shared Function IntOf(d As Dictionary(Of String, Object), key As String, def As Integer) As Integer
        If d Is Nothing OrElse Not d.ContainsKey(key) OrElse d(key) Is Nothing Then Return def
        Try
            Return Convert.ToInt32(d(key))
        Catch ex As Exception
            Return def
        End Try
    End Function

    Public Shared Sub SetStr(d As Dictionary(Of String, Object), key As String, value As String)
        d(key) = If(value, "")
    End Sub

    Public Shared Sub SetDbl(d As Dictionary(Of String, Object), key As String, value As Double)
        d(key) = value
    End Sub

    Public Shared Sub SetInt(d As Dictionary(Of String, Object), key As String, value As Integer)
        d(key) = value
    End Sub

    ''' <summary>深拷贝一件物品（走一次 JSON 往返，最省事也最可靠）。</summary>
    Public Shared Function CloneItem(d As Dictionary(Of String, Object)) As Dictionary(Of String, Object)
        Dim json As String = Ser.Serialize(d)
        Return CType(Ser.DeserializeObject(json), Dictionary(Of String, Object))
    End Function

    ''' <summary>这个 id 看起来是不是容器（游戏存档里没有显式标记，只能按名字猜）。</summary>
    Public Shared Function IsContainerItem(id As String) As Boolean
        ' 优先用从游戏资源里导出的能力表，表里没有才退回关键字
        Return ModItemCaps.IsContainer(id)
    End Function

    ''' <summary>某件容器“装着的”物品下标（格位或穿戴位相同的其它物品）。</summary>
    Public Function ContentsOf(index As Integer) As List(Of Integer)
        Dim res As New List(Of Integer)()
        If index < 0 OrElse index >= Items.Count Then Return res
        Dim box As Dictionary(Of String, Object) = Items(index)
        If Not IsContainerItem(StrOf(box, "id")) Then Return res
        Dim slot As Integer = IntOf(box, "slot", -1)
        Dim wear As String = StrOf(box, "wearSlot")
        For j As Integer = 0 To Items.Count - 1
            If j = index Then Continue For
            Dim other As Dictionary(Of String, Object) = Items(j)
            Dim oSlot As Integer = IntOf(other, "slot", -1)
            Dim oWear As String = StrOf(other, "wearSlot")
            If slot >= 0 Then
                If oSlot = slot AndAlso oWear.Length = 0 Then res.Add(j)
            ElseIf wear.Length > 0 Then
                If oWear.Equals(wear, StringComparison.OrdinalIgnoreCase) Then res.Add(j)
            End If
        Next
        Return res
    End Function

    ''' <summary>复制一件物品（容器连同里面的东西）。</summary>
    Public Function CopyAt(index As Integer) As List(Of Dictionary(Of String, Object))
        Dim res As New List(Of Dictionary(Of String, Object))()
        If index < 0 OrElse index >= Items.Count Then Return res
        res.Add(CloneItem(Items(index)))
        For Each j As Integer In ContentsOf(index)
            res.Add(CloneItem(Items(j)))
        Next
        Return res
    End Function

    ''' <summary>复制某件物品的组件（和 CopyAt 配套用）。</summary>
    Public Function CopyCompsAt(index As Integer) As List(Of Dictionary(Of String, Object))
        Dim res As New List(Of Dictionary(Of String, Object))()
        If index < 0 OrElse index >= Items.Count Then Return res
        res.Add(CloneComp(CompAt(index)))
        For Each j As Integer In ContentsOf(index)
            res.Add(CloneComp(CompAt(j)))
        Next
        Return res
    End Function

    Public Shared Function CloneComp(c As Dictionary(Of String, Object)) As Dictionary(Of String, Object)
        If c Is Nothing OrElse c.Count = 0 Then Return New Dictionary(Of String, Object)()
        Return CType(Ser.DeserializeObject(Ser.Serialize(c)), Dictionary(Of String, Object))
    End Function

    Public Function CompAt(index As Integer) As Dictionary(Of String, Object)
        If index < 0 OrElse index >= Comps.Count Then Return New Dictionary(Of String, Object)()
        Return Comps(index)
    End Function

    Private Shared Function CompFromPayload(src As List(Of Dictionary(Of String, Object)), i As Integer) As Dictionary(Of String, Object)
        If src Is Nothing OrElse i < 0 OrElse i >= src.Count Then Return New Dictionary(Of String, Object)()
        Return CloneComp(src(i))
    End Function

    Private Function NextFreeSlot() As Integer
        Dim mx As Integer = -1
        For Each it As Dictionary(Of String, Object) In Items
            Dim v As Integer = IntOf(it, "slot", -1)
            If v > mx Then mx = v
        Next
        Return mx + 1
    End Function

    ''' <summary>
    ''' 粘贴：payload 第一件是主体。
    ''' intoContainer=False：作为新的一格（容器）放到主格里 → 分配新的 slot；
    ''' intoContainer=True：塞进指定容器（沿用它的 slot / wearSlot）。
    ''' </summary>
    Public Function Paste(payload As List(Of Dictionary(Of String, Object)), targetIndex As Integer, intoContainer As Boolean, Optional payloadComps As List(Of Dictionary(Of String, Object)) = Nothing) As Integer
        If payload Is Nothing OrElse payload.Count = 0 Then Return 0
        Dim added As Integer = 0
        If intoContainer Then
            Dim box As Dictionary(Of String, Object) = Items(targetIndex)
            Dim slot As Integer = IntOf(box, "slot", -1)
            Dim wear As String = StrOf(box, "wearSlot")
            For Each p As Dictionary(Of String, Object) In payload
                Dim n As Dictionary(Of String, Object) = CloneItem(p)
                If slot >= 0 Then
                    SetInt(n, "slot", slot)
                    SetStr(n, "wearSlot", "")
                Else
                    SetInt(n, "slot", -1)
                    SetStr(n, "wearSlot", wear)
                End If
                Items.Add(n)
                Comps.Add(CompFromPayload(payloadComps, added))
                added += 1
            Next
        Else
            Dim isBox As Boolean = IsContainerItem(StrOf(payload(0), "id"))
            Dim newSlot As Integer = If(isBox, NextFreeSlot(), -1)
            For i As Integer = 0 To payload.Count - 1
                Dim n As Dictionary(Of String, Object) = CloneItem(payload(i))
                If isBox Then
                    ' 容器（连内容）一起落成一个新格子
                    SetInt(n, "slot", newSlot)
                    SetStr(n, "wearSlot", "")
                Else
                    ' 普通物品贴到主格：当作随身散件
                    SetInt(n, "slot", -1)
                    SetStr(n, "wearSlot", "")
                End If
                Items.Add(n)
                Comps.Add(CompFromPayload(payloadComps, added))
                added += 1
            Next
        End If
        Dirty = True
        ChangeCount += 1
        Return added
    End Function

    ''' <summary>添加一件新物品。</summary>
    Public Function AddItem(id As String, condition As Double, label As String, wearSlot As String, slot As Integer, Optional comp As Dictionary(Of String, Object) = Nothing) As Integer
        Dim n As New Dictionary(Of String, Object)()
        n("id") = id
        n("condition") = Math.Max(0, Math.Min(1, condition))
        n("slot") = slot
        n("wearSlot") = If(wearSlot, "")
        n("favourited") = False
        n("label") = If(label, "")
        n("swatch") = 0
        Items.Add(n)
        Comps.Add(CloneComp(comp))
        Dirty = True
        ChangeCount += 1
        Return Items.Count - 1
    End Function

    ''' <summary>改一件物品的可改字段。</summary>
    Public Sub ModifyItem(index As Integer, id As String, condition As Double, label As String, wearSlot As String, Optional comp As Dictionary(Of String, Object) = Nothing)
        If index < 0 OrElse index >= Items.Count Then Return
        Dim d As Dictionary(Of String, Object) = Items(index)
        If Not String.IsNullOrEmpty(id) Then SetStr(d, "id", id)
        SetDbl(d, "condition", Math.Max(0, Math.Min(1, condition)))
        SetStr(d, "label", If(label, ""))
        SetStr(d, "wearSlot", If(wearSlot, ""))
        While Comps.Count <= index
            Comps.Add(New Dictionary(Of String, Object)())
        End While
        Comps(index) = CloneComp(comp)
        Dirty = True
        ChangeCount += 1
    End Sub

    ''' <summary>删一件物品（连同容器内容可选）。</summary>
    Public Function DeleteAt(index As Integer, withContents As Boolean) As Integer
        If index < 0 OrElse index >= Items.Count Then Return 0
        Dim idxs As New List(Of Integer)()
        idxs.Add(index)
        If withContents Then idxs.AddRange(ContentsOf(index))
        idxs.Sort()
        Dim removed As Integer = 0
        For i As Integer = idxs.Count - 1 To 0 Step -1
            Items.RemoveAt(idxs(i))
            If idxs(i) < Comps.Count Then Comps.RemoveAt(idxs(i))
            removed += 1
        Next
        Dirty = True
        ChangeCount += 1
        Return removed
    End Function

    ''' <summary>写回存档：备份 → 原子替换 → 回读校验。</summary>
    Public Sub Save()
        If Root Is Nothing Then Throw New InvalidOperationException("没有打开任何存档。")
        ' 1) 备份
        Dim stamp As String = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")
        Dim bakDir As String = Path.Combine(ModBase.BackupDir(), "saveedit-" & stamp)
        Dim n As Integer = 1
        While Directory.Exists(bakDir)
            bakDir = Path.Combine(ModBase.BackupDir(), "saveedit-" & stamp & "_" & n)
            n += 1
        End While
        Directory.CreateDirectory(bakDir)
        Dim bak As String = Path.Combine(bakDir, Path.GetFileName(FilePath))
        ' overwrite:=False：备份写不进去就别写回，宁可失败也不丢原件
        File.Copy(FilePath, bak, False)
        LastBackup = bak

        ' 2) 组装 JSON
        Root("items") = Items.ToArray()
        While Comps.Count < Items.Count
            Comps.Add(New Dictionary(Of String, Object)())
        End While

        Root("itemComponents") = Comps.ToArray()
        If Body IsNot Nothing Then Root("body") = Body
        Root("limbs") = Limbs.ToArray()
        Root("runSettings") = RunSettings.ToArray()
        Root("bodyComponents") = BodyComponents
        Dim json As String = Ser.Serialize(Root)

        ' 3) 先写临时文件并自检
        Dim tmp As String = FilePath & ".edit.tmp"
        Dim bytes As Byte() = New UTF8Encoding(False).GetBytes(json)
        Using fs As New FileStream(tmp, FileMode.Create, FileAccess.Write)
            Using gz As New GZipStream(fs, CompressionMode.Compress, False)
                gz.Write(bytes, 0, bytes.Length)
            End Using
        End Using
        Try
            Dim check As Object = Ser.DeserializeObject(ModSaveMeta.ReadSvText(tmp))
            Dim croot As Dictionary(Of String, Object) = TryCast(check, Dictionary(Of String, Object))
            If croot Is Nothing Then Throw New InvalidDataException("写出的存档无法解析")
            Dim carr As Object() = TryCast(croot("items"), Object())
            If carr Is Nothing OrElse carr.Length <> Items.Count Then
                Throw New InvalidDataException("回读的物品数量对不上")
            End If
            Dim ccomp As Object() = TryCast(croot("itemComponents"), Object())
            If ccomp Is Nothing OrElse ccomp.Length < Items.Count Then
                Throw New InvalidDataException("回读的组件数量少于物品数量")
            End If
            Dim cl As Object() = TryCast(croot("limbs"), Object())
            If cl Is Nothing OrElse cl.Length <> Limbs.Count Then
                Throw New InvalidDataException("回读的肢体数量对不上")
            End If
        Catch ex As Exception
            Try : File.Delete(tmp) : Catch : End Try
            Throw New InvalidDataException("写出的存档没通过自检，已放弃写入（原文件未动）：" & ex.Message)
        End Try

        ' 4) 原子替换（同名替换失败就退回复制）
        Try
            File.Replace(tmp, FilePath, Nothing, True)
        Catch ex As Exception
            Try
                File.Copy(tmp, FilePath, True)
            Catch ex2 As Exception
                Throw New IOException("写回失败，原文件可能未被修改：" & ex2.Message)
            End Try
        End Try
        Try : File.Delete(tmp) : Catch : End Try
        Dirty = False
        ModBase.LogInfo("存档已修改并写回：" & FilePath & "（备份 " & bak & "）")
    End Sub
End Class
