"""미로 게임 낮 화면 그림 (PixelLab): 작물·가축·물고기·도구 아이콘과 연못 바탕.

python items.py            → out/items/<이름>.png (이미 있으면 건너뜀)
python items.py <이름>...  → 그 이름만 다시
키는 네트워크 프록시가 api.pixellab.ai 요청에 넣어 줌 (파일·로그에 남기지 않음).
"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'demon-king', 'pixellab'))
from gen import call, unb64

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out', 'items')

ICONS = {   # 48×48 아이템
    'seed': 'small cloth bag of seeds',
    'wheat': 'three tall golden wheat stalks with grain heads tied together',
    'carrot': 'fresh orange carrot with green leaves',
    'pumpkin': 'round orange pumpkin',
    'berry': 'bright red strawberry',
    'egg': 'white chicken egg',
    'milk': 'glass bottle of fresh milk',
    'wool': 'fluffy ball of white wool',
    'manure': 'small wooden bucket of brown compost',
    'fish': 'one small blue fish seen from the side, simple fish shape with tail fin and eye',
    'bigfish': 'large silver salmon fish',
    'torch': 'single upright wooden stick torch with orange fire on top',
    'potion': 'red healing potion bottle',
    'gold': 'small pile of gold coins',
    'boot': 'old leather boot',
    'sprout': 'small green seedling sprout in soil',
    'house': 'small cozy cottage with red roof',
}
ANIMALS = {   # 64×64, 옆에서 본 귀여운 가축
    'chicken': 'cute white chicken',
    'cow': 'cute black and white dairy cow',
    'sheep': 'cute fluffy white sheep',
    'pig': 'cute pink pig',
    'dog': 'cute brown shiba dog',
    'glowsheep': 'cute fluffy sheep with softly glowing light blue magical wool',
}


def icon(name, desc):
    body = {'description': desc + ', single game item icon, centered, bright cheerful colors, clean pixel art',
            'image_size': {'width': 48, 'height': 48}, 'no_background': True,
            'outline': 'single color outline', 'shading': 'medium shading', 'detail': 'medium detail'}
    r = call('POST', '/v2/create-image-bitforge', body)
    unb64(r['image']).save(os.path.join(OUT, name + '.png')); print(name)


def animal(name, desc):
    body = {'description': desc + ', standing, side view facing right, farm animal, bright cheerful colors, clean pixel art',
            'image_size': {'width': 64, 'height': 64}, 'no_background': True, 'view': 'side',
            'outline': 'single color outline', 'shading': 'medium shading', 'detail': 'medium detail'}
    r = call('POST', '/v2/create-image-bitforge', body)
    unb64(r['image']).save(os.path.join(OUT, name + '.png')); print(name)


def pond():
    body = {'description': 'small calm forest pond seen from above at the edge, green grass bank at the bottom, '
                           'lily pads, reeds, bright cheerful daytime colors, no people, no text, clean pixel art',
            'image_size': {'width': 300, 'height': 400}, 'view': 'high top-down',
            'outline': 'lineless', 'shading': 'medium shading', 'detail': 'highly detailed'}
    r = call('POST', '/v2/create-image-pixflux', body)
    unb64(r['image']).save(os.path.join(OUT, 'pond.png')); print('pond')


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    only = set(sys.argv[1:])
    def want(n): return (n in only) if only else not os.path.exists(os.path.join(OUT, n + '.png'))
    def tries(f, *a):   # 연결이 끊기면 몇 번 더
        for k in range(3):
            try: return f(*a)
            except Exception as e: print('다시', a[0], type(e).__name__)
    for n, d in ICONS.items():
        if want(n): tries(icon, n, d)
    for n, d in ANIMALS.items():
        if want(n): tries(animal, n, d)
    if want('pond'): tries(lambda _: pond(), 'pond')
