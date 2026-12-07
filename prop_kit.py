"""Shared helpers for tank-prop pixel art (see props_art.py, ufo_art.py).

A prop is drawn flat as a MATERIAL-ID map (0 = empty), then rotated to each angle with 8x8
supersampled majority voting on the ids (parts stay crisp, overlay layers line up exactly with
the body at every angle) and given one clean 1px outline around the whole silhouette.
"""
import math

import numpy as np
from PIL import Image

EMPTY = 0
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0


DETAIL = 1      # HD: set to 4 before drawing -> grid() is 4x finer (same art-pixel units) and
                # render() draws a 2px outline; integer pixel tricks in a script need fine shapes


def grid(h, w):
    if DETAIL == 1:
        ys, xs = np.mgrid[0:h, 0:w]
        return xs, ys
    iy, ix = np.mgrid[0:h * DETAIL, 0:w * DETAIL]
    return (ix + 0.5) / DETAIL - 0.5, (iy + 0.5) / DETAIL - 0.5


def dot(xs, ys, x, y, r):
    """A round dot centred on art pixel (x, y) - at 1x exactly that pixel."""
    if DETAIL == 1:
        return (np.round(xs) == round(x)) & (np.round(ys) == round(y))
    return ((xs - x) ** 2 + (ys - y) ** 2) <= r * r


def ellipse(xs, ys, cx, cy, rx, ry):
    return ((xs + 0.5 - cx) / rx) ** 2 + ((ys + 0.5 - cy) / ry) ** 2 <= 1.0


def noise(xs, ys, seed=0.0):
    if np.asarray(xs).dtype.kind == "f" and DETAIL > 1:     # speckle on half-art-pixel cells (2px dots at 4x)
        xs, ys = np.floor(np.asarray(xs) * 2 + 1e-6) / 2, np.floor(np.asarray(ys) * 2 + 1e-6) / 2
    return (np.sin(xs * 12.9898 + ys * 78.233 + seed) * 43758.5453) % 1.0


def rotate_ids(ids, deg, OW, OH, scale=1.0, ss=8):
    """Rotate (and optionally scale) an id map about its centre onto an OW x OH canvas."""
    h, w = ids.shape
    t = math.radians(deg); c, s = math.cos(t), math.sin(t)
    oy, ox = np.mgrid[0:OH, 0:OW]
    sub = (np.arange(ss) + 0.5) / ss
    px = ox[..., None, None] + sub[None, None, None, :]
    py = oy[..., None, None] + sub[None, None, :, None]
    vx, vy = (px - OW / 2) / scale, -(py - OH / 2) / scale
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


def render(ids, pal, outline, overlay=None, dim=None, line=None):
    """-> (body RGBA, overlay RGBA). `overlay` ids get their own layer (lights, lava, crystals...);
    in the body they're drawn with `dim` colours (or their normal palette colour).
    line: outline thickness (HD art drawn at 4x detail uses 2, with rounded corners)."""
    if line is None: line = 2 if DETAIL > 1 else 1
    ids = tidy(ids.copy())
    a = ids != EMPTY
    if line > 1:
        from fish_kit import outline_of
        dil = a | outline_of(a, line)
    else:
        dil = a.copy()
        dil[1:, :] |= a[:-1, :]; dil[:-1, :] |= a[1:, :]; dil[:, 1:] |= a[:, :-1]; dil[:, :-1] |= a[:, 1:]
    body = np.zeros(ids.shape + (4,), np.uint8)
    for m, col in pal.items():
        body[ids == m, :3] = col
    for m, col in (dim or {}).items():
        body[ids == m, :3] = col
    body[a, 3] = 255
    body[dil & ~a, :3] = outline; body[dil & ~a, 3] = 255
    over = np.zeros_like(body)
    for m, col in (overlay or {}).items():
        over[ids == m, :3] = col; over[ids == m, 3] = 255
    return body, over


def canvas_for(h, w, maxdeg):
    t = math.radians(maxdeg)
    W = int(math.ceil(w * math.cos(t) + h * math.sin(t))) + 4
    H = int(math.ceil(w * math.sin(t) + h * math.cos(t))) + 4
    return W + (W % 2), H + (H % 2)


def compose(body, over):
    out = body.copy()
    m = over[..., 3] > 0
    out[m] = over[m]
    return out


def crop(img):
    ys, xs = np.where(img[..., 3] > 0)
    return img[ys.min():ys.max() + 1, xs.min():xs.max() + 1]


def trim_ids(ids):
    ys, xs = np.where(ids != EMPTY)
    return ids[ys.min():ys.max() + 1, xs.min():xs.max() + 1]


def glow(w, h, color, strength=(0, 40, 80, 130), falloff=0.46):
    """Soft pixel glow: dithered bands, drawn additively."""
    gy, gx = np.mgrid[0:h, 0:w]
    r = np.hypot((gx + 0.5 - w / 2) / (w * falloff), (gy + 0.5 - h * 0.5) / (h * falloff))
    level = np.clip(1 - r, 0, 1) * 3
    step = np.floor(level).astype(int) + ((level % 1) > BAYER[gy % 4, gx % 4])
    out = np.zeros((h, w, 4), np.uint8)
    out[..., :3] = color
    out[..., 3] = np.array(strength)[np.clip(step, 0, 3)]
    return out


def save(img, path):
    Image.fromarray(img.astype(np.uint8)).save(path)


def hd_light(img, mask, strength=0.22, sigma=6.0, cell=2, light=(-0.55, -0.83)):
    """HD volume for a part drawn in flat bands: a rounded-form light from the upper left (edges
    facing the light brighten, edges facing away darken, the middle stays as painted), stepped
    and Bayer-dithered in `cell`-px cells so it stays pixel art. img is RGBA (modified copy)."""
    from hd_kit import blur
    if not mask.any(): return img
    b = blur(mask.astype(float), sigma)
    gy, gx = np.gradient(b)
    g = np.hypot(gx, gy) + 1e-6
    nx, ny = -gx / g, -gy / g                                   # outward surface normal
    lit = nx * light[0] + ny * light[1]
    edge = np.clip((1.0 - b) * 2.2, 0, 1)                       # 0 deep inside -> 1 at the rim
    m = 1.0 + strength * np.clip(lit * 1.4, -1, 1) * edge
    h, w = mask.shape
    th = BAYER[(np.arange(h)[:, None] // cell) % 4, (np.arange(w)[None, :] // cell) % 4]
    step = 0.07
    mq = np.floor((m - 1.0) / step + th) * step + 1.0
    out = img.copy()
    sel = mask & (img[..., 3] > 0)
    out[sel, :3] = np.clip(np.round(img[sel, :3] * mq[sel][:, None]), 0, 255)
    return out
