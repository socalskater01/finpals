"""Starfish, octopus (+ its den), baby turtle and the visiting sea turtle (pixel art, 32 PPU).

    python critter_art.py

  Assets/Resources/Critters/star_c{c}_r{r}_f{f}.png   starfish on the glass: 3 colours x 6 turn steps x 3 crawl frames
  Assets/Resources/Critters/star_c{c}_r{r}_curl.png   ...arms curled up (tapped)
  Assets/Resources/Critters/octo_{size}_c{c}_{state}.png  octopus, sizes 100 / 85 / 70 (den row), 3 colours,
                                                       states eyes0/eyes1 (peeking), peek0/peek1, swim0..3
  Assets/Resources/Critters/ink_{k}.png               ink cloud (4 frames)
  Assets/Resources/Critters/turtle_baby_f{k}.png      baby turtle (side view, facing right), 4 stroke frames
  Assets/Resources/Critters/turtle_young_f{k}.png     ...grown a bit
  Assets/Resources/Critters/seaturtle_f{k}.png        the big visiting sea turtle, 6 stroke frames
  Assets/Art/Decor/OctopusDen/                         the den prop (a clay jar on its side), via props_art.export
  Assets/Resources/UI/critter_starfish.png, critter_turtle.png   shop icons (+ big shop art in Assets/Art/Critters)
"""
import math
import os

import numpy as np

import prop_kit
from prop_kit import EMPTY, crop, dot, ellipse, grid, noise, render, rotate_ids, save, trim_ids

RES = "Assets/Resources/Critters/"
ART = "Assets/Art/Critters/"
UI = "Assets/Resources/UI/"


def band(v, ids_list, cuts):
    """Pick an id from ids_list by thresholds (v ascending -> later ids)."""
    out = np.full(v.shape, ids_list[-1])
    for i in range(len(cuts) - 1, -1, -1):
        out = np.where(v < cuts[i], ids_list[i], out)
    return out


# =========================================================================== STARFISH
STAR_PALS = [
    # light, mid, dark, edge, dots, centre
    ((255, 178, 92), (240, 134, 58), (204, 96, 42), (150, 62, 34), (255, 228, 172), (220, 108, 48)),
    ((206, 150, 236), (168, 106, 208), (126, 72, 168), (88, 46, 122), (242, 214, 255), (146, 86, 190)),
    ((255, 132, 120), (226, 84, 80), (176, 54, 60), (122, 34, 46), (255, 214, 196), (198, 66, 70)),
]
STAR_OUTLINE = [(84, 36, 22), (52, 26, 74), (74, 22, 30)]
SC = 26          # canvas


def star(rot, k, curl=False):
    xs, ys = grid(SC, SC)
    cx = cy = SC / 2
    dx, dy = xs + 0.5 - cx, ys + 0.5 - cy
    ids = np.zeros(xs.shape, int)
    height = np.full(xs.shape, -1.0)
    r = np.hypot(dx, dy)
    disc = r < 3.6
    height[disc] = np.maximum(height[disc], 1 - r[disc] / 5)
    for i in range(5):
        a = math.radians(rot + i * 72 - 90)
        L = (6.6 if curl else 10.2) + (0 if curl else 0.6 * math.sin(k * 2.1 + i * 1.7))
        bend = (2.2 if curl else 1.1) * math.sin(k * 2.1 + i * 2.4) if not curl else 1.8
        along = dx * math.cos(a) + dy * math.sin(a)
        perp = -dx * math.sin(a) + dy * math.cos(a)
        t = np.clip(along / L, 0, 1)
        perp2 = perp - bend * t * t
        width = 2.7 * (1 - t * 0.72) + 0.35
        arm = (along >= 0) & (along <= L) & (np.abs(perp2) <= width)
        h = 1 - np.abs(perp2) / width
        height[arm] = np.maximum(height[arm], (h * (1 - t * 0.35))[arm])
    body = height >= 0
    lit = height + (-dx * 0.55 - dy * 0.8) / 14
    ids[body] = band(lit, [4, 3, 2, 1], [0.15, 0.45, 0.8])[body]       # 1 light .. 4 edge
    # little bumps along the arms (a dotted ridge) and a darker centre
    ang = np.degrees(np.arctan2(dy, dx))
    near_ridge = body & (height > 0.55) & (r > 3)
    dots = near_ridge & (np.abs(r - np.round(r / 3) * 3) < (0.5 if prop_kit.DETAIL == 1 else 0.32))
    ids[dots] = 5
    ids[body & (r < 1.8)] = 6
    ids[body & (r < 0.9)] = 5
    return ids


def starfish_all():
    os.makedirs(RES, exist_ok=True)
    for c, p in enumerate(STAR_PALS):
        pal = {1: p[0], 2: p[1], 3: p[2], 4: p[3], 5: p[4], 6: p[5]}
        for ri in range(6):
            rot = ri * 12
            for f in range(3):
                b, _ = render(star(rot, f), pal, STAR_OUTLINE[c])
                save(b, RES + f"star_c{c}_r{ri}_f{f}.png")
            b, _ = render(star(rot, 0, curl=True), pal, STAR_OUTLINE[c])
            save(b, RES + f"star_c{c}_r{ri}_curl.png")
    pal = {1: STAR_PALS[0][0], 2: STAR_PALS[0][1], 3: STAR_PALS[0][2], 4: STAR_PALS[0][3], 5: STAR_PALS[0][4], 6: STAR_PALS[0][5]}
    t = trim_ids(star(0, 0))
    D = prop_kit.DETAIL
    ib, _ = render(rotate_ids(t, 0, 26 * D, 18 * D, scale=min(24 * D / t.shape[1], 16 * D / t.shape[0])), pal, STAR_OUTLINE[0], line=3 if D > 1 else 1)
    save(ib, UI + "critter_starfish.png")
    art, _ = render(rotate_ids(t, 0, 40 * D, 40 * D, scale=1.45), pal, STAR_OUTLINE[0])
    os.makedirs(ART, exist_ok=True)
    save(crop(art), ART + "starfish_shop.png")


# =========================================================================== TURTLES (side view, facing right)
(TE, SH0, SH1, SH2, SH3, SCU, SCL, PL0, PL1, SK0, SK1, SK2, SPOT, EYE, FS0, FS1) = range(16)


def turtle(L, k, nframes, adult=False):
    """L = shell length in px. k = stroke frame."""
    W = int(math.ceil(L * 1.75)) + 4
    H = int(math.ceil(L * 1.05)) + 4
    xs, ys = grid(H, W)
    ids = np.zeros(xs.shape, int)
    cx, cy = W * 0.46, H * 0.5
    rx, ry = L * 0.5, L * 0.3
    ph = 2 * math.pi * k / nframes
    swing = math.sin(ph)                                  # -1 up .. 1 down

    def blade(x0, y0, length, width, deg, mat):
        a = math.radians(deg)
        dxp, dyp = xs + 0.5 - x0, ys + 0.5 - y0
        along = dxp * math.cos(a) + dyp * math.sin(a)
        perp = -dxp * math.sin(a) + dyp * math.cos(a)
        t = np.clip(along / length, 0, 1)
        w = width * (0.55 + 0.75 * np.sin(np.pi * np.clip(t * 0.9 + 0.1, 0, 1))) * (1 - 0.5 * t)
        m = (along >= -width * 0.4) & (along <= length) & (np.abs(perp) <= w)
        ids[m & (ids == EMPTY)] = mat
        return m

    # far-side flippers first (behind everything, darker)
    blade(cx + L * 0.24, cy + L * 0.06, L * (0.62 if adult else 0.5), L * 0.075, 168 + 30 * swing, FS1)
    blade(cx - L * 0.36, cy + L * 0.08, L * 0.2, L * 0.06, 165 + 10 * swing, FS1)
    far = ids.copy()
    ids[:] = EMPTY
    # shell (dome) + plastron rim
    shell = ellipse(xs, ys, cx, cy, rx, ry) & (ys + 0.5 <= cy + ry * 0.38)
    plast = ellipse(xs, ys, cx + L * 0.02, cy + ry * 0.3, rx * 0.92, ry * 0.42) & ~shell
    # head + neck
    hx, hy = cx + rx + L * 0.12, cy - ry * 0.05
    head = ellipse(xs, ys, hx, hy, L * 0.15, L * 0.105)
    neck = ellipse(xs, ys, cx + rx * 0.85, cy + ry * 0.12, L * 0.16, L * 0.1)
    tail = ellipse(xs, ys, cx - rx - L * 0.03, cy + ry * 0.2, L * 0.07, L * 0.04)
    ids[(head | neck | tail)] = SK1
    lit_skin = (head | neck) & (ys + 0.5 < hy - L * 0.03)
    ids[lit_skin] = SK0
    ids[(head | neck) & (ys + 0.5 > hy + L * 0.06)] = SK2
    # skin spots
    ids[(head | neck) & (noise(xs, ys, 3.1) > 0.86)] = SPOT
    # eye
    ex, ey = int(hx + L * 0.06), int(hy - L * 0.025)
    if prop_kit.DETAIL == 1:
        ids[ey, ex] = EYE
        if L >= 30:
            ids[ey, ex - 1] = EYE
    else:                                                  # HD: a round eye with a catch-light
        er = 0.75 if L < 30 else 1.0
        ids[dot(xs, ys, ex - (0.5 if L >= 30 else 0), ey, er)] = EYE
        ids[dot(xs, ys, ex - (0.5 if L >= 30 else 0) + er * 0.35, ey - er * 0.35, er * 0.32)] = SPOT
    ids[plast] = PL1
    ids[plast & (ys + 0.5 < cy + ry * 0.45)] = PL0
    # shell shading (lit from the top-left) + scutes
    v = (xs + 0.5 - cx) / rx * 0.35 + (ys + 0.5 - cy) / ry
    ids[shell] = band(v, [SH0, SH1, SH2, SH3], [-0.75, -0.25, 0.2])[shell]
    u = (xs + 0.5 - cx) / rx                                 # -1..1 along the shell
    w = (ys + 0.5 - (cy - ry)) / ry                          # 0 top .. ~1.4
    cols = [-0.62, -0.2, 0.22, 0.62] if adult or L >= 30 else [-0.35, 0.35]
    seam = np.zeros_like(shell)
    for cc in cols:
        seam |= np.abs(u - cc - 0.05 * (w - 0.5)) < (0.45 / rx * 1.1)
    seam |= np.abs(w - 0.62 - 0.12 * u * u) < 0.55 / ry
    rim = shell & ~ellipse(xs, ys, cx, cy, rx - 1.2, ry - 1.2)
    ids[shell & seam & ~rim] = SCL
    if adult or L >= 30:
        centres = shell & ~seam & ~rim & (w < 0.42) & (w > 0.12)
        ids[centres & (ids == SH1)] = SCU
    # near-side flippers (over the body)
    blade(cx + L * 0.26, cy + L * 0.1, L * (0.68 if adult else 0.56), L * 0.085, 162 - 34 * swing, FS0)
    blade(cx - L * 0.34, cy + L * 0.12, L * 0.22, L * 0.065, 160 + 14 * swing, FS0)
    near_f = np.isin(ids, [FS0])
    out = np.where(ids != EMPTY, ids, far)
    # flipper edge highlight
    out[near_f & (noise(xs, ys, 1.7) > 0.8)] = SK0
    return out


BABY_PAL = {SH0: (150, 206, 112), SH1: (104, 170, 84), SH2: (70, 128, 66), SH3: (48, 92, 54), SCU: (176, 222, 132),
            SCL: (40, 74, 46), PL0: (244, 228, 160), PL1: (210, 188, 118), SK0: (176, 214, 150), SK1: (128, 176, 112),
            SK2: (90, 134, 86), SPOT: (210, 236, 186), EYE: (20, 26, 24), FS0: (122, 170, 106), FS1: (80, 120, 78)}
ADULT_PAL = {SH0: (204, 164, 96), SH1: (164, 122, 66), SH2: (120, 86, 48), SH3: (84, 58, 36), SCU: (226, 190, 120),
             SCL: (70, 48, 30), PL0: (236, 214, 156), PL1: (196, 170, 110), SK0: (170, 178, 128), SK1: (126, 138, 98),
             SK2: (90, 100, 72), SPOT: (214, 216, 172), EYE: (18, 20, 18), FS0: (118, 132, 92), FS1: (82, 92, 66)}


def turtles():
    for k in range(4):
        b, _ = render(turtle(20, k, 4), BABY_PAL, (30, 52, 36))
        save(crop_keep(b), RES + f"turtle_baby_f{k}.png")
        b, _ = render(turtle(30, k, 4), BABY_PAL, (30, 52, 36))
        save(crop_keep(b), RES + f"turtle_young_f{k}.png")
    for k in range(6):
        b, _ = render(turtle(60, k, 6, adult=True), ADULT_PAL, (46, 34, 24))
        save(crop_keep(b), RES + f"seaturtle_f{k}.png")
    t = trim_ids(turtle(30, 1, 4))
    D = prop_kit.DETAIL
    ib, _ = render(rotate_ids(t, 0, 26 * D, 18 * D, scale=min(24 * D / t.shape[1], 16 * D / t.shape[0])), BABY_PAL, (30, 52, 36), line=3 if D > 1 else 1)
    save(ib, UI + "critter_turtle.png")
    art, _ = render(rotate_ids(t, 0, 64 * D, 40 * D, scale=1.4), BABY_PAL, (30, 52, 36))
    save(crop(art), ART + "turtle_shop.png")


def crop_keep(img):
    """Same canvas for every frame (so frames line up): keep as drawn, just even sizes."""
    return img


# =========================================================================== OCTOPUS
(OE, M0, M1, M2, M3, EW, EP, SUC) = range(8)
OCTO_PALS = [
    # coral red, sandy tan, violet
    {M0: (255, 150, 120), M1: (232, 102, 82), M2: (186, 66, 62), M3: (128, 40, 48), EW: (255, 246, 220), EP: (24, 16, 22), SUC: (255, 196, 170)},
    {M0: (236, 212, 160), M1: (204, 172, 120), M2: (160, 128, 88), M3: (112, 86, 62), EW: (255, 248, 228), EP: (24, 18, 14), SUC: (248, 230, 190)},
    {M0: (204, 160, 240), M1: (160, 112, 214), M2: (116, 76, 170), M3: (78, 48, 120), EW: (250, 244, 255), EP: (20, 14, 30), SUC: (230, 206, 255)},
]
OCTO_OUT = [(84, 26, 30), (72, 54, 38), (46, 26, 74)]
OW, OH = 30, 32


def octo(state, k):
    xs, ys = grid(OH, OW)
    ids = np.zeros(xs.shape, int)
    cx = OW / 2
    head_cy = 9.5 if state != "eyes" else 20.5
    # arms
    if state.startswith("swim"):
        spread = [1.0, 0.55, 0.12, 0.55][k]          # jet: open wide, then snap together
        arm_len = [9.5, 11.5, 14.0, 11.5][k]
        n = 6
        for i in range(n):
            s = (i - (n - 1) / 2) / ((n - 1) / 2)         # -1..1
            x0, y0 = cx + s * 3.2, 15.0
            for step in range(int(arm_len * 3)):
                t = step / (arm_len * 3)
                x = x0 + s * spread * 9 * math.sin(t * 1.4) + 0.8 * math.sin(t * 6 + i + k)
                y = y0 + t * arm_len
                rr = 2.0 * (1 - t) + 0.55
                m = ellipse(xs, ys, x, y, rr, rr)
                ids[m & (ids == EMPTY)] = M2 if abs(s) > 0.7 else M1
    elif state.startswith("peek"):
        # two arms draped over the den's rim, tips curling (breathing: k)
        for side in (-1, 1):
            for step in range(36):
                t = step / 36
                x = cx + side * (3 + t * 9)
                y = 15 + math.sin(t * 2.4) * 3 + t * 6 - (0.6 if k else 0)
                if t > 0.75:
                    x -= side * (t - 0.75) * 10
                    y -= (t - 0.75) * 12
                rr = 2.0 * (1 - t) + 0.6
                m = ellipse(xs, ys, x, y, rr, rr)
                ids[m & (ids == EMPTY)] = M1
                if step % 6 == 3 and t < 0.75:
                    sy, sx = int(round(y + rr * 0.7)), int(round(x))
                    if prop_kit.DETAIL > 1:
                        ids[dot(xs, ys, x, y + rr * 0.7, 0.5) & (ids != EMPTY)] = SUC
                    elif 0 <= sy < OH and 0 <= sx < OW:
                        ids[sy, sx] = SUC
    # the head (mantle)
    breathe = 0.4 if (state.startswith("peek") and k) else 0
    head = ellipse(xs, ys, cx, head_cy, 6.8 + breathe, 7.6 + breathe)
    if state == "eyes":
        head &= ys + 0.5 < head_cy + 1.5                  # only the top of the head shows
    v = (xs + 0.5 - cx) / 7 * 0.45 + (ys + 0.5 - head_cy) / 7.6
    ids[head] = band(v, [M0, M1, M2, M3], [-0.6, 0.05, 0.6])[head]
    ids[head & (noise(xs, ys, 5.5) > 0.9) & (ids == M1)] = M2           # mottled skin
    # eyes (blink on eyes1)
    ey = int(head_cy + (1 if state != "eyes" else -0.5))
    for ex in (int(cx - 3.5), int(cx + 2.5)):
        if prop_kit.DETAIL > 1:                            # HD: oval eyes, pupil to the outside, a catch-light
            ecx, ecy = ex + 0.5, ey - 0.5
            if state == "eyes" and k == 1:
                ids[(np.abs(ys - ecy - 0.35) < 0.28) & (np.abs(xs - ecx) < 1.1)] = M3
            else:
                side = 0.35 if ex > cx else -0.35
                ids[(((xs - ecx) / 1.15) ** 2 + ((ys - ecy) / 1.25) ** 2) <= 1] = EW
                ids[(((xs - ecx - side) / 0.7) ** 2 + ((ys - ecy - 0.1) / 0.85) ** 2) <= 1] = EP
                ids[dot(xs, ys, ecx + side + 0.25, ecy - 0.35, 0.28)] = EW
        elif state == "eyes" and k == 1:
            ids[ey, ex:ex + 2] = M3
        else:
            ids[ey - 1:ey + 1, ex:ex + 2] = EW
            ids[ey, ex + (1 if ex > cx else 0)] = EP
            ids[ey - 1, ex + (1 if ex > cx else 0)] = EP
    return ids


def octopus_all(ink=True):
    states = [("eyes", 0), ("eyes", 1), ("peek", 0), ("peek", 1), ("swim", 0), ("swim", 1), ("swim", 2), ("swim", 3)]
    for c, pal in enumerate(OCTO_PALS):
        for st, k in states:
            ids = octo(st, k)
            name = f"{st}{k}"
            for size, sc in (("100", 1.0), ("85", 0.85), ("70", 0.7)):
                s_ids = ids if sc == 1.0 else rotate_ids(ids, 0, OW * prop_kit.DETAIL, OH * prop_kit.DETAIL, scale=sc)
                b, _ = render(s_ids, pal, OCTO_OUT[c])
                save(b, RES + f"octo_{size}_c{c}_{name}.png")
    if not ink: return
    # ink cloud: dithered, expanding, fading
    bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0
    for k in range(4):
        n = 24
        xs, ys = grid(n, n)
        img = np.zeros((n, n, 4), np.uint8)
        rad = 4 + k * 2.4
        blobs = [(12, 12, 1.0), (9, 10, 0.75), (15, 11, 0.8), (11, 15, 0.7), (14, 14, 0.75)]
        dens = np.zeros((n, n))
        for bx, by, s in blobs:
            r = np.hypot(xs + 0.5 - bx, ys + 0.5 - by) / (rad * s)
            dens = np.maximum(dens, np.clip(1 - r, 0, 1))
        dens *= [1.0, 0.85, 0.62, 0.35][k]
        on = dens * 1.6 > bayer[ys % 4, xs % 4]
        img[on, :3] = (34, 22, 52)
        img[on, 3] = 210
        img[on & (dens > 0.55), :3] = (20, 12, 34)
        save(img, RES + f"ink_{k}.png")


# =========================================================================== OCTOPUS DEN (shop prop)
def octopus_den():
    import props_art
    H, W = 38, 56
    (E, R0, R1, R2, R3, C0, C1, C2, C3, CI, HOLE, BAR, WEED, WEED2, CHIP) = range(15)
    pal = {R0: (150, 150, 160), R1: (112, 112, 128), R2: (80, 80, 98), R3: (56, 54, 72),
           C0: (236, 156, 104), C1: (204, 116, 72), C2: (160, 82, 52), C3: (112, 56, 40), CI: (78, 38, 30),
           HOLE: (26, 16, 18), BAR: (226, 222, 206), WEED: (84, 168, 110), WEED2: (54, 120, 84), CHIP: (246, 196, 150)}
    xs, ys = grid(H, W)
    ids = np.zeros((H, W), int)
    # rocks underneath
    rock = ellipse(xs, ys, 28, 37, 27, 9) & (ys <= 37)
    v = (xs + 0.5 - 28) / 27 * 0.6 + (ys + 0.5 - 34) / 9
    ids[rock] = band(v, [R0, R1, R2, R3], [-0.5, 0.1, 0.6])[rock]
    ids[rock & (noise(xs, ys, 2) > 0.9)] = R3
    # the jar lying on its side: round body to the left, neck to the right, mouth facing front-right
    body = ellipse(xs, ys, 22, 23, 17, 10.5)
    neck = (xs >= 34) & (xs <= 43) & (np.abs(ys + 0.5 - 23.5) <= 6.2 - (xs - 34) * 0.18)
    jar = body | neck
    v = (xs + 0.5 - 22) / 17 * 0.35 + (ys + 0.5 - 21) / 10.5
    ids[jar] = band(v, [C0, C1, C2, C3], [-0.7, -0.1, 0.55])[jar]
    # painted bands round the jar
    ring = jar & ((np.abs(xs + 0.5 - 14) < 0.9) | (np.abs(xs + 0.5 - 30) < 0.9)) & (np.abs(ys + 0.5 - 23) < 9)
    ids[ring] = CI
    # handle loop on top of the neck
    hd = ellipse(xs, ys, 36, 13.5, 3.2, 2.6) & ~ellipse(xs, ys, 36, 13.8, 1.7, 1.2) & (ys + 0.5 < 15.5)
    ids[hd] = C2
    # the lip and the dark open mouth (seen at an angle)
    lip = ellipse(xs, ys, 45.5, 23.5, 4.6, 7.4)
    ids[lip] = C1
    ids[lip & (xs + 0.5 > 47)] = C2
    mouth = ellipse(xs, ys, 46.2, 23.8, 3.0, 5.6)
    ids[mouth] = HOLE
    # chips, barnacles, seaweed
    ids[jar & (noise(xs, ys, 9.1) > 0.94) & (ys < 22)] = CHIP
    for bx, by in ((12, 30), (17, 31), (26, 32), (8, 27)):
        if ids[by, bx] != EMPTY:
            ids[by, bx] = BAR
            ids[by - 1, bx] = BAR
    for bx in (3, 51):
        for k in range(3):
            x0 = bx + k * 2 - 2
            for y in range(25 + k * 2, 31):
                xx = int(round(x0 + np.sin(y * 0.7 + k) * 0.8))
                if 0 <= xx < W and ids[y, xx] == EMPTY:
                    ids[y, xx] = WEED if (y + k) % 3 else WEED2
    props_art.export("octoden", "OctopusDen", [ids], pal, (54, 30, 26), art_state=0, anchors={"mouth": (46, 24)})
    return props_art.META


def main_hd():
    """Native 4x (128 PPU) starfish, turtles and octopus. The ink cloud (a dithered effect) and the
    den prop go through the generic HD pipeline / hd_rotations.py instead."""
    import glob, time
    import hd_pipeline
    start = time.time() - 1
    prop_kit.DETAIL = 4
    starfish_all(); octopus_all(ink=False)          # turtles: turtle3d_art.py (3D model, roll/turn frames)
    out = [p.replace("\\", "/") for p in glob.glob(RES + "*.png") + glob.glob(ART + "*.png") + glob.glob(UI + "critter_*.png")
           if os.path.getmtime(p) > start]
    hd_pipeline.register_native(out)
    print("critters drawn at 4x:", len(out), "files")


if __name__ == "__main__":
    import sys
    if "--hd" in sys.argv:
        main_hd(); raise SystemExit
    os.makedirs(RES, exist_ok=True)
    os.makedirs(ART, exist_ok=True)
    starfish_all()
    turtles()
    octopus_all()
    meta = octopus_den()
    print("critter art written; den:", meta["octoden"]["canvas"], meta["octoden"]["anchors"])
