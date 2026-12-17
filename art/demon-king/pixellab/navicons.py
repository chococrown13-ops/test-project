"""아래 탭 아이콘 (지도·동료·여관·마왕성·동굴·가방)을 PixelLab으로.

python navicons.py → menu/tab_<이름>_<n>.png  (골라서 Assets/Resources/Art/icons/tab_<이름>.png로 복사)
"""
import os, sys
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, unb64, HERE

OUT = os.path.join(HERE, 'menu')
STYLE = 'bright cheerful fantasy kingdom, clean pixel art, no text'
ICON = {
    'map':    'rolled open parchment treasure map with a red x and blue river',
    'mates':  'three small fantasy hero heads side by side, knight helmet, wizard hat, elf ears',
    'inn':    'small cozy wooden inn house with red roof and a hanging sign',
    'castle': 'small dark purple demon king castle with three towers and a flag',
    'cave':   'rocky mountain cave entrance with a glowing gold crystal inside',
    'bag':    'brown leather adventurer backpack with a gold buckle',
}


def icon(a):
    name, n = a
    body = {'description': ICON[name] + ', game menu tab icon, ' + STYLE, 'image_size': {'width': 48, 'height': 48},
            'no_background': True, 'view': 'low top-down', 'outline': 'single color black outline',
            'shading': 'medium shading', 'detail': 'medium detail', 'seed': 700 + n * 31}
    r = call('POST', '/v2/create-image-bitforge', body)
    unb64(r['image']).save(os.path.join(OUT, f'tab_{name}_{n}.png')); return name, n


if __name__ == '__main__':
    with ThreadPoolExecutor(4) as ex: print(list(ex.map(icon, [(k, n) for k in ICON for n in (1, 2)])))
