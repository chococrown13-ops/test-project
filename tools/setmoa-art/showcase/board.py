"""Puts every style sample on one sheet: docs/setmoa/concept/claude-styles.png.  python3.13 board.py SCRATCH"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
O = sys.argv[1] + '/'; ST = O + 'styles/'
F = lambda s: ImageFont.truetype('unity/SetmoaSsuksuk/Assets/UI/Fonts/Jua-Regular.ttf', s)
T = 300; COLS = 5; PAD = 24; W = COLS * (T + PAD) + PAD
def fit(im, bg=(255, 250, 240), solid=200):
    im = im.convert('RGBA'); a = np.asarray(im)[..., 3]
    ys, xs = np.where(a > solid)           # ignore faint shadow-catcher pixels when framing
    if len(xs): im = im.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    k = min((T - 30) / im.width, (T - 30) / im.height); im = im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.LANCZOS)
    c = Image.new('RGBA', (T, T), bg + (255,)); c.alpha_composite(im, ((T - im.width) // 2, (T - im.height) // 2)); return c
def box(path, x, y, w, h): return Image.open(path).convert('RGBA').crop((x, y, x + w, y + h)).resize((T, T), Image.LANCZOS)
def keyed(path):
    a = np.asarray(Image.open(path).convert('RGB')).astype(float); r, g, b = a[..., 0], a[..., 1], a[..., 2]
    al = np.clip(1 - (g - np.maximum(r, b) - 25) / 90, 0, 1); al[int(a.shape[0] * .82):, int(a.shape[1] * .82):] = 0
    g2 = np.where(g > np.maximum(r, b), np.maximum(r, b), g)
    return Image.fromarray(np.dstack([r, g2, b, al * 255]).astype(np.uint8), 'RGBA')
d2 = ST + '2d.png'; dz = ST + 'designs.png'
def tile2d(i): return box(d2, 20 + (i % 5) * 360, 10 + (i // 5) * 400, 320, 320)
sections = [
 ('1. 디자인 스타일: 생김새 자체를 다르게', [
   (tile2d(0), '기본 플랫 (지금 게임)'),
   (box('docs/setmoa/concept/hwarumi-hq.png', 10, 20, 780, 780), '공들인 스티커 벡터'),
   *[(box(dz, 20 + i * 360, 10, 320, 320), n) for i, n in enumerate(['말랑 찹쌀떡', '고무호스 옛날 만화', '기하학 플랫', '마스코트형 큰 머리', '낙서 두들'])]]),
 ('2. 같은 그림, 다른 마감 (2D)', [(tile2d(i), n) for i, n in [(1, '다이컷 스티커'), (2, '선화 (색칠공부)'), (3, '실루엣 아이콘'), (4, '크레파스'), (5, '종이 오리기'), (6, '네온사인'), (7, '팝아트 하프톤'), (8, '연필 스케치'), (9, '청사진')]]),
 ('3. 도트 (픽셀 아트)', [(fit(Image.open(ST + f'pixel-{n}.png'), solid=0), l) for n, l in [('16', '16칸 (아주 작은 도트)'), ('32', '32칸 (기본 도트)'), ('64', '64칸 (고해상 도트)'), ('gb', '게임보이 4색')]]),
 ('4. 3D (Blender로 직접 모델링)', [(fit(Image.open(ST + f'gecko-{n}.png')), l) for n, l in [('soft', '말랑 3D 장난감'), ('toon', '만화 3D (셀 셰이딩)'), ('lowpoly', '로우폴리'), ('voxel', '복셀 (마인크래프트풍)'), ('clay', '점토')]]),
 ('5. 그 밖에 만들 수 있는 것', [(fit(Image.open(O + 'ad.png'), (60, 20, 140), solid=0), '광고 배너'), (fit(Image.open(O + 'items.png')), '3D 아이템 (상자, 물약, 수정)'),
   (box('docs/setmoa/concept/ui-theme.png', 0, 0, 540, 1170), '게임 UI 테마'),
   (fit(keyed('docs/setmoa/art-src/dochi-3.png')), 'Gemini 그림 + 내 가공'),
   (fit(Image.open(ST + 'pixel-pal.png'), solid=0), '도트 색 바꾸기 (원소별)')]),
]
rows = sum((len(t) + COLS - 1) // COLS for _, t in sections)
H = 140 + len(sections) * 70 + rows * (T + 60) + 220
S = Image.new('RGB', (W, H), (244, 234, 216)); d = ImageDraw.Draw(S)
d.text((PAD, 40), 'Claude가 직접 만들 수 있는 캐릭터 화풍 (같은 게코 찰싹이로 비교)', font=F(46), fill=(58, 42, 30))
y = 130
for title, tiles in sections:
    d.text((PAD, y), title, font=F(36), fill=(126, 51, 15)); y += 60
    for i, (im, lab) in enumerate(tiles):
        x = PAD + (i % COLS) * (T + PAD)
        if i and i % COLS == 0: y += T + 60
        S.paste(im.convert('RGB'), (x, y)); d.text((x + T // 2, y + T + 12), lab, font=F(26), fill=(58, 42, 30), anchor='ma')
    y += T + 80
d.text((PAD, y), '어려운 것: 손으로 그린 애니메이션 일러스트급 캐릭터 (광고 속 미소녀, 3D 게코 광고 그림 같은 수준).', font=F(30), fill=(160, 50, 40))
d.text((PAD, y + 46), '이런 그림은 Gemini 같은 그림 AI나 일러스트레이터가 그리고, 저는 가공과 게임 적용을 맡는 게 가장 좋아요.', font=F(30), fill=(160, 50, 40))
S.save('docs/setmoa/concept/claude-styles.png'); print(S.size)
