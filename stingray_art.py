"""The MIDNIGHT RAY - Olive's rare stingray critter (2026-12-14), rendered from a little 3D model.

    python stingray_art.py          (then Unity: FINPALS > Build Stingray)

The ray is a heightfield disc (domed body, thin wings) plus a whip tail, sampled densely, projected
orthographically from a camera a good way above the side (you see its back) and z-buffered. It is
painted straight onto the STYLE B 2x grid (1 art px = 2x2 texels at 128 PPU): solid colour areas,
5-step banded shading, dark INK outline. Colours are the jar-art darks from finpals_palette.gpl:
deep plum back, magenta/pink spots, a glowing teal rim along the wing edges and a teal spine.

  Resources/Critters/stingray_swim_{0..15}  one smooth wing ripple (a wave runs nose -> tail)
  Resources/Critters/stingray_turn_{0..8}   yaw 0..180: facing right -> head-on -> facing left
  Resources/Critters/stingray_glow_*        matching soft teal glow (additive layer)
  Resources/Critters/stingray_tips.json     wing-tip / tail-tip offsets per swim frame (particle trails)
  Resources/UI/olive_stingray.png           shop icon (3/4 view)
"""
import json
import math

import numpy as np
from PIL import Image

import hd_pipeline

RES = "Assets/Resources/Critters/"
UI = "Assets/Resources/UI/"
ART_PPU = 64                                   # style B grid: 64 art px per unit, saved 2x at 128 PPU
PITCH = math.radians(40)                       # camera looks down on its back
LIGHT = np.array([-0.35, 0.86, 0.38]); LIGHT /= np.linalg.norm(LIGHT)

LD = 66.0                                      # disc length (art px)
WH = 50.0                                      # half wingspan
TAIL = 62.0
SWIM_N, TURN_N = 16, 9

INK = (28, 12, 36)
BACK = [(26, 9, 38), (42, 13, 60), (62, 18, 82), (89, 24, 108), (122, 52, 140)]   # cool shadow -> warm light
BELLY = [(84, 58, 104), (128, 100, 150), (176, 152, 196), (222, 206, 232)]
SPOT = [(78, 18, 82), (122, 16, 120), (170, 30, 150), (210, 70, 175)]
GLOW = [(16, 92, 87), (36, 175, 147), (30, 206, 155), (169, 251, 216)]
EYE = (14, 6, 20)

TOP, BOT, TAILM, EYEM = 1, 2, 3, 4


def rx(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def ry(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])


def half_width(u):
    return WH * np.sin(np.pi * np.clip(u, 0, 1) ** 1.25) ** 0.72


def disc(phase, amp):
    """dense surface samples of the disc: returns dict of arrays (N, M)"""
    u = np.linspace(0.0, 1.0, 260)[:, None]
    s = np.linspace(-1.0, 1.0, 240)[None, :]
    w = half_width(u)
    x = (u - 0.5) * LD + 0 * s
    z = s * w
    hb = 0.11 * LD * (1 - s * s).clip(0) ** 1.3 * np.sin(np.pi * u) ** 0.7
    wave = amp * WH * np.abs(s) ** 1.7 * np.sin(2 * np.pi * (0.85 * u + phase))
    # wing tips curl a little further than the wave (soft, flowing edges)
    wave += amp * 0.25 * WH * np.abs(s) ** 4 * np.sin(2 * np.pi * (0.85 * u + phase) - 0.6)
    top = np.stack([x, wave + hb, z], -1)
    bot = np.stack([x, wave - 0.35 * hb, z], -1)
    U = np.broadcast_to(u, (u.shape[0], s.shape[1]))
    S = np.broadcast_to(s, (u.shape[0], s.shape[1]))
    return top, bot, U, S


def normals(P, flip=False):
    du = np.gradient(P, axis=0)
    ds = np.gradient(P, axis=1)
    n = np.cross(ds, du)
    if flip: n = -n
    n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-9
    return n


def tail_points(phase, amp):
    t = np.linspace(0, 1, 120)[:, None]
    a = np.linspace(0, 2 * np.pi, 16, endpoint=False)[None, :]
    x = -LD / 2 - t * TAIL + 2.0
    y = (0.05 * LD * np.sin(2 * np.pi * (phase - 0.9 * t)) * (0.4 + t)) * (amp / 0.17 if amp > 0 else 0.3)
    r = 2.6 * (1 - t) + 0.55
    P = np.stack([x + 0 * a, y + r * np.sin(a), r * np.cos(a) + 0 * x], -1)
    c = np.stack([x + 0 * a, y + 0 * a, 0 * x + 0 * a], -1)
    n = P - c; n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-9
    T = np.broadcast_to(t, P.shape[:2])
    return P, n, T


def render(phase=0.0, amp=0.21, yaw=0.0, pitch=PITCH, size=(240, 170)):
    top, bot, U, S = disc(phase, amp)
    R = rx(pitch) @ ry(yaw)
    pts, nrm, mat, uu, ss = [], [], [], [], []
    for P, flip, m in ((top, False, TOP), (bot, True, BOT)):
        pts.append(P.reshape(-1, 3)); nrm.append(normals(P, flip).reshape(-1, 3))
        mat.append(np.full(P.shape[0] * P.shape[1], m)); uu.append(U.reshape(-1)); ss.append(S.reshape(-1))
    tp, tn, tt = tail_points(phase, amp)
    pts.append(tp.reshape(-1, 3)); nrm.append(tn.reshape(-1, 3)); mat.append(np.full(tp.shape[0] * tp.shape[1], TAILM))
    uu.append(-tt.reshape(-1)); ss.append(np.zeros(tp.shape[0] * tp.shape[1]))
    P = np.concatenate(pts) @ R.T; N = np.concatenate(nrm) @ R.T
    M = np.concatenate(mat); Uc = np.concatenate(uu); Sc = np.concatenate(ss)
    # faces pointing away from the camera are hidden (thin disc: pick the side you see)
    W, H = size
    px = np.floor(P[:, 0] + W / 2).astype(int); py = np.floor(-P[:, 1] + H / 2).astype(int)
    ok = (px >= 0) & (px < W) & (py >= 0) & (py < H)
    px, py, depth = px[ok], py[ok], -P[ok, 2]
    N, M, Uc, Sc = N[ok], M[ok], Uc[ok], Sc[ok]
    pid = py * W + px
    order = np.lexsort((depth, pid))
    pid_s = pid[order]
    first = np.ones(len(order), bool); first[1:] = pid_s[1:] != pid_s[:-1]
    sel = order[first]
    buf = dict(mat=np.zeros((H, W), int), lit=np.zeros((H, W)), u=np.zeros((H, W)), s=np.zeros((H, W)),
               depth=np.full((H, W), 1e9), facing=np.zeros((H, W)))
    yy, xx = py[sel], px[sel]
    n = N[sel]
    facing = n[:, 2]
    n = np.where(facing[:, None] < 0, -n, n)          # we see the side facing us
    buf["mat"][yy, xx] = np.where((M[sel] == TOP) & (facing < 0), BOT, np.where((M[sel] == BOT) & (facing < 0), TOP, M[sel]))
    buf["lit"][yy, xx] = np.clip(n @ LIGHT, 0, 1)
    buf["u"][yy, xx] = Uc[sel]; buf["s"][yy, xx] = Sc[sel]; buf["depth"][yy, xx] = depth[sel]
    # eyes: two bumps on top of the head
    eyes = []
    for sgn in (1, -1):
        u0 = 0.79
        w0 = half_width(np.array(u0))
        x0 = (u0 - 0.5) * LD; z0 = sgn * 0.2 * w0
        hb = 0.11 * LD * (1 - 0.04) ** 1.3 * np.sin(np.pi * u0) ** 0.7
        wave = amp * WH * 0.2 ** 1.7 * np.sin(2 * np.pi * (0.85 * u0 + phase))
        e = np.array([x0, wave + hb + 1.0, z0]) @ R.T
        eyes.append((e[0] + W / 2, -e[1] + H / 2, -e[2]))
    return buf, eyes, R


def paint(buf, eyes):
    H, W = buf["mat"].shape
    mat, lit, u, s = buf["mat"], buf["lit"], buf["u"], buf["s"]
    rgb = np.zeros((H, W, 3), int)
    glow = np.zeros((H, W), bool)
    band = lambda ramp, v: np.array(ramp)[np.clip((v * len(ramp)).astype(int), 0, len(ramp) - 1)]
    sil = mat > 0
    top = mat == TOP
    L = 0.08 + 0.8 * lit
    rgb[top] = band(BACK, L[top] * 0.95)
    # magenta spots in body space (jittered grid, round spots)
    cu, cs = u * 7.0, s * 5.0
    iu, is_ = np.floor(cu), np.floor(cs)
    h = (np.sin(iu * 12.9898 + is_ * 78.233) * 43758.5453) % 1.0
    h2 = (np.sin(iu * 39.346 + is_ * 11.135) * 23421.631) % 1.0
    du = cu - iu - (0.3 + 0.4 * h); ds = cs - is_ - (0.3 + 0.4 * h2)
    spot = top & (du * du + ds * ds < 0.05 + 0.035 * h) & (np.abs(s) < 0.84) & (u > 0.14) & (u < 0.88) & (h > 0.5)
    rgb[spot] = band(SPOT, L[spot])
    # glowing teal rim along the wing edges and a dotted glowing spine
    rim = top & (np.abs(s) > 0.92) & (u > 0.05)
    rgb[rim] = band(GLOW[1:], 0.4 + 0.6 * L[rim])
    spine = top & (np.abs(s) < 0.07) & (((u * 14.0) % 1.0) < 0.42) & (u > 0.2) & (u < 0.78)
    rgb[spine] = band(GLOW[1:], 0.5 + 0.5 * L[spine])
    glow |= rim | spine
    bot = mat == BOT
    rgb[bot] = band(BELLY, L[bot])
    rim_b = bot & (np.abs(s) > 0.94)
    rgb[rim_b] = GLOW[1]; glow |= rim_b
    tl = mat == TAILM
    rgb[tl] = band(BACK, L[tl] * 0.9)
    tip = tl & (u < -0.82)
    rgb[tip] = band(GLOW[1:], 0.5 + 0.5 * L[tip]); glow |= tip
    band2 = tl & (u < -0.55) & (u > -0.82) & (((-u * 18) % 1.0) < 0.45)
    rgb[band2] = band(SPOT, L[band2]);
    # eyes (bulging dark dots with a teal catch-light) - only if not hidden behind a nearer surface
    for ex, ey, ed in eyes:
        ix, iy = int(ex), int(ey)
        if 0 <= ix < W - 1 and 0 <= iy < H - 1 and abs(buf["depth"][iy, ix] - ed) < 6 and mat[iy, ix] == TOP:
            rgb[iy, ix] = EYE; rgb[iy, ix + 1] = EYE; rgb[iy + 1, ix] = EYE; rgb[iy + 1, ix + 1] = EYE
            rgb[iy, ix] = GLOW[3]
    # lines: where a nearer surface overlaps a farther one (wing over tail / body)
    d = np.where(sil, buf["depth"], 1e9)
    line = np.zeros((H, W), bool)
    for ax in (0, 1):
        a = np.roll(d, 1, ax)
        step = sil & np.roll(sil, 1, ax) & (np.abs(d - a) > 7)
        line |= step & (d > a)
        line |= np.roll(step & (a > d), -1, ax)
    line &= sil & ~glow
    rgb[line] = INK
    # ink outline outside the silhouette
    out = np.zeros_like(sil)
    for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
        out |= np.roll(np.roll(sil, dy, 0), dx, 1)
    out &= ~sil
    img = np.zeros((H, W, 4), np.uint8)
    img[sil, :3] = rgb[sil]; img[sil, 3] = 255
    img[out, :3] = INK; img[out, 3] = 255
    # soft teal glow layer (stepped halo round the glowing parts)
    g = np.zeros((H, W), float)
    m = glow.astype(float)
    for r, a in ((1, 0.55), (2, 0.32), (3, 0.16)):
        k = m.copy()
        for _ in range(r):
            k = np.maximum.reduce([k, np.roll(k, 1, 0), np.roll(k, -1, 0), np.roll(k, 1, 1), np.roll(k, -1, 1)])
        g = np.maximum(g, k * a)
    gimg = np.zeros((H, W, 4), np.uint8)
    gimg[..., 0], gimg[..., 1], gimg[..., 2] = 60, 230, 190
    gimg[..., 3] = (g * 255).astype(np.uint8)
    return img, gimg


def tip_points(phase, amp, yaw=0.0, size=(240, 170)):
    """screen offsets (units from the canvas centre, y up) of the near wing tip, far wing tip and tail tip"""
    R = rx(PITCH) @ ry(yaw)
    out = []
    u0 = 0.55
    for sgn in (1, -1):
        w0 = half_width(np.array(u0))
        wave = amp * WH * 1.0 * np.sin(2 * np.pi * (0.85 * u0 + phase)) + amp * 0.25 * WH * np.sin(2 * np.pi * (0.85 * u0 + phase) - 0.6)
        p = np.array([(u0 - 0.5) * LD, wave, sgn * w0]) @ R.T
        out.append([round(p[0] / ART_PPU, 3), round(p[1] / ART_PPU, 3)])
    tp, _, _ = tail_points(phase, amp)
    p = tp[-1].mean(0) @ R.T
    out.append([round(p[0] / ART_PPU, 3), round(p[1] / ART_PPU, 3)])
    return out


def main():
    size = (240, 170)
    frames, glows = {}, {}
    for k in range(SWIM_N):
        b, e, _ = render(phase=k / SWIM_N, amp=0.21, size=size)
        frames[f"swim_{k}"], glows[f"swim_{k}"] = paint(b, e)
    for k in range(TURN_N):
        b, e, _ = render(phase=0.3, amp=0.07, yaw=math.pi * k / (TURN_N - 1), size=size)
        frames[f"turn_{k}"], glows[f"turn_{k}"] = paint(b, e)
    # one shared, centred canvas
    a = np.zeros(size[::-1], bool)
    for im in list(frames.values()) + list(glows.values()): a |= im[..., 3] > 0
    ys, xs = np.nonzero(a)
    H, W = a.shape
    mx = max(0, min(xs.min(), W - 1 - xs.max()) - 1); my = max(0, min(ys.min(), H - 1 - ys.max()) - 1)
    written = []
    for k in frames:
        for kind, src in (("", frames), ("glow_", glows)):
            im = src[k][my:H - my, mx:W - mx]
            big = np.repeat(np.repeat(im, 2, 0), 2, 1)          # 2x grid -> 128 PPU texels
            path = RES + "stingray_" + kind + k + ".png"
            Image.fromarray(big).save(path); written.append(path)
    tips = {"swim": [tip_points(k / SWIM_N, 0.17) for k in range(SWIM_N)]}
    with open(RES + "stingray_tips.json", "w") as f: json.dump(tips, f)
    # shop icon: a 3/4 view from higher up, fitted into the Olive icon canvas (120x64)
    b, e, _ = render(phase=0.12, amp=0.14, yaw=math.radians(-28), pitch=math.radians(55), size=size)
    ic, _ = paint(b, e)
    ys, xs = np.nonzero(ic[..., 3]); ic = ic[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    im = Image.fromarray(ic)
    sc = min(60 / im.width, 32 / im.height)
    im = im.resize((max(1, int(im.width * sc)), max(1, int(im.height * sc))), Image.NEAREST)
    canvas = Image.new("RGBA", (60, 32))
    canvas.alpha_composite(im, ((60 - im.width) // 2, (32 - im.height) // 2))
    canvas = canvas.resize((120, 64), Image.NEAREST)
    canvas.save(UI + "olive_stingray.png"); written.append(UI + "olive_stingray.png")
    hd_pipeline.register_native(written)
    print("stingray:", len(written), "files, frame", frames["swim_0"][my:H - my, mx:W - mx].shape)


if __name__ == "__main__":
    main()
