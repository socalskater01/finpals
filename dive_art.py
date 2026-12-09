"""DIVES art, drawn with the shared FINPALS painter (pixel_painter.py) on the 1x grid.

  Assets/Resources/UI/dive_helmet.png      corner-bubble tool icon: DIVES (a brass diving helmet + bubbles)
  Assets/Resources/UI/sea_glass.png        a piece of frosted sea glass (dive currency)
  Assets/Resources/UI/map_piece.png        a torn scrap of treasure map (icon)
  Assets/Resources/Dive/map_0..3.png       the four quarters of the treasure map (top-left, top-right,
                                           bottom-left, bottom-right) - the DIVES screen lays them out
                                           together and darkens the ones you haven't found
  Assets/Resources/Dive/zone_0..4.png      dive-spot badges: Kelp Forest, Twilight Reef, The Abyss,
                                           The Trench, Sunken Wreck (treasure dive)
  Assets/Resources/Dive/dive_egg_0..2.png  a DEEP-SEA EGG (dark plum shell, glowing teal spots): whole,
                                           cracked, cracking wide

Every file is 4 file px per art px (128 PPU). Run:  python dive_art.py
"""
import os

import numpy as np
from PIL import Image

from pixel_painter import INK, RAMPS, Painter, to_screen

ROOT = os.path.dirname(os.path.abspath(__file__))


def save(img, rel):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(to_screen(img, 4).astype(np.uint8), "RGBA").save(path)
    print("wrote", rel)


def dot(p, cx, cy, r, color, only=None):
    m = (p.X - cx) ** 2 + (p.Y - cy) ** 2 <= r * r
    if only is not None: m &= only
    p.mark(m, color=color)
    return m


# ---------------------------------------------------------------- icons
def helmet():
    """14x14: a round brass diving helmet with a glass port, and two bubbles rising."""
    p = Painter(14, 14)
    p.poly("gold", [(2.0, 11.0), (12.0, 11.0), (12.6, 13.4), (1.4, 13.4)], lit=0.6)   # collar
    p.ellipse("gold", 7.0, 7.4, 5.0, 4.9, dome=0.8)                                  # dome
    dome = p.mat == "gold"
    p.ellipse("blue", 7.3, 7.6, 2.5, 2.4, dome=0.4)                                  # face port
    port = p.mat == "blue"
    p.mark(port & (p.X < 6.6) & (p.Y < 7.0), color=RAMPS["blue"][3])
    for cx, cy in ((3.0, 7.4), (11.4, 7.4), (7.2, 3.0)):                             # bolts
        dot(p, cx, cy, 0.6, RAMPS["gold"][0], only=dome)
    p.ellipse("blue", 12.2, 2.0, 1.1, 1.1, dome=0.3)
    p.ellipse("blue", 10.4, 0.9, 0.7, 0.7, dome=0.3)
    return p.finish(bands=(0.08, 0.35, 0.75))


def sea_glass():
    """9x9: a rounded chip of frosted green sea glass with a soft shine."""
    p = Painter(9, 9)
    p.poly("glow", [(1.4, 4.0), (3.6, 1.4), (7.2, 2.0), (7.8, 5.6), (5.2, 7.8), (2.0, 7.0)], lit=0.6)
    g = p.mat == "glow"
    p.mark(g & (p.X + p.Y < 6.2), color=RAMPS["glow"][3])
    p.mark(g & (np.abs(p.X - 3.6) < 0.6) & (np.abs(p.Y - 3.4) < 0.6), color=(250, 255, 250))
    return p.finish(bands=(0.15, 0.45, 0.8))


def lock():
    """8x9: a little brass padlock for locked dive slots."""
    p = Painter(8, 9)
    p.tube("stone", [(2.2, 4.4), (2.2, 2.0), (4.0, 0.9), (5.8, 2.0), (5.8, 4.4)], 0.55, 0.55)
    p.poly("gold", [(0.8, 4.0), (7.2, 4.0), (7.2, 8.6), (0.8, 8.6)], lit=0.6)
    body = p.mat == "gold"
    p.mark(body & (np.abs(p.X - 4.0) < 0.6) & (p.Y > 5.4) & (p.Y < 7.6), color=INK)
    return p.finish(bands=(0.08, 0.35, 0.75))


def egg_icon():
    """7x9: a tiny deep-sea egg for loot rows."""
    p = Painter(7, 9)
    p.ellipse("plum", 3.5, 4.8, 3.0, 3.9, dome=0.5)
    shell = p.mat == "plum"
    for cx, cy in ((2.4, 3.6), (4.6, 5.8), (2.8, 6.8)):
        dot(p, cx, cy, 0.55, RAMPS["glow"][3], only=shell)
    return p.finish(bands=(0.08, 0.35, 0.75))


def map_piece():
    """9x9: a torn scrap of old map with a red dashed path."""
    p = Painter(9, 9)
    p.poly("straw", [(1.0, 1.6), (4.0, 0.8), (8.2, 1.4), (7.6, 4.2), (8.4, 7.8), (4.6, 8.2), (1.2, 7.6), (1.8, 4.4)], lit=0.7)
    m = p.mat == "straw"
    for x, y in ((2.5, 6.5), (3.5, 5.5), (4.5, 4.5), (5.5, 3.5)):
        dot(p, x, y, 0.45, RAMPS["orange"][1], only=m)
    p.line([(5.6, 2.2), (7.0, 3.6)], 0.8, color=RAMPS["orange"][1], only=m)
    p.line([(7.0, 2.2), (5.6, 3.6)], 0.8, color=RAMPS["orange"][1], only=m)
    return p.finish(bands=(0.08, 0.35, 0.75))


# ---------------------------------------------------------------- the treasure map (4 quarters)
def treasure_map():
    """28x20 parchment: an island, a dashed path, waves and an X; returned in 4 quarters."""
    W, H = 28, 20
    p = Painter(W, H)
    p.poly("straw", [(0.6, 1.2), (14, 0.4), (27.4, 1.0), (27.0, 10), (27.6, 19.2), (14, 19.6), (0.4, 19.0), (1.0, 10)], lit=0.75)
    paper = p.mat == "straw"
    # sea, island, palm
    for y0 in (4.0, 15.0):
        for x0 in range(3, 26, 6):
            p.line([(x0, y0), (x0 + 1.4, y0 - 1.0), (x0 + 2.8, y0)], 0.7, color=RAMPS["blue"][1], only=paper)
    isl = ((p.X - 15.5) / 6.5) ** 2 + ((p.Y - 10.5) / 3.6) ** 2 <= 1
    p.mark(isl & paper, color=RAMPS["green"][2])
    p.mark(isl & paper & (p.Y > 11.6), color=RAMPS["straw"][3])
    p.line([(13.0, 9.6), (13.6, 6.4)], 0.8, color=RAMPS["brown"][2], only=paper)
    for dx, dy in ((-1.6, 0.6), (1.6, 0.6), (0.0, -0.6)):
        p.line([(13.6, 6.4), (13.6 + dx, 6.4 + dy)], 0.8, color=RAMPS["green"][1], only=paper)
    # dashed path from the corner to the X
    for t in np.linspace(0, 1, 9):
        x, y = 4.0 + 13.5 * t, 17.0 - 7.0 * t + np.sin(t * 6) * 1.2
        if int(t * 8) % 2 == 0: dot(p, x, y, 0.5, RAMPS["orange"][0], only=paper)
    p.line([(17.2, 9.2), (19.4, 11.4)], 1.0, color=RAMPS["orange"][1], only=paper)
    p.line([(19.4, 9.2), (17.2, 11.4)], 1.0, color=RAMPS["orange"][1], only=paper)
    # compass rose in the corner
    p.line([(23.5, 3.0), (23.5, 7.0)], 0.7, color=RAMPS["brown"][1], only=paper)
    p.line([(21.5, 5.0), (25.5, 5.0)], 0.7, color=RAMPS["brown"][1], only=paper)
    img = p.finish(bands=(0.06, 0.32, 0.72))
    hw, hh = W // 2, H // 2
    return [img[:hh, :hw], img[:hh, hw:], img[hh:, :hw], img[hh:, hw:]]


# ---------------------------------------------------------------- dive-spot badges (13x13 round)
def badge(bg):
    p = Painter(13, 13)
    p.ellipse(bg, 6.5, 6.5, 6.0, 6.0, dome=0.5)
    return p, p.mat == bg


def zone_kelp():
    p, disc = badge("teal")
    for x0, sway in ((3.5, 0.8), (6.5, -0.8), (9.5, 0.6)):
        p.tube("green", [(x0, 12.5), (x0 + sway, 8.5), (x0 - sway, 4.5), (x0, 2.0)], 0.8, 0.6)
    return p.finish(bands=(0.08, 0.35, 0.75))


def zone_twilight():
    p, disc = badge("blue")
    p.tube("pink", [(6.5, 12.4), (6.5, 7.5), (4.0, 4.0)], 0.9, 0.6)
    p.tube("pink", [(6.5, 8.5), (9.4, 4.6)], 0.7, 0.5)
    p.tube("magenta", [(3.0, 12.4), (2.6, 9.6)], 0.7, 0.5)
    dot(p, 9.6, 9.4, 0.5, RAMPS["gold"][3], only=disc)
    return p.finish(bands=(0.08, 0.35, 0.75))


def zone_abyss():
    p, disc = badge("plum")
    p.tube("mauve", [(3.2, 9.6), (4.0, 4.6), (6.6, 2.8), (8.6, 4.2)], 0.6, 0.5)     # a lure stalk
    p.ellipse("glow", 8.8, 5.6, 1.7, 1.7, dome=0.3)                               # the glowing bulb
    for x, y in ((6.2, 10.2), (9.6, 9.4)):
        p.ellipse("glow", x, y, 0.7, 0.7, dome=0.2)
    return p.finish(bands=(0.08, 0.35, 0.75))


def zone_trench():
    p, disc = badge("stone")
    crack = (np.abs(p.X - 6.5 - np.sin(p.Y * 0.9) * 1.2) < 1.3) & disc
    p.mark(crack, color=INK)
    dot(p, 6.5, 10.5, 0.7, RAMPS["pink"][3], only=crack)
    return p.finish(bands=(0.08, 0.35, 0.75))


def zone_wreck():
    p, disc = badge("blue")
    p.poly("brown", [(2.0, 7.5), (11.0, 7.5), (9.6, 10.6), (3.4, 10.6)], lit=0.6)
    p.line([(6.5, 7.5), (6.5, 2.4)], 0.8, color=RAMPS["brown"][1], only=disc)
    p.poly("cream", [(6.8, 2.6), (10.0, 6.6), (6.8, 6.6)], lit=0.7)
    dot(p, 4.5, 11.6, 0.6, RAMPS["gold"][3], only=disc)
    dot(p, 8.6, 11.8, 0.6, RAMPS["gold"][3], only=disc)
    return p.finish(bands=(0.08, 0.35, 0.75))


# ---------------------------------------------------------------- the deep-sea egg
def egg(stage):
    W, H = 16, 19
    p = Painter(W, H)
    p.ellipse("plum", 8.0, 10.4, 6.4, 7.9, dome=0.5)
    shell = p.mat == "plum"
    for cx, cy, r in [(5.2, 7.0, 1.2), (10.6, 5.6, 0.9), (11.2, 11.4, 1.3), (5.0, 13.8, 1.0), (8.6, 15.6, 0.8), (8.0, 9.8, 0.7)]:
        dot(p, cx, cy, r, RAMPS["glow"][2], only=shell)
        dot(p, cx - 0.3, cy - 0.3, r * 0.45, RAMPS["glow"][3], only=shell)
    if stage >= 1:
        pts = [(3.0, 8.4), (5.0, 6.6), (6.6, 8.6), (8.4, 6.4), (10.2, 8.6), (12.0, 6.8), (13.4, 8.2)]
        if stage >= 2:
            pts = [(2.2, 9.0), (4.4, 6.0), (6.4, 8.8), (8.2, 5.6), (10.4, 8.8), (12.2, 6.0), (14.0, 8.8)]
        p.line(pts, 0.9, color=INK, only=shell)
    img = p.finish(bands=(0.06, 0.32, 0.72))
    if stage >= 2:                                   # glow peeking out of the crack
        ys, xs = np.nonzero(img[..., 3] > 0)
        for y, x in zip(ys, xs):
            if tuple(img[y, x, :3]) == INK and 5 <= y <= 9 and 3 <= x <= 13 and (x + y) % 3 == 0:
                img[y, x, :3] = RAMPS["glow"][3]
    return img


def main():
    save(helmet(), "Assets/Resources/UI/dive_helmet.png")
    save(sea_glass(), "Assets/Resources/UI/sea_glass.png")
    save(map_piece(), "Assets/Resources/UI/map_piece.png")
    save(lock(), "Assets/Resources/Dive/lock.png")
    save(egg_icon(), "Assets/Resources/Dive/egg_icon.png")
    for i, q in enumerate(treasure_map()):
        save(q, f"Assets/Resources/Dive/map_{i}.png")
    for i, f in enumerate((zone_kelp, zone_twilight, zone_abyss, zone_trench, zone_wreck)):
        save(f(), f"Assets/Resources/Dive/zone_{i}.png")
    for i in range(3):
        save(egg(i), f"Assets/Resources/Dive/dive_egg_{i}.png")


if __name__ == "__main__":
    main()
