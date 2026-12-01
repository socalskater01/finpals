"""Art for AURAS (water-effect upgrades) in the Upgrades shop.

Outputs:
  Assets/Resources/UI/fx_sparkle.png       9x9   the AURAS tab logo (a glinting star)
  Assets/Resources/UI/props_icon.png      11x7   the PROPS tab logo (a tiny saucer)
  Assets/Resources/UI/aura_reefglow.png   26x18  Reef Glow row icon (a mini glowing tank)
  Assets/Art/Auras/ReefGlow/reefglow_art.png 64x40 Reef Glow picture for the unlock window
  Assets/Art/Auras/white.png               4x4   plain white quad the aura shader draws on
"""
import math
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
UI = os.path.join(ROOT, "Assets", "Resources", "UI")
AUR = os.path.join(ROOT, "Assets", "Art", "Auras")
os.makedirs(UI, exist_ok=True)
os.makedirs(os.path.join(AUR, "ReefGlow"), exist_ok=True)

T = (0, 0, 0, 0)
WHITE = (255, 255, 255, 255)

BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3)) + (255,)


def sparkle():
    im = Image.new("RGBA", (9, 9), T)
    px = im.load()
    core, mid, dim = WHITE, (126, 200, 242, 255), (60, 110, 150, 255)
    for d, c in ((0, core), (1, core), (2, mid), (3, mid), (4, dim)):
        for (x, y) in ((4 + d, 4), (4 - d, 4), (4, 4 + d), (4, 4 - d)):
            px[x, y] = c
    for (x, y) in ((2, 2), (6, 2), (2, 6), (6, 6)):
        px[x, y] = dim
    im.save(os.path.join(UI, "fx_sparkle.png"))


def props_icon():
    rows = [
        "....ddd....",
        "...dDDDd...",
        ".mhhhhhhhm.",
        "mMMMMMMMMMm",
        ".mmgmmgmgm.",
        "...mmmmm...",
        "...........",
    ]
    pal = {"d": (78, 176, 150, 255), "D": (150, 236, 210, 255), "h": (255, 255, 255, 255),
           "M": (194, 207, 222, 255), "m": (120, 134, 156, 255), "g": (120, 255, 150, 255)}
    im = Image.new("RGBA", (11, 7), T)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch in pal:
                im.putpixel((x, y), pal[ch])
    im.save(os.path.join(UI, "props_icon.png"))


CORALS = {
    "branch": ["o.o.", "x.xo", ".xx.", ".x.."],
    "fan":    [".ooo.", "xxxxx", ".xxx.", "..x.."],
    "mound":  [".oo.", "xxxx"],
    "tall":   ["o..", "x.o", "xx.", ".x.", ".x."],
}
FISH_SMALL = [".yy.", "tyye", ".yy."]
FISH_BIG = ["..yy.", "t.yyy", "tyyye", "t.yyy", "..yy."]


def with_halo(im):
    """Pad by 1px and add a soft blue glow around the glass, like light spilling out."""
    w, h = im.size
    out = Image.new("RGBA", (w + 2, h + 2), T)
    px = out.load()
    for x in range(w + 2):
        for y in range(h + 2):
            if x in (0, w + 1) or y in (0, h + 1):
                corner = (x in (0, w + 1)) and (y in (0, h + 1))
                if not corner:
                    px[x, y] = (80, 160, 255, 150 if y == 0 else 95)
    out.alpha_composite(im, (1, 1))
    return out


def glowing_tank(w, h, fish, corals, rays):
    """A little aquarium lit by actinic blue light: glowing glass edges, bright surface,
    glowing sand, deep blue water."""
    im = Image.new("RGBA", (w, h), T)
    px = im.load()
    top_c, deep_c = (60, 140, 245), (12, 34, 128)
    sand_hi, sand_lo = (170, 215, 255), (96, 150, 240)
    sand_top = h - max(3, h // 7)
    for y in range(h):
        for x in range(w):
            v = y / (h - 1)
            # water: dithered vertical gradient
            b = BAYER[y % 4][x % 4] / 16.0
            steps = 5
            q = min(steps - 1, int(v * steps + (b - 0.5) * 0.9))
            c = lerp(top_c, deep_c, max(0, q) / (steps - 1))
            # soft light rays, slanting down from the surface
            if rays:
                s = x + y * 0.45
                if (s % 14) < 3 and v < 0.75 and b < (0.75 - v) * 0.8:
                    c = lerp(c, (140, 190, 255), 0.35)
            px[x, y] = c
    # sand, bumpy and glowing
    for x in range(w):
        bump = 1 if (x * 7) % 5 < 2 else 0
        for y in range(sand_top - bump, h):
            px[x, y] = sand_hi if y <= sand_top - bump + 0 else sand_lo
    # corals on the sand (templates, bottom row sits on the sand)
    for (cx, col, kind) in corals:
        shape = CORALS[kind]
        hi = lerp(col[:3], (255, 255, 255), 0.35)
        for r, row in enumerate(shape):
            yy = sand_top - len(shape) + r
            for c, ch in enumerate(row):
                xx = cx - len(row) // 2 + c
                if ch != "." and 0 <= xx < w and 0 <= yy < h:
                    px[xx, yy] = hi if ch == "o" else col
    # fish, facing right
    for (fx, fy, col, big) in fish:
        shape = FISH_BIG if big else FISH_SMALL
        shade = lerp(col[:3], (0, 0, 0), 0.3)
        for r, row in enumerate(shape):
            for c, ch in enumerate(row):
                xx, yy = fx + c, fy - len(shape) // 2 + r
                if ch == "y": px[xx, yy] = col
                elif ch == "t": px[xx, yy] = shade
                elif ch == "e": px[xx, yy] = (20, 20, 40, 255)
    # glowing glass: bright outline, lighter band just inside, bright surface line
    edge, inner = (150, 232, 255, 255), (88, 170, 250, 255)
    for x in range(w):
        for y in range(h):
            d = min(x, y, w - 1 - x, h - 1 - y)
            if d == 0:
                px[x, y] = edge
            elif d == 1 and BAYER[y % 4][x % 4] < 9:
                px[x, y] = lerp(px[x, y][:3], inner[:3], 0.6)
    surf = 2 if h > 20 else 1
    for x in range(1, w - 1):
        px[x, surf] = (220, 245, 255, 255) if (x % 5) else WHITE
        px[x, 0] = WHITE
    return im


def reefglow_icon():
    im = glowing_tank(24, 16, fish=[(9, 7, (255, 218, 40, 255), False)],
                      corals=[(5, (226, 92, 206, 255), "branch"), (18, (170, 100, 255, 255), "mound")], rays=False)
    # sparkle in the corner: it's an effect
    px = im.load()
    for (x, y) in ((19, 4), (18, 5), (19, 5), (20, 5), (19, 6)):
        px[x, y] = WHITE
    with_halo(im).save(os.path.join(UI, "aura_reefglow.png"))


def reefglow_art():
    im = glowing_tank(62, 38, fish=[(16, 15, (255, 218, 40, 255), True), (40, 23, (255, 140, 60, 255), False)],
                      corals=[(7, (226, 92, 206, 255), "tall"), (14, (120, 230, 170, 255), "mound"),
                              (28, (170, 100, 255, 255), "fan"), (47, (255, 120, 180, 255), "branch"),
                              (55, (120, 200, 255, 255), "tall")], rays=True)
    px = im.load()
    for (cx, cy) in ((52, 8), (31, 11)):
        for (dx, dy) in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
            px[cx + dx, cy + dy] = WHITE
        for (dx, dy) in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            px[cx + dx, cy + dy] = (126, 200, 242, 255)
    with_halo(im).save(os.path.join(AUR, "ReefGlow", "reefglow_art.png"))


def white():
    Image.new("RGBA", (4, 4), WHITE).save(os.path.join(AUR, "white.png"))


if __name__ == "__main__":
    sparkle()
    props_icon()
    reefglow_icon()
    reefglow_art()
    white()
    print("aura art written")


# ======================================================================= Glowtide & Aurora (added)
def _tank(w, h, top, deep):
    im = np.zeros((h, w, 4), np.uint8)
    for y in range(h):
        for x in range(w):
            v = y / (h - 1)
            q = min(3, int(v * 4 + (BAYER[y % 4][x % 4] / 16.0 - 0.5) * 0.9))
            im[y, x] = lerp(top, deep, max(0, q) / 3)
    return im


def _frame(im, edge, glow):
    h, w = im.shape[:2]
    for x in range(w):
        for y in range(h):
            if min(x, y, w - 1 - x, h - 1 - y) == 0:
                im[y, x] = edge
    out = np.zeros((h + 2, w + 2, 4), np.uint8)
    for x in range(w + 2):
        for y in range(h + 2):
            if (x in (0, w + 1)) != (y in (0, h + 1)):
                out[y, x] = glow
    out[1:h + 1, 1:w + 1] = im
    return out


def glowtide(w, h, path):
    im = _tank(w, h, (10, 34, 60), (4, 10, 30))
    rng = np.random.RandomState(3)
    for _ in range(max(6, w * h // 60)):                        # plankton
        x, y = rng.randint(1, w - 1), rng.randint(1, h - 1)
        im[y, x] = (120, 255, 220, 255)
    fy = h // 2
    fx = int(w * 0.62)
    for x in range(2, fx - 2):                                  # the glowing trail
        y = int(round(fy + 1.6 * math.sin(x * 0.5)))
        a = x / fx
        im[y, x] = lerp((40, 120, 140), (150, 255, 230), a)
    for (dx, dy) in ((0, 0), (1, 0), (2, 0), (1, -1), (1, 1), (-1, -1), (-1, 1), (3, 0)):   # a little dark fish
        if 0 <= fy + dy < h and 0 <= fx + dx < w:
            im[fy + dy, fx + dx] = (70, 150, 160, 255)
    im[fy, fx + 3] = (200, 255, 240, 255)
    out = _frame(im, (120, 255, 220, 255), (60, 220, 200, 130))
    Image.fromarray(out).save(path)


def aurora(w, h, path):
    im = _tank(w, h, (12, 44, 56), (6, 16, 34))
    for x in range(1, w - 1):
        top = int(round(2 + 1.5 * math.sin(x * 0.45) + 0.8 * math.sin(x * 1.1)))
        streak = 0.55 + 0.45 * math.sin(x * 1.3)
        length = int(h * (0.45 + 0.2 * math.sin(x * 0.3)))
        for y in range(max(1, top), min(h - 1, top + length)):
            f = (y - top) / max(length, 1)
            k = streak * (1 - f)
            if k < 0.18 or BAYER[y % 4][x % 4] / 16.0 > k * 1.6:
                continue
            base = lerp((90, 255, 150), (170, 90, 255), f)
            im[y, x] = lerp(im[y, x][:3], base[:3], min(1, k * 1.4))
    out = _frame(im, (140, 255, 190, 255), (120, 200, 255, 130))
    Image.fromarray(out).save(path)


if __name__ == "__main__":
    os.makedirs(os.path.join(AUR, "Glowtide"), exist_ok=True)
    os.makedirs(os.path.join(AUR, "Aurora"), exist_ok=True)
    glowtide(24, 16, os.path.join(UI, "aura_glowtide.png"))
    glowtide(62, 38, os.path.join(AUR, "Glowtide", "glowtide_art.png"))
    aurora(24, 16, os.path.join(UI, "aura_aurora.png"))
    aurora(62, 38, os.path.join(AUR, "Aurora", "aurora_art.png"))
    print("glowtide + aurora art written")
