import json, os
LANG = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data\Lang"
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
keys = ["Head","Thorax","Abdomen","ArmR","ArmR (1)","ArmR (2)","ArmL","ForearmL","HandL","ThighR","CrusR","FootR","ThighR (1)","CrusR (1)","FootR (1)","HeadShort"]
lowzh = {k.lower(): v for k, v in zh.items()}
lowen = {k.lower(): v for k, v in en.items()}
for k in keys:
    print(k, "->", lowzh.get(k.lower(), "(无)"), "|", lowen.get(k.lower(), ""))
print("---- 含 limb 部位关键词的键 ----")
for k, v in list(zh.items()):
    if k.lower() in ("head","thorax","abdomen","arml","armr","forearml","forearmr","handl","handr","thighl","thighr","crusl","crusr","footl","footr"):
        print(" ", k, "=", v)
