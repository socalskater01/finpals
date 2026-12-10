"""OLIVE's new wares - garden pieces, two new friends and three TIDAL showpieces - drawn with the
shared FINPALS painter on the 1x grid (1 art px = 4x4 file px, saved at 128 PPU).

    python olive_items_art.py        # art + a preview sheet (mockups/olive_items_preview.png)

Then in Unity: FINPALS > Build Olive Items.

  GARDEN   bubble_coral (common)  lantern_shell (common)  glow_mushrooms (rare)  sea_anemone (rare)
           crystal_kelp (ultra rare)  moonflower (mythic)
  FRIENDS  sea_bunny (rare critter)  axolotl (ultra rare critter)
  TIDAL    mermaid  whirlpool  storm_clam
Every piece: frames <id>_<n>.png, optional additive glow <id>_glow_<n>.png, shop icon UI/olive_<id>.png.
"""
import math
import os

import numpy as np
from PIL import Image

import pixel_painter as pp
from pixel_painter import Painter, RAMPS, INK, WHITE
import eels_art                                   # shared ramps (sand, aqua, lilac, skin, night...) + save helpers
from eels_art import rect, box

ROOT = eels_art.ROOT
OUT = "Assets/Resources/OliveItems/"
UI = "Assets/Resources/UI/"
written = []

RAMPS.update({
    "crystal": [(70, 80, 170), (130, 170, 240), (186, 226, 255), (245, 255, 255)],
    "volt":    [(20, 40, 120), (40, 120, 240), (110, 210, 255), (230, 255, 255)],
    "clamshell": [(40, 26, 80), (82, 56, 150), (130, 100, 206), (196, 170, 246)],
    "moon":    [(120, 120, 170), (200, 206, 240), (234, 238, 255), (255, 255, 255)],
    "coralpk": [(120, 30, 70), (220, 80, 120), (250, 140, 160), (255, 210, 210)],
    "bunny":   [(170, 160, 130), (236, 230, 206), (250, 248, 232), (255, 255, 250)],
    "axo":     [(176, 80, 110), (246, 150, 172), (255, 196, 206), (255, 236, 240)],
    "foam":    [(60, 150, 190), (130, 214, 236), (200, 244, 250), (255, 255, 255)],
    "deepsea": [(8, 20, 50), (16, 50, 96), (26, 90, 140), (60, 150, 190)],
})


def save(img, rel):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(pp.to_screen(img, 4)).save(path)
    written.append(rel)


def halo(w, h, cx, cy, rx, ry, col, alphas=(12, 22, 34, 48, 64, 84, 110), shrink=(1.0, 0.86, 0.72, 0.58, 0.45, 0.33, 0.22)):
    """a stepped (pixel-banded) soft glow for the additive glow layer."""
    out = np.zeros((h, w, 4), np.uint8)
    iy, ix = np.mgrid[0:h, 0:w]
    d = ((ix + 0.5 - cx) / rx) ** 2 + ((iy + 0.5 - cy) / ry) ** 2
    for a, s in zip(alphas, shrink):
        m = d <= s * s
        out[m, :3] = col; out[m, 3] = a
    return out


def star(p, mat, cx, cy, r, pts=5, inner=0.45, rot=-math.pi / 2):
    poly = []
    for i in range(pts * 2):
        a = rot + i * math.pi / pts
        rr = r if i % 2 == 0 else r * inner
        poly.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    p.poly(mat, poly, grad=((cx - r, cy - r, 0.95), (cx + r, cy + r, 0.25)))


def alpha_of(img, p, mats, a):
    m = np.isin(p.mat, mats)
    img[m & (img[..., 3] > 0), 3] = a
    return img


# ============================================================ GARDEN
def bubble_coral(f):
    """a rock crowded with round, bubbly pink polyps (they puff up a little in turn)."""
    p = Painter(28, 22)
    p.ellipse("stone", 14, 20, 13, 4, dome=0.8)
    polyps = [(6, 15, 3.6), (11, 11, 4.2), (17, 12, 4.0), (22, 15, 3.4), (14, 6.5, 3.6), (9, 17, 3.0), (19, 18, 3.0), (20, 7, 2.6)]
    for i, (x, y, r) in enumerate(polyps):
        rr = r + (0.5 if (i + f) % 3 == 0 else 0)
        p.ellipse("coralpk", x, y, rr, rr)
        p.mark((p.X - (x - rr * 0.35)) ** 2 + (p.Y - (y - rr * 0.35)) ** 2 <= 0.6, color=WHITE)
    return p.finish()


def lantern_shell(f):
    """a conch on its side with a little warm light glowing inside its mouth."""
    p = Painter(22, 16)
    p.ellipse("sand", 11, 15, 10, 2.2, dome=0.4)
    p.ellipse("cream", 9, 9, 8, 5.2, ang=-0.25)
    p.poly("cream", [(13, 5), (21, 8), (14, 12)], grad=((13, 5, 0.9), (21, 10, 0.3)))
    for t in range(3):
        p.line([(4 + t * 3, 5 + t * 0.4), (6 + t * 3, 13 - t * 0.3)], 1, tone=1, only=p.mat == "cream")
    p.ellipse("gold", 6.2, 10, 3.2, 2.6, dome=0.2)
    flick = [0, 1, 0, 2][f]
    p.mark((p.X - 6) ** 2 + (p.Y - 10) ** 2 <= 2.2 + flick * 0.8, color=(255, 250, 200))
    return p.finish()


def glow_mushrooms(f):
    p = Painter(28, 22)
    p.ellipse("moss", 14, 20.5, 12, 2.5, dome=0.5)
    for (x, y, r, h) in ((7, 11, 5.0, 8), (17, 7, 6.2, 12), (23.5, 13, 3.6, 6)):
        p.tube("cream", [(x, 20), (x + 0.5, 20 - h)], 1.4, 1.1)
        p.ellipse("glow", x, y, r, r * 0.62, dome=0.9)
        p.mark(box(p, x - r, y + r * 0.3, x + r, y + r * 0.62) & (p.mat == "glow"), tone=0)   # gills under the cap
        for k, (dx, dy) in enumerate(((-0.45, -0.1), (0.2, -0.3), (0.5, 0.05), (-0.1, 0.15))):
            on = (k + f) % 2 == 0
            sx, sy = x + dx * r, y + dy * r
            p.mark(box(p, sx - 0.5, sy - 0.5, sx + 0.5, sy + 0.5) & (p.mat == "glow"), color=(220, 255, 240) if on else (120, 240, 200))
    return p.finish()


def sea_anemone(f):
    """a soft column and a crown of pink-tipped tentacles swaying in the current."""
    p = Painter(28, 26)
    p.ellipse("stone", 14, 24.5, 9, 2.4, dome=0.5)
    p.ellipse("rose", 14, 19, 6, 6, dome=0.8)
    ph = f / 4 * 2 * math.pi
    for i in range(11):
        u = (i - 5) / 5
        bx = 14 + u * 5.5
        pts = []
        for k in range(6):
            t = k / 5
            sway = math.sin(ph + i * 0.7 + t * 2.0) * 2.2 * t
            pts.append((bx + u * 7 * t + sway, 15 - t * (10 - abs(u) * 3)))
        p.tube("pink", pts, 1.3, 0.9)
        tx, ty = pts[-1]
        p.ellipse("magenta", tx, ty, 1.3, 1.3)
    p.ellipse("rose", 14, 15.5, 4.5, 2, dome=0.5)
    p.ellipse("magenta", 14, 15.3, 2, 0.9, dome=0)
    return p.finish()


def crystal_kelp(f):
    """tall crystal blades - see-through, with a glint that climbs up them."""
    p = Painter(22, 48)
    p.ellipse("stone", 11, 46, 8, 2.4, dome=0.6)
    blades = [(-0.25, 40, 2.6), (0.12, 44, 3.0), (0.32, 30, 2.2), (-0.5, 26, 2.0)]
    for i, (lean, h, w) in enumerate(blades):
        bx = 11 + lean * 6
        pts = [(bx - w, 46), (bx + w, 46), (bx + lean * h * 0.5 + w * 0.4, 46 - h), (bx + lean * h * 0.5, 46 - h - 3)]
        p.poly("crystal", pts, grad=((bx - w, 0, 0.95), (bx + w, 0, 0.2)))
        glint_y = 46 - ((f / 6 + i * 0.27) % 1.0) * h
        p.line([(bx - w, glint_y + 1.5), (bx + w + 2, glint_y - 1.5)], 1, color=WHITE, only=p.mat == "crystal")
    img = p.finish()
    return alpha_of(img, p, ["crystal"], 210)


def moonflower(f):
    """a pale flower on a tall stem that slowly opens (and glows), then closes again."""
    p = Painter(26, 38)
    p.ellipse("moss", 13, 36.5, 8, 2, dome=0.5)
    p.tube("green", [(13, 37), (12, 28), (14, 20), (13, 14)], 1.1, 0.9)
    p.ellipse("green", 9, 27, 4, 1.6, ang=0.5)
    p.ellipse("green", 17, 22, 4, 1.6, ang=-0.5)
    open_ = [0.0, 0.25, 0.55, 0.85, 1.0, 1.0, 0.75, 0.35][f]
    cx, cy = 13, 11
    n = 6
    for i in range(n):
        a = -math.pi / 2 + (i - (n - 1) / 2) * (0.35 + 0.42 * open_)
        L = 6.5 + 2.5 * open_
        tx, ty = cx + math.cos(a) * L, cy + math.sin(a) * L * (0.8 + 0.2 * open_)
        p.tube("moon", [(cx, cy + 1), ((cx + tx) / 2, (cy + ty) / 2), (tx, ty)], 1.4 + open_ * 0.9, 0.9)
    if open_ > 0.3:
        p.ellipse("gold", cx, cy, 1.6 + open_, 1.3 + open_ * 0.6)
        p.mark(box(p, cx - 0.5, cy - 1.5, cx + 0.5, cy - 0.5), color=(255, 255, 220))
    p.ellipse("green", cx, cy + 2, 2.2, 1.6)
    return p.finish()


# ============================================================ FRIENDS
def sea_bunny(f, idle=False):
    """a fluffy little sea slug with two black-tipped 'ears'. Crawls by bunching up and stretching."""
    S = 1.3
    p = Painter(21, 15)
    def P(x, y): return x * S, y * S
    stretch = 0.0 if idle else [0.0, 1.0][f]
    L = 5.5 + stretch
    p.ellipse("bunny", *P(8, 8.5), L * S, (3.2 - stretch * 0.5) * S, dome=0.9)
    p.ellipse("bunny", *P(8 + L - 1.5, 9.5), 2 * S, 1.6 * S)
    wig = (f % 2) * 0.7 if idle else 0
    p.tube("bunny", [P(10, 6.2), P(10.5 + wig, 2.6)], 1.2, 1.0)
    p.tube("bunny", [P(12.4, 6.4), P(13.6, 3.0 - wig)], 1.2, 1.0)
    for (x, y) in (P(10.5 + wig, 2.6), P(13.6, 3.0 - wig)):                                       # black ear tips
        p.mark((p.X - x) ** 2 + (p.Y - y) ** 2 <= 1.6, color=INK)
    for (x, y) in ((5, 7), (7, 9.5), (9, 7.5), (4, 9.5), (11, 9), (6.5, 6)):                      # the dots
        x, y = P(x, y)
        p.mark(box(p, x - 0.5, y - 0.5, x + 0.5, y + 0.5) & (p.mat == "bunny"), color=(60, 50, 40))
    p.eye(*P(12.4, 7.8), 1.0)
    p.mark(box(p, 13.5 * S, 9 * S, 13.5 * S + 1, 9 * S + 1), color=(246, 150, 160))
    return p.finish()


def axolotl(f, mode="walk"):
    """a pink axolotl with feathery magenta gills and a smile. walk 0-3, idle 0-1, blink, happy."""
    p = Painter(30, 16)
    ph = f / 4 * 2 * math.pi
    tail_sway = math.sin(ph) * 1.2 if mode == "walk" else math.sin(f * math.pi) * 0.6
    # tail fin
    p.poly("axo", [(9, 9), (1, 7 + tail_sway), (2, 10.5 + tail_sway), (9, 12)], grad=((1, 0, 0.9), (9, 0, 0.4)))
    # back legs
    lk = [0, 1, 0, -1][f % 4] if mode == "walk" else 0
    p.tube("axo", [(11, 11), (10 + lk, 14.5)], 1.1, 0.9)
    # body
    p.ellipse("axo", 15, 10, 7, 3.2)
    p.tube("axo", [(19, 11), (20 - lk, 14.5)], 1.1, 0.9)
    # gills behind the head
    gw = 0.6 * math.sin(ph * 2) if mode == "walk" else (0.8 if f % 2 else -0.4)
    for i, (ex, ey) in enumerate(((19.5, 0.8), (16.8, 2.4), (15.0, 5.0))):    # three feathery gills fanning out behind the cheek
        tip = (ex - gw * 0.5, ey - gw * 0.4 * (1 - i))
        p.tube("magenta", [(21.5, 6.5), ((21.5 + tip[0]) / 2, (6.5 + tip[1]) / 2 - 0.6), tip], 1.1, 0.8)
        for k in (0.5, 0.85):
            bx, by_ = 21.5 + (tip[0] - 21.5) * k, 6.5 + (tip[1] - 6.5) * k
            p.mark(box(p, bx - 0.5, by_ - 1.5, bx + 0.5, by_ - 0.5), color=RAMPS["magenta"][3])
    # head
    p.ellipse("axo", 24, 8.5, 5, 4.2)
    if mode == "blink":
        p.mark(box(p, 23, 7, 25, 8) | box(p, 26.5, 7, 28.5, 8), color=INK)
    elif mode == "happy":
        p.line([(23, 8), (24, 7), (25, 8)], 1, color=INK)
        p.line([(26.5, 8), (27.5, 7), (28.5, 8)], 1, color=INK)
    else:
        p.eye(24, 7.6, 1.0)
        p.eye(27.6, 7.6, 1.0)
    p.line([(24.5, 10.6), (26, 11.4), (27.5, 10.6)], 1, color=(150, 50, 80))                       # smile
    p.mark(box(p, 22, 9.5, 23.5, 10.5) | box(p, 28, 9.5, 29.5, 10.5), color=(255, 120, 150))       # blush
    return p.finish()


# ============================================================ TIDAL
def mermaid(f, wave=False):
    """MARINA on a glowing coral rock. 8-frame loop: her hair sways, her tail flicks and a sparkle of
    light runs down her scales. wave: she waves."""
    W, H = 38, 44
    p = Painter(W, H)
    t = f / 8 * 2 * math.pi
    sway = math.sin(t)
    # rock + glowing coral
    p.ellipse("night", 19, 40, 16, 5, dome=0.8)
    p.ellipse("stone", 19, 39, 15, 5, dome=0.8)
    p.ellipse("stone", 11, 37, 7, 5, dome=0.9)
    p.tube("glow", [(31, 39), (33, 33), (31, 30)], 1.1, 0.8)
    p.tube("pink", [(5, 40), (3, 35), (5, 32)], 1.1, 0.8)
    p.ellipse("glow", 31, 30, 1.4, 1.4); p.ellipse("pink", 5, 32, 1.4, 1.4)
    hx, hy = 15, 27
    tail = [(hx, hy), (hx + 4, hy + 5), (hx + 10, hy + 7), (hx + 15, hy + 5 - sway * 0.8), (hx + 18, hy + 1 - sway * 1.6)]
    p.tube("aqua", tail, 3.8, 1.6)
    fx, fy = tail[-1]
    p.poly("aqua", [(fx, fy), (fx + 7, fy - 6 - sway), (fx + 3.5, fy - 0.5), (fx + 7, fy + 3.5 - sway)],
           grad=((fx, fy - 4, 0.95), (fx + 7, fy + 3, 0.25)))
    # scales: little arcs, and a glint that runs down the tail
    for k in range(9):
        u = k / 9 * (len(tail) - 1)
        i = min(int(u), len(tail) - 2); v = u - i
        a, b = tail[i], tail[i + 1]
        cx, cy = a[0] + (b[0] - a[0]) * v, a[1] + (b[1] - a[1]) * v
        glint = abs(k - (f % 8) * 9 / 8) < 0.8
        p.mark(box(p, cx - 0.5, cy - 1.5, cx + 0.5, cy - 0.5) & (p.mat == "aqua"), color=WHITE if glint else RAMPS["foam"][2])
    # hair behind
    p.ellipse("magenta", hx - 1 - sway * 0.6, 16, 7, 8.5, dome=0.6)
    p.tube("magenta", [(hx - 6, 14), (hx - 8 - sway * 1.2, 21), (hx - 6 - sway, 27)], 2.6, 1.4)
    p.mark((p.mat == "magenta") & (np.abs(p.X - (hx - 4 - sway)) < 0.6), tone=3)
    # body + arms
    p.ellipse("skin", hx, 23, 3.8, 4.6)
    if wave:
        up = f % 2
        p.tube("skin", [(hx + 3, 21), (hx + 7, 16), (hx + 8 + up, 11)], 1.2, 1.0)
        p.ellipse("skin", hx + 8 + up, 10.5, 1.7, 1.7)
    else:
        p.tube("skin", [(hx + 3, 21), (hx + 6, 24), (hx + 7, 27)], 1.2, 1.0)
    p.tube("skin", [(hx - 3, 21), (hx - 5, 25), (hx - 4, 28)], 1.2, 1.0)
    p.ellipse("lilac", hx - 1.7, 23, 1.9, 1.6); p.ellipse("lilac", hx + 1.9, 23, 1.9, 1.6)
    # head + crown of shells and a pearl
    p.ellipse("skin", hx, 14, 5.4, 5.2)
    p.ellipse("magenta", hx - 0.5, 10.4, 5.8, 3.4, dome=0.7)
    p.tube("magenta", [(hx + 4.2, 10), (hx + 6.2, 14)], 1.9, 1.2)
    star(p, "gold", hx - 3.5, 8.8, 2.4)
    p.ellipse("gold", hx + 1, 7.6, 1.6, 1.6); p.ellipse("lilac", hx + 1, 7.4, 1.0, 1.0)
    p.eye(hx - 2, 14.5, 1.15); p.eye(hx + 2.3, 14.5, 1.15)
    p.mark(box(p, hx - 4.6, 16, hx - 2.6, 17) | box(p, hx + 3, 16, hx + 5, 17), color=(246, 140, 160))
    p.mark(box(p, hx - 0.5, 17, hx + 1.5, 18), color=(150, 50, 70))
    return p.finish()


def whirlpool(f):
    """a TIDAL WHIRLPOOL on the sand: foam arms spiral round a deep glowing eye, and a twisting
    spout of water climbs out of it. 8 frames = one full turn of the arms."""
    W, H = 60, 46
    p = Painter(W, H)
    cx, cy = 30, 38
    rot = f / 8 * 2 * math.pi
    # the basin
    p.ellipse("deepsea", cx, cy, 27, 7.5, dome=0.2)
    # spiral foam arms (drawn as short tubes along log spirals, squashed into the ellipse)
    for arm in range(3):
        pts = []
        for k in range(14):
            t = k / 13
            a = rot + arm * 2 * math.pi / 3 + t * 4.2
            r = 3 + t * 22
            pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r * 0.27))
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            p.tube("foam", [(x0, y0), (x1, y1)], 0.9 + 0.3 * (abs(x0 - cx) / 27), 0.9)
    # the eye
    p.ellipse("glow", cx, cy, 6, 2, dome=0.3)
    p.ellipse("night", cx, cy, 3.5, 1.1, dome=0)
    # the twisting spout
    for k in range(16):
        t = k / 15
        y = cy - 2 - t * 33
        x = cx + math.sin(rot * 2 + t * 6.5) * (1.5 + t * 3.5)
        p.ellipse("foam" if k % 3 else "aqua", x, y, 2.2 + t * 2.2, 1.5, dome=0.6)
    for k in range(5):
        t = k / 4
        y = cy - 6 - t * 28
        x = cx + math.sin(rot * 2 + t * 6.5 + 1.6) * (1.5 + t * 3.5)
        p.mark(box(p, x - 0.5, y - 0.5, x + 0.5, y + 0.5) & (p.mat != ""), color=WHITE)
    img = p.finish()
    img = alpha_of(img, p, ["deepsea"], 230)
    return alpha_of(img, p, ["foam", "aqua"], 235)


def storm_clam(f):
    """the STORM PEARL CLAM. 0 shut, 1-3 opening, 4-6 open with lightning crackling round the
    storm pearl (three different bolts)."""
    W, H = 48, 38
    p = Painter(W, H)
    open_ = [0, 0.35, 0.7, 1, 1, 1, 1][f]
    cx, by = 24, 33
    p.ellipse("sand", cx, 35.5, 22, 3, dome=0.4)
    # bottom shell (wavy rim)
    p.ellipse("clamshell", cx, by - 4, 20, 7, dome=0.8)
    for i in range(7):
        x = cx - 17 + i * 5.7
        p.ellipse("clamshell", x, by - 8 + abs(i - 3) * 0.6, 3.2, 2.6)
    if open_ > 0:
        # inside: pearly mantle + the storm pearl
        p.ellipse("lilac", cx, by - 9, 16, 3 + 3 * open_, dome=0.4)
        pr = 4.6
        py = by - 10 - 2 * open_
        p.ellipse("volt", cx, py, pr, pr)
        p.mark((p.X - (cx - 1.6)) ** 2 + (p.Y - (py - 1.6)) ** 2 <= 1.5, color=WHITE)
    # top shell, lifted and tipped back
    lift = 15 * open_
    top_y = by - 10 - lift
    p.ellipse("clamshell", cx, top_y, 20, 7 - 2 * open_, dome=0.9)
    for i in range(7):
        x = cx - 17 + i * 5.7
        p.ellipse("clamshell", x, top_y + 4.5 - open_ * 2 - abs(i - 3) * 0.5, 3.2, 2.4)
    for i in range(-3, 4):                                                     # ribs
        p.line([(cx + i * 2, top_y - 6 + open_ * 2), (cx + i * 5.2, top_y + 4)], 1, tone=1, only=p.mat == "clamshell")
    img = p.finish()
    if f >= 4:
        # lightning: jagged white-blue bolts from the pearl to the shells (drawn on top)
        rng = np.random.RandomState(f * 7)
        py = by - 12
        for b in range(3):
            x, y = cx, py
            ang = [-2.4, -0.7, -1.6][(b + f) % 3] + rng.uniform(-0.3, 0.3)
            for s in range(7):
                nx = x + math.cos(ang) * 2 + rng.uniform(-1.2, 1.2)
                ny = y + math.sin(ang) * 2 + rng.uniform(-1.2, 1.2)
                for k in range(4):
                    xx = int(round(x + (nx - x) * k / 3)); yy = int(round(y + (ny - y) * k / 3))
                    if 0 <= xx < W and 0 <= yy < H:
                        img[yy, xx, :3] = (240, 255, 255) if s < 4 else (120, 210, 255); img[yy, xx, 3] = 255
                x, y = nx, ny
    return img


def spark(kind):
    """tiny white sparkle sprites (tinted + additive in game)."""
    if kind == 0:
        a = np.zeros((3, 3, 4), np.uint8)
        for y, x in ((0, 1), (1, 0), (1, 1), (1, 2), (2, 1)): a[y, x] = (255, 255, 255, 255)
        a[1, 1, 3] = 255
        return a
    a = np.zeros((5, 5, 4), np.uint8)
    for y, x in ((0, 2), (1, 2), (2, 0), (2, 1), (2, 2), (2, 3), (2, 4), (3, 2), (4, 2)): a[y, x] = (255, 255, 255, 200)
    a[2, 2, 3] = 255
    return a


# ============================================================ icons + write
def icon_of(img, max_w=43, max_h=34):
    """the shop card picture: as is if it fits the card, else shrunk to fit (re-hardened edges)."""
    h, w = img.shape[:2]
    if w <= max_w * 2 and h <= max_h:
        return img
    k = min(max_w * 2 / w, max_h / h)
    sm = np.array(Image.fromarray(img).resize((max(1, round(w * k)), max(1, round(h * k))), Image.BOX))
    sm[..., 3] = np.where(sm[..., 3] > 110, 255, 0)
    return sm


ITEMS = {
    # id: (frames, glow (col, cx, cy, rx, ry) or None)
    "bubble_coral": ([bubble_coral(f) for f in range(3)], None),
    "lantern_shell": ([lantern_shell(f) for f in range(4)], ((255, 170, 70), 6, 10, 9, 7)),
    "glow_mushrooms": ([glow_mushrooms(f) for f in range(2)], ((80, 255, 210), 14, 10, 15, 11)),
    "sea_anemone": ([sea_anemone(f) for f in range(4)], None),
    "crystal_kelp": ([crystal_kelp(f) for f in range(6)], ((150, 220, 255), 11, 26, 12, 24)),
    "moonflower": ([moonflower(f) for f in range(8)], ((220, 230, 255), 13, 11, 12, 11)),
    "mermaid": ([mermaid(f) for f in range(8)] + [mermaid(f, wave=True) for f in range(2)], ((120, 240, 230), 19, 26, 20, 19)),
    "whirlpool": ([whirlpool(f) for f in range(8)], ((60, 230, 220), 30, 34, 30, 14)),
    "storm_clam": ([storm_clam(f) for f in range(7)], ((90, 170, 255), 24, 20, 24, 18)),
}


def main():
    for iid, (frames, glow) in ITEMS.items():
        for i, fr in enumerate(frames):
            save(fr, OUT + "%s_%d.png" % (iid, i))
        if glow is not None:
            col, cx, cy, rx, ry = glow
            h, w = frames[0].shape[:2]
            save(halo(w, h, cx, cy, rx, ry, col), OUT + "%s_glow.png" % iid)
        icon_src = frames[0] if iid not in ("moonflower", "storm_clam") else frames[4]
        save(icon_of(icon_src), UI + "olive_%s.png" % iid)
    for i in range(2):
        save(sea_bunny(i), OUT + "sea_bunny_walk_%d.png" % i)
        save(sea_bunny(i, idle=True), OUT + "sea_bunny_idle_%d.png" % i)
    save(sea_bunny(0, idle=True), UI + "olive_sea_bunny.png")
    for i in range(4): save(axolotl(i), OUT + "axolotl_walk_%d.png" % i)
    for i in range(2): save(axolotl(i, "idle"), OUT + "axolotl_idle_%d.png" % i)
    save(axolotl(0, "blink"), OUT + "axolotl_blink.png")
    save(axolotl(0, "happy"), OUT + "axolotl_happy.png")
    save(axolotl(0, "idle"), UI + "olive_axolotl.png")
    for k in range(2): save(spark(k), OUT + "spark_%d.png" % k)

    # preview sheet
    tiles = [v[0][0] for v in ITEMS.values()] + [ITEMS["moonflower"][0][4], ITEMS["storm_clam"][0][5], ITEMS["mermaid"][0][8],
                                                 sea_bunny(0), sea_bunny(1), axolotl(0), axolotl(1), axolotl(0, "happy")]
    Wt = sum(t.shape[1] + 4 for t in tiles); Ht = max(t.shape[0] for t in tiles)
    sheet = np.zeros((Ht, Wt, 4), np.uint8); sheet[..., :3] = (26, 70, 80); sheet[..., 3] = 255
    x = 0
    for t in tiles:
        m = t[..., 3] > 0
        reg = sheet[Ht - t.shape[0]:, x:x + t.shape[1]]
        a = (t[..., 3:4] / 255.0)
        reg[..., :3] = np.where(m[..., None], (t[..., :3] * a + reg[..., :3] * (1 - a)).astype(np.uint8), reg[..., :3])
        x += t.shape[1] + 4
    os.makedirs(os.path.join(ROOT, "mockups"), exist_ok=True)
    Image.fromarray(pp.to_screen(sheet, 4)).save(os.path.join(ROOT, "mockups", "olive_items_preview.png"))
    import hd_pipeline
    hd_pipeline.register_native(written)
    print(len(written), "files")


if __name__ == "__main__":
    main()
