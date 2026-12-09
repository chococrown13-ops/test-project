// 대타 용사는 마왕 홍보 영상용 녹화: public/ 을 4190번으로 띄운 뒤 video/trailer 에서 node tools/dk_rec.cjs (장면 이름을 주면 그것만)
const { chromium } = require('playwright');
const fs = require('fs');
const K = 2.5;
const shots = {
  talk:   { q: 'talk', len: 9000, act: async p => { for (let i=0;i<4;i++){ await p.waitForTimeout(2000); await p.mouse.click(216*K,600*K); } } },
  cutin:  { q: 'cutin', len: 14000 },
  town:   { q: 'scene0&promo', len: 12000 },
  forest: { q: 'scene2&promo', len: 14000 },
  elf:    { q: 'scene3&promo', len: 14000 },
  frost:  { q: 'frostfight&promo', len: 16000 },
  cave:   { q: 'scene4&promo', len: 12000 },
  map:    { q: 'map', len: 7000, act: async p => { await p.waitForTimeout(1500); await p.mouse.wheel(0,-1250); await p.waitForTimeout(1500); await p.mouse.wheel(0,1250); } },
  team:   { q: 'all', len: 7000 },
  gear:   { q: 'gear', len: 7000, act: async p => { await p.waitForTimeout(2500); await p.mouse.click(350*K,306*K); await p.waitForTimeout(1500); await p.mouse.wheel(0,1000);} },
  evolve: { q: 'evolve', len: 7000, act: async p => { await p.waitForTimeout(2500); await p.mouse.click(350*K,306*K); await p.waitForTimeout(1200); await p.mouse.click(285*K,187*K); } },
  join:   { q: 'join', len: 8000 },
};
const only = process.argv.slice(2);
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'] });
  fs.mkdirSync('dk_raw', { recursive: true });
  const marks = fs.existsSync('dk_raw/marks.json') ? JSON.parse(fs.readFileSync('dk_raw/marks.json')) : {};
  for (const [name, s] of Object.entries(shots)) {
    if (only.length && !only.includes(name)) continue;
    const ctx = await b.newContext({ viewport: { width: 1080, height: 1920 }, deviceScaleFactor: 1, recordVideo: { dir: 'dk_raw/' + name, size: { width: 1080, height: 1920 } } });
    const p = await ctx.newPage(); const t0 = Date.now();
    await p.goto('http://localhost:4190/games/demonking/index.html?debug=' + s.q);
    // wait until unity loading overlay is gone: poll canvas pixel variance via screenshot size heuristic
    await p.waitForTimeout(11000);
    const start = (Date.now() - t0) / 1000;
    if (s.act) await s.act(p); 
    await p.waitForTimeout(Math.max(0, s.len - ((Date.now() - t0) / 1000 - start) * 1000));
    await p.screenshot({ path: `dk_raw/${name}.png` });
    await ctx.close();
    const v = fs.readdirSync('dk_raw/' + name).find(f => f.endsWith('.webm'));
    fs.renameSync(`dk_raw/${name}/${v}`, `dk_raw/${name}.webm`);
    marks[name] = start; fs.writeFileSync('dk_raw/marks.json', JSON.stringify(marks, null, 1));
    console.log(name, start);
  }
  await b.close();
})();
