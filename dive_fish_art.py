"""THE DIVE-ONLY FISH - three deep-sea species that only hatch from eggs your fish bring back from dives.

    python dive_fish_art.py          then in Unity: FINPALS > Build Dive Fish

  LANTERNFIN  (Twilight Reef / Abyss eggs)  a slim plum-and-navy fish with a stiff lure arching over
              its head, the bulb glowing teal; a line of teal freckles down its side
  STARBELLY   (Abyss eggs)                  a deep, silvery-violet hatchet of a fish with a big eye and a
              row of glowing gold star spots along its belly
  GHOSTWING   (Trench eggs, the rarest)     a pale pearly fish with huge see-through wing fins edged in
              pastel pink and blue, and glowing pearl spots

Drawn with the shared fish_kit parts rig at the 1x look (detail 1: one art pixel = 4 x 4 file pixels at
128 PPU, the same grid as every other fish), then finished by pixelize.py (painter palette lift and the
selective outline). Glow pixels are painted in exact KEY colours on the still BODY part; the
FishTank/SunveilShimmer material makes the _SunKey pixels breathe and the _GlintKey pixels twinkle.

Output: Assets/Art/Fish/<Name>/Swim/swim_0..7 + turn_in/out_0..3, <Name>/shop.png,
        Assets/Resources/UI/fish_<id>.png / _card / _mini, and ArtSource/dive_fish_keys.json
"""
import glob
import json
import os
import shutil

import numpy as np
from PIL import Image

import fish_kit
from fish_kit import Species, crop, ellipse, icon, line, noise, poly

fish_kit.DETAIL = 1
UI = "Assets/Resources/UI/"
K = 4                                   # file px per art px (128 PPU)

# glow keys (must survive untouched: re-stamped after the pixelize pass)
TEAL_GLOW = (120, 255, 226)
GOLD_GLOW = (255, 236, 120)
PEARL_GLOW = (236, 226, 255)
PINK_SPARK = (255, 186, 236)


def shade(ys, top, mid, bot, y0, y1):
    t = np.clip((ys + 0.5 - y0) / max(y1 - y0, 1), 0, 1)[..., None]
    top, mid, bot = (np.array(c, float) for c in (top, mid, bot))
    return np.where(t < 0.5, top + (mid - top) * (t / 0.5), mid + (bot - mid) * ((t - 0.5) / 0.5)).round().astype(int)


# =============================================================================== LANTERNFIN
class Lanternfin(Species):
    name = "lanternfin"
    W, H = 42, 32
    PAD = 3
    detail = 1
    outline = (26, 12, 40)
    eye, eye_ring = (33, 16), (120, 255, 226)
    tail_joint = 11
    tail_amp, fin_amp, low_amp = 1.4, 0.9, 0.9
    sun_key, glint_key = TEAL_GLOW, PINK_SPARK
    glow = (TEAL_GLOW, (60, 200, 200), (230, 255, 250))     # key, glow colour, glint flash

    def draw(self):
        xs, ys = self.xs, self.ys
        body = ellipse(xs, ys, 25, 19.5, 12.5, 6.2) | ellipse(xs, ys, 34.5, 18.8, 5.2, 4.8)
        body &= xs >= 11
        PLUM = shade(ys, (112, 58, 140), (64, 30, 96), (34, 22, 70), 13, 26)
        self.body.paint(body, PLUM)
        belly = body & (ys > 21.5) & (xs > 15)
        self.body.paint(belly, (88, 74, 150))
        # jaw: a darker underbite and a few pale teeth
        jaw = body & (xs > 35) & (ys > 20) & (ys < 22.5)
        self.body.paint(jaw, (30, 18, 52))
        for tx in (36.5, 38.5):
            self.body.paint(body & (np.abs(xs + 0.5 - tx) < 0.6) & (np.abs(ys + 0.5 - 21.0) < 0.6), (236, 232, 244))
        # the LURE: a stiff stalk from the forehead arching forward, the bulb glowing
        stalk = (line(xs, ys, 33.5, 13.8, 34.5, 6.2, 1) | line(xs, ys, 34.5, 6.2, 38.5, 3.2, 1)
                 | line(xs, ys, 38.5, 3.2, 41.0, 4.6, 1))
        self.body.paint(stalk & ~body, (84, 48, 120))
        bulb = ellipse(xs, ys, 41.0, 6.6, 1.6, 1.8)
        self.body.paint(bulb, TEAL_GLOW)
        # side freckles (glowing) + pink sparkles
        for fx in range(15, 34, 3):
            fy = 18.0 + 0.6 * np.sin(fx * 0.7)
            self.body.paint(body & (np.abs(xs + 0.5 - fx) < 0.6) & (np.abs(ys + 0.5 - fy) < 0.6), TEAL_GLOW)
        for sx, sy in ((20, 15), (27, 14.5), (24, 23)):
            self.body.paint(body & (np.abs(xs + 0.5 - sx) < 0.6) & (np.abs(ys + 0.5 - sy) < 0.6), PINK_SPARK)
        FIN = (54, 40, 104)
        dors = poly(xs, ys, [(17, 14.5), (21, 9.5), (28, 9.0), (30, 13.5)]) & ~body
        self.upper.paint(dors, FIN).paint(dors & ((xs.astype(int) % 2) == 0) & (ys < 12), (90, 64, 150))
        anal = poly(xs, ys, [(17, 24), (20, 29), (27, 28.5), (28, 24.5)]) & ~body
        self.lower.paint(anal, FIN)
        tail = poly(xs, ys, [(12.5, 17), (4, 9.5), (1.5, 11), (5, 19.5), (1.5, 28), (4, 29.5), (12.5, 22)])
        tail &= ~body
        self.tail.paint(tail, (70, 46, 124)).paint(tail & (xs < 5), (120, 255, 226))   # glowing tail tips
        self.pect.paint(ellipse(xs, ys, 29, 21.5, 2.2, 1.4), (120, 96, 186))


# =============================================================================== STARBELLY
class Starbelly(Species):
    name = "starbelly"
    W, H = 36, 34
    PAD = 3
    detail = 1
    outline = (30, 26, 52)
    eye, eye_ring = (26, 12), (240, 236, 255)
    tail_joint = 8
    tail_amp, fin_amp, low_amp = 1.3, 0.8, 0.9
    sun_key, glint_key = GOLD_GLOW, PEARL_GLOW
    glow = (GOLD_GLOW, (255, 200, 80), (255, 255, 230))

    def draw(self):
        xs, ys = self.xs, self.ys
        # a tall hatchet: deep keel below, flat back above
        body = poly(xs, ys, [(9, 13), (16, 8.5), (27, 7.5), (32, 10.5), (32.5, 15), (29, 21), (22, 28.5),
                             (15, 27.5), (9, 20)])
        SILV = shade(ys, (214, 212, 236), (150, 140, 196), (86, 72, 140), 8, 28)
        self.body.paint(body, SILV)
        # mirror sheen band across the middle
        band = body & (np.abs(ys + 0.5 - 15.5 + (xs - 20) * 0.1) < 1.6)
        self.body.paint(band, (236, 236, 252))
        # dark back
        self.body.paint(body & (ys < 10.5), (70, 64, 120))
        # the STAR BELLY: a curved row of glowing spots along the keel
        for i, t in enumerate(np.linspace(0, 1, 7)):
            sx = 12 + t * 15
            sy = 20.5 + 6.5 * np.sin(t * np.pi) * 0.9 - t * 1.5
            spot = body & (np.abs(xs + 0.5 - sx) < 0.6 + (i % 2) * 0.3) & (np.abs(ys + 0.5 - sy) < 0.6)
            self.body.paint(spot, GOLD_GLOW)
        for sx, sy in ((17, 12.5), (24, 11.5), (20, 18)):
            self.body.paint(body & (np.abs(xs + 0.5 - sx) < 0.6) & (np.abs(ys + 0.5 - sy) < 0.6), PEARL_GLOW)
        FIN = (170, 160, 220)
        dors = poly(xs, ys, [(15, 9), (18, 3.5), (23, 4.5), (24, 8)]) & ~body
        self.upper.paint(dors, FIN)
        anal = poly(xs, ys, [(12, 23), (10, 29.5), (15, 30.5), (18, 27.5)]) & ~body
        self.lower.paint(anal, FIN)
        tail = poly(xs, ys, [(9.5, 13.5), (2, 8.5), (0.5, 10.5), (3.5, 16), (0.5, 22.5), (2, 24.5), (9.5, 19)])
        self.tail.paint(tail & ~body, (196, 190, 236))
        self.pect.paint(ellipse(xs, ys, 23.5, 17.5, 2.4, 1.4), (226, 220, 255))


# =============================================================================== GHOSTWING
class Ghostwing(Species):
    name = "ghostwing"
    W, H = 46, 36
    PAD = 3
    detail = 1
    outline = (58, 52, 92)
    eye, eye_ring = (36, 15), (200, 236, 255)
    tail_joint = 17
    tail_amp, fin_amp, low_amp = 1.2, 1.4, 1.4
    flow = 0.8
    pect_flap = 1
    sun_key, glint_key = PEARL_GLOW, PINK_SPARK
    glow = (PEARL_GLOW, (200, 220, 255), (255, 255, 255))
    WING = [(226, 236, 255), (210, 220, 255), (255, 214, 240), (196, 232, 255)]   # see-through
    WING_ALPHA = 200

    def draw(self):
        xs, ys = self.xs, self.ys
        body = ellipse(xs, ys, 28, 18, 11.5, 5.4) | ellipse(xs, ys, 37, 17.4, 4.6, 4.2)
        body &= xs >= 16
        PEARL = shade(ys, (250, 248, 255), (222, 220, 240), (170, 168, 208), 12, 24)
        self.body.paint(body, PEARL)
        self.body.paint(body & (ys > 20.5), (232, 214, 240))
        # glowing pearl spots along the lateral line + pink sparkle
        for fx in range(17, 36, 3):
            self.body.paint(body & (np.abs(xs + 0.5 - fx) < 0.6) & (np.abs(ys + 0.5 - 17.5) < 0.6), PEARL_GLOW)
        for sx, sy in ((22, 14.5), (30, 14), (26, 21)):
            self.body.paint(body & (np.abs(xs + 0.5 - sx) < 0.6) & (np.abs(ys + 0.5 - sy) < 0.6), PINK_SPARK)

        def wing(part, mask, bx, by, length):
            d = np.hypot(xs + 0.5 - bx, ys + 0.5 - by) / length
            k = np.clip((d * 3).astype(int), 0, 2)
            col = np.array(self.WING)[k]
            part.paint(mask, col)
            edge = mask & (d > 0.86)
            part.rgb[edge] = self.WING[2] if True else self.WING[3]
            ang = np.arctan2(ys + 0.5 - by, xs + 0.5 - bx)
            ray = (np.abs(np.sin(ang * 7)) < 0.13) & (d > 0.2) & (d < 0.84)
            part.rgb[mask & ray] = self.WING[3]

        # long swept-back sails (upper and lower), like a flying fish's wings, rays fanning out
        up = poly(xs, ys, [(22, 13.5), (19, 9), (14, 3.5), (11, 1.5), (16, 2.0), (24, 5.5), (31, 10), (33, 13.5)]) & ~body
        wing(self.upper, up, 30, 13, 18)
        lo = poly(xs, ys, [(22, 22.5), (19, 27), (14, 32.5), (11, 34.5), (16, 34.0), (24, 30.5), (31, 26), (33, 22.5)]) & ~body
        wing(self.lower, lo, 30, 23, 18)
        tail = poly(xs, ys, [(19, 16), (9, 10.5), (6, 11.5), (10, 18), (6, 24.5), (9, 25.5), (19, 20)]) & ~body
        wing(self.tail, tail, 18, 18, 12)
        self.pect.paint(ellipse(xs, ys, 32, 20, 2.6, 1.5), (240, 236, 255))


SPECIES = [Lanternfin, Starbelly, Ghostwing]


def up4(path):
    im = Image.open(path).convert("RGBA")
    im.resize((im.width * K, im.height * K), Image.NEAREST).save(path)


def main():
    import fish_turn_frames as turn
    import pixelize
    keys = {}
    written = []
    for cls in SPECIES:
        sp = cls()
        folder = sp.name.capitalize()
        out = f"Assets/Art/Fish/{folder}/Swim"
        os.makedirs(out, exist_ok=True)
        frames = sp.export(out)
        # 1x look: no pre-drawn tilts or far sizes (SwimAnimation rotates / scales at runtime)
        for p in glob.glob(out + "/tilt_*.png"):
            os.remove(p)
        for d in ("Depth85", "Depth70"):
            shutil.rmtree(os.path.join(out, d), ignore_errors=True)
        turn.clear_old(out)
        turn.make(out + "/swim_0.png", out, 1)
        Image.fromarray(crop(frames["swim_2"])).save(f"Assets/Art/Fish/{folder}/shop.png")
        Image.fromarray(icon(frames["swim_2"], sp.outline, 26, 18, 1)).save(UI + f"fish_{sp.name}.png")
        Image.fromarray(icon(frames["swim_0"], sp.outline, 43, 27, 1)).save(UI + f"fish_{sp.name}_card.png")
        Image.fromarray(icon(frames["swim_0"], sp.outline, 15, 9, 1)).save(UI + f"fish_{sp.name}_mini.png")
        files = sorted(glob.glob(out + "/*.png")) + [f"Assets/Art/Fish/{folder}/shop.png"] + \
            [UI + f"fish_{sp.name}{s}.png" for s in ("", "_card", "_mini")]
        for p in files:
            up4(p)
        written += files
        keys[sp.name] = {"sun": sp.sun_key, "glint": sp.glint_key, "glow": sp.glow[1], "flash": sp.glow[2],
                         "wing": [list(c) for c in getattr(sp, "WING", [])], "wing_alpha": getattr(sp, "WING_ALPHA", 255)}
        print(sp.name, "canvas", sp.canvas(), "->", out)

    # the painter finish (palette lift + selective outline), then put the exact glow keys back
    # (and the see-through wings) - the lift moves every mid/light colour a little
    lifted = {}
    for name, k in keys.items():
        for role in ("sun", "glint"):
            c = np.array([[k[role]]], np.uint8)
            lifted[(name, role)] = tuple(int(v) for v in pixelize.brighten_rgb(c)[0, 0])
    pixelize.main(written)
    for p in written:
        name = next(n for n in keys if f"/{n.capitalize()}/" in p or f"fish_{n}" in p)
        k = keys[name]
        im = np.array(Image.open(p).convert("RGBA")).astype(int)
        rgb, a = im[..., :3], im[..., 3]
        for role in ("sun", "glint"):
            for src in (k[role], lifted[(name, role)]):
                m = (np.abs(rgb - np.array(src)).sum(-1) <= 24) & (a > 0)
                rgb[m] = k[role]
        if k["wing"] and "/Swim/" in p.replace("\\", "/") or (k["wing"] and p.endswith("shop.png")):
            for wc in k["wing"]:
                for src in (wc, pixelize.brighten_rgb(np.array([[wc]], np.uint8))[0, 0]):
                    m = (np.abs(rgb - np.array(src, int)).sum(-1) <= 18) & (a > 0)
                    a[m] = np.minimum(a[m], k["wing_alpha"])
        im[..., :3], im[..., 3] = rgb, a
        Image.fromarray(im.astype(np.uint8), "RGBA").save(p)
    os.makedirs("ArtSource", exist_ok=True)
    with open("ArtSource/dive_fish_keys.json", "w") as f:
        json.dump(keys, f, indent=1)
    print(len(written), "files")


if __name__ == "__main__":
    main()
