"""Generate the crashed-UFO decoration art (pixel art, 32 PPU).

    python ufo_art.py

  Assets/Art/Decor/UFO/ufo_r{0..12}.png         the saucer at -60..+60 degrees (10 degree steps)
  Assets/Art/Decor/UFO/ufo_lights_r{0..12}.png  its rim/engine lights only (blinked by UFOFx)
  Assets/Art/Decor/UFO/ufo.png                  the default crashed angle (-20) — shop art
  Assets/Art/Decor/UFO/ufo_glow.png             soft green glow (dithered), drawn additively
  Assets/Art/Decor/UFO/shockwave_sheet.png      8 frames of an expanding pixel shockwave ring
  Assets/Art/Decor/UFO/mote.png                 tiny green mote for the rising particles
  Assets/Resources/UI/deco_ufo.png              small shop icon

A sleek chrome saucer is built flat from simple shapes as a MATERIAL-ID map, then rotated
to each angle with 8x8 supersampled majority voting on the ids (so parts stay crisp and the
lights line up exactly with the body at every angle) and given one clean 1px outline. Every
angle shares one square canvas and centre, so swapping frames rotates it in place.
"""
import math
import os

import numpy as np
from PIL import Image

D = "Assets/Art/Decor/UFO/"
os.makedirs(D, exist_ok=True)

EMPTY, C0, C1, C2, C3, C4, G0, G1, G2, LIGHT, SPEC, ENGINE, SEAM = range(13)
COL = {  # bright, polished chrome
    C0: (255, 255, 255), C1: (232, 240, 248), C2: (194, 207, 222), C3: (144, 158, 178), C4: (98, 110, 132),
    G0: (228, 255, 246), G1: (140, 236, 204), G2: (74, 176, 148),
    SPEC: (255, 255, 255), SEAM: (70, 80, 100),
}
LIGHT_DIM, LIGHT_ON, ENGINE_DIM, ENGINE_ON = (60, 120, 90), (150, 255, 180), (70, 140, 100), (190, 255, 210)
OUTLINE = (30, 34, 46)
ANGLES = list(range(-60, 61, 10))           # 13 steps; index 4 = -20 (the crashed default)
CANVAS = 74


def build(scale=1.0, W=80, H=40, cx=40, cy=21):
    ids = np.zeros((H, W), int)
    ys, xs = np.mgrid[0:H, 0:W]
    dx, dy = (xs + 0.5 - cx) / scale, (ys + 0.5 - cy) / scale
    dome = (dx / 8.5) ** 2 + ((dy + 3.5) / 7) ** 2
    disc = (dx / 27) ** 2 + (dy / 5) ** 2
    under = (dx / 19) ** 2 + ((dy - 2) / 3.5) ** 2
    rim_half = 27 * np.sqrt(np.clip(1 - (dy / 5.4) ** 2, 0, 1))

    # underside (drawn first, the disc overlaps it)
    m = (under <= 1) & (dy > 1.8)
    ids[m] = C4
    ids[m & (np.abs(dx) <= 1.5) & (dy > 3.2)] = ENGINE              # glowing engine port
    # disc top: smooth chrome, bright near the top edge, with a specular streak
    m = (disc <= 1) & (dy <= 0.6)
    t = (dy + 5) / 5.6
    ids[m] = np.where(t < 0.35, C1, np.where(t < 0.75, C2, C3))[m]
    ids[m & (np.abs(dy + 2.6) < 0.5) & (dx > -20) & (dx < 4)] = SPEC
    ids[m & (t < 0.18)] = C0
    # thin rim with lights every 6px
    m = (np.abs(dx) <= rim_half) & (dy > 0.6) & (dy <= 1.9)
    ids[m] = C3
    ids[m & (np.round(dx) % 6 == 0) & (np.abs(dx) < 24)] = LIGHT
    # dome with a dark seam where it meets the hull
    ids[(dome <= 1) & (dy <= -2.2) & (dy > -3.2)] = SEAM
    m = (dome <= 1) & (dy <= -3.2)
    ids[m] = np.where((dx < -2) & (dy < -7.5), G0, np.where(dy < -6, G1, G2))[m]
    return ids


def rotate_ids(ids, deg, OW, OH, ss=8):
    h, w = ids.shape
    t = math.radians(deg); c, s = math.cos(t), math.sin(t)
    oy, ox = np.mgrid[0:OH, 0:OW]
    sub = (np.arange(ss) + 0.5) / ss
    px = ox[..., None, None] + sub[None, None, None, :]
    py = oy[..., None, None] + sub[None, None, :, None]
    vx, vy = px - OW / 2, -(py - OH / 2)
    ux, uy = c * vx + s * vy, -s * vx + c * vy
    ix = np.floor(ux + w / 2).astype(int); iy = np.floor(-uy + h / 2).astype(int)
    inside = (ix >= 0) & (ix < w) & (iy >= 0) & (iy < h)
    v = np.where(inside, ids[np.clip(iy, 0, h - 1), np.clip(ix, 0, w - 1)], EMPTY).reshape(OH, OW, ss * ss)
    out = np.zeros((OH, OW), int)
    filled = (v != EMPTY).sum(-1) * 2 >= ss * ss
    for y, x in zip(*np.where(filled)):
        vals, cnt = np.unique(v[y, x][v[y, x] != EMPTY], return_counts=True)
        out[y, x] = vals[cnt.argmax()]
    return out


def tidy(ids):
    """Shave 1px nubs off flat edges (a pixel with one neighbour that sits in a solid edge)."""
    H, W = ids.shape
    for _ in range(2):
        a = ids != EMPTY
        n4 = np.zeros((H, W), int)
        n4[1:, :] += a[:-1, :]; n4[:-1, :] += a[1:, :]; n4[:, 1:] += a[:, :-1]; n4[:, :-1] += a[:, 1:]
        for y, x in zip(*np.where(a & (n4 <= 1))):
            nb = [(y + dy, x + dx) for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1))
                  if 0 <= y + dy < H and 0 <= x + dx < W and a[y + dy, x + dx]]
            if not nb or n4[nb[0]] >= 3:
                ids[y, x] = EMPTY
    return ids


def render(ids):
    ids = tidy(ids.copy())
    a = ids != EMPTY
    dil = a.copy()
    dil[1:, :] |= a[:-1, :]; dil[:-1, :] |= a[1:, :]; dil[:, 1:] |= a[:, :-1]; dil[:, :-1] |= a[:, 1:]
    img = np.zeros(ids.shape + (4,), np.uint8)
    for m, col in COL.items():
        img[ids == m, :3] = col
    img[ids == LIGHT, :3] = LIGHT_DIM
    img[ids == ENGINE, :3] = ENGINE_DIM
    img[a, 3] = 255
    img[dil & ~a, :3] = OUTLINE; img[dil & ~a, 3] = 255
    lights = np.zeros_like(img)
    lights[ids == LIGHT, :3] = LIGHT_ON; lights[ids == ENGINE, :3] = ENGINE_ON
    lights[(ids == LIGHT) | (ids == ENGINE), 3] = 255
    return img, lights


base = build()
for i, ang in enumerate(ANGLES):
    body, lights = render(rotate_ids(base, ang, CANVAS, CANVAS))
    Image.fromarray(body).save(D + f"ufo_r{i}.png")
    Image.fromarray(lights).save(D + f"ufo_lights_r{i}.png")
    if ang == -20:
        Image.fromarray(body).save(D + "ufo.png")

# shop icon: a small version at the crashed angle
small = build(scale=0.42, W=30, H=18, cx=15, cy=9)
icon, lit = render(rotate_ids(small, -20, 26, 18))
icon[lit[..., 3] > 0] = lit[lit[..., 3] > 0]
Image.fromarray(icon).save("Assets/Resources/UI/deco_ufo.png")

# soft green glow (dithered pixel bands; drawn additively)
GW, GH = 110, 70
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0
gy, gx = np.mgrid[0:GH, 0:GW]
r = np.hypot((gx + 0.5 - GW / 2) / (GW * 0.46), (gy + 0.5 - GH * 0.5) / (GH * 0.46))
level = np.clip(1 - r, 0, 1) * 3
step = np.floor(level).astype(int) + ((level % 1) > BAYER[gy % 4, gx % 4])
glow = np.zeros((GH, GW, 4), np.uint8)
glow[..., :3] = (110, 255, 170)
glow[..., 3] = np.array([0, 40, 80, 130])[np.clip(step, 0, 3)]
Image.fromarray(glow).save(D + "ufo_glow.png")

# shockwave: 8 square frames of a ring racing outward, thinning and breaking up
FS, NF = 112, 8
sheet = np.zeros((FS, FS * NF, 4), np.uint8)
sy, sx = np.mgrid[0:FS, 0:FS]
dist = np.hypot(sx + 0.5 - FS / 2, sy + 0.5 - FS / 2)
ang = np.arctan2(sy + 0.5 - FS / 2, sx + 0.5 - FS / 2)
for f in range(NF):
    rad = 9 + f * 6.6
    thick = 2.0 if f < 3 else (1.4 if f < 6 else 1.0)
    ring = np.abs(dist - rad) < thick * 0.5 + 0.35
    if f >= 4:                                              # breaks into dashes as it fades
        ring &= (np.sin(ang * (10 + f * 2)) > (-0.2 + 0.12 * (f - 4)))
    echo = (np.abs(dist - (rad - 4)) < 0.5) & (((sx + sy) % 2) == 0) & (f < 5)   # faint inner echo
    frame = np.zeros((FS, FS, 4), np.uint8)
    frame[ring] = (150, 255, 196, 255)
    frame[echo & ~ring] = (90, 200, 150, 160)
    sheet[:, f * FS:(f + 1) * FS] = frame
Image.fromarray(sheet).save(D + "shockwave_sheet.png")

mote = np.zeros((3, 3, 4), np.uint8)
mote[1, 1] = (200, 255, 214, 255)
for (x, y) in [(0, 1), (2, 1), (1, 0), (1, 2)]:
    mote[y, x] = (110, 230, 150, 150)
Image.fromarray(mote).save(D + "mote.png")

print("ufo art written:", len(ANGLES), "angles on a", CANVAS, "px canvas")
