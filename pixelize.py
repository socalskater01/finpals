"""PIXELIZE: put existing art on the 1x pixel grid in the FINPALS painter style.

The user picked the 1x look (1 art px = 4 x 4 screen px at 1920 x 1080) with the brighter palette.
Every sprite file keeps its size, pivot and GUID; only the pixels change:

  SOURCE     the clean hand-made 1x original from ArtSource/px1x/ when its silhouette still matches
             the current asset, else the current 4x art reduced to the 1x grid (each 4 x 4 block
             takes the colour that dominates its centre)
  COLOUR     the painter's brighten() lift (mid and light tones lifted, a touch more saturation);
             darks / outlines stay dark
  OUTLINE    the painter's selective outline: an existing dark rim becomes the body colour's own
             shadow on the lit side (body below / right of it) and INK on the shade side
  SOFT ART   glows, light shafts, auras (lots of half-transparent pixels): averaged per block,
             alpha stepped to 5 levels with an ordered dither - pixel glow, no outline
  TONE MAPS  (data textures read by shaders) - grid only, colours untouched

    python pixelize.py PATH [PATH ...]           convert files / folders in place
    python pixelize.py --preview OUT.png PATH...  write a before / after sheet only
"""
import colorsys
import json
import os
import sys

import numpy as np
from PIL import Image

import pixel_painter as pp

ROOT = os.path.dirname(os.path.abspath(__file__))
K = 4
ARCH = os.path.join(ROOT, "ArtSource", "px1x")
BAYER = pp.BAYER
INK = np.array(pp.INK)

SKIP_PARTS = ("/AppIcon/", "/Screenshots/", "/TextMesh", "Offspring", "Care/req_",
              "Critters/turtle_", "Critters/seaturtle_", "turtle_shop", "critter_turtle", "Merchant/mystery")   # painted by their own scripts


# ---------------------------------------------------------------- colour
def brighten_rgb(rgb):
    """rgb: (..., 3) uint8 -> brighter, a bit juicier; near-black stays put."""
    f = rgb.reshape(-1, 3).astype(float) / 255.0
    out = np.empty_like(f)
    cache = {}
    for i, c in enumerate(map(tuple, f)):
        r = cache.get(c)
        if r is None:
            h, s, v = colorsys.rgb_to_hsv(*c)
            w = np.clip((v - 0.16) / 0.34, 0, 1)            # 0 for darks/outlines, 1 from mid tones up
            v2 = v + (1 - v) * 0.2 * w
            s2 = min(1.0, s * (1 + 0.07 * w))
            r = colorsys.hsv_to_rgb(h, s2, v2)
            cache[c] = r
        out[i] = r
    return np.round(out * 255).astype(np.uint8).reshape(rgb.shape)


def lum(rgb):
    rgb = np.asarray(rgb, float)
    return rgb[..., 0] * 0.3 + rgb[..., 1] * 0.59 + rgb[..., 2] * 0.11


def shadow_of(c):
    h, s, v = colorsys.rgb_to_hsv(*(np.asarray(c, float) / 255.0))
    h = (h - 0.03) % 1.0                                     # shadows lean a little toward red/plum
    return tuple(int(round(x * 255)) for x in colorsys.hsv_to_rgb(h, min(1, s * 1.15 + 0.1), v * 0.5))


# ---------------------------------------------------------------- grid
def own_palette(img, n=None):
    """the main colours of a piece of art (most used first), merged when nearly equal."""
    a = img[..., 3] >= 128
    cols, cnt = np.unique(img[a][:, :3], axis=0, return_counts=True)
    order = np.argsort(-cnt)
    n = n or (48 if a.sum() > 40000 else 32)
    pal = []
    for i in order:
        c = cols[i].astype(float)
        if all(np.abs(c - p).sum() > 28 for p in pal):
            pal.append(c)
        if len(pal) >= n: break
    return np.array(pal)


def reduce_avg(img):
    """4x art -> 1x grid: alpha by majority, colour = block average snapped to the art's own main colours,
    small dark / bright features kept."""
    H, W = img.shape[:2]
    h, w = -(-H // K), -(-W // K)
    pad = np.zeros((h * K, w * K, 4), np.uint8)
    pad[:H, :W] = img
    b = pad.reshape(h, K, w, K, 4).transpose(0, 2, 1, 3, 4).reshape(h, w, K * K, 4).astype(float)
    op = b[..., 3] >= 128
    keep = op.sum(-1) >= (K * K) // 2
    pal = own_palette(img)
    if len(pal) == 0:
        return np.zeros((h, w, 4), np.uint8)
    n = np.maximum(op.sum(-1), 1)[..., None]
    avg = (b[..., :3] * op[..., None]).sum(-2) / n
    # snap to the art's own colours (weighted toward hue/value match)
    d = ((avg[:, :, None, :] - pal[None, None]) ** 2).sum(-1)
    snap = pal[d.argmin(-1)]
    Lb = lum(snap)
    Lp = lum(b[..., :3])
    dark = op & (Lp < np.minimum(Lb * 0.5, Lb - 50)[..., None])
    bright = op & (Lp > np.maximum(Lb + 70, 200)[..., None])
    out = np.zeros((h, w, 4), np.uint8)
    out[..., :3] = snap
    full = op.sum(-1) == K * K
    for y, x in zip(*np.nonzero(full & (dark.sum(-1) >= 5))):
        px = b[y, x][dark[y, x]]; out[y, x, :3] = px[lum(px[:, :3]).argmin()][:3]
    for y, x in zip(*np.nonzero(full & (bright.sum(-1) >= 4) & (dark.sum(-1) < 5))):
        px = b[y, x][bright[y, x]]; out[y, x, :3] = px[lum(px[:, :3]).argmax()][:3]
    # silhouette blocks: take the outline colour if it dominates the block
    edge = keep & ~full
    for y, x in zip(*np.nonzero(edge)):
        px = b[y, x][op[y, x]]
        Ld = lum(px[:, :3])
        if (Ld < 70).sum() * 2 >= len(px): out[y, x, :3] = px[Ld.argmin()][:3]
    out[..., 3] = np.where(keep, 255, 0)
    global LAST_DARK
    LAST_DARK = ((Lp < 90) & op).sum(-1) >= 3
    return out


LAST_DARK = None


def reduce_block(img):
    """4x art -> 1x grid. alpha by majority, colour = the dominant colour of the block centre."""
    H, W = img.shape[:2]
    h, w = -(-H // K), -(-W // K)
    pad = np.zeros((h * K, w * K, 4), np.uint8)
    pad[:H, :W] = img
    b = pad.reshape(h, K, w, K, 4).transpose(0, 2, 1, 3, 4).reshape(h, w, K * K, 4)
    opaque = b[..., 3] >= 128
    out = np.zeros((h, w, 4), np.uint8)
    keep = opaque.sum(-1) >= (K * K) // 2
    centre = [5, 6, 9, 10]                                    # the 2 x 2 middle of a 4 x 4 block
    for y, x in zip(*np.nonzero(keep)):
        px = b[y, x]
        cand = [tuple(px[i]) for i in centre if px[i, 3] >= 128] or [tuple(p) for p in px[opaque[y, x]]]
        vals, cnt = np.unique(np.array(cand), axis=0, return_counts=True)
        pick = vals[cnt.argmax()]
        # keep small features (pupils, catch-lights, seams): a clear cluster much darker / brighter
        # than the block wins, unless the block is on the silhouette (outline handled later)
        op = px[opaque[y, x]]
        if len(op) == K * K:
            Lp, Lb = lum(op[:, :3]), lum(pick[:3])
            dark, bright = Lp < min(Lb * 0.5, Lb - 50), Lp > max(Lb + 70, 200)
            if dark.sum() >= 4: pick = op[dark][Lp[dark].argmin()]
            elif bright.sum() >= 3: pick = op[bright][Lp[bright].argmax()]
        out[y, x] = pick
        out[y, x, 3] = 255
    return out


def reduce_soft(img):
    """glows: average per block (premultiplied), alpha stepped to 5 levels with an ordered dither."""
    H, W = img.shape[:2]
    h, w = -(-H // K), -(-W // K)
    pad = np.zeros((h * K, w * K, 4), float)
    pad[:H, :W] = img
    b = pad.reshape(h, K, w, K, 4).transpose(0, 2, 1, 3, 4).reshape(h, w, K * K, 4)
    a = b[..., 3] / 255.0
    asum = a.sum(-1)
    rgb = (b[..., :3] * a[..., None]).sum(-2) / np.maximum(asum, 1e-6)[..., None]
    am = asum / (K * K)
    iy, ix = np.mgrid[0:h, 0:w]
    top = max(am.max(), 1e-6)                                   # bands relative to the glow's own peak
    lv = np.clip(np.ceil(am / top * 5 - 0.35), 0, 5) / 5.0 * top   # 5 stepped bands, no noise dither
    out = np.zeros((h, w, 4), np.uint8)
    out[..., :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[..., 3] = (lv * 255).astype(np.uint8)
    return out


def is_soft(img):
    a = img[..., 3]
    n = (a > 0).sum()
    return n > 0 and ((a > 0) & (a < 230)).sum() / n > 0.25


# ---------------------------------------------------------------- outline
def restyle_outline(g, force=False):
    """selective outline on a 1x grid image (in place)."""
    a = g[..., 3] >= 128
    if not a.any(): return g
    pad = np.pad(a, 1)
    up, dn, lf, rt = pad[:-2, 1:-1], pad[2:, 1:-1], pad[1:-1, :-2], pad[1:-1, 2:]
    ring = a & ~(up & dn & lf & rt)
    L = lum(g[..., :3])
    H, W = a.shape
    for y, x in zip(*np.nonzero(ring)):
        # the inward neighbour (most opaque side) gives the body colour
        best = None
        for dy, dx in ((1, 0), (0, 1), (-1, 0), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            yy, xx = y + dy, x + dx
            if 0 <= yy < H and 0 <= xx < W and a[yy, xx] and not ring[yy, xx]:
                best = (yy, xx); break
        if best is None:
            continue
        dark_rim = force is not False and force is not True and force[y, x]
        if not dark_rim and not (L[y, x] < 70 or L[y, x] < 0.55 * L[best]):
            continue                                          # not an outline pixel: leave it
        empty_up = not (y > 0 and a[y - 1, x]); empty_lf = not (x > 0 and a[y, x - 1])
        empty_dn = not (y < H - 1 and a[y + 1, x]); empty_rt = not (x < W - 1 and a[y, x + 1])
        lit_side = (empty_up or empty_lf) and not (empty_dn or empty_rt)
        g[y, x, :3] = shadow_of(g[best][:3]) if (lit_side and L[best] < 175) else INK
    return g


# ---------------------------------------------------------------- eyes
def components(mask):
    H, W = mask.shape
    seen = np.zeros_like(mask)
    out = []
    for y0, x0 in zip(*np.nonzero(mask)):
        if seen[y0, x0]: continue
        st = [(y0, x0)]; seen[y0, x0] = True; pts = []
        while st:
            y, x = st.pop(); pts.append((y, x))
            for yy, xx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                if 0 <= yy < H and 0 <= xx < W and mask[yy, xx] and not seen[yy, xx]:
                    seen[yy, xx] = True; st.append((yy, xx))
        out.append(np.array(pts))
    return out


def find_eyes(img, max_eyes=2):
    """pupils in the 4x art: round dark blobs inside the body with a white catch-light or a white
    surround. -> [(cx, cy, r_pupil, r_white or 0)] in 4x pixels."""
    rgb, a = img[..., :3].astype(float), img[..., 3] >= 128
    L = lum(rgb)
    mx, mn = rgb.max(-1), rgb.min(-1)
    white = a & (L > 205) & (mx - mn < 60)
    dark = a & (L < 70)
    # inside the body: at least 3 px from transparency
    inner = a.copy()
    for _ in range(3):
        p = np.pad(inner, 1)
        inner = inner & p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:]
    eyes = []
    for pts in components(dark & inner) if (dark & inner).sum() < 40000 else []:
        n = len(pts)
        if not (10 <= n <= 900): continue
        (y0, x0), (y1, x1) = pts.min(0), pts.max(0)
        h, w = y1 - y0 + 1, x1 - x0 + 1
        if max(h, w) > 2.3 * min(h, w) or n < 0.45 * h * w: continue
        cy, cx = pts.mean(0) + 0.5
        r = np.sqrt(n / np.pi)
        # white around / on it
        yy, xx = np.mgrid[0:img.shape[0], 0:img.shape[1]]
        d = np.hypot(xx + 0.5 - cx, yy + 0.5 - cy)
        near = d <= r * 2.6 + 2
        wn = (white & near).sum()
        if wn < 2: continue                                      # no catch-light / white: a spot, not an eye
        ring = white & near & (d > r)
        rw = 0.0
        if ring.sum() > 1.2 * n:                                 # a real white surround (sclera)
            rw = np.sqrt((ring.sum() + n) / np.pi)
        # score: a white surround beats a lone catch-light; bigger beats smaller; roundness
        score = (2.0 if rw > 0 else 1.0) * r * (n / (h * w))
        eyes.append((score, (cx, cy, r, rw)))
    eyes.sort(key=lambda e: -e[0])
    if not eyes: return []
    keep = [eyes[0]]
    for sc, e in eyes[1:max_eyes]:
        if sc > 0.6 * eyes[0][0] and abs(e[2] - eyes[0][1][2]) < 0.35 * eyes[0][1][2]:
            keep.append((sc, e))
    return [e for _, e in keep]


def paint_eyes(g, eyes):
    """THE eye at 1x: INK pupil (>= 1 px), white surround if the art had one, 1 catch-light."""
    H, W = g.shape[:2]
    iy, ix = np.mgrid[0:H, 0:W]
    for cx, cy, r, rw in eyes:
        cx, cy, r, rw = cx / K, cy / K, r / K, rw / K
        d = np.hypot(ix + 0.5 - cx, iy + 0.5 - cy)
        body = g[..., 3] > 0
        if rw > 0:
            wm = (d <= max(rw, r + 0.9)) & body
            g[wm, :3] = pp.WHITE
        pr = max(r, 0.75)
        pm = (d <= pr) & body
        if not pm.any():
            pm = (ix == int(cx)) & (iy == int(cy)) & body
        g[pm, :3] = pp.INK
        if pm.sum() >= 3:
            dd = np.where(pm, np.hypot(ix + 0.5 - (cx - pr * 0.5), iy + 0.5 - (cy - pr * 0.5)), np.inf)
            g[np.unravel_index(dd.argmin(), dd.shape)][:3] = pp.WHITE
    return g


# ---------------------------------------------------------------- one file
HD = set()
try:
    HD = {i["path"] for i in json.load(open(os.path.join(ROOT, "ArtSource", "hd_manifest.json")))["items"] if i.get("scale", 4) == 4}
except Exception:
    pass
NATIVE = set()
try:
    NATIVE = {i["path"] for i in json.load(open(os.path.join(ROOT, "ArtSource", "hd_manifest.json")))["items"] if i.get("mode") == "native"}
except Exception:
    pass


def archive_for(rel, img):
    if rel in NATIVE: return None                             # redrawn since: keep the new design
    p = os.path.join(ARCH, rel)
    if not os.path.exists(p): return None
    A = np.array(Image.open(p).convert("RGBA"))
    H, W = img.shape[:2]
    if A.shape[0] * K != H or A.shape[1] * K != W: return None
    d = img[..., 3].reshape(A.shape[0], K, A.shape[1], K).mean((1, 3)) > 127
    if (d == (A[..., 3] > 127)).mean() < 0.93: return None
    return A


def tiny(img):
    a = img[..., 3] > 0
    if not a.any(): return True
    ys, xs = np.nonzero(a)
    return max(ys.max() - ys.min(), xs.max() - xs.min()) + 1 < 48


def convert(img, rel="", tone_map=False):
    H, W = img.shape[:2]
    if tiny(img):
        return img
    soft = is_soft(img)
    from_arch = False
    if soft:
        g = reduce_soft(img)
    else:
        g = archive_for(rel, img) if rel else None
        from_arch = g is not None
        g = g.copy() if from_arch else reduce_avg(img)
        g[..., 3] = np.where(g[..., 3] >= 128, 255, 0)
    if not tone_map:
        m = g[..., 3] > 0
        g[m, :3] = brighten_rgb(g[m, :3])
        if not soft:
            card = (g[..., 3] > 0).mean() > 0.85                  # full-rectangle cards / backdrops
            restyle_outline(g, force=(LAST_DARK if not (from_arch or card) else False))
            if not (from_arch or card):
                paint_eyes(g, find_eyes(img, 1 if '/Art/Fish/' in rel else 2))
    up = np.repeat(np.repeat(g, K, 0), K, 1)[:H, :W]
    out = up.copy()
    out[out[..., 3] == 0, :3] = 0
    return out


def targets(paths):
    for p in paths:
        if os.path.isdir(p):
            for d, _, fs in os.walk(p):
                for f in sorted(fs):
                    if f.lower().endswith(".png"):
                        yield os.path.join(d, f)
        elif p.lower().endswith(".png"):
            yield p


def rel_of(p):
    return os.path.relpath(os.path.abspath(p), ROOT).replace("\\", "/")


def _one(p):
    try:
        img = np.array(Image.open(p).convert("RGBA"))
        out = convert(img, rel_of(p))
        if not np.array_equal(out, img):
            Image.fromarray(out).save(p); return 1
        return 0
    except Exception as e:
        return "ERR %s %s" % (p, e)


def run_all(paths, exclude=()):
    from concurrent.futures import ProcessPoolExecutor
    fs = [p.replace(os.sep, "/") for p in targets(paths)]
    fs = [p for p in fs if not any(s in p for s in SKIP_PARTS + tuple(exclude))]
    fs = [p for p in fs if rel_of(p) in HD]                   # only art on the 4x grid (128 PPU, in the HD manifest)
    with ProcessPoolExecutor(8) as ex:
        r = list(ex.map(_one, fs, chunksize=8))
    print(len(fs), "files, changed", sum(1 for x in r if x == 1))
    for x in r:
        if isinstance(x, str): print(x)


def main(argv):
    if argv and argv[0] == "--all":
        ex = [a[len("--exclude="):] for a in argv[1:] if a.startswith("--exclude=")]
        return run_all([a for a in argv[1:] if not a.startswith("--")], ex)
    preview = None
    if argv and argv[0] == "--preview":
        preview, argv = argv[1], argv[2:]
    files = [p for p in targets(argv) if not any(s in rel_of(p) for s in SKIP_PARTS)]
    pairs = []
    n = 0
    for p in files:
        rel = rel_of(p)
        img = np.array(Image.open(p).convert("RGBA"))
        out = convert(img, rel)
        if preview:
            pairs.append((img, out))
        else:
            Image.fromarray(out).save(p); n += 1
    if preview:
        sheet(pairs, preview)
    else:
        print("pixelized", n)


def sheet(pairs, path, bg=(24, 70, 80, 255)):
    pad = 16
    W = sum(max(a.shape[1], 1) for a, _ in pairs) + pad * (len(pairs) + 1)
    H = max(a.shape[0] for a, _ in pairs) * 2 + pad * 3
    s = Image.new("RGBA", (W, H), bg)
    x = pad
    top = max(a.shape[0] for a, _ in pairs)
    for a, b in pairs:
        s.alpha_composite(Image.fromarray(a), (x, pad))
        s.alpha_composite(Image.fromarray(b), (x, pad * 2 + top))
        x += a.shape[1] + pad
    s.save(path)


if __name__ == "__main__":
    main(sys.argv[1:])
