// 데이터 → 화면: 128m 덩어리마다 건물 메시 하나(가까이·멀리 두 벌)·도로 메시 하나·다리 메시 하나. 나무는 한꺼번에 GPU로 찍음.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HandCity
{
    public class CityView
    {
        readonly World w;
        readonly Transform root;
        readonly Material[] asphalt = new Material[4];
        readonly Material walk, plain, concrete, paint;
        public Land Land;

        // 나무: 줄기·잎 메시 + 잎 색 세 가지
        readonly Mesh trunk, leaves;
        readonly Material trunkMat; readonly Material[] leafMat;
        readonly List<Matrix4x4>[] treeBatches = { new(), new(), new() };
        bool treesDirty = true;
        readonly Matrix4x4[] arr = new Matrix4x4[1023];   // 매 프레임 새로 만들지 않음

        public CityView(World world, Transform parent)
        {
            w = world; root = new GameObject("City").transform; root.SetParent(parent, false);
            for (int k = 0; k < 4; k++) asphalt[k] = Look.Textured(Look.Asphalt((RoadKind)k), Color.white, .2f);
            plain = Look.Textured(Look.AsphaltPlain(), Color.white, .2f);
            concrete = Look.Solid(Look.Hex("#bab6ad"), .08f);
            paint = Look.Solid(Look.Hex("#ecebe6"), .15f);
            var pave = Look.Pavement(); walk = Look.Textured(pave, Color.white, .1f); walk.SetTextureScale("_BaseMap", new Vector2(1, 1));
            lampMat = new Material(Look.LitEmit) { name = "lamp" }; lampMat.SetColor("_BaseColor", Look.Hex("#f1ede2")); lampMat.SetFloat("_Smoothness", .5f); lampMat.EnableKeyword("_EMISSION");
            roadMats = new[] { walk, asphalt[0], asphalt[1], asphalt[2], asphalt[3], concrete, paint, plain, Look.Solid(Look.Hex("#4b4f55"), .35f), lampMat };
            bldWall = new Material(Look.Lit) { name = "bld-wall" }; bldWall.SetTexture("_BaseMap", Palette.Base); bldWall.SetColor("_BaseColor", Color.white); bldWall.SetFloat("_Smoothness", .12f);
            bldGlass = new Material(Look.LitEmit) { name = "bld-glass" }; bldGlass.SetTexture("_BaseMap", Palette.Base); bldGlass.SetColor("_BaseColor", Color.white); bldGlass.SetFloat("_Smoothness", .75f);
            bldGlass.EnableKeyword("_EMISSION"); bldGlass.SetTexture("_EmissionMap", Palette.Glow); OnNight(Look.Night); Look.NightChanged += OnNight;
            Land = new Land(w, root);
            (trunk, leaves) = TreeMeshes();
            trunkMat = Look.Solid(Look.Hex("#6b4a32"), .05f);
            leafMat = new[] { Look.Solid(Look.Hex("#4f7a35"), .1f), Look.Solid(Look.Hex("#3f6a30"), .1f), Look.Solid(Look.Hex("#6c8a3a"), .1f) };
            RebuildAll();
        }

        /// <summary>오브젝트와 그 메시를 함께 지움 (메시는 오브젝트를 지워도 남음: 2026-12-18 검토).</summary>
        public static void Kill(GameObject go)
        {
            if (go == null) return;
            var mf = go.GetComponent<MeshFilter>();
            if (Application.isPlaying) { if (mf != null && mf.sharedMesh != null) Object.Destroy(mf.sharedMesh); Object.Destroy(go); }
            else { if (mf != null && mf.sharedMesh != null) Object.DestroyImmediate(mf.sharedMesh); Object.DestroyImmediate(go); }
        }
        // ================================================================ 덩어리 (2026-12-18, 10만 명 시험)
        // 땅을 128m 덩어리로 나눠 그 안 건물·도로를 메시 하나씩으로 합침. 건물 1,300채 + 도로 600개에서 그리기 11,000번 → 수백 번.
        // 하나를 고치면 그 덩어리만 다시 만듦. 건물 색은 Palette(색 판)의 uv라 덩어리 하나가 재질 둘(벽·유리)로 끝남.
        public const float ChunkSize = 128;
        const int CN = (int)(Rules.Size / ChunkSize);
        class Chunk
        {
            public GameObject go; public LODGroup lod;
            public MeshRenderer bld0, bld1, road, bridge;
            public bool bldDirty, roadDirty;
            public long junctionSig, bldSig;   // 0 = 건물 없음 (도로 때문에 새로 생긴 덩어리도 비어 있음)
        }
        readonly Chunk[] chunks = new Chunk[CN * CN];
        readonly HashSet<int> hidden = new();
        readonly Dictionary<int, (long sig, int chunk, Rect box)> roadSig = new();
        readonly Material bldWall, bldGlass;
        Material[] roadMats;
        static readonly int[] BldMap = { 0, 1, 0, 0, 0, 0 };   // 유리만 따로 (반짝임·밤 불빛)
        static readonly int[] JunctionMap = { 0, 7, 5, 6, 7 };
        static int[] RoadMap(RoadKind k) => new[] { 0, 1 + (int)k, 5, 6, 7 };
        public Mesh ChunkMesh(int ci, string part) { var c = chunks[ci]; if (c == null) return null; var mr = part == "bld0" ? c.bld0 : part == "bld1" ? c.bld1 : part == "road" ? c.road : c.bridge; return mr.enabled ? mr.GetComponent<MeshFilter>().sharedMesh : null; }
        static long Q(float v) => (long)Mathf.Round(v * 100);
        public static int ChunkOf(Vector2 p) => Mathf.Clamp(Mathf.FloorToInt((p.y + Rules.Half) / ChunkSize), 0, CN - 1) * CN + Mathf.Clamp(Mathf.FloorToInt((p.x + Rules.Half) / ChunkSize), 0, CN - 1);
        static int ChunkOf(Road r) => ChunkOf(Geo.Flat(r.pts[r.pts.Count / 2]));

        public int Objects { get { int n = 0; foreach (var c in chunks) if (c != null) n += (c.bld0.enabled ? 1 : 0) + (c.road.enabled ? 1 : 0) + (c.bridge.enabled ? 1 : 0); return n; } }
        public int RoadObjects { get { int n = 0; foreach (var c in chunks) if (c != null) n += (c.road.enabled ? 1 : 0) + (c.bridge.enabled ? 1 : 0); return n; } }

        /// <summary>그리는 양: 오브젝트·그리기 묶음(재질 칸)·꼭짓점 (가까이 보는 LOD0 기준).</summary>
        public string Stats()
        {
            int objs = 0, subs = 0; long verts = 0, far = 0; var mats = new HashSet<Material>();
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mr.enabled) continue;
                if (mr.name == "bld1") { far += mf.sharedMesh.vertexCount; continue; }
                objs++; subs += mf.sharedMesh.subMeshCount; verts += mf.sharedMesh.vertexCount;
                foreach (var m in mr.sharedMaterials) mats.Add(m);
            }
            return $"obj {objs}|draws {subs}|mats {mats.Count}|verts {verts / 1000}k (far {far / 1000}k)|blds {w.Blds.Count}|roads {w.Roads.Count}";
        }

        Chunk Get(int i)
        {
            if (chunks[i] != null) return chunks[i];
            var c = new Chunk { go = new GameObject("chunk" + i) }; c.go.transform.SetParent(root, false);
            var b = new GameObject("blds"); b.transform.SetParent(c.go.transform, false); c.lod = b.AddComponent<LODGroup>();
            c.bld0 = Part(b.transform, "bld0", ShadowCastingMode.On); c.bld1 = Part(b.transform, "bld1", ShadowCastingMode.On);
            c.road = Part(c.go.transform, "road", ShadowCastingMode.Off);       // 땅 위 연석 그림자는 너무 잘아서 끔
            c.bridge = Part(c.go.transform, "bridge", ShadowCastingMode.On);    // 다리는 그림자
            c.lod.SetLODs(new[] { new LOD(.16f, new Renderer[] { c.bld0 }), new LOD(0f, new Renderer[] { c.bld1 }) });
            c.lod.fadeMode = LODFadeMode.None;
            return chunks[i] = c;
        }

        static MeshRenderer Part(Transform p, string name, ShadowCastingMode sh)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(p, false);
            go.GetComponent<MeshFilter>().sharedMesh = new Mesh { name = name };
            var mr = go.GetComponent<MeshRenderer>(); mr.shadowCastingMode = sh; mr.enabled = false; return mr;
        }

        /// <summary>세상이 통째로 바뀜 (불러오기·되돌리기): 내용 지문이 달라진 덩어리만 다시 만듦.</summary>
        public void RebuildAll()
        {
            var sig = new long[chunks.Length];
            foreach (var b in w.Blds)
            {
                // 1cm·0.01도로 반올림 (잘라 버리면 저장 글을 거친 89.99999가 8999가 되어 모두 다시 만듦: 2026-12-18 시험)
                long h = b.id * 1000003L + b.seed * 31L + b.floors * 7 + (int)b.kind * 3 + Q(b.c.x) * 13 + Q(b.c.y) * 17 + Q(b.yaw) * 19 + Q(b.w) * 23 + Q(b.d) * 29 + (hidden.Contains(b.id) ? 5 : 0);
                sig[ChunkOf(b.c)] += h * 2654435761L + BuildingMesh.Theme + (BuildingMesh.Parts ? 0 : 7) + (BuildingMesh.Districts ? 0 : 13);
            }
            for (int i = 0; i < chunks.Length; i++) if (chunks[i] != null || sig[i] != 0) { var c = Get(i); if (c.bldSig != sig[i]) { c.bldSig = sig[i]; c.bldDirty = true; } }
            RebuildRoads();
            Flush();
            treesDirty = true;
        }

        /// <summary>표시가 바뀐 덩어리만 다시 만듦.</summary>
        void Flush()
        {
            for (int i = 0; i < chunks.Length; i++)
            {
                var c = chunks[i]; if (c == null) continue;
                if (c.bldDirty) { BuildBlds(i, c); c.bldDirty = false; }
                if (c.roadDirty) { BuildRoads(i, c); c.roadDirty = false; }
            }
            Palette.Apply();
        }

        // ---- 도로: 교차로를 다시 찾고, 잘린 모양(교차로 팔)이 바뀐 도로·교차로가 있는 덩어리만 다시 만듦
        public List<Junction> Junctions = new();
        public void AddRoad(Road r) => RebuildRoads();
        public void RemoveRoad(int id) => RebuildRoads();

        public void RebuildRoads()
        {
            Junctions = HandCity.Junctions.Find(w.Roads);
            // 도로마다 지문: 모양 + 이 도로에 걸린 교차로 팔(자른 자리·건널목)
            var armSig = new Dictionary<Road, long>();
            var jSig = new long[chunks.Length];
            foreach (var j in Junctions)
            {
                long jh = Q(j.P.x) * 73856093L ^ Q(j.P.z) * 19349663L ^ j.Arms.Count;
                foreach (var a in j.Arms)
                {
                    long h = Q(a.s) * 31 + a.sign * 7 + Q(a.cut) * 131 + (j.Arms.Count >= 3 ? 3 : 0) + Q(j.P.x) * 17;
                    armSig[a.road] = (armSig.TryGetValue(a.road, out long o) ? o : 0) + h * 2654435761L;
                    jh = jh * 31 + a.road.id * 7 + Q(a.cut);
                }
                int ci = ChunkOf(Geo.Flat(j.P)); jSig[ci] += jh;
            }
            var changed = new List<Rect>(); var alive = new HashSet<int>();
            foreach (var r in w.Roads)
            {
                if (r.pts.Count < 2) continue;
                alive.Add(r.id);
                long sig = r.id * 1000003L + (int)r.kind * 977 + r.pts.Count * 31; foreach (var p in r.pts) sig = sig * 31 + Q(p.x) * 7 + Q(p.y) * 3 + Q(p.z);
                sig += armSig.TryGetValue(r, out long ah) ? ah : 0;
                int ci = ChunkOf(r);
                if (!roadSig.TryGetValue(r.id, out var old) || old.sig != sig || old.chunk != ci)
                {
                    Get(ci).roadDirty = true; if (old.box.width > 0) { Get(old.chunk).roadDirty = true; changed.Add(old.box); }
                    var box = Grid<Road>.Bounds(r.pts, 12); changed.Add(box); roadSig[r.id] = (sig, ci, box);
                }
            }
            foreach (var id in new List<int>(roadSig.Keys)) if (!alive.Contains(id)) { var o = roadSig[id]; Get(o.chunk).roadDirty = true; changed.Add(o.box); roadSig.Remove(id); }
            for (int i = 0; i < chunks.Length; i++) if (chunks[i] != null || jSig[i] != 0) { var c = Get(i); if (c.junctionSig != jSig[i]) { c.junctionSig = jSig[i]; c.roadDirty = true; } }
            // 다리 기둥은 밑 도로를 피하므로, 바뀐 도로 근처를 지나는 높은 도로도 다시 만듦
            if (changed.Count > 0)
                foreach (var r in w.Roads)
                {
                    if (r.pts.Count < 2 || !r.pts.Exists(q => q.y > 1)) continue;
                    var box = roadSig.TryGetValue(r.id, out var rs) ? rs.box : Grid<Road>.Bounds(r.pts, 12);
                    foreach (var c in changed) if (box.Overlaps(c)) { Get(ChunkOf(r)).roadDirty = true; break; }
                }
            Flush();
        }

        readonly MeshKit piece = new(RoadBuild.Subs), groundK = new(10), highK = new(10), lampK = new(2);
        static readonly int[] LampMap = { 8, 9 };
        Material lampMat;

        /// <summary>가로등: 땅 위 거리·대로의 교차로 밖 구간에 26m마다. 거리는 한쪽씩 번갈아, 대로는 양쪽. 밤에 머리가 빛남.</summary>
        public static void Lamps(MeshKit k, Road r, List<Junction> js)
        {
            if (r.kind is not (RoadKind.Street or RoadKind.Avenue) || r.pts.Exists(q => q.y > .5f)) return;
            float off = Rules.RoadWidth(r.kind) / 2 + .55f, arm = 1.5f; int n = 0;
            foreach (var (a, b) in HandCity.Junctions.Keep(r, js))
            {
                if (b - a < 14) continue;
                for (float s = a + 7; s <= b - 7; s += 26, n++)
                    foreach (int side in r.kind == RoadKind.Avenue ? new[] { -1, 1 } : new[] { n % 2 == 0 ? 1 : -1 })
                    {
                        var p = HandCity.Junctions.PointAt(r.pts, s); var p2 = HandCity.Junctions.PointAt(r.pts, s + 1);
                        var dir = p2 - p; dir.y = 0; dir = dir.sqrMagnitude < 1e-6f ? Vector3.forward : dir.normalized;
                        var outN = new Vector3(dir.z, 0, -dir.x) * side;
                        var bse = p + outN * off; bse.y = RoadBuild.YW;
                        k.OBox(0, bse, dir, outN, .09f, .09f, 6.2f);                                       // 기둥
                        k.OBox(0, bse - outN * (arm / 2) + Vector3.up * 6.0f, dir, outN, .05f, arm / 2 + .05f, .12f);   // 팔
                        k.OBox(1, bse - outN * arm + Vector3.up * 5.86f, dir, outN, .22f, .34f, .14f, true);          // 등 머리 (밑면이 빛남)
                    }
            }
        }
        readonly List<int> used = new();

        public int BuiltBld, BuiltRoad;   // 시험용: 다시 만든 덩어리 수
        void BuildRoads(int ci, Chunk c)
        {
            BuiltRoad++;
            groundK.Clear(); highK.Clear();
            foreach (var r in w.Roads)
            {
                if (r.pts.Count < 2 || ChunkOf(r) != ci) continue;
                piece.Clear();
                if (r.kind == RoadKind.Path) RoadBuild.Piece(piece, r, 0, Geo.Length(r.pts), false, w.Roads); else CutRoad(piece, r, Junctions, w.Roads);
                (r.pts.Exists(q => q.y > 1) ? highK : groundK).Append(piece, Matrix4x4.identity, RoadMap(r.kind));
                lampK.Clear(); Lamps(lampK, r, Junctions); groundK.Append(lampK, Matrix4x4.identity, LampMap);
            }
            foreach (var j in Junctions)
            {
                if (ChunkOf(Geo.Flat(j.P)) != ci) continue;
                piece.Clear(); RoadBuild.Junction(piece, j);
                (j.P.y > 1 ? highK : groundK).Append(piece, Matrix4x4.identity, JunctionMap);
            }
            Assign(c.road, groundK, roadMats); Assign(c.bridge, highK, roadMats);
        }

        void Assign(MeshRenderer mr, MeshKit k, Material[] mats)
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (k.Count == 0) { mr.enabled = false; mf.sharedMesh.Clear(); return; }
            k.BuildCompact(mr.name, used, mf.sharedMesh);
            var m = new Material[used.Count]; for (int i = 0; i < used.Count; i++) m[i] = mats[used[i]];
            mr.sharedMaterials = m; mr.enabled = true;
        }

        /// <summary>교차로 안을 뺀 도로 조각들 (RoadBuild: 겹치지 않고 맞물림). 막다른 끝만 반원 마감.</summary>
        public static Mesh CutRoadMesh(Road r, int order, List<Junction> js, IList<Road> all = null)
        {
            var k = new MeshKit(RoadBuild.Subs); CutRoad(k, r, js, all); return k.Build("road" + r.id);
        }

        static void CutRoad(MeshKit k, Road r, List<Junction> js, IList<Road> all)
        {
            foreach (var (a0, b0) in HandCity.Junctions.Keep(r, js))
            {
                // 건널목이 있는 교차로 쪽 끝은 차선 없는 아스팔트 (건널목·정지선이 차선과 겹치지 않게)
                float a = a0, b = b0, room = (b0 - a0) * .45f;
                float ap = r.kind is RoadKind.Street or RoadKind.Avenue ? Mathf.Min(RoadBuild.Apron, room) : 0;
                if (ap > .5f && CrossAt(r, js, a0)) { RoadBuild.Piece(k, r, a0, a0 + ap, true, all); a = a0 + ap; }
                if (ap > .5f && CrossAt(r, js, b0)) { RoadBuild.Piece(k, r, b0 - ap, b0, true, all); b = b0 - ap; }
                RoadBuild.Piece(k, r, a, b, false, all);
            }
        }

        /// <summary>도로 r의 s 자리가 건널목을 칠하는 교차로(세 갈래 이상)의 잘린 끝인지.</summary>
        static bool CrossAt(Road r, List<Junction> js, float s)
        {
            foreach (var j in js)
            {
                if (j.Arms.Count < 3) continue;
                foreach (var a in j.Arms) if (a.road == r && Mathf.Abs(a.s + a.sign * a.cut - s) < .05f) return true;
            }
            return false;
        }

        public static Mesh JunctionMesh(List<Junction> js)
        {
            var k = new MeshKit(RoadBuild.Subs);
            foreach (var j in js) RoadBuild.Junction(k, j);
            return k.Build("junctions");
        }

        /// <summary>자르지 않은 도로 한 줄 (그리는 중 미리보기, 산책로).</summary>
        public static Mesh RoadMesh(Road r, int order, IList<Road> all = null)
        {
            var k = new MeshKit(RoadBuild.Subs);
            RoadBuild.Piece(k, r, 0, Geo.Length(r.pts), false, all);
            return k.Build("road" + r.id);
        }

        // ---- 건물: 덩어리 안 건물을 모두 합침. 가까이(bld0)는 창문까지, 멀리(bld1)는 층마다 유리 띠.
        readonly MeshKit bk = new(BuildingMesh.Subs), lotK = new(BuildingMesh.LotSubs), near = new(2), farK = new(2);
        static readonly int[] LotMap = { 0, 0, 0, 1 };   // 태양광판은 유리 재질 (반짝임)
        public void AddBld(Bld b) { DirtyBld(ChunkOf(b.c)); DirtyAllOf(b.id); Flush(); }
        void DirtyBld(int ci) { var c = Get(ci); c.bldDirty = true; c.bldSig = -1; }   // 지문은 다음 RebuildAll에서 다시 셈
        public void RemoveBld(int id) { DirtyAllOf(id); Flush(); }
        public void HideBld(int id, bool hide) { if (hide) hidden.Add(id); else hidden.Remove(id); DirtyAllOf(id); Flush(); }
        /// <summary>건물이 있던 덩어리 (옮기면 예전 덩어리도 비워야 함).</summary>
        readonly Dictionary<int, int> bldChunk = new();
        void DirtyAllOf(int id) { if (bldChunk.TryGetValue(id, out int ci)) DirtyBld(ci); foreach (var b in w.Blds) if (b.id == id) DirtyBld(ChunkOf(b.c)); }

        void BuildBlds(int ci, Chunk c)
        {
            BuiltBld++; treesDirty = true;   // 공원 나무가 따라 바뀜
            near.Clear(); farK.Clear();
            foreach (var b in w.Blds)
            {
                if (ChunkOf(b.c) != ci) continue;
                bldChunk[b.id] = ci;
                if (hidden.Contains(b.id)) continue;
                var p = BuildingMesh.Colors(b);
                var uvs = new[] { Palette.Uv(p.wall), Palette.Uv(p.glass), Palette.Uv(p.trim), Palette.Uv(p.roof), Palette.Uv(p.accent), Palette.Uv(p.dark) };
                var lit = Palette.Uv(p.glass, true);
                uint seed = (uint)b.seed; int litPct = b.kind == BldKind.Office ? 62 : 48;
                Vector2 Uv(int s, int i)
                {
                    if (s != BuildingMesh.Glass) return uvs[s];
                    uint h = (uint)(i / 4) * 2654435761u ^ seed; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                    return h % 100 < litPct ? lit : uvs[s];
                }
                var m = Matrix4x4.TRS(new Vector3(b.c.x, 0, b.c.y), Quaternion.Euler(0, b.yaw, 0), Vector3.one);
                bk.Clear(); BuildingMesh.Fill(bk, b); near.Append(bk, m, BldMap, Uv);
                lotK.Clear(); BuildingMesh.FillLot(lotK, b);
                if (lotK.Count > 0) { var lc = BuildingMesh.LotColors(b); var lu = new[] { Palette.Uv(lc[0]), Palette.Uv(lc[1]), Palette.Uv(lc[2]), Palette.Uv(lc[3]) }; near.Append(lotK, m, LotMap, (s2, i2) => lu[s2]); }
                bk.Clear(); BuildingMesh.FillSimple(bk, b); farK.Append(bk, m, BldMap, Uv);
            }
            var mats = new[] { bldWall, bldGlass };
            Assign(c.bld0, near, mats); Assign(c.bld1, farK, mats);
            c.lod.RecalculateBounds();
        }

        /// <summary>건물 오브젝트 하나 (스케치·시험용). clay가 있으면 그 재질 하나로 (흰 점토 모형).</summary>
        public static GameObject MakeBld(Bld b, Transform parent, Material clay)
        {
            var go = new GameObject("bld" + b.id, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(b.c.x, 0, b.c.y); go.transform.rotation = Quaternion.Euler(0, b.yaw, 0);
            go.GetComponent<MeshFilter>().sharedMesh = BuildingMesh.Make(b);
            var mr = go.GetComponent<MeshRenderer>();
            if (clay != null) { var m = new Material[BuildingMesh.Subs]; for (int i = 0; i < m.Length; i++) m[i] = clay; mr.sharedMaterials = m; }
            else
            {
                var p = BuildingMesh.Colors(b);
                mr.sharedMaterials = new[] { Look.Solid(p.wall, .1f), Look.Solid(p.glass, .75f), Look.Solid(p.trim, .2f), Look.Solid(p.roof, .1f), Look.Solid(p.accent, .2f), Look.Solid(p.dark, .1f) };
            }
            return go;
        }

        // ---- 짓는 연출 (참고: 집이 땅에서 쑥 올라옴): 잠깐 따로 그린 건물을 아래에서 키운 뒤 덩어리에 합침
        readonly List<(int id, GameObject go, float t)> rising = new();
        const float RiseTime = .55f;
        public void Rise(Bld b)
        {
            HideBld(b.id, true);
            var go = MakeBld(b, root, null); go.transform.localScale = new Vector3(1, .02f, 1);
            rising.Add((b.id, go, 0));
        }
        // ---- 고친 뒤 잠깐 남는 비계: 끝나면 아래로 내려가며 사라짐
        readonly List<(GameObject go, float t)> scaff = new();
        const float ScaffTime = 1.3f;
        public void Scaffolded(Bld b) => scaff.Add((Scaffold.Spawn(b, root, false), Time.unscaledTime));
        public int Scaffolds => scaff.Count;
        public bool IsHidden(int id) => hidden.Contains(id);
        public void Tick(float dt)
        {
            for (int i = scaff.Count - 1; i >= 0; i--)
            {
                var (go, t0) = scaff[i]; float t = Time.unscaledTime - t0;   // 느린 기기에서도 제 시간에 걷힘
                float x = Mathf.Clamp01((t - (ScaffTime - .35f)) / .35f);
                go.transform.localScale = new Vector3(1, Mathf.Max(.02f, 1 - x * x), 1);
                if (t >= ScaffTime) { Kill(go); scaff.RemoveAt(i); }
            }
            for (int i = rising.Count - 1; i >= 0; i--)
            {
                var (id, go, t) = rising[i]; t += dt;
                float x = Mathf.Clamp01(t / RiseTime), c = 1.7f, e = 1 + (c + 1) * Mathf.Pow(x - 1, 3) + c * Mathf.Pow(x - 1, 2);   // 살짝 넘쳤다 돌아옴
                go.transform.localScale = new Vector3(1 + (1 - x) * .06f, Mathf.Max(.02f, e), 1 + (1 - x) * .06f);
                if (t >= RiseTime) { Kill(go); rising.RemoveAt(i); HideBld(id, false); } else rising[i] = (id, go, t);
            }
        }

        /// <summary>밤: 불 켜진 창(빛 그림의 따뜻한 자리)이 빛남.</summary>
        void OnNight(float t)
        {
            if (bldGlass != null) bldGlass.SetColor("_EmissionColor", new Color(1f, .9f, .75f) * (t * 1.6f));
            if (lampMat != null) lampMat.SetColor("_EmissionColor", new Color(1f, .82f, .55f) * (t * 6f));   // 블룸이 걸리게 1보다 밝게
        }

        // ---- 나무
        public void TreesChanged() => treesDirty = true;

        public void DrawTrees()
        {
            if (treesDirty)
            {
                foreach (var l in treeBatches) l.Clear();
                for (int i = 0; i < w.Trees.Count; i++)
                {
                    var t = w.Trees[i];
                    treeBatches[i % 3].Add(Matrix4x4.TRS(new Vector3(t.x, 0, t.y), Quaternion.Euler(0, t.w, 0), Vector3.one * t.z));
                }
                // 공원 나무: 진짜 나무 모양으로 (상자 나무는 투박했음, 2026-12-19)
                int pi = 0;
                foreach (var b in w.Blds)
                {
                    if (b.kind != BldKind.Park || hidden.Contains(b.id)) continue;
                    var m = Matrix4x4.TRS(new Vector3(b.c.x, BuildingMesh.ParkH, b.c.y), Quaternion.Euler(0, b.yaw, 0), Vector3.one);
                    foreach (var t in BuildingMesh.ParkTrees(b)) treeBatches[pi++ % 3].Add(m * Matrix4x4.TRS(new Vector3(t.x, 0, t.y), Quaternion.Euler(0, t.w, 0), Vector3.one * t.z));
                }
                treesDirty = false;
            }
            for (int g = 0; g < 3; g++)
            {
                var list = treeBatches[g];
                for (int s = 0; s < list.Count; s += 1023)
                {
                    int n = Mathf.Min(1023, list.Count - s); list.CopyTo(s, arr, 0, n);
                    Graphics.DrawMeshInstanced(trunk, 0, trunkMat, arr, n, null, ShadowCastingMode.On, true);
                    Graphics.DrawMeshInstanced(leaves, 0, leafMat[g], arr, n, null, ShadowCastingMode.On, true);
                }
            }
        }

        /// <summary>낮은 다각형 나무: 6각 줄기 + 뭉친 잎 덩어리 셋.</summary>
        static (Mesh, Mesh) TreeMeshes()
        {
            var t = new MeshKit(1);
            for (int i = 0; i < 6; i++)
            {
                float a0 = i * Mathf.PI / 3, a1 = (i + 1) * Mathf.PI / 3;
                var b0 = new Vector3(Mathf.Cos(a0) * .25f, 0, Mathf.Sin(a0) * .25f); var b1 = new Vector3(Mathf.Cos(a1) * .25f, 0, Mathf.Sin(a1) * .25f);
                var u0 = b0 * .7f + Vector3.up * 3.2f; var u1 = b1 * .7f + Vector3.up * 3.2f;
                t.Quad(0, b0, u0, u1, b1);
            }
            var l = new MeshKit(1);
            Blob(l, new Vector3(0, 4.6f, 0), 2.3f, 1);
            Blob(l, new Vector3(.9f, 3.9f, .4f), 1.6f, 2);
            Blob(l, new Vector3(-.8f, 4.1f, -.5f), 1.7f, 3);
            return (t.Build("trunk"), l.Build("leaves"));
        }

        /// <summary>깎은 공 (정이십면체를 한 번 나눔) + 살짝 울퉁불퉁.</summary>
        static void Blob(MeshKit k, Vector3 c, float r, int seed)
        {
            float g = (1 + Mathf.Sqrt(5)) / 2;
            var vs = new List<Vector3> { new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1) };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var rng = new System.Random(seed);
            Vector3 P(Vector3 v) { v = v.normalized; float h = Mathf.Abs(v.x * 12.9f + v.y * 78.2f + v.z * 37.7f + seed) % 1; return c + new Vector3(v.x, v.y * .85f, v.z) * r * (.88f + h * .2f); }
            for (int i = 0; i < f.Length; i += 3)
            {
                var a = vs[f[i]]; var b = vs[f[i + 1]]; var cc = vs[f[i + 2]];
                var ab = (a + b) / 2; var bc = (b + cc) / 2; var ca = (cc + a) / 2;
                k.Tri(0, P(a), P(ca), P(ab)); k.Tri(0, P(b), P(ab), P(bc)); k.Tri(0, P(cc), P(bc), P(ca)); k.Tri(0, P(ab), P(ca), P(bc));
            }
            _ = rng;
        }
    }
}
