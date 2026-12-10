import UnityPy, os, struct
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
ggm = UnityPy.load(os.path.join(GAME, "globalgamemanagers.assets"))
scripts = {}
for obj in ggm.objects:
    if obj.type.name == "MonoScript":
        try:
            scripts[obj.path_id] = obj.read().m_ClassName or ""
        except Exception:
            pass
res = UnityPy.load(os.path.join(GAME, "resources.assets"))

# 1) 每个 MonoBehaviour 的 path_id -> 脚本类名
mono_class = {}
for obj in res.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    try:
        raw = obj.get_raw_data()
    except Exception:
        continue
    cls = None
    for base in (16, 24):
        if len(raw) >= base + 12:
            fid, pid = struct.unpack_from("<iq", raw, base)
            if pid in scripts:
                cls = scripts[pid]
                break
    if cls:
        mono_class[obj.path_id] = cls
print("monobehaviours resolved:", len(mono_class))
from collections import Counter
print(Counter(mono_class.values()).most_common(8))

# 2) GameObject -> 组件列表
targets = {"saline", "manualdefibrillator", "trashbag", "lantern", "icetea", "dogfood", "autopump"}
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
        pid = pair.component.path_id
        comps.append(mono_class.get(pid, "builtin"))
    print(d.m_Name, "->", comps)
