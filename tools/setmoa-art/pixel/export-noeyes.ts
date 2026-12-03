// Writes every spirit (and the gecko) at every stage as an SVG WITHOUT eyes, plus eyes.json with where each pair of eyes was,
// so the pixel converter can draw big, clean pixel eyes there itself.
// esbuild export-noeyes.ts --bundle --platform=node --format=esm --outfile=X.mjs && node X.mjs OUTDIR
import { writeFileSync, mkdirSync } from 'node:fs';
import { Art } from '../../../games/nanjang/src/render/art/kit';
import { SPIRIT_ART } from '../../../games/nanjang/src/render/art/spirits';
import { gecko } from '../gecko';

class EyeLess extends Art {
  found: any[] = [];
  mouths: any[] = [];
  mouth(x: number, y: number, w: number, kind: any) { this.mouths.push({ x, y, w, kind }); return this; }
  eyes(x1: number, x2: number, y: number, size: number, kind: any, iris: string, skin = '#000') {
    this.found.push({ x1, x2, y, size, kind, iris, skin }); return this;
  }
}
const out = process.argv[2]; mkdirSync(out, { recursive: true });
const eyes: Record<string, any> = {}; const mouths: Record<string, any> = {};
const draws: Record<string, (a: Art, s: any) => void> = { ...SPIRIT_ART, chalssak: gecko };
for (const [id, fn] of Object.entries(draws)) for (const st of [1, 2, 3]) {
  const a = new EyeLess(); fn(a, st);
  writeFileSync(`${out}/${id}-${st}.svg`, a.svg(false));
  eyes[`${id}-${st}`] = a.found; mouths[`${id}-${st}`] = a.mouths;
}
writeFileSync(`${out}/eyes.json`, JSON.stringify(eyes)); writeFileSync(`${out}/mouths.json`, JSON.stringify(mouths));
console.log(Object.keys(eyes).length);
