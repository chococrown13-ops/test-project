// 도로 긋기 실험실 (2026-12-18): 깔끔하지 않던 대표 상황 9개를 실제 긋기와 같은 과정으로 지음.
// 주소 ?roadlab (새 규칙), ?roadlab&old (예전: 새 도로 끝만 붙임), &lab=0~8 그 상황을 위에서. SelfTest도 같은 상황을 씀.
using System.Collections.Generic;
using UnityEngine;

namespace HandCity
{
    public static class RoadLab
    {
        public class Case { public string Name, Want; public List<List<Vector3>> Base = new(); public List<Vector3> Stroke; }
        public class Result { public Case C; public Vector3 O; public string Err; public Road Built; public List<(Vector3 p, int kind)> Marks = new(); }

        static List<Vector3> L(params float[] xz) { var l = new List<Vector3>(); for (int i = 0; i + 1 < xz.Length; i += 2) l.Add(new Vector3(xz[i], 0, xz[i + 1])); return l; }

        public static List<Case> Cases() => new()
        {
            new Case { Name = "T자 19m 옆을 가로지름 (사용자 화면)", Want = "refuse", Base = { L(-70, 0, 70, 0), L(-60, 75, -10, 0) }, Stroke = L(8, 22, 10, -55) },
            new Case { Name = "시작점이 도로 8m 너머", Want = "T", Base = { L(-70, 0, 70, 0) }, Stroke = L(0, 8, 2, -60) },
            new Case { Name = "기존 도로 끝이 4m 넘어옴", Want = "T", Base = { L(0, -70, 0, 4) }, Stroke = L(-60, 0, 60, 0) },
            new Case { Name = "18m 간격 도로 둘을 가로지름", Want = "refuse", Base = { L(-9, -60, -9, 60), L(9, -60, 9, 60) }, Stroke = L(-60, 0, 60, 0) },
            new Case { Name = "20도로 비스듬히 가로지름", Want = "refuse", Base = { L(-70, 0, 70, 0) }, Stroke = L(-55, -20, 55, 20) },
            new Case { Name = "거의 직각 (6도 어긋남)", Want = "square", Base = { L(-70, 0, 70, 0) }, Stroke = L(3, 1, 9, -60) },
            new Case { Name = "도로 끝에서 이어 그음 (살짝 꺾임)", Want = "straight", Base = { L(-70, 0, 0, 0) }, Stroke = L(5, 3, 65, 6) },
            new Case { Name = "十자 16m 옆에서 나란히 내려감", Want = "refuse", Base = { L(-70, 0, 70, 0), L(0, -70, 0, 70) }, Stroke = L(16, 4, 17, -60) },
            new Case { Name = "T자 10m 옆에서 시작", Want = "merge", Base = { L(-70, 0, 70, 0), L(-60, 75, -10, 0) }, Stroke = L(-4, 8, 0, -55) },
        };

        public static Vector3 Origin(int i) => new Vector3((i % 4) * 200 - 300, 0, (i / 4) * -200 + 120);

        /// <summary>상황들을 짓기. old = 예전 방식 (새 도로 두 끝만 붙이고 검사는 겹침·건물만).</summary>
        public static List<Result> Run(World w, bool old)
        {
            w.Roads.Clear(); w.Blds.Clear(); w.Trees.Clear();
            System.Array.Clear(w.Paint, 0, w.Paint.Length);   // 바다 없는 평지
            var res = new List<Result>(); var cases = Cases();
            for (int i = 0; i < cases.Count; i++)
            {
                var c = cases[i]; var o = Origin(i);
                foreach (var b in c.Base) w.Roads.Add(new Road { id = w.NextId++, kind = RoadKind.Street, pts = Geo.Resample(b.ConvertAll(p => p + o), 2) });
            }
            for (int i = 0; i < cases.Count; i++)
            {
                var c = cases[i]; var o = Origin(i); var r = new Result { C = c, O = o };
                var stroke = c.Stroke.ConvertAll(p => p + o); var kind = RoadKind.Street; float rad = Rules.CurveRadius(kind);
                List<Vector3> pts;
                if (old)
                {
                    float reach = Rules.RoadOuter(kind) + 5;
                    var a = stroke[0]; if (w.SnapEnd(ref a, reach)) stroke[0] = a; var e = stroke[^1]; if (w.SnapEnd(ref e, reach)) stroke[^1] = e;
                    pts = Geo.Resample(Geo.Fillet(stroke, rad), 2f);
                }
                else
                {
                    var plan = Planner.Make(w, Junctions.Find(w.Roads), stroke, kind);
                    r.Marks.AddRange(plan.Marks); r.Err = plan.Err;
                    pts = Geo.Resample(Geo.Fillet(plan.Corners, rad), 2f);
                }
                r.Err ??= w.CheckRoad(pts, kind);
                if (r.Err == null)
                {
                    r.Built = new Road { id = w.NextId++, kind = kind, pts = pts }; w.Roads.Add(r.Built);
                    if (!old) w.TuckEnds(r.Built);
                }
                else r.Built = new Road { id = -1, kind = kind, pts = pts };   // 막힌 선 (미리 보기처럼 빨갛게)
                res.Add(r);
            }
            return res;
        }
    }
}
