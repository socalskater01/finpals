"""Generate the art for five tank props (pixel art, 32 PPU).

    python props_art.py

For each prop, in Assets/Art/Decor/<Name>/:
  <name>_a{angle}_s{state}.png      body at 7 angles (-30..+30, 10 degree steps) x animation states
  <name>_fx_a{angle}_s{state}.png   overlay layer (glints / eyes / crystals / lava) lined up with the body
  <name>.png                        shop picture (default angle, cropped)
  <name>_glow.png                   soft additive glow
and Assets/Resources/UI/deco_<name>.png (small shop icon). Shared particle sprites go to
Assets/Art/Decor/Shared/. Anchor points (bubble spouts, crystal tips...) are written to
props_meta.json for the Unity setup.

  CHEST    3 states: closed / lid ajar / open (gold heap)       overlay: gold glints
  HELMET   1 state                                              overlay: eyes in the porthole
  CLAM     3 states: closed / half open / open (pearl)          overlay: pearl
  CRYSTAL  1 state                                              overlay: the crystals (shimmer shader)
  VOLCANO  1 state                                              overlay: lava (flow shader)
"""
import json
import math
import os
import random

import numpy as np

from prop_kit import (EMPTY, canvas_for, compose, crop, ellipse, glow, grid, noise, render, rotate_ids,
                      save, trim_ids)

ANGLES = list(range(-30, 31, 10))     # 7 steps; index 3 = upright
MAXDEG = 30
META = {}


def export(name, folder, states, pal, outline, overlay=None, dim=None, art_state=0, anchors=None):
    d = f"Assets/Art/Decor/{folder}/"
    os.makedirs(d, exist_ok=True)
    h, w = states[0].shape
    CW, CH = canvas_for(h, w, MAXDEG)
    for ai, ang in enumerate(ANGLES):
        for si, st in enumerate(states):
            body, over = render(rotate_ids(st, ang, CW, CH), pal, outline, overlay, dim)
            save(body, d + f"{name}_a{ai}_s{si}.png")
            if overlay:
                save(over, d + f"{name}_fx_a{ai}_s{si}.png")
            if ang == 0 and si == art_state:
                save(crop(compose(body, over)), d + f"{name}.png")
    # small shop icon, fitted into 26 x 18
    t = trim_ids(states[art_state])
    s = min(24 / t.shape[1], 17 / t.shape[0])
    ib, io = render(rotate_ids(t, 0, 26, 18, scale=s), pal, outline, overlay, dim)
    save(compose(ib, io), f"Assets/Resources/UI/deco_{name}.png")
    # anchors in local units (sprite centre = prop origin, y up)
    META[name] = {
        "folder": folder, "states": len(states), "angles": len(ANGLES), "overlay": bool(overlay),
        "canvas": [CW, CH], "map": [w, h],
        "anchors": {k: [(x + 0.5 - w / 2) / 32.0, -(y + 0.5 - h / 2) / 32.0] for k, (x, y) in (anchors or {}).items()},
    }
    return d


# =========================================================================== TREASURE CHEST
def chest():
    H, W = 40, 40
    (E, WL, WM, WD, WLN, GL, GM, GD, KEY, INN, CL, CM, CD, GR, GB, GLINT, WIN) = range(17)
    pal = {WL: (168, 104, 58), WM: (132, 78, 42), WD: (92, 52, 32), WLN: (70, 38, 24), GL: (255, 226, 120),
           GM: (226, 170, 60), GD: (164, 110, 36), KEY: (40, 22, 16), INN: (34, 20, 18), CL: (255, 238, 140),
           CM: (240, 190, 60), CD: (186, 124, 30), GR: (230, 60, 70), GB: (80, 170, 255), GLINT: (255, 250, 210),
           WIN: (78, 44, 28)}
    xs, ys = grid(H, W)

    def base(ids):
        box = (xs >= 4) & (xs <= 35) & (ys >= 26) & (ys <= 38)
        ids[box] = WM
        ids[box & (xs <= 9)] = WL
        ids[box & (xs >= 32)] = WD
        ids[box & ((ys == 30) | (ys == 34))] = WLN
        ids[box & (ys == 38)] = GD
        ids[box & (ys == 26)] = GM
        for bx in (8, 29):                                       # gold straps
            ids[box & (xs == bx)] = GL; ids[box & (xs == bx + 1)] = GM; ids[box & (xs == bx + 2)] = GD
        plate = (xs >= 18) & (xs <= 21) & (ys >= 26) & (ys <= 29)
        ids[plate] = GM; ids[plate & (xs == 18)] = GL
        ids[(xs >= 19) & (xs <= 20) & (ys >= 27) & (ys <= 28)] = KEY

    def lid(ids, top):                                            # closed lid, `top` = its first row
        rows = {0: (8, 31), 1: (6, 33), 2: (5, 34)}
        for y in range(top, top + 11):
            x0, x1 = rows.get(y - top, (4, 35))
            m = (ys == y) & (xs >= x0) & (xs <= x1)
            ids[m] = WL if y - top < 3 else WM
            ids[m & (xs >= 32)] = WD
            if y - top == 5: ids[m] = WLN
            if y - top == 10: ids[m] = GM
            for bx in (8, 29):
                ids[m & (xs == bx)] = GL; ids[m & (xs == bx + 1)] = GM; ids[m & (xs == bx + 2)] = GD
        plate = (xs >= 18) & (xs <= 21) & (ys >= top + 8) & (ys <= top + 10)
        ids[plate] = GM; ids[plate & (xs == 18)] = GL

    closed = np.zeros((H, W), int); lid(closed, 15); base(closed)

    ajar = np.zeros((H, W), int); lid(ajar, 12)
    gap = (xs >= 5) & (xs <= 34) & (ys >= 23) & (ys <= 25)
    ajar[gap] = INN
    ajar[gap & (ys == 25)] = CM
    ajar[gap & (ys == 25) & (noise(xs, ys, 3) > 0.6)] = GLINT
    ajar[gap & (ys == 24) & (noise(xs, ys, 5) > 0.85)] = CD
    base(ajar)

    op = np.zeros((H, W), int)
    panel = (xs >= 6) & (xs <= 33) & (ys >= 8) & (ys <= 24)       # the lid swung back: its inside face
    panel &= ~(((xs <= 7) | (xs >= 32)) & (ys == 8))
    op[panel] = WIN
    op[panel & ((ys == 8) | (xs == 6) | (xs == 33))] = GD
    op[panel & (ys == 9) & (xs > 6) & (xs < 33)] = GM
    op[panel & ((ys == 14) | (ys == 19))] = WLN
    heap = ellipse(xs, ys, 20, 27, 14.5, 7.5) & (ys <= 26)
    op[heap] = CM
    n = noise(xs, ys, 11)
    op[heap & (n > 0.72)] = CL
    op[heap & (n < 0.18)] = CD
    op[heap & (ys >= 19) & (ys <= 20)] = CL
    op[heap & (n > 0.9)] = GLINT
    for (gx, gy, c) in ((12, 23, GR), (25, 21, GB), (30, 24, GR)):
        op[(np.abs(xs - gx) <= 1) & (ys == gy)] = c; op[(xs == gx) & (np.abs(ys - gy) <= 1)] = c
    base(op)
    op[(xs >= 18) & (xs <= 21) & (ys >= 26) & (ys <= 29)] = GM

    return export("chest", "Chest", [closed, ajar, op], pal, (40, 22, 16),
                  overlay={GLINT: (255, 255, 230)}, dim={GLINT: pal[CL]}, art_state=2,
                  anchors={"lid": (20, 23), "gold": (20, 22)})


# =========================================================================== DIVER'S HELMET
def helmet():
    H, W = 42, 38
    (E, B0, B1, B2, B3, B4, GLD, GLL, BOLT, VERD, EYE, SPEC) = range(12)
    pal = {B0: (255, 236, 170), B1: (236, 190, 100), B2: (196, 142, 62), B3: (150, 98, 40), B4: (104, 64, 30),
           GLD: (22, 44, 52), GLL: (130, 190, 200), BOLT: (90, 56, 28), VERD: (92, 170, 140), EYE: (22, 44, 52),
           SPEC: (255, 255, 240)}
    xs, ys = grid(H, W)
    ids = np.zeros((H, W), int)
    cx, cy, r = 19, 18, 13.5

    def brass(mask, nxy=None):
        if nxy is None:
            nx, ny = (xs + 0.5 - cx) / r, (ys + 0.5 - cy) / r
        else:
            nx, ny = nxy
        nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1))
        sh = -0.55 * nx - 0.65 * ny + 0.5 * nz
        c = np.where(sh > 0.75, B0, np.where(sh > 0.35, B1, np.where(sh > -0.05, B2, np.where(sh > -0.45, B3, B4))))
        ids[mask] = c[mask]

    # collar / breastplate
    for y in range(29, 42):
        half = 13 + (y - 29) * 0.42
        m = (ys == y) & (np.abs(xs + 0.5 - 19) <= half)
        ids[m] = B2
        ids[m & (xs < 19 - half * 0.45)] = B1
        ids[m & (xs > 19 + half * 0.5)] = B3
        if y == 41: ids[m] = B4
        if y == 32: ids[m & ((xs % 4) == 1)] = BOLT
    ids[(ys >= 28) & (ys <= 29) & (np.abs(xs + 0.5 - 19) <= 10)] = B3        # neck ring
    ids[(ys == 28) & (np.abs(xs + 0.5 - 19) <= 10)] = B2
    # side ports (behind the dome edge)
    for sx in (5, 33):
        m = ellipse(xs, ys, sx + 0.5, 19, 3.6, 4.0)
        brass(m, ((xs + 0.5 - sx) / 3.6 * 0.6 - 0.2, (ys + 0.5 - 19) / 4.0))
        ids[ellipse(xs, ys, sx + 0.5, 19, 1.6, 2.0)] = GLD
    # dome
    dome = ellipse(xs, ys, cx, cy, r, r)
    brass(dome)
    ids[ellipse(xs, ys, 13, 10, 1.6, 1.3)] = SPEC
    # valve on top
    ids[(xs >= 17) & (xs <= 20) & (ys >= 3) & (ys <= 5)] = B3
    ids[(xs >= 16) & (xs <= 21) & (ys >= 1) & (ys <= 2)] = B1
    ids[(xs == 16) & (ys >= 1) & (ys <= 2)] = B0
    ids[(xs == 21) & (ys >= 1) & (ys <= 2)] = B3
    # front porthole: brass ring, bolts, dark glass with a reflection, eyes waiting inside
    ring = ellipse(xs, ys, cx, cy + 1, 8.6, 8.6)
    glass = ellipse(xs, ys, cx, cy + 1, 6.4, 6.4)
    ids[ring & ~glass] = B1
    ids[ring & ~glass & (ys > cy + 3)] = B2
    for a in range(0, 360, 45):
        bx, by = cx - 0.5 + 7.5 * math.cos(math.radians(a)), cy + 0.5 + 7.5 * math.sin(math.radians(a))
        ids[(xs == round(bx)) & (ys == round(by))] = BOLT
    ids[glass] = GLD
    ids[glass & (((xs - (cx - 3)) + (ys - (cy - 2))) == 0) & (ys < cy + 1)] = GLL      # reflection streak
    ids[glass & (((xs - (cx - 1)) + (ys - (cy - 4))) == 0) & (ys < cy)] = GLL
    for (ex, ey) in ((14, 18), (21, 18)):                         # two glowing eyes, 3x2 each
        ids[(xs >= ex) & (xs <= ex + 2) & (ys >= ey) & (ys <= ey + 1)] = EYE
    # verdigris (old copper patina)
    brassy = np.isin(ids, [B1, B2, B3, B4])
    ids[brassy & (noise(xs, ys, 2) > 0.96)] = VERD
    ids[brassy & (noise(xs + 1, ys, 2) > 0.985) & (ys > 30)] = VERD

    return export("helmet", "Helmet", [ids], pal, (40, 24, 14),
                  overlay={EYE: (220, 255, 120)}, dim={EYE: pal[GLD]},
                  anchors={"valve": (18.5, 0), "eyes": (19, 19.5)})


# =========================================================================== GIANT CLAM
def clam():
    H, W = 48, 48
    (E, S0, S1, S2, S3, RIM, SEAM, M0, M1, M2, SPOT, INN, P0, P1, P2) = range(15)
    pal = {S0: (252, 240, 244), S1: (232, 208, 220), S2: (196, 164, 190), S3: (146, 114, 146), RIM: (255, 248, 252),
           SEAM: (70, 50, 60), M0: (120, 240, 255), M1: (40, 160, 235), M2: (30, 88, 180), SPOT: (200, 255, 250),
           INN: (26, 20, 44), P0: (255, 250, 255), P1: (236, 214, 240), P2: (190, 164, 210)}
    xs, ys = grid(H, W)
    CX, LIP = 24, 35                              # centre x, lip line of the closed clam

    def lip(x):                                   # scalloped edge
        return LIP + 2.2 * (np.abs(((x + 2) % 8) - 4) / 4 * 2 - 1)

    def shell_colour(ids, m, hinge_y, upper):
        th = np.arctan2(xs + 0.5 - CX, hinge_y - ys)
        rib = ((th * 9 / math.pi) % 1) < 0.28
        n = noise(xs, ys, 7)
        c = np.where(rib, S2, S1)
        if upper:
            c = np.where((ys < LIP - 11) & ~rib, S0, c)
        else:
            c = np.where((ys > LIP + 6) & rib, S3, c)
        c = np.where(n > 0.95, S3, c)
        ids[m] = c[m]

    def state(open_px):
        ids = np.zeros((H, W), int)
        L = lip(xs)
        bowl = ellipse(xs, ys, CX, LIP - 1, 23.5, 12.5) & (ys + 0.5 >= L) & (ys <= 46)
        shell_colour(ids, bowl, LIP + 16, False)
        ids[bowl & (np.abs(ys + 0.5 - L) < 1)] = RIM
        top = ellipse(xs, ys + open_px, CX, LIP + 1, 23.5, 15.5) & (ys + open_px + 0.5 < L)
        if open_px:
            gap = (ys + 0.5 >= L - open_px) & (ys + 0.5 < L) & ellipse(xs, ys, CX, LIP - open_px / 2, 23, 12)
            ids[gap] = INN
            mant_lo = gap & (ys + 0.5 >= L - 3)
            mant_hi = gap & (ys + 0.5 < L - open_px + 3)
            ids[mant_lo] = M1; ids[mant_hi] = M1
            ids[(mant_lo | mant_hi) & (noise(xs, ys, 4) > 0.55)] = M0
            ids[(mant_lo | mant_hi) & (noise(xs, ys, 9) > 0.86)] = SPOT
            ids[mant_lo & (ys + 0.5 >= L - 1) & (noise(xs, ys, 1) < 0.3)] = M2
            if open_px >= 10:                      # the pearl
                py = LIP - open_px // 2 - 1
                pm = ellipse(xs, ys, CX, py + 1, 4.0, 4.0)
                ids[pm] = P1
                ids[pm & (ys > py + 2)] = P2
                ids[ellipse(xs, ys, CX - 1.5, py - 0.5, 1.6, 1.6)] = P0
        shell_colour(ids, top, LIP - 18 - open_px, True)
        ids[top & (np.abs(ys + open_px + 0.5 - L) < 1)] = RIM
        if not open_px:
            ids[(np.abs(ys + 0.5 - L) < 0.6) & (bowl | top | (ids != EMPTY)) & (np.abs(xs + 0.5 - CX) < 22)] = SEAM
        return ids

    states = [state(0), state(6), state(12)]
    return export("clam", "Clam", states, pal, (44, 30, 44), art_state=2,
                  anchors={"pearl": (CX, LIP - 6), "mouth": (CX, LIP - 3)})


# =========================================================================== CRYSTAL CLUSTER
def crystal():
    H, W = 46, 40
    (E, R0, R1, R2, R3, A0, A1, A2, A3, C0, C1, C2, C3) = range(13)
    pal = {R0: (112, 102, 124), R1: (82, 74, 96), R2: (58, 52, 72), R3: (40, 34, 52),
           A0: (255, 226, 255), A1: (220, 150, 255), A2: (160, 90, 230), A3: (104, 52, 170),
           C0: (220, 255, 255), C1: (130, 230, 255), C2: (70, 170, 230), C3: (40, 104, 170)}
    xs, ys = grid(H, W)
    ids = np.zeros((H, W), int)
    # rock base
    rock = ellipse(xs, ys, 20, 45, 19, 9.5) | ellipse(xs, ys, 8, 43, 8, 5) | ellipse(xs, ys, 32, 43, 8.5, 5)
    rock &= ys <= 44
    n = noise(xs, ys, 6)
    rc = np.where(xs < 14, R0, np.where(xs < 26, R1, R2))
    rc = np.where(n > 0.85, R3, np.where(n < 0.1, R0, rc))
    ids[rock] = rc[rock]
    tips = {}
    crystals = [  # base x, base y, lean deg, width, length, violet/cyan
        (20, 40, 0, 7.5, 34, 0), (13, 41, -18, 6, 24, 1), (27, 41, 17, 6.5, 27, 0),
        (8, 42, -36, 5, 14, 1), (33, 42, 34, 5, 15, 1), (17, 42, -6, 4.5, 12, 0), (24, 43, 9, 4.5, 10, 1)]
    for i, (bx, by, lean, wd, ln, kind) in enumerate(crystals):
        t = math.radians(lean)
        dx, dy = math.sin(t), -math.cos(t)
        nx, ny = math.cos(t), math.sin(t)
        rx, ry = xs + 0.5 - bx, ys + 0.5 - by
        v = rx * dx + ry * dy
        u = rx * nx + ry * ny
        tip = wd * 0.9
        m = (v >= 0) & (v <= ln) & (np.abs(u) <= wd / 2) & ((v <= ln - tip) | (np.abs(u) <= (ln - v) * (wd / 2) / tip))
        c0, c1, c2, c3 = (A0, A1, A2, A3) if kind == 0 else (C0, C1, C2, C3)
        col = np.where(u < -wd / 6, c1, np.where(u > wd / 6, c3, c2))
        col = np.where((v > ln - tip) & (u < 0.3), c0, col)               # lit tip facet
        col = np.where((np.abs(u + wd / 4) < 0.5) & (v > ln * 0.2) & (v < ln * 0.7), c0, col)   # inner glint
        ids[m] = col[m]
        tips[f"tip{i}"] = (bx + dx * (ln - 1), by + dy * (ln - 1))
    return export("crystal", "Crystal", [ids], pal, (30, 20, 44),
                  overlay={k: pal[k] for k in (A0, A1, A2, A3, C0, C1, C2, C3)}, anchors=tips)


# =========================================================================== MINI VOLCANO
def volcano():
    H, W = 44, 56
    (E, K0, K1, K2, K3, CR, L0, L1, L2, L3) = range(10)
    pal = {K0: (104, 92, 96), K1: (74, 64, 70), K2: (52, 44, 52), K3: (34, 28, 36), CR: (24, 16, 20),
           L0: (255, 246, 170), L1: (255, 188, 60), L2: (240, 104, 30), L3: (170, 40, 24)}
    dim = {L0: (150, 80, 40), L1: (130, 56, 30), L2: (110, 40, 26), L3: (80, 28, 24)}
    xs, ys = grid(H, W)
    ids = np.zeros((H, W), int)
    rnd = random.Random(4)
    cxs = 28
    jit = {y: rnd.choice((-1, 0, 0, 1)) for y in range(H)}
    for y in range(9, 43):
        f = (y - 9) / 33.0
        half = 6.5 + 21 * f ** 0.9 + jit[y] * 0.8
        m = (ys == y) & (np.abs(xs + 0.5 - cxs) <= half)
        rel = (xs + 0.5 - cxs) / max(half, 1)
        c = np.where(rel < -0.45, K0, np.where(rel < 0.25, K1, np.where(rel < 0.7, K2, K3)))
        ids[m] = c[m]
    n = noise(xs, ys, 8)
    rockm = ids != EMPTY
    ids[rockm & (n > 0.9)] = K3
    ids[rockm & (n < 0.06)] = K0
    for (bx, by, rx, ry) in ((7, 41, 5.5, 3.2), (49, 41, 6, 3.2), (40, 42, 3.5, 2.2), (15, 42, 3, 2)):   # boulders
        m = ellipse(xs, ys, bx, by, rx, ry) & (ys <= 42)
        ids[m] = np.where(xs < bx - 1, K0, np.where(ys > by, K3, K2))[m]
    # crater with a lava pool
    ids[(ys >= 9) & (ys <= 11) & (np.abs(xs + 0.5 - cxs) <= 5.5)] = CR
    ids[(ys >= 10) & (ys <= 11) & (np.abs(xs + 0.5 - cxs) <= 3.5)] = L1
    ids[(ys == 10) & (np.abs(xs + 0.5 - cxs) <= 1.5)] = L0
    # lava cracks running down the slopes
    for start, drift in ((25, -1), (27, -0.3), (30, 0.4), (32, 1)):
        x, y = float(start), 12
        end = rnd.randint(33, 40)
        while y < end:
            xi = int(round(x))
            f = (y - 12) / max(end - 12, 1)
            col = L0 if f < 0.15 else (L1 if f < 0.45 else (L2 if f < 0.8 else L3))
            if ids[y, xi] != EMPTY:
                ids[y, xi] = col
                if f < 0.3 and ids[y, xi + (1 if drift > 0 else -1)] != EMPTY:
                    ids[y, xi + (1 if drift > 0 else -1)] = col
            x += drift * rnd.uniform(0.4, 1.2) + rnd.choice((-0.6, 0, 0, 0.6))
            y += 1
        m = ellipse(xs, ys, int(round(x)), y - 0.5, 2.2, 1.0) & (ids != EMPTY)        # small pool at the end
        ids[m] = L2
    return export("volcano", "Volcano", [ids], pal, (26, 16, 20),
                  overlay={k: pal[k] for k in (L0, L1, L2, L3)}, dim=dim,
                  anchors={"crater": (cxs, 8)})


# =========================================================================== shared FX sprites
def shared():
    d = "Assets/Art/Decor/Shared/"
    os.makedirs(d, exist_ok=True)
    mote = np.zeros((3, 3, 4), np.uint8)                   # white, so particles tint it any colour
    mote[1, 1] = (255, 255, 255, 255)
    for (x, y) in [(0, 1), (2, 1), (1, 0), (1, 2)]:
        mote[y, x] = (255, 255, 255, 140)
    save(mote, d + "mote_white.png")
    # twinkle: 4 frames 7x7 — a 4-point star growing then shrinking (sheet 28x7)
    tw = np.zeros((7, 28, 4), np.uint8)
    for f, arm in enumerate((1, 2, 3, 1)):
        ox = f * 7
        tw[3, ox + 3] = (255, 255, 255, 255)
        for k in range(1, arm + 1):
            a = 255 if k < arm else 150
            for (x, y) in ((3 + k, 3), (3 - k, 3), (3, 3 + k), (3, 3 - k)):
                tw[y, ox + x] = (255, 255, 255, a)
        if arm >= 2:
            for (x, y) in ((2, 2), (4, 2), (2, 4), (4, 4)):
                tw[y, ox + x] = (255, 255, 255, 90)
    save(tw, d + "twinkle_sheet.png")


if __name__ == "__main__":
    shared()
    save(glow(64, 40, (255, 200, 90)), "Assets/Art/Decor/Chest/chest_glow.png") if chest() else None
    helmet(); save(glow(34, 22, (200, 255, 120), strength=(0, 60, 110, 170)), "Assets/Art/Decor/Helmet/helmet_glow.png")
    clam(); save(glow(34, 26, (255, 230, 255), falloff=0.44), "Assets/Art/Decor/Clam/clam_glow.png")
    crystal(); save(glow(76, 76, (200, 120, 255)), "Assets/Art/Decor/Crystal/crystal_glow.png")
    volcano(); save(glow(96, 60, (255, 120, 40)), "Assets/Art/Decor/Volcano/volcano_glow.png")
    with open("props_meta.json", "w") as f:
        json.dump(META, f, indent=1)
    print("props written:", ", ".join(META))
