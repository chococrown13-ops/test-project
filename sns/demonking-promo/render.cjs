// 카드뉴스 8장을 1080x1350 PNG로: 저장소 루트에서 python3 -m http.server 4191 을 켠 뒤 node sns/demonking-promo/render.cjs
const { chromium } = require('playwright');
(async () => {
  const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 1100, height: 1400 } });
  await p.goto('http://localhost:4191/sns/demonking-promo/cards.html'); await p.evaluate(() => document.fonts.ready); await p.waitForTimeout(500);
  for (let i = 1; i <= 8; i++) await p.locator('#c' + i).screenshot({ path: `sns/demonking-promo/cards/${String(i).padStart(2, '0')}.png` });
  await b.close();
})();
