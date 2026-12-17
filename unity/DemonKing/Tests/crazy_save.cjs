// CrazyGames 데이터 모듈이 꺼진 상황(dataModuleDisabled)에서 새로 고침 뒤 이어서 하는지
// 쓰는 법: python3 -I Tests/serve_br.py Builds/CrazyGames 를 켜고 NODE_PATH=$(npm root -g) node Tests/crazy_save.cjs "http://localhost:4192/index.html?crazy=1" /tmp/out off|on
// 통과: 두 경우 모두 <out>_b.png가 처음 대사가 아니라 지도 (2026-12-17 미리보기에서 새로 고치면 초기화되던 문제)
const { chromium, devices } = require('playwright');
const [,, url, out, mode] = process.argv;
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist'] });
  const ctx = await b.newContext({ ...devices['Pixel 7'], locale: 'en-US' });
  if (mode === 'off') await ctx.addInitScript(() => {
    const t = setInterval(() => { const d = window.CrazyGames && window.CrazyGames.SDK && window.CrazyGames.SDK.data; if (!d) return; clearInterval(t);
      for (const m of ['setItem','getItem','removeItem','clear']) d[m] = () => { throw new Error('dataModuleDisabled'); }; console.log('PATCHED'); }, 5);
  });
  const p = await ctx.newPage(); const logs = [];
  p.on('console', m => { const t = m.text(); if (/Portal|PATCHED|dataModule/.test(t)) logs.push(t.slice(0,160)); });
  await p.goto(url); await p.waitForTimeout(15000);
  for (let i=0;i<9;i++){ await p.touchscreen.tap(206, 300); await p.waitForTimeout(600); }
  await p.waitForTimeout(3000); await p.screenshot({ path: out+'_a.png' });
  await p.reload(); await p.waitForTimeout(15000); await p.screenshot({ path: out+'_b.png' });
  console.log([...new Set(logs)].join('\n')); await b.close();
})();
