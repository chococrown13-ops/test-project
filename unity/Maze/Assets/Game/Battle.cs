// 미로 탈출 시제품: 영웅 편성 (앞줄 2, 뒷줄 3)과 AFK식 자동 전투.
// 미로에서 괴물과 붙으면 전투 화면으로 바뀜. 전투는 따로 45초, 그동안 미로 시간은 멈춤.
// 영웅 체력은 한 밤 동안 이어지고, 새 밤이 되면 다시 가득 참.
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DemonKing.Logic;

namespace MazeProto
{
    public sealed partial class MazeGame
    {
        // ================================================================= 데이터: 영웅·기술·적은 마왕 게임 표(DemonKing.Logic.Data)를 그대로 씀
        // 영웅은 Lv 1 기술만: 기본 액티브(쿨타임마다 저절로)와 패시브(늘 켜짐), 궁극기는 기력이 차면.
        const float BattleTime = 45;
        public static float FoeHp = 4.5f, FoeAtk = .8f, NightStep = .1f, BigHp = .4f;   // 모의 전투로 맞춤 (docs/maze 기록)

        sealed class Hero
        {
            public UnitDef def; public float hp;
            public float Max => def.Hp * Data.AllyHp;
            public SkillDef Active => def.Learnset.Where(l => l.level <= 1).Select(l => Data.Skills[l.skill]).FirstOrDefault(k => !k.Passive);
            public IEnumerable<SkillDef> Passives => def.Learnset.Where(l => l.level <= 1).Select(l => Data.Skills[l.skill]).Where(k => k.Passive);
        }
        readonly Hero[] party = new Hero[5];                 // 0·1 앞줄, 2·3·4 뒷줄
        readonly List<Hero> roster = Data.Companions.Select(d => new Hero { def = d, hp = d.Hp * Data.AllyHp }).ToList();
        int Alive => party.Count(h => h != null && h.hp > 0);
        int Placed => party.Count(h => h != null);

        void DefaultParty()
        {
            string[] ids = { "guard", "captain", "mage", "imp", "sprite" };   // 브로크, 이그나 / 루미, 핌, 모아
            for (int i = 0; i < 5; i++) party[i] = roster.First(h => h.def.Id == ids[i]);
        }
        void HealParty() { foreach (var h in roster) h.hp = h.Max; }

        static string JobText(UnitDef d) => Names.Of(d.Job) + (d.Ranged ? " · 뒤" : " · 앞");

        // 밤이 깊을수록 센 적이 섞임
        static readonly string[][] FoePools =
        {
            new[] { "slime", "thorn", "archer", "frostwolf", "wisp", "bones" },
            new[] { "bandit", "crossbow", "remnant", "shade", "harpy", "bones", "wisp" },
            new[] { "cloudsprite", "angelguard", "angelarcher", "voidling", "riftmage", "edgeknight", "remnant" },
        };
        static readonly string[] BigFoes = { "golem", "ogre", "darkknight", "stormgolem", "riftbeast" };

        // ================================================================= 편성 (밤 시작 카드)
        RectTransform[] slotRts = new RectTransform[5]; RectTransform ghost; bool formDirty;

        void StartCard()
        {
            playing = false; Clear(overlay); overlay.gameObject.SetActive(true);
            Text(overlay, $"{night}번째 밤", 0, 50, 1080, 100, 80, Gold, true, TextAlignmentOptions.Center);
            Text(overlay, $"미로 시간 {Mathf.CeilToInt(timeLimit)}초 · 전투는 한 번에 {BattleTime:0}초 (그동안 미로 시간은 멈춤)\n괴물과 마주치면 일행이 자동으로 싸워요", 60, 160, 960, 100, 28, Ink, false, TextAlignmentOptions.Center);
            // 배치판
            var board = Rounded(Box(overlay, 60, 280, 960, 560, Hex("#e9dfc8"), "board"));
            Text(board, "앞줄", 26, 20, 200, 50, 32, Dim, true);
            Text(board, "뒷줄", 26, 296, 200, 50, 32, Dim, true);
            for (int i = 0; i < 5; i++)
            {
                bool front = i < 2; float x = front ? 280 + i * 220 : 170 + (i - 2) * 220, y = front ? 20 : 296;
                slotRts[i] = Slot(board, i, x, y);
            }
            Text(overlay, "끌어서 넣고 빼요 · 누르면 빈칸에 넣거나 빼기", 0, 850, 1080, 46, 26, Dim, false, TextAlignmentOptions.Center);
            // 대기 영웅 (마왕 게임 동료 모두)
            for (int k = 0; k < roster.Count; k++)
            {
                var h = roster[k]; bool used = party.Contains(h);
                float x = 60 + (k % 4) * 244, y = 905 + (k / 4) * 132;
                var card = Rounded(Box(overlay, x, y, 228, 120, used ? Hex("#ddd3bd") : Hex("#fffaf0"), "card")); card.GetComponent<Image>().raycastTarget = true;
                var face = Face(card, h.def.Id, 8, 10, 84, 100); if (used) face.color = new Color(1, 1, 1, .35f);
                Text(card, h.def.Name, 96, 14, 130, 46, 32, used ? Dim : Ink, true);
                Text(card, JobText(h.def), 96, 62, 130, 40, 22, Dim);
                if (!used) Draggable(card, h, -1);
            }
            Btn(overlay, Placed > 0 ? "미로로 들어가기" : "영웅을 한 명 이상 넣어요", 240, 1610, 600, 140, () =>
            {
                if (Placed == 0) return;
                overlay.gameObject.SetActive(false); playing = true; Sfx("wave", .6f);
            }, Placed > 0 ? Hex("#f2a83f") : Hex("#ddd3bd"), 42);
        }

        RectTransform Slot(RectTransform board, int i, float x, float y)
        {
            var s = Rounded(Box(board, x, y, 190, 250, Hex("#f6efe0"), "slot" + i)); s.GetComponent<Image>().raycastTarget = true;
            var h = party[i];
            if (h == null) { Text(s, "빈칸", 0, 96, 190, 60, 30, Hex("#b9ab8e"), true, TextAlignmentOptions.Center); return s; }
            Face(s, h.def.Id, 20, 8, 150, 180);
            Text(s, h.def.Name, 0, 192, 190, 48, 32, Ink, true, TextAlignmentOptions.Center);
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
                var f = Face(ghost, h.def.Id, 0, 0, 170, 200); f.color = new Color(1, 1, 1, .85f);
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
            public UnitDef def; public Hero hero; public bool mine, front; public float hp, max, atk, defv, cd, energy, anim, hurt, dead;
            public SkillDef active; public float skillCd, atkUp, defUp, lifesteal, thorns, shield, burnLeft, burnDps, stun, weak;
            public RectTransform rt; public Image img, hpFill, enFill; public Sprite[] fr; public Vector2 home, lungeTo;
            public Image cardGlow; public RectTransform card;
            public bool Big => def.Hp >= 900;
        }
        readonly List<Unit> units = new();
        readonly List<(RectTransform rt, Vector2 a, Vector2 b, float t, System.Action hit)> shots = new();
        RectTransform arena; TextMeshProUGUI bTimeText, speedText, autoText, bannerText; Image flashImg;
        bool inBattle, autoUlt = true; float bTime, speed = 1, endT; int battleState;   // 0 싸우는 중, 1 이김, 2 짐
        Mon battleMon;

        void StartBattle(Mon m)
        {
            inBattle = true; battleMon = m; held = null; queued = null; bigMap.gameObject.SetActive(false);
            bTime = BattleTime; battleState = 0; endT = 0;
            BuildArena();
            Sfx("wave", .6f);
        }

        /// <summary>이번 밤의 적 무리: 수는 2~5, 3밤부터 가끔 큰 적이 앞에 섬.</summary>
        List<string> PickFoes()
        {
            int n = Mathf.Clamp(2 + night / 2 + Random.Range(0, 2), 2, 5);
            var pool = FoePools[Mathf.Clamp((night - 1) / 2, 0, FoePools.Length - 1)];
            var list = new List<string>(); for (int i = 0; i < n; i++) list.Add(pool[Random.Range(0, pool.Length)]);
            if (night >= 3 && Random.value < .35f) list[0] = BigFoes[Mathf.Min(BigFoes.Length - 1, Random.Range(0, (night - 1) / 2 + 1))];
            // 원거리는 뒤로
            return list.OrderBy(id => Data.Enemies[id].Ranged ? 1 : 0).ToList();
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
            var ids = PickFoes(); int n = ids.Count;
            float k = 1 + NightStep * (night - 1);
            for (int i = 0; i < n; i++)
            {
                float x, y; bool front = n <= 2 || i < 2;
                if (n <= 2) { x = n == 1 ? 540 : 380 + i * 320; y = 700; }
                else if (i < 2) { x = 380 + i * 320; y = 700; }
                else { int col = i - 2; x = n == 3 ? 540 : n == 4 ? 380 + col * 320 : 220 + col * 320; y = 470; }
                var d = Data.Enemies[ids[i]]; bool big = d.Hp >= 900;
                var u = AddUnit(d, null, false, new Vector2(x, y), d.Hp * FoeHp * k * (big ? BigHp : 1), d.Atk * FoeAtk * k, big ? 1.25f : 1f);
                u.defv = d.Def; u.front = front;
                var sk = Data.EnemySkills.TryGetValue(d.Id, out var list) ? list : null; if (sk != null && sk.Length > 0) { u.active = sk[0]; u.skillCd = sk[0].Cooldown * .6f; }
            }
            // 우리 일행
            for (int i = 0; i < 5; i++)
            {
                var h = party[i]; if (h == null) continue;
                var pos = i < 2 ? new Vector2(380 + i * 320, 960) : new Vector2(220 + (i - 2) * 320, 1200);
                var u = AddUnit(h.def, h, true, pos, h.Max, h.def.Atk * Data.AllyAtk, 1);
                u.hp = h.hp; if (u.hp <= 0) u.dead = 1;
                u.defv = h.def.Def; u.front = i < 2;
                u.active = h.Active; if (u.active != null) u.skillCd = u.active.Cooldown * .5f;
                foreach (var ps in h.Passives)
                    switch (ps.Effect) { case Effect.AtkUp: u.atkUp += ps.Power; break; case Effect.DefUp: u.defUp += ps.Power; break; case Effect.Lifesteal: u.lifesteal += ps.Power; break; case Effect.Thorns: u.thorns += ps.Power; break; }
            }
            // 영웅 카드 (아래)
            float cw = 196, gapx = (1080 - cw * 5) / 6f;
            int ci = 0;
            foreach (var u in units.Where(u => u.mine))
            {
                float x = gapx + ci * (cw + gapx); ci++;
                var c = Rounded(Box(arena, x, 1320, cw, 300, Hex("#fffaf0"), "card")); c.GetComponent<Image>().raycastTarget = true;
                u.card = c;
                u.cardGlow = Rounded(Box(c, -8, -8, cw + 16, 316, new Color(1, .8f, .3f, 0), "glow")).GetComponent<Image>(); u.cardGlow.transform.SetAsFirstSibling();
                Face(c, u.def.Id, 28, 10, 140, 166);
                Text(c, u.def.Name, 0, 176, cw, 46, 32, Ink, true, TextAlignmentOptions.Center);
                Bar(c, 16, 228, cw - 32, 22, Hex("#5fb35a"), out u.hpFill);
                Bar(c, 16, 258, cw - 32, 16, Hex("#f2b23a"), out u.enFill);
                var uu = u; c.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (uu.energy >= 100 && uu.dead == 0 && battleState == 0) Ult(uu); });
            }
            Text(arena, "기력이 차면 궁극기 · 자동을 끄면 카드를 눌러 직접", 0, 1650, 1080, 50, 28, Dim, false, TextAlignmentOptions.Center);
            flashImg = Box(arena, 0, 156, 1080, 1130, new Color(1, 1, 1, 0)).GetComponent<Image>();
            bannerText = Text(arena, "", 0, 600, 1080, 130, 84, Color.white, true, TextAlignmentOptions.Center);
            bannerText.outlineWidth = .25f; bannerText.outlineColor = new Color32(60, 40, 20, 255);
        }

        Unit AddUnit(UnitDef d, Hero h, bool mine, Vector2 foot, float hp, float atk, float scale)
        {
            var u = new Unit { def = d, hero = h, mine = mine, hp = hp, max = hp, atk = atk, cd = .6f + Random.value * .6f, home = foot, fr = Frames(d.Id) };
            float w = 66 * 3 * scale, hh = 78 * 3 * scale;
            u.rt = Box(arena, foot.x - w / 2, foot.y - hh, w, hh, new Color(0, 0, 0, 0), d.Id);
            var sh = Box(u.rt, w * .2f, hh - 18, w * .6f, 30, new Color(0, 0, 0, .22f), "shadow"); sh.GetComponent<Image>().sprite = Circle();
            u.img = Box(u.rt, 0, 0, w, hh, Color.white, "img").GetComponent<Image>(); u.img.sprite = u.fr[0]; u.img.preserveAspect = true;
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
                bTime -= dt;
                foreach (var u in units)
                {
                    if (u.dead > 0) continue;
                    if (u.burnLeft > 0) { u.burnLeft -= dt; Hurt(null, u, u.burnDps * dt, true); if (u.dead > 0) continue; }
                    u.weak -= dt;
                    if (u.stun > 0) { u.stun -= dt; continue; }
                    u.cd -= dt; u.skillCd -= dt;
                    if (u.active != null && u.skillCd <= 0) { u.skillCd = u.active.Cooldown; u.anim = 1; Cast(u, u.active, false); u.energy = Mathf.Min(100, u.energy + 10); }
                    else if (u.cd <= 0) { u.cd = u.def.AtkInterval; Basic(u); }
                    if (u.mine && autoUlt && u.energy >= 100) Ult(u);
                }
                for (int i = shots.Count - 1; i >= 0; i--)
                {
                    var s = shots[i]; s.t += dt / .28f; shots[i] = s;
                    s.rt.anchoredPosition = Vector2.Lerp(s.a, s.b, s.t) + new Vector2(0, Mathf.Sin(s.t * Mathf.PI) * 60);
                    if (s.t >= 1) { Destroy(s.rt.gameObject); shots.RemoveAt(i); s.hit(); }
                }
                if (units.Where(u => !u.mine).All(u => u.dead > 0)) { battleState = 1; endT = 1.4f; Banner("승리!", Gold); Sfx("win", .7f); }
                else if (units.Where(u => u.mine).All(u => u.dead > 0)) { battleState = 2; endT = 1.4f; Sfx("lose", .7f); }
                else if (bTime <= 0) { bTime = 0; battleState = 2; endT = 1.4f; Sfx("lose", .7f); }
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
                var off = u.anim > 0 && !u.def.Ranged ? (u.lungeTo - u.home) * .55f * Mathf.Sin(a * Mathf.PI) : Vector2.zero;
                var sz = u.rt.sizeDelta;
                u.rt.anchoredPosition = new Vector2(u.home.x - sz.x / 2 + off.x, -(u.home.y - sz.y + off.y));
                float alpha = u.dead > 0 ? Mathf.Max(u.mine ? .3f : 0, 1 - (u.dead - 1) * 1.5f) : 1;
                var tint = Color.Lerp(Color.white, new Color(1, .45f, .45f), u.hurt);
                if (u.shield > 0) tint = Color.Lerp(tint, new Color(.6f, .8f, 1f), .35f);
                if (u.burnLeft > 0) tint = Color.Lerp(tint, new Color(1f, .6f, .3f), .3f);
                if (u.stun > 0) tint = Color.Lerp(tint, new Color(.6f, .6f, .75f), .5f);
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

        List<Unit> FoesOf(Unit u) => units.Where(o => o.mine != u.mine && o.dead == 0).ToList();
        List<Unit> FriendsOf(Unit u) => units.Where(o => o.mine == u.mine && o.dead == 0).ToList();

        /// <summary>근접은 앞줄부터 가로로 가까운 적, 원거리는 아무나 (마왕 게임처럼 원거리는 뒷줄도 침).</summary>
        Unit Target(Unit u)
        {
            var foes = FoesOf(u); if (foes.Count == 0) return null;
            if (u.def.Ranged) return foes[Random.Range(0, foes.Count)];
            var front = foes.Where(o => o.front).ToList(); if (front.Count == 0) front = foes;
            return front.OrderBy(o => Mathf.Abs(o.home.x - u.home.x)).First();
        }

        /// <summary>마왕 게임과 같은 피해 식: 공격 × 배율 × 60 / (60 + 방어).</summary>
        float Damage(Unit src, Unit dst, float power)
        {
            float atk = src.atk * Mathf.Max(.1f, 1 + src.atkUp + (src.weak > 0 ? -.25f : 0));
            float def = dst.defv * Mathf.Max(0, 1 + dst.defUp);
            return atk * power * 60f / (60f + def) * Random.Range(.92f, 1.08f);
        }

        void Basic(Unit u)
        {
            var t = Target(u); if (t == null) return;
            u.anim = 1; u.lungeTo = t.home;
            u.energy = Mathf.Min(100, u.energy + 20);
            float d = Damage(u, t, 1);
            if (u.def.Ranged) Shoot(u, t, u.mine ? Hex("#ffe27a") : Hex("#ff8a5c"), () => Hurt(u, t, d));
            else StartCoroutine(Later(.13f, () => Hurt(u, t, d)));
        }

        /// <summary>기술 하나를 씀 (액티브와 궁극기 모두). ult면 더 넓게·세게.</summary>
        void Cast(Unit u, SkillDef s, bool ult)
        {
            float p = s.Power; var foes = FoesOf(u); var friends = FriendsOf(u);
            Color col = u.mine ? Hex("#c48cff") : Hex("#ff8a5c");
            void Fire(Unit t, System.Action hit) { if (u.def.Ranged) Shoot(u, t, col, hit); else { u.lungeTo = t.home; StartCoroutine(Later(.13f, hit)); } }
            switch (s.Effect)
            {
                case Effect.Strike: { var t = Target(u); if (t != null) { float d = Damage(u, t, p); Fire(t, () => Hurt(u, t, d)); } break; }
                case Effect.Cleave: foreach (var t in foes) { var tt = t; float d = Damage(u, tt, p); Fire(tt, () => Hurt(u, tt, d)); } break;
                case Effect.Snipe: { var t = foes.OrderBy(o => o.hp).FirstOrDefault(); if (t != null) { float d = Damage(u, t, p); Fire(t, () => Hurt(u, t, d)); } break; }
                case Effect.Burn:
                    foreach (var t in ult ? foes.Take(2) : foes.Where(o => o == Target(u)).Take(1))
                    { var tt = t; float d = Damage(u, tt, p * .6f); Fire(tt, () => { Hurt(u, tt, d); tt.burnDps = Mathf.Max(tt.burnDps, u.atk * p * .15f); tt.burnLeft = 3; }); }
                    break;
                case Effect.Stun:
                    { var t = Target(u); if (t != null) { float d = Damage(u, t, p); Fire(t, () => { Hurt(u, t, d); if (t.dead == 0) t.stun = Mathf.Max(t.stun, (ult ? 2.2f : 1f) * (t.Big ? .5f : 1)); }); } break; }
                case Effect.Chill:
                    foreach (var t in ult ? foes.Take(2) : foes.Where(o => o == Target(u)).Take(1))
                    { var tt = t; float d = Damage(u, tt, p); Fire(tt, () => { Hurt(u, tt, d); tt.weak = 5; }); }
                    break;
                case Effect.Heal: { var t = friends.OrderBy(a => a.hp / a.max).FirstOrDefault(); if (t != null) Shoot(u, t, Hex("#8ee08a"), () => Heal(t, u.atk * p)); break; }
                case Effect.HealAll: foreach (var t in friends) { var tt = t; Heal(tt, u.atk * p); } break;
                case Effect.Shield:
                    {
                        var targets = ult ? friends.Where(a => a.front).ToList() : friends.Where(a => a.front).OrderBy(a => a.hp / a.max).Take(1).ToList();
                        if (targets.Count == 0) targets = friends.OrderBy(a => a.hp / a.max).Take(1).ToList();
                        foreach (var t in targets) t.shield += u.atk * p * 1.5f;
                        Sfx("shield", .5f); break;
                    }
            }
        }

        void Shoot(Unit from, Unit to, Color c, System.Action hit)
        {
            var dot = Box(arena, 0, 0, 30, 30, c, "shot"); dot.pivot = new Vector2(.5f, .5f); dot.GetComponent<Image>().sprite = Circle();
            var a = new Vector2(from.home.x, -(from.home.y - 120)); var b = new Vector2(to.home.x, -(to.home.y - 110));
            dot.anchoredPosition = a; shots.Add((dot, a, b, 0, hit));
            Sfx("shot", .3f);
        }

        void Hurt(Unit src, Unit dst, float amount, bool dot = false)
        {
            if (dst.dead > 0 || battleState != 0) return;
            if (dst.shield > 0) { var a = Mathf.Min(dst.shield, amount); dst.shield -= a; amount -= a; }
            dst.hp -= amount;
            if (!dot) { dst.hurt = 1; dst.energy = Mathf.Min(100, dst.energy + 6); Sfx(dst.mine ? "hit" : "hit_big", .4f); }
            if (src != null && !dot)
            {
                if (src.lifesteal > 0) Heal(src, amount * src.lifesteal, false);
                if (dst.thorns > 0 && !src.def.Ranged && src.dead == 0) { src.hp -= amount * dst.thorns; if (src.hp <= 0) Ko(src); else if (src.hero != null) src.hero.hp = src.hp; }
            }
            if (dst.hp <= 0) Ko(dst);
            if (dst.hero != null) dst.hero.hp = Mathf.Max(0, dst.hp);
        }

        void Ko(Unit u) { u.hp = 0; u.dead = .01f; u.shield = 0; u.burnLeft = 0; if (u.hero != null) u.hero.hp = 0; Sfx("ko", .5f); }

        void Heal(Unit t, float amt, bool sound = true)
        {
            if (t.dead > 0) return;
            t.hp = Mathf.Min(t.max, t.hp + amt); if (t.hero != null) t.hero.hp = t.hp;
            if (sound) Sfx("heal", .35f);
        }

        void Ult(Unit u)
        {
            var s = u.def.Ultimate; if (s == null) return;
            u.energy = 0; u.anim = 1; flashImg.color = new Color(1, .95f, .7f, .45f);
            Sfx(s.Effect == Effect.HealAll || s.Effect == Effect.Heal ? "heal" : s.Effect == Effect.Shield ? "shield" : "ult" + Random.Range(1, 4), .7f);
            Cast(u, s, true);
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
