using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace NaeDosi.Ui
{
    /// <summary>
    /// Saved cities, one slot each, kept exactly where and how the web version keeps them (games/city/src/sim/save.ts):
    /// in the page's localStorage, an index under 'city.slots' (a JSON list) and each city under 'city.save.v1:&lt;id&gt;'
    /// ('city.save.v1' itself for the old single save 'main'). So the web version's saves open here and the other way round,
    /// and a big city fits (localStorage holds about 5 MB; Unity's PlayerPrefs in a browser only 1 MB).
    /// Saves made by earlier builds of this version, in PlayerPrefs, are copied over once.
    /// Off the web (the editor) PlayerPrefs stands in for localStorage.
    /// </summary>
    public static class Slots
    {
        public sealed class Slot { public string id, name; public double pop, money; public int day; public long at; }
        const string INDEX = "city.slots", KEY = "city.save.v1";
        static string SlotKey(string id) => id == "main" ? KEY : KEY + ":" + id;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string LsGet(string key);
        [DllImport("__Internal")] static extern int LsSet(string key, string value);
        [DllImport("__Internal")] static extern void LsRemove(string key);
        static string Get(string k) => LsGet(k);
        static bool Set(string k, string v) => LsSet(k, v) == 1;
        static void Remove(string k) => LsRemove(k);
#elif UNITY_STANDALONE && !UNITY_EDITOR
        // PC: every save is a file (big cities are too large for the registry PlayerPrefs uses on Windows).
        static string PathOf(string k)
        {
            var d = System.IO.Path.Combine(Application.persistentDataPath, "saves");
            System.IO.Directory.CreateDirectory(d);
            foreach (var c in System.IO.Path.GetInvalidFileNameChars()) k = k.Replace(c, '_');
            return System.IO.Path.Combine(d, k + ".txt");
        }
        static string Get(string k) { try { var f = PathOf(k); return System.IO.File.Exists(f) ? System.IO.File.ReadAllText(f) : null; } catch { return null; } }
        static bool Set(string k, string v)
        {
            try { var f = PathOf(k); System.IO.File.WriteAllText(f + ".tmp", v); if (System.IO.File.Exists(f)) System.IO.File.Delete(f); System.IO.File.Move(f + ".tmp", f); return true; }
            catch { return false; }
        }
        static void Remove(string k) { try { System.IO.File.Delete(PathOf(k)); } catch { } }
#else
        static string Get(string k) => PlayerPrefs.HasKey("ls." + k) ? PlayerPrefs.GetString("ls." + k) : null;
        static bool Set(string k, string v) { try { PlayerPrefs.SetString("ls." + k, v); PlayerPrefs.Save(); return true; } catch { return false; } }
        static void Remove(string k) => PlayerPrefs.DeleteKey("ls." + k);
#endif

        [Serializable] class Row { public string id, name; public double pop, money, at; public int day; }
        [Serializable] class Rows { public Row[] a; }

        static List<Slot> ReadIndex()
        {
            var list = new List<Slot>();
            var s = Get(INDEX);
            if (!string.IsNullOrEmpty(s))
            {
                try
                {
                    var r = JsonUtility.FromJson<Rows>("{\"a\":" + s + "}");
                    if (r?.a != null) foreach (var x in r.a) if (!string.IsNullOrEmpty(x.id)) list.Add(new Slot { id = x.id, name = x.name ?? "도시", pop = x.pop, money = x.money, day = x.day, at = (long)x.at });
                }
                catch { }
            }
            // The web version's single save from before slots.
            if (!list.Any(x => x.id == "main") && !string.IsNullOrEmpty(Get(KEY))) list.Add(new Slot { id = "main", name = "저장된 도시", at = 0 });
            return list;
        }

        static bool WriteIndex(List<Slot> list)
        {
            string J(string t) => "\"" + (t ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\t", " ") + "\"";
            string N(double d) => d.ToString("R", CultureInfo.InvariantCulture);
            return Set(INDEX, "[" + string.Join(",", list.Select(x => $"{{\"id\":{J(x.id)},\"name\":{J(x.name)},\"pop\":{N(x.pop)},\"day\":{x.day},\"money\":{N(x.money)},\"at\":{x.at}}}")) + "]");
        }

        /// <summary>Copies saves written by earlier builds of this version (PlayerPrefs 'city.slot.*') into the shared place, once.</summary>
        static void MoveOldSaves()
        {
            if (PlayerPrefs.GetInt("city.slots.moved", 0) == 1) return;
            var old = PlayerPrefs.GetString("city.slots", "");
            if (old == "") { PlayerPrefs.SetInt("city.slots.moved", 1); PlayerPrefs.Save(); return; }
            var list = ReadIndex();
            bool ok = true;
            foreach (var line in old.Split('\n'))
            {
                var f = line.Split('\t');
                if (f.Length < 6) continue;
                string id = f[0];
                var data = PlayerPrefs.GetString("city.slot." + id, "");
                if (data == "" || list.Any(x => x.id == id)) continue;
                if (!Set(SlotKey(id), data)) { ok = false; continue; }
                double.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var pop);
                int.TryParse(f[3], out var day);
                double.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var money);
                long.TryParse(f[5], out var at);
                list.Add(new Slot { id = id, name = f[1], pop = pop, day = day, money = money, at = at });
            }
            if (WriteIndex(list) && ok) { PlayerPrefs.SetInt("city.slots.moved", 1); PlayerPrefs.Save(); }
        }

        public static List<Slot> List()
        {
            MoveOldSaves();
            return ReadIndex().OrderByDescending(x => x.at).ToList();
        }

        static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static bool Save(World w, bool upload = true)
        {
            try
            {
                w.slot ??= "c" + Convert.ToString(Now, 16);
                string packed = NaeDosi.Save.pack(w);
                if (!Set(SlotKey(w.slot), packed)) return false;
                var list = List().Where(x => x.id != w.slot).ToList();
                var meta = new Slot { id = w.slot, name = w.name, pop = w.stats.pop, day = w.day, money = Math.Round(w.money), at = Now };
                list.Add(meta);
                bool ok = WriteIndex(list);
                // Signed in with Google: the same save goes to the account too.
                if (ok && upload) Cloud.I?.Upload(meta, packed);
                return ok;
            }
            catch { return false; }
        }

        public static World Load(string id)
        {
            try
            {
                var s = Get(SlotKey(id));
                if (string.IsNullOrEmpty(s)) s = PlayerPrefs.GetString("city.slot." + id, ""); // an earlier build's save not yet copied
                var w = !string.IsNullOrEmpty(s) ? NaeDosi.Save.unpack(s) : null;
                if (w != null) w.slot = id;
                return w;
            }
            catch { return null; }
        }

        /// <summary>
        /// Saves without stalling the game: only turning the city into text happens on the game's thread; packing it runs in
        /// the browser's own compressor (web) or on a worker thread (app), and `done` gets the outcome a few frames later.
        /// </summary>
        public static void SaveAsync(World w, bool upload, Action<bool> done)
        {
            w.slot ??= "c" + Convert.ToString(Now, 16);
            var meta = new Slot { id = w.slot, name = w.name, pop = w.stats.pop, day = w.day, money = Math.Round(w.money), at = Now };
            NaeDosi.Save.Snapshot snap;
            try { snap = NaeDosi.Save.snapshot(w); } catch { done?.Invoke(false); return; }
            AsyncSaver.Run(SlotKey(w.slot), snap, (state, packed) =>
            {
                if (state == "nojs") { done?.Invoke(Save(w, upload)); return; } // this browser can't: pack it here
                bool ok = state == "ok";
#if !(UNITY_WEBGL && !UNITY_EDITOR)
                if (ok) ok = Set(SlotKey(meta.id), packed);
#endif
                if (ok)
                {
                    var list = List().Where(x => x.id != meta.id).ToList();
                    list.Add(meta);
                    ok = WriteIndex(list);
                    if (ok && upload) Cloud.I?.Upload(meta, packed);
                }
                done?.Invoke(ok);
            });
        }

        /// <summary>A city fetched from the account: stored here like any save (keeping its id and when it was saved).</summary>
        public static bool Store(Slot meta, string packed)
        {
            if (!Set(SlotKey(meta.id), packed)) return false;
            var list = List().Where(x => x.id != meta.id).ToList();
            list.Add(meta);
            return WriteIndex(list);
        }

        public static void Delete(string id)
        {
            Cloud.I?.Delete(id);
            Remove(SlotKey(id));
            PlayerPrefs.DeleteKey("city.slot." + id);
            WriteIndex(List().Where(x => x.id != id).ToList());
        }
    }
}
