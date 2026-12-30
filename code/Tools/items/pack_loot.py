"""地面に置く形を、3枚目からの共通画像にまとめる。 OUT=<Assets/_Project の場所> blender -b -P pack_loot.py -- 3
場所は loot/cells.json に残すので、後から足しても前の品物は動かない。1枚は 2048、1マス 256。つやの画像は半分の 1024"""
import bpy,sys,os,json
import numpy as np
no=sys.argv[sys.argv.index('--')+1]; H=os.path.dirname(os.path.abspath(__file__)); D=os.path.abspath(os.environ.get('OUT',H+'/../../Assets/_Project'))+'/Art/Loot/'; A=2048; C=json.load(open(H+'/loot/cells.json')) if os.path.exists(H+'/loot/cells.json') else {}; BIG=json.load(open(H+'/loot/big.json')) if os.path.exists(H+'/loot/big.json') else []
have=[f[:-4] for f in sorted(os.listdir(H+'/loot')) if f.endswith('.npz')]; used={s:np.zeros((8,8),bool) for s in map(str,range(3,8))}
for n,(s,x,y,w) in C.items(): used[s][y//256:(y+w)//256,x//256:(x+w)//256]=True
for n in sorted([n for n in have if n not in C],key=lambda n:n not in BIG):
    k=2 if n in BIG else 1; hit=next((s,x,y) for s in used for y in range(0,8,k) for x in range(0,8,k) if not used[s][y:y+k,x:x+k].any()); s,x,y=hit; used[s][y:y+k,x:x+k]=True; C[n]=(s,x*256,y*256,k*256)
json.dump(C,open(H+'/loot/cells.json','w'),indent=0); names=[n for n in have if C[n][0]==no]
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
col=np.zeros((A,A,4),np.float32); col[...,3]=1; nor=np.zeros((A,A,4),np.float32); nor[...]=(.5,.5,1,1); ms=np.zeros((A,A,4),np.float32); mt=bpy.data.materials.new('Loot'+no); obs=[]
for n in names:
    z=np.load(f'{H}/loot/{n}.npz'); _,x,y,w=C[n]; f=512//w; h=lambda a:a if f==1 else a.reshape(w,f,w,f,-1).mean((1,3)).reshape((w,w)+a.shape[2:]); s=(slice(y,y+w),slice(x,x+w)); ao=np.clip(h(z['ao']),0,1); col[s][...,:3]=h(z['col'])*(.45+.55*ao[...,None]); q=h(z['nor']).copy(); q[q[...,2]<.55]=(.5,.5,1); nor[s][...,:3]=q; ms[s]=np.stack([h(z['met']),ao,0*ao,1-h(z['rough'])],-1)
    m=bpy.data.meshes.new(n); T=z['T']; m.from_pydata(z['V'].tolist(),[],T.tolist()); u=m.uv_layers.new(name='UVMap'); u.data.foreach_set('uv',((z['UV'].reshape(-1,2)*w+np.array([x,y]))/A).astype(np.float32).ravel()); m.polygons.foreach_set('use_smooth',[True]*len(T)); m.normals_split_custom_set(z['N'].reshape(-1,3).tolist()); m.materials.append(mt); o=bpy.data.objects.new(n,m); bpy.context.scene.collection.objects.link(o); obs.append(o)
ms=ms.reshape(A//2,2,A//2,2,4).mean((1,3))
for t,a,nc in(('color',col,False),('normal',nor,True),('mask',ms,True)): k=a.shape[0]; i=bpy.data.images.new(t,k,k,alpha=True); i.colorspace_settings.name='Non-Color' if nc else 'sRGB'; i.alpha_mode='CHANNEL_PACKED'; i.pixels.foreach_set(a.astype(np.float32).ravel()); i.filepath_raw=D+f'Loot{no}_{t}.png'; i.file_format='PNG'; i.save()
[o.select_set(True) for o in obs]; bpy.ops.export_scene.fbx(filepath=D+f'Loot{no}.fbx',use_selection=True,axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=False); print('PACK',no,len(names),sum(len(o.data.polygons) for o in obs))
