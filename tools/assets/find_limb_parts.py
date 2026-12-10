import UnityPy, os, re
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
for fn in ["level0", "level1"]:
    p = os.path.join(GAME, fn)
    if not os.path.exists(p):
        continue
    env = UnityPy.load(p)
    names = []
    for obj in env.objects:
        if obj.type.name != "GameObject":
            continue
        try:
            d = obj.read()
            n = d.m_Name or ""
            if n:
                names.append(n)
        except Exception:
            pass
    partish = [n for n in names if re.search(r"(?i)head|torso|chest|abdomen|arm|leg|hand|foot|neck|thigh|shin|limb|shoulder|pelvis|body", n)]
    print(fn, "objects", len(names), "part-ish", len(partish))
    for n in partish[:40]:
        print("   ", n)
