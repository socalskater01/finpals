"""Original smooth goldfish character, authored in live Blender through MCP."""
import bpy, bmesh, math, os, json
from mathutils import Vector
from math import sin, cos, pi

OUT=r'C:\Users\User\pocketfish\ArtSource\SaffronGoldfish'
ASSET=r'C:\Users\User\pocketfish\Assets\Art\SaffronGoldfish'
os.makedirs(OUT,exist_ok=True); os.makedirs(ASSET,exist_ok=True)
if bpy.data.scenes.get('Saffron • Smooth Graphic Goldfish'):
    raise RuntimeError('Saffron already exists: edit the existing scene rather than rebuilding over it.')
scene=bpy.data.scenes.new('Saffron • Smooth Graphic Goldfish'); bpy.context.window.scene=scene
scene.render.engine='BLENDER_EEVEE'; scene.render.fps=30
scene.render.resolution_x=1500; scene.render.resolution_y=1100; scene.render.resolution_percentage=100
scene.view_settings.view_transform='Standard'; scene.render.film_transparent=True
scene.world=bpy.data.worlds.new('Saffron Studio'); scene.world.color=(.025,.04,.065)
collection=bpy.data.collections.new('SAFFRON • Character'); scene.collection.children.link(collection)

def enum_set(obj,prop,value):
    valid=[i.identifier for i in obj.bl_rna.properties[prop].enum_items]
    if value not in valid: raise ValueError((prop,value,valid))
    setattr(obj,prop,value)

# Self-contained graphic material construction.
def graphic(name, palette, rim=.65):
    m=bpy.data.materials.new(name); m.diffuse_color=palette[2]; m.use_nodes=True
    nt=m.node_tree; nt.nodes.clear()
    def node(kind,label,x,y):
        n=nt.nodes.new(kind); n.label=label; n.location=(x,y); return n
    g=node('ShaderNodeNewGeometry','Flat face normals',-850,280)
    d=node('ShaderNodeVectorMath','Art-directed key • editable direction',-620,280)
    d.operation='DOT_PRODUCT'; d.inputs[1].default_value=Vector((.25,-.55,.8)).normalized()
    nt.links.new(g.outputs['Normal'],d.inputs[0])
    r=node('ShaderNodeValToRGB','Four graphic lighting bands',-380,300)
    enum_set(r.color_ramp,'interpolation','CONSTANT')
    r.color_ramp.elements.remove(r.color_ramp.elements[1])
    for i,(pos,col) in enumerate(zip([0,.16,.48,.93],palette)):
        e=r.color_ramp.elements[0] if i==0 else r.color_ramp.elements.new(pos)
        e.position=pos; e.color=col
    nt.links.new(d.outputs['Value'],r.inputs[0])
    f=node('ShaderNodeLayerWeight','Silhouette facing',-820,-100)
    power=node('ShaderNodeMath','Narrow graphic rim',-600,-100); power.operation='POWER'; power.inputs[1].default_value=5
    nt.links.new(f.outputs['Facing'],power.inputs[0])
    strength=node('ShaderNodeMath','RIM AMOUNT • 0 disables accents',-390,-100); strength.operation='MULTIPLY'; strength.inputs[1].default_value=rim
    strength.name='Rim Amount'; nt.links.new(power.outputs[0],strength.inputs[0])
    split=node('ShaderNodeVectorMath','Split cyan / magenta by normal',-620,-340); split.operation='DOT_PRODUCT'; split.inputs[1].default_value=(0,0,1)
    nt.links.new(g.outputs['Normal'],split.inputs[0])
    greater=node('ShaderNodeMath','Upper / lower edges',-390,-340); greater.operation='GREATER_THAN'; greater.inputs[1].default_value=0
    nt.links.new(split.outputs['Value'],greater.inputs[0])
    colors=node('ShaderNodeMixRGB','Magenta / Cyan',-160,-210); colors.blend_type='MIX'; colors.inputs[1].default_value=(.95,.025,.45,1); colors.inputs[2].default_value=(.06,.95,1,1)
    nt.links.new(greater.outputs[0],colors.inputs[0])
    mix=node('ShaderNodeMixRGB','Rim over graphic color',70,240); mix.blend_type='MIX'
    nt.links.new(strength.outputs[0],mix.inputs[0]); nt.links.new(r.outputs[0],mix.inputs[1]); nt.links.new(colors.outputs[0],mix.inputs[2])
    em=node('ShaderNodeEmission','Stable illustrated color',290,240); nt.links.new(mix.outputs[0],em.inputs[0])
    out=node('ShaderNodeOutputMaterial','Surface',500,240); nt.links.new(em.outputs[0],out.inputs[0])
    m['Notes']='Four-band normal lighting; Rim Amount node controls optional accents. Unity counterpart: Pocketfish/Graphic Goldfish.'
    return m

palettes={
 'SAF_Orange':[(.25,.028,.045,1),(.78,.105,.025,1),(1,.35,.045,1),(1,.78,.32,1)],
 'SAF_Belly':[(.38,.12,.085,1),(.91,.39,.13,1),(1,.73,.34,1),(1,.96,.73,1)],
 'SAF_Fin':[(.23,.028,.068,1),(.75,.095,.035,1),(1,.30,.065,1),(1,.68,.28,1)],
 'SAF_FinGold':[(.37,.072,.055,1),(.92,.26,.07,1),(1,.61,.15,1),(1,.90,.51,1)],
 'SAF_Iris':[(.015,.074,.087,1),(.025,.30,.32,1),(.05,.62,.61,1),(.44,.91,.76,1)]}
materials={}
for name,palette in palettes.items():
    mat=graphic(name,palette,.18 if name!='SAF_Iris' else .05)
    for n in mat.node_tree.nodes:
        if n.type=='VALTORGB':
            for e,p in zip(n.color_ramp.elements,[0,.08,.40,.91]): e.position=p
        if n.type=='NEW_GEOMETRY': n.label='Smooth surface normals'
        if n.type=='MATH' and n.operation=='POWER': n.inputs[1].default_value=7
    materials[name]=mat

def flat(name,color):
    mat=bpy.data.materials.new(name); mat.diffuse_color=(*color,1); mat.use_nodes=True
    nt=mat.node_tree; nt.nodes.clear(); e=nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(*color,1)
    out=nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0],out.inputs[0]); materials[name]=mat
    return mat
flat('SAF_Ink',(.016,.028,.039)); flat('SAF_Crease',(.28,.053,.038)); flat('SAF_EyeWhite',(1,.94,.78)); flat('SAF_Glint',(1,1,1))
meshes=[]; bindings={}

def make_mesh(name,verts,faces,mat,binding):
    me=bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.update()
    o=bpy.data.objects.new(name,me); collection.objects.link(o); me.materials.append(materials[mat])
    bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth=True
    meshes.append(o); bindings[o.name]=binding; return o

def uv_ellipsoid(name,center,radii,mat,binding='head',segments=32,rings=16):
    v=[]; f=[]
    for k in range(1,rings):
        lat=pi*k/rings
        for j in range(segments):
            a=2*pi*j/segments
            v.append((center[0]+radii[0]*sin(lat)*cos(a),center[1]+radii[1]*sin(lat)*sin(a),center[2]+radii[2]*cos(lat)))
    for k in range(rings-2):
        for j in range(segments):
            a=k*segments+j; b=k*segments+(j+1)%segments
            f.append((a,b,b+segments,a+segments))
    top=len(v); v.append((center[0],center[1],center[2]+radii[2])); bottom=len(v); v.append((center[0],center[1],center[2]-radii[2]))
    for j in range(segments):
        f.append((top,j,(j+1)%segments)); a=(rings-2)*segments+j; b=(rings-2)*segments+(j+1)%segments; f.append((bottom,b,a))
    return make_mesh(name,v,f,mat,binding)

def smoothstep(a,b,x):
    t=max(0,min(1,(x-a)/(b-a))); return t*t*(3-2*t)

def body_weights(co):
    x=co.x
    if x>.42: return {'head':1}
    if x>-.15:
        t=smoothstep(-.15,.42,x); return {'head':t,'spine_front':1-t}
    if x>-.72:
        t=smoothstep(-.72,-.15,x); return {'spine_front':t,'spine_back':1-t}
    t=smoothstep(-1.18,-.72,x); return {'spine_back':t,'tail_01':1-t}

def tail_weights(co):
    x=-co.x
    if x<1.52:
        t=smoothstep(1.08,1.52,x); return {'tail_01':1-t,'tail_02':t}
    t=smoothstep(1.55,2.16,x); return {'tail_02':1-t,'tail_tip':t}

# Analytic pear silhouette: rounded forehead and belly, slender caudal peduncle.
profile=[(-1.23,.05,.08,-.015),(-1.1,.12,.17,0),(-.90,.22,.31,.005),(-.65,.37,.48,0),(-.32,.49,.64,.015),(.02,.54,.71,.025),(.34,.52,.72,.06),(.61,.44,.64,.075),(.83,.34,.46,.06),(1.0,.23,.28,-.005),(1.12,.13,.16,-.035),(1.18,.04,.06,-.04)]
def catmull(p0,p1,p2,p3,t):
    return .5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t)
samples=[]
for k in range(len(profile)-1):
    for j in range(3):
        samples.append([catmull(profile[max(0,k-1)][d],profile[k][d],profile[k+1][d],profile[min(len(profile)-1,k+2)][d],j/3) for d in range(4)])
samples.append(profile[-1]); N=48; verts=[]; faces=[]
for x,ry,rz,z0 in samples:
    for j in range(N):
        a=2*pi*j/N; verts.append((x,ry*cos(a),z0+rz*sin(a)))
for k in range(len(samples)-1):
    for j in range(N):
        a=k*N+j; b=k*N+(j+1)%N; faces.append((a,b,b+N,a+N))
back=len(verts); verts.append((-1.26,0,-.015)); front=len(verts); verts.append((1.195,0,-.04))
for j in range(N): faces.extend([(back,(j+1)%N,j),(front,(len(samples)-1)*N+j,(len(samples)-1)*N+(j+1)%N)])
body=make_mesh('Saffron_Body',verts,faces,'SAF_Orange',body_weights)
body.data.materials.append(materials['SAF_Belly'])
for p in body.data.polygons:
    center=sum((body.data.vertices[i].co for i in p.vertices),Vector())/len(p.vertices)
    if center.z<-.39 and center.x>-.72: p.material_index=1

def bezier(a,b,c,d,t): return Vector(a)*(1-t)**3+Vector(b)*3*t*(1-t)**2+Vector(c)*3*t*t*(1-t)+Vector(d)*t**3

def tube(name,points,radius,mat,binding,sides=6):
    verts=[];faces=[]
    for i,p in enumerate(points):
        p=Vector(p); tangent=Vector(points[min(i+1,len(points)-1)])-Vector(points[max(0,i-1)])
        tangent.normalize(); axis=tangent.cross(Vector((0,1,0)))
        if axis.length<.01: axis=tangent.cross(Vector((0,0,1)))
        axis.normalize(); other=tangent.cross(axis).normalized()
        r=radius*(.45+.55*sin(pi*(i+.3)/(len(points)-.4)))
        for j in range(sides): verts.append(p+r*(axis*cos(2*pi*j/sides)+other*sin(2*pi*j/sides)))
    for i in range(len(points)-1):
        for j in range(sides):
            a=i*sides+j;b=i*sides+(j+1)%sides;faces.append((a,b,b+sides,a+sides))
    faces.append(tuple(reversed(range(sides)))); faces.append(tuple((len(points)-1)*sides+j for j in range(sides)))
    return make_mesh(name,verts,faces,mat,binding)

# Fin surface: rounded fan with a slightly inflated membrane and graceful scalloped edge.
def fan(name,root_curve,edge_curve,binding,nu=30,nv=9,thickness=.028,ribs=7):
    verts=[];faces=[]
    def surface(u,v,sign):
        p=root_curve(u).lerp(edge_curve(u),v)
        p.y+=sign*(thickness*(.65+.35*sin(pi*v))*(.35+.65*sin(pi*u)))
        return p
    for sign in [-1,1]:
        for j in range(nv+1):
            for i in range(nu+1): verts.append(surface(i/nu,j/nv,sign))
    size=(nu+1)*(nv+1)
    for layer in range(2):
        for j in range(nv):
            for i in range(nu):
                a=layer*size+j*(nu+1)+i; faces.append((a,a+1,a+nu+2,a+nu+1))
    border=list(range(nu+1))+[j*(nu+1)+nu for j in range(1,nv+1)]+[nv*(nu+1)+i for i in range(nu-1,-1,-1)]+[j*(nu+1) for j in range(nv-1,0,-1)]
    for i,a in enumerate(border):
        b=border[(i+1)%len(border)];faces.append((a,b,b+size,a+size))
    o=make_mesh(name,verts,faces,'SAF_Fin',binding)
    o.data.materials.append(materials['SAF_FinGold'])
    for p in o.data.polygons:
        # A narrow honey-colored margin reads as a painted fin edge.
        if p.index <2*nu*nv and p.index%(nu*nv)>=(nv-1)*nu: p.material_index=1
    for side in [-1,1]:
        for r in range(1,ribs+1):
            u=r/(ribs+1)
            points=[surface(u,.12+.80*j/11,side)+Vector((0,side*.008,0)) for j in range(12)]
            tube(name+'_Ray_'+str(side)+'_'+str(r),points,.008,'SAF_FinGold',binding,4)
    return o

def tail_edge(u):
    # Unequal upper/lower lobes make an original, flowing fancy-goldfish tail.
    if u<.5:
        t=u*2
        return bezier((-2.04,0,.76),(-2.40,.025,.93),(-2.29,.04,.25),(-1.94,0,0),t)
    return bezier((-1.94,0,0),(-2.18,-.04,-.30),(-2.49,-.015,-.85),(-2.08,0,-.74),(u-.5)*2)
fan('Saffron_FanTail',lambda u:Vector((-1.16,0,.13*(1-2*u))),tail_edge,tail_weights,nu=36,nv=12,ribs=9)

def fin_weights(root,tip,origin,direction,length):
    origin=Vector(origin); direction=Vector(direction).normalized()
    def weights(co):
        t=smoothstep(.05,length,(co-origin).dot(direction));return {root:1-t,tip:t}
    return weights
dorsal_bind=fin_weights('dorsal','dorsal_tip',(-.2,0,.58),(-.35,0,.8),.65)
fan('Saffron_Dorsal',lambda u:Vector((-.79+1.17*u,0,.36+.36*sin(pi*u*.85))),lambda u:bezier((-.84,0,.40),(-.93,0,1.53),(.29,0,1.18),(.39,0,.62),u),dorsal_bind,nu=26,nv=8,ribs=5)
anal_bind=fin_weights('anal','anal_tip',(-.53,0,-.40),(-.4,0,-.65),.44)
fan('Saffron_Anal',lambda u:Vector((-.78+.57*u,0,-.32-.28*sin(pi*u))),lambda u:bezier((-.85,0,-.35),(-1.20,0,-1.0),(-.27,0,-.86),(-.22,0,-.58),u),anal_bind,nu=18,nv=6,ribs=3)
for side,sgn in [('L',-1),('R',1)]:
    bind=fin_weights('fin_'+side,'fin_'+side+'_tip',(.29,sgn*.44,-.16),(-.5,sgn*.5,-.55),.66)
    fan('Saffron_Pectoral_'+side,lambda u,s=sgn:Vector((.34-.13*u,s*.47,-.13-.13*u)),lambda u,s=sgn:bezier((.26,s*.53,-.20),(-.20,s*1.00,-.47),(-.54,s*.81,-.85),(.18,s*.51,-.29),u),bind,nu=22,nv=8,thickness=.021,ribs=4)

# Face: inset warm eye rims, teal irises, deep pupils and two designed catchlights.
for side,s in [('L',-1),('R',1)]:
    eye='eye_'+side
    uv_ellipsoid('Saffron_EyeSocket_'+side,(.67,s*.376,.24),(.306,.193,.332),'SAF_Orange','head')
    uv_ellipsoid('Saffron_EyeWhite_'+side,(.69,s*.438,.255),(.255,.153,.285),'SAF_EyeWhite',eye)
    uv_ellipsoid('Saffron_Iris_'+side,(.764,s*.566,.257),(.145,.045,.183),'SAF_Iris',eye,32,14)
    uv_ellipsoid('Saffron_Pupil_'+side,(.79,s*.604,.26),(.081,.022,.127),'SAF_Ink',eye,28,14)
    uv_ellipsoid('Saffron_Catchlight_'+side,(.815,s*.625,.321),(.038,.013,.043),'SAF_Glint',eye,20,10)
    uv_ellipsoid('Saffron_CatchlightSmall_'+side,(.756,s*.624,.207),(.014,.009,.016),'SAF_Glint',eye,12,8)
    # Rounded upper lid and a fine copper gill crease.
    brow=[(.67+.272*cos(a),s*(.45+.085*sin(a)),.25+.293*sin(a)) for a in [pi*.10+pi*.80*j/20 for j in range(21)]]
    tube('Saffron_UpperLid_'+side,brow,.023,'SAF_Orange','head',8)
    gill=[(.25-.10*sin(pi*j/20),s*(.508-.067*abs(2*j/20-1)),.23-.53*j/20) for j in range(21)]
    tube('Saffron_Gill_'+side,gill,.011,'SAF_Crease','head',5)
    smile=[(1.12-.31*t,s*(.102+.205*t),-.117+.085*t*t) for t in [j/18 for j in range(19)]]
    tube('Saffron_Smile_'+side,smile,.013,'SAF_Crease','jaw',6)

uv_ellipsoid('Saffron_Mouth',(1.169,0,-.105),(.036,.118,.062),'SAF_Ink','jaw',24,12)
uv_ellipsoid('Saffron_LowerLip',(1.171,0,-.161),(.061,.126,.035),'SAF_FinGold','jaw',28,12)
uv_ellipsoid('Saffron_UpperLip',(1.173,0,-.046),(.056,.116,.022),'SAF_Orange','head',28,10)

# Rig with flexible fin tips, three-stage tail, independent eyes and jaw.
arm=bpy.data.armatures.new('Saffron_Skeleton');rig=bpy.data.objects.new('Saffron_Rig',arm);collection.objects.link(rig)
for o in bpy.context.selected_objects:o.select_set(False)
rig.select_set(True);bpy.context.view_layer.objects.active=rig;rig.show_in_front=True
enum_set(rig,'display_type','WIRE');bpy.ops.object.mode_set(mode='EDIT')
spec=[('root',(0,0,-1.1),(0,0,-.8),None),('spine_front',(.40,0,0),(-.1,0,0),'root'),('spine_back',(-.1,0,0),(-.8,0,0),'spine_front'),('head',(.40,0,0),(1.03,0,0),'spine_front'),('tail_01',(-.8,0,0),(-1.23,0,0),'spine_back'),('tail_02',(-1.23,0,0),(-1.75,0,0),'tail_01'),('tail_tip',(-1.75,0,0),(-2.24,0,0),'tail_02'),('dorsal',(-.12,0,.58),(-.30,0,.9),'spine_back'),('dorsal_tip',(-.30,0,.9),(-.43,0,1.17),'dorsal'),('anal',(-.50,0,-.40),(-.65,0,-.66),'spine_back'),('anal_tip',(-.65,0,-.66),(-.82,0,-.87),'anal'),('jaw',(1.0,0,-.08),(1.21,0,-.10),'head')]
for side,s in [('L',-1),('R',1)]:
    spec.extend([('fin_'+side,(.30,s*.44,-.15),(-.03,s*.65,-.4),'spine_front'),('fin_'+side+'_tip',(-.03,s*.65,-.4),(-.32,s*.84,-.65),'fin_'+side),('eye_'+side,(.69,s*.44,.255),(.69,s*.61,.255),'head')])
for name,h,t,parent in spec:
    b=arm.edit_bones.new(name);b.head=h;b.tail=t
    if parent:b.parent=arm.edit_bones[parent]
bpy.ops.object.mode_set(mode='OBJECT')
for o in meshes:
    o.parent=rig;mod=o.modifiers.new('Saffron Skin','ARMATURE');mod.object=rig
    bind=bindings[o.name];groups={}
    for v in o.data.vertices:
        weights=bind(v.co) if callable(bind) else {bind:1}
        for name,w in weights.items():
            if w<.000001:continue
            if name not in groups:groups[name]=o.vertex_groups.new(name=name)
            groups[name].add([v.index],w,'REPLACE')
    o['design']='Original Saffron goldfish • smooth sculpted silhouette and graphic bands'

# Merge by material: preserve weights while reducing renderer count.
for mat in materials.values():
    # Body includes its belly slot; leave it separate to preserve material assignment.
    batch=[o for o in list(collection.objects) if o.type=='MESH' and len(o.data.materials)==1 and o.data.materials[0]==mat]
    if len(batch)<2:continue
    for o in bpy.context.selected_objects:o.select_set(False)
    for o in batch:o.select_set(True)
    bpy.context.view_layer.objects.active=batch[0];bpy.ops.object.join();batch[0].name='Saffron_'+mat.name.replace('SAF_','')

camdata=bpy.data.cameras.new('Saffron Camera');cam=bpy.data.objects.new('Saffron Camera',camdata);scene.collection.objects.link(cam)
cam.location=(2.55,-9.0,1.55);cam.rotation_euler=(Vector((-.38,0,.04))-cam.location).to_track_quat('-Z','Y').to_euler();camdata.type='ORTHO';camdata.ortho_scale=4.4;scene.camera=cam
scene.render.filepath=os.path.join(OUT,'Saffron_Preview.png')
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.region_3d.view_perspective='CAMERA';area.spaces.active.region_3d.view_camera_zoom=8
        enum_set(area.spaces.active.shading,'type','MATERIAL');area.spaces.active.overlay.show_overlays=False
for o in bpy.context.selected_objects:o.select_set(False)
rig.select_set(True);bpy.context.view_layer.objects.active=rig
json.dump({'palettes':palettes,'solid':{'SAF_Ink':[.016,.028,.039,1],'SAF_Crease':[.28,.053,.038,1],'SAF_EyeWhite':[1,.94,.78,1],'SAF_Glint':[1,1,1,1]}},open(os.path.join(OUT,'palette.json'),'w'),indent=2)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'Saffron_Goldfish.blend'))
bpy.ops.render.render(write_still=True)
print('Saffron created',len(arm.bones),'bones',sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in collection.objects if o.type=='MESH'),'triangles')
