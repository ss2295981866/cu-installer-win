import json, os, re
LANG = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data\Lang"
def flat(obj, out):
    if isinstance(obj, dict):
        for k, v in obj.items():
            if isinstance(v, str): out.setdefault(k, v)
            else: flat(v, out)
    elif isinstance(obj, list):
        for v in obj: flat(v, out)
zh = {}
flat(json.load(open(os.path.join(LANG, "zh-CN.json"), encoding="utf-8")), zh)
en = {}
flat(json.load(open(os.path.join(LANG, "EN.json"), encoding="utf-8")), en)
print("含 biome/layer 的键:")
for k in zh:
    if re.search(r"biome|layer", k, re.I):
        print("  ", k, "=", zh[k], "|", en.get(k, ""))
