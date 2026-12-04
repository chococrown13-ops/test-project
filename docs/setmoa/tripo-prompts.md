# 셋모아 쑥쑥 — Tripo 3D 프롬프트

두 가지 화풍 중 하나를 골라 써요. 프롬프트는 영어가 더 잘 들어요.

- **A. 판타지 피규어:** 보내 준 Tripo 광고 같은 화풍이에요. 동물이 직업 옷과 무기를 갖춘 미니 피규어예요.
- **B. 몬스터형:** 포켓몬, 타이니팜 같은 화풍이에요. 옷 없이 몸에 원소가 드러나요.

## 쓰는 법

1. **Text to 3D:** [공통 문구] + [정령 문구]를 넣어요.
2. **Image to 3D:** 그림이 있으면 이쪽이 더 정확해요. Gemini로 만든 그림을 넣고, 아래 [공통 문구]만 붙여요.
3. **설정**
   - 텍스처: 켜고, HD를 써요.
   - 스타일: 기본으로 두고, "Cartoon"이 있으면 그걸 골라요.
   - 게임용으로 가볍게 하려면 Smart Low Poly나 Quad를 쓰고, 면은 1만~3만 개 정도로 해요.
4. **동작:** 걷기·공격 동작이 필요하면 Auto Rig에서 Biped(두 발)를 골라요.
5. **확인할 것:** 같은 정령의 ★1·★2·★3은 같은 동물로 보여야 해요. 처음엔 ★1만 몇 개 만들어 화풍부터 확인해요.

---

## A. 판타지 피규어 (광고 화풍)

### 공통 문구 A

```
Cute chibi animal hero figurine, big head and small body (2 heads tall), huge glossy black eyes with white highlights, small smiling mouth, soft fur texture, stylized PBR like a premium collectible toy, clean bright colours, standing pose facing forward, full body, on a small round green base, no background, game-ready character
```

### 직업별 옷

| 직업 | 붙이는 문구 |
|---|---|
| 수호자 | `wearing shiny knight armour and a blue cape, holding a big round shield` |
| 전사 | `wearing a leather adventurer outfit, holding a large wooden hammer` |
| 사수 | `wearing a green ranger cloak with hood, holding a wooden bow, quiver of arrows on the back` |
| 마법사 | `wearing a long starry wizard robe and pointed hat, holding a magic staff` |
| 암살자 | `wearing a dark ninja outfit with a scarf over the mouth, holding two short daggers` |

### 예시 (공통 문구 A 뒤에 붙여요)

- **화르미 ★1 (불 여우, 마법사)**
  `A baby orange fox, a small flame on its head and a flame at the tail tip, wearing a red wizard robe with ember patterns and a pointed hat, holding a small fire staff.`
- **뾰롱 ★1 (땅 고슴도치, 수호자)**
  `A baby brown hedgehog with soft spines, small pebbles in the spines, wearing stone-grey knight armour, holding a round stone shield.`
- **퐁당이 ★1 (물 우파루파, 사수)**
  `A baby light-blue axolotl with pink feathery gills, wearing a sea-blue ranger cloak, holding a bow made of coral with water-drop arrows.`
- **찰싹이 ★1 (바람 게코, 암살자)**
  `A baby mint-green gecko with huge golden eyes and round sticky toe pads, wearing a light ninja outfit with a white wind scarf, holding two leaf-shaped daggers.`
- **몽글이 ★1 (바람 양, 마법사)**
  `A baby lamb with fluffy cloud-white wool, wearing a sky-blue wizard robe with cloud patterns and a pointed hat, holding a staff topped with a small cloud.`
- **별냥이 ★1 (빛 고양이, 암살자)**
  `A navy-blue kitten with a golden star mark on its forehead, wearing a dark ninja outfit with star patterns, holding two golden star daggers.`

### 진화할 때 바꾸는 말 (같은 문장에서 이 부분만 바꿔요)

| 단계 | 바꿔 넣을 말 |
|---|---|
| ★1 | `A baby ...`, 작은 장비 |
| ★2 | `A young ...`, `bigger and braver, more detailed armour/robe, glowing element effects` |
| ★3 | `A grown ... hero`, `majestic, ornate gold-trimmed armour/robe, a crown or halo, strong element aura around it` |

---

## B. 몬스터형 (포켓몬, 타이니팜 화풍)

### 공통 문구 B

```
Cute round creature character for a monster-collecting mobile game, chubby rounded body, short limbs, big head, large glossy eyes with white highlights, rosy cheeks, simple clean shapes, smooth soft vinyl toy material, bright saturated colours, no clothes, element shown as body features, standing pose facing forward, full body, no base, no background, game-ready character
```

### 예시 (공통 문구 B 뒤에 붙여요)

- **화르미 ★1**
  `A baby fire fox, orange fur with a cream chest, a little flame on the forehead, a fluffy tail ending in a flame.`
- **화르미 ★2**
  `The same fox older: two flaming tails, small flame tufts on the cheeks.`
- **화르미 ★3**
  `The same fox fully grown: three flaming tails, a mane of fire, proud pose.`
- **뾰롱 ★1**
  `A baby earth hedgehog, round, cream face, brown spines with small pebbles stuck in them.`
- **퐁당이 ★1**
  `A baby water axolotl, light blue, pink feathery gills, holding a water droplet.`
- **찰싹이 ★1**
  `A baby wind gecko, mint green with darker spots, huge golden eyes, round sticky toe pads, a curled tail with a tiny wind swirl.`
- **엉금이 ★1**
  `A baby grass turtle, a leafy green shell with a small sprout on top, sleepy smile.`

---

## 피하는 말 (Negative prompt 칸이 있으면 넣어요)

```
realistic, scary, horror, thin limbs, long legs, human body, multiple characters, text, logo, extra limbs, messy geometry
```
