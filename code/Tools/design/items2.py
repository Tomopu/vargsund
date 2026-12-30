"""独自に設計した拳銃と、厚手の雨着。items.py から読み込まれ、同じ道具箱を使う。寸法は docs/design/pistol.md"""
def smooth(o,deg=35):
    bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-6); bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    for e in bm.edges: e.smooth=not(len(e.link_faces)==2 and e.calc_face_angle(0)>math.radians(deg))
    for f in bm.faces: f.smooth=True
    bm.to_mesh(o.data); bm.free()
def solid(name,c,m,deg):
    o=bpy.data.objects.new(name,c); link(o); bpy.context.view_layer.update(); me=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o); me.materials.clear(); me.materials.append(m); o=link(bpy.data.objects.new(name,me)); smooth(o,deg); return o
def extrude(name,poly,w,m,bv=.0012,y=0,seg=2,holes=()):
    """XZ 平面の輪郭を Y 方向に厚み w で立てる"""
    c=bpy.data.curves.new(name,'CURVE'); c.dimensions='2D'; c.fill_mode='BOTH'; c.extrude=max(1e-5,w/2-bv); c.bevel_depth=bv; c.bevel_resolution=max(0,seg-1); c.offset=-bv
    for p in(poly,*holes):
        s=c.splines.new('POLY'); s.points.add(len(p)-1); s.use_cyclic_u=True
        for q,(x,z) in zip(s.points,p): q.co=(x,z,0,1)
    o=solid(name,c,m,35); o.data.transform(Matrix.Translation((0,y,0))@Matrix.Rotation(math.pi/2,4,'X')); return o
def curve(poly,r=.004,k=4):
    o=[];n=len(poly)
    for i in range(n):
        b=Vector(poly[i][:2]); a,c=Vector(poly[i-1][:2]),Vector(poly[(i+1)%n][:2]); q=min(poly[i][2] if len(poly[i])>2 else r,(a-b).length*.48,(c-b).length*.48)
        P,Q=b+(a-b).normalized()*q,b+(c-b).normalized()*q; o+=[tuple(P.lerp(b,t).lerp(b.lerp(Q,t),t)) for t in[j/k for j in range(k+1)]]
    return o
def tube(name,pts,r,m,cyc=False,res=2):
    c=bpy.data.curves.new(name,'CURVE'); c.dimensions='3D'; c.bevel_depth=r; c.bevel_resolution=res; c.use_fill_caps=True; s=c.splines.new('POLY'); s.points.add(len(pts)-1); s.use_cyclic_u=cyc
    for q,p in zip(s.points,pts): q.co=(*p,1)
    return solid(name,c,m,60)
def turn(o,rot,loc=(0,0,0)): o.rotation_euler=rot; o.location=loc; return o
STEEL=lambda:mat('黒染めの鋼',(.105,.112,.12),.38,.85,.07,18,.10,700,wear=(.50,.50,.48),dirt=.3,edge=.0011)
RAW=lambda:mat('磨いた鋼',(.42,.43,.44),.30,1,.05,18,.10,700,wear=(.75,.75,.72),dirt=.35,edge=.0010)
def pistol():
    """港の自動拳銃：楕円の抜きが並ぶ砲身覆い、銃口の下まで続く一体の指守り、後ろだけ動く短い遊底と引き輪、綱を巻いた握り"""
    st,rw=STEEL(),RAW(); wd=mat('油の染みた木',(.26,.13,.058),.52,0,.34,60,.30,240,wear=(.44,.28,.16),dirt=.4,coat=.12,edge=.0012); cd=mat('タールを引いた綱',(.21,.17,.115),.85,0,.3,120,.5,700,dirt=.5)
    slot=lambda x:[(x+.0095*math.cos(t),.0465+.0038*math.sin(t)) for t in[i*math.pi/7 for i in range(14)]]
    extrude('砲身覆い',curve([(-.020,.034),(.118,.034,.004),(.134,.041,.003),(.134,.053,.003),(.122,.059,.003),(-.020,.059)],.002,2),.025,st,.0022,holes=[slot(x) for x in(.030,.058,.086)])
    turn(lathe('砲身',rnds([(0,0),(.0078,0),(.0078,.150),(.0062,.1525),(.0046,.1525),(.0046,.140),(0,.140)],.0008,2),rw,20),(0,math.pi/2,0),(-.010,0,.0465))
    extrude('遊底',curve([(-.072,.036,.006),(-.018,.034),(-.018,.0605,.003),(-.052,.0605,.010),(-.074,.052,.006)],.003,3),.029,rw,.0024)
    for i in range(5): extrude('滑り止め',[(-.060+i*.0062,.038),(-.0578+i*.0062,.038),(-.0545+i*.0062,.0555),(-.0567+i*.0062,.0555)],.0302,st,.0004,seg=1)
    tube('引き輪',[(-.081+.0092*math.cos(t),0,.046+.0092*math.sin(t)) for t in[i*math.pi/10 for i in range(20)]],.0021,rw,True)
    out=[(-.066,.0345,.003),(-.070,.022,.008),(-.058,.006,.012),(-.075,-.068,.010),(-.071,-.078,.004),(-.034,-.083,.006),(-.029,-.066,.008),(-.020,-.038,.010),(.036,-.036,.016),(.072,.004,.020),(.120,.021,.010),(.124,.0335,.003)]
    inn=[(-.013,.020,.006),(-.016,-.026,.008),(.031,-.026,.012),(.060,.008,.014),(.060,.020,.005)]
    extrude('枠',curve(out,.004,3),.021,st,.0022,holes=[curve(inn,.005,3)])
    extrude('引き金',curve([(.006,.022),(.013,.022),(.010,.004,.008),(.015,-.014,.003),(.010,-.015,.002),(.003,.002,.010)],.002,3),.007,rw,.0012)
    for s in(-1,1): extrude('握り板',curve([(-.053,.020,.004),(-.024,.018,.006),(-.029,-.030,.01),(-.040,-.070,.004),(-.067,-.066,.004),(-.052,.004,.012)],.004,3),.0062,wd,.0022,y=s*.0128)
    a,b=Vector((-.0405,0,-.004)),Vector((-.0525,0,-.054)); u=(b-a).normalized().cross(Vector((0,1,0))).normalized(); N=14*12
    tube('綱',[tuple(a.lerp(b,i/N)+u*.0205*math.cos(i/12*2*math.pi)+Vector((0,.0172*math.sin(i/12*2*math.pi),0))) for i in range(N+1)],.00165,cd,res=1)
    for x,z in((-.040,.0125),(-.0545,-.0625)):
        for s in(-1,1): turn(lathe('鋲',rnds([(0,.0012),(.0030,.0012),(.0036,-.001)],.0006,2),rw,14),(s*-math.pi/2,0,0),(x,s*.0160,z))
    extrude('照星',curve([(.108,.058),(.126,.058),(.124,.0665,.002),(.119,.0665,.002)],.001,2),.004,st,.0006,seg=1)
    for s in(-1,1): extrude('照門',curve([(-.050,.060),(-.036,.060),(-.040,.0668),(-.050,.0668)],.001,2),.0045,st,.0006,y=s*.0052,seg=1)
    turn(lathe('安全子',rnds([(0,.0028),(.0044,.0028),(.0044,-.001)],.0008,2),rw,16),(math.pi/2,0,0),(-.028,-.0118,.027)); extrude('安全子の腕',curve([(-.029,.0245),(-.012,.0255),(-.012,.029),(-.029,.0295)],.0015,2),.003,rw,.0006,y=-.0135,seg=1)
    tube('吊り輪',[(-.070,.0055*math.cos(t),-.084+.0055*math.sin(t)) for t in[i*math.pi/7 for i in range(14)]],.0013,rw,True,1)
    if os.environ.get('GAME'): game('pistol',5000)
    join([o for o in CUR.objects],(math.radians(4),0,math.radians(-18)))
def game(k,limit):
    """手に持たせる軽い形：面を減らし、1枚の質感（1024）に焼き、FBX と glTF で書き出す。原点は握りの中心、前が +X、上が +Z"""
    S.collection.children.link(CUR) if CUR.name not in S.collection.children else None
    for o in bpy.context.view_layer.objects: o.select_set(False)
    cp=[]
    for o in list(CUR.objects): q=o.copy(); q.data=o.data.copy(); link(q); cp.append(q)
    for q in cp: q.select_set(True)
    bpy.context.view_layer.objects.active=cp[0]; bpy.ops.object.convert(target='MESH'); bpy.ops.object.join(); g=bpy.context.object; g.name=k+'_game'; bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    n=sum(len(p.vertices)-2 for p in g.data.polygons)
    if n>limit: d=g.modifiers.new('d','DECIMATE'); d.ratio=limit*.97/n; bpy.ops.object.modifier_apply(modifier='d')
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.006); bpy.ops.object.mode_set(mode='OBJECT')
    S.render.engine='CYCLES'; S.cycles.samples=24; S.render.bake.margin=6; D=HERE+'/game/'; os.makedirs(D,exist_ok=True); im={}
    def bake(tag,kind,noncolor):
        i=bpy.data.images.new(f'{k}_{tag}',1024,1024); i.colorspace_settings.name='Non-Color' if noncolor else 'sRGB'
        for s in g.material_slots: nt=s.material.node_tree; x=nt.nodes.new('ShaderNodeTexImage'); x.image=i; nt.nodes.active=x
        bpy.ops.object.bake(type=kind); i.filepath_raw=D+f'{k}_{tag}.png'; i.file_format='PNG'; i.save(); im[tag]=i
    def emit(sock):
        un=[]
        for s in g.material_slots:
            nt=s.material.node_tree; b=nt.nodes['Principled BSDF']; o=nt.nodes['Material Output']; e=nt.nodes.new('ShaderNodeEmission'); I=b.inputs[sock]
            if I.links: nt.links.new(I.links[0].from_socket,e.inputs[0])
            else: v=I.default_value; e.inputs[0].default_value=(v,v,v,1) if isinstance(v,float) else v
            nt.links.new(e.outputs[0],o.inputs[0]); un.append((nt,b,o))
        return un
    bake('normal','NORMAL',True)
    for tag,sock,nc in(('color','Base Color',False),('roughness','Roughness',True),('metallic','Metallic',True)):
        u=emit(sock); bake(tag,'EMIT',nc)
        for nt,b,o in u: nt.links.new(b.outputs[0],o.inputs[0])
    m=bpy.data.materials.new(k+'_game'); m.use_nodes=True; nt=m.node_tree; b=nt.nodes['Principled BSDF']
    for tag,sock in(('color','Base Color'),('roughness','Roughness'),('metallic','Metallic')): x=nt.nodes.new('ShaderNodeTexImage'); x.image=im[tag]; nt.links.new(x.outputs[0],b.inputs[sock])
    x=nt.nodes.new('ShaderNodeTexImage'); x.image=im['normal']; nm=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(x.outputs[0],nm.inputs[1]); nt.links.new(nm.outputs[0],b.inputs['Normal'])
    g.data.materials.clear(); g.data.materials.append(m)
    for p in g.data.polygons: p.material_index=0
    for o in bpy.context.view_layer.objects: o.select_set(o==g)
    bpy.ops.export_scene.fbx(filepath=D+k+'.fbx',use_selection=True,axis_forward='-Z',axis_up='Y',path_mode='RELATIVE',mesh_smooth_type='FACE'); bpy.ops.export_scene.gltf(filepath=D+k+'.glb',use_selection=True,export_format='GLB')
    print('GAME',k,sum(len(p.vertices)-2 for p in g.data.polygons),[round(v,3) for v in g.dimensions]); bpy.data.objects.remove(g)
COATP=[(.0,-.43),(.15,-.432),(.315,-.425),(.312,-.2),(.292,.02),(.30,.035),(.40,-.06),(.565,-.262),(.60,-.285),(.70,-.215),(.695,-.18),(.56,.02),(.43,.18),(.35,.26),(.24,.315),(.13,.345),(.07,.325),(0,.315)]
def oilskin():
    m=mat('厚い油引きの布',(1,1,1),.58,0,tex='oilskin_color.png',height='oilskin_height.png',hs=1.0,bump=.22,bs=520,dirt=.5,coat=.06); pl=(COATP+[(-x,y) for x,y in reversed(COATP[1:-1])])[::-1]
    sl=lambda x:min(1,max(0,(abs(x)-.24)/.12)); z=lambda x,y:.050*(noise.noise(Vector((x*2.6+3,y*2.1,2)))+.55*sl(x)*math.sin((abs(x)*.75-y*.6)*34+3))   # 大きなしわだけ
    j=cloth('胴',pl,.0165,m,.965,40,True,.9,z,lambda x,y:((x+.75)/1.5,(y+.55)/1.1),stiff=9,mass=.5)
    hd=mat('頭巾',(.30,.175,.045),.58,0,.14,8,.22,520,dirt=.5,coat=.06); a=[(.165*math.sin(t)*(1 if math.cos(t)<0 else .9),.385+.145*math.cos(t)) for t in[i*2*math.pi/28 for i in range(28)]]; k=cloth('頭巾',a,.014,hd,.95,30,True,.9,lambda x,y:.05*noise.noise(Vector((x*5,y*6,8))),lambda x,y:(x*4,y*4),stiff=6); k.location.z=-.010
    b=[(.085*math.sin(t),.300+(.040 if math.cos(t)>0 else .030)*math.cos(t)) for t in[i*2*math.pi/24 for i in range(24)]]; q=cloth('襟の内側',b,.010,mat('裏地',(.045,.05,.05),.9,0,.3,30,.4,500),.97,16,False,0,None,lambda x,y:(x*8,y*8)); q.location.z=.034
    bt=mat('真鍮の留め具',(.42,.30,.13),.35,1,.2,60,.1,300,wear=(.7,.55,.3)); ev=j.evaluated_get(bpy.context.evaluated_depsgraph_get())
    for y in(.22,.10,-.02,-.14,-.26,-.36):
        ok,p,n,_=ev.ray_cast(Vector((.005,y,1)),Vector((0,0,-1)))
        if ok: b=lathe('留め具',rnds([(0,.0022),(.0051,.0022),(.006,.0042),(.0083,.0042),(.0089,.0015),(.0077,-.002)],.0008),bt,40); b.location=p; b.rotation_mode='QUATERNION'; b.rotation_quaternion=Vector((0,0,1)).rotation_difference(n)
# ---- 着る物。型紙から布を作り、縫い付けた当て布と金具を載せる
def loft(name,rings,m,deg=50):
    n=len(rings[0]); me=bpy.data.meshes.new(name); me.from_pydata([tuple(p) for r in rings for p in r],[],[(i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(len(rings)-1) for j in range(n)]+[tuple(reversed(range(n))),tuple(range((len(rings)-1)*n,len(rings)*n))]); me.materials.append(m); o=link(bpy.data.objects.new(name,me)); smooth(o,deg); return o
def ell(c,a,b,n=32,p=2,ax='z'):
    r=[]
    for i in range(n):
        t=2*math.pi*i/n; x=a*math.copysign(abs(math.cos(t))**(2/p),math.cos(t)); y=b*math.copysign(abs(math.sin(t))**(2/p),math.sin(t)); r.append(Vector(c)+(Vector((x,y,0)) if ax=='z' else Vector((0,x,y))))
    return r
def flat(name,half,m,step=.013,start=.95,amp=.03,fr=4,stiff=4,press=.8,sd=1,frames=36):
    pl=(half+[(-x,y) for x,y in reversed(half) if x>1e-6])[::-1]; return cloth(name,pl,step,m,start,frames,True,press,lambda x,y:amp*noise.noise(Vector((x*fr+sd,y*fr,sd))),lambda x,y:(x*8,y*8),stiff=stiff,mass=.4)
def on(j,poly,m,th=.004,dz=.0005):
    """布の面に沿わせて当て布を縫い付ける"""
    ev=j.evaluated_get(bpy.context.evaluated_depsgraph_get()); xs=[p[0] for p in poly]; ys=[p[1] for p in poly]; N=14; v=[]
    for a in range(N+1):
        for b in range(N+1):
            # 四角形の型紙を双一次で割る
            s,t=a/N,b/N; A,B,C,D=[Vector(p) for p in poly]; q=A*(1-s)*(1-t)+B*s*(1-t)+C*s*t+D*(1-s)*t; ok,p,_,_=ev.ray_cast(Vector((q.x,q.y,1)),Vector((0,0,-1))); v.append((q.x,q.y,(p.z if ok else .01)+dz+th*(min(1,min(s,1-s,t,1-t)*N*.8))**.5))
    me=bpy.data.meshes.new('当て布'); me.from_pydata(v,[],[(a*(N+1)+b,(a+1)*(N+1)+b,(a+1)*(N+1)+b+1,a*(N+1)+b+1) for a in range(N) for b in range(N)]); me.materials.append(m); o=link(bpy.data.objects.new('当て布',me)); smooth(o,70); q=o.modifiers.new('s','SUBSURF'); q.levels=q.render_levels=1; return o
def sew(j,pts,m,r=.0012,gap=.010,ln=.006):
    ev=j.evaluated_get(bpy.context.evaluated_depsgraph_get())
    for a,b in zip(pts,pts[1:]):
        a,b=Vector(a),Vector(b); L=(b-a).length
        for k in range(int(L/gap)):
            P=[]
            for t in(k*gap/L,(k*gap+ln/2)/L,(k*gap+ln)/L): q=a.lerp(b,t); ok,p,_,_=ev.ray_cast(Vector((q.x,q.y,1)),Vector((0,0,-1))); P.append((q.x,q.y,(p.z if ok else .01)+.0006))
            tube('糸',P,r,m,res=1)
def studs(j,pts,m,r=.0075):
    ev=j.evaluated_get(bpy.context.evaluated_depsgraph_get())
    for x,y in pts:
        ok,p,n,_=ev.ray_cast(Vector((x,y,1)),Vector((0,0,-1)))
        if ok: b=lathe('留め具',rnds([(0,.0024),(r*.6,.0024),(r*.72,.0044),(r,.0044),(r*1.07,.0015),(r*.9,-.002)],.0008),m,36); b.location=p; b.rotation_mode='QUATERNION'; b.rotation_quaternion=Vector((0,0,1)).rotation_difference(n)
THREAD=lambda c=(.42,.37,.27):mat('縫い糸',c,.9,0,.2,200,.3,900,dirt=.3)
def thick_trousers():
    m=mat('厚い綾織り',(.115,.125,.105),.93,0,.20,10,.55,760,wear=(.27,.27,.22),dirt=.55,spec=.2,weave=26); p2=mat('ひざの当て布',(.080,.085,.075),.9,0,.2,14,.6,760,wear=(.22,.22,.19),dirt=.6,spec=.2); tn=THREAD()
    j=flat('脚',[(0,.50),(.19,.50),(.235,.38),(.255,.26),(.245,0),(.225,-.30),(.215,-.50),(.075,-.50),(.055,-.20),(.022,.12),(0,.155)],m,.0155,.95,.045,3.4,5,.9,2)
    for s in(-1,1): on(j,[(s*.085,-.17),(s*.215,-.17),(s*.225,.03),(s*.075,.03)],p2,.0045); sew(j,[(s*.075,-.18),(s*.225,-.18),(s*.235,.04),(s*.065,.04),(s*.075,-.18)],tn); sew(j,[(s*.13,.45),(s*.225,.33)],tn); on(j,[(s*.10,.455),(s*.118,.455),(s*.118,.515),(s*.10,.515)],m,.006)
    on(j,[(-.186,.462),(.186,.462),(.186,.500),(-.186,.500)],m,.0035); sew(j,[(-.186,.455),(.186,.455)],tn); sew(j,[(.028,.455),(.028,.26),(0,.18)],tn); studs(j,[(0,.482)],mat('真鍮',(.42,.30,.13),.35,1,.2,60,.1,300,wear=(.7,.55,.3)),.0095)
def wool_coat():
    m=mat('毛織り',(.040,.050,.066),.98,0,.22,240,1.0,820,wear=(.10,.12,.15),dirt=.5,spec=.1); p2=mat('当て布',(.030,.038,.052),.98,0,.22,240,1.0,820,wear=(.09,.11,.14),dirt=.5,spec=.1); tn=THREAD((.16,.18,.21)); bt=mat('角の留め具',(.30,.19,.10),.32,0,.45,90,.08,300,wear=(.35,.23,.14),coat=.4)
    j=flat('胴',COATP,m,.0165,.95,.045,2.8,6,.9,7,38)
    for s in(-1,1):
        on(j,[(s*.09,-.36),(s*.265,-.36),(s*.265,-.17),(s*.09,-.17)],p2,.008); on(j,[(s*.082,-.215),(s*.273,-.215),(s*.273,-.155),(s*.082,-.155)],p2,.013); on(j,[(s*.020,.10),(s*.075,.13),(s*.205,.265),(s*.055,.315)],p2,.012); sew(j,[(s*.285,.03),(s*.262,.14),(s*.225,.29)],tn)
    fr=on(j,[(-.075,-.425),(.052,-.425),(.040,.12),(-.060,.12)],p2,.007); studs(fr,[(x,y) for y in(.06,-.05,-.16,-.27,-.37) for x in(-.050,.026)],bt,.0155)
    b=[(.070*math.sin(t),.305+(.032 if math.cos(t)>0 else .022)*math.cos(t)) for t in[i*2*math.pi/24 for i in range(24)]]; q=cloth('襟の内側',b,.010,mat('裏地',(.11,.06,.05),.75,0,.3,30,.3,500),.97,14,False,0,None,lambda x,y:(x*8,y*8)); q.location.z=.036
def work_vest():
    m=mat('厚い帆布',(.205,.150,.085),.94,0,.20,10,.5,720,wear=(.40,.32,.20),dirt=.55,spec=.2,weave=24); p2=mat('当て布',(.165,.118,.066),.94,0,.2,14,.55,760,wear=(.36,.29,.19),dirt=.5,spec=.2,weave=24); tn=THREAD(); br=mat('鈍い金具',(.34,.32,.27),.38,1,.15,60,.12,400,wear=(.7,.67,.58))
    j=flat('身頃',[(0,-.34),(.285,-.34),(.290,-.02),(.235,.06),(.205,.18),(.215,.30),(.245,.385),(.105,.415),(.06,.26),(0,.12)],m,.014,.955,.035,3.6,5,.9,4)
    for s in(-1,1): 
        on(j,[(s*.055,-.30),(s*.245,-.30),(s*.245,-.12),(s*.055,-.12)],p2,.010); on(j,[(s*.050,-.165),(s*.250,-.165),(s*.250,-.095),(s*.050,-.095)],p2,.014); studs(j,[(s*.150,-.142)],br,.008); on(j,[(s*.075,.02),(s*.195,.02),(s*.190,.15),(s*.075,.15)],p2,.008); sew(j,[(s*.075,.11),(s*.195,.11)],tn); sew(j,[(s*.24,.375),(s*.205,.30),(s*.195,.18),(s*.225,.065)],tn)
    on(j,[(-.012,-.335),(.012,-.335),(.012,.13),(-.012,.13)],p2,.004); sew(j,[(-.28,-.325),(.28,-.325)],tn); studs(j,[(0,y) for y in(-.29,-.20,-.11,-.02,.07)],br,.0075)
def melt(name,balls,m,vox,it=8):
    """球の連なりを1つのなめらかな形に溶かす。balls: (始点, 終点, 始めの半径, 終わりの半径, 厚みの比)"""
    bm=bmesh.new()
    for a,b,r0,r1,fl in balls:
        a,b=Vector(a),Vector(b); n=max(2,int((b-a).length/(min(r0,r1)*.35))+1)
        for i in range(n+1): t=i/n; g=bmesh.ops.create_icosphere(bm,subdivisions=2,radius=r0+(r1-r0)*t); bmesh.ops.scale(bm,vec=(1,1,fl),verts=g['verts']); bmesh.ops.translate(bm,vec=a.lerp(b,t),verts=g['verts'])
    me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o=link(bpy.data.objects.new(name,me)); q=o.modifiers.new('r','REMESH'); q.mode='VOXEL'; q.voxel_size=vox; q=o.modifiers.new('s','SMOOTH'); q.iterations=it; q.factor=.5; bpy.context.view_layer.update()
    me=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o); me.materials.clear(); me.materials.append(m); o=link(bpy.data.objects.new(name,me)); [setattr(p,'use_smooth',True) for p in me.polygons]; return o
def work_gloves():
    m=mat('革',(.36,.235,.115),.60,0,.18,30,.45,620,wear=(.55,.42,.25),dirt=.6,coat=.08); cf=mat('袖口の布',(.105,.125,.14),.95,0,.2,60,.6,900,dirt=.5,spec=.2); tn=THREAD((.60,.52,.38)); F=.62
    for k,(dx,dy,rz,x) in enumerate(((-.058,.004,.14,1),(.062,-.016,-.20,-1))):
        n0=set(CUR.objects); v=lambda a,b:(x*a,b,.018)
        o=melt('手',[(v(-.022,-.045),v(.020,-.045),.027,.027,F),(v(-.024,-.012),v(.024,-.012),.026,.026,F),(v(-.024,.010),v(.026,.010),.022,.022,F),(v(-.036,.012),v(-.047,.062),.0125,.0112,.95),(v(-.013,.018),v(-.018,.088),.0132,.0118,.95),(v(.010,.018),v(.011,.094),.0132,.0118,.95),(v(.031,.012),v(.040,.078),.0130,.0116,.95),(v(.030,-.035),v(.060,-.008),.0170,.0145,.85),(v(.060,-.008),v(.076,.022),.0145,.0125,.9),(v(-.018,-.090),v(-.024,.008),.024,.022,F),(v(.016,-.090),v(.024,.008),.024,.022,F),(v(0,-.090),v(0,.008),.026,.026,F)],m,.0019,10)
        for q in o.data.vertices:        # 指の節と手のひらの大きなしわ
            c=q.co; q.co+=q.normal*(.0007*noise.noise(Vector((c.x*70+k*9,c.y*46,c.z*60))))
        c=melt('袖口',[(v(-.024,-.088+.0066*i-.0396),v(.022,-.088+.0066*i-.0396),.0335-.0004*i,.0335-.0004*i,.70) for i in range(7)],cf,.0021,6)
        for y in(-.070,-.140): sew(c,[(x*-.044,y),(x*.042,y)],tn,.0007,.0055,.0034)
        for a,b in((-.026,-.021),(-.001,-.001),(.022,.019)): sew(o,[(x*a,.006),(x*b,-.050)],tn,.0008,.0055,.0034)
        e=bpy.data.objects.new('片手',None); link(e)
        for q in list(CUR.objects):
            if q not in n0 and q!=e and q.parent is None: q.parent=e
        e.location=(dx,dy,0); e.rotation_euler=(0,0,rz)
def wool_cap():
    m=mat('毛糸',(.150,.175,.195),.98,0,.24,60,1.0,620,wear=(.32,.35,.37),dirt=.55,spec=.1); R=.088; v=[];f=[];NA=288; pr=[(.0,.986),(.022,.985),(.045,.965),(.066,.925),(.081,.86),(.0885,.77),(.0905,.66),(.0905,.55),(.0905,.47),(.0965,.455),(.0985,.40),(.0985,.20),(.0975,.06),(.0930,.02),(.0885,.05),(.0870,.20)]; q=[]
    for (r0,z0),(r1,z1) in zip(pr,pr[1:]): q+=[(r0+(r1-r0)*i/6,(z0+(z1-z0)*i/6)*.165) for i in range(6)]
    for r,z in q:
        for i in range(NA): a=2*math.pi*i/NA; rb=(abs(math.sin(a*36))**.6-.5)*.0042*min(1,r/.05); st=.0009*math.sin(z*1500+(i//4%2)*math.pi); w=.004*noise.noise(Vector((math.cos(a)*1.6,math.sin(a)*1.6,z*16))); v.append(((r+rb+st+w)*math.cos(a)*1.02,(r+rb+st+w)*math.sin(a)*.96,z+.003*math.sin(a*2+1)*(z<.03)))
    f=[(i*NA+j,(i+1)*NA+j,(i+1)*NA+(j+1)%NA,i*NA+(j+1)%NA) for i in range(len(q)-1) for j in range(NA)]; me=bpy.data.meshes.new('帽子'); me.from_pydata(v,[],f); me.materials.append(m); o=link(bpy.data.objects.new('帽子',me)); [setattr(p,'use_smooth',True) for p in me.polygons]; join([o],(math.radians(-6),math.radians(7),0))
def rubber_boots():
    rb=mat('厚いゴム',(.050,.068,.056),.38,0,.10,14,.14,300,wear=(.17,.19,.16),dirt=.6,coat=.25); so=mat('靴底',(.19,.15,.09),.85,0,.2,40,.4,500,dirt=.7); mo=mat('口の中',(.014,.014,.013),1,0,.1,30,0)
    def boot(loc,rz):
        n0=set(CUR.objects); o=melt('胴',[((-.004,0,.340),(0,0,.17),.057,.049,1),((0,0,.17),(-.004,0,.060),.049,.050,1),((-.006,0,.060),(.060,0,.058),.048,.046,.95),((.060,0,.056),(.150,0,.044),.046,.044,.86),((.020,0,.105),(.075,0,.070),.042,.040,1)],rb,.0052,9)
        for q in o.data.vertices:
            c=q.co; q.co+=q.normal*(.0022*noise.noise(c*20)+.0030*math.sin(c.z*105+c.x*22)*max(0,1-abs(c.z-.150)/.050)); q.co.z=max(q.co.z,.012); q.co.z=min(q.co.z,.352)
        q=o.modifiers.new('s','SUBSURF'); q.levels=q.render_levels=1
        P=[(q.co.x,q.co.y) for q in o.data.vertices if q.co.z<.030]; F=curve([P[i] for i in geometry.convex_hull_2d(P)][::3],.006,2); X=sum(x for x,_ in F)/len(F); K=lambda k,z:[Vector((X+(x-X)*k,y*k,z)) for x,y in F]
        loft('底',[K(.985,0),K(1.02,.003),K(1.02,.015),K(.985,.019)],so,30)
        def girth(z): return max(math.hypot(q.co.x+.004,q.co.y) for q in o.data.vertices if abs(q.co.z-z)<.006)
        for z,r in((.349,.0040),(.318,.0020)): tube('縁',[tuple(p) for p in ell((-.004,0,z),girth(min(z,.340))-.0004,girth(min(z,.340))-.0004,56)],r,rb,True)
        loft('口',[ell((-.004,0,.3522),.0545,.0545,40),ell((-.004,0,.3528),.054,.054,40)],mo); tube('つまみ',[(-.061,0,.318),(-.076,0,.334),(-.074,0,.356),(-.060,0,.350)],.0042,rb,res=3)
        e=bpy.data.objects.new('片足',None); link(e)
        for q in list(CUR.objects):
            if q not in n0 and q!=e and q.parent is None: q.parent=e
        e.location=loc; e.rotation_euler=(0,0,rz)
    boot((-.03,.085,0),-.40); boot((.02,-.070,0),-.66)
def canvas_bag():
    cv=mat('厚い帆布',(.225,.205,.135),.95,0,.22,12,.55,760,wear=(.40,.37,.27),dirt=.6,spec=.2); lt=mat('革',(.19,.095,.042),.55,0,.14,60,.35,500,wear=(.40,.25,.14),dirt=.5,edge=.0012); rw=mat('鈍い金具',(.44,.40,.30),.36,1,.15,60,.12,400,wear=(.7,.65,.5))
    def rough(o,amp,fr,sd):
        for v in o.data.vertices: v.co+=v.normal*amp*noise.fractal(v.co*fr+Vector((sd,0,0)),1,2,4)
    def soft(n,a,b,z0,z1,y,p=3.2,am=.010,sd=0,tp=.86,x=0):
        R=[]
        for i in range(25): t=i/24; k=(math.sin(min(1,t*7)*math.pi/2)**.6)*(math.sin(min(1,(1-t)*7)*math.pi/2)**.6)*(1-(1-tp)*t); R.append(ell((x,y,z0+(z1-z0)*t),max(.004,a*k),max(.004,b*k),56,p))
        o=loft(n,R,cv,80); rough(o,am,9,sd); rough(o,am*.35,26,sd+3); s=o.modifiers.new('s','SUBSURF'); s.levels=s.render_levels=2
    soft('袋',.150,.085,0,.40,0,sd=1); soft('前の袋',.095,.040,.035,.20,-.092,am=.006,sd=5); [soft('脇の袋',.040,.055,.03,.21,0,am=.006,sd=8+s,x=s*.158) for s in(-1,1)]; soft('ふた',.146,.098,.335,.425,-.008,am=.008,sd=12,tp=.95)
    belt=lambda P,w:loft('帯',[[Vector((x+a,y-e,z)) for a,e in((-w,0),(w,0),(w,.003),(-w,.003))] for x,y,z in P],lt)
    for x in(-.058,.058): belt([(x,-.108-.004*math.sin(i),.405-i*.031) for i in range(7)],.011); tube('尾錠',[(x+.015*a,-.119,.262+.012*b) for a,b in((-1,-1),(1,-1),(1,1),(-1,1))],.0021,rw,True); belt([(x,-.134,.262),(x,-.138,.225),(x,-.137,.200)],.010)
    belt([(0,-.130,.190),(0,-.139,.160),(0,-.138,.135)],.010); turn(lathe('留め',rnds([(0,.004),(.007,.004),(.008,-.001)],.001),rw,20),(math.pi/2,0,0),(0,-.140,.146)); tube('持ち手',[(.045*math.cos(t),.02,.415+.035*math.sin(t)) for t in[i*math.pi/12 for i in range(13)]],.0065,lt,res=3)
    for s in(-1,1): tube('肩ひも',[(s*(.07+.115*math.sin(t*math.pi)),.085+.03*math.sin(t*math.pi),.37-.33*t) for t in[i/16 for i in range(17)]],.010,lt,res=3)
    rl=lathe('巻いた毛布',rnds([(0,-.165),(.036,-.165),(.043,-.158),(.043,.158),(.036,.165),(0,.165)],.006),mat('毛布',(.15,.165,.175),.98,0,.25,200,1.0,900,dirt=.5,spec=.1),48); rough(rl,.004,16,0); turn(rl,(0,math.pi/2,0),(0,-.005,.470))
    for x in(-.085,.085): tube('締めひも',[(x,-.005+.0465*math.cos(t),.470+.0465*math.sin(t)) for t in[i*math.pi/14 for i in range(28)]],.0045,lt,True)
    join([o for o in CUR.objects],(0,0,math.radians(-24)))
def hatchet():
    """独自の形：太い木の柄に、下へ伸びた刃をかぶせてくさびで留め、握りに麻ひもを巻く"""
    wd=mat('古い木の柄',(.27,.155,.075),.62,0,.30,26,.35,420,wear=(.46,.31,.17),dirt=.6,coat=.12); hp=mat('麻ひも',(.36,.30,.20),.95,0,.25,120,.7,900,dirt=.7,spec=.15); hd=mat('鍛えた鋼',(.085,.088,.092),.50,.9,.22,34,.45,300,wear=(.42,.41,.39),dirt=.35,edge=.0014); rw=RAW()
    cx=lambda z:.010*math.sin(z*13.5-.4)+.012*max(0,1-z/.05)**2; W=lambda z:.0155+.0055*max(0,1-z/.045)**1.5-.0015*math.sin(min(1,z/.34)*math.pi)
    loft('柄',[ell((cx(z),0,z),W(z)*e,W(z)*.70*e,40,2.4) for z,e in [(0,.80),(.002,.93),(.006,1)]+[(.006+.352*i/40,1) for i in range(1,41)]+[(.361,.93)]],wd,40)
    for i in range(19):
        z=.052+i*.0049; tube('巻きひも',[(cx(z)+(W(z)+.0016)*math.cos(t),(W(z)*.70+.0016)*math.sin(t),z+.0024*math.sin(t/2)) for t in[2*math.pi*k/40 for k in range(40)]],.0026,hp,True)
    c=cx(.325); extrude('刃の根元',curve([(c-.034,.300),(c-.020,.292),(c+.024,.292),(c+.024,.352),(c-.020,.352),(c-.034,.346)],.003),.034,hd,.0022,0,3)
    def wedge(n,p,m,g):
        o=extrude(n,p,.020,m,.0008)
        for v in o.data.vertices: v.co.y*=max(.07,1-(v.co.x-c-.02)/.092)*g
        return o
    E=[(c+.098-.020*((t-.45)/.55)**2,.236+t*.122) for t in[i/20 for i in range(21)]]
    wedge('刃',curve([(c+.018,.350),(c+.018,.294),(c+.040,.290),(c+.058,.262)],.004)+[(x-.001,z) for x,z in E],hd,1.0); wedge('研いだ刃先',E+[(x-.017,z) for x,z in reversed(E)],rw,1.12)
    extrude('くさび',[(c-.012,.358),(c+.012,.358),(c+.012,.366),(c-.012,.366)],.004,rw,.0006)
    join([o for o in CUR.objects],Matrix.Rotation(math.radians(42),3,'Y'))
def torch():
    """独自の形：太く短い胴、段のついた頭、上に大きな押しボタン、後ろに下げひも"""
    en=mat('焼き付け塗装',(.050,.105,.110),.42,.1,.14,22,.18,420,wear=(.46,.45,.42),dirt=.5,coat=.25); st=RAW(); rb=mat('黒いゴム',(.030,.031,.032),.72,0,.15,40,.3,600,dirt=.6); gl=mat('灯りの反射板',(.78,.76,.68),.16,.95,.03,20,.02,300,dirt=0); bu=mat('電球',(.95,.86,.62),.2,0,0,20,0,300,dirt=0,coat=1); cd=mat('下げひも',(.30,.26,.19),.95,0,.2,90,.6,900,dirt=.6)
    P=[lathe('胴',rnds([(0,-.075),(.018,-.075),(.0215,-.071),(.0215,.030),(.0245,.036),(.0245,.042),(.031,.056),(.031,.070)],.0015),en,128)]
    for z in(-.062,-.056,-.050,-.044,-.038,-.032): P.append(lathe('滑り止め',rnds([(.0212,z-.0022),(.0236,z-.0016),(.0236,z+.0016),(.0212,z+.0022)],.0006),rb,96))
    P+=[lathe('口金',rnds([(.0305,.066),(.0345,.066),(.0345,.084),(.0325,.087),(.0290,.087),(.0285,.082)],.001),st,128),lathe('反射板',[(.0285*k,.058+.024*k*k) for k in[i/20 for i in range(21)]],gl,96),lathe('電球',[(.0052*math.sin(t),.066+.0060*(1-math.cos(t))/1) for t in[math.pi*(1-i/16) for i in range(17)]],bu,40),lathe('後ろの蓋',rnds([(0,-.080),(.0165,-.080),(.0195,-.077),(.0195,-.070)],.001),st,96)]
    b=box('台座',.017,.007,.030,st,(0,-.0225,.004),.002); k=box('押しボタン',.011,.007,.015,rb,(0,-.0275,.008),.003); P+=[b,k]
    P.append(tube('下げひも',[(.018*math.sin(t)*1.1,.004*math.sin(2*t),-.080-.022*(1-math.cos(t))) for t in[2*math.pi*i/40 for i in range(40)]],.0017,cd,True,3))
    join(P,Matrix.Rotation(math.radians(-38),3,'Z')@Matrix.Rotation(math.radians(74),3,'Y')@Matrix.Rotation(math.radians(38),3,'Z'))
def flask():
    """独自の形：平たい長円のアルミの水筒。下半分は毛織りの袋、口は木の栓"""
    al=mat('古いアルミ',(.50,.51,.50),.40,1,.12,26,.22,260,wear=(.74,.74,.72),dirt=.45); fe=mat('毛織りの袋',(.115,.105,.075),.98,0,.24,70,1.0,820,wear=(.25,.23,.18),dirt=.6,spec=.1); lt=mat('革',(.17,.085,.04),.55,0,.16,60,.35,500,wear=(.38,.24,.14),dirt=.5); wd=mat('木の栓',(.34,.21,.11),.6,0,.3,40,.3,500,wear=(.5,.36,.21),dirt=.5); tn=THREAD((.50,.45,.33))
    def dent(o,a,f,sd):
        for v in o.data.vertices: v.co+=v.normal*a*noise.noise(v.co*f+Vector((sd,0,0)))
    H=[(0,.80),(.004,.93),(.012,1)]+[(.012+.133*i/16,1) for i in range(1,17)]+[(.145+.040*math.sin(t),.30+.70*math.cos(t)) for t in[math.pi/2*i/12 for i in range(1,13)]]
    o=loft('胴',[ell((0,0,z),.054*k,.031*k+.004*(1-k),72,2.3) for z,k in H],al,50); dent(o,.0018,22,3)
    o=loft('袋',[ell((0,0,z),.0575*k,.0345*k,72,2.3) for z,k in [(-.002,.85),(.001,.95),(.008,1)]+[(.008+.092*i/14,1+.012*math.sin(i*1.3)) for i in range(1,15)]+[(.102,.985)]],fe,60); dent(o,.0022,30,8); q=o.modifiers.new('s','SUBSURF'); q.levels=q.render_levels=1
    o=loft('袋の縁',[ell((0,0,z),.0592*k,.0362*k,72,2.3) for z,k in((.094,.97),(.0955,1),(.103,1),(.1045,.97))],lt,40)
    for i in range(9):
        x=-.044+i*.011; y=-.0362*(1-abs(x/.0592)**2.3)**(1/2.3)-.0004; tube('糸',[(x-.003,y,.099),(x,y-.0007,.099),(x+.003,y,.099)],.0007,tn,res=1)
    for x in(-.034,.034): y=-.0362*(1-abs(x/.0592)**2.3)**(1/2.3); loft('革帯',[[Vector((x+a,y-e-.0006,z)) for a,e in((-.006,0),(.006,0),(.006,.002),(-.006,.002))] for z in[.004+.096*i/8 for i in range(9)]],lt)
    lathe('首',rnds([(.0165,.180),(.0150,.184),(.0150,.197),(.0175,.198),(.0175,.203),(.012,.204)],.001),al,64); lathe('栓',rnds([(.0118,.198),(.0128,.212),(.0165,.214),(.0175,.226),(.0135,.233),(0,.2345)],.002),wd,64)
    tube('輪',[(.0168*math.cos(t),.0168*math.sin(t),.190) for t in[2*math.pi*i/40 for i in range(40)]],.0013,al,True)
    tube('つなぎひも',[(.0168+.020*math.sin(t*math.pi),-.006*math.sin(t*math.pi),.190+.034*t) for t in[i/20 for i in range(21)]],.0014,lt,res=2)
    for s in(-1,1): tube('肩ひも',[(s*(.0575+.012*math.sin(t*math.pi)),.006,.098-.090*t) for t in[i/20 for i in range(21)]],.0030,lt,res=3)
    join([o for o in CUR.objects],(0,math.radians(6),math.radians(-20)))
VIEW.update({'pistol':(8,0),'oilskin':(76,0),'thick_trousers':(76,0),'work_vest':(76,0),'wool_coat':(76,0),'work_gloves':(66,0),'wool_cap':(12,0),'rubber_boots':(20,0),'canvas_bag':(12,0),'hatchet':(8,0),'torch':(16,0),'flask':(12,0)})
MORE=[pistol,oilskin,wool_coat,thick_trousers,work_vest,work_gloves,wool_cap,rubber_boots,canvas_bag,hatchet,torch,flask]
