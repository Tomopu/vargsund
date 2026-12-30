"""食べ物・薬・道具・猟銃などの残りの品物。すべて独自の形で、文字と商標は入れない。items.py から読み込まれる"""
def crush(o,corners,wave=0,n=5):
    '''紙の箱：面を細かく割り、角（x,y,つぶれる深さ）を押しつぶして、面をわずかに波打たせる'''
    bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.subdivide_edges(bm,edges=[e for e in bm.edges if e.calc_length()>.012],cuts=4 if globals().get('LOW') else 14,use_grid_fill=True); bm.verts.ensure_lookup_table(); lay=bm.verts.layers.float_vector.new('元の場所')
    for v in bm.verts:
        v[lay]=v.co.copy()
        for x,y,d in corners: k=math.exp(-((v.co.x-x)**2+(v.co.y-y)**2)/.0072**2); v.co.x-=math.copysign(abs(d)*k,x); v.co.y-=math.copysign(abs(d)*k,y); v.co.z-=abs(d)*.7*k
        v.co.z+=wave*noise.noise(Vector((v.co.x*45,v.co.y*45,3)))
    bm.to_mesh(o.data); bm.free(); [setattr(p,'use_smooth',True) for p in o.data.polygons]
def plane_uv(o,sx,sy,ax=(0,1),keep=False):
    if keep and '元の場所' in o.data.attributes:
        a=o.data.attributes['元の場所'].data; u=o.data.uv_layers.new() if not o.data.uv_layers else o.data.uv_layers[0]
        for lp in o.data.loops: c=a[lp.vertex_index].vector; u.data[lp.index].uv=(c[0]/sx+.5,c[1]/sy+.5)
        return
    u=o.data.uv_layers.new() if not o.data.uv_layers else o.data.uv_layers[0]
    for lp in o.data.loops: c=o.data.vertices[lp.vertex_index].co; u.data[lp.index].uv=(c[ax[0]]/sx+.5,c[ax[1]]/sy+.5)
def rough3(o,a,f,sd=0):
    for v in o.data.vertices: v.co+=v.normal*a*noise.fractal(v.co*f+Vector((sd,0,0)),1,2,4)
def ball(name,r,m,sc=(1,1,1),a=0,f=1,sd=0,sub=5):
    bm=bmesh.new(); bmesh.ops.create_icosphere(bm,subdivisions=sub,radius=r); bmesh.ops.scale(bm,vec=sc,verts=bm.verts); me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m); o=link(bpy.data.objects.new(name,me)); [setattr(p,'use_smooth',True) for p in me.polygons]
    if a: rough3(o,a,f,sd)
    return o
def bean_can():
    st=mat('ブリキ',(.62,.61,.58),.32,1,.12,60,.10,500,wear=(.75,.74,.7),dirt=.5); lb=mat('豆の札',(1,1,1),.55,0,tex='bean_label.png',bump=.25,bs=260,dirt=.35,coat=.12); R=.037; h=.092
    P=[(0,.0016),(R-.004,.0016),(R-.0032,0),(R+.0012,0),(R+.0012,.0024),(R,.0032)]
    for i in range(9): z=.030+i*.004; P+=[(R-.0008*(i%2),z)]
    P+=[(R,h-.0032),(R+.0012,h-.0024),(R+.0012,h),(R-.0028,h),(R-.0034,h-.0034),(.030,h-.0034),(.0285,h-.0026),(.0265,h-.0034),(0,h-.0034)]
    HIT=((5.3,.060,.0034,.013),(1.9,.022,.0020,.009)); lathe('胴',rnds(P,.0006),st,160,dent=.03,sd=4,hit=HIT); lathe('札',[(R+.0003,.007+i*(h-.014)/30) for i in range(31)],lb,160,uv=True,dent=.03,sd=4,hit=HIT,lap=.0003); join([o for o in CUR.objects],(0,0,math.radians(100)))
def soda_can():
    HIT=((.55,.078,.0042,.014),(4.2,.040,.0026,.011)); al=mat('アルミの缶',(.66,.67,.68),.26,1,.05,30,.05,400,wear=(.8,.8,.8),dirt=.35); lb=mat('炭酸の札',(1,1,1),.32,.35,tex='soda_label.png',bump=.08,bs=200,dirt=.25,coat=.5); R=.031; h=.118
    lathe('胴',rnds([(0,.006),(.018,.004),(.0235,0),(.0255,.0008),(R,.010),(R,h-.014),(.0262,h-.003),(.0268,h),(.0250,h),(.0243,h-.005),(0,h-.005)],.0016),al,160,hit=HIT)
    lathe('札',[(R+.0002,.011+i*(h-.0265)/40) for i in range(41)],lb,160,uv=True,hit=HIT)
    extrude('引き手',curve([(-.006,-.010),(.006,-.010),(.007,.006),(-.007,.006)],.004),.0011,al,.0003,holes=[curve([(-.0035,-.008),(.0035,-.008),(.0035,-.001),(-.0035,-.001)],.002)[::-1]]); t=CUR.objects[-1]; turn(t,(math.pi/2,0,0),(0,-.003,h-.0036)); join([o for o in CUR.objects],(0,0,math.radians(103)))
def water_bottle():
    pl=mat('透明なびん',(.62,.80,.86),.07,0,.03,12,.03,60,dirt=0,trans=.55,alpha=.55,coat=1); wt=mat('水',(.36,.58,.68),.04,0,.03,8,.02,30,dirt=0,trans=.5,alpha=.6); lb=mat('水の札',(1,1,1),.5,0,tex='water_label.png',bump=.2,bs=200,dirt=.2,coat=.2); cp=mat('青いふた',(.045,.14,.24),.4,0,.08,60,.1,300,wear=(.3,.42,.5),dirt=.4); R=.032
    P=[(0,.007),(.014,.005),(.022,0),(.029,.002),(R,.009)]
    for i in range(4): P+=[(R,.018+i*.012),(R-.0022,.023+i*.012),(R,.028+i*.012)]
    P+=[(R-.0010,.070),(R-.0010,.110),(R,.114),(R-.0015,.128),(.024,.150),(.0145,.166),(.0125,.170),(.0125,.180)]
    lathe('びん',rnds(P,.002),pl,128,dent=.02,sd=3); lathe('中身',rnds([(0,.009)]+[(max(.001,r-.0016),z+.001) for r,z in P[4:-4]]+[(.022,.148),(0,.148)],.002),wt,96); lathe('札',[(R-.0004,.0705+i*.039/12) for i in range(13)],lb,128,uv=True,lap=.00045)
    v=[];f=[];n=96
    for z in(.172,.173,.1875,.189):
        for i in range(n): a=i*2*math.pi/n; q=(.0156 if i%2 else .0149)-(.0014 if z in(.189,.172) else 0); v.append((q*math.cos(a),q*math.sin(a),z))
    for k in range(3):
        for i in range(n): f.append((k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i))
    f.append(tuple(range(3*n,4*n))); me=bpy.data.meshes.new('ふた'); me.from_pydata(v,[],f); me.materials.append(cp); link(bpy.data.objects.new('ふた',me)); lathe('首の輪',rnds([(.012,.1665),(.0168,.1665),(.0168,.169),(.012,.169)],.0006),pl,64); join([o for o in CUR.objects],(0,math.radians(5),math.radians(110)))
def crackers():
    bg=mat('紙袋',(1,1,1),.62,0,tex='cracker_bag.png',bump=.6,bs=60,dirt=.4,coat=.15); br=mat('焼いた生地',(.56,.37,.17),.85,0,.25,60,.5,700,dirt=.5,sss=.05); W,H=.10,.135; N=48; v=[];f=[]
    for s in(1,-1):
        for j in range(N+1):
            for i in range(N+1):
                x,y=i/N*2-1,j/N*2-1; e=(max(0,1-abs(x)**3.5)*max(0,1-abs(min(1,abs(y)*1.12))**3.5))**.55; w=.0035*noise.fractal(Vector((x*2.4,y*2.4,s*3)),1,2,4)*e+.0016*math.sin(x*26+noise.noise(Vector((x*3,y*2,s)))*3)*max(0,abs(y)-.62)/.38*e**.3+.00035*math.sin(y*150)*(1 if abs(y)>.86 else 0)+.0013*max(0,noise.noise(Vector((x*5+y*2.5,y*4,s*7))))*e; v.append((x*W/2*(1-.02*e),y*H/2,s*(.0004+.017*e)+w))
    for k in(0,1):
        for j in range(N):
            for i in range(N): a=k*(N+1)**2+j*(N+1)+i; q=(a,a+1,a+N+2,a+N+1); f.append(q if k==0 else q[::-1])
    me=bpy.data.meshes.new('袋'); me.from_pydata(v,[],f); me.materials.append(bg); o=link(bpy.data.objects.new('袋',me)); [setattr(p,'use_smooth',True) for p in me.polygons]; plane_uv(o,W,H); L=[o]
    for x,y,rz,ry in((.054,-.052,.3,-.10),(.040,-.069,-.35,.05)):
        c=loft('乾パン',[ell((0,0,z),.0185*k,.0150*k,48,2.6) for z,k in((-.004,.90),(-.0025,1),(.0025,1),(.0042,.90))],br,40); rough3(c,.0005,160)
        for a in(-1,0,1):
            for b in(-1,1): d=lathe('穴',[(0,.0045),(.0011,.0043),(.0012,.0036)],mat('穴',(.16,.09,.04),.9),12); d.location=(a*.008,b*.0048,-.0001); d.parent=c
        c.location=(x,y,-.004+.012*(ry<0)); c.rotation_euler=(0,ry,rz); L.append(c)
    join(L,(0,0,math.radians(-10)))
def hard_bread():
    br=mat('堅いパン',(.33,.185,.085),.88,0,.38,26,.8,420,wear=(.60,.42,.24),dirt=.45,sss=.04); cr=mat('パンの中',(.60,.45,.27),.95,0,.22,90,1.0,520,dirt=.4,sss=.08); cl=mat('包み布',(.34,.335,.30),.95,0,.2,20,.5,700,dirt=.5,weave=30)
    o=ball('パン',.060,br,(1.25,.86,.62),.0030,20,2,6)
    for q in o.data.vertices:
        c=q.co
        for k in(-1,0,1):
            d=abs(c.x-c.y*.35-k*.034); q.co.z-=.0065*math.exp(-(d/.0042)**2)*max(0,c.z/.037)
    bm=bmesh.new(); bm.from_mesh(o.data); g=bm.verts[:]+bm.edges[:]+bm.faces[:]; r=bmesh.ops.bisect_plane(bm,geom=g,plane_co=(.052,0,0),plane_no=(1,-.12,.10),clear_outer=True); e=[x for x in r['geom_cut'] if isinstance(x,bmesh.types.BMEdge)]; bmesh.ops.holes_fill(bm,edges=e); bm.to_mesh(o.data); bm.free(); o.data.materials.append(cr)
    for p in o.data.polygons:
        if len(p.vertices)>6: p.material_index=1; p.use_smooth=False
    s=ball('かけら',.017,cr,(1.1,.8,.6),.0035,60,5,4); s.location=(.082,-.040,-.024); join([o,s],(0,0,math.radians(-30)))
def berries():
    bl=mat('木の実',(.040,.030,.085),.42,0,.35,60,.12,500,dirt=.2,coat=.25,sss=.05); rd=mat('赤い実',(.40,.030,.022),.28,0,.25,60,.08,500,dirt=.2,coat=.5,sss=.10); lf=mat('葉',(.075,.135,.045),.6,0,.30,60,.5,300,wear=(.20,.25,.09),dirt=.3); tw=mat('小枝',(.13,.080,.045),.85,0,.3,80,.7,500); R=random.Random(5); L=[]
    for i in range(30):
        a=R.random()*6.28; r=.036*R.random()**.5; z=.006+.016*max(0,1-r/.034)*R.random()*1.4; red=i%3==0; q=(.0072 if not red else .0062)*R.uniform(.85,1.12); o=ball('実',q,rd if red else bl,(1,1,.94),.0002,90,i,4); o.location=(r*math.cos(a),r*math.sin(a),z); o.rotation_euler=(R.uniform(-.7,.7),R.uniform(-.7,.7),0); c=lathe('へた',rnds([(.0009,q*.90),(.0022,q*1.0),(.0028,q*.98),(.0018,q*.86)],.0002),tw if red else bl,12); c.parent=o; L.append(o)
    for x,y,rz,s in((-.040,.014,2.6,1.1),(.038,.020,.5,1.0),(.012,.040,1.5,.9),(-.026,-.030,3.9,.8)):
        v=[];f=[];n=16
        for i in range(n+1):
            t=i/n; w=.0125*math.sin(math.pi*t**.8)**.9+.0002
            for j in(-1,-.5,0,.5,1): v.append((t*.044,j*w,.004+.007*math.sin(t*2.6)+.0040*abs(j)-.0006*math.cos(t*46)*abs(j)))
        for i in range(n):
            for j in range(4): a=i*5+j; f.append((a,a+5,a+6,a+1))
        me=bpy.data.meshes.new('葉'); me.from_pydata(v,[],f); me.materials.append(lf); o=link(bpy.data.objects.new('葉',me)); [setattr(p,'use_smooth',True) for p in me.polygons]; o.modifiers.new('s','SUBSURF').render_levels=2; o.modifiers.new('t','SOLIDIFY').thickness=.0005; o.location=(x*.7,y*.7,0); o.rotation_euler=(0,0,rz); o.scale=(s,s,s); L.append(o)
    L.append(tube('枝',[(-.052,.030,.004),(-.030,.026,.010),(-.005,.018,.014),(.020,.022,.010)],.0011,tw)); join(L)
def apple():
    sk=mat('りんごの皮',(.36,.040,.028),.34,0,.55,12,.10,300,dirt=.2,coat=.35,sss=.08); st=mat('へた',(.13,.075,.035),.8,0,.3,80,.6,400); P=[]
    for i in range(41): t=math.pi*i/40; r=.0375*math.sin(t)**.82*(1+.05*math.cos(t)); z=.034*math.cos(t)-.0125*math.exp(-(r/.011)**2)*(1 if t<1.57 else -.55); P.append((max(0,r),z))
    o=lathe('実',P,sk,96)
    for v in o.data.vertices: a=math.atan2(v.co.y,v.co.x); k=1+.022*math.cos(a*5+.4)*(1 if v.co.z<0 else .35); v.co.x*=k; v.co.y*=k; v.co+=v.normal*.0012*noise.noise(v.co*34)
    n=sk.node_tree.nodes; b=n['Principled BSDF']; l=sk.node_tree.links; src=b.inputs['Base Color'].links[0].from_socket; tc=n.new('ShaderNodeTexCoord'); mp=n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=(90,90,9); l.new(tc.outputs['Object'],mp.inputs[0]); nz=n.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=1.6; l.new(mp.outputs[0],nz.inputs[0]); r=n.new('ShaderNodeMapRange'); r.inputs[1].default_value=.50; r.inputs[2].default_value=.74; r.inputs[4].default_value=.75; l.new(nz.outputs[0],r.inputs[0]); x=n.new('ShaderNodeMix'); x.data_type='RGBA'; l.new(r.outputs[0],x.inputs[0]); l.new(src,x.inputs[6]); x.inputs[7].default_value=(.50,.33,.075,1); l.new(x.outputs[2],b.inputs['Base Color'])
    tube('へた',[(0,0,.018),(.001,0,.030),(.004,.001,.040),(.007,.001,.045)],.0013,st,res=3); join([o for o in CUR.objects],(math.radians(16),math.radians(-10),.3))
def potato():
    sk=mat('じゃがいもの皮',(.36,.235,.115),.86,0,.32,34,.6,620,wear=(.50,.36,.20),dirt=.6,sss=.04); ey=mat('芽',(.16,.095,.045),.9); L=[]
    for loc,sc,rz,sd in(((-.018,.012,0),(1.30,.95,.84),.35,2),((.044,-.026,-.010),(1.05,.80,.72),-.5,9)):
        o=ball('いも',.036,sk,sc,0,1,sd,6); R=random.Random(sd); E=[Vector((R.uniform(-1,1),R.uniform(-1,.2),R.uniform(-.2,1))).normalized() for _ in range(9)]
        for q in o.data.vertices:
            d=q.co.normalized(); k=.10*noise.noise(d*1.3+Vector((sd,0,0)))+.035*noise.noise(d*3.2+Vector((sd,2,0)))+.006*noise.noise(d*14)
            for e in E: k-=.055*math.exp(-((d-e).length/.075)**2)
            q.co*=1+k
        o.location=loc; o.rotation_euler=(.1,0,rz); L.append(o)
    join(L)
def chocolate():
    pp=mat('包み紙',(1,1,1),.5,0,tex='choco_paper.png',worn=.0,bump=.4,bs=160,dirt=.35,coat=.2); fo=mat('銀紙',(.66,.65,.62),.30,1,.08,60,1.0,260,dirt=.3); ch=mat('チョコ',(.075,.032,.015),.42,0,.15,60,.10,400,dirt=.2,coat=.15,sss=.03); L=[box('芯',.115,.066,.0072,pp,(-.018,0,0),.0014)]; plane_uv(L[0],.115,.066); crush(L[0],[(-.0575,-.033,.0036)],.0002)
    for i in range(2):
        for j in range(3): L.append(loft('かけら',[[Vector((.051+i*.0205+sx*a,(j-1)*.0208+sy*a,z)) for sx,sy in((-1,-1),(1,-1),(1,1),(-1,1))] for a,z in((.0101,-.0030),(.0101,.0008),(.0082,.0034))],ch,20))
    bpy.data.objects.remove(L.pop()); v=[];f=[];N=40                      # めくれた銀紙のぎざぎざの縁
    for i in range(N+1):
        y=(i/N-.5)*.0690
        for k in range(7): t=k/6; e=.016+.006*noise.noise(Vector((i*.9,3,0))); v.append((.0370+t*e,y,.0040+.0042*math.sin(t*2.2)+.0018*noise.noise(Vector((i*.5,k*.7,2)))))
    for i in range(N):
        for k in range(6): a=i*7+k; f.append((a,a+1,a+8,a+7))
    me=bpy.data.meshes.new('銀紙'); me.from_pydata(v,[],f); me.materials.append(fo); o=link(bpy.data.objects.new('銀紙',me)); o.modifiers.new('t','SOLIDIFY').thickness=.0004; L.append(o); L.append(box('銀紙の下',.024,.0685,.0060,fo,(.045,0,-.0012),.0008)); join(L,(0,0,math.radians(22)))
def dried_fish():
    sk=mat('干した皮',(.27,.215,.135),.55,.12,.40,46,.7,330,wear=(.55,.48,.34),dirt=.55,coat=.12); fn=mat('ひれ',(.17,.115,.060),.7,0,.35,90,.9,260,dirt=.5,sss=.06); ey=mat('目',(.02,.018,.015),.25,0,coat=.6); st=mat('麻ひも',(.36,.30,.20),.95,0,.25,120,.7,900,dirt=.6); L=[]
    for dx,dy,rz in((0,0,.02),(.012,-.038,-.10)):
        n0=set(CUR.objects); Hh=lambda t:.0195*math.sin(math.pi*min(1,t*1.02+.03)**.62)**.85*(1-.28*t)+.0032
        o=loft('胴',[[Vector((-.095+.168*t,Hh(t)*math.cos(a)*(1.0 if math.cos(a)>0 else .92),.0068*math.sin(a)*(.45+.55*math.sin(math.pi*min(1,t+.12))**.5)+.0016*math.sin(t*13))) for a in[2*math.pi*j/36 for j in range(36)]] for t in[i/60 for i in range(61)]],sk,70); rough3(o,.0010,95,dx*90); s=o.modifiers.new('s','SUBSURF'); s.render_levels=1
        def fin(P,z=.0): q=extrude('ひれ',P,.0009,fn,.0002); q.data.transform(Matrix.Rotation(-math.pi/2,4,'X')); q.location.z=z; return q
        fin([(.066,-.004),(.076,-.006),(.104,-.026),(.098,-.004),(.099,.003),(.106,.026),(.078,.006),(.066,.004)]); fin([(-.030,.017),(-.016,.030),(.002,.024),(.010,.0165)]); fin([(.018,-.013),(.026,-.023),(.038,-.017),(.042,-.0095)]); fin([(-.052,-.002),(-.030,-.011),(-.026,-.006),(-.034,.001)],.0066)
        e=lathe('目',[(0,.0022),(.0022,.0016),(.0032,-.001)],ey,20); e.location=(-.080,.0040,.0062); g=tube('えら',[(-.066,.013,.0052),(-.062,.004,.0070),(-.065,-.007,.0062)],.0008,fn)
        e=bpy.data.objects.new('一尾',None); link(e)
        for q in list(CUR.objects):
            if q not in n0 and q!=e and q.parent is None: q.parent=e
        e.location=(dx,dy,.004*(dy<0)); e.rotation_euler=(0,0,rz); L.append(e)
    for dx,dy in((0,0),(.012,-.038)): L.append(tube('尾の結び',[(.069+dx*1.0+.0012*math.sin(t*2),dy-.0065*(dy<0)+.0072*math.cos(t),.0045*math.sin(t)+.002) for t in[2*math.pi*i/24 for i in range(24)]],.0015,st,True))
    L.append(tube('ひも',[(.069+.012*t+.014*math.sin(math.pi*t),-.004-.036*t,.0050+.004*math.sin(t*math.pi)) for t in[i/30 for i in range(31)]],.0014,st)); join(L,(0,0,math.radians(24)))
def syringe(tex,liq,cap):
    def f():
        pl=mat('透明な筒',(.80,.87,.90),.08,0,.02,12,.02,60,dirt=0,trans=.35,alpha=.36,coat=1); lb=mat('目盛りの札',(1,1,1),.6,0,tex=tex,bump=.2,bs=200,dirt=.25); lq=mat('薬液',liq,.08,0,.03,dirt=0,trans=.3,alpha=.85); rb=mat('ゴム',(.028,.029,.030),.7,0); wh=mat('白い樹脂',(.66,.65,.60),.42,0,.06,40,.1,300,dirt=.45); cp=mat('針のふた',cap,.40,0,.06,40,.1,300,dirt=.35); R=.0078
        L=[lathe('筒',rnds([(.0022,.074),(.0034,.074),(.0036,.066),(R,.062),(R,-.010),(.0135,-.0105),(.0135,-.0130),(R-.001,-.0130)],.0012),pl,96),lathe('液',rnds([(0,.0605),(R-.0012,.0600),(R-.0012,.018),(0,.018)],.0008),lq,64),lathe('押し子の先',rnds([(0,.018),(R-.0010,.0175),(R-.0010,.0155),(R-.0024,.0145),(R-.0010,.0135),(R-.0010,.0112),(0,.0105)],.0005),rb,64),lathe('針のふた',rnds([(.0040,.0655),(.0052,.0655),(.0052,.0720),(.0040,.0740),(.0032,.1060),(.0022,.1085),(0,.1090)],.0008),cp,64)]
        q=lathe('札',[(R+.0002,.020+i*.036/12) for i in range(13)],lb,96,uv=True,lap=.00012); L.append(q)
        for a in(0,math.pi/2): L.append(box('押し子',.0088,.0017,.060,wh,(0,0,-.0195),.0004,(0,0,a)))
        L+=[lathe('押し板',rnds([(0,-.0520),(.0100,-.0520),(.0108,-.0505),(.0100,-.0492),(0,-.0492)],.0006),wh,64)]
        join(L,Matrix.Rotation(math.radians(52),3,'Y')@Matrix.Rotation(math.radians(-70),3,'Z'))
    return f
antibiotic_shot=syringe('syringe_red.png',(.62,.42,.13),(.46,.075,.050)); antibiotic_shot.__name__='antibiotic_shot'
saline_shot=syringe('syringe_blue.png',(.55,.70,.78),(.055,.22,.36)); saline_shot.__name__='saline_shot'
def charcoal():
    gl=mat('びん',(.50,.56,.54),.09,0,.03,12,.03,60,dirt=.1,trans=.4,alpha=.42,coat=1); lb=mat('炭の札',(1,1,1),.8,0,tex='charcoal_label.png',bump=.3,bs=300,dirt=.3); cp=mat('金ぶた',(.30,.31,.31),.38,.9,.1,60,.12,300,wear=(.62,.61,.58),dirt=.5); ck=mat('炭',(.016,.016,.017),.72,0,.3,200,.5,900,dirt=0); R=.026; Q=random.Random(3)
    lathe('びん',rnds([(0,.002),(R-.004,.0015),(R,.004),(R,.054),(R-.003,.060),(.0215,.064),(.0215,.070)],.003,6),gl,128); turn(lathe('札',[(R+.0003,.012+i*.034/10) for i in range(11)],lb,128,uv=True,lap=.0002),(0,0,math.pi)); lathe('ふた',rnds([(.0232,.0655),(.0245,.066),(.0245,.0775),(.0230,.079),(.0195,.079),(.0190,.0782),(0,.0782)],.0009),cp,128)
    def pill(p,r): o=lathe('粒',rnds([(0,.0024),(.0032,.0021),(.0046,.0009),(.0046,-.0009),(.0032,-.0021),(0,-.0024)],.0008),ck,32); o.location=p; o.rotation_euler=r; return o
    for i in (range(40,70,2) if globals().get('LOW') else range(70)): a=Q.random()*6.28; q=(R-.0065)*Q.random()**.5; pill((q*math.cos(a),q*math.sin(a),.005+i*.00066),(Q.uniform(-1.2,1.2),Q.uniform(-1.2,1.2),0))
    for x,y in((.034,-.016),(.043,-.006),(.030,-.029)): pill((x,y,.0026),(Q.uniform(-.1,.1),0,0))
    join([o for o in CUR.objects],(0,0,math.radians(0)))
def strip(foilm,shell,n,m,R,L=.090,W=.038):
    v=[];f=[];NX,NY=(28,8) if globals().get('LOW') else (60,26)
    for j in range(NY+1):
        for i in range(NX+1): x,y=(i/NX-.5)*L,(j/NY-.5)*W; v.append((x,y,.0020*(x/L*2)**2+.0004*noise.noise(Vector((x*60,y*60,4)))))
    for j in range(NY):
        for i in range(NX): a=j*(NX+1)+i; f.append((a,a+1,a+NX+2,a+NX+1))
    me=bpy.data.meshes.new('シート'); me.from_pydata(v,[],f); me.materials.append(foilm); o=link(bpy.data.objects.new('シート',me)); [setattr(p,'use_smooth',True) for p in me.polygons]; o.modifiers.new('t','SOLIDIFY').thickness=.0005; plane_uv(o,L,W); O=[o]
    for i in range(n):
        for j in range(m): x,y=(i-(n-1)/2)*L/n*.95,(j-(m-1)/2)*W/m*.95; q=lathe('粒',rnds([(0,.0036),(R*.72,.0034),(R,.0012),(R*1.06,.0002)],.0010),shell,40); q.location=(x,y,.0020*(x/L*2)**2+.0003); O.append(q)
    return O
def fever_pill():
    bx=mat('薬の箱',(1,1,1),.7,0,tex='fever_box.png',bump=.3,bs=200,dirt=.3); cd=mat('箱の側面',(.62,.60,.55),.75,0,.1,40,.3,300,dirt=.4); fo=mat('アルミ箔',(.70,.71,.72),.34,1,.06,90,.5,420,dirt=.3); pl=mat('白い粒',(.80,.79,.74),.28,0,.04,60,.05,300,dirt=.2,coat=.6)
    b=box('箱',.082,.054,.019,cd,(-.010,.010,0),.0008); t=box('箱の面',.0812,.0532,.0006,bx,(-.010,.010,.0096),0); C=[(-.041,.027,-.0030),(.041,-.027,-.0022)]; crush(b,C,.0003); crush(t,C,.0003); plane_uv(t,.0812,.0532,keep=True)
    e=bpy.data.objects.new('薬',None); link(e); [setattr(o,'parent',e) for o in strip(fo,pl,5,2,.0046,.078,.032)]; e.location=(.018,-.032,.0070); e.rotation_euler=(math.radians(8),math.radians(-6),math.radians(16)); join([b,t,e],(0,0,math.radians(18)))
def water_tablet():
    fo=mat('浄水剤の袋',(1,1,1),.36,.75,tex='tablet_foil.png',bump=.6,bs=120,dirt=.35); tb=mat('青白い粒',(.56,.70,.74),.75,0,.08,200,.4,900,dirt=.2,sss=.05); L=strip(fo,tb,4,1,.0001,.098,.027); [bpy.data.objects.remove(o) for o in L[1:]]; o=L[0]
    for q in o.data.vertices:
        k=min(((q.co.x-(i-1.5)*.0245)**2+q.co.y**2)**.5 for i in range(4)); q.co.z+=.0046*max(0,1-(k/.0105)**4)
    T=[o]
    for x,y,r in((.018,-.027,.06),(.034,-.024,-.08),(.026,-.036,0)): t=lathe('粒',rnds([(0,.0022),(.0056,.0022),(.0062,.0014),(.0062,-.0014),(.0056,-.0022),(0,-.0022)],.0006),tb,48); t.location=(x,y,.0022); t.rotation_euler=(r,r,0); T.append(t)
    join(T,(0,0,math.radians(20)))
def splint():
    wd=mat('添え木の板',(.42,.285,.155),.72,0,.28,22,.45,420,wear=(.60,.45,.28),dirt=.6); cl=mat('巻いた布',(.50,.475,.41),.95,0,.18,30,.6,800,dirt=.5,weave=30,spec=.2); L=[]
    for i,(y,rz) in enumerate(((-.027,.02),(.027,-.025))):
        o=loft('板',[[Vector((x,y+a*(1-.25*(abs(x)>.166)),z+.0008*noise.noise(Vector((x*14,a*50,i))))) for a,z in((-.017,-.0035),(.017,-.0035),(.017,.0035),(-.017,.0035))] for x in[-.172+.344*k/50 for k in range(51)]],wd,40); o.modifiers.new('b','BEVEL').width=.0012; o.rotation_euler=(0,0,rz); L.append(o)
    for x,tl in((-.095,.10),(.005,-.06),(.100,.08)):
        for k in range(3): 
            o=loft('布帯',[[Vector((x+(k-1)*.010+tl*c.x*.35+w+.0008*noise.noise(Vector((q*.7,k,x*9))),c.x,c.y+t)) for w,t in((-.0085,0),(.0085,0),(.0085,.0011),(-.0085,.0011))] for q,c in enumerate([Vector((.0495*math.copysign(abs(math.cos(a))**.35,math.cos(a)),(.0055+k*.0011)*math.copysign(abs(math.sin(a))**.55,math.sin(a)))) for a in[2*math.pi*j/64 for j in range(65)]])],cl,60); L.append(o)
        kn=ball('結び目',.0085,cl,(1.2,1,.7),.0016,160,x*10,4); kn.location=(x,-.012,.0115); L.append(kn)
        for s in(-1,1): L.append(loft('端',[[Vector((x+s*(.004+.030*t)+a*.2,-.012-.014*t+a,.0105-.004*t+h)) for a,h in((-.0055,0),(.0055,0),(.0055,.001),(-.0055,.001))] for t in[i/8 for i in range(9)]],cl,60))
    join(L,Matrix.Rotation(math.radians(38),3,'Z'))
def bat():
    wd=mat('使いこんだ木',(.40,.245,.115),.50,0,.26,18,.30,420,wear=(.20,.115,.055),dirt=.5,coat=.18); tp=mat('巻き布',(.10,.105,.11),.92,0,.22,60,.6,800,wear=(.24,.24,.24),dirt=.5); st=RAW(); P=[(0,-.390),(.020,-.390),(.0245,-.383),(.0245,-.374),(.0150,-.362),(.0128,-.340),(.0128,-.180),(.0160,-.05),(.0240,.12),(.0305,.25),(.0320,.36),(.0300,.392),(.0200,.404),(0,.406)]
    o=lathe('本体',rnds(P,.010,6),wd,96)
    for v in o.data.vertices: v.co+=v.normal*.0010*noise.noise(Vector((v.co.x*30,v.co.y*30,v.co.z*9)))-v.normal*.0024*max(0,noise.noise(v.co*24)-.40)*3*(v.co.z>.12)
    for i in range(20): z=-.352+i*.0085; tube('巻き',[(.0136*math.cos(t),.0136*math.sin(t),z+.0085*t/6.283) for t in[2*math.pi*k/28 for k in range(29)]],.0046,tp)
    for z in(.205,.232): lathe('補強の帯',rnds([(.0285+(z-.205)*.05,z-.006),(.0302+(z-.205)*.05,z-.006),(.0305+(z-.205)*.05,z+.006),(.0288+(z-.205)*.05,z+.006)],.0006),st,64)
    join([o for o in CUR.objects],Matrix.Rotation(math.radians(42),3,'Y'))
def rifle():
    """独自の猟銃：上下に2本の太さの違う筒（下は弾をしまう管）を3つの帯で束ね、横に引く輪の取っ手、綱を巻いた床"""
    wd=mat('古い木の床',(.205,.105,.050),.52,0,.30,16,.35,420,wear=(.40,.25,.13),dirt=.6,coat=.2); sl,rw=STEEL(),RAW(); hp=mat('麻ひも',(.36,.30,.20),.95,0,.25,120,.7,900,dirt=.7,spec=.15); lt=mat('革',(.17,.085,.04),.55,0,.16,60,.35,500,wear=(.38,.24,.14),dirt=.5); L=[]
    L.append(extrude('床',curve([(-.455,-.110),(-.440,.004),(-.300,.010),(-.215,.018),(-.150,.030),(-.150,.000),(-.168,-.012),(-.200,-.052),(-.226,-.066),(-.244,-.054),(-.232,-.028),(-.268,-.034)],.012,5),.034,wd,.0085,0,5,holes=[curve([(-.405,-.066),(-.398,-.026),(-.318,-.020),(-.298,-.040)],.010,5)[::-1]]))
    L.append(box('床当て',.010,.036,.112,lt,(-.452,0,-.052),.004,(0,math.radians(-7.5),0))); L.append(extrude('先台',curve([(.010,-.010),(.010,.012),(.250,.010),(.262,-.004),(.245,-.022),(.060,-.028)],.008,5),.036,wd,.0085,0,5))
    L.append(extrude('機関部',curve([(-.160,-.012),(-.160,.030),(-.130,.040),(.004,.040),(.022,.032),(.022,-.014),(-.010,-.022),(-.120,-.022)],.007,5),.032,sl,.0030,0,4))
    def cyl(n,x0,x1,z,r,m): o=lathe(n,rnds([(0,x0),(r,x0),(r,x1),(0,x1)],.0012),m,64); turn(o,(0,math.pi/2,0),(0,0,z)); L.append(o); return o
    cyl('筒',.015,.500,.026,.0092,sl); cyl('弾の管',.200,.425,.0035,.0072,sl); cyl('管の栓',.424,.434,.0035,.0084,rw); cyl('筒先',.470,.507,.026,.0118,sl); o=cyl('筒の穴',.5065,.5075,.026,.0050,mat('穴',(.006,.006,.006),1)); 
    for x in(.215,.310,.405): L.append(extrude('帯',curve([(x-.007,-.007),(x-.007,.038),(x+.007,.038),(x+.007,-.007)],.003),.0235,rw,.003,0,3))
    L.append(extrude('照星',[(.478,.036),(.492,.036),(.489,.052),(.485,.052)],.0032,sl,.0005)); L.append(extrude('照門',curve([(-.095,.038),(-.060,.038),(-.066,.052),(-.086,.052)],.003),.016,sl,.0012))
    L.append(extrude('薬室の窓',curve([(-.070,.012),(-.070,.030),(-.012,.030),(-.012,.012)],.004),.0332,rw,.0006)); L.append(tube('引く輪',[(-.030+.013*math.cos(t),-.030,.018+.013*math.sin(t)) for t in[2*math.pi*k/32 for k in range(32)]],.0026,rw,True,3)); L.append(tube('輪の軸',[(-.030,-.014,.018),(-.030,-.030,.018)],.0034,rw)); 
    L.append(tube('指守り',[(-.142,0,-.018),(-.140,0,-.040),(-.120,0,-.054),(-.085,0,-.054),(-.062,0,-.040),(-.058,0,-.020)],.0030,sl)); L.append(tube('引き金',[(-.100,0,-.018),(-.098,0,-.032),(-.103,0,-.044)],.0026,rw))
    for i in range(12): x=.110+i*.0052; L.append(tube('巻きひも',[(x+.001*math.sin(t),.0195*math.copysign(abs(math.cos(t))**.7,math.cos(t)),-.0075+.0200*math.copysign(abs(math.sin(t))**.7,math.sin(t))) for t in[2*math.pi*k/36 for k in range(36)]],.0027,hp,True))
    for x,z in((-.330,-.075),(.300,-.012)): L.append(tube('負い環',[(x+.008*math.cos(t),0,z-.004+.008*math.sin(t)) for t in[2*math.pi*k/24 for k in range(24)]],.0016,rw,True))
    L.append(tube('負い革',[(-.330+.630*t,-.004,-.083-.030*math.sin(math.pi*t)**.8+.063*t) for t in[k/40 for k in range(41)]],.0036,lt,res=2)); join(L,Matrix.Rotation(math.radians(-18),3,'Y'))
def rifle_round():
    br=mat('真鍮',(.66,.42,.15),.26,1,.18,120,.10,500,wear=(.9,.7,.35),dirt=.5); ld=mat('鈍い弾頭',(.30,.29,.28),.42,1,.12,120,.10,500,dirt=.3); st=mat('雷管',(.60,.55,.42),.3,1,.1,90)
    def rd(loc,rot): e=join([lathe('薬莢',rnds([(0,.0007),(.0058,.0007),(.0062,.0004),(.0062,.0013),(.0052,.0018),(.0052,.0030),(.0060,.0038),(.0056,.0440),(.0044,.0500),(.0044,.0580)],.0005),br,64),lathe('雷管',rnds([(0,-.0001),(.0024,-.0001),(.0026,.0008)],.0004),st,32),lathe('弾頭',[(.0042,.0570)]+[(.0042*math.cos(t)**.75,.0600+.0175*math.sin(t)) for t in[i*math.pi/2/20 for i in range(21)]],ld,64)]); e.location=loc; e.rotation_euler=rot
    for x,y in((-.014,.006),(0,.010),(.014,.005)): rd((x,y,0),(0,0,rnd.random()*6))
    rd((-.046,-.016,.0062),(math.pi/2,0,math.radians(82))); rd((-.026,-.036,.0062),(math.pi/2,0,math.radians(97)))
def worn_trousers():
    m=mat('色あせた綿',(.155,.170,.195),.95,0,.42,7,.5,760,wear=(.34,.36,.38),dirt=.6,spec=.15,weave=30); p2=mat('つぎ当て',(.23,.155,.090),.95,0,.2,14,.6,760,wear=(.40,.31,.21),dirt=.5,spec=.15,weave=24); dk=mat('破れの奥',(.040,.040,.042),1); tn=THREAD((.50,.44,.32)); fr=mat('ほつれ',(.42,.43,.42),.95)
    j=flat('脚',[(0,.50),(.185,.50),(.220,.38),(.238,.24),(.225,0),(.205,-.30),(.196,-.485),(.150,-.475),(.110,-.495),(.070,-.48),(.052,-.20),(.022,.12),(0,.155)],m,.0155,.94,.06,3.8,3.5,.65,8)
    on(j,[(.080,-.135),(.205,-.150),(.212,.020),(.078,.005)],p2,.0035); sew(j,[(.074,-.142),(.212,-.158),(.218,.028),(.071,.012),(.074,-.142)],tn,.0017,.017,.011); on(j,[(-.180,-.070),(-.105,-.085),(-.098,-.045),(-.190,-.030)],dk,.0005,.0006)
    for i in range(13): x=-.182+i*.0068; sew(j,[(x,-.028-.0010*i),(x+.002,-.086-.0008*i)],fr,.0007,.058,.050)
    on(j,[(-.183,.462),(.183,.462),(.183,.498),(-.183,.498)],m,.003); sew(j,[(-.183,.456),(.183,.456)],tn); sew(j,[(.026,.455),(.026,.26),(0,.18)],tn); [sew(j,[(s*.12,.45),(s*.215,.32)],tn) for s in(-1,1)]; studs(j,[(0,.480)],mat('さびた留め具',(.25,.15,.09),.6,.8,.3,60,.3,300),.0095)
def worn_shoes():
    lt=mat('すり切れた革',(.155,.090,.050),.62,0,.34,18,.5,420,wear=(.42,.31,.21),dirt=.6,coat=.08); so=mat('ゴム底',(.40,.37,.31),.85,0,.2,40,.4,500,dirt=.8); ln=mat('靴の中',(.050,.042,.036),1); lc=mat('靴ひも',(.42,.39,.32),.95,0,.2,120,.6,900,dirt=.6)
    def shoe(loc,rz,sd):
        n0=set(CUR.objects); o=melt('甲',[((-.075,0,.040),(-.070,0,.074),.036,.034,1),((-.070,0,.036),(.020,0,.036),.038,.040,.95),((.020,0,.036),(.090,0,.030),.042,.038,.74),((-.050,0,.066),(.030,0,.050),.031,.034,.9)],lt,.0032,9)
        for q in o.data.vertices: c=q.co; q.co+=q.normal*(.0016*noise.noise(c*26+Vector((sd,0,0)))+.0013*math.sin(c.x*210)*max(0,1-abs(c.x-.045)/.028)); q.co.z=min(max(q.co.z,.010),.096)
        P=[(q.co.x,q.co.y) for q in o.data.vertices if q.co.z<.030]; F=curve([P[i] for i in geometry.convex_hull_2d(P)][::3],.006,2); X=sum(x for x,_ in F)/len(F); K=lambda k,z:[Vector((X+(x-X)*k,y*k,z)) for x,y in F]
        loft('底',[K(.97,0),K(1.0,.003),K(1.025,.014),K(1.02,.019),K(.98,.021)],so,30); T=[(q.co.x,q.co.y) for q in o.data.vertices if q.co.z>.0955]; cx=sum(x for x,_ in T)/len(T); ax=(max(x for x,_ in T)-min(x for x,_ in T))/2; ay=max(y for _,y in T)
        loft('口',[ell((cx,0,.0955),ax*.94,ay*.92,40),ell((cx,0,.0968),ax*.92,ay*.90,40)],ln); tube('口の縁',[tuple(p) for p in ell((cx,0,.0955),ax,ay,48)],.0028,lt,True,3)
        ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get()); Zt=lambda x,y:(lambda r:r[1].z if r[0] else .06)(ev.ray_cast(Vector((x,y,.3)),Vector((0,0,-1))))
        for i in range(4):
            x=-.012+i*.0135
            for s in(-1,1): tube('ひも',[(x+s*.0045*(t-.5)*2,(t-.5)*.034,Zt(x+s*.0045*(t-.5)*2,(t-.5)*.034)+.0016) for t in[k/10 for k in range(11)]],.0014,lc)
        for s in(-1,1): tube('結び',[(-.016-.010*math.sin(t),s*(.010*(1-math.cos(t))),Zt(-.010,s*.004)+.003+.003*math.sin(t/2)) for t in[2*math.pi*k/24 for k in range(24)]],.0014,lc,True)
        e=bpy.data.objects.new('片方',None); link(e)
        for q in list(CUR.objects):
            if q not in n0 and q!=e and q.parent is None: q.parent=e
        e.location=loc; e.rotation_euler=(0,0,rz)
    shoe((-.012,.060,0),-.34,1); shoe((.012,-.050,0),-.56,7)
VIEW.update(dict(bean_can=(16,0),soda_can=(14,0),water_bottle=(8,0),crackers=(62,0),hard_bread=(34,0),berries=(48,0),apple=(18,0),potato=(38,0),chocolate=(48,0),dried_fish=(66,0),antibiotic_shot=(8,0),saline_shot=(8,0),charcoal=(18,0),fever_pill=(42,0),water_tablet=(48,0),splint=(56,0),bat=(8,0),rifle=(8,0),rifle_round=(24,0),worn_trousers=(76,0),worn_shoes=(30,0)))
MORE+=[bean_can,soda_can,water_bottle,crackers,hard_bread,berries,apple,potato,chocolate,dried_fish,antibiotic_shot,saline_shot,charcoal,fever_pill,water_tablet,splint,bat,rifle,rifle_round,worn_trousers,worn_shoes]

# ---- 生き延びる遊びの品物：薪、魚、焼いた芋、釣り糸
LOW=globals().get('LOW',False)      # 世界に置く軽い形を焼く時だけ True（loot.py）。細い部品は後から減らすと崩れるので、最初から軽く組む
def shell(name,rings,m,uv=True,cap=None,close=True):
    """輪を並べた面。横が輪の番号、縦が輪の中の位置の UV を持つ。cap は両端の素材"""
    n=len(rings[0]); K=len(rings); me=bpy.data.meshes.new(name); jn=n if close else n-1; F=[(i*n+j,(i+1)*n+j,(i+1)*n+(j+1)%n,i*n+(j+1)%n) for i in range(K-1) for j in range(jn)]
    me.from_pydata([tuple(p) for r in rings for p in r],[],F); me.materials.append(m); u=me.uv_layers.new()
    for f in range(len(F)):
        i,j=divmod(f,jn)
        for l,(a,b) in zip(me.polygons[f].loop_indices,((i,j),(i+1,j),(i+1,j+1),(i,j+1))): u.data[l].uv=(a/(K-1),1-b/jn)
        me.polygons[f].use_smooth=True
    bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(me); bm.free(); return link(bpy.data.objects.new(name,me))
def firewood():
    sp=mat('割れ目',(1,1,1),.86,0,tex='wood_split.png',height='wood_split_h.png',hs=.9,bump=.35,bs=420,dirt=.45,spec=.25); bk=mat('樹皮',(1,1,1),.95,0,tex='wood_bark.png',height='wood_bark_h.png',hs=.8,bump=.6,bs=300,dirt=.3,spec=.15); en=mat('小口',(1,1,1),.9,0,tex='wood_end.png',bump=.5,bs=500,dirt=.4,spec=.2); rp=mat('縄',(.40,.315,.19),.95,0,.28,150,.8,900,dirt=.65,spec=.15); L=[]
    def log(a0,a1,R,ln,loc,rot,sd):
        """丸太を縦に割った一片。a0〜a1 が樹皮の側"""
        N,K=(8,8) if LOW else (26,40); am=(a0+a1)/2; g=.60*R; gx,gy=g*math.cos(am),g*math.sin(am); arc=[(R*math.cos(a0+(a1-a0)*j/N)-gx,R*math.sin(a0+(a1-a0)*j/N)-gy) for j in range(N+1)]; tip=(-gx,-gy); M=3 if LOW else 14; ed=[]
        for (px,py),(qx,qy) in((arc[-1],tip),(tip,arc[0])): ed.append([(px+(qx-px)*j/M,py+(qy-py)*j/M) for j in range(M+1)])
        nz=lambda p,f,k:noise.noise(Vector((p[0]*f+sd*7,p[1]*f,p[2]*f*k)))
        def ring(P,t,rough,grain):
            z=(t-.5)*ln; o=[]
            for x,y in P:
                bend=.004*math.sin(t*2.6+sd); d=1+rough*nz((x,y,z),46,.35)+grain*noise.noise(Vector((x*260+sd,y*260,z*7))); o.append(Vector((x*d+bend,y*d,z+.0035*noise.noise(Vector((x*60,y*60,sd+(t>.5)*9)))*(abs(t-.5)*2)**40)))
            return o
        T=[i/K for i in range(K+1)]; q=[shell('樹皮',[ring(arc,t,.09,.02) for t in T],bk,close=False)]
        for P in ed: q.append(shell('割れ面',[ring(P,t,.09,.055) for t in T],sp,close=False))
        loop=arc+ed[0][1:]+ed[1][1:-1]
        for t in(0,1):
            P=ring(loop,t,.09,.02); c=sum(P,Vector())/len(P); me=bpy.data.meshes.new('小口'); me.from_pydata([tuple(c)]+[tuple(p) for p in P],[],[(0,1+i,1+(i+1)%len(P)) for i in range(len(P))]); me.materials.append(en); u=me.uv_layers.new()
            for l in me.loops: v=me.vertices[l.vertex_index].co; u.data[l.index].uv=(.5+v.x/R*.46,.5+v.y/R*.46)
            bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
            for f in bm.faces:
                if f.normal.z*(t-.5)<0: f.normal_flip()
            bm.to_mesh(me); bm.free(); q.append(link(bpy.data.objects.new('小口',me)))
        e=bpy.data.objects.new('薪',None); link(e)
        for o in q: o.parent=e
        e.rotation_euler=rot; e.location=loc; return e
    h=math.pi/2
    # 横に寝かせて三角に積む。樹皮の側と割れ面の側を見せ分ける
    A=log(-.75,.85,.056,.34,(0,0,0),(0,h,-.02),1); B=log(1.2,2.9,.056,.355,(.006,0,0),(0,h,.02),2); D=log(3.0,4.75,.056,.33,(-.005,0,0),(0,h,.03),3); L+=[A,B,D]
    def pts2(e): bpy.context.view_layer.update(); return [(o.matrix_world@v.co) for o in e.children for v in o.data.vertices]
    a,b=pts2(A),pts2(B); A.location.z-=min(p.z for p in a); B.location.z-=min(p.z for p in b); A.location.y-=max(p.y for p in a)-.005; B.location.y-=min(p.y for p in b)+.005
    a,b,d=pts2(A),pts2(B),pts2(D); D.location.y-=sum(p.y for p in d)/len(d); d=pts2(D); tops,lows={},{}
    for p in a+b: k=(round(p.x/.012),round(p.y/.006)); tops[k]=max(tops.get(k,-1),p.z)
    for p in d: k=(round(p.x/.012),round(p.y/.006)); lows[k]=min(lows.get(k,9),p.z)
    D.location.z-=min(lows[k]-tops[k] for k in lows if k in tops)+.003; bpy.context.view_layer.update()
    # 縄：3本の外側を回る形に沿わせる
    pts=[]
    for o in CUR.objects:
        if o.type=='MESH': pts+=[o.matrix_world@v.co for v in o.data.vertices]
    for x0,sd in((-.085,0),(.080,1)):
        near=[(p.y,p.z) for p in pts if abs(p.x-x0)<.012]; H=geometry.convex_hull_2d(near); H=[Vector(near[i]) for i in H]; c=sum(H,Vector((0,0)))/len(H); R=[]
        for i in range(120):
            a=2*math.pi*i/120; d=Vector((math.cos(a),math.sin(a))); R.append(max(d.dot(v-c) for v in H))
        P=[]
        for i in range(120):
            a=2*math.pi*i/120; d=Vector((math.cos(a),math.sin(a))); best=1e9      # 凸の外形と、向き a の線との交点
            for k in range(len(H)):
                p,q=H[k]-c,H[(k+1)%len(H)]-c; e=q-p; den=d.x*e.y-d.y*e.x
                if abs(den)<1e-9: continue
                t=(p.x*e.y-p.y*e.x)/den; s=(p.x*d.y-p.y*d.x)/den
                if t>0 and -1e-6<=s<=1.000001: best=min(best,t)
            P.append(c+d*(best+.0022))
        if LOW:
            for tn in(0,1,2): L.append(tube('縄',[(x0+(tn-1)*.0078,P[k].x,P[k].y) for k in range(0,120,6)],.0046,rp,True,0))
        for turnn in(() if LOW else (0,1,2)):
            for ph in(0,math.pi):          # 2本よりの縄
                T=[]
                for i in range(361):
                    a=i/360*120; k=int(a)%120; y=P[k].lerp(P[(k+1)%120],a-int(a)); n=(y-c).normalized(); w=i*.42+ph; T.append((x0+turnn*.0078-.0078+.0022*math.cos(w)+.0015*math.sin(i*.05+turnn),y.x+n.x*.0020*math.sin(w),y.y+n.y*.0020*math.sin(w)))
                L.append(tube('縄',T[:-1],.0025,rp,True,1))
        top=max(P,key=lambda v:v.y); L.append(ball('結び目',.0088,rp,(1.25,1.0,.9),.0014,240,sd,1 if LOW else 4)); L[-1].location=(x0,top.x-.004,top.y+.004)
        for s in(-1,1): L.append(tube('縄の端',[(x0+s*(.004+.024*t)+.004*math.sin(t*5+sd),top.x-.004+s*.012*t,top.y+.006+.006*math.sin(t*3)-.012*t*t) for t in[i/(4 if LOW else 14) for i in range(5 if LOW else 15)]],.0028,rp,False,0 if LOW else 2))
    join([o for o in CUR.objects if o.parent is None],(0,0,math.radians(24)))
def cod(tex,cooked):
    """タラに似た丸い胴の魚。背びれ3枚、しりびれ2枚、あごのひげ"""
    b=.022 if not cooked else 0
    sk=mat('皮'+tex,(1,1,1),.34 if not cooked else .52,0,tex=tex+'.png',height='fish_grilled_h.png' if cooked else None,hs=.7,bump=.22 if not cooked else .8,bs=520 if not cooked else 260,dirt=.25,coat=.38 if not cooked else .22,sss=.05); fn=mat('ひれ'+tex,(.235,.205,.125) if not cooked else (.13,.070,.034),.55 if not cooked else .78,0,.38,130,.7,320,dirt=.45,sss=.08,coat=.08); K=72; N=48; L=[]
    PR=[(0,.0055),(.035,.0125),(.09,.0200),(.17,.0278),(.27,.0335),(.38,.0338),(.50,.0290),(.63,.0215),(.76,.0142),(.88,.0088),(.95,.0072),(1,.0088)]
    def half(t):
        t=min(1,max(0,t)); i=max(k for k in range(len(PR)-1) if PR[k][0]<=t); g=lambda k:PR[max(0,min(len(PR)-1,k))]; (x0,y0),(x1,y1),(x2,y2),(x3,y3)=g(i-1),g(i),g(i+1),g(i+2); u=(t-x1)/(x2-x1); m1=(y2-y0)/(x2-x0 or 1)*(x2-x1); m2=(y3-y1)/(x3-x1 or 1)*(x2-x1)
        return (2*u**3-3*u**2+1)*y1+(u**3-2*u**2+u)*m1+(-2*u**3+3*u**2)*y2+(u**3-u**2)*m2
    X=lambda x:(x+.150)/.270
    side=lambda t:half(t)*(.66-.36*max(0,t-.3)); bow=lambda t:.006*math.sin(t*2.6)*(.6 if not cooked else .3)
    def surf(x,y): t=X(x); q=min(.999,abs(y)/half(t)/(1+.10*math.exp(-((t-.33)/.2)**2)*(y<0))); return side(t)*(1-q*q)**.46+bow(t)
    rings=[[Vector((-.1525,-.001+.003*math.cos(2*math.pi*j/N),.002*math.sin(2*math.pi*j/N)+bow(0))) for j in range(N)]]
    for i in range(K+1):
        t=i/K; h=half(t); w=side(t); r=[]
        for j in range(N):
            a=2*math.pi*j/N; s=math.sin(a); c=math.cos(a); y=h*c*(1 if c>0 else 1+.10*math.exp(-((t-.33)/.2)**2)); k=1-.035*math.exp(-((t-.225)/.008)**2)*(abs(s)>.3); r.append(Vector((-.150+.270*t,y*k-.0015*math.exp(-t*30),w*abs(s)**.92*math.copysign(1,s)*k+bow(t))))
        rings.append(r)
    me=shell('胴',rings,sk); u=me.data.uv_layers[0]
    for l in u.data: v=(1-l.uv[1])*2; l.uv=(l.uv[0],1-(v if v<=1 else 2-v))      # 縦は背から腹まで。左右で同じ絵
    if cooked: rough3(me,.0011,120,3)
    L.append(me); top=lambda x:half(X(x))
    def fin(P,th=.0011,z=0,wave=.0012,sd=0):
        q=extrude('ひれ',[(a,b*(.82 if cooked else 1)) for a,b in P],th,fn,.0003); q.data.transform(Matrix.Rotation(-math.pi/2,4,'X')); bm=bmesh.new(); bm.from_mesh(q.data); bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=2,use_grid_fill=True); bm.to_mesh(q.data); bm.free()
        for v in q.data.vertices: v.co.z+=z+wave*math.sin(v.co.x*330+sd)*min(1,abs(v.co.y)/.04)
        L.append(q); return q
    def back(x0,x1,h,lean,s=1,n=22):
        """根元が胴に沿い、先が細かくぎざつくひれ"""
        A=[(x0+(x1-x0)*i/n,s*(top(x0+(x1-x0)*i/n)-.003)) for i in range(n+1)]; B=[(x0+(x1-x0)*i/n+lean*math.sin(math.pi*(i/n)**.7),s*(top(x0+(x1-x0)*i/n)+h*math.sin(math.pi*min(1,(i/n)*.93+.10)**.62)*(1-.055*(i%2)))) for i in range(n+1)]; return A+B[::-1]
    fin(back(-.066,-.022,.024,.010),sd=1); fin(back(-.015,.042,.019,.010),sd=2); fin(back(.049,.088,.015,.008),sd=3); fin(back(-.010,.040,.016,.009,-1),sd=4); fin(back(.047,.086,.013,.008,-1),sd=5)
    fin([(.112,.009),(.124,.013),(.150,.034),(.158,.036),(.154,.018),(.151,0),(.154,-.018),(.158,-.036),(.150,-.034),(.124,-.013),(.112,-.009)],.0014,.004,sd=6)
    p=fin([(-.084,-.002),(-.070,-.001),(-.048,-.010),(-.044,-.018),(-.052,-.020),(-.070,-.016),(-.084,-.009)],.0010,0,.0008,7); p.location=(0,.002,surf(-.072,-.004)+.0030); p.rotation_euler=(.30,.05,-.10)
    ey=mat('白目'+tex,(.62,.60,.44) if not cooked else (.80,.78,.70),.12 if not cooked else .6,0,.2,300,dirt=.1,coat=1-.8*cooked); pu=mat('ひとみ'+tex,(.010,.010,.012) if not cooked else (.55,.53,.47),.08 if not cooked else .7,0,dirt=0,coat=1-.9*cooked)
    for r,m,dz in((.0066,ey,-.0012),(.0041,pu,.0010)): e=ball('目',r,m,(1,1,.42),sub=4); e.location=(-.1240,.0055,surf(-.1240,.0055)+dz); e.rotation_euler=(-.45,-.20,0); L.append(e)
    dk=mat('溝'+tex,(.075,.050,.038),.7,0,dirt=.3); on3=lambda x,y,d=0:(x,y,surf(x,y)+d)
    L.append(tube('口',[on3(-.1495+.021*t,-.0042-.0032*t,-.0002) for t in[i/14 for i in range(15)]],.0008,dk)); L.append(tube('えら',[on3(-.0905+.0065*math.cos(a),.0215*math.sin(a)-.003,-.0003) for a in[-1.25+2.4*i/24 for i in range(25)]],.0009,dk))
    if not cooked: L.append(tube('ひげ',[(-.138-.003*t,-.012-.010*t,.003+.002*math.sin(t*4)) for t in[i/8 for i in range(9)]],.0007,fn))
    return L,surf
def raw_fish():
    L,_=cod('fish_raw',False); join(L,(0,0,math.radians(20)))
def grilled_fish():
    L,_=cod('fish_grilled',True); wd=mat('串',(.42,.285,.15),.85,0,.25,70,.5,600,dirt=.5,wear=(.62,.47,.28)); st=[(-.190+.352*t,.0035*math.sin(t*9)-.002,.0045+.0018*math.sin(t*5)) for t in[i/40 for i in range(41)]]; q=tube('串',st,.0042,wd,False,4)
    for v in q.data.vertices:      # 手元は太く、先は削ってとがらせる
        t=(v.co.x+.190)/.352; k=min(1,max(.05,t/.10)); c=Vector((v.co.x,.0035*math.sin(t*9)-.002,.0045+.0018*math.sin(t*5))); d=v.co-c; v.co=c+d*k*(.85+.25*(1-t))
    rough3(q,.0005,160,4); ch=mat('焦げた先',(.028,.022,.018),.95,0,dirt=.2); join(L+[q],(0,0,math.radians(20)))
def layer(m,at,col,rough=None):
    """頂点に持たせた値 at（0〜1）の分だけ、色を上から混ぜる"""
    n,l=m.node_tree.nodes,m.node_tree.links; b=n['Principled BSDF']; I=b.inputs['Base Color']; q=n.new('ShaderNodeAttribute'); q.attribute_name=at; t=n.new('ShaderNodeTexCoord'); z=n.new('ShaderNodeTexNoise'); z.inputs['Scale'].default_value=260; z.inputs['Detail'].default_value=5; l.new(t.outputs['Object'],z.inputs[0])
    a=n.new('ShaderNodeMapRange'); a.inputs[1].default_value=.3; a.inputs[2].default_value=.7; a.inputs[3].default_value=.82; a.inputs[4].default_value=1.12; l.new(z.outputs[0],a.inputs[0]); c=n.new('ShaderNodeMix'); c.data_type='RGBA'; c.blend_type='MULTIPLY'; c.inputs[0].default_value=1; c.inputs[6].default_value=(*col,1); l.new(a.outputs[0],c.inputs[7])
    x=n.new('ShaderNodeMix'); x.data_type='RGBA'; l.new(q.outputs['Fac'],x.inputs[0]); l.new(I.links[0].from_socket,x.inputs[6]); l.new(c.outputs[2],x.inputs[7]); l.new(x.outputs[2],I)
def baked_potato():
    sk=mat('焼けた皮',(.215,.120,.055),.80,0,.50,30,1.0,420,wear=(.40,.26,.13),dirt=.55,sss=.05); layer(sk,'flesh',(.84,.69,.36)); layer(sk,'char',(.035,.024,.017)); o=ball('いも',.040,sk,(1.34,.98,.86),0,1,5,7); me=o.data
    W=lambda x:.0092*max(0,1-(abs(x-.002)/.037)**2.0)**.6; path=lambda x:.0040*math.sin(x*70+.4)+.0013*math.sin(x*240+1); S=lambda a,b,v:(lambda t:t*t*(3-2*t))(min(1,max(0,(v-a)/(b-a))))
    for v in me.vertices:
        d=v.co.normalized(); v.co*=1+.09*noise.noise(d*1.4+Vector((5,0,0)))+.035*noise.noise(d*3.4)+.007*noise.noise(d*15)+.004*abs(noise.noise(d*30))
    fa=me.attributes.new('flesh','FLOAT','POINT'); ca=me.attributes.new('char','FLOAT','POINT')
    for i,v in enumerate(me.vertices):
        p=v.co.copy(); c=S(.30,.62,noise.fractal(p*30+Vector((3,1,0)),1,2,5)+.25*noise.noise(p*170))*.85; f=0; w=W(p.x) if p.z>.004 else 0
        if w>.0004:
            e=abs(p.y-path(p.x)-.0006*noise.noise(p*330))/w
            if e<1.7:
                f=1-S(.90,1.02,e); lump=noise.noise(p*120)*.0030+noise.noise(p*310)*.0014+abs(noise.noise(p*620))*.0010; body=.0004-.0050*math.exp(-((e-.86)/.14)**2)-.0030*math.exp(-(e/.16)**2)+lump
                lip=.0030*math.exp(-((e-1.12)/.22)**2); v.co.z=p.z+f*body*min(1,w/.004)+(1-f)*lip*min(1,w/.004); c=max(c*(1-f),(1-S(.05,.26,abs(e-1.03)))*(.55+.45*noise.noise(p*90))); c=max(0,min(1,c))
        fa.data[i].value=f; ca.data[i].value=c
    join([o],(.16,0,math.radians(-22)))
def fishing_line():
    wd=mat('糸巻きの木',(.40,.245,.12),.62,0,.42,34,.45,420,wear=(.60,.43,.25),dirt=.6,coat=.12); ln=mat('釣り糸',(.70,.72,.62),.28,0,.10,90,.25,700,dirt=.35,coat=.45,sss=.05); ld=mat('鉛',(.235,.24,.25),.55,.75,.15,60,.5,360,wear=(.48,.48,.48),dirt=.5); hk=mat('針',(.56,.55,.52),.24,1,.08,60,.1,600,dirt=.3,wear=(.8,.8,.78)); L=[]; H=.060; F=.027
    if LOW: return fishing_low(wd,ln,ld,hk,H,F)
    L.append(lathe('糸巻き',rnds([(0,0),(F-.001,0),(F,.0012),(F,.0072),(F-.002,.0090),(.0135,.0106),(.0135,H-.0106),(F-.002,H-.0090),(F,H-.0072),(F,H-.0012),(F-.001,H),(.0062,H),(.0058,H-.0030),(0,H-.0030)],.0016),wd,96,dent=.012,sd=3))
    P=[]; n=25
    for lay,r in((0,.0212),(1,.0228)):
        for i in range(n*40+1):
            t=i/(n*40); u=t if lay==0 else 1-t; a=2*math.pi*i/40; b=.0010*math.sin(a*.5+lay)+.0008*noise.noise(Vector((i*.03,lay,0))); P.append((r*math.cos(a)+0,r*math.sin(a),.0122+(H-.0244)*u+b))
    L.append(lathe('巻いた糸の芯',[(.012,.0114),(.0209,.0116),(.0217,H*.5),(.0209,H-.0116),(.012,H-.0114)],ln,64)); L.append(tube('巻いた糸',P,.00078,ln,False,1))
    # 端の糸は手前に垂れて、重りと針へ
    a0=-1.15; s=Vector((.0232*math.cos(a0),.0232*math.sin(a0),.030)); C=[s,s+Vector((.008,-.012,-.010)),Vector((.030,-.040,.0018)),Vector((.052,-.036,.0014)),Vector((.060,-.018,.0014)),Vector((.066,-.004,.0016))]; Q=[]
    for i in range(len(C)-1):
        p0,p1,p2,p3=C[max(0,i-1)],C[i],C[i+1],C[min(len(C)-1,i+2)]
        for k in range(16): t=k/16; Q.append(tuple(.5*((2*p1)+(p2-p0)*t+(2*p0-5*p1+4*p2-p3)*t*t+(3*p1-p0-3*p2+p3)*t**3)))
    Q.append(tuple(C[-1])); L.append(tube('垂れた糸',Q,.00080,ln,False,1))
    w=lathe('重り',rnds([(0,-.0085),(.0022,-.0080),(.0052,-.0040),(.0052,.0030),(.0020,.0082),(0,.0085)],.0016),ld,40,dent=.05,sd=5); w.rotation_euler=(0,math.pi/2,math.radians(35)); w.location=(.044,-.0400,.0052); L.append(w)
    G=[(.0,.019),(.0,.0)]+[(.0068-.0068*math.cos(a),-.0068*math.sin(a)) for a in[math.pi*i/18 for i in range(1,19)]]+[(.0137,.0050),(.0134,.0085)]; c0=Vector((.066,.000,.0016)); k=[(c0.x+u,c0.y+.019-v,c0.z) for u,v in G]; L.append(tube('針',k,.00105,hk,False,3))
    ex,ey,ez=k[-1]; L.append(tube('かえし',[(ex,ey,ez),(ex-.0008,ey-.0010,ez),(ex-.0036,ey+.0026,ez)],.0007,hk,False,2)); L.append(tube('針の輪',[(k[0][0]+.0021*math.cos(a),k[0][1]-.0021+.0021*math.sin(a)+.0004,k[0][2]) for a in[2*math.pi*i/20 for i in range(20)]],.0007,hk,True,2))
    join(L,(0,0,math.radians(0)))
def fishing_low(wd,ln,ld,hk,H,F):
    L=[lathe('糸巻き',[(0,0),(F-.001,0),(F,.0014),(F,.0078),(F-.002,.0095),(.0200,.0100)],wd,20),lathe('糸巻き上',[(.0200,H-.0100),(F-.002,H-.0095),(F,H-.0078),(F,H-.0014),(F-.001,H),(.0062,H),(.0056,H-.0040),(0,H-.0040)],wd,20)]
    Z=[.0100+(H-.0200)*i/12 for i in range(13)]; L.append(lathe('巻いた糸',[(.0226+.0009*(i%2),z) for i,z in enumerate(Z)],ln,20)); a=-1.15
    L.append(tube('垂れた糸',[(.0232*math.cos(a),.0232*math.sin(a),.030),(.016,-.031,.018),(.024,-.038,.004),(.036,-.041,.0014),(.052,-.036,.0014),(.060,-.018,.0014),(.066,-.004,.0016)],.0011,ln,False,0))
    w=lathe('重り',[(0,-.0085),(.0046,-.0045),(.0052,.0030),(0,.0085)],ld,8); w.rotation_euler=(0,math.pi/2,math.radians(35)); w.location=(.044,-.0400,.0052); L.append(w)
    L.append(tube('針',[(.066,-.003,.0016),(.066,.017,.0016)]+[(.066+.0068-.0068*math.cos(t),.017+.0068*math.sin(t),.0016) for t in[math.pi*i/6 for i in range(1,7)]]+[(.0793,.010,.0016)],.0012,hk,False,0)); join(L)
def paper_map():
    """じゃばらに畳んだ古い地図。いちばん上の面が少し浮いている"""
    pp=mat('地図の紙',(1,1,1),.90,0,tex='map_sheet.png',bump=.35,bs=420,dirt=.35,spec=.15,sss=.02); bk=mat('地図の裏',(.62,.55,.41),.92,0,.16,40,.4,420,dirt=.45,spec=.15); X,Y=.112,.205; T=.0021; n=5 if LOW else 14; L=[]; z=0; side=1; line=[]; ups=[0,.0010,.0018,.0052]      # ups は折り目の反対側が浮く量
    for k in range(4):
        a,b=(-X/2,X/2) if side>0 else (X/2,-X/2); u=ups[k]; r=.0016
        for i in range(n+1):
            t=i/n; e=(1-t) if k==0 else t; line.append((a+(b-a)*t*1.0+(.0009*math.sin(t*5+k) if not LOW else 0),z+u*(t if k==3 else .5*math.sin(math.pi*t))+(.022*max(0,t-.10)**1.6 if k==3 else 0),(k+t)/4,k))
        z+=T+u*(1 if k==3 else .4); side=-side
    K=10 if LOW else 40; rows=[]
    for x,zz,u,k in line: rows.append([Vector((x,(j/K-.5)*Y,zz+(.0010*noise.noise(Vector((x*30+k*3,j*.22,k)))+.0022*(abs(j/K-.5)*2)**4*(k==3))*(0 if LOW and k<3 else 1))) for j in range(K+1)])
    f=shell('地図',rows,pp,close=False); u=f.data.uv_layers[0]
    f.data.materials.append(bk); s=f.modifiers.new('厚み','SOLIDIFY'); s.thickness=.00055; s.material_offset=1; s.material_offset_rim=1; s.offset=-1; L.append(f); join(L,(0,0,math.radians(-24)))
def compass():
    """真ちゅうの蓋つき方位磁石。黒い盤、白い目盛り、赤い北の針、覗くための細い窓のある蓋"""
    br=mat('古い真ちゅう',(.34,.235,.095),.36,1,.22,60,.16,420,wear=(.66,.52,.27),dirt=.75); dk=mat('黒い盤',(.022,.024,.024),.55,0,.12,80,.05,600,dirt=.15); wh=mat('目盛りの白',(.80,.78,.68),.6,0,.06,80,.05,600,dirt=.1); rd=mat('北の針',(.62,.055,.035),.42,0,.08,80,.05,600,dirt=.1); gl=mat('ガラス',(.95,.97,.97),.04,0,.02,8,.01,40,dirt=0,trans=1,alpha=.16,coat=1); R=.0265; L=[]
    L.append(lathe('胴',rnds([(0,0),(R-.002,0),(R,.0018),(R,.0100),(R-.0009,.0112),(R-.0032,.0112),(R-.0036,.0066),(0,.0066)],.0007),br,48 if LOW else 160)); L.append(lathe('盤',[(R-.0037,.0067),(.0005,.0069),(0,.0069)],dk,32 if LOW else 96)); 
    for i in range(36 if LOW else 72):
        a=i*2*math.pi/(36 if LOW else 72); big=i%(9 if LOW else 18)==0; mid=i%(3 if LOW else 6)==0; q=.0052 if big else .0034 if mid else .0018; r=R-.0045-q/2; L.append(box('目盛り',.0009 if big else .00045,q,.00025,wh,(r*math.sin(a),r*math.cos(a),.0071),0,(0,0,-a)))
    L.append(extrude('北の印',[(-.0021,.0098),(.0021,.0098),(0,.0142)],.00025,wh,0)); turn(L[-1],(0,0,0),(0,0,.0071))
    for m,k in((rd,1),(wh,-1)): L.append(extrude('針',[(-.0021,0),(.0021,0),(0,.0172*k)][::k],.0004,m,0)); turn(L[-1],(0,0,math.radians(-24)),(0,0,.0080))
    L.append(lathe('軸',rnds([(0,.0096),(.0016,.0092),(.0019,.0070)],.0004),br,24)); L.append(lathe('ガラス',[(R-.0034,.0104),(.012,.0108),(0,.0109)],gl,32 if LOW else 96))
    # 蓋：奥へ開いて立つ。まん中に細い窓
    lid=lathe('蓋',rnds([(0,.0022),(R-.0030,.0022),(R-.0016,.0004),(R-.0004,.0006),(R,.0022),(R-.0008,.0034),(R-.0030,.0040),(0,.0042)],.0006),br,48 if LOW else 160); slit=box('窓',.0030,.0250,.02,dk,(0,.001,0),.0008); b=lid.modifiers.new('窓','BOOLEAN'); b.operation='DIFFERENCE'; b.object=slit; slit.hide_render=True; slit.display_type='WIRE'; wire=box('覗く線',.00035,.0250,.00035,br,(0,.001,.0031),0); h=join([lid,slit,wire],(math.radians(112),0,0)); h.location=(0,R*.625+.0020,.0100+R*.927); L.append(h)
    L.append(tube('ちょうつがい',[(-.0072,R+.0022,.0106),(.0072,R+.0022,.0106)],.0019,br,False,0)); c=bpy.data.curves.new('環','CURVE'); c.dimensions='3D'; c.bevel_depth=.00095; c.bevel_resolution=2 if LOW else 5; sp=c.splines.new('POLY'); N=16 if LOW else 40; sp.points.add(N-1); sp.use_cyclic_u=True
    for i in range(N): t=i*2*math.pi/N; sp.points[i].co=(.0072*math.cos(t),-R-.0072+.0078*math.sin(t),.0052+.0012*math.sin(t),1)
    c.materials.append(br); L.append(link(bpy.data.objects.new('環',c))); L.append(box('留め具',.0062,.0034,.0040,br,(0,-R-.0004,.0080),.0008)); join(L,(0,0,math.radians(-22)))
VIEW.update(dict(map=(46,0),compass=(38,0),firewood=(34,0),raw_fish=(64,0),grilled_fish=(64,0),baked_potato=(44,0),fishing_line=(36,0)))
MORE+=[firewood,raw_fish,grilled_fish,baked_potato,fishing_line,paper_map,compass]
paper_map.__name__='map'
