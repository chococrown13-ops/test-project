// 도로 메시 (2026-12-18 다시 만듦: "도로 그래픽이 계속 깨지는 느낌")
// 예전: 얇은 판(보도 띠, 차도 띠, 끝 원판, 교차로 판)을 1~5cm 높이 차로 겹쳐 덮음
//       → 멀리서 판끼리 깜빡임, 끝 원판과 띠 무늬가 겹쳐 얼룩, 급한 곡선에서 띠가 접힘, 덮을 때마다 새 이음매
// 지금: 아무것도 겹치지 않고 가장자리 점을 정확히 나눠 맞물림
//   차도 = 가운데 띠 (높이 YA), 보도 = 양옆 띠 (YW, 15cm 높음) + 연석 옆면, 끝은 바깥 반원 마감,
//   교차로 = 잘린 끝 모서리들을 잇는 차도판 + 팔 사이 모서리 보도 (바깥 꺾임은 둥글게)
using System.Collections.Generic;
using UnityEngine;

namespace HandCity
{
    public static class RoadBuild
    {
        public const float YA = .06f, YW = .21f, YP = .035f;   // 차도, 보도 윗면, 산책로 (산책로는 차도·보도 밑으로 숨음)
        public const float PlainU = .38f;                       // 도로 무늬에서 줄 없는 세로줄
        const float PaveTile = 2f;                              // 보도 무늬 한 장 = 2m (세상 크기 기준이라 늘어나지 않음)

        /// <summary>도로 위 길이 위치 s에서 앞쪽 방향 (조각 끝과 교차로가 똑같은 값을 쓰도록 한 곳에서만 계산).</summary>
        public static Vector3 Tangent(IList<Vector3> p, float s)
        {
            var d = Junctions.PointAt(p, s + .5f) - Junctions.PointAt(p, s - .5f); d.y = 0;
            return d.sqrMagnitude < 1e-8f ? Vector3.forward : d.normalized;
        }

        /// <summary>앞쪽 방향의 오른쪽.</summary>
        public static Vector3 Right(Vector3 d) => new Vector3(d.z, 0, -d.x);

        // ---------------------------------------------------------------- 도로 조각

        /// <summary>도로 한 조각 [a, b]. 끝이 교차로가 아니면 반원으로 마감.</summary>
        public static void Piece(MeshKit k, Road r, float a, float b)
        {
            var pts = Junctions.Slice(r.pts, a, b); if (pts.Count < 2) return;
            float len = Geo.Length(r.pts);
            int n = pts.Count;
            var dir = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                if (i == 0) dir[i] = Tangent(r.pts, a);
                else if (i == n - 1) dir[i] = Tangent(r.pts, b);
                else { var d = pts[i + 1] - pts[i - 1]; d.y = 0; dir[i] = d.sqrMagnitude < 1e-8f ? dir[i - 1] : d.normalized; }
            }
            var dist = new float[n]; dist[0] = a;
            for (int i = 1; i < n; i++) dist[i] = dist[i - 1] + Vector2.Distance(Geo.Flat(pts[i - 1]), Geo.Flat(pts[i]));

            float half = Rules.RoadWidth(r.kind) / 2, outer = Rules.RoadOuter(r.kind);
            bool capA = a < .01f, capB = b > len - .01f;
            if (r.kind == RoadKind.Path)
            {
                Strip(k, 1, pts, dir, dist, -half, half, YP, 0, 1, 6);
                if (capA) Cap(k, pts[0], -dir[0], half, half, YP, true);
                if (capB) Cap(k, pts[^1], dir[^1], half, half, YP, true);
                return;
            }
            float tu = 1f / PaveTile;
            Strip(k, 1, pts, dir, dist, -half, half, YA, 0, 1, 12);
            Strip(k, 0, pts, dir, dist, -outer, -half, YW, -outer * tu, -half * tu, PaveTile);
            Strip(k, 0, pts, dir, dist, half, outer, YW, half * tu, outer * tu, PaveTile);
            Wall(k, 0, Offset(pts, dir, -half), YA, YW, i => Right(dir[i]));    // 연석: 차도 쪽을 봄
            Wall(k, 0, Offset(pts, dir, half), YA, YW, i => -Right(dir[i]));
            Wall(k, 0, Offset(pts, dir, -outer), 0, YW, i => -Right(dir[i]));  // 보도 바깥 옆면: 땅 쪽을 봄
            Wall(k, 0, Offset(pts, dir, outer), 0, YW, i => Right(dir[i]));
            if (capA) Cap(k, pts[0], -dir[0], half, outer, YA, false);
            if (capB) Cap(k, pts[^1], dir[^1], half, outer, YA, false);
        }

        /// <summary>중심선에서 o만큼 옆으로 민 선. 급한 곡선 안쪽에서 뒤로 가는 점은 앞 점에 붙여 접히지 않게.</summary>
        public static List<Vector3> Offset(IList<Vector3> pts, Vector3[] dir, float o)
        {
            var q = new List<Vector3>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i] + Right(dir[i]) * o; p.y = 0;
                if (i > 0 && i < pts.Count - 1 && Vector3.Dot(p - q[i - 1], dir[i]) < 0) p = q[i - 1];
                q.Add(p);
            }
            return q;
        }

        static void Strip(MeshKit k, int s, IList<Vector3> pts, Vector3[] dir, float[] dist, float o0, float o1, float y, float u0, float u1, float vScale)
        {
            var l = Offset(pts, dir, o0); var r = Offset(pts, dir, o1);
            int[] li = new int[pts.Count], ri = new int[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                li[i] = k.Vert(Lift(l[i], y), Vector3.up, new Vector2(u0, dist[i] / vScale));
                ri[i] = k.Vert(Lift(r[i], y), Vector3.up, new Vector2(u1, dist[i] / vScale));
            }
            for (int i = 0; i < pts.Count - 1; i++) { k.TriUp(s, li[i], li[i + 1], ri[i]); k.TriUp(s, ri[i], li[i + 1], ri[i + 1]); }
        }

        /// <summary>선을 따라 세운 옆면 (y0~y1). face(i)는 그 점에서 바라볼 쪽.</summary>
        static void Wall(MeshKit k, int s, IList<Vector3> q, float y0, float y1, System.Func<int, Vector3> face)
        {
            float d = 0;
            for (int i = 0; i < q.Count - 1; i++)
            {
                float l = Vector2.Distance(Geo.Flat(q[i]), Geo.Flat(q[i + 1])); if (l < 1e-4f) continue;
                k.Side(s, q[i], q[i + 1], y0, y1, face(i), d / PaveTile, (d + l) / PaveTile); d += l;
            }
        }

        /// <summary>막다른 끝: 바깥쪽 반원 (차도 반원 + 보도 반고리 + 연석). 띠와 겹치지 않음.</summary>
        static void Cap(MeshKit k, Vector3 c, Vector3 outDir, float half, float outer, float y, bool flat)
        {
            const int Seg = 12; var right = Right(outDir);
            var inner = new List<Vector3>(); var outerArc = new List<Vector3>();
            for (int i = 0; i <= Seg; i++)
            {
                float t = Mathf.PI * i / Seg;   // 오른쪽 → 앞 → 왼쪽
                var dv = right * Mathf.Cos(t) + outDir * Mathf.Sin(t);
                inner.Add(Flat0(c) + dv * half); outerArc.Add(Flat0(c) + dv * outer);
            }
            var uvA = new Vector2(PlainU, .5f);
            int ci = k.Vert(Lift(c, y), Vector3.up, uvA);
            var ii = new int[Seg + 1];
            for (int i = 0; i <= Seg; i++) ii[i] = k.Vert(Lift(inner[i], y), Vector3.up, uvA);
            for (int i = 0; i < Seg; i++) k.TriUp(1, ci, ii[i], ii[i + 1]);
            if (flat) return;
            var oi = new int[Seg + 1]; var wi = new int[Seg + 1];
            for (int i = 0; i <= Seg; i++)
            {
                wi[i] = k.Vert(Lift(inner[i], YW), Vector3.up, World(inner[i]));
                oi[i] = k.Vert(Lift(outerArc[i], YW), Vector3.up, World(outerArc[i]));
            }
            for (int i = 0; i < Seg; i++) { k.TriUp(0, wi[i], oi[i], wi[i + 1]); k.TriUp(0, wi[i + 1], oi[i], oi[i + 1]); }
            Wall(k, 0, inner, YA, YW, i => -((inner[i] + inner[i + 1]) * .5f - Flat0(c)));
            Wall(k, 0, outerArc, 0, YW, i => (outerArc[i] + outerArc[i + 1]) * .5f - Flat0(c));
        }

        // ---------------------------------------------------------------- 교차로

        /// <summary>팔 끝(잘린 곳)의 가운데 점과 바깥쪽 방향.</summary>
        public static (Vector3 e, Vector3 outDir) ArmEnd(Arm a)
        {
            float at = a.s + a.sign * a.cut;
            var e = Junctions.PointAt(a.road.pts, at); e.y = 0;
            return (e, Tangent(a.road.pts, at) * a.sign);
        }

        /// <summary>교차로 한 곳: 차도판 + 팔 사이 모서리 보도. 반환: 차도판 둘레 점들 (시험용).</summary>
        public static List<Vector3> Junction(MeshKit k, Junction j)
        {
            var arms = new List<Arm>(j.Arms);
            arms.Sort((x, y) => Ang(ArmEnd(x).outDir).CompareTo(Ang(ArmEnd(y).outDir)));
            int n = arms.Count;
            var E = new Vector3[n]; var L = new Vector3[n]; var H = new float[n]; var O = new float[n];
            for (int i = 0; i < n; i++)
            {
                var (e, d) = ArmEnd(arms[i]); E[i] = e;
                L[i] = -Right(d);   // 바깥을 볼 때 왼쪽 = 각도가 커지는 쪽
                H[i] = Rules.RoadWidth(arms[i].road.kind) / 2; O[i] = Rules.RoadOuter(arms[i].road.kind);
            }
            var ring = new List<Vector3>();
            var uvA = new Vector2(PlainU, .5f);
            for (int i = 0; i < n; i++)
            {
                int jn = (i + 1) % n;
                ring.Add(E[i] - L[i] * H[i]);   // 이 팔의 오른쪽 모서리 (팔 끝 꼭짓점과 같은 자리)
                var aIn = E[i] + L[i] * H[i]; var aOut = E[i] + L[i] * O[i];
                var bIn = E[jn] - L[jn] * H[jn]; var bOut = E[jn] - L[jn] * O[jn];
                float gap = Gap(ArmEnd(arms[i]).outDir, ArmEnd(arms[jn]).outDir, n);
                var cin = new List<Vector3> { aIn }; var cout = new List<Vector3> { aOut };
                if (gap > 200)   // 꺾인 길의 바깥 모서리: 가운데를 중심으로 둥글게
                {
                    int m = Mathf.CeilToInt((gap - 180) / 12f);
                    for (int t = 1; t < m; t++) { float f = t / (float)m; cin.Add(Arc(j.P, aIn, bIn, f, gap)); cout.Add(Arc(j.P, aOut, bOut, f, gap)); }
                }
                cin.Add(bIn); cout.Add(bOut);
                for (int t = 0; t < cin.Count - 1; t++) ring.Add(cin[t]);
                // 모서리 보도 (위) + 연석 (차도 쪽) + 바깥 옆면
                var wi = new int[cin.Count]; var oi = new int[cin.Count];
                for (int t = 0; t < cin.Count; t++) { wi[t] = k.Vert(Lift(cin[t], YW), Vector3.up, World(cin[t])); oi[t] = k.Vert(Lift(cout[t], YW), Vector3.up, World(cout[t])); }
                for (int t = 0; t < cin.Count - 1; t++) { k.TriUp(0, wi[t], oi[t], wi[t + 1]); k.TriUp(0, wi[t + 1], oi[t], oi[t + 1]); }
                var P = Flat0(j.P);
                Wall(k, 0, cin, YA, YW, t => P - (cin[t] + cin[t + 1]) * .5f);
                Wall(k, 0, cout, 0, YW, t => (cout[t] + cout[t + 1]) * .5f - P);
            }
            // 차도판: 가운데에서 둘레로 부채꼴, 무늬 한 점 (줄 없음)
            int c0 = k.Vert(Lift(j.P, YA), Vector3.up, uvA);
            var ri = new int[ring.Count];
            for (int t = 0; t < ring.Count; t++) ri[t] = k.Vert(Lift(ring[t], YA), Vector3.up, uvA);
            for (int t = 0; t < ring.Count; t++) k.TriUp(1, c0, ri[t], ri[(t + 1) % ring.Count]);
            return ring;
        }

        static float Ang(Vector3 d) => Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;

        /// <summary>팔 a에서 반시계로 팔 b까지 각도 (0~360). 팔이 둘뿐이면 반대쪽도 이 식으로 나옴.</summary>
        static float Gap(Vector3 a, Vector3 b, int n)
        {
            float g = Mathf.Repeat(Ang(b) - Ang(a), 360);
            return n == 1 ? 360 : (g < .01f ? 360 : g);
        }

        static Vector3 Arc(Vector3 c, Vector3 a, Vector3 b, float f, float gapDeg)
        {
            var va = Flat0(a) - Flat0(c); var vb = Flat0(b) - Flat0(c);
            float ra = va.magnitude, rb = vb.magnitude;
            float a0 = Mathf.Atan2(va.z, va.x), sweep = Mathf.Repeat(Mathf.Atan2(vb.z, vb.x) - a0, Mathf.PI * 2);
            if (sweep < .01f) sweep = gapDeg * Mathf.Deg2Rad;
            float t = a0 + sweep * f, rr = Mathf.Lerp(ra, rb, f);
            return Flat0(c) + new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * rr;
        }

        static Vector3 Flat0(Vector3 v) => new Vector3(v.x, 0, v.z);
        static Vector3 Lift(Vector3 v, float y) => new Vector3(v.x, y, v.z);
        static Vector2 World(Vector3 v) => new Vector2(v.x / PaveTile, v.z / PaveTile);
    }
}
