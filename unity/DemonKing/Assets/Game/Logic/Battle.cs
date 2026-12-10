// 한 판의 전투: 5 대 적 무리(웨이브), 자동 공격과 기술, 궁극기 블록 줄 9칸, 파티 밖 마왕의 충전형 필살기.
// 고정 간격(Step)으로만 움직여서 같은 씨앗이면 같은 판이 나온다(봇 시험, 다시 보기).
using System;
using System.Collections.Generic;
using System.Linq;

namespace DemonKing.Logic
{
    public sealed class Fighter
    {
        public UnitDef Def; public int Side; public int Slot;   // side 0 = 우리, slot 0-1 앞줄 2-4 뒷줄
        public float MaxHp, Hp, Atk, Def_; public float AtkTimer;
        public float Shield, BurnLeft, BurnDps, StunLeft;
        public readonly List<(SkillDef s, float cd)> Actives = new();
        public float AtkUp, DefUp, Lifesteal, Thorns, Haste = 1, CdMul = 1, HealMul = 1;
        public float UltBonus, BlockWeight = 1, TeamHeal, KillHeal;   // 고유 장비
        public SkillDef UltSkill;   // 블록으로 쓰는 궁극기 (동료가 고른 것)   // 시너지가 바꾸는 값
        public int RosterIndex = -1;
        public string Name; public float UltMul = 1;   // 진화한 동료는 이름과 궁극기 위력이 바뀜
        public readonly List<(string k, float v, float left)> Buffs = new();   // 잠깐 걸리는 강화·약화: 키 "atk:지휘" 처럼 능력:출처
        public int ChillStacks; public float ChillWindow;                       // 약화가 10초 안에 3번 쌓이면 동상
        public float Buff(string stat) { float t = 0; foreach (var b in Buffs) if (b.k.StartsWith(stat + ":")) t += b.v; return t; }
        public bool Alive => Hp > 0;
        public bool Front => Slot < 2;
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
        public static float SameOwnerBias = 0.5f;   // 방금 떨어진 블록과 같은 동료가 또 떨어질 확률 (연결이 생기게)

        public readonly List<Fighter> Allies = new(), Enemies = new();
        public readonly List<Block> Bar = new();
        public readonly List<BattleEvent> Events = new();
        public readonly Synergies Syn;
        public readonly (string name, int level, string[][] waves, int xp) Stage;
        public int Wave, Spawned; public float Time; public int Result;   // Result 0 진행, 1 승리, -1 패배 · Spawned: 적 무리가 나온 횟수(화면은 이것이 바뀔 때 적을 다시 그림)
        public float KingGauge; public readonly int KingShards;
        public readonly Dictionary<string, float> Dealt = new(), UltDealt = new();   // 동료별 준 피해 (밸런스 확인용)
        bool castingUlt; int hitTier;   // 맞는 소리·연출 세기: 0 보통, 1~3 궁극기 연결 수, 4 마왕
        public float TimeLeft => Math.Max(0, TimeLimit - Time);
        float blockTimer, waveDelay;
        readonly Random rng;

        public float BlockEvery => BlockInterval * Data.KingPassiveBlock * (1f - Syn.Val(0));
        public bool KingReady => KingGauge >= Data.KingCharge;
        float kingMul = 1;

        float kingBonus;
        public Battle(Save save, int seed = 1, int stage = -1, (string name, int level, string[][] waves, int xp)? def = null)
        {
            rng = new Random(seed);
            Syn = save.Synergy; Stage = def ?? Data.Stages[Math.Min(stage >= 0 ? stage : save.Stage, Data.Stages.Length - 1)]; KingShards = save.KingShards;
            for (int slot = 0; slot < save.Party.Count; slot++)   // 칸 번호 그대로 (빈 칸은 -1)
            {
                int ri = save.Party[slot]; if (ri < 0) continue;
                var c = save.Roster[ri];
                var f = Make(c.Def, 0, slot, c.Scale, c.BattleSkills);   // 액티브는 고른 하나만, 패시브는 모두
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
            kingBonus += Data.ThroneCharge * save.Facility[3]; kingMul = 1 + Data.ThronePower * save.Facility[3];   // 마왕성 옥좌
            KingGauge = Math.Min(Data.KingCharge, Data.KingStart + kingBonus);
            SpawnWave();
        }

        Fighter Make(UnitDef d, int side, int slot, float scale, IEnumerable<SkillDef> skills)
        {
            var f = new Fighter { Name = d.Name, Def = d, Side = side, Slot = slot, MaxHp = d.Hp * scale, Atk = d.Atk * scale, Def_ = d.Def * scale };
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
                }
            }
            return f;
        }

        void SpawnWave()
        {
            Enemies.Clear(); Spawned++;
            var ids = Stage.waves[Wave];
            float scale = 1f + (Math.Min(Stage.level, 6) - 1) * 0.12f + Math.Max(0, Stage.level - 6) * LateScale;   // 3장부터는 완만하게 (동료는 레벨당 +2%라)
            for (int i = 0; i < ids.Length; i++)
            {
                var d = Data.Enemies[ids[i]];
                var sk = Data.EnemySkills.TryGetValue(d.Id, out var list) ? list : new SkillDef[0];
                var e = Make(d, 1, d.Ranged ? 2 + i % 3 : i % 2, scale, sk);
                e.MaxHp *= Data.EnemyHpMul; e.Hp = e.MaxHp; e.Atk *= Data.EnemyAtkMul;
                if (Wave == Stage.waves.Length - 1 && Stage.name.Contains("(보스)")) { bool tut = Stage.level <= Data.TutorialStages; e.Atk *= tut ? Data.BossAtk * .9f : Data.BossAtk; e.MaxHp *= tut ? Data.BossHp * .9f : Data.BossHp; e.Hp = e.MaxHp; }   // 장 보스 무리: 고유 궁극기 없이도 깰 수 있게
                if (Syn.Val(12) > 0) e.Haste *= 1 - Syn.Val(12);   // 서리: 적 공격 속도
                Enemies.Add(e);
            }
            // a lone ranged wave still needs someone in front
            if (!Enemies.Any(e => e.Front)) Enemies[0].Slot = 0;
            Events.Add(new BattleEvent { Kind = "wave", Text = $"{Wave + 1} / {Stage.waves.Length}" });
        }

        // ------------------------------------------------------------------ the clock
        public void Tick()
        {
            if (Result != 0) return;
            Time += Step;
            KingGauge = Math.Min(Data.KingCharge, KingGauge + Step);   // 웨이브 사이에도 찬다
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

            foreach (var f in Allies.Concat(Enemies).ToList()) Act(f);

            if (Enemies.All(e => !e.Alive))
            {
                if (Wave + 1 >= Stage.waves.Length) Result = 1;
                else { Wave++; waveDelay = 1.6f; Events.Add(new BattleEvent { Kind = "cleared" }); }   // 다음 무리까지: 파티가 앞으로 나아가는 시간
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
            if (f.StunLeft > 0) { f.StunLeft -= Step; return; }
            for (int i = 0; i < f.Actives.Count; i++)
            {
                var (s, cd) = f.Actives[i];
                cd -= Step;
                if (cd <= 0 && Foes(f).Any(e => e.Alive))
                {
                    Cast(f, s, 1f, "skill");
                    cd = s.Cooldown * f.CdMul; f.AtkTimer = 0;
                    f.Actives[i] = (s, cd);
                    return;
                }
                f.Actives[i] = (s, cd);
            }
            f.AtkTimer += Step;
            if (f.AtkTimer >= f.Def.AtkInterval / f.Haste * (1 + f.Buff("slow")))
            {
                f.AtkTimer = 0;
                var t = PickTarget(f);
                if (t == null) return;
                Hurt(f, t, Damage(f, t, 1f), "hit");
                if (f.Side == 0 && Syn.Fire2 && t.Alive) Ignite(t, f.Atk * Syn.Val(2), 2f);
            }
        }

        // ------------------------------------------------------------------ targets and numbers
        List<Fighter> Foes(Fighter f) => f.Side == 0 ? Enemies : Allies;
        List<Fighter> Friends(Fighter f) => f.Side == 0 ? Allies : Enemies;

        Fighter PickTarget(Fighter f)
        {
            var foes = Foes(f).Where(e => e.Alive).ToList();
            if (foes.Count == 0) return null;
            if (f.Def.Ranged) return foes[rng.Next(foes.Count)];
            var front = foes.Where(e => e.Front).ToList();
            return (front.Count > 0 ? front : foes).OrderBy(e => e.Slot).First();
        }

        float Damage(Fighter src, Fighter dst, float power)
        {
            float atk = src.Atk * Math.Max(0.1f, 1 + src.AtkUp + src.Buff("atk"));
            float def = dst.Def_ * Math.Max(0f, 1 + dst.DefUp + dst.Buff("def"));
            float d = atk * power * 60f / (60f + def);
            if (dst.Side == 0 && dst.Front) d *= 1 - Syn.Val(1);
            if (src.Side == 0 && dst.BurnLeft > 0 && KingShards >= 1) d *= 1.10f;   // 불꽃 조각: 화상 걸린 적에게 +10%
            if (dst.Side == 0 && KingShards >= 2) d *= .95f;                            // 서리 조각: 파티가 받는 피해 −5%
            return d * (0.92f + 0.16f * (float)rng.NextDouble());
        }

        void Hurt(Fighter src, Fighter dst, float amount, string kind, bool dot = false)
        {
            if (!dst.Alive) return;
            if (dst.Shield > 0) { var a = Math.Min(dst.Shield, amount); dst.Shield -= a; amount -= a; }
            dst.Hp -= amount;
            if (src != null && src.Side == 0) { Dealt.TryGetValue(src.Def.Id, out var x); Dealt[src.Def.Id] = x + amount; if (castingUlt) { UltDealt.TryGetValue(src.Def.Id, out var y); UltDealt[src.Def.Id] = y + amount; } }
            Events.Add(new BattleEvent { Kind = kind, Src = src, Dst = dst, Amount = amount, Chain = hitTier });
            if (src != null && !dot)
            {
                if (src.Lifesteal > 0) Mend(src, amount * src.Lifesteal, false);
                if (dst.Thorns > 0 && !src.Def.Ranged && src.Alive) { src.Hp -= amount * dst.Thorns; if (src.Hp <= 0) Ko(src); }
            }
            if (dst.Hp <= 0) { Ko(dst); if (src != null && src.Alive && src.KillHeal > 0) Mend(src, src.MaxHp * src.KillHeal); }
        }

        void Ko(Fighter f)
        {
            if (f.Hp > 0) return;
            f.Hp = 0; f.Shield = 0; f.BurnLeft = 0;
            Events.Add(new BattleEvent { Kind = "ko", Dst = f });
        }

        void Mend(Fighter f, float amount, bool show = true)
        {
            amount *= f.HealMul;
            if (!f.Alive) return;
            float before = f.Hp; f.Hp = Math.Min(f.MaxHp, f.Hp + amount);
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
            int spread = !ult ? 1 : kindOf == ChainKind.Pair && chain >= 2 ? 2 : kindOf == ChainKind.Big && chain >= 3 ? 99 : 1;
            bool big3 = ult && kindOf == ChainKind.Big && chain >= 3;
            List<Fighter> Single(Fighter first)
            {
                var list = new List<Fighter>(); if (first == null) return list;
                list.Add(first);
                list.AddRange(foes.Where(e => e != first).OrderBy(e => e.Hp).Take(spread - 1));
                return list;
            }
            int aliveBefore = foes.Count;
            switch (s.Effect)
            {
                case Effect.Strike: foreach (var t in Single(PickTarget(f))) Hurt(f, t, Damage(f, t, p), "hit"); break;
                case Effect.Cleave:
                    foreach (var t in foes) { Hurt(f, t, Damage(f, t, p), "hit"); if (big3 && t.Alive) Ignite(t, f.Atk * 0.4f, 3f); }
                    break;
                case Effect.Snipe: foreach (var t in Single(foes.OrderBy(e => e.Hp).FirstOrDefault())) Hurt(f, t, Damage(f, t, p), "hit"); break;
                case Effect.Burn: foreach (var t in Single(PickTarget(f))) { Hurt(f, t, Damage(f, t, p * 0.6f), "hit"); Ignite(t, f.Atk * p * 0.15f, 3f); } break;
                case Effect.Stun:
                    foreach (var t in Single(PickTarget(f)))
                    { Hurt(f, t, Damage(f, t, p), "hit"); if (Stun(t, ult ? 0.8f + 0.7f * chain : 1.0f)) Events.Add(new BattleEvent { Kind = "stun", Dst = t }); }
                    break;
                case Effect.Chill: foreach (var t in Single(PickTarget(f))) { Hurt(f, t, Damage(f, t, p), "hit"); for (int c = 0; c < (ult ? chain : 1); c++) Chill(t); } break;   // 연결 수만큼 약화가 쌓임 (3번이면 동상)
                case Effect.Heal: { var t = friends.OrderBy(a => a.Hp / a.MaxHp).FirstOrDefault(); if (t != null) Mend(t, f.Atk * p); break; }
                case Effect.HealAll:
                    foreach (var t in friends) { Mend(t, f.Atk * p); if (ult && chain >= 3) { t.Shield += f.Atk * p * 0.6f; Events.Add(new BattleEvent { Kind = "shield", Dst = t }); } }
                    break;
                case Effect.Shield:
                    {
                        var targets = ult ? friends.Where(a => a.Front).ToList() : friends.Where(a => a.Front).OrderBy(a => a.Hp / a.MaxHp).Take(1).ToList();
                        if (ult && chain >= 3) targets = friends;
                        if (targets.Count == 0) targets = friends.OrderBy(a => a.Hp / a.MaxHp).Take(1).ToList();
                        foreach (var t in targets)
                        {
                            t.Shield += f.Atk * p * 1.5f; Events.Add(new BattleEvent { Kind = "shield", Dst = t, Amount = f.Atk * p * 1.5f });
                            if (ult && chain >= 3) Mend(t, f.Atk * p * 0.5f);
                            if (signature && f.Def.Id == "guard") AddBuff(t, "def:철벽", 0.3f, 4f);
                        }
                        break;
                    }
            }
            if (!ult) return;
            // 동료별 연결 보너스 (고유 궁극기만)
            int kills = aliveBefore - foes.Count(e => e.Alive);
            if (signature) switch (f.Def.Id)
            {
                case "captain" when chain >= 2: foreach (var a in friends) AddBuff(a, "atk:돌진", 0.2f, 4f, a == f ? "공격↑" : null); break;
                case "elf" when chain >= 2: foreach (var t in foes.Where(e => e.Alive)) AddBuff(t, "def:화살", -0.4f, 4f, "방어↓"); break;
                case "mage" when chain >= 3: { var others = friends.Where(x => x != f).ToList(); if (others.Count > 0) AddBlocks(others[rng.Next(others.Count)].Slot, 1); break; }
                case "imp" when chain >= 3 && kills > 0: KingGauge = Math.Min(Data.KingCharge, KingGauge + 4f * kills); break;
                case "sprite": { var others = friends.Where(a => a != f).ToList(); if (others.Count > 0) AddBlocks(others[rng.Next(others.Count)].Slot, 1); break; }
                case "wolf" when kills > 0: AddBlocks(f.Slot, 1); break;
                case "bard" when chain >= 2: foreach (var a in friends) AddBuff(a, "atk:노래", 0.25f, 4f, a == f ? "공격↑" : null); break;
                case "ghost" when chain >= 3: f.Shield += f.MaxHp * 0.3f; Events.Add(new BattleEvent { Kind = "shield", Dst = f, Amount = f.MaxHp * 0.3f }); break;
                case "cat" when chain >= 2: AddBuff(f, "atk:냥", 0.3f, 4f, "공격↑"); break;
                case "veteran" when chain >= 2: AddBuff(f, "atk:일섬", 0.4f, 4f, "공격↑"); break;
                case "general" when chain >= 3: foreach (var t in foes.Where(e => e.Alive)) AddBuff(t, "atk:군기", -0.3f, 4f, "공격↓"); break;
            }
            // 마왕 지휘: 3연결이면 동료 모두 공격 +35%
            if (chain >= 3) foreach (var a in friends) AddBuff(a, "atk:지휘", 0.35f, 3f, a == f ? "마왕의 지휘" : null);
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
            Cast(owner, sk, mul * owner.UltMul * best, "ult", len);
            if (owner.TeamHeal > 0) foreach (var a in Allies.Where(a => a.Alive)) Mend(a, a.MaxHp * owner.TeamHeal);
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
                float d = atk * Data.KingPower * kingMul * 60f / (60f + t.Def_);
                Hurt(null, t, d, "hit");
                if (KingShards >= 1 && t.Alive) Ignite(t, atk * 0.3f, 3f);   // 불꽃 조각: 맞은 적에게 화상
            }
            hitTier = 0;
            if (KingShards >= 2) { var big = Enemies.Where(e => e.Alive).OrderByDescending(e => e.Hp).FirstOrDefault(); if (big != null && Stun(big, 2f)) Events.Add(new BattleEvent { Kind = "stun", Dst = big }); }   // 서리 조각: 가장 센 적 2초 얼림
            return true;
        }
    }
}
