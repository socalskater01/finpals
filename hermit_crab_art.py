"""SHELDON, the travelling hermit crab merchant (pixel art, 32 PPU), seen side-on, facing right.

    python hermit_crab_art.py --hd     (native 4x, 128 PPU; without --hd: the original 32 PPU art)

A plump red-orange hermit crab in a big coral conch, peering through a gold monocle, with a little
lantern swinging from a stick poked through his shell (that's how you know the shop's open).

  Assets/Resources/Merchant/walk_0..3.png      crawling along the sand: legs step in pairs, body bobs
  Assets/Resources/Merchant/idle_0..3.png      waiting: breathes, eye stalks twitch, a blink, lantern flickers
  Assets/Resources/Merchant/wave_0..3.png      big claw up, snip-snapping hello
  Assets/Resources/Merchant/portrait_{idle,wave}_0..3.png   the same drawn at 2x detail for the store UI
  Assets/Resources/Merchant/bubble.png         "open for business" speech bubble with a shell in it
  Assets/Resources/Merchant/mystery.png        the mystery shell (store icon)
All frames share one canvas with the feet on the bottom row (import pivot: bottom centre).
"""
import math
import os

import numpy as np
from PIL import Image

from prop_kit import crop, ellipse, render, rotate_ids, save

OUT = "Assets/Resources/Merchant/"
os.makedirs(OUT, exist_ok=True)
W, H = 46, 36
(E, S0, S1, S2, S3, SB, C0, C1, C2, LEG, EYE, GL, MON, STK, LF, L0, L1, CL) = range(18)
PAL = {
    S0: (255, 218, 196), S1: (240, 152, 128), S2: (198, 98, 98), S3: (128, 56, 70), SB: (255, 238, 214),
    C0: (255, 160, 104), C1: (236, 96, 62), C2: (172, 54, 44), LEG: (214, 80, 56), CL: (255, 196, 150),
    EYE: (30, 20, 28), GL: (255, 255, 255), MON: (255, 214, 90),
    STK: (128, 88, 54), LF: (92, 62, 40), L0: (255, 236, 140), L1: (255, 196, 84),
}
OUTLINE = (56, 30, 38)


def grid(h, w):
    return np.mgrid[0:h, 0:w][1], np.mgrid[0:h, 0:w][0]


def line(ids, x0, y0, x1, y1, v, thick=1):
    n = int(max(abs(x1 - x0), abs(y1 - y0)) * 2) + 1
    for t in np.linspace(0, 1, n):
        x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        for dx in range(thick):
            for dy in range(thick):
                xi, yi = int(round(x)) + dx, int(round(y)) + dy
                if 0 <= xi < ids.shape[1] and 0 <= yi < ids.shape[0]:
                    ids[yi, xi] = v


def crab(mode, k, s=1):
    """mode: walk / idle / wave; k: frame 0..3; s: detail scale (1 = sprite, 2 = portrait)."""
    h, w = H * s, W * s
    xs, ys = grid(h, w)
    xs = (xs + 0.5) / s - 0.5; ys = (ys + 0.5) / s - 0.5          # draw in sprite coords at any scale
    ids = np.zeros((h, w), int)
    bob = {"walk": [0, 1, 0, 1], "idle": [0, 0, 1, 1], "wave": [0, 0, 0, 0]}[mode][k]
    ground = H - 1

    def L(x0, y0, x1, y1, v, th=1):
        line(ids, x0 * s, y0 * s, x1 * s, y1 * s, v, max(1, th * s))

    # --- legs (behind the body): three walking legs, stepping in pairs
    hips = [(24, 28.5), (27.5, 29), (31, 28.5)]
    phase = {"walk": [(0, 2), (2, 0), (0, 2), (2, 0)][k]}.get(mode, (1, 1))
    for i, (hx, hy) in enumerate(hips):
        lift = phase[i % 2] if mode == "walk" else 0
        reach = [0, 1, 2, 1][(k + i) % 4] if mode == "walk" else 0
        kx, ky = hx + 3 + reach * 0.5, hy + 0.5 + bob - lift                 # knees bend up and out
        fx, fy = hx + 4.5 + reach, ground - lift
        L(hx, hy + bob, kx, ky, LEG, 1)
        L(kx, ky, fx, fy, LEG, 1)

    # --- the conch shell (behind the crab's body)
    scx, scy = 15.5, 21.5 + bob
    shell = ellipse(xs, ys, scx, scy, 12.5, 10.5) | ellipse(xs, ys, 6.5, 17.5 + bob, 4.5, 4)
    ang = np.arctan2(ys + 0.5 - scy, xs + 0.5 - scx)
    rad = np.hypot((xs + 0.5 - scx) / 12.5, (ys + 0.5 - scy) / 10.5)
    ids[shell] = S1
    ids[shell & ((xs - scx) * 0.6 + (ys - scy) < -5)] = S0                     # lit from the top
    ids[shell & ((xs - scx) * 0.4 + (ys - scy) > 5)] = S2
    spiral = ((rad * 3.2 - (ang + math.pi) / (2 * math.pi)) % 1.0) < 0.16
    ids[shell & spiral & (rad < 0.95)] = S3
    bands = (np.abs(((xs - scx) * 0.8 - (ys - scy) * 0.5) % 6 - 3) < 0.6) & (rad > 0.55) & (rad < 0.92)
    ids[shell & bands & ~spiral] = SB
    ids[ellipse(xs, ys, scx - 5, scy - 6, 1.6, 1.0) & shell] = SB             # glint
    # the aperture (dark mouth of the shell) where the crab comes out
    ids[ellipse(xs, ys, 26.5, 25 + bob, 3.2, 5.2) & shell] = S3

    # --- lantern on a stick poked through the shell
    L(10, 13 + bob, 5.5, 6.5 + bob, STK, 1)
    sway = [0, 1, 0, -1][k] * 0.5
    lx, ly = 4.5 + sway, 8 + bob
    L(5.5, 6.5 + bob, lx, ly, LF, 1)
    lamp = ellipse(xs, ys, lx, ly + 2.5, 1.6, 2.0)
    ids[lamp] = [L0, L1, L0, L0][k] if mode == "idle" else L0
    ids[lamp & (ys > ly + 3.6)] = LF
    ids[lamp & (ys < ly + 1.2)] = LF

    # --- the crab's body, coming out of the shell
    bx, by = 30, 25 + bob
    body = ellipse(xs, ys, bx, by, 5.8, 4.6)
    ids[body] = C1
    ids[body & (ys < by - 1.5)] = C0
    ids[body & (ys > by + 2.2)] = C2
    for sx in (28, 31):                                                        # little bumps on the carapace
        ids[ellipse(xs, ys, sx, by - 2.6, 0.6, 0.5) & body] = CL

    # --- eye stalks and eyes (one behind a gold monocle)
    twitch = (mode == "idle" and k == 1)
    blink = (mode == "idle" and k == 2)
    eyes = [(28.5, by - 10 - (1 if twitch else 0), 29, by - 3), (35.5, by - 8.5, 33, by - 3)]
    for i, (ex, ey, sx, sy) in enumerate(eyes):
        L(sx, sy, ex, ey + 1.5, C1, 1)
        eye = ellipse(xs, ys, ex, ey, 1.9, 2.1)
        ids[eye] = EYE
        if blink:
            ids[eye] = C1
            ids[eye & (np.abs(ys - ey) < 0.5 / s + 0.3)] = EYE
        else:
            ids[ellipse(xs, ys, ex + 0.6, ey - 0.7, 0.55, 0.55) & eye] = GL
        if i == 1:                                                             # the monocle
            ring = ellipse(xs, ys, ex, ey, 3.1, 3.3) & ~ellipse(xs, ys, ex, ey, 2.3, 2.5)
            ids[ring] = MON
            L(ex + 2.5, ey + 2.5, ex + 3, ey + 6, MON, 1)                      # its chain

    # --- claws: a big one at the front, a small one tucked below
    if mode == "wave":
        up = [0, 1, 1, 0][k]
        ax, ay = 38, 16 - up
        L(bx + 4, by - 1, ax - 1, ay + 3, C1, 2)
        claw = ellipse(xs, ys, ax, ay, 3.4, 3.0)
        ids[claw] = C1
        ids[claw & (ys < ay - 0.8)] = C0
        gap = [1, 0, 1, 0][k]                                                  # snip... snap
        if gap:
            ids[ellipse(xs, ys, ax + 2.2, ay - 0.2, 1.8, 0.7)] = E
        ids[ellipse(xs, ys, ax - 1.2, ay - 1.2, 0.7, 0.6) & claw] = CL
    else:
        sw = [0, 1, 0, 1][k] if mode == "walk" else 0
        ax, ay = 39 + sw * 0.5, 24 + bob
        L(bx + 4, by + 1, ax - 2, ay, C1, 2)
        claw = ellipse(xs, ys, ax, ay, 3.4, 2.8)
        ids[claw] = C1
        ids[claw & (ys < ay - 0.8)] = C0
        ids[claw & (ys > ay + 1.4)] = C2
        ids[ellipse(xs, ys, ax + 2.2, ay + 0.2, 1.6, 0.55)] = E                # the pincer gap
        ids[ellipse(xs, ys, ax - 1.2, ay - 1.0, 0.7, 0.6) & claw] = CL
    small = ellipse(xs, ys, 35.5, 30.5 + bob, 1.9, 1.5)
    ids[small] = C1
    ids[small & (ys < 30 + bob)] = C0
    return ids


def frame(mode, k, s=1, hd=False):
    """hd: drawn natively at 4x detail (s is then 4 for the sprite, 8 for the portrait): an outline
    of proportional weight and a soft dithered volume light on the shell and the crab."""
    ids = crab(mode, k, s)
    if not hd:
        b, _ = render(ids, PAL, OUTLINE)
        return b
    from prop_kit import hd_light
    b, _ = render(ids, PAL, OUTLINE, line=max(2, s // 2))
    shell = np.isin(ids, [S0, S1, S2, S3, SB])
    body = np.isin(ids, [C0, C1, C2, CL, LEG])
    b = hd_light(b, shell, 0.24, 2.2 * s, cell=max(2, s // 4))
    b = hd_light(b, body, 0.22, 1.25 * s, cell=max(2, s // 4))
    return b.astype(np.uint8)


def bubble():
    """A little speech bubble with a shell in it: the shop's open."""
    rows = [
        "..#########..",
        ".#.........#.",
        "#...........#",
        "#....sss....#",
        "#...sSSSs...#",
        "#..sSSsSSs..#",
        "#..sSsSsSs..#",
        "#...sssss...#",
        "#...........#",
        ".#.........#.",
        "..####.####..",
        "......#.#....",
        ".......#.....",
    ]
    col = {"#": (56, 30, 38, 255), ".": (255, 246, 228, 255), "s": (198, 98, 98, 255), "S": (255, 196, 150, 255)}
    img = np.zeros((len(rows), len(rows[0]), 4), np.uint8)
    for y, r in enumerate(rows):
        for x, c in enumerate(r):
            inside = 0 < y < 10 and 0 < x < 12 and not (y in (1, 9) and x in (1, 11))
            if c == "." and not inside and not (y == 11 and x == 7) and not (y == 10 and 6 <= x <= 6):
                continue
            img[y, x] = col[c]
    return img


def mystery():
    """The mystery shell: a closed scallop with a question mark."""
    h, w = 18, 20
    xs, ys = grid(h, w)
    ids = np.zeros((h, w), int)
    sh = ellipse(xs, ys, 9.5, 9, 8.5, 7.5) & (ys < 15)
    ids[sh] = S1
    ids[sh & (ys < 6)] = S0
    ribs = (np.abs(((np.arctan2(ys - 15, xs - 9.5) + math.pi) * 5) % 1 - 0.5) < 0.12) & sh
    ids[ribs] = S2
    ids[(ys >= 14) & (ys <= 16) & (np.abs(xs - 9.5) < 3)] = S2                # the hinge
    q = [".###.", "#...#", "...#.", "..#..", ".....", "..#.."]
    for y, r in enumerate(q):
        for x, c in enumerate(r):
            if c == "#":
                ids[4 + y, 7 + x] = MON
    b, _ = render(ids, PAL, OUTLINE)
    return b


def main_hd():
    """Native 4x (128 PPU): the walk/idle/wave sprites and the store portraits. The bubble and the
    mystery shell are tiny hand-placed icons: those go through the generic HD pipeline."""
    import hd_pipeline
    out = []
    for mode in ("walk", "idle", "wave"):
        for k in range(4):
            save(frame(mode, k, 4, True), OUT + f"{mode}_{k}.png"); out.append(OUT + f"{mode}_{k}.png")
    for mode in ("idle", "wave"):
        for k in range(4):
            save(frame(mode, k, 8, True), OUT + f"portrait_{mode}_{k}.png"); out.append(OUT + f"portrait_{mode}_{k}.png")
    hd_pipeline.register_native(out)
    print("Sheldon drawn at 4x:", len(out), "frames")


def main():
    for mode in ("walk", "idle", "wave"):
        for k in range(4):
            save(frame(mode, k), OUT + f"{mode}_{k}.png")
    for mode in ("idle", "wave"):
        for k in range(4):
            save(frame(mode, k, 2), OUT + f"portrait_{mode}_{k}.png")
    save(bubble(), OUT + "bubble.png")
    save(mystery(), OUT + "mystery.png")
    print("Sheldon drawn")


if __name__ == "__main__":
    import sys
    main_hd() if "--hd" in sys.argv else main()
