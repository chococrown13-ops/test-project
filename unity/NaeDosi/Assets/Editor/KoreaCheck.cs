using System;
using System.Diagnostics;
using NaeDosi.Ui;
using UnityEngine;
using NaeDosi;

/// <summary>Opens every real-Korea tile the way the start screen does (preview, then a new city) and reports any that fail or take too long.</summary>
public static class KoreaCheck
{
    /// <summary>
    /// The web build collects garbage only between frames, so whatever one draw allocates must fit in memory at once.
    /// Parsing the largest province must not set off a pile of collections (it took 2+ GB when the parser copied the
    /// rest of the text for every value).
    /// </summary>
    public static void Alloc()
    {
        var ta = Resources.Load<TextAsset>("Korea/p37");
        var txt = ta.text;
        GC.Collect();
        int g0 = GC.CollectionCount(0);
        var sw = Stopwatch.StartNew();
        NaeDosi.Ui.Json.Parse(txt);
        long ms = sw.ElapsedMilliseconds;
        int gcs = GC.CollectionCount(0) - g0;
        UnityEngine.Debug.Log($"KALLOC p37 {txt.Length >> 10} KB parse {ms} ms, {gcs} collections");
        UnityEngine.Debug.Log(gcs <= 3 ? "KALLOC PASS" : "KALLOC FAIL");
    }

    public static void Run()
    {
        int bad = 0, n = 0; long worst = 0; string worstId = "";
        foreach (var t in Korea.Tiles)
        {
            n++;
            var sw = Stopwatch.StartNew();
            try
            {
                var real = Korea.LoadTile(t);
                if (real.cells.Length != Defs.N * Defs.N) throw new Exception("cells " + real.cells.Length);
                UnityEngine.Object.DestroyImmediate(Korea.Preview(t));
                if (n % 25 == 1) WorldOps.createRealWorld(1, "t", real);
            }
            catch (Exception e) { bad++; UnityEngine.Debug.Log($"KOREA BAD {t.id} {t.name}: {e.Message}"); }
            if (sw.ElapsedMilliseconds > worst) { worst = sw.ElapsedMilliseconds; worstId = t.id; }
        }
        UnityEngine.Debug.Log($"KOREA tiles {n} bad {bad} worst {worst} ms ({worstId})");
    }
}
