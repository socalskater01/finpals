"""Pre-drawn turnaround frames for every fish species: a head-first bend.

    python fish_turn_frames.py            (after the swim / depth frames exist)

When a fish changes direction, SwimAnimation plays these instead of flipping instantly. A real
fish turns head-first and never gets thinner than its own body, so:
  turn_in_0..2   the HEAD swings round first: the front half (art faces right, so x > centre)
                 foreshortens faster than the tail, down to MIN_W at the tightest
  (flip)
  turn_out_2..0  now facing the new way, the head is round already and the TAIL catches up:
                 the same squeeze with the halves swapped, played back out to full width
(A plain uniform squeeze to a thin sliver read as a flat paper cut-out spinning.)

Never live-squashed (that drops outline columns and makes pixels crawl): each frame is swim_0
with its outline stripped, the fill warped horizontally about the canvas centre with 8x
supersampling (majority colour, no blending), tidied, and ONE clean 1px outline regenerated in
the sprite's own outline colour (the most common edge colour, so it works for every species).
Same canvas as swim_0, so a centre pivot keeps the fish in place.
Output per species and size (Swim/, Swim/Depth85/, Swim/Depth70/).
"""
import glob
import os

import numpy as np
from PIL import Image

from fish_tilt_frames import tidy

MIN_W = 0.45                     # never thinner than this (a fish's body has thickness)
STEPS = [1 / 3, 2 / 3, 1.0]      # turn progress of each frame
LEAD, LAG = 1.4, 0.6             # how far ahead the leading half is / behind the trailing half
SS = 8
SIZES = ["", "Depth85", "Depth70"]


def edge_ring(a):
    pad = np.pad(a, 1, constant_values=False)
    out4 = ~pad[:-2, 1:-1] | ~pad[2:, 1:-1] | ~pad[1:-1, :-2] | ~pad[1:-1, 2:]
    return a & out4


def warp(rgb, a, s_head, s_tail):
    """Squeeze the head side (x > centre) by s_head and the tail side by s_tail."""
    h, w = a.shape
    cx = w / 2
    oy, ox = np.mgrid[0:h, 0:w]
    sub = (np.arange(SS) + 0.5) / SS
    px = ox[..., None] + sub[None, None, :]
    dx = px - cx
    ix = np.floor(cx + dx / np.where(dx > 0, s_head, s_tail)).astype(int)   # rows unchanged
    inside = (ix >= 0) & (ix < w)
    ixc = np.clip(ix, 0, w - 1)
    iy = np.repeat(oy[..., None], SS, -1)
    hit = inside & a[iy, ixc]
    out_a = hit.mean(-1) >= 0.5
    out_rgb = np.zeros((h, w, 3), int)
    cols = rgb[iy, ixc]
    for y, x in zip(*np.where(out_a)):
        cs = cols[y, x][hit[y, x]]
        keys, counts = np.unique(cs, axis=0, return_counts=True)
        out_rgb[y, x] = keys[counts.argmax()]
    return out_rgb, out_a


def width(t):
    return 1.0 - (1.0 - MIN_W) * min(1.0, t)


def clear_old(d):
    for f in glob.glob(os.path.join(d, "turn_*.png")) + glob.glob(os.path.join(d, "turn_*.png.meta")):
        os.remove(f)


def save(rgb, a, outline, shape, path):
    rgb, a = tidy(rgb, a)
    dil = a.copy()
    dil[1:, :] |= a[:-1, :]; dil[:-1, :] |= a[1:, :]
    dil[:, 1:] |= a[:, :-1]; dil[:, :-1] |= a[:, 1:]
    ol = dil & ~a
    out = np.zeros(shape, np.uint8)
    out[a, :3] = rgb[a]
    out[ol, :3] = outline
    out[..., 3] = np.where(a | ol, 255, 0)
    Image.fromarray(out).save(path)


def make(path, out_dir):
    src = np.array(Image.open(path).convert("RGBA")).astype(int)
    a = src[..., 3] > 0
    rgb = src[..., :3].copy()
    ring = edge_ring(a)
    keys, counts = np.unique(rgb[ring], axis=0, return_counts=True)
    outline = keys[counts.argmax()]
    fill = a & ~(ring & (np.abs(rgb - outline).sum(-1) == 0))   # strip the outline (only outline-coloured edge px)
    for i, t in enumerate(STEPS):
        lead, lag = width(t * LEAD), width(t * LAG)
        save(*warp(rgb, fill, lead, lag), outline, src.shape, os.path.join(out_dir, f"turn_in_{i}.png"))
        save(*warp(rgb, fill, lag, lead), outline, src.shape, os.path.join(out_dir, f"turn_out_{i}.png"))


def main():
    for swim in sorted(glob.glob("Assets/Art/Fish/*/Swim")):
        n = 0
        for size in SIZES:
            d = os.path.join(swim, size) if size else swim
            p = os.path.join(d, "swim_0.png")
            if os.path.exists(p):
                clear_old(d)
                make(p, d); n += 1
        print(swim, "->", n, "sizes")


if __name__ == "__main__":
    main()
