"""발렌타인 cozy · bold & easy 컬러링북 선화 만들기 (Gemini 이미지).

쓰는 법: python3 gen_pages.py <출력 폴더> [페이지 번호 ...]
- 키는 코드에 없음: 프록시가 generativelanguage.googleapis.com 요청에 넣어 줌
- 원본(raw_*.png)과 흑백으로 정리한 페이지(page_*.png)를 함께 저장
"""
import base64
import json
import sys
import urllib.request
from pathlib import Path

from PIL import Image, ImageOps

MODEL = "gemini-3-pro-image"
URL = f"https://generativelanguage.googleapis.com/v1beta/models/{MODEL}:generateContent"

STYLE = (
    "Black and white coloring book page for adults and teens, 'bold and easy' cozy style. "
    "Thick, clean, uniform black outlines (about 4-6 px at this size), closed shapes, "
    "large simple areas to color, no shading, no gray, no hatching, no gradients, no filled black areas, "
    "pure white background, no border frame, no text, no letters, no signature, no watermark. "
    "Cute rounded characters with two simple oval eyes and gentle smiles, friendly and wholesome. "
    "Centered composition that fills a portrait page with a little white margin. "
    "Original design, not in the style of any specific brand or artist."
)

PAGES = {
    1: "Two otters holding paws, floating on their backs in a calm pond, a heart-shaped balloon tied to one otter, a few lily pads and small hearts around.",
    2: "A cozy cafe table with a big mug of latte with heart latte art, a slice of strawberry cake, macarons on a small plate, a little vase with tulips, and a window with heart-shaped curtains behind.",
    3: "A chubby cat sitting inside a giant teacup, holding a heart-shaped cookie, with sugar cubes, a teapot and floating hearts around.",
    4: "Two teddy bears sharing a heart-shaped box of chocolates on a picnic blanket, a basket and a few daisies nearby.",
    5: "A cute mailbox overflowing with love letters with heart stickers, little birds carrying envelopes, flowers growing around the post.",
}


def generate(prompt: str) -> bytes:
    body = {
        "contents": [{"parts": [{"text": f"{STYLE}\n\nScene: {prompt}"}]}],
        "generationConfig": {
            "responseModalities": ["IMAGE"],
            "imageConfig": {"aspectRatio": "3:4"},
        },
    }
    req = urllib.request.Request(
        URL,
        data=json.dumps(body).encode(),
        headers={"Content-Type": "application/json", "x-goog-api-key": "dummy"},
    )
    with urllib.request.urlopen(req, timeout=300) as r:
        data = json.load(r)
    for part in data["candidates"][0]["content"]["parts"]:
        inline = part.get("inlineData") or part.get("inline_data")
        if inline:
            return base64.b64decode(inline["data"])
    raise RuntimeError(f"그림이 없음: {json.dumps(data)[:300]}")


def clean(src: Path, dst: Path) -> None:
    """회색을 없애고 순수 흑백 선화로. 인쇄에서 회색이 지저분하게 나오지 않게."""
    im = ImageOps.grayscale(Image.open(src))
    bw = im.point(lambda v: 0 if v < 140 else 255, mode="1")
    bw.convert("L").save(dst)


def main() -> None:
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    nums = [int(a) for a in sys.argv[2:]] or list(PAGES)
    for n in nums:
        raw = out / f"raw_{n:02d}.png"
        raw.write_bytes(generate(PAGES[n]))
        clean(raw, out / f"page_{n:02d}.png")
        print("done", n, flush=True)


if __name__ == "__main__":
    main()
