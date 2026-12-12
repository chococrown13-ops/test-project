"""PixelLab으로 UI 조각과 지도 그림 후보 만들기.

python ui.py ui  <이름> <가로> <세로> "<설명>" ["<색>"]   → ui/<이름>.png   (generate-ui-v2)
python ui.py obj <이름> <크기> "<설명>"                 → ui/<이름>.png   (bitforge, 투명)
"""
import json, os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, unb64, HERE

OUT = os.path.join(HERE, 'ui')


def wait(job):
    for _ in range(150):
        time.sleep(4)
        j = call('GET', f'/v2/background-jobs/{job}')
        if j.get('status') == 'completed': return j
        if j.get('status') == 'failed': sys.exit('실패: ' + json.dumps(j.get('last_response'))[:300])
    sys.exit('시간 초과')


def first_image(r):
    lr = r.get('last_response') or r
    for k in ('images', 'image'):
        v = lr.get(k)
        if isinstance(v, list) and v: return v[0]
        if v: return v
    sys.exit('그림 없음: ' + json.dumps(lr)[:300])


def ui(name, w, h, desc, palette=None):
    body = {'description': desc, 'image_size': {'width': int(w), 'height': int(h)}, 'no_background': True}
    if palette: body['color_palette'] = palette
    r = call('POST', '/v2/generate-ui-v2', body)
    j = wait(r['background_job_id'])
    os.makedirs(OUT, exist_ok=True); unb64(first_image(j)).save(os.path.join(OUT, name + '.png')); print(name)


def obj(name, size, desc):
    body = {'description': desc + ', cute bright fantasy kingdom map icon, clean pixel art',
            'image_size': {'width': int(size), 'height': int(size)}, 'no_background': True, 'view': 'high top-down',
            'outline': 'single color outline', 'shading': 'medium shading', 'detail': 'medium detail'}
    r = call('POST', '/v2/create-image-bitforge', body)
    os.makedirs(OUT, exist_ok=True); unb64(r['image']).save(os.path.join(OUT, name + '.png')); print(name)




def mapbg(name, desc, w=296, h=400, seed=None):
    """장 지도 바탕 (pixflux, 한 변 최대 400)."""
    body = {'description': 'top-down fantasy world map painted on old parchment, ' + desc +
            ', bright cheerful colors, no text, no labels, no roads, no frame, clean pixel art',
            'image_size': {'width': int(w), 'height': int(h)}, 'view': 'high top-down',
            'outline': 'lineless', 'shading': 'medium shading', 'detail': 'highly detailed'}
    if seed: body['seed'] = int(seed)
    r = call('POST', '/v2/create-image-pixflux', body)
    os.makedirs(OUT, exist_ok=True); unb64(r['image']).save(os.path.join(OUT, name + '.png')); print(name)


def uiref(name, w, h, desc, ref, palette=None):
    """다른 UI 조각(ref)을 본보기로 같은 모양의 색 바꾼 조각."""
    from gen import b64
    from PIL import Image
    body = {'description': desc, 'image_size': {'width': int(w), 'height': int(h)}, 'no_background': True,
            'concept_image': {'image': b64(im := Image.open(os.path.join(OUT, ref + '.png')).convert('RGBA')),
                              'size': {'width': im.width, 'height': im.height}}}
    if palette: body['color_palette'] = palette
    r = call('POST', '/v2/generate-ui-v2', body)
    j = wait(r['background_job_id'])
    unb64(first_image(j)).save(os.path.join(OUT, name + '.png')); print(name)




def battlebg(name, desc, seed=None):
    """전투 무대 바탕 (1080×980에 맞춰 400×364)."""
    body = {'description': 'top-down view of a bright fantasy battle arena floor, ' + desc +
            ', one wide flat open floor fills the whole middle 80 percent of the image from the top edge to the bottom edge, '
            'small decorations only in thin strips along the far left and far right edges, no buildings, walls, stairs or cliffs at the top or bottom, '
            'no characters, no text, clean pixel art, bright cheerful colors',
            'image_size': {'width': 400, 'height': 364}, 'view': 'high top-down',
            'outline': 'lineless', 'shading': 'medium shading', 'detail': 'highly detailed'}
    if seed: body['seed'] = int(seed)
    r = call('POST', '/v2/create-image-pixflux', body)
    os.makedirs(OUT, exist_ok=True); unb64(r['image']).save(os.path.join(OUT, name + '.png')); print(name)


def icon(name, desc):
    """작은 아이템 아이콘 (48×48, 투명)."""
    body = {'description': desc + ', single game item icon, centered, bright cheerful colors, clean pixel art',
            'image_size': {'width': 48, 'height': 48}, 'no_background': True,
            'outline': 'single color outline', 'shading': 'medium shading', 'detail': 'medium detail'}
    r = call('POST', '/v2/create-image-bitforge', body)
    os.makedirs(OUT, exist_ok=True); unb64(r['image']).save(os.path.join(OUT, 'i_' + name + '.png')); print(name)


def arena(name, desc, strength=450, seed=None):
    """밑그림(ui/<name>.png: 가운데 바닥 + 양옆 꾸밈 띠)의 구도를 따라 한 장으로 자연스럽게 다시 그림."""
    from gen import b64
    from PIL import Image
    guide = Image.open(os.path.join(OUT, name + '.png')).convert('RGB')
    body = {'description': 'top-down view of a bright fantasy battle ground, ' + desc +
            ', a wide open flat floor in the middle from top to bottom, natural decorations along the left and right edges that blend smoothly into the floor, '
            'no characters, no text, clean pixel art, bright cheerful colors',
            'image_size': {'width': guide.width, 'height': guide.height}, 'view': 'high top-down',
            'outline': 'lineless', 'shading': 'medium shading', 'detail': 'highly detailed',
            'init_image': b64(guide), 'init_image_strength': int(strength)}
    if seed: body['seed'] = int(seed)
    r = call('POST', '/v2/create-image-pixflux', body)
    unb64(r['image']).save(os.path.join(OUT, name + '_a.png')); print(name)


def inpaint_floor(name, src, desc, x0=46, x1=354):
    """처음 그림(src)을 두고, 캐릭터가 서는 가운데(x0~x1, 위아래 전체)만 바닥으로 다시 칠함 → ui/<name>.png."""
    from gen import b64
    from PIL import Image, ImageDraw
    img = Image.open(src).convert('RGB')
    mask = Image.new('RGB', img.size, (0, 0, 0)); ImageDraw.Draw(mask).rectangle([x0, 0, x1, img.height], fill=(255, 255, 255))
    sz = {'width': img.width, 'height': img.height}
    r = call('POST', '/v2/inpaint-v3', {'description': desc, 'inpainting_image': {'image': b64(img), 'size': sz}, 'mask_image': {'image': b64(mask), 'size': sz}})
    j = wait(r['background_job_id'])
    unb64(first_image(j)).convert('RGB').save(os.path.join(OUT, name + '.png')); print(name)


if __name__ == '__main__':
    a = sys.argv[1:]
    {'ui': ui, 'obj': obj, 'mapbg': mapbg, 'uiref': uiref, 'battlebg': battlebg, 'icon': icon, 'arena': arena, 'inpaint': inpaint_floor}[a[0]](*a[1:])
