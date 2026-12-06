"""Blender 두 렌더(재질 색, 빛)를 합쳐 픽셀 스프라이트로: 재질별 3단 음영 + 1px 외곽선."""
import sys
from PIL import Image
sys.path.insert(0, '.')
from hand_pixel import P, OUT, W, H
d = sys.argv[1]
MIDS = {k: tuple(int(v[1][i:i + 2], 16) for i in (1, 3, 5)) for k, v in P.items()}
def hexc(h): return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))
names = ['idle0', 'idle1', 'walk0', 'walk1', 'walk2', 'walk3']
frames = []
for n in names:
    A = Image.open(f'{d}/b_{n}_albedo.png').convert('RGBA'); L = Image.open(f'{d}/b_{n}_light.png').convert('RGBA')
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for y in range(H):
        for x in range(W):
            sx, sy = x * 4 + 2, y * 4 + 2                        # 4배 렌더의 가운데 점
            r, g, b, a = A.getpixel((sx, sy))
            if a < 128: continue
            key = min(MIDS, key=lambda k: sum((u - v) ** 2 for u, v in zip(MIDS[k], (r, g, b))))
            lv = L.getpixel((sx, sy))[0]
            step = 2 if lv > 170 else 0 if lv < 95 else 1
            im.putpixel((x, y), hexc(P[key][step]) + (255,))
    px = im.load(); out = im.copy(); po = out.load()
    for y in range(H):
        for x in range(W):
            if px[x, y][3] == 0 and any(0 <= x + dx < W and 0 <= y + dy < H and px[x + dx, y + dy][3] for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                po[x, y] = hexc(OUT) + (255,)
    out.save(f'{d}/b_{names.index(n)}.png'); frames.append(out)
sheet = Image.new('RGBA', (W * len(frames), H)); [sheet.paste(f, (i * W, 0)) for i, f in enumerate(frames)]
sheet.save(f'{d}/b_sheet.png')
