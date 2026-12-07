"""Pre-drawn turnaround frames for every fish species: a head-first bend.

    python fish_turn_frames.py            (after the swim / depth frames exist)

When a fish changes direction, SwimAnimation plays these instead of flipping instantly.
It reads as a 3D YAW, not a paper flip: the head swings toward the viewer (perspective: head end
grows, tail end shrinks), the flank's light rolls off toward the tail, the face catches light,
and nearly head-on the FAR EYE peeks over the snout. A real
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
STEPS = [0.25, 0.5, 0.75, 1.0]   # turn progress of each frame (4 each way: a smooth 0.4 s turn)
LEAD, LAG = 1.4, 0.6             # how far ahead the leading half is / behind the trailing half
SS = 8
SIZES = [""]                     # HD: far-back sizes are scaled at runtime

# ---- 3D cues (the fish yaws toward the viewer: head comes forward, tail goes back) ----
MAX_YAW = 80.0                   # degrees at the tightest frame
PERSP = 0.16                     # perspective: the near (head) end grows, the far (tail) end shrinks
SHADE_FAR = 0.30                 # the flank rolling away from the light darkens toward the tail
SHADE_NEAR = 0.10                # the face turning to the viewer catches the light
SHADE_STEP = 0.06                # shading is stepped + ordered-dithered (stays pixel art)
FAR_EYE_FROM = 0.5               # from this turn progress the far eye peeks over the snout
PUPIL = np.array((22, 12, 10))
CATCH = (255, 252, 240)                                     # fish_kit's catch-light key
KEYS = [(255, 216, 160), (255, 244, 128), (255, 252, 240)]    # glint / sun / catch-light: never shaded
BAYER4 = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0


def edge_ring(a):
    pad = np.pad(a, 1, constant_values=False)
    out4 = ~pad[:-2, 1:-1] | ~pad[2:, 1:-1] | ~pad[1:-1, :-2] | ~pad[1:-1, 2:]
    return a & out4


def warp(src, a, s_head, s_tail, persp=0.0, cy=None):
    """Squeeze the head side (x > centre) by s_head and the tail side by s_tail; with persp, each
    column is also scaled vertically about cy (bigger toward the head = nearer the viewer).
    Returns, per output pixel, the flat index of the source pixel it shows (-1 = empty)."""
    h, w = a.shape
    cx = w / 2
    cy = h / 2 if cy is None else cy
    oy, ox = np.mgrid[0:h, 0:w]
    # SS x SSY sub-samples per output pixel (majority vote): with perspective the vertical scale
    # changes column to column, and sampling rows too keeps curved edges curved (no stair steps)
    SSY = 4 if persp else 1
    sx = np.tile((np.arange(SS) + 0.5) / SS, SSY)
    syo = np.repeat((np.arange(SSY) + 0.5) / SSY, SS)
    px = ox[..., None] + sx[None, None, :]
    dx = px - cx
    ix = np.floor(cx + dx / np.where(dx > 0, s_head, s_tail)).astype(int)
    sy = 1.0 + persp * np.clip(dx / (w / 2), -1, 1)                       # per sample column
    iy = np.floor(cy + (oy[..., None] + syo[None, None, :] - cy) / sy).astype(int)
    inside = (ix >= 0) & (ix < w) & (iy >= 0) & (iy < h)
    ixc, iyc = np.clip(ix, 0, w - 1), np.clip(iy, 0, h - 1)
    hit = inside & a[iyc, ixc]
    out = np.full((h, w), -1, int)
    flat = iyc * w + ixc
    for y, x in zip(*np.where(hit.mean(-1) >= 0.5)):
        cand = flat[y, x][hit[y, x]]
        vals, counts = np.unique(cand, return_counts=True)
        out[y, x] = vals[counts.argmax()]
    return out


def clear_old(d):
    # PNGs only: the same names are written again right after, and keeping the .meta keeps each
    # frame's GUID, so prefabs that reference the turn frames stay linked
    for f in glob.glob(os.path.join(d, "turn_*.png")):
        os.remove(f)


def save(rgb, a, outline, shape, path, line=1, alpha=None):
    rgb, a2 = tidy(rgb, a)
    from fish_kit import outline_of
    ol = outline_of(a2, line)
    out = np.zeros(shape, np.uint8)
    out[a2, :3] = rgb[a2]
    out[ol, :3] = outline
    out[..., 3] = np.where(a2 | ol, 255, 0)
    if alpha is not None:                                   # keep see-through fins see-through
        keep = a2 & a & ~ol
        out[keep, 3] = alpha[keep]
    Image.fromarray(out).save(path)


def find_eye(rgb, fill, w):
    """(pupil mask, eye patch mask, centre y, centre x, radius) of the eye on the head side.
    Anchored on fish_kit's exact catch-light key: dark pupil-coloured pixels elsewhere (a
    clownfish's black stripe borders) are never mistaken for the eye."""
    h = fill.shape[0]
    head = np.arange(w)[None, :] > w * 0.45
    catch = fill & head & (np.abs(rgb - np.array(CATCH)).sum(-1) == 0)
    dark = fill & (np.abs(rgb - PUPIL).sum(-1) < 32)
    if not catch.any(): return None
    # grow the pupil from the catch-light through pupil-coloured pixels (4-neighbour flood)
    seed = catch.copy()
    pupil = np.zeros_like(fill)
    for _ in range(64):
        pad = np.pad(seed | pupil, 1)
        near = pad[:-2, 1:-1] | pad[2:, 1:-1] | pad[1:-1, :-2] | pad[1:-1, 2:]
        grow = near & dark & ~pupil
        if not grow.any(): break
        pupil |= grow
    if pupil.sum() < 2: return None
    yy, xx = np.where(pupil | catch)
    ey, ex = yy.mean(), xx.mean()
    rp = max(1.0, np.sqrt((pupil | catch).sum() / np.pi))
    d = np.hypot(np.arange(h)[:, None] - ey, np.arange(w)[None, :] - ex)
    if d[pupil].max() > rp * 2.2: return None                 # leaked into something that isn't an eye
    ann = fill & ~pupil & ~catch & (d > rp) & (d < rp * 1.9 + 1)
    ring_cols = rgb[ann]
    if len(ring_cols) == 0: return None
    keys, counts = np.unique(ring_cols, axis=0, return_counts=True)
    ring = keys[counts.argmax()]
    patch = fill & (d < rp * 2.6 + 1) & (pupil | catch | (np.abs(rgb - ring).sum(-1) == 0))
    return pupil, patch, ey, ex, rp


def shade(rgb, out_a, protect, s, line):
    """3D light roll across the turned body: darker toward the far (tail) end, a little brighter
    on the near (head) end. Stepped and Bayer-dithered in line-sized cells so it stays pixel art."""
    if not out_a.any(): return rgb
    cols = np.where(out_a.any(0))[0]
    x0, x1 = cols.min(), cols.max()
    h, w = out_a.shape
    uu = np.clip((np.arange(w) - x0) / max(1, x1 - x0), 0, 1)[None, :].repeat(h, 0)
    b = 1.0 - SHADE_FAR * s * (1 - uu) ** 1.3 + SHADE_NEAR * s * np.clip((uu - 0.6) / 0.4, 0, 1)
    c = max(1, line)
    th = BAYER4[(np.arange(h)[:, None] // c) % 4, (np.arange(w)[None, :] // c) % 4]
    bq = np.floor((b - 1.0) / SHADE_STEP + th) * SHADE_STEP + 1.0
    m = out_a & ~protect
    for k in KEYS:
        m &= ~(np.abs(rgb - np.array(k)).sum(-1) == 0)
    out = rgb.copy()
    out[m] = np.clip(np.round(rgb[m] * bq[m][:, None]), 0, 255).astype(int)
    return out


def make(path, out_dir, line=1):
    """line: outline thickness of the source (1 = 32 PPU art, 2 = HD 128 PPU art)."""
    src = np.array(Image.open(path).convert("RGBA")).astype(int)
    h, w = src.shape[:2]
    a = src[..., 3] > 0
    rgb = src[..., :3].copy()
    alpha = src[..., 3]
    ring = edge_ring(a)
    keys, counts = np.unique(rgb[ring], axis=0, return_counts=True)
    outline = keys[counts.argmax()]
    band = ring.copy()
    for _ in range(line - 1):                                     # the HD outline is `line` px deep
        band |= edge_ring(a & ~band)
    fill = a & ~(band & (np.abs(rgb - outline).sum(-1) == 0))   # strip the outline (only outline-coloured edge px)
    eye = find_eye(rgb, fill, w)
    eye_patch = eye[1] if eye else np.zeros_like(fill)
    cy = np.where(fill.any(1))[0].mean() if fill.any() else h / 2
    flat_rgb, flat_a, flat_eye = rgb.reshape(-1, 3), alpha.reshape(-1), eye_patch.reshape(-1)
    for i, t in enumerate(STEPS):
        s = np.sin(np.radians(MAX_YAW * t))
        for name, (sh, st) in (("turn_in", (width(t * LEAD), width(t * LAG))), ("turn_out", (width(t * LAG), width(t * LEAD)))):
            idx = warp(rgb, fill, sh, st, PERSP * s, cy)
            oa = idx >= 0
            safe = np.where(oa, idx, 0)
            o_rgb = np.where(oa[..., None], flat_rgb[safe], 0)
            o_alpha = np.where(oa, flat_a[safe], 0)
            o_eye = oa & flat_eye[safe]
            o_rgb = shade(o_rgb, oa, o_eye, s, line)
            if eye and t >= FAR_EYE_FROM:
                o_rgb, oa, o_alpha = far_eye(o_rgb, oa, o_alpha, o_eye, rgb, eye, t, line)
            save(o_rgb, oa, outline, src.shape, os.path.join(out_dir, f"{name}_{i}.png"), line, o_alpha)


def far_eye(o_rgb, oa, o_alpha, o_eye, rgb, eye, t, line):
    """Nearly head-on, the eye on the far side of the head peeks over the snout: a foreshortened
    copy of the eye, set toward the snout and drawn BEHIND the near eye (which always wins).
    It may bulge a little past the head's outline, like a real goldfish seen three-quarter on."""
    pupil, patch, ey, ex, rp = eye
    if not o_eye.any(): return o_rgb, oa, o_alpha
    yy, xx = np.where(o_eye)
    ny, nx = yy.mean(), xx.mean()                                 # near eye in the turned frame
    row = int(round(ny))
    edge = np.where(oa[row])[0].max() if oa[row].any() else nx
    R = rp * 2.0
    k = (t - FAR_EYE_FROM) / (1 - FAR_EYE_FROM)                   # 0 -> 1 as it comes round
    fx = min(nx + R * (0.9 + 1.0 * k), edge - R * (0.55 - 0.25 * k))
    py, px = np.where(patch)
    out_rgb, out_a, out_al = o_rgb.copy(), oa.copy(), o_alpha.copy()
    h, w = oa.shape
    squash = 0.55 + 0.15 * k
    for y, x in zip(py, px):
        ty = int(round(ny + (y - ey)))
        tx = int(round(fx + (x - ex) * squash))
        if 0 <= ty < h and 0 <= tx < w and not o_eye[ty, tx]:
            col = rgb[y, x]
            if np.abs(col - PUPIL).sum() >= 32 and tuple(col) != CATCH:
                col = np.round(col * 0.88).astype(int)           # far ring sits in a little shade
            out_rgb[ty, tx] = col; out_a[ty, tx] = True; out_al[ty, tx] = 255
    return out_rgb, out_a, out_al


def width(t):
    return 1.0 - (1.0 - MIN_W) * min(1.0, t)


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
