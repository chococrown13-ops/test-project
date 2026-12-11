"""대타 용사는 마왕 — 동료 6 + 적 4 스프라이트 (방법 A: 코드로 찍은 픽셀).
각 캐릭터는 부위(몸, 머리, 장비)를 도형으로 그리고 재질별 3단 음영 + 바깥 1px 외곽선.
프레임: idle0, idle1, atk0(준비), atk1(휘두름), hit — 44x52, 오른쪽을 봄(적은 Unity에서 뒤집음).
python units.py <outdir>   → <id>.png (5프레임 가로 시트) + preview.png
"""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'compare'))
from hand_pixel import ellipse, poly, rect, line, paint, W, H, OUT, P as KP
from PIL import Image

R = {  # 재질 램프 (어둠, 가운데, 밝음)
    'skin': ['#d89a86', '#f2c4ae', '#ffe3d2'], 'skin_g': ['#4d6b4a', '#6f9468', '#9cc28e'], 'skin_l': ['#8fb88a', '#bfe0b0', '#ecffe0'],
    'steel': ['#4f5a6b', '#8a97a8', '#d2dbe6'], 'blue': ['#22355a', '#35558a', '#5b80b8'], 'red': ['#6e1424', '#a82337', '#d84a52'],
    'gold': ['#9c6a1e', '#e0a93a', '#ffe08a'], 'brown': ['#3b2414', '#6a4527', '#94683c'], 'leather': ['#4a2e1c', '#7a5032', '#a87a50'],
    'beard': ['#8a3c16', '#c8642a', '#f0a050'], 'purple': ['#3a2457', '#5c3a8a', '#8c64c0'], 'hairb': ['#3b2a20', '#5e4232', '#8a6650'],
    'orb': ['#1e5a9c', '#4aa0e8', '#c8ecff'], 'hood': ['#1e1c22', '#34303c', '#4e4858'], 'dagger': ['#5a6270', '#a8b2c0', '#eef3f8'],
    'leaf': ['#2e5a2a', '#4f8a3c', '#8cc860'], 'dress': ['#a8c8a0', '#dcefd2', '#ffffff'], 'flower': ['#c0507a', '#f08aac', '#ffd0e0'],
    'flame': ['#b0401a', '#f08a2a', '#ffe070'], 'slime': ['#2a6a7a', '#3fa4b0', '#a8ecec'], 'gob': ['#4a6a2a', '#6f9a3a', '#a8d060'],
    'bone': ['#a8a090', '#dcd6c4', '#fffaee'], 'armor_d': ['#1e1a24', '#353042', '#544c66'], 'rust': ['#5a3020', '#8a4a2a', '#b8703c'],
    'rock': ['#3a2c28', '#5e4a40', '#86706a'], 'lava': ['#b02a10', '#f06a1a', '#ffd060'], 'boot': ['#241b1a', '#3d2c27', '#5a443a'],
    'cloth': ['#5a4a3a', '#8a7458', '#b8a080'],
    'fur': ['#4a2e18', '#7a5030', '#a8784a'], 'muzzle': ['#a8885a', '#d8bc8c', '#f4e2c0'], 'ice': ['#3a7aa8', '#8cc8ec', '#e8f8ff'],
    'frost': ['#2a4a7a', '#4a78b8', '#9cc4ec'], 'silver': ['#8a96a8', '#c8d2e0', '#ffffff'], 'vine': ['#2a4a1e', '#3f6e2a', '#6aa040'],
    'thorn': ['#5a3a20', '#8a5a30', '#c08a50'], 'wolfi': ['#6a7a90', '#a8b8cc', '#e8f0fa'], 'wisp': ['#4a9ad0', '#9ad8f8', '#ffffff'],
    'grey': ['#6a6a70', '#a8a8b0', '#e4e4ea'], 'shadow': ['#1e1430', '#3a2658', '#6a4a9a'], 'glow': ['#6a3ab0', '#a070f0', '#e0c8ff'],
    'bandana': ['#7a1a1a', '#b83030', '#e86050'], 'sheet': ['#b8c4d8', '#e4ecf6', '#ffffff'], 'orange': ['#a8541e', '#e8893a', '#ffc070'],
    'teal': ['#1e6a6a', '#2fa0a0', '#7ad8d0'],
    'wing': ['#b8c8e0', '#e8f0fc', '#ffffff'], 'bolt': ['#c08a10', '#f8d040', '#fff8c0'], 'cloud': ['#a8b8d0', '#dce6f4', '#ffffff'],
    'storm': ['#3a4a6a', '#5a6e98', '#8ea4cc'], 'marble': ['#b8b0a0', '#e8e2d4', '#ffffff'], 'ogre': ['#4a5a3a', '#6e8458', '#9cb07a'], 'bat': ['#2a1e3a', '#4a3666', '#7a5e9a'],
}
EYE = '#2b2630'

def canvas(): return [[None] * W for _ in range(H)]

def eyes(img, x1, x2, y, color=EYE, h=2, shine=True, squint=False):
    for ex in (x1, x2):
        for yy in range(y, y + (1 if squint else h)):
            for xx in (ex, ex + 1):
                if 0 <= yy < H: img[yy][xx] = color
        if shine and not squint: img[y][ex + 1] = '#ffffff'

def outline(img):
    out = [r[:] for r in img]
    for y in range(H):
        for x in range(W):
            if img[y][x] is None and any(0 <= x + dx < W and 0 <= y + dy < H and img[y + dy][x + dx] for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                out[y][x] = OUT
    return out

# ---------------------------------------------------------------- shared chibi body (2.5 heads), facing right
def body(img, o, skin, torso, legs='boot', b=0, dx=0, wide=0, short=0):
    """o: pose dict. torso ramp, skin ramp. Returns head centre."""
    hx, hy = 22 + dx, 15 + b + short
    paint(img, rect(17 + dx - wide, 42 + short, 4, 6 - short) | rect(16 + dx - wide, 47, 5, 2), R[legs])
    paint(img, rect(24 + dx + wide, 42 + short, 4, 6 - short) | rect(24 + dx + wide, 47, 5, 2), R[legs])
    paint(img, poly([(15 + dx - wide, 25 + b + short), (30 + dx + wide, 25 + b + short), (32 + dx + wide, 44), (13 + dx - wide, 44)]), R[torso])
    paint(img, ellipse(hx, hy, 10, 9), R[skin], hard=.45)
    return hx, hy

POSES = {
    'idle0': dict(b=0, dx=0, arm=0, hit=False), 'idle1': dict(b=1, dx=0, arm=0, hit=False),
    'atk0': dict(b=0, dx=-1, arm=-1, hit=False), 'atk1': dict(b=0, dx=3, arm=1, hit=False),
    'hit': dict(b=0, dx=-3, arm=0, hit=True),
}

def weapon_swing(arm, x, y):
    """where a held weapon's tip goes: raised back (-1), rest (0), thrust forward (1)."""
    return {-1: (x - 6, y - 12), 0: (x + 2, y - 10), 1: (min(x + 8, 40), y - 3)}[arm]

# ---------------------------------------------------------------- the ten
def guard(img, o):
    b, dx = o['b'], o['dx']
    # big shield behind the body's front side
    hx, hy = body(img, o, 'skin', 'blue', b=b, dx=dx)
    paint(img, ellipse(hx, hy - 3, 11, 8) - rect(0, hy - 1 + 0, W, H), R['steel'])        # helmet dome
    paint(img, rect(hx - 11, hy - 2, 22, 2), R['steel'])                                       # brim
    paint(img, rect(hx - 1, hy - 12, 2, 4), R['red'])                                          # crest
    eyes(img, hx - 4, hx + 2, hy + 1, squint=o['hit'])
    paint(img, rect(20 + dx, 30 + b, 6, 9), R['gold'])                                          # tabard badge
    tx, ty = weapon_swing(o['arm'], 32 + dx, 30 + b)
    paint(img, line([(30 + dx, 40 + b, .7), (tx, ty, .6)], 1), R['brown'])                    # spear
    paint(img, poly([(tx - 2, ty + 2), (tx + 2, ty - 2), (tx + 1, ty + 3)]), R['steel'])
    paint(img, poly([(8 + dx, 27 + b), (17 + dx, 27 + b), (17 + dx, 38 + b), (12 + dx, 43 + b), (8 + dx, 38 + b)]), R['steel'])
    paint(img, rect(11 + dx, 30 + b, 3, 8), R['gold'])

def dwarf(img, o):
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'skin', 'leather', b=b, dx=dx, wide=2, short=3)
    paint(img, ellipse(hx, hy - 4, 10, 6) - rect(0, hy - 2, W, H), R['brown'])               # cap
    paint(img, poly([(hx - 9, hy + 1), (hx + 9, hy + 1), (hx + 6, hy + 13), (hx, hy + 16), (hx - 6, hy + 13)]), R['beard'])
    eyes(img, hx - 4, hx + 2, hy - 1, squint=o['hit'])
    paint(img, rect(hx - 2, hy + 1, 4, 2), R['skin'])                                          # nose
    tx, ty = weapon_swing(o['arm'], 32 + dx, 32 + b)
    paint(img, line([(29 + dx, 40 + b, .8), (tx, ty, .8)], 1), R['brown'])
    paint(img, ellipse(tx, ty, 4, 3), R['steel'])                                               # hammer head

def captain(img, o):
    b, dx = o['b'], o['dx']
    paint(img, poly([(14 + dx, 26 + b), (24 + dx, 26 + b), (20 + dx, 46), (9 + dx, 46)]), R['red'])   # cape
    hx, hy = body(img, o, 'skin', 'steel', b=b, dx=dx)
    paint(img, ellipse(hx, hy - 3, 11, 8) - rect(0, hy - 1, W, H), R['steel'])
    paint(img, line([(hx - 2, hy - 10, 1.4), (hx - 8, hy - 14, 1.6), (hx - 13, hy - 10, 1.2)], 1), R['red'])   # plume
    paint(img, rect(hx - 11, hy - 2, 22, 2), R['steel'])
    eyes(img, hx - 4, hx + 2, hy + 1, squint=o['hit'])
    paint(img, rect(hx - 5, hy + 5, 10, 1), R['skin'])
    tx, ty = weapon_swing(o['arm'], 32 + dx, 30 + b)
    paint(img, line([(30 + dx, 36 + b, .9), (tx, ty, .8)], 1), R['dagger'])                   # sword
    paint(img, ellipse(tx, ty, 2.2, 2.2), R['flame'])                                           # flame tip
    paint(img, rect(28 + dx, 34 + b, 5, 2), R['gold'])

def mage(img, o):
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'skin', 'purple', b=b, dx=dx)
    paint(img, ellipse(hx - 1, hy - 1, 10, 6) - rect(0, hy + 2, W, H), R['hairb'])
    paint(img, ellipse(hx, hy - 3, 15, 3), R['purple'])                                        # brim
    paint(img, poly([(hx - 7, hy - 4), (hx + 7, hy - 4), (hx + 3, hy - 14), (hx - 6, hy - 19)]), R['purple'])   # cone, bent back
    paint(img, rect(hx - 7, hy - 6, 14, 2), R['gold'])
    eyes(img, hx - 4, hx + 2, hy + 1, squint=o['hit'])
    tx, ty = weapon_swing(o['arm'], 33 + dx, 28 + b)
    paint(img, line([(31 + dx, 47, .8), (tx, ty, .8)], 1), R['brown'])
    paint(img, ellipse(tx, ty - 1, 2.8, 2.8), R['orb'])

def imp(img, o):
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'skin_g', 'hood', b=b + 2, dx=dx, short=2)
    paint(img, ellipse(hx, hy - 1, 11, 10) - ellipse(hx + 2, hy + 3, 8, 7), R['hood'])        # hood around the face
    paint(img, line([(hx + 4, hy - 9, 1.4), (hx + 7, hy - 14, .6)], 1), R['bone'])            # one small horn
    eyes(img, hx - 3, hx + 3, hy + 2, color='#f0c020', squint=o['hit'])
    paint(img, rect(hx, hy + 6, 4, 1), R['skin_g'])
    tx, ty = weapon_swing(o['arm'], 31 + dx, 34 + b)
    paint(img, line([(30 + dx, 38 + b, .8), (tx, ty, .6)], 1), R['dagger'])

def sprite_(img, o):
    b, dx = o['b'], o['dx']
    paint(img, ellipse(9 + dx, 30 + b, 5, 8) | ellipse(35 + dx, 30 + b, 5, 8), R['skin_l'])   # little wings of light
    hx, hy = body(img, o, 'skin_l', 'dress', legs='leaf', b=b, dx=dx)
    paint(img, ellipse(hx, hy - 2, 11, 7) - rect(0, hy + 1, W, H), R['leaf'])                # leafy hair
    for k in range(-2, 3): paint(img, ellipse(hx + k * 4, hy - 8 - abs(k), 2, 3), R['leaf'])
    paint(img, ellipse(hx - 5, hy - 7, 2.2, 2.2), R['flower'])
    eyes(img, hx - 4, hx + 2, hy + 1, color='#2e5a2a', squint=o['hit'])
    tx, ty = weapon_swing(o['arm'], 32 + dx, 30 + b)
    paint(img, line([(31 + dx, 44 + b, .7), (tx, ty, .7)], 1), R['leaf'])
    paint(img, ellipse(tx, ty, 2.6, 2.6), R['flower'])

def slime(img, o):
    b, dx = o['b'], o['dx']
    squash = 1 if b else 0
    paint(img, ellipse(22 + dx, 38 + squash, 14 + squash, 11 - squash) | rect(8 + dx, 40, 28, 9), R['slime'])
    paint(img, ellipse(17 + dx, 33, 3, 2), ['#ffffff'] * 3)
    eyes(img, 21 + dx, 27 + dx, 36 + squash, squint=o['hit'], h=3)

def archer(img, o):
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'gob', 'cloth', b=b + 2, dx=dx, short=2)
    paint(img, poly([(hx - 10, hy - 1), (hx - 16, hy - 5), (hx - 9, hy + 3)]) | poly([(hx + 9, hy - 2), (hx + 15, hy - 6), (hx + 9, hy + 2)]), R['gob'])  # ears
    paint(img, ellipse(hx, hy - 3, 10, 6) - rect(0, hy, W, H), R['leather'])
    eyes(img, hx - 3, hx + 3, hy + 1, color='#c02020', squint=o['hit'])
    bx = 33 + dx + (2 if o['arm'] == 1 else 0)
    paint(img, line([(bx, 24 + b, .7), (bx + 4, 33 + b, .7), (bx, 42 + b, .7)], 1), R['brown'])   # bow
    if o['arm'] != 1: paint(img, line([(bx, 24 + b, .4), (bx - 3 if o['arm'] == -1 else bx, 33 + b, .4), (bx, 42 + b, .4)], 1), ['#e8e0d0'] * 3)

def bones(img, o):
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'bone', 'armor_d', b=b, dx=dx)
    for x in (hx - 5, hx + 2):                                                                 # eye sockets
        for y in range(hy, hy + 3):
            img[y][x] = img[y][x + 1] = img[y][x + 2] = '#1a1418'
    img[hy + 1][hx - 4] = img[hy + 1][hx + 3] = '#e03040'
    for x in range(hx - 4, hx + 5, 2): img[hy + 6][x] = '#1a1418'                              # teeth
    paint(img, ellipse(hx, hy - 6, 9, 4) - rect(0, hy - 4, W, H), R['armor_d'])
    tx, ty = weapon_swing(o['arm'], 32 + dx, 30 + b)
    paint(img, line([(30 + dx, 38 + b, 1), (tx, ty, .9)], 1), R['rust'])

def golem(img, o):
    b, dx = o['b'], o['dx']
    paint(img, ellipse(22 + dx, 32 + b, 17, 15) | rect(8 + dx, 40, 28, 9), R['rock'])
    paint(img, ellipse(24 + dx, 17 + b, 9, 8), R['rock'])
    for (x1, y1, x2, y2) in ((14, 28, 20, 36), (26, 30, 31, 40), (18, 40, 24, 46), (12, 36, 15, 44)):   # lava cracks
        paint(img, line([(x1 + dx, y1 + b, .6), (x2 + dx, y2 + b, .6)], 1), R['lava'])
    eyes(img, 21 + dx, 27 + dx, 16 + b, color='#ffb020', squint=o['hit'])
    fx = 36 + dx + (4 if o['arm'] == 1 else -2 if o['arm'] == -1 else 0)
    paint(img, ellipse(fx, 33 + b, 6, 6), R['rock'])                                           # fist
    paint(img, ellipse(fx, 33 + b, 2, 2), R['lava'])

def bosscaptain(img, o):
    # 불꽃 조각에 휘둘린 경비대장: 갑옷이 그을리고 불꽃이 번진 모습
    captain(img, o)
    for y in range(H):
        for x in range(W):
            c = img[y][x]
            if c in R['steel']: img[y][x] = ['#3a1a16', '#6e2a1c', '#a8482a'][R['steel'].index(c)]
            elif c in R['skin']: img[y][x] = ['#b0705a', '#d89a7a', '#f0c0a0'][R['skin'].index(c)]
    b, dx = o['b'], o['dx']
    for k in range(5): paint(img, ellipse(12 + k * 5 + dx, 24 + (k % 2) * 3 + b, 1.6, 2.4), R['flame'])
    eyes(img, 18 + dx, 24 + dx, 16 + b, color='#ffb020', squint=o['hit'])

def watcher(img, o):
    # 여신의 감시자: 작은 천사 (후광, 날개, 하얀 옷)
    b, dx = o['b'], o['dx']
    paint(img, ellipse(10 + dx, 28 + b, 7, 10) | ellipse(34 + dx, 28 + b, 7, 10), R['dress'])
    hx, hy = body(img, o, 'skin', 'dress', legs='dress', b=b, dx=dx)
    paint(img, ellipse(hx, hy - 3, 11, 7) - rect(0, hy + 1, W, H), R['gold'])
    paint(img, ellipse(hx - 9, hy + 3, 3, 6) | ellipse(hx + 9, hy + 3, 3, 6), R['gold'])
    ring = ellipse(hx, hy - 12, 7, 2.2) - ellipse(hx, hy - 12, 5, 1.2)
    paint(img, ring, R['gold'])
    eyes(img, hx - 4, hx + 2, hy + 1, color='#3a6ab0', squint=o['hit'])

def elf(img, o):
    # 엘프 궁수: 긴 귀, 금발 포니테일, 초록 망토, 큰 활
    b, dx = o['b'], o['dx']
    paint(img, poly([(14 + dx, 26 + b), (22 + dx, 26 + b), (18 + dx, 46), (9 + dx, 46)]), R['leaf'])
    hx, hy = body(img, o, 'skin', 'leaf', b=b, dx=dx)
    paint(img, poly([(hx - 9, hy), (hx - 17, hy - 6), (hx - 10, hy + 3)]) | poly([(hx + 9, hy - 1), (hx + 16, hy - 7), (hx + 9, hy + 2)]), R['skin'])
    paint(img, ellipse(hx, hy - 3, 11, 7) - rect(0, hy + 1, W, H), R['gold'])
    paint(img, line([(hx - 9, hy - 3, 1.8), (hx - 14, hy + 4, 1.4), (hx - 12, hy + 10, .8)], 1), R['gold'])   # 포니테일
    eyes(img, hx - 4, hx + 2, hy + 1, color='#2e6a3a', squint=o['hit'])
    bx = 33 + dx + (2 if o['arm'] == 1 else 0)
    paint(img, line([(bx, 22 + b, .8), (bx + 5, 33 + b, .8), (bx, 44 + b, .8)], 1), R['brown'])
    if o['arm'] != 1: paint(img, line([(bx, 22 + b, .4), (bx - 4 if o['arm'] == -1 else bx, 33 + b, .4), (bx, 44 + b, .4)], 1), ['#e8e0d0'] * 3)

def wolf(img, o):
    # 늑대 수인: 회색 털, 뾰족 귀, 주둥이, 발톱
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'steel', 'leather', b=b, dx=dx, wide=1)
    paint(img, poly([(hx - 8, hy - 4), (hx - 6, hy - 14), (hx - 2, hy - 6)]) | poly([(hx + 3, hy - 6), (hx + 7, hy - 14), (hx + 9, hy - 4)]), R['steel'])
    paint(img, ellipse(hx + 5, hy + 4, 6, 4), R['bone'])                                   # 주둥이
    img[hy + 2][hx + 9] = img[hy + 2][hx + 10] = '#2b2630'                                 # 코
    eyes(img, hx - 4, hx + 1, hy - 1, color='#f0c020', squint=o['hit'])
    tx, ty = weapon_swing(o['arm'], 31 + dx, 32 + b)
    for k in range(3): paint(img, line([(tx - 2 + k * 2, ty, .5), (tx + k * 2, ty - 4, .4)], 1), R['bone'])   # 발톱
    paint(img, ellipse(30 + dx, 34 + b, 3, 3), R['steel'])

def bear(img, o):
    # 졸린 숲지기 곰 수인 우르: 둥근 귀, 큰 몸, 졸린 눈, 통나무 몽둥이
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'fur', 'leaf', b=b, dx=dx, wide=2)
    paint(img, ellipse(hx - 8, hy - 8, 3.5, 3.5) | ellipse(hx + 7, hy - 8, 3.5, 3.5), R['fur'])   # 귀
    paint(img, ellipse(hx + 3, hy + 4, 5, 3.5), R['muzzle'])
    img[hy + 2][hx + 6] = img[hy + 2][hx + 7] = '#2b2630'
    eyes(img, hx - 5, hx + 1, hy - 1, squint=True)                                         # 늘 졸린 눈
    tx, ty = weapon_swing(o['arm'], 32 + dx, 30 + b)
    paint(img, line([(29 + dx, 42 + b, 1.6), (tx, ty, 2.2)], 1), R['thorn'])                # 통나무
    paint(img, ellipse(tx, ty, 2.4, 2.4), R['muzzle'])

def elder(img, o):
    # 얼음꽃 장로 엘레시아: 긴 은발, 긴 귀, 서리 로브, 얼음꽃 지팡이
    b, dx = o['b'], o['dx']
    paint(img, poly([(14 + dx, 26 + b), (31 + dx, 26 + b), (34 + dx, 48), (11 + dx, 48)]), R['frost'])   # 긴 로브
    hx, hy = body(img, o, 'skin', 'frost', legs='frost', b=b, dx=dx)
    paint(img, poly([(hx - 9, hy), (hx - 17, hy - 6), (hx - 10, hy + 3)]) | poly([(hx + 9, hy - 1), (hx + 16, hy - 7), (hx + 9, hy + 2)]), R['skin'])
    paint(img, ellipse(hx, hy - 3, 11, 7) - rect(0, hy + 1, W, H), R['silver'])
    paint(img, rect(hx - 11, hy - 1, 4, 16) | rect(hx + 7, hy - 1, 3, 12), R['silver'])      # 늘어진 은발
    paint(img, rect(hx - 6, hy - 9, 12, 2), R['ice'])                                       # 얼음 관
    paint(img, rect(hx - 7, 25 + b, 14, 3), R['silver'])                                    # 은빛 옷깃
    eyes(img, hx - 4, hx + 2, hy + 1, color='#3a7ab0', squint=o['hit'])
    tx, ty = weapon_swing(o['arm'], 33 + dx, 28 + b)
    paint(img, line([(31 + dx, 47, .8), (tx, ty, .8)], 1), R['silver'])
    for k in range(4): paint(img, ellipse(tx + (-2, 2, 0, 0)[k], ty + (0, 0, -2, 2)[k] - 1, 1.6, 1.6), R['ice'])   # 얼음꽃

def thorn(img, o):
    # 가시 덩굴: 덩굴 몸통, 가시, 붉은 눈
    b, dx = o['b'], o['dx']
    paint(img, ellipse(22 + dx, 36 + b, 12, 12) | rect(12 + dx, 40, 20, 9), R['vine'])
    for (x, y) in ((10, 30), (34, 28), (16, 24), (28, 22), (22, 46), (36, 40)):
        paint(img, poly([(x + dx - 2, y + b), (x + dx + 2, y + b), (x + dx, y + b - 4)]), R['thorn'])
    tx, ty = weapon_swing(o['arm'], 32 + dx, 34 + b)
    paint(img, line([(28 + dx, 36 + b, 1.2), (tx, ty, .8)], 1), R['vine'])                   # 채찍 덩굴
    eyes(img, 18 + dx, 24 + dx, 33 + b, color='#e04040', squint=o['hit'])

def frostwolf(img, o):
    # 서리 늑대: 네발, 하얀 털, 얼음 갈기
    b, dx = o['b'], o['dx']
    paint(img, ellipse(20 + dx, 36 + b, 13, 7), R['wolfi'])                                  # 몸
    for x in (10, 16, 24, 30): paint(img, rect(x + dx, 40 + b, 3, 8 - b), R['wolfi'])        # 다리
    lunge = 4 if o['arm'] == 1 else -2 if o['arm'] == -1 else 0
    paint(img, ellipse(33 + dx + lunge, 29 + b, 7, 6), R['wolfi'])                           # 머리
    paint(img, poly([(30 + dx + lunge, 25 + b), (32 + dx + lunge, 18 + b), (35 + dx + lunge, 24 + b)]), R['wolfi'])
    paint(img, ellipse(39 + dx + lunge, 31 + b, 3.5, 2.5), R['silver'])
    for k in range(4): paint(img, poly([(14 + k * 5 + dx, 30 + b), (17 + k * 5 + dx, 30 + b), (15 + k * 5 + dx, 25 + b)]), R['ice'])   # 얼음 갈기
    eyes(img, 33 + dx + lunge, 40, 27 + b, color='#40b0f0', squint=o['hit'], h=1)

def wisp(img, o):
    # 얼음 도깨비불: 떠 있는 차가운 불꽃
    b, dx = o['b'], o['dx']
    yy = 30 + b * 2
    paint(img, ellipse(22 + dx, yy, 9, 10), R['wisp'])
    paint(img, poly([(14 + dx, yy - 4), (22 + dx, yy - 20), (30 + dx, yy - 4)]), R['wisp'])
    paint(img, ellipse(22 + dx, yy + 2, 5, 5), ['#bfe8ff', '#ffffff', '#ffffff'])
    eyes(img, 18 + dx, 24 + dx, yy, color='#2a5a8a', squint=o['hit'])

def bosselder(img, o):
    # 서리 조각에 휘둘린 장로: 차갑게 질린 얼굴, 얼음 조각이 둘러쌈
    elder(img, o)
    for y in range(H):
        for x in range(W):
            c = img[y][x]
            if c in R['frost']: img[y][x] = ['#1a2440', '#2c3a6a', '#4a5e9a'][R['frost'].index(c)]
            elif c in R['skin']: img[y][x] = ['#8aa0b8', '#b8cce0', '#e0ecf8'][R['skin'].index(c)]
    b, dx = o['b'], o['dx']
    for k in range(5): paint(img, poly([(8 + k * 7 + dx, 22 + (k % 2) * 4 + b), (11 + k * 7 + dx, 22 + (k % 2) * 4 + b), (9 + k * 7 + dx, 16 + (k % 2) * 4 + b)]), R['ice'])
    eyes(img, 18 + dx, 24 + dx, 16 + b, color='#60d0ff', squint=o['hit'])


# ---------------------------------------------------------------- 4장 국경 요새, 5장 그림자 숲길·폐허 마왕성
def veteran(img, o):
    # 은퇴한 대검사 베른: 회색 머리와 수염, 뺨의 흉터, 낡은 갑옷과 갈색 망토, 커다란 대검
    b, dx = o['b'], o['dx']
    paint(img, poly([(13 + dx, 26 + b), (24 + dx, 26 + b), (21 + dx, 47), (9 + dx, 47)]), R['leather'])   # 망토
    hx, hy = body(img, o, 'skin', 'steel', b=b, dx=dx, wide=1)
    paint(img, ellipse(hx, hy - 4, 10, 6) - rect(0, hy - 2, W, H), R['grey'])                # 짧은 회색 머리
    paint(img, poly([(hx - 8, hy + 3), (hx + 8, hy + 3), (hx + 5, hy + 10), (hx, hy + 12), (hx - 5, hy + 10)]), R['grey'])   # 수염
    eyes(img, hx - 4, hx + 2, hy, squint=o['hit'])
    paint(img, line([(hx + 5, hy - 3, .5), (hx + 7, hy + 2, .5)], 1), ['#a85a4a'] * 3)        # 흉터
    paint(img, rect(18 + dx, 31 + b, 10, 3), R['leather'])                                     # 허리띠
    tx, ty = weapon_swing(o['arm'], 33 + dx, 28 + b)
    paint(img, line([(29 + dx, 40 + b, 1.4), (tx, ty, 1.2)], 1), R['silver'])                # 대검 날
    paint(img, rect(27 + dx, 37 + b, 7, 2), R['gold'])                                          # 손잡이 가드

def general(img, o):
    # 옛 마왕군 장군 모르가: 뿔 달린 검은 투구, 그림자 갑옷, 보라 망토, 큰 방패
    b, dx = o['b'], o['dx']
    paint(img, poly([(13 + dx, 26 + b), (25 + dx, 26 + b), (22 + dx, 48), (8 + dx, 48)]), R['purple'])   # 망토
    hx, hy = body(img, o, 'skin_g', 'armor_d', b=b, dx=dx, wide=2)
    paint(img, ellipse(hx, hy - 1, 11, 9) - ellipse(hx + 3, hy + 3, 7, 4), R['armor_d'])      # 투구 (얼굴 틈)
    paint(img, line([(hx - 7, hy - 6, 1.4), (hx - 12, hy - 13, .6)], 1) | line([(hx + 7, hy - 6, 1.4), (hx + 11, hy - 14, .6)], 1), R['bone'])   # 뿔
    eyes(img, hx, hx + 5, hy + 2, color='#c080ff', squint=o['hit'], h=1)
    tx, ty = weapon_swing(o['arm'], 32 + dx, 28 + b)
    paint(img, line([(30 + dx, 44 + b, .8), (tx, ty, .8)], 1), R['armor_d'])                 # 창
    paint(img, poly([(tx - 2, ty + 2), (tx + 3, ty - 3), (tx + 1, ty + 4)]), R['glow'])
    paint(img, poly([(6 + dx, 27 + b), (16 + dx, 27 + b), (16 + dx, 40 + b), (11 + dx, 45 + b), (6 + dx, 40 + b)]), R['shadow'])   # 방패
    paint(img, ellipse(11 + dx, 34 + b, 2.2, 2.2), R['glow'])

def bandit(img, o):
    # 국경 산적 칼잡이: 붉은 두건, 가죽 조끼, 굽은 칼
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'skin', 'leather', b=b, dx=dx)
    paint(img, ellipse(hx, hy - 4, 10, 6) - rect(0, hy - 2, W, H), R['bandana'])
    paint(img, poly([(hx - 10, hy - 4), (hx - 15, hy), (hx - 10, hy + 1)]), R['bandana'])      # 두건 꼬리
    eyes(img, hx - 4, hx + 2, hy + 1, squint=o['hit'])
    paint(img, rect(hx - 4, hy + 5, 8, 1), R['hairb'])                                          # 콧수염
    tx, ty = weapon_swing(o['arm'], 32 + dx, 30 + b)
    paint(img, line([(30 + dx, 37 + b, .9), ((30 + dx + tx) // 2 + 2, (37 + b + ty) // 2, 1.1), (tx, ty, .6)], 1), R['dagger'])

def crossbow(img, o):
    # 산적 석궁수: 두건 망토, 석궁
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'skin', 'cloth', b=b, dx=dx)
    paint(img, ellipse(hx, hy - 1, 11, 10) - ellipse(hx + 2, hy + 3, 8, 7), R['leather'])     # 두건
    eyes(img, hx - 3, hx + 3, hy + 2, squint=o['hit'])
    pull = -1 if o['arm'] == -1 else 0
    paint(img, rect(26 + dx + pull, 32 + b, 12, 2), R['brown'])                                 # 석궁 몸
    paint(img, line([(36 + dx + pull, 27 + b, .6), (36 + dx + pull, 38 + b, .6)], 1), R['steel'])   # 활 날개
    if o["arm"] == 1: paint(img, rect(min(38 + dx, W - 5), 32 + b, 4, 1), R["silver"])                # 화살

def ogre(img, o):
    # 바위 오우거: 큰 회녹색 몸, 작은 머리, 몽둥이
    b, dx = o['b'], o['dx']
    paint(img, ellipse(22 + dx, 33 + b, 16, 14) | rect(10 + dx, 40, 24, 9), R['ogre'])
    paint(img, rect(12 + dx, 38 + b, 20, 5), R['leather'])                                      # 허리 천
    paint(img, ellipse(23 + dx, 17 + b, 8, 7), R['ogre'])
    paint(img, poly([(19 + dx, 22 + b), (20 + dx, 19 + b), (21 + dx, 22 + b)]) | poly([(26 + dx, 22 + b), (27 + dx, 19 + b), (28 + dx, 22 + b)]), R['bone'])   # 엄니
    eyes(img, 20 + dx, 25 + dx, 15 + b, color='#c04020', squint=o['hit'])
    tx, ty = weapon_swing(o['arm'], 36 + dx, 30 + b)
    paint(img, line([(34 + dx, 40 + b, 1.6), (tx, ty, 2.6)], 1), R['brown'])                 # 몽둥이

def bossbandit(img, o):
    # 국경 산적 두목: 금 귀걸이, 안대, 두 자루 칼, 더 짙은 두건
    bandit(img, o)
    b, dx = o['b'], o['dx']
    for y in range(H):
        for x in range(W):
            c = img[y][x]
            if c in R['bandana']: img[y][x] = ['#3a0a14', '#6a1426', '#a02a3a'][R['bandana'].index(c)]
            elif c in R['leather']: img[y][x] = ['#2a1a12', '#4a3020', '#6a4a30'][R['leather'].index(c)]
    hx, hy = 22 + dx, 15 + b
    paint(img, rect(hx - 5, hy, 4, 3), ['#1a1418'] * 3); paint(img, line([(hx - 9, hy - 2, .4), (hx + 1, hy - 1, .4)], 1), ['#1a1418'] * 3)   # 안대
    paint(img, ellipse(hx + 9, hy + 4, 1.2, 1.2), R['gold'])
    paint(img, line([(14 + dx, 36 + b, .8), (6 + dx, 26 + b, .6)], 1), R['dagger'])          # 왼손 칼

def remnant(img, o):
    # 마왕군 잔당: 초록 피부, 찌그러진 투구, 녹슨 창
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'skin_g', 'armor_d', b=b + 1, dx=dx, short=1)
    paint(img, ellipse(hx, hy - 4, 10, 6) - rect(0, hy - 2, W, H), R['rust'])
    paint(img, poly([(hx - 10, hy - 1), (hx - 14, hy - 5), (hx - 9, hy - 3)]) | poly([(hx + 9, hy - 2), (hx + 13, hy - 6), (hx + 8, hy - 3)]), R['skin_g'])   # 뾰족 귀
    eyes(img, hx - 4, hx + 2, hy + 1, color='#f0c020', squint=o['hit'])
    tx, ty = weapon_swing(o['arm'], 32 + dx, 30 + b)
    paint(img, line([(29 + dx, 42 + b, .8), (tx, ty, .7)], 1), R['rust'])
    paint(img, poly([(tx - 2, ty + 2), (tx + 2, ty - 2), (tx + 1, ty + 3)]), R['steel'])

def shade(img, o):
    # 그림자 박쥐: 날개를 퍼덕이는 보라색 박쥐
    b, dx = o['b'], o['dx']
    yy = 26 + b * 2; up = -5 if b else 0
    paint(img, poly([(20 + dx, yy), (4 + dx, yy - 8 + up), (8 + dx, yy + 4), (12 + dx, yy + 1), (16 + dx, yy + 7)]), R['bat'])   # 왼 날개
    paint(img, poly([(24 + dx, yy), (40 + dx, yy - 8 + up), (36 + dx, yy + 4), (32 + dx, yy + 1), (28 + dx, yy + 7)]), R['bat'])
    paint(img, ellipse(22 + dx, yy + 2, 6, 7), R['shadow'])
    paint(img, poly([(17 + dx, yy - 4), (18 + dx, yy - 10), (20 + dx, yy - 4)]) | poly([(24 + dx, yy - 4), (26 + dx, yy - 10), (27 + dx, yy - 4)]), R['shadow'])
    eyes(img, 19 + dx, 24 + dx, yy, color='#ff6080', squint=o['hit'], h=1)

def darkknight(img, o):
    # 그림자 기사: 검은 판금, 보라 눈빛, 큰 검
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'armor_d', 'armor_d', b=b, dx=dx, wide=2)
    paint(img, ellipse(hx, hy - 1, 10, 9), R['armor_d'])
    paint(img, rect(hx - 6, hy + 1, 12, 2), ['#120c18'] * 3)                                    # 투구 틈
    img[hy + 1][hx - 3] = img[hy + 1][hx + 3] = '#c080ff'
    paint(img, rect(hx - 1, hy - 12, 2, 4), R['glow'])
    for k in range(3): paint(img, ellipse(14 + k * 7 + dx, 24 + b - (k % 2) * 2, 1.4, 2), R['glow'])   # 그림자 불씨
    tx, ty = weapon_swing(o['arm'], 33 + dx, 28 + b)
    paint(img, line([(29 + dx, 40 + b, 1.4), (tx, ty, 1.1)], 1), R['shadow'])
    paint(img, rect(27 + dx, 37 + b, 7, 2), R['glow'])

def bossgeneral(img, o):
    # 그림자 조각에 휘둘린 장군: 그림자 불꽃이 감싼 모르가
    general(img, o)
    for y in range(H):
        for x in range(W):
            c = img[y][x]
            if c in R['purple']: img[y][x] = ['#14081e', '#2a1040', '#4a2070'][R['purple'].index(c)]
            elif c in R['skin_g']: img[y][x] = ['#3a3a4a', '#5a5a6e', '#8a8aa0'][R['skin_g'].index(c)]
    b, dx = o['b'], o['dx']
    for k in range(5): paint(img, ellipse(10 + k * 6 + dx, 22 + (k % 2) * 3 + b, 1.6, 2.6), R['glow'])


# ---------------------------------------------------------------- 소환진에서만 만나는 동료
def bard(img, o):
    # 떠돌이 음유시인 리라: 긴 귀, 깃털 달린 청록 모자, 망토, 류트
    b, dx = o['b'], o['dx']
    paint(img, poly([(14 + dx, 26 + b), (22 + dx, 26 + b), (18 + dx, 46), (9 + dx, 46)]), R['teal'])
    hx, hy = body(img, o, 'skin', 'teal', b=b, dx=dx)
    paint(img, poly([(hx - 9, hy), (hx - 16, hy - 5), (hx - 10, hy + 3)]) | poly([(hx + 9, hy - 1), (hx + 15, hy - 6), (hx + 9, hy + 2)]), R['skin'])
    paint(img, ellipse(hx, hy - 3, 11, 7) - rect(0, hy + 1, W, H), R['hairb'])
    paint(img, ellipse(hx, hy - 6, 12, 3) | ellipse(hx - 1, hy - 9, 7, 4), R['teal'])     # 모자
    paint(img, line([(hx + 4, hy - 10, 1.2), (hx + 12, hy - 16, .5)], 1), R['flower'])    # 깃털
    eyes(img, hx - 4, hx + 2, hy + 1, squint=o['hit'] or o['arm'] == 1)
    lx = 30 + dx + (1 if o['arm'] == 1 else 0)
    paint(img, ellipse(lx, 36 + b, 5, 4), R['brown'])                                         # 류트 몸통
    paint(img, line([(lx + 2, 34 + b, .7), (lx + 9, 26 + b, .6)], 1), R['leather'])
    img[36 + b][lx] = '#2b2630'
    if o['arm'] == 1: paint(img, rect(min(lx + 8, W - 3), 20 + b, 2, 2) | rect(min(lx + 10, W - 3), 16 + b, 2, 2), R['gold'])   # 음표

def ghost(img, o):
    # 겁 많은 유령 기사 부우: 하얀 천 몸, 작은 투구, 떠 있음, 녹슨 검
    b, dx = o['b'], o['dx']
    yy = 2 * b
    paint(img, ellipse(22 + dx, 26 + yy, 12, 13) | poly([(10 + dx, 26 + yy), (34 + dx, 26 + yy), (36 + dx, 44 + yy), (31 + dx, 41 + yy), (27 + dx, 45 + yy), (22 + dx, 41 + yy), (17 + dx, 45 + yy), (13 + dx, 41 + yy), (8 + dx, 44 + yy)]), R['sheet'])
    paint(img, ellipse(22 + dx, 16 + yy, 10, 6) - rect(0, 18 + yy, W, H), R['steel'])       # 투구
    paint(img, rect(21 + dx, 7 + yy, 2, 4), R['red'])
    eyes(img, 17 + dx, 24 + dx, 22 + yy, squint=o['hit'])
    paint(img, ellipse(15 + dx, 27 + yy, 2, 1.2) | ellipse(29 + dx, 27 + yy, 2, 1.2), ['#f2b8c0'] * 3)   # 볼
    tx, ty = weapon_swing(o['arm'], 33 + dx, 30 + yy)
    paint(img, line([(31 + dx, 36 + yy, .8), (tx, ty, .7)], 1), R['rust'])

def cat(img, o):
    # 길고양이 도적 미야: 주황 털, 고양이 귀, 줄무늬 목도리, 생선뼈 단검
    b, dx = o['b'], o['dx']
    hx, hy = body(img, o, 'orange', 'hood', b=b, dx=dx)
    paint(img, poly([(hx - 9, hy - 3), (hx - 7, hy - 13), (hx - 2, hy - 6)]) | poly([(hx + 2, hy - 6), (hx + 7, hy - 13), (hx + 9, hy - 3)]), R['orange'])
    paint(img, ellipse(hx + 1, hy + 5, 3.5, 2.5), R['bone'])                               # 주둥이 (눈 아래)
    img[hy + 3][hx + 1] = img[hy + 3][hx + 2] = '#e07080'                                    # 코
    eyes(img, hx - 5, hx + 3, hy - 1, color='#3aa04a', squint=o['hit'])
    for k in range(4): paint(img, rect(15 + k * 4 + dx, 25 + b, 4, 3), R['red'] if k % 2 == 0 else R['bone'])   # 줄무늬 목도리
    paint(img, line([(12 + dx, 40, .8), (6 + dx, 34 - b, .8), (8 + dx, 28, .6)], 1), R['orange'])   # 꼬리
    tx, ty = weapon_swing(o['arm'], 31 + dx, 34 + b)
    paint(img, line([(30 + dx, 38 + b, .7), (tx, ty, .6)], 1), R['bone'])


# ---------------------------------------------------------------- 6장 구름 계단, 7장 하늘 섬 신전 (폭풍 조각)
def angel(img, o):
    # 길 잃은 천사 견습생 루첼: 작은 날개, 금빛 고리, 하얀 옷, 번개 창
    b, dx = o['b'], o['dx']
    flap = -2 if b else 0
    paint(img, poly([(14 + dx, 28 + b), (3 + dx, 20 + b + flap), (6 + dx, 34 + b), (12 + dx, 36 + b)]), R['wing'])   # 날개
    hx, hy = body(img, o, 'skin', 'wing', b=b, dx=dx)
    paint(img, ellipse(hx, hy - 3, 11, 7) - rect(0, hy + 1, W, H), R['gold'])                  # 금발
    paint(img, ellipse(hx, hy - 12, 7, 1.6) - ellipse(hx, hy - 12, 4.5, .8), R['bolt'])        # 고리
    eyes(img, hx - 4, hx + 2, hy + 1, color='#3a6ab0', squint=o['hit'])
    paint(img, rect(18 + dx, 32 + b, 10, 2), R['bolt'])                                          # 금 허리띠
    tx, ty = weapon_swing(o['arm'], 33 + dx, 28 + b)
    paint(img, line([(30 + dx, 42 + b, .8), (tx, ty, .7)], 1), R['gold'])
    paint(img, poly([(tx - 2, ty + 3), (tx + 2, ty - 1), (tx, ty + 1), (tx + 3, ty - 4)]), R['bolt'])   # 번개 날

def cloudsprite(img, o):
    # 구름 정령: 몽실몽실 떠 있는 구름, 작은 번개
    b, dx = o['b'], o['dx']
    yy = 28 + b * 2
    paint(img, ellipse(16 + dx, yy, 8, 7) | ellipse(26 + dx, yy - 3, 9, 8) | ellipse(32 + dx, yy + 2, 6, 6) | rect(12 + dx, yy, 24, 7), R['cloud'])
    eyes(img, 21 + dx, 28 + dx, yy - 2, color='#4a6a9a', squint=o['hit'])
    if o['arm'] == 1: paint(img, poly([(24 + dx, yy + 7), (21 + dx, yy + 14), (25 + dx, yy + 13), (22 + dx, yy + 20)]), R['bolt'])

def harpy(img, o):
    # 폭풍 하피: 회청색 깃털 날개, 새 발톱
    b, dx = o['b'], o['dx']
    up = -4 if b else 0
    paint(img, poly([(16 + dx, 26 + b), (2 + dx, 16 + b + up), (6 + dx, 30 + b), (12 + dx, 34 + b)]), R['storm'])
    paint(img, poly([(28 + dx, 26 + b), (42 + dx, 16 + b + up), (38 + dx, 30 + b), (32 + dx, 34 + b)]), R['storm'])
    hx, hy = body(img, o, 'skin', 'storm', legs='bolt', b=b, dx=dx)
    paint(img, ellipse(hx, hy - 3, 11, 8) - rect(0, hy + 2, W, H) | rect(hx - 11, hy - 1, 4, 10), R['storm'])   # 깃털 머리
    eyes(img, hx - 4, hx + 2, hy + 1, color='#f0c020', squint=o['hit'])

def stormgolem(img, o):
    # 번개 골렘: 푸른 돌 몸, 번개 금
    b, dx = o['b'], o['dx']
    paint(img, ellipse(22 + dx, 32 + b, 17, 15) | rect(8 + dx, 40, 28, 9), R['storm'])
    paint(img, ellipse(24 + dx, 17 + b, 9, 8), R['storm'])
    for (x1, y1, x2, y2) in ((14, 28, 20, 36), (26, 30, 31, 40), (18, 40, 24, 46)):
        paint(img, line([(x1 + dx, y1 + b, .6), (x2 + dx, y2 + b, .6)], 1), R['bolt'])
    eyes(img, 21 + dx, 27 + dx, 16 + b, color='#fff060', squint=o['hit'])
    fx = 36 + dx + (4 if o['arm'] == 1 else -2 if o['arm'] == -1 else 0)
    paint(img, ellipse(fx, 33 + b, 6, 6), R['storm']); paint(img, ellipse(fx, 33 + b, 2, 2), R['bolt'])

def angelguard(img, o):
    # 신전 수호 천사: 흰 갑옷, 날개, 큰 방패
    b, dx = o['b'], o['dx']
    paint(img, poly([(14 + dx, 28 + b), (4 + dx, 18 + b), (6 + dx, 36 + b)]), R['wing'])
    hx, hy = body(img, o, 'skin', 'silver', b=b, dx=dx, wide=1)
    paint(img, ellipse(hx, hy - 3, 11, 8) - rect(0, hy - 1, W, H), R['marble'])
    paint(img, ellipse(hx, hy - 12, 6, 1.4) - ellipse(hx, hy - 12, 4, .7), R['bolt'])
    eyes(img, hx - 4, hx + 2, hy + 1, color='#3a6ab0', squint=o['hit'])
    tx, ty = weapon_swing(o['arm'], 32 + dx, 30 + b)
    paint(img, line([(30 + dx, 40 + b, .7), (tx, ty, .6)], 1), R['gold'])
    paint(img, poly([(8 + dx, 27 + b), (18 + dx, 27 + b), (18 + dx, 40 + b), (13 + dx, 45 + b), (8 + dx, 40 + b)]), R['marble'])
    paint(img, rect(12 + dx, 30 + b, 2, 10) | rect(9 + dx, 34 + b, 8, 2), R['bolt'])

def angelarcher(img, o):
    # 천사 궁수: 날개, 금빛 활
    b, dx = o['b'], o['dx']
    paint(img, poly([(14 + dx, 28 + b), (4 + dx, 18 + b), (6 + dx, 36 + b)]), R['wing'])
    hx, hy = body(img, o, 'skin', 'wing', b=b, dx=dx)
    paint(img, ellipse(hx, hy - 3, 11, 7) - rect(0, hy + 1, W, H), R['silver'])
    eyes(img, hx - 4, hx + 2, hy + 1, color='#3a6ab0', squint=o['hit'])
    bx = 33 + dx + (2 if o['arm'] == 1 else 0)
    paint(img, line([(bx, 22 + b, .8), (bx + 5, 33 + b, .8), (bx, 44 + b, .8)], 1), R['gold'])
    if o['arm'] != 1: paint(img, line([(bx, 22 + b, .4), (bx - 4 if o['arm'] == -1 else bx, 33 + b, .4), (bx, 44 + b, .4)], 1), ['#fff8c0'] * 3)

def bossharpy(img, o):
    # 폭풍 하피 여왕: 더 짙은 깃털, 금관, 번개 두름
    harpy(img, o)
    for y in range(H):
        for x in range(W):
            c = img[y][x]
            if c in R['storm']: img[y][x] = ['#1e2440', '#34406a', '#5a6ea0'][R['storm'].index(c)]
    b, dx = o['b'], o['dx']
    hx, hy = 22 + dx, 15 + b
    paint(img, rect(hx - 5, hy - 12, 10, 3) | rect(hx - 5, hy - 15, 2, 3) | rect(hx - 1, hy - 16, 2, 4) | rect(hx + 3, hy - 15, 2, 3), R['gold'])
    for k in range(4): paint(img, poly([(8 + k * 9 + dx, 22 + b), (6 + k * 9 + dx, 28 + b), (9 + k * 9 + dx, 27 + b)]), R['bolt'])

def bossangel(img, o):
    # 폭풍에 휘둘린 대천사: 큰 날개, 먹구름 빛 갑옷, 번개 창
    b, dx = o['b'], o['dx']
    paint(img, poly([(16 + dx, 26 + b), (0 + dx, 10 + b), (2 + dx, 30 + b), (10 + dx, 38 + b)]), R['storm'])   # 큰 날개
    angelguard(img, o)
    for y in range(H):
        for x in range(W):
            c = img[y][x]
            if c in R['silver']: img[y][x] = R['storm'][R['silver'].index(c)]
            elif c in R['marble']: img[y][x] = ['#3a3a5a', '#6a6a8e', '#a0a0c0'][R['marble'].index(c)]
    eyes(img, 18 + dx, 24 + dx, 16 + b, color='#fff060', squint=o['hit'])

UNITS = {'guard': guard, 'dwarf': dwarf, 'captain': captain, 'mage': mage, 'imp': imp, 'sprite': sprite_,
         'slime': slime, 'archer': archer, 'bones': bones, 'golem': golem, 'bosscaptain': bosscaptain, 'watcher': watcher, 'elf': elf, 'wolf': wolf,
         'bear': bear, 'elder': elder, 'thorn': thorn, 'frostwolf': frostwolf, 'wisp': wisp, 'bosselder': bosselder,
         'veteran': veteran, 'general': general, 'bandit': bandit, 'crossbow': crossbow, 'ogre': ogre, 'bossbandit': bossbandit,
         'remnant': remnant, 'shade': shade, 'darkknight': darkknight, 'bossgeneral': bossgeneral,
         'bard': bard, 'ghost': ghost, 'cat': cat,
         'angel': angel, 'cloudsprite': cloudsprite, 'harpy': harpy, 'stormgolem': stormgolem, 'angelguard': angelguard,
         'angelarcher': angelarcher, 'bossharpy': bossharpy, 'bossangel': bossangel}

def frame(fn, pose):
    img = canvas(); fn(img, POSES[pose])
    out = outline(img)
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for y in range(H):
        for x in range(W):
            c = out[y][x]
            if c: im.putpixel((x, y), tuple(int(c[i:i + 2], 16) for i in (1, 3, 5)) + (255,))
    if pose == 'hit':   # a white flash rim on the hit frame
        pass
    return im

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    order = ['idle0', 'idle1', 'atk0', 'atk1', 'hit']
    sheets = {}
    for uid, fn in UNITS.items():
        sh = Image.new('RGBA', (W * len(order), H))
        for i, p in enumerate(order): sh.paste(frame(fn, p), (i * W, 0))
        sh.save(f'{out}/{uid}.png'); sheets[uid] = sh
        g = sh.convert('LA').convert('RGBA'); g.save(f'{out}/{uid}_gray.png')   # 합류 연출용 흑백
    S = 4
    prev = Image.new('RGBA', (W * 5 * S + 20, (H * S + 10) * len(sheets)), (28, 24, 36, 255))
    for r, (uid, sh) in enumerate(sheets.items()):
        prev.alpha_composite(sh.resize((sh.width * S, sh.height * S), Image.NEAREST), (10, r * (H * S + 10)))
    prev.save(f'{out}/preview.png')
