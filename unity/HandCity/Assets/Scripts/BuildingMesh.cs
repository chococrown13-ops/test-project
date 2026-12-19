// 건물 한 채를 코드로: 가로·깊이·층수만 정하면 칸(창문 한 줄)을 반복해 겉면을 만듦.
// 상자를 늘리면 창문 칸이 늘어나서, 옆으로 길게 늘리면 집이 이어진 거리가 됨. 로컬: x 가로, z 깊이(앞 = -z, 도로 쪽), y 위.
using UnityEngine;

namespace HandCity
{
    public static class BuildingMesh
    {
        public const int Wall = 0, Glass = 1, Trim = 2, Roof = 3, Accent = 4, Dark = 5, Subs = 6;

        public struct Palette { public Color wall, glass, trim, roof, accent, dark; }

        // 테마 후보 (2026-12-18, 사용자가 고르기 전 시안): 주소 &theme=N 으로 바꿔 봄. 저장에는 아직 안 넣음
        //  0 유럽 소도시 (지금): 벽돌·회반죽, 박공지붕
        //  1 한국 동네: 흰·베이지 타일 빌라(평지붕+물탱크), 간판 상가, 유리 사무실
        //  2 모던: 흰·회색 면, 큰 유리, 짙은 테두리
        //  3 파스텔 미니어처: 밝은 파스텔 벽, 청록·주황 지붕
        public static int Theme;
        public static readonly string[] ThemeNames = { "유럽 소도시", "한국 동네", "모던", "파스텔 미니어처" };
        public static bool Gable => Theme is 0 or 3;

        static readonly string[][] houseWallsT = {
            new[] { "#b5563e", "#c96f4a", "#e8dcc2", "#efe3b8", "#a9c1cf", "#f2efe8", "#9fb59a", "#d9b48f", "#8f4a3a" },
            new[] { "#efe9dc", "#e4d9c4", "#d8d3ca", "#f3f0ea", "#c9b9a2", "#b98a6a", "#e9dfcf" },
            new[] { "#f1f1ee", "#dcdcd8", "#c4c6c6", "#e8e4dc", "#9ea3a6" },
            new[] { "#f6c7b6", "#f7e2a6", "#bfe0d4", "#c9d8f0", "#e8c9e6", "#fbefd9", "#d5ecb9" } };
        static readonly string[][] shopWallsT = {
            new[] { "#e9e2d0", "#c9b8a0", "#7c8c9a", "#b96a4f", "#e6d4a8", "#5f6f62" },
            new[] { "#ece7de", "#d6d0c4", "#c2bcb0", "#e3dccf" },
            new[] { "#3a3d41", "#ecebe7", "#c4c6c4", "#d9d4cb" },
            new[] { "#f7d9a8", "#f4b9a8", "#b8ddd0", "#f3eecf" } };
        static readonly string[][] officeWallsT = {
            new[] { "#cfd2d4", "#b9b1a4", "#8d969c", "#e3e0d8", "#6f7680" },
            new[] { "#d9dcdd", "#c6c9cb", "#a8b3ba", "#e2ddd3" },
            new[] { "#eeeeeb", "#5a6068", "#c9cccc", "#e6e1d7" },
            new[] { "#dfe8f2", "#f2e6d6", "#d9eee5" } };
        static readonly string[][] accentsT = {
            new[] { "#2f6b4f", "#a8342f", "#1f4f7a", "#d39a2a", "#6d3b6e", "#2b2b2b", "#c0563a" },
            new[] { "#d6312b", "#1d5fb3", "#f2b705", "#1f9a5a", "#e3602a", "#7a2f9a" },
            new[] { "#2b2d30", "#c9a46a", "#5e7a8a" },
            new[] { "#ef7d5b", "#3fb3a6", "#f2b93b", "#7a8fe0", "#e86f9a" } };

        public static Palette Colors(Bld b)
        {
            var r = new System.Random(b.seed); int t = Mathf.Clamp(Theme, 0, 3);
            if (b.kind == BldKind.Park)   // 잔디·흙길·나무 (2026-12-19)
                return new Palette { wall = Look.Hex(t == 3 ? "#9ccf6e" : "#7fae55"), glass = Look.Hex("#6fa8c8"), trim = Look.Hex("#d8c9a6"), roof = Look.Hex(r.NextDouble() < .5 ? "#4f8a3c" : "#5f9a45"), accent = Look.Hex("#7a5638"), dark = Look.Hex("#2a2622") };
            if (b.kind == BldKind.School)   // 벽돌·크림 벽, 초록 칠판색 띠
            {
                string[] sw = { "#d9a066", "#c8734f", "#e8d6a8", "#e2b37a" };
                return new Palette { wall = Look.Hex(sw[r.Next(sw.Length)]), glass = Look.Hex("#4c5a63"), trim = Look.Hex("#f4f1ea"), roof = Look.Hex("#8c8a86"), accent = Look.Hex(r.NextDouble() < .5 ? "#2f6b4f" : "#1f4f7a"), dark = Look.Hex("#2a2622") };
            }
            string[] walls = (b.kind == BldKind.House ? houseWallsT : b.kind == BldKind.Shop ? shopWallsT : officeWallsT)[t];
            string glass = t switch { 1 => b.kind == BldKind.Office ? "#6f95ad" : "#4c5a63", 2 => "#7f9fb3", 3 => b.kind == BldKind.Office ? "#8fb8cf" : "#5b7385", _ => b.kind == BldKind.Office ? "#5d7f96" : "#3d4a55" };
            string trim = t switch { 1 => r.NextDouble() < .6 ? "#f7f5f0" : "#8a8580", 2 => "#f6f6f3", 3 => "#fffaf0", _ => r.NextDouble() < .7 ? "#f4f1ea" : "#3a3a3a" };
            string roof = t switch
            {
                1 => b.kind == BldKind.House ? (r.NextDouble() < .5 ? "#3f8a6e" : "#8c8a86") : "#8c8a86",   // 옥상 방수 초록
                2 => "#a3a6a8",
                3 => b.kind == BldKind.House ? (r.NextDouble() < .5 ? "#2f9c95" : "#e0774e") : "#c9c2b8",
                _ => b.kind == BldKind.House ? (r.NextDouble() < .5 ? "#4b4f57" : "#9a4b37") : "#8c8a86"
            };
            var acc = accentsT[t];
            return new Palette
            {
                wall = Look.Hex(walls[r.Next(walls.Length)]),
                glass = Look.Hex(glass), trim = Look.Hex(trim), roof = Look.Hex(roof),
                accent = Look.Hex(acc[r.Next(acc.Length)]),
                dark = Look.Hex(t == 3 ? "#5a4636" : "#2a2622"),
            };
        }

        public static Mesh Make(Bld b) { var k = new MeshKit(Subs); Fill(k, b); return k.Build("bld" + b.id); }

        /// <summary>멀리서 보는 간단한 모양 (덩어리 LOD1): 몸통·지붕 + 층마다 유리 띠 하나. 꼭짓점이 1/10쯤.</summary>
        public static void FillSimple(MeshKit k, Bld b)
        {
            if (b.kind == BldKind.Park) { FillPark(k, b, false); return; }
            float W = b.w, D = b.d, gH = Rules.GroundH(b.kind), fH = Rules.FloorH(b.kind), top = Rules.Height(b);
            float x0 = -W / 2, x1 = W / 2, z0 = -D / 2, z1 = D / 2; bool house = b.kind == BldKind.House;
            bool gable = house && D <= 16 && Gable;
            k.Box(Wall, new Vector3(x0, 0, z0), new Vector3(x1, top, z1), top: !gable);
            if (gable)
            {
                float rh = Mathf.Min(D * .42f, 5.5f), ov = .4f;
                var a0 = new Vector3(x0 - ov, top, z0 - ov); var a1 = new Vector3(x1 + ov, top, z0 - ov);
                var b0 = new Vector3(x0 - ov, top, z1 + ov); var b1 = new Vector3(x1 + ov, top, z1 + ov);
                var r0 = new Vector3(x0 - ov, top + rh, 0); var r1 = new Vector3(x1 + ov, top + rh, 0);
                k.Quad(Roof, a0, r0, r1, a1); k.Quad(Roof, b1, r1, r0, b0);
                k.Tri(Wall, new Vector3(x0, top, z0), new Vector3(x0, top, z1), new Vector3(x0, top + rh - .3f, 0));
                k.Tri(Wall, new Vector3(x1, top, z1), new Vector3(x1, top, z0), new Vector3(x1, top + rh - .3f, 0));
            }
            else k.Quad(Roof, new Vector3(x0, top + .03f, z0), new Vector3(x0, top + .03f, z1), new Vector3(x1, top + .03f, z1), new Vector3(x1, top + .03f, z0));
            const float e = .04f;
            var sides = new[] { (new Vector3(x0, 0, z0), Vector3.right, W), (new Vector3(x1, 0, z1), Vector3.left, W), (new Vector3(x1, 0, z0), Vector3.forward, D), (new Vector3(x0, 0, z1), Vector3.back, D) };
            foreach (var (o, dir, len) in sides)
            {
                var outN = new Vector3(dir.z, 0, -dir.x);
                for (int f = 0; f < b.floors; f++)
                {
                    float y0 = f == 0 ? .9f : gH + fH * (f - 1) + .6f, y1 = f == 0 ? gH - .6f : gH + fH * f - .6f;
                    Pane(k, Glass, o, dir, outN, .7f, len - .7f, y0, y1, e);
                }
            }
        }

        // ---- 대지 (덩어리에만 그림, 건물 크기 시험에는 안 들어감): 0 포장 길, 1 생울타리·담, 2 꽃·관목, 3 태양광판
        public const int LotPave = 0, LotHedge = 1, LotShrub = 2, LotSolar = 3, LotSubs = 4;
        public static Color[] LotColors(Bld b)
        {
            var r = new System.Random(b.seed ^ 0x5a5a);
            string hedge = Theme == 1 ? (r.NextDouble() < .5 ? "#cfc3ad" : "#b9ad99") : r.NextDouble() < .5 ? "#4f7d3b" : "#5d8a40";   // 한국 동네는 담장
            string shrub = new[] { "#6f9a4a", "#d98a9a", "#e8c35a", "#8fb3d9" }[r.Next(4)];
            return new[] { Look.Hex("#d6cfc1"), Look.Hex(hedge), Look.Hex(shrub), Look.Hex("#2c3a52") };
        }

        /// <summary>앞마당: 문에서 보도까지 길, 앞 경계 울타리(한국 동네는 담), 마당 구석 관목, 박공지붕 태양광판. 로컬 좌표.</summary>
        public static void FillLot(MeshKit k, Bld b)
        {
            var r = new System.Random(b.seed ^ 0x3c3c);
            float W = b.w, D = b.d, x0 = -W / 2, x1 = W / 2, z0 = -D / 2, top = Rules.Height(b);
            if (b.kind != BldKind.House) return;
            float sb = Rules.Setback(b.kind), fz = z0 - sb + .25f;   // 앞 경계 (보도에서 조금 안)
            int units = Mathf.Max(1, Mathf.RoundToInt(W / 7.5f));
            float bay = Mathf.Max(1, Mathf.RoundToInt(W / 3.6f)); float door = x0 + W * (Mathf.Floor(bay / 2) + .5f) / bay;   // Side()의 가운데 문 칸
            // 길
            k.Quad(LotPave, new Vector3(door - .7f, .04f, fz - .2f), new Vector3(door - .7f, .04f, z0), new Vector3(door + .7f, .04f, z0), new Vector3(door + .7f, .04f, fz - .2f));
            // 울타리·담: 문 길만 비움
            bool wall = Theme == 1; float h = wall ? 1.3f : .85f, t = wall ? .22f : .55f;
            if (door - 1.1f > x0 + .2f) k.Box(LotHedge, new Vector3(x0 + .1f, 0, fz), new Vector3(door - 1.1f, h, fz + t));
            if (door + 1.1f < x1 - .2f) k.Box(LotHedge, new Vector3(door + 1.1f, 0, fz), new Vector3(x1 - .1f, h, fz + t));
            // 관목: 마당 양 구석
            for (int i = 0; i < 2; i++)
            {
                float cx = i == 0 ? Mathf.Lerp(x0 + 1, door - 1.6f, (float)r.NextDouble()) : Mathf.Lerp(door + 1.6f, x1 - 1, (float)r.NextDouble());
                if (cx < x0 + .8f || cx > x1 - .8f) continue;
                float s = .45f + (float)r.NextDouble() * .3f, cz = z0 - sb * .45f;
                k.Box(LotShrub, new Vector3(cx - s, 0, cz - s), new Vector3(cx + s, s * 1.4f, cz + s));
            }
            // 태양광판: 박공지붕 앞 경사면에 (집 열 채 중 넷쯤)
            if (Gable && D <= 16 && r.NextDouble() < .4)
            {
                float rh = Mathf.Min(D * .42f, 5.5f), ov = .4f;
                var a = new Vector3(0, top, z0 - ov); var ridge = new Vector3(0, top + rh, 0);
                var up = ridge - a; var nrm = Vector3.Cross(Vector3.right, up).normalized; if (nrm.y < 0) nrm = -nrm;
                for (int u = 0; u < units; u++)
                {
                    float c = x0 + W * (u + .5f) / units, half = Mathf.Min(2.2f, W / units * .32f);
                    var p0 = a + up * .18f + nrm * .07f; var p1 = a + up * .7f + nrm * .07f;
                    k.Quad(LotSolar, new Vector3(c - half, p0.y, p0.z), new Vector3(c - half, p1.y, p1.z), new Vector3(c + half, p1.y, p1.z), new Vector3(c + half, p0.y, p0.z));
                }
            }
        }

        [System.ThreadStatic] static bool shutters;
        public static void Fill(MeshKit k, Bld b)
        {
            if (b.kind == BldKind.Park) { FillPark(k, b, true); return; }
            var r = new System.Random(b.seed);
            float W = b.w, D = b.d, gH = Rules.GroundH(b.kind), fH = Rules.FloorH(b.kind), top = Rules.Height(b);
            float x0 = -W / 2, x1 = W / 2, z0 = -D / 2, z1 = D / 2;
            if (b.kind == BldKind.School)
            {   // 국기 게양대 (앞 왼쪽 마당) + 앞면 위 시계
                float px = x0 + 1.2f, pz = z0 - 1.6f;
                k.Box(Trim, new Vector3(px - .08f, 0, pz - .08f), new Vector3(px + .08f, 8.5f, pz + .08f));
                k.Box(Accent, new Vector3(px + .08f, 7.1f, pz - .03f), new Vector3(px + 2.1f, 8.3f, pz + .03f));
                k.Box(Trim, new Vector3(-.9f, top - 2.1f, z0 - .12f), new Vector3(.9f, top - .3f, z0));
                k.Box(Dark, new Vector3(-.06f, top - 1.3f, z0 - .16f), new Vector3(.06f, top - .55f, z0 - .12f));
                k.Box(Dark, new Vector3(-.06f, top - 1.3f, z0 - .16f), new Vector3(.5f, top - 1.18f, z0 - .12f));
            }
            bool office = b.kind == BldKind.Office, shop = b.kind == BldKind.Shop, house = b.kind == BldKind.House;
            float bay = office ? 3.0f : 3.6f;

            // 벽 몸통: 땅~지붕
            k.Box(Wall, new Vector3(x0, 0, z0), new Vector3(x1, top, z1), top: !house || D > 16 || !Gable);
            // 참고 그림(작은 섬 마을)처럼: 집은 돌 받침 위에, 창 옆 덧창 (유럽·파스텔 테마)
            shutters = house && Gable;
            if (house) k.Box(Trim, new Vector3(x0 - .18f, 0, z0 - .18f), new Vector3(x1 + .18f, .45f, z1 + .18f));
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
            if (house && D <= 16 && Gable)
            {   // 박공: 가로 방향 용마루
                float rh = Mathf.Min(D * .42f, 5.5f), ov = .4f;
                var a0 = new Vector3(x0 - ov, top, z0 - ov); var a1 = new Vector3(x1 + ov, top, z0 - ov);
                var b0 = new Vector3(x0 - ov, top, z1 + ov); var b1 = new Vector3(x1 + ov, top, z1 + ov);
                var r0 = new Vector3(x0 - ov, top + rh, 0); var r1 = new Vector3(x1 + ov, top + rh, 0);
                k.Quad(Roof, a0, r0, r1, a1); k.Quad(Roof, b1, r1, r0, b0);
                // 처마 끝 흰 띠 (지붕 가장자리가 또렷하게)
                k.Box(Trim, a0 + new Vector3(0, -.18f, -.05f), a1 + new Vector3(0, .02f, .12f));
                k.Box(Trim, b0 + new Vector3(0, -.18f, -.12f), b1 + new Vector3(0, .02f, .05f));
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
                if (Theme == 1 && house)
                {   // 빌라 옥상 물탱크 + 계단실
                    k.Box(Trim, new Vector3(x1 - 3.4f, top, z1 - 3.2f), new Vector3(x1 - 1f, top + 2.6f, z1 - .6f));
                    k.Box(Accent, new Vector3(x0 + 1.2f, top + .2f, z1 - 2.6f), new Vector3(x0 + 2.8f, top + 1.8f, z1 - 1f));
                }
                if (Theme == 1 && b.floors >= 2 && !office)
                    for (int f = 1; f < b.floors; f++)
                    {   // 앞 발코니 띠
                        float y = Rules.GroundH(b.kind) + Rules.FloorH(b.kind) * (f - 1);
                        k.Box(Trim, new Vector3(x0 + .6f, y, z0 - .55f), new Vector3(x1 - .6f, y + 1.05f, z0));
                    }
                if (office && b.floors >= 6) k.Box(Trim, new Vector3(x0 + W * .3f, top, z0 + D * .3f), new Vector3(x1 - W * .3f, top + 3.2f, z1 - D * .3f));
            }
        }

        /// <summary>공원: 잔디 판 + 둘레 돌 띠 + 십자 흙길 + 가운데 분수 + 나무·벤치. near=false면 나무만 단순하게.</summary>
        static void FillPark(MeshKit k, Bld b, bool near)
        {
            var r = new System.Random(b.seed);
            float W = b.w, D = b.d, x0 = -W / 2, x1 = W / 2, z0 = -D / 2, z1 = D / 2, h = .3f, pw = Mathf.Min(2.4f, Mathf.Min(W, D) * .12f);
            k.Box(Wall, new Vector3(x0, 0, z0), new Vector3(x1, h, z1));
            if (near)
            {
                const float e = .4f;
                k.Box(Trim, new Vector3(x0, 0, z0), new Vector3(x1, h + .08f, z0 + e)); k.Box(Trim, new Vector3(x0, 0, z1 - e), new Vector3(x1, h + .08f, z1));
                k.Box(Trim, new Vector3(x0, 0, z0), new Vector3(x0 + e, h + .08f, z1)); k.Box(Trim, new Vector3(x1 - e, 0, z0), new Vector3(x1, h + .08f, z1));
                float y = h + .02f;
                k.Quad(Trim, new Vector3(-pw / 2, y, z0), new Vector3(-pw / 2, y, z1), new Vector3(pw / 2, y, z1), new Vector3(pw / 2, y, z0));
                k.Quad(Trim, new Vector3(x0, y + .005f, -pw / 2), new Vector3(x0, y + .005f, pw / 2), new Vector3(x1, y + .005f, pw / 2), new Vector3(x1, y + .005f, -pw / 2));
                float f = Mathf.Min(2.6f, Mathf.Min(W, D) * .14f);   // 분수
                if (Mathf.Min(W, D) > 14)
                {
                    k.Box(Trim, new Vector3(-f, 0, -f), new Vector3(f, h + .55f, f));
                    k.Quad(Glass, new Vector3(-f + .3f, h + .56f, -f + .3f), new Vector3(-f + .3f, h + .56f, f - .3f), new Vector3(f - .3f, h + .56f, f - .3f), new Vector3(f - .3f, h + .56f, -f + .3f));
                    k.Box(Trim, new Vector3(-.25f, h, -.25f), new Vector3(.25f, h + 1.6f, .25f));
                }
            }
            int n = Mathf.Clamp(Mathf.RoundToInt(W * D / 80f), 2, 24);
            for (int i = 0, tries = 0; i < n && tries < n * 6; tries++)
            {
                float cx = Mathf.Lerp(x0 + 2, x1 - 2, (float)r.NextDouble()), cz = Mathf.Lerp(z0 + 2, z1 - 2, (float)r.NextDouble());
                if (Mathf.Abs(cx) < pw / 2 + 1.6f || Mathf.Abs(cz) < pw / 2 + 1.6f) continue;   // 길 위는 비움
                i++;
                float s = 1.3f + (float)r.NextDouble() * 1.1f, th = 1.6f + (float)r.NextDouble() * 1.2f;
                if (near) k.Box(Accent, new Vector3(cx - .18f, h, cz - .18f), new Vector3(cx + .18f, h + th, cz + .18f));
                k.Box(Roof, new Vector3(cx - s, h + th, cz - s), new Vector3(cx + s, h + th + s * 1.5f, cz + s));
                if (near) k.Box(Roof, new Vector3(cx - s * .65f, h + th + s * 1.5f, cz - s * .65f), new Vector3(cx + s * .65f, h + th + s * 2.1f, cz + s * .65f));
            }
            if (near) foreach (int sg in new[] { -1, 1 })   // 벤치: 앞쪽 길 양옆
                {
                    float bz = z0 + D * .25f, bx = sg * (pw / 2 + .5f);
                    k.Box(Accent, new Vector3(bx - .25f, h, bz - .9f), new Vector3(bx + .25f, h + .45f, bz + .9f));
                }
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
                    if (b.kind == BldKind.House)
                    {   // 문 위 작은 차양
                        var c0 = a + dir * (bw * .2f) + Vector3.up * (gH * .86f); var c1 = a + dir * (bw * .8f) + Vector3.up * (gH * .86f);
                        var ov2 = outN * 1.0f + Vector3.down * .3f;
                        k.Quad(Roof, c1, c1 + ov2, c0 + ov2, c0); k.Quad(Roof, c0, c0 + ov2, c1 + ov2, c1);
                    }
                }
                else Window(k, a, dir, outN, bw, office ? .3f : .95f, office ? gH - .4f : gH - .7f, office || Theme == 2, e);
                // 위층
                for (int f = 1; f < b.floors; f++)
                {
                    float y = gH + fH * (f - 1);
                    bool wide = office || Theme == 2;   // 모던: 큰 유리
                    Window(k, a, dir, outN, bw, y + (wide ? .25f : .7f), y + fH - (wide ? .25f : .55f), wide, e);
                }
            }
        }

        static void Window(MeshKit k, Vector3 a, Vector3 dir, Vector3 outN, float bw, float y0, float y1, bool office, float e)
        {
            float m = office ? bw * .06f : bw * .26f;
            Pane(k, Trim, a, dir, outN, m - .12f, bw - m + .12f, y0 - .14f, y1 + .1f, e);
            Pane(k, Glass, a, dir, outN, m, bw - m, y0, y1, e * 2);
            if (!office) Pane(k, Trim, a, dir, outN, m - .2f, bw - m + .2f, y0 - .22f, y0 - .08f, e * 3);   // 창턱
            if (!office && shutters)
            {   // 덧창: 창 양옆 (악센트 색)
                float sw = Mathf.Min((y1 - y0) * .38f, m - .2f);
                if (sw > .25f) { Pane(k, Accent, a, dir, outN, m - .14f - sw, m - .14f, y0 - .05f, y1 + .02f, e * 2); Pane(k, Accent, a, dir, outN, bw - m + .14f, bw - m + .14f + sw, y0 - .05f, y1 + .02f, e * 2); }
            }
        }

        /// <summary>벽 위 사각 조각: 면 시작 a에서 dir 방향 u0~u1, 높이 y0~y1, 바깥으로 off만큼.</summary>
        static void Pane(MeshKit k, int s, Vector3 a, Vector3 dir, Vector3 outN, float u0, float u1, float y0, float y1, float off)
        {
            var p0 = a + dir * u0 + outN * off; var p1 = a + dir * u1 + outN * off;
            k.Quad(s, p0 + Vector3.up * y0, p0 + Vector3.up * y1, p1 + Vector3.up * y1, p1 + Vector3.up * y0);
        }
    }
}
