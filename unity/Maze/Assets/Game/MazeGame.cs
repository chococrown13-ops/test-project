// 미로 탈출 시제품: 1인칭, 한 칸씩 이동. 장면은 비어 있고 모든 것을 코드로 만든다.
// 밤마다 새 미로. 제한 시간 안에 출구에 닿으면 탈출, 시간이 다 되거나 체력이 0이면 죽음.
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MazeProto
{
    public sealed class MazeGame : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (FindAnyObjectByType<MazeGame>() == null) new GameObject("MazeGame").AddComponent<MazeGame>(); }

        // ---- 모양 (밝은 크림 화면 + 밤의 미로)
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static readonly Color Cream = Hex("#f6efe0"), Ink = Hex("#3a2a18"), Dim = Hex("#7d6e57"), Gold = Hex("#c27a10"), Red = Hex("#d9534a"), Sky = Hex("#a9c8ef"), Night = Hex("#3d4a7a");
        const float S = 2f, WallH = 2.4f, Eye = 1.05f;   // 칸 크기, 벽 높이, 눈높이
        const float ViewH = 1180;                        // 위쪽 1180이 미로 화면, 아래는 조작판

        // ---- 상태
        MazeGen maze; int night = 1, loot, nightLoot, hp; const int MaxHp = 5;
        float timeLeft, timeLimit; bool playing;
        (int x, int y) pos; int dir;                     // 0 북 1 동 2 남 3 서
        Vector3 camFrom, camTo; float yawFrom, yawTo, moveT = 1, bump;
        readonly List<(Renderer r, Vector3 c)> shaded = new();
        readonly List<Mon> mons = new();
        readonly Dictionary<(int, int), SpriteRenderer> chests = new();
        SpriteRenderer door; bool[,] seen;
        float atkCool, hurtFlash, swing;
        string queued;                                  // 움직이는 동안 누른 버튼 하나는 기억

        sealed class Mon { public (int x, int y) p; public Vector3 vis; public int hp = 3; public float next, hit, flash; public SpriteRenderer sr; }

        // ---- 화면
        Camera cam; Transform world; RectTransform root, view, overlay; TMP_FontAsset titleFont, bodyFont; Sprite white, round;
        TextMeshProUGUI timeText, nightText, lootText, hpText, msg; Image hurtImg, swingImg; RawImage mapImg; Texture2D mapTex; RectTransform bigMap;
        Material matBase; readonly Dictionary<string, Material> mats = new(); readonly Dictionary<string, Sprite> sprites = new();
        string debug = "";

        void Awake()
        {
            Application.targetFrameRate = 60;
            debug = Application.absoluteURL.Contains("debug=") ? Application.absoluteURL.Substring(Application.absoluteURL.IndexOf("debug=") + 6) : "";
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Night; cam.fieldOfView = 72; cam.nearClipPlane = .05f; cam.farClipPlane = 60;
            var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>();
            var canvas = new GameObject("Canvas").AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = canvas.gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1080, 1920); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>(); root.SetParent(canvas.transform, false); root.sizeDelta = new Vector2(1080, 1920);
            titleFont = Font("Fonts/BlackHanSans-Regular"); bodyFont = Font("Fonts/GowunDodum-Regular");
            var t = new Texture2D(1, 1); t.SetPixel(0, 0, Color.white); t.Apply(); white = Sprite.Create(t, new Rect(0, 0, 1, 1), Vector2.one * .5f);
            round = MakeRound();
            matBase = Resources.Load<Material>("Mats/Unlit");
            world = new GameObject("World").transform;
            BuildUi();
            if (debug.StartsWith("win")) { NewNight(); nightLoot = 3; Result(true); }
            else if (debug.StartsWith("dead")) { NewNight(); Result(false); }
            else if (debug.Length > 0) { NewNight(); playing = true; overlay.gameObject.SetActive(false); }
            else { NewNight(); StartCard(); }
        }

        static TMP_FontAsset Font(string path) => TMP_FontAsset.CreateFontAsset(Resources.Load<UnityEngine.Font>(path), 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);

        // ================================================================= 미로 세우기
        void NewNight()
        {
            foreach (Transform c in world) Destroy(c.gameObject);
            shaded.Clear(); mons.Clear(); chests.Clear();
            int cells = 4 + night, seed = debug.Length > 0 ? 7 : Random.Range(1, 99999);
            maze = new MazeGen(cells, seed, 2 + night / 2, night);
            seen = new bool[maze.W, maze.H];
            pos = maze.Start; dir = 0;
            for (int k = 0; k < 4; k++) { var d = MazeGen.Dirs[k]; if (!maze.Wall[pos.x + d.dx, pos.y + d.dy]) { dir = k; break; } }   // 열린 쪽을 보고 시작
            hp = MaxHp; nightLoot = 0; timeLimit = timeLeft = 50 + cells * 14; moveT = 1;
            camTo = CellPos(pos); yawTo = dir * 90; Place();
            for (int x = 0; x < maze.W; x++) for (int y = 0; y < maze.H; y++)
            {
                if (maze.Wall[x, y])
                {
                    if (!Touches(x, y)) continue;   // 길에 닿는 벽만 세움
                    var w = Solid("wall", BoxMesh);
                    w.transform.SetParent(world); w.transform.position = new Vector3(x * S, WallH / 2, y * S); w.transform.localScale = new Vector3(S, WallH, S);
                    var r = w.GetComponent<Renderer>(); r.sharedMaterial = Mat("wall"); shaded.Add((r, w.transform.position));
                }
                else
                {
                    var f = Solid("floor", QuadMesh);
                    f.transform.SetParent(world); f.transform.position = new Vector3(x * S, 0, y * S); f.transform.rotation = Quaternion.Euler(90, 0, 0); f.transform.localScale = new Vector3(S, S, 1);
                    var r = f.GetComponent<Renderer>(); r.sharedMaterial = Mat("floor"); shaded.Add((r, f.transform.position));
                }
            }
            door = Billboard("door", maze.Exit, 1.9f, true);
            foreach (var c in maze.Chests) chests[c] = Billboard("chest", c, .7f, false);
            foreach (var m in maze.Monsters) { var mo = new Mon { p = m, vis = CellPos(m), next = Time.time + 2 }; mo.sr = Billboard("monster", m, 1.6f, false); mons.Add(mo); }
            if (debug.StartsWith("mon"))   // 시험: 바로 앞에 몬스터
            {
                var d = MazeGen.Dirs[dir]; var p = (pos.x + d.dx, pos.y + d.dy);
                if (mons.Count > 0) { mons[0].p = p; mons[0].vis = CellPos(p); }
            }
            Look(); DrawMap();
            nightText.text = $"{night}번째 밤";
        }

        bool Touches(int x, int y)
        {
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx >= 0 && ny >= 0 && nx < maze.W && ny < maze.H && !maze.Wall[nx, ny]) return true;
            }
            return false;
        }

        // 웹 빌드는 물리 모듈이 빠져 CreatePrimitive(충돌체를 붙임)가 실패함: 메시를 직접 만듦
        static Mesh boxMesh, quadMesh;
        static Mesh QuadMesh => quadMesh ??= MakeMesh(new[] { (Vector3.back, Vector3.right, Vector3.up) });
        static Mesh BoxMesh => boxMesh ??= MakeMesh(new[] {
            (Vector3.back, Vector3.right, Vector3.up), (Vector3.forward, Vector3.left, Vector3.up),
            (Vector3.right, Vector3.forward, Vector3.up), (Vector3.left, Vector3.back, Vector3.up),
            (Vector3.up, Vector3.right, Vector3.forward), (Vector3.down, Vector3.right, Vector3.back) });
        /// <summary>한 변 1짜리 면들 (n: 바깥 방향, u·v: 면 위의 오른쪽·위쪽).</summary>
        static Mesh MakeMesh((Vector3 n, Vector3 u, Vector3 v)[] faces)
        {
            var vs = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            bool quad = faces.Length == 1;
            foreach (var (n, u, v) in faces)
            {
                var c = quad ? Vector3.zero : n * .5f; int b = vs.Count;
                vs.Add(c - u * .5f - v * .5f); vs.Add(c + u * .5f - v * .5f); vs.Add(c + u * .5f + v * .5f); vs.Add(c - u * .5f + v * .5f);
                uvs.Add(new(0, 0)); uvs.Add(new(1, 0)); uvs.Add(new(1, 1)); uvs.Add(new(0, 1));
                tris.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            var m = new Mesh(); m.SetVertices(vs); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        GameObject Solid(string name, Mesh mesh)
        {
            var g = new GameObject(name); g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>(); return g;
        }

        Vector3 CellPos((int x, int y) c) => new(c.x * S, 0, c.y * S);

        Material Mat(string name)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            var tex = Resources.Load<Texture2D>("Art/tex/" + name); tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Repeat;
            m = new Material(matBase) { mainTexture = tex };
            return mats[name] = m;
        }

        Sprite Spr(string name)
        {
            if (sprites.TryGetValue(name, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Art/" + (name == "door" ? "tex/" : "sprites/") + name); tex.filterMode = FilterMode.Point;
            return sprites[name] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, 0), 100);
        }

        /// <summary>칸 가운데에 서서 늘 나를 보는 그림 (몬스터, 상자, 출구 문).</summary>
        SpriteRenderer Billboard(string name, (int x, int y) c, float height, bool big)
        {
            var go = new GameObject(name); go.transform.SetParent(world); go.transform.position = CellPos(c);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Spr(name);
            float k = height / (sr.sprite.rect.height / 100f); go.transform.localScale = new Vector3(k, k, 1);
            return sr;
        }

        // ================================================================= 매 프레임
        void Update()
        {
            ReadKeys();
            float dt = Time.deltaTime;
            if (moveT < 1)
            {
                moveT = Mathf.Min(1, moveT + dt / .2f); float e = 1 - (1 - moveT) * (1 - moveT);   // 끝에서 살짝 느려짐
                cam.transform.position = Vector3.Lerp(camFrom, camTo, e) + Vector3.up * Eye + Vector3.up * Mathf.Sin(moveT * Mathf.PI) * .05f;
                cam.transform.rotation = Quaternion.Euler(0, Mathf.LerpAngle(yawFrom, yawTo, e), 0);
                if (moveT >= 1) { Arrive(); if (queued != null) { var q = queued; queued = null; Do(q); } }
            }
            else if (bump > 0)   // 벽에 부딪힘: 살짝 앞으로 갔다 돌아옴
            {
                bump = Mathf.Max(0, bump - dt * 4);
                var f = Quaternion.Euler(0, yawTo, 0) * Vector3.forward;
                cam.transform.position = camTo + Vector3.up * Eye + f * Mathf.Sin(bump * Mathf.PI) * .25f;
            }
            if (playing)
            {
                timeLeft -= dt;
                if (timeLeft <= 0) { timeLeft = 0; Result(false, true); }
                MonstersAct();
            }
            // 횃불 빛: 가까울수록 밝고 따뜻하게, 멀수록 밤빛으로
            var eye = cam.transform.position; var mpb = new MaterialPropertyBlock();
            foreach (var (r, c) in shaded) { mpb.SetColor("_BaseColor", Torch(Vector3.Distance(eye, c + Vector3.up))); r.SetPropertyBlock(mpb); }
            foreach (var m in mons)
            {
                m.vis = Vector3.Lerp(m.vis, CellPos(m.p), 1 - Mathf.Exp(-10 * dt));
                m.flash = Mathf.Max(0, m.flash - dt * 4);
                m.sr.transform.position = m.vis + Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 3 + m.p.x)) * .06f;
                m.sr.color = Color.Lerp(Torch(Vector3.Distance(eye, m.vis + Vector3.up)), new Color(1, .4f, .4f), m.flash);
            }
            foreach (var sr in chests.Values.Append(door)) if (sr != null) sr.color = sr == door ? Color.Lerp(Torch(Vector3.Distance(eye, sr.transform.position)), Color.white, .5f) : Torch(Vector3.Distance(eye, sr.transform.position + Vector3.up));
            foreach (var sr in world.GetComponentsInChildren<SpriteRenderer>()) { var to = sr.transform.position - eye; to.y = 0; if (to.sqrMagnitude > .001f) sr.transform.rotation = Quaternion.LookRotation(to); }
            // 화면 효과와 글
            hurtFlash = Mathf.Max(0, hurtFlash - dt * 2.5f); hurtImg.color = new Color(.85f, .2f, .2f, hurtFlash * .45f);
            swing = Mathf.Max(0, swing - dt * 5); swingImg.color = new Color(1, 1, 1, swing * .8f); swingImg.rectTransform.localRotation = Quaternion.Euler(0, 0, -40 + (1 - swing) * 80);
            atkCool -= dt;
            int s = Mathf.CeilToInt(timeLeft);
            timeText.text = $"{s / 60}:{s % 60:00}"; timeText.color = timeLeft < 20 ? Red : Ink;
            hpText.text = $"체력 {hp}<size=30><color=#7d6e57> / {MaxHp}</color></size>";
            lootText.text = $"전리품 {nightLoot}  <size=24><color=#7d6e57>모은 것 {loot}</color></size>";
            FitCamera();
        }

        Color Torch(float d)
        {
            float k = Mathf.Clamp01(1 - (d - 1.2f) / 9f); k = k * k;
            return Color.Lerp(Night * .9f + new Color(0, 0, 0, 1), new Color(1f, .93f, .8f), k);
        }

        void ReadKeys()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Do("fwd");
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Do("back");
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Do("left");
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Do("right");
            if (kb.spaceKey.wasPressedThisFrame) Do("atk");
            if (kb.mKey.wasPressedThisFrame) Do("map");
        }

        // ================================================================= 움직임
        void Do(string a)
        {
            if (!playing) return;
            if (a == "map") { bigMap.gameObject.SetActive(!bigMap.gameObject.activeSelf); return; }
            if (a == "atk") { Attack(); return; }
            if (moveT < 1) { queued = a; return; }
            if (a == "left" || a == "right")
            {
                yawFrom = dir * 90; dir = (dir + (a == "left" ? 3 : 1)) % 4; yawTo = yawFrom + (a == "left" ? -90 : 90);
                camFrom = camTo; moveT = 0; Sfx("tap", .25f); return;
            }
            var d = MazeGen.Dirs[a == "fwd" ? dir : (dir + 2) % 4];
            var to = (pos.x + d.dx, pos.y + d.dy);
            if (maze.Wall[to.Item1, to.Item2] || mons.Any(m => m.p == to)) { bump = 1; Sfx("tap", .3f); return; }
            camFrom = camTo; pos = to; camTo = CellPos(pos); yawFrom = yawTo = dir * 90; moveT = 0;
            Sfx("click", .18f);
        }

        void Place() { cam.transform.position = camTo + Vector3.up * Eye; cam.transform.rotation = Quaternion.Euler(0, yawTo, 0); }

        void Arrive()
        {
            yawTo = dir * 90; Place(); Look(); DrawMap();
            if (chests.TryGetValue(pos, out var c))
            {
                int got = Random.Range(1, 4); nightLoot += got; Destroy(c.gameObject); chests.Remove(pos);
                Sfx("drop", .7f); Say($"상자에서 전리품 {got}개");
            }
            if (pos == maze.Exit) Result(true);
        }

        /// <summary>보이는 칸을 지도에 표시: 지금 칸 둘레와, 바라보는 쪽 곧은 길 끝까지.</summary>
        void Look()
        {
            void mark(int x, int y) { for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) { int nx = x + dx, ny = y + dy; if (nx >= 0 && ny >= 0 && nx < maze.W && ny < maze.H) seen[nx, ny] = true; } }
            mark(pos.x, pos.y);
            var d = MazeGen.Dirs[dir]; int cx = pos.x, cy = pos.y;
            for (int k = 0; k < 12; k++) { cx += d.dx; cy += d.dy; if (maze.Wall[cx, cy]) { seen[cx, cy] = true; break; } mark(cx, cy); }
        }

        // ================================================================= 몬스터와 싸움
        void MonstersAct()
        {
            var distMap = maze.Bfs(pos);
            foreach (var m in mons)
            {
                int dist = distMap[m.p.x, m.p.y];
                if (dist == 1)   // 붙어 있으면 때림
                {
                    if (Time.time >= m.hit && !debug.StartsWith("mon")) { m.hit = Time.time + 1.3f; hp--; hurtFlash = 1; Sfx("hit", .7f); Say("공격받았어요!"); if (hp <= 0) { Result(false); return; } }
                    continue;
                }
                if (Time.time < m.next) continue;
                m.next = Time.time + (dist >= 0 && dist <= 7 ? .85f : 1.4f) + Random.value * .3f;
                (int, int) step;
                if (dist >= 0 && dist <= 7) step = maze.StepToward(m.p, pos);   // 가까우면 쫓아옴
                else { var opts = MazeGen.Dirs.Select(d => (m.p.x + d.dx, m.p.y + d.dy)).Where(c => !maze.Wall[c.Item1, c.Item2]).ToList(); step = opts[Random.Range(0, opts.Count)]; }
                if (step != pos && !mons.Any(o => o != m && o.p == step)) m.p = step;
            }
        }

        void Attack()
        {
            if (atkCool > 0) return;
            atkCool = .4f; swing = 1;
            var d = MazeGen.Dirs[dir]; var front = (pos.x + d.dx, pos.y + d.dy);
            var m = mons.FirstOrDefault(o => o.p == front);
            if (m == null) { Sfx("tap", .3f); return; }
            m.hp--; m.flash = 1; m.next = Time.time + .6f; Sfx("hit_big", .7f);
            if (m.hp <= 0)
            {
                int got = Random.Range(2, 4); nightLoot += got; Destroy(m.sr.gameObject); mons.Remove(m);
                Sfx("ko", .7f); Say($"몬스터를 물리쳤어요! 전리품 {got}개");
            }
        }

        // ================================================================= 지도
        void DrawMap()
        {
            if (mapTex == null || mapTex.width != maze.W) { mapTex = new Texture2D(maze.W, maze.H) { filterMode = FilterMode.Point }; mapImg.texture = mapTex; }
            for (int x = 0; x < maze.W; x++) for (int y = 0; y < maze.H; y++)
            {
                Color c = !seen[x, y] ? new Color(0, 0, 0, 0) : maze.Wall[x, y] ? Hex("#5f8a4a") : Hex("#f3e7c8");
                if (seen[x, y] && (x, y) == maze.Exit) c = Hex("#f2b23a");
                if (seen[x, y] && chests.ContainsKey((x, y))) c = Hex("#c98a4a");
                mapTex.SetPixel(x, y, c);
            }
            mapTex.SetPixel(pos.x, pos.y, Red);
            mapTex.Apply();
            var arrow = mapImg.transform.Find("arrow") as RectTransform;
            float cell = mapImg.rectTransform.sizeDelta.x / maze.W;
            arrow.anchoredPosition = new Vector2((pos.x + .5f) * cell, (pos.y + .5f) * cell); arrow.localRotation = Quaternion.Euler(0, 0, -dir * 90);
            arrow.sizeDelta = Vector2.one * cell * 1.6f;
            var big = bigMap.GetChild(0).GetComponent<RawImage>(); big.texture = mapTex;
        }

        // ================================================================= 화면 (UI)
        void BuildUi()
        {
            view = Box(root, 0, 0, 1080, ViewH, new Color(0, 0, 0, 0), "view");
            hurtImg = Box(root, 0, 0, 1080, ViewH, new Color(0, 0, 0, 0)).GetComponent<Image>();
            swingImg = Box(root, 560, 620, 520, 40, new Color(1, 1, 1, 0)).GetComponent<Image>(); swingImg.rectTransform.pivot = new Vector2(.5f, .5f);
            // 위쪽 띠: 밤, 남은 시간, 체력, 전리품
            var top = Box(root, 0, 0, 1080, 150, new Color(.97f, .94f, .87f, .85f));
            nightText = Text(top, "", 36, 18, 300, 60, 40, Gold, true);
            timeText = Text(top, "", 340, 10, 400, 90, 72, Ink, true, TextAlignmentOptions.Center);
            hpText = Text(top, "", 760, 20, 290, 60, 46, Red, true, TextAlignmentOptions.Right);
            lootText = Text(top, "", 36, 86, 700, 50, 30, Ink, true);
            // 작은 지도 (오른쪽 위)
            var mapBack = Box(root, 800, 170, 260, 260, new Color(.15f, .18f, .3f, .55f)); Rounded(mapBack);
            mapImg = new GameObject("map", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            var mr = mapImg.rectTransform; mr.SetParent(mapBack, false); mr.anchorMin = mr.anchorMax = new Vector2(0, 1); mr.pivot = new Vector2(0, 1); mr.anchoredPosition = new Vector2(10, -10); mr.sizeDelta = new Vector2(240, 240); mapImg.raycastTarget = false;
            var ar = Box(mapImg.rectTransform, 0, 0, 10, 10, Red, "arrow"); ar.anchorMin = ar.anchorMax = Vector2.zero; ar.pivot = new Vector2(.5f, .5f); ar.GetComponent<Image>().sprite = MakeArrow();
            msg = Text(root, "", 0, 1020, 1080, 60, 36, Color.white, true, TextAlignmentOptions.Center); msg.outlineWidth = .2f; msg.outlineColor = new Color32(40, 40, 70, 255);
            // 조작판
            var pad = Box(root, 0, ViewH, 1080, 1920 - ViewH, Cream, "pad");
            Box(pad, 0, 0, 1080, 6, Hex("#e0b84a"));
            Btn(pad, "왼쪽으로", 50, 60, 300, 190, () => Do("left"), Hex("#d7e6f7"));
            Btn(pad, "앞으로", 390, 60, 300, 190, () => Do("fwd"), Hex("#a9c8ef"));
            Btn(pad, "오른쪽으로", 730, 60, 300, 190, () => Do("right"), Hex("#d7e6f7"));
            Btn(pad, "공격", 50, 280, 300, 190, () => Do("atk"), Hex("#f4b7a6"));
            Btn(pad, "뒤로", 390, 280, 300, 190, () => Do("back"), Hex("#d7e6f7"));
            Btn(pad, "지도", 730, 280, 300, 190, () => Do("map"), Hex("#f3dc9a"));
            Text(pad, "키보드: W A S D 또는 화살표로 이동, 스페이스 공격, M 지도", 0, 520, 1080, 50, 26, Dim, false, TextAlignmentOptions.Center);
            // 큰 지도
            bigMap = Box(root, 90, 200, 900, 900, new Color(.15f, .18f, .3f, .85f), "bigmap"); Rounded(bigMap);
            var bi = new GameObject("img", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); var br = bi.rectTransform; br.SetParent(bigMap, false);
            br.anchorMin = br.anchorMax = new Vector2(.5f, .5f); br.sizeDelta = new Vector2(860, 860); bi.raycastTarget = false;
            bigMap.gameObject.SetActive(false);
            overlay = Box(root, 0, 0, 1080, 1920, new Color(.97f, .94f, .87f, .96f), "overlay");
            overlay.GetComponent<Image>().raycastTarget = true;
        }

        void StartCard()
        {
            playing = false; Clear(overlay); overlay.gameObject.SetActive(true);
            Text(overlay, $"{night}번째 밤", 0, 560, 1080, 120, 96, Gold, true, TextAlignmentOptions.Center);
            Text(overlay, $"미로의 문이 닫혔어요.\n{Mathf.CeilToInt(timeLimit)}초 안에 출구(빛나는 문)를 찾지 못하면 쓰러져요.\n상자에는 전리품이, 덩굴 괴물에게는 공격이 기다려요.", 80, 720, 920, 240, 34, Ink, false, TextAlignmentOptions.Center);
            Btn(overlay, "미로로 들어가기", 290, 1040, 500, 150, () => { overlay.gameObject.SetActive(false); playing = true; Sfx("wave", .6f); }, Hex("#f2a83f"), 44);
        }

        void Result(bool win, bool timeout = false)
        {
            if (!playing && debug.Length == 0 && overlay.gameObject.activeSelf) return;
            playing = false; bigMap.gameObject.SetActive(false); Clear(overlay); overlay.gameObject.SetActive(true);
            if (win)
            {
                loot += nightLoot; Sfx("win", .8f);
                Text(overlay, "탈출!", 0, 520, 1080, 140, 110, Gold, true, TextAlignmentOptions.Center);
                Text(overlay, $"남은 시간 {Mathf.CeilToInt(timeLeft)}초\n이번 밤 전리품 {nightLoot}개, 모은 전리품 {loot}개", 80, 700, 920, 140, 36, Ink, false, TextAlignmentOptions.Center);
                Btn(overlay, "다음 밤으로", 290, 920, 500, 150, () => { night++; NewNight(); StartCard(); }, Hex("#a9c8ef"), 44);
            }
            else
            {
                Sfx("lose", .8f);
                Text(overlay, timeout ? "시간이 다 됐어요" : "쓰러졌어요", 0, 520, 1080, 140, 90, Red, true, TextAlignmentOptions.Center);
                Text(overlay, $"{night}번째 밤의 미로에 갇혔어요.\n이번 밤 전리품 {nightLoot}개를 잃었어요.", 80, 700, 920, 140, 36, Ink, false, TextAlignmentOptions.Center);
                Btn(overlay, "다시 1번째 밤부터", 290, 920, 500, 150, () => { night = 1; loot = 0; NewNight(); StartCard(); }, Hex("#f4b7a6"), 40);
            }
        }

        float sayUntil;
        void Say(string s) { msg.text = s; sayUntil = Time.time + 1.6f; CancelInvoke(nameof(Unsay)); Invoke(nameof(Unsay), 1.6f); }
        void Unsay() { if (Time.time >= sayUntil - .01f) msg.text = ""; }

        /// <summary>미로 그림은 화면 위쪽(조작판 위)에만: UI의 view 칸이 화면에서 차지하는 픽셀에 카메라를 맞춤.</summary>
        void FitCamera()
        {
            var cs = new Vector3[4]; view.GetWorldCorners(cs);
            cam.pixelRect = new Rect(cs[0].x, cs[0].y, cs[2].x - cs[0].x, cs[2].y - cs[0].y);
        }

        // ---- 작은 UI 도구 (1080×1920, 왼쪽 위 기준)
        RectTransform Box(Transform p, float x, float y, float w, float h, Color c, string name = "box")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(p, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            var img = go.GetComponent<Image>(); img.sprite = white; img.color = c; img.raycastTarget = false; return rt;
        }
        TextMeshProUGUI Text(Transform p, string s, float x, float y, float w, float h, float size, Color c, bool title = false, TextAlignmentOptions a = TextAlignmentOptions.Left)
        {
            var go = new GameObject("text", typeof(RectTransform)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(p, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            var t = go.AddComponent<TextMeshProUGUI>(); t.font = title ? titleFont : bodyFont; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false; return t;
        }
        void Btn(Transform p, string label, float x, float y, float w, float h, System.Action click, Color fill, float size = 46)
        {
            Rounded(Box(p, x + 3, y + 8, w, h, new Color(.3f, .2f, .1f, .2f)));
            var rt = Rounded(Box(p, x, y, w, h, fill, "button")); rt.GetComponent<Image>().raycastTarget = true;
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
            Text(rt, label, 0, 0, w, h, size, Ink, true, TextAlignmentOptions.Center);
        }
        RectTransform Rounded(RectTransform rt) { var img = rt.GetComponent<Image>(); img.sprite = round; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.2f; return rt; }
        static void Clear(Transform t) { foreach (Transform c in t) Destroy(c.gameObject); }

        static Sprite MakeRound()
        {
            const int N = 48, R0 = 16; var t = new Texture2D(N, N); var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float cx = Mathf.Clamp(x + .5f, R0, N - R0), cy = Mathf.Clamp(y + .5f, R0, N - R0);
                float d = Mathf.Sqrt((x + .5f - cx) * (x + .5f - cx) + (y + .5f - cy) * (y + .5f - cy));
                float a = Mathf.Clamp01(R0 - d + .5f); bool rim = d > R0 - 3.5f || Mathf.Min(Mathf.Min(x, N - 1 - x), Mathf.Min(y, N - 1 - y)) < 3; float v = rim ? .78f : 1f;
                px[y * N + x] = new Color(v, v, v, a);
            }
            t.SetPixels(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, N, N), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, new Vector4(R0 + 2, R0 + 2, R0 + 2, R0 + 2));
        }
        static Sprite MakeArrow()
        {
            const int N = 16; var t = new Texture2D(N, N) { filterMode = FilterMode.Point }; var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float half = (N - 1 - y) * .5f; px[y * N + x] = Mathf.Abs(x - 7.5f) <= half && y >= 2 ? Color.white : new Color(0, 0, 0, 0); }
            t.SetPixels(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, N, N), Vector2.one * .5f);
        }

        readonly Dictionary<string, AudioClip> clips = new(); AudioSource au;
        void Sfx(string name, float vol)
        {
            if (au == null) au = gameObject.AddComponent<AudioSource>();
            if (!clips.TryGetValue(name, out var c)) clips[name] = c = Resources.Load<AudioClip>("Audio/" + name);
            if (c != null) au.PlayOneShot(c, vol);
        }
    }
}
