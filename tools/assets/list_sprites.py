import UnityPy, json, sys, os
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
targets = ["sharedassets0.assets", "resources.assets", "globalgamemanagers.assets", "sharedassets1.assets"]
out = {}
for t in targets:
    p = os.path.join(GAME, t)
    if not os.path.exists(p):
        continue
    try:
        env = UnityPy.load(p)
    except Exception as e:
        print("ERR load", t, e)
        continue
    names = []
    for obj in env.objects:
        try:
            if obj.type.name in ("Sprite", "Texture2D"):
                d = obj.read()
                names.append(d.m_Name)
        except Exception:
            pass
    out[t] = names
    print(t, "->", len(names), "sprites/textures")
json.dump(out, open(os.path.join(os.environ["TEMP"], "cu_sprites.json"), "w", encoding="utf-8"), ensure_ascii=False)
# 抽查几个物品 id
probe = ["lantern", "dogfood", "bandage", "splint", "pickaxe", "icetea", "rope", "woodpanel"]
for t, names in out.items():
    low = {n.lower(): n for n in names}
    hits = [(p, low.get(p)) for p in probe if p in low]
    if hits:
        print(t, "命中:", hits)
