// 표지 PNG: 저장소 루트에서 python3 -m http.server 4191 을 켠 뒤 node art/demon-king/covers/render.cjs [AL,BL,...] [출력 폴더]
const { chromium } = require('playwright');
(async () => {
  const only = process.argv[2] || 'AL,BL,CL', dir = process.argv[3] || 'art/demon-king/covers/out';
  require('fs').mkdirSync(dir, { recursive: true });
  const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 1940, height: 1200 } });
  await p.goto('http://localhost:4191/art/demon-king/covers/covers.html?only=' + only); await p.evaluate(() => document.fonts.ready); await p.waitForTimeout(500);
  for (const k of only.split(',')) await p.locator('#' + k).screenshot({ path: `${dir}/${k}.png` });
  await b.close();
})();
