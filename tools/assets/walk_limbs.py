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
print("gameobjects", len(gos))

def transform_of(go):
    for pair in go.m_Component:
        try:
            c = pair.component.read()
        except Exception:
            continue
        if type(c).__name__ == "Transform" or type(c).__name__ == "RectTransform":
            return c
    return None

def name_of(pid):
    go = gos.get(pid)
    return go.m_Name if go else None

target = None
for pid, go in gos.items():
    if (go.m_Name or "") == "Limbs":
        target = (pid, go)
        break
print("Limbs found:", target is not None)
if target:
    tr = transform_of(target[1])
    def walk(t, depth=0):
        for ch in (t.m_Children or []):
            cpid = ch.path_id if hasattr(ch, "path_id") else None
            nm = name_of(cpid)
            print("  " * depth + "- " + str(nm))
            try:
                cgo = gos.get(cpid)
                if cgo is not None:
                    ctr = transform_of(cgo)
                    if ctr is not None:
                        walk(ctr, depth + 1)
            except Exception:
                pass
    walk(tr)
