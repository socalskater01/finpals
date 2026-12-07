"""Draw six exotic fish species and generate all their sprites.

    python fish_species_art.py

For each species -> Assets/Art/Fish/<Name>/Swim/ (swim, tilt, Depth85, Depth70 — see fish_kit)
plus <Name>/shop.png (unlock-window picture) and Assets/Resources/UI/fish_<id>.png (shop icon).
The Pufferfish also gets Swim/Puffed/ (its puffed-up spiky ball, used when it's startled).
"""
import os

import numpy as np
from PIL import Image

from fish_kit import Species, crop, ellipse, erode, finish, grid, icon, line, noise, poly, strip

UI = "Assets/Resources/UI/"


def shade(ys, top, mid, bot, y0, y1):
    """Vertical 3-tone shading between rows y0..y1 (light back, darker belly)."""
    t = (ys + 0.5 - y0) / max(y1 - y0, 1)
    return np.where(t[..., None] < 0.3, np.array(top), np.where(t[..., None] < 0.72, np.array(mid), np.array(bot)))


# =============================================================================== CLOWNFISH
class Clownfish(Species):
    name = "clownfish"
    W, H = 36, 22
    outline = (44, 20, 14)
    eye, eye_ring = (28, 8), (255, 200, 120)
    tail_joint = 8
    tail_amp, fin_amp, low_amp = 1.6, 1.0, 1.0

    def draw(self):
        xs, ys = self.xs, self.ys
        O = shade(ys, (255, 176, 70), (250, 132, 26), (214, 92, 18), 3, 19)
        BLACK, WHITE = (34, 22, 22), (252, 252, 246)
        body = ellipse(xs, ys, 19.5, 11, 13.5, 7.6)
        self.body.paint(body, O)
        # three white bands edged in black (head, middle, tail)
        for (bx, w, bulge) in ((25.5, 2.2, 0.06), (17.5, 2.4, -0.05), (9.5, 1.4, 0.0)):
            cx = bx + bulge * (ys + 0.5 - 11) ** 2
            band = np.abs(xs + 0.5 - cx) <= w / 2 + 0.2
            edge = (np.abs(xs + 0.5 - cx) <= w / 2 + 1.2) & ~band
            self.body.paint(body & edge, BLACK).paint(body & band, WHITE)
        # rounded fins, orange with black margins
        fin_o = (246, 130, 30)

        def fin(part, mask):
            rim = mask & ~(ellipse(xs, ys, 0, 0, 1, 1))
            inner = erode(mask, max(1, self.S // 2))     # black margin: 1 art px at 32 PPU, 2px at HD
            part.paint(mask, BLACK).paint(inner, fin_o)

        tail = poly(xs, ys, [(8.5, 9), (2, 3.5), (0.5, 6), (2.5, 11), (0.5, 16), (2, 18.5), (8.5, 13)])
        fin(self.tail, tail & ~body)
        dors = (ellipse(xs, ys, 13, 4.2, 5, 3.2) | ellipse(xs, ys, 21.5, 3.8, 5.2, 3.5)) & (ys < 5)
        fin(self.upper, dors & ~body)
        low = (ellipse(xs, ys, 12.5, 18.2, 4, 2.8) | ellipse(xs, ys, 20, 18.4, 2.4, 2.6)) & (ys > 16)
        fin(self.lower, low & ~body)
        pect = ellipse(xs, ys, 23, 12.8, 2.6, 1.6)
        self.pect.paint(pect, (255, 170, 60)).paint(pect & (xs + 0.5 < 21.2), BLACK)


# =============================================================================== BETTA
class Betta(Species):
    name = "betta"
    W, H = 42, 31
    PAD = 4
    outline = (20, 16, 52)
    eye, eye_ring = (33, 11), (170, 220, 255)
    tail_joint = 16
    tail_amp, fin_amp, low_amp = 2.0, 1.4, 1.6
    flow = 1.2

    def draw(self):
        xs, ys = self.xs, self.ys
        body = ellipse(xs, ys, 26, 13, 10.5, 4.8) | ellipse(xs, ys, 34, 12.2, 3.2, 3.2)
        self.body.paint(body, shade(ys, (140, 210, 255), (72, 132, 236), (40, 80, 190), 8, 18))
        self.body.paint(body & (noise(xs, ys, 5) > 0.86), (180, 240, 255))            # iridescent scales
        J = 16.5

        def veil(mask, part, cx, cy, reach):
            d = np.hypot(xs + 0.5 - cx, ys + 0.5 - cy) / reach
            c = np.where(d[..., None] < 0.35, np.array((66, 96, 226)),
                np.where(d[..., None] < 0.62, np.array((104, 70, 210)),
                np.where(d[..., None] < 0.86, np.array((176, 54, 150)), np.array((230, 60, 86)))))
            ang = np.arctan2(ys + 0.5 - cy, xs + 0.5 - cx)
            ray = (np.abs(((ang * 9) % 1) - 0.5) < 0.09) & (d > 0.25)
            c = np.where(ray[..., None], c * 0.72, c).astype(int)
            part.paint(mask, c)

        tail = poly(xs, ys, [(J, 10), (9, 3), (3, 1), (0.5, 6), (0, 14), (1, 22), (4, 29), (10, 27), (J, 17)])
        veil(tail & ~body, self.tail, J, 13.5, 17)
        dors = poly(xs, ys, [(27, 9.5), (24, 4), (18, 2.5), (15, 5), (16.5, 10)])
        veil(dors & ~body, self.upper, 26, 11, 12)
        anal = poly(xs, ys, [(31, 16), (26, 23), (19, 29), (14, 27), (15, 21), (18, 16.5)])
        veil(anal & ~body, self.lower, 28, 15, 15)
        self.lower.paint(line(xs, ys, 29, 17, 27, 25, 1) & ~body, (230, 60, 86))    # thin pelvic streamer
        pect = ellipse(xs, ys, 29.5, 14.5, 2, 1.4)
        self.pect.paint(pect, (160, 220, 255))


# =============================================================================== ANGELFISH
class Angelfish(Species):
    name = "angelfish"
    W, H = 32, 42
    outline = (38, 42, 56)
    eye, eye_ring = (25, 18), (220, 70, 50)
    tail_joint = 10
    tail_amp, fin_amp, low_amp = 1.2, 1.3, 1.3
    flow = 0.7

    def draw(self):
        xs, ys = self.xs, self.ys
        body = ellipse(xs, ys, 18.5, 20, 9.5, 9.5) | poly(xs, ys, [(24, 17), (30.5, 19.2), (30.5, 21), (24, 23)])
        self.body.paint(body, shade(ys, (246, 248, 252), (214, 220, 230), (176, 184, 198), 11, 29))
        STRIPE = (36, 38, 48)

        def stripes(part, mask):
            for (sx, w) in ((24.5, 1.6), (18, 2.4), (11.5, 1.6)):
                part.paint(mask & (np.abs(xs + 0.5 - sx - (ys - 20) * 0.08) <= w / 2), STRIPE)

        stripes(self.body, body)
        FIN = (206, 210, 222)
        dors = poly(xs, ys, [(22.5, 12), (15, 3), (11, 0.3), (9.5, 1.5), (12.5, 11.5)])
        self.upper.paint(dors & ~body, FIN); stripes(self.upper, dors & ~body)
        anal = poly(xs, ys, [(22.5, 28), (15, 37), (11, 41.5), (9.5, 40.5), (12.5, 28.5)])
        self.lower.paint(anal & ~body, FIN); stripes(self.lower, anal & ~body)
        for x0 in (20.5, 21.5):                                                     # long pelvic threads
            self.lower.paint(line(xs, ys, x0, 27, x0 - 5, 40, 1) & ~body & ~anal, (230, 234, 240))
        tail = poly(xs, ys, [(10.5, 17), (3, 12), (1.5, 14), (3.5, 20), (1.5, 26), (3, 28), (10.5, 23)])
        self.tail.paint(tail & ~body, FIN)
        self.tail.paint(tail & ~body & (((xs + ys) % 3) < 1), (180, 186, 200))


# =============================================================================== DISCUS
class Discus(Species):
    name = "discus"
    W, H = 36, 34
    outline = (26, 40, 64)
    eye, eye_ring = (27, 14), (230, 70, 40)
    tail_joint = 6
    tail_amp, fin_amp, low_amp = 1.3, 0.8, 0.8

    def draw(self):
        xs, ys = self.xs, self.ys
        body = ellipse(xs, ys, 18.5, 17, 12.5, 12.5) | ellipse(xs, ys, 30.2, 16.2, 2.4, 2.2)
        TURQ = shade(ys, (120, 236, 236), (54, 200, 212), (30, 150, 176), 5, 29)
        self.body.paint(body, TURQ)
        wave = np.sin((ys + 0.5) * 0.95 + np.sin((xs + 0.5) * 0.33) * 1.7)
        self.body.paint(body & (wave > 0.55), (234, 96, 52))
        self.body.paint(body & (wave > 0.55) & (noise(xs, ys, 2) > 0.8), (255, 150, 80))
        for bx in (12, 18, 24):                                                     # faint vertical bars
            self.body.paint(body & (np.abs(xs + 0.5 - bx) < 0.6) & (noise(xs, ys, 9) > 0.35), (40, 120, 150))
        FIN = (224, 88, 50)
        skirt = ellipse(xs, ys, 18.5, 17, 14.5, 14.5) & ~ellipse(xs, ys, 18.5, 17, 12.5, 12.5)
        top = skirt & (ys < 13) & (xs > 7) & (xs < 27)
        bot = skirt & (ys > 21) & (xs > 7) & (xs < 27)
        self.upper.paint(top, FIN).paint(top & ((xs % 3) < 1), (80, 210, 220))
        self.lower.paint(bot, FIN).paint(bot & ((xs % 3 >= 1) & (xs % 3 < 2)), (80, 210, 220))
        tail = poly(xs, ys, [(6.5, 14.5), (1.5, 10.5), (0.5, 12.5), (2, 17), (0.5, 21.5), (1.5, 23.5), (6.5, 19.5)])
        self.tail.paint(tail & ~body, (80, 200, 214))
        self.pect.paint(ellipse(xs, ys, 23, 19, 1.6, 2.2), (150, 240, 240))


# =============================================================================== LIONFISH
class Lionfish(Species):
    name = "lionfish"
    W, H = 46, 36
    PAD = 3
    outline = (52, 16, 20)
    eye, eye_ring = (37, 15), (240, 90, 60)
    tail_joint = 16
    tail_amp, fin_amp, low_amp = 1.2, 1.1, 1.8
    flow = 0.6
    pect_flap = 0

    def draw(self):
        xs, ys = self.xs, self.ys
        body = ellipse(xs, ys, 27, 19, 11.5, 5.8) | ellipse(xs, ys, 37, 17.5, 4.5, 4.2)
        bands = ((xs + 0.5 + (ys - 19) * 0.25) // 2) % 3
        col = np.where(bands[..., None] == 0, np.array((150, 36, 40)),
              np.where(bands[..., None] == 1, np.array((246, 228, 206)), np.array((222, 84, 62))))
        self.body.paint(body, col)
        RED, CREAM, MEM = (214, 60, 52), (248, 238, 222), (236, 170, 158)

        def spine(part, x0, y0, x1, y1):
            m = line(xs, ys, x0, y0, x1, y1, 1)
            seg = (np.hypot(xs + 0.5 - x0, ys + 0.5 - y0) // 2) % 2
            part.paint(m & (seg == 0), RED).paint(m & (seg == 1), CREAM)
            return m

        # tall striped dorsal spines (spaced out so each reads) with a low membrane at their base
        mem = poly(xs, ys, [(17, 14.5), (19, 11.5), (33, 11), (34, 14)])
        self.upper.paint(mem & ~body, MEM)
        for i, x in enumerate(range(18, 36, 3)):
            spine(self.upper, x + 0.5, 14, x - 4.5, 0.8 + (i % 2) * 2.5)
        # huge feathery pectoral fans sweeping down and back (the signature look): separate rays
        for i, ang in enumerate(np.linspace(12, 78, 7)):             # down and back from the gill
            a = np.radians(ang)
            L = 14 + (i % 2) * 2.5
            x1, y1 = 27.5 - np.cos(a) * L, 22 + np.sin(a) * L * 0.9
            spine(self.lower, 27.5, 22, x1, min(y1, 35))
        fan = poly(xs, ys, [(27.5, 22), (15, 25.5), (23, 34)])
        self.lower.paint(fan & ~body & ~self.lower.m, (244, 196, 186))
        tail = poly(xs, ys, [(16.5, 16.5), (8, 11), (5.5, 13), (7.5, 19), (5.5, 25), (8, 27), (16.5, 21.5)])
        self.tail.paint(tail & ~body, (240, 200, 190)).paint(tail & ~body & (noise(xs, ys, 4) > 0.6), (200, 60, 56))


# =============================================================================== PUFFERFISH
class Pufferfish(Species):
    """Golden-brown puffer with dark speckles and spikes. Three inflation levels share one canvas:
    0 = relaxed (short spikes lying back), 1 = half puffed, 2 = a full spiky ball (PufferFx
    steps through them when it's stressed or startled)."""
    name = "pufferfish"
    W, H = 38, 36                      # room for the full ball (every level on the same canvas)
    outline = (52, 32, 14)
    eye_ring = (255, 244, 210)
    tail_amp, fin_amp, low_amp = 1.4, 0.8, 0.8
    pect_flap = 1
    level = 0

    def draw(self):
        xs, ys = self.xs, self.ys
        TOP, MID, LOW, BELLY, SPOT = (222, 172, 84), (194, 138, 58), (160, 108, 44), (246, 230, 186), (96, 60, 26)
        SPIKE, SPIKE_D = (250, 226, 160), (170, 118, 50)
        cx, cy, rx, ry, spike, step, self.eye, tail_x = [
            (21, 17, 11.5, 7.8, 3.0, 24, (28, 13), 11),
            (20.5, 17.5, 12.8, 10.5, 3.4, 22.5, (27, 13), 9),
            (20, 18, 13.2, 13.2, 4.2, 20, (26, 13), 7)][self.level]
        self.tail_joint = tail_x
        body = ellipse(xs, ys, cx, cy, rx, ry)
        rel = (ys + 0.5 - (cy - ry)) / (2 * ry)
        col = np.where(rel[..., None] < 0.3, np.array(TOP), np.where(rel[..., None] < 0.55, np.array(MID), np.array(LOW)))
        self.body.paint(body, col)
        belly = body & (rel > 0.62)
        self.body.paint(belly, BELLY)
        # round leopard spots of varied size on a jittered grid (anchored to the body, so they stay
        # put while it swims); at HD they are real round blotches, not square noise cells
        rng = np.random.RandomState(31 + self.level)
        spots = np.zeros_like(body)
        for gy in np.arange(cy - ry, cy + ry, 2.6):
            for gx in np.arange(cx - rx, cx + rx, 2.9):
                if rng.rand() < 0.5: continue
                r = 0.55 + rng.rand() * 0.75
                spots |= ellipse(xs, ys, gx + rng.rand() * 1.6, gy + rng.rand() * 1.4, r * 1.15, r)
        self.body.paint(body & ~belly & spots, SPOT)
        self.body.paint(body & ~belly & (noise(xs, ys, 8) > 0.93), SPOT)
        # spikes all round (relaxed: short ones lying back along the body)
        for i, deg in enumerate(np.arange(0, 360, step)):
            a = np.radians(deg)
            ex, ey = np.cos(a), np.sin(a)
            if self.level == 0 and (ey > 0.75 or ex > 0.8):
                continue                                   # relaxed: none on the belly or face
            back = 0.55 if self.level == 0 else 0.0        # relaxed spikes point backward
            x0, y0 = cx + ex * (rx - 0.6), cy + ey * (ry - 0.6)
            x1, y1 = x0 + (ex - back) * spike, y0 + ey * spike
            m = line(xs, ys, x0, y0, x1, y1, 1) & ~body
            part = self.tail if x1 < tail_x else self.upper if y1 < cy else self.lower
            part.paint(m, SPIKE if i % 2 == 0 else SPIKE_D)
        tail = poly(xs, ys, [(tail_x, cy - 2), (tail_x - 5.5, cy - 6), (tail_x - 7, cy - 4), (tail_x - 5.5, cy),
                             (tail_x - 7, cy + 4), (tail_x - 5.5, cy + 6), (tail_x, cy + 2)])
        self.tail.paint(tail & ~body & ~self.tail.m, (210, 158, 70))
        self.tail.paint(tail & ~body & (((xs + ys) % 3) < 1), (176, 122, 48))
        if self.level == 0:
            self.upper.paint(ellipse(xs, ys, 13.5, cy - 7.2, 3, 2.2) & (ys < cy - 6) & ~body & ~self.upper.m, (200, 146, 62))
            self.lower.paint(ellipse(xs, ys, 13.5, cy + 7.2, 3, 2.2) & (ys > cy + 6) & ~body & ~self.lower.m, (236, 214, 164))
        self.pect.paint(ellipse(xs, ys, cx + rx * 0.3, cy + 1, 2.0, 2.4), (236, 196, 110))


def puffer_level(level):
    p = Pufferfish.__new__(Pufferfish)
    p.level = level
    Species.__init__(p)
    return p


SPECIES = [Clownfish, Betta, Angelfish, Discus, Lionfish, Pufferfish]


def main(only=None):
    for cls in SPECIES:
        if only and cls.name != only:
            continue
        sp = cls()
        folder = sp.name.capitalize()
        out = f"Assets/Art/Fish/{folder}/Swim"
        frames = sp.export(out)
        S, L = sp.S, sp.line
        Image.fromarray(crop(frames["swim_2"])).save(f"Assets/Art/Fish/{folder}/shop.png")
        Image.fromarray(icon(frames["swim_2"], sp.outline, 26 * S, 18 * S, L)).save(UI + f"fish_{sp.name}.png")
        Image.fromarray(icon(frames["swim_0"], sp.outline, 43 * S, 27 * S, L)).save(UI + f"fish_{sp.name}_card.png")   # fish card / roster
        Image.fromarray(icon(frames["swim_0"], sp.outline, 15 * S, 9 * S, L)).save(UI + f"fish_{sp.name}_mini.png")    # slider knob
        print(sp.name, "canvas", sp.canvas(), "->", out)
        if cls is Pufferfish:
            puffer_level(1).export(out + "/Half")          # halfway inflated
            puffer_level(2).export(out + "/Puffed")        # the full spiky ball
            print("  half + puffed sets ->", out)
    # goldfish icon for the shop list too, and the FISH tab logo
    import fish_kit
    S, L = fish_kit.DETAIL, fish_kit.LINE_HD if fish_kit.DETAIL > 1 else 1
    gold = np.array(Image.open("Assets/Art/Fish/Goldfish/Swim/swim_2.png").convert("RGBA"))
    Image.fromarray(icon(gold, (78, 40, 27), 26 * S, 18 * S, L)).save(UI + "fish_goldfish.png")
    tab = icon(gold, (78, 40, 27), 12 * S, 8 * S, L)
    Image.fromarray(tab).save(UI + "fish_tab.png")


if __name__ == "__main__":
    import sys
    main(sys.argv[1] if len(sys.argv) > 1 else None)       # e.g. python fish_species_art.py pufferfish
