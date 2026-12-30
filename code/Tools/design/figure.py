# 持ち物の画面の見本に使う、着替えた生存者の全身。 blender -b -P figure.py -- 質 高さ 出力の頭 角度,角度
import sys,os,math
SRC='/path/to/Vargsund/Tools/design/items.py'; __file__=SRC
args=sys.argv[sys.argv.index('--')+1:]; sys.argv=sys.argv[:sys.argv.index('--')]
code=open(SRC).read(); exec(code[:code.index('# 光：')])
SP,HH,OUTP=int(args[0]),int(args[1]),args[2]; ANG=[float(v) for v in args[3].split(',')]
D=ROOT+'/Assets/_Project/Art/Characters/'
def col(n): c=bpy.data.collections.new(n); S.collection.children.link(c); return c
CUR=col('man'); b=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=D+'SurvivorM/SurvivorM.fbx'); new=[o for o in bpy.data.objects if o not in b]; arm=next(o for o in new if o.type=='ARMATURE')
for o in new:
    if 'LOD1' in o.name or 'LOD2' in o.name: bpy.data.objects.remove(o)
b=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=D+'Animations/Idle.fbx'); an=[o for o in bpy.data.objects if o not in b]; act=next(o for o in an if o.type=='ARMATURE').animation_data.action
arm.animation_data_create(); arm.animation_data.action=act; arm.animation_data.action_slot=act.slots[0]; [bpy.data.objects.remove(o) for o in an]; S.frame_set(40)
for part in('Body','Head'):
    m=bpy.data.materials['SurvivorM_'+part]; m.use_nodes=True; nt=m.node_tree; nt.nodes.clear(); L=nt.links.new; bs=nt.nodes.new('ShaderNodeBsdfPrincipled'); L(bs.outputs[0],nt.nodes.new('ShaderNodeOutputMaterial').inputs[0]); d=D+f'SurvivorM/SurvivorM_{part}_'
    def im(p,nc=False):
        t=nt.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(p); t.image.alpha_mode='CHANNEL_PACKED'
        if nc: t.image.colorspace_settings.name='Non-Color'
        return t
    c=im(HERE+'/textures/survivor_coat_vest.png' if part=='Body' else d+'Albedo.png'); L(c.outputs[0],bs.inputs[0]); nm=nt.nodes.new('ShaderNodeNormalMap'); L(im(d+'Normal.png',1).outputs[0],nm.inputs[1]); L(nm.outputs[0],bs.inputs['Normal']); i=nt.nodes.new('ShaderNodeInvert'); L(im(d+'Mask.png',1).outputs[1],i.inputs[1]); L(i.outputs[0],bs.inputs['Roughness'])
bpy.context.view_layer.update()
def rot(n,a,ax):
    pb=arm.pose.bones['Bip01 '+n]; W=arm.matrix_world; m=W@pb.matrix; p=m.translation.copy(); pb.matrix=W.inverted()@Matrix.Translation(p)@Matrix.Rotation(math.radians(a),4,ax)@Matrix.Translation(-p)@m; bpy.context.view_layer.update()
arm.animation_data_clear()
for q,k in(('L',1),('R',-1)): rot(q+' UpperArm',40*k,'Y'); rot(q+' Forearm',-7*k,'Y'); rot(q+' Forearm',-9,'X')
rot('L Thigh',-2,'Y'); rot('R Thigh',2,'Y'); rot('Head',4,'X')
B=lambda n:arm.matrix_world@arm.pose.bones[n].head
for n in('Bip01 Head','Bip01 Neck','Bip01 Spine2','Bip01 R Hand','Bip01 R Finger1','Socket_RHand','Socket_Back','Bip01 L Foot'): print('B',n,[round(v,3) for v in B(n)])
root=bpy.data.objects.new('回す台',None); S.collection.objects.link(root)
def item(fn,s,loc,rot,name=None):
    global CUR
    CUR=col(fn.__name__); fn(); e=bpy.data.objects.new('持つ',None); CUR.objects.link(e)
    for o in CUR.objects:
        if o.parent is None and o!=e: o.parent=e
    e.scale=(s,)*3; e.location=loc; e.rotation_euler=rot; e.parent=root; return e
hd=B('Bip01 Head'); bk=B('Bip01 Spine2'); R=math.radians
#item(wool_cap,1.17,hd+Vector((0,-.012,.066)),(R(4),0,0))
g=item(canvas_bag,.92,bk+Vector((0,.235,-.265)),(0,0,R(180+24)))
g=item(rifle,.98,bk+Vector((.02,.36,.02)),(R(0),R(-52),R(0)))
b=set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=ROOT+'/Tools/design/game/pistol.glb'); pg=[o for o in bpy.data.objects if o not in b and o.parent is None][0]
h=(B('Bip01 R Hand')+B('Bip01 R Finger1'))/2; e=bpy.data.objects.new('拳銃',None); S.collection.objects.link(e); pg.parent=e; e.location=h+Vector((.004,-.035,-.045)); e.rotation_euler=(0,R(78),R(-90)); e.parent=root
arm.parent=root
bpy.context.view_layer.update()
w=bpy.data.worlds.new('w'); S.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.75,.85,1,1); w.node_tree.nodes['Background'].inputs[1].default_value=.30
def area(p,sz,en,c):
    l=bpy.data.lights.new('l','AREA'); l.shape='RECTANGLE'; l.size,l.size_y=sz; l.energy=en; l.color=c; o=bpy.data.objects.new('l',l); o.location=p; o.rotation_euler=(Vector((0,0,1))-Vector(p)).to_track_quat('-Z','Y').to_euler(); S.collection.objects.link(o)
area((-1.8,-2.4,2.9),(1.4,1.4),150,(1,.96,.9)); area((2.4,1.6,1.6),(.4,2.6),130,(.84,.92,1)); area((-2.2,1.8,1.4),(.4,2.6),100,(.9,.95,1)); area((1.6,-3,1.),(1,2),45,(.9,.95,1))
cd=bpy.data.cameras.new('c'); cd.type='PERSP'; cd.lens=95; cam=bpy.data.objects.new('c',cd); S.collection.objects.link(cam); cam.location=(0,-6.2,.96); cam.rotation_euler=(R(90),0,0); S.camera=cam
S.render.engine='CYCLES'; S.cycles.samples=SP; S.cycles.use_denoising=True; S.render.film_transparent=True; S.render.resolution_x=int(HH*.56); S.render.resolution_y=HH; cd.sensor_fit='VERTICAL'; cd.sensor_height=2.04/6.2*95
pr=bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type='METAL'; pr.get_devices(); [setattr(d,'use',True) for d in pr.devices]; S.cycles.device='GPU'
S.view_settings.view_transform='AgX'; S.view_settings.look='AgX - Medium High Contrast'; S.view_settings.exposure=.55; S.render.image_settings.color_mode='RGBA'
from bpy_extras.object_utils import world_to_camera_view as wv
import json
for a in ANG:
    root.rotation_euler=(0,0,R(a)); bpy.context.view_layer.update(); S.render.filepath=f'{OUTP}_{int(a)}.png'; bpy.ops.render.render(write_still=True)
    print('PT',int(a),json.dumps({n:[round(wv(S,cam,B(k)).x,3),round(1-wv(S,cam,B(k)).y,3)] for n,k in dict(head='Bip01 Head',chest='Bip01 Spine2',pelvis='Bip01 Pelvis',lhand='Bip01 L Hand',rhand='Bip01 R Hand',lfore='Bip01 L Forearm',lcalf='Bip01 L Calf',rcalf='Bip01 R Calf',lfoot='Bip01 L Foot',rfoot='Bip01 R Foot',lup='Bip01 L UpperArm',rup='Bip01 R UpperArm').items()}))
