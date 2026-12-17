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
    im = mc.colorize_picked(BOOK / "art/pages/page_01.png", mc.OTTER_PICKS, mc.OTTER_BOXES, closes=mc.OTTER_CLOSES)
    return im.crop((300, 600, 2000, 2300))  # 두 마리와 풍선


def night_bg(w, h, seed=3):
    img = Image.new("RGB", (w, h), NIGHT)
    d = ImageDraw.Draw(img)
    rnd = random.Random(seed)
    for _ in range(int(w * h / 22000)):
        x, y, r = rnd.randrange(w), rnd.randrange(h), rnd.choice([1, 2, 2, 3])
        d.ellipse((x - r, y - r, x + r, y + r), fill=rnd.choice([NIGHT2, SOFT]))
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
    img.save(out / "profile_moon.png")  # 예전 프로필 (지금 프로필 profile.png는 AI로 만든 그림이라 여기서 만들지 않음)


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


def label(d, xy, text, size=40, fill=None):
    d.text(xy, text, font=f(size, False), fill=fill or SOFT)


def cards(out: Path):
    """한 장에 한 생각, 크게. 꾸밈 목록 대신 실제 그림(다시 만든 그림, 선 전후)을 보여 줌."""
    art = otters()
    total = 7
    pages = []

    # 1 표지
    img, d = frame(1, total)
    text_block(d, 70, 110, ["퇴근하고", "컬러링북을 만들었다"], 92, CREAM, gap=1.18, title=True)
    label(d, (70, 350), "AI로 그림 50장, 아마존에 올리기까지", 44)
    round_paste(img, art, (170, 460, 910, 1200))
    pages.append(img)

    # 2 왜
    img, d = frame(2, total)
    label(d, (70, 120), "왜 하필 컬러링북이냐면", 46, MOON)
    text_block(d, 70, 220, ["얼굴도", "목소리도", "안 나가니까."], 120, CREAM, gap=1.15, title=True)
    text_block(d, 70, 760, ["재고도 없어요.", "주문이 들어오면 아마존이", "한 권씩 찍어서 보내 줘요."], 48, SOFT, gap=1.5)
    pages.append(img)

    # 3 시즌
    img, d = frame(3, total)
    label(d, (70, 120), "주제는", 46, MOON)
    text_block(d, 70, 200, ["발렌타인."], 120, CREAM, title=True)
    text_block(d, 70, 400, ["2월 전에 검색이 오르니까", "12월에 만들었어요."], 48, SOFT, gap=1.5)
    for k, p in enumerate([7, 17, 45]):
        t = Image.open(BOOK / f"art/pages/page_{p:02d}.png").convert("RGB")
        x0 = 70 + k * 320
        round_paste(img, t, (x0, 640, x0 + 300, 1040), radius=28)
    pages.append(img)

    # 4 AI의 실수: 실제로 다시 만든 그림
    img, d = frame(4, total)
    text_block(d, 70, 110, ["AI는 자꾸", "크리스마스를 그렸다"], 84, CREAM, gap=1.18, title=True)
    a = Image.open(BOOK / "art/alt/scene_27_a.webp").convert("RGB")
    b_ = Image.open(BOOK / "art/pages/page_27.png").convert("RGB")
    round_paste(img, a, (70, 400, 520, 1000), radius=28)
    round_paste(img, b_, (560, 400, 1010, 1000), radius=28)
    label(d, (70, 1025), "처음: 양말이 걸린 벽난로", 38)
    label(d, (560, 1025), "다시: 하트 장식으로", 38, MOON)
    label(d, (70, 1110), "50장 중 5장을 이렇게 다시 만들었어요.", 40, CREAM)
    pages.append(img)

    # 5 선 전후
    img, d = frame(5, total)
    text_block(d, 70, 110, ["선은 사람이", "다시 다듬었다"], 84, CREAM, gap=1.18, title=True)
    r = Image.open(BOOK / "art/raw/scene_27.webp").convert("RGB").crop((260, 735, 460, 920))
    q = Image.open(BOOK / "art/pages/page_27.png").convert("RGB").crop((677, 1914, 1198, 2396))
    round_paste(img, r.resize((470, 434), Image.NEAREST), (70, 420, 520, 836), radius=28)
    round_paste(img, q, (560, 420, 1010, 836), radius=28)
    label(d, (70, 860), "AI가 준 그대로", 38)
    label(d, (560, 860), "인쇄용으로 정리", 38, MOON)
    text_block(d, 70, 980, ["흐린 선을 또렷하게, 조금 더 굵게.", "그림 뒷면은 비워서 마커가 번져도 괜찮게."], 42, SOFT, gap=1.5)
    pages.append(img)

    # 6 숫자
    img, d = frame(6, total)
    label(d, (70, 120), "$9.99짜리 한 권이 팔리면", 46, MOON)
    d.text((W // 2, 260), "$3.15", font=f(250), fill=CREAM, anchor="ma")
    label(d, (W // 2 - 140, 540), "이게 내 몫", 50, SOFT)
    text_block(d, 70, 740, ["판매가의 60%에서", "인쇄비 $2.84를 빼고 받아요.", "", "9.99 × 60% - 2.84 = 3.15"], 44, SOFT, gap=1.55)
    pages.append(img)

    # 7 약속
    img, d = frame(7, total)
    text_block(d, 70, 150, ["한 달 뒤에", "몇 권 팔렸는지", "올릴게요."], 96, CREAM, gap=1.18, title=True)
    text_block(d, 70, 560, ["0권이어도요."], 64, MOON, title=True)
    round_paste(img, art, (560, 760, 1010, 1210), radius=40)
    pages.append(img)

    for i, p in enumerate(pages, 1):
        p.save(out / f"post01_{i}.png")
    sheet = Image.new("RGB", (W * 4 // 3 + 30, H * 2 // 3 + 10), "#111")
    for i, p in enumerate(pages):
        sm = p.resize((W // 3, H // 3))
        sheet.paste(sm, ((i % 4) * (W // 3 + 10), (i // 4) * (H // 3 + 10)))
    sheet.save(out / "post01_sheet.jpg", quality=85)


def cards02(out: Path):
    """둘째 글: KDP 등록하다 막힌 칸들 + 출간 승인 소식. 한 장에 한 칸."""
    total = 7
    pages = []
    cover = Image.open(BOOK / "covers/cover_A_card.png").convert("RGB")

    # 1 표지
    img, d = frame(1, total)
    text_block(d, 70, 110, ["아마존에 책 내다가", "막힌 칸들"], 92, CREAM, gap=1.18, title=True)
    label(d, (70, 350), "KDP 종이책 등록 · 실제로 헤맨 곳만", 44)
    round_paste(img, cover, (275, 450, 805, 1136), radius=24)
    pages.append(img)

    def step(n, tag, big, body, big_size=104):
        img, d = frame(n, total)
        label(d, (70, 120), tag, 46, MOON)
        y = text_block(d, 70, 210, big, big_size, CREAM, gap=1.15, title=True)
        text_block(d, 70, max(y + 90, 640), body, 46, SOFT, gap=1.55)
        pages.append(img)

    step(2, "1 · 맨 처음 화면", ["Paperback을", "고른다"],
         ["컬러링북을 전자책으로 내면", "칠할 수가 없어서 불만 리뷰가 달리기 쉬워요.", "", "제출하고 'Start your eBook now'가 떠도", "그냥 닫았어요."])
    step(3, "2 · 저자 이름", ["필명도", "된다"],
         ["First name, Last name 칸이 나뉘어 있어서", "Little Otter / Press로 나눠 넣었어요.", "", "아마존에는 한 줄로 이어져 보여요."])
    step(4, "3 · 미리보기", ["글자 앞에", "작은 아이콘이", "붙어 있었다"],
         ["PDF 안에 글꼴이 안 들어가 있었어요.", "글꼴을 넣어 PDF를 다시 만들었더니", "사라졌어요."], big_size=96)
    step(5, "4 · 가격", ["인세는", "내가 받는 돈"],
         ["미국은 $9.99부터 60%, 그 아래는 50%.", "", "다른 나라 값은 환율로 자동으로 채워지는데", "스웨덴이 105크로나로 들어가서 50%가 됐어요.", "119로 고쳤어요."])
    step(6, "5 · 세금", ["30%가", "10%로"],
         ["조세조약을 적용하면", "미국이 떼 가는 세금이 줄어요.", "", "마지막 화면에서 10%로 나오는지", "꼭 확인하세요."], big_size=150)

    # 7 결과
    img, d = frame(7, total)
    label(d, (70, 120), "그리고", 46, MOON)
    text_block(d, 70, 210, ["화요일에 내고", "금요일 새벽,", "출간 메일이 왔다"], 92, CREAM, gap=1.18, title=True)
    text_block(d, 70, 600, ["표지를 조금 고쳐서 다시 냈고,", "지금은 그 부분만 다시 심사 중이에요.", "", "한 달 뒤 판매 권수, 0권이어도 올릴게요."], 44, SOFT, gap=1.55)
    round_paste(img, otters(), (640, 880, 1010, 1250), radius=40)
    pages.append(img)

    for i, p in enumerate(pages, 1):
        p.save(out / f"post02_{i}.png")
    sheet = Image.new("RGB", (W * 4 // 3 + 30, H * 2 // 3 + 10), "#111")
    for i, p in enumerate(pages):
        sm = p.resize((W // 3, H // 3))
        sheet.paste(sm, ((i % 4) * (W // 3 + 10), (i // 4) * (H // 3 + 10)))
    sheet.save(out / "post02_sheet.jpg", quality=85)


if __name__ == "__main__":
    out = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "cards")
    out.mkdir(parents=True, exist_ok=True)
    profile(out)
    cards(out)
    cards02(out)
    print("저장:", out)
