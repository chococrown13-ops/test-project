using System.Diagnostics;
using System.Collections.Generic;
using NaeDosi;
using NaeDosi.Render;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Batch profiler for the simulation alone (no drawing): loads the demo city, runs a minute of frames at 3x and logs the
/// PROF breakdown, then fast-forwards the city to grow it and measures again.
/// Run: Unity -batchmode -nographics -projectPath . -executeMethod CityProfile.Run -logFile prof.log
/// </summary>
public static class CityProfile
{
    public static void Run()
    {
        var demo = Resources.Load<TextAsset>("Cities/demo");
        var w = Save.unpack(demo.text);
        var sim = SimLoop.createSim(w);
        Prof.On = true;
        Measure(sim, "demo");
        foreach (int days in new[] { 300, 700 })
        {
            Prof.On = false;
            var sw = Stopwatch.StartNew();
            int d0 = sim.w.day;
            while (sim.w.day < d0 + days) SimLoop.tick(sim, 0.1, 3);
            UnityEngine.Debug.Log($"GROW {days} days in {sw.Elapsed.TotalSeconds:0.0}s pop {sim.w.stats.pop}");
            Prof.On = true;
            Measure(sim, $"grown+{days}");
        }
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static void Measure(Sim sim, string label)
    {
        UnityEngine.Debug.Log($"PROFCITY {label} day {sim.w.day} pop {sim.w.stats.pop} buildings {sim.w.buildings.Count}");
        const float dt = 1f / 60;
        var sw = new Stopwatch();
        for (int f = 0; f < 3600; f++)
        {
            sw.Restart();
            Prof.Begin("sim"); SimLoop.tick(sim, dt, 3); Prof.End();
            Prof.Frame(sw.Elapsed.TotalMilliseconds, 1e9, () => $"{label} cars {sim.tr.cars.Count}", f == 3599);
        }
    }

    /// <summary>
    /// The whole frame without the GPU: the sim plus every view's update and draw submission, as CityGame.Update runs them,
    /// on the demo city at 3x for 3600 frames (one minute at 60 fps). The numbers to compare before and after a change.
    /// Run: -executeMethod CityProfile.Frames
    /// </summary>
    public static void Frames()
    {
        var w = Save.unpack(Resources.Load<TextAsset>("Cities/demo").text);
        var sim = SimLoop.createSim(w);
        var shader = Shader.Find("NaeDosi/City"); var ghost = Shader.Find("NaeDosi/Ghost");
        var root = new GameObject("BenchWorld").transform;
        var ground = new GroundView(w, root, shader);
        var roads = new RoadView(root, shader, ground.tex);
        var buildings = new BuildingView(root, shader) { heightAt = (x, z) => ground.HeightAt(x, z) };
        var vehicles = new VehicleView(shader);
        var people = new PeopleView(shader);
        var streets = new StreetView(root, shader, ghost);
        var transit = new TransitView(root, shader, ghost);
        var effects = new EffectsView(ghost, shader) { heightAt = (x, z) => ground.HeightAt(x, z) };
        var badges = new BadgeView(Shader.Find("NaeDosi/Badge"));
        var busCells = new HashSet<int>();
        string paintVer = ""; float paintCool = 0, iconTimer = 0; double camDist = 260;
        // Warm up (JIT, first builds) before measuring.
        for (int pass = 0; pass < 2; pass++)
        {
            Prof.On = pass == 1; Prof.LogSpikes = true;
            int n = pass == 0 ? 300 : 3600;
            var sw = new Stopwatch();
            for (int f = 0; f < n; f++)
            {
                sw.Restart();
                const float dt = 1f / 60;
                Prof.Begin("sim"); SimLoop.tick(sim, dt, 3); Prof.End();
                int month = SimLoop.calendarMonth(w.day);
                string bk = $"{w.ver.transit}:{w.ver.roads}:{w.lines.Count}";
                Prof.Begin("roads"); roads.Update(w, bk, busCells, month, 0); Prof.End();
                Prof.Begin("groundShape"); ground.Shape(w); Prof.End();
                Prof.Begin("buildings"); buildings.Update(w, 0); Prof.End();
                string ver = $"{w.ver.roads}:{w.ver.zones}:{month}:{w.ver.buildings}";
                paintCool -= dt;
                if (ver != paintVer && paintCool <= 0) { paintCool = 1; paintVer = ver; Prof.Begin("groundPaint"); ground.Paint(w); ground.PlantTrees(w); Prof.End(); }
                Prof.Begin("vehicles"); vehicles.Update(w, sim.tr); Prof.End();
                Prof.Begin("streets"); streets.Update(w, sim.tr.clock, camDist); Prof.End();
                Prof.Begin("people"); people.Update(w, sim.tr, dt, 3 * SimLoop.GAME_PACE, 0, camDist, vehicles.spots); Prof.End();
                Prof.Begin("transit"); transit.Update(w, w.day * SimLoop.DAY_SECONDS + sim.acc, null, vehicles.busPoses); Prof.End();
                Prof.Begin("effects"); effects.Update(w, dt, 1280, -1280, 0); Prof.End();
                Prof.Begin("badges");
                if ((iconTimer -= dt) <= 0) { iconTimer = 0.5f; badges.UpdateIcons(w, false, false); badges.UpdateJams(w); badges.UpdateStalls(w); }
                Prof.End();
                Prof.Begin("draw");
                ground.Draw(); roads.Draw(); buildings.Draw(); vehicles.Draw(); people.Draw(); streets.Draw(); transit.Draw(); effects.Draw(); badges.Draw();
                Prof.End();
                Prof.Frame(sw.Elapsed.TotalMilliseconds, 1e9, () => $"frames day {w.day} pop {w.stats.pop} cars {sim.tr.cars.Count}", f == n - 1);
            }
        }
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    /// <summary>Triangles one frame draws, 로우폴리 against 실사 (each geometry pass — shadows, depth/normals, colour — draws them again).</summary>
    public static void TrisCount()
    {
        var w = Save.unpack(Resources.Load<TextAsset>("Cities/demo").text);
        var sim = SimLoop.createSim(w);
        var shader = Shader.Find("NaeDosi/City"); var ghost = Shader.Find("NaeDosi/Ghost");
        var root = new GameObject("BenchWorld").transform;
        var ground = new GroundView(w, root, shader);
        var roads = new RoadView(root, shader, ground.tex);
        var buildings = new BuildingView(root, shader) { heightAt = (x, z) => ground.HeightAt(x, z) };
        var vehicles = new VehicleView(shader);
        var people = new PeopleView(shader);
        var streets = new StreetView(root, shader, ghost);
        var busCells = new HashSet<int>();
        // A phone held upright, looking at the middle of the city as the game starts it (zoom 380), then closer in.
        double cx = 0, cz = 0; foreach (var b in w.buildings.Values) { cx += b.x; cz += b.y; }
        cx = cx / w.buildings.Count * NaeDosi.Defs.CELL; cz = cz / w.buildings.Count * NaeDosi.Defs.CELL;
        var camGo = new GameObject("Camera") { tag = "MainCamera" }; var cam = camGo.AddComponent<Camera>(); cam.aspect = 9f / 19.5f;
        var view = new CityCam(cam);
        var planes = new Plane[6];
        foreach (var (real, dist) in new[] { (false, 0.0), (true, 0.0), (false, 380.0), (true, 380.0), (true, 150.0) })
        {
            string tag = (real ? "real" : "lowpoly") + (dist > 0 ? $" cam{dist}" : " all");
            if (dist > 0)
            {
                view.Jump(cx, cz, dist, -0.6, 0.82); view.Update(1);
                GeometryUtility.CalculateFrustumPlanes(cam, planes);
                Instances.planes = planes; Instances.camPos = cam.transform.position; Instances.camVer++;
            }
            else Instances.planes = null;
            ground.SetReal(real); roads.SetReal(real); vehicles.SetReal(real); people.SetReal(real); BuildingView.Real = real;
            for (int f = 0; f < 400; f++)
            {
                const float dt = 1f / 60;
                SimLoop.tick(sim, dt, 0.0001);
                int month = SimLoop.calendarMonth(w.day);
                roads.Update(w, $"{w.ver.transit}:{w.ver.roads}:{w.lines.Count}", busCells, month, 0);
                ground.Shape(w); buildings.Update(w, 0);
                if (f == 0) { ground.Paint(w); ground.PlantTrees(w); }
                vehicles.Update(w, sim.tr); streets.Update(w, sim.tr.clock, 260);
                people.Update(w, sim.tr, dt, 0.0001, 0, 260, vehicles.spots);
                Prof.CountTris = f == 399; Prof.tris.Clear(); Prof.insts.Clear();
                ground.Draw(); roads.Draw(); buildings.Draw(); vehicles.Draw(); people.Draw(); streets.Draw();
                Prof.CountTris = false;
            }
            var all = new Dictionary<string, long>(Prof.tris);
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null || !mr.enabled || !mf.gameObject.activeInHierarchy) continue;
                if (dist > 0 && !GeometryUtility.TestPlanesAABB(planes, mr.bounds)) continue; // Unity leaves these out itself
                long n = 0; for (int k = 0; k < mf.sharedMesh.subMeshCount; k++) n += mf.sharedMesh.GetIndexCount(k) / 3;
                string key = "[mesh] " + mf.gameObject.name.Split(' ')[0];
                all.TryGetValue(key, out var v); all[key] = v + n;
            }
            long total = 0; foreach (var v in all.Values) total += v;
            UnityEngine.Debug.Log($"TRIS {tag} total {total:N0}");
            var list = new List<KeyValuePair<string, long>>(all); list.Sort((x, y) => y.Value.CompareTo(x.Value));
            for (int k = 0; k < System.Math.Min(7, list.Count); k++) UnityEngine.Debug.Log($"TRIS {tag}   {list[k].Key} {list[k].Value:N0}" + (Prof.insts.TryGetValue(list[k].Key, out var ic) && ic > 0 ? $" = {list[k].Value / ic:N0} x {ic:N0}" : ""));
        }
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    /// <summary>Rhino-style blocks: how many distinct building shapes ("definitions") the demo city has, if each building's
    /// parts are taken relative to its lot centre (and, second count, turned so its main part faces one way).</summary>
    public static void Defs()
    {
        var w = Save.unpack(Resources.Load<TextAsset>("Cities/demo").text);
        SimLoop.createSim(w);
        var raw = new Dictionary<string, int>(); var turned = new Dictionary<string, int>(); var byKind = new Dictionary<string, HashSet<string>>();
        int nb = 0; long parts = 0;
        foreach (var b in w.buildings.Values)
        {
            var ps = BuildingParts.parts(b, w); nb++; parts += ps.Count;
            double cx = (b.x + b.sx / 2.0) * NaeDosi.Defs.CELL, cz = (b.y + b.sy / 2.0) * NaeDosi.Defs.CELL;
            double rot0 = 0; double big = -1; foreach (var p in ps) if (p.sx * p.sz > big) { big = p.sx * p.sz; rot0 = p.rot; }
            var sb1 = new System.Text.StringBuilder(); var sb2 = new System.Text.StringBuilder();
            var l1 = new List<string>(); var l2 = new List<string>();
            foreach (var p in ps)
            {
                double dx = p.x - cx, dz = p.z - cz;
                l1.Add($"{p.shape}|{dx:0.0}|{p.y:0.0}|{dz:0.0}|{p.sx:0.0}|{p.sy:0.0}|{p.sz:0.0}|{p.rot:0.00}|{p.color}|{p.style}|{p.sign}");
                double c = System.Math.Cos(-rot0), sn = System.Math.Sin(-rot0);
                double rx = dx * c + dz * sn, rz = -dx * sn + dz * c;
                l2.Add($"{p.shape}|{rx:0.0}|{p.y:0.0}|{rz:0.0}|{p.sx:0.0}|{p.sy:0.0}|{p.sz:0.0}|{(p.rot - rot0):0.00}|{p.color}|{p.style}|{p.sign}");
            }
            l1.Sort(System.StringComparer.Ordinal); l2.Sort(System.StringComparer.Ordinal);
            string k1 = string.Join(";", l1), k2 = string.Join(";", l2);
            raw.TryGetValue(k1, out var n1); raw[k1] = n1 + 1;
            turned.TryGetValue(k2, out var n2); turned[k2] = n2 + 1;
            if (!byKind.TryGetValue(b.kind, out var hs)) byKind[b.kind] = hs = new HashSet<string>(); hs.Add(k2);
        }
        int once = 0; foreach (var v in turned.Values) if (v == 1) once++;
        UnityEngine.Debug.Log($"DEFS buildings {nb} parts {parts} distinct(raw) {raw.Count} distinct(turned) {turned.Count} used-once {once}");
        foreach (var kv in byKind) { int n = 0; foreach (var b in w.buildings.Values) if (b.kind == kv.Key) n++; UnityEngine.Debug.Log($"DEFS kind {kv.Key} buildings {n} distinct {kv.Value.Count}"); }
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    /// <summary>How long BuildingParts.parts takes per building kind (the shape of a building when it appears or grows).</summary>
    public static void Parts()
    {
        var w = Save.unpack(Resources.Load<TextAsset>("Cities/demo").text);
        SimLoop.createSim(w);
        foreach (var b in w.buildings.Values) BuildingParts.parts(b, w); // warm up
        var t = new Dictionary<string, (double ms, int n, double max)>();
        for (int r = 0; r < 3; r++)
            foreach (var b in w.buildings.Values)
            {
                var sw = Stopwatch.StartNew(); BuildingParts.parts(b, w); double ms = sw.Elapsed.TotalMilliseconds;
                t.TryGetValue(b.kind, out var e); t[b.kind] = (e.ms + ms, e.n + 1, System.Math.Max(e.max, ms));
            }
        foreach (var kv in t) UnityEngine.Debug.Log($"PARTS {kv.Key} n {kv.Value.n / 3} avg {kv.Value.ms / kv.Value.n:0.000} max {kv.Value.max:0.00} ms");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
