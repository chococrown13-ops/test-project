// 이야기: 누가 말하는지와 대사, 스테이지를 처음 깨면 합류하는 동료와 돌아오는 조각.
// 말하는 사람 id: king(마왕), watcher(감시자), 그 밖에는 동료/적 id (그림이 같은 id로 있음).
using System.Collections.Generic;

namespace DemonKing.Logic
{
    public static class Story
    {
        public static readonly string[] StartWith = { "guard", "mage" };
        public static readonly Dictionary<int, string> JoinAfter = new() { [0] = "sprite", [1] = "dwarf", [2] = "imp", [5] = "captain" };
        public static readonly Dictionary<int, Shard> ShardAfter = new() { [5] = Shard.Fire };

        public static readonly Dictionary<string, string> Speaker = new()
        {
            ["king"] = "마왕 카르녹스", ["watcher"] = "감시자 피오", ["guard"] = "브로크", ["mage"] = "루미", ["sprite"] = "모아",
            ["dwarf"] = "둠바르", ["imp"] = "핌", ["captain"] = "이그나", ["bosscaptain"] = "이그나",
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
        };
    }
}
