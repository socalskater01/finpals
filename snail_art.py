"""The algae-eating SNAIL (pixel art, 32 PPU), seen from the front through the glass it crawls on.

    python snail_art.py

  Assets/Art/Snail/snail_d{dir}_f{k}.png  8 headings (0 = right, then every 45 deg anticlockwise)
                                          x 4 crawl frames (the foot stretches and bunches, muscle
                                          ripples roll along it, the eye stalks bob)
  Assets/Art/Snail/snail_d{dir}_hide.png  pulled into its shell (when you tap it)
  Assets/Art/Snail/slime.png              a glistening dot of slime trail
  Assets/Resources/UI/critter_snail.png   shop icon      Assets/Art/Snail/snail_shop.png
"""
import math
import os

import numpy as np
from PIL import Image

import prop_kit
from prop_kit import EMPTY, compose, crop, dot, ellipse, grid, noise, render, rotate_ids, save, trim_ids

OUT = "Assets/Art/Snail/"
os.makedirs(OUT, exist_ok=True)
H, W = 18, 33
SIZE = 0.85        # in-tank snail drawn a little smaller (2026-12-10); shop icon unchanged
(E, F0, F1, F2, FR, S0, S1, S2, S3, SL, EY, TE) = range(12)
PAL = {F0: (226, 218, 200), F1: (196, 186, 166), F2: (160, 150, 132), FR: (140, 128, 112),
       S0: (252, 216, 150), S1: (222, 156, 74), S2: (172, 104, 44), S3: (112, 62, 30), SL: (255, 240, 205),
       EY: (26, 20, 20), TE: (200, 188, 168)}
OUTLINE = (64, 46, 34)
def snail(k, hide=False):
    xs, ys = grid(H, W)
    D = prop_kit.DETAIL
    ids = np.zeros(xs.shape, int)
    cy = 9
    stretch = [0, 1, 2, 1][k]
    if not hide:
        # the foot (seen through the glass): long and pale, with muscle ripples rolling front to back
        front = 25 + stretch
        foot = ellipse(xs, ys, (4 + front) / 2, cy, (front - 4) / 2, 4.6)
        ids[foot] = F0
        ids[foot & (np.abs(ys + 0.5 - cy) > 3.2)] = F2
        ripple = (((xs + k * 2) % 5) < (1 if D == 1 else 0.7)) & foot & (np.abs(ys + 0.5 - cy) < 3.4)
        ids[ripple] = F1
        # head and eye stalks
        hx = front - 1
        ids[ellipse(xs, ys, hx, cy, 3, 3)] = F0
        bob = [0, 1, 0, -1][k]
        for side in (-1, 1):
            if D > 1:                                         # HD: smooth tapered stalks, round eyes
                ex, ey = hx + 5, cy + side * 3.4 + bob * side
                for t in np.linspace(0, 1, 24):
                    x = hx + 0.5 + t * (ex - hx)
                    y = cy + 0.5 + side * (1 + t * 2.4) + (bob * side * max(0, t - 0.5) * 2)
                    ids[(((xs + 0.5 - x) ** 2 + (ys + 0.5 - y) ** 2) <= (0.55 - 0.2 * t) ** 2) & (ids != EY)] = TE
                ids[dot(xs, ys, ex, ey, 0.75)] = EY
                ids[dot(xs, ys, ex - 0.25, ey - 0.25, 0.25)] = SL
                continue
            for s in range(1, 5):
                x = hx + s
                y = cy + side * (1 + s * 0.6) + (bob * side if s > 2 else 0)
                if 0 <= int(round(y)) < H and x < W:
                    ids[int(round(y)), x] = TE
            ex, ey = hx + 5, int(round(cy + side * 3.4 + bob * side))
            if 0 <= ey < H and ex < W:
                ids[ey, ex] = EY
    # the shell: a round coil with a spiral groove
    scx, scy, r = 11 + (0 if not hide else 2), cy, 6.2
    shell = ellipse(xs, ys, scx, scy, r, r)
    ang = np.arctan2(ys + 0.5 - scy, xs + 0.5 - scx)
    rad = np.hypot(xs + 0.5 - scx, ys + 0.5 - scy)
    spiral = ((rad - (ang + math.pi) / (2 * math.pi) * 2.1) % 2.1) < 0.7
    ids[shell] = S1
    ids[shell & (xs + ys < scx + scy - 3)] = S0                      # lit from the top-left
    ids[shell & (xs + ys > scx + scy + 4)] = S2
    spiral = ((rad - (ang + math.pi) / (2 * math.pi) * 2.1) % 2.1) < (0.7 if D == 1 else 0.5)
    ids[shell & spiral & (rad > 1)] = S3
    ids[ellipse(xs, ys, scx - 2.5, scy - 2.5, 1.2, 1.0) & shell] = SL   # glint
    return ids


def main():
    D = prop_kit.DETAIL
    C = 36 * D                                                # square canvas: fits every heading
    out = []

    def put(img, path):
        save(img, path); out.append(path)

    for d in range(8):
        deg = d * 45
        for k in range(4):
            b, _ = render(rotate_ids(snail(k), deg, C, C, scale=SIZE, ss=4 if D > 1 else 8), PAL, OUTLINE)
            put(b, OUT + f"snail_d{d}_f{k}.png")
        b, _ = render(rotate_ids(snail(0, hide=True), deg, C, C, scale=SIZE, ss=4 if D > 1 else 8), PAL, OUTLINE)
        put(b, OUT + f"snail_d{d}_hide.png")
    if D == 1:
        slime = np.zeros((2, 2, 4), np.uint8); slime[:] = (220, 245, 240, 110); slime[0, 0] = (255, 255, 255, 160)
    else:                                                     # a little round glistening dot
        n = 2 * D
        iy, ix = np.mgrid[0:n, 0:n]
        r = np.hypot(ix + 0.5 - n / 2, iy + 0.5 - n / 2)
        slime = np.zeros((n, n, 4), np.uint8)
        slime[r <= n / 2] = (220, 245, 240, 110)
        slime[np.hypot(ix + 0.5 - n * 0.35, iy + 0.5 - n * 0.35) <= n * 0.18] = (255, 255, 255, 170)
    put(slime, OUT + "slime.png")
    t = trim_ids(snail(0))
    ib, _ = render(rotate_ids(t, 0, 26 * D, 18 * D, scale=min(24 * D / t.shape[1], 16 * D / t.shape[0])), PAL, OUTLINE, line=3 if D > 1 else None)
    put(ib, "Assets/Resources/UI/critter_snail.png")
    art, _ = render(rotate_ids(t, 0, 46 * D, 30 * D, scale=1.4), PAL, OUTLINE)
    put(crop(art), OUT + "snail_shop.png")
    if D > 1:
        import hd_pipeline
        hd_pipeline.register_native(out)
    print("snail art written", len(out))


if __name__ == "__main__":
    import sys
    if "--hd" in sys.argv: prop_kit.DETAIL = 4
    main()
