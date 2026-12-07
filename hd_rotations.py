"""Rotation-aware HD for props drawn at several tilt angles.

    python hd_rotations.py          (after hd_pipeline.py; then Unity: FINPALS > HD > Apply HD Import Settings)

The generic pipeline upscales every file on its own, so a prop's tilted frames were rotated at
1x FIRST (stair-stepped edges) and those steps were then smoothed into wobbly lumps. Here only the
UPRIGHT frame of each family is upscaled (hd_kit), and every other angle is that clean 4x image
rotated at 4x: straight, crisp edges at every tilt, and all angles match exactly.

  body frames   outline stripped -> rotated (coverage-tested edges, nearest colour) -> tidied ->
                fresh 2px outline in the prop's own outline colour
  fx / overlay  rotated the same way, no outline (glints, eyes, lava, crystals line up with the body)

Families are found from the 1x archive (ArtSource/px1x). New props using props_art.export /
castle_art / ufo_art naming are picked up automatically. The results are registered in the HD
manifest as "native" so the generic upscaler leaves them alone.
"""
import glob
import math
import os
import re

import numpy as np
from PIL import Image

import hd_kit
import hd_pipeline
from fish_kit import outline_of
from fish_tilt_frames import tidy

ROOT = hd_pipeline.ROOT
ARCH = hd_pipeline.ARCHIVE
SCALE = 4
SS = 6

PROP_ANGLES = list(range(-30, 31, 10))       # props_art.export / castle_art: a3 = upright
UFO_ANGLES = list(range(-60, 61, 10))        # ufo_art: r6 = upright

# (regex over the archive-relative path with an angle group, angle list)
FAMILIES = [
    (re.compile(r"^(?P<pre>.*_a)(?P<i>\d+)(?P<post>_s\d+\.png)$"), PROP_ANGLES),
    (re.compile(r"^(?P<pre>.*_(?:fx|back)_a)(?P<i>\d+)(?P<post>\.png)$"), PROP_ANGLES),
    (re.compile(r"^(?P<pre>.*/ufo(?:_lights)?_r)(?P<i>\d+)(?P<post>\.png)$"), UFO_ANGLES),
]


def load(p):
    return np.array(Image.open(p).convert("RGBA")).astype(int)


def rotation_index(h, w, deg, sign, ss=SS):
    """For a same-size canvas rotated by deg: (source flat index of the nearest sample or -1,
    coverage fraction of each output pixel in [0, 1] given a source alpha mask later)."""
    t = math.radians(deg) * sign
    c, s = math.cos(t), math.sin(t)
    oy, ox = np.mgrid[0:h, 0:w]
    sub = (np.arange(ss) + 0.5) / ss
    px = ox[..., None, None] + sub[None, None, None, :]
    py = oy[..., None, None] + sub[None, None, :, None]
    px, py = np.broadcast_arrays(px, py)
    vx, vy = px - w / 2, -(py - h / 2)
    ux, uy = c * vx + s * vy, -s * vx + c * vy
    ix = np.floor(ux + w / 2).astype(int).reshape(h, w, -1)
    iy = np.floor(-uy + h / 2).astype(int).reshape(h, w, -1)
    inside = (ix >= 0) & (ix < w) & (iy >= 0) & (iy < h)
    flat = np.where(inside, np.clip(iy, 0, h - 1) * w + np.clip(ix, 0, w - 1), -1)
    return flat


def rotate(img, deg, sign, strip_outline):
    """Rotate an RGBA image about its centre on the same canvas (see module doc)."""
    h, w = img.shape[:2]
    a = img[..., 3] > 0
    rgb = img[..., :3]
    outline = None
    fill = a
    if strip_outline and a.any():
        ring = a & ~(np.pad(a, 1)[2:, 1:-1] & np.pad(a, 1)[:-2, 1:-1] & np.pad(a, 1)[1:-1, 2:] & np.pad(a, 1)[1:-1, :-2])
        keys, counts = np.unique(rgb[ring], axis=0, return_counts=True)
        outline = keys[counts.argmax()]
        band = ring.copy()
        inner = a.copy()
        for _ in range(3):                                    # hd_kit outlines are 2-3 px deep
            inner &= ~band
            pad = np.pad(inner, 1)
            band = inner & ~(pad[2:, 1:-1] & pad[:-2, 1:-1] & pad[1:-1, 2:] & pad[1:-1, :-2]) & ~band
            if not (band & (np.abs(rgb - outline).sum(-1) == 0)).any(): break
            ring |= band & (np.abs(rgb - outline).sum(-1) == 0)
        fill = a & ~(ring & (np.abs(rgb - outline).sum(-1) == 0))
    flat = rotation_index(h, w, deg, sign)
    ff = fill.reshape(-1)
    hit = (flat >= 0) & ff[np.clip(flat, 0, None)]
    cov = hit.mean(-1) >= 0.5
    # colour: the covered sample nearest the pixel centre
    n = flat.shape[-1]
    order = np.argsort(np.abs(np.arange(n) - (n - 1) / 2))   # roughly centre-first
    pick = np.full((h, w), -1)
    for k in order[::-1]:
        pick = np.where(hit[..., k], flat[..., k], pick)
    out_a = cov & (pick >= 0)
    src = img.reshape(-1, 4)
    out = np.zeros_like(img)
    out[out_a] = src[pick[out_a]]
    if outline is not None:
        o_rgb, o_a = tidy(out[..., :3].copy(), out_a.copy())
        line = 3 if min(h, w) <= 20 * SCALE else 2
        ol = outline_of(o_a, line)
        res = np.zeros_like(img)
        res[o_a, :3] = o_rgb[o_a]
        res[o_a, 3] = np.where(out[..., 3][o_a] > 0, out[..., 3][o_a], 255)
        res[ol, :3] = outline
        res[ol, 3] = 255
        return res
    return out


def families():
    found = {}
    for p in glob.glob(os.path.join(ARCH, "**", "*.png"), recursive=True):
        rel = os.path.relpath(p, ARCH).replace("\\", "/")
        for rx, angles in FAMILIES:
            m = rx.match(rel)
            if m:
                key = (m["pre"], m["post"])
                found.setdefault(key, (angles, {}))[1][int(m["i"])] = rel
                break
    return {k: v for k, v in found.items() if len(v[1]) == len(v[0])}


def check_sign(fams):
    """Which rotation direction reproduces the original 1x tilted frames?"""
    for (pre, post), (angles, files) in fams.items():
        if "_fx_" in pre: continue
        zero = angles.index(0)
        base = load(os.path.join(ARCH, files[zero]))
        best = {}
        for sign in (1, -1):
            score = 0
            for i, ang in enumerate(angles):
                if ang == 0: continue
                ref = load(os.path.join(ARCH, files[i]))[..., 3] > 0
                rot = rotate(base, ang, sign, False)[..., 3] > 0
                score += (ref & rot).sum() / max(1, (ref | rot).sum())
            best[sign] = score / (len(angles) - 1)
        return max(best, key=best.get), best


def main():
    fams = families()
    sign, scores = check_sign(fams)
    print(f"{len(fams)} angle families; rotation sign {sign} (IoU vs originals {scores})")
    written = []
    for (pre, post), (angles, files) in sorted(fams.items()):
        zero = angles.index(0)
        src1 = load(os.path.join(ARCH, files[zero])).astype(np.uint8)
        hd0 = hd_kit.hd(src1).astype(int)
        is_body = not re.search(r"_(fx|lights)_", pre) and "ufo_lights" not in pre
        for i, ang in enumerate(angles):
            out = hd0 if ang == 0 else rotate(hd0, ang, sign, is_body)
            dst = os.path.join(ROOT, files[i])
            Image.fromarray(out.astype(np.uint8)).save(dst)
            written.append(files[i])
        print(" ", pre + "*" + post, "->", len(angles), "angles", "(body)" if is_body else "(overlay)")
    hd_pipeline.register_native(written)
    print(len(written), "frames written + registered")


if __name__ == "__main__":
    main()
