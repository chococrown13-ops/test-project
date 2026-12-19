#if UNITY_EDITOR
// 규칙 시험: 모양 계산, 겹침, 도로 붙이기, 저장 왕복. 로그에 HCTEST PASS/FAIL.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HandCity.EditorTools
{
    public static class SelfTest
    {
        static int fails;
        static void Check(bool ok, string what) { if (!ok) fails++; Debug.Log((ok ? "ok   " : "FAIL ") + what); }

        /// <summary>교차로 모양 그림용: 도로 조각·교차로 삼각형을 hc_dump.txt로 (sub x0 z0 x1 z1 x2 z2). 주소 DUMP=Y|bend.</summary>
        public static void Dump()
        {
            var roads = new List<Road>();
            if (System.Environment.GetEnvironmentVariable("DUMP") == "bend")
            {   // 이어 그려 합친 굽은 거리 (2026-12-19 사용자 사진: 곡선이 깨짐)
                var w = new World(); var o = Rd(1, RoadKind.Street, 0, 80, 0, 0); w.Roads.Add(o);
                var nr = Rd(2, RoadKind.Street, 0, 0, 80, 0); w.Roads.Add(nr); w.JoinEnds(nr, null); roads.AddRange(w.Roads);
                var sbp = new System.Text.StringBuilder(); foreach (var q in roads[0].pts) sbp.AppendLine($"{q.x:0.00} {q.z:0.00}"); System.IO.File.WriteAllText("hc_pts.txt", sbp.ToString());
            }
            else
            {
            // 사용자 사진 (2026-12-19): 대로 끝(왼쪽 위로) + 거리 둘 (왼쪽 아래, 오른쪽)
            roads.Add(Rd(1, RoadKind.Avenue, -45, 78, 0, 0));
            roads.Add(Rd(2, RoadKind.Street, -40, -80, 0, 0));
            roads.Add(Rd(3, RoadKind.Street, 0, 0, 90, 10));
            }
            var js = Junctions.Find(roads);
            var sb = new System.Text.StringBuilder();
            void Add(Mesh m)
            {
                var v = m.vertices;
                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    var t = m.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3) sb.AppendLine($"{sub} {v[t[i]].x:0.00} {v[t[i]].z:0.00} {v[t[i + 1]].x:0.00} {v[t[i + 1]].z:0.00} {v[t[i + 2]].x:0.00} {v[t[i + 2]].z:0.00} {Mathf.Max(v[t[i]].y, v[t[i + 1]].y, v[t[i + 2]].y):0.00}");
                }
            }
            foreach (var r in roads) Add(CityView.CutRoadMesh(r, 0, js, roads));
            Add(CityView.JunctionMesh(js));
            System.IO.File.WriteAllText("hc_dump.txt", sb.ToString());
            foreach (var j in js) foreach (var a in j.Arms) Debug.Log($"DUMP arm {a.road.id} cut {a.cut:0.0} dir {a.dir}");
            EditorApplication.Exit(0);
        }

        public static void Run()
        {
            fails = 0;
            GeoTests(); WorldTests(); SaveTests(); PlaceTests(); ReviewTests(); JunctionTests(); RoadLookTests(); ScaleTests(); TuckTests(); RoadLabTests(); BldPlaceTests();
            Debug.Log(fails == 0 ? "HCTEST PASS" : $"HCTEST FAIL {fails}");
            if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 1);
        }

        static void GeoTests()
        {
            var l = new Vector2(3, -2); var c = new Vector2(10, 5);
            foreach (float yaw in new[] { 0f, 37f, -120f })
            {
                var back = Geo.ToLocal(Geo.FromLocal(l, c, yaw), c, yaw);
                Check((back - l).magnitude < 1e-3f, $"geo: local round trip yaw {yaw}");
            }
            // 앞(-z)이 yaw 방향의 반대: yaw 0이면 앞면 가운데가 (cx, cz - d/2)
            Check((Geo.FromLocal(new Vector2(0, -5), Vector2.zero, 0) - new Vector2(0, -5)).magnitude < 1e-3f, "geo: yaw 0 front is -z");
            Check((Geo.FromLocal(new Vector2(0, 1), Vector2.zero, 90) - new Vector2(1, 0)).magnitude < 1e-3f, "geo: yaw 90 turns +z to +x");
            var raw = new List<Vector3>(); for (int i = 0; i <= 50; i++) raw.Add(new Vector3(i * 2, 0, Mathf.Sin(i * .3f) * 3 + (i % 2) * .4f));
            var sm = Geo.SmoothStroke(raw);
            Check((sm[0] - raw[0]).magnitude < .01f && (sm[^1] - raw[^1]).magnitude < .01f, "geo: smoothing keeps ends");
            bool even = true; for (int i = 1; i < sm.Count - 1; i++) if (Mathf.Abs(Vector3.Distance(sm[i - 1], sm[i]) - 2) > .05f) even = false;
            Check(even, "geo: resampled every 2m");
            Check(Geo.BoxesOverlap(Vector2.zero, 0, 10, 10, new Vector2(9, 0), 45, 10, 10), "geo: rotated boxes overlap");
            Check(!Geo.BoxesOverlap(Vector2.zero, 0, 10, 10, new Vector2(12, 0), 45, 6, 6), "geo: apart boxes do not overlap");
            Check(Geo.BoxDist(new Vector2(0, 0), Vector2.zero, 30, 10, 10) == 0 && Mathf.Abs(Geo.BoxDist(new Vector2(8, 0), Vector2.zero, 0, 10, 10) - 3) < 1e-3f, "geo: box distance");
            var line = new List<Vector3> { new(-50, 0, 0), new(50, 0, 0) };
            Check(Geo.LineHitsBox(line, 4, new Vector2(0, 6), 0, 10, 6), "geo: road edge touches box");
            Check(!Geo.LineHitsBox(line, 4, new Vector2(0, 10), 0, 10, 6), "geo: road misses box");
        }

        static World Flat()
        {
            var w = new World(); // 모두 풀밭
            return w;
        }

        static void WorldTests()
        {
            var w = Flat();
            var road = new Road { id = w.NextId++, kind = RoadKind.Street, pts = Geo.Resample(new List<Vector3> { new(-100, 0, 0), new(100, 0, 0) }, 2) };
            w.Roads.Add(road);
            var near = new Bld { id = 50, kind = BldKind.House, c = new Vector2(0, Rules.RoadOuter(RoadKind.Street) + 6), yaw = 0, w = 10, d = 10, floors = 2 };
            Check(w.CheckBld(near) == null, "world: house beside road is allowed");
            Check(w.Connected(near), "world: house facing road is connected");
            var onRoad = new Bld { kind = BldKind.House, c = new Vector2(0, 2), w = 10, d = 10, floors = 2 };
            Check(w.CheckBld(onRoad) == "도로와 겹쳐요", "world: house on road is refused");
            var far = new Bld { kind = BldKind.House, c = new Vector2(0, 80), w = 10, d = 10, floors = 2 };
            Check(!w.Connected(far), "world: far house is not connected");
            w.Blds.Add(near);
            var overlap = new Bld { kind = BldKind.Shop, c = near.c + new Vector2(6, 4), yaw = 20, w = 10, d = 10, floors = 1 };
            Check(w.CheckBld(overlap) == "다른 건물과 겹쳐요", "world: overlapping building refused");
            Check(w.CheckBld(near, near.id) == null, "world: editing a building ignores itself");
            Check(w.Residents == Rules.Residents(near) && w.Residents > 0, "world: residents only from connected");
            w.Blds.Add(far); Check(w.Residents == Rules.Residents(near), "world: unconnected adds nobody");
            var wet = Flat(); for (int i = 0; i < wet.Paint.Length; i++) wet.Paint[i] = (byte)Ground.Water;
            Check(wet.CheckBld(new Bld { c = Vector2.zero, w = 10, d = 10 }) != null, "world: no building on water");
            Check(wet.CheckRoad(Geo.Resample(new List<Vector3> { new(-20, 0, 0), new(20, 0, 0) }, 2), RoadKind.Street) != null, "world: no road on water");
            // 끝 붙이기
            var p = new Vector3(3, 0, 7); Check(w.SnapEnd(ref p, 10) && Mathf.Abs(p.z) < .01f, "world: road end snaps onto road");
            var e = new Vector3(103, 0, 4); Check(w.SnapEnd(ref e, 10) && (e - new Vector3(100, 0, 0)).magnitude < .01f, "world: road end snaps to road end");
            var q = new Vector3(0, 0, 40); Check(!w.SnapEnd(ref q, 10), "world: far point does not snap");
            // 한 달: 세금 - 유지비
            long m0 = w.Money; int net = w.EndMonth(); Check(w.Money == m0 + net && net == w.MonthTax() - w.MonthUpkeep(), "world: month settles");
            Demands();
        }

        /// <summary>수요 (2026-12-19): 한 종류만 지으면 돈이 안 되고, 섞어 지으면 됨. 막대는 모자란 쪽을 가리킴.</summary>
        static void Demands()
        {
            int Tax(Demand d) => d.Pop * 14 + (d.ShopFilled + d.OfficeFilled) * 18;
            var none = Demand.Of(0, 0, 0);
            Check(none.R > 0 && none.Pop == 0, $"demand: empty town wants homes first (R {none.R:0.00})");
            var offices = Demand.Of(0, 0, 3000);
            Check(offices.OfficeFilled == 0 && Tax(offices) == 0 && offices.R > .9f, $"demand: offices alone earn nothing and call for homes (tax {Tax(offices)})");
            var houses = Demand.Of(3000, 0, 0);
            Check(houses.Pop == Demand.Base && houses.R < -.9f && houses.O > .8f && houses.C > .8f, $"demand: houses alone stay mostly empty ({houses.Pop}/{houses.Homes}) and call for shops and offices");
            var shops = Demand.Of(0, 3000, 0);
            Check(Tax(shops) == 0, "demand: shops alone earn nothing");
            // 같은 돈(일자리·주민 칸 합 3000)이면 섞은 쪽이 한 종류보다 훨씬 많이 냄
            var mix = Demand.Of(1800, 220, 980);
            int best1 = Mathf.Max(Tax(houses), Mathf.Max(Tax(offices), Tax(shops)));
            Check(Tax(mix) > best1 * 10 && Mathf.Abs(mix.R) < .35f && Mathf.Abs(mix.C) < .35f && Mathf.Abs(mix.O) < .35f,
                $"demand: a balanced mix pays far more than one kind ({Tax(mix)} vs {best1}) and bars sit near zero (R {mix.R:0.00} C {mix.C:0.00} O {mix.O:0.00})");
            // 넘치게 지은 쪽은 음수, 모자란 쪽은 양수
            var manyShops = Demand.Of(1800, 900, 980);
            Check(manyShops.C < -.5f && manyShops.ShopFilled < manyShops.ShopJobs, $"demand: too many shops shows negative commerce (C {manyShops.C:0.00}, filled {manyShops.ShopFilled}/{manyShops.ShopJobs})");
            Check(Demand.Of(1800, 220, 300).O > .3f, "demand: few offices shows office demand");
            // 세상에서: 도로에 닿은 건물만 셈, 세금은 사는 사람·채운 일자리만
            var w = new World(); w.Roads.Add(Rd(900, RoadKind.Street, -200, 0, 200, 0));
            for (int i = 0; i < 6; i++) w.Blds.Add(new Bld { id = 900 + i, kind = BldKind.Office, c = new Vector2(-150 + i * 40, 12), w = 30, d = 16, floors = 10 });
            Check(w.Jobs > 500 && w.MonthTax() == 0, $"demand: office-only town pays no tax ({w.Jobs} jobs)");
            Services();
        }

        /// <summary>공원·학교 (2026-12-19): 가까운 집 주민만 세금을 더 냄, 겹쳐 지어도 한 번, 혼자서는 돈이 안 됨.</summary>
        static void Services()
        {
            World Town()
            {
                var w = new World(); w.Roads.Add(Rd(950, RoadKind.Street, -300, 0, 300, 0));
                for (int i = 0; i < 8; i++) w.Blds.Add(new Bld { id = 950 + i, kind = BldKind.House, c = new Vector2(-140 + i * 20, 12), w = 16, d = 10, floors = 3 });
                for (int i = 0; i < 2; i++) w.Blds.Add(new Bld { id = 970 + i, kind = BldKind.Office, c = new Vector2(150 + i * 40, 12), w = 30, d = 16, floors = 4 });
                return w;
            }
            var a = Town(); int t0 = a.MonthTax(), u0 = a.MonthUpkeep();
            var park = new Bld { id = 990, kind = BldKind.Park, c = new Vector2(-70, -20), yaw = 180, w = 30, d = 24, floors = 1 };
            var b = Town(); b.Blds.Add(park); int t1 = b.MonthTax();
            Check(b.D.ParkHomes > 0 && t1 > t0 && b.MonthUpkeep() > u0, $"service: a park near homes adds tax ({t0} -> {t1}, homes {b.D.ParkHomes}) and costs upkeep ({u0} -> {b.MonthUpkeep()})");
            var c = Town(); c.Blds.Add(park); c.Blds.Add(new Bld { id = 991, kind = BldKind.Park, c = new Vector2(-30, -20), yaw = 180, w = 30, d = 24, floors = 1 });
            Check(c.MonthTax() == t1, $"service: a second park over the same homes adds nothing ({c.MonthTax()} vs {t1})");
            var far = Town(); far.Blds.Add(new Bld { id = 992, kind = BldKind.Park, c = new Vector2(-280, -20), yaw = 180, w = 30, d = 24, floors = 1 });
            Check(far.D.ParkHomes < b.D.ParkHomes, $"service: a far park reaches fewer homes ({far.D.ParkHomes} vs {b.D.ParkHomes})");
            var sc = Town(); sc.Blds.Add(new Bld { id = 993, kind = BldKind.School, c = new Vector2(-70, -25), yaw = 180, w = 36, d = 18, floors = 3 });
            Check(sc.D.SchoolHomes > 0 && sc.MonthTax() > t0, $"service: a school near homes adds tax ({t0} -> {sc.MonthTax()})");
            var lone = new World(); lone.Roads.Add(Rd(960, RoadKind.Street, -100, 0, 100, 0));
            lone.Blds.Add(new Bld { id = 994, kind = BldKind.Park, c = new Vector2(0, -20), yaw = 180, w = 30, d = 24, floors = 1 });
            lone.Blds.Add(new Bld { id = 995, kind = BldKind.School, c = new Vector2(50, -25), yaw = 180, w = 36, d = 18, floors = 3 });
            Check(lone.MonthTax() == 0 && lone.MonthUpkeep() > 150, $"service: parks and schools alone earn nothing (tax {lone.MonthTax()}, upkeep {lone.MonthUpkeep()})");
            Check(Rules.Height(park) < .5f && Rules.MaxFloors(BldKind.Park) == 1, "service: a park is flat");
            // 모양 (2026-12-19 "투박해"): 공원 나무는 길·분수를 피하고, 학교는 앞이 운동장이라 바닥 넓이에 안 들어감
            var bigPark = new Bld { id = 996, kind = BldKind.Park, w = 34, d = 28, floors = 1, seed = 12345 };
            var trees = BuildingMesh.ParkTrees(bigPark); BuildingMesh.ParkShape(bigPark, out float pra, out float prb, out float ppw);
            bool clear = true; foreach (var t in trees) { float e = Mathf.Sqrt(t.x * t.x / (pra * pra) + t.y * t.y / (prb * prb)); if (Mathf.Abs(t.x) < ppw / 2 + 1 || Mathf.Abs(t.y) < ppw / 2 + 1 || Mathf.Abs(e - 1) * Mathf.Min(pra, prb) < ppw / 2 + 1 || Mathf.Abs(t.x) > 17 || Mathf.Abs(t.y) > 14) clear = false; }
            Check(trees.Count >= 6 && clear, $"service: park trees stand on grass, off the paths ({trees.Count} trees)");
            var school = new Bld { id = 997, kind = BldKind.School, w = 44, d = 40, floors = 3 };
            Check(Rules.SchoolBodyD(school) == 16 && Mathf.Abs(Rules.Area(school) - 44 * 16 * 3) < 1, $"service: a deep school lot is a 16m building plus a playground (area {Rules.Area(school):0})");
            var sm = BuildingMesh.Make(school); Check(sm.bounds.min.z < -19.5f && sm.bounds.max.z > 19.5f, $"service: school mesh spans building + fenced yard (z {sm.bounds.min.z:0.0}..{sm.bounds.max.z:0.0})");
            // 새로 놓는 기본 상자는 종류마다 놓기 검사를 통과해야 함 (학교 44×40이 "너무 커요"로 막혔음)
            var open = new World(); open.Roads.Add(Rd(961, RoadKind.Street, -150, 0, 150, 0));
            foreach (BldKind kd in System.Enum.GetValues(typeof(BldKind)))
            {
                var (dw, dd, df) = Rules.DefaultSize(kd); var nb = new Bld { id = -5, kind = kd, w = dw, d = dd, floors = df };
                open.Place(nb, new Vector2(0, 30)); string why = open.CheckBld(nb);
                Check(why == null, $"service: default {kd} box ({dw}×{dd}) can be placed ({why ?? "ok"})");
            }
            var pm = BuildingMesh.Make(park); Check(pm.vertexCount > 50 && pm.bounds.max.y < 12, $"service: park mesh has trees and stays low ({pm.vertexCount} verts, top {pm.bounds.max.y:0.0}m)");
        }

        static void SaveTests()
        {
            var a = new byte[] { 0, 0, 0, 3, 3, 1, 0 };
            Check(World.Unrle(World.Rle(a)).SequenceEqual(a), "save: rle round trip");
            var w = World.Fresh(11);
            w.Blds.Add(new Bld { id = w.NextId++, kind = BldKind.Office, c = new Vector2(5, 60), yaw = 33, w = 14, d = 18, floors = 9, seed = 42 });
            w.Money = 1234; w.Day = 77;
            var json = w.ToJson(); var b = World.FromJson(json);
            Check(b.Money == 1234 && b.Day == 77 && b.NextId == w.NextId, "save: numbers survive");
            Check(b.Roads.Count == w.Roads.Count && b.Roads[0].pts.Count == w.Roads[0].pts.Count, "save: roads survive");
            Check(b.Blds.Count == 1 && b.Blds[0].floors == 9 && Mathf.Abs(b.Blds[0].yaw - 33) < 1e-4f && b.Blds[0].seed == 42, "save: buildings survive");
            Check(b.Trees.Count == w.Trees.Count && b.Paint.SequenceEqual(w.Paint), "save: trees and paint survive");
            Check(Enumerable.Range(0, w.Trees.Count).All(i => Mathf.Abs(b.Trees[i].x - w.Trees[i].x) < .06f && Mathf.Abs(b.Trees[i].z - w.Trees[i].z) < .006f), "save: tree positions within 6cm");
            Check(json.Length < 400000, $"save: compact ({json.Length / 1024} KB)");
            Check(w.Trees.Count > 3000, $"fresh: forest planted ({w.Trees.Count})");
            Check(w.At(0, -400) == Ground.Water && w.At(0, 100) != Ground.Water, "fresh: sea in the south, land in the middle");
        }

        // 2026-12-18 새 검토자가 찾은 버그마다 시험 하나
        static void ReviewTests()
        {
            // 연못이 상자 모서리 사이에 있으면 물 위에 지어졌음
            var w = Flat();
            for (int z = -3; z <= 3; z++) for (int x = -3; x <= 3; x++) w.Paint[(z + (int)Rules.Half) * Rules.Size + x + (int)Rules.Half] = (byte)Ground.Water;
            Check(w.CheckBld(new Bld { c = Vector2.zero, yaw = 15, w = 40, d = 30, floors = 1 }) == "물 위에는 못 지어요", "review: pond inside a big footprint is refused");
            // 결산하는 달 이름: 30일째 결산은 1월
            Check(World.SettledMonth(30) == 1 && World.SettledMonth(60) == 2 && World.SettledMonth(360) == 12 && World.SettledMonth(390) == 1, "review: month-end names the month just finished");
            // 결산 뒤 되돌려도 유지비가 사라지지 않음
            var u = new UndoStack(); var c = Flat(); c.Money = 1000;
            u.Push(c); c.Money -= 300; c.Blds.Add(new Bld { id = c.NextId++, c = new Vector2(0, 50), w = 10, d = 10 });
            u.Settled += -120; c.Money -= 120;     // 결산에서 120 나감
            u.Pop(c);
            Check(c.Blds.Count == 0 && c.Money == 880, $"review: undo keeps the month settlement (money {c.Money})");
            // 다시 그려도 메시가 쌓이지 않음
            var v = Flat(); v.Roads.Add(new Road { id = 1, kind = RoadKind.Street, pts = Geo.Resample(new List<Vector3> { new(-40, 0, 0), new(40, 0, 0) }, 2) });
            v.Blds.Add(new Bld { id = 2, c = new Vector2(0, 14), w = 12, d = 10, floors = 3 });
            var view = new CityView(v, null);
            int before = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            for (int i = 0; i < 4; i++) view.RebuildAll();
            int after = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            Check(after == before && view.Objects == 2, $"review: rebuild does not leak meshes ({before} -> {after})");
            Object.DestroyImmediate(GameObject.Find("City"));
        }

        static Road Rd(int id, RoadKind k, params float[] xz)
        {
            var l = new List<Vector3>(); for (int i = 0; i + 1 < xz.Length; i += 2) l.Add(new Vector3(xz[i], 0, xz[i + 1]));
            return new Road { id = id, kind = k, pts = Geo.Resample(l, 2) };
        }

        /// <summary>잘린 조각의 점이 다른 도로의 보도 안으로 들어가지 않는지 (2026-12-18 교차로가 깨져 보임).</summary>
        static bool Clear(Road r, Road other, List<Junction> js)
        {
            foreach (var (a, b) in Junctions.Keep(r, js))
                foreach (var p in Junctions.Slice(r.pts, a, b))
                {
                    Geo.Closest(other.pts, p, out float d, out _);
                    if (d < Rules.RoadOuter(other.kind) - .05f) return false;
                }
            return true;
        }

        /// <summary>잘린 두 도로 조각끼리 안 겹침 (교차로 판은 빼고). 끝이 교차로에서 끝나는 비스듬한 T에서는
        /// 자르기 전 선과 비교하면 반대편 둔각 팔이 늘 걸려서 잘린 조각끼리 봄.</summary>
        static bool ClearKept(Road r, Road other, List<Junction> js)
        {
            var o = new List<List<Vector3>>(); foreach (var (a, b) in Junctions.Keep(other, js)) o.Add(Junctions.Slice(other.pts, a, b));
            foreach (var (a, b) in Junctions.Keep(r, js))
                foreach (var p in Geo.Resample(Junctions.Slice(r.pts, a, b), .5f))
                    foreach (var op in o) { Geo.Closest(op, p, out float d, out _); if (d < Rules.RoadOuter(other.kind) - .05f) return false; }
            return true;
        }

        static void JunctionTests()
        {
            {   // 둥근 연석: 비스듬한 T·십자·대로 교차에서 모든 모서리가 원호로 (꺾인 계단 없음: 2026-12-19 사용자 사진)
                var cases = new (string, Road, Road)[] {
                    ("45° T", Rd(41, RoadKind.Street, -60, 0, 60, 0), Rd(42, RoadKind.Street, 0, 0, -45, 45)),
                    ("60° T", Rd(43, RoadKind.Street, -60, 0, 60, 0), Rd(44, RoadKind.Street, 0, 0, 30, 52)),
                    ("70° cross", Rd(45, RoadKind.Street, -60, 0, 60, 0), Rd(46, RoadKind.Street, -20, -55, 20, 55)),
                    ("avenue 50° T", Rd(47, RoadKind.Avenue, -70, 0, 70, 0), Rd(48, RoadKind.Street, 0, 0, 40, 48)),
                    ("right T", Rd(49, RoadKind.Street, -60, 0, 60, 0), Rd(50, RoadKind.Street, 0, 0, 0, 60)),
                };
                foreach (var (name, r1, r2) in cases)
                {
                    var jj = Junctions.Find(new List<Road> { r1, r2 });
                    RoadBuild.FilletMiss = 0; RoadBuild.MaxTurn = 0;
                    foreach (var j in jj) RoadBuild.Junction(new MeshKit(RoadBuild.Subs), j);
                    Check(jj.Count == 1 && RoadBuild.FilletMiss == 0 && RoadBuild.MaxTurn < 4.5f, $"junction {name}: every corner is a round curb (misses {RoadBuild.FilletMiss}, max turn {RoadBuild.MaxTurn:0.0}°)");
                    Check(ClearKept(r1, r2, jj) && ClearKept(r2, r1, jj), $"junction {name}: trimmed pieces clear");
                }
            }
            {   // 끝과 끝으로 이어 그린 같은 종류 도로 → 한 도로로, 이은 자리는 둥글게 (2026-12-19 사용자: 둥근 판처럼 보임)
                foreach (var (name, turn) in new[] { ("45°", 45f), ("90°", 90f), ("120°", 120f) })
                {
                    var w = new World();
                    var o = Rd(61, RoadKind.Street, -80, 0, 0, 0); w.Roads.Add(o);
                    float jr = turn * Mathf.Deg2Rad;
                    var nr = Rd(62, RoadKind.Street, 0, 0, 70 * Mathf.Cos(jr), 70 * Mathf.Sin(jr)); w.Roads.Add(nr);
                    var res = w.JoinEnds(nr, null);
                    float minR = Geo.MinRadius(Geo.Resample(res.pts, 2f));
                    Check(w.Roads.Count == 1 && res == o && minR > Rules.CurveRadius(RoadKind.Street) * .8f && Junctions.Find(w.Roads).Count == 0,
                        $"join {name}: two street ends become one road with a round bend (roads {w.Roads.Count}, min radius {minR:0.0})");
                }
                {   // 도로 끝을 조금 지나쳐 끝나게 그으면 그 끝에서 멈춤 (2026-12-19 사용자 사진: 13m 지나친 거리 때문에 대로 끝이 꺾여 붙음)
                    var w = new World();
                    w.Roads.Add(Rd(71, RoadKind.Avenue, -20, 80, 0, 0)); w.Roads.Add(Rd(72, RoadKind.Street, -80, -20, -30, -20));
                    var pl = Planner.Make(w, Junctions.Find(w.Roads), new List<Vector3> { new(-30, 0, -20), new(12.9f, 0, 8.6f) }, RoadKind.Street);
                    var end = pl.Corners[^1];
                    Check(pl.Err == null && new Vector2(end.x, end.z).magnitude < .5f, $"plan: a line that runs just past a road end stops at that end (end {end:F1}, err {pl.Err})");
                    // 게임에서 찍은 그대로: 끝을 13m 옆으로 스쳐 13.8m 지나쳐 끝난 선 → 그 끝에 붙음
                    w = new World();
                    w.Roads.Add(Rd(76, RoadKind.Avenue, -20, 90, 0, 40)); w.Roads.Add(Rd(77, RoadKind.Street, -72.8f, 32.9f, -23, 9.7f));
                    pl = Planner.Make(w, Junctions.Find(w.Roads), new List<Vector3> { new(-23, 0, 9.7f), new(18.8f, 0, 36.1f) }, RoadKind.Street);
                    end = pl.Corners[^1];
                    Check(pl.Err == null && (new Vector2(end.x, end.z) - new Vector2(0, 40)).magnitude < .5f, $"plan: a line that brushes past a road end's sidewalk stops at that end (end {end:F1}, err {pl.Err})");
                }
                {   // T자로 붙어 있는 도로 끝은 옆에 새 도로를 그어도 끌려가지 않음
                    var w = new World();
                    var tav = Rd(73, RoadKind.Avenue, 0, 60, 0, 0); w.Roads.Add(Rd(74, RoadKind.Street, -60, 0, 60, 0)); w.Roads.Add(tav);
                    var nr = Rd(75, RoadKind.Street, 10, -40, 10, 40); w.Roads.Add(nr);
                    var before = tav.pts[^1]; w.TuckEnds(nr);
                    Check((tav.pts[^1] - before).magnitude < .01f, $"tuck: a road end already on another road stays put (moved {(tav.pts[^1] - before).magnitude:0.0}m)");
                }
                {   // 그릴 때 굽은 곳을 촘촘히: 한 조각에서 2.5도 남짓만 꺾이고, 원래 선에서 벗어나지 않음 (2026-12-19 사용자: 곡선이 깨짐)
                    var w = new World(); var o = Rd(78, RoadKind.Street, 0, 80, 0, 0); w.Roads.Add(o);
                    var nr = Rd(79, RoadKind.Street, 0, 0, 80, 0); w.Roads.Add(nr); var jr = w.JoinEnds(nr, null);
                    var dp = Geo.Densify(jr.pts); float mt = 0, off = 0;
                    for (int i = 1; i < dp.Count - 1; i++) { var a1 = dp[i] - dp[i - 1]; var b1 = dp[i + 1] - dp[i]; if (a1.sqrMagnitude > 1e-6f && b1.sqrMagnitude > 1e-6f) mt = Mathf.Max(mt, Vector3.Angle(a1, b1)); }
                    foreach (var q in dp) { Geo.Closest(jr.pts, q, out float dd, out _); off = Mathf.Max(off, dd); }
                    Check(mt < 3.2f && off < .3f && dp.Count < jr.pts.Count * 3, $"densify: bend drawn in small steps (max turn {mt:0.0}°, off line {off:0.00}m, {jr.pts.Count}->{dp.Count} pts)");
                }
                {   // 거리에 붙은 산책로: 끝은 보도 밑으로 살짝 들어가 틈이 없고, 차도에는 안 들어가며, 보도보다 아주 조금 낮음
                    // (2026-12-19: 보도 밑으로 파고든 어두운 틈 → 바깥선에 딱 맞췄더니 비스듬할 때 한쪽 모서리에 풀밭 틈)
                    foreach (var ang in new[] { 90f, 70f, 55f, 35f })
                    {
                        float ar = ang * Mathf.Deg2Rad;
                        var pst = Rd(80, RoadKind.Street, -60, 0, 60, 0); var pa = Rd(81, RoadKind.Path, 40 * Mathf.Cos(ar), 40 * Mathf.Sin(ar), 0, 0);
                        var m = CityView.RoadMesh(pa, 0, new List<Road> { pst, pa });
                        float curb = 9, topAtEnd = 0, farCorner = 0; var vs = m.vertices;
                        foreach (var v in vs)
                        {
                            Geo.Closest(pst.pts, v, out float d, out _);
                            curb = Mathf.Min(curb, d);
                            if (d < Rules.RoadOuter(pst.kind)) topAtEnd = Mathf.Max(topAtEnd, v.y);
                        }
                        // 산책로 양쪽 가장자리가 모두 보도 바깥선 안까지 닿는지
                        var dir = new Vector3(Mathf.Cos(ar), 0, Mathf.Sin(ar)); var side = new Vector3(-dir.z, 0, dir.x) * (Rules.RoadWidth(RoadKind.Path) / 2);
                        foreach (int sg in new[] { -1, 1 })
                        {
                            float best = 99;
                            foreach (var v in vs) { var q = new Vector3(v.x, 0, v.z); if (Mathf.Abs(Vector3.Dot(q, side.normalized) - sg * side.magnitude) < .3f) { Geo.Closest(pst.pts, q, out float d, out _); best = Mathf.Min(best, d); } }
                            farCorner = Mathf.Max(farCorner, best);
                        }
                        Check(curb > Rules.RoadWidth(pst.kind) / 2 + .3f && farCorner < Rules.RoadOuter(pst.kind) - .2f && topAtEnd < RoadBuild.YW && topAtEnd > RoadBuild.YW - .02f,
                            $"path {ang}°: both edges reach under the sidewalk, not onto the street (nearest {curb:0.0}m, far edge {farCorner:0.0}m, end top {topAtEnd:0.000})");
                    }
                }
                {   // 다른 도로가 닿는 자리(교차로)에서는 잇지 않음
                    var w = new World();
                    w.Roads.Add(Rd(63, RoadKind.Street, -80, 0, 0, 0)); w.Roads.Add(Rd(64, RoadKind.Street, 0, -60, 0, 60));
                    var nr = Rd(65, RoadKind.Street, 0, 0, 60, 40); w.Roads.Add(nr);
                    w.JoinEnds(nr, null);
                    Check(w.Roads.Count == 3, $"join: not at a junction where a third road meets ({w.Roads.Count} roads)");
                }
                {   // 종류가 다르면 그대로 두되, 꺾인 곳 바깥은 안쪽과 같은 중심의 원호 (둥근 판 없음)
                    // Y자: 대로 끝에 거리 둘 (2026-12-19 사용자 사진: 두 거리 사이 바깥 모서리가 둥근 판처럼 부풂)
                    foreach (var (name, turn, y) in new[] { ("avenue→street 60°", 60f, false), ("avenue→street 90°", 90f, false), ("avenue→street 120°", 120f, false), ("Y street-street + avenue 50°", 50f, true), ("Y street-street + avenue 80°", 80f, true) })
                    {
                        float jr = turn * Mathf.Deg2Rad;
                        var r1 = Rd(66, y ? RoadKind.Street : RoadKind.Avenue, -80, 0, 0, 0); var r2 = Rd(67, RoadKind.Street, 0, 0, 70 * Mathf.Cos(jr), 70 * Mathf.Sin(jr));
                        var all = new List<Road> { r1, r2 };
                        if (y) { var bi = (new Vector3(-1, 0, 0) + new Vector3(Mathf.Cos(jr), 0, Mathf.Sin(jr))).normalized * 70; all.Add(Rd(68, RoadKind.Avenue, 0, 0, bi.x, bi.z)); }
                        var jj = Junctions.Find(all);
                        RoadBuild.FilletMiss = 0; RoadBuild.MaxTurn = 0;
                        float stick = 0;
                        // 바깥 모서리는 두 도로 바깥 연석 선을 끝까지 늘려 만나는 뾰족한 모서리 안쪽에 있어야 (둥근 판은 그 밖으로 부풂)
                        var dA = new Vector3(-1, 0, 0); var dB = new Vector3(Mathf.Cos(jr), 0, Mathf.Sin(jr));
                        var nA = -(dB - dA * Vector3.Dot(dB, dA)).normalized; var nB = -(dA - dB * Vector3.Dot(dA, dB)).normalized;
                        foreach (var j in jj)
                            foreach (var q in RoadBuild.Junction(new MeshKit(RoadBuild.Subs), j))
                            {
                                var v = new Vector3(q.x, 0, q.z);
                                stick = Mathf.Max(stick, Vector3.Dot(v, nA) - Rules.RoadWidth(r1.kind) / 2, Vector3.Dot(v, nB) - Rules.RoadWidth(r2.kind) / 2);
                            }
                        Check(jj.Count == 1 && RoadBuild.FilletMiss == 0 && RoadBuild.MaxTurn < 4.5f && stick < .3f,
                            $"bend {name}: both corners round, road edge stays on the road (sticks out {stick:0.00}m, max turn {RoadBuild.MaxTurn:0.0}°)");
                    }
                }
            }
            var a = Rd(1, RoadKind.Street, -60, 0, 60, 0);
            var t = Rd(2, RoadKind.Avenue, 0, 0, 0, 70);
            var js = Junctions.Find(new List<Road> { a, t });
            Check(js.Count == 1 && js[0].Arms.Count == 3, $"junction: T has 3 arms ({js.Count} / {(js.Count > 0 ? js[0].Arms.Count : 0)})");
            Check(Junctions.Keep(a, js).Count == 2 && Junctions.Keep(t, js).Count == 1, "junction: through road split in two, side road trimmed");
            Check(Clear(a, t, js) && Clear(t, a, js), "junction: T pieces stay out of each other's sidewalks");

            var x = Rd(3, RoadKind.Street, 0, -60, 10, 60);
            js = Junctions.Find(new List<Road> { a, x });
            Check(js.Count == 1 && js[0].Arms.Count == 4, $"junction: crossing has 4 arms ({js.Count})");
            Check(Clear(a, x, js) && Clear(x, a, js), "junction: crossing pieces stay out of each other's sidewalks");

            // 넓은 대로를 좁은 거리가 직각으로 지나가면 대로는 거리 폭만큼만 잘림 (교차로가 덩어리처럼 커지지 않게)
            var av = Rd(9, RoadKind.Avenue, -60, 0, 60, 0); var st = Rd(10, RoadKind.Street, 0, -60, 0, 60);
            js = Junctions.Find(new List<Road> { av, st });
            Check(js.Count == 1, $"junction: dead-straight axis roads crossing still meet ({js.Count})"); if (js.Count != 1) return;
            float avCut = 0, stCut = 0; foreach (var arm in js[0].Arms) if (arm.road == av) avCut = arm.cut; else stCut = arm.cut;
            // 자르는 거리 = 다른 도로 차도 반폭 + 둥근 연석 반지름 (2026-12-19: 모서리를 둥글게 하면서 보도 끝 → 연석 접점으로)
            float rr = Junctions.CornerRadius(RoadKind.Avenue, RoadKind.Street, 90);
            Check(Mathf.Abs(avCut - (Rules.RoadWidth(RoadKind.Street) / 2 + rr + .3f)) < .5f && Mathf.Abs(stCut - (Rules.RoadWidth(RoadKind.Avenue) / 2 + rr + .3f)) < .5f && avCut < 12 && stCut < 14,
                $"junction: right-angle cut = other road's half width + corner radius {rr:0.0} (avenue {avCut:0.0}, street {stCut:0.0})");
            Check(Clear(av, st, js) && Clear(st, av, js), "junction: avenue x street pieces clear");

            var sharp = Rd(4, RoadKind.Street, 0, 0, 60, 25);   // 좁은 각(약 23도)으로 갈라짐
            js = Junctions.Find(new List<Road> { a, sharp });
            Check(js.Count == 1 && Clear(sharp, a, js), "junction: sharp fork trimmed far enough");

            var l1 = Rd(5, RoadKind.Street, -60, 40, 0, 40); var l2 = Rd(6, RoadKind.Street, 0, 40, 0, 100);
            js = Junctions.Find(new List<Road> { l1, l2 });
            Check(js.Count == 1 && js[0].Arms.Count == 2, "junction: corner of two road ends");

            var far = Rd(7, RoadKind.Street, -60, 30, 60, 30);
            Check(Junctions.Find(new List<Road> { a, far }).Count == 0, "junction: parallel roads 30m apart do not meet");
            var path = Rd(8, RoadKind.Path, 5, -40, 5, 40);
            Check(Junctions.Find(new List<Road> { a, path }).Count == 0, "junction: a path crossing a street makes no junction");
            Check(Junctions.Keep(a, new List<Junction>()).Count == 1, "junction: lone road drawn whole");
        }

        /// <summary>2026-12-18 "도로 그래픽이 계속 깨짐": 접힘·뒤집힘·틈·겹침을 숫자로 잡음.</summary>
        static void RoadLookTests()
        {
            // 1) 지그재그로 꺾어 그려도 가장 급한 곳이 보도 바깥 반폭보다 완만
            var zig = new List<Vector3> { new(0, 0, 0), new(30, 0, 60), new(60, 0, 0), new(90, 0, 60), new(120, 0, 0) };
            float want = Rules.RoadOuter(RoadKind.Avenue) + 3;
            var f = Geo.Resample(Geo.Fillet(zig, want), 2);
            float minR = Geo.MinRadius(f);
            Check(minR > Rules.RoadOuter(RoadKind.Avenue), $"road look: zigzag filleted, tightest radius {minR:0.0}m > avenue half {Rules.RoadOuter(RoadKind.Avenue):0.0}m");

            // 2) 예전 방식으로 만든 급한 U턴(옛 저장·데모)도 아래를 보는 삼각형(접힘)이 없음
            var u = new List<Vector3>(); for (int i = 0; i <= 20; i++) { float a = Mathf.PI * i / 20; u.Add(new Vector3(Mathf.Cos(a) * 6, 0, Mathf.Sin(a) * 6)); }
            u.Insert(0, new Vector3(6, 0, -30)); u.Add(new Vector3(-6, 0, -30));
            var tight = new Road { id = 1, kind = RoadKind.Avenue, pts = Geo.Resample(u, 2) };
            var m = CityView.RoadMesh(tight, 0);
            Check(MeshKit.DownFacing(m) == 0, $"road look: tight U-turn has no flipped triangles ({MeshKit.DownFacing(m)})");
            Object.DestroyImmediate(m);

            // 3) T·十·꺾임: 교차로 판 둘레 점이 도로 조각 끝 꼭짓점과 정확히 맞물림 (틈·겹침 없음), 뒤집힌 삼각형 없음
            var cases = new (string, Road[])[] {
                ("T", new[] { Rd(1, RoadKind.Street, -60, 0, 60, 0), Rd(2, RoadKind.Avenue, 0, 0, 0, 70) }),
                ("X", new[] { Rd(1, RoadKind.Avenue, -60, 0, 60, 0), Rd(2, RoadKind.Street, 0, -60, 10, 60) }),
                ("bend", new[] { Rd(1, RoadKind.Street, -60, 40, 0, 40), Rd(2, RoadKind.Street, 0, 40, 0, 100) }),
                ("fork", new[] { Rd(1, RoadKind.Street, -60, 0, 60, 0), Rd(2, RoadKind.Street, 0, 0, 60, 30) }),
            };
            foreach (var (name, rs) in cases)
            {
                var js = Junctions.Find(new List<Road>(rs));
                var k = new MeshKit(RoadBuild.Subs); var ring = RoadBuild.Junction(k, js[0]); var jm = k.Build("j");
                var verts = new List<Vector3>();
                var meshes = new List<Mesh> { jm };
                foreach (var r in rs) { var rm = CityView.CutRoadMesh(r, 0, js); meshes.Add(rm); foreach (var q in rm.vertices) if (Mathf.Abs(q.y - RoadBuild.YA) < 1e-4f) verts.Add(q); }
                int miss = 0;
                // 팔 끝 모서리 = 둘레 점 중 도로 조각 꼭짓점과 같아야 하는 것 (팔마다 오른쪽 모서리 하나씩은 꼭 있음)
                foreach (var a in js[0].Arms)
                {
                    var (e, d) = RoadBuild.ArmEnd(a); float h = Rules.RoadWidth(a.road.kind) / 2;
                    foreach (var corner in new[] { e + RoadBuild.Right(d) * h, e - RoadBuild.Right(d) * h })
                    {
                        bool inRing = ring.Exists(q => (q - corner).sqrMagnitude < 1e-4f);
                        bool inRoad = verts.Exists(q => (new Vector3(q.x, 0, q.z) - corner).sqrMagnitude < 1e-4f);
                        if (!inRing || !inRoad) miss++;
                    }
                }
                int down = 0; foreach (var mm in meshes) down += MeshKit.DownFacing(mm);
                Check(miss == 0 && down == 0, $"road look: {name} junction edges meet road ends exactly (missing {miss}, flipped {down})");
                foreach (var mm in meshes) Object.DestroyImmediate(mm);
            }

            // 4) 도로끼리 겹침 규칙
            var w = Flat(); w.Roads.Add(Rd(1, RoadKind.Street, -100, 0, 100, 0));
            Check(w.RoadOverlap(Rd(2, RoadKind.Street, 0, -60, 0, 60).pts, RoadKind.Street) == null, "road look: right-angle crossing allowed");
            Check(w.RoadOverlap(Rd(2, RoadKind.Street, 0, 0, 0, 60).pts, RoadKind.Street) == null, "road look: T onto a road allowed");
            Check(w.RoadOverlap(Rd(2, RoadKind.Street, -80, 6, 80, 6).pts, RoadKind.Street) != null, "road look: road running along another refused");
            Check(w.RoadOverlap(Rd(2, RoadKind.Street, -80, 30, 0, 32, -80, 34).pts, RoadKind.Street) != null, "road look: road folding back on itself refused");
            Check(w.RoadOverlap(Rd(2, RoadKind.Path, -80, 2, 80, 2).pts, RoadKind.Path) == null, "road look: paths may run beside roads");
            var shortZig = Geo.Resample(Geo.Fillet(new List<Vector3> { new(0, 0, 100), new(12, 0, 135), new(24, 0, 100), new(36, 0, 135) }, Rules.RoadOuter(RoadKind.Street) + 3), 2);
            Check(w.RoadOverlap(shortZig, RoadKind.Street) == "너무 급하게 꺾여요", "road look: short zigzag too tight to round is refused");
            Check(w.RoadOverlap(f, RoadKind.Street) == null, $"road look: wide zigzag that rounds fine is allowed");
            HighwayTests();
        }

        // 1단계: 고속도로 + 높이 (2026-12-18)
        static void HighwayTests()
        {
            // 고속도로가 거리를 가로지르면 다리로 넘어감 (높이 Clear 이상), 교차로가 생기지 않음
            var w = Flat(); var st = Rd(1, RoadKind.Street, 0, -150, 0, 150); w.Roads.Add(st);
            var hw = Geo.Resample(new List<Vector3> { new(-300, 0, 0), new(300, 0, 0) }, 2);
            Check(w.Grade(hw, RoadKind.Highway) == null, "highway: crossing a street can be graded");
            float top = 0; foreach (var q in hw) top = Mathf.Max(top, q.y);
            float atX0 = Geo.Closest(hw, Vector3.zero, out _, out _).y;
            Check(atX0 >= Rules.Clear - .01f && hw[0].y == 0 && hw[^1].y == 0, $"highway: rises over the street ({atX0:0.0}m) and lands at both ends");
            Check(w.CheckRoad(hw, RoadKind.Highway) == null, $"highway: graded highway passes the road checks ({w.CheckRoad(hw, RoadKind.Highway)})");
            var hr = new Road { id = 2, kind = RoadKind.Highway, pts = hw }; w.Roads.Add(hr);
            Check(Junctions.Find(w.Roads).Count == 0, "highway: no junction where it flies over the street");
            var m = CityView.CutRoadMesh(hr, 0, Junctions.Find(w.Roads), w.Roads);
            {
                // 교각이 밑의 거리와 겹치지 않음 (사용자 지적). 시작에서 300m = 거리 한가운데라 옮기지 않으면 거리 위에 섬
                var pv = m.vertices; var pt = m.GetTriangles(RoadBuild.Conc); int onStreet = 0, near = 0;
                foreach (int ix in pt) { var q = pv[ix]; if (q.y > .01f) continue; if (Mathf.Abs(q.x) < Rules.RoadOuter(RoadKind.Street) + .5f) onStreet++; else if (Mathf.Abs(q.x) < 60) near++; }
                Check(onStreet == 0 && near > 0, $"highway: pillars stand clear of the street below ({onStreet} on it, {near} beside)");
                var bare = CityView.CutRoadMesh(hr, 0, Junctions.Find(w.Roads)); int bareOn = 0; var bv = bare.vertices;
                foreach (int ix in bare.GetTriangles(RoadBuild.Conc)) if (bv[ix].y < .01f && Mathf.Abs(bv[ix].x) < Rules.RoadOuter(RoadKind.Street)) bareOn++;
                Check(bareOn > 0, "highway: (control) without the road list a pillar would land on the street");
                Object.DestroyImmediate(bare);
            }
            Check(MeshKit.DownFacing(m) == 0 && m.bounds.max.y > Rules.Clear && m.bounds.min.y < .01f, $"highway: bridge mesh reaches the ground (pillars) and has no flipped road faces ({MeshKit.DownFacing(m)})");
            int under = 0; var vs = m.vertices; var t2 = m.GetTriangles(RoadBuild.Conc);
            for (int i = 0; i < t2.Length; i += 3) if (Vector3.Cross(vs[t2[i + 1]] - vs[t2[i]], vs[t2[i + 2]] - vs[t2[i]]).y < -1e-4f) under++;
            Check(under > 0, $"highway: bridge underside faces down ({under} tris)");
            Object.DestroyImmediate(m);

            // 차가 지나갈 높이: 아래 도로 폭 전체(보도 포함)에서 다리 밑면 - 아래 도로 면 >= 4.5m (한국 도로 기준 높이)
            {
                float worst = 99; string at = "";
                var kinds = new[] { (RoadKind.Highway, RoadKind.Street), (RoadKind.Street, RoadKind.Highway), (RoadKind.Highway, RoadKind.Avenue), (RoadKind.Avenue, RoadKind.Highway), (RoadKind.Highway, RoadKind.Highway) };
                foreach (var (upK, lowK) in kinds)
                    foreach (float ang in new[] { 90f, 60f, 45f, 30f })
                    {
                        var wc = Flat(); var low = new Road { id = 1, kind = lowK, pts = Geo.Resample(new List<Vector3> { new(-400, 0, 0), new(400, 0, 0) }, 2) }; wc.Roads.Add(low);
                        var dv = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0, Mathf.Sin(ang * Mathf.Deg2Rad));
                        var up = Geo.Resample(new List<Vector3> { -dv * 380, dv * 380 }, 2);
                        if (wc.Grade(up, upK) != null) { worst = -1; at = $"{upK} over {lowK} {ang}° not graded"; continue; }
                        foreach (var q in up)
                        {
                            var c = Geo.Closest(low.pts, q, out float d, out _);
                            if (d > Rules.RoadOuter(lowK) + .5f) continue;
                            float clear = q.y - RoadBuild.Deck - c.y;
                            if (clear < worst) { worst = clear; at = $"{upK} over {lowK} {ang}°"; }
                        }
                    }
                // 이미 있는 다리 밑으로 새 거리를 그어도
                var wu = Flat(); var br = Geo.Resample(new List<Vector3> { new(-300, 0, 0), new(300, 0, 0) }, 2);
                wu.Roads.Add(Rd(1, RoadKind.Street, 0, -150, 0, 150)); wu.Grade(br, RoadKind.Highway); wu.Roads.Add(new Road { id = 2, kind = RoadKind.Highway, pts = br });
                // x=5: 다리 한가운데 밑으로 지나감, x=40: 아직 오르는 중인 다리(5.6m)라 위로 넘어감. 어느 쪽이든 위·아래 사이가 4.5m 이상
                foreach (float x in new[] { 5f, 40f })
                {
                    var line = Geo.Resample(new List<Vector3> { new(x, 0, -300), new(x, 0, 300) }, 2);
                    if (wu.Grade(line, RoadKind.Street) != null) { worst = -1; at = $"street at x={x} not graded"; continue; }
                    foreach (var q in line)
                    {
                        var c = Geo.Closest(br, q, out float d, out _);
                        bool streetOnTop = q.y > c.y;
                        if (d > Rules.RoadOuter(RoadKind.Highway) + .5f) continue;
                        float clear = Mathf.Abs(q.y - c.y) - RoadBuild.Deck;
                        if (clear < worst) { worst = clear; at = $"street {(streetOnTop ? "over" : "under")} an existing highway bridge (x={x})"; }
                    }
                }
                Check(worst >= 4.5f, $"highway: vehicle clearance under every bridge >= 4.5m (lowest {worst:0.00}m, {at})");
            }

            // 거리를 땅 위 고속도로에 그으면 거리가 넘어감
            var w2 = Flat(); w2.Roads.Add(new Road { id = 1, kind = RoadKind.Highway, pts = Geo.Resample(new List<Vector3> { new(-300, 0, 0), new(300, 0, 0) }, 2) });
            var over = Geo.Resample(new List<Vector3> { new(0, 0, -150), new(0, 0, 150) }, 2);
            Check(w2.Grade(over, RoadKind.Street) == null && Geo.Closest(over, Vector3.zero, out _, out _).y >= Rules.Clear - .01f, "highway: a street drawn across a ground highway bridges over it");
            // 너무 짧으면 오르내릴 거리가 모자람
            var shortOver = Geo.Resample(new List<Vector3> { new(0, 0, -40), new(0, 0, 40) }, 2);
            Check(w2.Grade(shortOver, RoadKind.Street) == "다리를 오르내릴 거리가 모자라요", "highway: too short to climb over is refused");
            // 거리끼리는 여전히 땅에서 만남
            var w3 = Flat(); w3.Roads.Add(Rd(1, RoadKind.Street, -100, 0, 100, 0));
            var cross = Geo.Resample(new List<Vector3> { new(0, 0, -60), new(0, 0, 60) }, 2);
            Check(w3.Grade(cross, RoadKind.Street) == null && cross.TrueForAll(q => q.y == 0), "highway: streets still meet at grade");
            // 물 건너기: 다리가 되면 허용, 땅바닥이면 거절
            var wet = Flat();
            for (int z = -20; z <= 20; z++) for (int x = -300; x <= 300; x++) wet.Paint[(z + (int)Rules.Half) * Rules.Size + x + (int)Rules.Half] = (byte)Ground.Water;
            var river = Geo.Resample(new List<Vector3> { new(0, 0, -150), new(0, 0, 150) }, 2);
            Check(wet.Grade(river, RoadKind.Street) == null && wet.CheckRoad(river, RoadKind.Street) == null, $"highway: a street can bridge a river ({wet.CheckRoad(river, RoadKind.Street)})");
            var flatRiver = Geo.Resample(new List<Vector3> { new(0, 0, -150), new(0, 0, 150) }, 2);
            Check(wet.CheckRoad(flatRiver, RoadKind.Street) != null, "highway: an ungraded road over water is refused");
            // 건물은 고속도로로 이어지지 않음
            var w4 = Flat(); w4.Roads.Add(new Road { id = 1, kind = RoadKind.Highway, pts = Geo.Resample(new List<Vector3> { new(-100, 0, 0), new(100, 0, 0) }, 2) });
            Check(!w4.Connected(new Bld { kind = BldKind.House, c = new Vector2(0, 16), w = 8, d = 8, floors = 2 }), "highway: buildings do not connect to a highway");
            // 옛 도로 (높이 0)는 그대로, T자 교차로에는 건널목 칠이 있음
            var rs = new List<Road> { Rd(1, RoadKind.Street, -60, 0, 60, 0), Rd(2, RoadKind.Avenue, 0, 0, 0, 70) };
            var js = Junctions.Find(rs); var jm = CityView.JunctionMesh(js);
            Check(jm.GetTriangles(RoadBuild.Paint).Length >= 6 * 8, $"junction: crosswalk and stop-line paint at a T ({jm.GetTriangles(RoadBuild.Paint).Length / 6} rects)");
            Check(MeshKit.DownFacing(jm) == 0 && jm.bounds.max.y < .3f, "junction: ground junction stays flat");
            // 건널목·정지선 자리(팔 끝에서 0.6~4.8m)에는 차선 무늬 도로가 없음 (사용자 지적: 건널목과 차선이 겹침)
            int under2 = 0, plainTris = 0;
            foreach (var r in rs)
            {
                var rm = CityView.CutRoadMesh(r, 0, js); var rv = rm.vertices; plainTris += rm.GetTriangles(RoadBuild.Plain).Length / 3;
                var ti = rm.GetTriangles(RoadBuild.Asph);
                foreach (var a in js[0].Arms)
                {
                    var (e, d) = RoadBuild.ArmEnd(a);
                    for (int i = 0; i < ti.Length; i += 3)
                    {
                        var c = (rv[ti[i]] + rv[ti[i + 1]] + rv[ti[i + 2]]) / 3; c.y = 0; var off = c - new Vector3(e.x, 0, e.z);
                        float along = Vector3.Dot(off, d), lat = Mathf.Abs(Vector3.Dot(off, RoadBuild.Right(d)));
                        if (along > .6f && along < 4.8f && lat < Rules.RoadWidth(a.road.kind) / 2) under2++;
                    }
                }
                Object.DestroyImmediate(rm);
            }
            Check(under2 == 0 && plainTris > 0, $"junction: no lane markings under the crosswalk ({under2} lane tris, {plainTris} plain tris)");
            Object.DestroyImmediate(jm);
        }

        /// <summary>10만 명 대비 (2026-12-18): 칸으로 찾기 = 전부 돌기, 덩어리는 바뀐 곳만 다시, 대지·가로등·밤.</summary>
        /// <summary>한 상황 둘레(120m)의 깔끔함: 교차로 간격, 팔 사이 각, 교차로 너머 짧은 꼬리. 문제 없으면 "".</summary>
        public static string Mess(World w, Vector3 o)
        {
            var js = Junctions.Find(w.Roads).FindAll(j => Vector2.Distance(Geo.Flat(j.P), Geo.Flat(o)) < 120);
            var bad = new List<string>();
            for (int a = 0; a < js.Count; a++)
                for (int b = a + 1; b < js.Count; b++)
                {
                    float d = Vector2.Distance(Geo.Flat(js[a].P), Geo.Flat(js[b].P));
                    if (d < 24) bad.Add($"교차로 간격 {d:0}m");
                }
            foreach (var j in js)
                foreach (var x in j.Arms) foreach (var y in j.Arms)
                        if (x != y && Vector3.Angle(x.dir, y.dir) < 29) { bad.Add($"좁은 각 {Vector3.Angle(x.dir, y.dir):0}도"); goto nextJ; }
                nextJ:;
            foreach (var r in w.Roads)
            {
                if (r.pts.Count < 2 || Vector2.Distance(Geo.Flat(r.pts[0]), Geo.Flat(o)) > 150) continue;
                float len = Geo.Length(r.pts);
                foreach (var j in js)
                {
                    float s = Junctions.ArcAt(r.pts, j.P, out float dd); if (dd > 2) continue;
                    if (s > 2 && s < 16) bad.Add($"꼬리 {s:0}m");
                    if (len - s > 2 && len - s < 16) bad.Add($"꼬리 {len - s:0}m");
                }
            }
            return string.Join(", ", bad);
        }

        // 도로 긋기 규칙 (2026-12-18, "누가봐도 깔끔하게 만들어지지 않았는데?"): 실험실 8개 상황, 예전 방식과 비교
        static void RoadLabTests()
        {
            var wOld = World.Fresh(); var old = RoadLab.Run(wOld, true);
            var wNew = World.Fresh(); var neu = RoadLab.Run(wNew, false);
            int messOld = 0, messNew = 0;
            for (int i = 0; i < neu.Count; i++)
            {
                string mo = Mess(wOld, old[i].O), mn = Mess(wNew, neu[i].O);
                if (mo != "") messOld++; if (mn != "") messNew++;
                Debug.Log($"LABCMP|{i}|{neu[i].C.Name}|old: {(old[i].Err ?? "지음")} {(mo == "" ? "깔끔" : mo)}|new: {(neu[i].Err ?? "지음")} {(mn == "" ? "깔끔" : mn)}");
                var r = neu[i]; string want = r.C.Want;
                Check(mn == "", $"lab {i} {r.C.Name}: clean after new rules ({mn})");
                if (want == "refuse") Check(r.Err != null, $"lab {i}: refused with a reason ({r.Err})");
                else Check(r.Err == null, $"lab {i}: built ({r.Err})");
                if (r.Err != null) continue;
                var p = r.Built.pts; var dir = (p[^1] - p[0]); dir.y = 0; dir.Normalize();
                if (want == "square") Check(Mathf.Abs(dir.x) < .02f, $"lab {i}: squared to the road (dir x {dir.x:0.000})");
                if (want == "straight") Check(Mathf.Abs(dir.z) < .02f && Vector3.Distance(p[0], r.O) < .1f, $"lab {i}: continues straight from the road end (dir z {dir.z:0.000})");
                if (want == "T" || want == "merge")
                {
                    var js = Junctions.Find(wNew.Roads).FindAll(j => Vector2.Distance(Geo.Flat(j.P), Geo.Flat(r.O)) < 120);
                    Check(js.Count == 1, $"lab {i}: one junction ({js.Count}, arms {(js.Count > 0 ? js[0].Arms.Count : 0)})");
                }
            }
            Debug.Log($"LABSUM|messy old {messOld}/{neu.Count}|messy new {messNew}/{neu.Count}");
            Check(messNew == 0, "lab: no messy case with new rules");
        }

        // 사용자 직접 해 보기에서 찾음 (2026-12-18): 기존 도로 끝 바로 너머로 새 도로를 그으면 끝이 짧은 꼬리로 남아 눈물방울 교차로
        /// <summary>도로에 건물 붙이기 (2026-12-19 직접 해 보기: 줄지어 짓기·교차로 모퉁이·굽은 도로 안쪽이 빨갛게 막혔음)</summary>
        static void BldPlaceTests()
        {
            static List<Vector3> Line(params Vector3[] a) => Geo.Resample(new List<Vector3>(a), 2f);
            var w = Flat();
            w.Roads.Add(new Road { id = 1, kind = RoadKind.Street, pts = Line(new Vector3(-80, 0, 0), new Vector3(80, 0, 0)) });
            w.Roads.Add(new Road { id = 2, kind = RoadKind.Street, pts = Line(new Vector3(0, 0, 0), new Vector3(0, 0, -80)) });
            var arc = new List<Vector3>(); for (int i = 0; i <= 36; i++) { float a = Mathf.PI * i / 36; arc.Add(new Vector3(200 + 22 * Mathf.Cos(a), 0, 22 * Mathf.Sin(a))); }
            w.Roads.Add(new Road { id = 3, kind = RoadKind.Street, pts = Geo.Resample(arc, 2f) });
            Bld Put(BldKind k, Vector2 click)
            {
                var b = new Bld { id = w.NextId++, kind = k, w = k == BldKind.House ? 8 : 12, d = 10, floors = 2 };
                w.Place(b, click); var err = w.CheckBld(b);
                Check(err == null && Vector2.Distance(b.c, click) < 22, $"place {k} at ({click.x:0},{click.y:0}): fits ({err ?? "ok"}) near the click ({Vector2.Distance(b.c, click):0.0}m)");
                w.Blds.Add(b); return b;
            }
            float Gap(Bld a, Bld b) => Mathf.Abs(a.c.x - b.c.x) - (a.w + b.w) / 2;
            var A = Put(BldKind.House, new Vector2(-40, 15));
            var B = Put(BldKind.House, new Vector2(-34, 15));   // A와 겹치게 누름 → 옆으로
            var C = Put(BldKind.House, new Vector2(-19, 15));   // B에서 3.5m → 붙임
            Check(Mathf.Abs(Gap(A, B) - 1.5f) < .3f && Mathf.Abs(Gap(B, C) - 1.5f) < .3f && A.yaw == B.yaw && B.yaw == C.yaw, $"place: a row of houses keeps a 1.5m side yard ({Gap(A, B):0.00}, {Gap(B, C):0.00})");
            Put(BldKind.House, new Vector2(-6, -12));          // 교차로 모퉁이 (두 도로 사이)
            Put(BldKind.Shop, new Vector2(8, -12));
            Put(BldKind.House, new Vector2(200, 10));          // 굽은 도로 안쪽
            {   // 사선 도로와 줄지은 집 사이 좁은 틈: 사선 도로 쪽을 보고 지음
                w.Roads.Add(new Road { id = 4, kind = RoadKind.Street, pts = Line(new Vector3(-80, 0, 300), new Vector3(80, 0, 300)) });
                w.Roads.Add(new Road { id = 5, kind = RoadKind.Street, pts = Line(new Vector3(0, 0, 300), new Vector3(60, 0, 360)) });
                for (int i = 0; i < 4; i++) Put(BldKind.House, new Vector2(-40 + 9.5f * i, 315));
                Put(BldKind.House, new Vector2(4, 318));
                // 집 줄과 교차로 사이를 눌러도 길 건너(아래로 뻗은 도로 옆)로 가지 않음
                w.Roads.Add(new Road { id = 6, kind = RoadKind.Street, pts = Line(new Vector3(0, 0, 300), new Vector3(0, 0, 220)) });
                var x = new Bld { id = w.NextId++, kind = BldKind.House, w = 8, d = 10, floors = 2 }; w.Place(x, new Vector2(-4, 312));
                Check(x.c.y > 300, $"place: a full spot never jumps across the street ({x.c.x:0.0},{x.c.y:0.0})");
            }
            // 고치기: 자기 자신은 피하지 않음
            var e = new Bld { id = A.id, kind = A.kind, w = A.w, d = A.d, floors = 2 }; w.Place(e, A.c, A.id);
            Check(Vector2.Distance(e.c, A.c) < .01f, $"place: editing a building does not push it away from itself ({Vector2.Distance(e.c, A.c):0.00})");

            // 합치기: 줄지은 이웃 둘 → 한 채 (앞줄 그대로, 틈까지 덮음), 겹침 검사에서 합칠 건물은 빼고 봄
            {
                var cand = w.MergeCandidate(A);
                var m = World.Merged(A, B, out var why);
                float frontA = Geo.ToLocal(A.c, Vector2.zero, 0).y - A.d / 2, frontM = m == null ? 0 : m.c.y - m.d / 2;
                Check(cand == B && m != null && Mathf.Abs(m.w - (A.w + B.w + Gap(A, B))) < .05f && Mathf.Abs(m.d - A.d) < .05f && Mathf.Abs(frontM - frontA) < .05f && m.id == A.id,
                    $"merge: row neighbors become one building (cand {cand?.id}, w {m?.w:0.0}, front {frontM:0.0}/{frontA:0.0}, {why ?? "ok"})");
                Check(w.CheckBld(m, A.id) == "다른 건물과 겹쳐요", "merge: without skipping, the merged box overlaps the neighbor");
                w.Skip.Add(B.id); var err = w.CheckBld(m, A.id); w.Skip.Clear();
                Check(err == null, $"merge: skipping the neighbor, the merged box fits ({err ?? "ok"})");
                var corner = w.Blds.First(x => Vector2.Distance(x.c, new Vector2(-6, -12)) < 12);
                Check(World.Merged(A, corner, out _) == null, "merge: a building far away or facing another way does not merge");
                var big = new Bld { id = 999, kind = BldKind.House, w = 75, d = 10, yaw = A.yaw, c = A.c + new Vector2(-(A.w + 75) / 2 - 1.5f, 0) };
                Check(World.Merged(A, big, out var whyBig) == null && whyBig == "합치면 너무 커요", $"merge: too long a result is refused ({whyBig})");
                var sm = Scaffold.Make(A);
                Check(sm.subMeshCount == Scaffold.Subs && sm.vertexCount > 100 && sm.bounds.size.x > A.w && sm.bounds.size.y > Rules.Height(A), $"scaffold: wraps the building ({sm.bounds.size.x:0.0}x{sm.bounds.size.y:0.0}, {sm.vertexCount} verts)");
            }
        }

        static void TuckTests()
        {
            static List<Vector3> Line(Vector3 a, Vector3 b) => Geo.Resample(new List<Vector3> { a, b }, 2f);
            foreach (var (name, endZ) in new[] { ("overshoot 4m", 4f), ("undershoot 5m", -5f) })
            {
                var w = World.Fresh(); w.Roads.Clear();
                var a = new Road { id = 1, kind = RoadKind.Street, pts = Line(new Vector3(0, 0, -80), new Vector3(0, 0, endZ)) };
                var b = new Road { id = 2, kind = RoadKind.Street, pts = Line(new Vector3(-60, 0, 0), new Vector3(60, 0, 0)) };
                w.Roads.Add(a); w.Roads.Add(b);
                int n = w.TuckEnds(b);
                var js = Junctions.Find(w.Roads);
                var e = a.pts[^1];
                Check(n == 1 && Mathf.Abs(e.z) < .3f && Mathf.Abs(e.x) < .3f && a.pts.TrueForAll(p => p.z <= .3f), $"tuck {name}: old road end moved onto the new road ({e.x:0.0},{e.z:0.0}), n={n}");
                Check(js.Count == 1 && js[0].Arms.Count == 3, $"tuck {name}: one T junction (junctions {js.Count}, arms {(js.Count > 0 ? js[0].Arms.Count : 0)})");
            }
            {   // 나란히 가는 도로 끝, 멀리 있는 끝, 이미 다른 도로와 만나는 끝은 그대로
                var w = World.Fresh(); w.Roads.Clear();
                var par = new Road { id = 1, kind = RoadKind.Street, pts = Line(new Vector3(-60, 0, 9), new Vector3(0, 0, 9)) };
                var far = new Road { id = 3, kind = RoadKind.Street, pts = Line(new Vector3(20, 0, -80), new Vector3(20, 0, -30)) };
                var b = new Road { id = 2, kind = RoadKind.Street, pts = Line(new Vector3(-60, 0, 0), new Vector3(60, 0, 0)) };
                w.Roads.Add(par); w.Roads.Add(far); w.Roads.Add(b);
                var p0 = par.pts[^1]; var f0 = far.pts[^1];
                int n = w.TuckEnds(b);
                Check(n == 0 && par.pts[^1] == p0 && far.pts[^1] == f0, $"tuck: parallel and far road ends stay (n={n})");
            }
        }

        static void ScaleTests()
        {
            var w = World.Fresh(); Demo.Stress(w, 3, 9000);
            { var dd = w.D; Debug.Log($"HCDEMAND stress homes {dd.Homes} pop {dd.Pop} shop {dd.ShopFilled}/{dd.ShopJobs} office {dd.OfficeFilled}/{dd.OfficeJobs} R {dd.R:0.00} C {dd.C:0.00} O {dd.O:0.00} taxOld {w.Residents * 14 + w.Jobs * 18} taxNew {w.MonthTax()} upkeep {w.MonthUpkeep()}"); }
            // 칸 찾기 결과가 예전 방식(전부 돌기)과 같음
            bool Brute(Bld b)
            {
                var front = Geo.FromLocal(new Vector2(0, -b.d / 2), b.c, b.yaw);
                foreach (var r in w.Roads) { if (r.kind is RoadKind.Path or RoadKind.Highway) continue; var q = Geo.Closest(r.pts, Geo.Up(front), out float d, out _); if (q.y < 1 && d < Rules.Access + Rules.RoadWidth(r.kind) / 2) return true; }
                return false;
            }
            int res = 0, jobs = 0; foreach (var b in w.Blds) if (Brute(b)) { res += Rules.Residents(b); jobs += Rules.Jobs(b); }
            Check(w.Blds.Count > 100 && w.Residents == res && w.Jobs == jobs, $"scale: grid population = brute force ({w.Residents} = {res}, jobs {w.Jobs} = {jobs}, {w.Blds.Count} buildings)");
            var rng = new System.Random(4); int diff = 0;
            for (int i = 0; i < 300; i++)
            {
                var b = new Bld { kind = (BldKind)rng.Next(3), w = 8 + rng.Next(20), d = 8 + rng.Next(16), floors = 2, yaw = rng.Next(360), c = new Vector2(rng.Next(-480, 480), rng.Next(-480, 480)) };
                string bruteWhy = null;
                foreach (var r in w.Roads) if (Geo.LineHitsBox(r.pts, Rules.RoadOuter(r.kind) - .3f, b.c, b.yaw, b.w, b.d)) { bruteWhy = "도로와 겹쳐요"; break; }
                if (bruteWhy == null) foreach (var o in w.Blds) if (Geo.BoxesOverlap(b.c, b.yaw, b.w, b.d, o.c, o.yaw, o.w, o.d)) { bruteWhy = "다른 건물과 겹쳐요"; break; }
                var why = w.CheckBld(b); if (why == "도로와 겹쳐요" || why == "다른 건물과 겹쳐요" || why == null) { if (why != bruteWhy) diff++; }
            }
            Check(diff == 0, $"scale: grid overlap check = brute force on 300 random boxes ({diff} differ)");
            // 목록을 직접 고쳐도 지문이 바뀌어 다시 셈 (되돌리기·시험이 목록을 바꿈)
            int before = w.Residents; var extra = w.Blds[0]; w.Blds.RemoveAt(0);
            Check(w.Residents == before - (Brute(extra) ? Rules.Residents(extra) : 0), "scale: population updates when the list changes");
            w.Blds.Insert(0, extra); extra.floors = Mathf.Max(1, extra.floors - 1);
            Check(w.Residents == res - (Brute(extra) ? Rules.Residents(new Bld { kind = extra.kind, w = extra.w, d = extra.d, floors = extra.floors + 1 }) - Rules.Residents(extra) : 0), "scale: population updates when a building is edited in place");
            extra.floors++;

            // 덩어리: 그대로 다시 그리면 아무것도 안 만듦, 건물 하나는 덩어리 하나만
            var view = new CityView(w, null);
            int bb = view.BuiltBld, br = view.BuiltRoad;
            var copy = World.FromJson(w.ToJson());
            w.Roads = copy.Roads; w.Blds = copy.Blds;   // 되돌리기처럼 같은 내용의 새 목록
            view.RebuildAll();
            Check(view.BuiltBld == bb && view.BuiltRoad == br, $"scale: undo with nothing changed rebuilds no chunk ({view.BuiltBld - bb} bld, {view.BuiltRoad - br} road)");
            var nb = new Bld { id = w.NextId++, kind = BldKind.Shop, w = 10, d = 10, floors = 2, seed = 3, c = new Vector2(1000, 1000) };
            w.Place(nb, Geo.Flat(w.Roads[5].pts[8]) + Vector2.one * 12); bb = view.BuiltBld;
            w.Blds.Add(nb); view.AddBld(nb);
            Check(view.BuiltBld - bb == 1, $"scale: adding a building rebuilds one chunk ({view.BuiltBld - bb})");
            int ci = CityView.ChunkOf(nb.c); int v1 = view.ChunkMesh(ci, "bld0").vertexCount;
            view.HideBld(nb.id, true); int v2 = view.ChunkMesh(ci, "bld0")?.vertexCount ?? 0; view.HideBld(nb.id, false);
            w.Blds.Remove(nb); view.RemoveBld(nb.id); int v3 = view.ChunkMesh(ci, "bld0")?.vertexCount ?? 0;
            Check(v2 < v1 && v3 == v2, $"scale: hide/remove takes the building out of its chunk ({v1} -> {v2} -> {v3})");
            var r0 = new Road { id = w.NextId++, kind = RoadKind.Street, pts = Geo.Resample(new List<Vector3> { new(-500, 0, 505), new(-420, 0, 505) }, 2) }; br = view.BuiltRoad;
            w.Roads.Add(r0); view.AddRoad(r0);
            Check(view.BuiltRoad - br <= 2, $"scale: a new road far from others rebuilds at most 2 chunks ({view.BuiltRoad - br})");
            Object.DestroyImmediate(GameObject.Find("City"));

            // 가로등: 곧은 거리에 있고, 교차로 안에는 없음, 기둥이 차도 밖
            var lw = Flat(); var main = new Road { id = 1, kind = RoadKind.Street, pts = Geo.Resample(new List<Vector3> { new(-100, 0, 0), new(100, 0, 0) }, 2) };
            var cross = new Road { id = 2, kind = RoadKind.Street, pts = Geo.Resample(new List<Vector3> { new(0, 0, -60), new(0, 0, 60) }, 2) };
            lw.Roads.Add(main); lw.Roads.Add(cross); var js = Junctions.Find(lw.Roads);
            var lk = new MeshKit(2); CityView.Lamps(lk, main, js); var lm = lk.Build("lamps"); var lv = lm.vertices;
            int inJ = 0, onRoad = 0; foreach (var q in lv) { if (Mathf.Abs(q.x) < 7) inJ++; if (q.y < 5 && Mathf.Abs(q.z) < Rules.RoadWidth(RoadKind.Street) / 2) onRoad++; }
            Check(lv.Length > 0 && inJ == 0 && onRoad == 0, $"lamps: on the street, none in the junction ({inJ}), poles off the carriageway ({onRoad})");
            int inward = 0; var ln = lm.normals; var lt = lm.triangles;
            for (int i = 0; i < lt.Length; i += 3) { var c = Vector3.Cross(lv[lt[i + 1]] - lv[lt[i]], lv[lt[i + 2]] - lv[lt[i]]); if (Vector3.Dot(c, ln[lt[i]]) < 0) inward++; }
            Check(inward == 0, $"lamps: box faces wind with their normals ({inward} flipped)");

            // 앞마당: 집은 보도에서 3.5m 물러나도 도로에 닿음
            var yw = Flat(); yw.Roads.Add(main); var house = new Bld { kind = BldKind.House, w = 10, d = 10, floors = 2 }; yw.Place(house, new Vector2(10, 20));
            float gap = Mathf.Abs(house.c.y) - house.d / 2 - Rules.RoadOuter(RoadKind.Street);
            Check(Mathf.Abs(gap - 3.5f) < .05f && yw.Connected(house), $"lot: house sits 3.5m back from the sidewalk ({gap:0.00}) and still connects");
            var lot = new MeshKit(BuildingMesh.LotSubs); BuildingMesh.FillLot(lot, house); var lotM = lot.Build("lot");
            Check(lotM.bounds.min.z > -house.d / 2 - 3.5f - .01f, $"lot: yard stays off the sidewalk (front {lotM.bounds.min.z:0.00})");

            // 밤: 창 불빛·가로등이 밤에만
            var nv = new CityView(Flat(), null); var glass = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.name == "bld-glass");
            Look.SetNight(1); var on = glass.GetColor("_EmissionColor"); Look.SetNight(0); var off = glass.GetColor("_EmissionColor");
            Check(on.maxColorComponent > .5f && off.maxColorComponent < .01f, $"night: windows glow only at night ({on.maxColorComponent:0.00} / {off.maxColorComponent:0.00})");
            Object.DestroyImmediate(GameObject.Find("City"));
        }

        static void PlaceTests()
        {
            // 건물 테마 시안 4개: 모두 만들어지고 높이·바닥이 맞음
            for (int th = 0; th < 4; th++)
            {
                BuildingMesh.Theme = th; int bad = 0;
                foreach (BldKind k in System.Enum.GetValues(typeof(BldKind)))
                {
                    var b = new Bld { kind = k, w = 14, d = 12, floors = Mathf.Min(4, Rules.MaxFloors(k)), seed = 5 };
                    var m = BuildingMesh.Make(b); var pal = BuildingMesh.Colors(b);
                    if (m.vertexCount == 0 || m.bounds.max.y < Rules.Height(b) - .01f || m.bounds.max.y > Rules.Height(b) + 9 || Mathf.Abs(m.bounds.size.x - 14) > 3 || Mathf.Abs(m.bounds.size.z - 12) > 5 || pal.wall.a < .99f) bad++;
                    Object.DestroyImmediate(m);
                }
                Check(bad == 0, $"theme {th} ({BuildingMesh.ThemeNames[th]}): every kind builds with the right size");
            }
            BuildingMesh.Theme = 0;
            // 건물 모양 만들기가 모든 종류·크기에서 터지지 않고, 높이가 층수와 맞음
            foreach (BldKind k in System.Enum.GetValues(typeof(BldKind)))
                foreach (var (wd, dd, f) in new[] { (6f, 6f, 1), (12f, 10f, 3), (40f, 16f, 6), (80f, 36f, Rules.MaxFloors(k)) })
                {
                    var b = new Bld { kind = k, w = wd, d = dd, floors = Mathf.Min(f, Rules.MaxFloors(k)), seed = 9 };
                    var m = BuildingMesh.Make(b);
                    Check(m.vertexCount > 0 && m.bounds.max.y >= Rules.Height(b) - .01f && m.bounds.max.y < Rules.Height(b) + 9, $"mesh: {k} {wd}x{dd} {b.floors}F height {m.bounds.max.y:0.0}");
                    Check(Mathf.Abs(m.bounds.size.x - wd) < 3 && Mathf.Abs(m.bounds.size.z - dd) < 5, $"mesh: {k} footprint {m.bounds.size.x:0.0}x{m.bounds.size.z:0.0}");
                }
            PartsTests();
        }

        // 부품 조합: 같은 크기 건물도 씨앗마다 지붕·후퇴·발코니·돌출창·탑이 갈리고, 어떤 조합이든 크기·높이 안에 들고, 먼 모양(LOD)과 키가 맞음
        static void PartsTests()
        {
            var roofs = new int[4]; int set = 0, bal = 0, bayw = 0, tow = 0, bad = 0, lodBad = 0; long vOn = 0, vOff = 0; const int N = 300;
            for (int th = 0; th < 4; th++)
            {
                BuildingMesh.Theme = th;
                for (int i = 0; i < N; i++)
                    foreach (var b in new[] { new Bld { kind = BldKind.House, w = 10, d = 10, floors = 3, seed = 1000 + i }, new Bld { kind = BldKind.Shop, w = 24, d = 12, floors = 3, seed = 2000 + i }, new Bld { kind = BldKind.Office, w = 20, d = 16, floors = 9, seed = 3000 + i }, new Bld { kind = BldKind.House, w = 22, d = 10, floors = 2, seed = 4000 + i } })
                    {
                        var st = BuildingMesh.StyleOf(b);
                        if (th == 0) { roofs[(int)st.roof]++; if (st.setFloors > 0) set++; if (st.balcony) bal++; if (st.bayWin) bayw++; if (st.tower) tow++; }
                        var m = BuildingMesh.Make(b);
                        if (m.vertexCount == 0 || m.bounds.max.y < Rules.Height(b) - .01f || m.bounds.max.y > Rules.Height(b) + 9 || Mathf.Abs(m.bounds.size.x - b.w) > 3 || Mathf.Abs(m.bounds.size.z - b.d) > 5 || m.bounds.min.y < -.01f) bad++;
                        var sk = new MeshKit(BuildingMesh.Subs); BuildingMesh.FillSimple(sk, b); var sm = sk.Build("s");
                        // 먼 모양의 키·폭 차이가 부품 없던 예전 차이(옥상 설비·굴뚝 몫)보다 1m 넘게 벌어지면 안 됨
                        BuildingMesh.Parts = false; var o0 = BuildingMesh.Make(b); var ok = new MeshKit(BuildingMesh.Subs); BuildingMesh.FillSimple(ok, b); var o1 = ok.Build("o"); BuildingMesh.Parts = true;
                        float gapNow = Mathf.Abs(sm.bounds.max.y - m.bounds.max.y) + Mathf.Abs(sm.bounds.size.x - m.bounds.size.x), gapOld = Mathf.Abs(o1.bounds.max.y - o0.bounds.max.y) + Mathf.Abs(o1.bounds.size.x - o0.bounds.size.x);
                        if (gapNow > gapOld + 1f) { lodBad++; if (lodBad < 4) Debug.Log($"HCLOD {b.kind} th{th} seed{b.seed} roof {st.roof} set {st.setFloors} tower {st.tower} gap {gapNow:0.0} vs {gapOld:0.0}"); }
                        Object.DestroyImmediate(o0); Object.DestroyImmediate(o1);
                        if (th == 0 && i < 60) { vOn += m.vertexCount; BuildingMesh.Parts = false; var m0 = BuildingMesh.Make(b); vOff += m0.vertexCount; Object.DestroyImmediate(m0); BuildingMesh.Parts = true; }
                        Object.DestroyImmediate(m); Object.DestroyImmediate(sm);
                    }
            }
            BuildingMesh.Theme = 0;
            Debug.Log($"HCPARTS roofs side {roofs[0]} front {roofs[1]} hip {roofs[2]} flat {roofs[3]} · setback {set} · balcony {bal} · bay {bayw} · tower {tow} · verts {vOff} -> {vOn} ({(float)vOn / vOff:0.00}x)");
            Check(roofs[1] > N / 10 && roofs[2] > N / 20 && roofs[0] > N / 4, "parts: houses get side, front and hip roofs");
            Check(set > N / 5 && bal > N / 5 && bayw > N / 10 && tow > N / 10, "parts: setbacks, balconies, bay windows and towers all appear");
            Check(bad == 0, $"parts: every combination stays inside its box and height ({bad} bad)");
            Check(lodBad == 0, $"parts: far mesh matches near silhouette ({lodBad} bad)");
            Check(vOn < vOff * 1.8f, "parts: vertex cost stays under 1.8x");
            // 예전 모양 스위치: 끄면 부품이 하나도 없음
            BuildingMesh.Parts = false; var s0 = BuildingMesh.StyleOf(new Bld { kind = BldKind.Office, w = 24, d = 16, floors = 9, seed = 3 }); BuildingMesh.Parts = true;
            Check(s0.setFloors == 0 && !s0.tower && !s0.balcony && s0.roof == BuildingMesh.RoofKind.Flat, "parts: &parts=0 gives the old plain look");
            // 넓은 줄집·가게에는 모임지붕·경사지붕이 안 씌워짐 (창고처럼 보임)
            int wideBad = 0;
            for (int i = 0; i < 300; i++)
            {
                if (BuildingMesh.StyleOf(new Bld { kind = BldKind.House, w = 30, d = 10, floors = 2, seed = i }).roof == BuildingMesh.RoofKind.Hip) wideBad++;
                if (BuildingMesh.StyleOf(new Bld { kind = BldKind.Shop, w = 24, d = 12, floors = 2, seed = i }).roof != BuildingMesh.RoofKind.Flat) wideBad++;
            }
            Check(wideBad == 0, $"parts: long row houses and wide shops keep plain roofs ({wideBad})");
            // 동네 기운: 이웃집(15m)끼리 지붕 색이 같은 비율이 동네 기운을 켜면 확 오름, 색 종류는 그대로
            for (int th = 0; th < 4; th += 3)
            {
                BuildingMesh.Theme = th; float[] same = new float[2];
                for (int on = 0; on < 2; on++)
                {
                    BuildingMesh.Districts = on == 1; int pairs = 0, eq = 0;
                    for (int gx = 0; gx < 40; gx++) for (int gz = 0; gz < 40; gz++)
                        {
                            var a = new Bld { kind = BldKind.House, c = new Vector2(gx * 15 - 300, gz * 15 - 300), seed = (int)((gx * 73856093u ^ gz * 19349663u) & 0x7fffffff) };
                            var b = new Bld { kind = BldKind.House, c = a.c + new Vector2(15, 0), seed = (int)(((uint)a.seed * 2654435761u) & 0x7fffffff) };
                            pairs++; if (BuildingMesh.Colors(a).roof == BuildingMesh.Colors(b).roof) eq++;
                        }
                    same[on] = (float)eq / pairs;
                }
                BuildingMesh.Districts = true;
                Debug.Log($"HCDISTRICT theme {th} neighbour same roof {same[0]:P0} -> {same[1]:P0}");
                Check(same[1] > same[0] + .15f, $"district: neighbours share roof colour more (theme {th}: {same[0]:P0} -> {same[1]:P0})");
            }
            BuildingMesh.Theme = 0;
        }
    }
}
#endif
