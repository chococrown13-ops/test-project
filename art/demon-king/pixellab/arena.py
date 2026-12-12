"""전투 바탕 = 바닥 무늬(거울로 이어 붙임) + 양옆 꾸밈 물건(투명 배경)을 겹쳐 만듦.
캐릭터 칸(가운데)은 바닥만 보이고, 물건은 양옆 띠에만 놓음.

python arena.py gen [번호...]   → ui/arena/t<번호>_floor.png, _o0~2.png (생성 4번씩)
python arena.py make            → ui/fb<번호>.png (400×364) + Unity로 복사
"""
import os, sys, random
from concurrent.futures import ThreadPoolExecutor
from PIL import Image, ImageOps
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, unb64, HERE

D = os.path.join(HERE, 'ui', 'arena'); os.makedirs(D, exist_ok=True)
A = os.path.join(HERE, '..', '..', '..', 'unity', 'DemonKing', 'Assets', 'Resources', 'Art', 'battle')
# 번호: (바닥, [꾸밈 물건 셋])
T = {
    0: ('light cobblestone town plaza pavement with a few tiny flowers in the cracks', ['a small cozy town house with a red roof seen from above', 'a street lamp post with a flower pot', 'a wooden flower cart with colorful flowers']),
    1: ('packed warm dirt street with small pebbles and wood chips', ['a stack of wooden barrels and crates', 'a blacksmith anvil on a stump', 'a small wooden workshop shed with a chimney seen from above']),
    2: ('soft green grass meadow with tiny flowers and clover', ['a big round leafy tree seen from above', 'a round green bush with small flowers', 'a cluster of red spotted mushrooms and ferns']),
    3: ('smooth white snow with light blue ice patches and footprints', ['a snowy pine tree seen from above', 'a cluster of light blue ice crystals', 'a snow covered rock']),
    4: ('warm sandy cave floor with small pebbles', ['a cluster of glowing pastel crystals', 'a small pile of gold coins and an open treasure chest', 'a rounded brown cave rock']),
    5: ('light grey stone courtyard pavement with moss between the stones', ['a weapon rack with spears and a shield', 'a blue banner on a pole', 'a stone pillar with a torch']),
    6: ('light mossy mint ground with tiny glowing spores', ['a pastel lavender tree seen from above', 'a cluster of glowing pastel mushrooms', 'a small misty pond with lily pads']),
    7: ('soft fluffy white cloud surface with light blue sky gaps', ['a big fluffy white cloud puff', 'a small floating grassy rock', 'a little rainbow arch on a cloud']),
    8: ('white marble temple floor with thin gold lines', ['a white marble pillar with gold trim', 'a golden lamp stand', 'a small angel statue on a pedestal']),
    9: ('pale faded grass with soft violet light cracks', ['a floating broken stone with grass on top', 'a cracked ruined stone pillar', 'a cluster of pale violet crystals']),
    10: ('smooth pale lavender crystal floor with faint star sparkles', ['a cluster of glowing pastel violet crystals', 'a floating upside-down stone stair piece', 'a small glowing rift orb on a pedestal']),
}
STYLE = 'bright cheerful colors, clean pixel art'


def gen_floor(k):
    r = call('POST', '/v2/create-image-pixflux', {'description': f'top-down seamless ground texture of {T[k][0]}, evenly spread small details, no objects, {STYLE}',
                                                  'image_size': {'width': 128, 'height': 128}, 'view': 'high top-down', 'outline': 'lineless', 'detail': 'highly detailed'})
    unb64(r['image']).convert('RGB').save(os.path.join(D, f't{k}_floor.png'))


def gen_obj(k, i):
    r = call('POST', '/v2/create-image-bitforge', {'description': f'{T[k][1][i]}, single object, {STYLE}', 'image_size': {'width': 64, 'height': 64},
                                                   'no_background': True, 'view': 'high top-down', 'outline': 'single color outline', 'shading': 'medium shading', 'detail': 'medium detail'})
    unb64(r['image']).save(os.path.join(D, f't{k}_o{i}.png'))


def gen(ks):
    jobs = [(gen_floor, (k,)) for k in ks] + [(gen_obj, (k, i)) for k in ks for i in range(3)]
    with ThreadPoolExecutor(4) as ex:
        for _ in ex.map(lambda j: j[0](*j[1]), jobs): pass
    print('gen', ks)


def make():
    W, H, EDGE = 400, 364, 48    # 무대 1080×980을 2.7배로 줄인 크기, 양옆 띠 48(=130)
    for k in T:
        f = Image.open(os.path.join(D, f't{k}_floor.png')).convert('RGB')
        q = Image.new('RGB', (256, 256)); q.paste(f, (0, 0)); q.paste(ImageOps.mirror(f), (128, 0)); q.paste(ImageOps.flip(f), (0, 128)); q.paste(ImageOps.flip(ImageOps.mirror(f)), (128, 128))
        bg = Image.new('RGBA', (W, H))
        for y in range(0, H, 256):
            for x in range(0, W, 256): bg.paste(q, (x, y))
        objs = []
        for i in range(3):
            o = Image.open(os.path.join(D, f't{k}_o{i}.png')).convert('RGBA'); a = o.getchannel('A').point(lambda v: 255 if v >= 128 else 0); o.putalpha(a)
            if o.getbbox(): objs.append(o.crop(o.getbbox()))
        rnd = random.Random(k * 31 + 7)
        for side in (0, 1):   # 왼쪽·오른쪽 띠: 위에서 아래로 물건을 이어 놓음 (안쪽으로 조금만 넘침)
            y = -rnd.randint(0, 20)
            while y < H:
                o = rnd.choice(objs)
                s = min(1.0, 60 / max(o.width, 1)); o2 = o.resize((max(1, int(o.width * s)), max(1, int(o.height * s))), Image.NEAREST) if s < 1 else o
                if rnd.random() < .5: o2 = ImageOps.mirror(o2)
                cx = rnd.randint(14, 30) if side == 0 else W - rnd.randint(14, 30)
                bg.alpha_composite(o2, (int(cx - o2.width / 2), int(y)))
                y += int(o2.height * rnd.uniform(.55, .8))
        out = bg.convert('RGB'); out.save(os.path.join(HERE, 'ui', f'fb{k}.png')); out.save(os.path.join(A, f'fb{k}.png'))
    print('made', len(T))


if __name__ == '__main__':
    a = sys.argv[1:]
    if a[0] == 'gen': gen([int(x) for x in a[1:]] or list(T))
    else: make()
