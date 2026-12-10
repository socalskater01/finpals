"""OLIVE's GARDEN EELS, drawn with the shared FINPALS painter on the 1x grid (1 art px = 4x4 file px,
saved at 128 PPU).

    python eels_art.py

Then in Unity: FINPALS > Build Olive Items (import settings + prefabs).
"""
import math
import os

import numpy as np
from PIL import Image

import pixel_painter as pp
from pixel_painter import Painter, RAMPS, INK, WHITE, DEEP

ROOT = os.path.dirname(os.path.abspath(__file__))
CARE = "Assets/Resources/Care/"
UI = "Assets/Resources/UI/"
K = 4                                         # file px per art px

# a few extra ramps (shadow, base, lit, highlight)
RAMPS.update({
    "sand":   [(150, 112, 78), (214, 178, 124), (238, 210, 156), (255, 240, 200)],
    "red":    [(110, 18, 40), (206, 40, 56), (246, 86, 84), (255, 170, 150)],
    "aqua":   [(16, 70, 96), (30, 150, 170), (70, 206, 210), (176, 248, 240)],
    "lilac":  [(110, 90, 160), (190, 176, 232), (226, 218, 252), (255, 250, 255)],
    "skin":   [(170, 104, 96), (240, 176, 150), (252, 208, 180), (255, 236, 214)],
    "night":  [(14, 8, 24), (30, 16, 44), (46, 26, 66), (70, 44, 96)],
})

written = []


def save(img, rel):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(pp.to_screen(img, K)).save(path)
    written.append(rel)


def rect(p, mat, x0, y0, x1, y1, lit=0.55, grad=None, lines=True):
    return p.poly(mat, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], lit=lit, grad=grad, lines=lines)


def box(p, x0, y0, x1, y1):
    return (p.X >= x0) & (p.X < x1) & (p.Y >= y0) & (p.Y < y1)


# =========================================================== GARDEN EELS
EW, EH = 20, 46           # eel canvas: body comes up out of the bottom edge
EEL = {                   # variant: (body ramp, pattern, length)
    "a": ("cream", "spots", 40),
    "b": ("orange", "bands", 34),
    "c": ("pink", "spots", 30),
}


def eel(var, frame, blink=False):
    mat, pat, L = EEL[var]
    p = Painter(EW, EH)
    ph = frame / 6 * 2 * math.pi
    pts = []
    n = 12
    for i in range(n + 1):
        t = i / n                                            # 0 at the burrow, 1 at the head
        x = EW / 2 + 3.2 * (t ** 1.6) * math.sin(ph - t * 2.2) + 0.8 * math.sin(ph * 2 - t * 4) * t
        y = EH - t * (L - 6)
        pts.append((x, y))
    p.tube(mat, pts, 2.6, 2.4)
    hx, hy = pts[-1]
    dx = pts[-1][0] - pts[-3][0]
    # the head: a round, slightly bigger bulb, leaning the way the body sways
    p.ellipse(mat, hx + dx * 0.25, hy - 3, 4.8, 4.6)
    hx += dx * 0.25; hy -= 3
    body = p.mat == mat
    if pat == "spots":
        dark = RAMPS["brown"][0] if var == "a" else RAMPS["magenta"][1]
        for i, (x, y) in enumerate(pts[1:-2]):
            if i % 2 == 0:
                off = 1 if (i // 2) % 2 else -1
                p.mark(box(p, x + off - 0.5, y - 0.5, x + off + 0.5, y + 0.5) & body, color=dark)
    else:
        for i, (x, y) in enumerate(pts[1:-2]):
            if i % 3 == 1:
                p.mark(body & (np.abs(p.Y - y) < 1.0), color=RAMPS["cream"][3])
    # white belly line on the lit side
    for (x, y) in pts[2:-1]:
        p.mark(box(p, x - 2, y - 0.5, x - 1, y + 0.5) & body, tone=3)
    # big cute eyes + blush + a tiny smile
    look = 1 if dx >= 0 else -1
    ex = hx + look * 0.8
    if blink:
        p.mark(box(p, ex - 3, hy - 0.5, ex - 1, hy + 0.5) | box(p, ex + 1, hy - 0.5, ex + 3, hy + 0.5), color=INK)
    else:
        p.eye(ex - 2.1, hy - 0.4, 1.4)
        p.eye(ex + 2.1, hy - 0.4, 1.4)
    p.mark(box(p, ex - 4.5, hy + 1.5, ex - 2.5, hy + 2.5) | box(p, ex + 2.5, hy + 1.5, ex + 4.5, hy + 2.5), color=(246, 130, 150))
    p.mark(box(p, ex - 0.5, hy + 2, ex + 0.5, hy + 3), color=(120, 40, 60))
    return p.finish(outline=True)


MOW, MOH = 54, 12
HOLES = (11, 27, 43)      # burrow x (art px) in the mound


def mound(front):
    """the colony's sand mound. back: the mound + dark holes (behind the eels); front: the front
    lip of each hole (in front of the eels, hides where they go down)."""
    p = Painter(MOW, MOH)
    if not front:
        p.ellipse("sand", MOW / 2, 12, 26, 7, dome=0.7)
        for x in HOLES:
            p.ellipse("sand", x, 9, 6.5, 3.6, dome=0.8)
        for x in HOLES:
            p.ellipse("night", x, 7.4, 3.0, 1.3, dome=0, lines=False)
        # pebbles + a tiny shell
        p.ellipse("stone", 4, 10.5, 2, 1.4)
        p.ellipse("pink", 50, 10.5, 2, 1.5)
        p.ellipse("stone", 35, 11, 1.6, 1.2)
        return p.finish()
    for x in HOLES:
        p.poly("sand", [(x - 3.6, 8), (x + 3.6, 8), (x + 2.6, 9.4), (x - 2.6, 9.4)], lit=0.85, lines=False)
    return p.finish(outline=False)


def eel_icon():
    """the shop icon: three eels up out of their mound."""
    back = mound(False)
    canvas = np.zeros((40, MOW, 4), np.uint8)
    canvas[40 - MOH:] = back
    for var, x, f in (("a", HOLES[0], 1), ("b", HOLES[1], 3), ("c", HOLES[2], 5)):
        e = eel(var, f)
        vis = e[:EH - 2]                                    # head + the part above the hole
        vis = vis[np.nonzero(vis[..., 3].any(1))[0].min():]
        vis = vis[:{"a": 24, "b": 21, "c": 18}[var]]          # just the top of each eel (fits the shop card)
        top = 40 - MOH + 8 - vis.shape[0]
        x0 = x - EW // 2
        for yy in range(vis.shape[0]):
            for xx in range(EW):
                if vis[yy, xx, 3] and 0 <= top + yy < 40 and 0 <= x0 + xx < MOW:
                    canvas[top + yy, x0 + xx] = vis[yy, xx]
    fr = mound(True)
    m = fr[..., 3] > 0
    canvas[40 - MOH:][m] = fr[m]
    ys, xs = np.nonzero(canvas[..., 3])
    return canvas[ys.min():, :]


# =========================================================== write
def main():
    for var in EEL:
        for f in range(6):
            save(eel(var, f), CARE + "eel_%s_%d.png" % (var, f))
            save(eel(var, f, blink=True), CARE + "eel_%s_blink_%d.png" % (var, f))
    save(mound(False), CARE + "eel_mound_back.png")
    save(mound(True), CARE + "eel_mound_front.png")
    save(eel_icon(), UI + "olive_garden_eels.png")
    import hd_pipeline
    hd_pipeline.register_native(written)
    print(len(written), "files")


if __name__ == "__main__":
    main()
