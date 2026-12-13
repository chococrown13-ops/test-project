"""미로 게임 농장 장면 그림 (PixelLab): 건물·나무·밭·작물 단계·농부·상인·바닥·상점 안.

python farm.py            → out/farm/<이름>.png (이미 있으면 건너뜀)
python farm.py <이름>...  → 그 이름만 다시
"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'demon-king', 'pixellab'))
from gen import call, unb64

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out', 'farm')
STYLE = ', bright cheerful cozy farm game, clean pixel art'
OBJ = {   # 이름: (가로, 세로, 설명)  bitforge 투명, 위에서 비스듬히
    'house': (160, 160, 'cozy small farmhouse with red tiled roof, wooden door, chimney, flower boxes under windows'),
    'barn': (160, 160, 'red wooden barn with white trim and big double doors'),
    'shop': (160, 160, 'small wooden market stall shop with striped green and white awning, crates of vegetables and goods, hanging sign'),
    'gate': (160, 160, 'old stone archway gate leading into a dark green hedge maze, two lanterns'),
    'pond': (192, 160, 'small round blue pond with lily pads, reeds and stones on the grassy edge'),
    'tree': (96, 96, 'round leafy green tree'),
    'pine': (96, 96, 'tall green pine tree'),
    'bush': (48, 48, 'small round green bush with flowers'),
    'soil': (64, 64, 'square patch of tilled brown farm soil with neat furrows'),
    'fence': (64, 32, 'short horizontal wooden fence segment, two posts and rails'),
    'wheat1': (48, 48, 'young green wheat sprouts in soil'),
    'wheat2': (48, 48, 'ripe golden wheat plant ready to harvest'),
    'carrot1': (48, 48, 'young carrot leaves growing in soil'),
    'carrot2': (48, 48, 'ripe carrot plant with orange carrot top showing'),
    'berry1': (48, 48, 'young strawberry plant with small white flowers'),
    'berry2': (48, 48, 'strawberry bush with ripe red strawberries'),
    'pumpkin1': (48, 48, 'young pumpkin vine with leaves'),
    'pumpkin2': (48, 48, 'big ripe orange pumpkin on vine with leaves'),
    'farmer': (64, 64, 'young farmer character with straw hat, blue overalls and red scarf, standing, facing the viewer, two eyes visible, cute'),
    'merchant': (96, 96, 'friendly plump shopkeeper merchant with green apron and round glasses, smiling, waist up, two eyes visible, cute'),
}


def obj(name, w, h, desc):
    body = {'description': desc + STYLE, 'image_size': {'width': w, 'height': h}, 'no_background': True,
            'view': 'high top-down' if name not in ('farmer', 'merchant') else 'side',
            'outline': 'single color outline', 'shading': 'medium shading', 'detail': 'medium detail'}
    r = call('POST', '/v2/create-image-bitforge', body)
    unb64(r['image']).save(os.path.join(OUT, name + '.png')); print(name)


def flat(name, w, h, desc, view='high top-down'):
    body = {'description': desc + STYLE, 'image_size': {'width': w, 'height': h}, 'view': view,
            'outline': 'lineless', 'shading': 'medium shading', 'detail': 'highly detailed'}
    r = call('POST', '/v2/create-image-pixflux', body)
    unb64(r['image']).save(os.path.join(OUT, name + '.png')); print(name)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    only = set(sys.argv[1:])
    def want(n): return (n in only) if only else not os.path.exists(os.path.join(OUT, n + '.png'))
    def tries(f, *a):
        for _ in range(3):
            try: return f(*a)
            except Exception as e: print('다시', a[0], type(e).__name__)
    if want('grass'): tries(flat, 'grass', 256, 256, 'plain lush green grass meadow ground texture seen from above, tiny flowers, evenly filled, no objects, no paths')
    if want('river'): tries(flat, 'river', 300, 400, 'riverside fishing spot seen from above: a small wooden dock reaching into a wide gently flowing blue river, grassy bank with reeds and flowers at the bottom, no people', 'high top-down')
    if want('store'): tries(flat, 'store', 400, 300, 'cozy general store interior, wooden shelves full of jars, seed bags and goods, warm lantern light, wooden counter in the front, no people', 'side')
    for n, (w, h, d) in OBJ.items():
        if want(n): tries(obj, n, w, h, d)
