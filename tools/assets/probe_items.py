import UnityPy, os, json
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
env = UnityPy.load(os.path.join(GAME, "resources.assets"))
want = {"lantern", "saline", "manualdefibrillator", "trashbag", "icetea", "dogfood"}
found = []
for obj in env.objects:
    if obj.type.name not in ("MonoBehaviour", "ScriptableObject"):
        continue
    try:
        d = obj.read()
        name = getattr(d, "m_Name", "")
        if name in want:
            attrs = [a for a in dir(d) if not a.startswith("_")]
            found.append((obj.type.name, name, attrs[:40]))
    except Exception:
        pass
print("found", len(found))
for t, n, a in found[:6]:
    print(t, n)
    print("   ", a)
