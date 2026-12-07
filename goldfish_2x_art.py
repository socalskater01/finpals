"""Goldfish v4: the SAME goldfish at twice the pixel density (64 PPU), with the Sunveil-style shimmer.

    python goldfish_2x_art.py
    then in Unity: FINPALS > Goldfish 2x: import + rebuild layers  (Editor/Goldfish2xBuilder.cs)

Keeps the v3 look (goldfish_25d_art.py: per-column cylinder lighting, shine band, staggered scales,
glimmer, gill arc, see-through fins) and the v1 silhouette, but every pixel is half the size:
  - silhouette: the 39x23 v1 shape, doubled and smoothed (rounded corners instead of 2x2 steps)
  - body      : the same cylinder light ramp, evaluated per 2x pixel (smoother bands, light dither)
  - scales    : twice as many, smaller (3px arcs), lit top edges, GLINT-key tops on the shine band
  - head      : smooth gill arc (shadow behind / light in front), socket shadow, mouth, round 4x4 eye
  - fins      : root -> tip ramp, finer alternating rays, lit leading edge, and SEE-THROUGH (alpha < 1)
                so the ModularFish shader can run the veil light ripple through them
Frames are written over the existing Goldfish/Swim files (same names -> same GUIDs, prefab links kept).
The 32 PPU frames are backed up to ArtSource/goldfish_v3_swim_32ppu/ the first time.
"""
import math
import os
import shutil

import numpy as np
from PIL import Image

from fish_kit import PUPIL, Species, crop, icon

SRC = "ArtSource/goldfish_source_side_v1.png"     # silhouette + part source (39x23)
OUT = "Assets/Art/Fish/Goldfish/Swim"
BACKUP = "ArtSource/goldfish_v3_swim_32ppu"
S = 2

SRC_OUTLINE = (54, 26, 18)
OUTLINE = (78, 40, 27)
GLINT = (255, 216, 160)
EYE_RING = (255, 248, 230)
EYE_SHINE = (255, 255, 255)
SPEC = (255, 252, 236)
RAMP = [(150, 38, 30), (178, 46, 30), (204, 60, 32), (226, 82, 36), (242, 106, 42),
        (252, 130, 50), (255, 154, 62), (255, 180, 88), (255, 206, 128), (255, 228, 170), (255, 244, 214)]
REFLECT = (255, 222, 156)
GILL_DARK, GILL_LIGHT = (196, 58, 32), (255, 176, 92)
FIN = [(232, 98, 42), (248, 128, 58), (255, 156, 84), (255, 182, 116), (255, 206, 150), (255, 226, 184)]
FIN_RAY = [(210, 76, 36), (230, 104, 50), (244, 134, 74), (250, 162, 104), (252, 188, 136), (254, 208, 166)]
FIN_EDGE = (255, 236, 200)
# see-through fins: root nearly solid -> tips let a little water through (ripple shows on these)
FIN_ALPHA = [250, 246, 240, 234, 228, 222]
BAYER = np.array([[0, 2], [3, 1]]) / 4.0


def cyl(t):
    """light level (0..10) across the body height, t = 0 (back) .. 1 (belly) - same as v3"""
    if t < 0.10:
        return 3.0 + t * 40
    if t < 0.34:
        return 10.2 - abs(t - 0.22) * 16
    if t < 0.62:
        return 7.1 - (t - 0.34) * 14
    return 3.2 + (t - 0.62) * 10


def smooth_mask(m, s=S, ss=8, sigma=3.2):
    """double a pixel mask with rounded corners: render at ss*s, blur, threshold, box down to s."""
    from PIL import ImageFilter
    big = Image.fromarray((m * 255).astype(np.uint8)).resize((m.shape[1] * s * ss, m.shape[0] * s * ss), Image.NEAREST)
    big = big.filter(ImageFilter.GaussianBlur(sigma))
    a = np.array(big).astype(float) / 255
    a = a.reshape(m.shape[0] * s, ss, m.shape[1] * s, ss).mean((1, 3))
    return a >= 0.5


def paint():
    src = np.array(Image.open(SRC).convert("RGBA")).astype(int)
    h, w = src.shape[:2]
    rgb = src[..., :3]
    a = src[..., 3] > 0
    is_ol = a & (np.abs(rgb - SRC_OUTLINE).sum(-1) == 0)
    is_pupil = a & (np.abs(rgb - PUPIL).sum(-1) == 0)
    fill = a & ~is_ol
    pale = fill & np.isin(rgb[..., 1], (204, 179)) & np.isin(rgb[..., 0], (242, 237))
    ys, xs = np.mgrid[0:h, 0:w]
    eye_ring = fill & ~is_pupil & pale & (xs >= 32) & (xs <= 35) & (ys >= 9) & (ys <= 13)
    tail = fill & (xs < 10)
    dorsal = fill & pale & (ys <= 7) & (xs >= 10)
    lower = fill & pale & (ys >= 15) & (xs <= 21)
    # part labels on the source: 1 body, 2 tail, 3 dorsal, 4 lower
    lab = np.zeros((h, w), int)
    lab[fill] = 1
    lab[tail] = 2; lab[dorsal] = 3; lab[lower] = 4

    # ---- 2x silhouette (smoothed) and labels (nearest source label; new edge pixels take a neighbour's)
    H, W = h * S, w * S
    m2 = smooth_mask(fill)
    L = np.zeros((H, W), int)
    Y, X = np.mgrid[0:H, 0:W]
    base = lab[Y // S, X // S]
    L[m2] = base[m2]
    for y, x in zip(*np.where(m2 & (L == 0))):
        sy, sx = y // S, x // S
        best = 0
        for r in (1, 2):
            cands = [lab[yy, xx] for yy in range(max(0, sy - r), min(h, sy + r + 1))
                     for xx in range(max(0, sx - r), min(w, sx + r + 1)) if lab[yy, xx]]
            if cands:
                best = max(set(cands), key=cands.count); break
        L[y, x] = best or 1
    body = L == 1; tl = L == 2; dl = L == 3; lo = L == 4
    out = np.zeros((H, W, 3), int)
    alpha = np.where(m2, 255, 0)

    # ---- body: v3 cylinder shading per column, evaluated at 2x, with a light dither between levels
    bx = np.where(body.any(0))[0]
    x0, x1 = bx.min(), bx.max()
    level = np.full((H, W), -1.0)
    reflect = np.zeros((H, W), bool)
    for x in range(x0, x1 + 1):
        col = np.where(body[:, x])[0]
        if len(col) == 0:
            continue
        top, bot = col.min(), col.max()
        u = (x - x0) / max(x1 - x0, 1)
        along = -1.4 * max(0.0, 0.25 - u) / 0.25
        along += 0.5 if 0.72 < u < 0.92 else 0.0
        along -= 1.2 * max(0.0, u - 0.94) / 0.06
        for y in col:
            t = (y - top) / max(bot - top, 1)
            level[y, x] = cyl(t) + along
        if bot - top >= 8 and 0.12 < u < 0.9:
            reflect[bot, x] = True                       # reflected light on the belly edge
    lv = np.clip(np.floor(level + BAYER[Y % 2, X % 2] * 0.9 + 0.05), 0, 10).astype(int)
    out[body] = np.array(RAMP)[lv[body]]
    out[reflect] = REFLECT

    # ---- scales: twice as many (pitch 4 at 2x), 3px shaded arc, lit top edge, glimmer on the shine band
    glint = np.zeros((H, W), bool)
    for row, cy in enumerate(range(15, 30, 3)):
        for cx in range(21 + (row % 2) * 2, 60, 4):
            if not (body[cy, cx] and body[cy + 1, cx] and body[cy + 1, cx - 1] and body[cy + 1, cx + 1]):
                continue
            b = lv[cy, cx]
            for (x, y) in ((cx - 1, cy + 1), (cx, cy + 2), (cx + 1, cy + 1)):
                if body[y, x] and not reflect[y, x]:
                    out[y, x] = RAMP[max(0, lv[y, x] - 1)]
            if body[cy, cx + 1]:
                out[cy, cx + 1] = RAMP[min(10, b + 1)]
            if b >= 6 and cx >= 24:
                glint[cy, cx] = True
            elif b >= 3 and (cx // 2 + row) % 3 == 0:
                glint[cy, cx] = True
    glint |= body & (lv >= 9) & ((X + Y * 2) % 5 == 0) & (X >= 24) & (X <= 60)
    out[glint & body] = GLINT
    # specular streak along the shine band (brightest pixel per column), white-gold
    for x in range(32, 60):
        col = np.where(body[:, x])[0]
        if len(col) == 0:
            continue
        y = col[np.argmax(level[col, x])]
        if lv[y, x] >= 9 and not glint[y, x] and x % 3 != 0:
            out[y, x] = SPEC

    # ---- head: smooth gill arc, socket shadow, mouth
    for t in np.linspace(-1, 1, 60):
        gx, gy = 59.4 - 2.4 * (1 - t * t), 22.5 + 6.8 * t
        x, y = int(round(gx)), int(round(gy))
        if body[y, x]:
            out[y, x] = GILL_DARK
            if body[y, x - 1] and not glint[y, x - 1]:
                out[y, x - 1] = RAMP[max(0, lv[y, x - 1] - 1)]
            if body[y, x + 1]:
                out[y, x + 1] = GILL_LIGHT
    ring = ((X + 0.5 - 68.0) ** 2 + (Y + 0.5 - 24.0) ** 2 <= 4.4 ** 2) & body   # the pale eye ring (v1: ~4x4)
    out[ring] = EYE_RING
    for x in range(63, 72):                                        # socket shadow under the eye
        if body[29, x] and not ring[29, x]:
            out[29, x] = RAMP[4]
    for x in (72, 73, 74, 75):                                     # mouth line
        if body[25, x]:
            out[25, x] = RAMP[2]

    # ---- fins: root -> tip ramp, finer alternating rays, lit leading edge, see-through
    outside = ~m2

    def touches(x, y, dx, dy):
        xx, yy = x + dx, y + dy
        return not (0 <= xx < W and 0 <= yy < H) or outside[yy, xx]

    def paint_fin(mask, dist, ray, edge):
        d = dist[mask].astype(float)
        d = (d - d.min()) / max(d.max() - d.min(), 1)
        for (y, x), t in zip(zip(*np.where(mask)), d):
            i = min(int(t * len(FIN)), len(FIN) - 1)
            c = FIN_RAY[i] if ray(x, y) else FIN[i]
            if edge(x, y):
                c = FIN_EDGE
            out[y, x] = c
            alpha[y, x] = FIN_ALPHA[i]

    paint_fin(tl, 20 - X, lambda x, y: x < 18 and round((y - 22.5) / max(20 - x, 1) * 9) % 2 == 0,
              lambda x, y: y < 22 and touches(x, y, 0, -1) and x < 14)
    paint_fin(dl, 16 - Y, lambda x, y: y <= 12 and (x + y) % 4 == 0,
              lambda x, y: touches(x, y, -1, 0) and y <= 9)
    paint_fin(lo, Y - 28, lambda x, y: y >= 32 and (x - y) % 4 == 0, lambda x, y: False)
    return out, alpha, L


class Goldfish2x(Species):
    name = "goldfish"
    W, H = 78, 46
    PAD = 4
    outline = OUTLINE
    eye, eye_ring = (66, 22), EYE_RING
    tail_joint = 20
    tail_amp, fin_amp, low_amp = 3.2, 2.4, 2.4
    pect_flap = 0

    def eye_pixels(self):
        ex, ey = self.eye
        corners = ((0, 0), (3, 0), (0, 3), (3, 3))
        pupil = [(ex + i, ey + j) for i in range(4) for j in range(4) if (i, j) not in corners]
        ring = [(ex + i, ey - 1) for i in (1, 2)] + [(ex + i, ey + 4) for i in (1, 2)] + \
               [(ex - 1, ey + j) for j in (1, 2)] + [(ex + 4, ey + j) for j in (1, 2)] + \
               [(ex + i, ey + j) for (i, j) in corners]
        return pupil, ring

    def stamp_eye(self, rgb, a, ox, oy):
        super().stamp_eye(rgb, a, ox, oy)
        ex, ey = self.eye
        if a[ey - 1 + oy, ex + 1 + ox]:
            rgb[ey - 1 + oy, ex + 1 + ox] = EYE_SHINE                # catch-light on the ring

    def draw(self):
        out, alpha, L = paint()
        self.alpha = alpha
        self.body.paint(L == 1, out)
        self.tail.paint(L == 2, out)
        self.upper.paint(L == 3, out)
        self.lower.paint(L == 4, out)


def fin_alpha(path):
    """fins are see-through: every FIN / FIN_RAY / FIN_EDGE colour gets its alpha back after the kit."""
    im = np.array(Image.open(path).convert("RGBA"))
    for ramp in (FIN, FIN_RAY):
        for c, a in zip(ramp, FIN_ALPHA):
            m = (im[..., :3] == np.array(c)).all(-1) & (im[..., 3] > 0)
            im[m, 3] = a
    m = (im[..., :3] == np.array(FIN_EDGE)).all(-1) & (im[..., 3] > 0)
    im[m, 3] = 236
    Image.fromarray(im).save(path)


def main():
    if not os.path.exists(BACKUP):
        shutil.copytree(OUT, BACKUP, ignore=shutil.ignore_patterns("*.meta"))
        print("backed up 32 PPU frames ->", BACKUP)
    sp = Goldfish2x()
    sp.export(OUT)
    import glob
    import fish_turn_frames as turn
    for size in turn.SIZES:
        d = os.path.join(OUT, size) if size else OUT
        turn.clear_old(d)
        turn.make(os.path.join(d, "swim_0.png"), d)
    for p in glob.glob(OUT + "/**/*.png", recursive=True):
        fin_alpha(p)
    print("goldfish 2x canvas", sp.canvas())


if __name__ == "__main__":
    main()
