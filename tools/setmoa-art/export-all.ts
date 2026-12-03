// Writes every spirit at every star as an SVG (no ground shadow), for the Unity prototype's PNG sprites.
// node_modules/.bin/esbuild tools/setmoa-art/export-all.ts --bundle --platform=node --format=esm --outfile=OUT/x.mjs && node OUT/x.mjs OUTDIR
import { writeFileSync, mkdirSync } from 'node:fs';
import { SPIRIT_ART, spiritSvg } from '../../games/nanjang/src/render/art/spirits';
const out = process.argv[2];
mkdirSync(out, { recursive: true });
let n = 0;
for (const id of Object.keys(SPIRIT_ART)) for (const st of [1, 2, 3]) {
  const svg = spiritSvg(id, st, false);
  if (svg) { writeFileSync(`${out}/${id}-${st}.svg`, svg); n++; }
}
console.log(n);
