// 동물원정대 M1 회색 판: the rules drawn as plain boxes and three levels of light, playable with mouse or touch.
import { Game, W, H, DARK, DUSK, type Unit } from './sim/game';
import { ISLAND } from './sim/data';

const VW = 640, VH = 360;          // the logical screen
const TW = 32, TH = 24;            // one tile
const BX = 16, BY = 40;            // board origin
const PX = 416;                    // right panel

const canvas = document.getElementById('game') as HTMLCanvasElement;
const ctx = canvas.getContext('2d')!;
let g = new Game();
let sel: Unit | null = null;
let scale = 1;

const C = {
  bg: '#14161d', panel: '#1d2029', line: '#3a3f4d', text: '#e8e6e1', dim: '#8d93a3', gold: '#e2b85c',
  land: '#8a8577', shallow: '#5d7c8c', deep: '#34506a', rock: '#4a4844', post: '#6b6458',
  ally: '#5fae7a', enemy: '#c4554d', reach: 'rgba(90,150,240,0.45)', target: '#ff6a5c', lightable: '#ffd36b',
};

function fit() {
  const s = Math.min(innerWidth / VW, innerHeight / VH);
  const dpr = devicePixelRatio || 1;
  canvas.style.width = `${VW * s}px`; canvas.style.height = `${VH * s}px`;
  canvas.width = Math.round(VW * s * dpr); canvas.height = Math.round(VH * s * dpr);
  scale = s * dpr;
  draw();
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
  ctx.setTransform(scale, 0, 0, scale, 0, 0);
  rect(0, 0, VW, VH, C.bg);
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
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const px = BX + x * TW, py = BY + y * TH, t = g.tiles[y][x];
    rect(px, py, TW, TH, C[t]);
    if (t === 'rock') rect(px + 6, py + 4, TW - 12, TH - 8, '#5d5a55');
    if (t === 'post') {
      const on = g.lit.has(`${x},${y}`);
      rect(px + 13, py + 6, 6, 14, '#3b352d');
      rect(px + 11, py + 2, 10, 7, on ? '#ffcf5a' : '#4b453c');
    }
    // light: darken by level (the rule made visible)
    const L = g.light[y][x];
    if (L === DARK) rect(px, py, TW, TH, 'rgba(6,8,20,0.72)');
    else if (L === DUSK) rect(px, py, TW, TH, 'rgba(10,14,34,0.38)');
    else rect(px, py, TW, TH, 'rgba(255,214,120,0.10)');
    if (reach?.has(`${x},${y}`)) rect(px + 1, py + 1, TW - 2, TH - 2, C.reach);
    if (lightable.some(p => p[0] === x && p[1] === y)) { ctx.strokeStyle = C.lightable; ctx.lineWidth = 2; ctx.strokeRect(px + 2, py + 2, TW - 4, TH - 4); }
    ctx.strokeStyle = 'rgba(0,0,0,0.25)'; ctx.lineWidth = 1; ctx.strokeRect(px + 0.5, py + 0.5, TW - 1, TH - 1);
  }
  // units
  for (const u of g.alive()) {
    if (!g.visible(u)) {
      // A hidden enemy close to the crew gives itself away: a ripple, not its shape.
      if (g.alive(0).some(a => g.dist(a, u) <= 3)) text('?', BX + u.x * TW + TW / 2, BY + u.y * TH + TH / 2, 'rgba(255,140,120,0.55)', 12, 'center', true);
      continue;
    }
    const px = BX + u.x * TW, py = BY + u.y * TH;
    const done = u.side === 0 && u.acted && !g.phase;
    rect(px + 4, py + 2, TW - 8, TH - 6, u.side === 0 ? (done ? '#3f6b4e' : C.ally) : C.enemy);
    text(u.def.name[0], px + TW / 2, py + 10, '#101114', 11, 'center', true);
    const f = u.hp / u.def.hp;
    rect(px + 4, py + TH - 4, TW - 8, 3, '#111');
    rect(px + 4, py + TH - 4, Math.max(1, Math.round((TW - 8) * f)), 3, u.side === 0 ? '#9be07a' : '#ff8a6a');
    if (u === sel) { ctx.strokeStyle = '#ffffff'; ctx.lineWidth = 2; ctx.strokeRect(px + 2, py + 1, TW - 4, TH - 3); }
    if (targets.includes(u)) { ctx.strokeStyle = C.target; ctx.lineWidth = 2; ctx.strokeRect(px + 1, py + 0, TW - 2, TH - 1); }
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
  rect(PX, BY, VW - PX - 16, VH - BY - 16, C.panel);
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
  if (!g.over) btn('end', '차례 끝내기', PX + 24, VH - 54, 160, 28, !g.phase);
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
  const r = canvas.getBoundingClientRect();
  const x = (e.clientX - r.left) / r.width * VW, y = (e.clientY - r.top) / r.height * VH;
  const b = buttons.find(b => b.on && x >= b.x && x <= b.x + b.w && y >= b.y && y <= b.y + b.h);
  if (b) { press(b.id); draw(); return; }
  const tx = Math.floor((x - BX) / TW), ty = Math.floor((y - BY) / TH);
  if (tx >= 0 && ty >= 0 && tx < W && ty < H) { tap(tx, ty); draw(); }
});

function press(id: string) {
  if (id === 'restart') { g = new Game(); sel = null; return; }
  if (id === 'end') { g.endPhase(); sel = null; return; }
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

addEventListener('resize', fit);
fit();
