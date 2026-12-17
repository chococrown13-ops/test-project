# CrazyGames 등록 규정 확인 (2026-12-17)

출처: docs.crazygames.com (requirements/intro, technical, gameplay, ads, quality, account-integration, payouts, faq, sdk/intro). 수익 배분 비율은 문서에 없고 개발자 약관 PDF에 있음 (아직 안 읽음).

## 등록 순서
1. 개발자 포털에 빌드, 설명, 조작법, 썸네일, 표지 그림을 올림 → 사람이 직접 QA
2. **Basic Launch**: 일부 사용자에게 7~21일 공개. 광고와 결제는 꺼져 있음. 7일 이상 + 500판 이상이면 끝남 (500판이 안 되면 21일에 끝남)
   - 평균 플레이 시간, 재방문, 게임 시작 전환율, 클릭률을 봄 (기준 수치는 Basic Launch Guide에 있음)
   - 대부분 기준에 못 미치면 탈락 → 새 게임으로 다시 내야 함
3. **Full Launch**: SDK 전체 연동 + 다시 QA → 광고 수익 시작

## 우리 게임과 맞춰 보기
| 규정 | 마왕 지금 상태 | 판정 |
|---|---|---|
| 전체 용량 250MB 이하, 처음 받는 양 50MB 이하 (모바일 홈 노출은 20MB 이하) | 웹 빌드 17MB | 통과 |
| 파일 1,500개 이하, 상대 경로 | 파일 5개 | 통과 |
| Brotli 또는 Gzip 압축 | Gzip | 통과 |
| Chrome, Edge에서 동작 | 확인함 | 통과 |
| **영어 지원 필수** | 2026-12-17 문구표 방식으로 영어 지원 (브라우저 언어 따라감, 설정에서 바꿈) | 통과 (대사 다듬기는 남음) |
| 세로 화면 | 허용. PC에서는 양옆 여백 | 통과 |
| 연령 등급 PEGI 12 이하 | 판타지 전투, 피 표현 없음 | 통과로 보임 |
| 그림, 이름 독창성 (에셋 플립, 클론 금지) | PixelLab으로 직접 만든 그림 | 통과로 보임. AI 그림 규정은 문서에 없음 |
| 광고는 CrazyGames SDK로만 | 광고 없음 | 나중에 SDK로 넣음 |
| 저장은 CrazyGames Data 모듈 권장 | PlayerPrefs 한 키에 JSON (Persist.cs) | 저장 위치만 바꾸면 됨. Full Launch 전에 |
| 게임 안 앱스토어 링크 금지 | 링크 없음 | 통과. 구글 플레이 링크는 넣지 않음 |
| 다른 포털 로고 금지 | 없음 | 통과 |
| Unity 게임은 iOS에서 기본 꺼짐 | Unity | 플레이 수가 쌓이면 켤 수 있음 |

## 광고 규칙 (Full Launch 뒤)
- 종류: 판 사이 광고(midgame), 보상형 광고, 배너
- 판 사이 광고는 3분에 한 번까지 (CrazyGames가 막아 줌)
- 보상형: 실패(adError)에는 보상 없음, 광고 연달아 금지, 죽을 때마다 띄우기 금지, 판 사이 광고와 "보고 이어하기"를 같이 쓰지 않음
- 배너: 평균 5초 이상 머무는 화면만, 한 화면 2개까지, 전투 중에는 금지
- 광고 중에는 게임 멈춤, 소리 끔. 광고 차단 사용자도 플레이할 수 있어야 함

## 돈 받기
- 결제 대행 Tipalti (계좌 이체, PayPal 등). 세금 양식은 Tipalti 안에서 고름
- 최소 €100가 쌓여야 지급. 다음 달 10일쯤 지급 목표 (약관상 NET 60)
- 수익 배분 비율: 약관 PDF 확인 필요

## 다른 곳과 함께 내기
- 구글 플레이, 스팀, 자기 사이트에 함께 내도 됨 (배포 권리만 있으면)
- 다른 웹 게임 포털 버전을 iframe으로 넣는 것은 안 됨

## 해야 할 일 (순서)
1. ~~영어 번역~~ 완료 (문구표 방식). 이야기 대사 다듬기만 남음
2. ~~CrazyGames Unity SDK 넣기~~ 완료 (2026-12-17, `View/Portal.cs`)
3. ~~저장을 Data 모듈로~~ 완료 (키·형식 그대로, CrazyGames에서만 SDK Data). 제출 때 Progress Save에서 'Data Module' 고르기
4. 썸네일, 표지 그림, 설명문 준비
5. Basic Launch 제출 (광고 없이)
6. 통과하면 보상형 광고 연결 → Full Launch

## 올리기용 빌드 (2026-12-17)
- CrazyGames는 압축 풀기 대비(Decompression fallback)를 켠 빌드(.unityweb)를 거부함. 우리 사이트(GitHub Pages)는 압축 정보를 안 보내서 켜 둬야 함 → 빌드를 둘로 나눔
- 업로드 화면은 Gzip도 거부함("Gzip compressed games aren't supported", 문서에는 Gzip도 된다고 적혀 있음) → **Brotli**로 바꿈 (20MB → 15MB)
- `BuildWeb.BuildCrazy` → `unity/DemonKing/Builds/CrazyGames` (.br 파일). `index.html`과 `Build` 폴더를 zip으로 묶어 올림
- 로컬 확인: Content-Encoding을 보내는 작은 서버로 열어 봄 (crazy=1, 휴대폰 화면 흉내) → 대사·지도·편성까지 오류 없음
- 제출 화면: 엔진 Unity 6, 저장 Data Module, 모바일 지원, 방향 PORTRAIT, SDK 소리 끄기는 아직 안 함 (광고 넣을 때 같이)
- 미리보기 새로 고침 초기화: Data Module이 꺼져 있을 때 저장이 사라지던 문제를 고침 (dev-plan 참고). 설정 화면에서 저장 위치가 보임
- 미리보기 초기화 진짜 원인: CrazyGames 주소의 `debug=` → 우리 게임이 시험 모드로 보고 저장을 지움. CrazyGames 주소에서는 `?` 뒤를 무시하게 고침 (dev-plan 참고)
- 제출 화면 Basic Launch requirements: 'First gameplay start'는 미리보기에서 전투에 들어가야(GameplayStart) 자동으로 Yes. 최종 빌드로 다시 해서 Yes 확인. 나머지는 Yes, 약관·개인정보 안내는 N/A (SDK 말고 개인 정보 안 모음)

## 제출 기록
- 2026-12-17 Basic Launch 제출 완료 (Game ID 245846, 분류 Adventure, 상태 Awaiting review). 영상은 집 PC 녹화본(`covers/final/home/`)
- 심사 중에는 새 버전을 올리지 않음 (심사가 다시 시작될 수 있음). 고칠 것은 모아 두었다가 심사 결과를 받은 뒤 한 번에 올림
