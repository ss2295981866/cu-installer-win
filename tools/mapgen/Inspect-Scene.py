# Inspect-Scene.py - locate the WorldGeneration component in a Unity scene and read its serialized
# chunkWidth / chunkHeight (the world grid), plus the tiles[] length.
#
# The game ships *stripped* type trees, so UnityPy cannot decode MonoBehaviour fields automatically.
# Instead we find the GameObject named "World" in level1, take its large MonoBehaviour, and read the
# first serialized fields by hand.  Field order (from Cecil metadata) is:
#     maxTimePerLayer(float) width(uint) height(uint) chunkWidth(uint) chunkHeight(uint) ...
# The PPtr header length differs between Unity builds, so we probe the few plausible offsets and keep
# the one that yields a sane (chunkWidth == chunkHeight, 1..128) pair.
#
# Usage:  python tools/mapgen/Inspect-Scene.py
import struct, sys
import UnityPy

DATA = r"E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data"
LEVEL = DATA + r"\level1"

env = UnityPy.load(LEVEL)
objs = {o.path_id: o for o in env.objects}

def find_world_gameobject():
    for obj in env.objects:
        if obj.type.name != "GameObject":
            continue
        try:
            d = obj.read()
        except Exception:
            continue
        if getattr(d, "m_Name", "") == "World":
            return obj.path_id, d
    return None, None

go_id, go = find_world_gameobject()
if go is None:
    print("GameObject 'World' not found in", LEVEL)
    sys.exit(1)
print("GameObject 'World' path_id =", go_id)

for pair in go.m_Component:
    ptr = pair.component
    comp = objs.get(ptr.path_id)
    if comp is None or comp.type.name != "MonoBehaviour":
        continue
    raw = comp.get_raw_data()
    for base in (24, 28, 32, 36):
        try:
            mt, w, h, cw, ch, tiles = struct.unpack_from("<fIIIII", raw, base)
        except struct.error:
            continue
        if 1 <= cw <= 128 and cw == ch and w == 0 and h == 0 and 1 <= tiles <= 128:
            print("MonoBehaviour path_id =", ptr.path_id, "payload =", len(raw), "bytes")
            print("  maxTimePerLayer =", mt)
            print("  width/height    =", w, h, "(runtime computed)")
            print("  chunkWidth      =", cw)
            print("  chunkHeight     =", ch)
            print("  -> world        = %d x %d blocks (CHUNKSIZE=64)" % (cw * 64, ch * 64))
            print("  tiles[] length  =", tiles)
            break
    else:
        print("MonoBehaviour path_id =", ptr.path_id, "payload =", len(raw), "bytes (layout not matched)")
