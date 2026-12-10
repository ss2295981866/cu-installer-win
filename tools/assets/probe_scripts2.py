import UnityPy, os
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
FILES = ["resources.assets", "sharedassets0.assets", "sharedassets1.assets", "globalgamemanagers.assets", "level0", "level1"]
for fn in FILES:
    p = os.path.join(GAME, fn)
    if not os.path.exists(p):
        continue
    try:
        env = UnityPy.load(p)
    except Exception as e:
        print(fn, "load fail", e)
        continue
    ms = sum(1 for o in env.objects if o.type.name == "MonoScript")
    print(fn, "scripts:", ms, "objects:", len(env.objects))
# 查一个 MonoBehaviour 的 m_Script 指向
env = UnityPy.load(os.path.join(GAME, "resources.assets"))
for obj in env.objects:
    if obj.type.name != "GameObject":
        continue
    d = obj.read()
    if d.m_Name != "icetea":
        continue
    for pair in d.m_Component:
        pptr = pair.component
        try:
            co = pptr.read()
        except Exception:
            continue
        sp = getattr(co, "m_Script", None)
        if sp is not None:
            print("script ref file_id", getattr(sp, "file_id", None), "path_id", getattr(sp, "path_id", None))
    break
