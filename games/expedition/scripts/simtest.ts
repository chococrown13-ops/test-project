/* Headless check for 동물원정대 M1: a simple bot plays the coral island many times with a little randomness.
   Run: npx esbuild games/expedition/scripts/simtest.ts --bundle --platform=node --outfile=/tmp/ex.cjs && node /tmp/ex.cjs */
import { Game, BRIGHT } from '../src/sim/game';

let seed = 1;
const rnd = () => ((seed = (seed * 16807) % 2147483647) / 2147483647);

function botTurn(g: Game, greed: number) {
  for (const u of g.alive(0)) {
    if (g.over) return;
    const options: { x: number; y: number; score: number }[] = [];
    for (const k of g.reach(u).keys()) {
      const [x, y] = k.split(',').map(Number);
      const ox = u.x, oy = u.y; u.x = x; u.y = y; g.relight();
      let s = 0;
      const t = g.targets(u); if (t.length) s += 10 + Math.max(...t.map(e => g.damageOf(u, e)));
      if (g.postsNear(u).length) s += 25;
      if (g.light[y][x] === BRIGHT) s += 3;
      const near = g.alive(1).filter(e => g.dist(e, u) <= 2).length; s -= near * (u.def.role === 'guard' ? 0 : 4);
      // the keeper heads for the nearest unlit post to light the way
      s -= Math.min(...[[2, 1], [8, 2], [10, 5]].map(([px, py]) => Math.abs(px - x) + Math.abs(py - y))) * (u.def.role === 'keeper' ? 2 : 0.4);
      s += rnd() * greed;
      options.push({ x, y, score: s });
      u.x = ox; u.y = oy; g.relight();
    }
    options.sort((a, b) => b.score - a.score);
    g.move(u, options[0].x, options[0].y);
    const posts = g.postsNear(u);
    if (posts.length) { g.lightPost(u, posts[0][0], posts[0][1]); continue; }
    const t = g.targets(u).sort((a, b) => a.hp - b.hp)[0];
    if (t) { g.attack(u, t); continue; }
    if (u.def.role === 'guard') { g.guard(u); continue; }
    g.wait(u);
  }
  g.endPhase();
}

const N = 200; let wins = 0, turns = 0, lostCrew = 0; const how: Record<string, number> = {};
for (let i = 0; i < N; i++) {
  const g = new Game();
  while (!g.over) botTurn(g, 12);
  if (g.over === 1) { wins++; const last = g.log[g.log.length - 1].text; how[last] = (how[last] ?? 0) + 1; }
  turns += g.turn; lostCrew += g.units.filter(u => u.side === 0 && u.hp === 0).length;
}
console.log(`games ${N}: win ${(wins / N * 100).toFixed(0)}%, avg turns ${(turns / N).toFixed(1)}, avg crew lost ${(lostCrew / N).toFixed(2)}`);
console.log(how);
