"""Care items drawn natively at 4x (128 PPU): Olive's PLANTS (fern / coral / glow kelp, 4 growth
stages x 2 sway frames), the HOOP + BEACH BALL toys, the CLEANER SHRIMP, the PARTY HAT and the
SEASONAL decorations (snowman, blossom tree, beach pail, pumpkin lantern) + their shop pictures.

    python care_hd_art.py          (then FINPALS > HD > Apply HD Import Settings)

Same designs, canvases (art px) and pivots as care_art.py, painted with smooth shapes on the fine
grid: tapered stems, round leaflets and bulbs, shading from the upper left, 2 px outlines.
Request bubbles: request_bubbles_art.py. Olive's rare toys: toys_hd_art.py.
"""
import math

import numpy as np
from PIL import Image

import care_art as cr
import hd_pipeline
from fish_kit import outline_of

S = 4
RES = "Assets/Resources/"
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0
written = []


class C:
    """a fine canvas addressed in art pixels (x right, y down; art pixel (i, j) spans [i, i+1))."""
    def __init__(self, w, h):
        self.w, self.h = w, h
        iy, ix = np.mgrid[0:h * S, 0:w * S]
        self.iy, self.ix = iy, ix
        self.X, self.Y = (ix + 0.5) / S, (iy + 0.5) / S
        self.rgb = np.zeros((h * S, w * S, 3), int)
        self.a = np.zeros((h * S, w * S), bool)
        self.d = BAYER[iy % 4, ix % 4]

    def ell(self, cx, cy, rx, ry, ang=0.0):
        c, s = math.cos(ang), math.sin(ang)
        u = (self.X - cx) * c + (self.Y - cy) * s
        v = -(self.X - cx) * s + (self.Y - cy) * c
        return (u / rx) ** 2 + (v / ry) ** 2 <= 1

    def circ(self, cx, cy, r):
        return (self.X - cx) ** 2 + (self.Y - cy) ** 2 <= r * r

    def seg(self, x0, y0, x1, y1, r0, r1=None):
        r1 = r0 if r1 is None else r1
        dx, dy = x1 - x0, y1 - y0
        t = np.clip(((self.X - x0) * dx + (self.Y - y0) * dy) / max(1e-9, dx * dx + dy * dy), 0, 1)
        return np.hypot(self.X - (x0 + t * dx), self.Y - (y0 + t * dy)) <= r0 + (r1 - r0) * t

    def path(self, pts, r0, r1):
        m = np.zeros_like(self.a)
        n = len(pts) - 1
        for i, ((xa, ya), (xb, yb)) in enumerate(zip(pts, pts[1:])):
            m |= self.seg(xa, ya, xb, yb, r0 + (r1 - r0) * i / n, r0 + (r1 - r0) * (i + 1) / n)
        return m

    def poly(self, pts):
        m = np.zeros_like(self.a)
        n = len(pts)
        for i in range(n):
            (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
            if y0 == y1: continue
            m ^= ((y0 > self.Y) != (y1 > self.Y)) & (self.X < (x1 - x0) * (self.Y - y0) / (y1 - y0) + x0)
        return m

    def p(self, m, col, only_empty=False):
        if only_empty: m = m & ~self.a
        self.rgb[m] = col[:3]; self.a |= m

    def shade(self, m, cx, cy, r, cols):
        """3-tone ball shading lit from the upper left, dithered band edges."""
        l = (-(self.X - cx) - (self.Y - cy)) / (r * 1.5) + (self.d - 0.5) * 0.25
        k = np.where(l > 0.3, 0, np.where(l < -0.3, 2, 1))
        self.rgb[m] = np.array(cols)[k][m]; self.a |= m

    def img(self, outline, n=2):
        out = np.zeros(self.a.shape + (4,), np.uint8)
        out[self.a, :3] = self.rgb[self.a]; out[self.a, 3] = 255
        if outline is not None:
            ol = outline_of(self.a, n)
            out[ol, :3] = outline; out[ol, 3] = 255
        return out


def save(im, path):
    Image.fromarray(im).save(path); written.append(path)


def shop_pic(spr, edge):
    """the 62 x 38 shop picture: care_art's water + sand + frame, with the native sprite on top."""
    bg = cr.shop_pic(np.zeros((1, 1, 4), np.uint8), edge)
    bg = np.array(Image.fromarray(bg).resize((bg.shape[1] * S, bg.shape[0] * S), Image.NEAREST))
    sh, sw = spr.shape[:2]
    lim = bg.shape[0] - 4 * S
    if sh > lim: spr = spr[sh - lim:]; sh = lim
    oy, ox = bg.shape[0] - 3 * S - sh, (bg.shape[1] - sw) // 2
    m = spr[..., 3] > 0
    bg[oy:oy + sh, ox:ox + sw][m] = spr[m]
    return bg


# ============================================================ PLANTS
def plant(kind, stage, frame):
    p = cr.PLANTS[kind]
    c0, c1, c2 = p["c"]
    PW, PH = cr.PW, cr.PH
    c = C(PW, PH)
    H = p["heights"][stage]
    base = PH - 0.6
    mid = PW / 2
    sway = (1 if frame else -1) * (0.5 + stage * 0.35)
    if kind == "fern":
        for stem in ([0] if stage < 2 else [-3, 0, 3]):
            hh = H if stem == 0 else H * 0.75
            pts = []
            for i in range(25):
                t = i / 24
                pts.append((mid + stem + sway * t * t + stem * t * 0.6, base - t * hh))
            for i, (x, y) in enumerate(pts):                       # leaflets: pairs of ovals, shorter near the tip
                t = i / 24
                if 0.12 < t < 0.97 and i % 2 == 0:
                    ln = 0.8 + (1 - t) * 3.2
                    for side in (-1, 1):
                        ang = side * 0.45 - math.pi / 2 * 0 + (0 if side > 0 else math.pi) - side * 0.35
                        lx, ly = x + side * ln * 0.55, y - ln * 0.28
                        m = c.ell(lx, ly, ln * 0.6, 0.62, -side * 0.38)
                        c.p(m, c1)
                        c.p(m & ~c.ell(lx - 0.15, ly - 0.15, ln * 0.6, 0.62, -side * 0.38), c2)
                        c.p(m & c.ell(lx + side * ln * 0.25, ly - 0.2, ln * 0.25, 0.35, -side * 0.38), c0)
            c.p(c.path(pts, 0.55, 0.3), c2)
    elif kind == "coral":
        bulbs = []

        def branch(x, y, ang, length, depth, r):
            x2, y2 = x + math.sin(ang) * length, y - math.cos(ang) * length
            c.p(c.seg(x, y, x2, y2, r, r * 0.8), c1)
            if depth > 0 and length > 3:
                branch(x2, y2, ang - 0.42 + sway * 0.05, length * 0.65, depth - 1, r * 0.8)
                branch(x2, y2, ang + 0.4 + sway * 0.05, length * 0.6, depth - 1, r * 0.8)
            else:
                bulbs.append((x2, y2))
        branch(mid, base + 0.5, sway * 0.05, H * 0.45, min(stage + 1, 3), 1.25)
        # shade the branches: right side darker
        m = c.a.copy()
        right = m & ~np.roll(m, -S // 2, axis=1)
        c.p(right, c2)
        for x, y in bulbs:
            c.p(c.circ(x, y - 0.4, 1.45), c0)
            c.p(c.circ(x - 0.35, y - 0.8, 0.5), (255, 226, 234))
            if stage == 3:
                c.p(c.circ(x, y - 2.3, 0.45), (255, 250, 200))
        c.p(c.ell(mid, base, 3.6, 0.9), c2)
    else:  # glow kelp: two wavy ribbons with glowing beads
        for rib, off in ((0, -2.6), (1, 2.6)):
            if stage == 0 and rib: continue
            hh = H if rib == 0 else H * 0.8
            pts = []
            for i in range(41):
                t = i / 40
                y = t * hh
                pts.append((mid + off + math.sin(y * 0.35 + rib * 2 + frame * 0.9) * (1 + t * 2) + sway * t + 0.5, base - y))
            rib_m = c.path(pts, 1.15, 0.55)
            c.p(rib_m, c1)
            # a darker midrib band that alternates, like the 1x stripes
            mr = c.path([(x + 0.45, y) for x, y in pts], 0.42, 0.2) & rib_m
            band = ((c.Y // 3).astype(int) % 2 == 1)
            c.p(mr & band, c2)
            if stage >= 2:
                for i in range(3, 41, 6):
                    x, y = pts[i]
                    c.p(c.circ(x - 1.1, y, 0.75), c0)
                    c.p(c.circ(x - 1.3, y - 0.3, 0.3), (240, 255, 250))
    # sand mound
    c.p(c.ell(mid, base + 0.2, 4.8, 1.3) & (c.Y < PH), (196, 170, 120), only_empty=True)
    c.p(c.ell(mid + 1.5, base + 0.5, 2.6, 0.6) & (c.Y < PH), (176, 150, 102), only_empty=True)
    return c.img(p["out"])


def plants():
    d = RES + "Care/"
    for kind, p in cr.PLANTS.items():
        for st in range(4):
            for f in range(2):
                save(plant(kind, st, f), d + "plant_%s_%d_%d.png" % (kind, st, f))
        full = plant(kind, 3, 0)
        save(full, RES + "UI/olive_plant_%s.png" % kind)
        save(shop_pic(full, p["c"][0]), "Assets/Art/Care/plant_%s_art.png" % kind)


# ============================================================ HOOP, BALL, SHRIMP, HAT
INK = (40, 30, 50)


def hoop():
    c = C(24, 30)
    ring = c.circ(12.5, 10.5, 9.6) & ~c.circ(12.5, 10.5, 7.9)
    ang = np.degrees(np.arctan2(c.Y - 10.5, c.X - 12.5)) % 360
    red = (ang // 30).astype(int) % 2 == 1
    c.p(ring & red, (255, 110, 120)); c.p(ring & ~red, (255, 244, 244))
    c.p(ring & ~c.circ(12.2, 10.2, 9.3) & (c.X + c.Y > 23), (200, 70, 90))            # shadowed outer rim
    c.p(c.seg(12.5, 19.6, 12.5, 28.6, 0.95), (200, 200, 212))
    c.p(c.seg(13.0, 19.6, 13.0, 28.6, 0.45), (150, 150, 166))
    c.p(c.ell(12.5, 29.2, 5.2, 0.8), (120, 120, 136))
    return c.img(INK)


def ball():
    c = C(9, 9)
    cx, cy, r = 4.5, 4.5, 4.1
    m = c.circ(cx, cy, r)
    ang = np.arctan2(c.Y - cy, c.X - cx)
    k = (((ang + math.pi) / (2 * math.pi)) * 8).astype(int) % 8
    cols = [(240, 80, 80), (255, 255, 255), (90, 150, 240), (255, 255, 255), (255, 220, 80), (255, 255, 255), (110, 210, 120), (255, 255, 255)]
    for i, col in enumerate(cols):
        c.p(m & (k == i), col)
    edge = m & ~c.circ(cx - 0.4, cy - 0.4, r - 0.7)
    c.rgb[edge] = (c.rgb[edge] * 0.72).astype(int)
    c.p(c.circ(cx, cy, 0.7), (255, 255, 255))
    c.p(c.ell(cx - 1.6, cy - 1.8, 1.0, 0.55, -0.7), (255, 255, 255))
    return c.img(INK)


SHR = dict(o=(255, 140, 110), O=(255, 196, 166), s=(226, 96, 82), w=(255, 250, 245), e=(20, 20, 30), l=(230, 110, 90))


def shrimp(k, pick=False):
    """cleaner shrimp facing right on an 11 x 7 art canvas: a tapered, segmented arched body with a
    red back stripe, a fan tail, long white feelers sweeping back, walking legs."""
    c = C(11, 7)
    dy = 1.0 if pick else 0.0
    nod = 0.6 if (pick and k == 1) else 0.0
    pts = [(1.3 + i * 0.88, 3.7 + dy * 0.6 - 0.9 * math.sin(i / 9 * math.pi) + (nod * i / 9 if i > 6 else 0)) for i in range(10)]
    body = c.path(pts, 0.6, 1.15)
    c.p(body, SHR["O"])
    c.p(body & ~c.path([(x, y + 0.35) for x, y in pts], 0.6, 1.15), SHR["o"])            # back half in the darker tone
    c.p(c.path([(x, y - 0.8) for x, y in pts[1:9]], 0.2, 0.26) & body, SHR["s"])      # the red back stripe
    c.p(c.path([(x, y - 0.75) for x, y in pts[4:7]], 0.14, 0.14) & body, SHR["w"])       # a white saddle mark
    for i in (3, 5, 7):
        x, y = pts[i]
        c.p(c.seg(x, y - 1.2, x - 0.3, y + 0.5, 0.12) & body, SHR["o"])
    # tail fan
    tx, ty = pts[0]
    c.p(c.poly([(tx + 0.6, ty - 0.4), (tx - 1.1, ty - 1.6), (tx - 1.0, ty + 0.4), (tx + 0.6, ty + 0.6)]), SHR["O"])
    # head: eye + long white feelers sweeping back over the body
    hx, hy = pts[-1]
    c.p(c.circ(hx + 0.25, hy - 0.35, 0.42), SHR["e"])
    c.p(c.circ(hx + 0.12, hy - 0.5, 0.14), (255, 255, 255))
    for j, (ex, ey) in enumerate(((1.2, 1.0), (2.8, 0.6))):                             # feelers sweep back
        c.p(c.path([(hx + 0.5, hy - 0.7), (hx - 1.0 - j, max(0.5, hy - 2.2) - j * 0.2), (ex, ey)], 0.13, 0.1), SHR["w"])
    # legs: thin, alternating per frame
    off = 0.35 if (k % 2) else -0.35
    for i, lx in enumerate((3.2, 4.8, 6.4, 8.0)):
        x = lx + (off if i % 2 else -off) * (0 if pick else 1)
        y0 = pts[min(9, int(lx))][1] + 0.7
        c.p(c.seg(x, y0, x - 0.35, min(6.75, y0 + 1.5), 0.13), SHR["l"])
    if pick:                                                                                # picking claws
        c.p(c.seg(hx + 0.3, hy + 0.3, hx + 0.9, hy + 1.3 + 0.4 * k, 0.16), SHR["l"])
    return c.img((70, 26, 30), 1)


def party_hat():
    c = C(7, 8)
    cone = c.poly([(3.5, 0.6), (6.6, 7.2), (0.4, 7.2)])
    stripes = (((c.X * 0.6 + c.Y) // 1.6).astype(int) % 2 == 0)
    c.p(cone & stripes, (255, 220, 90)); c.p(cone & ~stripes, (240, 90, 140))
    c.p(c.ell(3.5, 7.4, 3.4, 0.6), (120, 200, 255))
    c.p(c.circ(3.5, 0.9, 0.9), (255, 255, 255))
    return c.img((50, 30, 60))


def critters_and_toys():
    d = RES + "Care/"
    h, b = hoop(), ball()
    save(h, d + "toy_hoop.png"); save(b, d + "toy_ball.png")
    save(h, RES + "UI/olive_toy_hoop.png"); save(b, RES + "UI/olive_toy_ball.png")
    save(shop_pic(h, (255, 160, 160)), "Assets/Art/Care/toy_hoop_art.png")
    big_ball = np.array(Image.fromarray(b).resize((b.shape[1] * 2, b.shape[0] * 2), Image.NEAREST))
    save(shop_pic(big_ball, (140, 190, 255)), "Assets/Art/Care/toy_ball_art.png")
    for i in range(4):
        save(shrimp(i), d + "shrimp_walk_%d.png" % i)
    for i in range(2):
        save(shrimp(i, pick=True), d + "shrimp_pick_%d.png" % i)
    s0 = shrimp(0)
    save(s0, RES + "UI/olive_shrimp.png")
    save(shop_pic(np.array(Image.fromarray(s0).resize((s0.shape[1] * 2, s0.shape[0] * 2), Image.NEAREST)), (255, 170, 150)),
         "Assets/Art/Care/shrimp_art.png")
    save(party_hat(), d + "party_hat.png")


# ============================================================ SEASONAL
def snowman():
    c = C(26, 34)
    snow = [(245, 250, 255), (222, 234, 248), (196, 212, 234)]
    for cx, cy, rx, ry in ((13, 26.5, 8, 7), (13, 15.5, 6, 5.5), (13, 7.5, 4.5, 4.2)):
        m = c.ell(cx, cy, rx, ry)
        c.shade(m, cx, cy, rx, snow)
    for x in (11.5, 15.0):
        c.p(c.circ(x, 6.8, 0.6), (30, 30, 40))
    c.p(c.poly([(13.4, 8.0), (17.6, 8.8), (13.4, 9.4)]), (255, 140, 40))
    for y in (13.5, 16.5, 19.5):
        c.p(c.circ(13.5, y, 0.6), (60, 60, 80))
    for i, x in enumerate(np.linspace(10, 16.6, 5)):                       # a coal smile
        c.p(c.circ(x + 0.2, 9.9 + 0.35 * math.sin(i / 4 * math.pi), 0.32), (60, 60, 80))
    scarf = c.ell(13.5, 11.7, 5.8, 0.9)
    c.p(scarf, (220, 60, 70))
    c.p(c.poly([(16.4, 11.8), (18.4, 11.8), (18.0, 14.8), (16.6, 14.6)]), (190, 44, 56))
    c.p(scarf & ((c.X.astype(int) % 2) == 0) & (c.Y > 11.7), (190, 44, 56))
    c.p(c.ell(13.5, 3.7, 4.8, 0.7), (40, 40, 60))
    c.p(c.poly([(10.2, 3.6), (16.8, 3.6), (16.6, 0.3), (10.4, 0.3)]), (40, 40, 60))
    c.p(c.poly([(10.25, 3.1), (16.75, 3.1), (16.7, 2.3), (10.3, 2.3)]), (180, 50, 70))
    c.p(c.seg(5.5, 15, 1.6, 11.5, 0.35) | c.seg(21.5, 15, 25.0, 12.0, 0.35), (120, 84, 56))
    return c.img((60, 80, 110))


def blossom():
    c = C(30, 36)
    trunk = c.poly([(13.3, 36), (16.8, 36), (16.0, 16), (14.2, 16)])
    c.p(trunk, (130, 86, 60)); c.p(trunk & (c.X > 15.1), (100, 64, 46))
    c.p(c.seg(15, 19, 9.5, 14, 0.5) | c.seg(15.2, 18, 21, 14, 0.5), (120, 78, 54))
    pink = [(255, 206, 226), (255, 180, 208), (236, 140, 182)]
    for cx, cy, r in ((15, 10.5, 8), (8.5, 14.5, 6), (22, 14.5, 6), (11, 6.5, 5), (19.5, 6.5, 5)):
        c.shade(c.circ(cx, cy, r), 15, 10, 12, pink)
    rng = np.random.RandomState(3)
    for _ in range(14):
        x, y = 4 + rng.rand() * 22, 2 + rng.rand() * 16
        if c.a[int(y * S), int(x * S)]:
            for k in range(5):
                a = k * 2 * math.pi / 5
                c.p(c.circ(x + math.cos(a) * 0.45, y + math.sin(a) * 0.45, 0.32), (255, 250, 250))
            c.p(c.circ(x, y, 0.22), (255, 210, 110))
    return c.img((110, 50, 80))


def pail():
    c = C(24, 24)                                    # the 1x pail was drawn 12x12 and doubled
    c.p(c.seg(20, 1, 15, 7, 0.9), (110, 200, 120))
    c.p(c.poly([(13.6, 7.6), (16.0, 5.4), (17.6, 7.2), (15.4, 9.2)]), (90, 180, 100))
    body = c.poly([(2.6, 7.4), (21.4, 7.4), (19.0, 21.0), (5.0, 21.0)])
    c.shade(body, 9, 10, 10, [(110, 184, 250), (80, 160, 240), (54, 124, 210)])
    c.p(c.ell(12, 7.4, 9.6, 1.4), (40, 110, 200))
    c.p(c.ell(12, 7.4, 8.4, 0.8), (230, 200, 140))
    c.p(body & (c.Y > 12.6) & (c.Y < 14.6), (255, 255, 255))
    for x in (6, 10, 14, 18):
        c.p(c.circ(x, 13.6, 0.6) & body, (255, 120, 120))
    c.p(c.path([(3.2, 9.0), (12, 2.8), (20.8, 9.0)], 0.35, 0.35) & ~body, (60, 80, 120))
    c.p(c.ell(12, 22.6, 11.4, 1.3) & (c.Y < 24), (230, 200, 140), only_empty=True)
    return c.img((20, 40, 80))


def pumpkin():
    c = C(24, 20)
    org = [(255, 172, 66), (240, 140, 40), (204, 104, 28)]
    for cx in (8, 16, 12):
        c.shade(c.ell(cx, 12.5, 5.2, 7.0), 10, 9, 8, org)
    c.p(c.a & ((np.abs(c.X - 10) < 0.3) | (np.abs(c.X - 14) < 0.3)) & (c.Y > 6.5), (190, 92, 26))
    glow = (255, 240, 120)
    c.p(c.poly([(7.0, 9.4), (10.0, 9.4), (8.5, 11.2)]), glow)
    c.p(c.poly([(14.0, 9.4), (17.0, 9.4), (15.5, 11.2)]), glow)
    c.p(c.poly([(8.4, 14.0), (15.6, 14.0), (14.6, 16.0), (13.0, 15.0), (11.6, 16.2), (10.2, 15.0), (9.2, 16.0)]), glow)
    c.p(c.seg(12, 6.2, 12.6, 2.0, 0.7), (90, 140, 60))
    c.p(c.path([(12.6, 3.2), (15.0, 2.0), (16.0, 3.8)], 0.25, 0.2), (90, 160, 70))
    return c.img((90, 40, 20))


def seasonal():
    d = "Assets/Art/Decor/Seasonal/"
    for name, im, edge in (("snowman", snowman(), (200, 230, 255)), ("blossom", blossom(), (255, 180, 210)),
                           ("pail", pail(), (130, 190, 255)), ("pumpkin", pumpkin(), (255, 170, 80))):
        save(im, d + name + ".png")
        save(im, RES + "UI/season_" + name + ".png")
        save(shop_pic(im, edge), "Assets/Art/Care/season_%s_art.png" % name)


def main():
    plants(); critters_and_toys(); seasonal()
    hd_pipeline.register_native(written)
    print("care items drawn at 4x:", len(written))


if __name__ == "__main__":
    main()
