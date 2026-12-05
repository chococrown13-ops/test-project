// 동물원정대 M1: the units and the one test island. Pure data, no drawing.

export type Role = 'guard' | 'charger' | 'shooter' | 'keeper' | 'enemy';
export type Tile = 'land' | 'shallow' | 'deep' | 'rock' | 'post';

export interface UnitDef {
  id: string;
  name: string;
  role: Role;
  hp: number;
  atk: number;
  def: number;
  move: number;
  range: number; // attack reach in steps (1 = next to it)
  swim: boolean; // may enter deep water, no slow-down in shallow water
  light?: number; // carries a light of this radius (bright up to it, dusk one step further)
  ai?: 'hunter' | 'ambush' | 'dimmer' | 'inker';
  note: string;
}

export const ALLIES: UnitDef[] = [
  { id: 'crab', name: '꽃게', role: 'guard', hp: 32, atk: 7, def: 5, move: 3, range: 1, swim: true, note: '지키기: 옆 칸 선원이 받는 피해를 절반으로' },
  { id: 'otter', name: '수달', role: 'shooter', hp: 20, atk: 9, def: 1, move: 4, range: 3, swim: true, note: '세 칸 떨어진 적까지 조개를 던져요' },
  { id: 'seaotter', name: '해달', role: 'keeper', hp: 22, atk: 5, def: 2, move: 4, range: 1, swim: true, light: 2, note: '등불을 들고 다녀요. 해달 둘레가 밝고, 해달만 등불대를 켤 수 있어요' },
  { id: 'penguin', name: '펭귄', role: 'charger', hp: 24, atk: 10, def: 2, move: 5, range: 1, swim: true, note: '물에서 빨라요. 멀리서 달려와 공격하면 피해 +30%' },
];

export const ENEMIES: Record<string, UnitDef> = {
  crab: { id: 'dcrab', name: '심해 게', role: 'enemy', hp: 18, atk: 7, def: 3, move: 3, range: 1, swim: true, ai: 'hunter', note: '가까운 선원을 쫓아요' },
  moray: { id: 'moray', name: '곰치', role: 'enemy', hp: 14, atk: 9, def: 1, move: 4, range: 1, swim: true, ai: 'ambush', note: '어둠 속에서 기다렸다 덮쳐요' },
  jelly: { id: 'jelly', name: '해파리', role: 'enemy', hp: 12, atk: 4, def: 0, move: 3, range: 1, swim: true, ai: 'dimmer', note: '켜진 등불대로 가서 불을 꺼요' },
  squid: { id: 'squid', name: '오징어', role: 'enemy', hp: 14, atk: 5, def: 1, move: 3, range: 2, swim: true, ai: 'inker', note: '먹물로 둘레를 어둡게 해요 (2차례)' },
};

// Coral island, 12 x 8. Legend: . land  ~ shallow  = deep  # rock  L lantern post
// Allies start on the left beach; the deep sea is on the right.
export const ISLAND = {
  name: '산호 섬',
  goal: '등불대 셋을 모두 밝히거나, 적을 모두 물리치세요',
  turns: 12,
  map: [
    '..~~==~~~===',
    '..L.#~~=====',
    '....#.~~L~==',
    '.....~~~~~~=',
    '..#..~~#.~~=',
    '....~~~...L=',
    '..~~~=~~..~=',
    '..~=====~~~=',
  ],
  allies: [[1, 2], [0, 4], [1, 5], [0, 3]] as [number, number][], // crab, otter, seaotter, penguin
  enemies: [
    ['crab', 9, 3], ['crab', 10, 6], ['moray', 7, 0], ['moray', 6, 5], ['jelly', 11, 1], ['squid', 11, 4],
  ] as [string, number, number][],
  tide: [['crab', 11, 2]] as [string, number, number][], // rises every third turn
};
