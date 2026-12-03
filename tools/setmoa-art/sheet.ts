import { writeFileSync, mkdirSync } from 'node:fs';
import { Art } from '../../games/nanjang/src/render/art/kit';
import { spiritSvg } from '../../games/nanjang/src/render/art/spirits';
import { otter } from './otter';

const out = process.argv[2];
mkdirSync(out, { recursive: true });
const pick: [string, string][] = [['bulttong', 'fire'], ['otter', 'water'], ['saessak', 'leaf'], ['beongae', 'bolt'], ['dochi', 'earth'], ['somteol', 'wind']];
for (const [id] of pick) for (const st of [1, 2, 3]) {
  let svg: string | null;
  if (id === 'otter') { const a = new Art(); otter(a, st as 1 | 2 | 3); svg = a.svg(true); }
  else svg = spiritSvg(id, st, true);
  writeFileSync(`${out}/${id}-${st}.svg`, svg!);
}
console.log('ok');
