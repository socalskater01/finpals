"""Goldfish v3: 2.5D shading on the native 39x23 side sprite (richer volume, scale detail, glimmer).

    python goldfish_25d_art.py
    python fish_swim_frames.py && python fish_tilt_frames.py && python fish_depth_frames.py
    python -c "import fish_turn_frames as t; [t.make(p, d) for d, p in t.goldfish_dirs()]"  (see run_goldfish_turns below)

Same exact silhouette / outline / pupil as the original (ArtSource/goldfish_source_side_v1.png), so every
part cut in fish_swim_frames.py and the eye stamp in fish_tilt_frames.py still line up. The previous
(v2, goldfish_hd_art.py) source is kept in ArtSource/goldfish_source_side_v2.png.

Only the fill is repainted, as if the fish were a rounded body lit from above-front:
  - body : per-column cylinder shading - dark rim under the back outline, a bright shine band on the
           upper flank, warm mid-tones, a deep shadow low on the side and a 1px reflected-light belly line.
           The tail end is a little darker (narrower / further round), the head a little lighter.
  - scales: staggered scales, each with a lit top edge and a shaded lower arc (follows the light band)
  - glimmer: scale tops on the shine band use the GLINT key colour (FishTank/ScaleShimmer twinkles them)
           plus a couple of pure-white specular pixels at the front of the shine band
  - head : gill arc with shadow behind / light in front, eye socket shadow, lighter snout, mouth line
  - fins : see-through look - occluded root, warm middle, pale tips, alternating rays, a lit leading edge
Fill colours never equal the outline / pupil / glint-only keys the other scripts look for.
"""
import os
import numpy as np
from PIL import Image

PATH = "Assets/Art/Fish/Goldfish/source_side.png"
BACKUP = "ArtSource/goldfish_source_side_v1.png"      # original art: silhouette + eye source
V2 = "ArtSource/goldfish_source_side_v2.png"          # the previous HD paint, kept for reference

OUTLINE = (54, 26, 18)
PUPIL = (22, 12, 10)
GLINT = (255, 216, 160)        # scale glint key colour (FishTank/ScaleShimmer _GlintKey)
EYE_RING = (255, 248, 230)
EYE_SHINE = (255, 255, 255)
SPEC = (255, 252, 236)         # specular sparkle (white-gold, not a key colour)

# body light ramp, 0 = deepest shadow .. 9 = shine
RAMP = [(150, 38, 30), (178, 46, 30), (204, 60, 32), (226, 82, 36), (242, 106, 42),
        (252, 130, 50), (255, 154, 62), (255, 180, 88), (255, 206, 128), (255, 228, 170),
        (255, 244, 214)]   # 10 = strongest shine
REFLECT = (255, 222, 156)      # warm light bouncing up onto the belly edge
GILL_DARK, GILL_LIGHT = (196, 58, 32), (255, 176, 92)
# fin ramp, root (occluded) -> tip (thin, light shining through)
FIN = [(232, 98, 42), (248, 128, 58), (255, 156, 84), (255, 182, 116), (255, 206, 150), (255, 226, 184)]
FIN_RAY = [(210, 76, 36), (230, 104, 50), (244, 134, 74), (250, 162, 104), (252, 188, 136), (254, 208, 166)]
FIN_EDGE = (255, 236, 200)


def cyl(t):
    """light level (0..9) across the body height, t = 0 (back) .. 1 (belly)"""
    # rounded body lit from above-front: rises fast to a shine band, long falloff to a dark lower side
    # (goldfish bellies are paler, so the body colour itself brightens toward the belly)
    if t < 0.10:
        return 3.0 + t * 40          # just under the back: turning away from the light
    if t < 0.34:
        return 10.2 - abs(t - 0.22) * 16 # shine band (strong, glossy)
    if t < 0.62:
        return 7.1 - (t - 0.34) * 14     # side rolling into shadow (terminator ~ 0.6)
    return 3.2 + (t - 0.62) * 10         # golden belly


def main():
    if not os.path.exists(V2):
        Image.open(PATH).save(V2)
    src = np.array(Image.open(BACKUP).convert("RGBA")).astype(int)
    H, W = src.shape[:2]
    rgb = src[..., :3]
    a = src[..., 3] > 0
    is_ol = a & (np.abs(rgb - OUTLINE).sum(-1) == 0)
    is_pupil = a & (np.abs(rgb - PUPIL).sum(-1) == 0)
    fill = a & ~is_ol
    pale = fill & np.isin(rgb[..., 1], (204, 179)) & np.isin(rgb[..., 0], (242, 237))

    ys, xs = np.mgrid[0:H, 0:W]
    eye_ring = fill & ~is_pupil & pale & (xs >= 32) & (xs <= 35) & (ys >= 9) & (ys <= 13)
    tail = fill & (xs < 10)
    dorsal = fill & pale & (ys <= 7) & (xs >= 10)
    lower = fill & pale & (ys >= 15) & (xs <= 21)
    fins = tail | dorsal | lower
    body = fill & ~fins & ~is_pupil & ~eye_ring

    out = np.zeros((H, W, 4), np.uint8)
    out[is_ol, :3] = OUTLINE
    out[is_pupil, :3] = PUPIL
    out[..., 3] = np.where(a, 255, 0)

    bx = np.where(body.any(0))[0]
    x0, x1 = bx.min(), bx.max()
    level = np.full((H, W), -1.0)

    # ---- body: cylinder shading per column, plus length-wise roundness
    for x in range(x0, x1 + 1):
        col = np.where(body[:, x])[0]
        if len(col) == 0:
            continue
        top, bot = col.min(), col.max()
        u = (x - x0) / max(x1 - x0, 1)                  # 0 tail end .. 1 snout
        along = -1.4 * max(0.0, 0.25 - u) / 0.25        # tail end turns away -> darker
        along += 0.5 if 0.72 < u < 0.92 else 0.0        # cheek catches the light
        along -= 1.2 * max(0.0, u - 0.94) / 0.06        # snout tip rounds away
        for y in col:
            t = (y - top) / max(bot - top, 1)
            level[y, x] = cyl(t) + along
        # reflected light on the lowest body pixel of the column
        if bot - top >= 4 and 0.12 < u < 0.9:
            level[bot, x] = -2                         # marker: reflect colour
    lv = np.clip(np.round(level), 0, 10).astype(int)
    for y, x in zip(*np.where(body)):
        out[y, x, :3] = REFLECT if level[y, x] == -2 else RAMP[lv[y, x]]

    # ---- scales: staggered, each with a lit top edge and a shaded lower arc
    glint = np.zeros((H, W), bool)
    for row, cy in enumerate(range(8, 15, 2)):
        for cx in range(11 + (row % 2) * 2, 29, 4):
            if not (body[cy, cx] and body[cy + 1, cx] and body[cy + 1, cx - 1]):
                continue
            base = lv[cy, cx]
            for (x, y) in ((cx - 1, cy + 1), (cx, cy + 1)):       # lower arc: one step darker
                if body[y, x] and level[y, x] != -2:
                    out[y, x, :3] = RAMP[max(0, lv[y, x] - 1)]
            if body[cy, cx + 1]:                                   # lit top edge
                out[cy, cx + 1, :3] = RAMP[min(10, base + 1)]
            if base >= 6 and cx >= 12:                             # on the shine band: glimmer
                glint[cy, cx] = True
            elif base >= 3 and (cx + row) % 2 == 0:                # and some down the flank
                glint[cy, cx] = True
    # extra glimmer between the scales along the brightest part of the shine band
    glint |= body & (lv >= 9) & ((xs + ys * 2) % 3 == 0) & (xs >= 12) & (xs <= 30)
    out[glint & body, :3] = GLINT

    # specular streak: the brightest pixel of each column along the shine band, white-gold
    for x in range(16, 30):
        col = np.where(body[:, x])[0]
        if len(col) == 0:
            continue
        y = col[np.argmax(level[col, x])]
        if lv[y, x] >= 9 and not glint[y, x]:
            out[y, x, :3] = SPEC

    # ---- head: gill arc (shadow behind, light edge in front), eye socket, snout
    for (x, y) in [(30, 8), (29, 9), (29, 10), (29, 11), (29, 12), (29, 13), (30, 14)]:
        if body[y, x]:
            out[y, x, :3] = GILL_DARK
        if body[y, x - 1] and not glint[y, x - 1]:
            out[y, x - 1, :3] = RAMP[max(0, lv[y, x - 1] - 1)]
        if x + 1 < W and body[y, x + 1]:
            out[y, x + 1, :3] = GILL_LIGHT
    for (x, y) in [(32, 14), (33, 14), (34, 14)]:                  # socket shadow under the eye
        if body[y, x]:
            out[y, x, :3] = RAMP[4]
    for (x, y) in [(36, 12), (37, 12)]:                            # mouth line
        if body[y, x]:
            out[y, x, :3] = RAMP[2]

    # ---- fins: occluded root -> see-through tip, alternating rays, lit leading edge
    def paint_fin(mask, dist, ray, edge):
        d = dist[mask].astype(float)
        d = (d - d.min()) / max(d.max() - d.min(), 1)
        for (y, x), t in zip(zip(*np.where(mask)), d):
            i = min(int(t * len(FIN)), len(FIN) - 1)
            c = FIN_RAY[i] if ray(x, y) else FIN[i]
            if edge(x, y):
                c = FIN_EDGE
            out[y, x, :3] = c

    def touches_outline(x, y, side):
        dx, dy = side
        xx, yy = x + dx, y + dy
        return 0 <= xx < W and 0 <= yy < H and is_ol[yy, xx]

    paint_fin(tail, 10 - xs, lambda x, y: x < 9 and round((y - 11) / max(10 - x, 1) * 5) % 2 == 0,
              lambda x, y: y < 11 and touches_outline(x, y, (0, -1)) and x < 7)
    paint_fin(dorsal, 8 - ys, lambda x, y: y <= 6 and (x + y) % 3 == 0,
              lambda x, y: touches_outline(x, y, (-1, 0)) and y <= 4)
    paint_fin(lower, ys - 14, lambda x, y: y >= 16 and (x - y) % 3 == 0,
              lambda x, y: False)

    # ---- eye: bright ring with a white catch-light
    out[eye_ring, :3] = EYE_RING
    out[10, 33, :3] = EYE_SHINE

    Image.fromarray(out).save(PATH)
    print("wrote", PATH)


if __name__ == "__main__":
    main()
