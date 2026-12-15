"""받은 선화를 인쇄용 페이지로 정리 (흑백 · 벡터로 키움 · 선 굵기 보강).

쓰는 법: python3 prepare_pages.py <원본 폴더> <출력 폴더> [--thicken N]
- 원본(png/jpg/webp) 이름의 숫자를 장면 번호로 써서 page_NN.png 로 만듦 (scene_06.webp → page_06.png). 숫자가 없으면 순서대로
- potrace 로 선을 벡터로 바꾼 뒤 2250x3000px(7.5x10in, 300dpi)로 다시 그려서 계단 없이 선명하게
- --thicken: 선을 몇 px 더 굵게 (bold & easy 느낌을 맞출 때). 기본 3
필요: potrace (apt), cairosvg, Pillow
"""
import argparse
import re
import subprocess
import tempfile
from pathlib import Path

import cairosvg
from PIL import Image, ImageFilter, ImageOps

OUT_W, OUT_H = 2250, 3000  # 7.5 x 10 in @ 300dpi (여백 0.5in 안쪽)


def prepare(src: Path, dst: Path, thicken: int) -> None:
    im = ImageOps.grayscale(Image.open(src))
    im = im.resize((im.width * 2, im.height * 2), Image.LANCZOS)
    bw = im.point(lambda v: 0 if v < 150 else 255, mode="1")
    with tempfile.TemporaryDirectory() as tmp:
        pbm, svg = Path(tmp) / "a.pbm", Path(tmp) / "a.svg"
        bw.save(pbm)
        subprocess.run(["potrace", "-s", "-t", "4", "-O", "0.4", "-o", str(svg), str(pbm)], check=True)
        png = Path(tmp) / "a.png"
        # 페이지 비율(3:4)에 맞춰 흰 바탕 위에 그림
        src_w, src_h = bw.size
        scale = min(OUT_W / src_w, OUT_H / src_h)
        w, h = int(src_w * scale), int(src_h * scale)
        cairosvg.svg2png(url=str(svg), write_to=str(png), output_width=w, output_height=h, background_color="white")
        art = ImageOps.grayscale(Image.open(png))
    page = Image.new("L", (OUT_W, OUT_H), 255)
    page.paste(art, ((OUT_W - art.width) // 2, (OUT_H - art.height) // 2))
    if thicken > 0:
        page = page.filter(ImageFilter.MinFilter(thicken * 2 + 1))
    page = page.point(lambda v: 0 if v < 128 else 255)
    page.save(dst, dpi=(300, 300))


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("src")
    ap.add_argument("out")
    ap.add_argument("--thicken", type=int, default=3)
    ap.add_argument("--only", type=int, nargs="*", help="이 번호들만 다시 만듦")
    a = ap.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    files = sorted(p for p in Path(a.src).iterdir() if p.suffix.lower() in {".png", ".jpg", ".jpeg", ".webp"})
    for i, f in enumerate(files, 1):
        m = re.search(r"(\d+)", f.stem)
        n = int(m.group(1)) if m else i
        if a.only and n not in a.only:
            continue
        prepare(f, out / f"page_{n:02d}.png", a.thicken)
        print("done", f.name, "->", f"page_{n:02d}.png", flush=True)


if __name__ == "__main__":
    main()
