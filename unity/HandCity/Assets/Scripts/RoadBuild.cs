// 도로 메시 (2026-12-18 다시 만듦: "도로 그래픽이 계속 깨지는 느낌")
// 예전: 얇은 판(보도 띠, 차도 띠, 끝 원판, 교차로 판)을 1~5cm 높이 차로 겹쳐 덮음
//       → 멀리서 판끼리 깜빡임, 끝 원판과 띠 무늬가 겹쳐 얼룩, 급한 곡선에서 띠가 접힘, 덮을 때마다 새 이음매
// 지금: 아무것도 겹치지 않고 가장자리 점을 정확히 나눠 맞물림
//   차도 = 가운데 띠 (높이 YA), 보도 = 양옆 띠 (YW, 15cm 높음) + 연석 옆면, 끝은 바깥 반원 마감,
//   교차로 = 잘린 끝 모서리들을 잇는 차도판 + 팔 사이 모서리 보도 (모서리는 둥근 연석), 건널목·정지선
//   고속도로 = 넓은 차도 + 양옆 방호벽 + 가운데 분리대. 높이(점 y)가 있으면 다리: 밑면·난간·교각
// 메시 칸: 0 보도, 1 차도(교차로는 줄 없는 아스팔트), 2 콘크리트, 3 노면 표시(흰색)
using System.Collections.Generic;
using UnityEngine;

namespace HandCity
{
    public static class RoadBuild
    {
        public const float YA = .06f, YW = .21f, YP = .035f;   // 차도, 보도 윗면, 산책로 (땅·다리 높이 위로)
        public const float PlainU = .38f;
        const float PaveTile = 2f, PlainTile = 8f;              // 보도 2m 한 장, 교차로 아스팔트 8m 한 장 (세상 크기라 늘어나지 않음)
        public const float Deck = 1.2f;                              // 다리 두께
        public const int Walk = 0, Asph = 1, Conc = 2, Paint = 3, Plain = 4, Subs = 5;
        public const float Apron = 5.5f;   // 교차로 앞 차선 없는 구간 (건널목·정지선 자리)

        public static Vector3 Tangent(IList<Vector3> p, float s)
        {
            var d = Junctions.PointAt(p, s + .5f) - Junctions.PointAt(p, s - .5f); d.y = 0;
            return d.sqrMagnitude < 1e-8f ? Vector3.forward : d.normalized;
        }

        public static Vector3 Right(Vector3 d) => new Vector3(d.z, 0, -d.x);

        // ---------------------------------------------------------------- 도로 조각

        public static void Piece(MeshKit k, Road r, float a, float b, bool plain = false, IList<Road> others = null)
        {
            int As = plain ? Plain : Asph;
            float len = Geo.Length(r.pts);
            // 산책로 끝이 다른 도로에 붙었으면: 보도 바깥선에서 끝내고 (반원 마감 없음) 보도 높이로 살짝 올림 (2026-12-19 사용자 사진: 보도 밑으로 파고들어 어두운 틈)
            bool tieA = false, tieB = false; Vector3 alA = default, alB = default;
            if (r.kind == RoadKind.Path && others != null)
            {
                if (a < .01f) { float t = PathTie(r, 0, 1, others, len, out alA); if (t > 0) { a = t; tieA = true; } }
                if (b > len - .01f) { float t = PathTie(r, len, -1, others, len, out alB); if (t > 0) { b = len - t; tieB = true; } }
                if (b - a < .5f) return;
            }
            var pts = Geo.Densify(Junctions.Slice(r.pts, a, b)); if (pts.Count < 2) return;   // 굽은 곳은 촘촘히 (바깥 보도가 큰 다각형으로 보였음, 2026-12-19)
            if (tieA || tieB)
            {
                const float Ramp = 2.5f, Lift = YW - YP - .005f; var cum = new float[pts.Count];
                for (int i = 1; i < pts.Count; i++) cum[i] = cum[i - 1] + Vector2.Distance(Geo.Flat(pts[i - 1]), Geo.Flat(pts[i]));
                for (int i = 0; i < pts.Count; i++)
                {
                    float up = 0;
                    if (tieA) up = Mathf.Max(up, Lift * Mathf.Clamp01(1 - cum[i] / Ramp));
                    if (tieB) up = Mathf.Max(up, Lift * Mathf.Clamp01(1 - (cum[^1] - cum[i]) / Ramp));
                    if (pts[i].y < .1f) pts[i] = new Vector3(pts[i].x, pts[i].y + up, pts[i].z);
                }
            }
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
            float H(int i) => pts[i].y;
            float Bottom(int i) => H(i) > Deck ? H(i) - Deck : 0;                       // 다리면 밑면, 땅이면 땅까지
            float Rail(int i) => Mathf.Clamp01((H(i) - .3f) / 1.2f) * 1.05f;             // 다리 난간 (오르막에서 서서히 생김)

            float half = Rules.RoadWidth(r.kind) / 2, outer = Rules.RoadOuter(r.kind);
            bool capA = !tieA && a < .01f && pts[0].y < .1f, capB = !tieB && b > len - .01f && pts[^1].y < .1f;

            if (r.kind == RoadKind.Path)
            {
                skA = alA; skB = alB;   // 붙은 끝은 직각이 아니라 보도와 나란히 자름: 비스듬히 만나도 양 모서리가 보도 띠 안 (한쪽 모서리 풀밭 틈, 2026-12-19)
                try { PathBody(k, pts, dir, dist, half, a, b, capA, capB); } finally { skA = skB = Vector3.zero; }
                return;
            }
            if (r.kind == RoadKind.Highway)
            {
                const float bar = .9f, med = .8f;
                Strip(k, Asph, pts, dir, dist, -half, half, YA, 0, 1, 12);
                foreach (int sg in new[] { -1, 1 })
                {
                    Vector3 Out(int i) => Right(dir[i]) * sg;
                    Wall(k, Conc, Offset(pts, dir, sg * half), i => H(i) + YA, i => H(i) + YA + bar, i => -Out(i));     // 방호벽 안쪽
                    Wall(k, Conc, Offset(pts, dir, sg * outer), i => Bottom(i), i => H(i) + YA + bar, i => Out(i));     // 방호벽 바깥 (다리면 옆면까지)
                    Top(k, Conc, pts, dir, sg < 0 ? -outer : half, sg < 0 ? -half : outer, i => H(i) + YA + bar);
                    Wall(k, Conc, Offset(pts, dir, sg * .5f), i => H(i) + YA, i => H(i) + YA + med, i => Out(i));      // 가운데 분리대 옆
                }
                Top(k, Conc, pts, dir, -.5f, .5f, i => H(i) + YA + med);
                Under(k, pts, dir, outer, Deck);
                Pillars(k, pts, dist, dir, new[] { -half * .5f, half * .5f }, r, others);
                if (capA) Cap(k, pts[0], -dir[0], half, outer, YA, YA + bar, Conc, a, Rules.RoadWidth(r.kind));
                if (capB) Cap(k, pts[^1], dir[^1], half, outer, YA, YA + bar, Conc, b, Rules.RoadWidth(r.kind));
                return;
            }
            float tu = 1f / PaveTile;
            Strip(k, As, pts, dir, dist, -half, half, YA, 0, 1, 12);
            Strip(k, Walk, pts, dir, dist, -outer, -half, YW, -outer * tu, -half * tu, PaveTile);
            Strip(k, Walk, pts, dir, dist, half, outer, YW, half * tu, outer * tu, PaveTile);
            Wall(k, Walk, Offset(pts, dir, -half), i => H(i) + YA, i => H(i) + YW, i => Right(dir[i]));     // 연석: 차도 쪽을 봄
            Wall(k, Walk, Offset(pts, dir, half), i => H(i) + YA, i => H(i) + YW, i => -Right(dir[i]));
            Wall(k, Conc, Offset(pts, dir, -outer), i => Bottom(i), i => H(i) + YW + Rail(i), i => -Right(dir[i]));   // 바깥 옆면 (+ 다리 난간)
            Wall(k, Conc, Offset(pts, dir, outer), i => Bottom(i), i => H(i) + YW + Rail(i), i => Right(dir[i]));
            Wall(k, Conc, Offset(pts, dir, -outer + .25f), i => H(i) + YW, i => H(i) + YW + Rail(i), i => Right(dir[i]));
            Wall(k, Conc, Offset(pts, dir, outer - .25f), i => H(i) + YW, i => H(i) + YW + Rail(i), i => -Right(dir[i]));
            Top(k, Conc, pts, dir, -outer, -outer + .25f, i => H(i) + YW + Rail(i));
            Top(k, Conc, pts, dir, outer - .25f, outer, i => H(i) + YW + Rail(i));
            Under(k, pts, dir, outer, Deck);
            Pillars(k, pts, dist, dir, new[] { 0f }, r, others);
            if (capA) Cap(k, pts[0], -dir[0], half, outer, YA, YW, Walk, a, Rules.RoadWidth(r.kind));
            if (capB) Cap(k, pts[^1], dir[^1], half, outer, YA, YW, Walk, b, Rules.RoadWidth(r.kind));
        }

        static Vector3 skA, skB;   // Offset이 첫·끝 점을 이 방향으로 밀어 냄 (산책로 붙은 끝)

        static void PathBody(MeshKit k, List<Vector3> pts, Vector3[] dir, float[] dist, float half, float a, float b, bool capA, bool capB)
        {
            float H(int i) => pts[i].y;
            float Bottom(int i) => H(i) > Deck ? H(i) - Deck : 0;
            float Rail(int i) => Mathf.Clamp01((H(i) - .3f) / 1.2f) * 1.05f;
            Strip(k, Asph, pts, dir, dist, -half, half, YP, 0, 1, 6);
            Wall(k, Conc, Offset(pts, dir, -half), i => Bottom(i), i => H(i) + YP + Rail(i), i => -Right(dir[i]));
            Wall(k, Conc, Offset(pts, dir, half), i => Bottom(i), i => H(i) + YP + Rail(i), i => Right(dir[i]));
            Wall(k, Conc, Offset(pts, dir, -half + .2f), i => H(i) + YP, i => H(i) + YP + Rail(i), i => Right(dir[i]));
            Wall(k, Conc, Offset(pts, dir, half - .2f), i => H(i) + YP, i => H(i) + YP + Rail(i), i => -Right(dir[i]));
            Under(k, pts, dir, half, Deck);
            if (capA) Cap(k, pts[0], -dir[0], half, half, YP, 0, -1, a, 1);
            if (capB) Cap(k, pts[^1], dir[^1], half, half, YP, 0, -1, b, 1);
        }

        /// <summary>중심선에서 o만큼 옆으로 민 선 (높이는 그대로). 급한 곡선 안쪽에서 뒤로 가는 점은 앞 점에 붙여 접히지 않게.</summary>
        public static List<Vector3> Offset(IList<Vector3> pts, Vector3[] dir, float o)
        {
            var q = new List<Vector3>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i] + Right(dir[i]) * o;
                var sk = i == 0 ? skA : i == pts.Count - 1 ? skB : Vector3.zero;
                if (sk != Vector3.zero) { float c = Vector3.Dot(sk, Right(dir[i])); if (Mathf.Abs(c) > .35f) p = pts[i] + sk * (o / c); }
                if (i > 0 && i < pts.Count - 1 && Vector3.Dot(p - q[i - 1], dir[i]) < 0) p = new Vector3(q[i - 1].x, p.y, q[i - 1].z);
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
                bool w = s == Plain;   // 줄 없는 아스팔트: 교차로 판과 같은 세상 좌표 무늬
                li[i] = k.Vert(l[i] + Vector3.up * y, Vector3.up, w ? WorldUv(l[i], PlainTile) : new Vector2(u0, dist[i] / vScale));
                ri[i] = k.Vert(r[i] + Vector3.up * y, Vector3.up, w ? WorldUv(r[i], PlainTile) : new Vector2(u1, dist[i] / vScale));
            }
            for (int i = 0; i < pts.Count - 1; i++) { k.TriUp(s, li[i], li[i + 1], ri[i]); k.TriUp(s, ri[i], li[i + 1], ri[i + 1]); }
        }

        /// <summary>윗면 띠: 옆으로 o0~o1, 높이는 점마다 y(i) (방호벽·난간 윗면).</summary>
        static void Top(MeshKit k, int s, IList<Vector3> pts, Vector3[] dir, float o0, float o1, System.Func<int, float> y)
        {
            var l = Offset(pts, dir, o0); var r = Offset(pts, dir, o1);
            int[] li = new int[pts.Count], ri = new int[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                li[i] = k.Vert(new Vector3(l[i].x, y(i), l[i].z), Vector3.up, new Vector2(0, i));
                ri[i] = k.Vert(new Vector3(r[i].x, y(i), r[i].z), Vector3.up, new Vector2(1, i));
            }
            for (int i = 0; i < pts.Count - 1; i++) { k.TriUp(s, li[i], li[i + 1], ri[i]); k.TriUp(s, ri[i], li[i + 1], ri[i + 1]); }
        }

        /// <summary>선을 따라 세운 옆면. 점마다 아래 lo(i)·위 hi(i) 높이, face(i) 쪽을 봄. 높이 0인 곳은 그리지 않음.</summary>
        static void Wall(MeshKit k, int s, IList<Vector3> q, System.Func<int, float> lo, System.Func<int, float> hi, System.Func<int, Vector3> face)
        {
            float d = 0;
            for (int i = 0; i < q.Count - 1; i++)
            {
                float l = Vector2.Distance(Geo.Flat(q[i]), Geo.Flat(q[i + 1])); if (l < 1e-4f) continue;
                if (hi(i) - lo(i) < .005f && hi(i + 1) - lo(i + 1) < .005f) { d += l; continue; }
                k.SideQ(s, At(q[i], lo(i)), At(q[i], hi(i)), At(q[i + 1], hi(i + 1)), At(q[i + 1], lo(i + 1)), face(i), d / PaveTile, (d + l) / PaveTile);
                d += l;
            }
        }

        /// <summary>다리 밑면 (높이가 다리 두께보다 높은 곳만).</summary>
        static void Under(MeshKit k, IList<Vector3> pts, Vector3[] dir, float w, float deck)
        {
            var l = Offset(pts, dir, -w); var r = Offset(pts, dir, w);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                if (pts[i].y <= deck || pts[i + 1].y <= deck) continue;
                int a = k.Vert(At(l[i], pts[i].y - deck), Vector3.down, Vector2.zero), b = k.Vert(At(r[i], pts[i].y - deck), Vector3.down, Vector2.right);
                int c = k.Vert(At(l[i + 1], pts[i + 1].y - deck), Vector3.down, Vector2.up), d = k.Vert(At(r[i + 1], pts[i + 1].y - deck), Vector3.down, Vector2.one);
                k.TriDown(Conc, a, c, b); k.TriDown(Conc, b, c, d);
            }
        }

        /// <summary>교각: 30m마다, 다리가 충분히 높은 곳에. lat = 옆 자리들.
        /// 밑을 지나는 다른 도로(보도 포함 + 1.5m)에 걸리면 앞뒤로 2m씩 최대 14m 옮기고, 그래도 걸리면 그 교각은 뺌.</summary>
        static void Pillars(MeshKit k, IList<Vector3> pts, float[] dist, Vector3[] dir, float[] lat, Road self, IList<Road> others)
        {
            const float Span = 30, R = .8f;
            for (float next = Mathf.Ceil((dist[0] + 1) / Span) * Span; next < dist[^1]; next += Span)
                for (int t = 0; t <= 14; t++)
                {
                    float at = next + (t % 2 == 1 ? 1 : -1) * 2 * ((t + 1) / 2);   // 0, +2, -2, +4, -4 ...
                    if (at <= dist[0] || at >= dist[^1]) continue;
                    int i = 0; while (i < pts.Count - 2 && dist[i + 1] < at) i++;
                    float f = (at - dist[i]) / Mathf.Max(1e-4f, dist[i + 1] - dist[i]);
                    var p = Vector3.Lerp(pts[i], pts[i + 1], f);
                    if (p.y <= 3.5f) break;
                    var cs = new Vector3[lat.Length];
                    bool ok = true;
                    for (int l = 0; l < lat.Length && ok; l++) { cs[l] = p + Right(dir[i]) * lat[l]; ok = PillarFree(cs[l], p.y, R, self, others); }
                    if (!ok) continue;
                    foreach (var c in cs) k.Box(Conc, new Vector3(c.x - R, 0, c.z - R), new Vector3(c.x + R, p.y - Deck + .05f, c.z + R), top: false);
                    break;
                }
        }

        /// <summary>교각 자리 c(굵기 반지름 rad)가 그 밑의 다른 도로와 겹치지 않는지.</summary>
        public static bool PillarFree(Vector3 c, float deckY, float rad, Road self, IList<Road> others)
        {
            if (others == null) return true;
            foreach (var o in others)
            {
                if (o == self || o.pts.Count < 2) continue;
                var q = Geo.Closest(o.pts, new Vector3(c.x, 0, c.z), out float d, out _);
                if (q.y < deckY - 1 && d < Rules.RoadOuter(o.kind) + rad + 1.5f) return false;
            }
            return true;
        }

        /// <summary>산책로 끝(s0에서 안쪽 sg 방향)이 다른 도로(산책로 빼고) 보도 안에 있으면, 보도 바깥선까지 잘라 낼 길이. 아니면 0.</summary>
        public static float PathTie(Road r, float s0, int sg, IList<Road> others, float len) => PathTie(r, s0, sg, others, len, out _);

        /// <summary>산책로 끝이 다른 도로 보도 안에 있으면, 가운데가 보도 안쪽 1.3m에 오는 거리 t. along = 그 자리 도로 방향 (끝을 보도와 나란히 자름).</summary>
        public static float PathTie(Road r, float s0, int sg, IList<Road> others, float len, out Vector3 along)
        {
            along = Vector3.zero;
            var e = Junctions.PointAt(r.pts, s0); if (e.y > .1f) return 0;
            foreach (var o in others)
            {
                if (o == r || o.kind == RoadKind.Path || o.pts == null || o.pts.Count < 2) continue;
                float edge = Rules.RoadOuter(o.kind) - 1.3f;   // 보도 안쪽 1.3m까지 넣고 보도보다 5mm 낮게 (2026-12-19)
                Geo.Closest(o.pts, e, out float d, out _); if (d > edge) continue;
                for (float t = .25f; t < len * .5f; t += .25f)
                {
                    var q = Junctions.PointAt(r.pts, s0 + sg * t);
                    Geo.Closest(o.pts, q, out float dt, out int seg);
                    if (dt >= edge) { along = Geo.Tangent(o.pts, seg); along.y = 0; along.Normalize(); return t; }
                }
                return 0;
            }
            return 0;
        }

        /// <summary>막다른 끝: 바깥쪽 반원 (차도 반원 + 바깥 고리 + 연석·바깥 옆면). 띠와 겹치지 않음.
        /// ringSub &lt; 0 이면 차도 반원만 (산책로). 차도 무늬는 길 방향으로 이어서 (줄이 반원 안까지 자연스럽게).</summary>
        static void Cap(MeshKit k, Vector3 c, Vector3 outDir, float half, float outer, float yA, float yTop, int ringSub, float sEnd, float width)
        {
            const int Seg = 12; var right = Right(outDir); var c0 = new Vector3(c.x, 0, c.z); float h = c.y;
            var inner = new List<Vector3>(); var outerArc = new List<Vector3>();
            for (int i = 0; i <= Seg; i++)
            {
                float t = Mathf.PI * i / Seg;   // 오른쪽 → 앞 → 왼쪽
                var dv = right * Mathf.Cos(t) + outDir * Mathf.Sin(t);
                inner.Add(c0 + dv * half); outerArc.Add(c0 + dv * outer);
            }
            // 차도 무늬: 옆 = u, 앞 = v (조각 끝의 v에서 이어짐). 끝이 앞(+)이든 뒤(-)든 길 방향 v가 맞게
            Vector2 Uv(Vector3 p)
            {
                var d = p - c0; float lat = Vector3.Dot(d, right), fwd = Vector3.Dot(d, outDir);
                return width > 0 ? new Vector2(.5f - lat / width, (sEnd + fwd * Mathf.Sign(Vector3.Dot(outDir, outDir))) / 12f) : new Vector2(.5f, .5f);
            }
            int ci = k.Vert(At(c0, h + yA), Vector3.up, Uv(c0));
            var ii = new int[Seg + 1];
            for (int i = 0; i <= Seg; i++) ii[i] = k.Vert(At(inner[i], h + yA), Vector3.up, Uv(inner[i]));
            for (int i = 0; i < Seg; i++) k.TriUp(Asph, ci, ii[i], ii[i + 1]);
            if (ringSub < 0) return;
            var oi = new int[Seg + 1]; var wi = new int[Seg + 1];
            for (int i = 0; i <= Seg; i++)
            {
                wi[i] = k.Vert(At(inner[i], h + yTop), Vector3.up, WorldUv(inner[i], PaveTile));
                oi[i] = k.Vert(At(outerArc[i], h + yTop), Vector3.up, WorldUv(outerArc[i], PaveTile));
            }
            for (int i = 0; i < Seg; i++) { k.TriUp(ringSub, wi[i], oi[i], wi[i + 1]); k.TriUp(ringSub, wi[i + 1], oi[i], oi[i + 1]); }
            Wall(k, ringSub, inner, _ => h + yA, _ => h + yTop, i => c0 - (inner[i] + inner[i + 1]) * .5f);
            Wall(k, Conc, outerArc, _ => 0, _ => h + yTop, i => (outerArc[i] + outerArc[i + 1]) * .5f - c0);
        }

        // ---------------------------------------------------------------- 교차로

        public static (Vector3 e, Vector3 outDir) ArmEnd(Arm a)
        {
            float at = a.s + a.sign * a.cut;
            return (Junctions.PointAt(a.road.pts, at), Tangent(a.road.pts, at) * a.sign);
        }

        /// <summary>교차로 한 곳. 반환: 차도판 둘레 점들 (시험용).</summary>
        public static List<Vector3> Junction(MeshKit k, Junction j)
        {
            var arms = new List<Arm>(j.Arms);
            arms.Sort((x, y) => Ang(ArmEnd(x).outDir).CompareTo(Ang(ArmEnd(y).outDir)));
            int n = arms.Count;
            var E = new Vector3[n]; var D = new Vector3[n]; var L = new Vector3[n]; var Hw = new float[n]; var O = new float[n];
            float hj = 0;
            for (int i = 0; i < n; i++)
            {
                var (e, d) = ArmEnd(arms[i]); E[i] = e; D[i] = d; hj += e.y / n;
                L[i] = -Right(d);   // 바깥을 볼 때 왼쪽 = 각도가 커지는 쪽
                Hw[i] = Rules.RoadWidth(arms[i].road.kind) / 2; O[i] = Rules.RoadOuter(arms[i].road.kind);
            }
            var P = new Vector3(j.P.x, hj, j.P.z);
            var ring = new List<Vector3>();
            // 꺾인 곳(두 갈래): 안쪽 모서리의 둥근 연석 반지름을 먼저 구해 바깥 모서리를 같은 중심으로
            float bendR = 0; var corner = new List<Vector3>[n];
            if (n == 2)
                for (int i = 0; i < 2; i++)
                {
                    int jn = 1 - i; float g = Gap(D[i], D[jn], 2); if (g >= 165) continue;
                    Fillet(E[i] + L[i] * Hw[i], E[i] + L[i] * O[i], D[i], E[jn] - L[jn] * Hw[jn], E[jn] - L[jn] * O[jn], D[jn], Junctions.CornerRadius(arms[i].road.kind, arms[jn].road.kind, g), out _, out _, out bendR);
                }
            for (int i = 0; i < n; i++)
            {
                int jn = (i + 1) % n;
                ring.Add(E[i] - L[i] * Hw[i]);   // 이 팔의 오른쪽 모서리 (팔 끝 꼭짓점과 같은 자리)
                var aIn = E[i] + L[i] * Hw[i]; var aOut = E[i] + L[i] * O[i];
                var bIn = E[jn] - L[jn] * Hw[jn]; var bOut = E[jn] - L[jn] * O[jn];
                float gap = Gap(D[i], D[jn], n);
                List<Vector3> cin, cout;
                float outR = n == 2 ? bendR : Junctions.CornerRadius(arms[i].road.kind, arms[jn].road.kind, 360 - gap);
                if (gap > 195 && outR > 0 && Fillet(aIn, aOut, D[i], bIn, bOut, D[jn], outR + Hw[i] + Hw[jn], out cin, out cout))
                    MaxTurn = Mathf.Max(MaxTurn, Turn(cin));   // 꺾인 곳·Y자의 바깥 모서리(180도 넘게 벌어짐): 두 바깥 연석에 닿는 큰 원호 (2026-12-19, 둥근 판처럼 부풀던 것). 두 갈래면 안쪽과 같은 중심
                else if (gap > 200)   // 꺾인 길의 바깥 모서리: 가운데를 중심으로 둥글게
                {
                    int m = Mathf.CeilToInt((gap - 180) / 12f);
                    cin = new List<Vector3>(); cout = new List<Vector3>();
                    for (int t = 0; t <= m; t++) { float f = t / (float)m; cin.Add(Arc(P, aIn, bIn, f, gap)); cout.Add(Arc(P, aOut, bOut, f, gap)); }
                }
                else if (gap < 165 && Fillet(aIn, aOut, D[i], bIn, bOut, D[jn], Junctions.CornerRadius(arms[i].road.kind, arms[jn].road.kind, gap), out cin, out cout)) MaxTurn = Mathf.Max(MaxTurn, Turn(cin));
                else
                {
                    if (gap < 165) FilletMiss++;
                    // 둥근 연석을 놓을 자리가 없을 때: 두 연석 선이 만나는 곳을 향해 휘는 곡선. 거의 일직선이면 곧게.
                    int m = gap < 165 ? 8 : 1;
                    cin = Bez(aIn, Meet(aIn, D[i], bIn, D[jn]), bIn, m);
                    cout = Bez(aOut, Meet(aOut, D[i], bOut, D[jn]), bOut, m);
                }
                for (int t = 0; t < cin.Count - 1; t++) ring.Add(cin[t]);
                corner[i] = cin;
                if (arms[i].road.kind == RoadKind.Highway && arms[jn].road.kind == RoadKind.Highway) continue;
                // 모서리 보도 (위) + 연석 (차도 쪽) + 바깥 옆면
                var wi = new int[cin.Count]; var oi = new int[cin.Count];
                for (int t = 0; t < cin.Count; t++) { wi[t] = k.Vert(At(cin[t], hj + YW), Vector3.up, WorldUv(cin[t], PaveTile)); oi[t] = k.Vert(At(cout[t], hj + YW), Vector3.up, WorldUv(cout[t], PaveTile)); }
                for (int t = 0; t < cin.Count - 1; t++) { k.TriUp(Walk, wi[t], oi[t], wi[t + 1]); k.TriUp(Walk, wi[t + 1], oi[t], oi[t + 1]); }
                Wall(k, Walk, cin, _ => hj + YA, _ => hj + YW, t => Flat(P) - Flat((cin[t] + cin[t + 1]) * .5f));
                Wall(k, Conc, cout, _ => Mathf.Max(0, hj - Deck), _ => hj + YW, t => Flat((cout[t] + cout[t + 1]) * .5f) - Flat(P));
            }
            // 꺾인 곳: 가운데 점이 차도 밖(바깥 모서리 너머)일 수 있어 부채꼴 대신 안쪽·바깥 연석 사이를 띠로
            if (n == 2 && bendR > 0)
            {
                var A = corner[0]; var B = new List<Vector3>(corner[1]); B.Reverse();
                Zip(k, A, B, hj + YA);
                return ring;
            }
            // 차도판: 가운데에서 둘레로 부채꼴, 줄 없는 아스팔트를 세상 좌표로
            int c0 = k.Vert(At(P, hj + YA), Vector3.up, WorldUv(P, PlainTile));
            var ri = new int[ring.Count];
            for (int t = 0; t < ring.Count; t++) ri[t] = k.Vert(At(ring[t], hj + YA), Vector3.up, WorldUv(ring[t], PlainTile));
            for (int t = 0; t < ring.Count; t++) k.TriUp(Asph, c0, ri[t], ri[(t + 1) % ring.Count]);
            // 건널목 + 정지선 (세 갈래 이상, 거리·대로 팔). 차는 오른쪽으로 다님
            if (n >= 3)
                for (int i = 0; i < n; i++)
                {
                    var kind = arms[i].road.kind; if (kind == RoadKind.Highway || !arms[i].Walk) continue;
                    var e = E[i]; var d = D[i]; var R = Right(d); float hw = Hw[i], y = e.y + YA + .012f;
                    for (float x = -hw + .6f; x + .5f <= hw - .4f; x += 1.1f)
                        Rect(k, e + d * .6f + R * (x + .25f), d, R, 3f, .5f, y);                          // 건널목 줄 (길 방향으로 긴 흰 줄)
                    Rect(k, e + d * 4.4f - R * (hw * .5f - .1f), d, R, .4f, hw - .4f, y);                 // 정지선: 들어오는 쪽 차로만
                }
            return ring;
        }

        /// <summary>두 선(같은 방향) 사이를 삼각형 띠로: 길이 비율이 덜 나간 쪽을 한 칸씩.</summary>
        static void Zip(MeshKit k, List<Vector3> A, List<Vector3> B, float y)
        {
            float[] Cum(List<Vector3> p) { var c = new float[p.Count]; for (int i = 1; i < p.Count; i++) c[i] = c[i - 1] + Vector3.Distance(Flat(p[i - 1]), Flat(p[i])); float L = Mathf.Max(1e-3f, c[^1]); for (int i = 0; i < c.Length; i++) c[i] /= L; return c; }
            var ca = Cum(A); var cb = Cum(B);
            var ia = new int[A.Count]; var ib = new int[B.Count];
            for (int i = 0; i < A.Count; i++) ia[i] = k.Vert(At(A[i], y), Vector3.up, WorldUv(A[i], PlainTile));
            for (int i = 0; i < B.Count; i++) ib[i] = k.Vert(At(B[i], y), Vector3.up, WorldUv(B[i], PlainTile));
            int a = 0, b = 0;
            while (a < A.Count - 1 || b < B.Count - 1)
            {
                bool stepA = b >= B.Count - 1 || (a < A.Count - 1 && ca[a + 1] <= cb[b + 1]);
                if (stepA) { k.TriUp(Asph, ia[a], ia[a + 1], ib[b]); a++; }
                else { k.TriUp(Asph, ia[a], ib[b + 1], ib[b]); b++; }
            }
        }

        /// <summary>시험용: 둥근 연석을 못 놓은 모서리 수, 둥근 연석에서 가장 크게 꺾인 각(도).</summary>
        public static int FilletMiss; public static float MaxTurn;
        static float Turn(List<Vector3> p)
        {
            float mx = 0;
            for (int i = 1; i < p.Count - 1; i++)
            {
                var a = Flat(p[i] - p[i - 1]); var b = Flat(p[i + 1] - p[i]);
                if (a.sqrMagnitude < .01f || b.sqrMagnitude < .01f) continue;
                mx = Mathf.Max(mx, Vector3.Angle(a, b));
            }
            return mx;
        }

        /// <summary>안쪽 모서리를 둥근 연석으로: 두 연석 선(팔 끝에서 바깥 방향 da·db)이 만나는 X에서 반지름 R 원이 양쪽 선에 닿게.
        /// 팔 끝 → 접점까지는 곧은 연석, 접점 사이는 원호. 보도 바깥선은 같은 중심의 작은 원호 (보도보다 R이 작으면 뾰족하게).
        /// 자리가 모자라면 R을 줄이고, 연석 선이 교차로 쪽에서 안 만나면 false.</summary>
        public static bool Fillet(Vector3 aIn, Vector3 aOut, Vector3 da, Vector3 bIn, Vector3 bOut, Vector3 db, float R, out List<Vector3> cin, out List<Vector3> cout)
            => Fillet(aIn, aOut, da, bIn, bOut, db, R, out cin, out cout, out _);
        public static bool Fillet(Vector3 aIn, Vector3 aOut, Vector3 da, Vector3 bIn, Vector3 bOut, Vector3 db, float R, out List<Vector3> cin, out List<Vector3> cout, out float used)
        {
            cin = cout = null; used = 0;
            float den = da.x * db.z - da.z * db.x; if (Mathf.Abs(den) < 1e-4f) return false;
            var w = bIn - aIn; float t = (w.x * db.z - w.z * db.x) / den, u = (w.x * da.z - w.z * da.x) / den;
            if (t > .05f || u > .05f || t < -60 || u < -60) return false;
            float half = Vector3.Angle(Flat(da), Flat(db)) * .5f * Mathf.Deg2Rad; if (half < .05f) return false;
            float tanH = Mathf.Tan(half), sinH = Mathf.Sin(half);
            R = Mathf.Min(R, Mathf.Max(0, -t) * tanH, Mathf.Max(0, -u) * tanH); if (R < .4f) return false; used = R;
            float y0 = aIn.y, y1 = bIn.y;
            var X = Flat(aIn) + Flat(da) * t; float lt = R / tanH;
            var Ta = X + Flat(da) * lt; var Tb = X + Flat(db) * lt;
            var bis = (Flat(da) + Flat(db)).normalized; var C = X + bis * (R / sinH);
            Vector3 sa = Flat(aOut - aIn), sb = Flat(bOut - bIn);   // 보도 폭 (블록 쪽)
            float swa = sa.magnitude, swb = sb.magnitude;
            var Xo = X + bis * (Mathf.Max(swa, swb) / sinH);           // 바깥선끼리 만나는 곳 (같은 폭일 때)
            var va = Ta - C; var vb = Tb - C;
            bool outer = Vector3.Dot(sa, va) > 0;   // 보도가 원 바깥쪽 = 꺾인 길의 바깥 모서리 (보도도 같은 중심의 큰 원호)
            float a0 = Mathf.Atan2(va.z, va.x), sweep = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, Mathf.Atan2(vb.z, vb.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            int m = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(sweep) * Mathf.Rad2Deg / 3f));   // 3도마다 (9도면 모서리가 각져 보였음, 2026-12-19)
            cin = new List<Vector3>(m + 3); cout = new List<Vector3>(m + 3);
            bool headA = (Flat(aIn) - Ta).sqrMagnitude > .01f, tailB = (Flat(bIn) - Tb).sqrMagnitude > .01f;
            int total = m + 1 + (headA ? 1 : 0) + (tailB ? 1 : 0), idx = 0;
            float Y(int k) => Mathf.Lerp(y0, y1, total <= 1 ? 0 : k / (float)(total - 1));
            if (headA) { cin.Add(aIn); cout.Add(aOut); idx++; }
            for (int k = 0; k <= m; k++, idx++)
            {
                float f = k / (float)m, ang = a0 + sweep * f;
                var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                var pi = C + dir * R; float sw = Mathf.Lerp(swa, swb, f), ro = outer ? R + sw : R - sw;
                Vector3 po;
                if (ro > .25f) po = C + dir * ro;
                else po = f < .5f ? Vector3.Lerp(Ta + sa, Xo, f * 2) : Vector3.Lerp(Xo, Tb + sb, f * 2 - 1);
                float y = Y(idx); cin.Add(pi + Vector3.up * y); cout.Add(po + Vector3.up * y);
            }
            if (tailB) { cin.Add(bIn); cout.Add(bOut); }
            if (!headA) { cin[0] = aIn; cout[0] = aOut; }
            if (!tailB) { cin[^1] = bIn; cout[^1] = bOut; }
            return true;
        }

        /// <summary>흰 칠 직사각형: 가운데 c, 앞 d로 길이 len, 옆 R로 폭 w.</summary>
        static void Rect(MeshKit k, Vector3 c, Vector3 d, Vector3 R, float len, float w, float y)
        {
            var a = c - R * w / 2; var b = c + R * w / 2; var a2 = a + d * len; var b2 = b + d * len;
            int i0 = k.Vert(At(a, y), Vector3.up, Vector2.zero), i1 = k.Vert(At(b, y), Vector3.up, Vector2.right), i2 = k.Vert(At(a2, y), Vector3.up, Vector2.up), i3 = k.Vert(At(b2, y), Vector3.up, Vector2.one);
            k.TriUp(Paint, i0, i2, i1); k.TriUp(Paint, i1, i2, i3);
        }

        /// <summary>두 선 (p + t·d, 각 팔에서 교차로 쪽은 t&lt;0)이 교차로 안쪽에서 만나는 점. 없으면 가운데.</summary>
        static Vector3 Meet(Vector3 p, Vector3 dp, Vector3 q, Vector3 dq)
        {
            float den = dp.x * dq.z - dp.z * dq.x;
            if (Mathf.Abs(den) > 1e-4f)
            {
                var w = q - p; float t = (w.x * dq.z - w.z * dq.x) / den, u = (w.x * dp.z - w.z * dp.x) / den;
                if (t < 0 && u < 0 && t > -30 && u > -30) return p + dp * t;
            }
            return (p + q) * .5f;
        }

        static List<Vector3> Bez(Vector3 a, Vector3 c, Vector3 b, int m)
        {
            var r = new List<Vector3>(m + 1);
            for (int t = 0; t <= m; t++) { float f = t / (float)m; r.Add((1 - f) * (1 - f) * a + 2 * (1 - f) * f * c + f * f * b); }
            return r;
        }

        static float Ang(Vector3 d) => Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;

        static float Gap(Vector3 a, Vector3 b, int n)
        {
            float g = Mathf.Repeat(Ang(b) - Ang(a), 360);
            return n == 1 ? 360 : (g < .01f ? 360 : g);
        }

        static Vector3 Arc(Vector3 c, Vector3 a, Vector3 b, float f, float gapDeg)
        {
            var va = Flat(a) - Flat(c); var vb = Flat(b) - Flat(c);
            float ra = va.magnitude, rb = vb.magnitude;
            float a0 = Mathf.Atan2(va.z, va.x), sweep = Mathf.Repeat(Mathf.Atan2(vb.z, vb.x) - a0, Mathf.PI * 2);
            if (sweep < .01f) sweep = gapDeg * Mathf.Deg2Rad;
            float t = a0 + sweep * f, rr = Mathf.Lerp(ra, rb, f);
            return Flat(c) + new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * rr + Vector3.up * Mathf.Lerp(a.y, b.y, f);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        static Vector3 At(Vector3 v, float y) => new Vector3(v.x, y, v.z);
        static Vector2 WorldUv(Vector3 v, float tile) => new Vector2(v.x / tile, v.z / tile);
    }
}
