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
        float hurtFlash, swing;
        string queued, held;                            // 움직이는 동안 누른 버튼 하나는 기억, 누르고 있는 방향
        Mon foe; float myNext;                          // 자동 전투 중인 괴물, 내 다음 공격 시각
        const int MyAtk = 1; const float MyGap = .7f, FoeGap = 1.4f;
        RectTransform foeBar; Image foeFill; TextMeshProUGUI foeName;

        sealed class Mon { public (int x, int y) p; public Vector3 vis; public int hp = 3, max = 3; public float next, hit, flash, lunge; public SpriteRenderer sr; }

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
            shaded.Clear(); mons.Clear(); chests.Clear(); foe = null; held = null; queued = null; if (foeBar != null) foeBar.gameObject.SetActive(false);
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
            foreach (var m in maze.Monsters) { int mh = 2 + night; var mo = new Mon { p = m, vis = CellPos(m), next = Time.time + 2, hp = mh, max = mh }; mo.sr = Billboard("monster", m, 1.6f, false); mons.Add(mo); }
            if (debug.StartsWith("mon") || debug.StartsWith("duel"))   // 시험: 바로 앞에 몬스터 (mon은 끝나지 않는 싸움)
            {
                var d = MazeGen.Dirs[dir]; var p = (pos.x + d.dx, pos.y + d.dy);
                if (mons.Count > 0) { mons[0].p = p; mons[0].vis = CellPos(p); if (debug.StartsWith("mon")) mons[0].hp = mons[0].max = 999; }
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
                if (held != null && moveT >= 1 && bump <= 0 && foe == null) Do(held);   // 누르고 있으면 계속 걸음
                Fight(dt);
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
            hpText.text = $"체력 {hp}<size=30><color=#7d6e57> / {MaxHp}</color></size>";
            lootText.text = $"전리품 {nightLoot}  <size=24><color=#7d6e57>모은 것 {loot}</color></size>";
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
            if (foe != null) return;   // 자동 전투 중에는 못 움직임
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
                if (dist == 1)   // 붙으면 자동 전투 (한 번에 한 마리)
                {
                    if (foe == null && moveT >= 1) StartFight(m);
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

        /// <summary>괴물과 붙으면 그쪽을 보고 자동으로 주고받음. 시간은 계속 흐름.</summary>
        void StartFight(Mon m)
        {
            foe = m; held = null; queued = null; bigMap.gameObject.SetActive(false);
            int want = System.Array.FindIndex(MazeGen.Dirs, d => (pos.x + d.dx, pos.y + d.dy) == m.p);
            if (want >= 0 && want != dir)
            {
                int turn = (want - dir + 4) % 4; yawFrom = dir * 90; yawTo = yawFrom + (turn == 3 ? -90 : turn * 90);
                dir = want; camFrom = camTo; moveT = 0;
            }
            myNext = Time.time + .45f; m.hit = Time.time + 1.0f;
            foeBar.gameObject.SetActive(true); foeName.text = debug.StartsWith("mon") ? "덩굴 괴물 · 시험" : $"덩굴 괴물 · 체력 {m.max}";
            Sfx("wave", .5f); Say("자동 전투!");
        }

        void Fight(float dt)
        {
            if (foe == null) return;
            foeFill.fillAmount = Mathf.Lerp(foeFill.fillAmount, foe.hp / (float)foe.max, 1 - Mathf.Exp(-12 * dt));
            if (moveT < 1) return;   // 돌아보는 중
            if (Time.time >= myNext)
            {
                myNext = Time.time + MyGap; swing = 1; foe.hp -= MyAtk; foe.flash = 1; Sfx("hit_big", .6f);
                Pop($"-{MyAtk}", Color.white, new Vector2(540 + Random.Range(-80, 80), 330));
                if (foe.hp <= 0)
                {
                    int got = Random.Range(2, 4); nightLoot += got; Destroy(foe.sr.gameObject); mons.Remove(foe); foe = null;
                    foeBar.gameObject.SetActive(false); Sfx("ko", .7f); Say($"물리쳤어요 · 전리품 {got}개"); DrawMap(); return;
                }
            }
            if (Time.time >= foe.hit)
            {
                foe.hit = Time.time + FoeGap; foe.lunge = 1;
                if (debug.StartsWith("mon")) return;
                hp--; hurtFlash = 1; Sfx("hit", .7f);
                Pop("-1", Hex("#ff6b5e"), new Vector2(540, 880));
                if (hp <= 0) { foe = null; foeBar.gameObject.SetActive(false); Result(false); }
            }
        }

        /// <summary>떠오르며 사라지는 숫자.</summary>
        void Pop(string s, Color c, Vector2 at)
        {
            var t = Text(root, s, at.x - 200, at.y, 400, 140, 110, c, true, TextAlignmentOptions.Center); t.outlineWidth = .3f; t.outlineColor = new Color32(40, 30, 60, 255);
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
            // 괴물 체력 (자동 전투 중)
            foeBar = Rounded(Box(root, 40, 175, 720, 110, new Color(.15f, .18f, .3f, .7f), "foebar"));
            foeName = Text(foeBar, "", 24, 8, 680, 46, 34, Color.white, true);
            var fb = Rounded(Box(foeBar, 24, 58, 672, 34, new Color(0, 0, 0, .35f)));
            foeFill = Box(fb, 4, 4, 664, 26, Hex("#e0604f")).GetComponent<Image>(); foeFill.type = Image.Type.Filled; foeFill.fillMethod = Image.FillMethod.Horizontal; foeFill.fillAmount = 1;
            foeBar.gameObject.SetActive(false);
            // 조작판: 왼쪽 십자 패드, 오른쪽 지도
            var pad = Box(root, 0, ViewH, 1080, 1920 - ViewH, Cream, "pad");
            Box(pad, 0, 0, 1080, 6, Hex("#e0b84a"));
            const float C = 196, PX = 40, PY = 60;
            var plate = Box(pad, PX - 14, PY - 14, C * 3 + 28, C * 3 + 28, new Color(0, 0, 0, 0));
            Rounded(Box(plate, C + 6, 0, C + 4, C * 3 + 28, Hex("#d8cdb4"))); Rounded(Box(plate, 0, C + 6, C * 3 + 28, C + 4, Hex("#d8cdb4")));
            PadKey(pad, "fwd", PX + C, PY, C, C, 0, "앞");
            PadKey(pad, "back", PX + C, PY + C * 2, C, C, 180, "뒤");
            PadKey(pad, "left", PX, PY + C, C, C, 90, "돌기");
            PadKey(pad, "right", PX + C * 2, PY + C, C, C, -90, "돌기");
            var hub = Box(pad, PX + C + 48, PY + C + 48, C - 96, C - 96, Hex("#c9bc9f")); hub.GetComponent<Image>().sprite = Circle();
            Btn(pad, "지도", 730, 90, 300, 170, () => Do("map"), Hex("#f3dc9a"));
            Text(pad, "괴물과 마주치면\n자동으로 싸워요", 700, 300, 360, 120, 32, Ink, false, TextAlignmentOptions.Center);
            Text(pad, "싸우는 동안에도\n시간은 흘러요", 700, 430, 360, 120, 28, Dim, false, TextAlignmentOptions.Center);
            Text(pad, "키보드: W A S D 또는 화살표, M 지도 · 누르고 있으면 계속 걸음", 0, 680, 1080, 46, 24, Dim, false, TextAlignmentOptions.Center);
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
            Text(overlay, $"미로의 문이 닫혔어요.\n{Mathf.CeilToInt(timeLimit)}초 안에 출구(빛나는 문)를 찾지 못하면 쓰러져요.\n상자에는 전리품이. 덩굴 괴물과 마주치면 자동으로 싸워요.", 80, 720, 920, 240, 34, Ink, false, TextAlignmentOptions.Center);
            Btn(overlay, "미로로 들어가기", 290, 1040, 500, 150, () => { overlay.gameObject.SetActive(false); playing = true; Sfx("wave", .6f); }, Hex("#f2a83f"), 44);
        }

        void Result(bool win, bool timeout = false)
        {
            if (!playing && debug.Length == 0 && overlay.gameObject.activeSelf) return;
            playing = false; foe = null; held = null; foeBar.gameObject.SetActive(false); bigMap.gameObject.SetActive(false); Clear(overlay); overlay.gameObject.SetActive(true);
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
        /// <summary>십자 패드 한 칸: 누르면 바로 한 번, 앞·뒤는 누르고 있으면 계속.</summary>
        void PadKey(Transform p, string a, float x, float y, float w, float h, float rot, string label)
        {
            Rounded(Box(p, x + 2, y + 8, w, h, new Color(.3f, .2f, .1f, .22f)));
            var rt = Rounded(Box(p, x, y, w, h, a == "fwd" ? Sky : Hex("#d7e6f7"), a)); var img = rt.GetComponent<Image>(); img.raycastTarget = true;
            var ar = Box(rt, w / 2, h / 2 - 14, 78, 78, Ink); ar.pivot = new Vector2(.5f, .5f); ar.anchoredPosition = new Vector2(w / 2, -h / 2 + 12); ar.localRotation = Quaternion.Euler(0, 0, rot); ar.GetComponent<Image>().sprite = MakeArrow();
            Text(rt, label, 0, h - 62, w, 50, 30, Dim, true, TextAlignmentOptions.Center);
            var k = rt.gameObject.AddComponent<PadButton>();
            k.down = () => { img.color = Hex("#8fb4e3"); if (a == "fwd" || a == "back") held = a; Do(a); };
            k.up = () => { img.color = a == "fwd" ? Sky : Hex("#d7e6f7"); if (held == a) held = null; };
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
}
