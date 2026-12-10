import UnityPy, os, sys
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
res = os.path.join(GAME, "resources.assets")
ggm = os.path.join(GAME, "globalgamemanagers.assets")
env = UnityPy.load(res, ggm)
scripts = {}
for obj in env.objects:
    if obj.type.name == "MonoScript":
        try:
            scripts[obj.path_id] = obj.read().m_ClassName
        except Exception:
            pass
print("scripts", len(scripts))
hits = {}
for obj in env.objects:
    if obj.type.name != "GameObject":
        continue
    try:
        d = obj.read()
    except Exception:
        continue
    name = d.m_Name
    if not name or not name.islower():
        continue
    comps = []
    ok = True
    for pair in d.m_Component:
        pptr = pair.component
        try:
            co = pptr.read()
        except Exception:
            ok = False
            continue
        sp = getattr(co, "m_Script", None)
        if sp is None:
            continue
        pid = getattr(sp, "path_id", -1)
        comps.append(scripts.get(pid, "?"))
    if comps:
        hits[name] = comps
print("gameobjects with scripts:", len(hits))
for k in list(hits)[:10]:
    print("  ", k, hits[k][:6])
import json
json.dump(hits, open(os.path.join(os.environ["TEMP"], "cu_prefab_comps.json"), "w", encoding="utf-8"), ensure_ascii=False)
print("saved")
