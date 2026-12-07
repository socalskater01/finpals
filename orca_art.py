"""THE ORCA - the first TIDAL item: a friendly killer whale who swims past the tank every few minutes.
Crisp black and white so he pops against the water. Side view, facing right, 32 PPU.

  Assets/Resources/Tidal/orca_t{t}_f{k}.png  5 tilts (0 nose down .. 4 nose up) x 4 swim frames (tail + flipper)
  Assets/Resources/Tidal/obub_{i}.png, obub_pop_{i}.png   his big bubbles (4 sizes) and their pops
  Assets/Resources/UI/tidal_orca.png       shop icon
  Assets/Art/Tidal/orca_art.png            big shop picture (62 x 38, Tidal blue edge)

Run from the project root:  python orca_art.py
"""
import math

import numpy as np

import care_art as cr
from care_art import canvas, put, outline, save

BLACK, SHEEN, SHEEN2 = (20, 22, 30), (46, 56, 78), (70, 92, 128)
WHITE, WHITE2 = (246, 249, 252), (205, 220, 232)
SADDLE = (150, 162, 180)
OUT = (8, 10, 18)
TIDAL = (30, 111, 217)


def poly(im, pts, c):
    """Fill a polygon (list of (x, y))."""
    h, w = im.shape[:2]
    xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
    for y in range(max(0, int(min(ys))), min(h, int(max(ys)) + 2)):
        for x in range(max(0, int(min(xs))), min(w, int(max(xs)) + 2)):
            px, py = x + 0.5, y + 0.5
            inside = False
            j = len(pts) - 1
            for i in range(len(pts)):
                xi, yi = pts[i]; xj, yj = pts[j]
                if (yi > py) != (yj > py) and px < (xj - xi) * (py - yi) / (yj - yi) + xi:
                    inside = not inside
                j = i
            if inside:
                im[y, x] = tuple(c) + (255,)


def orca(s=1.0, k=0, edge=True):
    """s = scale (1 = the tank size, ~104 px long); k = swim frame 0..3."""
    W, H = int(round(106 * s)), int(round(48 * s))
    im = canvas(W, H)
    x0, x1 = 17 * s, 99 * s                       # tail stock .. nose
    cy0 = 25 * s

    def prof(u):
        """half-height and centre of the body at u (0 tail stock .. 1 nose)."""
        if u > 0.55:
            h = 13.0 * math.sqrt(max(0.0, 1 - ((u - 0.55) / 0.45) ** 2.2))
        else:
            h = 3.4 + 9.6 * (u / 0.55) ** 1.35
        return h * s, cy0 - 1.6 * s * math.sin(math.pi * u)

    # body: black above, the white belly and chin below
    for xi in range(W):
        u = (xi + 0.5 - x0) / (x1 - x0)
        if u < 0 or u > 1:
            continue
        h, cy = prof(u)
        for yi in range(H):
            d = (yi + 0.5 - cy) / max(h, 0.01)
            if abs(d) > 1:
                continue
            col = BLACK
            belly_from = 0.15 + 0.45 * max(0.0, (0.62 - u)) / 0.62 + 0.85 * max(0.0, 0.36 - u) / 0.14 if u > 0.22 else 2
            if u > 0.22 and d > belly_from and u < 0.985:
                col = WHITE if d < 0.85 or u > 0.6 else WHITE2
            if d < -0.55 and col == BLACK:
                col = SHEEN2 if d < -0.82 and 0.35 < u < 0.92 else SHEEN    # a blue sheen along the back
            im[yi, xi] = tuple(col) + (255,)

    # the grey saddle behind the dorsal fin
    for xi in range(W):
        u = (xi + 0.5 - x0) / (x1 - x0)
        if 0.30 < u < 0.46:
            h, cy = prof(u)
            for yi in range(H):
                d = (yi + 0.5 - cy) / h
                if -0.98 < d < -0.98 + 0.62 * math.sin((u - 0.30) / 0.16 * math.pi) ** 0.6:
                    im[yi, xi] = tuple(SADDLE) + (255,)

    # the famous white eye patch (an oval just above and behind the eye)
    ex, ey = x0 + 0.80 * (x1 - x0), cy0 - 3.2 * s
    for yi in range(H):
        for xi in range(W):
            dx, dy = (xi + 0.5 - ex) / (5.4 * s), (yi + 0.5 - ey) / (2.0 * s)
            if dx * dx + dy * dy <= 1 and im[yi, xi, 3]:
                im[yi, xi] = tuple(WHITE) + (255,)
    # a friendly eye at the front of the patch, and a little smile
    eyx, eyy = ex + 2.6 * s, ey + 0.7 * s
    if s >= 2:                                    # HD: a round eye with a catch-light, a smooth smile
        R = 1.15 * s
        yy, xx = np.mgrid[0:H, 0:W]
        ecx, ecy = eyx + 0.5 * s + 0.5, eyy - 0.3 * s + 0.5
        im[np.hypot(xx + 0.5 - ecx, yy + 0.5 - ecy) <= R] = (10, 10, 16, 255)
        im[np.hypot(xx + 0.5 - (ecx + R * 0.35), yy + 0.5 - (ecy - R * 0.35)) <= R * 0.34] = (236, 244, 255, 255)
        for i in range(int(30 * s)):
            u = 0.885 + i / (30 * s) * 0.10
            h, cy = prof(u)
            yv = cy + h * (0.18 + 0.12 * (i / (30 * s)))
            for t in range(max(2, int(s * 0.5))):
                put(im, x0 + u * (x1 - x0), yv + t, (120, 130, 150))
    else:
        put(im, eyx, eyy, (10, 10, 16)); put(im, eyx + 1, eyy, (10, 10, 16))
        if s >= 0.8:
            put(im, eyx, eyy - 1, (10, 10, 16)); put(im, eyx + 1, eyy - 1, (230, 240, 255))
        for i in range(int(9 * s)):
            u = 0.885 + i / (9 * s) * 0.10
            h, cy = prof(u)
            put(im, x0 + u * (x1 - x0), cy + h * (0.18 + 0.12 * (i / (9 * s))), (120, 130, 150))

    # tall dorsal fin, leaning back
    top = prof(0.5)
    fy = top[1] - top[0] + 1 * s
    poly(im, [(43 * s, fy + 1 * s), (57 * s, fy + 1 * s), (52 * s, fy - 6 * s), (46 * s, fy - 13.5 * s), (44.5 * s, fy - 12 * s), (46.5 * s, fy - 5 * s)], BLACK)
    poly(im, [(47 * s, fy - 4 * s), (51 * s, fy - 4 * s), (46.2 * s, fy - 12 * s)], SHEEN)

    # the flipper (paddles a little: frames)
    fa = [0.0, 0.25, 0.0, -0.25][k]
    px, py = x0 + 0.68 * (x1 - x0), cy0 + 6.5 * s
    L = 9 * s
    ang = math.radians(125) + fa
    tip = (px + math.cos(ang) * L, py + math.sin(ang) * L)
    side = (math.cos(ang + 1.57) * 2.6 * s, math.sin(ang + 1.57) * 2.6 * s)
    poly(im, [(px - side[0], py - side[1]), (px + side[0], py + side[1]), (tip[0] + side[0] * 0.4, tip[1] + side[1] * 0.4), (tip[0] - side[0] * 0.3, tip[1] - side[1] * 0.3)], BLACK)

    # tail flukes: the only big mover (up, level, down, level)
    dy = [0.0, -4.0, 0.0, 4.0][k] * s
    sx, sy = x0 + 1 * s, prof(0.01)[1]
    for i in range(int(6 * s) + 1):                        # the stock bends toward the flukes
        t = i / max(1, int(6 * s))
        cx, cyy = sx - t * 6 * s, sy + dy * t
        for j in (range(-3, 4) if s < 2 else np.arange(-3 * s, 3 * s + 1) / s):
            put(im, cx, cyy + j * s * (1 - t * 0.4), BLACK)
    fx, fyy = sx - 6 * s, sy + dy
    poly(im, [(fx + 1 * s, fyy - 1.6 * s), (fx - 8 * s, fyy - 8.5 * s + dy * 0.3), (fx - 11 * s, fyy - 7.5 * s + dy * 0.3), (fx - 5 * s, fyy), (fx - 11 * s, fyy + 7.5 * s + dy * 0.3),
              (fx - 8 * s, fyy + 8.5 * s + dy * 0.3), (fx + 1 * s, fyy + 1.6 * s)], BLACK)
    poly(im, [(fx - 1 * s, fyy - 1.5 * s), (fx - 6.5 * s, fyy - 5.3 * s + dy * 0.3), (fx - 5 * s, fyy - 1 * s)], SHEEN)

    return outline(im, OUT) if edge else im


def shop_art(spr):
    w, h = 62, 38
    im = cr.ca._water(w, h)
    sh, sw = spr.shape[:2]
    ox, oy = (w - sw) // 2, (h - sh) // 2
    for y in range(sh):
        for x in range(sw):
            if spr[y, x, 3] and 0 <= oy + y < h and 0 <= ox + x < w:
                im[oy + y, ox + x] = spr[y, x]
    for i, (bx, by) in enumerate(((10, 8), (14, 5), (50, 27), (53, 23), (47, 9))):    # a few bubbles
        put(im, bx, by, (200, 240, 255))
    edge = TIDAL + (255,)
    im[0, :] = edge; im[-1, :] = edge; im[:, 0] = edge; im[:, -1] = edge
    return im


TILTS = (-2, -1, 0, 1, 2)          # nose down .. nose up, 9 degrees a step
CW, CH = 116, 80                    # every frame on the same canvas so they line up (centre pivot)


def tilted(k, level):
    """the swim frame k tilted `level` steps (+ = nose up), drawn crisp: rotate the clean body, then outline."""
    from PIL import Image
    body = orca(1.0, k)
    body[(body[:, :, :3] == np.array(OUT)).all(axis=2)] = 0          # take the outline off, rotate, put it back
    im = Image.fromarray(body)
    im = im.rotate(level * 9, resample=Image.NEAREST, expand=True)
    out = np.zeros((CH, CW, 4), np.uint8)
    a = np.array(im)
    oy, ox = (CH - a.shape[0]) // 2, (CW - a.shape[1]) // 2
    out[oy:oy + a.shape[0], ox:ox + a.shape[1]] = a
    out[out[:, :, 3] < 128] = 0
    out[out[:, :, 3] >= 128, 3] = 255
    return outline(out, OUT)


def bubble(r):
    """a big glassy bubble of radius r: a thin bright rim, a soft inside, a highlight."""
    n = int(r * 2 + 3)
    im = canvas(n, n)
    c = n / 2
    for y in range(n):
        for x in range(n):
            d = math.hypot(x + 0.5 - c, y + 0.5 - c)
            if d <= r:
                if d > r - 1.1:
                    im[y, x] = (200, 245, 255, 235)
                else:
                    im[y, x] = (150, 220, 245, 55)
    hx, hy = c - r * 0.45, c - r * 0.45                      # the shine
    put(im, hx, hy, (255, 255, 255, 255))
    if r >= 4:
        put(im, hx + 1, hy, (255, 255, 255, 230)); put(im, hx, hy + 1, (255, 255, 255, 230))
    if r >= 7:
        put(im, hx + 2, hy, (255, 255, 255, 180)); put(im, hx, hy + 2, (255, 255, 255, 180))
    return im


def pop(r):
    """the bubble bursting: a broken ring of droplets."""
    n = int(r * 2 + 5)
    im = canvas(n, n)
    c = n / 2
    for a in range(0, 360, 30):
        rr = math.radians(a + 15)
        put(im, c + math.cos(rr) * (r + 1), c + math.sin(rr) * (r + 1), (215, 250, 255, 220))
    return im


def main():
    for k in range(4):
        for lv in TILTS:
            save(tilted(k, lv), "Assets/Resources/Tidal/orca_t%d_f%d.png" % (lv + 2, k))
    for i, r in enumerate((2.5, 4, 6, 9)):
        save(bubble(r), "Assets/Resources/Tidal/obub_%d.png" % i)
        save(pop(r), "Assets/Resources/Tidal/obub_pop_%d.png" % i)
    save(orca(0.4, 0), "Assets/Resources/UI/tidal_orca.png")
    save(shop_art(orca(0.55, 0)), "Assets/Art/Tidal/orca_art.png")
    print("orca art written")


# ------------------------------------------------------------------ native 4x (128 PPU)
HD = 4


def hd_edge(im, n=2):
    from fish_kit import outline_of
    a = im[..., 3] > 0
    ol = outline_of(a, n)
    im = im.copy(); im[ol] = OUT + (255,)
    return im


def tilted_hd(k, level):
    from PIL import Image
    body = orca(HD, k, edge=False)
    im = Image.fromarray(body).rotate(level * 9, resample=Image.NEAREST, expand=True)
    out = np.zeros((CH * HD, CW * HD, 4), np.uint8)
    a = np.array(im)
    oy, ox = (CH * HD - a.shape[0]) // 2, (CW * HD - a.shape[1]) // 2
    out[oy:oy + a.shape[0], ox:ox + a.shape[1]] = a
    out[out[:, :, 3] < 128] = 0
    out[out[:, :, 3] >= 128, 3] = 255
    return hd_edge(out)


def bubble_hd(r):
    n = int(r * 2 + 4)
    yy, xx = np.mgrid[0:n, 0:n]
    c = n / 2
    d = np.hypot(xx + 0.5 - c, yy + 0.5 - c)
    im = canvas(n, n)
    im[d <= r] = (150, 220, 245, 55)
    rim = (d <= r) & (d > r - max(1.6, r * 0.09))
    im[rim] = (200, 245, 255, 235)
    im[rim & (yy + 0.5 > c + r * 0.35)] = (160, 220, 245, 210)
    hx, hy = c - r * 0.42, c - r * 0.42
    im[np.hypot(xx + 0.5 - hx, yy + 0.5 - hy) <= max(1.0, r * 0.17)] = (255, 255, 255, 255)
    im[np.hypot(xx + 0.5 - (c + r * 0.3), yy + 0.5 - (c + r * 0.45)) <= max(0.8, r * 0.07)] = (235, 250, 255, 220)
    return im


def pop_hd(r):
    n = int(r * 2 + 5 * HD)
    yy, xx = np.mgrid[0:n, 0:n]
    c = n / 2
    im = canvas(n, n)
    for a in range(0, 360, 30):
        rr = math.radians(a + 15)
        dx, dy = c + math.cos(rr) * (r + HD), c + math.sin(rr) * (r + HD)
        im[np.hypot(xx + 0.5 - dx, yy + 0.5 - dy) <= HD * 0.55] = (215, 250, 255, 220)
    return im


def main_hd():
    import hd_pipeline
    from PIL import Image
    out = []

    def sv(im, p):
        save(im, p); out.append(p)

    for k in range(4):
        for lv in TILTS:
            sv(tilted_hd(k, lv), "Assets/Resources/Tidal/orca_t%d_f%d.png" % (lv + 2, k))
    for i, r in enumerate((2.5, 4, 6, 9)):
        sv(bubble_hd(r * HD), "Assets/Resources/Tidal/obub_%d.png" % i)
        sv(pop_hd(r * HD), "Assets/Resources/Tidal/obub_pop_%d.png" % i)
    sv(hd_edge(orca(0.4 * HD, 0, edge=False), 2), "Assets/Resources/UI/tidal_orca.png")
    water = np.array(Image.fromarray(shop_art(np.zeros((1, 1, 4), np.uint8))).resize((62 * HD, 38 * HD), Image.NEAREST))
    spr = hd_edge(orca(0.55 * HD, 0, edge=False), 2)
    sh, sw = spr.shape[:2]
    oy, ox = (38 * HD - sh) // 2, (62 * HD - sw) // 2
    m = spr[..., 3] > 0
    water[oy:oy + sh, ox:ox + sw][m] = spr[m]
    sv(water, "Assets/Art/Tidal/orca_art.png")
    hd_pipeline.register_native(out)
    print("orca drawn at 4x:", len(out))


if __name__ == "__main__":
    import sys
    if "--hd" in sys.argv: main_hd()
    else: main()
