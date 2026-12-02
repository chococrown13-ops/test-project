import "@fontsource/noto-sans-kr/400.css";
import "@fontsource/noto-sans-kr/700.css";
import "@fontsource/noto-sans-kr/900.css";
import { AbsoluteFill, Easing, OffthreadVideo, Sequence, interpolate, staticFile, useCurrentFrame } from "remotion";

// 30 s trailer for 내 도시 더 크게: one build, start to finish, told in the game's own steps.
// Look: a planning-map ground (the game's grass and road greys), captions set like street signs.
const C = { grass: "#dfe9cf", grassDeep: "#2f4a24", road: "#3b3f45", paper: "#f7f6f0", ink: "#1d2420", sign: "#1f5fbf" };
const FONT = "'Noto Sans KR', sans-serif";
const X = 12; // crossfade frames

type Shot = { clip: string; from: number; len: number; rate: number; step: string; line: string };
const TITLE = 84;
const SHOTS: Shot[] = [
  { clip: "roads", from: 0, len: 150, rate: 1.3, step: "1", line: "빈 땅에 길을 깔고" },
  { clip: "zones", from: 0, len: 150, rate: 1.6, step: "2", line: "주거·상업·공업 구역을 칠하면" },
  { clip: "grow", from: 0, len: 180, rate: 2, step: "3", line: "집과 가게가 하나씩 들어서요" },
  { clip: "civic", from: 0, len: 120, rate: 1.75, step: "4", line: "병원, 주차장, 동네 시설까지" },
  { clip: "real", from: 0, len: 105, rate: 1, step: "5", line: "그림체는 실사로도 바꿀 수 있어요" },
];
const END = 150;
const starts: number[] = [];
let t = TITLE - X;
for (const s of SHOTS) { starts.push(t); t += s.len - X; }
const END_AT = t;
export const TOTAL = END_AT + END;

const fade = (f: number, len: number) =>
  interpolate(f, [0, X, len - X, len], [0, 1, 1, 0], { extrapolateLeft: "clamp", extrapolateRight: "clamp" });

const Clip = ({ s }: { s: Shot }) => {
  const f = useCurrentFrame();
  const zoom = interpolate(f, [0, s.len], [1.0, 1.06]);
  const capIn = interpolate(f, [8, 26], [0, 1], { extrapolateLeft: "clamp", extrapolateRight: "clamp", easing: Easing.out(Easing.cubic) });
  return (
    <AbsoluteFill style={{ opacity: fade(f, s.len) }}>
      <AbsoluteFill style={{ transform: `scale(${zoom})` }}>
        <OffthreadVideo src={staticFile(s.clip + ".mp4")} playbackRate={s.rate} muted style={{ width: "100%", height: "100%", objectFit: "cover" }} />
      </AbsoluteFill>
      <AbsoluteFill style={{ background: "linear-gradient(to top, rgba(10,20,10,.55), rgba(10,20,10,0) 32%)" }} />
      <div style={{ position: "absolute", left: 96, bottom: 92, display: "flex", alignItems: "center", gap: 22, opacity: capIn, transform: `translateY(${(1 - capIn) * 24}px)` }}>
        <div style={{ width: 74, height: 74, borderRadius: 37, background: C.sign, color: "#fff", fontFamily: FONT, fontWeight: 900, fontSize: 40, display: "flex", alignItems: "center", justifyContent: "center", border: "5px solid #fff", boxShadow: "0 4px 18px rgba(0,0,0,.3)" }}>{s.step}</div>
        <div style={{ fontFamily: FONT, fontWeight: 700, fontSize: 58, color: "#fff", letterSpacing: -1, textShadow: "0 3px 16px rgba(0,0,0,.45)" }}>{s.line}</div>
      </div>
    </AbsoluteFill>
  );
};

// The planning-map ground: grass with a street grid drawn in, like the game's empty map.
const Ground = ({ drift }: { drift: number }) => (
  <AbsoluteFill style={{ background: C.grass }}>
    <svg width="1920" height="1080" style={{ position: "absolute", inset: 0 }}>
      <g transform={`translate(${-drift} 0) rotate(-24 960 540)`} stroke={C.road} strokeOpacity={0.16} fill="none">
        {Array.from({ length: 16 }, (_, i) => <line key={"v" + i} x1={-400 + i * 220} y1={-600} x2={-400 + i * 220} y2={1700} strokeWidth={i % 4 === 1 ? 26 : 10} />)}
        {Array.from({ length: 12 }, (_, i) => <line key={"h" + i} x1={-600} y1={-500 + i * 200} x2={2600} y2={-500 + i * 200} strokeWidth={i % 3 === 2 ? 26 : 10} />)}
      </g>
    </svg>
  </AbsoluteFill>
);

const Title = () => {
  const f = useCurrentFrame();
  const a = interpolate(f, [4, 26], [0, 1], { extrapolateLeft: "clamp", extrapolateRight: "clamp", easing: Easing.out(Easing.cubic) });
  return (
    <AbsoluteFill style={{ opacity: fade(f + X, TITLE + X) }}>
      <Ground drift={f * 0.6} />
      <AbsoluteFill style={{ alignItems: "center", justifyContent: "center", fontFamily: FONT, color: C.grassDeep }}>
        <div style={{ fontSize: 40, fontWeight: 700, opacity: a, letterSpacing: 2, marginBottom: 10 }}>혼자 만든 도시 건설 게임</div>
        <div style={{ fontSize: 168, fontWeight: 900, letterSpacing: -6, lineHeight: 1, transform: `translateY(${(1 - a) * 30}px)`, opacity: a, color: C.ink }}>내 도시 더 크게</div>
      </AbsoluteFill>
    </AbsoluteFill>
  );
};

const End = () => {
  const f = useCurrentFrame();
  const a = (d: number) => interpolate(f, [X + d, X + d + 18], [0, 1], { extrapolateLeft: "clamp", extrapolateRight: "clamp", easing: Easing.out(Easing.cubic) });
  const lines = ["웹 브라우저와 안드로이드에서", "구글 계정으로 어디서든 이어서", "무료로 플레이"];
  return (
    <AbsoluteFill style={{ opacity: interpolate(f, [0, X], [0, 1], { extrapolateRight: "clamp" }) }}>
      <Ground drift={f * 0.6} />
      <AbsoluteFill style={{ padding: "0 150px", justifyContent: "center", fontFamily: FONT, color: C.ink }}>
        <div style={{ fontSize: 112, fontWeight: 900, letterSpacing: -4, opacity: a(0) }}>내 도시 더 크게</div>
        <div style={{ marginTop: 34, display: "flex", flexDirection: "column", gap: 18 }}>
          {lines.map((l, i) => (
            <div key={l} style={{ display: "flex", alignItems: "center", gap: 20, fontSize: 48, fontWeight: 700, opacity: a(10 + i * 8), transform: `translateX(${(1 - a(10 + i * 8)) * -30}px)` }}>
              <span style={{ width: 34, height: 12, borderRadius: 6, background: C.sign, display: "inline-block" }} />{l}
            </div>
          ))}
        </div>
      </AbsoluteFill>
    </AbsoluteFill>
  );
};

export const Trailer = () => (
  <AbsoluteFill style={{ background: C.grass }}>
    <Sequence durationInFrames={TITLE}><Title /></Sequence>
    {SHOTS.map((s, i) => <Sequence key={s.clip} from={starts[i]} durationInFrames={s.len}><Clip s={s} /></Sequence>)}
    <Sequence from={END_AT - X} durationInFrames={END + X}><End /></Sequence>
  </AbsoluteFill>
);
