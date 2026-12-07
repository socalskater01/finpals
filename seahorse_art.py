"""Three exotic seahorses (pixel art, 32 PPU), through the same fish pipeline as every species.

    python seahorse_art.py

  RAINBOW SEAHORSE  classic curly seahorse (bought in a random vivid colour each time)
  PYGMY SEAHORSE    tiny, pink, covered in little knobbly bumps
  LEAFY SEADRAGON   long snout, golden body, leafy frills all over that wave as it swims
Each swims UPRIGHT: the back fin flutters fast, the pectoral fin beats, the tail curls and uncurls.
Also a HOLD set (tail wrapped tight, as if holding the seagrass) used while it rests (SeahorseFx).
Output like every species: Assets/Art/Fish/<Name>/Swim/ (+ Swim/Hold/), shop.png, UI icons.
"""
import math

import numpy as np
from PIL import Image

from fish_kit import Species, crop, ellipse, finish, icon, line, noise, poly, tidy

UI = "Assets/Resources/UI/"


def catmull(pts, n=12):
    out = []
    for i in range(len(pts) - 1):
        p0 = pts[max(i - 1, 0)]; p1 = pts[i]; p2 = pts[i + 1]; p3 = pts[min(i + 2, len(pts) - 1)]
        for j in range(n):
            t = j / n
            out.append(tuple(0.5 * ((2 * p1[a]) + (-p0[a] + p2[a]) * t + (2 * p0[a] - 5 * p1[a] + 4 * p2[a] - p3[a]) * t * t
                                    + (-p0[a] + 3 * p1[a] - 3 * p2[a] + p3[a]) * t ** 3) for a in range(3)))
    out.append(pts[-1])
    return out


class Seahorse(Species):
    name = "seahorse"
    W, H = 28, 44
    PAD = 3
    outline = (70, 30, 20)
    eye_ring = (255, 240, 200)
    s = 1.0                     # overall scale of the drawing
    leafy = False
    bumpy = False
    hold = False
    volume, shine, scales = 0.35, 0.4, 0.0     # upright: gentle HD light, no scale arcs (it has rings)
    pal = dict(body=(255, 166, 56), light=(255, 214, 120), dark=(214, 112, 30), ring=(186, 88, 24),
               fin=(255, 222, 150), finline=(236, 170, 90))

    def draw(self):
        pass

    def frame(self, k, n=8):
        s = self.s
        CW, CH = self.canvas()
        S = self.S
        P = self.PAD * S
        p = 2 * math.pi * k / n
        iy, ix = np.mgrid[0:self.H * S, 0:self.W * S]
        xs, ys = (ix, iy) if S == 1 else ((ix + 0.5) / S - 0.5, (iy + 0.5) / S - 0.5)   # art coords (HD: fine grid)
        rgb = np.zeros((self.H * S, self.W * S, 3), int)
        a = np.zeros((self.H * S, self.W * S), bool)
        c = self.pal

        def paint(mask, col):
            rgb[mask] = col; a[mask] = True

        # ---- tail: a spiral that curls and uncurls a little (tighter loop while holding on)
        if self.hold:
            # wrapped tight round a stem, off to the back
            tcx, tcy, r0, turns, start = 8.2 * s, 36.5 * s, 3.2 * s, 1.5, -math.pi * 0.5
        else:
            curl = 0.1 * math.sin(p)
            tcx, tcy, r0, turns, start = 13.2 * s, 36.5 * s, (4.4 + 0.3 * math.sin(p)) * s, 1.25 + curl, math.pi
        tail = []
        for i in range(40):
            t = i / 39
            ang = start + t * turns * 2 * math.pi * (-1 if self.hold else 1)
            r = r0 * (1 - 0.72 * t)
            tail.append((tcx + math.cos(ang) * r, tcy + math.sin(ang) * r, (1.35 - 0.8 * t) * s))   # thin, so the curl shows
        # ---- the spine from the head down into the tail (radius along it)
        # the classic S: head forward, neck back, chest pushed out, belly tucking back into the tail
        spine = [(15.5 * s, 6.2 * s, 3.8 * s), (11.8 * s, 11 * s, 2.5 * s), (14.2 * s, 16.5 * s, 4.6 * s),
                 (13.6 * s, 22 * s, 4.1 * s), (10.6 * s, 27.5 * s, 2.4 * s), (9.4 * s, 31.5 * s, 1.6 * s)]
        spine = catmull(spine + [tail[0]]) + tail[1:]
        body = np.zeros_like(a)
        for (x, y, r) in spine:
            body |= ellipse(xs, ys, x, y, r, r)
        # ---- snout and crown
        snout_len = 9.5 if self.leafy else 7.2
        snout = line(xs, ys, 17 * s, 6.8 * s, (17 + snout_len) * s, 8.6 * s, 2.2 * s) | ellipse(xs, ys, (17 + snout_len) * s, 8.6 * s, 1.3 * s, 1.3 * s)
        crown = ellipse(xs, ys, 14.5 * s, 2.4 * s, 1.6 * s, 1.4 * s) | ellipse(xs, ys, 16.8 * s, 2.8 * s, 1.1 * s, 1.1 * s)
        body |= snout | crown
        # ---- back fin (flutters fast: the rays shift every frame)
        fin = poly(xs, ys, [(10 * s, 16.5 * s), (5.6 * s, 17.5 * s), (5.0 * s, 21 * s), (5.6 * s, 24 * s), (10 * s, 25 * s)]) & ~body
        paint(fin, c["fin"])
        paint(fin & (((xs + k) % 2) < 1), c["finline"])
        # ---- body colour: lit front belly, darker back, ringed segments down the body and tail
        paint(body, c["body"])
        paint(body & (xs + 0.5 > 14.5 * s) & (ys > 12 * s) & (ys < 26 * s), c["light"])
        paint(body & (xs + 0.5 < 11.5 * s) & (ys > 10 * s) & (ys < 28 * s), c["dark"])
        rings = body & ((ys % max(2, int(round(3 * s)))) < 1) & (ys > 11 * s) & (xs + 0.5 < 13.5 * s)   # ridges on the back half
        paint(rings, c["ring"])
        paint(snout, c["body"])
        paint(snout & (ys + 0.5 > 8.8 * s), c["dark"])
        paint(crown, c["light"])
        if self.bumpy:                                          # pygmy seahorse knobs
            n_ = noise(xs, ys, 5)
            paint(body & (n_ > 0.82), c["light"])
            paint(body & (n_ < 0.08), c["ring"])
            for (bx, by) in ((9, 13), (16, 19), (9, 22), (15, 25), (12, 9), (8, 29)):
                m = ellipse(xs, ys, bx * s, by * s, 1.2, 1.2) & ~body
                paint(m, c["light"])
        if self.leafy:                                          # leafy frills that wave as it swims
            leaves = [(8, 12, -0.9), (7, 20, -1.2), (8, 26, -1.0), (17, 14, 0.5), (18, 22, 0.8), (14, 30, 0.6),
                      (tail[20][0] / s, tail[20][1] / s, 1.4), (tail[32][0] / s, tail[32][1] / s, 2.2), (12, 4, -1.9)]
            for i, (lx, ly, ang) in enumerate(leaves):
                wav = 0.35 * math.sin(p + i * 1.3)
                aa = ang + wav
                ex, ey = lx + math.cos(aa) * 5.5, ly + math.sin(aa) * 5.5
                stalk = line(xs, ys, lx * s, ly * s, ex * s, ey * s, 1)
                leaf = ellipse(xs, ys, ex * s, ey * s, 2.3 * s, 1.5 * s)
                paint((stalk | leaf) & ~body, c["fin"])
                paint(leaf & ~body & (noise(xs, ys, i) > 0.55), c["finline"])
        # ---- pectoral fin behind the head (beats)
        pf = ellipse(xs, ys, 11.8 * s, 10.5 * s, (1.6 + 0.6 * math.sin(p * 2)) * s, 1.4 * s)
        paint(pf & ~snout, c["fin"])
        # ---- onto the canvas, eye, outline
        crgb = np.zeros((CH, CW, 3), int); ca = np.zeros((CH, CW), bool)
        crgb[P:P + self.H * S, P:P + self.W * S] = rgb; ca[P:P + self.H * S, P:P + self.W * S] = a
        if S > 1:
            kind = np.zeros((CH, CW), np.int8)
            kind[P:P + self.H * S, P:P + self.W * S] = np.where(body & ~snout, 1, np.where(a, 2, 0))
            crgb = self.hd_finish(crgb, ca, kind)
        self.stamp_eye(crgb, ca, P, P)
        crgb, ca = tidy(crgb, ca)
        self.stamp_eye(crgb, ca, P, P)
        return finish(crgb, ca, self.outline, self.line)


class RainbowSeahorse(Seahorse):
    name = "seahorse"
    eye = (14, 4)


class PygmySeahorse(Seahorse):
    name = "pygmy"
    W, H = 18, 29
    s = 0.64
    bumpy = True
    eye = (9, 2)
    outline = (90, 30, 60)
    eye_ring = (255, 220, 240)
    pal = dict(body=(246, 128, 176), light=(255, 196, 222), dark=(206, 84, 140), ring=(180, 66, 120),
               fin=(255, 190, 220), finline=(240, 140, 190))


class LeafySeadragon(Seahorse):
    name = "seadragon"
    W, H = 38, 48
    PAD = 5
    s = 1.0
    leafy = True
    eye = (14, 4)
    outline = (60, 50, 20)
    eye_ring = (255, 250, 200)
    pal = dict(body=(226, 186, 70), light=(252, 226, 120), dark=(176, 130, 44), ring=(230, 140, 90),
               fin=(170, 204, 80), finline=(222, 196, 70))


def export(cls, folder):
    sp = cls()
    out = f"Assets/Art/Fish/{folder}/Swim"
    frames = sp.export(out)
    held = cls(); held.hold = True
    held.export(out + "/Hold")
    S, L = sp.S, sp.line
    Image.fromarray(crop(frames["swim_2"])).save(f"Assets/Art/Fish/{folder}/shop.png")
    Image.fromarray(icon(frames["swim_2"], sp.outline, 26 * S, 18 * S, L)).save(UI + f"fish_{sp.name}.png")
    Image.fromarray(icon(frames["swim_0"], sp.outline, 43 * S, 27 * S, L)).save(UI + f"fish_{sp.name}_card.png")
    Image.fromarray(icon(frames["swim_0"], sp.outline, 15 * S, 9 * S, L)).save(UI + f"fish_{sp.name}_mini.png")
    print(sp.name, "canvas", sp.canvas())


if __name__ == "__main__":
    export(RainbowSeahorse, "Seahorse")
    export(PygmySeahorse, "Pygmy")
    export(LeafySeadragon, "Seadragon")
