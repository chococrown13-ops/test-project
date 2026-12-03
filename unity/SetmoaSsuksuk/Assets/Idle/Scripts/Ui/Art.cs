using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ssuksuk.Idle
{
    /// <summary>
    /// Spirit pictures: Resources/Spirits/&lt;id&gt;-&lt;star&gt;.png. The prototype ships the old SVG spirits as PNGs;
    /// the Gemini pictures replace them file for file.
    /// </summary>
    public static class Art
    {
        static readonly Dictionary<string, Texture2D> cache = new();
        public static Texture2D Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (!cache.TryGetValue(key, out var t)) cache[key] = t = Resources.Load<Texture2D>("Spirits/" + key);
            return t;
        }

        /// <summary>Battle pixel art: Resources/Pixel/&lt;key&gt;.png (point-filtered, shown at 3x).</summary>
        public static Texture2D Pixel(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (!cache.TryGetValue("px:" + key, out var t)) cache["px:" + key] = t = Resources.Load<Texture2D>("Pixel/" + key);
            return t;
        }

        /// <summary>A vertical gradient (top colour first), for backgrounds UI Toolkit cannot draw on its own.</summary>
        public static Texture2D Gradient(params string[] hex)
        {
            const int H = 256;
            var tex = new Texture2D(1, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var cs = Array.ConvertAll(hex, h => { ColorUtility.TryParseHtmlString(h, out var c); return c; });
            for (int y = 0; y < H; y++)
            {
                float t = 1f - y / (H - 1f), f = t * (cs.Length - 1);
                int i = Mathf.Min((int)f, cs.Length - 2);
                tex.SetPixel(0, y, Color.Lerp(cs[i], cs[i + 1], f - i));
            }
            tex.Apply();
            return tex;
        }
    }

    /// <summary>The save file on the phone. Written after every change and when the app goes to the background.</summary>
    public static class SaveStore
    {
        static string PathOf => System.IO.Path.Combine(Application.persistentDataPath, "idle.json");

        public static Account Load()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // In the browser: PlayerPrefs (kept in the page's storage), since files there need extra syncing.
            try
            {
                var js = PlayerPrefs.GetString("idle", "");
                if (js.Length > 0) { var w = JsonUtility.FromJson<Account>(js); if (w != null && w.heroes.Count > 0) { if (w.team == null || w.team.Length != 5) w.team = new string[5]; w.Upgrade(); return w; } }
            }
            catch (Exception e) { Debug.LogWarning("save unreadable: " + e.Message); }
            return Account.New(DateTime.UtcNow);
#endif
            try
            {
                if (File.Exists(PathOf))
                {
                    var a = JsonUtility.FromJson<Account>(File.ReadAllText(PathOf));
                    if (a != null && a.heroes.Count > 0)
                    {
                        if (a.team == null || a.team.Length != 5) a.team = new string[5];
                        a.Upgrade();
                        return a;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("save unreadable, starting over: " + e.Message); }
            return Account.New(DateTime.UtcNow);
        }

        public static void Save(Account a)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            PlayerPrefs.SetString("idle", JsonUtility.ToJson(a)); PlayerPrefs.Save(); return;
#endif
            try
            {
                var tmp = PathOf + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(a));
                if (File.Exists(PathOf)) File.Delete(PathOf);
                File.Move(tmp, PathOf);
            }
            catch (Exception e) { Debug.LogWarning("save failed: " + e.Message); }
        }

        public static void Wipe()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            PlayerPrefs.DeleteKey("idle"); PlayerPrefs.Save(); return;
#endif
            try { if (File.Exists(PathOf)) File.Delete(PathOf); } catch { }
        }
    }

    public static class Fmt
    {
        /// <summary>Korean short numbers: 9,999 · 1.2만 · 3.4억.</summary>
        public static string N(double v)
        {
            v = Math.Floor(v);
            if (v < 10000) return v.ToString("#,0");
            if (v < 100000000) return (v / 10000).ToString(v < 100000 ? "0.#" : "0") + "만";
            return (v / 100000000).ToString("0.#") + "억";
        }

        public static string Dur(double minutes)
        {
            int m = (int)minutes;
            return m >= 60 ? $"{m / 60}시간 {m % 60}분" : $"{m}분";
        }

        public static string Stars(int s) => new string('★', s) + new string('☆', 3 - s);
    }
}
