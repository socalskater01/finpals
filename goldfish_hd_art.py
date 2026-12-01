"""Repaint the goldfish's native side sprite with richer, brighter detail.

    python goldfish_hd_art.py
    python fish_swim_frames.py && python fish_tilt_frames.py && python fish_depth_frames.py

Keeps the exact 39x23 silhouette, outline and eye of the original (backed up in
ArtSource/goldfish_source_side_v1.png) so every part cut in fish_swim_frames.py and the eye
stamp in fish_tilt_frames.py still line up. Only the fill is repainted:
  - body : 6-step ramp (deep red back -> bright orange -> gold -> cream belly), a light streak
           along the upper flank, a gill arc, and staggered scale arcs on the flank
  - glint: the top pixel of each scale is painted in the exact GLINT colour; the
           FishTank/ScaleShimmer shader finds that colour and makes those scales flicker
  - fins : orange at the root fading to pale peach tips, with darker rays
Fill colours never equal the outline / pupil colours the other scripts key on.
"""
import numpy as np
from PIL import Image

PATH = "Assets/Art/Fish/Goldfish/source_side.png"
BACKUP = "ArtSource/goldfish_source_side_v1.png"      # original art: silhouette + eye source

OUTLINE = (54, 26, 18)
PUPIL = (22, 12, 10)
GLINT = (255, 216, 160)        # scale glint key colour (FishTank/ScaleShimmer _GlintKey)
EYE_RING = (255, 248, 230)
EYE_SHINE = (255, 255, 255)

# body ramp, top (back) -> bottom (belly)
BODY = [(200, 58, 32), (232, 88, 38), (250, 120, 44), (255, 146, 54), (255, 172, 72), (255, 204, 116)]
BODY_STOPS = [0.0, 0.14, 0.32, 0.56, 0.74, 0.88]   # where each ramp colour starts (t down the column)
STREAK = (255, 186, 104)        # light run along the upper flank
GILL = (206, 72, 36)
# fin ramp, root -> tip
FIN = [(250, 132, 56), (255, 160, 86), (255, 186, 120), (255, 208, 154), (255, 226, 184)]
FIN_RAY = [(230, 100, 44), (244, 132, 70), (248, 158, 100), (250, 184, 132), (252, 200, 158)]


def darker(c, k=0.35):
    """Shade toward deep red-orange (keeps the hue warm instead of going olive)."""
    return tuple(int(int(v) + (d - int(v)) * k) for v, d in zip(c, (190, 56, 30)))


def main():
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

    # ---- body: per-column vertical ramp
    for x in range(W):
        col = np.where(body[:, x])[0]
        if len(col) == 0:
            continue
        top, bot = col.min(), col.max()
        for y in col:
            t = (y - top) / max(bot - top, 1)
            i = max(j for j, st in enumerate(BODY_STOPS) if t >= st - 1e-6)
            out[y, x, :3] = BODY[i]
        # light streak one third of the way down the flank (fades out toward the tail)
        sy = top + round((bot - top) * 0.3)
        if 13 <= x <= 30 and body[sy, x]:
            out[sy, x, :3] = STREAK
        # rim light right under the back outline
        if 14 <= x <= 29 and body[top, x]:
            out[top, x, :3] = BODY[1]

    # ---- gill arc behind the eye
    for (x, y) in [(30, 8), (29, 9), (29, 10), (29, 11), (29, 12), (29, 13), (30, 14)]:
        if body[y, x]:
            out[y, x, :3] = GILL
    # head is a touch lighter than the flank under the arc
    for (x, y) in [(31, 13), (32, 13), (31, 14), (32, 14)]:
        if body[y, x]:
            out[y, x, :3] = BODY[3]

    # ---- scales: staggered arcs (2px smile) with a glint pixel on top
    glints = np.zeros((H, W), bool)
    for row, cy in enumerate(range(9, 15, 2)):
        for cx in range(12 + (row % 2) * 2, 29, 4):
            arc = [(cx - 1, cy + 1), (cx, cy + 1)]
            if not all(body[y, x] for x, y in arc) or not body[cy, cx]:
                continue
            for (x, y) in arc:
                out[y, x, :3] = darker(tuple(out[y, x, :3]))
            if cx >= 14 and (cx // 2 + row) % 3 != 0:
                glints[cy, cx] = True
    out[glints, :3] = GLINT

    # ---- fins: root -> tip ramp with darker rays
    def paint_fin(mask, dist, ray):
        d = dist[mask]
        d = (d - d.min()) / max(d.max() - d.min(), 1)
        for (y, x), t in zip(zip(*np.where(mask)), d):
            i = min(int(t * len(FIN)), len(FIN) - 1)
            out[y, x, :3] = FIN_RAY[i] if ray(x, y) else FIN[i]

    # tail: distance = how far left of the peduncle; rays fan out from (10, 11)
    paint_fin(tail, 10 - xs, lambda x, y: x < 8 and round((y - 11) / max(10 - x, 1) * 4) % 2 == 0)
    # dorsal: distance = height above the back; rays lean back
    paint_fin(dorsal, 8 - ys + xs * 0.0, lambda x, y: y <= 5 and (x + y) % 3 == 0)
    # lower fins: distance = depth below the belly
    paint_fin(lower, ys - 14 + xs * 0.0, lambda x, y: y >= 17 and (x - y) % 3 == 0)

    # ---- eye: bright ring, with a white catch-light in the ring's upper corner
    out[eye_ring, :3] = EYE_RING
    out[10, 33, :3] = EYE_SHINE

    Image.fromarray(out).save(PATH)
    print("wrote", PATH)


if __name__ == "__main__":
    main()
