"""Pixel-art gecko at 16, 32 and 64 pixels, plus a 4-colour handheld palette, by re-running pixel.py's drawing at other grid sizes."""
import sys, importlib.util, math
from PIL import Image
spec = importlib.util.spec_from_file_location("px", __file__.replace("pixels.py", "pixel.py"))
src = open(__file__.replace("pixels.py", "pixel.py")).read().split("sheet = Image.new")[0]
out = sys.argv[1]
for n in (16, 32, 64):
    ns = {}
    code = src.replace("N = 32\n", f"N = {n}\n")
    k = n / 32
    # scale every literal coordinate in gecko(): simplest is to draw at 32 and let ell() map coordinates by k
    code = code.replace("def ell(cx, cy, rx, ry, c):", f"def ell(cx, cy, rx, ry, c, k={k}):\n        cx, cy, rx, ry = cx * k, cy * k, max(0.6, rx * k), max(0.6, ry * k)")
    exec(code, ns)
    im = ns["gecko"](ns["PAL"]["wind"])
    im.resize((360, 360), Image.NEAREST).save(f"{out}/pixel-{n}.png")
    if n == 32:
        gb = [(15, 56, 15), (48, 98, 48), (139, 172, 15), (155, 188, 15)]
        g2 = Image.new("RGBA", im.size, (0, 0, 0, 0))
        for y in range(n):
            for x in range(n):
                r, g, b, a = im.getpixel((x, y))
                if a: l = (0.3 * r + 0.59 * g + 0.11 * b) / 255; g2.putpixel((x, y), gb[min(3, int(l * 4))] + (255,))
        bg = Image.new("RGBA", im.size, gb[3] + (255,)); bg.alpha_composite(g2)
        bg.resize((360, 360), Image.NEAREST).save(f"{out}/pixel-gb.png")
