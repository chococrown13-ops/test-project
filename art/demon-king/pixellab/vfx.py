"""PixelLab 효과(VFX): 스프라이트 시트 + 프레임 정보 내려받기.

python vfx.py <이름> "<설명>"   → fx/<이름>.png, fx/<이름>.json
"""
import json, os, sys, time, urllib.request
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, ctx, HERE

OUT = os.path.join(HERE, 'fx')


def fetch(url, path):
    # 결과 파일 링크는 인증이 필요 없음. 링크 자체는 로그에 남기지 않음
    with urllib.request.urlopen(url, context=ctx(), timeout=120) as r, open(path, 'wb') as f: f.write(r.read())


def vfx(name, desc):
    r = call('POST', '/v2/vfx', {'description': desc, 'artist': 'lite', 'name': name})
    job = r['background_job_id']
    for _ in range(90):
        time.sleep(6)
        j = call('GET', f'/v2/background-jobs/{job}')
        if j.get('status') == 'completed': break
        if j.get('status') == 'failed': sys.exit(f'{name} 실패: ' + json.dumps(j.get('last_response'))[:300])
    else: sys.exit(f'{name} 시간 초과')
    lr = j['last_response']; files = lr.get('files') or {}
    os.makedirs(OUT, exist_ok=True)
    items = files.items() if isinstance(files, dict) else [(f.get('name', ''), f.get('url')) for f in files]
    got = []
    for k, url in items:
        if not url: continue
        if k.endswith('.png') and 'normals' not in k: fetch(url, os.path.join(OUT, name + '.png')); got.append('png')
        elif k.endswith('.json'): fetch(url, os.path.join(OUT, name + '.json')); got.append('json')
    print(name, got, 'canvas', lr.get('canvas'), 'frames', lr.get('frames'), 'fps', lr.get('fps'))


if __name__ == '__main__':
    vfx(sys.argv[1], sys.argv[2])
