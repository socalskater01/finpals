"""Native 4x for SOFT art: glows and clouds (prop glows, the gift-chest / tide-pot / jelly glows, the
octopus ink cloud).

    python hd_soft.py          (then FINPALS > HD > Apply HD Import Settings)

These are fields, not shapes: a few stepped alpha bands (and a couple of colours) fading out. The
generic upscaler treats every band edge as an outline to smooth into lumps. Here the 1x original
(ArtSource/px1x) is resampled as a continuous field: alpha and colour are bilinearly upsampled
4x, then re-quantised to the original's own alpha levels / colours with a 4x4 ordered dither at
the FINE resolution - the same look, but with a fine, even dither instead of chunky steps.
"""
import glob
import os

import numpy as np
from PIL import Image

import hd_pipeline

S = 4
ARCH = hd_pipeline.ARCHIVE
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0

FILES = sorted(set(
    [p for p in glob.glob(os.path.join(ARCH, "Assets/Art/Decor/*/*_glow.png"))] +
    [os.path.join(ARCH, p) for p in ("Assets/Art/Gift/chest_glow.png", "Assets/Resources/Economy/pot_glow.png",
                                     "Assets/Art/Jelly/jelly_glow.png")] +
    glob.glob(os.path.join(ARCH, "Assets/Resources/Critters/ink_*.png"))))


def up(ch, h, w):
    """bilinear upsample of a float field with pixel-centre alignment (edges clamp)."""
    src_h, src_w = ch.shape
    ys = (np.arange(h) + 0.5) / S - 0.5
    xs = (np.arange(w) + 0.5) / S - 0.5
    y0 = np.clip(np.floor(ys).astype(int), 0, src_h - 1); y1 = np.clip(y0 + 1, 0, src_h - 1)
    x0 = np.clip(np.floor(xs).astype(int), 0, src_w - 1); x1 = np.clip(x0 + 1, 0, src_w - 1)
    fy = np.clip(ys - np.floor(ys), 0, 1)[:, None]; fx = np.clip(xs - np.floor(xs), 0, 1)[None, :]
    a = ch[y0][:, x0]; b = ch[y0][:, x1]; c = ch[y1][:, x0]; d = ch[y1][:, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def blur(ch, passes=1):
    """[1 2 1] blur: dissolves the 1x dither pattern into the smooth field it stood for."""
    for _ in range(passes):
        p = np.pad(ch, 1, mode="edge")
        ch = (p[:-2] + 2 * p[1:-1] + p[2:]) / 4
        p = np.pad(ch, 1, mode="edge")
        ch = (p[:, :-2] + 2 * p[:, 1:-1] + p[:, 2:]) / 4
    return ch


def soften(img, passes=1):
    h1, w1 = img.shape[:2]
    h, w = h1 * S, w1 * S
    alpha = img[..., 3].astype(float)
    levels = np.unique(alpha)                                     # e.g. 0, 40, 80, 130
    A = up(blur(alpha, passes), h, w)
    iy, ix = np.mgrid[0:h, 0:w]
    dth = BAYER[iy % 4, ix % 4]
    # dithered quantisation between neighbouring levels
    idx = np.clip(np.searchsorted(levels, A, side="right") - 1, 0, len(levels) - 1)
    lo = levels[idx]; hi = levels[np.clip(idx + 1, 0, len(levels) - 1)]
    frac = np.where(hi > lo, (A - lo) / np.maximum(hi - lo, 1e-6), 0)
    qa = np.where(frac > dth, hi, lo)
    # colour: upsample premultiplied rgb, pick the nearest of the original colours
    cols = np.unique(img[img[..., 3] > 0][:, :3], axis=0)
    out = np.zeros((h, w, 4), np.uint8)
    if len(cols) == 0: return out
    wsum = up(blur(alpha, passes), h, w) + 1e-6
    rgb = np.stack([up(blur(img[..., c].astype(float) * alpha, passes), h, w) / wsum for c in range(3)], -1)
    if len(cols) == 1:
        out[..., :3] = cols[0]
    else:
        # dither between the two nearest colours too, so colour bands blend as finely as alpha
        d = ((rgb[..., None, :] - cols[None, None].astype(float)) ** 2).sum(-1)
        order = np.argsort(d, -1)
        n0, n1 = order[..., 0], order[..., 1]
        d0 = np.take_along_axis(d, n0[..., None], -1)[..., 0]; d1 = np.take_along_axis(d, n1[..., None], -1)[..., 0]
        t = np.sqrt(d0) / np.maximum(np.sqrt(d0) + np.sqrt(d1), 1e-6)
        pick = np.where(t > dth * 0.9 + 0.05, n1, n0)
        out[..., :3] = cols[pick]
    out[..., 3] = qa.astype(np.uint8)
    out[qa == 0] = 0
    return out


def main():
    done = []
    for src in FILES:
        if not os.path.exists(src): continue
        rel = os.path.relpath(src, ARCH).replace("\\", "/")
        img = np.array(Image.open(src).convert("RGBA"))
        Image.fromarray(soften(img, 1 if "ink_" in rel else 2)).save(os.path.join(hd_pipeline.ROOT, rel))
        done.append(rel)
    hd_pipeline.register_native(done)
    print(len(done), "soft files redone:", ", ".join(os.path.basename(p) for p in done))


if __name__ == "__main__":
    main()
