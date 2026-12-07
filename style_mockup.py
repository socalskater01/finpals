"""Style mock-up: the goldfish, Olive and the baby turtle drawn by ONE painter (pixel_painter.py),
next to how they look now. Writes Captures/style_mockup.png (real size) + _zoom.png. Touches no
game art.

    python style_mockup.py
"""
import math

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import pixel_painter as pp
from pixel_painter import Painter, to_screen


# ------------------------------------------------------------------ goldfish (traced from the game's slim goldfish, 152 x 88 file px)
def goldfish(k=0, Z=0.25):
    """laid out in the game sprite's file pixels (152 x 88), drawn at Z x that on the grid (1x: Z=0.25)."""
    p = Painter(int(156 * Z) + 2, int(90 * Z) + 2)
    P = lambda pts: [(x * Z + 1, y * Z + 1) for x, y in pts]
    flick = [0, 3, 0, -3][k]
    # forked tail
    p.poly("orange", P([(44, 36), (24, 14 + flick), (4, 8 + flick), (10, 24 + flick), (22, 45), (8, 68 + flick), (6, 84 + flick), (28, 78 + flick), (44, 56)]),
           grad=((44 * Z, 45 * Z, 0.8), (4 * Z, 45 * Z, 0.98)))
    # dorsal (rounded) and the bottom fin
    p.poly("orange", P([(62, 26), (64, 6), (72, 1), (84, 4), (92, 16), (108, 26)]), grad=((85 * Z, 26 * Z, 0.7), (75 * Z, 1 * Z, 0.98)))
    p.poly("orange", P([(56, 62), (54, 80), (60, 88), (74, 86), (78, 70), (88, 64)]), grad=((70 * Z, 62 * Z, 0.7), (64 * Z, 88 * Z, 0.98)))
    # body: a long dome with a pointed snout
    body = p.ellipse("orange", 94 * Z + 1, 46 * Z + 1, 58 * Z, 21 * Z, dome=0.55)
    p.lit[body] = np.clip(p.lit[body] * 0.7 + 0.3, 0, 1)            # mostly bright orange, shade only at the belly edge
    belly = body & (p.Y > 58 * Z + 1) & (p.X < 140 * Z)
    p.mat[belly] = "gold"
    p.lit[belly] = np.clip(p.lit[belly] + 0.4, 0, 0.86)
    # a sheen along the back, the gill line, THE eye
    p.mark(body & ~belly & (np.abs(p.Y - (34 * Z + 1)) < max(0.6, 2.5 * Z)) & (p.X > 52 * Z) & (p.X < 118 * Z), tone=3)
    p.line(P([(116, 30), (112, 40), (112, 52), (116, 62)]), 1, tone=1, only=body)
    p.eye(130 * Z + 1, 43 * Z + 1, 5.6 * Z, ring=True)
    return p.finish()


# ------------------------------------------------------------------ Olive (grid 88 x 88: olive_hd_art's layout x2)
def olive(Z=2.0):
    p = Painter(int(44 * Z), int(44 * Z))
    cx, hcy = 20.0 * Z, 18.0 * Z
    for i in range(6):                                              # six crawling arms
        s = (i - 2.5) / 2.5
        x0, y0 = cx + s * 5.5 * Z, 25.0 * Z
        reach = 0.3 + 0.2 * math.sin(i)
        pts = []
        for step in range(14):
            t = step / 13
            x = x0 + s * (7 + reach * 6) * Z * math.sin(t * 1.5) + (1.2 * reach * t * Z if s > 0 else -1.2 * reach * t * Z)
            y = y0 + t * (43 * Z - y0)
            if t > 0.8: x += s * (t - 0.8) * 10 * Z; y -= (t - 0.8) * 6 * Z
            pts.append((x, y))
        arm = p.tube("teal", pts, 2.4 * Z, 0.7 * Z)
        for j in (5, 9):                                            # a couple of suckers
            x, y = pts[j]
            p.mark(((p.X - x) ** 2 + (p.Y - y - 1.4 * Z) ** 2 <= (0.55 * Z) ** 2) & arm, color=pp.RAMPS["cream"][2])
    # the arm holding the potted sprout
    pts = [(cx + 7 * Z + t * 9 * Z, 24 * Z - t * 10 * Z + math.sin(t * 3) * 1.5 * Z) for t in np.linspace(0, 1, 12)]
    p.tube("teal", pts, 1.9 * Z, 0.9 * Z)
    px, py = cx + 16.5 * Z, 12 * Z
    p.poly("clay", [(px - 3.6 * Z, py + 0.5 * Z), (px + 3.6 * Z, py + 0.5 * Z), (px + 2.4 * Z, py + 5 * Z), (px - 2.4 * Z, py + 5 * Z)],
           grad=((px - 3 * Z, py, 0.75), (px + 3 * Z, py, 0.3)))
    p.ellipse("clay", px, py + 0.3 * Z, 4.4 * Z, 1.1 * Z, dome=0.3)
    p.tube("green", [(px, py), (px, py - 4 * Z)], max(0.6, 0.35 * Z), flat=True)
    for lx, ly, ang in ((-2.2, -2.0, 0.6), (2.2, -2.2, -0.6), (-1.0, -3.4, 0.9), (1.4, -3.6, -0.8)):
        p.ellipse("green", px + lx * Z, py + ly * Z, 1.4 * Z, 0.65 * Z, ang=ang)
    p.ellipse("pink", px, py - 5 * Z, 0.9 * Z, 0.9 * Z)
    p.mark((np.floor(p.X) == math.floor(px)) & (np.floor(p.Y) == math.floor(py - 5 * Z)), color=pp.RAMPS["gold"][2])
    # head (mantle) + spots
    head = p.ellipse("teal", cx, hcy, 8.6 * Z, 9.0 * Z, dome=0.6)
    for sx, sy, r in ((-4.5, -3.5, 0.7), (3.8, -4.6, 0.6), (5.6, 0.5, 0.5), (-6.0, 1.2, 0.5)):
        p.mark(((p.X - cx - sx * Z) ** 2 + (p.Y - hcy - sy * Z) ** 2 <= (r * Z) ** 2) & head, tone=1)
    # face: THE eye (with the cream ring on big characters), cheeks, smile
    ey = hcy + 2.5 * Z
    for ex in (cx - 3.6 * Z, cx + 3.6 * Z):
        p.eye(ex, ey, 1.3 * Z, ring=Z >= 2)
        chx = ex - 2.6 * Z if ex < cx else ex + 2.6 * Z
        p.mark(((p.X - chx) / (1.0 * Z)) ** 2 + ((p.Y - ey - 2.2 * Z) / (0.55 * Z)) ** 2 <= 1, color=pp.RAMPS["pink"][2])
    p.line([(cx - 1.3 * Z, ey + 2.6 * Z), (cx, ey + 3.4 * Z), (cx + 1.3 * Z, ey + 2.6 * Z)], max(1.0, 0.6 * Z), tone=0)
    # straw sun hat: brim, crown with a woven texture, a green band, a little sprout on top
    brim = p.ellipse("straw", cx + 0.5 * Z, hcy - 6.3 * Z, 13 * Z, 2.2 * Z, dome=0.5)
    crown = p.ellipse("straw", cx + 0.5 * Z, hcy - 9.3 * Z, 6.5 * Z, 3.6 * Z, dome=0.6, clip=(p.Y < hcy - 6.6 * Z))
    weave = (((p.ix + p.iy * 2) % 6) < 2) | (((p.iy) % 4) == 0)
    p.mark((brim | crown) & weave & ~(p.lit > 0.9), tone=1)
    p.mark(crown & (np.abs(p.Y - (hcy - 7.2 * Z)) < 0.9 * Z), color=pp.RAMPS["green"][1])
    top = hcy - 12.6 * Z
    p.tube("green", [(cx + 1.5 * Z, top + 1.5), (cx + 1.8 * Z, top - 3.5 * Z)], max(0.6, 0.35 * Z), flat=True)
    p.ellipse("green", cx + 0.4 * Z, top - 4.2 * Z, 1.3 * Z, 0.6 * Z, ang=0.5)
    p.ellipse("green", cx + 3.2 * Z, top - 4.8 * Z, 1.3 * Z, 0.6 * Z, ang=-0.4)
    return p.finish()


# ------------------------------------------------------------------ baby turtle (turtle3d's model, painted by the painter)
def turtle(roll=0.0, phase=0.0, glide=True, L=20, S=2):
    import turtle3d_art as T
    T.S = S                                                         # grid px per old art px
    size = (int(2.3 * L * T.S) // 2 * 2, int(2.0 * L * T.S) // 2 * 2)
    b = T.render(L, phase, roll=roll, glide=glide, size=size, raw=True)
    W, H = size
    p = Painter(W, H)
    names = {T.CARA: "green", T.UNDER: "moss", T.PLAS: "cream", T.SKIN: "teal", T.FLIP: "teal", T.EYE: "eye"}
    for k, name in names.items():
        m = b["mat"] == k
        p.mat[m] = name if name != "eye" else "teal"
    p.lit = np.clip(b["lit"] * 0.85 + (0.12 if S > 1 else 0.24), 0, 1)
    p.part = b["part"]
    from turtle3d_art import edges
    seams = edges(b["scute"], b["mat"] == T.CARA) | edges(b["plate"], b["mat"] == T.PLAS)
    cara = b["mat"] == T.CARA
    p.mark(seams, tone=0)
    if S <= 1:
        # 1x: each shell plate is ONE flat colour (from its mean light) with a lit top-left edge -
        # clean readable plates instead of per-pixel shading noise
        sc = b["scute"]
        for sid in np.unique(sc[cara & ~seams]):
            m = cara & ~seams & (sc == sid)
            t = int(np.digitize(min(1.0, p.lit[m].mean() + 0.18), (0.3, 0.62, 0.9)))
            t = max(1, min(2, t))
            p.mark(m, tone=t)
            up = np.roll(m, 1, 0); left = np.roll(m, 1, 1)
            edge = m & ~up
            p.mark(edge, tone=t + 1)
    else:
        p.mark(cara & (b["spec"] > 0.985) & ~seams, tone=3)
    p.mark(b["mat"] == T.UNDER, tone=0)
    # THE eye, placed at the centre of each visible eye ellipsoid
    em = b["mat"] == T.EYE
    if em.any():
        from collections import defaultdict
        for part in set(b["part"][em].tolist()):
            ys, xs = np.nonzero(em & (b["part"] == part))
            if len(xs) < 2: continue
            p.mat[em & (b["part"] == part)] = "teal"
            p.eye(xs.mean() + 0.5, ys.mean() + 0.5, 0.75 * S)
    img = p.finish()
    a = img[..., 3] > 0; ys, xs = np.nonzero(a)
    return img[max(0, ys.min() - 1):ys.max() + 2, max(0, xs.min() - 1):xs.max() + 2]


# ------------------------------------------------------------------ the board
def backdrop(W, H):
    """clean tank water on the same 2x grid: teal fading deeper, banded with an ordered dither."""
    g = np.zeros((H // 2, W // 2, 4), np.uint8)
    iy, ix = np.mgrid[0:H // 2, 0:W // 2]
    bands = [(30, 84, 92), (24, 70, 80), (20, 58, 68), (16, 46, 56), (14, 36, 46)]
    t = iy / (H // 2) * (len(bands) - 1) + (pp.BAYER[iy % 4, ix % 4] - 0.5) * 0.8
    g[..., :3] = np.array(bands)[np.clip(np.round(t).astype(int), 0, len(bands) - 1)]
    g[..., 3] = 255
    return to_screen(g)
def load(p):
    return np.array(Image.open(p).convert("RGBA"))


def trim(img):
    a = img[..., 3] > 0; ys, xs = np.nonzero(a)
    return img[ys.min():ys.max() + 1, xs.min():xs.max() + 1]


def main():
    now = [trim(load("Assets/Art/Fish/Goldfish/Swim/swim_0.png")), trim(load("Assets/Resources/Olive/idle_0.png")),
           trim(load("Assets/Resources/Critters/turtle_baby_roll0.png")), trim(load("Assets/Resources/Critters/turtle_baby_roll4.png"))]
    x2 = [to_screen(goldfish(0, Z=0.5)), to_screen(olive()), to_screen(turtle(0.0)), to_screen(turtle(math.pi / 2))]
    x1 = [to_screen(goldfish(0, Z=0.25), 4), to_screen(olive(1.0), 4), to_screen(turtle(0.0, S=1), 4), to_screen(turtle(math.pi / 2, S=1), 4)]
    rows = [("NOW", now), ("2X" + chr(10) + "BRIGHTER", x2), ("1X" + chr(10) + "BRIGHTER", x1)]
    names = ["GOLDFISH", "OLIVE", "BABY TURTLE", "TOP SHELL"]
    pad = 36
    colw = [max(r[1][i].shape[1] for r in rows) for i in range(4)]
    rowh = [max(a.shape[0] for a in r[1]) for r in rows]
    W = sum(colw) + pad * (len(colw) + 1) + 120 + 60
    H = 50 + sum(rowh) + pad * len(rows) + 80
    board = Image.fromarray(backdrop(W, H))
    dr = ImageDraw.Draw(board)
    try:
        font = ImageFont.truetype("Assets/Resources/PixelTank.ttf", 16)
    except Exception:
        font = ImageFont.load_default()
    dr.rectangle((0, 0, 118, H), fill=pp.DEEP[2] + (230,))
    x = 120 + pad
    for w, n in zip(colw, names):
        dr.text((x, 14), n, fill=pp.WHITE, font=font); x += w + pad
    y = 50
    for (label, imgs), h in zip(rows, rowh):
        dr.text((10, y + h // 2 - 10), label, fill=pp.WHITE, font=font)
        x = 120 + pad
        for a, w in zip(imgs, colw):
            board.alpha_composite(Image.fromarray(a), (x + (w - a.shape[1]) // 2, y + h - a.shape[0]))
            x += w + pad
        y += h + pad
    px0, py0 = 130, H - 60
    dr.text((px0, py0 - 20), "SHARED PALETTE (BRIGHTER RAMPS + YOUR JAR DARKS)", fill=pp.WHITE, font=font)
    for i, c in enumerate(pp.PALETTE):
        xx = px0 + (i % 40) * 14; yy = py0 + (i // 40) * 14
        dr.rectangle((xx, yy, xx + 12, yy + 12), fill=tuple(c) + (255,))
    board.save("Captures/style_mockup.png")
    board.resize((W * 2, H * 2), Image.NEAREST).save("Captures/style_mockup_zoom.png")
    print("mockup", board.size)


if __name__ == "__main__":
    main()
