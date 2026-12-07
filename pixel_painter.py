"""THE FINPALS PAINTER - one painter for every character, critter, merchant and prop.

Everything is drawn on the same PIXEL GRID (1 art pixel = 2 x 2 screen pixels at 1920 x 1080,
i.e. 64 PPU art saved at 128 PPU) and finished by the same rules, so a fish, Olive and the
turtle look like they came out of one game:

  GRID       shapes are sampled at grid-pixel centres: real pixel steps, no sub-pixel smoothing
  SHADING    one light (top-left, a little toward you); every material has ONE 4-tone ramp
             (shadow, base, lit, highlight) from the shared palette; hard bands, no noise.
             Dither only where a material asks for it as texture.
  OUTLINE    selective: 1 grid px, the material's own shadow tone on the lit (top/left) side,
             the shared INK on the shade (bottom/right) side. Where one part passes in front of
             another, the part behind gets a 1 px line in its shadow tone.
  EYES       one eye for everyone: INK pupil, 1 px white catch-light top-left; big characters
             add a 1 px cream ring.
  PALETTE    every colour comes from PALETTE (FINPALS ramps + the deep plum / magenta / teal-glow /
             moss tones from the user's reference jar art).

Shape sources: the 2D primitives here (ellipse / tube / poly / line) or any renderer that fills
the same buffers (turtle3d_art ray-casts its 3D model straight into them).
"""
import math

import numpy as np
from PIL import Image

# ---------------------------------------------------------------- shared palette (ramps: shadow, base, lit, highlight)
INK = (28, 12, 36)                      # the one darkest colour (outlines on the shade side, pupils)
WHITE = (252, 248, 236)
CREAM_EYE = (240, 228, 206)

RAMPS = {
    # warm
    "orange":  [(124, 30, 46), (214, 70, 38), (250, 132, 44), (255, 204, 110)],
    "gold":    [(122, 66, 22), (214, 150, 40), (250, 206, 84), (255, 244, 186)],
    "cream":   [(160, 116, 102), (222, 190, 150), (246, 228, 186), (255, 248, 222)],
    "pink":    [(120, 32, 84), (210, 84, 132), (246, 146, 172), (255, 214, 224)],
    "magenta": [(72, 18, 72), (132, 16, 121), (190, 56, 156), (240, 134, 210)],
    "rose":    [(96, 40, 58), (158, 97, 97), (206, 146, 132), (240, 200, 180)],
    "clay":    [(92, 36, 34), (170, 82, 56), (214, 128, 82), (244, 186, 132)],
    "straw":   [(98, 66, 30), (178, 132, 62), (226, 186, 104), (252, 230, 168)],
    "brown":   [(46, 34, 14), (79, 64, 37), (128, 100, 54), (184, 150, 90)],
    # cool
    "teal":    [(20, 56, 66), (34, 112, 112), (54, 168, 146), (150, 230, 196)],
    "glow":    [(14, 74, 70), (40, 150, 128), (40, 192, 148), (170, 250, 216)],
    "green":   [(22, 52, 34), (40, 104, 52), (84, 156, 72), (170, 216, 118)],
    "moss":    [(14, 26, 18), (22, 86, 30), (48, 128, 52), (110, 176, 80)],
    "blue":    [(30, 34, 84), (52, 94, 176), (92, 152, 232), (176, 216, 255)],
    "plum":    [(31, 10, 40), (52, 16, 62), (97, 38, 106), (150, 96, 160)],
    "mauve":   [(58, 46, 72), (100, 84, 116), (127, 108, 138), (186, 172, 196)],
    "stone":   [(44, 40, 56), (82, 85, 96), (130, 132, 140), (190, 192, 196)],
}
RAMPS_BASE = {k: list(v) for k, v in RAMPS.items()}


def brighten(ramps, lift=(0.10, 0.24, 0.22, 0.14), sat=(1.02, 1.08, 1.08, 1.02)):
    """a little brighter + juicier: lift value toward 1 and push saturation, per tone."""
    import colorsys
    out = {}
    for k, ramp in ramps.items():
        row = []
        for t, (r, g, b) in enumerate(ramp):
            h, sv, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            v = v + (1 - v) * lift[t]
            sv = min(1.0, sv * sat[t])
            row.append(tuple(int(round(c * 255)) for c in colorsys.hsv_to_rgb(h, sv, v)))
        out[k] = row
    return out


RAMPS = brighten(RAMPS_BASE)
# extra single colours (backgrounds / glows) taken from the reference jar
DEEP = [(6, 4, 10), (18, 6, 24), (27, 12, 28), (38, 25, 42), (14, 26, 24), (30, 56, 18)]


def palette():
    cols = [INK, WHITE, CREAM_EYE] + [c for r in RAMPS.values() for c in r] + DEEP
    out = []
    for c in cols:
        if c not in out: out.append(c)
    return out


PALETTE = palette()

L3 = np.array([-0.22, -0.8, 0.56]); L3 /= np.linalg.norm(L3)       # light: from above (a touch left), toward the viewer
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0


class Painter:
    """draw on a w x h grid. Later primitives go on top. Each primitive is a PART (for inner lines)."""

    def __init__(self, w, h):
        self.w, self.h = w, h
        iy, ix = np.mgrid[0:h, 0:w]
        self.X, self.Y = ix + 0.5, iy + 0.5
        self.ix, self.iy = ix, iy
        self.mat = np.full((h, w), "", object)
        self.lit = np.zeros((h, w))
        self.part = np.zeros((h, w), int)
        self.tone = np.full((h, w), -1, int)          # forced tone (-1 = from light)
        self.col = np.zeros((h, w, 3), int)           # forced exact colour (eyes, catch-lights)
        self.fixed = np.zeros((h, w), bool)
        self.lines = np.ones((h, w), bool)            # may this pixel get an inner line?
        self.dither = {}                              # material -> True: dithered band edges
        self._part = 0

    # ---------------------------------------------------------------- primitives
    def _put(self, m, mat, lit, lines=True):
        self._part += 1
        self.mat[m] = mat
        self.lit[m] = lit[m] if np.ndim(lit) else lit
        self.part[m] = self._part
        self.tone[m] = -1
        self.fixed[m] = False
        self.lines[m] = lines
        return m

    def ellipse(self, mat, cx, cy, rx, ry, ang=0.0, dome=1.0, lines=True, clip=None):
        """a lit dome (dome=0: flat)."""
        c, s = math.cos(ang), math.sin(ang)
        u = ((self.X - cx) * c + (self.Y - cy) * s) / rx
        v = (-(self.X - cx) * s + (self.Y - cy) * c) / ry
        r2 = u * u + v * v
        m = r2 <= 1.0
        if clip is not None: m &= clip
        # normal in screen space (rotate u,v back)
        nx, ny = u * c - v * s, u * s + v * c
        nz = np.sqrt(np.clip(1 - r2, 0, 1))
        n = np.stack([nx * dome, ny * dome, nz + (1 - dome)], -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-9
        return self._put(m, mat, np.clip(n @ L3, 0, 1), lines)

    def tube(self, mat, pts, r0, r1=None, lines=True, flat=False):
        """a round tube along a polyline, radius r0 -> r1 (arms, stems, tails)."""
        r1 = r0 if r1 is None else r1
        best = np.full((self.h, self.w), np.inf)
        offx = np.zeros((self.h, self.w)); offy = np.zeros((self.h, self.w)); rad = np.ones((self.h, self.w))
        n = len(pts) - 1
        for i, ((x0, y0), (x1, y1)) in enumerate(zip(pts, pts[1:])):
            dx, dy = x1 - x0, y1 - y0
            t = np.clip(((self.X - x0) * dx + (self.Y - y0) * dy) / max(1e-9, dx * dx + dy * dy), 0, 1)
            px, py = x0 + t * dx, y0 + t * dy
            r = r0 + (r1 - r0) * (i + t) / n
            d = np.hypot(self.X - px, self.Y - py) / r
            b = d < best
            best[b] = d[b]; offx[b] = (self.X - px)[b] / r[b]; offy[b] = (self.Y - py)[b] / r[b]; rad[b] = r[b]
        m = best <= 1.0
        nz = np.sqrt(np.clip(1 - offx ** 2 - offy ** 2, 0, 1))
        nvec = np.stack([offx, offy, nz], -1)
        lit = np.clip(nvec @ L3, 0, 1) if not flat else 0.55
        return self._put(m, mat, lit, lines)

    def poly(self, mat, pts, lit=0.55, grad=None, lines=True):
        """a flat shape (fins, leaves, cones). grad=((x0,y0,l0),(x1,y1,l1)) shades along a direction."""
        m = np.zeros((self.h, self.w), bool)
        k = len(pts)
        for i in range(k):
            (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % k]
            if y0 == y1: continue
            m ^= ((y0 > self.Y) != (y1 > self.Y)) & (self.X < (x1 - x0) * (self.Y - y0) / (y1 - y0) + x0)
        if grad is not None:
            (ax, ay, la), (bx, by, lb) = grad
            dx, dy = bx - ax, by - ay
            t = np.clip(((self.X - ax) * dx + (self.Y - ay) * dy) / max(1e-9, dx * dx + dy * dy), 0, 1)
            lit = la + (lb - la) * t
        return self._put(m, mat, lit, lines)

    def mark(self, m, tone=None, color=None):
        """re-tone (0..3) or recolour pixels already painted (patterns, seams, cheeks...)."""
        m = m & (self.mat != "")
        if color is not None:
            self.col[m] = color; self.fixed[m] = True
        if tone is not None:
            self.tone[m] = tone

    def line(self, pts, width, tone=None, color=None, only=None):
        """a stroke that re-tones / recolours what is underneath (seams, ray lines, smiles)."""
        m = np.zeros((self.h, self.w), bool)
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            dx, dy = x1 - x0, y1 - y0
            t = np.clip(((self.X - x0) * dx + (self.Y - y0) * dy) / max(1e-9, dx * dx + dy * dy), 0, 1)
            m |= np.hypot(self.X - (x0 + t * dx), self.Y - (y0 + t * dy)) <= width / 2
        if only is not None: m &= only
        self.mark(m, tone, color)
        return m

    def eye(self, cx, cy, r, ring=False):
        """THE eye: INK pupil, 1 px white catch-light top-left (+ a cream ring on big characters)."""
        if ring:
            rm = (self.X - cx) ** 2 + (self.Y - cy) ** 2 <= (r + 1.0) ** 2
            self._put(rm, "eye", 1.0, lines=False); self.mark(rm, color=CREAM_EYE)
        r = max(r, 1.0)
        pm = (self.X - cx) ** 2 + (self.Y - cy) ** 2 <= r * r
        self._put(pm, "eye", 1.0, lines=False); self.mark(pm, color=INK)
        if pm.sum() >= 3:                                      # tiny eyes stay a dark dot: no catch-light
            cx2, cy2 = cx - r * 0.45, cy - r * 0.45
            d = np.where(pm, (self.X - cx2) ** 2 + (self.Y - cy2) ** 2, np.inf)   # the pupil pixel nearest top-left
            cm = np.zeros_like(pm); cm[np.unravel_index(np.argmin(d), d.shape)] = True
            self.mark(cm, color=WHITE)
        if r >= 2.5:                                           # bigger eyes: a second, smaller glint
            cm2 = (np.floor(self.X) == math.floor(cx + r * 0.4)) & (np.floor(self.Y) == math.floor(cy + r * 0.4))
            self.mark(cm2 & pm, color=RAMPS["mauve"][2])

    # ---------------------------------------------------------------- finish
    def finish(self, bands=(0.3, 0.62, 0.9), inner_lines=True, outline=True):
        a = self.mat != ""
        rgb = np.zeros((self.h, self.w, 3), int)
        d = BAYER[self.iy % 4, self.ix % 4]
        for mat in set(self.mat[a].tolist()):
            if mat == "eye": continue
            m = self.mat == mat
            ramp = np.array(RAMPS[mat])
            lit = self.lit + ((d - 0.5) * 0.18 if self.dither.get(mat) else 0)
            t = np.digitize(lit, bands)                          # 0..3
            t = np.where(self.tone >= 0, self.tone, t)
            rgb[m] = ramp[np.clip(t, 0, 3)][m]
        rgb[self.fixed] = self.col[self.fixed]
        if inner_lines:
            # where two parts meet, the one drawn earlier (behind) gets a line in its shadow tone
            for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
                nb_part = np.roll(np.roll(self.part, dy, 0), dx, 1)
                nb_a = np.roll(np.roll(a, dy, 0), dx, 1)
                nb_eye = np.roll(np.roll(self.mat == "eye", dy, 0), dx, 1)
                behind = a & nb_a & (self.part < nb_part) & self.lines & ~self.fixed & ~nb_eye
                same_mat = self.mat == np.roll(np.roll(self.mat, dy, 0), dx, 1)
                for mat in set(self.mat[behind].tolist()):
                    if mat == "eye": continue
                    mm = behind & (self.mat == mat)
                    # same material behind: a line only if the front part is clearly a different piece
                    rgb[mm] = RAMPS[mat][0]
        out = np.zeros((self.h, self.w, 4), np.uint8)
        out[a, :3] = rgb[a]; out[a, 3] = 255
        if outline:
            pad = np.pad(a, 1)
            ring = ~a & (pad[2:, 1:-1] | pad[:-2, 1:-1] | pad[1:-1, 2:] | pad[1:-1, :-2])
            # selective outline: shadow tone of the touching material on the lit side, INK on the shade side
            mats = np.pad(self.mat, 1, constant_values="")
            src = np.full((self.h, self.w), "", object)
            for sl in ((slice(2, None), slice(1, -1)), (slice(None, -2), slice(1, -1)), (slice(1, -1), slice(2, None)), (slice(1, -1), slice(None, -2))):
                cand = mats[sl]
                src = np.where((src == "") & (cand != ""), cand, src)
            lit_side = ((pad[2:, 1:-1] | pad[1:-1, 2:]) & ~(pad[:-2, 1:-1] | pad[1:-1, :-2]))   # body is below / right of it
            for (y, x) in zip(*np.nonzero(ring)):
                m = src[y, x]
                c = RAMPS[m][0] if (lit_side[y, x] and m in RAMPS) else INK
                out[y, x, :3] = c; out[y, x, 3] = 255
        return out


def to_screen(img, k=2):
    """grid image -> file pixels (each grid px = k x k)."""
    return np.array(Image.fromarray(img).resize((img.shape[1] * k, img.shape[0] * k), Image.NEAREST))
