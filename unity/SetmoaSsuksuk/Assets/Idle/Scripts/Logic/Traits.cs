using System.Collections.Generic;
using System.Linq;

namespace Ssuksuk.Idle
{
    /// <summary>A nature: every caught spirit has one; it nudges two stats (like a Pokémon nature).</summary>
    public sealed class Nature
    {
        public string Name, Up, Down;      // Up/Down: "체력" "공격" "방어" "속도" or null
        public float Hp = 1, Atk = 1, Def = 1, Spd = 1;
    }

    public enum Passive { None, AtkUp, HpUp, DefUp, SpdUp, StartEnergy, Regen, Thorns, LowHpRage, CritChance, Focus, CritDamage, Legend }

    /// <summary>A skill a spirit can learn: an active one (fires on a full energy bar) or a passive one (always on).</summary>
    public sealed class SkillDef
    {
        public string Id, Name, Text;
        public bool Active;
        public Effect Effect; public float Power;          // active
        public Passive Passive; public float Value;        // passive
        public int LearnLevel;                              // learned at this level
        public int NeedStage = 1;                           // and only from this evolution stage
    }

    public static class Traits
    {
        public static readonly Nature[] Natures =
        {
            N("용감한", "공격", "속도", atk: 1.10f, spd: 0.95f),
            N("신중한", "방어", "공격", def: 1.10f, atk: 0.95f),
            N("성급한", "속도", "방어", spd: 1.10f, def: 0.95f),
            N("든든한", "체력", "속도", hp: 1.10f, spd: 0.95f),
            N("날쌘", "속도", "체력", spd: 1.08f, hp: 0.96f),
            N("사나운", "공격", "방어", atk: 1.08f, def: 0.96f),
            N("꼼꼼한", "방어", "속도", def: 1.08f, spd: 0.96f),
            N("느긋한", "체력", "공격", hp: 1.08f, atk: 0.96f),
            N("온순한", null, null),
            N("차분한", null, null),
        };

        static Nature N(string name, string up, string down, float hp = 1, float atk = 1, float def = 1, float spd = 1) =>
            new() { Name = name, Up = up, Down = down, Hp = hp, Atk = atk, Def = def, Spd = spd };

        // Spirits of one species share their name and base stats; only the nature differs from one caught spirit to the next.
        public static Nature NatureOf(int i) => Natures[((i % Natures.Length) + Natures.Length) % Natures.Length];

        // ---------------------------------------------------------------- skills
        static readonly Dictionary<string, SkillDef> byId = new();
        public static SkillDef Skill(string id) => id != null && byId.TryGetValue(id, out var s) ? s : null;

        static SkillDef A(string id, string name, string text, Effect e, float p, int lv, int stage = 1) =>
            Add(new SkillDef { Id = id, Name = name, Text = text, Active = true, Effect = e, Power = p, LearnLevel = lv, NeedStage = stage });
        static SkillDef P(string id, string name, string text, Passive k, float v, int lv, int stage = 1) =>
            Add(new SkillDef { Id = id, Name = name, Text = text, Active = false, Passive = k, Value = v, LearnLevel = lv, NeedStage = stage });
        static SkillDef Add(SkillDef s) { byId[s.Id] = s; return s; }

        static readonly SkillDef[] JobActive =
        {
            A("j-guard", "수호의 외침", "우리 편 모두에게 보호막을 씌워요.", Effect.ShieldAll, 1.0f, 15),
            A("j-brawler", "강타", "앞의 적을 세게 쳐서 잠깐 기절시켜요.", Effect.Stun, 1.8f, 15),
            A("j-shooter", "연사", "줄지어 선 적 셋을 꿰뚫어 쏴요.", Effect.Pierce, 1.6f, 15),
            A("j-mage", "원소 폭발", "적 모두에게 원소의 힘을 터뜨려요.", Effect.Aoe, 1.0f, 15),
            A("j-sneak", "그림자 일격", "체력이 가장 낮은 적의 급소를 노려요.", Effect.Snipe, 2.6f, 15),
        };
        static readonly SkillDef[] ElementActive =
        {
            A("e-fire", "불꽃 폭풍", "불길로 적 모두를 태워요.", Effect.Aoe, 1.25f, 35, 2),
            A("e-water", "물의 치유", "맑은 물로 우리 편 모두를 고쳐요.", Effect.HealAll, 1.1f, 35, 2),
            A("e-grass", "덩굴 속박", "덩굴로 적을 묶어 기절시켜요.", Effect.Stun, 1.6f, 35, 2),
            A("e-earth", "대지의 방패", "땅의 기운으로 우리 편 모두를 지켜요.", Effect.ShieldAll, 1.3f, 35, 2),
            A("e-wind", "돌풍", "회오리로 적 셋을 휩쓸어요.", Effect.Pierce, 1.9f, 35, 2),
            A("e-light", "빛줄기", "한 줄기 빛으로 적 하나를 크게 쳐요.", Effect.Nuke, 2.8f, 35, 2),
        };
        static readonly SkillDef[] ElementPassive =
        {
            P("p-fire", "열기", "공격력이 12% 올라요.", Passive.AtkUp, 0.12f, 5),
            P("p-water", "물결", "체력이 12% 올라요.", Passive.HpUp, 0.12f, 5),
            P("p-grass", "광합성", "1초마다 체력을 1.5%씩 되찾아요.", Passive.Regen, 0.015f, 5),
            P("p-earth", "단단함", "방어력이 20% 올라요.", Passive.DefUp, 0.20f, 5),
            P("p-wind", "순풍", "공격 속도가 12% 빨라져요.", Passive.SpdUp, 0.12f, 5),
            P("p-light", "축복", "에너지를 30 채운 채 싸움을 시작해요.", Passive.StartEnergy, 30f, 5),
        };
        static readonly SkillDef[] JobPassive =
        {
            P("q-guard", "가시", "때린 적에게 받은 피해의 15%를 돌려줘요.", Passive.Thorns, 0.15f, 25),
            P("q-brawler", "투지", "체력이 절반 아래면 주는 피해가 25% 늘어요.", Passive.LowHpRage, 0.25f, 25),
            P("q-shooter", "명중", "치명타 확률이 12% 올라요.", Passive.CritChance, 0.12f, 25),
            P("q-mage", "집중", "에너지가 30% 더 빨리 차요.", Passive.Focus, 0.30f, 25),
            P("q-sneak", "급소", "치명타 피해가 40% 늘어요.", Passive.CritDamage, 0.40f, 25),
        };
        public static readonly SkillDef Legend = P("p-legend", "전설의 기운", "모든 능력치가 8% 올라요.", Passive.Legend, 0.08f, 60, 3);

        /// <summary>The signature skill of a species: its own active skill, known from level 1.</summary>
        public static SkillDef Signature(HeroDef d)
        {
            var id = "s-" + d.Id;
            if (!byId.TryGetValue(id, out var s)) s = A(id, d.Names[0] + "의 기술", d.SkillText, d.Effect, d.Power, 1);
            s.Name = SignatureName(d); return s;
        }
        static string SignatureName(HeroDef d) => d.Skill switch
        {
            "guardup" => "가시 방패", "taunt" => "껍데기 외침", "judge" => "집게 내려치기", "shell" => "등딱지 숲",
            "foxfire" => "여우불", "boulder" => "번개 낙하", "charm" => "구름 감싸기", "snipe" => "정조준",
            "reap" => "별똥 낚아채기", "blink" => "그림자 걸음", "bonk" => "떡잎 후려치기", "drag" => "쪼아 묶기",
            "wave" => "빙글 구르기", "roar" => "땅 박차기", "devour" => "뜨거운 숨", "heal" => "꽃잎 치유",
            "ttukttak" => "반딧불 축복", "mountain" => "빛 촉수", "beam" => "불길 뿜기", "glide" => "바람 할퀴기",
            _ => "고유 기술",
        };

        /// <summary>Every skill a species can learn, in the order it learns them.</summary>
        public static List<SkillDef> Learnset(HeroDef d) => new()
        {
            Signature(d),
            ElementPassive[(int)d.Element],
            JobActive[(int)d.Job],
            JobPassive[(int)d.Job],
            ElementActive[(int)d.Element],
            Legend,
        };

        public static bool Knows(OwnedHero h, SkillDef s) => h.level >= s.LearnLevel && h.star >= s.NeedStage;
        public static IEnumerable<SkillDef> Known(OwnedHero h) => Learnset(h.Def).Where(s => Knows(h, s));
    }
}
