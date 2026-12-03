"""Paints the anime-style eye texture used by fox3d.py (the whole image maps onto the eye's front)."""
from PIL import Image, ImageDraw, ImageFilter
W, H = 256, 320
im = Image.new("RGB", (W, H), (34, 16, 10))
# iris: dark top -> warm amber bottom
iris = Image.new("RGB", (W, H)); d = ImageDraw.Draw(iris)
stops = [(0, (40, 16, 8)), (0.45, (70, 26, 10)), (0.78, (160, 72, 24)), (1.0, (236, 150, 64))]
for y in range(H):
    t = y / (H - 1)
    for (a, ca), (b, cb) in zip(stops, stops[1:]):
        if t <= b:
            k = (t - a) / (b - a); c = tuple(int(ca[i] + (cb[i] - ca[i]) * k) for i in range(3)); break
    d.line([(0, y), (W, y)], fill=c)
mask = Image.new("L", (W, H)); ImageDraw.Draw(mask).ellipse((26, 30, W - 26, H - 18), fill=255)
im.paste(iris, (0, 0), mask.filter(ImageFilter.GaussianBlur(3)))
d = ImageDraw.Draw(im, "RGBA")
d.ellipse((78, 92, 178, 232), fill=(20, 7, 3, 235))                 # pupil
d.ellipse((-40, -150, W + 40, 120), fill=(20, 7, 3, 110))           # lid shadow
d.ellipse((60, 250, 196, 330), fill=(255, 205, 110, 90))            # bounce light
glow = Image.new("RGBA", (W, H)); g = ImageDraw.Draw(glow)
g.ellipse((44, 58, 128, 156), fill=(255, 255, 255, 255))            # big highlight
g.ellipse((160, 196, 196, 232), fill=(255, 255, 255, 255))          # small highlight
g.ellipse((70, 222, 88, 240), fill=(255, 255, 255, 210))            # sparkle
im.paste(glow, (0, 0), glow.filter(ImageFilter.GaussianBlur(1.2)))
im.save(__file__.rsplit("/", 1)[0] + "/fox_eye.png")
