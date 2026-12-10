import UnityPy, os, json, sys
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
FILES = ["resources.assets", "sharedassets0.assets", "sharedassets1.assets", "globalgamemanagers.assets"]
targets = {"manualdefibrillator", "saline", "trashbag", "lantern", "icetea"}
for fn in FILES:
    p = os.path.join(GAME, fn)
    if not os.path.exists(p):
        continue
    env = UnityPy.load(p)
    n = 0
    for obj in env.objects:
        if obj.type.name != "GameObject":
            continue
        try:
            d = obj.read()
            if d.m_Name not in targets:
                continue
            n += 1
            comps = []
            for pair in d.m_Component:
                try:
                    comp = pair.component
                    co = comp.read()
                    tn = getattr(co, "m_Script", None)
                    if tn is not None:
                        try:
                            comps.append(tn.read().m_ClassName)
                        except Exception:
                            comps.append("script?")
                    else:
                        comps.append(type(co).__name__)
                except Exception as e:
                    comps.append("err")
            print(fn, d.m_Name, "->", comps)
        except Exception:
            pass
    print(fn, "matched", n)
