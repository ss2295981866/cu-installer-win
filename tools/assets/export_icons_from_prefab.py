import UnityPy, os, struct
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
OUT = r"E:\zuao\ai目录\cu-installer-windows\_assets\itemicons_prefab"
os.makedirs(OUT, exist_ok=True)
ggm = UnityPy.load(os.path.join(GAME, "globalgamemanagers.assets"))
scripts = {}
for obj in ggm.objects:
    if obj.type.name == "MonoScript":
        try:
            scripts[obj.path_id] = obj.read().m_ClassName or ""
        except Exception:
            pass
res = UnityPy.load(os.path.join(GAME, "resources.assets"))
mono_class = {}
for obj in res.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    try:
        raw = obj.get_raw_data()
    except Exception:
        continue
    for base in (16, 24):
        if len(raw) >= base + 12:
            fid, pid = struct.unpack_from("<iq", raw, base)
            if pid in scripts:
                mono_class[obj.path_id] = scripts[pid]
                break

ok = 0
fail = []
for obj in res.objects:
    if obj.type.name != "GameObject":
        continue
    try:
        go = obj.read()
    except Exception:
        continue
    name = (go.m_Name or "").strip()
    if not name:
        continue
    classes = []
    for pair in go.m_Component:
        classes.append(mono_class.get(pair.component.path_id, ""))
    if "Item" not in classes:
        continue
    sid = name.lower()
    path = os.path.join(OUT, sid + ".png")
    if os.path.exists(path):
        continue
    # 找 SpriteRenderer 引用的精灵
    got = False
    for pair in go.m_Component:
        try:
            comp = pair.component.read()
        except Exception:
            continue
        if type(comp).__name__ != "SpriteRenderer":
            continue
        try:
            sp = comp.m_Sprite
            sprite = sp.read()
            img = sprite.image
            if img is None:
                continue
            img.save(path)
            got = True
            break
        except Exception as e:
            continue
    if got:
        ok += 1
    else:
        fail.append(sid)
print("prefab icons:", ok, "fail:", len(fail))
print("fail sample:", fail[:15])
