import UnityPy, os, traceback
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
env = UnityPy.load(os.path.join(GAME, "resources.assets"))
scripts = {}
for obj in env.objects:
    if obj.type.name == "MonoScript":
        try:
            d = obj.read()
            scripts[obj.path_id] = d.m_ClassName
        except Exception:
            pass
print("monoscripts", len(scripts))
for obj in env.objects:
    if obj.type.name != "GameObject":
        continue
    try:
        d = obj.read()
        if d.m_Name != "icetea":
            continue
        for pair in d.m_Component:
            pptr = pair.component
            try:
                co = pptr.read()
            except Exception as e:
                print("  read fail", type(e).__name__, e)
                continue
            sp = getattr(co, "m_Script", None)
            if sp is None:
                print("  ", type(co).__name__)
                continue
            print("  script path_id", getattr(sp, "path_id", None), "->", scripts.get(getattr(sp, "path_id", -1), "?"))
    except Exception:
        traceback.print_exc()
