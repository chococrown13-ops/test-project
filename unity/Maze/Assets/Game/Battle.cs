// 미로 탈출 시제품: 영웅 편성 (앞줄 2, 뒷줄 3)과 AFK식 자동 전투.
// 미로에서 괴물과 붙으면 전투 화면으로 바뀜. 전투는 따로 45초, 그동안 미로 시간은 멈춤.
// 영웅 체력은 한 밤 동안 이어지고, 새 밤이 되면 다시 가득 참.
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MazeProto
{
    public sealed partial class MazeGame
    {
        // ================================================================= 데이터
        sealed class Def
        {
            public string id, name, role, ult, ultDesc; public float hp, atk, gap; public bool ranged;
        }
        static readonly Def[] Heroes =
        {
            new() { id = "guard",   name = "기사",   role = "막기",   hp = 150, atk = 5, gap = 1.1f, ult = "방패 벽",   ultDesc = "4초 동안 일행이 받는 피해 절반" },
            new() { id = "veteran", name = "전사",   role = "베기",   hp = 115, atk = 8, gap = 1.0f, ult = "회전 베기", ultDesc = "적 모두에게 공격력 2.5배" },
            new() { id = "bandit",  name = "도적",   role = "급소",   hp = 90,  atk = 7, gap = .7f,  ult = "급소 찌르기", ultDesc = "체력이 가장 낮은 적에게 5배" },
            new() { id = "elf",     name = "궁수",   role = "활",     hp = 80,  atk = 7, gap = .9f,  ult = "화살비",    ultDesc = "적 모두에게 공격력 2배", ranged = true },
            new() { id = "mage",    name = "마법사", role = "불꽃",   hp = 75,  atk = 9, gap = 1.3f, ult = "불덩이",    ultDesc = "대상에게 4배, 나머지에게 1.5배", ranged = true },
            new() { id = "elder",   name = "치유사", role = "회복",   hp = 85,  atk = 4, gap = 1.2f, ult = "치유의 빛", ultDesc = "일행 모두 최대 체력의 30% 회복", ranged = true },
        };
        static readonly Def[] Foes =
        {
            new() { id = "slime", name = "슬라임",   hp = 175, atk = 5.4f, gap = 1.2f },   // 모의 전투로 맞춤: 한 판 9~19초, 5밤부터 벽
            new() { id = "wolf",  name = "늑대인간", hp = 155, atk = 9,    gap = .8f },
            new() { id = "imp",   name = "임프",     hp = 120, atk = 7.2f, gap = 1.1f, ranged = true },
            new() { id = "thorn", name = "가시덩굴", hp = 240, atk = 7.2f, gap = 1.3f },
            new() { id = "bones", name = "해골",     hp = 200, atk = 7.2f, gap = 1.0f },
            new() { id = "golem", name = "바위 골렘", hp = 570, atk = 14,   gap = 1.6f },
        };
        const float BattleTime = 45;

        sealed class Hero { public Def def; public float hp; }
        readonly Hero[] party = new Hero[5];                 // 0·1 앞줄, 2·3·4 뒷줄
        readonly List<Hero> roster = Heroes.Select(d => new Hero { def = d, hp = d.hp }).ToList();
        int Alive => party.Count(h => h != null && h.hp > 0);
        int Placed => party.Count(h => h != null);

        void DefaultParty()
        {
            string[] ids = { "guard", "veteran", "elf", "mage", "elder" };
            for (int i = 0; i < 5; i++) party[i] = roster.First(h => h.def.id == ids[i]);
        }
        void HealParty() { foreach (var h in roster) h.hp = h.def.hp; }

        // ================================================================= 편성 (밤 시작 카드)
        RectTransform[] slotRts = new RectTransform[5]; RectTransform ghost; bool formDirty;

        void StartCard()
        {
            playing = false; Clear(overlay); overlay.gameObject.SetActive(true);
            Text(overlay, $"{night}번째 밤", 0, 90, 1080, 110, 88, Gold, true, TextAlignmentOptions.Center);
            Text(overlay, $"미로 시간 {Mathf.CeilToInt(timeLimit)}초 · 전투는 한 번에 {BattleTime:0}초 (그동안 미로 시간은 멈춤)\n괴물과 마주치면 일행이 자동으로 싸워요", 60, 210, 960, 110, 30, Ink, false, TextAlignmentOptions.Center);
            // 배치판
            var board = Rounded(Box(overlay, 60, 340, 960, 640, Hex("#e9dfc8"), "board"));
            Text(board, "앞줄", 30, 24, 200, 50, 34, Dim, true);
            Text(board, "뒷줄", 30, 324, 200, 50, 34, Dim, true);
            for (int i = 0; i < 5; i++)
            {
                bool front = i < 2; float x = front ? 250 + i * 240 : 130 + (i - 2) * 240, y = front ? 30 : 330;
                slotRts[i] = Slot(board, i, x, y);
            }
            Text(overlay, "끌어서 넣고 빼요 · 누르면 빈칸에 넣거나 빼기", 0, 995, 1080, 50, 28, Dim, false, TextAlignmentOptions.Center);
            // 대기 영웅
            for (int k = 0; k < roster.Count; k++)
            {
                var h = roster[k]; bool used = party.Contains(h);
                float x = 60 + (k % 3) * 324, y = 1065 + (k / 3) * 250;
                var card = Rounded(Box(overlay, x, y, 300, 230, used ? Hex("#ddd3bd") : Hex("#fffaf0"), "card")); card.GetComponent<Image>().raycastTarget = true;
                var face = Face(card, h.def.id, 18, 14, 132, 156); if (used) face.color = new Color(1, 1, 1, .35f);
                Text(card, h.def.name, 156, 30, 140, 56, 40, used ? Dim : Ink, true);
                Text(card, h.def.ranged ? "뒤에서" : "앞에서", 156, 88, 140, 40, 26, Dim);
                Text(card, h.def.ult, 18, 172, 270, 44, 26, used ? Dim : Gold, true);
                if (!used) Draggable(card, h, -1);
            }
            Btn(overlay, Placed > 0 ? "미로로 들어가기" : "영웅을 한 명 이상 넣어요", 240, 1610, 600, 150, () =>
            {
                if (Placed == 0) return;
                overlay.gameObject.SetActive(false); playing = true; Sfx("wave", .6f);
            }, Placed > 0 ? Hex("#f2a83f") : Hex("#ddd3bd"), 44);
        }

        RectTransform Slot(RectTransform board, int i, float x, float y)
        {
            var s = Rounded(Box(board, x, y, 210, 270, Hex("#f6efe0"), "slot" + i)); s.GetComponent<Image>().raycastTarget = true;
            var h = party[i];
            if (h == null) { Text(s, "빈칸", 0, 100, 210, 60, 32, Hex("#b9ab8e"), true, TextAlignmentOptions.Center); return s; }
            Face(s, h.def.id, 22, 14, 166, 196);
            Text(s, h.def.name, 0, 212, 210, 50, 36, Ink, true, TextAlignmentOptions.Center);
            Draggable(s, h, i);
            return s;
        }

        /// <summary>영웅 그림 첫 칸 (대기 자세).</summary>
        Image Face(Transform p, string id, float x, float y, float w, float h)
        {
            var img = Box(p, x, y, w, h, Color.white, "face").GetComponent<Image>(); img.sprite = Frames(id)[0]; img.preserveAspect = true; return img;
        }

        void Draggable(RectTransform rt, Hero h, int fromSlot)
        {
            var d = rt.gameObject.AddComponent<DragItem>();
            d.click = () =>
            {
                if (fromSlot >= 0) party[fromSlot] = null;
                else { int e = System.Array.IndexOf(party, null); if (e < 0) { Say("빈칸이 없어요"); return; } party[e] = h; }
                Sfx("tap", .4f); formDirty = true;
            };
            d.begin = e =>
            {
                ghost = Box(overlay, 0, 0, 170, 200, new Color(1, 1, 1, 0), "ghost");
                var f = Face(ghost, h.def.id, 0, 0, 170, 200); f.color = new Color(1, 1, 1, .85f);
                d.drag(e);
            };
            d.drag = e =>
            {
                if (ghost == null) return;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, e.position, null, out var lp);
                ghost.anchoredPosition = new Vector2(lp.x - 85, lp.y + 100);
            };
            d.end = e =>
            {
                if (ghost != null) Destroy(ghost.gameObject);
                int to = -1; for (int i = 0; i < 5; i++) if (RectTransformUtility.RectangleContainsScreenPoint(slotRts[i], e.position, null)) to = i;
                if (to >= 0) { var old = party[to]; party[to] = h; if (fromSlot >= 0) party[fromSlot] = old; Sfx("drop", .5f); }
                else if (fromSlot >= 0) { party[fromSlot] = null; Sfx("tap", .4f); }   // 판 밖으로 끌면 빼기
                formDirty = true;
            };
        }

        // ================================================================= 전투
        sealed class Unit
        {
            public Def def; public Hero hero; public bool mine; public float hp, max, atk, cd, energy, anim, hurt, dead;
            public RectTransform rt; public Image img, hpFill, enFill; public Sprite[] fr; public Vector2 home, lungeTo;
            public Image cardGlow; public RectTransform card;
        }
        readonly List<Unit> units = new();
        readonly List<(RectTransform rt, Vector2 a, Vector2 b, float t, System.Action hit)> shots = new();
        RectTransform arena; TextMeshProUGUI bTimeText, speedText, autoText, bannerText; Image flashImg;
        bool inBattle, autoUlt = true; float bTime, speed = 1, shieldT, endT; int battleState;   // 0 싸우는 중, 1 이김, 2 짐
        Mon battleMon;

        void StartBattle(Mon m)
        {
            inBattle = true; battleMon = m; held = null; queued = null; bigMap.gameObject.SetActive(false);
            bTime = BattleTime; shieldT = 0; battleState = 0; endT = 0;
            BuildArena();
            Sfx("wave", .6f);
        }

        void BuildArena()
        {
            if (arena != null) Destroy(arena.gameObject);
            units.Clear(); shots.Clear();
            arena = Box(root, 0, 0, 1080, 1920, Hex("#f6efe0"), "arena"); arena.GetComponent<Image>().raycastTarget = true;
            arena.SetSiblingIndex(overlay.GetSiblingIndex());   // 결과 화면보다는 아래
            // 싸움터 그림 (밝은 숲)
            var bg = new GameObject("bg", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); var br = bg.rectTransform; br.SetParent(arena, false);
            br.anchorMin = br.anchorMax = new Vector2(0, 1); br.pivot = new Vector2(0, 1); br.anchoredPosition = new Vector2(0, -150); br.sizeDelta = new Vector2(1080, 1130);
            bg.texture = Resources.Load<Texture2D>("Art/battle/fb0"); bg.uvRect = new Rect(.06f, 0, .88f, 1); bg.raycastTarget = false;
            // 위 띠
            var top = Box(arena, 0, 0, 1080, 150, Hex("#f6efe0"));
            Text(top, $"전투 · {night}번째 밤", 36, 18, 400, 56, 40, Gold, true);
            int ms = Mathf.CeilToInt(timeLeft);
            Text(top, $"미로 시간 {ms / 60}:{ms % 60:00} 멈춤", 36, 82, 500, 46, 28, Dim, true);
            bTimeText = Text(top, "", 340, 10, 400, 90, 72, Ink, true, TextAlignmentOptions.Center);
            speedText = SmallBtn(top, "", 770, 20, 140, 100, () => { speed = speed == 1 ? 2 : 1; Sfx("tap", .4f); });
            autoText = SmallBtn(top, "", 920, 20, 140, 100, () => { autoUlt = !autoUlt; Sfx("tap", .4f); });
            Box(arena, 0, 150, 1080, 6, Hex("#e0b84a"));
            // 적 무리
            int n = Mathf.Clamp(2 + night / 2 + Random.Range(0, 2), 2, 5);
            float k = 1 + .15f * (night - 1);
            var pick = new List<Def>();
            for (int i = 0; i < n; i++) pick.Add(Foes[Random.Range(0, 5)]);
            if (night >= 3 && Random.value < .35f) pick[0] = Foes[5];   // 가끔 골렘
            for (int i = 0; i < n; i++)
            {
                bool front = i < 2 && n > 2 || i < 1; int col; float x, y;
                if (n <= 2) { x = n == 1 ? 540 : 380 + i * 320; y = 700; }
                else if (i < 2) { x = 380 + i * 320; y = 700; }
                else { col = i - 2; x = n == 3 ? 540 : n == 4 ? 380 + col * 320 : 220 + col * 320; y = 470; }
                var d = pick[i];
                AddUnit(d, null, false, new Vector2(x, y), d.hp * k, d.atk * k, d.id == "golem" ? 1.25f : 1f);
            }
            // 우리 일행
            for (int i = 0; i < 5; i++)
            {
                var h = party[i]; if (h == null) continue;
                var pos = i < 2 ? new Vector2(380 + i * 320, 960) : new Vector2(220 + (i - 2) * 320, 1200);
                var u = AddUnit(h.def, h, true, pos, h.def.hp, h.def.atk, 1);
                u.hp = h.hp; if (u.hp <= 0) u.dead = 1;
            }
            // 영웅 카드 (아래)
            var cards = party.Where(h => h != null).ToList();
            float cw = 196, gapx = (1080 - cw * 5) / 6f;
            int ci = 0;
            foreach (var u in units.Where(u => u.mine))
            {
                float x = gapx + ci * (cw + gapx); ci++;
                var c = Rounded(Box(arena, x, 1320, cw, 300, Hex("#fffaf0"), "card")); c.GetComponent<Image>().raycastTarget = true;
                u.card = c;
                u.cardGlow = Rounded(Box(c, -8, -8, cw + 16, 316, new Color(1, .8f, .3f, 0), "glow")).GetComponent<Image>(); u.cardGlow.transform.SetAsFirstSibling();
                Face(c, u.def.id, 28, 10, 140, 166);
                Text(c, u.def.name, 0, 176, cw, 46, 34, Ink, true, TextAlignmentOptions.Center);
                Bar(c, 16, 228, cw - 32, 22, Hex("#5fb35a"), out u.hpFill);
                Bar(c, 16, 258, cw - 32, 16, Hex("#f2b23a"), out u.enFill);
                var uu = u; c.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (uu.energy >= 100 && uu.dead == 0 && battleState == 0) Ult(uu); });
            }
            Text(arena, "기력이 차면 궁극기 · 자동을 끄면 카드를 눌러 직접", 0, 1650, 1080, 50, 28, Dim, false, TextAlignmentOptions.Center);
            flashImg = Box(arena, 0, 156, 1080, 1130, new Color(1, 1, 1, 0)).GetComponent<Image>();
            bannerText = Text(arena, "", 0, 600, 1080, 130, 84, Color.white, true, TextAlignmentOptions.Center);
            bannerText.outlineWidth = .25f; bannerText.outlineColor = new Color32(60, 40, 20, 255);
            Banner($"{units.Count(u => !u.mine)}마리와 전투!", Gold);
        }

        Unit AddUnit(Def d, Hero h, bool mine, Vector2 foot, float hp, float atk, float scale)
        {
            var u = new Unit { def = d, hero = h, mine = mine, hp = hp, max = mine ? d.hp : hp, atk = atk, cd = .6f + Random.value * .6f, home = foot, fr = Frames(d.id) };
            float w = 66 * 3 * scale, hh = 78 * 3 * scale;
            u.rt = Box(arena, foot.x - w / 2, foot.y - hh, w, hh, new Color(0, 0, 0, 0), d.id);
            var sh = Box(u.rt, w * .2f, hh - 18, w * .6f, 30, new Color(0, 0, 0, .22f), "shadow"); sh.GetComponent<Image>().sprite = Circle();
            u.img = Box(u.rt, 0, 0, w, hh, Color.white, "img").GetComponent<Image>(); u.img.sprite = u.fr[0];
            Bar(u.rt, w * .2f, hh + 4, w * .6f, 14, mine ? Hex("#5fb35a") : Hex("#e0604f"), out var f);
            f.transform.parent.name = mine ? "fieldbar" : "bar"; if (!mine) u.hpFill = f;
            units.Add(u); return u;
        }

        void Bar(Transform p, float x, float y, float w, float h, Color c, out Image fill)
        {
            var back = Box(p, x, y, w, h, new Color(0, 0, 0, .35f), "bar");
            fill = Box(back, 2, 2, w - 4, h - 4, c, "fill").GetComponent<Image>(); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 1;
        }

        TextMeshProUGUI SmallBtn(Transform p, string label, float x, float y, float w, float h, System.Action click)
        {
            var rt = Rounded(Box(p, x, y, w, h, Hex("#d7e6f7"), "button")); rt.GetComponent<Image>().raycastTarget = true;
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
            return Text(rt, label, 0, 0, w, h, 30, Ink, true, TextAlignmentOptions.Center);
        }

        void Banner(string s, Color c) { bannerText.text = s; bannerText.color = c; bannerAt = Time.time; }
        float bannerAt;

        // ---- 매 프레임
        void BattleTick(float rawDt)
        {
            if (arena == null) return;
            float dt = rawDt * speed;
            if (battleState == 0)
            {
                bTime -= dt; shieldT -= dt;
                foreach (var u in units)
                {
                    if (u.dead > 0) continue;
                    u.cd -= dt;
                    if (u.cd <= 0) { u.cd = u.def.gap; Act(u); }
                    if (u.mine && autoUlt && u.energy >= 100) Ult(u);
                }
                for (int i = shots.Count - 1; i >= 0; i--)
                {
                    var s = shots[i]; s.t += dt / .28f; shots[i] = s;
                    s.rt.anchoredPosition = Vector2.Lerp(s.a, s.b, s.t) + new Vector2(0, Mathf.Sin(s.t * Mathf.PI) * 60);
                    if (s.t >= 1) { Destroy(s.rt.gameObject); shots.RemoveAt(i); s.hit(); }
                }
                if (units.Where(u => !u.mine).All(u => u.dead > 0)) { battleState = 1; endT = 1.4f; Banner("승리!", Gold); Sfx("win", .7f); }
                else if (units.Where(u => u.mine).All(u => u.dead > 0)) { battleState = 2; endT = 1.4f; Banner("일행이 쓰러졌어요", Red); Sfx("lose", .7f); }
                else if (bTime <= 0) { bTime = 0; battleState = 2; endT = 1.4f; Banner("전투 시간 끝", Red); Sfx("lose", .7f); }
            }
            else
            {
                endT -= rawDt;
                if (endT <= 0) { EndBattle(); return; }
            }
            // 모습
            foreach (var u in units)
            {
                u.anim = Mathf.Max(0, u.anim - dt / .38f); u.hurt = Mathf.Max(0, u.hurt - dt * 3);
                float a = 1 - u.anim; int f = u.anim <= 0 ? (int)(Time.time * 2 + u.home.x) % 2 : a < .35f ? 2 : a < .75f ? 3 : 0;
                if (u.hurt > .4f) f = 4;
                if (u.dead > 0) { u.dead = Mathf.Min(2, u.dead + rawDt); f = 4; }
                u.img.sprite = u.fr[f];
                var off = u.anim > 0 && !u.def.ranged ? (u.lungeTo - u.home) * .55f * Mathf.Sin(a * Mathf.PI) : Vector2.zero;
                var sz = u.rt.sizeDelta;
                u.rt.anchoredPosition = new Vector2(u.home.x - sz.x / 2 + off.x, -(u.home.y - sz.y + off.y));
                float alpha = u.dead > 0 ? Mathf.Max(u.mine ? .3f : 0, 1 - (u.dead - 1) * 1.5f) : 1;
                var tint = Color.Lerp(Color.white, new Color(1, .45f, .45f), u.hurt);
                if (u.mine && shieldT > 0) tint = Color.Lerp(tint, new Color(.6f, .8f, 1f), .35f);
                tint.a = alpha; u.img.color = tint;
                if (u.hpFill != null) u.hpFill.fillAmount = Mathf.Lerp(u.hpFill.fillAmount, u.hp / u.max, 1 - Mathf.Exp(-12 * rawDt));
                if (u.mine)
                {
                    var fb = u.rt.Find("fieldbar/fill")?.GetComponent<Image>(); if (fb != null) fb.fillAmount = u.hp / u.max;
                    u.enFill.fillAmount = u.energy / 100f;
                    bool ready = u.energy >= 100 && u.dead == 0;
                    u.cardGlow.color = new Color(1, .78f, .25f, ready ? .55f + .45f * Mathf.Sin(Time.time * 8) : 0);
                    u.card.GetComponent<Image>().color = u.dead > 0 ? Hex("#d9cfbb") : Hex("#fffaf0");
                }
                if (u.dead > 0 && !u.mine) u.rt.Find("bar").gameObject.SetActive(false);
            }
            flashImg.color = new Color(1, 1, 1, Mathf.Max(0, flashImg.color.a - rawDt * 2.5f));
            float ba = Time.time - bannerAt; var bc = bannerText.color; bc.a = battleState != 0 ? 1 : Mathf.Clamp01(1.6f - ba); bannerText.color = bc;
            int s2 = Mathf.CeilToInt(bTime); bTimeText.text = $"{s2 / 60}:{s2 % 60:00}"; bTimeText.color = bTime < 10 ? Red : Ink;
            speedText.text = speed > 1 ? "2배속" : "1배속"; autoText.text = autoUlt ? "자동\n켬" : "자동\n끔";
        }

        Unit Target(Unit u)
        {
            var foes = units.Where(o => o.mine != u.mine && o.dead == 0).ToList(); if (foes.Count == 0) return null;
            if (u.def.ranged) return foes[Random.Range(0, foes.Count)];
            // 근접: 앞줄(가운데에 가까운 줄) 먼저, 그다음 가로로 가까운 쪽
            float frontY = u.mine ? foes.Max(o => o.home.y) : foes.Min(o => o.home.y);
            return foes.Where(o => Mathf.Abs(o.home.y - frontY) < 1).OrderBy(o => Mathf.Abs(o.home.x - u.home.x)).First();
        }

        void Act(Unit u)
        {
            if (u.def.id == "elder")   // 치유사: 다친 동료가 있으면 회복
            {
                var hurt = units.Where(o => o.mine && o.dead == 0 && o.hp < o.max * .85f).OrderBy(o => o.hp / o.max).FirstOrDefault();
                if (hurt != null) { u.anim = 1; Shoot(u, hurt, Hex("#8ee08a"), () => Heal(hurt, u.atk * 3)); u.energy = Mathf.Min(100, u.energy + 22); return; }
            }
            var t = Target(u); if (t == null) return;
            u.anim = 1; u.lungeTo = t.home;
            u.energy = Mathf.Min(100, u.energy + 22);
            if (u.def.ranged) Shoot(u, t, u.def.id == "mage" ? Hex("#c48cff") : u.def.id == "elf" ? Hex("#ffe27a") : Hex("#ff8a5c"), () => Hit(t, u.atk * Random.Range(.9f, 1.1f), u));
            else Hit(t, u.atk * Random.Range(.9f, 1.1f), u, .13f);
        }

        void Shoot(Unit from, Unit to, Color c, System.Action hit)
        {
            var dot = Box(arena, 0, 0, 34, 34, c, "shot"); dot.pivot = new Vector2(.5f, .5f); dot.GetComponent<Image>().sprite = Circle();
            var a = new Vector2(from.home.x, -(from.home.y - 120)); var b = new Vector2(to.home.x, -(to.home.y - 110));
            dot.anchoredPosition = a; shots.Add((dot, a, b, 0, hit));
            Sfx("shot", .35f);
        }

        void Hit(Unit t, float dmg, Unit by, float delay = 0)
        {
            if (delay > 0) { StartCoroutine(Later(delay, () => Hit(t, dmg, by))); return; }
            if (t.dead > 0 || battleState != 0) return;
            if (t.mine && shieldT > 0) dmg *= .5f;
            int d = Mathf.Max(1, Mathf.RoundToInt(dmg));
            t.hp -= d; t.hurt = 1; t.energy = Mathf.Min(100, t.energy + 8);
            Pop($"-{d}", t.mine ? Hex("#ff6b5e") : Color.white, new Vector2(t.home.x + Random.Range(-30, 30), t.home.y - 250), 70);
            Sfx(t.mine ? "hit" : "hit_big", .45f);
            if (t.hp <= 0) { t.hp = 0; t.dead = .01f; Sfx("ko", .5f); }
            if (t.hero != null) t.hero.hp = Mathf.Max(0, t.hp);
        }

        void Heal(Unit t, float amt)
        {
            if (t.dead > 0) return;
            int a = Mathf.RoundToInt(Mathf.Min(amt, t.max - t.hp)); if (a <= 0) return;
            t.hp += a; if (t.hero != null) t.hero.hp = t.hp;
            Pop($"+{a}", Hex("#7be07a"), new Vector2(t.home.x, t.home.y - 300), 64); Sfx("heal", .4f);
        }

        void Ult(Unit u)
        {
            u.energy = 0; u.anim = 1; flashImg.color = new Color(1, .95f, .7f, .55f);
            Banner($"{u.def.name} · {u.def.ult}", Hex("#ffe08a"));
            var foes = units.Where(o => !o.mine && o.dead == 0).ToList();
            switch (u.def.id)
            {
                case "guard": shieldT = 4; Sfx("shield", .7f); break;
                case "veteran": foreach (var o in foes) Hit(o, u.atk * 2.5f, u, .15f); Sfx("ult1", .7f); break;
                case "bandit": { var t = foes.OrderBy(o => o.hp).FirstOrDefault(); if (t != null) { u.lungeTo = t.home; Hit(t, u.atk * 5, u, .15f); } Sfx("ult2", .7f); break; }
                case "elf": foreach (var o in foes) Shoot(u, o, Hex("#ffe27a"), () => Hit(o, u.atk * 2, u)); Sfx("ult3", .6f); break;
                case "mage": { var t = Target(u); if (t != null) foreach (var o in foes) Shoot(u, o, Hex("#ff9a4a"), () => Hit(o, u.atk * (o == t ? 4 : 1.5f), u)); Sfx("boom", .7f); break; }
                case "elder": foreach (var o in units.Where(o => o.mine && o.dead == 0)) Heal(o, o.max * .3f); Sfx("heal", .8f); break;
            }
        }

        System.Collections.IEnumerator Later(float s, System.Action a) { yield return new WaitForSeconds(s / speed); a(); }

        void EndBattle()
        {
            int state = battleState;
            if (arena != null) Destroy(arena.gameObject); arena = null; units.Clear(); shots.Clear(); inBattle = false;
            if (state == 1)
            {
                if (battleMon != null) { Destroy(battleMon.sr.gameObject); mons.Remove(battleMon); }
                int got = Random.Range(2, 5); nightLoot += got; Say($"이겼어요 · 전리품 {got}개"); DrawMap();
            }
            else Result(false, false, Alive == 0 ? "일행이 모두 쓰러졌어요" : "전투 시간이 다 됐어요");
            battleMon = null;
        }

        // ---- 그림
        readonly Dictionary<string, Sprite[]> frameCache = new();
        Sprite[] Frames(string id)
        {
            if (frameCache.TryGetValue(id, out var f)) return f;
            var t = Resources.Load<Texture2D>("Art/units/" + id); t.filterMode = FilterMode.Point;
            int w = t.width / 5; f = new Sprite[5];
            for (int i = 0; i < 5; i++) f[i] = Sprite.Create(t, new Rect(i * w, 0, w, t.height), new Vector2(.5f, 0), 100);
            return frameCache[id] = f;
        }
    }

    /// <summary>누르기와 끌기를 함께 받는 카드 (편성용).</summary>
    public sealed class DragItem : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public System.Action click; public System.Action<PointerEventData> begin, drag, end;
        public void OnPointerClick(PointerEventData e) { if (!e.dragging) click?.Invoke(); }
        public void OnBeginDrag(PointerEventData e) => begin?.Invoke(e);
        public void OnDrag(PointerEventData e) => drag?.Invoke(e);
        public void OnEndDrag(PointerEventData e) => end?.Invoke(e);
    }
}
