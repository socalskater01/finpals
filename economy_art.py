"""Pixel art for the earning features (treasure pot, sand treasure, golden bubbles, message
bottle, oyster bed prop, rating stars).

    python economy_art.py

World sprites (32 PPU) go to Assets/Resources/Economy/, UI icons to Assets/Resources/UI/.
The OYSTER BED is a normal shop prop: body frames at 7 angles x 3 states in
Assets/Art/Decor/OysterBed/ (same layout as the clam, via props_art.export) plus its icon.
"""
import os

import numpy as np

from prop_kit import EMPTY, ellipse, glow, grid, noise, render, save, tidy

OUT = "Assets/Resources/Economy/"
UI = "Assets/Resources/UI/"


def sprite(ids, pal, outline, name, folder=OUT):
    body, _ = render(ids, pal, outline)
    save(body, folder + name + ".png")
    return body


# =========================================================================== TIDE POT (idle shells)
def tide_pot():
    H, W = 32, 30
    (E, C0, C1, C2, C3, RIM, MOUTH, SH0, SH1, SH2, PK0, PK1, PE0, PE1, BAND) = range(15)
    pal = {C0: (236, 150, 98), C1: (206, 116, 72), C2: (162, 82, 54), C3: (116, 56, 44), RIM: (250, 188, 132),
           MOUTH: (44, 24, 30), SH0: (255, 244, 226), SH1: (240, 206, 170), SH2: (198, 150, 120),
           PK0: (255, 196, 200), PK1: (226, 140, 156), PE0: (255, 252, 255), PE1: (214, 196, 232), BAND: (90, 190, 200)}
    xs, ys = grid(H, W)
    CX = W / 2

    def base():
        ids = np.zeros((H, W), int)
        body = ellipse(xs, ys, CX, 20.5, 11.5, 10.5) & (ys <= 30)
        neck = (np.abs(xs + 0.5 - CX) <= 6.5) & (ys >= 7) & (ys <= 12)
        lip = (np.abs(xs + 0.5 - CX) <= 8.5) & (ys >= 5) & (ys <= 7)
        foot = (np.abs(xs + 0.5 - CX) <= 6.5) & (ys >= 29) & (ys <= 31)
        m = body | neck | lip | foot
        # round shading: light from the upper left
        d = np.hypot((xs + 0.5 - (CX - 4.5)) / 13.0, (ys + 0.5 - 15.5) / 15.0)   # rounded light from the upper left
        ids[m] = np.where(d < 0.38, C0, np.where(d < 0.78, C1, np.where(d < 1.12, C2, C3)))[m]
        ids[lip] = np.where((xs + 0.5 - CX)[lip] < 2, RIM, C1)
        ids[(ys == 7) & lip] = C2
        band = body & (np.abs(ys - 19) <= 1)
        ids[band] = BAND
        ids[band & (noise(xs, ys, 3) > 0.7)] = C3
        ids[band & ((xs % 4) == 1) & (ys == 19)] = RIM
        ids[(ys == 5) & (np.abs(xs + 0.5 - CX) <= 6.5)] = MOUTH
        return ids

    def shells(ids, level):
        # shells heaped in the mouth; level 1 = peeking, 2 = overflowing with a pearl on top
        heap_top = 4 if level == 1 else 0
        for (sx, sy, k) in ([(9, 4, 0), (15, 3, 1), (20, 4, 0)] if level == 1 else
                            [(7, 4, 0), (11, 2, 1), (16, 1, 0), (21, 3, 1), (13, 4, 0), (19, 5, 0), (4, 6, 1), (24, 6, 0)]):
            m = ellipse(xs, ys, sx + 0.5, sy + 1.5, 2.6, 2.0) & (ys >= heap_top) & (ys <= 6)
            ids[m] = PK0 if k else SH0
            ids[m & (ys >= sy + 2)] = PK1 if k else SH1
            ids[m & ((xs - sx) % 2 == 0) & (ys == sy + 1)] = SH2
        if level == 2:
            pm = ellipse(xs, ys, 14.5, 0.5, 2.2, 2.2) & (ys >= 0)
            ids[pm] = PE1
            ids[(xs == 13) & (ys == 0)] = PE0
        return ids

    for lvl in range(3):
        ids = base()
        if lvl:
            ids = shells(ids, lvl)
        sprite(ids, pal, (60, 28, 34), f"pot_{lvl}")
    save(glow(40, 30, (255, 220, 150), strength=(0, 30, 60, 100)), OUT + "pot_glow.png")


# =========================================================================== SAND TREASURE
def sand_treasure():
    H, W = 7, 18
    (E, S0, S1, S2, S3) = range(5)
    pal = {S0: (240, 222, 170), S1: (214, 190, 136), S2: (176, 150, 104), S3: (132, 110, 80)}
    xs, ys = grid(H, W)
    m = ellipse(xs, ys, W / 2, 7.5, 8.6, 6.4)
    ids = np.zeros((H, W), int)
    d = (xs + 0.5 - W / 2) / 9 + (ys - 3) / 5
    ids[m] = np.where(d < -0.4, S0, np.where(d < 0.25, S1, np.where(d < 0.8, S2, S3)))[m]
    ids[m & (noise(xs, ys, 5) > 0.86)] = S3
    ids[m & (noise(xs, ys, 8) > 0.92)] = S0
    sprite(ids, pal, (96, 78, 58), "mound")
    # glint: a gold-white 4-point star, 4 frames (grow, peak, shrink, off-ish)
    for f, arm in enumerate((1, 2, 3, 2)):
        im = np.zeros((9, 9, 4), np.uint8)
        im[4, 4] = (255, 255, 240, 255)
        for k in range(1, arm + 1):
            col = (255, 236, 150, 255) if k < arm else (255, 200, 90, 200)
            for (x, y) in ((4 + k, 4), (4 - k, 4), (4, 4 + k), (4, 4 - k)):
                im[y, x] = col
        if arm >= 3:
            for (x, y) in ((3, 3), (5, 3), (3, 5), (5, 5)):
                im[y, x] = (255, 236, 150, 140)
        save(im, OUT + f"glint_{f}.png")
    # dig puff: 3 frames of sand grains flying up
    for f in range(3):
        im = np.zeros((14, 20, 4), np.uint8)
        rng = np.random.default_rng(7)
        for i in range(14):
            ang = rng.uniform(0.3, 2.84)
            sp = rng.uniform(2.0, 6.0) * (f + 1) / 1.6
            x = int(round(10 + np.cos(ang) * sp))
            y = int(round(12 - np.sin(ang) * sp + f * f * 0.6))
            if 0 <= x < 20 and 0 <= y < 14:
                c = (214, 190, 136, 255) if i % 3 else (240, 222, 170, 255)
                if f == 2:
                    c = c[:3] + (150,)
                im[y, x] = c
        save(im, OUT + f"puff_{f}.png")


# =========================================================================== GOLDEN BUBBLES
def golden_bubble():
    n = 11
    xs, ys = grid(n, n)
    r = np.hypot(xs + 0.5 - n / 2, ys + 0.5 - n / 2)
    im = np.zeros((n, n, 4), np.uint8)
    ring = (r <= 5.2) & (r > 4.0)
    inner = r <= 4.0
    im[inner] = (255, 236, 170, 90)
    im[ring] = (255, 206, 90, 255)
    im[ring & ((xs + ys) > 11)] = (214, 150, 50, 255)
    im[ring & ((xs + ys) < 7)] = (255, 244, 190, 255)
    im[3, 3] = (255, 255, 255, 255); im[3, 4] = (255, 250, 220, 255); im[4, 3] = (255, 250, 220, 255)
    save(im, OUT + "gbubble.png")
    for f, rad in enumerate((5.5, 6.5)):
        m = 15
        gx, gy = grid(m, m)
        rr = np.hypot(gx + 0.5 - m / 2, gy + 0.5 - m / 2)
        ang = np.arctan2(gy + 0.5 - m / 2, gx + 0.5 - m / 2)
        im = np.zeros((m, m, 4), np.uint8)
        dash = (np.abs(rr - rad) < 0.7) & ((np.floor((ang + np.pi) / (np.pi / 4)) % 2) == 0)
        im[dash] = (255, 226, 130, 255 if f == 0 else 150)
        save(im, OUT + f"gpop_{f}.png")


# =========================================================================== MESSAGE IN A BOTTLE
def bottle():
    H, W = 13, 26
    (E, G0, G1, G2, G3, CORK, CORK2, PAP, PAP2, HL) = range(10)
    pal = {G0: (150, 230, 190), G1: (92, 190, 150), G2: (58, 140, 118), G3: (36, 96, 88), CORK: (196, 140, 86),
           CORK2: (150, 100, 62), PAP: (250, 238, 206), PAP2: (214, 192, 150), HL: (235, 255, 245)}
    xs, ys = grid(H, W)
    body = ellipse(xs, ys, 9.5, 6.5, 9.0, 5.4)
    neck = (xs >= 17) & (xs <= 21) & (np.abs(ys + 0.5 - 6.5) <= 2.4)
    cork = (xs >= 22) & (xs <= 24) & (np.abs(ys + 0.5 - 6.5) <= 2.0)
    for f in range(2):
        ids = np.zeros((H, W), int)
        m = body | neck
        d = (ys - 6.5) / 6
        ids[m] = np.where(d < -0.45, G0, np.where(d < 0.2, G1, np.where(d < 0.6, G2, G3)))[m]
        ids[cork] = CORK
        ids[cork & (xs == 24)] = CORK2
        paper = (xs >= 4) & (xs <= 14) & (np.abs(ys + 0.5 - 6.8) <= 1.6)
        ids[paper] = PAP
        ids[paper & ((xs == 4) | (xs == 14) | (ys == 8))] = PAP2
        ids[paper & (ys == 6) & (xs % 3 == 0)] = PAP2           # writing
        ids[(ys == 3) & (xs >= 4) & (xs <= 12)] = HL
        if f == 1:
            ids[(ys == 3) & (xs >= 13) & (xs <= 15)] = HL
            ids[(ys == 4) & (xs == 18)] = HL
        sprite(ids, pal, (24, 60, 58), f"bottle_{f}")


# =========================================================================== UI ICONS
def ui_icons():
    star = ["....#....", "....#....", "...###...", "#########", ".#######.", "..#####..", "..##.##..", ".##...##.", ".#.....#."]
    for name, fill, edge in (("star_on", (255, 214, 92), (198, 132, 40)), ("star_off", (40, 70, 92), (84, 132, 160))):
        im = np.zeros((9, 9, 4), np.uint8)
        a = np.array([[c == "#" for c in row] for row in star])
        inner = a.copy()
        inner[1:, :] &= a[:-1, :]; inner[:-1, :] &= a[1:, :]; inner[:, 1:] &= a[:, :-1]; inner[:, :-1] &= a[:, 1:]
        im[a] = edge + (255,)
        im[inner] = fill + (255,)
        if name == "star_on":
            im[3, 3] = im[3, 4] = (255, 246, 200, 255)
        save(im, UI + name + ".png")
    # bottle note icon for the quest chip (13 x 8)
    note = np.zeros((8, 13, 4), np.uint8)
    body = ["..########...", ".##########..", "############.", "############.", ".##########..", "..########..."]
    for y, row in enumerate(body):
        for x, c in enumerate(row):
            if c == "#":
                note[y + 1, x] = (92, 190, 150, 255)
    note[3:5, 3:9] = (250, 238, 206, 255)
    note[2, 3:9] = (235, 255, 245, 255)
    note[3:5, 12] = (196, 140, 86, 255)
    save(note, UI + "note.png")
    # level badge (shell-shaped ribbon is overkill): a small up-arrow, 7 x 7
    up = ["...#...", "..###..", ".#####.", "#######", "..###..", "..###..", "..###.."]
    im = np.zeros((7, 7, 4), np.uint8)
    for y, row in enumerate(up):
        for x, c in enumerate(row):
            if c == "#":
                im[y, x] = (120, 232, 200, 255)
    save(im, UI + "level_up.png")


# =========================================================================== OYSTER BED (shop prop)
def oyster_bed():
    import props_art
    H, W = 38, 56
    (E, R0, R1, R2, R3, O0, O1, O2, O3, NA0, NA1, NA2, P0, P1, P2, WEED, WEED2) = range(17)
    pal = {R0: (150, 150, 160), R1: (112, 112, 128), R2: (80, 80, 98), R3: (56, 54, 72),
           O0: (204, 190, 168), O1: (164, 148, 128), O2: (124, 108, 96), O3: (86, 74, 70),
           NA0: (236, 240, 255), NA1: (196, 210, 238), NA2: (150, 168, 210),
           P0: (255, 255, 255), P1: (246, 232, 250), P2: (196, 178, 220), WEED: (84, 168, 110), WEED2: (54, 120, 84)}
    xs, ys = grid(H, W)

    def shade(ids, m, cx, cy, rx, ry, c0, c1, c2, c3):
        d = (xs + 0.5 - cx) / rx * 0.6 + (ys + 0.5 - cy) / ry
        ids[m] = np.where(d < -0.5, c0, np.where(d < 0.1, c1, np.where(d < 0.6, c2, c3)))[m]

    def closed_oyster(ids, cx, cy, rx, ry):
        m = ellipse(xs, ys, cx, cy, rx, ry)
        shade(ids, m, cx, cy, rx, ry, O0, O1, O2, O3)
        ridge = m & (np.abs(((xs + ys * 0.5 + cx) % 4) - 2) < 0.6)
        ids[ridge & (ids == O1)] = O2
        ids[m & (np.abs(ys + 0.5 - cy) < 0.6)] = O3                       # the seam
        return m

    def state(s):
        ids = np.zeros((H, W), int)
        rock = ellipse(xs, ys, 28, 36, 26.5, 10.5) & (ys <= 37)
        shade(ids, rock, 28, 34, 26, 10, R0, R1, R2, R3)
        ids[rock & (noise(xs, ys, 2) > 0.9)] = R3
        # seaweed tufts
        for bx in (6, 49):
            for k in range(3):
                x0 = bx + k * 2 - 2
                for y in range(24 + k * 2, 30):
                    xx = int(round(x0 + np.sin(y * 0.7 + k) * 0.8))
                    if 0 <= xx < W:
                        ids[y, xx] = WEED if (y + k) % 3 else WEED2
        closed_oyster(ids, 11, 27, 7.5, 4.2)
        closed_oyster(ids, 45, 27.5, 7.0, 4.0)
        # the big open oyster in the middle: bottom shell bowl + lifted top shell
        bowl = ellipse(xs, ys, 28, 25, 12.5, 6.0) & (ys >= 23)
        shade(ids, bowl, 28, 27, 12, 6, O0, O1, O2, O3)
        nacre = ellipse(xs, ys, 28, 24.2, 10.0, 3.6) & (ys >= 22)
        ids[nacre] = NA1
        ids[nacre & (ys <= 23)] = NA2
        ids[nacre & ((xs + ys) % 5 == 0)] = NA0
        lid = ellipse(xs, ys, 28.5, 14.5, 12.5, 6.2) & (ys <= 20)
        shade(ids, lid, 28, 13, 12, 6, O0, O1, O2, O3)
        ids[lid & (np.abs(((xs * 0.8 + ys) % 4) - 2) < 0.5) & (ids == O1)] = O2
        inner = ellipse(xs, ys, 28.5, 17.6, 10.5, 2.4) & (ys >= 17)
        ids[inner] = NA2
        if s >= 1:                                                         # the pearl
            r = 1.8 if s == 1 else 3.6
            py = 23.2 - (0 if s == 1 else 1.4)
            pm = ellipse(xs, ys, 28.5, py, r, r)
            ids[pm] = P1
            ids[pm & (ys + 0.5 > py + r * 0.4)] = P2
            hx, hy = int(28.5 - r * 0.45), int(py - r * 0.45)
            ids[hy, hx] = P0
            if s == 2:
                ids[hy, hx + 1] = P0
                ids[hy + 1, hx] = P0
        return ids

    states = [state(0), state(1), state(2)]
    props_art.export("oysters", "OysterBed", states, pal, (40, 34, 46), art_state=2,
                     anchors={"pearl": (28, 22)})
    save(glow(30, 24, (255, 236, 255), falloff=0.44), "Assets/Art/Decor/OysterBed/oysters_glow.png")
    return props_art.META


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    tide_pot()
    sand_treasure()
    golden_bubble()
    bottle()
    ui_icons()
    meta = oyster_bed()
    print("economy art written; oyster meta:", meta.get("oysters", {}).get("canvas"), meta.get("oysters", {}).get("anchors"))
