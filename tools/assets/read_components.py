import UnityPy, os, json, struct
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
ggm = UnityPy.load(os.path.join(GAME, "globalgamemanagers.assets"))
scripts = {}
for obj in ggm.objects:
    if obj.type.name == "MonoScript":
        try:
            d = obj.read()
            scripts[obj.path_id] = getattr(d, "m_ClassName", "") or ""
        except Exception:
            pass
print("scripts:", len(scripts))
print("sample:", list(scripts.items())[:3])
res = UnityPy.load(os.path.join(GAME, "resources.assets"))
targets = {"saline", "manualdefibrillator", "trashbag", "lantern", "icetea", "dogfood"}
def script_of_mono(obj):
    raw = obj.get_raw_data()
    # PPtr 结构：SInt32 fileID + 4 字节对齐 + SInt64 pathID；m_Script 是第二个 PPtr
    for base in (16, 24):
        if len(raw) >= base + 12:
            fid, pid = struct.unpack_from("<iq", raw, base)
            if pid in scripts:
                return scripts[pid]
    return None
for obj in res.objects:
    if obj.type.name != "GameObject":
        continue
    try:
        d = obj.read()
    except Exception:
        continue
    if d.m_Name not in targets:
        continue
    comps = []
    for pair in d.m_Component:
        c = pair.component
        try:
            co = c.read()
        except Exception:
            co = None
        if co is None:
            nm = script_of_mono(c)
            comps.append(nm or "?")
        else:
            comps.append(type(co).__name__)
    print(d.m_Name, "->", comps)
