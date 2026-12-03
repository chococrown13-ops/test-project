// The game-UI kit for 셋모아 쑥쑥 (Unity, UI Toolkit): buttons, panels, card frames, bars, icons, the field scene.
// Drawn as SVG here, rendered at 2x to Assets/Idle/Resources/Kit/*.png (USS uses them 9-sliced with -unity-slice-scale: 0.5).
// node tools/setmoa-art/uikit.cjs
const { chromium } = require('playwright'); const path = require('path');
const OUT = path.resolve(__dirname, '../../unity/SetmoaSsuksuk/Assets/Idle/Resources/Kit');
const items = {};
const add = (name, w, h, body, defs = '') => items[name] = { w, h, svg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w} ${h}" width="${w * 2}" height="${h * 2}"><defs>${defs}</defs>${body}</svg>` };
const lg = (id, stops, x2 = 0, y2 = 1) => `<linearGradient id="${id}" x1="0" y1="0" x2="${x2}" y2="${y2}">${stops.map(([o, c, a]) => `<stop offset="${o}" stop-color="${c}"${a !== undefined ? ` stop-opacity="${a}"` : ''}/>`).join('')}</linearGradient>`;

// ---- buttons: dark outline, a deeper bottom edge, a light-to-base body and a gloss band
const BTN = {
  orange: ['#7E330F', '#C8561E', '#FFC768', '#FF8A2E'],
  green: ['#1C5E2B', '#2F9A45', '#A6EC80', '#45B35A'],
  purple: ['#41257E', '#6A48B8', '#CFB2FF', '#8E6BE0'],
  blue: ['#123F6B', '#2475B0', '#97D6FF', '#3A9BE0'],
  gray: ['#7D7366', '#A99D8C', '#E8E0D4', '#C6BBAC'],
  ghost: ['#9C7A4E', '#D6BE98', '#FFFEF8', '#F5E9D3'],
};
for (const [k, [o, d, l, b]] of Object.entries(BTN)) add('btn-' + k, 200, 140,
  // outline, a deeper lip at the bottom, the body, a soft light fading down from the top, a thin bright rim on top
  `<rect x="3" y="3" width="194" height="134" rx="44" fill="${o}"/>
   <rect x="7" y="7" width="186" height="126" rx="40" fill="${d}"/>
   <rect x="7" y="7" width="186" height="114" rx="40" fill="url(#g)"/>
   <rect x="7" y="7" width="186" height="114" rx="40" fill="url(#hl)"/>
   <path d="M47 10.5 H153" stroke="#fff" stroke-opacity="${k === 'ghost' ? 0.9 : 0.55}" stroke-width="3" stroke-linecap="round"/>
   <rect x="7.5" y="7.5" width="185" height="113" rx="39.5" fill="none" stroke="#fff" stroke-opacity=".18" stroke-width="1.5"/>`,
  lg('g', [[0, l], [0.5, b], [1, b]]) + lg('hl', [[0, '#fff', k === 'ghost' ? 0.6 : 0.4], [0.55, '#fff', 0], [1, '#fff', 0]]));

// ---- parchment panel with a gold frame
add('panel', 160, 160,
  `<rect x="2" y="2" width="156" height="156" rx="38" fill="#B9842A"/>
   <rect x="6" y="6" width="148" height="148" rx="34" fill="url(#gold)"/>
   <rect x="11" y="11" width="138" height="138" rx="29" fill="url(#paper)"/>
   <rect x="17" y="17" width="126" height="126" rx="24" fill="none" stroke="#E9CD92" stroke-width="2" stroke-dasharray="1 0"/>`,
  lg('gold', [[0, '#FFE08A'], [0.5, '#E8B84A'], [1, '#C9962F']]) + lg('paper', [[0, '#FFFAF0'], [1, '#F7E7C9']]));
add('panel-dark', 160, 160,
  `<rect x="2" y="2" width="156" height="156" rx="38" fill="#173A31"/>
   <rect x="6" y="6" width="148" height="148" rx="34" fill="url(#d)"/>
   <rect x="12" y="12" width="136" height="136" rx="28" fill="none" stroke="#E8B84A" stroke-opacity=".55" stroke-width="2"/>`,
  lg('d', [[0, '#3C7A66'], [1, '#24534A']]));

// ---- hero card frames by tier
const TIER = { 1: ['#7E8C86', '#B9C7C0', '#EEF4F1'], 2: ['#2F78C4', '#7FC0F5', '#E8F4FF'], 3: ['#7140C8', '#B98CF5', '#F3EBFF'], 4: ['#C9771A', '#FFC84A', '#FFF5DC'], 5: ['#B8283A', '#FF7A5A', '#FFF0E6'] };
for (const [t, [dk, md, pale]] of Object.entries(TIER)) add('card-' + t, 160, 200,
  `<rect x="2" y="2" width="156" height="196" rx="32" fill="${dk}"/>
   <rect x="5" y="5" width="150" height="190" rx="29" fill="url(#rim)"/>
   <rect x="11" y="11" width="138" height="178" rx="24" fill="url(#in)"/>
   <rect x="11" y="140" width="138" height="49" rx="0" fill="${dk}" opacity=".12"/>
   <rect x="11" y="185" width="138" height="4" fill="${dk}" opacity=".12"/>
   <path d="M24 18 h40" stroke="#fff" stroke-width="5" stroke-linecap="round" opacity=".7"/>`,
  lg('rim', [[0, md], [1, dk]]) + lg('in', [[0, '#FFFFFF'], [1, pale]]));
add('slot', 160, 160,
  `<rect x="3" y="3" width="154" height="154" rx="34" fill="#E2CFAE"/>
   <rect x="8" y="8" width="144" height="144" rx="29" fill="#F3E5CC"/>
   <rect x="20" y="20" width="120" height="120" rx="22" fill="none" stroke="#D3BC94" stroke-width="4" stroke-dasharray="10 9"/>`);

// ---- bars
add('topbar', 64, 160,
  `<rect width="64" height="160" fill="url(#t)"/><rect y="146" width="64" height="8" fill="#E8B84A"/><rect y="154" width="64" height="6" fill="#9C6E1E"/>`,
  lg('t', [[0, '#2F6E5B'], [1, '#1E4B40']]));
add('navbar', 64, 180,
  `<rect width="64" height="180" fill="url(#n)"/><rect width="64" height="6" fill="#9C6E1E"/><rect y="6" width="64" height="6" fill="#E8B84A"/>`,
  lg('n', [[0, '#FFF1D2'], [1, '#F1D49C']]));
add('medal', 120, 120,
  `<circle cx="60" cy="62" r="56" fill="#7E330F"/><circle cx="60" cy="60" r="52" fill="url(#m)"/>
   <ellipse cx="60" cy="36" rx="34" ry="16" fill="#fff" opacity=".35"/>`,
  lg('m', [[0, '#FFCB6E'], [1, '#FF7A22']]));
add('pill', 120, 60,
  `<rect x="1" y="1" width="118" height="58" rx="29" fill="#123A30" opacity=".55"/><rect x="3" y="3" width="114" height="54" rx="27" fill="none" stroke="#E8B84A" stroke-opacity=".5" stroke-width="2"/>`);

// ---- icons
add('i-gold', 64, 64,
  `<circle cx="32" cy="34" r="28" fill="#A8650F"/><circle cx="32" cy="32" r="27" fill="url(#c)"/>
   <circle cx="32" cy="32" r="19" fill="none" stroke="#C98516" stroke-width="3"/>
   <path d="M32 19 l4 9 10 1 -7.5 6.5 2.3 10 -8.8 -5.2 -8.8 5.2 2.3 -10 -7.5 -6.5 10 -1Z" fill="#FFF3B0"/>
   <ellipse cx="22" cy="18" rx="8" ry="4" fill="#fff" opacity=".6" transform="rotate(-30 22 18)"/>`,
  lg('c', [[0, '#FFE98A'], [1, '#F2A51C']]));
add('i-exp', 64, 64,
  `<circle cx="32" cy="34" r="28" fill="#1F5E2A"/><circle cx="32" cy="32" r="27" fill="url(#e)"/>
   <path d="M20 40 C20 24 36 18 46 18 C46 30 40 44 24 44 Z" fill="#F2FFE6"/><path d="M24 42 L40 24" stroke="#5DB64F" stroke-width="3" stroke-linecap="round"/>
   <ellipse cx="22" cy="17" rx="8" ry="4" fill="#fff" opacity=".55" transform="rotate(-30 22 17)"/>`,
  lg('e', [[0, '#BDF59A'], [1, '#3D9F48']]));
add('i-dust', 64, 64,
  `<path d="M32 4 L54 24 L32 60 L10 24 Z" fill="#3E2280"/><path d="M32 8 L50 24 L32 55 L14 24 Z" fill="url(#p)"/>
   <path d="M14 24 L50 24 M32 8 L24 24 L32 55 L40 24 Z" fill="none" stroke="#fff" stroke-opacity=".45" stroke-width="2"/>
   <path d="M52 6 l2 5 5 2 -5 2 -2 5 -2 -5 -5 -2 5 -2Z" fill="#FFF7C0"/>`,
  lg('p', [[0, '#F0E0FF'], [1, '#8A55E6']]));
add('i-chest', 120, 104,
  `<ellipse cx="60" cy="98" rx="50" ry="6" fill="#000" opacity=".15"/>
   <path d="M10 44 H110 V90 Q110 96 104 96 H16 Q10 96 10 90 Z" fill="#6B3A15"/>
   <path d="M14 46 H106 V88 Q106 92 102 92 H18 Q14 92 14 88 Z" fill="url(#w)"/>
   <path d="M8 46 Q8 10 60 10 Q112 10 112 46 Z" fill="#6B3A15"/><path d="M13 44 Q14 15 60 15 Q106 15 107 44 Z" fill="url(#w2)"/>
   <rect x="26" y="12" width="12" height="84" fill="#F5C542"/><rect x="82" y="12" width="12" height="84" fill="#F5C542"/>
   <rect x="8" y="42" width="104" height="8" fill="#E0A82C"/>
   <rect x="50" y="38" width="20" height="26" rx="5" fill="#F5C542" stroke="#9C6E1E" stroke-width="3"/><circle cx="60" cy="50" r="3.5" fill="#6B3A15"/>
   <path d="M20 22 Q40 14 56 15" stroke="#fff" stroke-width="4" stroke-linecap="round" opacity=".35" fill="none"/>`,
  lg('w', [[0, '#C98443'], [1, '#9A5A25']]) + lg('w2', [[0, '#D99654'], [1, '#B06A2E']]));

// ---- result ribbon and light rays
add('ribbon', 300, 90,
  `<path d="M4 30 H44 V80 H4 L18 55 Z" fill="#A81E2C"/><path d="M296 30 H256 V80 H296 L282 55 Z" fill="#A81E2C"/>
   <path d="M30 14 H270 V70 H30 Z" fill="url(#r)"/><path d="M30 70 L44 80 V70 Z M270 70 L256 80 V70 Z" fill="#6E0F1A"/>
   <rect x="30" y="16" width="240" height="8" fill="#fff" opacity=".25"/>`,
  lg('r', [[0, '#FF5A5A'], [1, '#D72638']]));
add('rays', 300, 300,
  Array.from({ length: 16 }, (_, i) => `<path d="M150 150 L${150 + 160 * Math.cos((i * 22.5 - 5) * Math.PI / 180)} ${150 + 160 * Math.sin((i * 22.5 - 5) * Math.PI / 180)} L${150 + 160 * Math.cos((i * 22.5 + 5) * Math.PI / 180)} ${150 + 160 * Math.sin((i * 22.5 + 5) * Math.PI / 180)} Z" fill="#FFE27A"/>`).join('') +
  `<circle cx="150" cy="150" r="150" fill="url(#fade)"/>`,
  `<radialGradient id="fade"><stop offset=".25" stop-color="#FFF7D6" stop-opacity=".9"/><stop offset=".6" stop-color="#FFF7D6" stop-opacity="0"/></radialGradient>`);

// ---- the field: sky, clouds, hills, a tree line, the meadow, a worn arena and flowers
{
  const W = 540, H = 700; let s = '';
  const rnd = (() => { let x = 7; return () => (x = x * 16807 % 2147483647) / 2147483647; })();
  s += `<rect width="${W}" height="${H}" fill="url(#sky)"/>`;
  s += `<circle cx="440" cy="40" r="90" fill="url(#sun)"/>`;
  for (const [cx, cy, k] of [[90, 50, 1], [300, 30, 0.8], [480, 90, 0.7]]) s += `<g fill="#fff" opacity=".92"><ellipse cx="${cx}" cy="${cy}" rx="${40 * k}" ry="${16 * k}"/><ellipse cx="${cx - 22 * k}" cy="${cy + 4 * k}" rx="${24 * k}" ry="${12 * k}"/><ellipse cx="${cx + 18 * k}" cy="${cy - 6 * k}" rx="${26 * k}" ry="${15 * k}"/></g>`;
  s += `<path d="M0 120 Q90 80 180 112 T360 104 T540 96 V200 H0Z" fill="#A9D59A"/>`;
  s += `<path d="M0 138 Q120 110 240 136 T540 128 V220 H0Z" fill="#8CC57E"/>`;
  for (let x = -10; x < W + 20; x += 26) { const h = 22 + rnd() * 18; s += `<ellipse cx="${x}" cy="${150 - h * 0.3}" rx="${18 + rnd() * 8}" ry="${h}" fill="${rnd() > 0.5 ? '#4E9A57' : '#5DAA60'}"/>`; }
  s += `<rect y="150" width="${W}" height="${H - 150}" fill="url(#grass)"/>`;
  s += `<ellipse cx="270" cy="${H * 0.52}" rx="250" ry="210" fill="url(#arena)"/>`;
  for (let i = 0; i < 140; i++) { const x = rnd() * W, y = 160 + rnd() * (H - 170); s += `<path d="M${x} ${y} q2 -9 4 0 q2 -7 4 0" stroke="${rnd() > 0.5 ? '#5DA346' : '#7DBF5A'}" stroke-width="2" fill="none" stroke-linecap="round"/>`; }
  for (let i = 0; i < 46; i++) { const x = rnd() * W, y = 170 + rnd() * (H - 180), c = ['#FFFFFF', '#FFE27A', '#FF9DB5', '#C9A8FF'][i % 4]; s += `<g fill="${c}"><circle cx="${x - 2.5}" cy="${y}" r="2.4"/><circle cx="${x + 2.5}" cy="${y}" r="2.4"/><circle cx="${x}" cy="${y - 2.5}" r="2.4"/><circle cx="${x}" cy="${y + 2.5}" r="2.4"/></g><circle cx="${x}" cy="${y}" r="1.6" fill="#E8A33A"/>`; }
  add('field', W, H, s,
    lg('sky', [[0, '#7CC8F0'], [1, '#E2F5FB']]) + lg('grass', [[0, '#93CD6E'], [0.5, '#7FBF5E'], [1, '#69AE4E']]) +
    `<radialGradient id="sun"><stop offset="0" stop-color="#FFF8D0"/><stop offset=".35" stop-color="#FFF3B0" stop-opacity=".8"/><stop offset="1" stop-color="#FFF3B0" stop-opacity="0"/></radialGradient>
     <radialGradient id="arena"><stop offset="0" stop-color="#F2E2B0" stop-opacity=".55"/><stop offset=".7" stop-color="#E6D49C" stop-opacity=".35"/><stop offset="1" stop-color="#E6D49C" stop-opacity="0"/></radialGradient>`);
}

(async () => {
  const b = await chromium.launch(); const p = await b.newPage();
  for (const [name, it] of Object.entries(items)) {
    await p.setViewportSize({ width: it.w * 2, height: it.h * 2 });
    await p.setContent(`<style>html,body{margin:0;background:transparent}</style>${it.svg}`);
    await (await p.$('svg')).screenshot({ path: `${OUT}/${name}.png`, omitBackground: true });
  }
  await b.close(); console.log(Object.keys(items).length, 'kit images');
})();
