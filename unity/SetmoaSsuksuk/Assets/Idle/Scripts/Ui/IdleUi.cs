using System;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Ssuksuk.Idle
{
    /// <summary>
    /// The whole permanent-realm app on one UI Toolkit panel, portrait: read-only bar at the top, the screen in the middle,
    /// five tabs at the bottom (모험 영웅 시즌 가방 더보기). Every press lands in Act(); every change saves and redraws.
    /// </summary>
    public sealed class IdleUi : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (SceneManager.GetActiveScene().name == "Idle" && FindAnyObjectByType<IdleUi>() == null) new GameObject("IdleUi").AddComponent<IdleUi>();
        }

        Account a;
        VisualElement root, top, body, nav, overlay, toast;
        VisualElement adv, heroes, season, bag, more, field, fieldHead, dock;
        BattleView view;
        string tab = "adv";
        string sheetHero;
        float tick, toastT;
        bool wipeArmed;
        readonly System.Random rng = new();

        void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (Camera.main == null)
            {
                var cam = new GameObject("Camera").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color32(255, 247, 234, 255); cam.cullingMask = 0;
            }
            a = SaveStore.Load();

            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.themeStyleSheet = Resources.Load<ThemeStyleSheet>("UI/Runtime");
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1080, 1920);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = Screen.width > Screen.height ? 1f : 0f;   // portrait: width decides the size
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = ps;
            root = doc.rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>("UI/idle"));

            var app = new VisualElement { name = "app" }; root.Add(app);
            top = new VisualElement { name = "top" }; app.Add(top);
            body = new VisualElement { name = "body" }; app.Add(body);
            nav = new VisualElement { name = "nav" }; app.Add(nav);
            overlay = new VisualElement { pickingMode = PickingMode.Ignore }; overlay.style.position = Position.Absolute;
            overlay.style.left = 0; overlay.style.top = 0; overlay.style.right = 0; overlay.style.bottom = 0; root.Add(overlay);
            toast = new Label { name = "toast" }; toast.style.display = DisplayStyle.None; toast.pickingMode = PickingMode.Ignore; root.Add(toast);

            adv = Screen_("adv"); heroes = Screen_("heroes"); season = Screen_("season"); bag = Screen_("bag"); more = Screen_("more");
            field = new VisualElement { name = "field" }; adv.Add(field);
            var bg = new VisualElement(); bg.AddToClassList("field-bg");
            bg.style.backgroundImage = Resources.Load<Texture2D>("Kit/field");
            field.Add(bg);
            var cloudStrip = new VisualElement { pickingMode = PickingMode.Ignore }; cloudStrip.AddToClassList("clouds");
            field.Add(cloudStrip);   // (empty for now: the pixel clouds are retired)
            fieldHead = new VisualElement(); fieldHead.AddToClassList("field-head"); fieldHead.pickingMode = PickingMode.Ignore; field.Add(fieldHead);
            dock = new VisualElement(); dock.AddToClassList("dock"); adv.Add(dock);
            view = new BattleView(field, cloudStrip);
            view.Ended += OnBattleEnd;

            root.RegisterCallback<GeometryChangedEvent>(_ => ApplySafeArea());
            view.ShowLineup(a, a.stage);
            RenderAll();
            var args = Environment.GetCommandLineArgs();
            int si = Array.IndexOf(args, "-shots");
            if (si >= 0 && si + 1 < args.Length) StartCoroutine(Shots(args[si + 1]));
        }

        /// <summary>Development: "-shots DIR" takes a tour of the screens, saves a PNG of each, and quits.</summary>
        System.Collections.IEnumerator Shots(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            var wait = new WaitForSeconds(1.2f);
            System.Collections.IEnumerator Shot(string name) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png")); yield return wait; }
            a = Account.New(DateTime.UtcNow.AddHours(-3)); a.heroes.Add(new OwnedHero { id = "agiyong", level = 3 }); a.heroes.Add(new OwnedHero { id = "byeolnyang" });
            a.heroes[0].shards = 25; view.ShowLineup(a, a.stage); RenderAll();
            yield return wait; yield return Shot("1-adventure");
            Act(new Html.Node { tag = "button", attr = { ["data-act"] = "fight" } }, null);
            yield return new WaitForSeconds(2.6f); yield return Shot("2-battle");
            yield return new WaitForSeconds(4f); yield return Shot("3-battle-late");
            view.Skip(); yield return wait; yield return Shot("4-result");
            CloseOverlay(); tab = "heroes"; RenderAll(); yield return wait; yield return Shot("5-heroes");
            OpenHero("dochi"); yield return wait; yield return Shot("6-hero-sheet");
            CloseOverlay(); a.stardust = 1000; Act(new Html.Node { tag = "button", attr = { ["data-act"] = "recruit", ["data-v"] = "10" } }, null);
            yield return wait; yield return Shot("7-recruit");
            CloseOverlay(); tab = "bag"; RenderAll(); yield return wait; yield return Shot("8-bag");
            SaveStore.Wipe();
            Application.Quit();
        }

        VisualElement Screen_(string id)
        {
            var e = new VisualElement { name = id }; e.AddToClassList("screen"); body.Add(e); return e;
        }

        void ApplySafeArea()
        {
            if (Screen.width <= 0) return;
            float k = root.resolvedStyle.width / Screen.width;   // panel units per screen pixel
            var sa = Screen.safeArea;
            top.style.paddingTop = 18 + (Screen.height - sa.yMax) * k;
            nav.style.paddingBottom = sa.yMin * k;
        }

        void OnApplicationPause(bool p) { if (p) SaveStore.Save(a); }
        void OnApplicationQuit() => SaveStore.Save(a);

        void Update()
        {
            view.Tick(Time.deltaTime);
            tick += Time.deltaTime;
            if (tick >= 1f) { tick = 0; RenderTop(); if (tab == "adv" && !view.Playing) RenderDock(); }
            var rays = overlay.Q(className: "rays"); if (rays != null) rays.style.rotate = new Rotate(Time.time * 12f);
            if (toastT > 0) { toastT -= Time.deltaTime; if (toastT <= 0) toast.style.display = DisplayStyle.None; }
        }

        // ================================================================ rendering

        void RenderAll()
        {
            RenderTop(); RenderNav();
            adv.style.display = tab == "adv" ? DisplayStyle.Flex : DisplayStyle.None;
            heroes.style.display = tab == "heroes" ? DisplayStyle.Flex : DisplayStyle.None;
            season.style.display = tab == "season" ? DisplayStyle.Flex : DisplayStyle.None;
            bag.style.display = tab == "bag" ? DisplayStyle.Flex : DisplayStyle.None;
            more.style.display = tab == "more" ? DisplayStyle.Flex : DisplayStyle.None;
            if (tab == "adv") { RenderFieldHead(); RenderDock(); }
            if (tab == "heroes") RenderHeroes();
            if (tab == "season") RenderSeason();
            if (tab == "bag") RenderBag();
            if (tab == "more") RenderMore();
        }

        void RenderTop()
        {
            string html =
                $"<div class='top-row'><span class='stage-title'>스테이지 {a.stage}</span><span class='power'>전투력 {Fmt.N(a.TeamPower())}</span></div>" +
                "<div class='wallet'>" +
                $"<div class='coin'><div class='ico i-gold'></div><span class='num'>{Fmt.N(a.gold)}</span></div>" +
                $"<div class='coin'><div class='ico i-exp'></div><span class='num'>{Fmt.N(a.heroExp)}</span></div>" +
                $"<div class='coin'><div class='ico i-dust'></div><span class='num'>{Fmt.N(a.stardust)}</span></div>" +
                "</div>";
            Html.Fill(top, html, Act);
        }

        void RenderNav()
        {
            var tabs = new[] { ("adv", "모험", "검"), ("heroes", "영웅", "정"), ("season", "시즌", "S"), ("bag", "가방", "가"), ("more", "더보기", "더") };
            var sb = new StringBuilder();
            foreach (var (id, name, ico) in tabs)
            {
                bool alert = id == "heroes" && HeroAlert();
                sb.Append($"<button class='tab' data-act='tab' data-v='{id}' aria-pressed='{(tab == id ? "true" : "false")}'><div class='medal'><div class='ico' style='--img:icon-{id}'></div></div><span class='lab'>{name}</span>{(alert ? "<div class='alert'></div>" : "")}</button>");
            }
            Html.Fill(nav, sb.ToString(), Act);
        }

        bool HeroAlert() => a.TeamList().Any(t => a.CanLevel(t.h, out _)) || a.heroes.Any(a.CanStar);

        void RenderFieldHead()
        {
            int mine = a.TeamPower(), theirs = Account.EnemyPower(a.stage);
            string boss = a.stage % 10 == 0 ? "보스 " : "";
            Html.Fill(fieldHead, $"<span class='vs'>{boss}적 전투력 {Fmt.N(theirs)}  vs  우리 {Fmt.N(mine)}</span>", Act);
        }

        void RenderDock()
        {
            if (view.Playing)
            {
                Html.Fill(dock,
                    "<div class='row'>" +
                    $"<button class='btn ghost grow' data-act='speed'>{(view.Speed > 1 ? "보통 속도" : "2배 속도")}</button><div class='gap'></div>" +
                    "<button class='btn ghost grow' data-act='skip'>결과 보기</button></div>", Act);
                return;
            }
            var now = DateTime.UtcNow;
            var p = a.IdlePending(now);
            double mins = a.IdleMinutes(now);
            bool full = mins >= Account.IdleCapHours * 60 - 0.5;
            string html =
                "<div class='chest'><div class='box'></div><div class='info'>" +
                $"<span class='t1'>방치 보상 {(full ? "(가득 참)" : Fmt.Dur(mins))}</span>" +
                $"<span class='t2'>골드 {Fmt.N(p.gold)}   경험치 {Fmt.N(p.exp)}   별가루 {Fmt.N(p.dust)}</span>" +
                $"<span class='t2'>1분마다 골드 {Fmt.N(a.IdleGoldPerMin)}, 경험치 {Fmt.N(a.IdleExpPerMin)} (최대 12시간)</span></div>" +
                $"<button class='btn small green' data-act='claim'{(mins < 1 ? " disabled" : "")}>받기</button></div>" +
                $"<button class='btn' data-act='fight'>스테이지 {a.stage} 전투</button>";
            Html.Fill(dock, html, Act);
        }

        void RenderHeroes()
        {
            var sb = new StringBuilder();
            sb.Append("<div class='team'>");
            sb.Append($"<span class='t1'>출전 팀  (앞줄 2, 뒷줄 3)   전투력 {Fmt.N(a.TeamPower())}</span>");
            for (int row = 0; row < 2; row++)
            {
                sb.Append("<div class='slots'>");
                for (int s = row == 0 ? 0 : 2; s < (row == 0 ? 2 : 5); s++)
                {
                    var h = a.Get(a.team[s]);
                    if (h == null) sb.Append($"<button class='slot' data-act='slot' data-v='{s}'><span class='lab'>{(s < 2 ? "앞줄" : "뒷줄")}</span></button>");
                    else sb.Append($"<button class='slot filled' data-act='slot' data-v='{s}'><div class='art' style='--img:{h.Def.Art(h.star)}'></div><span class='lv'>Lv{a.EffectiveLevel(h)}</span></button>");
                }
                sb.Append("</div>");
            }
            sb.Append("</div>");
            Html.Fill(heroes, sb.ToString(), Act);

            var list = new ScrollView(ScrollViewMode.Vertical); list.AddToClassList("list");
            heroes.Add(list);
            var cards = new StringBuilder();
            foreach (var h in a.heroes.OrderByDescending(x => Array.IndexOf(a.team, x.id) >= 0).ThenByDescending(x => HeroDb.Power(x.Def, a.EffectiveLevel(x), x.star)))
            {
                var d = h.Def;
                bool inTeam = Array.IndexOf(a.team, h.id) >= 0, inRes = a.resonance.Contains(h.id);
                bool up = (inTeam && a.CanLevel(h, out _)) || a.CanStar(h);
                cards.Append($"<button class='card tier-{d.Tier}' data-act='hero' data-v='{h.id}' style='--el:{HeroDb.ElementColor[(int)d.Element]}'>");
                cards.Append($"<div class='art' style='--img:{d.Art(h.star)}'></div>");
                cards.Append($"<span class='name'>{d.NameAt(h.star)}</span>");
                cards.Append($"<span class='stars'>{Fmt.Stars(h.star)}</span>");
                cards.Append($"<span class='meta'>Lv{a.EffectiveLevel(h)}  {HeroDb.ElementName[(int)d.Element]} {HeroDb.JobName[(int)d.Job]}</span>");
                if (inTeam) cards.Append("<span class='badge'>출전</span>");
                else if (inRes) cards.Append("<span class='badge res'>공명</span>");
                if (up) cards.Append("<div class='up'></div>");
                cards.Append("</button>");
            }
            var host = new VisualElement();
            Html.Fill(host, cards.ToString(), Act);
            foreach (var c in host.Children().ToList()) list.Add(c);

            var foot = new VisualElement(); foot.AddToClassList("dock"); heroes.Add(foot);
            int slots = a.ResonanceSlots();
            string res = slots == 0 ? "스테이지 6을 깨면 공명 칸이 열려요" : $"공명 칸 {a.resonance.Count}/{slots}   공명 레벨 {a.ResonanceLevel()} (가장 강한 5명 중 가장 낮은 레벨)";
            Html.Fill(foot,
                $"<span class='hint'>{res}</span>" +
                "<div class='row'>" +
                $"<button class='btn purple grow' data-act='recruit' data-v='1'{(a.stardust < Account.PullCost ? " disabled" : "")}>모집 1번<span class='sub'>별가루 {Account.PullCost}</span></button><div class='gap'></div>" +
                $"<button class='btn purple grow' data-act='recruit' data-v='10'{(a.stardust < Account.PullCost * 10 ? " disabled" : "")}>모집 10번<span class='sub'>별가루 {Account.PullCost * 10}</span></button>" +
                "</div>", Act);
        }

        void RenderSeason()
        {
            Html.Fill(season,
                "<div class='page'><div class='panel'><h2>시즌 준비 중</h2>" +
                "<p>시즌은 정해진 기간마다 새로 시작하는 다른 방식의 놀이예요. 형식(드래프트 아레나 또는 영웅 합성 실험실)이 정해지면 열려요.</p></div>" +
                "<div class='panel'><h2>시즌이 끝나면</h2><p>업적만 채워도 시즌 영웅 하나를 완성할 수 있고, 점수 등급(동 은 금 다이아)에 따라 조각과 꾸미기를 더 받아요. 받은 영웅은 여기 영구 영역에서 계속 써요.</p></div></div>", Act);
        }

        void RenderBag()
        {
            var sb = new StringBuilder("<div class='page'><div class='panel'><h2>재화</h2>");
            sb.Append($"<div class='kv'><span class='k'>골드</span><b class='v'>{Fmt.N(a.gold)}</b></div>");
            sb.Append($"<div class='kv'><span class='k'>영웅 경험치</span><b class='v'>{Fmt.N(a.heroExp)}</b></div>");
            sb.Append($"<div class='kv'><span class='k'>별가루 (모집)</span><b class='v'>{Fmt.N(a.stardust)}</b></div></div>");
            sb.Append("<div class='panel'><h2>영웅 조각</h2>");
            var shards = a.heroes.Where(h => h.shards > 0).ToList();
            if (shards.Count == 0) sb.Append("<p>모집에서 이미 가진 영웅이 나오면 조각이 돼요. 조각을 모으면 별이 올라가요.</p>");
            foreach (var h in shards) sb.Append($"<div class='kv'><span class='k'>{h.Def.NameAt(h.star)}</span><b class='v'>{h.shards}{(h.star < 3 ? " / " + Account.ShardsFor(h.star) : "")}</b></div>");
            sb.Append("</div></div>");
            Html.Fill(bag, sb.ToString(), Act);
        }

        void RenderMore()
        {
            Html.Fill(more,
                "<div class='page'><div class='panel'><h2>설정</h2>" +
                $"<button class='btn ghost' data-act='sound'>소리 {(a.sound ? "켜짐" : "꺼짐")}</button></div>" +
                "<div class='panel'><h2>처음부터 다시</h2><p>저장을 지우고 처음부터 시작해요. 되돌릴 수 없어요.</p>" +
                $"<button class='btn {(wipeArmed ? "" : "ghost")}' data-act='wipe'>{(wipeArmed ? "한 번 더 누르면 지워요" : "저장 지우기")}</button></div>" +
                "<div class='panel'><p>셋모아 쑥쑥 시제품 0.1 (영구 영역 방치형). 그림은 임시 그림이에요.</p></div></div>", Act);
        }

        // ================================================================ hero sheet and modals

        void OpenHero(string id)
        {
            sheetHero = id;
            var h = a.Get(id); var d = h.Def;
            int lv = a.EffectiveLevel(h);
            var st = HeroDb.Stats(d, lv, h.star);
            bool inTeam = Array.IndexOf(a.team, id) >= 0, inRes = a.resonance.Contains(id);
            a.CanLevel(h, out var why);
            var sb = new StringBuilder("<div class='sheet'><div class='grab'></div>");
            sb.Append($"<div class='hero-head'><div class='big'><div class='art' style='--img:{d.Art(h.star)}'></div></div><div class='grow'>");
            sb.Append($"<h2>{d.NameAt(h.star)}</h2><span class='stars'>{Fmt.Stars(h.star)}</span>");
            sb.Append($"<div class='row'><span class='chip' style='background-color:{HeroDb.ElementColor[(int)d.Element]}'>{HeroDb.ElementName[(int)d.Element]}</span><span class='chip'>{HeroDb.JobName[(int)d.Job]}</span><span class='chip'>{d.Tier}등급</span></div>");
            sb.Append($"<span class='power'>Lv {lv} / {Account.LevelCap(h.star)}{(inRes ? "  (공명)" : "")}   전투력 {Fmt.N(HeroDb.Power(d, lv, h.star))}</span>");
            sb.Append("</div></div>");
            sb.Append("<div class='stats'>");
            sb.Append($"<div class='stat'><span class='k'>체력</span><span class='v'>{Fmt.N(st.hp)}</span></div>");
            sb.Append($"<div class='stat'><span class='k'>공격</span><span class='v'>{Fmt.N(st.atk)}</span></div>");
            sb.Append($"<div class='stat'><span class='k'>방어</span><span class='v'>{Fmt.N(st.def)}</span></div>");
            sb.Append($"<div class='stat'><span class='k'>공격 속도</span><span class='v'>{st.spd:0.0#}</span></div>");
            sb.Append("</div>");
            sb.Append($"<div class='skill'><span class='t1'>기술</span><p>{d.SkillText}</p></div>");
            if (h.star < 3)
            {
                int need = Account.ShardsFor(h.star);
                sb.Append($"<div class='skill'><span class='t1'>별 올리기 {h.shards} / {need}</span><div class='prog'><div class='fill' style='width:{Mathf.Clamp01(h.shards / (float)need) * 100:0}%'></div></div>");
                sb.Append($"<p>다음 모습: {d.NameAt(h.star + 1)}. 별이 오르면 능력치와 최대 레벨이 올라요.</p></div>");
            }
            sb.Append($"<span class='why'>{why ?? ""}</span>");
            sb.Append("<div class='row'>");
            sb.Append($"<button class='btn small ghost grow' data-act='team'>{(inTeam ? "출전 빼기" : "출전")}</button><div class='gap'></div>");
            sb.Append($"<button class='btn small ghost grow' data-act='res'>{(inRes ? "공명 빼기" : "공명 넣기")}</button>");
            if (a.CanStar(h)) sb.Append("<div class='gap'></div><button class='btn small purple grow' data-act='star'>별 올리기</button>");
            sb.Append("</div><div class='vgap'></div>");
            sb.Append("<div class='row'>");
            sb.Append($"<button class='btn green grow' data-act='level'{(why != null ? " disabled" : "")}>레벨 올리기<span class='sub'>골드 {Fmt.N(Account.LevelGold(h.level))}  경험치 {Fmt.N(Account.LevelExp(h.level))}</span></button><div class='gap'></div>");
            sb.Append($"<button class='btn small green maxbtn' data-act='levelmax'{(why != null ? " disabled" : "")}>최대로</button>");
            sb.Append("</div></div>");
            ShowOverlay(sb.ToString());
        }

        void ShowOverlay(string html)
        {
            overlay.Clear();
            overlay.pickingMode = PickingMode.Position;
            var dim = new VisualElement { name = "dim" };
            dim.RegisterCallback<ClickEvent>(_ => CloseOverlay());
            overlay.Add(dim);
            var host = new VisualElement { pickingMode = PickingMode.Ignore };
            host.style.position = Position.Absolute; host.style.left = 0; host.style.right = 0; host.style.top = 0; host.style.bottom = 0;
            overlay.Add(host);
            Html.Fill(host, html, Act);
            var sheet = host.Q(className: "sheet");
            if (sheet != null) sheet.style.paddingBottom = 36 + Screen.safeArea.yMin * (root.resolvedStyle.width / Mathf.Max(1, Screen.width));
        }

        void CloseOverlay()
        {
            overlay.Clear(); overlay.pickingMode = PickingMode.Ignore; sheetHero = null;
            if (tab == "adv" && !view.Playing) view.ShowLineup(a, a.stage);
            RenderAll();
        }

        void Toast(string msg)
        {
            ((Label)toast).text = msg; toast.style.display = DisplayStyle.Flex; toastT = 2.2f;
        }

        void OnBattleEnd(Sim s)
        {
            bool win = s.Winner == 0;
            var sb = new StringBuilder("<div class='modal'>");
            if (win)
            {
                int cleared = a.stage;
                var r = a.WinStage(); SaveStore.Save(a);
                sb.Insert(0, "<div class='rays'></div>"); sb.Append($"<div class='ribbon'><h1>승리!</h1></div><span class='power'>스테이지 {cleared} 통과</span><div class='lines'>");
                sb.Append($"<div class='line'><span class='k'>골드</span><b class='v'>+{Fmt.N(r.gold)}</b></div><div class='line'><span class='k'>영웅 경험치</span><b class='v'>+{Fmt.N(r.exp)}</b></div><div class='line'><span class='k'>별가루</span><b class='v'>+{Fmt.N(r.dust)}</b></div>");
                if (a.ResonanceSlots() > 0 && cleared == 6) sb.Append("<div class='line'><span class='k'>공명 칸이 열렸어요</span><b class='v'>영웅 탭</b></div>");
                sb.Append($"</div><button class='btn' data-act='again'>스테이지 {a.stage} 전투</button><button class='btn ghost' data-act='close'>닫기</button>");
            }
            else
            {
                sb.Append("<div class='ribbon lose'><h1>아쉬워요</h1></div><div class='lines'>");
                var mvp = s.F.Where(f => f.side == 0).OrderByDescending(f => f.dealt).FirstOrDefault();
                if (mvp != null) sb.Append($"<div class='line'><span class='k'>가장 많이 때린 영웅</span><b class='v'>{mvp.def.NameAt(mvp.star)} {Fmt.N(mvp.dealt)}</b></div>");
                sb.Append("<div class='line'><span class='k'>영웅 레벨을 올리거나</span><b class='v'>영웅 탭</b></div><div class='line'><span class='k'>원소 상성을 맞춰 보세요</span><b class='v'>불 풀 물 / 땅 바람 빛</b></div>");
                sb.Append("</div><button class='btn green' data-act='goheroes'>영웅 키우러 가기</button><button class='btn ghost' data-act='close'>닫기</button>");
            }
            sb.Append("</div>");
            ShowOverlay(sb.ToString());
        }

        // ================================================================ presses

        void Act(Html.Node n, VisualElement e)
        {
            string act = n.Attr("data-act"), v = n.Attr("data-v");
            if (act == null) return;
            if (act != "wipe") wipeArmed = false;
            var now = DateTime.UtcNow;
            switch (act)
            {
                case "tab":
                    if (view.Playing) { Toast("전투가 끝나면 이동할 수 있어요"); return; }
                    tab = v; if (tab == "adv") view.ShowLineup(a, a.stage);
                    break;
                case "claim":
                    var got = a.ClaimIdle(now);
                    Toast($"골드 {Fmt.N(got.gold)}, 경험치 {Fmt.N(got.exp)}, 별가루 {Fmt.N(got.dust)}을 받았어요");
                    break;
                case "fight":
                case "again":
                    if (a.TeamList().Count == 0) { Toast("영웅 탭에서 출전할 영웅을 골라 주세요"); return; }
                    overlay.Clear(); overlay.pickingMode = PickingMode.Ignore;
                    tab = "adv";
                    view.Play(Sim.ForStage(a, a.stage));
                    break;
                case "speed": view.Speed = view.Speed > 1 ? 1 : 2; break;
                case "skip": view.Skip(); return;
                case "close": CloseOverlay(); return;
                case "goheroes": overlay.Clear(); overlay.pickingMode = PickingMode.Ignore; tab = "heroes"; break;
                case "hero": OpenHero(v); return;
                case "slot":
                    int s = int.Parse(v);
                    if (!string.IsNullOrEmpty(a.team[s])) { a.Place(s, null); Toast("출전에서 뺐어요. 영웅 카드를 눌러 다시 넣을 수 있어요"); }
                    else Toast("아래에서 영웅 카드를 눌러 출전시켜요");
                    break;
                case "team":
                    if (!a.ToggleTeam(sheetHero)) Toast("출전 칸이 꽉 찼어요. 위의 칸을 눌러 먼저 빼 주세요");
                    SaveStore.Save(a); OpenHero(sheetHero); RenderAll(); return;
                case "res":
                    if (!a.ToggleResonance(a.Get(sheetHero), out var why)) Toast(why);
                    SaveStore.Save(a); OpenHero(sheetHero); RenderAll(); return;
                case "level":
                    a.LevelUp(a.Get(sheetHero)); SaveStore.Save(a); OpenHero(sheetHero); RenderTop(); RenderNav(); RenderHeroes(); return;
                case "levelmax":
                    int n0 = 0; while (n0 < 500 && a.LevelUp(a.Get(sheetHero))) n0++;
                    Toast($"레벨이 {n0} 올랐어요");
                    SaveStore.Save(a); OpenHero(sheetHero); RenderTop(); RenderNav(); RenderHeroes(); return;
                case "star":
                    var hs = a.Get(sheetHero);
                    if (a.StarUp(hs)) Toast($"{hs.Def.NameAt(hs.star)}(으)로 자랐어요!");
                    SaveStore.Save(a); OpenHero(sheetHero); RenderAll(); return;
                case "recruit":
                    var res = a.Recruit(int.Parse(v), rng);
                    SaveStore.Save(a);
                    var sb = new StringBuilder("<div class='rays'></div><div class='modal'><div class='ribbon'><h1>모집</h1></div><div class='pulls'>");
                    foreach (var r in res)
                    {
                        var d = HeroDb.ById[r.id];
                        sb.Append($"<div class='pull{(r.isNew ? " new" : "")}'><div class='art' style='--img:{d.Art(1)}'></div><span class='lab'>{(r.isNew ? "새 영웅!" : "조각 +" + r.shards)}</span><span class='lab'>{d.Names[0]}</span></div>");
                    }
                    sb.Append("</div><button class='btn' data-act='close'>확인</button></div>");
                    RenderAll();
                    ShowOverlay(sb.ToString());
                    return;
                case "sound": a.sound = !a.sound; break;
                case "wipe":
                    if (!wipeArmed) { wipeArmed = true; break; }
                    wipeArmed = false; SaveStore.Wipe(); a = Account.New(now); tab = "adv"; view.ShowLineup(a, a.stage);
                    Toast("처음부터 다시 시작해요");
                    break;
            }
            SaveStore.Save(a);
            RenderAll();
        }
    }
}
