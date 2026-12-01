"""Generate the goldfish's pixel-art swim cycle.

    python fish_swim_frames.py

Reads the native (32 PPU) side sprite and writes 8 frames to Assets/Art/Fish/Goldfish/Swim/.
The body pixels are identical in every frame; only the tail (vertical bend) and the dorsal
and lower fins (sideways lean) move, by at most 1-2 art pixels at their tips. Each frame's
outline is regenerated around the whole silhouette, so colour never sits outside the outline
and fin joints never show doubled lines. (Rotating separate fin sprites live at this size
made pixels crawl every frame and pushed colour past the outline.)

Unity: frames import as Sprite / Point / Uncompressed / 32 PPU / pivot Center, and are
played by SwimAnimation.swimFrames.
"""
import math
import os

import numpy as np
from PIL import Image

SRC = "Assets/Art/Fish/Goldfish/source_side.png"   # 39x23, 1px outline in SRC_OUTLINE
OUT_DIR = "Assets/Art/Fish/Goldfish/Swim/"
SRC_OUTLINE = (54, 26, 18)       # outline colour in the source sprite (stripped, then redrawn)
OUTLINE = (78, 40, 27)           # softer warm brown: reads lighter than near-black, still crisp
N = 8                            # frames per cycle
PAD = 2                          # transparent margin so bent fins + outline stay on the canvas

# part cuts on the 39x23 source (x right, y down)
TAIL_X = 10                                  # tail = columns left of the peduncle joint
DORSAL = dict(x0=15, x1=23, base=6)          # dorsal fin rows < base
PEC = dict(x0=13, x1=18, base=16)            # lower fin rows > base
TAIL_AMP, DORSAL_AMP, PEC_AMP = 1.6, 1.2, 1.2   # tip travel in art pixels


def main():
    src = np.array(Image.open(SRC).convert("RGBA")).astype(int)
    H, W = src.shape[:2]
    opaque = src[..., 3] > 0
    fill = opaque & ~(np.abs(src[..., :3] - np.array(SRC_OUTLINE)).sum(-1) == 0)

    ys, xs = np.mgrid[0:H, 0:W]
    tail = fill & (xs < TAIL_X)
    dorsal = fill & (xs >= DORSAL["x0"]) & (xs <= DORSAL["x1"]) & (ys < DORSAL["base"])
    pec = fill & (xs >= PEC["x0"]) & (xs <= PEC["x1"]) & (ys > PEC["base"])
    body = fill & ~tail & ~dorsal & ~pec
    dl = DORSAL["base"]           # dorsal length (rows above base)
    pl = H - 1 - PEC["base"]      # lower-fin length (rows below base)

    CH, CW = H + PAD * 2, W + PAD * 2
    os.makedirs(OUT_DIR, exist_ok=True)

    for k in range(N):
        p = 2 * math.pi * k / N
        tt = round(TAIL_AMP * math.sin(p))
        dt = round(DORSAL_AMP * math.sin(p - 1.0))
        pt = round(PEC_AMP * math.sin(p - 2.0))

        rgb = np.zeros((CH, CW, 3), int)
        a = np.zeros((CH, CW), bool)

        def put(mask, dx_fn, dy_fn, under):
            for y, x in zip(*np.where(mask)):
                nx, ny = x + dx_fn(x, y) + PAD, y + dy_fn(x, y) + PAD
                if under and a[ny, nx]:
                    continue                      # fins tuck behind the body
                rgb[ny, nx] = src[y, x, :3]
                a[ny, nx] = True

        put(body, lambda x, y: 0, lambda x, y: 0, under=False)
        put(tail, lambda x, y: 0, lambda x, y: -round(tt * (TAIL_X - x) / TAIL_X), under=True)
        put(dorsal, lambda x, y: -round(dt * (dl - y) / dl), lambda x, y: 0, under=True)
        put(pec, lambda x, y: -round(pt * (y - PEC["base"]) / pl), lambda x, y: 0, under=True)

        # one clean 1px, 4-connected outline around the whole silhouette
        dil = a.copy()
        dil[1:, :] |= a[:-1, :]; dil[:-1, :] |= a[1:, :]
        dil[:, 1:] |= a[:, :-1]; dil[:, :-1] |= a[:, 1:]
        outline = dil & ~a

        out = np.zeros((CH, CW, 4), np.uint8)
        out[a, :3] = rgb[a]
        out[outline, :3] = OUTLINE
        out[..., 3] = np.where(a | outline, 255, 0)
        Image.fromarray(out).save(os.path.join(OUT_DIR, f"swim_{k}.png"))
        print(f"swim_{k}.png  tail {tt:+d}  dorsal {dt:+d}  fin {pt:+d}")


if __name__ == "__main__":
    main()
