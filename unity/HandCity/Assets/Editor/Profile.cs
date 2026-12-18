#if UNITY_EDITOR
// 10만 명 시험 도시 재기: CityProfile처럼 같은 방법으로 바꾸기 전후를 잼. 로그에 HCPROF| 줄.
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HandCity.EditorTools
{
    public static class Profile
    {
        static void Log(string k, double v, string unit = "ms") => Debug.Log($"HCPROF|{k}|{v:0.##}|{unit}");
        static double Time(System.Action a, int n = 1) { var sw = Stopwatch.StartNew(); for (int i = 0; i < n; i++) a(); return sw.Elapsed.TotalMilliseconds / n; }

        public static void Run()
        {
            var w = World.Fresh(); w.Trees.Clear();
            Log("generate", Time(() => Demo.Stress(w)));
            foreach (var kv in Demo.Fails) Debug.Log($"HCPROF|fail {kv.Key}|{kv.Value}|번");
            int pop = 0, jobs = 0;
            Log("residents+jobs", Time(() => { pop = w.Residents; jobs = w.Jobs; }));
            Log("population", pop, "명"); Log("jobs", jobs, "개"); Log("buildings", w.Blds.Count, "채"); Log("roads", w.Roads.Count, "개");
            Log("monthTax+upkeep", Time(() => { w.MonthTax(); w.MonthUpkeep(); }));
            Log("junctions.find", Time(() => HandCity.Junctions.Find(w.Roads)));
            string json = null; Log("save.toJson", Time(() => json = w.ToJson())); Log("save.size", json.Length / 1024.0, "KB");
            Log("save.fromJson", Time(() => World.FromJson(json)));
            var parent = new GameObject("prof").transform;
            CityView view = null;
            Log("view.rebuildAll", Time(() => view = new CityView(w, parent)));
            Debug.Log("HCPROF|stats|" + view.Stats());
            // 하나 고치기: 도로 하나 놓기·건물 하나 짓기 (플레이 중 손맛)
            var r = new Road { id = w.NextId++, kind = RoadKind.Street, pts = Geo.Resample(new System.Collections.Generic.List<Vector3> { new(-470, 0, 480), new(-380, 0, 480) }, 2) };
            w.Roads.Add(r); Log("edit.addRoad", Time(() => view.AddRoad(r)));
            var b = new Bld { kind = BldKind.House, w = 12, d = 12, floors = 3, seed = 5, id = w.NextId++, c = new Vector2(-420, 495) };
            w.Blds.Add(b); Log("edit.addBld", Time(() => view.AddBld(b)));
            Log("edit.removeBld", Time(() => { w.Blds.Remove(b); view.RemoveBld(b.id); }));
            Log("edit.place(snap)", Time(() => w.Place(new Bld { w = 10, d = 10 }, new Vector2(10, 10)), 50));
            Log("edit.checkBld", Time(() => w.CheckBld(new Bld { w = 10, d = 10, c = new Vector2(10, 10) }), 50));
            // 되돌리기: 저장 글에서 세상을 다시 읽어 RebuildAll (바뀐 덩어리만)
            var u = new UndoStack(); u.Push(w); var b2 = new Bld { kind = BldKind.Shop, w = 14, d = 12, floors = 2, seed = 9, id = w.NextId++, c = new Vector2(-420, 495) }; w.Blds.Add(b2); view.AddBld(b2);
            Log("edit.undo", Time(() => { u.Pop(w); view.RebuildAll(); }));
            Object.DestroyImmediate(parent.gameObject);
            Debug.Log("HCPROF|done");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
#endif
