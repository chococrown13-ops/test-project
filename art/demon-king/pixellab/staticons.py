"""동료 상세 화면의 작은 아이콘 (능력치·전투력·장신구 칸)을 PixelLab으로.

python staticons.py → menu/icon_<이름>_<n>.png
"""
import os, sys
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, unb64, HERE

OUT = os.path.join(HERE, 'menu')
STYLE = 'bright cheerful fantasy, clean pixel art, no text'
ICON = {
    'stat_hp':  (32, 'shiny red heart'),
    'stat_atk': (32, 'small silver sword with gold hilt, diagonal'),
    'stat_def': (32, 'round blue shield with gold rim'),
    'power':    (32, 'small gold royal crown with red and blue gems'),
    'charm':    (48, 'gold necklace with a glowing star shaped pendant'),
}


def icon(a):
    name, n = a; size, desc = ICON[name]
    body = {'description': desc + ', game item icon, ' + STYLE, 'image_size': {'width': size, 'height': size},
            'no_background': True, 'view': 'low top-down', 'outline': 'single color black outline',
            'shading': 'medium shading', 'detail': 'medium detail', 'seed': 300 + n * 29}
    r = call('POST', '/v2/create-image-bitforge', body)
    unb64(r['image']).save(os.path.join(OUT, f'icon_{name}_{n}.png')); return name, n


if __name__ == '__main__':
    with ThreadPoolExecutor(4) as ex: print(list(ex.map(icon, [(k, n) for k in ICON for n in (1, 2)])))
