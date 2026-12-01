"""Generate the Sunken Castle decoration (pixel art, 32 PPU).

    python castle_art.py

A fairytale castle: two round towers and a turret with slate cone roofs, a waving flag, glowing
windows, teal lanterns by a big arched gate with a raised portcullis — and the gate goes right
through, so fish can swim through it. To make that work the castle is split in two:
  FRONT  castle_a{angle}_s{flag frame}.png  every wall pixel (drawn IN FRONT of a fish going through)
  BACK   castle_back_a{angle}.png           the inside of the archway (drawn BEHIND that fish)
  LIGHTS castle_fx_a{angle}.png             windows + lanterns (flickered by CastleFx)
All at 7 angles (-30..+30), lined up exactly. Also castle.png (shop picture, 46px tall),
castle_glow.png, Assets/Resources/UI/deco_castle.png, and anchors in props_meta.txt.
"""
import math
import os

import numpy as np

from prop_kit import EMPTY, canvas_for, compose, crop, ellipse, glow, grid, noise, render, rotate_ids, save, trim_ids

D = "Assets/Art/Decor/Castle/"
os.makedirs(D, exist_ok=True)
ANGLES = list(range(-30, 31, 10))
H, W = 120, 100
FLOOR = H - 1
GX, GR, GTOP = 49.5, 19.0, 96            # gate: centre x, radius, where the round top starts
PATH_Y = 100                             # fish swim through at this height

(E, S0, S1, S2, S3, MORT, MOSS, MOSSL, RL, RM, RD, RLN, GOLD, POLE, FL, FD, FLL, IRON, IRONL,
 WIN, LAMP, IND, INM, INL, WINF) = range(25)
PAL = {S0: (196, 200, 208), S1: (156, 162, 176), S2: (118, 124, 142), S3: (84, 90, 110), MORT: (64, 68, 88),
       MOSS: (70, 130, 84), MOSSL: (112, 172, 104), RL: (86, 160, 178), RM: (56, 116, 146), RD: (36, 78, 110),
       RLN: (28, 58, 88), GOLD: (246, 206, 96), POLE: (126, 96, 66), FL: (222, 62, 72), FD: (160, 36, 54),
       FLL: (255, 128, 116), IRON: (58, 58, 72), IRONL: (104, 104, 122), WIN: (255, 214, 120), LAMP: (150, 255, 232),
       IND: (30, 34, 50), INM: (48, 54, 72), INL: (70, 76, 96), WINF: (60, 50, 44)}
DIM = {WIN: (92, 72, 52), LAMP: (52, 96, 96)}
LIGHTS = {WIN: (255, 222, 130), LAMP: (160, 255, 236)}
OUTLINE = (22, 24, 36)
xs, ys = grid(H, W)


def in_gate(x, y):
    """Inside the gate opening (arch)?"""
    return ((np.abs(x + 0.5 - GX) <= GR) & (y >= GTOP)) | ellipse(x, y, GX, GTOP, GR, GR)


def stone(mask, x0, x1, round_tower):
    """Brick courses with mortar; round towers are lit on the left and darker on the right."""
    ids = np.zeros((H, W), int)
    row = ys // 4
    off = np.where(row % 2 == 0, 0, 3)
    joint = ((xs + off) % 7) == 0
    rel = (xs + 0.5 - x0) / max(x1 - x0, 1)
    if round_tower:
        base = np.where(rel < 0.25, S0, np.where(rel < 0.6, S1, np.where(rel < 0.85, S2, S3)))
    else:
        base = np.where(rel < 0.15, S1, np.where(rel < 0.9, S1, S2))
    n = noise(xs, ys, 3) + 0.0 * xs
    base = np.where((n > 0.93) & (base == S1), S2, base)
    base = np.where((n < 0.05) & (base != S3), S0, base)
    ids[:] = base
    ids[(ys % 4 == 0) | joint] = MORT
    return np.where(mask, ids, EMPTY)


def crenels(ids, x0, x1, top, colour_from):
    """Merlons along a wall top: 4 wide, 3 gaps."""
    for x in range(x0, x1 + 1):
        if ((x - x0) % 7) < 4:
            for y in range(top - 4, top):
                ids[y, x] = colour_from[top + 1, x] if colour_from[top + 1, x] != MORT else S1
    return ids


def cone(ids, cx, base_y, half, apex_y):
    for y in range(apex_y, base_y + 1):
        f = (y - apex_y) / max(base_y - apex_y, 1)
        hw = half * f + 0.6
        m = (ys == y) & (np.abs(xs + 0.5 - cx) <= hw)
        rel = (xs + 0.5 - cx) / max(hw, 1)
        c = np.where(rel < -0.35, RL, np.where(rel < 0.45, RM, RD))
        if (y - apex_y) % 3 == 2 and y < base_y:
            c = np.where(m, RLN, c)
        ids[m] = c[m]
    ids[(ys == base_y) & (np.abs(xs + 0.5 - cx) <= half + 0.6)] = RD      # eave
    ids[(ys >= apex_y - 2) & (ys < apex_y) & (np.abs(xs + 0.5 - cx) <= 0.6)] = GOLD   # finial
    return ids


def window(ids, cx, y0, h):
    m = (np.abs(xs + 0.5 - cx) <= 2) & (ys >= y0) & (ys <= y0 + h)
    m &= ~((ys == y0) & (np.abs(xs + 0.5 - cx) > 1))                     # arched top
    frame = (np.abs(xs + 0.5 - cx) <= 3) & (ys >= y0 - 1) & (ys <= y0 + h + 1) & ~m
    frame &= ~((ys == y0 - 1) & (np.abs(xs + 0.5 - cx) > 1.5))
    ids[frame] = S3
    ids[m] = WIN
    ids[m & (ys == y0 + h // 2)] = WINF                                  # window cross
    ids[m & (np.abs(xs + 0.5 - cx) < 0.6) & (ys > y0)] = WINF


def castle(flag_phase):
    ids = np.zeros((H, W), int)
    # keep (the wall with the gate) and its battlements
    keep = (xs >= 26) & (xs <= 73) & (ys >= 58)
    ids = np.where(keep, stone(keep, 26, 73, False), ids)
    crenels(ids, 26, 73, 58, ids)
    # central turret with a cone roof, flag on top
    tur = (xs >= 40) & (xs <= 59) & (ys >= 32) & (ys <= 58)
    ids = np.where(tur, stone(tur, 40, 59, True), ids)
    cone(ids, 49.5, 32, 12, 10)
    window(ids, 49.5, 39, 8)
    ids[(xs >= 49) & (xs <= 49) & (ys >= 0) & (ys <= 8)] = POLE
    for x in range(50, 63):                                               # waving flag, swallowtail
        k = x - 50
        dy = int(round(1.3 * math.sin(k * 0.55 - flag_phase) * (k / 12)))
        top, bot = 1 + dy, 7 + dy - (1 if k > 9 else 0)
        for y in range(max(0, top), bot + 1):
            if k >= 10 and y in (3 + dy, 4 + dy):
                continue                                                  # the swallowtail notch
            ids[y, x] = FLL if y == top else (FD if y >= bot - 1 else FL)
    # round towers with cone roofs
    for (x0, x1) in ((6, 29), (70, 93)):
        t = (xs >= x0) & (xs <= x1) & (ys >= 38)
        ids = np.where(t, stone(t, x0, x1, True), ids)
        cone(ids, (x0 + x1 + 1) / 2, 38, 14, 12)
        cx = (x0 + x1 + 1) / 2
        window(ids, cx, 50, 8)
        window(ids, cx, 74, 8)
        ids[(ys >= 38) & (ys <= 40) & (xs >= x0) & (xs <= x1)] = S3      # shadow under the eave
    # the gate: carve the opening, stone voussoirs round it, a raised portcullis
    gate = in_gate(xs, ys)
    ring = ellipse(xs, ys, GX, GTOP, GR + 3, GR + 3) & ~gate & (ys <= GTOP + 1) & (ids != EMPTY)
    ids[ring] = np.where(((np.arctan2(ys + 0.5 - GTOP, xs + 0.5 - GX) * 7) % 1 < 0.15), MORT, S0)[ring]
    ids[gate] = EMPTY
    teeth = gate & ~ellipse(xs, ys, GX, GTOP + 5, GR, GR) & (ys < GTOP + 3)
    ids[teeth & ((xs % 4) == 1)] = IRON
    ids[teeth & ((xs % 4) == 1) & ~ellipse(xs, ys, GX, GTOP + 4, GR, GR)] = IRONL
    ids[gate & (np.abs(ys - (GTOP - GR + 3)) < 0.5) & ~ellipse(xs, ys, GX, GTOP + 1, GR - 1, GR - 1)] = IRON
    # lanterns either side of the gate
    for lx in (27, 72):
        ids[(xs >= lx - 1) & (xs <= lx + 1) & (ys >= 88) & (ys <= 92)] = LAMP
        ids[(xs >= lx - 2) & (xs <= lx + 2) & (ys == 87)] = IRON
        ids[(xs >= lx - 1) & (xs <= lx + 1) & (ys == 93)] = IRON
    # moss creeping up from the sand and on the battlements
    solid = np.isin(ids, [S0, S1, S2, S3, MORT])
    n = noise(xs, ys, 12)
    ids[solid & (ys > FLOOR - 10 + (n * 8).astype(int)) & (n > 0.35)] = MOSS
    ids[solid & (ys > FLOOR - 4) & (n > 0.7)] = MOSSL
    ids[solid & (((ys >= 54) & (ys <= 55)) | ((ys >= 38) & (ys <= 39))) & (n > 0.75)] = MOSS
    return ids


def back():
    """Inside of the archway: the tunnel's walls and floor, seen through the gate."""
    ids = np.zeros((H, W), int)
    gate = in_gate(xs, ys)
    inner = in_gate(xs - 4, ys - 3) & in_gate(xs + 2, ys - 1)            # the far end of the tunnel
    wall = gate & ~inner
    ids[wall] = INM
    ids[wall & (xs < GX)] = INL                                          # lit side
    ids[wall & (ys > FLOOR - 4)] = IND                                   # tunnel floor
    ids[gate & (ys >= FLOOR - 1)] = IND
    return ids


def export():
    CW, CH = canvas_for(H, W, 30)
    flags = [castle(p) for p in (0.0, 2.1, 4.2)]
    b = back()
    for ai, ang in enumerate(ANGLES):
        for si, st in enumerate(flags):
            body, over = render(rotate_ids(st, ang, CW, CH), PAL, OUTLINE, LIGHTS, DIM)
            save(body, D + f"castle_a{ai}_s{si}.png")
            if si == 0:
                save(over, D + f"castle_fx_a{ai}.png")
                if ang == 0:
                    full = compose(body, over)
        bb, _ = render(rotate_ids(b, ang, CW, CH), PAL, OUTLINE)
        save(bb, D + f"castle_back_a{ai}.png")
    # shop picture (46 px tall) and icon (fits 26 x 18), front + back + lights together
    whole = flags[0].copy()
    whole[(whole == EMPTY) & (b != EMPTY)] = b[(whole == EMPTY) & (b != EMPTY)]
    t = trim_ids(whole)
    for (w_, h_, path) in ((64, 46, D + "castle.png"), (26, 18, "Assets/Resources/UI/deco_castle.png")):
        s = min((w_ - 2) / t.shape[1], (h_ - 2) / t.shape[0])
        ib, io = render(rotate_ids(t, 0, w_, h_, scale=s), PAL, OUTLINE, LIGHTS, DIM)
        save(crop(compose(ib, io)) if path.endswith("castle.png") else compose(ib, io), path)
    save(glow(150, 110, (255, 200, 120), strength=(0, 26, 52, 84)), D + "castle_glow.png")

    def loc(x, y):
        return (x + 0.5 - W / 2) / 32.0, -(y + 0.5 - H / 2) / 32.0
    anchors = {"gate": loc(GX - 0.5, PATH_Y), "enterLeft": loc(6 - 26, PATH_Y), "enterRight": loc(93 + 26, PATH_Y),
               "lampL": loc(27, 90), "lampR": loc(72, 90), "turret": loc(49.5, 20)}
    lines = [l for l in open("props_meta.txt").read().splitlines() if "|castle|" not in l] if os.path.exists("props_meta.txt") else []
    lines.append("prop|castle|Castle|3|7|1|%d|%d" % (CW, CH))
    lines += ["anchor|castle|%s|%.5f|%.5f" % (k, x, y) for k, (x, y) in anchors.items()]
    open("props_meta.txt", "w").write("\n".join(lines))
    print("castle written:", len(ANGLES), "angles on a", CW, "x", CH, "canvas")


if __name__ == "__main__":
    export()
