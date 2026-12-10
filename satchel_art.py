"""The EXPLORER'S SATCHEL - every little treasure fish can bring home from an expedition - plus the
satchel button and the TREASURE CHEST decoration. Drawn with the shared FINPALS painter on the 1x grid
(1 art px = 4x4 file px, saved at 128 PPU).

    python satchel_art.py          # art + a preview sheet (mockups/satchel_preview.png)

  Assets/Resources/Satchel/<id>.png      one 16x16 icon per find (ids match Satchel.FINDS in Satchel.cs)
  Assets/Resources/UI/satchel.png        the satchel button (a leather explorer's bag)
  Assets/Resources/Satchel/chest_shut / chest_mid / chest_open_0..2 / chest_glow   the treasure chest
  Assets/Resources/UI/satchel_chest.png  its icon in the DECOR list

ADDING A FIND: add a line to Satchel.FINDS (Satchel.cs), add a function here that draws it and put it
in FINDS below with the same id, run this script, then FINPALS > Build Satchel.
"""
import math
import os

import numpy as np
from PIL import Image

import pixel_painter as pp
from pixel_painter import Painter, RAMPS, INK, WHITE
import olive_items_art as oi                        # shared extra ramps (crystal, volt, moon, foam...) + halo/star
import hd_pipeline

ROOT = os.path.dirname(os.path.abspath(__file__))
OUT = "Assets/Resources/Satchel/"
written = []

RAMPS.update({
    "leather": [(70, 36, 22), (128, 70, 38), (176, 108, 60), (214, 152, 96)],
    "wood":    [(60, 32, 22), (112, 62, 36), (158, 96, 52), (196, 136, 78)],
    "iron":    [(40, 44, 60), (80, 88, 110), (130, 140, 160), (190, 200, 214)],
    "obsid":   [(14, 10, 30), (40, 30, 70), (80, 66, 130), (150, 140, 210)],
    "lava":    [(120, 30, 20), (220, 90, 30), (255, 170, 60), (255, 236, 150)],
    "ruby":    [(110, 20, 50), (200, 40, 80), (250, 100, 130), (255, 200, 210)],
    "sapph":   [(20, 30, 110), (40, 80, 200), (100, 160, 250), (210, 236, 255)],
    "tide":    [(20, 60, 140), (30, 150, 210), (110, 230, 240), (230, 255, 255)],
})


def save(img, rel):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(pp.to_screen(img, 4)).save(path)
    written.append(rel)


def dot(p, cx, cy, r, color, only=None):
    m = (p.X - cx) ** 2 + (p.Y - cy) ** 2 <= r * r
    if only is not None: m &= only
    p.mark(m, color=color)
    return m


def shine(p, x, y, only=None):
    dot(p, x, y, 0.55, WHITE, only)


B = (0.08, 0.35, 0.75)


# ================================================================ KELP FOREST
def swirl_shell():
    p = Painter(16, 16)
    p.ellipse("cream", 8, 9, 6.2, 5.4, dome=0.6)
    s = p.mat == "cream"
    for k in range(24):
        a = k * 0.5; r = 5.2 - k * 0.2
        if r < 0.4: break
        dot(p, 8 + math.cos(a) * r, 9 + math.sin(a) * r * 0.85, 0.5, RAMPS["orange"][1], s)
    shine(p, 5.5, 6.5, s)
    return p.finish(bands=B)


def lucky_pebble():
    p = Painter(16, 16)
    # a heart-shaped pebble
    p.ellipse("stone", 6, 7, 3.6, 3.4, dome=0.6)
    p.ellipse("stone", 10, 7, 3.6, 3.4, dome=0.6)
    p.poly("stone", [(2.6, 7.6), (13.4, 7.6), (8, 14)], lit=0.5)
    s = p.mat == "stone"
    p.mark(s & (p.X + p.Y < 11), color=RAMPS["stone"][3])
    dot(p, 9.5, 9.5, 0.7, RAMPS["green"][2], s)
    shine(p, 5, 5.5, s)
    return p.finish(bands=B)


def bottle():
    p = Painter(16, 16)
    p.ellipse("glow", 8, 9.5, 5.6, 3.6, ang=-0.5, dome=0.5)
    p.tube("glow", [(11.5, 6.5), (13.6, 4.0)], 1.3, 1.1)
    p.tube("brown", [(13.6, 4.0), (14.6, 2.8)], 1.0, 1.0)
    g = p.mat == "glow"
    p.poly("straw", [(5, 8.6), (10, 6.6), (11, 9.2), (6, 11.4)], lit=0.8)       # the rolled-up note
    p.line([(6, 9.6), (10.2, 7.8)], 0.5, color=RAMPS["orange"][1])
    shine(p, 5, 8, g)
    return p.finish(bands=B)


def brass_button():
    p = Painter(16, 16)
    p.ellipse("gold", 8, 8, 6, 6, dome=0.7)
    g = p.mat == "gold"
    ring = ((p.X - 8) ** 2 + (p.Y - 8) ** 2 <= 16) & ((p.X - 8) ** 2 + (p.Y - 8) ** 2 >= 9)
    p.mark(ring & g, color=RAMPS["gold"][1])
    for cx, cy in ((6.8, 6.8), (9.2, 6.8), (6.8, 9.2), (9.2, 9.2)):
        dot(p, cx, cy, 0.6, INK, g)
    shine(p, 5, 4.6, g)
    return p.finish(bands=B)


def mermaid_comb():
    p = Painter(16, 16)
    p.poly("pink", [(2, 4), (14, 4), (13, 8), (3, 8)], lit=0.7)
    for x in range(3, 14, 2):
        p.poly("pink", [(x - 0.4, 8), (x + 0.6, 8), (x + 0.4, 13.5), (x - 0.2, 13.5)], lit=0.6)
    pk = p.mat == "pink"
    dot(p, 8, 5.8, 1.3, RAMPS["moon"][2], pk)                  # a pearl set in it
    shine(p, 7.6, 5.4, pk)
    for x in (4.5, 11.5): dot(p, x, 6, 0.6, RAMPS["tide"][2], pk)
    return p.finish(bands=B)


# ================================================================ TWILIGHT REEF
def sand_dollar():
    p = Painter(16, 16)
    p.ellipse("cream", 8, 8, 6.4, 6.2, dome=0.5)
    s = p.mat == "cream"
    for k in range(5):
        a = -math.pi / 2 + k * 2 * math.pi / 5
        p.line([(8 + math.cos(a) * 1.2, 8 + math.sin(a) * 1.2), (8 + math.cos(a) * 4.2, 8 + math.sin(a) * 4.2)], 0.9, color=RAMPS["straw"][1], only=s)
    dot(p, 8, 8, 0.7, RAMPS["straw"][1], s)
    return p.finish(bands=B)


def glow_twig():
    p = Painter(16, 16)
    p.tube("magenta", [(8, 15), (8, 9), (5, 5), (4, 2)], 1.1, 0.7)
    p.tube("magenta", [(8, 10), (11, 6), (12, 2.5)], 0.9, 0.6)
    p.tube("magenta", [(6, 7), (3, 6)], 0.7, 0.5)
    m = p.mat == "magenta"
    for cx, cy in ((4, 2), (12, 2.5), (3, 6), (8.3, 11)):
        dot(p, cx, cy, 0.8, RAMPS["glow"][3], m)
    return p.finish(bands=B)


def gold_coin():
    p = Painter(16, 16)
    p.ellipse("gold", 8, 8, 6, 6, dome=0.8)
    g = p.mat == "gold"
    ring = ((p.X - 8) ** 2 + (p.Y - 8) ** 2 >= 18) & g
    p.mark(ring, color=RAMPS["gold"][1])
    oi.star(p, "gold", 8, 8.2, 2.8)                            # a star stamped in the middle
    shine(p, 5, 5, g)
    return p.finish(bands=B)


def moon_shell():
    p = Painter(16, 16)
    p.ellipse("moon", 8, 8.5, 6.2, 5.8, dome=0.7)
    s = p.mat == "moon"
    for k in range(22):
        a = k * 0.55; r = 4.8 - k * 0.22
        if r < 0.5: break
        dot(p, 8.4 + math.cos(a) * r, 8.4 + math.sin(a) * r, 0.45, RAMPS["crystal"][1], s)
    dot(p, 8.4, 8.4, 1.0, RAMPS["plum"][1], s)
    shine(p, 5, 5.4, s)
    return p.finish(bands=B)


def lantern_seed():
    p = Painter(16, 16)
    p.ellipse("glow", 8, 9, 4, 5, dome=0.6)
    g = p.mat == "glow"
    p.tube("green", [(8, 4.4), (8.6, 2.6), (10.4, 1.6)], 0.6, 0.4)
    p.tube("green", [(8.4, 3.0), (6.2, 2.4)], 0.5, 0.3)
    p.mark(g & ((p.X - 8) ** 2 / 4 + (p.Y - 9.5) ** 2 / 9 <= 1), color=RAMPS["glow"][3])
    dot(p, 8, 9.4, 1.0, WHITE, g)
    return p.finish(bands=B)


# ================================================================ THE ABYSS
def obsidian():
    p = Painter(16, 16)
    p.poly("obsid", [(3, 12), (5, 4), (9, 2), (13, 6), (12.6, 12.4), (8, 14)], lit=0.7)
    o = p.mat == "obsid"
    p.line([(5, 4), (8, 8.6), (13, 6)], 0.5, color=RAMPS["obsid"][3], only=o)
    p.line([(8, 8.6), (8, 14)], 0.5, color=RAMPS["obsid"][0], only=o)
    shine(p, 6.4, 5.4, o)
    return p.finish(bands=B)


def angler_lure():
    p = Painter(16, 16)
    p.tube("brown", [(2, 15), (3.6, 8), (7, 4), (10.6, 4.4)], 0.7, 0.5)
    p.ellipse("glow", 11.6, 6.6, 2.8, 2.8, dome=0.4)
    g = p.mat == "glow"
    dot(p, 11.6, 6.6, 1.4, WHITE, g)
    for cx, cy in ((11.6, 2.0), (15.0, 6.6), (8.2, 6.6), (11.6, 11.2)):
        dot(p, cx, cy, 0.5, RAMPS["glow"][3])
    return p.finish(bands=B)


def compass():
    p = Painter(16, 16)
    p.ellipse("gold", 8, 8.6, 6.2, 6.2, dome=0.6)
    p.ellipse("cream", 8, 8.6, 4.6, 4.6, dome=0.3)
    c = p.mat == "cream"
    p.poly("orange", [(8, 4.8), (9, 8.6), (7, 8.6)], lit=0.8)
    p.poly("stone", [(8, 12.4), (9, 8.6), (7, 8.6)], lit=0.6)
    dot(p, 8, 8.6, 0.6, INK)
    p.ellipse("gold", 8, 1.8, 1.3, 1.2, dome=0.5)
    shine(p, 5.4, 6, c)
    return p.finish(bands=B)


def abyss_crystal():
    p = Painter(16, 16)
    p.poly("crystal", [(8, 1), (11, 6), (10, 14.6), (6, 14.6), (5, 6)], lit=0.8)
    p.poly("crystal", [(3.4, 7), (5.8, 9), (5.6, 14.6), (3, 14.6), (2.4, 9.4)], lit=0.6)
    p.poly("crystal", [(12.4, 8), (14, 10), (13.4, 14.6), (11, 14.6), (11.2, 10)], lit=0.6)
    c = p.mat == "crystal"
    p.line([(8, 1.6), (8, 14)], 0.5, color=RAMPS["crystal"][3], only=c)
    shine(p, 7, 5, c)
    return p.finish(bands=B)


def serpent_scale():
    p = Painter(16, 16)
    p.poly("teal", [(8, 1), (14, 6), (12.6, 12), (8, 15), (3.4, 12), (2, 6)], lit=0.7)
    t = p.mat == "teal"
    for y in (5.0, 8.4, 11.8):
        p.line([(3.4, y), (8, y + 2.4), (12.6, y)], 0.6, color=RAMPS["tide"][2], only=t)
    shine(p, 5.6, 4.4, t)
    dot(p, 10.6, 6.4, 0.5, RAMPS["tide"][3], t)
    return p.finish(bands=B)


# ================================================================ THE TRENCH
def vent_stone():
    p = Painter(16, 16)
    p.ellipse("obsid", 8, 9.4, 6.2, 5.4, dome=0.5)
    o = p.mat == "obsid"
    p.line([(3.6, 8), (6.4, 10), (8.4, 7), (11, 11), (12.6, 8.4)], 0.8, color=RAMPS["lava"][2], only=o)
    p.line([(8.4, 7), (8, 4.6)], 0.6, color=RAMPS["lava"][1], only=o)
    dot(p, 6.4, 10, 0.6, RAMPS["lava"][3], o)
    return p.finish(bands=B)


def pocket_watch():
    p = Painter(16, 16)
    p.ellipse("gold", 8, 9.2, 6, 6, dome=0.6)
    p.ellipse("cream", 8, 9.2, 4.4, 4.4, dome=0.3)
    c = p.mat == "cream"
    p.line([(8, 9.2), (8, 6)], 0.6, color=INK, only=c)
    p.line([(8, 9.2), (10.4, 10.4)], 0.6, color=INK, only=c)
    for k in range(4):
        a = k * math.pi / 2
        dot(p, 8 + math.cos(a) * 3.5, 9.2 + math.sin(a) * 3.5, 0.4, RAMPS["stone"][1], c)
    p.ellipse("gold", 8, 2.4, 1.4, 1.3, dome=0.5)
    shine(p, 5.4, 6.6, c)
    return p.finish(bands=B)


def ammonite():
    p = Painter(16, 16)
    p.ellipse("clay", 8, 8.4, 6.6, 6.2, dome=0.6)
    s = p.mat == "clay"
    for k in range(9):
        a = k * 0.9
        r0 = 6.0 * math.exp(-0.16 * k)
        p.line([(8.3 + math.cos(a) * r0 * 0.35, 8.4 + math.sin(a) * r0 * 0.35), (8.3 + math.cos(a) * r0, 8.4 + math.sin(a) * r0)], 0.5, color=RAMPS["clay"][0], only=s)
    dot(p, 8.3, 8.4, 0.9, RAMPS["clay"][0], s)
    shine(p, 4.6, 5.2, s)
    return p.finish(bands=B)


def gold_seahorse():
    p = Painter(16, 16)
    p.tube("gold", [(9, 4), (10, 7), (9, 10.6), (7, 12.4), (6.6, 14.4), (8.4, 15)], 1.8, 0.6)
    p.ellipse("gold", 8.4, 3.4, 2.2, 2.0, dome=0.7)
    p.tube("gold", [(7, 3.6), (4.4, 4.4)], 0.8, 0.6)                      # snout
    g = p.mat == "gold"
    p.tube("gold", [(10.6, 6), (12.4, 7.4), (11, 9)], 0.7, 0.5)          # fin
    dot(p, 8.8, 3.0, 0.5, INK, g)
    shine(p, 9.6, 6.2, g)
    dot(p, 3.0, 2.0, 0.5, WHITE); dot(p, 13.4, 12.4, 0.5, WHITE)
    return p.finish(bands=B)


def fallen_star():
    p = Painter(16, 16)
    oi.star(p, "gold", 8, 8.6, 6.6, inner=0.48)
    s = p.mat == "gold"
    oi.star(p, "moon", 8, 8.6, 3.4, inner=0.48)
    dot(p, 6.8, 9.4, 0.5, INK); dot(p, 9.2, 9.4, 0.5, INK)               # a sleepy little face
    dot(p, 6.0, 10.6, 0.5, RAMPS["pink"][2]); dot(p, 10.0, 10.6, 0.5, RAMPS["pink"][2])
    shine(p, 6.2, 5.6, s)
    return p.finish(bands=B)


def tide_heart():
    p = Painter(16, 16)
    p.ellipse("tide", 5.6, 6.2, 3.6, 3.4, dome=0.7)
    p.ellipse("tide", 10.4, 6.2, 3.6, 3.4, dome=0.7)
    p.poly("tide", [(2.0, 7.0), (14.0, 7.0), (8, 14.6)], lit=0.6)
    t = p.mat == "tide"
    for k in range(3):                                                     # a wave running through it
        y = 7.4 + k * 2.2
        p.line([(3 + k, y), (5.4 + k * 0.5, y - 1.0), (8, y), (10.6 - k * 0.5, y - 1.0), (13 - k, y)], 0.6, color=RAMPS["tide"][3 - (k % 2)], only=t)
    shine(p, 4.6, 4.8, t)
    return p.finish(bands=B)


# ================================================================ SUNKEN WRECK
def ship_bell():
    p = Painter(16, 16)
    p.poly("gold", [(5, 4), (11, 4), (12.4, 11), (14, 13), (2, 13), (3.6, 11)], lit=0.7)
    g = p.mat == "gold"
    p.tube("brown", [(6.6, 3.6), (8, 1.4), (9.4, 3.6)], 0.6, 0.6)
    p.line([(3, 11.4), (13, 11.4)], 0.6, color=RAMPS["gold"][1], only=g)
    dot(p, 8, 14.2, 1.2, RAMPS["gold"][1])
    shine(p, 6.4, 6, g)
    return p.finish(bands=B)


def spyglass():
    p = Painter(16, 16)
    p.tube("brown", [(2, 13), (8, 7)], 1.9, 1.9)
    p.tube("gold", [(7.4, 7.6), (11.4, 3.6)], 1.5, 1.5)
    p.tube("gold", [(11, 4), (13.6, 1.4)], 1.9, 1.9)
    p.line([(4.4, 10.6), (5.4, 11.6)], 0.6, color=RAMPS["gold"][2])
    dot(p, 13.8, 1.6, 0.9, RAMPS["sapph"][2])
    return p.finish(bands=B)


def chest_key():
    p = Painter(16, 16)
    p.ellipse("gold", 4.6, 4.6, 3.2, 3.2, dome=0.6)
    p.mat[(p.X - 4.6) ** 2 + (p.Y - 4.6) ** 2 <= 1.6] = ""                  # the hole in the bow
    p.tube("gold", [(6.6, 6.6), (13.6, 13.6)], 0.9, 0.9)
    p.poly("gold", [(11, 13.6), (12.6, 12), (14, 13.4), (12.4, 15)], lit=0.6)
    p.poly("gold", [(9.2, 11.8), (10.8, 10.2), (12, 11.4), (10.4, 13)], lit=0.6)
    dot(p, 4.6, 2.0, 0.6, RAMPS["ruby"][2])
    shine(p, 3.0, 3.4)
    return p.finish(bands=B)


def pirate_crown():
    p = Painter(16, 16)
    p.poly("gold", [(2, 13), (2, 5), (5, 8.6), (8, 3.4), (11, 8.6), (14, 5), (14, 13)], lit=0.7)
    g = p.mat == "gold"
    p.line([(2, 11.4), (14, 11.4)], 0.8, color=RAMPS["gold"][1], only=g)
    dot(p, 8, 9.0, 1.2, RAMPS["ruby"][2], g)
    dot(p, 4.6, 10.0, 0.8, RAMPS["sapph"][2], g)
    dot(p, 11.4, 10.0, 0.8, RAMPS["glow"][2], g)
    for x, y in ((2, 5), (8, 3.4), (14, 5)): dot(p, x, y, 0.8, RAMPS["moon"][2])
    return p.finish(bands=B)


def mermaid_locket():
    p = Painter(16, 16)
    p.line([(3, 1), (8, 6), (13, 1)], 0.5, color=RAMPS["gold"][2])
    p.ellipse("gold", 8, 10, 5, 5.2, dome=0.6)
    p.ellipse("pink", 8, 10, 3.4, 3.6, dome=0.4)
    k = p.mat == "pink"
    # a tiny mermaid tail etched on it
    p.tube("teal", [(8, 8), (8.4, 10.4), (7.6, 12)], 0.7, 0.4)
    p.poly("teal", [(6.4, 12.8), (7.6, 11.6), (9.0, 12.8)], lit=0.6)
    shine(p, 6.4, 8.4, k)
    return p.finish(bands=B)


# id -> (function, zone)  (zone only matters for the preview sheet; the game's list is Satchel.cs)
FINDS = [
    ("swirl_shell", swirl_shell), ("lucky_pebble", lucky_pebble), ("message_bottle", bottle), ("brass_button", brass_button), ("mermaid_comb", mermaid_comb),
    ("sand_dollar", sand_dollar), ("glow_twig", glow_twig), ("gold_coin", gold_coin), ("moon_shell", moon_shell), ("lantern_seed", lantern_seed),
    ("obsidian", obsidian), ("angler_lure", angler_lure), ("old_compass", compass), ("abyss_crystal", abyss_crystal), ("serpent_scale", serpent_scale),
    ("vent_stone", vent_stone), ("pocket_watch", pocket_watch), ("ammonite", ammonite), ("gold_seahorse", gold_seahorse), ("fallen_star", fallen_star), ("tide_heart", tide_heart),
    ("ship_bell", ship_bell), ("spyglass", spyglass), ("chest_key", chest_key), ("pirate_crown", pirate_crown), ("mermaid_locket", mermaid_locket),
]


# ================================================================ the satchel button
def satchel():
    """15x14: a leather explorer's satchel with a flap, a brass buckle and a strap."""
    p = Painter(15, 14)
    p.tube("leather", [(2.4, 6), (4.4, 1.6), (10.6, 1.6), (12.6, 6)], 0.7, 0.7)       # strap
    p.poly("leather", [(1.4, 5.4), (13.6, 5.4), (13, 13.2), (2, 13.2)], lit=0.6)     # bag
    p.poly("leather", [(1.2, 5), (13.8, 5), (13.2, 9.6), (7.5, 10.6), (1.8, 9.6)], lit=0.9)   # flap
    flap = (p.mat == "leather") & (p.Y < 10.4) & (p.Y > 5)
    p.line([(1.6, 9.6), (7.5, 10.6), (13.4, 9.6)], 0.5, color=RAMPS["leather"][0])
    p.poly("gold", [(6.4, 9), (8.6, 9), (8.6, 11.6), (6.4, 11.6)], lit=0.7)          # buckle
    dot(p, 7.5, 10.3, 0.45, RAMPS["leather"][0])
    p.mark(flap & (p.Y < 6.2) & (p.X > 2.4) & (p.X < 12.6), color=RAMPS["leather"][3])
    return p.finish(bands=B)


# ================================================================ the treasure chest decoration
CW, CH = 34, 30


def chest(state, fill=0):
    """state: 'shut', 'mid' (lid lifting, light leaking out) or 'open' (with fill 0..2 of treasure)."""
    p = Painter(CW, CH)
    x0, x1, top, bot = 3.0, 31.0, 17.0, 29.4
    if state == "open":
        # the lid leaning back, showing its dark inside, then the treasure heaped inside
        p.poly("wood", [(x0 + 1, top), (x0 + 2.4, 6.0), (x1 - 2.4, 6.0), (x1 - 1, top)], lit=0.25)
        lid = p.mat == "wood"
        for bx in (8.2, 25.8): p.line([(bx, top), (bx + (0.4 if bx < 17 else -0.4), 6.4)], 1.4, color=RAMPS["gold"][1], only=lid)
        p.line([(x0 + 2.4, 6.4), (x1 - 2.4, 6.4)], 1.0, color=RAMPS["gold"][1], only=lid)
        p.poly("wood", [(x0 + 1, top - 2), (x1 - 1, top - 2), (x1 - 1, top + 2), (x0 + 1, top + 2)], lit=0.0)
        p.mark((p.Y > top - 2.6) & (p.Y < top + 2) & (p.X > x0 + 1.4) & (p.X < x1 - 1.4), color=(30, 16, 12))
        heap = {0: 17.2, 1: 14.4, 2: 11.0}[fill]
        if fill > 0:
            p.ellipse("gold", 17, top + 1.5, 12.6, top + 1.5 - heap, dome=0.7)
        for k in range(5 + fill * 6):                     # coins on the heap
            rng = np.random.default_rng(k * 7 + fill)
            cx = 6.5 + rng.random() * 21; cy = top - (top - heap) * (1 - ((cx - 17) / 12.6) ** 2) * rng.random() + 0.6
            dot(p, cx, cy, 1.2, RAMPS["gold"][2 + (k % 2)])
            dot(p, cx - 0.3, cy - 0.3, 0.4, WHITE)
        if fill >= 1:
            dot(p, 12, heap + 3.6, 1.4, RAMPS["ruby"][2]); dot(p, 11.6, heap + 3.2, 0.5, WHITE)
            dot(p, 22.4, heap + 4.4, 1.3, RAMPS["sapph"][2]); dot(p, 22.0, heap + 4.0, 0.5, WHITE)
        if fill >= 2:
            dot(p, 17, heap + 1.0, 1.6, RAMPS["moon"][2]); dot(p, 16.5, heap + 0.5, 0.6, WHITE)
            p.tube("gold", [(5, top + 0.4), (3.4, top + 3.4)], 0.8, 0.7)          # a necklace spilling over
            for k in range(4): dot(p, 5 - k * 0.5, top + 0.6 + k * 1.0, 0.6, RAMPS["moon"][2])
            dot(p, 27.6, heap + 5.4, 1.2, RAMPS["glow"][2])
    # the chest body (front)
    p.poly("wood", [(x0, top), (x1, top), (x1 - 0.4, bot), (x0 + 0.4, bot)], lit=0.6)
    body = (p.mat == "wood") & (p.Y >= top)
    for y in (21.0, 25.2):
        p.line([(x0 + 0.6, y), (x1 - 0.6, y)], 0.4, color=RAMPS["wood"][0], only=body)       # planks
    for bx in (8.2, 25.8):
        p.poly("gold", [(bx - 1.2, top), (bx + 1.2, top), (bx + 1.2, bot), (bx - 1.2, bot)], lit=0.7)
    p.poly("gold", [(x0, top), (x1, top), (x1, top + 1.6), (x0, top + 1.6)], lit=0.8)
    p.poly("gold", [(x0 + 0.4, bot - 1.4), (x1 - 0.4, bot - 1.4), (x1 - 0.4, bot), (x0 + 0.4, bot)], lit=0.5)
    if state != "open":
        # the domed lid
        lift = 1.4 if state == "mid" else 0.0
        arc = [(x0, top - lift)] + [(17 + 14 * math.cos(a), top - lift - 7.4 * math.sin(a)) for a in np.linspace(math.pi * 0.98, 0.02, 12)] + [(x1, top - lift)]
        p.poly("wood", arc, lit=0.75)
        lid = (p.mat == "wood") & (p.Y < top - lift)
        for bx in (8.2, 25.8):
            p.mark(lid & (np.abs(p.X - bx) < 1.25), color=RAMPS["gold"][2])
        p.mark(lid & (p.Y > top - lift - 1.6), color=RAMPS["gold"][1])
        if state == "mid":
            p.mark((p.Y >= top - lift) & (p.Y < top) & (p.X > x0 + 1) & (p.X < x1 - 1), color=RAMPS["gold"][3])
    # the lock plate
    p.poly("gold", [(14.6, top + 0.4), (19.4, top + 0.4), (19.4, top + 5.6), (17, top + 6.8), (14.6, top + 5.6)], lit=0.8)
    dot(p, 17, top + 2.6, 0.8, INK)
    p.line([(17, top + 2.6), (17, top + 4.6)], 0.6, color=INK)
    img = p.finish(bands=B)
    return img


def chest_glow():
    return oi.halo(CW, CH, 17, 12, 16, 11, (255, 214, 110))


# ================================================================ preview + main
def main():
    for fid, f in FINDS:
        save(f(), OUT + fid + ".png")
    save(satchel(), "Assets/Resources/UI/satchel.png")
    save(chest("shut"), OUT + "chest_shut.png")
    save(chest("mid"), OUT + "chest_mid.png")
    for k in range(3): save(chest("open", k), OUT + f"chest_open_{k}.png")
    g = chest_glow()
    Image.fromarray(pp.to_screen(g, 4)).save(os.path.join(ROOT, OUT + "chest_glow.png")); written.append(OUT + "chest_glow.png")
    save(chest("shut"), "Assets/Resources/UI/satchel_chest.png")
    hd_pipeline.register_native(written)

    # preview sheet: all finds in rows of 5-6 + the satchel + the chest states, on navy, x3
    tiles = [pp.to_screen(f(), 1) for _, f in FINDS]
    S = 3
    sheet = Image.new("RGBA", ((16 * 6 + 7 * 4) * S + 200 * S, 5 * 22 * S + 20 * S), (22, 30, 60, 255))
    rows = [5, 5, 5, 6, 5]
    i = 0
    for r, n in enumerate(rows):
        for c in range(n):
            im = Image.fromarray(tiles[i]).resize((16 * S, 16 * S), Image.NEAREST)
            sheet.alpha_composite(im, ((4 + c * 20) * S, (4 + r * 22) * S)); i += 1
    sat = Image.fromarray(pp.to_screen(satchel(), 1)).resize((15 * S * 2, 14 * S * 2), Image.NEAREST)
    sheet.alpha_composite(sat, (130 * S, 4 * S))
    for k, st in enumerate([("shut", 0), ("mid", 0), ("open", 0), ("open", 1), ("open", 2)]):
        im = Image.fromarray(pp.to_screen(chest(*st), 1)).resize((CW * S, CH * S), Image.NEAREST)
        sheet.alpha_composite(im, ((130 + (k % 2) * 38) * S, (36 + (k // 2) * 32) * S))
    os.makedirs(os.path.join(ROOT, "mockups"), exist_ok=True)
    sheet.save(os.path.join(ROOT, "mockups/satchel_preview.png"))
    print(len(written), "files")


if __name__ == "__main__":
    main()
