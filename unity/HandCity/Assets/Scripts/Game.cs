// 내 손안의 도시 (PC): 칸 없이 손으로 짓는 도시. 도로는 손으로 긋고, 건물은 상자를 놓고 늘리고, 땅·나무는 붓으로.
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HandCity
{
    public enum ToolId { Select, Street, Avenue, Path, House, Shop, Office, Tree, Grass, Sand, Rock, Water, Erase, Highway, Park, School }

    public partial class Game : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (FindAnyObjectByType<Game>() == null) new GameObject("Game").AddComponent<Game>(); }

        public World W;
        public Bld Sketch => sk;
        public CamCtl Cam => cam;
        CityView view;
        CamCtl cam;
        ToolId tool = ToolId.Select;
        /// <summary>도로 긋기 방식: 0 손으로 긋기, 1 곧게 (누른 곳→놓은 곳 직선), 2 점 찍기. Tab으로 차례로. Shift를 누른 채 손으로 그으면 곧게.</summary>
        int drawMode;
        bool freehand => drawMode != 2;   // 누른 채 끄는 방식 (손·곧게)
        bool straight => drawMode == 1 || (drawMode == 0 && (Keyboard.current?.shiftKey.isPressed ?? false));
        float brush = 14;
        string url = "";

        // 도로 긋기
        readonly List<Vector3> stroke = new();
        bool drawing;
        GameObject preview; Material previewBad; List<Vector3> previewPts; string previewErr; int previewCost;

        // 건물 스케치 (상자를 놓고 늘리는 중)
        Bld sk; int editingId = -1; GameObject skGo, skScaf; string skErr; int skCost;
        readonly List<int> mergeIds = new();   // 고치는 중 합치려고 고른 이웃 (확정하면 지워짐)
        readonly GameObject[] handles = new GameObject[5];   // 0 앞, 1 뒤, 2 오른쪽, 3 왼쪽, 4 위(층)
        int grab = -1; Bld grabStart; Vector2 grabOffset; float grabY;

        // 붓
        GameObject ring; float paintT; bool stroking; string strokeNote;

        // 시간
        float dayT; int speed = 1;
        readonly UndoStack undo = new();
        float saveT;

        void Awake()
        {
            Application.targetFrameRate = 120;
            url = Application.absoluteURL ?? "";
            var cmd = string.Join(" ", System.Environment.GetCommandLineArgs()); if (cmd.Contains("-demo")) url += "?demo";
            Ui.Init();
            W = url.Contains("demo") || url.Contains("stress") || url.Contains("fresh") || url.Contains("roadlab") ? World.Fresh() : Persist.Load() ?? World.Fresh();
            { int ti = url.IndexOf("theme="); if (ti >= 0 && ti + 6 < url.Length) BuildingMesh.Theme = url[ti + 6] - '0'; }   // 건물 테마 시안
            if (url.Contains("parts=0")) BuildingMesh.Parts = false;
            if (url.Contains("district=0")) BuildingMesh.Districts = false;   // 동네 기운 끄기 (전후 비교)   // 부품 조합 끄기 (전후 비교)
            {   // 잉크 외곽선 시안 (&ink, &ink=0.6 진하기). 기본은 끔
                var im = System.Text.RegularExpressions.Regex.Match(url, @"[?&]ink(=([0-9.]+))?");
                float ink = !im.Success ? 0 : im.Groups[2].Success && float.TryParse(im.Groups[2].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var iv) ? iv : 1;
                Shader.SetGlobalFloat("_HCInk", ink);
            }
            if (url.Contains("demo")) Demo.Build(this);
            else if (url.Contains("stress")) Demo.Stress(W);
            else if (url.Contains("roadlab")) labRes = RoadLab.Run(W, url.Contains("old"));
            SetupScene();
            view = new CityView(W, transform);
            var c = Camera.main; if (c == null) c = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam = new CamCtl(c) { Pivot = new Vector3(0, 0, 30) };
            Sky = new Sky(sunLight, c);
            { int ti = url.IndexOf("tod="); if (ti >= 0 && ti + 4 < url.Length) Sky.Set((Sky.Mode)Mathf.Clamp(url[ti + 4] - '0', 0, 3)); }   // 시간 고정: 0 낮 1 노을 2 밤 3 자동
            Demo.Camera(this, cam, url);
            previewBad = Look.Solid(new Color(.9f, .35f, .3f), .1f);
            ring = new GameObject("ring", typeof(MeshFilter), typeof(MeshRenderer)); ring.GetComponent<MeshFilter>().sharedMesh = RingMesh(); ring.GetComponent<MeshRenderer>().sharedMaterial = Look.Solid(Ui.Accent, .2f); ring.SetActive(false);
            BuildUi();
            if (url.Contains("sketch")) Demo.Sketch(this);
            if (labRes != null) ShowLab();
            CamCtl.Log = url.Contains("camlog"); Planner.Log = url.Contains("roadlog");
            if (url.Contains("prof")) prof = new Prof(Ui.Root) { Extra = () => view.Stats() };
            Toast("WASD 이동 · 휠 확대 · 오른쪽 끌기로 돌리기 · Ctrl+Z 되돌리기", 6);
        }

        void SetupScene()
        {
            var sun = sunLight = FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun == null) { sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; }
            sun.transform.rotation = Quaternion.Euler(48, -35, 0); sun.intensity = 1.25f; sun.color = new Color(1f, .96f, .9f); sun.shadows = LightShadows.Soft; sun.shadowStrength = .75f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .70f, .80f); RenderSettings.ambientEquatorColor = new Color(.55f, .58f, .55f); RenderSettings.ambientGroundColor = new Color(.35f, .33f, .30f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(.78f, .85f, .92f); RenderSettings.fogStartDistance = 700; RenderSettings.fogEndDistance = 2600;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            bool free = !Ui.PointerOverUi();
            cam.Update(dt, free && grab < 0 && !drawing);
            Keys();
            var ms = Mouse.current;
            Vector3? gp = ms != null ? cam.Ground(ms.position.ReadValue()) : null;
            switch (tool)
            {
                case ToolId.Street: case ToolId.Avenue: case ToolId.Path: case ToolId.Highway: RoadTool(gp, free); break;
                case ToolId.House: case ToolId.Shop: case ToolId.Office: case ToolId.Park: case ToolId.School: case ToolId.Select: BldTool(gp, free); break;
                case ToolId.Tree: case ToolId.Grass: case ToolId.Sand: case ToolId.Rock: case ToolId.Water: BrushTool(gp, free, dt); break;
                case ToolId.Erase: EraseTool(gp, free); break;
            }
            view.DrawTrees(); view.Tick(dt);
            Clock(dt);
            Sky.Tick(dt, speed);
            RefreshUi();
            prof?.Tick(Time.unscaledDeltaTime);
        }
        Prof prof;
        Light sunLight;
        public Sky Sky;

        void Keys()
        {
            var kb = Keyboard.current; if (kb == null) return;
            bool ctrl = kb.ctrlKey.isPressed;
            if (ctrl && kb.zKey.wasPressedThisFrame) Undo();
            if (ctrl && kb.sKey.wasPressedThisFrame) { Persist.Save(W); Toast("저장했어요"); }
            if (kb.escapeKey.wasPressedThisFrame) { if (sk != null) EndSketch(false); else if (drawing) CancelRoad(); else SetTool(ToolId.Select); }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { if (sk != null) ConfirmSketch(); else if (drawing && !freehand) FinishRoad(); }
            if (kb.deleteKey.wasPressedThisFrame && sk != null && editingId >= 0) Demolish(editingId);
            if (kb.mKey.wasPressedThisFrame && sk != null && editingId >= 0) MergeNext();
            if (kb.backspaceKey.wasPressedThisFrame && drawing && !freehand && stroke.Count > 1) stroke.RemoveAt(stroke.Count - 1);
            if (kb.leftBracketKey.wasPressedThisFrame) brush = Mathf.Max(3, brush / 1.3f);
            if (kb.rightBracketKey.wasPressedThisFrame) brush = Mathf.Min(80, brush * 1.3f);
            if (kb.spaceKey.wasPressedThisFrame) speed = speed == 0 ? 1 : 0;
            if (ctrl) return;
            var map = new (Key k, ToolId t)[] { (Key.Digit1, ToolId.Street), (Key.Digit2, ToolId.Avenue), (Key.Digit3, ToolId.Path), (Key.Digit4, ToolId.House), (Key.Digit5, ToolId.Shop), (Key.Digit6, ToolId.Office), (Key.Digit7, ToolId.Tree), (Key.Digit8, ToolId.Grass), (Key.Digit9, ToolId.Sand), (Key.Digit0, ToolId.Water), (Key.H, ToolId.Highway), (Key.P, ToolId.Park), (Key.K, ToolId.School), (Key.X, ToolId.Erase), (Key.V, ToolId.Select) };
            foreach (var (k, t) in map) if (kb[k].wasPressedThisFrame) SetTool(t);
            if (kb.tabKey.wasPressedThisFrame && IsRoad(tool)) { drawMode = (drawMode + 1) % 3; CancelRoad(); RefreshTools(); }
        }

        public void SetTool(ToolId t)
        {
            if (sk != null) EndSketch(false);
            CancelRoad(); stroking = false; tool = t; ring.SetActive(false); RefreshTools();
        }

        static bool IsRoad(ToolId t) => t is ToolId.Street or ToolId.Avenue or ToolId.Path or ToolId.Highway;
        static bool IsBld(ToolId t) => t is ToolId.House or ToolId.Shop or ToolId.Office or ToolId.Park or ToolId.School;
        static RoadKind RoadOf(ToolId t) => t == ToolId.Avenue ? RoadKind.Avenue : t == ToolId.Path ? RoadKind.Path : t == ToolId.Highway ? RoadKind.Highway : RoadKind.Street;
        static BldKind BldOf(ToolId t) => t switch { ToolId.Shop => BldKind.Shop, ToolId.Office => BldKind.Office, ToolId.Park => BldKind.Park, ToolId.School => BldKind.School, _ => BldKind.House };

        // ================================================================ 도로
        void RoadTool(Vector3? gp, bool free)
        {
            var ms = Mouse.current; if (ms == null) return;
            // 땅 밖(하늘)에서 놓아도 긋기를 끝냄 (검토 2026-12-18: 긋기가 멈춘 채 남았음)
            if (freehand && drawing && !ms.leftButton.isPressed) { FinishRoad(); return; }
            if (!gp.HasValue) return;
            var p = gp.Value; var kind = RoadOf(tool);
            if (freehand)
            {
                if (ms.leftButton.wasPressedThisFrame && free) { drawing = true; stroke.Clear(); stroke.Add(p); }
                if (drawing && ms.leftButton.isPressed && Vector3.Distance(stroke[^1], p) > 1f) stroke.Add(p);
                if (drawing && straight && stroke.Count > 1) { var a = stroke[0]; stroke.Clear(); stroke.Add(a); stroke.Add(p); }   // 곧게: 처음 점과 지금 점만
                if (drawing) ShowRoadPreview(stroke, kind);
            }
            else
            {
                if (ms.leftButton.wasPressedThisFrame && free)
                {
                    if (drawing && stroke.Count >= 2 && Vector3.Distance(stroke[^1], p) < 3) { FinishRoad(); return; }   // 같은 자리를 한 번 더 누르면 끝
                    if (!drawing) { drawing = true; stroke.Clear(); }
                    stroke.Add(p);
                }
                if (drawing) { var pts = new List<Vector3>(stroke) { p }; ShowRoadPreview(pts, kind); }
            }
        }

        /// <summary>그은 선 → 도로 중심선. 거리·대로는 도로 긋기 규칙(RoadPlan)으로 끝 끌어당기기·각도·꼬리·간격을 정리.</summary>
        public List<Vector3> MakeRoadLine(List<Vector3> raw, RoadKind kind, bool points)
        {
            plan = null;
            if (raw.Count == 0) return new List<Vector3>();
            var r = raw.Select(v => new Vector3(v.x, 0, v.z)).ToList();
            float rad = Rules.CurveRadius(kind);
            if (Planner.Joins(kind))
            {
                var c = points ? r : Geo.Simplify(r, 2.5f);
                plan = Planner.Make(W, view.Junctions, c, kind);
                return Geo.Resample(Geo.Fillet(plan.Corners, rad), 2f);
            }
            float reach = Rules.RoadOuter(kind) + 5;
            var a = r[0]; if (W.SnapEnd(ref a, reach)) r[0] = a;
            var b = r[^1]; if (r.Count > 1 && W.SnapEnd(ref b, reach)) r[^1] = b;
            // 꺾인 곳은 원호로 (반지름 = 보도 바깥 + 3m): 띠가 접히지 않고, 시티 빌더 도로처럼 반듯한 직선 + 둥근 모서리
            var corners = points ? r : Geo.Simplify(r, 2.5f);
            return Geo.Resample(Geo.Fillet(corners, rad), 2f);
        }

        RoadPlan plan; readonly List<GameObject> marks = new();
        List<RoadLab.Result> labRes;
        /// <summary>?roadlab: 막힌 선은 빨갛게, 표시 동그라미, &lab=N 그 상황 위에서.</summary>
        void ShowLab()
        {
            plan = new RoadPlan();
            foreach (var r in labRes)
            {
                plan.Marks.AddRange(r.Marks);
                if (r.Built.id >= 0 || r.Built.pts.Count < 2) continue;
                var go = new GameObject("lab-bad", typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = CityView.RoadMesh(r.Built, 19, W.Roads);
                go.GetComponent<MeshRenderer>().sharedMaterials = new[] { previewBad, previewBad, previewBad, previewBad, previewBad };
                go.transform.position = Vector3.up * .08f;
            }
            ShowMarks(); plan = null;
            int li = url.IndexOf("lab="); 
            if (li >= 0 && int.TryParse(url.Substring(li + 4, 1), out int n) && n < labRes.Count) { cam.Pivot = labRes[n].O; cam.Dist = 120; cam.Pitch = 72; cam.Yaw = 0; }
            else { cam.Pivot = new Vector3(0, 0, 20); cam.Dist = 560; cam.Pitch = 70; cam.Yaw = 0; }
            cam.Apply();
            foreach (var r in labRes) Debug.Log($"LAB|{r.C.Name}|{r.C.Want}|{(r.Err ?? "built")}");
        }
        static readonly Color[] MarkCol = { new(.25f, .75f, .45f), new(.95f, .95f, .92f), new(.35f, .6f, .95f), new(.9f, .3f, .25f) };
        /// <summary>미리 보기 표시: 붙을 교차로·끝(초록), 도로 위(흰), 각도 맞춤(파랑), 막힌 자리(빨강).</summary>
        void ShowMarks()
        {
            int n = plan?.Marks.Count ?? 0;
            while (marks.Count < n)
            {
                var g = new GameObject("mark", typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshFilter>().sharedMesh = ring.GetComponent<MeshFilter>().sharedMesh;
                g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; marks.Add(g);
            }
            for (int i = 0; i < marks.Count; i++)
            {
                if (i >= n) { marks[i].SetActive(false); continue; }
                var (p, k) = plan.Marks[i]; float sz = k == 3 ? 9 : 5;
                marks[i].SetActive(true); marks[i].transform.position = new Vector3(p.x, .45f, p.z); marks[i].transform.localScale = new Vector3(sz, 1, sz);
                marks[i].GetComponent<MeshRenderer>().sharedMaterial = Look.Solid(MarkCol[k], .2f);
            }
        }

        void ShowRoadPreview(List<Vector3> raw, RoadKind kind)
        {
            previewPts = MakeRoadLine(raw, kind, !freehand || straight);
            previewCost = Mathf.RoundToInt(Geo.Length(previewPts) * Rules.RoadCostPerM(kind));
            previewErr = previewPts.Count < 2 ? "더 그어 주세요" : plan?.Err ?? W.Grade(previewPts, kind) ?? W.CheckRoad(previewPts, kind) ?? (W.Money < previewCost ? "돈이 모자라요" : null);
            ShowMarks();
            if (preview == null) { preview = new GameObject("preview", typeof(MeshFilter), typeof(MeshRenderer)); }
            if (previewPts.Count >= 2)
            {
                var mesh = CityView.RoadMesh(new Road { id = -1, kind = kind, pts = previewPts }, 19, W.Roads);
                var mf = preview.GetComponent<MeshFilter>(); if (mf.sharedMesh != null) Destroy(mf.sharedMesh); mf.sharedMesh = mesh;
                var mr = preview.GetComponent<MeshRenderer>();
                mr.sharedMaterials = previewErr == null ? new[] { Look.Solid(new Color(.85f, .85f, .82f)), Look.Solid(Ui.Accent, .2f), Look.Solid(new Color(.75f, .74f, .7f)), Look.Solid(Color.white), Look.Solid(Ui.Accent, .2f) } : new[] { previewBad, previewBad, previewBad, previewBad, previewBad };
                preview.transform.position = Vector3.up * .05f;
            }
            Hint(previewPts.Count >= 2 ? $"{Rules.Name(kind)} {Geo.Length(previewPts):0}m · {Ui.Won(previewCost)}" + (previewErr != null ? $" · <color=#c4473a>{previewErr}</color>" : "") : "");
        }

        void FinishRoad()
        {
            var kind = RoadOf(tool);
            if (drawing && !freehand) ShowRoadPreview(stroke, kind);   // 점 찍기: 찍은 점만으로 (커서 자리는 빼고)
            if (drawing && previewPts != null && previewPts.Count >= 2 && previewErr == null)
            {
                Snapshot();
                var r = new Road { id = W.NextId++, kind = kind, pts = previewPts };
                W.Money -= previewCost; W.Roads.Add(r);
                W.TuckEnds(r);   // 새 도로 바로 너머에 걸친 기존 도로 끝을 T자로
                r = W.JoinEnds(r, null);   // 같은 종류 도로 끝에 이어 그렸으면 한 도로로 (이은 자리는 둥글게)
                if (W.ClearTreesRoad(r.pts, Rules.RoadOuter(kind)) > 0) view.TreesChanged();
                view.AddRoad(r);
                if (url.Contains("roadlog"))
                {
                    foreach (var q in W.Roads) Debug.Log($"ROADLOG road {q.id} {q.kind} n={q.pts.Count} {q.pts[0]:F1} -> {q.pts[^1]:F1}");
                    foreach (var j in view.Junctions) Debug.Log($"ROADLOG junc {j.P:F1} " + string.Join(" ", j.Arms.Select(a => $"[{a.road.id} s{a.s:0.0} sg{a.sign} cut{a.cut:0.0} dir{a.dir:F2} walk{a.Walk}]")));
                }
                Toast($"{Rules.Name(kind)} {Geo.Length(r.pts):0}m · {Ui.Won(previewCost)}");
            }
            else if (drawing && previewErr != null && previewPts != null && previewPts.Count >= 2) Toast(previewErr, 2, true);
            CancelRoad();
        }

        void CancelRoad() { plan = null; ShowMarks(); drawing = false; stroke.Clear(); previewPts = null; if (preview != null) { CityView.Kill(preview); preview = null; } Hint(""); }

        // ================================================================ 건물 (스케치 → 확정)
        void BldTool(Vector3? gp, bool free)
        {
            var ms = Mouse.current; if (ms == null) return;
            var m = ms.position.ReadValue();
            if (sk != null && grab >= 0 && ms.leftButton.isPressed && gp.HasValue) { Drag(gp.Value, m); return; }
            if (grab >= 0 && !ms.leftButton.isPressed) { grab = -1; return; }
            if (!ms.leftButton.wasPressedThisFrame || !free || !gp.HasValue) return;
            var p = Geo.Flat(gp.Value);
            if (sk != null)
            {
                int h = PickHandle(m);
                if (h >= 0) { grab = h; grabStart = Clone(sk); grabY = m.y; return; }
                if (Geo.BoxDist(p, sk.c, sk.yaw, sk.w, sk.d) < .01f) { grab = 5; grabStart = Clone(sk); grabOffset = p - sk.c; return; }
            }
            var hit = W.Blds.FirstOrDefault(b => b.id != editingId && Geo.BoxDist(p, b.c, b.yaw, b.w, b.d) < .01f);
            if (hit != null) { if (sk != null) EndSketch(false); Edit(hit); return; }
            if (tool == ToolId.Select) { if (sk != null) EndSketch(false); return; }
            if (sk != null && editingId < 0) { Place(sk, p); SketchChanged(); return; }   // 다른 곳을 누르면 상자를 그리로
            if (sk != null) EndSketch(false);
            NewSketch(BldOf(tool), p);
        }

        public void NewSketch(BldKind kind, Vector2 p)
        {
            var (dw, dd, df) = Rules.DefaultSize(kind);
            sk = new Bld { id = -1, kind = kind, w = dw, d = dd, floors = df, seed = Random.Range(1, 1 << 30) };
            editingId = -1; Place(sk, p); SketchChanged();
        }

        public void Edit(Bld b) { sk = Clone(b); editingId = b.id; view.HideBld(b.id, true); SketchChanged(); }

        /// <summary>고치는 건물에 옆 건물을 하나 더 합침 (확정 전까지는 미리보기).</summary>
        public void MergeNext()
        {
            if (sk == null || editingId < 0) return;
            var o = W.MergeCandidate(sk, editingId);
            if (o == null) { Toast("같은 방향으로 옆에 붙은 건물이 없어요", 2, true); return; }
            var m = World.Merged(sk, o, out var why); if (m == null) { Toast(why, 2, true); return; }
            sk.c = m.c; sk.w = m.w; sk.d = m.d; sk.floors = m.floors;
            mergeIds.Add(o.id); W.Skip.Add(o.id); view.HideBld(o.id, true);
            SketchChanged();
        }

        static Bld Clone(Bld b) => new Bld { id = b.id, kind = b.kind, c = b.c, yaw = b.yaw, w = b.w, d = b.d, floors = b.floors, seed = b.seed };

        /// <summary>상자를 p 가까이 놓음. 도로가 가까우면 앞면이 도로를 보게 줄을 맞춤.</summary>
        public void Place(Bld b, Vector2 p) => W.Place(b, p, b == sk ? editingId : -1);

        Vector3 HandlePos(int i)
        {
            var c = Geo.Up(sk.c); var rot = Quaternion.Euler(0, sk.yaw, 0);
            var fwd = rot * Vector3.forward; var right = rot * Vector3.right;
            return i switch
            {
                0 => c - fwd * (sk.d / 2 + 2.2f) + Vector3.up * .6f,
                1 => c + fwd * (sk.d / 2 + 2.2f) + Vector3.up * .6f,
                2 => c + right * (sk.w / 2 + 2.2f) + Vector3.up * .6f,
                3 => c - right * (sk.w / 2 + 2.2f) + Vector3.up * .6f,
                _ => c + Vector3.up * (Rules.Height(sk) + 3.5f),
            };
        }

        int PickHandle(Vector2 m)
        {
            float best = 34 * Screen.height / 1080f; int at = -1;
            for (int i = 0; i < 5; i++)
            {
                var s = cam.Cam.WorldToScreenPoint(HandlePos(i)); if (s.z < 0) continue;
                float d = Vector2.Distance(m, s); if (d < best) { best = d; at = i; }
            }
            return at;
        }

        void Drag(Vector3 g, Vector2 m)
        {
            var s0 = grabStart; var l = Geo.ToLocal(Geo.Flat(g), s0.c, s0.yaw);
            float R(float v) => Mathf.Round(v * 2) / 2;
            switch (grab)
            {
                case 0: case 1:
                    {   // 앞·뒤: 반대쪽 면은 그대로
                        float fixedZ = grab == 0 ? s0.d / 2 : -s0.d / 2;
                        float edge = grab == 0 ? Mathf.Clamp(R(l.y + 2.2f), fixedZ - Rules.MaxDOf(sk.kind), fixedZ - Rules.MinSide) : Mathf.Clamp(R(l.y - 2.2f), fixedZ + Rules.MinSide, fixedZ + Rules.MaxDOf(sk.kind));
                        sk.d = Mathf.Abs(fixedZ - edge); sk.c = Geo.FromLocal(new Vector2(0, (fixedZ + edge) / 2), s0.c, s0.yaw); break;
                    }
                case 2: case 3:
                    {
                        float fixedX = grab == 2 ? -s0.w / 2 : s0.w / 2;
                        float edge = grab == 2 ? Mathf.Clamp(R(l.x - 2.2f), fixedX + Rules.MinSide, fixedX + Rules.MaxW) : Mathf.Clamp(R(l.x + 2.2f), fixedX - Rules.MaxW, fixedX - Rules.MinSide);
                        sk.w = Mathf.Abs(fixedX - edge); sk.c = Geo.FromLocal(new Vector2((fixedX + edge) / 2, 0), s0.c, s0.yaw); break;
                    }
                case 4:
                    sk.floors = Mathf.Clamp(s0.floors + Mathf.RoundToInt((m.y - grabY) / (28f * Screen.height / 1080f)), 1, Rules.MaxFloors(sk.kind)); break;
                case 5:
                    { var d = sk.d; Place(sk, Geo.Flat(g) - grabOffset); sk.d = d; break; }
            }
            SketchChanged();
        }

        /// <summary>서비스 건물이 닿는 집 수와, 같은 종류 다른 건물이 아직 안 닿던 집 수 (범위 원 표시와 창 글, 2026-12-19).</summary>
        public (int all, int fresh) ReachCount(Bld s)
        {
            float r = Rules.Reach(s.kind), r2 = r * r; int all = 0, fresh = 0;
            var others = W.Blds.Where(o => o.kind == s.kind && o.id != s.id && o.id != editingId && !mergeIds.Contains(o.id)).ToList();
            foreach (var h in W.Blds)
            {
                if (h.kind != BldKind.House || (h.c - s.c).sqrMagnitude >= r2) continue;
                all++; if (!others.Any(o => (o.c - h.c).sqrMagnitude < r2)) fresh++;
            }
            return (all, fresh);
        }

        // 공원·학교를 놓거나 고칠 때: 이 건물 범위는 굵은 원, 같은 종류 다른 건물 범위는 옅은 원
        readonly List<GameObject> reachRings = new();
        static Mesh thinRing;
        void ShowReach()
        {
            int used = 0;
            if (sk != null && Rules.Service(sk.kind))
            {
                var col = sk.kind == BldKind.Park ? Look.Hex("#3f8f5a") : Look.Hex("#4f86c6");
                GameObject Ring(bool main)
                {
                    if (used == reachRings.Count) { var g = new GameObject("reach", typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; reachRings.Add(g); }
                    var o = reachRings[used++]; o.SetActive(true);
                    o.GetComponent<MeshFilter>().sharedMesh = main ? ring.GetComponent<MeshFilter>().sharedMesh : (thinRing ??= RingMesh(.985f));
                    o.GetComponent<MeshRenderer>().sharedMaterial = Look.Solid(main ? col : Color.Lerp(col, Color.white, .45f), .1f);
                    return o;
                }
                float r = Rules.Reach(sk.kind);
                var m = Ring(true); m.transform.position = new Vector3(sk.c.x, .35f, sk.c.y); m.transform.localScale = new Vector3(r, 1, r);
                foreach (var o in W.Blds) if (o.kind == sk.kind && o.id != editingId && !mergeIds.Contains(o.id))
                    { var g = Ring(false); g.transform.position = new Vector3(o.c.x, .33f, o.c.y); g.transform.localScale = new Vector3(r, 1, r); }
            }
            for (int i = used; i < reachRings.Count; i++) reachRings[i].SetActive(false);
        }

        public void SketchChanged()
        {
            if (sk == null) return;
            skErr = W.CheckBld(sk, editingId);
            var old = editingId >= 0 ? W.Blds.First(b => b.id == editingId) : null;
            int had = old == null ? 0 : Rules.Cost(old) + mergeIds.Sum(id => Rules.Cost(W.Blds.First(b => b.id == id)));
            skCost = old == null ? Rules.Cost(sk) : Mathf.Max(0, Rules.Cost(sk) - had) + 200 * (1 + mergeIds.Count);
            if (skErr == null && W.Money < skCost) skErr = "돈이 모자라요";
            if (skErr == null && !Connects(sk)) skErr = null;   // 도로가 없어도 지을 수는 있음 (사람은 안 들어옴): 창에서 알려 줌
            if (skGo != null) CityView.Kill(skGo);
            if (skScaf != null) { CityView.Kill(skScaf); skScaf = null; }
            // 고치는 중: 제 색 건물에 비계·그물·가림막 (흰 상자만 보이면 건물이 사라진 줄 앎). 새로 짓는 스케치는 흰 점토
            skGo = CityView.MakeBld(sk, transform, editingId >= 0 ? null : Look.Clay(skErr != null));
            if (editingId >= 0) skScaf = Scaffold.Spawn(sk, transform, skErr != null);
            skGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            for (int i = 0; i < 5; i++)
            {
                if (handles[i] == null) { handles[i] = new GameObject("handle" + i, typeof(MeshFilter), typeof(MeshRenderer)); handles[i].GetComponent<MeshFilter>().sharedMesh = i == 4 ? (upArrow ??= UpArrow()) : (flatArrow ??= FlatArrow()); handles[i].GetComponent<MeshRenderer>().sharedMaterial = Look.Solid(Ui.Accent, .3f); }
                handles[i].transform.position = HandlePos(i);
                var rot = Quaternion.Euler(0, sk.yaw, 0);
                handles[i].transform.rotation = i switch { 0 => rot * Quaternion.Euler(0, 180, 0), 1 => rot, 2 => rot * Quaternion.Euler(0, 90, 0), 3 => rot * Quaternion.Euler(0, -90, 0), _ => Quaternion.Euler(0, cam.Yaw, 0) };
                float s = Mathf.Clamp(cam.Dist / 60f, .8f, 4f); handles[i].transform.localScale = Vector3.one * s;
            }
            ShowSketchPanel(); ShowReach();
        }

        bool Connects(Bld b) => W.Connected(b);
        /// <summary>지은 종류가 이미 남으면 무엇이 모자란지 알려 줌 (수요, 2026-12-19).</summary>
        string DemandHint(BldKind k)
        {
            var d = W.D;
            if (Rules.Service(k)) return $" · {Rules.Name(k)} 가까운 집 {(k == BldKind.Park ? d.ParkHomes : d.SchoolHomes):N0}칸";
            float mine = k switch { BldKind.House => d.R, BldKind.Shop => d.C, _ => d.O };
            if (mine >= 0) return "";
            string need = d.R >= d.C && d.R >= d.O ? "주택" : d.C >= d.O ? "상점" : "사무실";
            return k switch { BldKind.House => " · 빈집이 남아요", BldKind.Shop => " · 손님보다 상점이 많아요", _ => " · 일할 사람이 모자라요" } + (Mathf.Max(d.R, Mathf.Max(d.C, d.O)) > 0 ? $" · {need}이 필요해요" : "");
        }

        public void ConfirmSketch()
        {
            if (sk == null) return;
            SketchChanged();   // 그사이 결산으로 돈이 바뀌었을 수 있음
            if (skErr != null) { Toast(skErr, 2, true); return; }
            Snapshot();
            W.Money -= skCost;
            Bld b;
            if (editingId >= 0)
            {
                b = W.Blds.First(x => x.id == editingId); b.c = sk.c; b.yaw = sk.yaw; b.w = sk.w; b.d = sk.d; b.floors = sk.floors; b.kind = sk.kind;
                foreach (var id in mergeIds) { W.Blds.RemoveAll(x => x.id == id); view.RemoveBld(id); }
            }
            else { b = Clone(sk); b.id = W.NextId++; W.Blds.Add(b); }
            if (W.ClearTreesBox(b) > 0) view.TreesChanged();
            // 고친 건물은 고치는 동안 숨겨 두었음: 다시 보이게 (예전엔 숨긴 채 남아 고친 건물이 사라졌음: 2026-12-19 사용자)
            if (editingId >= 0) { view.HideBld(b.id, false); view.Scaffolded(b); } else { view.AddBld(b); view.Rise(b); }
            if (mergeIds.Count > 0) Toast($"{mergeIds.Count + 1}채를 한 채로 합쳤어요", 3);
            mergeIds.Clear();
            Toast($"{Rules.Name(b.kind)} {b.w:0.#}×{b.d:0.#}m · {b.floors}층 · {Ui.Won(skCost)}" + (W.Connected(b) ? DemandHint(b.kind) : " · 도로가 멀어서 아직 비어 있어요"), 3);
            editingId = -1; EndSketch(true);
        }

        public void EndSketch(bool done)
        {
            if (!done && editingId >= 0) view.HideBld(editingId, false);
            if (!done) foreach (var id in mergeIds) view.HideBld(id, false);
            mergeIds.Clear(); W.Skip.Clear();
            if (skGo != null) CityView.Kill(skGo);
            if (skScaf != null) { CityView.Kill(skScaf); skScaf = null; }
            for (int i = 0; i < 5; i++) if (handles[i] != null) { Destroy(handles[i]); handles[i] = null; }
            sk = null; editingId = -1; grab = -1; HideSketchPanel(); ShowReach();
        }

        void Demolish(int id)
        {
            var b = W.Blds.FirstOrDefault(x => x.id == id); if (b == null) return;
            if (sk != null && editingId == id) { editingId = -1; EndSketch(false); }
            Snapshot(); W.Blds.Remove(b); view.RemoveBld(id); int back = Rules.Cost(b) / 2; W.Money += back; Toast($"{Rules.Name(b.kind)}을 헐었어요 · {Ui.Won(back)} 돌려받음");
        }

        // ================================================================ 붓 (나무·땅)
        void BrushTool(Vector3? gp, bool free, float dt)
        {
            var ms = Mouse.current; if (ms == null) return;
            if (stroking && !ms.leftButton.isPressed) { if (strokeNote != null) Toast(strokeNote, 2, true); stroking = false; }
            if (!gp.HasValue) { ring.SetActive(false); return; }
            var p = gp.Value; ring.SetActive(true); ring.transform.position = new Vector3(p.x, .3f, p.z); ring.transform.localScale = new Vector3(brush, 1, brush);
            bool remove = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            Hint(tool == ToolId.Tree ? $"나무 심기 · 붓 {brush:0}m ([ ] 크기) · Shift를 누르고 끌면 베기 · 한 그루 {Ui.Won(Rules.TreeCost)}" : $"{GroundName(GroundOf(tool))} 칠하기 · 붓 {brush:0}m ([ ] 크기)");
            if (ms.leftButton.wasPressedThisFrame && free) { stroking = true; Snapshot(); strokeNote = null; }
            if (!ms.leftButton.isPressed) { if (stroking && strokeNote != null) Toast(strokeNote, 2, true); stroking = false; return; }
            if (!stroking) return;
            paintT += dt; if (paintT < .04f) return; paintT = 0;
            var c = Geo.Flat(p);
            if (tool == ToolId.Tree)
            {
                if (remove) { int n = W.Trees.RemoveAll(t => (new Vector2(t.x, t.y) - c).sqrMagnitude < brush * brush); if (n > 0) view.TreesChanged(); return; }
                int tries = Mathf.CeilToInt(brush * brush / 60f), added = 0;
                for (int k = 0; k < tries; k++)
                {
                    if (W.Money < Rules.TreeCost) { strokeNote = "돈이 모자라요"; break; }
                    var q = c + Random.insideUnitCircle * brush;
                    if (!World.Inside(q) || W.At(q.x, q.y) == Ground.Water) continue;
                    if (W.Blds.Any(b => Geo.BoxDist(q, b.c, b.yaw, b.w, b.d) < 1.5f)) continue;
                    if (W.Roads.Any(r => { Geo.Closest(r.pts, Geo.Up(q), out float d, out _); return d < Rules.RoadOuter(r.kind) + 1; })) continue;
                    if (W.Trees.Any(t => (new Vector2(t.x, t.y) - q).sqrMagnitude < 9)) continue;
                    W.Trees.Add(new Vector4(q.x, q.y, .7f + Random.value * .6f, Random.value * 360)); W.Money -= Rules.TreeCost; added++;
                }
                if (added > 0) view.TreesChanged();
                return;
            }
            var g = GroundOf(tool);
            if (g == Ground.Water)
            {
                if (W.Blds.Any(b => Geo.BoxDist(c, b.c, b.yaw, b.w, b.d) < brush + 2) || W.Roads.Any(r => { Geo.Closest(r.pts, Geo.Up(c), out float d, out _); return d < Rules.RoadOuter(r.kind) + brush + 1; }))
                { strokeNote = "도로·건물 가까이는 물로 바꿀 수 없어요"; return; }
                if (W.Trees.RemoveAll(t => (new Vector2(t.x, t.y) - c).sqrMagnitude < brush * brush) > 0) view.TreesChanged();
            }
            view.Land.Brush(c, brush, g);
        }

        static Ground GroundOf(ToolId t) => t switch { ToolId.Sand => Ground.Sand, ToolId.Rock => Ground.Rock, ToolId.Water => Ground.Water, _ => Ground.Grass };
        static string GroundName(Ground g) => g switch { Ground.Sand => "모래", Ground.Rock => "바위", Ground.Water => "물", _ => "풀" };

        // ================================================================ 지우기
        void EraseTool(Vector3? gp, bool free)
        {
            var ms = Mouse.current; if (ms == null || !gp.HasValue) return;
            Hint("건물·도로를 누르면 헐어요 (건물은 비용 절반을 돌려받음)");
            if (!ms.leftButton.wasPressedThisFrame || !free) return;
            var p = Geo.Flat(gp.Value);
            var b = W.Blds.FirstOrDefault(x => Geo.BoxDist(p, x.c, x.yaw, x.w, x.d) < .01f);
            if (b != null) { Demolish(b.id); return; }
            Road best = null; float bd = float.MaxValue;
            foreach (var r in W.Roads) { Geo.Closest(r.pts, gp.Value, out float d, out _); if (d < Rules.RoadOuter(r.kind) && d < bd) { bd = d; best = r; } }
            if (best != null) { Snapshot(); W.Roads.Remove(best); view.RemoveRoad(best.id); Toast($"{Rules.Name(best.kind)}를 걷어 냈어요"); }
        }

        // ================================================================ 시간·되돌리기
        void Clock(float dt)
        {
            if (speed > 0)
            {
                dayT += dt * speed;
                while (dayT >= 1.2f)
                {
                    dayT -= 1.2f; W.Day++;
                    if (W.Day % 30 == 0) { int n = W.EndMonth(); undo.Settled += n; Toast($"{World.SettledMonth(W.Day)}월 결산 · 세금 {Ui.Won(W.MonthTax())} · 유지비 {Ui.Won(W.MonthUpkeep())} · {(n >= 0 ? "+" : "")}{Ui.Won(n)}", 4, n < 0); }
                }
            }
            saveT += dt; if (saveT > 60 && !url.Contains("demo")) { saveT = 0; Persist.Save(W); }
        }

        void OnApplicationQuit() { if (!url.Contains("demo")) Persist.Save(W); }

        public void Snapshot() { undo.Push(W); saveT = Mathf.Max(saveT, 55); }   // 5초 뒤 저장: 웹은 탭을 닫을 때 저장할 틈이 없음

        void Undo()
        {
            if (sk != null) { EndSketch(false); return; }
            if (undo.Count == 0) { Toast("되돌릴 게 없어요"); return; }
            undo.Pop(W); saveT = Mathf.Max(saveT, 55);
            view.RebuildAll(); view.Land.RefreshAll(); Toast("되돌렸어요");
        }

        // ================================================================ 작은 메시
        static Mesh flatArrow, upArrow;
        static Mesh FlatArrow()
        {
            var k = new MeshKit(1);
            k.Box(0, new Vector3(-.35f, 0, -1.1f), new Vector3(.35f, .35f, .3f));
            var a = new Vector3(-1.1f, 0, .3f); var b = new Vector3(1.1f, 0, .3f); var c = new Vector3(0, 0, 1.7f);
            var u = Vector3.up * .35f;
            k.Tri(0, a + u, c + u, b + u); k.Quad(0, a, a + u, b + u, b); k.Quad(0, b, b + u, c + u, c); k.Quad(0, c, c + u, a + u, a);
            return k.Build("arrow");
        }

        static Mesh UpArrow()
        {
            var k = new MeshKit(1);
            k.Box(0, new Vector3(-.3f, -1.2f, -.3f), new Vector3(.3f, .5f, .3f));
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, i * 90, 0);
                k.Tri(0, q * new Vector3(-1, .5f, -1), q * new Vector3(0, 1.9f, 0), q * new Vector3(1, .5f, -1));
                k.Tri(0, q * new Vector3(-1, -1.2f, 1), q * new Vector3(0, -2.6f, 0), q * new Vector3(1, -1.2f, 1));
            }
            return k.Build("up");
        }

        static Mesh RingMesh() => RingMesh(.94f);
        static Mesh RingMesh(float inner)
        {
            var k = new MeshKit(1); int n = 64;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
                Vector3 P(float a, float r) => new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                k.Quad(0, P(a0, inner), P(a1, inner), P(a1, 1), P(a0, 1));
            }
            return k.Build("ring");
        }
    }
}
