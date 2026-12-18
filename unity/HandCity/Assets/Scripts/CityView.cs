// 데이터 → 화면: 도로 하나·건물 하나가 각각 오브젝트 하나 (통째로 고르고 지우기 쉬움). 나무는 한꺼번에 GPU로 찍음.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HandCity
{
    public class CityView
    {
        readonly World w;
        readonly Transform root;
        readonly Dictionary<int, GameObject> roads = new(), blds = new();
        readonly Material[] asphalt = new Material[3];
        readonly Material walk;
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
            for (int k = 0; k < 3; k++) asphalt[k] = Look.Textured(Look.Asphalt((RoadKind)k), Color.white, .2f);
            var pave = Look.Pavement(); walk = Look.Textured(pave, Color.white, .1f); walk.SetTextureScale("_BaseMap", new Vector2(1, 1));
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
        public int Objects => roads.Count + blds.Count;
        public int RoadObjects => roads.Count;

        public void RebuildAll()
        {
            foreach (var g in blds.Values) Kill(g); blds.Clear();
            RebuildRoads();
            foreach (var b in w.Blds) AddBld(b);
            treesDirty = true;
        }

        // ---- 도로: 한 도로를 고치면 만나는 도로의 잘린 모양도 바뀌므로 도로는 늘 한꺼번에 다시 만듦
        GameObject junctionGo;
        public List<Junction> Junctions = new();
        public void AddRoad(Road r) => RebuildRoads();
        public void RemoveRoad(int id) => RebuildRoads();

        public void RebuildRoads()
        {
            foreach (var g in roads.Values) Kill(g); roads.Clear(); Kill(junctionGo);
            Junctions = HandCity.Junctions.Find(w.Roads);
            for (int i = 0; i < w.Roads.Count; i++)
            {
                var r = w.Roads[i];
                var go = new GameObject("road" + r.id, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = r.kind == RoadKind.Path ? RoadMesh(r, i) : CutRoadMesh(r, i, Junctions);
                var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterials = new[] { walk, asphalt[(int)r.kind] }; mr.shadowCastingMode = ShadowCastingMode.Off;
                roads[r.id] = go;
            }
            if (Junctions.Count > 0)
            {
                junctionGo = new GameObject("junctions", typeof(MeshFilter), typeof(MeshRenderer)); junctionGo.transform.SetParent(root, false);
                junctionGo.GetComponent<MeshFilter>().sharedMesh = JunctionMesh(Junctions);
                var mr = junctionGo.GetComponent<MeshRenderer>(); mr.sharedMaterials = new[] { walk, asphalt[(int)RoadKind.Street] }; mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // 높이: 보도 띠 .06~.08 < 교차로 보도 .085 < 아스팔트 띠 .10~.14 < 교차로 아스팔트 .145
        const float JWalkY = .085f, JRoadY = .145f, PlainU = .38f;

        /// <summary>교차로 안을 뺀 도로 조각들. 막다른 끝에만 둥근 마감.</summary>
        public static Mesh CutRoadMesh(Road r, int order, List<Junction> js)
        {
            var k = new MeshKit(2); float half = Rules.RoadWidth(r.kind) / 2, outer = Rules.RoadOuter(r.kind);
            float lift = .002f * (order % 20); float len = Geo.Length(r.pts);
            foreach (var (a, b) in HandCity.Junctions.Keep(r, js))
            {
                var piece = HandCity.Junctions.Slice(r.pts, a, b);
                k.Ribbon(0, piece, outer, .06f + lift * .5f, 4, a);
                k.Ribbon(1, piece, half, .1f + lift, 12, a);
                if (a < .01f) { k.Disc(0, piece[0], outer, .06f + lift * .5f); k.Disc(1, piece[0], half, .1f + lift - .001f); }
                if (b > len - .01f) { k.Disc(0, piece[^1], outer, .06f + lift * .5f); k.Disc(1, piece[^1], half, .1f + lift - .001f); }
            }
            return k.Build("road" + r.id);
        }

        /// <summary>교차로 판: 팔마다 잘린 끝의 양 모서리를 각도 순으로 이은 다각형 (보도 폭 한 장, 차도 폭 한 장).
        /// 가운데 작은 원은 꺾인 길 바깥 모서리를 둥글게.</summary>
        public static Mesh JunctionMesh(List<Junction> js)
        {
            var k = new MeshKit(2); var flat = new Vector2(PlainU, .5f);
            foreach (var j in js)
            {
                var arms = new List<Arm>(j.Arms);
                arms.Sort((x, y) => Mathf.Atan2(x.dir.z, x.dir.x).CompareTo(Mathf.Atan2(y.dir.z, y.dir.x)));
                for (int layer = 0; layer < 2; layer++)
                {
                    var ring = new List<Vector3>();
                    foreach (var a in arms)
                    {
                        float w = layer == 0 ? Rules.RoadOuter(a.road.kind) : Rules.RoadWidth(a.road.kind) / 2;
                        float at = a.s + a.sign * (a.cut + .15f);   // 조금 겹쳐 틈이 안 보이게
                        var e = HandCity.Junctions.PointAt(a.road.pts, at);
                        var d = HandCity.Junctions.PointAt(a.road.pts, at + a.sign * .5f) - e; d.y = 0;
                        d = d.sqrMagnitude < 1e-6f ? a.dir : d.normalized;
                        if (Vector3.Dot(d, a.dir) < 0) d = -d;
                        var side = new Vector3(-d.z, 0, d.x);   // 팔 방향에서 왼쪽(반시계)
                        ring.Add(e - side * w); ring.Add(e + side * w);   // 각도 순으로 돌 때 오른쪽 모서리 → 왼쪽 모서리
                    }
                    float y = layer == 0 ? JWalkY : JRoadY;
                    k.Fan(layer, j.P, ring, y, flat);
                    k.Disc(layer, j.P, layer == 0 ? j.MinOuter : j.MinHalf, y, 24, PlainU);
                }
            }
            return k.Build("junctions");
        }

        /// <summary>자르지 않은 도로 (그리는 중 미리보기, 산책로).</summary>
        public static Mesh RoadMesh(Road r, int order)
        {
            var k = new MeshKit(2); float half = Rules.RoadWidth(r.kind) / 2, outer = Rules.RoadOuter(r.kind);
            float lift = .002f * (order % 20);   // 겹친 도로끼리 깜빡이지 않게 조금씩 높이를 다르게
            if (r.kind != RoadKind.Path)
            {
                k.Ribbon(0, r.pts, outer, .06f + lift * .5f, 4);
                k.Disc(0, r.pts[0], outer, .06f + lift * .5f); k.Disc(0, r.pts[^1], outer, .06f + lift * .5f);
            }
            float y = r.kind == RoadKind.Path ? .09f + lift * .2f : .1f + lift;   // 산책로는 보도 위·차도 아래: 도로를 건너도 차도를 덮지 않음
            k.Ribbon(1, r.pts, half, y, r.kind == RoadKind.Path ? 6 : 12);
            k.Disc(1, r.pts[0], half, y - .001f); k.Disc(1, r.pts[^1], half, y - .001f);
            return k.Build("road" + r.id);
        }

        // ---- 건물
        public void AddBld(Bld b)
        {
            if (blds.TryGetValue(b.id, out var old)) Kill(old);
            blds[b.id] = MakeBld(b, root, null);
        }

        /// <summary>건물 오브젝트. clay가 있으면 그 재질 하나로 (스케치 = 흰 점토 모형).</summary>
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

        public void RemoveBld(int id) { if (blds.TryGetValue(id, out var g)) { Kill(g); blds.Remove(id); } }
        public void HideBld(int id, bool hide) { if (blds.TryGetValue(id, out var g)) g.SetActive(!hide); }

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
