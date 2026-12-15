"""도트 해상도 시험: 동료 셋을 96·128로 만들어 지금(64)과 나란히 비교 → hd_compare.png"""
import os, sys
from concurrent.futures import ThreadPoolExecutor
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, b64, unb64, ref_frame, OUT
from roster import ROSTER, STYLE, NEG

IDS = ['guard', 'mage', 'imp']; SIZES = [96, 128]
HD = os.path.join(OUT, 'hd'); os.makedirs(HD, exist_ok=True)

def make(uid, size):
    p = os.path.join(HD, f'{uid}_{size}.png')
    if os.path.exists(p): return p
    desc, cov, _ = ROSTER[uid]
    body = {'description': f'{desc}, {STYLE}', 'image_size': {'width': size, 'height': size}, 'no_background': True,
            'view': 'side', 'direction': 'south-east', 'outline': 'single color outline', 'shading': 'detailed shading',
            'detail': 'highly detailed', 'coverage_percentage': cov, 'text_guidance_scale': 8, 'negative_description': NEG}
    still = Image.open(os.path.join(OUT, f'{uid}_still.png')).convert('RGBA')   # 지금 그림을 색·화풍 참고로
    body['style_image'] = b64(still.resize((size, size), Image.NEAREST)); body['style_strength'] = 30
    r = call('POST', '/v2/create-image-bitforge', body)
    unb64(r['image']).save(p); return p

if __name__ == '__main__':
    with ThreadPoolExecutor(3) as ex: print(list(ex.map(lambda a: make(*a), [(u, s) for u in IDS for s in SIZES])))
    D = 384; pad = 24
    c = Image.new('RGBA', (pad + (D + pad) * 3, 70 + (D + pad) * len(IDS)), (238, 232, 214, 255))
    d = ImageDraw.Draw(c)
    try: f = ImageFont.load_default(size=32)
    except Exception: f = ImageFont.load_default()
    for k, t in enumerate(['now 64px', '96px', '128px']): d.text((pad + k * (D + pad) + 10, 18), t, fill=(60, 50, 40), font=f)
    for r, u in enumerate(IDS):
        imgs = [Image.open(os.path.join(OUT, f'{u}_still.png'))] + [Image.open(os.path.join(HD, f'{u}_{s}.png')) for s in SIZES]
        for k, im in enumerate(imgs):
            im = im.convert('RGBA'); im = im.resize((D, D), Image.NEAREST)
            c.alpha_composite(im, (pad + k * (D + pad), 70 + r * (D + pad)))
    c.save(os.path.join(os.path.dirname(OUT), 'hd_compare.png')); print('hd_compare.png', c.size)
