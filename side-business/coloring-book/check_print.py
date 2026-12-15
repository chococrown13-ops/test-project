"""KDP 종이책 인쇄 파일 검사: 올리기 전에 속지 PDF와 표지 PDF를 KDP 규격과 맞춰 봄.

쓰는 법:
  python3 check_print.py --interior interior_draft.pdf --cover covers/cover_wrap.pdf
  옵션: --trim 8.5x11 (기본) · --paper white|cream (기본 white) · --bleed (속지가 재단 여백 있음)

검사 항목
  속지: 쪽수(24~828, 짝수) · 모든 쪽 크기 · 글꼴이 PDF 안에 들어 있는지 · 그림 해상도 300ppi ·
        흑백 책인데 컬러 그림이 섞였는지 · 바깥 여백 0.25in, 안쪽(제본) 여백은 쪽수별 최소값
  표지: 크기 = 앞+뒤+책등+재단 여백 · 글꼴 · 그림 해상도 · 책등 폭과 책등 글자 가능 여부 · 쪽수와 맞는지

결과: FAIL(올리면 거절될 것) · WARN(확인 필요) · OK. FAIL이 하나라도 있으면 종료 코드 1.
필요한 것: poppler(pdfinfo, pdffonts, pdfimages, pdftoppm), Pillow, numpy
"""
import argparse
import re
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

PT = 72.0
BLEED = 0.125
PAPER = {"white": 0.002252, "cream": 0.0025}  # 흑백 속지 쪽당 두께(in)
TOL = 0.02  # 크기 허용 오차(in)
results = []


def out(level, what, detail=""):
    results.append(level)
    print(f"{level:4}  {what}" + (f"  ({detail})" if detail else ""))


def run(*cmd):
    return subprocess.run(cmd, capture_output=True, text=True, check=True).stdout


def pages_and_sizes(pdf):
    info = run("pdfinfo", "-l", "9999", str(pdf))
    n = int(re.search(r"^Pages:\s+(\d+)", info, re.M).group(1))
    sizes = [(float(w) / PT, float(h) / PT) for w, h in re.findall(r"Page\s+\d+ size:\s+([\d.]+) x ([\d.]+)", info)]
    return n, sizes


def check_fonts(pdf, name):
    rows = run("pdffonts", str(pdf)).splitlines()[2:]
    bad = []
    for r in rows:
        parts = r.split()
        # 끝에서 5번째 칸이 emb (name type encoding emb sub uni id gen)
        if len(parts) >= 7 and parts[-5] != "yes":
            bad.append(parts[0])
    if bad:
        out("FAIL", f"{name}: 글꼴이 PDF 안에 안 들어 있음", ", ".join(sorted(set(bad))))
    else:
        out("OK", f"{name}: 글꼴 {len(rows)}개 모두 들어 있음" if rows else f"{name}: 글꼴 없음 (글자가 그림이거나 없음)")


def check_images(pdf, name, bw):
    rows = run("pdfimages", "-list", str(pdf)).splitlines()[2:]
    low, color = [], set()
    for r in rows:
        p = r.split()
        if len(p) < 14 or p[2] not in ("image", "smask"):
            continue
        page, kind, col, xppi, yppi = int(p[0]), p[2], p[5], p[12], p[13]
        if kind == "smask":
            continue
        try:
            ppi = min(int(xppi), int(yppi))
        except ValueError:
            continue
        if ppi < 300:
            low.append(f"{page}쪽 {ppi}ppi")
        if bw and col not in ("gray", "-"):
            color.add(page)
    if low:
        level = "FAIL" if any(int(x.split()[1][:-3]) < 200 for x in low) else "WARN"
        out(level, f"{name}: 해상도 300ppi보다 낮은 그림 {len(low)}개", ", ".join(low[:8]))
    else:
        out("OK", f"{name}: 그림 {len(rows)}개 모두 300ppi 이상" if rows else f"{name}: 그림 없음")
    if color:
        out("WARN", f"{name}: 흑백 책인데 컬러 그림이 있음 (회색으로 인쇄됨)", "쪽 " + ", ".join(map(str, sorted(color)[:10])))


def gutter_min(n):
    for top, g in [(150, 0.375), (300, 0.5), (500, 0.625), (700, 0.75), (828, 0.875)]:
        if n <= top:
            return g
    return 0.875


def check_margins(pdf, n, bleed):
    """쪽마다 낮은 해상도로 그려서 잉크가 여백 안쪽에만 있는지 봄. 1쪽은 오른쪽 면(제본이 왼쪽)."""
    dpi = 40
    outer, inner = 0.25 + (BLEED if bleed else 0), gutter_min(n)
    bad = []
    with tempfile.TemporaryDirectory() as td:
        subprocess.run(["pdftoppm", "-r", str(dpi), "-gray", "-png", str(pdf), f"{td}/p"], check=True)
        files = sorted(Path(td).glob("p-*.png"))
        for i, f in enumerate(files, 1):
            a = np.array(Image.open(f).convert("L")) < 160
            if not a.any():
                continue
            ys, xs = np.where(a)
            h, w = a.shape
            left, right = xs.min() / dpi, (w - 1 - xs.max()) / dpi
            top, bottom = ys.min() / dpi, (h - 1 - ys.max()) / dpi
            inside, outside = (left, right) if i % 2 else (right, left)
            need = {"위": (top, outer), "아래": (bottom, outer), "바깥": (outside, outer), "안쪽(제본)": (inside, inner + (BLEED if bleed else 0))}
            short = [f"{k} {v:.2f}<{m:.3f}in" for k, (v, m) in need.items() if v + 1 / dpi < m]
            if short:
                bad.append(f"{i}쪽 " + ", ".join(short))
    if bad:
        out("FAIL", f"속지: 여백이 모자란 쪽 {len(bad)}개", "; ".join(bad[:6]))
    else:
        out("OK", f"속지: 모든 쪽 여백 통과 (바깥 {outer}in, 안쪽 {inner}in 이상)")


def check_interior(pdf, trim, bleed):
    n, sizes = pages_and_sizes(pdf)
    if n < 24 or n > 828:
        out("FAIL", f"속지: 쪽수 {n} (24~828쪽만 가능)")
    else:
        out("OK" if n % 2 == 0 else "WARN", f"속지: {n}쪽" + ("" if n % 2 == 0 else " (홀수: KDP가 빈 쪽을 붙임, 표지 책등 계산과 어긋날 수 있음)"))
    want = (trim[0] + (BLEED if bleed else 0), trim[1] + (2 * BLEED if bleed else 0))
    wrong = [i + 1 for i, (w, h) in enumerate(sizes) if abs(w - want[0]) > TOL or abs(h - want[1]) > TOL]
    if wrong:
        out("FAIL", f"속지: 크기가 {want[0]:.3f}x{want[1]:.3f}in이 아닌 쪽 {len(wrong)}개", f"{wrong[:10]}, 1쪽 {sizes[0][0]:.3f}x{sizes[0][1]:.3f}in")
    else:
        out("OK", f"속지: 모든 쪽 {want[0]:.3f} x {want[1]:.3f} in" + (" (재단 여백 포함)" if bleed else " (재단 여백 없음)"))
    check_fonts(pdf, "속지")
    check_images(pdf, "속지", bw=True)
    check_margins(pdf, n, bleed)
    return n


def check_cover(pdf, trim, pages, paper):
    n, sizes = pages_and_sizes(pdf)
    if n != 1:
        out("FAIL", f"표지: {n}쪽 (앞·책등·뒤가 펼쳐진 한 쪽이어야 함)")
    w, h = sizes[0]
    if pages:
        spine = pages * PAPER[paper]
        want_w, want_h = 2 * trim[0] + spine + 2 * BLEED, trim[1] + 2 * BLEED
        ok = abs(w - want_w) <= 0.01 and abs(h - want_h) <= 0.01  # 쪽수 4쪽 차이 정도까지
        out("OK" if ok else "FAIL", f"표지: {w:.4f} x {h:.4f} in", f"{pages}쪽 {paper} 종이 기준 {want_w:.4f} x {want_h:.4f} in, 책등 {spine:.4f} in")
        if pages > 79:
            out("OK", f"표지: 책등 글자 넣을 수 있음 ({pages}쪽 > 79쪽). 넣는다면 책등 양쪽 0.0625in 안쪽에")
        else:
            out("OK", f"표지: 책등 글자 넣으면 안 됨 ({pages}쪽 ≤ 79쪽)")
    else:
        out("WARN", f"표지: {w:.4f} x {h:.4f} in (속지 쪽수를 몰라 크기를 맞춰 보지 못함, --interior 또는 --pages를 주세요)")
    check_fonts(pdf, "표지")
    check_images(pdf, "표지", bw=False)
    out("WARN", "표지: 바코드 자리(뒤표지 오른쪽 아래 2 x 1.2 in)에 글자가 없는지는 눈으로 확인")


def main():
    ap = argparse.ArgumentParser(description="KDP 종이책 인쇄 파일 검사")
    ap.add_argument("--interior", type=Path)
    ap.add_argument("--cover", type=Path)
    ap.add_argument("--pages", type=int, help="속지 없이 표지만 볼 때 쪽수")
    ap.add_argument("--trim", default="8.5x11")
    ap.add_argument("--paper", choices=PAPER, default="white")
    ap.add_argument("--bleed", action="store_true", help="속지가 재단 여백(bleed) 있음")
    a = ap.parse_args()
    if not (a.interior or a.cover):
        ap.error("--interior 또는 --cover 를 주세요")
    trim = tuple(float(x) for x in a.trim.lower().split("x"))
    pages = a.pages
    if a.interior:
        print(f"== 속지 {a.interior}")
        pages = check_interior(a.interior, trim, a.bleed)
    if a.cover:
        print(f"== 표지 {a.cover}")
        check_cover(a.cover, trim, pages, a.paper)
    f, wn = results.count("FAIL"), results.count("WARN")
    print(f"\n결과: FAIL {f}, WARN {wn}, OK {results.count('OK')}")
    sys.exit(1 if f else 0)


if __name__ == "__main__":
    main()
