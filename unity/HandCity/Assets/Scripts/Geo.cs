// 칸 없는 도시의 기하 도우미: 손으로 그은 선을 다듬고(줄이기·둥글리기·고른 간격), 선과 점·상자의 거리를 잼.
// 모두 땅 위(XZ 평면)에서 계산하고 y는 버림.
using System.Collections.Generic;
using UnityEngine;

namespace HandCity
{
    public static class Geo
    {
        public static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        public static Vector3 Up(Vector2 v, float y = 0) => new Vector3(v.x, y, v.y);

        public static float Length(IList<Vector3> p)
        {
            float s = 0; for (int i = 1; i < p.Count; i++) s += Vector2.Distance(Flat(p[i - 1]), Flat(p[i])); return s;
        }

        /// <summary>떨리는 손 선을 꼭 필요한 꺾임만 남김 (Ramer–Douglas–Peucker).</summary>
        public static List<Vector3> Simplify(IList<Vector3> p, float eps)
        {
            if (p.Count < 3) return new List<Vector3>(p);
            var keep = new bool[p.Count]; keep[0] = keep[p.Count - 1] = true;
            var stack = new Stack<(int, int)>(); stack.Push((0, p.Count - 1));
            while (stack.Count > 0)
            {
                var (a, b) = stack.Pop(); float best = 0; int at = -1;
                for (int i = a + 1; i < b; i++) { float d = SegDist(Flat(p[i]), Flat(p[a]), Flat(p[b])); if (d > best) { best = d; at = i; } }
                if (at >= 0 && best > eps) { keep[at] = true; stack.Push((a, at)); stack.Push((at, b)); }
            }
            var r = new List<Vector3>(); for (int i = 0; i < p.Count; i++) if (keep[i]) r.Add(p[i]); return r;
        }

        /// <summary>모서리를 깎아 둥글게 (Chaikin). 양 끝점은 그대로.</summary>
        public static List<Vector3> Chaikin(IList<Vector3> p, int iter)
        {
            var cur = new List<Vector3>(p);
            for (int k = 0; k < iter && cur.Count >= 3; k++)
            {
                var n = new List<Vector3> { cur[0] };
                for (int i = 0; i < cur.Count - 1; i++)
                {
                    var a = cur[i]; var b = cur[i + 1];
                    if (i > 0) n.Add(Vector3.Lerp(a, b, .25f));
                    if (i < cur.Count - 2) n.Add(Vector3.Lerp(a, b, .75f));
                }
                n.Add(cur[cur.Count - 1]); cur = n;
            }
            return cur;
        }

        /// <summary>점 찍기 방식: 찍은 점들을 지나는 부드러운 곡선 (Catmull-Rom).</summary>
        public static List<Vector3> CatmullRom(IList<Vector3> c, float step)
        {
            var r = new List<Vector3>();
            if (c.Count < 2) { r.AddRange(c); return r; }
            for (int i = 0; i < c.Count - 1; i++)
            {
                var p0 = c[Mathf.Max(0, i - 1)]; var p1 = c[i]; var p2 = c[i + 1]; var p3 = c[Mathf.Min(c.Count - 1, i + 2)];
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p1, p2) / step));
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    r.Add(.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                }
            }
            r.Add(c[c.Count - 1]);
            return r;
        }

        /// <summary>선 위에 같은 간격으로 점을 다시 놓음 (끝점 포함).</summary>
        public static List<Vector3> Resample(IList<Vector3> p, float step)
        {
            var r = new List<Vector3>();
            if (p.Count == 0) return r;
            r.Add(p[0]);
            float total = Length(p); if (total < 1e-3f) return r;
            int n = Mathf.Max(1, Mathf.RoundToInt(total / step)); float want = total / n;
            float acc = 0; int seg = 1; float segStart = 0;
            for (int k = 1; k < n; k++)
            {
                float target = k * want;
                while (seg < p.Count && segStart + Vector3.Distance(p[seg - 1], p[seg]) < target) { segStart += Vector3.Distance(p[seg - 1], p[seg]); seg++; }
                if (seg >= p.Count) break;
                float len = Vector3.Distance(p[seg - 1], p[seg]);
                r.Add(Vector3.Lerp(p[seg - 1], p[seg], len < 1e-5f ? 0 : (target - segStart) / len));
            }
            r.Add(p[p.Count - 1]);
            _ = acc;
            return r;
        }

        /// <summary>꺾인 선의 모서리마다 반지름 radius 원호를 넣음 (이웃 변 길이가 모자라면 그만큼 작게).
        /// 도로가 반폭보다 급하게 꺾이면 띠 안쪽이 접혀 깨져 보이므로 (2026-12-18), 도로 선은 모두 이걸 거침.</summary>
        public static List<Vector3> Fillet(IList<Vector3> c, float radius, float step = 1.5f)
        {
            if (c.Count < 3) return new List<Vector3>(c);
            var r = new List<Vector3> { c[0] };
            for (int i = 1; i < c.Count - 1; i++)
            {
                var B = c[i]; var u1 = c[i - 1] - B; var u2 = c[i + 1] - B; u1.y = u2.y = 0;
                float l1 = u1.magnitude, l2 = u2.magnitude; if (l1 < 1e-3f || l2 < 1e-3f) continue;
                u1 /= l1; u2 /= l2;
                float th = Vector3.Angle(u1, u2) * Mathf.Deg2Rad;   // 안쪽 각 (π = 일직선)
                if (th > Mathf.PI - .02f) { r.Add(B); continue; }
                float tanH = Mathf.Tan(th / 2);
                float t = radius / tanH;
                t = Mathf.Min(t, l1 * (i == 1 ? .95f : .5f), l2 * (i == c.Count - 2 ? .95f : .5f));
                float rr = t * tanH;
                var T1 = B + u1 * t; var T2 = B + u2 * t; var bis = (u1 + u2).normalized;
                var O = B + bis * (rr / Mathf.Sin(th / 2));
                var a0 = T1 - O; var a1 = T2 - O;
                float sweep = Vector3.SignedAngle(a0, a1, Vector3.up);
                int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(sweep) * Mathf.Deg2Rad * rr / step));
                for (int k = 0; k <= n; k++) r.Add(O + Quaternion.AngleAxis(sweep * k / n, Vector3.up) * a0);
            }
            r.Add(c[^1]);
            return r;
        }

        /// <summary>
        /// 그리기용: 꺾이는 점 사이를 구심 Catmull-Rom으로 잘게 나눔 (한 조각에서 방향이 maxTurn도 넘게 안 바뀌게).
        /// 도로 점은 2m 간격이라 반지름 9m 굽이에서 바깥 보도(반지름 15m) 조각이 3m 넘게 길어져 깨져 보였음.
        /// 곧은 곳은 그대로 (점 수 늘지 않음). 점은 모두 원래 선 위를 지남.
        /// </summary>
        public static List<Vector3> Densify(IList<Vector3> p, float maxTurn = 2.5f)
        {
            int n = p.Count; var r = new List<Vector3>(n);
            if (n < 3) { r.AddRange(p); return r; }
            float Turn(int i)
            {
                if (i <= 0 || i >= n - 1) return 0;
                var a = p[i] - p[i - 1]; var b = p[i + 1] - p[i]; a.y = b.y = 0;
                return a.sqrMagnitude < 1e-6f || b.sqrMagnitude < 1e-6f ? 0 : Vector3.Angle(a, b);
            }
            for (int i = 0; i < n - 1; i++)
            {
                r.Add(p[i]);
                float t = Mathf.Max(Turn(i), Turn(i + 1));
                int m = Mathf.Min(8, Mathf.CeilToInt(t / maxTurn));
                if (m < 2) continue;
                Vector3 p0 = i > 0 ? p[i - 1] : 2 * p[i] - p[i + 1], p1 = p[i], p2 = p[i + 1], p3 = i + 2 < n ? p[i + 2] : 2 * p[i + 1] - p[i];
                float K(Vector3 x, Vector3 y) => Mathf.Max(1e-4f, Mathf.Sqrt(Vector3.Distance(x, y)));
                float t0 = 0, t1 = t0 + K(p0, p1), t2 = t1 + K(p1, p2), t3 = t2 + K(p2, p3);
                for (int k = 1; k < m; k++)
                {
                    float u = Mathf.Lerp(t1, t2, k / (float)m);
                    var A1 = (t1 - u) / (t1 - t0) * p0 + (u - t0) / (t1 - t0) * p1;
                    var A2 = (t2 - u) / (t2 - t1) * p1 + (u - t1) / (t2 - t1) * p2;
                    var A3 = (t3 - u) / (t3 - t2) * p2 + (u - t2) / (t3 - t2) * p3;
                    var B1 = (t2 - u) / (t2 - t0) * A1 + (u - t0) / (t2 - t0) * A2;
                    var B2 = (t3 - u) / (t3 - t1) * A2 + (u - t1) / (t3 - t1) * A3;
                    r.Add((t2 - u) / (t2 - t1) * B1 + (u - t1) / (t2 - t1) * B2);
                }
            }
            r.Add(p[n - 1]);
            return r;
        }

        /// <summary>선에서 가장 급한 곳의 곡률 반지름 (세 점 원). 시험용.</summary>
        public static float MinRadius(IList<Vector3> p)
        {
            float best = float.MaxValue;
            for (int i = 1; i < p.Count - 1; i++)
            {
                Vector2 a = Flat(p[i - 1]), b = Flat(p[i]), c = Flat(p[i + 1]);
                float ab = (b - a).magnitude, bc = (c - b).magnitude, ca = (a - c).magnitude;
                float area2 = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
                if (area2 < 1e-6f) continue;
                best = Mathf.Min(best, ab * bc * ca / (2 * area2));
            }
            return best;
        }

        /// <summary>손 선 → 도로 중심선: 줄이고, 둥글리고, 2m 간격으로.</summary>
        public static List<Vector3> SmoothStroke(IList<Vector3> raw, float step = 2f)
        {
            var s = Simplify(raw, 1.2f);
            s = Chaikin(s, 3);
            return Resample(s, step);
        }

        /// <summary>두 선분이 엇갈리면 true, t·u = 각 선분 위 비율. 꼭 점에서 엇갈려도 놓치지 않게 조금 봐줌.</summary>
        public static bool SegCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float t, out float u)
        {
            t = u = 0;
            var r = b - a; var s = d - c; float den = r.x * s.y - r.y * s.x;
            if (Mathf.Abs(den) < 1e-6f) return false;
            var ac = c - a; t = (ac.x * s.y - ac.y * s.x) / den; u = (ac.x * r.y - ac.y * r.x) / den;
            const float e = 1e-3f;
            return t >= -e && t <= 1 + e && u >= -e && u <= 1 + e;
        }

        public static float SegDist(Vector2 q, Vector2 a, Vector2 b) => Vector2.Distance(q, SegClosest(q, a, b, out _));

        public static Vector2 SegClosest(Vector2 q, Vector2 a, Vector2 b, out float t)
        {
            var ab = b - a; float l2 = ab.sqrMagnitude;
            t = l2 < 1e-8f ? 0 : Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2);
            return a + ab * t;
        }

        /// <summary>선 위에서 q와 가장 가까운 점. seg = 그 점이 있는 구간(앞 점 번호).</summary>
        public static Vector3 Closest(IList<Vector3> p, Vector3 q, out float dist, out int seg)
        {
            dist = float.MaxValue; seg = 0; var best = p.Count > 0 ? p[0] : q; var fq = Flat(q);
            if (p.Count == 1) { dist = Vector2.Distance(fq, Flat(p[0])); return p[0]; }
            for (int i = 0; i < p.Count - 1; i++)
            {
                var c = SegClosest(fq, Flat(p[i]), Flat(p[i + 1]), out float t);
                float d = Vector2.Distance(fq, c);
                if (d < dist) { dist = d; seg = i; best = Up(c, Mathf.Lerp(p[i].y, p[i + 1].y, t)); }   // y = 그 자리 도로 높이
            }
            return best;
        }

        /// <summary>선의 i번째 구간 방향 (땅 위, 길이 1).</summary>
        public static Vector3 Tangent(IList<Vector3> p, int seg)
        {
            int a = Mathf.Clamp(seg, 0, p.Count - 2), b = a + 1;
            var d = p[b] - p[a]; d.y = 0; return d.sqrMagnitude < 1e-8f ? Vector3.forward : d.normalized;
        }

        // ---- 돌린 상자 (건물 바닥): 가운데 c, 방향 yaw(도), 가로 w(로컬 x), 깊이 d(로컬 z)
        public static Vector2 ToLocal(Vector2 p, Vector2 c, float yaw)
        {
            var v = p - c; float r = -yaw * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            // Unity의 yaw(위에서 보면 시계 방향)를 되돌림: 로컬 x = 오른쪽, 로컬 z = 앞
            return new Vector2(v.x * cs + v.y * sn, -v.x * sn + v.y * cs);
        }

        public static Vector2 FromLocal(Vector2 l, Vector2 c, float yaw)
        {
            var q = Quaternion.Euler(0, yaw, 0) * new Vector3(l.x, 0, l.y); return c + new Vector2(q.x, q.z);
        }

        /// <summary>점과 돌린 상자 사이 거리 (안이면 0).</summary>
        public static float BoxDist(Vector2 p, Vector2 c, float yaw, float w, float d)
        {
            var l = ToLocal(p, c, yaw);
            float dx = Mathf.Max(Mathf.Abs(l.x) - w / 2, 0), dz = Mathf.Max(Mathf.Abs(l.y) - d / 2, 0);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static Vector2[] Corners(Vector2 c, float yaw, float w, float d) => new[]
        {
            FromLocal(new Vector2(-w / 2, -d / 2), c, yaw), FromLocal(new Vector2(w / 2, -d / 2), c, yaw),
            FromLocal(new Vector2(w / 2, d / 2), c, yaw), FromLocal(new Vector2(-w / 2, d / 2), c, yaw),
        };

        /// <summary>돌린 상자 둘이 겹치는지 (분리축). margin만큼 줄여서 맞닿은 건 겹침이 아님.</summary>
        public static bool BoxesOverlap(Vector2 c1, float y1, float w1, float d1, Vector2 c2, float y2, float w2, float d2, float margin = .05f)
        {
            var a = Corners(c1, y1, Mathf.Max(0, w1 - margin), Mathf.Max(0, d1 - margin));
            var b = Corners(c2, y2, Mathf.Max(0, w2 - margin), Mathf.Max(0, d2 - margin));
            return !Separated(a, b) && !Separated(b, a);
        }

        static bool Separated(Vector2[] a, Vector2[] b)
        {
            for (int i = 0; i < 4; i++)
            {
                var e = a[(i + 1) % 4] - a[i]; var n = new Vector2(-e.y, e.x);
                float amin = float.MaxValue, amax = float.MinValue, bmin = float.MaxValue, bmax = float.MinValue;
                foreach (var v in a) { float s = Vector2.Dot(v, n); amin = Mathf.Min(amin, s); amax = Mathf.Max(amax, s); }
                foreach (var v in b) { float s = Vector2.Dot(v, n); bmin = Mathf.Min(bmin, s); bmax = Mathf.Max(bmax, s); }
                if (amax < bmin || bmax < amin) return true;
            }
            return false;
        }

        /// <summary>선(폭 half×2)이 돌린 상자와 겹치는지: 선을 1m 간격으로 짚어 봄.</summary>
        public static bool LineHitsBox(IList<Vector3> p, float half, Vector2 c, float yaw, float w, float d)
        {
            float reach = half + Mathf.Sqrt(w * w + d * d) / 2 + 2;
            for (int i = 0; i < p.Count - 1; i++)
            {
                var a = Flat(p[i]); var b = Flat(p[i + 1]);
                if (SegDist(c, a, b) > reach) continue;
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b)));
                for (int k = 0; k <= n; k++) if (BoxDist(Vector2.Lerp(a, b, k / (float)n), c, yaw, w, d) < half) return true;
            }
            return false;
        }
    }
}
