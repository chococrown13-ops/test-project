// 도시 데이터: 도로(중심선), 건물(돌린 상자 + 층), 나무, 땅 칠(종류 지도), 돈·날짜. 화면과 따로라 시험에서 그대로 씀.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace HandCity
{
    public enum RoadKind { Street, Avenue, Path, Highway }   // 저장은 숫자: 뒤에만 덧붙임
    public enum BldKind { House, Shop, Office, Park, School }   // 저장은 숫자: 뒤에만 덧붙임 (공원·학교 2026-12-19)
    public enum Ground : byte { Grass, Sand, Rock, Water }

    /// <summary>도로: 중심선 점들. 점의 y = 땅에서 높이 (고가·다리, 2026-12-18부터. 옛 저장은 모두 0).</summary>
    [Serializable] public class Road { public int id; public RoadKind kind; public List<Vector3> pts = new(); }
    [Serializable] public class Bld { public int id; public BldKind kind; public Vector2 c; public float yaw, w = 10, d = 10; public int floors = 2, seed; }

    public static class Rules
    {
        public const int Size = 1024;           // 땅 한 변 (m), 가운데가 (0,0)
        public const float Half = Size / 2f;
        // 고속도로: 편도 2차로(3.5m) + 갓길 3m + 안쪽 여유 .75m, 가운데 분리대 1m → 차도 21m, 양옆 방호벽
        public static float RoadWidth(RoadKind k) => k switch { RoadKind.Avenue => 14f, RoadKind.Path => 3f, RoadKind.Highway => 21f, _ => 8f };
        public static float RoadOuter(RoadKind k) => RoadWidth(k) / 2 + k switch { RoadKind.Path => 0, RoadKind.Highway => .5f, _ => 2.2f };   // 보도·방호벽까지
        public static int RoadCostPerM(RoadKind k) => k switch { RoadKind.Avenue => 70, RoadKind.Path => 8, RoadKind.Highway => 160, _ => 40 };
        public static string Name(RoadKind k) => k switch { RoadKind.Avenue => "대로", RoadKind.Path => "산책로", RoadKind.Highway => "고속도로", _ => "거리" };
        /// <summary>꺾인 곳 원호 반지름. 고속도로는 사진 속 나들목처럼 크게.</summary>
        public static float CurveRadius(RoadKind k) => k == RoadKind.Highway ? 70f : k == RoadKind.Path ? 4f : RoadOuter(k) + 3;
        // 높이: 다른 도로 위로 넘을 때 높이와 오르내리는 기울기
        public const float Clear = 7f;          // 다리 높이 (밑으로 차가 지나감)
        public static float Slope(RoadKind k) => k == RoadKind.Highway ? .05f : .07f;
        public static string Name(BldKind k) => k switch { BldKind.Shop => "상점", BldKind.Office => "사무실", BldKind.Park => "공원", BldKind.School => "학교", _ => "주택" };
        public static bool Service(BldKind k) => k is BldKind.Park or BldKind.School;
        /// <summary>공원·학교가 닿는 거리 (건물 가운데에서 집 가운데까지, m).</summary>
        public static float Reach(BldKind k) => k == BldKind.School ? 160 : k == BldKind.Park ? 90 : 0;
        public const int ServiceBonus = 4;      // 공원·학교 하나씩 닿는 주민 한 명당 달마다 더 내는 세금
        public static int MaxFloors(BldKind k) => k switch { BldKind.Office => 14, BldKind.Shop => 5, BldKind.Park => 1, BldKind.School => 4, _ => 6 };
        public static float FloorH(BldKind k) => k == BldKind.Office ? 3.6f : 3.2f;
        public static float GroundH(BldKind k) => k switch { BldKind.House => 3.4f, BldKind.Park => .3f, _ => 4.2f };
        public const float MinSide = 6, MaxW = 80, MaxD = 36;
        /// <summary>깊이 한도: 공원·학교는 운동장·산책길이 들어가게 60m까지 (학교 44×40이 "너무 커요"로 막혔음, 2026-12-19).</summary>
        public static float MaxDOf(BldKind k) => Service(k) ? 60 : MaxD;
        /// <summary>새로 놓을 때 상자 크기 (가로, 깊이, 층).</summary>
        public static (float w, float d, int f) DefaultSize(BldKind k) => k switch
        { BldKind.House => (8, 10, 3), BldKind.Shop => (12, 10, 2), BldKind.Office => (12, 16, 5), BldKind.Park => (34, 28, 1), _ => (44, 40, 3) };
        public static int CostPerM2(BldKind k) => k switch { BldKind.Office => 9, BldKind.Shop => 7, BldKind.Park => 3, BldKind.School => 8, _ => 5 };
        /// <summary>건물 한 채 달마다 유지비. 공원은 넓이, 학교는 기본 + 넓이.</summary>
        public static int Upkeep(Bld b) => b.kind switch { BldKind.Park => 10 + Mathf.RoundToInt(b.w * b.d / 60f), BldKind.School => 150 + Mathf.RoundToInt(Area(b) / 25f) + Mathf.RoundToInt(b.w * (b.d - SchoolBodyD(b)) / 100f), _ => 6 };
        public const int TreeCost = 15;
        public const float Access = 14f;        // 건물 앞이 도로에서 이만큼 안이면 도로에 닿음

        public static float Area(Bld b) => b.w * (b.kind == BldKind.School ? SchoolBodyD(b) : b.d) * b.floors;
        /// <summary>학교 건물 깊이: 대지가 28m 넘게 깊으면 뒤쪽 16m(또는 45%)만 건물, 앞은 운동장.</summary>
        public static float SchoolBodyD(Bld b) => b.d >= 28 ? Mathf.Min(16, b.d * .45f) : b.d;
        /// <summary>도로 보도에서 건물 앞면까지 (집은 앞마당, 2026-12-18 대지 꾸미기).</summary>
        public static float Setback(BldKind k) => k switch { BldKind.House => 3.5f, BldKind.School => 3f, BldKind.Park => 0, _ => .6f };
        public static int Residents(Bld b) => b.kind == BldKind.House ? Mathf.Max(1, Mathf.RoundToInt(Area(b) / 32f)) : b.kind == BldKind.Shop && b.floors > 1 ? Mathf.RoundToInt(b.w * b.d * (b.floors - 1) / 40f) : 0;
        public static int Jobs(Bld b) => b.kind switch { BldKind.Office => Mathf.RoundToInt(Area(b) / 22f), BldKind.Shop => Mathf.Max(1, Mathf.RoundToInt(b.w * b.d / 25f)), BldKind.School => Mathf.RoundToInt(Area(b) / 60f), _ => 0 };   // 학교 선생님은 업무 일자리로 셈
        public static int Cost(Bld b) => Mathf.RoundToInt(Area(b) * CostPerM2(b.kind) / 10f) * 10;
        public static float Height(Bld b) => GroundH(b.kind) + FloorH(b.kind) * (b.floors - 1);
    }

    /// <summary>주거·상업·업무 수요 (2026-12-19). 사람은 일자리가 있어야 이사 오고, 상점은 손님(주민)이, 사무실은 일할 사람이 있어야 참.
    /// 막대 값 -1~1: +면 더 지어 달라는 뜻, -면 지은 게 남음.</summary>
    public struct Demand
    {
        public const int Base = 60;             // 일자리 없이도 오는 사람 (처음 집 몇 채)
        public const float Work = .6f;          // 주민 중 일하는 사람
        public const float Shop = .12f;         // 주민 한 명당 상점 일자리 (손님이 받쳐 주는 만큼)
        public int Homes, Pop, ShopJobs, ShopFilled, OfficeJobs, OfficeFilled;
        public int ParkHomes, SchoolHomes, Bonus;      // 공원·학교가 닿는 집 칸, 그 덕에 더 내는 세금
        public float Fill => Homes > 0 ? (float)Pop / Homes : 0;   // 집이 찬 비율 (모든 집이 같은 비율로 참)
        public float R, C, O;
        public int Vacant => Homes - Pop;
        public static Demand Of(int homes, int shopJobs, int officeJobs)
        {
            var d = new Demand { Homes = homes, ShopJobs = shopJobs, OfficeJobs = officeJobs };
            float want = Base + (shopJobs + officeJobs) / Work;                  // 일자리가 부르는 사람
            d.Pop = Mathf.Min(homes, Mathf.RoundToInt(want));
            float shopWant = d.Pop * Shop, workers = d.Pop * Work;
            d.ShopFilled = Mathf.Min(shopJobs, Mathf.RoundToInt(shopWant));
            d.OfficeFilled = Mathf.Min(officeJobs, Mathf.Max(0, Mathf.RoundToInt(workers - d.ShopFilled)));
            float officeWant = workers - Mathf.Min(shopJobs, shopWant);
            d.R = Mathf.Clamp((want - homes) / Mathf.Max(homes, 100), -1, 1);
            d.C = Mathf.Clamp((shopWant - shopJobs) / Mathf.Max(shopWant, 8), -1, 1);
            d.O = Mathf.Clamp((officeWant - officeJobs) / Mathf.Max(officeWant, 20), -1, 1);
            return d;
        }
    }

    public class World
    {
        public List<Road> Roads = new();
        public List<Bld> Blds = new();
        public List<Vector4> Trees = new();    // x, z, 크기, 돌림
        public byte[] Paint = new byte[Rules.Size * Rules.Size];
        public long Money = 150000;
        public int Day;                        // 0부터, 한 달 30일
        public int NextId = 1;
        public string Name = "내 손안의 도시";

        // ---- 땅
        public static int Px(float x) => Mathf.Clamp(Mathf.FloorToInt(x + Rules.Half), 0, Rules.Size - 1);
        public Ground At(float x, float z) => (Ground)Paint[Px(z) * Rules.Size + Px(x)];
        public bool WetNear(Vector2 p, float r)
        {
            for (float dx = -r; dx <= r; dx += Mathf.Max(1, r / 3)) for (float dz = -r; dz <= r; dz += Mathf.Max(1, r / 3)) if (At(p.x + dx, p.y + dz) == Ground.Water) return true;
            return false;
        }
        public static bool Inside(Vector2 p, float pad = 4) => Mathf.Abs(p.x) < Rules.Half - pad && Mathf.Abs(p.y) < Rules.Half - pad;

        // ---- 통계
        /// <summary>도로에 닿은 집 자리 수 (주민이 살 수 있는 최대).</summary>
        public int Residents { get { Stats(); return residents; } }
        /// <summary>도로에 닿은 일자리 수 (상점 + 사무실).</summary>
        public int Jobs { get { Stats(); return jobs; } }
        /// <summary>수요: 실제로 사는 사람·채운 일자리와 무엇이 모자란지 (2026-12-19). 저장하지 않고 건물에서 매번 셈.</summary>
        public Demand D { get { Stats(); return demand; } }
        public float RoadLength { get { float s = 0; foreach (var r in Roads) if (r.kind != RoadKind.Path) s += Geo.Length(r.pts); return s; } }
        public string Date => $"{Day / 360 + 1}년 {Day / 30 % 12 + 1}월 {Day % 30 + 1}일";

        /// <summary>건물 앞면 가운데가 차 다니는 도로 가까이 있는지.</summary>
        public bool Connected(Bld b) { Index(); return Reaches(b); }
        bool Reaches(Bld b)
        {
            var front = Geo.FromLocal(new Vector2(0, -b.d / 2), b.c, b.yaw);
            foreach (var r in roadGrid.Query(Grid<Road>.Around(front, 1), roadHits))
            {
                if (r.kind == RoadKind.Path || r.kind == RoadKind.Highway) continue;   // 고속도로엔 집 앞 출입이 없음
                var q = Geo.Closest(r.pts, Geo.Up(front), out float dist, out _);
                if (q.y < 1 && dist < Rules.Access + Rules.RoadWidth(r.kind) / 2) return true;   // 다리 위에서는 못 들어감
            }
            return false;
        }

        // ---- 빠른 찾기 (2026-12-18, 10만 명 시험): 도로·건물을 32m 칸에 넣어 둠. 목록을 직접 고쳐도 지문이 바뀌면 다시 만듦.
        // 도로 칸은 가장자리에서 Pad(30m)까지 넣음: 건물 연결(14m+차도 반폭)·줄 맞춤(34m 안, 칸 셋을 봄)·겹침 검사가 모두 이 안.
        const float Pad = 30;
        [NonSerialized] readonly Grid<Road> roadGrid = new();
        [NonSerialized] readonly Grid<Bld> bldGrid = new();
        [NonSerialized] readonly List<Road> roadHits = new();
        [NonSerialized] readonly List<Bld> bldHits = new();
        [NonSerialized] long roadFp = -1, bldFp = -1, statFp = -1;
        [NonSerialized] object roadList, bldList;
        [NonSerialized] int residents, jobs, shopJobs;
        [NonSerialized] Demand demand;
        [NonSerialized] readonly List<Bld> svc = new();

        /// <summary>도로 지문: 목록·개수·점 수·끝점이 바뀌면 달라짐.</summary>
        long RoadPrint()
        {
            long h = Roads.Count * 1000003L + (roadList == Roads ? 0 : 7);
            foreach (var r in Roads) { h = h * 31 + r.id * 17 + r.pts.Count + (int)r.kind * 5; if (r.pts.Count > 0) h += (long)(r.pts[0].x * 10) * 3 + (long)(r.pts[0].z * 10) * 11 + (long)(r.pts[^1].x * 10) * 13 + (long)(r.pts[^1].z * 10) * 7; }
            return h;
        }
        long BldPrint()
        {
            long h = Blds.Count * 1000003L + (bldList == Blds ? 0 : 7);
            foreach (var b in Blds) h = h * 31 + b.id * 13 + b.floors * 7 + (long)(b.w * 10) + (long)(b.d * 10) * 3 + (long)(b.c.x * 10) * 5 + (long)(b.c.y * 10) * 11 + (int)b.kind + (long)(b.yaw * 10);
            return h;
        }
        void Index()
        {
            long rp = RoadPrint(); if (rp != roadFp || roadList != Roads) { roadGrid.Clear(); foreach (var r in Roads) if (r.pts.Count > 0) roadGrid.Insert(r, Grid<Road>.Bounds(r.pts, Pad)); roadFp = rp; roadList = Roads; }
            long bp = BldPrint(); if (bp != bldFp || bldList != Blds) { bldGrid.Clear(); foreach (var b in Blds) bldGrid.Insert(b, Grid<Bld>.Bounds(b)); bldFp = bp; bldList = Blds; }
        }
        /// <summary>사각형 근처(Pad 안)를 지나는 도로. 다음 호출 전까지만 씀.</summary>
        public List<Road> RoadsNear(Rect r) { Index(); return roadGrid.Query(r, roadHits); }
        public List<Bld> BldsNear(Rect r) { Index(); return bldGrid.Query(r, bldHits); }
        void Stats()
        {
            Index(); long fp = roadFp * 7919 + bldFp; if (fp == statFp) return;
            residents = jobs = shopJobs = 0;
            foreach (var b in Blds) if (Reaches(b)) { residents += Rules.Residents(b); jobs += Rules.Jobs(b); if (b.kind == BldKind.Shop) shopJobs += Rules.Jobs(b); }
            demand = Demand.Of(residents, shopJobs, jobs - shopJobs);
            // 공원·학교가 닿는 집 (2026-12-19): 사는 사람 비율만큼 세금을 더 냄
            svc.Clear(); foreach (var b in Blds) if (Rules.Service(b.kind) && Reaches(b)) svc.Add(b);
            if (svc.Count > 0)
            {
                foreach (var b in Blds)
                {
                    if (b.kind != BldKind.House || !Reaches(b)) continue;
                    bool park = false, school = false;
                    foreach (var s in svc) { float r = Rules.Reach(s.kind); if ((s.c - b.c).sqrMagnitude < r * r) { if (s.kind == BldKind.Park) park = true; else school = true; } }
                    int n = Rules.Residents(b); if (park) demand.ParkHomes += n; if (school) demand.SchoolHomes += n;
                }
                demand.Bonus = Mathf.RoundToInt(demand.Fill * (demand.ParkHomes + demand.SchoolHomes) * Rules.ServiceBonus);
            }
            statFp = fp;
        }

        /// <summary>한 달 결산: 세금 - 유지비. 돌려준 값은 이번 달 수지.</summary>
        /// <summary>Day가 막 30의 배수가 됐을 때 결산하는 달 (1~12).</summary>
        public static int SettledMonth(int day) => (day - 1) / 30 % 12 + 1;
        public int MonthTax() { var d = D; return d.Pop * 14 + d.Bonus + (d.ShopFilled + d.OfficeFilled) * 18; }   // 사는 사람·채운 일자리만 (빈집·빈 사무실은 세금 없음)
        public int MonthUpkeep() { int u = Mathf.RoundToInt(RoadLength * 0.6f) + Trees.Count / 50; foreach (var b in Blds) u += Rules.Upkeep(b); return u; }
        public int EndMonth() { int n = MonthTax() - MonthUpkeep(); Money += n; return n; }

        /// <summary>건물을 가장 가까운 땅 위 도로에 줄 맞춤: 앞(-z)이 도로를 봄.
        /// 누른 자리가 다른 도로(교차로 모퉁이)·이웃 건물과 겹치면 도로를 따라 가장 가까운 빈자리로 미끄러지고,
        /// 굽은 도로 안쪽이면 조금 뒤로 물러남. 이웃이 4m 안이면 일정한 틈(BldGap)으로 붙임 (2026-12-19 직접 해 보기).</summary>
        public void Place(Bld b, Vector2 p, int ignoreId = -1)
        {
            var near = new List<(float d, Road r, Vector3 q, int seg)>();
            foreach (var r in RoadsNear(Grid<Road>.Around(p, 34 - Pad + 1)))
            {
                if (r.kind is RoadKind.Path or RoadKind.Highway) continue;   // 고속도로·산책로 옆에는 줄 맞추지 않음
                var c = Geo.Closest(r.pts, Geo.Up(p), out float d, out int s);
                if (d < 34 && c.y < 1) near.Add((d, r, c, s));
            }
            if (near.Count == 0) { b.c = p; return; }
            near.Sort((x, y) => x.d.CompareTo(y.d));
            Vector2 c0 = default; float y0 = 0;
            for (int i = 0; i < near.Count; i++)
            {
                var (_, best, q, seg) = near[i];
                var t0 = Geo.Tangent(best.pts, seg); var tf = new Vector2(t0.x, t0.z);
                var toP = p - Geo.Flat(q); float side = tf.x * toP.y - tf.y * toP.x >= 0 ? 1 : -1;   // 도로 왼쪽(+)·오른쪽(-)
                SnapOn(b, best, p, side, 0);
                if (i == 0) { c0 = b.c; y0 = b.yaw; }
                if (Free(b, ignoreId) && !Across(p, b.c)) { Abut(b, best, p, tf, side, ignoreId); return; }
                // 이 도로를 따라 가장 가까운 빈자리 (모퉁이·이웃), 굽은 안쪽이면 조금 뒤로
                float lim = b.w + 12;
                var cands = new List<(float cost, float s, float push)>();
                for (float s = 0; s <= lim; s += .5f) for (int k = 0; k <= 3; k++) { cands.Add((s + 1.5f * k, s, k)); if (s > 0) cands.Add((s + 1.5f * k, -s, k)); }
                cands.Sort((x, y) => x.cost.CompareTo(y.cost));
                foreach (var (_, s, push) in cands)
                    if (SnapOn(b, best, p + tf * s, side, push, s != 0) && Free(b, ignoreId) && !Across(p, b.c)) return;
            }
            b.c = c0; b.yaw = y0;   // 어느 도로 옆에도 빈자리가 없음: 가장 가까운 도로 옆 그대로 (빨간 상자로 이유를 보여 줌)
        }

        /// <summary>누른 곳에서 건물 가운데까지 가는 길에 땅 위 도로를 건너는지 (길 건너편으로 옮기지 않음).</summary>
        bool Across(Vector2 a, Vector2 c)
        {
            var box = Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
            foreach (var r in RoadsNear(box))
            {
                if (r.kind is RoadKind.Path) continue;
                for (int i = 0; i < r.pts.Count - 1; i++)
                    if (r.pts[i].y < 1 && Geo.SegCross(a, c, Geo.Flat(r.pts[i]), Geo.Flat(r.pts[i + 1]), out _, out _)) return true;
            }
            return false;
        }

        /// <summary>건물 사이 틈: 집은 옆마당 1.5m, 상점·사무실은 벽을 붙여 0.5m.</summary>
        public static float BldGap(BldKind k) => k is BldKind.House or BldKind.Park or BldKind.School ? 1.5f : .5f;

        /// <summary>도로 r에서 p와 가장 가까운 곳 옆(side 쪽)에 놓음. 다리 위거나 도로 끝을 넘어가면 false.</summary>
        bool SnapOn(Bld b, Road r, Vector2 p, float side, float push, bool slid = false)
        {
            var q = Geo.Closest(r.pts, Geo.Up(p), out _, out int seg);
            if (q.y >= 1) return false;
            var t = Geo.Tangent(r.pts, seg);
            var a = Geo.Flat(r.pts[0]); var e = Geo.Flat(r.pts[^1]); var fq = Geo.Flat(q);
            if (slid && (Vector2.Distance(fq, a) < .01f || Vector2.Distance(fq, e) < .01f)) return false;   // 미끄러져 도로 끝을 돌아가지 않음
            var n = new Vector2(-t.z, t.x) * side;   // 도로 옆 방향 (건물 쪽)
            b.yaw = Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg;
            b.c = fq + n * (Rules.RoadOuter(r.kind) + Rules.Setback(b.kind) + push + b.d / 2);
            return true;
        }

        /// <summary>도로·다른 건물(틈 포함)과 겹치지 않는지.</summary>
        bool Free(Bld b, int ignoreId)
        {
            foreach (var r in RoadsNear(Grid<Bld>.Bounds(b))) if (Geo.LineHitsBox(r.pts, Rules.RoadOuter(r.kind) - .3f, b.c, b.yaw, b.w, b.d)) return false;
            float g = BldGap(b.kind);
            foreach (var o in BldsNear(Grid<Bld>.Bounds(b)))
                if (o.id != ignoreId && !Skip.Contains(o.id) && Geo.BoxesOverlap(b.c, b.yaw, b.w + 2 * g, b.d, o.c, o.yaw, o.w, o.d)) return false;
            return true;
        }

        /// <summary>도로를 따라 4m 안에 이웃 건물이 있으면 틈만 남기고 붙임.</summary>
        void Abut(Bld b, Road r, Vector2 p, Vector2 tf, float side, int ignoreId)
        {
            var c0 = b.c; float y0 = b.yaw; float bestS = 0;
            foreach (float dir in new[] { 1f, -1f })
                for (int k = 1; k <= 16; k++)
                {
                    float s = dir * .25f * k;
                    bool ok = SnapOn(b, r, p + tf * s, side, 0, true) && Free(b, ignoreId);
                    if (ok) continue;
                    // 막힘: 건물 때문일 때만 붙임 (도로 쪽으로는 끌려가지 않음)
                    bool byBld = false; float g = BldGap(b.kind);
                    foreach (var o in BldsNear(Grid<Bld>.Bounds(b))) if (o.id != ignoreId && !Skip.Contains(o.id) && Geo.BoxesOverlap(b.c, b.yaw, b.w + 2 * g, b.d, o.c, o.yaw, o.w, o.d)) byBld = true;
                    if (byBld && k > 1 && (bestS == 0 || Mathf.Abs(s) < Mathf.Abs(bestS))) bestS = s - dir * .25f;
                    break;
                }
            if (bestS != 0) SnapOn(b, r, p + tf * bestS, side, 0); else { b.c = c0; b.yaw = y0; }
        }

        // ---- 놓기 검사
        public string CheckBld(Bld b, int ignoreId = -1)
        {
            if (b.w < Rules.MinSide - .01f || b.d < Rules.MinSide - .01f) return "너무 작아요";
            if (b.w > Rules.MaxW + .01f || b.d > Rules.MaxDOf(b.kind) + .01f) return "너무 커요";
            foreach (var corner in Geo.Corners(b.c, b.yaw, b.w, b.d)) if (!Inside(corner)) return "땅 밖이에요";
            // 바닥 전체를 2m 간격으로 봄 (모서리만 보면 작은 연못·강 위에 지어졌음: 2026-12-18 검토)
            int nx = Mathf.CeilToInt(b.w / 2), nz = Mathf.CeilToInt(b.d / 2);
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++)
                {
                    var q = Geo.FromLocal(new Vector2(-b.w / 2 + b.w * i / nx, -b.d / 2 + b.d * j / nz), b.c, b.yaw);
                    if (At(q.x, q.y) == Ground.Water) return "물 위에는 못 지어요";
                }
            foreach (var r in RoadsNear(Grid<Bld>.Bounds(b))) if (Geo.LineHitsBox(r.pts, Rules.RoadOuter(r.kind) - .3f, b.c, b.yaw, b.w, b.d)) return "도로와 겹쳐요";
            foreach (var o in BldsNear(Grid<Bld>.Bounds(b))) if (o.id != ignoreId && !Skip.Contains(o.id) && Geo.BoxesOverlap(b.c, b.yaw, b.w, b.d, o.c, o.yaw, o.w, o.d)) return "다른 건물과 겹쳐요";
            return null;
        }

        /// <summary>고치는 중 합치려고 고른 건물: 겹침 검사에서 빼고 봄 (확정하면 지워짐). 저장하지 않음.</summary>
        [System.NonSerialized] public readonly HashSet<int> Skip = new();

        // ---- 건물 합치기: 같은 방향으로 옆에 붙은 건물 둘을 한 채로
        public const float MergeGap = 3, MergeFront = 1.5f, MergeYaw = 3;

        /// <summary>a 옆의 o를 합친 모양 (a의 방향·앞면·종류를 따름). 못 합치면 null과 이유.</summary>
        public static Bld Merged(Bld a, Bld o, out string why)
        {
            why = null;
            if (Mathf.Abs(Mathf.DeltaAngle(a.yaw, o.yaw)) > MergeYaw) { why = "방향이 달라요"; return null; }
            var l = Geo.ToLocal(o.c, a.c, a.yaw);
            float aFront = -a.d / 2, oFront = l.y - o.d / 2;   // 앞면(도로 쪽)은 로컬 -z
            if (Mathf.Abs(aFront - oFront) > MergeFront) { why = "앞줄이 안 맞아요"; return null; }
            float gap = Mathf.Abs(l.x) - (a.w + o.w) / 2;
            if (gap > MergeGap || gap < -.5f) { why = "옆에 붙어 있지 않아요"; return null; }
            float x0 = Mathf.Min(-a.w / 2, l.x - o.w / 2), x1 = Mathf.Max(a.w / 2, l.x + o.w / 2);
            float z0 = aFront, z1 = Mathf.Max(a.d / 2, l.y + o.d / 2);
            var m = new Bld { id = a.id, kind = a.kind, seed = a.seed, yaw = a.yaw, w = x1 - x0, d = z1 - z0, floors = Mathf.Max(a.floors, o.floors) };
            m.c = Geo.FromLocal(new Vector2((x0 + x1) / 2, (z0 + z1) / 2), a.c, a.yaw);
            if (m.w > Rules.MaxW + .01f || m.d > Rules.MaxDOf(m.kind) + .01f) { why = "합치면 너무 커요"; return null; }
            m.floors = Mathf.Min(m.floors, Rules.MaxFloors(m.kind));
            return m;
        }

        /// <summary>a와 합칠 수 있는 가장 가까운 이웃 (skip·ignoreId는 뺌).</summary>
        public Bld MergeCandidate(Bld a, int ignoreId = -1)
        {
            Bld best = null; float bd = float.MaxValue;
            foreach (var o in BldsNear(Grid<Bld>.Bounds(a, MergeGap + 2)))
            {
                if (o.id == a.id || o.id == ignoreId || Skip.Contains(o.id) || Merged(a, o, out _) == null) continue;
                float d = Vector2.Distance(a.c, o.c); if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        public string CheckRoad(List<Vector3> pts, RoadKind kind)
        {
            if (pts.Count < 2 || Geo.Length(pts) < 6) return "너무 짧아요";
            foreach (var p in pts) { if (!Inside(Geo.Flat(p), 8)) return "땅 밖이에요"; if (At(p.x, p.z) == Ground.Water && p.y < 3) return "물을 건너기엔 다리 놓을 거리가 모자라요"; }
            float half = Rules.RoadOuter(kind);
            foreach (var b in Blds) if (Geo.LineHitsBox(pts, half - .3f, b.c, b.yaw, b.w, b.d)) return "건물과 겹쳐요";
            return RoadOverlap(pts, kind);
        }

        /// <summary>도로가 스스로 겹치거나, 다른 도로와 비스듬히 너무 길게 붙어 가면 안 됨 (교차로로 나눌 수 없어 깨져 보임).
        /// 25도보다 크게 엇갈리거나 끝이 붙는 건 괜찮음.</summary>
        public string RoadOverlap(List<Vector3> pts, RoadKind kind)
        {
            if (kind == RoadKind.Path) return null;
            float o = Rules.RoadOuter(kind);
            // 꺾임이 보도 반폭보다 급하면 안쪽 보도가 서로 부딪혀 깨짐 (둥글릴 자리가 모자란 짧은 지그재그)
            if (Geo.MinRadius(pts) < (kind == RoadKind.Highway ? 40 : o + .5f)) return "너무 급하게 꺾여요";
            var cum = new float[pts.Count]; for (int i = 1; i < pts.Count; i++) cum[i] = cum[i - 1] + Vector2.Distance(Geo.Flat(pts[i - 1]), Geo.Flat(pts[i]));
            for (int i = 0; i < pts.Count; i += 2)
                for (int j = i + 2; j < pts.Count; j += 2)
                    if (cum[j] - cum[i] > o * 4.5f && Vector2.Distance(Geo.Flat(pts[i]), Geo.Flat(pts[j])) < o * 1.8f) return "도로가 스스로 겹쳐요";
            foreach (var r in Roads)
            {
                if (r.kind == RoadKind.Path) continue;
                float lim = (o + Rules.RoadOuter(r.kind)) * .9f, run = 0, worst = 0;
                for (int i = 0; i < pts.Count; i++)
                {
                    var q = Geo.Closest(r.pts, pts[i], out float d, out _);
                    bool near = d < lim && Mathf.Abs(q.y - pts[i].y) < 4;   // 위아래로 지나가면 붙어도 됨 (다리 밑 도로)
                    run = near ? run + (i > 0 ? cum[i] - cum[i - 1] : 0) : 0; worst = Mathf.Max(worst, run);
                }
                if (worst > lim * 2 / Mathf.Sin(25 * Mathf.Deg2Rad) + 2) return "다른 도로와 너무 붙어요";
            }
            return null;
        }

        /// <summary>새 도로의 높이(점 y)를 정함. 고속도로와 만나는 곳(어느 쪽이 고속도로든), 다리 위 도로 밑, 물 위는
        /// 교차로 대신 위로 넘어감(다리) 또는 밑으로 지나감. 거리·대로끼리는 땅에서 만나 교차로가 됨.
        /// 양 끝은 땅이어야 함 (다른 도로에 이어지므로). 못 하면 까닭을 돌려줌.</summary>
        public string Grade(List<Vector3> pts, RoadKind kind)
        {
            for (int i = 0; i < pts.Count; i++) pts[i] = new Vector3(pts[i].x, 0, pts[i].z);
            if (pts.Count < 2) return null;
            var cum = new float[pts.Count]; for (int i = 1; i < pts.Count; i++) cum[i] = cum[i - 1] + Vector2.Distance(Geo.Flat(pts[i - 1]), Geo.Flat(pts[i]));
            float len = cum[^1], g = Rules.Slope(kind);
            var bumps = new List<(float s0, float s1, float h)>();   // [s0, s1] 구간은 높이 h, 그 밖은 g 기울기로 내려옴
            foreach (var r in Roads)
            {
                if (r.pts.Count < 2) continue;
                for (int i = 0; i < pts.Count - 1; i++)
                    for (int j = 0; j < r.pts.Count - 1; j++)
                    {
                        if (!Geo.SegCross(Geo.Flat(pts[i]), Geo.Flat(pts[i + 1]), Geo.Flat(r.pts[j]), Geo.Flat(r.pts[j + 1]), out float t, out float u)) continue;
                        float ho = Mathf.Lerp(r.pts[j].y, r.pts[j + 1].y, u), s = Mathf.Lerp(cum[i], cum[i + 1], t);
                        bool sep = kind == RoadKind.Highway || r.kind == RoadKind.Highway || ho > 1;
                        if (!sep) continue;                                  // 땅에서 만나는 교차로
                        if (ho >= Rules.Clear - .5f) continue;              // 이미 높은 다리 밑으로 지나감
                        var d1 = pts[i + 1] - pts[i]; var d2 = r.pts[j + 1] - r.pts[j]; d1.y = d2.y = 0;
                        float sin = Mathf.Max(.3f, Mathf.Abs(Vector3.Cross(d1.normalized, d2.normalized).y));
                        float w = Rules.RoadOuter(r.kind) / sin + 3;
                        bumps.Add((s - w, s + w, ho + Rules.Clear));
                    }
            }
            // 물 위: 물이 끝난 뒤 조금 더 평평하게
            for (int i = 0; i < pts.Count; i++)
                if (At(pts[i].x, pts[i].z) == Ground.Water) bumps.Add((cum[i] - 6, cum[i] + 6, 5f));
            if (bumps.Count == 0) return null;
            for (int i = 0; i < pts.Count; i++)
            {
                float h = 0;
                foreach (var (s0, s1, bh) in bumps) { float out_ = Mathf.Max(0, s0 - cum[i], cum[i] - s1); h = Mathf.Max(h, bh - out_ * g); }
                pts[i] = new Vector3(pts[i].x, h, pts[i].z);
            }
            if (pts[0].y > .05f || pts[^1].y > .05f) return "다리를 오르내릴 거리가 모자라요";
            return null;
        }

        /// <summary>도로 끝을 가까운 도로에 붙임 (교차로·T자). 붙였으면 true.</summary>
        public bool SnapEnd(ref Vector3 p, float reach, Road skip = null)
        {
            float best = reach; Vector3 at = p; bool hit = false;
            foreach (var r in Roads)
            {
                if (r == skip) continue;
                var q = Geo.Closest(r.pts, p, out float d, out _);
                if (q.y > .5f) d = float.MaxValue;   // 다리 위 가운데에는 못 붙임
                // 끝점끼리는 더 끌어당김: 이어 그리기가 쉬움
                float de0 = Vector3.Distance(Flat0(p), Flat0(r.pts[0])), de1 = Vector3.Distance(Flat0(p), Flat0(r.pts[^1]));
                if (de0 < best * 1.4f && de0 <= d + 3 && r.pts[0].y < .5f) { q = r.pts[0]; d = de0 / 1.4f; }
                if (de1 < best * 1.4f && de1 <= d + 3 && r.pts[^1].y < .5f) { q = r.pts[^1]; d = de1 / 1.4f; }
                if (d < best) { best = d; at = q; hit = true; }
            }
            if (hit) p = new Vector3(at.x, 0, at.z);
            return hit;
        }
        static Vector3 Flat0(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>
        /// 같은 종류 도로가 끝과 끝으로 만나고 그 자리에 다른 도로가 없으면 한 도로로 이어 붙임 (2026-12-19).
        /// 따로 두면 둘 사이가 교차로(둥근 판)로 그려져 어색함. 이은 자리는 도로 곡선 반지름으로 둥글게.
        /// 반환: 합쳐진 도로 (안 합쳤으면 nr 그대로), gone = 없어진 기존 도로들.
        /// </summary>
        public Road JoinEnds(Road nr, List<Road> gone)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                if (nr.pts.Count < 2) break;
                bool done = false;
                for (int end = 0; end < 2 && !done; end++)
                {
                    var e = end == 0 ? nr.pts[0] : nr.pts[^1]; if (e.y > .5f) continue;
                    foreach (var o in Roads)
                    {
                        if (o == nr || o.kind != nr.kind || o.pts.Count < 2) continue;
                        int oe = Vector3.Distance(Flat0(o.pts[0]), Flat0(e)) < .6f ? 0 : Vector3.Distance(Flat0(o.pts[^1]), Flat0(e)) < .6f ? 1 : -1;
                        if (oe < 0 || (oe == 0 ? o.pts[0] : o.pts[^1]).y > .5f) continue;
                        if (Roads.Any(q => q != nr && q != o && q.pts.Count >= 2 && Near(q, e))) break;   // 다른 도로도 닿는 자리 = 교차로
                        // o(끝이 이은 자리) + nr(시작이 이은 자리)
                        var a = new List<Vector3>(o.pts); if (oe == 0) a.Reverse();
                        var b = new List<Vector3>(nr.pts); if (end == 1) b.Reverse();
                        var joined = JoinCurve(a, b, Rules.CurveRadius(nr.kind));
                        if (joined == null) break;
                        o.pts = joined; Roads.Remove(nr); gone?.Add(nr);
                        nr = o; done = true; break;
                    }
                }
                if (!done) break;
            }
            return nr;
        }

        static bool OnRoad(Road o, Vector3 e) { Geo.Closest(o.pts, e, out float d, out _); return d < 1; }
        static bool Near(Road q, Vector3 e) { Geo.Closest(q.pts, e, out float d, out _); return d < Rules.RoadOuter(q.kind) + 1; }

        /// <summary>a(끝 = 이은 자리) 뒤에 b(시작 = 이은 자리)를 붙이고, 이은 자리 모서리를 반지름 rad 원호로. 거의 되돌아가면 null.</summary>
        public static List<Vector3> JoinCurve(List<Vector3> a, List<Vector3> b, float rad)
        {
            var J = a[^1];
            float la = Geo.Length(a), lb = Geo.Length(b);
            var da = (J - Junctions.PointAt(a, Mathf.Max(0, la - 6))); da.y = 0;
            var db = (Junctions.PointAt(b, Mathf.Min(lb, 6)) - J); db.y = 0;
            if (da.sqrMagnitude < 1e-4f || db.sqrMagnitude < 1e-4f) return null;
            float turn = Vector3.Angle(da, db);                       // 0 = 똑바로
            if (turn > 150) return null;
            float th = (180 - turn) * Mathf.Deg2Rad;                   // 안쪽 각
            float t = turn < 1 ? 0 : rad / Mathf.Tan(th / 2);
            t = Mathf.Min(t, la * .9f, lb * .9f);
            var outp = new List<Vector3>();
            // a를 이은 자리에서 t만큼 앞까지, b는 t 뒤부터
            float acc = 0; outp.Add(a[0]);
            for (int i = 1; i < a.Count; i++) { acc += Vector3.Distance(Flat0(a[i - 1]), Flat0(a[i])); if (acc >= la - t - .01f) break; outp.Add(a[i]); }
            var A0 = Junctions.PointAt(a, la - t); var B0 = Junctions.PointAt(b, t);
            var mid = t < .5f ? new List<Vector3> { J } : Geo.Fillet(new List<Vector3> { A0, J, B0 }, rad, .7f);
            foreach (var q in mid) if ((Flat0(q) - Flat0(outp[^1])).sqrMagnitude > .04f) outp.Add(q);
            acc = 0;
            for (int i = 1; i < b.Count; i++) { acc += Vector3.Distance(Flat0(b[i - 1]), Flat0(b[i])); if (acc <= t + .01f) continue; if ((Flat0(b[i]) - Flat0(outp[^1])).sqrMagnitude > .04f) outp.Add(b[i]); }
            return outp;
        }

        /// <summary>
        /// 새 도로 nr 바로 너머·바로 앞에서 끝나는 기존 도로 끝을 nr 위로 붙임 (T자).
        /// 안 하면 끝이 새 도로를 몇 m 넘어 짧은 꼬리(눈물방울 교차로)로 남음. 붙인 도로 수.
        /// </summary>
        public int TuckEnds(Road nr)
        {
            if (nr.pts.Count < 2) return 0;
            int n = 0;
            foreach (var r in Roads)
            {
                if (r == nr || r.pts.Count < 2) continue;
                for (int end = 0; end < 2; end++)
                {
                    var pts = r.pts; int ei = end == 0 ? 0 : pts.Count - 1;
                    var e = pts[ei]; if (e.y > .5f) continue;                       // 다리 끝은 그대로
                    var q = Geo.Closest(nr.pts, e, out float d, out int seg);
                    if (q.y > .5f || d < .3f) continue;                              // 이미 붙어 있음
                    if (d > Rules.RoadOuter(nr.kind) + Rules.RoadOuter(r.kind) + 2) continue;
                    // 다른 도로 끝과 이미 만나는 끝(교차로)은 건드리지 않음
                    bool joined = false;
                    foreach (var o in Roads)
                        if (o != r && o != nr && o.pts.Count > 1 && OnRoad(o, e)) { joined = true; break; }   // 끝끼리든 다른 도로 가운데(T자)든 이미 붙은 끝 (2026-12-19: T자로 붙은 대로 끝이 새 도로로 끌려가 꺾였음)
                    if (joined) continue;
                    // 나란히 달리는 도로 끝은 붙이지 않음 (만나는 각도 30도 이상만)
                    var tan = Geo.Tangent(nr.pts, seg);
                    var dir = Geo.Tangent(pts, end == 0 ? 0 : pts.Count - 2);
                    if (Mathf.Abs(Vector3.Dot(tan, dir)) > .87f) continue;
                    float Side(Vector3 v) => tan.x * (v.z - q.z) - tan.z * (v.x - q.x);
                    // 도로 안쪽(끝에서 25m쯤)이 새 도로의 어느 쪽에 있나
                    int step = end == 0 ? 1 : -1, k = ei; float run = 0;
                    while (k + step >= 0 && k + step < pts.Count && run < 25) { run += Vector3.Distance(Flat0(pts[k]), Flat0(pts[k + step])); k += step; }
                    float inner = Side(pts[k]); if (Mathf.Abs(inner) < 1) continue;
                    var keep = new List<Vector3>(pts); if (end == 0) keep.Reverse();     // 끝이 뒤로 오게
                    while (keep.Count > 2 && (Side(keep[^1]) * inner <= 0 || Vector3.Distance(Flat0(keep[^1]), Flat0(q)) < 1.5f)) keep.RemoveAt(keep.Count - 1);
                    keep.Add(new Vector3(q.x, 0, q.z));
                    if (Geo.Length(keep) < 6) continue;
                    if (end == 0) keep.Reverse();
                    r.pts = keep; n++;
                }
            }
            return n;
        }

        /// <summary>도로·건물 자리의 나무를 치움. 치운 그루 수.</summary>
        public int ClearTreesRoad(IList<Vector3> pts, float half)
        {
            return Trees.RemoveAll(t => { var q = new Vector3(t.x, 0, t.y); Geo.Closest(pts, q, out float d, out _); return d < half + 1.5f; });
        }
        public int ClearTreesBox(Bld b) => Trees.RemoveAll(t => Geo.BoxDist(new Vector2(t.x, t.y), b.c, b.yaw, b.w, b.d) < 1.5f);

        // ---- 저장 (JSON). 땅 칠은 같은 값이 이어지는 길이로 줄여 씀
        [Serializable] class Dto
        {
            public int ver = 1; public string name; public long money; public int day, nextId;
            public List<Road> roads; public List<Bld> blds; public string trees, paint;   // 나무: "x,z,크기,돌림;" (숫자 JSON보다 1/3)
        }

        public string ToJson() => JsonUtility.ToJson(new Dto { name = Name, money = Money, day = Day, nextId = NextId, roads = Roads, blds = Blds, trees = PackTrees(Trees), paint = Rle(Paint) });

        public static World FromJson(string json)
        {
            var d = JsonUtility.FromJson<Dto>(json);
            var w = new World { Name = string.IsNullOrEmpty(d.name) ? "내 손안의 도시" : d.name, Money = d.money, Day = d.day, NextId = Math.Max(1, d.nextId), Roads = d.roads ?? new(), Blds = d.blds ?? new(), Trees = UnpackTrees(d.trees) };
            var p = Unrle(d.paint); if (p != null && p.Length == w.Paint.Length) w.Paint = p;
            foreach (var r in w.Roads) w.NextId = Math.Max(w.NextId, r.id + 1);
            foreach (var b in w.Blds) w.NextId = Math.Max(w.NextId, b.id + 1);
            return w;
        }

        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        public static string PackTrees(List<Vector4> t)
        {
            var sb = new System.Text.StringBuilder(t.Count * 20);
            foreach (var v in t) sb.Append(v.x.ToString("0.#", Inv)).Append(',').Append(v.y.ToString("0.#", Inv)).Append(',').Append(v.z.ToString("0.##", Inv)).Append(',').Append(Mathf.RoundToInt(v.w)).Append(';');
            return sb.ToString();
        }
        public static List<Vector4> UnpackTrees(string s)
        {
            var r = new List<Vector4>(); if (string.IsNullOrEmpty(s)) return r;
            foreach (var part in s.Split(';'))
            {
                var f = part.Split(','); if (f.Length < 4) continue;
                r.Add(new Vector4(float.Parse(f[0], Inv), float.Parse(f[1], Inv), float.Parse(f[2], Inv), float.Parse(f[3], Inv)));
            }
            return r;
        }

        public static string Rle(byte[] a)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < a.Length;)
            {
                int j = i; while (j < a.Length && a[j] == a[i]) j++;
                sb.Append(a[i]).Append('x').Append(j - i).Append(','); i = j;
            }
            return sb.ToString();
        }

        public static byte[] Unrle(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var r = new List<byte>(Rules.Size * Rules.Size);
            foreach (var part in s.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                int x = part.IndexOf('x'); if (x < 0) return null;
                byte v = byte.Parse(part.Substring(0, x)); int n = int.Parse(part.Substring(x + 1));
                for (int k = 0; k < n; k++) r.Add(v);
            }
            return r.ToArray();
        }

        // ---- 처음 땅: 남쪽 바다, 모래사장, 풀밭과 숲, 북쪽에서 들어오는 대로 하나
        public static World Fresh(int seed = 7)
        {
            var w = new World();
            var rng = new System.Random(seed);
            float ox = (float)rng.NextDouble() * 100, oz = (float)rng.NextDouble() * 100;
            for (int j = 0; j < Rules.Size; j++)
                for (int i = 0; i < Rules.Size; i++)
                {
                    float x = i - Rules.Half, z = j - Rules.Half;
                    float coast = -250 + 70 * (Mathf.PerlinNoise(ox + x * .004f, oz) - .5f) * 2 + 25 * (Mathf.PerlinNoise(ox + x * .02f, oz + 5) - .5f);
                    Ground g = z < coast ? Ground.Water : z < coast + 22 + 10 * Mathf.PerlinNoise(ox + x * .03f, oz + 9) ? Ground.Sand : Ground.Grass;
                    if (g == Ground.Grass && Mathf.PerlinNoise(ox + x * .05f + 30, oz + z * .05f) > .82f) g = Ground.Rock;
                    w.Paint[j * Rules.Size + i] = (byte)g;
                }
            // 숲: 덩어리 잡음이 높은 곳에 나무
            for (int k = 0; k < 60000 && w.Trees.Count < 5200; k++)
            {
                float x = (float)rng.NextDouble() * (Rules.Size - 40) - Rules.Half + 20, z = (float)rng.NextDouble() * (Rules.Size - 40) - Rules.Half + 20;
                float f = Mathf.PerlinNoise(ox + x * .008f + 50, oz + z * .008f + 50);
                if (f < .55f || rng.NextDouble() > (f - .5f) * 2.2f) continue;
                if (w.At(x, z) != Ground.Grass) continue;
                if (Mathf.Abs(x) < 60 && z > -40) continue;   // 처음 보이는 곳은 비워 둠
                w.Trees.Add(new Vector4(x, z, .75f + (float)rng.NextDouble() * .6f, (float)rng.NextDouble() * 360));
            }
            var entry = new Road { id = w.NextId++, kind = RoadKind.Avenue };
            entry.pts = Geo.Resample(Geo.CatmullRom(new List<Vector3> { new(30, 0, Rules.Half - 6), new(10, 0, 300), new(-15, 0, 160), new(0, 0, 40) }, 4), 2);
            w.Roads.Add(entry); w.ClearTreesRoad(entry.pts, Rules.RoadOuter(entry.kind));
            return w;
        }
    }
}
