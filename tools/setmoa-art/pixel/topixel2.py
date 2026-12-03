"""Clean 64x64 pixel spirits, held to the hand-made gecko's standard:
  the picture (drawn without eyes) shrunk block by block to a small palette; dark lines snapped to one ink;
  a 1-pixel ink outline round the silhouette; every colour area lit by rule (light along its upper-left edges,
  shade along its lower-right edges); then big, clean pixel eyes drawn where the picture had its eyes
  (iris, slit or round pupil, a 2-pixel glint), from eyes.json.
python3.13 topixel2.py IN_256_DIR EYES_JSON OUT_DIR"""
import sys, os, json
import numpy as np
from PIL import Image
from collections import Counter
src, eyes_json, dst = sys.argv[1], sys.argv[2], sys.argv[3]
N = 64; os.makedirs(dst, exist_ok=True)
EYES = json.load(open(eyes_json))
MOUTHS = json.load(open(eyes_json.replace("eyes.json", "mouths.json")))
INK = (43, 24, 16)
K = 256 / 264; OX = (256 - 240 * K) / 2          # svg viewBox (-20 -24 240 264) -> 256px square, centred
def to64(x, y): return (((x + 20) * K + OX) / 4, ((y + 24) * K) / 4)
def hexc(h): h = h.lstrip('#'); return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
def lighten(c, t): return tuple(int(v + (255 - v) * t) for v in c)
def darken(c, t): return tuple(int(v * (1 - t)) for v in c)

def convert(key):
    im = Image.open(f"{src}/{key}.png").convert("RGBA")
    # fill the frame like a hand-made sprite: crop to the spirit and fit it into 59x59 pixels, feet on the bottom row
    x0, y0, x1, y1 = im.getbbox(); sc = 236 / max(x1 - x0, y1 - y0)
    part = im.crop((x0, y0, x1, y1)).resize((round((x1 - x0) * sc), round((y1 - y0) * sc)), Image.LANCZOS)
    ox2, oy2 = (256 - part.width) // 2, 252 - part.height
    im = Image.new("RGBA", (256, 256), (0, 0, 0, 0)); im.alpha_composite(part, (ox2, oy2))
    fit = lambda X, Y: ((X * 4 - x0) * sc / 4 + ox2 / 4, (Y * 4 - y0) * sc / 4 + oy2 / 4)
    a = np.asarray(im).astype(int); rgb, al = a[..., :3], a[..., 3]; opaque = al > 128
    q = Image.fromarray(rgb.astype(np.uint8)).quantize(colors=12, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal = [tuple(p) for p in np.array(q.getpalette()[:36]).reshape(-1, 3)]; idx = np.asarray(q)
    g = [[None] * N for _ in range(N)]
    for y in range(N):
        for x in range(N):
            bo = opaque[y * 4:y * 4 + 4, x * 4:x * 4 + 4]
            if bo.sum() < 7: continue
            cnt = Counter(idx[y * 4:y * 4 + 4, x * 4:x * 4 + 4][bo].tolist())
            dark = [c for c in cnt if sum(pal[c]) < 200]
            best = max(dark, key=lambda c: cnt[c]) if dark and max(cnt[c] for c in dark) >= 5 else cnt.most_common(1)[0][0]
            c = pal[best]
            g[y][x] = INK if sum(c) < 200 else c
    get = lambda x, y: g[y][x] if 0 <= x < N and 0 <= y < N else None
    for y in range(N):                                  # lone pixels go
        for x in range(N):
            if g[y][x] and not any(get(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))): g[y][x] = None
    for y in range(N):                                  # a pixel that differs from all four neighbours takes the most common one (de-noise)
        for x in range(N):
            c = g[y][x]
            if not c or c == INK: continue
            nb = [get(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))]
            nb = [n for n in nb if n and n != INK]
            if len(nb) >= 3 and c not in nb: g[y][x] = Counter(nb).most_common(1)[0][0]
    # --- line clean-up, to the hand-made standard ---
    # 1) peel the picture's own outer line (it would double the 1-pixel outline added below)
    for _ in range(2):
        peel = [(x, y) for y in range(N) for x in range(N) if g[y][x] == INK and any(get(x + dx, y + dy) is None for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
        for x, y in peel:
            nb = [get(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))]
            fills = [n for n in nb if n and n != INK]
            g[y][x] = Counter(fills).most_common(1)[0][0] if len(fills) >= 2 else None
    # 2) thin inner lines that came out two pixels thick: keep the lower / right pixel of each pair
    for y in range(N):
        for x in range(N):
            if g[y][x] != INK: continue
            up, dn, dn2 = get(x, y - 1), get(x, y + 1), get(x, y + 2)
            lf, rt, rt2 = get(x - 1, y), get(x + 1, y), get(x + 2, y)
            if dn == INK and up not in (None, INK) and dn2 not in (None, INK): g[y][x] = up
            elif rt == INK and lf not in (None, INK) and rt2 not in (None, INK): g[y][x] = lf
    # 3) lone ink specks inside a colour area go
    for y in range(N):
        for x in range(N):
            if g[y][x] == INK and not any(get(x + dx, y + dy) == INK for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1))):
                fills = [get(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))]
                fills = [f for f in fills if f]
                if fills: g[y][x] = Counter(fills).most_common(1)[0][0]
    out = [row[:] for row in g]
    edge = lambda n: n is None or n == INK
    for y in range(N):                                  # rule lighting inside each outline
        for x in range(N):
            c = g[y][x]
            if not c or c == INK: continue
            if edge(get(x, y + 1)) or edge(get(x + 1, y)): out[y][x] = darken(c, 0.16)
            elif edge(get(x, y - 1)) or edge(get(x - 1, y)): out[y][x] = lighten(c, 0.38)
    # 4) a 1-pixel outline outside the silhouette; on the lit (upper-left) side it is a deep shade of the colour inside
    #    ("selective outline"), elsewhere ink, so the shape stays crisp but softer where the light hits
    for y in range(N):
        for x in range(N):
            if g[y][x] is not None: continue
            nbs = [(dx, dy, get(x + dx, y + dy)) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))]
            inside = [(dx, dy, n) for dx, dy, n in nbs if n]
            if not inside: continue
            lit = [n for dx, dy, n in inside if (dx == 1 or dy == 1) and n != INK]      # we are above / left of the colour
            out[y][x] = darken(lit[0], 0.62) if lit and len(inside) == 1 else INK
    for e in EYES.get(key, []):                         # big clean pixel eyes
        iris = hexc(e["iris"]); skin = hexc(e["skin"]) if e["skin"].startswith('#') and len(e["skin"]) == 7 else None
        s = e["size"] * K / 4 * 1.45 * sc
        rx, ry = max(2.6, s * 0.95), max(3.2, s * 1.25)
        for i, ex in enumerate((e["x1"], e["x2"])):
            cx, cy = fit(*to64(ex, e["y"])); inward = 1 if i == 0 else -1
            def inside(x, y, rx_, ry_, ox=0, oy=0): return ((x + .5 - cx - ox) / rx_) ** 2 + ((y + .5 - cy - oy) / ry_) ** 2 <= 1
            for y in range(int(cy - ry - 2), int(cy + ry + 3)):
                for x in range(int(cx - rx - 2), int(cx + rx + 3)):
                    if not (0 <= x < N and 0 <= y < N): continue
                    if inside(x, y, rx + 1, ry + 1):
                        c = INK
                        if inside(x, y, rx, ry):
                            c = darken(iris, 0.25) if y + .5 < cy - ry * 0.2 else iris
                            if y + .5 > cy + ry * 0.45: c = lighten(iris, 0.3)
                            slit = key.startswith("chalssak")
                            if inside(x, y, max(0.9, rx * 0.36) if slit else rx * 0.52, ry * 0.72 if slit else ry * 0.56, inward * 0.3, 0.3): c = INK
                        out[y][x] = c
            gx, gy = int(cx - rx * 0.45), int(cy - ry * 0.5)
            for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)):
                if 0 <= gx + dx < N and 0 <= gy + dy < N: out[gy + dy][gx + dx] = (255, 255, 255)
            lx, ly = int(cx + rx * 0.4), int(cy + ry * 0.45)
            if 0 <= lx < N and 0 <= ly < N: out[ly][lx] = (255, 255, 255)
            if e["kind"] == 6 and skin:                 # sharp eyes: the lid cuts the top third, slanting in
                for x in range(int(cx - rx - 1), int(cx + rx + 2)):
                    cut = cy - ry * 0.25 + (x - cx) * inward * 0.35
                    for y in range(int(cy - ry - 2), int(cut)):
                        if 0 <= x < N and 0 <= y < N and out[y][x] is not None and inside(x, y, rx + 1.2, ry + 1.2): out[y][x] = skin
                    if 0 <= x < N and 0 <= int(cut) < N and inside(x, int(cut), rx + 1, ry + 1): out[int(cut)][x] = INK
    for m in MOUTHS.get(key, []):                       # the mouth, drawn as pixels where the picture had it
        cx, cy = fit(*to64(m["x"], m["y"])); hw = max(2.0, m["w"] * K / 4 * sc * 1.4); kind = m["kind"]
        cx, cy = int(round(cx)), int(round(cy))
        def put(x, y, c):
            if 0 <= x < N and 0 <= y < N and out[y][x] is not None: out[y][x] = c
        R2 = int(round(hw))
        if kind in ("smile", "fang", "flat", "cat"):
            for dx in range(-R2, R2 + 1):
                t = dx / max(1, R2)
                if kind == "cat": dy = 0 if abs(dx) % R2 == 0 else 1            # a clean little 'w'
                elif kind == "flat": dy = 0
                else: dy = round(1.4 * (1 - t * t))                              # a smile arc
                put(cx + dx, cy + dy, INK)
                if kind in ("smile", "fang") and abs(t) < 0.65 and R2 >= 3: put(cx + dx, cy + dy + 1, (122, 34, 48))   # a bold, two-pixel smile
            if kind == "fang": put(cx + R2 // 2, cy + 2, (255, 255, 255)); put(cx + R2 // 2, cy + 3, (255, 255, 255))
        elif kind in ("open", "grin"):
            depth = max(2, int(round(hw * 0.9)))
            for dx in range(-R2, R2 + 1):
                t = dx / max(1, R2); h = int(round(depth * (1 - t * t)))
                put(cx + dx, cy, INK)
                for dy in range(1, h + 1): put(cx + dx, cy + dy, (122, 34, 48) if dy < h else INK)
                if h >= 3 and abs(t) < 0.5: put(cx + dx, cy + h - 1, (255, 138, 138))     # tongue
            put(cx - R2 - 1, cy, INK); put(cx + R2 + 1, cy, INK)
            if kind == "grin": put(cx - R2 + 1, cy + 1, (255, 255, 255)); put(cx + R2 - 1, cy + 1, (255, 255, 255))
        elif kind == "o":
            for dy in range(-1, 3):
                for dx in range(-1, 2): put(cx + dx, cy + dy, INK if abs(dx) == 1 or dy in (-1, 2) else (122, 34, 48))
        elif kind == "beak":
            for dy in range(0, 3):
                for dx in range(-R2 + dy, R2 - dy + 1): put(cx + dx, cy + dy - 1, (255, 180, 58) if dy < 2 and abs(dx) < R2 - dy else INK)
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    for y in range(N):
        for x in range(N):
            if out[y][x]: img.putpixel((x, y), tuple(out[y][x]) + (255,))
    img.save(f"{dst}/{key}.png")

for f in sorted(os.listdir(src)):
    if f.endswith(".png"): convert(f[:-4])
