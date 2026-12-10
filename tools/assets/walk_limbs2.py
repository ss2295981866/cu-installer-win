import UnityPy, os
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
env = UnityPy.load(os.path.join(GAME, "level1"))
gos = {}
for obj in env.objects:
    if obj.type.name == "GameObject":
        try:
            gos[obj.path_id] = obj.read()
        except Exception:
            pass

def comps(go):
    out = []
    for pair in go.m_Component:
        try:
            out.append(pair.component.read())
        except Exception:
            out.append(None)
    return out

def transform_of(go):
    for c in comps(go):
        if c is not None and type(c).__name__ in ("Transform", "RectTransform"):
            return c
    return None

target = None
for pid, go in gos.items():
    if (go.m_Name or "") == "Limbs":
        target = (pid, go)
        break
tr = transform_of(target[1])
order = []
for ch in (tr.m_Children or []):
    try:
        ctr = ch.read()
        cgo = ctr.m_GameObject.read()
        order.append(cgo.m_Name)
    except Exception as e:
        order.append("?")
print("children", len(order))
for i, n in enumerate(order):
    print(" ", i + 1, n)
