// The game-UI kit for 셋모아 쑥쑥 (Unity, UI Toolkit): buttons, panels, card frames, bars, icons, the field scene.
// Drawn as SVG here, rendered at 2x to Assets/Idle/Resources/Kit/*.png (USS uses them 9-sliced with -unity-slice-scale: 0.5).
// node tools/setmoa-art/uikit.cjs
const { chromium } = require('playwright'); const path = require('path');
const OUT = path.resolve(__dirname, '../../unity/SetmoaSsuksuk/Assets/Idle/Resources/Kit');
const items = {};
const add = (name, w, h, body, defs = '') => items[name] = { w, h, svg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w} ${h}" width="${w * 2}" height="${h * 2}"><defs>${defs}</defs>${body}</svg>` };
const lg = (id, stops, x2 = 0, y2 = 1) => `<linearGradient id="${id}" x1="0" y1="0" x2="${x2}" y2="${y2}">${stops.map(([o, c, a]) => `<stop offset="${o}" stop-color="${c}"${a !== undefined ? ` stop-opacity="${a}"` : ''}/>`).join('')}</linearGradient>`;

// ---- style B (bright monster adventure): thick ink outline, a hard ink shadow below, flat bright fills, one gloss band
const INK = '#26232B';
const BTN = {
  orange: ['#FFB13B', '#FF8A1F'],   // the main action
  green: ['#6EE07A', '#36B84A'],
  purple: ['#B58CFF', '#8A5CF0'],
  blue: ['#6FB0FF', '#3B7DFF'],
  gray: ['#E2E2E8', '#B9B9C4'],
  ghost: ['#FFFFFF', '#EEF3FF'],
  red: ['#FF8080', '#FF4F5A'],
  yellow: ['#FFE871', '#FFCB1F'],
};
for (const [k, [l, b]] of Object.entries(BTN)) add('btn-' + k, 200, 140,
  `<rect x="4" y="12" width="192" height="124" rx="34" fill="${INK}"/>
   <rect x="4" y="4" width="192" height="122" rx="34" fill="${INK}"/>
   <rect x="10" y="10" width="180" height="110" rx="28" fill="url(#g)"/>
   <path d="M30 22 H170 a14 14 0 0 1 14 14 v6 H16 v-6 a14 14 0 0 1 14 -14Z" fill="#fff" opacity="${k === 'ghost' ? 0.9 : 0.32}"/>
   <rect x="10" y="104" width="180" height="16" rx="8" fill="#000" opacity=".10"/>`,
  lg('g', [[0, l], [1, b]]));

// ---- white panel with an ink outline and a hard shadow (bottom-right)
add('panel', 160, 160,
  `<rect x="10" y="10" width="146" height="146" rx="30" fill="${INK}"/>
   <rect x="4" y="4" width="146" height="146" rx="30" fill="${INK}"/>
   <rect x="10" y="10" width="134" height="134" rx="24" fill="#FFFFFF"/>
   <rect x="10" y="10" width="134" height="26" rx="13" fill="#EEF3FF"/><rect x="10" y="24" width="134" height="12" fill="#FFFFFF"/>`);
add('panel-dark', 160, 160,
  `<rect x="10" y="10" width="146" height="146" rx="30" fill="${INK}"/>
   <rect x="4" y="4" width="146" height="146" rx="30" fill="${INK}"/>
   <rect x="10" y="10" width="134" height="134" rx="24" fill="url(#d)"/>
   <path d="M30 18 H124" stroke="#fff" stroke-opacity=".35" stroke-width="5" stroke-linecap="round"/>`,
  lg('d', [[0, '#5C95FF'], [1, '#2F63E0']]));

// ---- spirit card frames by tier: ink outline, a tier-coloured band at the bottom
const TIER = { 1: ['#A9B4C2', '#EEF2F7'], 2: ['#4DB3FF', '#E6F5FF'], 3: ['#A77BFF', '#F2EBFF'], 4: ['#FFB21F', '#FFF5D9'], 5: ['#FF5A6A', '#FFECEE'] };
for (const [t, [md, pale]] of Object.entries(TIER)) add('card-' + t, 160, 200,
  `<rect x="9" y="9" width="147" height="187" rx="26" fill="${INK}"/>
   <rect x="4" y="4" width="147" height="187" rx="26" fill="${INK}"/>
   <rect x="9" y="9" width="137" height="177" rx="21" fill="url(#in)"/>
   <path d="M9 156 H146 V165 a21 21 0 0 1 -21 21 H30 a21 21 0 0 1 -21 -21Z" fill="${md}"/>
   <rect x="9" y="154" width="137" height="4" fill="${INK}" opacity=".85"/>
   <path d="M22 18 h36" stroke="#fff" stroke-width="5" stroke-linecap="round" opacity=".9"/>`,
  lg('in', [[0, '#FFFFFF'], [1, pale]]));
add('slot', 160, 160,
  `<rect x="4" y="4" width="152" height="152" rx="30" fill="#2A55B8"/>
   <rect x="9" y="9" width="142" height="142" rx="25" fill="#8DB8FF"/>
   <rect x="20" y="20" width="120" height="120" rx="20" fill="none" stroke="#D9E8FF" stroke-width="4" stroke-dasharray="12 9"/>`);

// ---- bars
add('topbar', 64, 160,
  `<rect width="64" height="160" fill="url(#t)"/><rect y="150" width="64" height="10" fill="${INK}"/>
   <rect y="0" width="64" height="40" fill="#fff" opacity=".08"/>`,
  lg('t', [[0, '#4F8DFF'], [1, '#2C62E6']]));
add('navbar', 64, 180,
  `<rect width="64" height="180" fill="${INK}"/><rect width="64" height="6" fill="#000"/><rect y="6" width="64" height="3" fill="#fff" opacity=".08"/>`);
add('medal', 120, 120,
  `<circle cx="62" cy="64" r="54" fill="${INK}"/><circle cx="58" cy="58" r="54" fill="${INK}"/><circle cx="58" cy="58" r="48" fill="url(#m)"/>
   <ellipse cx="50" cy="34" rx="26" ry="11" fill="#fff" opacity=".45"/>`,
  lg('m', [[0, '#FFE871'], [1, '#FFC21F']]));
add('pill', 120, 60,
  `<rect x="1" y="1" width="118" height="58" rx="29" fill="#0E1A40" opacity=".42"/><rect x="2.5" y="2.5" width="115" height="55" rx="27.5" fill="none" stroke="#fff" stroke-opacity=".28" stroke-width="2"/>`);
add('tag', 120, 60,
  `<rect x="4" y="7" width="114" height="51" rx="16" fill="${INK}"/><rect x="2" y="2" width="114" height="51" rx="16" fill="${INK}"/><rect x="6" y="6" width="106" height="43" rx="12" fill="#FFD83B"/>`);

// ---- result ribbon and light rays
add('ribbon', 300, 90,
  `<path d="M4 30 H48 V82 H4 L18 56 Z" fill="${INK}"/><path d="M296 30 H252 V82 H296 L282 56 Z" fill="${INK}"/>
   <path d="M10 34 H44 V77 H11 L23 56 Z" fill="#D9303E"/><path d="M290 34 H256 V77 H289 L277 56 Z" fill="#D9303E"/>
   <rect x="28" y="10" width="244" height="64" rx="10" fill="${INK}"/>
   <rect x="33" y="15" width="234" height="54" rx="7" fill="url(#r)"/>
   <rect x="33" y="17" width="234" height="9" fill="#fff" opacity=".3"/>`,
  lg('r', [[0, '#FF6B6B'], [1, '#EE3344']]));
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
