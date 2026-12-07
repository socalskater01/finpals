"""Jellyfish for the daytime JELLYFISH BLOOM (pixel art, 32 PPU).

    python jelly_art.py

  Assets/Art/Jelly/jelly_{0..3}.png   pulse cycle: relaxed -> squeezing -> squeezed -> opening
  Assets/Art/Jelly/jelly_glow.png     soft additive glow around it
Drawn in pale tones so the SpriteRenderer colour tints each jelly (pink, violet, aqua...).
"""
import math
import os

import numpy as np
from PIL import Image

from prop_kit import glow

OUT = "Assets/Art/Jelly/"
os.makedirs(OUT, exist_ok=True)
W, H = 19, 28


def frame(k):
    img = np.zeros((H, W, 4), np.uint8)
    ys, xs = np.mgrid[0:H, 0:W]
    # bell width / height through the pulse
    rx, ry = [(7.5, 5.0), (6.8, 5.6), (5.8, 6.4), (7.0, 5.4)][k]
    cx, top = W / 2, 2.0
    cy = top + ry
    bell = (((xs + 0.5 - cx) / rx) ** 2 + ((ys + 0.5 - cy) / ry) ** 2 <= 1) & (ys + 0.5 <= cy + 1.5)
    inner = (((xs + 0.5 - cx) / (rx * 0.55)) ** 2 + ((ys + 0.5 - cy - 0.5) / (ry * 0.55)) ** 2 <= 1) & bell
    img[bell] = (238, 226, 250, 170)
    img[inner] = (255, 250, 255, 215)                              # the glowing core
    img[bell & (ys + 0.5 < cy - ry * 0.45) & (xs + 0.5 < cx - 1)] = (255, 255, 255, 230)   # highlight
    # frilly rim along the bottom of the bell
    rim_y = int(round(cy + 1))
    for x in range(W):
        if abs(x + 0.5 - cx) <= rx:
            img[rim_y, x] = (250, 236, 255, 235)
            if x % 2 == k % 2 and rim_y + 1 < H:
                img[rim_y + 1, x] = (240, 220, 255, 200)
    # four tentacles waving
    for i, tx in enumerate(np.linspace(cx - rx * 0.6, cx + rx * 0.6, 4)):
        for s in range(rim_y + 1, H - 1 - (i % 2) * 2):
            d = s - rim_y
            x = int(round(tx + 1.3 * math.sin(d * 0.45 + k * math.pi / 2 + i)))
            if 0 <= x < W:
                a = int(200 * (1 - d / (H - rim_y)) + 40)
                img[s, x] = (236, 214, 252, a)
    # soft outline (translucent, darker lilac)
    a = img[..., 3] > 0
    dil = a.copy()
    dil[1:, :] |= a[:-1, :]; dil[:-1, :] |= a[1:, :]; dil[:, 1:] |= a[:, :-1]; dil[:, :-1] |= a[:, 1:]
    ol = dil & ~a & (ys < rim_y + 3)                                # outline the bell, not the thin tentacles
    img[ol] = (120, 80, 150, 170)
    return img


def frame_hd(k, S=4):
    """Native 4x (128 PPU): same box and pulse as frame(), drawn with smooth shapes - a translucent
    bell that is brighter at its glowing core, a scalloped rim, four frilly oral arms and fine
    trailing tentacles, a soft 1 px lilac edge. Pale, so the SpriteRenderer colour tints it."""
    h, w = H * S, W * S
    iy, ix = np.mgrid[0:h, 0:w]
    xs, ys = (ix + 0.5) / S, (iy + 0.5) / S                  # art units
    img = np.zeros((h, w, 4), np.uint8)
    rx, ry = [(7.5, 5.0), (6.8, 5.6), (5.8, 6.4), (7.0, 5.4)][k]
    cx, top = W / 2, 2.0
    cy = top + ry
    rim_y = cy + 1.2
    # scalloped bottom edge of the bell
    scal = rim_y + 0.35 * np.cos((xs - cx) * 2 * math.pi / 1.6 + k)
    e = ((xs - cx) / rx) ** 2 + ((ys - cy) / ry) ** 2
    bell = (e <= 1) & (ys <= scal)
    # translucency: brighter toward the core, a rim band, ordered dither between the two alphas
    bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0
    dth = bayer[iy % 4, ix % 4]
    core = ((xs - cx) / (rx * 0.55)) ** 2 + ((ys - cy - 0.6) / (ry * 0.55)) ** 2
    img[bell] = (236, 222, 250, 150)
    mid = bell & (core < 1.6 + (dth - 0.5) * 0.6)
    img[mid] = (244, 234, 252, 185)
    inner = bell & (core <= 1)
    img[inner] = (255, 250, 255, 215)
    # four gonad petals in the core (the classic moon-jelly clover)
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4
        px, py = cx + math.cos(ang) * rx * 0.26, cy - 0.2 + math.sin(ang) * ry * 0.2
        pet = (((xs - px) / (rx * 0.17)) ** 2 + ((ys - py) / (ry * 0.15)) ** 2 <= 1) & bell
        img[pet] = (250, 226, 250, 230)
    # radial canals, faint
    ang = np.arctan2(ys - cy, xs - cx)
    canal = bell & ~inner & (np.abs(np.sin(ang * 8)) < 0.06) & (ys < rim_y - 0.4)
    img[canal] = (250, 240, 255, 200)
    # highlight on the upper left of the dome
    hl = bell & (((xs - (cx - rx * 0.42)) / (rx * 0.22)) ** 2 + ((ys - (cy - ry * 0.55)) / (ry * 0.16)) ** 2 <= 1)
    img[hl] = (255, 255, 255, 240)
    # rim band along the bottom
    band = bell & (ys > scal - 0.45)
    img[band] = (250, 236, 255, 235)
    # four frilly oral arms (wide, wavy) and eight fine tentacles
    def stroke(x0, length, width, amp, freq, ph, col, a0, a1):
        for t in np.linspace(0, 1, int(length * S * 2)):
            y = rim_y + t * length
            x = x0 + amp * math.sin(t * freq + ph)
            r = width * (1 - 0.6 * t)
            m = ((xs - x) ** 2 + (ys - y) ** 2 <= r * r) & (img[..., 3] == 0)
            img[m] = col + (int(a0 + (a1 - a0) * t),)
    for i, tx in enumerate(np.linspace(cx - rx * 0.32, cx + rx * 0.32, 4)):
        stroke(tx, H - rim_y - 4.5 - (i % 2) * 1.5, 0.55, 0.9, 5.5, k * math.pi / 2 + i * 1.3, (246, 226, 254), 225, 120)
    for i, tx in enumerate(np.linspace(cx - rx * 0.85, cx + rx * 0.85, 8)):
        stroke(tx, H - rim_y - 1.2 - (i % 3) * 1.6, 0.16, 1.2, 4.2, k * math.pi / 2 + i * 0.9, (236, 214, 252), 200, 40)
    # soft lilac edge around the bell (not the tentacles)
    a = img[..., 3] > 0
    dil = a.copy()
    dil[1:, :] |= a[:-1, :]; dil[:-1, :] |= a[1:, :]; dil[:, 1:] |= a[:, :-1]; dil[:, :-1] |= a[:, 1:]
    ol = dil & ~a & (ys < rim_y + 0.8)
    img[ol] = (120, 80, 150, 170)
    return img


if __name__ == "__main__":
    import sys
    if "--hd" in sys.argv:
        import hd_pipeline
        out = []
        for k in range(4):
            Image.fromarray(frame_hd(k)).save(OUT + f"jelly_{k}.png"); out.append(OUT + f"jelly_{k}.png")
        hd_pipeline.register_native(out)
        print("jelly drawn at 4x"); raise SystemExit
    for k in range(4):
        Image.fromarray(frame(k)).save(OUT + f"jelly_{k}.png")
    Image.fromarray(glow(40, 40, (255, 255, 255), strength=(0, 35, 70, 110))).save(OUT + "jelly_glow.png")
    print("jelly art written")
