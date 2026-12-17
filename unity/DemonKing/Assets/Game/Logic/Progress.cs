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
        /// <summary>블록으로 쓰는 궁극기: 배운 액티브 하나, 또는 전용 무기를 얻으면 고유 궁극기. 나머지 액티브는 전투에서 안 씀, 패시브는 모두 켜짐.</summary>
        public string Chosen;
        /// <summary>고유 궁극기는 기술 칸을 쓰지 않고, 전용 무기를 얻으면 궁극기로 고를 수 있어요.</summary>
        public bool SignatureOpen => GearRank[0] > 0;
        public bool CanUlt(string id) => id == Def.Ultimate.Id ? SignatureOpen : Skills.Contains(id) && !Data.Skills[id].Passive;
        public SkillDef UltChoice => !string.IsNullOrEmpty(Chosen) && CanUlt(Chosen) ? Data.Skills[Chosen]
            : SignatureOpen ? Def.Ultimate
            : Skills.Select(id => Data.Skills[id]).FirstOrDefault(k => !k.Passive) ?? Data.Skills[Data.FallbackUlt];   // 안 골랐으면 고유 궁극기(열렸으면), 아니면 처음 배운 액티브
        public bool SignatureUlt => UltChoice == Def.Ultimate;
        public IEnumerable<SkillDef> BattleSkills => Skills.Select(id => Data.Skills[id]).Where(k => k.Passive);
        public void Choose(string id) { if (CanUlt(id)) Chosen = id; }
        /// <summary>서고: 기술 표에서 이미 지난 레벨의 기술 중 지금 없는 것 (버렸거나 배우지 않은 것).</summary>
        public IEnumerable<(int level, string skill)> Relearnable => Def.Learnset.Where(l => l.level <= Level && !Skills.Contains(l.skill) && !Pending.Contains(l.skill));
        /// <summary>서고에서 배우기: 빈 칸이 있으면 replace = -1, 아니면 바꿀 칸.</summary>
        public bool Relearn(string id, int replace)
        {
            if (!Relearnable.Any(l => l.skill == id)) return false;
            if (Skills.Count < Slots) Skills.Add(id);
            else if (replace >= 0 && replace < Skills.Count) { Forgotten.Add(Skills[replace]); if (Chosen == Skills[replace]) Chosen = null; Skills[replace] = id; }
            else return false;
            Forgotten.Remove(id); return true;
        }
        public const int Slots = 4;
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
            if (Chosen == Skills[replaceIndex]) Chosen = null;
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
        public string FullName => L.En ? $"{L.T(Name)}, the {L.T(Title)}" : $"{Title} {Name}";   // 영어는 "이름, the 칭호" (사용자 선택 A)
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
            (new Tag(Shard.Shadow), 2, "그림자", "동료 모두 준 피해의 {0}%만큼 회복", new[] { 8f, 12, 16, 20 }),
            (new Tag(Shard.Storm), 2, "폭풍", "궁극기 위력 +{0}%", new[] { 10f, 15, 20, 25 }),
            (new Tag(Shard.Void), 2, "공허", "동료 공격이 적 방어를 {0}% 무시", new[] { 15f, 22, 30, 40 }),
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
        public readonly List<int> Party = new() { 0, 2, 3, 4, 5 };   // 파티 자리 5개에 든 동료 번호, 빈 자리는 -1 (블록 주인 번호이기도 함)
        /// <summary>판 배치: 우리 편 3줄 × 5칸 = 15칸 (칸 번호 = 줄×5 + 열, 0줄이 적과 가장 가까운 앞줄). 파티 자리 k가 서는 칸.</summary>
        public const int Cols = 5, Rows = 3, Cells = Cols * Rows;
        public readonly int[] Cell = { 1, 3, 10, 12, 14 };
        // 새 동료가 들어갈 빈 칸: 근접은 앞줄 가운데 쪽부터, 원거리는 뒷줄부터
        static readonly int[] MeleePref = { 1, 3, 2, 0, 4, 6, 8, 7, 5, 9, 11, 13, 12, 10, 14 }, RangedPref = { 11, 13, 12, 10, 14, 6, 8, 7, 5, 9, 1, 3, 2, 0, 4 };
        public int SlotAt(int cell) { for (int k = 0; k < Slots; k++) if (Party[k] >= 0 && Cell[k] == cell) return k; return -1; }
        public int FreeCell(bool ranged = false) => (ranged ? RangedPref : MeleePref).First(c => SlotAt(c) < 0);
        /// <summary>빈 파티 자리에 넣고 빈 칸을 줌. 자리가 없으면 -1.</summary>
        public int AddToParty(int r)
        {
            if (Party.Contains(r)) return Party.IndexOf(r);
            int e = Party.IndexOf(-1); if (e < 0) return -1;
            Cell[e] = FreeCell(Roster[r].Def.Ranged); Party[e] = r; return e;
        }
        /// <summary>판의 칸에 동료 r을 놓음: 이미 파티면 그 칸으로 옮김(누가 있으면 자리 바꿈), 아니면 그 칸의 동료와 바꾸거나 빈 자리로 들어감.</summary>
        public bool PlaceAt(int r, int cell)
        {
            if (cell < 0 || cell >= Cells) return false;
            int occ = SlotAt(cell), from = Party.IndexOf(r);
            if (from >= 0) { if (occ >= 0 && occ != from) Cell[occ] = Cell[from]; Cell[from] = cell; return true; }
            if (occ >= 0) { Party[occ] = r; return true; }
            int e = Party.IndexOf(-1); if (e < 0) return false;
            Party[e] = r; Cell[e] = cell; return true;
        }
        public readonly HashSet<string> Joined = new(Data.Companions.Select(d => d.Id));   // 함께하는 동료
        public Tag? Seal = new Tag(Shard.Fire);                      // 마왕 인장 한 칸: 되찾은 조각의 속성 중 하나만
        public Tag? Seal2;                                           // 옛 저장의 두 번째 칸 (쓰지 않음, 열 때 비움)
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
            for (int i = 0; i < s.Roster.Count; i++) if (s.Joined.Contains(s.Roster[i].Def.Id)) s.AddToParty(i);
            return s;
        }

        /// <summary>A stage won for the first time: who joins, which shard comes back. Returns the companion who joined (or null).</summary>
        /// <summary>옛 저장: 이미 지나간 스테이지에서 합류했어야 할 동료(나중에 더한 이야기 동료)를 데려옴. 파티는 건드리지 않음.</summary>
        public List<string> CatchUpJoins()
        {
            var got = new List<string>();
            foreach (var kv in Story.JoinAfter.OrderBy(kv => kv.Key))
            {
                if (kv.Key >= Stage || Joined.Contains(kv.Value)) continue;
                var c = Roster.FirstOrDefault(x => x.Def.Id == kv.Value); if (c == null) continue;
                Joined.Add(kv.Value); got.Add(kv.Value);
                int avg = (int)PartyMembers.Select(x => x.Level).DefaultIfEmpty(1).Average();
                c.GainXp(Enumerable.Range(1, Math.Max(0, avg - 1)).Sum(Companion.XpToNext));
                while (c.Pending.Count > 0) c.Resolve(-1);
            }
            return got;
        }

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
                AddToParty(idx);   // 빈 자리가 있으면 바로 넣음
            }
            if (Story.ShardAfter.TryGetValue(stage, out var shard) && KingShards < Story.ShardAfter.Keys.Count(k => k <= stage)) { KingShards++; Seal = new Tag(shard); Seal2 = null; }   // 새 조각을 되찾으면 그 인장으로 바꿔 찍음 (편성에서 예전 인장으로 바꿀 수 있음)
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
        public (double gold, double xp, double gems) IdleRate { get { double m = 1 + Data.TreasuryRate * Facility[0]; return ((60 + 30 * Stage) * m, (15 + 6 * Stage) * m, (20 + 4 * Stage) * m); } }
        public double IdleCapNow => IdleCap + Facility[0] * Data.TreasuryHours * 3600;

        public (long gold, int xp, int gems, double secs) IdlePending(double now)
        {
            if (IdleSince < 0) return (0, 0, 0, 0);
            double t = Math.Min(IdleCapNow, Math.Max(0, now - IdleSince)), h = t / 3600;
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
                AddToParty(Roster.IndexOf(pick));
            }
            else { Pity++; pick.Memory += 10; }
            return (pick, isNew);
        }

        /// <summary>The odds shown on the circle: each companion the same, a newcomer certain at the pity count.</summary>
        public double NewChance => Data.Recruitable.Count(id => !Joined.Contains(id)) / (double)Data.Recruitable.Length;

        public bool AutoUnlocked => Stage >= Data.TutorialStages;

        // ---------------------------------------------------------------- 고유 장비: 조각을 모아 만들고 별을 올림 (3장부터)
        public bool GearOpen => Stage >= Data.GearStage;
        public readonly Dictionary<string, int> GearShards = new();   // 동료별 장비 조각
        public int XpPotions;                                          // 경험치 물약
        public int ShardsOf(Companion c) => GearShards.TryGetValue(c.Def.Id, out var n) ? n : 0;
        public void AddShards(Companion c, int n) => GearShards[c.Def.Id] = ShardsOf(c) + n;
        public const int GearPullCost = 150, GearPullShards = 6;       // 소환석 150 → 조각 6개
        public static long GearUpCost(int plus) => 150L * (plus + 1);
        /// <summary>대장간 단계마다 강화 비용 −10%.</summary>
        public long StrengthenCost(int plus) => (long)Math.Round(GearUpCost(plus) * (1 - Data.ForgeDiscount * Facility[1]));

        // ---------------------------------------------------------------- 폐허 마왕성 거점 (5장을 깨면): 시설 넷, 골드로 올림
        public bool CastleOpen => Stage >= Data.CastleStage;
        public readonly int[] Facility = new int[4];   // 0 보물고, 1 대장간, 2 훈련장, 3 옥좌 (0~5)
        public static long FacilityCost(int level) => 3000L * (level + 1) * (level + 1);
        public bool Upgrade(int f)
        {
            if (!CastleOpen || Facility[f] >= Data.FacilityMax || Gold < FacilityCost(Facility[f])) return false;
            Gold -= FacilityCost(Facility[f]); Facility[f]++; return true;
        }
        /// <summary>훈련장: 파티 밖 동료도 싸움 경험치의 20%×단계를 받음.</summary>
        public IEnumerable<Companion> Bench => Owned.Where(c => !PartyMembers.Contains(c));
        public int BenchXp(int xp) => (int)(xp * Data.TrainingShare * Facility[2]);
        /// <summary>조각이 얼마나 있어야 하나: 만들기(무기 40, 장신구 60), 별 올리기(★n → ★n+1, 20×n).</summary>
        public static int ShardsNeeded(GearSlot g, int rank) => rank == 0 ? (g == GearSlot.Weapon ? Data.WeaponShards : Data.CharmShards) : 20 * rank;
        /// <summary>장신구는 무기를 먼저 만들어야 해요.</summary>
        public bool CanForge(Companion c, GearSlot g)
        {
            int rk = c.GearRank[(int)g];
            return GearOpen && rk < Data.GearMaxRank && (g == GearSlot.Weapon || c.GearRank[0] > 0) && ShardsOf(c) >= ShardsNeeded(g, rk);
        }
        /// <summary>Make the piece (★0 → ★1) or raise its star with shards.</summary>
        public bool Forge(Companion c, GearSlot g)
        {
            if (!CanForge(c, g)) return false;
            int k = (int)g; GearShards[c.Def.Id] = ShardsOf(c) - ShardsNeeded(g, c.GearRank[k]); c.GearRank[k]++;
            if (g == GearSlot.Weapon && c.GearRank[k] == 1) c.Chosen = c.Def.Ultimate.Id;   // 무기를 만들면 고유 궁극기를 바로 씀
            return true;
        }
        public bool Strengthen(Companion c, GearSlot g)
        {
            int k = (int)g;
            if (c.GearRank[k] == 0 || c.GearPlus[k] >= Data.GearMaxPlus || Gold < StrengthenCost(c.GearPlus[k])) return false;
            Gold -= StrengthenCost(c.GearPlus[k]); c.GearPlus[k]++; return true;
        }
        public IEnumerable<Companion> Owned => Roster.Where(c => Joined.Contains(c.Def.Id));
        Companion RandomOwned(Random rng) { var o = Owned.ToList(); return o[rng.Next(o.Count)]; }

        /// <summary>장비 소환: 내 동료 한 명의 장비 조각 6개.</summary>
        public (Companion c, int shards) GearPull(Random rng)
        {
            Gems -= GearPullCost; var c = RandomOwned(rng); AddShards(c, GearPullShards); return (c, GearPullShards);
        }

        /// <summary>경험치 물약 하나: 동료 한 명에게 경험치.</summary>
        public bool UsePotion(Companion c) { if (XpPotions <= 0 || c.Level >= Companion.MaxLevel) return false; XpPotions--; c.GainXp(Data.PotionXp(Stage)); return true; }

        // 보물 동굴: 굴마다 하루 2번 (골드 굴, 수련 굴, 장비 굴은 3장부터)
        // ---------------------------------------------------------------- 무한 탑
        public int Tower;                                            // 다음에 오를 층 (0부터, 깬 층 수)
        public bool TowerOpen => Stage >= Data.TowerStage;
        /// <summary>층을 처음 깸: 보상을 주고 한 층 올라감. 기억 조각은 파티에서 별이 가장 낮은 동료에게.</summary>
        public List<(Companion c, string line)> TowerClear(int f, Random rng)
        {
            var list = new List<(Companion, string)>();
            if (f != Tower) return list;
            Tower++;
            var p = Data.TowerPrize(f);
            Gold += p.gold; Gems += p.gems; list.Add((null, $"골드 +{p.gold:N0}")); list.Add((null, $"소환석 +{p.gems}"));
            var party = PartyMembers.ToList();
            if (p.shards > 0) foreach (var c in party.OrderBy(_ => rng.Next()).Take(2)) { AddShards(c, p.shards); list.Add((c, $"{c.Name}의 장비 조각 +{p.shards}")); }
            if (p.memory > 0 && party.Count > 0) { var c = party.Where(x => x.Star < Companion.MaxStar).OrderBy(x => x.Star).ThenBy(_ => rng.Next()).FirstOrDefault() ?? party[0]; c.Memory += p.memory; list.Add((c, $"{c.Name}의 기억 조각 +{p.memory}")); }
            return list;
        }

        public long DungeonDay = -1; public readonly int[] DungeonRuns = new int[3];
        public int DungeonLeft(long day, int d) => day == DungeonDay ? Math.Max(0, Data.DungeonRunsPerDay - DungeonRuns[d]) : Data.DungeonRunsPerDay;
        public int DungeonLeft(long day) => Enumerable.Range(0, 3).Where(DungeonOpen).Sum(d => DungeonLeft(day, d));
        public bool DungeonOpen(int d) => d < 2 || GearOpen;
        public void UseDungeon(long day, int d) { if (day != DungeonDay) { DungeonDay = day; Array.Clear(DungeonRuns, 0, 3); } DungeonRuns[d]++; }
        /// <summary>A cave won: gold (골드 굴), potions (수련 굴) or shards for two of the party (장비 굴). Lines for the result screen.</summary>
        public List<(Companion c, string line)> DungeonReward(int d, Random rng)
        {
            var list = new List<(Companion, string)>();
            if (d == 0) { long g = Data.CaveGold(Stage); Gold += g; list.Add((null, $"골드 +{g:N0}")); }
            else if (d == 1) { int n = 3 + rng.Next(2) + Stage / 12; XpPotions += n; list.Add((null, $"경험치 물약 +{n}")); }
            else
            {
                var party = PartyMembers.ToList();
                foreach (var c in party.OrderBy(_ => rng.Next()).Take(2)) { int n = 3 + rng.Next(3); AddShards(c, n); list.Add((c, $"{c.Name}의 장비 조각 +{n}")); }
                Gold += 200; list.Add((null, "골드 +200"));
            }
            return list;
        }

        // 상점: 매일 바뀌는 4칸, 칸마다 하루 한 번. 물약 2칸(골드) + 장비 조각 2칸(소환석, 3장부터)
        public long ShopDay = -1; public int ShopBought;   // 산 칸 (비트)
        public List<(Companion c, int count, long gold, int gems)> ShopOffers(long day)
        {
            var rng = new Random((int)(day % 100000) * 7919 + 13); var list = new List<(Companion, int, long, int)>();
            list.Add((null, 3, 1200L, 0)); list.Add((null, 6, 2200L, 0));
            for (int i = 0; i < 2; i++) list.Add(GearOpen ? (RandomOwned(rng), 8, 0L, 200) : ((Companion)null, 10, 0L, 150));
            return list;
        }
        public bool ShopSold(long day, int i) => day == ShopDay && (ShopBought & (1 << i)) != 0;
        public bool Buy(long day, int i)
        {
            if (ShopSold(day, i)) return false;
            var o = ShopOffers(day)[i];
            if (Gold < o.gold || Gems < o.gems) return false;
            Gold -= o.gold; Gems -= o.gems;
            if (day != ShopDay) { ShopDay = day; ShopBought = 0; }
            ShopBought |= 1 << i;
            if (o.c != null) AddShards(o.c, o.count); else XpPotions += o.count;
            return true;
        }

        public bool CanEvolve(Companion c) => c.EvolveReady && Gold >= Data.EvolveGold;
        public bool Evolve(Companion c) { if (!CanEvolve(c)) return false; Gold -= Data.EvolveGold; c.Evolved = true; return true; }

        public IEnumerable<Companion> PartyMembers => Party.Where(i => i >= 0).Select(i => Roster[i]);
        public int PartyCount => Party.Count(i => i >= 0);

        public void Remove(int r) { int k = Party.IndexOf(r); if (k >= 0) Party[k] = -1; }
        public Synergies Synergy => Synergies.Of(PartyMembers.Select(c => c.Def), Seal, null);
        /// <summary>마왕 인장은 한 칸 (조각을 하나라도 되찾으면).</summary>
        public int SealSlots => KingShards > 0 ? 1 : 0;
        /// <summary>되찾은 조각 (되찾은 차례대로): 인장으로 쓸 수 있는 속성.</summary>
        public IEnumerable<Shard> Recovered => Story.ShardAfter.OrderBy(kv => kv.Key).Take(KingShards).Select(kv => kv.Value);
        public bool CanSeal(Tag t) => t.Kind == 2 && Recovered.Contains((Shard)t.Value);
        /// <summary>인장을 되찾은 조각 중 하나로 (다른 표시는 안 됨).</summary>
        public void SetSeal(Tag t) { if (CanSeal(t)) Seal = t; }
        /// <summary>옛 저장: 인장이 되찾은 조각이 아니면 마지막으로 되찾은 조각으로, 두 번째 칸은 비움.</summary>
        public void FixSeal()
        {
            Seal2 = null;
            if (KingShards <= 0) { Seal = null; return; }
            if (!Seal.HasValue || !CanSeal(Seal.Value)) Seal = new Tag(Recovered.Last());
        }
    }
}
