import json, os
LANG = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data\Lang"
ROOT = r"E:\zuao\ai目录\cu-installer-windows"
res = os.path.join(ROOT, "src", "CUInstaller", "Resources")

# 游戏语言表里没有的几条，手工补
FIX = {
    "reinforcedrope": ("加固绳索", "Reinforced rope"),
    "condiment": ("调味料", "Condiment"),
    "opiate": ("阿片", "Opiate"),
    "braincontrolreverse": ("脑控逆转剂", "Brain control reverser"),
}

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
    out = {}
    if os.path.exists(p):
        flat(json.load(open(p, encoding="utf-8")), out)
    return out

zh = {k.lower(): v for k, v in load("zh-CN.json").items()}
en = {k.lower(): v for k, v in load("EN.json").items()}

def write(ids, path, label):
    lines, missing = [], []
    for i in ids:
        key = i.lower()
        z = zh.get(key, "")
        e = en.get(key, "")
        if not z and key in FIX:
            z, e = FIX[key]
        if not z:
            missing.append(i)
        lines.append("\t".join([i, z, e]))
    open(path, "w", encoding="utf-8").write("\n".join(lines))
    print(label, "ids", len(ids), "no-zh", len(missing), missing[:12])

caps = [l.split("\t")[0] for l in open(os.path.join(res, "itemcaps.tsv"), encoding="utf-8") if l.strip()]
write(sorted(set(caps)), os.path.join(res, "itemnames.tsv"), "itemnames")
liq = [l.strip() for l in open(os.path.join(res, "itemliquids.txt"), encoding="utf-8") if l.strip()]
write(sorted(set(liq)), os.path.join(res, "liquidnames.tsv"), "liquidnames")
