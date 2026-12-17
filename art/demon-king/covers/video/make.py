# CrazyGames 미리보기 영상 두 개 (소리 없음, 첫 장면은 표지): 가로 1920x1080, 세로 2:3 1080x1620
#   python3 art/demon-king/covers/video/make.py <rec.cjs 출력 폴더> <결과 폴더>
import json, os, subprocess, sys
raw, out = sys.argv[1], sys.argv[2]
here = os.path.dirname(os.path.abspath(__file__)); cov = os.path.join(here, '..', 'final')
os.makedirs(out, exist_ok=True); tmp = os.path.join(out, 'parts'); os.makedirs(tmp, exist_ok=True)
m = json.load(open(os.path.join(raw, 'marks.json')))
# (장면, 시작, 길이, 세로 자를 때 위쪽 y)
cuts = [('forest', 6, 4, 0), ('frost', 0, 4, 0), ('join', 0.3, 2.2, 150), ('elf', 2, 3, 0), ('cutin', 8.5, 2, 120), ('map', 0.4, 2, 120)]
COVER = 1.5
def ff(*a): subprocess.run(['ffmpeg', '-v', 'error', '-y', *a], check=True)
enc = ['-an', '-r', '30', '-c:v', 'libx264', '-crf', '18', '-preset', 'medium', '-pix_fmt', 'yuv420p']
for kind, W, H in (('portrait', 1080, 1620), ('landscape', 1920, 1080)):
    parts = []
    c = os.path.join(cov, 'portrait_800x1200.png' if kind == 'portrait' else 'landscape_1920x1080.png')
    p = os.path.join(tmp, f'{kind}_0.mp4'); ff('-loop', '1', '-t', str(COVER), '-i', c, '-vf', f'scale={W}:{H}:flags=lanczos', *enc, p); parts.append(p)
    bg = os.path.join(here, '..', 'src', 'castle_bg.png')   # 양옆 배경: 표지와 같은 성 (제목 글자가 비치지 않게 표지 대신 배경만)
    for i, (n, a, d, y) in enumerate(cuts, 1):
        src = os.path.join(raw, n + '.webm'); p = os.path.join(tmp, f'{kind}_{i}.mp4'); ss = str(m[n] + a)
        if kind == 'portrait':
            ff('-ss', ss, '-i', src, '-t', str(d), '-vf', f'crop=1080:1620:0:{y}', *enc, p)
        else:   # 세로 게임 화면을 가운데, 양옆은 흐리게 한 표지 (검은 띠 없음)
            ff('-loop', '1', '-i', bg, '-ss', ss, '-i', src, '-t', str(d), '-filter_complex',
               '[0:v]scale=1920:3200:flags=neighbor,crop=1920:1080:0:700,boxblur=14:2,eq=brightness=-0.06[b];[1:v]scale=608:1080:flags=lanczos[g];[b][g]overlay=656:0:shortest=1', *enc, p)
        parts.append(p)
    lst = os.path.join(tmp, kind + '.txt'); open(lst, 'w').write(''.join(f"file '{os.path.abspath(q)}'\n" for q in parts))
    res = os.path.join(out, f'{kind}_{W}x{H}.mp4'); ff('-f', 'concat', '-safe', '0', '-i', lst, '-c', 'copy', res)
    print(res, round(os.path.getsize(res) / 1e6, 1), 'MB')
