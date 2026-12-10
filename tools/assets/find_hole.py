import json, os
LANG = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data\Lang"
def flat(obj, out, prefix=""):
    if isinstance(obj, dict):
        for k, v in obj.items():
            if isinstance(v, str):
                out.setdefault(k, v)
            else:
                flat(v, out)
    elif isinstance(obj, list):
        for v in obj:
            flat(v, out)
zh = {}
flat(json.load(open(os.path.join(LANG, "zh-CN.json"), encoding="utf-8")), zh)
en = {}
flat(json.load(open(os.path.join(LANG, "EN.json"), encoding="utf-8")), en)
hits = [(k, v) for k, v in zh.items() if any(c in v for c in ("空洞", "孔", "洞"))]
print("命中", len(hits))
for k, v in hits[:40]:
    print(" ", k, "=", v, "|", en.get(k, ""))
