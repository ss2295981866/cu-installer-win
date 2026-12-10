import UnityPy, os
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
env = UnityPy.load(os.path.join(GAME, "resources.assets"))
for obj in env.objects:
    if obj.type.name != "Sprite":
        continue
    try:
        d = obj.read()
        if d.m_Name != "bloodcoagulant":
            continue
        img = d.image
        print("name", d.m_Name, "rect", getattr(d, "m_Rect", None))
        print("image", None if img is None else (img.size, img.mode))
        if img is not None:
            out = r"E:\zuao\ai目录\cu-installer-windows\_assets\itemicons_raw\bloodcoagulant.png"
            img.save(out)
            print("saved", os.path.getsize(out))
    except Exception as e:
        print("ERR", repr(e))
