# 마왕 홍보 영상 배경음: 밝은 왕국풍 칩튠 34초 (C-G-Am-F, 128bpm). 직접 합성, 외부 음원 없음.
import numpy as np, wave, sys
SR = 44100; BPM = 128; BEAT = 60 / BPM; BARS = 18
out = sys.argv[1] if len(sys.argv) > 1 else "dk_bgm.wav"
N = int(SR * BEAT * 4 * BARS) + SR
mix = np.zeros(N)
def hz(n): return 440 * 2 ** ((n - 69) / 12)
def env(n, a=0.005, r=0.08):
    e = np.ones(n); k = int(a * SR); e[:k] = np.linspace(0, 1, k); rr = min(n, int(r * SR)); e[-rr:] *= np.linspace(1, 0, rr); return e
def tone(f, dur, kind, vol):
    n = int(dur * SR); t = np.arange(n) / SR; ph = (f * t) % 1
    w = {"sq": np.where(ph < .25, 1., -1.), "tri": 4 * np.abs(ph - .5) - 1, "saw": 2 * ph - 1}[kind]
    return w * env(n) * vol
def put(x, at):
    i = int(at * SR); mix[i:i + len(x)] += x[:max(0, N - i)]
chords = [(48, [60, 64, 67]), (43, [59, 62, 67]), (45, [60, 64, 69]), (41, [60, 65, 69])]
mel = [[72, 74, 76, 79, 76, 74, 72, 67], [74, 71, 74, 79, 78, 79, 74, 71], [72, 76, 81, 79, 76, 72, 76, 79], [77, 76, 74, 72, 74, 72, 69, 72]]
for bar in range(BARS):
    t0 = bar * 4 * BEAT; root, ch = chords[bar % 4]
    intro = bar < 2
    for b in range(8):   # bass: root/octave eighths
        put(tone(hz(root + (12 if b % 2 else 0)), BEAT / 2 * .9, "tri", .22), t0 + b * BEAT / 2)
    for b in range(4):   # arpeggio
        for k, n in enumerate(ch): put(tone(hz(n + 12), BEAT / 4 * .8, "sq", .045), t0 + b * BEAT + k * BEAT / 4 * (4 / 3) * .75)
    if not intro:
        for i, n in enumerate(mel[bar % 4]):
            put(tone(hz(n), BEAT / 2 * .85, "sq", .09), t0 + i * BEAT / 2)
    for b in range(8):   # hats + kick
        hh = np.random.default_rng(bar * 8 + b).uniform(-1, 1, int(.03 * SR)) * np.linspace(1, 0, int(.03 * SR)) * .05
        put(hh, t0 + b * BEAT / 2 + BEAT / 4)
        if b % 2 == 0 and not intro:
            n = int(.12 * SR); t = np.arange(n) / SR
            put(np.sin(2 * np.pi * (110 * np.exp(-t * 30) + 45) * t) * np.linspace(1, 0, n) * .35, t0 + b * BEAT / 2)
fade = int(2.5 * SR); end = int(BARS * 4 * BEAT * SR)
mix[end - fade:end] *= np.linspace(1, 0, fade); mix = mix[:end]
mix = np.tanh(mix * 1.2) * .8
with wave.open(out, "wb") as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((mix * 32767).astype(np.int16).tobytes())
print(out, round(end / SR, 1), "s")
