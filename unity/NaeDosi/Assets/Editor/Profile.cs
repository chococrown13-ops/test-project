using System.Diagnostics;
using NaeDosi;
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
}
