"""메뉴 그림 (동굴·무한 탑·보물고·마왕성 시설) 후보 만들기.

python menuart.py           → menu/cand/<이름>_<n>.png  (항목마다 후보 2개)
화면 1080 폭 기준 정수 배율로 보이게 크기를 고름: 배경 272×400(4배, 양옆 4칸 잘림), 카드 64(3배), 상자 48(3배), 시설 32(2배).
"""
import os, sys
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, unb64, HERE

OUT = os.path.join(HERE, 'menu', 'cand')
STYLE = 'bright cheerful fantasy, clean pixel art, no text'

BG = {
    'cave_bg': 'inside a bright friendly treasure cave, glowing blue crystals on the walls, warm torches, little piles of gold coins, '
               'three cave tunnel entrances, soft light from above, the middle area is plain open stone floor',
 'tower_in': 'inside a tall round white stone magic tower seen from inside, a wooden spiral staircase winding upward along the walls '
                'from the bottom to the top, arched windows with warm sunlight, blue and gold banners, small plants, bright skylight at the very top',
 'tower_hall': 'inside a tall round white stone magic tower seen from inside looking up, no stairs, no staircase, '
                  'smooth round stone walls with rows of arched windows with warm sunlight going up floor after floor, blue and gold banners, '
                  'small plants, bright skylight at the very top, the middle of the image is open empty space',
    'tower_bg': 'looking up at a very tall white stone magic tower rising into a bright blue sky with clouds, '
                'many floors with small arched windows and gold trim, green forest hills at the bottom',
}
ICON = {  # 이름: (크기, 설명)
    'cave_gold':  (64, 'small cave entrance overflowing with shiny gold coins and a few gems'),
    'cave_train': (64, 'small cave entrance with a wooden training dummy and two glowing green potion bottles'),
    'cave_gear':  (64, 'small cave entrance with an anvil and glowing purple crystal shards'),
    'tower':      (64, 'tall slim white stone magic tower with blue pointed roof and gold flag'),
    'chest':      (48, 'open wooden treasure chest with gold trim full of gold coins and a blue gem'),
    'fac_vault':  (32, 'small closed treasure chest with gold trim'),
    'fac_forge':  (32, 'blacksmith anvil with a hammer'),
    'fac_train':  (32, 'wooden training dummy with a sword'),
    'fac_throne': (32, 'royal purple throne with gold trim'),
}


def bg(name, desc, n):
    body = {'description': desc + ', ' + STYLE, 'image_size': {'width': 272, 'height': 400},
            'outline': 'lineless', 'shading': 'medium shading', 'detail': 'highly detailed', 'seed': 100 + n * 17 + (7 if name == 'tower_in' else 3 if name == 'tower_hall' else 0)}
    r = call('POST', '/v2/create-image-pixflux', body)
    unb64(r['image']).save(os.path.join(OUT, f'{name}_{n}.png')); return name, n


def icon(name, size, desc, n):
    body = {'description': desc + ', game item icon, ' + STYLE, 'image_size': {'width': size, 'height': size},
            'no_background': True, 'view': 'low top-down', 'outline': 'single color black outline',
            'shading': 'medium shading', 'detail': 'medium detail', 'seed': 200 + n * 31}
    r = call('POST', '/v2/create-image-bitforge', body)
    unb64(r['image']).save(os.path.join(OUT, f'{name}_{n}.png')); return name, n


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    only = set(sys.argv[1:])
    jobs = []
    with ThreadPoolExecutor(4) as ex:
        for k, d in BG.items():
            if not only or k in only: jobs += [ex.submit(bg, k, d, n) for n in (1, 2)]
        for k, (s, d) in ICON.items():
            if not only or k in only: jobs += [ex.submit(icon, k, s, d, n) for n in (1, 2)]
        for j in jobs:
            try: print('ok', *j.result(), flush=True)
            except BaseException as e: print('fail', str(e)[:200], flush=True)
