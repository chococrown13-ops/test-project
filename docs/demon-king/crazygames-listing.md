# CrazyGames 등록 자료 (2026-12-17)

## 표지 규격 (docs.crazygames.com/requirements/game-covers)
- 3장: 가로 1920×1080, 세로 800×1200, 정사각 800×800. 세 장의 느낌을 맞춤
- 글자는 게임 제목만 (New, Play 같은 말 금지). 테두리, 아이콘, 스토어 로고 금지. 흐리거나 깨진 그림 금지
- 미리보기 영상(선택): 15~20초, 50MB 이하, 가로 1080p 16:9와 세로 2:3, 소리 없음, 첫 장면은 표지
- 만드는 곳: `art/demon-king/covers/covers.html` → `render.cjs`. 시안은 `candidates/`
- **정한 표지: C 왕의 방** (성 안 빛 아래 마왕과 동료들, 제목 Titan One 글꼴). 올릴 파일: `art/demon-king/covers/final/` 세 장

## 설명문 (영어)
The hero vanished the night after the victory festival. The goddess needs a replacement, and the only one still bound by her contract is the Demon King the hero just defeated, now shrunk to the size of a child.

Pick five companions, place them on the board and let them fight on their own. Faces of your companions drop into the block bar: tap them to fire ultimates, and wait for two or three of the same face to link for a stronger version. Level up, learn new skills, craft signature gear and train in the caves until you can beat each chapter's boss.

- 9 chapters, 156 stages
- 50 companions to meet, each with their own skills, stars and evolutions
- Auto battles with tap-to-cast ultimate blocks
- Progress saves automatically

## 조작법 (영어)
- Mouse or touch only
- Tap a companion block to use their ultimate. Linked blocks of the same companion fire together
- Drag companions on the board to change their positions before a battle
- Tap the Demon King's portrait when it is full for the King's Strike

## 제출 때 고를 것
- 장르: RPG (태그 후보: Idle, Hero, Collect, Pixel, Fantasy)
- Progress Save: Data Module
- 방향: 세로 (Portrait)

## 미리보기 영상 (필수, 2026-12-17)
- 가로 1920×1080, 세로 1080×1620(2:3), 각 18.7초, 소리 없음, 첫 1.5초는 표지 (`art/demon-king/covers/final/*.mp4`)
- 장면: 숲 전투(마왕의 일격) → 얼음 보스전 → 동료 합류 → 호숫가 전투 → 승리 → 지도. 영어 화면, 실제 속도, 홍보 문구 없음
- 가로 영상은 세로 게임 화면을 가운데 두고 양옆은 흐린 성 배경 (검은 띠 금지 규정)
- 만들기: public/에서 4190 서버 → `node art/demon-king/covers/video/rec.cjs <raw>` → `python3 art/demon-king/covers/video/make.py <raw> <out>`
