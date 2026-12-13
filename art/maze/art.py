"""미로 시제품 그림 (PixelLab). 키는 네트워크 프록시가 넣음.
python art.py [이름...]  → out/*.png (이름을 주면 그것만)
"""
import os, sys
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'demon-king', 'pixellab'))
from gen import call, unb64

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out'); os.makedirs(OUT, exist_ok=True)
STYLE = 'clean pixel art, soft pastel fantasy colors'

def tex(name, desc, seed):
    r = call('POST', '/v2/create-image-pixflux', {'description': f'{desc}, flat front view texture filling the whole square, {STYLE}', 'image_size': {'width': 64, 'height': 64},
                                                  'outline': 'lineless', 'shading': 'medium shading', 'detail': 'highly detailed', 'seed': seed})
    unb64(r['image']).convert('RGB').save(os.path.join(OUT, name + '.png')); print(name)

def obj(name, desc, size, seed):
    r = call('POST', '/v2/create-image-bitforge', {'description': f'{desc}, facing the viewer, front view, {STYLE}', 'image_size': {'width': size, 'height': size}, 'no_background': True,
                                                   'direction': 'south', 'view': 'side', 'outline': 'single color outline', 'shading': 'medium shading', 'detail': 'medium detail', 'seed': seed})
    unb64(r['image']).save(os.path.join(OUT, name + '.png')); print(name)

jobs = [
    (tex, ('wall', 'close-up of a dense tall green hedge wall made of small leaves with a few tiny white flowers, leaf texture filling the whole image, no sky, no ground', 23)),
    (tex, ('wall2', 'close-up of a dense tall green hedge wall made of small leaves with old stone blocks peeking through, leaf texture filling the whole image, no sky, no ground', 29)),
    (tex, ('floor', 'worn stone path tiles with grass in the cracks, seen from above', 5)),
    (tex, ('ceiling', 'night sky with soft clouds and a few stars', 7)),
    (tex, ('door', 'a glowing wooden gate with golden light shining through the gaps, exit door', 9)),
    (obj, ('monster', 'a creepy but cute maze creature made of thorny vines with one big glowing eye and long arms', 64, 11)),
    (obj, ('chest', 'a small wooden treasure chest with gold trim', 48, 13)),
]
if __name__ == '__main__':
    want = set(sys.argv[1:])
    with ThreadPoolExecutor(4) as ex: list(ex.map(lambda j: j[0](*j[1]), [j for j in jobs if not want or j[1][0] in want]))
