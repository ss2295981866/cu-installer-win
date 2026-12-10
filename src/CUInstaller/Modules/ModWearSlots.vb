Imports System.Collections.Generic

''' <summary>穿戴位：存档里 wearSlot 的取值与中文名（游戏实际出现过 back / hands / thighback / neck 等）。</summary>
Public Module ModWearSlots

    ''' <summary>顺序即下拉顺序：id, 中文名。</summary>
    Public ReadOnly Items As Object()() = New Object()() {
        New Object() {"back", "背部"},
        New Object() {"hands", "双手"},
        New Object() {"thighback", "大腿后"},
        New Object() {"neck", "颈部"},
        New Object() {"head", "头部"},
        New Object() {"torso", "躯干"},
        New Object() {"shoulder", "肩部"},
        New Object() {"hand", "手部"},
        New Object() {"thigh", "大腿"},
        New Object() {"waist", "腰部"},
        New Object() {"feet", "脚部"}
    }

    Public Function Name(id As String) As String
        If String.IsNullOrEmpty(id) Then Return ""
        For Each it As Object() In Items
            If String.Equals(CStr(it(0)), id, StringComparison.OrdinalIgnoreCase) Then Return CStr(it(1))
        Next
        Return id
    End Function

    Public Function Known(id As String) As Boolean
        If String.IsNullOrEmpty(id) Then Return False
        For Each it As Object() In Items
            If String.Equals(CStr(it(0)), id, StringComparison.OrdinalIgnoreCase) Then Return True
        Next
        Return False
    End Function
End Module
