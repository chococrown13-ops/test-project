using System;
using System.Collections.Generic;
using System.Linq;
using static NaeDosi.Defs;
using static NaeDosi.WorldOps;

namespace NaeDosi
{
    /// <summary>Goals in five chapters and 도전과제 (port of sim/goals.ts).</summary>
    public static class Goals
    {
        public sealed class Goal { public Func<World, string> text; public Func<World, bool> done; }
        public sealed class Chapter { public string name; public int size; public double reward; }

        static int count(World w, Func<Building, bool> f) { int n = 0; foreach (var b in w.buildings.Values) if (f(b)) n++; return n; }
        static int kinds(World w, params string[] k) => count(w, b => Array.IndexOf(k, b.kind) >= 0);
        static int roads(World w) { int n = 0; for (int i = 0; i < N * N; i++) if (w.road[i] != 0) n++; return n; }
        static bool zoned(World w, int z) { for (int i = 0; i < N * N; i++) if (w.zone[i] == z) return true; return false; }

        public static int surplusRun(World w)
        {
            int n = 0;
            for (int k = w.reports.Count - 1; k >= 0 && Economy.monthIncome(w.reports[k]) - Economy.monthExpense(w.reports[k]) > 0; k--) n++;
            return n;
        }
        static double lastTourism(World w) => w.reports.Count > 0 ? w.reports[w.reports.Count - 1].incV : 0;
        static int metroLines(World w) => w.lines.Count(l => l.kind == "metro");

        public static readonly Chapter[] CHAPTERS =
        {
            new Chapter { name = "마을", size = 8, reward = 5000 },
            new Chapter { name = "읍", size = 8, reward = 15000 },
            new Chapter { name = "시", size = 8, reward = 30000 },
            new Chapter { name = "대도시", size = 8, reward = 60000 },
            new Chapter { name = "광역시", size = 8, reward = 100000 },
        };

        static Goal G(string t, Func<World, bool> d) => new Goal { text = _ => t, done = d };
        static Goal G(Func<World, string> t, Func<World, bool> d) => new Goal { text = t, done = d };

        public static readonly Goal[] GOALS =
        {
            G("서쪽 고속도로 끝에서 이어지는 도로를 깔아 보세요. 도구는 아래 도로에 있어요.", w => roads(w) > 40),
            G("도로 옆에 주거 구역을 칠하세요. 도로에서 3칸까지 칠할 수 있어요.", w => zoned(w, Zone.R)),
            G("발전소를 짓고 도로로 연결하세요. 전기는 도로를 따라 흘러요.", w => w.stats.powerSupply > 0),
            G(w => Tools.hasOpenWater(w) ? "물가에 정수장을 지어 수돗물을 공급하세요. 도로에 붙여야 작동해요." : "이 땅에는 물가가 없어요. 지하수 관정을 지어 수돗물을 공급하세요. 도로에 붙여야 작동해요.", w => w.stats.waterSupply > 0),
            G("상업과 산업 구역을 만들어 일자리를 주세요.", w => zoned(w, Zone.C) && zoned(w, Zone.I)),
            G("인구 300명을 모아 보세요. 위쪽 수요 막대를 참고하세요.", w => w.stats.pop >= 300),
            G("하수처리장을 지어 하수를 처리하세요. 주거지와 떨어뜨리면 좋아요.", w => w.stats.sewageCap > 0),
            G("초등학교를 지어 아이들을 가르치세요. 주변 땅값이 올라요.", w => kinds(w, "school") > 0),
            G("경찰서, 소방서, 보건소를 하나씩 지으세요.", w => new[] { "police", "fire", "clinic" }.All(k => kinds(w, k) > 0)),
            G("인구 1,500명을 달성하세요. 공원도 땅값을 올려 줘요.", w => w.stats.pop >= 1500),
            G("공원을 다섯 곳 만드세요. 공원 둘레는 땅값과 만족도가 올라요.", w => kinds(w, "park") >= 5),
            G("버스 노선을 만들어 차 없이 출근하게 해 주세요.", w => w.lines.Any(l => l.kind == "bus")),
            G("인구 2,500명이 되면 2단계가 열려요. 땅값을 올려 첫 빌라·저층 아파트를 올려 보세요.", w => kinds(w, "r2") > 0),
            G("석 달 연속 흑자를 내 보세요. 예산 창에서 수입과 지출을 볼 수 있어요.", w => surplusRun(w) >= 3),
            G(w => $"주민 행복도를 55% 이상으로 올려 보세요 (지금 {Math.Round(w.stats.happy)}%). 공원, 학교, 행정복지센터가 도움이 돼요.", w => w.stats.pop >= 1000 && w.stats.happy >= 55),
            G("인구 5,000명. 대로와 버스로 교통 체증을 줄이세요.", w => w.stats.pop >= 5000),
            G("지하철 1호선을 개통하세요. 역 주변은 역세권이 돼요.", w => metroLines(w) >= 1),
            G("역세권을 키우세요. 역에서 250m 안에 2,000명이 살고 일자리 800개가 있게 해 보세요.", w => { var s = Transit.stationAreaStats(w); return s.pop >= 2000 && s.jobs >= 800; }),
            G("고가도로, 지하차도, 터널 중 하나로 막힌 길을 뚫어 보세요.", w => w.roadAlt.Any(r => r > 0)),
            G("명소를 하나 지어 보세요. 전통시장, 수변공원, 고궁, 전망타워가 있어요.", w => kinds(w, "market", "riverpark", "palace", "tower") > 0),
            G("공공자전거 대여소를 세 곳 지어 가까운 길은 자전거로 다니게 해 주세요.", w => kinds(w, "bike") >= 3),
            G("고속버스터미널을 지어 다른 도시와 이어 주세요. 대로에 붙여 지어요.", w => kinds(w, "terminal") > 0),
            G(w => $"인구 8,000명이 넘은 도시에서 평균 출퇴근 시간을 45분 아래로 줄여 보세요 (지금 {Math.Round(w.stats.commute)}분). 버스, 지하철, 대로가 도움이 돼요.", w => w.stats.pop >= 8000 && w.stats.commute > 0 && w.stats.commute <= 45),
            G("인구 10,000명이 되면 3단계가 열려요. 땅값 높은 2단계 건물들이 모이면 첫 고층 아파트나 주상복합으로 재건축돼요.", w => kinds(w, "r3") > 0),
            G("첫 오피스 타워를 올리세요. 상업 구역의 땅값이 관건이에요.", w => kinds(w, "c3") > 0),
            G("인구 20,000명. 진짜 도시가 됐어요!", w => w.stats.pop >= 20000),
            G("지하철 2호선을 개통하세요. 두 노선이 만나는 역은 환승역이 돼요.", w => metroLines(w) >= 2),
            G("KTX역을 지으세요. 도시 밖으로 가는 사람이 기차를 타요.", w => kinds(w, "ktx") > 0),
            G("관광 수입을 한 달에 500만 원 넘게 벌어 보세요. 명소, 찜질방, 등산로가 관광객을 불러요.", w => lastTourism(w) >= 500),
            G("축제를 열어 보세요. 4월엔 벚꽃 가로수 길에서 벚꽃축제가, 10월엔 수변공원에서 불꽃축제가 열려요.", w => w.festival != null),
            G("오피스 타워를 다섯 동 올리세요.", w => kinds(w, "c3") >= 5),
            G("고층 아파트·주상복합을 열 동 올리세요.", w => kinds(w, "r3") >= 10),
            G("인구 30,000명을 달성하세요.", w => w.stats.pop >= 30000),
            G(w => $"인구 20,000명이 넘는 도시에서 행복도를 65% 이상으로 지켜 보세요 (지금 {Math.Round(w.stats.happy)}%).", w => w.stats.pop >= 20000 && w.stats.happy >= 65),
            G("버스와 지하철 노선을 합쳐 여덟 개 운행하세요.", w => w.lines.Count >= 8),
            G("여섯 달 연속 흑자를 내 보세요.", w => surplusRun(w) >= 6),
            G("빚 없이 시 금고에 10억 원을 모으세요 (대출이 남아 있으면 안 돼요).", w => w.money >= 100000 && w.loans.Count == 0),
            G(w => $"인구 30,000명이 넘는 도시에서 도로 혼잡도를 15% 아래로 지켜 보세요 (지금 {Math.Round(w.stats.congestion * 100)}%). 현황 창의 교통 지도에서 빨간 길을 줄여요.", w => w.stats.pop >= 30000 && w.stats.congestion <= 0.15),
            G("인구 50,000명. 광역시가 눈앞이에요.", w => w.stats.pop >= 50000),
            G("인구 100,000명. 광역시가 됐어요!", w => w.stats.pop >= 100000),
        };

        // ------------------------------------------------------------ how to do each goal, step by step (same order as GOALS)

        static string N0(double v) => Math.Round(v).ToString("#,0");

        public static string how(int k, World w)
        {
            switch (k)
            {
                case 0: return "① 아래 메뉴에서 [도로] → [일반 도로]를 골라요.\n② 지도 왼쪽(서쪽) 끝, 고속도로가 끝나는 곳에서 시작해 손가락(마우스)으로 끌면 길이 깔려요.\n③ 길이 고속도로와 이어져야 바깥에서 사람과 차가 들어와요. 바둑판처럼 몇 줄 깔아 두면 다음 단계가 쉬워요.";
                case 1: return "① [구역] → [주거]를 골라요.\n② 도로 옆 빈 땅을 끌어서 칠해요. 도로에서 3칸 안쪽만 칠해져요.\n③ 칠한 땅에 전기와 물이 들어오면 집이 하나둘 지어져요. 다음 목표에서 전기와 물을 넣어요.";
                case 2: return "① [전기] → [화력 발전소](전기 많음, 주변 땅값↓) 또는 [태양광 발전소](깨끗하지만 적음)를 골라요.\n② 도로에 맞닿게 지어요. 전기는 도로를 따라 퍼져요.\n③ 화력 발전소는 집과 조금 떨어진 곳이 좋아요. 집에 ⚡ 표시가 사라지면 전기가 들어간 거예요.";
                case 3: return Tools.hasOpenWater(w)
                    ? "① [상하수도] → [정수장]을 골라요.\n② 강·바다·호수 같은 물가에 붙이고, 도로에도 닿게 지어요.\n③ 물은 도로를 따라 공급돼요. 집에 물방울 표시가 사라지면 성공이에요."
                    : "① [상하수도] → [지하수 관정]을 골라요(이 땅엔 물가가 없어요).\n② 도로에 붙여 지으면 물이 도로를 따라 공급돼요.\n③ 관정 하나로 모자라면 여러 개 지어요.";
                case 4: return "① [구역] → [상업]을 주거지 가까이 칠해요. 가게와 일자리가 생겨요.\n② [구역] → [산업]은 공해가 있으니 주거지와 떨어진 곳에 칠해요.\n③ 둘 다 칠하면 완료예요. 위쪽 '주 상 산' 막대가 높은 구역일수록 수요가 많아요.";
                case 5: return "① 위쪽 '주 상 산' 수요 막대를 봐요. 막대가 높은 구역을 더 칠하면 사람이 이사 와요.\n② 집 위에 ⚡(전기)나 물방울(물) 표시가 있으면 그 집은 아직 비어 있어요. 발전소·정수장을 더 지어요.\n③ 위쪽 [2배]·[4배] 버튼으로 시간을 빨리 돌려도 돼요.";
                case 6: return "① [상하수도] → [하수처리장]을 골라요.\n② 도로에 붙여 지어요. 냄새 때문에 주변 땅값이 떨어지니 산업 구역 근처가 좋아요.\n③ 하수를 처리하지 않으면 주민 만족도가 떨어져요.";
                case 7: return "① [공공] → [초등학교]를 골라요.\n② 주거지 한가운데 도로 옆에 지어요. 반경 12칸 안 집들의 교육과 땅값이 올라요.\n③ 땅값이 오르면 나중에 더 큰 건물이 들어서요.";
                case 8: return "① [공공]에서 [경찰서], [소방서], [보건소]를 하나씩 지어요.\n② 각 건물은 둘레 일정 반경을 지켜 줘요. 고르면 지도에 범위가 보이니, 주거지가 범위 안에 들어오게 놓아요.\n③ 소방서가 없으면 불이 났을 때 크게 번져요.";
                case 9: return "① 도로를 더 깔고 주거 구역을 넓혀요.\n② [공원] → [공원](1칸)을 집 사이 빈 땅에 지으면 주변 땅값이 올라 더 좋은 집이 들어와요.\n③ 수요 막대에서 상업·산업이 높아지면 그 구역도 같이 늘려요. 일자리가 있어야 사람이 계속 와요.";
                case 10: return "① [공원] → [공원]을 골라요. 1칸짜리라 집 사이 빈 칸에 쏙 들어가요.\n② 공원 둘레는 땅값과 만족도가 올라요.\n③ 다섯 곳을 지으면 완료예요.";
                case 11: return "① [대중교통]에서 버스(마을버스·지선버스 등)를 골라요.\n② 도로 위를 차례로 눌러 정류장을 찍어요. 주거지에서 상업·산업 지역까지 이어 주세요.\n③ 아래에 나오는 [노선 완성]을 누르거나 첫 정류장을 다시 누르면 개통해요.";
                case 12: return "① 인구가 2,500명이 되면 2단계 건물(빌라·저층 아파트)이 허용돼요.\n② 그다음엔 땅값이 높은 곳에서 집이 빌라로 바뀌어요. 학교·공원·명소 근처가 땅값이 높아요.\n③ [현황] 창의 땅값 지도에서 어디가 높은지 볼 수 있어요.";
                case 13: return "① [예산] 창에서 한 달 수입과 지출을 확인해요.\n② 세금을 1~2%씩만 올려 보거나, 쓰지 않는 시설을 줄여요. 세금이 너무 높으면 사람들이 떠나요.\n③ 대출 이자도 지출이에요. 여유가 생기면 갚아요.";
                case 14: return "① 행복도는 공원·학교·치안·보건, 일자리, 출퇴근 시간으로 정해져요.\n② 공공 시설 범위가 닿지 않는 동네를 채우고, [공공] → [행정복지센터]도 지어 보세요.\n③ 인구 1,000명이 넘은 상태에서 55%를 넘기면 완료예요.";
                case 15: return "① 길이 막히면 도시가 잘 크지 않아요. 차가 많이 다니는 길은 [도로] → [대로로 넓히기]로 넓혀요.\n② 버스 노선을 늘려 차를 줄여요.\n③ [현황] 창의 교통 지도에서 빨간 길이 막히는 곳이에요.";
                case 16: return "① [대중교통] → [지하철 노선]을 골라요.\n② 역을 놓을 칸을 차례로 눌러요. 사람이 많은 주거지와 상업 지역을 이어요.\n③ [노선 완성]을 누르면 개통해요. 역 둘레 250m는 역세권이 돼요.";
                case 17: return "① 지하철역 둘레 250m(약 12칸) 안에 주거와 상업 구역을 촘촘히 칠해요.\n② 역 근처 땅값이 올라 큰 건물이 들어서면 금방 채워져요.\n③ 역을 더 놓아도 돼요.";
                case 18: return "① [도로]에서 [고가도로], [지하차도], [터널] 중 하나를 골라요.\n② 고가도로·지하차도는 교차로 위아래로 지나가 막힘을 줄이고, 터널은 산을 뚫어요.\n③ 아무거나 하나 지으면 완료예요.";
                case 19: return "① [명소]에서 하나를 골라 지어요: 전통시장(상권), 고궁(넓은 땅값 상승), 전망타워(산 위에만), 등산로 입구, 찜질방.\n② [공원] → [수변공원](물가에만)도 명소예요.\n③ 명소는 관광객을 불러 수입이 생겨요.";
                case 20: return "① [대중교통] → [공공자전거 대여소]를 골라요.\n② 대여소끼리 5칸 안에 있으면 그 사이는 자전거로 다녀요. 주거지와 상가 사이에 놓아요.\n③ 세 곳을 지으면 완료예요.";
                case 21: return "① [대중교통] → [고속버스터미널]을 골라요.\n② 4차선 대로에 붙여야 지을 수 있어요. 대로가 없으면 [도로] → [4차선 대로] 또는 [대로로 넓히기]부터 해요.\n③ 도시 밖으로 가는 사람 일부가 고속버스를 타고, 주변이 상권이 돼요.";
                case 22: return "① [현황] 창에서 평균 출퇴근 시간을 볼 수 있어요.\n② 일자리(상업·산업)를 주거지 가까이 두고, 버스·지하철 노선을 늘리고, 막히는 길을 넓혀요.\n③ 인구 8,000명 이상에서 45분 이하가 되면 완료예요.";
                case 23: return "① 인구 10,000명이 되면 3단계가 열려요.\n② 땅값이 높은 곳의 2단계 건물이 모이면 고층 아파트·주상복합으로 재건축돼요.\n③ 역세권, 공원·학교·명소 근처 땅값을 올려 주세요.";
                case 24: return "① 상업 구역의 땅값이 아주 높아야 오피스 타워가 올라가요.\n② 지하철역 근처나 대로변에 상업 구역을 넓히고, 주변에 공원·명소를 지어요.\n③ 3단계가 열린 뒤(인구 10,000명)부터 지어져요.";
                case 25: return "① 주거·상업·산업을 고르게 늘려요. 수요 막대를 참고해요.\n② 땅값을 올려 더 큰 건물이 들어서게 하면 같은 땅에 더 많이 살아요.\n③ 교통이 막히지 않게 대로와 지하철을 함께 늘려요.";
                case 26: return "① [대중교통] → [지하철 노선]으로 두 번째 노선을 만들어요.\n② 1호선 역 하나를 함께 지나게 하면 환승역이 돼요.\n③ 환승역 주변은 땅값이 크게 올라요.";
                case 27: return "① [대중교통] → [KTX역]을 골라요. 도시에 하나만 지을 수 있어요.\n② 넓은 땅이 필요하니 도로 옆 빈 곳을 찾아요.\n③ 도시 밖으로 가는 사람이 기차를 타고, 넓은 범위가 상권이 돼요.";
                case 28: return "① 관광 수입은 [예산] 창에서 볼 수 있어요.\n② [명소]의 전통시장·고궁·전망타워·등산로 입구·찜질방이 관광객을 불러요. 여러 곳을 지어요.\n③ 축제가 열리면 관광객이 더 많이 와요.";
                case 29: return "① 벚꽃축제: [도로] → [가로수]를 도로에 심어요. 벚나무 가로수가 20칸이 넘으면 4월에 열려요.\n② 불꽃축제: 물가에 [공원] → [수변공원]이 있으면 10월에 열려요.\n③ 시간을 빨리 돌려 그 달이 오기를 기다려요.";
                case 30: return "① 오피스 타워는 땅값이 아주 높은 상업 구역에 지어져요.\n② 역세권과 대로변 상업 구역을 넓게 칠하고, 주변 땅값을 올려요.\n③ 다섯 동이 되면 완료예요.";
                case 31: return "① 땅값 높은 주거·상업 구역의 2단계 건물이 고층 아파트·주상복합으로 재건축돼요.\n② 역세권 주거 구역을 넓히고 공원·학교를 가까이 지어요.\n③ 열 동이 되면 완료예요.";
                case 32: case 38: case 39: return "① 수요 막대를 보며 주거·상업·산업을 고르게 늘려요.\n② 땅값을 올려 고층 건물이 들어서게 해요.\n③ 교통(대로·지하철·버스)과 공공 시설이 도시 크기를 따라가게 해요.";
                case 33: return "① 공원·학교·치안·보건 시설이 모든 동네에 닿게 해요.\n② 출퇴근 시간을 줄이고 일자리를 충분히 만들어요.\n③ 공해(화력 발전소·산업)는 주거지와 떨어뜨려요.";
                case 34: return "① [대중교통]에서 버스와 지하철 노선을 더 만들어요.\n② 노선마다 다른 동네를 이어 주면 더 많이 타요.\n③ 버스와 지하철을 합쳐 여덟 개면 완료예요.";
                case 35: return "① [예산] 창에서 매달 흑자인지 확인해요.\n② 세금을 적당히 유지하고, 필요 없는 지출을 줄여요.\n③ 여섯 달 연속 흑자면 완료예요.";
                case 36: return "① 대출이 있다면 [예산] 창에서 먼저 갚아요.\n② 흑자를 유지하며 시 금고에 10억 원(100,000만 원)을 모아요.\n③ 큰 공사는 잠시 미뤄 두면 빨리 모여요.";
                case 37: return "① [현황] 창의 교통 지도에서 빨간(막히는) 길을 찾아요.\n② 그 길을 대로로 넓히거나, 우회로·고가도로를 만들어요.\n③ 지하철·버스를 늘려 차 자체를 줄여요.";
            }
            return "";
        }

        /// <summary>How far along the current goal is, in numbers, or null when it is a yes/no goal.</summary>
        public static string progress(int k, World w)
        {
            string of(double have, double need, string unit) => $"지금 {N0(Math.Min(have, need))}{unit} / {N0(need)}{unit}";
            switch (k)
            {
                case 0: return of(roads(w), 41, "칸");
                case 5: return of(w.stats.pop, 300, "명");
                case 8: { int n = new[] { "police", "fire", "clinic" }.Count(x => kinds(w, x) > 0); return $"지금 {n} / 3곳 ({string.Join(", ", new[] { ("police", "경찰서"), ("fire", "소방서"), ("clinic", "보건소") }.Select(t => t.Item2 + (kinds(w, t.Item1) > 0 ? " ✓" : " ✗")))})"; }
                case 9: return of(w.stats.pop, 1500, "명");
                case 10: return of(kinds(w, "park"), 5, "곳");
                case 12: return w.stats.pop < 2500 ? of(w.stats.pop, 2500, "명") + " (2단계까지)" : "2단계가 열렸어요. 땅값 높은 곳에 빌라가 올라오길 기다려요.";
                case 13: return of(surplusRun(w), 3, "달 연속");
                case 14: return $"지금 행복 {N0(w.stats.happy)}% / 55%" + (w.stats.pop < 1000 ? $" (인구 {N0(w.stats.pop)} / 1,000명 필요)" : "");
                case 15: return of(w.stats.pop, 5000, "명");
                case 17: { var st = Transit.stationAreaStats(w); return $"역세권 인구 {N0(Math.Min(st.pop, 2000))} / 2,000명 · 일자리 {N0(Math.Min(st.jobs, 800))} / 800개"; }
                case 20: return of(kinds(w, "bike"), 3, "곳");
                case 22: return $"지금 출퇴근 {N0(w.stats.commute)}분 / 45분 이하" + (w.stats.pop < 8000 ? $" (인구 {N0(w.stats.pop)} / 8,000명 필요)" : "");
                case 23: return w.stats.pop < 10000 ? of(w.stats.pop, 10000, "명") + " (3단계까지)" : "3단계가 열렸어요. 재건축을 기다려요.";
                case 25: return of(w.stats.pop, 20000, "명");
                case 26: return of(metroLines(w), 2, "개 노선");
                case 28: return of(lastTourism(w), 500, "만 원");
                case 30: return of(kinds(w, "c3"), 5, "동");
                case 31: return of(kinds(w, "r3"), 10, "동");
                case 32: return of(w.stats.pop, 30000, "명");
                case 33: return $"지금 행복 {N0(w.stats.happy)}% / 65%" + (w.stats.pop < 20000 ? $" (인구 {N0(w.stats.pop)} / 20,000명 필요)" : "");
                case 34: return of(w.lines.Count, 8, "개 노선");
                case 35: return of(surplusRun(w), 6, "달 연속");
                case 36: return of(w.money, 100000, "만 원") + (w.loans.Count > 0 ? $" · 대출 {w.loans.Count}건 남음" : "");
                case 37: return $"지금 혼잡도 {N0(w.stats.congestion * 100)}% / 15% 이하" + (w.stats.pop < 30000 ? $" (인구 {N0(w.stats.pop)} / 30,000명 필요)" : "");
                case 38: return of(w.stats.pop, 50000, "명");
                case 39: return of(w.stats.pop, 100000, "명");
            }
            return null;
        }

        public sealed class Progress { public int index, chapter, inChapter; public Goal goal; public bool done; }

        public static Progress advanceGoals(World w)
        {
            bool first = !w.hasGoal;
            int k = w.hasGoal ? w.goal : 0;
            while (k < GOALS.Length && GOALS[k].done(w))
            {
                k++;
                int end = 0;
                for (int i = 0; i < CHAPTERS.Length; i++)
                {
                    var c = CHAPTERS[i];
                    end += c.size;
                    int paid = w.hasChapterPaid ? w.chapterPaid : 0;
                    if (k == end && paid <= i)
                    {
                        w.chapterPaid = i + 1; w.hasChapterPaid = true;
                        if (first) continue;
                        w.money += c.reward;
                        notify(w, $"{i + 1}장 「{c.name}」을 마쳤어요! 국비 지원 {Won(c.reward)}만 원{(i + 1 < CHAPTERS.Length ? $". 이제 {i + 2}장 「{CHAPTERS[i + 1].name}」이에요." : ".")}", "good");
                    }
                }
            }
            w.goal = k; w.hasGoal = true;
            int chapter = 0, start = 0;
            while (chapter < CHAPTERS.Length - 1 && k >= start + CHAPTERS[chapter].size) { start += CHAPTERS[chapter].size; chapter++; }
            return new Progress { index = k, chapter = chapter, inChapter = Math.Min(k - start, CHAPTERS[chapter].size - 1), goal = k < GOALS.Length ? GOALS[k] : null, done = k >= GOALS.Length };
        }

        public sealed class Achievement { public string id, name, text; public Func<World, bool> done; }
        static Achievement A(string id, string name, string text, Func<World, bool> done) => new Achievement { id = id, name = name, text = text, done = done };

        public static readonly Achievement[] ACHIEVEMENTS =
        {
            A("black1", "알뜰 살림", "열두 달 연속 흑자", w => surplusRun(w) >= 12),
            A("black3", "적자 없는 3년", "서른여섯 달 연속 흑자", w => surplusRun(w) >= 36),
            A("parks", "공원 도시", "공원 30곳", w => kinds(w, "park") >= 30),
            A("green", "맑은 하늘", "화력 발전소 없이 전력 1,000 넘게", w => kinds(w, "coal") == 0 && w.stats.powerSupply >= 1000),
            A("buses", "버스 천국", "버스 노선 다섯 개", w => w.lines.Count(l => l.kind == "bus") >= 5),
            A("bikes", "두 바퀴 도시", "공공자전거로 한 달 500번 이동", w => w.bikeLast >= 500),
            A("station", "역세권 명당", "역 둘레 250m에 5,000명", w => Transit.stationAreaStats(w).pop >= 5000),
            A("towers", "마천루", "오피스 타워 열 동", w => kinds(w, "c3") >= 10),
            A("apts", "아파트 숲", "고층 아파트·주상복합 서른 동", w => kinds(w, "r3") >= 30),
            A("sights", "명소 수집가", "전통시장, 수변공원, 고궁, 전망타워를 모두", w => new[] { "market", "riverpark", "palace", "tower" }.All(k => kinds(w, k) > 0)),
            A("happy", "살기 좋은 도시", "인구 5,000명 넘는 도시에서 행복도 80%", w => w.stats.pop >= 5000 && w.stats.happy >= 80),
            A("flow", "뻥 뚫린 길", "인구 20,000명 넘는 도시에서 도로 혼잡도 8% 아래", w => w.stats.pop >= 20000 && w.stats.congestion < 0.08),
            A("tourism", "관광 도시", "관광 수입 한 달 2,000만 원", w => lastTourism(w) >= 2000),
            A("debtfree", "빚 갚은 시장", "대출을 받았다가 모두 갚기", w => w.everLoan && w.loans.Count == 0),
        };

        public static void checkAchievements(World w)
        {
            var got = new List<string>(w.achieved ?? new List<string>());
            foreach (var a in ACHIEVEMENTS)
            {
                if (got.Contains(a.id) || !a.done(w)) continue;
                got.Add(a.id);
                notify(w, $"🏅 도전과제 달성: {a.name} ({a.text})", "good");
            }
            w.achieved = got;
        }
    }

    /// <summary>Why a zone is not growing, in words a player can act on (port of sim/diagnose.ts).</summary>
    public static class Diagnose
    {
        static string ZN(int z) => z == Zone.R ? "주거" : z == Zone.C ? "상업" : "산업";
        static string num(double n) => Won(n);

        public static bool reachesEdge(World w, int i)
        {
            var net = Network.network(w);
            int a = Network.findAccess(w, i % N, i / N, 1, 1);
            return a >= 0 && net.outside.Contains(net.comp[a]);
        }

        public sealed class Lot { public int n, at = -1, cut, cutAt = -1; }

        public static Dictionary<int, Lot> freeLots(World w)
        {
            var o = new Dictionary<int, Lot> { [Zone.R] = new Lot(), [Zone.C] = new Lot(), [Zone.I] = new Lot() };
            for (int i = 0; i < N * N; i++)
            {
                int z = w.zone[i];
                if (z == 0 || w.road[i] != 0 || w.bld[i] >= 0 || Pockets.isPocket(w, i) || !Pockets.onRoad(w, i)) continue;
                var l = o[z];
                if (!reachesEdge(w, i)) { l.cut++; if (l.cutAt < 0) l.cutAt = i; continue; }
                l.n++;
                if (l.at < 0) l.at = i;
            }
            return o;
        }

        public static string lotBlock(World w, int i)
        {
            if (!Pockets.onRoad(w, i)) return null;
            if (!reachesEdge(w, i)) return "이 땅 앞 도로가 맵 가장자리 도로와 이어져 있지 않아요. 새로 오는 사람과 회사는 바깥에서 들어오니, 도로를 이어 주세요.";
            return null;
        }

        public static string growthBlock(World w, int zone, Dictionary<int, Lot> lots = null)
        {
            var s = w.stats; double d = w.Demand(zone);
            if (s.powerSupply == 0 || s.powerUse >= s.powerSupply * 0.98) return "전기가 모자라서 새 건물이 들어오지 못해요. 발전소를 더 지으세요.";
            if (s.waterSupply == 0 || s.waterUse >= s.waterSupply * 0.98) return "수돗물이 모자라서 새 건물이 들어오지 못해요. 정수장이나 지하수 관정을 더 지으세요.";
            if (d > 0) return (lots ?? freeLots(w))[zone].n != 0 ? null : $"{ZN(zone)} 수요는 있는데 도로 옆에 비어 있는 {ZN(zone)} 구역이 없어요. 도로 옆에 {ZN(zone)} 구역을 더 칠하세요.";
            double tax = w.Tax(zone);
            if (zone == Zone.R)
            {
                if (s.jobs < s.workers * 0.95) return $"일자리가 모자라서 사람들이 이사 오지 않아요. 일할 사람 {num(s.workers)}명에 일자리는 {num(s.jobs)}개예요. 상업이나 산업 구역을 더 칠하세요.";
                if (tax > 12) return $"주거 세율({tax}%)이 높아서 사람들이 오지 않아요. 예산 창에서 낮춰 보세요.";
                return $"살기 불편해서 사람들이 오지 않아요 (만족도 {Math.Round(s.happy)}%). 학교, 공원, 경찰서, 대중교통을 챙겨 보세요.";
            }
            if (tax > 12) return $"{ZN(zone)} 세율({tax}%)이 높아서 들어오려는 곳이 없어요. 예산 창에서 낮춰 보세요.";
            if (zone == Zone.C) return "가게를 찾을 주민이 모자라요. 주거 구역을 늘리면 상가도 따라와요.";
            return "공장에서 일할 사람이 모자라요. 주거 구역을 늘리면 공장도 따라와요.";
        }

        public static List<(string text, int at)> stalledZones(World w)
        {
            var lots = freeLots(w); var o = new List<(string, int)>();
            foreach (int z in new[] { Zone.R, Zone.C, Zone.I })
            {
                var why = growthBlock(w, z, lots);
                if (why == null) continue;
                bool waiting = lots[z].n >= 12 || (w.Demand(z) > 30 && lots[z].n == 0);
                if (!waiting || why.StartsWith("전기") || why.StartsWith("수돗물")) continue;
                o.Add(($"{ZN(z)} 구역이 자라지 않아요. {why}", lots[z].at));
            }
            int cut = lots[Zone.R].cut + lots[Zone.C].cut + lots[Zone.I].cut;
            if (cut >= 8)
            {
                int z = new[] { Zone.R, Zone.C, Zone.I }.First(k => lots[k].cut > 0);
                o.Add(($"구역 {cut}칸이 맵 가장자리와 이어지지 않은 도로에 붙어 있어서 건물이 들어오지 않아요. 도로를 바깥과 이어 주세요.", lots[z].cutAt));
            }
            return o;
        }
    }
}
