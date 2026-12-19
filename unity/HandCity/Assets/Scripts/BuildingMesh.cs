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
                else Window(k, a, dir, outN, bw, office ? .3f : .95f, office ? gH - .4f : gH - .7f, office || Theme == 2 || b.kind == BldKind.School, e);
                // 위층
                for (int f = 1; f < b.floors; f++)
                {
                    float y = gH + fH * (f - 1);
                    bool wide = office || Theme == 2 || b.kind == BldKind.School;   // 모던·학교: 큰 유리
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
