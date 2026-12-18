// 대타 용사는 마왕 M1: 표(동료, 기술, 적, 스테이지). 그림과 화면을 모르는 순수 데이터.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DemonKing.Logic
{
    public enum Race { Human, Elf, Demon, Beast, Spirit, Undead }
    public enum Job { Knight, Warrior, Archer, Mage, Priest, Rogue }
    public enum Shard { None, Fire, Frost, Shadow, Storm, Void }

    /// <summary>What a skill does when it goes off. Passives are read once at the start of a battle.</summary>
    public enum Effect
    {
        Strike,      // one target, power × atk
        Cleave,      // every enemy, power × atk
        Snipe,       // the enemy with the least hp, power × atk
        Burn,        // one target, hit + burn
        Stun,        // one target, hit + stun
        Chill,       // one target, hit + 약화(공격 −25%), 3번 쌓이면 동상(공격 속도 −40%)
        Heal,        // the ally with the least hp share, power × atk
        HealAll,     // every ally
        Shield,      // the front ally with the least hp: a shield of power × atk
        Row,         // 적 기술: 노린 동료와 같은 줄 모두
        Column,      // 적 기술: 노린 동료와 같은 열 모두
        Splash,      // 적 기술: 노린 동료와 그 둘레 한 칸 (3×3)
        Chain,       // 노린 적부터 가까운 적으로 튕김 (3명, 갈수록 약해짐)
        Execute,     // 한 적, 체력 30% 아래면 2배
        Taunt,       // 자기에게 도발(3초) + 방어막
        Push,        // 한 적 + 한 칸 밀치기
        // passives
        Trait,       // 영웅 고유 특성 (Lv 1 패시브, 규칙은 Battle에서 영웅마다)
        Evade,       // power 확률로 피함
        Counter,     // 근접으로 맞으면 power 확률로 반격
        Haste,       // 공격·이동 속도 +power
        Regen,       // 초당 최대 체력 power 회복
        AtkUp,       // +power share of atk
        DefUp,       // +power share of def
        Lifesteal,   // heals power share of the damage it deals
        Thorns,      // returns power share of melee damage taken
    }

    /// <summary>적의 움직임: Dive = 첫걸음에 가장 뒷줄 동료 옆으로 뛰어듦, Backline = 가장 뒷줄 동료를 노림.</summary>
    public enum Role { None, Dive, Backline }

    /// <summary>Which chain an ultimate likes: Quick 1연결형 (use as they come), Pair 2연결형, Big 3연결형.</summary>
    public enum ChainKind { Quick, Pair, Big }
    /// <summary>배운 기술을 궁극기로 쓸 때의 연결 보너스: 퍼짐(더 많이·넓게), 위력(맞는 수 그대로 더 세게), 특수 효과(조금 세게 + 영웅마다 효과).</summary>
    public enum ChainStyle { Spread, Power, Effect }
    public enum StyleFx { None, Stun, Burn, DefDown, Slow, Heal, King, Push }

    /// <summary>장비 칸: 무기(공격 + 맞는 연결 궁극기 강화)와 장신구(체력·방어 + 특수 효과).</summary>
    public enum GearSlot { Weapon, Charm }
    /// <summary>장신구 특수 효과.</summary>
    public enum GearEffect { StartShield, Thorns, Haste, BlockBias, KingCharge, TeamHeal, KillHeal, Lifesteal }

    /// <summary>A companion's own piece of gear: only they can wear it.</summary>
    public sealed class GearDef
    {
        public string Owner, Name, Flavor; public GearSlot Slot; public GearEffect Effect;
        public GearDef(string owner, GearSlot slot, string name, string flavor, GearEffect e = GearEffect.StartShield) { Owner = owner; Slot = slot; Name = name; Flavor = flavor; Effect = e; }
    }

    public sealed class SkillDef
    {
        public string Id, Name, Desc;
        public ChainKind Chain = ChainKind.Big;   // 궁극기만 씀
        public float[] Mul;                         // 궁극기 1·2·3연결 배율 (없으면 연결형 기본값)
        public string[] Stacks = new string[0];   // 궁극기: 1·2·3연결 각각 무엇을 하는지
        public bool Passive;
        public float Cooldown;   // seconds (actives)
        public Effect Effect;
        public float Power;
        public SkillDef(string id, string name, Effect e, float power, float cooldown, string desc, bool passive = false)
        { Id = id; Name = name; Effect = e; Power = power; Cooldown = cooldown; Desc = desc; Passive = passive; }
    }

    public sealed class UnitDef
    {
        public string Id, Name, Title = "";   // 이름(짧게, 전투·블록·대사)과 칭호(상세·합류·모집)
        public Race Race; public Job Job; public Shard Shard;
        public int Hp, Atk, Def;
        public float AtkInterval;   // seconds between basic attacks
        public bool Ranged;         // ranged units may hit the back row
        public (int level, string skill)[] Learnset = new (int, string)[0];
        public SkillDef Ultimate;   // the block skill (companions) — enemies have none
    }

    public static class Names
    {
        public static string Of(Race r) => r switch { Race.Human => "인간", Race.Elf => "엘프", Race.Demon => "마족", Race.Beast => "짐승", Race.Spirit => "정령", _ => "언데드" };
        public static string Of(Job j) => j switch { Job.Knight => "기사", Job.Warrior => "전사", Job.Archer => "궁수", Job.Mage => "마법사", Job.Priest => "사제", _ => "도적" };
        public static string Of(Shard s) => s switch { Shard.Fire => "불꽃", Shard.Frost => "서리", Shard.Shadow => "그림자", Shard.Storm => "폭풍", Shard.Void => "공허", _ => "" };
    }

    public static class Data
    {
        public static readonly Dictionary<string, SkillDef> Skills = new();
        static SkillDef S(string id, string name, Effect e, float p, float cd, string desc, bool passive = false)
        { var s = new SkillDef(id, name, e, p, cd, desc, passive); Skills[id] = s; return s; }
        /// <summary>영웅 고유 특성: id "t_영웅", Lv 1 패시브로 배움.</summary>
        static void T(string hero, string name, string desc) => S("t_" + hero, name, Effect.Trait, 0, 0, desc, true);
        public static bool IsTrait(string id) => id.StartsWith("t_");
        /// <summary>옛 저장: 고유 특성 전에 Lv 1에 배우던 패시브 → 고유 특성으로 바꿈.</summary>
        public static readonly Dictionary<string, string> OldFirstPassive = new()
        {
            ["guard"] = "guard", ["dwarf"] = "thorn", ["captain"] = "rage", ["mage"] = "focus", ["imp"] = "drain", ["sprite"] = "calm", ["elf"] = "eagle", ["wolf"] = "howl",
            ["bear"] = "guard", ["elder"] = "calm", ["bard"] = "eagle", ["ghost"] = "guard", ["cat"] = "drain", ["angel"] = "eagle", ["sword"] = "rage", ["veteran"] = "rage", ["general"] = "guard",
        };

        // ---- 일반 기술 (액티브와 패시브)
        static Data()
        {
            S("smash", "힘껏 치기", Effect.Strike, 1.0f, 6, "앞의 적을 힘껏 쳐요");
            S("bash", "방패 치기", Effect.Stun, 1.0f, 7, "앞의 적을 쳐서 1.5초 기절시켜요");
            S("guard", "굳건한 자세", Effect.DefUp, 0.35f, 0, "방어 +35%", true);
            S("cover", "대신 막기", Effect.Shield, 1.6f, 9, "앞줄 동료에게 방어막");
            S("thorn", "가시 갑옷", Effect.Thorns, 0.3f, 0, "근접 피해의 30%를 되돌려요", true);
            S("slash", "가르기", Effect.Strike, 2.0f, 6, "한 적에게 큰 피해");
            S("whirl", "휩쓸기", Effect.Cleave, 0.9f, 10, "적 모두에게 피해");
            S("rage", "분노", Effect.AtkUp, 0.25f, 0, "공격 +25%", true);
            S("blaze", "불꽃 베기", Effect.Burn, 1.4f, 8, "불태워 3초 동안 피해");
            S("bolt", "마력탄", Effect.Strike, 1.8f, 5, "한 적에게 마력 피해");
            S("storm", "마력 폭풍", Effect.Cleave, 1.1f, 11, "적 모두에게 마력 피해");
            S("focus", "집중", Effect.AtkUp, 0.2f, 0, "공격 +20%", true);
            S("frost", "얼음 화살", Effect.Stun, 1.2f, 9, "한 적을 얼려 기절");
            S("stab", "급소 찌르기", Effect.Snipe, 2.2f, 7, "체력이 가장 적은 적을 찔러요");
            S("drain", "피 빨기", Effect.Lifesteal, 0.25f, 0, "준 피해의 25%만큼 회복", true);
            S("smoke", "연막", Effect.Shield, 1.2f, 10, "체력이 적은 앞줄 동료에게 방어막");
            S("poison", "독 바르기", Effect.Burn, 1.0f, 6, "독으로 3초 동안 피해");
            S("mend", "치유", Effect.Heal, 2.2f, 5, "체력이 가장 적은 동료 회복");
            S("bless", "축복의 비", Effect.HealAll, 1.0f, 11, "동료 모두 회복");
            S("ward", "보호막", Effect.Shield, 1.4f, 8, "앞줄 동료에게 방어막");
            S("calm", "고요함", Effect.DefUp, 0.2f, 0, "방어 +20%", true);
            S("aim", "조준 사격", Effect.Snipe, 2.0f, 6, "체력이 가장 적은 적을 쏴요");
            S("volley", "화살비", Effect.Cleave, 0.8f, 9, "적 모두에게 화살");
            S("eagle", "매의 눈", Effect.AtkUp, 0.2f, 0, "공격 +20%", true);
            S("claw", "할퀴기", Effect.Strike, 1.6f, 4, "빠르게 할퀴어요");
            S("pounce", "덮치기", Effect.Stun, 1.3f, 8, "덮쳐서 기절시켜요");
            S("howl", "울부짖음", Effect.AtkUp, 0.3f, 0, "공격 +30%", true);
            // 모양·움직임이 있는 기술
            S("pierce", "꿰뚫는 화살", Effect.Column, 1.4f, 8, "노린 적의 열을 꿰뚫어요");
            S("lance", "관통 찌르기", Effect.Column, 1.3f, 8, "노린 적의 열을 함께 찔러요");
            S("sweep", "앞줄 베기", Effect.Row, 1.3f, 8, "노린 적의 줄을 모두 베요");
            S("blast", "화염구", Effect.Splash, 1.3f, 9, "노린 적 둘레 3×3 폭발");
            S("quake", "땅 구르기", Effect.Splash, 1.2f, 9, "노린 적 둘레 3×3을 울려요");
            S("chainbolt", "연쇄 번개", Effect.Chain, 1.4f, 8, "번개가 적 셋에게 튕겨요");
            S("execute", "마무리 일격", Effect.Execute, 1.6f, 7, "한 적, 체력 30% 아래면 2배");
            S("taunt", "도발", Effect.Taunt, 1.2f, 10, "3초간 적이 나를 노리고, 방어막");
            S("shove", "방패 밀치기", Effect.Push, 1.1f, 7, "한 적을 치고 한 칸 밀어내요");
            S("evade", "몸놀림", Effect.Evade, 0.12f, 0, "12% 확률로 피해요", true);
            S("counter", "반격 자세", Effect.Counter, 0.2f, 0, "근접 공격을 받으면 20% 확률로 반격", true);
            S("haste", "날렵함", Effect.Haste, 0.15f, 0, "공격·이동 속도 +15%", true);
            S("regen", "재생", Effect.Regen, 0.012f, 0, "초당 최대 체력 1.2% 회복", true);
            // 영웅 고유 특성 (Lv 1 패시브)
            T("guard", "야근", "전투 10초마다 방어 +6% (최대 +30%)");
            T("dwarf", "수리비", "같은 적을 때릴 때마다 그 적 방어 −8% (최대 3번)");
            T("captain", "불씨", "화상 걸린 적을 치면 화상이 1초 늘어나요");
            T("mage", "메아리 주문", "궁극기가 15% 확률로 한 번 더 터져요");
            T("imp", "숨어들기", "무리마다 첫걸음에 체력이 가장 적은 적 뒤로 뛰어들어요");
            T("sprite", "새싹 바닥", "둘레 3×3 동료가 초당 최대 체력 1% 회복");
            T("elf", "백발백중(자칭)", "기본 공격 10% 빗나감, 맞으면 20% 확률로 2배");
            T("wolf", "사냥감", "체력이 가장 적은 적을 쫓고, 쓰러뜨리면 최대 체력 15% 회복");
            T("bear", "낮잠", "처음 체력 30% 아래가 되면 2초 잠들며 체력 30% 회복");
            T("elder", "서리 숨결", "맞힌 적 4초간 공격 속도 −10%");
            T("veteran", "받아치기", "근접 공격의 20%를 막고 바로 반격");
            T("general", "군기", "같은 열 뒤쪽 동료 공격 +10%");
            T("angel", "튕기는 번개", "세 번째 공격마다 옆 적에게 절반 피해로 튕겨요");
            T("sword", "성검", "공격이 방어 30% 무시");
            T("bard", "연주", "같은 줄 동료 공격·이동 속도 +10%");
            T("ghost", "겁먹음", "체력 절반 아래면 30% 확률로 피해요");
            T("cat", "날쌘 발", "15% 확률로 피하고, 피하면 바로 반격");
            T("skel", "뼈 화살", "기본 공격이 맞힌 적 3초간 방어 −10%");
            T("baker", "든든한 아침", "둘레 3×3 동료 최대 체력 +8%");
            T("fox", "눈꽃 꼬리", "느려지거나 기절한 적에게 피해 +15%");
            T("breeze", "순풍", "쏠 때마다 공격 속도 +2% (최대 +20%)");
            T("pickpocket", "별 줍기", "기본 공격이 15% 확률로 적의 강화 하나를 훔쳐요");
            T("petal", "꽃가루", "기본 공격이 옆 칸 적 하나에게도 30% 피해");
            T("nurse", "붕대 매듭", "전투마다 한 번, 쓰러질 동료를 체력 1로 붙잡아요");
            T("porter", "짐 메기", "체력이 절반 아래면 공격 +20%");
            T("orchard", "첫 화살", "체력이 70% 넘게 남은 적에게 피해 +20%");
            T("squirrel", "도토리 비축", "적을 쓰러뜨리면 50% 확률로 자기 블록 하나");
            T("astro", "오늘의 별점", "전투 시작 때 무작위 동료 하나 공격 +15%");
            T("spring", "맑은 샘", "내가 회복한 동료는 2초간 방어 +15%");
            T("butler", "열쇠 꾸러미", "네 번째 공격마다 방어를 무시해요");
            T("salamander", "불씨 방패", "근접 공격을 받으면 그 적에게 2초 화상");
            T("snowpriest", "서리 장막", "전투 시작 때 앞줄 동료에게 최대 체력 10% 방어막");
            T("lantern", "등불 그림자", "체력 30% 아래인 적에게 피해 +25%");
            T("courier", "빠른 배달", "무리마다 처음 3초간 이동·공격 속도 +40%");
            T("cartographer", "별 지도", "공격이 방어 15% 무시");
            T("dew", "아침 이슬", "공격하면 20% 확률로 적을 2초간 느리게 해요");
            T("armor", "녹슨 맹세", "체력이 처음 절반 아래가 되면 5초간 방어 +30%");
            T("mossrock", "이끼 갑옷", "받는 피해 −10%");
            T("acrobat", "공중제비", "세 번째 공격마다 한 번 더 찔러요");
            T("hedgehog", "약초 가시", "근접 공격을 받으면 그 적에게 공격력 40% 피해");
            T("moonhunter", "달빛 사냥", "같은 적을 계속 쏘면 피해 +5%씩, 최대 +25%");
            T("librarian", "금서 낭독", "궁극기 피해 +15%");
            T("candy", "솜사탕 구름", "공격이 12% 확률로 적을 1초 기절시켜요");
            T("firework", "축포", "적을 쓰러뜨리면 둘레 적에게 공격력 50% 폭발");
            T("badger", "버티는 근성", "맞을 때마다 공격 +3%, 최대 +30%");
            T("glacier", "얼음 방패", "근접 공격을 받으면 그 적을 2초간 느리게 해요");
            T("chime", "바람 종", "내가 회복한 동료는 3초간 공격 속도 +15%");
            T("nebula", "별먼지", "적이 셋 이상 남아 있으면 공격 +15%");
            T("flamedancer", "불꽃 검무", "불타는 적을 때리면 한 번 더 베어요 (30%)");
            T("moonshade", "그림자 달", "회복량의 30%만큼 방어막도 씌워요");

            Companions = new[]
            {
                U("guard", "브로크", Race.Human, Job.Knight, Shard.None, 260, 18, 14, 1.4f, false,
                  new[] { (1, "bash"), (1, "t_guard"), (10, "cover"), (20, "taunt"), (30, "shove") },
                  new SkillDef("u_guard", "철벽", Effect.Shield, 3.0f, 0, "3초간 도발 + 자기 방어막") { Chain = ChainKind.Quick, Stacks = new[] { "3초간 도발(적이 나를 노림) + 자기 방어막", "+ 같은 줄 동료에게도 방어막", "4초간 동료가 받는 피해의 30%를 대신 받음 + 큰 방어막" } }),
                U("dwarf", "둠바르", Race.Human, Job.Knight, Shard.None, 240, 22, 12, 1.5f, false,
                  new[] { (1, "slash"), (1, "t_dwarf"), (10, "guard"), (20, "bash"), (30, "quake") },
                  new SkillDef("u_dwarf", "모루 내려치기", Effect.Chill, 3.2f, 0, "한 적을 모루로 내려쳐 약화") { Chain = ChainKind.Pair, Stacks = new[] { "한 적 큰 피해 + 약화", "같은 적을 두 번 내려침 + 4초간 방어 −30%", "땅을 내려쳐 둘레 3×3 적 1초 기절 + 약화" } }),
                U("captain", "이그나", Race.Human, Job.Warrior, Shard.Fire, 210, 30, 8, 1.2f, false,
                  new[] { (1, "slash"), (1, "t_captain"), (10, "blaze"), (20, "lance"), (30, "drain") },
                  new SkillDef("u_captain", "불꽃 돌진", Effect.Burn, 3.6f, 0, "불꽃을 두르고 돌진") { Chain = ChainKind.Pair, Stacks = new[] { "앞 적 한 명 불꽃 베기", "노린 적의 열을 뚫고 돌진, 지나간 적 모두 화상", "돌진 + 4초간 동료 모두 공격 +20% (함성)" } }),
                U("mage", "루미", Race.Human, Job.Mage, Shard.None, 140, 34, 4, 1.6f, true,
                  new[] { (1, "bolt"), (1, "t_mage"), (10, "storm"), (20, "blast"), (30, "chainbolt") },
                  new SkillDef("u_mage", "유성", Effect.Cleave, 1.8f, 0, "하늘에서 유성을 떨어뜨려요") { Chain = ChainKind.Big, Stacks = new[] { "한 적에게 큰 유성", "노린 적 둘레 3×3 폭발", "유성우: 적 모두 + 불타는 바닥(화상)" } }),
                U("imp", "핌", Race.Demon, Job.Rogue, Shard.None, 160, 30, 6, 1.0f, true,
                  new[] { (1, "stab"), (1, "t_imp"), (10, "poison"), (20, "smoke"), (30, "execute") },
                  new SkillDef("u_imp", "그림자 난도질", Effect.Snipe, 4.0f, 0, "그림자에서 튀어나와 찔러요") { Chain = ChainKind.Big, Stacks = new[] { "가장 약한 적 찌르기, 체력 30% 아래면 2배", "그림자 분신과 함께 두 번 찌르기", "적 모두 한 번씩 찌르고, 쓰러뜨린 적마다 마왕 충전 +4초" } }),
                U("sprite", "모아", Race.Spirit, Job.Priest, Shard.None, 150, 20, 6, 1.5f, true,
                  new[] { (1, "mend"), (1, "t_sprite"), (10, "ward"), (20, "bless"), (30, "regen") },
                  new SkillDef("u_sprite", "생명의 숲", Effect.HealAll, 2.4f, 0, "숲의 생명으로 동료를 살려요") { Chain = ChainKind.Quick, Stacks = new[] { "가장 다친 동료 크게 회복", "동료 모두 회복", "모두 회복 + 5초간 쓰러질 동료 한 명을 체력 20%로 버티게 하는 씨앗" } }),
                // ---- 모집(소환진)으로 만나는 동료
                U("elf", "실비엔", Race.Elf, Job.Archer, Shard.None, 160, 34, 5, 1.2f, true,
                  new[] { (1, "aim"), (1, "t_elf"), (10, "volley"), (20, "pierce"), (30, "focus") },
                  new SkillDef("u_elf", "천 개의 화살", Effect.Cleave, 2.4f, 0, "백발백중(자칭)의 화살") { Chain = ChainKind.Pair, Stacks = new[] { "가장 먼 적 저격", "노린 적의 열을 꿰뚫는 화살", "화살비: 적 모두 + 4초간 방어 −40%" } }),
                U("wolf", "가르", Race.Beast, Job.Rogue, Shard.None, 200, 28, 8, 0.9f, false,
                  new[] { (1, "claw"), (1, "t_wolf"), (10, "pounce"), (20, "execute"), (30, "haste") },
                  new SkillDef("u_wolf", "달밤의 사냥", Effect.Snipe, 4.2f, 0, "달밤에 사냥감을 물어요") { Chain = ChainKind.Quick, Stacks = new[] { "약한 적 물기, 쓰러뜨리면 자기 블록 1개", "두 번 연속 물기", "늑대 울음: 4초간 동료 모두 공격·이동 속도 +30% + 물기" } }),
                // ---- 3·4장 서리 편
                U("bear", "우르", Race.Beast, Job.Knight, Shard.None, 300, 18, 15, 1.5f, false,
                  new[] { (1, "bash"), (1, "t_bear"), (10, "thorn"), (20, "cover"), (30, "quake") },
                  new SkillDef("u_bear", "통나무 내려치기", Effect.Stun, 2.4f, 0, "통나무로 내려쳐 기절") { Chain = ChainKind.Quick, Stacks = new[] { "한 적 기절", "노린 적의 줄을 휘둘러 치고 한 칸 밀치기", "둘레 3×3 큰 기절" } }),
                U("elder", "엘레시아", Race.Elf, Job.Mage, Shard.Frost, 160, 40, 5, 1.5f, true,
                  new[] { (1, "frost"), (1, "t_elder"), (10, "storm"), (20, "ward"), (30, "focus") },
                  new SkillDef("u_elder", "얼음꽃 폭풍", Effect.Chill, 2.0f, 0, "얼음꽃으로 적을 묶어요") { Chain = ChainKind.Big, Stacks = new[] { "한 적 약화 2번", "노린 적의 줄 모두 약화 2번", "적 모두 바로 동상" } }),
                // ---- 소환진에서만 만나는 동료 (이야기에는 나오지 않음)
                U("bard", "리라", Race.Elf, Job.Priest, Shard.None, 140, 22, 5, 1.5f, true,
                  new[] { (1, "volley"), (1, "t_bard"), (10, "bless"), (20, "mend"), (30, "haste") },
                  new SkillDef("u_bard", "용기의 노래", Effect.HealAll, 2.0f, 0, "동료에게 용기를 주는 노래") { Chain = ChainKind.Pair, Stacks = new[] { "4초간 동료 모두 공격 +25%", "+ 동료 모두 회복", "+ 동료마다 블록 하나씩" } }),
                U("ghost", "부우", Race.Undead, Job.Knight, Shard.None, 280, 18, 14, 1.5f, false,
                  new[] { (1, "bash"), (1, "t_ghost"), (10, "cover"), (20, "evade"), (30, "thorn") },
                  new SkillDef("u_ghost", "깜짝이야!", Effect.Stun, 2.2f, 0, "놀래켜서 겁을 줘요") { Chain = ChainKind.Pair, Stacks = new[] { "한 적 기절", "둘레 3×3 적 공포: 2초간 못 움직이고 한 칸 밀려남", "적 모두 공포 + 자기 방어막" } }),
                U("cat", "미야", Race.Beast, Job.Rogue, Shard.None, 180, 32, 6, 0.85f, false,
                  new[] { (1, "claw"), (1, "t_cat"), (10, "poison"), (20, "pounce"), (30, "counter") },
                  new SkillDef("u_cat", "냥냥 연속 할퀴기", Effect.Strike, 3.0f, 0, "한 적을 쉴 새 없이 할퀴어요") { Chain = ChainKind.Quick, Stacks = new[] { "한 적 3연타", "5연타 + 적의 강화 하나를 훔쳐 자기에게", "7연타 + 4초간 자기 공격 +30%" } }),
                // ---- 6장 구름 계단 (폭풍 조각 편)
                U("angel", "루첼", Race.Spirit, Job.Warrior, Shard.Storm, 200, 30, 9, 1.1f, false,
                  new[] { (1, "slash"), (1, "t_angel"), (10, "pounce"), (20, "chainbolt"), (30, "rage") },
                  new SkillDef("u_angel", "번개 창", Effect.Strike, 3.4f, 0, "번개 창을 던져요") { Chain = ChainKind.Pair, Stacks = new[] { "한 적 꿰뚫기", "번개가 3명에게 튕김", "5명에게 튕김 + 4초간 감전(공격 속도 −30%)" } }),
                // ---- 9장 틈의 문 (공허 조각 편 끝): 용사의 검이 사람 모습으로
                U("sword", "블레이아", Race.Spirit, Job.Warrior, Shard.Void, 210, 33, 9, 1.1f, false,
                  new[] { (1, "slash"), (1, "t_sword"), (10, "whirl"), (20, "lance"), (30, "drain") },
                  new SkillDef("u_sword", "틈 가르기", Effect.Cleave, 2.8f, 0, "공허의 칼날로 틈을 갈라요") { Chain = ChainKind.Pair, Stacks = new[] { "한 적 방어 무시 베기", "노린 적의 열 베기 + 적 방어막 지움", "적 모두 베기 + 방어막과 강화 지움" } }),
                // ---- 4장 국경 요새, 5장 그림자 편
                U("veteran", "베른", Race.Human, Job.Warrior, Shard.None, 250, 32, 10, 1.3f, false,
                  new[] { (1, "sweep"), (1, "t_veteran"), (10, "slash"), (20, "guard"), (30, "drain") },
                  new SkillDef("u_veteran", "대검 일섬", Effect.Cleave, 2.6f, 0, "은퇴한 대검사의 일섬") { Chain = ChainKind.Pair, Stacks = new[] { "앞 적 한 명 큰 베기", "맨 앞줄 적 모두 베기", "적 모두 베기 + 4초간 자기 공격 +40%" } }),
                U("general", "모르가", Race.Demon, Job.Knight, Shard.Shadow, 300, 22, 16, 1.5f, false,
                  new[] { (1, "bash"), (1, "t_general"), (10, "cover"), (20, "drain"), (30, "taunt") },
                  new SkillDef("u_general", "그림자 군기", Effect.Shield, 2.6f, 0, "그림자 군기 아래 방어막") { Chain = ChainKind.Big, Stacks = new[] { "앞줄 방어막", "동료 모두 방어막", "모두 방어막 + 회복, 4초간 적 모두 공격 −30%" } }),
                // ---- 첫 추가 묶음: 소환진에서만 만나는 동료 (맨 뒤에 붙임: 저장은 동료 순서 번호로 파티를 기억)
                U("skel", "본디", Race.Undead, Job.Archer, Shard.Shadow, 150, 35, 5, 1.3f, true,
                  new[] { (1, "pierce"), (1, "t_skel"), (10, "aim"), (20, "volley"), (30, "eagle") },
                  new SkillDef("u_skel", "그림자 화살비", Effect.Cleave, 1.8f, 0, "허리를 펴고 화살비를 쏴요") { Chain = ChainKind.Big, Stacks = new[] { "가장 약한 적 저격", "가장 약한 적 셋에게 화살", "적 모두에게 화살비 + 4초간 공격 −20%" } }),
                U("baker", "모모", Race.Demon, Job.Priest, Shard.Fire, 150, 22, 6, 1.5f, true,
                  new[] { (1, "mend"), (1, "t_baker"), (10, "bless"), (20, "ward"), (30, "regen") },
                  new SkillDef("u_baker", "화덕 빵 나눔", Effect.HealAll, 2.0f, 0, "갓 구운 빵을 나눠요") { Chain = ChainKind.Pair, Stacks = new[] { "가장 다친 동료 크게 회복", "동료 모두 회복 + 4초간 공격 +15%", "+ 화덕 불씨로 적 모두 화상" } }),
                U("fox", "설이", Race.Beast, Job.Mage, Shard.Frost, 150, 38, 5, 1.5f, true,
                  new[] { (1, "frost"), (1, "t_fox"), (10, "storm"), (20, "blast"), (30, "focus") },
                  new SkillDef("u_fox", "눈보라 꼬리", Effect.Chill, 2.0f, 0, "꼬리를 흔들어 눈보라를 불러요") { Chain = ChainKind.Big, Stacks = new[] { "한 적 얼음 피해 + 약화", "노린 적 둘레 3×3 피해 + 4초간 느려짐", "적 모두 피해 + 1초 얼려 기절" } }),
                U("breeze", "휘리", Race.Spirit, Job.Archer, Shard.Storm, 140, 30, 4, 1.0f, true,
                  new[] { (1, "aim"), (1, "t_breeze"), (10, "chainbolt"), (20, "haste"), (30, "volley") },
                  new SkillDef("u_breeze", "돌개바람", Effect.Strike, 3.0f, 0, "바람 화살로 적을 밀어내요") { Chain = ChainKind.Quick, Stacks = new[] { "한 적 맞히고 한 칸 밀어냄", "노린 적의 줄을 모두 맞히고 밀어냄", "적 모두 맞힘 + 4초간 동료 모두 공격 속도 +20%" } }),
                // ---- 2차 묶음: 소환진에서만 만나는 동료
                U("pickpocket", "네리", Race.Elf, Job.Rogue, Shard.Void, 170, 31, 6, 0.95f, false,
                  new[] { (1, "stab"), (1, "t_pickpocket"), (10, "smoke"), (20, "execute"), (30, "evade") },
                  new SkillDef("u_pickpocket", "별똥 소매치기", Effect.Snipe, 3.6f, 0, "별똥처럼 스쳐 가며 훔쳐요") { Chain = ChainKind.Pair, Stacks = new[] { "가장 약한 적 찌르고 강화 하나 훔침", "약한 적 둘을 찌르고 하나씩 훔침", "적 모두 스치며 강화·방어막을 모두 지움" } }),
                U("petal", "페나", Race.Elf, Job.Mage, Shard.None, 150, 37, 5, 1.6f, true,
                  new[] { (1, "bolt"), (1, "t_petal"), (10, "blast"), (20, "storm"), (30, "focus") },
                  new SkillDef("u_petal", "꽃잎 폭풍", Effect.Cleave, 1.8f, 0, "꽃잎을 휘몰아쳐요") { Chain = ChainKind.Big, Stacks = new[] { "한 적에게 큰 꽃잎 회오리", "노린 적 둘레 3×3 꽃잎 폭발", "적 모두 꽃잎 폭풍 + 동료 모두 조금 회복" } }),
                U("nurse", "소소", Race.Undead, Job.Priest, Shard.None, 150, 20, 6, 1.5f, true,
                  new[] { (1, "mend"), (1, "t_nurse"), (10, "ward"), (20, "regen"), (30, "bless") },
                  new SkillDef("u_nurse", "밤샘 간호", Effect.Heal, 2.4f, 0, "붕대를 감아 줘요") { Chain = ChainKind.Quick, Stacks = new[] { "가장 다친 동료 크게 회복", "다친 동료 둘 회복 + 방어막", "동료 모두 회복 + 약화·느려짐을 모두 풀어요" } }),
                U("porter", "토르벤", Race.Demon, Job.Warrior, Shard.None, 240, 30, 10, 1.3f, false,
                  new[] { (1, "quake"), (1, "t_porter"), (10, "slash"), (20, "sweep"), (30, "rage") },
                  new SkillDef("u_porter", "땅 울리기", Effect.Splash, 3.0f, 0, "짐을 내려놓고 망치로 땅을 쳐요") { Chain = ChainKind.Pair, Stacks = new[] { "한 적 크게 치고 1초 기절", "노린 적 둘레 3×3 1초 기절", "둘레 3×3 밀어내기 + 4초간 동료 모두 방어 +20%" } }),
                // ---- 3차 묶음: 소환진에서만 만나는 동료 (30명)
                U("orchard", "하넬", Race.Human, Job.Archer, Shard.None, 155, 33, 5, 1.25f, true,
                  new[] { (1, "aim"), (1, "t_orchard"), (10, "pierce"), (20, "eagle"), (30, "volley") },
                  new SkillDef("u_orchard", "새 쫓기 화살", Effect.Column, 2.4f, 0, "과수원을 지키던 화살") { Chain = ChainKind.Pair, Stacks = new[] { "한 적에게 큰 화살", "노린 적의 열을 꿰뚫고 밀어냄", "적 모두 화살 + 4초간 공격 −15%" } }),
                U("squirrel", "세릴", Race.Beast, Job.Archer, Shard.None, 145, 30, 4, 1.1f, true,
                  new[] { (1, "volley"), (1, "t_squirrel"), (10, "aim"), (20, "haste"), (30, "blast") },
                  new SkillDef("u_squirrel", "도토리 폭격", Effect.Splash, 1.8f, 0, "모아 둔 도토리를 쏟아부어요") { Chain = ChainKind.Big, Stacks = new[] { "한 적에게 큰 도토리", "노린 적 둘레 3×3 도토리 비", "적 모두 도토리 폭격" } }),
                U("astro", "오브린", Race.Demon, Job.Mage, Shard.None, 150, 36, 5, 1.6f, true,
                  new[] { (1, "bolt"), (1, "t_astro"), (10, "chainbolt"), (20, "storm"), (30, "focus") },
                  new SkillDef("u_astro", "유성우 점괘", Effect.Cleave, 1.9f, 0, "점괘대로 별을 떨어뜨려요") { Chain = ChainKind.Big, Stacks = new[] { "한 적에게 큰 별", "무작위 적 셋에게 별", "적 모두 유성우 + 4초간 동료 모두 공격 +15%" } }),
                U("spring", "이엔", Race.Spirit, Job.Priest, Shard.None, 150, 20, 6, 1.5f, true,
                  new[] { (1, "mend"), (1, "t_spring"), (10, "ward"), (20, "bless"), (30, "calm") },
                  new SkillDef("u_spring", "샘물 비", Effect.HealAll, 2.0f, 0, "맑은 샘물을 뿌려요") { Chain = ChainKind.Big, Stacks = new[] { "가장 다친 동료 크게 회복", "동료 모두 회복", "동료 모두 회복 + 방어막" } }),
                U("butler", "노크트", Race.Undead, Job.Rogue, Shard.None, 175, 31, 7, 0.95f, false,
                  new[] { (1, "stab"), (1, "t_butler"), (10, "poison"), (20, "execute"), (30, "counter") },
                  new SkillDef("u_butler", "자물쇠 따기", Effect.Snipe, 3.0f, 0, "어떤 자물쇠든 열어요") { Chain = ChainKind.Quick, Stacks = new[] { "가장 약한 적을 방어 무시로 찌름", "+ 그 적의 방어막·강화를 모두 지움", "적 모두 방어 무시로 찌름" } }),
                // ---- 4차 묶음: 이야기로 합류하는 동료 (속성마다 셋째)
                U("salamander", "살반", Race.Beast, Job.Knight, Shard.Fire, 270, 20, 14, 1.5f, false,
                  new[] { (1, "bash"), (1, "t_salamander"), (10, "guard"), (20, "cover"), (30, "taunt") },
                  new SkillDef("u_salamander", "화로 방패", Effect.Shield, 2.8f, 0, "불씨를 품은 방패로 막아요") { Chain = ChainKind.Quick, Stacks = new[] { "3초간 도발 + 자기 방어막", "+ 앞줄 동료에게도 방어막", "+ 둘레 적 모두 화상" } }),
                U("snowpriest", "에이라", Race.Elf, Job.Priest, Shard.Frost, 145, 21, 6, 1.5f, true,
                  new[] { (1, "mend"), (1, "t_snowpriest"), (10, "frost"), (20, "ward"), (30, "bless") },
                  new SkillDef("u_snowpriest", "눈꽃 기도", Effect.HealAll, 2.0f, 0, "눈꽃이 내려 상처를 덮어요") { Chain = ChainKind.Pair, Stacks = new[] { "가장 다친 동료 크게 회복", "동료 모두 회복 + 3초간 적 모두 느려짐", "동료 모두 회복 + 적 모두 약화" } }),
                U("lantern", "벨리스", Race.Undead, Job.Mage, Shard.Shadow, 150, 36, 5, 1.6f, true,
                  new[] { (1, "bolt"), (1, "t_lantern"), (10, "poison"), (20, "blast"), (30, "drain") },
                  new SkillDef("u_lantern", "그림자 등불", Effect.Cleave, 1.8f, 0, "등불이 그림자를 키워요") { Chain = ChainKind.Big, Stacks = new[] { "가장 약한 적에게 큰 그림자", "노린 적 둘레 3×3 그림자", "적 모두 그림자 + 4초간 공격 −20%" } }),
                U("courier", "카이렌", Race.Human, Job.Warrior, Shard.Storm, 220, 31, 9, 1.15f, false,
                  new[] { (1, "slash"), (1, "t_courier"), (10, "chainbolt"), (20, "lance"), (30, "haste") },
                  new SkillDef("u_courier", "번개 속달", Effect.Strike, 3.2f, 0, "번개처럼 배달해요") { Chain = ChainKind.Pair, Stacks = new[] { "한 적 번개 찌르기", "번개가 적 셋에게 튕김", "적 다섯에게 튕김 + 4초간 동료 모두 공격 속도 +20%" } }),
                U("cartographer", "아스텔", Race.Demon, Job.Archer, Shard.Void, 150, 34, 5, 1.2f, true,
                  new[] { (1, "aim"), (1, "t_cartographer"), (10, "pierce"), (20, "volley"), (30, "eagle") },
                  new SkillDef("u_cartographer", "별길 화살", Effect.Column, 2.0f, 0, "별 지도를 따라 쏴요") { Chain = ChainKind.Big, Stacks = new[] { "가장 먼 적에게 큰 화살", "가장 먼 적의 열을 꿰뚫음", "적 모두 방어 절반 무시 화살" } }),
                // ---- 5차 묶음: 소환진 전용 (정령·언데드·도적 보강)
                U("dew", "아롤", Race.Spirit, Job.Rogue, Shard.None, 170, 31, 6, 0.95f, false,
                  new[] { (1, "stab"), (1, "t_dew"), (10, "evade"), (20, "smoke"), (30, "execute") },
                  new SkillDef("u_dew", "이슬 칼날", Effect.Snipe, 3.0f, 0, "아침 이슬처럼 스며들어요") { Chain = ChainKind.Quick, Stacks = new[] { "가장 약한 적을 찌르고 느리게", "가장 약한 적 둘을 찌르고 느리게", "적 모두 찌르고 3초간 느리게" } }),
                U("armor", "로데른", Race.Undead, Job.Warrior, Shard.None, 240, 30, 10, 1.15f, false,
                  new[] { (1, "slash"), (1, "t_armor"), (10, "rage"), (20, "sweep"), (30, "counter") },
                  new SkillDef("u_armor", "맹세의 일격", Effect.Strike, 3.0f, 0, "녹슨 검에 맹세를 담아요") { Chain = ChainKind.Pair, Stacks = new[] { "한 적을 크게 벰", "노린 적의 줄을 모두 벰", "줄을 모두 베고 자기 방어막" } }),
                U("mossrock", "그론", Race.Spirit, Job.Knight, Shard.None, 280, 18, 15, 1.5f, false,
                  new[] { (1, "quake"), (1, "t_mossrock"), (10, "guard"), (20, "bash"), (30, "taunt") },
                  new SkillDef("u_mossrock", "이끼 바위벽", Effect.Shield, 2.8f, 0, "이끼 낀 바위가 솟아요") { Chain = ChainKind.Quick, Stacks = new[] { "3초간 도발 + 자기 방어막", "+ 같은 열 동료에게도 방어막", "+ 둘레 적 1초 기절" } }),
                U("acrobat", "티엘라", Race.Human, Job.Rogue, Shard.None, 165, 32, 6, 0.9f, false,
                  new[] { (1, "whirl"), (1, "t_acrobat"), (10, "pounce"), (20, "haste"), (30, "stab") },
                  new SkillDef("u_acrobat", "줄타기 춤", Effect.Strike, 2.6f, 0, "줄 위에서 빙그르르 돌아요") { Chain = ChainKind.Quick, Stacks = new[] { "한 적을 두 번 찌름", "노린 적 둘레를 돌며 찌름", "적 모두 찌르고 4초간 공격 −15%" } }),
                U("hedgehog", "밀로", Race.Beast, Job.Priest, Shard.None, 160, 20, 7, 1.5f, true,
                  new[] { (1, "mend"), (1, "t_hedgehog"), (10, "thorn"), (20, "regen"), (30, "bless") },
                  new SkillDef("u_hedgehog", "약초 꾸러미", Effect.HealAll, 2.0f, 0, "등에 꽂은 약초를 나눠요") { Chain = ChainKind.Pair, Stacks = new[] { "가장 다친 동료 크게 회복", "동료 모두 회복", "동료 모두 회복 + 4초간 방어 +20%" } }),
                // ---- 6차 묶음: 이야기 합류 2명 (유엘·델린) + 소환진 3명 (마법사·궁수 보강)
                U("moonhunter", "유엘", Race.Elf, Job.Archer, Shard.None, 155, 33, 5, 1.2f, true,
                  new[] { (1, "aim"), (1, "t_moonhunter"), (10, "focus"), (20, "pierce"), (30, "eagle") },
                  new SkillDef("u_moonhunter", "달빛 화살비", Effect.Column, 2.0f, 0, "달빛을 엮어 쏴요") { Chain = ChainKind.Big, Stacks = new[] { "한 적에게 큰 달빛 화살", "노린 적의 열을 꿰뚫음", "적 모두 + 가장 약한 적에게 한 발 더" } }),
                U("librarian", "델린", Race.Undead, Job.Mage, Shard.None, 150, 36, 5, 1.6f, true,
                  new[] { (1, "bolt"), (1, "t_librarian"), (10, "frost"), (20, "chainbolt"), (30, "drain") },
                  new SkillDef("u_librarian", "잠든 책장", Effect.Cleave, 1.8f, 0, "펼친 책에서 잠이 쏟아져요") { Chain = ChainKind.Pair, Stacks = new[] { "한 적에게 큰 피해 + 2초 기절", "노린 적 둘레 3×3", "적 모두 + 4초간 방어 −20%" } }),
                U("candy", "니벨", Race.Demon, Job.Mage, Shard.None, 150, 36, 5, 1.6f, true,
                  new[] { (1, "blast"), (1, "t_candy"), (10, "bolt"), (20, "storm"), (30, "haste") },
                  new SkillDef("u_candy", "사탕 소나기", Effect.Cleave, 1.8f, 0, "하늘에서 사탕이 쏟아져요") { Chain = ChainKind.Big, Stacks = new[] { "가장 약한 적에게 큰 사탕", "노린 적 둘레 + 1초 기절", "적 모두 + 동료 모두 4초간 공격 +10%" } }),
                U("firework", "제피", Race.Demon, Job.Archer, Shard.None, 150, 33, 5, 1.2f, true,
                  new[] { (1, "volley"), (1, "t_firework"), (10, "aim"), (20, "blaze"), (30, "eagle") },
                  new SkillDef("u_firework", "불꽃놀이", Effect.Splash, 2.6f, 0, "밤하늘에 축포를 쏴요") { Chain = ChainKind.Quick, Stacks = new[] { "노린 적에게 큰 축포", "노린 적 둘레 폭발", "적 모두 폭발 + 화상" } }),
                U("badger", "도란", Race.Beast, Job.Warrior, Shard.None, 230, 30, 10, 1.15f, false,
                  new[] { (1, "slash"), (1, "t_badger"), (10, "rage"), (20, "claw"), (30, "counter") },
                  new SkillDef("u_badger", "오소리 박치기", Effect.Strike, 3.0f, 0, "고개를 숙이고 돌진해요") { Chain = ChainKind.Pair, Stacks = new[] { "한 적에게 박치기 + 1초 기절", "노린 적의 줄에 박치기", "줄에 박치기 + 근성 가득" } }),
                // ---- 7차 묶음: 속성마다 넷째 (소환진 전용, 빈 조합 엘프 기사·인간 사제·정령 마법사도 채움)
                U("glacier", "솔베", Race.Elf, Job.Knight, Shard.Frost, 270, 18, 15, 1.5f, false,
                  new[] { (1, "bash"), (1, "t_glacier"), (10, "guard"), (20, "frost"), (30, "cover") },
                  new SkillDef("u_glacier", "빙벽", Effect.Shield, 2.8f, 0, "얼음벽을 세워 막아요") { Chain = ChainKind.Quick, Stacks = new[] { "3초간 도발 + 자기 방어막", "+ 앞줄 동료에게도 방어막", "+ 둘레 적 모두 얼림" } }),
                U("chime", "펠린", Race.Human, Job.Priest, Shard.Storm, 150, 21, 6, 1.5f, true,
                  new[] { (1, "mend"), (1, "t_chime"), (10, "haste"), (20, "ward"), (30, "bless") },
                  new SkillDef("u_chime", "바람 종소리", Effect.HealAll, 2.0f, 0, "맑은 종소리가 퍼져요") { Chain = ChainKind.Pair, Stacks = new[] { "가장 다친 동료 크게 회복", "동료 모두 회복", "동료 모두 회복 + 4초간 공격 속도 +20%" } }),
                U("nebula", "샤이라", Race.Spirit, Job.Mage, Shard.Void, 150, 36, 5, 1.6f, true,
                  new[] { (1, "chainbolt"), (1, "t_nebula"), (10, "bolt"), (20, "blast"), (30, "focus") },
                  new SkillDef("u_nebula", "별무리", Effect.Cleave, 1.8f, 0, "별가루가 쏟아져요") { Chain = ChainKind.Big, Stacks = new[] { "가장 튼튼한 적에게 큰 별", "노린 적 둘레 3×3", "적 모두 방어 절반 무시" } }),
                U("flamedancer", "레아나", Race.Elf, Job.Warrior, Shard.Fire, 220, 31, 9, 1.15f, false,
                  new[] { (1, "slash"), (1, "t_flamedancer"), (10, "blaze"), (20, "sweep"), (30, "rage") },
                  new SkillDef("u_flamedancer", "불꽃 검무", Effect.Strike, 3.0f, 0, "불꽃을 두르고 춤춰요") { Chain = ChainKind.Pair, Stacks = new[] { "한 적을 베고 화상", "노린 적의 줄을 베고 화상", "줄을 베고 화상 + 4초간 공격 속도 +30%" } }),
                U("moonshade", "뮤리", Race.Undead, Job.Priest, Shard.Shadow, 150, 21, 6, 1.5f, true,
                  new[] { (1, "mend"), (1, "t_moonshade"), (10, "drain"), (20, "regen"), (30, "ward") },
                  new SkillDef("u_moonshade", "달그림자 품", Effect.HealAll, 2.0f, 0, "달그림자로 감싸요") { Chain = ChainKind.Pair, Stacks = new[] { "가장 다친 동료 크게 회복", "동료 모두 회복", "동료 모두 회복 + 4초간 적 모두 공격 −15%" } }),
            };

            foreach (var c in Companions)
            {
                c.Title = Titles[c.Id];
                // 고유 궁극기도 다른 액티브와 같은 식(위력 ×1.5 × 연결형 배율, 예전 세기 그대로가 되게 위력을 나눔).
                // 기술 칸은 쓰지 않고, 전용 무기를 얻으면 궁극기로 고를 수 있어요.
                var u = c.Ultimate; u.Power /= ActiveAsUlt; u.Cooldown = 8; Skills[u.Id] = u;
            }

            Enemies = new Dictionary<string, UnitDef>
            {
                ["thorn"] = U("thorn", "가시 덩굴", Race.Spirit, Job.Warrior, Shard.None, 170, 15, 8, 1.5f, false, new (int, string)[0], null),
                ["frostwolf"] = U("frostwolf", "서리 늑대", Race.Beast, Job.Rogue, Shard.Frost, 120, 18, 4, 0.9f, false, new (int, string)[0], null),
                ["wisp"] = U("wisp", "얼음 도깨비불", Race.Spirit, Job.Mage, Shard.Frost, 90, 20, 2, 1.7f, true, new (int, string)[0], null),
                ["slime"] = U("slime", "물컹 슬라임", Race.Beast, Job.Warrior, Shard.None, 120, 14, 4, 1.4f, false, new (int, string)[0], null),
                ["archer"] = U("archer", "고블린 궁수", Race.Beast, Job.Archer, Shard.None, 90, 18, 2, 1.6f, true, new (int, string)[0], null),
                ["bones"] = U("bones", "해골 기사", Race.Undead, Job.Knight, Shard.None, 220, 16, 12, 1.8f, false, new (int, string)[0], null),
                ["golem"] = U("golem", "불꽃 골렘", Race.Spirit, Job.Warrior, Shard.Fire, 1300, 30, 12, 1.6f, false, new (int, string)[0], null),
            };
            Enemies["bosscaptain"] = U("bosscaptain", "불꽃에 휘둘린 경비대장", Race.Human, Job.Warrior, Shard.Fire, 1500, 28, 10, 1.2f, false, new (int, string)[0], null);
            EnemySkills["bosscaptain"] = new[] { new SkillDef("e_blaze", "불꽃 베기", Effect.Burn, 1.5f, 7, ""), new SkillDef("e_whirl", "불길 휘두르기", Effect.Splash, 1.1f, 10, "") };
            Enemies["bosselder"] = U("bosselder", "서리에 휘둘린 장로", Race.Elf, Job.Mage, Shard.Frost, 1950, 36, 10, 1.4f, true, new (int, string)[0], null);
            EnemySkills["bosselder"] = new[] { new SkillDef("e_blizzard", "눈보라", Effect.Row, 1.2f, 9, ""), new SkillDef("e_freeze", "얼려 버리기", Effect.Chill, 1.6f, 6, "") };
            EnemySkills["wisp"] = new[] { new SkillDef("e_chill", "냉기", Effect.Chill, 1.2f, 8, "") };
            // 4장 국경 요새: 산적과 오우거
            Enemies["bandit"] = U("bandit", "국경 산적", Race.Human, Job.Rogue, Shard.None, 160, 20, 6, 1.1f, false, new (int, string)[0], null);
            Enemies["crossbow"] = U("crossbow", "산적 석궁수", Race.Human, Job.Archer, Shard.None, 100, 22, 3, 1.8f, true, new (int, string)[0], null);
            Enemies["ogre"] = U("ogre", "바위 오우거", Race.Beast, Job.Warrior, Shard.None, 1450, 32, 12, 1.8f, false, new (int, string)[0], null);
            Enemies["bossbandit"] = U("bossbandit", "국경 산적 두목", Race.Human, Job.Rogue, Shard.None, 1600, 32, 10, 1.1f, false, new (int, string)[0], null);
            EnemySkills["crossbow"] = new[] { new SkillDef("e_bolt", "꿰뚫는 화살", Effect.Snipe, 1.8f, 9, "") };
            EnemySkills["ogre"] = new[] { new SkillDef("e_slam", "몽둥이 휘두르기", Effect.Splash, 1.2f, 9, "") };
            EnemySkills["bossbandit"] = new[] { new SkillDef("e_twin", "쌍칼 난도질", Effect.Snipe, 1.8f, 7, ""), new SkillDef("e_spin", "칼바람", Effect.Splash, 1.2f, 9, "") };
            // 5장 그림자 숲길·폐허 마왕성: 마왕군 잔당과 그림자
            Enemies["remnant"] = U("remnant", "마왕군 잔당", Race.Demon, Job.Warrior, Shard.Shadow, 190, 22, 8, 1.2f, false, new (int, string)[0], null);
            Enemies["shade"] = U("shade", "그림자 박쥐", Race.Beast, Job.Rogue, Shard.Shadow, 90, 22, 2, 1.3f, true, new (int, string)[0], null);
            Enemies["darkknight"] = U("darkknight", "그림자 기사", Race.Undead, Job.Knight, Shard.Shadow, 1400, 30, 14, 1.8f, false, new (int, string)[0], null);
            Enemies["bossgeneral"] = U("bossgeneral", "그림자에 휘둘린 장군", Race.Demon, Job.Knight, Shard.Shadow, 1450, 34, 12, 1.3f, false, new (int, string)[0], null);
            EnemySkills["shade"] = new[] { new SkillDef("e_dive", "그림자 내리꽂기", Effect.Snipe, 1.4f, 7, "") };
            EnemySkills["darkknight"] = new[] { new SkillDef("e_dark", "어둠 베기", Effect.Row, 1.2f, 9, "") };
            // 6장 구름 계단, 7장 하늘 섬 신전: 폭풍
            Enemies["cloudsprite"] = U("cloudsprite", "구름 정령", Race.Spirit, Job.Mage, Shard.Storm, 110, 24, 3, 1.6f, true, new (int, string)[0], null);
            Enemies["harpy"] = U("harpy", "폭풍 하피", Race.Beast, Job.Rogue, Shard.Storm, 150, 24, 5, 0.9f, false, new (int, string)[0], null);
            Enemies["stormgolem"] = U("stormgolem", "번개 골렘", Race.Spirit, Job.Warrior, Shard.Storm, 1500, 34, 14, 1.8f, false, new (int, string)[0], null);
            Enemies["angelguard"] = U("angelguard", "신전 수호 천사", Race.Spirit, Job.Knight, Shard.None, 190, 22, 12, 1.6f, false, new (int, string)[0], null);
            Enemies["angelarcher"] = U("angelarcher", "천사 궁수", Race.Spirit, Job.Archer, Shard.None, 110, 26, 3, 1.6f, true, new (int, string)[0], null);
            Enemies["bossharpy"] = U("bossharpy", "폭풍 하피 여왕", Race.Beast, Job.Rogue, Shard.Storm, 1150, 34, 10, 1.0f, false, new (int, string)[0], null);
            Enemies["bossangel"] = U("bossangel", "폭풍에 휘둘린 대천사", Race.Spirit, Job.Knight, Shard.Storm, 950, 36, 12, 1.3f, false, new (int, string)[0], null);
            EnemySkills["cloudsprite"] = new[] { new SkillDef("e_zap", "찌릿", Effect.Strike, 1.4f, 8, "") };
            // 8장 세계의 가장자리, 9장 틈의 문: 공허
            Enemies["voidling"] = U("voidling", "공허 찌꺼기", Race.Spirit, Job.Rogue, Shard.Void, 160, 26, 5, 1.0f, false, new (int, string)[0], null);
            Enemies["riftmage"] = U("riftmage", "틈의 마법사", Race.Demon, Job.Mage, Shard.Void, 120, 28, 3, 1.6f, true, new (int, string)[0], null);
            Enemies["edgeknight"] = U("edgeknight", "가장자리 기사", Race.Undead, Job.Knight, Shard.None, 210, 24, 13, 1.6f, false, new (int, string)[0], null);
            Enemies["riftbeast"] = U("riftbeast", "틈의 짐승", Race.Beast, Job.Warrior, Shard.Void, 1350, 36, 14, 1.8f, false, new (int, string)[0], null);
            Enemies["bosswarden"] = U("bosswarden", "틈의 파수꾼", Race.Spirit, Job.Knight, Shard.Void, 780, 34, 12, 1.3f, false, new (int, string)[0], null);
            Enemies["bosssword"] = U("bosssword", "공허에 휘둘린 용사의 검", Race.Spirit, Job.Warrior, Shard.Void, 720, 34, 12, 1.2f, false, new (int, string)[0], null);
            EnemySkills["riftmage"] = new[] { new SkillDef("e_rift", "틈 화살", Effect.Snipe, 1.6f, 8, "") };
            EnemySkills["edgeknight"] = new[] { new SkillDef("e_edge", "가장자리 방패", Effect.Shield, 0.6f, 12, "") };
            EnemySkills["riftbeast"] = new[] { new SkillDef("e_maw", "틈 물어뜯기", Effect.Splash, 1.3f, 9, "") };
            EnemySkills["bosswarden"] = new[] { new SkillDef("e_seal", "봉인의 창", Effect.Column, 1.4f, 8, ""), new SkillDef("e_bind", "공허 묶기", Effect.Stun, 1.4f, 10, "") };
            EnemySkills["bosssword"] = new[] { new SkillDef("e_void", "공허 베기", Effect.Row, 1.35f, 8, ""), new SkillDef("e_pierce", "틈 찌르기", Effect.Snipe, 1.9f, 7, "") };
            EnemySkills["stormgolem"] = new[] { new SkillDef("e_thunder", "천둥 내려치기", Effect.Column, 1.4f, 9, "") };
            EnemySkills["angelguard"] = new[] { new SkillDef("e_ward", "빛의 방패", Effect.Shield, 0.6f, 12, "") };
            EnemySkills["angelarcher"] = new[] { new SkillDef("e_light", "빛 화살", Effect.Snipe, 1.6f, 9, "") };
            EnemySkills["bossharpy"] = new[] { new SkillDef("e_gale", "돌풍", Effect.Row, 1.2f, 8, ""), new SkillDef("e_talon", "발톱 낚아채기", Effect.Snipe, 1.8f, 7, "") };
            EnemySkills["bossangel"] = new[] { new SkillDef("e_storm", "폭풍 심판", Effect.Row, 1.3f, 8, ""), new SkillDef("e_smite", "번개 내리치기", Effect.Stun, 1.4f, 10, "") };
            EnemySkills["bossgeneral"] = new[] { new SkillDef("e_march", "군단 돌격", Effect.Column, 1.4f, 8, ""), new SkillDef("e_crush", "방패 찍기", Effect.Stun, 1.4f, 10, "") };
            EnemySkills["golem"] = new[] { new SkillDef("e_quake", "땅 울림", Effect.Splash, 1.3f, 9, "") };
            Roles = new Dictionary<string, Role>
            {
                ["frostwolf"] = Role.Dive, ["harpy"] = Role.Dive, ["voidling"] = Role.Dive, ["bossharpy"] = Role.Dive,
                ["crossbow"] = Role.Backline, ["shade"] = Role.Backline, ["angelarcher"] = Role.Backline, ["riftmage"] = Role.Backline,
            };
            EnemySkills["archer"] = new[] { new SkillDef("e_volley", "집중 사격", Effect.Snipe, 1.6f, 8, "") };
        }

        static UnitDef U(string id, string name, Race r, Job j, Shard s, int hp, int atk, int def, float iv, bool ranged, (int, string)[] learn, SkillDef ult)
            => new UnitDef { Id = id, Name = name, Race = r, Job = j, Shard = s, Hp = hp, Atk = atk, Def = def, AtkInterval = iv, Ranged = ranged, Learnset = learn, Ultimate = ult };

        public static UnitDef[] Companions;
        public static Dictionary<string, UnitDef> Enemies;
        public static readonly Dictionary<string, SkillDef[]> EnemySkills = new();
        public static Dictionary<string, Role> Roles = new();
        public static Role RoleOf(string id) => Roles.TryGetValue(id, out var r) ? r : Role.None;
        /// <summary>기사 보호: 편성 때 같은 열 앞쪽에 살아 있는 기사가 있으면 받는 피해가 줄어요.</summary>
        public static float GuardCut = .25f;
        /// <summary>뛰어드는 적·뒷줄 노리는 적의 공격 배율 (뒷줄에 바로 닿으니 약하게).</summary>
        public static float DiveAtk = .7f, BacklineAtk = .75f;
        /// <summary>6장부터 강적 무리 체력 배율 (자동으로도 90초 안에).</summary>
        public static float EliteHp = .45f;
        /// <summary>2장 보스 체력 배율 (이야기대로만 깨도 넘을 수 있게).</summary>
        public static float EarlyBossHp = .7f;
        /// <summary>7장부터 장 보스 체력 배율 (장비가 다 갖춰진 뒤라 더 단단하게).</summary>
        public static float LateBossHp = 1.45f;
        public static int LateFrom => EliteFrom + ChapterLength(5);
        public static int EliteFrom => ChapterLength(0) + ChapterLength(1) + ChapterLength(2) + ChapterLength(3) + ChapterLength(4);

        /// <summary>Stages: waves of enemy ids with a level that scales their stats.</summary>
        /// <summary>Stages: waves of enemy ids with a level that scales their stats. 1장 축제 끝난 왕도, 2장 불타는 대장간 거리.</summary>
        /// <summary>장마다 적 무리 (무한 탑이 10층마다 돌려 씀). BuildStages가 채움.</summary>
        static readonly List<(int ch, float lv0, string[] pool, string[] mini, string[] boss)> Themes = new();
        public static readonly (string name, int level, string[][] waves, int xp)[] Stages = BuildStages();

        /// <summary>1장 튜토리얼 6스테이지(손으로), 2장부터 장마다 15스테이지 (5·10번째 중간 보스, 15번째 장 보스).</summary>
        static (string, int, string[][], int)[] BuildStages()
        {
            var list = new List<(string, int, string[][], int)>
            {
                ("1-1 축제 끝난 거리", 1, new[] { new[] { "slime", "slime" }, new[] { "slime", "archer" } }, 50),
                ("1-2 뒷골목", 2, new[] { new[] { "slime", "archer", "slime" }, new[] { "bones", "slime" } }, 80),
                ("1-3 왕도 성문", 3, new[] { new[] { "slime", "bones", "archer" }, new[] { "bones", "archer", "archer" } }, 100),
                ("1-4 그을린 골목", 4, new[] { new[] { "bones", "slime", "archer" }, new[] { "bones", "archer", "archer", "slime" } }, 130),
                ("1-5 대장간 마당", 5, new[] { new[] { "archer", "bones", "archer" }, new[] { "golem" } }, 160),
                ("1-6 불꽃 속의 경비대장 (보스)", 6, new[] { new[] { "bones", "archer", "archer" }, new[] { "bosscaptain", "archer" } }, 200),
            };
            Chapter(list, 2, 7f, new[] { "숲 어귀", "이끼 낀 다리", "버섯 들판", "엘프의 경계선", "가시덤불 문지기", "옛 사냥길", "쓰러진 거목", "반딧불 늪", "잠든 곰의 굴", "뿌리 동굴 앞", "엘프 감시탑", "안개 낀 오솔길", "덩굴 폐허", "서리 내린 오솔길", "숲의 수문장" },
                new[] { "thorn", "archer", "bones", "frostwolf" }, new[] { "golem" }, new[] { "thorn", "golem", "archer", "archer" });   // 숲의 수문장
            Chapter(list, 3, 16f, new[] { "얼어붙은 호숫가", "눈 덮인 갈대밭", "얼음 동굴 입구", "서리 늑대 굴", "얼음 거인의 발자국", "성수의 얼음 다리", "고드름 회랑", "눈보라 언덕", "얼어붙은 사당", "서리 늑대 무리", "얼음꽃 정원", "푸른 수정 호수", "멈춘 폭포", "성수의 문", "얼음꽃 장로" },
                new[] { "frostwolf", "wisp", "thorn" }, new[] { "frostwolf", "frostwolf", "frostwolf", "frostwolf" }, new[] { "thorn", "bosselder", "wisp" });
            Chapter(list, 4, 25f, new[] { "북쪽 관문 길", "버려진 초소", "산적 매복지", "돌다리 건너", "오우거 바위", "요새 아랫마을", "무너진 성벽", "보급 창고", "석궁 망루", "성문 앞 광장",
                                          "외벽 계단", "병영 뜰", "대장간 터", "깃발 탑", "오우거 우리", "북쪽 성벽 위", "봉화대", "요새 안뜰", "사령관실 앞", "국경 산적 두목" },
                new[] { "bandit", "crossbow", "bandit", "archer" }, new[] { "ogre", "crossbow" }, new[] { "bandit", "bossbandit", "crossbow" });   // 쉬어 가는 장: 용사 동료의 증언
            Chapter(list, 5, 36f, new[] { "그림자 숲 어귀", "검은 이끼 길", "박쥐 동굴", "잔당 야영지", "그림자 기사의 길목", "시든 꽃밭", "마왕령 이정표", "부서진 다리", "안개 늪", "검은 숲의 문",
                                          "폐허 성 아랫마을", "무너진 성문", "옛 연병장", "그림자 회랑", "마왕군 병영", "지하 감옥", "옥좌로 가는 계단", "부서진 망루", "옥좌의 방 앞", "그림자에 휘둘린 장군" },
                new[] { "remnant", "shade", "bones", "remnant" }, new[] { "darkknight", "shade" }, new[] { "remnant", "bossgeneral", "shade" });
            Chapter(list, 6, 47f, new[] { "구름 계단 첫 칸", "바람 부는 층계참", "하피 둥지", "무지개 다리", "번개 골렘의 문", "구름 바다", "떠다니는 정원", "깃털 비", "천둥 우는 곳", "먹구름 관문",
                                          "별빛 층계", "바람개비 탑", "하늘 우물", "구름 정령의 놀이터", "폭풍의 눈", "끊어진 계단", "하늘 등대", "날개 쉼터", "여왕의 둥지 앞", "폭풍 하피 여왕" },
                new[] { "harpy", "cloudsprite", "harpy", "cloudsprite" }, new[] { "stormgolem", "cloudsprite" }, new[] { "harpy", "bossharpy", "cloudsprite" });
            Chapter(list, 7, 58f, new[] { "신전 섬 부두", "하얀 돌길", "천사 초소", "빛의 분수", "수호 천사의 문", "기도의 회랑", "금빛 종탑", "날개 도서관", "구름 정원", "심판의 다리",
                                          "여신상 앞뜰", "별 지도 방", "깃털 문서고", "천사 훈련장", "번개 제단", "닫힌 성소", "바람의 계단", "하늘 옥좌 아래", "대천사의 방 앞", "폭풍에 휘둘린 대천사" },
                new[] { "angelguard", "angelarcher", "harpy", "angelguard" }, new[] { "stormgolem", "angelarcher" }, new[] { "harpy", "bossangel", "angelarcher" });
            Chapter(list, 8, 67f, new[] { "가장자리로 가는 길", "색이 바랜 들판", "떠 있는 돌길", "공허 찌꺼기 무리", "틈의 짐승 굴", "거꾸로 내리는 비", "끊어진 지도", "잊힌 마을", "메아리 골짜기", "가장자리 감시탑",
                                          "별이 없는 밤길", "갈라진 땅", "용사의 발자국", "흩어진 기억", "틈 마법사의 탑", "빛이 새는 벽", "마지막 이정표", "세계의 끝 절벽", "파수꾼의 다리 앞", "틈의 파수꾼" },
                new[] { "voidling", "riftmage", "edgeknight", "voidling" }, new[] { "riftbeast", "riftmage" }, new[] { "voidling", "bosswarden", "riftmage" });
            Chapter(list, 9, 76f, new[] { "틈 너머 첫걸음", "뒤집힌 계단", "공허의 강", "부서진 하늘 조각", "틈의 짐승 무리", "용사의 야영 흔적", "검이 꽂혔던 자리", "속삭이는 안개", "기억의 거울", "문지기의 뜰",
                                          "빛과 어둠의 다리", "멈춘 시계탑", "검의 울음", "틈의 회랑", "공허 결정 동굴", "문으로 가는 길", "봉인된 문 앞", "마지막 야영지", "문이 열리는 곳", "공허에 휘둘린 용사의 검" },
                new[] { "voidling", "edgeknight", "riftmage", "voidling" }, new[] { "riftbeast", "edgeknight" }, new[] { "riftmage", "bosssword", "voidling" });
            return list.ToArray();
        }

        /// <summary>장의 스테이지 수: 1장(튜토리얼) 6, 2·3장 15, 4장부터 20.</summary>
        public static int ChapterLength(int ch) => ch == 0 ? TutorialStages : ch <= 2 ? 15 : 20;

        static void Chapter(List<(string, int, string[][], int)> list, int ch, float lv0, string[] names, string[] pool, string[] mini, string[] boss)
        {
            Themes.Add((ch, lv0, pool, mini, boss));
            if (names.Length != ChapterLength(ch - 1)) throw new Exception($"{ch}장은 {ChapterLength(ch - 1)}스테이지여야 함");
            int last = names.Length - 1;
            for (int i = 0; i < names.Length; i++)
            {
                int lv = (int)(lv0 + i * .5f), n = Math.Min(4, 3 + i / 6);   // 레벨은 두 스테이지마다 1, 적 수는 3→4
                var w1 = new string[n]; var w2 = new string[n];
                for (int k = 0; k < n; k++) { w1[k] = pool[(i + k) % pool.Length]; w2[k] = pool[(i * 2 + k + 1) % pool.Length]; }
                bool isBoss = i == last, isElite = !isBoss && i % 5 == 4;   // 5번째마다 강적, 마지막은 보스
                string[][] waves = isBoss ? new[] { w1, boss } : isElite ? new[] { w1, mini } : new[] { w1, w2 };
                string tag = isBoss ? " (보스)" : isElite ? " (강적)" : "";
                list.Add(($"{ch}-{i + 1} {names[i]}{tag}", lv, waves, 220 + 14 * (list.Count - 6)));
            }
        }
        // ---------------------------------------------------------------- 무한 탑: 3장을 깨면 열림, 위로만, 처음 깬 층만 보상
        /// <summary>탑이 열리는 스테이지 (3장을 깨면 = 4장 첫 스테이지).</summary>
        public static int TowerStage => ChapterLength(0) + ChapterLength(1) + ChapterLength(2);
        /// <summary>층마다 적 레벨: 1층 TowerLv0, 한 층에 TowerPer. 봇으로 맞춤 (하루 30분~1시간에 몇 층씩).</summary>
        public static float TowerLv0 = 36, TowerPer = .8f;   // 2026-12-18: 40 → 36 (탑이 열리는 3장 끝에서 1층 승률 80% → 100%)
        /// <summary>층의 적 배치 모양: 그대로 · 왼쪽 · 오른쪽 · 양 끝 · 가운데 (적이 몰린 쪽에 맞춰 놓게).</summary>
        static readonly int[][] TowerShapes = { null, new[] { 0, 1 }, new[] { 4, 3 }, new[] { 0, 4 }, new[] { 2, 1, 3 } };
        public static readonly string[] TowerShapeNames = { "", "왼쪽에 몰림", "오른쪽에 몰림", "양 끝", "가운데" };
        public static int TowerShape(int f) => f % 10 == 9 ? 0 : (f * 3 + f / 10) % TowerShapes.Length;
        /// <summary>층 f(0부터)의 적 무리: 그 층 적 레벨에 맞는 장 (이야기와 같은 세기). 9장 레벨을 넘으면 7·8·9장을 10층마다 돌아감.</summary>
        static (int ch, float lv0, string[] pool, string[] mini, string[] boss) TowerTheme(int f)
        {
            float lv = TowerLv0 + (f / 10 * 10) * TowerPer;   // 10층 묶음의 첫 층 레벨로 (묶음 안에서는 같은 장)
            var last = Themes[Themes.Count - 1];
            if (lv >= last.lv0 + 10) { var late = Themes.Where(x => x.ch >= 7).ToList(); return late[f / 10 % late.Count]; }
            return Themes.Where(x => x.ch >= 3 && x.lv0 <= lv).DefaultIfEmpty(Themes.First(x => x.ch == 3)).Last();
        }
        public static int TowerScene(int f) { int ch = TowerTheme(f).ch, at = 0; for (int c = 0; c < ch - 1; c++) at += ChapterLength(c); return SceneOf(at); }
        public static (string name, int level, string[][] waves, int xp) TowerFloor(int f)
        {
            var t = TowerTheme(f); int i = f % 10, n = f < 30 ? 4 : 5;
            var sh = TowerShapes[TowerShape(f)];
            string At(string id, int k) => sh == null ? id : $"{id}@{sh[k % sh.Length]}";
            var w1 = new string[n]; var w2 = new string[n];
            for (int k = 0; k < n; k++) { w1[k] = At(t.pool[(f + k) % t.pool.Length], k); w2[k] = At(t.pool[(f * 2 + k + 1) % t.pool.Length], k + 1); }
            bool boss = i == 9, elite = i == 4;
            var last = boss ? t.boss : elite ? t.mini.Select((id, k) => At(id, k)).ToArray() : w2;
            string tag = boss ? " (보스)" : elite ? " (강적)" : "";
            return ($"탑 {f + 1}층{tag}", (int)(TowerLv0 + f * TowerPer), new[] { w1, last }, 400 + 30 * f);
        }
        /// <summary>처음 깬 층 보상: 골드·소환석, 5층마다 장비 조각, 10층마다 기억 조각과 소환석 더.</summary>
        public static (long gold, int gems, int shards, int memory) TowerPrize(int f)
            => (500 + 40L * f, f % 10 == 9 ? 120 : 20, f % 5 == 4 ? 5 : 0, f % 10 == 9 ? 10 : 0);

        /// <summary>Who can come out of the summoning circle (story companions too, once you could meet them).</summary>
        /// <summary>보물 동굴(던전): 굴 셋, 굴마다 하루 2번. 골드 굴 = 골드, 수련 굴 = 경험치 물약, 장비 굴(3장부터) = 장비 조각.</summary>
        public static readonly (string name, int level, string[][] waves, int xp)[] Dungeons =
        {
            ("골드 굴", 4, new[] { new[] { "slime", "slime", "archer" }, new[] { "bones", "slime", "archer" } }, 60),
            ("수련 굴", 7, new[] { new[] { "bones", "archer", "archer" }, new[] { "bones", "bones", "archer" }, new[] { "golem" } }, 100),
            ("장비 굴", 10, new[] { new[] { "bones", "archer", "archer", "slime" }, new[] { "bones", "bones", "archer", "archer" }, new[] { "golem", "archer" } }, 150),
        };
        public const int DungeonRunsPerDay = 2;   // 굴마다
        /// <summary>전용 장비가 열리는 곳: 3장 첫 스테이지 (2장을 깨면). 동굴 장비 굴·장비 소환·상점 조각도 이때부터.</summary>
        public static int GearStage => ChapterLength(0) + ChapterLength(1);
        public const int WeaponShards = 40, CharmShards = 60;
        /// <summary>판 위 사거리(칸): 근접 1, 궁수 4, 다른 원거리 3. 한 칸 걷는 데 걸리는 시간.</summary>
        public static int RangeOf(UnitDef d) => !d.Ranged ? 1 : d.Job == Job.Archer ? 4 : 3;
        public const float MoveEvery = 0.35f;
        /// <summary>폐허 마왕성: 5장(그림자 숲길)을 깨면 거점이 됨.</summary>
        public static int CastleStage => ChapterLength(0) + ChapterLength(1) + ChapterLength(2) + ChapterLength(3) + ChapterLength(4);
        public const int FacilityMax = 5;
        public const float TreasuryRate = .15f, TreasuryHours = 2, ForgeDiscount = .1f, TrainingShare = .2f, ThroneCharge = 2f, ThronePower = .08f;
        public static readonly string[] FacilityNames = { "보물고", "대장간", "훈련장", "옥좌" };
        public static string FacilityText(int f, int lv) => f switch
        {
            0 => $"방치 보상 +{TreasuryRate * 100 * lv:0}%, 최대 {12 + TreasuryHours * lv:0}시간",
            1 => $"장비 강화 비용 −{ForgeDiscount * 100 * lv:0}%",
            2 => $"파티 밖 동료도 싸움 경험치 {TrainingShare * 100 * lv:0}%",
            _ => $"마왕의 일격 +{ThronePower * 100 * lv:0}%, 시작 충전 +{ThroneCharge * lv:0}초",
        };
        public static int PotionXp(int stage) => 300 + 20 * stage;
        /// <summary>서고에서 다시 배우는 값: 기술 표 레벨이 높을수록 비쌈.</summary>
        public static long RelearnCost(int level) => 300 + 60L * level;
        public static long CaveGold(int stage) => 600 + 80L * stage;
        /// <summary>액티브가 하나도 없을 때 블록으로 쓰는 기본 기술.</summary>
        public const string FallbackUlt = "smash";
        /// <summary>The cave grows with the story: +0.35 / +0.5 / +0.7 enemy levels per stage you have opened.</summary>
        public static (string name, int level, string[][] waves, int xp) DungeonAt(int d, int progress)
        {
            var b = Dungeons[d]; float per = d == 0 ? .35f : d == 1 ? .5f : .7f;
            return (b.name, b.level + (int)(progress * per), b.waves, b.xp + progress * 6);
        }

        /// <summary>Every companion's own weapon and charm.</summary>
        public static readonly Dictionary<string, GearDef[]> Gear = new()
        {
            ["guard"] = new[] { new GearDef("guard", GearSlot.Weapon, "졸음 쫓는 방패검", "야근 내내 손에서 놓지 않은 검"), new GearDef("guard", GearSlot.Charm, "야근 보온병", "식지 않는 커피 한 병", GearEffect.StartShield) },
            ["dwarf"] = new[] { new GearDef("dwarf", GearSlot.Weapon, "외상 사절 망치", "손잡이에 '현금만'이라고 새겨져 있다"), new GearDef("dwarf", GearSlot.Charm, "두꺼운 장부", "갚지 않은 이름이 빼곡하다", GearEffect.Thorns) },
            ["captain"] = new[] { new GearDef("captain", GearSlot.Weapon, "감독관의 불꽃 지휘검", "조각의 불이 아직 남아 있다"), new GearDef("captain", GearSlot.Charm, "그을린 호루라기", "불면 모두가 서두른다", GearEffect.Haste) },
            ["mage"] = new[] { new GearDef("mage", GearSlot.Weapon, "견습생의 별똥 지팡이", "직접 주운 별똥을 박았다"), new GearDef("mage", GearSlot.Charm, "주운 별조각 목걸이", "주인을 자꾸 부른다", GearEffect.BlockBias) },
            ["imp"] = new[] { new GearDef("imp", GearSlot.Weapon, "마왕군 막내 단검", "카르녹스 님께 받은 첫 선물"), new GearDef("imp", GearSlot.Charm, "수로 쥐 방울", "울리면 마왕님이 돌아본다", GearEffect.KingCharge) },
            ["sprite"] = new[] { new GearDef("sprite", GearSlot.Weapon, "새싹 물뿌리개", "닿는 곳마다 꽃이 핀다"), new GearDef("sprite", GearSlot.Charm, "꽃잎 머리핀", "향기가 상처를 달랜다", GearEffect.TeamHeal) },
            ["elf"] = new[] { new GearDef("elf", GearSlot.Weapon, "백발백중(자칭) 활", "가끔은 진짜로 맞는다"), new GearDef("elf", GearSlot.Charm, "명중 기념 배지", "맞힐 때마다 힘이 난다", GearEffect.KillHeal) },
            ["bear"] = new[] { new GearDef("bear", GearSlot.Weapon, "꿀 묻은 통나무", "핥으면 아직 달다"), new GearDef("bear", GearSlot.Charm, "낮잠 베개", "어디서든 잘 수 있다", GearEffect.StartShield) },
            ["elder"] = new[] { new GearDef("elder", GearSlot.Weapon, "얼음꽃 지팡이", "녹지 않는 꽃이 핀다"), new GearDef("elder", GearSlot.Charm, "성수 이슬 목걸이", "시간이 천천히 흐른다", GearEffect.Haste) },
            ["angel"] = new[] { new GearDef("angel", GearSlot.Weapon, "견습 번개창", "번개가 아직 반쯤만 나온다"), new GearDef("angel", GearSlot.Charm, "떨어진 깃털 한 장", "가벼워서 발걸음이 빨라진다", GearEffect.Haste) },
            ["sword"] = new[] { new GearDef("sword", GearSlot.Weapon, "이 빠진 칼집", "주인을 기다리며 녹슬었다"), new GearDef("sword", GearSlot.Charm, "용사의 손수건", "아직 주인의 냄새가 난다") },
            ["bard"] = new[] { new GearDef("bard", GearSlot.Weapon, "낡은 류트", "줄 하나가 늘 반음 낮다"), new GearDef("bard", GearSlot.Charm, "첫 공연 표", "관객은 한 명이었다", GearEffect.TeamHeal) },
            ["ghost"] = new[] { new GearDef("ghost", GearSlot.Weapon, "주인 잃은 기사검", "누구 것이었는지 부우도 모른다"), new GearDef("ghost", GearSlot.Charm, "따뜻한 이불", "유령도 추위를 탄다", GearEffect.StartShield) },
            ["cat"] = new[] { new GearDef("cat", GearSlot.Weapon, "생선뼈 단검", "아직 비린내가 난다"), new GearDef("cat", GearSlot.Charm, "방울 목걸이", "도적인데 소리가 난다", GearEffect.Haste) },
            ["veteran"] = new[] { new GearDef("veteran", GearSlot.Weapon, "용사단의 낡은 대검", "날에 다섯 이름이 새겨져 있다"), new GearDef("veteran", GearSlot.Charm, "용사가 남긴 쪽지", "'끝난 게 아니야'", GearEffect.KillHeal) },
            ["general"] = new[] { new GearDef("general", GearSlot.Weapon, "마왕군 군기창", "찢어진 군기가 아직 펄럭인다"), new GearDef("general", GearSlot.Charm, "부서진 군단 휘장", "옛 부하들의 이름이 적혀 있다", GearEffect.StartShield) },
            ["skel"] = new[] { new GearDef("skel", GearSlot.Weapon, "덜그럭 뼈활", "쏠 때마다 어깨가 덜그럭거린다"), new GearDef("skel", GearSlot.Charm, "따뜻한 찜질팩", "뼈마디에 그만이다", GearEffect.KillHeal) },
            ["baker"] = new[] { new GearDef("baker", GearSlot.Weapon, "긴 빵 주걱", "빵도 꺼내고 적도 친다"), new GearDef("baker", GearSlot.Charm, "화덕 모양 브로치", "늘 따뜻하다", GearEffect.TeamHeal) },
            ["fox"] = new[] { new GearDef("fox", GearSlot.Weapon, "고드름 지팡이", "핥으면 혀가 붙는다"), new GearDef("fox", GearSlot.Charm, "털실 목도리", "꼬리에 감으면 딱 맞다", GearEffect.BlockBias) },
            ["breeze"] = new[] { new GearDef("breeze", GearSlot.Weapon, "깃털 활", "바람이 대신 시위를 당긴다"), new GearDef("breeze", GearSlot.Charm, "풍향계 귀걸이", "늘 엉뚱한 쪽을 가리킨다", GearEffect.Haste) },
            ["pickpocket"] = new[] { new GearDef("pickpocket", GearSlot.Weapon, "별 조각 단검", "주운 별을 갈아 만들었다"), new GearDef("pickpocket", GearSlot.Charm, "빈 별 주머니", "아직 반도 못 채웠다", GearEffect.Lifesteal) },
            ["petal"] = new[] { new GearDef("petal", GearSlot.Weapon, "꽃대 지팡이", "물을 주면 조금 자란다"), new GearDef("petal", GearSlot.Charm, "꽃잎 책갈피", "읽다 만 마법서에 꽂혀 있다", GearEffect.BlockBias) },
            ["nurse"] = new[] { new GearDef("nurse", GearSlot.Weapon, "큰 붕대 두루마리", "끝이 보이지 않는다"), new GearDef("nurse", GearSlot.Charm, "식은 찻잔", "밤샘의 친구", GearEffect.TeamHeal) },
            ["porter"] = new[] { new GearDef("porter", GearSlot.Weapon, "짐꾼의 나무망치", "말뚝도 박고 적도 박는다"), new GearDef("porter", GearSlot.Charm, "닳은 멜빵", "짐이 무거울수록 든든하다", GearEffect.StartShield) },
            ["orchard"] = new[] { new GearDef("orchard", GearSlot.Weapon, "사과나무 활", "가지 하나를 깎아 만들었다"), new GearDef("orchard", GearSlot.Charm, "밀짚모자", "햇볕도 화살도 조금 막는다", GearEffect.StartShield) },
            ["squirrel"] = new[] { new GearDef("squirrel", GearSlot.Weapon, "도토리 새총활", "도토리가 화살보다 많다"), new GearDef("squirrel", GearSlot.Charm, "볼주머니 도토리", "배고플 때 하나씩", GearEffect.KillHeal) },
            ["astro"] = new[] { new GearDef("astro", GearSlot.Weapon, "별자리 지구본", "돌리면 내일이 보인다(가끔)"), new GearDef("astro", GearSlot.Charm, "금테 안경", "별은 잘 보이는데 발밑은 안 보인다", GearEffect.KingCharge) },
            ["spring"] = new[] { new GearDef("spring", GearSlot.Weapon, "작은 물 항아리", "아무리 따라도 줄지 않는다"), new GearDef("spring", GearSlot.Charm, "조약돌 목걸이", "샘 바닥에서 주웠다", GearEffect.TeamHeal) },
            ["butler"] = new[] { new GearDef("butler", GearSlot.Weapon, "열쇠 꾸러미", "맞는 열쇠는 늘 마지막에 나온다"), new GearDef("butler", GearSlot.Charm, "외눈 안경", "먼지 한 톨도 놓치지 않는다", GearEffect.Haste) },
            ["salamander"] = new[] { new GearDef("salamander", GearSlot.Weapon, "화로 방패검", "손잡이가 늘 따뜻하다"), new GearDef("salamander", GearSlot.Charm, "불씨 주머니", "꺼지지 않는 불씨 한 톨", GearEffect.Thorns) },
            ["snowpriest"] = new[] { new GearDef("snowpriest", GearSlot.Weapon, "눈꽃 지팡이", "녹지 않는 눈꽃이 달렸다"), new GearDef("snowpriest", GearSlot.Charm, "얼음 방울", "흔들면 맑은 소리가 난다", GearEffect.TeamHeal) },
            ["lantern"] = new[] { new GearDef("lantern", GearSlot.Weapon, "보랏빛 등불", "그림자를 비추는 등"), new GearDef("lantern", GearSlot.Charm, "낡은 등불 심지", "아직 반쯤 남았다", GearEffect.KillHeal) },
            ["courier"] = new[] { new GearDef("courier", GearSlot.Weapon, "번개 우편창", "편지를 꽂아 던진다"), new GearDef("courier", GearSlot.Charm, "배달 가방", "늘 한 통이 더 들어간다", GearEffect.Haste) },
            ["cartographer"] = new[] { new GearDef("cartographer", GearSlot.Weapon, "수정 활", "별빛을 모아 쏜다"), new GearDef("cartographer", GearSlot.Charm, "별 지도 두루마리", "어디든 길이 보인다", GearEffect.BlockBias) },
            ["dew"] = new[] { new GearDef("dew", GearSlot.Weapon, "풀잎 단검", "새벽마다 이슬로 닦는다"), new GearDef("dew", GearSlot.Charm, "물방울 귀걸이", "햇빛에 무지개가 진다", GearEffect.Haste) },
            ["armor"] = new[] { new GearDef("armor", GearSlot.Weapon, "녹슨 기사검", "녹은 슬어도 맹세는 그대로"), new GearDef("armor", GearSlot.Charm, "빛바랜 문장", "옛 왕국의 문장이다", GearEffect.StartShield) },
            ["mossrock"] = new[] { new GearDef("mossrock", GearSlot.Weapon, "이끼 주먹돌", "손에 꼭 맞는 돌"), new GearDef("mossrock", GearSlot.Charm, "새 둥지", "머리 위에 새가 산다", GearEffect.Thorns) },
            ["acrobat"] = new[] { new GearDef("acrobat", GearSlot.Weapon, "리본 단도", "돌릴수록 반짝인다"), new GearDef("acrobat", GearSlot.Charm, "방울 발찌", "걸을 때마다 딸랑", GearEffect.Haste) },
            ["hedgehog"] = new[] { new GearDef("hedgehog", GearSlot.Weapon, "약초 지팡이", "끝에 민트가 자란다"), new GearDef("hedgehog", GearSlot.Charm, "도토리 약병", "쓴맛은 조금", GearEffect.TeamHeal) },
            ["moonhunter"] = new[] { new GearDef("moonhunter", GearSlot.Weapon, "초승달 활", "달이 차면 시위도 팽팽해진다"), new GearDef("moonhunter", GearSlot.Charm, "부엉이 깃털", "밤길에도 길을 잃지 않는다", GearEffect.BlockBias) },
            ["librarian"] = new[] { new GearDef("librarian", GearSlot.Weapon, "두꺼운 금서", "베개로 쓰면 꿈을 꾼다"), new GearDef("librarian", GearSlot.Charm, "서고 열쇠", "가장 깊은 책장을 연다", GearEffect.KingCharge) },
            ["candy"] = new[] { new GearDef("candy", GearSlot.Weapon, "막대사탕 지팡이", "녹지 않는 마법 사탕"), new GearDef("candy", GearSlot.Charm, "설탕 별 머리핀", "반짝이면 단내가 난다", GearEffect.Haste) },
            ["firework"] = new[] { new GearDef("firework", GearSlot.Weapon, "축포 석궁", "쏠 때마다 펑 소리"), new GearDef("firework", GearSlot.Charm, "도화선 묶음", "불붙이기 전엔 얌전하다", GearEffect.KillHeal) },
            ["badger"] = new[] { new GearDef("badger", GearSlot.Weapon, "곡괭이 도끼", "굴도 파고 나무도 벤다"), new GearDef("badger", GearSlot.Charm, "흙 묻은 두건", "빨아도 흙냄새가 난다", GearEffect.Thorns) },
            ["glacier"] = new[] { new GearDef("glacier", GearSlot.Weapon, "서리 망치", "두드리면 눈꽃이 튄다"), new GearDef("glacier", GearSlot.Charm, "얼음꽃 브로치", "한여름에도 녹지 않는다", GearEffect.StartShield) },
            ["chime"] = new[] { new GearDef("chime", GearSlot.Weapon, "은 종 지팡이", "흔들면 바람이 분다"), new GearDef("chime", GearSlot.Charm, "깃털 리본", "바람결을 읽는다", GearEffect.TeamHeal) },
            ["nebula"] = new[] { new GearDef("nebula", GearSlot.Weapon, "별가루 구슬", "안에서 작은 별이 돈다"), new GearDef("nebula", GearSlot.Charm, "유성 귀고리", "소원을 하나 들어준다고", GearEffect.KingCharge) },
            ["flamedancer"] = new[] { new GearDef("flamedancer", GearSlot.Weapon, "쌍 곡도", "춤출 때 불꽃 꼬리가 남는다"), new GearDef("flamedancer", GearSlot.Charm, "붉은 비단 띠", "타지 않는 비단", GearEffect.Lifesteal) },
            ["moonshade"] = new[] { new GearDef("moonshade", GearSlot.Weapon, "초승달 방울", "밤에만 소리가 난다"), new GearDef("moonshade", GearSlot.Charm, "검은 면사포", "달빛을 조금 가린다", GearEffect.TeamHeal) },
            ["wolf"] = new[] { new GearDef("wolf", GearSlot.Weapon, "달빛 송곳니 너클", "보름달 밤에 빛난다"), new GearDef("wolf", GearSlot.Charm, "뼈다귀 목걸이", "먹을수록 배고프다", GearEffect.Lifesteal) },
        };
        public const int GearMaxRank = 5, GearMaxPlus = 10;
        public static float GearStat(int rank, int plus) => rank <= 0 ? 0 : (.10f + .05f * (rank - 1)) * (1 + .1f * plus);   // 무기 공격·장신구 체력 +% (방어는 절반)
        public static float GearUltBonus(int rank) => rank <= 0 ? 0 : .1f * rank;                                                // 맞는 연결로 쓰면 궁극기 +%
        public static float GearEffectValue(GearEffect e, int rank) => e switch
        {
            GearEffect.StartShield => .15f + .05f * (rank - 1), GearEffect.Thorns => .10f + .04f * (rank - 1), GearEffect.Haste => .08f + .03f * (rank - 1),
            GearEffect.BlockBias => .20f + .10f * (rank - 1), GearEffect.KingCharge => 2f + 1f * (rank - 1), GearEffect.TeamHeal => .03f + .01f * (rank - 1),
            GearEffect.KillHeal => .08f + .03f * (rank - 1), _ => .06f + .02f * (rank - 1),
        };
        public static string GearEffectText(GearEffect e, int rank)
        {
            float v = GearEffectValue(e, Math.Max(1, rank));
            return e switch
            {
                GearEffect.StartShield => $"전투 시작 때 최대 체력 {v * 100:0}% 방어막",
                GearEffect.Thorns => $"근접 공격을 받으면 피해의 {v * 100:0}% 되돌림",
                GearEffect.Haste => $"공격 속도 +{v * 100:0}%",
                GearEffect.BlockBias => $"이 동료 블록이 {v * 100:0}% 더 자주 떨어짐",
                GearEffect.KingCharge => $"마왕 필살기 충전 +{v:0}초로 시작",
                GearEffect.TeamHeal => $"궁극기를 쓰면 동료 모두 최대 체력 {v * 100:0}% 회복",
                GearEffect.KillHeal => $"적을 쓰러뜨리면 최대 체력 {v * 100:0}% 회복",
                _ => $"준 피해의 {v * 100:0}% 흡혈",
            };
        }

        public static readonly string[] Recruitable = { "guard", "mage", "sprite", "dwarf", "imp", "captain", "elf", "wolf", "bard", "ghost", "cat", "skel", "baker", "fox", "breeze", "pickpocket", "petal", "nurse", "porter", "orchard", "squirrel", "astro", "spring", "butler", "dew", "armor", "mossrock", "acrobat", "hedgehog", "candy", "firework", "badger", "glacier", "chime", "nebula", "flamedancer", "moonshade" };
        /// <summary>이야기에서는 만나지 않고 소환진에서만 나오는 동료.</summary>
        public static readonly string[] SummonOnly = { "elf", "wolf", "bard", "ghost", "cat", "skel", "baker", "fox", "breeze", "pickpocket", "petal", "nurse", "porter", "orchard", "squirrel", "astro", "spring", "butler", "dew", "armor", "mossrock", "acrobat", "hedgehog", "candy", "firework", "badger", "glacier", "chime", "nebula", "flamedancer", "moonshade" };

        public static string ChainName(ChainKind k) => k == ChainKind.Quick ? "1연결형" : k == ChainKind.Pair ? "2연결형" : "3연결형";
        // ---- 연결 보너스 (2026-12-18): 영웅마다 퍼짐·위력·특수 효과. 고유 궁극기는 Stacks대로라 해당 없음
        static readonly Dictionary<string, (ChainStyle, StyleFx)> styles = new()
        {
            ["imp"] = (ChainStyle.Power, StyleFx.None), ["wolf"] = (ChainStyle.Power, StyleFx.None), ["cat"] = (ChainStyle.Power, StyleFx.None), ["pickpocket"] = (ChainStyle.Power, StyleFx.None),
            ["butler"] = (ChainStyle.Power, StyleFx.None), ["dew"] = (ChainStyle.Power, StyleFx.None), ["moonhunter"] = (ChainStyle.Power, StyleFx.None), ["cartographer"] = (ChainStyle.Power, StyleFx.None),
            ["badger"] = (ChainStyle.Power, StyleFx.None), ["armor"] = (ChainStyle.Power, StyleFx.None), ["veteran"] = (ChainStyle.Power, StyleFx.None), ["sword"] = (ChainStyle.Power, StyleFx.None),
            ["captain"] = (ChainStyle.Power, StyleFx.None), ["flamedancer"] = (ChainStyle.Power, StyleFx.None),
            ["guard"] = (ChainStyle.Effect, StyleFx.Stun), ["bear"] = (ChainStyle.Effect, StyleFx.Stun), ["ghost"] = (ChainStyle.Effect, StyleFx.Stun), ["librarian"] = (ChainStyle.Effect, StyleFx.Stun),
            ["dwarf"] = (ChainStyle.Effect, StyleFx.DefDown),
            ["elder"] = (ChainStyle.Effect, StyleFx.Slow), ["fox"] = (ChainStyle.Effect, StyleFx.Slow), ["glacier"] = (ChainStyle.Effect, StyleFx.Slow),
            ["salamander"] = (ChainStyle.Effect, StyleFx.Burn), ["lantern"] = (ChainStyle.Effect, StyleFx.Burn),
            ["general"] = (ChainStyle.Effect, StyleFx.King),
            ["mossrock"] = (ChainStyle.Effect, StyleFx.Push), ["porter"] = (ChainStyle.Effect, StyleFx.Push),
            ["sprite"] = (ChainStyle.Effect, StyleFx.Heal), ["bard"] = (ChainStyle.Effect, StyleFx.Heal), ["baker"] = (ChainStyle.Effect, StyleFx.Heal), ["nurse"] = (ChainStyle.Effect, StyleFx.Heal),
            ["spring"] = (ChainStyle.Effect, StyleFx.Heal), ["snowpriest"] = (ChainStyle.Effect, StyleFx.Heal), ["hedgehog"] = (ChainStyle.Effect, StyleFx.Heal), ["chime"] = (ChainStyle.Effect, StyleFx.Heal),
            ["moonshade"] = (ChainStyle.Effect, StyleFx.Heal),
        };
        /// <summary>영웅의 연결 보너스 종류 (목록에 없으면 퍼짐).</summary>
        public static (ChainStyle style, StyleFx fx) StyleOf(string id) => styles.TryGetValue(id, out var v) ? v : (ChainStyle.Spread, StyleFx.None);
        /// <summary>연결 보너스가 켜지는 세기: 3연결형은 3연결, 2연결형은 2연결부터 1, 1연결형은 3연결이면 절반.</summary>
        public static float StyleTier(ChainKind k, int chain) => k == ChainKind.Big ? (chain >= 3 ? 1 : 0) : k == ChainKind.Pair ? (chain >= 2 ? 1 : 0) : (chain >= 3 ? .5f : 0);
        public static float StylePowerBig = 2.2f, StylePowerPair = 1.4f, StylePowerQuick = 1.3f, StyleFxBig = 1.3f, StyleFxPair = 1.15f, StyleFxQuick = 1.1f, StyleCleaveBig = 1.4f, StyleCleavePair = 1.2f, StyleCleaveQuick = 1.15f;
        /// <summary>연결 보너스로 더 붙는 위력 배율.</summary>
        public static float StyleMul(ChainStyle st, ChainKind k, Effect e, int chain)
        {
            if (StyleTier(k, chain) <= 0 || !Hits(e)) return 1;
            float Pick(float big, float pair, float quick) => k == ChainKind.Big ? big : k == ChainKind.Pair ? pair : quick;
            return st == ChainStyle.Power ? Pick(StylePowerBig, StylePowerPair, StylePowerQuick)
                 : st == ChainStyle.Effect ? Pick(StyleFxBig, StyleFxPair, StyleFxQuick)
                 : e == Effect.Cleave ? Pick(StyleCleaveBig, StyleCleavePair, StyleCleaveQuick) : 1;
        }
        /// <summary>적을 때리는 기술인가 (연결 보너스는 때리는 기술만).</summary>
        public static bool Hits(Effect e) => e is Effect.Strike or Effect.Snipe or Effect.Execute or Effect.Push or Effect.Burn or Effect.Stun or Effect.Chill or Effect.Cleave or Effect.Row or Effect.Column or Effect.Splash or Effect.Chain;
        public static string StyleName(ChainStyle st) => st == ChainStyle.Power ? "위력" : st == ChainStyle.Effect ? "특수 효과" : "퍼짐";
        public static string FxName(StyleFx fx) => fx switch { StyleFx.Stun => "기절", StyleFx.Burn => "화상", StyleFx.DefDown => "방어↓", StyleFx.Slow => "느리게", StyleFx.Heal => "동료 회복", StyleFx.King => "마왕 충전", StyleFx.Push => "밀치기", _ => "" };
        /// <summary>처음부터 광역기로 시작하는 동료 (2026-12-18): 원래 Lv 10~30에 배우던 광역기를 Lv 1로 당김. 옛 저장 옮기기에 씀.</summary>
        public static readonly Dictionary<string, string> WideStart = new() { ["porter"] = "quake", ["veteran"] = "sweep", ["mossrock"] = "quake", ["acrobat"] = "whirl", ["squirrel"] = "volley", ["firework"] = "volley", ["skel"] = "pierce", ["candy"] = "blast", ["nebula"] = "chainbolt", ["bard"] = "volley" };
        public const float ActiveAsUlt = 1.9f;
        public static float AllyAtk = 1.45f, AllyHp = 1.4f;   // 액티브가 스스로 안 나가는 만큼 동료 기본 힘을 올림 (봇으로 맞춤)   // 배운 액티브를 궁극기로 쓰면 위력 ×1.5 (연결 배율은 동료의 연결형대로)
        public static float Big3 = 6f;
        public static float[] ChainMul(SkillDef s) => s.Mul ?? ChainMul(s.Chain);
        public static float[] ChainMul(ChainKind k) => k == ChainKind.Quick ? new[] { 0, 1f, 1.8f, 2.5f } : k == ChainKind.Pair ? new[] { 0, 1f, 3.4f, 4.4f } : new[] { 0, 1f, 2.4f, Big3 };

        public static readonly string[] Chapters = { "1장 축제 끝난 왕도 (튜토리얼)", "2장 엘프의 숲 변두리", "3장 얼어붙은 성수", "4장 국경 요새", "5장 그림자 숲길", "6장 구름 계단", "7장 하늘 섬 신전", "8장 세계의 가장자리", "9장 틈의 문" };
        public static int ChapterOf(int stage)
        {
            int ch = 0, start = 0;
            while (stage >= start + ChapterLength(ch)) { start += ChapterLength(ch); ch++; }
            return ch;
        }
        /// <summary>전투 배경: 0 왕도, 1 대장간 거리, 2 엘프 숲, 3 얼어붙은 성수 (4 보물 동굴은 화면이 정함).</summary>
        /// <summary>전투 배경: 0 왕도, 1 대장간 거리, 2 엘프의 숲, 3 얼어붙은 성수, 4 보물 동굴, 5 국경 요새, 6 그림자 숲길, 7 구름 계단, 8 하늘 섬 신전, 9 세계의 가장자리, 10 틈의 문.</summary>
        public static int SceneOf(int stage) { int ch = ChapterOf(stage); return stage < 3 ? 0 : stage < TutorialStages ? 1 : ch <= 2 ? 1 + ch : ch + 2; }

        // ---- 마왕 (파티 밖)
        public static float EnemyHpMul = 3.0f, EnemyAtkMul = 1.55f, BossAtk = 0.8f, BossHp = 0.95f;
        public static int WallFrom = 21; public static float WallHp = 1.4f, WallAtk = 1.25f;   // 3장부터 적을 더 세게: 다시 깨기·장비·별로 스펙을 올려야 깸 (봇 story/grind로 맞춤)   // 밸런스 손잡이 (봇으로 맞춤)
        public const float KingCharge = 20f;          // 필살기 충전 초
        public const float KingStart = 10f;           // 전투 시작 때 이미 찬 양
        public const float KingPower = 2.2f;          // × 파티 평균 공격
        // 진화: Lv 20 + ★2 + 골드. 능력 ×1.3, 궁극기 ×1.25, 이름이 바뀜
        public const int EvolveLevel = 20, EvolveStar = 2, EvolveGold = 1500;
        public const float EvolveScale = 1.3f, EvolveUltMul = 1.25f;
        public static readonly Dictionary<string, string> Titles = new()
        {
            ["guard"] = "야근 경비병", ["dwarf"] = "외상 사절", ["captain"] = "불꽃 감독관", ["mage"] = "방랑 견습생",
            ["imp"] = "옛 마왕군 막내", ["sprite"] = "새싹 정령", ["elf"] = "백발백중(자칭)", ["wolf"] = "배고픈 사냥꾼", ["bear"] = "졸린 숲지기", ["elder"] = "얼음꽃 장로",
            ["veteran"] = "은퇴한 대검사", ["general"] = "옛 마왕군 장군", ["angel"] = "길 잃은 천사 견습생", ["sword"] = "깨어난 용사의 검", ["bard"] = "떠돌이 음유시인", ["ghost"] = "겁 많은 유령 기사", ["cat"] = "길고양이 도적",
            ["skel"] = "뼈마디 쑤시는 명사수", ["baker"] = "빵 굽는 마족 수녀", ["fox"] = "꼬리 시린 눈여우", ["breeze"] = "장난꾸러기 바람",
            ["pickpocket"] = "별 줍는 소매치기", ["petal"] = "꽃잎 마법사", ["nurse"] = "밤샘 유령 간호사", ["porter"] = "힘센 마족 짐꾼",
            ["orchard"] = "과수원 새 쫓는 궁수", ["squirrel"] = "도토리 모으는 다람쥐 사수", ["astro"] = "별자리 보는 마족 점성가", ["spring"] = "맑은 샘물 정령", ["butler"] = "열쇠 꾸러미 유령 집사",
            ["salamander"] = "불씨 지키는 레서판다 기사", ["snowpriest"] = "눈꽃 무녀", ["lantern"] = "그림자 등불지기", ["courier"] = "번개 우편배달부", ["cartographer"] = "별 지도 그리는 사수",
            ["dew"] = "아침 이슬 정령", ["armor"] = "맹세 지키는 빈 갑옷", ["mossrock"] = "이끼 바위 정령", ["acrobat"] = "줄타기 곡예사", ["hedgehog"] = "약초 고슴도치",
            ["moonhunter"] = "달빛 사냥꾼", ["librarian"] = "마왕성 서고 사서", ["candy"] = "솜사탕 마녀", ["firework"] = "축포 장인", ["badger"] = "근성 오소리",
            ["glacier"] = "얼음 방패 엘프 기사", ["chime"] = "바람 종지기", ["nebula"] = "별먼지 정령", ["flamedancer"] = "불꽃 검무가", ["moonshade"] = "달그림자 무녀",
        };
        public static readonly Dictionary<string, string> EvolveTitles = new()   // 진화하면 칭호가 바뀜
        {
            ["guard"] = "철벽의", ["dwarf"] = "명장", ["captain"] = "홍염 기사단장", ["mage"] = "대마법사",
            ["imp"] = "그림자 도깨비 왕", ["sprite"] = "고목의", ["elf"] = "바람의 명사수", ["wolf"] = "은빛 늑대왕", ["bear"] = "숲의 수호곰", ["elder"] = "만년설의 대장로",
            ["veteran"] = "다시 든 대검", ["general"] = "그림자 군단장", ["angel"] = "폭풍의 대천사", ["sword"] = "틈을 가르는 성검", ["bard"] = "전설의 음유시인", ["ghost"] = "용감한 유령 기사", ["cat"] = "밤거리의 왕",
            ["skel"] = "달빛 해골 명사수", ["baker"] = "화덕의 성녀", ["fox"] = "눈보라 여우 대마법사", ["breeze"] = "돌개바람 명궁",
            ["pickpocket"] = "은하의 대도", ["petal"] = "꽃비의 현자", ["nurse"] = "새벽빛 간호장", ["porter"] = "산을 나르는 장사",
            ["orchard"] = "황금 과수원의 명궁", ["squirrel"] = "숲의 도토리 명사수", ["astro"] = "운명을 읽는 대점성가", ["spring"] = "생명의 샘", ["butler"] = "고성의 집사장",
            ["salamander"] = "용광로의 수호 기사", ["snowpriest"] = "만년설의 무녀장", ["lantern"] = "밤길을 밝히는 등불", ["courier"] = "폭풍의 전령", ["cartographer"] = "별바다 항해사",
            ["dew"] = "새벽빛 정령", ["armor"] = "불멸의 맹세 기사", ["mossrock"] = "숲을 지키는 큰 바위", ["acrobat"] = "하늘 서커스의 별", ["hedgehog"] = "숲의 약초 선생",
            ["moonhunter"] = "보름달의 명사수", ["librarian"] = "금서고의 주인", ["candy"] = "구름 과자 대마녀", ["firework"] = "밤하늘의 축제왕", ["badger"] = "꺾이지 않는 오소리 대장",
            ["glacier"] = "만년빙의 수호자", ["chime"] = "폭풍을 부르는 종", ["nebula"] = "은하의 정령", ["flamedancer"] = "태양의 검무가", ["moonshade"] = "그믐달의 무녀장",
        };
        public const string KingName = "카르녹스", WatcherName = "피오";
        public const int TutorialStages = 6;   // 1-1 ~ 2-3: 튜토리얼, 깨면 자동 전투가 열림
        public const float KingPassiveBlock = 0.95f;  // 왕의 위엄: 블록 간격
        // 마왕: 파티 밖, 상시 효과와 연결 반응
        public static readonly string[] KingTraits = { "왕의 위엄: 블록 간격 −5%", "지휘: 동료가 3연결을 쓰면 3초간 동료 모두 공격 +35%", "군림: 필살기를 쓰면 5초간 동료 모두 방어 +30%" };
    }
}
