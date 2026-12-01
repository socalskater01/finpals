import bpy, math, os, json
from math import sin,cos,pi
from mathutils import Vector
OUT=r'C:\Users\User\pocketfish\ArtSource\SaffronGoldfish'
ASSET=r'C:\Users\User\pocketfish\Assets\Art\SaffronGoldfish'
scene=bpy.context.scene;rig=bpy.data.objects['Saffron_Rig'];rig.animation_data_create()
clips=[('Idle',90,.065,1),('Swim',48,.18,1),('FastSwim',30,.32,2),('EatNibble',60,.06,1),('StartledDart',36,.43,2),('Rest',120,.024,1),('Turn',60,.19,1)]
actions=[]
def smooth(t):return t*t*(3-2*t)
for name,duration,amp,cycles in clips:
 action=bpy.data.actions.new('SAF_'+name);action.use_fake_user=True;rig.animation_data.action=action
 for frame in range(1,duration+2):
  t=(frame-1)/duration;p=2*pi*t*cycles
  for bone in rig.pose.bones:
   bone.rotation_mode='XYZ';bone.rotation_euler=(0,0,0);bone.location=(0,0,0);bone.scale=(1,1,1)
  for bone,factor,lag in [('spine_front',.15,0),('spine_back',.40,.65),('tail_01',.78,1.1),('tail_02',1.05,1.65),('tail_tip',.65,2.25)]:
   rig.pose.bones[bone].rotation_euler.z=amp*factor*sin(p-lag)
  rig.pose.bones['head'].rotation_euler.z=-amp*.075*sin(p)
  finamp=.075 if name=='Rest' else (.18 if name=='Idle' else .13)
  for side,sgn in [('L',1),('R',-1)]:
   rig.pose.bones['fin_'+side].rotation_euler.y=sgn*(.12+finamp*sin(p+.30))
   rig.pose.bones['fin_'+side+'_tip'].rotation_euler.y=sgn*.18*sin(p-.6)
  rig.pose.bones['dorsal'].rotation_euler.y=.045*sin(p-.4)
  rig.pose.bones['dorsal_tip'].rotation_euler.y=.10*sin(p-1.0)
  rig.pose.bones['anal'].rotation_euler.y=.04*sin(p-.65)
  rig.pose.bones['anal_tip'].rotation_euler.y=.09*sin(p-1.15)
  rig.pose.bones['root'].location.y=.018*sin(p)
  # Short asymmetric blink; breathing continues through the blink.
  blink=max(0,1-abs(t-.72)/.035)**2 if name in ['Idle','Rest','EatNibble'] else 0
  for side in ['L','R']:
   rig.pose.bones['eye_'+side].scale.z=(.68 if name=='Rest' else 1)*(1-.94*blink)
  if name=='EatNibble':
   bite=max(0,sin(p*3))**2
   rig.pose.bones['jaw'].rotation_euler.x=.30*bite
   rig.pose.bones['jaw'].location.z=-.045*bite
   rig.pose.bones['head'].rotation_euler.x=.065*sin(p*3)
  elif name=='StartledDart':
   burst=sin(pi*t)**2
   rig.pose.bones['spine_back'].rotation_euler.z+=.30*sin(p)*burst
   rig.pose.bones['head'].rotation_euler.x=-.10*burst
   rig.pose.bones['dorsal'].rotation_euler.x=.14*burst
   for side in ['L','R']:rig.pose.bones['eye_'+side].scale=(1+.08*burst,1,1+.08*burst)
  elif name=='Turn':
   rig.pose.bones['root'].rotation_euler.y=pi*smooth(t)
   rig.pose.bones['spine_back'].rotation_euler.z+=.32*sin(pi*t)
   rig.pose.bones['head'].rotation_euler.z-=.12*sin(pi*t)
  elif name=='Rest':rig.pose.bones['root'].rotation_euler.x=.04
  for bone in rig.pose.bones:
   for channel in ['rotation_euler','location','scale']:bone.keyframe_insert(channel,frame=frame,group=bone.name)
 action['Loop']=name in ['Idle','Swim','FastSwim','EatNibble','Rest'];actions.append((name,action))

# Export only the new character's actions, never the archived first-study actions.
rig.animation_data.action=None
track=rig.animation_data.nla_tracks.new();track.name='Saffron export clips'
offset=1
for name,action in actions:
 strip=track.strips.new(name,offset,action);strip.name=name
 offset+=int(action.frame_range[1]-action.frame_range[0])+15
for o in bpy.context.selected_objects:o.select_set(False)
for o in bpy.data.collections['SAFFRON • Character'].objects:o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=os.path.join(ASSET,'Saffron_Goldfish.fbx'),use_selection=True,object_types={'MESH','ARMATURE'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_simplify_factor=0,use_triangles=True,axis_forward='-Z',axis_up='Y')
track.mute=True;rig.animation_data.action=dict(actions)['Idle'];scene.frame_start=1;scene.frame_end=91;scene.frame_set(1)
report={'bones':len(rig.data.bones),'clips':{},'meshes':0,'triangles':0}
for o in bpy.data.collections['SAFFRON • Character'].objects:
 if o.type!='MESH':continue
 report['meshes']+=1;report['triangles']+=sum(len(p.vertices)-2 for p in o.data.polygons)
 assert all(p.use_smooth for p in o.data.polygons),o.name
 for v in o.data.vertices:assert abs(sum(g.weight for g in v.groups)-1)<.0001,(o.name,v.index)
for name,action in actions:
 rig.animation_data.action=action;start,end=map(int,action.frame_range);matrices=[]
 for f in [start,(start+end)//2,end]:
  scene.frame_set(f);dg=bpy.context.evaluated_depsgraph_get()
  matrices.append([b.matrix.copy() for b in rig.pose.bones])
  for o in bpy.data.collections['SAFFRON • Character'].objects:
   if o.type=='MESH':
    eo=o.evaluated_get(dg);me=eo.to_mesh()
    assert all(math.isfinite(c) for v in me.vertices for c in v.co),name
    eo.to_mesh_clear()
 error=max(abs(a[r][c]-b[r][c]) for a,b in zip(matrices[0],matrices[-1]) for r in range(4) for c in range(4))
 if action['Loop']:assert error<.0001,(name,error)
 report['clips'][name]={'frames':[start,end],'loop':bool(action['Loop']),'endpoint_matrix_error':error}
rig.animation_data.action=dict(actions)['Idle'];scene.frame_set(1)
json.dump(report,open(os.path.join(OUT,'BlenderValidation.json'),'w'),indent=2)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'Saffron_Goldfish.blend'))
scene.render.filepath=os.path.join(OUT,'Saffron_Preview.png');bpy.ops.render.render(write_still=True)
print(json.dumps(report))
