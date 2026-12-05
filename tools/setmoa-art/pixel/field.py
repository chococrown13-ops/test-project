"""Pixel battle field for the idle game, drawn at 1 pixel = 1 game pixel (the game shows it 3x, point-filtered).
Layers: sky.png (sky bands, far mountains, hills, tree line, meadow, path, flowers) and clouds.png (a strip that scrolls).
python3.13 field.py OUT_DIR"""
import sys, math, random
from PIL import Image, ImageDraw
OUT = sys.argv[1]; W, H = 360, 420
R = random.Random(7)
img = Image.new("RGB", (W, H)); d = ImageDraw.Draw(img)
def hexc(h): h = h.lstrip('#'); return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
# sky: hard bands with a 2-pixel checker dither between them (no smooth gradients in pixel art)
bands = ["#5FB4E8", "#74C2EE", "#8CCFF2", "#A6DBF5", "#C2E8F8", "#DDF3FB"]
bh = 22
for i, c in enumerate(bands):
    d.rectangle((0, i * bh, W, (i + 1) * bh), fill=hexc(c))
    if i + 1 < len(bands):
        for y in range((i + 1) * bh - 2, (i + 1) * bh):
            for x in range((y % 2), W, 2): img.putpixel((x, y), hexc(bands[i + 1]))
d.rectangle((0, len(bands) * bh, W, 150), fill=hexc(bands[-1]))
# sun
for r, c in ((14, "#FFF6C8"), (10, "#FFF0A0"), (7, "#FFFFFF")): d.ellipse((290 - r, 34 - r, 290 + r, 34 + r), fill=hexc(c))
# far mountains (two layers), stepped silhouettes
def ridge(base, amp, freq, color, seed, snow=None):
    rr = random.Random(seed); ph = rr.random() * 6
    for x in range(W):
        h = base - amp * (0.6 * math.sin(x * freq + ph) + 0.4 * math.sin(x * freq * 2.3 + ph * 2))
        h = int(h)
        d.line((x, h, x, H), fill=hexc(color))
        if snow and h < base - amp * 0.55: d.line((x, h, x, h + 2), fill=hexc(snow))
ridge(118, 26, 0.03, "#9DB8D8", 1, "#F2F6FA")
ridge(132, 18, 0.045, "#86A9C9", 2)
ridge(150, 12, 0.05, "#8CC77C", 3)
# tree line: round pixel trees with a highlight
for x in range(-6, W + 6, 11):
    r = 9 + R.randint(0, 4); cy = 156 - R.randint(0, 6)
    d.ellipse((x - r, cy - r, x + r, cy + r), fill=hexc("#3F8F4E"))
    d.ellipse((x - r + 3, cy - r + 2, x + r - 6, cy + 1), fill=hexc("#58A95C"))
# meadow: base, darker lower half, a lighter worn arena band where the fight happens
d.rectangle((0, 160, W, H), fill=hexc("#7CC35E"))
for y in range(160, H):
    if y > 330: d.line((0, y, W, y), fill=hexc("#6DB352"))
for y in range(205, 300):
    for x in range(W):
        dx = (x - W / 2) / (W * 0.55); dy = (y - 252) / 48
        if dx * dx + dy * dy < 1 and (x + y) % 2 == 0 or dx * dx + dy * dy < 0.75: img.putpixel((x, y), hexc("#93CF6E"))
# grass tufts, flowers, pebbles
for _ in range(260):
    x, y = R.randrange(W), R.randrange(164, H)
    c = hexc("#5DA347" if R.random() < .5 else "#4E9640")
    img.putpixel((x, y), c); img.putpixel((min(W - 1, x + 2), y), c); img.putpixel((x + 1, max(0, y - 1)), c)
for _ in range(70):
    x, y = R.randrange(2, W - 2), R.randrange(170, H - 2); c = hexc(R.choice(["#FFFFFF", "#FFE27A", "#FF9DB5", "#C9A8FF"]))
    for dx, dy in ((0, -1), (-1, 0), (1, 0), (0, 1)): img.putpixel((x + dx, y + dy), c)
    img.putpixel((x, y), hexc("#E8A33A"))
for _ in range(18):
    x, y = R.randrange(4, W - 4), R.randrange(175, H - 4)
    d.rectangle((x, y, x + 2, y + 1), fill=hexc("#A9A49A")); img.putpixel((x, y), hexc("#C9C4BA"))
img.save(f"{OUT}/field.png")
# clouds: a wide transparent strip, tiles left to right
cl = Image.new("RGBA", (720, 90), (0, 0, 0, 0)); cd = ImageDraw.Draw(cl)
for cx, cy, k in ((60, 40, 1.0), (230, 26, 0.8), (400, 50, 1.2), (560, 30, 0.9), (690, 46, 0.7)):
    for (ox, oy, rx, ry) in ((0, 0, 22, 9), (-16, 4, 14, 7), (14, -4, 16, 9), (24, 3, 12, 6)):
        cd.ellipse((cx + ox * k - rx * k, cy + oy * k - ry * k, cx + ox * k + rx * k, cy + oy * k + ry * k), fill=(255, 255, 255, 235))
    cd.line((cx - 30 * k, cy + 9 * k, cx + 34 * k, cy + 9 * k), fill=(214, 232, 244, 235), width=2)
cl.save(f"{OUT}/clouds.png")
