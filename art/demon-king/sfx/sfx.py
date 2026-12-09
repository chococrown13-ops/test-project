"""대타 용사는 마왕: 효과음을 수식으로 합성 (외부 소리 없음). 22050Hz 모노 16비트 WAV → Assets/Resources/Audio/"""
import numpy as np, wave, os, sys
R = 22050
OUT = sys.argv[1] if len(sys.argv) > 1 else "."
rng = np.random.default_rng(7)

def t(d): return np.arange(int(R * d)) / R
def env(d, a=0.003, k=8.0):            # 짧은 공격 + 지수 감쇠
    x = t(d); e = np.exp(-x * k); n = max(1, int(R * a)); e[:n] *= np.linspace(0, 1, n); return e
def sweep(f0, f1, d, shape="sin"):
    x = t(d); f = f0 * (f1 / f0) ** (x / d); ph = 2 * np.pi * np.cumsum(f) / R
    if shape == "sq": return np.sign(np.sin(ph))
    if shape == "tri": return 2 / np.pi * np.arcsin(np.sin(ph))
    return np.sin(ph)
def noise(d): return rng.uniform(-1, 1, int(R * d))
def lp(x, k):                           # 아주 단순한 저역 통과 (k 0~1, 작을수록 둔함)
    y = np.zeros_like(x); a = 0
    for i, v in enumerate(x): a += k * (v - a); y[i] = a
    return y
def hp(x, k): return x - lp(x, k)
def pad(x, d): return np.concatenate([x, np.zeros(max(0, int(R * d) - len(x)))])
def mix(*xs):
    n = max(len(x) for x in xs); return sum(pad(x, n / R) for x in xs)
def save(name, x, gain=0.9):
    x = x / (np.max(np.abs(x)) + 1e-9) * gain
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype(np.int16).tobytes())

# 일반 타격: 둔탁한 퍽 (저음 쿵 + 짧은 잡음)
save("hit", mix(sweep(180, 60, .09) * env(.09, k=30), lp(noise(.05), .35) * env(.05, k=60) * .8), .7)
# 큰 타격: 더 낮고 길게 + 바삭한 깨짐
save("hit_big", mix(sweep(140, 40, .22) * env(.22, k=14), lp(noise(.12), .5) * env(.12, k=28), hp(noise(.06), .3) * env(.06, k=70) * .5), .95)
# 폭발(3연결·마왕): 쿵 + 우르릉
save("boom", mix(sweep(90, 28, .6) * env(.6, k=5), lp(noise(.6), .08) * env(.6, k=4) * 1.2, lp(noise(.08), .6) * env(.08, k=40)), .95)
# 화살·원거리 발사: 휙
save("shot", hp(noise(.12), .5) * np.sin(np.linspace(0, np.pi, int(R * .12))) * .6 + sweep(900, 500, .12, "tri") * env(.12, k=25) * .3, .5)
# 마법: 위로 올라가는 반짝임
save("magic", mix(sweep(400, 1600, .25, "tri") * env(.25, k=9), sweep(800, 3200, .25) * env(.25, k=12) * .4), .55)
# 궁극기 발동 1·2·3연결: 점점 크고 높게
for n, (f0, d) in enumerate([(300, .18), (360, .26), (420, .38)], 1):
    notes = [f0 * r for r in [1, 1.25, 1.5, 2][: n + 1]]
    x = np.concatenate([sweep(f, f * 1.02, d / len(notes), "sq") * env(d / len(notes), k=10) for f in notes])
    save(f"ult{n}", mix(lp(x, .3), hp(noise(d), .6) * env(d, k=6) * .25), .6 + .1 * n)
# 회복: 맑은 두 음
save("heal", mix(np.sin(2 * np.pi * 880 * t(.35)) * env(.35, k=7), pad(np.zeros(int(R * .08)), .08), ) + 0, .4)
h = np.concatenate([np.sin(2 * np.pi * 784 * t(.12)) * env(.12, k=10), np.sin(2 * np.pi * 1175 * t(.3)) * env(.3, k=8)])
save("heal", h, .45)
# 방어막: 금속 땡
save("shield", mix(*[np.sin(2 * np.pi * f * t(.4)) * env(.4, k=7) * a for f, a in [(620, 1), (1470, .5), (2330, .3)]]), .45)
# 약화·동상: 낮게 꺼지는 소리
save("debuff", sweep(500, 150, .25, "tri") * env(.25, k=7), .45)
# 강화: 짧게 올라감
save("buff", sweep(400, 900, .18, "sq") * env(.18, k=12) * .5, .35)
# 쓰러짐: 털썩
save("ko", mix(sweep(120, 45, .3) * env(.3, k=9), lp(noise(.2), .2) * env(.2, k=15)), .7)
# 블록 떨어짐 / 블록 누름 / 버튼
save("drop", sweep(1200, 900, .05, "tri") * env(.05, k=50), .25)
save("tap", sweep(700, 1100, .06, "sq") * env(.06, k=40), .3)
save("click", sweep(1500, 1300, .03, "tri") * env(.03, k=80), .25)
# 웨이브: 북 둥
save("wave", mix(sweep(110, 70, .35) * env(.35, k=8), lp(noise(.05), .4) * env(.05, k=50) * .5), .7)
# 승리 / 패배
win = np.concatenate([np.sign(np.sin(2 * np.pi * f * t(d))) * env(d, k=4) for f, d in [(523, .12), (659, .12), (784, .12), (1047, .5)]])
save("win", lp(win, .25), .55)
lose = np.concatenate([np.sign(np.sin(2 * np.pi * f * t(d))) * env(d, k=3) for f, d in [(392, .2), (330, .2), (262, .6)]])
save("lose", lp(lose, .2), .5)
print("ok")
