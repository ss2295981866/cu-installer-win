import UnityPy, os, re
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
OUT = r"E:\zuao\ai目录\cu-installer-windows\_assets\itemicons_raw"
os.makedirs(OUT, exist_ok=True)
files = ["resources.assets", "sharedassets1.assets", "sharedassets0.assets"]
pat = re.compile(r"^[A-Za-z0-9_]+$")
n = 0
saved = set()
for fn in files:
    p = os.path.join(GAME, fn)
    if not os.path.exists(p):
        continue
    env = UnityPy.load(p)
    for obj in env.objects:
        if obj.type.name != "Sprite":
            continue
        try:
            d = obj.read()
            name = (d.m_Name or "").strip()
            if not pat.match(name):
                continue
            img = d.image
            if img is None:
                continue
            w, h = img.size
            if w < 3 or h < 3 or w > 512 or h > 512:
                continue
            key = name.lower()
            out = os.path.join(OUT, key + ".png")
            if key in saved and os.path.exists(out):
                continue
            img.save(out)
            saved.add(key)
            n += 1
        except Exception:
            pass
print("exported", n)
