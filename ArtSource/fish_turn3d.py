"""Rounded 3D turnarounds for the style-B fish (2026-12-10).

The old turns squeezed the side picture flat, so mid-turn a fish became a thin cut-out ("paper").
Here the side art is puffed into a body: the trunk gets a rounded cross-section (thickness grows
with the distance from its edge), fins stay thin. The model is turned toward the viewer and drawn
with a depth buffer, a touch of perspective and stepped light, then re-outlined on the 2x grid.
Mid-turn you see a round fish face-on, eyes either side of the head - not a sliver.

    python ArtSource/fish_turn3d.py [Species ...]     (default: every species with turn frames)

Writes Swim/turn_in_0..N-1 and turn_out_0..N-1 (N = 6) next to swim_0.png. Both sets are the
same angles: SwimAnimation plays in 0..N-1 (old facing), flips, then out N-1..0.
"""
import glob, os, sys, uuid, re
import numpy as np, cv2
from PIL import Image

N = 6
SS = 3                       # supersampling of the 2x grid while rendering
SLIM = {"Angelfish": .3, "Discus": .34, "Seahorse": .85, "Pygmy": .85, "Seadragon": .75, "Lionfish": .42, "Pufferfish": .75, "Betta": .42}
BOLD = {"Seahorse", "Pygmy", "Seadragon"}
K4 = np.array([[0, 1, 0], [1, 1, 1], [0, 1, 0]], np.uint8)
lum = lambda c: c[..., 0] * .3 + c[..., 1] * .55 + c[..., 2] * .15


def load_grid(path):
    a = np.array(Image.open(path).convert("RGBA"))
    return a, a[::2, ::2].astype(float)          # style-B art: every 2x2 block is one colour


def inpaint_rgb(rgb, mask, keep):
    """fill `mask` pixels from neighbouring `keep` pixels (nearest, by growing)"""
    rgb = rgb.copy(); have = keep & ~mask; todo = mask.copy()
    for _ in range(40):
        if not todo.any(): break
        acc = np.zeros_like(rgb); cnt = np.zeros(rgb.shape[:2])
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            sh = np.roll(np.roll(have, dy, 0), dx, 1); sc = np.roll(np.roll(rgb, dy, 0), dx, 1)
            acc += sc * sh[..., None]; cnt += sh
        grow = todo & (cnt > 0)
        rgb[grow] = acc[grow] / cnt[grow][:, None]; have |= grow; todo &= ~grow
    return rgb


def model(g, species):
    rgb, sil = g[..., :3], g[..., 3] > 0
    L = lum(rgb)
    ink = sil & (L < L[sil].min() + 14)
    edge = sil & ~cv2.erode(sil.astype(np.uint8), K4).astype(bool)
    outline = edge & ink if (edge & ink).sum() > .4 * edge.sum() else edge & (L < np.percentile(L[sil], 25))
    if species in BOLD:   # 2-pixel outline: the inner ring of ink belongs to the outline too
        outline |= ink & cv2.dilate(outline.astype(np.uint8), K4).astype(bool)
    ink_col = np.median(rgb[outline], 0) if outline.any() else np.array([16, 10, 28.])
    inner = sil & ~outline
    # eyes: small dark islands inside the body (kept only on the outer surface)
    n, lab, st, _ = cv2.connectedComponentsWithStats((ink & ~outline).astype(np.uint8))
    eye = np.zeros_like(sil)
    for j in range(1, n):
        if st[j, 4] <= 30: eye |= lab == j
    eye_zone = cv2.dilate(eye.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool) & inner
    wall = inpaint_rgb(rgb, eye_zone | outline | ink, inner & ~ink)   # sides of the body: plain colour, no lines
    lines = ink & ~eye_zone & ~outline
    surf = inpaint_rgb(rgb, outline | lines, inner & ~lines)   # colour for the faces (eyes kept, thin ink lines dropped)
    # trunk vs fins: opening with a disk ~ a fifth of the fish height removes the thin fins
    ys, xs = np.nonzero(sil); hgt = ys.max() - ys.min() + 1; wid = xs.max() - xs.min() + 1
    r = max(2, int(min(hgt, wid) * .16))
    disk = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1))
    trunk = cv2.morphologyEx(sil.astype(np.uint8), cv2.MORPH_OPEN, disk).astype(bool)
    nb, lb, sb, _ = cv2.connectedComponentsWithStats(trunk.astype(np.uint8))
    if nb > 1: trunk = lb == 1 + np.argmax(sb[1:, 4])
    trunk = cv2.dilate(trunk.astype(np.uint8), K4).astype(bool) & sil
    d = cv2.distanceTransform(trunk.astype(np.uint8), cv2.DIST_L2, 5)
    dmax = max(1., d.max())
    # oval cross-section per column (fish are about as thick as k x their height), rounded off at the
    # nose and tail by the distance to the trunk's end
    k = SLIM.get(species, .48)   # head-on a fish is about half as wide as it is tall
    ell = np.zeros(sil.shape)
    for x in np.nonzero(trunk.any(0))[0]:
        yy = np.nonzero(trunk[:, x])[0]; y0, y1 = yy.min(), yy.max(); a = max(1., (y1 - y0 + 1) / 2); yc = (y0 + y1) / 2
        u = np.clip((yy - yc) / a, -1, 1)
        ell[yy, x] = k * a * np.sqrt(1 - u * u * .9)
    ell_r = np.zeros(sil.shape)                 # same across each row: upright fish (seahorses) are thin this way
    for y in np.nonzero(trunk.any(1))[0]:
        xx = np.nonzero(trunk[y])[0]; x0, x1 = xx.min(), xx.max(); a = max(1., (x1 - x0 + 1) / 2); xc = (x0 + x1) / 2
        u = np.clip((xx - xc) / a, -1, 1)
        ell_r[y, xx] = k * a * np.sqrt(1 - u * u * .9)
    if species in BOLD: ell = ell_r          # upright swimmers: measured across, not top to bottom
    t = np.where(trunk, np.minimum(ell, 1.6 * d + .5), 0.)
    t = np.where(sil & ~trunk, .5, t)                          # fins: a thin sheet
    t = cv2.GaussianBlur(t.astype(np.float32), (0, 0), .8) * sil
    t = np.where(sil, np.maximum(t, .5), 0)
    cy, cx = np.mean(np.nonzero(trunk), 1) if trunk.any() else np.mean(np.nonzero(sil), 1)
    return dict(sil=sil, surf=surf, wall=wall, t=t, cx=cx, cy=cy, ink=ink_col, length=wid)


def render(m, theta, shape):
    h, w = shape
    sil, t = m["sil"], m["t"]
    ys, xs = np.nonzero(sil)
    S = SS
    H, W = h * S, w * S
    zbuf = np.full((H, W), -1e9); col = np.zeros((H, W, 3)); hit = np.zeros((H, W), bool)
    c, s = np.cos(theta), np.sin(theta)
    D = 4.5 * m["length"]
    # sub-pixel sampling of each source cell so the rendered surface has no holes
    offs = (np.arange(2 * S) + .5) / (2 * S) - .5   # 2x denser than the output so perspective never opens gaps
    for oy in offs:
        for ox in offs:
            X = xs + ox - m["cx"]; Y = ys + oy - m["cy"]; T = t[ys, xs]
            steps = np.maximum(2, np.ceil(2 * T * S).astype(int) + 1)
            rep = np.repeat(np.arange(len(xs)), steps)
            k = np.concatenate([np.linspace(-1, 1, n_) for n_ in steps])
            Z = k * T[rep]
            Xr, Yr = X[rep], Y[rep]
            depth = Xr * s + Z * c                     # toward the viewer (the nose swings out first)
            sx = Xr * c - Z * s
            p = 1 / (1 - depth / D)                    # gentle perspective
            px = np.round((sx * p + m["cx"]) * S - .5).astype(int)
            py = np.round((Yr * p + m["cy"]) * S - .5).astype(int)
            ok = (px >= 0) & (px < W) & (py >= 0) & (py < H)
            px, py, depth, rep_, kk = px[ok], py[ok], depth[ok], rep[ok], k[ok]
            order = np.argsort(depth)                  # later (nearer) wins
            px, py, depth, rep_, kk = px[order], py[order], depth[order], rep_[order], kk[order]
            better = depth > zbuf[py, px]
            px, py, depth, rep_, kk = px[better], py[better], depth[better], rep_[better], kk[better]
            zbuf[py, px] = depth
            face = kk > .97
            cc = np.where(face[:, None], m["surf"][ys[rep_], xs[rep_]], m["wall"][ys[rep_], xs[rep_]])
            col[py, px] = cc; hit[py, px] = True
    # stepped light from the screen-space depth slope: the side turning away darkens, the near side brightens
    # depth smoothed first (raw z-buffer has tiny steps where the source column changes -> dashed seams)
    zf = np.where(hit, zbuf, 0.).astype(np.float32); wt = hit.astype(np.float32)
    sig = 1.6 * S
    zs = cv2.GaussianBlur(zf, (0, 0), sig) / np.maximum(cv2.GaussianBlur(wt, (0, 0), sig), 1e-3)
    gx = np.gradient(zs, axis=1) * hit
    shade = 1 + .14 * np.round(np.clip(-gx * 1.1, -1.5, 1.5) * 2) / 2 * min(1, abs(s) * 1.6)
    col = np.clip(col * shade[..., None], 0, 255)
    # back to the 2x grid: majority vote of each SSxSS cell
    out = np.zeros((h, w, 4))
    hb = hit.reshape(h, S, w, S).mean((1, 3))
    cb = col.reshape(h, S, w, S, 3)
    center = cb[:, S // 2, :, S // 2]
    out[..., :3] = center
    out[..., 3] = (hb >= .45) * 255
    miss = (out[..., 3] > 0) & ~hit.reshape(h, S, w, S)[:, S // 2, :, S // 2]
    if miss.any():
        avg = (cb * hit.reshape(h, S, w, S)[..., None]).sum((1, 3)) / np.maximum(1, hit.reshape(h, S, w, S).sum((1, 3)))[..., None]
        out[miss, :3] = avg[miss]
    return out


def outline(o, ink, bold):
    sil = o[..., 3] > 0
    sil0 = sil.copy()
    sil = cv2.morphologyEx(sil.astype(np.uint8), cv2.MORPH_CLOSE, K4).astype(bool)
    nh, lh, sh, _ = cv2.connectedComponentsWithStats((~sil).astype(np.uint8), connectivity=4)
    H_, W_ = sil.shape
    for j in range(1, nh):                     # fill pinholes left by the render (not the outside)
        x_, y_, w_, h_, _ = sh[j]
        if x_ > 0 and y_ > 0 and x_ + w_ < W_ and y_ + h_ < H_: sil |= lh == j
    fill = sil & ~sil0
    if fill.any(): o[..., :3] = inpaint_rgb(o[..., :3], fill, sil0)
    o[..., 3] = np.where(sil, 255, 0)
    edge = sil & ~cv2.erode(sil.astype(np.uint8), K4).astype(bool)
    o[edge, :3] = ink
    if bold:
        ring = cv2.dilate(sil.astype(np.uint8), K4).astype(bool) & ~sil
        o[ring, :3] = ink; o[ring, 3] = 255
    # lone pixels take their neighbours' colour (keeps the stepped look clean)
    body = sil & ~edge
    # specks: 1-2 px dark bits inside the body are squeezed detail lines, not features (pupils are bigger)
    Lo = lum(o[..., :3]); dark = body & (Lo < lum(np.array(ink, float)) + 40)
    nd, ld, sd, _ = cv2.connectedComponentsWithStats(dark.astype(np.uint8), connectivity=8)
    speck = np.zeros_like(dark)
    for j in range(1, nd):
        if sd[j, 4] <= 2: speck |= ld == j
    if speck.any(): o[..., :3] = inpaint_rgb(o[..., :3], speck, body & ~dark)
    for _ in range(2):
        q = o[..., :3].copy()
        for y, x in zip(*np.nonzero(body)):
            nb = [tuple(q[y + dy, x + dx]) for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0))
                  if 0 <= y + dy < q.shape[0] and 0 <= x + dx < q.shape[1] and body[y + dy, x + dx]]
            if len(nb) >= 3:
                me = q[y, x]
                if all(np.abs(np.array(n_) - me).sum() > 40 for n_ in nb):
                    vals = {}
                    for n_ in nb: vals[n_] = vals.get(n_, 0) + 1
                    o[y, x, :3] = max(vals, key=vals.get)
    return o


def write_png(arr2, full_shape, path, meta_from):
    up = np.repeat(np.repeat(np.clip(arr2, 0, 255).astype(np.uint8), 2, 0), 2, 1)
    H, W = full_shape
    canvas = np.zeros((H, W, 4), np.uint8)
    canvas[:min(H, up.shape[0]), :min(W, up.shape[1])] = up[:H, :W]
    Image.fromarray(canvas).save(path)
    if not os.path.exists(path + ".meta"):
        meta = open(meta_from).read()
        meta = re.sub(r"guid: [0-9a-f]{32}", "guid: " + uuid.uuid4().hex, meta, count=1)
        open(path + ".meta", "w").write(meta)


def make_species(sp):
    d = f"Assets/Art/Fish/{sp}/Swim"
    src = os.path.join(d, "swim_0.png")
    if not os.path.exists(src) or not os.path.exists(os.path.join(d, "turn_in_0.png")): return 0
    full, g = load_grid(src)
    m = model(g, sp)
    meta_from = os.path.join(d, "turn_in_0.png.meta")
    for k in range(N):
        th = np.radians(90 * (k + .5) / N)
        o = outline(render(m, th, g.shape[:2]), m["ink"], sp in BOLD)
        for kind in ("turn_in", "turn_out"):
            write_png(o, full.shape[:2], os.path.join(d, f"{kind}_{k}.png"), meta_from)
    return N


if __name__ == "__main__":
    sps = sys.argv[1:] or sorted(os.path.basename(os.path.dirname(os.path.dirname(p)))
                                 for p in glob.glob("Assets/Art/Fish/*/Swim/turn_in_0.png"))
    for sp in sps:
        print(sp, make_species(sp))
