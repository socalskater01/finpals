"""Art that makes the tank read as a deep glass box.

    python depth_art.py

  Assets/Art/Depth/far_scenery.png   640x64  hazy far-back silhouettes (rock mounds, corals, grass
                                             tufts) in two haze tones barely off the water colour,
                                             sitting on the back edge of the tank floor
  Assets/Art/Depth/shadow_{0..3}.png         soft pixel shadows for the floor (22/17/13/9 px wide),
                                             black with a dithered rim; opacity comes from code
  Assets/Art/Depth/near_mote_sheet.png 4x 5x5 out-of-focus specks that drift in FRONT of the fish
  Assets/Art/Depth/speck_far.png       1x1   tiny far speck
"""
import math
import os
import random

import numpy as np
from PIL import Image

OUT = "Assets/Art/Depth"
os.makedirs(OUT, exist_ok=True)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0

# haze tones: just off the water colour at the back of the floor (~(11,38,41)), so it reads
# as far away through a lot of water. back = furthest (fainter), front = a touch clearer.
BACK = (17, 50, 52)
FRONT = (22, 60, 59)
LIT = (29, 72, 67)          # tops of the nearer shapes, catching light from above


def far_scenery():
    W, H = 640, 64
    ids = np.zeros((H, W), np.uint8)       # 0 none, 1 back, 2 front, 3 lit edge
    rnd = random.Random(7)

    def mound(cx, w, h, layer):
        for x in range(max(0, cx - w), min(W, cx + w)):
            u = (x - cx) / w
            top = h * (1 - u * u) ** 0.6 + 1.5 * math.sin(x * 0.7 + cx) * (1 - abs(u))
            for y in range(int(max(1, top))):
                ids[H - 1 - y, x] = max(ids[H - 1 - y, x], layer)

    def tuft(cx, n, hmax, layer):
        for i in range(n):
            x0 = cx + rnd.randint(-5, 5)
            h = rnd.randint(hmax // 2, hmax)
            lean = rnd.uniform(-0.25, 0.25)
            for y in range(h):
                x = int(round(x0 + lean * y + 1.2 * math.sin(y * 0.18 + i)))
                if 0 <= x < W:
                    ids[H - 1 - y, x] = max(ids[H - 1 - y, x], layer)

    def coral(cx, h, layer):
        # branching: a trunk that forks twice
        def branch(x, y, dx, length, depth):
            for s in range(length):
                xx, yy = int(round(x + dx * s)), y + s
                if 0 <= xx < W and yy < H:
                    ids[H - 1 - yy, xx] = max(ids[H - 1 - yy, xx], layer)
                    if depth == 0 and xx + 1 < W:
                        ids[H - 1 - yy, xx + 1] = max(ids[H - 1 - yy, xx + 1], layer)
            if depth < 2:
                nx, ny = x + dx * length, y + length
                branch(nx, ny, dx - 0.5, length * 2 // 3, depth + 1)
                branch(nx, ny, dx + 0.5, length * 2 // 3, depth + 1)
        branch(cx, 0, 0, h, 0)

    # far layer: big soft rock shapes, tall grass
    x = 0
    while x < W:
        mound(x + rnd.randint(0, 30), rnd.randint(30, 60), rnd.randint(10, 22), 1)
        x += rnd.randint(55, 95)
    for _ in range(9):
        tuft(rnd.randint(0, W - 1), rnd.randint(4, 7), rnd.randint(34, 58), 1)
    # nearer layer: smaller rocks, corals, short grass
    x = 20
    while x < W:
        mound(x + rnd.randint(0, 20), rnd.randint(14, 28), rnd.randint(5, 11), 2)
        x += rnd.randint(40, 80)
    for _ in range(7):
        coral(rnd.randint(10, W - 10), rnd.randint(6, 10), 2)
    for _ in range(8):
        tuft(rnd.randint(0, W - 1), rnd.randint(3, 5), rnd.randint(14, 26), 2)

    # lit top edge on the nearer layer (pixel whose upper neighbour is not front layer)
    front = ids == 2
    up = np.zeros_like(front); up[1:, :] = front[:-1, :]
    lit = front & ~up
    ids[lit] = 3

    img = np.zeros((H, W, 4), np.uint8)
    for k, col in ((1, BACK), (2, FRONT), (3, LIT)):
        img[ids == k, :3] = col
        img[ids == k, 3] = 255
    # soft top: the back layer's highest pixels dither out into the water
    ys, xs = np.mgrid[0:H, 0:W]
    fade = (ids == 1) & (ys < 26) & (BAYER[ys % 4, xs % 4] > (ys / 26.0) + 0.1)
    img[fade, 3] = 0
    Image.fromarray(img).save(os.path.join(OUT, "far_scenery.png"))


def shadows():
    for i, (w, h) in enumerate(((22, 5), (17, 4), (13, 3), (9, 3))):
        img = np.zeros((h, w, 4), np.uint8)
        cx, cy = (w - 1) / 2, (h - 1) / 2
        for y in range(h):
            for x in range(w):
                d = ((x - cx) / (w / 2)) ** 2 + ((y - cy) / (h / 2)) ** 2
                if d <= 0.5:
                    a = 255                                  # solid core
                elif d <= 1.0:
                    a = 255 if (x + y) % 2 == 0 else 0       # checkerboard rim: soft, pixel-clean
                else:
                    a = 0
                img[y, x] = (0, 0, 0, a)
        Image.fromarray(img).save(os.path.join(OUT, f"shadow_{i}.png"))


def near_motes():
    frames = [
        ["..a..", ".aBa.", "aBWBa", ".aBa.", "..a.."],
        [".....", ".aBa.", ".BWB.", ".aBa.", "....."],
        [".....", ".....", "..W..", ".....", "....."],
        [".aaa.", "aBBBa", "aBWBa", "aBBBa", ".aaa."],
    ]
    alpha = {"a": 70, "B": 150, "W": 235}
    img = np.zeros((5, 20, 4), np.uint8)
    for f, rows in enumerate(frames):
        for y, row in enumerate(rows):
            for x, ch in enumerate(row):
                if ch in alpha:
                    img[y, f * 5 + x] = (225, 245, 240, alpha[ch])
    Image.fromarray(img).save(os.path.join(OUT, "near_mote_sheet.png"))
    Image.fromarray(np.array([[[255, 255, 255, 255]]], np.uint8)).save(os.path.join(OUT, "speck_far.png"))


if __name__ == "__main__":
    far_scenery()
    shadows()
    near_motes()
    print("depth art written")
