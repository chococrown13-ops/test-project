using System;
using System.Collections.Generic;
using System.Linq;

namespace Ssuksuk.Idle
{
    /// <summary>
    /// One caught spirit. Spirits of a species share name and base stats; each one has its own nature, level,
    /// evolution stage, battles won and the two skills it has equipped.
    /// </summary>
    [Serializable]
    public class OwnedHero
    {
        public string uid;          // this spirit
        public string id;           // its species
        public int level = 1;
        public int star = 1;        // evolution stage 1-3
        public int nature;          // index into Traits.Natures
        public int wins;            // battles fought in the team, won or lost (an evolution condition)
        public string active;       // equipped active skill id (null = the species' own)
        public string passive;      // equipped passive skill id (null = none)
        public int shards;          // (old saves only)

        public HeroDef Def => HeroDb.ById[id];
        public Nature Nature => Traits.NatureOf(nature);
        public string Name => Def.NameAt(star);
        public SkillDef ActiveSkill => Traits.Skill(active) is { } s && Traits.Knows(this, s) && s.Active ? s : Traits.Signature(Def);
        public SkillDef PassiveSkill => Traits.Skill(passive) is { } s && Traits.Knows(this, s) && !s.Active ? s : null;
    }

    public struct Reward
    {
        public long gold, exp, dust; public int balls, crystals; public int stone; public int stoneElement;
    }

    /// <summary>
    /// The player's lasting (permanent-realm) save: currencies, spirits, team, campaign stage, idle clock, resonance.
    /// Pure data plus the rules that change it; the UI only calls these and redraws. Times are UTC ticks.
    /// </summary>
    [Serializable]
    public class Account
    {
        public const int Version = 3;
        public int version = Version;
        public long gold = 600, heroExp = 300, stardust = 300;
        public int balls = 5;                      // 포획구: one per capture attempt
        public int[] stones = new int[6];          // 원소석 by element: evolution material
        public int crystals;                       // 빛나는 결정: the final evolution needs one
        public int stage = 1;                      // the next stage to fight
        public long idleSince;                     // when the idle chest was last emptied
        public List<OwnedHero> heroes = new();
        public string[] team = new string[5];      // spirit uids; slots 0-1 front row, 2-4 back row
        public List<string> resonance = new();     // spirit uids in resonance slots
        public int pulls;                          // lifetime recruit count (for the pity guarantee)
        public int nextUid = 1;
        public bool sound = true;

        // ------------------------------------------------------------------ setup

        public static Account New(DateTime now)
        {
            var a = new Account { idleSince = now.Ticks };
            var rng = new Random((int)(now.Ticks & 0x7fffffff));
            foreach (var id in new[] { "dochi", "saessak", "bulttong", "mulbang", "somteol", "chalssak" }) a.AddHero(id, 1, rng);
            for (int i = 0; i < 5; i++) a.team[i] = a.heroes[i].uid;
            return a;
        }

        public OwnedHero AddHero(string species, int level, Random rng)
        {
            var h = new OwnedHero { uid = "m" + nextUid++, id = species, level = Math.Max(1, level), nature = rng.Next(Traits.Natures.Length) };
            heroes.Add(h);
            return h;
        }

        /// <summary>
        /// Brings an older save up to date. Version 3 turns species into individual spirits: each gets an id and a
        /// nature, the team and resonance point at those ids, stars become evolution stages, shards turn into gold.
        /// </summary>
        public void Upgrade()
        {
            var rng = new Random(12345);
            if (version < 2 && heroes.All(h => h.id != "chalssak")) heroes.Add(new OwnedHero { id = "chalssak" });
            heroes.RemoveAll(h => !HeroDb.ById.ContainsKey(h.id));
            if (version < 3)
            {
                if (nextUid < 1) nextUid = 1;
                var map = new Dictionary<string, string>();
                foreach (var h in heroes)
                {
                    if (string.IsNullOrEmpty(h.uid)) { h.uid = "m" + nextUid++; h.nature = rng.Next(Traits.Natures.Length); }
                    map.TryAdd(h.id, h.uid);
                    gold += h.shards * 200L; h.shards = 0;
                    h.level = Math.Min(h.level, LevelCap(h.star));
                }
                for (int i = 0; i < team.Length; i++) team[i] = team[i] != null && map.TryGetValue(team[i], out var u) ? u : null;
                resonance = resonance.Where(map.ContainsKey).Select(k => map[k]).ToList();
                if (stones == null || stones.Length != 6) stones = new int[6];
                balls = Math.Max(balls, 5);
            }
            version = Version;
        }

        public OwnedHero Get(string uid) => string.IsNullOrEmpty(uid) ? null : heroes.FirstOrDefault(h => h.uid == uid);

        // ------------------------------------------------------------------ levels and resonance

        public static long LevelGold(int level) => (long)(42 * Math.Pow(level, 1.7) + 30);
        public static long LevelExp(int level) => (long)(36 * Math.Pow(level, 1.7) + 20);
        public const int MaxLevel = 240;
        /// <summary>Each evolution stage has a level ceiling: to grow further a spirit has to evolve.</summary>
        public static int LevelCap(int stage) => stage == 1 ? 40 : stage == 2 ? 90 : MaxLevel;

        /// <summary>The five highest-level spirits (not in resonance): they set the resonance level.</summary>
        public List<OwnedHero> Top5() => heroes.Where(h => !resonance.Contains(h.uid)).OrderByDescending(h => h.level).ThenBy(h => h.uid).Take(5).ToList();
        public int ResonanceLevel() { var t = Top5(); return t.Count < 5 ? 0 : t.Min(h => h.level); }
        public int ResonanceSlots() => stage <= 5 ? 0 : Math.Min(12, 1 + (stage - 6) / 10);

        /// <summary>The level a spirit fights at: its own, or the resonance level if it sits in a resonance slot.</summary>
        public int EffectiveLevel(OwnedHero h)
        {
            if (!resonance.Contains(h.uid)) return h.level;
            return Math.Min(LevelCap(h.star), Math.Max(h.level, ResonanceLevel()));
        }

        public bool CanLevel(OwnedHero h, out string why)
        {
            why = null;
            if (resonance.Contains(h.uid)) { why = "공명 중인 정령은 레벨이 자동으로 맞춰져요"; return false; }
            if (h.level >= LevelCap(h.star)) { why = h.star < 3 ? "진화해야 더 키울 수 있어요" : "최고 레벨이에요"; return false; }
            if (gold < LevelGold(h.level)) { why = "골드가 모자라요"; return false; }
            if (heroExp < LevelExp(h.level)) { why = "경험치가 모자라요"; return false; }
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
            if (resonance.Contains(h.uid)) { resonance.Remove(h.uid); return true; }
            if (resonance.Count >= ResonanceSlots()) { why = ResonanceSlots() == 0 ? "스테이지 6부터 공명 칸이 열려요" : "공명 칸이 꽉 찼어요"; return false; }
            if (Top5().Any(t => t.uid == h.uid)) { why = "가장 강한 5마리는 공명의 기준이라 넣을 수 없어요"; return false; }
            resonance.Add(h.uid);
            return true;
        }

        // ------------------------------------------------------------------ evolution (deliberately hard)

        public sealed class Need { public string Text; public bool Ok; }

        /// <summary>What it takes to reach the next stage: a level, battles won with it, stones of its element, gold, and for the last stage a crystal.</summary>
        public List<Need> EvolveNeeds(OwnedHero h)
        {
            var l = new List<Need>();
            if (h.star >= 3) return l;
            var d = h.Def; int e = (int)d.Element;
            bool second = h.star == 1;
            int lv = second ? 30 : 70, wins = second ? 40 : 150;
            int st = second ? 3 + (d.Tier - 1) : 10 + 2 * (d.Tier - 1);
            long g = second ? 20000 : 200000;
            l.Add(new Need { Text = $"레벨 {lv} 이상 (지금 {h.level})", Ok = h.level >= lv });
            l.Add(new Need { Text = $"함께 싸운 횟수 {wins}번 (지금 {Math.Min(h.wins, wins)})", Ok = h.wins >= wins });
            l.Add(new Need { Text = $"{HeroDb.ElementName[e]}의 원소석 {st}개 (가진 것 {stones[e]})", Ok = stones[e] >= st });
            if (!second) l.Add(new Need { Text = $"빛나는 결정 1개 (가진 것 {crystals})", Ok = crystals >= 1 });
            l.Add(new Need { Text = $"골드 {g:#,0}", Ok = gold >= g });
            return l;
        }

        public bool CanEvolve(OwnedHero h) => h.star < 3 && EvolveNeeds(h).All(n => n.Ok);

        public bool Evolve(OwnedHero h)
        {
            if (!CanEvolve(h)) return false;
            var d = h.Def; int e = (int)d.Element; bool second = h.star == 1;
            stones[e] -= second ? 3 + (d.Tier - 1) : 10 + 2 * (d.Tier - 1);
            if (!second) crystals--;
            gold -= second ? 20000 : 200000;
            h.star++;
            return true;
        }

        // ------------------------------------------------------------------ skills

        public bool Equip(OwnedHero h, string skillId)
        {
            var s = Traits.Skill(skillId);
            if (s == null || !Traits.Knows(h, s) || !Traits.Learnset(h.Def).Contains(s)) return false;
            if (s.Active) h.active = s.Id; else h.passive = h.passive == s.Id ? null : s.Id;
            return true;
        }

        // ------------------------------------------------------------------ capture

        static readonly float[] CaptureOdds = { 0.40f, 0.28f, 0.18f, 0.10f, 0.05f };
        public static float CaptureChance(HeroDef d, int stageNo) => Math.Min(0.9f, CaptureOdds[d.Tier - 1] * (stageNo % 10 == 0 ? 1.5f : 1f));

        /// <summary>Throws a capture ball at a beaten wild spirit. A caught one joins at half its level (stage 1), with its own nature.</summary>
        public OwnedHero TryCapture(HeroDef d, int wildLevel, int stageNo, Random rng)
        {
            if (balls <= 0) return null;
            balls--;
            if (rng.NextDouble() >= CaptureChance(d, stageNo)) return null;
            return AddHero(d.Id, Math.Min(LevelCap(1), Math.Max(1, wildLevel / 2)), rng);
        }

        /// <summary>Element stones a spirit leaves when let go: catching extra spirits feeds the evolution of the ones you keep.</summary>
        public static int ReleaseStones(OwnedHero h) => 1 + (h.Def.Tier - 1) / 2 + (h.level >= 20 ? 1 : 0) + (h.star - 1) * 2;

        /// <summary>Lets a spirit go: most of the gold and experience spent on it comes back, and it leaves element stones.</summary>
        public bool Release(OwnedHero h, out string why)
        {
            why = null;
            if (Array.IndexOf(team, h.uid) >= 0) { why = "출전 중인 정령은 놓아줄 수 없어요"; return false; }
            if (heroes.Count <= 5) { why = "정령이 5마리보다 적어질 수는 없어요"; return false; }
            long g = 0, x = 0;
            for (int l = 1; l < h.level; l++) { g += LevelGold(l); x += LevelExp(l); }
            gold += g * 7 / 10 + 100; heroExp += x * 7 / 10;
            stones[(int)h.Def.Element] += ReleaseStones(h);
            resonance.Remove(h.uid); heroes.Remove(h);
            return true;
        }

        // ------------------------------------------------------------------ recruiting

        public const int PullCost = 100;
        static readonly float[] TierOdds = { 0.40f, 0.28f, 0.18f, 0.10f, 0.04f };

        public List<OwnedHero> Recruit(int count, Random rng)
        {
            var res = new List<OwnedHero>();
            if (stardust < (long)PullCost * count) return res;
            stardust -= (long)PullCost * count;
            for (int i = 0; i < count; i++)
            {
                pulls++;
                int tier = 1;
                if (pulls % 30 == 0) tier = 5;          // pity: every 30th recruit is a tier-5 spirit
                else
                {
                    double r = rng.NextDouble(), acc = 0;
                    for (int t = 0; t < 5; t++) { acc += TierOdds[t]; if (r < acc) { tier = t + 1; break; } }
                }
                var pool = HeroDb.All.Where(d => d.Tier == tier).ToList();
                res.Add(AddHero(pool[rng.Next(pool.Count)].Id, 1, rng));
            }
            return res;
        }

        // ------------------------------------------------------------------ idle chest and stage rewards

        public const double IdleCapHours = 12;
        public double IdleGoldPerMin => 30 + 4.2 * (stage - 1) + 0.03 * (stage - 1) * (stage - 1);
        public double IdleExpPerMin => 26 + 3.4 * (stage - 1) + 0.025 * (stage - 1) * (stage - 1);
        public double IdleDustPerHour => 6 + stage / 5.0;

        public double IdleMinutes(DateTime now) => Math.Clamp((now.Ticks - idleSince) / (double)TimeSpan.TicksPerMinute, 0, IdleCapHours * 60);

        public Reward IdlePending(DateTime now)
        {
            double m = IdleMinutes(now);
            return new Reward
            {
                gold = (long)(m * IdleGoldPerMin), exp = (long)(m * IdleExpPerMin), dust = (long)(m / 60 * IdleDustPerHour),
                balls = (int)(m / 120), stone = (int)(m / 360), stoneElement = (int)(idleSince / TimeSpan.TicksPerHour % 6),
            };
        }

        public Reward ClaimIdle(DateTime now)
        {
            var p = IdlePending(now);
            Give(p);
            idleSince = now.Ticks;
            return p;
        }

        void Give(Reward r)
        {
            gold += r.gold; heroExp += r.exp; stardust += r.dust; balls += r.balls; crystals += r.crystals;
            if (r.stone > 0) stones[r.stoneElement] += r.stone;
        }

        /// <summary>Every fight counts for the team that fought it, won or lost.</summary>
        public void RecordBattle() { foreach (var (h, _) in TeamList()) h.wins++; }

        /// <summary>First clear of a stage: currencies, a capture ball, every fifth stage an element stone, every 25th a crystal.</summary>
        public static Reward StageReward(int s) => new()
        {
            gold = 120 + 40 * s, exp = 90 + 30 * s, dust = s % 10 == 0 ? 150 : 30,
            balls = s % 10 == 0 ? 3 : 1,
            stone = s % 5 == 0 ? (s % 10 == 0 ? 2 : 1) : 0, stoneElement = (int)Enemies(s)[0].def.Element,
            crystals = s % 25 == 0 ? 1 : 0,
        };

        public Reward WinStage()
        {
            var r = StageReward(stage);
            Give(r);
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

        /// <summary>Put a spirit in a slot (moving it if it already sits elsewhere), or take it out with uid = null.</summary>
        public void Place(int slot, string uid)
        {
            if (uid != null) for (int i = 0; i < 5; i++) if (team[i] == uid) team[i] = null;
            team[slot] = uid;
        }

        /// <summary>Puts a spirit in the first free slot that suits it (melee in front), or takes it out if already in.</summary>
        public bool ToggleTeam(string uid)
        {
            int at = Array.IndexOf(team, uid);
            if (at >= 0) { team[at] = null; return true; }
            var h = Get(uid); if (h == null) return false;
            int[] order = HeroDb.Melee(h.Def.Job) ? new[] { 0, 1, 2, 3, 4 } : new[] { 2, 3, 4, 0, 1 };
            foreach (var s in order) if (string.IsNullOrEmpty(team[s])) { team[s] = uid; return true; }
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
            // Evolved enemies creep in: some stage-2 from stage 22, all of them by 52; stage-3 from 80 to 130.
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
