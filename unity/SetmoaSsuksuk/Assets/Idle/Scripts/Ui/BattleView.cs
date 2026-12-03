using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using System.Linq;

namespace Ssuksuk.Idle
{
    /// <summary>
    /// Plays a finished Sim back on the field: the enemy at the top, your team at the bottom.
    /// Melee lunges, ranged shots fly, numbers float, the fallen fade. Also shows the two teams standing before a fight.
    /// </summary>
    public sealed class BattleView
    {
        sealed class Unit
        {
            public VisualElement root, art, hpFill, shieldFill, enFill;
            public Vector2 home;                    // percent of the field
            public Vector2 offset;                  // px, animated
            public float lungeT = 9, hitT = 9, castT = 9, dieT = -1, stunT;
            public Vector2 lungeDir;
            public float hp, maxHp, shield, energy, maxEnergy;
            public bool enemy, alive = true;
        }

        sealed class Fx { public VisualElement e; public float t, life; public Vector2 from, to; public bool rise; }

        readonly VisualElement field;
        readonly List<Unit> units = new();
        readonly List<Fx> fx = new();
        Sim sim;
        int next;
        public float T { get; private set; }
        public float Speed = 1f;
        public bool Playing => sim != null && !Finished;
        public bool Finished { get; private set; }
        public event Action<Sim> Ended;

        // Field positions (percent): slots 0-1 front row, 2-4 back row. The enemy stands mirrored at the top.
        static Vector2 Spot(int side, int slot)
        {
            // side view: front row nearer the middle, back row behind it; feet on the meadow
            float x = slot < 2 ? 37f : 15f;
            float y = slot < 2 ? (slot == 0 ? 66f : 86f) : 58f + (slot - 2) * 14f;
            if (slot >= 2) x += (slot - 2) % 2 == 1 ? 4f : 0f;
            return new Vector2(side == 0 ? x : 100f - x, y);
        }

        VisualElement clouds;
        public BattleView(VisualElement field, VisualElement clouds) { this.field = field; this.clouds = clouds; }

        public void Clear()
        {
            foreach (var u in units) u.root.RemoveFromHierarchy();
            foreach (var f in fx) f.e.RemoveFromHierarchy();
            units.Clear(); fx.Clear(); sim = null; Finished = false;
        }

        /// <summary>Both teams standing, before a fight.</summary>
        public void ShowLineup(Account a, int stage)
        {
            Clear();
            foreach (var e in Account.Enemies(stage)) Make(1, e.slot, e.def, e.level, e.star, 1, 1, 0, e.def.MaxEnergy);
            foreach (var (h, slot) in a.TeamList()) Make(0, slot, h.Def, a.EffectiveLevel(h), h.star, 1, 1, h.Def.StartEnergy, h.Def.MaxEnergy);
        }

        public void Play(Sim s)
        {
            Clear();
            sim = s; next = 0; T = -0.6f;
            foreach (var f in s.F) Make(f.side, f.slot, f.def, f.level, f.star, f.maxHp, f.maxHp, f.def.StartEnergy, f.maxEnergy);
            Banner("전투 시작!", 50f, 1.1f);
        }

        public void Skip()
        {
            if (sim == null || Finished) return;
            Finished = true;
            Ended?.Invoke(sim);
        }

        Unit Make(int side, int slot, HeroDef d, int level, int star, float hp, float maxHp, float en, float maxEn)
        {
            var u = new Unit { home = Spot(side, slot), enemy = side == 1, hp = hp, maxHp = maxHp, energy = en, maxEnergy = maxEn };
            var r = u.root = new VisualElement(); r.AddToClassList("unit"); if (u.enemy) r.AddToClassList("enemy");
            r.pickingMode = PickingMode.Ignore;
            var sh = new VisualElement(); sh.AddToClassList("shadow"); sh.style.backgroundImage = Art.Pixel("shadow"); r.Add(sh);
            u.art = new VisualElement(); u.art.AddToClassList("art"); u.art.style.backgroundImage = Art.Pixel(d.Art(star)); r.Add(u.art);
            var bars = new VisualElement(); bars.AddToClassList("bars"); r.Add(bars);
            var hpb = new VisualElement(); hpb.AddToClassList("hp"); bars.Add(hpb);
            u.hpFill = new VisualElement(); u.hpFill.AddToClassList("fill"); hpb.Add(u.hpFill);
            u.shieldFill = new VisualElement(); u.shieldFill.AddToClassList("shield"); hpb.Add(u.shieldFill);
            var enb = new VisualElement(); enb.AddToClassList("en"); bars.Add(enb);
            u.enFill = new VisualElement(); u.enFill.AddToClassList("fill"); enb.Add(u.enFill);
            var lv = new Label("Lv" + level); lv.AddToClassList("lv"); r.Add(lv);
            r.style.left = Length.Percent(u.home.x); r.style.top = Length.Percent(u.home.y);
            field.Add(r);
            units.Add(u);
            Bars(u);
            foreach (var o in units.OrderBy(o => o.home.y)) o.root.BringToFront();   // nearer (lower) ones in front
            return u;
        }

        static void Bars(Unit u)
        {
            u.hpFill.style.width = Length.Percent(100f * Mathf.Clamp01(u.hp / u.maxHp));
            u.shieldFill.style.width = Length.Percent(100f * Mathf.Clamp01(u.shield / u.maxHp));
            u.enFill.style.width = Length.Percent(100f * Mathf.Clamp01(u.energy / Mathf.Max(1, u.maxEnergy)));
        }

        Vector2 Px(Vector2 pct) => new(pct.x / 100f * field.resolvedStyle.width, pct.y / 100f * field.resolvedStyle.height);

        public void Tick(float dt)
        {
            float t = Time.time;
            if (clouds != null) clouds.style.translate = new Translate(-Mathf.Round(t * 6f % 2160f / 3f) * 3f, 0);
            // idle breathing for everyone, then the timeline
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.dieT >= 0)
                {
                    u.dieT += dt;
                    u.root.style.opacity = Mathf.Clamp01(1 - u.dieT / 0.6f);
                    u.root.style.translate = new Translate(0, u.dieT * 60f);
                    continue;
                }
                float bob = Mathf.Sin(t * 4f + i * 1.7f) > 0.2f ? -3f : 0f;   // one game pixel (3 units) up and down
                u.lungeT += dt; u.hitT += dt; u.castT += dt;
                Vector2 off = Vector2.zero;
                if (u.lungeT < 0.3f) off += u.lungeDir * Mathf.Sin(u.lungeT / 0.3f * Mathf.PI) * 70f;
                if (u.hitT < 0.25f) off += new Vector2(Mathf.Sin(u.hitT * 80f) * 10f * (1 - u.hitT / 0.25f), 0);
                if (u.castT < 0.45f) off.y -= Mathf.Round(Mathf.Sin(u.castT / 0.45f * Mathf.PI) * 10f) * 3f;   // skill: a hop
                off.y += bob;
                u.root.style.translate = new Translate(Mathf.Round(off.x / 3f) * 3f, Mathf.Round(off.y / 3f) * 3f);
                u.art.style.scale = new Scale(new Vector3(u.enemy ? -1 : 1, 1, 1));
                u.art.style.unityBackgroundImageTintColor = u.hitT < 0.15f ? new Color(1, 0.55f, 0.55f) : u.stunT > 0 ? new Color(0.7f, 0.7f, 0.85f) : Color.white;
                if (u.stunT > 0) u.stunT -= dt * Speed;
            }
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                var f = fx[i];
                f.t += dt;
                float k = Mathf.Clamp01(f.t / f.life);
                if (f.rise) { f.e.style.translate = new Translate(0, -90f * k); f.e.style.opacity = 1 - k * k; }
                else { var p = Vector2.Lerp(f.from, f.to, k); f.e.style.left = p.x; f.e.style.top = p.y - Mathf.Sin(k * Mathf.PI) * 40f; }
                if (f.t >= f.life) { f.e.RemoveFromHierarchy(); fx.RemoveAt(i); }
            }
            if (sim == null || Finished) return;
            T += dt * Speed;
            while (next < sim.Log.Count && sim.Log[next].t <= T) Apply(sim.Log[next++]);
            if (next >= sim.Log.Count && T > sim.Log[^1].t + 1.0f) { Finished = true; Ended?.Invoke(sim); }
        }

        void Apply(BattleEvent e)
        {
            var src = e.src >= 0 ? units[e.src] : null;
            var dst = e.dst >= 0 ? units[e.dst] : null;
            switch (e.kind)
            {
                case Ev.Attack:
                    if (src == null || dst == null) break;
                    var fd = sim.F[e.src].def;
                    if (HeroDb.Melee(fd.Job) || fd.Job == Job.Sneak)
                    {
                        var d = Px(dst.home) - Px(src.home);
                        src.lungeDir = d.normalized; src.lungeT = 0;
                    }
                    else Shot(src, dst, HeroDb.ElementColor[(int)fd.Element], 0.22f);
                    src.energy = Mathf.Min(src.maxEnergy, src.energy + 10); Bars(src);
                    break;
                case Ev.Skill:
                    if (src == null) break;
                    var sd = sim.F[e.src];
                    src.castT = 0; src.energy = 0; Bars(src);
                    Float(src, sd.def.NameAt(sd.star) + "!", "note", 0.9f, -150f);
                    if (dst != null && !HeroDb.Melee(sd.def.Job)) Shot(src, dst, HeroDb.ElementColor[(int)sd.def.Element], 0.3f, 64f);
                    break;
                case Ev.Damage:
                    if (dst == null) break;
                    float left = e.amount;
                    float ab = Mathf.Min(dst.shield, left); dst.shield -= ab; dst.hp -= left - ab;
                    dst.hitT = 0; dst.energy = Mathf.Min(dst.maxEnergy, dst.energy + 6); Bars(dst);
                    Float(dst, Fmt.N(e.amount) + (e.crit ? "!" : ""), e.crit ? "crit" : null, 0.8f);
                    if (e.strong) Float(dst, "효과 좋음", "note", 0.8f, -40f);
                    break;
                case Ev.Heal:
                    if (dst == null || e.amount < 1) break;
                    dst.hp = Mathf.Min(dst.maxHp, dst.hp + e.amount); Bars(dst);
                    Float(dst, "+" + Fmt.N(e.amount), "heal", 0.8f);
                    break;
                case Ev.Shield:
                    if (dst == null) break;
                    dst.shield += e.amount; Bars(dst);
                    Float(dst, "보호막", "shield", 0.8f);
                    break;
                case Ev.Stun:
                    if (dst == null) break;
                    dst.stunT = e.amount;
                    Float(dst, "기절", "note", 0.9f, -40f);
                    break;
                case Ev.Die:
                    if (dst == null) break;
                    dst.alive = false; dst.hp = 0; Bars(dst); dst.dieT = 0;
                    break;
            }
        }

        void Float(Unit u, string text, string cls, float life, float dy = -110f)
        {
            var l = new Label(text); l.AddToClassList("float"); if (cls != null) l.AddToClassList(cls);
            l.pickingMode = PickingMode.Ignore;
            var p = Px(u.home);
            l.style.left = p.x + UnityEngine.Random.Range(-30f, 30f); l.style.top = p.y + dy - 150f;
            field.Add(l);
            fx.Add(new Fx { e = l, life = life, rise = true });
        }

        void Shot(Unit a, Unit b, string color, float life, float size = 40f)
        {
            var s = new VisualElement(); s.AddToClassList("shot"); s.pickingMode = PickingMode.Ignore;
            ColorUtility.TryParseHtmlString(color, out var c);
            size = Mathf.Round(size / 6f) * 3f; s.style.backgroundColor = c; s.style.width = size; s.style.height = size; s.style.marginLeft = -size / 2; s.style.marginTop = -size / 2;
            var from = Px(a.home) + new Vector2(0, -96); var to = Px(b.home) + new Vector2(0, -96);
            s.style.left = from.x; s.style.top = from.y;
            field.Add(s);
            fx.Add(new Fx { e = s, life = life, from = from, to = to });
        }

        void Banner(string text, float yPct, float life)
        {
            var l = new Label(text); l.AddToClassList("banner"); l.pickingMode = PickingMode.Ignore;
            l.style.top = Length.Percent(yPct); field.Add(l);
            fx.Add(new Fx { e = l, life = life, rise = true });
        }
    }
}
