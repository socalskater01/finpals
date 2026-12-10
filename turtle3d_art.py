"""The BABY SEA TURTLE (and the visiting sea turtle), rendered from a little 3D model at 4x (128 PPU).

    python turtle3d_art.py          (then Unity: FINPALS > HD > Apply HD Import Settings)

The turtle is built from analytic ellipsoids (domed carapace, flat plastron, head, neck, eyes,
tail, four flippers), ray-cast orthographically and shaded in pixel-art ramps with a 4x4 Bayer
dither, so it can be shown from ANY angle and every frame stays consistent:

  turtle_{baby,young}_f{0..5}      stroke cycle (side view, camera a little above)
  turtle_{baby,young}_roll{0..15}  a full barrel roll: top shell (scutes) -> upside down (belly
                                   plates) -> back. Played on tap and now and then while gliding.
  turtle_{baby,young}_turn{0..6}   yaw 0..180: facing right -> head-on -> facing left
  seaturtle_f{0..5}                the big visitor (same model, adult proportions + palette)
  wake_bubble_{0..2}               the bubble-wake sprites BabyTurtle.cs trails behind it
  UI/critter_turtle.png, Art/Critters/turtle_shop.png

Look: scute seams and plastron seams are found in SCREEN space (where the scute id changes), so
they are always a crisp 1-2 px line whatever the angle; each scute is bevelled darker at its
edges; skin gets a scale net; a wet glint on the shell; 2 px outline plus a 1 px line where one
part passes in front of another. Every frame of a size shares one canvas, centred on the body,
so frames swap without jitter.
"""
import math
import os

import numpy as np
from PIL import Image

import hd_pipeline
from fish_kit import outline_of

RES = "Assets/Resources/Critters/"
ART = "Assets/Art/Critters/"
UI = "Assets/Resources/UI/"
S = 4                                         # fine pixels per art pixel (128 PPU)
PITCH = math.radians(12)                      # camera looks down a little: always a hint of shell top
LIGHT = np.array([-0.45, 0.78, 0.45]); LIGHT /= np.linalg.norm(LIGHT)
HALF = LIGHT + np.array([0, 0, 1.0]); HALF /= np.linalg.norm(HALF)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0

# materials
CARA, UNDER, PLAS, SKIN, FLIP, EYE = range(1, 7)

PALS = {
    "baby": dict(
        cara=[(40, 78, 36), (64, 116, 46), (98, 156, 58), (140, 194, 74), (186, 224, 102), (230, 246, 156)],
        seam=(26, 52, 28), under=(40, 70, 38),
        plas=[(150, 128, 78), (194, 170, 106), (226, 206, 142), (248, 236, 182)], pseam=(160, 134, 84),
        skin=[(54, 92, 62), (86, 132, 88), (124, 176, 116), (170, 214, 150), (216, 242, 186)],
        eye=(14, 20, 18), catch=(250, 252, 238), glint=(240, 252, 210), outline=(14, 30, 20)),
    "adult": dict(
        cara=[(56, 36, 22), (86, 56, 32), (122, 84, 46), (160, 116, 64), (198, 154, 92), (232, 196, 132)],
        seam=(44, 28, 18), under=(64, 44, 28),
        plas=[(156, 134, 86), (198, 176, 118), (228, 210, 152), (246, 236, 190)], pseam=(164, 138, 92),
        skin=[(58, 64, 46), (86, 96, 66), (118, 130, 90), (156, 166, 120), (198, 204, 160)],
        eye=(14, 16, 14), catch=(246, 246, 232), glint=(250, 226, 170), outline=(40, 28, 18)),
}


def rx(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def ry(a):
    """yaw: +a turns the nose (+X) toward the viewer (+Z)."""
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])


def frame_from(long, up_hint):
    long = long / np.linalg.norm(long)
    side = np.cross(up_hint, long); side /= np.linalg.norm(side)
    up = np.cross(long, side)
    return np.stack([long, up, side], 1)            # columns: local x (long), y (thin), z (chord)


class Prim:
    def __init__(self, mat, c, axes, M=None, clip=None, part=0):
        self.mat, self.c, self.ax = mat, np.array(c, float), np.array(axes, float)
        self.M = np.eye(3) if M is None else M
        self.clip, self.part = clip, part           # clip: +1 keep local y>=0, -1 keep y<=0


def model(L, phase, adult=False, glide=False):
    """Primitive list in body space (X forward, Y up, Z = the turtle's left side)."""
    baby = not adult
    P = []
    bt = 0.25 if baby else 0.21
    P.append(Prim(CARA, (0, 0, 0), (0.5 * L, bt * L, 0.41 * L), clip=1, part=1))
    P.append(Prim(PLAS, (0.01 * L, 0.004 * L, 0), (0.45 * L, 0.085 * L, 0.33 * L), clip=-1, part=2))
    hs = 1.22 if baby else 1.0
    P.append(Prim(SKIN, (0.5 * L, -0.01 * L, 0), (0.16 * L, 0.07 * L, 0.085 * L), part=4))            # neck
    hc = np.array([0.5 * L + 0.14 * L * hs, 0.015 * L, 0])
    hax = np.array([0.15, 0.105, 0.11]) * L * hs
    P.append(Prim(SKIN, hc, hax, M=rx(0) @ np.array([[math.cos(-.12), -math.sin(-.12), 0], [math.sin(-.12), math.cos(-.12), 0], [0, 0, 1]]), part=4))
    er = (0.05 if baby else 0.036) * L
    for s in (1, -1):
        d = np.array([0.42, 0.3, 0.66 * s]); d /= np.linalg.norm(d)
        P.append(Prim(EYE, hc + d * hax * 0.93, (er, er * 1.08, er), part=5))
    P.append(Prim(SKIN, (-0.5 * L, -0.02 * L, 0), (0.09 * L, 0.03 * L, 0.035 * L), part=6))            # tail
    # front flippers: one long tapered paddle each side ("flying" stroke: down + back, then up + forward)
    if glide:
        elev, sweep = -0.12, 1.05
    else:
        elev = 0.62 * math.cos(phase)
        sweep = 0.62 + 0.42 * math.sin(phase)
    flen = (0.62 if adult else 0.52) * L
    for s in (1, -1):
        root = np.array([0.24 * L, -0.03 * L, 0.3 * L * s])
        d = np.array([-math.sin(sweep) * math.cos(elev), math.sin(elev), s * math.cos(sweep) * math.cos(elev)])
        M = frame_from(d, np.array([0, 1.0, 0]) if abs(d[1]) < 0.9 else np.array([1.0, 0, 0]))
        P.append(Prim(FLIP, root + d * flen * 0.36, (flen * 0.4, 0.028 * L, 0.115 * L), M=M, part=7 + (s > 0)))
        P.append(Prim(FLIP, root + d * flen * 0.72, (flen * 0.3, 0.022 * L, 0.07 * L), M=M, part=7 + (s > 0)))
    # rear flippers: small paddles out and back, a gentle steering wiggle
    for s in (1, -1):
        root = np.array([-0.36 * L, -0.03 * L, 0.2 * L * s])
        e2 = 0.15 * math.sin(phase + 1.0) if not glide else 0.0
        d = np.array([-0.75, e2 - 0.08, 0.66 * s])
        M = frame_from(d, np.array([0, 1.0, 0]))
        P.append(Prim(FLIP, root + M[:, 0] * 0.1 * L, (0.13 * L, 0.022 * L, 0.075 * L), M=M, part=9 + (s > 0)))
    return P


def scute_id(p, L, bt):
    """Carapace plates from the body-space hit point: 5 vertebrals, 4 costals a side, a marginal ring."""
    u = p[..., 0] / (0.5 * L)
    v = p[..., 2] / (0.41 * L)
    r = np.sqrt(u * u + v * v)
    ang = np.arctan2(v, u)
    marg = r > 0.86
    ids = np.where(marg, 100 + np.floor((ang + math.pi) / (2 * math.pi / 24)).astype(int), 0)
    wob = 0.04 * np.cos((u + 1) * math.pi * 2.5)
    vert = np.abs(v) < 0.25 + wob
    vi = 1 + np.clip(np.floor((u + 0.86) / (1.72 / 5)), 0, 4).astype(int)
    ci = np.clip(np.floor((u + 0.8 + 0.25 * np.abs(v)) / (1.66 / 4)), 0, 3).astype(int)
    ids = np.where(marg, ids, np.where(vert, vi, 10 + ci + 10 * (v > 0)))
    return ids


def plas_id(p, L):
    u = p[..., 0] / (0.45 * L)
    v = p[..., 2]
    cuts = np.array([-0.62, -0.25, 0.12, 0.45, 0.7])
    return 1 + (np.digitize(u, cuts)) * 2 + (v > 0)


def edges(idmap, valid):
    """True where a pixel's id differs from its right or lower neighbour (inside valid)."""
    e = np.zeros_like(valid)
    e[:, :-1] |= (idmap[:, :-1] != idmap[:, 1:]) & valid[:, 1:]
    e[:-1, :] |= (idmap[:-1, :] != idmap[1:, :]) & valid[1:, :]
    return e & valid


def near(mask, n):
    out = mask.copy()
    for _ in range(n):
        d = out.copy()
        d[1:] |= out[:-1]; d[:-1] |= out[1:]; d[:, 1:] |= out[:, :-1]; d[:, :-1] |= out[:, 1:]
        out = d
    return out


def ramp_pick(pal, inten, dith, mask, shift=None):
    n = len(pal)
    idx = np.clip(np.floor(inten * n + (dith - 0.5) * 0.9), 0, n - 1).astype(int)
    if shift is not None: idx = np.clip(idx + shift, 0, n - 1)
    return np.array(pal)[idx][mask]


def render(L, phase=0.0, roll=0.0, yaw=0.0, adult=False, glide=False, size=None, raw=False):
    pal = PALS["adult" if adult else "baby"]
    bt = 0.21 if adult else 0.25
    P = model(L, phase, adult, glide)
    R = rx(PITCH) @ ry(yaw) @ rx(roll)              # body -> world
    W, H = size
    iy, ix = np.mgrid[0:H, 0:W]
    sx = (ix + 0.5 - W / 2) / S                      # world (art px), y up
    sy = -(iy + 0.5 - H / 2) / S
    o_w = np.stack([sx, sy, np.full_like(sx, 10 * L)], -1)
    d_w = np.array([0, 0, -1.0])
    o_b = o_w @ R                                    # R^T o (row vectors)
    d_b = R.T @ d_w
    best_t = np.full((H, W), np.inf)
    mat = np.zeros((H, W), int); part = np.zeros((H, W), int)
    pb = np.zeros((H, W, 3)); nb = np.zeros((H, W, 3)); inner = np.zeros((H, W), bool)
    for pr in P:
        ol = ((o_b - pr.c) @ pr.M) / pr.ax
        dl = (pr.M.T @ d_b) / pr.ax
        a = dl @ dl
        b = 2 * (ol @ dl)
        c = (ol * ol).sum(-1) - 1
        disc = b * b - 4 * a * c
        hit = disc >= 0
        sq = np.sqrt(np.where(hit, disc, 0))
        for t, is_inner in (((-b - sq) / (2 * a), False), ((-b + sq) / (2 * a), True)):
            ql = ol + t[..., None] * dl
            ok = hit.copy()
            if pr.clip is not None:
                ok &= (ql[..., 1] * pr.clip >= 0)
            elif is_inner:
                ok &= False
            better = ok & (t < best_t)
            if not better.any(): continue
            best_t[better] = t[better]
            mat[better] = pr.mat if not (is_inner and pr.mat == CARA) else UNDER
            part[better] = pr.part
            inner[better] = is_inner
            pb[better] = (o_b + t[..., None] * d_b)[better]
            n = (ql / pr.ax) @ pr.M.T
            n = n / np.linalg.norm(n, axis=-1, keepdims=True)
            nb[better] = np.where(is_inner, -1, 1) * n[better]
    # the near root of a clipped half may fail while its far root passes: done above (inner)
    a_mask = mat > 0
    nw = nb @ R.T                                     # world normals
    diff = np.clip(nw @ LIGHT, 0, 1)
    inten = 0.22 + 0.78 * diff
    dith = BAYER[iy % 4, ix % 4]
    spec = (nw @ HALF)
    if raw:                                          # hand the geometry to pixel_painter (unified style)
        m = mat == CARA
        return dict(mat=mat, part=part, lit=diff, spec=spec, pb=pb, depth=best_t,
                    scute=np.where(m, scute_id(pb, L, bt), -1),
                    plate=np.where(mat == PLAS, plas_id(pb, L), -1))
    rgb = np.zeros((H, W, 3), int)

    # ---- carapace: per-scute bevel, crisp seams, wet glint
    m = mat == CARA
    sid = np.where(m, scute_id(pb, L, bt), -1)
    seam = edges(sid, m)
    bevel = near(seam, 2) & m & ~seam
    rgb[m] = ramp_pick(pal["cara"], inten * 0.95 + 0.03, dith, m, np.where(bevel, -1, 0))
    # pale radiating streaks on the big scutes (young green turtles have them)
    streak = m & ~bevel & (np.sin(np.arctan2(pb[..., 2], pb[..., 0] + 0.1 * L) * 26) > 0.86) & (sid < 100) & (inten > 0.55)
    rgb[streak] = np.array(pal["cara"])[np.clip(np.floor(inten[streak] * 6 + 0.6).astype(int), 0, 5)]
    rgb[seam] = pal["seam"]
    g = m & (spec > 0.988) & ~seam
    rgb[g] = pal["glint"]
    # ---- underside of the overhanging shell rim
    m2 = mat == UNDER
    rgb[m2] = pal["under"]
    # ---- plastron: plates + seams
    m3 = mat == PLAS
    pid = np.where(m3, plas_id(pb, L), -1)
    pseam = edges(pid, m3)
    rgb[m3] = ramp_pick(pal["plas"], inten, dith, m3)
    rgb[pseam] = pal["pseam"]
    # ---- skin + flippers: a net of scales (cells in body space), lighter leading edge on flippers
    m4 = (mat == SKIN) | (mat == FLIP)
    cell = 0.075 * L if not adult else 0.06 * L
    q = pb / cell
    cid = (np.floor(q[..., 0] + 0.5 * np.floor(q[..., 2])).astype(int) * 7919 + np.floor(q[..., 1]).astype(int) * 104729 +
           np.floor(q[..., 2]).astype(int) * 31) + part * 1000003
    cid = np.where(m4, cid, -1)
    net = edges(cid, m4)
    rgb[m4] = ramp_pick(pal["skin"], inten, dith, m4)
    sk = np.array(pal["skin"])
    ii = np.clip(np.floor(inten * len(sk) + (dith - 0.5) * 0.9), 0, len(sk) - 1).astype(int)
    rgb[net] = sk[np.clip(ii[net] - 1, 0, len(sk) - 1)]
    # mouth line on the head (a gentle smile)
    head = part == 4
    hx = pb[..., 0]; hy = pb[..., 1]
    hs = 1.22 if not adult else 1.0
    hcx = 0.5 * L + 0.14 * L * hs
    mouth = head & (hx > hcx + 0.02 * L * hs) & (np.abs(hy - (0.015 * L - 0.035 * L * hs - 0.12 * (hx - hcx))) < 0.009 * L * hs + 0.12)
    rgb[mouth] = sk[0]
    # ---- eyes with a catch-light toward the light
    m6 = mat == EYE
    rgb[m6] = pal["eye"]
    rgb[m6 & (spec > 0.80)] = pal["catch"]

    # ---- lines: 1px where one part passes in front of another (depth step), 2px outline
    fg = np.zeros((H, W), bool)
    dz = np.where(a_mask, best_t, 1e9)
    jump = 0.08 * L
    for sl_a, sl_b in (((slice(None), slice(1, None)), (slice(None), slice(None, -1))),
                       ((slice(1, None), slice(None)), (slice(None, -1), slice(None)))):
        da, db = dz[sl_a], dz[sl_b]
        pa, pb2 = part[sl_a], part[sl_b]
        step = (pa != pb2) & (np.abs(da - db) > jump) & a_mask[sl_a] & a_mask[sl_b]
        # line on the FAR pixel so the near part keeps its edge
        far_a = step & (da > db)
        far_b = step & (db > da)
        fg[sl_a] |= far_a; fg[sl_b] |= far_b
    rgb[fg] = pal["outline"]
    img = np.zeros((H, W, 4), np.uint8)
    img[a_mask, :3] = rgb[a_mask]; img[a_mask, 3] = 255
    ol = outline_of(a_mask, 2)
    img[ol, :3] = pal["outline"]; img[ol, 3] = 255
    return img


PAINT = True                                   # 1x pixel grid via pixel_painter (the unified style)


def painted(L, phase=0.0, roll=0.0, yaw=0.0, adult=False, glide=False, size=None):
    """render on the 1x art grid and finish with pixel_painter; returns a 4x (128 PPU) image of `size`."""
    global S
    import pixel_painter as pp
    W4, H4 = size
    keep, S = S, 1
    try:
        b = render(L, phase, roll=roll, yaw=yaw, adult=adult, glide=glide, size=(W4 // 4, H4 // 4), raw=True)
    finally:
        S = keep
    H, W = b["mat"].shape
    p = pp.Painter(W, H)
    names = {CARA: "straw" if adult else "green", UNDER: "brown" if adult else "moss", PLAS: "cream",
             SKIN: "green" if adult else "teal", FLIP: "green" if adult else "teal", EYE: "teal"}
    for k, name in names.items():
        p.mat[b["mat"] == k] = name
    p.lit = np.clip(b["lit"] * 0.85 + 0.24, 0, 1)
    p.part = b["part"]
    cara = b["mat"] == CARA
    seams = edges(b["scute"], cara) | edges(b["plate"], b["mat"] == PLAS)
    p.mark(seams, tone=0)
    sc = b["scute"]
    for sid in np.unique(sc[cara & ~seams]):                # each plate one flat colour + a lit top edge
        m = cara & ~seams & (sc == sid)
        t = max(1, min(2, int(np.digitize(min(1.0, p.lit[m].mean() + 0.18), (0.3, 0.62, 0.9)))))
        p.mark(m, tone=t)
        p.mark(m & ~np.roll(m, 1, 0), tone=t + 1)
    p.mark(b["mat"] == UNDER, tone=0)
    em = b["mat"] == EYE
    for part in set(b["part"][em].tolist()):
        ys, xs = np.nonzero(em & (b["part"] == part))
        if len(xs) < 1: continue
        p.eye(xs.mean() + 0.5, ys.mean() + 0.5, 0.75 if not adult else 1.0)
    img = pp.to_screen(p.finish(), 4)
    out = np.zeros((H4, W4, 4), np.uint8)
    out[:img.shape[0], :img.shape[1]] = img[:H4, :W4]
    return out


def frames(L, adult=False):
    size = (int(2.3 * L * S) // 8 * 8, int(2.0 * L * S) // 8 * 8)
    R = painted if PAINT else render
    out = {}
    n = 6
    for k in range(n):
        out[f"f{k}"] = R(L, 2 * math.pi * k / n, adult=adult, size=size)
    if not adult:
        for k in range(16):
            out[f"roll{k}"] = R(L, 0, roll=2 * math.pi * k / 16, glide=True, size=size)
        for k in range(7):
            out[f"turn{k}"] = R(L, 0, yaw=math.pi * k / 6, glide=True, size=size)
    # one shared, centred canvas: trim symmetric empty margins
    a = np.zeros(next(iter(out.values())).shape[:2], bool)
    for im in out.values(): a |= im[..., 3] > 0
    ys, xs = np.nonzero(a)
    H, W = a.shape
    mx = min(xs.min(), W - 1 - xs.max()) - 2; my = min(ys.min(), H - 1 - ys.max()) - 2
    mx, my = max(0, mx), max(0, my)
    if PAINT: mx, my = mx // 4 * 4, my // 4 * 4                  # keep the 1x grid
    return {k: v[my:H - my, mx:W - mx] for k, v in out.items()}


def bubble(r):
    """a wake bubble: thin bright rim, faint see-through fill, a catch-light."""
    n = int(2 * r + 4)
    iy, ix = np.mgrid[0:n, 0:n]
    d = np.hypot(ix + 0.5 - n / 2, iy + 0.5 - n / 2)
    img = np.zeros((n, n, 4), np.uint8)
    fill = d <= r
    img[fill] = (170, 228, 255, 60)
    rim = fill & (d > r - (1.2 if r > 3 else 1.0))
    img[rim] = (214, 244, 255, 230)
    lower = rim & (iy + 0.5 > n / 2 + r * 0.3)
    img[lower] = (150, 214, 246, 200)
    cx, cy = n / 2 - r * 0.38, n / 2 - r * 0.38
    hl = np.hypot(ix + 0.5 - cx, iy + 0.5 - cy) <= max(0.8, r * 0.28)
    img[hl & fill] = (255, 255, 255, 255)
    return img


def main():
    written = []

    def save(img, path):
        Image.fromarray(img).save(path); written.append(path)

    for name, L in (("baby", 32), ("young", 44)):           # big enough to spot next to the fish
        for k, im in frames(L).items():
            save(im, RES + f"turtle_{name}_{k}.png")
    for k, im in frames(60, adult=True).items():
        save(im, RES + f"seaturtle_{k}.png")
    for i, r in enumerate((2.6, 3.8, 5.4)):
        save(bubble(r), RES + f"wake_bubble_{i}.png")
    # shop art: a 3/4 view (yawed a little toward you, a touch rolled so the shell top shows)
    shop = (painted if PAINT else render)(30, 0.8, roll=math.radians(18), yaw=math.radians(28), size=(int(2.3 * 30 * S) // 4 * 4, int(2.0 * 30 * S) // 4 * 4))
    a = shop[..., 3] > 0; ys, xs = np.nonzero(a)
    shop = shop[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    save(shop, ART + "turtle_shop.png")
    ic = Image.fromarray(shop)
    ic.thumbnail((24 * S, 16 * S), Image.NEAREST)
    canvas = Image.new("RGBA", (26 * S, 18 * S))
    canvas.alpha_composite(ic, ((26 * S - ic.width) // 2, (18 * S - ic.height) // 2))
    small = (painted if PAINT else render)(13, 0.8, roll=math.radians(18), yaw=math.radians(28), size=(int(2.3 * 13 * S) // 4 * 4, int(2.0 * 13 * S) // 4 * 4))
    a = small[..., 3] > 0; ys, xs = np.nonzero(a)
    small = small[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    canvas = Image.new("RGBA", (26 * S, 18 * S))
    canvas.alpha_composite(Image.fromarray(small), ((26 * S - small.shape[1]) // 2, (18 * S - small.shape[0]) // 2))
    save(np.array(canvas), UI + "critter_turtle.png")
    hd_pipeline.register_native(written)
    print("turtle frames:", len(written))


if __name__ == "__main__":
    main()
