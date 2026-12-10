"""Art for the CARE / ALIVE / EVENTS update (pixel art, 32 PPU).

  Assets/Resources/Olive/        OLIVE the octopus shopkeeper (travelling merchant): walk/idle/wave + 2x portrait
  Assets/Resources/Food/         special foods in the water: worm_*, brine_*, wafer_0, gold_0..3
  Assets/Resources/UI/           food_<kind>.png tray icons, food_jar.png, olive_* shop icons
  Assets/Resources/Care/         request bubbles (req_*), party hat, shrimp frames, plants, toys
  Assets/Art/Care/               big shop pictures (64 x 40)
  Assets/Art/Decor/Seasonal/     seasonal decorations (snowman, blossom tree, beach pail, pumpkin)

Run from the project root:  python care_art.py
"""
import math
import os

import numpy as np
from PIL import Image

import cosmetics_art as ca

RES = "Assets/Resources/"
BAYER = ca.BAYER


def save(im, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(im).save(path)


def canvas(w, h):
    return np.zeros((h, w, 4), np.uint8)


def put(im, x, y, c):
    x, y = int(round(x)), int(round(y))
    if 0 <= y < im.shape[0] and 0 <= x < im.shape[1]:
        im[y, x] = c if len(c) == 4 else tuple(c) + (255,)


def disc(im, cx, cy, rx, ry, c, only_empty=False):
    h, w = im.shape[:2]
    for y in range(h):
        for x in range(w):
            if ((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 <= 1.0:
                if not only_empty or im[y, x, 3] == 0:
                    im[y, x] = tuple(c) + (255,) if len(c) == 3 else c


def outline(im, col):
    h, w = im.shape[:2]
    out = im.copy()
    for y in range(h):
        for x in range(w):
            if im[y, x, 3]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                xx, yy = x + dx, y + dy
                if 0 <= xx < w and 0 <= yy < h and im[yy, xx, 3] > 128:
                    out[y, x] = tuple(col) + (255,)
                    break
    return out


def rows(r, pal):
    return ca.from_rows(r, {k: (tuple(v) + (255,) if len(v) == 3 else v) for k, v in pal.items()})


def scale2(im):
    return np.repeat(np.repeat(im, 2, axis=0), 2, axis=1)


# =========================================================================== OLIVE the octopus shopkeeper
OW, OH = 44, 44
O_PAL = {"m0": (130, 222, 180), "m1": (84, 190, 150), "m2": (52, 146, 120), "m3": (32, 100, 88),
         "ew": (255, 250, 236), "ep": (22, 26, 30), "suc": (196, 246, 220), "cheek": (255, 160, 170),
         "hat": (246, 206, 110), "hat2": (214, 164, 70), "band": (96, 170, 90), "pot": (214, 116, 70), "pot2": (162, 78, 50),
         "leaf": (110, 210, 90), "leaf2": (60, 150, 70), "flower": (255, 150, 200)}
O_OUT = (20, 56, 50)


def olive(state, k):
    im = canvas(OW, OH)
    P = O_PAL
    cx, head_cy = 20.0, 18.0
    # ---- arms (6), crawling: alternate pairs reach and pull
    for i in range(6):
        s = (i - 2.5) / 2.5
        x0, y0 = cx + s * 5.5, 25.0
        if state == "walk":
            ph = (k + i) % 4
            reach = [0.0, 0.6, 1.0, 0.4][ph]
        else:
            reach = 0.3 + 0.2 * math.sin(k * math.pi + i)
        length = 13
        for step in range(length * 3):
            t = step / (length * 3)
            x = x0 + s * (4 + reach * 5) * math.sin(t * 1.5) + (1.2 * reach * t if s > 0 else -1.2 * reach * t)
            y = y0 + t * (OH - 1 - y0) - (2.5 * reach * math.sin(t * math.pi) if state == "walk" else 0)
            if t > 0.8:                                          # tips curl outward
                x += s * (t - 0.8) * 10
                y -= (t - 0.8) * 6
            rr = 2.3 * (1 - t) + 0.6
            disc(im, x, y, rr, rr, P["m2"] if abs(s) > 0.7 else P["m1"], only_empty=True)
            if step % 7 == 4 and t < 0.8:
                put(im, x, y + rr * 0.6, P["suc"])
    # ---- the arm that holds a potted plant up (right side; waves on "wave")
    lift = [0, 3][k] if state == "wave" else 0
    for step in range(30):
        t = step / 30
        x = cx + 7 + t * 9
        y = 24 - t * (10 + lift) + math.sin(t * 3) * 1.5
        disc(im, x, y, 1.9 * (1 - t) + 0.9, 1.9 * (1 - t) + 0.9, P["m1"], only_empty=True)
    px, py = cx + 16, 12 - lift                                 # pot on the arm tip
    for y in range(int(py), int(py) + 5):
        for x in range(int(px) - 3 + (y - int(py)) // 3, int(px) + 4 - (y - int(py)) // 3):
            put(im, x, y, P["pot"] if x < px + 1 else P["pot2"])
    for x in range(int(px) - 4, int(px) + 5):
        put(im, x, py, P["pot2"])
    for dx, dy, c in ((-2, -2, "leaf"), (-1, -3, "leaf2"), (0, -4, "leaf"), (1, -3, "leaf"), (2, -2, "leaf2"), (0, -5, "flower"), (-3, -3, "leaf2"), (3, -3, "leaf")):
        put(im, px + dx, py + dy, P[c])
    # ---- head (mantle)
    breathe = 0.4 if (state == "idle" and k) else 0.0
    h = canvas(OW, OH)
    for y in range(OH):
        for x in range(OW):
            v = ((x + 0.5 - cx) / (8.6 + breathe)) ** 2 + ((y + 0.5 - head_cy) / (9.0 + breathe)) ** 2
            if v <= 1:
                sh = (x + 0.5 - cx) / 9 * 0.45 + (y + 0.5 - head_cy) / 9
                c = P["m0"] if sh < -0.5 else P["m1"] if sh < 0.15 else P["m2"] if sh < 0.65 else P["m3"]
                h[y, x] = c + (255,)
    mask = h[:, :, 3] > 0
    im[mask] = h[mask]
    # eyes + cheeks + smile
    ey = int(head_cy + 2)
    for ex in (int(cx - 5), int(cx + 2)):
        if state == "idle" and k == 1:
            put(im, ex, ey, P["m3"]); put(im, ex + 1, ey, P["m3"]); put(im, ex + 2, ey, P["m3"])
        else:
            for dy in (-1, 0, 1):
                for dx in (0, 1, 2):
                    put(im, ex + dx, ey + dy, P["ew"])
            put(im, ex + 2, ey, P["ep"]); put(im, ex + 1, ey, P["ep"]); put(im, ex + 2, ey - 1, P["ep"])
        put(im, ex - 1 if ex < cx else ex + 3, ey + 2, P["cheek"])
    for dx in (-1, 0, 1):
        put(im, cx + dx, ey + 3 + (1 if dx == 0 else 0), P["m3"])
    # ---- straw sun hat with a sprout
    for y in range(OH):
        for x in range(OW):
            if ((x + 0.5 - cx) / 13.0) ** 2 + ((y + 0.5 - (head_cy - 6.5)) / 2.2) ** 2 <= 1:
                put(im, x, y, P["hat"] if (x + y) % 3 else P["hat2"])
            if ((x + 0.5 - cx) / 6.5) ** 2 + ((y + 0.5 - (head_cy - 9.5)) / 3.6) ** 2 <= 1 and y < head_cy - 7:
                put(im, x, y, P["hat"] if (x * 2 + y) % 3 else P["hat2"])
    for x in range(int(cx - 6), int(cx + 7)):
        put(im, x, head_cy - 7, P["band"])
    sway = (1 if k else 0) if state == "walk" else 0
    for dy in range(4):
        put(im, cx + 1 + (sway if dy > 1 else 0), head_cy - 13 - dy, P["leaf2"])
    put(im, cx + sway, head_cy - 17, P["leaf"]); put(im, cx - 1 + sway, head_cy - 16, P["leaf"])
    put(im, cx + 2 + sway, head_cy - 17, P["leaf"]); put(im, cx + 3 + sway, head_cy - 18, P["leaf"])
    return outline(im, O_OUT)


def olive_all():
    d = RES + "Olive/"
    for k in range(4):
        save(olive("walk", k), d + "walk_%d.png" % k)
    for k in range(2):
        save(olive("idle", k), d + "idle_%d.png" % k)
        save(olive("wave", k), d + "wave_%d.png" % k)
        save(scale2(olive("idle", k)), d + "portrait_idle_%d.png" % k)
        save(scale2(olive("wave", k)), d + "portrait_wave_%d.png" % k)


# =========================================================================== FOODS
RED, RED2 = (220, 60, 70), (150, 30, 50)
GOLD, GOLD2, GOLD3 = (255, 224, 110), (230, 170, 50), (255, 250, 210)


def foods():
    d = RES + "Food/"
    save(rows(["RR.R.", ".RR.R"], {"R": RED}), d + "worm_0.png")
    save(rows([".R.RR", "R.RR."], {"R": RED}), d + "worm_1.png")
    save(rows(["Pp", "pP"], {"P": (255, 170, 180), "p": (230, 120, 140)}), d + "brine_0.png")
    save(rows(["pP", "Pp"], {"P": (255, 170, 180), "p": (230, 120, 140)}), d + "brine_1.png")
    save(rows([".GGG.", "GgGgG", "GGgGG", ".GGG."], {"G": (110, 180, 90), "g": (70, 130, 60)}), d + "wafer_0.png")
    for i in range(4):                                       # golden flake: recolour the yellow flake's tumble
        p = d + "flake_yellow_%d.png" % i
        if not os.path.exists(p):
            continue
        a = np.array(Image.open(p).convert("RGBA")).astype(float)
        lum = a[:, :, :3].mean(axis=2) / 255.0
        out = a.copy()
        for y in range(a.shape[0]):
            for x in range(a.shape[1]):
                if a[y, x, 3] > 0:
                    l = lum[y, x]
                    c = GOLD3 if l > 0.85 else GOLD if l > 0.6 else GOLD2
                    out[y, x, :3] = c
        save(out.astype(np.uint8), d + "gold_%d.png" % i)
    # tray icons 12x12
    ui = RES + "UI/"
    icons = {
        "flakes": (["............", "....YYY.....", "...YyYYY....", "...YYYy.....", "....YY..rr..", "........rRr.",
                    "..gg....rrR.", ".gGgg....r..", ".ggGg.......", "..gg........", "............", "............"],
                   {"Y": (255, 220, 90), "y": (220, 170, 50), "r": (230, 90, 80), "R": (170, 50, 50), "g": (120, 200, 100), "G": (80, 150, 70)}),
        "worm": (["............", "............", "..RR....RR..", ".R..R..R..R.", ".R...RR...R.", "R..........R", "............",
                  "...RR.......", "..R..R..R...", ".R....RR....", "............", "............"], {"R": RED}),
        "brine": (["............", "..pP....Pp..", "..Pp....pP..", "............", ".....Pp.....", ".....pP.....", "..Pp........",
                   "..pP...pP...", ".......Pp...", "............", "............", "............"], {"P": (255, 170, 180), "p": (230, 120, 140)}),
        "wafer": (["............", "............", "...GGGGGG...", "..GgGGgGGG..", ".GGGgGGGgGG.", ".GgGGGgGGGG.", ".GGGGgGGgGG.", "..GGgGGGGG..",
                   "...GGGGGG...", "............", "............", "............"], {"G": (110, 180, 90), "g": (70, 130, 60)}),
        "golden": (["............", ".....W......", "....YWY.....", "...YYYYY....", "..YYyYYYY...", "...YYYyY....", "....YYY..W..",
                    ".....Y..WWW.", ".........W..", "............", "............", "............"], {"Y": GOLD, "y": GOLD2, "W": GOLD3}),
    }
    for name, (r, pal) in icons.items():
        save(outline(rows(r, pal), (30, 30, 46)), ui + "food_" + name + ".png")
    jar = ["....ssssss....", "...sSSSSSSs...", "...ssssssss...", "..GGGGGGGGGG..", ".G..........G.", ".G.YY..rr...G.",
           ".G.Yy.rRr.g.G.", ".G..YY.rr.g.G.", ".G...gg.....G.", ".G..gGg..YY.G.", ".G...g...Yy.G.", ".G..........G.",
           "..GGGGGGGGGG..", ".............."]
    save(outline(rows(jar, {"s": (200, 140, 90), "S": (240, 190, 130), "G": (190, 230, 240), "Y": (255, 220, 90), "y": (220, 170, 50),
                            "r": (230, 90, 80), "R": (170, 50, 50), "g": (120, 200, 100)}), (30, 40, 60)), ui + "food_jar.png")


# =========================================================================== PLANTS (4 growth stages x 2 sway frames)
PW, PH = 26, 40
PLANTS = {
    "fern": dict(name="Sea Fern", c=[(150, 230, 110), (96, 190, 90), (56, 140, 70)], out=(24, 62, 38), heights=[6, 14, 24, 34]),
    "coral": dict(name="Coral Bloom", c=[(255, 170, 190), (236, 110, 150), (180, 70, 110)], out=(80, 26, 50), heights=[5, 11, 18, 26]),
    "kelp": dict(name="Glow Kelp", c=[(170, 255, 240), (90, 220, 210), (50, 150, 160)], out=(16, 60, 70), heights=[8, 16, 26, 36]),
}


def plant(kind, stage, frame):
    p = PLANTS[kind]
    im = canvas(PW, PH)
    c0, c1, c2 = p["c"]
    H = p["heights"][stage]
    base = PH - 1
    sway = (1 if frame else -1) * (0.5 + stage * 0.35)
    if kind == "fern":
        for stem in ([0] if stage < 2 else [-3, 0, 3]):
            hh = H if stem == 0 else int(H * 0.75)
            for y in range(hh):
                t = y / max(1, hh)
                x = PW / 2 + stem + sway * t * t + stem * t * 0.6
                put(im, x, base - y, c2)
                if y > 2 and y % 2 == 0:                       # leaflets, shorter near the tip
                    ln = max(1, int((1 - t) * 4) + 1)
                    for k in range(1, ln + 1):
                        put(im, x - k, base - y - k * 0.4, c1 if k < ln else c0)
                        put(im, x + k, base - y - k * 0.4, c1 if k < ln else c0)
    elif kind == "coral":
        def branch(x, y, ang, length, depth):
            for s in range(int(length)):
                x += math.sin(ang) * 1.0
                y -= math.cos(ang) * 1.0
                disc(im, x, y, 1.1, 1.1, c1)
            if depth > 0 and length > 3:
                branch(x, y, ang - 0.55 + sway * 0.05, length * 0.65, depth - 1)
                branch(x, y, ang + 0.5 + sway * 0.05, length * 0.6, depth - 1)
            else:
                disc(im, x, y - 0.5, 1.4, 1.4, c0)
                if stage == 3:
                    put(im, x, y - 2, (255, 250, 200))
        branch(PW / 2, base + 1, sway * 0.05, H * 0.45, min(stage + 1, 3))
        for y in range(base - 1, base + 1):
            for x in range(int(PW / 2) - 3, int(PW / 2) + 4):
                put(im, x, y, c2)
    else:  # kelp: two wavy ribbons with glowing beads
        for rib, off in ((0, -2), (1, 2)):
            if stage == 0 and rib:
                continue
            hh = H if rib == 0 else int(H * 0.8)
            for y in range(hh):
                t = y / max(1, hh)
                x = PW / 2 + off + math.sin(y * 0.35 + rib * 2 + frame * 0.9) * (1 + t * 2) + sway * t
                put(im, x, base - y, c1)
                put(im, x + 1, base - y, c2 if (y // 3) % 2 else c1)
                if y % 6 == 3 and stage >= 2:
                    put(im, x - 1, base - y, c0)
                    put(im, x + 2, base - y - 1, (240, 255, 250))
    # sand mound
    for x in range(int(PW / 2) - 4, int(PW / 2) + 5):
        if im[base, x, 3] == 0:
            put(im, x, base, (196, 170, 120))
    return outline(im, p["out"])


def plants():
    d = RES + "Care/"
    for kind, p in PLANTS.items():
        for st in range(4):
            for f in range(2):
                save(plant(kind, st, f), d + "plant_%s_%d_%d.png" % (kind, st, f))
        save(plant(kind, 3, 0), RES + "UI/olive_plant_%s.png" % kind)
        save(shop_pic(plant(kind, 3, 0), p["c"][0]), "Assets/Art/Care/plant_%s_art.png" % kind)
    # plant food bottle icon
    pf = ["...cc...", "...CC...", "..gggg..", ".gGGGGg.", ".gGllGg.", ".gGlLGg.", ".gGGGGg.", ".gGGGGg.", "..gggg.."]
    save(outline(rows(pf, {"c": (200, 120, 80), "C": (240, 160, 110), "g": (120, 200, 120), "G": (170, 240, 160), "l": (255, 255, 200), "L": (90, 170, 90)}), (30, 60, 40)),
         RES + "UI/olive_plantfood.png")


# =========================================================================== TOYS + SHRIMP
def toys():
    d = RES + "Care/"
    hoop = canvas(24, 30)
    for a in range(0, 360, 3):                               # the ring
        r = math.radians(a)
        x, y = 12 + math.cos(r) * 9, 10 + math.sin(r) * 9
        col = (255, 120, 120) if (a // 30) % 2 else (255, 240, 240)
        put(hoop, x, y, col); put(hoop, x + 0.5 * math.cos(r), y + 0.5 * math.sin(r), col)
    for y in range(19, 29):                                  # the post
        put(hoop, 11, y, (200, 200, 210)); put(hoop, 12, y, (150, 150, 165))
    for x in range(7, 17):
        put(hoop, x, 29, (120, 120, 135))
    hoop = outline(hoop, (40, 30, 50))
    save(hoop, d + "toy_hoop.png")
    ball = rows(["..rrWW...", ".rrrWWbb.", "rrrrWbbbb", "rrrWWbbbb", "yyyWWWbbb", "yyyyWWggg", "yyyyWgggg", ".yyyWggg.", "..yyWgg.."],
                {"r": (240, 80, 80), "W": (255, 255, 255), "b": (90, 150, 240), "y": (255, 220, 80), "g": (110, 210, 120)})
    ball = outline(ball, (40, 30, 50))
    save(ball, d + "toy_ball.png")
    save(hoop, RES + "UI/olive_toy_hoop.png"); save(ball, RES + "UI/olive_toy_ball.png")
    save(shop_pic(hoop, (255, 160, 160)), "Assets/Art/Care/toy_hoop_art.png")
    save(shop_pic(ball, (140, 190, 255)), "Assets/Art/Care/toy_ball_art.png")
    # cleaner shrimp, facing right: 4 walk frames + 2 picking frames
    S = {"o": (255, 140, 110), "O": (255, 200, 170), "w": (255, 250, 245), "e": (20, 20, 30), "l": (230, 110, 90)}
    walk = [
        ["...........", "..ww.......", "...wwOOOo..", ".wOOoOOOOoe", "..OoOOOOOO.", "...l.l.l...", "..l.l.l.l.."],
        ["...........", "..ww.......", "...wwOOOo..", ".wOOoOOOOoe", "..OoOOOOOO.", "..l.l.l....", "...l.l.l..."],
    ]
    frames = [walk[0], walk[1], walk[0], walk[1]]
    for i, f in enumerate(frames):
        f = [r.ljust(11, ".") for r in f]
        save(outline(rows(f, S), (70, 26, 30)), d + "shrimp_walk_%d.png" % i)
    pick = [["...........", "...........", "..ww.......", "...wwOOOo..", ".wOOoOOOOo.", "..OoOOOOOOe", "...l.l.ll.."],
            ["...........", "...........", "..ww.......", "...wwOOOo..", ".wOOoOOOOo.", "..OoOOOOOO.", "...l.l.l.le"]]
    for i, f in enumerate(pick):
        save(outline(rows(f, S), (70, 26, 30)), d + "shrimp_pick_%d.png" % i)
    big = scale2(outline(rows(walk[0], S), (70, 26, 30)))
    save(outline(rows(walk[0], S), (70, 26, 30)), RES + "UI/olive_shrimp.png")
    save(shop_pic(big, (255, 170, 150)), "Assets/Art/Care/shrimp_art.png")


def shop_pic(spr, edge):
    w, h = 62, 38
    im = ca._water(w, h)
    sh, sw = spr.shape[:2]
    if sh > h - 4:
        spr = spr[sh - (h - 4):, :]
        sh = spr.shape[0]
    for x in range(w):                                       # sand
        for y in range(h - 6, h):
            if BAYER[y % 4][x % 4] < 0.7:
                im[y, x] = (186, 160, 110, 255)
    ca._paste(im, spr, (w - sw) // 2, h - 3 - sh)
    edge = tuple(edge) + (255,)
    return ca._frame(im, edge, edge[:3] + (130,))


# =========================================================================== REQUESTS, PARTY HAT
def requests():
    d = RES + "Care/"
    cloud = ["...oooooooo...", ".ooWWWWWWWWoo.", "oWWWWWWWWWWWWo", "oWWWWWWWWWWWWo", "oWWWWWWWWWWWWo", "oWWWWWWWWWWWWo",
             "oWWWWWWWWWWWWo", ".ooWWWWWWWWoo.", "...oooooooo...", "..oo..........", ".oWo..........", "..o..........."]
    icons = {
        "food": ["..YYY.", ".YyYYY", ".YYYy.", "r.YY..", "rR....", ".r...."],
        "pet": [".r.r..", "rrrrr.", "rrrrr.", ".rrr..", "..r...", "......"],
        "play": ["..rWb.", ".rrWbb", "yyWWgg", "yyyWgg", ".yyWg.", "......"],
        "worm": ["......", "RR..RR", "..RR..", "......", ".RR.R.", "R..R.."],
        "brine": ["Pp..Pp", "pP..pP", "......", "..Pp..", "..pP..", "......"],
        "wafer": [".GGGG.", "GgGGgG", "GGgGGG", "GgGGgG", ".GGGG.", "......"],
        "flakes": ["..YYY.", ".YyYY.", "..YY..", "......", ".rr...", "rRr..."],
    }
    pal = {"o": (40, 60, 100), "W": (255, 255, 255), "Y": (255, 210, 80), "y": (220, 160, 40), "r": (240, 70, 110), "R": (200, 50, 60),
           "b": (90, 150, 240), "g": (110, 210, 120), "P": (255, 160, 175), "p": (220, 110, 130), "G": (110, 180, 90)}
    for name, ic in icons.items():
        im = rows(cloud, pal)
        icim = rows(ic, {k: v for k, v in pal.items() if k not in ("o",)})
        for y in range(6):
            for x in range(6):
                if icim[y, x, 3]:
                    im[1 + y, 4 + x] = icim[y, x]
        save(im, d + "req_%s.png" % name)
    hat = ["...W...", "...y...", "..yry..", "..ryr..", ".yryry.", ".ryryr.", "yryryry", "bbbbbbb"]
    save(outline(rows(hat, {"W": (255, 255, 255), "y": (255, 220, 90), "r": (240, 90, 140), "b": (120, 200, 255)}), (50, 30, 60)), d + "party_hat.png")
    save(rows(["W"], {"W": (255, 255, 255)}), d + "confetti.png")


# =========================================================================== SEASONAL DECORATIONS
def seasonal():
    d = "Assets/Art/Decor/Seasonal/"
    # snowman
    sm = canvas(26, 34)
    disc(sm, 13, 26, 8, 7, (245, 250, 255)); disc(sm, 13, 15, 6, 5.5, (245, 250, 255)); disc(sm, 13, 7, 4.5, 4.2, (245, 250, 255))
    for y in range(34):
        for x in range(26):
            if sm[y, x, 3] and x > 15 and BAYER[y % 4][x % 4] < 0.5:
                sm[y, x] = (200, 215, 235, 255)
    for x, y in ((11, 6), (15, 6)):
        put(sm, x, y, (30, 30, 40))
    put(sm, 13, 8, (255, 140, 40)); put(sm, 14, 8, (255, 140, 40)); put(sm, 15, 8, (230, 110, 30))
    for y in (13, 16, 19):
        put(sm, 13, y, (60, 60, 80))
    for x in range(8, 19):
        put(sm, x, 11, (220, 60, 70))
    put(sm, 17, 12, (220, 60, 70)); put(sm, 17, 13, (180, 40, 50))
    for x in range(9, 18):                                   # top hat
        put(sm, x, 3, (40, 40, 60))
    for y in range(0, 3):
        for x in range(10, 17):
            put(sm, x, y, (40, 40, 60))
    sm = outline(sm, (60, 80, 110))
    # blossom tree
    bt = canvas(30, 36)
    for y in range(16, 36):
        w = 1 + (35 - y) // 12
        for x in range(15 - w, 15 + w + 1):
            put(bt, x, y, (130, 86, 60) if x < 15 else (100, 64, 46))
    for (cx, cy, r) in ((15, 10, 8), (8, 14, 6), (22, 14, 6), (11, 6, 5), (19, 6, 5)):
        for y in range(36):
            for x in range(30):
                if ((x + 0.5 - cx) / r) ** 2 + ((y + 0.5 - cy) / r) ** 2 <= 1:
                    bt[y, x] = ((255, 190, 215) if BAYER[y % 4][x % 4] < 0.6 else (240, 150, 190)) + (255,)
    for x, y in ((9, 9), (20, 8), (14, 13), (6, 15), (24, 15), (16, 4)):
        put(bt, x, y, (255, 250, 250))
    bt = outline(bt, (110, 50, 80))
    # beach pail with spade
    bp = rows([".........gg.", "........gg..", ".......gg...", "..bbbbbbbb..", ".bBBBBBBBBb.", ".bBBBBBBBBb.", ".bBWWWWWWBb.", ".bBBBBBBBBb.",
               "..bBBBBBBb..", "..bBBBBBBb..", "..bbbbbbbb..", "sssssssssss."],
              {"g": (110, 200, 120), "b": (40, 110, 200), "B": (80, 160, 240), "W": (255, 255, 255), "s": (230, 200, 140)})
    bp = outline(scale2(bp), (20, 40, 80))
    # pumpkin lantern
    pk = canvas(24, 20)
    for cx in (8, 12, 16):
        disc(pk, cx, 12, 5, 7, (240, 140, 40))
    for y in range(20):
        for x in range(24):
            if pk[y, x, 3] and x in (10, 14):
                pk[y, x] = (200, 100, 30, 255)
    for x, y in ((8, 10), (9, 10), (15, 10), (16, 10), (9, 14), (10, 15), (11, 15), (12, 15), (13, 15), (14, 14)):
        put(pk, x, y, (255, 240, 120))
    for y in range(2, 6):
        put(pk, 12, y, (90, 140, 60))
    pk = outline(pk, (90, 40, 20))
    for name, im, edge in (("snowman", sm, (200, 230, 255)), ("blossom", bt, (255, 180, 210)), ("pail", bp, (130, 190, 255)), ("pumpkin", pk, (255, 170, 80))):
        save(im, d + name + ".png")
        save(im, RES + "UI/season_" + name + ".png")
        save(shop_pic(im, edge), "Assets/Art/Care/season_%s_art.png" % name)


if __name__ == "__main__":
    import sys
    if "--1x" not in sys.argv:
        raise SystemExit("care art is HD now: run olive_hd_art.py, care_hd_art.py, request_bubbles_art.py, toys_hd_art.py (and hd_pipeline.py for the food icons). Use --1x to redraw the old 32-PPU originals.")
    olive_all()
    foods()
    plants()
    toys()
    requests()
    seasonal()
    print("care art written")
