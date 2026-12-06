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
            im[y, x] = lerp(tuple(map(int, im[y, x][:3])), base[:3], min(1, k * 1.4))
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


# ================================================== ULTRA-RARE auras (added 2026-12-05)
# Abyss Lantern, Prism Tide, Sunken Sunset, Starfall: shop icons (24x16 -> 26x18 with the glow
# frame) and unlock-window pictures (62x38 -> 64x40).  python aura_art.py
def _disc(im, cx, cy, r, col, halo=None):
    h, w = im.shape[:2]
    for y in range(max(0, cy - r - 2), min(h, cy + r + 3)):
        for x in range(max(0, cx - r - 2), min(w, cx + r + 3)):
            d = math.hypot(x - cx, y - cy)
            if d <= r:
                im[y, x] = col
            elif halo is not None and d <= r + 1.6 and BAYER[y % 4][x % 4] < 9:
                im[y, x] = lerp(tuple(map(int, im[y, x][:3])), halo[:3], 0.6)


def abyss_lantern(w, h, path):
    im = _tank(w, h, (8, 22, 42), (2, 4, 14))
    rng = np.random.RandomState(7)
    for i in range(max(3, w // 12)):                            # glowing lantern orbs, rising
        x, y = rng.randint(3, w - 3), rng.randint(3, h - 3)
        col = (130, 255, 240, 255) if i % 3 else (200, 150, 255, 255)
        _disc(im, x, y, 1 if w < 40 else 2, col, halo=(40, 140, 170))
        im[y, x] = (255, 255, 255, 255)
    yb = int(h * 0.72)                                          # a bioluminescent wave rolling up
    for x in range(1, w - 1):
        y = int(round(yb + 1.2 * math.sin(x * 0.35)))
        if 0 < y < h - 1:
            im[y, x] = (90, 200, 255, 255) if x % 3 else (210, 160, 255, 255)
    Image.fromarray(_frame(im, (110, 240, 255, 255), (90, 120, 255, 140))).save(path)


def _hue(t):
    r, g, b = [int(255 * (0.5 + 0.5 * math.cos(6.2832 * (t + o)))) for o in (0.0, 0.33, 0.67)]
    return (r, g, b, 255)


def prism_tide(w, h, path):
    im = _tank(w, h, (30, 90, 110), (10, 40, 70))
    for x in range(1, w - 1):                                   # rainbow beams slanting down
        for y in range(1, h - 1):
            s = x + y * 0.6
            band = s % 11
            if band < 2.2 and BAYER[y % 4][x % 4] / 16.0 < 1.0 - y / h:
                im[y, x] = lerp(tuple(map(int, im[y, x][:3])), _hue(s / 40.0)[:3], 0.7)
    for (cx, cy) in ((w // 3, h // 2), (int(w * 0.75), h // 3)):   # prism glints
        for (dx, dy) in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
            if 0 < cx + dx < w - 1 and 0 < cy + dy < h - 1:
                im[cy + dy, cx + dx] = (255, 255, 255, 255)
    Image.fromarray(_frame(im, (255, 255, 255, 255), (255, 150, 220, 130))).save(path)


def sunken_sunset(w, h, path):
    im = np.zeros((h, w, 4), np.uint8)
    for y in range(h):
        for x in range(w):
            v = y / (h - 1)
            q = min(4, int(v * 5 + (BAYER[y % 4][x % 4] / 16.0 - 0.5) * 0.9))
            stops = [(255, 170, 90), (240, 110, 90), (170, 70, 110), (90, 40, 100), (40, 20, 60)]
            im[y, x] = stops[max(0, q)] + (255,)
    sx, sy = int(w * 0.68), 1
    for x in range(1, w - 1):                                   # god rays fanning from the sun
        for y in range(1, h - 1):
            a = math.atan2(y - sy, x - sx)
            if math.sin(a * 14) > 0.55 and BAYER[y % 4][x % 4] / 16.0 < 0.8 - y / h:
                im[y, x] = lerp(tuple(map(int, im[y, x][:3])), (255, 220, 140), 0.45)
    _disc(im, sx, sy + 1, 2 if w < 40 else 4, (255, 240, 180, 255), halo=(255, 200, 110))
    rng = np.random.RandomState(5)
    for _ in range(max(4, w * h // 90)):                        # golden dust
        x, y = rng.randint(1, w - 1), rng.randint(h // 3, h - 1)
        im[y, x] = (255, 214, 120, 255)
    Image.fromarray(_frame(im, (255, 214, 140, 255), (255, 140, 90, 140))).save(path)


def starfall(w, h, path):
    im = _tank(w, h, (30, 16, 60), (6, 4, 22))
    for y in range(1, h - 1):                                   # nebula clouds
        for x in range(1, w - 1):
            n = math.sin(x * 0.21 + math.sin(y * 0.3) * 1.5) + math.sin(y * 0.27 - x * 0.08)
            if n > 0.9 and BAYER[y % 4][x % 4] / 16.0 < (n - 0.9):
                im[y, x] = lerp(tuple(map(int, im[y, x][:3])), (190, 80, 200) if x < w / 2 else (70, 140, 230), 0.55)
    rng = np.random.RandomState(11)
    for _ in range(max(6, w * h // 50)):                        # stars
        x, y = rng.randint(1, w - 1), rng.randint(1, h - 1)
        im[y, x] = (255, 255, 255, 255) if rng.rand() < 0.4 else (190, 200, 255, 255)
    x0, y0, n = int(w * 0.78), 2, max(5, w // 6)                # a shooting star
    for i in range(n):
        x, y = x0 - i, y0 + i // 2
        if 0 < x < w - 1 and 0 < y < h - 1:
            im[y, x] = lerp((255, 255, 255), (120, 110, 220), i / n)
    Image.fromarray(_frame(im, (220, 200, 255, 255), (170, 110, 255, 140))).save(path)


ULTRA = [("AbyssLantern", "abysslantern", abyss_lantern), ("PrismTide", "prismtide", prism_tide),
         ("SunkenSunset", "sunkensunset", sunken_sunset), ("Starfall", "starfall", starfall)]

if __name__ == "__main__":
    for folder, key, fn in ULTRA:
        os.makedirs(os.path.join(AUR, folder), exist_ok=True)
        fn(24, 16, os.path.join(UI, "aura_" + key + ".png"))
        fn(62, 38, os.path.join(AUR, folder, key + "_art.png"))
    print("ultra-rare aura art written")
