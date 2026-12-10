"""OLIVE the shopkeeper (octopus), drawn natively at 4x detail (128 PPU).

    python olive_hd_art.py

Same design, pose and proportions as care_art.olive() (44x44 art box, the same walk/idle/wave
frames), but painted with smooth shapes on the fine grid instead of single pixels: oval eyes with
a catch-light, a curved smile, a woven straw hat, a leafy potted sprout, suckers along the arms,
a 2px outline and a soft dithered volume light. Portraits are drawn at 8x (the 1x portraits were
2x). Output overwrites Assets/Resources/Olive/*.png (GUIDs kept) and is registered as native HD.
"""
import math
import os

import numpy as np
from PIL import Image

import care_art
import hd_pipeline
from fish_kit import outline_of
from prop_kit import hd_light

OW, OH = care_art.OW, care_art.OH
P = care_art.O_PAL
OUT_COL = care_art.O_OUT
D = care_art.RES + "Olive/"


class Canvas:
    def __init__(self, S):
        self.S = S
        iy, ix = np.mgrid[0:OH * S, 0:OW * S]
        self.xs = (ix + 0.5) / S - 0.5          # art coords: art pixel x is centred on x
        self.ys = (iy + 0.5) / S - 0.5
        self.rgb = np.zeros((OH * S, OW * S, 3), int)
        self.a = np.zeros((OH * S, OW * S), bool)
        self.part = np.zeros((OH * S, OW * S), np.int8)   # 1 = soft body (gets the volume light)

    def ell(self, cx, cy, rx, ry):
        return ((self.xs + 0.5 - cx) / rx) ** 2 + ((self.ys + 0.5 - cy) / ry) ** 2 <= 1.0

    def paint(self, m, col, only_empty=False, part=0):
        if only_empty: m = m & ~self.a
        self.rgb[m] = col; self.a |= m
        self.part[m] = part

    def seg(self, x0, y0, x1, y1, r):
        """capsule from (x0,y0) to (x1,y1), radius r (art px)."""
        px, py = self.xs + 0.5, self.ys + 0.5
        dx, dy = x1 - x0, y1 - y0
        t = np.clip(((px - x0) * dx + (py - y0) * dy) / max(1e-6, dx * dx + dy * dy), 0, 1)
        return np.hypot(px - (x0 + t * dx), py - (y0 + t * dy)) <= r


# Octopus arm motion (references: arm-swimming / "medusoid" jetting studies - the arm crown opens
# slowly like an umbrella, then snaps shut in a fast power stroke with the tips trailing; at rest a
# gentle wave travels from each arm's base to its tip and the tips curl and uncurl).
SWIM_SPREAD = [0.15, 0.35, 0.6, 0.85, 1.0, 0.55, 0.12, 0.0]     # 8-frame swim cycle: open slowly, snap shut
SWIM_LAG = [0.0, 0.05, 0.1, 0.1, 0.0, 0.7, 0.9, 0.35]           # tips lag behind while the crown closes
IDLE_FRAMES, SWIM_FRAMES = 8, 8


def arm_path(state, k, i, s, x0, y0):
    """centre-line points (x, y, radius, t) of crawling arm i (s = -1..1 across the body)."""
    pts = []
    if state == "swim":
        sp, lag = SWIM_SPREAD[k], SWIM_LAG[k]
        base_ang = s * (0.12 + 0.9 * sp) - 0.05                    # barely swept back (she faces right)
        x, y, L, n = x0, y0, 17.0, 51
        for step in range(n + 1):
            t = step / n
            ang = base_ang * (1 + lag * t * 1.4) + 0.12 * s * math.sin(t * 3.2 - k * 0.8) * t
            pts.append((x + 0.5, y + 0.5, 2.3 * (1 - t) + 0.55, t))
            x += math.sin(ang) * L / n; y += math.cos(ang) * L / n
        return pts
    phase = 2 * math.pi * k / (IDLE_FRAMES if state == "idle" else 2)
    reach = 0.0
    if state == "walk":
        reach = [0.0, 0.6, 1.0, 0.4][(k + i) % 4]
    else:
        reach = 0.32 + 0.12 * math.sin(phase + i)
    length = 13
    curl = 0.65 + 0.55 * math.sin(phase + i * 1.3)                # tips curl and uncurl
    for step in range(length * 3 + 1):
        t = step / (length * 3)
        x = x0 + s * (4 + reach * 5) * math.sin(t * 1.5) + (1.2 * reach * t if s > 0 else -1.2 * reach * t)
        y = y0 + t * (OH - 1 - y0) - (2.5 * reach * math.sin(t * math.pi) if state == "walk" else 0)
        if state != "walk":                                        # base-to-tip travelling wave
            x += 1.5 * t ** 1.3 * math.sin(2 * math.pi * 1.1 * t - phase - i * 0.8)
        if t > 0.8:
            x += s * (t - 0.8) * 10 * (curl if state != "walk" else 1)
            y -= (t - 0.8) * 6 * (curl if state != "walk" else 1)
        pts.append((x + 0.5, y + 0.5, 2.3 * (1 - t) + 0.6, t))
    return pts


def olive(state, k, S=4, blink=None):
    c = Canvas(S)
    cx, head_cy = 20.0, 18.0
    if blink is None: blink = state == "idle" and k == 1
    # ---- six arms, suckers on their undersides
    for i in range(6):
        s = (i - 2.5) / 2.5
        x0, y0 = cx + s * 5.5, 25.0
        col = P["m2"] if abs(s) > 0.7 else P["m1"]
        pts = arm_path(state, k, i, s, x0, y0)
        arm = np.zeros_like(c.a)
        for (xa, ya, ra, _), (xb, yb, rb, _) in zip(pts, pts[1:]):
            arm |= c.seg(xa, ya, xb, yb, (ra + rb) / 2)
        c.paint(arm, col, only_empty=True, part=1)
        for j, (x, y, r, t) in enumerate(pts):
            if j % 5 == 3 and t < 0.8:
                c.paint(c.ell(x, y + r * 0.55, 0.55, 0.45) & arm, P["suc"])
    # ---- the arm holding the potted plant (waves on "wave")
    lift = [0, 3][k] if state == "wave" else 0
    pts = []
    for step in range(31):
        t = step / 30
        pts.append((cx + 7 + t * 9 + 0.5, 24 - t * (10 + lift) + math.sin(t * 3) * 1.5 + 0.5, 1.9 * (1 - t) + 0.9))
    arm = np.zeros_like(c.a)
    for (xa, ya, ra), (xb, yb, rb) in zip(pts, pts[1:]):
        arm |= c.seg(xa, ya, xb, yb, (ra + rb) / 2)
    c.paint(arm, P["m1"], only_empty=True, part=1)
    # pot: a tapered clay pot with a rim, lit on the left
    px, py = cx + 16 + 0.5, 12 - lift
    xs, ys = c.xs + 0.5, c.ys + 0.5
    half = 3.6 - (ys - py) * 0.32
    pot = (ys >= py + 0.4) & (ys <= py + 5.0) & (np.abs(xs - px) <= half)
    c.paint(pot, P["pot"])
    c.paint(pot & (xs > px + 0.4), P["pot2"])
    rim = (ys >= py - 0.2) & (ys <= py + 1.0) & (np.abs(xs - px) <= 4.4)
    c.paint(rim, P["pot2"])
    c.paint(rim & (ys < py + 0.35) & (xs < px + 1), P["pot"])
    # leaves + flower
    stem = c.seg(px, py, px + 0.1, py - 4.2, 0.35)
    c.paint(stem, P["leaf2"])
    for lx, ly, ang, col in ((-2.2, -1.8, 2.5, "leaf"), (-1.2, -3.0, 2.1, "leaf2"), (1.4, -3.0, 0.9, "leaf"),
                             (2.4, -1.9, 0.5, "leaf2"), (-3.0, -3.2, 2.8, "leaf2"), (3.0, -3.4, 0.3, "leaf")):
        ex, ey = px + lx, py + ly
        ca, sa = math.cos(ang), math.sin(ang)
        u = (xs - ex) * ca + (ys - ey) * sa
        v = -(xs - ex) * sa + (ys - ey) * ca
        leaf = (u / 1.25) ** 2 + (v / 0.6) ** 2 <= 1
        c.paint(leaf, P[col])
        c.paint(leaf & (np.abs(v) < 0.12) & (np.abs(u) < 0.9), P["leaf2"] if col == "leaf" else P["leaf"])
    for fa in range(5):
        a = fa * 2 * math.pi / 5
        c.paint(c.ell(px + math.cos(a) * 0.7, py - 5.0 + math.sin(a) * 0.7, 0.55, 0.55), P["flower"])
    c.paint(c.ell(px, py - 5.0, 0.4, 0.4), P["hat"])
    # ---- head (mantle), four soft shading bands like the 1x art
    breathe = (0.2 + 0.2 * math.sin(2 * math.pi * k / IDLE_FRAMES)) if state == "idle" else         (0.3 * SWIM_SPREAD[k] if state == "swim" else 0.0)
    head = c.ell(cx, head_cy, 8.6 + breathe, 9.0 + breathe)
    sh = (xs - cx) / 9 * 0.45 + (ys - head_cy) / 9
    hcol = np.where((sh < -0.5)[..., None], P["m0"], np.where((sh < 0.15)[..., None], P["m1"],
                    np.where((sh < 0.65)[..., None], P["m2"], P["m3"])))
    c.rgb[head] = hcol[head]; c.a |= head; c.part[head] = 1
    # spots on the mantle
    for sx, sy, r in ((cx - 4.5, head_cy - 3.5, 0.6), (cx + 3.8, head_cy - 4.6, 0.5), (cx + 5.6, head_cy + 0.5, 0.45), (cx - 6.2, head_cy + 1.2, 0.4)):
        c.paint(c.ell(sx, sy, r, r) & head, P["m0"] if sy < head_cy - 2 else P["m1"], part=1)
    # ---- face: oval eyes with a catch-light, rosy cheeks, a curved smile
    ey = int(head_cy + 2) + 0.5
    for ex in (int(cx - 5) + 1.5, int(cx + 2) + 1.5):
        if blink:
            lid = (np.abs(ys - (ey + 0.25) - 0.18 * ((xs - ex) / 1.4) ** 2 * -1) < 0.28) & (np.abs(xs - ex) < 1.45)
            c.paint(lid, P["m3"])
        else:
            c.paint(c.ell(ex, ey, 1.55, 1.7), P["ew"])
            c.paint(c.ell(ex + 0.45, ey + 0.1, 1.0, 1.15), P["ep"])
            c.paint(c.ell(ex + 0.75, ey - 0.45, 0.38, 0.38), P["ew"])
        chx = ex - 2.3 if ex < cx else ex + 2.2
        c.paint(c.ell(chx, ey + 2.1, 0.95, 0.55), P["cheek"])
    mx, my = cx + 0.5, ey + 3.0
    # a U-shaped smile (ends up), darker than the shadow band it sits on
    smile = (np.abs((ys - my) - (0.9 - 0.9 * ((xs - mx) / 1.5) ** 2)) < 0.26) & (np.abs(xs - mx) < 1.45)
    c.paint(smile, (22, 66, 58))
    # ---- straw sun hat: woven brim + crown, a green band, a sprout on top
    brim = c.ell(cx + 0.5, head_cy - 6.5 + 0.5, 13.0, 2.2)
    weave = ((xs + ys) % 1.5) < 0.5
    c.paint(brim, P["hat"]); c.paint(brim & weave, P["hat2"])
    crown = c.ell(cx + 0.5, head_cy - 9.5 + 0.5, 6.5, 3.6) & (ys < head_cy - 6.5)
    weave2 = ((xs * 2 + ys) % 1.5) < 0.5
    c.paint(crown, P["hat"]); c.paint(crown & weave2, P["hat2"])
    band = (np.abs(ys - (head_cy - 6.6)) < 0.45) & (np.abs(xs - (cx + 0.5)) < 6.5) & crown | \
           (np.abs(ys - (head_cy - 6.6)) < 0.45) & (np.abs(xs - (cx + 0.5)) < 6.5)
    c.paint(band & (c.a), P["band"])
    sway = (1 if k else 0) if state == "walk" else 0
    top = head_cy - 12.6
    c.paint(c.seg(cx + 1.5, top, cx + 1.5 + sway * 0.8, top - 4.0, 0.33), P["leaf2"])
    for lx, ly, ang in ((-1.1, -4.4, 2.6), (1.6, -4.9, 0.4)):
        ex2, ey2 = cx + 1.5 + sway * 0.8 + lx, top + ly
        ca, sa = math.cos(ang), math.sin(ang)
        u = (xs - ex2) * ca + (ys - ey2) * sa
        v = -(xs - ex2) * sa + (ys - ey2) * ca
        c.paint((u / 1.3) ** 2 + (v / 0.62) ** 2 <= 1, P["leaf"])
    # ---- finish: volume light on the soft body, 2px outline (proportional on portraits)
    img = np.zeros(c.rgb.shape[:2] + (4,), np.uint8)
    img[c.a, :3] = c.rgb[c.a]; img[c.a, 3] = 255
    img = hd_light(img.astype(int), c.part == 1, 0.2, 1.6 * S, cell=max(2, S // 4)).astype(np.uint8)
    ol = outline_of(c.a, max(2, S // 2))
    img[ol, :3] = OUT_COL; img[ol, 3] = 255
    return img


def main():
    out = []

    def save(im, name):
        Image.fromarray(im).save(D + name); out.append(D + name)

    for k in range(4):
        save(olive("walk", k), "walk_%d.png" % k)
    for k in range(IDLE_FRAMES):
        save(olive("idle", k, blink=(k == IDLE_FRAMES - 1)), "idle_%d.png" % k)   # one blink per cycle
    for k in range(SWIM_FRAMES):
        save(olive("swim", k), "swim_%d.png" % k)
    for k in range(2):
        save(olive("wave", k), "wave_%d.png" % k)
        save(olive("idle", k, 8), "portrait_idle_%d.png" % k)
        save(olive("wave", k, 8), "portrait_wave_%d.png" % k)
    hd_pipeline.register_native(out)
    print("Olive drawn at 4x:", len(out), "frames")


if __name__ == "__main__":
    main()
