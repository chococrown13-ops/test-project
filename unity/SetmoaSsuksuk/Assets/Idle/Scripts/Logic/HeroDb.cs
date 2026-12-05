using System.Collections.Generic;

namespace Ssuksuk.Idle
{
    public enum Element { Fire, Water, Grass, Earth, Wind, Light }
    public enum Job { Guard, Brawler, Shooter, Mage, Sneak }

    /// <summary>What a full energy bar does. Each hero's skill key maps to one of these.</summary>
    public enum Effect { Shield, ShieldAll, Heal, HealAll, Nuke, Aoe, Snipe, Stun, Drain, Rage, Pierce }

    public sealed class HeroDef
    {
        public string Id, Skill, SkillText;
        public string[] Names;      // the name at each of the three stars (evolution stages)
        public int Tier;            // 1..5: rarity
        public Element Element;
        public Job Job;
        public int StartEnergy, MaxEnergy;
        public Effect Effect;
        public float Power;         // the skill's damage or healing, as a multiple of attack

        public string NameAt(int star) => Names[System.Math.Clamp(star, 1, 3) - 1];
        public string Art(int star) => Id + "-" + System.Math.Clamp(star, 1, 3);
    }

    /// <summary>
    /// The 23 spirits, with the web game's names, evolutions, elements, jobs and skills. Numbers for growth and fights.
    /// </summary>
    public static class HeroDb
    {
        public static readonly List<HeroDef> All = new();
        public static readonly Dictionary<string, HeroDef> ById = new();

        public static readonly string[] ElementName = { "불", "물", "풀", "땅", "바람", "빛" };
        public static readonly string[] JobName = { "수호자", "전사", "사수", "마법사", "암살자" };
        public static readonly string[] ElementColor = { "#EF6A2A", "#3A9BE0", "#4CAF50", "#A0763E", "#7FB0D6", "#E8B820" };

        /// <summary>Who beats whom: fire > grass > water > fire, earth > wind > light > earth.</summary>
        public static bool Beats(Element a, Element b) =>
            (a == Element.Fire && b == Element.Grass) || (a == Element.Grass && b == Element.Water) || (a == Element.Water && b == Element.Fire) ||
            (a == Element.Earth && b == Element.Wind) || (a == Element.Wind && b == Element.Light) || (a == Element.Light && b == Element.Earth);
        public const float AdvantageMul = 1.3f;

        /// <summary>Same-element heroes in a team: health and attack bonus by count (index = count).</summary>
        public static readonly float[] SynergyBonus = { 0, 0, 0.05f, 0.10f, 0.16f, 0.24f };

        // Level-1 stats by job: health, attack, defence, attacks per second.
        static readonly (float hp, float atk, float def, float spd)[] Base =
        {
            (900, 48, 40, 0.80f),  // guard
            (760, 66, 26, 0.90f),  // brawler
            (540, 80, 12, 1.00f),  // shooter
            (520, 76, 10, 0.85f),  // mage
            (580, 86, 14, 1.10f),  // sneak
        };
        /// <summary>Health scale that sets the length of a fight (about 30 seconds on average; the limit is 60).</summary>
        public const float HpScale = 1.5f;
        public static bool Melee(Job j) => j == Job.Guard || j == Job.Brawler;

        /// <summary>Stats of a hero at a level and star, before team bonuses.</summary>
        public static (float hp, float atk, float def, float spd) Stats(HeroDef d, int level, int star)
        {
            var b = Base[(int)d.Job];
            float tier = 1f + 0.09f * (d.Tier - 1);
            float lv = 1f + 0.11f * (level - 1) + 0.0012f * (level - 1) * (level - 1);
            float st = star == 1 ? 1f : star == 2 ? 1.55f : 2.3f;
            float k = tier * lv * st;
            return (b.hp * k * HpScale, b.atk * k, b.def * (0.6f + 0.4f * k), b.spd);
        }

        public static int Power(HeroDef d, int level, int star)
        {
            var s = Stats(d, level, star);
            return (int)(s.hp * 0.1f + s.atk * 1.6f * s.spd + s.def * 1.5f);
        }

        static void H(string id, string name, string n2, string n3, int tier, Element el, Job job, int start, int max, string skill, string text)
        {
            var (eff, pow) = skill switch
            {
                "guardup" => (Effect.Shield, 1.6f),
                "taunt" => (Effect.Shield, 2.2f),
                "judge" => (Effect.Stun, 1.4f),
                "shell" => (Effect.ShieldAll, 1.3f),
                "foxfire" => (Effect.Nuke, 2.4f),
                "boulder" => (Effect.Nuke, 2.2f),
                "charm" => (Effect.Nuke, 3.0f),
                "snipe" => (Effect.Snipe, 2.6f),
                "reap" => (Effect.Snipe, 3.2f),
                "blink" => (Effect.Snipe, 2.8f),
                "bonk" => (Effect.Stun, 2.0f),
                "drag" => (Effect.Drain, 2.2f),
                "wave" => (Effect.Aoe, 1.1f),
                "roar" => (Effect.Aoe, 1.2f),
                "devour" => (Effect.Rage, 1.0f),
                "heal" => (Effect.Heal, 2.6f),
                "ttukttak" => (Effect.HealAll, 1.2f),
                "mountain" => (Effect.HealAll, 1.5f),
                "beam" => (Effect.Pierce, 2.0f),
                "glide" => (Effect.Snipe, 2.7f),
                _ => (Effect.Nuke, 2f),
            };
            var d = new HeroDef
            {
                Id = id, Names = new[] { name, n2, n3 }, Tier = tier, Element = el, Job = job,
                StartEnergy = start, MaxEnergy = max, Skill = skill, SkillText = text, Effect = eff, Power = pow,
            };
            All.Add(d); ById[id] = d;
        }

        static HeroDb()
        {
            H("dochi", "뾰롱", "뾰로롱", "가시뾰롱", 1, Element.Earth, Job.Guard, 0, 80, "guardup", "가시를 곤두세워 피해를 막는 보호막을 둘러요.");
            H("bulttong", "화르미", "화르륵", "화르르왕", 1, Element.Fire, Job.Mage, 20, 70, "foxfire", "불꽃을 던져 마법 피해를 줘요.");
            H("mulbang", "퐁당이", "찰랑이", "출렁이", 1, Element.Water, Job.Shooter, 0, 60, "snipe", "물총을 쏘아 체력이 가장 낮은 적을 맞혀요.");
            H("saessak", "싹싹이", "쑥쑥이", "무럭이", 1, Element.Grass, Job.Brawler, 0, 70, "bonk", "떡잎으로 후려쳐 피해를 주고 잠깐 기절시켜요.");
            H("somteol", "삐약이", "파닥이", "휘리릭", 1, Element.Wind, Job.Sneak, 0, 60, "drag", "부리로 쪼아 피해를 주고 묶고, 제 체력을 채워요.");
            H("buong", "부엉이", "부엉부엉", "달부엉", 1, Element.Light, Job.Guard, 0, 80, "guardup", "날개를 펼쳐 빛나는 보호막을 둘러요.");
            H("beongae", "찌릿이", "찌르릉", "우르릉", 2, Element.Light, Job.Mage, 20, 70, "boulder", "번개를 떨어뜨려 맞은 적과 그 둘레에 피해를 주고, 맞은 적은 잠시 기술을 못 써요(침묵).");
            H("jogak", "데굴이", "데구르", "쿵쿵이", 2, Element.Earth, Job.Brawler, 20, 80, "wave", "빙글 굴러 둘레의 적 모두에게 피해를 주고 잠시 침묵시켜요.");
            H("dalpaeng", "꼬물이", "소라꼬물", "꼬물성", 2, Element.Water, Job.Guard, 30, 100, "taunt", "껍데기 속에서 소리쳐 둘레의 적이 자기만 때리게 하고 보호막을 둘러요.");
            H("geurimja", "쪼르르", "살금이", "어스름", 2, Element.Wind, Job.Sneak, 0, 60, "blink", "그림자를 타고 가장 약한 적 뒤로 가 할퀴어요.");
            H("dukkeobi", "뜨거비", "부글거비", "용암거비", 2, Element.Fire, Job.Brawler, 20, 80, "devour", "뜨거운 김을 들이마셔 체력을 채우고 공격력과 방어력이 올라요.");
            H("kkotsasum", "사뿐이", "꽃사뿐", "봄사뿐", 3, Element.Grass, Job.Mage, 30, 80, "heal", "꽃잎을 날려 체력이 가장 낮은 우리 편을 고쳐요.");
            H("eoreum", "뒤뚱이", "미끄덩", "꽁꽁대장", 3, Element.Water, Job.Shooter, 0, 70, "snipe", "얼음 송곳을 쏘아 체력이 가장 낮은 적을 꿰뚫어요.");
            H("dudeoji", "꼼지락", "파고파", "우지끈", 3, Element.Earth, Job.Brawler, 0, 70, "roar", "땅을 박차 둘레에 피해를 주고 공격력이 올라요.");
            H("bandi", "반짝이", "초롱이", "달빛이", 3, Element.Light, Job.Mage, 20, 80, "ttukttak", "불빛을 뿌려 우리 편 모두의 체력을 채우고 공격 속도를 올려요.");
            H("kongkong", "콩알이", "콩깍이", "완두대포", 3, Element.Grass, Job.Shooter, 0, 70, "snipe", "단단한 콩알을 쏘아 체력이 가장 낮은 적을 맞혀요.");
            H("yongamge", "뜨끈게", "부글게", "활활게", 4, Element.Fire, Job.Guard, 40, 100, "judge", "집게로 땅을 내리쳐 둘레의 적을 멈춰 세우고 보호막을 둘러요.");
            H("gureumyang", "몽글이", "뭉게이", "먹구름", 4, Element.Wind, Job.Mage, 30, 80, "charm", "푹신한 구름으로 감싸 큰 마법 피해를 주고 오래 잠재워요(기절).");
            H("byeolnyang", "별냥이", "별똥냥", "은하냥", 4, Element.Light, Job.Sneak, 0, 70, "reap", "별똥별처럼 내리꽂혀 가장 약한 적을 낚아채요. 쓰러뜨리면 마나 절반을 돌려받아요.");
            H("jeongal", "따끔이", "모래따끔", "사막대왕", 4, Element.Earth, Job.Sneak, 0, 70, "blink", "모래 속으로 숨었다가 가장 약한 적 뒤에서 독침을 찔러요.");
            H("chalssak", "찰싹이", "휘릭찰싹", "바람결", 3, Element.Wind, Job.Sneak, 10, 70, "glide", "바람을 타고 날아올라 가장 약한 적에게 찰싹 달라붙어 할퀴어요.");
            H("agiyong", "꼬마룡", "날개룡", "하늘룡", 5, Element.Fire, Job.Shooter, 20, 90, "beam", "입을 벌려 일직선으로 불길을 뿜어 줄에 선 적 모두에게 피해를 줘요.");
            H("geobuk", "엉금이", "엉금엉금", "큰산거북", 5, Element.Grass, Job.Guard, 40, 110, "shell", "등딱지의 숲을 펼쳐 우리 편 모두에게 보호막을 씌워요.");
            H("haepari", "해롱이", "하늘하늘", "너울이", 5, Element.Water, Job.Mage, 40, 110, "mountain", "빛나는 촉수를 펼쳐 우리 편을 고치고 대상 둘레 적에게 큰 피해를 줘요.");
        }
    }
}
