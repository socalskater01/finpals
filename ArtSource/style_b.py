"""Style B: smooth rounded shading on a 2x pixel grid (approved 2026-12-10).

Input sprites are 1x-grid art saved at 128 PPU (every 4x4 block one colour). Output keeps the same
canvas, alpha, pivot and import settings, but is painted on a 2x grid (2x2 blocks):
  * colour areas (body, fins, stripes) found by hue, made solid;
  * each area re-shaded in 5 steps (cool shadow -> warm light) by a rounded-body light from above
    mixed with the art's own light;
  * ink outline/lines, eyes, sparkles, spots and other small details are kept exactly as drawn.
Always reads the ORIGINAL from mockups/backup_pre_styleB/src (never re-converts converted art).
Usage: python ArtSource/style_b.py <asset folder or file> [...]   (paths under Assets/)
"""
import sys, os, re, glob, numpy as np, cv2
from PIL import Image

SRC_ROOT = "mockups/backup_pre_styleB/src"
KEEP_LINES = False
BOLD_OUTLINE = False
K4 = np.array([[0, 1, 0], [1, 1, 1], [0, 1, 0]], np.uint8)
N4 = ((0, 1), (0, -1), (1, 0), (-1, 0))
lum = lambda c: c[..., 0] * .3 + c[..., 1] * .55 + c[..., 2] * .15
cv2.setRNGSeed(7)

def on_1x_grid(im):
    H, W = im.shape[:2]
    if H < 32 or W < 32: return False
    H, W = H // 4 * 4, W // 4 * 4
    b = im[:H, :W].astype(int).reshape(H // 4, 4, W // 4, 4, 4)
    return (np.abs(b - b[:, :1, :, :1]).sum(-1) > 0).mean() < .002

def features(img):
    lab = cv2.cvtColor((np.clip(img, 0, 255) / 255).astype(np.float32), cv2.COLOR_RGB2Lab)
    return np.dstack([lab[..., 0] * .12, lab[..., 1], lab[..., 2]])

def details(a1):
    """1x-level mask of pixels to keep as drawn: ink, small spots/sparkles, eyes."""
    rgb = a1[..., :3].astype(float); sil = a1[..., 3] > 0
    if not sil.any(): return sil
    L = lum(rgb); Lmin = L[sil].min()
    ink = sil & (L < Lmin + 14)
    med = cv2.medianBlur(np.clip(rgb, 0, 255).astype(np.uint8), 3).astype(float)
    odd = sil & (np.abs(rgb - med).sum(-1) > 70)
    n, lab, st, _ = cv2.connectedComponentsWithStats(odd.astype(np.uint8), connectivity=8)
    small = np.zeros_like(sil)
    for j in range(1, n):
        if st[j, 4] <= 4: small |= lab == j
    # eyes: small dark islands inside the body + their ring
    inner = cv2.erode(sil.astype(np.uint8), K4).astype(bool)
    n2, l2, s2, _ = cv2.connectedComponentsWithStats((ink & inner).astype(np.uint8))
    eye = np.zeros_like(sil)
    for j in range(1, n2):
        if s2[j, 4] <= 6: eye |= l2 == j
    eye = cv2.dilate(eye.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool) & sil
    if KEEP_LINES:   # props/critters: keep every drawn inner line (local dark or light strokes)
        Lb = cv2.GaussianBlur(L.astype(np.float32), (0, 0), 1.2)
        small |= sil & (np.abs(L - Lb) > 14)
    return ink | small | eye

MODE = "grid"
def mode2(im):
    """most common colour of each 2x2 block (transparent if fewer than 2 opaque px)"""
    H, W = im.shape[0] // 2 * 2, im.shape[1] // 2 * 2
    b = im[:H, :W].reshape(H // 2, 2, W // 2, 2, 4).transpose(0, 2, 1, 3, 4).reshape(H // 2, W // 2, 4, 4).astype(int)
    op = b[..., 3] > 0
    cnt = np.zeros(op.shape, int)
    for i in range(4):
        cnt[..., i] = ((np.abs(b - b[..., i:i + 1, :]).sum(-1) < 24) & op).sum(-1) * op[..., i]
    out = np.take_along_axis(b, cnt.argmax(-1)[..., None, None], 2)[..., 0, :]
    out[..., 3] = np.where(op.sum(-1) >= 2, 255, 0)
    return out.astype(np.uint8)

def prep(im):
    if MODE == "grid":
        a2 = im[::2, ::2].copy()
        keep = np.repeat(np.repeat(details(im[::4, ::4]), 2, 0), 2, 1)[:a2.shape[0], :a2.shape[1]]
        return a2, keep, 2
    if MODE == "hd":
        a2 = mode2(im); return a2, details(a2), 2
    return im.copy(), details(im), 1

def fit(im):
    a2, keep, _ = prep(im); sil = a2[..., 3] > 0
    body = sil & ~keep
    f = features(a2[..., :3].astype(float))[body].astype(np.float32)
    if len(f) < 40: return None
    best = None
    for K in range(1, 7):
        if K > len(f) // 40: break
        if K == 1: lb = np.zeros(len(f), np.int32); cen = f.mean(0, keepdims=True); err = ((f - cen) ** 2).sum()
        else: err, lb, cen = cv2.kmeans(f, K, None, (3, 40, .1), 5, cv2.KMEANS_PP_CENTERS)
        if best is None or err < best[0] * .55: best = (err, cen)
    return best[1]

def convert(im, cen):
    out_full = im.copy()
    a2, keep, sc = prep(im); h, w = a2.shape[:2]
    sil = a2[..., 3] > 0
    if cen is None or sil.sum() < 40: return out_full
    body = sil & ~keep
    img = a2[..., :3].astype(float)
    f = features(img)
    d = ((f[..., None, :] - cen[None, None]) ** 2).sum(-1)
    reg = np.where(body, d.argmin(-1), -1)
    for _ in range(4):
        new = reg.copy()
        for y, x in zip(*np.nonzero(body)):
            win = reg[max(0, y - 1):y + 2, max(0, x - 1):x + 2].ravel(); win = win[win >= 0]
            v, c = np.unique(win, return_counts=True)
            if c.max() >= 5: new[y, x] = v[c.argmax()]
        reg = new
    L = lum(img)
    ws = cv2.GaussianBlur(body.astype(np.float32), (0, 0), 2.2)
    Ls = cv2.GaussianBlur((L * body).astype(np.float32), (0, 0), 2.2) / np.maximum(ws, 1e-3)
    rows = np.where(sil.any(1))[0]; top, bot = rows[0], rows[-1]
    yrel = 1 - (np.arange(h)[:, None] - top) / max(1, bot - top) * np.ones((1, w))
    dist = cv2.distanceTransform(sil.astype(np.uint8), cv2.DIST_L2, 3)
    warm, cool = np.array([255, 244, 214.]), np.array([40, 30, 90.])
    out = img.copy()
    for r in np.unique(reg[body]):
        rm = body & (reg == r)
        if rm.sum() < 3: continue
        base = np.median(img[rm], 0)
        lo, hi = np.percentile(Ls[rm], [5, 95]) if rm.sum() > 10 else (0, 255)
        v = np.clip((Ls - lo) / max(hi - lo, 1), 0, 1)
        rnd = np.clip(dist / max(3, np.percentile(dist[rm], 90)), 0, 1)
        v = .25 * v + .5 * yrel + .25 * rnd
        ramp = [base * .58 + cool * .14, base * .80 + cool * .06, base, base * .78 + warm * .26, base * .55 + warm * .48]
        k = np.clip(np.round(v * 4.0), 0, 4).astype(int)
        for i in range(5): out[rm & (k == i)] = np.clip(ramp[i], 0, 255)
    new = out.copy()
    for y, x in zip(*np.nonzero(body)):
        ns = [tuple(out[y + dy, x + dx]) for dy, dx in N4 if 0 <= y + dy < h and 0 <= x + dx < w and body[y + dy, x + dx]]
        if len(ns) == 4 and tuple(out[y, x]) not in ns:
            vals = {}
            for n_ in ns: vals[n_] = vals.get(n_, 0) + 1
            b_ = max(vals, key=vals.get)
            if vals[b_] >= 3: new[y, x] = b_
    out = new
    alpha = a2[..., 3].copy()
    if BOLD_OUTLINE:   # seahorses: solid near-black outline, 2 pixels thick (edge + one outside)
        ink = np.array([16, 10, 28.])
        edge = sil & ~cv2.erode(sil.astype(np.uint8), K4).astype(bool)
        ring = cv2.dilate(sil.astype(np.uint8), K4).astype(bool) & ~sil
        out[edge | ring] = ink; alpha[ring] = 255
    o8 = np.dstack([np.clip(out, 0, 255), alpha]).astype(np.uint8)
    if sc == 2: o8 = np.repeat(np.repeat(o8, 2, 0), 2, 1)
    H, W = min(o8.shape[0], im.shape[0]), min(o8.shape[1], im.shape[1])
    if MODE == "grid" and not BOLD_OUTLINE:
        out_full[:H, :W, :3] = np.where((im[:H, :W, 3] > 0)[..., None], o8[:H, :W, :3], im[:H, :W, :3])
    else:
        out_full[:H, :W] = o8[:H, :W]
    return out_full

SKIP_NAME = re.compile(r"(shop|icon|glow|aura|ink|bubble|shadow|sparkle|portrait|halo|ripple|beam|light|_fx|fx_)", re.I)
def group_key(path):
    if "/Art/Fish/" in path: return path.split("/Art/Fish/")[1].split("/")[0]
    stem = re.sub(r"(_?(f|frame|d|tilt|rot|r|s|stage)?\d+)+", "", os.path.splitext(os.path.basename(path))[0], flags=re.I)
    return os.path.dirname(path) + "/" + stem

def main(targets):
    files = []
    for t in targets:
        files += sorted(glob.glob(t + "/**/*.png", recursive=True)) if os.path.isdir(t) else [t]
    files = [f.replace("\\", "/") for f in files]
    groups, skipped, done = {}, [], []
    for f in files:
        if SKIP_NAME.search(os.path.basename(f)): skipped.append((f, "name")); continue
        src = os.path.join(SRC_ROOT, f)
        if not os.path.exists(src): skipped.append((f, "no backup")); continue
        im = np.array(Image.open(src).convert("RGBA"))
        ppu = 128.0
        try: ppu = float(re.search(r"spritePixelsToUnits: ([\d.]+)", open(f + ".meta").read()).group(1))
        except Exception: pass
        if on_1x_grid(im) and ppu == 128: mode = "grid"
        elif ppu == 128: mode = "hd"
        elif ppu <= 64: mode = "native"
        else: skipped.append((f, "odd ppu %g (unused source art)" % ppu)); continue
        if max(im.shape[:2]) < (24 if mode == "hd" else 16): skipped.append((f, "tiny particle")); continue
        groups.setdefault((mode, group_key(f)), []).append((f, im))
    for g, items in groups.items():
        global KEEP_LINES, MODE, BOLD_OUTLINE
        MODE, g = g
        KEEP_LINES = "/Art/Fish/" not in items[0][0]
        BOLD_OUTLINE = any("/Art/Fish/%s/" % n in items[0][0] for n in ("Seahorse", "Pygmy", "Seadragon"))
        cen = None
        for f, im in items:                       # fit on the first frame that has enough body
            cen = fit(im)
            if cen is not None: break
        for f, im in items:
            out = convert(im, cen)
            Image.fromarray(out).save(f)
            done.append(f)
    print(f"converted {len(done)}  skipped {len(skipped)}")
    with open("mockups/backup_pre_styleB/style_b_log.txt", "a") as lg:
        for f in done: lg.write("OK " + f + "\n")
        for f, why in skipped: lg.write("SKIP " + why + " " + f + "\n")
    return done

if __name__ == "__main__":
    main(sys.argv[1:])
