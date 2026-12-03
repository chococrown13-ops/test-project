// Writes the gecko's three stages as SVGs (no ground shadow) for the Unity sprites and a preview.
import { writeFileSync, mkdirSync } from 'node:fs';
import { Art } from '../../games/nanjang/src/render/art/kit';
import { spiritSvg } from '../../games/nanjang/src/render/art/spirits';
import { gecko } from './gecko';
const out = process.argv[2]; mkdirSync(out, { recursive: true });
for (const st of [1, 2, 3] as const) { const a = new Art(); gecko(a, st); writeFileSync(`${out}/chalssak-${st}.svg`, a.svg(false)); }
for (const st of [1, 2, 3]) writeFileSync(`${out}/dochi-${st}.svg`, spiritSvg('dochi', st, false)!);
