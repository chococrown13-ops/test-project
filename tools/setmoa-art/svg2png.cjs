// node tools/setmoa-art/svg2png.cjs SVGDIR PNGDIR SIZE : renders every SVG to a transparent PNG.
const { chromium } = require('playwright'); const fs = require('fs'); const path = require('path');
const [src, dst, size] = [process.argv[2], process.argv[3], +(process.argv[4] || 320)];
(async () => {
  fs.mkdirSync(dst, { recursive: true });
  const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: size, height: size } });
  for (const f of fs.readdirSync(src).filter(f => f.endsWith('.svg'))) {
    const svg = fs.readFileSync(path.join(src, f), 'utf8').replace(/<svg /, `<svg width="${size}" height="${size}" `);
    await p.setContent(`<style>html,body{margin:0;background:transparent}</style>${svg}`);
    await (await p.$('svg')).screenshot({ path: path.join(dst, f.replace('.svg', '.png')), omitBackground: true });
  }
  await b.close();
})();
