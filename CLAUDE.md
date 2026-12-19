# CLAUDE.md

이 저장소에서 일할 때 매번 지키는 규칙과 자주 쓰는 명령. 사용자가 대화에서 다르게 말하면 그 말이 우선.

## 대화 규칙
- 답은 항상 **한국어**. 끝에 `## 결과 요약`을 붙임
- 큰 구조 변경(전투 규칙, 저장 형식, 경제)은 먼저 의견과 추천안을 보여 주고 진행. 숫자 조정이나 작은 고침은 알아서
- 이름·디자인 후보를 정할 때는 먼저 후보를 보여 줌
- 참고 자료(다른 게임 화면 등)는 "그대로 베끼기"가 아니라 "참고"

## Git·머지
- **게임마다 브랜치 하나** (모두 `main`에서 갈라짐). 그 게임 일은 그 브랜치에만 커밋하고 푸시
  | 브랜치 | 게임·폴더 |
  |---|---|
  | `claude/city` | 내 도시 (`unity/NaeDosi`, `public/games/city`, `docs/city`) |
  | `claude/demonking` | 마왕 (`unity/DemonKing`, `public/games/demonking`, `docs/demon-king`, `art/demon-king`) |
  | `claude/maze` | 미로 (`unity/Maze`) |
  | `claude/handcity` | 내 손안의 도시 (`unity/HandCity`, `public/games/handcity`, `docs/handcity`) |
  | `claude/sns` | 홍보 영상·SNS (`video/`, `sns/`) |
  | `claude/etc` | 기타: 셋모아 쑥쑥 (`unity/SetmoaSsuksuk`) 등 어느 게임에도 안 속하는 일 |
  - 여러 게임이 같이 쓰는 파일(CLAUDE.md, `.github/`, 사이트 `src/`)은 지금 일하는 게임 브랜치에 넣고, 그 게임 머지 때 함께 들어감
  - 마왕 홍보 영상·카드뉴스처럼 게임에 딸린 홍보물도 `claude/sns`에 둠. 어디에도 안 맞으면 `claude/etc`
  - 옛 브랜치 `claude/football-manager-pc-game-vwe76u`에는 더 커밋하지 않음
- 강제 푸시와 히스토리 다시 쓰기는 하지 않음
- **main 머지는 사용자가 "머지해줘"라고 할 때만, 그 게임 브랜치만.** ("도시 머지해줘" → `claude/city`, "SNS 머지해줘" → `claude/sns`. 게임 이름이 없으면 지금 일하던 브랜치, 헷갈리면 물어봄) 방법(`gh` 포슬린은 안 됨, `gh api` REST만):
  1. PR 본문을 파일로 쓰고 (끝에 Claude Code 생성 표시와 세션 링크)
  2. `gh api repos/chococrown13-ops/test-project/pulls -f title=... -f head=<게임 브랜치> -f base=main -F body=@<파일> --jq .number`
  3. `gh api -X PUT repos/chococrown13-ops/test-project/pulls/<번호>/merge -f merge_method=merge`
  4. `git fetch origin main && git merge --ff-only origin/main && git push` (그 게임 브랜치를 main과 맞춤)
- 다른 게임 브랜치는 머지 후 바로 맞추지 않아도 됨. 다음에 그 브랜치에서 일을 시작할 때 `git merge origin/main`으로 받음 (충돌은 merge 커밋으로 풂)
- 커밋 메시지와 PR에 모델 이름을 넣지 않음
- `main`에 푸시되면 `.github/workflows/deploy.yml`이 GitHub Pages로 배포 (`public/`이 그대로 사이트에 들어감)

## 보안
- **안드로이드 서명 키 비밀번호는 절대 커밋하지 않음.** 환경 변수 `NAEDOSI_KEYSTORE`, `NAEDOSI_KEYSTORE_PASS`로만 씀
- API 키, 업로드 권한(grant), 서명된 URL은 로그·파일·커밋에 남기지 않음
- 거부된 명령(예: 내려받은 스킬 스크립트 실행)은 우회하지 않음

## 작업 순서
- **APK 빌드는 맨 마지막 단계.** 다른 일이 남아 있으면 먼저 하지 않음

## 일하는 방식 (검증 루프)
- 큰 일은 통째로 맡아 끝까지: 바꾸고 → 직접 돌려 보고(시험·봇·스크린샷) → 증거와 함께 보고. 사람에게 확인을 미루지 않음
- 성능·밸런스는 숫자로: 바꾸기 전후를 같은 방법으로 재서 표로 보여 줌 (마왕은 봇 승률, 도시는 `?prof`·`CityProfile.Run`)
- 판정 기준(봇 승률 범위, `SelfTest` 검사)은 통과시키려고 고치지 않음. 기준을 바꿔야 하면 먼저 이유를 말함
- 꼼수 막기: "아무 성장 없이 자동만 눌러도 이김" 같은 빈틈이 없는지 함께 봄
- 리뷰·버그 찾기는 대화 맥락이 없는 새 서브에이전트에게 맡기고, 재현되는 것만 받음. 찾은 버그마다 시험을 하나 더함
- 같은 문제를 두 번 고치면 그 문제를 잡는 시험이나 검사를 추가함
- 취향(색·투명도·카메라·배치)은 말로 정하지 않고 시안·슬라이더 페이지를 만들어 보여 줌
- 클라우드에는 GPU가 없음: 프레임 속도·부드러움은 여기서 판단하지 않고, 사용자 기기(`?prof`)나 로컬에서 확인
- 긴 작업은 목표·결정 이유·실패한 시도·다음 할 일을 `docs/` 진행 기록에 남김 (대화가 요약되면 이유가 사라짐)

## 바꾸면 안 되는 이름 (옛 저장이 사라짐)
- 손안의 도시 `handcity.save.v1`
- 마왕 `demonking.save.v1`, 도시 `city.save.v1`·`city.slots`·`city.koreaDraw.v2`·`city.*` 설정, 미로 `maze_save_v1`
- 형식을 바꿀 때는 키를 그대로 두고 옛 데이터를 읽어 옮기는 코드를 둠

## 저장소 구성
| 위치 | 내용 |
|---|---|
| `src/`, `games/` | 웹 게임들 (React + TypeScript + Vite). `npm run dev`, `npm run build` |
| `unity/DemonKing/` | **대타 용사는 마왕** (주력, Unity 6000.6.11f1, 세로 1080×1920 uGUI를 코드로 만듦) |
| `unity/NaeDosi/` | 내 도시 더 크게 (도시 건설, 웹·안드로이드·윈도우 빌드) |
| `unity/HandCity/` | 내 손안의 도시 (칸 없이 짓는 PC 도시, 웹·윈도우 빌드). 기획·진행 기록 `docs/handcity/plan.md` |
| `unity/SetmoaSsuksuk/` | 셋모아 쑥쑥 |
| `public/games/demonking/` | 마왕 웹 빌드 결과 (커밋함, 사이트에 그대로 나감) |
| `docs/demon-king/` | 기획(`game-design.md`), 이야기(`story.md`), 진행 기록(`dev-plan.md`) |
| `art/demon-king/` | 픽셀 그림 생성 코드(`units/units.py`), 효과음 합성(`sfx/sfx.py`) |
| `video/trailer/` | Remotion 홍보 영상 (`npm run render:dk`) |
| `sns/demonking-promo/` | 카드뉴스 HTML과 이미지 |

## 내 손안의 도시: 명령
프로젝트: `unity/HandCity` (같은 Unity 실행 파일)
```bash
$U -batchmode -nographics -projectPath . -executeMethod HandCity.EditorTools.SelfTest.Run -logFile st.log        # 모양·겹침·저장 시험 → HCTEST PASS
$U -batchmode -nographics -projectPath . -executeMethod HandCity.EditorTools.BuildWeb.Build -logFile bw.log       # 웹 빌드 → public/games/handcity
$U -batchmode -nographics -projectPath . -executeMethod HandCity.EditorTools.BuildWeb.BuildWindows -logFile bwin.log   # Builds/Windows (커밋 안 함)
```
- 화면 확인: 뷰포트 1600×900, 주소 `?demo`(작은 마을)·`&shot=1~4`(카메라)·`&sketch`(스케치 상자)·`?fresh`(새 땅). 마우스로 직접 긋는 시험은 Playwright `mouse.down/move/up`
- 디스크가 차면 다른 Unity 프로젝트의 `Library/Bee`(빌드 중간 파일)를 지움

## 대타 용사는 마왕: 명령
Unity 실행 파일: `/root/Unity/Hub/Editor/6000.6.11f1/Editor/Unity`, 프로젝트: `unity/DemonKing`
```bash
U=/root/Unity/Hub/Editor/6000.6.11f1/Editor/Unity
$U -batchmode -nographics -projectPath . -executeMethod DemonKing.EditorTools.SelfTest.Run   -logFile st.log   # 규칙 시험 + 봇
$U -batchmode -nographics -projectPath . -executeMethod DemonKing.EditorTools.SelfTest.Sweep -logFile sw.log   # 동료 비교 봇
$U -batchmode -nographics -projectPath . -executeMethod DemonKing.EditorTools.SelfTest.Probe -logFile pr.log   # 한 판 칸·체력 기록
$U -batchmode -nographics -projectPath . -executeMethod DemonKing.EditorTools.BuildWeb.Build -logFile bw.log   # 웹 빌드 → public/games/demonking
$U -batchmode -nographics -projectPath . -executeMethod DemonKing.EditorTools.BuildWeb.BuildCrazy -logFile bc.log   # CrazyGames 올리기용 → Builds/CrazyGames (Brotli, 압축 풀기 대비 끔, 커밋 안 함)
```
- 로그에서 `SELFTEST PASS`, `BOT ...`, `BUILD Succeeded`를 확인
- 화면 확인: `public/`에서 `python3 -m http.server 4190`을 띄우고 Playwright로 `?debug=...` 주소 스크린샷 (뷰포트 432×768, 화면 좌표 = 페이지 좌표 ÷ 2.5)
  - 주소 예: `debug=tut`, `map`, `map4`~`map9`, `scene0`~`scene10`, `frost`, `gear`, `bag`, `library`, `mates`, `codex`, `settings`, `cave`, `castle`, `joinfull`, `evolve`, `cutin`, 녹화용 `&promo`
- 영어: 화면에 그릴 때 `L.T`가 `Assets/Resources/Lang/en.txt`(한국어<TAB>영어)로 바꿈. 문구를 바꾸면 `python3 Lang/extract.py`로 표 갱신 후 빈 영어 칸 채우기. 화면 확인은 주소에 `&lang=en` (못 바꾼 문구는 콘솔에 `LANGMISS|`)
- CrazyGames SDK: `View/Portal.cs`. CrazyGames 주소에서만 켜짐. 로컬 시험은 주소에 `crazy=1` (저장은 localStorage `SDK_DATA_local`). SDK를 다시 넣으면 `CrazySDK/Resources/CrazyGamesSettings`의 허용 주소(`chococrown13-ops.github.io`, `test-project-games.pages.dev`)를 다시 넣어야 우리 사이트가 안 멈춤 (`SelfTest.Sites`가 검사)
- 그림: `art/demon-king/units/units.py <출력 폴더>` (PIL 필요, `.claude/skills/sprite-gen/.venv/bin/python`) → `Assets/Resources/Art/units/`에 복사

## 대타 용사는 마왕: "끝났다"의 기준
1. `SelfTest.Run`이 `SELFTEST PASS`
2. 봇 승률이 기준 안 (스펙을 올린 봇 `auto+`·`hand+`: 다시 깨기 경험치 + 장비): 장 보스 자동 60~90%, 직접 80~95%, 일반 스테이지 90% 이상. 스펙을 안 올린 봇(`auto`·`hand`: 이야기대로만, 장비 없음)은 3장부터 낮게 (크게 벗어나면 조정하고 다시 돌림). 빠른 시험: `SelfTest.Wall` (`WALL_HP`, `WALL_ATK`, `STAGES`, `SEEDS`)
3. 바꾼 화면을 웹 빌드에서 스크린샷으로 직접 확인
4. `docs/demon-king/dev-plan.md`에 무엇을 왜 바꿨는지 기록
5. 커밋하고 `claude/demonking`에 푸시

## 대타 용사는 마왕: 지켜 온 결정
- 분위기: **전투는 밝은 숲 던전**(장마다 테마가 다름), **메뉴는 평화로운 왕국**, 지도는 왕국 지도
- 판 위 전투: 5열 × 6줄 판, 편성은 우리 편 3줄 × 5칸. 싸울 때는 칸 없이 자유 이동(2026-12-17 채택, 주소 `grid`·봇 `GRID=1`이면 예전 칸 규칙). 사거리(근접 1, 궁수 4, 다른 원거리 3)까지 걸어가 싸움
- 난이도: 동굴이 열리는 2장부터 이야기대로만 깨면 어렵고, 동굴·다시 깨기로 키워야 깸 (`Battle.FreeChHp`·`FreeChAtk`·`FreeBossHp` 장별 배율)
- 궁극기는 블록으로 하나만: 배운 액티브 중 고르고, 고유 궁극기는 **전용 무기를 만들면** 열림. 패시브는 항상 켜짐
- 기술 칸 4개: Lv 1에 기본 액티브와 패시브, Lv 10·20·30에 하나씩. 버린 기술은 동료 상세에서 골드로 다시 배움
- 전용 장비는 3장부터, 동료별 장비 조각으로 만듦 (무기 40, 장신구 60)
- 장 길이: 1장 6(튜토리얼), 2·3장 15, 4장부터 20. 1부는 9장(156스테이지)에서 끝남 (공허 조각, 동료 블레이아)
- 소환진 전용 동료: 실비엔, 가르, 리라, 부우, 미야 (이야기로는 합류하지 않음)
- 웹 빌드 파일 이름은 해시 (`nameFilesAsHashes`): 브라우저에 남은 옛 데이터와 섞이지 않게
- 메뉴: 아래 탭 지도, 동료, 여관(마왕성), 동굴, 가방. 동료 한 명의 기술·별·진화·장비는 동료 상세 한곳에서, 상세 밖에서는 이름·그림·레벨·별만. 동료 탭에 도감. '처음부터'는 지도 위 설정 화면에서 (확인 창)
- 저장 형식을 바꾸면 옛 저장을 여는 시험(`SelfTest.OldSave`)도 함께 고침
- 그림: 캐릭터·UI·지도는 PixelLab (`art/demon-king/pixellab/`: `roster.py` 캐릭터, `ui.py` UI·지도). 캐릭터는 3/4 각도로 두 눈이 보이게, 점 눈 금지. UI는 하늘색·금 조각(Art/ui, 진한 색은 피함), 지도 바탕은 장마다 그림(Art/map)
- 문구: 가운데점(·)으로 이어 붙인 짧은 꼬리표, 붙인 화살표, 과한 말은 피함 (Hallmark 원칙)
