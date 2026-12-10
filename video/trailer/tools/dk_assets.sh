#!/usr/bin/env bash
# 대타 용사는 마왕 홍보 영상 재료를 public/dk/ 에 모음: 녹화(dk_raw/)에서 장면 자르기 + 게임 글꼴·효과음·그림 + 배경음 합성
# video/trailer 에서: node tools/dk_rec.cjs && bash tools/dk_assets.sh && npm run render:dk
set -e
G=../../unity/DemonKing/Assets/Resources; D=public/dk; mkdir -p $D
python3 - <<'PY'
import json, subprocess
m = json.load(open('dk_raw/marks.json'))
cuts = {'talk':(0.3,6),'cutin':(0,3.6),'frost':(2.2,5.6),'forest':(0.2,4.2),'elf':(0,3.2),'cave':(0,3.4),'join':(0.3,2.6),'team':(0.6,2.6),'evolve':(3.2,3.4),'map':(0.4,3.6)}
for n, (a, d) in cuts.items():
    subprocess.run(['ffmpeg','-v','error','-y','-ss',str(m[n]+a),'-i',f'dk_raw/{n}.webm','-t',str(d),'-an','-r','30','-c:v','libx264','-crf','17','-pix_fmt','yuv420p',f'public/dk/{n}.mp4'], check=True)
PY
cp $G/Audio/{ult3,ult2,boom,hit_big,win,magic}.wav $G/Fonts/{BlackHanSans-Regular,GowunDodum-Regular}.ttf $G/Art/demonking.png $D/
for u in guard dwarf captain mage imp sprite elf wolf bear elder; do cp $G/Art/units/$u.png $D/u_$u.png; done
${PYTHON:-python3} tools/dk_bgm.py   # numpy 필요 $D/bgm.wav
