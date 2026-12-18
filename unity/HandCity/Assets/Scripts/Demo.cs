// 시험·스크린샷용: ?demo 작은 마을을 지어 둠, ?shot=N 카메라 자리, ?sketch 스케치 상자를 띄움.
using System.Collections.Generic;
using UnityEngine;

namespace HandCity
{
    public static class Demo
    {
        static List<Vector3> L(params float[] xz) { var l = new List<Vector3>(); for (int i = 0; i + 1 < xz.Length; i += 2) l.Add(new Vector3(xz[i], 0, xz[i + 1])); return l; }

        /// <summary>길 몇 개와 그 옆 건물: 손으로 지은 것처럼 휘어진 길, 길을 보는 건물.</summary>
        public static void Build(Game g)
        {
            var w = g.W; w.Money = 2000000;
            AddRoad(w, RoadKind.Street, L(-170, 30, -90, 46, 0, 40, 90, 28, 170, 40));
            AddRoad(w, RoadKind.Street, L(0, 40, 10, -20, 40, -80, 90, -120));
            AddRoad(w, RoadKind.Street, L(-90, 46, -110, 110, -60, 165, -15, 160));
            AddRoad(w, RoadKind.Path, L(90, 28, 130, 90, 120, 150));
            // 고속도로: 마을 남쪽을 크게 휘어 지나가며 거리 위로 넘어감 (다리·교각)
            var hw = Geo.Resample(Geo.CatmullRom(L(-420, -20, -200, -70, 0, -95, 200, -80, 420, -150), 1.5f), 2);
            if (w.Grade(hw, RoadKind.Highway) == null) { var r = new Road { id = w.NextId++, kind = RoadKind.Highway, pts = hw }; w.Roads.Add(r); w.ClearTreesRoad(hw, Rules.RoadOuter(RoadKind.Highway)); }
            var rng = new System.Random(3);
            foreach (var r in w.Roads.ToArray())
            {
                if (r.kind is RoadKind.Path or RoadKind.Highway) continue;
                for (int i = 4; i < r.pts.Count - 4; i += 9)
                    foreach (int side in new[] { -1, 1 })
                    {
                        var t = Geo.Tangent(r.pts, i); var n = new Vector2(-t.z, t.x) * side;
                        var p = Geo.Flat(r.pts[i]) + n * 20;
                        float dCenter = p.magnitude;
                        var kind = r.kind == RoadKind.Avenue ? BldKind.Shop : dCenter < 70 ? BldKind.Office : rng.NextDouble() < .2 ? BldKind.Shop : BldKind.House;
                        var b = new Bld { kind = kind, seed = rng.Next(1, 1 << 30) };
                        b.w = kind == BldKind.House ? 8 + rng.Next(0, 8) : 12 + rng.Next(0, 14); b.d = kind == BldKind.Office ? 18 : 10 + rng.Next(0, 4);
                        b.floors = kind == BldKind.Office ? 4 + rng.Next(0, 10) : kind == BldKind.Shop ? 1 + rng.Next(0, 3) : 2 + rng.Next(0, 2);
                        g.Place(b, p);
                        if (w.CheckBld(b) != null) continue;
                        b.id = w.NextId++; w.Blds.Add(b); w.ClearTreesBox(b);
                    }
            }
            for (int k = 0; k < 120; k++) { var q = new Vector2(-40 + (float)rng.NextDouble() * 80, 60 + (float)rng.NextDouble() * 60); if (w.Blds.Exists(b => Geo.BoxDist(q, b.c, b.yaw, b.w, b.d) < 2)) continue; if (w.Roads.Exists(r => { Geo.Closest(r.pts, Geo.Up(q), out float d, out _); return d < Rules.RoadOuter(r.kind) + 1; })) continue; w.Trees.Add(new Vector4(q.x, q.y, .8f + (float)rng.NextDouble() * .5f, k * 37)); }
        }

        static void AddRoad(World w, RoadKind k, List<Vector3> ctrl)
        {
            var pts = Geo.Resample(Geo.CatmullRom(ctrl, 1.5f), 2);
            var a = pts[0]; if (w.SnapEnd(ref a, 4)) pts[0] = a; var b = pts[^1]; if (w.SnapEnd(ref b, 4)) pts[^1] = b;
            var r = new Road { id = w.NextId++, kind = k, pts = pts }; w.Roads.Add(r); w.ClearTreesRoad(pts, Rules.RoadOuter(k));
        }

        public static void Camera(Game g, CamCtl c, string url)
        {
            int i = url.IndexOf("shot="); if (i < 0) { c.Apply(); return; }
            int.TryParse(url.Substring(i + 5, 1), out int n);
            (c.Pivot, c.Yaw, c.Pitch, c.Dist) = n switch
            {
                1 => (new Vector3(-60, 0, 60), 35f, 38f, 190f),
                2 => (new Vector3(-20, 0, 60), 200f, 28f, 90f),
                3 => (new Vector3(0, 0, -60), 0f, 60f, 520f),
                4 => (new Vector3(10, 0, 0), 20f, 40f, 60f),
                5 => (new Vector3(55, 4, -95), 290f, 20f, 85f),
                6 => (new Vector3(55, 4, -95), 200f, 32f, 140f),
                _ => (new Vector3(0, 0, 30), 25f, 48f, 170f),
            };
            c.Apply();
        }

        public static void Sketch(Game g)
        {
            // 빈 자리 찾기: 도로를 따라가며 상자가 놓이는 첫 곳
            g.SetTool(ToolId.Office);
            foreach (var r in g.W.Roads)
                for (int i = 6; i < r.pts.Count - 6; i += 3)
                    foreach (int side in new[] { 1, -1 })
                    {
                        var t = Geo.Tangent(r.pts, i); var p = Geo.Flat(r.pts[i]) + new Vector2(-t.z, t.x) * side * 18;
                        var b = new Bld { kind = BldKind.Office, w = 22, d = 16, floors = 9 }; g.Place(b, p);
                        if (g.W.CheckBld(b) != null) continue;
                        g.NewSketch(BldKind.Office, p); var s = g.Sketch; s.w = 22; s.d = 16; s.floors = 9; g.Place(s, p); g.SketchChanged();
                        g.Cam.Pivot = Geo.Up(s.c); g.Cam.Dist = 95; g.Cam.Pitch = 38; g.Cam.Yaw = s.yaw + 200; g.Cam.Apply(); g.SketchChanged();
                        return;
                    }
        }
    }
}
