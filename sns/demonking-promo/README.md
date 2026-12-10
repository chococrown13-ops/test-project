# 대타 용사는 마왕: 홍보 카드뉴스와 플레이 영상

- 카드뉴스 8장: `cards/01.png` ~ `cards/08.png` (1080x1350, 인스타그램 세로)
- 플레이 영상: `video/trailer/out/demonking-promo.mp4` (1080x1920, 34초, 쇼츠·릴스용, 저장소에는 넣지 않음)

## 다시 만들기

```bash
# 카드뉴스: 저장소 루트에서
python3 -m http.server 4191 &
node sns/demonking-promo/render.cjs          # cards.html → cards/*.png

# 영상: public/ 을 4190번으로 띄우고 video/trailer 에서
node tools/dk_rec.cjs                         # 웹판을 1080x1920으로 녹화 (?debug=...&promo)
PYTHON=<numpy 있는 python> bash tools/dk_assets.sh
npm run render:dk                             # out/demonking-promo.mp4
```

글꼴(Black Han Sans, Gowun Dodum)과 효과음, 픽셀 그림은 모두 게임 안의 것. 배경음은 `tools/dk_bgm.py`로 직접 합성.

## 게시 글 (복사해서 쓰기)

용사가 사라졌다. 여신이 고른 대타 용사는… 마왕?!

용사에게 져서 힘이 다섯 조각으로 흩어진 마왕이
아이 모습으로 '용사 일'을 시작하는 수집형 RPG,
〈대타 용사는 마왕〉을 혼자 만들고 있어요.

⚔️ 동료 블록을 이어 쓰는 궁극기 전투
👑 마지막 한 방은 마왕의 일격
🧙 10명의 동료, 진화와 전용 장비
🗺️ 왕도에서 얼어붙은 성수까지 36스테이지

팔로우하고 출시 소식 받아 주세요!

#대타용사는마왕 #인디게임 #1인개발 #게임개발 #수집형RPG #픽셀아트 #모바일게임 #indiegame #gamedev #pixelart
