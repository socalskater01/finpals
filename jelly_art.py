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


if __name__ == "__main__":
    for k in range(4):
        Image.fromarray(frame(k)).save(OUT + f"jelly_{k}.png")
    Image.fromarray(glow(40, 40, (255, 255, 255), strength=(0, 35, 70, 110))).save(OUT + "jelly_glow.png")
    print("jelly art written")
