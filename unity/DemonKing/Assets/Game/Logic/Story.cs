// 이야기: 누가 말하는지와 대사, 스테이지를 처음 깨면 합류하는 동료와 돌아오는 조각.
// 말하는 사람 id: king(마왕), watcher(감시자), 그 밖에는 동료/적 id (그림이 같은 id로 있음).
using System.Collections.Generic;

namespace DemonKing.Logic
{
    public static class Story
    {
        public static readonly string[] StartWith = { "guard", "mage" };
        public static readonly Dictionary<int, string> JoinAfter = new() { [0] = "sprite", [1] = "dwarf", [2] = "imp", [5] = "captain", [14] = "bear", [35] = "elder" };
        public static readonly Dictionary<int, Shard> ShardAfter = new() { [5] = Shard.Fire, [35] = Shard.Frost };

        public static readonly Dictionary<string, string> Speaker = new()
        {
            ["king"] = "마왕 카르녹스", ["watcher"] = "감시자 피오", ["guard"] = "브로크", ["mage"] = "루미", ["sprite"] = "모아",
            ["dwarf"] = "둠바르", ["imp"] = "핌", ["captain"] = "이그나", ["bosscaptain"] = "이그나", ["bear"] = "우르", ["elder"] = "엘레시아", ["bosselder"] = "엘레시아",
        };

        /// <summary>Scenes: "intro" before the first stage, "before:N" before stage N the first time, "after:N" when it is first won.</summary>
        public static readonly Dictionary<string, (string who, string text)[]> Scenes = new()
        {
            ["intro"] = new[]
            {
                ("watcher", "저는 여신님의 감시자 피오예요. 용사 축제가 끝난 다음 날 밤… 용사님이 사라졌어요."),
                ("watcher", "그래서 여신님이 대신할 사람을 고르셨는데요."),
                ("king", "…그게 왜 나냐. 나는 그 용사한테 진 마왕 카르녹스다."),
                ("watcher", "힘을 거의 잃고 이렇게 작아지셨잖아요. 계약서에 서명도 하셨고요."),
                ("king", "흥. 내 힘 조각을 되찾을 때까지만이다. 다섯 조각, 전부."),
                ("watcher", "그럼 '대타 용사'님, 첫 동료부터 만나러 가요!"),
                ("guard", "야근 중인 경비병 브로크예요. 어… 꼬마? 마왕? 아무튼 거리에 괴물이 나왔어요. 도와줄 거죠?"),
                ("mage", "견습 마법사 루미야. 마왕이 용사 노릇이라니, 구경할 만하잖아. 나도 따라갈게."),
            },
            ["after:0"] = new[]
            {
                ("sprite", "축제 꽃장식에서 깨어났는데… 거리가 엉망이네요."),
                ("king", "넌 뭐냐. 꽃이 말을 하네."),
                ("sprite", "새싹 정령 모아예요. 다친 사람이 많아요. 저도 같이 갈게요!"),
            },
            ["after:1"] = new[]
            {
                ("dwarf", "흠, 둠바르 님이 뒷골목 해골 놈들을 혼자 치우려던 참이었는데. 아, 외상은 안 받는다."),
                ("dwarf", "대장간에 불이 났어. 불꽃 속에 뭔가 붉게 빛나는 게 있더군."),
                ("king", "…내 조각이다. 따라와, 둠바르."),
            },
            ["after:2"] = new[]
            {
                ("imp", "히익! 카, 카르녹스 님?! 살아 계셨어요?! 저예요, 마왕군 막내 핌!"),
                ("king", "목소리 낮춰. 지금은 '대타 용사'다."),
                ("imp", "수로에 숨어 지내던 마족 아이들이 다 겁먹었어요. 저도 데려가 주세요!"),
                ("watcher", "인간과 마족이 한 파티라니… 여신님이 보시면 기절하시겠어요."),
            },
            ["before:5"] = new[]
            {
                ("bosscaptain", "이 힘… 이 불꽃만 있으면 왕도를 지킬 수 있어…!"),
                ("king", "그건 내 힘이다. 돌려받겠다."),
            },
            ["after:5"] = new[]
            {
                ("captain", "…내가 무슨 짓을. 머리가 불타는 것 같았어."),
                ("king", "조각이 사람을 홀린 거다. 네 탓만은 아니야."),
                ("captain", "빚을 졌군. 경비대장 이그나의 검, 이제 너를 위해 쓰겠다."),
                ("watcher", "불꽃 조각을 되찾았어요! 마왕 인장 한 칸이 열렸어요."),
                ("king", "이제 하나. 남은 건 넷이다."),
            },
            ["after:6"] = new[]
            {
                ("watcher", "숲 안쪽은 엘프들 땅이에요. 인간도 마족도 반기지 않는대요."),
                ("king", "반기든 말든. 이 숲에서 서리 조각 냄새가 난다."),
                ("imp", "카르녹스 님… 엘프랑 마족은 옛날에 크게 싸웠대요. 저 들키면 혼나요."),
            },
            ["after:14"] = new[]
            {
                ("bear", "흐아암… 누가 내 낮잠 자리를 이렇게 시끄럽게 하나 했더니."),
                ("bear", "숲지기 우르다. 늑대들이 얼어붙어서 사납게 굴어. 장로님이 이상해지신 뒤로."),
                ("king", "그럼 같이 가지, 곰."),
                ("bear", "…자다 깨서 따라가는 거다. 꿀은 챙겨 줘."),
            },
            ["after:20"] = new[]
            {
                ("watcher", "길이 점점 얼어붙어요. 한여름인데…"),
                ("bear", "성수 쪽이다. 장로님이 계신 곳."),
            },
            ["before:35"] = new[]
            {
                ("bosselder", "인간도… 마족도… 이 숲에 들이지 않겠다. 모두 얼어붙어라."),
                ("king", "그 냉기, 내 조각이다. 돌려받으마."),
            },
            ["after:35"] = new[]
            {
                ("elder", "…내가 숲을 얼리고 있었구나. 미안하다, 아이들아."),
                ("king", "조각이 홀린 거다. 장로 탓만은 아니야."),
                ("elder", "얼음꽃 장로 엘레시아. 마족과 함께 걷는 건 처음이지만… 이 빚은 갚겠다."),
                ("watcher", "서리 조각을 되찾았어요! 마왕 인장이 한 칸 더 열렸어요."),
                ("imp", "인간이랑 마족이랑 엘프가 한 편이라니… 이게 '휴전'인가요?"),
                ("king", "이제 둘. 남은 건 셋이다."),
            },
        };
    }
}
