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

UNITS = {'guard': guard, 'dwarf': dwarf, 'captain': captain, 'mage': mage, 'imp': imp, 'sprite': sprite_,
         'slime': slime, 'archer': archer, 'bones': bones, 'golem': golem, 'bosscaptain': bosscaptain, 'watcher': watcher, 'elf': elf, 'wolf': wolf}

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
