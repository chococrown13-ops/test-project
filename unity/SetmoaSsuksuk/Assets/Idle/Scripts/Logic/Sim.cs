using System;
using System.Collections.Generic;
using System.Linq;

namespace Ssuksuk.Idle
{
    public enum Ev { Attack, Skill, Damage, Heal, Shield, Stun, Die, End }

    /// <summary>One thing that happened in a fight, for the view to replay at its time.</summary>
    public struct BattleEvent
    {
        public float t;
        public Ev kind;
        public int src, dst;        // fighter indices (-1 = none)
        public float amount;
        public bool crit, strong;   // strong: element advantage
    }

    public sealed class Fighter
    {
        public int index, side, slot;        // side 0 = player (bottom), 1 = enemy (top); slot 0-1 front, 2-4 back
        public HeroDef def;
        public int level, star;
        public float hp, maxHp, atk, def_, spd, energy, maxEnergy, shield, stunT, atkT, rageMul = 1f;
        public bool alive = true;
        public float dealt, healed, taken;
        public SkillDef active;              // what a full energy bar does
        public Passive passive; public float pv;   // always-on skill and its value
        public float critChance, critMul = 1.6f, energyMul = 1f;
        public bool Front => slot < 2;
    }

    /// <summary>
    /// The auto battle: no input, fixed 0.1-second steps, seeded, so the same teams always fight the same way.
    /// Runs to the end at once and returns the timeline the view plays back.
    /// </summary>
    public sealed class Sim
    {
        public const float Dt = 0.1f, TimeLimit = 60f;   // a fight lasts about 30 seconds; at 60 the defender wins
        public readonly List<Fighter> F = new();
        public readonly List<BattleEvent> Log = new();
        public int Winner = -1;              // 0 the player, 1 the enemy (also when time runs out)
        public float T;
        readonly Random rng;

        public Sim(int seed) { rng = new Random(seed); }

        public void Add(int side, int slot, HeroDef d, int level, int star, Nature n = null, SkillDef active = null, SkillDef passive = null)
        {
            var s = HeroDb.Stats(d, level, star);
            n ??= Traits.Natures[8];
            var f = new Fighter
            {
                index = F.Count, side = side, slot = slot, def = d, level = level, star = star,
                hp = s.hp * n.Hp, maxHp = s.hp * n.Hp, atk = s.atk * n.Atk, def_ = s.def * n.Def, spd = s.spd * n.Spd,
                energy = d.StartEnergy, maxEnergy = d.MaxEnergy, atkT = 0.4f + 0.12f * slot,
                active = active ?? Traits.Signature(d),
                critChance = d.Job == Job.Sneak ? 0.25f : 0.08f,
            };
            if (passive != null)
            {
                f.passive = passive.Passive; f.pv = passive.Value;
                switch (passive.Passive)
                {
                    case Passive.AtkUp: f.atk *= 1 + f.pv; break;
                    case Passive.HpUp: f.maxHp *= 1 + f.pv; f.hp = f.maxHp; break;
                    case Passive.DefUp: f.def_ *= 1 + f.pv; break;
                    case Passive.SpdUp: f.spd *= 1 + f.pv; break;
                    case Passive.StartEnergy: f.energy = Math.Min(f.maxEnergy - 1, f.energy + f.pv); break;
                    case Passive.CritChance: f.critChance += f.pv; break;
                    case Passive.CritDamage: f.critMul += f.pv; break;
                    case Passive.Focus: f.energyMul += f.pv; break;
                    case Passive.Legend: f.atk *= 1 + f.pv; f.maxHp *= 1 + f.pv; f.hp = f.maxHp; f.def_ *= 1 + f.pv; f.spd *= 1 + f.pv; break;
                }
            }
            F.Add(f);
        }

        void ApplySynergy()
        {
            for (int side = 0; side < 2; side++)
                foreach (var g in F.Where(f => f.side == side).GroupBy(f => f.def.Element))
                {
                    float b = HeroDb.SynergyBonus[Math.Min(5, g.Count())];
                    foreach (var f in g) { f.maxHp *= 1 + b; f.hp = f.maxHp; f.atk *= 1 + b; }
                }
        }

        public void Run()
        {
            ApplySynergy();
            for (T = 0; T < TimeLimit; T += Dt)
            {
                bool second = Math.Abs(T % 1f) < Dt * 0.5f;
                foreach (var f in F)
                {
                    if (!f.alive) continue;
                    if (second && f.passive == Passive.Regen && f.hp < f.maxHp) Heal(f, f, f.maxHp * f.pv);
                    if (f.stunT > 0) { f.stunT -= Dt; continue; }
                    f.atkT -= Dt;
                    if (f.atkT > 0) continue;
                    f.atkT = 1f / f.spd;
                    if (f.energy >= f.maxEnergy) { Cast(f); f.energy = 0; }
                    else Strike(f);
                    if (Done()) return;
                }
            }
            Winner = 1; Push(Ev.End, -1, -1, 0);
        }

        bool Done()
        {
            for (int side = 0; side < 2; side++)
                if (!F.Any(f => f.side == side && f.alive)) { Winner = 1 - side; Push(Ev.End, -1, -1, 0); return true; }
            return false;
        }

        IEnumerable<Fighter> Foes(Fighter f) => F.Where(o => o.alive && o.side != f.side);
        IEnumerable<Fighter> Friends(Fighter f) => F.Where(o => o.alive && o.side == f.side);

        Fighter PickTarget(Fighter f)
        {
            var foes = Foes(f).ToList();
            if (foes.Count == 0) return null;
            if (f.def.Job == Job.Sneak)
            {
                var back = foes.Where(o => !o.Front).ToList();
                if (back.Count > 0) return back.OrderBy(o => o.hp).First();
            }
            var front = foes.Where(o => o.Front).ToList();
            var pool = front.Count > 0 ? front : foes;
            // Melee hits the enemy across from it; ranged spreads its shots.
            if (HeroDb.Melee(f.def.Job)) return pool.OrderBy(o => Math.Abs(Lane(o) - Lane(f))).ThenBy(o => o.slot).First();
            return pool[rng.Next(pool.Count)];
        }

        static float Lane(Fighter f) => f.slot < 2 ? (f.slot == 0 ? 0.33f : 0.67f) : (f.slot - 2) * 0.5f;

        void Strike(Fighter f)
        {
            var t = PickTarget(f);
            if (t == null) return;
            Push(Ev.Attack, f.index, t.index, 0);
            Hit(f, t, 1f, true);
            f.energy = Math.Min(f.maxEnergy, f.energy + 10 * f.energyMul);
        }

        void Hit(Fighter f, Fighter t, float mul, bool canCrit)
        {
            bool strong = HeroDb.Beats(f.def.Element, t.def.Element);
            bool crit = canCrit && rng.NextDouble() < f.critChance;
            float rage = f.passive == Passive.LowHpRage && f.hp < f.maxHp * 0.5f ? 1 + f.pv : 1f;
            float dmg = f.atk * f.rageMul * rage * mul * 100f / (100f + t.def_) * (strong ? HeroDb.AdvantageMul : 1f) * (crit ? f.critMul : 1f);
            dmg *= 0.92f + 0.16f * (float)rng.NextDouble();
            float absorbed = Math.Min(t.shield, dmg);
            t.shield -= absorbed;
            float real = dmg - absorbed;
            t.hp -= real; t.taken += dmg; f.dealt += dmg;
            t.energy = Math.Min(t.maxEnergy, t.energy + 6 * t.energyMul);
            Push(Ev.Damage, f.index, t.index, dmg, crit, strong);
            if (t.hp <= 0 && t.alive) { t.alive = false; t.hp = 0; Push(Ev.Die, f.index, t.index, 0); }
            if (t.passive == Passive.Thorns && t.alive && f.alive && HeroDb.Melee(f.def.Job))
            {
                float back = dmg * t.pv; f.hp -= back; t.dealt += back;
                Push(Ev.Damage, t.index, f.index, back);
                if (f.hp <= 0) { f.alive = false; f.hp = 0; Push(Ev.Die, t.index, f.index, 0); }
            }
        }

        void Heal(Fighter f, Fighter t, float amount)
        {
            float a = Math.Min(amount, t.maxHp - t.hp);
            t.hp += a; f.healed += a;
            Push(Ev.Heal, f.index, t.index, a);
        }

        void Shield(Fighter f, Fighter t, float amount)
        {
            t.shield += amount;
            Push(Ev.Shield, f.index, t.index, amount);
        }

        void Cast(Fighter f)
        {
            var d = f.def;
            var target = PickTarget(f);
            Push(Ev.Skill, f.index, target?.index ?? -1, 0);
            var sk = f.active ?? Traits.Signature(d);
            float p = sk.Power;
            bool sig = sk.Id == "s-" + d.Id;          // the species' own skill keeps its special touches
            switch (sk.Effect)
            {
                case Effect.Shield: Shield(f, f, f.atk * p * 1.5f + f.maxHp * 0.08f); break;
                case Effect.ShieldAll: foreach (var o in Friends(f).ToList()) Shield(f, o, f.atk * p + o.maxHp * 0.05f); break;
                case Effect.Heal:
                    var low = Friends(f).OrderBy(o => o.hp / o.maxHp).First();
                    Heal(f, low, f.atk * p * 1.4f); break;
                case Effect.HealAll:
                    foreach (var o in Friends(f).ToList()) Heal(f, o, f.atk * p * 0.8f);
                    if (target != null && sig && d.Skill == "mountain") Hit(f, target, 1.6f, false);
                    break;
                case Effect.Nuke:
                    if (target == null) break;
                    Hit(f, target, p, true);
                    foreach (var o in Foes(f).Where(o => o != target && o.Front == target.Front).ToList()) Hit(f, o, p * 0.35f, false);
                    if (sig && d.Skill == "charm" && target.alive) Stun(f, target, 2.0f);
                    break;
                case Effect.Aoe: foreach (var o in Foes(f).ToList()) Hit(f, o, p, false); break;
                case Effect.Snipe:
                    var weak = Foes(f).OrderBy(o => o.hp).FirstOrDefault();
                    if (weak != null) Hit(f, weak, p, true);
                    if (sig && d.Skill == "reap" && weak != null && !weak.alive) f.energy = f.maxEnergy * 0.5f;
                    break;
                case Effect.Stun:
                    if (target == null) break;
                    Hit(f, target, p, false);
                    if (target.alive) Stun(f, target, sig && d.Skill == "judge" ? 1.6f : 1.2f);
                    if (sig && d.Skill == "judge") Shield(f, f, f.maxHp * 0.12f);
                    break;
                case Effect.Drain:
                    if (target == null) break;
                    float before = f.dealt;
                    Hit(f, target, p, true);
                    Heal(f, f, (f.dealt - before) * 0.6f);
                    break;
                case Effect.Rage:
                    Heal(f, f, f.maxHp * 0.18f);
                    f.rageMul *= 1.25f; f.def_ *= 1.2f;
                    break;
                case Effect.Pierce:
                    foreach (var o in Foes(f).OrderBy(o => o.slot).Take(3).ToList()) Hit(f, o, p, false);
                    break;
            }
        }

        void Stun(Fighter f, Fighter t, float s) { t.stunT = Math.Max(t.stunT, s); Push(Ev.Stun, f.index, t.index, s); }

        void Push(Ev k, int src, int dst, float amount, bool crit = false, bool strong = false) =>
            Log.Add(new BattleEvent { t = T, kind = k, src = src, dst = dst, amount = amount, crit = crit, strong = strong });

        /// <summary>A stage fight between the account's team and the stage's enemies.</summary>
        public static Sim ForStage(Account a, int stage)
        {
            var s = new Sim(stage * 31 + a.TeamPower() + a.TeamList().Sum(t => t.h.nature));
            foreach (var (h, slot) in a.TeamList()) s.Add(0, slot, h.Def, a.EffectiveLevel(h), h.star, h.Nature, h.ActiveSkill, h.PassiveSkill);
            // Wild spirits use their own skill, and from level 5 their element's passive.
            foreach (var e in Account.Enemies(stage)) s.Add(1, e.slot, e.def, e.level, e.star, null, null, e.level >= 5 ? Traits.Learnset(e.def)[1] : null);
            s.Run();
            return s;
        }
    }
}
