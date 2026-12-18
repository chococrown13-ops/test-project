// 한 판의 전투: 5 × 6 판 위에서 5 대 적 무리(웨이브). 각자 가장 가까운 적에게 사거리까지 걸어가 싸움.
// 궁극기 블록 줄 9칸, 파티 밖 마왕의 충전형 필살기.
// 고정 간격(Step)으로만 움직여서 같은 씨앗이면 같은 판이 나온다(봇 시험, 다시 보기).
using System;
using System.Collections.Generic;
using System.Linq;

namespace DemonKing.Logic
{
    public sealed class Fighter
    {
        public UnitDef Def; public int Side; public int Slot;   // side 0 = 우리, slot = 파티 자리 0-4 (블록 주인)
        public int X, Y, HomeX, HomeY, Range = 1; public float MoveT; public Fighter Aim; public bool FrontRow;   // 판 위 칸 (열 0-4, 줄 0-5: 0-2 적, 3-5 우리), 사거리 (칸)
        public float MaxHp, Hp, Atk, Def_; public float AtkTimer;
        public float Shield, BurnLeft, BurnDps, StunLeft;
        public readonly List<(SkillDef s, float cd)> Actives = new();
        public float AtkUp, DefUp, Lifesteal, Thorns, Haste = 1, CdMul = 1, HealMul = 1;
        public float UltBonus, BlockWeight = 1, TeamHeal, KillHeal;   // 고유 장비
        public SkillDef UltSkill;   // 블록으로 쓰는 궁극기 (동료가 고른 것)   // 시너지가 바꾸는 값
        public int RosterIndex = -1; public Role Role; public bool Leap;
        public readonly HashSet<string> Traits = new();   // 영웅 고유 특성 (t_영웅)
        public float TauntLeft, CoverLeft, SeedLeft, Evade, Counter, Regen; public int Swings; public bool Napped;   // 도발·대신 맞기·씨앗, 피함·반격·재생, 공격 횟수, 낮잠
        public bool Has(string hero) => Traits.Contains("t_" + hero);   // 적의 움직임 (뛰어들기는 한 번)
        public string Name; public float UltMul = 1;   // 진화한 동료는 이름과 궁극기 위력이 바뀜
        public readonly List<(string k, float v, float left)> Buffs = new();   // 잠깐 걸리는 강화·약화: 키 "atk:지휘" 처럼 능력:출처
        public int ChillStacks; public float ChillWindow;                       // 약화가 10초 안에 3번 쌓이면 동상
        public float Buff(string stat) { float t = 0; foreach (var b in Buffs) if (b.k.StartsWith(stat + ":")) t += b.v; return t; }
        public bool Alive => Hp > 0;
        public bool Front => FrontRow;   // 배치한 줄이 앞줄 (기사 특성, 방어막 궁극기)
        public float PX, PY; public int LX = -99, LY = -99;   // 자유 이동(시험): 판 위 실제 위치(칸 단위 소수). X·Y는 가장 가까운 칸 (줄·열 기술은 그대로 칸으로 셈)
    }

    /// <summary>What happened in a step, for the screen to show (numbers, flashes, cut-ins).</summary>
    public struct BattleEvent
    {
        public string Kind;     // hit, heal, shield, burn, stun, ko, skill, ult, king, wave, block
        public Fighter Src, Dst; public float Amount; public string Text; public int Chain; public Effect Eff;   // Eff: 기술의 효과 종류 (화면 이펙트용)
    }

    public sealed class Block { public int Owner; public Block(int o) { Owner = o; } }   // owner = party slot 0-4

    public sealed class Battle
    {
        public const float Step = 0.05f;
        public const int BarSize = 9;
        public static float BlockInterval = 1.4f;
        public const float TimeLimit = 90f;
        public static float LateScale = 0.06f;   // 6레벨 뒤 적이 레벨당 강해지는 정도
        public static bool FreeMove = true;   // 칸 대신 실제 위치로 걸어감 (사거리는 거리로). 2026-12-17 정식 채택. 끄면 예전 칸 규칙 (주소 grid, 봇 GRID=1)
        public const float FreeSpace = 1f;
        /// <summary>자유 이동일 때 장마다 적 배율 (1장부터 9장, 위의 1.2·1.1에 더 곱함). 보스는 체력만 한 번 더.</summary>
        public static float[] FreeChHp = { 1, 1.5f, 1, 1, 1, 1, 1, 1, 1 }, FreeChAtk = { 1, 1.2f, 1, 1, 1, 1, 1, 1, 1 }, FreeBossHp = { 1, 1.4f, 1, 1.07f, 1.1f, 1.05f, .9f, .8f, .75f };
        public static float[] FreeBossAtk = { 1, 1.1f, 1.25f, 1.3f, 1.4f, 1.6f, 1.9f, 1.3f, 1.25f };   // 보스 공격: 직접 하기(손으로 연결을 모음)가 너무 쉬운 것을 맞춤 (2026-12-18)   // 2장(동굴이 열린 뒤)부터 키워야 깸, 보스는 스펙 올린 자동 60~90%로 (봇으로 맞춤 2026-12-17)
        public static float FreeEnemyHp = 1.2f, FreeEnemyAtk = 1.1f;   // 봇으로 맞춤 (2026-12-17): 1.2·1.1에서 스펙 올린 봇 95~100%, 안 올린 봇은 3장부터 대부분 낮음   // 자유 이동: 서로 이만큼(칸)보다 가까우면 비켜 섬
        public static float SameOwnerBias = 0.5f;   // 방금 떨어진 블록과 같은 동료가 또 떨어질 확률 (연결이 생기게)

        public readonly List<Fighter> Allies = new(), Enemies = new();
        public readonly List<Block> Bar = new();
        public readonly List<BattleEvent> Events = new();
        public readonly Synergies Syn;
        public readonly (string name, int level, string[][] waves, int xp) Stage;
        public int Wave, Spawned; public float Time; public int Result;   // Result 0 진행, 1 승리, -1 패배 · Spawned: 적 무리가 나온 횟수(화면은 이것이 바뀔 때 적을 다시 그림)
        public float KingGauge; public readonly int KingShards;
        public readonly Dictionary<string, float> Dealt = new(), UltDealt = new();   // 동료별 준 피해 (밸런스 확인용)
        bool nurseKnot;   // 소소 붕대 매듭: 전투마다 한 번
        readonly HashSet<Fighter> oathUsed = new();
        readonly Dictionary<Fighter, (Fighter t, int n)> hunt = new();   // 유엘 달빛 사냥: 같은 적을 쏜 횟수
        bool fireworking;   // 제피 축포가 또 축포를 부르지 않게   // 로데른 녹슨 맹세: 전투마다 한 번
        public readonly Dictionary<string, float> Healed = new(), Taken = new();   // 동료별 치유한 양(실제로 찬 체력), 받은 피해(방어막이 막은 것 포함) · 전투 끝 순위
        bool castingUlt, countering; int hitTier; float ignoreDef;   // 맞는 소리·연출 세기: 0 보통, 1~3 궁극기 연결 수, 4 마왕
        public float TimeLeft => Math.Max(0, TimeLimit - Time);
        float blockTimer, waveDelay, secT;
        readonly Random rng;

        public float BlockEvery => BlockInterval * Data.KingPassiveBlock * (1f - Syn.Val(0));
        public bool KingReady => KingGauge >= Data.KingCharge;
        float kingMul = 1;

        float kingBonus;
        public readonly int StageIndex;   // 이야기 스테이지 번호 (던전은 -1)
        public Battle(Save save, int seed = 1, int stage = -1, (string name, int level, string[][] waves, int xp)? def = null)
        {
            rng = new Random(seed); StageIndex = def == null ? Math.Min(stage >= 0 ? stage : save.Stage, Data.Stages.Length - 1) : -1;
            Syn = save.Synergy; Stage = def ?? Data.Stages[Math.Min(stage >= 0 ? stage : save.Stage, Data.Stages.Length - 1)]; KingShards = save.KingShards;
            for (int slot = 0; slot < save.Party.Count; slot++)   // 칸 번호 그대로 (빈 칸은 -1)
            {
                int ri = save.Party[slot]; if (ri < 0) continue;
                var c = save.Roster[ri];
                var f = Make(c.Def, 0, slot, c.Scale, c.BattleSkills);   // 액티브는 고른 하나만, 패시브는 모두
                int cell = save.Cell[slot]; f.HomeX = f.X = cell % Save.Cols; f.HomeY = f.Y = 3 + cell / Save.Cols; f.FrontRow = cell / Save.Cols == 0;
                if (c.Has(GearSlot.Weapon))   // 고유 무기: 공격 + 맞는 연결 궁극기
                { f.Atk *= 1 + Data.GearStat(c.GearRank[0], c.GearPlus[0]); f.UltBonus = Data.GearUltBonus(c.GearRank[0]); }
                if (c.Has(GearSlot.Charm))    // 고유 장신구: 체력·방어 + 특수 효과
                {
                    float st = Data.GearStat(c.GearRank[1], c.GearPlus[1]); f.MaxHp *= 1 + st; f.Hp = f.MaxHp; f.Def_ *= 1 + st / 2;
                    var e = c.GearOf(GearSlot.Charm).Effect; float v = Data.GearEffectValue(e, c.GearRank[1]);
                    switch (e)
                    {
                        case GearEffect.StartShield: f.Shield += f.MaxHp * v; break;
                        case GearEffect.Thorns: f.Thorns += v; break;
                        case GearEffect.Haste: f.Haste *= 1 + v; break;
                        case GearEffect.BlockBias: f.BlockWeight += v; break;
                        case GearEffect.KingCharge: kingBonus += v; break;
                        case GearEffect.TeamHeal: f.TeamHeal = v; break;
                        case GearEffect.KillHeal: f.KillHeal = v; break;
                        case GearEffect.Lifesteal: f.Lifesteal += v; break;
                    }
                }
                f.Atk *= Data.AllyAtk; f.MaxHp *= Data.AllyHp; f.Hp = f.MaxHp;
                f.UltSkill = c.UltChoice;
                f.RosterIndex = ri; f.Name = c.Name; if (c.Evolved) f.UltMul = Data.EvolveUltMul; Allies.Add(f);
            }
            foreach (var b in Allies.Where(a => a.Has("bard")).ToList()) foreach (var a in Allies.Where(a => a.HomeY == b.HomeY)) a.Haste *= 1.1f;   // 리라 연주: 같은 줄
            foreach (var b in Allies.Where(a => a.Has("baker")).ToList()) foreach (var a in Allies.Where(a => Math.Abs(a.HomeX - b.HomeX) <= 1 && Math.Abs(a.HomeY - b.HomeY) <= 1)) { a.MaxHp *= 1.08f; a.Hp = a.MaxHp; }   // 모모 든든한 아침: 둘레 3×3
            foreach (var b in Allies.Where(a => a.Has("astro")).ToList()) { var lucky = Allies[rng.Next(Allies.Count)]; lucky.Atk *= 1.15f; Events.Add(new BattleEvent { Kind = "buff", Dst = lucky, Text = "별점 좋음" }); }   // 오브린 오늘의 별점
            foreach (var b in Allies.Where(a => a.Has("snowpriest")).ToList()) foreach (var a in Allies.Where(a => a.FrontRow)) { float sh = a.MaxHp * .1f; a.Shield += sh; }   // 에이라 서리 장막: 앞줄 방어막
            kingBonus += Data.ThroneCharge * save.Facility[3]; kingMul = 1 + Data.ThronePower * save.Facility[3];   // 마왕성 옥좌
            KingGauge = Math.Min(Data.KingCharge, Data.KingStart + kingBonus);
            SpawnWave();
        }

        Fighter Make(UnitDef d, int side, int slot, float scale, IEnumerable<SkillDef> skills)
        {
            var f = new Fighter { Name = d.Name, Def = d, Side = side, Slot = slot, MaxHp = d.Hp * scale, Atk = d.Atk * scale, Def_ = d.Def * scale, Range = Data.RangeOf(d) };
            if (FreeMove && side == 1) { f.MaxHp *= FreeEnemyHp; f.Atk *= FreeEnemyAtk; }   // 자유 이동: 뒷줄도 막힘 없이 싸우러 가서 우리가 세짐 → 적을 조금 세게
            f.Hp = f.MaxHp; f.AtkTimer = (float)rng.NextDouble() * d.AtkInterval;
            if (side == 0 && Syn != null)   // 아군에게 시너지
            {
                f.DefUp += Syn.Val(3);                         // 인간
                if (d.Ranged) f.AtkUp += Syn.Val(4);           // 엘프
                if (!d.Ranged) f.AtkUp += Syn.Val(7);          // 전사
                f.AtkUp += Syn.Val(11);                        // 도적
                f.Haste *= 1 + Syn.Val(5);                     // 짐승
                if (d.Ranged) f.Haste *= 1 + Syn.Val(8);       // 궁수
                f.CdMul = 1 - Syn.Val(9);                      // 마법사
                f.HealMul += Syn.Val(6) + Syn.Val(10);         // 정령, 사제
                f.Lifesteal += Syn.Val(13);                    // 그림자
                if (Syn.Truce) { f.AtkUp += .08f; f.DefUp += .08f; }
            }
            foreach (var s in skills)
            {
                if (!s.Passive) { f.Actives.Add((s, s.Cooldown * f.CdMul * (0.5f + 0.3f * (float)rng.NextDouble()))); continue; }
                switch (s.Effect)
                {
                    case Effect.AtkUp: f.AtkUp += s.Power; break;
                    case Effect.DefUp: f.DefUp += s.Power; break;
                    case Effect.Lifesteal: f.Lifesteal += s.Power; break;
                    case Effect.Thorns: f.Thorns += s.Power; break;
                    case Effect.Trait: f.Traits.Add(s.Id); break;
                    case Effect.Evade: f.Evade += s.Power; break;
                    case Effect.Counter: f.Counter += s.Power; break;
                    case Effect.Haste: f.Haste *= 1 + s.Power; break;
                    case Effect.Regen: f.Regen += s.Power; break;
                }
            }
            return f;
        }

        void SpawnWave()
        {
            foreach (var a in Allies.Where(a => a.Alive && a.Has("courier"))) AddBuff(a, "spd:배달", .4f, 3f, "빠른 배달");   // 카이렌: 무리마다 처음 3초
            Enemies.Clear(); Spawned++;
            var ids = Stage.waves[Wave];
            float scale = 1f + (Math.Min(Stage.level, 6) - 1) * 0.12f + Math.Max(0, Stage.level - 6) * LateScale;   // 3장부터는 완만하게 (동료는 레벨당 +2%라)
            foreach (var a in Allies.Where(a => a.Alive)) { a.X = a.HomeX; a.Y = a.HomeY; a.PX = a.X; a.PY = a.Y; a.LX = a.X; a.LY = a.Y; a.Aim = null; a.MoveT = 0; a.Leap = a.Has("imp"); }   // 새 무리 앞에서 제자리로 (핌은 다시 숨어들기)
            var cells = EnemyCells(ids);
            for (int i = 0; i < ids.Length; i++)
            {
                var d = Data.Enemies[Id(ids[i])];
                var sk = Data.EnemySkills.TryGetValue(d.Id, out var list) ? list : new SkillDef[0];
                var e = Make(d, 1, i, scale, sk);
                (e.X, e.Y) = cells[i]; e.Role = Data.RoleOf(d.Id); e.Leap = e.Role == Role.Dive;
                e.HomeX = e.X; e.HomeY = e.Y; e.FrontRow = !d.Ranged;
                e.MaxHp *= Data.EnemyHpMul; e.Hp = e.MaxHp; e.Atk *= Data.EnemyAtkMul; if (e.Role == Role.Dive) e.Atk *= Data.DiveAtk; else if (e.Role == Role.Backline) e.Atk *= Data.BacklineAtk;
                bool tower = Stage.name.StartsWith("탑 ");   // 무한 탑: 3장부터 같은 벽, 강적 무리도 같게
                if (StageIndex >= Data.WallFrom || tower) { e.MaxHp *= Data.WallHp; e.Hp = e.MaxHp; e.Atk *= Data.WallAtk; }   // 3장부터: 처음 깬 그대로면 버겁고, 스펙을 올리면 깨짐
                if (Wave == Stage.waves.Length - 1 && Stage.name.Contains("(보스)")) { bool tut = Stage.level <= Data.TutorialStages; e.Atk *= tut ? Data.BossAtk * .9f : Data.BossAtk; e.MaxHp *= tut ? Data.BossHp * .9f : StageIndex >= 0 && StageIndex < Data.WallFrom ? Data.BossHp * Data.EarlyBossHp : StageIndex >= Data.LateFrom ? Data.BossHp * Data.LateBossHp : Data.BossHp; e.Hp = e.MaxHp; }   // 장 보스 무리: 고유 궁극기 없이도 깰 수 있게
                if (Wave == Stage.waves.Length - 1 && Stage.name.Contains("(강적)") && (StageIndex >= Data.EliteFrom || tower)) { e.MaxHp *= Data.EliteHp; e.Hp = e.MaxHp; }
                if (FreeMove && StageIndex >= 0) { int ch = Math.Min(Data.ChapterOf(StageIndex), FreeChHp.Length - 1); e.MaxHp *= FreeChHp[ch]; e.Atk *= FreeChAtk[ch]; if (Wave == Stage.waves.Length - 1 && Stage.name.Contains("(보스)")) { e.MaxHp *= FreeBossHp[ch]; e.Atk *= FreeBossAtk[ch]; } e.Hp = e.MaxHp; }   // 자유 이동: 장마다 더 맞춤 (2장부터 동굴로 키워야 깸)
                if (Syn.Val(12) > 0) e.Haste *= 1 - Syn.Val(12);   // 서리: 적 공격 속도
                Enemies.Add(e);
            }
            Events.Add(new BattleEvent { Kind = "wave", Text = $"{Wave + 1} / {Stage.waves.Length}" });
        }

        /// <summary>적 이름 뒤 "@열"이면 그 열에 섬 (탑 층처럼 배치를 정한 판).</summary>
        public static string Id(string s) { int at = s.IndexOf('@'); return at < 0 ? s : s[..at]; }

        /// <summary>적 무리가 서는 칸 (편성 화면 미리 보기도 같은 것을 씀). 근접은 1줄, 원거리는 0줄, 가운데 열부터. 넘치면 2줄. "@열"은 그 열 먼저.</summary>
        public static (int x, int y)[] EnemyCells(string[] ids)
        {
            int[] order = { 2, 1, 3, 0, 4 }; int nMelee = 0, nRanged = 0;
            var cells = new (int x, int y)[ids.Length]; var used = new HashSet<(int, int)>();
            for (int i = 0; i < ids.Length; i++)   // 열을 정한 적부터
            {
                int at = ids[i].IndexOf('@'); if (at < 0) continue;
                var d = Data.Enemies[Id(ids[i])]; int x = int.Parse(ids[i][(at + 1)..]), y = d.Ranged ? 0 : 1;
                while (used.Contains((x, y)) && y < 2) y++;
                cells[i] = (x, y); used.Add((x, y));
            }
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i].IndexOf('@') >= 0) continue;
                var d = Data.Enemies[ids[i]];
                int k = d.Ranged ? nRanged++ : nMelee++;
                int x = order[k % 5], y = d.Ranged ? 0 : 1;
                int guard = 0; while (used.Contains((x, y)) && guard++ < 15) { x = (x + 1) % 5; if (x == order[k % 5]) y = 2; }
                cells[i] = (x, y); used.Add((x, y));
            }
            return cells;
        }

        // ------------------------------------------------------------------ the clock
        public void Tick()
        {
            if (Result != 0) return;
            Time += Step;
            KingGauge = Math.Min(Data.KingCharge, KingGauge + Step * (KingShards >= 4 ? 1.2f : 1f));   // 웨이브 사이에도 찬다. 폭풍 조각: 20% 빨리
            if (waveDelay > 0) { waveDelay -= Step; if (waveDelay <= 0) SpawnWave(); return; }

            blockTimer += Step;
            if (blockTimer >= BlockEvery && Bar.Count < BarSize)
            {
                blockTimer = 0;
                var alive = Allies.Where(a => a.Alive).ToList();
                if (alive.Count > 0)
                {
                    float tw = alive.Sum(a => a.BlockWeight), pick = (float)rng.NextDouble() * tw; int owner = alive[^1].Slot;
                    foreach (var a in alive) { pick -= a.BlockWeight; if (pick <= 0) { owner = a.Slot; break; } }
                    if (Bar.Count > 0 && rng.NextDouble() < SameOwnerBias && alive.Any(a => a.Slot == Bar[^1].Owner)) owner = Bar[^1].Owner;
                    Bar.Add(new Block(owner)); Events.Add(new BattleEvent { Kind = "block" });
                }
            }

            secT += Step;
            if (secT >= 1f)
            {
                secT -= 1f;
                foreach (var a in Allies.Where(a => a.Alive))
                {
                    if (a.Regen > 0) Mend(a, a.MaxHp * a.Regen, false, a);
                    { var sp = Allies.FirstOrDefault(m => m.Alive && m.Has("sprite") && Near(m, a)); if (sp != null) Mend(a, a.MaxHp * .01f, false, sp); }   // 모아 새싹 바닥
                }
            }
            foreach (var f in Allies.Concat(Enemies).ToList()) Act(f);

            if (Enemies.All(e => !e.Alive))
            {
                if (Wave + 1 >= Stage.waves.Length) Result = 1;
                else { Wave++; waveDelay = 1.6f; foreach (var a in Allies.Where(a => a.Alive)) { a.X = a.HomeX; a.Y = a.HomeY; a.PX = a.X; a.PY = a.Y; a.LX = a.X; a.LY = a.Y; a.Aim = null; } Events.Add(new BattleEvent { Kind = "cleared" }); }   // 다음 무리까지: 파티가 앞으로 나아가는 시간
            }
            if (Allies.All(a => !a.Alive) || Time >= TimeLimit) Result = -1;
        }

        void Act(Fighter f)
        {
            if (!f.Alive) return;
            if (f.BurnLeft > 0)
            {
                f.BurnLeft -= Step;
                Hurt(null, f, f.BurnDps * Step, "burn", true);
                if (!f.Alive) return;
            }
            for (int i = f.Buffs.Count - 1; i >= 0; i--) { var b = f.Buffs[i]; b.left -= Step; if (b.left <= 0) f.Buffs.RemoveAt(i); else f.Buffs[i] = b; }
            if (f.ChillWindow > 0 && (f.ChillWindow -= Step) <= 0) f.ChillStacks = 0;
            if (f.TauntLeft > 0) f.TauntLeft -= Step;
            if (f.CoverLeft > 0) f.CoverLeft -= Step;
            if (f.SeedLeft > 0) f.SeedLeft -= Step;
            if (f.StunLeft > 0) { f.StunLeft -= Step; return; }
            if (FreeMove && (f.X != f.LX || f.Y != f.LY)) { f.PX = f.X; f.PY = f.Y; f.LX = f.X; f.LY = f.Y; }   // 다른 규칙(제자리, 밀기, 뛰어들기)이 칸을 옮겼으면 거기서 다시
            var aim = AimAt(f);
            bool inRange = aim != null && (FreeMove ? FreeDist(f, aim) <= f.Range + .45f : Dist(f, aim) <= f.Range);
            for (int i = 0; i < f.Actives.Count; i++)
            {
                var (s, cd) = f.Actives[i];
                cd -= Step;
                bool support = s.Effect == Effect.Heal || s.Effect == Effect.HealAll || s.Effect == Effect.Shield;
                if (cd <= 0 && aim != null && (support || inRange))
                {
                    Cast(f, s, 1f, "skill");
                    cd = s.Cooldown * f.CdMul; f.AtkTimer = 0;
                    f.Actives[i] = (s, cd);
                    return;
                }
                f.Actives[i] = (s, cd);
            }
            if (aim == null) return;
            if (!inRange && f.Leap) { f.Leap = false; if (LeapTo(f, aim)) return; }   // 뛰어드는 적: 첫걸음에 노린 동료 옆으로
            if (!inRange && FreeMove)   // 자유 이동: 노린 적 쪽으로 곧장 걸어감 (한 칸 0.35초와 같은 빠르기)
            {
                float sp = Step / Data.MoveEvery * f.Haste * (1 + f.Buff("spd")) / (1 + f.Buff("slow"));
                float dx = aim.PX - f.PX, dy = aim.PY - f.PY, d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d > 1e-3f) { f.PX += dx / d * Math.Min(sp, d); f.PY += dy / d * Math.Min(sp, d); }
                Settle(f);
                f.AtkTimer = Math.Min(f.AtkTimer + Step, f.Def.AtkInterval * .6f);
                return;
            }
            if (FreeMove) Settle(f);   // 싸우는 중에도 겹치면 살짝 비켜 섬
            if (!inRange)   // 사거리 밖: 한 칸씩 다가감
            {
                f.MoveT += Step;
                if (f.MoveT >= Data.MoveEvery / (f.Haste * (1 + f.Buff("spd"))) * (1 + f.Buff("slow"))) { f.MoveT = 0; StepToward(f, aim); }
                f.AtkTimer = Math.Min(f.AtkTimer + Step, f.Def.AtkInterval * .6f);   // 다가가는 동안 첫 공격 준비
                return;
            }
            f.AtkTimer += Step;
            if (f.AtkTimer >= f.Def.AtkInterval / (f.Haste * (1 + f.Buff("spd"))) * (1 + f.Buff("slow")))
            {
                f.AtkTimer = 0; f.Swings++;
                var t = aim;
                float pw = 1f;
                if (f.Has("elf")) { if (rng.NextDouble() < .1) { Events.Add(new BattleEvent { Kind = "miss", Dst = t, Src = f, Text = "빗나감" }); return; } if (rng.NextDouble() < .2) pw = 2f; }   // 실비엔: 백발백중(자칭)
                bool burning = t.BurnLeft > 0;
                if (f.Has("moonhunter")) { hunt.TryGetValue(f, out var h); int hn = h.t == t ? Math.Min(5, h.n + 1) : 0; hunt[f] = (t, hn); pw *= 1 + .05f * hn; }   // 유엘: 달빛 사냥
                if (f.Has("butler") && f.Swings % 4 == 0) ignoreDef = 1f;                                                     // 노크트: 열쇠 꾸러미
                Hurt(f, t, Damage(f, t, pw), "hit"); ignoreDef = 0;
                if (f.Side == 0 && Syn.Fire2 && t.Alive) Ignite(t, f.Atk * Syn.Val(2), 2f);
                if (f.Has("captain") && burning && t.Alive) t.BurnLeft = Math.Min(6f, t.BurnLeft + 1f);                         // 이그나: 불씨
                if (f.Has("dwarf") && t.Alive) { int n = (int)Math.Round(-t.Buffs.Where(b => b.k == "def:수리비").Sum(b => b.v) / .08f); AddBuff(t, "def:수리비", -.08f * Math.Min(3, n + 1), 99f); }   // 둠바르: 수리비
                if (f.Has("skel") && t.Alive) AddBuff(t, "def:뼈화살", -.1f, 3f);                                                  // 본디: 뼈 화살
                if (f.Has("pickpocket") && t.Alive && rng.NextDouble() < .15) Steal(f, t);                                          // 네리: 별 줍기
                if (f.Has("petal")) { var n3 = Foes(f).Where(e => e.Alive && e != t && Near(e, t)).OrderBy(e => D(e, t)).FirstOrDefault(); if (n3 != null) Hurt(f, n3, Damage(f, n3, .3f), "hit"); }   // 페나: 꽃가루
                if (f.Has("dew") && t.Alive && rng.NextDouble() < .2) AddBuff(t, "slow:이슬", .2f, 2f, "느려짐");                     // 아롤: 아침 이슬
                if (f.Has("flamedancer") && burning && t.Alive) Hurt(f, t, Damage(f, t, .3f), "hit");                          // 레아나: 불꽃 검무
                if (f.Has("candy") && t.Alive && rng.NextDouble() < .12 && Stun(t, 1f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t });   // 니벨: 솜사탕 구름
                if (f.Has("acrobat") && f.Swings % 3 == 0 && t.Alive) Hurt(f, t, Damage(f, t, 1f), "hit");                          // 티엘라: 공중제비
                if (f.Has("breeze")) AddBuff(f, "spd:순풍", .02f * Math.Min(10, f.Swings), 99f);                                     // 휘리: 순풍
                if (f.Has("elder") && t.Alive) AddBuff(t, "slow:서리숨결", .1f, 4f);                                               // 엘레시아: 서리 숨결
                if (f.Has("angel") && f.Swings % 3 == 0) { var n2 = Foes(f).Where(e => e.Alive && e != t).OrderBy(e => D(e, t)).FirstOrDefault(); if (n2 != null) Hurt(f, n2, Damage(f, n2, .5f), "hit"); }   // 루첼: 튕기는 번개
            }
        }

        // ------------------------------------------------------------------ targets and numbers
        List<Fighter> Foes(Fighter f) => f.Side == 0 ? Enemies : Allies;
        List<Fighter> Friends(Fighter f) => f.Side == 0 ? Allies : Enemies;

        Fighter PickTarget(Fighter f) => AimAt(f);

        // ------------------------------------------------------------------ the board
        public const int BoardW = 5, BoardH = 6;
        public static int Dist(Fighter a, Fighter b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        // 자유 이동 2단계: 칸 대신 실제 위치로 '같은 줄 · 같은 열 · 둘레 · 거리'를 봄 (꺼져 있으면 예전 칸 그대로)
        public static float D(Fighter a, Fighter b) => FreeMove ? FreeDist(a, b) : Dist(a, b);
        public static bool SameRow(Fighter a, Fighter b) => FreeMove ? Math.Abs(a.PY - b.PY) < .5f : a.Y == b.Y;
        public static bool SameCol(Fighter a, Fighter b) => FreeMove ? Math.Abs(a.PX - b.PX) < .5f : a.X == b.X;
        public static bool Near(Fighter a, Fighter b) => FreeMove ? FreeDist(a, b) <= 1.5f : Dist(a, b) <= 1;   // 둘레 한 칸 (대각선 포함)
        // 연결 보너스 '퍼짐'으로 넓어진 범위: 줄·열은 양옆 한 줄씩 더, 3×3은 5×5
        public static bool RowNear(Fighter a, Fighter b) => FreeMove ? Math.Abs(a.PY - b.PY) < 1.5f : Math.Abs(a.Y - b.Y) <= 1;
        public static bool ColNear(Fighter a, Fighter b) => FreeMove ? Math.Abs(a.PX - b.PX) < 1.5f : Math.Abs(a.X - b.X) <= 1;
        public static bool Near2(Fighter a, Fighter b) => FreeMove ? FreeDist(a, b) <= 2.5f : Dist(a, b) <= 2;
        public static float FreeDist(Fighter a, Fighter b) { float dx = a.PX - b.PX, dy = a.PY - b.PY; return (float)Math.Sqrt(dx * dx + dy * dy); }
        /// <summary>자유 이동: 가까운 다른 캐릭터에게서 비켜 서고 판 밖으로 안 나가게, 그리고 가장 가까운 칸을 X·Y로</summary>
        void Settle(Fighter f)
        {
            foreach (var o in Allies.Concat(Enemies))
            {
                if (o == f || !o.Alive) continue;
                float dx = f.PX - o.PX, dy = f.PY - o.PY, d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d >= FreeSpace) continue;
                if (d < 1e-3f) { dx = f.Slot % 2 == 0 ? .3f : -.3f; dy = 0; d = .3f; }   // 딱 겹침: 정해진 쪽으로 (같은 씨앗이면 같은 판)
                float push = (FreeSpace - d) * .5f;
                f.PX += dx / d * push; f.PY += dy / d * push;
            }
            f.PX = Math.Clamp(f.PX, -.2f, BoardW - .8f); f.PY = Math.Clamp(f.PY, -.2f, BoardH - .8f);
            f.X = Math.Clamp((int)Math.Round(f.PX), 0, BoardW - 1); f.Y = Math.Clamp((int)Math.Round(f.PY), 0, BoardH - 1); f.LX = f.X; f.LY = f.Y;
        }
        bool Occupied(int x, int y) => Allies.Concat(Enemies).Any(u => u.Alive && u.X == x && u.Y == y);

        /// <summary>노리는 적: 살아 있으면 그대로, 아니면 가장 가까운 적 (같으면 같은 열에 가까운 쪽, 체력 적은 쪽).</summary>
        Fighter AimAt(Fighter f)
        {
            if (f.Aim != null && f.Aim.Alive && Foes(f).Contains(f.Aim))
            {
                if (f.Side != 0) { var tk = Allies.Where(a => a.Alive && a.TauntLeft > 0).OrderBy(a => D(f, a)).FirstOrDefault(); return tk ?? f.Aim; }
                var near = Foes(f).Where(e => e.Alive).OrderBy(e => D(f, e)).First();   // 우리 편: 훨씬 가까이 온 적(뛰어든 적)이 있으면 그쪽으로
                if (D(f, near) <= D(f, f.Aim) - 2) f.Aim = near;
                return f.Aim;
            }
            if (f.Side == 1) { var tk = Allies.Where(a => a.Alive && a.TauntLeft > 0).OrderBy(a => D(f, a)).FirstOrDefault(); if (tk != null) return f.Aim = tk; }   // 도발
            if (f.Side == 0 && (f.Has("wolf") || f.Leap)) return f.Aim = Enemies.Where(e => e.Alive).OrderBy(e => e.Hp).FirstOrDefault();   // 가르 사냥감, 핌 숨어들기
            if (f.Role != Role.None)   // 뛰어드는 적, 뒷줄 노리는 적: 가장 뒷줄 동료 (같으면 가까운 열)
                return f.Aim = Foes(f).Where(e => e.Alive).OrderByDescending(e => e.Y).ThenBy(e => Math.Abs(e.X - f.X)).FirstOrDefault();
            f.Aim = Foes(f).Where(e => e.Alive).OrderBy(e => FreeMove ? (float)Math.Round(FreeDist(f, e) * 2) / 2 : Dist(f, e)).ThenBy(e => Math.Abs(e.X - f.X)).ThenBy(e => e.Hp).FirstOrDefault();
            return f.Aim;
        }

        /// <summary>노린 동료 둘레의 빈 칸으로 뛰어듦 (뒤쪽 칸 먼저).</summary>
        bool LeapTo(Fighter f, Fighter t)
        {
            int back = f.Side == 1 ? 1 : -1;   // 노린 쪽의 뒤
            var spot = new[] { (0, 1), (-1, 0), (1, 0), (-1, 1), (1, 1), (0, -1), (-1, -1), (1, -1) }
                .Select(o => (x: t.X + o.Item1, y: t.Y + o.Item2 * back))
                .FirstOrDefault(c => c.x >= 0 && c.y >= 0 && c.x < BoardW && c.y < BoardH && !Occupied(c.x, c.y));
            if (spot == default) return false;
            f.X = spot.x; f.Y = spot.y; f.AtkTimer = f.Def.AtkInterval * .5f;
            Events.Add(new BattleEvent { Kind = "skill", Src = f, Text = f.Side == 0 ? "숨어들기" : "뛰어들기", Eff = Effect.Strike });
            return true;
        }

        /// <summary>한 칸 다가감: 빈 이웃 칸 중 목표와의 거리가 가장 줄어드는 곳 (못 줄이면 거리가 같은 칸으로 돌아감).</summary>
        void StepToward(Fighter f, Fighter t)
        {
            int d0 = Dist(f, t); float e0 = (f.X - t.X) * (f.X - t.X) + (f.Y - t.Y) * (f.Y - t.Y);
            int bx = -1, by = -1, bd = d0; float be = e0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = f.X + dx, y = f.Y + dy;
                    if ((dx == 0 && dy == 0) || x < 0 || y < 0 || x >= BoardW || y >= BoardH || Occupied(x, y)) continue;
                    int d = Math.Max(Math.Abs(x - t.X), Math.Abs(y - t.Y)); float e = (x - t.X) * (x - t.X) + (y - t.Y) * (y - t.Y) + (dx != 0 && dy != 0 ? .1f : 0);
                    if (d < bd || (d == bd && e < be - .01f)) { bd = d; be = e; bx = x; by = y; }
                }
            if (bx >= 0) { f.X = bx; f.Y = by; }
        }

        float Damage(Fighter src, Fighter dst, float power)
        {
            float atk = src.Atk * Math.Max(0.1f, 1 + src.AtkUp + src.Buff("atk"));
            float def = dst.Def_ * Math.Max(0f, 1 + dst.DefUp + dst.Buff("def"));
            if (src.Side == 0) def *= 1 - Syn.Val(15);                                  // 공허 특성: 방어 무시
            if (src.Has("lantern") && dst.Hp < dst.MaxHp * .3f) atk *= 1.25f;
            if (src.Has("librarian") && castingUlt) atk *= 1.15f;
            if (src.Has("nebula") && Foes(src).Count(e => e.Alive) >= 3) atk *= 1.15f;       // 샤이라: 별먼지                           // 델린: 금서 낭독                 // 벨리스: 등불 그림자
            if (src.Has("orchard") && dst.Hp > dst.MaxHp * .7f) atk *= 1.2f;                   // 하넬: 첫 화살
            if (src.Has("porter") && src.Hp < src.MaxHp * .5f) atk *= 1.2f;                   // 토르벤: 짐 메기
            if (src.Has("fox") && (dst.StunLeft > 0 || dst.Buff("slow") > 0)) atk *= 1.15f;   // 설이: 눈꽃 꼬리
            if (src.Has("cartographer")) def *= .85f;                                   // 아스텔: 별 지도
            if (src.Has("sword")) def *= .7f;                                           // 블레이아: 성검
            def *= 1 - ignoreDef;                                                       // 방어 무시 궁극기
            if (dst.Has("guard")) def *= 1 + Math.Min(.3f, .06f * (int)(Time / 10));     // 브로크: 야근
            if (src.Side == 0 && !src.Has("general") && Allies.Any(g => g.Alive && g.Has("general") && g.HomeX == src.HomeX && g.HomeY < src.HomeY)) atk *= 1.1f;   // 모르가: 군기
            float d = atk * power * 60f / (60f + def);
            if (dst.Side == 0 && dst.Front) d *= 1 - Syn.Val(1);
            if (dst.Side == 0 && Guarded(dst)) d *= 1 - Data.GuardCut;                  // 기사 보호: 같은 열 앞에 기사
            if (dst.Has("mossrock")) d *= .9f;                                          // 그론: 이끼 갑옷
            if (src.Side == 0 && dst.BurnLeft > 0 && KingShards >= 1) d *= 1.10f;   // 불꽃 조각: 화상 걸린 적에게 +10%
            if (dst.Side == 0 && KingShards >= 2) d *= .95f;                            // 서리 조각: 파티가 받는 피해 −5%
            return d * (0.92f + 0.16f * (float)rng.NextDouble());
        }

        /// <summary>편성 때 같은 열 앞쪽 칸에 살아 있는 기사가 있음 (기사 자신은 아님).</summary>
        public bool Guarded(Fighter f) => f.Side == 0 && f.Def.Job != Job.Knight && Allies.Any(k => k.Alive && k.Def.Job == Job.Knight && k.HomeX == f.HomeX && k.HomeY < f.HomeY);

        void Hurt(Fighter src, Fighter dst, float amount, string kind, bool dot = false)
        {
            if (!dst.Alive) return;
            if (src != null && !dot && src.Side != dst.Side)
            {
                float ev = dst.Evade + (dst.Has("cat") ? .15f : 0) + (dst.Has("ghost") && dst.Hp < dst.MaxHp * .5f ? .3f : 0);
                if (ev > 0 && rng.NextDouble() < ev)   // 피함 (미야는 바로 반격)
                {
                    Events.Add(new BattleEvent { Kind = "miss", Dst = dst, Src = src, Text = "피함" });
                    if (dst.Has("cat") && src.Alive && !countering) { countering = true; Hurt(dst, src, Damage(dst, src, 1f), "hit"); countering = false; }
                    return;
                }
                if (!src.Def.Ranged && !countering && src.Alive && !castingUlt)
                {
                    bool block = dst.Has("veteran") && rng.NextDouble() < .2;          // 베른: 받아치기 (막고 반격)
                    if (block || (dst.Counter > 0 && rng.NextDouble() < dst.Counter))
                    {
                        if (block) { Events.Add(new BattleEvent { Kind = "miss", Dst = dst, Src = src, Text = "받아치기" }); }
                        countering = true; Hurt(dst, src, Damage(dst, src, 1f), "hit"); countering = false;
                        if (block) return;
                    }
                }
                if (dst.Side == 0 && !dst.Has("guard"))   // 브로크 철벽 3연결: 동료 피해 30%를 대신 받음
                {
                    var cov = Allies.FirstOrDefault(a => a.Alive && a.CoverLeft > 0 && a != dst);
                    if (cov != null) { var part = amount * .3f; amount -= part; Hurt(null, cov, part, "hit", true); }
                }
            }
            if (dst.Side == 0) Add(Taken, dst, amount);
            if (dst.Shield > 0) { var a = Math.Min(dst.Shield, amount); dst.Shield -= a; amount -= a; }
            dst.Hp -= amount;
            if (src != null && src.Side == 0) { Dealt.TryGetValue(src.Def.Id, out var x); Dealt[src.Def.Id] = x + amount; if (castingUlt) { UltDealt.TryGetValue(src.Def.Id, out var y); UltDealt[src.Def.Id] = y + amount; } }
            Events.Add(new BattleEvent { Kind = kind, Src = src, Dst = dst, Amount = amount, Chain = hitTier });
            if (src != null && !dot)
            {
                if (src.Lifesteal > 0) Mend(src, amount * src.Lifesteal, false, src);
                if (dst.Thorns > 0 && !src.Def.Ranged && src.Alive) { src.Hp -= amount * dst.Thorns; if (src.Hp <= 0) Ko(src); }
                if (dst.Has("salamander") && !src.Def.Ranged && src.Alive) Ignite(src, dst.Atk * .3f, 2f);   // 살반: 불씨 방패
                if (dst.Has("badger") && dst.Alive) { int bn = (int)Math.Round(dst.Buffs.Where(b => b.k == "atk:근성").Sum(b => b.v) / .03f); AddBuff(dst, "atk:근성", .03f * Math.Min(10, bn + 1), 99f); }   // 도란: 버티는 근성
                if (dst.Has("glacier") && !src.Def.Ranged && src.Alive) AddBuff(src, "slow:얼음방패", .2f, 2f);   // 솔베: 얼음 방패
                if (dst.Has("hedgehog") && !src.Def.Ranged && src.Alive && dst.Alive) { src.Hp -= dst.Atk * .4f; if (src.Hp <= 0) Ko(src); }   // 밀로: 약초 가시
            }
            if (dst.Hp <= 0 && dst.SeedLeft > 0) { dst.Hp = dst.MaxHp * .2f; foreach (var a in Allies) a.SeedLeft = 0; Events.Add(new BattleEvent { Kind = "heal", Dst = dst, Amount = dst.Hp }); }   // 모아 씨앗: 한 명 버팀
            if (dst.Alive && dst.Has("armor") && dst.Hp < dst.MaxHp * .5f && oathUsed.Add(dst)) AddBuff(dst, "def:맹세", .3f, 5f, "맹세");   // 로데른: 녹슨 맹세
            if (dst.Alive && dst.Has("bear") && !dst.Napped && dst.Hp < dst.MaxHp * .3f) { dst.Napped = true; dst.StunLeft = 2f; Mend(dst, dst.MaxHp * .3f, true, dst); Events.Add(new BattleEvent { Kind = "debuff", Dst = dst, Text = "쿨쿨" }); }   // 우르: 낮잠
            if (dst.Hp <= 0 && dst.Side == 0 && !nurseKnot && Allies.Any(n => n.Alive && n.Has("nurse")))   // 소소: 붕대 매듭
            { nurseKnot = true; dst.Hp = 1; Events.Add(new BattleEvent { Kind = "buff", Dst = dst, Text = "붕대 매듭" }); }
            if (dst.Hp <= 0) { Ko(dst); if (src != null && src.Alive && src.KillHeal > 0) Mend(src, src.MaxHp * src.KillHeal, true, src); if (src != null && src.Alive && src.Has("wolf")) { Mend(src, src.MaxHp * .15f, true, src); src.Aim = null; } }
            if (dst.Hp <= 0 && src != null && src.Alive && src.Has("firework") && !fireworking)   // 제피: 축포
            { fireworking = true; foreach (var e in Foes(src).Where(e => e.Alive && e != dst && Near(e, dst)).ToList()) Hurt(src, e, Damage(src, e, .5f), "hit"); fireworking = false; }
            if (dst.Hp <= 0 && src != null && src.Alive && src.Side == 0 && src.Has("squirrel") && rng.NextDouble() < .5) AddBlocks(src.Slot, 1);   // 세릴: 도토리 비축
        }

        void Ko(Fighter f)
        {
            if (f.Hp > 0) return;
            f.Hp = 0; f.Shield = 0; f.BurnLeft = 0;
            Events.Add(new BattleEvent { Kind = "ko", Dst = f });
        }

        static void Add(Dictionary<string, float> d, Fighter f, float v) { if (f == null || f.Side != 0 || v <= 0) return; d.TryGetValue(f.Def.Id, out var x); d[f.Def.Id] = x + v; }

        /// <summary>체력 회복. by: 치유한 동료 (치유량 순위에 들어감, null이면 안 셈: 마왕 등)</summary>
        void Mend(Fighter f, float amount, bool show = true, Fighter by = null)
        {
            amount *= f.HealMul;
            if (!f.Alive) return;
            float before = f.Hp; f.Hp = Math.Min(f.MaxHp, f.Hp + amount);
            Add(Healed, by, f.Hp - before);
            if (by != null && by.Has("spring") && f.Alive) AddBuff(f, "def:샘물", .15f, 2f);   // 이엔: 맑은 샘
            if (by != null && by.Has("chime") && f.Alive) AddBuff(f, "spd:종소리", .15f, 3f);   // 펠린: 바람 종
            if (by != null && by.Has("moonshade") && f.Alive) f.Shield += amount * .3f;        // 뮤리: 그림자 달
            if (show) Events.Add(new BattleEvent { Kind = "heal", Dst = f, Amount = f.Hp - before });
        }

        /// <summary>짧은 기절. 보스는 절반만.</summary>
        bool Stun(Fighter t, float secs)
        {
            if (!t.Alive) return false;
            if (t.Def.Id == "golem" || t.Def.Id.StartsWith("boss")) secs *= 0.5f;   // 보스는 기절이 절반만
            t.StunLeft = Math.Max(t.StunLeft, secs);   // 겹쳐 걸면 더 긴 쪽만 (쌓이지 않음)
            return true;
        }

        void AddBuff(Fighter t, string key, float v, float secs, string pop = null)
        {
            if (!t.Alive) return;
            t.Buffs.RemoveAll(b => b.k == key); t.Buffs.Add((key, v, secs));
            if (pop != null) Events.Add(new BattleEvent { Kind = v < 0 || key.StartsWith("slow") ? "debuff" : "buff", Dst = t, Text = pop });
        }

        void Chill(Fighter t)
        {
            if (!t.Alive) return;
            AddBuff(t, "atk:약화", -0.25f, 5f, "약화");
            t.ChillStacks++; t.ChillWindow = 10f;
            if (t.ChillStacks >= 3) { t.ChillStacks = 0; AddBuff(t, "slow:동상", 0.4f, 5f, "동상!"); }
        }

        /// <summary>블록을 바로 만들어 줄 끝에 붙임. 줄이 꽉 차면 넘치는 만큼 버림.</summary>
        void AddBlocks(int owner, int n)
        {
            for (int i = 0; i < n && Bar.Count < BarSize; i++) { Bar.Add(new Block(owner)); Events.Add(new BattleEvent { Kind = "block" }); }
        }

        /// <summary>적의 강화 하나를 내 것으로 (네리).</summary>
        void Steal(Fighter f, Fighter t)
        {
            var b = t.Buffs.FirstOrDefault(x => x.v > 0 && !x.k.StartsWith("slow"));
            if (b.k == null) return;
            t.Buffs.Remove(b); f.Buffs.Add(b); Events.Add(new BattleEvent { Kind = "buff", Dst = f, Text = "훔침" });
        }

        void Ignite(Fighter t, float dps, float secs)
        {
            t.BurnDps = Math.Max(t.BurnDps, dps); t.BurnLeft = Math.Max(t.BurnLeft, secs);
        }

        /// <summary>Any skill, ultimate or not: power × multiplier on its effect.</summary>
        void Cast(Fighter f, SkillDef s, float mul, string kind, int chain = 1)
        {
            Events.Add(new BattleEvent { Kind = kind, Src = f, Text = s.Name, Chain = chain, Eff = s.Effect });
            var foes = Foes(f).Where(e => e.Alive).ToList();
            var friends = Friends(f).Where(a => a.Alive).ToList();
            float p = s.Power * mul;
            // 연결 보너스 (궁극기만): 2연결은 한 명 노리는 기술이 한 명 더, 3연결은 적 모두에게. 회복은 방어막도, 방어막은 회복도, 광역은 불도
            bool ult = kind == "ult";
            var kindOf = ult ? f.Def.Ultimate.Chain : s.Chain;   // 연결형은 동료의 것
            bool signature = ult && s == f.Def.Ultimate;          // 연결 보너스(덤 효과)는 고유 궁극기만
            // 한 명 노리는 궁극기가 몇 명을 맞히나: 2연결형은 2연결부터 한 명 더, 3연결형은 3연결이면 적 모두
            // 연결 보너스 (배운 기술을 궁극기로 쓸 때, 영웅마다): 퍼짐 = 한 명 기술은 더 많이·넓은 기술은 더 넓게, 위력 = 더 세게, 특수 효과 = 조금 세게 + 효과
            var (style, fx) = Data.StyleOf(f.Def.Id);
            float tier = ult && !signature ? Data.StyleTier(kindOf, chain) : 0;
            bool spreadOn = tier > 0 && style == ChainStyle.Spread, fxOn = tier > 0 && style == ChainStyle.Effect && Data.Hits(s.Effect);
            if (tier > 0) p *= Data.StyleMul(style, kindOf, s.Effect, chain);
            int spread = !spreadOn ? 1 : kindOf == ChainKind.Big ? 99 : 2;
            bool big3 = ult && kindOf == ChainKind.Big && chain >= 3;
            void Fx(Fighter t)
            {
                if (!fxOn || t == null || !t.Alive) return;
                switch (fx)
                {
                    case StyleFx.Stun: if (Stun(t, 1f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t }); break;
                    case StyleFx.Burn: Ignite(t, f.Atk * p * .15f, 3f); break;
                    case StyleFx.DefDown: AddBuff(t, "def:약점", -.25f, 4f, "방어↓"); break;
                    case StyleFx.Slow: Chill(t); break;
                    case StyleFx.Push: Shove(f, t); break;
                }
            }
            void HitFx(Fighter t, float pp) { Hurt(f, t, Damage(f, t, pp), "hit"); Fx(t); }
            List<Fighter> Single(Fighter first)
            {
                var list = new List<Fighter>(); if (first == null) return list;
                list.Add(first);
                list.AddRange(foes.Where(e => e != first).OrderBy(e => e.Hp).Take(spread - 1));
                return list;
            }
            int aliveBefore = foes.Count;
            if (signature) Signature(f, chain, p, foes, friends);
            else switch (s.Effect)
            {
                case Effect.Chain: { var c0 = PickTarget(f); Bounce(f, c0, p, (ult ? 2 + chain : 3) + (spreadOn ? (kindOf == ChainKind.Big ? 2 : 1) : 0), spreadOn ? 1f : .8f); Fx(c0); break; }
                case Effect.Execute: foreach (var t in Single(PickTarget(f))) HitFx(t, t.Hp < t.MaxHp * .3f ? p * 2 : p); break;
                case Effect.Taunt: f.TauntLeft = ult ? 2 + chain : 3; f.Shield += f.Atk * p; Events.Add(new BattleEvent { Kind = "shield", Dst = f, Amount = f.Atk * p }); Events.Add(new BattleEvent { Kind = "debuff", Dst = f, Text = "도발" }); break;
                case Effect.Push: foreach (var t in Single(PickTarget(f))) { HitFx(t, p); Shove(f, t); } break;
                case Effect.Strike: foreach (var t in Single(PickTarget(f))) HitFx(t, p); break;
                case Effect.Cleave:
                    foreach (var t in foes) { HitFx(t, p); if (big3 && t.Alive) Ignite(t, f.Atk * 0.4f, 3f); }
                    break;
                case Effect.Snipe: foreach (var t in Single(foes.OrderBy(e => e.Hp).FirstOrDefault())) HitFx(t, p); break;
                case Effect.Burn: foreach (var t in Single(PickTarget(f))) { HitFx(t, p * 0.6f); Ignite(t, f.Atk * p * 0.15f, 3f); } break;
                case Effect.Stun:
                    foreach (var t in Single(PickTarget(f)))
                    { HitFx(t, p); if (Stun(t, ult ? 0.8f + 0.7f * chain : 1.0f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t }); }
                    break;
                case Effect.Chill: foreach (var t in Single(PickTarget(f))) { HitFx(t, p); for (int c = 0; c < (ult ? chain : 1); c++) Chill(t); } break;   // 연결 수만큼 약화가 쌓임 (3번이면 동상)
                case Effect.Row: case Effect.Column: case Effect.Splash:
                    {
                        var c = PickTarget(f); if (c == null) break;
                        foreach (var t in foes.Where(e => s.Effect == Effect.Row ? (spreadOn ? RowNear(e, c) : SameRow(e, c)) : s.Effect == Effect.Column ? (spreadOn ? ColNear(e, c) : SameCol(e, c)) : spreadOn ? Near2(e, c) : Near(e, c)).ToList()) HitFx(t, p);
                        break;
                    }
                case Effect.Heal: { var t = friends.OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (t != null) Mend(t, f.Atk * p, true, f); break; }
                case Effect.HealAll:
                    foreach (var t in friends) { Mend(t, f.Atk * p, true, f); if (ult && chain >= 3) { t.Shield += f.Atk * p * 0.6f; Events.Add(new BattleEvent { Kind = "shield", Dst = t }); } }
                    break;
                case Effect.Shield:
                    {
                        var targets = ult ? friends.Where(a => a.Front).ToList() : friends.Where(a => a.Front).OrderBy(a => a.Hp / a.MaxHp).Take(1).ToList();
                        if (ult && chain >= 3) targets = friends;
                        if (targets.Count == 0) targets = friends.OrderBy(a => a.Hp / a.MaxHp).Take(1).ToList();
                        foreach (var t in targets)
                        {
                            t.Shield += f.Atk * p * 1.5f; Events.Add(new BattleEvent { Kind = "shield", Dst = t, Amount = f.Atk * p * 1.5f });
                            if (ult && chain >= 3) Mend(t, f.Atk * p * 0.5f, true, f);
                            if (signature && f.Def.Id == "guard") AddBuff(t, "def:철벽", 0.3f, 4f);
                        }
                        break;
                    }
            }
            if (fxOn && fx == StyleFx.Heal) { var w = friends.Where(a => a.Alive).OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (w != null) Mend(w, f.Atk * p * .6f, true, f); }
            if (fxOn && fx == StyleFx.King) KingGauge = Math.Min(Data.KingCharge, KingGauge + 3f);
            if (!ult) return;
            // 마왕 지휘: 3연결이면 동료 모두 공격 +35%
            if (chain >= 3) foreach (var a in friends) AddBuff(a, "atk:지휘", 0.35f, 3f, a == f ? "마왕의 지휘" : null);
        }

        /// <summary>한 칸 밀어냄 (때린 쪽에서 멀어지게). 빈 칸일 때만.</summary>
        void Shove(Fighter f, Fighter t)
        {
            if (!t.Alive) return;
            if (FreeMove) { t.PY = Math.Clamp(t.PY + (t.Side == 1 ? -1 : 1), -.2f, BoardH - .8f); t.MoveT = 0; Settle(t); return; }   // 자유 이동: 실제 위치를 한 칸만큼 밀어냄
            int ny = t.Y + (t.Side == 1 ? -1 : 1);
            if (ny >= 0 && ny < BoardH && !Occupied(t.X, ny)) { t.Y = ny; t.MoveT = 0; }
        }

        /// <summary>튕기는 공격: 첫 적부터 맞지 않은 가장 가까운 적으로 n명, 갈수록 0.8배.</summary>
        void Bounce(Fighter f, Fighter first, float p, int n, float decay = .8f)
        {
            var hit = new HashSet<Fighter>(); var cur = first;
            for (int i = 0; i < n && cur != null; i++)
            {
                Hurt(f, cur, Damage(f, cur, p), "hit"); hit.Add(cur); p *= decay;
                var from = cur; cur = Foes(f).Where(e => e.Alive && !hit.Contains(e)).OrderBy(e => D(e, from)).FirstOrDefault();
            }
        }

        /// <summary>고유 궁극기: 영웅마다 1·2·3연결이 다름 (docs/demon-king/heroes.md). p = 위력 × 연결 배율.</summary>
        void Signature(Fighter f, int chain, float p, List<Fighter> foes, List<Fighter> friends)
        {
            void Hit(Fighter t, float pw) { if (t != null && t.Alive) Hurt(f, t, Damage(f, t, pw), "hit"); }
            void Shield(Fighter t, float amt) { t.Shield += amt; Events.Add(new BattleEvent { Kind = "shield", Dst = t, Amount = amt }); }
            void All(Action<Fighter> a) { foreach (var t in foes.Where(e => e.Alive).ToList()) a(t); }
            Fighter tgt = PickTarget(f), low = foes.Where(e => e.Alive).OrderBy(e => e.Hp).FirstOrDefault();
            List<Fighter> Row(Fighter c) => c == null ? new List<Fighter>() : foes.Where(e => e.Alive && SameRow(e, c)).ToList();
            List<Fighter> Col(Fighter c) => c == null ? new List<Fighter>() : foes.Where(e => e.Alive && SameCol(e, c)).ToList();
            List<Fighter> Around(Fighter c) => c == null ? new List<Fighter>() : foes.Where(e => e.Alive && Near(e, c)).ToList();
            void Fear(Fighter t) { if (Stun(t, 2f)) Events.Add(new BattleEvent { Kind = "debuff", Dst = t, Text = "공포" }); Shove(f, t); }
            switch (f.Def.Id)
            {
                case "guard":
                    f.TauntLeft = 3f; Events.Add(new BattleEvent { Kind = "debuff", Dst = f, Text = "도발" });
                    Shield(f, f.Atk * p * 1.5f); AddBuff(f, "def:철벽", .3f, 4f);
                    if (chain >= 2) foreach (var a in friends.Where(a => a != f && SameRow(a, f))) { Shield(a, f.Atk * p); AddBuff(a, "def:철벽", .3f, 4f); }
                    if (chain >= 3) { f.CoverLeft = 4f; Events.Add(new BattleEvent { Kind = "buff", Dst = f, Text = "대신 맞기" }); }
                    break;
                case "dwarf":
                    if (chain == 1) { Hit(tgt, p); if (tgt != null) Chill(tgt); }
                    else if (chain == 2) { Hit(tgt, p * .5f); Hit(tgt, p * .5f); if (tgt != null) { Chill(tgt); AddBuff(tgt, "def:모루", -.3f, 4f, "방어↓"); } }
                    else foreach (var t in Around(tgt)) { Hit(t, p * .45f); if (Stun(t, 1f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t }); Chill(t); }
                    break;
                case "captain":
                    foreach (var t in chain == 1 ? new List<Fighter> { tgt } : Col(tgt)) if (t != null) { Hit(t, chain == 1 ? p * .6f : p * .5f); if (t.Alive) Ignite(t, f.Atk * p * .15f, 3f); }
                    if (chain >= 3) foreach (var a in friends) AddBuff(a, "atk:함성", .2f, 4f, a == f ? "공격↑" : null);
                    break;
                case "mage":
                    if (chain == 1) Hit(tgt, p * 2.5f);
                    else if (chain == 2) foreach (var t in Around(tgt)) Hit(t, p * 1.3f);
                    else All(t => { Hit(t, p); if (t.Alive) Ignite(t, f.Atk * .4f, 3f); });
                    break;
                case "imp":
                    {
                        int before = foes.Count(e => e.Alive);
                        if (chain == 1) { if (low != null) Hit(low, low.Hp < low.MaxHp * .3f ? p * 2 : p); }
                        else if (chain == 2) for (int k = 0; k < 2; k++) { var l = foes.Where(e => e.Alive).OrderBy(e => e.Hp).FirstOrDefault(); Hit(l, l != null && l.Hp < l.MaxHp * .3f ? p * 1.2f : p * .6f); }
                        else { All(t => Hit(t, p * .8f)); int kills = before - foes.Count(e => e.Alive); if (kills > 0) KingGauge = Math.Min(Data.KingCharge, KingGauge + 4f * kills); }
                        break;
                    }
                case "sprite":
                    if (chain == 1) { var t = friends.OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (t != null) Mend(t, f.Atk * p * 2.2f, true, f); }
                    else foreach (var a in friends) Mend(a, f.Atk * p, true, f);
                    if (chain >= 3) foreach (var a in friends) { a.SeedLeft = 5f; } 
                    if (chain >= 3) Events.Add(new BattleEvent { Kind = "buff", Dst = f, Text = "생명의 씨앗" });
                    break;
                case "elf":
                    {
                        var far = foes.Where(e => e.Alive).OrderByDescending(e => D(f, e)).FirstOrDefault();
                        if (chain == 1) Hit(far, p * 2.2f);
                        else if (chain == 2) foreach (var t in Col(far)) Hit(t, p * 1.2f);
                        else All(t => { Hit(t, p); if (t.Alive) AddBuff(t, "def:화살", -.4f, 4f, "방어↓"); });
                        break;
                    }
                case "wolf":
                    {
                        int before = foes.Count(e => e.Alive);
                        if (chain >= 3) foreach (var a in friends) AddBuff(a, "spd:울음", .3f, 4f, a == f ? "울음" : null);
                        int bites = chain == 2 ? 2 : 1;
                        for (int k = 0; k < bites; k++) { var l = foes.Where(e => e.Alive).OrderBy(e => e.Hp).FirstOrDefault(); Hit(l, chain == 2 ? p * .6f : p); }
                        if (before > foes.Count(e => e.Alive)) AddBlocks(f.Slot, 1);
                        break;
                    }
                case "bear":
                    if (chain == 1) { Hit(tgt, p); if (tgt != null && Stun(tgt, 1.5f)) Events.Add(new BattleEvent { Kind = "stun", Dst = tgt }); }
                    else if (chain == 2) foreach (var t in Row(tgt)) { Hit(t, p * .7f); Shove(f, t); }
                    else foreach (var t in Around(tgt)) { Hit(t, p * .6f); if (Stun(t, 2.5f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t }); }
                    break;
                case "elder":
                    if (chain == 1) { Hit(tgt, p); if (tgt != null) { Chill(tgt); Chill(tgt); } }
                    else if (chain == 2) foreach (var t in Row(tgt)) { Hit(t, p * .7f); Chill(t); Chill(t); }
                    else All(t => { Hit(t, p * .6f); if (t.Alive) AddBuff(t, "slow:동상", .4f, 5f, "동상!"); });
                    break;
                case "veteran":
                    if (chain == 1) Hit(tgt, p * 2.2f);
                    else if (chain == 2) { var back = foes.Where(e => e.Alive).OrderByDescending(e => FreeMove ? e.PY : e.Y).FirstOrDefault(); if (back != null) foreach (var t in foes.Where(e => e.Alive && SameRow(e, back)).ToList()) Hit(t, p * 1.2f); }
                    else { All(t => Hit(t, p)); AddBuff(f, "atk:일섬", .4f, 4f, "공격↑"); }
                    break;
                case "general":
                    foreach (var a in chain == 1 ? friends.Where(a => a.Front).DefaultIfEmpty(f) : friends) Shield(a, f.Atk * p * 1.5f);
                    if (chain >= 3) { foreach (var a in friends) Mend(a, f.Atk * p * .5f, true, f); All(t => AddBuff(t, "atk:군기", -.3f, 4f, "공격↓")); }
                    break;
                case "angel":
                    if (chain == 1) Hit(tgt, p);
                    else Bounce(f, tgt, p * .8f, chain == 2 ? 3 : 5);
                    if (chain >= 3) All(t => AddBuff(t, "slow:감전", .3f, 4f, "감전"));
                    break;
                case "sword":
                    if (chain == 1) { ignoreDef = 1f; Hit(tgt, p * 2.2f); ignoreDef = 0; }
                    else foreach (var t in chain == 2 ? Col(tgt) : foes.Where(e => e.Alive).ToList()) { t.Shield = 0; if (chain >= 3) t.Buffs.RemoveAll(b => b.v > 0); Hit(t, chain == 2 ? p * 1.2f : p); }
                    break;
                case "bard":
                    foreach (var a in friends) AddBuff(a, "atk:노래", .25f, 4f, a == f ? "공격↑" : null);
                    if (chain >= 2) foreach (var a in friends) Mend(a, f.Atk * p * .6f, true, f);
                    if (chain >= 3) foreach (var a in friends) AddBlocks(a.Slot, 1);
                    break;
                case "ghost":
                    if (chain == 1) { Hit(tgt, p); if (tgt != null && Stun(tgt, 1.5f)) Events.Add(new BattleEvent { Kind = "stun", Dst = tgt }); }
                    else foreach (var t in chain == 2 ? Around(tgt) : foes.Where(e => e.Alive).ToList()) { Hit(t, p * .5f); Fear(t); }
                    if (chain >= 3) Shield(f, f.MaxHp * .3f);
                    break;
                case "cat":
                    {
                        int n = chain == 1 ? 3 : chain == 2 ? 5 : 7; float each = chain == 1 ? .4f : chain == 2 ? .3f : .25f;
                        for (int k = 0; k < n; k++) { var t = tgt != null && tgt.Alive ? tgt : PickTarget(f); Hit(t, p * each); }
                        if (chain == 2 && tgt != null) { var b = tgt.Buffs.FirstOrDefault(x => x.v > 0); if (b.k != null) { tgt.Buffs.Remove(b); f.Buffs.Add(b); Events.Add(new BattleEvent { Kind = "buff", Dst = f, Text = "훔침" }); } }
                        if (chain >= 3) AddBuff(f, "atk:냥", .3f, 4f, "공격↑");
                        break;
                    }
                case "skel":
                    if (chain == 1) Hit(low, p * 2.2f);
                    else if (chain == 2) foreach (var t in foes.Where(e => e.Alive).OrderBy(e => e.Hp).Take(3).ToList()) Hit(t, p);
                    else All(t => { Hit(t, p * .9f); if (t.Alive) AddBuff(t, "atk:그림자화살", -.2f, 4f, "공격↓"); });
                    break;
                case "baker":
                    if (chain == 1) { var t = friends.OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (t != null) Mend(t, f.Atk * p * 2f, true, f); }
                    else foreach (var a in friends) { Mend(a, f.Atk * p * .6f, true, f); AddBuff(a, "atk:빵", .15f, 4f, a == f ? "공격↑" : null); }
                    if (chain >= 3) All(t => Ignite(t, f.Atk * p * .12f, 3f));
                    break;
                case "fox":
                    if (chain == 1) { Hit(tgt, p * 1.4f); if (tgt != null) Chill(tgt); }
                    else if (chain == 2) foreach (var t in Around(tgt)) { Hit(t, p * .8f); AddBuff(t, "slow:눈보라", .3f, 4f, "느려짐"); }
                    else All(t => { Hit(t, p * .6f); if (Stun(t, 1f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t }); });
                    break;
                case "breeze":
                    if (chain == 1) { Hit(tgt, p * 1.2f); if (tgt != null) Shove(f, tgt); }
                    else if (chain == 2) foreach (var t in Row(tgt)) { Hit(t, p * .7f); Shove(f, t); }
                    else { All(t => Hit(t, p * .6f)); foreach (var a in friends) AddBuff(a, "spd:돌개바람", .2f, 4f, a == f ? "빨라짐" : null); }
                    break;
                case "pickpocket":
                    if (chain == 1) { Hit(low, p); if (low != null && low.Alive) Steal(f, low); }
                    else if (chain == 2) foreach (var t in foes.Where(e => e.Alive).OrderBy(e => e.Hp).Take(2).ToList()) { Hit(t, p * .6f); if (t.Alive) Steal(f, t); }
                    else All(t => { t.Shield = 0; t.Buffs.RemoveAll(b => b.v > 0 && !b.k.StartsWith("slow")); Hit(t, p * .6f); });
                    break;
                case "petal":
                    if (chain == 1) Hit(tgt, p * 2.3f);
                    else if (chain == 2) foreach (var t in Around(tgt)) Hit(t, p * 1.2f);
                    else { All(t => Hit(t, p)); foreach (var a in friends) Mend(a, f.Atk * p * .3f, true, f); }
                    break;
                case "nurse":
                    if (chain == 1) { var t = friends.OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (t != null) Mend(t, f.Atk * p * 2.2f, true, f); }
                    else if (chain == 2) foreach (var a in friends.OrderBy(a => a.Hp / a.MaxHp).Take(2).ToList()) { Mend(a, f.Atk * p * 1.2f, true, f); Shield(a, f.Atk * p * .8f); }
                    else foreach (var a in friends) { Mend(a, f.Atk * p, true, f); if (a.Buffs.RemoveAll(b => b.v < 0 || b.k.StartsWith("slow")) > 0) Events.Add(new BattleEvent { Kind = "buff", Dst = a, Text = "개운함" }); }
                    break;
                case "porter":
                    if (chain == 1) { Hit(tgt, p * 1.3f); if (tgt != null && Stun(tgt, 1f)) Events.Add(new BattleEvent { Kind = "stun", Dst = tgt }); }
                    else foreach (var t in Around(tgt)) { Hit(t, p * .8f); if (chain == 2) { if (Stun(t, 1f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t }); } else Shove(f, t); }
                    if (chain >= 3) foreach (var a in friends) AddBuff(a, "def:짐꾼", .2f, 4f, a == f ? "방어↑" : null);
                    break;
                case "orchard":
                    if (chain == 1) Hit(tgt, p * 2f);
                    else if (chain == 2) foreach (var t in Col(tgt)) { Hit(t, p * 1.1f); Shove(f, t); }
                    else All(t => { Hit(t, p * .8f); if (t.Alive) AddBuff(t, "atk:허수아비", -.15f, 4f, "공격↓"); });
                    break;
                case "squirrel":
                    if (chain == 1) Hit(tgt, p * 2.3f);
                    else if (chain == 2) foreach (var t in Around(tgt)) Hit(t, p * 1.1f);
                    else All(t => Hit(t, p * .9f));
                    break;
                case "astro":
                    if (chain == 1) Hit(tgt, p * 2.2f);
                    else if (chain == 2) foreach (var t in foes.Where(e => e.Alive).OrderBy(_ => rng.Next()).Take(3).ToList()) Hit(t, p * 1.1f);
                    else { All(t => Hit(t, p)); foreach (var a in friends) AddBuff(a, "atk:별점", .15f, 4f, a == f ? "공격↑" : null); }
                    break;
                case "spring":
                    if (chain == 1) { var t = friends.OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (t != null) Mend(t, f.Atk * p * 2f, true, f); }
                    else foreach (var a in friends) { Mend(a, f.Atk * p * .8f, true, f); if (chain >= 3) Shield(a, f.Atk * p * .5f); }
                    break;
                case "butler":
                    ignoreDef = 1f;
                    if (chain <= 2) { if (low != null && chain == 2) { low.Shield = 0; low.Buffs.RemoveAll(b => b.v > 0 && !b.k.StartsWith("slow")); } Hit(low, p * 1.2f); }
                    else All(t => Hit(t, p * .6f));
                    ignoreDef = 0;
                    break;
                case "salamander":
                    f.TauntLeft = 3f; Events.Add(new BattleEvent { Kind = "debuff", Dst = f, Text = "도발" }); Shield(f, f.Atk * p * 1.5f);
                    if (chain >= 2) foreach (var a in friends.Where(a => a != f && a.Front)) Shield(a, f.Atk * p);
                    if (chain >= 3) foreach (var t in Around(f)) Ignite(t, f.Atk * p * .2f, 3f);
                    break;
                case "snowpriest":
                    if (chain == 1) { var t = friends.OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (t != null) Mend(t, f.Atk * p * 2f, true, f); }
                    else { foreach (var a in friends) Mend(a, f.Atk * p * .6f, true, f); All(t => { if (chain == 2) AddBuff(t, "slow:눈꽃", .2f, 3f, "느려짐"); else Chill(t); }); }
                    break;
                case "lantern":
                    if (chain == 1) Hit(low, p * 2.3f);
                    else if (chain == 2) foreach (var t in Around(tgt)) Hit(t, p * 1.1f);
                    else All(t => { Hit(t, p); if (t.Alive) AddBuff(t, "atk:등불", -.2f, 4f, "공격↓"); });
                    break;
                case "courier":
                    if (chain == 1) Hit(tgt, p * 1.2f);
                    else Bounce(f, tgt, p * .8f, chain == 2 ? 3 : 5);
                    if (chain >= 3) foreach (var a in friends) AddBuff(a, "spd:속달", .2f, 4f, a == f ? "빨라짐" : null);
                    break;
                case "cartographer":
                    {
                        var far = foes.Where(e => e.Alive).OrderByDescending(e => D(f, e)).FirstOrDefault();
                        if (chain == 1) Hit(far, p * 2.2f);
                        else if (chain == 2) foreach (var t in Col(far)) Hit(t, p * 1.1f);
                        else { ignoreDef = .5f; All(t => Hit(t, p)); ignoreDef = 0; }
                        break;
                    }
                case "dew":
                    {
                        var marks = chain == 3 ? foes.Where(e => e.Alive).ToList() : foes.Where(e => e.Alive).OrderBy(e => e.Hp).Take(chain).ToList();
                        foreach (var t in marks) { Hit(t, chain == 1 ? p * 2f : chain == 2 ? p * 1.1f : p * .8f); if (t.Alive) AddBuff(t, "slow:이슬", .25f, 3f, "느려짐"); }
                        break;
                    }
                case "armor":
                    if (chain == 1) Hit(tgt, p * 2.3f);
                    else foreach (var t in Row(tgt)) Hit(t, p * 1.2f);
                    if (chain >= 3) Shield(f, f.Atk * p * 1.5f);
                    break;
                case "mossrock":
                    f.TauntLeft = 3f; Events.Add(new BattleEvent { Kind = "debuff", Dst = f, Text = "도발" });
                    Shield(f, f.Atk * p * 1.5f);
                    if (chain >= 2) foreach (var a in friends.Where(a => a != f && a.Alive && SameCol(a, f))) Shield(a, f.Atk * p);
                    if (chain >= 3) foreach (var t in foes.Where(e => e.Alive && Near(e, f)).ToList()) if (Stun(t, 1f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t });
                    break;
                case "acrobat":
                    if (chain == 1) { Hit(tgt, p); Hit(tgt, p); }
                    else if (chain == 2) foreach (var t in Around(tgt)) Hit(t, p * 1.1f);
                    else All(t => { Hit(t, p * .9f); if (t.Alive) AddBuff(t, "atk:곡예", -.15f, 4f, "공격↓"); });
                    break;
                case "hedgehog":
                    if (chain == 1) { var w = friends.Where(a => a.Alive).OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (w != null) Mend(w, f.Atk * p * 2f, true, f); }
                    else foreach (var a in friends.Where(a => a.Alive)) { Mend(a, f.Atk * p * .7f, true, f); if (chain >= 3) AddBuff(a, "def:약초", .2f, 4f, a == f ? "방어↑" : null); }
                    break;
                case "moonhunter":
                    if (chain == 1) Hit(tgt, p * 2.3f);
                    else if (chain == 2) foreach (var t in Col(tgt)) Hit(t, p * 1.1f);
                    else { All(t => Hit(t, p)); Hit(foes.Where(e => e.Alive).OrderBy(e => e.Hp).FirstOrDefault(), p); }
                    break;
                case "librarian":
                    if (chain == 1) { Hit(tgt, p * 2.2f); if (tgt != null && tgt.Alive && Stun(tgt, 2f)) Events.Add(new BattleEvent { Kind = "stun", Dst = tgt }); }
                    else if (chain == 2) foreach (var t in Around(tgt)) Hit(t, p * 1.2f);
                    else All(t => { Hit(t, p); if (t.Alive) AddBuff(t, "def:금서", -.2f, 4f, "방어↓"); });
                    break;
                case "candy":
                    if (chain == 1) Hit(low, p * 2.3f);
                    else if (chain == 2) foreach (var t in Around(tgt)) { Hit(t, p * 1.1f); if (t.Alive && Stun(t, 1f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t }); }
                    else { All(t => Hit(t, p)); foreach (var a in friends.Where(a => a.Alive)) AddBuff(a, "atk:사탕", .1f, 4f, a == f ? "공격↑" : null); }
                    break;
                case "firework":
                    if (chain == 1) Hit(tgt, p * 1.8f);
                    else if (chain == 2) foreach (var t in Around(tgt)) Hit(t, p * 1.1f);
                    else All(t => { Hit(t, p * .8f); if (t.Alive) Ignite(t, f.Atk * .3f, 3f); });
                    break;
                case "badger":
                    if (chain == 1) { Hit(tgt, p * 2.3f); if (tgt != null && tgt.Alive && Stun(tgt, 1f)) Events.Add(new BattleEvent { Kind = "stun", Dst = tgt }); }
                    else foreach (var t in Row(tgt)) Hit(t, p * 1.2f);
                    if (chain >= 3) AddBuff(f, "atk:근성", .3f, 99f, "근성");
                    break;
                case "glacier":
                    f.TauntLeft = 3f; Events.Add(new BattleEvent { Kind = "debuff", Dst = f, Text = "도발" });
                    Shield(f, f.Atk * p * 1.5f);
                    if (chain >= 2) foreach (var a in friends.Where(a => a != f && a.Alive && a.FrontRow)) Shield(a, f.Atk * p);
                    if (chain >= 3) foreach (var t in foes.Where(e => e.Alive && Near(e, f)).ToList()) Chill(t);
                    break;
                case "chime":
                    if (chain == 1) { var w = friends.Where(a => a.Alive).OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (w != null) Mend(w, f.Atk * p * 2f, true, f); }
                    else foreach (var a in friends.Where(a => a.Alive)) { Mend(a, f.Atk * p * .7f, true, f); if (chain >= 3) AddBuff(a, "spd:종", .2f, 4f, a == f ? "빨라짐" : null); }
                    break;
                case "nebula":
                    if (chain == 1) Hit(foes.Where(e => e.Alive).OrderByDescending(e => e.Hp).FirstOrDefault(), p * 2.3f);
                    else if (chain == 2) foreach (var t in Around(tgt)) Hit(t, p * 1.1f);
                    else { ignoreDef = .5f; All(t => Hit(t, p)); ignoreDef = 0; }
                    break;
                case "flamedancer":
                    foreach (var t in chain == 1 ? new List<Fighter> { tgt } : Row(tgt)) if (t != null) { Hit(t, chain == 1 ? p * 2f : p * 1.1f); if (t.Alive) Ignite(t, f.Atk * .3f, 3f); }
                    if (chain >= 3) AddBuff(f, "spd:검무", .3f, 4f, "빨라짐");
                    break;
                case "moonshade":
                    if (chain == 1) { var w = friends.Where(a => a.Alive).OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (w != null) Mend(w, f.Atk * p * 2f, true, f); }
                    else { foreach (var a in friends.Where(a => a.Alive)) Mend(a, f.Atk * p * .7f, true, f); if (chain >= 3) All(t => AddBuff(t, "atk:달그림자", -.15f, 4f, "공격↓")); }
                    break;
                default: Hit(tgt, p); break;
            }
        }

        // ------------------------------------------------------------------ the bar and the king (player input)
        /// <summary>The run of same-owner blocks that index belongs to, up to 3 long (a run of 4+ is cut from its left).</summary>
        public (int start, int len) GroupAt(int index)
        {
            if (index < 0 || index >= Bar.Count) return (index, 0);
            int s = index;
            while (s > 0 && Bar[s - 1].Owner == Bar[index].Owner) s--;
            int e = index;
            while (e + 1 < Bar.Count && Bar[e + 1].Owner == Bar[index].Owner) e++;
            // cut the run into groups of three from the left; find the one holding index
            int gs = s + (index - s) / 3 * 3;
            return (gs, Math.Min(3, e - gs + 1));
        }

        public List<(int start, int len)> Groups()
        {
            var g = new List<(int, int)>();
            for (int i = 0; i < Bar.Count;) { var x = GroupAt(i); g.Add(x); i = x.start + x.len; }
            return g;
        }

        public bool UseBlock(int index, bool auto = false)
        {
            if (Result != 0 || index < 0 || index >= Bar.Count) return false;
            var (s, len) = GroupAt(index);
            var owner = Allies.FirstOrDefault(a => a.Slot == Bar[index].Owner);
            Bar.RemoveRange(s, len);
            if (owner == null || !owner.Alive) return true;   // a fallen ally's blocks are thrown away
            castingUlt = true; hitTier = len;
            float best = len == (int)owner.Def.Ultimate.Chain + 1 ? 1 + owner.UltBonus : 1;   // 고유 무기: 맞는 연결로 쓰면 더 셈
            var sk = owner.UltSkill ?? owner.Def.Ultimate;
            float mul = Data.ChainMul(owner.Def.Ultimate.Chain)[len] * Data.ActiveAsUlt;   // 어떤 액티브든 같은 식: 위력 ×1.5 × 동료의 연결형 배율
            Cast(owner, sk, mul * owner.UltMul * best * (1 + Syn.Val(14)), "ult", len);   // 폭풍 특성: 궁극기 위력
            if (owner.Has("mage") && owner.Alive && rng.NextDouble() < .15) { Events.Add(new BattleEvent { Kind = "buff", Dst = owner, Text = "한 번 더!" }); Cast(owner, sk, mul * owner.UltMul * best * (1 + Syn.Val(14)), "ult", len); }   // 루미: 메아리 주문
            if (owner.TeamHeal > 0) foreach (var a in Allies.Where(a => a.Alive)) Mend(a, a.MaxHp * owner.TeamHeal, true, owner);
            castingUlt = false; hitTier = 0;   // 캐릭터마다 좋아하는 연결 수가 다름
            return true;
        }

        public bool UseKing()
        {
            if (Result != 0 || !KingReady || waveDelay > 0) return false;
            KingGauge = 0;
            Events.Add(new BattleEvent { Kind = "king", Text = "마왕의 일격" });
            foreach (var a in Allies.Where(a => a.Alive)) AddBuff(a, "def:군림", 0.3f, 5f);   // 군림
            float atk = Allies.Average(a => a.Atk); hitTier = 4;
            foreach (var t in Enemies.Where(e => e.Alive).ToList())
            {
                if (KingShards >= 5) { t.Shield = 0; t.Buffs.RemoveAll(b => b.v > 0); }   // 공허 조각: 적의 방어막과 강화를 지우고
                float d = atk * Data.KingPower * kingMul * 60f / (60f + t.Def_) * (KingShards >= 5 ? 1.2f : 1f);   // 그만큼 세게
                Hurt(null, t, d, "hit");
                if (KingShards >= 1 && t.Alive) Ignite(t, atk * 0.3f, 3f);   // 불꽃 조각: 맞은 적에게 화상
            }
            hitTier = 0;
            if (KingShards >= 3) foreach (var a in Allies.Where(a => a.Alive)) Mend(a, a.MaxHp * 0.1f);   // 그림자 조각: 일격의 힘으로 동료 모두 체력 10% 회복
            if (KingShards >= 2) { var big = Enemies.Where(e => e.Alive).OrderByDescending(e => e.Hp).FirstOrDefault(); if (big != null && Stun(big, 2f)) Events.Add(new BattleEvent { Kind = "stun", Dst = big }); }   // 서리 조각: 가장 센 적 2초 얼림
            return true;
        }
    }
}
