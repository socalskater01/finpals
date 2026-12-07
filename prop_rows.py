"""OBSOLETE since the HD pass: Decoration no longer uses the Row85/Row70 copies (depth is a runtime
scale now) and those folders were deleted. Kept only for reference.

Smaller copies of every prop frame, for props placed in the MIDDLE (85%) and BACK (70%) rows.

    python prop_rows.py        (reads props_row_list.txt — written by the Unity setup step)

For each listed sprite  <dir>/<name>.png  ->  <dir>/Row85/<name>.png  and  <dir>/Row70/<name>.png
Same canvas size and centre (so the pivot lines up); the fill is resampled with 8x8 supersampled
majority colour (no blending), tidied, and — for body layers — given one clean 1px outline again.
Overlay layers (lights, glints, lava...) have no outline and are just resampled, so they stay
lined up with the body.
"""
import os
import sys

import numpy as np
from PIL import Image

from fish_kit import finish, resample, tidy

SIZES = {"Row85": 0.85, "Row70": 0.70}


def outline_colour(img):
    """The colour of a 1px outline, if the sprite has one (most edge pixels share it)."""
    a = img[..., 3] > 0
    edge = a.copy()
    inner = a.copy()
    inner[1:, :] &= a[:-1, :]; inner[:-1, :] &= a[1:, :]; inner[:, 1:] &= a[:, :-1]; inner[:, :-1] &= a[:, 1:]
    edge &= ~inner
    if edge.sum() < 8:
        return None
    cols = img[edge][:, :3]
    keys, counts = np.unique(cols, axis=0, return_counts=True)
    i = counts.argmax()
    return tuple(int(v) for v in keys[i]) if counts[i] / edge.sum() > 0.55 else None


def is_overlay(path):
    """Lights / glints / eyes / lava / crystal layers: no outline, never strip anything."""
    n = os.path.basename(path)
    return "_fx" in n or "lights" in n


def shrink(img, s, overlay=False):
    h, w = img.shape[:2]
    ol = None if overlay else outline_colour(img)
    rgb = img[..., :3].astype(int)
    a = img[..., 3] > 0
    if ol is not None:
        a &= ~(np.abs(rgb - np.array(ol)).sum(-1) == 0)
    r_rgb, r_a = resample(rgb, a, w, h, 0.0, s)
    if ol is not None:
        r_rgb, r_a = tidy(r_rgb, r_a)
        return finish(r_rgb, r_a, ol)
    out = np.zeros((h, w, 4), np.uint8)
    out[r_a, :3] = r_rgb[r_a]
    out[r_a, 3] = 255
    return out


def main():
    paths = [l.strip() for l in open("props_row_list.txt") if l.strip()]
    for i, p in enumerate(paths):
        img = np.array(Image.open(p).convert("RGBA"))
        d, name = os.path.split(p)
        for folder, s in SIZES.items():
            os.makedirs(os.path.join(d, folder), exist_ok=True)
            Image.fromarray(shrink(img, s, is_overlay(p))).save(os.path.join(d, folder, name))
        if i % 20 == 0:
            print(f"{i}/{len(paths)}", p, flush=True)
    print("done", len(paths), "sprites x", len(SIZES))


if __name__ == "__main__":
    main()
