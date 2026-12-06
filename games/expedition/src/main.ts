// 동물원정대: the rules on a 2D canvas laid over the pixelcore night island (M2). The island is drawn underneath by
// WebGL; this canvas draws the grid, highlights, units (still placeholders until M3) and the UI with crisp text.
// Without WebGL2 it falls back to the M1 grey board.
import { Game, W, H, DARK, DUSK, type Unit } from './sim/game';
import { ISLAND } from './sim/data';
import { startIsland } from './scene/island.js';

const VW = 640, VH = 360;          // the logical screen
const TW = 32, TH = 24;            // one tile
const BX = 16, BY = 40;            // board origin
const PX = 416;                    // right panel

const canvas = document.getElementById('game') as HTMLCanvasElement;
const view = document.getElementById('view') as HTMLCanvasElement;
const ctx = canvas.getContext('2d')!;
let g = new Game();
let sel: Unit | null = null;
let scale = 1, ox = 0, oy = 0;   // the same whole-number scale and letterbox the pixelcore renderer uses
let scene = false;               // the lit island is running underneath
let now = 0;

// --- motion: units glide to where the rules put them; damage numbers float up; banners announce whose turn it is
const shown = new Map<number, { x: number; y: number }>();
interface Pop { x: number; y: number; text: string; color: string; t0: number }
let pops: Pop[] = [];
const flash = new Map<string, number>(); // tile -> time it was hit
let banner: { text: string; color: string; t0: number } | null = { text: '우리 차례', color: '#9be07a', t0: 0 };
let nextStep = 0;                         // when the next enemy may act
let hover: [number, number] | null = null;

const C = {
  bg: '#14161d', panel: '#1d2029', line: '#3a3f4d', text: '#e8e6e1', dim: '#8d93a3', gold: '#e2b85c',
  land: '#8a8577', shallow: '#5d7c8c', deep: '#34506a', rock: '#4a4844', post: '#6b6458',
  ally: '#5fae7a', enemy: '#c4554d', reach: 'rgba(90,150,240,0.45)', target: '#ff6a5c', lightable: '#ffd36b',
};

function fit() {
  const dpr = devicePixelRatio || 1;
  const cw = Math.round(canvas.clientWidth * dpr), ch = Math.round(canvas.clientHeight * dpr);
  if (canvas.width !== cw || canvas.height !== ch) { canvas.width = cw; canvas.height = ch; }
  let s = Math.floor(Math.min(cw / VW, ch / VH));
  if (s < 1) s = Math.min(cw / VW, ch / VH);
  scale = s; ox = Math.floor((cw - Math.round(VW * s)) / 2); oy = Math.floor((ch - Math.round(VH * s)) / 2);
}
/** client px -> view px through the letterbox */
function toView(e: PointerEvent): [number, number] {
  const r = canvas.getBoundingClientRect(), dpr = canvas.width / (r.width || 1);
  return [((e.clientX - r.left) * dpr - ox) / scale, ((e.clientY - r.top) * dpr - oy) / scale];
}

// ---------------------------------------------------------------- drawing
function rect(x: number, y: number, w: number, h: number, c: string) { ctx.fillStyle = c; ctx.fillRect(x, y, w, h); }
function text(s: string, x: number, y: number, c = C.text, size = 9, align: CanvasTextAlign = 'left', bold = false) {
  ctx.fillStyle = c; ctx.font = `${bold ? '700 ' : ''}${size}px "Pretendard", "Apple SD Gothic Neo", "Noto Sans KR", sans-serif`;
  ctx.textAlign = align; ctx.textBaseline = 'middle'; ctx.fillText(s, x, y);
}

interface Btn { id: string; label: string; x: number; y: number; w: number; h: number; on: boolean }
let buttons: Btn[] = [];

function draw() {
  ctx.setTransform(1, 0, 0, 1, 0, 0);
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  ctx.setTransform(scale, 0, 0, scale, ox, oy);
  if (scene) {
    // the island shows through; only the bands that carry text get a dark glass behind them
    const top = ctx.createLinearGradient(0, 0, 0, BY);
    top.addColorStop(0, 'rgba(6,8,16,0.88)'); top.addColorStop(1, 'rgba(6,8,16,0.35)');
    ctx.fillStyle = top; ctx.fillRect(0, 0, VW, BY - 2);
    rect(0, BY + H * TH + 2, PX - 8, VH - BY - H * TH - 2, 'rgba(6,8,16,0.72)');
  } else rect(0, 0, VW, VH, C.bg);
  // top bar
  text(`${ISLAND.name}`, 16, 15, C.gold, 13, 'left', true);
  text(`밤 ${Math.min(g.turn, ISLAND.turns)} / ${ISLAND.turns}`, 90, 15, C.text, 10);
  text(ISLAND.goal, 16, 30, C.dim, 8);
  const posts = g.tiles.flat().filter(t => t === 'post').length;
  text(`등불대 ${g.lit.size} / ${posts}`, BX + W * TW, 20, C.lightable, 10, 'right', true);

  // board
  const reach = sel && sel.side === 0 && !sel.moved && !g.phase ? g.reach(sel) : null;
  const targets = sel && sel.side === 0 && !sel.acted ? g.targets(sel) : [];
  const lightable = sel && sel.side === 0 && !sel.acted ? g.postsNear(sel) : [];
  const threat = sel && sel.side === 1 && g.visible(sel) ? g.threat(sel) : null;
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const px = BX + x * TW, py = BY + y * TH, t = g.tiles[y][x];
    const L = g.light[y][x];
    if (!scene) {
      rect(px, py, TW, TH, C[t]);
      if (t === 'rock') rect(px + 6, py + 4, TW - 12, TH - 8, '#5d5a55');
      if (t === 'post') {
        const on = g.lit.has(`${x},${y}`);
        rect(px + 13, py + 6, 6, 14, '#3b352d');
        rect(px + 11, py + 2, 10, 7, on ? '#ffcf5a' : '#4b453c');
      }
      // light: darken by level (the rule made visible)
      if (L === DARK) rect(px, py, TW, TH, 'rgba(6,8,20,0.72)');
      else if (L === DUSK) rect(px, py, TW, TH, 'rgba(10,14,34,0.38)');
      else rect(px, py, TW, TH, 'rgba(255,214,120,0.10)');
    } else if (L === DARK) rect(px, py, TW, TH, 'rgba(2,3,10,0.38)');   // the lit picture does the rest; dark tiles sink a step
    if (reach?.has(`${x},${y}`)) rect(px + 1, py + 1, TW - 2, TH - 2, C.reach);
    if (threat?.has(`${x},${y}`)) rect(px + 1, py + 1, TW - 2, TH - 2, 'rgba(230,70,60,0.32)');
    if (hover && hover[0] === x && hover[1] === y) { ctx.strokeStyle = 'rgba(255,255,255,0.5)'; ctx.lineWidth = 1; ctx.strokeRect(px + 1.5, py + 1.5, TW - 3, TH - 3); }
    const hit = flash.get(`${x},${y}`);
    if (hit !== undefined && now - hit < 260) rect(px, py, TW, TH, `rgba(255,255,255,${0.45 * (1 - (now - hit) / 260)})`);
    if (lightable.some(p => p[0] === x && p[1] === y)) { ctx.strokeStyle = C.lightable; ctx.lineWidth = 2; ctx.strokeRect(px + 2, py + 2, TW - 4, TH - 4); }
    ctx.strokeStyle = scene ? 'rgba(200,220,255,0.07)' : 'rgba(0,0,0,0.25)'; ctx.lineWidth = 1; ctx.strokeRect(px + 0.5, py + 0.5, TW - 1, TH - 1);
  }
  // units
  for (const u of g.alive()) {
    if (!g.visible(u)) {
      // A hidden enemy close to the crew gives itself away: a ripple, not its shape.
      if (g.alive(0).some(a => g.dist(a, u) <= 3)) text('?', BX + u.x * TW + TW / 2, BY + u.y * TH + TH / 2, 'rgba(255,140,120,0.55)', 12, 'center', true);
      continue;
    }
    const at = shown.get(u.uid) ?? { x: u.x, y: u.y };
    const px = Math.round(BX + at.x * TW), py = Math.round(BY + at.y * TH);
    const done = u.side === 0 && u.acted && !g.phase;
    if (g.phase && g.acting === u) { ctx.strokeStyle = '#ffd36b'; ctx.lineWidth = 2; ctx.strokeRect(px + 1, py, TW - 2, TH - 1); }
    if (scene) { ctx.fillStyle = 'rgba(0,0,0,0.45)'; ctx.beginPath(); ctx.ellipse(px + TW / 2, py + TH - 3, 11, 3.5, 0, 0, Math.PI * 2); ctx.fill(); }
    rect(px + 4, py + 2, TW - 8, TH - 6, u.side === 0 ? (done ? '#3f6b4e' : C.ally) : C.enemy);
    text(u.def.name[0], px + TW / 2, py + 10, '#101114', 11, 'center', true);
    const f = u.hp / u.def.hp;
    rect(px + 4, py + TH - 4, TW - 8, 3, '#111');
    rect(px + 4, py + TH - 4, Math.max(1, Math.round((TW - 8) * f)), 3, u.side === 0 ? '#9be07a' : '#ff8a6a');
    if (u === sel) { ctx.strokeStyle = '#ffffff'; ctx.lineWidth = 2; ctx.strokeRect(px + 2, py + 1, TW - 4, TH - 3); }
    if (targets.includes(u) && sel) {
      ctx.strokeStyle = C.target; ctx.lineWidth = 2; ctx.strokeRect(px + 1, py + 0, TW - 2, TH - 1);
      const d = g.preview(sel, u);
      rect(px + 6, py - 11, TW - 12, 10, 'rgba(20,10,10,0.85)');
      text(`-${d}${d >= u.hp ? '!' : ''}`, px + TW / 2, py - 6, d >= u.hp ? '#ffd36b' : '#ff9b8a', 8, 'center', true);
    }
  }
  // legend
  const ly = BY + H * TH + 12;
  rect(BX, ly - 4, 10, 8, 'rgba(255,214,120,0.5)'); text('밝음: 우리 편 피해 +25%', BX + 14, ly, C.dim, 8);
  rect(BX + 130, ly - 4, 10, 8, '#3b3f55'); text('어스름', BX + 144, ly, C.dim, 8);
  rect(BX + 190, ly - 4, 10, 8, '#0c0e18'); text('어둠: 적이 숨음(가까우면 ?), 곰치가 덮침', BX + 204, ly, C.dim, 8);

  // log
  const logs = g.log.slice(-6);
  logs.forEach((l, i) => text(l.text, BX, ly + 18 + i * 13, l.kind === 'bad' ? '#ff9b8a' : l.kind === 'light' ? C.lightable : l.kind === 'hit' ? '#a8e3a0' : C.dim, 9));

  // right panel
  rect(PX, BY, VW - PX - 16, VH - BY - 16, scene ? 'rgba(18,20,30,0.9)' : C.panel);
  ctx.strokeStyle = C.line; ctx.lineWidth = 1; ctx.strokeRect(PX + 0.5, BY + 0.5, VW - PX - 17, VH - BY - 17);
  buttons = [];
  let y = BY + 14;
  if (g.over) {
    text(g.over === 1 ? '승리!' : '패배', PX + 104, y + 20, g.over === 1 ? C.lightable : '#ff8a7a', 20, 'center', true);
    text(`${g.turn}번째 밤에 끝났어요`, PX + 104, y + 46, C.dim, 9, 'center');
    btn('restart', '다시 하기', PX + 24, y + 70, 160, 26, true);
  } else if (sel) {
    const u = sel;
    text(u.def.name, PX + 12, y, u.side === 0 ? C.text : '#ff9b8a', 13, 'left', true);
    text(`체력 ${u.hp}/${u.def.hp}  공격 ${u.def.atk}  방어 ${u.def.def}`, PX + 12, y + 18, C.text, 9);
    text(`이동 ${u.def.move}  사거리 ${u.def.range}`, PX + 12, y + 32, C.text, 9);
    wrap(u.def.note, PX + 12, y + 48, 184, C.dim);
    if (u.side === 0 && !g.phase) {
      const by = y + 96;
      if (!u.acted) {
        text(u.moved ? '행동을 고르세요' : '파란 칸으로 이동하거나 바로 행동', PX + 12, by - 10, C.gold, 8);
        text('빨간 테두리 적 → 공격, 노란 테두리 → 등불 켜기', PX + 12, by + 2, C.dim, 8);
        if (u.def.role === 'guard') btn('guard', '지키기', PX + 12, by + 14, 88, 22, true);
        btn('wait', '기다리기', PX + 108, by + 14, 88, 22, true);
        if (u.moved) btn('undo', '이동 취소', PX + 12, by + 42, 88, 22, true);
      } else text('이번 밤엔 행동을 마쳤어요', PX + 12, by, C.dim, 9);
    }
  } else {
    text('선원을 눌러 고르세요', PX + 12, y, C.text, 11, 'left', true);
    wrap('해달이 등불을 들고 등불대 셋을 밝히면 이겨요. 해달만 등불대를 켤 수 있어요. 해파리는 켜진 불을 끄고, 오징어 먹물은 빛을 줄여요. 3번째 밤마다 깊은 물에서 적이 올라와요.', PX + 12, y + 20, 184, C.dim);
  }
  if (!g.over) {
    const allDone = !g.phase && g.alive(0).every(u => u.acted);
    btn('end', g.phase ? '적 차례…' : '차례 끝내기', PX + 24, VH - 54, 160, 28, !g.phase);
    if (allDone) { const a = 0.5 + 0.5 * Math.sin(now / 180); ctx.strokeStyle = `rgba(255,211,107,${a})`; ctx.lineWidth = 2; ctx.strokeRect(PX + 22, VH - 56, 164, 32); }
  }
  // floating damage numbers
  pops = pops.filter(p => now - p.t0 < 900);
  for (const p of pops) {
    const k = (now - p.t0) / 900;
    ctx.globalAlpha = 1 - k * k;
    text(p.text, p.x, p.y - k * 16, p.color, 11, 'center', true);
    ctx.globalAlpha = 1;
  }
  // whose turn
  if (banner && now - banner.t0 < 1100) {
    const k = (now - banner.t0) / 1100, a = k < 0.15 ? k / 0.15 : k > 0.75 ? (1 - k) / 0.25 : 1;
    ctx.globalAlpha = a;
    rect(BX, BY + H * TH / 2 - 16, W * TW, 32, 'rgba(10,12,20,0.8)');
    text(banner.text, BX + W * TW / 2, BY + H * TH / 2, banner.color, 16, 'center', true);
    ctx.globalAlpha = 1;
  }
}

/** Glide units, turn the rules' effects into numbers and flashes, and step the enemy phase on a beat. */
function update(t: number) {
  now = t;
  fit();
  for (const u of g.units) {
    const p = shown.get(u.uid);
    if (!p || u.hp <= 0) { shown.set(u.uid, { x: u.x, y: u.y }); continue; }
    p.x += (u.x - p.x) * 0.25; p.y += (u.y - p.y) * 0.25;
    if (Math.abs(u.x - p.x) < 0.01) p.x = u.x;
    if (Math.abs(u.y - p.y) < 0.01) p.y = u.y;
  }
  for (const f of g.fx.splice(0)) {
    const cx = BX + f.x * TW + TW / 2, cy = BY + f.y * TH;
    if (f.kind === 'dmg') { pops.push({ x: cx, y: cy, text: `-${f.amount}`, color: f.side === 0 ? '#ff8a7a' : '#ffffff', t0: t }); flash.set(`${f.x},${f.y}`, t); }
    if (f.kind === 'ko') pops.push({ x: cx, y: cy - 10, text: '쓰러짐', color: '#ffd36b', t0: t + 120 });
    if (f.kind === 'light') pops.push({ x: cx, y: cy, text: '불 켜짐', color: '#ffd36b', t0: t });
    if (f.kind === 'dim') pops.push({ x: cx, y: cy, text: '불 꺼짐', color: '#8fb4ff', t0: t });
    if (f.kind === 'ink') pops.push({ x: cx, y: cy, text: '먹물', color: '#b7a8ff', t0: t });
    if (f.kind === 'spawn') pops.push({ x: cx, y: cy, text: '올라옴', color: '#ff9b8a', t0: t });
  }
  if (g.phase === 1 && t >= nextStep) {
    const going = g.stepEnemy();
    nextStep = t + 520;
    if (!going && !g.over) { banner = { text: `${g.turn}번째 밤 · 우리 차례`, color: '#9be07a', t0: t }; sel = null; }
  }
  if (g.over && !banner?.text.includes('승리') && !banner?.text.includes('패배')) banner = { text: g.over === 1 ? '승리!' : '패배', color: g.over === 1 ? '#ffd36b' : '#ff8a7a', t0: t };
  draw();
  requestAnimationFrame(update);
}

function wrap(s: string, x: number, y: number, w: number, c: string) {
  ctx.font = '9px "Pretendard", "Apple SD Gothic Neo", "Noto Sans KR", sans-serif';
  let line = '', yy = y;
  for (const ch of s) {
    if (ctx.measureText(line + ch).width > w) { text(line, x, yy, c, 9); line = ''; yy += 13; }
    line += ch;
  }
  if (line) text(line, x, yy, c, 9);
}

function btn(id: string, label: string, x: number, y: number, w: number, h: number, on: boolean) {
  buttons.push({ id, label, x, y, w, h, on });
  rect(x, y, w, h, on ? '#2b3040' : '#22252f');
  ctx.strokeStyle = on ? C.gold : C.line; ctx.lineWidth = 1; ctx.strokeRect(x + 0.5, y + 0.5, w - 1, h - 1);
  text(label, x + w / 2, y + h / 2 + 1, on ? C.text : C.dim, 10, 'center', true);
}

// ---------------------------------------------------------------- input
canvas.addEventListener('pointerdown', e => {
  const [x, y] = toView(e);
  const b = buttons.find(b => b.on && x >= b.x && x <= b.x + b.w && y >= b.y && y <= b.y + b.h);
  if (b) { press(b.id); return; }
  const tx = Math.floor((x - BX) / TW), ty = Math.floor((y - BY) / TH);
  if (tx >= 0 && ty >= 0 && tx < W && ty < H) tap(tx, ty);
});
canvas.addEventListener('pointermove', e => {
  const [vx, vy] = toView(e);
  const tx = Math.floor((vx - BX) / TW), ty = Math.floor((vy - BY) / TH);
  hover = tx >= 0 && ty >= 0 && tx < W && ty < H ? [tx, ty] : null;
});

function press(id: string) {
  if (id === 'restart') { g = new Game(); sel = null; shown.clear(); pops = []; banner = { text: '우리 차례', color: '#9be07a', t0: now }; return; }
  if (id === 'end') { g.endPhase(false); sel = null; nextStep = now + 700; banner = { text: '적 차례', color: '#ff8a7a', t0: now }; return; }
  if (!sel) return;
  if (id === 'guard') g.guard(sel);
  if (id === 'wait') g.wait(sel);
  if (id === 'undo') g.undoMove(sel);
}

function tap(x: number, y: number) {
  if (g.over || g.phase) return;
  const u = g.at(x, y);
  if (sel && sel.side === 0 && !sel.acted) {
    if (u && u.side === 1 && g.targets(sel).includes(u)) { g.attack(sel, u); return; }
    if (g.postsNear(sel).some(p => p[0] === x && p[1] === y)) { g.lightPost(sel, x, y); return; }
    if (!u && !sel.moved && g.reach(sel).has(`${x},${y}`)) { g.move(sel, x, y); return; }
  }
  sel = u && g.visible(u) ? u : null;
}

/** What the island needs each frame: lit posts and where every lantern is now (one list for rules and picture). */
function sceneState() {
  const lights: { x: number; y: number; kind: 'post' | 'carried' | 'jelly' }[] = [];
  for (const k of g.lit) { const [x, y] = k.split(',').map(Number); lights.push({ x: BX + x * TW + TW / 2, y: BY + y * TH - 2, kind: 'post' }); }
  for (const u of g.alive()) {
    const at = shown.get(u.uid) ?? { x: u.x, y: u.y };
    if (u.def.light) lights.push({ x: BX + at.x * TW + TW / 2 + 7, y: BY + at.y * TH + 6, kind: 'carried' });
    else if (u.def.ai === 'dimmer' && g.visible(u)) lights.push({ x: BX + at.x * TW + TW / 2, y: BY + at.y * TH + TH / 2, kind: 'jelly' });
  }
  return { tiles: g.tiles, lit: g.lit, lights, t: now };
}

addEventListener('resize', fit);
fit();
requestAnimationFrame(update);
startIsland(view, { bx: BX, by: BY, tw: TW, th: TH }, g.tiles, sceneState)
  .then(() => { scene = true; })
  .catch(err => { console.warn('night island off (no WebGL2?)', err); view.style.display = 'none'; });
