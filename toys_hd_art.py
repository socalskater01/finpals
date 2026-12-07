"""Olive's rare / ultra / mythic TOYS (toys_art.py) drawn natively at 4x (128 PPU).

    python toys_hd_art.py          (then FINPALS > HD > Apply HD Import Settings)

toys_art.py draws with a handful of primitives (put / disc / line / ring / shade_disc / sand_mound
/ rows / outline). Here those run on a FINE canvas instead: the toys keep exactly their designs,
canvases (in art px), pivots and the aim points ToyPrefabBuilder uses, but

  put()        becomes a round dab centred on the true (unrounded) position - lines, rings, arcs
               and spirals come out as smooth strokes instead of stair-steps
  disc()       is evaluated per fine pixel (smooth ovals); shade_disc() gets dithered bands
  outline()    is a 2 px line (1 px on the tiny fx sprites)
  rows()       pixel patterns (crown, stars, note) are kept crisp, just 4x

Direct per-pixel touches in toys_art (pattern recolours like the disco tiles) still work: a
FineIm answers im[y, x] at art-pixel centres and writes whole 4x4 cells.
"""
import math

import numpy as np
from PIL import Image

import care_art as cr
import hd_pipeline
import toys_art as T
from care_hd_art import shop_pic as shop_pic_hd
from fish_kit import outline_of

S = 4
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0
DAB = 0.62                                     # put() dab radius (art px): just over half a pixel


class FineIm:
    def __init__(self, w, h, data=None):
        self.f = np.zeros((h * S, w * S, 4), np.uint8) if data is None else data
        iy, ix = np.mgrid[0:h * S, 0:w * S]
        self.X, self.Y = (ix + 0.5) / S, (iy + 0.5) / S
        self.D = BAYER[iy % 4, ix % 4]

    @property
    def shape(self):
        return (self.f.shape[0] // S, self.f.shape[1] // S, 4)

    def _cell(self, y, x):
        return slice(y * S, (y + 1) * S), slice(x * S, (x + 1) * S)

    def __getitem__(self, key):
        y, x = key[0], key[1]
        v = self.f[y * S + S // 2, x * S + S // 2]
        return v[key[2]] if len(key) > 2 else v

    def __setitem__(self, key, val):
        ys, xs = self._cell(key[0], key[1])
        self.f[ys, xs] = val if len(val) == 4 else tuple(val) + (255,)

    def mask(self, m, c):
        c = c if len(c) == 4 else tuple(c) + (255,)
        self.f[m] = c


def canvas(w, h):
    return FineIm(w, h)


def put(im, x, y, c):
    if not isinstance(im, FineIm): return cr.put(im, x, y, c)
    cx, cy = x + 0.5, y + 0.5
    x0, x1 = max(0, int((cx - 1) * S)), min(im.f.shape[1], int((cx + 1) * S) + 1)
    y0, y1 = max(0, int((cy - 1) * S)), min(im.f.shape[0], int((cy + 1) * S) + 1)
    if x0 >= x1 or y0 >= y1: return
    sub = (im.X[y0:y1, x0:x1] - cx) ** 2 + (im.Y[y0:y1, x0:x1] - cy) ** 2 <= DAB * DAB
    col = c if len(c) == 4 else tuple(c) + (255,)
    im.f[y0:y1, x0:x1][sub] = col


def disc(im, cx, cy, rx, ry, c, only_empty=False):
    m = ((im.X - cx) / rx) ** 2 + ((im.Y - cy) / ry) ** 2 <= 1.0
    if only_empty: m &= im.f[..., 3] == 0
    im.mask(m, c)


def shade_disc(im, cx, cy, r, base, hi, lo):
    dx, dy = im.X - cx, im.Y - cy
    m = dx * dx + dy * dy <= r * r
    l = (-dx - dy) / (r * 1.4) + (im.D - 0.5) * 0.2
    for cond, col in ((l > 0.35, hi), (l < -0.35, lo), ((l <= 0.35) & (l >= -0.35), base)):
        im.mask(m & cond, col)


def outline(im, col):
    if not isinstance(im, FineIm): return cr.outline(im, col)
    a = im.f[..., 3] > 0
    n = 1 if min(im.shape[:2]) <= 9 else 2
    ol = outline_of(a, n)
    out = FineIm(im.shape[1], im.shape[0], im.f.copy())
    out.f[ol] = tuple(col) + (255,)
    return out


def rows(r, pal):
    a = cr.rows(r, pal)
    h, w = a.shape[:2]
    return FineIm(w, h, np.array(Image.fromarray(a).resize((w * S, h * S), Image.NEAREST)))


def stamp(im, spr, ox, oy):
    a = spr.f
    H, W = im.f.shape[:2]
    y0, x0 = oy * S, ox * S
    ys, xs = slice(max(0, y0), min(H, y0 + a.shape[0])), slice(max(0, x0), min(W, x0 + a.shape[1]))
    sub = a[ys.start - y0:ys.stop - y0, xs.start - x0:xs.stop - x0]
    m = sub[..., 3] > 0
    im.f[ys, xs][m] = sub[m]


def scale2(im):
    h, w = im.f.shape[:2]
    return FineIm(im.shape[1] * 2, im.shape[0] * 2, np.array(Image.fromarray(im.f).resize((w * 2, h * 2), Image.NEAREST)))


written = []


def save(im, path):
    Image.fromarray(im.f if isinstance(im, FineIm) else im).save(path); written.append(path)


def shop_pic(spr, edge):
    return shop_pic_hd(spr.f if isinstance(spr, FineIm) else spr, edge)


# swap the primitives inside toys_art for the fine versions
for name, fn in (("canvas", canvas), ("put", put), ("disc", disc), ("shade_disc", shade_disc), ("outline", outline),
                 ("rows", rows), ("_stamp", stamp), ("save", save), ("shop_pic", shop_pic)):
    setattr(T, name, fn)


class _CR:                                        # toys_art calls cr.scale2(pic)
    def __getattr__(self, k):
        return scale2 if k == "scale2" else getattr(cr, k)


T.cr = _CR()


def main():
    T.main()
    hd_pipeline.register_native(written)
    print("toys drawn at 4x:", len(written))


if __name__ == "__main__":
    main()
