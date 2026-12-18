// 건물 한 채를 코드로: 가로·깊이·층수만 정하면 칸(창문 한 줄)을 반복해 겉면을 만듦.
// 상자를 늘리면 창문 칸이 늘어나서, 옆으로 길게 늘리면 집이 이어진 거리가 됨. 로컬: x 가로, z 깊이(앞 = -z, 도로 쪽), y 위.
using UnityEngine;

namespace HandCity
{
    public static class BuildingMesh
    {
        public const int Wall = 0, Glass = 1, Trim = 2, Roof = 3, Accent = 4, Dark = 5, Subs = 6;

        public struct Palette { public Color wall, glass, trim, roof, accent, dark; }

        static readonly string[] houseWalls = { "#b5563e", "#c96f4a", "#e8dcc2", "#efe3b8", "#a9c1cf", "#f2efe8", "#9fb59a", "#d9b48f", "#8f4a3a" };
        static readonly string[] shopWalls = { "#e9e2d0", "#c9b8a0", "#7c8c9a", "#b96a4f", "#e6d4a8", "#5f6f62" };
        static readonly string[] officeWalls = { "#cfd2d4", "#b9b1a4", "#8d969c", "#e3e0d8", "#6f7680" };
        static readonly string[] accents = { "#2f6b4f", "#a8342f", "#1f4f7a", "#d39a2a", "#6d3b6e", "#2b2b2b", "#c0563a" };

        public static Palette Colors(Bld b)
        {
            var r = new System.Random(b.seed);
            string[] walls = b.kind == BldKind.House ? houseWalls : b.kind == BldKind.Shop ? shopWalls : officeWalls;
            return new Palette
            {
                wall = Look.Hex(walls[r.Next(walls.Length)]),
                glass = b.kind == BldKind.Office ? Look.Hex("#5d7f96") : Look.Hex("#3d4a55"),
                trim = Look.Hex(r.NextDouble() < .7 ? "#f4f1ea" : "#3a3a3a"),
                roof = Look.Hex(b.kind == BldKind.House ? (r.NextDouble() < .5 ? "#4b4f57" : "#9a4b37") : "#8c8a86"),
                accent = Look.Hex(accents[r.Next(accents.Length)]),
                dark = Look.Hex("#2a2622"),
            };
        }

        public static Mesh Make(Bld b)
        {
            var k = new MeshKit(Subs);
            var r = new System.Random(b.seed);
            float W = b.w, D = b.d, gH = Rules.GroundH(b.kind), fH = Rules.FloorH(b.kind), top = Rules.Height(b);
            float x0 = -W / 2, x1 = W / 2, z0 = -D / 2, z1 = D / 2;
            bool office = b.kind == BldKind.Office, shop = b.kind == BldKind.Shop, house = b.kind == BldKind.House;
            float bay = office ? 3.0f : 3.6f;

            // 벽 몸통: 땅~지붕
            k.Box(Wall, new Vector3(x0, 0, z0), new Vector3(x1, top, z1), top: !house || D > 16);
            // 층 사이 띠 (돌출)
            for (int f = 1; f < b.floors; f++)
            {
                float y = gH + fH * (f - 1);
                k.Box(Trim, new Vector3(x0 - .12f, y - .12f, z0 - .12f), new Vector3(x1 + .12f, y + .08f, z1 + .12f));
            }
            // 네 면의 창문
            Side(k, b, r, new Vector3(x0, 0, z0), Vector3.right, W, true, bay);     // 앞
            Side(k, b, r, new Vector3(x1, 0, z1), Vector3.left, W, false, bay);     // 뒤
            Side(k, b, r, new Vector3(x1, 0, z0), Vector3.forward, D, false, bay);  // 오른쪽
            Side(k, b, r, new Vector3(x0, 0, z1), Vector3.back, D, false, bay);     // 왼쪽

            // 지붕
            if (house && D <= 16)
            {   // 박공: 가로 방향 용마루
                float rh = Mathf.Min(D * .42f, 5.5f), ov = .4f;
                var a0 = new Vector3(x0 - ov, top, z0 - ov); var a1 = new Vector3(x1 + ov, top, z0 - ov);
                var b0 = new Vector3(x0 - ov, top, z1 + ov); var b1 = new Vector3(x1 + ov, top, z1 + ov);
                var r0 = new Vector3(x0 - ov, top + rh, 0); var r1 = new Vector3(x1 + ov, top + rh, 0);
                k.Quad(Roof, a0, r0, r1, a1); k.Quad(Roof, b1, r1, r0, b0);
                k.Tri(Wall, new Vector3(x0, top, z0), new Vector3(x0, top, z1), new Vector3(x0, top + rh - .3f, 0));
                k.Tri(Wall, new Vector3(x1, top, z1), new Vector3(x1, top, z0), new Vector3(x1, top + rh - .3f, 0));
                // 굴뚝: 이어진 집마다 하나씩
                int units = Mathf.Max(1, Mathf.RoundToInt(W / 7.5f));
                for (int u = 0; u < units; u++)
                {
                    float cx = x0 + W * (u + .5f) / units + (float)(r.NextDouble() - .5) * 1.5f;
                    k.Box(Wall, new Vector3(cx - .45f, top + rh * .4f, 1.2f), new Vector3(cx + .45f, top + rh + .9f, 2.1f));
                }
                // 지붕창
                if (W > 10) for (int u = 0; u < units; u++)
                    {
                        float cx = x0 + W * (u + .5f) / units - 1.2f;
                        float zz = z0 - ov + (D / 2 + ov) * .45f, yy = top + rh * .45f;
                        k.Box(Wall, new Vector3(cx - .9f, yy - .9f, zz - .2f), new Vector3(cx + .9f, yy + .9f, zz + 1.4f));
                        k.Quad(Glass, new Vector3(cx - .6f, yy - .7f, zz - .22f), new Vector3(cx - .6f, yy + .5f, zz - .22f), new Vector3(cx + .6f, yy + .5f, zz - .22f), new Vector3(cx + .6f, yy - .7f, zz - .22f));
                    }
            }
            else
            {   // 평지붕: 난간 + 옥상 설비
                k.Box(Trim, new Vector3(x0 - .05f, top, z0 - .05f), new Vector3(x1 + .05f, top + .7f, z0 + .3f));
                k.Box(Trim, new Vector3(x0 - .05f, top, z1 - .3f), new Vector3(x1 + .05f, top + .7f, z1 + .05f));
                k.Box(Trim, new Vector3(x0 - .05f, top, z0), new Vector3(x0 + .3f, top + .7f, z1));
                k.Box(Trim, new Vector3(x1 - .3f, top, z0), new Vector3(x1 + .05f, top + .7f, z1));
                k.Quad(Roof, new Vector3(x0 + .3f, top + .02f, z0 + .3f), new Vector3(x0 + .3f, top + .02f, z1 - .3f), new Vector3(x1 - .3f, top + .02f, z1 - .3f), new Vector3(x1 - .3f, top + .02f, z0 + .3f));
                int units = Mathf.Clamp(Mathf.RoundToInt(W * D / 90f), 1, 8);
                for (int u = 0; u < units; u++)
                {
                    float cx = Mathf.Lerp(x0 + 2, x1 - 2, (float)r.NextDouble()), cz = Mathf.Lerp(z0 + 2, z1 - 2, (float)r.NextDouble());
                    float s = 1 + (float)r.NextDouble() * 1.4f;
                    k.Box(Roof, new Vector3(cx - s, top, cz - s * .7f), new Vector3(cx + s, top + 1 + (float)r.NextDouble(), cz + s * .7f));
                }
                if (office && b.floors >= 6) k.Box(Trim, new Vector3(x0 + W * .3f, top, z0 + D * .3f), new Vector3(x1 - W * .3f, top + 3.2f, z1 - D * .3f));
            }
            return k.Build("bld" + b.id);
        }

        /// <summary>한 면: 시작점 o에서 방향 dir로 길이 len. 바깥 = dir을 시계 방향으로 돌린 쪽.</summary>
        static void Side(MeshKit k, Bld b, System.Random r, Vector3 o, Vector3 dir, float len, bool front, float bay)
        {
            var outN = new Vector3(dir.z, 0, -dir.x);   // 바깥 방향 (dir을 오른쪽으로 돌림)
            int n = Mathf.Max(1, Mathf.RoundToInt(len / bay)); float bw = len / n;
            float gH = Rules.GroundH(b.kind), fH = Rules.FloorH(b.kind);
            bool office = b.kind == BldKind.Office, shop = b.kind == BldKind.Shop;
            const float e = .03f;   // 벽에서 살짝 띄움 (깜빡임 막기)
            int door = front ? n / 2 : -1;
            for (int i = 0; i < n; i++)
            {
                var a = o + dir * (bw * i);
                // 1층
                if (shop && front)
                {   // 가게 앞: 큰 유리 + 위에 간판 띠 + 차양
                    Pane(k, Glass, a, dir, outN, bw * .08f, bw * .92f, .2f, gH - 1.1f, e);
                    Pane(k, Accent, a, dir, outN, 0, bw, gH - 1.0f, gH - .25f, e * 2);
                    var s0 = a + dir * (bw * .05f) + outN * e + Vector3.up * (gH - 1.05f); var s1 = a + dir * (bw * .95f) + outN * e + Vector3.up * (gH - 1.05f);
                    var aw = outN * 1.3f + Vector3.down * .6f;
                    k.Quad(Accent, s1, s1 + aw, s0 + aw, s0); k.Quad(Accent, s0, s0 + aw, s1 + aw, s1);   // 차양 위·아래
                }
                else if (i == door)
                {
                    Pane(k, Dark, a, dir, outN, bw * .3f, bw * .7f, 0, gH * .72f, e);
                    Pane(k, Trim, a, dir, outN, bw * .24f, bw * .76f, gH * .72f, gH * .8f, e * 2);
                    Pane(k, Trim, a, dir, outN, bw * .2f, bw * .8f, 0, .25f, e * 3);   // 계단
                }
                else Window(k, a, dir, outN, bw, office ? .3f : .95f, office ? gH - .4f : gH - .7f, office, e);
                // 위층
                for (int f = 1; f < b.floors; f++)
                {
                    float y = gH + fH * (f - 1);
                    Window(k, a, dir, outN, bw, y + (office ? .25f : .7f), y + fH - (office ? .25f : .55f), office, e);
                }
            }
        }

        static void Window(MeshKit k, Vector3 a, Vector3 dir, Vector3 outN, float bw, float y0, float y1, bool office, float e)
        {
            float m = office ? bw * .06f : bw * .26f;
            Pane(k, Trim, a, dir, outN, m - .12f, bw - m + .12f, y0 - .14f, y1 + .1f, e);
            Pane(k, Glass, a, dir, outN, m, bw - m, y0, y1, e * 2);
            if (!office) Pane(k, Trim, a, dir, outN, m - .2f, bw - m + .2f, y0 - .22f, y0 - .08f, e * 3);   // 창턱
        }

        /// <summary>벽 위 사각 조각: 면 시작 a에서 dir 방향 u0~u1, 높이 y0~y1, 바깥으로 off만큼.</summary>
        static void Pane(MeshKit k, int s, Vector3 a, Vector3 dir, Vector3 outN, float u0, float u1, float y0, float y1, float off)
        {
            var p0 = a + dir * u0 + outN * off; var p1 = a + dir * u1 + outN * off;
            k.Quad(s, p0 + Vector3.up * y0, p0 + Vector3.up * y1, p1 + Vector3.up * y1, p1 + Vector3.up * y0);
        }
    }
}
