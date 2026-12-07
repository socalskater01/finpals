"""HD ART KIT: turns FINPALS 1x pixel art (32 PPU) into 4x detail art (128 PPU) with clean lines.

Used by hd_pipeline.py for every sprite that doesn't have its own native-resolution painter
(fish are painted natively by fish_kit at DETAIL=4). Steps, all at the new resolution:
  1. EPX/Scale2x twice  - pixel-art aware 4x: diagonals become smooth steps, not 4x4 blocks
  2. silhouette         - the shape is re-cut from a smoothed copy of the 1x mask (round curves),
                          keeping every 1px detail of the original (antennae, spines, sparkles)
  3. shading            - each colour RAMP (a run of related shades that touch) is turned into a
                          smooth tone field and re-quantised to the SAME palette with a fine
                          ordered dither: soft, detailed gradients but still pixel art
  4. clean lines        - the old fat outline is rebuilt as a thin even line (LINE px) and inner
                          detail lines are thinned to match
Palette in = palette out, so every key colour (glint keys, pupils, the UI palette) survives.
"""
import numpy as np
from PIL import Image

S = 4                  # detail scale: 32 PPU -> 128 PPU
LINE = 2               # outline thickness at the new resolution (old outline was 4)
BAYER4 = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) + 0.5) / 16.0


# ------------------------------------------------------------------ small numpy helpers
def _shift(a, dy, dx, fill=None):
    """a shifted by (dy, dx) with edge replication (or a fill value)."""
    h, w = a.shape[:2]
    out = np.empty_like(a)
    ys = np.clip(np.arange(h) - dy, 0, h - 1)
    xs = np.clip(np.arange(w) - dx, 0, w - 1)
    out[...] = a[ys][:, xs]
    if fill is not None:
        if dy > 0: out[:dy] = fill
        if dy < 0: out[dy:] = fill
        if dx > 0: out[:, :dx] = fill
        if dx < 0: out[:, dx:] = fill
    return out


def blur(a, sigma):
    """Separable gaussian (float), edges replicated."""
    r = max(1, int(sigma * 2.5 + 0.5))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2); k /= k.sum()
    out = np.zeros_like(a, dtype=float)
    for i, w in enumerate(k): out += w * _shift(a.astype(float), 0, i - r)
    res = np.zeros_like(out)
    for i, w in enumerate(k): res += w * _shift(out, i - r, 0)
    return res


def dilate(m, n=1):
    for _ in range(n):
        m = m | _shift(m, 1, 0, False) | _shift(m, -1, 0, False) | _shift(m, 0, 1, False) | _shift(m, 0, -1, False)
    return m


def erode(m, n=1):
    return ~dilate(~m, n)


def edge_band(mask, width):
    """Opaque pixels within `width` (4-connected steps) of a transparent pixel or the border."""
    pad = np.pad(mask, 1, constant_values=False)
    inner = erode(pad, width)[1:-1, 1:-1]
    return mask & ~inner


def flood_fill_colours(rgba, valid, iters=12):
    """Give every invalid pixel the colour of its nearest valid neighbour (grows outward)."""
    rgba = rgba.copy(); valid = valid.copy()
    for _ in range(iters):
        if valid.all(): break
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            src = _shift(rgba, dy, dx); sv = _shift(valid, dy, dx, False)
            take = ~valid & sv
            rgba[take] = src[take]; valid |= take
    return rgba, valid


def luma(rgb):
    return rgb[..., 0] * 0.299 + rgb[..., 1] * 0.587 + rgb[..., 2] * 0.114


# ------------------------------------------------------------------ 1. EPX / Scale2x
def scale2x(a):
    """Scale2x (EPX) on an RGBA uint8 image; transparent pixels compare equal."""
    key = a.astype(np.int64)
    key = (key[..., 0] << 24) | (key[..., 1] << 16) | (key[..., 2] << 8) | key[..., 3]
    key[a[..., 3] == 0] = -1
    A, B, C, D = _shift(key, 1, 0), _shift(key, 0, -1), _shift(key, 0, 1), _shift(key, -1, 0)   # up, right, left, down
    Ai, Bi, Ci, Di = _shift(a, 1, 0), _shift(a, 0, -1), _shift(a, 0, 1), _shift(a, -1, 0)
    h, w = key.shape
    out = np.zeros((h * 2, w * 2, 4), np.uint8)
    o1 = np.where(((C == A) & (C != D) & (A != B))[..., None], Ai, a)
    o2 = np.where(((A == B) & (A != C) & (B != D))[..., None], Bi, a)
    o3 = np.where(((D == C) & (D != B) & (C != A))[..., None], Ci, a)
    o4 = np.where(((B == D) & (B != A) & (D != C))[..., None], Di, a)
    out[0::2, 0::2] = o1; out[0::2, 1::2] = o2; out[1::2, 0::2] = o3; out[1::2, 1::2] = o4
    return out


def scale4x(a):
    return scale2x(scale2x(a))


def _hue_chroma(c):
    r, g, b = [float(v) / 255 for v in c]
    mx, mn = max(r, g, b), min(r, g, b); ch = mx - mn
    if ch < 1e-6: return 0.0, 0.0
    if mx == r: h = ((g - b) / ch) % 6
    elif mx == g: h = (b - r) / ch + 2
    else: h = (r - g) / ch + 4
    return h * 60.0, ch


def _same_hue(c1, c2):
    h1, s1 = _hue_chroma(c1); h2, s2 = _hue_chroma(c2)
    if s1 < 0.12 and s2 < 0.12: return True            # two greys
    if (s1 < 0.12) != (s2 < 0.12): return False          # grey vs colour (stone vs moss)
    d = abs(h1 - h2); d = min(d, 360 - d)
    return d <= 32


def thickness(src):
    """1x: how many of the 8 neighbours share each pixel's colour (thin lines/dots score low)."""
    k = (src[..., 0].astype(np.int64) << 24) | (src[..., 1].astype(np.int64) << 16) | (src[..., 2].astype(np.int64) << 8) | src[..., 3]
    n = np.zeros(k.shape, int)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dy or dx: n += (_shift(k, dy, dx, -1) == k)
    return n


# ------------------------------------------------------------------ palette analysis (1x)
def palette_info(src):
    """Colours of the 1x image, which are OUTLINE colours, and RAMP groups (related shades that touch)."""
    a = src[..., 3] > 0
    rgb = src[..., :3].astype(int)
    keys = (rgb[..., 0] << 16) | (rgb[..., 1] << 8) | rgb[..., 2]
    keys = np.where(a, keys, -1)
    cols, counts = np.unique(keys[a], return_counts=True)
    idx = {int(c): i for i, c in enumerate(cols)}
    n = len(cols)
    crgb = np.array([[(c >> 16) & 255, (c >> 8) & 255, c & 255] for c in cols]).reshape(-1, 3)
    cl = luma(crgb.astype(float)) if n else np.zeros(0)

    # outline colours: dark colours sitting on the silhouette edge
    pad = np.pad(a, 1, constant_values=False)
    edge = a & ~(pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:])
    outline = set()
    if edge.any():
        ek, ec = np.unique(keys[edge], return_counts=True)
        mean_l = float(np.mean(cl)) if n else 128
        for k, c in zip(ek, ec):
            l = cl[idx[int(k)]]
            if l < min(110, mean_l * 0.62) and c >= max(2, 0.06 * edge.sum()):
                outline.add(int(k))

    # ramps: union colours that touch and are close in colour (not outlines, not near-black)
    parent = list(range(n))
    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]; i = parent[i]
        return i
    pairs = set()
    for dy, dx in ((0, 1), (1, 0)):
        k1 = keys[:keys.shape[0] - dy, :keys.shape[1] - dx]; k2 = keys[dy:, dx:]
        m = (k1 >= 0) & (k2 >= 0) & (k1 != k2)
        for p in set(zip(k1[m].tolist(), k2[m].tolist())): pairs.add(p)
    for k1, k2 in pairs:
        if k1 in outline or k2 in outline: continue
        i, j = idx[k1], idx[k2]
        d = np.abs(crgb[i] - crgb[j]).sum()
        if d <= 120 and min(cl[i], cl[j]) > 28 and _same_hue(crgb[i], crgb[j]):
            parent[find(i)] = find(j)
    groups = {}
    for i in range(n): groups.setdefault(find(i), []).append(i)
    ramp_of = np.full(n, -1); pos_of = np.zeros(n)
    ramps = []
    for g in groups.values():
        if len(g) < 2: continue
        g = sorted(g, key=lambda i: cl[i])
        r = len(ramps); ramps.append([crgb[i] for i in g])
        for p, i in enumerate(g): ramp_of[i] = r; pos_of[i] = p
    return dict(keys=cols, idx=idx, rgb=crgb, outline=outline, ramp_of=ramp_of, pos_of=pos_of, ramps=ramps)


# ------------------------------------------------------------------ the HD pass
def hd(src, smooth_shading=True, line=None, sil_sigma=1.7, tone_sigma=2.0, keep_alpha=True):
    """1x RGBA uint8 array -> 4x RGBA uint8 array."""
    src = src.copy()
    src[src[..., 3] == 0] = 0
    if line is None:                      # small icons keep a bolder line so they still read in UI
        line = 3 if max(src.shape[:2]) <= 20 else LINE
    info = palette_info(src)
    h, w = src.shape[:2]
    big = scale4x(src)
    H, W = big.shape[:2]
    # busy textures (bricks, checkers, gravel): EPX turns them into wavy blobs, so those areas
    # keep crisp 4x blocks; EPX still rounds every outline, curve and line around them
    syi0 = np.repeat(np.arange(h), S); sxi0 = np.repeat(np.arange(w), S)
    thin1 = (thickness(src) <= 2) & (src[..., 3] > 0)
    busy = blur(thin1.astype(float), 1.0) > 0.55
    a1 = src[..., 3] > 0; pad1 = np.pad(a1, 1, constant_values=False)
    edge1 = a1 & ~(pad1[:-2, 1:-1] & pad1[2:, 1:-1] & pad1[1:-1, :-2] & pad1[1:-1, 2:])
    busy &= ~edge1
    near = src[syi0][:, sxi0]
    big = np.where(busy[syi0][:, sxi0][..., None], near, big)

    # --- 2. silhouette: smooth curves, but never lose a 1x detail
    m1 = (src[..., 3] > 0).astype(float)
    up = np.repeat(np.repeat(m1, S, 0), S, 1)
    smooth = blur(up, sil_sigma) > 0.5
    epx_mask = big[..., 3] > 0
    mask = smooth | erode(epx_mask, 1)
    # thin 1x features survive: anything that was a solid 1x pixel keeps its centre 2x2
    centre = np.zeros((H, W), bool); centre[1::S, 1::S] = True; centre = dilate(centre, 1) & (up > 0)
    mask |= centre & epx_mask
    rgba, _ = flood_fill_colours(big, epx_mask)
    rgba[~mask] = 0

    # 1x source pixel per hi-res pixel
    syi = np.repeat(np.arange(h), S); sxi = np.repeat(np.arange(w), S)
    src_up = src[syi][:, sxi]
    rgb = rgba[..., :3].astype(int)
    keys = (rgb[..., 0] << 16) | (rgb[..., 1] << 8) | rgb[..., 2]
    pidx = np.full((H, W), -1)
    lut = info["idx"]
    flat = keys.ravel(); pf = pidx.ravel(); mf = mask.ravel()
    for k, i in lut.items(): pf[(flat == k) & mf] = i
    pidx = pf.reshape(H, W)

    # --- 4a. outline rebuild: thin, even line on the silhouette
    is_out = np.isin(keys, list(info["outline"])) & mask if info["outline"] else np.zeros((H, W), bool)
    band = edge_band(mask, line)
    # 1x edge pixels that were outline: at 4x they're a 4px slab; only the outer `line` px stay outline
    src_edge = np.zeros((h, w), bool)
    a1 = src[..., 3] > 0; pad = np.pad(a1, 1, constant_values=False)
    src_edge = a1 & ~(pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:])
    src_edge_up = src_edge[syi][:, sxi]
    slab = is_out & ~band & dilate(src_edge_up, 1)            # fat old outline -> becomes interior
    # 4b. inner detail lines (outline colour inside the shape): thin 4px -> 2px
    inner_line = is_out & ~band & ~slab
    keep_line = erode(inner_line, 1) if line < 4 else inner_line
    valid = mask & (~is_out | keep_line)
    rgba, _ = flood_fill_colours(rgba, valid)
    # outline colour per band pixel: the nearest original outline colour (fallback: darkest)
    if info["outline"]:
        oc = max(info["outline"], key=lambda k: (src_up[..., :3].astype(int).reshape(-1, 3) == [(k >> 16) & 255, (k >> 8) & 255, k & 255]).all(1).sum())
        ocol = np.array([(oc >> 16) & 255, (oc >> 8) & 255, oc & 255])
        src_was_out = np.zeros((H, W), bool)
        sk = (src_up[..., 0].astype(int) << 16) | (src_up[..., 1].astype(int) << 8) | src_up[..., 2]
        src_was_out = np.isin(sk, list(info["outline"])) & (src_up[..., 3] > 0)
        # where the source had an outline, use that exact colour; elsewhere the dominant outline colour
        rgba[band & src_was_out, :3] = src_up[band & src_was_out, :3]
        rest = band & ~src_was_out
        rgba[rest, :3] = ocol
        rgba[band, 3] = np.maximum(rgba[band, 3], 1)
        alpha_src = np.where(src_was_out, src_up[..., 3], 255)
        rgba[band, 3] = alpha_src[band]
    rgba[~mask] = 0

    # --- 3. shading: smooth each ramp's tone field, re-quantise with ordered dither
    if smooth_shading and info["ramps"]:
        rgb = rgba[..., :3].astype(int)
        keys = (rgb[..., 0] << 16) | (rgb[..., 1] << 8) | rgb[..., 2]
        band_now = edge_band(mask, line)
        # thin 1x features (lines, dots, 1px highlights) are drawn on purpose: they stay crisp and
        # don't take part in the smoothing
        thick = (thickness(src) >= 5)[syi][:, sxi]
        ramp_px = np.full((H, W), -1); pos_px = np.zeros((H, W))
        for k, i in lut.items():
            r = info["ramp_of"][i]
            if r < 0: continue
            sel = (keys == k) & mask & ~band_now & thick
            ramp_px[sel] = r; pos_px[sel] = info["pos_of"][i]
        bay = np.tile(BAYER4, (H // 4 + 1, W // 4 + 1))[:H, :W]
        for r, ramp in enumerate(info["ramps"]):
            m = ramp_px == r
            if m.sum() < 8: continue
            num = blur(pos_px * m, tone_sigma); den = blur(m.astype(float), tone_sigma)
            t = np.where(den > 1e-3, num / np.maximum(den, 1e-3), pos_px)
            # keep crisp features: a pixel far from its smoothed value (a tiny highlight) stays put
            lo = np.floor(t); fr = t - lo
            q = np.clip(lo + (fr > bay), 0, len(ramp) - 1).astype(int)
            q = np.where(np.abs(q - pos_px) > 1.01, pos_px.astype(int), q)
            ramp_arr = np.array(ramp)
            rgba[m, :3] = ramp_arr[q[m]]
    if not keep_alpha:
        rgba[mask, 3] = 255
    return rgba


def hd_file(src_path, dst_path, **kw):
    img = np.array(Image.open(src_path).convert("RGBA"))
    Image.fromarray(hd(img, **kw)).save(dst_path)


if __name__ == "__main__":
    import sys
    hd_file(sys.argv[1], sys.argv[2])
