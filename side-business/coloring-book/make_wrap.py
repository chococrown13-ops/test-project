"""KDP 업로드용 펼침 표지 PDF (뒤표지 + 책등 + 앞표지, 재단 여백 포함).

쓰는 법: python3 make_wrap.py <페이지 그림 폴더> <출력 폴더> --pages 108
- 크기: 재단 여백 0.125in × 2 + 8.5in × 2 + 책등, 높이 11in + 0.25in
- 책등: 흰 종이 흑백 기준 쪽수 × 0.002252in (KDP 표). 책등 글자는 80쪽 이상이면 넣을 수 있지만, 0.24in로 좁아서 비워 둠
  (KDP는 책등 위치가 ±0.0625in 어긋날 수 있어서 얇은 책등의 글자·색 띠는 앞뒤로 삐져나옴)
- 앞표지: make_cover.py 시안 A, 바탕 무늬는 펼침면 전체에 한 번에 그려서 이음매가 없음
- 뒤표지 오른쪽 아래 2 x 1.2in 는 KDP 바코드 자리라 비워 둠
"""
import argparse
from pathlib import Path

from PIL import Image, ImageDraw

import make_cover as mc
from make_cover import BLUSH, CREAM, DEEP, DPI, colorize_picked, font, heart_pattern, rounded_card

BLEED = 0.125
TRIM_W, TRIM_H = 8.5, 11
PAPER = 0.002252  # 흰 종이, 흑백 (in / 쪽)
SAFE = 0.375  # 재단선에서 글자까지 (KDP 최소 0.125in보다 넉넉히)

BLURB = ("Take a cozy break with 50 sweet Valentine scenes: cuddly animal couples, "
         "heart-shaped treats, warm little homes and flower-filled days.")
BULLETS = [
    "50 bold and easy designs with thick, clean lines",
    "Single-sided pages, so markers won't ruin the next picture",
    "Large 8.5 x 11 in pages",
    "A color test page to try your colors first",
]
SAMPLES = (7, 17, 45)  # 뒤표지 미리보기: 토끼, 쿠키 병 고양이, 스노볼 펭귄


def px(inch):
    return round(inch * DPI)


def wrap(d, text, f, width):
    words, lines, cur = text.split(), [], ""
    for w in words:
        t = (cur + " " + w).strip()
        if d.textlength(t, font=f) <= width:
            cur = t
        else:
            lines.append(cur)
            cur = w
    return lines + [cur]


def back_panel(img, x0, y0, pages_dir: Path, author):
    d = ImageDraw.Draw(img)
    w = px(TRIM_W)
    sx = x0 + px(SAFE)
    inner = w - 2 * px(SAFE)
    # 소개 카드 (글 길이에 맞춰 높이를 정함)
    fh, fb, fl = font(132), font(80, weight="Regular"), font(74, weight="Medium")
    tw_ = inner - 200
    head = wrap(d, "Relax, Color and Feel the Love", fh, tw_)
    blurb = wrap(d, BLURB, fb, tw_)
    card_h = 80 + len(head) * 150 + 30 + len(blurb) * 104 + 40 + len(BULLETS) * 100 + 60
    top = y0 + px(SAFE + 0.1)
    d.rounded_rectangle([sx, top, sx + inner, top + card_h], 70, fill=CREAM, outline="#FFFFFF", width=12)
    cx, y = sx + 100, top + 80
    for line in head:
        d.text((cx, y), line, font=fh, fill=DEEP)
        y += 150
    y += 30
    for line in blurb:
        d.text((cx, y), line, font=fb, fill="#5A3440")
        y += 104
    y += 40
    for b in BULLETS:
        mc.heart(d, cx + 26, y + 40, 24, "#E8576B")
        d.text((cx + 80, y), b, font=fl, fill="#5A3440")
        y += 100
    card_bottom = top + card_h
    # 미리보기 3장 (실제 속지 선 그림)
    tw = (inner - 2 * 60) // 3
    th = int(tw * 4 / 3)
    ty = card_bottom + px(0.45)
    for i, n in enumerate(SAMPLES):
        art = Image.open(pages_dir / f"page_{n:02d}.png").convert("RGB")
        bx = sx + i * (tw + 60)
        rounded_card(img, art, (bx, ty, bx + tw, ty + th), radius=40, border=16)
    # 필명 (바코드 자리 피해서 왼쪽 아래)
    d.text((sx, y0 + px(TRIM_H - SAFE) - 130), author, font=font(84, "Pacifico-Regular.ttf"), fill=DEEP)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("pages_dir", type=Path)
    p.add_argument("out", type=Path)
    p.add_argument("--pages", type=int, required=True, help="속지 쪽수 (KDP가 짝수로 맞춘 뒤)")
    p.add_argument("--author", default="Little Otter Press")
    p.add_argument("--subtitle", default="Bold and Easy Designs for Adults and Teens")
    a = p.parse_args()
    a.out.mkdir(parents=True, exist_ok=True)

    spine = a.pages * PAPER
    W = px(2 * BLEED + 2 * TRIM_W + spine)
    H = px(2 * BLEED + TRIM_H)
    img = Image.new("RGBA", (W, H), BLUSH)
    heart_pattern(img, "#F8C6D2")

    lines = sorted(a.pages_dir.glob("page_*.png"))
    art = colorize_picked(lines[0], mc.OTTER_PICKS, mc.OTTER_BOXES, closes=mc.OTTER_CLOSES)
    front = mc.cover_a([art], ("Cozy Valentine", "Coloring Book"), a.subtitle, a.author, transparent=True)
    fx = px(BLEED + TRIM_W + spine)
    img.alpha_composite(front, (fx, px(BLEED)))
    back_panel(img, px(BLEED), px(BLEED), a.pages_dir, a.author)

    rgb = img.convert("RGB")
    rgb.save(a.out / "cover_wrap.pdf", resolution=DPI)
    rgb.save(a.out / "cover_wrap.png", dpi=(DPI, DPI))
    # 확인용: 재단선(빨강)·책등(파랑)·바코드 자리(초록)를 그린 미리보기
    g = rgb.copy()
    d = ImageDraw.Draw(g)
    b = px(BLEED)
    d.rectangle([b, b, W - b, H - b], outline="red", width=4)
    s0, s1 = px(BLEED + TRIM_W), px(BLEED + TRIM_W + spine)
    d.rectangle([s0, 0, s1, H], outline="blue", width=4)
    bx1, by1 = px(BLEED + TRIM_W - 0.25), px(BLEED + TRIM_H - 0.25)
    d.rectangle([bx1 - px(2), by1 - px(1.2), bx1, by1], outline="green", width=6)
    g.resize((W // 3, H // 3), Image.LANCZOS).save(a.out / "cover_wrap_guides.jpg", quality=88)
    print(f"spine {spine:.4f}in, size {W}x{H}px = {W / DPI:.4f} x {H / DPI:.4f} in")


if __name__ == "__main__":
    main()
