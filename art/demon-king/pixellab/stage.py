"""동료 상세 화면의 무대 배경 (성벽·정원 + 가운데 둥근 돌 무대) 후보를 PixelLab으로.

python stage.py → menu/stage_<n>.png (248×200, 화면에서 1000×800으로 키움)
"""
import os, sys
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, unb64, HERE

OUT = os.path.join(HERE, 'menu')
DESC = ('bright peaceful fantasy kingdom castle courtyard seen from the front, cream white stone castle wall across the middle '
        'with two towers with blue pointed roofs and small gold flags, colorful bunting flags hanging along the wall, '
        'green garden hedges and small flowers on a sunny lawn in front, an empty round cream stone stage platform with a thin gold ring '
        'in the center foreground, soft blue sky with a few white clouds, no characters, no people, no text, cute bright cheerful colors, clean pixel art')


def one(n):
    body = {'description': DESC, 'image_size': {'width': 248, 'height': 200}, 'view': 'side',
            'outline': 'lineless', 'shading': 'medium shading', 'detail': 'highly detailed', 'seed': 500 + n * 13}
    r = call('POST', '/v2/create-image-pixflux', body)
    unb64(r['image']).save(os.path.join(OUT, f'stage_{n}.png')); return n


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    with ThreadPoolExecutor(4) as ex: print(list(ex.map(one, range(1, 5))))
