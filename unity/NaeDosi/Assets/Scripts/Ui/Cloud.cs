using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
#if (UNITY_WEBGL || UNITY_ANDROID) && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace NaeDosi.Ui
{
    /// <summary>
    /// Cities kept with a Google account, so a city saved on one device opens on another (Firebase: Google sign-in and Firestore).
    /// Sign-in: in the browser Firebase's own popup (the page's script, see the WebGL template); in the Android app the phone's
    /// Google account sheet (Credential Manager, Plugins/Android), whose Google ID token is traded for a Firebase session here.
    /// Storage is Firestore's REST API from C#, the same on both: users/{uid}/cities/{slot} holds what the list shows
    /// (name, people, day, money, when) and users/{uid}/cities/{slot}/parts/{k} the packed city in pieces under the 1 MB document limit.
    /// </summary>
    public sealed class Cloud : MonoBehaviour
    {
        // The project's public web settings (not secrets: every web page using Firebase carries them).
        public const string API_KEY = "AIzaSyBW0pOUtq05K0HMm8bi0fXxRy4J5lKXMOw";
        public const string PROJECT = "mycity-bigger";
        /// <summary>The OAuth web client the Android sign-in asks for a token for (Firebase › Authentication › Google › 웹 클라이언트 ID).</summary>
        public const string WEB_CLIENT_ID = "861326285821-3mbtecdj6h57v1e59t4nvmhb5ck1dl0j.apps.googleusercontent.com";
        const int PIECE = 900_000;
        static string Base => $"https://firestore.googleapis.com/v1/projects/{PROJECT}/databases/(default)/documents";

        public static Cloud I;
        public string uid, email, name;
        public bool SignedIn => !string.IsNullOrEmpty(uid) && !string.IsNullOrEmpty(idToken);
        public event Action Changed;
        string idToken, refreshToken;
        float tokenUntil;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void CloudSignIn();
        [DllImport("__Internal")] static extern void CloudSignOut();
        [DllImport("__Internal")] static extern void CloudWatch(string go);
#endif

        public static Cloud Boot()
        {
            if (I != null) return I;
            var g = new GameObject("Cloud"); DontDestroyOnLoad(g);
            I = g.AddComponent<Cloud>();
            return I;
        }

        void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            CloudWatch(gameObject.name);
#else
            // The app keeps its session as a refresh token; trade it for a fresh ID token now.
            refreshToken = PlayerPrefs.GetString("cloud.refresh", "");
            email = PlayerPrefs.GetString("cloud.email", ""); name = PlayerPrefs.GetString("cloud.name", "");
            if (refreshToken != "") StartCoroutine(Refresh(null));
#endif
        }

        // ---------------------------------------------------------------- signing in and out

        public string lastError;

        public void SignIn()
        {
            lastError = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            CloudSignIn();
#elif UNITY_ANDROID && !UNITY_EDITOR
            if (string.IsNullOrEmpty(WEB_CLIENT_ID)) { lastError = "앱 로그인 설정이 아직 안 됐어요."; Changed?.Invoke(); return; }
            using var bridge = new AndroidJavaClass("com.naedosi.signin.GoogleSignInBridge");
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            var act = player.GetStatic<AndroidJavaObject>("currentActivity");
            bridge.CallStatic("signIn", act, WEB_CLIENT_ID, gameObject.name, nameof(OnGoogleToken));
#else
            lastError = "에디터에서는 로그인할 수 없어요."; Changed?.Invoke();
#endif
        }

        public void SignOut()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            CloudSignOut();
#endif
            uid = idToken = refreshToken = email = name = null;
            PlayerPrefs.DeleteKey("cloud.refresh"); PlayerPrefs.DeleteKey("cloud.email"); PlayerPrefs.DeleteKey("cloud.name"); PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>From the page's script: "uid\temail\tname\tidToken" whenever the session or its token changes, "" when signed out, "!message" on a failed sign-in.</summary>
        public void OnWebAuth(string s)
        {
            if (s.StartsWith("!")) { lastError = s.Substring(1); Changed?.Invoke(); return; }
            var f = s.Split('\t');
            if (f.Length < 4 || f[0] == "") { uid = idToken = null; Changed?.Invoke(); return; }
            uid = f[0]; email = f[1]; name = f[2]; idToken = f[3]; tokenUntil = Time.realtimeSinceStartup + 50 * 60;
            Changed?.Invoke();
        }

        /// <summary>From the Android plugin: "ok|googleIdToken" or "err|message".</summary>
        public void OnGoogleToken(string s)
        {
            if (!s.StartsWith("ok|")) { lastError = s.StartsWith("err|") ? "로그인하지 못했어요. " + s.Substring(4) : s; Changed?.Invoke(); return; }
            StartCoroutine(SignInWithIdp(s.Substring(3)));
        }

        IEnumerator SignInWithIdp(string googleIdToken)
        {
            string body = "{\"postBody\":\"id_token=" + googleIdToken + "&providerId=google.com\",\"requestUri\":\"http://localhost\",\"returnSecureToken\":true,\"returnIdpCredential\":true}";
            using var r = Post($"https://identitytoolkit.googleapis.com/v1/accounts:signInWithIdp?key={API_KEY}", body);
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) { lastError = "로그인하지 못했어요. " + r.error; Changed?.Invoke(); yield break; }
            var o = Json.Parse(r.downloadHandler.text) as Dictionary<string, object>;
            uid = Str(o, "localId"); idToken = Str(o, "idToken"); refreshToken = Str(o, "refreshToken");
            email = Str(o, "email"); name = Str(o, "displayName") ?? Str(o, "fullName") ?? "";
            tokenUntil = Time.realtimeSinceStartup + (float)Num(o, "expiresIn", 3600) - 300;
            PlayerPrefs.SetString("cloud.refresh", refreshToken); PlayerPrefs.SetString("cloud.email", email ?? ""); PlayerPrefs.SetString("cloud.name", name ?? ""); PlayerPrefs.Save();
            Changed?.Invoke();
        }

        IEnumerator Refresh(Action then)
        {
            using var r = new UnityWebRequest($"https://securetoken.googleapis.com/v1/token?key={API_KEY}", "POST");
            r.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("grant_type=refresh_token&refresh_token=" + UnityWebRequest.EscapeURL(refreshToken)));
            r.downloadHandler = new DownloadHandlerBuffer();
            r.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
            yield return r.SendWebRequest();
            if (r.result == UnityWebRequest.Result.Success)
            {
                var o = Json.Parse(r.downloadHandler.text) as Dictionary<string, object>;
                idToken = Str(o, "id_token"); refreshToken = Str(o, "refresh_token") ?? refreshToken; uid = Str(o, "user_id");
                tokenUntil = Time.realtimeSinceStartup + (float)Num(o, "expires_in", 3600) - 300;
                PlayerPrefs.SetString("cloud.refresh", refreshToken); PlayerPrefs.Save();
                Changed?.Invoke();
            }
            else if (r.responseCode == 400) SignOut(); // the session was revoked
            then?.Invoke();
        }

        /// <summary>Runs `go` once the ID token is fresh (the page's script refreshes its own; the app trades its refresh token).</summary>
        IEnumerator Fresh(Func<IEnumerator> go)
        {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            if (!string.IsNullOrEmpty(refreshToken) && Time.realtimeSinceStartup > tokenUntil) yield return Refresh(null);
#endif
            if (!SignedIn) yield break;
            yield return go();
        }

        // ---------------------------------------------------------------- the cities

        public sealed class Entry { public string id, name; public double pop, money; public int day; public long at; }

        /// <summary>Uploads a packed city (the newest wins if several are queued while one is on its way).</summary>
        public void Upload(Slots.Slot meta, string packed)
        {
            if (!SignedIn || meta == null || string.IsNullOrEmpty(packed)) return;
            pending[meta.id] = (meta, packed);
            if (!uploading) StartCoroutine(UploadLoop());
        }
        readonly Dictionary<string, (Slots.Slot meta, string data)> pending = new Dictionary<string, (Slots.Slot, string)>();
        bool uploading;
        public string uploadError;

        IEnumerator UploadLoop()
        {
            uploading = true;
            while (pending.Count > 0)
            {
                string id = null; foreach (var k in pending.Keys) { id = k; break; }
                var (meta, data) = pending[id]; pending.Remove(id);
                yield return Fresh(() => PutCity(meta, data));
            }
            uploading = false;
        }

        IEnumerator PutCity(Slots.Slot m, string data)
        {
            int n = (data.Length + PIECE - 1) / PIECE;
            string doc = $"{Base}/users/{uid}/cities/{m.id}";
            for (int k = 0; k < n; k++)
            {
                string piece = data.Substring(k * PIECE, Math.Min(PIECE, data.Length - k * PIECE));
                using var p = Patch($"{doc}/parts/p{k:000}", "{\"fields\":{\"d\":{\"stringValue\":" + Json.Quote(piece) + "}}}");
                yield return p.SendWebRequest();
                if (p.result != UnityWebRequest.Result.Success) { uploadError = p.error; Debug.LogWarning("cloud upload " + p.error + " " + p.downloadHandler.text); yield break; }
            }
            string F(string v) => "{\"stringValue\":" + Json.Quote(v ?? "") + "}";
            string D(double v) => "{\"doubleValue\":" + v.ToString("R", CultureInfo.InvariantCulture) + "}";
            string I(long v) => "{\"integerValue\":\"" + v + "\"}";
            using var r = Patch(doc, "{\"fields\":{\"name\":" + F(m.name) + ",\"pop\":" + D(m.pop) + ",\"money\":" + D(m.money) + ",\"day\":" + I(m.day) + ",\"at\":" + I(m.at) + ",\"parts\":" + I(n) + "}}");
            yield return r.SendWebRequest();
            uploadError = r.result == UnityWebRequest.Result.Success ? null : r.error;
            // Pieces beyond the new count (the city got smaller) are left over from before: remove them.
            for (int k = n; k < n + 4; k++) { using var d = Auth(UnityWebRequest.Delete($"{doc}/parts/p{k:000}")); yield return d.SendWebRequest(); }
        }

        public void List(Action<List<Entry>, string> done) => StartCoroutine(Fresh(() => GetList(done)));

        IEnumerator GetList(Action<List<Entry>, string> done)
        {
            using var r = Auth(UnityWebRequest.Get($"{Base}/users/{uid}/cities?pageSize=100"));
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) { done(null, r.error); yield break; }
            var list = new List<Entry>();
            var o = Json.Parse(r.downloadHandler.text) as Dictionary<string, object>;
            if (o != null && o.TryGetValue("documents", out var docs) && docs is List<object> arr)
                foreach (var d in arr)
                {
                    var dd = d as Dictionary<string, object>; var f = dd?["fields"] as Dictionary<string, object>;
                    if (f == null) continue;
                    string full = Str(dd, "name");
                    list.Add(new Entry { id = full.Substring(full.LastIndexOf('/') + 1), name = Field(f, "name"), pop = FieldNum(f, "pop"), money = FieldNum(f, "money"), day = (int)FieldNum(f, "day"), at = (long)FieldNum(f, "at") });
                }
            done(list, null);
        }

        public void Download(string id, Action<string, string> done) => StartCoroutine(Fresh(() => GetCity(id, done)));

        IEnumerator GetCity(string id, Action<string, string> done)
        {
            string doc = $"{Base}/users/{uid}/cities/{id}";
            using var h = Auth(UnityWebRequest.Get(doc));
            yield return h.SendWebRequest();
            if (h.result != UnityWebRequest.Result.Success) { done(null, h.error); yield break; }
            var f = (Json.Parse(h.downloadHandler.text) as Dictionary<string, object>)?["fields"] as Dictionary<string, object>;
            int n = (int)FieldNum(f, "parts");
            var sb = new StringBuilder();
            for (int k = 0; k < n; k++)
            {
                using var p = Auth(UnityWebRequest.Get($"{doc}/parts/p{k:000}"));
                yield return p.SendWebRequest();
                if (p.result != UnityWebRequest.Result.Success) { done(null, p.error); yield break; }
                var pf = (Json.Parse(p.downloadHandler.text) as Dictionary<string, object>)?["fields"] as Dictionary<string, object>;
                sb.Append(Field(pf, "d"));
            }
            done(sb.ToString(), null);
        }

        public void Delete(string id)
        {
            if (!SignedIn) return;
            StartCoroutine(Fresh(() => DeleteCity(id)));
        }

        IEnumerator DeleteCity(string id)
        {
            string doc = $"{Base}/users/{uid}/cities/{id}";
            for (int k = 0; k < 16; k++) { using var d = Auth(UnityWebRequest.Delete($"{doc}/parts/p{k:000}")); yield return d.SendWebRequest(); }
            using var r = Auth(UnityWebRequest.Delete(doc)); yield return r.SendWebRequest();
        }

        // ---------------------------------------------------------------- requests

        UnityWebRequest Auth(UnityWebRequest r) { r.SetRequestHeader("Authorization", "Bearer " + idToken); if (r.downloadHandler == null) r.downloadHandler = new DownloadHandlerBuffer(); return r; }
        static UnityWebRequest Post(string url, string json)
        {
            var r = new UnityWebRequest(url, "POST") { uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)), downloadHandler = new DownloadHandlerBuffer() };
            r.SetRequestHeader("Content-Type", "application/json");
            return r;
        }
        UnityWebRequest Patch(string url, string json)
        {
            var r = new UnityWebRequest(url, "PATCH") { uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)), downloadHandler = new DownloadHandlerBuffer() };
            r.SetRequestHeader("Content-Type", "application/json");
            return Auth(r);
        }

        static string Str(Dictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v as string : null;
        static double Num(Dictionary<string, object> o, string k, double fallback) { var s = Str(o, k); return s != null && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : o != null && o.TryGetValue(k, out var v) && v is double dv ? dv : fallback; }
        static string Field(Dictionary<string, object> f, string k) => f != null && f.TryGetValue(k, out var v) && v is Dictionary<string, object> d && d.TryGetValue("stringValue", out var s) ? s as string : "";
        static double FieldNum(Dictionary<string, object> f, string k)
        {
            if (f == null || !f.TryGetValue(k, out var v) || !(v is Dictionary<string, object> d)) return 0;
            if (d.TryGetValue("doubleValue", out var x)) return x is double xd ? xd : 0;
            if (d.TryGetValue("integerValue", out var i) && i is string si && double.TryParse(si, NumberStyles.Float, CultureInfo.InvariantCulture, out var di)) return di;
            return 0;
        }
    }

    /// <summary>A small JSON reader (objects, arrays, strings, numbers, true/false/null) and string quoting.</summary>
    public static class Json
    {
        public static object Parse(string s) { int i = 0; try { return Value(s, ref i); } catch { return null; } }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var o = new Dictionary<string, object>(); i++; Ws(s, ref i);
                if (s[i] == '}') { i++; return o; }
                while (true) { Ws(s, ref i); string k = Str(s, ref i); Ws(s, ref i); i++; o[k] = Value(s, ref i); Ws(s, ref i); if (s[i] == ',') { i++; continue; } i++; return o; }
            }
            if (c == '[')
            {
                var a = new List<object>(); i++; Ws(s, ref i);
                if (s[i] == ']') { i++; return a; }
                while (true) { a.Add(Value(s, ref i)); Ws(s, ref i); if (s[i] == ',') { i++; continue; } i++; return a; }
            }
            if (c == '"') return Str(s, ref i);
            // compare in place: Substring(i) copied the whole rest of the text for every value, and the web build
            // cannot collect garbage inside one frame, so a 2 MB map file grew the heap to 4 GB and crashed
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }
        static string Str(string s, ref int i)
        {
            var sb = new StringBuilder(); i++;
            while (s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    i++; char e = s[i];
                    if (e == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                    else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e == 'b' ? '\b' : e == 'f' ? '\f' : e);
                }
                else sb.Append(s[i]);
                i++;
            }
            i++;
            return sb.ToString();
        }
        public static string Quote(string v)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in v)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
