import { Art, bodyPath, E, headPath, lighter, darker } from '../../games/nanjang/src/render/art/kit';

/** 퐁실이 → 물보라 → 파도대장: a river otter (water, supporter). It holds a bubble, then wears a shell, then rides a wave cape. */
export function otter(a: Art, s: 1 | 2 | 3) {
  const fur = s === 3 ? '#5e4636' : s === 2 ? '#7a5a44' : '#8c6a50', cream = '#fff0dc', water = s === 3 ? '#2f8fe0' : '#4fb4f0';
  // Tail: a long flat otter tail behind (a wave in the last form).
  if (s === 3) a.part(`M118 200 C160 214 200 196 206 160 C196 172 182 176 172 168 C186 156 186 138 176 128 C170 150 150 170 120 178Z`, a.grad(['#1f6fc0', '#4fb4f0', '#bfe8ff']), null, { lw: 2.4 });
  else a.part(`M120 200 C150 210 178 200 192 178 C176 184 160 184 146 178 C138 184 128 186 120 184Z`, darker(fur, 0.1));
  const top = s === 1 ? 128 : 120, hy = s === 1 ? 98 : 88;
  a.part(bodyPath(100, top, 216, s === 1 ? 50 : 54), fur);
  a.part(E(100, 180, 26, 30), cream, true);
  for (const sd of [-1, 1]) a.part(E(100 + sd * 26, 214, 15, 8), darker(fur, 0.15));
  // Paws held up at the chest, clasping something.
  for (const sd of [-1, 1]) a.part(E(100 + sd * 20, top + 34, 12, 10), fur);
  if (s === 1) {            // a water bubble held to the chest
    a.part(E(100, top + 30, 18, 18), a.grad(['#2f8fe0', '#7fd3ff', '#e6f8ff']), null, { lw: 2.2 });
    a.add(`<ellipse cx="94" cy="${top + 22}" rx="5" ry="4" fill="#fff" opacity=".85"/>`);
  } else {                  // a scallop shell
    a.part(`M80 ${top + 40} C80 ${top + 14} 120 ${top + 14} 120 ${top + 40} Z`, s === 3 ? '#ffd9e6' : '#ffe6c8', true, { lw: 2.2 });
    for (const x of [88, 96, 104, 112]) a.stroke(`M100 ${top + 40} L${x} ${top + 22}`, 1.6);
  }
  // Head: round with little round ears and a big muzzle.
  for (const sd of [-1, 1]) a.part(E(100 + sd * 44, hy - 30, 10, 9), fur);
  a.part(headPath(100, hy, 56, 44), fur, true, { hi: true });
  a.part(E(100, hy + 18, 30, 18), cream, null, { lw: 0 });
  a.add(`<ellipse cx="100" cy="${hy + 8}" rx="8" ry="5.5" fill="#2b1810"/>`);
  for (const sd of [-1, 1]) for (const dy of [0, 7]) a.stroke(`M${100 + sd * 18} ${hy + 14 + dy} L${100 + sd * 40} ${hy + 10 + dy * 1.4}`, 1.6);
  // On the head: a droplet, a shell hat, then a crown of water.
  if (s === 1) a.part(`M100 ${hy - 70} C92 ${hy - 56} 86 ${hy - 50} 86 ${hy - 44} C86 ${hy - 36} 92 ${hy - 32} 100 ${hy - 32} C108 ${hy - 32} 114 ${hy - 36} 114 ${hy - 44} C114 ${hy - 50} 108 ${hy - 56} 100 ${hy - 70}Z`, a.grad([water, lighter(water, 0.6)]), null, { lw: 2.2 });
  else if (s === 2) {
    a.part(`M70 ${hy - 34} C70 ${hy - 70} 130 ${hy - 70} 130 ${hy - 34} Z`, '#ffd9b0', true, { lw: 2.4 });
    for (const x of [80, 90, 100, 110, 120]) a.stroke(`M100 ${hy - 34} L${x} ${hy - 62}`, 1.6);
  } else {
    for (const [dx, h] of [[-22, 34], [0, 48], [22, 34]] as const)
      a.part(`M${100 + dx} ${hy - 36 - h} C${92 + dx} ${hy - 50} ${88 + dx} ${hy - 44} ${88 + dx} ${hy - 38} C${88 + dx} ${hy - 30} ${112 + dx} ${hy - 30} ${112 + dx} ${hy - 38} C${112 + dx} ${hy - 44} ${108 + dx} ${hy - 50} ${100 + dx} ${hy - 36 - h}Z`, a.grad([water, '#bfe8ff']), null, { lw: 2.2 });
  }
  a.eyes(76, 124, hy - 6, 7, s === 1 ? 9 : s === 2 ? 3 : 6, '#2a6aa8', fur);
  a.mouth(100, hy + 22, 6, s === 3 ? 'smile' : 'cat').cheeks(62, 138, hy + 14);
}
