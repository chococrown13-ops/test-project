// 동료의 레벨, 배운 기술, 마왕 인장. 레벨이 오르면 기술 표에서 새 기술을 배우고, 칸(4)이 차 있으면 고르기를 기다린다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DemonKing.Logic
{
    public sealed class Companion
    {
        public UnitDef Def;
        public int Level = 1, Xp;
        public readonly List<string> Skills = new();        // 최대 4
        public readonly Queue<string> Pending = new();       // 칸이 차서 고르기를 기다리는 새 기술
        public readonly HashSet<string> Forgotten = new();
        /// <summary>블록으로 쓰는 궁극기: 고유 궁극기(기본) 또는 배운 액티브 하나. 나머지 액티브는 전투에서 안 씀, 패시브는 모두 켜짐.</summary>
        public string Chosen;
        public SkillDef UltChoice => !string.IsNullOrEmpty(Chosen) && Skills.Contains(Chosen) && !Data.Skills[Chosen].Passive ? Data.Skills[Chosen]
            : Skills.Select(id => Data.Skills[id]).FirstOrDefault(k => !k.Passive) ?? Def.Ultimate;   // 안 골랐으면 처음 배운 액티브(보통 고유 궁극기)
        public bool SignatureUlt => UltChoice == Def.Ultimate;
        public IEnumerable<SkillDef> BattleSkills => Skills.Select(id => Data.Skills[id]).Where(k => k.Passive);
        public void Choose(string id) { if (Skills.Contains(id) && !Data.Skills[id].Passive) Chosen = id; }
        public const int Slots = 5;   // 고유 궁극기도 기술 한 칸
        public const int MaxLevel = 300;
        public static int XpToNext(int level) => 20 + level * 10 + level * level / 8;   // 높은 레벨일수록 더 가파르게   // Lv 2까지 30, Lv 10까지 630, Lv 100까지 약 5만

        public Companion(UnitDef def)
        {
            Def = def;
            foreach (var (lv, id) in def.Learnset) if (lv <= 1) Learn(id);
        }

        void Learn(string id)
        {
            if (Skills.Contains(id)) return;
            if (Skills.Count < Slots) Skills.Add(id); else Pending.Enqueue(id);
        }

        /// <summary>Adds xp; returns the levels gained. New skills go straight into a free slot or wait in Pending.</summary>
        public int GainXp(int xp)
        {
            Xp += xp; int gained = 0;
            while (Level < MaxLevel && Xp >= XpToNext(Level))
            {
                Xp -= XpToNext(Level); Level++; gained++;
                foreach (var (lv, id) in Def.Learnset) if (lv == Level) Learn(id);
            }
            if (Level >= MaxLevel) Xp = 0;
            return gained;
        }

        /// <summary>The player's answer for the first waiting skill: replace slot index, or -1 to not learn it.</summary>
        public void Resolve(int replaceIndex)
        {
            if (Pending.Count == 0) return;
            var id = Pending.Dequeue();
            if (replaceIndex < 0 || replaceIndex >= Skills.Count) { Forgotten.Add(id); return; }
            Forgotten.Add(Skills[replaceIndex]);
            Skills[replaceIndex] = id;
        }

        public int Star = 1, Memory;                         // 별(★1~5)과 기억 조각(중복 모집으로 얻음)
        public const int MaxStar = 5;
        public static int MemoryToNext(int star) => star * 10;
        public float Scale => (1f + (Level - 1) * 0.02f) * (1f + (Star - 1) * 0.15f) * (Evolved ? Data.EvolveScale : 1f);   // 레벨당 +2%, 별당 +15%
        public bool CanStarUp => Star < MaxStar && Memory >= MemoryToNext(Star);
        public readonly int[] GearRank = { 0, 0 }, GearPlus = { 0, 0 };   // 고유 장비 (무기, 장신구): 단계 ★0(없음)~5, 강화 +0~10
        public GearDef GearOf(GearSlot g) => Data.Gear[Def.Id][(int)g];
        public bool Has(GearSlot g) => GearRank[(int)g] > 0;
        public bool Evolved;
        public string Name => Def.Name;
        public string Title => Evolved ? Data.EvolveTitles[Def.Id] : Def.Title;
        public string FullName => $"{Title} {Name}";
        public bool EvolveReady => !Evolved && Level >= Data.EvolveLevel && Star >= Data.EvolveStar;
        public bool StarUp() { if (!CanStarUp) return false; Memory -= MemoryToNext(Star); Star++; return true; }
    }

    /// <summary>A tag the synergies count: one of a race, a job or a shard.</summary>
    public readonly struct Tag
    {
        public readonly int Kind;  // 0 race, 1 job, 2 shard
        public readonly int Value;
        public Tag(Race r) { Kind = 0; Value = (int)r; }
        public Tag(Job j) { Kind = 1; Value = (int)j; }
        public Tag(Shard s) { Kind = 2; Value = (int)s; }
        public override string ToString() => Kind == 0 ? Names.Of((Race)Value) : Kind == 1 ? Names.Of((Job)Value) : Names.Of((Shard)Value);
        public static bool operator ==(Tag a, Tag b) => a.Kind == b.Kind && a.Value == b.Value;
        public static bool operator !=(Tag a, Tag b) => !(a == b);
        public override bool Equals(object o) => o is Tag t && t == this;
        public override int GetHashCode() => Kind * 100 + Value;
    }

    /// <summary>The three M1 synergies and the demon king's seal.</summary>
    public sealed class Synergies
    {
        /// <summary>Every synergy: two of the same race, job or shard in the party (the seal counts as one more).</summary>
        /// <summary>Every synergy: 2·3·4·5 of the same race, job or shard (the seals count) → tier 1~4. desc has {0} for the value.</summary>
        public static readonly (Tag tag, int need, string name, string desc, float[] vals)[] All =
        {
            (new Tag(Race.Demon), 2, "마족", "궁극기 블록이 {0}% 더 자주 떨어져요", new[] { 10f, 15, 20, 25 }),
            (new Tag(Job.Knight), 2, "기사", "앞줄 동료가 받는 피해 −{0}%", new[] { 15f, 22, 29, 36 }),
            (new Tag(Shard.Fire), 2, "불꽃", "일반 공격이 적을 2초 동안 불태워요 (공격의 {0}%씩)", new[] { 25f, 35, 45, 55 }),
            (new Tag(Race.Human), 2, "인간", "동료 모두 방어 +{0}%", new[] { 10f, 18, 26, 35 }),
            (new Tag(Race.Elf), 2, "엘프", "원거리 동료 공격 +{0}%", new[] { 15f, 25, 35, 45 }),
            (new Tag(Race.Beast), 2, "짐승", "동료 모두 공격 속도 +{0}%", new[] { 15f, 22, 30, 38 }),
            (new Tag(Race.Spirit), 2, "정령", "동료가 받는 회복 +{0}%", new[] { 30f, 45, 60, 75 }),
            (new Tag(Job.Warrior), 2, "전사", "근접 동료 공격 +{0}%", new[] { 15f, 25, 35, 45 }),
            (new Tag(Job.Archer), 2, "궁수", "원거리 동료 공격 속도 +{0}%", new[] { 20f, 28, 36, 45 }),
            (new Tag(Job.Mage), 2, "마법사", "동료 기술 대기 시간 −{0}%", new[] { 15f, 20, 25, 30 }),
            (new Tag(Job.Priest), 2, "사제", "동료가 받는 회복 +{0}%", new[] { 30f, 45, 60, 75 }),
            (new Tag(Job.Rogue), 2, "도적", "동료 모두 공격 +{0}%", new[] { 10f, 16, 22, 28 }),
            (new Tag(Shard.Frost), 2, "서리", "적 모두 공격 속도 −{0}%", new[] { 10f, 15, 20, 25 }),
        };
        public const int MaxTier = 4;   // 2·3·4·5명

        public readonly Dictionary<Tag, int> Counts = new();
        readonly int[] tier = new int[All.Length];

        public static Synergies Of(IEnumerable<UnitDef> party, Tag? seal, Tag? seal2 = null)
        {
            var s = new Synergies();
            void add(Tag t) { s.Counts.TryGetValue(t, out var n); s.Counts[t] = n + 1; }
            foreach (var d in party)
            {
                add(new Tag(d.Race)); add(new Tag(d.Job));
                if (d.Shard != Shard.None) add(new Tag(d.Shard));
            }
            if (seal.HasValue) add(seal.Value);
            if (seal2.HasValue && seal2 != seal) add(seal2.Value);
            for (int i = 0; i < All.Length; i++) s.tier[i] = Math.Clamp(s.Count(All[i].tag) - 1, 0, MaxTier);
            return s;
        }

        public int Count(Tag t) => Counts.TryGetValue(t, out var n) ? n : 0;
        public bool On(int i) => tier[i] > 0;
        /// <summary>0 = off, 1~4 = 2·3·4·5명.</summary>
        public int Tier(int i) => tier[i];
        /// <summary>The value now (as a share: 0.15 = 15%), 0 when off.</summary>
        public float Val(int i) => tier[i] == 0 ? 0 : All[i].vals[tier[i] - 1] / 100f;
        public static string Desc(int i, int t) => string.Format(All[i].desc, All[i].vals[Math.Clamp(t, 1, MaxTier) - 1]);
        bool Has(Tag t) { int i = Array.FindIndex(All, x => x.tag == t); return i >= 0 && tier[i] > 0; }
        public bool Demon2 => tier[0] > 0; public bool Knight2 => tier[1] > 0; public bool Fire2 => tier[2] > 0;
        public bool Human2 => Has(new Tag(Race.Human)); public bool Elf2 => Has(new Tag(Race.Elf));
        public bool Beast2 => Has(new Tag(Race.Beast)); public bool Spirit2 => Has(new Tag(Race.Spirit));
        public bool Warrior2 => Has(new Tag(Job.Warrior)); public bool Archer2 => Has(new Tag(Job.Archer));
        /// <summary>휴전: 인간과 마족이 한 파티에 (인장으로 채워도 됨) → 동료 모두 공격·방어 +8%.</summary>
        public bool Truce => Count(new Tag(Race.Human)) >= 1 && Count(new Tag(Race.Demon)) >= 1;
        public bool Mage2 => Has(new Tag(Job.Mage)); public bool Priest2 => Has(new Tag(Job.Priest)); public bool Rogue2 => Has(new Tag(Job.Rogue));
        /// <summary>The tags anyone in the party carries (and the seal), for the formation screen.</summary>
        public IEnumerable<Tag> Present => Counts.Keys;
    }

    /// <summary>Everything the player owns in M1: six companions, the chosen five (order = slots), the seal, the next stage.</summary>
    public sealed class Save
    {
        public readonly List<Companion> Roster = Data.Companions.Select(d => new Companion(d)).ToList();
        public const int Slots = 5;
        public readonly List<int> Party = new() { 0, 2, 3, 4, 5 };   // 칸 5개(0-1 앞줄, 2-4 뒷줄)에 놓인 동료 번호, 빈 칸은 -1
        public readonly HashSet<string> Joined = new(Data.Companions.Select(d => d.Id));   // 함께하는 동료
        public Tag? Seal = new Tag(Shard.Fire);                      // 되찾은 조각 1개 → 인장 1칸
        public Tag? Seal2;                                           // 조각 2개 → 인장 2칸
        public int Stage;                                            // 다음에 깰 스테이지 (여기까지 열림)
        public int KingShards = 1;                                   // 되찾은 조각 수 (불꽃 = 1단계)
        public bool IntroSeen;

        /// <summary>The story start: two companions, no shard yet.</summary>
        public static Save NewStory()
        {
            var s = new Save { Seal = null, KingShards = 0 };
            s.Joined.Clear();
            foreach (var id in Story.StartWith) s.Joined.Add(id);
            for (int k = 0; k < Slots; k++) s.Party[k] = -1;
            int slot = 0;
            for (int i = 0; i < s.Roster.Count; i++) if (s.Joined.Contains(s.Roster[i].Def.Id)) s.Party[slot++] = i;
            return s;
        }

        /// <summary>A stage won for the first time: who joins, which shard comes back. Returns the companion who joined (or null).</summary>
        public Companion FirstClear(int stage)
        {
            if (stage != Stage) return null;
            Stage++;
            Companion joined = null;
            if (Story.JoinAfter.TryGetValue(stage, out var id) && Joined.Add(id))
            {
                int idx = Roster.FindIndex(c => c.Def.Id == id); joined = Roster[idx];
                // 새 동료는 지금 파티 평균 레벨로 합류 (뒤처지지 않게)
                int avg = (int)PartyMembers.Select(c => c.Level).DefaultIfEmpty(1).Average();
                joined.GainXp(Enumerable.Range(1, Math.Max(0, avg - 1)).Sum(Companion.XpToNext));
                while (joined.Pending.Count > 0) joined.Resolve(-1);
                int empty = Party.IndexOf(-1); if (empty >= 0) Party[empty] = idx;   // 빈 칸이 있으면 바로 넣음
            }
            if (Story.ShardAfter.TryGetValue(stage, out var shard) && KingShards < Story.ShardAfter.Keys.Count(k => k <= stage)) { KingShards++; if (Seal == null) Seal = new Tag(shard); else if (KingShards >= 2 && Seal2 == null && Seal != new Tag(shard)) Seal2 = new Tag(shard); }
            return joined;
        }

        // ---------------------------------------------------------------- 재화, 방치 보상, 모집
        public long Gold;
        public int Gems = 300;                       // 소환석 (시작 선물 300 = 모집 3번)
        public double IdleSince = -1;                // 보물고가 쌓이기 시작한 때 (초, 화면이 넘겨 줌)
        public int Pity;                             // 새 동료 없이 지나간 모집 수
        public const int RecruitCost = 100, PityAt = 10;
        public const double IdleCap = 12 * 3600;

        /// <summary>Per hour, from how far the story has gone.</summary>
        public (double gold, double xp, double gems) IdleRate => (60 + 30 * Stage, 15 + 6 * Stage, 20 + 4 * Stage);

        public (long gold, int xp, int gems, double secs) IdlePending(double now)
        {
            if (IdleSince < 0) return (0, 0, 0, 0);
            double t = Math.Min(IdleCap, Math.Max(0, now - IdleSince)), h = t / 3600;
            var r = IdleRate;
            return ((long)(r.gold * h), (int)(r.xp * h), (int)(r.gems * h), t);
        }

        /// <summary>Take what the treasury holds: gold and gems to the purse, xp to every companion who has joined.</summary>
        public (long gold, int xp, int gems) ClaimIdle(double now)
        {
            var p = IdlePending(now);
            Gold += p.gold; Gems += p.gems;
            foreach (var c in Roster.Where(c => Joined.Contains(c.Def.Id))) c.GainXp(p.xp);
            IdleSince = now;
            return (p.gold, p.xp, p.gems);
        }

        /// <summary>Stage rewards: the first win gives gems, every win gives gold.</summary>
        public (long gold, int gems) StageReward(int stage, bool first)
            => (40L * Data.Stages[stage].level + (first ? 100 : 30), first ? 100 : 10);

        /// <summary>One pull: a companion from the circle. Someone new joins; a duplicate turns into 10 memory pieces.
        /// Every 10th pull without a newcomer is a newcomer for sure (while anyone is left to meet).</summary>
        public (Companion who, bool isNew) Recruit(Random rng)
        {
            Gems -= RecruitCost;
            var pool = Data.Recruitable.Select(id => Roster.First(c => c.Def.Id == id)).ToList();
            var fresh = pool.Where(c => !Joined.Contains(c.Def.Id)).ToList();
            Companion pick = Pity + 1 >= PityAt && fresh.Count > 0 ? fresh[rng.Next(fresh.Count)] : pool[rng.Next(pool.Count)];
            bool isNew = Joined.Add(pick.Def.Id);
            if (isNew)
            {
                Pity = 0;
                int avg = (int)PartyMembers.Select(c => c.Level).DefaultIfEmpty(1).Average();
                pick.GainXp(Enumerable.Range(1, Math.Max(0, avg - 1)).Sum(Companion.XpToNext));
                while (pick.Pending.Count > 0) pick.Resolve(-1);
                int empty = Party.IndexOf(-1); if (empty >= 0) Party[empty] = Roster.IndexOf(pick);
            }
            else { Pity++; pick.Memory += 10; }
            return (pick, isNew);
        }

        /// <summary>The odds shown on the circle: each companion the same, a newcomer certain at the pity count.</summary>
        public double NewChance => Data.Recruitable.Count(id => !Joined.Contains(id)) / (double)Data.Recruitable.Length;

        public bool AutoUnlocked => Stage >= Data.TutorialStages;

        // ---------------------------------------------------------------- 고유 장비: 던전·장비 소환·상점
        public const int GearPullCost = 150;                         // 소환석
        public static long GearUpCost(int plus) => 150L * (plus + 1);
        public static long MaxRankGold => 1000;                       // 이미 ★5인 장비가 또 나오면 골드로

        /// <summary>Give c their own gear: new = ★1, again = one more star, at ★5 it turns into gold. Returns (rank, gold paid instead).</summary>
        public (int rank, long gold) GiveGear(Companion c, GearSlot g)
        {
            int k = (int)g;
            if (c.GearRank[k] >= Data.GearMaxRank) { Gold += MaxRankGold; return (c.GearRank[k], MaxRankGold); }
            c.GearRank[k]++; return (c.GearRank[k], 0);
        }
        public bool Strengthen(Companion c, GearSlot g)
        {
            int k = (int)g;
            if (c.GearRank[k] == 0 || c.GearPlus[k] >= Data.GearMaxPlus || Gold < GearUpCost(c.GearPlus[k])) return false;
            Gold -= GearUpCost(c.GearPlus[k]); c.GearPlus[k]++; return true;
        }
        IEnumerable<Companion> Owned => Roster.Where(c => Joined.Contains(c.Def.Id));
        (Companion c, GearSlot g) RandomGear(Random rng) { var o = Owned.ToList(); return (o[rng.Next(o.Count)], rng.Next(2) == 0 ? GearSlot.Weapon : GearSlot.Charm); }

        /// <summary>장비 소환: one random piece for a companion you have.</summary>
        public (Companion c, GearSlot g, int rank, long gold) GearPull(Random rng)
        {
            Gems -= GearPullCost; var (c, g) = RandomGear(rng); var r = GiveGear(c, g); return (c, g, r.rank, r.gold);
        }

        // 보물 동굴: 하루 3번
        public long DungeonDay = -1; public int DungeonRuns;
        public int DungeonLeft(long day) => day == DungeonDay ? Math.Max(0, Data.DungeonRunsPerDay - DungeonRuns) : Data.DungeonRunsPerDay;
        public void UseDungeon(long day) { if (day != DungeonDay) { DungeonDay = day; DungeonRuns = 0; } DungeonRuns++; }
        public List<(Companion c, GearSlot g, int rank, long gold)> DungeonReward(int level, Random rng)
        {
            var list = new List<(Companion, GearSlot, int, long)>();
            int n = level == 0 ? (rng.NextDouble() < .5 ? 1 : 0) : level;
            for (int i = 0; i < n; i++) { var (c, g) = RandomGear(rng); var r = GiveGear(c, g); list.Add((c, g, r.rank, r.gold)); }
            Gold += 150 + 150 * level;
            return list;
        }

        // 상점: 매일 바뀌는 4칸 (동료 고유 장비), 칸마다 하루 한 번
        public long ShopDay = -1; public int ShopBought;   // 산 칸 (비트)
        public List<(Companion c, GearSlot g, long gold, int gems)> ShopOffers(long day)
        {
            var rng = new Random((int)(day % 100000) * 7919 + 13); var list = new List<(Companion, GearSlot, long, int)>();
            for (int i = 0; i < 4; i++) { var (c, g) = RandomGear(rng); list.Add((c, g, i < 2 ? 2500L : 0, i < 2 ? 0 : 200)); }
            return list;
        }
        public bool ShopSold(long day, int i) => day == ShopDay && (ShopBought & (1 << i)) != 0;
        public (int rank, long gold)? Buy(long day, int i)
        {
            if (ShopSold(day, i)) return null;
            var o = ShopOffers(day)[i];
            if (Gold < o.gold || Gems < o.gems) return null;
            Gold -= o.gold; Gems -= o.gems;
            if (day != ShopDay) { ShopDay = day; ShopBought = 0; }
            ShopBought |= 1 << i;
            return GiveGear(o.c, o.g);
        }

        public bool CanEvolve(Companion c) => c.EvolveReady && Gold >= Data.EvolveGold;
        public bool Evolve(Companion c) { if (!CanEvolve(c)) return false; Gold -= Data.EvolveGold; c.Evolved = true; return true; }

        public IEnumerable<Companion> PartyMembers => Party.Where(i => i >= 0).Select(i => Roster[i]);
        public int PartyCount => Party.Count(i => i >= 0);

        /// <summary>Put companion r into slot k: whoever is there moves to r's old slot (or out); r leaves any other slot. r = -1 empties k.</summary>
        public void Place(int r, int k)
        {
            if (k < 0 || k >= Slots) return;
            int from = r >= 0 ? Party.IndexOf(r) : -1, there = Party[k];
            Party[k] = r;
            if (from >= 0 && from != k) Party[from] = there;   // 칸끼리 옮기면 서로 자리 바꿈
        }
        public void Remove(int r) { int k = Party.IndexOf(r); if (k >= 0) Party[k] = -1; }
        public Synergies Synergy => Synergies.Of(PartyMembers.Select(c => c.Def), Seal, KingShards >= 2 ? Seal2 : null);
        public int SealSlots => Math.Min(KingShards, 2);
        /// <summary>Tap a tag on the formation screen: take the seal off it, or put one on (an empty slot first, else the second slot moves).</summary>
        /// <summary>Set seal slot 0 or 1 to a tag (or empty); the same tag can't be in both.</summary>
        public void SetSeal(int slot, Tag? t)
        {
            if (slot == 0) { Seal = t; if (t.HasValue && Seal2 == t) Seal2 = null; }
            else if (SealSlots >= 2) { Seal2 = t; if (t.HasValue && Seal == t) Seal = null; }
        }
        public void ToggleSeal(Tag t)
        {
            if (Seal == t) { Seal = null; return; }
            if (Seal2 == t) { Seal2 = null; return; }
            if (SealSlots >= 1 && Seal == null) Seal = t;
            else if (SealSlots >= 2) Seal2 = t;
            else if (SealSlots >= 1) Seal = t;
        }
    }
}
