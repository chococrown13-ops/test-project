// 교차로: 도로끼리 만나는 곳(끝이 다른 도로에 붙음 = T·이어짐, 가운데끼리 엇갈림 = 十)을 찾아서
// 각 도로를 팔마다 필요한 만큼만 자르고, 가운데는 잘린 끝 모서리를 잇는 줄 없는 판(다각형) 하나로 덮음.
// (2026-12-18: 그냥 겹쳐 그리면 한 도로의 보도·차선이 다른 도로 위를 가로질러 깨져 보였음)
// 산책로는 교차로를 만들지 않음: 보도 위를 그대로 지나가는 샛길로 그림.
using System.Collections.Generic;
using UnityEngine;

namespace HandCity
{
    public class Junction
    {
        public Vector3 P;
        /// <summary>팔: 도로, 방향, 그 도로 위 교차로 위치 s, 앞(+1)·뒤(-1), 자르는 거리.</summary>
        public readonly List<Arm> Arms = new();
        public float MinHalf = 99, MinOuter = 99;
    }

    public class Arm
    {
        public Road road; public Vector3 dir; public float s; public int sign; public float cut;
        /// <summary>건널목을 그림: 옆 팔과 55도 넘게 벌어지고, 같은 길 앞쪽 다른 교차로와 떨어져 있을 때만.</summary>
        public bool Walk = true;
    }

    public static class Junctions
    {
        const float Touch = 1.0f, Merge = 3f;

        static float[] Cum(IList<Vector3> p)
        {
            var c = new float[p.Count];
            for (int i = 1; i < p.Count; i++) c[i] = c[i - 1] + Vector2.Distance(Geo.Flat(p[i - 1]), Geo.Flat(p[i]));
            return c;
        }

        /// <summary>선 위에서 q와 가장 가까운 곳의 길이 위치(s)와 거리.</summary>
        public static float ArcAt(IList<Vector3> p, Vector3 q, out float dist)
        {
            var c = Geo.Closest(p, q, out dist, out int seg);
            return Cum(p)[seg] + Vector2.Distance(Geo.Flat(p[seg]), Geo.Flat(c));
        }

        public static List<Junction> Find(List<Road> all)
        {
            var roads = all.FindAll(r => r.kind != RoadKind.Path && r.pts != null && r.pts.Count >= 2);
            var raw = new List<Vector3>();
            // 도로마다 둘레 상자 (먼 도로는 점 거리 계산을 건너뜀: 도로 600개에서 1.7초 → 수 ms, 2026-12-18 10만 명 시험)
            var box = new Dictionary<Road, Rect>();
            foreach (var r in roads)
            {
                float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
                foreach (var p in r.pts) { x0 = Mathf.Min(x0, p.x); z0 = Mathf.Min(z0, p.z); x1 = Mathf.Max(x1, p.x); z1 = Mathf.Max(z1, p.z); }
                box[r] = Rect.MinMaxRect(x0 - 1, z0 - 1, x1 + 1, z1 + 1);   // 1 m 넉넉히: 똑바른 가로·세로 길은 상자 높이가 0이라 Overlaps가 늘 거짓
            }
            static bool Near(Rect b, Vector3 p, float pad) => p.x >= b.xMin - pad && p.x <= b.xMax + pad && p.z >= b.yMin - pad && p.z <= b.yMax + pad;
            // 1) 끝이 다른 도로에 닿음 (끝 붙이기로 정확히 놓임)
            foreach (var r in roads)
                foreach (var e in new[] { r.pts[0], r.pts[^1] })
                    foreach (var o in roads)
                    {
                        if (o == r || !Near(box[o], e, Touch)) continue;
                        var q = Geo.Closest(o.pts, e, out float d, out _);
                        if (d < Touch && Mathf.Abs(q.y - e.y) < 2) { raw.Add(e); break; }   // 높이가 다르면 위·아래로 지나감
                    }
            // 2) 가운데끼리 엇갈림
            for (int i = 0; i < roads.Count; i++)
                for (int j = i + 1; j < roads.Count; j++)
                {
                    var a = roads[i]; var b = roads[j];
                    if (!box[a].Overlaps(box[b])) continue;
                    for (int s = 0; s < a.pts.Count - 1; s++)
                    {
                        Vector2 a0 = Geo.Flat(a.pts[s]), a1 = Geo.Flat(a.pts[s + 1]);
                        var sr = Rect.MinMaxRect(Mathf.Min(a0.x, a1.x) - 1, Mathf.Min(a0.y, a1.y) - 1, Mathf.Max(a0.x, a1.x) + 1, Mathf.Max(a0.y, a1.y) + 1);
                        if (!sr.Overlaps(box[b])) continue;
                        for (int t = 0; t < b.pts.Count - 1; t++)
                            if (Geo.SegCross(a0, a1, Geo.Flat(b.pts[t]), Geo.Flat(b.pts[t + 1]), out float ta, out float tb))
                            {
                                float ya = Mathf.Lerp(a.pts[s].y, a.pts[s + 1].y, ta), yb = Mathf.Lerp(b.pts[t].y, b.pts[t + 1].y, tb);
                                if (Mathf.Abs(ya - yb) < 2) raw.Add(Geo.Up(Vector2.Lerp(a0, a1, ta), ya));   // 입체 교차는 교차로가 아님
                            }
                    }
                }
            // 가까운 점은 하나로 (먼저 찾은 끝 점이 기준)
            var pts = new List<Vector3>();
            var cells = new Dictionary<long, List<Vector3>>();   // Merge 크기 칸: 이웃 칸만 봄 (점 수천 개에서 전부 비교하면 느림)
            static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            foreach (var p in raw)
            {
                int cx = Mathf.FloorToInt(p.x / Merge), cz = Mathf.FloorToInt(p.z / Merge); bool dup = false;
                for (int dz = -1; dz <= 1 && !dup; dz++) for (int dx = -1; dx <= 1 && !dup; dx++)
                        if (cells.TryGetValue(Key(cx + dx, cz + dz), out var l)) foreach (var q in l) if ((q - p).sqrMagnitude < Merge * Merge) { dup = true; break; }
                if (dup) continue;
                pts.Add(p); if (!cells.TryGetValue(Key(cx, cz), out var own)) cells[Key(cx, cz)] = own = new List<Vector3>(); own.Add(p);
            }

            var list = new List<Junction>();
            foreach (var p in pts)
            {
                var j = new Junction { P = p };
                var hit = new HashSet<Road>();
                foreach (var r in roads)
                {
                    if (!Near(box[r], p, Touch + 1)) continue;
                    float s = ArcAt(r.pts, p, out float d); if (d > Touch + .5f) continue;
                    if (Mathf.Abs(PointAt(r.pts, s).y - p.y) > 2) continue;   // 이 점 위·아래를 지나가는 도로
                    float len = Geo.Length(r.pts); hit.Add(r);
                    if (s > .5f) j.Arms.Add(new Arm { road = r, dir = -Dir(r.pts, s, -1), s = s, sign = -1 });
                    if (s < len - .5f) j.Arms.Add(new Arm { road = r, dir = Dir(r.pts, s, 1), s = s, sign = 1 });
                    j.MinHalf = Mathf.Min(j.MinHalf, Rules.RoadWidth(r.kind) / 2); j.MinOuter = Mathf.Min(j.MinOuter, Rules.RoadOuter(r.kind));
                }
                if (hit.Count < 2 || j.Arms.Count < 2) continue;
                // 팔마다 자르는 거리: 옆 팔(다른 도로)의 보도 가장자리와 이 팔의 보도 가장자리가 만나는 곳까지.
                // 두 팔 사이 각 θ, 보도 반폭 wi·wj → (wj + wi·cosθ) / sinθ. 넓은 길이 좁은 길과 만나면 좁은 길 폭만큼만 잘림.
                // 팔마다 자르는 거리: 옆 팔(다른 도로)과의 모서리를 둥근 연석(반지름 R)으로 돌릴 자리까지.
                // 두 팔 사이 각 θ, 차도 반폭 hi·hj: 연석 선이 만나는 곳 (hj + hi·cosθ)/sinθ + 둥근 연석 접점까지 R/tan(θ/2).
                // (2026-12-19 사용자: 비스듬한 교차로의 꺾인 모서리가 부자연스러움 → 실제 교차로처럼 양쪽 연석에 닿는 둥근 모서리)
                foreach (var a in j.Arms)
                {
                    float wi = Rules.RoadOuter(a.road.kind), hi = Rules.RoadWidth(a.road.kind) / 2, c = .5f;
                    foreach (var b in j.Arms)
                    {
                        if (b.road == a.road) continue;
                        float th = Vector3.Angle(a.dir, b.dir); if (th > 160) continue;   // 거의 일직선으로 이어짐
                        float thc = Mathf.Max(th, 20), sin = Mathf.Sin(thc * Mathf.Deg2Rad), cos = Mathf.Cos(th * Mathf.Deg2Rad);
                        float wj = Rules.RoadOuter(b.road.kind), hj = Rules.RoadWidth(b.road.kind) / 2;
                        c = Mathf.Max(c, (wj + wi * cos) / sin);                                                       // 보도끼리 안 겹침
                        c = Mathf.Max(c, (hj + hi * cos) / sin + CornerRadius(a.road.kind, b.road.kind, th) / Mathf.Tan(thc * .5f * Mathf.Deg2Rad));   // 둥근 연석
                    }
                    a.cut = Mathf.Min(c, wi * 5) + .3f;
                }
                list.Add(j);
            }
            // 건널목 자리 (2026-12-18 도로 긋기 규칙): 좁은 각의 팔, 가까운 교차로 사이 짧은 팔에는 안 그림 (겹쳐 깨져 보였음)
            var byRoad = new Dictionary<Road, List<Arm>>();
            foreach (var j in list)
                foreach (var a in j.Arms)
                {
                    foreach (var b in j.Arms) if (b != a && Vector3.Angle(a.dir, b.dir) < 55) a.Walk = false;
                    if (!byRoad.TryGetValue(a.road, out var l)) byRoad[a.road] = l = new List<Arm>(); l.Add(a);
                }
            foreach (var l in byRoad.Values)
                foreach (var a in l)
                    foreach (var b in l)
                        if ((b.s - a.s) * a.sign > .5f && Mathf.Abs(b.s - a.s) < a.cut + b.cut + 14) a.Walk = false;
            return list;
        }

        /// <summary>교차로 모서리 둥근 연석 반지름: 좁은 길 쪽을 따르고, 좁은 각에서는 조금 작게. 보도 폭보다는 큼.</summary>
        public static float CornerRadius(RoadKind a, RoadKind b, float thetaDeg)
        {
            static float R(RoadKind k) => k switch { RoadKind.Avenue => 7.5f, RoadKind.Highway => 10f, RoadKind.Path => 2f, _ => 5f };
            static float Sw(RoadKind k) => Rules.RoadOuter(k) - Rules.RoadWidth(k) / 2;
            float r = Mathf.Min(R(a), R(b)) * Mathf.Max(.6f, Mathf.Sin(Mathf.Clamp(thetaDeg, 20, 90) * Mathf.Deg2Rad));
            return Mathf.Max(r, Mathf.Max(Sw(a), Sw(b)) + .8f);
        }

        /// <summary>길이 위치 s에서 앞(+1)·뒤(-1)로 몇 m 나아간 방향 (곡선이어도 팔 방향이 바르게).</summary>
        static Vector3 Dir(IList<Vector3> p, float s, int sign)
        {
            var a = PointAt(p, s); var b = PointAt(p, s + sign * 6); var d = (b - a) * sign; d.y = 0;
            return d.sqrMagnitude < 1e-6f ? Vector3.forward : d.normalized;
        }

        public static Vector3 PointAt(IList<Vector3> p, float s)
        {
            if (s <= 0) return p[0];
            float acc = 0;
            for (int i = 0; i < p.Count - 1; i++)
            {
                float l = Vector2.Distance(Geo.Flat(p[i]), Geo.Flat(p[i + 1]));
                if (acc + l >= s) return Vector3.Lerp(p[i], p[i + 1], l < 1e-6f ? 0 : (s - acc) / l);
                acc += l;
            }
            return p[^1];
        }

        /// <summary>교차로 안을 뺀, 그릴 구간들 [a, b] (길이 위치).</summary>
        public static List<(float a, float b)> Keep(Road r, List<Junction> js)
        {
            float len = Geo.Length(r.pts);
            var cut = new List<(float a, float b)>();
            foreach (var j in js)
            {
                float back = 0, fwd = 0, s = -1;
                foreach (var a in j.Arms) if (a.road == r) { s = a.s; if (a.sign < 0) back = a.cut; else fwd = a.cut; }
                if (s < 0) continue;
                // 끝에서 만나는 쪽은 끝까지 다 자름 (짧게 남은 꼬리가 교차로 판 밖으로 삐져나오지 않게)
                cut.Add((back > 0 ? s - back : -1, fwd > 0 ? s + fwd : len + 1));
            }
            cut.Sort((x, y) => x.a.CompareTo(y.a));
            var keep = new List<(float, float)>(); float at = 0;
            foreach (var (a, b) in cut) { if (a > at + .05f) keep.Add((at, Mathf.Min(a, len))); at = Mathf.Max(at, b); }
            if (at < len - .05f) keep.Add((at, len));
            return keep;
        }

        /// <summary>선의 [a, b] 구간만 잘라 냄 (끝은 사이를 이어 정확히).</summary>
        public static List<Vector3> Slice(IList<Vector3> p, float a, float b)
        {
            var o = new List<Vector3> { PointAt(p, a) }; float acc = 0;
            for (int i = 0; i < p.Count - 1; i++)
            {
                acc += Vector2.Distance(Geo.Flat(p[i]), Geo.Flat(p[i + 1]));
                if (acc > a + .05f && acc < b - .05f) o.Add(p[i + 1]);
            }
            o.Add(PointAt(p, b));
            return o;
        }
    }
}
