import bpy, math
from mathutils import Vector
body=bpy.data.objects['Saffron_Body']
# A continuous painted chin removes polygon-shaped material boundaries.
bodymat=bpy.data.materials['SAF_Orange'].copy();bodymat.name='SAF_Body'
body.data.materials.clear();body.data.materials.append(bodymat)
for p in body.data.polygons:p.material_index=0
attribute=body.data.color_attributes.new(name='BellyMask',type='FLOAT_COLOR',domain='POINT')
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
for v in body.data.vertices:
 mask=smooth(-.19,-.56,v.co.z)*smooth(-1.0,-.42,v.co.x)
 attribute.data[v.index].color=(mask,mask,mask,1)
nt=bodymat.node_tree
original=next(n for n in nt.nodes if n.type=='VALTORGB')
normaldot=next(n for n in nt.nodes if n.type=='VECT_MATH' and n.operation=='DOT_PRODUCT')
belly=nt.nodes.new('ShaderNodeValToRGB');belly.label='Painted cream chin';belly.location=(-380,560)
belly.color_ramp.interpolation=original.color_ramp.interpolation
belly.color_ramp.elements.remove(belly.color_ramp.elements[-1])
cols=[(.35,.09,.055,1),(.89,.36,.11,1),(1,.74,.35,1),(1,.96,.73,1)]
for i,(p,col) in enumerate(zip([0,.08,.40,.91],cols)):
 e=belly.color_ramp.elements[0] if i==0 else belly.color_ramp.elements.new(p);e.position=p;e.color=col
nt.links.new(normaldot.outputs['Value'],belly.inputs[0])
mask=nt.nodes.new('ShaderNodeVertexColor');mask.layer_name='BellyMask';mask.label='Paint mask follows deformation';mask.location=(-380,800)
mix=nt.nodes.new('ShaderNodeMixRGB');mix.label='Continuous cream chin';mix.location=(-40,470)
for link in list(original.outputs[0].links):nt.links.new(mix.outputs[0],link.to_socket)
nt.links.new(original.outputs[0],mix.inputs[1]);nt.links.new(belly.outputs[0],mix.inputs[2]);nt.links.new(mask.outputs[0],mix.inputs[0])
sub=body.modifiers.new('Rounded silhouette refinement','SUBSURF');sub.levels=1;sub.render_levels=1
bpy.context.view_layer.objects.active=body
bpy.ops.object.modifier_apply(modifier=sub.name)

# Bring the default mouth almost closed and reveal a small curved smile on each cheek.
ink=bpy.data.objects['Saffron_Ink'];gold=bpy.data.objects['Saffron_FinGold'];orange=bpy.data.objects['Saffron_Orange'];crease=bpy.data.objects['Saffron_Crease']
for o in [ink,gold,orange]:
 for v in o.data.vertices:
  if v.co.x>1.10 and abs(v.co.y)<.17 and -.21<v.co.z<-.015:
   v.co.z=-.09+(v.co.z+.09)*.46
for v in crease.data.vertices:
 if v.co.x>.77:
  t=max(0,min(1,(1.12-v.co.x)/.31));v.co.y += (.15*t)*(1 if v.co.y>0 else -1)
cam=bpy.context.scene.camera;cam.location=(1.75,-9,1.2);cam.rotation_euler=(Vector((-.38,0,.04))-cam.location).to_track_quat('-Z','Y').to_euler()
bpy.context.scene.render.filepath=r'C:\Users\User\pocketfish\ArtSource\SaffronGoldfish\Saffron_Preview.png'
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
bpy.ops.render.render(write_still=True)
