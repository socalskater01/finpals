"""Fish REQUEST bubbles (FishCare): a thought bubble over a fish with what it wants, drawn natively
at 4x (128 PPU). Every request has its own emblem on a tinted badge, so they read at a glance:

  req_food    hungry: a little food shaker sprinkling flakes
  req_flakes  a treat of FLAKES: three coloured flakes
  req_worm    BLOODWORMS: a wriggly segmented worm
  req_brine   BRINE SHRIMP: a curled pink shrimp
  req_wafer   ALGAE WAFERS: a green spirulina wafer with a bite out of it
  req_golden  GOLDEN FLAKES: a shining gold flake with a sparkle
  req_pet     wants a pet: a heart
  req_play    wants to play: a striped beach ball

    python request_bubbles_art.py      (then FINPALS > HD > Apply HD Import Settings)

72 x 62 canvas (about 1.3x the old 56 x 48 bubble; FishCare places it by its own height). Registered as native HD.
"""
import math

import numpy as np
from PIL import Image

import hd_pipeline
from fish_kit import outline_of

OUT = "Assets/Resources/Care/"
W, H = 72, 62                            # drawn in the old 56 x 48 layout, scaled up by K at full res
K = W / 56.0
NAVY = (40, 60, 100)
iy, ix = np.mgrid[0:H, 0:W]
X, Y = (ix + 0.5) / K, (iy + 0.5) / K
CX, CY = 28.0, 19.5                      # emblem centre


def circ(cx, cy, r):
    return (X - cx) ** 2 + (Y - cy) ** 2 <= r * r


def ell(cx, cy, rx, ry, ang=0.0):
    c, s = math.cos(ang), math.sin(ang)
    u = (X - cx) * c + (Y - cy) * s
    v = -(X - cx) * s + (Y - cy) * c
    return (u / rx) ** 2 + (v / ry) ** 2 <= 1


def seg(x0, y0, x1, y1, r):
    dx, dy = x1 - x0, y1 - y0
    t = np.clip(((X - x0) * dx + (Y - y0) * dy) / max(1e-6, dx * dx + dy * dy), 0, 1)
    return np.hypot(X - (x0 + t * dx), Y - (y0 + t * dy)) <= r


def poly(pts):
    m = np.zeros((H, W), bool)
    n = len(pts)
    for i in range(n):
        (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
        cond = ((y0 > Y) != (y1 > Y)) & (X < (x1 - x0) * (Y - y0) / ((y1 - y0) if y1 != y0 else 1e-9) + x0)
        m ^= cond
    return m


def darker(c, f=0.62):
    return tuple(int(v * f) for v in c)


class Emblem:
    """paint coloured masks, then a 1 px darker outline around the whole emblem."""
    def __init__(self):
        self.rgb = np.zeros((H, W, 3), int)
        self.a = np.zeros((H, W), bool)
        self.edge = None

    def p(self, m, col):
        self.rgb[m] = col; self.a |= m

    def done(self, edge):
        self.edge = edge
        return self


def rrect(x0, y0, x1, y1, r):
    """Soft square: a rectangle with rounded corners (layout units)."""
    dx = np.maximum(np.maximum(x0 + r - X, 0), X - (x1 - r))
    dy = np.maximum(np.maximum(y0 + r - Y, 0), Y - (y1 - r))
    return (X >= x0) & (X <= x1) & (Y >= y0) & (Y <= y1) & (dx * dx + dy * dy <= r * r)


INK = (20, 14, 26)


def bubble_base(tint):
    img = np.zeros((H, W, 4), np.uint8)
    body = rrect(2.5, 2.5, 53.5, 36.5, 6.5)
    tail1 = rrect(9.0, 38.4, 16.0, 43.6, 2.2)
    tail2 = rrect(4.2, 43.6, 8.6, 46.2, 1.4)
    shape = body | tail1 | tail2
    img[shape] = (255, 255, 255, 255)
    # soft cool shade along the bottom and right edges, a shine at the top left
    shade = body & ~rrect(2.5, 2.5, 52.2, 35.0, 6.0)
    img[shade] = (226, 236, 248, 255)
    img[(tail1 & (Y > 41.8)) | (tail2 & (Y > 45.0))] = (226, 236, 248, 255)
    img[rrect(7.0, 6.0, 15.0, 8.0, 1.0) | rrect(6.0, 9.4, 8.0, 12.6, 1.0)] = (255, 255, 255, 255)
    # the tinted badge behind the emblem
    badge = circ(CX, CY, 13.0)
    img[badge] = tint + (255,)
    img[badge & ~circ(CX, CY - 0.8, 12.2)] = darker(tint, 0.9) + (255,)
    ol = outline_of(shape, 2)
    img[ol] = INK + (255,)
    return img


def compose(tint, em):
    img = bubble_base(tint)
    a = em.a
    img[a, :3] = em.rgb[a]; img[a, 3] = 255
    ol = outline_of(a, 1) & (img[..., 3] > 0)
    img[ol, :3] = em.edge
    return img


# ------------------------------------------------------------------ emblems
def food():
    e = Emblem()
    # a little round shaker, tipped, with a red cap and flakes falling out
    ang = -0.7
    body = ell(CX + 3, CY - 1, 5.2, 7.4, ang)
    e.p(body, (255, 214, 92))
    e.p(body & ell(CX + 1.3, CY - 3, 2.2, 4.6, ang), (255, 240, 170))
    cap = ell(CX - 1.8, CY - 6.6, 4.4, 2.6, ang)
    e.p(cap, (232, 72, 96))
    for hx, hy in ((-3.0, -7.6), (-1.0, -6.0), (-3.6, -5.4)):
        e.p(circ(CX + hx, CY + hy, 0.75), (140, 30, 50))
    label = ell(CX + 3.4, CY - 0.6, 4.0, 2.2, ang) & body
    e.p(label, (232, 72, 96))
    for (fx, fy, col) in ((-6.5, 2.0, (255, 160, 60)), (-4.0, 6.5, (240, 80, 100)), (-8.0, 7.5, (255, 210, 80))):
        e.p(poly([(CX + fx - 1.6, CY + fy), (CX + fx + 0.4, CY + fy - 1.4), (CX + fx + 1.6, CY + fy + 0.6), (CX + fx - 0.2, CY + fy + 1.6)]), col)
    return e.done((120, 60, 30))


def flakes():
    e = Emblem()
    shards = [((-5.0, -3.5), (232, 72, 96), 0.3), ((4.5, -4.0), (255, 196, 64), -0.4), ((0.0, 4.0), (255, 140, 52), 0.9)]
    for (dx, dy), col, a in shards:
        c, s = math.cos(a), math.sin(a)
        pts = [(-4.2, -1.0), (-1.0, -3.6), (3.8, -2.2), (3.0, 2.6), (-2.2, 3.2)]
        P = [(CX + dx + x * c - y * s, CY + dy + x * s + y * c) for x, y in pts]
        m = poly(P)
        e.p(m, col)
        e.p(m & (Y < CY + dy - 0.5) & (X < CX + dx + 0.5), tuple(min(255, v + 50) for v in col))
    return e.done((110, 40, 30))


def worm():
    e = Emblem()
    pts = [(CX - 9 + t * 18, CY + 4.2 * math.sin(t * math.pi * 2.0 + 0.4)) for t in np.linspace(0, 1, 40)]
    body = np.zeros((H, W), bool)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        body |= seg(x0, y0, x1, y1, 2.3)
    e.p(body, (214, 44, 58))
    for i, (x, y) in enumerate(pts):
        if i % 4 == 2:
            e.p(body & circ(x, y, 2.4) & ~circ(x + 0.9, y, 2.4), (160, 24, 40))   # segment rings
    hl = np.zeros((H, W), bool)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        hl |= seg(x0, y0 - 1.0, x1, y1 - 1.0, 0.55)
    e.p(hl & body, (255, 120, 120))
    e.p(circ(pts[-1][0] - 0.4, pts[-1][1] - 0.6, 0.6), (60, 10, 20))
    return e.done((96, 16, 28))


def brine():
    e = Emblem()
    # a curled shrimp (a "C"): big head top-right, the body curling down and back, a fan tail
    cx, cy, R = CX - 1.2, CY + 0.6, 5.4
    angs = np.radians(np.linspace(-62, 168, 9))            # screen angles (y down)
    pts = [(cx + R * math.cos(a), cy + R * math.sin(a)) for a in angs]
    rad = np.linspace(3.9, 1.5, 9)
    body = np.zeros((H, W), bool)
    for (x, y), r in zip(pts, rad):
        body |= circ(x, y, r)
    for (x0, y0), (x1, y1), r in zip(pts, pts[1:], rad[1:]):
        body |= seg(x0, y0, x1, y1, r)
    e.p(body, (255, 150, 160))
    # the back (outer edge of the curl) a shade darker, segment lines across it
    outer = body & (np.hypot(X - cx, Y - cy) > R + 0.6)
    e.p(outer, (232, 108, 126))
    for k in range(2, 8):
        a = angs[k] + 0.12
        e.p(seg(cx + (R - 2.6) * math.cos(a), cy + (R - 2.6) * math.sin(a), cx + (R + 3.4) * math.cos(a), cy + (R + 3.4) * math.sin(a), 0.38) & body,
            (206, 84, 104))
    # tail fan at the end of the curl
    tx, ty = pts[-1]
    e.p(poly([(tx + 0.5, ty), (tx - 3.8, ty - 2.6), (tx - 4.4, ty + 0.4), (tx - 3.0, ty + 3.2)]), (255, 122, 142))
    # head: an eye, feelers sweeping up and forward, little legs inside the curl
    hx, hy = pts[0]
    e.p(circ(hx + 1.4, hy - 0.2, 0.95), (40, 20, 30))
    e.p(seg(hx + 2.2, hy - 1.6, hx + 7.4, hy - 6.0, 0.42) | seg(hx + 1.0, hy - 2.6, hx + 2.6, hy - 8.2, 0.42), (214, 90, 110))
    for k in (2, 3, 4):
        a = angs[k]
        bx, by = cx + (R - 3.0) * math.cos(a), cy + (R - 3.0) * math.sin(a)
        e.p(seg(bx, by, bx - 1.6 * math.cos(a), by - 1.6 * math.sin(a), 0.4), (226, 108, 126))
    e.p(ell(pts[1][0] + 0.6, pts[1][1] - 1.4, 1.4, 0.7, 0.5) & body, (255, 206, 212))
    return e.done((130, 40, 60))


def wafer():
    e = Emblem()
    disc = circ(CX, CY, 9.0) & ~circ(CX + 7.2, CY - 6.4, 3.8)        # with a bite out
    e.p(disc, (118, 186, 92))
    e.p(disc & ~circ(CX - 0.4, CY - 0.4, 7.6), (78, 140, 66))
    rng = np.random.RandomState(4)
    for _ in range(9):
        a, r = rng.rand() * 6.28, rng.rand() * 6.0
        e.p(circ(CX + r * math.cos(a), CY + r * math.sin(a), 0.9) & disc, (60, 118, 54))
    e.p(ell(CX - 3.5, CY - 4.0, 2.6, 1.1, -0.6) & disc, (176, 226, 140))
    return e.done((40, 78, 36))


def golden():
    e = Emblem()
    pts = [(-6.2, -0.8), (-1.6, -6.2), (5.4, -3.6), (5.0, 3.8), (-2.6, 5.4)]
    m = poly([(CX - 1 + x, CY + 1 + y) for x, y in pts])
    e.p(m, (244, 178, 40))
    e.p(m & ~poly([(CX - 1 + x * 0.72, CY + 1 + y * 0.72) for x, y in pts]), (206, 132, 26))
    e.p(m & (X + Y < CX + CY - 3), (255, 226, 110))
    e.p(m & seg(CX - 5, CY - 1, CX - 1.5, CY - 4.6, 0.6), (255, 250, 220))
    # a four-point sparkle
    sx, sy = CX + 7.6, CY - 7.0
    star = poly([(sx, sy - 4.2), (sx + 1.0, sy - 1.0), (sx + 4.2, sy), (sx + 1.0, sy + 1.0), (sx, sy + 4.2),
                 (sx - 1.0, sy + 1.0), (sx - 4.2, sy), (sx - 1.0, sy - 1.0)])
    e.p(star, (255, 252, 230))
    return e.done((120, 72, 10))


def pet():
    e = Emblem()
    heart = circ(CX - 3.6, CY - 2.4, 4.6) | circ(CX + 3.6, CY - 2.4, 4.6) | \
        poly([(CX - 8.1, CY - 1.4), (CX + 8.1, CY - 1.4), (CX, CY + 8.6)])
    e.p(heart, (240, 70, 110))
    e.p(heart & ~(circ(CX - 3.2, CY - 2.8, 4.2) | circ(CX + 4.0, CY - 2.8, 4.2) | poly([(CX - 7.6, CY - 2.0), (CX + 7.2, CY - 2.0), (CX - 0.4, CY + 7.4)])), (196, 40, 82))
    e.p(ell(CX - 4.6, CY - 3.8, 1.9, 1.2, -0.6), (255, 190, 206))
    return e.done((110, 20, 50))


def play():
    e = Emblem()
    r = 8.6
    ball = circ(CX, CY, r)
    ang = np.arctan2(Y - CY, X - CX)
    seg_i = ((ang + math.pi) / (2 * math.pi) * 6).astype(int) % 6
    cols = [(240, 70, 100), (255, 255, 255), (80, 150, 240), (255, 255, 255), (255, 200, 60), (255, 255, 255)]
    for k, c in enumerate(cols):
        e.p(ball & (seg_i == k), c)
    e.p(ball & ~circ(CX - 0.6, CY - 0.6, r - 1.2), (150, 170, 200))
    e.p(circ(CX, CY, 1.6), (255, 255, 255))
    e.p(ell(CX - 3.8, CY - 4.4, 2.0, 1.1, -0.7), (255, 255, 255))
    return e.done((40, 50, 90))


ITEMS = {
    "food": (food, (255, 232, 196)),
    "flakes": (flakes, (255, 236, 206)),
    "worm": (worm, (255, 220, 218)),
    "brine": (brine, (255, 226, 234)),
    "wafer": (wafer, (222, 242, 208)),
    "golden": (golden, (255, 244, 196)),
    "pet": (pet, (255, 224, 234)),
    "play": (play, (216, 232, 255)),
}


def main():
    out = []
    for name, (fn, tint) in ITEMS.items():
        p = OUT + "req_%s.png" % name
        Image.fromarray(compose(tint, fn())).save(p)
        out.append(p)
    hd_pipeline.register_native(out)
    print("request bubbles:", len(out))


if __name__ == "__main__":
    main()
