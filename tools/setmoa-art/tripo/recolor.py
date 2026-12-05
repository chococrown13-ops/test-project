# Recolours one rendered icon into variants by rotating its hue (and scaling saturation/value).
#   blender -b -P recolor.py -- in.png out_prefix "hueDeg,sat,val" ["hueDeg,sat,val" ...]
# Writes out_prefix0.png, out_prefix1.png, ... (no PIL needed: Blender's own image IO + numpy).
import bpy, sys
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
src, prefix, specs = argv[0], argv[1], argv[2:]
img = bpy.data.images.load(src)
W, H = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)
rgb, a = px[..., :3], px[..., 3:]

mx, mn = rgb.max(-1), rgb.min(-1)
d = mx - mn + 1e-8
r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) / 6
s = np.where(mx > 0, (mx - mn) / (mx + 1e-8), 0)
v = mx

for i, spec in enumerate(specs):
    dh, ks, kv = (float(x) for x in spec.split(","))
    hh = (h + dh / 360) % 1; ss = np.clip(s * ks, 0, 1); vv = np.clip(v * kv, 0, 1)
    k = hh * 6; c = vv * ss; x = c * (1 - np.abs(k % 2 - 1)); m = vv - c
    z = np.zeros_like(c)
    sec = np.floor(k).astype(int) % 6
    out = np.select([sec[..., None] == j for j in range(6)],
                    [np.stack(t, -1) for t in [(c, x, z), (x, c, z), (z, c, x), (z, x, c), (x, z, c), (c, z, x)]])
    res = bpy.data.images.new(f"v{i}", W, H, alpha=True)
    res.pixels = np.concatenate([out + m[..., None], a], -1).ravel()
    res.filepath_raw = f"{prefix}{i}.png"; res.file_format = "PNG"; res.save()
