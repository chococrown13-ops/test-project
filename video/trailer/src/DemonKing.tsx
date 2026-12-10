import { AbsoluteFill, Audio, Easing, Img, OffthreadVideo, Sequence, interpolate, staticFile, useCurrentFrame } from "remotion";

// 대타 용사는 마왕: 세로(9:16) 홍보 영상. 게임 녹화(웹판 1080x1920) 위에 게임 안 알림판 모양의 자막.
// 색과 글꼴은 게임 그대로: 왕국 크림색 종이, 금색 테두리, 마왕 진홍, Black Han Sans + Gowun Dodum.
const C = { paper: "#f6eedd", ink: "#3a2a1c", dim: "#7a6a58", gold: "#d98a00", crimson: "#a8243a", sky: "#dbe7f6" };
const fontCss = `
@font-face { font-family: 'BlackHan'; src: url('${staticFile("dk/BlackHanSans-Regular.ttf")}'); }
@font-face { font-family: 'Gowun'; src: url('${staticFile("dk/GowunDodum-Regular.ttf")}'); }`;
const TITLE_F = "'BlackHan', sans-serif";
const BODY_F = "'Gowun', sans-serif";
const X = 8; // crossfade frames

type Shot = { clip: string; len: number; rate?: number; top?: boolean; tag?: string; line: string; sub?: string; sfx?: [string, number][] };
const INTRO = 66;
const SHOTS: Shot[] = [
  { clip: "talk", len: 132, top: true, line: "용사가 사라진 다음 날", sub: "여신이 고른 대타 용사는… 마왕?!" },
  { clip: "cutin", len: 104, line: "블록을 이어서 궁극기!", sub: "같은 동료 블록을 붙여 쓰면 더 세게", sfx: [["ult2", 40], ["ult3", 74]] },
  { clip: "frost", len: 134, rate: 1.25, line: "마지막 한 방은 마왕의 일격", sub: "힘 조각을 되찾을수록 강해져요", sfx: [["boom", 54], ["hit_big", 60]] },
  { clip: "forest", len: 78, rate: 1.3, tag: "2장", line: "엘프의 숲 변두리" },
  { clip: "elf", len: 70, rate: 1.2, tag: "3장", line: "얼어붙은 성수" },
  { clip: "cave", len: 70, rate: 1.2, tag: "보물 동굴", line: "전용 장비를 찾아서" },
  { clip: "join", len: 74, line: "흩어진 동료를 모으고", sub: "10명의 동료, 저마다 고유 궁극기", sfx: [["win", 6]] },
  { clip: "team", len: 74, line: "특성을 맞춰 파티 짜기", sub: "인간과 마족이 함께면 휴전 보너스" },
  { clip: "evolve", len: 96, line: "Lv 20이 되면 진화", sub: "방랑 견습생 루미 → 대마법사 루미", sfx: [["magic", 18]] },
  { clip: "map", len: 90, line: "왕국 지도를 따라 36스테이지", sub: "방치해도 경험치가 쌓여요" },
];
const OUTRO = 120;
const starts: number[] = [];
let t = INTRO - X;
for (const s of SHOTS) { starts.push(t); t += s.len - X; }
const OUT_AT = t;
export const DK_TOTAL = OUT_AT + OUTRO;

const ease = (f: number, a: number, b: number) =>
  interpolate(f, [a, b], [0, 1], { extrapolateLeft: "clamp", extrapolateRight: "clamp", easing: Easing.out(Easing.cubic) });
const fade = (f: number, len: number) =>
  interpolate(f, [0, X, len - X, len], [0, 1, 1, 0], { extrapolateLeft: "clamp", extrapolateRight: "clamp" });

// 게임 위쪽 왕국 깃발 줄
const Bunting = ({ y }: { y: number }) => (
  <svg width={1080} height={70} style={{ position: "absolute", left: 0, top: y }}>
    <path d="M0 10 Q540 46 1080 10" stroke={C.gold} strokeWidth={4} fill="none" />
    {Array.from({ length: 18 }, (_, i) => {
      const x = 30 + i * 60; const yy = 10 + 36 * (1 - Math.pow((x - 540) / 540, 2));
      return <path key={i} d={`M${x - 18} ${yy} L${x + 18} ${yy} L${x} ${yy + 34} Z`} fill={[C.crimson, "#3f7fc4", C.gold][i % 3]} />;
    })}
  </svg>
);

const Pixel = ({ src, size, style }: { src: string; size: number; style?: React.CSSProperties }) => (
  <Img src={staticFile(src)} style={{ width: size, height: size * 52 / 44, imageRendering: "pixelated", objectFit: "cover", objectPosition: "0 0", ...style }} />
);

const Caption = ({ s, f }: { s: Shot; f: number }) => {
  const a = ease(f, 6, 22);
  return (
    <div style={{ position: "absolute", left: 60, right: 60, ...(s.top ? { top: 150 } : { bottom: 70 }), opacity: a, transform: `translateY(${(1 - a) * 40}px)` }}>
      <div style={{ background: C.paper, border: `6px solid ${C.gold}`, borderRadius: 26, padding: "30px 40px 34px", boxShadow: "0 10px 30px rgba(60,40,10,.28)" }}>
        {s.tag && <div style={{ display: "inline-block", fontFamily: TITLE_F, fontSize: 40, color: "#fff", background: C.crimson, borderRadius: 14, padding: "4px 20px 8px", marginBottom: 14 }}>{s.tag}</div>}
        <div style={{ fontFamily: TITLE_F, fontSize: 82, lineHeight: 1.12, color: C.ink, letterSpacing: -1 }}>{s.line}</div>
        {s.sub && <div style={{ fontFamily: BODY_F, fontSize: 44, color: C.dim, marginTop: 12 }}>{s.sub}</div>}
      </div>
    </div>
  );
};

const Clip = ({ s }: { s: Shot }) => {
  const f = useCurrentFrame();
  const zoom = interpolate(f, [0, s.len], [1.0, 1.04]);
  return (
    <AbsoluteFill style={{ opacity: fade(f, s.len) }}>
      <AbsoluteFill style={{ transform: `scale(${zoom})`, transformOrigin: "50% 35%" }}>
        <OffthreadVideo src={staticFile(`dk/${s.clip}.mp4`)} playbackRate={s.rate ?? 1} muted style={{ width: "100%", height: "100%", objectFit: "cover" }} />
      </AbsoluteFill>
      <Caption s={s} f={f} />
      {(s.sfx ?? []).map(([name, at]) => <Sequence key={name + at} from={at}><Audio src={staticFile(`dk/${name}.wav`)} volume={0.7} /></Sequence>)}
    </AbsoluteFill>
  );
};

const Ground = () => (
  <AbsoluteFill style={{ background: `linear-gradient(${C.sky} 0, ${C.sky} 22%, ${C.paper} 22%)` }}>
    <svg width={1080} height={430} style={{ position: "absolute", top: 0 }}>
      {[[60, 300, 160, 120], [240, 260, 120, 160], [380, 220, 90, 200], [480, 150, 120, 270], [620, 230, 110, 190], [760, 270, 160, 150], [930, 290, 150, 130]].map(([x, y, w, h], i) => (
        <rect key={i} x={x} y={y} width={w} height={h} fill="#b9cbe4" />
      ))}
      <rect x={520} y={100} width={40} height={60} fill="#b9cbe4" />
      <rect x={0} y={418} width={1080} height={12} fill={C.gold} />
    </svg>
  </AbsoluteFill>
);

const Intro = () => {
  const f = useCurrentFrame();
  const a = ease(f, 4, 22), b = ease(f, 16, 34);
  const bob = Math.sin(f / 6) * 8;
  return (
    <AbsoluteFill style={{ opacity: interpolate(f, [INTRO - X, INTRO], [1, 0], { extrapolateLeft: "clamp", extrapolateRight: "clamp" }) }}>
      <Ground />
      <Bunting y={440} />
      <AbsoluteFill style={{ alignItems: "center", justifyContent: "center", paddingTop: 160 }}>
        <Pixel src="dk/demonking.png" size={440} style={{ transform: `translateY(${bob + (1 - a) * 60}px)`, opacity: a }} />
        <div style={{ fontFamily: BODY_F, fontSize: 48, color: C.dim, marginTop: 40, opacity: b }}>용사 은퇴식 다음 날의 RPG</div>
        <div style={{ fontFamily: TITLE_F, fontSize: 124, color: C.crimson, letterSpacing: -4, lineHeight: 1.05, opacity: b, transform: `scale(${0.9 + b * 0.1})` }}>대타 용사는 마왕</div>
      </AbsoluteFill>
    </AbsoluteFill>
  );
};

const CREW = ["guard", "dwarf", "captain", "mage", "imp", "sprite", "elf", "wolf", "bear", "elder"];
const Outro = () => {
  const f = useCurrentFrame();
  const a = (d: number) => ease(f, X + d, X + d + 18);
  return (
    <AbsoluteFill style={{ opacity: interpolate(f, [0, X], [0, 1], { extrapolateRight: "clamp" }) }}>
      <Ground />
      <Bunting y={440} />
      <AbsoluteFill style={{ alignItems: "center", paddingTop: 600, textAlign: "center" }}>
        <div style={{ fontFamily: TITLE_F, fontSize: 124, color: C.crimson, letterSpacing: -4, opacity: a(0), transform: `translateY(${(1 - a(0)) * 30}px)` }}>대타 용사는 마왕</div>
        <div style={{ fontFamily: BODY_F, fontSize: 52, color: C.ink, marginTop: 30, opacity: a(10) }}>혼자 만들고 있는 수집형 RPG</div>
        <div style={{ display: "flex", gap: 6, marginTop: 90, opacity: a(18) }}>
          {CREW.map((id, i) => <Pixel key={id} src={`dk/u_${id}.png`} size={96} style={{ transform: `translateY(${Math.sin((f + i * 5) / 5) * 6}px)` }} />)}
        </div>
        <div style={{ marginTop: 110, opacity: a(28), fontFamily: TITLE_F, fontSize: 60, color: "#fff", background: C.gold, borderRadius: 24, padding: "22px 60px 28px" }}>팔로우하고 출시 소식 받기</div>
      </AbsoluteFill>
    </AbsoluteFill>
  );
};

export const DemonKingPromo = () => (
  <AbsoluteFill style={{ background: C.paper }}>
    <style>{fontCss}</style>
    <Audio src={staticFile("dk/bgm.wav")} volume={(f) => interpolate(f, [0, 10, DK_TOTAL - 40, DK_TOTAL], [0, 0.55, 0.55, 0], { extrapolateRight: "clamp" })} />
    <Sequence durationInFrames={INTRO}><Intro /></Sequence>
    {SHOTS.map((s, i) => <Sequence key={s.clip} from={starts[i]} durationInFrames={s.len}><Clip s={s} /></Sequence>)}
    <Sequence from={OUT_AT - X} durationInFrames={OUTRO + X}><Outro /><Sequence from={X}><Audio src={staticFile("dk/win.wav")} volume={0.6} /></Sequence></Sequence>
  </AbsoluteFill>
);
