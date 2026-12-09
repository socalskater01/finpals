"""THE REEF + FRIENDS art, drawn with the shared FINPALS painter (pixel_painter.py) on the 1x grid.

  Assets/Resources/Friends/gift_egg_0..2.png  a friend's GIFT EGG: whole, cracked, cracking wide
  Assets/Resources/UI/reef_coral.png          corner-bubble tool icon: THE REEF (coral + photo)
  Assets/Resources/UI/friends_fish.png        corner-bubble tool icon: FRIENDS (two fish + heart)
  Assets/Resources/UI/page_arrow.png          REEF page arrow: a rounded sea-glass chevron (points right;
                                              the left one is the same sprite flipped in code)

Every file is 4 file px per art px (128 PPU, like the rest of the 1x art). Run:  python friends_art.py
"""
import os
import numpy as np
from PIL import Image
from pixel_painter import Painter, RAMPS, INK, WHITE, to_screen

ROOT = os.path.dirname(os.path.abspath(__file__))


def save(img, rel):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(to_screen(img, 4).astype(np.uint8), "RGBA").save(path)
    print("wrote", rel)


def egg(stage):
    """a cream egg with pink spots and a teal ribbon band; stage 1/2 add a zig-zag crack."""
    W, H = 16, 19
    p = Painter(W, H)
    p.ellipse("cream", 8.0, 10.4, 6.4, 7.9, dome=0.5)
    shell = p.mat == "cream"
    # pink spots
    for cx, cy, r in [(5.2, 7.0, 1.3), (10.6, 5.6, 1.0), (11.2, 11.4, 1.4), (5.0, 13.8, 1.1), (8.6, 15.6, 0.9)]:
        m = ((p.X - cx) ** 2 + (p.Y - cy) ** 2 <= r * r) & shell
        p.mark(m, color=RAMPS["pink"][2])
        p.mark(m & (p.Y < cy), color=RAMPS["pink"][3])
    # ribbon band across the middle
    band = (np.abs(p.Y - 10.2) <= 1.1) & shell
    p.mark(band, color=RAMPS["teal"][2])
    p.mark(band & (p.Y < 9.6), color=RAMPS["teal"][3])
    if stage >= 1:
        pts = [(3.0, 8.4), (5.0, 6.6), (6.6, 8.6), (8.4, 6.4), (10.2, 8.6), (12.0, 6.8), (13.4, 8.2)]
        if stage >= 2:
            pts = [(2.2, 9.0), (4.4, 6.0), (6.4, 8.8), (8.2, 5.6), (10.4, 8.8), (12.2, 6.0), (14.0, 8.8)]
        p.line(pts, 0.9, color=INK, only=shell)
    img = p.finish(bands=(0.06, 0.32, 0.72))
    if stage >= 2:                                   # light peeking out of the crack
        a = img[..., 3] > 0
        ys, xs = np.nonzero(a)
        for y, x in zip(ys, xs):
            if tuple(img[y, x, :3]) == INK and 5 <= y <= 9 and 3 <= x <= 13 and (x + y) % 3 == 0:
                img[y, x, :3] = RAMPS["gold"][3]
    return img


def reef_icon():
    """14x14: a little photo card with a coral branch growing over it."""
    p = Painter(14, 14)
    p.poly("cream", [(1.5, 3.0), (11.5, 2.0), (12.5, 11.5), (2.5, 12.5)], lit=0.75)
    card = p.mat == "cream"
    inner = card & (p.X > 3.2) & (p.X < 11.0) & (p.Y > 4.2) & (p.Y < 9.6)
    p.mark(inner, color=RAMPS["blue"][2])
    p.mark(inner & (p.Y > 8.0), color=RAMPS["straw"][2])
    p.mark(inner & (np.abs(p.X - 6.2) + np.abs(p.Y - 6.4) <= 1.2), color=RAMPS["orange"][2])   # a fish in the photo
    p.tube("pink", [(10.5, 13.5), (11.0, 9.5), (12.6, 7.0)], 1.0, 0.7)
    p.tube("pink", [(11.0, 10.5), (9.4, 8.6)], 0.7, 0.6)
    return p.finish(bands=(0.08, 0.35, 0.75))


def page_arrow():
    """10x13: a fat rounded chevron pointing right, light blue lit from the top."""
    p = Painter(10, 13)
    p.tube("blue", [(2.6, 2.6), (7.2, 6.5), (2.6, 10.4)], 1.5)
    return p.finish(bands=(0.2, 0.55, 0.85))


def friends_icon():
    """14x14: two fish nose to nose with a heart above."""
    p = Painter(14, 14)
    p.poly("orange", [(2.0, 9.6), (0.2, 7.0), (0.2, 12.4)], lit=0.7)
    p.ellipse("orange", 4.6, 9.6, 3.0, 2.8)
    p.poly("teal", [(12.0, 9.6), (13.8, 7.0), (13.8, 12.4)], lit=0.7)
    p.ellipse("teal", 9.4, 9.6, 3.0, 2.8)
    p.eye(5.8, 8.8, 0.6)
    p.eye(8.2, 8.8, 0.6)
    img = p.finish(bands=(0.08, 0.35, 0.75))
    heart = [".##.##.", "#######", "#######", ".#####.", "..###.."]
    for r, row in enumerate(heart):
        for c, ch in enumerate(row):
            if ch == "#":
                img[r, 3 + c, :3] = RAMPS["pink"][2] if r > 0 else RAMPS["pink"][3]
                img[r, 3 + c, 3] = 255
    return img


if __name__ == "__main__":
    for s in range(3):
        save(egg(s), "Assets/Resources/Friends/gift_egg_%d.png" % s)
    save(reef_icon(), "Assets/Resources/UI/reef_coral.png")
    save(friends_icon(), "Assets/Resources/UI/friends_fish.png")
    save(page_arrow(), "Assets/Resources/UI/page_arrow.png")
