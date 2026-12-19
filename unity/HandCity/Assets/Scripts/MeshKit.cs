// 코드로 메시 쌓기: 면(사각형)·상자·띠를 재질 칸(submesh)별로 모아 한 메시로. 건물 한 채 = 메시 하나.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HandCity
{
    public class MeshKit
    {
        readonly List<Vector3> v = new();
        readonly List<Vector3> n = new();
        readonly List<Vector2> uv = new();
        readonly List<List<int>> subs = new();

        public MeshKit(int submeshes) { for (int i = 0; i < submeshes; i++) subs.Add(new List<int>()); }

        /// <summary>네 점 사각형 (a→b→c→d, 바깥에서 봤을 때 시계 방향).</summary>
        public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2? uvSize = null)
        {
            var nn = Vector3.Cross(b - a, d - a).normalized; int o = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d); for (int i = 0; i < 4; i++) n.Add(nn);
            var us = uvSize ?? Vector2.one;
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, us.y)); uv.Add(new Vector2(us.x, us.y)); uv.Add(new Vector2(us.x, 0));
            var t = subs[s]; t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3);
        }

        public void Tri(int s, Vector3 a, Vector3 b, Vector3 c)
        {
            var nn = Vector3.Cross(b - a, c - a).normalized; int o = v.Count;
            v.Add(a); v.Add(b); v.Add(c); for (int i = 0; i < 3; i++) n.Add(nn); uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one);
            var t = subs[s]; t.Add(o); t.Add(o + 1); t.Add(o + 2);
        }

        /// <summary>바닥이 없는 상자 (위·네 옆). 로컬 좌표 min~max.</summary>
        public void Box(int s, Vector3 min, Vector3 max, bool top = true, bool bottom = false)
        {
            var p = new[] { new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z), new Vector3(max.x, min.y, max.z), new Vector3(min.x, min.y, max.z),
                            new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z) };
            Quad(s, p[0], p[4], p[5], p[1]);   // 앞 (-z)
            Quad(s, p[1], p[5], p[6], p[2]);   // 오른쪽
            Quad(s, p[2], p[6], p[7], p[3]);   // 뒤
            Quad(s, p[3], p[7], p[4], p[0]);   // 왼쪽
            if (top) Quad(s, p[4], p[7], p[6], p[5]);
            if (bottom) Quad(s, p[0], p[1], p[2], p[3]);
        }

        /// <summary>돌린 상자: 바닥 가운데 c, 가로축 ax(반폭 hx), 깊이축 az(반폭 hz), 높이 h. 밑면 포함 여부 bottom.</summary>
        public void OBox(int s, Vector3 c, Vector3 ax, Vector3 az, float hx, float hz, float h, bool bottom = false)
        {
            ax.y = 0; az.y = 0; ax = ax.normalized * hx; az = az.normalized * hz; var up = Vector3.up * h;
            var p = new[] { c - ax - az, c + ax - az, c + ax + az, c - ax + az };
            // 옆면 넷: 바깥을 보게 (가운데에서 먼 쪽이 앞)
            for (int i = 0; i < 4; i++)
            {
                var a = p[i]; var b = p[(i + 1) % 4];
                var mid = (a + b) / 2 - c; var nn = Vector3.Cross(Vector3.up, b - a);   // Quad(a, a+up, b+up, b)의 법선
                if (Vector3.Dot(nn, mid) > 0) Quad(s, a, a + up, b + up, b); else Quad(s, b, b + up, a + up, a);
            }
            var t0 = p[0] + up; var t1 = p[1] + up; var t2 = p[2] + up; var t3 = p[3] + up;
            if (Vector3.Cross(t1 - t0, t3 - t0).y > 0) Quad(s, t0, t1, t2, t3); else Quad(s, t0, t3, t2, t1);
            if (bottom) { if (Vector3.Cross(p[1] - p[0], p[3] - p[0]).y < 0) Quad(s, p[0], p[1], p[2], p[3]); else Quad(s, p[0], p[3], p[2], p[1]); }
        }

        /// <summary>선을 따라가는 띠: 폭 half×2, 높이 y. u는 폭(0..1), v는 길이/vScale.</summary>
        /// <param name="v0">길이 무늬 시작 (잘린 도로 조각끼리 점선이 이어지게)</param>
        /// <param name="u">0 이상이면 폭 방향 무늬를 그 한 줄만 씀 (줄 없는 아스팔트)</param>
        public void Ribbon(int s, IList<Vector3> pts, float half, float y, float vScale, float v0 = 0, float u = -1)
        {
            if (pts.Count < 2) return;
            int o = v.Count; float dist = v0;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[Mathf.Max(0, i - 1)]; var b = pts[Mathf.Min(pts.Count - 1, i + 1)];
                var dir = b - a; dir.y = 0; dir = dir.sqrMagnitude < 1e-6f ? Vector3.forward : dir.normalized;
                var side = new Vector3(dir.z, 0, -dir.x);
                if (i > 0) dist += Vector3.Distance(pts[i - 1], pts[i]);
                var c = new Vector3(pts[i].x, y, pts[i].z);
                v.Add(c - side * half); v.Add(c + side * half); n.Add(Vector3.up); n.Add(Vector3.up);
                uv.Add(new Vector2(u >= 0 ? u : 0, dist / vScale)); uv.Add(new Vector2(u >= 0 ? u : 1, dist / vScale));
            }
            var t = subs[s];
            for (int i = 0; i < pts.Count - 1; i++) { int a = o + i * 2; t.Add(a); t.Add(a + 2); t.Add(a + 1); t.Add(a + 1); t.Add(a + 2); t.Add(a + 3); }
        }

        /// <summary>둥근 판 (도로 끝·교차로 덮개).</summary>
        public void Disc(int s, Vector3 c, float r, float y, int seg = 20, float u = .38f)
        {
            // u: 무늬에서 가져올 세로줄 (도로 무늬 가운데 .5는 흰 중앙선이라 피함)
            int o = v.Count; v.Add(new Vector3(c.x, y, c.z)); n.Add(Vector3.up); uv.Add(new Vector2(u, .5f));
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg; v.Add(new Vector3(c.x + Mathf.Cos(a) * r, y, c.z + Mathf.Sin(a) * r)); n.Add(Vector3.up); uv.Add(new Vector2(u, .5f));
            }
            var t = subs[s]; for (int i = 0; i < seg; i++) { t.Add(o); t.Add(o + 1 + (i + 1) % seg); t.Add(o + 1 + i); }
        }

        /// <summary>가운데 c에서 둘레 점들로 부채꼴 판 (위를 봄, 무늬는 한 점 uv만: 겹쳐도 깜빡임이 안 보임).</summary>
        public void Fan(int s, Vector3 c, IList<Vector3> ring, float y, Vector2 uvAt)
        {
            if (ring.Count < 3) return;
            int o = v.Count; v.Add(new Vector3(c.x, y, c.z)); n.Add(Vector3.up); uv.Add(uvAt);
            foreach (var p in ring) { v.Add(new Vector3(p.x, y, p.z)); n.Add(Vector3.up); uv.Add(uvAt); }
            var t = subs[s];
            for (int i = 0; i < ring.Count; i++)
            {
                int a = o + 1 + i, b = o + 1 + (i + 1) % ring.Count;
                var e1 = v[a] - v[o]; var e2 = v[b] - v[o];
                if (e1.x * e2.z - e1.z * e2.x > 0) { t.Add(o); t.Add(b); t.Add(a); } else { t.Add(o); t.Add(a); t.Add(b); }   // 위를 보게
            }
        }

        public int Vert(Vector3 p, Vector3 nn, Vector2 t) { v.Add(p); n.Add(nn); uv.Add(t); return v.Count - 1; }

        /// <summary>위를 보는 삼각형 (점 순서와 상관없이 위가 앞면).</summary>
        public void TriUp(int s, int a, int b, int c)
        {
            var e1 = v[b] - v[a]; var e2 = v[c] - v[a];
            if (e1.z * e2.x - e1.x * e2.z < 0) (b, c) = (c, b);   // Cross(e1,e2).y < 0 이면 뒤집음
            var t = subs[s]; t.Add(a); t.Add(b); t.Add(c);
        }

        /// <summary>아래를 보는 삼각형 (다리 밑면).</summary>
        public void TriDown(int s, int a, int b, int c)
        {
            var e1 = v[b] - v[a]; var e2 = v[c] - v[a];
            if (e1.z * e2.x - e1.x * e2.z > 0) (b, c) = (c, b);
            var t = subs[s]; t.Add(a); t.Add(b); t.Add(c);
        }

        /// <summary>땅에 세운 옆면 a→b, 높이 y0~y1, face 쪽을 봄. u는 길이 무늬.</summary>
        public void Side(int s, Vector3 a, Vector3 b, float y0, float y1, Vector3 face, float u0, float u1)
        {
            var along = b - a; along.y = 0; var nn = new Vector3(along.z, 0, -along.x).normalized;
            if (Vector3.Dot(nn, face) < 0) { (a, b) = (b, a); (u0, u1) = (u1, u0); nn = -nn; }
            int o = v.Count;
            v.Add(new Vector3(a.x, y0, a.z)); v.Add(new Vector3(a.x, y1, a.z)); v.Add(new Vector3(b.x, y1, b.z)); v.Add(new Vector3(b.x, y0, b.z));
            for (int i = 0; i < 4; i++) n.Add(nn);
            uv.Add(new Vector2(u0, y0)); uv.Add(new Vector2(u0, y1)); uv.Add(new Vector2(u1, y1)); uv.Add(new Vector2(u1, y0));
            var t = subs[s]; t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3);
        }

        /// <summary>네 점 옆면 (아래 a, 위 a, 위 b, 아래 b), face 쪽을 봄. 높이가 점마다 달라도 됨 (오르내리는 다리).</summary>
        public void SideQ(int s, Vector3 aLo, Vector3 aHi, Vector3 bHi, Vector3 bLo, Vector3 face, float u0, float u1)
        {
            var along = bLo - aLo; along.y = 0; var nn = new Vector3(along.z, 0, -along.x).normalized;
            if (Vector3.Dot(nn, face) < 0) { (aLo, bLo) = (bLo, aLo); (aHi, bHi) = (bHi, aHi); (u0, u1) = (u1, u0); nn = -nn; }
            int o = v.Count;
            v.Add(aLo); v.Add(aHi); v.Add(bHi); v.Add(bLo);
            for (int i = 0; i < 4; i++) n.Add(nn);
            uv.Add(new Vector2(u0, aLo.y)); uv.Add(new Vector2(u0, aHi.y)); uv.Add(new Vector2(u1, bHi.y)); uv.Add(new Vector2(u1, bLo.y));
            var t = subs[s]; t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3);
        }

        /// <summary>삼각형 중 아래를 보는 것 수 (시험용: 접힌 띠·뒤집힌 판 찾기). 다리 밑면이 있는 콘크리트 칸(2)부터는 뺌.</summary>
        public static int DownFacing(Mesh m, int subs = 2)
        {
            var vs = m.vertices; int bad = 0;
            for (int s = 0; s < Mathf.Min(subs, m.subMeshCount); s++)
            {
                var t = m.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3) { var c = Vector3.Cross(vs[t[i + 1]] - vs[t[i]], vs[t[i + 2]] - vs[t[i]]); if (c.y < -1e-4f) bad++; }
            }
            return bad;
        }

        public int Count => v.Count;
        public int SubCount => subs.Count;
        public bool Empty(int s) => subs[s].Count == 0;
        public void Clear() { v.Clear(); n.Clear(); uv.Clear(); foreach (var t in subs) t.Clear(); }

        [System.ThreadStatic] static int[] remap;
        /// <summary>다른 메시 조각을 옮겨 붙임 (덩어리 합치기): 위치는 m으로, 재질 칸은 subMap[src칸]으로, uv는 uvOf(src칸, src점)가 있으면 그 값.</summary>
        public void Append(MeshKit src, Matrix4x4 m, int[] subMap, System.Func<int, int, Vector2> uvOf = null)
        {
            if (remap == null || remap.Length < src.v.Count) remap = new int[Mathf.Max(src.v.Count, 4096) * 2];
            for (int i = 0; i < src.v.Count; i++) remap[i] = -1;
            for (int s = 0; s < src.subs.Count; s++)
            {
                var from = src.subs[s]; if (from.Count == 0) continue;
                var to = subs[subMap[s]];
                foreach (int i in from)
                {
                    if (remap[i] < 0)
                    {
                        remap[i] = v.Count; v.Add(m.MultiplyPoint3x4(src.v[i])); n.Add(m.MultiplyVector(src.n[i]));
                        uv.Add(uvOf != null ? uvOf(s, i) : src.uv[i]);
                    }
                    to.Add(remap[i]);
                }
            }
        }

        /// <summary>빈 재질 칸은 빼고 만듦 (빈 칸도 그리기 한 번이 됨). used[i] = 원래 칸 번호.</summary>
        public Mesh BuildCompact(string name, List<int> used, Mesh into = null)
        {
            used.Clear(); for (int i = 0; i < subs.Count; i++) if (subs[i].Count > 0) used.Add(i);
            var m = into ?? new Mesh(); m.Clear(); m.name = name; m.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = used.Count;
            for (int i = 0; i < used.Count; i++) m.SetTriangles(subs[used[i]], i, false);
            m.RecalculateBounds(); return m;
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds(); return m;
        }
    }
}
