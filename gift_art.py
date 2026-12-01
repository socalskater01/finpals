"""Art for the golden gift chest, rewards, title-screen selection ring, bubble wipe and Gildfin.

    python gift_art.py

  Assets/Art/Gift/giftchest_{0..3}.png      closed / ajar / lifting / open (with glowing gold)
  Assets/Art/Gift/beam.png                  fan of light that bursts out when it opens (additive)
  Assets/Art/Gift/coin_{0..3}.png           spinning coin     Assets/Art/Gift/pearl.png, shell.png
  Assets/Art/Gift/chest_glow.png            warm glow under the chest
  Assets/Resources/UI/gift_icon.png         little chest for the title-screen hint
  Assets/Art/Title/ring_{s,m,l}_{0..7}.png  golden selection ring (rotating sparkles), 3 sizes
  Assets/Resources/UI/wipe_bubble_{0..2}.png  bubbles for the scene transition
  Gildfin (rare golden fish) icons made from the goldfish art mapped onto a gold ramp:
  Assets/Resources/UI/fish_gildfin(.png|_card|_mini), Assets/Art/Fish/Gildfin/shop.png
"""
import math
import os

import numpy as np
from PIL import Image

from prop_kit import EMPTY, compose, crop, ellipse, glow, grid, noise, render, rotate_ids, save, trim_ids

G = "Assets/Art/Gift/"
T = "Assets/Art/Title/"
UI = "Assets/Resources/UI/"
for d in (G, T, "Assets/Art/Fish/Gildfin"):
    os.makedirs(d, exist_ok=True)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0


# =============================================================================== GOLDEN CHEST
def chest():
    H, W = 40, 38
    (E, G0, G1, G2, G3, G4, RUBY, RUBYL, SAPH, SAPHL, EMER, KEY, INN, C0, C1, C2, SHINE) = range(17)
    pal = {G0: (255, 250, 214), G1: (255, 224, 112), G2: (238, 178, 52), G3: (186, 122, 28), G4: (122, 74, 22),
           RUBY: (214, 30, 64), RUBYL: (255, 126, 150), SAPH: (50, 98, 240), SAPHL: (156, 196, 255), EMER: (40, 196, 110),
           KEY: (70, 36, 10), INN: (60, 30, 14), C0: (255, 252, 200), C1: (255, 214, 80), C2: (214, 150, 30), SHINE: (255, 255, 255)}
    xs, ys = grid(H, W)

    def base(ids):
        box = (xs >= 3) & (xs <= 34) & (ys >= 26) & (ys <= 38)
        ids[box] = G2
        ids[box & (xs <= 7)] = G1
        ids[box & (xs >= 31)] = G3
        ids[box & ((ys == 26) | (ys == 38))] = G3
        ids[box & (ys == 27)] = G0                                  # rim catching the light
        for bx in (8, 28):                                          # ornate bands
            ids[box & (xs >= bx) & (xs <= bx + 2)] = G1
            ids[box & (xs == bx + 2)] = G3
        ids[box & (ys == 32) & (xs % 4 == 1) & (xs > 11) & (xs < 26)] = G3       # engraving
        ids[(np.abs(xs + 0.5 - 18.5) <= 2.2) & (ys >= 27) & (ys <= 31)] = G1     # lock plate
        ids[(np.abs(xs + 0.5 - 18.5) <= 0.6) & (ys >= 28) & (ys <= 30)] = KEY
        for (gx, gy, c, l) in ((5, 33, RUBY, RUBYL), (32, 33, SAPH, SAPHL)):
            ids[(np.abs(xs - gx) <= 1) & (np.abs(ys - gy) <= 1)] = c; ids[(xs == gx - 1) & (ys == gy - 1)] = l
        ids[box & (ys == 38)] = G4

    def lid(ids, top, sparkle=True):
        for y in range(top, top + 11):
            k = y - top
            x0, x1 = {0: (8, 29), 1: (6, 31), 2: (4, 33)}.get(k, (3, 34))
            m = (ys == y) & (xs >= x0) & (xs <= x1)
            ids[m] = G0 if k < 2 else (G1 if k < 5 else G2)
            ids[m & (xs >= 31)] = G3
            if k == 10: ids[m] = G3
            for bx in (8, 28):
                ids[m & (xs >= bx) & (xs <= bx + 2)] = G1 if k >= 2 else G0
                ids[m & (xs == bx + 2)] = G3
        gy = top + 5
        ids[(np.abs(xs + 0.5 - 18.5) <= 2) & (np.abs(ys + 0.5 - gy - 0.5) <= 2) & (np.abs(xs + 0.5 - 18.5) + np.abs(ys + 0.5 - gy - 0.5) <= 2.6)] = EMER
        ids[(xs == 18) & (ys == gy - 1)] = SHINE
        if sparkle:
            ids[(xs == 11) & (ys == top + 1)] = SHINE

    closed = np.zeros((H, W), int); lid(closed, 15); base(closed)
    ajar = np.zeros((H, W), int); lid(ajar, 12)
    gap = (xs >= 4) & (xs <= 33) & (ys >= 23) & (ys <= 25)
    ajar[gap] = INN; ajar[gap & (ys == 25)] = C1; ajar[gap & (ys == 25) & (noise(xs, ys, 3) > 0.5)] = C0
    base(ajar)
    lift = np.zeros((H, W), int); lid(lift, 6)
    gap = (xs >= 4) & (xs <= 33) & (ys >= 17) & (ys <= 25)
    lift[gap] = INN; lift[gap & (ys >= 22)] = C1; lift[gap & (ys >= 22) & (noise(xs, ys, 5) > 0.55)] = C0
    base(lift)
    op = np.zeros((H, W), int)
    panel = (xs >= 5) & (xs <= 32) & (ys >= 3) & (ys <= 24)          # lid thrown back
    op[panel] = G3; op[panel & ((ys == 3) | (xs == 5) | (xs == 32))] = G1
    op[panel & (ys == 4) & (xs > 5) & (xs < 32)] = G0
    op[panel & ((ys == 11) | (ys == 17))] = G4
    heap = ellipse(xs, ys, 18.5, 27, 15, 8) & (ys <= 26)
    n = noise(xs, ys, 11)
    op[heap] = C1; op[heap & (n > 0.7)] = C0; op[heap & (n < 0.2)] = C2
    op[heap & (n > 0.93)] = SHINE
    for (gx, gy, c) in ((11, 22, RUBY), (24, 21, SAPH), (29, 24, EMER), (16, 20, SAPH)):
        op[(np.abs(xs - gx) <= 1) & (ys == gy)] = c; op[(xs == gx) & (np.abs(ys - gy) <= 1)] = c
    base(op)
    OUT = (58, 30, 8)
    for i, st in enumerate((closed, ajar, lift, op)):
        body, _ = render(st, pal, OUT)
        save(body, G + f"giftchest_{i}.png")
    ib, _ = render(rotate_ids(trim_ids(closed), 0, 15, 13, scale=13 / 36), pal, OUT)
    save(ib, UI + "gift_icon.png")


def beam():
    w, h = 72, 80
    ys, xs = np.mgrid[0:h, 0:w]
    ang = np.arctan2(xs + 0.5 - w / 2, h - (ys + 0.5))
    r = np.hypot(xs + 0.5 - w / 2, h - (ys + 0.5)) / h
    rays = (np.cos(ang * 9) > 0.35) & (np.abs(ang) < 1.0)
    soft = np.clip(1 - r, 0, 1) * np.clip(1.1 - np.abs(ang), 0, 1)
    lvl = np.where(rays, soft * 1.2, soft * 0.45) * 3
    step = np.floor(lvl).astype(int) + ((lvl % 1) > BAYER[ys % 4, xs % 4])
    img = np.zeros((h, w, 4), np.uint8)
    img[..., :3] = (255, 236, 150)
    img[..., 3] = np.array([0, 50, 100, 170, 220])[np.clip(step, 0, 4)]
    save(img, G + "beam.png")
    save(glow(56, 30, (255, 210, 110), strength=(0, 40, 80, 120)), G + "chest_glow.png")


def items():
    from currency_art import write_gift
    write_gift()


def rings():
    for tag, (w, h) in (("s", (50, 30)), ("m", (60, 42)), ("l", (70, 56))):
        for f in range(8):
            img = np.zeros((h + 4, w + 4, 4), np.uint8)
            cx, cy = (w + 4) / 2, (h + 4) / 2
            for a in np.linspace(0, 2 * math.pi, 480, endpoint=False):
                seg = ((a / (2 * math.pi)) * 16 + f * 0.5) % 2
                for k, shrink in enumerate((0, 1)):               # 2px thick
                    x = int(round(cx - 0.5 + math.cos(a) * (w / 2 - shrink))); y = int(round(cy - 0.5 + math.sin(a) * (h / 2 - shrink)))
                    c = ((255, 226, 110, 255) if k == 0 else (236, 170, 40, 255)) if seg < 1.2 else (150, 96, 16, 210)
                    img[y, x] = c
            for k in range(4):                                     # sparkles running round the ring
                a = (k / 4 + f / 32) * 2 * math.pi
                x = int(round(cx - 0.5 + math.cos(a) * w / 2)); y = int(round(cy - 0.5 + math.sin(a) * h / 2))
                for dx, dy in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
                    if 0 <= y + dy < h + 4 and 0 <= x + dx < w + 4:
                        img[y + dy, x + dx] = (255, 255, 230, 255) if (dx, dy) == (0, 0) else (255, 236, 150, 255)
            save(img, T + f"ring_{tag}_{f}.png")


def wipe_bubbles():
    for i, r in enumerate((5, 8, 12)):
        s = r * 2 + 2
        img = np.zeros((s, s, 4), np.uint8)
        c = s / 2
        for y in range(s):
            for x in range(s):
                d = math.hypot(x + 0.5 - c, y + 0.5 - c)
                if d <= r:
                    img[y, x] = (120, 220, 235, 150) if d < r - 1.2 else (200, 250, 255, 255)
        hx, hy = int(c - r * 0.45), int(c - r * 0.45)
        img[hy, hx] = (255, 255, 255, 255); img[hy + 1, hx] = (255, 255, 255, 255); img[hy, hx + 1] = (255, 255, 255, 255)
        save(img, UI + f"wipe_bubble_{i}.png")


# =============================================================================== GILDFIN icons
def gold_map(img):
    """Same idea as the GoldShimmer shader: brightness -> a gold ramp (outline stays dark)."""
    out = img.copy()
    a = img[..., 3] > 0
    rgb = img[..., :3].astype(float)
    l = (0.3 * rgb[..., 0] + 0.55 * rgb[..., 1] + 0.15 * rgb[..., 2]) / 255
    ramp = np.array([(58, 28, 4), (136, 76, 10), (206, 138, 22), (246, 188, 48), (255, 222, 104), (255, 246, 190)])
    t = np.clip(l * 1.08, 0, 0.999) * (len(ramp) - 1)
    i = t.astype(int)
    f = t - i
    col = ramp[i] * (1 - f[..., None]) + ramp[np.minimum(i + 1, len(ramp) - 1)] * f[..., None]
    out[a, :3] = col[a].astype(np.uint8)
    return out


def gildfin_icons():
    import sys
    sys.path.insert(0, ".")
    from fish_kit import icon
    gold = np.array(Image.open("Assets/Art/Fish/Goldfish/Swim/swim_2.png").convert("RGBA"))
    g = gold_map(gold)
    ol = tuple(int(v) for v in gold_map(np.array([[[78, 40, 27, 255]]], np.uint8))[0, 0, :3])
    save(icon(g, ol), UI + "fish_gildfin.png")
    save(icon(g, ol, 43, 27), UI + "fish_gildfin_card.png")
    save(icon(g, ol, 15, 9), UI + "fish_gildfin_mini.png")
    save(crop(g), "Assets/Art/Fish/Gildfin/shop.png")


def night():
    """Title screen after dark: a soft glow under each fish and drifting glowing plankton."""
    save(glow(44, 28, (120, 230, 255), strength=(0, 40, 80, 120)), T + "fish_glow.png")
    p = np.zeros((3, 3, 4), np.uint8)
    p[1, 1] = (220, 255, 255, 255)
    for (x, y) in ((0, 1), (2, 1), (1, 0), (1, 2)):
        p[y, x] = (120, 230, 255, 150)
    save(p, T + "plankton.png")


if __name__ == "__main__":
    chest(); beam(); items(); rings(); wipe_bubbles(); gildfin_icons(); night()
    print("gift / title / gildfin art written")
