// node shot.cjs page.html out.png W H : one screenshot of a local page
const { chromium } = require('playwright');
(async () => { const [f, o, w, h] = process.argv.slice(2); const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: +w, height: +h } });
  await p.goto('file://' + require('path').resolve(f)); await p.waitForTimeout(600); await p.screenshot({ path: o }); await b.close(); })();
