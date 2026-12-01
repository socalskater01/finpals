# PS2-style low-poly cyberpunk tower generator.
# Run: blender -b -P cyber_tower.py
# Builds mesh + 512px atlas (albedo + emission), exports FBX/GLB/.blend, renders previews.
import bpy, bmesh, math, os, random
import numpy as np

OUT = os.path.dirname(os.path.abspath(__file__))
ATLAS = 512
PX_M = 9  # facade texels per meter
rng = np.random.default_rng(7)
random.seed(7)

# ---------------------------------------------------------------- texture atlas
alb = np.zeros((ATLAS, ATLAS, 4), np.float32); alb[..., 3] = 1
emi = np.zeros((ATLAS, ATLAS, 4), np.float32); emi[..., 3] = 1
REG = {}  # name -> (x, y, w, h)  bottom-left origin, pixels

def c(r, g, b): return np.array([r, g, b], np.float32) / 255.0

def region(name, x, y, w, h):
    REG[name] = (x, y, w, h)
    return alb[y:y + h, x:x + w], emi[y:y + h, x:x + w]

def noise(a, amt):
    a[..., :3] += rng.uniform(-amt, amt, a.shape[:2] + (1,)).astype(np.float32)

def fill(a, col, n=0.0):
    a[..., :3] = col
    if n: noise(a, n)

def rect(a, x0, y0, x1, y1, col):
    a[y0:y1, x0:x1, :3] = col

def grime(a, strength=0.05, streaks=10):
    h, w = a.shape[:2]
    # darker toward bottom
    grad = np.linspace(strength * 1.5, 0, h)[:, None, None]
    a[..., :3] -= grad
    for _ in range(streaks):
        x = rng.integers(0, w); y = rng.integers(h // 3, h); L = rng.integers(8, 60)
        a[max(0, y - L):y, x:x + 1, :3] -= strength

WIN_DARK = [c(28, 36, 52), c(24, 30, 44), c(34, 40, 54)]
WIN_WARM = [c(240, 150, 70), c(255, 178, 96), c(226, 128, 58)]
WIN_COOL = [c(160, 196, 214), c(190, 214, 226)]

def window(a, e, x, y, w, h, state, blind=0):
    rect(a, x - 1, y - 1, x + w + 1, y + h + 1, c(16, 16, 19))  # frame
    if state == 'off':
        base = random.choice(WIN_DARK)
        for j in range(h):
            t = j / max(1, h - 1)
            a[y + j, x:x + w, :3] = base + t * c(14, 16, 20)
        # diagonal sky reflection
        for k in range(min(w, h)):
            if 0 <= k < w and k + 2 < h:
                a[y + h - 1 - k - 2, x + k, :3] += c(16, 18, 24)
    else:
        pal = WIN_WARM if state == 'warm' else WIN_COOL
        col = random.choice(pal)
        for j in range(h):
            t = j / max(1, h - 1)
            v = col * (0.82 + 0.18 * t)
            a[y + j, x:x + w, :3] = v
            e[y + j, x:x + w, :3] = v * 0.9
        # interior silhouettes / blinds lines
        for j in range(1, h, 3):
            a[y + j, x:x + w, :3] *= 0.86; e[y + j, x:x + w, :3] *= 0.8
        if random.random() < 0.4:  # furniture blob
            bx = x + random.randint(0, max(0, w - 4)); bh = random.randint(2, 5)
            a[y:y + bh, bx:bx + 4, :3] *= 0.45; e[y:y + bh, bx:bx + 4, :3] *= 0.35
    if blind:
        rect(a, x, y + h - blind, x + w, y + h, c(70, 68, 66))
        e[y + h - blind:y + h, x:x + w, :3] = 0

def bay_facade(name, x0, seed):
    random.seed(seed)
    W, H = 63, 306
    a, e = region(name, x0, 0, W, H)
    fill(a, c(40, 40, 45), 0.018)
    # pilasters
    rect(a, 0, 0, 5, H, c(52, 52, 58)); rect(a, W - 5, 0, W, H, c(52, 52, 58))
    a[:, 4:5, :3] = c(24, 24, 28); a[:, W - 5:W - 4, :3] = c(24, 24, 28)
    noise(a[:, :5], 0.015); noise(a[:, W - 5:], 0.015)
    # ground floor storefront
    rect(a, 0, 0, W, 3, c(78, 78, 82))
    rect(a, 6, 4, W - 6, 32, c(58, 58, 62))
    for j in range(5, 31):
        t = (j - 5) / 26
        a[j, 7:W - 7, :3] = c(18, 26, 44) + t * c(12, 16, 26)
    if seed % 2 == 0:  # lit shop display
        for j in range(8, 28):
            e[j, 9:30, :3] = c(60, 120, 200) * (0.5 + 0.3 * (j % 2))
            a[j, 9:30, :3] = c(70, 130, 200) * (0.6 + 0.2 * (j % 2))
    for mx in (21, 35, 49):
        rect(a, mx, 4, mx + 1, 32, c(58, 58, 62))
    rect(a, 0, 33, W, 36, c(66, 66, 70))  # ground band
    # upper floors
    floor_lit = [random.random() for _ in range(10)]
    for f in range(10):
        fy = 36 + 27 * f
        rect(a, 5, fy, W - 5, fy + 7, c(34, 34, 38))      # spandrel
        a[fy + 6, 5:W - 5, :3] = c(26, 26, 30)
        rect(a, 5, fy + 25, W - 5, fy + 27, c(46, 46, 52))  # lintel
        for i in range(4):
            wx = 7 + i * 13
            if floor_lit[f] < 0.28:
                st = 'warm' if random.random() < 0.9 else 'off'
            else:
                r = random.random()
                st = 'warm' if r < 0.12 else ('cool' if r < 0.2 else 'off')
            window(a, e, wx, fy + 8, 11, 16, st, blind=random.choice([0, 0, 0, 3, 5]))
    grime(a, 0.03, 18)

def wall_facade(name, x0, seed, door):
    random.seed(seed)
    W, H = 50, 306
    a, e = region(name, x0, 0, W, H)
    fill(a, c(36, 36, 40), 0.02)
    for px in (12, 37):  # panel seams
        a[:, px, :3] = c(26, 26, 30)
    rect(a, 0, 0, W, 3, c(78, 78, 82))
    if door:
        rect(a, 16, 3, 34, 26, c(22, 22, 26)); rect(a, 18, 3, 32, 24, c(46, 48, 54))
        a[3:24, 25, :3] = c(22, 22, 26)
        rect(a, 15, 26, 35, 28, c(90, 90, 94))
        rect(a, 22, 29, 28, 31, c(255, 220, 140)); e[29:31, 22:28, :3] = c(255, 220, 140)  # door lamp
        rect(a, 38, 10, 46, 20, c(110, 110, 116))  # utility box
    else:
        # poster / screen
        for j in range(8, 26):
            col = c(40, 200, 220) if (j // 3) % 2 else c(230, 60, 160)
            a[j, 6:22, :3] = col * 0.8; e[j, 6:22, :3] = col * 0.7
        rect(a, 30, 6, 44, 24, c(60, 62, 66))
    rect(a, 0, 33, W, 36, c(66, 66, 70))
    for f in range(10):
        fy = 36 + 27 * f
        for wx in (4, 41):
            r = random.random()
            st = 'warm' if r < 0.15 else ('cool' if r < 0.22 else 'off')
            window(a, e, wx, fy + 9, 5, 14, st)
        if f % 3 == 1:  # small vent
            rect(a, 22, fy + 14, 28, fy + 18, c(24, 24, 28))
            for k in range(fy + 14, fy + 18, 2):
                a[k, 22:28, :3] = c(60, 60, 64)
    grime(a, 0.035, 22)

bay_facade('bayA', 0, 11)
bay_facade('bayB', 64, 24)
wall_facade('wallA', 128, 5, False)
wall_facade('wallB', 180, 9, True)

a, _ = region('return', 232, 0, 8, 306); fill(a, c(48, 48, 54), 0.02); grime(a, 0.03, 3)
a, _ = region('pipe', 242, 0, 8, 128); fill(a, c(70, 72, 76), 0.02)
a[:, 0, :3] = c(40, 40, 44); a[:, 7, :3] = c(34, 34, 38); a[:, 3, :3] += 0.06
for y in range(0, 128, 32): rect(a, 0, y, 8, y + 2, c(50, 50, 54))

def sign(name, x, cols, seed):
    random.seed(seed)
    a, e = region(name, x, 0, 24, 80)
    fill(a, c(20, 20, 24))
    for j in range(2, 78):
        t = (j - 2) / 76
        col = cols[0] * (1 - t) + cols[1] * t
        a[j, 2:22, :3] = col * 0.55; e[j, 2:22, :3] = col * 0.45
    # blocky glyphs
    y = 72
    while y > 8:
        gh = random.randint(5, 8)
        g = np.array([[random.random() < 0.55 for _ in range(4)] for _ in range(gh // 2)])
        for gy in range(g.shape[0]):
            for gx in range(4):
                if g[gy, gx]:
                    yy = y - gy * 2; xx = 5 + gx * 4
                    a[yy - 2:yy, xx:xx + 3, :3] = cols[2]; e[yy - 2:yy, xx:xx + 3, :3] = cols[2]
        y -= gh + 3
    a[1, 1:23, :3] = cols[1]; a[78, 1:23, :3] = cols[0]  # neon border
    a[1:79, 1, :3] = cols[0]; a[1:79, 22, :3] = cols[1]
    e[1, 1:23, :3] = cols[1]; e[78, 1:23, :3] = cols[0]
    e[1:79, 1, :3] = cols[0]; e[1:79, 22, :3] = cols[1]

sign('signA', 252, [c(120, 40, 255), c(255, 40, 170), c(255, 200, 250)], 3)
sign('signB', 278, [c(20, 220, 170), c(40, 150, 255), c(230, 255, 240)], 4)
sign('signC', 330, [c(255, 60, 60), c(255, 170, 40), c(255, 240, 200)], 5)
a, _ = region('signBack', 304, 0, 24, 80); fill(a, c(30, 30, 34), 0.02)
for y in range(0, 80, 10): a[y, :, :3] = c(20, 20, 22)

a, _ = region('sidewalk', 0, 320, 128, 128); fill(a, c(84, 84, 88), 0.025)
for k in range(0, 128, 16): a[k, :, :3] = c(62, 62, 66); a[:, k, :3] = c(62, 62, 66)
for _ in range(40):
    x, y = rng.integers(0, 124, 2); a[y:y + 3, x:x + 4, :3] -= 0.04
a, _ = region('asphalt', 128, 320, 128, 128); fill(a, c(30, 30, 33), 0.03)
for _ in range(25):
    x, y = rng.integers(0, 120, 2); a[y:y + 6, x:x + 8, :3] -= 0.015
a, _ = region('roof', 256, 320, 64, 64); fill(a, c(44, 44, 48), 0.03)
for _ in range(14):
    x, y = rng.integers(0, 56, 2); a[y:y + 8, x:x + 8, :3] -= 0.025
a, _ = region('concrete', 320, 320, 64, 64); fill(a, c(56, 56, 62), 0.025); grime(a, 0.03, 6)
a, _ = region('metal', 384, 320, 64, 64); fill(a, c(38, 39, 44), 0.02)
for k in (0, 31, 63): a[:, k, :3] = c(24, 24, 28); a[k, :, :3] = c(24, 24, 28)
a, _ = region('ribs', 448, 320, 64, 64); fill(a, c(46, 46, 52), 0.015)
for k in range(0, 64, 6): a[:, k:k + 2, :3] = c(28, 28, 32); a[:, k + 2, :3] = c(64, 64, 70)
grime(a, 0.03, 4)

a, _ = region('cornice', 0, 456, 256, 16); fill(a, c(60, 60, 66), 0.02)
a[15, :, :3] = c(86, 86, 92); a[0:2, :, :3] = c(30, 30, 34); a[8, :, :3] = c(48, 48, 54)
a, _ = region('curb', 0, 476, 256, 8); fill(a, c(124, 124, 128), 0.03)
a[0, :, :3] = c(70, 70, 74); a[7, :, :3] = c(150, 150, 154)

def cutout(name, x, y, w, h):
    a, e = region(name, x, y, w, h)
    a[..., 3] = 0; a[..., :3] = c(30, 30, 34)
    return a
a = cutout('railing', 256, 456, 128, 16)
a[14:16, :, 3] = 1; a[0:2, :, 3] = 1; a[7, :, 3] = 1
for k in range(0, 128, 6): a[:, k, 3] = 1
a[14:16, :, :3] = c(44, 44, 50)
a = cutout('stairs', 384, 456, 32, 32)
a[:, 0:2, 3] = 1; a[:, 30:32, 3] = 1
for k in range(1, 32, 4): a[k:k + 2, :, 3] = 1; a[k + 1, 2:30, :3] = c(48, 48, 54)
a = cutout('grate', 416, 456, 64, 32)
for k in range(0, 64, 3): a[:, k, 3] = 1
for k in range(0, 32, 3): a[k, :, 3] = 1
a[0:2, :, 3] = 1; a[30:32, :, 3] = 1; a[:, 0:2, 3] = 1; a[:, 62:64, 3] = 1

a, _ = region('acFront', 256, 480, 32, 24); fill(a, c(120, 122, 126), 0.02)
a[0, :, :3] = c(70, 70, 74); a[23, :, :3] = c(160, 160, 164)
for j in range(24):
    for i in range(32):
        d = math.hypot(i - 11.5, j - 11.5)
        if d < 9: a[j, i, :3] = c(34, 34, 38) if (int(d) % 2 == 0 or (i + j) % 3 == 0) else c(60, 60, 64)
        if d < 2: a[j, i, :3] = c(90, 90, 94)
for j in range(4, 20, 3): a[j, 23:29, :3] = c(80, 80, 84)
a, _ = region('acSide', 288, 480, 32, 24); fill(a, c(108, 110, 114), 0.02)
for j in range(3, 22, 3): a[j, 3:29, :3] = c(70, 70, 74)

def lamp(name, x, col):
    a, e = region(name, x, 488, 8, 8); a[..., :3] = col; e[..., :3] = col * 1.0
lamp('lampRed', 320, c(255, 40, 30)); lamp('lampYellow', 330, c(255, 200, 40)); lamp('lampGreen', 340, c(60, 255, 90))
a, _ = region('door', 352, 480, 24, 32); fill(a, c(56, 56, 62), 0.02)
rect(a, 4, 0, 20, 26, c(34, 36, 42)); a[0:26, 4, :3] = c(20, 20, 24); a[0:26, 19, :3] = c(20, 20, 24)
a[25, 4:20, :3] = c(20, 20, 24); a[12, 16:18, :3] = c(150, 150, 150)
a, _ = region('vent', 448, 488, 32, 24); fill(a, c(50, 50, 56), 0.015)
for j in range(2, 22, 2): a[j, 2:30, :3] = c(26, 26, 30)

# PS2-ish 5-bit posterize
alb[..., :3] = np.clip(np.round(np.clip(alb[..., :3], 0, 1) * 31) / 31, 0, 1)
emi[..., :3] = np.clip(emi[..., :3], 0, 1)

def save_img(arr, name):
    img = bpy.data.images.get(name) or bpy.data.images.new(name, ATLAS, ATLAS, alpha=True)
    img.pixels.foreach_set(arr.ravel())
    img.filepath_raw = os.path.join(OUT, name + '.png'); img.file_format = 'PNG'
    img.save()
    return img

# ---------------------------------------------------------------- geometry helpers
bm = bmesh.new()
uvl = bm.loops.layers.uv.new('UVMap')
MAT_OPAQUE, MAT_CUT = 0, 1
CUT_REGIONS = {'railing', 'stairs', 'grate'}

def reg_uv(name, flip_u=False, rot=False):
    x, y, w, h = REG[name]
    u0, v0 = (x + 0.5) / ATLAS, (y + 0.5) / ATLAS
    u1, v1 = (x + w - 0.5) / ATLAS, (y + h - 0.5) / ATLAS
    if flip_u: u0, u1 = u1, u0
    uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    if rot: uv = uv[1:] + uv[:1]
    return uv

def quad(pts, regname, uvs=None, double=False, **kw):
    """pts: 4 corners in order BL, BR, TR, TL as seen from the front."""
    uv = uvs or reg_uv(regname, **kw)
    mat = MAT_CUT if regname in CUT_REGIONS else MAT_OPAQUE
    for p, q in ((pts, uv), (pts[::-1], uv[::-1])) if double else ((pts, uv),):
        vs = [bm.verts.new(v) for v in p]
        f = bm.faces.new(vs); f.material_index = mat
        for l, t in zip(f.loops, q): l[uvl].uv = t

def ngon(pts, regname, up=True):
    """Flat horizontal polygon, planar-mapped into region bbox."""
    x, y, w, h = REG[regname]
    xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
    mnx, mxx, mny, mxy = min(xs), max(xs), min(ys), max(ys)
    order = pts if up else pts[::-1]
    vs = [bm.verts.new(p) for p in order]
    f = bm.faces.new(vs); f.material_index = MAT_OPAQUE
    for l in f.loops:
        px, py = l.vert.co.x, l.vert.co.y
        s = (px - mnx) / max(1e-6, mxx - mnx); t = (py - mny) / max(1e-6, mxy - mny)
        l[uvl].uv = ((x + 0.5 + s * (w - 1)) / ATLAS, (y + 0.5 + t * (h - 1)) / ATLAS)

def box(x0, y0, z0, x1, y1, z1, side='concrete', top='concrete', bottom=None,
        faces=None, skip=()):
    """faces: optional dict dir->region override. dirs: -y +x +y -x +z -z"""
    F = {'-y': side, '+x': side, '+y': side, '-x': side, '+z': top, '-z': bottom or side}
    if faces: F.update(faces)
    P = lambda x, y, z: (x, y, z)
    defs = {
        '-y': [P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1)],
        '+x': [P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1)],
        '+y': [P(x1, y1, z0), P(x0, y1, z0), P(x0, y1, z1), P(x1, y1, z1)],
        '-x': [P(x0, y1, z0), P(x0, y0, z0), P(x0, y0, z1), P(x0, y1, z1)],
        '+z': [P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1)],
        '-z': [P(x0, y1, z0), P(x1, y1, z0), P(x1, y0, z0), P(x0, y0, z0)],
    }
    for d, pts in defs.items():
        if d in skip or F[d] is None: continue
        quad(pts, F[d])

def offset_poly(poly, o):
    """Offset a CCW rectilinear polygon outward by o."""
    n = len(poly); out = []
    def nrm(a, b):
        dx, dy = b[0] - a[0], b[1] - a[1]; L = math.hypot(dx, dy)
        return (dy / L, -dx / L)
    for i in range(n):
        n1 = nrm(poly[i - 1], poly[i]); n2 = nrm(poly[i], poly[(i + 1) % n])
        out.append((poly[i][0] + o * (n1[0] + n2[0]), poly[i][1] + o * (n1[1] + n2[1])))
    return out

def prism_sides(poly, z0, z1, regfn):
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        quad([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], regfn(i, a, b))

def prism_x(profile, x0, x1, side, caps):
    """Extrude a CCW YZ profile along +X. side: region for the swept faces."""
    n = len(profile)
    for i in range(n):
        (ya, za), (yb, zb) = profile[i], profile[(i + 1) % n]
        quad([(x1, ya, za), (x1, yb, zb), (x0, yb, zb), (x0, ya, za)], side)
    for xx, flip in ((x1, False), (x0, True)):
        pts = [(xx, y, z) for y, z in profile]
        if flip: pts = pts[::-1]
        vs = [bm.verts.new(p) for p in pts]
        f = bm.faces.new(vs); f.material_index = MAT_OPAQUE
        x, y, w, h = REG[caps]
        ys = [p[1] for p in profile]; zs = [p[1] for p in profile]
        ys = [p[0] for p in profile]
        for l in f.loops:
            s = (l.vert.co.y - min(ys)) / (max(ys) - min(ys)); t = (l.vert.co.z - min(zs)) / (max(zs) - min(zs))
            l[uvl].uv = ((x + 0.5 + s * (w - 1)) / ATLAS, (y + 0.5 + t * (h - 1)) / ATLAS)

# ---------------------------------------------------------------- build
G = 0.2           # sidewalk top
H = 34.0          # facade height
TOP = G + H

# ground: asphalt lot + sidewalk
box(-10, -10, -0.3, 10, 10, 0, side='metal', top='asphalt', skip=('-z',))
box(-8, -8, 0, 8, 8, G, side='curb', top='sidewalk', skip=('-z',))

FOOT = [(-6, -6), (-0.5, -6), (-0.5, -6.5), (6.5, -6.5), (6.5, 0.5), (6, 0.5),
        (6, 6), (0.5, 6), (0.5, 6.5), (-6.5, 6.5), (-6.5, -0.5), (-6, -0.5)]
SEG = ['wallA', 'return', 'bayA', 'bayB', 'return', 'wallB',
       'wallA', 'return', 'bayB', 'bayA', 'return', 'wallB']
prism_sides(FOOT, G, TOP, lambda i, a, b: SEG[i])

# ledge above ground floor
L = offset_poly(FOOT, 0.18)
prism_sides(L, G + 4.0, G + 4.3, lambda *_: 'cornice')
ngon([(x, y, G + 4.3) for x, y in L], 'concrete')
ngon([(x, y, G + 4.0) for x, y in L], 'concrete', up=False)

# cornice + parapet + roof
Po = offset_poly(FOOT, 0.4); Pi = offset_poly(FOOT, -0.1)
ZC0, ZC1, ZR = TOP - 0.5, TOP + 1.0, TOP + 0.35
prism_sides(Po, ZC0, ZC1, lambda *_: 'cornice')
ngon([(x, y, ZC0) for x, y in Po], 'concrete', up=False)
n = len(Po)
for i in range(n):
    j = (i + 1) % n
    quad([(*Po[i], ZC1), (*Po[j], ZC1), (*Pi[j], ZC1), (*Pi[i], ZC1)], 'concrete')
for i in range(n):  # inner parapet walls, facing in
    j = (i + 1) % n
    quad([(*Pi[j], ZR), (*Pi[i], ZR), (*Pi[i], ZC1), (*Pi[j], ZC1)], 'concrete')
ngon([(x, y, ZR) for x, y in Pi], 'roof')

# rooftop: penthouse with door, condensers, angled vent hoods, antennas, lamps
box(-3.5, -1.5, ZR, 1.5, 3.5, ZR + 3.2, side='concrete', top='roof', skip=('-z',))
quad([(-1.8, -1.52, ZR), (-0.6, -1.52, ZR), (-0.6, -1.52, ZR + 2.2), (-1.8, -1.52, ZR + 2.2)], 'door')
box(-3.7, -1.7, ZR + 3.2, 1.7, 3.7, ZR + 3.45, side='cornice', top='roof')
for (x, y) in ((-4.8, -4.6), (-2.6, -4.6), (2.6, 3.4), (4.4, 3.4)):
    box(x - 0.8, y - 0.6, ZR, x + 0.8, y + 0.6, ZR + 1.1, side='acSide', top='vent', skip=('-z',))
hood = [(0, 0), (2.4, 0), (2.4, 1.0), (1.4, 2.0), (0, 2.0)]
for x0, y0, s in ((2.5, -5.0, 1.0), (3.2, -1.6, 0.85), (-5.6, 1.2, 0.9)):
    prism_x([(y0 + yy * s, ZR + zz * s) for yy, zz in hood], x0, x0 + 1.6 * s, 'ribs', 'metal')
box(-4.6, -4.0, ZR, -3.6, 1.0, ZR + 0.8, side='metal', top='ribs', skip=('-z',))  # roof duct run
box(-4.6, -6.9, ZR - 0.2, -3.6, -4.0, ZR + 0.8, side='metal', top='ribs')        # over parapet
box(-4.6, -6.9, G + 5.0, -3.6, -6.0, ZR - 0.2, side='ribs', top='metal',
    faces={'-z': 'metal'})                                                        # vertical duct

def antenna(x, y, h):
    z = ZR
    for w, seg in ((0.34, h * 0.45), (0.2, h * 0.35), (0.09, h * 0.2)):
        box(x - w / 2, y - w / 2, z, x + w / 2, y + w / 2, z + seg, side='metal', top='metal', skip=('-z',))
        z += seg
    box(x - 0.14, y - 0.14, z, x + 0.14, y + 0.14, z + 0.28, side='lampRed', top='lampRed')
antenna(-5.6, 5.6, 11); antenna(5.4, 5.2, 13); antenna(-5.4, -5.2, 6)
for i, lamp_reg in enumerate(('lampRed', 'lampYellow', 'lampRed')):
    lx = -2.8 + i * 2.0
    box(lx - 0.05, 0.9, ZR + 3.45, lx + 0.05, 1.0, ZR + 3.95, side='metal', top='metal', skip=('-z',))
    box(lx - 0.16, 0.8, ZR + 3.95, lx + 0.16, 1.12, ZR + 4.25, side=lamp_reg, top=lamp_reg)

# wall AC units + pipes
def ac_on_wall(axis, s, pos, z):
    w, d, h = 1.1, 0.65, 0.8
    if axis == '-y':
        box(pos - w / 2, -6 - d, z, pos + w / 2, -6, z + h, side='acSide', top='acSide', faces={'-y': 'acFront'}, skip=('+y',))
    elif axis == '-x':
        box(-6 - d, pos - w / 2, z, -6, pos + w / 2, z + h, side='acSide', top='acSide', faces={'-x': 'acFront'}, skip=('+x',))
    elif axis == '+y':
        box(pos - w / 2, 6, z, pos + w / 2, 6 + d, z + h, side='acSide', top='acSide', faces={'+y': 'acFront'}, skip=('-y',))
for k in (1, 2, 4, 6, 7, 9):
    ac_on_wall('-y', 0, -2.2, G + 4.0 + 3 * k + 0.4)
for k in (2, 5, 8):
    ac_on_wall('-x', 0, -3.2, G + 4.0 + 3 * k + 0.4)
for k in (3, 6):
    ac_on_wall('+y', 0, 3.4, G + 4.0 + 3 * k + 0.4)
box(-1.05, -6.25, G + 4.3, -0.8, -6.0, TOP - 0.5, side='pipe', top='metal', skip=('+y',))
box(-1.05, -6.25, G + 18.0, -2.0, -6.0, G + 18.25, side='pipe', top='metal', skip=('+y',))
box(6.0, 0.9, G + 4.3, 6.25, 1.15, TOP - 0.5, side='pipe', top='metal', skip=('-x',))

# fire escape on +X plain wall
FX0, FX1, FY0, FY1 = 6.0, 7.3, 1.4, 5.0
levels = [G + 4.0 + 3 * k + 0.1 for k in range(1, 10)]
for i, z in enumerate(levels):
    box(FX0, FY0, z - 0.08, FX1, FY1, z, side='metal', top='grate', bottom='grate', skip=('-x',))
    rh = 1.0
    quad([(FX1, FY0, z), (FX1, FY1, z), (FX1, FY1, z + rh), (FX1, FY0, z + rh)], 'railing', double=True)
    quad([(FX1, FY1, z), (FX0, FY1, z), (FX0, FY1, z + rh), (FX1, FY1, z + rh)], 'railing', double=True)
    quad([(FX0, FY0, z), (FX1, FY0, z), (FX1, FY0, z + rh), (FX0, FY0, z + rh)], 'railing', double=True)
    if i + 1 < len(levels):
        zn = levels[i + 1]
        sx0, sx1 = 6.35, 7.1
        quad([(sx0, FY0 + 0.3, z), (sx1, FY0 + 0.3, z), (sx1, FY1 - 0.5, zn), (sx0, FY1 - 0.5, zn)],
             'stairs', double=True, rot=False)
# drop ladder
quad([(7.0, FY0 + 0.2, G + 4.6), (7.0, FY0 + 0.8, G + 4.6), (7.0, FY0 + 0.8, levels[0]), (7.0, FY0 + 0.2, levels[0])],
     'stairs', double=True)

# blade signs
def blade(axis, pos, z0, z1, reg, out0=0.3, depth=1.6, th=0.25):
    if axis == '-y':
        x0, x1 = pos - th / 2, pos + th / 2; y0, y1 = -6 - out0 - depth, -6 - out0
        box(x0, y0, z0, x1, y1, z1, side='signBack', top='signBack', faces={'+x': reg, '-x': reg})
        for zz in (z0 + 0.5, z1 - 0.8):
            box(pos - 0.06, y1, zz, pos + 0.06, -6, zz + 0.12, side='metal', top='metal')
    elif axis == '+x':
        y0, y1 = pos - th / 2, pos + th / 2; x0, x1 = 6 + out0, 6 + out0 + depth
        box(x0, y0, z0, x1, y1, z1, side='signBack', top='signBack', faces={'-y': reg, '+y': reg})
        for zz in (z0 + 0.5, z1 - 0.8):
            box(6, pos - 0.06, zz, x0, pos + 0.06, zz + 0.12, side='metal', top='metal')
    elif axis == '-x':
        y0, y1 = pos - th / 2, pos + th / 2; x0, x1 = -6 - out0 - depth, -6 - out0
        box(x0, y0, z0, x1, y1, z1, side='signBack', top='signBack', faces={'-y': reg, '+y': reg})
        for zz in (z0 + 0.5, z1 - 0.8):
            box(x1, pos - 0.06, zz, -6, pos + 0.06, zz + 0.12, side='metal', top='metal')
blade('-y', -5.6, G + 8.0, G + 13.0, 'signA')
blade('+x', 5.7, G + 13.0, G + 18.0, 'signB')
blade('-x', -5.6, G + 15.0, G + 20.0, 'signC')

bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0001)
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], ngon_method='EAR_CLIP')

# ---------------------------------------------------------------- scene, materials
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
me = bpy.data.meshes.new('CyberTower')
bm.to_mesh(me); bm.free()
for p in me.polygons: p.use_smooth = False
ob = bpy.data.objects.new('CyberTower', me)
bpy.context.scene.collection.objects.link(ob)

img_a = save_img(alb, 'CyberTower_Albedo')
img_e = save_img(emi, 'CyberTower_Emission')

def make_mat(name, cut):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes['Principled BSDF']
    ta = nt.nodes.new('ShaderNodeTexImage'); ta.image = img_a; ta.interpolation = 'Closest'
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = img_e; te.interpolation = 'Closest'
    ta.location = (-500, 200); te.location = (-500, -150)
    nt.links.new(ta.outputs['Color'], b.inputs['Base Color'])
    nt.links.new(te.outputs['Color'], b.inputs['Emission Color'])
    b.inputs['Emission Strength'].default_value = 1.6
    b.inputs['Roughness'].default_value = 0.85
    if 'Specular IOR Level' in b.inputs: b.inputs['Specular IOR Level'].default_value = 0.2
    if cut:
        nt.links.new(ta.outputs['Alpha'], b.inputs['Alpha'])
        try: m.surface_render_method = 'DITHERED'
        except Exception: pass
        m.use_backface_culling = False
    else:
        m.use_backface_culling = True
    return m
me.materials.append(make_mat('M_CyberTower', False))
me.materials.append(make_mat('M_CyberTower_Cutout', True))

tris = sum(len(p.vertices) - 2 for p in me.polygons)
print(f'### TRIS {tris}  VERTS {len(me.vertices)}')

# ---------------------------------------------------------------- export
bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
bpy.context.view_layer.objects.active = ob
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'CyberTower.fbx'), use_selection=True,
                         apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                         mesh_smooth_type='FACE', path_mode='COPY', embed_textures=False,
                         use_triangles=True)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, 'CyberTower.glb'), use_selection=True,
                          export_format='GLB')

# ---------------------------------------------------------------- preview render
sc = bpy.context.scene
for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
    try: sc.render.engine = eng; break
    except Exception: pass
sc.render.resolution_x, sc.render.resolution_y = 1600, 900
try: sc.eevee.taa_render_samples = 32
except Exception: pass
sc.view_settings.view_transform = 'Standard'
w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.012, 0.012, 0.014, 1)
w.node_tree.nodes['Background'].inputs['Strength'].default_value = 1.0
def light(name, kind, rot, energy, col):
    ld = bpy.data.lights.new(name, kind); ld.energy = energy; ld.color = col
    lo = bpy.data.objects.new(name, ld); lo.rotation_euler = [math.radians(a) for a in rot]
    sc.collection.objects.link(lo)
light('Moon', 'SUN', (55, 0, -35), 3.0, (0.75, 0.82, 1.0))
light('Fill', 'SUN', (70, 0, 140), 1.0, (1.0, 0.85, 0.75))
cam_d = bpy.data.cameras.new('Cam'); cam_d.lens = 35
cam = bpy.data.objects.new('Cam', cam_d); sc.collection.objects.link(cam); sc.camera = cam
tgt = bpy.data.objects.new('Tgt', None); tgt.location = (0, 0, 20); sc.collection.objects.link(tgt)
con = cam.constraints.new('TRACK_TO'); con.target = tgt; con.track_axis = 'TRACK_NEGATIVE_Z'; con.up_axis = 'UP_Y'
for tag, loc in (('front', (58, -58, 30)), ('back', (-58, 58, 30)), ('roof', (34, -30, 72))):
    cam.location = loc
    sc.render.filepath = os.path.join(OUT, f'preview_{tag}.png')
    bpy.ops.render.render(write_still=True)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'CyberTower.blend'))
print('### DONE')
