// CrazyGames 주소 + debug= 로 열었을 때 새로 고침 뒤 이어서 하는지 (사이트 빌드를 그 주소로 대신 돌려줌)
// 쓰는 법: NODE_PATH=$(npm root -g) node Tests/crazy_url.cjs <저장소>/public/games/demonking /tmp/out → <out>_b.png가 처음 대사가 아니라 지도면 통과
const { chromium, devices } = require('playwright'); const fs = require('fs'), path = require('path');
const root = process.argv[2], out = process.argv[3];
(async () => { const b = await chromium.launch({ args: ['--use-gl=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist'] });
 const ctx = await b.newContext({ ...devices['Pixel 7'], locale: 'en-US' });
 await ctx.route('https://demon-king-substitute-hero.game-files.crazygames.com/**', r => { const u = new URL(r.request().url()); const f = path.join(root, u.pathname); r.fulfill({ status: 200, body: fs.readFileSync(f), contentType: f.endsWith('.html') ? 'text/html' : f.endsWith('.js') ? 'application/javascript' : 'application/octet-stream' }); });
 const p = await ctx.newPage(); const logs = []; p.on('console', m => { if (/Portal/.test(m.text())) logs.push(m.text().slice(0,140)); });
 const url = 'https://demon-king-substitute-hero.game-files.crazygames.com/index.html?debug=map&v=1';
 await p.goto(url); await p.waitForTimeout(20000);
 for (let i=0;i<9;i++){ await p.touchscreen.tap(206, 300); await p.waitForTimeout(600); }
 await p.waitForTimeout(3000); await p.screenshot({ path: out+'_a.png' });
 await p.reload(); await p.waitForTimeout(20000); await p.screenshot({ path: out+'_b.png' });
 console.log([...new Set(logs)].join('\n')); await b.close(); })();
