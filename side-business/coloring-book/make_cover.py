"""표지 앞면 시안 만들기 (8.5 x 11 in, 300dpi, 컬러).

쓰는 법: python3 make_cover.py <페이지 그림 폴더> <출력 폴더> [--author ...]
- 속지 선 그림(page_*.png)에 파스텔 색을 칠해서 표지 그림으로 씀 (실제 속지와 같은 그림이라 '보이는 대로' 받음)
- 시안 A 카드형, B 반쯤 칠한 형, C 4칸 모음형
- 글꼴: fonts/ 의 Fredoka, Pacifico (둘 다 SIL OFL, 상업 이용 가능)
- 마지막 판(뒤표지·책등 포함 펼침면)은 쪽수가 정해진 뒤 따로 만듦
"""
import argparse
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from scipy import ndimage

HERE = Path(__file__).parent
DPI = 300
W, H = int(8.5 * DPI), int(11 * DPI)

PALETTE = ["#F7A8B8", "#E8576B", "#F9C9A0", "#FFE7B3", "#BFE3D0", "#D9C8F0",
           "#C99A73", "#E2C29F", "#FBD3DC", "#A8D5E2"]
DEEP = "#9E2B43"
BLUSH = "#FBD8E0"
CREAM = "#FFF6EC"


def font(size, name="Fredoka.ttf", weight="Bold"):
    f = ImageFont.truetype(str(HERE / "fonts" / name), size)
    if name.startswith("Fredoka"):
        f.set_variation_by_name(weight)
    return f


def colorize(line_png: Path, seed: int, bg=CREAM) -> Image.Image:
    """선 그림의 닫힌 칸마다 파스텔 색을 칠함. 바깥(테두리에 닿는 칸)은 bg."""
    line = Image.open(line_png).convert("L")
    small = line.resize((line.width // 2, line.height // 2), Image.LANCZOS)
    a = np.array(small) > 128
    labels, n = ndimage.label(a)
    sizes = ndimage.sum(a, labels, range(n + 1))
    border = set(np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]])))
    rng = random.Random(seed)
    lut = np.zeros((n + 1, 3), np.uint8)
    for i in range(1, n + 1):
        if i in border:
            c = bg
        elif sizes[i] < 60:  # 아주 작은 칸(눈 반짝임 등)은 흰색
            c = "#FFFFFF"
        else:
            c = rng.choice(PALETTE)
        lut[i] = tuple(int(c[k:k + 2], 16) for k in (1, 3, 5))
    rgb = lut[labels]
    rgb[~a] = (40, 28, 32)  # 선은 아주 진한 갈색 (순검정보다 부드러움)
    return Image.fromarray(rgb).resize(line.size, Image.LANCZOS)


def heart(d: ImageDraw.ImageDraw, cx, cy, s, fill):
    d.ellipse([cx - s, cy - s * 0.6, cx, cy + s * 0.4], fill=fill)
    d.ellipse([cx, cy - s * 0.6, cx + s, cy + s * 0.4], fill=fill)
    d.polygon([(cx - s * 0.97, cy - 0.0 * s), (cx + s * 0.97, cy), (cx, cy + s * 1.1)], fill=fill)


def heart_pattern(img, color, step=260, s=34, seed=1):
    d = ImageDraw.Draw(img)
    rng = random.Random(seed)
    for y in range(-step, img.height + step, step):
        off = (y // step % 2) * step // 2
        for x in range(-step, img.width + step, step):
            heart(d, x + off + rng.randint(-20, 20), y + rng.randint(-20, 20), s, color)


def center_text(d, y, text, f, fill, stroke=0, stroke_fill=None):
    w = d.textlength(text, font=f)
    d.text(((W - w) / 2, y), text, font=f, fill=fill, stroke_width=stroke, stroke_fill=stroke_fill)


def rounded_card(base, art, box, radius=70, border=18, border_color="#FFFFFF"):
    x0, y0, x1, y1 = box
    art = art.copy()
    art.thumbnail((x1 - x0, y1 - y0), Image.LANCZOS)
    cw, ch = art.size
    cx, cy = x0 + (x1 - x0 - cw) // 2, y0 + (y1 - y0 - ch) // 2
    # 그림자
    sh = Image.new("RGBA", base.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle([cx - border + 14, cy - border + 22, cx + cw + border + 14, cy + ch + border + 22],
                                         radius + border, fill=(120, 40, 60, 70))
    base.alpha_composite(sh.filter(ImageFilter.GaussianBlur(24)))
    d = ImageDraw.Draw(base)
    d.rounded_rectangle([cx - border, cy - border, cx + cw + border, cy + ch + border], radius + border, fill=border_color)
    mask = Image.new("L", art.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, cw, ch], radius, fill=255)
    base.paste(art, (cx, cy), mask)


def badge(base, cx, cy, r, lines, fill=DEEP):
    d = ImageDraw.Draw(base)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=fill, outline="#FFFFFF", width=12)
    f = font(int(r * 0.36))
    total = len(lines) * r * 0.42
    for i, t in enumerate(lines):
        w = d.textlength(t, font=f)
        d.text((cx - w / 2, cy - total / 2 + i * r * 0.42), t, font=f, fill="#FFFFFF")


def cover_a(arts, title, sub, author):
    """카드형: 분홍 하트 무늬 바탕 + 칠한 그림 한 장."""
    img = Image.new("RGBA", (W, H), BLUSH)
    heart_pattern(img, "#F8C6D2")
    d = ImageDraw.Draw(img)
    center_text(d, 150, title[0], font(250), DEEP, 14, "#FFFFFF")
    center_text(d, 430, title[1], font(170, weight="SemiBold"), DEEP, 12, "#FFFFFF")
    rounded_card(img, arts[0], (330, 700, W - 330, H - 640))
    center_text(d, H - 520, sub, font(92, weight="Medium"), DEEP, 8, "#FFFFFF")
    center_text(d, H - 260, author, font(80, "Pacifico-Regular.ttf"), DEEP)
    badge(img, W - 360, 860, 210, ["Bold", "& Easy"])
    return img


def cover_b(lines, arts, title, sub, author):
    """반쯤 칠한 형: 왼쪽은 칠한 그림, 오른쪽은 선 그림 (색칠하는 책이라는 걸 한눈에)."""
    img = Image.new("RGBA", (W, H), CREAM)
    col = arts[0]
    la = np.array(Image.open(lines[0]).convert("L"))
    line = np.empty(la.shape + (3,), np.uint8)
    line[:] = tuple(int(CREAM[k:k + 2], 16) for k in (1, 3, 5))
    line[la <= 128] = (40, 28, 32)
    line = Image.fromarray(line)
    top = 660
    area_h = H - top - 330
    scale = min((W - 160) / line.width, area_h / line.height)
    size = (int(line.width * scale), int(line.height * scale))
    line, col = line.resize(size, Image.LANCZOS), col.resize(size, Image.LANCZOS)
    half = size[0] // 2
    merged = line.copy()
    merged.paste(col.crop((0, 0, half, size[1])), (0, 0))
    x0 = (W - size[0]) // 2
    img.paste(merged, (x0, top))
    d = ImageDraw.Draw(img)
    # 가운데 점선 + 연필 표시 대신 작은 하트
    for y in range(top + 30, top + size[1] - 30, 60):
        d.line([(x0 + half, y), (x0 + half, y + 28)], fill=DEEP, width=8)
    # 제목 띠
    d.rectangle([0, 0, W, 620], fill=DEEP)
    heart_pattern_band = Image.new("RGBA", (W, 620), (0, 0, 0, 0))
    heart_pattern(heart_pattern_band, (255, 255, 255, 28), step=220, s=26, seed=3)
    img.alpha_composite(heart_pattern_band)
    center_text(d, 90, title[0], font(240), "#FFFFFF")
    center_text(d, 365, title[1], font(150, weight="SemiBold"), "#FFD6DF")
    d.rectangle([0, H - 300, W, H], fill=DEEP)
    center_text(d, H - 270, sub, font(80, weight="Medium"), "#FFFFFF")
    center_text(d, H - 160, author, font(66, "Pacifico-Regular.ttf"), "#FFD6DF")
    return img


def cover_c(arts, title, sub, author):
    """4칸 모음형: 여러 그림을 보여 줘서 '이런 그림이 여러 장' 느낌."""
    img = Image.new("RGBA", (W, H), "#F7A8B8")
    heart_pattern(img, "#F49AAD", step=300, s=40, seed=5)
    gap, top = 70, 650
    cell_h = (H - top - 530 - gap) // 2
    cell_w = int(cell_h * 3 / 4)
    pad = (W - 2 * cell_w - gap) // 2
    for i, art in enumerate(arts[:4]):
        cx = pad + (i % 2) * (cell_w + gap)
        cy = top + (i // 2) * (cell_h + gap)
        rounded_card(img, art, (cx, cy, cx + cell_w, cy + cell_h), radius=50, border=14)
    d = ImageDraw.Draw(img)
    # 제목 판
    d.rounded_rectangle([140, 110, W - 140, 590], 90, fill=CREAM, outline="#FFFFFF", width=14)
    center_text(d, 150, title[0], font(220), DEEP)
    center_text(d, 405, title[1], font(140, weight="SemiBold"), "#E8576B")
    d.rounded_rectangle([140, H - 470, W - 140, H - 150], 70, fill=CREAM, outline="#FFFFFF", width=12)
    center_text(d, H - 430, sub, font(84, weight="Medium"), DEEP)
    center_text(d, H - 315, author, font(72, "Pacifico-Regular.ttf"), "#E8576B")
    return img


def main():
    p = argparse.ArgumentParser()
    p.add_argument("pages", type=Path)
    p.add_argument("out", type=Path)
    p.add_argument("--author", default="Little Otter Press")
    p.add_argument("--subtitle", default="Bold and Easy Designs for Adults and Teens")
    a = p.parse_args()
    a.out.mkdir(parents=True, exist_ok=True)
    lines = sorted(a.pages.glob("page_*.png"))
    arts = [colorize(pth, seed=i + 7) for i, pth in enumerate(lines)]
    title = ("Cozy Valentine", "Coloring Book")
    for name, im in [("cover_A_card", cover_a(arts, title, a.subtitle, a.author)),
                     ("cover_B_half", cover_b(lines, arts, title, a.subtitle, a.author)),
                     ("cover_C_grid", cover_c([arts[i] for i in (0, 2, 3, 1)], title, a.subtitle, a.author))]:
        im.convert("RGB").save(a.out / f"{name}.png", dpi=(DPI, DPI))
        im.convert("RGB").resize((W // 4, H // 4), Image.LANCZOS).save(a.out / f"{name}_small.jpg", quality=88)
        print("saved", name)


if __name__ == "__main__":
    main()
