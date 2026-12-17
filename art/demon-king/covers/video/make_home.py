# 집 PC 녹화본으로 CrazyGames 미리보기 영상 두 개 (소리 없음, 첫 장면은 표지)
#   1) python3 decursor.py <녹화.mp4> clean.mp4 <게임 x y w h> <화살표 보이는 초> <화살표 x y>   (게임만 자르고 화살표 지움)
#   2) python3 make_home.py clean.mp4 <결과 폴더>
import os, subprocess, sys
src, out = sys.argv[1], sys.argv[2]
here = os.path.dirname(os.path.abspath(__file__)); cov = os.path.join(here, '..', 'final')
os.makedirs(out, exist_ok=True); tmp = os.path.join(out, 'parts'); os.makedirs(tmp, exist_ok=True)
# (시작 초, 길이, 세로 자를 때 위쪽 y). 튜토리얼 안내 창이 뜬 구간(1.5~2.9, 4.3~5.8, 8.5~9.6, 15.2~16.2)은 뺌
cuts = [(3.05, 1.1, 230), (5.95, 2.45, 230), (9.8, 5.2, 230), (16.3, 5.7, 230), (23.35, 0.65, 0), (28.0, 1.3, 300)]
COVER = 1.5
def ff(*a): subprocess.run(['ffmpeg', '-v', 'error', '-y', *a], check=True)
enc = ['-an', '-r', '30', '-c:v', 'libx264', '-crf', '18', '-preset', 'medium', '-pix_fmt', 'yuv420p']
for kind, W, H in (('portrait', 1080, 1620), ('landscape', 1920, 1080)):
    parts = []
    c = os.path.join(cov, 'portrait_800x1200.png' if kind == 'portrait' else 'landscape_1920x1080.png')
    p = os.path.join(tmp, f'{kind}_0.mp4'); ff('-loop', '1', '-t', str(COVER), '-i', c, '-vf', f'scale={W}:{H}:flags=lanczos', *enc, p); parts.append(p)
    bg = os.path.join(here, '..', 'src', 'castle_bg.png')
    for i, (a, d, y) in enumerate(cuts, 1):
        p = os.path.join(tmp, f'{kind}_{i}.mp4')
        if kind == 'portrait':
            ff('-ss', str(a), '-i', src, '-t', str(d), '-vf', f'scale=1080:1920:flags=lanczos,crop=1080:1620:0:{y}', *enc, p)
        else:
            ff('-loop', '1', '-i', bg, '-ss', str(a), '-i', src, '-t', str(d), '-filter_complex',
               '[0:v]scale=1920:3200:flags=neighbor,crop=1920:1080:0:700,boxblur=14:2,eq=brightness=-0.06[b];[1:v]scale=608:1080:flags=lanczos[g];[b][g]overlay=656:0:shortest=1', *enc, p)
        parts.append(p)
    lst = os.path.join(tmp, kind + '.txt'); open(lst, 'w').write(''.join(f"file '{os.path.abspath(q)}'\n" for q in parts))
    res = os.path.join(out, f'{kind}_{W}x{H}.mp4'); ff('-f', 'concat', '-safe', '0', '-i', lst, '-c', 'copy', res)
    print(res, round(os.path.getsize(res) / 1e6, 1), 'MB')
