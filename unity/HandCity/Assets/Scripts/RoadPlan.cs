// 도로 긋기 규칙 (2026-12-18, 사용자: "누가봐도 깔끔하게 만들어지지 않았는데? 도로 건설 매커니즘에 대해 더 학습해봐").
// 시티즈 스카이라인처럼 교차로를 "점(노드)"으로 보고, 그리는 순간에 정리함:
//   1) 끝 끌어당기기: 교차로·도로 끝(15m) → 도로 위(보도 바깥 + 6m). 도로 위 자리 25m 안에 교차로·끝이 있으면 그 점으로 합침
//   2) 각도 맞추기: 한쪽 끝만 붙은 곧은 도로는 붙은 도로와 직각·똑바로 이어 가기에 7도 안이면 맞춤
//   3) 꼬리 자르기: 붙지 않은 끝이 다른 도로를 16m 안쪽에서 넘으면 그 자리까지 자름 (T자)
//   4) 검사: 새 도로 위 교차로끼리 25m보다 가까움, 기존 도로 위 교차로와 25m보다 가까움, 30도보다 비스듬히 만남 → 막고 까닭을 보여 줌
// 거리·대로만 해당. 산책로(교차로 없음)와 고속도로(위로 넘어감)는 예전 끝 붙이기 그대로.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HandCity
{
    public class RoadPlan
    {
        public List<Vector3> Corners;
        public string Err; public Vector3 ErrAt;
        /// <summary>미리 보기 표시: 0 교차로·끝에 붙음, 1 도로 위에 붙음, 2 각도 맞춤, 3 막힌 자리.</summary>
        public readonly List<(Vector3 p, int kind)> Marks = new();
    }

    public static class Planner
    {
        public static bool Log;
        public const float NodeSnap = 15f, GapMin = 25f, StubMin = 16f, MinAngle = 30f, AngleSnap = 7f;

        public static bool Joins(RoadKind k) => k is RoadKind.Street or RoadKind.Avenue;
        static bool Meets(Road r) => Joins(r.kind) && r.pts != null && r.pts.Count >= 2;
        static Vector3 F(Vector3 v) => new Vector3(v.x, 0, v.z);
        static float D2(Vector3 a, Vector3 b) => Vector2.Distance(Geo.Flat(a), Geo.Flat(b));

        /// <summary>점(노드): 땅 위 교차로 가운데 + 땅 위 도로 끝. dirs = 그 점에서 나가는 팔 방향들.</summary>
        public class Node { public Vector3 P; public readonly List<Vector3> Dirs = new(); public readonly List<Road> Roads = new(); public bool End; }

        public static List<Node> Nodes(World w, List<Junction> js)
        {
            var list = new List<Node>();
            foreach (var j in js)
            {
                if (j.P.y > .5f) continue;
                var n = new Node { P = F(j.P) };
                foreach (var a in j.Arms) { n.Dirs.Add(a.dir); if (!n.Roads.Contains(a.road)) n.Roads.Add(a.road); }
                list.Add(n);
            }
            foreach (var r in w.Roads)
            {
                if (!Meets(r)) continue;
                for (int e = 0; e < 2; e++)
                {
                    var p = e == 0 ? r.pts[0] : r.pts[^1]; if (p.y > .5f) continue;
                    var fp = F(p);
                    var near = list.Find(x => D2(x.P, fp) < 3);
                    var inward = e == 0 ? Geo.Tangent(r.pts, 0) : -Geo.Tangent(r.pts, r.pts.Count - 2);
                    if (near != null) { if (!near.Roads.Contains(r)) { near.Roads.Add(r); near.Dirs.Add(inward); } continue; }
                    var n = new Node { P = fp, End = true }; n.Dirs.Add(inward); n.Roads.Add(r); list.Add(n);
                }
            }
            return list;
        }

        public static RoadPlan Make(World w, List<Junction> js, List<Vector3> corners, RoadKind kind)
        {
            var plan = new RoadPlan { Corners = corners.ConvertAll(F) };
            var c = plan.Corners;
            if (c.Count < 2 || !Joins(kind)) return plan;
            var nodes = Nodes(w, js);
            float reach = Rules.RoadOuter(kind) + 6;

            // 1) 끝 끌어당기기
            var snapped = new int[2];   // 0 안 붙음, 1 점, 2 도로 위
            var at = new Node[2]; var onRoad = new Road[2];
            for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? 0 : c.Count - 1; var p = c[i];
                Node best = null; float bd = NodeSnap;
                foreach (var n in nodes) { float d = D2(n.P, p); if (d < bd) { bd = d; best = n; } }
                if (best != null) { c[i] = best.P; snapped[e] = 1; at[e] = best; plan.Marks.Add((best.P, 0)); continue; }
                Road hit = null; Vector3 q = p; float qd = reach;
                foreach (var r in w.Roads)
                {
                    if (!Meets(r)) continue;
                    var cq = Geo.Closest(r.pts, p, out float d, out _);
                    if (cq.y > .5f) continue;
                    if (d < qd) { qd = d; hit = r; q = F(cq); }
                }
                if (hit == null) continue;
                // 그 도로 위 25m 안에 교차로·끝이 있으면 그 점으로 (교차로가 다닥다닥 붙지 않게)
                float sq = Junctions.ArcAt(hit.pts, q, out _);
                Node merge = null; float md = GapMin;
                foreach (var n in nodes)
                {
                    if (!n.Roads.Contains(hit)) continue;
                    float sn = Junctions.ArcAt(hit.pts, n.P, out float dn); if (dn > 2) continue;
                    if (Mathf.Abs(sn - sq) < md) { md = Mathf.Abs(sn - sq); merge = n; }
                }
                if (merge != null) { c[i] = merge.P; snapped[e] = 1; at[e] = merge; plan.Marks.Add((merge.P, 0)); }
                else { c[i] = q; snapped[e] = 2; onRoad[e] = hit; plan.Marks.Add((q, 1)); }
            }
            if (D2(c[0], c[^1]) < 1 && c.Count <= 2) { plan.Err = "너무 짧아요"; plan.ErrAt = c[0]; return plan; }

            if (Log) Debug.Log($"PLANLOG after1 snapped {snapped[0]},{snapped[1]} c0 {c[0]:F1} cN {c[^1]:F1} n={c.Count}");
            // 2) 각도 맞추기: 곧은 도로(점 2개)에서 한쪽 끝만 붙었을 때
            if (c.Count == 2 && (snapped[0] != 0) != (snapped[1] != 0))
            {
                int ai = snapped[0] != 0 ? 0 : 1, fi = 1 - ai;
                var A = c[ai]; var v = c[fi] - A; float len = v.magnitude;
                if (len > 1)
                {
                    var cand = new List<Vector3>();
                    if (onRoad[ai] != null)
                    {
                        Geo.Closest(onRoad[ai].pts, A, out _, out int seg); var t = Geo.Tangent(onRoad[ai].pts, seg);
                        cand.Add(new Vector3(-t.z, 0, t.x)); cand.Add(new Vector3(t.z, 0, -t.x));
                    }
                    else if (at[ai] != null)
                        foreach (var d in at[ai].Dirs)
                        {
                            cand.Add(new Vector3(-d.z, 0, d.x)); cand.Add(new Vector3(d.z, 0, -d.x));   // 직각
                            if (at[ai].End) cand.Add(-d);                                               // 끝에서 똑바로 이어 가기
                        }
                    Vector3 bestD = v / len; float ba = AngleSnap;
                    foreach (var d in cand) { float a = Vector3.Angle(v, d); if (a < ba) { ba = a; bestD = d.normalized; } }
                    if (ba < AngleSnap) { c[fi] = A + bestD * len; plan.Marks.Add((c[fi], 2)); }
                }
            }

            // 2-b) 안 붙은 끝이 (각도를 맞춘 뒤에도) 다른 도로 끝을 스치고 조금(16m 안) 지나가면 그 끝에서 멈춤 (2026-12-19 사용자 사진:
            //      도로 끝을 13m 지나쳐 끝난 거리 + 그 너머 이어 그린 거리 → 대로 끝이 꺾여 붙고 교차로가 겹쳐 보임)
            for (int e = 0; e < 2; e++)
            {
                if (snapped[e] != 0 || c.Count < 2) continue;
                float L = Geo.Length(c); Node pick = null; float ps = 0, best = StubMin;
                foreach (var n in nodes)
                {
                    if (!n.End || n == at[1 - e]) continue;
                    // 보도끼리 닿을 만큼(TuckEnds와 같은 거리) 스치면: 13m 옆을 지나간 선이 대로 끝을 끌어당겨 T자로 꺾었음
                    float sn = Junctions.ArcAt(c, n.P, out float dn); if (dn > Rules.RoadOuter(kind) + Rules.RoadOuter(n.Roads[0].kind) + 2) continue;
                    float tail = e == 0 ? sn : L - sn;
                    if (tail > .5f && tail < best) { best = tail; pick = n; ps = sn; }
                }
                if (pick == null) continue;
                c = e == 0 ? Junctions.Slice(c, ps, L) : Junctions.Slice(c, 0, ps);
                c = c.ConvertAll(F); c[e == 0 ? 0 : c.Count - 1] = pick.P; plan.Corners = c;
                snapped[e] = 1; at[e] = pick; plan.Marks.Add((pick.P, 0));
            }
            if (Log) Debug.Log($"PLANLOG after2b snapped {snapped[0]},{snapped[1]} c0 {c[0]:F1} cN {c[^1]:F1} n={c.Count} nodes {string.Join(" ", nodes.Select(x => $"{x.P:F1}{(x.End ? "E" : "")}"))}");
            // 3) 꼬리 자르기 + 4) 검사 (새 도로가 지나가며 만드는 교차로들)
            for (int pass = 0; pass < 3; pass++)
            {
                var ev = Events(w, c);
                float L = Geo.Length(c); bool trimmed = false;
                if (snapped[0] == 0 && ev.Count > 0 && ev[0].s > .5f && ev[0].s < StubMin) { c = Junctions.Slice(c, ev[0].s, L); snapped[0] = 3; trimmed = true; }
                else if (snapped[1] == 0 && ev.Count > 0 && L - ev[^1].s > .5f && L - ev[^1].s < StubMin) { c = Junctions.Slice(c, 0, ev[^1].s); snapped[1] = 3; trimmed = true; }
                if (trimmed) { plan.Corners = c = c.ConvertAll(F); continue; }
                break;
            }
            plan.Corners = c;
            if (Geo.Length(c) < 6) { plan.Err = "너무 짧아요"; plan.ErrAt = c[0]; return plan; }

            var evs = Events(w, c); float LL = Geo.Length(c);
            // 새 도로 위 만나는 곳 목록 (끝에서 붙은 곳 포함)
            var stops = new List<(float s, Vector3 p)>();
            if (snapped[0] != 0) stops.Add((0, c[0]));
            foreach (var x in evs) stops.Add((x.s, x.p));
            if (snapped[1] != 0) stops.Add((LL, c[^1]));
            stops.Sort((a, b) => a.s.CompareTo(b.s));
            for (int i = 1; i < stops.Count; i++)
            {
                float g = stops[i].s - stops[i - 1].s;
                if (g > 1 && g < GapMin) return Fail(plan, "교차로가 너무 가까워요", (stops[i].p + stops[i - 1].p) / 2);
            }
            // 가로지르는 곳: 그 도로 위의 다른 교차로와 간격, 만나는 각도
            foreach (var x in evs)
            {
                float a = Vector3.Angle(x.dir, x.otherDir); a = Mathf.Min(a, 180 - a);
                if (a < MinAngle) return Fail(plan, "너무 비스듬히 만나요", x.p);
                float sx = Junctions.ArcAt(x.road.pts, x.p, out _);
                foreach (var n in nodes)
                {
                    if (n.End || !n.Roads.Contains(x.road)) continue;
                    float sn = Junctions.ArcAt(x.road.pts, n.P, out float dn); if (dn > 2) continue;
                    float g = Mathf.Abs(sn - sx);
                    if (g > 1 && g < GapMin) return Fail(plan, "교차로가 너무 가까워요", n.P);
                }
            }
            // 끝에서 만나는 곳의 각도
            for (int e = 0; e < 2; e++)
            {
                var p = e == 0 ? c[0] : c[^1];
                var outD = e == 0 ? Geo.Tangent(c, 0) : -Geo.Tangent(c, c.Count - 2);
                if (at[e] != null)
                {
                    foreach (var d in at[e].Dirs) if (Vector3.Angle(outD, d) < MinAngle) return Fail(plan, "너무 비스듬히 만나요", p);
                }
                else if (onRoad[e] != null)
                {
                    Geo.Closest(onRoad[e].pts, p, out _, out int seg); var t = Geo.Tangent(onRoad[e].pts, seg);
                    float a = Vector3.Angle(outD, t); a = Mathf.Min(a, 180 - a);
                    if (a < MinAngle) return Fail(plan, "너무 비스듬히 만나요", p);
                    // 붙은 자리 둘레 기존 교차로와의 간격은 1)에서 합쳤음
                }
            }
            return plan;
        }

        static RoadPlan Fail(RoadPlan p, string why, Vector3 at) { p.Err = why; p.ErrAt = at; p.Marks.Add((at, 3)); return p; }

        public struct Ev { public float s; public Vector3 p; public Road road; public Vector3 dir, otherDir; }

        /// <summary>새 선 c가 기존 땅 위 거리·대로를 가운데에서 가로지르는 곳 (끝 1m 안은 뺌), 길이 순.</summary>
        public static List<Ev> Events(World w, List<Vector3> c)
        {
            var list = new List<Ev>();
            var cum = new float[c.Count]; for (int i = 1; i < c.Count; i++) cum[i] = cum[i - 1] + D2(c[i - 1], c[i]);
            float L = cum[^1];
            foreach (var r in w.Roads)
            {
                if (!Meets(r)) continue;
                for (int i = 0; i < c.Count - 1; i++)
                    for (int t = 0; t < r.pts.Count - 1; t++)
                    {
                        if (!Geo.SegCross(Geo.Flat(c[i]), Geo.Flat(c[i + 1]), Geo.Flat(r.pts[t]), Geo.Flat(r.pts[t + 1]), out float ta, out float tb)) continue;
                        float y = Mathf.Lerp(r.pts[t].y, r.pts[t + 1].y, tb); if (y > .5f) continue;   // 다리 밑으로 지나감
                        float s = cum[i] + (cum[i + 1] - cum[i]) * ta;
                        if (s < 1 || s > L - 1) continue;
                        var p = F(Vector3.Lerp(c[i], c[i + 1], ta));
                        if (list.Exists(x => D2(x.p, p) < 1)) continue;
                        list.Add(new Ev { s = s, p = p, road = r, dir = Geo.Tangent(c, i), otherDir = Geo.Tangent(r.pts, t) });
                    }
            }
            list.Sort((a, b) => a.s.CompareTo(b.s));
            return list;
        }
    }
}
