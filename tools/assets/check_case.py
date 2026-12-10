import json, os, re
LANG = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data\Lang"
ROOT = r"E:\zuao\ai目录\cu-installer-windows"
res = os.path.join(ROOT, "src", "CUInstaller", "Resources")
caps = [l.split("\t")[0] for l in open(os.path.join(res, "itemcaps.tsv"), encoding="utf-8") if l.strip()]
missing = ["12gauge","556round","9mmround","aichip","analgesicgauze","aquapple","armwarmers","bandolier","bigpack",
"bikehelmet","bloodbaghuman","bloodcrystalshard","bulbskin","bunchunk","capacitorchip","casing","digestioncrystalshard",
"emergencylight","emissivecrystalshard","foliage","hardcandy","heatfernsponge","helluce","hoodie","kineticchip","kneepads",
"largebattery","limbwraps","liquidpouch","mediumbattery","minibarrel","neuralbooster","oxygencrystalshard","pancake",
"plasticbag","plushie","popfruit","regenerationchip","reinforcedrope","rejuvenationchip","reliefcrystalshard","roselight",
"rosepod","scrappanel","scubadivinggear","smallbattery","smallpack","soothingcrystalshard","stick","striderpelt",
"swapchip","tornshirt","turbulentcrystalshard","condiment","opiate","BrainControlReverse"]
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
zh = {}
flat(json.load(open(os.path.join(LANG, "zh-CN.json"), encoding="utf-8")), zh)
en = {}
flat(json.load(open(os.path.join(LANG, "EN.json"), encoding="utf-8")), en)
low_zh = {k.lower(): v for k, v in zh.items()}
low_en = {k.lower(): v for k, v in en.items()}
hit = 0
for m in missing:
    z = low_zh.get(m.lower(), "")
    e = low_en.get(m.lower(), "")
    if z or e:
        hit += 1
        print("HIT", m, "|", z, "|", e)
print("case-insensitive hits:", hit, "of", len(missing))
# 看看 like 键
for probe in ("largebattery", "condiment", "stick", "hoodie"):
    keys = [k for k in zh if probe.lower() in k.lower()]
    print(probe, "->", keys[:6])
