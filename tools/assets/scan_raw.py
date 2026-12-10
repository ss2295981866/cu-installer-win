import os, re
GAME = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
paths = ["resources.resource", "sharedassets0.resource", "resources.assets", "globalgamemanagers.assets"]
needles = [b"manualdefibrillator", b"maxWater", b"waterContainer", b"BatteryItem"]
for fn in paths:
    p = os.path.join(GAME, fn)
    if not os.path.exists(p):
        continue
    data = open(p, "rb").read()
    print(fn, len(data))
    for nd in needles:
        idx = data.find(nd)
        print("   ", nd.decode(), "at", idx)
        if idx > 0 and nd in (b"manualdefibrillator", b"waterContainer"):
            seg = data[max(0, idx-160): idx+240]
            print("      ", seg.decode("utf-8", "replace").replace("\n", " ")[:380])
