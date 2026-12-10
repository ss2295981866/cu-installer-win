import json, os
LANG = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data\Lang"
ROOT = r"E:\zuao\ai目录\cu-installer-windows"
res = os.path.join(ROOT, "src", "CUInstaller", "Resources")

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

zh_raw, en_raw = load("zh-CN.json"), load("EN.json")
zh = {k.lower(): v for k, v in zh_raw.items()}
en = {k.lower(): v for k, v in en_raw.items()}

def build(idfile, outfile, label):
    ids = [l.strip() for l in open(os.path.join(res, idfile), encoding="utf-8") if l.strip()]
    lines = []
    missing = []
    for i in ids:
        z = zh.get(i.lower(), "")
        e = en.get(i.lower(), "")
        if not z:
            missing.append(i)
        lines.append("\t".join([i, z, e]))
    open(os.path.join(res, outfile), "w", encoding="utf-8").write("\n".join(lines))
    print(label, "ids", len(ids), "no-zh", len(missing), missing[:10])

# 物品：用 itemcaps 里的 301 件，和图标 id 清单取并集
caps = [l.split("\t")[0] for l in open(os.path.join(res, "itemcaps.tsv"), encoding="utf-8") if l.strip()]
icons = [os.path.splitext(f)[0] for f in os.listdir(os.path.join(res, "itemicons")) if f.endswith(".png")]
allids = sorted(set(caps) | set(icons))
lines = []
missing = []
for i in allids:
    z = zh.get(i.lower(), "")
    e = en.get(i.lower(), "")
    if not z:
        missing.append(i)
    lines.append("\t".join([i, z, e]))
open(os.path.join(res, "itemnames.tsv"), "w", encoding="utf-8").write("\n".join(lines))
print("itemnames:", len(lines), "no-zh:", len(missing))
print("  ", missing[:20])

build("liquidnames.tsv", "liquidnames.tsv", "liquidnames")
