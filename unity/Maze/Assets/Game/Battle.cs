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
        // 기술은 레벨까지 배운 것: 가장 늦게 배운 액티브(쿨타임마다 저절로)와 패시브 모두(늘 켜짐), 궁극기는 기력이 차면.
        // 영웅은 죽으면 영원히 죽음. 하루에 한 명씩 무작위로 옴 (죽었던 영웅이 Lv 1로 다시 올 수도).
        const float BattleTime = 45;
        public static float FoeHp = 4.5f, FoeAtk = .8f, NightStep = .1f, BigHp = .4f;   // 모의 전투로 맞춤 (docs/maze 기록)

        sealed class Hero
        {
            public UnitDef def; public float hp; public int lv = 1, xp; public float hpB, atkB, defB;   // 음식으로 오른 몫 (영구)
            float Lv => 1 + .06f * (lv - 1);
            public float Max => def.Hp * Data.AllyHp * Lv * (1 + hpB);
            public float Atk => def.Atk * Data.AllyAtk * Lv * (1 + atkB);
            public float Def => def.Def * (1 + defB);
            public int XpNeed => 20 * lv;
            IEnumerable<SkillDef> Learned => def.Learnset.Where(l => l.level <= lv).Select(l => Data.Skills[l.skill]);
            public SkillDef Active => Learned.LastOrDefault(k => !k.Passive);
            public IEnumerable<SkillDef> Passives => Learned.Where(k => k.Passive);
        }
        readonly Hero[] party = new Hero[5];                 // 0·1 앞줄, 2·3·4 뒷줄
        readonly List<Hero> roster = new();                  // 살아 있는 내 영웅
        int Alive => party.Count(h => h != null && h.hp > 0);
        int Placed => party.Count(h => h != null);

        /// <summary>편성 자리를 살아 있는 영웅으로 채움 (빈 자리만, 앞줄은 근접 먼저).</summary>
        void DefaultParty()
        {
            for (int i = 0; i < 5; i++) if (party[i] != null && !roster.Contains(party[i])) party[i] = null;
            foreach (var h in roster.OrderBy(h => h.def.Ranged ? 1 : 0))
            {
                if (party.Contains(h)) continue;
                int e = System.Array.IndexOf(party, null); if (e < 0) break; party[e] = h;
            }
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
            Text(overlay, $"{day}일째 밤", 0, 50, 1080, 100, 80, Gold, true, TextAlignmentOptions.Center);
            if (Count("torch") > 0)
                Btn(overlay, useTorch ? "횃불 들고 감" : "횃불 두고 감", 780, 40, 260, 90, () => { useTorch = !useTorch; Sfx("tap", .4f); formDirty = true; }, useTorch ? Hex("#f2c14e") : Hex("#ece0c4"), 30);
            Text(overlay, $"미로 깊이 {night} · 미로 시간 {Mathf.CeilToInt(timeLimit) + (useTorch ? 20 : 0)}초 · 전투는 한 번에 {BattleTime:0}초 (그동안 미로 시간은 멈춤)\n괴물과 마주치면 일행이 자동으로 싸워요", 60, 160, 960, 100, 28, Ink, false, TextAlignmentOptions.Center);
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
            Btn(overlay, "집으로", 60, 1640, 260, 130, () => { useTorch = false; ShowDay("home"); }, Hex("#ece0c4"), 40);
            Btn(overlay, Placed > 0 ? "미로로 들어가기" : "영웅을 한 명 이상 넣어요", 350, 1640, 670, 130, () =>
            {
                if (Placed == 0) return;
                if (useTorch && Count("torch") > 0) { Add(items, "torch", -1); timeLimit += 20; timeLeft += 20; } useTorch = false;
                overlay.gameObject.SetActive(false); playing = true; Sfx("wave", .6f); SaveGame();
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

        // ================================================================= 전투 (모습·효과는 마왕 게임 전투 화면과 같게)
        // 자리는 AFK식: 위에 적(앞 2·뒤 3), 아래 우리(앞 2·뒤 3). 원거리는 제자리에서 쏘고, 근접은 노리는 적 앞까지 달려가 붙어 싸움.
        // 궁극기는 기력이 차면. 글자는 "승리"만.
        static readonly Color GreenBar = Hex("#3c9b3c"), RedBar = Hex("#cf4a3f"), BlueBar = Hex("#4f9ae6");
        static readonly Color[] SceneSky = { Hex("#e9eef6"), Hex("#f2e2cf"), Hex("#e3efd2"), Hex("#eef4fa"), Hex("#e6e0d6"), Hex("#e4ecf4"), Hex("#e8e2f0"), Hex("#dceaff"), Hex("#f4f0ff"), Hex("#ece8f4"), Hex("#e8eef8") };
        static int ThemeOf(int night) => 2;   // 미로가 숲이라 전투 무대도 늘 숲 (마왕 게임 엘프의 숲 바탕)
        const float StageY = 210, RunSpeed = 300;

        sealed class Unit
        {
            public UnitDef def; public Hero hero; public bool mine; public float hp, max, atk, defv, atkT, moveT, energy;
            public SkillDef active; public float skillCd, atkUp, defUp, lifesteal, thorns, shield, burnLeft, burnDps, stun, weak;
            public bool front; public Vector2 home, lp; public FoeState foe; public Unit aim; public bool Alive => hp > 0;   // lp: 규칙상 자리 (무대 안, 상자 왼쪽 위)
            public bool Big => def.Hp >= 900;
            // 모습 (마왕 게임 UnitView와 같음)
            public RectTransform rt, bodyRt, hpRt, shRt; public Image body; public Sprite[] fr; public CanvasGroup g;
            public Vector2 pos, aimDir; public float atkUntil, hitUntil, flash, punch, knockAmt = 12, face = 1, deadAt = -1, seed; public Vector2 knockDir = Vector2.up; public bool walking;
            public Image cardGlow, hpFill, enFill; public RectTransform card;
        }
        sealed class FoeState { public string id; public float hp, max; }
        sealed class FxPop { public RectTransform rt; public float age, life, stop = 99, grow = 1; public Vector2 from, vel; public CanvasGroup g; public Sprite[] frames; public float fps; public Image img; }

        readonly List<Unit> units = new();
        readonly List<FxPop> fxPops = new();
        readonly List<(float at, System.Action act)> later = new();
        RectTransform arena, stage, fxRoot; TextMeshProUGUI bTimeText, speedText, autoText;
        bool inBattle, autoUlt = true; float bTime, speed = 1, endT, stopUntil, acc; int battleState;   // 0 싸우는 중, 1 이김, 2 짐
        Mon battleMon;
        const float Step = .05f;

        /// <summary>AFK식 자리 (무대 안 좌표, 유닛 상자 왼쪽 위). row 0 적 뒷줄, 1 적 앞줄, 2 우리 앞줄, 3 우리 뒷줄.</summary>
        static bool walled;   // 국경 요새 무대: 위아래가 성벽이라 줄을 안쪽으로 모음
        static Vector2 Spot(int row, int i, int count)
        {
            float cx = count == 1 ? 540 : count == 2 ? 380 + i * 320 : 220 + i * 320;
            float y = walled ? row switch { 0 => 60, 1 => 205, 2 => 355, _ => 505 }   // 위·아래 벽(무대 0~165, 690~) 위에 서지 않게
                             : row switch { 0 => 70, 1 => 250, 2 => 450, _ => 630 };
            return new Vector2(cx - 80, y);
        }
        /// <summary>근접이 서서 때리는 곳: 노리는 적 바로 앞 (조금 옆으로 비켜 겹치지 않게).</summary>
        static Vector2 Engage(Unit u, Unit t) => t.lp + new Vector2(Mathf.Clamp((u.home.x - t.home.x) * .5f, -100, 100), u.mine ? 125 : -125);
        static bool InRange(Unit u, Unit t) => u.def.Ranged || (Engage(u, t) - u.lp).magnitude < 14;
        Vector2 Center(Unit u) => u.pos + new Vector2(80, StageY + 80);   // 화면 좌표 (몸 가운데)

        void StartBattle(Mon m)
        {
            inBattle = true; battleMon = m; held = null; queued = null; bigMap.gameObject.SetActive(false);
            bTime = BattleTime; battleState = 0; endT = 0; acc = 0; later.Clear();
            BuildArena();
            Sfx("wave", .7f);
        }

        /// <summary>이번 밤의 적 무리: 수는 2~5, 3밤부터 가끔 큰 적이 앞에 섬.</summary>
        List<string> PickFoes()
        {
            int n = Mathf.Clamp(Mathf.Min(Placed, 1 + night / 2) + Random.Range(0, 2), 1, 5);   // 임시 난이도: 일행 수와 깊이에 맞춤 (사용자가 정할 예정)
            var pool = FoePools[Mathf.Clamp((night - 1) / 2, 0, FoePools.Length - 1)];
            var list = new List<string>(); for (int i = 0; i < n; i++) list.Add(pool[Random.Range(0, pool.Length)]);
            if (night >= 3 && Random.value < .35f) list[0] = BigFoes[Mathf.Min(BigFoes.Length - 1, Random.Range(0, (night - 1) / 2 + 1))];
            return list.OrderBy(id => Data.Enemies[id].Ranged ? 1 : 0).ToList();   // 원거리는 뒤로
        }

        void BuildArena()
        {
            if (arena != null) Destroy(arena.gameObject);
            units.Clear(); fxPops.Clear();
            int theme = ThemeOf(night); walled = theme == 5;
            arena = Box(root, 0, 0, 1080, 1920, SceneSky[theme], "arena"); arena.GetComponent<Image>().raycastTarget = true;
            arena.SetSiblingIndex(overlay.GetSiblingIndex());   // 결과 화면보다는 아래
            Text(arena, $"전투 · {night}번째 밤", 40, 30, 760, 60, 44, Gold, true);
            int ms = Mathf.CeilToInt(timeLeft);
            Text(arena, $"미로 시간 {ms / 60}:{ms % 60:00} 멈춤", 40, 88, 500, 44, 30, Dim);
            bTimeText = Text(arena, "", 640, 36, 400, 56, 40, Ink, true, TextAlignmentOptions.Right);
            // 무대: 마왕 게임 전투 바탕
            stage = Box(arena, 0, StageY, 1080, 980, Color.white, "stage");
            stage.gameObject.AddComponent<RectMask2D>();
            var ground = Resources.Load<Texture2D>("Art/battle/fb" + theme);
            if (ground != null) { ground.filterMode = FilterMode.Point; stage.GetComponent<Image>().sprite = Sprite.Create(ground, new Rect(0, 0, ground.width, ground.height), new Vector2(.5f, .5f)); }
            // 적 무리 (위에서 걸어 내려옴)
            // 적 무리: 처음 만나면 정하고, 전투 시간이 끝나 헤어졌던 무리는 남은 체력 그대로 다시 나옴
            float k = 1 + NightStep * (night - 1);
            if (battleMon.group == null) battleMon.group = PickFoes().Select(id => { var d = Data.Enemies[id]; float hp0 = d.Hp * FoeHp * k * (d.Hp >= 900 ? BigHp : 1); return new FoeState { id = id, hp = hp0, max = hp0 }; }).ToList();
            var left = battleMon.group.Where(f => f.hp > 0).ToList();
            int nf = left.Count, nFront = Mathf.Min(2, nf), nBack = nf - nFront;
            for (int i = 0; i < nf; i++)
            {
                var d = Data.Enemies[left[i].id];
                var u = new Unit { def = d, mine = false, hp = left[i].hp, max = left[i].max, atk = d.Atk * FoeAtk * k, defv = d.Def, foe = left[i] };
                u.front = i < nFront; u.home = u.front ? Spot(1, i, nFront) : Spot(0, i - nFront, nBack);
                var sk = Data.EnemySkills.TryGetValue(d.Id, out var list) ? list : null; if (sk != null && sk.Length > 0) { u.active = sk[0]; u.skillCd = sk[0].Cooldown * .6f; }
                AddUnit(u);
            }
            // 우리 일행: 앞줄 2 → 판 4번째 줄, 뒷줄 3 → 5번째 줄
            for (int i = 0; i < 5; i++)
            {
                var h = party[i]; if (h == null) continue;
                var u = new Unit { def = h.def, hero = h, mine = true, hp = h.hp, max = h.Max, atk = h.Atk, defv = h.Def };
                u.front = i < 2; u.home = u.front ? Spot(2, i, 2) : Spot(3, i - 2, 3);
                u.active = h.Active; if (u.active != null) u.skillCd = u.active.Cooldown * .5f;
                foreach (var ps in h.Passives)
                    switch (ps.Effect) { case Effect.AtkUp: u.atkUp += ps.Power; break; case Effect.DefUp: u.defUp += ps.Power; break; case Effect.Lifesteal: u.lifesteal += ps.Power; break; case Effect.Thorns: u.thorns += ps.Power; break; }
                AddUnit(u);
            }
            fxRoot = Box(arena, 0, 0, 1080, 1920, new Color(0, 0, 0, 0), "fx");
            // 영웅 카드 (블록 줄 자리): 기력이 차면 빛남, 누르면 궁극기
            float cw = 196, gapx = (1080 - cw * 5) / 6f; int ci = 0;
            foreach (var u in units.Where(u => u.mine))
            {
                float x = gapx + ci * (cw + gapx); ci++;
                var c = Rounded(Box(arena, x, 1230, cw, 220, Hex("#fffaf0"), "card")); c.GetComponent<Image>().raycastTarget = true;
                u.card = c;
                u.cardGlow = Rounded(Box(c, -8, -8, cw + 16, 236, new Color(1, .8f, .3f, 0), "glow")).GetComponent<Image>(); u.cardGlow.transform.SetAsFirstSibling();
                Face(c, u.def.Id, 38, 8, 120, 140);
                Bar(c, 16, 156, cw - 32, 22, GreenBar, out u.hpFill);
                Bar(c, 16, 186, cw - 32, 16, Hex("#f2b23a"), out u.enFill);
                var uu = u; c.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (uu.energy >= 100 && uu.Alive && battleState == 0) Ult(uu); });
            }
            autoText = BigBtn(arena, 40, 1490, 300, 110, () => { autoUlt = !autoUlt; Sfx("tap", .4f); });
            speedText = BigBtn(arena, 370, 1490, 200, 110, () => { speed = speed == 1 ? 2 : 1; Sfx("tap", .4f); });
        }

        TextMeshProUGUI BigBtn(Transform p, float x, float y, float w, float h, System.Action click)
        {
            Rounded(Box(p, x + 3, y + 8, w, h, new Color(.3f, .2f, .1f, .2f)));
            var rt = Rounded(Box(p, x, y, w, h, Hex("#fffaf0"), "button")); rt.GetComponent<Image>().raycastTarget = true;
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
            return Text(rt, "", 0, 0, w, h, 40, Ink, true, TextAlignmentOptions.Center);
        }

        /// <summary>마왕 게임 MakeUnit과 같은 모습: 160×170 상자, 그림 2배(큰 적 2.5배), 적은 좌우 뒤집힘, 발밑 그림자, 체력·방어막 막대.</summary>
        void AddUnit(Unit u)
        {
            u.fr = Frames(u.def.Id); u.seed = Random.value;
            var p = u.home; u.lp = p;
            u.rt = Box(stage, p.x, p.y, 160, 170, new Color(0, 0, 0, 0), u.def.Id);
            Box(u.rt, 20, 150, 120, 18, new Color(0, 0, 0, .35f));
            float w = u.Big ? 165 : 132, h = u.Big ? 195 : 156;
            var body = Box(u.rt, 80 - w / 2, 150 - h, w, h, Color.white, "pic"); u.body = body.GetComponent<Image>(); u.body.sprite = u.fr[0]; u.body.preserveAspect = true;
            body.pivot = new Vector2(.5f, 0); body.anchoredPosition = new Vector2(80, -150);
            u.face = u.mine ? 1 : -1; body.localScale = new Vector3(u.face, 1, 1); u.bodyRt = body;
            Box(u.rt, 10, 158, 140, 12, Hex("#6a6272"));
            u.hpRt = Box(u.rt, 10, 158, 140, 12, u.mine ? GreenBar : RedBar);
            u.shRt = Box(u.rt, 10, 152, 0, 6, BlueBar);
            u.g = u.rt.gameObject.AddComponent<CanvasGroup>();
            u.aimDir = new Vector2(0, u.mine ? -1 : 1);
            u.pos = u.mine ? p : p - new Vector2(0, 360);   // 적은 위쪽 밖에서 걸어 내려옴
            u.atkT = u.def.AtkInterval * .4f;
            if (u.hero != null && u.hp <= 0) { u.deadAt = 0; u.g.alpha = 0; u.rt.gameObject.SetActive(false); }
            units.Add(u);
        }

        void Bar(Transform p, float x, float y, float w, float h, Color c, out Image fill)
        {
            var back = Box(p, x, y, w, h, new Color(0, 0, 0, .35f), "bar");
            fill = Box(back, 2, 2, w - 4, h - 4, c, "fill").GetComponent<Image>(); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 1;
        }

        // ---- 매 프레임
        void BattleTick(float rawDt)
        {
            if (arena == null) return;
            if (Time.unscaledTime < stopUntil) { TickFx(); return; }   // 큰 타격: 아주 잠깐 멈춤
            if (battleState == 0)
            {
                acc += rawDt * speed; int guard = 0;
                while (acc >= Step && battleState == 0 && guard++ < 20) { acc -= Step; Sim(); }
            }
            else
            {
                endT -= rawDt;
                if (endT <= 0) { EndBattle(); return; }
            }
            for (int i = later.Count - 1; i >= 0; i--) if (Time.time >= later[i].at) { var a = later[i].act; later.RemoveAt(i); a(); }
            Refresh();
            TickFx();
            int s2 = Mathf.CeilToInt(bTime); bTimeText.text = $"남은 시간 {s2}초"; bTimeText.color = bTime < 15 ? Red : Ink;
            speedText.text = speed > 1 ? "×2" : "×1"; autoText.text = autoUlt ? "자동 켬" : "자동 끔";
        }

        /// <summary>규칙 한 걸음 (0.05초).</summary>
        void Sim()
        {
            bTime -= Step;
            foreach (var u in units.ToList())
            {
                if (!u.Alive) continue;
                if (u.burnLeft > 0) { u.burnLeft -= Step; Hurt(null, u, u.burnDps * Step, true); if (!u.Alive) continue; }
                u.weak -= Step;
                if (u.stun > 0) { u.stun -= Step; continue; }
                var aim = AimAt(u);
                bool inRange = aim != null && InRange(u, aim);
                u.skillCd -= Step;
                if (u.mine && autoUlt && u.energy >= 100 && aim != null && (inRange || Support(u.def.Ultimate))) { Ult(u); continue; }
                if (u.active != null && u.skillCd <= 0 && aim != null && (inRange || Support(u.active)))
                {
                    u.skillCd = u.active.Cooldown; u.atkT = 0; u.energy = Mathf.Min(100, u.energy + 10);
                    Cast(u, u.active, false); Sfx("magic", .45f); continue;
                }
                if (aim == null) continue;
                if (!inRange)   // 근접: 노리는 적 앞까지 달려감
                {
                    u.lp = Vector2.MoveTowards(u.lp, Engage(u, aim), RunSpeed * Step);
                    u.atkT = Mathf.Min(u.atkT + Step, u.def.AtkInterval * .6f);
                    continue;
                }
                u.atkT += Step;
                if (u.atkT >= u.def.AtkInterval) { u.atkT = 0; u.energy = Mathf.Min(100, u.energy + 20); Strike(u, aim, Damage(u, aim, 1), 0); }
            }
            if (units.Where(u => !u.mine).All(u => !u.Alive)) { battleState = 1; endT = 1.4f; WinBanner(); Sfx("win", .7f); }
            else if (units.Where(u => u.mine).All(u => !u.Alive)) { battleState = 2; endT = 1.4f; Sfx("lose", .7f); }
            else if (bTime <= 0) { bTime = 0; battleState = 3; endT = 1.2f; Sfx("tap", .7f); }   // 시간 끝: 살아남은 영웅은 미로로 돌아감
        }

        static bool Support(SkillDef s) => s != null && (s.Effect == Effect.Heal || s.Effect == Effect.HealAll || s.Effect == Effect.Shield);
        List<Unit> FoesOf(Unit u) => units.Where(o => o.mine != u.mine && o.Alive).ToList();
        List<Unit> FriendsOf(Unit u) => units.Where(o => o.mine == u.mine && o.Alive).ToList();
        /// <summary>노리는 적: 살아 있으면 그대로. 근접은 앞줄부터 가로로 가까운 적, 원거리는 가장 가까운 적.</summary>
        Unit AimAt(Unit u)
        {
            if (u.aim != null && u.aim.Alive) return u.aim;
            var foes = FoesOf(u); if (foes.Count == 0) return u.aim = null;
            if (!u.def.Ranged && foes.Any(f => f.front)) foes = foes.Where(f => f.front).ToList();
            return u.aim = foes.OrderBy(e => (e.lp - u.lp).sqrMagnitude).ThenBy(e => e.hp).First();
        }

        /// <summary>마왕 게임과 같은 피해 식: 공격 × 배율 × 60 / (60 + 방어).</summary>
        float Damage(Unit src, Unit dst, float power)
        {
            float atk = src.atk * Mathf.Max(.1f, 1 + src.atkUp + (src.weak > 0 ? -.25f : 0));
            float def = dst.defv * Mathf.Max(0, 1 + dst.defUp);
            return atk * power * 60f / (60f + def) * Random.Range(.92f, 1.08f);
        }

        /// <summary>때림: 원거리는 탄이 날아가 0.22초 뒤에 맞음. tier 0 보통, 1 기술, 3 궁극기 (효과 크기).</summary>
        void Strike(Unit src, Unit dst, float dmg, int tier, System.Action after = null)
        {
            if (Time.time > src.atkUntil) src.atkUntil = Time.time + .28f;
            src.aim = dst;
            System.Action land = () => { Hurt(src, dst, dmg); HitFx(src, dst, tier); after?.Invoke(); };
            if (src.def.Ranged) { Shot(src, dst); Sfx(src.def.Job == Job.Mage || src.def.Job == Job.Priest ? "magic" : "shot", .5f); later.Add((Time.time + .22f / speed, land)); }
            else land();
        }

        /// <summary>기술 하나를 씀 (액티브와 궁극기 모두). ult면 더 넓게·세게.</summary>
        void Cast(Unit u, SkillDef s, bool ult)
        {
            float p = s.Power; var foes = FoesOf(u); var friends = FriendsOf(u); int tier = ult ? 3 : 1;
            u.atkUntil = Time.time + .28f;
            SkillFx(u, s.Effect, ult ? 3 : 1);
            var aim = AimAt(u);
            switch (s.Effect)
            {
                case Effect.Strike: if (aim != null) Strike(u, aim, Damage(u, aim, p), tier); break;
                case Effect.Cleave: foreach (var t in foes) Strike(u, t, Damage(u, t, p), tier); break;
                case Effect.Snipe: { var t = foes.OrderBy(o => o.hp).FirstOrDefault(); if (t != null) Strike(u, t, Damage(u, t, p), tier); break; }
                case Effect.Burn:
                    foreach (var t in ult ? foes.Take(2) : foes.Where(o => o == aim))
                    { var tt = t; Strike(u, tt, Damage(u, tt, p * .6f), tier, () => { tt.burnDps = Mathf.Max(tt.burnDps, u.atk * p * .15f); tt.burnLeft = 3; }); }
                    break;
                case Effect.Stun:
                    if (aim != null) { var t = aim; Strike(u, t, Damage(u, t, p), tier, () => { if (t.Alive) t.stun = Mathf.Max(t.stun, (ult ? 2.2f : 1f) * (t.Big ? .5f : 1)); }); }
                    break;
                case Effect.Chill:
                    foreach (var t in ult ? foes.Take(2) : foes.Where(o => o == aim)) { var tt = t; Strike(u, tt, Damage(u, tt, p), tier, () => { tt.weak = 5; Sfx("debuff", .5f); }); }
                    break;
                case Effect.Heal: { var t = friends.OrderBy(a => a.hp / a.max).FirstOrDefault(); if (t != null) Heal(t, u.atk * p); break; }
                case Effect.HealAll: foreach (var t in friends) Heal(t, u.atk * p); break;
                case Effect.Shield:
                    {
                        var targets = ult ? friends.Where(a => a.front).ToList() : friends.Where(a => a.front).OrderBy(a => a.hp / a.max).Take(1).ToList();
                        if (targets.Count == 0) targets = friends.OrderBy(a => a.hp / a.max).Take(1).ToList();
                        foreach (var t in targets) t.shield += u.atk * p * 1.5f;
                        Sfx("shield", .5f); break;
                    }
            }
        }

        void Hurt(Unit src, Unit dst, float amount, bool dot = false)
        {
            if (!dst.Alive || battleState != 0) return;
            if (dst.shield > 0) { var a = Mathf.Min(dst.shield, amount); dst.shield -= a; amount -= a; }
            dst.hp -= amount;
            if (!dot) dst.energy = Mathf.Min(100, dst.energy + 6);
            if (src != null && !dot)
            {
                if (src.lifesteal > 0) Heal(src, amount * src.lifesteal, false);
                if (dst.thorns > 0 && !src.def.Ranged && src.Alive) { src.hp -= amount * dst.thorns; if (src.hp <= 0) Ko(src); else if (src.hero != null) src.hero.hp = src.hp; }
            }
            if (dst.hp <= 0) Ko(dst);
            if (dst.hero != null) dst.hero.hp = Mathf.Max(0, dst.hp);
            if (dst.foe != null) dst.foe.hp = Mathf.Max(0, dst.hp);
        }

        void Ko(Unit u) { u.hp = 0; u.shield = 0; u.burnLeft = 0; if (u.hero != null) u.hero.hp = 0; Sfx("ko", .8f); }

        void Heal(Unit t, float amt, bool show = true)
        {
            if (!t.Alive) return;
            t.hp = Mathf.Min(t.max, t.hp + amt); if (t.hero != null) t.hero.hp = t.hp;
            if (show) Sfx("heal", .5f);
        }

        void Ult(Unit u)
        {
            var s = u.def.Ultimate; if (s == null) return;
            u.energy = 0;
            Sfx("ult" + Random.Range(1, 4), 1f);
            Cast(u, s, true);
        }

        // ---- 모습 (마왕 게임 Refresh와 같음: 걷기, 바라보기, 찌르기, 밀려남, 찌그러짐, 쓰러짐)
        void Refresh()
        {
            float now = Time.time, dt = Time.deltaTime;
            foreach (var u in units)
            {
                float k = Mathf.Clamp01(u.hp / u.max);
                u.hpRt.sizeDelta = new Vector2(140 * k, 12);
                u.shRt.sizeDelta = new Vector2(Mathf.Min(140, 140 * u.shield / u.max), 6);
                u.flash = Mathf.Max(0, u.flash - dt * 4);
                int fi = !u.Alive || now < u.hitUntil ? 4 : now < u.atkUntil ? (u.atkUntil - now > .14f ? 2 : 3) : ((int)((now + u.seed) * 2.2f) % 2);
                u.body.sprite = u.fr[fi];
                var tint = !u.Alive ? new Color(.35f, .33f, .4f, .55f) : Color.Lerp(Color.white, new Color(1f, .45f, .45f), u.flash);
                if (u.Alive && u.stun > 0) tint = Color.Lerp(tint, new Color(.65f, .65f, .8f), .45f);
                if (u.Alive && u.burnLeft > 0) tint = Color.Lerp(tint, new Color(1f, .65f, .35f), .25f);
                u.body.color = tint;
                Vector2 fwd = new Vector2(0, u.mine ? -1 : 1);
                if (u.aim != null && u.aim.Alive) { var d0 = u.aim.pos - u.pos; if (d0.sqrMagnitude > 1) fwd = d0.normalized; }
                u.aimDir = Vector2.Lerp(u.aimDir, fwd, 1 - Mathf.Exp(-12 * dt)).normalized;
                var target = u.lp; var to = target - u.pos;
                u.walking = to.magnitude > 2 && u.Alive;
                if (u.walking) u.pos = Vector2.MoveTowards(u.pos, target, Mathf.Max(60, Mathf.Min(470, to.magnitude * 6)) * speed * dt);
                float sideX = u.walking && Mathf.Abs(to.x) > 20 ? to.x : fwd.x * 100;
                if (Mathf.Abs(sideX) > 15) u.face = Mathf.Sign(sideX);
                float lungeAmt = 0;
                if (now < u.atkUntil && u.Alive)
                {
                    float t = Mathf.Clamp01(1 - (u.atkUntil - now) / .28f);
                    if (!u.def.Ranged) lungeAmt = t < .3f ? -12 * Mathf.Sin(t / .3f * Mathf.PI / 2) : t < .5f ? Mathf.Lerp(-12, 46, (t - .3f) / .2f) : 46 * Mathf.Pow(1 - (t - .5f) / .5f, 2);
                    else lungeAmt = t < .45f ? -9 * Mathf.Sin(t / .45f * Mathf.PI) : 0;
                }
                Vector2 lunge = u.aimDir * lungeAmt;
                Vector2 knock = u.flash > 0 ? u.knockDir * u.knockAmt * u.flash * u.flash : Vector2.zero;
                float bob = u.walking ? Mathf.Abs(Mathf.Sin((now + u.seed) * 11)) * -5 : 0;
                if (!u.Alive && u.deadAt < 0) u.deadAt = now;
                float fall = u.deadAt > 0 ? Mathf.Min(1, (now - u.deadAt) * 3) * 18 : 0;
                u.punch = Mathf.Max(0, u.punch - dt * 7);
                float lean = u.walking ? -4 * u.face : 0;
                u.bodyRt.localScale = new Vector3(u.face * (1 + .2f * u.punch), 1 - .16f * u.punch, 1);
                u.bodyRt.localRotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(u.bodyRt.localEulerAngles.z, lean, 1 - Mathf.Exp(-10 * dt)));
                var P = u.pos + lunge + knock;
                u.rt.anchoredPosition = new Vector2(P.x, -(P.y + bob + fall));
                u.g.alpha = u.deadAt < 0 ? 1 : Mathf.Clamp01(1 - (now - u.deadAt) * 2);
                if (u.g.alpha <= 0 && u.rt.gameObject.activeSelf) u.rt.gameObject.SetActive(false);
                if (u.walking && now >= u.atkUntil && now >= u.hitUntil) u.body.sprite = u.fr[(int)((now + u.seed) * 6) % 2];
                if (u.mine)
                {
                    u.hpFill.fillAmount = k; u.enFill.fillAmount = u.energy / 100f;
                    bool ready = u.energy >= 100 && u.Alive;
                    u.cardGlow.color = new Color(1, .78f, .25f, ready ? .55f + .45f * Mathf.Sin(now * 8) : 0);
                    u.card.GetComponent<Image>().color = u.Alive ? Hex("#fffaf0") : Hex("#d9cfbb");
                }
            }
        }

        // ---- 효과 (마왕 게임 Drain의 "hit"과 같음): 번쩍, 밀려남, 픽셀 불똥, PixelLab 효과 그림, 경직, 소리
        void HitFx(Unit src, Unit dst, int tier)
        {
            if (dst.rt == null) return;
            dst.hitUntil = Time.time + (tier > 0 ? .24f : .16f); dst.flash = 1;
            dst.knockDir = (dst.pos - src.pos).sqrMagnitude > 1 ? (dst.pos - src.pos).normalized : new Vector2(0, dst.mine ? 1 : -1);
            dst.punch = tier >= 3 ? 1.3f : tier > 0 ? 1f : .6f; dst.knockAmt = tier >= 3 ? 46 : tier > 0 ? 30 : 14;
            var at = Center(dst);
            bool melee = !src.def.Ranged, magicHit = src.def.Ranged && (src.def.Job == Job.Mage || src.def.Job == Job.Priest);
            Spark(at, Hex("#fff2d0"), tier > 0 ? 6 : 3, tier > 0 ? 220 : 150, tier > 0 ? 10 : 7);
            if (tier > 0) Fx("burst", at, 2f + tier * .35f);
            else if (magicHit) Fx("magic", at, 1.6f);
            else if (melee) Fx("slash", at, 2.4f);
            else Fx("burst", at, 1.1f);
            if (tier >= 3) Fx("shock", at, 2.6f, 30);
            HitStop(tier >= 3 ? .1f : tier == 1 ? .035f : 0);
            Sfx(tier >= 3 ? "boom" : tier > 0 ? "hit_big" : "hit", dst.mine ? .55f : .8f);
        }

        void HitStop(float secs) { if (secs > 0) stopUntil = Mathf.Max(stopUntil, Time.unscaledTime + secs); }

        /// <summary>기술 모양: 효과에 따라 색과 그림, 궁극기는 더 크게.</summary>
        void SkillFx(Unit src, Effect eff, int power)
        {
            var foes = FoesOf(src); var friends = FriendsOf(src);
            switch (eff)
            {
                case Effect.Cleave: foreach (var t in foes) { Fx("shock", Center(t), 1.6f + power * .3f, 30); Fx("burst", Center(t), 1.2f + power * .2f); } break;
                case Effect.Burn: foreach (var t in foes.Take(power > 1 ? 3 : 1)) Fx("fire", Center(t), 2.4f + power * .3f); break;
                case Effect.Stun: foreach (var t in foes.Take(1)) Fx("stun", Center(t), 2.4f, -60); break;
                case Effect.Heal: case Effect.HealAll: foreach (var t in eff == Effect.Heal ? friends.OrderBy(a => a.hp / a.max).Take(1) : friends) Fx("heal", Center(t), 1.8f); break;
                case Effect.Shield: foreach (var t in friends.Take(power > 1 ? 2 : 1)) Fx("shield", Center(t), 2.2f + power * .2f); break;
                default: foreach (var t in foes.Take(1)) Fx("burst", Center(t), 1.4f + power * .3f); break;
            }
        }

        /// <summary>원거리: 짧은 탄이 쏜 쪽에서 맞는 쪽으로 (세로 전투라 화살은 세로).</summary>
        void Shot(Unit from, Unit to)
        {
            var a = Center(from) + new Vector2(0, from.mine ? 50 : -50); var b2 = Center(to);
            var c = from.def.Job switch { Job.Mage => Hex("#8a5ad0"), Job.Priest => Hex("#9cf0a0"), Job.Rogue => Hex("#d8dde6"), _ => Hex("#e8c890") };
            bool mage = from.def.Job == Job.Mage;
            var bolt = Box(fxRoot, a.x, a.y, mage ? 18 : 6, mage ? 18 : 26, c, "shot");
            fxPops.Add(new FxPop { rt = bolt, from = bolt.anchoredPosition, vel = new Vector2(b2.x - a.x, -(b2.y - a.y)) / .22f * speed, stop = .22f / speed, life = .24f / speed, g = bolt.gameObject.AddComponent<CanvasGroup>() });
        }

        /// <summary>네모난 픽셀 불똥이 튀었다 사라짐.</summary>
        void Spark(Vector2 at, Color c, int n, float sp, float size, float life = .45f)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Random.insideUnitCircle.normalized * Random.Range(.4f, 1f) * sp;
                var b = Box(fxRoot, at.x, at.y, size, size, c, "spark");
                fxPops.Add(new FxPop { rt = b, from = b.anchoredPosition, vel = d, life = life * Random.Range(.7f, 1.2f), g = b.gameObject.AddComponent<CanvasGroup>() });
            }
        }

        // PixelLab 효과 그림 (Art/fx/<이름>.png 가로 시트, fx.txt에 "이름 가로 세로 프레임수 fps") — 마왕 게임 것을 그대로 씀
        Dictionary<string, (Sprite[] fr, float fps)> fxDefs;
        void Fx(string name, Vector2 at, float scale, float dy = 0)
        {
            if (fxDefs == null)
            {
                fxDefs = new();
                var txt = Resources.Load<TextAsset>("Art/fx/fx");
                if (txt != null)
                    foreach (var line in txt.text.Split('\n'))
                    {
                        var w = line.Trim().Split(' '); if (w.Length < 5) continue;
                        var t = Resources.Load<Texture2D>("Art/fx/" + w[0]); if (t == null) continue;
                        t.filterMode = FilterMode.Point;
                        int fw = int.Parse(w[1]), fh = int.Parse(w[2]), n = int.Parse(w[3]);
                        var fr = new Sprite[n];
                        for (int k = 0; k < n; k++) fr[k] = Sprite.Create(t, new Rect(k * fw, 0, fw, fh), new Vector2(.5f, .5f), 100);
                        fxDefs[w[0]] = (fr, float.Parse(w[4], System.Globalization.CultureInfo.InvariantCulture));
                    }
            }
            if (!fxDefs.TryGetValue(name, out var d) || fxRoot == null) return;
            float ww = d.fr[0].rect.width * scale, hh = d.fr[0].rect.height * scale;
            var rt = Box(fxRoot, at.x - ww / 2, at.y - hh / 2 - dy, ww, hh, Color.white, "fx_" + name);
            var img = rt.GetComponent<Image>(); img.sprite = d.fr[0];
            fxPops.Add(new FxPop { rt = rt, from = rt.anchoredPosition, life = d.fr.Length / d.fps, g = rt.gameObject.AddComponent<CanvasGroup>(), frames = d.fr, fps = d.fps, img = img });
        }

        void TickFx()
        {
            for (int i = fxPops.Count - 1; i >= 0; i--)
            {
                var p = fxPops[i]; p.age += Time.deltaTime;
                if (p.rt == null) { fxPops.RemoveAt(i); continue; }
                float t = p.age / p.life;
                p.rt.anchoredPosition = p.from + p.vel * Mathf.Min(p.age, p.stop);
                if (p.grow != 1) { float k = 1 + (p.grow - 1) * Mathf.Max(0, 1 - p.age / .15f); p.rt.localScale = new Vector3(k, k, 1); }
                if (p.frames != null) { p.img.sprite = p.frames[Mathf.Min(p.frames.Length - 1, (int)(p.age * p.fps))]; p.g.alpha = t < .85f ? 1 : 1 - (t - .85f) / .15f; }
                else p.g.alpha = t < .7f ? 1 : 1 - (t - .7f) / .3f;
                if (t >= 1) { Destroy(p.rt.gameObject); fxPops.RemoveAt(i); }
            }
        }

        /// <summary>마왕 게임 큰 안내 띠와 같은 모양: 크림색 띠, 위에 금색 줄.</summary>
        void WinBanner()
        {
            var b = Box(fxRoot, 0, 520, 1080, 200, new Color(1f, .98f, .9f, .95f), "banner");
            Box(b, 0, 0, 1080, 8, Gold);
            Text(b, "승리", 0, 0, 1080, 200, 60, Ink, true, TextAlignmentOptions.Center);
        }

        void EndBattle()
        {
            int state = battleState; var fought = units.Where(u => u.mine).Select(u => u.hero).ToList(); int foes = units.Count(u => !u.mine);
            if (arena != null) Destroy(arena.gameObject); arena = null; units.Clear(); fxPops.Clear(); later.Clear(); inBattle = false;
            // 쓰러진 영웅은 영원히 떠남
            var dead = fought.Where(h => h.hp <= 0).ToList();
            foreach (var h in dead) { roster.Remove(h); for (int i = 0; i < 5; i++) if (party[i] == h) party[i] = null; fallen.Add(h.def.Name); }
            if (state == 1)
            {
                if (battleMon != null) { Destroy(battleMon.sr.gameObject); mons.Remove(battleMon); }
                int gold = Random.Range(6, 11) * foes * night; nightGold += gold;
                int xp = 8 * foes * night; var ups = new List<string>();
                foreach (var h in fought.Where(h => h.hp > 0)) { h.xp += xp; while (h.xp >= h.XpNeed) { h.xp -= h.XpNeed; h.lv++; ups.Add(h.def.Name); } }
                Say($"이겼어요 · {gold}골드" + (ups.Count > 0 ? $" · {string.Join(", ", ups.Distinct())} 레벨 업" : "")); DrawMap();
            }
            else if (Alive == 0) Result(false, false, "일행이 모두 쓰러졌어요");
            else { if (battleMon != null) battleMon.calm = Time.time + 6; Say(dead.Count > 0 ? $"{string.Join(", ", dead.Select(h => h.def.Name))} 쓰러짐 · 괴물에게서 벗어났어요" : "괴물에게서 벗어났어요"); }
            battleMon = null; SaveGame();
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
