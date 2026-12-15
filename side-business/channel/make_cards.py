"""수달의 야간작업: 프로필 이미지와 카드뉴스(1080x1350) 만들기.

쓰는 법: python3 make_cards.py <출력 폴더>
- 수달 그림은 컬러링북 1번 그림에 표지와 같은 색을 칠해서 씀 (coloring-book/make_cover.py)
- 글꼴: Jua(제목), Gowun Dodum(본문), 둘 다 SIL OFL (fonts/)
"""
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).parent
BOOK = HERE.parent / "coloring-book"
sys.path.insert(0, str(BOOK))
import make_cover as mc  # noqa: E402

NIGHT = "#232A4D"
NIGHT2 = "#2E3766"
CREAM = "#FFF6EC"
MOON = "#FFD27A"
ROSE = "#F28BA0"
SOFT = "#B9C0E6"
W, H = 1080, 1350
NAME = "수달의 야간작업"


def f(size, title=True):
    return ImageFont.truetype(str(HERE / "fonts" / ("Jua-Regular.ttf" if title else "GowunDodum-Regular.ttf")), size)


def otters():
    im = mc.colorize_picked(BOOK / "art/pages/page_01.png", mc.OTTER_PICKS, mc.OTTER_BOXES)
    return im.crop((300, 600, 2000, 2300))  # 두 마리와 풍선


def night_bg(w, h, seed=3):
    img = Image.new("RGB", (w, h), NIGHT)
    d = ImageDraw.Draw(img)
    rnd = random.Random(seed)
    for _ in range(int(w * h / 9000)):
        x, y, r = rnd.randrange(w), rnd.randrange(h), rnd.choice([1, 2, 2, 3])
        d.ellipse((x - r, y - r, x + r, y + r), fill=rnd.choice([SOFT, CREAM, MOON]))
    return img


def round_paste(base, art, box, radius=48):
    x0, y0, x1, y1 = box
    art = art.resize((x1 - x0, y1 - y0), Image.LANCZOS)
    mask = Image.new("L", art.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, *art.size), radius, fill=255)
    base.paste(art, (x0, y0), mask)


def profile(out: Path):
    s = 1080
    img = night_bg(s, s)
    d = ImageDraw.Draw(img)
    d.ellipse((90, 90, s - 90, s - 90), fill=CREAM)
    art = otters().resize((900, 900), Image.LANCZOS)
    mask = Image.new("L", art.size, 0)
    ImageDraw.Draw(mask).ellipse((0, 0, 900, 900), fill=255)
    img.paste(art, (90, 90), mask)
    img.save(out / "profile.png")


def frame(n, total):
    img = night_bg(W, H, seed=n)
    d = ImageDraw.Draw(img)
    d.text((70, H - 95), NAME, font=f(34), fill=MOON)
    d.text((W - 70, H - 95), f"{n}/{total}", font=f(34), fill=SOFT, anchor="ra")
    return img, d


def text_block(d, x, y, lines, size, fill, gap=1.45, title=False):
    fo = f(size, title)
    for t in lines:
        d.text((x, y), t, font=fo, fill=fill)
        y += int(size * gap)
    return y


def bullets(d, x, y, items, size=54):
    for t in items:
        mc.heart(d, x + 16, y + size * 0.55, 34, ROSE)
        y = text_block(d, x + 58, y, t.split("\n"), size, CREAM, gap=1.35) + 26
    return y


def cards(out: Path):
    art = otters()
    total = 7
    pages = []

    img, d = frame(1, total)
    d.text((70, 90), "퇴근 후 실험 #1", font=f(44), fill=MOON)
    text_block(d, 70, 170, ["AI로 컬러링북 만들어", "아마존에 올렸다"], 84, CREAM, gap=1.2, title=True)
    round_paste(img, art, (190, 430, 890, 1130))
    d.text((W // 2, 1170), "만드는 과정 · 숫자 · 실수 전부", font=f(40, False), fill=SOFT, anchor="ma")
    pages.append(img)

    def simple(n, head, items, extra=None):
        img, d = frame(n, total)
        text_block(d, 70, 110, head.split("\n"), 76, MOON, gap=1.2, title=True)
        y = 110 + int(76 * 1.2) * len(head.split("\n")) + 70
        y = bullets(d, 70, y, items)
        if extra:
            extra(img, d, y)
        else:  # 아래 빈 곳에 작은 수달
            round_paste(img, art, (W - 70 - 380, H - 150 - 380, W - 70, H - 150), radius=40)
        pages.append(img)

    simple(2, "왜 컬러링북?", ["얼굴·목소리 노출 없음", "재고 없음\n주문마다 아마존이 인쇄해서 보냄", "시작 비용 거의 0"])
    simple(3, "주제는 시즌으로", ["2월 발렌타인 전에 검색이 오름", "발렌타인 + 귀여운 동물\n+ 굵은 선", "마커로 칠하기 쉬운\n'bold & easy' 스타일"])

    def thumbs(img, d, y):
        y += 10
        for k, p in enumerate([7, 17, 45]):
            t = Image.open(BOOK / f"art/pages/page_{p:02d}.png").convert("RGB")
            x0 = 70 + k * 320
            round_paste(img, t, (x0, y, x0 + 300, y + 400), radius=28)

    simple(4, "그림 50장은 AI로", ["공통 규칙 + 장면 한 줄", "시키지 않은 물건 → '적힌 것만'", "귀가 셋인 동물 → '귀·눈·다리 수 바르게'", "50장 중 5장은 다시 만듦"], thumbs)
    simple(5, "인쇄용으로 바꾸기", ["선으로 다시 그려 300dpi로", "선을 조금 더 굵게", "그림 뒷면은 비움\n마커가 번져도 다음 그림은 그대로", "8.5×11인치 · 108쪽"])

    img, d = frame(6, total)
    text_block(d, 70, 110, ["한 권 팔리면"], 76, MOON, title=True)
    d.text((W // 2, 300), "$3.15", font=f(230), fill=CREAM, anchor="ma")
    d.text((W // 2, 560), "내 몫 (인세)", font=f(46, False), fill=SOFT, anchor="ma")
    rows = [("판매가", "$9.99"), ("인세율 ($9.99 이상)", "60%"), ("인쇄비 (아마존이 뗌)", "- $2.84")]
    y = 700
    for a, b in rows:
        d.text((110, y), a, font=f(46, False), fill=CREAM)
        d.text((W - 110, y), b, font=f(50), fill=MOON, anchor="ra")
        y += 70
        d.line((110, y, W - 110, y), fill=NIGHT2, width=3)
        y += 40
    d.text((110, y + 20), "9.99 × 60% − 2.84 ≈ 3.15", font=f(40, False), fill=SOFT)
    pages.append(img)

    img, d = frame(7, total)
    text_block(d, 70, 150, ["한 달 뒤", "몇 권 팔렸는지", "그대로 올립니다"], 88, CREAM, gap=1.2, title=True)
    round_paste(img, art, (560, 640, 1010, 1090), radius=40)
    text_block(d, 70, 700, ["0권이어도", "올립니다"], 50, MOON, title=True)
    text_block(d, 70, 900, ["팔로우하면", "다음 실험도", "같이 볼 수 있어요"], 40, SOFT, title=False)
    pages.append(img)

    for i, p in enumerate(pages, 1):
        p.save(out / f"post01_{i}.png")
    sheet = Image.new("RGB", (W * 4 // 3 + 30, H * 2 // 3 + 10), "#111")
    for i, p in enumerate(pages):
        sm = p.resize((W // 3, H // 3))
        sheet.paste(sm, ((i % 4) * (W // 3 + 10), (i // 4) * (H // 3 + 10)))
    sheet.save(out / "post01_sheet.jpg", quality=85)


if __name__ == "__main__":
    out = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "cards")
    out.mkdir(parents=True, exist_ok=True)
    profile(out)
    cards(out)
    print("저장:", out)
