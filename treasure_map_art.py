"""The EXPLORER'S MAP as a real underwater treasure map (2026-12-15): a big aged-parchment sea chart
you drag around with a finger. Depth is drawn as ink washes - pale teal shallows by the home island
in the top-left, down through blue to deep indigo in the trench bottom-right - with contour lines,
rhumb lines from a compass rose, a lat/long grid, burnt edges and doodles (a little ship, a sea
serpent, a whale, fish). The places themselves are separate little pictures laid on top by the game
(ExplorerMapUI), so adding a place = one more picture here + one line in DiveChart.

    python treasure_map_art.py       (then Unity: FINPALS > Build Expeditions)

  Resources/Dive/treasure_map.png      the chart, 840x480 UI px (1680x960 file px, 2 per UI px)
  Resources/Dive/map_spot_<id>.png     a picture for each place, 24x22 art px -> 48x44 UI px
                                       (home, 0 kelp .. 7 falls)
  Resources/Dive/map_cloud.png         an ink-drawn cloud over places you haven't charted (56x36 art px)
  Resources/Dive/map_x.png             the red X of a hidden entrance (12x12 art px)
  Resources/Dive/map_ring.png          a soft round glow drawn under each place (32x32 art px)
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw

import hd_pipeline
import olive_items_art as oi
import pixel_painter as pp
import satchel_art as sa
from pixel_painter import INK, RAMPS, WHITE, Painter
import expedition_art as ea                                   # shared ramps (shroomblue, bronze, crystal2...)

ROOT = os.path.dirname(os.path.abspath(__file__))
DIVE = "Assets/Resources/Dive/"
written = []
W, H = 840, 480
BAYER = ea.BAYER

# where each place sits on the chart (UI px) - mirrored in DiveChart.Spots (C#)
SPOTS = {"home": (78, 70), 0: (190, 120), 1: (330, 190), 4: (540, 110), 2: (430, 330), 3: (668, 404), 5: (170, 330), 6: (590, 250), 7: (750, 196)}
PATHS = [("home", 0), (0, 1), (0, 5), (1, 4), (1, 2), (2, 6), (6, 7), (2, 3), (4, 7)]


def save_png(arr, rel):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(arr.astype(np.uint8)).save(path)
    written.append(rel)


def noise(shape, scale, seed, octaves=4):
    """smooth value noise in 0..1"""
    rng = np.random.default_rng(seed)
    h, w = shape
    out = np.zeros(shape)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        s = max(2, int(scale / (2 ** o)))
        g = rng.random((h // s + 3, w // s + 3))
        im = Image.fromarray((g * 255).astype(np.uint8)).resize(((w // s + 3) * s, (h // s + 3) * s), Image.BICUBIC)
        a = np.array(im, float)[:h, :w] / 255
        out += a * amp; tot += amp; amp *= 0.5
    return out / tot


# ===================================================================================================== the chart
def chart():
    Y, X = np.mgrid[0:H, 0:W].astype(float) + 0.5
    n1 = noise((H, W), 160, 3)
    n2 = noise((H, W), 40, 4)
    # ---- parchment
    base = np.array([228, 206, 160], float)
    rgb = np.ones((H, W, 3)) * base
    rgb += ((n1 - 0.5) * 30 + (n2 - 0.5) * 12)[..., None] * np.array([1, 0.9, 0.7])
    for _ in range(14):                                                       # tea stains
        cx, cy, r = np.random.default_rng(_ + 40).uniform([0, 0, 20], [W, H, 70])
        d = np.hypot(X - cx, Y - cy) / r
        ring = np.exp(-((d - 1) * 6) ** 2) * 0.5 + np.clip(1 - d, 0, 1) * 0.12
        rgb -= ring[..., None] * np.array([26, 30, 34])

    # ---- depth: shallow by the home island (top-left), deep towards the bottom-right, a trench groove
    D = 0.05 + 0.75 * (X / W) * 0.55 + 0.75 * (Y / H) * 0.8 + (n1 - 0.5) * 0.35 + (n2 - 0.5) * 0.08
    tx = 668 + (Y - 404) * 0.35 + np.sin(Y * 0.03) * 14
    D += 0.35 * np.exp(-((X - tx) / 34) ** 2) * np.clip((Y - 220) / 140, 0, 1)
    D += 0.18 * np.exp(-((X - 170) ** 2 + (Y - 330) ** 2) / 3000)             # the grotto hollow
    island = (((X - 70) / 88) ** 2 + ((Y - 52) / 52) ** 2) * (1 + (n2 - 0.5) * 0.6) < 1
    island |= (((X - 300) / 40) ** 2 + ((Y - 40) / 18) ** 2) * (1 + (n2 - 0.5) * 0.8) < 1      # a little islet
    washes = [((120, 200, 184), 0.42), ((84, 178, 184), 0.52), ((60, 146, 182), 0.60), ((46, 112, 172), 0.68),
              ((38, 82, 152), 0.76), ((32, 56, 124), 0.82), ((26, 34, 90), 0.88)]
    edges = np.linspace(0.18, 1.18, len(washes))
    band = np.clip(np.searchsorted(edges, D), 0, len(washes) - 1)
    # inside each band, a soft dithered shade towards the next one (keeps the pixel-art texture)
    frac = np.clip((D - np.take(np.concatenate([[0.0], edges]), band)) / (edges[1] - edges[0]), 0, 1)
    shade = frac > (0.55 + BAYER[Y.astype(int) % 4, X.astype(int) % 4] * 0.45)
    for i, (col, a) in enumerate(washes):
        m = (band == i) & ~island
        rgb[m] = rgb[m] * (1 - a) + np.array(col) * a
        nxt = washes[min(i + 1, len(washes) - 1)]
        ms = m & shade
        rgb[ms] = rgb[ms] * 0.94 + np.array(nxt[0]) * 0.06
    ink = np.array([74, 52, 40], float)
    # contour lines where the band changes (dashed in the deep)
    cont = (band > np.roll(band, 1, 0)) | (band > np.roll(band, 1, 1)) | (band > np.roll(band, -1, 0)) | (band > np.roll(band, -1, 1))
    cont &= ~island
    dash = ((X.astype(int) + Y.astype(int)) // 3) % 2 == 0
    cont &= (band < 4) | dash
    rgb[cont] = rgb[cont] * 0.35 + np.array([230, 246, 236]) * 0.65 if False else rgb[cont] * 0.4 + ink * 0.6
    # the island: sand with a hatched shore line and an ink outline, a palm
    rgb[island] = np.array([232, 212, 168]) + ((n2[island] - 0.5) * 16)[..., None]
    shore = island & ~(np.roll(island, 2, 0) & np.roll(island, -2, 0) & np.roll(island, 2, 1) & np.roll(island, -2, 1))
    outline = island & ~(np.roll(island, 1, 0) & np.roll(island, -1, 0) & np.roll(island, 1, 1) & np.roll(island, -1, 1))
    rgb[shore] = rgb[shore] * 0.8 + np.array([150, 120, 80]) * 0.2
    rgb[outline] = ink
    surf = ~island & (np.roll(island, 4, 0) | np.roll(island, -4, 0) | np.roll(island, 4, 1) | np.roll(island, -4, 1)) & ((X.astype(int) // 2 + Y.astype(int) // 2) % 2 == 0)
    rgb[surf] = rgb[surf] * 0.7 + np.array([250, 250, 240]) * 0.3                # surf dots round the island

    img = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8))
    dr = ImageDraw.Draw(img)
    inkc = tuple(int(v) for v in ink)
    faint = (150, 126, 96)
    # lat/long grid (faint dashes)
    for gx in range(60, W, 120):
        for y in range(0, H, 6): dr.line([(gx, y), (gx, y + 2)], fill=faint)
    for gy in range(60, H, 120):
        for x in range(0, W, 6): dr.line([(x, gy), (x + 2, gy)], fill=faint)
    # rhumb lines from the compass rose
    cx, cy = 64, 404
    for k in range(16):
        a = k * math.pi / 8
        dr.line([(cx, cy), (cx + math.cos(a) * 900, cy + math.sin(a) * 900)], fill=(170, 140, 104) if k % 2 else (150, 118, 86))
    # compass rose
    for k in range(8):
        a = k * math.pi / 4 - math.pi / 2
        r = 34 if k % 2 == 0 else 20
        p1 = (cx + math.cos(a) * r, cy + math.sin(a) * r)
        l = (cx + math.cos(a - 0.4) * 7, cy + math.sin(a - 0.4) * 7); rr = (cx + math.cos(a + 0.4) * 7, cy + math.sin(a + 0.4) * 7)
        dr.polygon([p1, l, (cx, cy)], fill=(200, 70, 50) if k == 0 else (236, 220, 180), outline=inkc)
        dr.polygon([p1, rr, (cx, cy)], fill=(120, 30, 30) if k == 0 else (170, 140, 100), outline=inkc)
    dr.ellipse([cx - 12, cy - 12, cx + 12, cy + 12], outline=inkc)
    dr.ellipse([cx - 3, cy - 3, cx + 3, cy + 3], fill=(214, 160, 60), outline=inkc)
    # N
    dr.line([(cx - 3, cy - 52), (cx - 3, cy - 44), ], fill=inkc); dr.line([(cx + 3, cy - 52), (cx + 3, cy - 44)], fill=inkc); dr.line([(cx - 3, cy - 52), (cx + 3, cy - 44)], fill=inkc)

    # doodles: a little ship at the surface by the island
    sx, sy = 200, 34
    dr.polygon([(sx - 16, sy), (sx + 16, sy), (sx + 11, sy + 7), (sx - 11, sy + 7)], fill=(120, 80, 50), outline=inkc)
    dr.line([(sx, sy), (sx, sy - 22)], fill=inkc)
    dr.polygon([(sx + 1, sy - 21), (sx + 13, sy - 6), (sx + 1, sy - 6)], fill=(240, 232, 210), outline=inkc)
    dr.polygon([(sx - 1, sy - 18), (sx - 11, sy - 6), (sx - 1, sy - 6)], fill=(240, 232, 210), outline=inkc)
    for k in range(5): dr.arc([sx - 30 + k * 12, sy + 5, sx - 20 + k * 12, sy + 11], 180, 360, fill=inkc)
    # a sea serpent's humps
    bx, by = 330, 432
    for k in range(4):
        x0 = bx + k * 26
        dr.arc([x0, by - 14, x0 + 20, by + 10], 180, 360, fill=inkc, width=3)
        dr.arc([x0 + 2, by - 12, x0 + 18, by + 8], 180, 360, fill=(80, 130, 100), width=2)
    dr.ellipse([bx + 104, by - 20, bx + 122, by - 6], fill=(80, 130, 100), outline=inkc)
    dr.point([(bx + 117, by - 15)], fill=(20, 10, 10)); dr.line([(bx + 122, by - 12), (bx + 128, by - 10)], fill=(200, 60, 60))
    for k in range(3): dr.arc([bx - 12 + k * 52, by + 2, bx + 8 + k * 52, by + 10], 180, 360, fill=inkc)
    # a whale far out
    wx, wy = 760, 80
    dr.ellipse([wx - 30, wy - 12, wx + 24, wy + 12], fill=(90, 110, 140), outline=inkc)
    dr.polygon([(wx - 28, wy), (wx - 44, wy - 10), (wx - 42, wy + 8)], fill=(90, 110, 140), outline=inkc)
    dr.point([(wx + 14, wy - 3)], fill=(10, 10, 20))
    dr.line([(wx + 6, wy - 12), (wx + 2, wy - 22)], fill=(120, 160, 200)); dr.line([(wx + 6, wy - 12), (wx + 12, wy - 21)], fill=(120, 160, 200))
    # little fish doodles
    for fx, fy, f in ((280, 120, 1), (470, 220, -1), (620, 160, 1), (250, 260, -1), (720, 300, 1), (520, 400, -1), (130, 210, 1)):
        dr.ellipse([fx - 5, fy - 2, fx + 5, fy + 2], outline=inkc)
        dr.polygon([(fx - 5 * f, fy), (fx - 9 * f, fy - 3), (fx - 9 * f, fy + 3)], outline=inkc)
    # a kraken arm curling up out of the trench
    pts = [(796 - math.sin(t * 3) * 10 - t * 4, 470 - t * 50) for t in np.linspace(0, 1.2, 30)]
    for i in range(len(pts) - 1):
        w = int(6 - i * 0.18)
        dr.line([pts[i], pts[i + 1]], fill=(150, 60, 100), width=max(2, w + 2))
    for i in range(2, len(pts) - 3, 3):
        dr.ellipse([pts[i][0] - 1, pts[i][1] - 1, pts[i][0] + 1, pts[i][1] + 1], fill=(220, 170, 160))

    arr = np.array(img).astype(float)
    # burnt, darker edges + a torn border (alpha)
    edge = np.minimum(np.minimum(X, W - X), np.minimum(Y, H - Y))
    tear = 6 + noise((H, W), 24, 9) * 10
    burn = np.clip(1 - (edge - tear) / 26, 0, 1)
    arr = arr * (1 - burn[..., None] * 0.55) + np.array([110, 66, 34]) * burn[..., None] * 0.55
    alpha = np.where(edge < tear, 0, 255).astype(np.uint8)
    ring = (edge >= tear) & (edge < tear + 1.5)
    arr[ring] = np.array([70, 40, 24])
    out = np.dstack([np.clip(arr, 0, 255).astype(np.uint8), alpha])
    q = Image.fromarray(out[..., :3]).quantize(colors=72, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    out[..., :3] = np.array(q)
    return np.repeat(np.repeat(out, 2, 0), 2, 1)


# ===================================================================================================== the places
B = (0.08, 0.35, 0.75)


def spot_home():
    p = Painter(24, 22)
    p.ellipse("crystal2", 12, 12, 9, 8.5, dome=0.4)                   # a fishbowl
    p.poly("crystal2", [(6, 3.5), (18, 3.5), (17, 5.5), (7, 5.5)], lit=0.7)
    p.ellipse("blue", 12, 15, 8, 4.4, dome=0.5)
    p.ellipse("orange", 11, 13, 3, 2, dome=0.8)
    p.poly("orange", [(14, 13), (16.4, 11.4), (16.4, 14.6)], lit=0.6)
    sa.dot(p, 10, 12.6, 0.5, INK)
    p.ellipse("straw", 12, 20.4, 8, 1.4, dome=0.3)
    sa.shine(p, 7, 8, p.mat == "crystal2")
    return p.finish(bands=B)


def spot_kelp():
    p = Painter(24, 22)
    p.ellipse("straw", 12, 20, 10, 2, dome=0.3)
    for x0, sway, h in ((5, 1.4, 16), (10, -1.2, 19), (15, 1.0, 17), (19, -1.0, 13)):
        pts = [(x0 + math.sin(k * 1.1) * sway, 20 - h * k / 5) for k in range(6)]
        p.tube("green", pts, 1.1, 0.7)
    m = p.mat == "green"
    for x, y in ((6, 9), (11, 5), (15, 8)):
        sa.dot(p, x, y, 0.6, RAMPS["glow"][3], m)
    return p.finish(bands=B)


def spot_twilight():
    p = Painter(24, 22)
    p.ellipse("plum", 12, 20, 10, 2, dome=0.3)
    for pts, mat in (([(12, 20), (12, 12), (7, 6), (6, 2)], "magenta"), ([(12, 14), (17, 8), (18, 3)], "magenta"),
                     ([(9, 10), (4, 9)], "pink"), ([(15, 11), (21, 10)], "pink")):
        p.tube(mat, pts, 1.4, 0.8)
    for x, y in ((6, 2), (18, 3), (4, 9), (21, 10)):
        sa.dot(p, x, y, 0.9, RAMPS["glow"][3])
    return p.finish(bands=B)


def spot_abyss():
    p = Painter(24, 22)
    p.ellipse("plum", 12, 13, 8, 6, dome=0.6)                            # an anglerfish
    p.poly("plum", [(4, 13), (0.5, 9), (0.5, 17)], lit=0.5)
    p.tube("mauve", [(15, 8), (17, 3), (21, 4)], 0.6, 0.5)
    p.ellipse("glow", 21, 5.4, 2.2, 2.2, dome=0.3)
    m = p.mat == "plum"
    for x in range(10, 19, 2): p.mark(m & (np.abs(p.X - x) < 0.5) & (np.abs(p.Y - 16.4) < 1.2), color=WHITE)
    sa.dot(p, 15, 11, 1.0, RAMPS["glow"][3], m); sa.dot(p, 15, 11, 0.45, INK, m)
    return p.finish(bands=B)


def spot_trench():
    p = Painter(24, 22)
    p.poly("stone", [(1, 21), (2, 6), (8, 2), (11, 21)], lit=0.6)
    p.poly("stone", [(13, 21), (16, 3), (22, 6), (23, 21)], lit=0.45)
    p.mark((p.Y > 2) & (p.X > 9.5) & (p.X < 14.5) & (p.mat == ""), color=INK) if False else None
    p.ellipse("orange", 12, 19, 2.6, 1.6, dome=0.8)
    for k, y in enumerate((15, 11, 7)): sa.dot(p, 12 + (k % 2) * 0.8, y, 0.7, RAMPS["crystal2"][3])
    for x, y in ((4, 9), (19, 10)): sa.dot(p, x, y, 0.8, RAMPS["crystal2"][2])
    return p.finish(bands=B)


def spot_wreck():
    p = Painter(24, 22)
    p.poly("wood", [(1, 12), (23, 13), (20, 20), (4, 20)], lit=0.6)
    p.tube("wood", [(11, 13), (8, 2)], 0.8, 0.6)
    p.poly("cream", [(8.6, 3), (16, 9), (10, 10.6)], lit=0.7)
    m = p.mat == "wood"
    for x in (6, 11, 16): sa.dot(p, x, 15.6, 1.0, RAMPS["gold"][2], m)
    p.ellipse("straw", 12, 20.6, 11, 1.4, dome=0.3)
    return p.finish(bands=B)


def spot_grotto():
    p = Painter(24, 22)
    p.ellipse("plum", 12, 20, 11, 2, dome=0.3)
    for x, h, r, mat in ((8, 11, 6, "shroomblue"), (17, 7, 4, "shroompurp"), (13, 4, 2.4, "straw")):
        p.tube("cream", [(x, 20), (x, 20 - h)], 0.9, 0.8)
        p.ellipse(mat, x, 20 - h, r, r * 0.55, dome=0.85)
        p.mark((p.mat == mat) & (p.Y > 20 - h), color=RAMPS[mat][3])
    return p.finish(bands=B)


def spot_spirit():
    p = Painter(24, 22)
    p.ellipse("teal", 12, 19.6, 11, 2.2, dome=0.3)
    hw = lambda t: 4 + 1 * t + 2.4 * max(0.0, (t - 0.7) / 0.3) ** 2
    prof = [(12 - hw(t), 6 + 11 * t) for t in np.linspace(0, 1, 8)] + [(12 + hw(t), 6 + 11 * t) for t in np.linspace(1, 0, 8)]
    p.poly("bronze", prof, lit=0.75)
    p.ellipse("bronze", 12, 6.4, 4, 3, dome=0.8)
    p.ellipse("moss", 10, 4, 2.6, 1.3, dome=0.6); p.ellipse("moss", 14.4, 4.6, 2, 1.1, dome=0.6)
    p.mark((p.mat == "bronze") & (np.abs(p.Y - 13) < 0.5), color=RAMPS["orange"][2])
    for x in (3.4, 20.6):
        p.ellipse("spirit", x, 15, 1.8, 2.2, dome=0.8)
        sa.dot(p, x - 0.6, 14.6, 0.4, INK); sa.dot(p, x + 0.6, 14.6, 0.4, INK)
    return p.finish(bands=B)


def spot_falls():
    p = Painter(24, 22)
    p.poly("stone", [(1, 21), (3, 4), (9, 2), (9, 21)], lit=0.55)
    p.poly("stone", [(15, 21), (15, 3), (21, 4), (23, 21)], lit=0.45)
    p.poly("crystal2", [(9, 3), (15, 3), (15, 18), (9, 18)], lit=0.8)
    m = p.mat == "crystal2"
    p.mark(m & (np.sin(p.X * 2.2) > 0.5), color=RAMPS["crystal2"][3])
    p.ellipse("crystal2", 12, 19, 6, 2, dome=0.4)
    p.ellipse("shroompurp", 4.6, 6, 2, 1.1, dome=0.8); p.ellipse("shroomblue", 19.4, 8, 1.8, 1, dome=0.8)
    return p.finish(bands=B)


SPOT_ART = [("home", spot_home), ("0", spot_kelp), ("1", spot_twilight), ("2", spot_abyss), ("3", spot_trench),
            ("4", spot_wreck), ("5", spot_grotto), ("6", spot_spirit), ("7", spot_falls)]


def cloud():
    w, h = 56, 36
    p = Painter(w, h)
    for cx, cy, rx, ry in ((14, 22, 11, 9), (27, 16, 14, 12), (42, 21, 12, 10), (22, 27, 12, 7), (36, 28, 13, 6)):
        p.ellipse("cream", cx, cy, rx, ry, dome=0.5)
    img = p.finish(bands=B)
    m = img[..., 3] > 0
    Y, X = np.mgrid[0:h, 0:w]
    swirl = m & (np.sin((X + Y * 0.6) * 0.9) > 0.86)
    img[swirl, :3] = (150, 120, 90)
    return img


def x_mark():
    p = Painter(12, 12)
    p.line([(1.5, 1.5), (10.5, 10.5)], 1.3, color=(200, 40, 40))
    p.line([(10.5, 1.5), (1.5, 10.5)], 1.3, color=(200, 40, 40))
    return p.finish(bands=B)


def ring():
    return oi.halo(32, 32, 16, 16, 16, 16, (255, 255, 255), alphas=(16, 30, 46, 64, 84, 108, 136))


def main():
    save_png(chart(), DIVE + "treasure_map.png")
    for sid, f in SPOT_ART:
        save_png(pp.to_screen(f(), 4), DIVE + "map_spot_" + sid + ".png")
    save_png(pp.to_screen(cloud(), 4), DIVE + "map_cloud.png")
    save_png(pp.to_screen(x_mark(), 4), DIVE + "map_x.png")
    save_png(pp.to_screen(ring(), 4), DIVE + "map_ring.png")
    hd_pipeline.register_native(written)
    # preview: the chart at 1x with the places laid on top, like the game does
    ch = Image.open(os.path.join(ROOT, DIVE + "treasure_map.png")).resize((W, H), Image.NEAREST).convert("RGBA")
    dr = ImageDraw.Draw(ch)
    for a, b in PATHS:
        (x0, y0), (x1, y1) = SPOTS[a], SPOTS[b]
        n = int(math.hypot(x1 - x0, y1 - y0) / 6)
        for k in range(1, n):
            t = k / n
            x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            dr.rectangle([x - 1, y - 1, x, y], fill=(120, 50, 40))
    for sid, f in SPOT_ART:
        key = "home" if sid == "home" else int(sid)
        x, y = SPOTS[key]
        im = Image.fromarray(pp.to_screen(f(), 2))
        ch.alpha_composite(im, (int(x - im.width / 2), int(y - im.height / 2)))
    os.makedirs(os.path.join(ROOT, "mockups/expeditions"), exist_ok=True)
    ch.save(os.path.join(ROOT, "mockups/expeditions/treasure_map_preview.png"))
    print(len(written), "files")


if __name__ == "__main__":
    main()
