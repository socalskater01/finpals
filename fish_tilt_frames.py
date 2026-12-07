"""Generate tilted copies of the goldfish swim cycle (for nibbling food).

    python fish_tilt_frames.py        (run after fish_swim_frames.py)

For each swim frame and each tilt (+/-10, +/-20 degrees; + = nose up) the fill is rotated
with 8x8 supersampling (majority colour per pixel), the eye is re-stamped unrotated so it
stays a crisp 2x2 pupil, and ONE clean 1px outline is regenerated around the result —
so tilted frames are as clean as the straight ones (no live sprite rotation, no pixel crawl).
Output: Assets/Art/Fish/Goldfish/Swim/tilt_{u10,u20,d10,d20}_{0..7}.png, 51x43, fish centred
(same centre as the 43x27 swim frames, so a centre pivot keeps the fish in place).
"""
import math
import os

import numpy as np
from PIL import Image

DIR = "Assets/Art/Fish/Goldfish/Swim/"
OUTLINE = np.array([78, 40, 27])
PUPIL = np.array([22, 12, 10])
N = 8
TILTS = {"u10": 10, "u20": 20, "d10": -10, "d20": -20}
OW, OH = 51, 43                       # output canvas (odd, like 43x27, so centres line up)
SS = 8                                # supersampling per axis

# eye stamp in swim-frame coords (43x27): pupil 2x2 + cream ring (plus shape)
EYE_PUPIL = [(35, 13), (36, 13), (35, 14), (36, 14)]
EYE_RING = [(35, 12), (36, 12), (35, 15), (36, 15), (34, 13), (34, 14), (37, 13), (37, 14)]
EYE_CENTER = (36.0, 14.0)             # pixel-corner coordinates of the pupil's centre


def rotate_fill(rgb, a, deg, cx, cy):
    """Rotate an image's opaque pixels by deg (screen CCW, + = nose up) about (cx, cy)."""
    h, w = a.shape
    t = math.radians(deg)
    c, s = math.cos(t), math.sin(t)
    oy, ox = np.mgrid[0:OH, 0:OW]
    sub = (np.arange(SS) + 0.5) / SS
    # every output pixel sampled SS x SS times, inverse-rotated into the source
    px = ox[..., None, None] + sub[None, None, None, :]
    py = oy[..., None, None] + sub[None, None, :, None]
    vx, vy = px - OW / 2, -(py - OH / 2)                 # screen coords (y up)
    sx, sy = c * vx + s * vy, -s * vx + c * vy            # inverse rotation
    ix = np.floor(sx + cx).astype(int)
    iy = np.floor(-sy + cy).astype(int)
    inside = (ix >= 0) & (ix < w) & (iy >= 0) & (iy < h)
    ixc, iyc = np.clip(ix, 0, w - 1), np.clip(iy, 0, h - 1)
    hit = inside & a[iyc, ixc]
    out_a = hit.reshape(OH, OW, -1).mean(-1) >= 0.5
    out_rgb = np.zeros((OH, OW, 3), int)
    cols = rgb[iyc, ixc].reshape(OH, OW, SS * SS, 3)
    hits = hit.reshape(OH, OW, SS * SS)
    for y, x in zip(*np.where(out_a)):
        cs = cols[y, x][hits[y, x]]
        keys, counts = np.unique(cs, axis=0, return_counts=True)
        out_rgb[y, x] = keys[counts.argmax()]              # majority colour, no blending
    return out_rgb, out_a


def tidy(rgb, a):
    """Drop isolated pixels and 1px nubs on flat edges, fill single-pixel pinholes."""
    H, W = a.shape
    for _ in range(2):
        n4 = np.zeros_like(a, int)
        n4[1:, :] += a[:-1, :]; n4[:-1, :] += a[1:, :]; n4[:, 1:] += a[:, :-1]; n4[:, :-1] += a[:, 1:]
        a = a & (n4 > 0)
        # a nub: one neighbour, and that neighbour sits in a solid edge (>=3 neighbours).
        # Real fin tips end on a thin (<=2 neighbour) run, so they're kept.
        for y, x in zip(*np.where(a & (n4 == 1))):
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                Y, X = y + dy, x + dx
                if 0 <= Y < H and 0 <= X < W and a[Y, X]:
                    if n4[Y, X] >= 3:
                        a[y, x] = False
                    break
        holes = ~a & (n4 >= 3)
        for y, x in zip(*np.where(holes)):
            nb = [rgb[y + dy, x + dx] for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1))
                  if 0 <= y + dy < H and 0 <= x + dx < W and a[y + dy, x + dx]]
            if nb: rgb[y, x] = nb[0]; a[y, x] = True
    return rgb, a


def main():
    for k in range(N):
        src = np.array(Image.open(os.path.join(DIR, f"swim_{k}.png")).convert("RGBA")).astype(int)
        h, w = src.shape[:2]
        a = src[..., 3] > 0
        rgb = src[..., :3].copy()
        a &= ~(np.abs(rgb - OUTLINE).sum(-1) == 0)          # strip the outline

        eye = {p: tuple(rgb[p[1], p[0]]) for p in EYE_PUPIL + EYE_RING}
        head = rgb[14, 32].copy()                           # body colour just behind the eye
        for (x, y) in EYE_PUPIL + EYE_RING:
            rgb[y, x] = head                                # rotate an eyeless head...

        for name, deg in TILTS.items():
            r_rgb, r_a = rotate_fill(rgb, a, deg, w / 2, h / 2)
            r_rgb, r_a = tidy(r_rgb, r_a)

            # ...then stamp the eye back, unrotated, at the rotated eye position
            t = math.radians(deg)
            ex, ey = EYE_CENTER[0] - w / 2, -(EYE_CENTER[1] - h / 2)
            rx, ry = math.cos(t) * ex - math.sin(t) * ey, math.sin(t) * ex + math.cos(t) * ey
            cxo, cyo = rx + OW / 2, -ry + OH / 2
            dx, dy = round(cxo - EYE_CENTER[0]), round(cyo - EYE_CENTER[1])
            for (x, y), col in eye.items():
                X, Y = x + dx, y + dy
                if 0 <= X < OW and 0 <= Y < OH and r_a[Y, X]:
                    r_rgb[Y, X] = col

            dil = r_a.copy()
            dil[1:, :] |= r_a[:-1, :]; dil[:-1, :] |= r_a[1:, :]
            dil[:, 1:] |= r_a[:, :-1]; dil[:, :-1] |= r_a[:, 1:]
            outline = dil & ~r_a
            out = np.zeros((OH, OW, 4), np.uint8)
            out[r_a, :3] = r_rgb[r_a]
            out[outline, :3] = OUTLINE
            out[..., 3] = np.where(r_a | outline, 255, 0)
            Image.fromarray(out).save(os.path.join(DIR, f"tilt_{name}_{k}.png"))
    print("wrote", N * len(TILTS), "tilted frames to", DIR)


if __name__ == "__main__":
    main()
