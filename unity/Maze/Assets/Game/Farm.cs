// 미로 탈출 시제품 3단계: 낮 (집·영웅·텃밭·가축·낚시·상점)과 하루 반복, 저장.
// 하루: 아침(작물이 자라고 가축이 먹고 내놓음, 새 영웅 한 명) → 낮(돌보기) → 밤(미로로 가거나 쉬기) → 다음 날.
// 영웅은 죽으면 영원히 떠남. 처음엔 한 명, 하루에 한 명씩 무작위로 옴 (떠났던 영웅이 Lv 1로 다시 올 수도).
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DemonKing.Logic;

namespace MazeProto
{
    public sealed partial class MazeGame
    {
        // ================================================================= 표
        sealed class CropDef { public string id, name; public int days, seedPrice; }
        static readonly CropDef[] Crops =
        {
            new() { id = "wheat",   name = "밀",   days = 1, seedPrice = 3 },
            new() { id = "carrot",  name = "당근", days = 2, seedPrice = 5 },
            new() { id = "berry",   name = "딸기", days = 2, seedPrice = 8 },
            new() { id = "pumpkin", name = "호박", days = 3, seedPrice = 10 },
        };
        sealed class AnimalDef { public string id, name, product; public int price, every; }
        static readonly AnimalDef[] AnimalDefs =
        {
            new() { id = "chicken",   name = "닭",        product = "egg",      every = 1, price = 40 },
            new() { id = "pig",       name = "돼지",      product = "manure",   every = 1, price = 80 },
            new() { id = "sheep",     name = "양",        product = "wool",     every = 3, price = 110 },
            new() { id = "cow",       name = "소",        product = "milk",     every = 1, price = 160 },
            new() { id = "dog",       name = "개",        product = null,       every = 0, price = 120 },
            new() { id = "glowsheep", name = "빛나는 양", product = "glowwool", every = 3, price = 0 },   // 미로에서만
        };
        static readonly Dictionary<string, string> Names_ = new()
        {
            ["wheat"] = "밀", ["carrot"] = "당근", ["pumpkin"] = "호박", ["berry"] = "딸기", ["egg"] = "달걀", ["milk"] = "우유", ["wool"] = "양털",
            ["glowwool"] = "빛나는 양털", ["manure"] = "퇴비", ["fish"] = "물고기", ["bigfish"] = "큰 물고기", ["boot"] = "낡은 장화", ["torch"] = "횃불",
            ["chicken"] = "닭", ["cow"] = "소", ["sheep"] = "양", ["pig"] = "돼지", ["dog"] = "개", ["glowsheep"] = "빛나는 양",
        };
        static readonly Dictionary<string, int> SellPrice = new()
        {
            ["wheat"] = 4, ["carrot"] = 7, ["berry"] = 11, ["pumpkin"] = 14, ["egg"] = 6, ["milk"] = 10, ["wool"] = 25, ["glowwool"] = 80,
            ["manure"] = 3, ["fish"] = 8, ["bigfish"] = 22, ["boot"] = 1,
        };
        /// <summary>영웅에게 먹이면 영구로 오르는 능력치 (h 체력, a 공격, d 방어).</summary>
        static readonly Dictionary<string, (char stat, float amt)> Foods = new()
        {
            ["wheat"] = ('h', .01f), ["carrot"] = ('h', .03f), ["milk"] = ('h', .05f),
            ["pumpkin"] = ('a', .03f), ["fish"] = ('a', .02f), ["bigfish"] = ('a', .05f),
            ["berry"] = ('d', .04f), ["egg"] = ('d', .02f),
        };
        const int TorchPrice = 20, BaitPerDay = 5, Plots = 6;
        static string ItemName(string id) => id.StartsWith("seed_") ? (Crops.FirstOrDefault(c => "seed_" + c.id == id)?.name ?? "") + " 씨앗" : Names_.TryGetValue(id, out var n) ? n : id;
        /// <summary>받침이 있으면 "이", 없으면 "가".</summary>
        static string Ga(string w) { char c = w[^1]; bool batchim = c >= 0xAC00 && c <= 0xD7A3 && (c - 0xAC00) % 28 != 0; return w + (batchim ? "이" : "가"); }
        static string StatText(char s, float a) => (s == 'h' ? "체력" : s == 'a' ? "공격" : "방어") + $" +{a * 100:0}%";
        static void Add(Dictionary<string, int> d, string k, int n) { d.TryGetValue(k, out var v); v += n; if (v <= 0) d.Remove(k); else d[k] = v; }
        int Count(string k) => items.TryGetValue(k, out var v) ? v : 0;

        // ================================================================= 상태
        [System.Serializable] public class Plot { public string crop = ""; public int daysLeft; }
        [System.Serializable] public class Animal { public string kind; public int timer; public bool fed; }
        [System.Serializable] class SaveHero { public string id; public float hp, hpB, atkB, defB; public int lv, xp; }
        [System.Serializable] class SaveData
        {
            public int day, escapes, gold, bait; public string arrived, leader;
            public List<SaveHero> heroes = new(); public List<Plot> plots = new(); public List<Animal> animals = new();
            public List<string> keys = new(); public List<int> vals = new(); public List<string> log = new(); public List<string> partyIds = new();
            public List<string> objIds = new(); public List<int> objX = new(), objY = new(), paths = new();   // 농장 꾸미기
        }
        int day = 1, escapes, gold, bait = BaitPerDay; string arrivedToday, leaderId;
        /// <summary>농장을 걸어 다니는 내 캐릭터: 대표로 정한 영웅, 그 영웅이 떠났으면 가장 오래 함께한 영웅 (roster는 온 순서).</summary>
        Hero Leader => roster.FirstOrDefault(h => h.def.Id == leaderId) ?? roster.FirstOrDefault();
        readonly Dictionary<string, int> items = new();
        List<Plot> plots = new(); List<Animal> animals = new(); List<string> dayLog = new();
        // 이번 밤
        int nightGold; readonly Dictionary<string, int> nightItems = new(); string rescued, lostKind; (int, int)? lostAt; SpriteRenderer lostSprite;
        readonly List<string> fallen = new(); float dogNext; bool useTorch;
        bool HasDog => animals.Any(a => a.kind == "dog");
        const string SaveKey = "maze_save_v1";

        void SaveGame()
        {
            if (debug.Length > 0) return;   // 시험 주소는 저장하지 않음
            var d = new SaveData { day = day, escapes = escapes, gold = gold, bait = bait, arrived = arrivedToday, leader = leaderId, plots = plots, animals = animals, log = dayLog };
            foreach (var h in roster) d.heroes.Add(new SaveHero { id = h.def.Id, hp = h.hp, hpB = h.hpB, atkB = h.atkB, defB = h.defB, lv = h.lv, xp = h.xp });
            foreach (var kv in items) { d.keys.Add(kv.Key); d.vals.Add(kv.Value); }
            d.partyIds = party.Select(h => h?.def.Id ?? "").ToList();
            foreach (var kv in objPos) { d.objIds.Add(kv.Key); d.objX.Add(kv.Value.x); d.objY.Add(kv.Value.y); }
            d.paths = pathCells.ToList();
            try { PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(d)); PlayerPrefs.Save(); } catch { }
        }

        void LoadGame()
        {
            string json = debug.Length > 0 ? null : PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) { NewGame(); return; }
            var d = JsonUtility.FromJson<SaveData>(json);
            day = d.day; escapes = d.escapes; gold = d.gold; bait = d.bait; arrivedToday = d.arrived; leaderId = d.leader;
            plots = d.plots ?? new(); animals = d.animals ?? new(); dayLog = d.log ?? new();
            while (plots.Count < Plots) plots.Add(new Plot());
            roster.Clear(); items.Clear();
            foreach (var sh in d.heroes)
            {
                var def = Data.Companions.FirstOrDefault(c => c.Id == sh.id); if (def == null) continue;
                roster.Add(new Hero { def = def, hp = sh.hp, hpB = sh.hpB, atkB = sh.atkB, defB = sh.defB, lv = Mathf.Max(1, sh.lv), xp = sh.xp });
            }
            for (int i = 0; i < d.keys.Count; i++) items[d.keys[i]] = d.vals[i];
            for (int i = 0; i < 5 && i < d.partyIds.Count; i++) party[i] = roster.FirstOrDefault(h => h.def.Id == d.partyIds[i]);
            DefaultLayout();
            if (d.objIds != null && d.objIds.Count > 0)
            {
                for (int i = 0; i < d.objIds.Count; i++) if (objPos.ContainsKey(d.objIds[i])) objPos[d.objIds[i]] = new Vector2Int(d.objX[i], d.objY[i]);
                pathCells = new HashSet<int>(d.paths ?? new());
            }
        }

        void NewGame()
        {
            day = 1; escapes = 0; gold = 60; bait = BaitPerDay; leaderId = null; roster.Clear(); items.Clear(); animals = new(); dayLog = new();
            plots = Enumerable.Range(0, Plots).Select(_ => new Plot()).ToList();
            for (int i = 0; i < 5; i++) party[i] = null;
            items["seed_wheat"] = 4; items["seed_carrot"] = 2; items["wheat"] = 2; DefaultLayout();
            dayLog.Add("미로 옆 작은 집에서 첫날이 밝았어요");
            NewHero(); SaveGame(); showMorning = true;
        }

        /// <summary>새 영웅 한 명 (지금 함께 있지 않은 동료 중 무작위, 떠났던 영웅도 Lv 1로).</summary>
        void NewHero()
        {
            var cand = Data.Companions.Where(c => roster.All(h => h.def.Id != c.Id)).ToList();
            arrivedToday = null; if (cand.Count == 0) return;
            var def = cand[Random.Range(0, cand.Count)];
            var h = new Hero { def = def }; h.hp = h.Max; roster.Add(h); arrivedToday = def.Id;
            dayLog.Add($"{Ga(def.Name)} 찾아왔어요");
        }

        /// <summary>다음 날 아침: 작물이 자라고, 가축이 먹고 내놓고, 영웅은 회복, 새 영웅이 옴.</summary>
        void NextDay()
        {
            day++; dayLog = new();
            // 텃밭: 하루씩 자람, 퇴비가 있으면 한 칸에 하루 더
            int manureUsed = 0; var ripe = new List<string>();
            foreach (var p in plots.Where(p => p.crop != "" && p.daysLeft > 0))
            {
                p.daysLeft--;
                if (p.daysLeft > 0 && Count("manure") > 0) { Add(items, "manure", -1); p.daysLeft--; manureUsed++; }
                if (p.daysLeft <= 0) ripe.Add(Crops.First(c => c.id == p.crop).name);
            }
            if (ripe.Count > 0) dayLog.Add($"다 자랐어요 · {string.Join(", ", ripe.Distinct())}");
            if (manureUsed > 0) dayLog.Add($"퇴비 {manureUsed}개로 밭이 하루 빨리 자랐어요");
            // 가축: 밀 → 당근 순으로 하나씩 먹고, 먹으면 내놓음
            int hungry = 0; var made = new Dictionary<string, int>();
            foreach (var a in animals)
            {
                string food = Count("wheat") > 0 ? "wheat" : Count("carrot") > 0 ? "carrot" : null;
                a.fed = food != null; if (!a.fed) { hungry++; continue; }
                Add(items, food, -1);
                var ad = AnimalDefs.First(x => x.id == a.kind); if (ad.product == null) continue;
                if (++a.timer >= ad.every) { a.timer = 0; Add(items, ad.product, 1); Add(made, ad.product, 1); }
            }
            if (made.Count > 0) dayLog.Add("가축이 내놓았어요 · " + string.Join(", ", made.Select(kv => $"{ItemName(kv.Key)} {kv.Value}")));
            if (hungry > 0) dayLog.Add($"먹이가 없어 굶은 가축 {hungry}마리 (밀이나 당근을 챙겨요)");
            // 번식: 같은 종류가 둘 이상 배불리 먹으면 가끔 새끼 (종류마다 6마리까지)
            foreach (var g in animals.Where(a => a.fed && a.kind != "dog").GroupBy(a => a.kind).ToList())
                if (g.Count() >= 2 && animals.Count(a => a.kind == g.Key) < 6 && Random.value < .12f)
                { animals.Add(new Animal { kind = g.Key }); dayLog.Add($"새끼 {Ga(ItemName(g.Key))} 태어났어요"); }
            HealParty(); bait = BaitPerDay; NewHero(); SaveGame();
        }

        // ================================================================= 낮의 창들 (농장 장면 위에 뜸, FarmScene.cs)
        // ---- 영웅: 목록과 먹이기
        void HeroesTab()
        {
            if (roster.Count == 0) { Text(dayBody, "함께하는 영웅이 없어요\n매일 아침 한 명씩 찾아와요", 0, 500, 1080, 200, 40, Dim, true, TextAlignmentOptions.Center); return; }
            for (int k = 0; k < roster.Count; k++)
            {
                var h = roster[k]; float x = 60 + (k % 4) * 244, y = 30 + (k / 4) * 300;
                var c = Rounded(Box(dayBody, x, y, 228, 284, Card, "hero")); c.GetComponent<Image>().raycastTarget = true;
                Face(c, h.def.Id, 24, 8, 180, 200);
                Text(c, h.def.Name, 0, 206, 228, 44, 32, Ink, true, TextAlignmentOptions.Center);
                Text(c, $"Lv {h.lv}", 0, 246, 228, 34, 26, Gold, true, TextAlignmentOptions.Center);
                if (h == Leader) { var tag = Rounded(Box(c, 8, 8, 84, 40, Hex("#f2c14e"))); Text(tag, "대표", 0, 0, 84, 40, 24, Ink, true, TextAlignmentOptions.Center); }
                var hh = h; c.gameObject.AddComponent<Button>().onClick.AddListener(() => HeroDetail(hh));
            }
        }

        void HeroDetail(Hero h)
        {
            if (dayPanel != null) Destroy(dayPanel.gameObject);
            dayPanel = Box(dayRoot, 0, 0, 1080, 1920, new Color(0, 0, 0, .45f), "panel"); dayPanel.GetComponent<Image>().raycastTarget = true;
            var p = Rounded(Box(dayPanel, 40, 140, 1000, 1560, DayBg, "detail")); p.GetComponent<Image>().raycastTarget = true;
            Face(p, h.def.Id, 30, 30, 300, 350);
            Text(p, h.def.Name, 360, 40, 600, 90, 72, Ink, true);
            Text(p, $"{Names.Of(h.def.Job)} · {(h.def.Ranged ? "뒤에서" : "앞에서")} · Lv {h.lv}", 362, 136, 600, 50, 32, Dim, true);
            var xb = Rounded(Box(p, 362, 196, 580, 24, new Color(0, 0, 0, .15f))); Box(xb, 2, 2, 576 * Mathf.Clamp01(h.xp / (float)h.XpNeed), 20, Hex("#f2b23a"));
            Text(p, $"경험 {h.xp} / {h.XpNeed}", 362, 226, 580, 40, 26, Dim);
            Text(p, $"체력 {h.Max:0}   공격 {h.Atk:0}   방어 {h.Def:0}", 362, 280, 620, 50, 34, Ink, true);
            Text(p, $"먹어서 오른 몫 · 체력 +{h.hpB * 100:0}% · 공격 +{h.atkB * 100:0}% · 방어 +{h.defB * 100:0}%", 362, 334, 620, 40, 24, Dim);
            // 기술
            float y = 410;
            Text(p, "기술", 40, y, 400, 50, 38, Ink, true); y += 56;
            foreach (var (lv, sk) in h.def.Learnset)
            {
                var s = Data.Skills[sk]; bool has = lv <= h.lv;
                Text(p, $"{(has ? "" : $"Lv {lv} · ")}{s.Name}{(s.Passive ? " (늘 켜짐)" : "")}", 60, y, 900, 40, 30, has ? Ink : Hex("#b9ab8e"), has);
                Text(p, s.Desc, 60, y + 38, 900, 34, 24, has ? Dim : Hex("#c9bea6")); y += 80;
            }
            if (h.def.Ultimate != null) { Text(p, $"궁극기 · {h.def.Ultimate.Name}", 60, y, 900, 40, 30, Gold, true); Text(p, h.def.Ultimate.Desc, 60, y + 38, 900, 34, 24, Dim); y += 90; }
            // 먹이기
            Text(p, "먹이기 (영구로 올라요)", 40, 1120, 600, 50, 38, Ink, true);
            var foods = Foods.Keys.Where(f => Count(f) > 0).ToList();
            if (foods.Count == 0) Text(p, "먹일 것이 없어요 · 텃밭, 가축, 낚시에서 구해요", 60, 1190, 900, 44, 28, Dim);
            for (int i = 0; i < foods.Count; i++)
            {
                var f = foods[i]; var (st, amt) = Foods[f]; float x = 40 + (i % 4) * 232, yy = 1180 + (i / 4) * 170;
                var c = Rounded(Box(p, x, yy, 220, 156, Card, "food")); c.GetComponent<Image>().raycastTarget = true;
                IconAt(c, f, 14, 14, 72);
                Text(c, $"×{Count(f)}", 96, 20, 120, 50, 36, Ink, true);
                Text(c, ItemName(f), 14, 92, 200, 30, 24, Ink, true);
                Text(c, StatText(st, amt), 14, 120, 200, 30, 22, Green_);
                c.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (Count(f) <= 0) return;
                    Add(items, f, -1); if (st == 'h') h.hpB += amt; else if (st == 'a') h.atkB += amt; else h.defB += amt;
                    h.hp = h.Max; Sfx("buff", .6f); SaveGame(); HeroDetail(h);
                });
            }
            if (h == Leader) { var tg = Rounded(Box(p, 40, 390, 260, 56, Hex("#f2c14e"))); Text(tg, "농장의 대표", 0, 0, 260, 56, 28, Ink, true, TextAlignmentOptions.Center); }
            else Btn(p, "대표로 정하기", 40, 390, 260, 64, () => { leaderId = h.def.Id; Sfx("buff", .5f); SaveGame(); HeroDetail(h); }, Sky2, 28);
            Btn(p, "닫기", 360, 1460, 280, 84, () => { Destroy(dayPanel.gameObject); dayPanel = null; ShowDay("heroes"); }, Sky2, 36);
        }

        // ---- 가축
        void AnimalsTab()
        {
            Text(dayBody, $"아침마다 밀이나 당근을 하나씩 먹고 내놓아요 · 먹이 {Count("wheat") + Count("carrot")}개", 0, 20, 1080, 44, 28, Dim, false, TextAlignmentOptions.Center);
            if (animals.Count == 0) { Text(dayBody, "아직 가축이 없어요\n상점에서 사거나 미로에서 길 잃은 동물을 데려와요", 0, 500, 1080, 200, 38, Dim, true, TextAlignmentOptions.Center); return; }
            var groups = animals.GroupBy(a => a.kind).ToList();
            for (int k = 0; k < groups.Count; k++)
            {
                var g = groups[k]; var ad = AnimalDefs.First(x => x.id == g.Key); float y = 90 + k * 200;
                var c = Rounded(Box(dayBody, 60, y, 960, 184, Card, "animal"));
                IconAt(c, g.Key, 20, 12, 160);
                Text(c, $"{ad.name} {g.Count()}마리", 210, 20, 700, 64, 48, Ink, true);
                string what = ad.id switch
                {
                    "dog" => "미로에 같이 가서 출구 쪽을 짖어 알려 줘요",
                    "pig" => "퇴비 · 밭이 하루 빨리 자라요",
                    _ => $"{ItemName(ad.product)} · {(ad.every == 1 ? "매일" : $"{ad.every}일마다")}",
                };
                Text(c, what, 210, 90, 740, 44, 30, Dim);
                int hungry = g.Count(a => !a.fed);
                Text(c, hungry > 0 && day > 1 ? $"어제 굶은 {hungry}마리" : g.Count() >= 2 && ad.id != "dog" ? "둘 이상이면 가끔 새끼가 태어나요" : "", 210, 134, 740, 40, 26, hungry > 0 ? Red : Green_);
            }
        }

        // ---- 낚시: 찌가 쑥 들어가는 순간 누르기
        int fishState; float fishT, biteAt; string fishResult;   // 0 기다림 전, 1 던짐, 2 입질, 3 결과
        RectTransform bobber, fishWater; Image fishResultImg; TextMeshProUGUI fishText, fishBtn;
        void FishTab()
        {
            var pond = Rounded(Box(dayBody, 60, 20, 960, 1180, Hex("#7fb8d8"), "pond")); pond.GetComponent<Image>().raycastTarget = true;
            var bg = Resources.Load<Texture2D>("Art/farm/river");
            if (bg != null) { bg.filterMode = FilterMode.Point; var img = pond.GetComponent<Image>(); img.sprite = Sprite.Create(bg, new Rect(0, 0, bg.width, bg.height), Vector2.one * .5f); img.type = Image.Type.Simple; img.color = Color.white; }
            fishWater = pond;
            bobber = Box(pond, 450, 840, 60, 60, Color.white, "bobber"); bobber.GetComponent<Image>().sprite = Circle(); bobber.GetComponent<Image>().color = Hex("#e8483c");
            Box(bobber, 0, 0, 60, 28, Color.white).GetComponent<Image>().sprite = Circle();
            bobber.gameObject.SetActive(false);
            fishResultImg = Box(pond, 380, 640, 200, 200, Color.white, "catch").GetComponent<Image>(); fishResultImg.preserveAspect = true; fishResultImg.gameObject.SetActive(false);
            fishText = Text(dayBody, "", 0, 1220, 1080, 60, 40, Ink, true, TextAlignmentOptions.Center);
            Btn(dayBody, bait > 0 ? $"던지기 · 미끼 {bait} / {BaitPerDay}" : "오늘 미끼를 다 썼어요", 160, 1300, 760, 150, FishPress, bait > 0 ? Hex("#a9c8ef") : Hex("#ddd3bd"), 44);
            fishBtn = dayBody.GetChild(dayBody.childCount - 1).GetComponentInChildren<TextMeshProUGUI>();
            pond.gameObject.AddComponent<Button>().onClick.AddListener(FishPress);
            fishState = 0; fishText.text = "찌가 쑥 들어가면 바로 눌러요";
        }

        void FishPress()
        {
            if (dayTab != "fish") return;
            if (fishState == 0 || fishState == 3)
            {
                if (bait <= 0) { Toast("내일 미끼가 다시 생겨요"); return; }
                bait--; fishState = 1; fishT = 0; biteAt = Random.Range(1.5f, 4f); fishResultImg.gameObject.SetActive(false);
                bobber.gameObject.SetActive(true); fishText.text = "기다리는 중…"; Sfx("tap", .5f); SaveGame();
                if (fishBtn != null) fishBtn.text = $"낚아채기 · 미끼 {bait} / {BaitPerDay}"; return;
            }
            if (fishState == 1) { fishState = 3; bobber.gameObject.SetActive(false); fishText.text = "너무 일렀어요 · 미끼만 잃었어요"; RefreshFishBtn(); return; }
            if (fishState == 2)
            {
                float r = Random.value; string got; int n = 1;
                if (r < .6f) got = "fish"; else if (r < .8f) got = "bigfish";
                else if (r < .88f) { got = "seed_" + Crops[Random.Range(0, Crops.Length)].id; n = Random.Range(1, 3); }
                else if (r < .96f) got = "gold"; else got = "boot";
                if (got == "gold") { n = Random.Range(10, 31); gold += n; fishText.text = $"보물 상자! {n}골드"; }
                else { Add(items, got, n); fishText.text = $"{ItemName(got)}{(n > 1 ? $" {n}개" : "")}를 낚았어요"; }
                fishResultImg.sprite = Icon(got.StartsWith("seed_") ? "seed" : got); fishResultImg.gameObject.SetActive(fishResultImg.sprite != null);
                fishState = 3; bobber.gameObject.SetActive(false); Sfx("win", .5f); SaveGame(); RefreshFishBtn();
            }
        }
        void RefreshFishBtn() { if (bait <= 0) ShowDayKeepFish(); else if (fishBtn != null) fishBtn.text = $"던지기 · 미끼 {bait} / {BaitPerDay}"; }
        void ShowDayKeepFish() { var t = fishText.text; var img = fishResultImg.sprite; bool on = fishResultImg.gameObject.activeSelf; ShowDay("fish"); fishText.text = t; fishResultImg.sprite = img; fishResultImg.gameObject.SetActive(on); fishState = 3; }

        /// <summary>매 프레임 (낮 화면): 찌 출렁임과 입질, 알림 글 지우기.</summary>
        void DayTick()
        {
            if (dayToast != null && toastUntil > 0 && Time.time > toastUntil) { dayToast.text = ""; toastUntil = 0; }
            if (dayRoot == null || !dayRoot.gameObject.activeSelf || dayTab != "fish" || bobber == null) return;
            if (fishState == 1)
            {
                fishT += Time.deltaTime; bobber.anchoredPosition = new Vector2(450, -840 + Mathf.Sin(fishT * 3) * 6);
                if (fishT >= biteAt) { fishState = 2; fishT = 0; Sfx("hit", .5f); fishText.text = "지금!"; }
            }
            else if (fishState == 2)
            {
                fishT += Time.deltaTime; bobber.anchoredPosition = new Vector2(450, -840 - 30 + Mathf.Sin(fishT * 40) * 8);
                if (fishT > .75f) { fishState = 3; bobber.gameObject.SetActive(false); fishText.text = "놓쳤어요"; RefreshFishBtn(); }
            }
        }

        // ---- 그림
        readonly Dictionary<string, Sprite> icons = new();
        Sprite Icon(string id)
        {
            if (icons.TryGetValue(id, out var s)) return s;
            var t = Resources.Load<Texture2D>("Art/items/" + id);
            if (t != null) { t.filterMode = FilterMode.Point; s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), Vector2.one * .5f, 100); }
            else if (id == "sword") s = Frames("captain")[0];
            return icons[id] = s;
        }
        void IconAt(Transform p, string id, float x, float y, float size)
        {
            var sp = Icon(id); if (sp == null) return;
            var im = Box(p, x, y, size, size, Color.white, "icon").GetComponent<Image>(); im.sprite = sp; im.preserveAspect = true;
            if (id == "glowwool") im.color = new Color(.7f, .9f, 1f);
        }

        // ================================================================= 미로 속: 개가 짖어 출구 쪽을 알려 줌
        void DogHint()
        {
            var next = maze.StepToward(pos, maze.Exit);
            int k = System.Array.FindIndex(MazeGen.Dirs, d => (pos.x + d.dx, pos.y + d.dy) == next); if (k < 0) return;
            int rel = (k - dir + 4) % 4;
            Say("멍멍! 출구는 " + (rel == 0 ? "앞쪽" : rel == 1 ? "오른쪽" : rel == 2 ? "뒤쪽" : "왼쪽") + " 같아요"); Sfx("tap", .6f);
        }

        // ================================================================= 시험 주소
        void DebugStart()
        {
            // 영웅 다섯 (마왕 기본 일행), 살림 조금
            roster.Clear(); string[] ids = { "guard", "captain", "mage", "imp", "sprite" };
            foreach (var id in ids) { var h = new Hero { def = Data.Companions.First(c => c.Id == id), lv = 3 }; h.hp = h.Max; roster.Add(h); }
            for (int i = 0; i < 5; i++) party[i] = null; DefaultParty();
            gold = 240; day = 4; escapes = 1; arrivedToday = "elf"; var e = new Hero { def = Data.Companions.First(c => c.Id == "elf") }; e.hp = e.Max; roster.Add(e);
            items["seed_wheat"] = 3; items["seed_pumpkin"] = 1; items["wheat"] = 5; items["carrot"] = 3; items["egg"] = 2; items["fish"] = 2; items["milk"] = 1; items["wool"] = 1; items["torch"] = 1;
            plots[0].crop = "wheat"; plots[0].daysLeft = 0; plots[1].crop = "carrot"; plots[1].daysLeft = 1; plots[2].crop = "pumpkin"; plots[2].daysLeft = 2;
            animals = new() { new Animal { kind = "chicken", fed = true }, new Animal { kind = "chicken", fed = true }, new Animal { kind = "cow", fed = true }, new Animal { kind = "dog", fed = true } };
            dayLog = new() { "실비엔이 찾아왔어요", "다 자랐어요 · 밀", "가축이 내놓았어요 · 달걀 2, 우유 1" };
            foreach (var t in new[] { "home", "heroes", "animals", "fish", "shop", "bag", "seed", "house", "gate", "morning" })
                if (debug.StartsWith("day_" + t)) { ShowDay(t); if (debug.Contains("detail")) HeroDetail(roster[0]); return; }
            if (debug.Contains("night")) night = debug[debug.IndexOf("night") + 5] - '0'; else night = escapes + 1;
            if (debug.StartsWith("win")) { NewNight(); nightGold = 120; Add(nightItems, "seed_berry", 2); rescued = "sheep"; Result(true); }
            else if (debug.StartsWith("timeout")) { NewNight(); playing = true; fallen.Add("핌"); Result(false, true); }
            else if (debug.StartsWith("dead")) { NewNight(); playing = true; fallen.AddRange(new[] { "브로크", "이그나" }); Result(false); }
            else if (debug.Contains("form")) { NewNight(); StartCard(); }
            else { NewNight(); playing = true; overlay.gameObject.SetActive(false); }
        }
    }
}
