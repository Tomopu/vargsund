"""「調べる」で大きく見せる品物の形と画像。ラベルは文字が読める細かさのまま、ほかの部分は小さくまとめて焼く。
blender -b -P examine.py -- bake <id...>   → examine/<id>.npz と Art/Examine/<id>_label.png
blender -b -P examine.py -- pack           → Art/Examine/Examine.fbx, Examine_color.png, Examine_mask.png, examine.json"""
import bpy,sys,os,json
import numpy as np
ARG=sys.argv[sys.argv.index('--')+1:]; ROOT=os.path.dirname(os.path.abspath(__file__)); TMP=ROOT+'/examine/'; OUT=os.path.join(ROOT,'../../Assets/_Project/Art/Examine/'); os.makedirs(TMP,exist_ok=True); os.makedirs(OUT,exist_ok=True)
ALL=['fish_can','bean_can','soda_can','water_bottle','crackers','chocolate','charcoal','disinfectant','fever_pill','water_tablet','antibiotic_shot','saline_shot','matches']
WIDE=dict(fish_can=(4096,512),bean_can=(4096,1024),soda_can=(4096,2048),water_bottle=(4096,1024),crackers=(1024,2048),chocolate=(2048,1024),charcoal=(2048,1024),disinfectant=(2048,1024),fever_pill=(1024,1024),water_tablet=(2048,512),antibiotic_shot=(2048,512),saline_shot=(2048,512),matches=(1024,1024))      # ラベルの画素。縦横とも2のべき乗でないと、端末で圧縮されずに何倍もの大きさで入る。貼る時に比率は元へ戻る
BODY=512; TRI=dict(body=5000,label=9000,glass=3000,liquid=1500)
def bake(names):
    sys.argv=['x','--','none']; src=open(ROOT+'/items.py').read().split('\ncols={}')[0]; G={'__file__':ROOT+'/items.py','__name__':'items'}; exec(compile(src,'items.py','exec'),G); S=bpy.context.scene; S.render.engine='CYCLES'; S.cycles.samples=16; S.render.bake.margin=6
    for fn in G['ITEMS']:
        k=fn.__name__
        if k not in names: continue
        C=bpy.data.collections.new(k); S.collection.children.link(C); G['CUR']=C; fn(); bpy.context.view_layer.update(); dg=bpy.context.evaluated_depsgraph_get(); part=dict(label=[],body=[],glass=[],liquid=[]); tint={}
        for o in list(C.all_objects):
            if o.type not in('MESH','CURVE') or o.hide_render: continue
            me=bpy.data.meshes.new_from_object(o.evaluated_get(dg),depsgraph=dg)
            if not len(me.polygons): continue
            me.transform(o.matrix_world); me.flip_normals() if o.matrix_world.determinant()<0 else None; q=bpy.data.objects.new(o.name+'_e',me); S.collection.objects.link(q); mt=me.materials[0] if me.materials else None; b=mt.node_tree.nodes.get('Principled BSDF') if mt else None; al=b.inputs['Alpha'].default_value if b else 1
            t='label' if mt and mt.get('札') else 'liquid' if al<1 and any(w in mt.name for w in('水','薬液')) else 'glass' if al<1 else 'body'
            if t in('glass','liquid'): L=[n for n in mt.node_tree.nodes if n.type=='MIX' and n.data_type=='RGBA']; c=[(a+z)/2 for a,z in zip(L[0].inputs[6].default_value[:3],L[0].inputs[7].default_value[:3])] if L else [.6]*3; tint[t]=[*c,al]
            if o.name.startswith('粒') and len(me.polygons)>140:
                for v in bpy.context.view_layer.objects: v.select_set(False)
                d=q.modifiers.new('d','DECIMATE'); d.ratio=110/sum(len(p.vertices)-2 for p in me.polygons); q.select_set(True); bpy.context.view_layer.objects.active=q; bpy.ops.object.modifier_apply(modifier='d')
            part[t].append(q)
        for o in list(C.all_objects): o.hide_render=True; o.hide_set(True)
        box=[1e9]*3+[-1e9]*3; res={}
        for t,obs in part.items():
            if not obs: continue
            for o in bpy.context.view_layer.objects: o.select_set(False)
            for q in obs:
                q.select_set(True)
                if q.data.uv_layers: q.data.uv_layers[0].name='元'
                else: q.data.uv_layers.new(name='元')
            bpy.context.view_layer.objects.active=obs[0]
            if len(obs)>1: bpy.ops.object.join()
            g=bpy.context.view_layer.objects.active; n0=sum(len(p.vertices)-2 for p in g.data.polygons)
            if n0>TRI[t]*(2.6 if k=='charcoal' and t=='body' else 1): d=g.modifiers.new('d','DECIMATE'); d.ratio=TRI[t]*(2.6 if k=='charcoal' and t=='body' else 1)/n0; bpy.ops.object.modifier_apply(modifier='d')
            res[t]=g
        def shot(g,size,sock,nc,uv):
            mats=[s.material for s in g.material_slots if s.material]; i=bpy.data.images.new('b',*size,float_buffer=nc); i.colorspace_settings.name='Non-Color' if nc else 'sRGB'; back=[]
            for o in bpy.context.view_layer.objects: o.select_set(o==g)
            bpy.context.view_layer.objects.active=g; g.data.uv_layers.active=g.data.uv_layers[uv]
            for m in set(mats):
                nt=m.node_tree; x=nt.nodes.new('ShaderNodeTexImage'); x.image=i; nt.nodes.active=x; b=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'); o=next(n for n in nt.nodes if n.type=='OUTPUT_MATERIAL')
                if sock=='AO': continue
                e=nt.nodes.new('ShaderNodeEmission'); I=b.inputs[sock]
                if I.links: nt.links.new(I.links[0].from_socket,e.inputs[0])
                else: v=I.default_value; e.inputs[0].default_value=(v,v,v,1) if isinstance(v,float) else v
                back.append((nt,o,o.inputs[0].links[0].from_socket)); nt.links.new(e.outputs[0],o.inputs[0])
            bpy.ops.object.bake(type='AO' if sock=='AO' else 'EMIT'); a=np.array(i.pixels[:],np.float32).reshape(size[1],size[0],4)[...,:3]
            for nt,o,s in back: nt.links.new(s,o.inputs[0])
            return a,i
        data=dict(tint=json.dumps(tint))
        if 'label' in res:
            g=res['label']; m=next(s.material for s in g.material_slots if s.material.get('札')); im=next(n.image for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and n.image.size[0]>600); w,h=WIDE[k]; g.data.uv_layers['元'].active_render=True; a,i=shot(g,(w,h),'Base Color',False,'元'); i.filepath_raw=OUT+k+'_label.png'; i.file_format='PNG'; i.save(); I=m.node_tree.nodes['Principled BSDF'].inputs; data['metal']=I['Metallic'].default_value
        if 'body' in res:
            g=res['body']; g.data.uv_layers['元'].active_render=True; g.data.uv_layers.new(name='共通'); g.data.uv_layers.active=g.data.uv_layers['共通']
            for o in bpy.context.view_layer.objects: o.select_set(o==g)
            bpy.context.view_layer.objects.active=g; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=1.2,island_margin=.006); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True,margin=.006); bpy.ops.object.mode_set(mode='OBJECT')
            for t,s,nc in(('col','Base Color',False),('rough','Roughness',True),('met','Metallic',True),('ao','AO',True)): data[t]=shot(g,(BODY,BODY),s,nc,'共通')[0]
        for t,g in res.items():
            me=g.data; me.calc_loop_triangles(); V=np.array([v.co[:] for v in me.vertices]); T=np.array([x.vertices[:] for x in me.loop_triangles]); L=np.array([x.loops[:] for x in me.loop_triangles]); u=me.uv_layers['共通' if t=='body' else '元'].data; UV=np.array([d.uv[:] for d in u]); N=np.array([c.vector[:] for c in me.corner_normals]); data.update({t+'_V':V,t+'_T':T,t+'_UV':UV[L],t+'_N':N[L]}); print('EXAM',k,t,len(T),flush=True)
        np.savez_compressed(TMP+k+'.npz',**data)
        for g in res.values(): bpy.data.objects.remove(g)
def pack():
    names=[n for n in ALL if os.path.exists(TMP+n+'.npz')]; A=BODY*4; col=np.zeros((A,A,4),np.float32); ms=np.zeros((A,A,4),np.float32); col[...,3]=1; info=[]; obs=[]
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for i,n in enumerate(names):
        z=np.load(TMP+n+'.npz'); x,y=i%4*BODY,i//4*BODY; P=[t for t in('body','label','glass','liquid') if t+'_V' in z]; every=np.concatenate([z[t+'_V'] for t in P]); c=(every.min(0)+every.max(0))/2; tint=json.loads(str(z['tint'])); info.append(dict(id=n,size=float((every.max(0)-every.min(0)).max()),metal=float(z['metal']) if 'metal' in z else 0,glass=tint.get('glass',[0,0,0,0]),liquid=tint.get('liquid',[0,0,0,0])))
        if 'col' in z: s=(slice(y,y+BODY),slice(x,x+BODY)); ao=np.clip(z['ao'][...,0],0,1); col[s][...,:3]=z['col']*(.5+.5*ao[...,None]); ms[s][...,0]=z['met'][...,0]; ms[s][...,1]=ao; ms[s][...,3]=1-z['rough'][...,0]
        for t in P:
            m=bpy.data.meshes.new(n+'_'+t); T=z[t+'_T']; m.from_pydata((z[t+'_V']-c).tolist(),[],T.tolist()); u=m.uv_layers.new(name='UVMap'); q=z[t+'_UV'].reshape(-1,2); q=(q*BODY+np.array([x,y]))/A if t=='body' else q; u.data.foreach_set('uv',q.astype(np.float32).ravel()); m.polygons.foreach_set('use_smooth',[True]*len(T)); m.normals_split_custom_set(z[t+'_N'].reshape(-1,3).tolist()); o=bpy.data.objects.new(n+'_'+t,m); bpy.context.scene.collection.objects.link(o); obs.append(o)
    for t,a,nc in(('color',col,False),('mask',ms,True)): i=bpy.data.images.new(t,A,A,alpha=True); i.colorspace_settings.name='Non-Color' if nc else 'sRGB'; i.alpha_mode='CHANNEL_PACKED'; i.pixels.foreach_set(a.ravel()); i.filepath_raw=OUT+f'Examine_{t}.png'; i.file_format='PNG'; i.save()
    [o.select_set(True) for o in obs]; bpy.ops.export_scene.fbx(filepath=OUT+'Examine.fbx',use_selection=True,axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=False); json.dump(dict(items=info),open(OUT+'examine.json','w'),indent=1); print('PACK',len(names),sum(len(o.data.polygons) for o in obs))
bake(ARG[1:] or ALL) if ARG[0]=='bake' else pack()
