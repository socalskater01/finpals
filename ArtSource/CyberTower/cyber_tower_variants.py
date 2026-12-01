# Parametric game variants of the CyberTower, sized to replace streetracer's tower prefabs.
# Run: blender -b -P cyber_tower_variants.py
# Reuses the atlas from cyber_tower.py (identical textures), exports one FBX per variant
# containing LOD0 / LOD1 / LOD2 meshes, Y-up, metres, pivot at base centre, no ground slab.
import bpy, bmesh, math, os, random, json

HERE = os.path.dirname(os.path.abspath(__file__))
_src = open(os.path.join(HERE, 'cyber_tower.py'), encoding='utf-8-sig').read()
exec(_src.split('# ---------------------------------------------------------------- geometry helpers')[0])
OUT_V = os.path.join(HERE, 'variants'); os.makedirs(OUT_V, exist_ok=True)

# target bounding sizes (Unity x, y, z) of the prefabs being replaced
TARGETS = {
    'Skyscraper_A':    (24.4, 81.4, 22.4),
    'Skyscraper_B':    (30.4, 97.4, 20.4),
    'Skyscraper_C':    (23.4, 116.0, 25.4),
    'Skyscraper_D':    (33.4, 72.0, 24.4),
    'Skyscraper_E':    (24.4, 55.4, 24.4),
    'LandmarkTower_A': (28.4, 144.8, 28.4),
    'ParkingTower_A':  (34.4, 39.4, 26.4),
}
CUT_REGIONS = {'railing', 'stairs', 'grate'}
BASE_FOOT = [(-6, -6), (-0.5, -6), (-0.5, -6.5), (6.5, -6.5), (6.5, 0.5), (6, 0.5),
             (6, 6), (0.5, 6), (0.5, 6.5), (-6.5, 6.5), (-6.5, -0.5), (-6, -0.5)]
SEG = ['wallA', 'return', 'bayA', 'bayB', 'return', 'wallB',
       'wallA', 'return', 'bayB', 'bayA', 'return', 'wallB']
SEG_UNIT = {'bayA': 7.0, 'bayB': 7.0, 'wallA': 5.5, 'wallB': 5.5}
FLOOR_PX, GROUND_PX = 27, 36


class Builder:
    def __init__(self):
        self.bm = bmesh.new()
        self.uvl = self.bm.loops.layers.uv.new('UVMap')

    def _face(self, pts, uv, mat):
        vs = [self.bm.verts.new(p) for p in pts]
        f = self.bm.faces.new(vs); f.material_index = mat
        for l, t in zip(f.loops, uv): l[self.uvl].uv = t

    def quad(self, pts, reg, uvs=None, double=False, px_rect=None):
        if uvs is None:
            x, y, w, h = px_rect or REG[reg]
            u0, v0, u1, v1 = (x + .5) / ATLAS, (y + .5) / ATLAS, (x + w - .5) / ATLAS, (y + h - .5) / ATLAS
            uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        mat = 1 if reg in CUT_REGIONS else 0
        self._face(pts, uvs, mat)
        if double: self._face(pts[::-1], uvs[::-1], mat)

    def ngon(self, pts, reg, up=True):
        x, y, w, h = REG[reg]
        xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
        mnx, mxx, mny, mxy = min(xs), max(xs), min(ys), max(ys)
        order = pts if up else pts[::-1]
        uv = [((x + .5 + (p[0] - mnx) / max(1e-6, mxx - mnx) * (w - 1)) / ATLAS,
               (y + .5 + (p[1] - mny) / max(1e-6, mxy - mny) * (h - 1)) / ATLAS) for p in order]
        self._face(order, uv, 0)

    def box(self, x0, y0, z0, x1, y1, z1, side='concrete', top='concrete', bottom=None, faces=None, skip=()):
        F = {'-y': side, '+x': side, '+y': side, '-x': side, '+z': top, '-z': bottom or side}
        if faces: F.update(faces)
        D = {
            '-y': [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)],
            '+x': [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)],
            '+y': [(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)],
            '-x': [(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)],
            '+z': [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)],
            '-z': [(x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0)],
        }
        for d, pts in D.items():
            if d in skip or F[d] is None: continue
            self.quad(pts, F[d])

    def prism_x(self, profile, x0, x1, side, cap):
        n = len(profile)
        for i in range(n):
            (ya, za), (yb, zb) = profile[i], profile[(i + 1) % n]
            self.quad([(x1, ya, za), (x1, yb, zb), (x0, yb, zb), (x0, ya, za)], side)
        x, y, w, h = REG[cap]
        ys = [p[0] for p in profile]; zs = [p[1] for p in profile]
        for xx, flip in ((x1, False), (x0, True)):
            pts = [(xx, a, b) for a, b in profile]
            if flip: pts = pts[::-1]
            uv = [((x + .5 + (p[1] - min(ys)) / (max(ys) - min(ys)) * (w - 1)) / ATLAS,
                   (y + .5 + (p[2] - min(zs)) / (max(zs) - min(zs)) * (h - 1)) / ATLAS) for p in pts]
            self._face(pts, uv, 0)

    def finish(self, name):
        bm = self.bm
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0001)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], ngon_method='EAR_CLIP')
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        for p in me.polygons: p.use_smooth = False
        return me


def offset_poly(poly, o):
    n = len(poly); out = []
    def nrm(a, b):
        dx, dy = b[0] - a[0], b[1] - a[1]; L = math.hypot(dx, dy)
        return (dy / L, -dx / L)
    for i in range(n):
        n1 = nrm(poly[i - 1], poly[i]); n2 = nrm(poly[i], poly[(i + 1) % n])
        out.append((poly[i][0] + o * (n1[0] + n2[0]), poly[i][1] + o * (n1[1] + n2[1])))
    return out


def facade(B, a, b, z0, floors, reg, lod, rnd):
    """Tile a facade segment: columns of the region's width, floors in contiguous row blocks."""
    L = math.hypot(b[0] - a[0], b[1] - a[1])
    if reg == 'return':
        B.quad([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z0 + 4 + 3 * floors), (a[0], a[1], z0 + 4 + 3 * floors)], reg)
        return
    x, y, w, h = REG[reg]
    k = max(1, round(L / SEG_UNIT[reg]))
    top = z0 + 4 + 3 * floors
    for c in range(k):
        t0, t1 = c / k, (c + 1) / k
        p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
        p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
        col = lambda za, zb: [(p0[0], p0[1], za), (p1[0], p1[1], za), (p1[0], p1[1], zb), (p0[0], p0[1], zb)]
        if lod == 2:
            B.quad(col(z0, top), reg)  # whole baked facade, stretched
            continue
        B.quad(col(z0, z0 + 4), reg, px_rect=(x, y, w, GROUND_PX))
        f = 0
        while f < floors:
            m = min(floors - f, 10 if lod == 1 else rnd.randint(3, 10))
            s = rnd.randint(0, 10 - m)
            za, zb = z0 + 4 + 3 * f, z0 + 4 + 3 * (f + m)
            B.quad(col(za, zb), reg, px_rect=(x, y + GROUND_PX + s * FLOOR_PX, w, m * FLOOR_PX))
            f += m


def build_tower(name, W, H, D, lod, seed):
    rnd = random.Random(seed)
    B = Builder()
    hx, hy = W / 2 - 1.9, D / 2 - 1.9
    sx, sy = hx / 6, hy / 6
    fxy = lambda v, h, s: math.copysign(h + (abs(v) - 6), v) if abs(v) >= 6 else v * s
    FOOT = [(fxy(x, hx, sx), fxy(y, hy, sy)) for x, y in BASE_FOOT]
    roof_target = 0.86 * H
    floors = max(3, round((roof_target - 5.0) / 3))
    G = 0.0
    TOP = G + 4 + 3 * floors
    ant = max(4.0, H - (TOP + 1.0))

    for i in range(12):
        facade(B, FOOT[i], FOOT[(i + 1) % 12], G, floors, SEG[i], lod, rnd)

    if lod < 2:
        Lp = offset_poly(FOOT, 0.18)
        for i in range(12):
            a, b = Lp[i], Lp[(i + 1) % 12]
            B.quad([(a[0], a[1], G + 4.0), (b[0], b[1], G + 4.0), (b[0], b[1], G + 4.3), (a[0], a[1], G + 4.3)], 'cornice')
        B.ngon([(x, y, G + 4.3) for x, y in Lp], 'concrete')
        B.ngon([(x, y, G + 4.0) for x, y in Lp], 'concrete', up=False)

    Po, Pi = offset_poly(FOOT, 0.4), offset_poly(FOOT, -0.1)
    ZC0, ZC1, ZR = TOP - 0.5, TOP + 1.0, TOP + 0.35
    for i in range(12):
        a, b = Po[i], Po[(i + 1) % 12]
        B.quad([(a[0], a[1], ZC0), (b[0], b[1], ZC0), (b[0], b[1], ZC1), (a[0], a[1], ZC1)], 'cornice')
    if lod == 2:
        B.ngon([(x, y, ZC1) for x, y in Po], 'roof')
    else:
        B.ngon([(x, y, ZC0) for x, y in Po], 'concrete', up=False)
        for i in range(12):
            j = (i + 1) % 12
            B.quad([(*Po[i], ZC1), (*Po[j], ZC1), (*Pi[j], ZC1), (*Pi[i], ZC1)], 'concrete')
            B.quad([(*Pi[j], ZR), (*Pi[i], ZR), (*Pi[i], ZC1), (*Pi[j], ZC1)], 'concrete')
        B.ngon([(x, y, ZR) for x, y in Pi], 'roof')

    # penthouse (+ warning lamps)
    px, py = -1.0 * sx, 1.0 * sy
    pw = min(2.5 * max(1, min(sx, sy) ** 0.5), hx - 1.5, hy - 1.5)
    if lod < 2:
        B.box(px - pw, py - pw, ZR, px + pw, py + pw, ZR + 3.2, side='concrete', top='roof', skip=('-z',))
        B.box(px - pw - .2, py - pw - .2, ZR + 3.2, px + pw + .2, py + pw + .2, ZR + 3.45, side='cornice', top='roof')
    if lod == 0:
        B.quad([(px - .6, py - pw - .02, ZR), (px + .6, py - pw - .02, ZR), (px + .6, py - pw - .02, ZR + 2.2), (px - .6, py - pw - .02, ZR + 2.2)], 'door')
        for i, lr in enumerate(('lampRed', 'lampYellow', 'lampRed')):
            lx = px - pw * .6 + i * pw * .6
            B.box(lx - .05, py - .05, ZR + 3.45, lx + .05, py + .05, ZR + 3.95, side='metal', top='metal', skip=('-z',))
            B.box(lx - .16, py - .16, ZR + 3.95, lx + .16, py + .16, ZR + 4.25, side=lr, top=lr)

    if lod == 0:
        for (x, y) in ((-4.8, -4.6), (-2.6, -4.6), (2.6, 3.4), (4.4, 3.4)):
            x, y = x * sx, y * sy
            B.box(x - .8, y - .6, ZR, x + .8, y + .6, ZR + 1.1, side='acSide', top='vent', skip=('-z',))
        hood = [(0, 0), (2.4, 0), (2.4, 1.0), (1.4, 2.0), (0, 2.0)]
        for x0, y0, s in ((2.5, -5.0, 1.0), (3.2, -1.6, .85), (-5.6, 1.2, .9)):
            x0, y0 = x0 * sx, y0 * sy
            B.prism_x([(y0 + a * s, ZR + b * s) for a, b in hood], x0, x0 + 1.6 * s, 'ribs', 'metal')
        if min(sx, sy) > 1.4:  # big roofs get a water tank on legs
            tx, ty, tr = 0.45 * hx, -0.35 * hy, 1.6
            for lx, ly in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                B.box(tx + lx * 1.1 - .1, ty + ly * 1.1 - .1, ZR, tx + lx * 1.1 + .1, ty + ly * 1.1 + .1, ZR + 2.5, side='metal', top='metal', skip=('-z',))
            n = 8; ring = [(tx + tr * math.cos(2 * math.pi * i / n), ty + tr * math.sin(2 * math.pi * i / n)) for i in range(n)]
            for i in range(n):
                a, b = ring[i], ring[(i + 1) % n]
                B.quad([(a[0], a[1], ZR + 2.5), (b[0], b[1], ZR + 2.5), (b[0], b[1], ZR + 5.5), (a[0], a[1], ZR + 5.5)], 'ribs')
            B.ngon([(x, y, ZR + 5.5) for x, y in ring], 'roof'); B.ngon([(x, y, ZR + 2.5) for x, y in ring], 'metal', up=False)

    # antennas
    def antenna(x, y, h, segs):
        z = ZR
        parts = ((.34, .45), (.2, .35), (.09, .2))[:segs]
        tot = sum(p[1] for p in parts)
        for w, frac in parts:
            seg = h * frac / tot
            B.box(x - w / 2, y - w / 2, z, x + w / 2, y + w / 2, z + seg, side='metal', top='metal', skip=('-z',))
            z += seg
        B.box(x - .16, y - .16, z, x + .16, y + .16, z + .3, side='lampRed', top='lampRed')
    ax, ay = hx - 0.6, hy - 0.6
    if lod == 0:
        antenna(-ax, ay, ant * .85, 3); antenna(ax * .9, ay * .85, ant, 3); antenna(-ax * .9, -ay * .85, ant * .5, 3)
    elif lod == 1:
        antenna(-ax, ay, ant * .85, 1); antenna(ax * .9, ay * .85, ant, 1)
    else:
        antenna(ax * .9, ay * .85, ant, 1)

    # wall clutter: AC units, pipes, vertical duct, fire escape
    lvl = lambda k: G + 4.0 + 3 * k + 0.4
    duct_x0 = -hx + 1.4
    if lod == 0:
        acx = (duct_x0 + 1.0 + (-0.5 * sx)) / 2
        for k in range(1, floors):
            if rnd.random() < .55:
                B.box(acx - .55, -hy - .65, lvl(k), acx + .55, -hy, lvl(k) + .8, side='acSide', top='acSide', faces={'-y': 'acFront'}, skip=('+y',))
            if rnd.random() < .35:
                yy = (-hy + -0.5 * sy) / 2
                B.box(-hx - .65, yy - .55, lvl(k), -hx, yy + .55, lvl(k) + .8, side='acSide', top='acSide', faces={'-x': 'acFront'}, skip=('+x',))
            if rnd.random() < .3:
                xx = (0.5 * sx + hx) / 2
                B.box(xx - .55, hy, lvl(k), xx + .55, hy + .65, lvl(k) + .8, side='acSide', top='acSide', faces={'+y': 'acFront'}, skip=('-y',))
        pxp = -0.5 * sx - 0.55
        B.box(pxp - .125, -hy - .25, G + 4.3, pxp + .125, -hy, TOP - .5, side='pipe', top='metal', skip=('+y',))
        B.box(duct_x0, -hy - .9, G + 5.0, duct_x0 + 1.0, -hy, ZR - .2, side='ribs', top='metal', faces={'-z': 'metal'})
        B.box(duct_x0, -hy - .9, ZR - .2, duct_x0 + 1.0, -hy + 3.0, ZR + .8, side='metal', top='ribs')
        B.box(duct_x0, -hy + 3.0, ZR, duct_x0 + 1.0, -hy + 5.5, ZR + .8, side='metal', top='ribs', skip=('-z',))
        FX0, FX1 = hx, hx + 1.3
        FY0 = 0.5 * sy + 0.9; FY1 = FY0 + 3.6
        B.box(hx, FY0 - .5, G + 4.3, hx + .25, FY0 - .25, TOP - .5, side='pipe', top='metal', skip=('-x',))
        levels = [G + 4.0 + 3 * k + .1 for k in range(1, floors)]
        for i, z in enumerate(levels):
            B.box(FX0, FY0, z - .08, FX1, FY1, z, side='metal', top='grate', bottom='grate', skip=('-x',))
            for pts in ([(FX1, FY0, z), (FX1, FY1, z), (FX1, FY1, z + 1), (FX1, FY0, z + 1)],
                        [(FX1, FY1, z), (FX0, FY1, z), (FX0, FY1, z + 1), (FX1, FY1, z + 1)],
                        [(FX0, FY0, z), (FX1, FY0, z), (FX1, FY0, z + 1), (FX0, FY0, z + 1)]):
                B.quad(pts, 'railing', double=True)
            if i + 1 < len(levels):
                zn = levels[i + 1]
                B.quad([(FX0 + .35, FY0 + .3, z), (FX0 + 1.1, FY0 + .3, z), (FX0 + 1.1, FY1 - .5, zn), (FX0 + .35, FY1 - .5, zn)], 'stairs', double=True)
        if levels:
            B.quad([(FX0 + 1.0, FY0 + .2, G + 4.6), (FX0 + 1.0, FY0 + .8, G + 4.6), (FX0 + 1.0, FY0 + .8, levels[0]), (FX0 + 1.0, FY0 + .2, levels[0])], 'stairs', double=True)

    # neon blade signs (all LODs: they read from far away)
    def blade(axis, pos, z0, z1, reg):
        th, out0, depth = .25, .3, 1.6
        if axis == '-y':
            B.box(pos - th / 2, -hy - out0 - depth, z0, pos + th / 2, -hy - out0, z1, side='signBack', top='signBack', faces={'+x': reg, '-x': reg})
            if lod == 0:
                for zz in (z0 + .5, z1 - .8): B.box(pos - .06, -hy - out0, zz, pos + .06, -hy, zz + .12, side='metal', top='metal')
        elif axis == '+x':
            B.box(hx + out0, pos - th / 2, z0, hx + out0 + depth, pos + th / 2, z1, side='signBack', top='signBack', faces={'-y': reg, '+y': reg})
            if lod == 0:
                for zz in (z0 + .5, z1 - .8): B.box(hx, pos - .06, zz, hx + out0, pos + .06, zz + .12, side='metal', top='metal')
        elif axis == '-x':
            B.box(-hx - out0 - depth, pos - th / 2, z0, -hx - out0, pos + th / 2, z1, side='signBack', top='signBack', faces={'-y': reg, '+y': reg})
            if lod == 0:
                for zz in (z0 + .5, z1 - .8): B.box(-hx - out0, pos - .06, zz, -hx, pos + .06, zz + .12, side='metal', top='metal')
        elif axis == '+y':
            B.box(pos - th / 2, hy + out0, z0, pos + th / 2, hy + out0 + depth, z1, side='signBack', top='signBack', faces={'+x': reg, '-x': reg})
            if lod == 0:
                for zz in (z0 + .5, z1 - .8): B.box(pos - .06, hy, zz, pos + .06, hy + out0, zz + .12, side='metal', top='metal')
    blade('-y', -hx + .4, G + 8, G + 13, 'signA')
    blade('+x', hy - .3, G + 13, G + 18, 'signB')
    blade('-x', -hy + .4, G + 15, G + 20, 'signC')
    z = G + 26
    regs = ['signB', 'signA', 'signC']
    i = 0
    while z + 5 < TOP - 4:  # taller towers get more signs up the shaft
        blade('+y', hx - .3, z, z + 5, regs[i % 3]); z += 21; i += 1

    me = B.finish(f'{name}_LOD{lod}')
    return me, floors


def make_mats():
    img_a = save_img(alb, 'CyberTower_Albedo'); img_e = save_img(emi, 'CyberTower_Emission')
    mats = []
    for nm, cut in (('M_CyberTower', False), ('M_CyberTower_Cutout', True)):
        m = bpy.data.materials.get(nm) or bpy.data.materials.new(nm); m.use_nodes = True
        nt = m.node_tree; b = nt.nodes['Principled BSDF']
        ta = nt.nodes.new('ShaderNodeTexImage'); ta.image = img_a; ta.interpolation = 'Closest'
        te = nt.nodes.new('ShaderNodeTexImage'); te.image = img_e; te.interpolation = 'Closest'
        nt.links.new(ta.outputs['Color'], b.inputs['Base Color'])
        nt.links.new(te.outputs['Color'], b.inputs['Emission Color'])
        b.inputs['Emission Strength'].default_value = 1.6
        if cut: nt.links.new(ta.outputs['Alpha'], b.inputs['Alpha'])
        mats.append(m)
    return mats


for o in list(bpy.data.objects): bpy.data.objects.remove(o)
mats = make_mats()
report = {}
for name, (W, H, D) in TARGETS.items():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    objs = []
    for lod in range(3):
        me, floors = build_tower(name, W, H, D, lod, seed=hash(name) & 0xffff if False else sum(map(ord, name)))
        for m in mats: me.materials.append(m)
        ob = bpy.data.objects.new(f'LOD{lod}', me)
        bpy.context.scene.collection.objects.link(ob); objs.append(ob)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objs: ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT_V, f'CyberTower_{name}.fbx'), use_selection=True,
                             apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, mesh_smooth_type='FACE', use_triangles=True,
                             path_mode='STRIP', embed_textures=False, use_mesh_modifiers=False)
    tri = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs]
    dims = [round(v, 1) for v in objs[0].dimensions]
    report[name] = {'floors': floors, 'tris': tri, 'dims_blender': dims}
    print(f'### {name}: floors={floors} tris={tri} dims={dims}')
json.dump(report, open(os.path.join(OUT_V, 'variants_report.json'), 'w'), indent=1)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_V, 'CyberTower_variants.blend'))
print('### DONE')
