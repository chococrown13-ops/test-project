#if UNITY_EDITOR
// 규칙 시험 + 봇 판: unity -batchmode -executeMethod DemonKing.EditorTools.SelfTest.Run
using System;
using System.Collections.Generic;
using System.Linq;
using DemonKing.Logic;
using UnityEditor;
using UnityEngine;

namespace DemonKing.EditorTools
{
    public static class SelfTest
    {
        static int fails;
        static void Check(bool ok, string what) { if (!ok) { fails++; Debug.LogError("FAIL " + what); } else Debug.Log("ok   " + what); }

        [MenuItem("DemonKing/Self Test")]
        public static void LangOnly()   // 영어 문구표만 빠르게
        {
            fails = 0; Lang(); Sites();
            Debug.Log(fails == 0 ? "SELFTEST PASS" : $"SELFTEST FAIL {fails}");
            if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 1);
        }

        /// <summary>CrazyGames SDK의 사이트 잠금은 허용 목록에 없는 주소에서 게임을 일부러 멈춤 (검은 화면). 우리 사이트 주소가 모두 목록에 있는지.</summary>
        static void Sites()
        {
            var list = System.IO.File.ReadAllText("Assets/CrazySDK/Resources/CrazyGamesSettings.asset");
            foreach (var host in new[] { "chococrown13-ops.github.io", "test-project-games.pages.dev" })   // GitHub Pages, Cloudflare Pages (2026-12-17 pages.dev 검은 화면)
                Check(list.Contains("  - " + host + "\n"), "sites: CrazyGames site lock allows " + host);
        }

        static void Lang()
        {
            var table = System.IO.File.ReadAllText("Assets/Resources/Lang/en.txt");
            L.Load(table); L.Set(true, table);
            Check(L.T("힘껏 치기") == "Power Strike", "lang: exact line");
            Check(L.T("골드 +350") == "Gold +350", "lang: template with a number");
            Check(L.T("브로크의 장비 조각 +3") == "Brok's Gear Shards +3", "lang: a name inside a template is translated too: " + L.T("브로크의 장비 조각 +3"));
            Check(L.T("웨이브 2 / 3") == "Wave 2 / 3", "lang: wave label");
            Check(L.T("2장 엘프의 숲 변두리") == "Ch.2 Edge of the Elf Forest", "lang: chapter name");
            // 데이터 속 이름·스테이지·기술·대사가 모두 바뀌는지
            var miss = new List<string>();
            foreach (var st in Data.Stages) if (L.T(st.name) == st.name) miss.Add(st.name);
            foreach (var c in Data.Companions) { if (L.T(c.Name) == c.Name) miss.Add(c.Name); if (c.Title != "" && L.T(c.Title) == c.Title) miss.Add(c.Title); }
            Check(miss.Count == 0, "lang: every stage and companion name has English (" + string.Join(", ", miss.Take(8)) + ")");
            Check(L.T("브로크 <size=20><color=#7d6e57>Lv 47</color></size>") == "Brok <size=20><color=#7d6e57>Lv 47</color></size>", "lang: text between rich-text tags");
            Check(L.T("불꽃 감독관 이그나 합류!") == "Flame Overseer Igna joined!", "lang: title + name inside a template: " + L.T("불꽃 감독관 이그나 합류!"));
            Check(L.T("인간 2/3") == "Human 2/3", "lang: a number after a word");
            Check(L.T("3-10 서리 늑대 무리 (강적)") == "3-10 Frost Wolf Pack (Elite)", "lang: a stage name is not read as a wave number: " + L.T("3-10 서리 늑대 무리 (강적)"));
            Check(L.T("인간 전사, 불꽃 조각\n궁극기 불꽃 돌진, 2연결형") == "Human Warrior, Flame Shard\nUltimate Flame Charge, 2-chain type", "lang: join card lines: " + L.T("인간 전사, 불꽃 조각\n궁극기 불꽃 돌진, 2연결형"));
            Check(L.T("이 문장은 표에 없음") == "이 문장은 표에 없음", "lang: a missing line stays Korean");
            var fox = new Companion(Data.Companions.First(d => d.Name == "설이"));
            Check(fox.FullName == "Seol, the Shivering Snow Fox", "lang: English full name is 'Name, the Title': " + fox.FullName);
            Check(L.T(fox.FullName + " 합류!") == "Seol, the Shivering Snow Fox joined!", "lang: join title");
            L.Set(false);
            Check(fox.FullName == "꼬리 시린 눈여우 설이", "lang: Korean full name stays 'title name'");
            Check(L.T("힘껏 치기") == "힘껏 치기", "lang: Korean mode leaves text alone");
        }

        public static void Run()
        {
            fails = 0;
            Blocks(); Synergy(); Learning(); King(); StoryFlow(); Placement(); Economy(); Gear(); Evolve(); OneActive(); Frost(); Tiers(); Castle(); OldSave(); Tower(); Lang(); Sites(); ChainStyles();
            Bots();
            TowerBots("36,96,156", 6);
            Debug.Log(fails == 0 ? "SELFTEST PASS" : $"SELFTEST FAIL {fails}");
            if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 1);
        }

        static Battle Fresh() { var b = new Battle(new Save(), 3); b.Bar.Clear(); return b; }

        static void Blocks()
        {
            var b = Fresh();
            foreach (var o in new[] { 0, 0, 1, 1, 1, 1, 2 }) b.Bar.Add(new Block(o));
            var g = b.Groups().Select(x => x.len).ToArray();
            Check(g.SequenceEqual(new[] { 2, 3, 1, 1 }), $"groups 0 0 1 1 1 1 2 -> 2,3,1,1 (got {string.Join(",", g)})");
            Check(b.GroupAt(5) == (5, 1), "a run of four is cut 3 + 1");
            int enemyHp = (int)b.Enemies.Sum(e => e.Hp);
            b.UseBlock(3);   // the three 1-blocks
            Check(b.Bar.Count == 4, "using a 3-chain removes three blocks");
            Check(b.Events.Any(e => e.Kind == "ult" && e.Chain == 3), "3-chain ultimate fired with chain 3");
            // a fallen owner's blocks are thrown away without a skill
            var b2 = Fresh(); b2.Bar.Add(new Block(1)); b2.Allies[1].Hp = 0; int ev = b2.Events.Count;
            b2.UseBlock(0);
            Check(b2.Bar.Count == 0 && !b2.Events.Skip(ev).Any(e => e.Kind == "ult"), "fallen ally's block is discarded");
            // bar never grows past nine
            var b3 = new Battle(new Save(), 4);
            for (int i = 0; i < 2000 && b3.Result == 0; i++) b3.Tick();
            Check(b3.Bar.Count <= Battle.BarSize, "bar holds at most nine");
        }

        static void Synergy()
        {
            var s = new Save();  // guard, captain, mage, imp, sprite + fire seal
            var syn = s.Synergy;
            Check(syn.Fire2 && !syn.Knight2 && !syn.Demon2, "captain + fire seal = 불꽃 2 only");
            s.Seal = new Tag(Race.Demon);
            Check(s.Synergy.Demon2 && !s.Synergy.Fire2, "imp + demon seal = 마족 2");
            s.Party[1] = 1;      // dwarf in for captain: two knights
            Check(s.Synergy.Knight2, "guard + dwarf = 기사 2");
            var b = new Battle(s, 1);
            Check(Math.Abs(b.BlockEvery - Battle.BlockInterval * Data.KingPassiveBlock * 0.9f) < 1e-4, "마족 2 shortens the block interval");
        }

        static void Learning()
        {
            var c = new Companion(Data.Companions[0]);   // guard: bash, t_guard(고유 특성) at 1; cover 10; taunt 20; shove 30
            Check(c.Skills.SequenceEqual(new[] { "bash", "t_guard" }) && !c.Skills.Contains(c.Def.Ultimate.Id), "level 1: one active and one passive; the signature ultimate takes no slot");
            c.GainXp(10000000);
            Check(c.Skills.Count == 4 && c.Pending.Count == 1 && c.Pending.Peek() == "shove", "fifth skill waits for a choice");
            c.Resolve(0);
            Check(c.Skills[0] == "shove" && c.Forgotten.Contains("bash"), "replace slot 0 → shove, bash forgotten");
            // 서고: 버린 기술을 다시 배움 (칸이 차 있으면 바꿀 칸을 골라야 함)
            Check(c.Relearnable.Any(l => l.skill == "bash") && !c.Relearn("bash", -1) && c.Relearn("bash", 1) && c.Skills[1] == "bash" && c.Forgotten.Contains("t_guard") && !c.Forgotten.Contains("bash"), "the library brings a dropped skill back in place of another");
            Check(!c.Relearnable.Any(l => l.level > c.Level), "the library only has skills from levels already passed");
            var d = new Companion(Data.Companions[0]); d.GainXp(10000000); d.Resolve(-1);
            Check(!d.Skills.Contains("shove") && d.Forgotten.Contains("shove") && d.Skills.Count == 4, "not learning keeps the four");
            Check(d.Level == Companion.MaxLevel, "level stops at 300");
            var e = new Companion(Data.Companions[0]); e.GainXp(Enumerable.Range(1, 9).Sum(Companion.XpToNext));
            Check(e.Level == 10 && e.Skills.Count == 3, "level 10 brings the third skill");
            // a battle that crosses a wave gap must show the new wave: Spawned changes when the new enemies appear
            var b = new Battle(new Save(), 5, 4); int sp = b.Spawned;   // 2-2: 두 번째 무리가 골렘
            foreach (var x in b.Enemies) x.Hp = 0;
            b.Tick(); Check(b.Spawned == sp && b.Result == 0, "wave cleared: a short gap, no new enemies yet");
            for (int i = 0; i < 40; i++) b.Tick();
            Check(b.Spawned == sp + 1 && b.Enemies.Any(x => x.Def.Id == "golem" && x.Alive), "after the gap the boss wave is spawned");
        }

        static void StoryFlow()
        {
            var s = Save.NewStory();
            Check(s.Joined.Count == 2 && s.PartyCount == 2 && s.KingShards == 0 && s.Seal == null, "story starts with two companions, no shard, no seal");
            var j = s.FirstClear(0);
            Check(j != null && j.Def.Id == "sprite" && s.PartyCount == 3 && s.Stage == 1, "clearing 1-1 brings the forest spirit");
            Check(s.FirstClear(0) == null && s.Stage == 1, "replaying a cleared stage changes nothing");
            for (int k = 1; k < 5; k++) s.FirstClear(k);
            Check(s.Joined.Count == 5 && s.KingShards == 0, "before the boss: five companions, still no shard");
            var c = s.FirstClear(5);
            Check(c != null && c.Def.Id == "captain" && s.KingShards == 1 && s.Seal.HasValue, "beating the burning captain: he joins and the fire shard opens the seal");
        }

        static void Placement()
        {
            var s = new Save();   // party 0,2,3,4,5 on cells 1,3 (front) and 10,12,14 (back)
            Check(s.PlaceAt(2, 7) && s.Cell[1] == 7 && s.SlotAt(3) < 0, "a companion moves to any free cell of the 3x5 board");
            Check(s.PlaceAt(2, 10) && s.Cell[1] == 10 && s.Cell[2] == 7, "moving onto someone swaps the two cells");
            s.Remove(0);
            Check(s.PlaceAt(1, 0) && s.Party[0] == 1 && s.Cell[0] == 0 && s.PartyCount == 5, "a newcomer takes the free party place at the chosen cell");
            Check(!s.PlaceAt(6, 4) && s.PartyCount == 5, "no sixth companion on the board");
            var b = new Battle(s, 1, 0);
            Check(b.Allies.All(a => a.X == s.Cell[a.Slot] % Save.Cols && a.Y == 3 + s.Cell[a.Slot] / Save.Cols), "battle puts each companion on its own cell");
            Check(b.Allies.First(a => a.RosterIndex == 1).Front && !b.Allies.First(a => a.RosterIndex == 2).Front, "the front row counts as front, the middle row does not");
            Check(b.Enemies.All(e => e.Y <= 2) && b.Enemies.Select(e => (e.X, e.Y)).Distinct().Count() == b.Enemies.Count, "enemies stand on their own cells in the top half");
            // 배치 고민: 뛰어드는 적, 기사 보호, 줄 공격, 열을 정한 적
            var ds = new Save(); var dive = new Battle(ds, 1, -1, ("시험", 10, new[] { new[] { "frostwolf" } }, 0));
            var back = dive.Allies.OrderByDescending(a => a.Y).First().Y;
            for (int t = 0; t < 10; t++) dive.Tick();
            var wolf = dive.Enemies[0];
            Check(wolf.Aim != null && wolf.Aim.Y == back && Battle.Dist(wolf, wolf.Aim) <= 1, "a diving wolf leaps next to a back-row companion");
            Check(Battle.EnemyCells(new[] { "archer@4", "slime@0", "slime" }).SequenceEqual(new[] { (4, 0), (0, 1), (2, 1) }), "an enemy with @column stands in that column");
            var gs = new Save(); int knight = gs.Roster.FindIndex(c => c.Def.Job == Job.Knight && gs.Party.Contains(gs.Roster.IndexOf(c)));
            int other = gs.Party.First(r => r >= 0 && gs.Roster[r].Def.Job != Job.Knight);
            gs.PlaceAt(knight, 2); gs.PlaceAt(other, 7);
            var gb = new Battle(gs, 1, 0); var behind = gb.Allies.First(a => a.RosterIndex == other);
            Check(gb.Guarded(behind) && !gb.Guarded(gb.Allies.First(a => a.RosterIndex == knight)), "a knight in front guards the companion behind it in the same column");
            var rs = new Save(); var rb = new Battle(rs, 1, -1, ("시험", 10, new[] { new[] { "bosselder" } }, 0));
            var elder = rb.Enemies[0]; var row = rb.Allies.Where(a => a.Y == 5).ToList(); var hpBefore = rb.Allies.ToDictionary(a => a, a => a.Hp);
            elder.Aim = row[0];
            typeof(Battle).GetMethod("Cast", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(rb, new object[] { elder, Data.EnemySkills["bosselder"][0], 1f, "skill", 1 });
            Check(rb.Allies.Where(a => a.Y == 5).All(a => a.Hp < hpBefore[a]) && rb.Allies.Where(a => a.Y != 5).All(a => a.Hp == hpBefore[a]), "a row attack hits only the targeted row");
            // 영웅 차별화: 고유 특성은 Lv 1 패시브, 고유 궁극기는 영웅마다
            Check(Data.Companions.All(u => u.Learnset.Any(l => l.level == 1 && l.skill == "t_" + u.Id)), "every hero learns its own trait at level 1");
            // 동료마다 빠짐없이: 칭호·진화 칭호·전용 장비 둘·궁극기 1·2·3연결 설명·그림·대사 이름
            var missing = Data.Companions.Where(u => !Data.Titles.ContainsKey(u.Id) || !Data.EvolveTitles.ContainsKey(u.Id) || !Data.Gear.TryGetValue(u.Id, out var gr) || gr.Length != 2
                || u.Ultimate.Stacks.Length != 3 || Resources.Load<Texture2D>("Art/units/" + u.Id) == null || !Story.Speaker.ContainsKey(u.Id)).Select(u => u.Id).ToList();
            Check(missing.Count == 0, $"every companion has titles, two gear pieces, three chain lines, art and a name (missing: {string.Join(",", missing)})");
            Check(Data.Companions.Select(u => u.Id).Distinct().Count() == Data.Companions.Length && Data.Companions.Length >= 50, "companion ids are unique; the seven new batches are in (50)");
            Check(!Data.Companions.Any(u => Data.Enemies.ContainsKey(u.Id)), $"companion ids never reuse an enemy id (art and big-unit checks go by id): {string.Join(",", Data.Companions.Where(u => Data.Enemies.ContainsKey(u.Id)).Select(u => u.Id))}");
            Check(Data.Companions.Take(17).Select(u => u.Id).SequenceEqual(new[] { "guard", "dwarf", "captain", "mage", "imp", "sprite", "elf", "wolf", "bear", "elder", "bard", "ghost", "cat", "angel", "sword", "veteran", "general" }), "old companions keep their order (saves keep the party by roster index)");
            // 둠바르 수리비: 같은 적을 때릴 때마다 방어 −8%씩, 3번까지 (예전엔 −8%에서 멈췄음)
            {
                var rs9 = new Save(); var rb9 = new Battle(rs9, 1, -1, ("시험", 10, new[] { new[] { "bones" } }, 0));
                var dw9 = rb9.Allies.FirstOrDefault(a => a.Def.Id == "dwarf");
                if (dw9 == null) { rs9.Joined.Add("dwarf"); rs9.PlaceAt(rs9.Roster.FindIndex(c => c.Def.Id == "dwarf"), rs9.Cell[0]); rb9 = new Battle(rs9, 1, -1, ("시험", 10, new[] { new[] { "bones" } }, 0)); dw9 = rb9.Allies.First(a => a.Def.Id == "dwarf"); }
                var foe9 = rb9.Enemies[0]; foe9.MaxHp = foe9.Hp = 1e9f; var got9 = new List<float>();
                for (int t = 0; t < 4000 && got9.Count < 4; t++)
                {
                    int sw9 = dw9.Swings; rb9.Tick(); foe9.Hp = foe9.MaxHp;
                    if (dw9.Swings > sw9 && dw9.Aim == foe9) got9.Add(foe9.Buffs.Where(b => b.k == "def:수리비").Sum(b => b.v));
                }
                Check(got9.Count == 4 && Math.Abs(got9[0] + .08f) < 1e-4 && Math.Abs(got9[1] + .16f) < 1e-4 && Math.Abs(got9[2] + .24f) < 1e-4 && Math.Abs(got9[3] + .24f) < 1e-4, $"둠바르 수리비 stacks −8/−16/−24% and stops at three (got {string.Join(",", got9.Select(v => v.ToString("0.00")))})");
            }
            // 소소 붕대 매듭: 전투마다 한 번, 쓰러질 동료를 체력 1로
            {
                var ns = new Save(); ns.Joined.Add("nurse"); Check(ns.PlaceAt(ns.Roster.FindIndex(c => c.Def.Id == "nurse"), ns.Cell[0]), "nurse takes a party place");
                var nb = new Battle(ns, 1, -1, ("시험", 10, new[] { new[] { "slime" } }, 0)); var hurt = typeof(Battle).GetMethod("Hurt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var v1 = nb.Allies.First(a => a.Def.Id != "nurse"); hurt.Invoke(nb, new object[] { null, v1, v1.MaxHp * 5, "hit", true });
                var v2 = nb.Allies.First(a => a.Def.Id != "nurse" && a != v1); hurt.Invoke(nb, new object[] { null, v2, v2.MaxHp * 5, "hit", true });
                Check(v1.Alive && Math.Abs(v1.Hp - 1) < 1e-3 && !v2.Alive, "소소: the first fatal hit leaves 1 hp, the second one in the same battle knocks out");
            }
            // 이엔 맑은 샘: 이엔이 회복한 동료만 2초간 방어 +15%
            {
                var es = new Save(); es.Joined.Add("spring"); es.PlaceAt(es.Roster.FindIndex(c => c.Def.Id == "spring"), es.Cell[0]);
                var eb = new Battle(es, 1, -1, ("시험", 10, new[] { new[] { "slime" } }, 0)); var mend = typeof(Battle).GetMethod("Mend", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var sp9 = eb.Allies.First(a => a.Def.Id == "spring"); var o1 = eb.Allies.First(a => a != sp9); var o2 = eb.Allies.First(a => a != sp9 && a != o1);
                mend.Invoke(eb, new object[] { o1, 1f, false, sp9 }); mend.Invoke(eb, new object[] { o2, 1f, false, null });
                Check(o1.Buffs.Any(b => b.k == "def:샘물") && !o2.Buffs.Any(b => b.k == "def:샘물"), "이엔: only her healing gives +15% defence");
            }
            // 5차: 로데른 녹슨 맹세는 처음 절반 아래일 때 한 번만, 그론은 받는 피해 −10%
            {
                var oath5 = new Save(); oath5.Joined.Add("armor"); oath5.Joined.Add("mossrock");
                oath5.PlaceAt(oath5.Roster.FindIndex(c => c.Def.Id == "armor"), oath5.Cell[0]); oath5.PlaceAt(oath5.Roster.FindIndex(c => c.Def.Id == "mossrock"), oath5.Cell[1]);
                var ob5 = new Battle(oath5, 1, -1, ("시험", 10, new[] { new[] { "slime" } }, 0)); var hurt5 = typeof(Battle).GetMethod("Hurt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var ar = ob5.Allies.First(a => a.Def.Id == "armor");
                hurt5.Invoke(ob5, new object[] { null, ar, ar.MaxHp * .6f, "hit", true }); int n1 = ar.Buffs.Count(b => b.k == "def:맹세");
                ar.Hp = ar.MaxHp; hurt5.Invoke(ob5, new object[] { null, ar, ar.MaxHp * .6f, "hit", true }); int n2 = ar.Buffs.Count(b => b.k == "def:맹세");
                Check(n1 == 1 && n2 == 1, $"로데른: the oath buff comes once per battle (got {n1},{n2})");
                var dmg = typeof(Battle).GetMethod("Damage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var go = ob5.Allies.First(a => a.Def.Id == "mossrock"); var sl = ob5.Enemies.First();
                float avg() { float s = 0; for (int k = 0; k < 400; k++) s += (float)dmg.Invoke(ob5, new object[] { sl, go, 1f }); return s / 400; }   // 피해는 ±8% 흔들림
                float withT = avg(); go.Traits.Remove("t_mossrock"); float without = avg(); go.Traits.Add("t_mossrock");
                Check(Math.Abs(withT / without - .9f) < .02f, $"그론: takes 10% less damage (got {withT / without:0.000})");
            }
            // 6차: 도란 근성은 맞을 때마다 +3%, 열 번에서 멈춤 / 유엘은 4장(47 뒤)에 합류
            {
                var bs6 = new Save(); bs6.Joined.Add("badger"); bs6.PlaceAt(bs6.Roster.FindIndex(c => c.Def.Id == "badger"), bs6.Cell[0]);
                var bb6 = new Battle(bs6, 1, -1, ("시험", 10, new[] { new[] { "slime" } }, 0)); var hurt6 = typeof(Battle).GetMethod("Hurt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var bd = bb6.Allies.First(a => a.Def.Id == "badger"); var sl6 = bb6.Enemies.First(); var got6 = new List<float>();
                for (int k = 0; k < 12; k++) { bd.Hp = bd.MaxHp; hurt6.Invoke(bb6, new object[] { sl6, bd, 1f, "hit", false }); got6.Add(bd.Buffs.Where(b => b.k == "atk:근성").Sum(b => b.v)); }
                Check(Math.Abs(got6[0] - .03f) < 1e-4 && Math.Abs(got6[2] - .09f) < 1e-4 && Math.Abs(got6[11] - .3f) < 1e-4, $"도란: grit +3% per hit, stops at +30% (got {got6[0]:0.00},{got6[2]:0.00},{got6[11]:0.00})");
                var ms6 = Save.NewStory(); for (int k = 0; k <= 47; k++) ms6.FirstClear(k);
                Check(ms6.Joined.Contains("moonhunter") && !ms6.Joined.Contains("librarian"), "유엘 joins after stage 47, 델린 not yet");
            }
            // 7차: 속성마다 넷째 동료 (인장 하나로 5명 단계가 가능) / 뮤리 회복은 방어막도
            foreach (var sh in new[] { Shard.Fire, Shard.Frost, Shard.Shadow, Shard.Storm, Shard.Void })
                Check(Data.Companions.Count(u => u.Shard == sh) >= 4, $"shard {sh} has four companions");
            {
                var ms7 = new Save(); ms7.Joined.Add("moonshade"); ms7.PlaceAt(ms7.Roster.FindIndex(c => c.Def.Id == "moonshade"), ms7.Cell[0]);
                var mb7 = new Battle(ms7, 1, -1, ("시험", 10, new[] { new[] { "slime" } }, 0)); var mend7 = typeof(Battle).GetMethod("Mend", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var mu = mb7.Allies.First(a => a.Def.Id == "moonshade"); var o7 = mb7.Allies.First(a => a != mu); float sh0 = o7.Shield; o7.Hp = o7.MaxHp * .5f;
                mend7.Invoke(mb7, new object[] { o7, 100f, false, mu });
                Check(o7.Shield - sh0 > 29f * o7.HealMul && o7.Shield - sh0 < 31f * o7.HealMul, $"뮤리: healing also shields 30% (got {o7.Shield - sh0:0.0})");
            }
            // 4차: 이야기 합류 동료. 새로 하면 그 스테이지를 깰 때 합류, 이미 지나간 옛 저장은 불러올 때 따라잡음
            {
                var ns2 = Save.NewStory(); for (int k = 0; k <= 11; k++) ns2.FirstClear(k);
                Check(ns2.Joined.Contains("salamander") && !ns2.Joined.Contains("snowpriest"), "살반 joins after 2-6 (stage 11), 에이라 not yet");
                var old = Save.NewStory(); for (int k = 0; k < 130; k++) old.FirstClear(k);
                foreach (var id in new[] { "salamander", "snowpriest", "lantern", "courier", "cartographer" }) old.Joined.Remove(id);   // 옛 저장 흉내: 그때는 없던 동료
                foreach (var pm in old.PartyMembers) pm.GainXp(Enumerable.Range(1, 19).Sum(Companion.XpToNext));   // 파티는 Lv 20쯤
                var caught = old.CatchUpJoins();
                Check(caught.SequenceEqual(new[] { "salamander", "snowpriest", "lantern", "courier", "cartographer" }) && old.Roster.First(c => c.Def.Id == "cartographer").Level >= 15 && old.CatchUpJoins().Count == 0, $"an old save past the join stages catches up the new story companions once (got {string.Join(",", caught)})");
                var early = Save.NewStory(); for (int k = 0; k < 20; k++) early.FirstClear(k); early.Joined.Remove("salamander");
                Check(early.CatchUpJoins().SequenceEqual(new[] { "salamander" }) && !early.Joined.Contains("snowpriest"), "catch-up only brings companions whose join stage is already behind");
                var c4 = new[] { Shard.Fire, Shard.Frost, Shard.Shadow, Shard.Storm, Shard.Void }.Select(sh => Data.Companions.Count(u => u.Shard == sh)).ToList();
                Check(c4.All(n => n >= 3), $"every shard has three companions so its third step can turn on ({string.Join(",", c4)})");
            }
            // 새 동료 고유 특성
            {
                var ms = new Save(); int bi = ms.Roster.FindIndex(c => c.Def.Id == "baker"); ms.Joined.Add("baker");
                Check(ms.PlaceAt(bi, ms.Cell[0]) && ms.PlaceAt(bi, 11), "baker takes a party place, then moves between two companions");
                ms.Roster[bi].Skills.Remove("t_baker"); var plain = new Battle(ms, 1, 0).Allies.ToDictionary(a => a.RosterIndex, a => a.MaxHp); ms.Roster[bi].Skills.Add("t_baker");   // 특성만 뺀 같은 편성
                var mb = new Battle(ms, 1, 0); var bk = mb.Allies.First(a => a.Def.Id == "baker");
                var near = mb.Allies.Where(a => a != bk && Math.Abs(a.HomeX - bk.HomeX) <= 1 && Math.Abs(a.HomeY - bk.HomeY) <= 1).ToList();
                var far = mb.Allies.Where(a => a != bk && !near.Contains(a)).ToList();
                Check(near.Count > 0 && near.All(a => Math.Abs(a.MaxHp - plain[a.RosterIndex] * 1.08f) < .5f) && far.All(a => !plain.ContainsKey(a.RosterIndex) || Math.Abs(a.MaxHp - plain[a.RosterIndex]) < .5f), $"모모: neighbours in 3x3 get +8% max hp, others not ({string.Join(" ", mb.Allies.Select(a => $"{a.Def.Id}@{a.HomeX},{a.HomeY}:{a.MaxHp:0}/{(plain.TryGetValue(a.RosterIndex, out var ph) ? ph : 0):0}"))})");
                var tb2 = new Battle(new Save(), 1, -1, ("시험", 10, new[] { new[] { "slime", "slime", "slime", "slime" } }, 0));
                var cast = typeof(Battle).GetMethod("Cast", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                foreach (var id in new[] { "skel", "baker", "fox", "breeze", "pickpocket", "petal", "nurse", "porter", "orchard", "squirrel", "astro", "spring", "butler", "salamander", "snowpriest", "lantern", "courier", "cartographer", "dew", "armor", "mossrock", "acrobat", "hedgehog", "moonhunter", "librarian", "candy", "firework", "badger", "glacier", "chime", "nebula", "flamedancer", "moonshade" })
                {
                    var d2 = Data.Companions.First(u => u.Id == id); var f2 = tb2.Allies[0]; var keep = f2.Def; f2.Def = d2;
                    bool ok = true;
                    for (int ch = 1; ch <= 3; ch++) try { cast.Invoke(tb2, new object[] { f2, d2.Ultimate, 1f, "ult", ch }); } catch { ok = false; }
                    f2.Def = keep; Check(ok, $"{id}: signature ultimate runs at 1, 2 and 3 chains");
                }
            }
            var ts = new Save(); var tb = new Battle(ts, 1, -1, ("시험", 10, new[] { new[] { "slime", "slime", "slime" } }, 0));
            var guardF = tb.Allies.First(a => a.Def.Id == "guard");
            Check(guardF.Has("guard"), "the guard fights with his overtime trait");
            typeof(Battle).GetMethod("Cast", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(tb, new object[] { guardF, guardF.Def.Ultimate, 3f, "ult", 1 });
            Check(guardF.TauntLeft > 0 && tb.Enemies.All(e => tb.GetType().GetMethod("AimAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(tb, new object[] { e }) == guardF), "the guard's wall taunts every enemy");
            var w = new Battle(new Save(), 1, 0); var melee = w.Allies.Where(a => !a.Def.Ranged).ToList();
            for (int t = 0; t < 80; t++) w.Tick();
            Check(melee.Any(a => a.Y < a.HomeY), "melee companions walk toward the enemy");
            Check(w.Allies.Concat(w.Enemies).Where(u => u.Alive).Select(u => (u.X, u.Y)).Distinct().Count() == w.Allies.Concat(w.Enemies).Count(u => u.Alive), "two fighters never share a cell");
            Check(w.Allies.Where(a => a.Def.Ranged && a.Alive && a.Aim != null && a.Aim.Alive).All(a => Battle.Dist(a, a.Aim) <= a.Range + 2), "ranged companions stay near their range");
        }

        /// <summary>연결 보너스(2026-12-18): 배운 기술을 3연결 궁극기로 쓰면 퍼짐은 적 모두, 위력은 한 명을 더 세게, 특수 효과는 효과가 붙음. 광역기도 손해가 아님.</summary>
        static void ChainStyles()
        {
            var cast = typeof(Battle).GetMethod("Cast", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            (int hit, float total, bool stunned) Try(string hero, string skill, int chain)
            {
                var b = new Battle(new Save(), 1, -1, ("시험", 30, new[] { new[] { "slime", "slime", "slime", "slime", "slime" } }, 0));
                var f = b.Allies[0]; f.Def = Data.Companions.First(u => u.Id == hero);
                foreach (var e in b.Enemies) { e.MaxHp = e.Hp = 1e7f; e.Def_ = 0; }
                cast.Invoke(b, new object[] { f, Data.Skills[skill], Data.ChainMul(f.Def.Ultimate.Chain)[chain] * Data.ActiveAsUlt, "ult", chain });
                var hurt = b.Enemies.Where(e => e.Hp < e.MaxHp).ToList();
                return (hurt.Count, hurt.Sum(e => e.MaxHp - e.Hp), b.Enemies.Any(e => e.StunLeft > 0));
            }
            Check(Data.StyleOf("mage").style == ChainStyle.Spread && Data.StyleOf("imp").style == ChainStyle.Power && Data.StyleOf("elder").style == ChainStyle.Effect, "chain styles: Lumi spreads, Pim hits harder, Elesia adds an effect");
            Check(Data.Companions.All(c => Data.StyleOf(c.Id).style != ChainStyle.Effect || Data.StyleOf(c.Id).fx != StyleFx.None), "every effect-style hero has an effect");
            var sp = Try("mage", "bolt", 3); var pw = Try("imp", "stab", 3); var pw1 = Try("imp", "stab", 1);
            Check(sp.hit == 5, $"spread: a one-target skill at 3 chains hits every enemy ({sp.hit})");
            Check(pw.hit == 1 && pw.total > pw1.total * Data.ChainMul(ChainKind.Big)[3] * 1.5f, $"power: still one target, much harder ({pw.total:0} vs 1 chain {pw1.total:0})");
            var cl = Try("mage", "storm", 3); var bo = Try("mage", "bolt", 3);
            Check(cl.total >= bo.total * .75f, $"spread: the all-enemy skill is no longer far behind the one-target skill at 3 chains ({cl.total:0} vs {bo.total:0})");
            var cb = Try("mage", "chainbolt", 3);
            Check(cb.total >= bo.total * .7f, $"spread: chain lightning keeps its power while bouncing ({cb.total:0} vs {bo.total:0})");
            var wide = new[] { "porter", "veteran", "mossrock", "acrobat", "squirrel", "firework", "skel", "candy", "nebula", "bard" };
            Check(wide.All(id => new Companion(Data.Companions.First(u => u.Id == id)).Skills.Any(k => Data.Skills[k].Effect is Effect.Cleave or Effect.Row or Effect.Column or Effect.Splash or Effect.Chain)), "ten heroes (every job) start with an area skill at Lv 1");
            const string key = "demonking.save.v1"; string keep = PlayerPrefs.GetString(key, null);
            PlayerPrefs.SetString(key, "{\"ver\":3,\"stage\":40,\"joined\":[\"guard\",\"mage\",\"sprite\",\"dwarf\",\"imp\",\"squirrel\"],\"party\":[0,3,5,1,4],\"mates\":[{\"id\":\"squirrel\",\"level\":5,\"skills\":[\"aim\",\"t_squirrel\"]}]}");
            var os = new Save(); DemonKing.View.Persist.Load(os, new HashSet<string>());
            var sq = os.Roster.First(c => c.Def.Id == "squirrel");
            Check(sq.Skills.Contains("volley") && sq.Skills.Contains("aim"), $"an old save gets the moved Lv 1 area skill and keeps the old one ({string.Join(",", sq.Skills)})");
            if (keep != null) PlayerPrefs.SetString(key, keep); else PlayerPrefs.DeleteKey(key);
            var bl = Try("mage", "blast", 3); var bl1 = Try("mage", "blast", 2);
            Check(bl.hit >= bl1.hit, $"spread: the 3x3 grows at 3 chains ({bl1.hit} -> {bl.hit})");
            var fx = Try("bear", "smash", 3); var fx1 = Try("bear", "smash", 2);
            Check(fx.stunned && !fx1.stunned, "effect: Ur's 3rd chain stuns even with a plain hit (Quick hero: at 3 chains only)");
        }

        static void Economy()
        {
            var s = Save.NewStory(); s.Stage = 3; s.IdleSince = 0;
            var p1 = s.IdlePending(3600); var p2 = s.IdlePending(100 * 3600);
            Check(p1.gold > 0 && p2.secs == Save.IdleCap && p2.gold == (long)(s.IdleRate.gold * 12), "idle treasury fills for at most 12 hours");
            int lv = s.Roster[0].Level; var got = s.ClaimIdle(5 * 3600);
            Check(s.Gold == got.gold && s.Roster[0].Level > lv && s.IdlePending(5 * 3600).gold == 0, "claiming pays gold, levels companions, empties the treasury");
            // pity: ten pulls always meet someone new while anyone is left
            var rng = new System.Random(1); s.Gems = 100000;
            bool ok = true;
            for (int round = 0; round < 6 && s.NewChance > 0; round++)
            {
                int before = s.Joined.Count;
                for (int i = 0; i < Save.PityAt; i++) s.Recruit(rng);
                ok &= s.Joined.Count > before;
            }
            Check(ok, "every ten pulls bring at least one new companion");
            var dup = s.Roster.First(c => s.Joined.Contains(c.Def.Id)); dup.Memory = 10; int st = dup.Star;
            Check(dup.StarUp() && dup.Star == st + 1 && dup.Memory == 0, "ten memory pieces raise a star");
            float a = new Companion(Data.Companions[0]).Scale; var b2 = new Companion(Data.Companions[0]) { Star = 2 };
            Check(b2.Scale > a * 1.14f, "a star makes a companion about 15% stronger");
        }

        static void Gear()
        {
            var s = Save.NewStory(); var guard = s.Roster.First(c => c.Def.Id == "guard");
            float Power() { var f = new Battle(s, 1, 0).Allies.First(a => a.Def.Id == "guard"); return f.Atk + f.MaxHp + f.Shield; }
            float before = Power();
            s.AddShards(guard, 500);
            Check(!s.GearOpen && !s.Forge(guard, GearSlot.Weapon), "own gear is locked before chapter 3");
            s.Stage = Data.GearStage;
            Check(!s.Forge(guard, GearSlot.Charm), "the charm needs the weapon first");
            Check(s.Forge(guard, GearSlot.Weapon) && s.Forge(guard, GearSlot.Charm) && guard.GearRank[0] == 1 && guard.GearRank[1] == 1 && s.ShardsOf(guard) == 500 - Data.WeaponShards - Data.CharmShards, "shards make the weapon, then the charm");
            Check(Power() > before, "own gear makes its owner stronger (the guard's flask gives a shield)");
            Check(s.Forge(guard, GearSlot.Weapon) && guard.GearRank[0] == 2 && s.ShardsOf(guard) == 500 - 100 - 20, "more shards raise the star");
            s.Gold = 0; Check(!s.Strengthen(guard, GearSlot.Weapon), "strengthening needs gold");
            s.Gold = 100000; Check(s.Strengthen(guard, GearSlot.Weapon) && guard.GearPlus[0] == 1, "gold strengthens it");
            var rng = new System.Random(2); s.Gems = 1000; var pull = s.GearPull(rng);
            Check(s.Gems == 1000 - Save.GearPullCost && s.Joined.Contains(pull.c.Def.Id) && pull.shards == Save.GearPullShards, "a gear pull gives shards to someone you have");
            long day = 20000; s.Gold = 100000; int pots = s.XpPotions;
            Check(s.Buy(day, 0) && !s.Buy(day, 0) && s.ShopSold(day, 0) && s.XpPotions == pots + 3, "a shop slot sells once a day");
            Check(s.DungeonLeft(day, 0) == 2 && s.DungeonLeft(day) == 6, "two runs a day in each cave"); s.UseDungeon(day, 0); s.UseDungeon(day, 0);
            Check(s.DungeonLeft(day, 0) == 0 && s.DungeonLeft(day, 1) == 2 && s.DungeonLeft(day + 1, 0) == 2, "runs come back the next day");
            var fresh = Save.NewStory(); fresh.Stage = 8;
            Check(!fresh.DungeonOpen(2) && fresh.DungeonLeft(day) == 4, "the gear cave opens with chapter 3");
            long g1 = s.Gold; s.DungeonReward(0, rng); Check(s.Gold > g1, "the gold cave pays gold");
            int p1 = s.XpPotions; s.DungeonReward(1, rng); Check(s.XpPotions > p1, "the training cave gives potions");
            int sh = s.GearShards.Values.Sum(); Check(s.DungeonReward(2, rng).Count(x => x.c != null) == 2 && s.GearShards.Values.Sum() > sh, "the gear cave gives shards to two of the party");
            var m = s.Roster.First(c => c.Def.Id == "mage"); int lv = m.Level; s.XpPotions = 1;
            Check(s.UsePotion(m) && m.Level > lv && s.XpPotions == 0 && !s.UsePotion(m), "a potion gives a companion xp");
        }

        static void Evolve()
        {
            var s = Save.NewStory(); var m = s.Roster.First(c => c.Def.Id == "mage");
            Check(!s.CanEvolve(m), "a new companion cannot evolve");
            m.GainXp(Enumerable.Range(1, Data.EvolveLevel - 1).Sum(Companion.XpToNext)); m.Star = Data.EvolveStar; s.Gold = Data.EvolveGold;
            float sc = m.Scale; string t = m.Title;
            Check(s.Evolve(m) && m.Evolved && m.Scale > sc * 1.29f && m.Title != t && s.Gold == 0, "evolving costs gold, changes the title, makes it stronger");
        }

        static void OneActive()
        {
            var s = Save.NewStory(); var m = s.Roster.First(c => c.Def.Id == "mage");
            m.GainXp(Enumerable.Range(1, 9).Sum(Companion.XpToNext));   // Lv 10: 마력탄 + 마력 폭풍 (액티브 둘)
            Fighter F() => new Battle(s, 1, 0).Allies.First(a => a.Def.Id == "mage");
            Check(F().Actives.Count == 0 && F().UltSkill == Data.Skills["bolt"], "actives don't fire on their own; the ultimate starts as the first active");
            m.Choose("storm");
            var b = new Battle(s, 1, 0); var me = b.Allies.First(a => a.Def.Id == "mage");
            b.Bar.Clear(); b.Bar.Add(new Block(me.Slot)); b.UseBlock(0);
            Check(b.Events.Any(e => e.Kind == "ult" && e.Text == "마력 폭풍"), "a learned active chosen as the ultimate is what the block casts");
            m.Choose(m.Def.Ultimate.Id); Check(!m.SignatureUlt, "the signature ultimate is locked without the weapon");
            s.Stage = Data.GearStage; s.AddShards(m, Data.WeaponShards); s.Forge(m, GearSlot.Weapon);
            Check(m.SignatureUlt && !m.Skills.Contains(m.Def.Ultimate.Id), "making the weapon opens the signature ultimate (it takes no skill slot)");
            m.Choose("bolt"); Check(m.UltChoice.Id == "bolt", "an active can still be chosen after that");
            Check(F().Has("mage"), "passives stay on (the level-1 trait)");
        }

        static void Frost()
        {
            var s = Save.NewStory();
            for (int k = 0; k < Data.Stages.Length; k++) s.FirstClear(k);
            Check(Data.Stages.Length == 156 && Data.ChapterOf(135) == 7 && Data.ChapterOf(136) == 8 && Data.ChapterOf(155) == 8 && Data.ChapterOf(5) == 0 && Data.ChapterOf(6) == 1 && Data.ChapterOf(35) == 2 && Data.ChapterOf(36) == 3 && Data.ChapterOf(55) == 3 && Data.ChapterOf(75) == 4 && Data.ChapterOf(95) == 5 && Data.ChapterOf(115) == 6 && Data.Chapters.Length == 9, "tutorial chapter of 6, 15 stages in chapters 2-3, 20 from chapter 4");
            Check(s.Joined.Contains("bear") && s.Joined.Contains("elder") && s.Joined.Contains("veteran") && s.Joined.Contains("general") && s.Joined.Contains("angel") && s.Joined.Contains("sword") && s.KingShards == 5, "the bear, the elder, the veteran, the general, the angel and the sword join; all five shards come back");
            Check(Data.SummonOnly.All(id => Data.Recruitable.Contains(id) && !Story.JoinAfter.ContainsValue(id) && !Story.StartWith.Contains(id)) && !Data.SummonOnly.Any(id => s.Joined.Contains(id)) && Data.SummonOnly.Length >= 5, "summon-only companions never join through the story");
            Check(Data.Stages[55].name.Contains("(보스)") && Data.Stages[75].name.Contains("(보스)") && Data.SceneOf(40) == 5 && Data.SceneOf(60) == 6 && Data.SceneOf(80) == 7 && Data.SceneOf(100) == 8 && Data.Stages[95].name.Contains("(보스)") && Data.Stages[115].name.Contains("(보스)") && Data.Stages[135].name.Contains("(보스)") && Data.Stages[155].name.Contains("(보스)") && Data.SceneOf(120) == 9 && Data.SceneOf(140) == 10, "chapters 4-9 end in a boss and have their own scenes");
            Check(Story.Scenes.Keys.Where(k => k.Contains(":")).All(k => int.Parse(k.Substring(k.IndexOf(':') + 1)) < Data.Stages.Length) && Story.Scenes.Values.SelectMany(v => v).All(l => Story.Speaker.ContainsKey(l.who)), "every scene points at a real stage and a known speaker");
            Check(s.SealSlots == 1 && s.Seal == new Tag(Shard.Void) && s.Seal2 == null, "one seal only, the newest shard after recovering it");
            s.SetSeal(new Tag(Race.Demon)); Check(s.Seal == new Tag(Shard.Void), "a seal can't take a race or job");
            s.SetSeal(new Tag(Shard.Fire)); Check(s.Seal == new Tag(Shard.Fire), "a seal can go back to an older shard");
            var s1 = Save.NewStory(); for (int k = 0; k <= 5; k++) s1.FirstClear(k);
            s1.SetSeal(new Tag(Shard.Frost)); Check(s1.Seal == new Tag(Shard.Fire) && s1.Recovered.Count() == 1, "with only the fire shard, only the fire seal");
            var syn = Synergies.Of(new[] { Data.Companions.First(c => c.Id == "guard"), Data.Companions.First(c => c.Id == "imp") }, null);
            Check(syn.Truce, "a human and a demon together make the truce");
            var b = new Battle(s, 3, 35); float g0 = b.KingGauge; b.KingGauge = Data.KingCharge; b.UseKing();
            Check(b.Enemies.Any(e => e.StunLeft > 0), "with the frost shard the king's blow freezes the strongest foe");
        }

        static void Tiers()
        {
            var g = Data.Companions.First(c => c.Id == "guard"); var d = Data.Companions.First(c => c.Id == "dwarf"); var m = Data.Companions.First(c => c.Id == "mage");
            var two = Synergies.Of(new[] { g, d }, null); var three = Synergies.Of(new[] { g, d, m }, null);
            Check(two.Tier(3) == 1 && three.Tier(3) == 2 && three.Val(3) > two.Val(3), "three humans are a stronger 인간 than two");
            var five = Synergies.Of(new[] { g, d, m, Data.Companions.First(c => c.Id == "captain") }, new Tag(Race.Human));
            Check(five.Tier(3) == Synergies.MaxTier, "four humans and a human seal reach the top tier");
        }

        static void King()
        {
            var b = new Battle(new Save(), 2, 5);
            Check(!b.UseKing(), "king can't fire before charging");
            for (int i = 0; i < (int)((Data.KingCharge - Data.KingStart) / Battle.Step) + 2; i++) b.Tick();
            Check(b.Result != 0 || b.KingReady, "king ready after 20 s");
            if (b.Result == 0) { Check(b.UseKing() && b.KingGauge == 0, "king fires and resets"); }
            Check(b.Allies.Count == 5, "party is five; the king is not in it");
        }

        // ------------------------------------------------------------------ bots
        [MenuItem("DemonKing/Sweep")]
        public static void Sweep()
            {
            Mates();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>폐허 마왕성: 5장을 깨면 열리고, 시설이 보상·강화·경험치·마왕의 일격을 바꿈.</summary>
        static void Castle()
        {
            var s = Save.NewStory(); s.Gold = 1000000; s.IdleSince = 0;
            Check(!s.CastleOpen && !s.Upgrade(0), "the castle is closed before chapter 5 is won");
            for (int k = 0; k < Data.CastleStage; k++) s.FirstClear(k);
            Check(s.CastleOpen, "winning chapter 5 opens the castle");
            var rate0 = s.IdleRate.gold; long cost0 = s.StrengthenCost(4);
            float King() { var b = new Battle(s, 1, 0); return b.KingGauge; }
            float k0 = King();
            for (int f = 0; f < 4; f++) Check(s.Upgrade(f) && s.Facility[f] == 1, $"{Data.FacilityNames[f]} goes up a level for gold");
            Check(s.IdleRate.gold > rate0 && s.IdleCapNow > Save.IdleCap, "the treasury pays more and holds longer");
            Check(s.StrengthenCost(4) < cost0, "the forge makes strengthening cheaper");
            Check(s.BenchXp(100) == 20 && s.Bench.Any(), "the training ground gives the bench some xp");
            Check(King() > k0, "the throne starts the king's strike fuller");
            for (int i = 0; i < 10; i++) s.Upgrade(0);
            Check(s.Facility[0] == Data.FacilityMax, "facilities stop at level 5");
        }

        /// <summary>동료 비교: 4장 일반·보스에서 한 칸만 바꿔 넣고 60판씩 (같은 레벨, 모두 무기).</summary>
        static void Mates()
        {
            foreach (int stage in new[] { 49, 55 })
                foreach (var d in Data.Companions)
                {
                    int wins = 0; float share = 0;
                    for (int seed = 0; seed < 60; seed++)
                    {
                        var s = Save.NewStory();
                        for (int k = 0; k < stage; k++) { foreach (var c in s.PartyMembers) c.GainXp(Data.Stages[k].xp * 3); s.FirstClear(k); }   // 스펙 봇과 같은 경험치
                        int lv = s.PartyMembers.First().Level;
                        foreach (var c in s.Roster) { s.Joined.Add(c.Def.Id); if (c.Level < lv) c.GainXp(Enumerable.Range(c.Level, lv - c.Level).Sum(Companion.XpToNext)); while (c.Pending.Count > 0) c.Resolve(-1); s.AddShards(c, Data.WeaponShards); s.Forge(c, GearSlot.Weapon); }
                        int R(string id) => s.Roster.FindIndex(c => c.Def.Id == id);
                        var team = d.Ranged ? new[] { "guard", "dwarf", "mage", "sprite", d.Id } : new[] { "guard", d.Id, "mage", "sprite", "imp" };
                        if (team.Distinct().Count() < 5) team = d.Ranged ? new[] { "guard", "dwarf", "mage", "sprite", "imp" } : new[] { "guard", "dwarf", "mage", "sprite", "imp" };
                        for (int k = 0; k < 5; k++) s.Party[k] = R(team[k]);
                        var b = new Battle(s, seed + 300, stage);
                        while (b.Result == 0) { Play(b, "hand"); b.Tick(); }
                        if (b.Result == 1) wins++;
                        float all = b.Dealt.Values.Sum(); if (all > 0 && b.Dealt.TryGetValue(d.Id, out var x)) share += x / all;
                    }
                    Debug.Log($"MATE stage {stage + 1} {d.Id,-8} win {wins * 100 / 60}%  share {share * 100 / 60:0}%");
                }
        }

        public static void Probe()
        {
            var s = Save.NewStory(); int stage = int.TryParse(System.Environment.GetEnvironmentVariable("PROBE_STAGE"), out var ps) ? ps : 19; string mode = System.Environment.GetEnvironmentVariable("PROBE_MODE") ?? "hand";
            for (int k = 0; k < stage; k++) { foreach (var c in s.PartyMembers) c.GainXp(Data.Stages[k].xp * 3); s.FirstClear(k); }   // 스펙 봇과 같은 경험치
            while (s.Roster.Any(c => c.Pending.Count > 0)) foreach (var c in s.Roster) c.Resolve(-1);
            int armed = stage >= 36 ? 5 : stage >= Data.GearStage + 9 ? 3 : stage >= Data.GearStage + 4 ? 1 : 0;   // 봇과 같은 장비
            foreach (var c in s.PartyMembers.Take(armed)) { s.AddShards(c, Data.WeaponShards); s.Forge(c, GearSlot.Weapon); }
            foreach (var c in s.PartyMembers.Take(stage >= 76 ? 5 : stage >= 56 ? 3 : 0)) { s.AddShards(c, Data.CharmShards); s.Forge(c, GearSlot.Charm); }
            if (stage >= 96) foreach (var c in s.PartyMembers) { s.AddShards(c, 20); s.Forge(c, GearSlot.Weapon); }
            var b = new Battle(s, 100, stage);
            Debug.Log("PROBE " + Data.Stages[stage].name + " waves " + string.Join(" | ", Data.Stages[stage].waves.Select(w => string.Join(",", w))));
            for (int t = 0; b.Result == 0; t++)
            {
                Play(b, mode); b.Tick();
                if (t % 80 == 0) Debug.Log($"PROBE t={b.Time:0.0} w{b.Wave} " + string.Join("  ", b.Allies.Concat(b.Enemies).Select(u => $"{u.Def.Id}({u.X},{u.Y}) {u.Hp:0}/{u.MaxHp:0}{(u.Aim != null ? "->" + u.Aim.Def.Id : "")}")));
            }
            Debug.Log("PROBE result " + b.Result + " t " + b.Time);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>업데이트 전 저장(판 칸·시설·굴 기록 없음)도 열리고, 그 저장으로 전투가 돌아가야 함.</summary>
        static void OldSave()
        {
            const string key = "demonking.save.v1";
            string keep = PlayerPrefs.GetString(key, null);
            PlayerPrefs.SetString(key, "{\"ver\":3,\"stage\":40,\"shards\":2,\"gold\":1234,\"gems\":500,\"joined\":[\"guard\",\"mage\",\"sprite\",\"dwarf\",\"imp\",\"bear\"],\"seen\":[\"intro\",\"tut:done\"],\"party\":[0,3,5,1,4],\"mates\":[{\"id\":\"guard\",\"level\":30,\"skills\":[\"bash\",\"guard\",\"cover\"],\"weaponRank\":1},{\"id\":\"mage\",\"level\":31,\"chosen\":\"u_mage\",\"skills\":[\"bolt\",\"focus\"]}],\"dungeonDay\":5,\"shopDay\":5}");
            var s = new Save(); var seen = new HashSet<string>();
            bool ok = DemonKing.View.Persist.Load(s, seen);
            Check(ok && s.Stage == 40 && s.Gold == 1234 && s.Roster.First(c => c.Def.Id == "guard").Level == 30, "an old save opens with its stage, gold and levels");
            Check(s.Seal == new Tag(Shard.Frost) && s.Seal2 == null, "an old save gets one seal, the newest shard it has");
            Check(s.Roster.First(c => c.Def.Id == "guard").Skills.Contains("t_guard") && !s.Roster.First(c => c.Def.Id == "guard").Skills.Contains("guard"), "an old save swaps the old level-1 passive for the hero's own trait");
            Check(s.Party.Where(r => r >= 0).Select((r, k) => s.Cell[s.Party.IndexOf(r)]).Distinct().Count() == s.PartyCount, "an old save gets one board cell per companion");
            bool ran = true;
            try { var b = new Battle(s, 1, s.Stage); for (int t = 0; t < 400 && b.Result == 0; t++) { if (b.Bar.Count > 0) b.UseBlock(0); b.Tick(); } } catch (System.Exception e) { ran = false; Debug.LogError(e); }
            Check(ran, "a battle runs with an old save");
            Check(s.Tower == 0, "an old save starts the tower at floor 1");
            if (keep != null) PlayerPrefs.SetString(key, keep); else PlayerPrefs.DeleteKey(key);
        }

        /// <summary>벽 맞추기: WALL_HP·WALL_ATK·GRIND·STAGES·SEEDS 환경 변수로 빠르게. story = 처음 한 번씩만, grind = 스테이지마다 GRIND번 더 깬 경험치.</summary>
        public static void Wall()
        {
            float F(string k, float d) => float.TryParse(System.Environment.GetEnvironmentVariable(k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
            Data.WallHp = F("WALL_HP", Data.WallHp); Data.AllyAtk = F("ALLY_ATK", Data.AllyAtk); Data.AllyHp = F("ALLY_HP", Data.AllyHp); Data.EarlyBossHp = F("EARLY_BOSS", Data.EarlyBossHp); Data.LateBossHp = F("LATE_BOSS", Data.LateBossHp); Data.DiveAtk = F("DIVE_ATK", Data.DiveAtk); Data.BacklineAtk = F("BACK_ATK", Data.BacklineAtk); Data.EliteHp = F("ELITE_HP", Data.EliteHp); Data.GuardCut = F("GUARD", Data.GuardCut); Data.WallAtk = F("WALL_ATK", Data.WallAtk);
            Battle.FreeMove = System.Environment.GetEnvironmentVariable("GRID") == null;   // 자유 이동이 기본, GRID=1이면 예전 칸 규칙
            Battle.FreeEnemyHp = F("FREE_HP", Battle.FreeEnemyHp); Battle.FreeEnemyAtk = F("FREE_ATK", Battle.FreeEnemyAtk);
            float[] L(string k, float[] d) { var v = System.Environment.GetEnvironmentVariable(k); return v == null ? d : v.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); }
            Battle.FreeChHp = L("FREE_CH_HP", Battle.FreeChHp); Battle.FreeChAtk = L("FREE_CH_ATK", Battle.FreeChAtk); Battle.FreeBossHp = L("FREE_BOSS", Battle.FreeBossHp); Battle.FreeBossAtk = L("FREE_BOSS_ATK", Battle.FreeBossAtk); Data.Big3 = F("BIG3", Data.Big3); Data.StylePowerBig = F("POW_BIG", Data.StylePowerBig);
            var stages = (System.Environment.GetEnvironmentVariable("STAGES") ?? "0,1,2,3,4,5,6,10,15,20").Split(',').Select(int.Parse).ToArray();
            int seeds = (int)F("SEEDS", 30);
            foreach (var grind in System.Environment.GetEnvironmentVariable("SPEC_ONLY") != null ? new[] { F("GRIND", 2) } : new[] { 0f, F("GRIND", 2) })
                foreach (var mode in BotModes)
                    foreach (int stage in stages) BotLine(mode, stage, seeds, grind);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static string[] BotModes = { "auto", "hand" };
        static int[] BotStages = { 0, 1, 2, 3, 4, 5, 6, 10, 15, 19, 20, 21, 25, 30, 34, 35, 36, 44, 49, 55, 56, 64, 69, 75, 76, 84, 89, 95, 96, 104, 109, 115, 116, 124, 129, 135, 136, 144, 149, 155 };   // 1장 전부, 2~5장은 처음·강적·보스와 몇 곳
        static void Bots()
        {
            foreach (var grind in new[] { 0f, Grind })
                foreach (var mode in BotModes)
                    foreach (int stage in BotStages) BotLine(mode, stage, 60, grind);
        }
        public const float Grind = 2;   // 스펙을 올린 사람: 스테이지마다 두 번 더 깬 만큼의 경험치

        /// <summary>PLACE=best: 생각하는 사람처럼 스테이지마다 배치를 골라 봄 (기본·기사 보호·열마다 한 명·무작위 중 가장 잘 이기는 것).</summary>
        static readonly string[] Plans = { "default", "guard", "spread", "random" };
        static void BotLine(string mode, int stage, int seeds, float grind)
        {
            var place = System.Environment.GetEnvironmentVariable("PLACE") ?? (grind > 0 ? "best" : "default");   // 스펙을 올린 사람은 배치도 고민함
            if (place != "best") { BotRun(mode, stage, seeds, grind, place, true); return; }
            var best = Plans.OrderByDescending(p => BotRun(mode, stage, seeds, grind, p, false)).First();
            BotRun(mode, stage, seeds, grind, best, true);
        }

        static int BotRun(string mode, int stage, int seeds, float grind, string place, bool log)
        {
            int wins = 0; float time = 0; int lost = 0; var dealt = new Dictionary<string, float>();
            for (int seed = 0; seed < seeds; seed++)
            {
                var s = SpecSave(stage, grind);
                Arrange(s, seed, place);
                var b = new Battle(s, seed + 100, stage);
                while (b.Result == 0) { Play(b, mode); b.Tick(); }
                if (b.Result == 1) wins++;
                time += b.Time; lost += b.Allies.Count(a => !a.Alive);
                foreach (var kv in b.Dealt) { dealt.TryGetValue(kv.Key, out var x); dealt[kv.Key] = x + kv.Value; }
            }
            string tag = grind > 0 ? mode + "+" : mode;
            if (!log) return wins;
            Debug.Log($"BOT {tag,-5} stage {stage + 1}: win {wins * 100 / seeds}% [{place}]  avg {time / seeds:0.0}s  fallen {lost / (float)seeds:0.00}  share " + string.Join(" ", dealt.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value * 100 / Math.Max(1, dealt.Values.Sum()):0}%")));
            return wins;
        }

        /// <summary>이야기대로 stage까지 깬 저장 (grind면 경험치를 더 벌고 장비도 갖춤).</summary>
        static Save SpecSave(int stage, float grind)
        {
            {
                var s = Save.NewStory();
                for (int k = 0; k < stage; k++)   // 이야기대로 앞 스테이지를 깬 상태 (grind면 경험치를 더)
                {
                    foreach (var c in s.PartyMembers) c.GainXp((int)(Data.Stages[k].xp * (1 + grind)));
                    s.FirstClear(k);
                }
                while (s.Roster.Any(c => c.Pending.Count > 0)) foreach (var c in s.Roster) c.Resolve(-1);
                // 3장부터 전용 무기: 장비 굴·소환·상점으로 3장 5번째쯤 한 명, 10번째쯤 세 명 (무기를 만들면 고유 궁극기)
                // 스펙을 올린 사람만 장비를 갖춤 (story = 이야기대로 깨기만, 장비 없음)
                int armed = grind <= 0 ? 0 : stage >= 36 ? 5 : stage >= Data.GearStage + 9 ? 3 : stage >= Data.GearStage + 4 ? 1 : 0;   // 4장부터 파티 모두 무기
                foreach (var c in s.PartyMembers.Take(armed)) { s.AddShards(c, Data.WeaponShards); s.Forge(c, GearSlot.Weapon); }
                foreach (var c in s.PartyMembers.Take(grind <= 0 ? 0 : stage >= 76 ? 5 : stage >= 56 ? 3 : 0)) { s.AddShards(c, Data.CharmShards); s.Forge(c, GearSlot.Charm); }   // 5장: 장신구 셋, 6장부터 모두
                if (grind > 0 && stage >= 96) foreach (var c in s.PartyMembers) { s.AddShards(c, 20); s.Forge(c, GearSlot.Weapon); }   // 7장: 무기 별 하나 더
                return s;
            }
        }

        /// <summary>무한 탑 규칙: 층 모양, 보스·강적 층, 처음 깬 층만 보상, 싸움이 돌아감.</summary>
        static void Tower()
        {
            var f4 = Data.TowerFloor(4); var f9 = Data.TowerFloor(9); var f0 = Data.TowerFloor(0);
            Check(f4.name.Contains("(강적)") && f9.name.Contains("(보스)") && !f0.name.Contains("("), "tower: floor 5 is an elite, floor 10 a boss");
            Check(Enumerable.Range(0, 10).Count(f => Data.TowerFloor(f).waves[0].Any(id => id.Contains("@"))) >= 5, "tower: most floors fix where the enemies stand");
            Check(Data.TowerFloor(20).level > Data.TowerFloor(10).level && Data.TowerFloor(500).level > 0, "tower: floors get stronger without end");
            var s = SpecSave(Data.TowerStage, 2);
            Check(s.TowerOpen && !SpecSave(Data.TowerStage - 1, 2).TowerOpen, "tower opens once chapter 3 is cleared");
            long g = s.Gold; int gems = s.Gems; var rng = new System.Random(1);
            var got = s.TowerClear(0, rng);
            Check(s.Tower == 1 && s.Gold > g && s.Gems > gems && got.Count >= 2, "tower: the first win of a floor pays and climbs one");
            g = s.Gold; Check(s.TowerClear(0, rng).Count == 0 && s.Gold == g && s.Tower == 1, "tower: winning a floor again pays nothing");
            for (int f = 1; f < 9; f++) s.TowerClear(f, rng);
            int mem = s.PartyMembers.Sum(c => c.Memory); s.TowerClear(9, rng);
            Check(s.PartyMembers.Sum(c => c.Memory) == mem + 10, "tower: floor 10 gives memory pieces");
            bool ran = true;
            try { var b = new Battle(s, 1, -1, Data.TowerFloor(9)); for (int t = 0; t < 4000 && b.Result == 0; t++) { if (b.Bar.Count > 0) b.UseBlock(0); b.Tick(); } } catch (System.Exception e) { ran = false; Debug.LogError(e); }
            Check(ran, "tower: a boss floor battle runs");
        }

        /// <summary>탑 봇: 이야기 어디쯤(스펙 봇)에서 몇 층까지 오르나. 층마다 배치 둘(기본·기사 보호) 중 나은 것, 직접 하기로 50% 넘게 이기는 가장 높은 층.
        /// TOWER_AT(스테이지들), TOWER_SEEDS, TOWER_GRIND로 바꿈. 이야기 끝(156) 뒤는 GRIND를 늘려 '며칠 더 키운' 것으로 봄.</summary>
        public static void TowerWall()
        {
            float F(string k, float d) => float.TryParse(System.Environment.GetEnvironmentVariable(k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
            Data.TowerLv0 = F("TOWER_LV0", Data.TowerLv0); Data.TowerPer = F("TOWER_PER", Data.TowerPer);
            TowerBots(null, 10);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        static void TowerBots(string stages, int seeds)
        {
            var at = (System.Environment.GetEnvironmentVariable("TOWER_AT") ?? stages ?? "36,56,76,96,116,136,156").Split(',').Select(int.Parse).ToArray();
            if (int.TryParse(System.Environment.GetEnvironmentVariable("TOWER_SEEDS"), out var sd)) seeds = sd;
            float extra = float.TryParse(System.Environment.GetEnvironmentVariable("TOWER_GRIND"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var eg) ? eg : 0;
            foreach (int stage in at)
                foreach (var mode in BotModes)
                {
                    int top = 0; var line = new List<string>();
                    for (int f = 0; f < 400; f += 2)
                    {
                        int best = 0;
                        foreach (var place in new[] { "default", "guard" })
                        {
                            int w = 0;
                            for (int seed = 0; seed < seeds; seed++)
                            {
                                var s = SpecSave(stage, Grind + extra); Arrange(s, seed, place);
                                var b = new Battle(s, seed + 100, -1, Data.TowerFloor(f));
                                while (b.Result == 0) { Play(b, mode); b.Tick(); }
                                if (b.Result == 1) w++;
                            }
                            best = Math.Max(best, w);
                        }
                        if (f % 10 == 0 || best * 2 <= seeds) line.Add($"{f + 1}:{best * 100 / seeds}");
                        if (best * 2 <= seeds) break;
                        top = f + 1;
                    }
                    Debug.Log($"TOWER {mode + "+",-5} story {stage + 1}{(extra > 0 ? $" grind+{extra}" : "")}: reaches ~{top}F  [{string.Join(" ", line)}]");
                }
        }

        /// <summary>배치 시험 (PLACE 환경 변수): default = 기본 칸, random = 15칸 중 아무 데나, flip = 근접은 뒷줄·원거리는 앞줄, line = 다섯 모두 앞줄.</summary>
        static void Arrange(Save s, int seed, string place)
        {
            if (place == "default") return;
            var r = new System.Random(seed * 7 + 3); var used = new HashSet<int>();
            for (int k = 0; k < Save.Slots; k++)
            {
                if (s.Party[k] < 0) continue;
                bool ranged = s.Roster[s.Party[k]].Def.Ranged; int cell;
                if (place == "random") { do cell = r.Next(Save.Cells); while (used.Contains(cell)); }
                else if (place == "guard") { var kn = s.Roster[s.Party[k]].Def.Job == Job.Knight; cell = (kn ? new[] { 1, 3, 2, 0, 4 } : ranged ? new[] { 11, 13, 6, 8, 12 } : new[] { 2, 0, 4, 7, 5 }).Concat(Enumerable.Range(0, 15)).First(c => !used.Contains(c)); }
                else if (place == "spread")   // 열마다 한 명: 근접은 앞줄, 원거리는 뒷줄 (줄·열 공격에 한 명씩만)
                {
                    var cols = new[] { 2, 0, 4, 1, 3 }.Where(x => !used.Any(u => u % 5 == x)).ToList();
                    cell = cols.Count > 0 ? (ranged ? 10 : 0) + cols[0] : Enumerable.Range(0, 15).First(c => !used.Contains(c));
                }
                else if (place == "line") cell = new[] { 0, 1, 2, 3, 4 }.First(c => !used.Contains(c));
                else cell = (ranged ? new[] { 1, 3, 2, 0, 4, 6, 8, 7, 5, 9 } : new[] { 11, 13, 12, 10, 14, 6, 8, 7, 5, 9 }).First(c => !used.Contains(c));
                used.Add(cell); s.Cell[k] = cell;
            }
        }

        /// <summary>auto = what the auto button does (always the oldest block, chain as it lies; the king when ready).
        /// smart = waits for 3-chains while the bar has room, uses the biggest group when full.</summary>
        static void Play(Battle b, string mode)
        {
            if (b.KingReady) b.UseKing();
            if (b.Bar.Count == 0) return;
            if (mode == "auto") { b.UseBlock(0, true); return; }
            // 직접 하는 사람처럼: 캐릭터의 연결형에 맞춰 — 1연결형은 바로, 2연결형은 2개 모이면, 3연결형은 3개 모이면.
            // 동료가 위험하면 회복·방어막 블록부터, 줄이 6개 이상 차면 오래된 것부터
            var groups = b.Groups();
            ChainKind KindOf((int start, int len) g) { var o = b.Allies.FirstOrDefault(a => a.Slot == b.Bar[g.start].Owner); return o?.Def.Ultimate.Chain ?? ChainKind.Quick; }
            bool Alive((int start, int len) g) { var o = b.Allies.FirstOrDefault(a => a.Slot == b.Bar[g.start].Owner); return o != null && o.Alive; }
            if (mode != "noHeal" && b.Allies.Any(a => a.Alive && a.Hp < a.MaxHp * 0.5f))
            {
                var save = groups.Where(g => { var o = b.Allies.FirstOrDefault(a => a.Slot == b.Bar[g.start].Owner); return o != null && o.Alive && (o.Def.Ultimate.Effect == Effect.HealAll || o.Def.Ultimate.Effect == Effect.Heal || o.Def.Ultimate.Effect == Effect.Shield); })
                                 .OrderByDescending(g => g.len).FirstOrDefault();
                if (save.len > 0) { b.UseBlock(save.start); return; }
            }
            bool danger = mode == "hand" && b.Allies.Any(a => a.Alive && a.Hp < a.MaxHp * 0.6f);   // 위험하면 연결을 기다리지 않음
            foreach (var g in groups)
            {
                if (!Alive(g)) { b.UseBlock(g.start); return; }   // 쓰러진 동료 블록은 치움
                var k = KindOf(g);
                if (k == ChainKind.Quick || (k == ChainKind.Pair && (g.len >= 2 || mode == "noPair")) || g.len >= 3 || (mode == "noBig" && k == ChainKind.Big) || danger) { b.UseBlock(g.start); return; }
            }
            if (b.Bar.Count >= 6) b.UseBlock(0);
        }
    }
}
#endif
