"""WILD GUESTS - rare creatures that are never sold: they visit tanks they like, and move in if you
keep the tank the way they like it (WildGuests.cs). Drawn with the shared FINPALS painter on the 1x grid
(1 art px = 4x4 file px, saved at 128 PPU).

    python guests_art.py          # art + a preview sheet (mockups/guests_preview.png)

  Assets/Resources/Guests/dragonet_<0..3>.png        mandarin dragonet, shuffling on its fins
  Assets/Resources/Guests/squid_<0..3>.png + squid_lights_<0..1>.png + squid_glow.png   firefly squid
  Assets/Resources/Guests/manta_<0..5>.png           baby manta ray, wings flapping
  Assets/Resources/UI/guestbook.png                  the bubble-menu tool (a shell-covered guestbook)

ADDING A GUEST: draw it here, add it to main(), add a Guest line to WildGuests.GUESTS, run this script,
then FINPALS > Import Guests.
"""
import math
import os

import numpy as np
from PIL import Image

import pixel_painter as pp
from pixel_painter import Painter, RAMPS, INK, WHITE
import olive_items_art as oi
import hd_pipeline

ROOT = os.path.dirname(os.path.abspath(__file__))
OUT = "Assets/Resources/Guests/"
written = []

RAMPS.update({
    "mandarin": [(150, 50, 20), (236, 110, 30), (255, 168, 60), (255, 220, 130)],
    "mblue":    [(20, 40, 120), (30, 90, 200), (60, 170, 240), (160, 230, 255)],
    "squid":    [(40, 30, 90), (80, 70, 160), (130, 130, 210), (196, 200, 245)],
    "manta":    [(16, 26, 52), (34, 54, 92), (58, 88, 132), (96, 130, 172)],
    "belly":    [(150, 170, 196), (196, 212, 230), (230, 238, 246), (252, 252, 255)],
    "paper":    [(150, 110, 70), (206, 170, 120), (236, 214, 170), (252, 242, 214)],
    "tide":     [(20, 60, 140), (30, 150, 210), (110, 230, 240), (230, 255, 255)],
    "pearl":    [(112, 112, 136), (184, 184, 204), (228, 228, 240), (255, 255, 255)],   # tinted at runtime (rainbow)
    "nacre":    [(150, 120, 170), (214, 196, 236), (240, 232, 252), (255, 255, 255)],
    "cosmos":   [(16, 12, 52), (38, 30, 100), (72, 60, 160), (124, 112, 220)],
    "koi":      [(200, 120, 30), (250, 180, 50), (255, 222, 110), (255, 248, 210)],
    "koired":   [(150, 20, 20), (220, 50, 30), (255, 100, 50), (255, 170, 110)],
    "flame":    [(210, 60, 20), (255, 130, 30), (255, 200, 70), (255, 246, 190)],
})

B = (0.08, 0.35, 0.75)


def save(img, rel):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(pp.to_screen(img, 4)).save(path)
    written.append(rel)


def dot(p, cx, cy, r, color, only=None):
    m = (p.X - cx) ** 2 + (p.Y - cy) ** 2 <= r * r
    if only is not None: m &= only
    p.mark(m, color=color)
    return m


# ================================================================ MANDARIN DRAGONET
DW, DH = 32, 18


def dragonet(k):
    """a little rainbow fish that shuffles along the sand on its fins. k = 0..3 (fins + tail)."""
    p = Painter(DW, DH)
    s = math.sin(k * math.pi / 2)
    c = math.cos(k * math.pi / 2)
    # tail fan (behind)
    p.ellipse("mblue", 4.2, 11 + s * 0.4, 3.6, 4.6, dome=0.4)                 # a round tail fan
    p.poly("mblue", [(8.5, 9.4), (5, 9), (5, 13.4 + s * 0.4), (8.5, 12.8)], lit=0.55)
    fan = p.mat == "mblue"
    for a in (-0.8, 0, 0.8):
        p.line([(7.6, 11.1), (1.4, 11 + s * 0.4 + a * 3.6)], 0.5, color=RAMPS["mblue"][3], only=fan)
    # tall spiky dorsal fin
    p.poly("mandarin", [(10, 9), (13, 2.2 + c * 0.5), (15, 5.5), (18, 3 + c * 0.5), (21, 8)], lit=0.7)
    # body: a stubby, round-headed torpedo
    p.ellipse("mandarin", 16.5, 11.2, 9.5, 4.4, dome=0.7)
    p.ellipse("mandarin", 23.5, 10.6, 4.6, 4.2, dome=0.7)
    body = p.mat == "mandarin"
    # the famous swirly blue pattern
    for i in range(6):
        x0 = 9.5 + i * 2.6
        pts = [(x0 + math.sin(t * 0.8 + i) * 0.9, 7 + t) for t in np.linspace(0, 8.4, 9)]
        p.line(pts, 0.9, color=RAMPS["mblue"][1 if i % 2 else 2], only=body)
    p.line([(20, 13.5), (25, 13.8), (27.4, 12)], 0.8, color=RAMPS["mblue"][2], only=body)
    dot(p, 24.6, 13.2, 0.7, RAMPS["mandarin"][3], body)
    # pectoral fin: a fan that sweeps as it "walks"
    fy = 14.5 + s * 1.2
    p.poly("mblue", [(17.6, 12.4), (14.2 + c * 1.3, fy + 2.6), (18.6 + c * 0.8, fy + 2.9), (20.2, 13.2)], lit=0.75)
    # pelvic "feet" touching the sand
    p.poly("mandarin", [(21, 14), (20 - s, 17.4), (23.4 - s, 17.4), (23.4, 14)], lit=0.45)
    p.eye(25, 9.2, 1.5)
    # a little smile
    p.line([(27.4, 11.6), (28.2, 11.4)], 0.6, color=RAMPS["mandarin"][0])
    return p.finish(bands=B)


# ================================================================ FIREFLY SQUID
SW, SH = 32, 16


def squid(k, lights=False):
    """a tiny deep-sea squid, mantle first (facing right). k = 0..3: arms pulse open and shut.
    lights=True draws ONLY its glowing photophores (the additive light layer)."""
    p = Painter(SW, SH)
    o = [0.0, 0.7, 1.3, 0.7][k]                     # how far the arms flare
    tips = []
    for a in (-1.0, 0.0, 1.0):                      # three arms you can tell apart, thin and curly
        ty = 8 + a * (2.6 + o * 1.4)
        mid = (7.5, 8 + a * (1.2 + o * 0.7))
        tips.append((2.2 + abs(a) * 1.2, ty))
        p.tube("rose", [(12, 8 + a * 0.8), mid, tips[-1]], 0.85, 0.4)
    p.tube("rose", [(12, 8.4), (6, 9.6 + o * 0.5), (0.8, 9 + o)], 0.6, 0.3)   # the long feeding arm
    p.ellipse("rose", 14, 8, 2.9, 2.8, dome=0.8)                       # head
    p.poly("rose", [(15.5, 4.6), (25, 5.2), (30.6, 8), (25, 10.8), (15.5, 11.4)],
           grad=((16, 5, 0.98), (28, 11, 0.3)))                        # mantle
    p.poly("rose", [(24.4, 5.4), (28.2, 2.4 + o * 0.3), (30.2, 7)], lit=0.85)   # fins
    p.poly("rose", [(24.4, 10.6), (28.2, 13.6 - o * 0.3), (30.2, 9)], lit=0.45)
    body = p.mat == "rose"
    for x, y in ((18, 6.6), (21, 6.4), (23.6, 7), (19.4, 9.6), (22.4, 9.8)):   # freckles
        dot(p, x, y, 0.5, RAMPS["rose"][0], body)
    p.eye(14.6, 7.4, 1.5)
    if not lights:
        return p.finish(bands=B)
    # the photophores: rows of blue dots + bright tips on the arms
    out = np.zeros((SH, SW, 4), np.uint8)
    pts = [(17, 7.4), (20, 8.2), (23, 8.2), (25.6, 7.6), (28.4, 8), (18.6, 9.8), (21.6, 6.6)]
    pts += tips
    for i, (x, y) in enumerate(pts):
        if k == 1 and i % 2: continue                     # second blink pattern
        x, y = int(x), int(y)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):  # a soft cross of light round each one
            if 0 <= y + dy < SH and 0 <= x + dx < SW and out[y + dy, x + dx, 3] < 150:
                out[y + dy, x + dx] = (70, 170, 255, 150)
        out[y, x] = (210, 245, 255, 255)
    return out


def squid_glow():
    return oi.halo(SW + 20, SH + 16, 28, 16, 21, 12, (80, 170, 255))      # bigger than the squid: light spills into the water


# ================================================================ BABY MANTA RAY
MW, MH = 46, 26


def manta(k):
    """a baby manta seen from a little above, gliding. k = 0..5: one easy wing beat."""
    p = Painter(MW, MH)
    w = math.sin(k / 6 * 2 * math.pi)               # wing tips: +1 up, -1 down
    cx, cy = 23, 13
    tip = 7 - w * 5.5
    # tail (behind)
    p.tube("manta", [(cx - 2, cy + 3), (cx - 9, cy + 8.5), (cx - 15, cy + 10)], 0.7, 0.3)
    # wings: one shape per side so the beat bends them
    p.poly("manta", [(cx - 3, cy - 3), (cx - 12, cy - 1 - w * 2), (cx - 21, tip), (cx - 13, cy + 3 - w), (cx - 3, cy + 5)],
           grad=((cx - 20, tip, 0.9), (cx, cy + 5, 0.35)))
    p.poly("manta", [(cx + 3, cy - 3), (cx + 12, cy - 1 - w * 2), (cx + 21, tip), (cx + 13, cy + 3 - w), (cx + 3, cy + 5)],
           grad=((cx + 4, cy - 3, 0.95), (cx + 20, tip, 0.45)))
    p.ellipse("manta", cx, cy + 0.5, 5.2, 5.6, dome=0.8)              # body
    # cephalic fins (the little "horns" mantas curl in front)
    p.tube("manta", [(cx - 3.2, cy - 3.6), (cx - 4.2, cy - 7)], 0.9, 0.6)
    p.tube("manta", [(cx + 3.2, cy - 3.6), (cx + 4.2, cy - 7)], 0.9, 0.6)
    body = p.mat == "manta"
    # pale shoulder patches, like the real ones
    p.mark(body & (((p.X - (cx - 8)) / 3.6) ** 2 + ((p.Y - (cy - 0.2 - w)) / 1.9) ** 2 <= 1), color=RAMPS["belly"][1])
    p.mark(body & (((p.X - (cx + 8)) / 3.6) ** 2 + ((p.Y - (cy - 0.2 - w)) / 1.9) ** 2 <= 1), color=RAMPS["belly"][2])
    # the wing edges catch light
    p.line([(cx - 21, tip), (cx - 12, cy - 1 - w * 2), (cx - 4, cy - 3)], 0.6, color=RAMPS["manta"][3], only=body)
    p.line([(cx + 4, cy - 3), (cx + 12, cy - 1 - w * 2), (cx + 21, tip)], 0.6, color=RAMPS["manta"][3], only=body)
    p.eye(cx - 3.4, cy - 2.2, 1.0)
    p.eye(cx + 3.4, cy - 2.2, 1.0)
    p.line([(cx - 1.6, cy - 0.4), (cx, cy + 0.4), (cx + 1.6, cy - 0.4)], 0.6, color=RAMPS["manta"][0])   # smile
    return p.finish(bands=B)


# ================================================================ the bubble-menu tool
def guestbook():
    """14x14: an open guestbook with a little shell pressed on the cover page."""
    p = Painter(14, 14)
    p.poly("teal", [(0.6, 3), (7, 4), (13.4, 3), (13.4, 12.6), (7, 13.6), (0.6, 12.6)], lit=0.5)   # covers
    p.poly("paper", [(1.6, 2), (7, 3), (7, 12.4), (1.6, 11.4)], grad=((1.6, 2, 0.95), (7, 12, 0.5)))
    p.poly("paper", [(7, 3), (12.4, 2), (12.4, 11.4), (7, 12.4)], grad=((7, 3, 0.85), (12.4, 11, 0.4)))
    page = p.mat == "paper"
    for y in (5.5, 7.5, 9.5):                                                  # writing
        p.line([(8.4, y + 0.1), (11.2, y - 0.3)], 0.5, color=RAMPS["paper"][0], only=page)
    p.ellipse("pink", 4.3, 6.6, 1.8, 1.6, dome=0.6)                             # a shell "photo"
    p.line([(4.3, 5.2), (4.3, 8)], 0.4, color=RAMPS["pink"][0])
    p.line([(3, 9.4), (5.8, 9.2)], 0.5, color=RAMPS["paper"][0], only=page)
    p.line([(7, 3), (7, 12.4)], 0.5, color=RAMPS["paper"][0])
    return p.finish(bands=B)


# ================================================================ LEGENDARY: PRISM SERPENT
def serpent_head(k):
    """28x22, facing right: a pearly sea-dragon head with a crystal horn and a rainbow mane. k = 0..3."""
    p = Painter(28, 22)
    w = math.sin(k * math.pi / 2)
    mane = [(255, 90, 170), (255, 200, 60), (80, 230, 200), (120, 140, 255)]
    for i, c in enumerate(mane):                                   # the mane streams back behind the head
        y0 = 7 + i * 2.2
        p.tube("nacre", [(12, y0), (6, y0 + w * 0.8 + 0.6), (0.8, y0 + 1.4 - w * 0.8)], 1.1, 0.4)
        p.mark(p.part == p._part, color=c)
    p.ellipse("nacre", 13.6, 12.4, 6.2, 5.4, dome=0.8)              # skull
    p.poly("nacre", [(15, 8.6), (22, 10), (27, 12.6), (26.6, 14.4), (22, 15.6), (15, 17)],
           grad=((16, 9, 0.98), (26, 16, 0.35)))                    # long tapering snout
    p.poly("nacre", [(16, 15.4), (25.4, 14.6), (21, 17.4), (15, 18)], lit=0.35)     # lower jaw
    p.poly("tide", [(13.2, 7.6), (16.2, 0.4), (17.8, 7.6)], grad=((15, 1, 1.0), (17, 8, 0.4)))   # crystal horn
    p.tube("nacre", [(24.6, 13), (21, 17.6 + w * 0.6), (15, 20 + w)], 0.5, 0.35)    # a whisker flowing back
    dot(p, 25.2, 12.6, 0.5, INK)                                    # nostril
    p.eye(18, 11, 1.6)
    return p.finish(bands=B)

def serpent_seg(v):
    """14x12 body segment in pearl (tinted rainbow by the game), with a low crest fin. v = 0/1."""
    p = Painter(14, 12)
    p.poly("pearl", [(2, 4.6), (6 + v, 0.6), (8 + v, 1.2), (12, 4.6)], grad=((7, 0.6, 1.0), (7, 5, 0.45)))   # crest
    p.ellipse("pearl", 7, 7, 6.6, 4.4, dome=0.75)
    body = p.part == p._part
    for x in (3.6, 7, 10.4):                                         # scale arcs
        p.line([(x - 1.3, 8), (x, 9), (x + 1.3, 8)], 0.5, color=RAMPS["pearl"][1], only=body)
    dot(p, 4.6, 5.4, 0.6, WHITE, body)
    return p.finish(bands=B)

def serpent_tail(k):
    """22x18 tail: a wide silky fan, flowing. k = 0..3"""
    p = Painter(22, 18)
    w = math.sin(k * math.pi / 2)
    p.poly("pearl", [(16, 7.2), (4, 0.4 + w), (7.4, 6), (0.6, 9 + w * 0.6), (7.4, 12), (4, 17.6 + w), (16, 10.8)],
           grad=((16, 9, 0.95), (2, 9, 0.5)))
    fan = p.part == p._part
    for a in (-0.75, 0, 0.75):
        p.line([(15, 9), (4, 9 + a * 7.4 + w * 0.8)], 0.5, color=RAMPS["pearl"][1], only=fan)
    p.ellipse("pearl", 17, 9, 4.6, 3.4, dome=0.7)
    return p.finish(bands=B)

def serpent_portrait():
    """60x36 for the guestbook: head + a coil of rainbow body."""
    out = np.zeros((36, 60, 4), np.uint8)
    hues = [(255, 90, 170), (255, 150, 70), (255, 220, 70), (90, 230, 140), (70, 200, 255), (130, 120, 255), (220, 110, 255)]
    seg = [serpent_seg(i % 2) for i in range(7)]
    pts = [(6, 20), (12, 25), (19, 27), (26, 25), (32, 21), (37, 17), (41, 14)]
    for i, (x, y) in enumerate(pts):
        im = seg[i].astype(float).copy()
        im[..., :3] = im[..., :3] * np.array(hues[i]) / 255.0
        paste(out, im.astype(np.uint8), x - 7, y - 7)
    paste(out, serpent_head(0), 36, 1)
    return out


def paste(dst, src, x, y):
    h, w = src.shape[:2]
    for yy in range(h):
        for xx in range(w):
            if src[yy, xx, 3] and 0 <= y + yy < dst.shape[0] and 0 <= x + xx < dst.shape[1]:
                dst[y + yy, x + xx] = src[yy, xx]


# ================================================================ LEGENDARY: STARWHALE
WW, WH = 120, 52


def _whale_shape(p, k):
    f = [0.0, 1.0, 0.0, -1.0][k]
    p.poly("cosmos", [(20, 26), (4, 15 - f * 6), (9, 26 + f), (4, 37 - f * 6)], grad=((4, 15, 0.8), (20, 30, 0.3)))   # flukes
    p.tube("cosmos", [(22, 26 + f * 0.6), (40, 26), (60, 26)], 5, 12)                                                    # tail stock
    p.ellipse("cosmos", 76, 25, 38, 17, dome=0.8)                                                                         # body
    p.ellipse("cosmos", 100, 24, 17, 14.5, dome=0.8)                                                                      # head
    p.poly("cosmos", [(74, 33), (64, 47 + f), (82, 38)], grad=((70, 34, 0.7), (66, 46, 0.25)))                           # flipper


def starwhale(k):
    p = Painter(WW, WH)
    _whale_shape(p, k)
    body = p.mat == "cosmos"
    # nebula clouds inside it
    for cx, cy, rx, ry, c in ((70, 20, 16, 7, (120, 60, 170)), (92, 30, 12, 6, (40, 110, 170)), (52, 27, 10, 5, (150, 70, 150))):
        m = body & (((p.X - cx) / rx) ** 2 + ((p.Y - cy) / ry) ** 2 <= 1)
        p.mark(m & (BAY(p) > 0.35), color=c)
    # throat grooves
    for i in range(4):
        y = 31 + i * 2
        p.line([(80, y), (110, y - 1.5)], 0.5, color=RAMPS["cosmos"][0], only=body)
    p.line([(108, 28), (116, 26.4)], 0.6, color=RAMPS["cosmos"][0])   # mouth
    p.eye(104, 22, 1.8)
    return p.finish(bands=B)


def BAY(p):
    return pp.BAYER[p.iy % 4, p.ix % 4]


def starwhale_stars(k):
    p = Painter(WW, WH)
    _whale_shape(p, 0)
    body = p.mat == "cosmos"
    out = np.zeros((WH, WW, 4), np.uint8)
    rng = np.random.default_rng(7)
    ys, xs = np.nonzero(body)
    idx = rng.choice(len(xs), 70, replace=False)
    for n, i in enumerate(idx):
        if (n % 3 == 0) == (k == 1): continue
        x, y = xs[i], ys[i]
        big = n % 7 == 0
        out[y, x] = (255, 255, 240, 255)
        if big:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                if 0 <= x + dx < WW and 0 <= y + dy < WH: out[y + dy, x + dx] = (170, 200, 255, 200)
    # a constellation: a little fish shape drawn in faint lines
    pts = [(62, 16), (70, 13), (78, 16), (74, 21), (66, 21), (62, 16), (56, 12)]
    m = np.zeros((WH, WW), bool)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        for t in np.linspace(0, 1, 30):
            m[int(y0 + (y1 - y0) * t), int(x0 + (x1 - x0) * t)] = True
    out[m & (out[..., 3] == 0)] = (150, 180, 255, 110)
    for x, y in pts[:-1]:
        out[y, x] = (255, 255, 255, 255)
    return out


def starwhale_glow():
    return oi.halo(WW + 40, WH + 40, 80, 46, 66, 34, (110, 120, 255))


# ================================================================ LEGENDARY: SUNFIRE PHOENIX KOI
KW, KH = 48, 28


def koi(k):
    p = Painter(KW, KH)
    w = math.sin(k * math.pi / 2)
    c = math.cos(k * math.pi / 2)
    # long flowing tail streamers (behind)
    for i, a in enumerate((-1, -0.3, 0.4, 1)):
        p.tube("flame", [(15, 14 + a * 0.8), (8, 14 + a * 3 + w * 1.5), (1.5, 14 + a * 6 + w * 2.6 + c)], 1.3, 0.4)
    # a long, low, rippling fin all along the back
    p.poly("flame", [(18, 10.4), (22, 5.6 + w * 0.5), (28, 5 - w * 0.4), (34, 7 + w * 0.4), (36, 10)],
           grad=((26, 5, 1.0), (26, 10, 0.45)))
    p.ellipse("koi", 27, 14.2, 12.6, 5.4, dome=0.75)                                                    # slender body
    p.ellipse("koi", 37.6, 13.8, 5.6, 4.8, dome=0.75)                                                   # head
    body = p.mat == "koi"
    # red saddle markings that wrap over the back (koi-style, not dots)
    # one long red saddle along the back (clipped by the body's top edge)
    p.mark(body & (((p.X - 27) / 8.6) ** 2 + ((p.Y - 9.6) / 3.4) ** 2 <= 1), color=RAMPS["koired"][1])
    p.mark(body & (((p.X - 25) / 4.4) ** 2 + ((p.Y - 9.2) / 2.2) ** 2 <= 1), color=RAMPS["koired"][2])
    p.mark(body & (((p.X - 38.6) / 2.8) ** 2 + ((p.Y - 10.6) / 1.6) ** 2 <= 1), color=RAMPS["koired"][2])   # red cap
    p.mark(body & (p.Y > 16.6), color=RAMPS["koi"][3])                                                   # pale belly
    for i in range(4):                                                                                  # scales glint
        dot(p, 18.5 + i * 4.2, 15.2 + (i % 2) * 0.6, 0.45, WHITE, body)
    p.poly("flame", [(29, 17.6), (24.6 + c * 1.5, 24.6), (32, 19.4)], grad=((29, 18, 0.9), (26, 24, 0.3)))   # pectoral
    p.tube("koi", [(42.6, 15.6), (45.4, 17.6 + w), (45, 20.4 + w * 1.4)], 0.5, 0.35)                     # barbels
    p.eye(39.6, 12.4, 1.4)
    p.line([(42.2, 15.2), (43.4, 15.2)], 0.6, color=RAMPS["koired"][0])
    return p.finish(bands=B)

def koi_flames(k):
    """the additive fire layer: flickering tongues off its fins and back. k = 0..3"""
    out = np.zeros((KH, KW, 4), np.uint8)
    rng = np.random.default_rng(100 + k)
    base = koi(k)
    a = base[..., 3] > 0
    # flames lick upward and backward from the upper edge and fins
    for x in range(2, KW - 8):
        col = np.nonzero(a[:, x])[0]
        if len(col) == 0: continue
        top = col[0]
        h = int(2 + rng.integers(0, 4) + (3 if 22 <= x <= 34 else 0))
        for j in range(h):
            y = top - 1 - j
            if y < 0: break
            t = j / max(1, h)
            colr = (255, 240, 160) if t < 0.3 else (255, 170, 50) if t < 0.7 else (230, 80, 30)
            out[y, x] = (*colr, int(230 * (1 - t * 0.7)))
    for y, x in zip(*np.nonzero(a)):
        if x < 18 and rng.random() < 0.5:                      # the tail streamers burn
            out[y, x] = (255, 190, 70, 170)
    return out


def koi_glow():
    return oi.halo(KW + 36, KH + 30, 42, 29, 38, 22, (255, 150, 50))


# ================================================================ shared effect sprites
def fx_sprites():
    d = {}
    e = np.zeros((3, 3, 4), np.uint8); e[1, 1] = (255, 250, 210, 255)
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)): e[1 + dy, 1 + dx] = (255, 150, 40, 200)
    d["fx_ember"] = e
    s = np.zeros((7, 7, 4), np.uint8)
    for i in range(7):
        a = 255 if abs(i - 3) <= 1 else 140
        s[3, i] = (255, 255, 255, a); s[i, 3] = (255, 255, 255, a)
    d["fx_star"] = s
    f = Painter(8, 5)
    f.poly("koi", [(0.4, 2.5), (5, 0.6), (7.6, 2.5), (5, 4.4)], grad=((1, 2, 0.9), (7, 3, 0.4)))
    f.line([(0.6, 2.5), (7.4, 2.5)], 0.5, color=RAMPS["koired"][1])
    d["fx_feather"] = f.finish(bands=B, outline=False)
    R = 48                                                      # radius 1.5 world units at scale 1
    r = np.zeros((R * 2, R * 2, 4), np.uint8)
    iy, ix = np.mgrid[0:R * 2, 0:R * 2]
    dd = np.hypot(ix + 0.5 - R, iy + 0.5 - R)
    r[(dd > R - 1.6) & (dd <= R - 0.6)] = (255, 255, 255, 255)
    r[(dd > R - 3.0) & (dd <= R - 1.6)] = (255, 255, 255, 90)
    d["fx_ring"] = r
    st = np.zeros((3, 22, 4), np.uint8)
    for x in range(22):
        st[1, x] = (255, 255, 240, int(255 * (x / 21) ** 1.5))
        if x > 15: st[0, x] = st[2, x] = (180, 200, 255, int(140 * (x - 15) / 6))
    d["fx_streak"] = st
    w = np.zeros((2, 2, 4), np.uint8); w[:] = (255, 255, 255, 255)
    d["fx_white"] = w
    return d


# ================================================================ preview + main
def main():
    for k in range(4): save(dragonet(k), OUT + f"dragonet_{k}.png")
    for k in range(4): save(squid(k), OUT + f"squid_{k}.png")
    for k in range(2):
        Image.fromarray(pp.to_screen(squid(0, lights=True) if k == 0 else squid(1, lights=True), 4)).save(os.path.join(ROOT, OUT + f"squid_lights_{k}.png"))
        written.append(OUT + f"squid_lights_{k}.png")
    Image.fromarray(pp.to_screen(squid_glow(), 4)).save(os.path.join(ROOT, OUT + "squid_glow.png")); written.append(OUT + "squid_glow.png")
    for k in range(6): save(manta(k), OUT + f"manta_{k}.png")
    save(guestbook(), "Assets/Resources/UI/guestbook.png")

    # the legendary guests
    raw = lambda img, rel: (Image.fromarray(pp.to_screen(img, 4)).save(os.path.join(ROOT, rel)), written.append(rel))
    for k in range(4): save(serpent_head(k), OUT + f"serpent_{k}.png")
    for v in range(2): save(serpent_seg(v), OUT + f"serpent_seg_{v}.png")
    for k in range(4): save(serpent_tail(k), OUT + f"serpent_tail_{k}.png")
    save(serpent_portrait(), OUT + "serpent_portrait.png")
    for k in range(4): save(starwhale(k), OUT + f"starwhale_{k}.png")
    for k in range(2): raw(starwhale_stars(k), OUT + f"starwhale_stars_{k}.png")
    raw(starwhale_glow(), OUT + "starwhale_glow.png")
    for k in range(4): save(koi(k), OUT + f"koi_{k}.png")
    for k in range(4): raw(koi_flames(k), OUT + f"koi_flames_{k}.png")
    raw(koi_glow(), OUT + "koi_glow.png")
    for name, img in fx_sprites().items(): raw(img, OUT + name + ".png")
    hd_pipeline.register_native(written)

    S = 6
    sheet = Image.new("RGBA", (1100, 520), (18, 40, 66, 255))
    x = 10
    for k in range(4):
        sheet.alpha_composite(Image.fromarray(pp.to_screen(dragonet(k), 1)).resize((DW * S, DH * S), Image.NEAREST), (10 + k * (DW * S + 8), 10))
    for k in range(4):
        im = Image.fromarray(pp.to_screen(squid(k), 1)).resize((SW * S, SH * S), Image.NEAREST)
        sheet.alpha_composite(im, (10 + k * (SW * S + 8), 130))
        li = Image.fromarray(pp.to_screen(squid(k % 2, lights=True), 1)).resize((SW * S, SH * S), Image.NEAREST)
        sheet.alpha_composite(li, (10 + k * (SW * S + 8), 130))
    for k in range(6):
        im = Image.fromarray(pp.to_screen(manta(k), 1)).resize((MW * 4, MH * 4), Image.NEAREST)
        sheet.alpha_composite(im, (10 + k * (MW * 4 + 4), 240))
    sheet.alpha_composite(Image.fromarray(pp.to_screen(guestbook(), 1)).resize((14 * 10, 14 * 10), Image.NEAREST), (10, 360))
    os.makedirs(os.path.join(ROOT, "mockups"), exist_ok=True)
    sheet.save(os.path.join(ROOT, "mockups/guests_preview.png"))

    L = Image.new("RGBA", (1400, 760), (10, 20, 44, 255))
    up = lambda img, k: Image.fromarray(pp.to_screen(img, 1)).resize((img.shape[1] * k, img.shape[0] * k), Image.NEAREST)
    for k in range(4): L.alpha_composite(up(serpent_head(k), 5), (10 + k * 150, 10))
    L.alpha_composite(up(serpent_portrait(), 5), (620, 10))
    for v in range(2): L.alpha_composite(up(serpent_seg(v), 5), (10 + v * 80, 130))
    for k in range(4): L.alpha_composite(up(serpent_tail(k), 5), (180 + k * 115, 130))
    L.alpha_composite(up(starwhale_glow(), 4), (0, 200))
    L.alpha_composite(up(starwhale(0), 4), (80, 280))
    L.alpha_composite(up(starwhale_stars(0), 4), (80, 280))
    L.alpha_composite(up(koi_glow(), 5), (940, 300))
    L.alpha_composite(up(koi(0), 5), (1030, 375))
    L.alpha_composite(up(koi_flames(0), 5), (1030, 375))
    for k in range(4):
        L.alpha_composite(up(koi(k), 3), (900 + k * 120, 600)); L.alpha_composite(up(koi_flames(k), 3), (900 + (k) * 120, 600))
    for i, (n, img) in enumerate(fx_sprites().items()): L.alpha_composite(up(img, 4), (20 + i * 120, 600))
    L.save(os.path.join(ROOT, "mockups/guests_legendary.png"))
    print(len(written), "files")


if __name__ == "__main__":
    main()
