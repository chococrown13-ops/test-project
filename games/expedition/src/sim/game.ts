// 동물원정대 M1 rules: a 12 x 8 board, light in three levels, our phase then the enemy phase.
// No drawing here: the page and the test script both drive this.
import { ALLIES, ENEMIES, ISLAND, type Tile, type UnitDef } from './data';

export const W = 12, H = 8;
export const DARK = 0, DUSK = 1, BRIGHT = 2;

export interface Unit {
  uid: number; def: UnitDef; side: 0 | 1; x: number; y: number; hp: number;
  moved: boolean; acted: boolean; guarding: boolean; startX: number; startY: number;
}
export interface Ink { x: number; y: number; left: number }
export interface Log { text: string; kind: 'info' | 'hit' | 'light' | 'bad' }
/** Things the screen may want to show as they happen (damage numbers, flashes). */
export interface Fx { kind: 'dmg' | 'dim' | 'ink' | 'spawn' | 'light' | 'ko'; x: number; y: number; amount?: number; side?: 0 | 1 }

export class Game {
  tiles: Tile[][] = [];
  lit = new Set<string>(); // lantern posts that are lit
  units: Unit[] = [];
  ink: Ink[] = [];
  turn = 1;
  phase: 0 | 1 = 0; // 0 our phase, 1 enemy phase
  over: 0 | 1 | 2 = 0; // 0 playing, 1 won, 2 lost
  log: Log[] = [];
  fx: Fx[] = [];
  private queue: number[] = []; // enemies still to act this enemy phase
  light: number[][] = [];
  private nextUid = 1;

  constructor() {
    this.tiles = ISLAND.map.map(r => [...r].map(c => (c === '.' ? 'land' : c === '~' ? 'shallow' : c === '=' ? 'deep' : c === '#' ? 'rock' : 'post') as Tile));
    ISLAND.allies.forEach(([x, y], i) => this.add(ALLIES[i], 0, x, y));
    for (const [k, x, y] of ISLAND.enemies) this.add(ENEMIES[k], 1, x, y);
    this.relight();
  }

  private add(def: UnitDef, side: 0 | 1, x: number, y: number) {
    this.units.push({ uid: this.nextUid++, def, side, x, y, hp: def.hp, moved: false, acted: false, guarding: false, startX: x, startY: y });
  }

  // ---------------------------------------------------------------- light
  /** Lit posts and carried lanterns make light: bright up to the radius, dusk one step further. Ink takes one level away. */
  relight() {
    const L = Array.from({ length: H }, () => new Array<number>(W).fill(DARK));
    const shine = (cx: number, cy: number, r: number) => {
      for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
        const d = Math.max(Math.abs(x - cx), Math.abs(y - cy));
        if (d <= r) L[y][x] = BRIGHT; else if (d === r + 1) L[y][x] = Math.max(L[y][x], DUSK);
      }
    };
    for (const k of this.lit) { const [x, y] = k.split(',').map(Number); shine(x, y, 2); }
    for (const u of this.alive(0)) if (u.def.light) shine(u.x, u.y, u.def.light);
    for (const i of this.ink) for (let y = i.y - 1; y <= i.y + 1; y++) for (let x = i.x - 1; x <= i.x + 1; x++) if (this.inside(x, y)) L[y][x] = Math.max(DARK, L[y][x] - 1);
    this.light = L;
  }

  /** An enemy standing in the dark is hidden unless one of ours is next to it. */
  visible(u: Unit) {
    if (u.side === 0 || this.light[u.y][u.x] > DARK) return true;
    return this.alive(0).some(a => Math.max(Math.abs(a.x - u.x), Math.abs(a.y - u.y)) <= 1);
  }

  // ---------------------------------------------------------------- board helpers
  inside(x: number, y: number) { return x >= 0 && y >= 0 && x < W && y < H; }
  alive(side?: 0 | 1) { return this.units.filter(u => u.hp > 0 && (side === undefined || u.side === side)); }
  at(x: number, y: number) { return this.units.find(u => u.hp > 0 && u.x === x && u.y === y); }
  dist(a: { x: number; y: number }, b: { x: number; y: number }) { return Math.abs(a.x - b.x) + Math.abs(a.y - b.y); }

  private stepCost(u: Unit, x: number, y: number) {
    const t = this.tiles[y][x];
    if (t === 'rock' || t === 'post') return Infinity;
    if (t === 'deep') return u.def.swim ? 1 : Infinity;
    if (t === 'shallow') return u.def.swim ? 1 : 2;
    return 1;
  }

  /** Every tile the unit can reach this turn (Dijkstra on step costs; others block, friends can be passed through). */
  reach(u: Unit): Map<string, number> {
    const best = new Map<string, number>([[`${u.x},${u.y}`, 0]]);
    const q: [number, number, number][] = [[u.x, u.y, 0]];
    const budget = u.def.move + (u.def.role === 'charger' && this.tiles[u.y][u.x] !== 'land' ? 1 : 0);
    while (q.length) {
      q.sort((a, b) => a[2] - b[2]);
      const [x, y, c] = q.shift()!;
      for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
        const nx = x + dx, ny = y + dy;
        if (!this.inside(nx, ny)) continue;
        const o = this.at(nx, ny);
        if (o && o.side !== u.side) continue;
        const nc = c + this.stepCost(u, nx, ny);
        if (nc > budget) continue;
        const k = `${nx},${ny}`;
        if (best.has(k) && best.get(k)! <= nc) continue;
        best.set(k, nc); q.push([nx, ny, nc]);
      }
    }
    for (const k of [...best.keys()]) { const [x, y] = k.split(',').map(Number); const o = this.at(x, y); if (o && o !== u) best.delete(k); }
    return best;
  }

  targets(u: Unit) {
    return this.alive(u.side === 0 ? 1 : 0).filter(t => this.dist(u, t) <= u.def.range && (u.side === 1 || this.visible(t)));
  }

  /** Unlit posts next to the unit. */
  postsNear(u: Unit) {
    const r: [number, number][] = [];
    if (!u.def.light) return r; // only a crew member carrying a lantern can light a post
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++)
      if (this.tiles[y][x] === 'post' && !this.lit.has(`${x},${y}`) && this.dist(u, { x, y }) === 1) r.push([x, y]);
    return r;
  }

  // ---------------------------------------------------------------- damage
  damageOf(a: Unit, t: Unit, charged = false) {
    let m = 1;
    if (a.side === 0 && this.light[a.y][a.x] === BRIGHT) m += 0.25; // our crew fights better in the light
    if (a.side === 1 && this.light[a.y][a.x] === DARK && a.def.ai === 'ambush') m += 0.5; // a moray strikes from the dark
    if (charged) m += 0.3;
    let dmg = Math.max(1, Math.round(a.def.atk * m) - t.def.def);
    if (t.side === 0 && this.alive(0).some(g => g.guarding && g !== t && this.dist(g, t) === 1)) dmg = Math.max(1, Math.round(dmg / 2));
    return dmg;
  }

  private hit(a: Unit, t: Unit, charged = false) {
    const dmg = this.damageOf(a, t, charged);
    t.hp = Math.max(0, t.hp - dmg);
    this.fx.push({ kind: 'dmg', x: t.x, y: t.y, amount: dmg, side: t.side });
    if (t.hp === 0) this.fx.push({ kind: 'ko', x: t.x, y: t.y, side: t.side });
    this.say(`${a.def.name} → ${t.def.name} ${dmg}${t.hp === 0 ? ' (쓰러짐)' : ''}`, a.side === 0 ? 'hit' : 'bad');
  }

  say(text: string, kind: Log['kind'] = 'info') { this.log.push({ text, kind }); if (this.log.length > 60) this.log.shift(); }

  // ---------------------------------------------------------------- our actions
  move(u: Unit, x: number, y: number) {
    if (u.moved || u.acted || this.phase || this.over) return false;
    if (!this.reach(u).has(`${x},${y}`)) return false;
    u.x = x; u.y = y; u.moved = true; this.relight(); return true;
  }
  undoMove(u: Unit) { if (u.moved && !u.acted) { u.x = u.startX; u.y = u.startY; u.moved = false; this.relight(); } }

  attack(u: Unit, t: Unit) {
    if (u.acted || this.phase || this.over || !this.targets(u).includes(t)) return false;
    const charged = u.def.role === 'charger' && this.dist({ x: u.startX, y: u.startY }, u) >= 3;
    this.hit(u, t, charged); this.finish(u); return true;
  }
  lightPost(u: Unit, x: number, y: number) {
    if (u.acted || this.phase || this.over || !this.postsNear(u).some(p => p[0] === x && p[1] === y)) return false;
    this.lit.add(`${x},${y}`); this.fx.push({ kind: 'light', x, y }); this.say(`${u.def.name}가 등불대를 밝혔어요`, 'light'); this.relight(); this.finish(u); return true;
  }
  guard(u: Unit) {
    if (u.acted || this.phase || this.over || u.def.role !== 'guard') return false;
    u.guarding = true; this.say(`${u.def.name}가 지키기 자세`, 'info'); this.finish(u); return true;
  }
  wait(u: Unit) { if (!u.acted && !this.phase && !this.over) this.finish(u); }

  private finish(u: Unit) { u.acted = true; u.moved = true; this.check(); }

  /** Ends our phase. With instant (the test script) the whole enemy phase runs now; the page steps it with stepEnemy(). */
  endPhase(instant = true) {
    if (this.phase || this.over) return;
    this.phase = 1;
    this.queue = this.alive(1).map(u => u.uid);
    if (instant) while (this.stepEnemy());
  }

  /** The next enemy acts. Returns false once the enemy phase is over (and our next phase has begun). */
  stepEnemy(): boolean {
    if (this.phase !== 1) return false;
    while (this.queue.length && !this.over) {
      const e = this.units.find(u => u.uid === this.queue[0]);
      this.queue.shift();
      if (!e || e.hp <= 0) continue;
      this.enemyAct(e);
      this.check();
      return !this.over || false;
    }
    if (!this.over) this.nextNight();
    return false;
  }

  /** Which enemy acts next (for the page to point at). */
  get acting() { return this.units.find(u => u.uid === this.queue[0] && u.hp > 0) ?? null; }

  private nextNight() {
    for (const g of this.alive(0)) g.guarding = false; // a guard holds through one enemy phase
    this.turn++;
    // Every third night more of the deep rises from the sea on the right.
    if (this.turn % 3 === 0) for (const [k, x, y] of ISLAND.tide) if (!this.at(x, y)) { this.add(ENEMIES[k], 1, x, y); this.fx.push({ kind: 'spawn', x, y }); this.say(`깊은 물에서 ${ENEMIES[k].name}가 올라왔어요`, 'bad'); }
    for (const i of this.ink) i.left--;
    this.ink = this.ink.filter(i => i.left > 0);
    for (const u of this.alive(0)) { u.moved = u.acted = false; u.startX = u.x; u.startY = u.y; }
    this.phase = 0;
    this.relight();
    if (this.turn > ISLAND.turns) { this.over = 2; this.say('밤이 너무 깊어졌어요. 시간 초과', 'bad'); }
  }

  /** Every tile an enemy could hit next enemy phase: where it can walk, plus its reach from there. */
  threat(e: Unit): Set<string> {
    const out = new Set<string>();
    for (const k of this.reach(e).keys()) {
      const [x, y] = k.split(',').map(Number);
      for (let yy = y - e.def.range; yy <= y + e.def.range; yy++) for (let xx = x - e.def.range; xx <= x + e.def.range; xx++)
        if (this.inside(xx, yy) && Math.abs(xx - x) + Math.abs(yy - y) <= e.def.range) out.add(`${xx},${yy}`);
    }
    return out;
  }

  /** The damage our unit would deal to t if it attacked from where it stands now. */
  preview(u: Unit, t: Unit) {
    const charged = u.def.role === 'charger' && this.dist({ x: u.startX, y: u.startY }, u) >= 3;
    return this.damageOf(u, t, charged);
  }

  // ---------------------------------------------------------------- enemy phase
  private enemyAct(e: Unit) {
    const crew = this.alive(0);
    if (!crew.length) return;
    const ai = e.def.ai;
    // 해파리: go for the nearest lit post and put it out
    if (ai === 'dimmer' && this.lit.size) {
      const posts = [...this.lit].map(k => k.split(',').map(Number) as [number, number]);
      posts.sort((a, b) => this.dist(e, { x: a[0], y: a[1] }) - this.dist(e, { x: b[0], y: b[1] }));
      const [px, py] = posts[0];
      if (this.dist(e, { x: px, y: py }) > 1) this.walkToward(e, px, py);
      if (this.dist(e, { x: px, y: py }) === 1) { this.lit.delete(`${px},${py}`); this.fx.push({ kind: 'dim', x: px, y: py }); this.say('해파리가 등불을 삼켰어요!', 'bad'); this.relight(); return; }
    }
    // 곰치: stays in the dark until someone comes close
    if (ai === 'ambush') {
      const near = crew.filter(c => this.dist(c, e) <= e.def.move + 1);
      if (!near.length) return;
    }
    const target = crew.slice().sort((a, b) => this.dist(a, e) - this.dist(b, e) || a.hp - b.hp)[0];
    if (this.dist(e, target) > e.def.range) this.walkToward(e, target.x, target.y, e.def.range);
    // 오징어: ink the crew's light before shooting
    if (ai === 'inker' && this.dist(e, target) <= 3 && !this.ink.some(i => i.x === target.x && i.y === target.y)) {
      this.ink.push({ x: target.x, y: target.y, left: 2 }); this.fx.push({ kind: 'ink', x: target.x, y: target.y }); this.say('오징어가 먹물을 뿜었어요', 'bad'); this.relight();
    }
    const t = this.targets(e).sort((a, b) => a.hp - b.hp)[0];
    if (t) this.hit(e, t);
  }

  /** Step to the reachable tile that ends closest to (tx, ty), stopping at `keep` distance if it can. */
  private walkToward(u: Unit, tx: number, ty: number, keep = 1) {
    let best: [number, number] | null = null, bestScore = Infinity;
    for (const k of this.reach(u).keys()) {
      const [x, y] = k.split(',').map(Number);
      const d = Math.abs(x - tx) + Math.abs(y - ty);
      const score = Math.abs(d - keep) * 10 + (d < keep ? 5 : 0);
      if (score < bestScore) { bestScore = score; best = [x, y]; }
    }
    if (best) { u.x = best[0]; u.y = best[1]; this.relight(); }
  }

  // ---------------------------------------------------------------- end
  private check() {
    if (this.over) return;
    const posts = this.tiles.flat().filter(t => t === 'post').length;
    if (!this.alive(1).length) { this.over = 1; this.say('바다가 잠잠해졌어요. 승리!', 'light'); }
    else if (this.lit.size >= posts) { this.over = 1; this.say('섬의 등불이 모두 켜졌어요. 승리!', 'light'); }
    else if (!this.alive(0).length) { this.over = 2; this.say('선원이 모두 쓰러졌어요', 'bad'); }
  }
}
