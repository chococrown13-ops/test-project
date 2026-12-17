// 언어: 게임 데이터와 규칙은 한국어 그대로 두고, 화면에 그릴 때만 바꿈 (L.T).
// 문구표 Resources/Lang/en.txt 한 줄 = 한국어<TAB>영어. {0}이 있으면 틀: 자리에 들어간 말도 다시 찾아 바꿈.
// 문구표는 Lang/extract.py가 코드에서 모아 갱신함.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DemonKing
{
    public static class L
    {
        public static bool En { get; private set; }
        static Dictionary<string, string> exact = new Dictionary<string, string>();
        static List<(Regex re, string en, HashSet<string> glued)> templates = new List<(Regex, string, HashSet<string>)>();
        static readonly Dictionary<string, string> cache = new Dictionary<string, string>();
        public static readonly HashSet<string> Missing = new HashSet<string>();   // 시험용: 못 바꾼 문구
        public static bool LogMissing;   // 시험용 주소(debug=)면 못 바꾼 문구를 콘솔에 LANGMISS|로 남김
        static readonly Regex Hangul = new Regex("[가-힣]");
        static bool loaded;

        public static void Set(bool en, string table = null)
        {
            En = en; cache.Clear();
            if (!en || loaded) return;
            if (table == null) { var a = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Lang/en"); table = a ? a.text : ""; }
            Load(table);
        }

        public static void Load(string table)
        {
            exact = new Dictionary<string, string>(); var tpl = new List<(Regex re, string en, int lit, HashSet<string> glued)>();
            foreach (var raw in table.Split('\n'))
            {
                int tab = raw.IndexOf('\t'); if (tab <= 0) continue;
                string ko = Unesc(raw.Substring(0, tab)), en = Unesc(raw.Substring(tab + 1).TrimEnd('\r'));
                if (en.Length == 0) continue;
                if (!Regex.IsMatch(ko, @"\{\d+\}")) { exact[ko] = en; var kt = ko.Trim(); if (kt != ko && kt.Length > 0 && !exact.ContainsKey(kt)) exact[kt] = en.Trim(); continue; }
                var parts = Regex.Split(ko, @"(\{\d+\})"); var sb = new StringBuilder("^"); int lit = 0; var glued = new HashSet<string>();
                for (int pi = 0; pi < parts.Length; pi++)
                {
                    var p = parts[pi];
                    var m = Regex.Match(p, @"^\{(\d+)\}$");
                    if (m.Success)
                    {
                        sb.Append("(?<h").Append(m.Groups[1].Value).Append(">.+?)");
                        // 한글에 바로 붙은 자리("{0}무리", "{0}의")에는 숫자나 표에 그대로 있는 말(이름)만 들어감
                        bool before = pi > 0 && parts[pi - 1].Length > 0 && Hangul.IsMatch(parts[pi - 1].Substring(parts[pi - 1].Length - 1));
                        bool after = pi + 1 < parts.Length && parts[pi + 1].Length > 0 && Hangul.IsMatch(parts[pi + 1].Substring(0, 1));
                        if (before || after) glued.Add("h" + m.Groups[1].Value);
                    }
                    else { sb.Append(Regex.Escape(p)); lit += Hangul.Matches(p).Count * 2 + p.Length; }
                }
                if (lit == 0) continue;
                tpl.Add((new Regex(sb.Append("$").ToString(), RegexOptions.Singleline), en, lit, glued));
            }
            templates = tpl.OrderByDescending(t => t.lit).Select(t => (t.re, t.en, t.glued)).ToList();
            loaded = true; cache.Clear();
        }

        static string Unesc(string s) => s.Replace("\\n", "\n").Replace("\\t", "\t").Replace("\\\\", "\\");

        public static string T(string s)
        {
            if (!En || string.IsNullOrEmpty(s) || !Hangul.IsMatch(s)) return s;
            if (cache.TryGetValue(s, out var hit)) return hit;
            var r = Find(s, 0) ?? s;
            if (r == s && Missing.Add(s) && LogMissing) UnityEngine.Debug.Log("LANGMISS|" + s.Replace("\n", "\\n"));
            cache[s] = r; return r;
        }

        static string Find(string s, int depth)
        {
            if (!Hangul.IsMatch(s)) return s;
            if (exact.TryGetValue(s, out var e)) return e;
            if (depth > 4) return null;
            foreach (var (re, en, glued) in templates)
            {
                var m = re.Match(s); if (!m.Success) continue;
                bool ok = true;
                var outp = Regex.Replace(en, @"\{(\d+)\}", h =>
                {
                    var g = m.Groups["h" + h.Groups[1].Value]; if (!g.Success) return h.Value;
                    string sub;
                    if (glued.Contains("h" + h.Groups[1].Value) && Hangul.IsMatch(g.Value)) sub = exact.TryGetValue(g.Value, out var ex) ? ex : null;
                    else sub = Find(g.Value, depth + 1);
                    if (sub == null) { ok = false; return g.Value; }
                    return sub;
                });
                if (ok) return outp;
            }
            // 여러 줄, 가운데점으로 이은 꼬리표, 앞뒤 공백은 나눠서 바꿈
            foreach (var sep in new[] { "\n", " · ", " / ", "  " })
                if (s.Contains(sep))
                {
                    var parts = s.Split(new[] { sep }, System.StringSplitOptions.None).Select(p => p.Length == 0 ? p : Find(p, depth + 1)).ToList();
                    if (parts.All(p => p != null)) return string.Join(sep, parts);
                }
            var t = s.Trim();
            if (t.Length != s.Length && t.Length > 0) { var f = Find(t, depth + 1); if (f != null) return s.Substring(0, s.IndexOf(t)) + f + s.Substring(s.IndexOf(t) + t.Length); }
            if (s.Contains("<"))   // 꾸밈 태그 사이 글만 따로
            {
                var segs = Regex.Split(s, "(<[^>]+>)"); bool ok = true;
                for (int i = 0; i < segs.Length && ok; i++)
                    if (segs[i].Length > 0 && segs[i][0] != '<') { var f = Find(segs[i], depth + 1); if (f == null) ok = false; else segs[i] = f; }
                if (ok) return string.Concat(segs);
            }
            var num = Regex.Match(s, @"^(.*?[가-힣)])( ×?[\d][\d/,.]*)$", RegexOptions.Singleline);   // "인간 2/3", "방패 치기 ×3"
            if (num.Success) { var f = Find(num.Groups[1].Value, depth + 1); if (f != null) return f + num.Groups[2].Value; }
            if (!s.Contains("\n"))   // 칭호 + 이름, 종족 + 직업처럼 띄어 쓴 두 말
                for (int i = s.IndexOf(' '); i > 0; i = s.IndexOf(' ', i + 1))
                {
                    var a = Find(s.Substring(0, i), depth + 1); if (a == null) continue;
                    var b = Find(s.Substring(i + 1), depth + 1); if (b != null) return a + " " + b;
                }
            return null;
        }
    }
}
