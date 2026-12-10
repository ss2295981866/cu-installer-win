import os
ROOT = r"E:\zuao\ai目录\cu-installer-windows"
res = os.path.join(ROOT, "src", "CUInstaller", "Resources")

def load_tsv(path):
    d = {}
    for line in open(path, encoding="utf-8"):
        p = line.rstrip("\n").split("\t")
        if not p or not p[0]:
            continue
        d[p[0]] = (p[1] if len(p) > 1 else "", p[2] if len(p) > 2 else "")
    return d

names = load_tsv(os.path.join(res, "itemnames.tsv"))
caps = [l.split("\t")[0] for l in open(os.path.join(res, "itemcaps.tsv"), encoding="utf-8") if l.strip()]
missing_items = [(i, names.get(i, ("", ""))[1]) for i in caps if not names.get(i, ("", ""))[0]]
print("缺中文的物品:", len(missing_items))
for i, en in missing_items:
    print("  ", i, "|", en)

liq = load_tsv(os.path.join(res, "liquidnames.tsv"))
missing_liq = [(i, liq.get(i, ("", ""))[1]) for i in liq if not liq[i][0]]
print("缺中文的液体:", len(missing_liq))
for i, en in missing_liq:
    print("  ", i, "|", en)
