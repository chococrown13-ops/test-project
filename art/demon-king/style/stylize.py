"""그림 스타일 후보: units.py가 만든 44x52 시트를 받아 세 가지로 다듬는다.
  A 다듬은 픽셀: 검은 외곽선 → 옆 색의 어두운 색(색 외곽선), 위·왼쪽 가장자리에 윗빛, 아래쪽에 그늘 한 단
  B 고해상도 매끈: A + Scale2x로 2배(88x104), 계단 모서리를 둥글게
  C 스티커: B + 두꺼운 진한 외곽선과 흰 테두리, 채도 조금 올림
python stylize.py <시트.png> <A|B|C> <출력.png>
"""
import sys, colorsys
from PIL import Image

OUT = (0x24, 0x1c, 0x24)   # units.py 외곽선 (#241c24 근처)

def is_out(p): return p[3] > 0 and abs(p[0] - OUT[0]) + abs(p[1] - OUT[1]) + abs(p[2] - OUT[2]) < 40
def shade(p, k):
    h, l, s = colorsys.rgb_to_hls(p[0] / 255, p[1] / 255, p[2] / 255)
    r, g, b = colorsys.hls_to_rgb(h, max(0, min(1, l * k)), min(1, s * (1.1 if k < 1 else 0.95)))
    return (int(r * 255), int(g * 255), int(b * 255), p[3])

def polish(im):
    w, h = im.size; src = im.load(); out = im.copy(); dst = out.load()
    def at(x, y): return src[x, y] if 0 <= x < w and 0 <= y < h else (0, 0, 0, 0)
    for y in range(h):
        for x in range(w):
            p = src[x, y]
            if p[3] == 0: continue
            if is_out(p):   # 색 외곽선: 안쪽 이웃 색을 진하게
                inner = [at(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)) if at(x + dx, y + dy)[3] and not is_out(at(x + dx, y + dy))]
                if inner: dst[x, y] = shade(inner[0], .42)
                continue
            up, left, down = at(x, y - 1), at(x - 1, y), at(x, y + 1)
            if up[3] == 0 or is_out(up) or left[3] == 0 or is_out(left): dst[x, y] = shade(p, 1.16)   # 윗빛
            elif down[3] == 0 or is_out(down): dst[x, y] = shade(p, .86)                             # 아래 그늘
    return out

def scale2x(im):
    w, h = im.size; s = im.load(); out = Image.new('RGBA', (w * 2, h * 2)); d = out.load()
    def at(x, y): return s[min(max(x, 0), w - 1), min(max(y, 0), h - 1)]
    for y in range(h):
        for x in range(w):
            P = s[x, y]; A, B, C, D = at(x, y - 1), at(x + 1, y), at(x - 1, y), at(x, y + 1)
            e0 = C if C == A and C != D and A != B else P
            e1 = A if A == B and A != C and B != D else P
            e2 = C if D == C and D != B and C != A else P
            e3 = B if B == D and B != A and D != C else P
            d[2 * x, 2 * y], d[2 * x + 1, 2 * y], d[2 * x, 2 * y + 1], d[2 * x + 1, 2 * y + 1] = e0, e1, e2, e3
    return out

def sticker(im):
    w, h = im.size; s = im.load(); out = Image.new('RGBA', (w, h)); d = out.load()
    for y in range(h):
        for x in range(w):
            p = s[x, y]
            if p[3]:
                hh, l, ss = colorsys.rgb_to_hls(p[0] / 255, p[1] / 255, p[2] / 255)
                r, g, b = colorsys.hls_to_rgb(hh, l, min(1, ss * 1.18)); d[x, y] = (int(r * 255), int(g * 255), int(b * 255), 255)
    base = out.copy(); bd = base.load()
    for y in range(h):          # 바깥 2px 진한 테두리, 그 바깥 1px 흰 테두리
        for x in range(w):
            if s[x, y][3]: continue
            near = [(dx, dy) for dx in range(-3, 4) for dy in range(-3, 4) if 0 <= x + dx < w and 0 <= y + dy < h and s[x + dx, y + dy][3]]
            if not near: continue
            dist = min(max(abs(dx), abs(dy)) for dx, dy in near)
            if dist <= 2: bd[x, y] = (40, 28, 40, 255)
            elif dist == 3: bd[x, y] = (255, 255, 255, 255)
    return base

if __name__ == '__main__':
    src, mode, dst = sys.argv[1], sys.argv[2], sys.argv[3]
    im = Image.open(src).convert('RGBA')
    im = polish(im)
    if mode in ('B', 'C'): im = scale2x(im)
    if mode == 'C': im = sticker(im)
    im.save(dst)
