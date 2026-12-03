"""Turns the 3-D concept renders into the other two looks: watercolour and pixel art.
python3 restyle.py SRC_DIR OUT_DIR   (reads <name>-soft.png / <name>-sticker.png, writes <name>-water.png / <name>-pixel.png)"""
import sys, random
from PIL import Image, ImageFilter, ImageChops, ImageEnhance, ImageOps

src, out = sys.argv[1], sys.argv[2]
NAMES = ["fox", "otter", "hedgehog", "squirrel"]

def paper(size, seed=3):
    rnd = random.Random(seed)
    w, h = size
    n = Image.new("L", (w // 4, h // 4))
    n.putdata([240 + rnd.randint(-6, 6) for _ in range(n.width * n.height)])
    n = n.resize(size, Image.BILINEAR).filter(ImageFilter.GaussianBlur(3))
    return Image.merge("RGB", (n, n.point(lambda v: v - 4), n.point(lambda v: v - 14)))

def watercolour(name):
    im = Image.open(f"{src}/{name}-soft.png").convert("RGBA")
    a = im.getchannel("A")
    rgb = Image.new("RGB", im.size, (255, 255, 255)); rgb.paste(im, mask=a)
    # pastel washes: flatten detail, lift and soften colour
    rgb = rgb.filter(ImageFilter.ModeFilter(7)).filter(ImageFilter.GaussianBlur(1.3))
    rgb = ImageEnhance.Color(rgb).enhance(1.45)
    rgb = Image.blend(rgb, Image.new("RGB", im.size, (255, 248, 238)), 0.08)
    # pigment pooling at the edges of each wash
    edges = rgb.convert("L").filter(ImageFilter.FIND_EDGES).filter(ImageFilter.GaussianBlur(1.6))
    edges = ImageOps.autocontrast(edges).point(lambda v: 255 - int(v * 0.45))
    rgb = ImageChops.multiply(rgb, Image.merge("RGB", (edges, edges, edges)))
    # paint bleeds a little past the shape, with a wobbly edge
    bleed = a.filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(5)).point(lambda v: 255 if v > 110 else int(v * 1.6))
    pap = paper(im.size)
    out_im = Image.composite(ImageChops.multiply(pap, rgb), pap, bleed)
    out_im.save(f"{out}/{name}-water.png")

def pixel(name, px=72):
    im = Image.open(f"{src}/{name}-soft.png").convert("RGBA")
    bbox = im.getchannel("A").getbbox()
    small = im.crop(bbox)
    s = px / max(small.size)
    small = small.resize((max(1, round(small.width * s)), max(1, round(small.height * s))), Image.BOX)
    a = small.getchannel("A").point(lambda v: 255 if v > 120 else 0)
    rgb = Image.new("RGB", small.size, (255, 255, 255)); rgb.paste(small, mask=a)
    rgb = ImageEnhance.Contrast(ImageEnhance.Color(rgb).enhance(1.5)).enhance(1.15)
    rgb = rgb.quantize(colors=20, method=Image.Quantize.MEDIANCUT).convert("RGB")
    # a one-pixel dark outline round the sprite
    grow = a.filter(ImageFilter.MaxFilter(3))
    outline = ImageChops.subtract(grow, a)
    sprite = Image.new("RGBA", small.size, (0, 0, 0, 0))
    sprite.paste(rgb, mask=a); sprite.paste((40, 28, 24, 255), mask=outline)
    canvas = Image.new("RGBA", (px + 8, px + 8), (0, 0, 0, 0))
    canvas.paste(sprite, ((canvas.width - sprite.width) // 2, canvas.height - sprite.height - 3), sprite)
    big = canvas.resize((canvas.width * 8, canvas.height * 8), Image.NEAREST)
    bg = Image.new("RGBA", big.size, (255, 255, 255, 255)); bg.alpha_composite(big)
    bg.convert("RGB").resize((640, 640), Image.NEAREST).save(f"{out}/{name}-pixel.png")

for n in NAMES:
    watercolour(n); pixel(n)
print("ok")
