"""Generate smaller copies of every goldfish frame, for fish swimming further back in the tank.

    python fish_depth_frames.py       (run after fish_swim_frames.py and fish_tilt_frames.py)

Each swim / tilt frame has its outline stripped, the fill is scaled about the canvas centre with
8x8 supersampling (majority colour per pixel, no blending), tidied, the eye is re-stamped so it
stays a crisp dark pupil, and ONE clean 1px outline is regenerated. The canvas size is kept, so
a centre pivot keeps the fish exactly in place when SwimAnimation swaps sizes.

Output: Assets/Art/Fish/Goldfish/Swim/Depth{85,70}/<same file names>.png
"""
import os

import numpy as np
from PIL import Image

from fish_tilt_frames import tidy

DIR = "Assets/Art/Fish/Goldfish/Swim/"
OUTLINE = np.array([78, 40, 27])
PUPIL = np.array([22, 12, 10])
SIZES = {"Depth85": 0.85, "Depth70": 0.70}
SS = 8
N = 8
NAMES = [f"swim_{k}" for k in range(N)] + [f"tilt_{t}_{k}" for t in ("u10", "u20", "d10", "d20") for k in range(N)]


def scale_fill(rgb, a, s):
    h, w = a.shape
    cx, cy = w / 2, h / 2
    oy, ox = np.mgrid[0:h, 0:w]
    sub = (np.arange(SS) + 0.5) / SS
    px = ox[..., None, None] + sub[None, None, None, :]
    py = oy[..., None, None] + sub[None, None, :, None]
    ix = np.floor(cx + (px - cx) / s).astype(int)
    iy = np.floor(cy + (py - cy) / s).astype(int)
    inside = (ix >= 0) & (ix < w) & (iy >= 0) & (iy < h)
    ixc, iyc = np.clip(ix, 0, w - 1), np.clip(iy, 0, h - 1)
    hit = inside & a[iyc, ixc]
    out_a = hit.reshape(h, w, -1).mean(-1) >= 0.5
    out_rgb = np.zeros((h, w, 3), int)
    cols = rgb[iyc, ixc].reshape(h, w, SS * SS, 3)
    hits = hit.reshape(h, w, SS * SS)
    for y, x in zip(*np.where(out_a)):
        cs = cols[y, x][hits[y, x]]
        keys, counts = np.unique(cs, axis=0, return_counts=True)
        out_rgb[y, x] = keys[counts.argmax()]
    return out_rgb, out_a


def main():
    for folder, s in SIZES.items():
        out_dir = os.path.join(DIR, folder)
        os.makedirs(out_dir, exist_ok=True)
        for name in NAMES:
            src = np.array(Image.open(os.path.join(DIR, name + ".png")).convert("RGBA")).astype(int)
            h, w = src.shape[:2]
            a = src[..., 3] > 0
            rgb = src[..., :3].copy()
            a &= ~(np.abs(rgb - OUTLINE).sum(-1) == 0)          # strip the outline

            pupil = a & (np.abs(rgb - PUPIL).sum(-1) < 12)
            py, px = np.where(pupil)
            ecx, ecy = px.mean() + 0.5, py.mean() + 0.5          # pupil centre (pixel corners)

            r_rgb, r_a = scale_fill(rgb, a, s)
            r_rgb, r_a = tidy(r_rgb, r_a)
            # drop any pupil pixels the vote kept, then stamp a clean one at the scaled spot
            stray = r_a & (np.abs(r_rgb - PUPIL).sum(-1) < 12)
            if stray.any():
                ring = r_rgb[r_a & ~stray]
                keys, counts = np.unique(ring, axis=0, return_counts=True)
                r_rgb[stray] = keys[counts.argmax()]
            ex, ey = w / 2 + (ecx - w / 2) * s, h / 2 + (ecy - h / 2) * s
            size = 2 if s >= 0.8 else 1
            x0, y0 = int(round(ex - size / 2)), int(round(ey - size / 2))
            for yy in range(y0, y0 + size):
                for xx in range(x0, x0 + size):
                    if 0 <= xx < w and 0 <= yy < h and r_a[yy, xx]:
                        r_rgb[yy, xx] = PUPIL

            dil = r_a.copy()
            dil[1:, :] |= r_a[:-1, :]; dil[:-1, :] |= r_a[1:, :]
            dil[:, 1:] |= r_a[:, :-1]; dil[:, :-1] |= r_a[:, 1:]
            outline = dil & ~r_a
            out = np.zeros((h, w, 4), np.uint8)
            out[r_a, :3] = r_rgb[r_a]
            out[outline, :3] = OUTLINE
            out[..., 3] = np.where(r_a | outline, 255, 0)
            Image.fromarray(out).save(os.path.join(out_dir, name + ".png"))
        print("wrote", len(NAMES), "frames to", out_dir)


if __name__ == "__main__":
    main()
