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
        static readonly Color Bg = Hex("#f3ecdc"), Panel = Hex("#fffaf0"), Line = Hex("#d9c9a3"), Ink = Hex("#3a2a18"),
            Dim = Hex("#7d6e57"), Gold = Hex("#c27a10"), Red = Hex("#cf4a3f"), Green = Hex("#3c9b3c"), Blue = Hex("#4f9ae6");
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static Color JobColor(Job j) => j switch
        {
            Job.Knight => Hex("#8fb2dc"), Job.Warrior => Hex("#dc9c86"), Job.Archer => Hex("#a6c67c"),   // 밝은 파스텔 (진한 색은 무거워서)
            Job.Mage => Hex("#b29ada"), Job.Priest => Hex("#8ccaa8"), _ => Hex("#9aa890"),
        };

        Save save = Save.NewStory();
        int dungeon = -1;                              // 보물 동굴 난이도 (-1 = 이야기 스테이지)
        int tower = -1;                                // 무한 탑 층 (-1 = 탑이 아님)
        bool Side => dungeon >= 0 || tower >= 0;       // 이야기 밖 싸움 (동굴·탑)
        int mapPage = -1;                              // 지도에서 보는 쪽 (2장씩, -1 = 지금 갈 곳이 있는 쪽)
        static long Today => (long)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400);
        (string name, int level, string[][] waves, int xp) StageNow => dungeon >= 0 ? Data.DungeonAt(dungeon, save.Stage) : tower >= 0 ? Data.TowerFloor(tower) : Data.Stages[current];
        int current;                                   // 지금 고른 스테이지
        int previewWave;                               // 편성 화면 적 미리 보기: 몇 번째 무리
        readonly HashSet<string> seen = new();         // 본 이야기 장면
        RectTransform root, screen;
        TMP_FontAsset titleFont, bodyFont, labelFont;   // 제목 도현, 본문 고운돋움, 칭호 리본 주아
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

            muted = PlayerPrefs.GetInt("demonking.mute", 0) == 1;
            bodyFont = MakeFont("Fonts/GowunDodum-Regular"); titleFont = MakeFont("Fonts/DoHyeon-Regular"); labelFont = MakeFont("Fonts/Jua-Regular");
            titleFont.fallbackFontAssetTable = new List<TMP_FontAsset> { bodyFont }; labelFont.fallbackFontAssetTable = new List<TMP_FontAsset> { bodyFont };   // 가운데점(·)·★ 같은 글자는 본문 글꼴로
            var tex = new Texture2D(1, 1); tex.SetPixel(0, 0, Color.white); tex.Apply();
            white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f));
            kingSprite = Resources.Load<Sprite>("Art/demonking");
            if (kingSprite == null) { var t = Resources.Load<Texture2D>("Art/demonking"); if (t) { t.filterMode = FilterMode.Point; kingSprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f)); } }
            // 시험용: 주소 끝에 ?debug=learn 이면 경험치를 미리 줘서 '기술 배우기' 창부터 보여 줌
            var url = Application.absoluteURL;
            Portal.Decide(url);   // CrazyGames에서 열렸으면 SDK를 켠 뒤(저장·언어를 SDK에서 받음) 시작
            if (Portal.OnSite) url = url.Split('?')[0];   // CrazyGames는 주소 뒤에 debug= 등을 붙여 엶 → 시험용 주소 기능(저장 지우기, 화면 건너뛰기)이 켜지지 않게 뒤를 버림 (2026-12-17 미리보기 초기화 원인)
            promo = url.Contains("promo");   // 홍보 영상 녹화용: 동료 레벨을 올리고 자동 전투를 켬
            Battle.FreeMove = !url.Contains("grid");   // 자유 이동이 기본 (주소에 grid면 예전 칸 규칙)
            Portal.Init(() => Boot(url));
        }

        void Boot(string url)
        {
            {   // 언어: 주소 lang=en/ko > 설정에서 고른 것 > CrazyGames가 알려 준 언어 > 브라우저 언어 (한국어가 아니면 영어)
                string pick = PlayerPrefs.GetString("demonking.lang", "");
                if (url.Contains("lang=en")) pick = "en"; else if (url.Contains("lang=ko")) pick = "ko";
                var loc = Portal.Locale;
                if (pick == "" && loc != "") pick = loc.StartsWith("ko") ? "ko" : "en";
                L.Set(pick == "" ? Application.systemLanguage != SystemLanguage.Korean : pick == "en");
                L.LogMissing = url.Contains("debug=");
            }
            Debug.Log("[Portal] url " + url);
            if (url.Contains("debug=") && !Portal.On) Persist.Clear();   // 시험용 주소는 새로 시작 (CrazyGames 시험 모드 crazy=1에서는 저장을 지우지 않음)   // 시험용 주소는 저장을 건드리지 않고 새로 시작
            else if (Persist.Load(save, seen)) { }
            try { FirstScreen(url); }
            catch (Exception e) { Debug.LogError("first screen failed: " + e); Recover(e); }   // 저장이 이상해도 빈 화면에 멈추지 않게
        }

        void FirstScreen(string url)
        {
            if (url.Contains("debug=learn")) { save = new Save(); foreach (var c in save.Roster) c.GainXp(Enumerable.Range(1, 29).Sum(Companion.XpToNext)); NextLearn(); }
            else if (url.Contains("debug=cutin")) { save = new Save(); cutinTest = true; current = 0; StartBattle(); }
            else if (url.Contains("debug=boss")) { Skip(5); current = 5; ShowMap(); }
            else if (url.Contains("debug=base")) { Skip(5); save.IdleSince = Now() - 5 * 3600 - 1200; save.Gems = 1500; save.Roster[0].Memory = 12; ShowBase(); }
            else if (url.Contains("debug=all")) { Skip(6); foreach (var id in new[] { "elf", "wolf" }) save.Joined.Add(id); save.Party[3] = save.Roster.FindIndex(c => c.Def.Id == "elf"); current = 5; ShowFormation(); }
            else if (url.Contains("debug=tut")) { seen.Add("intro"); current = 0; ShowFormation(); }
            else if (url.Contains("debug=gear")) { Skip(Data.GearStage); var m = save.Roster.First(c => c.Def.Id == "mage"); save.Gems = 2000; save.Gold = 9000; save.XpPotions = 5; save.GearShards["mage"] = 70; save.GearShards["imp"] = 25; save.Forge(m, GearSlot.Weapon); seen.Add("tut:done"); Detail(m); }
            else if (url.Contains("debug=bag")) { Skip(Data.GearStage); save.XpPotions = 7; save.GearShards["mage"] = 33; save.GearShards["guard"] = 12; seen.Add("tut:done"); ShowBag(); }
            else if (url.Contains("debug=library")) { Skip(12); var g = save.Roster.First(c => c.Def.Id == "guard"); g.GainXp(Enumerable.Range(g.Level, 32 - g.Level).Sum(Companion.XpToNext)); while (g.Pending.Count > 0) g.Resolve(-1); save.Gold = 5000; seen.Add("tut:done"); Detail(g, ShowMates); }
            else if (url.Contains("debug=tower")) { Skip(Data.TowerStage + 20); save.Tower = 8; seen.Add("tut:done"); if (url.Contains("debug=towerfight")) { tower = 9; StartBattle(); } else ShowTower(); }
            else if (url.Contains("debug=cave")) { Skip(Data.GearStage); seen.Add("tut:done"); ShowDungeon(); }
            else if (url.Contains("debug=evolve")) { Skip(6); var m = save.Roster.First(c => c.Def.Id == "mage"); m.GainXp(Enumerable.Range(1, 25).Sum(Companion.XpToNext)); while (m.Pending.Count > 0) m.Resolve(-1); m.Star = 2; save.Gold = 3000; seen.Add("tut:done"); Detail(m); }
            else if (url.Contains("debug=scene")) { int ch = 0; int.TryParse(new string(url.Substring(url.IndexOf("debug=scene") + 11).TakeWhile(char.IsDigit).ToArray()), out ch); int[] at = { 0, 3, 6, 21, 6, 36, 56, 76, 96, 116, 136 }; Skip(at[Math.Min(ch, 10)]); seen.Add("tut:done"); for (int k = 0; k < 12; k++) seen.Add("tut:" + new[] { "battle", "block", "chain", "king" }[k % 4]); if (ch == 4) dungeon = 1; current = at[Math.Min(ch, 10)]; StartBattle(); }
            else if (url.Contains("debug=map6")) { Skip(80); seen.Add("tut:done"); ShowMap(); }
            else if (url.Contains("debug=map7")) { Skip(100); seen.Add("tut:done"); ShowMap(); }
            else if (url.Contains("debug=map8")) { Skip(120); seen.Add("tut:done"); ShowMap(); }
            else if (url.Contains("debug=map9")) { Skip(140); seen.Add("tut:done"); ShowMap(); }
            else if (url.Contains("debug=map4")) { Skip(40); seen.Add("tut:done"); ShowMap(); }
            else if (url.Contains("debug=map5")) { Skip(60); seen.Add("tut:done"); ShowMap(); }
            else if (url.Contains("debug=seal")) { Skip(80); seen.Add("tut:done"); current = 80; SealPicker(); }   // 조각 셋: 인장 고르기
            else if (url.Contains("debug=losefight")) { Skip(30); seen.Add("tut:done"); current = 30; StartBattle(); auto = true; speed = 2; }   // 스펙 없이 3장: 지는 화면 (안내 확인)
            else if (url.Contains("debug=frostfight")) { Skip(35); seen.Add("tut:done"); current = 35; StartBattle(); }
            else if (url.Contains("debug=place")) { Skip(100); seen.Add("tut:done"); current = 99; previewWave = 1; ShowFormation(); }   // 6장 강적: 적 배치 미리 보기
            else if (url.Contains("debug=frost")) { Skip(36); seen.Add("tut:done"); current = 35; ShowFormation(); }
            else if (url.Contains("debug=map")) { Skip(12); seen.Add("tut:done"); ShowMap(); }
            else if (url.Contains("debug=mates")) { Skip(40); save.Roster.First(c => c.Def.Id == "mage").Memory = 12; save.Gold = 9000; seen.Add("tut:done"); ShowMates(); }
            else if (url.Contains("debug=codex")) { Skip(40); seen.Add("tut:done"); ShowCodex(); }
            else if (url.Contains("debug=settings")) { Skip(40); seen.Add("tut:done"); ShowSettings(); }
            else if (url.Contains("debug=castle")) { Skip(Data.CastleStage); save.Gold = 40000; save.Facility[0] = 2; baseTab = 3; seen.Add("tut:done"); ShowBase(); }
            else if (url.Contains("debug=newmate"))   // 첫 추가 묶음: newmates(목록), newmate=<id>(상세), newfight(전투), newjoin(합류 화면)
            {
                Skip(40); seen.Add("tut:done"); var ids = url.Contains("&b7") ? new[] { "glacier", "chime", "nebula", "flamedancer", "moonshade" } : url.Contains("&b6") ? new[] { "moonhunter", "candy", "librarian", "firework", "badger" } : url.Contains("&b5") ? new[] { "dew", "armor", "mossrock", "acrobat", "hedgehog" } : url.Contains("&b4") ? new[] { "salamander", "snowpriest", "lantern", "courier", "cartographer" } : url.Contains("&b3") ? new[] { "orchard", "squirrel", "astro", "spring", "butler" } : url.Contains("&b2") ? new[] { "pickpocket", "petal", "nurse", "porter" } : new[] { "skel", "baker", "fox", "breeze" };   // &b2: 2차 묶음
                foreach (var id in ids) { var c = save.Roster.First(x => x.Def.Id == id); save.Joined.Add(id); c.GainXp(Enumerable.Range(1, 24).Sum(Companion.XpToNext)); while (c.Pending.Count > 0) c.Resolve(-1); }
                int at = url.IndexOf("debug=newmate=");
                if (at >= 0) Detail(save.Roster.First(x => x.Def.Id == new string(url.Substring(at + 14).TakeWhile(char.IsLetter).ToArray())));
                else ShowMates();
            }
            else if (url.Contains("debug=newfight") || url.Contains("debug=newjoin"))
            {
                Skip(40); seen.Add("tut:done"); var ids = url.Contains("&b7") ? new[] { "glacier", "chime", "nebula", "flamedancer", "moonshade" } : url.Contains("&b6") ? new[] { "moonhunter", "candy", "librarian", "firework", "badger" } : url.Contains("&b5") ? new[] { "dew", "armor", "mossrock", "acrobat", "hedgehog" } : url.Contains("&b4") ? new[] { "salamander", "snowpriest", "lantern", "courier", "cartographer" } : url.Contains("&b3") ? new[] { "orchard", "squirrel", "astro", "spring", "butler" } : url.Contains("&b2") ? new[] { "pickpocket", "petal", "nurse", "porter" } : new[] { "skel", "baker", "fox", "breeze" };   // &b2: 2차 묶음
                if (url.Contains("debug=newjoin")) { Join(save.Roster.First(x => x.Def.Id == ids[2]), ShowMap); }
                else
                {
                    for (int k = 0; k < Math.Min(ids.Length, Save.Slots - 1); k++) { var c = save.Roster.First(x => x.Def.Id == ids[k]); save.Joined.Add(ids[k]); c.GainXp(Enumerable.Range(1, 24).Sum(Companion.XpToNext)); while (c.Pending.Count > 0) c.Resolve(-1); save.Party[k + 1] = save.Roster.IndexOf(c); }
                    current = 30; StartBattle(); auto = true;
                }
            }
            else if (url.Contains("debug=joinfull")) { Skip(56); seen.Add("tut:done"); Join(save.Roster.First(c => c.Def.Id == "veteran"), () => NextLearn()); }
            else if (url.Contains("debug=join")) { Join(save.Roster.First(c => c.Def.Id == "captain"), ShowMap); }
            else if (url.Contains("debug=talk")) { Talk("intro", ShowMap); }
            else if (!seen.Contains("intro")) Talk("intro", ShowMap);
            else ShowMap();
        }

        /// <summary>'처음부터'는 한 번 더 물어봄: 저장이 모두 지워지니까.</summary>
        void ConfirmReset(Transform s)
        {
            var dim = Box(s, 0, 0, 1080, 1920, new Color(.12f, .1f, .08f, .6f), "confirm");
            dim.GetComponent<Image>().raycastTarget = true;   // 뒤 화면을 못 누르게
            var p = Round(Box(dim, 90, 640, 900, 560, Hex("#fbf4e4")));
            Text(p, "처음부터 시작할까요?", 0, 50, 900, 80, 52, Red, TextAlignmentOptions.Center, true);
            Text(p, $"지금까지의 진행이 모두 지워져요.\n{save.Stage}스테이지 진행, 동료 {save.Joined.Count}명, 골드 {save.Gold:N0}, 소환석 {save.Gems:N0}\n되돌릴 수 없어요.", 40, 150, 820, 200, 30, Ink, TextAlignmentOptions.Center);
            Btn(p, "그만두기", 60, 400, 370, 110, () => Destroy(dim.gameObject), Hex("#a9c3ea"), 40);
            Btn(p, "모두 지우고 시작", 470, 400, 370, 110, () => { Persist.Clear(); save = Save.NewStory(); seen.Clear(); mapPage = -1; Talk("intro", ShowMap); }, Hex("#f2b8a8"), 34);
        }

        /// <summary>첫 화면을 못 그렸을 때: 이유를 보여 주고, 다시 해 보거나 처음부터 시작.</summary>
        void Recover(Exception e)
        {
            var s = NewScreen();
            Text(s, "불러오다 문제가 생겼어요", 0, 500, 1080, 90, 56, Red, TextAlignmentOptions.Center, true);
            Text(s, "저장한 게임을 여는 중에 오류가 났어요.\n'다시 해 보기'로 지도를 열어 보고, 계속 안 되면 '처음부터'를 눌러 주세요.", 80, 620, 920, 160, 32, Ink, TextAlignmentOptions.Center);
            Text(s, e.GetType().Name + ": " + e.Message, 80, 800, 920, 120, 22, Dim, TextAlignmentOptions.Center);
            Btn(s, "다시 해 보기", 190, 980, 700, 130, () => { try { mapPage = -1; ShowMap(); } catch (Exception e2) { Debug.LogError(e2); Recover(e2); } }, Hex("#f2a83f"), 44);
            Btn(s, "처음부터", 190, 1140, 700, 120, () => ConfirmReset(s), Hex("#ece0c4"), 40);
        }

        /// <summary>Test helper: play through the story up to stage n (joins, shards, xp) without fighting.</summary>
        void Skip(int n)
        {
            save = Save.NewStory(); seen.Add("intro");
            for (int k = 0; k < n; k++) { foreach (var c in save.PartyMembers) c.GainXp(Data.Stages[k].xp); save.FirstClear(k); seen.Add($"after:{k}"); }
            if (promo) foreach (var c in save.Roster) c.GainXp(Enumerable.Range(c.Level, 24).Sum(Companion.XpToNext));
            while (save.Roster.Any(c => c.Pending.Count > 0)) foreach (var c in save.Roster) c.Resolve(-1);
        }
        bool promo;

        // ---- 픽셀 스프라이트: Art/units/<id>.png 에 같은 크기 칸 5개 (대기0, 대기1, 공격 준비, 공격, 피격)
        // 칸 크기는 텍스처 너비 ÷ 5 (손 픽셀 44×52, PixelLab 66×78)
        readonly Dictionary<string, Sprite[]> frames = new();
        readonly Dictionary<string, Sprite> faces = new();
        Sprite[] Frames(string id)
        {
            if (frames.TryGetValue(id, out var f)) return f;
            var t = Resources.Load<Texture2D>("Art/units/" + id);
            if (t == null) return frames[id] = null;
            t.filterMode = FilterMode.Point;
            int fw = t.width / 5, fh = t.height;
            f = new Sprite[5];
            for (int i = 0; i < 5; i++) f[i] = Sprite.Create(t, new Rect(i * fw, 0, fw, fh), new Vector2(.5f, 0), 16);
            return frames[id] = f;
        }
        /// <summary>첫 대기 칸의 머리 부분 (블록 아이콘과 컷인). 읽을 수 있는 그림이면 실제 머리 꼭대기를 찾음.</summary>
        Sprite Face(string id)
        {
            if (faces.TryGetValue(id, out var s)) return s;
            var t = Resources.Load<Texture2D>("Art/units/" + id);
            if (t == null) return faces[id] = null;
            int fw = t.width / 5, fh = t.height;
            int side = Mathf.RoundToInt(fw * .62f), top = fh, cx = fw / 2;
            if (t.isReadable)
            {
                var px = t.GetPixels32();
                for (int y = fh - 1; y >= 0 && top == fh; y--)
                    for (int x = 0; x < fw; x++) if (px[y * t.width + x].a > 128) { top = y + 1; break; }
                int minX = fw, maxX = 0;   // 머리 줄들의 가운데
                for (int y = Mathf.Max(0, top - side / 2); y < top; y++)
                    for (int x = 0; x < fw; x++) if (px[y * t.width + x].a > 128) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
                if (maxX >= minX) cx = (minX + maxX) / 2;
            }
            else { side = Mathf.RoundToInt(fw * 36f / 44); top = fh; }
            float x0 = Mathf.Clamp(cx - side / 2, 0, fw - side), h = Mathf.Min(side * 28f / 36, top), y0 = top - h;
            return faces[id] = Sprite.Create(t, new Rect(x0, y0, side, h), new Vector2(.5f, .5f), 16);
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
            if (c == Panel && w >= 60 && h >= 40) Round(rt);   // 판은 둥글게 (금 액자 그림은 무거워서 뺌, 사용자 요청)
            return rt;
        }

        TextMeshProUGUI Text(Transform parent, string s, float x, float y, float w, float h, float size, Color c, TextAlignmentOptions align = TextAlignmentOptions.Left, bool title = false)
        {
            var go = new GameObject("text", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = title ? titleFont : bodyFont; t.text = L.T(s); t.fontSize = size; t.color = c; t.alignment = align;
            t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Overflow;
            if (L.En && h > 0) { t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(16, size * .75f); }   // 영어는 한국어보다 길어서 칸에 맞게 줄여 줌
            return t;
        }

        Button Btn(Transform parent, string label, float x, float y, float w, float h, Action click, Color? fill = null, float size = 40)
        {
            Round(Box(parent, x + 2, y + 6, w, h, new Color(.25f, .17f, .08f, .22f), "shadow"));   // 그림자
            var rt = Box(parent, x, y, w, h, fill ?? Hex("#f6ecd2"), "button");
            var img = rt.GetComponent<Image>(); img.raycastTarget = true;
            var (skin, light) = ButtonSkin(fill ?? Hex("#f6ecd2"));
            bool card = h >= 120 || string.IsNullOrEmpty(label);   // 카드처럼 안에 그림·글을 따로 넣는 큰 버튼: 밝은 크림 판에 원래 색을 살짝
            if (card) { skin = "btn_cream"; light = false; }
            if (!Dress(rt, skin, .32f, card ? 10 : Mathf.Min(h * .16f, 14))) { Round(rt); light = false; }   // 금 테두리는 얇게
            else if (card && fill.HasValue) img.color = Color.Lerp(Color.white, fill.Value, .45f);
            var outline = rt.gameObject.AddComponent<Outline>(); outline.effectColor = new Color(0, 0, 0, 0); outline.effectDistance = new Vector2(3, -3);
            var b = rt.gameObject.AddComponent<Button>(); b.onClick.AddListener(() => { Sfx("click", .5f); click(); });
            var lt = Text(rt, label, 8, 0, w - 16, h, size, light ? Color.white : Ink, TextAlignmentOptions.Center, true);
            if (light) { lt.outlineWidth = .18f; lt.outlineColor = new Color32(30, 40, 80, 255); }
            return b;
        }

        static Sprite rounded;
        /// <summary>Rounded corners with a darker rim (9-slice): buttons, panels, chips.</summary>
        /// <summary>편성 칸 모양: 평소(끄는 중) 옅게, 손가락 아래는 밝게.</summary>
        static void SlotLook(Image[] e, bool over)
        {
            if (e[0]) e[0].color = new Color(1, 1, 1, over ? .5f : .26f);   // 흰 타일 (사용자 선택), 손가락 아래는 더 밝게
            if (e[1]) e[1].color = new Color(1, 1, 1, over ? 1f : .7f);
        }
        static Sprite ring;
        /// <summary>둥근 테두리만 있는 9조각 그림 (안은 비어 있음).</summary>
        static Sprite RingSprite()
        {
            if (ring != null) return ring;
            const int N = 48, R0 = 16, B = 4; var t = new Texture2D(N, N); var px = new Color[N * N];
            for (int yy = 0; yy < N; yy++) for (int xx = 0; xx < N; xx++)
            {
                float cx = Mathf.Clamp(xx + .5f, R0, N - R0), cy = Mathf.Clamp(yy + .5f, R0, N - R0);
                float d = Mathf.Sqrt((xx + .5f - cx) * (xx + .5f - cx) + (yy + .5f - cy) * (yy + .5f - cy));
                float outer = Mathf.Clamp01(R0 - d + .5f), inner = Mathf.Clamp01(d - (R0 - B) + .5f);
                px[yy * N + xx] = new Color(1, 1, 1, outer * inner);
            }
            t.SetPixels(px); t.Apply(); t.wrapMode = TextureWrapMode.Clamp;
            return ring = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(R0, R0, R0, R0));
        }
        RectTransform Round(RectTransform rt)
        {
            if (rounded == null)
            {
                const int N = 48, R0 = 14, B = 3; var t = new Texture2D(N, N); var px = new Color[N * N];
                for (int yy = 0; yy < N; yy++) for (int xx = 0; xx < N; xx++)
                {
                    float cx = Mathf.Clamp(xx + .5f, R0, N - R0), cy = Mathf.Clamp(yy + .5f, R0, N - R0);
                    float d = Mathf.Sqrt((xx + .5f - cx) * (xx + .5f - cx) + (yy + .5f - cy) * (yy + .5f - cy));
                    float a = Mathf.Clamp01(R0 - d + .5f), edge = Mathf.Min(Mathf.Min(xx, N - 1 - xx), Mathf.Min(yy, N - 1 - yy));
                    bool rim = d > R0 - B - .5f || edge < B; float v = rim ? .72f : 1f;
                    px[yy * N + xx] = new Color(v, v, v, a);
                }
                t.SetPixels(px); t.Apply(); t.filterMode = FilterMode.Bilinear;
                rounded = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(R0 + 2, R0 + 2, R0 + 2, R0 + 2));
            }
            var img = rt.GetComponent<Image>(); img.sprite = rounded; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.6f;
            return rt;
        }

        // ---- PixelLab UI 조각 (Art/ui): 왕실 파랑·금. 9조각으로 늘려 씀
        readonly Dictionary<string, Sprite> skins = new();
        Sprite Skin(string name, float borderFrac)
        {
            if (skins.TryGetValue(name, out var sp)) return sp;
            var t = Resources.Load<Texture2D>("Art/ui/" + name);
            if (t == null) return skins[name] = null;
            t.filterMode = FilterMode.Point;
            float b = Mathf.Round(Mathf.Min(t.width, t.height) * borderFrac);
            return skins[name] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }
        /// <summary>그림 조각을 9조각으로 입힘. 테두리가 화면에서 target 크기쯤 되게 배율을 맞춤.</summary>
        bool Dress(RectTransform rt, string name, float borderFrac, float target)
        {
            var sp = Skin(name, borderFrac); if (sp == null) return false;
            var img = rt.GetComponent<Image>(); img.sprite = sp; img.type = Image.Type.Sliced; img.color = Color.white;
            img.pixelsPerUnitMultiplier = sp.border.x / Mathf.Max(4, target);
            return true;
        }
        /// <summary>버튼 바탕색을 그림 버튼 다섯 가지 중 하나로 (파랑·크림·금·빨강·회색). 글자가 흰색이어야 하면 true.</summary>
        static (string skin, bool light) ButtonSkin(Color c)
        {
            Color.RGBToHSV(c, out var h, out var sat, out var v);
            if (sat < .12f) return (v < .92f ? "btn_gray" : "btn_cream", false);
            if (h >= .5f && h <= .75f) return ("btn_blue", false);   // 하늘색 버튼: 진한 글자
            if (h < .04f || h > .9f) return ("btn_red", true);
            if (h <= .17f && sat > .3f) return ("btn_gold", false);
            return ("btn_cream", false);
        }

        /// <summary>Money and progress at the top of the menus: shard, companions, gold, summon stones — each a chip with an icon.</summary>
        void Hud(Transform s, float y)
        {
            float x = 48;
            void chip(string text, Action<RectTransform> icon, float w)
            {
                var c = Round(Box(s, x, y, w, 52, new Color(1f, .98f, .92f)));
                icon(c); Text(c, text, 54, 0, w - 60, 52, 26, Ink, TextAlignmentOptions.Left, true); x += w + 12;
            }
            chip($"{save.KingShards}/5", c => { if (!Icon(c, "shard", 8, 4, 44)) { Dot(c, new Vector2(28, 26), 16, Red); Dot(c, new Vector2(24, 22), 6, new Color(1, 1, 1, .6f)); } }, 150);
            chip($"{save.Joined.Count}명", c => { if (!Icon(c, "mates", 8, 4, 44)) { Dot(c, new Vector2(28, 18), 9, Hex("#6fa6e0")); Round(Box(c, 15, 26, 26, 18, Hex("#6fa6e0"))); } }, 150);
            chip($"{save.Gold:N0}", c => { if (!Icon(c, "gold", 8, 4, 44)) { Dot(c, new Vector2(28, 26), 17, Hex("#c9931e")); Dot(c, new Vector2(28, 26), 12, Hex("#f2c14e")); Text(c, "G", 13, 9, 30, 34, 20, Hex("#8a5a10"), TextAlignmentOptions.Center, true); } }, 270);
            chip($"{save.Gems:N0}", c => { if (!Icon(c, "gem", 8, 4, 44)) { var g = Box(c, 16, 14, 24, 24, Hex("#8a5ad0")); g.pivot = new Vector2(.5f, .5f); g.anchoredPosition = new Vector2(28, -26); g.localRotation = Quaternion.Euler(0, 0, 45); Dot(c, new Vector2(25, 22), 4, new Color(1, 1, 1, .7f)); } }, 230);
        }

        /// <summary>아래 탭: 지도·동료·여관·동굴·가방 다섯 칸이 늘 같은 자리 (엄지로 누르기 좋게 칸 전체가 버튼).
        /// 아직 안 열린 동굴은 자물쇠, 할 일이 있으면 빨간 점이나 숫자.</summary>
        const int BagTab = 9;
        void NavBar(Transform s, int on)
        {
            Box(s, 0, 1790, 1080, 130, Hex("#b4d4f2"));   // 하늘색 (진한 파랑은 무거워서 바꿈, 사용자 요청)
            Box(s, 0, 1790, 1080, 6, Hex("#e0b84a"));
            bool castle = save.CastleOpen, cave = save.AutoUnlocked;
            int caveLeft = cave ? save.DungeonLeft(Today) : 0;
            var tabs = new (string label, string icon, Action go, bool open, string badge)[]
            {
                ("지도", "tab_map", ShowMap, true, null),
                ("동료", "mates", ShowMates, true, MatesTodo() ? "" : null),
                (castle ? "마왕성" : "여관", castle ? "tab_castle" : "tab_inn", ShowBase, true, save.IdlePending(Now()).secs >= 3600 ? "" : null),
                ("동굴", "tab_cave", ShowDungeon, cave, caveLeft > 0 ? caveLeft.ToString() : null),
                ("가방", "tab_bag", ShowBag, true, null),
            };
            const float W = 1080f / 5;
            for (int k = 0; k < tabs.Length; k++)
            {
                var t = tabs[k]; bool here = k == on || (on == BagTab && k == 4);
                Action go = t.open ? () => { if (!here) t.go(); } : () => Banner("튜토리얼을 끝내면 열려요", 1f, false);
                var b = Btn(s, "", k * W + 6, 1800, W - 12, 114, go, here ? Hex("#f2c14e") : t.open ? Hex("#dceaf8") : Hex("#c9cfd8"), 30);
                var bt = b.transform;
                if (here) { b.GetComponent<Image>().color = Hex("#ffc94a"); Box(bt, 20, 106, W - 52, 6, Hex("#b8741a")); }   // 지금 화면: 진한 금색 + 아래 밑줄
                if (!Icon(bt, t.icon, (W - 12 - 70) / 2, 2, 70)) Dot(bt, new Vector2((W - 12) / 2, 40), 24, Hex("#6fa6e0"));
                if (!t.open) { var ic = bt.Find("icon")?.GetComponent<Image>(); if (ic) ic.color = new Color(1, 1, 1, .35f); Text(bt, "잠김", 0, 74, W - 12, 34, 26, Dim, TextAlignmentOptions.Center, true); }
                else Text(bt, t.label, 0, 74, W - 12, 34, 30, here ? Hex("#6b3f06") : Hex("#2f4a78"), TextAlignmentOptions.Center, true);
                if (t.open && t.badge != null)   // 빨간 점 (숫자가 있으면 숫자)
                {
                    float bx = (W - 12) / 2 + 30, r = t.badge.Length > 0 ? 22 : 14;
                    Dot(bt, new Vector2(bx, 14), r + 4, Color.white); Dot(bt, new Vector2(bx, 14), r, Hex("#e2483a"));
                    if (t.badge.Length > 0) Text(bt, t.badge, bx - 22, -8, 44, 44, 28, Color.white, TextAlignmentOptions.Center, true);
                }
            }
        }

        /// <summary>동료 중 지금 할 수 있는 일이 있나: 기술 고르기, 별 올리기, 진화, 장비 만들기·별.</summary>
        bool MatesTodo() => save.Owned.Any(c => c.Pending.Count > 0 || c.CanStarUp || save.CanEvolve(c) || save.CanForge(c, GearSlot.Weapon) || save.CanForge(c, GearSlot.Charm));

        RectTransform NewScreen(bool kingdom = true)
        {
            if (screen) Destroy(screen.gameObject);
            screen = Box(root, 0, 0, 1080, 1920, kingdom ? Bg : Hex("#e3efd2"), "screen");
            if (kingdom) Skyline(screen);
            return screen;
        }

        /// <summary>The kingdom behind the menus: a pale sky band, castle and roofs, a string of pennants, a gold rule.</summary>
        void Skyline(Transform s)
        {
            Box(s, 0, 0, 1080, 118, Hex("#e3ecf7"));
            var far = Hex("#d2ddef"); var near = Hex("#c3d1e8");
            Box(s, 560, 36, 220, 82, far); Box(s, 560, 16, 40, 102, far); Box(s, 740, 16, 40, 102, far); Box(s, 650, 4, 40, 114, far);   // 성

            for (int k = 0; k < 9; k++) { float hx = k * 128 - 20, hh = 26 + (k * 37) % 30; Box(s, hx, 118 - hh, 110, hh, near); Box(s, hx + 18, 104 - hh, 74, 16, near); }   // 지붕
            Box(s, 0, 116, 1080, 4, Hex("#c9a24a"));
            for (int k = 0; k < 22; k++) Box(s, 10 + k * 50, 120, 12, 9, k % 2 == 0 ? Hex("#6fa6e0") : Hex("#e87a70"));   // 깃발 줄
        }

        // ================================================================== 지도
        void ShowMap()
        {
            battle = null; dungeon = -1; tower = -1;
            if (save.IdleSince < 0) save.IdleSince = Now();   // 보물고가 이때부터 쌓임
            Persist.Save(save, seen);
            var s = NewScreen();
            Text(s, "원정 지도", 48, 50, 600, 80, 64, Gold, title: true);
            Hud(s, 132);
            var full = save.IdlePending(Now());
            string home = save.CastleOpen ? "마왕성" : "여관";
            Btn(s, full.gold > 0 ? $"{home} (보물고 {full.gold:N0} 골드)" : home, 640, 40, 280, 90, ShowBase, Hex("#f6e2b8"), full.gold > 0 ? 24 : 32);
            Btn(s, "설정", 932, 40, 108, 90, ShowSettings, Hex("#ece0c4"), 30);
            float y = 210;
            int pages = Data.Chapters.Length;   // 한 장에 한 쪽
            if (mapPage < 0) mapPage = Data.ChapterOf(Math.Min(save.Stage, Data.Stages.Length - 1));
            // 아래 줄: 양옆 작은 장 넘기기, 가운데 큰 '다음 판 출격' (지도에서 동그라미를 찾지 않아도 엄지로 바로)
            Btn(s, $"<line-height=30>이전 장\n<size=24>{mapPage + 1} / {pages}</size>", 40, 1664, 190, 112, () => { mapPage = Math.Max(0, mapPage - 1); ShowMap(); }, mapPage > 0 ? (Color?)null : Hex("#e6e0d2"), 32);
            Btn(s, "다음 장", 850, 1664, 190, 112, () => { mapPage = Math.Min(pages - 1, mapPage + 1); ShowMap(); }, mapPage < pages - 1 ? (Color?)null : Hex("#e6e0d2"), 32);
            if (save.Stage < Data.Stages.Length)
            {
                int next = save.Stage; var ns = Data.Stages[next].name; int sp = ns.IndexOf(' ');
                string code = sp > 0 ? ns.Substring(0, sp) : ns, rest = sp > 0 ? ns.Substring(sp + 1) : "";
                bool boss = ns.Contains("(보스)");
                int power = save.PartyMembers.Sum(Power);
                Btn(s, $"<line-height=36>{code} 출격\n<size=26>{rest} · 편성 전투력 {power:N0}</size>", 250, 1664, 580, 112,
                    () => { current = next; ShowFormation(); }, boss ? Hex("#f2b8a8") : Hex("#f2c14e"), 46);
            }
            else Text(s, $"{mapPage + 1} / {pages}", 250, 1664, 580, 112, 34, Dim, TextAlignmentOptions.Center, true);
            {
                int ch = mapPage;
                var idxs = Enumerable.Range(0, Data.Stages.Length).Where(i => Data.ChapterOf(i) == ch).ToList();
                int done = idxs.Count(i => i < save.Stage);
                Box(s, 36, y + 12, 34, 50, Hex("#6a9ad6")); Box(s, 1010, y + 12, 34, 50, Hex("#6a9ad6"));   // 리본 끝
                Box(s, 60, y, 960, 70, Hex("#86b4e6")); Box(s, 60, y, 960, 5, Hex("#e0b84a")); Box(s, 60, y + 65, 960, 5, Hex("#e0b84a"));
                Text(s, Data.Chapters[ch], 90, y, 700, 70, 36, Hex("#24466e"), TextAlignmentOptions.Left, true);
                Text(s, $"{done} / {idxs.Count}", 760, y, 230, 70, 32, Hex("#24466e"), TextAlignmentOptions.Right, true);
                y += 96;
                // ---- 그림 지도: 나무 액자, 장마다 땅, 흙길, 메달 표지, 이름표, 깃발, 빈 땅에 풍경
                // 왕국 지도: 왕실 파랑 액자 + 금 테두리, 양피지, 얼룩, 금 모서리 장식
                int th = Math.Min(ch, 8);
                float py0 = y, ph = 1640 - y;
                Box(s, 40, py0 - 8, 1000, ph + 16, Hex("#86b4e6"));
                Box(s, 50, py0 + 2, 980, ph - 4, Hex("#c9a24a"));
                var paper = Box(s, 58, py0 + 10, 964, ph - 20, Hex("#f3e4bf")); paper.gameObject.AddComponent<RectMask2D>();
                var land = Resources.Load<Texture2D>("Art/map/bg" + th);   // PixelLab 장 지도 바탕 (296×400)
                bool painted = land != null;
                if (painted)
                {
                    land.filterMode = FilterMode.Point;
                    var li = paper.GetComponent<Image>(); li.sprite = Sprite.Create(land, new Rect(0, 0, land.width, land.height), new Vector2(.5f, .5f)); li.color = Color.white;
                    Box(paper, 0, 0, 964, ph - 20, new Color(1f, .97f, .88f, .14f));   // 살짝 바랜 양피지 느낌 (길과 표지가 잘 보이게)
                }
                else
                {
                    Box(paper, 0, 0, 964, 14, Hex("#e6cf9c")); Box(paper, 0, ph - 34, 964, 14, Hex("#e6cf9c")); Box(paper, 0, 0, 14, ph - 20, Hex("#e6cf9c")); Box(paper, 950, 0, 14, ph - 20, Hex("#e6cf9c"));   // 바랜 가장자리
                    for (int k = 0; k < 7; k++) Dot(paper, new Vector2(90 + (k * 263) % 800, 60 + (k * 157) % (ph - 100)), 70 + (k * 37) % 60, Hex("#ecdcb2"));   // 얼룩
                }
                foreach (var (cx, cy) in new[] { (40f, py0 - 8), (1040f - 70, py0 - 8), (40f, py0 + ph - 62), (1040f - 70, py0 + ph - 62) })   // 금 모서리
                { Box(s, cx, cy, 70, 12, Hex("#e0b84a")); Box(s, cx + (cx < 500 ? 0 : 58), cy, 12, 70, Hex("#e0b84a")); }

                // 장마다 다른 길 모양: 조절점을 부드러운 곡선(캣멀롬)으로 잇고, 길이를 고르게 나눠 표지를 놓음
                float PW = 964, PH = ph - 20;
                Vector2[] ctrl = ch switch
                {
                    0 => new[] { new Vector2(.16f, .90f), new Vector2(.46f, .84f), new Vector2(.78f, .70f), new Vector2(.66f, .52f), new Vector2(.30f, .44f), new Vector2(.28f, .24f), new Vector2(.58f, .14f), new Vector2(.80f, .10f) },
                    1 => new[] { new Vector2(.12f, .93f), new Vector2(.42f, .95f), new Vector2(.72f, .88f), new Vector2(.88f, .74f), new Vector2(.66f, .63f), new Vector2(.36f, .67f), new Vector2(.13f, .56f), new Vector2(.20f, .38f), new Vector2(.48f, .45f), new Vector2(.78f, .41f), new Vector2(.88f, .23f), new Vector2(.64f, .11f), new Vector2(.36f, .15f), new Vector2(.13f, .08f) },
                    2 => Enumerable.Range(0, 14).Select(k => { float a = Mathf.PI / 2 + k / 13f * Mathf.PI * 1.8f, rr = .46f - .05f * k / 13f; return new Vector2(.5f + Mathf.Cos(a) * rr, .5f + Mathf.Sin(a) * rr * 1.02f); })
                           .Append(new Vector2(.5f, .5f)).ToArray(),   // 호수를 크게 한 바퀴 돌고, 얼음 다리를 건너 가운데 섬(보스)으로
                    3 => new[] { new Vector2(.50f, .95f), new Vector2(.20f, .86f), new Vector2(.30f, .72f), new Vector2(.72f, .74f), new Vector2(.84f, .60f), new Vector2(.56f, .52f), new Vector2(.18f, .50f), new Vector2(.14f, .34f), new Vector2(.44f, .30f), new Vector2(.80f, .28f), new Vector2(.74f, .14f), new Vector2(.50f, .08f) },   // 산길을 지그재그로 올라 요새로
                    4 => new[] { new Vector2(.10f, .94f), new Vector2(.50f, .91f), new Vector2(.86f, .83f), new Vector2(.82f, .67f), new Vector2(.46f, .64f), new Vector2(.14f, .55f), new Vector2(.20f, .39f), new Vector2(.56f, .40f), new Vector2(.86f, .31f), new Vector2(.78f, .15f), new Vector2(.46f, .11f), new Vector2(.18f, .07f) },   // 그림자 숲을 헤매다 마왕성으로
                    5 => new[] { new Vector2(.50f, .95f), new Vector2(.80f, .86f), new Vector2(.72f, .74f), new Vector2(.30f, .70f), new Vector2(.20f, .58f), new Vector2(.56f, .52f), new Vector2(.84f, .44f), new Vector2(.70f, .30f), new Vector2(.34f, .28f), new Vector2(.16f, .16f), new Vector2(.44f, .08f), new Vector2(.70f, .05f) },   // 구름 계단: 지그재그로 하늘까지
                    6 => Enumerable.Range(0, 14).Select(k => { float a = -Mathf.PI / 2 - k / 13f * Mathf.PI * 1.55f, rr = .46f - .07f * k / 13f; return new Vector2(.5f + Mathf.Cos(a) * rr, .5f - Mathf.Sin(a) * rr); }).Append(new Vector2(.5f, .5f)).ToArray(),   // 하늘 섬: 섬 둘레를 돌아 가운데 신전으로
                    8 => new[] { new Vector2(.50f, .95f), new Vector2(.18f, .86f), new Vector2(.22f, .70f), new Vector2(.56f, .76f), new Vector2(.84f, .66f), new Vector2(.70f, .52f), new Vector2(.36f, .54f), new Vector2(.14f, .40f), new Vector2(.36f, .26f), new Vector2(.70f, .30f), new Vector2(.84f, .16f), new Vector2(.50f, .07f) },   // 틈의 문: 위아래가 뒤집힌 길을 지나 문으로
                    _ => new[] { new Vector2(.14f, .94f), new Vector2(.86f, .86f), new Vector2(.80f, .76f), new Vector2(.16f, .70f), new Vector2(.20f, .58f), new Vector2(.84f, .52f), new Vector2(.80f, .40f), new Vector2(.18f, .34f), new Vector2(.22f, .22f), new Vector2(.82f, .16f), new Vector2(.60f, .06f) },
                };
                var cp = ctrl.Select(v => new Vector2(60 + v.x * (PW - 120), 50 + v.y * (PH - 130))).ToList();
                var road = new List<Vector2>();
                for (int k = 0; k + 1 < cp.Count; k++)
                {
                    Vector2 p0 = cp[Math.Max(0, k - 1)], p1 = cp[k], p2 = cp[k + 1], p3 = cp[Math.Min(cp.Count - 1, k + 2)];
                    for (int t = 0; t < 30; t++)
                    {
                        float u = t / 30f, u2 = u * u, u3 = u2 * u;
                        road.Add(.5f * (2 * p1 + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u2 + (-p0 + 3 * p1 - 3 * p2 + p3) * u3));
                    }
                }
                road.Add(cp[^1]);
                var cum = new List<float> { 0 }; for (int k = 1; k < road.Count; k++) cum.Add(cum[k - 1] + (road[k] - road[k - 1]).magnitude);
                float total = cum[^1];
                var pts = new List<Vector2>(); var at = new List<int>();
                for (int k = 0; k < idxs.Count; k++)
                {
                    float want = total * k / Mathf.Max(1, idxs.Count - 1); int m = cum.FindIndex(c => c >= want); if (m < 0) m = road.Count - 1;
                    pts.Add(road[m]); at.Add(m);
                }
                int reached = idxs.Count(i => i <= save.Stage) - 1;                                       // 지나온 곳까지 금빛
                var walked = road.Select((q, m) => reached >= 0 && m <= at[Math.Max(0, Math.Min(reached, at.Count - 1))]).ToList();
                var lakeC = new Vector2(60 + .5f * (PW - 120), 50 + .5f * (PH - 130));
                if (ch == 2 && !painted) { Dot(paper, lakeC, 250, Hex("#bcd8e8")); Dot(paper, lakeC, 110, Hex("#eaf3fa")); }   // 얼어붙은 호수와 가운데 섬
                // 빈 땅에 풍경 (길·표지·이름표에서 떨어진 곳만)
                bool Clear(Vector2 q, float rr) => (ch != 2 || (q - lakeC).magnitude > 250 + rr * .5f) && road.All(r => (r - q).sqrMagnitude > rr * rr) && pts.All(n => (n - q).sqrMagnitude > (rr + 70) * (rr + 70)) && pts.All(n => Mathf.Abs(n.x - q.x) > 130 || q.y < n.y || q.y > n.y + 140);
                int seed0 = ch * 97 + 13;
                for (float gy = 40; gy < (painted ? 0 : ph - 80); gy += 86)   // 그림 바탕이면 기호를 그리지 않음
                    for (float gx = 30; gx < 930; gx += 92)
                    {
                        int hsh = (int)(gx * 7 + gy * 13 + seed0) * 2654435 % 1000; if (hsh < 0) hsh += 1000;
                        var q = new Vector2(gx + hsh % 30, gy + hsh / 10 % 24);
                        if (hsh > 520 || !Clear(q, 62)) continue;
                        var deco = Box(paper, q.x - 40, q.y - 40, 1, 1, new Color(0, 0, 0, 0), "deco");
                        switch (th)   // 지도 기호처럼: 마을·나무·산
                        {
                            case 0: if (hsh % 3 != 0) { deco.localScale = Vector3.one * .4f; House(deco, 0, 0, hsh % 2 == 0 ? Hex("#b8483f") : Hex("#3f6fb5")); } else MapTree(deco, 20, 30, Hex("#6f9a4a")); break;
                            case 1: if (hsh % 4 == 0) MapMountain(deco, 0, 20, false); else { MapTree(deco, 0, 30, Hex("#4f7a3a")); MapTree(deco, 34, 40, Hex("#5f8a44")); } break;
                            case 2: if (hsh % 3 == 0) MapMountain(deco, 0, 20, true); else { MapTree(deco, 10, 30, Hex("#4a6a5a")); Box(deco, 10, 30, 30, 6, Color.white); } break;
                            case 3: if (hsh % 3 == 0) { MapMountain(deco, 0, 20, false); } else if (hsh % 3 == 1) { Box(deco, 10, 34, 50, 26, Hex("#a8a090")); for (int k = 0; k < 3; k++) Box(deco, 10 + k * 18, 26, 12, 10, Hex("#a8a090")); } else MapTree(deco, 20, 30, Hex("#6f8a4a")); break;   // 산, 성벽, 나무
                            case 5: { Dot(deco, new Vector2(30, 40), 20, Color.white); Dot(deco, new Vector2(52, 36), 16, Color.white); Dot(deco, new Vector2(42, 48), 14, Hex("#e6eef8")); break; }   // 구름
                            case 6: if (hsh % 3 == 0) { Box(deco, 24, 16, 12, 44, Hex("#e8e0cc")); Box(deco, 20, 12, 20, 6, Hex("#f2c14e")); } else { Dot(deco, new Vector2(36, 42), 18, Color.white); } break;   // 기둥, 구름
                            default: if (hsh % 3 == 0) { Box(deco, 20, 20, 16, 40, Hex("#8a7e98")); Box(deco, 40, 34, 12, 26, Hex("#8a7e98")); } else MapTree(deco, 10, 30, Hex("#5e4e7e")); break;   // 부서진 기둥, 그림자 나무
                        }
                    }
                if (!painted) foreach (var cpos in new[] { new Vector2(880, ph - 110), new Vector2(90, ph - 110), new Vector2(880, 110) }) if (Clear(cpos, 70)) { Compass(paper, cpos); break; }                                                                             // 나침반
                // 흙길: 테두리 → 길 → 지나온 곳 금빛
                if (painted) foreach (var q in road) Dot(paper, q, 26, new Color(.25f, .17f, .08f, .55f));   // 그림 바탕 위에서 길이 잘 보이게 어두운 테
                foreach (var q in road) Dot(paper, q, 22, Hex("#a8885a"));
                foreach (var q in road) Dot(paper, q, 16, Hex("#fbf1d6"));
                for (int k = 0; k < road.Count; k += 4) if (walked[k]) Dot(paper, road[k], 6, Hex("#e0a93a"));
                // 표지
                for (int k = 0; k < idxs.Count; k++)
                {
                    int i = idxs[k]; var st = Data.Stages[i];
                    bool cleared = i < save.Stage, open = i <= save.Stage, boss = st.name.Contains("(보스)"), elite = st.name.Contains("(강적)"), now = i == save.Stage;
                    var c0 = pts[k]; float r = boss ? 66 : elite ? 58 : 50;
                    StageNode(paper, c0, st.name.Substring(0, st.name.IndexOf(' ')), boss, elite, cleared, open, now, () => { if (!open) { Banner("앞 스테이지를 먼저 깨 주세요", .9f, false); return; } Sfx("click", .5f); current = i; ShowFormation(); });
                    if (Story.JoinAfter.TryGetValue(i, out var jid) && !save.Joined.Contains(jid) && open)
                        Text(paper, "새 동료?", c0.x - 70, c0.y - r - 36, 140, 30, 22, Hex("#d9612b"), TextAlignmentOptions.Center, true);
                }
                y = 1650;
            }
            if (save.Stage >= Data.Stages.Length) Text(s, "시험판 이야기는 여기까지예요. 다음 장은 곧!", 48, 1596, 984, 40, 28, Gold, TextAlignmentOptions.Center);
            NavBar(s, 0);
            if (save.AutoUnlocked) Coach("done", "튜토리얼 끝!", "이제 전투에서 '자동'을 켤 수 있어요. 자동은 블록을 오는 대로 1연결로 쓰니, 센 적은 직접 연결을 모아 쓰는 게 더 빨라요.\n여관에서 모집·별 올리기를 하고, 동료 상세에서 진화도 해 보세요 (Lv 20·★2).", 48, 30, 984, 140);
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
            var panel = Box(layer, 50, py, 980, ph, Hex("#fffaf0"));
            Box(panel, 0, 0, 980, 6, Gold);
            Text(panel, title, 36, 24, 900, 60, 44, Gold, title: true);
            Text(panel, body, 36, 92, 908, ph - 190 + 40, 30, Ink);
            float opened = Time.unscaledTime;
            Action close = () => { if (coach != layer || Time.unscaledTime - opened < .4f) return; Destroy(layer.gameObject); coach = null; done?.Invoke(); };
            layer.gameObject.AddComponent<Button>().onClick.AddListener(() => close());   // 아무 데나 눌러도 닫힘
            Btn(panel, "알겠어요", 700, ph - 96, 250, 76, close, Hex("#f2a83f"), 34);
        }

        /// <summary>Battle lessons, each the first time its moment comes: the battle, a block, a chain, the king.</summary>
        void TutorialInBattle()
        {
            if (current >= Data.TutorialStages || battle.Result != 0 || cutinTest || Side) return;
            if (!seen.Contains("tut:battle")) { Coach("battle", "전투", "동료들은 알아서 싸워요. 제한 시간 90초 안에 모든 웨이브를 물리치면 승리예요.\n여러분은 아래의 궁극기 블록과 마왕 칸을 눌러 주세요.", 640, 30, 410, 70); return; }
            if (battle.Bar.Count > 0 && !seen.Contains("tut:block")) { Coach("block", "궁극기 블록", "블록이 떨어졌어요! 블록은 그 동료의 얼굴이에요. 누르면 그 동료가 궁극기를 써요.", 20, 1260 + StageGrow, 920, 170); return; }
            if (seen.Contains("tut:block") && battle.Groups().Any(g => g.len >= 2) && !seen.Contains("tut:chain")) { Coach("chain", "스킬 체인 (연결)", "같은 동료 블록이 붙으면 2연결·3연결로 묶여요(테두리). 묶음을 누르면 한 번에 써서 훨씬 세요.\n동료마다 잘 맞는 연결이 달라요: 1연결형은 바로, 2·3연결형은 모아서.", 20, 1260 + StageGrow, 920, 170); return; }
            if (battle.KingReady && !seen.Contains("tut:king")) { Coach("king", "마왕 필살기", "마왕 칸이 다 찼어요! 눌러서 '마왕의 일격'. 적 모두에게 큰 피해, 그리고 5초간 동료 방어 +30%.\n마왕은 파티 밖에서 돕는 우리 편이에요. 동료가 3연결을 쓰면 3초간 동료 모두 공격 +35%.", 944, 1246 + StageGrow, 124, 198); return; }
        }

        // ================================================================== 보물 동굴 (던전)
        void ShowDungeon()
        {
            battle = null; dungeon = -1; tower = -1;
            var s = NewScreen();
            BasePic(s, "cave_bg", -4, 196, 1088, 1600);                               // 272×400 그림을 4배 (도트가 고르게)
            Box(s, 0, 196, 1080, 1600, new Color(1f, .98f, .94f, .22f));
            Box(s, 0, 0, 1080, 268, new Color(1f, .98f, .94f, .92f));
            Text(s, "보물 동굴", 48, 50, 700, 80, 64, Gold, title: true);
            Hud(s, 140);
            NavBar(s, 3);
            Text(s, "굴마다 하루 두 번. 이겨야 줄어들고, 매일 다시 채워져요.", 48, 210, 984, 50, 30, Ink);
            string[] arts = { "cave_gold", "cave_train", "cave_gear" };
            string[] gets = { $"골드 {Data.CaveGold(save.Stage):N0}", "경험치 물약 3~4개 (가방에서 동료에게 먹여요)", "파티 동료 두 명의 장비 조각 3~5개씩, 골드 200" };
            string[] looks = { "#f3d9a4", "#d3e0f5", "#e6d3f2" };
            for (int i = 0; i < Data.Dungeons.Length; i++)
            {
                var d = Data.DungeonAt(i, save.Stage); int ii = i; bool open = save.DungeonOpen(i); int left = save.DungeonLeft(Today, i);
                var b = Btn(s, "", 60, 290 + i * 300, 960, 270, () =>
                {
                    if (!save.DungeonOpen(ii)) { Banner("2장을 깨면 열려요", 1.2f, false); return; }
                    if (save.DungeonLeft(Today, ii) <= 0) { Banner("오늘 도전은 다 했어요. 내일 다시!", 1.2f, false); return; }
                    dungeon = ii; ShowFormation();
                }, open && left > 0 ? Hex(looks[i]) : Hex("#e6e0d2"));
                b.GetComponent<Image>().color *= new Color(1, 1, 1, .93f);
                var art = BasePic(b.transform, arts[i], 20, 39, 192, 192);           // 64칸 그림을 3배
                if (art != null && !open) art.color = new Color(.6f, .6f, .6f, .7f);
                Text(b.transform, d.name, 236, 24, 420, 70, 50, open ? Ink : Dim, title: true);
                Text(b.transform, open ? $"남은 도전 {left}번" : "잠김", 620, 30, 310, 60, 34, open && left > 0 ? Gold : Dim, TextAlignmentOptions.Right, true);
                Text(b.transform, open ? $"권장 레벨 {d.level}" : "2장을 깨면 열려요", 236, 104, 700, 50, 30, Dim);
                Text(b.transform, gets[i], 236, 160, 700, 90, 28, open ? Gold : Dim);
            }
            // 무한 탑: 하루 횟수 없이 위로. 처음 깬 층만 보상
            bool topen = save.TowerOpen;
            var tb = Btn(s, "", 60, 1200, 960, 250, () => { if (!save.TowerOpen) { Banner("3장을 깨면 열려요", 1.2f, false); return; } ShowTower(); }, topen ? Hex("#f6e6b0") : Hex("#e6e0d2"));
            tb.GetComponent<Image>().color *= new Color(1, 1, 1, .93f);
            var tart = BasePic(tb.transform, "tower_icon", 20, 29, 192, 192);
            if (tart != null && !topen) tart.color = new Color(.6f, .6f, .6f, .7f);
            Text(tb.transform, "무한 탑", 236, 24, 420, 70, 50, topen ? Ink : Dim, title: true);
            Text(tb.transform, topen ? $"{save.Tower + 1}층 도전" : "잠김", 620, 30, 310, 60, 34, topen ? Gold : Dim, TextAlignmentOptions.Right, true);
            Text(tb.transform, topen ? "횟수 제한 없이 위로 · 층마다 적 배치가 달라요" : "3장을 깨면 열려요", 236, 104, 700, 50, 28, Dim);
            Text(tb.transform, "처음 깬 층만 보상 · 5층 장비 조각 · 10층 기억 조각", 236, 150, 700, 90, 28, topen ? Gold : Dim);
        }


        /// <summary>지도·무한 탑의 동그라미 표지: 테 색으로 보스(빨강)·강적(보라)·보통(금), 깬 곳은 파랑과 금 별, 지금 곳은 빛과 깃발.</summary>
        void StageNode(Transform paper, Vector2 c0, string num, bool boss, bool elite, bool cleared, bool open, bool now, Action onTap)
        {
            float r = boss ? 66 : elite ? 58 : 50;
            Dot(paper, c0 + new Vector2(0, 8), r + 8, new Color(0, 0, 0, .18f));                                       // 그림자
            if (now) Dot(paper, c0, r + 24, new Color(1f, .75f, .25f, .35f));                                        // 빛
            Dot(paper, c0, r + 10, boss ? Hex("#6e1420") : elite ? Hex("#3e2466") : Hex("#8a6a2a"));                  // 바깥 테
            Dot(paper, c0, r + 6, boss ? Hex("#d8323a") : elite ? Hex("#9a5ee0") : Hex("#e0b84a"));                 // 테
            var node = Dot(paper, c0, r, cleared ? Hex("#6fa6e0") : open ? Hex("#f2a83f") : Hex("#cdbf9e"));
            Dot(node, new Vector2(r * .6f, r * .55f), r * .28f, new Color(1, 1, 1, .45f));                            // 광택
            var btn = node.gameObject.AddComponent<Button>(); node.GetComponent<Image>().raycastTarget = true;
            btn.onClick.AddListener(() => onTap());
            var nt = Text(paper, num, c0.x - 100, c0.y - 30, 200, 60, boss ? 32 : 28, cleared ? Color.white : open ? Ink : Hex("#8a7a5a"), TextAlignmentOptions.Center, true);
            nt.textWrappingMode = TextWrappingModes.NoWrap;
            if (cleared) { Dot(paper, c0 + new Vector2(r * .72f, r * .72f), 17, Hex("#8a6a2a")); Dot(paper, c0 + new Vector2(r * .72f, r * .72f), 14, Hex("#f2c14e")); var gem = Box(paper, 0, 0, 12, 12, Color.white); gem.pivot = new Vector2(.5f, .5f); gem.anchoredPosition = new Vector2(c0.x + r * .72f, -(c0.y + r * .72f)); gem.localRotation = Quaternion.Euler(0, 0, 45); }   // 글꼴에 ★이 없어 네모로 나와서 마름모로
            if (now)
            {
                Box(paper, c0.x + r - 6, c0.y - r - 46, 5, 60, Hex("#6b4a2b"));                                    // 깃대
                Box(paper, c0.x + r - 1, c0.y - r - 46, 34, 22, Hex("#6fa6e0")); Box(paper, c0.x + r - 1, c0.y - r - 24, 20, 10, Hex("#6fa6e0"));   // 왕국 깃발
                Box(paper, c0.x + r + 10, c0.y - r - 40, 10, 10, Hex("#e0b84a"));
            }
        }

        // ================================================================== 무한 탑
        // 탑 안: 층 동그라미가 아래에서 위로 지그재그, 지도처럼 길로 이어짐 (층 판 좌표 1080×2000). 그림은 272×400을 5배, 들어올 때 위로 훑어 올라감
        static readonly Vector2[] TowerSteps = { new(400, 1620), new(680, 1400), new(400, 1180), new(680, 960), new(400, 740), new(680, 520), new(400, 300) };
        RectTransform climb; float climbT;
        void ShowTower()
        {
            battle = null; dungeon = -1; tower = -1;
            var s = NewScreen();
            var vp = Box(s, 0, 268, 1080, 1528, new Color(0, 0, 0, 0), "towerView"); vp.gameObject.AddComponent<RectMask2D>();
            var layer = Box(vp, 0, -472, 1080, 2000, new Color(0, 0, 0, 0), "towerLayer");   // 처음엔 계단 아래, 끝나면 300 내려와 위층이 보임
            BasePic(layer, "tower_in", -140, 0, 1360, 2000);                                     // 272×400 그림을 5배 (도트가 고르게)
            int next = save.Tower, k0 = Math.Max(0, 2 - next);   // 1층 아래로는 길을 그리지 않음
            // 길: 층 사이를 부드러운 곡선으로, 지나온 곳엔 금 점
            var road = new List<Vector2>(); var walked = new List<bool>();
            for (int k = k0; k < TowerSteps.Length - 1; k++)
                for (float t = 0; t < 1; t += .025f)
                {
                    Vector2 a = TowerSteps[k], b = TowerSteps[k + 1];
                    road.Add(new Vector2(Mathf.Lerp(a.x, b.x, t * t * (3 - 2 * t)), Mathf.Lerp(a.y, b.y, t))); walked.Add(k < 2);
                }
            road.Add(TowerSteps[^1]); walked.Add(false);
            if (next < 2) { road.Insert(0, TowerSteps[k0] + new Vector2(0, 160)); walked.Insert(0, false); }   // 1층 아래: 입구에서 시작
            foreach (var q in road) Dot(layer, q, 26, new Color(.25f, .17f, .08f, .55f));   // 그림 위에서 길이 잘 보이게
            foreach (var q in road) Dot(layer, q, 22, Hex("#a8885a"));
            foreach (var q in road) Dot(layer, q, 16, Hex("#fbf1d6"));
            for (int k = 0; k < road.Count; k += 6) if (walked[k]) Dot(layer, road[k], 6, Hex("#e0a93a"));
            for (int k = 0; k < TowerSteps.Length; k++)
            {
                int f = next - 2 + k; if (f < 0) continue;
                var st = Data.TowerFloor(f);
                var c0 = TowerSteps[k];
                bool now = f == next, done = f < next;
                StageNode(layer, c0, $"{f + 1}", st.name.Contains("(보스)"), st.name.Contains("(강적)"), done, now, now, () =>
                {
                    if (done) { Banner("이미 오른 층이에요", .9f, false); return; }
                    if (!now) { Banner("아래 층부터 올라가요", .9f, false); return; }
                    Sfx("click", .5f); tower = next; previewWave = 0; ShowFormation();
                });
            }
            climb = layer; climbT = 0;
            Box(s, 0, 0, 1080, 268, new Color(1f, .98f, .94f, .95f));
            Text(s, "무한 탑", 48, 50, 700, 80, 64, Gold, title: true);
            Btn(s, "동굴", 820, 50, 210, 90, ShowDungeon, Hex("#ece0c4"), 36);
            Hud(s, 140);
            Text(s, next == 0 ? "아직 오른 층이 없어요" : $"가장 높이 오른 층  {next}층", 48, 210, 984, 50, 34, Ink);
            NavBar(s, 3);
        }

        void TowerResult(bool win, int xp)
        {
            int f = tower; tower = -1;
            var got = win ? save.TowerClear(f, gacha) : new List<(Companion c, string line)>();
            Persist.Save(save, seen);
            battle = null;
            var s = NewScreen();
            Text(s, win ? $"{f + 1}층 돌파!" : "패배", 0, 260, 1080, 160, 110, win ? Gold : Red, TextAlignmentOptions.Center, true);
            Text(s, $"경험치 +{xp}", 0, 440, 1080, 60, 36, Ink, TextAlignmentOptions.Center);
            Ranks(s, fought, 520);
            Text(s, report.Count > 0 ? string.Join("\n", report) : "", 80, 1050, 920, 200, 28, Ink);
            if (!win)
            {
                var tip = Box(s, 60, 1250, 960, 230, Hex("#d3e0f5"));
                Text(tip, "배치를 바꾸거나 더 키워서", 30, 20, 900, 56, 40, Gold, TextAlignmentOptions.Left, true);
                Text(tip, "적이 몰린 쪽과 줄·열 공격을 보고 다시 놓기\n동굴 · 다시 깨기 · 장비 · 별로 키우기", 30, 90, 900, 150, 30, Ink);
            }
            Btn(s, "다음", 290, 1500, 500, 140, () => { if (win && got.Count > 0) Loot(got, $"탑 {f + 1}층 보상", () => { afterLearn = ShowTower; NextLearn(); }); else { afterLearn = ShowTower; NextLearn(); } }, Hex("#f2a83f"), 52);
        }

        // ================================================================== 거점 (왕도 여관): 보물고, 소환진, 별 올리기
        static double Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        readonly System.Random gacha = new();

        void ShowBase()
        {
            Persist.Save(save, seen);
            var s = NewScreen();
            BasePic(s, save.CastleOpen ? "castle_bg" : "inn_bg", 0, 0, 1080, 1920);   // 여관(마왕성) 안 그림
            Box(s, 0, 0, 1080, 1920, new Color(1f, .98f, .94f, .35f));               // 살짝 밝게 덮어 글이 잘 보이게
            Box(s, 0, 0, 1080, 168, new Color(1f, .98f, .94f, .8f));
            Text(s, save.CastleOpen ? "폐허 마왕성" : "왕도 여관", 48, 50, 700, 80, 64, save.CastleOpen ? Hex("#7a4ab0") : Gold, title: true);
            Hud(s, 182);

            // 보물고: 마지막으로 받은 뒤 쌓인 방치 보상 (최대 12시간)
            var t = Box(s, 40, 250, 1000, 300, Panel); t.GetComponent<Image>().color = new Color(1f, .98f, .94f, .93f);
            var pend = save.IdlePending(Now()); var rate = save.IdleRate;
            Text(t, "보물고 (방치 보상)", 30, 20, 700, 60, 42, Gold, title: true);
            int hh = (int)(pend.secs / 3600), mm = (int)(pend.secs % 3600 / 60);
            BasePic(t, "chest", 24, 116, 144, 144);                                   // 48칸 상자를 3배
            Text(t, $"{hh}시간 {mm}분 쌓였어요 (최대 {save.IdleCapNow / 3600:0}시간)", 190, 96, 780, 44, 30, Dim);
            Text(t, $"골드 {pend.gold:N0}   경험치 {pend.xp:N0}   소환석 {pend.gems:N0}", 190, 146, 790, 50, 34, Ink);
            Text(t, $"한 시간에 골드 {rate.gold:0} · 경험치 {rate.xp:0} · 소환석 {rate.gems:0}", 190, 206, 790, 40, 24, Dim);
            Btn(t.transform, "받기", 760, 20, 210, 90, () =>
            {
                var got = save.ClaimIdle(Now());
                Persist.Save(save, seen); ShowBase();
                if (got.gold + got.xp + got.gems > 0) Banner($"골드 +{got.gold}  경험치 +{got.xp}  소환석 +{got.gems}", 1.4f, false);
            }, pend.gold > 0 ? Hex("#f2a83f") : Hex("#ece0c4"), 38);

            // 탭: 동료 모집 / 장비 소환 / 상점
            string[] tabs = { "동료 모집", "장비 소환", "상점", "시설" };
            for (int k = 0; k < 4; k++) { int kk = k; Btn(s, tabs[k], 40 + k * 252, 570, 236, 70, () => { baseTab = kk; ShowBase(); }, baseTab == k ? Hex("#a9c3ea") : k == 3 && save.CastleOpen ? Hex("#e6d3f2") : Hex("#ece0c4"), 30); }
            var c = Box(s, 40, 650, 1000, baseTab <= 1 ? 1120 : 290, new Color(.98f, .95f, .88f, baseTab <= 1 ? .55f : .93f));
            if (baseTab == 0)
            {
                int fresh = Data.Recruitable.Count(id => !save.Joined.Contains(id));
                // 소환진: 가운데 큰 그림과 빛, 아래 큰 버튼 (눈에 띄게)
                Dot(c, new Vector2(500, 330), 300, new Color(.86f, .78f, 1f, .55f)); Dot(c, new Vector2(500, 330), 210, new Color(1f, .93f, .7f, .55f));
                BasePic(c, "summon_circle", 200, 30, 600, 600, true);
                Text(c, "소환진", 0, 640, 1000, 80, 56, Hex("#8a5ad0"), TextAlignmentOptions.Center, true);
                Text(c, $"아직 못 만난 동료가 나올 확률 {save.NewChance * 100:0}%\n" + (fresh > 0 ? $"{Save.PityAt}번째 안에 새 동료가 꼭 나와요 (지금 {save.Pity}번)" : "모든 동료를 만났어요. 겹치면 기억 조각 10개"), 0, 720, 1000, 90, 28, Ink, TextAlignmentOptions.Center);
                Btn(c.transform, $"1번 모집\n<size=26>소환석 {Save.RecruitCost}</size>", 60, 850, 420, 116, () => Pull(1), save.Gems >= Save.RecruitCost ? Hex("#a9c3ea") : Hex("#ece0c4"), 38);
                Btn(c.transform, $"10번 모집\n<size=28>소환석 {Save.RecruitCost * 10}</size>", 520, 850, 420, 116, () => Pull(10), save.Gems >= Save.RecruitCost * 10 ? Hex("#f2a83f") : Hex("#ece0c4"), 44);
            }
            else if (baseTab == 1)
            {
                Dot(c, new Vector2(500, 330), 260, new Color(1f, .9f, .7f, .5f));
                BasePic(c, "gear_anvil", 250, 80, 500, 500, true);
                Text(c, save.GearOpen ? $"내 동료 한 명의 장비 조각 {Save.GearPullShards}개가 나와요.\n조각을 모아 동료 상세에서 무기({Data.WeaponShards}개), 장신구({Data.CharmShards}개)를 만들어요." : "전용 장비는 3장부터 열려요.\n2장을 깨면 장비 소환도 할 수 있어요.", 30, 640, 940, 110, 28, Ink);
                Btn(c.transform, $"1번 소환\n<size=28>소환석 {Save.GearPullCost}</size>", 60, 850, 420, 116, () => GearPullN(1), save.GearOpen && save.Gems >= Save.GearPullCost ? Hex("#f0c070") : Hex("#ece0c4"), 44);
                Btn(c.transform, $"5번 소환\n<size=28>소환석 {Save.GearPullCost * 5}</size>", 520, 850, 420, 116, () => GearPullN(5), save.GearOpen && save.Gems >= Save.GearPullCost * 5 ? Hex("#f2a83f") : Hex("#ece0c4"), 44);
            }
            else if (baseTab == 3)
            {
                if (!save.CastleOpen) Text(c, "5장 그림자 숲길을 깨고 마왕성을 되찾으면 거점이 돼요.\n보물고, 대장간, 훈련장, 옥좌를 골드로 다시 세워요.", 30, 20, 940, 120, 30, Dim);
                else
                    for (int f = 0; f < 4; f++)
                    {
                        int lv = save.Facility[f], ff = f; bool max = lv >= Data.FacilityMax; long cost = Save.FacilityCost(lv);
                        var row = Box(c, 14, 8 + f * 70, 972, 64, f % 2 == 0 ? Hex("#efe4f6") : Hex("#f6eefa"));
                        BasePic(row, facArt[f], 6, 0, 64, 64);                               // 32칸 아이콘을 2배
                        Text(row, $"{Data.FacilityNames[f]}  <size=24><color=#7a4ab0>Lv {lv}/{Data.FacilityMax}</color></size>", 80, 0, 260, 64, 32, Ink, TextAlignmentOptions.Left, true);
                        Text(row, lv > 0 ? Data.FacilityText(f, lv) : $"다음: {Data.FacilityText(f, 1)}", 340, 0, 384, 64, 22, lv > 0 ? Ink : Dim, TextAlignmentOptions.Left);
                        Btn(row, max ? "최고" : $"올리기 {cost:N0}", 730, 6, 236, 52, () =>
                        {
                            if (save.Upgrade(ff)) { Sfx("buff", .7f); Persist.Save(save, seen); ShowBase(); Banner($"{Data.FacilityNames[ff]} Lv {save.Facility[ff]}! {Data.FacilityText(ff, save.Facility[ff])}", 1.6f, false); }
                            else Banner(max ? "이미 최고 단계예요" : "골드가 모자라요", 1f, false);
                        }, !max && save.Gold >= cost ? Hex("#c9a8ee") : Hex("#ece0c4"), 24);
                    }
            }
            else
            {
                var offers = save.ShopOffers(Today);
                for (int k = 0; k < offers.Count; k++)
                {
                    var o = offers[k]; int kk = k; bool sold = save.ShopSold(Today, k);
                    string what = o.c == null ? $"경험치 물약 {o.count}개" : $"{o.c.Name}의 장비 조각 {o.count}개";
                    var ob = Btn(c.transform, "", 20 + (k % 2) * 490, 14 + (k / 2) * 136, 470, 126, () =>
                    {
                        if (!save.Buy(Today, kk)) { Banner(save.ShopSold(Today, kk) ? "오늘은 다 팔렸어요" : o.gold > 0 ? "골드가 모자라요" : "소환석이 모자라요", 1f, false); return; }
                        Persist.Save(save, seen); Sfx("buff", .6f); ShowBase(); Banner($"샀어요! {what}", 1.2f, false);
                    }, sold ? Hex("#e6e0d2") : o.c == null ? Hex("#d3e0f5") : GearColor, 26);
                    if (o.c != null) { var fr = Frames(o.c.Def.Id); if (fr != null) Pic(ob.transform, fr[0], 10, 10, 90, 106); }
                    else PotionIcon(ob.transform, 22, 18, 1.4f);
                    Text(ob.transform, what, 110, 12, 350, 50, 28, sold ? Dim : Ink, title: true);
                    Text(ob.transform, sold ? "오늘은 다 팔렸어요" : o.gold > 0 ? $"{o.gold:N0}골드" : $"소환석 {o.gems}개", 110, 66, 350, 44, 26, sold ? Dim : Gold);
                }
            }

            if (baseTab > 1) Text(s, "동료의 기술, 별 올리기, 진화, 전용 장비는 아래 '동료' 탭에서 해요.", 48, 960, 984, 44, 26, Dim);
            NavBar(s, 2);
        }

        int baseTab;
        static readonly string[] facArt = { "fac_vault", "fac_forge", "fac_train", "fac_throne" };   // Data.FacilityNames 순서
        void GearPullN(int n)
        {
            if (!save.GearOpen) { Banner("전용 장비는 3장부터 열려요", 1.2f, false); return; }
            if (save.Gems < Save.GearPullCost * n) { Banner("소환석이 모자라요", 1f, false); return; }
            var got = new List<(Companion, string)>();
            for (int i = 0; i < n; i++) { var r = save.GearPull(gacha); got.Add((r.c, $"{r.c.Name}의 장비 조각 +{r.shards}  (모은 조각 {save.ShardsOf(r.c)})")); }
            Persist.Save(save, seen);
            Loot(got, "장비 소환", ShowBase);
        }

        // ---- PixelLab 아이콘 (Art/icons: gold, gem, potion, shard, mates, gear, memory)
        readonly Dictionary<string, Sprite> icons = new();
        /// <summary>아이콘 그림을 (x, y)에 size 크기 정사각형으로. 그림이 없으면 false.</summary>
        bool Icon(Transform p, string name, float x, float y, float size)
        {
            if (!icons.TryGetValue(name, out var sp))
            {
                var t = Resources.Load<Texture2D>("Art/icons/" + name);
                if (t != null) { t.filterMode = FilterMode.Point; sp = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f)); }
                icons[name] = sp;
            }
            if (sp == null) return false;
            var img = Box(p, x, y, size, size, Color.white, "icon").GetComponent<Image>(); img.sprite = sp; img.preserveAspect = true;
            return true;
        }

        /// <summary>A small potion flask drawn from boxes (bag, shop, rewards).</summary>
        void PotionIcon(Transform p, float x, float y, float k = 1)
        {
            if (Icon(p, "potion", x, y, 60 * k)) return;
            Box(p, x + 14 * k, y, 16 * k, 10 * k, Hex("#8a6038"));
            Box(p, x + 18 * k, y + 10 * k, 8 * k, 12 * k, Hex("#cfe3f2"));
            var b = Round(Box(p, x + 2 * k, y + 20 * k, 40 * k, 40 * k, Hex("#5fa3e0"))); Box(b, 8 * k, 8 * k, 10 * k, 10 * k, new Color(1, 1, 1, .6f));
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
            Box(s, 0, 0, 1080, 1920, Hex("#ece6f4"));
            Text(s, got.Count == 1 ? "소환진이 빛나요…" : "소환진이 크게 빛나요…", 0, 120, 1080, 80, 52, Hex("#8a5ad0"), TextAlignmentOptions.Center, true);
            int cols = got.Count == 1 ? 1 : 5;
            float w = got.Count == 1 ? 520 : 190, h = w * 1.18f;
            for (int i = 0; i < got.Count; i++)
            {
                var (who, isNew) = got[i];
                float x = got.Count == 1 ? 280 : 20 + (i % cols) * 212, y = got.Count == 1 ? 420 : 400 + (i / cols) * 560;
                var glow = Box(s, x - 10, y - 10, w + 20, h + 20, isNew ? new Color(1f, .8f, .3f, .35f) : new Color(.7f, .6f, 1f, .2f));
                var sil = Pic(s, Gray(who.Def.Id), x, y, w, h); sil.color = Color.black;
                var col = Pic(s, Frames(who.Def.Id)[0], x, y, w, h); col.color = new Color(1, 1, 1, 0);
                var label = Text(s, isNew ? $"<color=#c27a10>새 동료!</color>\n{who.FullName}" : $"{who.FullName}\n<size={(got.Count == 1 ? 34 : 22)}><color=#8a5ad0>기억 조각 +10</color></size>",
                    x - 40, y + h + 10, w + 80, 140, got.Count == 1 ? 52 : 26, Ink, TextAlignmentOptions.Center, true);
                label.alpha = 0;
                float at = Time.time + .8f + i * .25f;
                var center = new Vector2(x + w / 2, -(y + h / 2));
                later.Add((at, () => { if (col == null) return; col.color = Color.white; sil.color = new Color(0, 0, 0, 0); label.alpha = 1; Spark(center, isNew ? Gold : Hex("#8a5ad0"), isNew ? 30 : 12, isNew ? 380 : 220, 12, .8f); }));
            }
            Btn(s, "여관으로", 290, 1660, 500, 130, ShowBase, Hex("#f2a83f"), 48);
        }

        // ================================================================== 편성 (끌어서 놓기)
        readonly List<RectTransform> slotRects = new();
        readonly List<Image[]> slotVis = new();   // 편성 판의 칸 테두리: 끌 때만 보임 (안은 투명)
        RectTransform ghost; int dragRoster = -1; bool dragFromSlot;

        void ShowFormation()
        {
            battle = null;
            var s = NewScreen();
            var st = StageNow;
            Text(s, "출격 편성", 48, 50, 600, 80, 64, Gold, title: true);
            Text(s, st.name, 48, 130, 560, 60, 38, Ink);
            Btn(s, dungeon >= 0 ? "동굴" : tower >= 0 ? "탑" : "지도", 820, 50, 210, 90, dungeon >= 0 ? ShowDungeon : tower >= 0 ? ShowTower : ShowMap, Hex("#ece0c4"), 36);

            // 마왕 인장: 이름 줄 오른쪽
            if (save.SealSlots > 0)
            {
                Tag? cur = save.Seal;
                var sb = Btn(s, "", 620, 128, 410, 56, SealPicker, cur.HasValue ? Hex("#f2b8a8") : Panel, 26);
                Text(sb.transform, cur.HasValue ? $"마왕 인장 · {cur.Value}" : "마왕 인장 고르기", 0, 0, 410, 56, 26, cur.HasValue ? Red : Dim, TextAlignmentOptions.Center, true);
            }

            // 전투판 미리 보기: 전투와 같은 바탕 위에 적(위 3줄)과 우리 편(아래 3줄)이 서 있음. 칸은 동료를 끌 때만 보임
            slotRects.Clear(); slotVis.Clear();
            const float StageY = 196, StageH = 800, RowH = 124;
            var waves = st.waves; int pw = Math.Min(previewWave, waves.Length - 1); float enemyTop = StageY;
            int theme = dungeon >= 0 ? 4 : tower >= 0 ? Data.TowerScene(tower) : Data.SceneOf(current);
            var board = Box(s, 0, StageY, 1080, StageH, SceneGround[theme], "board"); board.gameObject.AddComponent<RectMask2D>();
            var gtex = Resources.Load<Texture2D>("Art/battle/fb" + theme);
            if (gtex != null) { gtex.filterMode = FilterMode.Point; var gi = Box(board, 0, -90, 1080, 980, Color.white, "ground").GetComponent<Image>(); gi.sprite = Sprite.Create(gtex, new Rect(0, 0, gtex.width, gtex.height), new Vector2(.5f, .5f)); }
            Vector2 Spot(int x, int y) => new Vector2(132 + x * 164, 8 + y * RowH);   // 전투의 CellPos와 같은 열, 줄은 조금 좁게
            void LvPill(Transform p, float cx, float y, string t, Color c) { var pill = Box(p, cx - 56, y, 112, 30, new Color(.15f, .12f, .2f, .72f)); Round(pill); Text(pill, t, 0, 0, 112, 30, 20, c, TextAlignmentOptions.Center, true); }
            // 적: 지금 고른 무리
            var eCells = Battle.EnemyCells(waves[pw]);
            var order = Enumerable.Range(0, waves[pw].Length).OrderBy(i => eCells[i].y).ToList();
            foreach (int i in order)
            {
                var d = Data.Enemies[Battle.Id(waves[pw][i])]; var q = Spot(eCells[i].x, eCells[i].y);
                bool big = d.Id is "golem" or "ogre" or "stormgolem" or "darkknight" or "riftbeast" || d.Id.StartsWith("boss");
                float w = big ? 165 : 132, h = big ? 195 : 156;
                Box(board, q.x + 30, q.y + 140, 100, 16, new Color(0, 0, 0, .3f)); Round(board.GetChild(board.childCount - 1).GetComponent<RectTransform>());
                var ef = Frames(d.Id); if (ef != null) Pic(board, ef[0], q.x + 80 - w / 2, q.y + 150 - h, w, h, true);
                LvPill(board, q.x + 80, q.y + 144, $"Lv {st.level}", Hex("#ffd0c8"));
                var etags = new List<string>();   // 원거리·근접은 쓰지 않음. 배치를 바꿀 만한 것만
                var role = Data.RoleOf(d.Id); if (role == Role.Dive) etags.Add("뛰어듦"); else if (role == Role.Backline) etags.Add("뒷줄 노림");
                if (Data.EnemySkills.TryGetValue(d.Id, out var esk)) foreach (var k in esk) { var sh = k.Effect == Effect.Row ? "줄 공격" : k.Effect == Effect.Column ? "열 공격" : k.Effect == Effect.Splash ? "주변 공격" : null; if (sh != null && !etags.Contains(sh)) etags.Add(sh); }
                if (etags.Count > 0) { var tg = Box(board, q.x + 10, q.y - 4, 140, 30, new Color(.85f, .25f, .25f, .85f)); Round(tg); Text(tg, etags[0], 0, 0, 140, 30, 20, Color.white, TextAlignmentOptions.Center, true); }
            }
            // 무리 탭: 오른쪽 꾸밈 띠에 세로로
            for (int w = 0; w < waves.Length; w++)
            {
                int ww = w; bool last = w == waves.Length - 1 && (st.name.Contains("(보스)") || st.name.Contains("(강적)"));
                var tb = Btn(board, "", 950, 14 + w * 64, 120, 56, () => { previewWave = ww; ShowFormation(); }, w == pw ? Hex("#f2b8a8") : Panel, 22);
                Text(tb.transform, last ? (st.name.Contains("(보스)") ? "보스" : "강적") : $"{w + 1}무리", 0, 0, 120, 56, 22, w == pw ? Red : Dim, TextAlignmentOptions.Center, true);
            }
            // 우리 편: 아래 3줄 × 5칸. 칸은 숨겨 두고 끌 때만 보임 (DragBegin). 동료를 누르면 상세, 끌면 자리 바꿈·빼기
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < Save.Cols; col++)
                {
                    int cell = row * Save.Cols + col, k = save.SlotAt(cell), cc = cell; var q = Spot(col, 3 + row);
                    var c = k >= 0 ? save.Roster[save.Party[k]] : null;
                    var hit = Box(board, q.x, q.y + 20, 160, RowH + 12, new Color(1, 1, 1, 0), "cell");
                    var ol = hit.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0, 0, 0, 0); ol.effectDistance = new Vector2(4, -4);
                    slotRects.Add(hit);
                    float ch = RowH + 12;   // 둥근 타일: 칸 사이 틈, 옅은 흰 바탕 + 흰 테
                    var tileFill = Round(Box(hit, 8, 8, 144, ch - 16, new Color(0, 0, 0, 0))).GetComponent<Image>();
                    var tileRing = Box(hit, 8, 8, 144, ch - 16, new Color(0, 0, 0, 0)).GetComponent<Image>();
                    tileRing.sprite = RingSprite(); tileRing.type = Image.Type.Sliced; tileRing.pixelsPerUnitMultiplier = 1;
                    slotVis.Add(new[] { tileFill, tileRing });
                    if (c == null) continue;
                    Box(board, q.x + 30, q.y + 140, 100, 16, new Color(0, 0, 0, .3f)); Round(board.GetChild(board.childCount - 1).GetComponent<RectTransform>());
                    var fr = Frames(c.Def.Id); if (fr != null) Pic(board, fr[0], q.x + 14, q.y - 6, 132, 156);
                    LvPill(board, q.x + 80, q.y + 144, $"Lv {c.Level}", Color.white);
                    bool guarded = c.Def.Job != Job.Knight && Enumerable.Range(0, row).Any(r => { int kk = save.SlotAt(r * Save.Cols + col); return kk >= 0 && save.Roster[save.Party[kk]].Def.Job == Job.Knight; });
                    if (guarded) { var g = Box(board, q.x + 104, q.y + 4, 56, 30, Hex("#3f6fb5")); Round(g); Text(g, "보호", 0, 0, 56, 30, 19, Color.white, TextAlignmentOptions.Center, true); }   // 같은 열 앞에 기사
                    hit.SetAsLastSibling(); hit.GetComponent<Image>().raycastTarget = true;
                    hit.gameObject.AddComponent<Button>().onClick.AddListener(() => { int kk = save.SlotAt(cc); if (kk >= 0) Detail(save.Roster[save.Party[kk]], ShowFormation); });
                    MakeDraggable(hit.gameObject, save.Party[k], true);
                }
            foreach (var r in slotRects) r.GetComponent<Image>().raycastTarget = true;   // 빈 칸도 놓을 자리로 잡히게 (보이지는 않음)

            // 특성(시너지): 판 아래. 칩을 누르면 단계별 수치
            var syn = save.Synergy;
            float sy = StageY + StageH + 12;
            var tags = syn.Present.OrderByDescending(t => syn.Count(t)).ThenBy(t => t.Kind).ThenBy(t => t.Value).ToList();
            for (int k = 0; k < tags.Count; k++)
            {
                var t = tags[k]; int n = syn.Count(t); int si = Array.FindIndex(Synergies.All, x => x.tag == t);
                bool on = si >= 0 && syn.On(si); bool sealed_ = save.Seal == t;
                float chipX = 44 + (k % 4) * 250, chipY = sy + (k / 4) * 58;
                var chip = Btn(s, "", chipX, chipY, 240, 50, () => SynTip(s, t, si, n, chipX, chipY), on ? Hex("#f5dc9a") : Panel, 24);
                string next = si < 0 ? "" : n >= 5 ? " 최대" : $"/{Math.Max(2, n + 1)}";
                Text(chip.transform, $"{t} {n}{next}" + (sealed_ ? " <size=18>+인장</size>" : ""), 0, 0, 240, 50, 24, on ? Gold : Dim, TextAlignmentOptions.Center, true);
            }
            float ey = sy + Math.Max(1, (tags.Count + 3) / 4) * 58 + 2;
            var active = Enumerable.Range(0, Synergies.All.Length).Where(syn.On).Select(i => $"<color=#c27a10>{Synergies.All[i].name} {syn.Count(Synergies.All[i].tag)}</color> {Synergies.Desc(i, syn.Tier(i))}").ToList();
            if (syn.Truce) active.Insert(0, "<color=#3f6fb5>휴전</color> 인간과 마족이 함께: 동료 모두 공격·방어 +8%");
            if (active.Count == 0) active.Add("<color=#7d6e57>켜진 특성이 없어요 · 같은 종족·직업·조각 2명</color>");
            Text(s, string.Join("\n", active), 48, ey, 984, 30 * active.Count, 22, Ink);
            float synTop = sy; ey += 30 * active.Count + 10;

            // 함께하는 동료: 끌어서 판에 올림 (누르면 상세). 한 줄 7칸, 출격 버튼 위에 들어가게 높이를 맞춤
            var list = Enumerable.Range(0, save.Roster.Count).Where(i => save.Joined.Contains(save.Roster[i].Def.Id)).ToList();
            int perRow = 7, rows = Math.Max(1, (list.Count + perRow - 1) / perRow);
            float top = ey, cardH = Mathf.Min(128, (1772 - top) / rows - 8), cardW = 992f / perRow - 8;
            for (int n = 0; n < list.Count; n++)
            {
                int i = list[n]; var c = save.Roster[i];
                float x = 44 + (n % perRow) * (cardW + 8), y = top + (n / perRow) * (cardH + 8);
                bool inParty = save.Party.IndexOf(i) >= 0;
                var card = Btn(s, "", x, y, cardW, cardH, () => Detail(c, ShowFormation), inParty ? Hex("#d3e0f5") : Panel);
                float ph = cardH - 30;
                var cf = Frames(c.Def.Id); if (cf != null) Pic(card.transform, cf[0], (cardW - ph * .85f) / 2, 2, ph * .85f, ph);
                Text(card.transform, $"{c.Name} <size=15><color=#7d6e57>Lv {c.Level}</color></size>", 2, cardH - 30, cardW - 4, 26, 19, Ink, TextAlignmentOptions.Center, true);
                if (inParty) { var cg = card.gameObject.AddComponent<CanvasGroup>(); cg.alpha = .5f; }   // 이미 판에 있는 동료는 흐리게
                MakeDraggable(card.gameObject, i, false);
            }

            // 튜토리얼 (1-1 ~ 2-3): 이 화면에서 배울 것
            if (!Side) {
            if (current == 0) Coach("place", "영웅 배치", "아래 동료를 끌어서 판 아래쪽에 올려요. 끄는 동안 놓을 칸이 보여요. 판 밖으로 끌어내면 빠져요. 위쪽 줄이 적과 가까워요.\n근접 동료는 가장 가까운 적에게 걸어가 싸우고, 원거리 동료는 사거리(칸 수) 안에서 쏴요. 튼튼한 동료를 앞에, 원거리·회복 동료는 뒤에 두면 좋아요.\n동료를 누르면 기술과 장비를 볼 수 있어요.", 40, 232, 1000, 490);
            else if (current >= 2 && current < Data.TutorialStages) Coach("synergy", "시너지 (특성)", "같은 종족·직업·조각을 가진 동료가 2명이면 특성이 켜져요(노란 칩). 아래에 켜진 효과가 보여요.\n조각을 되찾으면 칩을 눌러 마왕 인장으로 +1을 줄 수도 있어요.", 40, synTop - 8, 1000, ey - synTop + 8);
            if (current >= 3 && current < Data.TutorialStages) Coach("chainkind", "동료마다 맞는 연결", "동료를 누르면 궁극기가 1·2·3연결 때 무엇을 하는지 보여요. 노란 줄이 그 동료에게 가장 잘 맞는 연결이에요.\n1연결형은 바로, 2연결형은 둘, 3연결형은 셋 모아서 쓰세요.", 40, top - 8, 1000, rows * (cardH + 8) + 8);
            bool tricky = waves.SelectMany(w => w).Select(Battle.Id).Any(id => Data.RoleOf(id) != Role.None || (Data.EnemySkills.TryGetValue(id, out var k) && k.Any(x => x.Effect >= Effect.Row && x.Effect <= Effect.Splash)));
            if (current >= Data.TutorialStages && tricky) Coach("enemyview", "적 배치 보고 놓기", "위에 적이 설 자리가 보여요. 오른쪽 무리 탭을 눌러 다음 무리도 봐요.\n· 뛰어듦: 첫걸음에 가장 뒷줄 동료 옆으로 뛰어들어요\n· 뒷줄 노림: 가장 뒷줄 동료를 쏴요\n· 줄·열·주변 공격: 그 모양 안의 동료가 함께 맞아요\n기사 바로 뒤(같은 열)에 둔 동료는 '보호'로 받는 피해 −25%.", 40, enemyTop - 8, 1000, 290);
            if (current == 5) Coach("combo", "조합", "보스전이에요. 조합을 생각해 보세요.\n앞줄의 브로크와 둠바르가 길을 막고, 모아가 뒤에서 회복해요.\n둠바르 2·3연결로 약화를 쌓아 보스 공격을 줄이고\n· 루미·핌은 3연결로 크게. 3연결을 쓰면 마왕이 동료 모두 공격 +35%\n· 마왕 필살기 뒤 5초는 동료 방어 +30%라 위험할 때 쓰기 좋아요", 40, 232, 1000, 490);

            }
            bool ready = save.PartyCount >= 1;
            Btn(s, ready ? "출격!" : "동료를 판에 놓아 주세요", 240, 1790, 600, 110, () =>
            {
                if (save.PartyCount == 0) return;
                var key = $"before:{current}";
                if (!Side && current == save.Stage && Story.Scenes.ContainsKey(key) && !seen.Contains(key)) Talk(key, StartBattle);
                else StartBattle();
            }, ready ? Hex("#f2a83f") : Hex("#ece0c4"), 50);
        }

        /// <summary>Choose what a seal slot stands for: any synergy tag, or empty.</summary>
        /// <summary>마왕 인장 고르기: 되찾은 조각의 인장 중 하나만 찍음. 아직 못 되찾은 조각은 잠겨 보임.</summary>
        void SealPicker()
        {
            var s = NewScreen();
            Text(s, "마왕 인장", 48, 50, 700, 80, 60, Gold, title: true);
            Btn(s, "돌아가기", 780, 50, 250, 90, ShowFormation, Hex("#ece0c4"), 34);
            Text(s, "되찾은 조각의 인장 하나만 찍어요 · 찍은 속성은 동료가 한 명 더 있는 것처럼 세요", 48, 150, 984, 80, 28, Ink);
            var syn = save.Synergy; var all = new[] { Shard.Fire, Shard.Frost, Shard.Shadow, Shard.Storm, Shard.Void };
            for (int i = 0; i < all.Length; i++)
            {
                var t = new Tag(all[i]); int si = Array.FindIndex(Synergies.All, x => x.tag == t); bool have = save.CanSeal(t), here = save.Seal == t;
                var b = Btn(s, "", 48, 260 + i * 170, 984, 156, () => { if (!have) return; save.SetSeal(t); Persist.Save(save, seen); ShowFormation(); }, here ? Hex("#f2b8a8") : have ? Panel : Hex("#e6e0d2"), 26);
                Text(b.transform, have ? $"{Synergies.All[si].name} 인장" + (here ? "  <size=26>찍은 인장</size>" : "") : $"{Synergies.All[si].name} 인장  <size=26>조각을 되찾으면</size>", 24, 14, 930, 56, 38, here ? Red : have ? Ink : Dim, TextAlignmentOptions.Left, true);
                Text(b.transform, have ? Synergies.Desc(si, Math.Max(1, syn.Tier(si) + (here ? 0 : 1))) : "", 24, 82, 930, 56, 26, Dim);
            }
        }

        /// <summary>특성 칩을 누르면 바로 아래에 작은 말풍선: 효과와 인원별 수치 (지금 단계는 금색). 아무 데나 누르면 닫힘.</summary>
        RectTransform synTip;
        void SynTip(Transform s, Tag t, int si, int n, float x, float y)
        {
            if (synTip != null) { Destroy(synTip.gameObject); synTip = null; return; }
            var shade = Box(s, 0, 0, 1080, 1920, new Color(0, 0, 0, 0), "tipclose"); shade.GetComponent<Image>().raycastTarget = true;
            shade.gameObject.AddComponent<Button>().onClick.AddListener(() => { Destroy(shade.gameObject); synTip = null; });
            float w = 620, h = si < 0 ? 90 : 150, px = Mathf.Clamp(x + 118 - w / 2, 40, 1040 - w), py = y + 62;
            var tip = Box(shade, px, py, w, h, Panel, "tip"); Dress(tip, "btn_cream", .32f, 10);
            synTip = shade;
            if (si < 0) { Text(tip, $"{t}: 이 표시는 특성이 없어요", 20, 0, w - 40, h, 24, Dim, TextAlignmentOptions.Center); return; }
            var all = Synergies.All[si]; int tier = save.Synergy.Tier(si);
            Text(tip, $"{all.name}  <size=20><color=#7d6e57>{string.Format(all.desc, "N")}</color></size>", 22, 14, w - 44, 40, 26, Gold, TextAlignmentOptions.Left, true);
            Text(tip, string.Join("    ", Enumerable.Range(1, Synergies.MaxTier).Select(tt => (tt == tier ? "<color=#c27a10>" : "<color=#7d6e57>") + $"{tt + 1}명 {all.vals[tt - 1]:0}%</color>")), 22, 66, w - 44, 40, 24, Ink, TextAlignmentOptions.Left, true);
            Text(tip, $"지금 {n}명", 22, 104, w - 44, 32, 20, Dim);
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
            foreach (var e in slotVis) SlotLook(e, false);   // 끄는 동안만 칸이 보임
            DragMove(screen);
        }

        internal void DragMove(Vector2 screen)
        {
            if (ghost == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
            ghost.anchoredPosition = local + new Vector2(540, -960);   // root 가운데 기준 → 왼쪽 위 기준
            for (int k = 0; k < slotRects.Count; k++)
            {
                bool over = RectTransformUtility.RectangleContainsScreenPoint(slotRects[k], screen, null);
                
                if (k < slotVis.Count) SlotLook(slotVis[k], over);
            }
        }

        internal void DragEnd(Vector2 screen)
        {
            if (ghost != null) Destroy(ghost.gameObject);
            ghost = null;
            int target = slotRects.FindIndex(r => RectTransformUtility.RectangleContainsScreenPoint(r, screen, null));
            if (target >= 0) save.PlaceAt(dragRoster, target);
            else if (dragFromSlot) save.Remove(dragRoster);   // 칸 밖으로 끌어내면 빠짐
            dragRoster = -1;
            ShowFormation();
        }

        // ================================================================== 동료 상세
        Action detailBack;
        int detailTab;   // 0 정보(무대), 1 기술·궁극기
        /// <summary>동료 한 명의 모든 것. 정보 탭: 왕국 무대 가운데 큰 그림, 양옆 장비 칸, 전투력과 능력치, 진화·별.
        /// 기술·궁극기 탭: 궁극기 고르기와 기술 표(다시 배우기). back = 돌아갈 화면 (새로 들어오면 정보 탭부터).</summary>
        void Detail(Companion c, Action back = null)
        {
            if (back != null) { detailBack = back; detailTab = 0; }
            var s = NewScreen();
            Btn(s, "돌아가기", 780, 24, 250, 86, () => (detailBack ?? ShowMates)(), Hex("#ece0c4"), 34);
            for (int i = 0; i < 2; i++)   // 탭
            {
                int ti = i; bool on = detailTab == i;
                var tb = Btn(s, i == 0 ? "정보" : "기술 · 궁극기", 40 + i * 507, 150, 493, 92, () => { if (detailTab != ti) { detailTab = ti; Detail(c); } }, on ? Hex("#f2c565") : Hex("#e6eef4"), 38);
                if (!on) tb.GetComponentInChildren<TextMeshProUGUI>().color = Dim;
            }
            if (detailTab == 0) DetailInfo(s, c); else DetailSkills(s, c);
        }

        /// <summary>무대 액자: 금 테두리 + 하늘색 바깥선 안에 Art/base/stage_bg (성벽·정원).</summary>
        RectTransform Stage(Transform s, float x, float y, float w, float h, float bgOffset = 0)
        {
            Round(Box(s, x - 14, y - 14, w + 28, h + 28, Hex("#9fd0ee")));
            Round(Box(s, x - 9, y - 9, w + 18, h + 18, Hex("#d9a93a")));
            var st = Box(s, x, y, w, h, Hex("#bfe3f6"), "stage");
            st.gameObject.AddComponent<RectMask2D>();
            float bh = Math.Max(w * 200f / 248f, h), bw = bh * 248f / 200f;   // 무대가 그림보다 높으면 그림을 키우고 양옆을 자름
            var bg = BasePic(st, "stage_bg", (w - bw) / 2, -bgOffset, bw, bh);
            if (bg == null) Box(st, 0, h * .62f, w, h * .38f, Hex("#8fd06e"));   // 그림이 없으면 하늘·잔디만
            return st;
        }

        /// <summary>이름(도현, 흰 글씨 + 갈색 테두리)과 그 아래 리본 칭호(주아). 칭호가 이름 아래라 위 장식에 잘리지 않음.</summary>
        void NamePlate(Transform p, Companion c, float cx, float y, float nameSize, string extra = "")
        {
            OutlinedName(p, c.Name, cx - 300, y, 600, nameSize * 1.25f, nameSize, TextAlignmentOptions.Center);
            string t = c.Title + extra; float tw = Mathf.Max(220, t.Length * nameSize * .5f + 60), ty = y + nameSize * 1.25f + 4;
            Round(Box(p, cx - tw / 2, ty, tw, nameSize * .72f, Hex("#d9a93a")));
            Round(Box(p, cx - tw / 2 + 4, ty + 4, tw - 8, nameSize * .72f - 8, Hex("#fff3c8")));
            var tt = Text(p, t, cx - tw / 2, ty, tw, nameSize * .72f, nameSize * .44f, Hex("#7a4300"), TextAlignmentOptions.Center);
            tt.font = labelFont;
        }

        /// <summary>흰 이름 + 갈색 테두리: 갈색 글자를 사방으로 조금씩 밀어 깔고 위에 흰 글자 (동적 글꼴은 TMP 테두리가 안 보여서).</summary>
        void OutlinedName(Transform p, string name, float x, float y, float w, float h, float size, TextAlignmentOptions align)
        {
            var brown = Hex("#b0731a"); float o = Mathf.Max(3, size * .06f);
            Text(p, name, x, y + o * 1.6f, w, h, size, new Color(.35f, .2f, .05f, .35f), align, true);   // 아래 그림자
            foreach (var (dx, dy) in new[] { (-o, 0f), (o, 0f), (0f, -o), (0f, o), (-o, -o), (o, -o), (-o, o), (o, o) }) Text(p, name, x + dx, y + dy, w, h, size, brown, align, true);
            Text(p, name, x, y, w, h, size, Color.white, align, true);
        }

        /// <summary>장비까지 넣은 체력·공격·방어 (화면 표시용, Battle의 장비 식과 같음).</summary>
        static (float hp, float atk, float def, float atkGear) GearedStats(Companion c)
        {
            float hp = c.Def.Hp * c.Scale, atk = c.Def.Atk * c.Scale, def = c.Def.Def * c.Scale, ag = 0;
            if (c.GearRank[0] > 0) { ag = atk * Data.GearStat(c.GearRank[0], c.GearPlus[0]); atk += ag; }
            if (c.GearRank[1] > 0) { float st = Data.GearStat(c.GearRank[1], c.GearPlus[1]); hp *= 1 + st; def *= 1 + st / 2; }
            return (hp, atk, def, ag);
        }
        /// <summary>전투력: 한눈에 비교하는 숫자 하나. 체력 + 공격×10 + 방어×5 (장비 포함).</summary>
        public static int Power(Companion c) { var (hp, atk, def, _) = GearedStats(c); return Mathf.RoundToInt(hp + atk * 10 + def * 5); }

        void DetailInfo(RectTransform s, Companion c)
        {
            var st = Stage(s, 40, 262, 1000, 1000);   // 2026-12-18: 궁극기 칸을 기술 탭으로 옮긴 만큼 무대를 키움 (800 → 1000)
            // Lv 알약
            Round(Box(st, 22, 22, 170, 58, Hex("#7fb6dc"))); Round(Box(st, 25, 25, 164, 52, new Color(1, 1, 1, .9f)));
            Text(st, $"Lv {c.Level}", 22, 22, 170, 58, 34, Hex("#3f6f99"), TextAlignmentOptions.Center, true);
            NamePlate(st, c, 500, 14, 76);
            // 가운데 큰 그림 (진화하면 금빛)
            var fr = Frames(c.Def.Id);
            if (c.Evolved) Round(Box(st, 290, 396, 420, 446, new Color(1f, .85f, .35f, .28f), "aura"));
            if (fr != null) Pic(st, fr[0], 262, 316, 476, 562);
            float sw = c.Evolved ? 330 : 250;   // 별: 무대 앞 크림 알약 위에 (잔디·돌 위에서도 잘 보이게)
            Round(Box(st, 500 - sw / 2, 880, sw, 60, Hex("#d9a93a"))); Round(Box(st, 500 - sw / 2 + 3, 883, sw - 6, 54, Hex("#fff8e4")));
            Text(st, Stars(c.Star, Companion.MaxStar) + (c.Evolved ? " <size=26><color=#d98a00>진화</color></size>" : ""), 500 - sw / 2, 880, sw, 60, 40, Hex("#f1b51c"), TextAlignmentOptions.Center);
            // 양옆 장비 칸: 왼쪽 무기, 오른쪽 장신구 (누르면 장비 화면)
            foreach (GearSlot g in new[] { GearSlot.Weapon, GearSlot.Charm })
            {
                var gd = c.GearOf(g); int rk = c.GearRank[(int)g], pl = c.GearPlus[(int)g]; var gg = g;
                var b = Btn(st, "", g == GearSlot.Weapon ? 34 : 746, 290, 220, 290, () => GearView(c, gg), rk > 0 ? GearColor : Panel, 26).transform;
                Text(b, g == GearSlot.Weapon ? "무기" : "장신구", 0, 14, 220, 36, 26, Dim, TextAlignmentOptions.Center);
                Round(Box(b, 50, 54, 120, 120, rk > 0 ? Hex("#e3f1fa") : Hex("#efe9da")));
                Icon(b, g == GearSlot.Weapon ? "gear" : "charm", 60, 64, 100);
                if (rk == 0) foreach (var im in b.GetComponentsInChildren<Image>()) if (im.name == "icon") im.color = new Color(1, 1, 1, .4f);
                if (pl > 0) { Round(Box(b, 150, 52, 60, 36, Hex("#e08a2c"))); Text(b, $"+{pl}", 150, 52, 60, 36, 26, Color.white, TextAlignmentOptions.Center, true); }
                if (rk > 0)
                {
                    Text(b, Stars(rk, Data.GearMaxRank), 0, 178, 220, 32, 24, Hex("#e0a010"), TextAlignmentOptions.Center);
                    Text(b, g == GearSlot.Weapon ? $"공격 +{Data.GearStat(rk, pl) * 100:0}%" : $"체력 +{Data.GearStat(rk, pl) * 100:0}%", 0, 208, 220, 32, 24, Dim, TextAlignmentOptions.Center);
                    Text(b, gd.Name, 10, 240, 200, 30, 19, Gold, TextAlignmentOptions.Center);
                }
                else if (!save.GearOpen) Text(b, "3장부터\n조각으로 만들어요", 0, 190, 220, 80, 22, Dim, TextAlignmentOptions.Center);
                else
                {
                    int have = save.ShardsOf(c), need = Save.ShardsNeeded(g, 0);
                    Text(b, g == GearSlot.Charm && c.GearRank[0] == 0 ? "무기 먼저" : $"조각 {have} / {need}", 0, 190, 220, 34, 24, Dim, TextAlignmentOptions.Center);
                    Round(Box(b, 25, 234, 170, 18, Hex("#e5dcc6")));
                    float f = Mathf.Clamp01(have / (float)need); if (f > 0) Round(Box(b, 25, 234, 170 * f, 18, Hex("#f0a83a")));
                }
            }
            // 진화 (왼쪽) · 별 올리기 (오른쪽)
            if (!c.Evolved)
            {
                bool can = save.CanEvolve(c);
                Btn(st, $"진화\n<size=20>Lv {Data.EvolveLevel} · 별 {Data.EvolveStar} · {Data.EvolveGold:N0}G</size>", 34, 640, 220, 100, () =>
                {
                    if (!save.Evolve(c))
                    {
                        Banner(c.Level < Data.EvolveLevel ? $"Lv {Data.EvolveLevel}이 되어야 해요" : c.Star < Data.EvolveStar ? $"별이 {Data.EvolveStar}개여야 해요 (옆의 별 올리기)" : "골드가 모자라요", 1.4f, false);
                        return;
                    }
                    Persist.Save(save, seen); Detail(c);
                    Banner($"진화! {c.FullName}", 1.6f, true);
                }, can ? Hex("#f0c070") : Hex("#ece0c4"), 30);
            }
            else
            {
                Round(Box(st, 34, 640, 220, 100, new Color(1, 1, 1, .85f)));
                Text(st, $"{c.Def.Title}에서 진화\n능력 ×{Data.EvolveScale} · 궁극기 ×{Data.EvolveUltMul}", 34, 640, 220, 100, 20, Hex("#d98a00"), TextAlignmentOptions.Center);
            }
            bool maxStar = c.Star >= Companion.MaxStar;
            Btn(st, maxStar ? "최고 별" : $"별 올리기\n<size=20>기억 조각 {c.Memory}/{Companion.MemoryToNext(c.Star)}</size>", 746, 640, 220, 100, () =>
            {
                if (c.StarUp()) { Persist.Save(save, seen); Sfx("win", .6f); Detail(c); Banner($"{c.Name} ★{c.Star}! 능력치 +15%", 1.4f, true); }
                else Banner(maxStar ? "이미 최고 별이에요" : "기억 조각이 모자라요. 소환진에서 같은 동료가 나오면 10개씩 모여요", 1.6f, false);
            }, c.CanStarUp ? Hex("#f2a83f") : Hex("#ece0c4"), 30);

            // 전투력 하나 크게 + 체력·공격·방어는 아이콘과 숫자
            var (hp, atk, def, ag) = GearedStats(c);
            var pw = Box(s, 40, 1290, 1000, 250, Panel);
            Round(Box(pw, 0, 0, 1000, 250, Hex("#d9a93a"))); Round(Box(pw, 5, 5, 990, 240, Hex("#fffaf0")));
            Icon(pw, "power", 46, 26, 52);
            Text(pw, "전투력", 108, 30, 300, 48, 34, Hex("#9a7a3a"), TextAlignmentOptions.Left, true);
            var pn = Text(pw, $"{Power(c):N0}", 46, 70, 420, 120, 108, Hex("#e08a00"), TextAlignmentOptions.Left, true);
            pn.outlineWidth = .12f; pn.outlineColor = new Color32(163, 93, 0, 255);
            Text(pw, $"{Names.Of(c.Def.Race)} {Names.Of(c.Def.Job)}" + (c.Def.Shard != Shard.None ? $" · {Names.Of(c.Def.Shard)} 조각" : "") + (c.Def.Ranged ? " · 원거리" : " · 근접"), 48, 196, 420, 36, 22, Dim);
            var rows = new[] { ("stat_hp", $"{hp:0}", "체력"), ("stat_atk", $"{atk:0}", ag >= .5f ? $"공격 (+{ag:0} 무기)" : "공격"), ("stat_def", $"{def:0}", "방어") };
            for (int i = 0; i < 3; i++)
            {
                var ch = Box(pw, 460, 32 + i * 64, 510, 54, Hex("#b9d8ec")); Round(ch);
                Round(Box(ch, 3, 3, 504, 48, Hex("#eef6fb")));
                Icon(ch, rows[i].Item1, 16, 5, 44);
                Text(ch, rows[i].Item2, 74, 0, 200, 54, 38, Hex("#3d4a58"), TextAlignmentOptions.Left, true);
                Text(ch, rows[i].Item3, 230, 0, 260, 54, 24, Hex("#8094a6"), TextAlignmentOptions.Right);
            }
            // 레벨·경험치 막대
            Text(s, $"Lv {c.Level}<size=24><color=#8aa>/{Companion.MaxLevel}</color></size>", 40, 1556, 240, 56, 36, Hex("#3f6f99"), TextAlignmentOptions.Left, true);
            Round(Box(s, 280, 1568, 590, 32, Hex("#9fc9e6"))); Round(Box(s, 283, 1571, 584, 26, Hex("#dfe9f0")));
            bool maxLv = c.Level >= Companion.MaxLevel; float xf = maxLv ? 1 : Mathf.Clamp01(c.Xp / (float)Companion.XpToNext(c.Level));
            if (xf > 0) Round(Box(s, 283, 1571, 584 * xf, 26, Hex("#5bb0ec")));
            Text(s, maxLv ? "최고 레벨" : $"{c.Xp} / {Companion.XpToNext(c.Level)}", 870, 1556, 170, 56, 26, Dim, TextAlignmentOptions.Right);
            // 궁극기는 이름만, 설명은 '기술 · 궁극기' 탭에서 (누르면 그 탭으로)
            var uu = c.UltChoice;
            var ub = Btn(s, "", 40, 1636, 1000, 120, () => { detailTab = 1; Detail(c); }, Hex("#fff3d6"), 30);
            Text(ub.GetComponent<RectTransform>(), $"궁극기 · {uu.Name}  <size=26><color=#c98a2a>{Data.ChainName(c.Def.Ultimate.Chain)}</color></size>", 34, 0, 640, 120, 40, Gold, TextAlignmentOptions.Left, true);
            Text(ub.GetComponent<RectTransform>(), "설명 보기  ›", 660, 0, 300, 120, 30, Hex("#a8681a"), TextAlignmentOptions.Right, true);
            if (c.EvolveReady) Coach("evolve", "진화", $"Lv {Data.EvolveLevel}, 별 {Data.EvolveStar}개가 되면 골드 {Data.EvolveGold:N0}으로 진화할 수 있어요. 이름이 바뀌고 능력 ×{Data.EvolveScale}, 궁극기 ×{Data.EvolveUltMul}.", 40, 1290, 620, 104);
            else if (save.GearOpen) Coach("gear", "전용 장비", "무대 양옆이 동료마다 자기만의 무기와 장신구 칸이에요. 무기를 만들면 고유 궁극기가 열려요. 장신구는 체력, 방어와 특수 효과를 올려요.\n조각으로 별을 올리고(★5까지), 골드로 +10까지 강화해요.", 50, 1100, 980, 260);
        }

        /// <summary>궁극기 칸: 이름·연결 종류, 1·2·3연결마다 ×배율(한 명 피해) 범위. choose면 고유 궁극기로 바꾸는 단추도.</summary>
        void UltCard(RectTransform s, Companion c, float y, bool choose)
        {
            var u = Box(s, 40, y, 1000, 340, Hex("#e8c06a")); Round(u); Round(Box(u, 4, 4, 992, 332, Hex("#fff3d6")));
            var ul = c.UltChoice; bool sig = ul == c.Def.Ultimate;
            Text(u, $"궁극기 · {ul.Name}  <size=26><color=#c98a2a>{Data.ChainName(c.Def.Ultimate.Chain)}</color></size>", 34, 18, 700, 60, 44, Gold, TextAlignmentOptions.Left, true);
            if (sig && ul.Stacks.Length == 3)
            {
                Text(u, ul.Desc, 34, 76, 930, 34, 24, Dim);
                Text(u, "고유 궁극기 · 연결 수마다 하는 일이 달라요", 34, 112, 930, 34, 24, Hex("#a8681a"));
                for (int i = 0; i < 3; i++) Text(u, $"{i + 1}연결  {ul.Stacks[i]}", 34, 160 + i * 56, 930, 52, 28, i == (int)c.Def.Ultimate.Chain ? Hex("#d77a00") : Ink);
                return;
            }
            Text(u, $"{ul.Desc}\n<color=#a8681a>{StyleHelp(c)}</color>", 34, 84, 940, 76, 25, Dim);
            Text(u, $"연결 보너스 · {Data.StyleName(Data.StyleOf(c.Def.Id).style)}\n<size=22>괄호: 한 명 피해(방어 전)</size>", 520, 14, 450, 70, 30, Hex("#a8681a"), TextAlignmentOptions.Right);
            for (int n = 1; n <= 3; n++)
            {
                bool hi = n == (int)c.Def.Ultimate.Chain + 1;
                Text(u, $"{n}연결  {UltText(c, ul, n)}", 34, 170 + (n - 1) * 52, choose ? 620 : 930, 50, 30, hi ? Hex("#c76f00") : Ink);
            }
            if (choose)
            {
                if (c.SignatureOpen) Btn(u, $"고유 궁극기로\n<size=20>{c.Def.Ultimate.Name}</size>", 690, 220, 280, 96, () => { c.Choose(c.Def.Ultimate.Id); Persist.Save(save, seen); Sfx("tap", .5f); Detail(c); }, Hex("#f0c070"), 28);
                else Text(u, $"고유 궁극기 '{c.Def.Ultimate.Name}'은(는)\n전용 무기를 만들면 열려요", 600, 230, 370, 80, 22, Dim, TextAlignmentOptions.Right);
            }
        }

        void DetailSkills(RectTransform s, Companion c)
        {
            // 작은 무대 머리: 성벽 줄만 보이게
            var st = Stage(s, 40, 262, 1000, 220, 190);
            var fr = Frames(c.Def.Id);
            if (fr != null) Pic(st, fr[0], 40, 8, 180, 213);
            OutlinedName(st, c.Name, 250, 30, 600, 80, 64, TextAlignmentOptions.Left);
            Round(Box(st, 250, 122, 400, 56, Hex("#d9a93a"))); Round(Box(st, 254, 126, 392, 48, Hex("#fff3c8")));
            var tt = Text(st, $"{c.Title} · Lv {c.Level}", 250, 122, 400, 56, 30, Hex("#7a4300"), TextAlignmentOptions.Center); tt.font = labelFont;

            UltCard(s, c, 512, true);
            Text(s, "액티브 하나를 궁극기로 골라요 · 버린 기술은 골드로 다시 배워요", 44, 866, 1000, 40, 26, Dim);
            float y = 916;
            foreach (var (lv, id) in c.Def.Learnset)
            {
                var k = Data.Skills[id];
                bool have = c.Skills.Contains(id), locked = lv > c.Level, asUlt = have && !k.Passive && c.UltChoice == k;
                var row = Box(s, 40, y, 1000, 150, asUlt ? Hex("#e0a63a") : have ? Hex("#9fc9e6") : Hex("#e3cf9f")); Round(row);
                Round(Box(row, 4, 4, 992, 142, asUlt ? Hex("#fff1cf") : have ? Hex("#e9f4fc") : Hex("#fffaf0")));
                Round(Box(row, 22, 24, 110, 100, Hex("#e3cf9f"))); Round(Box(row, 25, 27, 104, 94, Color.white));
                Text(row, $"<size=24>Lv</size>\n{lv}", 22, 24, 110, 100, 44, locked ? Dim : Gold, TextAlignmentOptions.Center, true);
                Text(row, $"{k.Name}  <size=24><color={(Data.IsTrait(id) ? "#c27a10" : "#8a7a5e")}>{Kind(k)}</color></size>", 156, 18, 600, 60, 42, locked ? Dim : Ink, TextAlignmentOptions.Left, true);
                Text(row, k.Passive ? k.Desc : $"{k.Desc} · {(int)c.Def.Ultimate.Chain + 1}연결 <color=#c27a10>{UltText(c, k, (int)c.Def.Ultimate.Chain + 1)}</color>", 156, 84, 820, 44, 25, Dim);
                if (have && !k.Passive && !asUlt) { var kid = id; Btn(row, "궁극기로", 790, 40, 186, 66, () => { c.Choose(kid); Persist.Save(save, seen); Sfx("tap", .5f); Detail(c); }, Hex("#ece0c4"), 28); }
                else if (!have && !locked) { var kid = id; long cost = Data.RelearnCost(lv); Btn(row, $"다시 배우기\n<size=20>{cost:N0}골드</size>", 770, 34, 206, 80, () => LibraryLearn(c, kid, cost), save.Gold >= cost ? Hex("#f0c070") : Hex("#ece0c4"), 24); }
                else Text(row, asUlt ? "궁극기로 씀" : have ? (k.Passive ? "항상 켜짐" : "") : $"Lv {lv}", 640, 46, 336, 56, 30, asUlt ? Hex("#d77a00") : have ? Green : Dim, TextAlignmentOptions.Right, true);
                y += 166;
            }
        }

        static readonly Color GearColor = Hex("#f3d9a4");
        static string Stars(int n, int max) => new string('★', n) + "<color=#c9dba6>" + new string('★', Math.Max(0, max - n)) + "</color>";
        static string GearLine(Companion c, GearSlot g)
        {
            int rk = c.GearRank[(int)g], pl = c.GearPlus[(int)g]; float st = Data.GearStat(Math.Max(1, rk), pl);
            return g == GearSlot.Weapon ? $"공격 +{st * 100:0}%\n{Data.ChainName(c.Def.Ultimate.Chain)}으로 쓰면 궁극기 +{Data.GearUltBonus(Math.Max(1, rk)) * 100:0}%"
                                        : $"체력 +{st * 100:0}%, 방어 +{st * 50:0}%\n{Data.GearEffectText(c.GearOf(g).Effect, rk)}";
        }

        /// <summary>One companion's own gear: what it does, how strong, strengthen with gold, where to get it.</summary>
        void GearView(Companion c, GearSlot g)
        {
            Persist.Save(save, seen);
            var s = NewScreen(); var gd = c.GearOf(g); int k = (int)g, rk = c.GearRank[k], pl = c.GearPlus[k];
            Text(s, g == GearSlot.Weapon ? "전용 무기" : "전용 장신구", 48, 50, 600, 80, 56, Gold, title: true);
            Text(s, $"{c.FullName}의 장비  <color=#c27a10>{save.Gold:N0}골드</color>", 48, 130, 984, 50, 30, Ink);
            Btn(s, "돌아가기", 780, 50, 250, 90, () => Detail(c), Hex("#ece0c4"), 34);
            var box = Box(s, 40, 200, 1000, 520, rk > 0 ? GearColor : Panel);
            Text(box, gd.Name + (pl > 0 ? $" +{pl}" : ""), 30, 24, 940, 70, 52, rk > 0 ? Ink : Dim, title: true);
            Text(box, $"\"{gd.Flavor}\"", 30, 100, 940, 44, 28, Dim);
            int have = save.ShardsOf(c), need = Save.ShardsNeeded(g, rk);
            Text(box, (rk > 0 ? $"<color=#c27a10>{Stars(rk, Data.GearMaxRank)}</color>   " : "아직 없어요   ") + (rk < Data.GearMaxRank ? $"장비 조각 {have}/{need}" : $"장비 조각 {have}"), 30, 160, 940, 50, 32, Ink);
            Text(box, GearLine(c, g), 30, 230, 940, 110, 32, rk > 0 ? Gold : Dim);
            if (rk < Data.GearMaxRank) Text(box, $"다음 별(★{rk + 1}): " + (g == GearSlot.Weapon ? $"궁극기 +{Data.GearUltBonus(rk + 1) * 100:0}%" + (rk == 0 ? $", 고유 궁극기 '{c.Def.Ultimate.Name}' 열림" : "") : Data.GearEffectText(gd.Effect, rk + 1)), 30, 350, 940, 50, 26, Dim);
            float fw = rk > 0 ? 455 : 940;
            if (rk < Data.GearMaxRank)
                Btn(box.transform, (rk == 0 ? "만들기" : "별 올리기") + $"  (조각 {need})", 30, 420, fw, 80, () =>
                {
                    if (!save.GearOpen) { Banner("전용 장비는 3장부터 열려요", 1.2f, false); return; }
                    if (g == GearSlot.Charm && c.GearRank[0] == 0) { Banner("무기를 먼저 만들어야 해요", 1.2f, false); return; }
                    bool first = c.GearRank[k] == 0;
                    if (!save.Forge(c, g)) { Banner($"장비 조각이 모자라요 ({save.ShardsOf(c)}/{Save.ShardsNeeded(g, c.GearRank[k])})", 1.2f, false); return; }
                    Persist.Save(save, seen); Sfx("win", .6f); GearView(c, g);
                    Banner(first && g == GearSlot.Weapon ? $"{gd.Name} 완성! 고유 궁극기 '{c.Def.Ultimate.Name}' 열림" : first ? $"{gd.Name} 완성!" : $"{gd.Name} ★{c.GearRank[k]}", 1.8f, true);
                }, save.CanForge(c, g) ? Hex("#f0c070") : Hex("#ece0c4"), 32);
            if (rk > 0)
            {
                bool max = pl >= Data.GearMaxPlus; long cost = save.StrengthenCost(pl);
                Btn(box.transform, max ? "최대 강화" : $"강화 +{pl + 1}  ({cost:N0}골드)", rk < Data.GearMaxRank ? 515 : 30, 420, rk < Data.GearMaxRank ? 455 : 940, 80, () =>
                {
                    if (save.Strengthen(c, g)) { Sfx("buff", .7f); GearView(c, g); Banner($"강화 성공! {gd.Name} +{c.GearPlus[k]}", 1f, false); }
                    else Banner(max ? "더 강화할 수 없어요" : "골드가 모자라요", 1f, false);
                }, !max && save.Gold >= cost ? Hex("#f0c070") : Hex("#ece0c4"), 32);
            }
            Text(s, "장비 조각 얻는 곳", 48, 760, 984, 50, 34, Dim, title: true);
            Text(s, $"보물 동굴 장비 굴 (하루 두 번)\n여관 장비 소환 (소환석 {Save.GearPullCost}개로 조각 {Save.GearPullShards}개)\n여관 상점 (매일 바뀌어요)\n\n전용 장비는 3장부터 열려요. 무기를 먼저 만들고, 그다음 장신구를 만들 수 있어요.", 48, 820, 984, 320, 32, Ink);
        }

        /// <summary>Rewards just got (cave, pull): a row each, with the companion's face or a coin.</summary>
        void Loot(List<(Companion c, string line)> got, string title, Action next)
        {
            var s = NewScreen();
            Text(s, title, 0, 140, 1080, 90, 64, Gold, TextAlignmentOptions.Center, true);
            float y = 300;
            for (int i = 0; i < got.Count; i++)
            {
                var (c, line) = got[i];
                var row = Box(s, 90, y, 900, 130, c != null ? GearColor : Panel);
                if (c != null) { var fr = Frames(c.Def.Id); if (fr != null) Pic(row, fr[0], 16, 8, 96, 114); }
                else if (line.Contains("물약")) PotionIcon(row, 30, 30, 1.3f);
                else { Dot(row, new Vector2(64, 65), 34, Hex("#c9931e")); Dot(row, new Vector2(64, 65), 25, Hex("#f2c14e")); }
                Text(row, line, 140, 0, 740, 130, 36, Ink, TextAlignmentOptions.Left, true);
                var g0 = row.gameObject.AddComponent<CanvasGroup>(); g0.alpha = 0; float at = Time.time + .3f + i * .22f;
                later.Add((at, () => { if (g0 == null) return; g0.alpha = 1; Sfx("buff", .5f); }));
                y += 150;
            }
            Btn(s, "확인", 290, 1660, 500, 130, next, Hex("#f2a83f"), 48);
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
                Box(s, 0, 0, 1080, 1920, Hex("#ebe3d0"));
                // 이 장면이 일어나는 곳의 그림 (스테이지의 전투 바탕), 위쪽에 넓게
                int at = 0; int.TryParse(key.Substring(key.IndexOf(':') + 1), out at);
                var bgT = Resources.Load<Texture2D>("Art/battle/fb" + Data.SceneOf(Math.Clamp(at, 0, Data.Stages.Length - 1)));
                if (bgT != null)
                {
                    bgT.filterMode = FilterMode.Point;
                    var bgI = Box(s, 0, 140, 1080, 1100, Color.white, "scenebg").GetComponent<Image>(); bgI.sprite = Sprite.Create(bgT, new Rect(0, 0, bgT.width, bgT.height), new Vector2(.5f, .5f));
                    Box(s, 0, 140, 1080, 1100, new Color(1f, .98f, .94f, .25f));
                    Box(s, 0, 1150, 1080, 90, new Color(.92f, .89f, .82f, .6f));
                }
                Dot(s, new Vector2(who == "king" ? 320 : 760, 1170), 150, new Color(0, 0, 0, .18f)).sizeDelta = new Vector2(300, 50);   // 발밑 그림자
                bool left = who == "king";
                Sprite sp = who == "king" ? kingSprite : Frames(who)?[0];
                if (sp != null) Pic(s, sp, left ? 60 : 500, 560, 520, 615, !left && who != "watcher" && who != "sprite" ? false : false);
                var box = Box(s, 40, 1240, 1000, 420, Panel); Dress(box, "btn_cream", .32f, 14);   // 다른 창과 같은 크림·금 테두리
                Text(box, Story.Speaker.TryGetValue(who, out var nm) ? nm : who, 40, 30, 900, 70, 48, who == "king" ? Red : Gold, title: true);
                Text(box, text, 40, 120, 920, 260, 40, Ink);
                Text(s, $"{i + 1} / {lines.Length}   화면을 누르면 다음", 40, 1680, 1000, 50, 28, Dim, TextAlignmentOptions.Center);
                var tap = s.gameObject.AddComponent<Button>(); s.GetComponent<Image>().raycastTarget = true;
                tap.onClick.AddListener(() => { i++; show(); });
                Btn(s, "건너뛰기", 800, 60, 240, 90, () => { i = lines.Length; show(); }, Hex("#ece0c4"), 32);
            }
            show();
        }

        // ================================================================== 합류 (흑백 → 컬러)
        void Join(Companion c, Action done)
        {
            var s = NewScreen();
            Box(s, 0, 0, 1080, 1920, Hex("#efe7d4"));
            var fr = Frames(c.Def.Id);
            Image gray = null, color = null;
            if (fr != null)
            {
                color = Pic(s, fr[0], 240, 420, 600, 708);
                gray = Pic(s, Gray(c.Def.Id), 240, 420, 600, 708);
                color.color = new Color(1, 1, 1, 0);
            }
            var title = Text(s, $"{c.FullName} 합류!", 40, 1200, 1000, 110, 80, Gold, TextAlignmentOptions.Center, true);
            var sub = Text(s, "", 0, 1320, 1080, 60, 34, Ink, TextAlignmentOptions.Center);   // 종족·직업·궁극기 설명은 상세에서 (합류 화면은 이름만)
            title.alpha = 0; sub.alpha = 0;
            joinAnim = (Time.time, gray, color, title, sub);
            var tap = s.gameObject.AddComponent<Button>(); s.GetComponent<Image>().raycastTarget = true;
            tap.onClick.AddListener(() => { if (Time.time - joinAnim.t0 > 1.2f) { joinAnim = default; done(); } });
            int slot = save.Party.IndexOf(save.Roster.IndexOf(c));
            if (slot >= 0) Text(s, $"파티 {(slot < 2 ? "앞줄" : "뒷줄")}에 바로 들어갔어요", 0, 1340, 1080, 50, 30, Green, TextAlignmentOptions.Center);
            else
            {
                Text(s, "파티가 꽉 찼어요. 편성에서 바꿔 넣을 수 있어요", 0, 1340, 1080, 50, 30, Dim, TextAlignmentOptions.Center);
                Btn(s, "지금 편성하기", 290, 1410, 500, 110, () => { joinAnim = default; afterLearn = () => { dungeon = -1; tower = -1; current = Math.Min(save.Stage, Data.Stages.Length - 1); ShowFormation(); }; done(); }, Hex("#a9c3ea"), 40);
            }
            Text(s, "화면을 누르면 계속", 0, 1700, 1080, 50, 28, Dim, TextAlignmentOptions.Center);
            later.Add((Time.time + 0.9f, () => { if (joinAnim.color != null) Spark(new Vector2(540, -770), Gold, 40, 420, 14, .9f); }));
        }
        (float t0, Image gray, Image color, TextMeshProUGUI title, TextMeshProUGUI sub) joinAnim;

        Sprite Gray(string id)
        {
            var t = Resources.Load<Texture2D>("Art/units/" + id + "_gray");   // units.py가 만든 흑백 시트
            if (t == null) return Frames(id)?[0];
            t.filterMode = FilterMode.Point;
            return Sprite.Create(t, new Rect(0, 0, t.width / 5, t.height), new Vector2(.5f, 0), 16);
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

        sealed class UnitView { public RectTransform Rt; public RectTransform Hp, Shield; public TextMeshProUGUI Status, Name; public Image Body; public float Flash; public Sprite[] F; public float AtkUntil, HitUntil, Seed, DeadAt = -1; public Vector2 Pos, Target, Home; public bool Walking; public CanvasGroup G; public RectTransform BodyRt; public float FlipX = 1, Punch, KnockAmt = 12; public Vector2 KnockDir = Vector2.up, AimDir = Vector2.up; public float Face = 1; public float AtkAt = -9, AtkK = 1; public bool AtkRanged; public Image Ring; }
        sealed class Pop { public RectTransform Rt; public float Age, Life, Stop = 99f, Grow = 1; public Vector2 From, Vel; public CanvasGroup G; public Sprite[] Frames; public float Fps; public Image Img; }   // Grow: 처음 크기 배율 → 0.15초 만에 1로   // Stop: 이 시간 뒤엔 멈춤

        void StartBattle()
        {
            previewWave = 0;
            battle = new Battle(save, seed++, current, dungeon >= 0 ? Data.DungeonAt(dungeon, save.Stage) : tower >= 0 ? Data.TowerFloor(tower) : null);
            views.Clear(); pops.Clear(); shownWave = -1; acc = 0;
            int theme = dungeon >= 0 ? 4 : tower >= 0 ? Data.TowerScene(tower) : Data.SceneOf(current);   // 0 왕도, 1 대장간 거리, 2 엘프의 숲, 3 얼어붙은 성수, 4 보물 동굴
            var s = NewScreen(false); s.GetComponent<Image>().color = SceneSky[theme];
            Text(s, battle.Stage.name, 40, 30, 760, 60, 44, Gold, title: true);
            waveText = Text(s, $"웨이브 1 / {battle.Stage.waves.Length}", 40, 88, 500, 44, 36, Ink);
            timeText = Text(s, $"남은 시간 {Battle.TimeLimit:0}초", 640, 36, 400, 56, 40, Ink, TextAlignmentOptions.Right, true);   // 첫 안내가 뜨기 전에도 보이게
            // 시너지 아이콘
            var syn = battle.Syn; float sx = 40;
            for (int k = 0; k < Synergies.All.Length; k++)
                if (syn.On(k)) { var b = Round(Box(s, sx, 136, 200, 60, Hex("#fff3d6"))); Text(b, $"{Synergies.All[k].name} {syn.Count(Synergies.All[k].tag)}", 0, 0, 200, 60, 34, Hex("#8a5208"), TextAlignmentOptions.Center, true); sx += 210; }
            if (syn.Truce) { var b = Round(Box(s, sx, 136, 170, 60, Hex("#e3ecfa"))); Text(b, "휴전", 0, 0, 170, 60, 34, Hex("#3f6fb5"), TextAlignmentOptions.Center, true); }

            stage = Box(s, 0, 210, 1080, StageH, SceneGround[theme], "stage");   // 예전 980 → 1200: 버튼 아래 빈 곳만큼 무대를 키움
            stage.gameObject.AddComponent<RectMask2D>();   // 풀포기·나무가 무대 밖(블록 줄)으로 넘치지 않게
            // 배경: 먼 기둥 실루엣(느리게)과 바닥 돌(빠르게). 웨이브 사이에 왼쪽으로 흘러 '앞으로 나아가는' 느낌
            far = Box(stage, 0, 0, 1080, StageH, new Color(0, 0, 0, 0), "far"); near = Box(stage, 0, 0, 1080, StageH, new Color(0, 0, 0, 0), "ground");
            var ground = Resources.Load<Texture2D>("Art/battle/fb" + theme);   // PixelLab 전투 바탕 (400×364)
            if (ground != null)
            {
                ground.filterMode = FilterMode.Point;
                float gw = StageH * ground.width / ground.height;   // 그림 비율을 지키려고 높이에 맞추고 양옆을 조금 잘라냄 (늘어나 보이지 않게)
                var gb = Box(stage, (1080 - gw) / 2, 0, gw, StageH, Color.white, "groundart"); gb.SetSiblingIndex(0);
                var gi = gb.GetComponent<Image>(); gi.sprite = Sprite.Create(ground, new Rect(0, 0, ground.width, ground.height), new Vector2(.5f, .5f));
            }
            else BuildScene(theme);
            // 판 칸은 전투 중에는 그리지 않음 (편성 화면에서만 보임)
            scroll = 0; advanceUntil = 0;
            foreach (var a in battle.Allies) views[a] = MakeUnit(a);
            fxRoot = Box(s, 0, 0, 1080, 1920, new Color(0, 0, 0, 0), "fx");

            // 블록 줄 9칸 + 마왕 칸
            barRoot = Box(s, 20, 1260 + StageGrow, 920, 170, Panel, "bar");
            var king = Box(s, 948, 1250 + StageGrow, 116, 190, Hex("#f6d6d0"), "king");
            var kingFace = Box(king, 8, 8, 100, 118, Color.white);
            if (kingSprite) { var img = kingFace.GetComponent<Image>(); img.sprite = kingSprite; img.preserveAspect = true; }
            var fill = Box(king, 0, 0, 116, 190, new Color(.66f, .14f, .22f, .55f), "fill").GetComponent<Image>();
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Vertical; fill.fillOrigin = 0; kingFill = fill;
            kingLabel = Text(king, "", 0, 128, 116, 60, 38, Ink, TextAlignmentOptions.Center, true);
            var kb = king.gameObject.AddComponent<Button>(); king.GetComponent<Image>().raycastTarget = true;
            kb.onClick.AddListener(() => { if (battle != null && battle.UseKing()) Drain(); });

            if (promo) auto = true; else if (!save.AutoUnlocked) auto = false;
            autoBtn = Btn(s, "자동 끔", 40, 1480 + StageGrow, 300, 110, () =>
            {
                if (!save.AutoUnlocked) { Banner("2-3을 깨면 자동 전투가 열려요", 1.2f, false); return; }
                auto = !auto; Label(autoBtn, auto ? "자동 켬" : "자동 끔");
            }, save.AutoUnlocked ? (Color?)null : Hex("#e6e0d2"));
            speedBtn = Btn(s, "×1", 370, 1480 + StageGrow, 200, 110, () => { speed = speed == 1 ? 2 : 1; Label(speedBtn, speed == 1 ? "×1" : "×2"); });
            Btn(s, L.En ? "Retreat" : "그만두기", 760, 1480 + StageGrow, 280, 110, ShowMap, Hex("#ece0c4"));   // 영어: 같은 한국어라도 전투에서는 Retreat
            Label(autoBtn, !save.AutoUnlocked && !promo ? "자동 (잠김)" : auto ? "자동 켬" : "자동 끔"); Label(speedBtn, speed == 1 ? "×1" : "×2");
        }

        // ---- 전투 배경: 장마다 다른 무대
        static readonly Color[] SceneSky = { Hex("#e9eef6"), Hex("#f2e2cf"), Hex("#e3efd2"), Hex("#eef4fa"), Hex("#e6e0d6"), Hex("#e4ecf4"), Hex("#e8e2f0"), Hex("#dceaff"), Hex("#f4f0ff"), Hex("#ece8f4"), Hex("#e8eef8") };
        static readonly Color[] SceneGround = { Hex("#9fd07a"), Hex("#d8bc90"), Hex("#8fc468"), Hex("#f4f8fc"), Hex("#bcae9a"), Hex("#b4c48c"), Hex("#8fa684"), Hex("#cfe0f6"), Hex("#ece6d8"), Hex("#c8c0d8"), Hex("#c4cce0") };

        void BuildScene(int theme)
        {
            // 가운데 길 (움직이지 않음)
            Color[] path = { Hex("#e6d6a8"), Hex("#b89470"), Hex("#d5c08c"), Hex("#cfe4f2"), Hex("#a8987f"), Hex("#c8c0ae"), Hex("#a89cb8"), Hex("#f3dc8a"), Hex("#faf6ec"), Hex("#d8d0e4"), Hex("#d4dcec") }, edge = { Hex("#cdb57c"), Hex("#8a6a4a"), Hex("#a9c97a"), Hex("#a8cce4"), Hex("#8e806a"), Hex("#9c9484"), Hex("#7e6e98"), Hex("#d8b450"), Hex("#d8c890"), Hex("#a898c0"), Hex("#a0acc8") };
            var road = Box(stage, 380, 0, 320, 980, path[theme]); road.SetSiblingIndex(0);
            Box(stage, 370, 0, 12, 980, edge[theme]); Box(stage, 698, 0, 12, 980, edge[theme]);
            far.SetAsLastSibling(); near.SetAsLastSibling();
            // 길가 (천천히 흐름)
            for (int i = 0; i < 6; i++)
            {
                bool l = i % 2 == 0; float ly = i * 200, ry = i * 200 + 100;
                switch (theme)
                {
                    case 0: if (l) { House(far, 6, ly, Hex("#d9534a")); Tree(far, 990, ry); } else { Tree(far, 10, ly); House(far, 970, ry, Hex("#4f86c6")); } break;
                    case 1: if (l) { House(far, 6, ly, Hex("#5a4038"), true); Forge(far, 960, ry); } else { Forge(far, 10, ly); House(far, 970, ry, Hex("#6a4a3a"), true); } break;
                    case 2: BigTree(far, -30, ly); BigTree(far, 960, ry); if (l) { Pillar(far, 120, ly + 120); MossRock(far, 900, ly + 40); } else { MossRock(far, 110, ly + 30); Pillar(far, 905, ly + 130); } break;
                    case 3: SnowPine(far, -10, ly); SnowPine(far, 970, ry); if (l) IceRock(far, 120, ly + 120); else IceRock(far, 900, ly + 120); break;
                    case 5: Rampart(far, 0, ly, true); Rampart(far, 960, ry, false); if (l) Banner2(far, 150, ly + 40, Hex("#3f6fb5")); else Banner2(far, 900, ly + 40, Hex("#d9534a")); break;
                    case 6: DuskTree(far, -30, ly); DuskTree(far, 960, ry); if (l) RuinPillar(far, 130, ly + 100); else RuinPillar(far, 905, ly + 110); break;
                    case 7: CloudPuff(far, -40, ly + 20); CloudPuff(far, 930, ry + 10); if (l) Banner2(far, 150, ly + 60, Hex("#f2c14e")); break;
                    case 8: MarblePillar(far, 10, ly); MarblePillar(far, 990, ry); if (l) Banner2(far, 150, ly + 50, Hex("#f2c14e")); else Banner2(far, 900, ly + 50, Hex("#7fb0e8")); break;
                    default: CaveWall(far, 0, ly, true); CaveWall(far, 980, ry, false); if (l) Crystal(far, 130, ly + 110, Hex("#b48cff")); else Crystal(far, 910, ly + 110, Hex("#7fd0ff")); break;
                }
            }
            // 바닥 잔무늬 (빨리 흐름)
            for (int i = 0; i < 56; i++)
            {
                float gx = 110 + (i * 197) % 860, gy = (i * 71) % 1080; bool onPath = gx > 390 && gx < 680;
                switch (theme)
                {
                    case 0:
                        if (onPath) Box(near, gx, gy, 22, 12, Hex("#d8c38c"));
                        else if (i % 5 == 0) Box(near, gx, gy, 10, 10, i % 2 == 0 ? Hex("#fff3a8") : Hex("#ffc6d9"));
                        else Tuft(gx, gy, Hex("#7fb85a"), Hex("#8cc864"));
                        break;
                    case 1:
                        if (onPath) Box(near, gx, gy, 20, 12, Hex("#a8825e"));
                        else if (i % 3 == 0) { Box(near, gx, gy, 8, 8, Hex("#ff9a3a")); Box(near, gx + 2, gy - 6, 4, 4, Hex("#ffd070")); }   // 불티
                        else if (i % 3 == 1) Box(near, gx, gy, 18, 8, Hex("#6a5446"));                                                           // 그을음
                        else Box(near, gx, gy, 12, 6, Hex("#c9a070"));
                        break;
                    case 2:
                        if (onPath) { if (i % 3 == 0) Box(near, gx, gy, 14, 8, Hex("#c3ab74")); else if (i % 3 == 1) Box(near, gx, gy, 10, 8, Hex("#d98f45")); break; }
                        if (i % 6 == 0) { Box(near, gx + 4, gy + 8, 8, 12, Hex("#f4ead6")); Box(near, gx, gy, 16, 10, Hex("#d9483c")); Box(near, gx + 4, gy + 2, 3, 3, Color.white); }
                        else if (i % 6 == 1) Box(near, gx, gy, 6, 6, Hex("#fff59a"));
                        else if (i % 6 == 2) { Box(near, gx, gy + 6, 26, 6, Hex("#5fa548")); Box(near, gx + 6, gy, 14, 6, Hex("#6fb855")); }
                        else Tuft(gx, gy, Hex("#6fae4c"), Hex("#7fbe58"));
                        break;
                    case 3:
                        if (onPath) Box(near, gx, gy, 24, 6, Hex("#e8f4fc"));                                                                   // 얼음 결
                        else if (i % 3 == 0) { Box(near, gx, gy, 6, 6, Color.white); Box(near, gx - 4, gy + 2, 14, 2, Color.white); Box(near, gx + 2, gy - 4, 2, 14, Color.white); }   // 눈송이
                        else Box(near, gx, gy, 16, 8, Hex("#dce8f2"));
                        break;
                    case 5:
                        if (onPath) { Box(near, gx, gy, 30, 14, Hex("#b8ae9a")); Box(near, gx + 32, gy, 26, 14, Hex("#d4cbb8")); }   // 포석
                        else if (i % 4 == 0) Box(near, gx, gy, 16, 10, Hex("#9c9484"));                                                 // 돌무더기
                        else Tuft(gx, gy, Hex("#8ea866"), Hex("#9cb874"));
                        break;
                    case 6:
                        if (onPath) Box(near, gx, gy, 18, 8, Hex("#8e82a6"));
                        else if (i % 5 == 0) { Box(near, gx + 4, gy + 8, 6, 10, Hex("#efe6f8")); Box(near, gx, gy, 14, 9, Hex("#b48cff")); }   // 빛나는 버섯
                        else if (i % 5 == 1) Box(near, gx, gy, 6, 6, Hex("#d8c8ff"));                                                  // 반딧불
                        else Tuft(gx, gy, Hex("#5e7a5a"), Hex("#6e8a66"));
                        break;
                    case 7:
                        if (onPath) { Box(near, gx, gy, 40, 8, Hex("#e8c870")); }                                                       // 금빛 계단 결
                        else if (i % 3 == 0) { Box(near, gx, gy, 30, 12, Color.white); Box(near, gx + 8, gy - 8, 18, 10, Color.white); }   // 작은 구름
                        else if (i % 3 == 1) Box(near, gx, gy, 6, 6, Hex("#fff3a8"));                                                 // 반짝임
                        break;
                    case 8:
                        if (onPath) { Box(near, gx, gy, 44, 22, Hex("#f4efe2")); Box(near, gx, gy + 22, 44, 3, Hex("#d8cfb8")); }      // 대리석 판
                        else if (i % 4 == 0) { Box(near, gx, gy, 10, 10, Hex("#f2c14e")); }                                          // 금 장식
                        else if (i % 4 == 1) Box(near, gx, gy, 24, 10, Hex("#dce8f6"));
                        break;
                    default:
                        if (onPath) Box(near, gx, gy, 14, 10, Hex("#8e806a"));
                        else if (i % 4 == 0) Box(near, gx, gy, 8, 8, i % 8 == 0 ? Hex("#c9a8ff") : Hex("#9fe0ff"));                            // 빛나는 가루
                        else Box(near, gx, gy, 18, 10, Hex("#a39682"));
                        break;
                }
            }
            if (theme == 0)   // 축제 깃발 줄
                for (int b = 0; b < 2; b++)
                {
                    float by = 260 + b * 540; Box(near, 110, by, 860, 3, Hex("#8a6038"));
                    for (int k = 0; k < 14; k++) { var c0 = Hex(new[] { "#e2504a", "#f2c14e", "#4f9de0", "#6cc070" }[k % 4]); Box(near, 130 + k * 60, by + 3, 18, 14, c0); Box(near, 134 + k * 60, by + 17, 10, 8, c0); }
                }
        }

        void Tuft(float x, float y, Color a, Color b) { Box(near, x, y, 6, 14, a); Box(near, x + 8, y - 4, 6, 18, b); Box(near, x + 16, y + 2, 6, 12, a); }

        /// <summary>A little house: walls, a stepped roof, a door, windows. Burnt: sooty walls, dark windows.</summary>
        void House(Transform parent, float x, float y, Color roof, bool burnt = false)
        {
            Box(parent, x + 8, y + 60, 90, 74, burnt ? Hex("#a89484") : Hex("#f6ecd6"));
            Box(parent, x, y + 48, 106, 16, roof); Box(parent, x + 12, y + 34, 82, 16, roof); Box(parent, x + 26, y + 20, 54, 16, roof); Box(parent, x + 40, y + 8, 26, 14, roof);
            Box(parent, x + 42, y + 96, 22, 38, Hex("#6b4a2b"));
            Color w = burnt ? Hex("#3a2a24") : Hex("#9fd3f0");
            Box(parent, x + 16, y + 76, 18, 16, w); Box(parent, x + 72, y + 76, 18, 16, w);
            if (burnt) { Box(parent, x + 18, y + 62, 30, 10, Hex("#5a4a40")); Box(parent, x + 70, y + 40, 10, 10, Hex("#ff9a3a")); }   // 그을음, 남은 불씨
        }
        /// <summary>A smithy's forge: stone hearth with fire, an anvil in front.</summary>
        void Forge(Transform parent, float x, float y)
        {
            Box(parent, x, y + 40, 100, 90, Hex("#8a8078")); Box(parent, x + 20, y + 70, 60, 40, Hex("#3a2a24"));
            Box(parent, x + 30, y + 84, 40, 26, Hex("#f08a2a")); Box(parent, x + 40, y + 90, 20, 16, Hex("#ffe070"));
            Box(parent, x + 36, y, 28, 40, Hex("#7a706a"));                                       // 굴뚝
            Box(parent, x + 10, y + 136, 50, 14, Hex("#4f5a6b")); Box(parent, x + 24, y + 150, 22, 12, Hex("#3a4250"));   // 모루
        }
        /// <summary>A pine with snow on its layers.</summary>
        void SnowPine(Transform parent, float x, float y)
        {
            Box(parent, x + 52, y + 140, 22, 40, Hex("#6b4a2b"));
            Box(parent, x + 10, y + 100, 106, 44, Hex("#2f6a4a")); Box(parent, x + 24, y + 56, 78, 50, Hex("#3a7a56")); Box(parent, x + 40, y + 16, 46, 46, Hex("#4a8a64"));
            Box(parent, x + 10, y + 100, 106, 10, Color.white); Box(parent, x + 24, y + 56, 78, 10, Color.white); Box(parent, x + 40, y + 16, 46, 10, Color.white);
        }
        /// <summary>A pale blue ice rock.</summary>
        void IceRock(Transform parent, float x, float y)
        {
            Box(parent, x, y + 20, 70, 40, Hex("#a8d0ea")); Box(parent, x + 12, y + 4, 40, 24, Hex("#cbe6f6")); Box(parent, x + 18, y + 8, 10, 10, Color.white);
        }
        /// <summary>The cave's rough side wall.</summary>
        void CaveWall(Transform parent, float x, float y, bool left)
        {
            for (int k = 0; k < 4; k++) Box(parent, left ? x : x - k * 12, y + k * 50, 100 + (k % 2) * 24, 54, k % 2 == 0 ? Hex("#8e8272") : Hex("#9e927f"));
        }
        /// <summary>A glowing crystal cluster.</summary>
        void Crystal(Transform parent, float x, float y, Color c)
        {
            Box(parent, x, y + 20, 14, 40, c); Box(parent, x + 16, y, 16, 60, c); Box(parent, x + 34, y + 26, 12, 34, c); Box(parent, x + 20, y + 6, 6, 20, Color.white);
        }

        /// <summary>A big forest tree at the edge: dark trunk, two layers of canopy.</summary>
        void BigTree(Transform parent, float x, float y)
        {
            Box(parent, x + 52, y + 120, 28, 70, Hex("#6b4a2b"));
            Box(parent, x, y + 50, 130, 90, Hex("#3f8a3a")); Box(parent, x + 14, y + 18, 104, 60, Hex("#4e9e44")); Box(parent, x + 34, y, 64, 34, Hex("#62b452"));
            Box(parent, x + 20, y + 70, 14, 10, Hex("#2f7030")); Box(parent, x + 90, y + 96, 14, 10, Hex("#2f7030"));
        }
        /// <summary>A mossy boulder.</summary>
        void MossRock(Transform parent, float x, float y)
        {
            Box(parent, x, y + 20, 70, 40, Hex("#9aa39a")); Box(parent, x + 10, y + 6, 46, 22, Hex("#aeb6ad")); Box(parent, x + 6, y + 14, 40, 10, Hex("#6fae4c"));
        }
        /// <summary>A broken stone pillar with vines (old ruins in the woods).</summary>
        /// <summary>국경 요새의 성벽 조각: 돌 블록과 성가퀴.</summary>
        void Rampart(Transform parent, float x, float y, bool left)
        {
            float w = 130; float x0 = left ? x - 10 : x - 40;
            Box(parent, x0, y + 40, w, 160, Hex("#b8b0a0"));
            for (int k = 0; k < 4; k++) Box(parent, x0 + 4 + (k % 2) * 30, y + 52 + k * 36, 56, 28, k % 2 == 0 ? Hex("#a8a090") : Hex("#c8c0b0"));
            for (int k = 0; k < 3; k++) Box(parent, x0 + k * 46, y + 18, 30, 26, Hex("#b8b0a0"));                                // 성가퀴
            Box(parent, x0, y + 196, w, 8, Hex("#8e8676"));
        }
        /// <summary>왕국 깃발 (깃대 + 긴 깃발).</summary>
        void Banner2(Transform parent, float x, float y, Color c)
        {
            Box(parent, x, y, 6, 120, Hex("#6b4a2b")); Box(parent, x + 6, y + 6, 40, 60, c); Box(parent, x + 6, y + 66, 20, 14, c); Box(parent, x + 18, y + 24, 14, 14, Hex("#e0b84a"));
        }
        /// <summary>그림자 숲의 나무: 보랏빛 잎, 검은 줄기.</summary>
        void DuskTree(Transform parent, float x, float y)
        {
            Box(parent, x + 56, y + 110, 30, 110, Hex("#4a3a4a"));
            Dot(parent, new Vector2(x + 70, y + 90), 70, Hex("#6a5a8a")); Dot(parent, new Vector2(x + 40, y + 120), 46, Hex("#7a6a9a")); Dot(parent, new Vector2(x + 100, y + 118), 44, Hex("#5e4e7e"));
            Dot(parent, new Vector2(x + 60, y + 70), 8, Hex("#d8c8ff"));
        }
        /// <summary>부서진 마왕성 기둥.</summary>
        void RuinPillar(Transform parent, float x, float y)
        {
            Box(parent, x, y + 30, 40, 80, Hex("#8a7e98")); Box(parent, x - 6, y + 106, 52, 12, Hex("#766a86")); Box(parent, x + 4, y + 14, 18, 18, Hex("#8a7e98")); Box(parent, x + 24, y + 22, 12, 10, Hex("#8a7e98"));
            Box(parent, x + 12, y + 50, 6, 30, Hex("#b48cff"));
        }
        /// <summary>구름 계단 옆의 커다란 구름.</summary>
        void CloudPuff(Transform parent, float x, float y)
        {
            Dot(parent, new Vector2(x + 60, y + 120), 60, Color.white); Dot(parent, new Vector2(x + 110, y + 100), 48, Color.white); Dot(parent, new Vector2(x + 30, y + 150), 40, Hex("#eef4fc"));
            Dot(parent, new Vector2(x + 90, y + 160), 44, Hex("#eef4fc"));
        }
        /// <summary>하늘 섬 신전의 대리석 기둥.</summary>
        void MarblePillar(Transform parent, float x, float y)
        {
            Box(parent, x + 10, y + 20, 60, 180, Hex("#f4efe2")); Box(parent, x, y + 8, 80, 16, Hex("#e0d6c0")); Box(parent, x, y + 196, 80, 16, Hex("#e0d6c0"));
            for (int k = 0; k < 3; k++) Box(parent, x + 20 + k * 16, y + 28, 4, 164, Hex("#e0d8c4"));
            Box(parent, x + 4, y, 72, 8, Hex("#f2c14e"));
        }
        void Pillar(Transform parent, float x, float y)
        {
            Box(parent, x, y + 10, 40, 90, Hex("#c9c3b4")); Box(parent, x - 6, y + 96, 52, 12, Hex("#b3ac9c")); Box(parent, x + 4, y, 22, 14, Hex("#c9c3b4"));
            Box(parent, x + 8, y + 20, 6, 60, Hex("#5fa548")); Box(parent, x + 24, y + 40, 6, 40, Hex("#5fa548"));
        }
        /// <summary>A pixel tree at the roadside: trunk and three blobs of leaves.</summary>
        void Tree(Transform parent, float x, float y)
        {
            Box(parent, x + 30, y + 110, 20, 50, Hex("#8a6038"));
            Box(parent, x, y + 40, 80, 80, Hex("#4f9a3c")); Box(parent, x + 10, y + 10, 60, 50, Hex("#62b04a")); Box(parent, x + 22, y, 36, 24, Hex("#78c45c"));
        }

        /// <summary>Map symbols: a little round tree, a mountain (snow-capped or not), a compass rose.</summary>
        void MapTree(Transform p, float x, float y, Color c) { Box(p, x + 12, y + 26, 6, 12, Hex("#7a5a3a")); Dot(p, new Vector2(x + 15, y + 14), 16, c); }
        void MapMountain(Transform p, float x, float y, bool snow)
        {
            var c = snow ? Hex("#9aa8b8") : Hex("#a89070");
            for (int k = 0; k < 5; k++) Box(p, x + k * 9, y + 40 - k * 9, 90 - k * 18, 10, c);
            if (snow) { Box(p, x + 27, y + 4, 36, 10, Color.white); Box(p, x + 36, y - 5, 18, 10, Color.white); }
        }
        void Compass(Transform p, Vector2 c)
        {
            Dot(p, c, 46, Hex("#e6cf9c")); Dot(p, c, 40, Hex("#f8ecc8"));
            Box(p, c.x - 3, c.y - 38, 6, 76, Hex("#8a6a2a")); Box(p, c.x - 38, c.y - 3, 76, 6, Hex("#8a6a2a"));
            Box(p, c.x - 6, c.y - 38, 12, 30, Hex("#c8423a"));
            Text(p, "N", c.x - 20, c.y - 78, 40, 36, 26, Hex("#8a6a2a"), TextAlignmentOptions.Center, true);
        }

        static Sprite circle;
        /// <summary>A filled circle (map markers): a small round sprite made once.</summary>
        RectTransform Dot(Transform parent, Vector2 centre, float r, Color c)
        {
            if (circle == null)
            {
                const int N = 64; var t = new Texture2D(N, N); var px = new Color[N * N];
                for (int yy = 0; yy < N; yy++) for (int xx = 0; xx < N; xx++) { float dx = xx - N / 2f + .5f, dy = yy - N / 2f + .5f; px[yy * N + xx] = new Color(1, 1, 1, Mathf.Clamp01(N / 2f - Mathf.Sqrt(dx * dx + dy * dy))); }
                t.SetPixels(px); t.Apply(); circle = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(.5f, .5f));
            }
            var b = Box(parent, centre.x - r, centre.y - r, r * 2, r * 2, c, "dot"); b.GetComponent<Image>().sprite = circle; return b;
        }

        static void Label(Button b, string s) => b.GetComponentInChildren<TextMeshProUGUI>().text = L.T(s);

        /// <summary>판 칸 → 무대 위 자리 (유닛 상자 왼쪽 위). 5열 × 6줄, 위 3줄이 적, 아래 3줄이 우리.</summary>
        const float StageH = 1200, StageGrow = StageH - 980;
        static Vector2 CellPos(int x, int y) => new Vector2(132 + x * 164, 24 + y * 196);   // 줄 간격 158 → 196 (무대가 커진 만큼)   // 가운데로 좁힘: 양옆 130은 바탕 꾸밈 띠 (캐릭터가 벽·지붕 위에 서지 않게)
        Vector2 SlotPos(Fighter f) => Battle.FreeMove && f.LX != -99 ? new Vector2(132 + f.PX * 164, 24 + f.PY * 196) : CellPos(f.X, f.Y);   // 자유 이동이면 실제 위치
        Vector2 Engage(Fighter f) => SlotPos(f);
        /// <summary>보이는 위치만 칸에서 풀어 줌: 칸 안에서 사람마다 다른 자리(칸을 옮기면 새로), 근접은 싸울 때 적 쪽으로 붙음. 규칙(칸·사거리)은 그대로</summary>
        Vector2 Loose(Fighter f, UnitView v)
        {
            if (Battle.FreeMove) return Vector2.zero;   // 이미 자유롭게 섬
            float h1 = Mathf.Repeat(Mathf.Sin(f.X * 12.9898f + f.Y * 78.233f + v.Seed * 437.58f) * 43758.55f, 1), h2 = Mathf.Repeat(Mathf.Sin(f.X * 39.346f + f.Y * 11.135f + v.Seed * 91.71f) * 24634.63f, 1);
            var off = new Vector2((h1 - .5f) * 70, (h2 - .5f) * 56);
            if (f.Alive && !f.Def.Ranged && f.Aim != null && f.Aim.Alive && Math.Max(Math.Abs(f.Aim.X - f.X), Math.Abs(f.Aim.Y - f.Y)) <= f.Range)
            {
                var d = CellPos(f.Aim.X, f.Aim.Y) - CellPos(f.X, f.Y);
                if (d.sqrMagnitude > 1) off += d.normalized * 46;   // 맞붙은 적 쪽으로 한 발
            }
            return off;
        }

        UnitView MakeUnit(Fighter f)
        {
            var p = SlotPos(f);
            var rt = Box(stage, p.x, p.y, 160, 170, new Color(0, 0, 0, 0), f.Def.Name);
            var shadow = Box(rt, 20, 150, 120, 18, new Color(0, 0, 0, .35f));
            var fr = Frames(f.Def.Id);
            bool boss = f.Def.Id is "golem" or "ogre" or "stormgolem" or "darkknight" or "riftbeast" || f.Def.Id.StartsWith("boss");
            RectTransform body;
            if (fr != null)
            {
                float w = boss ? 198 : 158, h = boss ? 234 : 187;   // 예전보다 1.2배   // 칸 66×78의 2배 (큰 적·보스 2.5배)
                body = Pic(rt, fr[0], 80 - w / 2, 150 - h, w, h, f.Side == 1).rectTransform;
            }
            else
            {
                body = Box(rt, 20, 30, 120, 120, f.Side == 0 ? JobColor(f.Def.Job) : Hex("#7a3a3a"));
                Text(body, f.Def.Name.Substring(0, 1), 0, 0, 120, 120, 64, new Color(1, 1, 1, .85f), TextAlignmentOptions.Center, true);
            }
            if (f.Side == 0 && f.UltMul > 1) { var aura = Dot(rt, new Vector2(80, 152), 70, new Color(1f, .8f, .3f, .45f)); aura.sizeDelta = new Vector2(150, 40); aura.anchoredPosition = new Vector2(5, -132); aura.SetSiblingIndex(1); }   // 진화한 동료: 발밑 금빛
            body.pivot = new Vector2(.5f, 0); body.anchoredPosition = new Vector2(80, -150);   // 발밑 기준 (찌그러짐이 발에서)
            var ring = Dot(rt, new Vector2(80, 152), 70, new Color(0, 0, 0, 0)); ring.sizeDelta = new Vector2(170, 44); ring.anchoredPosition = new Vector2(-5, -130); ring.SetSiblingIndex(1);   // 공격할 때 발밑에 켜지는 고리 (누가 때리는지)
            var name = Text(rt, f.Name, -40, boss ? -56 : -14, 240, 30, 24, Ink, TextAlignmentOptions.Center); name.gameObject.SetActive(false);   // 전투 중 이름은 숨김 (사용자 요청)
            Box(rt, 10, 158, 140, 12, Hex("#6a6272"));
            var hp = Box(rt, 10, 158, 140, 12, f.Side == 0 ? Green : Red);
            var sh = Box(rt, 10, 152, 0, 6, Blue);
            var status = Text(rt, "", -40, 172, 240, 34, 30, Hex("#d9772b"), TextAlignmentOptions.Center);
            var uv = new UnitView { BodyRt = body, FlipX = Mathf.Sign(body.localScale.x), Face = Mathf.Sign(body.localScale.x), AimDir = new Vector2(0, f.Side == 0 ? -1 : 1), Rt = rt, Hp = hp, Shield = sh, Status = status, Name = name, Body = body.GetComponent<Image>(), F = fr, Seed = UnityEngine.Random.value, Ring = ring.GetComponent<Image>() };
            uv.Target = uv.Home = Engage(f) + Loose(f, uv); uv.G = rt.gameObject.AddComponent<CanvasGroup>();
            uv.Pos = f.Side == 1 ? uv.Target - new Vector2(0, 360) : uv.Target;   // 적은 위쪽 밖에서 걸어 내려옴
            return uv;
        }

        void Update()
        {
            Portal.Gameplay(battle != null && battle.Result == 0);   // CrazyGames: 전투 중일 때만 '플레이 중'
            if (climb != null)   // 무한 탑: 계단을 따라 위로 훑어 올라감
            {
                climbT += Time.deltaTime; float t = Mathf.Clamp01((climbT - .15f) / 1.1f); t = 1 - Mathf.Pow(1 - t, 3);
                var p0 = climb.anchoredPosition; p0.y = 472 - 300 * t; climb.anchoredPosition = p0;
                if (t >= 1) climb = null;
            }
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
            waveText.text = L.T($"웨이브 {battle.Wave + 1} / {battle.Stage.waves.Length}");
            timeText.text = L.T($"남은 시간 {battle.TimeLeft:0}초"); timeText.color = battle.TimeLeft < 15 ? Red : Ink;
            foreach (var (f, v) in views)
            {
                float k = Mathf.Clamp01(f.Hp / f.MaxHp);
                v.Hp.sizeDelta = new Vector2(140 * k, 12);
                v.Shield.sizeDelta = new Vector2(Mathf.Min(140, 140 * f.Shield / f.MaxHp), 6);
                v.Status.text = L.T(f.BurnLeft > 0 ? "화상" : "") + (f.BurnLeft > 0 && f.StunLeft > 0 ? " " : "") + L.T(f.StunLeft > 0 ? "기절" : "");
                v.Flash = Mathf.Max(0, v.Flash - Time.deltaTime * 4);
                float now = Time.time;
                if (v.F != null)
                {
                    float aa = (now - v.AtkAt) / v.AtkK;   // 공격 시작부터 지난 시간 (×2 속도면 짧게)
                    int fi = !f.Alive || now < v.HitUntil ? 4 : now < v.AtkUntil ? (aa < (v.AtkRanged ? .14f : .12f) ? 2 : aa < (v.AtkRanged ? .36f : .45f) ? 3 : 0) : ((int)((now + v.Seed) * 2.2f) % 2);
                    v.Body.sprite = v.F[fi];
                    v.Body.color = !f.Alive ? new Color(.35f, .33f, .4f, .55f) : Color.Lerp(Color.white, new Color(1f, .45f, .45f), v.Flash);
                }
                else
                {
                    var baseC = f.Side == 0 ? JobColor(f.Def.Job) : Hex("#7a3a3a");
                    v.Body.color = !f.Alive ? Hex("#b8b0a0") : Color.Lerp(baseC, Color.white, v.Flash);
                }
                // 노리는 적 쪽 방향 (화면 좌표: 아래가 +y). 적이 없으면 앞쪽(아군은 위, 적은 아래)
                Vector2 fwd = new Vector2(0, f.Side == 0 ? -1 : 1);
                if (f.Aim != null && f.Aim.Alive && views.TryGetValue(f.Aim, out var av2)) { var d0 = av2.Pos - v.Pos; if (d0.sqrMagnitude > 1) fwd = d0.normalized; }
                v.AimDir = Vector2.Lerp(v.AimDir, fwd, 1 - Mathf.Exp(-12 * Time.deltaTime)).normalized;
                // 판 위 칸을 따라 걸어감: 규칙이 한 칸 옮기는 시간(0.35초)에 맞춘 속도로 이어서 걸어 끊기지 않게
                bool advancing = Time.time < advanceUntil;
                if (f.Alive) v.Target = SlotPos(f) + Loose(f, v);
                var to = v.Target - v.Pos;
                v.Walking = to.magnitude > 2 && f.Alive;
                if (advancing && f.Side == 0) v.Pos = Vector2.Lerp(v.Pos, v.Target, 1 - Mathf.Exp(-3.2f * Time.deltaTime));   // 웨이브 사이: 부드럽게 제자리로
                else if (v.Walking) v.Pos = Vector2.MoveTowards(v.Pos, v.Target, Mathf.Max(60, Mathf.Min(470, to.magnitude * 6)) * speed * Time.deltaTime);   // 멀면 일정한 걸음, 거의 다 오면 살짝 느려짐
                if (advancing && f.Side == 0 && f.Alive && v.F != null) { v.Walking = true; }
                // 바라보는 쪽: 걷는 방향이나 노리는 적이 옆에 있으면 그쪽을 봄 (그림은 오른쪽을 봄)
                float sideX = v.Walking && Mathf.Abs(to.x) > 20 ? to.x : fwd.x * 100;
                if (Mathf.Abs(sideX) > 15) v.Face = Mathf.Sign(sideX);
                // 공격: 근접은 뒤로 모았다가(0.12초) 적 쪽으로 크게 찌르고, 잠깐 멈췄다가 돌아옴. 원거리는 당겼다가 쏘면서 뒤로 밀림
                float lungeAmt = 0, atkScale = 1, atkTilt = 0, ringA = 0;
                if (now < v.AtkUntil && f.Alive)
                {
                    float a = (now - v.AtkAt) / v.AtkK;
                    if (!v.AtkRanged)
                    {
                        if (a < .12f) { float u = a / .12f; lungeAmt = -22 * EaseOut(u); atkScale = 1 + .1f * u; atkTilt = 6; }
                        else if (a < .2f) { lungeAmt = -22 + 112 * EaseOut((a - .12f) / .08f); atkScale = 1.12f; atkTilt = -8; }
                        else if (a < .38f) { lungeAmt = 90; atkScale = 1.12f; atkTilt = -8; }
                        else { float u = Mathf.Clamp01((a - .38f) / .27f); lungeAmt = 90 * (1 - EaseOut(u)); atkScale = 1.12f - .12f * u; atkTilt = -8 * (1 - u); }
                        ringA = 1 - Mathf.Clamp01((a - .22f) / .18f);   // 찌르는 순간까지만 (여럿이 동시에 켜져 흐려지지 않게)
                    }
                    else
                    {
                        if (a < .14f) { float u = a / .14f; lungeAmt = -6 * u; atkScale = 1 + .08f * u; }
                        else if (a < .36f) { lungeAmt = -22 * (1 - (a - .14f) / .22f); atkScale = 1.08f; }
                        else { atkScale = 1.08f - .08f * Mathf.Clamp01((a - .36f) / .24f); }
                        ringA = 1 - Mathf.Clamp01((a - .16f) / .18f);
                    }
                }
                if (v.Ring) v.Ring.color = f.Side == 0 ? new Color(1f, .84f, .35f, .8f * ringA) : new Color(1f, .5f, .45f, .6f * ringA);
                Vector2 lunge = v.AimDir * lungeAmt;
                Vector2 knock = v.Flash > 0 ? v.KnockDir * v.KnockAmt * v.Flash * v.Flash : Vector2.zero;   // 때린 쪽 반대로 밀렸다가 빨리 돌아옴
                float bob = v.Walking ? Mathf.Abs(Mathf.Sin((now + v.Seed) * 11)) * -5 : 0;                  // 걸을 때 작게 통통
                if (!f.Alive && v.DeadAt < 0) v.DeadAt = now;
                float fall = v.DeadAt >= 0 ? Mathf.Min(1, (now - v.DeadAt) * 3) * 18 : 0;
                v.Punch = Mathf.Max(0, v.Punch - Time.deltaTime * 7);
                float lean = v.Walking ? -4 * v.Face : atkTilt * v.Face;                                                   // 걸을 때 앞으로 살짝 기울임
                if (v.BodyRt) { v.BodyRt.localScale = new Vector3(v.Face * (1 + .25f * v.Punch) * atkScale, (1 - .2f * v.Punch) * atkScale, 1); v.BodyRt.localRotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(v.BodyRt.localEulerAngles.z, lean, 1 - Mathf.Exp(-(now < v.AtkUntil ? 30 : 10) * Time.deltaTime))); }
                var P = v.Pos + lunge + knock;
                v.Rt.anchoredPosition = new Vector2(P.x, -(P.y + bob + fall));
                // 쓰러진 캐릭터는 0.5초 동안 흐려진 뒤 전투 화면에서 사라짐 (블록 줄에는 회색으로 남음)
                v.G.alpha = v.DeadAt < 0 ? 1 : Mathf.Clamp01(1 - (now - v.DeadAt) * 2);
                if (v.G.alpha <= 0 && v.Rt.gameObject.activeSelf) v.Rt.gameObject.SetActive(false);
                if (v.F != null && v.Walking && now >= v.AtkUntil && now >= v.HitUntil) v.Body.sprite = v.F[(int)((now + v.Seed) * 6) % 2];
            }
            foreach (var uv in views.Values.Where(x => x.Rt != null).OrderBy(x => x.Pos.y)) uv.Rt.SetAsLastSibling();   // 자유롭게 서니 아래(앞)에 선 캐릭터가 위에 그려지게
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
            kingLabel.text = L.T(battle.KingReady ? "<color=#c27a10>마왕!</color>" : $"{Data.KingCharge - battle.KingGauge:0}초");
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
                if (p.Frames != null) { p.Img.sprite = p.Frames[Mathf.Min(p.Frames.Length - 1, (int)(p.Age * p.Fps))]; p.G.alpha = t < .85f ? 1 : 1 - (t - .85f) / .15f; }   // 효과 그림: 프레임 넘김
                else p.G.alpha = t < .7f ? 1 : 1 - (t - .7f) / .3f;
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
                var grp = Box(barRoot, 10 + start * (W + G) - 4, 6, len * (W + G) - G + 8, 158, len >= 2 ? (len == 3 ? Gold : Hex("#9fcf6f")) : new Color(0, 0, 0, 0));
                for (int k = 0; k < len; k++)
                {
                    int idx = start + k;
                    var b = Box(barRoot, 10 + idx * (W + G), 10, W, 150, dead ? Hex("#c9c4b8") : JobColor(owner.Def.Job), "block");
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
                            var hv = v; var amount = e.Amount; bool foe = e.Dst.Side == 0; int tier = e.Chain; bool melee = e.Src != null && !e.Src.Def.Ranged; bool magicHit = e.Src != null && e.Src.Def.Ranged && (e.Src.Def.Job == Job.Mage || e.Src.Def.Job == Job.Priest);
                            Action land = () =>
                            {
                                if (hv == null || hv.Rt == null) return;   // 날아가는 사이 화면이 바뀜
                                hv.HitUntil = Time.time + (tier > 0 ? .3f : .24f); hv.Flash = 1;
                                if (e.Src != null && views.TryGetValue(e.Src, out var sv) && (hv.Pos - sv.Pos).sqrMagnitude > 1) hv.KnockDir = (hv.Pos - sv.Pos).normalized;   // 맞은 쪽 반대로 밀림
                                else hv.KnockDir = new Vector2(0, e.Dst.Side == 0 ? 1 : -1);
                                hv.Punch = tier >= 3 ? 1.3f : tier > 0 ? 1f : .6f; hv.KnockAmt = tier >= 3 ? 50 : tier > 0 ? 36 : 28;
                                var at = Center(hv);
                                if (amount < 1) { PopAt(hv, "막음", Blue, 30); Sfx("shield", .4f); return; }   // 방어막이 다 막음
                                // 데미지 숫자는 띄우지 않음 (사용자 요청: 동작과 효과로만 보여 줌)
                                Spark(at, Hex("#fff2d0"), tier > 0 ? 8 : 5, tier > 0 ? 240 : 180, tier > 0 ? 12 : 10);
                                if (tier > 0) Fx("burst", at, 2f + tier * .35f);                                   // 궁극기: 큰 폭발
                                else if (magicHit) Fx("magic", at, 1.6f);
                                else if (melee) Fx("slash", at, 3.4f);
                                else Fx("burst", at, 1.1f);                                                          // 화살 등
                                if (tier >= 3) Fx("shock", at, 2.6f, 30);
                                HitStop(tier >= 4 ? .14f : tier >= 3 ? .1f : tier == 2 ? .06f : tier == 1 ? .035f : 0);
                                Sfx(tier >= 3 ? "boom" : tier > 0 ? "hit_big" : "hit", foe ? .55f : .8f);
                            };
                            if (e.Src != null && views.TryGetValue(e.Src, out var av))
                            {
                                bool fresh = StartAttack(av, e.Src.Def.Ranged);
                                if (e.Src.Def.Ranged && hv != null)
                                {
                                    // 당긴 뒤(0.14초) 쏘고, 0.3초 날아가 맞음
                                    float rel = fresh ? .14f * av.AtkK : 0, fly = .3f * av.AtkK; var src = e.Src;
                                    later.Add((Time.time + rel, () => { if (av.Rt == null || hv.Rt == null) return; Shot(av, hv, src, fly); Sfx(src.Def.Job == Job.Mage || src.Def.Job == Job.Priest ? "magic" : "shot", .5f); }));
                                    later.Add((Time.time + rel + fly, land)); break;
                                }
                                if (hv != null && fresh) { later.Add((Time.time + .2f * av.AtkK, land)); break; }   // 찌르기가 닿는 순간에 맞음
                            }
                            land();
                            break;
                        }
                    case "burn": break;
                    case "miss": if (v != null) { PopAt(v, e.Text, Hex("#7d8a99"), 28, -30); Sfx("shield", .3f); } break;
                    case "heal": if (v != null && e.Amount >= 1) Sfx("heal", .5f); break;   // 치유 숫자도 띄우지 않음 (사용자 요청)
                    case "shield": if (v != null) { PopAt(v, "방어막", Blue, 28); Sfx("shield", .5f); } break;
                    case "stun": if (v != null) PopAt(v, "기절!", Hex("#d98a00"), 30); break;
                    case "debuff": if (v != null) { PopAt(v, e.Text, Hex("#2f8fd1"), 28, -40); Sfx("debuff", .5f); } break;
                    case "buff": if (v != null) { PopAt(v, e.Text, Hex("#d9772b"), 28, -40); Sfx("buff", .45f); } break;
                    case "ko": if (v != null) { PopAt(v, "쓰러짐", Dim, 30); Sfx("ko", .8f); } break;
                    case "block": Sfx("drop", .4f); break;
                    case "skill":
                    case "ult":
                        if (e.Src != null && views.TryGetValue(e.Src, out var sv))
                        {
                            StartAttack(sv, e.Src.Def.Ranged);
                            bool ult = e.Kind == "ult";
                            PopAt(sv, ult && e.Chain > 1 ? $"{e.Text} ×{e.Chain}" : e.Text, ult ? Gold : Hex("#7a52c0"), ult ? 42 : 34, 30);   // 기술 이름: 폰에서 읽히게 크게
                            SkillFx(e.Src, e.Eff, ult ? 1 + e.Chain : 1);
                            Sfx(ult ? $"ult{Mathf.Clamp(e.Chain, 1, 3)}" : "magic", ult ? 1f : .45f);
                        }
                        break;
                    case "king":
                        KingCutIn(); Sfx("boom", 1f);
                        foreach (var en in battle.Enemies.Where(x => x.Alive && views.ContainsKey(x))) { var c0 = Center(views[en]); later.Add((Time.time + .5f, () => { Fx("king", c0, 1.4f); Spark(c0, Hex("#f6d6d0"), 6, 160, 12); })); }
                        break;
                    case "wave": Banner($"웨이브 {e.Text}", 0.9f, false); Sfx("wave", .7f); break;
                    case "cleared": advanceUntil = Time.time + 1.4f; break;
                }
            }
            battle.Events.Clear();
        }

        static float EaseOut(float x) => 1 - Mathf.Pow(1 - Mathf.Clamp01(x), 3);
        /// <summary>공격 동작 시작. 아직 앞 동작 중이면 새로 시작하지 않고 false (맞는 때를 바로로).</summary>
        bool StartAttack(UnitView v, bool ranged)
        {
            if (Time.time < v.AtkUntil) return false;
            v.AtkAt = Time.time; v.AtkK = speed > 1 ? .65f : 1f; v.AtkRanged = ranged;
            v.AtkUntil = v.AtkAt + (ranged ? .6f : .65f) * v.AtkK;
            return true;
        }

        void PopAt(UnitView v, string s, Color c, float size, float dy = 0, float grow = 1)
        {
            var p = v.Rt.anchoredPosition + new Vector2(0, -210 + dy); // stage is 210 below the top of the page
            var t = Text(fxRoot, s, p.x - 60, -p.y, 280, 50, size, c, TextAlignmentOptions.Center, true);
            t.outlineWidth = .22f; t.outlineColor = new Color32(40, 28, 16, 255);   // 밝은 풀밭 위에서도 보이게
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
        bool muted;
        void Sfx(string name, float vol = 1)
        {
            if (muted) return;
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
            var b = Box(fxRoot ? fxRoot : screen, 0, big ? 520 : 600, 1080, big ? 200 : 110, new Color(1f, .98f, .9f, .95f));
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
        void Shot(UnitView from, UnitView to, Fighter src, float fly = .3f)
        {
            var a = Center(from) + new Vector2(0, src.Side == 0 ? 50 : -50); var b2 = Center(to);
            bool orb = src.Def.Job == Job.Mage || src.Def.Job == Job.Priest;
            var c = src.Def.Job switch { Job.Mage => Hex("#8a5ad0"), Job.Priest => Hex("#9cf0a0"), Job.Rogue => Hex("#d8dde6"), _ => Hex("#8a5a2a") };
            var d = b2 - a; float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90;   // 긴 쪽(세로)이 날아가는 쪽을 봄
            var bolt = Box(fxRoot, a.x, -a.y, orb ? 34 : 16, orb ? 34 : 52, orb ? new Color(c.r, c.g, c.b, .5f) : Color.white, "shot");   // 흰 테두리 → 어느 바닥에서도 보이게
            bolt.pivot = new Vector2(.5f, .5f); bolt.anchoredPosition = a; bolt.localRotation = Quaternion.Euler(0, 0, ang);
            if (orb) { bolt.GetComponent<Image>().sprite = circle; var core = Dot(bolt, new Vector2(17, 17), 10, Color.white); }
            else Box(bolt, 4, 4, 8, 44, c);
            var tail = Box(bolt, orb ? 9 : 3, orb ? 30 : 48, orb ? 16 : 10, 130, orb ? new Color(c.r, c.g, c.b, .35f) : new Color(1f, .96f, .82f, .55f), "tail");   // 빛 꼬리 (뒤로)
            var g = bolt.gameObject.AddComponent<CanvasGroup>();
            pops.Add(new Pop { Rt = bolt, From = bolt.anchoredPosition, Vel = d / fly, Stop = fly, Life = fly + .02f, G = g });
            Spark(a, Hex("#fffae0"), 4, 120, 8, .2f);   // 쏘는 순간 반짝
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
                case Effect.Cleave: foreach (var t in foes) { Fx("shock", Center(t), 1.6f + power * .3f, 30); Fx("burst", Center(t), 1.2f + power * .2f); } break;
                case Effect.Burn: foreach (var t in foes.Take(power > 1 ? 3 : 1)) Fx("fire", Center(t), 2.4f + power * .3f); break;
                case Effect.Stun: foreach (var t in foes.Take(1)) Fx("stun", Center(t), 2.4f, -60); break;
                case Effect.Heal: case Effect.HealAll: foreach (var t in eff == Effect.Heal ? friends.Take(1) : friends) Fx("heal", Center(t), 1.8f); break;
                case Effect.Shield: foreach (var t in friends.Take(power > 1 ? 2 : 1)) Fx("shield", Center(t), 2.2f + power * .2f); break;
                default: foreach (var t in foes.Take(1)) Fx("burst", Center(t), 1.4f + power * .3f); break;
            }
        }

        // ---- PixelLab 효과 그림 (Art/fx/<이름>.png 가로 시트, fx.txt에 "이름 가로 세로 프레임수 fps")
        Dictionary<string, (Sprite[] fr, float fps)> fxDefs;
        /// <summary>효과 그림 한 번 재생. at은 Center() 좌표, scale은 그림 픽셀 배율.</summary>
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
            var rt = Box(fxRoot, at.x - ww / 2, -at.y - hh / 2 + dy, ww, hh, Color.white, "fx_" + name);
            var img = rt.GetComponent<Image>(); img.sprite = d.fr[0];
            pops.Add(new Pop { Rt = rt, From = rt.anchoredPosition, Vel = Vector2.zero, Life = d.fr.Length / d.fps, G = rt.gameObject.AddComponent<CanvasGroup>(), Frames = d.fr, Fps = d.fps, Img = img });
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
            var b = Box(fxRoot, 0, 380, 1080, 520, new Color(.98f, .9f, .86f, .93f));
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
            fought = battle;   // 순위표용 (아래에서 battle을 비움)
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
                    report.Add($"{c.Name}  Lv {before} → {c.Level}" + (learned.Count > 0 ? $"  새 기술: {string.Join(", ", learned)}" : "") + (c.Pending.Count > 0 ? "  <color=#c27a10>(배울 기술이 기다려요)</color>" : ""));
                }
            }
            int bench = save.BenchXp(xp);
            if (bench > 0)
            {
                int ups = 0; foreach (var c in save.Bench.ToList()) ups += c.GainXp(bench);
                report.Add($"<color=#7a4ab0>훈련장: 파티 밖 동료 경험치 +{bench}</color>" + (ups > 0 ? "  (레벨 업!)" : ""));
            }
            if (dungeon >= 0) { DungeonResult(win, xp); return; }
            if (tower >= 0) { TowerResult(win, xp); return; }
            bool first = win && current == save.Stage;
            var reward = win ? save.StageReward(current, first) : (0L, 0);
            save.Gold += reward.Item1; save.Gems += reward.Item2;
            Companion joined = win ? save.FirstClear(current) : null;
            if (first) mapPage = -1;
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
            Ranks(s, fought, 520);
            Text(s, report.Count > 0 ? string.Join("\n", report) : "레벨이 오른 동료는 없어요", 80, 1050, 920, 200, 28, Ink);
            if (!win && cleared >= Data.WallFrom)   // 3장부터는 스펙을 올려야 깸: 무엇을 하면 되는지
            {
                var tip = Box(s, 60, 1250, 960, 230, Hex("#d3e0f5"));
                Text(tip, "더 강해져서 다시 와요", 30, 20, 900, 56, 40, Gold, TextAlignmentOptions.Left, true);
                Text(tip, "지난 스테이지 다시 깨기 · 보물고 경험치 · 경험치 물약으로 레벨 올리기\n장비 굴에서 조각을 모아 전용 장비 · 소환진에서 별 올리기", 30, 90, 900, 150, 30, Ink);
            }
            Btn(s, "다음", 290, 1500, 500, 140, () => afterResult(), Hex("#f2a83f"), 52);
        }

        Battle fought;   // 방금 끝난 전투 (결과 화면 순위표)
        /// <summary>전투 끝 순위표: 피해량 · 치유량 · 받은 피해, 세 칸 나란히 (우리 동료만)</summary>
        void Ranks(Transform s, Battle b, float y)
        {
            if (b == null) return;
            var cols = new (string title, Dictionary<string, float> d, Color c, string none)[]
            {
                ("피해량", b.Dealt, Hex("#e0763a"), "없음"),
                ("치유량", b.Healed, Green, "치유한 동료 없음"),
                ("받은 피해", b.Taken, Hex("#5a86c8"), "없음"),
            };
            for (int k = 0; k < 3; k++)
            {
                var (title, d, c, none) = cols[k];
                var card = Round(Box(s, 24 + k * 348, y, 336, 500, Panel));
                Text(card, title, 0, 14, 336, 50, 34, Gold, TextAlignmentOptions.Center, true);
                var rows = b.Allies.Select(a => (a, v: d.TryGetValue(a.Def.Id, out var x) ? x : 0f)).Where(r => r.v >= 1).OrderByDescending(r => r.v).Take(5).ToList();
                if (rows.Count == 0) { Text(card, none, 0, 220, 336, 50, 26, Dim, TextAlignmentOptions.Center); continue; }
                float top = rows[0].v;
                for (int i = 0; i < rows.Count; i++)
                {
                    var (f, v) = rows[i]; float ry = 72 + i * 84;
                    if (i == 0) Round(Box(card, 8, ry - 4, 320, 80, new Color(1f, .86f, .45f, .35f)));   // 1등
                    Text(card, $"{i + 1}", 6, ry + 14, 34, 44, 30, i == 0 ? Gold : Dim, TextAlignmentOptions.Center, true);
                    var fc = Face(f.Def.Id); if (fc != null) Pic(card, fc, 40, ry, 68, 68);
                    Text(card, f.Name, 114, ry + 2, 214, 34, 25, Ink, TextAlignmentOptions.Left, true);
                    Box(card, 114, ry + 44, 120, 14, Hex("#e6dcc6"));
                    Box(card, 114, ry + 44, Mathf.Max(4, 120 * v / top), 14, c);
                    Text(card, Mathf.RoundToInt(v).ToString("N0"), 230, ry + 32, 96, 36, 23, Ink, TextAlignmentOptions.Right);
                }
            }
        }

        void DungeonResult(bool win, int xp)
        {
            int lv = dungeon; dungeon = -1; tower = -1;
            var got = new List<(Companion c, string line)>();
            if (win) { save.UseDungeon(Today, lv); got = save.DungeonReward(lv, gacha); }
            Persist.Save(save, seen);
            battle = null;
            var s = NewScreen();
            Text(s, win ? "승리!" : "패배", 0, 260, 1080, 160, 120, win ? Gold : Red, TextAlignmentOptions.Center, true);
            Text(s, win ? $"경험치 +{xp}   남은 도전 {save.DungeonLeft(Today, lv)}번" : $"경험치 +{xp}   (지면 도전 횟수가 줄지 않아요)", 0, 440, 1080, 60, 36, Ink, TextAlignmentOptions.Center);
            Ranks(s, fought, 520);
            Text(s, report.Count > 0 ? string.Join("\n", report) : "", 80, 1050, 920, 200, 28, Ink);
            Btn(s, "다음", 290, 1500, 500, 140, () => { if (win) Loot(got, Data.Dungeons[lv].name + " 보상", () => NextLearn()); else NextLearn(); }, Hex("#f2a83f"), 52);
        }

        void NextLearn()
        {
            var c = save.Roster.FirstOrDefault(x => x.Pending.Count > 0);
            if (c == null) { var then = afterLearn ?? ShowMap; afterLearn = null; then(); return; }
            var nu = Data.Skills[c.Pending.Peek()];
            var s = NewScreen();
            Text(s, $"{c.Name}  Lv {c.Level}", 60, 120, 960, 80, 56, Gold, title: true);
            Text(s, "새 기술을 배우려 해요!", 60, 200, 960, 60, 40, Ink);
            var card = Box(s, 60, 280, 960, 220, Hex("#d3e0f5"));
            Text(card, $"{nu.Name}  <size=30><color=#7d6e57>{Kind(nu)}</color></size>", 30, 20, 900, 70, 48, Ink, title: true);
            Text(card, nu.Desc, 30, 100, 900, 100, 34, Ink);
            Text(s, $"기술 칸 {Companion.Slots}개가 가득 찼어요. 하나를 버리고 배울까요?", 60, 540, 960, 60, 34, Dim);
            for (int i = 0; i < c.Skills.Count; i++)
            {
                var k = Data.Skills[c.Skills[i]]; int idx = i;
                var b = Btn(s, "", 60, 610 + i * 160, 960, 146, () => { c.Resolve(idx); NextLearn(); }, Panel);
                Text(b.transform, $"{k.Name}  <size=28><color=#7d6e57>{Kind(k)}</color></size>", 30, 16, 700, 60, 42, Ink, title: true);
                Text(b.transform, k.Desc, 30, 78, 900, 60, 28, Dim);
                Text(b.transform, "버리고 배우기", 640, 16, 300, 60, 32, Red, TextAlignmentOptions.Right, true);
            }
            Btn(s, $"'{nu.Name}' 배우지 않기", 190, 640 + Companion.Slots * 160, 700, 120, () => { c.Resolve(-1); NextLearn(); }, Hex("#ece0c4"), 42);
            Text(s, "버리거나 배우지 않은 기술은 나중에 동료 상세에서 골드로 다시 배울 수 있어요.", 60, 790 + Companion.Slots * 160, 960, 80, 28, Dim, TextAlignmentOptions.Center);
        }

        static string Kind(SkillDef s) => Data.IsTrait(s.Id) ? "고유 특성" : s.Passive ? "패시브" : "액티브";

        /// <summary>전투에서 이 동료의 공격: 레벨·별·진화, 전용 무기, 동료 기본 배율, 공격 패시브까지 (적 방어 전).</summary>
        static float BattleAtk(Companion c)
        {
            float a = c.Def.Atk * c.Scale * Data.AllyAtk;
            if (c.GearRank[0] > 0) a *= 1 + Data.GearStat(c.GearRank[0], c.GearPlus[0]);
            float up = c.Skills.Select(id => Data.Skills[id]).Where(k => k.Passive && k.Effect == Effect.AtkUp).Sum(k => k.Power);
            return a * (1 + up);
        }

        /// <summary>배운 액티브를 궁극기로 n연결 썼을 때 한 명에게 들어가는 양 (적 방어 전, Battle.UseBlock·Cast와 같은 식).</summary>
        static float UltAmount(Companion c, SkillDef k, int n)
        {
            var kind = c.Def.Ultimate.Chain;
            float p = k.Power * Data.ChainMul(kind)[n] * Data.ActiveAsUlt * (c.Evolved ? Data.EvolveUltMul : 1f) * Data.StyleMul(Data.StyleOf(c.Def.Id).style, kind, k.Effect, n);
            if (n == (int)kind + 1 && c.GearRank[0] > 0) p *= 1 + Data.GearUltBonus(c.GearRank[0]);
            float a = BattleAtk(c) * p;
            return k.Effect == Effect.Burn ? a * 0.6f : k.Effect == Effect.Shield ? a * 1.5f : a;
        }

        /// <summary>n연결이 누구에게 닿는지 (Battle.Cast의 퍼짐 규칙).</summary>
        static string UltReach(Companion c, SkillDef k, int n)
        {
            var kind = c.Def.Ultimate.Chain;
            var (style, fx) = Data.StyleOf(c.Def.Id);
            bool on = Data.StyleTier(kind, n) > 0, wide = on && style == ChainStyle.Spread;
            string plus = on && style == ChainStyle.Effect && Data.Hits(k.Effect) ? $" + {Data.FxName(fx)}" : "";
            string one = !wide ? "한 명" : kind == ChainKind.Big ? "적 모두" : "두 명";
            switch (k.Effect)
            {
                case Effect.Cleave: return "적 모두" + plus;
                case Effect.Row: return (wide ? "세 줄" : "한 줄") + plus;
                case Effect.Column: return (wide ? "세 열" : "한 열") + plus;
                case Effect.Splash: return (wide ? "5×5" : "3×3") + plus;
                case Effect.Chain: return $"{2 + n + (wide ? (kind == ChainKind.Big ? 2 : 1) : 0)}명 튕김" + plus;
                case Effect.Heal: return "회복";
                case Effect.HealAll: return "모두 회복";
                case Effect.Shield: return n >= 3 ? "모두 방어막" : "방어막";
                case Effect.Taunt: return "방어막";
                default: return one + (Data.Hits(k.Effect) ? plus : "");
            }
        }

        /// <summary>연결 보너스가 무엇을 하는지 한 줄 (궁극기 칸).</summary>
        static string StyleHelp(Companion c)
        {
            var kind = c.Def.Ultimate.Chain; var (st, fx) = Data.StyleOf(c.Def.Id);
            int n = kind == ChainKind.Pair ? 2 : 3;
            string when = kind == ChainKind.Quick ? "3연결이면 절반만큼" : $"{n}연결이면";
            return st == ChainStyle.Power ? $"{when} 맞는 적 수는 그대로, 위력이 크게 올라요"
                 : st == ChainStyle.Effect ? $"{when} 위력이 조금 오르고 {Data.FxName(fx)} 효과가 붙어요"
                 : $"{when} 더 많은 적에게 닿고, 넓은 기술은 범위가 커져요";
        }

        static string Num(float v) => v.ToString("N0");
        /// <summary>"×1.9(295) 한 명": 위력 배율(×1.9 × 연결형 배율)과 그 피해.</summary>
        static string UltText(Companion c, SkillDef k, int n) => $"×{Data.ActiveAsUlt * Data.ChainMul(c.Def.Ultimate.Chain)[n] * Data.StyleMul(Data.StyleOf(c.Def.Id).style, c.Def.Ultimate.Chain, k.Effect, n):0.#}({Num(UltAmount(c, k, n))}) {UltReach(c, k, n)}";

        // ================================================================== 서고: 버렸거나 배우지 않은 기술을 골드로
        void LibraryLearn(Companion c, string id, long cost)
        {
            if (save.Gold < cost) { Banner("골드가 모자라요", 1f, false); return; }
            if (c.Skills.Count < Companion.Slots) { c.Relearn(id, -1); save.Gold -= cost; Sfx("magic", .6f); Persist.Save(save, seen); Detail(c); Banner($"{c.Name}: '{Data.Skills[id].Name}' 배웠어요", 1.4f, false); return; }
            var nu = Data.Skills[id];
            var s = NewScreen();
            Text(s, $"{c.Name}  다시 배우기", 60, 120, 960, 80, 56, Gold, title: true);
            var card = Box(s, 60, 230, 960, 220, Hex("#d3e0f5"));
            Text(card, $"{nu.Name}  <size=30><color=#7d6e57>{Kind(nu)}</color></size>", 30, 20, 900, 70, 48, Ink, title: true);
            Text(card, nu.Desc + $"\n<color=#c27a10>{cost:N0}골드</color>", 30, 100, 900, 110, 32, Ink);
            Text(s, "기술 칸이 가득 찼어요. 무엇과 바꿀까요?", 60, 490, 960, 60, 34, Dim);
            for (int i = 0; i < c.Skills.Count; i++)
            {
                var k = Data.Skills[c.Skills[i]]; int idx = i;
                var b = Btn(s, "", 60, 560 + i * 160, 960, 146, () =>
                {
                    if (c.Relearn(id, idx)) { save.Gold -= cost; Sfx("magic", .6f); }
                    Persist.Save(save, seen); Detail(c); Banner($"{c.Name}: '{nu.Name}' 배웠어요", 1.4f, false);
                }, Panel);
                Text(b.transform, $"{k.Name}  <size=28><color=#7d6e57>{Kind(k)}</color></size>", 30, 16, 700, 60, 42, Ink, title: true);
                Text(b.transform, k.Desc, 30, 78, 900, 60, 28, Dim);
                Text(b.transform, "이것과 바꾸기", 640, 16, 300, 60, 32, Red, TextAlignmentOptions.Right, true);
            }
            Btn(s, "그만두기", 290, 590 + Companion.Slots * 160, 500, 120, () => Detail(c), Hex("#ece0c4"), 42);
        }

        // ================================================================== 동료: 함께하는 동료 모두, 누르면 상세(기술·별·진화·장비)
        void ShowMates()
        {
            battle = null; dungeon = -1; tower = -1; Persist.Save(save, seen);
            var s = NewScreen();
            Text(s, "동료", 48, 50, 700, 80, 64, Gold, title: true);
            Hud(s, 140);
            Btn(s, "도감", 780, 40, 250, 90, ShowCodex, Hex("#f6e2b8"), 34);
            Text(s, "누르면 기술, 별 올리기, 진화, 전용 장비를 봐요.", 48, 205, 984, 70, 26, Dim);
            var mates = save.Owned.OrderByDescending(m => save.Party.Contains(save.Roster.IndexOf(m))).ThenByDescending(m => m.Level).ToList();
            for (int n = 0; n < mates.Count; n++)   // 도감과 같은 칸: 그림, 이름, 레벨, 별
            {
                var m = mates[n]; float x = 40 + (n % 4) * 252, y = 290 + (n / 4) * 300;
                var b = Btn(s, "", x, y, 240, 288, () => Detail(m, ShowMates), Panel);
                var fr = Frames(m.Def.Id); if (fr != null) Pic(b.transform, fr[0], 40, 12, 160, 180);
                Text(b.transform, $"{m.Name} <size=20><color=#7d6e57>Lv {m.Level}</color></size>", 0, 196, 240, 40, 28, Ink, TextAlignmentOptions.Center, true);
                Text(b.transform, new string('★', m.Star) + "<color=#c9bfa8>" + new string('★', Companion.MaxStar - m.Star) + "</color>", 0, 238, 240, 36, 22, Hex("#e0a020"), TextAlignmentOptions.Center);
            }
            NavBar(s, 1);
        }

        /// <summary>Art/base 그림을 (x, y, w, h)에 (없으면 null).</summary>
        Image BasePic(Transform p, string name, float x, float y, float w, float h, bool keepAspect = false)
        {
            var t = Resources.Load<Texture2D>("Art/base/" + name); if (t == null) return null;
            t.filterMode = FilterMode.Point;
            var img = Box(p, x, y, w, h, Color.white, name).GetComponent<Image>();
            img.sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f)); img.preserveAspect = keepAspect;
            return img;
        }

        /// <summary>상세 밖에서 영웅을 보일 때: 이름, 레벨, 별 등급만.</summary>
        void HeroLabel(Transform p, Companion m, float x, float y, float w, float size = 30)
        {
            Text(p, $"{m.Name}  <size={size * .73f:0}><color=#7d6e57>Lv {m.Level}</color></size>", x, y, w, size + 14, size, Ink, title: true);
            Text(p, new string('★', m.Star) + "<color=#c9bfa8>" + new string('★', Companion.MaxStar - m.Star) + "</color>", x, y + size + 12, w, size + 6, size * .85f, Hex("#e0a020"));
        }

        // ================================================================== 도감
        /// <summary>모든 영웅: 얻은 영웅은 그림·이름·레벨·별, 아직 못 얻은 영웅은 검은 그림자와 ???.</summary>
        void ShowCodex()
        {
            battle = null; dungeon = -1; tower = -1;
            var s = NewScreen();
            Text(s, "도감", 48, 50, 700, 80, 64, Gold, title: true);
            Btn(s, "돌아가기", 780, 40, 250, 90, ShowMates, Hex("#ece0c4"), 34);
            var all = Data.Companions;
            int got = all.Count(d => save.Joined.Contains(d.Id));
            Text(s, $"모은 영웅 {got} / {all.Length}", 48, 150, 984, 50, 32, Ink, title: true);
            for (int n = 0; n < all.Length; n++)
            {
                var d = all[n]; bool have = save.Joined.Contains(d.Id);
                var m = have ? save.Roster.FirstOrDefault(c => c.Def.Id == d.Id) : null;
                float x = 40 + (n % 4) * 252, y = 220 + (n / 4) * 300;
                var b = Btn(s, "", x, y, 240, 288, () => { if (m != null) Detail(m, ShowCodex); else Banner("아직 만나지 못한 영웅이에요", 1f, false); }, have ? Panel : Hex("#e6e0d2"));
                if (have) { var fr = Frames(d.Id); if (fr != null) Pic(b.transform, fr[0], 40, 12, 160, 180); }
                else { var g = Gray(d.Id); if (g != null) { var sil = Pic(b.transform, g, 40, 12, 160, 180); sil.color = new Color(.25f, .22f, .3f, .85f); } }
                if (m != null) { Text(b.transform, m.Name, 0, 196, 240, 40, 30, Ink, TextAlignmentOptions.Center, true); Text(b.transform, new string('★', m.Star) + "<color=#c9bfa8>" + new string('★', Companion.MaxStar - m.Star) + "</color>", 0, 238, 240, 36, 22, Dim, TextAlignmentOptions.Center); }
                else Text(b.transform, "???", 0, 210, 240, 50, 34, Dim, TextAlignmentOptions.Center, true);
            }
            NavBar(s, 1);
        }

        // ================================================================== 설정
        void ShowSettings()
        {
            battle = null; dungeon = -1; tower = -1; Persist.Save(save, seen);
            var s = NewScreen();
            Text(s, "설정", 48, 50, 700, 80, 64, Gold, title: true);
            Btn(s, "지도로", 780, 50, 250, 90, ShowMap, Hex("#ece0c4"), 34);
            var box = Box(s, 40, 200, 1000, 400, Panel);
            Text(box, "효과음", 30, 30, 400, 60, 40, Ink, title: true);
            Btn(box, muted ? "꺼짐" : "켜짐", 700, 20, 270, 80, () => { muted = !muted; PlayerPrefs.SetInt("demonking.mute", muted ? 1 : 0); PlayerPrefs.Save(); ShowSettings(); }, muted ? Hex("#ece0c4") : Hex("#a9c3ea"), 34);
            Text(box, "언어", 30, 130, 400, 60, 40, Ink, title: true);   // Language: 고른 언어는 저장과 따로 (demonking.lang)
            Btn(box, L.En ? "English" : "한국어", 700, 120, 270, 80, () => { L.Set(!L.En); PlayerPrefs.SetString("demonking.lang", L.En ? "en" : "ko"); PlayerPrefs.Save(); ShowSettings(); }, Hex("#a9c3ea"), 34);
            Text(box, "진행", 30, 230, 400, 60, 40, Ink, title: true);
            Text(box, $"{Data.Chapters[Data.ChapterOf(Math.Min(save.Stage, Data.Stages.Length - 1))]}, {save.Stage}스테이지 깸\n동료 {save.Joined.Count}명, 되찾은 조각 {save.KingShards}/5", 30, 290, 940, 90, 28, Dim);
            Text(s, Portal.SaveWhere == "CrazyGames" ? "저장 위치: CrazyGames" : "저장 위치: 이 브라우저", 60, 605, 960, 44, 26, Dim);
            var danger = Box(s, 40, 660, 1000, 260, Hex("#f6e6e0"));
            Text(danger, "처음부터 시작", 30, 30, 600, 60, 40, Red, title: true);
            Text(danger, "저장한 진행을 모두 지우고 이야기 처음부터 다시 해요. 되돌릴 수 없어요.", 30, 100, 940, 60, 28, Ink);
            Btn(danger, "처음부터", 30, 170, 300, 70, () => ConfirmReset(s), Hex("#f2b8a8"), 32);
            Text(s, "대타 용사는 마왕 (시험판)", 0, 1700, 1080, 50, 26, Dim, TextAlignmentOptions.Center);
        }

        // ================================================================== 가방
        void ShowBag()
        {
            battle = null; dungeon = -1; tower = -1; Persist.Save(save, seen);
            var s = NewScreen();
            Text(s, "가방", 48, 50, 700, 80, 64, Gold, title: true);
            void card(float x, string name, string count, string note, Action<RectTransform> icon)
            {
                var b = Box(s, x, 150, 320, 220, Panel);
                icon(b); Text(b, name, 110, 20, 200, 44, 28, Dim); Text(b, count, 110, 62, 200, 60, 44, Ink, TextAlignmentOptions.Left, true);
                Text(b, note, 20, 140, 290, 70, 22, Dim);
            }
            card(40, "골드", $"{save.Gold:N0}", "강화, 진화, 서고, 상점", b => { if (Icon(b, "gold", 20, 20, 84)) return; Dot(b, new Vector2(60, 60), 34, Hex("#c9931e")); Dot(b, new Vector2(60, 60), 25, Hex("#f2c14e")); });
            card(380, "소환석", $"{save.Gems:N0}", "동료 모집, 장비 소환", b => { if (Icon(b, "gem", 20, 20, 84)) return; var g = Box(b, 40, 40, 44, 44, Hex("#8a5ad0")); g.pivot = new Vector2(.5f, .5f); g.anchoredPosition = new Vector2(60, -62); g.localRotation = Quaternion.Euler(0, 0, 45); });
            card(720, "경험치 물약", $"{save.XpPotions}", $"하나에 경험치 {Data.PotionXp(save.Stage)}", b => PotionIcon(b, 34, 22, 1.4f));
            Btn(s, "물약 먹이기", 740, 300, 280, 60, () => { if (save.XpPotions <= 0) { Banner("물약이 없어요. 수련 굴이나 상점에서", 1.2f, false); return; } PotionPick(); }, save.XpPotions > 0 ? Hex("#a9c3ea") : Hex("#ece0c4"), 26);

            var mates = save.Owned.ToList();
            Text(s, "장비 조각" + (save.GearOpen ? "  (동료 상세 > 전용 장비에서 만들기)" : "  (3장부터 써요)"), 48, 400, 984, 44, 28, Dim, title: true);
            for (int n = 0; n < mates.Count; n++)
            {
                var m = mates[n]; int have = save.ShardsOf(m);
                var g = m.GearRank[0] == 0 ? GearSlot.Weapon : m.GearRank[1] == 0 ? GearSlot.Charm : m.GearRank[0] <= m.GearRank[1] ? GearSlot.Weapon : GearSlot.Charm;
                int rk = m.GearRank[(int)g]; bool max = m.GearRank[0] >= Data.GearMaxRank && m.GearRank[1] >= Data.GearMaxRank;
                var b = Btn(s, "", 40 + (n % 5) * 202, 452 + (n / 5) * 176, 190, 166, () => Detail(m, ShowBag), have >= Save.ShardsNeeded(g, rk) && save.GearOpen && !max ? Hex("#f0c070") : GearColor);
                var fr = Frames(m.Def.Id); if (fr != null) Pic(b.transform, fr[0], 55, 4, 80, 94);
                Text(b.transform, m.Name, 0, 96, 190, 36, 24, Ink, TextAlignmentOptions.Center, true);
                Text(b.transform, max ? $"{have}" : $"{have}/{Save.ShardsNeeded(g, rk)}", 0, 128, 190, 34, 26, Gold, TextAlignmentOptions.Center, true);
            }
            float y = 452 + ((mates.Count + 4) / 5) * 176 + 16;
            Text(s, "기억 조각  (동료 상세에서 별 올리기)", 48, y, 984, 44, 28, Dim, title: true);
            for (int n = 0; n < mates.Count; n++)
            {
                var m = mates[n];
                var b = Box(s, 40 + (n % 5) * 202, y + 52 + (n / 5) * 150, 190, 140, Hex("#ece6f4"));
                var fr = Frames(m.Def.Id); if (fr != null) Pic(b, fr[0], 60, 4, 70, 82);
                Text(b, m.Name, 0, 84, 190, 30, 22, Ink, TextAlignmentOptions.Center, true);
                Text(b, m.Star >= Companion.MaxStar ? $"{m.Memory}" : $"{m.Memory}/{Companion.MemoryToNext(m.Star)}", 0, 110, 190, 30, 24, Hex("#8a5ad0"), TextAlignmentOptions.Center, true);
            }
            y += 52 + ((mates.Count + 4) / 5) * 150 + 16;
            var gear = mates.SelectMany(m => new[] { GearSlot.Weapon, GearSlot.Charm }.Where(g => m.GearRank[(int)g] > 0).Select(g => $"{m.GearOf(g).Name} ★{m.GearRank[(int)g]}" + (m.GearPlus[(int)g] > 0 ? $" +{m.GearPlus[(int)g]}" : ""))).ToList();
            Text(s, "전용 장비", 48, y, 984, 44, 28, Dim, title: true);
            Text(s, gear.Count > 0 ? string.Join("    ", gear) : "아직 만든 장비가 없어요", 48, y + 50, 984, Math.Max(60, 1780 - y - 60), 26, gear.Count > 0 ? Ink : Dim);
            NavBar(s, BagTab);
        }

        void PotionPick()
        {
            var s = NewScreen();
            Text(s, "물약 먹이기", 48, 50, 700, 80, 64, Gold, title: true);
            Text(s, $"경험치 물약 {save.XpPotions}개. 하나에 경험치 {Data.PotionXp(save.Stage)}. 누를 때마다 하나씩 먹어요.", 48, 140, 984, 60, 30, Ink);
            var mates = save.Owned.ToList();
            for (int n = 0; n < mates.Count; n++)
            {
                var m = mates[n];
                var b = Btn(s, "", 40 + (n % 2) * 505, 220 + (n / 2) * 170, 495, 156, () =>
                {
                    int lv = m.Level;
                    if (!save.UsePotion(m)) { Banner("물약이 없어요", 1f, false); return; }
                    Sfx("heal", .6f); Persist.Save(save, seen);
                    if (m.Pending.Count > 0) { NextLearnThen(PotionPick); return; }
                    PotionPick(); Banner(m.Level > lv ? $"{m.Name} Lv {m.Level}!" : $"{m.Name} 경험치 +{Data.PotionXp(save.Stage)}", 1f, m.Level > lv);
                }, Panel);
                var fr = Frames(m.Def.Id); if (fr != null) Pic(b.transform, fr[0], 10, 10, 110, 136);
                Text(b.transform, m.Name, 130, 12, 350, 50, 34, Ink, title: true);
                Text(b.transform, $"Lv {m.Level}", 130, 62, 350, 40, 30, Gold);
                var bar = Box(b.transform, 130, 112, 340, 18, Hex("#e6dcc4")); Box(bar, 0, 0, 340f * m.Xp / Companion.XpToNext(m.Level), 18, Hex("#5fa3e0"));
            }
            Btn(s, "가방으로", 290, 1660, 500, 120, ShowBag, Hex("#f2a83f"), 44);
        }

        Action afterLearn;
        void NextLearnThen(Action then) { afterLearn = then; NextLearn(); }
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
