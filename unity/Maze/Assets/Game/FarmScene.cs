// 미로 탈출 시제품 3단계: 낮의 농장 장면 (누른 곳으로 농부가 걸어가서 일함).
// 집(영웅·잠자기), 상점, 텃밭(작물이 자라는 모습), 연못(낚시), 헛간과 울타리(가축이 돌아다님), 미로 입구(밤).
// 화면을 위아래로 끌면 농장을 둘러봄. 규칙과 저장은 Farm.cs.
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
        RectTransform dayRoot, dayBody, dayPanel, farmView, farmWorld, farmer, popup; TextMeshProUGUI dayToast; string dayTab = "home"; float toastUntil;
        static readonly Color DayBg = Hex("#f3ecdc"), Card = Hex("#fffaf0"), Line_ = Hex("#d9c9a3"), Green_ = Hex("#3c9b3c"), Sky2 = Hex("#d7e6f7");
        const float WorldH = 2000, ViewTop = 180, ViewHgt = 1560;
        float farmScroll;
        Vector2 farmerPos = new(540, 780), farmerTo; System.Action onArrive; float farmerFace = 1, walkT; Sprite[] farmerFrames;
        readonly List<(RectTransform rt, Vector2 pos, Vector2 to, float wait, float speed, Rect area, Image img)> critters = new();
        readonly List<(RectTransform rt, int plot)> cropViews = new();
        bool showMorning;
        readonly List<RectTransform> riverWaves = new();
        Dictionary<string, Vector2Int> objPos = new(); HashSet<int> pathCells = new();
        string editMode = "";   // "" 보통, "move" 건물 옮기기, "path" 길 깔기, "erase" 길 지우기
        RectTransform pathLayer; const float EditScale = .78f;

        /// <summary>처음 농장: 길 위에 아무것도 겹치지 않게.</summary>
        void DefaultLayout()
        {
            objPos = new() { ["house"] = new(1, 6), ["shop"] = new(12, 6), ["field"] = new(0, 13), ["barn"] = new(12, 13), ["pen"] = new(10, 19) };
            pathCells = new();
            for (int y = 5; y < RiverRow; y++) { pathCells.Add(y * Cols + 8); pathCells.Add(y * Cols + 9); }
            for (int x = 3; x <= 14; x++) pathCells.Add(11 * Cols + x);
            for (int x = 10; x <= 14; x++) pathCells.Add(18 * Cols + x);
            for (int x = 2; x <= 7; x++) pathCells.Add(19 * Cols + x);
        }
        string OccupiedBy(int x, int y, string except = null)
        {
            foreach (var m in Movables) { if (m.id == except || !objPos.TryGetValue(m.id, out var p)) continue; if (x >= p.x && x < p.x + m.w && y >= p.y && y < p.y + m.h) return m.id; }
            return null;
        }
        bool CanPlace(string id, Vector2Int at)
        {
            var m = Movables.First(x => x.id == id);
            if (at.x < 0 || at.y < 0 || at.x + m.w > Cols || at.y + m.h > RiverRow) return false;
            for (int x = at.x; x < at.x + m.w; x++) for (int y = at.y; y < at.y + m.h; y++) if (Fixed(x, y) || OccupiedBy(x, y, id) != null) return false;
            return true;
        }

        // 장면 속 자리 (세상 좌표, 왼쪽 위 기준, 아래가 +)
        // 농장은 60 칸 격자 (18 × 33). 미로 입구(맨 위)와 강(맨 아래)은 고정, 나머지 건물과 길은 내가 꾸밈.
        const int Cell = 60, Cols = 18, Rows = 33, RiverRow = 30;
        static readonly (string id, string name, int w, int h)[] Movables = { ("house", "집", 5, 5), ("shop", "상점", 5, 5), ("field", "텃밭", 8, 6), ("barn", "헛간", 5, 5), ("pen", "목장", 8, 7) };
        static readonly Rect GateR = new(360, 0, 360, 300), RiverR = new(0, RiverRow * Cell, 1080, (Rows - RiverRow) * Cell);
        static readonly Vector2 Dock = new(540, RiverRow * Cell - 20);   // 낚시하는 나루
        Rect ObjR(string id) { var m = Movables.First(x => x.id == id); var p = objPos[id]; return new Rect(p.x * Cell, p.y * Cell, m.w * Cell, m.h * Cell); }
        Vector2 PlotPos(int i) { var f = ObjR("field"); return new Vector2(f.x + 8 + (i % 3) * 160, f.y + 14 + (i / 3) * 165); }   // 밭 한 칸 150
        static bool Fixed(int x, int y) => y >= RiverRow || (y <= 4 && x >= 6 && x <= 11);

        // ================================================================= 화면 세우기
        void ShowDay(string tab)
        {
            playing = false; overlay.gameObject.SetActive(false); bigMap.gameObject.SetActive(false); fishState = 0;
            if (dayRoot == null) { dayRoot = Box(root, 0, 0, 1080, 1920, DayBg, "day"); dayRoot.GetComponent<Image>().raycastTarget = true; }
            dayRoot.SetSiblingIndex(overlay.GetSiblingIndex()); dayRoot.gameObject.SetActive(true);
            if (tab != "home") editMode = "";
            dayTab = tab; Clear(dayRoot); dayPanel = null; popup = null; critters.Clear(); cropViews.Clear(); riverWaves.Clear();
            BuildFarm();
            // 위: 날짜, 골드, 깊이
            var top = Box(dayRoot, 0, 0, 1080, ViewTop, new Color(.98f, .95f, .88f, .96f), "top");
            Text(top, $"{day}일째 낮", 40, 26, 600, 80, 64, Gold, true);
            Text(top, $"미로 깊이 {escapes + 1} · 영웅 {roster.Count}명", 42, 110, 700, 44, 30, Dim);
            var gi = Icon("gold"); if (gi != null) { var g = Box(top, 690, 40, 64, 64, Color.white); g.GetComponent<Image>().sprite = gi; }
            Text(top, $"{gold:N0}", 760, 36, 280, 76, 56, Ink, true, TextAlignmentOptions.Right);
            Box(top, 0, ViewTop - 4, 1080, 4, Line_);
            if (editMode != "") { BuildEditUi(); dayToast = Text(dayRoot, "", 0, 1660, 1080, 60, 34, Color.white, true, TextAlignmentOptions.Center); dayToast.outlineWidth = .25f; dayToast.outlineColor = new Color32(50, 40, 25, 255); PlaceFarm(); return; }
            // 아래: 영웅, 가방, 미로, 잠자기, 꾸미기
            var bar = Box(dayRoot, 0, 1740, 1080, 180, new Color(.98f, .95f, .88f, .96f), "bar");
            Box(bar, 0, 0, 1080, 4, Line_);
            (string id, string name, string icon, System.Action act)[] bs =
            {
                ("heroes", "영웅", "sword", () => ShowDay("heroes")), ("bag", "가방", "seed", () => ShowDay("bag")),
                ("gate", "미로", "torch", () => WalkTo(Door(GateR), GatePopup)), ("house", "잠자기", "house", () => WalkTo(Door(ObjR("house")), HousePopup)),
                ("edit", "꾸미기", "seed", () => { editMode = "move"; ShowDay("home"); }),
            };
            for (int i = 0; i < bs.Length; i++)
            {
                var (id, name, ic, act) = bs[i]; float w = 1080f / bs.Length;
                var b = Box(bar, i * w, 4, w, 176, new Color(0, 0, 0, 0), "btn"); b.GetComponent<Image>().raycastTarget = true;
                IconAt(b, ic, w / 2 - 42, 14, 84);
                Text(b, name, 0, 104, w, 56, 36, Ink, true, TextAlignmentOptions.Center);
                b.gameObject.AddComponent<Button>().onClick.AddListener(() => { Sfx("tap", .4f); act(); });
            }
            dayToast = Text(dayRoot, "", 0, 1660, 1080, 60, 34, Color.white, true, TextAlignmentOptions.Center); dayToast.outlineWidth = .25f; dayToast.outlineColor = new Color32(50, 40, 25, 255);
            switch (tab)
            {
                case "heroes": OpenPanel("영웅", HeroesTab); break;
                case "animals": OpenPanel("가축", AnimalsTab); break;
                case "fish": OpenPanel("강가", FishTab); break;
                case "bag": OpenPanel("가방", BagTab); break;
                case "shop": OpenShop(); break;
                case "seed": SeedPopup(0); break;
                case "house": HousePopup(); break;
                case "gate": GatePopup(); break;
                case "morning": showMorning = true; break;
            }
            if (showMorning && tab is "home" or "morning") { showMorning = false; MorningCard(); }
        }

        void Toast(string s) { if (dayToast == null) return; dayToast.text = s; toastUntil = Time.time + 2.2f; }

        /// <summary>농장 한 장면: 풀밭, 길, 건물, 밭, 연못, 울타리, 가축, 농부.</summary>
        void BuildFarm()
        {
            farmView = Box(dayRoot, 0, ViewTop, 1080, ViewHgt, Hex("#7cc35a"), "farmview"); farmView.gameObject.AddComponent<RectMask2D>();
            farmView.GetComponent<Image>().raycastTarget = true;
            var pan = farmView.gameObject.AddComponent<FarmPan>();
            pan.drag = dy => { if (editMode == "") farmScroll = Mathf.Clamp(farmScroll + dy, 0, WorldH - ViewHgt); };
            pan.paint = sp => { if (editMode is "path" or "erase") PaintAt(sp); };
            pan.tap = sp =>
            {
                if (editMode is "path" or "erase") { PaintAt(sp); return; }
                if (editMode != "") return;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(farmWorld, sp, null, out var lp); WalkTo(new Vector2(lp.x, -lp.y), null);
            };
            farmWorld = Box(farmView, 0, 0, 1080, WorldH, new Color(0, 0, 0, 0), "world");
            // 풀밭 (작은 그림을 반복)
            var grass = Resources.Load<Texture2D>("Art/farm/grass");
            if (grass != null)
            {
                grass.filterMode = FilterMode.Point; grass.wrapMode = TextureWrapMode.Repeat;
                var gi = new GameObject("grass", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); var gr = gi.rectTransform; gr.SetParent(farmWorld, false);
                gr.anchorMin = gr.anchorMax = new Vector2(0, 1); gr.pivot = new Vector2(0, 1); gr.anchoredPosition = Vector2.zero; gr.sizeDelta = new Vector2(1080, WorldH);
                gi.texture = grass; gi.uvRect = new Rect(0, 0, 1080f / (grass.width * 2), WorldH / (grass.height * 2)); gi.raycastTarget = false;
            }
            // 풀 무늬: 그림 대신 작은 풀포기와 꽃을 흩뿌림 (자리는 늘 같게)
            var rng = new System.Random(5);
            for (int i = 0; i < 140; i++)
            {
                float x = rng.Next(0, 1060), y = rng.Next(0, (int)WorldH - 20); int kind = rng.Next(0, 10);
                if (kind < 7) { Box(farmWorld, x, y, 6, 14, Hex("#5fa548")); Box(farmWorld, x + 8, y - 4, 6, 18, Hex("#6fb855")); Box(farmWorld, x + 16, y + 2, 6, 12, Hex("#5fa548")); }
                else Box(farmWorld, x, y, 10, 10, kind == 7 ? Hex("#fff3a8") : kind == 8 ? Hex("#ffc6d9") : Color.white);
            }
            // 강 (낚시터): 맨 아래, 물결이 흐름
            Box(farmWorld, 0, RiverR.y - 24, 1080, 30, Hex("#e2cf9a"));   // 모래 둔치
            Box(farmWorld, 0, RiverR.y, 1080, RiverR.height, Hex("#4fa3d8"));
            Box(farmWorld, 0, RiverR.y, 1080, 16, Hex("#3a86bd"));
            riverWaves.Clear();
            for (int k = 0; k < 26; k++) { var w = Box(farmWorld, (k * 173) % 1080, RiverR.y + 30 + (k * 37) % (RiverR.height - 50), 46, 6, Hex("#a9d8f2")); riverWaves.Add(w); }
            Prop("bush", 40, RiverR.y - 70, 80); Prop("bush", 960, RiverR.y - 64, 70);
            // 나루 (여기서 낚시)
            var dock = Box(farmWorld, Dock.x - 70, RiverR.y - 10, 140, 120, Hex("#a87a4a"), "dock");
            for (int k = 0; k < 4; k++) Box(dock, 0, 10 + k * 28, 140, 4, Hex("#7a5232"));
            dock.GetComponent<Image>().raycastTarget = true; dock.gameObject.AddComponent<Button>().onClick.AddListener(() => WalkTo(Dock, () => ShowDay("fish")));
            var water = Box(farmWorld, 0, RiverR.y + 120, 1080, RiverR.height - 120, new Color(0, 0, 0, 0), "river"); water.GetComponent<Image>().raycastTarget = true;
            water.gameObject.AddComponent<Button>().onClick.AddListener(() => WalkTo(Dock, () => ShowDay("fish")));
            // 길 (칸마다, 이웃이 없는 쪽만 테두리)
            pathLayer = Box(farmWorld, 0, 0, 1080, WorldH, new Color(0, 0, 0, 0), "paths"); pathLayer.GetComponent<Image>().raycastTarget = false;
            DrawPaths();
            // 미로 입구 옆 나무 (고정 자리)
            Prop("pine", 30, 10, 170); Prop("tree", 190, 90, 150); Prop("pine", 760, 0, 170); Prop("tree", 900, 100, 160);
            // 텃밭
            var fr = ObjR("field");
            Rounded(Box(farmWorld, fr.x, fr.y, fr.width, fr.height, new Color(.45f, .3f, .15f, .18f), "fieldbg"));
            for (int i = 0; i < plots.Count; i++)
            {
                var p0 = PlotPos(i); int ii = i;
                var soil = Prop("soil", p0.x, p0.y, 150, () => WalkTo(p0 + new Vector2(75, 160), () => PlotAction(ii)));
                if (soil.GetComponent<Image>().sprite == null) soil.GetComponent<Image>().color = Hex("#8a6038");
                var crop = Box(soil, 15, -10, 120, 120, Color.white, "crop"); crop.GetComponent<Image>().preserveAspect = true; crop.GetComponent<Image>().raycastTarget = false;
                cropViews.Add((crop, i));
            }
            DrawCrops();
            // 건물
            Prop("gate", GateR.x + 30, GateR.y, 300, () => WalkTo(Door(GateR), GatePopup));
            var hr = ObjR("house"); Prop("house", hr.x, hr.y, hr.width, () => WalkTo(Door(hr), HousePopup));
            var sr = ObjR("shop"); Prop("shop", sr.x, sr.y, sr.width, () => WalkTo(Door(sr), OpenShop));
            var br = ObjR("barn"); Prop("barn", br.x, br.y, br.width, () => WalkTo(Door(br), () => ShowDay("animals")));
            // 목장 울타리
            var pr = ObjR("pen");
            Box(farmWorld, pr.x + 10, pr.y + 10, pr.width - 20, pr.height - 20, new Color(.35f, .55f, .2f, .18f), "penbg");
            for (float x = pr.x + 4; x < pr.xMax - 60; x += 100) { FenceAt(x, pr.y + 4); FenceAt(x, pr.yMax - 56); }
            for (float y = pr.y + 4; y < pr.yMax - 50; y += 52) { Box(farmWorld, pr.x + 4, y, 14, 46, Hex("#8a6038")); Box(farmWorld, pr.xMax - 18, y, 14, 46, Hex("#8a6038")); }
            // 가축: 목장 안을 돌아다님 (개는 농장 어디든)
            foreach (var a in animals)
            {
                float size = a.kind switch { "chicken" => 84, "pig" => 104, "cow" => 140, "dog" => 92, _ => 116 };
                var area = a.kind == "dog" ? new Rect(60, 320, 960, 1400) : new Rect(pr.x + 24, pr.y + 30, Mathf.Max(10, pr.width - 48 - size), Mathf.Max(10, pr.height - 80 - size));
                var start = new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
                var rt = Box(farmWorld, start.x, start.y, size, size, Color.white, a.kind); var im = rt.GetComponent<Image>(); im.sprite = Icon(a.kind); im.preserveAspect = true; im.raycastTarget = true;
                if (a.kind == "glowsheep") im.color = new Color(.85f, .95f, 1f);
                rt.pivot = new Vector2(.5f, 0); rt.gameObject.AddComponent<Button>().onClick.AddListener(() => WalkTo(Door(br), () => ShowDay("animals")));
                critters.Add((rt, start, start, Random.Range(0f, 2f), a.kind == "chicken" ? 90 : a.kind == "dog" ? 140 : 55, area, im));
            }
            // 농부
            // 내 캐릭터 = 대표 영웅 (영웅이 없으면 아무도 안 걸음)
            farmer = Box(farmWorld, 0, 0, 132, 156, Color.white, "farmer"); var fi = farmer.GetComponent<Image>(); fi.preserveAspect = true; fi.raycastTarget = false;
            farmerFrames = Leader != null ? Frames(Leader.def.Id) : null; fi.sprite = farmerFrames?[0]; farmer.gameObject.SetActive(farmerFrames != null);
            Box(farmer, 26, 140, 80, 18, new Color(0, 0, 0, .25f)).SetAsFirstSibling();
            farmer.pivot = new Vector2(.5f, 0); farmerTo = farmerPos; onArrive = null;
            PlaceFarm();
        }

        void DrawPaths()
        {
            Clear(pathLayer);
            Color pathC = Hex("#d9b77e"), edge = Hex("#c49e66");
            foreach (int c in pathCells)
            {
                int x = c % Cols, y = c / Cols; float px = x * Cell, py = y * Cell;
                Box(pathLayer, px, py, Cell, Cell, pathC, "path");
                if (y == 0 || !pathCells.Contains(c - Cols)) Box(pathLayer, px, py, Cell, 5, edge);
                if (!pathCells.Contains(c + Cols)) Box(pathLayer, px, py + Cell - 5, Cell, 5, edge);
                if (x == 0 || !pathCells.Contains(c - 1)) Box(pathLayer, px, py, 5, Cell, edge);
                if (x == Cols - 1 || !pathCells.Contains(c + 1)) Box(pathLayer, px + Cell - 5, py, 5, Cell, edge);
            }
        }

        // ================================================================= 꾸미기: 건물 옮기기, 길 깔기·지우기
        Vector2Int CellAt(Vector2 screen) { RectTransformUtility.ScreenPointToLocalPointInRectangle(farmWorld, screen, null, out var lp); return new Vector2Int(Mathf.FloorToInt(lp.x / Cell), Mathf.FloorToInt(-lp.y / Cell)); }

        void PaintAt(Vector2 screen)
        {
            var c = CellAt(screen); if (c.x < 0 || c.y < 0 || c.x >= Cols || c.y >= Rows) return;
            int k = c.y * Cols + c.x; bool changed = false;
            if (editMode == "path") { if (!Fixed(c.x, c.y) && OccupiedBy(c.x, c.y) == null && pathCells.Add(k)) changed = true; }
            else if (editMode == "erase") changed = pathCells.Remove(k);
            if (changed) { DrawPaths(); Sfx("tap", .25f); }
        }

        void BuildEditUi()
        {
            farmWorld.localScale = new Vector3(EditScale, EditScale, 1);
            // 격자와 고정 자리
            var grid = Box(farmWorld, 0, 0, 1080, WorldH, new Color(0, 0, 0, 0), "grid"); grid.GetComponent<Image>().raycastTarget = false;
            for (int x = 1; x < Cols; x++) Box(grid, x * Cell - 1, 0, 2, RiverRow * Cell, new Color(1, 1, 1, .25f));
            for (int y = 1; y < RiverRow; y++) Box(grid, 0, y * Cell - 1, 1080, 2, new Color(1, 1, 1, .25f));
            Box(grid, 6 * Cell, 0, 6 * Cell, 5 * Cell, new Color(.9f, .3f, .3f, .18f));
            // 옮길 수 있는 것: 테두리와 이름표, 끌어서 옮김
            if (editMode == "move")
                foreach (var m in Movables)
                {
                    var r = ObjR(m.id); string id = m.id;
                    var h = Box(farmWorld, r.x, r.y, r.width, r.height, new Color(1, 1, 1, .12f), "handle"); h.GetComponent<Image>().raycastTarget = true;
                    var line = new Color(1f, .85f, .3f, .95f);
                    Box(h, 0, 0, r.width, 6, line); Box(h, 0, r.height - 6, r.width, 6, line); Box(h, 0, 0, 6, r.height, line); Box(h, r.width - 6, 0, 6, r.height, line);
                    var tag = Rounded(Box(h, 10, 10, 150, 56, new Color(.2f, .15f, .1f, .75f))); Text(tag, m.name, 0, 0, 150, 56, 32, Color.white, true, TextAlignmentOptions.Center);
                    var d = h.gameObject.AddComponent<DragItem>(); Vector2Int grab = default, at = objPos[id];
                    d.begin = e => { grab = CellAt(e.position) - objPos[id]; h.SetAsLastSibling(); };
                    d.drag = e =>
                    {
                        at = CellAt(e.position) - grab; h.anchoredPosition = new Vector2(at.x * Cell, -at.y * Cell);
                        h.GetComponent<Image>().color = CanPlace(id, at) ? new Color(.3f, 1f, .3f, .3f) : new Color(1f, .2f, .2f, .35f);
                    };
                    d.end = e =>
                    {
                        if (CanPlace(id, at))
                        {
                            objPos[id] = at; var mm = Movables.First(x => x.id == id);
                            for (int x = at.x; x < at.x + mm.w; x++) for (int y = at.y; y < at.y + mm.h; y++) pathCells.Remove(y * Cols + x);   // 건물 밑의 길은 걷음
                            Sfx("drop", .5f); SaveGame();
                        }
                        else { Toast("겹치거나 밖이라 놓을 수 없어요"); Sfx("tap", .4f); }
                        ShowDay("home");
                    };
                    d.click = () => Toast($"{m.name}을(를) 끌어서 옮겨요");
                }
            // 아래 도구 막대
            var bar = Box(dayRoot, 0, 1740, 1080, 180, new Color(.98f, .95f, .88f, .98f), "editbar"); bar.GetComponent<Image>().raycastTarget = true;
            Box(bar, 0, 0, 1080, 4, Line_);
            (string mode, string name)[] tools = { ("move", "건물 옮기기"), ("path", "길 깔기"), ("erase", "길 지우기"), ("", "다 했어요") };
            for (int i = 0; i < tools.Length; i++)
            {
                var (mode, name) = tools[i]; bool on = mode == editMode && mode != "";
                Btn(bar, name, 20 + i * 265, 30, 245, 120, () => { if (mode == "") SaveGame(); editMode = mode; ShowDay("home"); }, mode == "" ? Hex("#f2a83f") : on ? Hex("#f2c14e") : Sky2, 34);
            }
            var hint = Rounded(Box(dayRoot, 40, ViewTop + 10, 1000, 70, new Color(.2f, .15f, .1f, .75f), "hint"));
            Text(hint, editMode == "move" ? "건물을 끌어서 옮겨요 · 길 위에 놓으면 그 밑의 길은 걷혀요" : editMode == "path" ? "누르거나 끌어서 길을 깔아요" : "누르거나 끌어서 길을 지워요", 0, 0, 1000, 70, 30, Color.white, true, TextAlignmentOptions.Center);
        }

        RectTransform Prop(string name, float x, float y, float w, System.Action tap = null, float h = -1)
        {
            if (h < 0) h = w;
            var rt = Box(farmWorld, x, y, w, h, Color.white, name); var im = rt.GetComponent<Image>(); im.sprite = FarmArt(name); im.preserveAspect = true;
            if (im.sprite == null) im.color = new Color(0, 0, 0, 0);
            if (tap != null) { im.raycastTarget = true; rt.gameObject.AddComponent<Button>().onClick.AddListener(() => { Sfx("tap", .3f); tap(); }); }
            return rt;
        }
        void FenceAt(float x, float y)
        {
            var sp = FarmArt("fence");
            if (sp != null) { var f = Box(farmWorld, x, y, 104, 52, Color.white, "fence"); f.GetComponent<Image>().sprite = sp; return; }
            Box(farmWorld, x, y + 12, 100, 10, Hex("#8a6038")); Box(farmWorld, x, y + 32, 100, 10, Hex("#8a6038"));
            Box(farmWorld, x, y, 14, 52, Hex("#6b4a2b")); Box(farmWorld, x + 50, y, 14, 52, Hex("#6b4a2b"));
        }
        static Vector2 Door(Rect r) => new(r.center.x, r.yMax + 10);

        readonly Dictionary<string, Sprite> farmArt = new();
        Sprite FarmArt(string id)
        {
            if (farmArt.TryGetValue(id, out var s)) return s;
            var t = Resources.Load<Texture2D>("Art/farm/" + id);
            if (t != null) { t.filterMode = FilterMode.Point; s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), Vector2.one * .5f, 100); }
            return farmArt[id] = s;
        }

        /// <summary>밭 위 작물 모습: 새싹 → 자라는 중 → 다 자람 (통통 튐).</summary>
        void DrawCrops()
        {
            foreach (var (rt, i) in cropViews)
            {
                var p = plots[i]; var im = rt.GetComponent<Image>();
                if (p.crop == "") { im.enabled = false; continue; }
                var cd = Crops.First(c => c.id == p.crop); float grow = 1 - p.daysLeft / (float)cd.days;
                im.enabled = true;
                im.sprite = p.daysLeft <= 0 ? (FarmArt(p.crop + "2") ?? Icon(p.crop)) : grow < .5f ? Icon("sprout") : (FarmArt(p.crop + "1") ?? Icon("sprout"));
                float k = p.daysLeft <= 0 ? 1 : grow < .5f ? .55f : .8f; rt.localScale = new Vector3(k, k, 1);
            }
        }

        // ================================================================= 걷기와 움직임
        void WalkTo(Vector2 to, System.Action arrive)
        {
            if (popup != null) { Destroy(popup.gameObject); popup = null; }
            farmerTo = new Vector2(Mathf.Clamp(to.x, 60, 1020), Mathf.Clamp(to.y, 160, WorldH - 20)); onArrive = arrive;
            if ((farmerTo - farmerPos).magnitude < 8 || farmerFrames == null) { farmerPos = farmerTo; onArrive = null; arrive?.Invoke(); }
        }

        void PlaceFarm()
        {
            if (farmWorld == null) return;
            farmWorld.anchoredPosition = editMode != "" ? new Vector2((1080 - 1080 * EditScale) / 2, 0) : new Vector2(0, farmScroll);
            farmer.anchoredPosition = new Vector2(farmerPos.x, -farmerPos.y);
        }

        /// <summary>매 프레임 (농장): 농부 걷기, 가축 돌아다니기, 작물 흔들림.</summary>
        void FarmTick()
        {
            if (farmWorld == null || !dayRoot.gameObject.activeSelf) return;
            float dt = Time.deltaTime;
            var d = farmerTo - farmerPos;
            if (d.magnitude > 4)
            {
                farmerPos = Vector2.MoveTowards(farmerPos, farmerTo, 460 * dt); walkT += dt;
                if (Mathf.Abs(d.x) > 6) farmerFace = Mathf.Sign(d.x);
                // 농부가 화면 밖으로 가면 따라 내려감
                float sy = farmerPos.y - farmScroll; if (sy > ViewHgt - 120) farmScroll = Mathf.Min(WorldH - ViewHgt, farmerPos.y - ViewHgt + 120); if (sy < 200) farmScroll = Mathf.Max(0, farmerPos.y - 200);
                if ((farmerTo - farmerPos).magnitude <= 4) { farmerPos = farmerTo; var a = onArrive; onArrive = null; a?.Invoke(); }
            }
            else walkT = 0;
            if (farmerFrames != null) farmer.GetComponent<Image>().sprite = farmerFrames[walkT > 0 ? (int)(walkT * 8) % 2 : (int)(Time.time * 2.2f) % 2];
            float bob = walkT > 0 ? Mathf.Abs(Mathf.Sin(walkT * 14)) * 10 : Mathf.Sin(Time.time * 2) * 1.5f;
            farmer.localScale = new Vector3(farmerFace, 1 + (walkT > 0 ? 0 : Mathf.Sin(Time.time * 2) * .02f), 1);
            farmer.anchoredPosition = new Vector2(farmerPos.x, -(farmerPos.y - bob));
            farmer.SetAsLastSibling();
            farmWorld.anchoredPosition = editMode != "" ? new Vector2((1080 - 1080 * EditScale) / 2, 0) : new Vector2(0, farmScroll);
            for (int k = 0; k < riverWaves.Count; k++) if (riverWaves[k] != null) { var p = riverWaves[k].anchoredPosition; p.x += dt * (30 + k % 3 * 12); if (p.x > 1080) p.x -= 1130; riverWaves[k].anchoredPosition = p; }
            // 가축
            for (int i = 0; i < critters.Count; i++)
            {
                var c = critters[i];
                if (c.rt == null) continue;
                var to = c.to - c.pos;
                if (to.magnitude < 3)
                {
                    c.wait -= dt;
                    if (c.wait <= 0) { c.to = new Vector2(Random.Range(c.area.xMin, c.area.xMax), Random.Range(c.area.yMin, c.area.yMax)); c.wait = Random.Range(1.2f, 4f); }
                }
                else c.pos = Vector2.MoveTowards(c.pos, c.to, c.speed * dt);
                bool moving = (c.to - c.pos).magnitude >= 3;
                float hop = moving ? Mathf.Abs(Mathf.Sin(Time.time * 10 + i)) * 8 : 0;
                float face = Mathf.Abs(to.x) > 2 ? Mathf.Sign(to.x) : Mathf.Sign(c.rt.localScale.x);   // 그림은 오른쪽을 봄
                float graze = moving ? 1 : 1 + Mathf.Sin(Time.time * 3 + i) * .03f;
                c.rt.localScale = new Vector3(face, graze, 1);
                c.rt.anchoredPosition = new Vector2(c.pos.x + c.rt.sizeDelta.x / 2, -(c.pos.y + c.rt.sizeDelta.y - hop));
                critters[i] = c;
            }
            // 다 자란 작물은 살랑
            foreach (var (rt, i) in cropViews)
                if (plots[i].crop != "" && plots[i].daysLeft <= 0) rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 2.4f + i) * 4);
        }

        // ================================================================= 장소에서 하는 일
        void PlotAction(int i)
        {
            var p = plots[i];
            if (p.crop == "") { SeedPopup(i); return; }
            if (p.daysLeft > 0) { Toast($"{ItemName(p.crop)} · {p.daysLeft}일 더 기다려요"); return; }
            int n = p.crop == "pumpkin" ? Random.Range(1, 3) : Random.Range(2, 4);
            Add(items, p.crop, n); Toast($"{ItemName(p.crop)} {n}개 거뒀어요"); Sfx("drop", .6f);
            var pos = PlotPos(i); FlyIcon(p.crop, pos + new Vector2(75, 40));
            p.crop = ""; SaveGame(); DrawCrops();
        }

        void FlyIcon(string id, Vector2 at)
        {
            var sp = Icon(id); if (sp == null) return;
            var rt = Box(farmWorld, at.x - 40, at.y - 40, 80, 80, Color.white, "fly"); rt.GetComponent<Image>().sprite = sp;
            StartCoroutine(Fly(rt));
        }
        System.Collections.IEnumerator Fly(RectTransform rt)
        {
            var g = rt.gameObject.AddComponent<CanvasGroup>(); var a = rt.anchoredPosition;
            for (float t = 0; t < .8f; t += Time.deltaTime) { if (rt == null) yield break; rt.anchoredPosition = a + new Vector2(0, 160 * t); g.alpha = 1 - t / .8f; yield return null; }
            if (rt != null) Destroy(rt.gameObject);
        }

        /// <summary>작은 말풍선 창 (농장 아래쪽).</summary>
        RectTransform Popup(float h, string title)
        {
            if (popup != null) Destroy(popup.gameObject);
            popup = Rounded(Box(dayRoot, 40, 1720 - h, 1000, h, Card, "popup")); popup.GetComponent<Image>().raycastTarget = true;
            Box(popup, 0, 0, 1000, 8, Gold);
            Text(popup, title, 36, 24, 800, 56, 40, Ink, true);
            var x = Rounded(Box(popup, 900, 20, 76, 64, Hex("#ece0c4"), "close")); x.GetComponent<Image>().raycastTarget = true;
            Text(x, "×", 0, 0, 76, 64, 44, Dim, true, TextAlignmentOptions.Center);
            x.gameObject.AddComponent<Button>().onClick.AddListener(() => { Destroy(popup.gameObject); popup = null; });
            return popup;
        }

        void SeedPopup(int plot)
        {
            var p = Popup(420, $"{plot + 1}번 밭에 무엇을 심을까요?");
            for (int k = 0; k < Crops.Length; k++)
            {
                var cd = Crops[k]; string sid = "seed_" + cd.id; int have = Count(sid);
                var c = Rounded(Box(p, 30 + k * 240, 100, 220, 290, have > 0 ? DayBg : Hex("#e6dccb"), "seed")); c.GetComponent<Image>().raycastTarget = true;
                IconAt(c, cd.id, 50, 14, 120);
                Text(c, cd.name, 0, 140, 220, 46, 34, Ink, true, TextAlignmentOptions.Center);
                Text(c, $"씨앗 {have}개 · {cd.days}일", 0, 190, 220, 36, 26, have > 0 ? Dim : Red, false, TextAlignmentOptions.Center);
                Text(c, Foods.TryGetValue(cd.id, out var fe) ? StatText(fe.stat, fe.amt) : "", 0, 230, 220, 34, 22, Green_, false, TextAlignmentOptions.Center);
                c.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (Count(sid) <= 0) { Toast("씨앗이 없어요 · 상점에서 사요"); return; }
                    Add(items, sid, -1); plots[plot].crop = cd.id; plots[plot].daysLeft = cd.days;
                    Sfx("tap", .6f); SaveGame(); Destroy(popup.gameObject); popup = null; DrawCrops(); Toast($"{cd.name}을(를) 심었어요");
                });
            }
        }

        void HousePopup()
        {
            var p = Popup(470, "우리 집");
            Btn(p, "영웅 보기", 30, 110, 460, 130, () => ShowDay("heroes"), Sky2, 40);
            Btn(p, "가방 보기", 510, 110, 460, 130, () => ShowDay("bag"), Sky2, 40);
            Btn(p, "잠자기 · 다음 날로", 30, 270, 940, 130, () => { Sfx("tap", .5f); NextDay(); showMorning = true; ShowDay("home"); }, Hex("#f2c14e"), 42);
            restartArmed = false;
            var r = Text(p, "처음부터", 760, 418, 220, 40, 24, Dim, false, TextAlignmentOptions.Right); r.raycastTarget = true;
            r.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (!restartArmed) { restartArmed = true; Toast("한 번 더 누르면 모든 기록이 지워져요"); return; }
                PlayerPrefs.DeleteKey(SaveKey); NewGame(); showMorning = true; ShowDay("home");
            });
        }
        bool restartArmed;

        void GatePopup()
        {
            bool can = roster.Count > 0;
            var p = Popup(420, "미로 입구");
            Text(p, can ? $"밤이 되면 문이 열려요 · 깊이 {escapes + 1}\n살아남은 영웅은 돌아오고, 쓰러진 영웅은 떠나요" : "함께 갈 영웅이 없어요 · 내일 새 영웅이 와요", 36, 96, 930, 110, 30, Dim);
            Btn(p, can ? "밤 · 미로로 들어가기" : "들어갈 수 없어요", 30, 240, 940, 140, () =>
            {
                if (!can) return;
                night = escapes + 1; dayRoot.gameObject.SetActive(false); DefaultParty(); NewNight(); StartCard();
            }, can ? Hex("#f2a83f") : Hex("#ddd3bd"), 44);
        }

        /// <summary>아침 소식: 새 영웅과 밤사이 일.</summary>
        void MorningCard()
        {
            var p = Popup(dayLog.Count * 52 + (arrivedToday != null ? 420 : 160), $"{day}일째 아침");
            float y = 100;
            var h = arrivedToday != null ? roster.FirstOrDefault(x => x.def.Id == arrivedToday) : null;
            if (h != null)
            {
                var c = Rounded(Box(p, 30, y, 940, 250, DayBg));
                Face(c, h.def.Id, 20, 10, 200, 230);
                Text(c, "새 영웅이 찾아왔어요", 240, 30, 680, 46, 30, Dim, true);
                Text(c, h.def.Name, 240, 80, 680, 80, 64, Ink, true);
                Text(c, $"{Names.Of(h.def.Job)} · {(h.def.Ranged ? "뒤에서" : "앞에서")} · 궁극기 {h.def.Ultimate?.Name}", 240, 170, 680, 44, 28, Dim);
                y += 280;
            }
            foreach (var line in dayLog.Where(l => h == null || !l.Contains(h.def.Name))) { Text(p, "· " + line, 40, y, 920, 46, 30, Ink); y += 52; }
        }

        // ================================================================= 창 (영웅·가축·연못·가방)
        void OpenPanel(string title, System.Action build)
        {
            dayPanel = Box(dayRoot, 0, 0, 1080, 1920, DayBg, "panel"); dayPanel.GetComponent<Image>().raycastTarget = true;
            Text(dayPanel, title, 40, 40, 700, 90, 64, Gold, true);
            Btn(dayPanel, "농장으로", 760, 40, 280, 100, () => ShowDay("home"), Hex("#ece0c4"), 36);
            Box(dayPanel, 0, 176, 1080, 4, Line_);
            dayBody = Box(dayPanel, 0, 180, 1080, 1540, new Color(0, 0, 0, 0), "body");
            build();
            dayToast = Text(dayPanel, "", 0, 1760, 1080, 60, 34, Ink, true, TextAlignmentOptions.Center);
        }

        void BagTab()
        {
            var list = items.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key.StartsWith("seed_") ? 0 : Foods.ContainsKey(kv.Key) ? 1 : 2).ToList();
            if (list.Count == 0) { Text(dayBody, "가방이 비었어요", 0, 500, 1080, 100, 40, Dim, true, TextAlignmentOptions.Center); return; }
            for (int k = 0; k < list.Count; k++)
            {
                var (id, n) = (list[k].Key, list[k].Value); float x = 60 + (k % 4) * 244, y = 30 + (k / 4) * 250;
                var c = Rounded(Box(dayBody, x, y, 228, 234, Card, "item"));
                IconAt(c, id.StartsWith("seed_") ? "seed" : id, 54, 12, 120);
                if (id.StartsWith("seed_")) IconAt(c, id.Substring(5), 140, 90, 56);
                Text(c, $"×{n}", 150, 10, 70, 40, 30, Ink, true, TextAlignmentOptions.Right);
                Text(c, ItemName(id), 0, 140, 228, 44, 30, Ink, true, TextAlignmentOptions.Center);
                string sub = Foods.TryGetValue(id, out var fe) ? StatText(fe.stat, fe.amt) : SellPrice.TryGetValue(id, out var pr) ? $"{pr}골드에 팔림" : id == "torch" ? "미로 시간 +20초" : "";
                Text(c, sub, 0, 186, 228, 36, 22, fe.amt > 0 ? Green_ : Dim, false, TextAlignmentOptions.Center);
            }
        }

        // ================================================================= 상점 (가게 안: 주인, 진열대, 물건 칸, 고른 물건)
        string shopMode = "buy", shopPick; int shopQty = 1; TextMeshProUGUI shopTalk;
        static readonly string[] Greet = { "어서 와요! 오늘 씨앗이 싱싱해요", "미로에 가기 전엔 횃불 하나 챙겨요", "좋은 물건 있으면 비싸게 쳐 줄게요", "가축은 밀이나 당근을 좋아해요" };

        sealed class Ware { public string id, name, desc, icon; public int price, have; public System.Action give; }
        List<Ware> Wares()
        {
            var list = new List<Ware>();
            if (shopMode == "buy")
            {
                foreach (var c in Crops) { var cc = c; list.Add(new Ware { id = "seed_" + c.id, name = $"{c.name} 씨앗", desc = $"{c.days}일이면 다 자라요 · " + (Foods.TryGetValue(c.id, out var fe) ? $"먹으면 {StatText(fe.stat, fe.amt)}" : ""), icon = c.id, price = c.seedPrice, have = Count("seed_" + c.id), give = () => Add(items, "seed_" + cc.id, 1) }); }
                list.Add(new Ware { id = "torch", name = "횃불", desc = "들고 가면 그날 밤 미로 시간 +20초", icon = "torch", price = TorchPrice, have = Count("torch"), give = () => Add(items, "torch", 1) });
                foreach (var a in AnimalDefs.Where(a => a.price > 0 && !(a.id == "dog" && HasDog)))
                {
                    var aa = a;
                    list.Add(new Ware { id = a.id, name = a.name, desc = a.id == "dog" ? "미로에서 출구 쪽을 짖어 알려 줘요 (한 마리만)" : $"{ItemName(a.product)}을(를) {(a.every == 1 ? "매일" : $"{a.every}일마다")} 내놓아요", icon = a.id, price = a.price, have = animals.Count(x => x.kind == a.id), give = () => animals.Add(new Animal { kind = aa.id }) });
                }
            }
            else
                foreach (var kv in items.Where(kv => SellPrice.ContainsKey(kv.Key) && kv.Value > 0).OrderByDescending(kv => SellPrice[kv.Key]))
                { var id = kv.Key; list.Add(new Ware { id = id, name = ItemName(id), desc = Foods.TryGetValue(id, out var fe) ? $"먹이면 {StatText(fe.stat, fe.amt)} · 팔면 {SellPrice[id]}골드" : $"팔면 {SellPrice[id]}골드", icon = id, price = SellPrice[id], have = kv.Value, give = () => Add(items, id, -1) }); }
            return list;
        }

        void OpenShop()
        {
            dayTab = "shop";
            if (dayPanel != null) Destroy(dayPanel.gameObject);
            dayPanel = Box(dayRoot, 0, 0, 1080, 1920, Hex("#5a3d28"), "shop"); dayPanel.GetComponent<Image>().raycastTarget = true;
            // 가게 안 그림과 주인
            var bgT = Resources.Load<Texture2D>("Art/farm/store");
            var scene = Box(dayPanel, 0, 0, 1080, 700, Hex("#a8774a"), "store");
            if (bgT != null) { bgT.filterMode = FilterMode.Point; var im = scene.GetComponent<Image>(); im.sprite = Sprite.Create(bgT, new Rect(0, 0, bgT.width, bgT.height), Vector2.one * .5f); }
            var m = Box(scene, 380, 250, 330, 330, Color.white, "merchant"); var mi = m.GetComponent<Image>(); mi.sprite = FarmArt("merchant") ?? Frames("bard")[0]; mi.preserveAspect = true;
            Box(scene, 0, 560, 1080, 140, Hex("#8a5a34"));   // 계산대
            Box(scene, 0, 560, 1080, 14, Hex("#b07a48"));
            var bub = Rounded(Box(scene, 40, 40, 560, 170, Card, "talk"));
            shopTalk = Text(bub, Greet[Random.Range(0, Greet.Length)], 30, 20, 500, 130, 34, Ink, true);
            var tail = Box(bub, 420, 160, 40, 40, Card); tail.localRotation = Quaternion.Euler(0, 0, 45);
            Text(scene, "잡화점", 40, 590, 400, 90, 60, Hex("#fff3d6"), true);
            // 골드와 나가기
            var gp = Rounded(Box(scene, 640, 40, 400, 96, new Color(0, 0, 0, .45f), "gold"));
            var gi = Icon("gold"); if (gi != null) { var g = Box(gp, 18, 16, 64, 64, Color.white); g.GetComponent<Image>().sprite = gi; }
            Text(gp, $"{gold:N0}", 90, 10, 290, 76, 52, Hex("#ffe08a"), true, TextAlignmentOptions.Right);
            Btn(scene, "나가기", 760, 590, 280, 90, () => ShowDay("home"), Hex("#ece0c4"), 36);
            // 사기·팔기
            Btn(dayPanel, "사기", 40, 720, 490, 100, () => { shopMode = "buy"; shopPick = null; shopQty = 1; OpenShop(); }, shopMode == "buy" ? Hex("#f2c14e") : Hex("#c9a070"), 42);
            Btn(dayPanel, "팔기", 550, 720, 490, 100, () => { shopMode = "sell"; shopPick = null; shopQty = 1; OpenShop(); }, shopMode == "sell" ? Hex("#f2c14e") : Hex("#c9a070"), 42);
            // 진열대 (스크롤)
            var wares = Wares();
            if (shopPick == null || wares.All(w => w.id != shopPick)) { shopPick = wares.FirstOrDefault()?.id; shopQty = 1; }
            var vp = Box(dayPanel, 30, 840, 1020, 680, Hex("#6e4a30"), "shelf"); vp.gameObject.AddComponent<RectMask2D>(); vp.GetComponent<Image>().raycastTarget = true;
            int rows = Mathf.CeilToInt(wares.Count / 4f);
            var content = Box(vp, 0, 0, 1020, Mathf.Max(680, rows * 250 + 20), new Color(0, 0, 0, 0), "content");
            var sr = vp.gameObject.AddComponent<ScrollRect>(); sr.content = content; sr.horizontal = false; sr.viewport = vp; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40;
            if (wares.Count == 0) Text(content, shopMode == "buy" ? "" : "팔 물건이 없어요\n작물, 달걀, 양털, 물고기를 사 줘요", 0, 240, 1020, 160, 36, Hex("#fff3d6"), true, TextAlignmentOptions.Center);
            for (int k = 0; k < wares.Count; k++)
            {
                var w = wares[k]; float x = 14 + (k % 4) * 250, y = 14 + (k / 4) * 250; bool on = w.id == shopPick;
                Box(content, x, y + 222, 242, 14, Hex("#4a3020"));   // 선반
                if (on) Rounded(Box(content, x - 6, y - 6, 254, 238, Gold));   // 고른 칸 금테
                var c = Rounded(Box(content, x, y, 242, 226, on ? Hex("#fff3c4") : Card, "ware")); c.GetComponent<Image>().raycastTarget = true;
                IconAt(c, w.icon, 61, 8, 120);
                if (w.id.StartsWith("seed_")) { IconAt(c, "seed", 14, 74, 60); }
                Text(c, w.name, 0, 128, 242, 40, 30, Ink, true, TextAlignmentOptions.Center);
                var tag = Rounded(Box(c, 36, 172, 170, 44, Hex("#f2c14e")));
                Text(tag, $"{w.price}골드", 0, 0, 170, 44, 28, Ink, true, TextAlignmentOptions.Center);
                if (w.have > 0) Text(c, $"{(shopMode == "buy" ? "가짐 " : "×")}{w.have}", 150, 6, 86, 34, 22, Dim, true, TextAlignmentOptions.Right);
                string id = w.id;
                c.gameObject.AddComponent<Button>().onClick.AddListener(() => { shopPick = id; shopQty = 1; Sfx("tap", .3f); OpenShop(); });
            }
            // 고른 물건: 그림·설명·수량·사기
            var pick = wares.FirstOrDefault(w => w.id == shopPick);
            var bar = Rounded(Box(dayPanel, 30, 1540, 1020, 360, Card, "pick"));
            if (pick == null) { Text(bar, "물건을 골라요", 0, 140, 1020, 80, 38, Dim, true, TextAlignmentOptions.Center); return; }
            IconAt(bar, pick.icon, 24, 24, 170);
            Text(bar, pick.name, 220, 24, 780, 64, 50, Ink, true);
            Text(bar, pick.desc, 220, 92, 780, 80, 28, Dim);
            int max = shopMode == "buy" ? (pick.id == "dog" ? 1 : Mathf.Max(1, Mathf.Min(99, gold / Mathf.Max(1, pick.price)))) : pick.have;
            shopQty = Mathf.Clamp(shopQty, 1, Mathf.Max(1, max));
            Btn(bar, "−", 220, 200, 110, 110, () => { shopQty = Mathf.Max(1, shopQty - 1); OpenShop(); }, DayBg, 56);
            Text(bar, $"{shopQty}", 330, 200, 120, 110, 56, Ink, true, TextAlignmentOptions.Center);
            Btn(bar, "+", 450, 200, 110, 110, () => { shopQty = Mathf.Min(max, shopQty + 1); OpenShop(); }, DayBg, 56);
            int total = pick.price * shopQty; bool ok = shopMode == "sell" || gold >= total;
            Btn(bar, (shopMode == "buy" ? "사기" : "팔기") + $" · {total}골드", 590, 200, 400, 110, () =>
            {
                if (shopMode == "buy")
                {
                    if (gold < total) { shopTalk.text = "골드가 조금 모자라네요"; Sfx("tap", .4f); return; }
                    gold -= total; for (int i = 0; i < shopQty; i++) pick.give(); shopTalk.text = "고마워요! 잘 키워요";
                }
                else { gold += total; for (int i = 0; i < shopQty; i++) pick.give(); shopTalk.text = "좋은 물건이네요! 또 와요"; }
                Sfx("drop", .7f); SaveGame(); string t = shopTalk.text; shopQty = 1; OpenShop(); shopTalk.text = t;
            }, ok ? Hex("#f2a83f") : Hex("#e6dccb"), 40);
        }
    }

    /// <summary>농장 화면: 위아래로 끌면 둘러보기, 짧게 누르면 그곳으로 걸어감.</summary>
    public sealed class FarmPan : MonoBehaviour, IDragHandler, IPointerClickHandler
    {
        public System.Action<float> drag; public System.Action<Vector2> tap, paint;
        public void OnDrag(PointerEventData e) { var c = GetComponentInParent<Canvas>(); drag?.Invoke(e.delta.y / (c != null ? c.scaleFactor : 1)); paint?.Invoke(e.position); }
        public void OnPointerClick(PointerEventData e) { if (!e.dragging) tap?.Invoke(e.position); }
    }
}
