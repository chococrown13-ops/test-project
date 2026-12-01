using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace NaeDosi.Ui
{
    /// <summary>
    /// Packs a city's JSON off the game's thread: in the browser with its native CompressionStream (which also stores it),
    /// elsewhere on a worker thread. Results come back on the game's thread as (state, packed): "ok", "full" or "nojs".
    /// </summary>
    public sealed class AsyncSaver : MonoBehaviour
    {
        static AsyncSaver I;
        readonly Dictionary<int, Action<string, string>> waiting = new Dictionary<int, Action<string, string>>();
        readonly Queue<(int token, string state, string packed)> done = new Queue<(int, string, string)>();
        int next;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void LsDeflateStore(string key, string json, string go, string method, string token);
#endif

        public static void Run(string key, Save.Snapshot snap, Action<string, string> then)
        {
            if (I == null) { var g = new GameObject("AsyncSaver"); DontDestroyOnLoad(g); I = g.AddComponent<AsyncSaver>(); }
            int t = ++I.next;
            I.waiting[t] = then;
#if UNITY_WEBGL && !UNITY_EDITOR
            I.StartCoroutine(I.Write(key, snap, t)); // no threads in the browser: a few grids per frame, then the rest
#else
            var q = I.done;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                string packed = null, state = "ok";
                try { packed = "Z" + Convert.ToBase64String(Deflate.Compress(Encoding.UTF8.GetBytes(NaeDosi.Json.Write(snap.tree)))); }
                catch { state = "nojs"; }
                lock (q) q.Enqueue((t, state, packed));
            });
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        System.Collections.IEnumerator Write(string key, Save.Snapshot snap, int t)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var b in snap.bins)
            {
                _ = b.Encoded;
                if (clock.ElapsedMilliseconds >= 3) { yield return null; clock.Restart(); }
            }
            yield return null;
            string json;
            try { json = NaeDosi.Json.Write(snap.tree); } catch { Finish(t, "nojs", null); yield break; }
            LsDeflateStore(key, json, gameObject.name, nameof(OnStored), t.ToString());
        }
#endif

        /// <summary>From the page: "token|ok|packed", "token|full" or "token|nojs".</summary>
        public void OnStored(string s)
        {
            int a = s.IndexOf('|'); if (a < 0) return;
            int.TryParse(s.Substring(0, a), out int t);
            string rest = s.Substring(a + 1);
            int b = rest.IndexOf('|');
            string state = b < 0 ? rest : rest.Substring(0, b), packed = b < 0 ? null : rest.Substring(b + 1);
            Finish(t, state, packed);
        }

        void Update()
        {
            while (true)
            {
                (int token, string state, string packed) r;
                lock (done) { if (done.Count == 0) break; r = done.Dequeue(); }
                Finish(r.token, r.state, r.packed);
            }
        }

        void Finish(int t, string state, string packed)
        {
            if (!waiting.TryGetValue(t, out var then)) return;
            waiting.Remove(t);
            try { then(state, packed); } catch (Exception e) { Debug.LogException(e); }
        }
    }
}
