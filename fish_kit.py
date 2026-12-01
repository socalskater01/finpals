"""Shared pixel-art pipeline for fish species (see fish_species_art.py).

A species is drawn as PARTS (body, tail, upper fins, lower fins, pectoral) on a small art box.
From that the kit makes every sprite SwimAnimation needs, all with one clean 1px outline:
  swim_0..7                8-frame swim cycle: body still, tail bends, fins lean/ripple
  tilt_{u10,u20,d10,d20}_k tilted copies (nibbling food): fill rotated with 8x8 supersampled
                           majority colour, the eye re-stamped crisp
  Depth85/*, Depth70/*     smaller copies for swimming further back (same canvas, same centre)
Canvases are odd-sized so a centre pivot sits on the pixel grid and every set lines up.
"""
import math
import os

import numpy as np
from PIL import Image

PUPIL = np.array([22, 12, 10])
SS = 8
TILTS = {"u10": 10, "u20": 20, "d10": -10, "d20": -20}


# ------------------------------------------------------------------ drawing helpers
def grid(h, w):
    ys, xs = np.mgrid[0:h, 0:w]
    return xs, ys


def ellipse(xs, ys, cx, cy, rx, ry):
    return ((xs + 0.5 - cx) / rx) ** 2 + ((ys + 0.5 - cy) / ry) ** 2 <= 1.0


def poly(xs, ys, pts):
    """Filled polygon (even-odd rule), pixel centres."""
    px, py = xs + 0.5, ys + 0.5
    inside = np.zeros(xs.shape, bool)
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]; x2, y2 = pts[(i + 1) % n]
        cond = ((y1 > py) != (y2 > py))
        xint = (x2 - x1) * (py - y1) / ((y2 - y1) + 1e-9) + x1
        inside ^= cond & (px < xint)
    return inside


def line(xs, ys, x0, y0, x1, y1, width=1.0):
    """Thick line segment mask."""
    px, py = xs + 0.5, ys + 0.5
    dx, dy = x1 - x0, y1 - y0
    L2 = dx * dx + dy * dy + 1e-9
    t = np.clip(((px - x0) * dx + (py - y0) * dy) / L2, 0, 1)
    d = np.hypot(px - (x0 + t * dx), py - (y0 + t * dy))
    return d <= width / 2 + 0.2


def noise(xs, ys, seed=0.0):
    return (np.sin(xs * 12.9898 + ys * 78.233 + seed) * 43758.5453) % 1.0


class Part:
    """A coloured layer: rgb (H,W,3) + mask (H,W)."""
    def __init__(self, h, w):
        self.rgb = np.zeros((h, w, 3), int)
        self.m = np.zeros((h, w), bool)

    def paint(self, mask, col):
        col = np.array(col)
        if col.ndim == 1:
            self.rgb[mask] = col
        else:
            self.rgb[mask] = col[mask]
        self.m |= mask
        return self


# ------------------------------------------------------------------ pixel ops
def outline_of(a):
    dil = a.copy()
    dil[1:, :] |= a[:-1, :]; dil[:-1, :] |= a[1:, :]; dil[:, 1:] |= a[:, :-1]; dil[:, :-1] |= a[:, 1:]
    return dil & ~a


def tidy(rgb, a):
    """Drop isolated pixels and 1px nubs on flat edges, fill single-pixel pinholes."""
    H, W = a.shape
    for _ in range(2):
        n4 = np.zeros_like(a, int)
        n4[1:, :] += a[:-1, :]; n4[:-1, :] += a[1:, :]; n4[:, 1:] += a[:, :-1]; n4[:, :-1] += a[:, 1:]
        a = a & (n4 > 0)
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
            if nb:                                       # (its neighbours may have just been shaved off)
                rgb[y, x] = nb[0]; a[y, x] = True
    return rgb, a


def finish(rgb, a, outline_col):
    ol = outline_of(a)
    out = np.zeros(a.shape + (4,), np.uint8)
    out[a, :3] = rgb[a]
    out[ol, :3] = outline_col
    out[..., 3] = np.where(a | ol, 255, 0)
    return out


def strip(img, outline_col):
    rgb = img[..., :3].astype(int).copy()
    a = img[..., 3] > 0
    a &= ~(np.abs(rgb - np.array(outline_col)).sum(-1) == 0)
    return rgb, a


def resample(rgb, a, OW, OH, deg=0.0, scale=1.0):
    """Rotate/scale the fill about the source centre onto an OW x OH canvas (same centre),
    8x8 supersampled, majority colour (no blending)."""
    h, w = a.shape
    t = math.radians(deg); c, s = math.cos(t), math.sin(t)
    oy, ox = np.mgrid[0:OH, 0:OW]
    sub = (np.arange(SS) + 0.5) / SS
    px = ox[..., None, None] + sub[None, None, None, :]
    py = oy[..., None, None] + sub[None, None, :, None]
    vx, vy = (px - OW / 2) / scale, -(py - OH / 2) / scale
    sx, sy = c * vx + s * vy, -s * vx + c * vy
    ix = np.floor(sx + w / 2).astype(int); iy = np.floor(-sy + h / 2).astype(int)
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
        out_rgb[y, x] = keys[counts.argmax()]
    return out_rgb, out_a


def odd(n):
    return n if n % 2 == 1 else n + 1


# ------------------------------------------------------------------ the species pipeline
class Species:
    """Subclass and fill in draw(). Coordinates: art box (W x H), x right, y down, facing right."""
    name = "fish"
    W, H = 36, 24
    PAD = 3
    outline = (40, 24, 20)
    eye = (28, 9)                   # top-left of the 2x2 pupil (art coords)
    eye_ring = (250, 240, 220)
    tail_joint = 8                  # tail = columns left of this
    tail_amp, fin_amp, low_amp = 1.6, 1.2, 1.2
    flow = 0.0                      # >0: fins ripple along their length (long flowing fins)
    pect_flap = 1                   # pectoral fin flap (pixels)

    def __init__(self):
        self.xs, self.ys = grid(self.H, self.W)
        self.body, self.tail, self.upper, self.lower, self.pect = (Part(self.H, self.W) for _ in range(5))
        self.draw()

    def draw(self):
        raise NotImplementedError

    # ---- frames
    def canvas(self):
        return odd(self.W + 2 * self.PAD), odd(self.H + 2 * self.PAD)

    def frame(self, k, n=8):
        CW, CH = self.canvas()
        P = self.PAD
        p = 2 * math.pi * k / n
        tt = self.tail_amp * math.sin(p)
        ft = self.fin_amp * math.sin(p - 1.0)
        lt = self.low_amp * math.sin(p - 2.0)
        flap = int(round(self.pect_flap * math.sin(2 * p)))
        rgb = np.zeros((CH, CW, 3), int)
        a = np.zeros((CH, CW), bool)
        J = self.tail_joint
        tl = max(J, 1)
        up_base = self.upper_base()
        lo_base = self.lower_base()

        def put(part, fdx, fdy, under):
            for y, x in zip(*np.where(part.m)):
                nx, ny = x + fdx(x, y) + P, y + fdy(x, y) + P
                if not (0 <= nx < CW and 0 <= ny < CH):
                    continue
                if under and a[ny, nx]:
                    continue
                rgb[ny, nx] = part.rgb[y, x]
                a[ny, nx] = True

        fl = self.flow
        put(self.body, lambda x, y: 0, lambda x, y: 0, False)
        put(self.tail, lambda x, y: 0,
            lambda x, y: -int(round(tt * ((J - x) / tl) ** 1.15 + fl * math.sin(p * 1.0 - (J - x) * 0.35) * (J - x) / tl)), True)
        put(self.upper, lambda x, y: -int(round(ft * max(up_base - y, 0) / max(up_base, 1) + fl * math.sin(p - x * 0.3) * max(up_base - y, 0) / max(up_base, 1))),
            lambda x, y: 0, True)
        put(self.lower, lambda x, y: -int(round(lt * max(y - lo_base, 0) / max(self.H - 1 - lo_base, 1) + fl * math.sin(p - x * 0.3 - 1) * max(y - lo_base, 0) / max(self.H - 1 - lo_base, 1))),
            lambda x, y: 0, True)
        put(self.pect, lambda x, y: 0, lambda x, y: flap if y > self.pect_pivot() else 0, False)
        self.stamp_eye(rgb, a, P, P)
        rgb, a = tidy(rgb, a)
        self.stamp_eye(rgb, a, P, P)
        return finish(rgb, a, self.outline)

    def upper_base(self):
        ys = np.where(self.body.m.any(1))[0]
        return int(ys.min()) + 1

    def lower_base(self):
        ys = np.where(self.body.m.any(1))[0]
        return int(ys.max()) - 1

    def pect_pivot(self):
        ys = np.where(self.pect.m.any(1))[0]
        return int(ys.min()) if len(ys) else 0

    def eye_pixels(self):
        ex, ey = self.eye
        pupil = [(ex, ey), (ex + 1, ey), (ex, ey + 1), (ex + 1, ey + 1)]
        ring = [(ex, ey - 1), (ex + 1, ey - 1), (ex, ey + 2), (ex + 1, ey + 2),
                (ex - 1, ey), (ex - 1, ey + 1), (ex + 2, ey), (ex + 2, ey + 1)]
        return pupil, ring

    def stamp_eye(self, rgb, a, ox, oy):
        pupil, ring = self.eye_pixels()
        for (x, y) in ring:
            if a[y + oy, x + ox]: rgb[y + oy, x + ox] = self.eye_ring
        for (x, y) in pupil:
            rgb[y + oy, x + ox] = PUPIL; a[y + oy, x + ox] = True

    # ---- all the sets
    def export(self, out_dir):
        os.makedirs(out_dir, exist_ok=True)
        CW, CH = self.canvas()
        t = math.radians(20)
        TW = odd(int(math.ceil(CW * math.cos(t) + CH * math.sin(t))) + 2)
        TH = odd(int(math.ceil(CW * math.sin(t) + CH * math.cos(t))) + 2)
        frames = {}
        for k in range(8):
            frames[f"swim_{k}"] = self.frame(k)
        # tilts: rotate the eyeless fill, then stamp the eye back unrotated at its rotated spot
        pupil, ring = self.eye_pixels()
        ecx, ecy = self.eye[0] + 1 + self.PAD, self.eye[1] + 1 + self.PAD      # pupil centre (pixel corners)
        for k in range(8):
            rgb, a = strip(frames[f"swim_{k}"], self.outline)
            head = rgb[ecy, ecx - 3].copy() if a[ecy, ecx - 3] else rgb[ecy + 3, ecx].copy()
            for (x, y) in pupil + ring:
                if a[y + self.PAD, x + self.PAD]: rgb[y + self.PAD, x + self.PAD] = head
            for name, deg in TILTS.items():
                r_rgb, r_a = resample(rgb, a, TW, TH, deg)
                r_rgb, r_a = tidy(r_rgb, r_a)
                tr = math.radians(deg)
                ex, ey = ecx - CW / 2, -(ecy - CH / 2)
                rx, ry = math.cos(tr) * ex - math.sin(tr) * ey, math.sin(tr) * ex + math.cos(tr) * ey
                dx, dy = round(rx + TW / 2 - ecx), round(-ry + TH / 2 - ecy)
                for (x, y) in ring:
                    X, Y = x + self.PAD + dx, y + self.PAD + dy
                    if 0 <= X < TW and 0 <= Y < TH and r_a[Y, X]: r_rgb[Y, X] = self.eye_ring
                for (x, y) in pupil:
                    X, Y = x + self.PAD + dx, y + self.PAD + dy
                    if 0 <= X < TW and 0 <= Y < TH: r_rgb[Y, X] = PUPIL; r_a[Y, X] = True
                frames[f"tilt_{name}_{k}"] = finish(r_rgb, r_a, self.outline)
        for n, img in frames.items():
            Image.fromarray(img).save(os.path.join(out_dir, n + ".png"))
        # far-back sizes
        for folder, s in (("Depth85", 0.85), ("Depth70", 0.70)):
            d = os.path.join(out_dir, folder)
            os.makedirs(d, exist_ok=True)
            for n, img in frames.items():
                Image.fromarray(shrink(img, s, self.outline)).save(os.path.join(d, n + ".png"))
        return frames


def shrink(img, s, outline_col):
    rgb, a = strip(img, outline_col)
    h, w = a.shape
    pupil = a & (np.abs(rgb - PUPIL).sum(-1) < 12)
    py, px = np.where(pupil)
    r_rgb, r_a = resample(rgb, a, w, h, 0.0, s)
    r_rgb, r_a = tidy(r_rgb, r_a)
    stray = r_a & (np.abs(r_rgb - PUPIL).sum(-1) < 12)
    if stray.any():
        rest = r_rgb[r_a & ~stray]
        keys, counts = np.unique(rest, axis=0, return_counts=True)
        r_rgb[stray] = keys[counts.argmax()]
    if len(px):
        ex, ey = w / 2 + (px.mean() + 0.5 - w / 2) * s, h / 2 + (py.mean() + 0.5 - h / 2) * s
        size = 2 if s >= 0.8 else 1
        x0, y0 = int(round(ex - size / 2)), int(round(ey - size / 2))
        for yy in range(y0, y0 + size):
            for xx in range(x0, x0 + size):
                if 0 <= xx < w and 0 <= yy < h and r_a[yy, xx]:
                    r_rgb[yy, xx] = PUPIL
    return finish(r_rgb, r_a, outline_col)


def icon(img, outline_col, W=26, H=18):
    """Small shop icon from a swim frame."""
    rgb, a = strip(img, outline_col)
    ys, xs = np.where(a)
    rgb, a = rgb[ys.min():ys.max() + 1, xs.min():xs.max() + 1], a[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    s = min(1.0, (W - 2) / a.shape[1], (H - 2) / a.shape[0])     # never enlarge (stays pixel-exact)
    r_rgb, r_a = resample(rgb, a, W, H, 0.0, s)
    r_rgb, r_a = tidy(r_rgb, r_a)
    return finish(r_rgb, r_a, outline_col)


def crop(img):
    ys, xs = np.where(img[..., 3] > 0)
    return img[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
