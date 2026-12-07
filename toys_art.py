"""Art for OLIVE's rare / ultra rare / mythic FISH TOYS (pixel art, 32 PPU, bottom-centre pivot).

  Assets/Resources/Care/toy_<id>[_n].png   the toy in the tank (+ animation frames)
  Assets/Resources/Care/fx_*.png           effects: bubble ring, light fleck, star, crown
  Assets/Resources/UI/olive_toy_<id>.png   Olive's shop card picture
  Assets/Art/Care/toy_<id>_art.png         big shop picture (62 x 38)

The pixel positions the fish aim for are printed at the end (POINTS) - ToyPrefabBuilder uses the
same numbers. Run from the project root:  python toys_art.py
"""
import math

import numpy as np

import care_art as cr
from care_art import canvas, put, disc, outline, rows, save, shop_pic

RES = "Assets/Resources/"
CARE = RES + "Care/"
INK = (40, 30, 50)


def line(im, x0, y0, x1, y1, c):
    n = int(max(abs(x1 - x0), abs(y1 - y0)) * 2) + 1
    for i in range(n + 1):
        t = i / n
        put(im, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, c)


def ring(im, cx, cy, rx, ry, cols, step=3, thick=1):
    for a in range(0, 360, step):
        r = math.radians(a)
        col = cols[(a // 30) % len(cols)]
        for k in range(thick):
            put(im, cx + math.cos(r) * (rx - k * 0.7), cy + math.sin(r) * (ry - k * 0.7), col)


def shade_disc(im, cx, cy, r, base, hi, lo):
    h, w = im.shape[:2]
    for y in range(h):
        for x in range(w):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            if dx * dx + dy * dy <= r * r:
                l = (-dx - dy) / (r * 1.4)
                c = hi if l > 0.35 else lo if l < -0.35 else base
                im[y, x] = tuple(c) + (255,)


def sand_mound(im, x0, x1, y, col=(190, 165, 115), dark=(150, 125, 85)):
    for x in range(x0, x1 + 1):
        put(im, x, y, col)
        if x0 < x < x1:
            put(im, x, y - 1, col if (x + y) % 3 else dark)


# ---------------------------------------------------------------------------------- RARE
def rings():
    """Bubble Ring Blower: a spiky conch on the sand, mouth up, that puffs bubble rings."""
    frames = []
    shell, dark, light, lip, pink = (250, 215, 180), (205, 150, 120), (255, 240, 220), (255, 230, 210), (255, 140, 155)
    for open_ in (0, 1):
        im = canvas(24, 18)
        # body: a cone lying on its side, wide end (mouth) on the right, pointed spire on the left
        for x in range(2, 20):
            t = (x - 2) / 17.0
            half = 1.2 + 5.2 * t
            for y in range(18):
                if abs(y + 0.5 - 10.5) <= half:
                    put(im, x, y, shell)
        for k, x in enumerate(range(4, 19, 3)):            # spiral bands
            for y in range(18):
                if im[y, x, 3] and (y + k) % 2 == 0:
                    put(im, x, y, dark)
        for x in (8, 12, 16):                              # spikes along the top
            put(im, x, 10 - (1.2 + 5.2 * (x - 2) / 17) - 1, light)
            put(im, x, 10 - (1.2 + 5.2 * (x - 2) / 17) - 2, light)
        for x in range(3, 19):                             # highlight
            put(im, x, 9, light)
        # the flared mouth, opening up-right; it gapes a little more when it puffs
        disc(im, 19.5, 9 - open_ * 0.5, 3.4 + open_ * 0.6, 5.2 + open_ * 0.6, lip)
        disc(im, 20.2, 9 - open_ * 0.5, 1.8 + open_ * 0.5, 3.4 + open_ * 0.5, pink)
        sand_mound(im, 1, 22, 17)
        frames.append(outline(im, INK))
    bub = canvas(18, 9)
    ring(bub, 9, 4.5, 8, 3.6, [(230, 250, 255), (160, 220, 250)], step=2)
    ring(bub, 9, 4.5, 6.8, 2.6, [(255, 255, 255, 120)], step=4)
    put(bub, 5, 2, (255, 255, 255))
    return frames, {"ring": bub}


def slide():
    """Wave Slide: a playground slide - coral ladder, shell deck, open aqua chute with yellow rails."""
    im = canvas(40, 34)
    coral, coral_d, rung = (240, 130, 120), (195, 85, 90), (255, 210, 90)
    rail, rail_d, surf, surf_l, side = (255, 215, 95), (215, 160, 55), (90, 205, 225), (175, 240, 250), (40, 120, 150)
    for y in range(8, 33):                                 # ladder posts
        put(im, 3, y, coral); put(im, 4, y, coral_d)
        put(im, 9, y, coral); put(im, 10, y, coral_d)
    for y in range(11, 32, 4):                             # rungs
        line(im, 5, y, 8, y, rung)
    for x in range(2, 12):                                 # shell deck with a scalloped edge
        for y in range(6, 9):
            put(im, x, y, (250, 232, 200) if y < 8 else (215, 185, 150))
        if x % 3 == 0:
            put(im, x, 5, (250, 232, 200))
    # the chute: flat at the top, steep in the middle, a gentle run-out at the bottom
    prev = None
    for i in range(0, 300):
        t = i / 299
        x = 11 + 26 * t
        y = 7 + 20 * (3 * t * t - 2 * t * t * t)
        if x > 34:
            y -= (x - 34) * 0.5                            # little lip at the end
        xi = int(round(x))
        put(im, x, y - 1, rail)
        put(im, x, y, surf_l if xi % 5 == 0 else surf)
        put(im, x, y + 1, surf)
        put(im, x, y + 2, side)
        put(im, x, y + 3, rail_d)
    for y in range(int(7 + 20 * 0.5) + 4, 33):             # a support post under the middle
        put(im, 24, y, coral); put(im, 25, y, coral_d)
    sand_mound(im, 0, 13, 33)
    sand_mound(im, 21, 28, 33)
    return [outline(im, (35, 40, 70))], {}


def pinwheel():
    """Pinwheel Shell: a scallop-shell pinwheel on a stick (two frames: + and x)."""
    out = []
    cols = [(255, 120, 140), (255, 210, 90), (120, 200, 255), (140, 230, 150)]
    for f in range(2):
        im = canvas(20, 28)
        for y in range(10, 27):
            put(im, 9, y, (200, 175, 130)); put(im, 10, y, (160, 135, 95))
        for b in range(4):
            ang = math.radians(b * 90 + (45 if f else 0))
            for d in range(1, 8):
                w = 1 + d * 0.45
                for s in np.linspace(-w, w, 7):
                    x = 10 + math.cos(ang) * d - math.sin(ang) * s * 0.6
                    y = 9 + math.sin(ang) * d + math.cos(ang) * s * 0.6
                    put(im, x, y, cols[b] if abs(s) < w * 0.7 else tuple(min(255, c + 40) for c in cols[b]))
        disc(im, 10, 9, 1.6, 1.6, (255, 250, 235))
        sand_mound(im, 6, 13, 27)
        out.append(outline(im, INK))
    return out, {}


# ---------------------------------------------------------------------------------- ULTRA RARE
def _stamp(im, spr, ox, oy):
    """paste a sprite onto a transparent canvas (keeps its alpha, unlike _paste)."""
    for y in range(spr.shape[0]):
        for x in range(spr.shape[1]):
            if spr[y, x, 3] > 0 and 0 <= oy + y < im.shape[0] and 0 <= ox + x < im.shape[1]:
                im[oy + y, ox + x] = spr[y, x]


def drums():
    """Clam Drums: three clams on a little sand bank (base) - each clam is its own sprite, closed / open."""
    base = canvas(40, 6)
    sand_mound(base, 0, 39, 5)
    for x in range(2, 38):
        put(base, x, 4, (175, 150, 100))
    base = outline(base, (110, 85, 55))
    clams = {}
    for name, shell, inner in (("a", (255, 150, 180), (255, 225, 235)), ("b", (190, 150, 255), (235, 225, 255)),
                               ("c", (110, 220, 220), (220, 255, 250))):
        for open_ in (0, 1):
            im = canvas(12, 11)
            if open_:
                for x in range(1, 11):                     # lid, tipped up
                    for y in range(0, 4):
                        if abs(x - 5.5) < 5 - y * 0.4:
                            put(im, x, y + 1, shell if (x + y) % 3 else tuple(c - 30 for c in shell))
                disc(im, 6, 7, 4.2, 1.6, inner)
                disc(im, 6, 7, 1.2, 1.0, (255, 255, 255))   # a pearl inside
            for x in range(1, 11):                         # bottom shell
                for y in range(7, 11):
                    if abs(x - 5.5) < 5.2 - (y - 7) * 0.9:
                        put(im, x, y, shell if (x + y) % 3 else tuple(c - 30 for c in shell))
            if not open_:
                for x in range(1, 11):
                    for y in range(4, 8):
                        if abs(x - 5.5) < 4.4 + (y - 4) * 0.2:
                            put(im, x, y, shell if (x + y) % 3 else tuple(c - 30 for c in shell))
                line(im, 1, 7, 10, 7, tuple(c - 60 for c in shell))
            clams[name + str(open_)] = outline(im, INK)
    # the shop / icon picture: base + three closed clams
    pic = canvas(40, 15)
    _stamp(pic, base, 0, 9)
    for i, n in enumerate("abc"):
        _stamp(pic, clams[n + "0"], 2 + i * 13, 1)
    return [base], {"clams": clams, "pic": pic}


def disco():
    """Disco Pearl: a mirror-tiled pearl on a shell stand (two frames: the glints move)."""
    out = []
    for f in range(2):
        im = canvas(18, 22)
        for y in range(14, 21):                            # scallop stand
            w = 3 + (y - 14) * 0.9
            for x in range(18):
                if abs(x + 0.5 - 9) < w:
                    put(im, x, y, (255, 190, 200) if (x // 2 + f) % 2 else (240, 160, 175))
        shade_disc(im, 9, 8, 7, (215, 220, 235), (255, 255, 255), (150, 160, 190))
        for y in range(1, 16):
            for x in range(2, 17):
                if im[y, x, 3] and y < 15 and (x % 3 == 0 or y % 3 == 0) and (x - 9) ** 2 + (y - 8) ** 2 <= 46:
                    im[y, x] = (120, 130, 165, 255)
        for (x, y) in ((6, 4), (12, 9), (8, 12)) if f == 0 else ((10, 4), (5, 9), (12, 12)):
            put(im, x, y, (255, 255, 255)); put(im, x + 1, y, (190, 240, 255))
        out.append(outline(im, INK))
    fleck = canvas(3, 3)
    for (x, y) in ((1, 0), (0, 1), (1, 1), (2, 1), (1, 2)):
        put(fleck, x, y, (255, 255, 255))
    return out, {"fleck": fleck}


def race():
    """Coral Racetrack: two coral arches with a flag in between."""
    im = canvas(56, 24)
    for cx, col, dk in ((10, (255, 130, 110), (210, 90, 80)), (46, (255, 175, 90), (215, 130, 60))):
        for a in range(0, 181, 2):
            r = math.radians(a)
            for k in range(3):
                x = cx + math.cos(r) * (8 - k * 0.8)
                y = 21 - math.sin(r) * (18 - k * 0.8)
                put(im, x, y, col if (a // 12 + k) % 3 else dk)
    for y in range(6, 23):
        put(im, 28, y, (220, 220, 230))
    for y in range(6, 11):
        for x in range(29, 29 + (11 - y)):
            put(im, x, y, (255, 230, 90) if (x + y) % 2 else (255, 255, 255))
    sand_mound(im, 0, 55, 23)
    crown = rows(["y.y.y.y", "yyyyyyy", "yrybyry", "yyyyyyy"], {"y": (255, 215, 80), "r": (240, 80, 90), "b": (90, 160, 255)})
    return [outline(im, INK)], {"crown": outline(crown, (110, 70, 20))}


# ---------------------------------------------------------------------------------- MYTHIC
def moonhoop():
    """Moonstone Hoop: a glowing moonstone ring on a silver stand (two frames: shimmer)."""
    out = []
    for f in range(2):
        im = canvas(26, 32)
        ring(im, 13, 11, 10, 10, [(225, 235, 255), (180, 200, 255), (255, 240, 200)] if f == 0 else
             [(180, 200, 255), (255, 240, 200), (225, 235, 255)], step=2, thick=2)
        disc(im, 13, 1.5, 2.2, 1.8, (255, 245, 190))         # a moon gem on top
        put(im, 12, 1, (255, 255, 255))
        for y in range(21, 31):
            put(im, 12, y, (210, 215, 235)); put(im, 13, y, (160, 165, 195))
        for x in range(8, 18):
            put(im, x, 31, (140, 145, 175))
        out.append(outline(im, (40, 40, 80)))
    star = [rows([".w.", "wWw", ".w."], {"w": (255, 240, 180), "W": (255, 255, 255)}),
            rows(["w.w", ".W.", "w.w"], {"w": (200, 220, 255), "W": (255, 255, 255)})]
    return out, {"star_0": star[0], "star_1": star[1]}


def comet():
    """Comet Ball: an icy blue ball with a swirl (two frames)."""
    out = []
    for f in range(2):
        im = canvas(12, 12)
        shade_disc(im, 6, 6, 5.5, (110, 190, 255), (230, 250, 255), (60, 110, 220))
        for a in range(0, 300, 20):
            r = math.radians(a + f * 90)
            d = a / 300 * 4.2
            put(im, 6 + math.cos(r) * d, 6 + math.sin(r) * d, (255, 255, 255))
        out.append(outline(im, (20, 30, 80)))
    return out, {}


def harp():
    """Tide Harp: a shell-shaped harp with four strings (two frames: the strings shimmer)."""
    out = []
    for f in range(2):
        im = canvas(30, 32)
        for a in range(200, 341, 2):                       # the curved shell frame
            r = math.radians(a)
            for k in range(3):
                put(im, 15 + math.cos(r) * (14 - k), 26 + math.sin(r) * (24 - k), (255, 215, 140) if (a // 10 + k) % 2 else (230, 180, 110))
        for x in range(2, 29):
            put(im, x, 27, (220, 170, 100)); put(im, x, 28, (190, 140, 80))
        for i, sx in enumerate((8, 12, 17, 21)):            # strings
            top = int(26 - 24 * math.sqrt(max(0.0, 1 - ((sx - 15) / 14) ** 2))) + 2
            for y in range(top, 27):
                c = (200, 240, 255) if (y + i + f) % 4 else (255, 255, 255)
                put(im, sx, y, c)
        disc(im, 15, 29.5, 3, 1.5, (255, 200, 220))        # a pearl at the foot
        sand_mound(im, 6, 24, 31)
        out.append(outline(im, (70, 45, 25)))
    note = rows(["..WW", "..W.", "..W.", "WWW.", "WW.."], {"W": (255, 255, 255)})
    return out, {"note": outline(note, (60, 90, 140))}


def geyser():
    """Pearl Geyser: a rocky vent with a glowing pearl deep inside (two frames: calm / erupting glow)."""
    out = []
    for f in range(2):
        im = canvas(26, 16)
        for (cx, cy, rx, ry, c) in ((7, 11, 7, 5, (110, 105, 120)), (19, 11, 7, 5, (100, 95, 115)), (13, 9, 7, 6, (125, 120, 135))):
            disc(im, cx, cy, rx, ry, c)
        for x in range(26):
            for y in range(16):
                if im[y, x, 3] and (x * 7 + y * 3) % 11 == 0:
                    im[y, x] = (80, 75, 95, 255)
        disc(im, 13, 6, 3.6, 2, (45, 40, 60))
        disc(im, 13, 6.4, 1.6, 1.1, (255, 245, 255) if f else (215, 205, 235))
        if f:
            for (x, y) in ((11, 3), (15, 2), (13, 1)):
                put(im, x, y, (190, 240, 255))
        sand_mound(im, 0, 25, 15)
        out.append(outline(im, (35, 30, 45)))
    return out, {}


TOYS = [
    # id, builder, card edge colour, picture for the icon/shop (None = first frame)
    ("rings", rings, (160, 220, 250)),
    ("slide", slide, (90, 205, 225)),
    ("pinwheel", pinwheel, (255, 210, 90)),
    ("drums", drums, (190, 150, 255)),
    ("disco", disco, (200, 210, 255)),
    ("race", race, (255, 150, 110)),
    ("moonhoop", moonhoop, (255, 140, 220)),
    ("comet", comet, (255, 140, 220)),
    ("harp", harp, (255, 140, 220)),
    ("geyser", geyser, (255, 140, 220)),
]


def main():
    for tid, fn, edge in TOYS:
        frames, extra = fn()
        for i, f in enumerate(frames):
            save(f, CARE + "toy_%s%s.png" % (tid, "" if i == 0 else "_%d" % i))
        for k, im in extra.items():
            if k == "pic":
                continue
            if k == "clams":
                for n, c in im.items():
                    save(c, CARE + "toy_drums_clam_%s.png" % n)
            elif k in ("ring", "fleck", "crown", "note") or k.startswith("star"):
                save(im, CARE + "fx_%s.png" % k)
        pic = extra.get("pic", frames[0])
        save(pic, RES + "UI/olive_toy_%s.png" % tid)
        big = cr.scale2(pic) if pic.shape[0] * 2 <= 34 and pic.shape[1] * 2 <= 58 else pic
        save(shop_pic(big, edge), "Assets/Art/Care/toy_%s_art.png" % tid)
        print(tid, [f.shape[1::-1] for f in frames])
    print("toy art written")


if __name__ == "__main__":
    import sys
    if "--1x" not in sys.argv:
        raise SystemExit("toys are HD now: run toys_hd_art.py (it reuses this file's designs). Use --1x for the 32-PPU originals.")
    main()
