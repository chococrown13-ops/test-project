"""Turns a smooth 256px spirit picture into clean 64x64 pixel art (no blur):
palette of the picture's own colours, each 4x4 block takes its most common colour, a 1-pixel dark outline round the
silhouette, lone pixels removed. python3.13 topixel.py IN_DIR OUT_DIR [N=64]"""
import sys, os
import numpy as np
from PIL import Image
from collections import Counter
src, dst = sys.argv[1], sys.argv[2]; N = int(sys.argv[3]) if len(sys.argv) > 3 else 64
os.makedirs(dst, exist_ok=True)
INK = np.array([43, 24, 16])

def convert(path):
    im = Image.open(path).convert("RGBA").resize((N * 4, N * 4), Image.LANCZOS)
    a = np.asarray(im).astype(int); rgb, al = a[..., :3], a[..., 3]
    opaque = al > 128
    # palette from the picture's own colours (16 is plenty at 64px)
    q = Image.fromarray(rgb.astype(np.uint8)).quantize(colors=18, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal = np.array(q.getpalette()[:18 * 3]).reshape(-1, 3); idx = np.asarray(q)
    out = np.zeros((N, N, 4), np.uint8)
    for y in range(N):
        for x in range(N):
            bo = opaque[y * 4:y * 4 + 4, x * 4:x * 4 + 4]
            if bo.sum() < 7: continue
            bi = idx[y * 4:y * 4 + 4, x * 4:x * 4 + 4][bo]
            # dark line colours win a block if they cover a quarter of it, so thin outlines survive
            cnt = Counter(bi.tolist())
            dark = [c for c in cnt if pal[c].sum() < 200]
            best = max(dark, key=lambda c: cnt[c]) if dark and max(cnt[c] for c in dark) >= 4 else cnt.most_common(1)[0][0]
            bright = [c for c in cnt if pal[c].min() > 225]          # eye glints and sparkles survive too
            if bright and max(cnt[c] for c in bright) >= 3: best = max(bright, key=lambda c: cnt[c])
            out[y, x, :3] = pal[best]; out[y, x, 3] = 255
    filled = out[..., 3] > 0
    # remove lone pixels (no filled neighbour on any side)
    for y in range(N):
        for x in range(N):
            if filled[y, x] and not any(0 <= y + dy < N and 0 <= x + dx < N and filled[y + dy, x + dx] for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                out[y, x] = 0
    filled = out[..., 3] > 0
    # 1-pixel outline outside the silhouette, in ink
    edge = np.zeros_like(filled)
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        edge |= np.roll(filled, (dy, dx), (0, 1))
    edge &= ~filled
    out[edge, :3] = INK; out[edge, 3] = 255
    return Image.fromarray(out, "RGBA")

for f in sorted(os.listdir(src)):
    if f.endswith(".png"): convert(os.path.join(src, f)).save(os.path.join(dst, f))
