// 건물 한 채를 코드로: 가로·깊이·층수만 정하면 칸(창문 한 줄)을 반복해 겉면을 만듦.
// 상자를 늘리면 창문 칸이 늘어나서, 옆으로 길게 늘리면 집이 이어진 거리가 됨. 로컬: x 가로, z 깊이(앞 = -z, 도로 쪽), y 위.
using System.Collections.Generic;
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
                return new Palette { wall = Look.Hex(t == 3 ? "#9ccf6e" : "#86b35a"), glass = Look.Hex("#6fa8c8"), trim = Look.Hex("#cfc8ba"), roof = Look.Hex("#3f6f35"), accent = Look.Hex("#5fa9c9"), dark = Look.Hex("#4a3b2e") };
            if (b.kind == BldKind.School)   // 벽돌·크림 벽, 초록 칠판색 띠
            {
                string[] sw = { "#d9a066", "#c8734f", "#e8d6a8", "#e2b37a" };
                return new Palette { wall = Look.Hex(sw[r.Next(sw.Length)]), glass = Look.Hex("#4c5a63"), trim = Look.Hex("#f4f1ea"), roof = Look.Hex("#8c8a86"), accent = Look.Hex(r.NextDouble() < .5 ? "#2f6b4f" : "#1f4f7a"), dark = Look.Hex("#2a2622") };
            }
            string[] walls = (b.kind == BldKind.House ? houseWallsT : b.kind == BldKind.Shop ? shopWallsT : officeWallsT)[t];
            int dist = b.kind == BldKind.House ? District(b.c) : 2;
            string glass = t switch { 1 => b.kind == BldKind.Office ? "#6f95ad" : "#4c5a63", 2 => "#7f9fb3", 3 => b.kind == BldKind.Office ? "#8fb8cf" : "#5b7385", _ => b.kind == BldKind.Office ? "#5d7f96" : "#3d4a55" };
            string trim = t switch { 1 => r.NextDouble() < .6 ? "#f7f5f0" : "#8a8580", 2 => "#f6f6f3", 3 => "#fffaf0", _ => r.NextDouble() < .7 ? "#f4f1ea" : "#3a3a3a" };
            string roof = t switch
            {
                1 => b.kind == BldKind.House ? (r.NextDouble() < .5 ? "#3f8a6e" : "#8c8a86") : "#8c8a86",   // 옥상 방수 초록
                2 => "#a3a6a8",
                3 => b.kind == BldKind.House ? (r.NextDouble() < .5 ? "#2f9c95" : "#e0774e") : "#c9c2b8",
                _ => b.kind == BldKind.House ? (r.NextDouble() < .5 ? "#4b4f57" : "#9a4b37") : "#8c8a86"
            };
            double rr = r.NextDouble();   // 동네 기운: 지붕 두 색 중 동네 색을 85%로 (뽑는 수는 늘 같음)
            if (dist < 2 && b.kind == BldKind.House && t != 2)
            {
                string[] two = t switch { 1 => new[] { "#3f8a6e", "#8c8a86" }, 3 => new[] { "#e0774e", "#2f9c95" }, _ => new[] { "#9a4b37", "#4b4f57" } };
                roof = two[rr < .85 ? dist : 1 - dist];
            }
            var acc = accentsT[t];
            return new Palette
            {
                wall = Look.Hex(DistrictWall(walls, r.Next(walls.Length), dist, r.NextDouble())),
                glass = Look.Hex(glass), trim = Look.Hex(trim), roof = Look.Hex(roof),
                accent = Look.Hex(acc[r.Next(acc.Length)]),
                dark = Look.Hex(t == 3 ? "#5a4636" : "#2a2622"),
            };
        }

        // ---- 동네 기운 (2026-12-19, 구역 테마 B의 가벼운 판): 땅 위치의 큰 무늬(약 300m)로 집 동네를 셋으로 나눔.
        //  0 따뜻한 동네: 붉은 지붕·따뜻한 벽 쪽, 1 차분한 동네: 짙은 지붕·밝은 벽 쪽, 2 섞인 동네. 저장 안 함 (위치에서 바로 계산)
        public static bool Districts = true;
        public static int District(Vector2 c)
        {
            if (!Districts) return 2;
            float n = Mathf.PerlinNoise(c.x / 260f + 37.1f, c.y / 260f + 11.3f);
            return n < .44f ? 0 : n > .56f ? 1 : 2;
        }
        /// <summary>벽 색: 동네가 정해지면 70%는 그 동네 몫(따뜻 = 빨강이 파랑보다 확 진한 벽돌·황토, 차분 = 나머지)에서 고름.</summary>
        static string DistrictWall(string[] walls, int pick, int dist, double roll)
        {
            if (dist == 2 || roll >= .7) return walls[pick];
            var part = new List<string>();
            foreach (var w in walls) { var c = Look.Hex(w); if ((c.r - c.b > .2f) == (dist == 0)) part.Add(w); }
            return part.Count == 0 ? walls[pick] : part[pick % part.Count];
        }

        static readonly int[] Ident = { 0, 1, 2, 3, 4, 5 };
        static void Fence(MeshKit k, Vector3 a, Vector3 c)
        {   // 낮은 철망 울타리 (축 방향만): 위·아래 가로대 + 2.5m마다 기둥 (짙은 색)
            var d = c - a; float len = d.magnitude; if (len < .3f) return; var t = new Vector3(.04f, 0, .04f);
            Vector3 lo = Vector3.Min(a, c) - t, hi = Vector3.Max(a, c) + t;
            k.Box(Dark, lo + Vector3.up * 1.35f, hi + Vector3.up * 1.45f);
            k.Box(Dark, lo + Vector3.up * .15f, hi + Vector3.up * .22f);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.5f));
            for (int i = 0; i <= n; i++) { var p = a + d * i / n; k.Box(Dark, p - new Vector3(.06f, 0, .06f), p + new Vector3(.06f, 1.5f, .06f)); }
        }

        public static Mesh Make(Bld b) { var k = new MeshKit(Subs); Fill(k, b); return k.Build("bld" + b.id); }

        /// <summary>멀리서 보는 간단한 모양 (덩어리 LOD1): 몸통·지붕 + 층마다 유리 띠 하나. 꼭짓점이 1/10쯤.</summary>
        public static void FillSimple(MeshKit k, Bld b)
        {
            if (b.kind == BldKind.Park) { FillPark(k, b, false); return; }
            float W = b.w, D = b.d, gH = Rules.GroundH(b.kind), fH = Rules.FloorH(b.kind), top = Rules.Height(b);
            float x0 = -W / 2, x1 = W / 2, z0 = -D / 2, z1 = D / 2;
            var st = StyleOf(b); bool pitched = st.roof != RoofKind.Flat;
            float yS = st.setFloors > 0 ? top - fH * st.setFloors : top, si = st.setIn;
            k.Box(Wall, new Vector3(x0, 0, z0), new Vector3(x1, yS, z1), top: !pitched);
            if (st.setFloors > 0) k.Box(Wall, new Vector3(x0 + si, yS, z0 + si), new Vector3(x1 - si, top, z1 - si), false);
            float ri = st.setFloors > 0 ? si : 0;
            if (pitched) PitchRoof(k, st.roof, x0, x1, z0, z1, top, false);
            else k.Quad(Roof, new Vector3(x0 + ri, top + .03f, z0 + ri), new Vector3(x0 + ri, top + .03f, z1 - ri), new Vector3(x1 - ri, top + .03f, z1 - ri), new Vector3(x1 - ri, top + .03f, z0 + ri));
            if (st.tower) Tower(k, b, st, x0, x1, z0, gH, fH, top, false);
            if (st.bayWin)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(W / 3.6f)); float bw = W / n, xa = x0 + bw * (n / 2);
                k.Box(Wall, new Vector3(xa - .15f, gH - .05f, z0 - .75f), new Vector3(xa + bw + .15f, top - (pitched ? .25f : .6f), z0));
            }
            const float e = .04f;
            for (int part = 0; part < (st.setFloors > 0 ? 2 : 1); part++)
            {
                float i = part == 0 ? 0 : si; int fa = part == 0 ? 0 : b.floors - st.setFloors, fb = part == 0 ? b.floors - st.setFloors : b.floors;
                float X0 = x0 + i, X1 = x1 - i, Z0 = z0 + i, Z1 = z1 - i, w = X1 - X0, d = Z1 - Z0;
                var sides = new[] { (new Vector3(X0, 0, Z0), Vector3.right, w), (new Vector3(X1, 0, Z1), Vector3.left, w), (new Vector3(X1, 0, Z0), Vector3.forward, d), (new Vector3(X0, 0, Z1), Vector3.back, d) };
                foreach (var (o, dir, len) in sides)
                {
                    var outN = new Vector3(dir.z, 0, -dir.x);
                    for (int f = fa; f < fb; f++)
                    {
                        float y0 = f == 0 ? .9f : gH + fH * (f - 1) + .6f, y1 = f == 0 ? gH - .6f : gH + fH * f - .6f;
                        Pane(k, Glass, o, dir, outN, .7f, len - .7f, y0, y1, e);
                    }
                }
            }
        }

        // ---- 대지 (덩어리에만 그림, 건물 크기 시험에는 안 들어감): 0 포장 길, 1 생울타리·담, 2 꽃·관목, 3 태양광판
        public const int LotPave = 0, LotHedge = 1, LotShrub = 2, LotSolar = 3, LotSubs = 4;
        public static Color[] LotColors(Bld b)
        {
            var r = new System.Random(b.seed ^ 0x5a5a);
            if (b.kind == BldKind.Park) return new[] { Look.Hex("#ddc9a0"), Look.Hex("#3f6f35"), Look.Hex(new[] { "#e78aa8", "#f2c94c", "#b48ad9", "#f08a5d" }[r.Next(4)]), Look.Hex("#2c3a52") };
            if (b.kind == BldKind.School) return new[] { Look.Hex("#c9a878"), Look.Hex("#4a7a3c"), Look.Hex("#f6f3ec"), Look.Hex("#2c3a52") };
            string hedge = Theme == 1 ? (r.NextDouble() < .5 ? "#cfc3ad" : "#b9ad99") : r.NextDouble() < .5 ? "#4f7d3b" : "#5d8a40";   // 한국 동네는 담장
            string shrub = new[] { "#6f9a4a", "#d98a9a", "#e8c35a", "#8fb3d9" }[r.Next(4)];
            return new[] { Look.Hex("#d6cfc1"), Look.Hex(hedge), Look.Hex(shrub), Look.Hex("#2c3a52") };
        }

        /// <summary>앞마당: 문에서 보도까지 길, 앞 경계 울타리(한국 동네는 담), 마당 구석 관목, 박공지붕 태양광판. 로컬 좌표.</summary>
        public static void FillLot(MeshKit k, Bld b)
        {
            if (b.kind == BldKind.Park) { ParkLot(k, b); return; }
            if (b.kind == BldKind.School) { SchoolLot(k, b); return; }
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
            if (StyleOf(b).roof == RoofKind.Side && r.NextDouble() < .4)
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
            if (b.kind == BldKind.School && Rules.SchoolBodyD(b) < b.d - .01f)
            {   // 뒤쪽 건물 + 앞 운동장 (운동장은 FillLot): 건물만 떼어 그리고 뒤로 밂
                var body = new Bld { id = b.id, kind = b.kind, w = b.w, d = Rules.SchoolBodyD(b), floors = b.floors, seed = b.seed };
                var tmp = new MeshKit(Subs); Fill(tmp, body);
                k.Append(tmp, Matrix4x4.Translate(new Vector3(0, 0, (b.d - body.d) / 2)), Ident);
                // 울타리: 대지 둘레 (앞 가운데 교문만 비움)
                float X0 = -b.w / 2 + .15f, X1 = b.w / 2 - .15f, Z0 = -b.d / 2 + .15f, Z1 = b.d / 2 - .15f, gate = 3.5f;
                Fence(k, new Vector3(X0, 0, Z0), new Vector3(-gate, 0, Z0)); Fence(k, new Vector3(gate, 0, Z0), new Vector3(X1, 0, Z0));
                Fence(k, new Vector3(X0, 0, Z0), new Vector3(X0, 0, Z1 - body.d)); Fence(k, new Vector3(X1, 0, Z0), new Vector3(X1, 0, Z1 - body.d));
                foreach (float gx in new[] { -gate, gate }) k.Box(Trim, new Vector3(gx - .35f, 0, Z0 - .35f), new Vector3(gx + .35f, 1.9f, Z0 + .35f));   // 교문 기둥
                return;
            }
            var r = new System.Random(b.seed);
            float W = b.w, D = b.d, gH = Rules.GroundH(b.kind), fH = Rules.FloorH(b.kind), top = Rules.Height(b);
            float x0 = -W / 2, x1 = W / 2, z0 = -D / 2, z1 = D / 2;
            if (b.kind == BldKind.School)
            {   // 가운데 현관 (한 층 더 높고 앞으로 나옴) + 국기 게양대 + 시계
                float ew = Mathf.Min(9, W * .28f), eh = top + 2.4f;
                k.Box(Trim, new Vector3(-ew / 2, 0, z0 - 1.6f), new Vector3(ew / 2, eh, z0 + .5f));
                k.Box(Accent, new Vector3(-ew / 2 - .1f, eh, z0 - 1.7f), new Vector3(ew / 2 + .1f, eh + .5f, z0 + .6f));
                k.Box(Dark, new Vector3(-1.6f, 0, z0 - 1.65f), new Vector3(1.6f, 3.0f, z0 - 1.55f));   // 큰 문
                k.Box(Accent, new Vector3(-2.6f, 3.3f, z0 - 3.2f), new Vector3(2.6f, 3.55f, z0 - 1.5f));   // 현관 차양
                for (int f = 1; f < b.floors + 1; f++) { float y = Rules.GroundH(b.kind) + Rules.FloorH(b.kind) * (f - 1) + .5f; if (y + 1.6f > eh) break; k.Box(Glass, new Vector3(-ew / 2 + .8f, y, z0 - 1.65f), new Vector3(ew / 2 - .8f, y + 1.8f, z0 - 1.6f)); }
                float px = x0 + 1.2f, pz = z0 - 1.6f;
                k.Box(Trim, new Vector3(px - .08f, 0, pz - .08f), new Vector3(px + .08f, 8.5f, pz + .08f));
                k.Box(Accent, new Vector3(px + .08f, 7.1f, pz - .03f), new Vector3(px + 2.1f, 8.3f, pz + .03f));
                float cy = top + 1.0f, cz = z0 - 1.6f;   // 시계: 현관 꼭대기
                k.Box(Trim, new Vector3(-.9f, cy - .8f, cz - .12f), new Vector3(.9f, cy + .9f, cz));
                k.Box(Dark, new Vector3(-.06f, cy, cz - .16f), new Vector3(.06f, cy + .7f, cz - .12f));
                k.Box(Dark, new Vector3(-.06f, cy, cz - .16f), new Vector3(.5f, cy + .12f, cz - .12f));
            }
            bool office = b.kind == BldKind.Office, shop = b.kind == BldKind.Shop, house = b.kind == BldKind.House;
            float bay = office ? 3.0f : 3.6f;
            var st = StyleOf(b);
            bool pitched = st.roof != RoofKind.Flat;
            float yS = st.setFloors > 0 ? top - fH * st.setFloors : top, si = st.setIn;   // 위층 후퇴: yS부터 si만큼 안으로

            // 벽 몸통: 땅~지붕 (후퇴하면 아래 몸통 + 안으로 들어간 위 몸통)
            k.Box(Wall, new Vector3(x0, 0, z0), new Vector3(x1, yS, z1), top: !pitched);
            if (st.setFloors > 0)
            {
                k.Box(Wall, new Vector3(x0 + si, yS, z0 + si), new Vector3(x1 - si, top, z1 - si));
                k.Quad(Roof, new Vector3(x0 + .3f, yS + .02f, z0 + .3f), new Vector3(x0 + .3f, yS + .02f, z1 - .3f), new Vector3(x1 - .3f, yS + .02f, z1 - .3f), new Vector3(x1 - .3f, yS + .02f, z0 + .3f));
                Parapet(k, x0, x1, z0, z1, yS, .55f);   // 옥상 테라스 난간
            }
            // 참고 그림(작은 섬 마을)처럼: 집은 돌 받침 위에, 창 옆 덧창 (유럽·파스텔 테마)
            shutters = house && Gable;
            if (house) k.Box(Trim, new Vector3(x0 - .18f, 0, z0 - .18f), new Vector3(x1 + .18f, .45f, z1 + .18f));
            // 층 사이 띠 (돌출)
            for (int f = 1; f < b.floors; f++)
            {
                float y = gH + fH * (f - 1), ii = y > yS + .01f ? si : 0;
                k.Box(Trim, new Vector3(x0 + ii - .12f, y - .12f, z0 + ii - .12f), new Vector3(x1 - ii + .12f, y + .08f, z1 - ii + .12f));
            }
            // 네 면의 창문 (후퇴한 위층은 안쪽 면에 따로)
            int fs = b.floors - st.setFloors;
            Side(k, b, r, new Vector3(x0, 0, z0), Vector3.right, W, true, bay, 0, fs, st);     // 앞
            Side(k, b, r, new Vector3(x1, 0, z1), Vector3.left, W, false, bay, 0, fs, st);     // 뒤
            Side(k, b, r, new Vector3(x1, 0, z0), Vector3.forward, D, false, bay, 0, fs, st);  // 오른쪽
            Side(k, b, r, new Vector3(x0, 0, z1), Vector3.back, D, false, bay, 0, fs, st);     // 왼쪽
            if (st.setFloors > 0)
            {
                Side(k, b, r, new Vector3(x0 + si, 0, z0 + si), Vector3.right, W - 2 * si, false, bay, fs, b.floors, st);
                Side(k, b, r, new Vector3(x1 - si, 0, z1 - si), Vector3.left, W - 2 * si, false, bay, fs, b.floors, st);
                Side(k, b, r, new Vector3(x1 - si, 0, z0 + si), Vector3.forward, D - 2 * si, false, bay, fs, b.floors, st);
                Side(k, b, r, new Vector3(x0 + si, 0, z1 - si), Vector3.back, D - 2 * si, false, bay, fs, b.floors, st);
            }
            if (st.bayWin) BayWindow(k, b, W, x0, z0, gH, fH, top, pitched);
            if (st.tower) Tower(k, b, st, x0, x1, z0, gH, fH, top, true);

            // 지붕
            float rx0 = x0 + (st.setFloors > 0 ? si : 0), rx1 = x1 - (st.setFloors > 0 ? si : 0), rz0 = z0 + (st.setFloors > 0 ? si : 0), rz1 = z1 - (st.setFloors > 0 ? si : 0);
            if (pitched)
            {
                PitchRoof(k, st.roof, x0, x1, z0, z1, top, true);
                // 굴뚝: 이어진 집마다 하나씩 (앞박공은 하나)
                int units = st.roof == RoofKind.Front ? 1 : Mathf.Max(1, Mathf.RoundToInt(W / 7.5f));
                float rh = RoofRise(st.roof, W, D);
                for (int u = 0; u < units; u++)
                {
                    float cx = st.roof == RoofKind.Front ? W * .22f : x0 + W * (u + .5f) / units + (float)(r.NextDouble() - .5) * 1.5f;
                    if (st.roof == RoofKind.Hip) cx = Mathf.Clamp(cx, x0 + D * .5f, x1 - D * .5f);
                    k.Box(Wall, new Vector3(cx - .45f, top + rh * .4f, 1.2f), new Vector3(cx + .45f, top + rh + .9f, 2.1f));
                }
                // 지붕창 (옆박공 지붕만)
                if (st.roof == RoofKind.Side && W > 10) for (int u = 0; u < units; u++)
                    {
                        float cx = x0 + W * (u + .5f) / units - 1.2f;
                        float zz = z0 - .4f + (D / 2 + .4f) * .45f, yy = top + rh * .45f;
                        k.Box(Wall, new Vector3(cx - .9f, yy - .9f, zz - .2f), new Vector3(cx + .9f, yy + .9f, zz + 1.4f));
                        k.Quad(Glass, new Vector3(cx - .6f, yy - .7f, zz - .22f), new Vector3(cx - .6f, yy + .5f, zz - .22f), new Vector3(cx + .6f, yy + .5f, zz - .22f), new Vector3(cx + .6f, yy - .7f, zz - .22f));
                    }
                if (st.roof == RoofKind.Front)
                {   // 앞 박공 삼각형에 둥근 다락 창
                    float yy = top + rh * .38f;
                    k.Box(Trim, new Vector3(-.85f, yy - .85f, z0 - .1f), new Vector3(.85f, yy + .85f, z0 + .02f));
                    k.Quad(Glass, new Vector3(-.6f, yy - .6f, z0 - .12f), new Vector3(-.6f, yy + .6f, z0 - .12f), new Vector3(.6f, yy + .6f, z0 - .12f), new Vector3(.6f, yy - .6f, z0 - .12f));
                }
            }
            else
            {   // 평지붕: 난간 + 옥상 설비
                if (st.cornice) k.Box(Trim, new Vector3(rx0 - .32f, top - .45f, rz0 - .32f), new Vector3(rx1 + .32f, top - .05f, rz1 + .32f));
                Parapet(k, rx0, rx1, rz0, rz1, top, st.parapet);
                k.Quad(Roof, new Vector3(rx0 + .3f, top + .02f, rz0 + .3f), new Vector3(rx0 + .3f, top + .02f, rz1 - .3f), new Vector3(rx1 - .3f, top + .02f, rz1 - .3f), new Vector3(rx1 - .3f, top + .02f, rz0 + .3f));
                float RW = rx1 - rx0, RD = rz1 - rz0;
                int units = Mathf.Clamp(Mathf.RoundToInt(RW * RD / 90f), 1, 8);
                for (int u = 0; u < units; u++)
                {
                    float cx = Mathf.Lerp(rx0 + 2, rx1 - 2, (float)r.NextDouble()), cz = Mathf.Lerp(rz0 + 2, rz1 - 2, (float)r.NextDouble());
                    float s = 1 + (float)r.NextDouble() * 1.4f;
                    k.Box(Roof, new Vector3(cx - s, top, cz - s * .7f), new Vector3(cx + s, top + 1 + (float)r.NextDouble(), cz + s * .7f));
                }
                if (Theme == 1 && house)
                {   // 빌라 옥상 물탱크 + 계단실
                    k.Box(Trim, new Vector3(rx1 - 3.4f, top, rz1 - 3.2f), new Vector3(rx1 - 1f, top + 2.6f, rz1 - .6f));
                    k.Box(Accent, new Vector3(rx0 + 1.2f, top + .2f, rz1 - 2.6f), new Vector3(rx0 + 2.8f, top + 1.8f, rz1 - 1f));
                }
                if (office && b.floors >= 6) k.Box(Trim, new Vector3(rx0 + RW * .3f, top, rz0 + RD * .3f), new Vector3(rx1 - RW * .3f, top + 3.2f, rz1 - RD * .3f));
            }
            if (Theme == 1 && b.floors >= 2 && !office && !pitched)
                for (int f = 1; f < fs; f++)
                {   // 앞 발코니 띠
                    float y = Rules.GroundH(b.kind) + Rules.FloorH(b.kind) * (f - 1);
                    k.Box(Trim, new Vector3(x0 + .6f, y, z0 - .55f), new Vector3(x1 - .6f, y + 1.05f, z0));
                }
        }

        // ---- 부품 조합 (2026-12-19): 같은 색·같은 창 규칙 위에 지붕 모양·위층 후퇴·발코니·돌출창·모퉁이 탑을 씨앗으로 골라 붙임.
        // "가까이서 보면 다르고 멀리서 보면 한 동네": 색 씨앗(b.seed)과 다른 씨앗(b.seed ^ 0x9e37)을 써서 지금 색은 그대로.
        public enum RoofKind { Side, Front, Hip, Flat }
        public struct Style { public RoofKind roof; public int setFloors; public float setIn, parapet; public bool balcony, bayWin, tower, towerLeft, cornice; }
        /// <summary>주소 &parts=0 이면 예전 모양 (비교용).</summary>
        public static bool Parts = true;

        public static Style StyleOf(Bld b)
        {
            bool house = b.kind == BldKind.House, shop = b.kind == BldKind.Shop, office = b.kind == BldKind.Office;
            var st = new Style { roof = house && b.d <= 16 && Gable ? RoofKind.Side : RoofKind.Flat, parapet = .7f };
            if (!Parts || !(house || shop || office)) return st;
            var r = new System.Random(b.seed ^ 0x9e37);
            double R() => r.NextDouble();
            double a = R(), c = R(), d = R(), e = R(), f = R(), g = R(), h = R();   // 항상 같은 수만큼 뽑음 (한 부품 규칙을 바꿔도 다른 부품이 안 바뀌게)
            if (Gable && b.d <= 16 && b.floors <= 4)
            {
                // 모임지붕은 한 채짜리 집(폭 18m 이하)만: 길게 이은 줄집에 씌우면 창고처럼 보임 (2026-12-19)
                if (house) st.roof = b.w <= 12.5f && a < .4 ? RoofKind.Front : b.w >= b.d * .9f && b.w <= 18 && a > .75 ? RoofKind.Hip : RoofKind.Side;
                else if (shop && b.floors <= 3 && b.w <= 16) st.roof = b.w <= 12.5f && a < .35 ? RoofKind.Front : b.w >= b.d * .9f && a > .8 ? RoofKind.Hip : RoofKind.Flat;
            }
            bool flat = st.roof == RoofKind.Flat;
            if (flat && (office ? b.floors >= 7 : b.floors >= 4) && c < (office ? .6 : .35))
            {
                st.setFloors = office ? (b.floors >= 12 ? 3 : 2) : 1;
                st.setIn = Mathf.Min(office ? 2.4f : 1.8f, Mathf.Min(b.w, b.d) * .15f);
            }
            st.balcony = !office && Theme != 1 && b.floors >= 2 && d < .45;
            st.bayWin = house && b.floors >= 2 && b.w >= 7 && e < .35;
            st.tower = !house && b.w >= 18 && st.setFloors == 0 && b.floors >= 2 && f < .4;
            st.towerLeft = g < .5;
            st.balcony &= !st.tower; st.bayWin &= st.setFloors == 0;
            st.cornice = flat && !office && h < .5;
            st.parapet = flat && h > .75 ? 1.1f : .7f;
            return st;
        }

        public static float RoofRise(RoofKind k, float W, float D) => k == RoofKind.Front ? Mathf.Min(W * .42f, 5.5f) : Mathf.Min(D * .42f, 5.5f);

        /// <summary>경사 지붕: 옆박공(용마루 가로), 앞박공(용마루 깊이, 삼각형이 도로 쪽), 모임(네 면 경사). detail이면 처마 흰 띠.</summary>
        static void PitchRoof(MeshKit k, RoofKind kind, float x0, float x1, float z0, float z1, float top, bool detail)
        {
            float W = x1 - x0, D = z1 - z0, ov = .4f, rh = RoofRise(kind, W, D);
            var a0 = new Vector3(x0 - ov, top, z0 - ov); var a1 = new Vector3(x1 + ov, top, z0 - ov);
            var b0 = new Vector3(x0 - ov, top, z1 + ov); var b1 = new Vector3(x1 + ov, top, z1 + ov);
            float zc = (z0 + z1) / 2, xc = (x0 + x1) / 2;
            if (kind == RoofKind.Front)
            {
                var f0 = new Vector3(xc, top + rh, z0 - ov); var f1 = new Vector3(xc, top + rh, z1 + ov);
                k.Quad(Roof, a0, b0, f1, f0); k.Quad(Roof, b1, a1, f0, f1);
                if (detail) { k.Box(Trim, a0 + new Vector3(-.05f, -.18f, 0), b0 + new Vector3(.12f, .02f, 0)); k.Box(Trim, a1 + new Vector3(-.12f, -.18f, 0), b1 + new Vector3(.05f, .02f, 0)); }
                k.Tri(Wall, new Vector3(x1, top, z0), new Vector3(x0, top, z0), new Vector3(xc, top + rh - .3f, z0));
                k.Tri(Wall, new Vector3(x0, top, z1), new Vector3(x1, top, z1), new Vector3(xc, top + rh - .3f, z1));
                return;
            }
            float ins = kind == RoofKind.Hip ? Mathf.Min(D / 2 + ov, W / 2 + ov) : 0;
            var r0 = new Vector3(x0 - ov + ins, top + rh, zc); var r1 = new Vector3(x1 + ov - ins, top + rh, zc);
            k.Quad(Roof, a0, r0, r1, a1); k.Quad(Roof, b1, r1, r0, b0);
            if (detail)
            {   // 처마 끝 흰 띠 (지붕 가장자리가 또렷하게)
                k.Box(Trim, a0 + new Vector3(0, -.18f, -.05f), a1 + new Vector3(0, .02f, .12f));
                k.Box(Trim, b0 + new Vector3(0, -.18f, -.12f), b1 + new Vector3(0, .02f, .05f));
            }
            if (kind == RoofKind.Hip) { k.Tri(Roof, a0, b0, r0); k.Tri(Roof, b1, a1, r1); }
            else
            {
                k.Tri(Wall, new Vector3(x0, top, z0), new Vector3(x0, top, z1), new Vector3(x0, top + rh - .3f, zc));
                k.Tri(Wall, new Vector3(x1, top, z1), new Vector3(x1, top, z0), new Vector3(x1, top + rh - .3f, zc));
            }
        }

        static void Parapet(MeshKit k, float x0, float x1, float z0, float z1, float y, float h)
        {
            k.Box(Trim, new Vector3(x0 - .05f, y, z0 - .05f), new Vector3(x1 + .05f, y + h, z0 + .3f));
            k.Box(Trim, new Vector3(x0 - .05f, y, z1 - .3f), new Vector3(x1 + .05f, y + h, z1 + .05f));
            k.Box(Trim, new Vector3(x0 - .05f, y, z0), new Vector3(x0 + .3f, y + h, z1));
            k.Box(Trim, new Vector3(x1 - .3f, y, z0), new Vector3(x1 + .05f, y + h, z1));
        }

        /// <summary>앞 가운데(문 위) 돌출창: 2층부터 꼭대기 층까지 벽에서 .75m 나온 상자 + 층마다 창.</summary>
        static void BayWindow(MeshKit k, Bld b, float W, float x0, float z0, float gH, float fH, float top, bool pitched)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(W / 3.6f)); float bw = W / n, xa = x0 + bw * (n / 2), xb = xa + bw;
            float y1 = top - (pitched ? .25f : .6f), zf = z0 - .75f;
            k.Box(Wall, new Vector3(xa - .15f, gH - .05f, zf), new Vector3(xb + .15f, y1, z0), true, true);
            k.Box(Trim, new Vector3(xa - .3f, gH - .3f, zf - .15f), new Vector3(xb + .3f, gH, z0), true, true);   // 받침
            k.Box(Trim, new Vector3(xa - .3f, y1, zf - .15f), new Vector3(xb + .3f, y1 + .25f, z0));               // 덮개
            var a = new Vector3(xa, 0, zf);
            for (int f = 1; f < b.floors; f++)
            {
                float y = gH + fH * (f - 1);
                Window(k, a, Vector3.right, Vector3.back, bw, y + .55f, y + fH - .45f, false, .03f);
            }
        }

        /// <summary>넓은 가게·사무실 앞 모퉁이 탑: 한 층 더 높고 벽보다 조금 나옴. 경사 테마는 뾰족 지붕, 아니면 테두리 모자.</summary>
        static void Tower(MeshKit k, Bld b, Style st, float x0, float x1, float z0, float gH, float fH, float top, bool detail)
        {
            float tw = Mathf.Min(5f, (x1 - x0) * .24f), o = .35f;
            float ta = st.towerLeft ? x0 - o : x1 - tw, tb = st.towerLeft ? x0 + tw : x1 + o, tz0 = z0 - o, tz1 = z0 + tw, tt = top + fH * .9f;
            k.Box(Wall, new Vector3(ta, 0, tz0), new Vector3(tb, tt, tz1), !Gable);
            if (Gable)
            {   // 뾰족 지붕
                float ov = .3f; var c = new Vector3((ta + tb) / 2, tt + tw * .75f, (tz0 + tz1) / 2);
                var p0 = new Vector3(ta - ov, tt, tz0 - ov); var p1 = new Vector3(tb + ov, tt, tz0 - ov); var p2 = new Vector3(tb + ov, tt, tz1 + ov); var p3 = new Vector3(ta - ov, tt, tz1 + ov);
                k.Tri(Roof, p1, p0, c); k.Tri(Roof, p2, p1, c); k.Tri(Roof, p3, p2, c); k.Tri(Roof, p0, p3, c);
            }
            else
            {
                k.Box(Trim, new Vector3(ta - .2f, tt - .1f, tz0 - .2f), new Vector3(tb + .2f, tt + .5f, tz1 + .2f));
                k.Quad(Roof, new Vector3(ta, tt + .52f, tz0), new Vector3(ta, tt + .52f, tz1), new Vector3(tb, tt + .52f, tz1), new Vector3(tb, tt + .52f, tz0));
            }
            if (!detail) return;
            k.Box(Trim, new Vector3(ta - .12f, top - .15f, tz0 - .12f), new Vector3(tb + .12f, top + .1f, tz1 + .12f));   // 몸통 높이 띠
            bool office = b.kind == BldKind.Office; float w = tb - ta;
            var front = new Vector3(ta, 0, tz0); var side = st.towerLeft ? new Vector3(ta, 0, tz1) : new Vector3(tb, 0, tz0);
            var sdir = st.towerLeft ? Vector3.back : Vector3.forward; var sout = st.towerLeft ? Vector3.left : Vector3.right;
            for (int f = 0; f <= b.floors; f++)
            {   // 층마다 앞·옆 창 (꼭대기 탑 층 포함)
                float y0 = f == 0 ? .9f : gH + fH * (f - 1) + .5f, y1 = f == 0 ? gH - .7f : gH + fH * f - .5f;
                Window(k, front, Vector3.right, Vector3.back, w, y0, y1, office, .03f);
                Window(k, side, sdir, sout, tz1 - tz0, y0, y1, office, .03f);
            }
        }

        /// <summary>공원 큰 틀: 잔디 판 + 가운데 둥근 분수 + 가로등·벤치 (길·생울타리·꽃은 ParkLot, 나무는 진짜 나무를 CityView가 심음).</summary>
        public const float ParkH = .3f;
        static void FillPark(MeshKit k, Bld b, bool near)
        {
            float W = b.w, D = b.d, x0 = -W / 2, x1 = W / 2, z0 = -D / 2, z1 = D / 2, h = ParkH;
            k.Box(Wall, new Vector3(x0, 0, z0), new Vector3(x1, h, z1));
            if (!near) return;
            ParkShape(b, out float ra, out float rb, out float pw);
            float f = Mathf.Clamp(Mathf.Min(ra, rb) * .45f, 1.6f, 4f);
            if (Mathf.Min(W, D) > 14)
            {   // 분수: 팔각 돌 테 + 물 + 가운데 기둥 두 단
                Prism(k, Trim, Vector3.zero, f, h, h + .55f, 16); k.Disc(Accent, Vector3.zero, f - .35f, h + .5f, 16);
                Prism(k, Trim, Vector3.zero, .55f, h, h + 1.1f, 8); Prism(k, Trim, Vector3.zero, .9f, h + 1.1f, h + 1.25f, 8);
                Prism(k, Trim, Vector3.zero, .25f, h + 1.25f, h + 1.9f, 8); k.Disc(Accent, Vector3.zero, .8f, h + 1.26f, 8);
            }
            // 가로등: 둘레 길을 따라, 벤치: 둘레 길 바깥쪽에 길 방향으로
            int lamps = Mathf.Clamp(Mathf.RoundToInt((ra + rb) / 5), 4, 10);
            for (int i = 0; i < lamps; i++)
            {
                float a = (i + .5f) * Mathf.PI * 2 / lamps; var p = new Vector3(Mathf.Cos(a) * (ra + pw / 2 + .6f), 0, Mathf.Sin(a) * (rb + pw / 2 + .6f));
                k.Box(Dark, p + new Vector3(-.07f, h, -.07f), p + new Vector3(.07f, h + 3.2f, .07f));
                k.Box(Trim, p + new Vector3(-.22f, h + 3.2f, -.22f), p + new Vector3(.22f, h + 3.55f, .22f));
                float a2 = a + Mathf.PI / lamps; var q = new Vector3(Mathf.Cos(a2) * (ra - pw / 2 - .7f), 0, Mathf.Sin(a2) * (rb - pw / 2 - .7f));
                var tg = new Vector3(-Mathf.Sin(a2) * ra, 0, Mathf.Cos(a2) * rb).normalized; var nm = new Vector3(tg.z, 0, -tg.x);
                k.OBox(Dark, q + Vector3.up * h, tg, nm, .8f, .22f, .42f);
                k.OBox(Dark, q + Vector3.up * h - nm * .22f * Mathf.Sign(Vector3.Dot(nm, q)), tg, nm, .8f, .05f, .85f);
            }
        }

        /// <summary>공원 둘레 길 타원 반지름과 길 폭.</summary>
        public static void ParkShape(Bld b, out float ra, out float rb, out float pw)
        {
            pw = Mathf.Clamp(Mathf.Min(b.w, b.d) * .09f, 1.4f, 2.6f);
            ra = Mathf.Max(2.5f, b.w / 2 - 4.5f - pw); rb = Mathf.Max(2.5f, b.d / 2 - 4.5f - pw);
        }

        static void Prism(MeshKit k, int s, Vector3 c, float r, float y0, float y1, int seg)
        {
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                var p0 = c + new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r); var p1 = c + new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                k.Quad(s, p0 + Vector3.up * y0, p0 + Vector3.up * y1, p1 + Vector3.up * y1, p1 + Vector3.up * y0);
            }
            k.Disc(s, c, r, y1, seg);
        }

        /// <summary>공원 바닥 무늬: 타원 둘레 길 + 앞뒤 입구 길 + 생울타리(입구 비움) + 분수 둘레 꽃밭.</summary>
        static void ParkLot(MeshKit k, Bld b)
        {
            float W = b.w, D = b.d, x0 = -W / 2, x1 = W / 2, z0 = -D / 2, z1 = D / 2, y = ParkH + .02f;
            ParkShape(b, out float ra, out float rb, out float pw);
            const int Seg = 40;
            for (int i = 0; i < Seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / Seg, a1 = (i + 1) * Mathf.PI * 2 / Seg;
                Vector3 E(float a, float o) => new Vector3(Mathf.Cos(a) * (ra + o), y, Mathf.Sin(a) * (rb + o));
                k.Quad(LotPave, E(a0, -pw / 2), E(a0, pw / 2), E(a1, pw / 2), E(a1, -pw / 2));
            }
            // 입구 길: 앞(도로 쪽)·뒤 가운데, 넓으면 양옆도
            k.Quad(LotPave, new Vector3(-pw / 2, y + .004f, z0), new Vector3(-pw / 2, y + .004f, -rb), new Vector3(pw / 2, y + .004f, -rb), new Vector3(pw / 2, y + .004f, z0));
            k.Quad(LotPave, new Vector3(-pw / 2, y + .004f, rb), new Vector3(-pw / 2, y + .004f, z1), new Vector3(pw / 2, y + .004f, z1), new Vector3(pw / 2, y + .004f, rb));
            bool sides = W > 26;
            if (sides)
            {
                k.Quad(LotPave, new Vector3(x0, y + .004f, -pw / 2), new Vector3(x0, y + .004f, pw / 2), new Vector3(-ra, y + .004f, pw / 2), new Vector3(-ra, y + .004f, -pw / 2));
                k.Quad(LotPave, new Vector3(ra, y + .004f, -pw / 2), new Vector3(ra, y + .004f, pw / 2), new Vector3(x1, y + .004f, pw / 2), new Vector3(x1, y + .004f, -pw / 2));
            }
            // 분수에서 둘레 길까지 네 갈래 길
            float f = Mathf.Clamp(Mathf.Min(ra, rb) * .45f, 1.6f, 4f), q = pw * .4f;
            k.Quad(LotPave, new Vector3(-q, y + .006f, -rb), new Vector3(-q, y + .006f, rb), new Vector3(q, y + .006f, rb), new Vector3(q, y + .006f, -rb));
            k.Quad(LotPave, new Vector3(-ra, y + .006f, -q), new Vector3(-ra, y + .006f, q), new Vector3(ra, y + .006f, q), new Vector3(ra, y + .006f, -q));
            k.Disc(LotPave, Vector3.zero, f + 1.1f, y + .008f, 20);
            // 꽃밭: 분수 둘레 네 귀퉁이 (낮은 덩어리)
            float fr = f + 1.1f + 1.2f;
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI / 4 + i * Mathf.PI / 2; var c = new Vector3(Mathf.Cos(a) * fr * 1.1f, 0, Mathf.Sin(a) * fr * 1.1f);
                if (Mathf.Abs(c.x) > ra - pw || Mathf.Abs(c.z) > rb - pw) continue;
                k.Box(LotHedge, c + new Vector3(-1.1f, ParkH, -1.1f), c + new Vector3(1.1f, ParkH + .25f, 1.1f));
                k.Box(LotShrub, c + new Vector3(-.85f, ParkH + .25f, -.85f), c + new Vector3(.85f, ParkH + .5f, .85f));
            }
            // 생울타리: 둘레 (입구 길 자리 비움)
            const float t = .7f, hh = .9f; float g = pw / 2 + .6f;
            void Hedge(Vector3 a, Vector3 c) { if ((c - a).magnitude > .5f) k.Box(LotHedge, Vector3.Min(a, c) + Vector3.up * ParkH, Vector3.Max(a, c) + Vector3.up * (ParkH + hh)); }
            Hedge(new Vector3(x0, 0, z0), new Vector3(-g, 0, z0 + t)); Hedge(new Vector3(g, 0, z0), new Vector3(x1, 0, z0 + t));
            Hedge(new Vector3(x0, 0, z1 - t), new Vector3(-g, 0, z1)); Hedge(new Vector3(g, 0, z1 - t), new Vector3(x1, 0, z1));
            if (sides) { Hedge(new Vector3(x0, 0, z0 + t), new Vector3(x0 + t, 0, -g)); Hedge(new Vector3(x0, 0, g), new Vector3(x0 + t, 0, z1 - t)); Hedge(new Vector3(x1 - t, 0, z0 + t), new Vector3(x1, 0, -g)); Hedge(new Vector3(x1 - t, 0, g), new Vector3(x1, 0, z1 - t)); }
            else { Hedge(new Vector3(x0, 0, z0 + t), new Vector3(x0 + t, 0, z1 - t)); Hedge(new Vector3(x1 - t, 0, z0 + t), new Vector3(x1, 0, z1 - t)); }
        }

        /// <summary>공원 나무 자리 (로컬 x, z, 크기, 돌림): 길·분수를 피해 잔디에. 진짜 나무 모양으로 CityView가 그림.</summary>
        public static List<Vector4> ParkTrees(Bld b)
        {
            var r = new System.Random(b.seed ^ 0x7177); var res = new List<Vector4>();
            ParkShape(b, out float ra, out float rb, out float pw);
            float f = Mathf.Clamp(Mathf.Min(ra, rb) * .45f, 1.6f, 4f);
            int n = Mathf.Clamp(Mathf.RoundToInt(b.w * b.d / 70f), 3, 40);
            for (int tries = 0; res.Count < n && tries < n * 12; tries++)
            {
                float x = Mathf.Lerp(-b.w / 2 + 2.2f, b.w / 2 - 2.2f, (float)r.NextDouble()), z = Mathf.Lerp(-b.d / 2 + 2.2f, b.d / 2 - 2.2f, (float)r.NextDouble());
                float e = Mathf.Sqrt(x * x / (ra * ra) + z * z / (rb * rb)), m = (pw / 2 + 1.6f) / Mathf.Min(ra, rb);
                if (Mathf.Abs(e - 1) < m) continue;                                          // 둘레 길
                if (Mathf.Abs(x) < pw / 2 + 1.6f) continue;                                   // 앞뒤·가운데 길
                if (Mathf.Abs(z) < pw / 2 + 1.6f) continue;                                   // 가로 길
                if (x * x + z * z < (f + 4.5f) * (f + 4.5f)) continue;                        // 분수·꽃밭
                bool ok = true; foreach (var o in res) if ((new Vector2(o.x - x, o.y - z)).sqrMagnitude < 9) { ok = false; break; }
                if (!ok) continue;
                res.Add(new Vector4(x, z, .7f + (float)r.NextDouble() * .45f, (float)r.NextDouble() * 360));
            }
            return res;
        }

        /// <summary>학교 운동장: 흙 마당 + 흰 트랙 타원 두 줄 + 골대 둘 + 양옆 나무 줄.</summary>
        static void SchoolLot(MeshKit k, Bld b)
        {
            float bd = Rules.SchoolBodyD(b); if (bd >= b.d - .01f) return;
            float W = b.w, x0 = -W / 2 + .6f, x1 = W / 2 - .6f, z0 = -b.d / 2 + .6f, z1 = b.d / 2 - bd - 1.2f, y = .04f;
            k.Quad(LotPave, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0));
            float cx = 0, cz = (z0 + z1) / 2, ra = (x1 - x0) / 2 - 2.5f, rb = (z1 - z0) / 2 - 2f;
            if (ra < 4 || rb < 3) return;
            foreach (float o in new[] { 0f, 1.4f })
                for (int i = 0; i < 48; i++)
                {
                    float a0 = i * Mathf.PI * 2 / 48, a1 = (i + 1) * Mathf.PI * 2 / 48;
                    Vector3 E(float a, float d) => new Vector3(cx + Mathf.Cos(a) * (ra - o + d), y + .01f, cz + Mathf.Sin(a) * (rb - o + d));
                    k.Quad(LotShrub, E(a0, -.1f), E(a0, .1f), E(a1, .1f), E(a1, -.1f));
                }
            k.Quad(LotShrub, new Vector3(-.1f, y + .012f, cz - rb + 1.4f), new Vector3(-.1f, y + .012f, cz + rb - 1.4f), new Vector3(.1f, y + .012f, cz + rb - 1.4f), new Vector3(.1f, y + .012f, cz - rb + 1.4f));
            foreach (int sg in new[] { -1, 1 })
            {   // 골대 (흰 틀)
                float gx = cx + sg * (ra - 3.2f), gw = Mathf.Min(3.6f, rb * .6f);
                k.Box(LotShrub, new Vector3(gx - .08f, 0, cz - gw), new Vector3(gx + .08f, 2.1f, cz - gw + .16f));
                k.Box(LotShrub, new Vector3(gx - .08f, 0, cz + gw - .16f), new Vector3(gx + .08f, 2.1f, cz + gw));
                k.Box(LotShrub, new Vector3(gx - .08f, 2.0f, cz - gw), new Vector3(gx + .08f, 2.16f, cz + gw));
            }
        }

        /// <summary>한 면: 시작점 o에서 방향 dir로 길이 len. 바깥 = dir을 시계 방향으로 돌린 쪽.</summary>
        static void Side(MeshKit k, Bld b, System.Random r, Vector3 o, Vector3 dir, float len, bool front, float bay, int f0, int f1, Style st)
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
                if (f0 > 0) { }
                else if (shop && front)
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
                else Window(k, a, dir, outN, bw, office ? .3f : .95f, office ? gH - .4f : gH - .7f, office || Theme == 2 || b.kind == BldKind.School, e);
                // 위층
                bool balc = front && st.balcony && (n <= 2 || i % 2 == 0) && !(st.bayWin && i == door);
                for (int f = Mathf.Max(1, f0); f < f1; f++)
                {
                    float y = gH + fH * (f - 1);
                    bool wide = office || Theme == 2 || b.kind == BldKind.School;   // 모던·학교: 큰 유리
                    Window(k, a, dir, outN, bw, y + (wide ? .25f : .7f), y + fH - (wide ? .25f : .55f), wide, e);
                    if (balc) Balcony(k, a, dir, outN, bw, y);
                }
            }
        }

        /// <summary>발코니: 바닥판 + 앞 난간대 + 양옆 난간대 + 기둥 셋 (벽에서 .95m).</summary>
        static void Balcony(MeshKit k, Vector3 a, Vector3 dir, Vector3 outN, float bw, float y)
        {
            Vector3 P(float u, float o, float h) => a + dir * u + outN * o + Vector3.up * h;
            void B(int s, Vector3 p, Vector3 q) => k.Box(s, Vector3.Min(p, q), Vector3.Max(p, q), true, true);
            float u0 = bw * .1f, u1 = bw * .9f, d = .95f;
            B(Trim, P(u0, 0, y - .06f), P(u1, d, y + .14f));
            B(Trim, P(u0, d - .08f, y + .95f), P(u1, d, y + 1.03f));
            B(Trim, P(u0, 0, y + .95f), P(u0 + .08f, d, y + 1.03f)); B(Trim, P(u1 - .08f, 0, y + .95f), P(u1, d, y + 1.03f));
            for (int j = 0; j < 3; j++) { float u = Mathf.Lerp(u0 + .04f, u1 - .04f, j / 2f); B(Dark, P(u - .04f, d - .07f, y + .14f), P(u + .04f, d - .01f, y + .95f)); }
            B(Dark, P(u0, d - .05f, y + .5f), P(u1, d - .02f, y + .55f));   // 가운데 가로살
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
