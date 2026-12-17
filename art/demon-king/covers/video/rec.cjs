// CrazyGames 미리보기 영상용 게임 화면 녹화 (영어, 소리 없음). public/ 을 4190번으로 띄운 뒤:
//   node art/demon-king/covers/video/rec.cjs <출력 폴더> [장면...]
const { chromium } = require('playwright'); const fs = require('fs');
const K = 2.5, out = process.argv[2] || 'raw';
const shots = {
  forest: { q: 'scene2&promo', len: 15000 },
  frost:  { q: 'frostfight&promo', len: 16000 },
  cutin:  { q: 'cutin', len: 14000 },
  elf:    { q: 'scene3&promo', len: 14000 },
  join:   { q: 'join', len: 8000 },
  evolve: { q: 'evolve', len: 7000, act: async p => { await p.waitForTimeout(2500); await p.mouse.click(350*K,306*K); await p.waitForTimeout(1200); await p.mouse.click(285*K,187*K); } },
  map:    { q: 'map', len: 7000, act: async p => { await p.waitForTimeout(1500); await p.mouse.wheel(0,-1250); await p.waitForTimeout(1500); await p.mouse.wheel(0,1250); } },
};
const only = process.argv.slice(3);
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'] });
  fs.mkdirSync(out, { recursive: true });
  const mf = out + '/marks.json', marks = fs.existsSync(mf) ? JSON.parse(fs.readFileSync(mf)) : {};
  for (const [name, s] of Object.entries(shots)) {
    if (only.length && !only.includes(name)) continue;
    const ctx = await b.newContext({ viewport: { width: 1080, height: 1920 }, deviceScaleFactor: 1, recordVideo: { dir: out + '/' + name, size: { width: 1080, height: 1920 } } });
    const p = await ctx.newPage(); const t0 = Date.now();
    await p.goto('http://localhost:4190/games/demonking/index.html?lang=en&debug=' + s.q);
    await p.waitForTimeout(11000);
    const start = (Date.now() - t0) / 1000;
    if (s.act) await s.act(p);
    await p.waitForTimeout(Math.max(0, s.len - ((Date.now() - t0) / 1000 - start) * 1000));
    await p.screenshot({ path: `${out}/${name}.png` });
    await ctx.close();
    const v = fs.readdirSync(out + '/' + name).find(f => f.endsWith('.webm'));
    fs.renameSync(`${out}/${name}/${v}`, `${out}/${name}.webm`); fs.rmdirSync(out + '/' + name);
    marks[name] = start; fs.writeFileSync(mf, JSON.stringify(marks, null, 1));
    console.log(name, start.toFixed(1));
  }
  await b.close();
})();
