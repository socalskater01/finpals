"""EFFECTS shop art: BACKDROPS (scenery painted on the tank's back glass) and LIGHTING moods.

Backdrops replace DepthFX.farScenery (the hazy rocks & grass on the back glass). Like the
original (depth_art.py far_scenery) they're drawn in a few flat haze tones only a little off the
water colour, so they read as far away, behind the water: never as bright as the props.
  Assets/Art/Depth/backdrop_<key>.png       640 x 150 (bottom row stands on the floor's back edge)
Shop pictures (same sizes as the auras):
  Assets/Resources/UI/fx_<key>.png          26 x 18 icon
  Assets/Art/Effects/<key>_art.png          64 x 40 picture in the unlock window

Run from the project root:  python effects_art.py
"""
import math
import os
import random

import numpy as np
from PIL import Image

DEPTH = "Assets/Art/Depth"
UI = "Assets/Resources/UI"
FX = "Assets/Art/Effects"
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0
W, H = 640, 150
CAVE_H = 240           # the back glass is ~232 px tall: the cave fills it, so there's no top edge


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(len(a)))


# ------------------------------------------------------------------ backdrop drawing helpers
class Canvas:
    """ids: 0 empty, 1 back layer, 2 front layer, 3 lit edge (auto), 4 accent, 5 deep (dark)."""

    def __init__(self, seed, h=H):
        self.h = h
        self.ids = np.zeros((h, W), np.uint8)
        self.rnd = random.Random(seed)

    def put(self, x, y, layer, force=False):      # y = pixels up from the floor
        x, y = int(round(x)), int(round(y))
        if 0 <= x < W and 0 <= y < self.h:
            r = self.h - 1 - y
            if force or layer == 5 or (layer > self.ids[r, x] and self.ids[r, x] != 5):
                self.ids[r, x] = layer

    def column(self, x, y0, y1, layer, force=False):
        for y in range(int(y0), int(y1)):
            self.put(x, y, layer, force)

    def mound(self, cx, w, h, layer):
        for x in range(int(cx - w), int(cx + w)):
            u = (x - cx) / w
            top = h * max(0.0, 1 - u * u) ** 0.6 + 1.5 * math.sin(x * 0.7 + cx) * (1 - abs(u))
            self.column(x, 0, max(1, top), layer)

    def blob(self, cx, cy, rx, ry, layer, rough=0.18):
        for x in range(int(cx - rx - 2), int(cx + rx + 3)):
            for y in range(int(cy - ry - 2), int(cy + ry + 3)):
                a = math.atan2((y - cy) / max(ry, 1), (x - cx) / max(rx, 1))
                k = 1 + rough * math.sin(a * 5 + cx) * math.cos(a * 3 + cy)
                if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= k * k:
                    self.put(x, y, layer)

    def line(self, x0, y0, x1, y1, layer, width=1):
        n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
        for i in range(n + 1):
            t = i / max(n, 1)
            x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            for d in range(width):
                self.put(x + d - width // 2, y, layer)

    def tuft(self, cx, n, hmax, layer):
        for i in range(n):
            x0 = cx + self.rnd.randint(-5, 5)
            h = self.rnd.randint(hmax // 2, hmax)
            lean = self.rnd.uniform(-0.25, 0.25)
            for y in range(h):
                self.put(x0 + lean * y + 1.2 * math.sin(y * 0.18 + i), y, layer)

    def finish(self, pal, fade_from):
        """Lit top edges on the front layer, palette, and a dithered fade near the top."""
        ids = self.ids
        front = ids == 2
        up = np.zeros_like(front)
        up[1:, :] = front[:-1, :]
        ids[front & ~up] = 3
        img = np.zeros((self.h, W, 4), np.uint8)
        for k, col in pal.items():
            img[ids == k, :3] = col
            img[ids == k, 3] = 255
        ys, xs = np.mgrid[0:self.h, 0:W]
        # rows above fade_from (counted from the top) dither out into the water
        if fade_from <= 0:
            return img
        fade = (ids > 0) & (ys < fade_from) & (BAYER[ys % 4, xs % 4] > (ys / float(fade_from)) + 0.1)
        img[fade, 3] = 0
        return img


def far_hills(c, layer=1, hmin=10, hmax=22):
    x = 0
    while x < W:
        c.mound(x + c.rnd.randint(0, 30), c.rnd.randint(30, 60), c.rnd.randint(hmin, hmax), layer)
        x += c.rnd.randint(55, 95)


# --- 1. CORAL REEF WALL: a tall reef of brain-coral heads, branching staghorn and sea fans
def coral_reef():
    c = Canvas(11)
    x = -20                                            # the wall: overlapping big rounded heads
    while x < W + 20:
        h = c.rnd.randint(34, 64)
        c.blob(x, h * 0.5, c.rnd.randint(26, 40), h * 0.55, 1, 0.22)
        x += c.rnd.randint(30, 50)
    for _ in range(14):                                # sea fans standing up out of the wall
        cx, base = c.rnd.randint(0, W), c.rnd.randint(30, 60)
        hh = c.rnd.randint(26, 46)
        for k in range(-6, 7):
            ang = k * 0.13
            for s in range(hh):
                c.put(cx + math.sin(ang) * s + math.sin(s * 0.3 + k) * 0.8, base + math.cos(ang) * s, 1)
    for _ in range(18):                                # staghorn: forked branches (front layer)
        cx = c.rnd.randint(0, W)
        base = c.rnd.randint(4, 24)

        def branch(x, y, dx, length, depth):
            for s in range(length):
                c.put(x + dx * s, y + s, 2)
                if depth == 0:
                    c.put(x + dx * s + 1, y + s, 2)
            if depth < 3:
                nx, ny = x + dx * length, y + length
                branch(nx, ny, dx - 0.55, length * 2 // 3, depth + 1)
                branch(nx, ny, dx + 0.55, length * 2 // 3, depth + 1)
        branch(cx, base, c.rnd.uniform(-0.2, 0.2), c.rnd.randint(8, 13), 0)
    x = 10                                             # front: brain corals and table corals
    while x < W:
        r = c.rnd.randint(8, 16)
        c.blob(x, r * 0.6, r, r * 0.7, 2, 0.08)
        if c.rnd.random() < 0.4:                       # a table coral on a stalk
            tx, ty = x + c.rnd.randint(14, 30), c.rnd.randint(14, 26)
            c.column(tx, 0, ty, 2)
            c.column(tx + 1, 0, ty, 2)
            for dx in range(-12, 13):
                c.put(tx + dx, ty + (1 if abs(dx) > 8 else 0), 2)
                c.put(tx + dx, ty + 1, 2)
        x += c.rnd.randint(26, 48)
    for _ in range(60):                                # pale polyp dots on the far wall
        px, py = c.rnd.randint(0, W - 1), c.rnd.randint(8, 60)
        if c.ids[H - 1 - py, px] == 1:
            c.put(px, py, 4, force=True)
    pal = {1: (36, 62, 66), 2: (58, 70, 74), 3: (96, 96, 98), 4: (92, 74, 88)}
    return c.finish(pal, 40)


# --- 2. SUNKEN SHIPWRECK: an old wooden hull settled tilted in the sand, a snapped mast, ribs
def shipwreck():
    c = Canvas(23)
    far_hills(c, 1, 6, 14)
    cx, L = 320, 300
    x0, x1 = cx - L // 2, cx + L // 2
    gap = (x0 + 70, x0 + 125)                          # where the planks have rotted away
    for x in range(x0, x1):
        u = (x - cx) / (L / 2)                        # -1 stern .. 1 bow
        tilt = (x - cx) * 0.07                         # bow up, stern sunk into the sand
        sheer = 34 + 16 * u * u + tilt                 # gunwale: higher at both ends
        if u < -0.8:
            sheer += 10                                # the raised stern castle
        keel = max(0.0, tilt - 4) + (max(0.0, u - 0.7) / 0.3) ** 2 * 30   # the bow curves up off the sand
        if gap[0] <= x < gap[1]:
            g = (x - gap[0]) / (gap[1] - gap[0])
            sheer -= 18 * math.sin(g * math.pi) + 3 * math.sin(x * 1.3)
        c.column(x, keel, sheer, 2)
    for k in range(6):                                 # ribs standing up out of the broken part
        rx = gap[0] + 5 + k * 9
        top = 34 + 16 * ((rx - cx) / (L / 2)) ** 2 + (rx - cx) * 0.07
        c.line(rx, top - 20, rx - 2, top + 2, 2, 2)
    for ph in range(5):                                # portholes (dark)
        px = cx - 30 + ph * 24
        py = 22 + (px - cx) * 0.07
        for dx in range(-2, 3):
            for dy in range(-2, 3):
                if dx * dx + dy * dy <= 4:
                    c.put(px + dx, py + dy, 5)
    for x in range(x0 + 10, x1 - 10):                  # a dark wale line along the hull
        u = (x - cx) / (L / 2)
        c.put(x, 30 + 16 * u * u * 0.6 + (x - cx) * 0.07, 5)
    for x in range(x0 + 6, x1 - 6):                    # plank seams: faint lines along the hull
        u = (x - cx) / (L / 2)
        for k in range(1, 4):
            y = 30 + 16 * u * u * 0.6 + (x - cx) * 0.07 - k * 7
            if (x + k * 13) % 31 > 2:                  # broken here and there: old planks
                c.put(x, y, 7)
    mx = cx + 20                                       # the main mast, snapped and leaning
    c.line(mx, 44, mx + 34, 128, 4, 4)
    c.line(mx + 14, 98, mx + 58, 88, 4, 2)             # a yard arm
    for s_ in range(0, 36, 2):                         # torn sail hanging off the yard
        c.line(mx + 18 + s_, 96 - s_ * 0.22, mx + 16 + s_ * 0.9, 66 + int(7 * math.sin(s_ * 0.45)), 1)
    c.line(cx - 112, 56, cx - 124, 92, 4, 3)           # a stump of the stern mast
    c.line(x1 - 6, 56, x1 + 36, 2, 1)                  # anchor chain into the sand
    for x in range(W):                                 # sand drift piled against the hull
        u = (x - cx) / (L / 2 + 30)
        c.column(x, 0, max(1, 9 * max(0.0, 1 - u * u) + 2 * math.sin(x * 0.2)), 2)
    for _ in range(8):
        c.tuft(c.rnd.randint(0, W - 1), c.rnd.randint(3, 6), c.rnd.randint(14, 30), 2)
    pal = {1: (26, 60, 62), 2: (42, 78, 74), 3: (78, 116, 104), 4: (36, 72, 70), 5: (12, 30, 36), 7: (30, 62, 60)}
    return c.finish(pal, 14)


# --- 3. KELP FOREST: tall golden-green kelp ribbons reaching up toward the light
def kelp_forest():
    c = Canvas(37)
    far_hills(c, 1, 6, 12)

    def kelp(x0, height, layer, phase):
        for y in range(height):
            x = x0 + 4 * math.sin(y * 0.045 + phase) + 1.5 * math.sin(y * 0.13 + phase * 2)
            c.put(x, y, layer)
            c.put(x + 1, y, layer)
            if y > 10 and y % 9 == int(phase * 3) % 9:              # a blade with a float
                side = 1 if (y // 9) % 2 else -1
                for s in range(1, 11):
                    c.put(x + side * s, y - s * 0.35 + 2 * math.sin(s * 0.5), layer)
                    if s < 8:
                        c.put(x + side * s, y - s * 0.35 + 1 + 2 * math.sin(s * 0.5), layer)
                c.put(x + side, y + 1, 4 if layer == 2 else layer, force=False)
        # the holdfast
        for dx in range(-3, 4):
            c.put(x0 + dx, 0, layer)
            if abs(dx) < 2:
                c.put(x0 + dx, 1, layer)

    for i in range(22):                                # far kelp: tall, faint
        kelp(c.rnd.randint(0, W - 1), c.rnd.randint(110, H - 2), 1, c.rnd.uniform(0, 6))
    for i in range(13):                                # nearer kelp
        kelp(c.rnd.randint(0, W - 1), c.rnd.randint(70, 140), 2, c.rnd.uniform(0, 6))
    x = 20
    while x < W:
        c.mound(x + c.rnd.randint(0, 20), c.rnd.randint(12, 24), c.rnd.randint(4, 9), 2)
        x += c.rnd.randint(40, 80)
    pal = {1: (20, 50, 46), 2: (30, 60, 48), 3: (48, 78, 58), 4: (58, 82, 56)}
    return c.finish(pal, 30)


# --- 4. SEA CAVE: you're inside a cave: rock walls rise up both sides and arch overhead, with
#     stalactites; the middle stays open water, and the rim of the opening catches the light
def sea_cave():
    c = Canvas(41, CAVE_H)                             # tall enough to reach the top of the back glass
    for x in range(W):                                 # rock everywhere except an arched opening
        a = abs(x - W / 2) / (W / 2)
        for y in range(c.h):
            rough = 0.05 * math.sin(y * 0.21 + x * 0.05) + 0.03 * math.sin(x * 0.37 + y * 0.11)
            if (a / 0.66) ** 2 + (y / 128.0) ** 2 >= 1 + rough:
                c.put(x, y, 1)
    for _ in range(30):                                # stalactites hanging off the roof
        sx = c.rnd.randint(int(W * 0.24), int(W * 0.76))
        a = abs(sx - W / 2) / (W / 2)
        base = 128 * math.sqrt(max(0.0, 1 - (a / 0.66) ** 2))
        ln = c.rnd.randint(6, 22)
        for y in range(ln):
            wdt = max(0, int((ln - y) / ln * 3))
            for dx in range(-wdt, wdt + 1):
                c.put(sx + dx, base - y + 2, 1)
    # lit rim: rock pixels next to open water on their inner side catch light from the opening
    ids = c.ids
    rock = ids == 1
    openw = ~rock
    rim = np.zeros_like(rock)
    rim[:-1, :] |= rock[:-1, :] & openw[1:, :]         # open water below (roof underside)
    rim[:, 1:] |= rock[:, 1:] & openw[:, :-1] & (np.arange(W)[1:] > W // 2)
    rim[:, :-1] |= rock[:, :-1] & openw[:, 1:] & (np.arange(W)[:-1] < W // 2)
    for _ in range(2):                                 # a couple of pixels thick
        r2 = rim.copy()
        r2[:-1, :] |= rim[1:, :] & rock[:-1, :]
        rim = r2
    ids[rim] = 4
    x = 0                                              # nearer boulders on the floor
    while x < W:
        c.mound(x + c.rnd.randint(0, 25), c.rnd.randint(18, 40), c.rnd.randint(6, 16), 2)
        x += c.rnd.randint(45, 85)
    for _ in range(7):
        c.tuft(c.rnd.randint(0, W - 1), c.rnd.randint(3, 5), c.rnd.randint(12, 24), 2)
    for _ in range(90):                                # faint glow-worms on the roof
        gx, gy = c.rnd.randint(0, W - 1), c.rnd.randint(20, c.h - 2)
        if c.ids[c.h - 1 - gy, gx] == 1:
            c.put(gx, gy, 6, force=True)
    pal = {1: (12, 32, 36), 2: (22, 50, 50), 3: (36, 66, 62), 4: (26, 58, 58), 6: (70, 120, 112)}
    return c.finish(pal, 0)


BACKDROPS = [("coralwall", coral_reef), ("shipwreck", shipwreck), ("kelpforest", kelp_forest), ("seacave", sea_cave)]


# ======================================================================= ANIMATED BACKDROPS (rarer)
# Each returns a list of frames (looping). Backdrop.cs plays them (frames / fps).

def _dither_alpha(img, density):
    """Clear pixels where the 0..1 density map is thin (ordered dither: soft, pixel-clean)."""
    h, w = density.shape
    ys, xs = np.mgrid[0:h, 0:w]
    cut = BAYER[ys % 4, xs % 4] >= density
    img[cut & (density < 1.0), 3] = 0
    return img


# --- 5. VOLCANIC VENTS (rare): black-smoker chimneys puffing dark plumes; cracks glow and pulse
VENT_FRAMES = 8
def volcanic_vents():
    base = Canvas(53)
    far_hills(base, 1, 8, 18)
    vents = [(150, 64, 7), (318, 92, 9), (486, 56, 6), (560, 38, 5)]     # x, height, half-width at foot
    for vx, vh, vw in vents:
        for y in range(vh):
            half = vw * (1 - 0.55 * y / vh) + 1.2 * math.sin(y * 0.5 + vx)   # knobbly, tapering
            for x in range(int(vx - half), int(vx + half) + 1):
                base.put(x, y, 2)
        base.mound(vx, vw * 3.4, 10, 2)                  # a scree of rock around the foot
    x = 0
    while x < W:
        base.mound(x + base.rnd.randint(0, 20), base.rnd.randint(16, 34), base.rnd.randint(4, 9), 2)
        x += base.rnd.randint(40, 70)
    cracks = []                                         # glowing seams down the chimneys and floor
    for vx, vh, vw in vents:
        y, x = vh - 2, vx
        while y > 0:
            cracks.append((int(round(x)), y))
            x += base.rnd.choice((-1, 0, 0, 1)) * 0.6
            y -= 1
        for _ in range(3):                              # little runs across the floor
            fx, fy = vx + base.rnd.randint(-14, 14), base.rnd.randint(1, 6)
            for k in range(base.rnd.randint(6, 16)):
                cracks.append((fx + k * base.rnd.choice((-1, 1)), fy + base.rnd.choice((0, 0, 1, -1))))
    base_ids = base.ids.copy()
    frames = []
    for f in range(VENT_FRAMES):
        c = Canvas(53)
        c.ids = base_ids.copy()
        dens = np.ones((H, W))
        smoke = np.zeros((H, W), bool)
        for vx, vh, vw in vents:
            n, gap = 26, 6
            for k in range(n):
                hgt = (k * gap + f * gap / VENT_FRAMES) % (n * gap)   # rises steadily; seamless loop
                y = vh + hgt
                r = 3.5 + hgt * 0.085 + 1.2 * math.sin(k * 1.7)
                px = vx + math.sin(hgt * 0.035 + vx) * hgt * 0.12 + hgt * 0.05    # bends with the current
                d = max(0.0, 1.0 - hgt / (n * float(gap))) ** 0.9
                for xx in range(int(px - r - 1), int(px + r + 2)):
                    for yy in range(int(y - r - 1), int(y + r + 2)):
                        if (xx - px) ** 2 + (yy - y) ** 2 <= r * r and 0 <= xx < W and 0 <= yy < H:
                            row = H - 1 - yy
                            if c.ids[row, xx] in (0, 1):
                                if not smoke[row, xx]:
                                    smoke[row, xx] = True
                                    dens[row, xx] = d
                                else:
                                    dens[row, xx] = max(dens[row, xx], d)
        c.ids[smoke] = 9
        glow = 0.5 + 0.5 * math.sin(f / VENT_FRAMES * math.pi * 2)
        for (gx, gy) in cracks:
            c.put(gx, gy, 8, force=True)
        pal = {1: (22, 50, 52), 2: (30, 52, 52), 3: (56, 74, 70), 9: (16, 30, 34),
               8: lerp((90, 58, 44), (176, 96, 56), glow)}
        img = c.finish(pal, 30)
        img = _dither_alpha(img, np.where(smoke, dens * 0.85, 1.0))
        frames.append(img)
    return frames


# --- 6. GLOW GROTTO (rare): a dark reef covered in living lights; waves of glow roll across it
GROTTO_FRAMES = 12
def glow_grotto():
    base = Canvas(67)
    x = -20
    while x < W + 20:                                    # dark reef wall of rounded heads
        h = base.rnd.randint(30, 70)
        base.blob(x, h * 0.5, base.rnd.randint(24, 40), h * 0.55, 1, 0.25)
        x += base.rnd.randint(28, 46)
    for _ in range(10):                                  # tube sponges standing up
        tx, th = base.rnd.randint(0, W), base.rnd.randint(30, 62)
        for y in range(th):
            for dx in range(-2, 3):
                base.put(tx + dx + math.sin(y * 0.1) * 1.5, y, 2)
    x = 10
    while x < W:
        r = base.rnd.randint(8, 15)
        base.blob(x, r * 0.6, r, r * 0.7, 2, 0.1)
        x += base.rnd.randint(28, 50)
    rnd = random.Random(68)
    dots = []                                            # the living lights
    filled = np.argwhere(base.ids > 0)
    for _ in range(420):
        row, col = filled[rnd.randrange(len(filled))]
        dots.append((col, H - 1 - row, rnd.random() < 0.3, rnd.uniform(0, 0.6)))   # x, y, violet?, phase jitter
    tubes = [(c_, H - 1 - r_) for r_, c_ in filled if base.ids[r_, c_] == 2 and (H - 1 - r_) > 20 and rnd.random() < 0.02]
    base_ids = base.ids.copy()
    cyan = [(36, 84, 92), (60, 140, 146), (110, 214, 208)]
    violet = [(56, 56, 96), (96, 84, 156), (156, 132, 226)]
    frames = []
    for f in range(GROTTO_FRAMES):
        c = Canvas(67)
        c.ids = base_ids.copy()
        lv = {}
        for (dx, dy, vio, ph) in dots:
            w = math.sin((f / GROTTO_FRAMES) * math.pi * 2 - dx * 0.018 + ph)    # a wave rolling left to right
            k = 2 if w > 0.6 else 1 if w > -0.1 else 0
            lid = 10 + k + (3 if vio else 0)
            c.put(dx, dy, lid, force=True)
            if k == 2:                                   # bright ones are a little cross
                for ox, oy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    if c.ids[H - 1 - min(H - 1, max(0, dy + oy)), min(W - 1, max(0, dx + ox))] in (1, 2, 3):
                        c.put(dx + ox, dy + oy, lid - 1, force=True)
        pal = {1: (14, 34, 42), 2: (20, 42, 50), 3: (32, 60, 66)}
        for k in range(3):
            pal[10 + k] = cyan[k]
            pal[13 + k] = violet[k]
        frames.append(c.finish(pal, 30))
    return frames


# --- 7. WHALE SONG (ultra-rare): a quiet far-off seascape... and now and then a great whale
#     swims slowly past, far behind the glass. The whale is its own sprite (Backdrop.cs moves it).
WHALE_FRAMES = 6
WHALE_W, WHALE_H = 210, 92
def whale_song_scenery():
    c = Canvas(79)
    for (sx, sw, sh) in ((120, 120, 74), (470, 150, 96), (640, 90, 52)):   # far seamounts
        for x in range(sx - sw, sx + sw):
            u = (x - sx) / sw
            top = sh * max(0.0, 1 - abs(u) ** 1.6) + 3 * math.sin(x * 0.11)
            c.column(x, 0, max(1, top), 1)
    x = 0
    while x < W:
        c.mound(x + c.rnd.randint(0, 30), c.rnd.randint(28, 50), c.rnd.randint(8, 16), 2)
        x += c.rnd.randint(50, 90)
    for _ in range(9):
        c.tuft(c.rnd.randint(0, W - 1), c.rnd.randint(3, 6), c.rnd.randint(16, 34), 2)
    pal = {1: (20, 52, 56), 2: (26, 58, 58), 3: (42, 76, 70)}
    return c.finish(pal, 60)


def whale_frames():
    """A humpback, side on, facing right: long pectoral fin, knobbly head, throat grooves.
    Frames sweep the tail flukes up and down (the body follows a little)."""
    out = []
    L = WHALE_W - 8
    body, belly, dark, fin = (24, 54, 62), (36, 70, 76), (14, 34, 42), (30, 62, 70)
    for f in range(WHALE_FRAMES):
        ph = math.sin(f / WHALE_FRAMES * math.pi * 2)
        im = np.zeros((WHALE_H, WHALE_W, 4), np.uint8)
        cy = 40

        def P(x, y, col):
            x, y = int(round(x)), int(round(y))
            if 0 <= x < WHALE_W and 0 <= y < WHALE_H:
                im[y, x] = col + (255,)

        def yoff(u):                                     # the tail end bends with the stroke
            return ph * 9 * max(0.0, 1 - u / 0.45) ** 2
        for xi in range(int(L * 0.1), L):
            u = xi / L                                    # 0 tail .. 1 nose
            if u < 0.13:
                half = 3.0                                # the tail stock
            elif u < 0.5:
                t_ = (u - 0.13) / 0.37
                half = 3 + 20 * t_ * t_ * (3 - 2 * t_)    # swells into the body
            elif u < 0.8:
                half = 23 + 1.5 * math.sin((u - 0.5) / 0.3 * math.pi)
            else:
                half = max(5.0, 23.5 * math.sqrt(max(0.0, 1 - ((u - 0.8) / 0.205) ** 2)))   # big round head
            top_extra = 2.5 if 0.25 < u < 0.33 else 0     # the little dorsal hump
            yc = cy + yoff(u) - 2 * (u - 0.5)
            for yy in range(int(yc - half - top_extra), int(yc + half) + 1):
                v = (yy - yc) / max(half, 1)
                P(xi + 4, yy, belly if v > 0.35 else body)
            if u > 0.55:                                  # throat grooves under the jaw
                for g in range(3):
                    if (xi + g) % 2 == 0:
                        P(xi + 4, yc + half * (0.55 + g * 0.15), dark)
        for xi in range(int(L * 0.66), int(L * 0.95), 6):  # knobs on the head
            u = xi / L
            hh = 23.5 * math.sqrt(max(0.0, 1 - ((u - 0.8) / 0.205) ** 2)) if u > 0.8 else 23
            P(xi + 4, cy - hh - 2 * (u - 0.5) + 2, dark)
        ex, ey = L * 0.9 + 4, cy + 1                      # eye and mouth line
        P(ex, ey, dark); P(ex + 1, ey, dark)
        for xi in range(int(L * 0.8), L):
            P(xi + 4, cy + 4 + (xi - L * 0.8) * 0.06, dark)
        # long pectoral fin, sweeping back and down, gently moving
        fx, fy = L * 0.72 + 4, cy + 8
        ang = 0.55 + 0.12 * math.sin(f / WHALE_FRAMES * math.pi * 2 + 1.2)
        for t in range(62):
            w_ = 5 * (1 - t / 62) + 1
            px, py = fx - math.cos(ang) * t, fy + math.sin(ang) * t * 0.75
            for d in range(int(-w_), int(w_) + 1):
                P(px + d * 0.3, py + d, fin)
            if t % 8 == 3:
                P(px, py - w_, dark)                      # the knobbly leading edge
        # tail flukes
        tx, ty = L * 0.1 + 4, cy + yoff(0.1) + 0.8
        spread = 1 - 0.35 * abs(ph)
        for t in range(28):
            for sgn in (-1, 1):
                fyy = ty + sgn * t * 0.85 * spread + ph * t * 0.35
                fxx = tx - t * 0.5 - (t / 28) ** 2 * 7
                for d in range(0, int(6 * (1 - t / 28)) + 2):
                    P(fxx + d, fyy, body)
        out.append(im)
    return out


ANIMATED = [("vents", volcanic_vents, 8), ("glowgrotto", glow_grotto, 5)]


# ------------------------------------------------------------------ shop pictures
def _frame(im, edge, glow):
    h, w = im.shape[:2]
    for x in range(w):
        for y in range(h):
            if min(x, y, w - 1 - x, h - 1 - y) == 0:
                im[y, x] = edge
    out = np.zeros((h + 2, w + 2, 4), np.uint8)
    for x in range(w + 2):
        for y in range(h + 2):
            if (x in (0, w + 1)) != (y in (0, h + 1)):
                out[y, x] = glow
    out[1:h + 1, 1:w + 1] = im
    return out


def _water(w, h, top, deep, steps=4):
    im = np.zeros((h, w, 4), np.uint8)
    for y in range(h):
        for x in range(w):
            v = y / (h - 1)
            q = min(steps - 1, max(0, int(v * steps + (BAYER[y % 4][x % 4] - 0.5) * 0.9)))
            im[y, x] = lerp(top, deep, q / (steps - 1)) + (255,)
    return im


def _shafts(im, col, k, every=7, lean=0.5):
    h, w = im.shape[:2]
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            if ((x + y * lean) % every) < 1.6 and BAYER[y % 4][x % 4] < 0.8 - y / h:
                im[y, x, :3] = lerp(tuple(int(v) for v in im[y, x, :3]), col, k)


def _sand(im, col):
    h, w = im.shape[:2]
    for x in range(w):
        top = h - 3 - int(1.2 + math.sin(x * 0.5))
        for y in range(max(0, top), h):
            im[y, x] = col + (255,)


def backdrop_picture(img, w, h, top, deep, sand, edge, glow):
    """The backdrop scaled into a little tank: water, the scenery (brightened so it reads), sand."""
    im = _water(w, h, top, deep)
    sw = int(w * 1.0)
    small = Image.fromarray(img).resize((sw, max(1, int(img.shape[0] * sw / W))), Image.NEAREST)
    s = np.array(small)
    sh = s.shape[0]
    y0 = h - 3 - sh
    for y in range(max(0, -y0), sh):
        for x in range(sw):
            if s[y, x, 3] > 0 and 0 <= y0 + y < h:
                c = tuple(int(min(255, v * 2.3 + 16)) for v in s[y, x, :3])
                im[y0 + y, x] = c + (255,)
    _sand(im, sand)
    return _frame(im, edge, glow)


def lighting_picture(mood, w, h):
    if mood == "goldenhour":
        im = _water(w, h, (250, 176, 104), (70, 48, 70), 5)
        _shafts(im, (255, 214, 150), 0.5, 6, 0.8)
        sx, sy = int(w * 0.78), 2
        for dx in range(-3, 4):
            for dy in range(-2, 3):
                if dx * dx + dy * dy * 2 <= (4 if w < 40 else 9) and 0 <= sy + dy < h and 0 <= sx + dx < w:
                    im[sy + dy, sx + dx] = (255, 244, 200, 255)
        _sand(im, (150, 108, 80))
        return _frame(im, (255, 210, 150, 255), (255, 150, 90, 130))
    if mood == "moonlight":
        im = _water(w, h, (60, 96, 150), (10, 18, 46), 5)
        _shafts(im, (190, 214, 255), 0.35, 8, 0.4)
        mx, my = int(w * 0.25), 3 if w > 40 else 2
        r = 4 if w > 40 else 2
        for dx in range(-r, r + 1):
            for dy in range(-r, r + 1):
                if dx * dx + dy * dy <= r * r and 0 <= my + dy < h:
                    shade = (dx + r * 0.5) ** 2 + dy * dy <= r * r * 0.7   # crescent
                    im[my + dy, mx + dx] = (60, 96, 150, 255) if shade else (236, 242, 255, 255)
        rng = np.random.RandomState(3)
        for _ in range(max(3, w * h // 120)):
            x, y = rng.randint(1, w - 1), rng.randint(h // 3, h - 4)
            im[y, x] = (170, 200, 255, 255)
        _sand(im, (52, 64, 96))
        return _frame(im, (200, 220, 255, 255), (110, 140, 255, 120))
    if mood == "deepsea":
        im = _water(w, h, (24, 70, 104), (2, 8, 20), 5)
        _shafts(im, (90, 160, 200), 0.22, 9, 0.3)
        rng = np.random.RandomState(9)
        for _ in range(max(4, w * h // 70)):                   # glowing plankton specks
            x, y = rng.randint(1, w - 1), rng.randint(h // 3, h - 3)
            im[y, x] = (110, 240, 230, 255) if rng.rand() < 0.7 else (170, 140, 255, 255)
        _sand(im, (14, 30, 40))
        return _frame(im, (90, 200, 220, 255), (40, 110, 200, 130))
    if mood == "tropicsun":                                   # bright "PS2" daylight (SunnyLook)
        im = _water(w, h, (70, 225, 240), (10, 92, 190), 5)
        _shafts(im, (225, 255, 250), 0.6, 6, 0.5)
        for x in range(w):
            im[0, x] = (250, 255, 255, 255)
            if BAYER[1][x % 4] < 0.6: im[1, x] = (200, 250, 255, 255)
        sx, sy = int(w * 0.66), 1
        r = 4 if w > 40 else 2
        for dx in range(-r - 2, r + 3):
            for dy in range(-r, r + 1):
                if 0 <= sy + dy < h and 0 <= sx + dx < w:
                    dd = dx * dx + dy * dy * 2
                    if dd <= r * r: im[sy + dy, sx + dx] = (255, 255, 236, 255)
                    elif dd <= (r + 2) * (r + 2) and BAYER[dy % 4][dx % 4] < 0.5: im[sy + dy, sx + dx] = (210, 250, 250, 255)
        _sand(im, (236, 214, 166))
        hgt = len(im)
        for x in range(1, w - 1, 3):                           # caustic glints on the sand
            im[hgt - 2, x] = (255, 250, 225, 255)
        return _frame(im, (240, 255, 255, 255), (120, 230, 255, 130))
    # livesky: split in four, morning / noon / evening / night
    im = np.zeros((h, w, 4), np.uint8)
    cols = [((250, 200, 150), (60, 110, 120)), ((120, 210, 230), (24, 90, 110)),
            ((250, 150, 100), (80, 50, 80)), ((40, 70, 130), (8, 14, 40))]
    for i, (a, b) in enumerate(cols):
        q = _water(w, h, a, b, 4)
        x0, x1 = i * w // 4, (i + 1) * w // 4
        im[:, x0:x1] = q[:, x0:x1]
    for i in range(4):
        cx = i * w // 4 + w // 8
        cy = [5, 2, 5, 3][i] * h // 18
        col = (255, 244, 200) if i < 3 else (236, 242, 255)
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                if abs(dx) + abs(dy) < 2 and 0 <= cy + dy < h:
                    im[cy + dy, cx + dx] = col + (255,)
    _sand(im, (90, 90, 80))
    return _frame(im, (230, 230, 255, 255), (170, 170, 255, 120))


BACKDROP_FRAMES = {
    "coralwall": ((70, 160, 170), (14, 50, 64), (176, 150, 120), (220, 170, 180, 255), (255, 130, 150, 120)),
    "shipwreck": ((60, 140, 140), (10, 40, 48), (150, 130, 100), (210, 180, 130, 255), (180, 140, 90, 120)),
    "kelpforest": ((80, 170, 140), (12, 54, 50), (140, 130, 90), (170, 220, 140, 255), (100, 200, 120, 120)),
    "seacave": ((50, 110, 130), (6, 22, 34), (90, 100, 100), (150, 200, 210, 255), (80, 160, 200, 120)),
    "vents": ((60, 110, 110), (10, 26, 30), (60, 50, 50), (255, 160, 100, 255), (255, 110, 60, 130)),     # rare
    "glowgrotto": ((40, 90, 110), (4, 14, 26), (50, 60, 70), (150, 240, 230, 255), (140, 110, 255, 130)),
    "whalesong": ((70, 140, 170), (8, 30, 50), (120, 120, 110), (220, 230, 255, 255), (150, 170, 255, 140)),
}


if __name__ == "__main__":
    os.makedirs(FX, exist_ok=True)
    for key, fn in BACKDROPS:
        img = fn()
        Image.fromarray(img).save(os.path.join(DEPTH, "backdrop_" + key + ".png"))
        top, deep, sand, edge, glow = BACKDROP_FRAMES[key]
        Image.fromarray(backdrop_picture(img, 24, 16, top, deep, sand, edge, glow)).save(os.path.join(UI, "fx_" + key + ".png"))
        Image.fromarray(backdrop_picture(img, 62, 38, top, deep, sand, edge, glow)).save(os.path.join(FX, key + "_art.png"))
    for key, fn, fps in ANIMATED:
        frames = fn()
        for i, img in enumerate(frames):
            Image.fromarray(img).save(os.path.join(DEPTH, "backdrop_" + key + "_f" + str(i) + ".png"))
        top, deep, sand, edge, glow = BACKDROP_FRAMES[key]
        Image.fromarray(backdrop_picture(frames[0], 24, 16, top, deep, sand, edge, glow)).save(os.path.join(UI, "fx_" + key + ".png"))
        Image.fromarray(backdrop_picture(frames[0], 62, 38, top, deep, sand, edge, glow)).save(os.path.join(FX, key + "_art.png"))
    # whale song: the scenery, the whale's frames, and pictures with the whale passing
    scen = whale_song_scenery()
    Image.fromarray(scen).save(os.path.join(DEPTH, "backdrop_whalesong.png"))
    whales = whale_frames()
    for i, wimg in enumerate(whales):
        Image.fromarray(wimg).save(os.path.join(FX, "whale_f" + str(i) + ".png"))
    pic = scen.copy()
    wsmall = whales[0]
    pic_im = Image.fromarray(pic)
    pic_im.alpha_composite(Image.fromarray(wsmall), (220, 8))
    pic = np.array(pic_im)
    top, deep, sand, edge, glow = BACKDROP_FRAMES["whalesong"]
    Image.fromarray(backdrop_picture(pic, 24, 16, top, deep, sand, edge, glow)).save(os.path.join(UI, "fx_whalesong.png"))
    Image.fromarray(backdrop_picture(pic, 62, 38, top, deep, sand, edge, glow)).save(os.path.join(FX, "whalesong_art.png"))
    for mood in ("goldenhour", "moonlight", "deepsea", "livesky", "tropicsun"):
        Image.fromarray(lighting_picture(mood, 24, 16)).save(os.path.join(UI, "fx_" + mood + ".png"))
        Image.fromarray(lighting_picture(mood, 62, 38)).save(os.path.join(FX, mood + "_art.png"))
    print("effects art written")
