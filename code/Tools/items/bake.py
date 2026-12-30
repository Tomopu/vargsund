"""細かい形の色と凹凸を、軽い形へ焼き写す。
blender -b -P bake.py -- loot <id...>      → loot/<id>.npz（地面に置く形）
blender -b -P bake.py -- examine <id...>   → examine/<id>.fbx と画像（「調べる」で大きく見せる形）→ Assets/_Project/Art/Examine/More/"""
import bpy,sys,os,json
import numpy as np
ARG=sys.argv[sys.argv.index('--')+1:]; H=os.path.dirname(os.path.abspath(__file__)); D=H+'/../design'; OUT=os.path.abspath(os.environ.get('OUT',H+'/../../Assets/_Project')+'/Art/Examine/More')+'/'
sys.argv=['x','--','none']; G={'__file__':D+'/items.py','__name__':'items'}; exec(compile(open(D+'/items.py').read().split('\ncols={}')[0],'items.py','exec'),G); S=bpy.context.scene; S.cycles.samples=24; S.render.bake.margin=8; vl=bpy.context.view_layer
TRI=dict(oats=2400,carrot=2400,honey=2000,cured_sausage=2000,mushroom=2000,grilled_mushroom=1800,peach_can=1500,meat_can=1500,ration_pack=1200,rehydration_salts=1300,raw_meat=1500,grilled_meat=1500)
WIDE=dict(peach_can=(4096,2048),meat_can=(4096,1024),oats=(4096,2048),honey=(2048,1024),ration_pack=(4096,2048),rehydration_salts=(2048,2048)); STAND=['ration_pack','rehydration_salts']      # 平たい物は、開いた時に面がこちらを向くよう立てる
tris=lambda o:sum(len(p.vertices)-2 for p in o.data.polygons)
def only(*o):
    for x in vl.objects: x.select_set(False)
    for x in o: x.select_set(True)
    vl.objects.active=o[-1]
def build(k,lite):
    G['LITE']=lite; G['rnd'].seed(3); C=bpy.data.collections.new(k); S.collection.children.link(C); G['CUR']=C; next(f for f in G['ITEMS'] if f.__name__==k)(); vl.update(); dg=bpy.context.evaluated_depsgraph_get(); P=dict(body=[],label=[],glass=[])
    for o in list(C.all_objects):
        if o.type not in('MESH','CURVE') or o.hide_render: continue
        me=bpy.data.meshes.new_from_object(o.evaluated_get(dg),depsgraph=dg)
        if not len(me.polygons): continue
        me.transform(o.matrix_world); me.flip_normals() if o.matrix_world.determinant()<0 else None
        if me.uv_layers: me.uv_layers[0].name='元'
        else: me.uv_layers.new(name='元')
        q=bpy.data.objects.new(o.name+'_l',me); S.collection.objects.link(q); m=me.materials[0]; P['label' if m.get('札') else 'glass' if m.node_tree.nodes['Principled BSDF'].inputs['Alpha'].default_value<1 else 'body'].append(q)
    for o in list(C.all_objects): o.hide_render=True; o.hide_set(True)
    return P
def one(L):
    only(*L); bpy.ops.object.join() if len(L)>1 else None; return vl.objects.active
def light(hi,n):
    lo=hi.copy(); lo.data=hi.data.copy(); S.collection.objects.link(lo); only(lo); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT'); t=tris(lo)
    if t>n: d=lo.modifiers.new('d','DECIMATE'); d.ratio=n/t; bpy.ops.object.modifier_apply(modifier='d')
    [setattr(p,'use_smooth',True) for p in lo.data.polygons]; return lo
def unwrap(lo):
    a=lo.data.uv_layers.new(name='共通'); lo.data.uv_layers.active=a; only(lo); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=1.25,island_margin=.004); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True,margin=.006,shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT')
    a=lo.data.uv_layers['共通']; u=np.array([d.uv[:] for d in a.data]); l,h=u.min(0),u.max(0); a.data.foreach_set('uv',((u-l)/np.maximum(h-l,1e-6)*.984+.008).astype(np.float32).ravel()); lo.data.uv_layers.active=a
def maps(hi,lo,w,h,what,self_=False):
    """hi の見た目を lo の画像へ。self_ は同じ形の中で焼く（札）"""
    R={}; src=[s.material for s in hi.material_slots if s.material]
    if not self_: t=bpy.data.materials.new('焼き先'); t.use_nodes=True; lo.data.materials.clear(); lo.data.materials.append(t); [setattr(p,'material_index',0) for p in lo.data.polygons]; dst=[t]
    else: dst=src
    for tag,sock,nc in what:
        i=bpy.data.images.new('b_'+tag,w,h,float_buffer=nc); i.colorspace_settings.name='Non-Color' if nc else 'sRGB'; back=[]
        if tag=='nor': i.generated_color=(.5,.5,1,1)
        for m in set(dst): x=m.node_tree.nodes.new('ShaderNodeTexImage'); x.image=i; m.node_tree.nodes.active=x
        if sock not in('NORMAL','AO'):
            for m in set(src):
                nt=m.node_tree; b=nt.nodes['Principled BSDF']; o=next(n for n in nt.nodes if n.type=='OUTPUT_MATERIAL'); e=nt.nodes.new('ShaderNodeEmission'); I=b.inputs[sock]
                if I.links: nt.links.new(I.links[0].from_socket,e.inputs[0])
                else: v=I.default_value; e.inputs[0].default_value=(v,v,v,1) if isinstance(v,float) else v
                back.append((nt,o,o.inputs[0].links[0].from_socket)); nt.links.new(e.outputs[0],o.inputs[0])
        S.cycles.samples=24 if tag=='ao' else 6      # 色と凹凸は少ない回数で足りる
        if self_: only(lo); bpy.ops.object.bake(type=sock if sock in('NORMAL','AO') else 'EMIT')
        else: only(hi,lo); bpy.ops.object.bake(type=sock if sock in('NORMAL','AO') else 'EMIT',use_selected_to_active=True,cage_extrusion=.0035,max_ray_distance=.009)
        for nt,o,s in back: nt.links.new(s,o.inputs[0])
        R[tag]=(np.array(i.pixels[:],np.float32).reshape(h,w,4)[...,:3],i)
    return R
ALL=(('col','Base Color',False),('nor','NORMAL',True),('ao','AO',True),('rough','Roughness',True),('met','Metallic',True))
def arrays(o,uv):
    me=o.data; me.calc_loop_triangles(); L=np.array([t.loops[:] for t in me.loop_triangles]); return np.array([v.co[:] for v in me.vertices]),np.array([t.vertices[:] for t in me.loop_triangles]),np.array([d.uv[:] for d in me.uv_layers[uv].data])[L],np.array([c.vector[:] for c in me.corner_normals])[L]
def loot(k):
    P=build(k,True); hi=one(P['body']+P['label']); lo=light(hi,TRI.get(k,1400)); unwrap(lo); R=maps(hi,lo,512,512,ALL); V,T,U,N=arrays(lo,'共通'); a,b=V.min(0),V.max(0); V-=np.array([(a[0]+b[0])/2,(a[1]+b[1])/2,a[2]])
    np.savez_compressed(f'{H}/loot/{k}.npz',V=V,T=T,UV=U,N=N,**{t:(r[0] if t in('col','nor') else r[0][...,0]) for t,r in R.items()}); print('LOOT',k,tris(hi),'->',len(T),[round(float(x),3) for x in b-a],flush=True); [bpy.data.objects.remove(o) for o in(hi,lo)]
def save(a,p,w,h,nc):
    i=bpy.data.images.new('s',w,h,alpha=True); i.colorspace_settings.name='Non-Color' if nc else 'sRGB'; i.alpha_mode='CHANNEL_PACKED'; i.pixels.foreach_set(a.astype(np.float32).ravel()); i.filepath_raw=p; i.file_format='PNG'; i.save()
def examine(k):
    os.makedirs(OUT,exist_ok=True); P=build(k,False); res={}; info=dict(id=k,metal=0.,glass=[0,0,0,0])
    if P['body']:
        hi=one(P['body']); lo=light(hi,9000); unwrap(lo); R=maps(hi,lo,1024,1024,ALL); ao=np.clip(R['ao'][0][...,:1],0,1); o1=np.ones((1024,1024,1),np.float32); save(np.concatenate([R['col'][0]*(.55+.45*ao),o1],2),OUT+k+'_color.png',1024,1024,False); n=R['nor'][0].copy(); n[n[...,2]<.52]=(.5,.5,1); save(np.concatenate([n,o1],2),OUT+k+'_normal.png',1024,1024,True); half=lambda a:a.reshape(512,2,512,2,-1).mean((1,3)); save(half(np.concatenate([R['met'][0][...,:1],ao,0*ao,1-R['rough'][0][...,:1]],2)),OUT+k+'_mask.png',512,512,True); bpy.data.objects.remove(hi); lo.data.uv_layers.remove(lo.data.uv_layers['元']); res['body']=lo
    if P['label']:
        g=one(P['label']); n=tris(g); 
        if n>11000: d=g.modifiers.new('d','DECIMATE'); d.ratio=11000/n; only(g); bpy.ops.object.modifier_apply(modifier='d')
        w,h=WIDE[k]; g.data.uv_layers.active=g.data.uv_layers['元']; R=maps(g,g,w,h,ALL[:1],True); i=R['col'][1]; i.filepath_raw=OUT+k+'_label.png'; i.file_format='PNG'; i.save(); R=maps(g,g,w//2,h//2,ALL[1:2],True); n=R['nor'][0].copy(); n[n[...,2]<.52]=(.5,.5,1); save(np.concatenate([n,np.ones((h//2,w//2,1),np.float32)],2),OUT+k+'_label_normal.png',w//2,h//2,True); info['metal']=g.material_slots[0].material.node_tree.nodes['Principled BSDF'].inputs['Metallic'].default_value; res['label']=g
    if P['glass']:
        g=one(P['glass']); b=g.material_slots[0].material.node_tree.nodes['Principled BSDF']; info['glass']=[.80,.86,.80,b.inputs['Alpha'].default_value]; d=g.modifiers.new('d','DECIMATE'); d.ratio=min(1,3000/tris(g)); only(g); bpy.ops.object.modifier_apply(modifier='d'); res['glass']=g
    V=np.concatenate([np.array([v.co[:] for v in o.data.vertices]) for o in res.values()]); c=(V.min(0)+V.max(0))/2
    from mathutils import Matrix,Vector
    for t,o in res.items(): o.data.transform((Matrix.Rotation(np.pi/2,4,'X') if k in STAND else Matrix())@Matrix.Translation(-Vector(c))); o.name=o.data.name=t; o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get('空') or bpy.data.materials.new('空')); 
    for o in res.values():
        for a in [a.name for a in o.data.attributes if a.domain=='POINT' and a.data_type=='FLOAT' and not a.is_internal]: o.data.attributes.remove(o.data.attributes[a])
    only(*res.values()); bpy.ops.export_scene.fbx(filepath=OUT+k+'.fbx',use_selection=True,axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=False); json.dump(info,open(OUT+k+'.json','w')); print('EXAM',k,{t:tris(o) for t,o in res.items()},flush=True); [bpy.data.objects.remove(o) for o in list(res.values())]
for k in ARG[1:]: (loot if ARG[0]=='loot' else examine)(k)
