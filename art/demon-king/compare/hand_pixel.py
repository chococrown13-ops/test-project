"""마왕 — 방법 A: 코드로 직접 찍은 픽셀 (도형 + 3단 음영 + 1px 외곽선). 44x52, 오른쪽을 보는 3/4."""
import math, sys
from PIL import Image

W, H = 44, 52
OUT = '#2b2630'
P = {
    'hair':  ['#8f8aa8', '#c9c6dc', '#f4f2fb'],
    'skin':  ['#d89a86', '#f2c4ae', '#ffe3d2'],
    'cloak': ['#17141f', '#2a2436', '#40384f'],
    'lining':['#6e1424', '#a82337', '#d84a52'],
    'horn':  ['#1f1a24', '#3a3142', '#5b4f63'],
    'boot':  ['#241b1a', '#3d2c27', '#5a443a'],
    'gold':  ['#9c6a1e', '#e0a93a', '#ffe08a'],
    'staff': ['#3b2414', '#6a4527', '#94683c'],
    'gem':   ['#5b2a8c', '#9b55e0', '#e7c6ff'],
    'eye':   ['#7a0f1c', '#e0323f', '#ffd0d0'],
}

def blank(): return [[None] * W for _ in range(H)]

def ellipse(cx, cy, rx, ry):
    return {(x, y) for y in range(H) for x in range(W) if ((x + .5 - cx) / rx) ** 2 + ((y + .5 - cy) / ry) ** 2 <= 1}

def poly(pts):
    s = set()
    for y in range(H):
        for x in range(W):
            px, py, inside = x + .5, y + .5, False
            for i in range(len(pts)):
                (x1, y1), (x2, y2) = pts[i], pts[i - 1]
                if (y1 > py) != (y2 > py) and px < (x2 - x1) * (py - y1) / (y2 - y1) + x1: inside = not inside
            if inside: s.add((x, y))
    return s

def rect(x, y, w, h): return {(i, j) for i in range(x, x + w) for j in range(y, y + h)}

def line(pts, r):
    s = set()
    for (x1, y1, r1), (x2, y2, r2) in zip(pts, pts[1:]):
        for k in range(41):
            t = k / 40; cx, cy, rr = x1 + (x2 - x1) * t, y1 + (y2 - y1) * t, r1 + (r2 - r1) * t
            s |= ellipse(cx, cy, max(rr, .55), max(rr, .55))
    return s

def paint(img, shape, ramp, light=(-.6, -.8), hard=.3):
    """3단 음영: 왼쪽 위에서 오는 빛. 모양의 상자 안 위치로 밝기를 정함."""
    if not shape: return
    xs = [p[0] for p in shape]; ys = [p[1] for p in shape]
    cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    hw, hh = max(1, (max(xs) - min(xs)) / 2), max(1, (max(ys) - min(ys)) / 2)
    for (x, y) in shape:
        nx, ny = (x - cx) / hw, (y - cy) / hh
        t = nx * light[0] + ny * light[1]
        c = ramp[2] if t > hard else ramp[0] if t < -hard * 1.3 else ramp[1]
        img[y][x] = c

def frame(bob=0, step=0, sway=0):
    img = blank()
    b = bob
    # 다리와 장화 (망토 아래)
    lx, rx = 17 + step, 24 - step
    paint(img, rect(lx, 42 + b, 4, 6 - b) | rect(lx - 1, 47, 5, 2), P['boot'])
    paint(img, rect(rx, 42 + b, 4, 6 - b) | rect(rx, 47, 5, 2), P['boot'])
    # 망토: 어깨에서 아래로 넓어짐, 아래 끝이 걸음에 따라 흔들림
    cloak = poly([(13, 26 + b), (31, 26 + b), (35 + sway, 46), (30 + sway, 45), (25 + sway, 46), (19 + sway, 45), (8 + sway, 46)])
    paint(img, cloak, P['cloak'])
    # 앞섶의 붉은 안감
    paint(img, poly([(22, 27 + b), (26, 27 + b), (29 + sway, 45), (21 + sway, 45)]), P['lining'], light=(.6, -.8))
    # 높은 깃
    paint(img, poly([(12, 21 + b), (17, 27 + b), (14, 28 + b)]) | poly([(32, 20 + b), (27, 27 + b), (30, 28 + b)]), P['lining'], light=(.6, -.8))
    # 손과 지팡이
    paint(img, line([(35, 22 + b, .9), (35, 49, .9)], 1), P['staff'])
    paint(img, ellipse(35.5, 19.5 + b, 2.6, 2.6), P['gem'])
    paint(img, rect(32, 32 + b, 3, 3), P['skin'])
    # 걸쇠
    paint(img, rect(21, 26 + b, 4, 2), P['gold'])
    # 뿔 (머리카락 뒤)
    # 뿔: 옆으로 뻗었다가 위로 말려 올라감
    paint(img, line([(14, 9 + b, 1.9), (9, 7 + b, 1.5), (7, 3 + b, 1.0), (9, 0 + b, .5)], 1), P['horn'])
    paint(img, line([(30, 8 + b, 1.9), (35, 6 + b, 1.5), (37, 2 + b, 1.0), (35, 0 + b, .5)], 1), P['horn'])
    # 머리: 뒷머리 → 얼굴 → 앞머리
    paint(img, ellipse(22, 14 + b, 12.5, 10.5), P['hair'])
    paint(img, ellipse(23.5, 18.5 + b, 8.2, 6.4), P['skin'], hard=.45)
    fringe = poly([(12, 12 + b), (33, 11 + b), (32, 17 + b), (29, 14 + b), (27, 17 + b), (24, 14 + b), (21, 17 + b), (18, 14 + b), (15, 18 + b)])
    paint(img, fringe, P['hair'])
    # 옆머리 (얼굴 양옆으로 내려옴)
    paint(img, poly([(11, 14 + b), (15, 14 + b), (15, 24 + b), (12, 21 + b)]), P['hair'])
    paint(img, poly([(31, 13 + b), (34, 14 + b), (33, 21 + b), (31, 22 + b)]), P['hair'])
    # 머리카락 결: 앞머리 갈래 사이와 뒷머리 아래쪽에 어두운 선
    for (x0, y0, x1, y1) in ((18, 12, 18, 15), (24, 12, 24, 15), (29, 11, 29, 14), (14, 16, 13, 20), (32, 15, 32, 19)):
        for k in range(5):
            x, y = round(x0 + (x1 - x0) * k / 4), round(y0 + (y1 - y0) * k / 4) + b
            if img[y][x] in P['hair']: img[y][x] = P['hair'][0]
    for x in range(13, 32):                                    # 정수리 광택 띠
        y = 7 + b + (abs(x - 21) // 4)
        if img[y][x] in P['hair'] and x % 3 != 0: img[y][x] = P['hair'][2]
    # 눈: 2x3 빨간 눈, 위쪽에 하이라이트 하나
    for ex in (19, 25):
        for y in range(18, 21):
            for x in range(ex, ex + 2):
                img[y + b][x] = P['eye'][1] if y > 18 else P['eye'][0]
        img[18 + b][ex] = P['eye'][2]
    img[22 + b][23] = '#9c4a46'                        # 입
    img[21 + b][18] = img[21 + b][28] = '#f0a8a0'      # 볼
    # 외곽선: 바깥쪽 1px만 (안쪽 경계는 색 차이로)
    out = [row[:] for row in img]
    for y in range(H):
        for x in range(W):
            if img[y][x] is None and any(0 <= x + dx < W and 0 <= y + dy < H and img[y + dy][x + dx] for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                out[y][x] = OUT
    return out

def to_png(f, path=None):
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for y in range(H):
        for x in range(W):
            if f[y][x]: im.putpixel((x, y), tuple(int(f[y][x][i:i + 2], 16) for i in (1, 3, 5)) + (255,))
    if path: im.save(path)
    return im

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else '.'
    idle = [frame(0), frame(1)]
    walk = [frame(0, 2, 1), frame(1, 0, 0), frame(0, -2, -1), frame(1, 0, 0)]
    frames = [to_png(f) for f in idle + walk]
    for i, im in enumerate(frames): im.save(f'{out}/a_{i}.png')
    sheet = Image.new('RGBA', (W * len(frames), H)); [sheet.paste(im, (i * W, 0)) for i, im in enumerate(frames)]
    sheet.save(f'{out}/a_sheet.png')
