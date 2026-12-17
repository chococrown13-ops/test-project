# 집에서 녹화한 화면에서 게임 부분만 잘라 내고 마우스 화살표를 지움 (CrazyGames: 커서 금지)
#   python3 decursor.py <녹화.mp4> <결과.mp4> <x> <y> <w> <h> <화살표가 보이는 초> <화살표 x> <화살표 y>
import sys, subprocess, cv2, numpy as np
src, out = sys.argv[1], sys.argv[2]
X, Y, W, H = map(int, sys.argv[3:7]); t = float(sys.argv[7]); cx, cy = int(sys.argv[8]), int(sys.argv[9])
cap = cv2.VideoCapture(src); fps = cap.get(cv2.CAP_PROP_FPS)
cap.set(cv2.CAP_PROP_POS_MSEC, t * 1000); ok, f = cap.read(); assert ok
# 화살표 본: 끝점(cx,cy)에서 12x19, 검은 테두리와 흰 속
tpl = f[cy:cy + 19, cx:cx + 12].copy(); g = tpl.mean(2)
shape = ((g < 70) | (g > 235)).astype(np.uint8)
shape[:, :] = cv2.morphologyEx(shape, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
tmask = cv2.merge([shape * 255] * 3)
cap.set(cv2.CAP_PROP_POS_FRAMES, 0)
enc = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'bgr24', '-s', f'{W}x{H}', '-r', str(fps), '-i', '-',
                        '-c:v', 'libx264', '-crf', '8', '-pix_fmt', 'yuv444p', out], stdin=subprocess.PIPE)
n = hit = 0
while True:
    ok, f = cap.read()
    if not ok: break
    res = cv2.matchTemplate(f, tpl, cv2.TM_SQDIFF, mask=tmask)
    v, _, loc, _ = cv2.minMaxLoc(res)
    score = v / shape.sum() / 3
    if score < 900:   # 화살표를 찾음 → 그 자리를 주변 색으로 메움
        hit += 1
        m = np.zeros(f.shape[:2], np.uint8)
        m[loc[1]:loc[1] + 19, loc[0]:loc[0] + 12] = shape * 255
        m = cv2.dilate(m, np.ones((3, 3), np.uint8), iterations=2)
        f = cv2.inpaint(f, m, 4, cv2.INPAINT_TELEA)
    enc.stdin.write(np.ascontiguousarray(f[Y:Y + H, X:X + W]).tobytes()); n += 1
enc.stdin.close(); enc.wait()
print('frames', n, 'cursor removed', hit)
