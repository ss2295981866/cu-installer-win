import os
from PIL import Image
DIR = r"E:\zuao\ai目录\cu-installer-windows\src\CUInstaller\Resources\itemicons"
MAX = 64
before = 0
after = 0
n = 0
for f in sorted(os.listdir(DIR)):
    if not f.endswith(".png"):
        continue
    p = os.path.join(DIR, f)
    before += os.path.getsize(p)
    img = Image.open(p)
    if img.mode not in ("RGBA", "RGB"):
        img = img.convert("RGBA")
    w, h = img.size
    if max(w, h) > MAX:
        scale = MAX / max(w, h)
        img = img.resize((max(1, int(w * scale)), max(1, int(h * scale))), Image.LANCZOS)
    img.save(p, "PNG", optimize=True)
    after += os.path.getsize(p)
    n += 1
print("files", n, "before MB", round(before/1048576,2), "after MB", round(after/1048576,2))
