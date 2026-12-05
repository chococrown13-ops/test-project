// node render256.cjs SVGDIR OUTDIR : every SVG to a 256x256 transparent PNG (input for the pixel converter)
const { chromium } = require('playwright'); const fs = require('fs'); const path = require('path');
const [src, dst] = process.argv.slice(2);
(async () => { fs.mkdirSync(dst, { recursive: true }); const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 256, height: 256 } });
  for (const f of fs.readdirSync(src).filter(f => f.endsWith('.svg'))) {
    const svg = fs.readFileSync(path.join(src, f), 'utf8').replace(/ width="\d+" height="\d+"/, '').replace('<svg ', '<svg width="256" height="256" ');
    await p.setContent(`<style>html,body{margin:0;background:transparent}</style>${svg}`);
    await (await p.$('svg')).screenshot({ path: path.join(dst, f.replace('.svg', '.png')), omitBackground: true });
  } await b.close(); })();
