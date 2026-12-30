# 世界に落ちている品物の軽い形を作る。
#  1) 焼く:   Blender -b -P loot.py -- bake <品物の名前...>    → loot/<名前>.npz と画像
#  2) まとめる: Blender -b -P loot.py -- pack（2枚目は pack2）                  → Assets/_Project/Art/Loot/Loot.fbx と共通画像3枚
import bpy,sys,os,math,json
import numpy as np
from mathutils import Matrix,Vector
ARG=sys.argv[sys.argv.index('--')+1:]; ROOT=os.path.dirname(os.path.abspath(__file__)); OUTD=ROOT+'/loot/'; os.makedirs(OUTD,exist_ok=True)
BIG=['rifle','canvas_bag','wool_coat','oilskin','work_vest','thick_trousers','worn_trousers','rubber_boots']      # 共通画像の中で 512。ほかは 256
LAY=['pistol','rifle','bat','hatchet','torch','antibiotic_shot','saline_shot']                                    # 絵では立っている物を寝かせる
LIMIT=dict(rifle=1500,pistol=1100,canvas_bag=1500,wool_coat=1300,oilskin=1300,work_vest=1200,thick_trousers=1000,worn_trousers=1000,rubber_boots=1000,worn_shoes=1000,berries=900,firewood=2200,raw_fish=1000,grilled_fish=1100,baked_potato=600,fishing_line=1500,map=900,compass=1100)
TINY=['pistol_round','rifle_round','water_tablet','matches','fever_pill','antibiotic','fishing_line','bandage','compass','potato']      # 6cm 以下の小物。128 にして4つで1マスに入れ、ほかの品物の細かさを守る

SECOND={'dot_sight':(0,0,512),'scope_4x':(512,0,512),'scope_8x':(0,512,512),'round_762':(512,512,256),'round_45':(768,512,256),'round_357':(512,768,256),'round_556':(768,768,256)}      # 2枚目の共通画像（1024）での場所。shell_12 は形が決まったら足す
GUNS=['pistol','rifle','assault_ak','pistol_45','revolver']      # 銃は、世界の銃の遠い形をそのまま置く
LIMIT.update(fish_can=1000,bean_can=1000,soda_can=1100,water_bottle=1500,charcoal=1500,disinfectant=1100,fever_pill=1200,water_tablet=1000,chocolate=1000,crackers=1000,matches=1300,antibiotic_shot=1000,saline_shot=1000,dot_sight=1800,scope_4x=2600,scope_8x=2600,round_762=900,round_45=900,round_357=900)

def bake(names):
    sys.argv=['x','--','none']; src=open(ROOT+'/items.py').read().split('\ncols={}')[0]; G={'__file__':ROOT+'/items.py','__name__':'items','LOW':True}; exec(compile(src,'items.py','exec'),G)
    S=bpy.context.scene; S.render.engine='CYCLES'; S.cycles.samples=16; S.render.bake.margin=4
    for fn in G['ITEMS']:
        k=fn.__name__
        if k not in names: continue
        C=bpy.data.collections.new(k); S.collection.children.link(C); G['CUR']=C; fn(); bpy.context.view_layer.update(); dg=bpy.context.evaluated_depsgraph_get()
        made=[]
        for o in list(C.all_objects):
            if o.type not in('MESH','CURVE','FONT','SURFACE') or o.hide_render: continue
            me=bpy.data.meshes.new_from_object(o.evaluated_get(dg),depsgraph=dg); 
            if not len(me.polygons): continue
            me.transform(o.matrix_world); 
            if o.matrix_world.determinant()<0: me.flip_normals()
            if me.uv_layers: me.uv_layers[0].name='元'
            q=bpy.data.objects.new(o.name+'_l',me); S.collection.objects.link(q); made.append(q)
        for o in list(C.all_objects): o.hide_render=True; o.hide_set(True)
        for o in bpy.context.view_layer.objects: o.select_set(False)
        for q in made: q.select_set(True)
        bpy.context.view_layer.objects.active=made[0]
        if len(made)>1: bpy.ops.object.join()
        g=bpy.context.view_layer.objects.active; tri=lambda:sum(len(p.vertices)-2 for p in g.data.polygons); n0=tri(); lim=LIMIT.get(k,700)
        if n0>lim: d=g.modifiers.new('d','DECIMATE'); d.ratio=lim/n0; bpy.ops.object.modifier_apply(modifier='d')
        if g.data.uv_layers: g.data.uv_layers[0].active_render=True
        a=g.data.uv_layers.new(name='共通'); g.data.uv_layers.active=a
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=1.35,island_margin=.006); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True,margin=.005,shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT')
        a=g.data.uv_layers['共通']; u=np.array([d.uv[:] for d in a.data]); lo,hi=u.min(0),u.max(0); u=(u-lo)/np.maximum(hi-lo,1e-6)*.984+.008; a.data.foreach_set('uv',u.astype(np.float32).ravel())      # 細長い物でも、マスをいっぱいに使う
        px=512 if k in BIG or SECOND.get(k,(0,0,0))[2]==512 else 256; mats=[s.material for s in g.material_slots if s.material]
        def shot(tag,kind,noncolor):
            i=bpy.data.images.new(f'{k}_{tag}',px,px,float_buffer=noncolor); i.colorspace_settings.name='Non-Color' if noncolor else 'sRGB'
            for m in mats: x=m.node_tree.nodes.new('ShaderNodeTexImage'); x.image=i; m.node_tree.nodes.active=x
            bpy.ops.object.bake(type=kind); return np.array(i.pixels[:],dtype=np.float32).reshape(px,px,4)[:,:,:3]
        def value(tag,sock,nc):
            back=[]
            for m in mats:
                nt=m.node_tree; b=next((x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'),None); o=next(x for x in nt.nodes if x.type=='OUTPUT_MATERIAL')
                if not b: continue
                e=nt.nodes.new('ShaderNodeEmission'); I=b.inputs[sock]
                if I.links: nt.links.new(I.links[0].from_socket,e.inputs[0])
                else: v=I.default_value; e.inputs[0].default_value=(v,v,v,1) if isinstance(v,float) else v
                back.append((nt,o,o.inputs[0].links[0].from_socket)); nt.links.new(e.outputs[0],o.inputs[0])
            r=shot(tag,'EMIT',nc)
            for nt,o,s in back: nt.links.new(s,o.inputs[0])
            return r
        nor=shot('n','NORMAL',True); ao=shot('a','AO',True); col=value('c','Base Color',False); rough=value('r','Roughness',True); met=value('m','Metallic',True)
        M=Matrix.Rotation(math.radians(-90),4,'X') if k in LAY else Matrix.Identity(4); g.data.transform(M)
        me=g.data; me.calc_loop_triangles(); V=np.array([v.co[:] for v in me.vertices]); lo,hi=V.min(0),V.max(0); V-=np.array([(lo[0]+hi[0])/2,(lo[1]+hi[1])/2,lo[2]])
        T=np.array([t.vertices[:] for t in me.loop_triangles]); L=np.array([t.loops[:] for t in me.loop_triangles]); UV=np.array([d.uv[:] for d in me.uv_layers['共通'].data]); N=np.array([c.vector[:] for c in me.corner_normals])
        np.savez_compressed(OUTD+k+'.npz',V=V,T=T,UV=UV[L],N=N[L],col=col,ao=ao[:,:,0],nor=nor,rough=rough[:,:,0],met=met[:,:,0]); print('LOOT',k,n0,'->',len(T),[round(float(x),3) for x in hi-lo],flush=True); bpy.data.objects.remove(g)

def pack(two=False):
    A=1024 if two else 2048; name='Loot2' if two else 'Loot'; names=sorted(f[:-4] for f in os.listdir(OUTD) if f.endswith('.npz')); names=[n for n in names if (n in SECOND)==two]; D=os.path.join(ROOT,'../../Assets/_Project/Art/Loot/'); os.makedirs(D,exist_ok=True)
    big=[n for n in names if n in BIG]; small=[n for n in names if n not in BIG+TINY]; tiny=[n for n in names if n in TINY]; cell={}
    for i,n in enumerate(big): cell[n]=((i%4)*512,(i//4)*512,512)
    for i,n in enumerate(small): cell[n]=((i%8)*256,1024+(i//8)*256,256)
    for i,n in enumerate(tiny): c=len(small)+i//4; cell[n]=((c%8)*256+(i%2)*128,1024+(c//8)*256+(i%4//2)*128,128)
    assert len(small)+(len(tiny)+3)//4<=32 and len(big)<=8,(len(small),len(tiny),len(big))
    if two: cell={n:SECOND[n] for n in names}
    half=lambda a:a if a.shape[0]==w else a.reshape(w,2,w,2,-1).mean((1,3)).reshape((w,w)+a.shape[2:])
    col=np.zeros((A,A,4),np.float32); nor=np.zeros((A,A,4),np.float32); nor[...]=(.5,.5,1,1); ms=np.zeros((A,A,4),np.float32); col[...,3]=1
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    mt=bpy.data.materials.new(name); obs=[]
    for n in names:
        z=dict(np.load(OUTD+n+'.npz')); x,y,w=cell[n]; z.update({k:half(z[k]) for k in('col','ao','nor','rough','met')}); s=(slice(y,y+w),slice(x,x+w)); ao=z['ao'][...,None]; c=z['col']*(.45+.55*np.clip(ao,0,1)); col[s][...,:3]=c; q=z['nor'].copy(); q[q[...,2]<.55]=(.5,.5,1); nor[s][...,:3]=q; ms[s][...,0]=z['met']; ms[s][...,1]=np.clip(z['ao'],0,1); ms[s][...,3]=1-z['rough']
        m=bpy.data.meshes.new(n); T=z['T']; z['V'][:,2]+=.005 if n=='water_tablet' else 0      # 薄い台紙が地面に潜らないように
        m.from_pydata(z['V'].tolist(),[],T.tolist()); u=m.uv_layers.new(name='UVMap'); u.data.foreach_set('uv',((z['UV'].reshape(-1,2)*w+np.array([x,y]))/A).astype(np.float32).ravel())
        m.polygons.foreach_set('use_smooth',[True]*len(T)); m.normals_split_custom_set(z['N'].reshape(-1,3).tolist()); m.materials.append(mt); o=bpy.data.objects.new(n,m); bpy.context.scene.collection.objects.link(o); obs.append(o)
    for t,a,nc in(('color',col,False),('normal',nor,True),('mask',ms,True)):
        i=bpy.data.images.new(t,A,A,alpha=True); i.colorspace_settings.name='Non-Color' if nc else 'sRGB'; i.alpha_mode='CHANNEL_PACKED'; i.pixels.foreach_set(a.ravel()); i.filepath_raw=D+f'{name}_{t}.png'; i.file_format='PNG'; i.save()
    for o in obs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=D+name+'.fbx',use_selection=True,axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=True); print('PACK',len(names),sum(len(o.data.polygons) for o in obs))
bake(ARG[1:]) if ARG[0]=='bake' else pack(ARG[0]=='pack2')
