import json, os, re
LANG = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data\Lang"
OUT = r"E:\zuao\ai目录\cu-installer-windows\src\CUInstaller\Resources\layernames.tsv"
def flat(obj, out):
    if isinstance(obj, dict):
        for k, v in obj.items():
            if isinstance(v, str): out.setdefault(k, v)
            else: flat(v, out)
    elif isinstance(obj, list):
        for v in obj: flat(v, out)
zh = {}; flat(json.load(open(os.path.join(LANG, "zh-CN.json"), encoding="utf-8")), zh)
en = {}; flat(json.load(open(os.path.join(LANG, "EN.json"), encoding="utf-8")), en)
lowzh = {k.lower(): v for k, v in zh.items()}
lowen = {k.lower(): v for k, v in en.items()}
lines = []
# 0 = 教学层，1..12 正常层
rows = [(0, "layertitletutorial")] + [(i, "layertitle%d" % i) for i in range(1, 13)]
for idx, key in rows:
    z = lowzh.get(key.lower(), "").replace("\n", " ").replace("\t", " ").strip()
    e = lowen.get(key.lower(), "").replace("\n", " ").replace("\t", " ").strip()
    if not z and not e:
        continue
    lines.append("\t".join([str(idx), z, e]))
open(OUT, "w", encoding="utf-8").write("\n".join(lines))
print("rows", len(lines))
