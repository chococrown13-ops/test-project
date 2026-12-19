// 화면 UI: 위 막대(돈·사람·날짜·속도), 아래 도구 막대, 도구 옵션, 스케치 정보 창, 알림.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HandCity
{
    public partial class Game
    {
        RectTransform hintBox;
        TextMeshProUGUI tName, tDate, tMoney, tPeople, tJobs, tNet, tHint, tHelp, tPeopleSub, tJobsSub;
        readonly RectTransform[] dBar = new RectTransform[3]; readonly Image[] dFill = new Image[3]; readonly TextMeshProUGUI[] dNote = new TextMeshProUGUI[3];
        readonly Dictionary<ToolId, Image> toolBtn = new();
        readonly Image[] speedBtn = new Image[3];
        RectTransform optBar, toastBox, skPanel, skBtns;
        TextMeshProUGUI skTitle, skBody, skErrT; Button skMerge;
        readonly List<(RectTransform rt, float until)> toasts = new();

        static readonly (ToolId t, string name, string key)[] Tools =
        {
            (ToolId.Select, "선택", "V"),
            (ToolId.Street, "거리", "1"), (ToolId.Avenue, "대로", "2"), (ToolId.Path, "산책로", "3"), (ToolId.Highway, "고속도로", "H"),
            (ToolId.House, "주택", "4"), (ToolId.Shop, "상점", "5"), (ToolId.Office, "사무실", "6"), (ToolId.Park, "공원", "P"), (ToolId.School, "학교", "K"),
            (ToolId.Tree, "나무", "7"), (ToolId.Grass, "풀", "8"), (ToolId.Sand, "모래", "9"), (ToolId.Rock, "바위", ""), (ToolId.Water, "물", "0"),
            (ToolId.Erase, "헐기", "X"),
        };

        static RectTransform Pin(RectTransform rt, Vector2 anchor, Vector2 pos) { Ui.Anchor(rt, anchor); rt.anchoredPosition = pos; return rt; }

        void BuildUi()
        {
            var R = Ui.Root;
            // ---- 위 막대
            var top = Pin(Ui.Box(R, 0, 0, 1240, 76, Ui.Paper, true, "top"), new Vector2(.5f, 1), new Vector2(0, -14));
            tName = Ui.Text(top, W.Name, 24, 6, 300, 36, 30, Ui.Ink, TextAlignmentOptions.Left, true);
            tDate = Ui.Text(top, "", 24, 40, 300, 30, 21, Ui.Dim);
            tMoney = Stat(top, 330, "돈"); tPeople = Stat(top, 540, "주민"); tJobs = Stat(top, 690, "일자리"); tNet = Stat(top, 840, "이번 달");
            tPeopleSub = Ui.Text(top, "", 540, 8, 140, 26, 16, Ui.Dim, TextAlignmentOptions.Right); tJobsSub = Ui.Text(top, "", 690, 8, 140, 26, 16, Ui.Dim, TextAlignmentOptions.Right);
            // ---- 수요 막대 (주거·상업·업무, 2026-12-19): 위 막대 바로 밑
            var dem = Pin(Ui.Box(R, 0, 0, 600, 44, Ui.Paper, true, "demand"), new Vector2(.5f, 1), new Vector2(0, -96));
            string[] dn = { "주거", "상업", "업무" };
            for (int i = 0; i < 3; i++)
            {
                float x0 = 16 + i * 196;
                Ui.Text(dem, dn[i], x0, 9, 50, 26, 19, Ui.Ink, TextAlignmentOptions.Left, true);
                Ui.Box(dem, x0 + 48, 16, 120, 12, Ui.Line, true, "track");
                dBar[i] = Ui.Box(dem, x0 + 48, 16, 0, 12, Look.Hex(new[] { "#3f8f5a", "#4f86c6", "#d99a2b" }[i]), true, "fill"); dFill[i] = dBar[i].GetComponent<Image>();
                dNote[i] = Ui.Text(dem, "", x0 + 48, 13, 120, 20, 14, Ui.Dim, TextAlignmentOptions.Center);
            }
            string[] sp = { "Ⅱ", "▶", "▶▶" };
            for (int i = 0; i < 3; i++) { int k = i == 2 ? 3 : i; var b = Ui.Btn(top, sp[i], 1000 + i * 62, 14, 56, 48, () => speed = k, Ui.Line, 22); speedBtn[i] = b.GetComponent<Image>(); }
            var save = Ui.Btn(R, "저장", 0, 0, 96, 48, () => { Persist.Save(W); Toast("저장했어요"); }, Ui.Accent, 22);
            Pin((RectTransform)save.transform, new Vector2(1, 1), new Vector2(-20, -28));
            // 시간: 낮 → 노을 → 밤 → 자동(흐름) 차례로
            var tod = Ui.Btn(R, Sky.ModeNames[(int)Sky.Current], 0, 0, 96, 48, () => { }, Ui.Line, 22);
            var todText = tod.GetComponentInChildren<TextMeshProUGUI>();
            tod.onClick.AddListener(() => { Sky.Set((Sky.Mode)(((int)Sky.Current + 1) % 4)); todText.text = Sky.ModeNames[(int)Sky.Current]; Toast(Sky.Current == Sky.Mode.Auto ? "시간이 흘러요 · 1배속 6분에 하루" : $"{Sky.ModeNames[(int)Sky.Current]}으로 고정"); });
            Pin((RectTransform)tod.transform, new Vector2(1, 1), new Vector2(-126, -28));

            // ---- 아래 도구 막대
            float bw = 84, gap = 6, sepW = 18; int groups = 5;
            float total = Tools.Length * bw + (Tools.Length - 1) * gap + (groups - 1) * sepW + 32;
            var bar = Pin(Ui.Box(R, 0, 0, total, 96, Ui.Paper, true, "tools"), new Vector2(.5f, 0), new Vector2(0, 16));
            float x = 16; ToolId prev = ToolId.Select;
            foreach (var (t, name, key) in Tools)
            {
                if (Group(t) != Group(prev)) { var s = Ui.Box(bar, x + 3, 18, 2, 60, Ui.Line, false); x += sepW; }
                prev = t;
                var tt = t; var b = Ui.Btn(bar, "", x, 12, bw, 72, () => SetTool(tt), Color.white);
                var bt = b.transform;
                Ui.Text(bt, name, 0, 10, bw, 34, 24, Ui.Ink, TextAlignmentOptions.Center, true);
                Ui.Text(bt, key, 0, 44, bw, 22, 17, Ui.Dim, TextAlignmentOptions.Center);
                toolBtn[t] = b.GetComponent<Image>();
                x += bw + gap;
            }
            optBar = Pin(Ui.Box(R, 0, 0, 10, 54, new Color(0, 0, 0, 0), true, "opts"), new Vector2(.5f, 0), new Vector2(0, 122));
            hintBox = Pin(Ui.Box(R, 0, 0, 10, 44, new Color(1, 1, 1, .86f), true, "hint"), new Vector2(.5f, 0), new Vector2(0, 186));
            hintBox.GetComponent<Image>().raycastTarget = false;
            tHint = Ui.Text(hintBox, "", 0, 0, 10, 44, 22, Ui.Ink, TextAlignmentOptions.Center);
            hintBox.gameObject.SetActive(false);

            // ---- 도움말
            var help = Pin(Ui.Box(R, 0, 0, 300, 200, new Color(1, 1, 1, .78f), true, "help"), new Vector2(0, 0), new Vector2(18, 130));
            tHelp = Ui.Text(help, "WASD 이동 · Q/E 돌리기\n휠·+/- 확대 · 오른쪽 끌기 돌리기\n가운데 끌기 옮기기\nEnter 확정 · Esc 취소\nCtrl+Z 되돌리기 · Space 멈춤\n[ ] 붓 크기 · Tab 긋기 방식", 16, 12, 270, 180, 18, Ui.Dim);
            help.GetComponent<Image>().raycastTarget = false;

            toastBox = Pin(Ui.Box(R, 0, 0, 10, 10, new Color(0, 0, 0, 0), false, "toasts"), new Vector2(.5f, 1), new Vector2(0, -104));

            // ---- 스케치 창
            skPanel = Ui.Box(R, 0, 0, 380, 220, Ui.Paper, true, "sketch"); Ui.Anchor(skPanel, new Vector2(0, 0)); skPanel.pivot = new Vector2(0, .5f);
            skTitle = Ui.Text(skPanel, "", 20, 12, 340, 36, 28, Ui.Ink, TextAlignmentOptions.Left, true);
            skBody = Ui.Text(skPanel, "", 20, 50, 340, 110, 20, Ui.Dim);
            skErrT = Ui.Text(skPanel, "", 20, 132, 340, 28, 20, Ui.Bad);
            skBtns = Ui.Box(skPanel, 0, 164, 380, 46, new Color(0, 0, 0, 0), false, "btns");
            Ui.Btn(skBtns, "확정 (Enter)", 20, 0, 160, 42, ConfirmSketch, Ui.Accent, 21);
            Ui.Btn(skBtns, "취소", 190, 0, 80, 42, () => EndSketch(false), Ui.Line, 22);
            Ui.Btn(skBtns, "헐기", 280, 0, 80, 42, () => { if (editingId >= 0) Demolish(editingId); }, Ui.Line, 22).name = "btn:demolish";
            skMerge = Ui.Btn(skPanel, "옆 건물과 합치기 (M)", 20, 0, 340, 42, MergeNext, Ui.Line, 21); skMerge.name = "btn:merge";
            skPanel.gameObject.SetActive(false);
            RefreshTools();
        }

        static int Group(ToolId t) => t switch { ToolId.Select => 0, ToolId.Street or ToolId.Avenue or ToolId.Path or ToolId.Highway => 1, ToolId.House or ToolId.Shop or ToolId.Office or ToolId.Park or ToolId.School => 2, ToolId.Erase => 4, _ => 3 };

        TextMeshProUGUI Stat(Transform p, float x, string label)
        {
            Ui.Text(p, label, x, 8, 200, 26, 18, Ui.Dim);
            return Ui.Text(p, "", x, 32, 200, 36, 28, Ui.Ink, TextAlignmentOptions.Left, true);
        }

        void RefreshTools()
        {
            if (optBar == null) return;
            foreach (var kv in toolBtn) kv.Value.color = kv.Key == tool ? Ui.Sel : Color.white;
            Ui.Clear(optBar);
            var opts = new List<(string, System.Action, bool)>();
            if (IsRoad(tool)) { foreach (var (lab, m) in new[] { ("손으로 긋기", 0), ("곧게", 1), ("점 찍기", 2) }) { int mm = m; opts.Add((lab, () => { drawMode = mm; CancelRoad(); RefreshTools(); }, drawMode == mm)); } }
            if (tool is ToolId.Tree or ToolId.Grass or ToolId.Sand or ToolId.Rock or ToolId.Water) { opts.Add(("붓 작게", () => brush = Mathf.Max(3, brush / 1.3f), false)); opts.Add(("붓 크게", () => brush = Mathf.Min(80, brush * 1.3f), false)); }
            float w = 150, g = 8; optBar.sizeDelta = new Vector2(opts.Count * (w + g), 54);
            for (int i = 0; i < opts.Count; i++) { var (s, a, on) = opts[i]; Ui.Btn(optBar, s, i * (w + g), 0, w, 48, a, on ? Ui.Sel : Ui.Paper, 21); }
            if (!IsRoad(tool) && !IsBld(tool) && tool != ToolId.Select) return;
            Hint(tool == ToolId.Select ? "건물을 누르면 고칠 수 있어요" : IsBld(tool) ? "땅을 누르면 상자를 놓아요 · 화살표를 끌어 늘리고 위 화살표로 층을 올려요" : drawMode == 1 ? "누른 곳에서 놓은 곳까지 곧은 도로 · 끝을 다른 도로 끝에 놓으면 둥글게 이어져요 · Tab 방식 바꾸기" : freehand ? "누른 채로 그으면 도로가 돼요 · Shift를 누르면 곧게 · Tab 방식 바꾸기" : "눌러서 점을 찍고, 마지막 점을 한 번 더 누르거나 Enter로 끝내요 · Backspace 한 점 지우기");
        }

        public void Hint(string s)
        {
            if (tHint == null || tHint.text == s) return;
            tHint.text = s; hintBox.gameObject.SetActive(!string.IsNullOrEmpty(s));
            float w = Mathf.Min(1500, tHint.GetPreferredValues(s, 1600, 44).x + 48);
            hintBox.sizeDelta = new Vector2(w, 44); tHint.rectTransform.sizeDelta = new Vector2(w, 44);
        }

        public void Toast(string s, float sec = 2.5f, bool bad = false)
        {
            if (toastBox == null) return;
            var rt = Ui.Box(toastBox, -360, 0, 720, 46, bad ? Ui.Bad : Ui.Ink, true, "toast");
            rt.GetComponent<Image>().raycastTarget = false;
            Ui.Text(rt, s, 16, 0, 688, 46, 21, Color.white, TextAlignmentOptions.Center);
            toasts.Add((rt, Time.unscaledTime + sec));
            if (toasts.Count > 4) { Destroy(toasts[0].rt.gameObject); toasts.RemoveAt(0); }
        }

        /// <summary>건물 한 채에 몇 명이 사는지·일하는지 (고칠 때는 지금 찬 비율로, 2026-12-19).</summary>
        string Occupancy(Bld b)
        {
            var d = W.D; bool live = editingId >= 0 && W.Connected(b);
            int res = Rules.Residents(b), jobs = Rules.Jobs(b);
            if (Rules.Service(b.kind))
            {
                var (all, fresh) = ReachCount(b);
                string head = b.kind == BldKind.School ? $"선생님 {jobs}명 · " : "";
                return $"{head}{Rules.Reach(b.kind):0}m 안 집 {all}채 (새로 {fresh}채) · 유지비 {Ui.Won(Rules.Upkeep(b))}/달";
            }
            if (b.kind == BldKind.House)
            {
                if (!live) return $"주민 {res}명";
                bool park = false, school = false;
                foreach (var o in W.Blds) if (Rules.Service(o.kind) && (o.c - b.c).sqrMagnitude < Rules.Reach(o.kind) * Rules.Reach(o.kind)) { if (o.kind == BldKind.Park) park = true; else school = true; }
                return $"주민 {Mathf.RoundToInt(res * d.Fill)}/{res}명 · 공원 {(park ? "가까움" : "멂")} · 학교 {(school ? "가까움" : "멂")}";
            }
            float f = b.kind == BldKind.Shop ? (d.ShopJobs > 0 ? (float)d.ShopFilled / d.ShopJobs : 0) : (d.OfficeJobs > 0 ? (float)d.OfficeFilled / d.OfficeJobs : 0);
            string up = res > 0 ? $" · 위층 주민 {res}명" : "";
            return live ? $"일자리 {Mathf.RoundToInt(jobs * f)}/{jobs}{up}" : $"일자리 {jobs}{up}";
        }

        void ShowSketchPanel()
        {
            if (skPanel == null || sk == null) return;
            skPanel.gameObject.SetActive(true);
            skTitle.text = $"{Rules.Name(sk.kind)} · {(editingId >= 0 ? "고치는 중" : "스케치")}";
            string who = Occupancy(sk);
            skBody.text = $"{sk.w:0.#} × {sk.d:0.#} m · {sk.floors}층 · 높이 {Rules.Height(sk):0}m\n바닥 {Rules.Area(sk):0}㎡ · {who}\n{(editingId >= 0 ? "고치는 값" : "짓는 값")} {Ui.Won(skCost)}" + (W.Connected(sk) ? "" : "\n<color=#c08020>도로가 멀어요: 짓고 나서도 비어 있어요</color>");
            skErrT.text = skErr ?? "";
            skBtns.Find("btn:demolish").gameObject.SetActive(editingId >= 0);
            float bodyH = skBody.GetPreferredValues(skBody.text, 340, 400).y;
            float y = 50 + bodyH + 8;
            skErrT.rectTransform.anchoredPosition = new Vector2(20, -y); if (skErr != null) y += 30;
            bool canMerge = editingId >= 0 && W.MergeCandidate(sk, editingId) != null;
            skMerge.gameObject.SetActive(canMerge);
            if (canMerge) { ((RectTransform)skMerge.transform).anchoredPosition = new Vector2(20, -(y + 4)); y += 50; }
            skBtns.anchoredPosition = new Vector2(0, -(y + 4));
            skPanel.sizeDelta = new Vector2(380, y + 62);
            PlaceSketchPanel();
        }

        void PlaceSketchPanel()
        {
            if (sk == null || skPanel == null) return;
            // 건물 오른쪽 위에 붙임 (화면 밖으로 나가지 않게)
            var s = cam.Cam.WorldToScreenPoint(Geo.Up(sk.c, Rules.Height(sk) * .6f) + cam.Cam.transform.right * (Mathf.Max(sk.w, sk.d) * .7f + 4));
            float k = Ui.Root.rect.width / Screen.width;
            var p = new Vector2(s.x * k + 20, s.y * k);
            p.x = Mathf.Clamp(p.x, 10, Ui.Root.rect.width - 390); p.y = Mathf.Clamp(p.y, 230, Ui.Root.rect.height - 220);
            skPanel.anchoredPosition = p;
        }

        void HideSketchPanel() { if (skPanel != null) skPanel.gameObject.SetActive(false); }

        int lastShownDay = -1; long lastMoney = long.MinValue;
        void RefreshUi()
        {
            if (sk != null) PlaceSketchPanel();
            for (int i = toasts.Count - 1; i >= 0; i--) if (Time.unscaledTime > toasts[i].until) { Destroy(toasts[i].rt.gameObject); toasts.RemoveAt(i); }
            for (int i = 0; i < toasts.Count; i++) toasts[i].rt.anchoredPosition = new Vector2(-360, -i * 54);
            for (int i = 0; i < 3; i++) speedBtn[i].color = (i == 2 ? 3 : i) == speed ? Ui.Sel : Ui.Line;
            if (W.Day == lastShownDay && W.Money == lastMoney && Time.frameCount % 30 != 0) return;
            lastShownDay = W.Day; lastMoney = W.Money;
            tDate.text = W.Date;
            tMoney.text = Ui.Won(W.Money); tMoney.color = W.Money < 0 ? Ui.Bad : Ui.Ink;
            var d = W.D;
            tPeople.text = d.Pop.ToString("N0"); tPeopleSub.text = d.Vacant > 0 ? $"빈집 {d.Vacant:N0}" : "";
            int filled = d.ShopFilled + d.OfficeFilled, open = W.Jobs - filled;
            tJobs.text = filled.ToString("N0"); tJobsSub.text = open > 0 ? $"빈자리 {open:N0}" : "";
            float[] dv = { d.R, d.C, d.O };
            for (int i = 0; i < 3; i++)
            {
                float v = Mathf.Clamp01(dv[i]);
                dBar[i].sizeDelta = new Vector2(120 * v, 12); dBar[i].gameObject.SetActive(v > .02f);
                dNote[i].text = v > .02f ? "" : "충분";
            }
            int net = W.MonthTax() - W.MonthUpkeep(); tNet.text = (net >= 0 ? "+" : "") + Ui.Won(net); tNet.color = net >= 0 ? Ui.Good : Ui.Bad;
        }
    }
}
