"""PixelLab API로 마왕 캐릭터 시험 그림 만들기.

키는 이 파일이나 로그에 절대 두지 않음. 클라우드 세션의 네트워크 프록시가
api.pixellab.ai 요청에 저장된 키(Network secret)를 넣어 줌. 로컬에서 쓸 때만
환경 변수 PIXELLAB_KEY를 읽음 (출력하지 않음).

python gen.py balance
python gen.py still <id> "<설명>" [크기=64] [시드]      → out/<id>_still.png
python gen.py anim  <id> "<동작>" [프레임=4]           → out/<id>_<동작>.png (가로 시트)
style 참고 그림: 지금 게임 스프라이트(Assets/Resources/Art/units/<id>.png)의 첫 프레임
"""
import base64, io, json, os, ssl, sys, time, urllib.request, urllib.error
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
UNITS = os.path.join(ROOT, 'unity', 'DemonKing', 'Assets', 'Resources', 'Art', 'units')
OUT = os.path.join(HERE, 'out')
API = 'https://api.pixellab.ai'
STYLE = 'cute chibi fantasy RPG character, bright colors, side view facing right, full body, clean pixel art'


def ctx():
    ca = '/root/.ccr/ca-bundle.crt'
    return ssl.create_default_context(cafile=ca) if os.path.exists(ca) else ssl.create_default_context()


def call(method, path, body=None):
    # 프록시가 진짜 키로 바꿔 넣음. 로컬이면 PIXELLAB_KEY.
    key = os.environ.get('PIXELLAB_KEY', 'proxy-injected')
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(API + path, data=data, method=method,
                                 headers={'Authorization': 'Bearer ' + key, 'Content-Type': 'application/json'})
    try:
        with urllib.request.urlopen(req, context=ctx(), timeout=300) as r:
            return json.loads(r.read().decode())
    except urllib.error.HTTPError as e:
        msg = e.read().decode(errors='replace')[:400]
        sys.exit(f'HTTP {e.code} {path}: {msg}')


def b64(img):
    buf = io.BytesIO(); img.save(buf, 'PNG')
    return {'type': 'base64', 'base64': base64.b64encode(buf.getvalue()).decode(), 'format': 'png'}


def unb64(obj):
    s = obj['base64'] if isinstance(obj, dict) else obj
    if s.startswith('data:'): s = s.split(',', 1)[1]
    return Image.open(io.BytesIO(base64.b64decode(s))).convert('RGBA')


def ref_frame(uid, size):
    """지금 스프라이트 첫 프레임을 size×size 캔버스 가운데 아래에 놓은 참고 그림."""
    old = os.path.join(HERE, 'old_units', uid + '.png')   # 원래 손 픽셀 시트 (units.py로 다시 만들 수 있음)
    if not os.path.exists(old): return None              # 손 픽셀 그림이 없는 새 캐릭터: 참고 그림 없이
    sheet = Image.open(old).convert('RGBA')
    f = sheet.crop((0, 0, 44, 52))
    k = max(1, min(size // 44, size // 52))
    f = f.resize((44 * k, 52 * k), Image.NEAREST)
    c = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    c.paste(f, ((size - f.width) // 2, size - f.height), f)
    return c


def usage(r):
    u = r.get('usage') or {}
    return f"(비용 ${u.get('usd', '?')})"


def still(uid, desc, size=64, seed=None):
    body = {
        'description': f'{desc}, {STYLE}',
        'image_size': {'width': size, 'height': size},
        'no_background': True,
        'view': 'side', 'direction': 'east',
        'outline': 'single color outline', 'shading': 'medium shading', 'detail': 'medium detail',
        'style_image': b64(ref_frame(uid, size)), 'style_strength': 35,
        'text_guidance_scale': 8,
    }
    if seed is not None: body['seed'] = int(seed)
    r = call('POST', '/v2/create-image-bitforge', body)
    os.makedirs(OUT, exist_ok=True)
    p = os.path.join(OUT, f'{uid}_still.png'); unb64(r['image']).save(p)
    print('saved', os.path.relpath(p, ROOT), usage(r))


def anim(uid, action, frames=4):
    first = Image.open(os.path.join(OUT, f'{uid}_still.png')).convert('RGBA')
    r = call('POST', '/v2/animate-with-text-v3',
             {'first_frame': b64(first), 'action': action, 'frame_count': int(frames), 'no_background': True})
    job = r['background_job_id']
    for _ in range(120):
        time.sleep(4)
        j = call('GET', f'/v2/background-jobs/{job}')
        if j.get('status') == 'completed': break
        if j.get('status') == 'failed': sys.exit('animation failed: ' + json.dumps(j.get('last_response'))[:300])
    else:
        sys.exit('timeout')
    imgs = [unb64(i) for i in j['last_response']['images']]
    w, h = imgs[0].size
    sheet = Image.new('RGBA', (w * len(imgs), h), (0, 0, 0, 0))
    for i, im in enumerate(imgs): sheet.paste(im, (i * w, 0))
    name = action.split()[0]
    p = os.path.join(OUT, f'{uid}_{name}.png'); sheet.save(p)
    print('saved', os.path.relpath(p, ROOT), len(imgs), 'frames', usage(j))


if __name__ == '__main__':
    a = sys.argv[1:]
    if not a: sys.exit(__doc__)
    if a[0] == 'balance': print(json.dumps(call('GET', '/v1/balance')))
    elif a[0] == 'still': still(a[1], a[2], *(int(x) for x in a[3:5]))
    elif a[0] == 'anim': anim(a[1], a[2], *a[3:4])
    else: sys.exit(__doc__)
