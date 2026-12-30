"""アイテムの絵を描き出す。手持ちの3Dモデル（Poly Haven, CC0）と自作モデルを、同じ光と透明背景で描く。
blender -b -P items.py -- [id ...]   出力: render/<id>.png（finish.py で大きさをそろえて Assets/_Project/Art/Items へ）、元: items.blend"""
import bpy, bmesh, math, random, sys, os
from mathutils import Vector, Matrix, noise, geometry
A=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
HERE=os.path.dirname(os.path.abspath(__file__)); T=HERE+'/textures/'; ROOT=os.path.abspath(HERE+'/../..'); M=ROOT+'/SourceAssets/polyhaven/models/'; OUT=HERE+'/render/'; LAB=ROOT+'/SourceAssets/labels/out/'      # 食品・薬・マッチのラベル（架空の銘柄）
SPP=int(os.environ.get('SPP',160)); RES=int(os.environ.get('RES',1024))
bpy.ops.wm.read_factory_settings(use_empty=True); S=bpy.context.scene; CUR=None
rnd=random.Random(3)
def link(o): CUR.objects.link(o); return o
def fresh(before):
    n=[o for o in bpy.data.objects if o not in before]
    for o in n:
        for c in list(o.users_collection): c.objects.unlink(o)
        CUR.objects.link(o)
    return n

FINE=[]   # 小さい絵では弱める値（受け口, 元の値, 倍率）
def mat(name,col,rough=.5,metal=0,var=.25,vs=30,bump=.15,bs=200,wear=None,dirt=.5,tex=None,height=None,hs=.4,coat=0,trans=0,alpha=1,sss=0,spec=.5,weave=0,edge=0,worn=.75):
    """色むら・細かな凹凸・角のすれ・くぼみの汚れを重ねた素材"""
    m=bpy.data.materials.new(name); m.use_nodes=True; n,l=m.node_tree.nodes,m.node_tree.links; b=n['Principled BSDF']; I=b.inputs
    I['Metallic'].default_value=metal; I['Coat Weight'].default_value=coat; I['Transmission Weight'].default_value=trans; I['Alpha'].default_value=alpha; I['Subsurface Weight'].default_value=sss; I['Subsurface Radius'].default_value=(.004,.003,.002); I['Specular IOR Level'].default_value=spec
    tc=n.new('ShaderNodeTexCoord'); geo=n.new('ShaderNodeNewGeometry')
    def N(s,d=6,src='Object'): x=n.new('ShaderNodeTexNoise'); x.inputs['Scale'].default_value=s; x.inputs['Detail'].default_value=d; l.new(tc.outputs[src],x.inputs[0]); return x.outputs[0]
    def mix(f,a,c,mode='MIX'):
        x=n.new('ShaderNodeMix'); x.data_type='RGBA'; x.blend_type=mode
        for v,i in((f,0),(a,6),(c,7)):
            if hasattr(v,'is_output'): l.new(v,x.inputs[i])
            else: x.inputs[i].default_value=v if i==0 else (*v,1)
        return x.outputs[2]
    def ramp(v,a,c): r=n.new('ShaderNodeMapRange'); r.inputs[1].default_value=a; r.inputs[2].default_value=c; l.new(v,r.inputs[0]); return r.outputs[0]
    def mth(op,a,c):
        x=n.new('ShaderNodeMath'); x.operation=op
        for i,v in enumerate((a,c)):
            if hasattr(v,'is_output'): l.new(v,x.inputs[i])
            else: x.inputs[i].default_value=v
        return x.outputs[0]
    if tex:
        t=n.new('ShaderNodeTexImage'); L2=ROOT+'/Tools/items/labels/'; D_=LAB if os.path.exists(LAB+tex) else L2 if os.path.exists(L2+tex) else T; lab=D_!=T; t.image=bpy.data.images.load(D_+tex,check_existing=True); l.new(tc.outputs['UV'],t.inputs[0]); base=t.outputs[0]
        if lab:      # 使われた跡：湿った染み、こすれて紙の地が出た所、端の傷み。どれも文字が読める程度
            m['札']=1; base=mix(mth('MULTIPLY',ramp(N(22),.54,.74),.42),base,(.60,.47,.30),'MULTIPLY'); sp=n.new('ShaderNodeSeparateXYZ'); l.new(tc.outputs['UV'],sp.inputs[0]); far=lambda o:ramp(mth('ABSOLUTE',mth('SUBTRACT',o,.5),0),.455,.5)
            rub=mth('MULTIPLY',ramp(N(48),.56,.68),ramp(N(1500,8),.52,.60)); rim=mth('MULTIPLY',mth('MAXIMUM',far(sp.outputs[1]),far(sp.outputs[0])),ramp(N(420,8),.46,.58)); base=mix(mth('MULTIPLY',mth('MAXIMUM',mth('MULTIPLY',rub,.55*min(1,worn/.75)),mth('MULTIPLY',rim,worn)),1.0),base,(.66,.62,.54) if metal<.3 else (.70,.71,.72))
    else: base=mix(ramp(N(vs),.3,.7),[c*(1-var) for c in col],[min(1,c*(1+var)) for c in col])
    if wear and edge:      # 平らな面の多い物：角を丸めた向きとの差で、角だけを擦れさせる
        bv=n.new('ShaderNodeBevel'); bv.samples=8; bv.inputs['Radius'].default_value=edge; dt=n.new('ShaderNodeVectorMath'); dt.operation='DOT_PRODUCT'; l.new(bv.outputs[0],dt.inputs[0]); l.new(geo.outputs['Normal'],dt.inputs[1]); w=mth('MULTIPLY',ramp(dt.outputs['Value'],.985,.80),ramp(N(vs*4),.38,.60)); base=mix(mth('MULTIPLY',w,.8),base,wear)
    elif wear:
        w=mth('MULTIPLY',ramp(geo.outputs['Pointiness'],.505,.56),ramp(N(vs*5),.35,.62)); base=mix(w,base,wear)
    if dirt:
        ao=n.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value=.01; q=mth('MULTIPLY',ramp(ao.outputs['AO'],1.0,.35),dirt); base=mix(q,base,(.035,.026,.018))
    l.new(base,b.inputs['Base Color'])
    l.new(mth('ADD',mth('MULTIPLY',ramp(N(vs*2.3),.25,.75),.22),rough-.11),I['Roughness'])
    hgt=mth('MULTIPLY',N(bs,8),1.0); bp=n.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=bump; FINE.append((bp.inputs['Strength'],bump,.15)); bp.inputs['Distance'].default_value=.0006; l.new(hgt,bp.inputs['Height']); last=bp
    if weave:
        for ax in(0,1):
            wv=n.new('ShaderNodeTexWave'); wv.bands_direction='XY'[ax]; wv.inputs['Scale'].default_value=weave; wv.inputs['Distortion'].default_value=1.2; wv.inputs['Detail'].default_value=2; l.new(tc.outputs['UV'],wv.inputs[0])
            q=n.new('ShaderNodeBump'); q.inputs['Strength'].default_value=.55; FINE.append((q.inputs['Strength'],.55,.2)); q.inputs['Distance'].default_value=.0005; l.new(wv.outputs[1],q.inputs['Height']); l.new(last.outputs[0],q.inputs['Normal']); last=q
    if height:
        t=n.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(T+height,check_existing=True); t.image.colorspace_settings.name='Non-Color'; l.new(tc.outputs['UV'],t.inputs[0])
        q=n.new('ShaderNodeBump'); q.inputs['Strength'].default_value=hs; q.inputs['Distance'].default_value=.004; l.new(t.outputs[0],q.inputs['Height']); l.new(last.outputs[0],q.inputs['Normal']); last=q
    l.new(last.outputs[0],I['Normal']); return m

def lathe(name,prof,m,seg=96,cap=True,uv=False,dent=0,sd=0,lap=0,hit=()):
    '''dent=全体のゆるい凹み、hit=[(角度,高さ,深さ,広さ)] ぶつけた凹み、lap=ラベルの重なりの厚み'''
    if globals().get('LOW') and seg>40: seg=26 if seg>=96 else 18; hit=(); dent=0; prof=prof if len(prof)<12 or not uv else [(r+.0013,z) for r,z in(prof[0],prof[len(prof)//2],prof[-1])]      # 地面に置く軽い形：中身とラベルを同じ角の数にして、減らした時に突き抜けないように
    if hit:      # 凹みの形が中身とラベルでずれて突き抜けないよう、高さ方向を細かくする
        q=[prof[0]]
        for (r0,z0),(r1,z1) in zip(prof,prof[1:]): k=max(1,int(abs(z1-z0)/.0016)); q+=[(r0+(r1-r0)*i/k,z0+(z1-z0)*i/k) for i in range(1,k+1)]
        prof=q
    v=[];f=[];n=len(prof)
    for i in range(seg+1):
        a=2*math.pi*i/seg
        for r,z in prof:
            p=Vector((r*math.cos(a),r*math.sin(a),z))
            if dent: q=noise.noise(Vector((math.cos(a)*1.6+sd,math.sin(a)*1.6,z*38))); p*=1-dent*max(0,q-.12); p.z=z
            for ha,hz,hd,hw in hit: k=math.exp(-((((a-ha+math.pi)%(2*math.pi)-math.pi)*r)**2+(z-hz)**2*.55)/hw**2); p.x-=p.x/max(r,1e-6)*hd*k; p.y-=p.y/max(r,1e-6)*hd*k
            if lap and i/seg>.955: p.x*=1+lap/max(r,1e-6); p.y*=1+lap/max(r,1e-6)
            v.append(p)
    for i in range(seg):
        for j in range(n-1): f.append((i*n+j,(i+1)*n+j,(i+1)*n+j+1,i*n+j+1))
    me=bpy.data.meshes.new(name); me.from_pydata(v,[],f); me.materials.append(m)
    if uv:
        u=me.uv_layers.new(); z0,z1=min(p[1] for p in prof),max(p[1] for p in prof)
        for lp in me.loops: i,j=divmod(lp.vertex_index,n); u.data[lp.index].uv=(i/seg,(prof[j][1]-z0)/(z1-z0))
    if not uv: bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-6); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth=True
    return link(bpy.data.objects.new(name,me))
def rnds(prof,r=.0012,k=4):
    """断面の角を丸める"""
    o=[prof[0]]
    for a,b,c in zip(prof,prof[1:],prof[2:]):
        A,B,C=Vector(a),Vector(b),Vector(c); q=min(r,(A-B).length*.45,(C-B).length*.45); P=B+(A-B).normalized()*q; Q=B+(C-B).normalized()*q
        o+=[tuple(P.lerp(B,t).lerp(B.lerp(Q,t),t)) for t in[i/k for i in range(k+1)]]
    return o+[prof[-1]]
def box(name,sx,sy,sz,m,loc=(0,0,0),bv=.001,rot=(0,0,0)):
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); bmesh.ops.scale(bm,vec=(sx,sy,sz),verts=bm.verts)
    if bv: bmesh.ops.bevel(bm,geom=bm.edges[:],offset=bv,segments=3,affect='EDGES',profile=.5)
    me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m); o=link(bpy.data.objects.new(name,me)); o.location=loc; o.rotation_euler=rot
    for p in me.polygons: p.use_smooth=True
    q=o.modifiers.new('w','WEIGHTED_NORMAL'); return o
def gltf(name,keep=None,override=False):
    b=set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=f'{M}{name}/{name}.gltf'); n=fresh(b); bpy.context.view_layer.update(); out=[]
    for o in n:
        if o.type!='MESH' or (keep and not any(o.name.startswith(name+'_'+k) for k in keep)): bpy.data.objects.remove(o); continue
        w=o.matrix_world.copy(); o.parent=None; o.matrix_world=w; out.append(o)
    if override:
        for mt in {s.material for o in out for s in o.material_slots}:
            for nd in mt.node_tree.nodes:
                if nd.type=='TEX_IMAGE':
                    k='diff' if 'diff' in nd.image.name else 'nor_gl' if 'nor' in nd.image.name else 'arm'; c=nd.image.colorspace_settings.name; nd.image=bpy.data.images.load(f'{T}{name}_{k}.png'); nd.image.colorspace_settings.name=c
    for mt in {x.material for o in out for x in o.material_slots}: worn(mt)
    return out
def worn(m):
    """手持ちモデルにも、角のすれと細い引っかき傷を足す"""
    n,l=m.node_tree.nodes,m.node_tree.links; b=next(x for x in n if x.type=='BSDF_PRINCIPLED'); src=b.inputs['Base Color'].links[0].from_socket
    g=n.new('ShaderNodeNewGeometry'); t=n.new('ShaderNodeTexCoord'); r=n.new('ShaderNodeMapRange'); r.inputs[1].default_value=.56; r.inputs[2].default_value=.72; r.inputs[4].default_value=.55; FINE.append((r.inputs[4],.55,.35)); l.new(g.outputs['Pointiness'],r.inputs[0])
    z=n.new('ShaderNodeTexNoise'); z.inputs['Scale'].default_value=420; z.inputs['Detail'].default_value=7; l.new(t.outputs['Object'],z.inputs[0]); q=n.new('ShaderNodeMapRange'); q.inputs[1].default_value=.46; q.inputs[2].default_value=.6; l.new(z.outputs[0],q.inputs[0])
    p=n.new('ShaderNodeMapping'); p.inputs['Scale'].default_value=(30,30,900); p.inputs['Rotation'].default_value=(.5,.7,.2); l.new(t.outputs['Object'],p.inputs[0]); k=n.new('ShaderNodeTexNoise'); k.inputs['Scale'].default_value=1; k.inputs['Detail'].default_value=3; l.new(p.outputs[0],k.inputs[0]); h=n.new('ShaderNodeMapRange'); h.inputs[1].default_value=.70; h.inputs[2].default_value=.76; h.inputs[4].default_value=.22; FINE.append((h.inputs[4],.22,0.)); l.new(k.outputs[0],h.inputs[0])
    a=n.new('ShaderNodeMath'); a.operation='MULTIPLY'; l.new(r.outputs[0],a.inputs[0]); l.new(q.outputs[0],a.inputs[1]); c=n.new('ShaderNodeMath'); c.operation='MAXIMUM'; l.new(a.outputs[0],c.inputs[0]); l.new(h.outputs[0],c.inputs[1])
    x=n.new('ShaderNodeMix'); x.data_type='RGBA'; x.inputs[7].default_value=(.46,.45,.43,1); l.new(c.outputs[0],x.inputs[0]); l.new(src,x.inputs[6]); l.new(x.outputs[2],b.inputs['Base Color'])
def join(obs,rot=(0,0,0)):
    """まとめて動かす親"""
    e=bpy.data.objects.new('root',None); link(e)
    for o in obs: 
        if o.parent is None: o.parent=e
    e.rotation_euler=rot.to_euler() if isinstance(rot,Matrix) else rot; return e

# ---- 12点
def hatchet(): join(gltf('hatchet',None,True),Matrix.Rotation(math.radians(42),3,'Y')@Matrix.Rotation(math.radians(90),3,'Z'))
def torch(): join(gltf('vintage_flashlight'),(0,0,math.radians(-52)))
def flask(): join(gltf('modified_thermos',None,True),(0,math.radians(7),math.radians(-24)))
def fish_can():
    st=mat('ブリキ',(.62,.61,.58),.32,1,.12,60,.10,500,wear=(.75,.74,.7),dirt=.5); lb=mat('缶の札',(1,1,1),.55,0,tex='can_label.png',bump=.25,bs=260,dirt=.35,coat=.15)
    R=.0425; h=.034; HIT=((.75,.020,.0022,.0085),(3.9,.012,.0014,.0060))
    lathe('胴',rnds([(0,0.0016),(R-.004,.0016),(R-.0032,0),(R+.0012,0),(R+.0012,.0024),(R,.0032),(R,h-.0032),(R+.0012,h-.0024),(R+.0012,h),(R-.0028,h),(R-.0034,h-.0034),(R-.009,h-.0034),(R-.0105,h-.0026),(R-.0125,h-.0034),(.020,h-.0034),(.018,h-.0029),(0,h-.0029)],.0006),st,160,dent=.035,sd=2,hit=HIT)
    lathe('札',[(R+.00025,.0046+i*(h-.0092)/16) for i in range(17)],lb,160,uv=True,dent=.035,sd=2,hit=HIT,lap=.00025)
    # 引き手
    c=bpy.data.curves.new('引き手','CURVE'); c.dimensions='3D'; c.bevel_depth=.0011; c.bevel_resolution=5; sp=c.splines.new('POLY'); sp.points.add(39); sp.use_cyclic_u=True
    for i in range(40): a=i*math.pi/20; sp.points[i].co=(.010+.0125*math.cos(a),.0085*math.sin(a),h-.0008+.0012*math.cos(a),1)
    c.materials.append(st); t=link(bpy.data.objects.new('引き手',c)); box('座',.017,.010,.0011,st,(-.009,0,h-.0016),.0004); lathe('鋲',rnds([(0,h+.0002),(.0026,h+.0002),(.003,h-.002)],.0008),st,32).location=(-.012,0,0)
    join([o for o in CUR.objects],(0,0,math.radians(89)))
def bandage():
    g=mat('ガーゼ',(.70,.665,.58),.92,0,.10,45,.5,900,dirt=.45,weave=46,sss=.15,spec=.2)
    W=.05; pts=[]; turns=13
    for i in range(turns*48):
        a=i/48*2*math.pi; r=.0055+.00148*i/48+.00022*noise.noise(Vector((i*.05,3,0))); pts.append((r*math.cos(a),r*math.sin(a)))
    x,y=pts[-1]; r0=math.hypot(x,y)
    for i in range(1,60):                       # ほどけた端は台に沿って伸びる
        t=i/59; a=-t*math.pi/2 if t<0 else 0; ang=2*math.pi-min(1,t*3)*math.pi/2 if False else None
        th=-min(1,t*2.6)*math.pi/2 if False else 0
        u=t*.085; b=min(u/r0,math.pi/2); px,pz=r0*math.cos(b)*1.004,-r0*math.sin(b)*1.004
        if u/r0>math.pi/2: k=u-r0*math.pi/2; px,pz=-k,-r0*1.004+.0016*math.sin(k*140)*min(1,k*60)
        pts.append((px,pz))
    v=[];f=[];K=20
    for i,(x,z) in enumerate(pts):
        for j in range(K+1):
            s=(j/K-.5)*W; e=.0007*noise.noise(Vector((i*.09,j*.0+9*(j>K/2),1)))*(abs(j/K-.5)*2)**6*2.2; q=.00025*noise.noise(Vector((i*.12,j*.5,7))); L=math.hypot(x,z) or 1; v.append((x*(1+q/L),s+e,z*(1+q/L)))
    for i in range(len(pts)-1):
        for j in range(K): a=i*(K+1)+j; f.append((a,a+1,a+K+2,a+K+1))
    me=bpy.data.meshes.new('包帯'); me.from_pydata(v,[],f); me.materials.append(g); u=me.uv_layers.new()
    for lp in me.loops: i,j=divmod(lp.vertex_index,K+1); u.data[lp.index].uv=(i*.022,j/K*1.0)
    for p in me.polygons: p.use_smooth=True
    o=link(bpy.data.objects.new('包帯',me)); s=o.modifiers.new('厚み','SOLIDIFY'); s.thickness=.0007
    cl=mat('留め具',(.5,.5,.5),.35,1,.1,80,.1,400); join([o],(0,0,math.radians(48)))
def antibiotic():
    foil=mat('アルミ箔',(.70,.71,.72),.34,1,.06,90,.55,420,dirt=.3); pl=mat('透明樹脂',(.92,.95,.96),.10,0,0,20,.05,90,dirt=0,trans=.0,alpha=.30,coat=1); r=mat('赤い殻',(.34,.035,.045),.28,0,.08,60,.04,300,dirt=.2,coat=.6); w=mat('白い殻',(.74,.70,.60),.32,0,.05,60,.04,300,dirt=.2,coat=.5); br=mat('破れた箔',(.55,.56,.57),.4,1,.1,90,.8,300)
    L,Wd=.098,.044; NX,NY=98,44; v=[];f=[]
    for j in range(NY+1):
        for i in range(NX+1):
            x,y=(i/NX-.5)*L,(j/NY-.5)*Wd; cx=max(0,abs(x)-(L/2-.005)); cy=max(0,abs(y)-(Wd/2-.005)); q=math.hypot(cx,cy)
            if q>.005: x-=math.copysign(cx*(1-.005/q),x); y-=math.copysign(cy*(1-.005/q),y)
            v.append((x,y,.0022*(x/L*2)**2+.0004*noise.noise(Vector((x*60,y*60,1)))))
    for j in range(NY):
        for i in range(NX): a=j*(NX+1)+i; f.append((a,a+1,a+NX+2,a+NX+1))
    me=bpy.data.meshes.new('シート'); me.from_pydata(v,[],f); me.materials.append(foil); [setattr(p,'use_smooth',True) for p in me.polygons]; o=link(bpy.data.objects.new('シート',me)); s=o.modifiers.new('厚み','SOLIDIFY'); s.thickness=.0005
    def pill(x,y,R,Ln,mt,z,half=None,top=False):
        bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=40,v_segments=24,radius=R)
        for q in bm.verts:
            q.co=Vector((q.co.z,q.co.x,q.co.y)); q.co.x+=math.copysign(Ln/2,q.co.x) if abs(q.co.x)>1e-7 else 0
        if half: bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(0,0,0),plane_no=(half,0,0),clear_inner=True)
        if top: bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(0,0,0),plane_no=(0,0,1),clear_inner=True)
        me=bpy.data.meshes.new('粒'); bm.to_mesh(me); bm.free(); me.materials.append(mt); [setattr(p,'use_smooth',True) for p in me.polygons]; k=link(bpy.data.objects.new('粒',me)); k.location=(x,y,z); return k
    for i in range(5):
        for j in range(2):
            x,y=(i-2)*.0185,(j-.5)*.0205; z=.0022*(x/L*2)**2+.0004; used=(i,j) in((4,0),(4,1),(3,1)); pill(x,y,.0050,.0065,pl,z,top=True).scale.z=1.35 if not used else .8
            if not used: pill(x,y,.0036,.0062,r,z+.0033,1); pill(x,y,.0033,.0062,w,z+.0033,-1)
            else:
                k=pill(x,y,.0042,.006,br,z-.0002,top=True); k.scale.z=.22
    join([o for o in CUR.objects],(math.radians(26),math.radians(-6),math.radians(24)))
def disinfectant():
    gl=mat('茶色のびん',(.16,.055,.012),.10,0,.2,20,.05,60,dirt=.3,coat=1,trans=.35); lb=mat('びんの札',(1,1,1),.8,tex='bottle_label.png',bump=.3,bs=300,dirt=.35); cp=mat('ふた',(.62,.60,.54),.42,0,.08,60,.1,300,dirt=.6)
    R=.027
    lathe('びん',rnds([(0,.002),(R-.005,.002),(R-.003,0),(R,.003),(R,.074),(R-.002,.082),(.013,.093),(.0115,.096),(.0115,.104)],.004,8),gl,128); lathe('中身',rnds([(0,.004),(R-.004,.004),(R-.004,.06),(0,.06)],.003),mat('液',(.10,.03,.008),.2,0,.1),64)
    lathe('札',[(R+.0003,.014+i*.05/12) for i in range(13)],lb,128,uv=True,lap=.0002)
    v=[];f=[];n=132
    for z in(.097,.0985,.1165,.118): 
        for i in range(n): a=i*2*math.pi/n; q=(.0148 if i%3 else .0141)-(.0012 if z in(.118,.097) else 0); v.append((q*math.cos(a),q*math.sin(a),z))
    for k in range(3):
        for i in range(n): f.append((k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i))
    f.append(tuple(range(3*n,4*n))); me=bpy.data.meshes.new('ふた'); me.from_pydata(v,[],f); me.materials.append(cp); o=link(bpy.data.objects.new('ふた',me)); lathe('輪',rnds([(.0118,.0935),(.0146,.0935),(.0146,.0962),(.0118,.0962)],.0006),cp)
    join([o for o in CUR.objects],(0,0,math.radians(160)))
def pistol_round():
    br=mat('真鍮',(.72,.46,.16),.24,1,.18,120,.10,500,wear=(.9,.7,.35),dirt=.5); cu=mat('銅',(.62,.27,.13),.28,1,.12,120,.08,500,dirt=.3); st=mat('雷管',(.60,.55,.42),.3,1,.1,90)
    def rd(loc,rot):
        b=lathe('薬莢',rnds([(0,.0007),(.0020,.0007),(.0023,0),(.0046,0),(.0050,.0004),(.0050,.0012),(.0043,.0016),(.0043,.0024),(.0050,.0030),(.00485,.0192),(.0046,.0192)],.0003),br,64); c=lathe('雷管',rnds([(0,-.0001),(.0019,-.0001),(.0021,.0008)],.0004),st,32)
        d=lathe('弾頭',[(.00455,.0185)]+[(.00455*math.cos(t)**.62,.0205+.0105*math.sin(t)) for t in[i*math.pi/2/20 for i in range(21)]],cu,64); e=join([b,c,d]); e.location=loc; e.rotation_euler=rot; return e
    es=[rd((x,y,0),(0,0,rnd.random()*6)) for x,y in((-.012,.006),(0,.010),(.0125,.004))]; es+=[rd((-.026,-.012,.005),(math.pi/2,0,math.radians(84))),rd((.012,-.013,.005),(math.pi/2,0,math.radians(56)))]
def matches():
    card=mat('札の紙',(1,1,1),.72,tex='matchbox.png',bump=.4,bs=200,dirt=.3); raw=mat('厚紙',(.46,.36,.24),.9,0,.15,40,.5,300,dirt=.6); stk=mat('すり板',(.07,.035,.025),.95,0,.3,200,1.0,700); wood=mat('軸木',(.66,.48,.28),.75,0,.2,300,.3,300,dirt=.5); hd=mat('頭薬',(.30,.045,.03),.8,0,.2,400,.8,900)
    L,Wd,Hh=.056,.038,.015; t=.0007
    top=box('上',L,Wd,t,card,(0,0,Hh/2),0); u=top.data.uv_layers.new()
    for lp in top.data.loops: c=top.data.vertices[lp.vertex_index].co; u.data[lp.index].uv=(c.x/L+.5,c.y/Wd+.5)
    box('下',L,Wd,t,raw,(0,0,-Hh/2),.0002)
    for s in(-1,1): box('脇',L,t,Hh,stk,(0,s*Wd/2,0),.0002)
    dx=.021
    box('底',L,Wd-.002,t,raw,(dx,0,-Hh/2+.0014),.0002)
    for s in(-1,1): box('枠',L,t,Hh-.004,raw,(dx,s*(Wd/2-.0016),-.0004),.0002); box('端',t,Wd-.003,Hh-.004,raw,(dx+s*L/2,0,-.0004),.0002)
    for k in range(12 if globals().get('LOW') else 46):
        y=(rnd.random()-.5)*(Wd-.008); z=-Hh/2+.0032+(k%5)*.0021; a=rnd.gauss(0,.035); o=box('軸',.043,.0019,.0019,wood,(dx+.0005+rnd.gauss(0,.0008),y,z),.0002,(rnd.random(),0,a)); q=lathe('頭',[(0,-.0025),(.0011,-.002),(.00165,-.0006),(.0016,.0008),(.0009,.0021),(0,.0024)],hd,16); q.rotation_euler=(0,math.pi/2,a); q.location=(dx+.0005+.0215*math.cos(a),y+.0215*math.sin(a),z)
    for x,y,a in((.012,-.034,.25),(-.012,-.040,-.12)): 
        box('こぼれた軸',.043,.0019,.0019,wood,(x,y,-Hh/2),.0002,(0,0,a)); q=lathe('頭',[(0,-.0025),(.0011,-.002),(.00165,-.0006),(.0016,.0008),(.0009,.0021),(0,.0024)],hd,16); q.rotation_euler=(0,math.pi/2,a); q.location=(x+.0215*math.cos(a),y+.0215*math.sin(a),-Hh/2)
    join([o for o in CUR.objects],(0,0,math.radians(-34)))
def cloth(name,poly,step,m,start,frames,bag=False,press=0,zfun=None,uvf=None,thick=.0015,stiff=.6,mass=.25):
    """平らな型紙から布を作り、縮めた形から広がらせて自然なしわを出す"""
    xs=[p[0] for p in poly]; ys=[p[1] for p in poly]; ins=[]
    def inside(x,y):
        c=False
        for (a,b),(d,e) in zip(poly,poly[1:]+poly[:1]):
            if (b>y)!=(e>y) and x<(d-a)*(y-b)/(e-b)+a: c=not c
        return c
    def dist(x,y): return min((Vector((x,y))-geometry.intersect_point_line(Vector((x,y)),Vector(a),Vector(b))[0]).length if 0<=geometry.intersect_point_line(Vector((x,y)),Vector(a),Vector(b))[1]<=1 else 9 for a,b in zip(poly,poly[1:]+poly[:1]))
    B=[]
    for a,b in zip(poly,poly[1:]+poly[:1]):
        k=max(1,round((Vector(b)-Vector(a)).length/step)); B+=[Vector(a).lerp(Vector(b),i/k) for i in range(k)]
    nb=len(B); y=min(ys); r=0
    while y<max(ys):
        x=min(xs)+(step/2 if r%2 else 0)
        while x<max(xs):
            q=(x+rnd.uniform(-.1,.1)*step,y+rnd.uniform(-.1,.1)*step)
            if inside(*q) and dist(*q)>step*.55: ins.append(Vector(q))
            x+=step
        y+=step*.866; r+=1
    P=B+ins; vv,_,ff,*_=geometry.delaunay_2d_cdt(P,[],[list(range(nb))],1,1e-6); n=len(vv)
    V=[(p.x,p.y,0) for p in vv]; F=[tuple(q) for q in ff]
    if bag: V+=[(p.x,p.y,-.004) for p in vv]; F+=[tuple(i+n for i in reversed(q)) for q in ff]; F+=[(i,i+n,(i+1)%nb+n,(i+1)%nb) for i in range(nb)]
    me=bpy.data.meshes.new(name); me.from_pydata(V,[],F); me.materials.append(m); u=me.uv_layers.new()
    for lp in me.loops: c=V[lp.vertex_index]; u.data[lp.index].uv=uvf(c[0],c[1])
    for p in me.polygons: p.use_smooth=True
    o=link(bpy.data.objects.new(name,me)); o.shape_key_add(name='型紙'); k=o.shape_key_add(name='縮み'); k.value=1
    for i,c in enumerate(V): z=(zfun(c[0],c[1]) if zfun else 0); k.data[i].co=(c[0]*start,c[1]*start,.02+z+c[2]*2)
    md=o.modifiers.new('布','CLOTH'); s=md.settings; s.quality=6; s.mass=mass; s.tension_stiffness=25; s.compression_stiffness=25; s.shear_stiffness=8; s.bending_stiffness=stiff; s.air_damping=3; s.rest_shape_key=o.data.shape_keys.key_blocks['型紙']
    s.use_pressure=bool(press); s.uniform_pressure_force=press
    c=md.collision_settings; c.use_self_collision=True; c.self_distance_min=.003; c.distance_min=.003; c.collision_quality=4; md.point_cache.frame_end=frames
    bpy.ops.mesh.primitive_plane_add(size=6); fl=bpy.context.object
    for cc in list(fl.users_collection): cc.objects.unlink(fl)
    CUR.objects.link(fl); fl.modifiers.new('c','COLLISION'); fl.collision.cloth_friction=20; S.frame_end=frames
    for fr in range(1,frames+1): S.frame_set(fr)
    dg=bpy.context.evaluated_depsgraph_get(); nm=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); q=link(bpy.data.objects.new(name,nm)); bpy.data.objects.remove(o); bpy.data.objects.remove(fl); S.frame_set(1)
    d=q.modifiers.new('なめらか','SUBSURF'); d.levels=d.render_levels=2
    if not bag: z=q.modifiers.new('厚み','SOLIDIFY'); z.thickness=thick
    print('CLOTH',name,len(nm.vertices),[round(x,3) for x in q.dimensions]); return q
def rag():
    m=mat('古い木綿',(.40,.385,.34),.95,0,.35,14,.5,700,dirt=.5,weave=55,sss=.05,spec=.15); w=.17; sd=5
    pl=[(-w,-w),(-w*.3,-w*1.02),(w*.4,-w*.97),(w,-w),(w*1.02,.0),(w*.97,w),(0,w*1.03),(-w,w*.98),(-w*.98,0)]
    cloth('布',pl,.0085,m,.52,55,zfun=lambda x,y:.05*noise.noise(Vector((x*13,y*13,sd)))+.05*noise.noise(Vector((x*6,y*6,1))),uvf=lambda x,y:(x*9,y*9),stiff=.25,mass=.2).rotation_euler=(0,0,.5)
VIEW={'hatchet':(12,0),'pistol':(10,0),'torch':(20,0),'flask':(12,0),'fish_can':(30,0),'bandage':(24,0),'antibiotic':(38,0),'disinfectant':(12,0),'pistol_round':(24,0),'matches':(36,0),'rag':(48,0),'oilskin':(72,0)}
exec(open(HERE+'/items2.py').read()); exec(open(HERE+'/items3.py').read()); exec(open(HERE+'/items4.py').read())
for _f in('kit','food'): exec(compile(open(ROOT+'/Tools/items/'+_f+'.py').read(),_f+'.py','exec'))      # 2026-12-30 以降に足した品物
ITEMS=MORE+[fish_can,bandage,antibiotic,disinfectant,pistol_round,matches,rag]
# 光：左上の大きな柔らかい光、右奥の縁取り、弱い手前の光。暗い画面でも輪郭が沈まない
w=bpy.data.worlds.new('w'); S.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.75,.85,1,1); w.node_tree.nodes['Background'].inputs[1].default_value=.16
RIG=bpy.data.collections.new('光とカメラ'); S.collection.children.link(RIG)
def area(n,p,sz,e,c):
    l=bpy.data.lights.new(n,'AREA'); l.shape='RECTANGLE'; l.size,l.size_y=sz; l.energy=e; l.color=c; o=bpy.data.objects.new(n,l); o.location=p; o.rotation_euler=(-Vector(p)).to_track_quat('-Z','Y').to_euler(); RIG.objects.link(o)
area('主光',(-1.3,-1.1,1.7),(.8,.6),46,(1,.96,.9)); area('縁右',(1.5,1.3,.7),(.22,2.0),62,(.84,.92,1)); area('縁左',(-1.6,1.2,.5),(.2,2.0),52,(.9,.95,1)); area('縁上',(0,1.7,1.7),(1.8,.22),52,(.92,.96,1)); area('手前',(1.5,-2.2,.3),(.5,1.6),13,(.9,.95,1))
cd=bpy.data.cameras.new('カメラ'); cd.lens=110; cam=bpy.data.objects.new('カメラ',cd); RIG.objects.link(cam); S.camera=cam
S.render.engine='CYCLES'; S.cycles.samples=SPP; S.cycles.use_denoising=True; S.render.film_transparent=True; S.cycles.film_transparent_glass=False; S.render.resolution_x=S.render.resolution_y=RES
try:
    pr=bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type='METAL'; pr.get_devices(); [setattr(d,'use',True) for d in pr.devices]; S.cycles.device='GPU'
except Exception as e: print('CPU',e)
S.view_settings.view_transform='AgX'; S.view_settings.look='AgX - Medium High Contrast'; S.view_settings.exposure=1.15; S.render.image_settings.file_format='PNG'; S.render.image_settings.color_mode='RGBA'
cols={}
for fn in ITEMS:
    k=fn.__name__
    if A and k not in A: continue
    CUR=bpy.data.collections.new(k); S.collection.children.link(CUR); cols[k]=CUR; fn(); bpy.context.view_layer.update()
    # 大きさをそろえる：長い辺を1にして中心を原点へ
    dg=bpy.context.evaluated_depsgraph_get(); P=[]
    for o in CUR.all_objects:
        if o.type in('MESH','CURVE'): e=o.evaluated_get(dg); me=e.to_mesh(); P+=[o.matrix_world@v.co for v in me.vertices]; e.to_mesh_clear()
    lo=Vector(min(p[i] for p in P) for i in range(3)); hi=Vector(max(p[i] for p in P) for i in range(3)); s=1/max(hi-lo); e=bpy.data.objects.new(k+'_台',None); CUR.objects.link(e)
    for o in CUR.objects:
        if o.parent is None and o!=e: o.parent=e
    # 質感の細かさは実寸で決めているので、物は動かさず光とカメラを縮めて合わせる
    c=(lo+hi)/2; e.location=-c; size=max(hi-lo); P=[p-c for p in P]
    for o in RIG.objects:
        if o.type=='LIGHT':
            if 'p' not in o: o['p']=list(o.location); o['e']=o.data.energy; o['a'],o['b']=o.data.size,o.data.size_y
            o.location=Vector(o['p'])*size; o.data.energy=o['e']*size*size/10; o.data.size,o.data.size_y=o['a']*size,o['b']*size
    a=math.radians(VIEW[k][0]); d=Vector((0,-math.cos(a),math.sin(a))); cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler(); cam.location=d*size*4; cd.clip_start=size*.01; cd.clip_end=size*50; bpy.context.view_layer.update()
    co,_=cam.camera_fit_coords(bpy.context.evaluated_depsgraph_get(),[x for p in P for x in p]); cam.location=co+(co-Vector((0,0,0)))*0+cam.rotation_euler.to_matrix()@Vector((0,0,size*.28))
    for q in cols.values(): q.hide_render=q is not CUR; q.hide_viewport=q is not CUR
    S.render.filepath=OUT+k+'.png'; bpy.ops.render.render(write_still=True)
    for q,v,f in FINE: q.default_value=v*f      # 64pt ほどで見せる絵：細かな凹凸と擦れを弱める
    S.render.resolution_x=S.render.resolution_y=384; S.render.filepath=HERE+'/render_small/'+k+'.png'; bpy.ops.render.render(write_still=True); S.render.resolution_x=S.render.resolution_y=RES
    FINE.clear(); print('DONE',k,flush=True)
if not A: bpy.ops.wm.save_as_mainfile(filepath=HERE+'/items.blend',relative_remap=True)
