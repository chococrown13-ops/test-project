using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Unity.Profiling;

namespace NaeDosi
{
    /// <summary>
    /// A small frame profiler: named sections timed with a stopwatch (and a ProfilerMarker, so they also show in Unity's
    /// Profiler), averaged over a few seconds and written to the log as one "PROF" line. Off unless <see cref="On"/>.
    /// </summary>
    public static class Prof
    {
        public static bool On;
        /// <summary>Instanced draw batches issued this frame (MeshKit.Instances).</summary>
        public static int batches;

        sealed class Sec { public string name; public ProfilerMarker marker; public double total, max, frame; public int calls; }
        static readonly Dictionary<string, Sec> secs = new Dictionary<string, Sec>();
        static readonly List<Sec> order = new List<Sec>();
        static readonly Stack<(Sec s, long t)> open = new Stack<(Sec, long)>();
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static int frames, gc0, batchSum;
        static double frameSum, frameMax, windowStart;
        static long mem0;
        public static string last = "";

        static Sec Get(string name)
        {
            if (!secs.TryGetValue(name, out var s)) { s = new Sec { name = name, marker = new ProfilerMarker("City." + name) }; secs[name] = s; order.Add(s); }
            return s;
        }

        public static void Begin(string name)
        {
            if (!On) return;
            var s = Get(name);
            s.marker.Begin();
            open.Push((s, clock.ElapsedTicks));
        }

        public static void End()
        {
            if (!On || open.Count == 0) return;
            var (s, t) = open.Pop();
            double ms = (clock.ElapsedTicks - t) * 1000.0 / Stopwatch.Frequency;
            s.marker.End();
            s.frame += ms; s.calls++;
        }

        /// <summary>Call once per frame with the frame's real duration; reports every <paramref name="window"/> seconds.</summary>
        public static void Frame(double dtMs, double window = 3, Func<string> extra = null, bool force = false)
        {
            if (!On) return;
            if (frames == 0) { gc0 = GC.CollectionCount(0); mem0 = GC.GetTotalMemory(false); windowStart = clock.Elapsed.TotalSeconds; }
            frames++; frameSum += dtMs; frameMax = Math.Max(frameMax, dtMs); batchSum += batches; batches = 0;
            foreach (var s in order) { s.total += s.frame; s.max = Math.Max(s.max, s.frame); s.frame = 0; }
            double el = clock.Elapsed.TotalSeconds - windowStart;
            if (el < window && !force) return;
            var sb = new StringBuilder();
            sb.Append($"PROF frames {frames} fps {frames / el:0.0} frame avg {frameSum / frames:0.00} max {frameMax:0.0} ms | ");
            double sum = 0;
            foreach (var s in order) if (!s.name.Contains(".")) sum += s.total;
            sb.Append($"code {sum / frames:0.00} ms | ");
            foreach (var s in order)
            {
                if (s.total <= 0) continue;
                sb.Append($"{s.name} {s.total / frames:0.000}/{s.max:0.0}; ");
                s.total = 0; s.max = 0; s.calls = 0;
            }
            sb.Append($"| batches {batchSum / frames} | gc0 {GC.CollectionCount(0) - gc0} heap {GC.GetTotalMemory(false) / 1048576.0:0} MB");
            if (extra != null) sb.Append(" | ").Append(extra());
            last = sb.ToString();
            UnityEngine.Debug.Log(last);
            frames = 0; frameSum = 0; frameMax = 0; batchSum = 0;
        }
    }
}
