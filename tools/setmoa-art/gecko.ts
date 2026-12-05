import { Art, bodyPath, E, headPath, lighter, darker } from '../../games/nanjang/src/render/art/kit';

/**
 * 찰싹이 → 휘릭찰싹 → 바람결: a flying gecko (wind, sneak). Huge golden eyes, a wide grin, round sticky toe pads, a curled tail.
 * It grows glide flaps between arm and body, then wide wind-sail wings and a feather crest.
 */
export function gecko(a: Art, s: 1 | 2 | 3) {
  const skin = s === 3 ? '#86d0ee' : s === 2 ? '#62c6a6' : '#8ad99a';
  const belly = s === 3 ? '#f2fbff' : '#f3ffe2';
  const spot = s === 3 ? '#3f8fc4' : s === 2 ? '#2f8f70' : '#4caa6a';
  const top = s === 1 ? 134 : 126, hy = s === 1 ? 98 : 90;
  const wind = '#ffffff';

  // Tail: a long tail curling up behind, wind swirl at the tip.
  a.part(`M116 200 C150 210 186 198 190 168 C193 146 174 132 158 140 C146 146 150 164 164 164 C172 164 174 154 168 151 C180 156 178 182 154 186 C140 189 128 186 118 182Z`, skin);
  for (const [x, y] of [[150, 196], [176, 180], [180, 158]] as const) a.add(`<ellipse cx="${x}" cy="${y}" rx="4.5" ry="3.5" fill="${spot}" opacity=".7"/>`);

  // Glide flaps (2) or wind-sail wings (3) behind the arms.
  if (s >= 2) for (const sd of [-1, 1]) {
    const reach = s === 3 ? 92 : 66, lift = s === 3 ? -36 : -6;
    const d = `M${100 + sd * 26} ${top + 8} C${100 + sd * (reach - 10)} ${top + lift - 10} ${100 + sd * (reach + 6)} ${top + lift + 6} ${100 + sd * reach} ${top + lift + 22}`
      + ` C${100 + sd * (reach - 8)} ${top + 40} ${100 + sd * (reach - 22)} ${top + 50} ${100 + sd * 34} ${top + 62} Z`;
    a.part(d, a.grad(s === 3 ? ['#ffffff', '#c6ecff', '#86d0ee'] : [lighter(skin, 0.5), lighter(skin, 0.25)]), null, { lw: 2.2 });
    for (const k of [0.35, 0.6, 0.85]) a.stroke(`M${100 + sd * 30} ${top + 14} Q${100 + sd * (30 + (reach - 30) * k)} ${top + lift + 10 + 20 * k} ${100 + sd * (28 + (reach - 28) * k)} ${top + 30 + 26 * k}`, 1.4, darker(skin, 0.25));
  }

  // Body, belly, spots.
  a.part(bodyPath(100, top, 216, s === 1 ? 46 : 50), skin);
  a.part(E(100, top + 52, 24, 30), belly, true);
  for (const [dx, dy, r] of [[-30, 20, 5], [30, 24, 4.5], [-34, 48, 4], [33, 52, 5]] as const) a.add(`<ellipse cx="${100 + dx}" cy="${top + dy}" rx="${r}" ry="${r * 0.8}" fill="${spot}" opacity=".75"/>`);

  // Feet: wide, toes splayed, each with a round sticky pad.
  for (const sd of [-1, 1]) {
    a.part(E(100 + sd * 26, 212, 15, 8), skin);
    for (const k of [-1, 0, 1]) a.part(E(100 + sd * 26 + k * 10 + sd * 4, 219 - Math.abs(k) * 2, 5, 4), lighter(skin, 0.35), null, { lw: 1.8 });
  }
  // Arms raised a little, hands open with pads.
  for (const sd of [-1, 1]) {
    const hx = 100 + sd * (s === 1 ? 40 : 46), hyy = top + (s === 1 ? 26 : 22);
    a.part(`M${100 + sd * 24} ${top + 12} Q${100 + sd * 36} ${top + 14} ${hx} ${hyy} L${hx - sd * 4} ${hyy + 10} Q${100 + sd * 30} ${top + 30} ${100 + sd * 22} ${top + 26}Z`, skin);
    for (const k of [-1, 0, 1]) a.part(E(hx + sd * 4 + k * 3, hyy - 3 + k * 6, 4, 3.6), lighter(skin, 0.35), null, { lw: 1.6 });
  }

  // Head: wide and flat-topped, eyes bulging from the top corners.
  for (const sd of [-1, 1]) a.part(E(100 + sd * 26, hy - 26, 20, 18), skin, true);
  a.part(headPath(100, hy, 62, 40), skin, true, { hi: true });
  a.part(E(100, hy + 20, 34, 14), belly, null, { lw: 0 });
  for (const [dx, dy] of [[-12, -30], [10, -34], [0, -20]] as const) a.add(`<ellipse cx="${100 + dx}" cy="${hy + dy}" rx="4" ry="3" fill="${spot}" opacity=".7"/>`);
  a.eyes(74, 126, hy - 24, s === 3 ? 10 : 11, s === 1 ? 9 : s === 2 ? 3 : 6, '#f0a820', skin);
  a.add(`<circle cx="94" cy="${hy + 4}" r="1.8" fill="${darker(skin, 0.5)}"/><circle cx="106" cy="${hy + 4}" r="1.8" fill="${darker(skin, 0.5)}"/>`);
  a.mouth(100, hy + 12, 22, s === 1 ? 'smile' : 'open').cheeks(60, 140, hy + 12, 9);

  // Crest: none, a row of three soft spikes, then a feather crest.
  if (s === 2) for (const dx of [-10, 0, 10]) a.part(`M${100 + dx - 6} ${hy - 38} Q${100 + dx} ${hy - 54} ${100 + dx + 6} ${hy - 38}Z`, spot, null, { lw: 2 });
  if (s === 3) for (const [dx, h, r] of [[-14, 30, -20], [0, 40, 0], [14, 30, 20]] as const)
    a.part(`M${100 + dx} ${hy - 38} C${100 + dx - 10} ${hy - 50} ${100 + dx - 6} ${hy - 36 - h} ${100 + dx + r * 0.3} ${hy - 38 - h} C${100 + dx + 8} ${hy - 36 - h} ${100 + dx + 10} ${hy - 50} ${100 + dx} ${hy - 38}Z`, a.grad(['#ffffff', '#9ad8f5']), null, { lw: 2 });

  // Wind: a little swirl at the tail (1), streaks (2), a ring of wind (3).
  const swirl = (cx: number, cy: number, r: number) => a.add(`<path d="M${cx - r} ${cy} a${r} ${r} 0 1 1 ${r * 1.4} ${r * 0.8} a${r * 0.6} ${r * 0.6} 0 1 1 -${r * 0.6} -${r * 0.9}" fill="none" stroke="${wind}" stroke-width="3" stroke-linecap="round" opacity=".95"/>`);
  if (s === 1) swirl(172, 132, 9);
  if (s === 2) for (const [x, y, w] of [[18, 150, 26], [10, 176, 18], [170, 112, 24]] as const) a.add(`<path d="M${x} ${y} h${w}" stroke="${wind}" stroke-width="3.5" stroke-linecap="round" opacity=".9"/><path d="M${x + 6} ${y + 8} h${w * 0.6}" stroke="${wind}" stroke-width="2.5" stroke-linecap="round" opacity=".75"/>`);
  if (s === 3) { a.add(`<ellipse cx="100" cy="206" rx="78" ry="14" fill="none" stroke="${wind}" stroke-width="3.5" stroke-dasharray="26 14" opacity=".85"/>`); swirl(24, 96, 10); swirl(180, 84, 8); }
}
