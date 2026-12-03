using System;
using System.Collections.Generic;
using System.Linq;

namespace Ssuksuk.Idle
{
    [Serializable]
    public class OwnedHero
    {
        public string id;
        public int level = 1;
        public int star = 1;
        public int shards;
        public HeroDef Def => HeroDb.ById[id];
    }

    /// <summary>
    /// The player's lasting (permanent-realm) save: currencies, heroes, team, campaign stage, idle clock, resonance.
    /// Pure data plus the rules that change it; the UI only calls these and redraws. Times are UTC ticks.
    /// </summary>
    [Serializable]
    public class Account
    {
        public const int Version = 2;
        public int version = Version;
        public long gold = 600, heroExp = 300, stardust = 300;
        public int stage = 1;                      // the next stage to fight
        public long idleSince;                     // when the idle chest was last emptied
        public List<OwnedHero> heroes = new();
        public string[] team = new string[5];      // slots 0-1 front row, 2-4 back row; null or "" = empty
        public List<string> resonance = new();     // heroes placed in resonance slots
        public int pulls;                          // lifetime recruit count (for the pity guarantee)
        public bool sound = true;

        // ------------------------------------------------------------------ setup

        public static Account New(DateTime now)
        {
            var a = new Account { idleSince = now.Ticks };
            foreach (var id in new[] { "dochi", "saessak", "bulttong", "mulbang", "somteol", "chalssak" }) a.heroes.Add(new OwnedHero { id = id });
            a.team = new[] { "dochi", "saessak", "bulttong", "mulbang", "somteol" };
            return a;
        }

        /// <summary>Brings an older save up to date (version 2 hands everyone the new gecko, 찰싹이).</summary>
        public void Upgrade()
        {
            if (version < 2 && Get("chalssak") == null) heroes.Add(new OwnedHero { id = "chalssak" });
            heroes.RemoveAll(h => !HeroDb.ById.ContainsKey(h.id));
            version = Version;
        }

        public OwnedHero Get(string id) => string.IsNullOrEmpty(id) ? null : heroes.FirstOrDefault(h => h.id == id);

        // ------------------------------------------------------------------ levels and resonance

        public static long LevelGold(int level) => (long)(42 * Math.Pow(level, 1.7) + 30);
        public static long LevelExp(int level) => (long)(36 * Math.Pow(level, 1.7) + 20);
        public const int MaxLevel = 240;
        public static int LevelCap(int star) => star == 1 ? 60 : star == 2 ? 140 : MaxLevel;

        /// <summary>The five highest-level heroes (not in resonance): they set the resonance level.</summary>
        public List<OwnedHero> Top5() => heroes.Where(h => !resonance.Contains(h.id)).OrderByDescending(h => h.level).ThenBy(h => h.id).Take(5).ToList();
        public int ResonanceLevel() { var t = Top5(); return t.Count < 5 ? 0 : t.Min(h => h.level); }
        public int ResonanceSlots() => stage <= 5 ? 0 : Math.Min(12, 1 + (stage - 6) / 10);

        /// <summary>The level a hero fights at: its own, or the resonance level if it sits in a resonance slot.</summary>
        public int EffectiveLevel(OwnedHero h)
        {
            if (!resonance.Contains(h.id)) return h.level;
            return Math.Min(LevelCap(h.star), Math.Max(h.level, ResonanceLevel()));
        }

        public bool CanLevel(OwnedHero h, out string why)
        {
            why = null;
            if (resonance.Contains(h.id)) { why = "공명 중인 영웅은 레벨이 자동으로 맞춰져요"; return false; }
            if (h.level >= LevelCap(h.star)) { why = h.star < 3 ? "별을 올려야 더 키울 수 있어요" : "최고 레벨이에요"; return false; }
            if (gold < LevelGold(h.level)) { why = "골드가 모자라요"; return false; }
            if (heroExp < LevelExp(h.level)) { why = "영웅 경험치가 모자라요"; return false; }
            return true;
        }

        public bool LevelUp(OwnedHero h)
        {
            if (!CanLevel(h, out _)) return false;
            gold -= LevelGold(h.level); heroExp -= LevelExp(h.level); h.level++;
            return true;
        }

        public bool ToggleResonance(OwnedHero h, out string why)
        {
            why = null;
            if (resonance.Contains(h.id)) { resonance.Remove(h.id); return true; }
            if (resonance.Count >= ResonanceSlots()) { why = ResonanceSlots() == 0 ? "스테이지 6부터 공명 칸이 열려요" : "공명 칸이 꽉 찼어요"; return false; }
            if (Top5().Any(t => t.id == h.id)) { why = "가장 강한 5명은 공명의 기준이라 넣을 수 없어요"; return false; }
            resonance.Add(h.id);
            return true;
        }

        // ------------------------------------------------------------------ stars

        public static int ShardsFor(int star) => star == 1 ? 20 : 60;   // shards to go from this star to the next
        public bool CanStar(OwnedHero h) => h.star < 3 && h.shards >= ShardsFor(h.star);
        public bool StarUp(OwnedHero h)
        {
            if (!CanStar(h)) return false;
            h.shards -= ShardsFor(h.star); h.star++;
            return true;
        }

        // ------------------------------------------------------------------ recruiting

        public const int PullCost = 100;
        static readonly float[] TierOdds = { 0.40f, 0.28f, 0.18f, 0.10f, 0.04f };

        public struct PullResult { public string id; public bool isNew; public int shards; }

        public List<PullResult> Recruit(int count, Random rng)
        {
            var res = new List<PullResult>();
            if (stardust < (long)PullCost * count) return res;
            stardust -= (long)PullCost * count;
            for (int i = 0; i < count; i++)
            {
                pulls++;
                int tier = 1;
                if (pulls % 30 == 0) tier = 5;          // pity: every 30th recruit is a tier-5 hero
                else
                {
                    double r = rng.NextDouble(), acc = 0;
                    for (int t = 0; t < 5; t++) { acc += TierOdds[t]; if (r < acc) { tier = t + 1; break; } }
                }
                var pool = HeroDb.All.Where(d => d.Tier == tier).ToList();
                var def = pool[rng.Next(pool.Count)];
                var have = Get(def.Id);
                if (have == null) { heroes.Add(new OwnedHero { id = def.Id }); res.Add(new PullResult { id = def.Id, isNew = true }); }
                else { int s = 10 + 2 * (tier - 1); have.shards += s; res.Add(new PullResult { id = def.Id, shards = s }); }
            }
            return res;
        }

        // ------------------------------------------------------------------ idle chest and stage rewards

        public const double IdleCapHours = 12;
        public double IdleGoldPerMin => 30 + 4.2 * (stage - 1) + 0.03 * (stage - 1) * (stage - 1);
        public double IdleExpPerMin => 26 + 3.4 * (stage - 1) + 0.025 * (stage - 1) * (stage - 1);
        public double IdleDustPerHour => 6 + stage / 5.0;

        public double IdleMinutes(DateTime now) => Math.Clamp((now.Ticks - idleSince) / (double)TimeSpan.TicksPerMinute, 0, IdleCapHours * 60);

        public (long gold, long exp, long dust) IdlePending(DateTime now)
        {
            double m = IdleMinutes(now);
            return ((long)(m * IdleGoldPerMin), (long)(m * IdleExpPerMin), (long)(m / 60 * IdleDustPerHour));
        }

        public (long gold, long exp, long dust) ClaimIdle(DateTime now)
        {
            var p = IdlePending(now);
            gold += p.gold; heroExp += p.exp; stardust += p.dust;
            idleSince = now.Ticks;
            return p;
        }

        public (long gold, long exp, long dust) StageReward(int s) =>
            ((long)(120 + 40 * s), (long)(90 + 30 * s), s % 10 == 0 ? 150 : 30);

        public (long gold, long exp, long dust) WinStage()
        {
            var r = StageReward(stage);
            gold += r.gold; heroExp += r.exp; stardust += r.dust;
            stage++;
            return r;
        }

        // ------------------------------------------------------------------ team

        public List<(OwnedHero h, int slot)> TeamList()
        {
            var l = new List<(OwnedHero, int)>();
            for (int i = 0; i < 5; i++) { var h = Get(team[i]); if (h != null) l.Add((h, i)); }
            return l;
        }

        public int TeamPower() => TeamList().Sum(t => HeroDb.Power(t.h.Def, EffectiveLevel(t.h), t.h.star));

        /// <summary>Put a hero in a slot (moving it if it already sits elsewhere), or take it out with id = null.</summary>
        public void Place(int slot, string id)
        {
            if (id != null) for (int i = 0; i < 5; i++) if (team[i] == id) team[i] = null;
            team[slot] = id;
        }

        /// <summary>Puts a hero in the first free slot that suits it (melee in front), or takes it out if already in.</summary>
        public bool ToggleTeam(string id)
        {
            int at = Array.IndexOf(team, id);
            if (at >= 0) { team[at] = null; return true; }
            var d = HeroDb.ById[id];
            int[] order = HeroDb.Melee(d.Job) ? new[] { 0, 1, 2, 3, 4 } : new[] { 2, 3, 4, 0, 1 };
            foreach (var s in order) if (string.IsNullOrEmpty(team[s])) { team[s] = id; return true; }
            return false;
        }

        // ------------------------------------------------------------------ enemies

        /// <summary>The enemy team of a stage: tier and level rise with it, every tenth is a boss stage.</summary>
        public static List<(HeroDef def, int level, int star, int slot)> Enemies(int s)
        {
            var rng = new Random(s * 7919 + 17);
            int maxTier = Math.Min(5, 1 + s / 8);
            var pool = HeroDb.All.Where(d => d.Tier <= maxTier).ToList();
            var melee = pool.Where(d => HeroDb.Melee(d.Job)).ToList();
            var far = pool.Where(d => !HeroDb.Melee(d.Job)).ToList();
            bool boss = s % 10 == 0;
            int lv = Math.Max(1, (int)Math.Round(1 + (s - 1) * 0.92 + (boss ? 2 : 0)));
            // Stars creep in: some two-star enemies from stage 22, all of them by 52; three-stars from 80 to 130.
            double p2 = Math.Clamp((s - 22) / 30.0, 0, 1), p3 = Math.Clamp((s - 80) / 50.0, 0, 1);
            var list = new List<(HeroDef, int, int, int)>();
            int n = s <= 2 ? 3 : s <= 4 ? 4 : 5;
            int[] slots = n == 3 ? new[] { 0, 2, 4 } : n == 4 ? new[] { 0, 1, 2, 4 } : new[] { 0, 1, 2, 3, 4 };
            foreach (var slot in slots)
            {
                var src = slot < 2 ? melee : far;
                var d = src[rng.Next(src.Count)];
                int star = rng.NextDouble() < p3 ? 3 : rng.NextDouble() < p2 ? 2 : 1;
                int st = boss && slot == 0 ? Math.Min(3, star + 1) : star;
                list.Add((d, Math.Max(1, lv + rng.Next(-1, 2)), st, slot));
            }
            return list;
        }

        public static int EnemyPower(int s) => Enemies(s).Sum(e => HeroDb.Power(e.def, e.level, e.star));
    }
}
