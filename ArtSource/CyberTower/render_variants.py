# Preview: lines up LOD0 of every variant from variants/CyberTower_variants.blend (FBX re-import)
import bpy, os, math, glob
HERE = os.path.dirname(os.path.abspath(__file__)); V = os.path.join(HERE, 'variants')
bpy.ops.wm.read_factory_settings(use_empty=True)
x = 0
for f in sorted(glob.glob(os.path.join(V, 'CyberTower_*.fbx'))):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=f)
    for o in set(bpy.data.objects) - before:
        if o.name.startswith('LOD0'): o.location.x = x
        else: o.hide_render = True
    x += 40
# FBX had stripped texture paths: relink images
for img in bpy.data.images:
    base = 'CyberTower_Emission.png' if 'Emission' in img.name else 'CyberTower_Albedo.png'
    img.filepath = os.path.join(HERE, base); img.reload()
for m in bpy.data.materials:
    if m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == 'TEX_IMAGE': n.interpolation = 'Closest'
            if n.type == 'BSDF_PRINCIPLED': n.inputs['Emission Strength'].default_value = 1.6
sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'
sc.render.resolution_x, sc.render.resolution_y = 1800, 800; sc.view_settings.view_transform = 'Standard'
w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs['Color'].default_value = (.012, .012, .016, 1)
ld = bpy.data.lights.new('S', 'SUN'); ld.energy = 3; lo = bpy.data.objects.new('S', ld); lo.rotation_euler = (math.radians(55), 0, math.radians(-35)); sc.collection.objects.link(lo)
cd = bpy.data.cameras.new('C'); cd.type = 'ORTHO'; cd.ortho_scale = 300
cam = bpy.data.objects.new('C', cd); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (120 + 160, -260, 140); cam.rotation_euler = (math.radians(80), 0, math.radians(32))
sc.render.filepath = os.path.join(V, 'preview_variants.png'); bpy.ops.render.render(write_still=True)
