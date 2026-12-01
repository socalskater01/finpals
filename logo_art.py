"""FINPALS logo: every letter is a living coral, modelled in 3D and rendered down to pixel art
(+ the Hatchery selection tags).

    python logo_art.py

  Assets/Resources/UI/Logo/logo_<i>_<f>.png   letter i (0..6 of FINPALS), sway frame f (0..3)
  Assets/Resources/UI/Logo/layout.txt         x offset of each letter (game pixels) + total size
  Assets/Resources/UI/select_1.png / _2.png   the "1" / "2" tags that bob over your chosen fish

Each letter's strokes are thick coral tubes (swept spheres in 3D, a little lumpy and wobbly),
with small coral branches sprouting off them — mostly upward, like coral grows — ending in round
knobbly tips. Rendered orthographically with a depth buffer: per-pixel normals, light from the
top-front-left, crevice darkening where a branch tucks behind another, polyp pits, then snapped
to a few hard light bands per letter colour, outlined (silhouette + depth edges) and given a drop
shadow so it reads over the water. The 4 frames sway the branch tips (LogoUI also bobs the
letters like a wave).
"""
import math
import os
import random

import numpy as np
from PIL import Image

OUT = "Assets/Resources/UI/Logo/"
os.makedirs(OUT, exist_ok=True)

WORD = "FINPALS"
LH = 34                       # letter height (px)
R = 3.2                       # stroke tube radius
PAD = 5                       # side padding (branches, outline, shadow)
TOP = 18                      # headroom for branches growing up off the letters
BOT = 4                       # outline + shadow below the baseline
CH = LH + TOP + BOT           # every letter shares this canvas height
GAP = -2                      # letters overlap their padding a little
CORALS = [(255, 96, 132), (255, 150, 60), (170, 100, 236), (56, 206, 186), (255, 206, 72),
          (232, 80, 180), (104, 214, 116)]
OUTLINE, DEPTH_EDGE, SHADOW = (32, 14, 46), (60, 22, 66), (8, 6, 22)
DARK, LIGHT = (40, 16, 62), (255, 248, 236)


# --- letter skeletons: strokes as polylines in letter space (x right, y UP, 0..w x 0..LH) ---
def arc(cx, cy, r, a0, a1, n=14):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def strokes(ch):
    H = LH - 2 * R
    o = R                                                     # keep the tubes inside the letter box
    if ch == "F":
        w = 18
        return w, [[(o, o), (o, o + H)], [(o, o + H), (o + w - 2, o + H)], [(o, o + H * 0.55), (o + w - 5, o + H * 0.55)]]
    if ch == "I":
        w = 12
        return w, [[(o + w / 2 - 1, o), (o + w / 2 - 1, o + H)], [(o, o + H), (o + w - 2, o + H)], [(o, o), (o + w - 2, o)]]
    if ch == "N":
        w = 20
        return w, [[(o, o), (o, o + H)], [(o, o + H), (o + w - 2, o)], [(o + w - 2, o), (o + w - 2, o + H)]]
    if ch == "P":
        w = 18
        r = H * 0.25
        bowl = arc(o + w - 2 - r, o + H - r, r, 90, -90)
        return w, [[(o, o), (o, o + H)], [(o, o + H)] + bowl + [(o, o + H - 2 * r)]]
    if ch == "A":
        w = 20
        return w, [[(o, o), (o + (w - 2) / 2, o + H)], [(o + (w - 2) / 2, o + H), (o + w - 2, o)],
                   [(o + (w - 2) * 0.24, o + H * 0.38), (o + (w - 2) * 0.76, o + H * 0.38)]]
    if ch == "L":
        w = 16
        return w, [[(o, o + H), (o, o)], [(o, o), (o + w - 2, o)]]
    if ch == "S":
        w = 20
        r = H * 0.26
        cx = o + (w - 2) / 2
        top = arc(cx, o + H - r, r, 35, 265)
        bot = arc(cx, o + r, r, 85, -145)
        return w, [top + bot]
    raise ValueError(ch)


def spheres_for_letter(ch, rng, frame):
    w, paths = strokes(ch)
    sph = []
    pts = []                                                  # where branches can sprout
    for path in paths:
        for (x0, y0), (x1, y1) in zip(path[:-1], path[1:]):
            L = math.hypot(x1 - x0, y1 - y0)
            n = max(2, int(L / 0.6))
            for i in range(n + 1):
                t = i / n
                x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
                lump = 0.18 * math.sin(x * 1.3 + y * 0.9) + 0.12 * math.sin(y * 2.1 + 1.7)
                z = 1.2 * math.sin(x * 0.4 + y * 0.3)
                sph.append((x, y, z, R + lump, 0.0))
                pts.append((x, y))
    # little coral branches, mostly growing up / outward, ending in knobbly tips
    sway = math.sin(frame / 4 * 2 * math.pi)
    # sprout only where a branch can't cross the letter: off the top edge (growing up) or off the
    # outer sides (growing out and up)
    ys_all = [p[1] for p in pts]
    top_y = max(ys_all)
    xs_all = [p[0] for p in pts]
    left_x, right_x = min(xs_all), max(xs_all)
    tops = [p for p in pts if p[1] > top_y - 2.5]
    lefts = [p for p in pts if p[0] < left_x + 1.5 and LH * 0.3 < p[1] < top_y - 4]
    rights = [p for p in pts if p[0] > right_x - 1.5 and LH * 0.3 < p[1] < top_y - 4]
    n_br = 3 if ch in "IL" else 4
    for k in range(n_br):
        r = rng.random()
        if r < 0.65 or not (lefts or rights):
            x, y = tops[rng.randrange(len(tops))]
            ang = rng.uniform(-35, 35)
        elif (r < 0.83 and lefts) or not rights:
            x, y = lefts[rng.randrange(len(lefts))]
            ang = rng.uniform(-70, -40)
        else:
            x, y = rights[rng.randrange(len(rights))]
            ang = rng.uniform(40, 70)
        ang = math.radians(ang) + sway * 0.12 * (1 if k % 2 else -1)
        L = rng.uniform(7, 12)
        dx, dy = math.sin(ang), math.cos(ang)
        z0 = rng.uniform(-2.5, 0.5)
        steps = int(L / 0.5)
        for i in range(steps + 1):
            t = i / steps
            bx = x + dx * L * t + sway * 0.6 * t * t * (1 if k % 2 else -1)
            by = y + dy * L * t
            sph.append((bx, by, z0 - t * 1.0, 1.7 - 0.45 * t, 0.0))
        sph.append((bx, by, z0 - 1.0, 1.9, 1.0))                # the knobbly tip
        if rng.random() < 0.5:                                # a tiny fork
            fa = ang + math.radians(rng.choice([-40, 40]))
            for i in range(9):
                t = i / 8
                fx, fy = x + dx * L * 0.55 + math.sin(fa) * 6 * t, y + dy * L * 0.55 + math.cos(fa) * 6 * t
                sph.append((fx, fy, z0 - 0.6, 1.25, 0.0))
            sph.append((fx, fy, z0 - 0.6, 1.6, 1.0))
    return w, sph


def render_letter(ch, color, seed, frame):
    rng = random.Random(seed)
    w, sph = spheres_for_letter(ch, rng, frame)
    W = int(w + 2 * PAD + 2)
    H = CH
    depth = np.full((H, W), np.inf)
    nrm = np.zeros((H, W, 3)); tipn = np.zeros((H, W)); pos = np.zeros((H, W, 3))
    for (cx, cy, cz, r, tip) in sph:
        px, py = cx + PAD, H - BOT - cy                       # y up -> image rows
        x0, x1 = int(max(0, px - r - 1)), int(min(W, px + r + 2))
        y0, y1 = int(max(0, py - r - 1)), int(min(H, py + r + 2))
        if x0 >= x1 or y0 >= y1:
            continue
        ys, xs = np.mgrid[y0:y1, x0:x1]
        dx, dy = xs + 0.5 - px, ys + 0.5 - py
        d2 = dx * dx + dy * dy
        hit = d2 < r * r
        dz = np.sqrt(np.maximum(r * r - d2, 0))
        z = cz - dz
        closer = hit & (z < depth[y0:y1, x0:x1])
        if not closer.any():
            continue
        depth[y0:y1, x0:x1][closer] = z[closer]
        nrm[y0:y1, x0:x1][closer] = np.stack([dx / r, -dy / r, -dz / r], -1)[closer]
        tipn[y0:y1, x0:x1][closer] = tip
        pos[y0:y1, x0:x1][closer] = np.stack([xs + 0.5, -(ys + 0.5), z], -1)[closer]
    a = np.isfinite(depth)

    Ld = np.array([-0.45, 0.75, -0.5]); Ld /= np.linalg.norm(Ld)
    diff = np.clip((nrm @ Ld) * 0.6 + 0.4, 0, 1)
    Hh = Ld + np.array([0, 0, -1.0]); Hh /= np.linalg.norm(Hh)
    spec = np.clip(nrm @ Hh, 0, 1) ** 20
    dpad = np.pad(np.where(a, depth, 1e3), 2, mode="edge")
    occl = np.zeros_like(depth)
    for oy in (-2, 0, 2):
        for ox in (-2, 0, 2):
            nb = dpad[2 + oy:2 + oy + H, 2 + ox:2 + ox + W]
            occl += np.clip((depth - nb) / 6.0, 0, 1)
    occl = np.clip(occl / 4.0, 0, 1)
    light = np.clip(diff * (1 - 0.5 * occl) + spec * 0.55, 0, 1.3)
    cell = np.sin(pos[..., 0] * 2.1 + pos[..., 1] * 0.7) * np.sin(pos[..., 1] * 2.3 + 1.3) * np.sin(pos[..., 2] * 1.7 + 0.4)
    pits = (cell > 0.8) & (tipn < 0.5)

    def mix(c, d, t):
        return tuple(int(round(c[i] + (d[i] - c[i]) * t)) for i in range(3))

    img = np.zeros((H, W, 4), np.uint8)
    for y, x in zip(*np.where(a)):
        base = mix(color, LIGHT, 0.45) if tipn[y, x] > 0.5 else color
        L = light[y, x] - (0.12 if pits[y, x] else 0.0)
        band = int(np.clip(L * 5, 0, 5))
        c = [mix(base, DARK, 0.6), mix(base, DARK, 0.35), mix(base, DARK, 0.12), base,
             mix(base, LIGHT, 0.3), mix(base, LIGHT, 0.65)][band]
        img[y, x, :3] = c; img[y, x, 3] = 255

    # outline: silhouette + depth edges (a branch passing in front of a stroke)
    dil = a.copy()
    dil[1:, :] |= a[:-1, :]; dil[:-1, :] |= a[1:, :]; dil[:, 1:] |= a[:, :-1]; dil[:, :-1] |= a[:, 1:]
    d = np.where(a, depth, np.inf)
    for oy, ox in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        nb = np.roll(np.roll(d, oy, 0), ox, 1)
        with np.errstate(invalid="ignore"):
            de = a & np.isfinite(nb) & (d - nb > 3)
        img[de, :3] = DEPTH_EDGE
    edge = dil & ~a
    # drop shadow (down-right), under everything
    sh = np.zeros_like(dil); sh[2:, 1:] = dil[:-2, :-1]
    shadow = sh & ~dil
    img[shadow] = SHADOW + (200,)
    img[edge, :3] = OUTLINE; img[edge, 3] = 255
    return img


def tags():
    digits = {"1": [".#.", "##.", ".#.", ".#.", "###"], "2": ["##.", "..#", ".#.", "#..", "###"]}
    for d, rows in digits.items():
        img = np.zeros((13, 9, 4), np.uint8)
        box = np.zeros((13, 9), bool); box[0:8, 0:9] = True
        box[0, 0] = box[0, 8] = box[7, 0] = box[7, 8] = False
        for i in range(3):                                   # pointer under the tag
            box[8 + i, 2 + i:7 - i] = True
        img[box] = (126, 200, 242, 255)
        inner = np.zeros_like(box); inner[1:7, 1:8] = True; inner[1, 1] = inner[1, 7] = inner[6, 1] = inner[6, 7] = False
        img[inner] = (10, 24, 32, 255)
        for y, row in enumerate(rows):
            for x, c in enumerate(row):
                if c == "#":
                    img[1 + y, 3 + x] = (214, 236, 248, 255)
        Image.fromarray(img).save(f"Assets/Resources/UI/select_{d}.png")


def main():
    for f in os.listdir(OUT):                                 # clear the old letters
        if f.startswith("logo_") and f.endswith(".png"):
            os.remove(os.path.join(OUT, f))
    xs, x, last_w = [], 0, 0
    for i, ch in enumerate(WORD):
        for f in range(4):
            img = render_letter(ch, CORALS[i % len(CORALS)], 100 + i * 17, f)
            Image.fromarray(img).save(OUT + f"logo_{i}_{f}.png")
        xs.append(x)
        last_w = img.shape[1]
        x += last_w + GAP
    total_w, total_h = xs[-1] + last_w, CH
    with open(OUT + "layout.txt", "w") as fh:
        fh.write(" ".join(str(v) for v in xs) + "\n" + f"{total_w} {total_h}\n")
    tags()
    im = Image.new("RGBA", (total_w, total_h))
    for i in range(len(WORD)):
        im.alpha_composite(Image.open(OUT + f"logo_{i}_0.png"), (xs[i], 0))
    im.save("logo_preview.png")
    print("logo", total_w, "x", total_h)


if __name__ == "__main__":
    main()
