"""Turns Gemini pictures (one spirit on flat #00FF00 or #FF00FF) into game sprites.
python3.13 tools/setmoa-art/key.py docs/setmoa/art-src/dochi-1.png [...]  ->  unity/SetmoaSsuksuk/Assets/Idle/Resources/Spirits/<same name>
Keys out the background, removes the colour spill on the edges, erases Gemini's corner sparkle mark,
then fits the spirit into a 512 square with its feet on a common ground line."""
import sys, pathlib
import numpy as np
from PIL import Image
OUT = pathlib.Path(__file__).resolve().parents[2] / "unity/SetmoaSsuksuk/Assets/Idle/Resources/Spirits"
SIZE, GROUND, FILL = 512, 0.96, 0.88

def key(path):
    im = np.asarray(Image.open(path).convert("RGB")).astype(np.float32)
    r, g, b = im[..., 0], im[..., 1], im[..., 2]
    magenta = np.median(r[:8, :8]) > 180 and np.median(b[:8, :8]) > 180 and np.median(g[:8, :8]) < 80
    if magenta:
        spill = np.minimum(r, b) - g
    else:
        spill = g - np.maximum(r, b)
    alpha = np.clip(1 - (spill - 25) / 90, 0, 1)
    if magenta:
        lim = g + np.maximum(spill, 0) * 0; m = spill > 0
        r = np.where(m, np.minimum(r, g + 30), r); b = np.where(m, np.minimum(b, g + 30), b)
    else:
        g = np.where(spill > 0, np.maximum(r, b), g)
    h, w = alpha.shape
    alpha[int(h * 0.82):, int(w * 0.82):] = 0          # Gemini's sparkle mark in the corner
    rgba = np.dstack([r, g, b, alpha * 255]).clip(0, 255).astype(np.uint8)
    img = Image.fromarray(rgba, "RGBA")
    ys, xs = np.where(alpha > 0.5)
    box = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
    img = img.crop(box)
    k = SIZE * FILL / max(img.width, img.height)
    img = img.resize((max(1, round(img.width * k)), max(1, round(img.height * k))), Image.LANCZOS)
    canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    canvas.alpha_composite(img, ((SIZE - img.width) // 2, int(SIZE * GROUND) - img.height))
    canvas.save(OUT / pathlib.Path(path).name)
    print("ok", pathlib.Path(path).name, "magenta" if magenta else "green")

for p in sys.argv[1:]: key(p)
