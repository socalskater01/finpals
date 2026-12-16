"""EXPEDITIONS, part 2 (2026-12-15): postcards, rare encounters, weekly event zones, the Explorer's
Map and souvenirs. One toolkit so every scene shares the same look: the dark, glowing night style of
the user's references (bioluminescent blue/purple mushrooms, little white spirits, a mossy bell,
cyan waterfalls, still water with broken reflections), in the jar-art darks (plum / teal / magenta)
and the style-B 2x grid (1 art px = 2x2 file px).

    python expedition_art.py        (then Unity: FINPALS > Build Expeditions)

  Resources/Dive/postcard_<zone>.png       a postcard scene per zone (352x200 = 176x100 UI px at 2x)
  Resources/Dive/postcard_<zone>_enc.png   the same place with its RARE ENCOUNTER in it
  Resources/Dive/zone_5..7.png             badges for the weekly zones (Glowshroom Grotto, Spirit Pond, Crystal Falls)
  Resources/Dive/explorer_map.png          the Explorer's Map (512x288 = 256x144 UI px)
  Resources/Dive/map_fog.png               a soft fog blob laid over uncharted regions
  Resources/Satchel/<id>.png               the 12 new finds from the weekly zones (16x16, same painter)
  Resources/Souvenirs/<id>[_glow].png      world art for souvenirs you can place in the tank
  Resources/UI/souvenir_<id>.png           their DECOR icons
  Resources/UI/postcard.png, UI/chart.png  EXPEDITIONS screen buttons (album, map)
"""
import json
import math
import os

import numpy as np
from PIL import Image

import hd_pipeline
import olive_items_art as oi
import pixel_painter as pp
import satchel_art as sa
from pixel_painter import INK, RAMPS, WHITE, Painter

ROOT = os.path.dirname(os.path.abspath(__file__))
DIVE = "Assets/Resources/Dive/"
written = []
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0

RAMPS.update({
    "shroomblue": [(22, 50, 120), (40, 110, 210), (100, 180, 250), (210, 240, 255)],
    "shroompurp": [(54, 30, 110), (110, 70, 190), (170, 130, 236), (232, 210, 255)],
    "bronze":     [(30, 52, 44), (58, 96, 76), (96, 142, 104), (150, 190, 140)],
    "spirit":     [(150, 160, 200), (200, 210, 240), (236, 242, 255), (255, 255, 255)],
    "crystal2":   [(30, 70, 120), (60, 150, 200), (120, 220, 240), (220, 255, 255)],
})


def save_png(arr, rel):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(arr.astype(np.uint8)).save(path)
    written.append(rel)


# =====================================================================================================
#  SCENES - a little numpy painter. Colours go into rgb, light into `light` (added, then bloomed),
#  and the finished picture is posterised to a small palette with an ordered dither (pixel-art look).
# =====================================================================================================
class Scene:
    def __init__(self, w=176, h=100, seed=1):
        self.w, self.h = w, h
        self.rgb = np.zeros((h, w, 3))
        self.light = np.zeros((h, w, 3))
        self.solid = np.ones((h, w))          # how much added light a pixel takes (creatures stay readable)
        self.Y, self.X = np.mgrid[0:h, 0:w].astype(float) + 0.5
        self.rng = np.random.default_rng(seed)

    # ---- basics
    def put(self, m, col, a=1.0):
        col = np.array(col, float)
        if np.isscalar(a): a = np.full(m.shape, a)
        a = np.where(m, a, 0)[..., None]
        self.rgb = self.rgb * (1 - a) + col * a

    def glow(self, cx, cy, r, col, k=1.0, ry=None):
        ry = ry or r
        d = ((self.X - cx) / r) ** 2 + ((self.Y - cy) / ry) ** 2
        self.light += np.array(col, float)[None, None] * (np.exp(-d * 2.2) * k)[..., None]

    def gradient(self, top, bot, mid=None):
        t = (self.Y / self.h)[..., None]
        top, bot = np.array(top, float), np.array(bot, float)
        if mid is None: self.rgb = top * (1 - t) + bot * t
        else:
            mid = np.array(mid, float)
            self.rgb = np.where(t < 0.5, top * (1 - t * 2) + mid * t * 2, mid * (2 - t * 2) + bot * (t * 2 - 1))

    def ridge(self, base, amp, freq, col, seed=0, top_col=None):
        """a jagged silhouette filled from the ridge down"""
        x = self.X[0]
        y = base + sum(amp / (k + 1) * np.sin(x * freq * (k + 1) * 0.07 + seed * 1.7 + k * 2.1) for k in range(4))
        m = self.Y >= y[None, :]
        self.put(m, col)
        if top_col is not None: self.put(m & (self.Y < y[None, :] + 1.2), top_col)
        return m

    def blob(self, cx, cy, rx, ry, col, rim=None, noise=0.18, seed=0):
        a = np.arctan2(self.Y - cy, self.X - cx)
        wob = 1 + noise * (np.sin(a * 3 + seed) * 0.6 + np.sin(a * 7 + seed * 2) * 0.4)
        d = ((self.X - cx) / rx) ** 2 + ((self.Y - cy) / ry) ** 2
        m = d <= wob ** 2
        self.put(m, col)
        if rim is not None:
            inner = d <= (wob * 0.86) ** 2
            self.put(m & ~inner & (self.Y < cy), rim)
        return m

    def tube(self, pts, r0, r1, col, rim=None):
        pts = np.array(pts, float)
        n = 60
        m = np.zeros((self.h, self.w), bool)
        lit = np.zeros((self.h, self.w), bool)
        for i in range(len(pts) - 1):
            for t in np.linspace(0, 1, n):
                p = pts[i] * (1 - t) + pts[i + 1] * t
                f = (i + t) / (len(pts) - 1)
                r = r0 * (1 - f) + r1 * f
                d = (self.X - p[0]) ** 2 + (self.Y - p[1]) ** 2
                m |= d <= r * r
                lit |= (d <= r * r) & (self.X < p[0] - r * 0.25)
        self.put(m, col)
        if rim is not None: self.put(lit, rim)
        return m

    def motes(self, n, cols, area=None, big=0.15):
        x0, y0, x1, y1 = area or (0, 0, self.w, self.h)
        for _ in range(n):
            x, y = self.rng.uniform(x0, x1), self.rng.uniform(y0, y1)
            c = cols[self.rng.integers(len(cols))]
            ix, iy = int(x), int(y)
            if 0 <= ix < self.w and 0 <= iy < self.h:
                self.rgb[iy, ix] = c
                self.glow(x, y, 2.2 if self.rng.random() < big else 1.2, np.array(c) * 0.5, 0.8)

    def rays(self, cols=(60, 110, 120), k=0.18, n=4, seed=0):
        for i in range(n):
            x = 20 + i * self.w / n + seed * 9
            m = np.abs((self.X - x) - (self.Y * 0.35)) < 3 + i % 2 * 2
            fade = np.clip(1 - self.Y / (self.h * 0.85), 0, 1)
            self.light += np.array(cols, float)[None, None] * (m * fade * k)[..., None]

    def reflect(self, y0, tint=(0.35, 0.45, 0.6), seed=0):
        """still water from y0 down: the scene above, mirrored, darkened and broken into ripples"""
        h = self.h
        src = self.rgb.copy(); lsrc = self.light.copy()
        for y in range(int(y0), h):
            sy = int(2 * y0 - y)
            if sy < 0: break
            off = int(round(math.sin(y * 1.7 + seed) * (1 + (y - y0) * 0.06)))
            row = np.roll(src[sy], off, 0) * np.array(tint)
            lrow = np.roll(lsrc[sy], off, 0) * 0.45
            if (y - int(y0)) % 3 == 2: row *= 0.7; lrow *= 0.5           # broken scan lines
            self.rgb[y] = row; self.light[y] = lrow
        # a bright water line + a few glints
        self.rgb[int(y0)] = np.clip(self.rgb[int(y0)] * 1.4 + 10, 0, 255)

    def poly(self, pts, col=None):
        from PIL import ImageDraw
        im = Image.new("L", (self.w * 4, self.h * 4))
        ImageDraw.Draw(im).polygon([(x * 4, y * 4) for x, y in pts], fill=255)
        m = np.array(im.resize((self.w, self.h), Image.BOX)) > 127
        if col is not None: self.put(m, col)
        return m

    def shard(self, x, y, length, ang, wid, ramp="crystal2", glow_k=0.5):
        r = RAMPS[ramp]
        dx, dy = math.sin(ang), -math.cos(ang)
        nx, ny = -dy, dx
        tip = (x + dx * length, y + dy * length)
        a = (x + nx * wid, y + ny * wid); b = (x - nx * wid, y - ny * wid)
        mid = (x + dx * length * 0.7, y + dy * length * 0.7)
        left = self.poly([a, (mid[0] + nx * wid * 0.8, mid[1] + ny * wid * 0.8), tip, (x, y)], r[2])
        right = self.poly([b, (mid[0] - nx * wid * 0.8, mid[1] - ny * wid * 0.8), tip, (x, y)], r[1])
        m = left | right
        self.put(m & ~np.roll(m, 1, 0) & left, r[3])
        self.solid[m] = 0.5
        self.glow(x + dx * length * 0.5, y + dy * length * 0.5, length * 0.9, np.array(r[2]) * 0.5, glow_k)
        return m

    # ---- things
    def mushroom(self, x, base, height, cap, ramp, lean=0.0, gills=True, glow_k=1.0):
        r = RAMPS[ramp]
        top = (x + lean * height, base - height)
        self.tube([(x, base), (x + lean * height * 0.6, base - height * 0.55), top], max(1.2, cap * 0.14), max(0.9, cap * 0.1),
                  r[1], rim=r[2])
        cx, cy = top
        # the cap seen a little from below: a flat dome, bright gills underneath with radial lines
        d_top = ((self.X - cx) / cap) ** 2 + ((self.Y - cy) / (cap * 0.42)) ** 2
        dome = (d_top <= 1) & (self.Y <= cy + cap * 0.06)
        under = (((self.X - cx) / cap) ** 2 + ((self.Y - cy) / (cap * 0.16)) ** 2 <= 1) & (self.Y > cy - 0.5)
        self.put(dome, r[1])
        self.put(dome & (self.Y < cy - cap * 0.18), r[0])
        self.put(dome & (self.Y < cy - cap * 0.3) & (np.abs(self.X - cx + cap * 0.3) < cap * 0.25), r[2])   # a soft top light
        self.put(under, r[3])
        if gills:
            ang = np.arctan2(self.Y - (cy - cap * 0.5), self.X - cx)
            lines = under & (np.sin(ang * cap * 1.6) > 0.55)
            self.put(lines, r[2])
        self.put(dome & ~np.roll(dome, 1, 0), r[3])                        # rim highlight on the top edge
        self.glow(cx, cy + 1, cap * 1.6, np.array(r[2]) * 0.55, glow_k, ry=cap * 1.1)
        # dots of light on the cap
        for k in range(int(cap / 2)):
            px = cx + self.rng.uniform(-cap * 0.8, cap * 0.8); py = cy - self.rng.uniform(0, cap * 0.35)
            if 0 <= int(px) < self.w and 0 <= int(py) < self.h and dome[int(py), int(px)]:
                self.rgb[int(py), int(px)] = r[3]

    def ghost(self, x, y, s=1.0, hat=False, lantern=False):
        """a little white spirit: round top, wavy hem, two dark eyes - it glows"""
        rx, ry = 3.2 * s, 4.0 * s
        top = (((self.X - x) / rx) ** 2 + ((self.Y - y) / ry) ** 2 <= 1) & (self.Y <= y)
        body = (np.abs(self.X - x) <= rx) & (self.Y > y) & (self.Y <= y + ry * 0.9 + np.sin(self.X * 2.4) * 0.8 * s)
        m = top | body
        self.put(m, (226, 234, 255))
        self.put(m & (self.X > x + rx * 0.35), (168, 182, 228))
        self.put(m & ~np.roll(m, -1, 0) & (self.Y > y), (140, 150, 210))          # hem shadow
        self.solid[m] = 0.12
        for ex in (x - 1.2 * s, x + 1.0 * s):
            e = ((self.X - ex) ** 2 + (self.Y - (y - 0.4 * s)) ** 2) <= (0.8 * s) ** 2
            self.put(e, (16, 14, 40)); self.solid[e] = 0
        self.glow(x, y + 1, 8 * s, (110, 140, 220), 0.45)
        if hat:
            h = (np.abs(self.X - x) < rx * 1.25) & (self.Y > y - ry - 1.4 * s) & (self.Y < y - ry + 0.6 * s)
            c = (np.abs(self.X - x) < rx * 0.75) & (self.Y > y - ry - 3.6 * s) & (self.Y <= y - ry - 1.4 * s)
            self.put(h | c, (52, 62, 130)); self.put(h, (36, 44, 100)); self.put(c & (self.Y > y - ry - 2.2 * s), (230, 180, 70))
            self.solid[h | c] = 0.2
        if lantern:
            lx, ly = x + rx + 2.4 * s, y + 2 * s
            self.tube([(lx - 0.6 * s, ly - 3 * s), (lx, ly - 1.6 * s)], 0.3 * s, 0.3 * s, (60, 50, 50))
            lm = (np.abs(self.X - lx) <= 1.3 * s) & (np.abs(self.Y - ly) <= 1.6 * s)
            self.put(lm, (255, 214, 110)); self.put(lm & (np.abs(self.Y - ly) > 1.0 * s), (90, 60, 40))
            self.glow(lx, ly, 6 * s, (255, 190, 90), 0.8)

    def kelp(self, x, base, height, col, rim, sway=3.0, w=1.6, seed=0):
        pts = [(x + math.sin(seed + k * 0.9) * sway * (k / 6), base - height * k / 6) for k in range(7)]
        self.tube(pts, w, w * 0.6, col, rim)
        for k in range(1, 7):
            px, py = pts[k - 1] if k == 6 else pts[k]
            side = 1 if k % 2 else -1
            lx = px + side * w * 2.4
            leaf = (((self.X - lx) / (w * 2.6)) ** 2 + ((self.Y - py + (self.X - px) * side * 0.35) / (w * 0.9)) ** 2) <= 1
            self.put(leaf, col)
            self.put(leaf & ~np.roll(leaf, 1, 0), rim)

    def bell(self, x, y, s=1.0):
        r = RAMPS["bronze"]
        H = 14 * s
        def prof(t):
            t = np.clip(t, 0, 1)
            return (4.2 + 1.2 * t + 3.4 * np.clip((t - 0.72) / 0.28, 0, 1) ** 2) * s     # waist, then a flared lip
        t = (self.Y - y) / H
        m = (t >= 0) & (t <= 1) & (np.abs(self.X - x) <= prof(t))
        crown = (((self.X - x) / (4.2 * s)) ** 2 + ((self.Y - y) / (3.2 * s)) ** 2 <= 1) & (self.Y < y + 0.5)
        m |= crown
        loop = (np.abs(np.hypot(self.X - x, self.Y - (y - 3.6 * s)) - 1.5 * s) < 0.6 * s) & (self.Y < y - 2.6 * s)
        self.put(loop, r[0])
        self.put(m, r[1])
        self.put(m & (self.X < x - prof(t) * 0.3), r[2])
        self.put(m & (self.X < x - prof(t) * 0.55) & (t > 0.1) & (t < 0.8), r[3])
        self.put(m & (self.X > x + prof(t) * 0.5), r[0])
        for bnd in (0.3, 0.86):                                 # orange bands, like the reference
            self.put(m & (np.abs(t - bnd) < 0.03), (200, 110, 50))
        self.put(m & ~np.roll(m, 1, 1) | m & ~np.roll(m, -1, 1), (20, 34, 30))      # dark edges
        mouth = (np.abs(self.Y - (y + H)) < 0.8 * s) & (np.abs(self.X - x) <= prof(1.0) - 0.8)
        self.put(mouth, (16, 24, 22))
        clap = ((self.X - x) ** 2 + (self.Y - (y + H + 0.8 * s)) ** 2) <= (1.1 * s) ** 2
        self.put(clap, (240, 170, 70))
        for mx, my, mr in ((-2.4, -1.4, 2.2), (1.6, -2.2, 1.8), (3.4, 2, 1.2)):  # moss clumps on the crown
            mm = (((self.X - x - mx * s) / (mr * s)) ** 2 + ((self.Y - y - my * s) / (mr * 0.7 * s)) ** 2) <= 1
            self.put(mm, (54, 110, 56)); self.put(mm & (self.Y < y + my * s - mr * 0.2 * s), (110, 170, 80))
        self.solid[m] = 0.3
        self.glow(x, y + H * 0.6, 10 * s, (90, 140, 110), 0.18)

    def jelly(self, x, y, r, col, crown=False):
        d = ((self.X - x) / r) ** 2 + ((self.Y - y) / (r * 0.7)) ** 2
        bell = (d <= 1) & (self.Y <= y + r * 0.15)
        self.put(bell, np.array(col) * 0.55 + 20, 0.75)
        self.put(bell & (d > 0.7), col)
        for k in range(5):
            tx = x - r * 0.7 + k * r * 0.35
            tl = (np.abs(self.X - tx - np.sin(self.Y * 0.5 + k) * 1.2) < 0.55) & (self.Y > y) & (self.Y < y + r * 2.4)
            self.put(tl, col, 0.6)
        self.solid[bell] = 0.4
        self.glow(x, y, r * 2.4, np.array(col) * 0.6, 0.8)
        if crown:
            for k in range(-2, 3):
                cx = x + k * r * 0.3
                spike = (np.abs(self.X - cx) < 0.7 + (self.Y - (y - r * 0.9)) * -0.25) & (self.Y > y - r * 1.25) & (self.Y < y - r * 0.6)
                self.put(spike, (255, 220, 120))
            self.glow(x, y - r, r * 1.5, (255, 200, 100), 0.8)

    def koi(self, x, y, L, ang=-0.7):
        """a leaping koi: gold and cream with a fan tail, an ink outline, and a soft glow round it"""
        ca, sa_ = math.cos(ang), math.sin(ang)
        u = (self.X - x) * ca + (self.Y - y) * sa_                 # along the body (head = +u)
        v = -(self.X - x) * sa_ + (self.Y - y) * ca
        body = (u / (L * 0.5)) ** 2 + (v / (L * 0.2 * (1 - 0.35 * np.clip(-u / (L * 0.5), 0, 1)))) ** 2 <= 1
        tu = u + L * 0.62
        tail = (np.abs(v) < np.clip(L * 0.04 + (-tu + L * 0.16) * 1.1, 0, None)) & (tu < L * 0.16) & (tu > -L * 0.12)
        fin = ((u / (L * 0.12)) ** 2 + ((v - L * 0.2) / (L * 0.12)) ** 2 <= 1) | (((u + L * 0.05) / (L * 0.1)) ** 2 + ((v + L * 0.19) / (L * 0.1)) ** 2 <= 1)
        m = body | tail | fin
        self.glow(x, y, L * 0.75, (120, 170, 255), 0.7)
        edge = m & ~(np.roll(m, 1, 0) & np.roll(m, -1, 0) & np.roll(m, 1, 1) & np.roll(m, -1, 1))
        self.put(m, (255, 236, 200))
        self.put((tail | fin), (250, 170, 90))
        self.put(body & (v < -L * 0.02), (255, 150, 60))                # gold back
        self.put(body & (np.sin(u * 0.9) > 0.6) & (v < 0), (230, 90, 50))   # koi patches
        self.put(edge, (40, 20, 50))
        ex, ey = x + ca * L * 0.32 - sa_ * -L * 0.04, y + sa_ * L * 0.32 + ca * -L * 0.04
        self.put(((self.X - ex) ** 2 + (self.Y - ey) ** 2) <= 0.7, (20, 10, 30))
        self.solid[m] = 0.15
        for k in range(6):                                          # a trail of starlight behind it
            tx, ty = x - ca * L * (0.8 + k * 0.25), y - sa_ * L * (0.8 + k * 0.25) + math.sin(k) * 1.5
            self.put(((self.X - tx) ** 2 + (self.Y - ty) ** 2) <= 0.6, (220, 240, 255)); self.glow(tx, ty, 2.5, (150, 200, 255), 0.6)

    # ---- finish: bloom the light, add it, posterise with an ordered dither
    def finish(self, ncol=96):
        L = self.light * self.solid[..., None]
        bl = self.light.copy()
        for _ in range(3):
            bl = (bl + np.roll(bl, 1, 0) + np.roll(bl, -1, 0) + np.roll(bl, 1, 1) + np.roll(bl, -1, 1)) / 5
        img = np.clip(self.rgb + L * 0.6 + bl * 0.9 * self.solid[..., None], 0, 255)
        # ordered dither before the palette step: fine dots in the dark gradients, like the references
        d = (BAYER[(self.Y.astype(int)) % 4, (self.X.astype(int)) % 4] - 0.5)[..., None] * 10
        img = np.clip(img + d, 0, 255).astype(np.uint8)
        q = Image.fromarray(img).quantize(colors=ncol, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
        out = np.array(q)
        keep = self.solid < 0.6                                         # creatures keep their exact colours
        out[keep] = img[keep]
        return np.repeat(np.repeat(out, 2, 0), 2, 1)                    # 2x grid: 352x200


# ---------------------------------------------------------------- the eight places
def scene_kelp(enc=False):
    s = Scene(seed=11)
    s.gradient((10, 44, 58), (6, 18, 28), (8, 30, 44))
    s.rays((70, 140, 140), 0.22, 5)
    for i, x in enumerate(range(-4, 180, 13)):          # far kelp
        s.kelp(x + 5, 104, 70 + (i * 17) % 25, (12, 40, 40), (16, 56, 50), sway=4, w=1.4, seed=i)
    s.ridge(84, 6, 1.0, (14, 30, 32), seed=2)
    for i, x in enumerate((14, 40, 66, 120, 150, 168)):  # near kelp
        s.kelp(x, 104, 78 + (i * 23) % 18, (22, 70, 44), (52, 120, 70), sway=5, w=2.2, seed=i + 4)
    s.ridge(92, 3, 1.4, (40, 52, 46), seed=5, top_col=(86, 104, 80))
    for x in (34, 96, 140):
        s.glow(x, 50, 6, (40, 160, 130), 0.6)
    s.motes(40, [(150, 240, 210), (90, 200, 180)])
    if enc:
        for x, y, k in ((70, 46, 1.3), (90, 34, 1.1), (110, 50, 1.2)):
            s.ghost(x, y, k)
        s.motes(30, [(220, 230, 255)], (60, 20, 120, 70), big=0.4)
    return s.finish()


def scene_twilight(enc=False):
    s = Scene(seed=22)
    s.gradient((24, 22, 70), (10, 8, 30), (16, 14, 50))
    s.glow(130, 10, 30, (90, 80, 160), 0.6)
    s.ridge(70, 8, 0.9, (22, 18, 50), seed=3)
    for x, h, col in ((20, 40, "magenta"), (50, 30, "pink"), (150, 44, "magenta"), (168, 26, "pink")):
        r = RAMPS[col]
        for k in range(5):                                  # coral fans: branching tubes with glowing tips
            a = -1.2 + k * 0.6
            tip = (x + math.sin(a) * h * 0.7, 96 - h + abs(a) * 6)
            s.tube([(x, 98), (x + math.sin(a) * h * 0.3, 96 - h * 0.5), tip], 1.6, 0.8, r[1], rim=r[2])
            s.glow(tip[0], tip[1], 3, np.array(r[3]) * 0.6, 0.8)
    s.ridge(90, 4, 1.3, (40, 30, 60), seed=6, top_col=(80, 64, 110))
    for x in (80, 100, 118):
        s.mushroom(x, 92, 10 + (x % 7), 5, "shroompurp", lean=0.05 * (x % 3 - 1))
    s.motes(45, [(230, 180, 255), (150, 220, 255)])
    if enc:
        s.jelly(92, 36, 12, (190, 160, 255), crown=True)
        for x, y in ((60, 50), (124, 54), (140, 30)):
            s.jelly(x, y, 4, (150, 200, 255))
    return s.finish()


def scene_abyss(enc=False):
    s = Scene(seed=33)
    s.gradient((8, 10, 28), (2, 2, 8))
    s.ridge(74, 10, 0.8, (10, 10, 22), seed=1)
    s.ridge(88, 6, 1.2, (16, 14, 30), seed=4, top_col=(30, 28, 52))
    for _ in range(70):                                    # bioluminescent specks on the rocks
        x, y = s.rng.uniform(0, 176), s.rng.uniform(76, 100)
        s.rgb[int(y), int(x)] = (60, 220, 200) if s.rng.random() < 0.6 else (200, 120, 255)
        s.glow(x, y, 1.6, (40, 160, 150), 0.7)
    for x, y in ((40, 40), (130, 56)):                     # faint angler lights in the dark
        s.put(((s.X - x) ** 2 + (s.Y - y) ** 2) <= 1.2, (180, 255, 230)); s.glow(x, y, 3.5, (80, 220, 190), 0.8)
    s.jelly(110, 30, 5, (120, 90, 200))
    s.motes(30, [(120, 255, 220), (190, 140, 255)])
    if enc:                                                 # the LANTERN WHALE - a huge dark shape full of lights
        w = (((s.X - 96) / 58) ** 2 + ((s.Y - 46) / 14) ** 2) <= 1
        t = (np.abs(s.Y - 46) < (s.X - 30) * -0.5 + 10) & (s.X < 42) & (s.X > 22)
        s.put(w | t, (20, 26, 52))
        s.put(w & (s.Y < 42), (30, 38, 72))
        for k in range(14):
            x = 60 + k * 5.5; y = 44 + math.sin(k * 1.3) * 3
            s.put(((s.X - x) ** 2 + (s.Y - y) ** 2) <= 0.8, (140, 255, 230)); s.glow(x, y, 3, (60, 220, 200), 0.9)
        s.put(((s.X - 140) ** 2 + (s.Y - 43) ** 2) <= 1.4, (230, 255, 255))
        s.tube([(146, 38), (156, 26), (164, 30)], 0.7, 0.5, (30, 38, 72))
        s.put(((s.X - 164) ** 2 + (s.Y - 31) ** 2) <= 3.2, (255, 240, 170)); s.glow(164, 31, 12, (255, 220, 120), 1.4)
    return s.finish()


def scene_trench(enc=False):
    s = Scene(seed=44)
    s.gradient((12, 16, 34), (4, 4, 10))
    left = s.X < 34 + np.sin(s.Y * 0.21) * 6 + s.Y * 0.18
    right = s.X > 142 - np.sin(s.Y * 0.17 + 1) * 6 - s.Y * 0.18
    s.put(left | right, (14, 14, 26))
    s.put((left & ~np.roll(left, -2, 1)) | (right & ~np.roll(right, 2, 1)), (34, 34, 60))
    for x, y, side in ((30, 34, 1), (38, 66, 1), (146, 46, -1), (140, 82, -1)):   # crystal clusters on the walls
        for k, (L, a, w) in enumerate(((11, 0.7, 2.2), (7, 1.25, 1.6), (6, 0.15, 1.4))):
            s.shard(x, y + k, L, a * side, w, glow_k=0.35)
    for x in (70, 104):                                    # hot vents: warm glow and bubbles
        s.tube([(x - 4, 100), (x - 1, 86), (x + 1, 86), (x + 4, 100)], 4, 2, (40, 30, 34))
        s.glow(x, 84, 10, (255, 120, 50), 1.2)
        for k in range(6):
            by = 80 - k * 9; bx = x + math.sin(k) * 3
            b = np.abs(np.hypot(s.X - bx, s.Y - by) - 1.3) < 0.5
            s.put(b, (200, 220, 240), 0.8)
    s.motes(30, [(255, 170, 110), (120, 240, 240)])
    if enc:                                                 # the ANCIENT SEA DRAGON winding up out of the dark
        pts = [(40 + k * 8, 70 - math.sin(k * 0.8) * 16 - k * 2) for k in range(13)]
        s.tube(pts, 4, 1.4, (30, 60, 90), rim=(60, 130, 160))
        for k, (x, y) in enumerate(pts[::2]):
            s.put(((s.X - x) ** 2 + (s.Y - y) ** 2) <= 1, (120, 255, 230)); s.glow(x, y, 4, (60, 220, 200), 0.8)
        hx, hy = pts[-1]
        s.blob(hx + 3, hy - 1, 5, 3, (40, 80, 110), noise=0.1)
        s.put(((s.X - (hx + 5)) ** 2 + (s.Y - (hy - 2)) ** 2) <= 1, (255, 230, 140)); s.glow(hx + 5, hy - 2, 5, (255, 200, 100), 1)
        for k in (-1, 1):
            s.tube([(hx + 1, hy - 3), (hx - 3 + k * 2, hy - 9)], 0.7, 0.3, (200, 230, 240))
    return s.finish()


def scene_wreck(enc=False):
    s = Scene(seed=55)
    s.gradient((14, 30, 56), (6, 10, 22), (10, 20, 40))
    s.rays((80, 120, 160), 0.15, 3, seed=2)
    hull = (s.Y > 50 + (s.X - 30) * 0.12) & (s.Y < 92) & (s.X > 26) & (s.X < 150) & (s.Y > 50 + np.abs(s.X - 140) * 0.0)
    hull &= s.Y > 92 - (1 - ((s.X - 88) / 62) ** 2) * 40
    s.put(hull, (44, 30, 26))
    s.put(hull & (np.sin(s.Y * 0.9) > 0.7), (30, 20, 18))                 # planks
    deck = hull & ~np.roll(hull, 2, 0)
    s.put(deck, (90, 64, 40))
    s.tube([(80, 54), (66, 12)], 1.4, 1.0, (60, 42, 30))                   # broken mast, tilted
    s.tube([(66, 22), (90, 26)], 0.8, 0.6, (60, 42, 30))
    rag = (s.X > 68) & (s.X < 88) & (s.Y > 24 + (s.X - 68) * 0.1) & (s.Y < 40 - np.sin(s.X * 0.4) * 2)
    s.put(rag, (150, 140, 120), 0.6)
    for x in (52, 76, 100, 124):                                           # glowing portholes
        y = 70 + (x - 30) * 0.06
        s.put(((s.X - x) ** 2 + (s.Y - y) ** 2) <= 4, (255, 210, 110)); s.glow(x, y, 6, (255, 190, 90), 1.0)
    s.ridge(92, 3, 1.5, (60, 56, 50), seed=7, top_col=(110, 100, 80))
    for x in (12, 160, 170):
        s.kelp(x, 104, 40, (22, 64, 44), (48, 110, 66), sway=3, w=1.6, seed=x)
    for x in (110, 118, 126):
        s.put(((s.X - x) ** 2 + (s.Y - 95) ** 2) <= 1.2, (255, 220, 90)); s.glow(x, 95, 3, (255, 210, 90), 0.7)
    s.motes(30, [(200, 230, 255), (255, 220, 140)])
    if enc: s.ghost(122, 34, 1.7, hat=True, lantern=True)
    return s.finish()


def scene_grotto(enc=False):
    s = Scene(seed=66)
    s.gradient((8, 12, 34), (4, 6, 18))
    for i in range(10):                                                    # dark cave pillars far back
        x = 8 + i * 18
        s.put((np.abs(s.X - x - np.sin(s.Y * 0.1 + i) * 2) < 3 + i % 3), (10, 16, 40))
    s.ridge(78, 6, 1.1, (14, 22, 50), seed=8, top_col=(30, 44, 90))
    s.mushroom(18, 80, 34, 9, "shroomblue", lean=-0.1)
    s.mushroom(42, 82, 22, 6, "shroomblue", lean=0.05)
    s.mushroom(150, 80, 40, 10, "shroompurp", lean=0.08)
    s.mushroom(128, 82, 24, 6, "shroomblue", lean=-0.05)
    s.mushroom(98, 70, 52, 17, "shroomblue", lean=0.1)
    s.mushroom(64, 80, 18, 5, "straw", gills=True, glow_k=0.7)
    s.mushroom(74, 82, 12, 4, "straw", glow_k=0.6)
    s.mushroom(166, 82, 16, 5, "shroompurp")
    s.reflect(80, tint=(0.3, 0.4, 0.62), seed=1)
    for x in (30, 60, 110, 140):                                          # lily pads of light on the water
        s.put((((s.X - x) / 6) ** 2 + ((s.Y - 88 - x % 7) / 1.4) ** 2) <= 1, (40, 70, 140), 0.7)
    s.motes(50, [(170, 220, 255), (210, 180, 255)])
    if enc:                                                               # the MUSHROOM KEEPERS by the big cap
        s.ghost(84, 66, 1.2); s.ghost(118, 64, 1.0)
    return s.finish()


def scene_spirit(enc=False):
    s = Scene(seed=77)
    s.gradient((6, 14, 22), (2, 6, 10))
    for i, (x, w) in enumerate(((8, 6), (30, 3), (52, 5), (128, 4), (150, 7), (170, 3))):   # dark trunks of old coral
        t = np.abs(s.X - x - np.sin(s.Y * 0.08 + i) * 2) < w
        s.put(t, (10, 22, 28)); s.put(t & ~np.roll(t, 1, 1), (18, 36, 42))
    # the twisted arch with moss hanging from it
    s.tube([(30, 70), (50, 46), (88, 38), (126, 46), (146, 70)], 3, 2.4, (50, 34, 26), rim=(80, 56, 36))
    for x, y in ((40, 52), (60, 40), (88, 34), (116, 40), (136, 52), (24, 44), (150, 44)):
        s.blob(x, y, 10, 4, (40, 90, 50), rim=(110, 170, 90), noise=0.3, seed=x)
        for k in range(4):
            hx = x - 8 + k * 5
            s.put((np.abs(s.X - hx) < 0.5) & (s.Y > y) & (s.Y < y + 6 + (k * 7) % 9), (60, 120, 60))
    s.blob(88, 70, 34, 4, (40, 30, 24), rim=(70, 100, 50), noise=0.1)    # the little island
    s.bell(88, 42, 1.75)
    s.reflect(72, tint=(0.3, 0.42, 0.45), seed=2)
    s.motes(55, [(200, 255, 220), (150, 230, 255)], big=0.25)
    if enc:
        s.ghost(68, 62, 1.1); s.ghost(108, 61, 1.1); s.ghost(88, 34, 0.8)  # BELL SPIRITS gathered round
    return s.finish()


def scene_falls(enc=False):
    s = Scene(seed=88)
    s.gradient((6, 8, 26), (2, 2, 10))
    s.motes(25, [(200, 210, 255)], (0, 0, 176, 30), big=0.05)
    # two dark cliffs with a gap; the falls pour from the top of the gap into a pool
    cliffL = s.poly([(0, 18), (30, 14), (62, 22), (76, 26), (76, 100), (0, 100)], (16, 20, 52))
    cliffR = s.poly([(100, 26), (118, 20), (150, 12), (176, 16), (176, 100), (100, 100)], (16, 20, 52))
    back = s.poly([(70, 24), (106, 24), (106, 80), (70, 80)])
    s.put(back & ~cliffL & ~cliffR, (10, 14, 36))
    for m in (cliffL, cliffR):                                            # lit ledges + dithered faces
        s.put(m & ~np.roll(m, 1, 0), (60, 70, 140))
        s.put(m & ~np.roll(m, 2, 0) & np.roll(m, 1, 0), (34, 40, 90))
        s.put(m & ((s.X.astype(int) + s.Y.astype(int)) % 5 == 0) & (s.Y > 40), (22, 28, 64))
    for y0 in (50, 72):                                                   # ledges across the cliffs
        for x0, x1 in ((0, 70), (108, 176)):
            s.put((np.abs(s.Y - y0 - np.sin(s.X * 0.2) * 1.5) < 1) & (s.X > x0) & (s.X < x1), (50, 60, 120))
    fall = (np.abs(s.X - 88 - np.sin(s.Y * 0.15) * 1.0) < 9) & (s.Y > 24) & (s.Y < 84)
    s.put(fall, (30, 140, 190))
    streak = fall & (np.sin(s.X * 1.9 + np.floor(s.Y / 3) * 0.4) > 0.3)
    s.put(streak, (90, 210, 240))
    s.put(fall & (np.sin(s.X * 1.9 + s.Y * 0.05) > 0.9), (200, 250, 255))
    s.solid[fall] = 0.6
    s.glow(88, 50, 14, (40, 170, 220), 0.9, ry=30)
    s.put((((s.X - 88) / 16) ** 2 + ((s.Y - 84) / 2.6) ** 2) <= 1, (190, 245, 255))   # foam at the bottom
    s.glow(88, 84, 18, (60, 200, 230), 1.0, ry=6)
    for x, y, c, col in ((20, 18, 6, "shroompurp"), (44, 20, 4, "shroomblue"), (58, 52, 4, "shroomblue"), (128, 22, 5, "shroomblue"),
                         (156, 16, 7, "shroompurp"), (120, 72, 4, "shroompurp"), (30, 74, 3, "straw"), (146, 52, 3, "shroomblue")):
        s.mushroom(x, y, c * 1.8, c, col)
    for x in (10, 18, 164):                                               # glowing bellflowers on the ledge
        s.tube([(x, 72), (x - 1, 62), (x + 2, 59)], 0.5, 0.4, (90, 120, 160))
        s.put(((s.X - (x + 2.5)) ** 2 + (s.Y - 60.5) ** 2) <= 2, (220, 210, 255)); s.glow(x + 2.5, 60.5, 4, (180, 170, 255), 0.6)
    s.reflect(86, tint=(0.3, 0.45, 0.65), seed=3)
    s.motes(35, [(150, 230, 255), (220, 190, 255)])
    if enc: s.koi(122, 44, 24, ang=-0.75)                        # the STARLIGHT KOI leaping up the falls
    return s.finish()


SCENES = [scene_kelp, scene_twilight, scene_abyss, scene_trench, scene_wreck, scene_grotto, scene_spirit, scene_falls]


# =====================================================================================================
#  BADGES for the weekly zones (13x13, same as dive_art.py's)
# =====================================================================================================
def badge(bg):
    p = Painter(13, 13)
    p.ellipse(bg, 6.5, 6.5, 6.0, 6.0, dome=0.5)
    return p, p.mat == bg


def zone_grotto():
    p, disc = badge("plum")
    p.tube("cream", [(6.5, 11.5), (6.5, 7)], 0.7, 0.6)
    p.ellipse("shroomblue", 6.5, 6.4, 4.2, 2.4, dome=0.7)
    p.ellipse("shroompurp", 3.2, 9.8, 1.6, 1.0, dome=0.6)
    sa.dot(p, 5, 5.6, 0.5, RAMPS["shroomblue"][3], disc)
    return p.finish(bands=(0.08, 0.35, 0.75))


def zone_spirit():
    p, disc = badge("teal")
    p.ellipse("bronze", 6.5, 7.6, 3.2, 3.6, dome=0.6)
    p.ellipse("moss", 6.5, 4.4, 2.6, 1.3, dome=0.5)
    p.mark(disc & (p.Y > 10.4) & (np.abs(p.X - 6.5) < 3.6), color=RAMPS["bronze"][2])
    sa.dot(p, 4, 3, 0.5, WHITE, disc); sa.dot(p, 9.5, 2.6, 0.5, WHITE, disc)
    return p.finish(bands=(0.08, 0.35, 0.75))


def zone_falls():
    p, disc = badge("blue")
    p.mark(disc & (np.abs(p.X - 6.5 - (p.Y - 6.5) * 0.25) < 1.5), color=RAMPS["crystal2"][2])
    p.mark(disc & (np.abs(p.X - 6.5 - (p.Y - 6.5) * 0.25) < 0.6), color=RAMPS["crystal2"][3])
    p.ellipse("shroompurp", 3.4, 4.4, 1.8, 1.0, dome=0.6)
    p.ellipse("crystal2", 7.5, 11.2, 3.0, 0.9, dome=0.4)
    return p.finish(bands=(0.08, 0.35, 0.75))


# =====================================================================================================
#  NEW FINDS for the weekly zones (16x16 icons, same painter + helpers as satchel_art.py)
# =====================================================================================================
B = sa.B


def glow_spore():
    p = Painter(16, 16)
    p.ellipse("shroomblue", 8, 8, 4.5, 4.5, dome=0.4)
    for a in range(8):
        x = 8 + math.cos(a * 0.785) * 5.6; y = 8 + math.sin(a * 0.785) * 5.6
        sa.dot(p, x, y, 0.7, RAMPS["shroomblue"][3])
    sa.shine(p, 6.5, 6.5, p.mat == "shroomblue")
    return p.finish(bands=B)


def tiny_cap():
    p = Painter(16, 16)
    p.tube("cream", [(8, 14.5), (8, 8)], 1.1, 1.0)
    p.ellipse("shroompurp", 8, 7.4, 6, 3.4, dome=0.8)
    m = p.mat == "shroompurp"
    for x, y in ((5.5, 6.4), (9.6, 5.6), (11, 7.6)):
        sa.dot(p, x, y, 0.7, RAMPS["shroompurp"][3], m)
    return p.finish(bands=B)


def moon_moss():
    p = Painter(16, 16)
    p.ellipse("moss", 8, 10, 6.4, 4.2, dome=0.8)
    p.ellipse("moss", 5, 8, 3, 2.4, dome=0.8)
    p.ellipse("moss", 11, 8.4, 3, 2.2, dome=0.8)
    m = p.mat == "moss"
    for x, y in ((5, 7), (9, 9), (12, 8), (7, 11.5)):
        sa.dot(p, x, y, 0.6, RAMPS["glow"][3], m)
    return p.finish(bands=B)


def mushroom_crown():
    p = Painter(16, 16)
    p.poly("gold", [(2, 14), (2, 6), (5, 10), (8, 4), (11, 10), (14, 6), (14, 14)], lit=0.8)
    g = p.mat == "gold"
    p.mark(g & (p.Y > 11.6), color=RAMPS["gold"][1])
    for x, y, col in ((2, 5.4, "shroomblue"), (8, 3.4, "shroompurp"), (14, 5.4, "shroomblue")):
        p.ellipse(col, x, y, 1.6, 1.0, dome=0.7)
    sa.dot(p, 8, 12.4, 0.9, RAMPS["shroomblue"][2])
    sa.shine(p, 4, 9.6, g)
    return p.finish(bands=B)


def spirit_bell():
    p = Painter(16, 16)
    p.poly("bronze", [(6.4, 3), (9.6, 3), (12.6, 12.4), (3.4, 12.4)], lit=0.75)
    p.ellipse("moss", 8, 3, 2.6, 1.3, dome=0.6)
    m = p.mat == "bronze"
    p.mark(m & (np.abs(p.Y - 8.4) < 0.5), color=RAMPS["orange"][2])
    sa.dot(p, 8, 13.6, 1.0, RAMPS["gold"][2])
    return p.finish(bands=B)


def wisp_jar():
    p = Painter(16, 16)
    p.poly("crystal2", [(4, 5), (12, 5), (12.6, 14.4), (3.4, 14.4)], lit=0.6)
    p.poly("wood", [(4.4, 2.6), (11.6, 2.6), (11.6, 5), (4.4, 5)], lit=0.6)
    m = p.mat == "crystal2"
    p.mark(m & ((p.X - 8) ** 2 + (p.Y - 10) ** 2 <= 6), color=RAMPS["spirit"][2])
    sa.dot(p, 7.2, 9.6, 0.5, INK); sa.dot(p, 9, 9.6, 0.5, INK)
    return p.finish(bands=B)


def pond_lily():
    p = Painter(16, 16)
    p.ellipse("green", 8, 11, 7, 3, dome=0.4)
    p.ellipse("pink", 8, 8.4, 3.2, 2.6, dome=0.8)
    p.ellipse("pink", 5.6, 9, 1.8, 1.4, dome=0.8); p.ellipse("pink", 10.4, 9, 1.8, 1.4, dome=0.8)
    sa.dot(p, 8, 8, 0.8, RAMPS["gold"][3])
    return p.finish(bands=B)


def ghost_lantern():
    p = Painter(16, 16)
    p.line([(8, 1), (8, 3)], 0.6, color=RAMPS["iron"][1])
    p.poly("iron", [(5, 3), (11, 3), (12, 5), (4, 5)], lit=0.6)
    p.poly("spirit", [(5, 5), (11, 5), (11, 12), (5, 12)], lit=0.8)
    p.poly("iron", [(4, 12), (12, 12), (11, 14), (5, 14)], lit=0.6)
    sa.dot(p, 6.8, 8, 0.75, INK); sa.dot(p, 9.2, 8, 0.75, INK)
    return p.finish(bands=B)


def falls_pebble():
    p = Painter(16, 16)
    p.ellipse("crystal2", 8, 9, 5.4, 4.2, dome=0.7)
    m = p.mat == "crystal2"
    p.mark(m & (np.abs(p.Y - 9 - np.sin(p.X) * 0.8) < 0.6), color=RAMPS["crystal2"][3])
    sa.shine(p, 6, 7, m)
    return p.finish(bands=B)


def bellflower():
    p = Painter(16, 16)
    p.tube("green", [(5, 15), (6, 8), (10, 4)], 0.6, 0.5)
    p.ellipse("spirit", 11, 6.4, 2.6, 2.2, dome=0.8)
    p.ellipse("shroompurp", 6.4, 11, 1.8, 1.4, dome=0.8)
    sa.dot(p, 11, 8.2, 0.6, RAMPS["shroompurp"][3])
    return p.finish(bands=B)


def starlight_scale():
    p = Painter(16, 16)
    p.ellipse("shroomblue", 8, 8, 5.6, 6.2, dome=0.8)
    m = p.mat == "shroomblue"
    for x, y in ((6, 6), (10, 7), (7.5, 10.5), (10, 11)):
        sa.dot(p, x, y, 0.6, RAMPS["shroompurp"][3], m)
    sa.shine(p, 6, 4.6, m)
    return p.finish(bands=B)


def falls_heart():
    p = Painter(16, 16)
    p.ellipse("crystal2", 6, 7, 3.6, 3.4, dome=0.7)
    p.ellipse("crystal2", 10, 7, 3.6, 3.4, dome=0.7)
    p.poly("crystal2", [(2.6, 8), (13.4, 8), (8, 14.4)], lit=0.6)
    m = p.mat == "crystal2"
    sa.dot(p, 8, 9, 1.4, RAMPS["shroompurp"][3], m)
    sa.shine(p, 5, 5.6, m)
    return p.finish(bands=B)


NEW_FINDS = [("glow_spore", glow_spore), ("tiny_cap", tiny_cap), ("moon_moss", moon_moss), ("mushroom_crown", mushroom_crown),
             ("pond_lily", pond_lily), ("spirit_bell", spirit_bell), ("wisp_jar", wisp_jar), ("ghost_lantern", ghost_lantern),
             ("falls_pebble", falls_pebble), ("bellflower", bellflower), ("starlight_scale", starlight_scale), ("falls_heart", falls_heart)]


# =====================================================================================================
#  SOUVENIRS - world props on the style-B 2x grid (64 art px / unit, saved 2x at 128 PPU) + glow
# =====================================================================================================
SB = (0.12, 0.4, 0.78)


def halo_for(w, h, cx, cy, rx, ry, col):
    return oi.halo(w, h, cx, cy, rx, ry, col)


def sv_bottle():
    W, H = 30, 40
    p = Painter(W, H)
    p.poly("crystal2", [(9, 12), (21, 12), (23, 38), (7, 38)], lit=0.55)
    p.poly("crystal2", [(12, 4), (18, 4), (18, 12), (12, 12)], lit=0.6)
    p.poly("wood", [(11.5, 1), (18.5, 1), (18.5, 5), (11.5, 5)], lit=0.6)
    m = p.mat == "crystal2"
    p.poly("cream", [(11, 18), (19, 17), (20, 31), (12, 32)], lit=0.8)
    p.line([(13, 22), (18, 21.4)], 0.5, color=RAMPS["brown"][1]); p.line([(13, 25), (18, 24.4)], 0.5, color=RAMPS["brown"][1])
    sa.shine(p, 10.5, 15, m)
    return p.finish(bands=SB), halo_for(W, H, 15, 24, 14, 18, (120, 220, 255))


def sv_glow_coral():
    W, H = 40, 40
    p = Painter(W, H)
    for pts in ([(20, 39), (20, 24), (12, 14), (10, 5)], [(20, 28), (28, 18), (31, 8)], [(15, 18), (6, 15)], [(26, 22), (35, 20)]):
        p.tube("magenta", pts, 2.2, 1.2)
    m = p.mat == "magenta"
    for x, y in ((10, 5), (31, 8), (6, 15), (35, 20), (20, 30)):
        sa.dot(p, x, y, 1.6, RAMPS["glow"][3], m)
    return p.finish(bands=SB), halo_for(W, H, 20, 18, 20, 18, (90, 255, 210))


def sv_crystal():
    W, H = 36, 44
    p = Painter(W, H)
    p.poly("crystal2", [(18, 2), (24, 14), (22, 43), (14, 43), (12, 14)], lit=0.8)
    p.poly("crystal2", [(7, 16), (12, 20), (11, 43), (5, 43), (4, 22)], lit=0.6)
    p.poly("crystal2", [(29, 18), (32, 24), (31, 43), (25, 43), (25, 24)], lit=0.6)
    m = p.mat == "crystal2"
    p.line([(18, 3), (18, 41)], 0.6, color=RAMPS["crystal2"][3], only=m)
    sa.shine(p, 16, 12, m)
    return p.finish(bands=SB), halo_for(W, H, 18, 26, 18, 22, (120, 230, 255))


def sv_ship_bell():
    W, H = 34, 44
    p = Painter(W, H)
    p.poly("wood", [(3, 2), (31, 2), (31, 6), (3, 6)], lit=0.6)
    p.tube("wood", [(5, 6), (5, 43)], 1.6, 1.6); p.tube("wood", [(29, 6), (29, 43)], 1.6, 1.6)
    hw = lambda t: 6.5 + 1.6 * t + 4.4 * max(0.0, (t - 0.7) / 0.3) ** 2
    prof = [(17 - hw(t), 13 + 22 * t) for t in np.linspace(0, 1, 10)] + [(17 + hw(t), 13 + 22 * t) for t in np.linspace(1, 0, 10)]
    p.poly("bronze", prof, lit=0.75)
    p.ellipse("bronze", 17, 13.5, 6.5, 5, dome=0.8)
    m = p.mat == "bronze"
    p.mark(m & (np.abs(p.Y - 22) < 0.6), color=RAMPS["orange"][2])
    p.mark(m & (np.abs(p.Y - 30) < 0.6), color=RAMPS["orange"][2])
    p.ellipse("moss", 14.5, 9.6, 3.4, 1.8, dome=0.6); p.ellipse("moss", 19.5, 10.4, 2.6, 1.4, dome=0.6)
    sa.dot(p, 17, 36.6, 1.8, RAMPS["gold"][2])
    return p.finish(bands=SB), halo_for(W, H, 17, 26, 16, 18, (140, 220, 160))


def sv_fallen_star():
    W, H = 36, 34
    p = Painter(W, H)
    oi.star(p, "gold", 18, 17, 15, pts=5, inner=0.48)
    m = p.mat == "gold"
    sa.dot(p, 14, 17, 1.0, INK, m); sa.dot(p, 22, 17, 1.0, INK, m)
    p.line([(15.5, 21.5), (18, 22.8), (20.5, 21.5)], 0.6, color=INK, only=m)
    sa.shine(p, 15, 10, m)
    return p.finish(bands=SB), halo_for(W, H, 18, 17, 18, 16, (255, 220, 120))


def sv_angler():
    W, H = 30, 44
    p = Painter(W, H)
    p.tube("mauve", [(15, 43), (14, 28), (18, 16), (14, 8)], 1.4, 0.9)
    p.ellipse("glow", 13, 7, 5, 5, dome=0.5)
    sa.shine(p, 11.5, 5.5, p.mat == "glow")
    p.ellipse("stone", 15, 41, 10, 3, dome=0.5)
    return p.finish(bands=SB), halo_for(W, H, 13, 9, 14, 12, (120, 255, 220))


def sv_glowshrooms():
    W, H = 56, 48
    p = Painter(W, H)
    for x, h, r, col in ((14, 22, 9, "shroomblue"), (34, 34, 13, "shroomblue"), (47, 16, 7, "shroompurp"), (24, 12, 5, "straw")):
        p.tube("cream", [(x, 47), (x + 1, 47 - h)], max(1.4, r * 0.18), max(1.0, r * 0.13))
        p.ellipse(col, x + 1, 47 - h, r, r * 0.48, dome=0.85)
        p.mark((p.mat == col) & (p.Y > 47 - h) & (np.abs(p.X - x - 1) < r * 0.9), color=RAMPS[col][3])
    for x, y in ((30, 12), (38, 11), (12, 24), (46, 30)):
        sa.dot(p, x, y, 0.8, RAMPS["shroomblue"][3])
    return p.finish(bands=SB), halo_for(W, H, 30, 18, 30, 22, (110, 180, 255))


def sv_spirit_lantern():
    W, H = 32, 50
    p = Painter(W, H)
    p.tube("stone", [(16, 49), (16, 30)], 2.4, 2.0)
    p.poly("stone", [(6, 30), (26, 30), (24, 33), (8, 33)], lit=0.6)
    p.poly("stone", [(8, 14), (24, 14), (26, 18), (6, 18)], lit=0.6)
    p.poly("spirit", [(9, 18), (23, 18), (23, 30), (9, 30)], lit=0.8)
    p.poly("moss", [(4, 10), (28, 10), (24, 14), (8, 14)], lit=0.7)
    m = p.mat == "spirit"
    sa.dot(p, 14, 23, 0.8, INK, m); sa.dot(p, 18, 23, 0.8, INK, m)
    return p.finish(bands=SB), halo_for(W, H, 16, 24, 16, 16, (180, 210, 255))


def sv_crystal_falls():
    W, H = 52, 50
    p = Painter(W, H)
    p.poly("stone", [(4, 49), (10, 18), (22, 8), (34, 12), (46, 26), (50, 49)], lit=0.5)
    p.mark((p.mat == "stone") & (np.abs(p.X - 26 - (p.Y - 30) * 0.12) < 3.4) & (p.Y > 10), color=RAMPS["crystal2"][2])
    p.mark((p.mat == "stone") & (np.abs(p.X - 26 - (p.Y - 30) * 0.12) < 1.2) & (p.Y > 10), color=RAMPS["crystal2"][3])
    p.ellipse("crystal2", 27, 46, 12, 3, dome=0.4)
    p.ellipse("shroompurp", 13, 22, 4, 2, dome=0.8); p.ellipse("shroomblue", 41, 30, 3.4, 1.8, dome=0.8)
    return p.finish(bands=SB), halo_for(W, H, 26, 30, 24, 22, (90, 220, 255))


SOUVENIRS = [("bottle", sv_bottle), ("glow_coral", sv_glow_coral), ("crystal", sv_crystal), ("ship_bell", sv_ship_bell),
             ("fallen_star", sv_fallen_star), ("angler", sv_angler),
             ("glowshrooms", sv_glowshrooms), ("spirit_lantern", sv_spirit_lantern), ("crystal_falls", sv_crystal_falls)]


def icon_from(img, w=26, h=18):
    """a DECOR icon: the prop shrunk to fit w x h UI px (4 file px each)"""
    im = Image.fromarray(img)
    sc = min(w / im.width, h / im.height, 1.0)
    im = im.resize((max(1, round(im.width * sc)), max(1, round(im.height * sc))), Image.NEAREST)
    c = Image.new("RGBA", (w, h)); c.alpha_composite(im, ((w - im.width) // 2, (h - im.height) // 2))
    return np.array(c)


# =====================================================================================================
#  THE EXPLORER'S MAP - a side-on chart of the sea, deeper as you go down, drawn in glowing lines
# =====================================================================================================
MAP_SPOTS = {           # region centres in UI px on the 256x144 map (Dives zone index -> x, y)
    0: (40, 34), 1: (100, 56), 2: (150, 92), 3: (206, 118), 4: (214, 52), 5: (58, 104), 6: (126, 124), 7: (236, 86),
}


def explorer_map():
    s = Scene(256, 144, seed=99)
    s.gradient((24, 54, 74), (4, 6, 18), (10, 22, 44))
    # the surface
    s.put(s.Y < 8, (50, 100, 120)); s.put(np.abs(s.Y - 8) < 0.7, (140, 220, 230))
    # sea floor terraces going down to the right: a contour line on each ledge
    floor = 30 + s.X * 0.35 + np.sin(s.X * 0.06) * 8
    s.put(s.Y > floor, (16, 22, 40))
    for k in range(6):
        line = np.abs(s.Y - (floor + k * 7)) < 0.6
        s.put(line, (40, 150, 150) if k == 0 else (30, 70, 90))
    # the trench: a deep cleft
    cleft = (np.abs(s.X - 206) < 10 - (s.Y - 100) * 0.12) & (s.Y > 98)
    s.put(cleft, (4, 4, 10))
    # little glowing landmarks drawn into the map
    for z, (x, y) in MAP_SPOTS.items():
        s.glow(x, y, 9, (60, 160, 160), 0.6)
    for x in range(20, 64, 7): s.tube([(x, floor[0, x] if False else 44 - x * 0.05), (x + 1, 22)], 0.6, 0.4, (40, 120, 70))   # kelp marks
    s.motes(60, [(120, 230, 220), (200, 170, 255)])
    # a compass rose
    cx, cy = 26, 124
    s.put(np.abs(np.hypot(s.X - cx, s.Y - cy) - 8) < 0.6, (180, 160, 110))
    s.put((np.abs(s.X - cx) < 0.6) & (np.abs(s.Y - cy) < 11), (220, 200, 140))
    s.put((np.abs(s.Y - cy) < 0.6) & (np.abs(s.X - cx) < 11), (220, 200, 140))
    return s.finish(56)


def map_fog():
    n = 64
    iy, ix = np.mgrid[0:n, 0:n]
    d = np.hypot(ix + 0.5 - n / 2, iy + 0.5 - n / 2) / (n / 2)
    a = np.clip(1.15 - d, 0, 1)
    a = np.round(a * 4) / 4 * 210                                   # stepped, pixel-art fog
    th = BAYER[iy % 4, ix % 4] * 40
    img = np.zeros((n, n, 4), np.uint8)
    img[..., 0], img[..., 1], img[..., 2] = 64, 84, 128                 # a pale blue sea mist over the dark chart
    img[..., 3] = np.clip(a - th * (a < 200), 0, 255)
    return np.repeat(np.repeat(img, 2, 0), 2, 1)


def ui_postcard():
    p = Painter(16, 14)
    p.poly("cream", [(1, 2), (15, 2), (15, 12.5), (1, 12.5)], lit=0.7)
    p.poly("blue", [(2.4, 3.4), (8.6, 3.4), (8.6, 11), (2.4, 11)], lit=0.5)
    p.mark((p.mat == "blue") & (p.Y > 8), color=RAMPS["shroomblue"][2])
    sa.dot(p, 5.4, 6, 1.2, RAMPS["shroompurp"][2])
    for y in (5, 7, 9): p.line([(10, y), (13.6, y)], 0.45, color=RAMPS["brown"][1])
    p.poly("pink", [(12, 3), (14, 3), (14, 4.6), (12, 4.6)], lit=0.7)
    return p.finish(bands=B)


def ui_chart():
    p = Painter(16, 14)
    p.poly("straw", [(1, 2), (15, 1.4), (15, 12.6), (1, 13)], lit=0.7)
    m = p.mat == "straw"
    p.line([(3, 10), (6, 6), (9, 8), (13, 4)], 0.55, color=RAMPS["brown"][0], only=m)
    sa.dot(p, 13, 4, 1.0, RAMPS["orange"][1], m)
    p.line([(11.6, 9.4), (13.6, 11.4)], 0.5, color=RAMPS["orange"][1], only=m); p.line([(13.6, 9.4), (11.6, 11.4)], 0.5, color=RAMPS["orange"][1], only=m)
    return p.finish(bands=B)


# =====================================================================================================
def main(preview_only=False):
    cards = {}
    for z, f in enumerate(SCENES):
        cards[f"postcard_{z}"] = f(False)
        cards[f"postcard_{z}_enc"] = f(True)
    if preview_only:
        sheet = Image.new("RGB", (352 * 4 + 50, 200 * 4 + 50), (10, 10, 20))
        for i, z in enumerate(range(8)):
            sheet.paste(Image.fromarray(cards[f"postcard_{z}"]), ((i % 4) * 362 + 10, (i // 4) * 410 + 10))
            sheet.paste(Image.fromarray(cards[f"postcard_{z}_enc"]), ((i % 4) * 362 + 10, (i // 4) * 410 + 210))
        sheet.save(os.path.join(ROOT, "mockups/expeditions/postcards.png"))
        return
    for k, v in cards.items(): save_png(v, DIVE + k + ".png")
    for i, f in enumerate((zone_grotto, zone_spirit, zone_falls)):
        save_png(pp.to_screen(f(), 4), DIVE + f"zone_{5 + i}.png")
    for fid, f in NEW_FINDS:
        save_png(pp.to_screen(f(), 4), "Assets/Resources/Satchel/" + fid + ".png")
    for sid, f in SOUVENIRS:
        img, glow = f()
        save_png(pp.to_screen(img, 4), "Assets/Resources/Souvenirs/" + sid + ".png")
        save_png(pp.to_screen(glow, 4), "Assets/Resources/Souvenirs/" + sid + "_glow.png")
        save_png(pp.to_screen(icon_from(img), 4), "Assets/Resources/UI/souvenir_" + sid + ".png")
    save_png(explorer_map(), DIVE + "explorer_map.png")
    save_png(map_fog(), DIVE + "map_fog.png")
    save_png(pp.to_screen(ui_postcard(), 4), "Assets/Resources/UI/postcard.png")
    save_png(pp.to_screen(ui_chart(), 4), "Assets/Resources/UI/chart.png")
    hd_pipeline.register_native(written)
    print(len(written), "files")


if __name__ == "__main__":
    import sys
    os.makedirs(os.path.join(ROOT, "mockups/expeditions"), exist_ok=True)
    main(preview_only="--preview" in sys.argv)
