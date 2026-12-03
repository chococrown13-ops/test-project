"""A 32x32 pixel-art spirit made from shapes tested at pixel centres (no blur), then outlined and shaded by rule.
python3.13 pixel.py OUT.png  -> a sheet: the gecko in three element palettes, at 1x and 10x."""
import sys, math
from PIL import Image
N = 32
K = 1.0   # shape scale: the drawing is made for 32x32; other sizes scale every shape
PAL = {  # element palettes: body, shade, light, spot
    "wind": ("#8ad99a", "#4caa6a", "#c8f5c0", "#3f9e78"),
    "fire": ("#ff9a5a", "#d8602a", "#ffd0a0", "#c04a20"),
    "water": ("#7cc4f4", "#3a8ad0", "#c8ecff", "#2f78c0"),
}
def gecko(pal):
    body, shade, light, spot = pal
    g = [[None] * N for _ in range(N)]
    def ell(cx, cy, rx, ry, c):
        for y in range(N):
            for x in range(N):
                if ((x + .5 - cx) / rx) ** 2 + ((y + .5 - cy) / ry) ** 2 <= 1: g[y][x] = c
    for i in range(14):                                   # tail: circles along a curl
        t = i / 13; a = -0.2 + t * 3.6
        ell(21 + 6 * t + 3 * math.sin(a), 27 - 10 * t + 2 * math.cos(a) * t, 2.2 - 0.9 * t, 2.2 - 0.9 * t, "B")
    ell(10.5, 29.5, 3.2, 1.6, "B"); ell(20.5, 29.5, 3.2, 1.6, "B")          # feet
    ell(15.5, 23.5, 6.5, 6, "B")                                            # body
    ell(15.5, 25, 3.6, 4, "W")                                              # belly
    ell(8, 21.5, 2.4, 1.6, "B"); ell(23, 21.5, 2.4, 1.6, "B")              # arms
    ell(15.5, 13.5, 9.5, 6.2, "B")                                          # head
    ell(10, 8.5, 3.6, 3.4, "B"); ell(21, 8.5, 3.6, 3.4, "B")               # eye bulges
    ell(10, 8.5, 2.5, 2.5, "Y"); ell(21, 8.5, 2.5, 2.5, "Y")               # golden eyes
    for ex in (10, 21):
        ell(ex + 0.5, 8.5, 0.62, 1.7, "K")                                  # slit pupils
        ell(ex - 0.3, 7.4, 0.62, 0.62, "H")                                 # glints
    for i in range(17):                                                     # smile: an arc of small dots
        t = i / 16; ell(12 + 8 * t, 15.6 + 1.1 * math.sin(t * math.pi), 0.62, 0.62, "M")
    ell(7.6, 15.5, 1.3, 0.7, "P"); ell(23.4, 15.5, 1.3, 0.7, "P")           # cheeks
    for (x, y) in [(12.5, 11.5), (19.5, 12.5), (15.5, 10.5), (10.5, 22.5), (21.5, 24.5), (25.5, 24.5), (27.5, 20.5)]:
        ell(x, y, 0.75, 0.75, "S")                                          # spots
    for (x, y) in [(7.5, 29.5), (9.5, 30.3), (12.5, 29.5), (18.5, 29.5), (20.5, 30.3), (23.5, 29.5)]:
        ell(x, y, 0.75, 0.62, "L")                                          # toe pads
    # shade: body pixels toward the lower right of their part get the shade colour; a light rim top-left
    out = [[None] * N for _ in range(N)]
    for y in range(N):
        for x in range(N):
            c = g[y][x]
            if c is None: continue
            if c == "B":
                below = y + 1 < N and g[y + 1][x] is None
                right = x + 1 < N and g[y][x + 1] is None
                above = y > 0 and g[y - 1][x] is None
                left = x > 0 and g[y][x - 1] is None
                c = "D" if (below or right) else ("L" if (above or left) else "B")
            out[y][x] = c
    # outline: empty pixels touching the figure
    for y in range(N):
        for x in range(N):
            if g[y][x] is None and any(0 <= y + dy < N and 0 <= x + dx < N and g[y + dy][x + dx] is not None for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                out[y][x] = "O"
    col = {"B": body, "D": shade, "L": light, "S": spot, "W": "#f3ffe2", "Y": "#f0a820", "K": "#1a0a04", "H": "#ffffff",
           "M": "#7a2230", "P": "#ff9fb0", "O": "#2a1a12"}
    im = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    for y in range(N):
        for x in range(N):
            if out[y][x]: im.putpixel((x, y), Image.new("RGB", (1, 1), col[out[y][x]]).getpixel((0, 0)) + (255,))
    return im
sheet = Image.new("RGBA", (3 * 340 + 20, 420), (236, 226, 206, 255))
for i, k in enumerate(PAL):
    im = gecko(PAL[k])
    sheet.alpha_composite(im.resize((320, 320), Image.NEAREST), (10 + i * 340, 10))
    sheet.alpha_composite(im, (10 + i * 340 + 144, 350))
sheet.save(sys.argv[1])
