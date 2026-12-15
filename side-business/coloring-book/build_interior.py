"""KDP 인쇄용 속지 PDF 만들기 (8.5 x 11 in, 흑백, 재단 여백 없음).

쓰는 법: python3 build_interior.py <페이지 그림 폴더> <출력 PDF> [--title ...] [--author ...]
- 폴더의 page_*.png 를 이름 순서대로 한 장씩 오른쪽 면에 넣고, 뒷면은 비움 (마커가 번져도 다음 그림이 안 망가지게)
- 앞: 제목 · 이 책의 주인 · 색 시험 · 저작권 면 / 뒤: 감사 면
- 여백: 안쪽 0.5in(KDP 최소 0.375in보다 넉넉히), 바깥·위·아래 0.5in
"""
import argparse
from pathlib import Path

from reportlab.lib.units import inch
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.pdfgen import canvas

# KDP는 PDF 안에 글꼴이 모두 들어 있어야 함 (기본 Helvetica는 안 들어감) → Fredoka를 넣어서 씀
FONT_DIR = Path(__file__).parent / "fonts"
pdfmetrics.registerFont(TTFont("Body", str(FONT_DIR / "Fredoka-Regular.ttf")))
pdfmetrics.registerFont(TTFont("Bold", str(FONT_DIR / "Fredoka-SemiBold.ttf")))

W, H = 8.5 * inch, 11 * inch
MARGIN = 0.5 * inch


def centered(c, text, y, size, font="Body"):
    c.setFont(font, size)
    c.drawCentredString(W / 2, y, text)


def picture(c, path: Path):
    from reportlab.lib.utils import ImageReader

    img = ImageReader(str(path))
    iw, ih = img.getSize()
    box_w, box_h = W - 2 * MARGIN, H - 2 * MARGIN
    scale = min(box_w / iw, box_h / ih)
    dw, dh = iw * scale, ih * scale
    c.drawImage(img, (W - dw) / 2, (H - dh) / 2, dw, dh)


def build(pages: list[Path], out: Path, title: str, subtitle: str, author: str, year: int):
    c = canvas.Canvas(str(out), pagesize=(W, H), initialFontName="Body", initialFontSize=12)
    c.setTitle(title)
    c.setAuthor(author)

    # 1 제목
    centered(c, title, H * 0.62, 34, "Bold")
    centered(c, subtitle, H * 0.55, 16)
    centered(c, author, H * 0.18, 14)
    c.showPage()
    # 2 빈 면
    c.showPage()
    # 3 이 책의 주인
    centered(c, "This Book Belongs To", H * 0.6, 26, "Bold")
    c.setLineWidth(1.5)
    c.line(W * 0.2, H * 0.5, W * 0.8, H * 0.5)
    c.showPage()
    # 4 색 시험
    centered(c, "Color Test Page", H - MARGIN - 30, 20, "Bold")
    c.setLineWidth(2)
    cols, rows = 4, 6
    cw, ch = (W - 2 * MARGIN) / cols, (H - 2 * MARGIN - 80) / rows
    for r in range(rows):
        for k in range(cols):
            x = MARGIN + k * cw + 8
            y = MARGIN + r * ch + 8
            c.roundRect(x, y, cw - 16, ch - 16, 10)
    c.showPage()
    # 5 저작권
    c.setFont("Body", 10)
    lines = [
        f"{title}",
        f"Copyright (c) {year} {author}. All rights reserved.",
        "No part of this book may be reproduced without written permission,",
        "except for personal coloring use.",
        "",
        "Tip: place a sheet of paper behind the page when using markers.",
    ]
    for i, t in enumerate(lines):
        c.drawString(MARGIN, H * 0.3 - i * 14, t)
    c.showPage()
    # 6 빈 면 (그림이 오른쪽 면에서 시작하게)
    c.showPage()

    for p in pages:
        picture(c, p)
        c.showPage()
        c.showPage()  # 뒷면 비움

    centered(c, "Thank You for Coloring!", H * 0.6, 26, "Bold")
    centered(c, "If you enjoyed this book, a short review on Amazon helps a lot.", H * 0.52, 13)
    c.showPage()
    if (6 + 2 * len(pages) + 1) % 2:  # 쪽수를 짝수로 (표지 책등 계산과 똑같게)
        c.showPage()
    c.save()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("pages_dir")
    ap.add_argument("out")
    ap.add_argument("--title", default="Cozy Valentine Coloring Book")
    ap.add_argument("--subtitle", default="Bold and Easy Designs for Adults and Teens")
    ap.add_argument("--author", default="Little Otter Press")
    ap.add_argument("--year", type=int, default=2026)
    a = ap.parse_args()
    pages = sorted(Path(a.pages_dir).glob("page_*.png"))
    if not pages:
        raise SystemExit("page_*.png 가 없습니다")
    build(pages, Path(a.out), a.title, a.subtitle, a.author, a.year)
    total = 6 + 2 * len(pages) + 1
    total += total % 2
    print(f"{a.out}: 그림 {len(pages)}장, 전체 {total}쪽 (짝수, 마지막은 빈 면)")


if __name__ == "__main__":
    main()
