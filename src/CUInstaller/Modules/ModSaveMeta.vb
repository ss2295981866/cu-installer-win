Imports System.IO
Imports System.IO.Compression
Imports System.Text
Imports System.Web.Script.Serialization

''' <summary>一个肢体/部位的状态（存档里 limbs 数组的一项，按顺序，没有名字）。</summary>
Public Class LimbInfo
    Public Property Index As Integer = 0
    Public Property SkinHealth As Double = 100
    Public Property MuscleHealth As Double = 100
    Public Property Pain As Double = 0
    Public Property Bleed As Double = 0
    Public Property InfectionAmount As Double = 0
    Public Property Broken As Boolean = False
    Public Property Dislocated As Boolean = False
    Public Property Splinted As Boolean = False
    Public Property Infected As Boolean = False
    Public Property Dismembered As Boolean = False
    Public Property HasProsthetic As Boolean = False
    Public Property Shrapnel As Integer = 0
    Public Property BlockedBleeding As Boolean = False

    ''' <summary>这个部位最严重的问题（给 UI 上色/写文案用）。</summary>
    Public Function WorstIssue() As String
        If Dismembered Then Return "已截肢"
        If Broken Then Return "骨折"
        If Dislocated Then Return "脱臼"
        If Infected Then Return "感染"
        If Bleed > 0 Then Return "出血"
        If Shrapnel > 0 Then Return "弹片"
        Return ""
    End Function

    ''' <summary>0=健康 1=轻 2=中 3=重，用于配色。</summary>
    Public Function Severity() As Integer
        If Dismembered OrElse Broken OrElse Infected OrElse Bleed >= 1 Then Return 3
        If Dislocated OrElse Bleed > 0 OrElse Shrapnel > 0 OrElse InfectionAmount > 0 Then Return 2
        If Pain >= 1 OrElse SkinHealth < 90 OrElse MuscleHealth < 90 Then Return 1
        Return 0
    End Function
End Class

''' <summary>存档里的一件物品。</summary>
Public Class ItemInfo
    Public Property Id As String = ""
    Public Property Condition As Double = 1
    Public Property Slot As Integer = -1
    Public Property WearSlot As String = ""
    Public Property Favourited As Boolean = False
    Public Property Label As String = ""
    Public ReadOnly Property Worn As Boolean
        Get
            Return WearSlot.Length > 0
        End Get
    End Property
End Class

''' <summary>一个存档文件的元信息（大多来自 .sv.meta / save.sv.json，不需要解存档本体）。</summary>
Public Class SaveSlotInfo
    Public Property FilePath As String = ""
    Public Property FileName As String = ""
    ''' <summary>save / slot_1 / autosave</summary>
    Public Property Kind As String = "slot"
    Public Property SizeBytes As Long = 0
    Public Property LastWrite As DateTime = DateTime.MinValue
    Public Property HasMeta As Boolean = False
    Public Property ParseError As String = ""

    ' ---- .sv.meta ----
    Public Property LocationName As String = ""
    Public Property SeedInput As String = ""
    Public Property SeedValue As Long = 0
    Public Property BiomeIndex As Integer = -1
    Public Property MetaTimestamp As String = ""
    Public Property IgtSeconds As Double = 0
    Public Property RtaSeconds As Double = 0
    Public Property PosX As Double = 0
    Public Property PosY As Double = 0
    Public Property SaveKind As String = ""
    Public Property Multiplayer As Boolean = False

    ' ---- save.sv.json ----
    Public Property Nickname As String = ""
    Public Property Pinned As Boolean = False
    Public Property AutoSave As Boolean = False
    Public Property LastPlayedUnixMs As Long = 0
    Public Property WorldEngine As String = ""

    ' ---- .sv 本体（解压后解析）----
    Public Property Parsed As Boolean = False
    Public Property Cheated As Boolean = False
    Public Property MercRun As Boolean = False
    Public Property RunTime As Double = 0
    Public Property TotalTraveled As Double = 0
    Public Property Height As Double = 0
    Public Property Age As Double = 0
    Public Property Body As New Dictionary(Of String, Double)(StringComparer.OrdinalIgnoreCase)
    Public Property BodyFlags As New Dictionary(Of String, Boolean)(StringComparer.OrdinalIgnoreCase)
    Public Property Limbs As New List(Of LimbInfo)()
    Public Property Items As New List(Of ItemInfo)()
    Public Property ItemCount As Integer = 0
    Public Property WornCount As Integer = 0
    Public Property ItemAvgCondition As Double = 0
    Public Property ItemLowCount As Integer = 0
    Public Property Skills As New Dictionary(Of String, Double)(StringComparer.OrdinalIgnoreCase)
    Public Property RunSettings As New Dictionary(Of String, Object)(StringComparer.OrdinalIgnoreCase)

    Public Function DisplayName() As String
        If Nickname IsNot Nothing AndAlso Nickname.Trim().Length > 0 Then Return Nickname.Trim()
        If Kind.Equals("autosave", StringComparison.OrdinalIgnoreCase) Then Return "自动存档"
        If Kind.Equals("save", StringComparison.OrdinalIgnoreCase) Then Return "当前存档"
        ' 1.1.0 起游戏用 <GUID>.sv 做多存档位（没有 .meta/.json 伴随文件）
        If Kind.Length = 36 AndAlso Kind.Chars(8) = "-"c AndAlso Kind.Chars(13) = "-"c Then
            Return "存档 " & LastWrite.ToString("MM-dd HH:mm:ss")
        End If
        Return FileName
    End Function
End Class

''' <summary>
''' 读存档元信息。全部容错：任何字段读不到就是空/0，绝不让解析失败挡住界面。
''' </summary>
Public Module ModSaveMeta

    Private ReadOnly Ser As New JavaScriptSerializer()

    ''' <summary>存档根目录（Unity 的 persistantDataPath）。多个候选，命中即用。</summary>
    Public Function SaveRoot() As String
        ' 测试用：设置 CUINSTALLER_SAVE_DIR 指向一份拷贝，就不用碰真实存档
        Try
            Dim ov As String = Environment.GetEnvironmentVariable("CUINSTALLER_SAVE_DIR")
            If Not String.IsNullOrEmpty(ov) AndAlso Directory.Exists(ov) Then Return ov
        Catch ex As Exception
        End Try
        Dim up As String = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        Dim cands As New List(Of String)()
        cands.Add(Path.Combine(up, "AppData", "LocalLow", "Orsoniks", "CasualtiesUnknown"))
        cands.Add(Path.Combine(up, "AppData", "LocalLow", "Orsoniks", "Casualties Unknown"))
        For Each c As String In cands
            If Directory.Exists(c) Then Return c
        Next
        Return cands(0)
    End Function

    Public Function Scan() As List(Of SaveSlotInfo)
        Dim list As New List(Of SaveSlotInfo)()
        Dim root As String = SaveRoot()
        If Not Directory.Exists(root) Then Return list
        Try
            For Each f As String In Directory.GetFiles(root, "*.sv")
                Try
                    Dim info As New SaveSlotInfo()
                    info.FilePath = f
                    info.FileName = Path.GetFileName(f)
                    info.Kind = Path.GetFileNameWithoutExtension(f)
                    Dim fi As New FileInfo(f)
                    info.SizeBytes = fi.Length
                    info.LastWrite = fi.LastWriteTime
                    ReadMetaInto(info)
                    ReadSidecarInto(info)
                    ReadBodyInto(info)
                    list.Add(info)
                Catch ex As Exception
                    ModBase.LogWarn("解析存档失败：" & Path.GetFileName(f) & " — " & ex.Message)
                End Try
            Next
        Catch ex As Exception
            ModBase.LogWarn("扫描存档失败：" & ex.Message)
        End Try
        list.Sort(Function(a, b) As Integer
                      ' 当前档排最前，然后按修改时间倒序
                      If a.Kind.Equals("save", StringComparison.OrdinalIgnoreCase) <> b.Kind.Equals("save", StringComparison.OrdinalIgnoreCase) Then
                          Return If(a.Kind.Equals("save", StringComparison.OrdinalIgnoreCase), -1, 1)
                      End If
                      Return b.LastWrite.CompareTo(a.LastWrite)
                  End Function)
        Return list
    End Function

    Private Function ReadJson(path As String) As Dictionary(Of String, Object)
        Try
            If Not File.Exists(path) Then Return Nothing
            Dim txt As String = File.ReadAllText(path, Encoding.UTF8)
            If txt.Trim().Length = 0 Then Return Nothing
            Dim obj As Object = Ser.DeserializeObject(txt)
            Return TryCast(obj, Dictionary(Of String, Object))
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    Private Function Str(d As Dictionary(Of String, Object), key As String) As String
        If d Is Nothing OrElse Not d.ContainsKey(key) Then Return ""
        Dim v As Object = d(key)
        If v Is Nothing Then Return ""
        Return Convert.ToString(v)
    End Function

    Private Function Dbl(d As Dictionary(Of String, Object), key As String) As Double
        If d Is Nothing OrElse Not d.ContainsKey(key) Then Return 0
        Try
            Return Convert.ToDouble(d(key), Globalization.CultureInfo.InvariantCulture)
        Catch ex As Exception
            Return 0
        End Try
    End Function

    Private Function Lng(d As Dictionary(Of String, Object), key As String) As Long
        If d Is Nothing OrElse Not d.ContainsKey(key) Then Return 0
        Try
            Return Convert.ToInt64(d(key))
        Catch ex As Exception
            Return 0
        End Try
    End Function

    Private Function Bool_(d As Dictionary(Of String, Object), key As String) As Boolean
        If d Is Nothing OrElse Not d.ContainsKey(key) Then Return False
        Try
            Return Convert.ToBoolean(d(key))
        Catch ex As Exception
            Return False
        End Try
    End Function

    Private Sub ReadMetaInto(info As SaveSlotInfo)
        Dim metaPath As String = info.FilePath & ".meta"
        If Not File.Exists(metaPath) Then Return
        info.HasMeta = True
        Dim m As Dictionary(Of String, Object) = ReadJson(metaPath)
        If m Is Nothing Then Return
        info.LocationName = Str(m, "LocationName")
        info.SeedInput = Str(m, "SeedInput")
        info.SeedValue = Lng(m, "SeedValue")
        Try
            info.BiomeIndex = Convert.ToInt32(Dbl(m, "BiomeIndex"))
        Catch ex As Exception
        End Try
        info.MetaTimestamp = Str(m, "Timestamp")
        info.IgtSeconds = Dbl(m, "IGTSeconds")
        info.RtaSeconds = Dbl(m, "RTASeconds")
        info.SaveKind = Str(m, "SaveKind")
        info.Multiplayer = Bool_(m, "SavedDuringMultiplayer") OrElse info.SaveKind.Equals("Multiplayer", StringComparison.OrdinalIgnoreCase)
        Dim pos As Object = Nothing
        If m.ContainsKey("PlayerPosition") Then pos = m("PlayerPosition")
        Dim pd As Dictionary(Of String, Object) = TryCast(pos, Dictionary(Of String, Object))
        If pd IsNot Nothing Then
            info.PosX = Dbl(pd, "x")
            info.PosY = Dbl(pd, "y")
        End If
    End Sub

    Private Sub ReadSidecarInto(info As SaveSlotInfo)
        Dim sidePath As String = info.FilePath & ".json"
        If Not File.Exists(sidePath) Then Return
        Dim s As Dictionary(Of String, Object) = ReadJson(sidePath)
        If s Is Nothing Then Return
        info.Nickname = Str(s, "nickname")
        info.Pinned = Bool_(s, "pinned")
        info.AutoSave = Bool_(s, "isAuto")
        info.LastPlayedUnixMs = Lng(s, "lastPlayedAtUnixMs")
        info.WorldEngine = Str(s, "worldEngine")
    End Sub

    ''' <summary>解压 .sv 并抽取少量字段（失败只记 ParseError，不影响元信息）。</summary>
    Private Sub ReadBodyInto(info As SaveSlotInfo)
        Try
            Dim txt As String = ReadSvText(info.FilePath)
            If txt Is Nothing OrElse txt.Length = 0 Then
                info.ParseError = "空文件"
                Return
            End If
            Dim o As Object = Ser.DeserializeObject(txt)
            Dim root As Dictionary(Of String, Object) = TryCast(o, Dictionary(Of String, Object))
            If root Is Nothing Then
                info.ParseError = "不是 JSON 对象"
                Return
            End If
            info.Parsed = True
            ' 没有 .meta 的档（save.sv）就用本体数据兜底
            If info.BiomeIndex < 0 Then
                Try
                    info.BiomeIndex = Convert.ToInt32(Dbl(root, "biome"))
                Catch ex As Exception
                End Try
            End If
            info.Cheated = Bool_(root, "cheatedSave")
            info.MercRun = Bool_(root, "isMercRun")
            info.RunTime = Dbl(root, "runTime")
            If info.IgtSeconds <= 0 AndAlso info.RunTime > 0 Then info.IgtSeconds = info.RunTime
            info.TotalTraveled = Dbl(root, "totalTraveled")
            info.Height = Dbl(root, "cHeight")
            info.Age = Dbl(root, "cAge")
            Dim bodyObj As Object = Nothing
            If root.ContainsKey("body") Then bodyObj = root("body")
            Dim body As Dictionary(Of String, Object) = TryCast(bodyObj, Dictionary(Of String, Object))
            If body IsNot Nothing Then
                For Each kv As KeyValuePair(Of String, Object) In body
                    Try
                        info.Body(kv.Key) = Convert.ToDouble(kv.Value, Globalization.CultureInfo.InvariantCulture)
                    Catch ex As Exception
                    End Try
                Next
            End If
            Dim rsObj As Object = Nothing
            If root.ContainsKey("runSettings") Then rsObj = root("runSettings")
            ' 真实存档里是数组 [{Item1:键, Item2:值}]；也兼容字典写法
            Dim rsA As Object() = TryCast(rsObj, Object())
            If rsA IsNot Nothing Then
                For Each ro As Object In rsA
                    Dim rd As Dictionary(Of String, Object) = TryCast(ro, Dictionary(Of String, Object))
                    If rd Is Nothing Then Continue For
                    Dim k As String = ""
                    If rd.ContainsKey("Item1") Then k = Convert.ToString(rd("Item1"))
                    If k.Length = 0 Then Continue For
                    Dim v As Object = Nothing
                    If rd.ContainsKey("Item2") Then v = rd("Item2")
                    info.RunSettings(k) = v
                Next
            Else
                Dim rs As Dictionary(Of String, Object) = TryCast(rsObj, Dictionary(Of String, Object))
                If rs IsNot Nothing Then
                    For Each kv As KeyValuePair(Of String, Object) In rs
                        info.RunSettings(kv.Key) = kv.Value
                    Next
                End If
            End If

            ' 身体布尔标记（眼睛没了、血液不凝之类）
            If body Is Nothing Then Exit Sub
            For Each kv As KeyValuePair(Of String, Object) In body
                If TypeOf kv.Value Is Boolean Then
                    info.BodyFlags(kv.Key) = CBool(kv.Value)
                End If
            Next

            ' 技能（嵌套字典）
            If body.ContainsKey("skills") Then
                Dim sk As Dictionary(Of String, Object) = TryCast(body("skills"), Dictionary(Of String, Object))
                If sk IsNot Nothing Then
                    For Each kv As KeyValuePair(Of String, Object) In sk
                        Try
                            info.Skills(kv.Key) = Convert.ToDouble(kv.Value, Globalization.CultureInfo.InvariantCulture)
                        Catch ex As Exception
                        End Try
                    Next
                End If
            End If

            ' 肢体
            Dim limbsObj As Object = Nothing
            If root.ContainsKey("limbs") Then limbsObj = root("limbs")
            Dim limbsArr As Object() = TryCast(limbsObj, Object())
            If limbsArr IsNot Nothing Then
                For i As Integer = 0 To limbsArr.Length - 1
                    Dim ld As Dictionary(Of String, Object) = TryCast(limbsArr(i), Dictionary(Of String, Object))
                    If ld Is Nothing Then Continue For
                    Dim lb As New LimbInfo()
                    lb.Index = i
                    lb.SkinHealth = Dbl(ld, "skinHealth")
                    lb.MuscleHealth = Dbl(ld, "muscleHealth")
                    lb.Pain = Dbl(ld, "pain")
                    lb.Bleed = Dbl(ld, "bleedAmount")
                    lb.InfectionAmount = Dbl(ld, "infectionAmount")
                    lb.Broken = Bool_(ld, "broken")
                    lb.Dislocated = Bool_(ld, "dislocated")
                    lb.Splinted = Bool_(ld, "splinted")
                    lb.Infected = Bool_(ld, "infected")
                    lb.Dismembered = Bool_(ld, "dismembered")
                    lb.BlockedBleeding = Bool_(ld, "blockedBleeding")
                    Try
                        lb.Shrapnel = Convert.ToInt32(Dbl(ld, "shrapnel"))
                    Catch ex As Exception
                    End Try
                    Dim pi As Object = Nothing
                    If ld.ContainsKey("prostheticInfo") Then pi = ld("prostheticInfo")
                    Dim pid As Dictionary(Of String, Object) = TryCast(pi, Dictionary(Of String, Object))
                    If pid IsNot Nothing Then lb.HasProsthetic = Bool_(pid, "hasProsthetic")
                    info.Limbs.Add(lb)
                Next
            End If

            ' 物品概览
            Dim itemsObj As Object = Nothing
            If root.ContainsKey("items") Then itemsObj = root("items")
            Dim itemsArr As Object() = TryCast(itemsObj, Object())
            If itemsArr IsNot Nothing Then
                info.ItemCount = itemsArr.Length
                Dim sumCond As Double = 0
                Dim nCond As Integer = 0
                For Each it As Object In itemsArr
                    Dim idd As Dictionary(Of String, Object) = TryCast(it, Dictionary(Of String, Object))
                    If idd Is Nothing Then Continue For
                    Dim wear As String = Str(idd, "wearSlot")
                    If wear.Length > 0 Then info.WornCount += 1
                    Dim one As New ItemInfo()
                    one.Id = Str(idd, "id")
                    one.WearSlot = wear
                    one.Label = Str(idd, "label")
                    one.Favourited = Bool_(idd, "favourited")
                    ' 缺 slot 字段时按 -1（随身）处理，与编辑视图一致，避免被并进「格位 0」
            If idd.ContainsKey("slot") AndAlso idd("slot") IsNot Nothing Then
                Try
                    one.Slot = Convert.ToInt32(idd("slot"))
                Catch ex As Exception
                    one.Slot = -1
                End Try
            Else
                one.Slot = -1
            End If
                    If idd.ContainsKey("condition") Then
                        Try
                            one.Condition = Convert.ToDouble(idd("condition"), Globalization.CultureInfo.InvariantCulture)
                        Catch ex As Exception
                        End Try
                    End If
                    If one.Id.Length > 0 Then info.Items.Add(one)
                    If idd.ContainsKey("condition") Then
                        Try
                            Dim c As Double = Convert.ToDouble(idd("condition"), Globalization.CultureInfo.InvariantCulture)
                            sumCond += c
                            nCond += 1
                            If c < 0.5 Then info.ItemLowCount += 1
                        Catch ex As Exception
                        End Try
                    End If
                Next
                If nCond > 0 Then info.ItemAvgCondition = sumCond / nCond
            End If
        Catch ex As Exception
            info.ParseError = ex.Message
        End Try
    End Sub

    ''' <summary>把 .sv（gzip）读成文本；不是 gzip 时就当纯文本。</summary>
    Public Function ReadSvText(path As String) As String
        Using fs As New FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            Using ms As New MemoryStream()
                fs.CopyTo(ms)
                Dim bytes As Byte() = ms.ToArray()
                If bytes.Length >= 2 AndAlso bytes(0) = &H1F AndAlso bytes(1) = &H8B Then
                    Using gz As New GZipStream(New MemoryStream(bytes), CompressionMode.Decompress)
                        Using sr As New StreamReader(gz, Encoding.UTF8)
                            Return sr.ReadToEnd()
                        End Using
                    End Using
                End If
                Return Encoding.UTF8.GetString(bytes)
            End Using
        End Using
    End Function

    ''' <summary>把文本写成 gzip 的 .sv（先写临时文件再替换，避免写坏原档）。</summary>
    Public Sub WriteSvText(path As String, text As String)
        Dim tmp As String = path & ".tmp"
        Using fs As New FileStream(tmp, FileMode.Create, FileAccess.Write)
            Using gz As New GZipStream(fs, CompressionMode.Compress, False)
                Dim bytes As Byte() = New UTF8Encoding(False).GetBytes(text)
                gz.Write(bytes, 0, bytes.Length)
            End Using
        End Using
        If File.Exists(path) Then
            Try
                File.Replace(tmp, path, Nothing)
            Catch ex As Exception
                File.Copy(tmp, path, True)
                Try : File.Delete(tmp) : Catch : End Try
            End Try
        Else
            File.Move(tmp, path)
        End If
    End Sub

    ''' <summary>时长显示：1:23:45</summary>
    Public Function HumanDuration(seconds As Double) As String
        If seconds <= 0 Then Return "—"
        Dim t As TimeSpan = TimeSpan.FromSeconds(seconds)
        If t.TotalHours >= 1 Then Return CInt(Math.Floor(t.TotalHours)).ToString() & ":" & t.Minutes.ToString("00") & ":" & t.Seconds.ToString("00")
        Return t.Minutes.ToString() & ":" & t.Seconds.ToString("00")
    End Function
End Module
