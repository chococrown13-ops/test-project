// @ts-check
// 동물원정대 M2: the coral island at night, painted and lit by pixelcore. The rules stay in sim/; this file only turns
// the board (tiles, lit posts, where the lanterns are) into a picture. Every lantern the rules count is a real light
// here, from the same list, so what looks bright is what the rules call bright.
import {
  createApp, Z, OCC_CAST, bakeScene, keyLight, mergeEnv,
  rampFrom, buildPalette, registerPalette, mixRamps, hexToLinear, hash1, valueNoise,
  shapeFn, shapeEllipse, shapeRect, formFlat, formPlane, formRound, patternOf, paintSurface, bakeOcclusion,
} from '../../vendor/pixelcore/pixelcore.js';

export const VIEW_W = 640, VIEW_H = 360;

// ---- palette: night sea, sand, coral, rock, wet wood, and the lamp's warm steps
const DEEP = rampFrom([0x03060d, 0x081425, 0x0f2440, 0x18395a, 0x245272, 0x3f7690], 14);
const SHAL = rampFrom([0x061a1e, 0x0d3036, 0x174b50, 0x22696a, 0x3a8c86, 0x74bdb0], 14);
const SAND = rampFrom([0x1a140f, 0x33281d, 0x55452f, 0x7d6849, 0xa88f68, 0xd8c294], 14);
const ROCK = rampFrom([0x0b0b10, 0x1d1d26, 0x34343f, 0x50505a, 0x75737a], 10);
const CORAL = rampFrom([0x1e0b18, 0x45182c, 0x76283c, 0xa8434c, 0xd27a6c], 8);
const KELP = rampFrom([0x0a1410, 0x16291c, 0x274030, 0x3f5c40], 6);
const WOOD = rampFrom([0x140c08, 0x2e1d12, 0x52361f, 0x7c5530], 6);
const WARM = rampFrom([0x8a5530, 0xe0a060, 0xffd9a6, 0xfff6e8], 5);
const FOAM = rampFrom([0x5d8f95, 0xa9d4d0, 0xe6f6f0], 4);
export const LAMP = 0xffbf86;
const LAMP_LIN = hexToLinear(LAMP);
// What the lamp makes of sand and shallow water: the in-between tones, or its pool snaps to rings.
const LIT = mixRamps([SAND.slice(2, 12), SHAL.slice(2, 12)], [0.6, 1.5].map((k) => LAMP_LIN.map((c) => c * k)), { fill: [0.05, 0.07, 0.12], steps: 8 });
registerPalette('isle', buildPalette({ ramps: [DEEP, SHAL, SAND, ROCK, CORAL, KELP, WOOD, WARM, FOAM, ...LIT] }));

/**
 * @typedef {{ x: number, y: number, kind: 'post' | 'carried' | 'jelly' }} SceneLight  centre in view px
 * @typedef {{ tiles: string[][], lit: Set<string>, lights: SceneLight[], t: number }} SceneState
 * @typedef {{ bx: number, by: number, tw: number, th: number }} Board
 */

/** Where each tile type is, per view px, with edges roughened so the island does not look cut from squares.
 * @param {string[][]} tiles @param {Board} B @param {number} seed */
export function classify(tiles, B, seed) {
  const H = tiles.length, W = tiles[0].length;
  const kind = new Uint8Array(VIEW_W * VIEW_H);   // 0 deep, 1 shallow, 2 land
  const code = { deep: 0, shallow: 1, land: 2, rock: 2, post: 2 };
  for (let y = 0; y < VIEW_H; y++) for (let x = 0; x < VIEW_W; x++) {
    const jx = (valueNoise(x * 0.09, y * 0.09, seed) - 0.5) * 9, jy = (valueNoise(x * 0.09 + 40, y * 0.09, seed) - 0.5) * 7;
    const tx = Math.floor((x + jx - B.bx) / B.tw), ty = Math.floor((y + jy - B.by) / B.th);
    const t = tx >= 0 && ty >= 0 && tx < W && ty < H ? tiles[ty][tx] : 'deep';
    kind[y * VIEW_W + x] = /** @type {any} */ (code)[t];
  }
  return kind;
}

/** @param {string[][]} tiles @param {Board} B @param {number} seed @param {Uint8Array} kind */
export function bake(tiles, B, seed, kind) {
  const at = (/** @type {number} */ x, /** @type {number} */ y) => (x < 0 || y < 0 || x >= VIEW_W || y >= VIEW_H ? 0 : kind[y * VIEW_W + x]);
  // distance (in px, up to 6) from a land px to the water: the wet band of the beach and the foam line
  const shore = (/** @type {number} */ x, /** @type {number} */ y) => {
    for (let r = 1; r <= 6; r++) if (at(x - r, y) < 2 || at(x + r, y) < 2 || at(x, y - r) < 2 || at(x, y + r) < 2) return r;
    return 7;
  };
  // THREE-QUARTER VIEW: land tops stay on their grid cell, the land stands CLIFF px above the water, so its front face
  // (sand strata, facing the viewer) hangs down into the cell below. cliff[i] = how far below the land's edge (1..CLIFF).
  const CLIFF = 7, cliff = new Uint8Array(VIEW_W * VIEW_H);
  for (let x = 0; x < VIEW_W; x++) for (let y = 0; y < VIEW_H; y++) {
    if (at(x, y) === 2) continue;
    for (let k = 1; k <= CLIFF; k++) { if (at(x, y - k) === 2) { cliff[y * VIEW_W + x] = k; break; } }
  }
  const cl = (/** @type {number} */ x, /** @type {number} */ y) => (x < 0 || y < 0 || x >= VIEW_W || y >= VIEW_H ? 0 : cliff[y * VIEW_W + x]);
  return bakeScene({
    seed, view: [VIEW_W, VIEW_H], size: [VIEW_W, VIEW_H],
    layers: [{ name: 'play', z: 0.42, parallax: 1, finish: true }],
    stages: [{
      name: 'isle', paint(ctx) {
        const P = ctx.layers.play;
        const all = (/** @type {(x: number, y: number) => boolean} */ f) => shapeFn(0, 0, VIEW_W, VIEW_H, (x, y) => (f(x, y) ? 1 : 0));
        const ground = formFlat({ origin: [0, 0] });
        // The board is the floor seen from above: it faces the picture plane and takes light (occ 0).
        paintSurface(P, all((x, y) => at(x, y) === 0), ground,
          { ramp: DEEP, body: 5, pattern: patternOf('streaks', { cell: [38, 3], seed: seed + 1 }), wear: 0.2, seed: seed + 1, light: { reflect: 0.3, gloss: 0.55 } }, { z: Z.WALL });
        paintSurface(P, all((x, y) => at(x, y) === 1), ground,
          { ramp: SHAL, body: 6, pattern: patternOf('streaks', { cell: [26, 3], seed: seed + 2 }), wear: 0.25, seed: seed + 2, light: { reflect: 0.2, gloss: 0.45 } }, { z: Z.WALL });
        paintSurface(P, all((x, y) => at(x, y) === 2 && shore(x, y) > 3), ground,
          { ramp: SAND, body: 8, pattern: patternOf('grain', { cell: [18, 6], seed: seed + 3 }), wear: 0.35, seed: seed + 3 }, { z: Z.WALL });
        // wet sand at the water's edge: darker, a little glossy
        paintSurface(P, all((x, y) => at(x, y) === 2 && shore(x, y) <= 3), ground,
          { ramp: SAND, body: 5, pattern: patternOf('grain', { cell: [12, 4], seed: seed + 4 }), wear: 0.2, seed: seed + 4, light: { gloss: 0.35 } }, { z: Z.WALL });
        // the cliff faces: a plane facing the viewer (down the picture), sand strata in courses, darker toward the foot
        paintSurface(P, all((x, y) => cl(x, y) > 0 && cl(x, y) <= 3), formPlane({ origin: [0, 0], pitch: -55 }),
          { ramp: SAND, body: 6, pattern: patternOf('courses', { cell: [11, 2], seed: seed + 11 }), wear: 0.45, seed: seed + 11 }, { z: Z.WALL - 0.008 });
        paintSurface(P, all((x, y) => cl(x, y) > 3), formPlane({ origin: [0, 0], pitch: -70 }),
          { ramp: SAND, body: 3, pattern: patternOf('courses', { cell: [9, 2], seed: seed + 12 }), wear: 0.5, seed: seed + 12, light: { gloss: 0.3 } }, { z: Z.WALL - 0.008 });
        // the lip: one light px row where the top turns over into the face
        P.brush({ z: Z.WALL - 0.009, occ: 0 });
        for (let y = 0; y < VIEW_H; y++) for (let x = 0; x < VIEW_W; x++) if (cl(x, y) === 1 && valueNoise(x * 0.4, y, seed + 13) > 0.3) P.put(x, y, SAND[10]);
        // foam: the one px line where shallow water meets sand, broken where noise says
        P.brush({ z: Z.WALL - 0.01, occ: 0 });
        for (let y = 0; y < VIEW_H; y++) for (let x = 0; x < VIEW_W; x++) {
          if (at(x, y) === 2 || cl(x, y)) continue;
          const under = cl(x, y - 1) > 0;                    // the wash at the foot of a cliff
          const near = at(x - 1, y) === 2 || at(x + 1, y) === 2 || at(x, y + 1) === 2 || cl(x - 1, y) > 0 || cl(x + 1, y) > 0;
          if ((under || near) && valueNoise(x * 0.3, y * 0.3, seed + 9) > (under ? 0.25 : 0.4)) P.put(x, y, under ? FOAM[2] : FOAM[1]);
          else if (cl(x, y - 2) > 0 || cl(x, y - 3) > 0) P.put(x, y, at(x, y) === 1 ? SHAL[3] : DEEP[2]);   // the cliff's shade on the water
        }
        // shallow-to-deep drop: a darker px band on the deep side
        for (let y = 0; y < VIEW_H; y++) for (let x = 0; x < VIEW_W; x++) {
          if (at(x, y) !== 0 || cl(x, y)) continue;
          if (at(x, y - 1) === 1 || at(x, y - 2) === 1) P.put(x, y, DEEP[3]);
        }

        // coral heads in the shallows, on tiles the rules call shallow (decoration: they block nothing)
        const H = tiles.length, W = tiles[0].length;
        for (let ty = 0; ty < H; ty++) for (let tx = 0; tx < W; tx++) {
          if (tiles[ty][tx] !== 'shallow') continue;
          const n = hash1(tx * 31 + ty * 7, seed) < 0.55 ? 1 + Math.floor(hash1(tx + ty * 5, seed + 3) * 2) : 0;
          for (let i = 0; i < n; i++) {
            const cx = B.bx + tx * B.tw + 5 + Math.round(hash1(tx + ty * 13 + i * 101, seed + 5) * (B.tw - 10));
            const cy = B.by + ty * B.th + 4 + Math.round(hash1(tx * 3 + ty + i * 57, seed + 6) * (B.th - 8));
            const rx = 2 + Math.round(hash1(i + tx, seed + 7) * 2), ry = Math.max(2, rx - 1);
            const kelp = hash1(tx * 7 + ty * 11 + i, seed + 8) < 0.4;   // some heads are weed, not coral
            paintSurface(P, shapeEllipse(cx, cy, rx, ry), formRound({ of: 'dome', box: [cx - rx, cy - ry, rx * 2 + 1, ry * 2 + 1] }),
              { ramp: kelp ? KELP : CORAL, body: kelp ? 3 : 4, pattern: patternOf('clumps', { cell: [2, 2], seed: seed + i }), seed: seed + i }, { z: Z.WALL - 0.02 });
          }
        }
        // rocks: boulders that keep their own light and throw a shadow (form casters)
        for (let ty = 0; ty < H; ty++) for (let tx = 0; tx < W; tx++) {
          const t = tiles[ty][tx];
          const x0 = B.bx + tx * B.tw, y0 = B.by + ty * B.th;
          if (t === 'rock') {
            // standing boulders: their foot in the cell, their bulk rising above it (three-quarter view)
            const big = [x0 + 4, y0 - 7, B.tw - 10, B.th + 3], small = [x0 + B.tw - 13, y0 + B.th - 13, 10, 10];
            for (const b of [big, small]) {
              const s = shapeEllipse(b[0] + b[2] / 2, b[1] + b[3] / 2, b[2] / 2, b[3] / 2);
              paintSurface(P, s, formRound({ of: 'sphere', box: b }),
                { ramp: ROCK, body: 5, pattern: patternOf('cells', { cell: [6, 5], seed: seed + tx }), wear: 0.4, occ: OCC_CAST, seed: seed + tx + ty }, { z: Z.PROP });
            }
          }
          if (t === 'post') {
            // a wooden lantern post: a round pole on a stone foot; the lantern's glass is drawn live (lit or not)
            const cx = x0 + (B.tw >> 1);
            const foot = shapeEllipse(cx, y0 + B.th - 5, 6, 3);
            paintSurface(P, foot, formRound({ of: 'dome', box: [cx - 6, y0 + B.th - 8, 13, 6] }), { ramp: ROCK, body: 6, seed }, { z: Z.PROP });
            const pole = [cx - 1, y0 - 4, 3, B.th - 4];
            paintSurface(P, shapeRect(pole[0], pole[1], pole[2], pole[3]), formRound({ of: 'cylinder', box: pole }), { ramp: WOOD, body: 3, seed }, { z: Z.PROP - 0.01 });
            P.brush({ z: Z.PROP - 0.02, occ: 0 });
            P.rect(cx - 4, y0 - 7, 9, 2, WOOD[1]);   // the cap
            P.rect(cx - 3, y0 - 5, 7, 1, WOOD[2]);
            P.rect(cx - 3, y0 + 2, 7, 1, WOOD[2]);   // the base of the cage
          }
        }
        P.brush({ z: Z.WALL, occ: 0, emis: 0 });
        bakeOcclusion(P);
      },
    }],
  });
}

// ---- light: a cool moon high to the upper left, almost no ambient; the lanterns do the rest
const KEY = keyLight({ azimuth: 120, elevation: 55, color: [0.45, 0.58, 0.9], intensity: 0.42 });
const ENV = mergeEnv({
  palette: 'isle',
  sky: { top: [0.01, 0.012, 0.02], bottom: [0.02, 0.03, 0.05] },
  ambient: { near: [0.05, 0.07, 0.12], far: [0.05, 0.07, 0.12] },
  gi: { sky: [0.03, 0.04, 0.07], skyBelow: 0.2, emissiveGain: 2 },
  bloom: { threshold: 0.9, intensity: 0.9, radius: 7, halo: 0.08, quant: 0.05, glow: { gain: 1.3, radius: 7, window: 9 } },
  lights: { wobble: 0.15, dither: 0.02 },
  grade: { dither: 0.04, ditherFar: 0 },
  litClamp: 0.58, emissiveGain: 0.5,
}, KEY);

/**
 * Start the night island on `canvas`. `read()` is called once per frame for what changed: the lit posts and where
 * every lantern is right now (a carried lantern moves with its bearer).
 * @param {HTMLCanvasElement} canvas @param {Board} board @param {string[][]} tiles @param {() => SceneState} read
 */
export async function startIsland(canvas, board, tiles, read) {
  const kind = classify(tiles, board, 7), baked = bake(tiles, board, 7, kind);
  const posts = [];
  for (let y = 0; y < tiles.length; y++) for (let x = 0; x < tiles[0].length; x++) if (tiles[y][x] === 'post') posts.push([x, y]);
  const glass = { z: Z.PROP - 0.03, occ: 0, emis: 0 }, glassLit = { z: Z.PROP - 0.03, occ: 0, emis: 235 };
  const app = await createApp({
    canvas, width: VIEW_W, height: VIEW_H, seed: 7, pointer: false,
    scenes: {
      isle: (/** @type {any} */ a) => ({
        camera: { x: 0, y: 0 },
        enter() {
          a.renderer?.setEnvironment(ENV);
          a.renderer?.preloadPalette('isle');
          a.setLayers(baked);
        },
        update() {},
        render(/** @type {any} */ r) {
          const s = read();
          const t = s.t;
          // lantern glass on every post: dark iron when out, a warm emissive core when lit (with a slow flicker)
          for (const [x, y] of posts) {
            const cx = board.bx + x * board.tw + (board.tw >> 1), y0 = board.by + y * board.th;
            const on = s.lit.has(`${x},${y}`);
            r.batch.style(on ? glassLit : glass);
            r.batch.rect(cx - 2, y0 - 5, 5, 7, on ? WARM[3] : ROCK[2]);
            if (on) r.batch.rect(cx - 1, y0 - 4, 3, 5, WARM[4]);
          }
          let i = 0;
          for (const l of s.lights) {
            if (l.kind === 'post') {
              const f = 1 + 0.05 * Math.sin(t * 0.0031 + i * 1.7) + 0.03 * Math.sin(t * 0.011 + i);
              r.addLight({ x: l.x, y: l.y, color: LAMP_LIN, intensity: 1.1 * f, radius: 112, kind: 'point', important: true, name: `post${i}` });
            } else if (l.kind === 'carried') {
              r.addLight({ x: l.x, y: l.y, color: LAMP_LIN, intensity: 0.9, radius: 96, kind: 'point', important: true, name: 'otter' });
              r.batch.style(glassLit);
              r.batch.rect(Math.round(l.x) - 1, Math.round(l.y) - 2, 3, 4, WARM[3]);
            } else {
              r.addLight({ x: l.x, y: l.y, color: [0.35, 0.55, 1.0], intensity: 0.5, radius: 34, kind: 'glow', name: 'jelly' });
            }
            i++;
          }
          // the sea moves: a few glints on deep water near the lights, whole px, stepping not sliding
          r.batch.style({ z: Z.WALL - 0.015, occ: 0, emis: 120 });
          const step = Math.floor(t / 260);
          for (let k = 0; k < 40; k++) {
            const gx = Math.floor(hash1(k * 17 + step * 3, 11) * VIEW_W), gy = Math.floor(hash1(k * 29 + step * 5, 12) * VIEW_H);
            if (kind[gy * VIEW_W + gx] < 2 && hash1(k, step) < 0.6) r.batch.rect(gx, gy, 2, 1, FOAM[1]);
          }
        },
        drawUi() {},
      }),
    },
    initial: 'isle',
  });
  app.start();
  return app;
}
