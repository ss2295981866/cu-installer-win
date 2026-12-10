import UnityPy, os, struct, json
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
ROOT = r"E:\zuao\ai目录\cu-installer-windows"
ggm = UnityPy.load(os.path.join(GAME, "globalgamemanagers.assets"))
scripts = {}
for obj in ggm.objects:
    if obj.type.name == "MonoScript":
        try:
            scripts[obj.path_id] = obj.read().m_ClassName or ""
        except Exception:
            pass
res = UnityPy.load(os.path.join(GAME, "resources.assets"))
mono_class = {}
for obj in res.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    try:
        raw = obj.get_raw_data()
    except Exception:
        continue
    for base in (16, 24):
        if len(raw) >= base + 12:
            fid, pid = struct.unpack_from("<iq", raw, base)
            if pid in scripts:
                mono_class[obj.path_id] = scripts[pid]
                break
caps = {}
allclasses = {}
for obj in res.objects:
    if obj.type.name != "GameObject":
        continue
    try:
        d = obj.read()
    except Exception:
        continue
    name = d.m_Name or ""
    if not name or not name.islower() or not name.replace("_", "").isalnum():
        continue
    comps = []
    for pair in d.m_Component:
        pid = pair.component.path_id
        comps.append(mono_class.get(pid, ""))
    if "Item" not in comps:
        continue
    caps[name] = {
        "battery": "BatteryItem" in comps,
        "liquid": "WaterContainerItem" in comps,
        "container": "Container" in comps,
    }
    allclasses[name] = [c for c in comps if c]
print("items with Item component:", len(caps))
print("battery:", sum(1 for v in caps.values() if v["battery"]))
print("liquid:", sum(1 for v in caps.values() if v["liquid"]))
print("container:", sum(1 for v in caps.values() if v["container"]))
lines = []
for k in sorted(caps):
    v = caps[k]
    lines.append("\t".join([k, "1" if v["battery"] else "0", "1" if v["liquid"] else "0", "1" if v["container"] else "0"]))
open(ROOT + r"\src\CUInstaller\Resources\itemcaps.tsv", "w", encoding="utf-8").write("\n".join(lines))
json.dump(allclasses, open(os.path.join(os.environ["TEMP"], "cu_item_classes.json"), "w", encoding="utf-8"), ensure_ascii=False)
print("tsv:", len(lines))
for k in ["saline", "manualdefibrillator", "trashbag", "lantern", "duffelbag", "splint"]:
    print(" ", k, caps.get(k))
