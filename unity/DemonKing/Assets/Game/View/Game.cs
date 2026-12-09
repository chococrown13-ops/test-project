// 대타 용사는 마왕 M1 회색 상자: 화면 전부를 코드로 만든다 (빈 장면에서 시작).
// 편성 → 전투(블록 줄 9칸 + 마왕 필살기 칸) → 결과 → 기술 배우기 창 → 편성.
using System;
using System.Collections.Generic;
using System.Linq;
using DemonKing.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DemonKing.View
{
    public sealed class Game : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (FindAnyObjectByType<Game>() == null) new GameObject("Game").AddComponent<Game>(); }

        // ---- look
        static readonly Color Bg = Hex("#14111b"), Panel = Hex("#211c2b"), Line = Hex("#3a3247"), Ink = Hex("#efe6d8"),
            Dim = Hex("#9b93a8"), Gold = Hex("#e0a93a"), Red = Hex("#d84a52"), Green = Hex("#8fd18a"), Blue = Hex("#7fb6ff");
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static Color JobColor(Job j) => j switch
        {
            Job.Knight => Hex("#5b7393"), Job.Warrior => Hex("#9a5a46"), Job.Archer => Hex("#6f8a4a"),
            Job.Mage => Hex("#7a5aa6"), Job.Priest => Hex("#5f9a7a"), _ => Hex("#4f5d4a"),
        };

        Save save = Save.NewStory();
        int current;                                   // 지금 고른 스테이지
        readonly HashSet<string> seen = new();         // 본 이야기 장면
        RectTransform root, screen;
        TMP_FontAsset titleFont, bodyFont;
        Sprite white, kingSprite;

        void Awake()
        {
            Application.targetFrameRate = 60;
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Bg;
            var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>();

            var canvas = new GameObject("Canvas").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // 1080×1920 전체가 항상 보이게: 화면이 길면 위아래, 넓으면 좌우에 여백 (잘리지 않음)
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(canvas.transform, false); root.sizeDelta = new Vector2(1080, 1920);

            titleFont = MakeFont("Fonts/BlackHanSans-Regular"); bodyFont = MakeFont("Fonts/GowunDodum-Regular");
            var tex = new Texture2D(1, 1); tex.SetPixel(0, 0, Color.white); tex.Apply();
            white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f));
            kingSprite = Resources.Load<Sprite>("Art/demonking");
            if (kingSprite == null) { var t = Resources.Load<Texture2D>("Art/demonking"); if (t) { t.filterMode = FilterMode.Point; kingSprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f)); } }
            // 시험용: 주소 끝에 ?debug=learn 이면 경험치를 미리 줘서 '기술 배우기' 창부터 보여 줌
            var url = Application.absoluteURL;
            if (url.Contains("debug=")) Persist.Clear();   // 시험용 주소는 저장을 건드리지 않고 새로 시작
            else if (Persist.Load(save, seen)) { }
            if (url.Contains("debug=learn")) { save = new Save(); foreach (var c in save.Roster) c.GainXp(Enumerable.Range(1, 29).Sum(Companion.XpToNext)); NextLearn(); }
            else if (url.Contains("debug=cutin")) { save = new Save(); cutinTest = true; current = 0; StartBattle(); }
            else if (url.Contains("debug=boss")) { Skip(5); current = 5; ShowMap(); }
            else if (url.Contains("debug=base")) { Skip(5); save.IdleSince = Now() - 5 * 3600 - 1200; save.Gems = 1500; save.Roster[0].Memory = 12; ShowBase(); }
            else if (url.Contains("debug=all")) { Skip(6); foreach (var id in new[] { "elf", "wolf" }) save.Joined.Add(id); save.Party[3] = save.Roster.FindIndex(c => c.Def.Id == "elf"); current = 5; ShowFormation(); }
            else if (url.Contains("debug=tut")) { seen.Add("intro"); current = 0; ShowFormation(); }
            else if (url.Contains("debug=gear")) { Skip(6); var r = new System.Random(3); for (int i = 0; i < 7; i++) save.Drop(5, true, r); save.Gold = 5000; seen.Add("tut:done"); var m = save.Roster.First(c => c.Def.Id == "mage"); save.Equip(m, GearSlot.Weapon, save.Bag.First(i => i.Slot == GearSlot.Weapon)); Detail(m); }
            else if (url.Contains("debug=evolve")) { Skip(6); var m = save.Roster.First(c => c.Def.Id == "mage"); m.GainXp(Enumerable.Range(1, 25).Sum(Companion.XpToNext)); while (m.Pending.Count > 0) m.Resolve(-1); m.Star = 2; save.Gold = 3000; seen.Add("tut:done"); Detail(m); }
            else if (url.Contains("debug=join")) { Join(save.Roster.First(c => c.Def.Id == "captain"), ShowMap); }
            else if (url.Contains("debug=talk")) { Talk("intro", ShowMap); }
            else if (!seen.Contains("intro")) Talk("intro", ShowMap);
            else ShowMap();
        }

        /// <summary>Test helper: play through the story up to stage n (joins, shards, xp) without fighting.</summary>
        void Skip(int n)
        {
            save = Save.NewStory(); seen.Add("intro");
            for (int k = 0; k < n; k++) { foreach (var c in save.PartyMembers) c.GainXp(Data.Stages[k].xp); save.FirstClear(k); seen.Add($"after:{k}"); }
            while (save.Roster.Any(c => c.Pending.Count > 0)) foreach (var c in save.Roster) c.Resolve(-1);
        }

        // ---- 픽셀 스프라이트: Art/units/<id>.png 에 44×52 프레임 5개 (대기0, 대기1, 공격 준비, 공격, 피격)
        const int FW = 44, FH = 52;
        readonly Dictionary<string, Sprite[]> frames = new();
        readonly Dictionary<string, Sprite> faces = new();
        Sprite[] Frames(string id)
        {
            if (frames.TryGetValue(id, out var f)) return f;
            var t = Resources.Load<Texture2D>("Art/units/" + id);
            if (t == null) return frames[id] = null;
            t.filterMode = FilterMode.Point;
            f = new Sprite[5];
            for (int i = 0; i < 5; i++) f[i] = Sprite.Create(t, new Rect(i * FW, 0, FW, FH), new Vector2(.5f, 0), 16);
            return frames[id] = f;
        }
        /// <summary>The head of the first idle frame (the top 28 rows): block icons and the cut-in.</summary>
        Sprite Face(string id)
        {
            if (faces.TryGetValue(id, out var s)) return s;
            var t = Resources.Load<Texture2D>("Art/units/" + id);
            return faces[id] = t == null ? null : Sprite.Create(t, new Rect(4, FH - 28, 36, 28), new Vector2(.5f, .5f), 16);
        }
        Image Pic(Transform parent, Sprite sp, float x, float y, float w, float h, bool flip = false)
        {
            var rt = Box(parent, x, y, w, h, Color.white, "pic"); var img = rt.GetComponent<Image>(); img.sprite = sp; img.preserveAspect = true;
            if (flip) { rt.pivot = new Vector2(.5f, 1); rt.anchoredPosition += new Vector2(w / 2, 0); rt.localScale = new Vector3(-1, 1, 1); }
            return img;
        }

        static TMP_FontAsset MakeFont(string path)
        {
            var f = Resources.Load<Font>(path);
            var a = TMP_FontAsset.CreateFontAsset(f, 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            return a;
        }

        // ------------------------------------------------------------------ tiny UI kit (top-left coordinates in a 1080×1920 page)
        RectTransform Box(Transform parent, float x, float y, float w, float h, Color c, string name = "box")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            var img = go.GetComponent<Image>(); img.sprite = white; img.color = c; img.raycastTarget = false;
            return rt;
        }

        TextMeshProUGUI Text(Transform parent, string s, float x, float y, float w, float h, float size, Color c, TextAlignmentOptions align = TextAlignmentOptions.Left, bool title = false)
        {
            var go = new GameObject("text", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = title ? titleFont : bodyFont; t.text = s; t.fontSize = size; t.color = c; t.alignment = align;
            t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        Button Btn(Transform parent, string label, float x, float y, float w, float h, Action click, Color? fill = null, float size = 40)
        {
            var rt = Box(parent, x, y, w, h, fill ?? Hex("#2e2740"), "button");
            var img = rt.GetComponent<Image>(); img.raycastTarget = true;
            var outline = rt.gameObject.AddComponent<Outline>(); outline.effectColor = Gold * new Color(1, 1, 1, .7f); outline.effectDistance = new Vector2(3, -3);
            var b = rt.gameObject.AddComponent<Button>(); b.onClick.AddListener(() => { Sfx("click", .5f); click(); });
            Text(rt, label, 0, 0, w, h, size, Ink, TextAlignmentOptions.Center, true);
            return b;
        }

        RectTransform NewScreen()
        {
            if (screen) Destroy(screen.gameObject);
            screen = Box(root, 0, 0, 1080, 1920, Bg, "screen");
            return screen;
        }

        // ================================================================== 지도
        void ShowMap()
        {
            battle = null;
            if (save.IdleSince < 0) save.IdleSince = Now();   // 보물고가 이때부터 쌓임
            Persist.Save(save, seen);
            var s = NewScreen();
            Text(s, "원정 지도", 48, 50, 600, 80, 64, Gold, title: true);
            Text(s, $"되찾은 조각 {save.KingShards} / 5   ·   동료 {save.Joined.Count}명   ·   골드 {save.Gold:N0}   ·   소환석 {save.Gems:N0}", 48, 130, 984, 50, 28, Dim);
            var full = save.IdlePending(Now());
            Btn(s, full.gold > 0 ? $"여관 (보물고 {full.gold:N0} 골드)" : "여관", 640, 40, 400, 90, ShowBase, Hex("#3b2414"), 32);
            float y = 210;
            for (int ch = 0; ch < Data.Chapters.Length; ch++)
            {
                Box(s, 48, y, 984, 64, Hex("#2a2436"));
                Text(s, Data.Chapters[ch], 72, y, 900, 64, 36, Ink, TextAlignmentOptions.Left, true);
                y += 90;
                var idxs = Enumerable.Range(0, Data.Stages.Length).Where(i => Data.ChapterOf(i) == ch).ToList();
                for (int k = 0; k < idxs.Count; k++)
                {
                    int i = idxs[k];
                    bool cleared = i < save.Stage, open = i <= save.Stage;
                    float x = 120 + (k % 2) * 420;
                    var st = Data.Stages[i];
                    var b = Btn(s, "", x, y, 420, 150, () => { if (!open) return; current = i; ShowFormation(); },
                        cleared ? Hex("#2e3a2a") : open ? Hex("#5a1424") : Hex("#1a1622"));
                    Text(b.transform, st.name, 24, 16, 380, 60, 34, open ? Ink : Dim, title: true);
                    Text(b.transform, cleared ? "★ 깼음 · 다시 하기" : open ? "▶ 지금 갈 곳" : "잠김", 24, 82, 380, 50, 28, cleared ? Green : open ? Gold : Dim);
                    if (Story.JoinAfter.TryGetValue(i, out var jid) && !save.Joined.Contains(jid) && open)
                        Text(b.transform, "새 동료?", 260, 82, 140, 50, 26, Hex("#ff8a5c"), TextAlignmentOptions.Right, true);
                    y += 180;
                }
                y += 20;
            }
            if (save.Stage >= Data.Stages.Length) Text(s, "시험판 이야기는 여기까지예요. 다음 장은 곧!", 48, y, 984, 60, 32, Gold, TextAlignmentOptions.Center);
            if (save.AutoUnlocked) Coach("done", "튜토리얼 끝!", "이제 전투에서 '자동'을 켤 수 있어요. 자동은 블록을 오는 대로 1연결로 쓰니, 센 적은 직접 연결을 모아 쓰는 게 더 빨라요.\n여관에서 모집·별 올리기를 하고, 동료 상세에서 진화도 해 보세요 (Lv 20·★2).", 48, 30, 984, 140);
            Btn(s, "처음부터", 760, 1790, 280, 90, () => { Persist.Clear(); save = Save.NewStory(); seen.Clear(); Talk("intro", ShowMap); }, Hex("#2a2436"), 32);
        }

        // ================================================================== 튜토리얼 안내 (한 번씩, 본 것은 저장)
        RectTransform coach;

        /// <summary>Darkens everything but the focus rect (page coords) and explains it; the battle waits until it is closed.</summary>
        void Coach(string key, string title, string body, float fx, float fy, float fw, float fh, Action done = null)
        {
            if (coach != null || seen.Contains("tut:" + key)) { done?.Invoke(); return; }
            seen.Add("tut:" + key); Persist.Save(save, seen);
            var layer = Box(root, 0, 0, 1080, 1920, new Color(0, 0, 0, 0), "coach"); coach = layer;
            layer.GetComponent<Image>().raycastTarget = true;
            var dim = new Color(0, 0, 0, .74f);
            Box(layer, 0, 0, 1080, fy, dim); Box(layer, 0, fy + fh, 1080, 1920 - fy - fh, dim);
            Box(layer, 0, fy, fx, fh, dim); Box(layer, fx + fw, fy, 1080 - fx - fw, fh, dim);
            foreach (var (x, y, w, h) in new[] { (fx - 6, fy - 6, fw + 12, 6f), (fx - 6, fy + fh, fw + 12, 6f), (fx - 6, fy, 6f, fh), (fx + fw, fy, 6f, fh) }) Box(layer, x, y, w, h, Gold);
            int lines = body.Split('\n').Sum(l => Mathf.Max(1, Mathf.CeilToInt(l.Length / 33f)));
            float ph = 190 + lines * 46, py = fy + fh + 30 + ph < 1880 ? fy + fh + 30 : Mathf.Max(30, fy - 30 - ph);
            var panel = Box(layer, 50, py, 980, ph, Hex("#2a1a33"));
            Box(panel, 0, 0, 980, 6, Gold);
            Text(panel, title, 36, 24, 900, 60, 44, Gold, title: true);
            Text(panel, body, 36, 92, 908, ph - 190 + 40, 30, Ink);
            float opened = Time.unscaledTime;
            Action close = () => { if (coach != layer || Time.unscaledTime - opened < .4f) return; Destroy(layer.gameObject); coach = null; done?.Invoke(); };
            layer.gameObject.AddComponent<Button>().onClick.AddListener(() => close());   // 아무 데나 눌러도 닫힘
            Btn(panel, "알겠어요", 700, ph - 96, 250, 76, close, Hex("#a82337"), 34);
        }

        /// <summary>Battle lessons, each the first time its moment comes: the battle, a block, a chain, the king.</summary>
        void TutorialInBattle()
        {
            if (current >= Data.TutorialStages || battle.Result != 0 || cutinTest) return;
            if (!seen.Contains("tut:battle")) { Coach("battle", "전투", "동료들은 알아서 싸워요. 제한 시간 90초 안에 모든 웨이브를 물리치면 승리예요.\n여러분은 아래의 궁극기 블록과 마왕 칸을 눌러 주세요.", 640, 30, 410, 70); return; }
            if (battle.Bar.Count > 0 && !seen.Contains("tut:block")) { Coach("block", "궁극기 블록", "블록이 떨어졌어요! 블록은 그 동료의 얼굴이에요. 누르면 그 동료가 궁극기를 써요.", 20, 1260, 920, 170); return; }
            if (seen.Contains("tut:block") && battle.Groups().Any(g => g.len >= 2) && !seen.Contains("tut:chain")) { Coach("chain", "스킬 체인 (연결)", "같은 동료 블록이 붙으면 2연결·3연결로 묶여요(테두리). 묶음을 누르면 한 번에 써서 훨씬 세요.\n동료마다 잘 맞는 연결이 달라요: 1연결형은 바로, 2·3연결형은 모아서.", 20, 1260, 920, 170); return; }
            if (battle.KingReady && !seen.Contains("tut:king")) { Coach("king", "마왕 필살기", "마왕 칸이 다 찼어요! 눌러서 '마왕의 일격'. 적 모두에게 큰 피해, 그리고 5초간 동료 방어 +30%.\n마왕은 파티 밖에서 돕는 우리 편이에요. 동료가 3연결을 쓰면 3초간 동료 모두 공격 +35%.", 944, 1246, 124, 198); return; }
        }

        // ================================================================== 거점 (왕도 여관): 보물고, 소환진, 별 올리기
        static double Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        readonly System.Random gacha = new();

        void ShowBase()
        {
            Persist.Save(save, seen);
            var s = NewScreen();
            Text(s, "왕도 여관", 48, 50, 700, 80, 64, Gold, title: true);
            Text(s, "옛 마왕성을 되찾기 전까지 쓰는 임시 거점이에요", 48, 130, 984, 44, 28, Dim);
            Btn(s, "지도", 820, 50, 210, 90, ShowMap, Hex("#2a2436"), 36);
            Text(s, $"골드 <color=#e0a93a>{save.Gold:N0}</color>     소환석 <color=#b48cff>{save.Gems:N0}</color>", 48, 185, 984, 50, 36, Ink);

            // 보물고: 마지막으로 받은 뒤 쌓인 방치 보상 (최대 12시간)
            var t = Box(s, 40, 250, 1000, 300, Panel);
            var pend = save.IdlePending(Now()); var rate = save.IdleRate;
            Text(t, "보물고 (방치 보상)", 30, 20, 700, 60, 42, Gold, title: true);
            int hh = (int)(pend.secs / 3600), mm = (int)(pend.secs % 3600 / 60);
            Text(t, $"{hh}시간 {mm}분 쌓였어요 (최대 12시간)", 30, 86, 900, 44, 30, Dim);
            Text(t, $"골드 {pend.gold:N0}   경험치 {pend.xp:N0}   소환석 {pend.gems:N0}", 30, 136, 940, 50, 36, Ink);
            Text(t, $"시간당 골드 {rate.gold:0} · 경험치 {rate.xp:0} · 소환석 {rate.gems:0}  (지도를 더 나아갈수록 늘어요)", 30, 196, 940, 40, 24, Dim);
            Btn(t.transform, "받기", 760, 20, 210, 90, () =>
            {
                var got = save.ClaimIdle(Now());
                Persist.Save(save, seen); ShowBase();
                if (got.gold + got.xp + got.gems > 0) Banner($"골드 +{got.gold}  경험치 +{got.xp}  소환석 +{got.gems}", 1.4f, false);
            }, pend.gold > 0 ? Hex("#a82337") : Hex("#2a2436"), 38);

            // 소환진
            var c = Box(s, 40, 580, 1000, 350, Hex("#241a33"));
            Text(c, "소환진 (모집)", 30, 20, 700, 60, 42, Hex("#c9a8ff"), title: true);
            int fresh = Data.Recruitable.Count(id => !save.Joined.Contains(id));
            Text(c, $"동료 {Data.Recruitable.Length}명이 모두 같은 확률로 나와요. 아직 못 만난 동료가 나올 확률 {save.NewChance * 100:0}%", 30, 84, 940, 70, 26, Ink);
            Text(c, fresh > 0 ? $"새 동료 없이 {save.Pity}번 지났어요. {Save.PityAt}번째에는 새 동료가 꼭 나와요." : "모든 동료를 만났어요. 이제 나오는 동료는 기억 조각 10개가 돼요.", 30, 156, 940, 44, 26, Dim);
            Text(c, "이미 있는 동료가 나오면 기억 조각 10개 → 별 올리기", 30, 200, 940, 40, 24, Dim);
            Btn(c.transform, $"1번 모집  ({Save.RecruitCost})", 30, 262, 450, 70, () => Pull(1), save.Gems >= Save.RecruitCost ? Hex("#5c3a8a") : Hex("#2a2436"), 32);
            Btn(c.transform, $"10번 모집  ({Save.RecruitCost * 10})", 520, 262, 450, 70, () => Pull(10), save.Gems >= Save.RecruitCost * 10 ? Hex("#5c3a8a") : Hex("#2a2436"), 32);

            // 별 올리기
            Text(s, "별 올리기 (기억 조각으로, 별 하나에 능력치 +15%)", 48, 955, 984, 44, 28, Dim);
            float y = 1005;
            foreach (var m in save.Roster.Where(x => save.Joined.Contains(x.Def.Id)))
            {
                var row = Box(s, 40, y, 1000, 100, Panel);
                var fr = Frames(m.Def.Id); if (fr != null) Pic(row, fr[0], 12, 6, 74, 88);
                Text(row, $"{m.Name}  <size=26><color=#9b93a8>Lv {m.Level}</color></size>", 100, 10, 460, 50, 32, Ink, title: true);
                Text(row, new string('★', m.Star) + "<color=#3a3247>" + new string('★', Companion.MaxStar - m.Star) + "</color>", 100, 54, 300, 40, 30, Gold);
                Text(row, m.Star >= Companion.MaxStar ? "최고 별" : $"기억 조각 {m.Memory} / {Companion.MemoryToNext(m.Star)}", 420, 30, 300, 44, 28, Dim);
                var mm2 = m;
                Btn(row.transform, "별 올리기", 760, 14, 220, 72, () => { if (mm2.StarUp()) { Persist.Save(save, seen); ShowBase(); } }, m.CanStarUp ? Hex("#a82337") : Hex("#2a2436"), 30);
                y += 110;
            }
        }

        void Pull(int n)
        {
            if (save.Gems < Save.RecruitCost * n) { Banner("소환석이 모자라요", 1f, false); return; }
            var got = new List<(Companion who, bool isNew)>();
            for (int i = 0; i < n; i++) got.Add(save.Recruit(gacha));
            Persist.Save(save, seen);
            Reveal(got);
        }

        /// <summary>The circle's answer: black silhouettes in a gold glow, then one by one the colour comes in.</summary>
        void Reveal(List<(Companion who, bool isNew)> got)
        {
            var s = NewScreen();
            Box(s, 0, 0, 1080, 1920, Hex("#0b0910"));
            Text(s, got.Count == 1 ? "소환진이 빛나요…" : "소환진이 크게 빛나요…", 0, 120, 1080, 80, 52, Hex("#c9a8ff"), TextAlignmentOptions.Center, true);
            int cols = got.Count == 1 ? 1 : 5;
            float w = got.Count == 1 ? 520 : 190, h = w * 1.18f;
            for (int i = 0; i < got.Count; i++)
            {
                var (who, isNew) = got[i];
                float x = got.Count == 1 ? 280 : 20 + (i % cols) * 212, y = got.Count == 1 ? 420 : 400 + (i / cols) * 560;
                var glow = Box(s, x - 10, y - 10, w + 20, h + 20, isNew ? new Color(1f, .8f, .3f, .35f) : new Color(.7f, .6f, 1f, .2f));
                var sil = Pic(s, Gray(who.Def.Id), x, y, w, h); sil.color = Color.black;
                var col = Pic(s, Frames(who.Def.Id)[0], x, y, w, h); col.color = new Color(1, 1, 1, 0);
                var label = Text(s, isNew ? $"<color=#e0a93a>새 동료!</color>\n{who.FullName}" : $"{who.FullName}\n<size={(got.Count == 1 ? 34 : 22)}><color=#b48cff>기억 조각 +10</color></size>",
                    x - 40, y + h + 10, w + 80, 140, got.Count == 1 ? 52 : 26, Ink, TextAlignmentOptions.Center, true);
                label.alpha = 0;
                float at = Time.time + .8f + i * .25f;
                var center = new Vector2(x + w / 2, -(y + h / 2));
                later.Add((at, () => { if (col == null) return; col.color = Color.white; sil.color = new Color(0, 0, 0, 0); label.alpha = 1; Spark(center, isNew ? Gold : Hex("#b48cff"), isNew ? 30 : 12, isNew ? 380 : 220, 12, .8f); }));
            }
            Btn(s, "여관으로", 290, 1660, 500, 130, ShowBase, Hex("#a82337"), 48);
        }

        // ================================================================== 편성 (끌어서 놓기)
        readonly List<RectTransform> slotRects = new();
        RectTransform ghost; int dragRoster = -1; bool dragFromSlot;

        void ShowFormation()
        {
            battle = null;
            var s = NewScreen();
            var st = Data.Stages[current];
            Text(s, "출격 편성", 48, 50, 600, 80, 64, Gold, title: true);
            Text(s, st.name, 48, 130, 980, 60, 38, Ink);
            Btn(s, "지도", 820, 50, 210, 90, ShowMap, Hex("#2a2436"), 36);
            Text(s, "끌어서 칸에 놓으세요. 칸끼리 끌면 자리를 바꾸고, 칸 밖으로 끌거나 누르면 빠져요.", 48, 190, 984, 44, 26, Dim);

            // 칸 5개: 위가 앞줄(적과 가까움) 2칸, 아래가 뒷줄 3칸. 어느 칸이든 비워 둘 수 있음
            slotRects.Clear();
            Text(s, "앞줄", 48, 240, 200, 40, 30, Gold, title: true);
            Text(s, "뒷줄", 48, 470, 200, 40, 30, Dim, title: true);
            for (int k = 0; k < Save.Slots; k++)
            {
                bool front = k < 2;
                float x = front ? 225 + k * 330 : 60 + (k - 2) * 330, y = front ? 270 : 500;
                int r = save.Party[k]; var c = r >= 0 ? save.Roster[r] : null; int kk = k;
                var slot = Btn(s, "", x, y, 300, 210, () => { if (save.Party[kk] >= 0) { save.Party[kk] = -1; ShowFormation(); } },
                    c == null ? Hex("#1a1622") : JobColor(c.Def.Job) * new Color(.55f, .55f, .6f, 1));
                slotRects.Add(slot.GetComponent<RectTransform>());
                if (c == null) Text(slot.transform, "비어 있음", 0, 0, 300, 210, 32, Dim, TextAlignmentOptions.Center, true);
                else
                {
                    var fr = Frames(c.Def.Id); if (fr != null) Pic(slot.transform, fr[0], 90, 12, 120, 142);
                    Text(slot.transform, $"{c.Name}  <size=24>Lv {c.Level}</size>", 0, 158, 300, 50, 28, Ink, TextAlignmentOptions.Center, true);
                    MakeDraggable(slot.gameObject, r, true);
                }
            }

            // 특성(시너지): 파티(와 인장)가 가진 표시 전부. 2개가 되면 켜짐. 인장은 이 표시 중 하나를 +1
            var syn = save.Synergy;
            Text(s, save.KingShards > 0 ? $"특성 — 칩을 누르면 마왕 인장({save.KingShards}칸)을 그 표시에 써요" : "특성 (2명이면 켜져요)", 48, 730, 984, 40, 26, Dim);
            var tags = syn.Present.OrderByDescending(t => syn.Count(t) >= 2).ThenBy(t => t.Kind).ThenBy(t => t.Value).ToList();
            for (int k = 0; k < tags.Count; k++)
            {
                var t = tags[k]; int n = syn.Count(t); bool on = n >= 2; bool sealed_ = save.Seal.HasValue && save.Seal.Value == t;
                var chip = Btn(s, "", 48 + (k % 4) * 248, 774 + (k / 4) * 62, 236, 54, () =>
                {
                    if (save.KingShards == 0) return;
                    save.Seal = sealed_ ? (Tag?)null : t; ShowFormation();
                }, sealed_ ? Hex("#6e1424") : on ? Hex("#4a3a1a") : Panel, 26);
                Text(chip.transform, $"{(sealed_ ? "인장 " : "")}{t} {n}/2", 0, 0, 236, 54, 28, on ? Gold : Dim, TextAlignmentOptions.Center, true);
            }
            int chipRows = Math.Max(1, (tags.Count + 3) / 4);
            float ey = 774 + chipRows * 62 + 4;
            var active = Enumerable.Range(0, Synergies.All.Length).Where(syn.On).Select(i => $"<color=#e0a93a>{Synergies.All[i].name}</color> {Synergies.All[i].desc}").ToList();
            Text(s, active.Count > 0 ? string.Join("\n", active) : "켜진 특성이 없어요. 같은 종족·직업·조각을 2명 모아 보세요.", 48, ey, 984, 34 * Math.Max(1, active.Count), 24, Ink);
            ey += 34 * Math.Max(1, active.Count) + 16;

            // 함께하는 동료 (끌어서 칸에 놓거나, 누르면 빈 칸에 들어감)
            Text(s, "동료", 48, ey, 900, 40, 28, Dim, title: true);
            var list = Enumerable.Range(0, save.Roster.Count).Where(i => save.Joined.Contains(save.Roster[i].Def.Id)).ToList();
            float cardH = list.Count > 6 ? 104 : 130, top = ey + 44;
            for (int n = 0; n < list.Count; n++)
            {
                int i = list[n]; var c = save.Roster[i]; int idx = i;
                float x = 48 + (n % 2) * 500, y = top + (n / 2) * (cardH + 10);
                int at = save.Party.IndexOf(i); bool inParty = at >= 0;
                var card = Btn(s, "", x, y, 480, cardH, () =>
                {
                    if (save.Party.Contains(idx)) save.Remove(idx);
                    else { int e = save.Party.IndexOf(-1); if (e >= 0) save.Party[e] = idx; }
                    ShowFormation();
                }, inParty ? Hex("#3b2f52") : Panel);
                Box(card.transform, 0, 0, 12, cardH, JobColor(c.Def.Job));
                var cf = Frames(c.Def.Id); if (cf != null) Pic(card.transform, cf[0], 22, 8, (cardH - 16) * .85f, cardH - 16);
                Text(card.transform, $"{c.Name}  <size=22><color=#9b93a8>Lv {c.Level}</color></size>", 118, 4, 280, 40, 30, Ink, title: true);
                Text(card.transform, c.Title, 118, 40, 280, 30, 21, Hex("#ffb36b"));
                Text(card.transform, $"{Names.Of(c.Def.Race)} · {Names.Of(c.Def.Job)}" + (c.Def.Shard != Shard.None ? $" · <color=#ff8a5c>{Names.Of(c.Def.Shard)}</color>" : "") + (c.Def.Ranged ? " · 원거리" : " · 근접"), 118, 68, 270, 30, 20, Dim);
                if (inParty) Text(card.transform, at < 2 ? "앞줄" : "뒷줄", 380, 8, 88, 32, 24, Gold, TextAlignmentOptions.Right, true);
                Btn(card.transform, "상세", 386, cardH - 52, 84, 44, () => Detail(c), Hex("#2a2436"), 24);
                MakeDraggable(card.gameObject, i, false);
            }

            // 튜토리얼 (1-1 ~ 2-3): 이 화면에서 배울 것
            float listH = top - ey + ((list.Count + 1) / 2) * (cardH + 10);
            if (current == 0) Coach("place", "영웅 배치", "동료를 끌어서 칸에 놓아요. 위 두 칸이 앞줄(적과 가까움), 아래 세 칸이 뒷줄이에요.\n튼튼한 근접 동료는 앞줄, 원거리·회복 동료는 뒷줄이 좋아요. 칸끼리 끌면 자리를 바꿔요.", 40, 232, 1000, 490);
            else if (current >= 2 && current < Data.TutorialStages) Coach("synergy", "시너지 (특성)", "같은 종족·직업·조각을 가진 동료가 2명이면 특성이 켜져요(노란 칩). 아래에 켜진 효과가 보여요.\n조각을 되찾으면 칩을 눌러 마왕 인장으로 +1을 줄 수도 있어요.", 40, 726, 1000, ey - 726);
            if (current >= 3 && current < Data.TutorialStages) Coach("chainkind", "동료마다 맞는 연결", "'상세'를 누르면 궁극기가 1·2·3연결 때 무엇을 하는지 보여요. 노란 줄이 그 동료에게 가장 잘 맞는 연결이에요.\n1연결형은 바로, 2연결형은 둘, 3연결형은 셋 모아서 쓰세요.", 40, ey, 1000, listH);
            if (current == 5) Coach("combo", "조합", "보스전이에요. 조합을 생각해 보세요.\n· 앞줄 브로크·둠바르가 버티고, 모아가 뒤에서 회복\n· 둠바르 2·3연결로 약화를 쌓아 보스 공격을 줄이고\n· 루미·핌은 3연결로 크게. 3연결을 쓰면 마왕이 동료 모두 공격 +35%\n· 마왕 필살기 뒤 5초는 동료 방어 +30%라 위험할 때 쓰기 좋아요", 40, 232, 1000, 490);

            bool ready = save.PartyCount >= 1;
            Btn(s, ready ? $"출격! ({save.PartyCount}명)" : "동료를 칸에 놓아 주세요", 240, 1790, 600, 110, () =>
            {
                if (save.PartyCount == 0) return;
                var key = $"before:{current}";
                if (current == save.Stage && Story.Scenes.ContainsKey(key) && !seen.Contains(key)) Talk(key, StartBattle);
                else StartBattle();
            }, ready ? Hex("#a82337") : Hex("#2a2436"), 50);
        }

        void MakeDraggable(GameObject go, int roster, bool fromSlot)
        {
            var d = go.AddComponent<DragHero>(); d.Game = this; d.Roster = roster; d.FromSlot = fromSlot;
        }

        internal void DragBegin(int roster, bool fromSlot, Vector2 screen)
        {
            dragRoster = roster; dragFromSlot = fromSlot;
            var fr = Frames(save.Roster[roster].Def.Id);
            ghost = Box(root, 0, 0, 150, 177, new Color(1, 1, 1, .9f), "ghost");
            var img = ghost.GetComponent<Image>(); if (fr != null) { img.sprite = fr[0]; img.preserveAspect = true; }
            ghost.pivot = new Vector2(.5f, .5f);
            DragMove(screen);
        }

        internal void DragMove(Vector2 screen)
        {
            if (ghost == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
            ghost.anchoredPosition = local + new Vector2(540, -960);   // root 가운데 기준 → 왼쪽 위 기준
            for (int k = 0; k < slotRects.Count; k++)
                slotRects[k].GetComponent<Outline>().effectColor = RectTransformUtility.RectangleContainsScreenPoint(slotRects[k], screen, null) ? Color.white : Gold * new Color(1, 1, 1, .7f);
        }

        internal void DragEnd(Vector2 screen)
        {
            if (ghost != null) Destroy(ghost.gameObject);
            ghost = null;
            int target = slotRects.FindIndex(r => RectTransformUtility.RectangleContainsScreenPoint(r, screen, null));
            if (target >= 0) save.Place(dragRoster, target);
            else if (dragFromSlot) save.Remove(dragRoster);   // 칸 밖으로 끌어내면 빠짐
            dragRoster = -1;
            ShowFormation();
        }

        // ================================================================== 동료 상세
        void Detail(Companion c)
        {
            var s = NewScreen();
            Btn(s, "돌아가기", 780, 50, 250, 90, ShowFormation, Hex("#2a2436"), 34);
            var fr = Frames(c.Def.Id);
            if (c.Evolved) Box(s, 70, 150, 310, 340, new Color(1f, .8f, .3f, .14f), "aura");   // 진화한 동료: 금빛
            if (fr != null) Pic(s, fr[0], 60, 120, 330, 390);
            Text(s, c.Title, 430, 118, 620, 40, 30, Hex("#ffb36b"));
            Text(s, c.Name, 430, 150, 620, 80, 60, Gold, title: true);
            Text(s, $"Lv {c.Level} / {Companion.MaxLevel}   경험치 {c.Xp} / {Companion.XpToNext(c.Level)}", 430, 240, 620, 50, 32, Ink);
            Text(s, $"{Names.Of(c.Def.Race)} · {Names.Of(c.Def.Job)}" + (c.Def.Shard != Shard.None ? $" · {Names.Of(c.Def.Shard)}" : "") + (c.Def.Ranged ? " · 원거리" : " · 근접"), 430, 300, 620, 50, 32, Dim);
            Text(s, $"체력 {c.Def.Hp * c.Scale:0}   공격 {c.Def.Atk * c.Scale:0}   방어 {c.Def.Def * c.Scale:0}", 430, 360, 620, 50, 32, Ink);
            Text(s, new string('★', c.Star) + "<color=#3a3247>" + new string('★', Companion.MaxStar - c.Star) + "</color>" + (c.Evolved ? "  <color=#ffd36b>진화</color>" : ""), 60, 470, 330, 44, 30, Gold, TextAlignmentOptions.Center);
            if (!c.Evolved)
            {
                bool can = save.CanEvolve(c);
                string need = $"진화  <size=24>Lv {Data.EvolveLevel} · 별 {Data.EvolveStar}개 · {Data.EvolveGold:N0}골드</size>";
                Btn(s, need, 430, 420, 600, 84, () =>
                {
                    if (!save.Evolve(c))
                    {
                        Banner(c.Level < Data.EvolveLevel ? $"Lv {Data.EvolveLevel}이 되어야 해요" : c.Star < Data.EvolveStar ? $"별이 {Data.EvolveStar}개여야 해요 (여관에서 별 올리기)" : "골드가 모자라요", 1.4f, false);
                        return;
                    }
                    Persist.Save(save, seen); Detail(c);
                    Banner($"진화! {c.FullName}", 1.6f, true);
                }, can ? Hex("#a87a23") : Hex("#2a2436"), 34);
            }
            else Text(s, $"{c.Def.Title}에서 진화 · 능력 ×{Data.EvolveScale} · 궁극기 ×{Data.EvolveUltMul}", 430, 430, 620, 60, 26, Hex("#ffd36b"));
            var u = Box(s, 60, 520, 960, 250, Hex("#3b2414"));
            var ul = c.Def.Ultimate;
            Text(u, $"궁극기  {ul.Name}  ·  {Data.ChainName(ul.Chain)}", 30, 12, 900, 56, 40, Gold, title: true);
            Text(u, ul.Desc, 30, 70, 900, 40, 26, Dim);
            for (int i = 0; i < ul.Stacks.Length; i++)
                Text(u, $"{i + 1}연결  {ul.Stacks[i]}", 30, 112 + i * 42, 900, 40, 28, i == (int)ul.Chain ? Hex("#ffd36b") : Ink);
            Text(s, "기술 표 (10레벨마다 새 기술)", 60, 790, 960, 50, 34, Dim);
            if (c.EvolveReady) Coach("evolve", "진화", $"Lv {Data.EvolveLevel}·★{Data.EvolveStar}가 되면 골드 {Data.EvolveGold:N0}으로 진화할 수 있어요. 이름이 바뀌고 능력 ×{Data.EvolveScale}, 궁극기 ×{Data.EvolveUltMul}.", 420, 410, 620, 104);
            float y = 850;
            foreach (var (lv, id) in c.Def.Learnset)
            {
                var k = Data.Skills[id];
                bool have = c.Skills.Contains(id), dropped = c.Forgotten.Contains(id), locked = lv > c.Level;
                var row = Box(s, 60, y, 960, 140, have ? Hex("#3b2f52") : Panel);
                Text(row, $"Lv {lv}", 20, 16, 120, 50, 32, locked ? Dim : Gold, title: true);
                Text(row, $"{k.Name}  <size=26><color=#9b93a8>{Kind(k)}</color></size>", 150, 12, 620, 60, 40, locked ? Dim : Ink, title: true);
                Text(row, k.Desc, 150, 74, 780, 50, 28, Dim);
                Text(row, have ? "사용 중" : dropped ? "버림 (서고에서 다시)" : locked ? "잠김" : "", 640, 16, 300, 50, 28, have ? Green : Dim, TextAlignmentOptions.Right);
                y += 156;
            }

            // 장비 2칸 (누르면 고르기·강화)
            Text(s, "장비", 60, 1630, 400, 44, 32, Dim, title: true);
            foreach (GearSlot g in new[] { GearSlot.Weapon, GearSlot.Charm })
            {
                var it = save.Worn(c, g); var gg = g;
                var b = Btn(s, "", 60 + (int)g * 490, 1680, 470, 190, () => GearPick(c, gg), it == null ? Panel : GradeColor(it.Grade), 30);
                Text(b.transform, g == GearSlot.Weapon ? "무기" : "장신구", 20, 12, 430, 40, 26, Dim, title: true);
                Text(b.transform, it == null ? "비어 있음 (눌러서 고르기)" : it.Name, 20, 58, 430, 56, it == null ? 28 : 36, it == null ? Dim : Ink, title: it != null);
                if (it != null) Text(b.transform, $"{Item.GradeName(it.Grade)} · {it.Stat}", 20, 120, 430, 44, 26, Gold);
            }
            if (save.Bag.Count > 0) Coach("gear", "장비", "스테이지를 깨면 장비가 나와요. 무기는 공격, 장신구는 체력·방어를 올려요.\n칸을 눌러 장착하고, 골드로 강화(+10까지)하거나 팔 수 있어요.", 50, 1620, 980, 260);
        }

        static Color GradeColor(int g) => g == 3 ? Hex("#5a3a12") : g == 2 ? Hex("#24365a") : Hex("#2e2a36");

        /// <summary>Choose, strengthen or sell the gear for one slot of c.</summary>
        void GearPick(Companion c, GearSlot slot)
        {
            Persist.Save(save, seen);
            var s = NewScreen();
            Text(s, slot == GearSlot.Weapon ? "무기" : "장신구", 48, 50, 600, 80, 64, Gold, title: true);
            Text(s, $"{c.FullName}   ·   골드 <color=#e0a93a>{save.Gold:N0}</color>", 48, 130, 984, 50, 30, Ink);
            Btn(s, "돌아가기", 780, 50, 250, 90, () => Detail(c), Hex("#2a2436"), 34);
            var worn = save.Worn(c, slot);
            var top = Box(s, 40, 200, 1000, 230, worn == null ? Panel : GradeColor(worn.Grade));
            if (worn == null) Text(top, "아무것도 끼지 않았어요. 아래에서 골라 주세요.", 30, 0, 940, 230, 32, Dim, TextAlignmentOptions.Left);
            else
            {
                Text(top, "착용 중", 30, 16, 300, 40, 26, Dim, title: true);
                Text(top, worn.Name, 30, 56, 600, 60, 44, Ink, title: true);
                Text(top, $"{Item.GradeName(worn.Grade)} · {worn.Stat}", 30, 120, 640, 44, 28, Gold);
                bool max = worn.Plus >= Item.MaxPlus;
                Btn(top.transform, max ? "최대 강화" : $"강화 ({worn.UpCost:N0}골드)", 640, 20, 330, 90, () =>
                {
                    if (save.Strengthen(worn)) { Sfx("buff", .7f); GearPick(c, slot); Banner($"강화 성공! {worn.Name}", 1f, false); }
                    else Banner(max ? "더 강화할 수 없어요" : "골드가 모자라요", 1f, false);
                }, !max && save.Gold >= worn.UpCost ? Hex("#a87a23") : Hex("#2a2436"), 30);
                Btn(top.transform, "벗기", 640, 124, 330, 80, () => { save.Equip(c, slot, null); GearPick(c, slot); }, Hex("#2a2436"), 30);
            }
            var list = save.Bag.Where(i => i.Slot == slot && i != worn).OrderByDescending(i => i.Grade).ThenByDescending(i => i.Plus).Take(10).ToList();
            Text(s, list.Count > 0 ? $"가방 ({list.Count}개)" : "가방에 이 칸 장비가 없어요. 스테이지를 깨면 나와요.", 48, 460, 984, 44, 28, Dim);
            float y = 510;
            foreach (var it in list)
            {
                var row = Box(s, 40, y, 1000, 120, GradeColor(it.Grade)); var ii = it;
                Text(row, it.Name, 24, 10, 560, 50, 36, Ink, title: true);
                var who = save.WornBy(it);
                Text(row, $"{Item.GradeName(it.Grade)} · {it.Stat}" + (who != null ? $"  <color=#9b93a8>({who.Name} 착용 중)</color>" : ""), 24, 64, 640, 44, 24, Gold);
                Btn(row.transform, "장착", 670, 20, 150, 80, () => { save.Equip(c, slot, ii); Sfx("shield", .5f); GearPick(c, slot); }, Hex("#a82337"), 30);
                Btn(row.transform, $"팔기\n<size=20>{it.SellPrice:N0}</size>", 834, 20, 146, 80, () => { save.Sell(ii); GearPick(c, slot); }, Hex("#2a2436"), 26);
                y += 132;
            }
        }

        // ================================================================== 이야기 대화
        /// <summary>A dialogue scene: a big pixel portrait for whoever talks (the king on the left, everyone else on the right), tap to go on.</summary>
        void Talk(string key, Action done)
        {
            if (!Story.Scenes.TryGetValue(key, out var lines)) { done(); return; }
            seen.Add(key); Persist.Save(save, seen);
            int i = 0;
            void show()
            {
                if (i >= lines.Length) { done(); return; }
                var (who, text) = lines[i];
                var s = NewScreen();
                Box(s, 0, 0, 1080, 1920, Hex("#0e0c14"));
                bool left = who == "king";
                Sprite sp = who == "king" ? kingSprite : Frames(who)?[0];
                if (sp != null) Pic(s, sp, left ? 60 : 500, 560, 520, 615, !left && who != "watcher" && who != "sprite" ? false : false);
                var box = Box(s, 40, 1240, 1000, 420, Hex("#211c2b"));
                Box(box, 0, 0, 1000, 8, who == "king" ? Red : Gold);
                Text(box, Story.Speaker.TryGetValue(who, out var nm) ? nm : who, 40, 30, 900, 70, 48, who == "king" ? Red : Gold, title: true);
                Text(box, text, 40, 120, 920, 260, 40, Ink);
                Text(s, $"{i + 1} / {lines.Length}   화면을 누르면 다음", 40, 1680, 1000, 50, 28, Dim, TextAlignmentOptions.Center);
                var tap = s.gameObject.AddComponent<Button>(); s.GetComponent<Image>().raycastTarget = true;
                tap.onClick.AddListener(() => { i++; show(); });
                Btn(s, "건너뛰기", 800, 60, 240, 90, () => { i = lines.Length; show(); }, Hex("#2a2436"), 32);
            }
            show();
        }

        // ================================================================== 합류 (흑백 → 컬러)
        void Join(Companion c, Action done)
        {
            var s = NewScreen();
            Box(s, 0, 0, 1080, 1920, Hex("#0b0a0f"));
            var fr = Frames(c.Def.Id);
            Image gray = null, color = null;
            if (fr != null)
            {
                color = Pic(s, fr[0], 240, 420, 600, 708);
                gray = Pic(s, Gray(c.Def.Id), 240, 420, 600, 708);
                color.color = new Color(1, 1, 1, 0);
            }
            var title = Text(s, $"{c.FullName} 합류!", 0, 1200, 1080, 110, 80, Gold, TextAlignmentOptions.Center, true);
            var sub = Text(s, $"{Names.Of(c.Def.Race)} · {Names.Of(c.Def.Job)}" + (c.Def.Shard != Shard.None ? $" · {Names.Of(c.Def.Shard)}" : "") + $"   ·   궁극기 {c.Def.Ultimate.Name} ({Data.ChainName(c.Def.Ultimate.Chain)})", 0, 1320, 1080, 60, 34, Ink, TextAlignmentOptions.Center);
            title.alpha = 0; sub.alpha = 0;
            joinAnim = (Time.time, gray, color, title, sub);
            var tap = s.gameObject.AddComponent<Button>(); s.GetComponent<Image>().raycastTarget = true;
            tap.onClick.AddListener(() => { if (Time.time - joinAnim.t0 > 1.2f) { joinAnim = default; done(); } });
            Text(s, "화면을 누르면 계속", 0, 1700, 1080, 50, 28, Dim, TextAlignmentOptions.Center);
            later.Add((Time.time + 0.9f, () => { if (joinAnim.color != null) Spark(new Vector2(540, -770), Gold, 40, 420, 14, .9f); }));
        }
        (float t0, Image gray, Image color, TextMeshProUGUI title, TextMeshProUGUI sub) joinAnim;

        Sprite Gray(string id)
        {
            var t = Resources.Load<Texture2D>("Art/units/" + id + "_gray");   // units.py가 만든 흑백 시트
            if (t == null) return Frames(id)?[0];
            t.filterMode = FilterMode.Point;
            return Sprite.Create(t, new Rect(0, 0, FW, FH), new Vector2(.5f, 0), 16);
        }

        void LateUpdate()
        {
            if (joinAnim.color != null)   // (Awake에서 시작하면 Time.time이 0이라 시간 대신 그림이 있는지로 판단)
            {
                float k = Mathf.Clamp01((Time.time - joinAnim.t0 - .6f) / .8f);   // 0.6초 흑백 → 0.8초 동안 컬러로
                joinAnim.color.color = new Color(1, 1, 1, k);
                joinAnim.gray.color = new Color(1, 1, 1, 1 - k);
                joinAnim.title.alpha = joinAnim.sub.alpha = Mathf.Clamp01((Time.time - joinAnim.t0 - 1.2f) / .4f);
            }
            if (battle == null) for (int i = later.Count - 1; i >= 0; i--) if (Time.time >= later[i].at) { var a = later[i].act; later.RemoveAt(i); a(); }
            if (battle == null) TickPops();
        }

        // ================================================================== 전투
        Battle battle;
        float acc, speed = 1; bool auto;
        readonly Dictionary<Fighter, UnitView> views = new();
        int shownWave = -1;
        RectTransform stage, barRoot, fxRoot; Image kingFill; TextMeshProUGUI kingLabel, waveText, timeText;
        readonly List<Pop> pops = new();
        Button autoBtn, speedBtn;
        int seed = 1;

        sealed class UnitView { public RectTransform Rt; public RectTransform Hp, Shield; public TextMeshProUGUI Status, Name; public Image Body; public float Flash; public Sprite[] F; public float AtkUntil, HitUntil, Seed, DeadAt = -1; public Vector2 Pos, Target, Home; public bool Walking; public CanvasGroup G; public RectTransform BodyRt; public float FlipX = 1, Punch, KnockAmt = 12; }
        sealed class Pop { public RectTransform Rt; public float Age, Life, Stop = 99f, Grow = 1; public Vector2 From, Vel; public CanvasGroup G; }   // Grow: 처음 크기 배율 → 0.15초 만에 1로   // Stop: 이 시간 뒤엔 멈춤

        void StartBattle()
        {
            battle = new Battle(save, seed++, current);
            views.Clear(); pops.Clear(); shownWave = -1; acc = 0;
            var s = NewScreen();
            Text(s, battle.Stage.name, 40, 30, 760, 60, 44, Gold, title: true);
            waveText = Text(s, "", 40, 88, 500, 44, 30, Dim);
            timeText = Text(s, "", 640, 36, 400, 56, 40, Ink, TextAlignmentOptions.Right, true);
            // 시너지 아이콘
            var syn = battle.Syn; float sx = 40;
            for (int k = 0; k < Synergies.All.Length; k++)
                if (syn.On(k)) { var b = Box(s, sx, 140, 170, 52, Hex("#3b2f52")); Text(b, Synergies.All[k].name, 0, 0, 170, 52, 28, Gold, TextAlignmentOptions.Center, true); sx += 182; }

            stage = Box(s, 0, 210, 1080, 980, Hex("#1b1724"), "stage");
            // 배경: 먼 기둥 실루엣(느리게)과 바닥 돌(빠르게). 웨이브 사이에 왼쪽으로 흘러 '앞으로 나아가는' 느낌
            far = Box(stage, 0, 0, 1080, 980, new Color(0, 0, 0, 0), "far"); near = Box(stage, 0, 0, 1080, 980, new Color(0, 0, 0, 0), "ground");
            for (int i = 0; i < 6; i++) { Box(far, 30, i * 200, 34, 120, Hex("#221d2d")); Box(far, 1016, i * 200 + 100, 34, 120, Hex("#221d2d")); }   // 길가 기둥
            for (int i = 0; i < 40; i++) Box(near, 80 + (i * 197) % 920, (i * 71) % 1080, 30 + (i * 31) % 50, 10, Hex("#2a2436"));             // 바닥 돌
            scroll = 0; advanceUntil = 0;
            foreach (var a in battle.Allies) views[a] = MakeUnit(a);
            fxRoot = Box(s, 0, 0, 1080, 1920, new Color(0, 0, 0, 0), "fx");

            // 블록 줄 9칸 + 마왕 칸
            Text(s, "궁극기 블록 — 같은 동료가 붙으면 2·3연결, 눌러서 쓰기", 30, 1210, 1000, 40, 28, Dim);
            barRoot = Box(s, 20, 1260, 920, 170, Panel, "bar");
            var king = Box(s, 948, 1250, 116, 190, Hex("#2a1020"), "king");
            var kingFace = Box(king, 8, 8, 100, 118, Color.white);
            if (kingSprite) { var img = kingFace.GetComponent<Image>(); img.sprite = kingSprite; img.preserveAspect = true; }
            var fill = Box(king, 0, 0, 116, 190, new Color(.66f, .14f, .22f, .55f), "fill").GetComponent<Image>();
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Vertical; fill.fillOrigin = 0; kingFill = fill;
            kingLabel = Text(king, "", 0, 128, 116, 60, 26, Ink, TextAlignmentOptions.Center, true);
            var kb = king.gameObject.AddComponent<Button>(); king.GetComponent<Image>().raycastTarget = true;
            kb.onClick.AddListener(() => { if (battle != null && battle.UseKing()) Drain(); });

            if (!save.AutoUnlocked) auto = false;
            autoBtn = Btn(s, "자동 끔", 40, 1480, 300, 110, () =>
            {
                if (!save.AutoUnlocked) { Banner("2-3을 깨면 자동 전투가 열려요", 1.2f, false); return; }
                auto = !auto; Label(autoBtn, auto ? "자동 켬" : "자동 끔");
            }, save.AutoUnlocked ? (Color?)null : Hex("#1a1622"));
            speedBtn = Btn(s, "×1", 370, 1480, 200, 110, () => { speed = speed == 1 ? 2 : 1; Label(speedBtn, speed == 1 ? "×1" : "×2"); });
            Btn(s, "그만두기", 760, 1480, 280, 110, ShowMap, Hex("#2a2436"));
            Label(autoBtn, !save.AutoUnlocked ? "자동 (잠김)" : auto ? "자동 켬" : "자동 끔"); Label(speedBtn, speed == 1 ? "×1" : "×2");
            Text(s, "자동은 블록을 오는 대로 1연결로 써요. 직접 하면 동료마다 맞는 연결로.\n마왕: 3연결 때 동료 모두 공격 +35%, 필살기 때 방어 +30%", 40, 1620, 1000, 120, 28, Dim);
        }

        static void Label(Button b, string s) => b.GetComponentInChildren<TextMeshProUGUI>().text = s;

        Vector2 SlotPos(Fighter f)
        {
            // 세로 전투: 아군은 아래, 적은 위. 앞줄(2칸)이 가운데 쪽, 뒷줄(3칸)이 바깥쪽 (편성 화면과 같은 방향)
            bool ally = f.Side == 0; bool front = f.Front;
            int col = front ? f.Slot : f.Slot - 2;
            float cx = front ? 360 + col * 360 : 190 + col * 350;          // 몸 가운데 x
            float y = ally ? (front ? 540 : 760) : (front ? 300 : 80);    // 칸 위쪽 y (무대 안)
            return new Vector2(cx - 80, y);
        }

        /// <summary>The view of the enemy a melee unit goes for, as the rules pick it: the lowest front slot alive, else the lowest back slot.</summary>
        Fighter MeleeFoe(Fighter f)
        {
            var foes = (f.Side == 0 ? battle.Enemies : battle.Allies).Where(e => e.Alive && views.ContainsKey(e)).ToList();
            if (foes.Count == 0) return null;
            var front = foes.Where(e => e.Front).ToList();
            return (front.Count > 0 ? front : foes).OrderBy(e => e.Slot).First();
        }

        /// <summary>Where a melee unit stands to hit its target: in front of it (x too), so when a target falls it walks over to the next one.
        /// Two melee units going for each other meet halfway; several on one target stand side by side.</summary>
        Vector2 MeleeSpot(Fighter f, UnitView v)
        {
            var foe = MeleeFoe(f); if (foe == null) return v.Home;
            var fv = views[foe];
            bool mutual = !foe.Def.Ranged && MeleeFoe(foe) == f;
            float x = mutual ? (v.Home.x + fv.Home.x) / 2 : fv.Home.x;
            var mates = (f.Side == 0 ? battle.Allies : battle.Enemies).Where(a => a.Alive && !a.Def.Ranged && MeleeFoe(a) == foe).OrderBy(a => a.Slot).ToList();
            if (mates.Count > 1) x += (mates.IndexOf(f) - (mates.Count - 1) / 2f) * 170;
            float y = f.Side == 0 ? Mathf.Clamp(fv.Home.y + 200, 260, 760) : Mathf.Clamp(fv.Home.y - 200, 80, 560);
            if (mutual) y = f.Side == 0 ? Mathf.Max(y, (v.Home.y + fv.Home.y) / 2 + 90) : Mathf.Min(y, (v.Home.y + fv.Home.y) / 2 - 90);
            return new Vector2(Mathf.Clamp(x, 0, 920), y);
        }

        /// <summary>Where a unit fights from: melee units step out to the middle line, ranged ones keep their place (AFK style).</summary>
        Vector2 Engage(Fighter f)
        {
            var p = SlotPos(f);
            return p;   // 근접은 싸우는 동안 노리는 적 쪽으로 위아래로 다가감 (Refresh)
        }

        UnitView MakeUnit(Fighter f)
        {
            var p = SlotPos(f);
            var rt = Box(stage, p.x, p.y, 160, 170, new Color(0, 0, 0, 0), f.Def.Name);
            var shadow = Box(rt, 20, 150, 120, 18, new Color(0, 0, 0, .35f));
            var fr = Frames(f.Def.Id);
            bool boss = f.Def.Id == "golem";
            RectTransform body;
            if (fr != null)
            {
                float w = boss ? 198 : 132, h = boss ? 234 : 156;   // 픽셀 3배 (보스 4.5배)
                body = Pic(rt, fr[0], 80 - w / 2, 150 - h, w, h, f.Side == 1).rectTransform;
            }
            else
            {
                body = Box(rt, 20, 30, 120, 120, f.Side == 0 ? JobColor(f.Def.Job) : Hex("#7a3a3a"));
                Text(body, f.Def.Name.Substring(0, 1), 0, 0, 120, 120, 64, new Color(1, 1, 1, .85f), TextAlignmentOptions.Center, true);
            }
            if (f.Side == 0 && f.UltMul > 1) { var aura = Box(rt, 14, 20, 132, 136, new Color(1f, .8f, .3f, .16f), "aura"); aura.SetSiblingIndex(1); }   // 진화한 동료: 금빛
            body.pivot = new Vector2(.5f, 0); body.anchoredPosition = new Vector2(80, -150);   // 발밑 기준 (찌그러짐이 발에서)
            var name = Text(rt, f.Name, -40, boss ? -90 : -14, 240, 30, 24, Ink, TextAlignmentOptions.Center);
            Box(rt, 10, 158, 140, 12, Hex("#0c0a10"));
            var hp = Box(rt, 10, 158, 140, 12, f.Side == 0 ? Green : Red);
            var sh = Box(rt, 10, 152, 0, 6, Blue);
            var status = Text(rt, "", -40, 172, 240, 30, 22, Hex("#ffb070"), TextAlignmentOptions.Center);
            var uv = new UnitView { BodyRt = body, FlipX = Mathf.Sign(body.localScale.x), Rt = rt, Hp = hp, Shield = sh, Status = status, Name = name, Body = body.GetComponent<Image>(), F = fr, Seed = UnityEngine.Random.value };
            uv.Target = uv.Home = Engage(f); uv.G = rt.gameObject.AddComponent<CanvasGroup>();
            uv.Pos = f.Side == 1 ? uv.Target - new Vector2(0, 360) : uv.Target;   // 적은 위쪽 밖에서 걸어 내려옴
            return uv;
        }

        void Update()
        {
            if (battle == null) return;
            if (coach != null) return;   // 튜토리얼 안내가 떠 있으면 전투가 멈춤
            if (Time.unscaledTime < stopUntil) { TickPops(); return; }   // 큰 타격: 아주 잠깐 멈춤 (손맛)
            TutorialInBattle();
            if (coach != null) return;
            acc += Time.deltaTime * speed;
            int guard = 0;
            while (acc >= Battle.Step && battle.Result == 0 && guard++ < 20)
            {
                acc -= Battle.Step;
                if (auto)
                {
                    if (battle.KingReady) battle.UseKing();
                    if (battle.Bar.Count > 0) battle.UseBlock(0, true);   // 자동: 오는 대로 (연결을 모으지 않음)
                }
                battle.Tick();
            }
            // 시험용: ?debug=cutin 이면 3초마다 첫 동료의 3연결을 일부러 만들어 씀
            if (cutinTest && battle.Time > cutinNext) { cutinNext += 3f; battle.Bar.Clear(); for (int i = 0; i < 3; i++) battle.Bar.Add(new Block(0)); battle.UseBlock(0); }
            if (battle.Spawned != shownWave)   // 웨이브 번호가 아니라 '새 적이 실제로 나왔는지'로 (전엔 1초 빈틈에 옛 적을 다시 그려 새 적이 안 보였음)
            {
                foreach (var kv in views.Where(kv => kv.Key.Side == 1).ToList()) { Destroy(kv.Value.Rt.gameObject); views.Remove(kv.Key); }
                foreach (var e in battle.Enemies) views[e] = MakeUnit(e);
                shownWave = battle.Spawned;
            }
            Drain();
            Refresh();
            if (battle.Result != 0 && resultAt < 0) resultAt = Time.time + 1.2f;
            if (resultAt > 0 && Time.time >= resultAt) { resultAt = -1; ShowResult(); }
        }
        float resultAt = -1;
        bool cutinTest; float cutinNext = 3f;

        void Refresh()
        {
            waveText.text = $"웨이브 {battle.Wave + 1} / {battle.Stage.waves.Length}";
            timeText.text = $"남은 시간 {battle.TimeLeft:0}초"; timeText.color = battle.TimeLeft < 15 ? Red : Ink;
            foreach (var (f, v) in views)
            {
                float k = Mathf.Clamp01(f.Hp / f.MaxHp);
                v.Hp.sizeDelta = new Vector2(140 * k, 12);
                v.Shield.sizeDelta = new Vector2(Mathf.Min(140, 140 * f.Shield / f.MaxHp), 6);
                v.Status.text = (f.BurnLeft > 0 ? "화상 " : "") + (f.StunLeft > 0 ? "기절" : "");
                v.Flash = Mathf.Max(0, v.Flash - Time.deltaTime * 4);
                float now = Time.time;
                if (v.F != null)
                {
                    int fi = !f.Alive || now < v.HitUntil ? 4 : now < v.AtkUntil ? (v.AtkUntil - now > .14f ? 2 : 3) : ((int)((now + v.Seed) * 2.2f) % 2);
                    v.Body.sprite = v.F[fi];
                    v.Body.color = !f.Alive ? new Color(.35f, .33f, .4f, .55f) : Color.Lerp(Color.white, new Color(1f, .45f, .45f), v.Flash);
                }
                else
                {
                    var baseC = f.Side == 0 ? JobColor(f.Def.Job) : Hex("#7a3a3a");
                    v.Body.color = !f.Alive ? Hex("#2a2630") : Color.Lerp(baseC, Color.white, v.Flash);
                }
                float dir = f.Side == 0 ? 1 : -1;   // 아군은 위로(앞), 적은 아래로(앞)
                // 근접은 노리는 적(앞줄이 먼저, 없으면 뒷줄) 바로 앞까지 걸어감: 뒷줄만 남아도 쫓아감
                bool advancing = Time.time < advanceUntil;
                if (advancing && f.Side == 0) v.Target = v.Home;
                else if (!f.Def.Ranged && f.Alive) v.Target = MeleeSpot(f, v);   // 상대의 '자리'를 기준으로 (서로 쫓다 한쪽으로 밀리지 않게)
                var to = v.Target - v.Pos;
                v.Walking = to.magnitude > 2 && f.Alive;
                if (v.Walking) v.Pos += to.normalized * Mathf.Min(to.magnitude, 360 * Time.deltaTime);
                if (advancing && f.Side == 0 && f.Alive && v.F != null) { v.Walking = true; }   // 제자리로 돌아가는 동안에도 앞을 보고 걸음 (바닥이 흘러서 앞으로 가는 것처럼)
                float lunge = !f.Def.Ranged && now < v.AtkUntil ? Mathf.Sin(Mathf.Clamp01(1 - (v.AtkUntil - now) / .28f) * Mathf.PI) * 38 * dir : 0;   // 앞으로 찍고 돌아옴
                float knock = v.Flash > 0 ? -v.KnockAmt * dir * v.Flash : 0;                                                                      // 맞으면 살짝 밀림
                float bob = v.Walking ? Mathf.Abs(Mathf.Sin((now + v.Seed) * 14)) * -8 : 0;
                if (!f.Alive && v.DeadAt < 0) v.DeadAt = now;
                float fall = v.DeadAt >= 0 ? Mathf.Min(1, (now - v.DeadAt) * 3) * 18 : 0;
                v.Punch = Mathf.Max(0, v.Punch - Time.deltaTime * 7);
                if (v.BodyRt) v.BodyRt.localScale = new Vector3(v.FlipX * (1 + .2f * v.Punch), 1 - .16f * v.Punch, 1);   // 맞으면 납작해졌다 돌아옴
                v.Rt.anchoredPosition = new Vector2(v.Pos.x, -(v.Pos.y - lunge - knock + bob + fall));   // 찌르기·밀림은 위아래로
                // 쓰러진 캐릭터는 0.5초 동안 흐려진 뒤 전투 화면에서 사라짐 (블록 줄에는 회색으로 남음)
                v.G.alpha = v.DeadAt < 0 ? 1 : Mathf.Clamp01(1 - (now - v.DeadAt) * 2);
                if (v.G.alpha <= 0 && v.Rt.gameObject.activeSelf) v.Rt.gameObject.SetActive(false);
                if (v.F != null && v.Walking) v.Body.sprite = v.F[(int)((now + v.Seed) * 8) % 2];
            }
            if (Time.time < advanceUntil)
            {
                scroll += 520 * Time.deltaTime;
                // 위로 나아가니 바닥과 기둥이 아래로 흐름 (anchoredPosition.y는 아래가 음수)
                foreach (RectTransform c in near) { var p0 = c.anchoredPosition; p0.y -= 520 * Time.deltaTime; if (p0.y < -1080) p0.y += 1080; c.anchoredPosition = p0; }
                foreach (RectTransform c in far) { var p0 = c.anchoredPosition; p0.y -= 380 * Time.deltaTime; if (p0.y < -1200) p0.y += 1200; c.anchoredPosition = p0; }
            }
            for (int i = later.Count - 1; i >= 0; i--) if (Time.time >= later[i].at) { var a = later[i].act; later.RemoveAt(i); a(); }
            DrawBar();
            kingFill.fillAmount = battle.KingGauge / Data.KingCharge;
            kingLabel.text = battle.KingReady ? "<color=#e0a93a>마왕!</color>" : $"{Data.KingCharge - battle.KingGauge:0}초";
            TickPops();
        }

        void TickPops()
        {
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var p = pops[i]; p.Age += Time.deltaTime;
                if (p.Rt == null) { pops.RemoveAt(i); continue; }   // 화면이 바뀌어 사라진 것
                float t = p.Age / p.Life;
                p.Rt.anchoredPosition = p.From + p.Vel * Mathf.Min(p.Age, p.Stop);
                if (p.Grow != 1) { float k = 1 + (p.Grow - 1) * Mathf.Max(0, 1 - p.Age / .15f); p.Rt.localScale = new Vector3(k, k, 1); }
                p.G.alpha = t < .7f ? 1 : 1 - (t - .7f) / .3f;
                if (t >= 1) { Destroy(p.Rt.gameObject); pops.RemoveAt(i); }
            }
        }

        // the bar: blocks coloured by their owner, groups bracketed with their chain count
        int barVersion = -1;
        void DrawBar()
        {
            int ver = battle.Bar.Count * 1000 + battle.Bar.Select((b, i) => b.Owner * (i + 1)).Sum() + battle.Allies.Count(a => !a.Alive) * 77;
            if (ver == barVersion) return; barVersion = ver;
            foreach (Transform c in barRoot) Destroy(c.gameObject);
            const float W = 92, G = 8;
            foreach (var (start, len) in battle.Groups())
            {
                var owner = battle.Allies.FirstOrDefault(a => a.Slot == battle.Bar[start].Owner);
                bool dead = owner == null || !owner.Alive;
                var grp = Box(barRoot, 10 + start * (W + G) - 4, 6, len * (W + G) - G + 8, 158, len >= 2 ? (len == 3 ? Gold : Hex("#b9a6d8")) : new Color(0, 0, 0, 0));
                for (int k = 0; k < len; k++)
                {
                    int idx = start + k;
                    var b = Box(barRoot, 10 + idx * (W + G), 10, W, 150, dead ? Hex("#3a3640") : JobColor(owner.Def.Job), "block");
                    b.GetComponent<Image>().raycastTarget = true;
                    var fc = owner != null ? Face(owner.Def.Id) : null;
                    if (fc != null) { var im = Pic(b, fc, 4, 14, W - 8, 74); if (dead) im.color = new Color(.5f, .5f, .5f, .6f); }
                    else Text(b, owner?.Def.Name.Substring(0, 1) ?? "?", 0, 20, W, 70, 52, Ink, TextAlignmentOptions.Center, true);
                    if (k == len - 1 && len >= 2) Text(b, $"×{len}", 0, 98, W, 44, 34, Bg, TextAlignmentOptions.Center, true);
                    var btn = b.gameObject.AddComponent<Button>();
                    btn.onClick.AddListener(() => { if (battle != null && battle.UseBlock(idx)) { Sfx("tap", .6f); barVersion = -1; Drain(); } });
                }
            }
        }

        void Drain()
        {
            foreach (var e in battle.Events)
            {
                UnitView v = e.Dst != null && views.TryGetValue(e.Dst, out var x) ? x : null;
                switch (e.Kind)
                {
                    case "hit":
                        {
                            var hv = v; var amount = e.Amount; bool foe = e.Dst.Side == 0; int tier = e.Chain; bool melee = e.Src != null && !e.Src.Def.Ranged;
                            Action land = () =>
                            {
                                if (hv == null) return;
                                hv.HitUntil = Time.time + (tier > 0 ? .24f : .16f); hv.Flash = 1;
                                hv.Punch = tier >= 3 ? 1.3f : tier > 0 ? 1f : .6f; hv.KnockAmt = tier >= 3 ? 46 : tier > 0 ? 30 : 14;
                                var at = Center(hv);
                                if (amount < 1) { PopAt(hv, "막음", Blue, 30); Sfx("shield", .4f); return; }   // 방어막이 다 막음
                                if (tier >= 3) PopAt(hv, $"{Mathf.RoundToInt(amount)}", Gold, 58, 0, 1.9f);
                                else if (tier > 0) PopAt(hv, $"{Mathf.RoundToInt(amount)}", Hex("#ffd36b"), 46, 0, 1.6f);
                                else PopAt(hv, $"{Mathf.RoundToInt(amount)}", foe ? Red : Ink, 36, 0, 1.35f);
                                Spark(at, Hex("#fff2d0"), tier > 0 ? 10 : 5, tier > 0 ? 260 : 170, tier > 0 ? 12 : 8);
                                if (melee || tier > 0) Slash(at, tier > 0 ? 190 : 120, tier > 0 ? Hex("#fff6c0") : Color.white);
                                if (tier >= 3) Ring(at, Hex("#fff2d0"), 140);
                                HitStop(tier >= 4 ? .14f : tier >= 3 ? .1f : tier == 2 ? .06f : tier == 1 ? .035f : 0);
                                Sfx(tier >= 3 ? "boom" : tier > 0 ? "hit_big" : "hit", foe ? .55f : .8f);
                            };
                            if (e.Src != null && views.TryGetValue(e.Src, out var av))
                            {
                                if (Time.time > av.AtkUntil) av.AtkUntil = Time.time + .28f;
                                if (e.Src.Def.Ranged && hv != null) { Shot(av, hv, e.Src); Sfx(e.Src.Def.Job == Job.Mage || e.Src.Def.Job == Job.Priest ? "magic" : "shot", .5f); later.Add((Time.time + .22f, land)); break; }
                            }
                            land();
                            break;
                        }
                    case "burn": break;
                    case "heal": if (v != null && e.Amount >= 1) { PopAt(v, $"+{Mathf.RoundToInt(e.Amount)}", Green, 34, 0, 1.3f); Sfx("heal", .5f); } break;
                    case "shield": if (v != null) { PopAt(v, "방어막", Blue, 28); Sfx("shield", .5f); } break;
                    case "stun": if (v != null) PopAt(v, "기절!", Hex("#ffd36b"), 30); break;
                    case "debuff": if (v != null) { PopAt(v, e.Text, Hex("#9fd8ff"), 28, -40); Sfx("debuff", .5f); } break;
                    case "buff": if (v != null) { PopAt(v, e.Text, Hex("#ffb36b"), 28, -40); Sfx("buff", .45f); } break;
                    case "ko": if (v != null) { PopAt(v, "쓰러짐", Dim, 30); Sfx("ko", .8f); } break;
                    case "block": Sfx("drop", .4f); break;
                    case "skill":
                    case "ult":
                        if (e.Src != null && views.TryGetValue(e.Src, out var sv))
                        {
                            sv.AtkUntil = Time.time + .28f;
                            bool ult = e.Kind == "ult";
                            PopAt(sv, ult && e.Chain > 1 ? $"{e.Text} ×{e.Chain}" : e.Text, ult ? Gold : Hex("#d7c7ff"), ult ? 32 : 24, 30);
                            SkillFx(e.Src, e.Eff, ult ? 1 + e.Chain : 1);
                            Sfx(ult ? $"ult{Mathf.Clamp(e.Chain, 1, 3)}" : "magic", ult ? 1f : .45f);
                        }
                        break;
                    case "king":
                        KingCutIn(); Sfx("boom", 1f);
                        foreach (var en in battle.Enemies.Where(x => x.Alive && views.ContainsKey(x))) { var c0 = Center(views[en]); later.Add((Time.time + .5f, () => { Spark(c0, Hex("#d84a52"), 14, 220, 12); Spark(c0, Hex("#2a1020"), 8, 160, 14); Ring(c0, Hex("#d84a52"), 150); })); }
                        break;
                    case "wave": Banner($"웨이브 {e.Text}", 0.9f, false); Sfx("wave", .7f); break;
                    case "cleared": advanceUntil = Time.time + 1.4f; break;
                }
            }
            battle.Events.Clear();
        }

        void PopAt(UnitView v, string s, Color c, float size, float dy = 0, float grow = 1)
        {
            var p = v.Rt.anchoredPosition + new Vector2(0, -210 + dy); // stage is 210 below the top of the page
            var t = Text(fxRoot, s, p.x - 60, -p.y, 280, 50, size, c, TextAlignmentOptions.Center, true);
            var g = t.gameObject.AddComponent<CanvasGroup>();
            t.rectTransform.pivot = new Vector2(.5f, .5f); t.rectTransform.anchoredPosition += new Vector2(140, -25);   // 가운데 기준으로 커졌다 줄어듦
            pops.Add(new Pop { Rt = t.rectTransform, From = t.rectTransform.anchoredPosition, Vel = new Vector2(UnityEngine.Random.Range(-20f, 20f), 90), Life = .9f, G = g, Grow = grow });
        }

        /// <summary>A quick white streak across the target (a cut), gone in a blink.</summary>
        void Slash(Vector2 at, float len, Color c)
        {
            var b = Box(fxRoot, at.x, -at.y, len, 10, c, "slash");
            b.pivot = new Vector2(.5f, .5f); b.anchoredPosition = new Vector2(at.x, at.y);
            b.localRotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(25f, 60f) * (UnityEngine.Random.value < .5f ? 1 : -1));
            var g = b.gameObject.AddComponent<CanvasGroup>();
            pops.Add(new Pop { Rt = b, From = b.anchoredPosition, Vel = Vector2.zero, Life = .14f, G = g, Grow = 1.5f });
        }

        // ---- 타격 순간 멈춤과 효과음
        float stopUntil;
        void HitStop(float secs) { if (secs > 0) stopUntil = Mathf.Max(stopUntil, Time.unscaledTime + secs); }

        readonly Dictionary<string, AudioClip> clips = new();
        readonly Dictionary<string, float> lastSfx = new();
        AudioSource[] voices; int nextVoice;
        void Sfx(string name, float vol = 1)
        {
            if (voices == null)
            {
                voices = new AudioSource[10];
                for (int i = 0; i < voices.Length; i++) { voices[i] = gameObject.AddComponent<AudioSource>(); voices[i].playOnAwake = false; }
            }
            if (lastSfx.TryGetValue(name, out var last) && Time.unscaledTime - last < .05f) return;   // 같은 소리가 한꺼번에 겹치지 않게
            lastSfx[name] = Time.unscaledTime;
            if (!clips.TryGetValue(name, out var clip)) clips[name] = clip = Resources.Load<AudioClip>("Audio/" + name);
            if (clip == null) return;
            var src = voices[nextVoice++ % voices.Length];
            src.pitch = UnityEngine.Random.Range(.93f, 1.07f); src.volume = vol * .8f; src.clip = clip; src.Play();
        }

        void Banner(string s, float life, bool big)
        {
            var b = Box(fxRoot ? fxRoot : screen, 0, big ? 520 : 600, 1080, big ? 200 : 110, new Color(.05f, .04f, .08f, .85f));
            if (big) Box(b, 0, 0, 1080, 8, Gold);
            Text(b, s, 0, 0, 1080, big ? 200 : 110, big ? 60 : 44, Ink, TextAlignmentOptions.Center, true);
            var g = b.gameObject.AddComponent<CanvasGroup>();
            pops.Add(new Pop { Rt = b, From = b.anchoredPosition, Vel = Vector2.zero, Life = life, G = g });
        }

        // 마왕은 필살기를 쓸 때만 무대 가운데에 나타난다
        readonly List<(float at, Action act)> later = new();
        RectTransform far, near; float scroll, advanceUntil;

        Vector2 Center(UnitView v) => v.Rt.anchoredPosition + new Vector2(80, -210 - 80);   // 무대 안 위치 → 화면 위치(몸 가운데)

        /// <summary>Little square pixels that fly out and fade (pixel-art sparks).</summary>
        void Spark(Vector2 at, Color c, int n, float speed, float size, float life = .45f, float up = 0)
        {
            for (int i = 0; i < n; i++)
            {
                var d = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(.4f, 1f) * speed + new Vector2(0, up);
                var b = Box(fxRoot ? fxRoot : screen, at.x, -at.y, size, size, c, "spark");
                var g = b.gameObject.AddComponent<CanvasGroup>();
                pops.Add(new Pop { Rt = b, From = b.anchoredPosition, Vel = d, Life = life * UnityEngine.Random.Range(.7f, 1.2f), G = g });
            }
        }

        /// <summary>A ranged attack: a short bolt flies from the shooter to the target.</summary>
        void Shot(UnitView from, UnitView to, Fighter src)
        {
            var a = Center(from) + new Vector2(0, src.Side == 0 ? 50 : -50); var b2 = Center(to);
            var c = src.Def.Job switch { Job.Mage => Hex("#b48cff"), Job.Priest => Hex("#9cf0a0"), Job.Rogue => Hex("#d8dde6"), _ => Hex("#e8c890") };
            var bolt = Box(fxRoot, a.x, -a.y, src.Def.Job == Job.Mage ? 18 : 6, src.Def.Job == Job.Mage ? 18 : 26, c, "shot");   // 세로 전투: 화살은 세로로
            var g = bolt.gameObject.AddComponent<CanvasGroup>();
            pops.Add(new Pop { Rt = bolt, From = bolt.anchoredPosition, Vel = (b2 - a) / .22f, Stop = .22f, Life = .24f, G = g });
        }

        /// <summary>What a skill looks like when it goes off: colour and shape by its effect, bigger for a chained ultimate.</summary>
        void SkillFx(Fighter src, Effect eff, int power)
        {
            var targets = new List<UnitView>();
            var foes = (src.Side == 0 ? battle.Enemies : battle.Allies).Where(x => x.Alive && views.ContainsKey(x)).Select(x => views[x]).ToList();
            var friends = (src.Side == 0 ? battle.Allies : battle.Enemies).Where(x => x.Alive && views.ContainsKey(x)).Select(x => views[x]).ToList();
            int n = 6 + power * 4; float sp = 140 + power * 40, sz = 8 + power * 2;
            switch (eff)
            {
                case Effect.Cleave: foreach (var t in foes) { Spark(Center(t), Hex("#fff2d0"), n, sp, sz); Ring(Center(t), Hex("#ffe08a"), 60 + power * 20); } break;
                case Effect.Burn: foreach (var t in foes.Take(power > 1 ? 3 : 1)) Spark(Center(t), Hex("#ff8a3a"), n, sp * .6f, sz, .7f, 120); break;
                case Effect.Stun: foreach (var t in foes.Take(1)) { Spark(Center(t) + new Vector2(0, 70), Hex("#ffd36b"), n, 90, sz); Ring(Center(t), Hex("#ffd36b"), 70 + power * 15); } break;
                case Effect.Heal: case Effect.HealAll: foreach (var t in eff == Effect.Heal ? friends.Take(1) : friends) Spark(Center(t), Hex("#9cf0a0"), n, 60, sz, .8f, 160); break;
                case Effect.Shield: foreach (var t in friends.Where(f2 => true).Take(power > 1 ? 2 : 1)) Ring(Center(t), Hex("#7fb6ff"), 90 + power * 10); break;
                default: foreach (var t in foes.Take(1)) { Spark(Center(t), Hex("#ffffff"), n, sp, sz); Ring(Center(t), Hex("#ffffff"), 50 + power * 20); } break;
            }
        }

        /// <summary>A square ring that grows and fades (shockwave, shield bubble).</summary>
        void Ring(Vector2 at, Color c, float size)
        {
            // 네 변을 따로 그린 테두리 (속은 비어 있음)
            var r = Box(fxRoot, at.x - size / 2, -at.y - size / 2, size, size, new Color(0, 0, 0, 0), "ring");
            const float t = 6;
            Box(r, 0, 0, size, t, c); Box(r, 0, size - t, size, t, c); Box(r, 0, 0, t, size, c); Box(r, size - t, 0, t, size, c);
            var g = r.gameObject.AddComponent<CanvasGroup>();
            pops.Add(new Pop { Rt = r, From = r.anchoredPosition, Vel = Vector2.zero, Life = .4f, G = g });
        }

        void KingCutIn()
        {
            var b = Box(fxRoot, 0, 380, 1080, 520, new Color(.12f, .02f, .06f, .9f));
            Box(b, 0, 0, 1080, 10, Red); Box(b, 0, 510, 1080, 10, Red);
            if (kingSprite)
            {
                var face = Box(b, 380, 40, 320, 378, Color.white); var img = face.GetComponent<Image>(); img.sprite = kingSprite; img.preserveAspect = true;
            }
            Text(b, "마왕의 일격", 0, 420, 1080, 90, 64, Gold, TextAlignmentOptions.Center, true);
            var g = b.gameObject.AddComponent<CanvasGroup>();
            pops.Add(new Pop { Rt = b, From = b.anchoredPosition, Vel = Vector2.zero, Life = 1.3f, G = g });
        }

        // ================================================================== 결과와 기술 배우기
        readonly List<string> report = new();
        Action afterResult;

        void ShowResult()
        {
            bool win = battle.Result == 1;
            Sfx(win ? "win" : "lose", .8f);
            int xp = win ? battle.Stage.xp : battle.Stage.xp / 3;
            report.Clear();
            foreach (var c in save.PartyMembers)
            {
                int before = c.Level; var had = c.Skills.ToList();
                int up = c.GainXp(xp);
                if (up > 0)
                {
                    var learned = c.Skills.Except(had).Select(k => Data.Skills[k].Name).ToList();
                    report.Add($"{c.Name}  Lv {before} → {c.Level}" + (learned.Count > 0 ? $"  새 기술: {string.Join(", ", learned)}" : "") + (c.Pending.Count > 0 ? "  <color=#e0a93a>(배울 기술이 기다려요)</color>" : ""));
                }
            }
            bool first = win && current == save.Stage;
            var reward = win ? save.StageReward(current, first) : (0L, 0);
            save.Gold += reward.Item1; save.Gems += reward.Item2;
            var drop = win ? save.Drop(current, first, gacha) : null;
            Companion joined = win ? save.FirstClear(current) : null;
            Persist.Save(save, seen);
            int cleared = current;
            afterResult = () =>
            {
                Action learnThenMap = () => NextLearn();
                Action joinStep = joined != null ? () => Join(joined, learnThenMap) : learnThenMap;
                if (first) Talk($"after:{cleared}", joinStep); else joinStep();
            };
            battle = null;
            var s = NewScreen();
            Text(s, win ? "승리!" : "패배", 0, 260, 1080, 160, 120, win ? Gold : Red, TextAlignmentOptions.Center, true);
            Text(s, $"경험치 +{xp}" + (win ? $"   골드 +{reward.Item1}   소환석 +{reward.Item2}" : ""), 0, 440, 1080, 60, 40, Ink, TextAlignmentOptions.Center);
            if (drop != null) { var db = Box(s, 140, 510, 800, 70, GradeColor(drop.Grade)); Text(db, $"장비 획득: {drop.Name} <size=26><color=#e0a93a>({Item.GradeName(drop.Grade)} · {drop.Stat})</color></size>", 0, 0, 800, 70, 32, Ink, TextAlignmentOptions.Center, true); }
            Text(s, report.Count > 0 ? string.Join("\n", report) : "레벨이 오른 동료는 없어요", 80, 620, 920, 700, 32, Ink);
            Btn(s, "다음", 290, 1500, 500, 140, () => afterResult(), Hex("#a82337"), 52);
        }

        void NextLearn()
        {
            var c = save.Roster.FirstOrDefault(x => x.Pending.Count > 0);
            if (c == null) { ShowMap(); return; }
            var nu = Data.Skills[c.Pending.Peek()];
            var s = NewScreen();
            Text(s, $"{c.Name}  Lv {c.Level}", 60, 120, 960, 80, 56, Gold, title: true);
            Text(s, "새 기술을 배우려 해요!", 60, 200, 960, 60, 40, Ink);
            var card = Box(s, 60, 280, 960, 220, Hex("#3b2f52"));
            Text(card, $"{nu.Name}  <size=30><color=#9b93a8>{Kind(nu)}</color></size>", 30, 20, 900, 70, 48, Ink, title: true);
            Text(card, nu.Desc, 30, 100, 900, 100, 34, Ink);
            Text(s, "기술 칸 4개가 가득 찼어요. 하나를 버리고 배울까요?", 60, 540, 960, 60, 34, Dim);
            for (int i = 0; i < c.Skills.Count; i++)
            {
                var k = Data.Skills[c.Skills[i]]; int idx = i;
                var b = Btn(s, "", 60, 620 + i * 190, 960, 170, () => { c.Resolve(idx); NextLearn(); }, Panel);
                Text(b.transform, $"{k.Name}  <size=28><color=#9b93a8>{Kind(k)}</color></size>", 30, 16, 700, 60, 42, Ink, title: true);
                Text(b.transform, k.Desc, 30, 82, 900, 70, 30, Dim);
                Text(b.transform, "버리고 배우기", 640, 16, 300, 60, 32, Red, TextAlignmentOptions.Right, true);
            }
            Btn(s, $"'{nu.Name}' 배우지 않기", 190, 1420, 700, 130, () => { c.Resolve(-1); NextLearn(); }, Hex("#2a2436"), 42);
            Text(s, "버리거나 배우지 않은 기술은 나중에 거점 서고에서 다시 배울 수 있어요.", 60, 1590, 960, 80, 28, Dim, TextAlignmentOptions.Center);
        }

        static string Kind(SkillDef s) => s.Passive ? "패시브" : $"액티브 · {s.Cooldown:0}초마다";
    }

    /// <summary>Lets a companion card or a filled slot be dragged onto the formation slots.</summary>
    public sealed class DragHero : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Game Game; public int Roster; public bool FromSlot;
        public void OnBeginDrag(PointerEventData e) => Game.DragBegin(Roster, FromSlot, e.position);
        public void OnDrag(PointerEventData e) => Game.DragMove(e.position);
        public void OnEndDrag(PointerEventData e) => Game.DragEnd(e.position);
    }
}
