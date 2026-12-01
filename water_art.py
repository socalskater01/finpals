"""Generate the lagoon water art.

    python water_art.py

  Assets/Art/Water/lagoon_bg.png     640x270 dark lagoon gradient, ordered-dithered pixel bands
                                     (640 wide so wider phones still see water edge to edge)
  Assets/Art/Water/ripple_sheet.png  4 frames x 11x11: a pixel ring expanding and breaking up
  Assets/Art/Water/speck_sheet.png   3 frames x 3x3: floating specks (dot / 2x2 / soft plus)
  Assets/Resources/Grass/clip_0..2   little seagrass clippings that fall when grass is cut
"""
import math
import os

import numpy as np
from PIL import Image

os.makedirs("Assets/Art/Water", exist_ok=True)
os.makedirs("Assets/Resources/Grass", exist_ok=True)

# ---- background --------------------------------------------------------------------------
W, H = 640, 270
STOPS = [(0.00, (40, 94, 88)), (0.30, (28, 76, 73)), (0.65, (18, 54, 56)), (1.00, (9, 32, 36))]
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0
LEVELS = 14                                    # pixel-art colour bands, dithered between


def grad(t):
    for (t0, c0), (t1, c1) in zip(STOPS, STOPS[1:]):
        if t <= t1:
            u = (t - t0) / (t1 - t0)
            return np.array(c0) * (1 - u) + np.array(c1) * u
    return np.array(STOPS[-1][1], float)


band_cols = [grad(i / (LEVELS - 1)) for i in range(LEVELS)]
img = np.zeros((H, W, 3), np.uint8)
ys, xs = np.mgrid[0:H, 0:W]
t = ys / (H - 1)
# a faint brighter patch at the top centre (light from above) + very soft static mottling
cx = (xs - W / 2) / (W / 2)
t = t + 0.10 * np.clip(1 - (cx ** 2 + (ys / (H * 0.55)) ** 2), 0, 1) * -1
rng = np.random.default_rng(7)
blob = rng.random((H // 30 + 2, W // 30 + 2))
by, bx = ys / 30.0, xs / 30.0
iy, ix = by.astype(int), bx.astype(int)
fy, fx = by - iy, bx - ix
fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
noise = (blob[iy, ix] * (1 - fx) * (1 - fy) + blob[iy, ix + 1] * fx * (1 - fy)
         + blob[iy + 1, ix] * (1 - fx) * fy + blob[iy + 1, ix + 1] * fx * fy)
t = np.clip(t + (noise - 0.5) * 0.06, 0, 1)
level = t * (LEVELS - 1)
lo = np.floor(level).astype(int)
frac = level - lo
pick = np.where(frac > BAYER[ys % 4, xs % 4], np.minimum(lo + 1, LEVELS - 1), lo)
for i, c in enumerate(band_cols):
    img[pick == i] = np.round(c).astype(np.uint8)
Image.fromarray(img).save("Assets/Art/Water/lagoon_bg.png")

# ---- ripple sheet --------------------------------------------------------------------------
R = Image.new("RGBA", (44, 11), (0, 0, 0, 0))
RC = (176, 232, 228, 255)
RINGS = [
    [".X.", "X.X", ".X."],                                                   # tiny ring
    [".XXX.", "X...X", "X...X", "X...X", ".XXX."],                           # small circle
    ["..XXX..", ".X...X.", "X.....X", "X.....X", "X.....X", ".X...X.", "..XXX.."],
    ["...X.X...", ".X.....X.", ".........", "X.......X", ".........",        # wide ring, breaking up
     "X.......X", ".........", ".X.....X.", "...X.X..."],
]
for f, ring in enumerate(RINGS):
    o = (11 - len(ring)) // 2
    for y, row in enumerate(ring):
        for x, ch in enumerate(row):
            if ch == "X":
                R.putpixel((f * 11 + o + x, o + y), RC)
R.save("Assets/Art/Water/ripple_sheet.png")

# ---- speck sheet -------------------------------------------------------------------------
S = Image.new("RGBA", (9, 3), (0, 0, 0, 0))
SC, SD = (206, 240, 232, 255), (150, 204, 196, 255)
S.putpixel((1, 1), SC)                                   # dot
for p in [(3, 0), (4, 0), (3, 1), (4, 1)]: S.putpixel(p, SD)   # 2x2
S.putpixel((7, 1), SC)
for p in [(6, 1), (8, 1), (7, 0), (7, 2)]: S.putpixel(p, SD)   # soft plus
S.save("Assets/Art/Water/speck_sheet.png")

# ---- grass clippings -----------------------------------------------------------------------
G1, G2, G3 = (150, 214, 110, 255), (92, 170, 84, 255), (46, 112, 66, 255)
clips = [
    [".a", "ab", "b.", "c."],
    ["a..", ".b.", "..c"],
    ["a", "b", "b"],
]
for i, rows in enumerate(clips):
    im = Image.new("RGBA", (len(rows[0]), len(rows)), (0, 0, 0, 0))
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch != ".":
                im.putpixel((x, y), {"a": G1, "b": G2, "c": G3}[ch])
    im.save(f"Assets/Resources/Grass/clip_{i}.png")

print("water art written")
