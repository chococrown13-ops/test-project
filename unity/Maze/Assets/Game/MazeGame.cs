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
    public sealed partial class MazeGame : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (FindAnyObjectByType<MazeGame>() == null) new GameObject("MazeGame").AddComponent<MazeGame>(); }

        // ---- 모양 (밝은 크림 화면 + 밤의 미로)
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static readonly Color Cream = Hex("#f6efe0"), Ink = Hex("#3a2a18"), Dim = Hex("#7d6e57"), Gold = Hex("#c27a10"), Red = Hex("#d9534a"), Sky = Hex("#a9c8ef"), Night = Hex("#3d4a7a");
        const float S = 2f, WallH = 2.4f, Eye = 1.05f;   // 칸 크기, 벽 높이, 눈높이
        const float ViewH = 1920;                        // 미로 화면이 화면 전체, 조작은 그 위에 반투명으로

        // ---- 상태
        MazeGen maze; int night = 1;   // night: 미로 깊이 (탈출한 횟수 + 1, 임시 난이도)
        float timeLeft, timeLimit; bool playing;
        (int x, int y) pos; int dir;                     // 0 북 1 동 2 남 3 서
        Vector3 camFrom, camTo; float yawFrom, yawTo, moveT = 1, bump;
        readonly List<(Renderer r, Vector3 c)> shaded = new();
        readonly List<Mon> mons = new();
        readonly Dictionary<(int, int), SpriteRenderer> chests = new();
        SpriteRenderer door; bool[,] seen;
        float hurtFlash, swing;
        string queued, held;                            // 움직이는 동안 누른 버튼 하나는 기억, 누르고 있는 방향

        sealed class Mon { public (int x, int y) p; public Vector3 vis; public float next, hit, flash, lunge, calm; public SpriteRenderer sr; public List<FoeState> group; }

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
            LoadGame();
            if (debug.Length > 0) DebugStart();
            else ShowDay("home");
        }

        static TMP_FontAsset Font(string path) => TMP_FontAsset.CreateFontAsset(Resources.Load<UnityEngine.Font>(path), 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);

        // ================================================================= 미로 세우기
        void NewNight()
        {
            foreach (Transform c in world) Destroy(c.gameObject);
            shaded.Clear(); mons.Clear(); chests.Clear(); held = null; queued = null; inBattle = false; if (arena != null) { Destroy(arena.gameObject); arena = null; } HealParty();
            nightGold = 0; nightItems.Clear(); rescued = null; fallen.Clear(); dogNext = Time.time + 12;
            int cells = 4 + night, seed = debug.Length > 0 ? 7 : Random.Range(1, 99999);
            maze = new MazeGen(cells, seed, 2 + night / 2, night);
            seen = new bool[maze.W, maze.H];
            pos = maze.Start; dir = 0;
            for (int k = 0; k < 4; k++) { var d = MazeGen.Dirs[k]; if (!maze.Wall[pos.x + d.dx, pos.y + d.dy]) { dir = k; break; } }   // 열린 쪽을 보고 시작
            timeLimit = timeLeft = 50 + cells * 14; moveT = 1;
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
            // 가끔 길 잃은 동물 (데리고 나가면 내 가축)
            lostAt = null; lostSprite = null;
            if (Random.value < .35f || debug.Contains("lost"))
            {
                var dist = maze.Bfs(maze.Start); var cand = new List<(int, int)>();
                for (int x = 0; x < maze.W; x++) for (int y = 0; y < maze.H; y++) if (!maze.Wall[x, y] && dist[x, y] >= 4 && !maze.Chests.Contains((x, y)) && (x, y) != maze.Exit) cand.Add((x, y));
                if (cand.Count > 0)
                {
                    lostKind = Random.value < .15f ? "glowsheep" : new[] { "chicken", "sheep", "pig", "cow" }[Random.Range(0, 4)];
                    lostAt = cand[Random.Range(0, cand.Count)]; lostSprite = Billboard(lostKind, lostAt.Value, .9f, false);
                }
            }
            if (debug.Contains("battle"))   // 시험: 바로 앞에 괴물 → 곧 전투
            {
                var d = MazeGen.Dirs[dir]; var p = (pos.x + d.dx, pos.y + d.dy);
                if (mons.Count > 0) { mons[0].p = p; mons[0].vis = CellPos(p); }
            }
            Look(); DrawMap();
            nightText.text = $"{day}일째 밤 · 깊이 {night}";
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
            var tex = Resources.Load<Texture2D>("Art/" + (name == "door" ? "tex/" : "sprites/") + name) ?? Resources.Load<Texture2D>("Art/items/" + name); tex.filterMode = FilterMode.Point;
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
            DayTick(); FarmTick();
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
            if (formDirty) { formDirty = false; StartCard(); }
            if (playing && inBattle) BattleTick(dt);   // 전투 중에는 미로 시간이 멈춤
            else if (playing)
            {
                timeLeft -= dt;
                if (timeLeft <= 0) { timeLeft = 0; Result(false, true); }
                MonstersAct();
                if (held != null && moveT >= 1 && bump <= 0 && !inBattle) Do(held);   // 누르고 있으면 계속 걸음
            }
            // 횃불 빛: 가까울수록 밝고 따뜻하게, 멀수록 밤빛으로
            var eye = cam.transform.position; var mpb = new MaterialPropertyBlock();
            foreach (var (r, c) in shaded) { mpb.SetColor("_BaseColor", Torch(Vector3.Distance(eye, c + Vector3.up))); r.SetPropertyBlock(mpb); }
            foreach (var m in mons)
            {
                m.vis = Vector3.Lerp(m.vis, CellPos(m.p), 1 - Mathf.Exp(-10 * dt));
                m.flash = Mathf.Max(0, m.flash - dt * 4);
                m.lunge = Mathf.Max(0, m.lunge - dt * 5);
                var toMe = (camTo - m.vis).normalized;
                m.sr.transform.position = m.vis + Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 3 + m.p.x)) * .06f + toMe * Mathf.Sin(m.lunge * Mathf.PI) * .45f;
                m.sr.color = Color.Lerp(Torch(Vector3.Distance(eye, m.vis + Vector3.up)), new Color(1, .4f, .4f), m.flash);
            }
            foreach (var sr in chests.Values.Append(door)) if (sr != null) sr.color = sr == door ? Color.Lerp(Torch(Vector3.Distance(eye, sr.transform.position)), Color.white, .5f) : Torch(Vector3.Distance(eye, sr.transform.position + Vector3.up));
            foreach (var sr in world.GetComponentsInChildren<SpriteRenderer>()) { var to = sr.transform.position - eye; to.y = 0; if (to.sqrMagnitude > .001f) sr.transform.rotation = Quaternion.LookRotation(to); }
            // 화면 효과와 글
            hurtFlash = Mathf.Max(0, hurtFlash - dt * 2.5f); hurtImg.color = new Color(.85f, .2f, .2f, hurtFlash * .45f);
            swing = Mathf.Max(0, swing - dt * 5); swingImg.color = new Color(1, 1, 1, swing * .8f); swingImg.rectTransform.localRotation = Quaternion.Euler(0, 0, -40 + (1 - swing) * 80);
            TickPops();
            int s = Mathf.CeilToInt(timeLeft);
            timeText.text = $"{s / 60}:{s % 60:00}"; timeText.color = timeLeft < 20 ? Red : Ink;
            hpText.text = $"일행 {Alive}";
            lootText.text = $"이번 밤 {nightGold}골드" + (nightItems.Count > 0 ? " · " + string.Join(" ", nightItems.Select(kv => $"{ItemName(kv.Key)} {kv.Value}")) : "") + (rescued != null ? $" · {ItemName(rescued)} 데려가는 중" : "");
            if (playing && !inBattle && HasDog && Time.time >= dogNext) { dogNext = Time.time + 15; DogHint(); }
            FitCamera();
        }

        Color Torch(float d)
        {
            float k = Mathf.Clamp01(1 - (d - 1.2f) / 9f); k = k * k;
            return Color.Lerp(Night * .9f + new Color(0, 0, 0, 1), new Color(1f, .93f, .8f), k);
        }

        bool heldByKey;
        void ReadKeys()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Do("fwd");
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Do("back");
            bool kf = kb.wKey.isPressed || kb.upArrowKey.isPressed, kbk = kb.sKey.isPressed || kb.downArrowKey.isPressed;
            if (kf || kbk) held = kf ? "fwd" : "back"; else if (heldByKey) held = null;
            heldByKey = kf || kbk;
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Do("left");
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Do("right");
            if (kb.mKey.wasPressedThisFrame) Do("map");
        }

        // ================================================================= 움직임
        void Do(string a)
        {
            if (!playing) return;
            if (a == "map") { bigMap.gameObject.SetActive(!bigMap.gameObject.activeSelf); return; }
            if (inBattle) return;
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
                Destroy(c.gameObject); chests.Remove(pos);
                int gold = Random.Range(8, 21) * night; nightGold += gold; string extra = "";
                float r = Random.value;
                if (r < .45f) { var sd = "seed_" + Crops[Random.Range(0, Crops.Length)].id; int n = Random.Range(1, 3); Add(nightItems, sd, n); extra = $" · {ItemName(sd)} {n}개"; }
                else if (r < .7f) { foreach (var h in party) if (h != null && h.hp > 0) h.hp = Mathf.Min(h.Max, h.hp + h.Max * .35f); extra = " · 회복약으로 일행 회복"; Sfx("heal", .7f); }
                Sfx("drop", .7f); Say($"상자에서 {gold}골드{extra}");
            }
            if (lostAt != null && pos == lostAt.Value)
            {
                rescued = lostKind; lostAt = null; if (lostSprite != null) Destroy(lostSprite.gameObject);
                Sfx("buff", .7f); Say($"길 잃은 {ItemName(rescued)}! 출구까지 데려가요");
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
                if (Time.time < m.calm) continue;   // 전투 시간이 끝나 헤어진 괴물: 잠깐 멈춤
                if (dist == 1)   // 붙으면 자동 전투 (한 번에 한 마리)
                {
                    if (!inBattle && moveT >= 1 && bump <= 0) { StartBattle(m); return; }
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

        /// <summary>떠오르며 사라지는 숫자.</summary>
        void Pop(string s, Color c, Vector2 at, float size = 110)
        {
            var t = Text(root, s, at.x - 200, at.y, 400, 140, size, c, true, TextAlignmentOptions.Center); t.outlineWidth = .3f; t.outlineColor = new Color32(40, 30, 60, 255);
            pops.Add((t, Time.time));
        }
        readonly List<(TextMeshProUGUI t, float born)> pops = new();
        void TickPops()
        {
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var (t, born) = pops[i]; float a = (Time.time - born) / .8f;
                if (a >= 1) { Destroy(t.gameObject); pops.RemoveAt(i); continue; }
                t.rectTransform.anchoredPosition += new Vector2(0, 120 * Time.deltaTime); var c = t.color; c.a = 1 - a * a; t.color = c;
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
            // 화면을 좌우로 밀면 90도 돌기 (화면을 끄는 느낌: 왼쪽으로 밀면 오른쪽을 봄). 패드·지도는 이 위에 있어 먼저 눌림
            var swipe = Box(root, 0, 0, 1080, ViewH, new Color(0, 0, 0, 0), "swipe"); swipe.GetComponent<Image>().raycastTarget = true;
            swipe.gameObject.AddComponent<SwipeArea>().turn = dir => Do(dir < 0 ? "right" : "left");
            hurtImg = Box(root, 0, 0, 1080, ViewH, new Color(0, 0, 0, 0)).GetComponent<Image>();
            swingImg = Box(root, 560, 620, 520, 40, new Color(1, 1, 1, 0)).GetComponent<Image>(); swingImg.rectTransform.pivot = new Vector2(.5f, .5f);
            // 위쪽 띠: 밤, 남은 시간, 체력, 전리품
            var top = Box(root, 0, 0, 1080, 150, new Color(.97f, .94f, .87f, .85f));
            nightText = Text(top, "", 36, 18, 300, 60, 40, Gold, true);
            timeText = Text(top, "", 340, 10, 400, 90, 72, Ink, true, TextAlignmentOptions.Center);
            hpText = Text(top, "", 760, 20, 290, 60, 46, Red, true, TextAlignmentOptions.Right);
            lootText = Text(top, "", 36, 86, 700, 50, 30, Ink, true);
            // 작은 지도 (오른쪽 위): 누르면 큰 지도
            var mapBack = Box(root, 800, 170, 260, 260, new Color(.15f, .18f, .3f, .55f), "minimap"); Rounded(mapBack);
            mapBack.GetComponent<Image>().raycastTarget = true; mapBack.gameObject.AddComponent<Button>().onClick.AddListener(() => Do("map"));
            mapImg = new GameObject("map", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            var mr = mapImg.rectTransform; mr.SetParent(mapBack, false); mr.anchorMin = mr.anchorMax = new Vector2(0, 1); mr.pivot = new Vector2(0, 1); mr.anchoredPosition = new Vector2(10, -10); mr.sizeDelta = new Vector2(240, 240); mapImg.raycastTarget = false;
            var ar = Box(mapImg.rectTransform, 0, 0, 10, 10, Red, "arrow"); ar.anchorMin = ar.anchorMax = Vector2.zero; ar.pivot = new Vector2(.5f, .5f); ar.GetComponent<Image>().sprite = MakeArrow();
            msg = Text(root, "", 0, 1180, 1080, 60, 38, Color.white, true, TextAlignmentOptions.Center); msg.outlineWidth = .2f; msg.outlineColor = new Color32(40, 40, 70, 255);
            // 십자 패드: 왼쪽 아래, 반투명
            const float C = 150, PX = 36, PY = 1920 - 40 - C * 3;
            var plate = Box(root, PX - 10, PY - 10, C * 3 + 20, C * 3 + 20, new Color(0, 0, 0, 0), "pad");
            Rounded(Box(plate, C + 4, 0, C + 2, C * 3 + 20, new Color(1, 1, 1, .18f))); Rounded(Box(plate, 0, C + 4, C * 3 + 20, C + 2, new Color(1, 1, 1, .18f)));
            PadKey(root, "fwd", PX + C, PY, C, C, 0);
            PadKey(root, "back", PX + C, PY + C * 2, C, C, 180);
            PadKey(root, "left", PX, PY + C, C, C, 90);
            PadKey(root, "right", PX + C * 2, PY + C, C, C, -90);
            var hub = Box(root, PX + C + 40, PY + C + 40, C - 80, C - 80, new Color(1, 1, 1, .25f)); hub.GetComponent<Image>().sprite = Circle();
            // 큰 지도
            bigMap = Box(root, 90, 460, 900, 900, new Color(.15f, .18f, .3f, .85f), "bigmap"); Rounded(bigMap);
            bigMap.GetComponent<Image>().raycastTarget = true; bigMap.gameObject.AddComponent<Button>().onClick.AddListener(() => Do("map"));   // 누르면 닫힘
            var bi = new GameObject("img", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); var br = bi.rectTransform; br.SetParent(bigMap, false);
            br.anchorMin = br.anchorMax = new Vector2(.5f, .5f); br.sizeDelta = new Vector2(860, 860); bi.raycastTarget = false;
            bigMap.gameObject.SetActive(false);
            overlay = Box(root, 0, 0, 1080, 1920, new Color(.97f, .94f, .87f, 1), "overlay");
            overlay.GetComponent<Image>().raycastTarget = true;
        }

        /// <summary>밤이 끝남: 탈출(전리품 모두, 깊이 +1), 미로 시간 끝(살아남은 영웅은 돌아옴, 전리품은 잃음), 모두 쓰러짐.</summary>
        void Result(bool win, bool timeout = false, string why = null)
        {
            if (!playing && debug.Length == 0 && overlay.gameObject.activeSelf) return;
            playing = false; held = null; if (arena != null) { Destroy(arena.gameObject); arena = null; } inBattle = false; bigMap.gameObject.SetActive(false); Clear(overlay); overlay.gameObject.SetActive(true);
            string lost = fallen.Count > 0 ? $"\n<color=#cf4a3f>떠난 영웅: {string.Join(", ", fallen)}</color>" : "";
            if (win)
            {
                gold += nightGold; foreach (var kv in nightItems) Add(items, kv.Key, kv.Value);
                string got = $"{nightGold}골드" + (nightItems.Count > 0 ? " · " + string.Join(" · ", nightItems.Select(kv => $"{ItemName(kv.Key)} {kv.Value}개")) : "");
                if (rescued != null) { animals.Add(new Animal { kind = rescued }); got += $"\n{Ga(ItemName(rescued))} 우리 집 가축이 됐어요"; }
                escapes++; Sfx("win", .8f);
                Text(overlay, "탈출!", 0, 480, 1080, 140, 110, Gold, true, TextAlignmentOptions.Center);
                Text(overlay, $"남은 시간 {Mathf.CeilToInt(timeLeft)}초 · 미로 깊이 {escapes + 1}로\n{got}{lost}", 60, 660, 960, 260, 34, Ink, false, TextAlignmentOptions.Center);
            }
            else if (timeout)
            {
                Sfx("lose", .8f);
                Text(overlay, "미로 시간이 다 됐어요", 0, 480, 1080, 140, 76, Red, true, TextAlignmentOptions.Center);
                Text(overlay, $"살아남은 영웅 {roster.Count(h => party.Contains(h))}명은 집으로 돌아왔어요\n이번 밤 전리품은 미로에 두고 왔어요{lost}", 60, 660, 960, 260, 34, Ink, false, TextAlignmentOptions.Center);
            }
            else
            {
                Sfx("lose", .8f);
                Text(overlay, why ?? "일행이 모두 쓰러졌어요", 0, 480, 1080, 140, 76, Red, true, TextAlignmentOptions.Center);
                Text(overlay, $"미로에 들어간 영웅이 모두 떠났어요\n집과 텃밭, 가축은 그대로예요{lost}", 60, 660, 960, 260, 34, Ink, false, TextAlignmentOptions.Center);
            }
            useTorch = false; SaveGame();
            Btn(overlay, $"집으로 · {day + 1}일째 아침", 240, 980, 600, 150, () => { NextDay(); showMorning = true; ShowDay("home"); }, win ? Hex("#a9c8ef") : Hex("#f4b7a6"), 42);
        }

        float sayUntil;
        void Say(string s) { msg.text = s; sayUntil = Time.time + 1.6f; CancelInvoke(nameof(Unsay)); Invoke(nameof(Unsay), 1.6f); }
        void Unsay() { if (Time.time >= sayUntil - .01f) msg.text = ""; }

        /// <summary>미로 그림은 화면 위쪽(조작판 위)에만: UI의 view 칸이 화면에서 차지하는 픽셀에 카메라를 맞춤.</summary>
        void FitCamera()
        {
            var cs = new Vector3[4]; view.GetWorldCorners(cs);
            cam.pixelRect = new Rect(cs[0].x, cs[0].y, cs[2].x - cs[0].x, cs[2].y - cs[0].y);
            cam.fieldOfView = Mathf.Min(100, Camera.HorizontalToVerticalFieldOfView(70, cam.aspect));   // 세로로 긴 화면이라 가로 시야 70도에 맞춤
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
        /// <summary>십자 패드 한 칸: 누르면 바로 한 번, 앞·뒤는 누르고 있으면 계속.</summary>
        void PadKey(Transform p, string a, float x, float y, float w, float h, float rot)
        {
            Color idle = new Color(1, 1, 1, .32f), on = new Color(.66f, .8f, .96f, .6f);
            var rt = Rounded(Box(p, x + 3, y + 3, w - 6, h - 6, idle, a)); var img = rt.GetComponent<Image>(); img.raycastTarget = true;
            var ar = Box(rt, 0, 0, 64, 64, new Color(.16f, .12f, .08f, .6f)); ar.pivot = new Vector2(.5f, .5f); ar.anchoredPosition = new Vector2((w - 6) / 2, -(h - 6) / 2); ar.localRotation = Quaternion.Euler(0, 0, rot); ar.GetComponent<Image>().sprite = MakeArrow();
            var k = rt.gameObject.AddComponent<PadButton>();
            k.down = () => { img.color = on; if (a == "fwd" || a == "back") held = a; Do(a); };
            k.up = () => { img.color = idle; if (held == a) held = null; };
        }
        Sprite circle;
        Sprite Circle()
        {
            if (circle != null) return circle;
            const int N = 64; var t = new Texture2D(N, N); var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float d = new Vector2(x + .5f - N / 2f, y + .5f - N / 2f).magnitude; px[y * N + x] = new Color(1, 1, 1, Mathf.Clamp01(N / 2f - d)); }
            t.SetPixels(px); t.Apply(); return circle = Sprite.Create(t, new Rect(0, 0, N, N), Vector2.one * .5f);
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

    /// <summary>누름·뗌을 따로 알려 주는 버튼 (십자 패드용).</summary>
    public sealed class PadButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action down, up; bool on;
        public void OnPointerDown(PointerEventData e) { on = true; down?.Invoke(); }
        public void OnPointerUp(PointerEventData e) { if (on) { on = false; up?.Invoke(); } }
        public void OnPointerExit(PointerEventData e) { if (on) { on = false; up?.Invoke(); } }
    }

    /// <summary>화면을 옆으로 밀면 한 번 돌기 (밀던 중 문턱을 넘는 순간 바로, 한 번 밀 때 한 번만).</summary>
    public sealed class SwipeArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IBeginDragHandler, IEndDragHandler
    {
        public System.Action<int> turn; bool fired;
        public void OnPointerDown(PointerEventData e) => fired = false;
        public void OnBeginDrag(PointerEventData e) => fired = false;
        public void OnEndDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e)
        {
            if (fired) return;
            var d = e.position - e.pressPosition;
            if (Mathf.Abs(d.x) > Screen.width * .08f && Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.2f) { fired = true; turn?.Invoke(d.x < 0 ? -1 : 1); }
        }
    }
}
