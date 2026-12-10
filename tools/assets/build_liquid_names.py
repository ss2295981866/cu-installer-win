import json, os
LANG = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data\Lang"
ROOT = r"E:\zuao\ai目录\cu-installer-windows"
ids = [l.strip() for l in open(ROOT + r"\src\CUInstaller\Resources\itemliquids.txt", encoding="utf-8") if l.strip()]

def flat(obj, out):
    if isinstance(obj, dict):
        for k, v in obj.items():
            if isinstance(v, str):
                out.setdefault(k, v)
            else:
                flat(v, out)
    elif isinstance(obj, list):
        for v in obj:
            flat(v, out)

def load(name):
    p = os.path.join(LANG, name)
    if not os.path.exists(p):
        return {}
    out = {}
    flat(json.load(open(p, encoding="utf-8")), out)
    return out

zh = load("zh-CN.json")
en = load("EN.json")
lines = []
missing = 0
for i in ids:
    z = zh.get(i, "")
    e = en.get(i, "")
    if not z and not e:
        missing += 1
    lines.append("\t".join([i, z, e]))
open(ROOT + r"\src\CUInstaller\Resources\liquidnames.tsv", "w", encoding="utf-8").write("\n".join(lines))
print("liquid ids", len(ids), "no-name", missing, "tsv", len(lines))
for l in lines[:8]:
    print(" ", l)
