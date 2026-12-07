"""THE SUNVEIL GOLDFISH - a high-detail goldfish (twice the pixel density of the other fish).

    python sunveil_art.py

Drawn on an 84x50 art box and imported at 64 PPU, so it's the same size in the tank as the other
fish but every pixel is half the size: four times the detail. Uses the shared fish_kit pipeline
(swim, tilt, Depth85/Depth70) with amplitudes doubled to match.

Its own look (FINPALS originals):
  - SUNLIT RAMP   7-step orange -> gold body ramp with 2.5D lighting and ordered dithering,
                  staggered scales, a cream belly, a gill arc
  - VEIL FINS     the long split veil tail and fins are SEE-THROUGH (alpha < 1, see VEIL_ALPHA);
                  the FishTank/SunveilShimmer shader runs a ripple of light through them
  - SUN CROWN     a little sunburst marking on the head in the exact SUN key colour; the shader
                  makes it breathe with a warm glow
  - GLINT SCALES  scale tops in the exact GLINT key colour flicker (same idea as the goldfish)

Output: Assets/Art/Fish/Sunveil/Swim/... , Sunveil/shop.png, Resources/UI/fish_sunveil*.png
"""
import glob
import os

import numpy as np
from PIL import Image

from fish_kit import PUPIL, Species, crop, ellipse, icon, line, poly

UI = "Assets/Resources/UI/"
OUT = "Assets/Art/Fish/Sunveil"

OUTLINE = (92, 34, 22)
GLINT = (255, 216, 160)          # FishTank/SunveilShimmer _GlintKey (flickering scale tops)
SUN = (255, 244, 128)            # _SunKey: the sun crown (breathes)
SUN_RIM = (206, 84, 22)
# body ramp, dark -> light (sunlit tangerine to gold)
RAMP = [(150, 28, 30), (200, 48, 30), (236, 76, 32), (252, 108, 38), (255, 140, 44), (255, 172, 60), (255, 204, 104)]
BELLY = [(250, 178, 104), (255, 206, 146)]
GILL = (206, 66, 40)
# veil fins: root -> tip, and the rays. Every colour here is drawn see-through.
FIN = [(255, 92, 34), (255, 118, 42), (255, 146, 52), (255, 174, 66), (255, 200, 92)]
RAY = (222, 70, 36)
VEIL_ALPHA = {tuple(c): a for c, a in zip(FIN, (252, 248, 242, 234, 224))}
VEIL_ALPHA[RAY] = 245

BAYER = np.array([[0, 2], [3, 1]]) / 4.0


class Sunveil(Species):
    name = "sunveil"
    W, H = 84, 50
    PAD = 5
    outline = OUTLINE
    eye, eye_ring = (71, 19), (255, 250, 236)
    tail_joint = 34
    tail_amp, fin_amp, low_amp = 3.4, 2.2, 2.2
    flow = 1.6
    pect_flap = 2

    # HD (128 PPU): the art box is in 64-PPU pixels, painted at detail 2; fish_kit draws the round
    # eye (4 art-px pupil, cream ring, catch-light). Lit already, and veil alpha keys exact colours.
    detail = 2
    pupil_r, ring_w = 2.0, 0.9
    volume, scales, shine, fin_light = 0.0, 0.0, 0.0, 0.0

    def draw(self):
        xs, ys = self.xs, self.ys
        cx, cy, rx, ry = 55.0, 25.0, 23.0, 14.0
        body = ellipse(xs, ys, cx, cy, rx, ry) | ellipse(xs, ys, 40, 25.5, 9, 9.5)
        body &= xs >= 31
        u = (xs + 0.5 - cx) / rx
        v = (ys + 0.5 - cy) / ry
        # 2.5D light from the upper front
        nz = np.sqrt(np.clip(1 - u * u * 0.6 - v * v, 0, 1))
        light = np.clip(-0.55 * v + 0.25 * u + 0.75 * nz, 0, 1)
        dith = BAYER[self.iy % 2, self.ix % 2]
        idx = np.clip(((light * 0.9) * (len(RAMP) - 1) + (dith - 0.5) * 0.5).round().astype(int), 0, len(RAMP) - 1)
        col = np.array(RAMP)[idx]
        belly = v > 0.56 - 0.10 * u
        col[belly] = np.array(BELLY)[(v[belly] < 0.72).astype(int)]
        self.body.paint(body, col)

        # staggered scales on the flank: a darker arc under each, a glint on top of some
        # (laid out in art pixels; at detail S each art pixel is an S x S block of the fine grid)
        S = self.S
        c_ = lambda m, y, x: m[y * S + S // 2, x * S + S // 2]

        def put(y, x, col):
            blk = (slice(y * S, (y + 1) * S), slice(x * S, (x + 1) * S))
            self.body.rgb[blk][body[blk]] = col

        pitch = 5
        rng = np.random.RandomState(7)
        for row, sy in enumerate(range(14, 36, 4)):
            for sx in range(36 + (row % 2) * 2, 66, pitch):
                if not c_(body, sy, sx) or c_(belly, sy, sx) or (sx - 55) ** 2 + (sy - 18) ** 2 < 49:
                    continue
                for dx in (-2, -1, 0, 1, 2):
                    yy = sy + (1 if abs(dx) < 2 else 0) + 1
                    xx = sx + dx
                    if 0 <= yy < self.H and c_(body, yy, xx) and not c_(belly, yy, xx) and (xx - 55) ** 2 + (yy - 18) ** 2 >= 49:
                        k = max(c_(idx, yy, xx) - 1, 0)
                        put(yy, xx, RAMP[k])
                if rng.rand() < 0.4 and c_(light, sy, sx) > 0.35:
                    put(sy, sx, GLINT)

        # gill arc behind the head
        for t in np.linspace(-0.9, 0.9, 40 * S):
            gx, gy = 66 - 3 * t * t, 25 + 9 * t
            Y, X = int(gy * S + S / 2), int(gx * S + S / 2)
            if body[Y, X]:
                self.body.rgb[Y, X] = GILL
                if S > 1 and body[Y, X + 1]: self.body.rgb[Y, X + 1] = GILL
        # mouth
        put(27, 77, GILL)
        put(27, 76, GILL)

        # SUN CROWN: a little sunburst on the forehead
        sx0, sy0 = 55.0, 18.0
        crown = ellipse(xs, ys, sx0, sy0, 2.6, 2.6)
        rays = np.zeros_like(crown)
        for k in range(8):
            ang = k * np.pi / 4
            rays |= line(xs, ys, sx0 + np.cos(ang) * 3.6, sy0 + np.sin(ang) * 3.6,
                         sx0 + np.cos(ang) * (6.2 if k % 2 == 0 else 5.0), sy0 + np.sin(ang) * (6.2 if k % 2 == 0 else 5.0), 0.9)
        rim = ellipse(xs, ys, sx0, sy0, 3.4, 3.4) & ~crown
        self.body.rgb[body & rim] = SUN_RIM
        self.body.rgb[body & rays & ~rim] = SUN
        self.body.rgb[body & crown] = SUN

        def veil(part, mask, base_x, base_y, length):
            """fill a fin with the root->tip ramp (by distance from its base) and darker rays."""
            d = np.hypot(xs + 0.5 - base_x, ys + 0.5 - base_y) / length
            k = np.clip((d * len(FIN) + BAYER[self.iy % 2, self.ix % 2] * 0.8 - 0.4).astype(int), 0, len(FIN) - 1)
            part.paint(mask, np.array(FIN)[k])
            ang = np.arctan2(ys + 0.5 - base_y, xs + 0.5 - base_x)
            ray = (np.abs(np.sin(ang * 9)) < 0.12) & (d > 0.18) & (d < 0.9)
            part.rgb[mask & ray] = RAY

        # long split VEIL TAIL (flows left, two lobes with a soft notch)
        tail = poly(xs, ys, [(35, 19), (24, 9), (10, 2), (2, 5), (7, 14), (15, 22), (12, 25),
                             (15, 28), (7, 36), (2, 45), (10, 48), (24, 41), (35, 31)])
        tail &= ~body
        veil(self.tail, tail, 36, 25, 34)
        # tall dorsal, swept back
        dors = poly(xs, ys, [(42, 13), (46, 5), (53, 1), (60, 2), (64, 8), (62, 12)]) & ~body
        veil(self.upper, dors, 56, 13, 14)
        # anal fin (double, trailing) + pelvic fin
        low = (poly(xs, ys, [(40, 36), (34, 44), (36, 47), (44, 43), (48, 37)]) |
               poly(xs, ys, [(56, 37), (54, 45), (58, 47), (62, 40), (61, 36)])) & ~body
        veil(self.lower, low, 48, 37, 12)
        # pectoral, over the body
        pect = poly(xs, ys, [(62, 28), (56, 33), (55, 36), (59, 35), (64, 30)])
        veil(self.pect, pect, 63, 29, 9)


def veil_alpha(path):
    im = np.array(Image.open(path).convert("RGBA"))
    rgb = im[..., :3]
    for c, a in VEIL_ALPHA.items():
        m = (rgb == np.array(c)).all(-1) & (im[..., 3] > 0)
        im[m, 3] = a
    Image.fromarray(im).save(path)


def main():
    sp = Sunveil()
    frames = sp.export(OUT + "/Swim")
    for p in glob.glob(OUT + "/Swim/**/*.png", recursive=True):
        veil_alpha(p)
    shop = crop(frames["swim_2"])
    Image.fromarray(shop).save(OUT + "/shop.png"); veil_alpha(OUT + "/shop.png")
    os.makedirs(UI, exist_ok=True)
    Image.fromarray(icon(frames["swim_2"], sp.outline, 26 * 4, 18 * 4, sp.line)).save(UI + "fish_sunveil.png")
    Image.fromarray(icon(frames["swim_0"], sp.outline, 43 * 4, 27 * 4, sp.line)).save(UI + "fish_sunveil_card.png")
    Image.fromarray(icon(frames["swim_0"], sp.outline, 15 * 4, 9 * 4, sp.line)).save(UI + "fish_sunveil_mini.png")
    import fish_turn_frames as turn
    turn.clear_old(OUT + "/Swim")
    turn.make(OUT + "/Swim/swim_0.png", OUT + "/Swim", sp.line)
    for p in glob.glob(OUT + "/Swim/turn_*.png"):
        veil_alpha(p)
    print("sunveil canvas", sp.canvas())


if __name__ == "__main__":
    main()
