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
DETAIL = 4          # HD: species are painted on a DETAIL x finer grid (32 PPU art box -> 128 PPU sprites)
LINE_HD = 2         # outline thickness (px) for HD sprites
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
    # HD grids pass fractional art coords: speckle is quantised to half an art pixel (2px dots at
    # 4x) so a spot is still a spot, not single-pixel static
    if np.asarray(xs).dtype.kind == "f":
        xs, ys = np.floor(np.asarray(xs) * 2 + 1e-6) / 2, np.floor(np.asarray(ys) * 2 + 1e-6) / 2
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
def outline_of(a, n=1):
    dil = a.copy()
    for i in range(n):
        d = dil.copy()
        d[1:, :] |= dil[:-1, :]; d[:-1, :] |= dil[1:, :]; d[:, 1:] |= dil[:, :-1]; d[:, :-1] |= dil[:, 1:]
        if i == n - 1 and n > 1:                     # round the outer corners of a thick line
            d2 = dil.copy()
            d2[1:, 1:] |= dil[:-1, :-1]; d2[:-1, :-1] |= dil[1:, 1:]; d2[1:, :-1] |= dil[:-1, 1:]; d2[:-1, 1:] |= dil[1:, :-1]
            d = d & (d2 | dil)
        dil = d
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


def finish(rgb, a, outline_col, line=1):
    ol = outline_of(a, line)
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


def erode(m, n=1):
    for _ in range(n):
        e = m.copy()
        e[1:-1, 1:-1] = m[1:-1, 1:-1] & m[:-2, 1:-1] & m[2:, 1:-1] & m[1:-1, :-2] & m[1:-1, 2:]
        e[0, :] = e[-1, :] = False; e[:, 0] = e[:, -1] = False
        m = e
    return m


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
    """Subclass and fill in draw(). Coordinates: art box (W x H), x right, y down, facing right.

    HD: the art box is sampled on a DETAIL x finer grid. self.xs / self.ys hold ART coordinates
    (floats at HD, so every ellipse/poly/line in draw() is simply evaluated more finely), and all
    motion (tail swing, fin lean, flap) is worked out in art units and placed on the fine grid, so
    animation moves in 1/DETAIL art-pixel steps. Legacy detail=1 reproduces the old 32 PPU art.
    """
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
    detail = None                   # grid factor; None = module DETAIL
    pupil_r = 1.05                  # HD pupil radius / ring width (art px)
    ring_w = 0.8

    def __init__(self):
        self.S = S = int(self.detail if self.detail is not None else DETAIL)
        iy, ix = np.mgrid[0:self.H * S, 0:self.W * S]
        self.ix, self.iy = ix, iy                    # integer pixel indices (for dithers / checkers)
        if S == 1:
            self.xs, self.ys = ix, iy
        else:
            self.xs, self.ys = (ix + 0.5) / S - 0.5, (iy + 0.5) / S - 0.5
        self.body, self.tail, self.upper, self.lower, self.pect = (Part(self.H * S, self.W * S) for _ in range(5))
        self.draw()

    @property
    def line(self):
        return 1 if self.S == 1 else LINE_HD

    def draw(self):
        raise NotImplementedError

    # ---- frames
    def canvas(self):
        S = self.S
        return odd(self.W * S + 2 * self.PAD * S), odd(self.H * S + 2 * self.PAD * S)

    def frame(self, k, n=8):
        CW, CH = self.canvas()
        S = self.S
        P = self.PAD * S
        p = 2 * math.pi * k / n
        tt = self.tail_amp * math.sin(p)
        ft = self.fin_amp * math.sin(p - 1.0)
        lt = self.low_amp * math.sin(p - 2.0)
        flap = self.pect_flap * math.sin(2 * p)
        rgb = np.zeros((CH, CW, 3), int)
        a = np.zeros((CH, CW), bool)
        kind = np.zeros((CH, CW), np.int8)          # 1 body, 2 fins (HD finishing)
        J = self.tail_joint
        tl = max(J, 1)
        up_base = self.upper_base()
        lo_base = self.lower_base()
        pivot = self.pect_pivot()
        xs, ys = self.xs, self.ys
        fl = self.flow

        def put(part, fdx, fdy, under, kid=2):
            yy, xx = np.where(part.m)
            if not len(yy): return
            X, Y = xs[yy, xx].astype(float), ys[yy, xx].astype(float)        # art coords
            nx = xx + np.round(fdx(X, Y) * S).astype(int) + P
            ny = yy + np.round(fdy(X, Y) * S).astype(int) + P
            ok = (nx >= 0) & (nx < CW) & (ny >= 0) & (ny < CH)
            nx, ny, col = nx[ok], ny[ok], part.rgb[yy[ok], xx[ok]]
            if under:
                free = ~a[ny, nx]
                nx, ny, col = nx[free], ny[free], col[free]
            rgb[ny, nx] = col
            a[ny, nx] = True
            kind[ny, nx] = kid

        def q(v):                                   # legacy art moved in whole pixels
            return np.round(v) if S == 1 else v

        Z = lambda X, Y: np.zeros_like(X)
        put(self.body, Z, Z, False, 1)
        put(self.tail, Z, lambda X, Y: -q(tt * np.clip((J - X) / tl, 0, None) ** 1.15
                                           + fl * np.sin(p * 1.0 - (J - X) * 0.35) * np.clip(J - X, 0, None) / tl), True)
        put(self.upper, lambda X, Y: -q(ft * np.maximum(up_base - Y, 0) / max(up_base, 1)
                                         + fl * np.sin(p - X * 0.3) * np.maximum(up_base - Y, 0) / max(up_base, 1)), Z, True)
        put(self.lower, lambda X, Y: -q(lt * np.maximum(Y - lo_base, 0) / max(self.H - 1 - lo_base, 1)
                                         + fl * np.sin(p - X * 0.3 - 1) * np.maximum(Y - lo_base, 0) / max(self.H - 1 - lo_base, 1)), Z, True)
        put(self.pect, Z, lambda X, Y: np.where(Y > pivot, q(flap), 0.0), False)
        if S > 1:
            rgb = self.hd_finish(rgb, a, kind)
        self.stamp_eye(rgb, a, P, P)
        rgb, a = tidy(rgb, a)
        self.stamp_eye(rgb, a, P, P)
        return finish(rgb, a, self.outline, self.line)

    # ---- HD finishing: the extra detail 4x buys (same look, more light and texture)
    volume = 1.0                    # body roundness shading strength (0 = keep the flat paint)
    scales = 0.55                   # scale-arc texture strength
    shine = 1.0                     # bright band along the upper flank
    fin_light = 1.0                 # lit fin edges (0 for species that key fin alpha off exact colours)

    def hd_finish(self, rgb, a, kind):
        S = self.S
        h, w = a.shape
        rgb = rgb.astype(float)
        bay = np.tile((np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) + 0.5) / 16, (h // 4 + 1, w // 4 + 1))[:h, :w]
        body = (kind == 1) & a
        f = np.ones((h, w))
        if body.any():
            # per column: where am I between the body's top and bottom edge (0 top .. 1 belly)
            Y = np.arange(h)[:, None].repeat(w, 1).astype(float)
            top = np.where(body, Y, np.inf).min(0); bot = np.where(body, Y, -np.inf).max(0)
            span = np.maximum(bot - top, 1)
            d = np.clip((Y - top) / span, 0, 1)
            cols = np.where(body.any(0))[0]
            x0, x1 = cols.min(), cols.max()
            u = np.clip((np.arange(w)[None, :] - x0) / max(1, x1 - x0), 0, 1).repeat(h, 0)
            vol = np.where(d < 0.08, 1.06, np.where(d < 0.42, 1.0 + 0.16 * self.shine * np.exp(-((d - 0.24) / 0.11) ** 2),
                           1.0 - 0.30 * np.clip((d - 0.42) / 0.58, 0, 1) ** 1.4))
            vol = 1 + (vol - 1) * self.volume
            vol -= np.clip(0.18 - u, 0, None) * 0.6 * self.volume            # tail end turns away
            # scale arcs: rows of little "u" arcs, offset every row (pitch ~1 art px)
            Yp, Xp = np.mgrid[0:h, 0:w]
            pit = max(3, S)
            row = Yp // pit
            sx = (Xp + (row % 2) * (pit // 2)) % pit
            sy = Yp % pit
            arc = (sy == pit - 1) & (sx > 0) & (sx < pit - 1) | ((sx == 0) & (sy >= pit // 2))
            sc = np.where(arc & (d > 0.12) & (d < 0.9) & (u > 0.18) & (u < 0.82), -0.07 * self.scales, 0.0)
            f = np.where(body, vol + sc, f)
            # rim light just under the top outline, reflected light on the belly edge
            up = np.zeros_like(body); up[S:, :] = ~a[:-S, :]
            dn = np.zeros_like(body); dn[:-S, :] = ~a[S:, :]
            f = np.where(body & up, f * 1.08, f)
            f = np.where(body & dn & (d > 0.85), f * 1.10, f)
        fins = (kind == 2) & a
        if fins.any() and self.fin_light > 0:
            # fins: a soft light at the outer edge, slightly deeper toward the body
            edge = np.zeros_like(fins)
            for dy, dx in ((-S, 0), (S, 0), (0, -S), (0, S)):
                sh = np.zeros_like(a); 
                ys0, ys1 = max(0, dy), h + min(0, dy); xs0, xs1 = max(0, dx), w + min(0, dx)
                sh[ys0:ys1, xs0:xs1] = ~a[ys0 - dy:ys1 - dy, xs0 - dx:xs1 - dx]
                edge |= sh
            f = np.where(fins & edge, f * (1 + 0.07 * self.fin_light), f)
        # quantise the light into 5% steps with an ordered dither: smooth, but still pixel art
        step = 0.05
        fq = 1 + np.floor((f - 1) / step + bay) * step
        out = np.clip(rgb * fq[..., None], 0, 255)
        return np.where(a[..., None], out, rgb).astype(int)

    def _rows(self, m):
        return self.ys[:, 0][np.where(m.any(1))[0]]

    def upper_base(self):
        r = self._rows(self.body.m)
        return int(r.min()) + 1 if self.S == 1 else float(r.min()) + 1

    def lower_base(self):
        r = self._rows(self.body.m)
        return int(r.max()) - 1 if self.S == 1 else float(r.max()) - 1

    def pect_pivot(self):
        r = self._rows(self.pect.m)
        if not len(r): return 0
        return int(r.min()) if self.S == 1 else float(r.min())

    def eye_pixels(self):
        ex, ey = self.eye
        pupil = [(ex, ey), (ex + 1, ey), (ex, ey + 1), (ex + 1, ey + 1)]
        ring = [(ex, ey - 1), (ex + 1, ey - 1), (ex, ey + 2), (ex + 1, ey + 2),
                (ex - 1, ey), (ex - 1, ey + 1), (ex + 2, ey), (ex + 2, ey + 1)]
        return pupil, ring

    def stamp_eye(self, rgb, a, ox, oy):
        if self.S == 1:
            pupil, ring = self.eye_pixels()
            for (x, y) in ring:
                if a[y + oy, x + ox]: rgb[y + oy, x + ox] = self.eye_ring
            for (x, y) in pupil:
                rgb[y + oy, x + ox] = PUPIL; a[y + oy, x + ox] = True
            return
        # HD: a round pupil in a soft ring, with a catch-light toward the front
        S = self.S
        cx, cy = (self.eye[0] + 1) * S + ox, (self.eye[1] + 1) * S + oy     # pupil centre (pixel corners)
        h, w = a.shape
        Y, X = np.mgrid[0:h, 0:w]
        d = np.hypot(X + 0.5 - cx, Y + 0.5 - cy)
        rp, rr = self.pupil_r * S, (self.pupil_r + self.ring_w) * S
        ring = (d <= rr) & (d > rp) & a
        rgb[ring] = self.eye_ring
        pup = d <= rp
        rgb[pup] = PUPIL; a[pup] = True
        hx, hy = cx + 0.35 * S, cy - 0.35 * S                                  # catch-light (front, up)
        hl = (np.hypot(X + 0.5 - hx, Y + 0.5 - hy) <= max(1.0, 0.32 * S)) & pup
        rgb[hl] = (255, 252, 240)

    # ---- all the sets
    def export(self, out_dir):
        os.makedirs(out_dir, exist_ok=True)
        frames = {}
        for k in range(8):
            frames[f"swim_{k}"] = self.frame(k)
        if self.S > 1:
            # HD: tilt and depth sizes are done at runtime (SwimAnimation rotates / scales), so only
            # the swim cycle is drawn; old tilt/depth files are removed so nothing stale lingers
            for n, img in frames.items():
                Image.fromarray(img).save(os.path.join(out_dir, n + ".png"))
            for old in os.listdir(out_dir):
                if old.startswith("tilt_") and old.endswith(".png"):
                    os.remove(os.path.join(out_dir, old))
            return frames
        CW, CH = self.canvas()
        t = math.radians(20)
        TW = odd(int(math.ceil(CW * math.cos(t) + CH * math.sin(t))) + 2)
        TH = odd(int(math.ceil(CW * math.sin(t) + CH * math.cos(t))) + 2)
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


def icon(img, outline_col, W=26, H=18, line=1):
    """Small shop icon from a swim frame."""
    rgb, a = strip(img, outline_col)
    ys, xs = np.where(a)
    rgb, a = rgb[ys.min():ys.max() + 1, xs.min():xs.max() + 1], a[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    s = min(1.0, (W - 2) / a.shape[1], (H - 2) / a.shape[0])     # never enlarge (stays pixel-exact)
    r_rgb, r_a = resample(rgb, a, W, H, 0.0, s)
    r_rgb, r_a = tidy(r_rgb, r_a)
    return finish(r_rgb, r_a, outline_col, line)


def crop(img):
    ys, xs = np.where(img[..., 3] > 0)
    return img[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
