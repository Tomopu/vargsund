"""食べ物12種（即8、焼4）。items.py から読み込まれ、kit.py の部品を使う。寸法は m、手前は -y"""
# ---- 缶。札の下の胴は作らない（重ねると、軽くした時に突き抜けるため）
def dents(L): return lambda a,z: sum(d*math.exp(-((((a-A+math.pi)%(2*math.pi)-math.pi)*.040)**2+(z-Z)**2*.6)/w**2) for A,Z,d,w in L)
def peach_can():
    R=.0405; h=.114; a0=math.radians(-15); D=dents([(5.35,.078,.0040,.014),(4.05,.022,.0022,.010),(2.0,.060,.0034,.016)]); st=rust(mat('ブリキ',(.60,.59,.56),.30,1,.12,60,.10,500,wear=(.78,.77,.73),dirt=.6)); lb=mat('桃の札',(1,1,1),.50,0,tex='peach_label.png',bump=.22,bs=240,dirt=.35,coat=.18,worn=.42)
    P=[(0,.0020),(R-.006,.0020),(R-.0046,0),(R+.0012,0),(R+.0014,.0012),(R+.0012,.0026),(R-.0002,.0036),(R-.0002,.0085)]; Q=[(R-.0002,h-.0085),(R-.0002,h-.0036),(R+.0012,h-.0026),(R+.0014,h-.0012),(R+.0010,h),(R-.0022,h),(R-.0032,h-.0042),(R-.0068,h-.0042),(R-.0080,h-.0030),(R-.0096,h-.0030),(R-.0106,h-.0040),(.0262,h-.0040),(.0250,h-.0032),(.0236,h-.0040),(.011,h-.0040),(0,h-.0040)]
    for n,p in(('底',P),('ふた',Q)):
        o=lathe(n,rnds(p,.0007),st,192); attr(o,'rust',lambda c,_:.72*ss(.05,1.0,.7*fb(c,80,3)+.6*fb(c,320,5,6)+.40*ss(R-.004,R+.001,math.hypot(c.x,c.y))-.12+.18*(c.z<.01)))
        move(o,lambda c,_:c-Vector((c.x,c.y,0)).normalized()*D(math.atan2(c.y,c.x)%(2*math.pi),c.z) if math.hypot(c.x,c.y)>.036 else c)
    z0,z1=.0070,h-.0070; w=lambda a,z:R+.0001-.00042*(.5+.5*math.cos((z-h/2)*2*math.pi/.0068))*ss(.030,.022,abs(z-h/2))-D(a%(2*math.pi),z)
    def lab(u,v):
        a=a0+2*math.pi*1.025*u; z=z0+(z1-z0)*v; r=w(a,z)+.00035*ss(.94,.98,u); p=ss(.955,1.03,u+.055*(v-.62)*ss(.5,1,v)); lift=.0135*p**1.5*ss(.42,1,v); r+=lift+.00045*fb((a*3,z*60,0),1,5)*ss(.3,1,p); return Vector((r*math.cos(a),r*math.sin(a),z-.10*lift))
    sheet('札',lab,300,56,lb,(0,0,1,1)); q=sheet('胴の見える所',lambda u,v:(lambda a,z:Vector(((w(a,z)-.0004)*math.cos(a),(w(a,z)-.0004)*math.sin(a),z)))(a0-.55+.85*u,z0+(z1-z0)*v),40,40,st); attr(q,'rust',lambda c,_:.7*ss(.0,.9,.7*fb(c,70,9)+.6*fb(c,320,2,6)))
    # 引き手：輪、押さえ、鋲、切り取りの溝
    extrude('引き手',curve([(-.0095,-.021),(.0095,-.021),(.0105,.010),(.0040,.0165),(-.0040,.0165),(-.0105,.010)],.006,6),.0013,st,.0004,holes=[curve([(-.0066,-.0182),(.0066,-.0182),(.0072,-.004),(-.0072,-.004)],.0048,6)[::-1]]); t=CUR.objects[-1]; turn(t,(math.radians(86),0,0),(0,-.0075,h-.0018)); lathe('鋲',rnds([(0,h-.0002),(.0030,h-.0002),(.0036,h-.0012),(.0038,h-.0042)],.0008),st,32).location=(0,-.0005+.0040,0)
    join([o for o in CUR.objects],(0,0,math.radians(-14)))

def rr(t,W,D,r):
    """角の丸い四角の周り。手前の左端から右へ。点と外向きの向きを返す"""
    a,b=W-2*r,D-2*r; q=math.pi*r/2; L=2*a+2*b+4*q; s=(t%1)*L
    for k,(n,cx,cy) in enumerate(((a,1,-1),(b,1,1),(a,-1,1),(b,-1,-1))):
        d=[(1,0),(0,1),(-1,0),(0,-1)][k]; o=[(0,-1),(1,0),(0,1),(-1,0)][k]
        if s<=n: c=Vector((o[0]*W/2,o[1]*D/2,0)); return c+Vector((*d,0))*(s-n/2),Vector((*o,0))
        s-=n
        if s<=q: g=s/r; n_=Vector((o[0]*math.cos(g)+d[0]*math.sin(g),o[1]*math.cos(g)+d[1]*math.sin(g),0)); return Vector((cx*a/2,cy*b/2,0))+n_*r,n_
        s-=q
    return rr(0,W,D,r)
def meat_can():
    W,D,h,r=.094,.058,.074,.017; pr=mat('肉の缶の印刷',(1,1,1),.34,.55,tex='meat_label.png',bump=.10,bs=300,dirt=.45,coat=.35,worn=.40); st=rust(mat('ブリキ',(.60,.59,.55),.30,1,.12,60,.10,500,wear=(.78,.77,.73),dirt=.6)); K=lambda v:1-.105*v; sh=-(W-2*r)/2/(2*(W-2*r)+2*(D-2*r)+2*math.pi*r)*0
    HT=[(.16,.35,.0042,.020),(.90,.62,.0030,.013),(.46,.20,.0026,.016)]
    def wall(u,v):
        c,n=rr(u,W,D,r); k=K(v); dd=sum(d*math.exp(-((min(abs(u-a),1-abs(u-a))*.27)**2+((v-b)*h)**2)/w**2) for a,b,d,w in HT); g=.0007*(math.exp(-((v-.80)/.012)**2)+math.exp(-((v-.895)/.012)**2)); bl=.0011*math.sin(math.pi*v)*(1-.0)*math.sin(2*math.pi*u*2)**2*0+.0009*math.sin(math.pi*v)
        return Vector((c.x*k,c.y*k,.002+(h-.004)*v))+n*(bl-dd-g+.00018*fb((c.x,c.y,v*h),40,2))
    sheet('胴',wall,320,64,pr)
    for z,k,s in((.0016,1,1),(h-.0016,K(1),-1)):
        o=sheet('巻き締め',lambda u,v:(lambda c,n,g:Vector((c.x*k,c.y*k,z))+n*(.0006+.0013*math.cos(g))+Vector((0,0,.0019*math.sin(g))))(*rr(u,W,D,r),v*2*math.pi),200,12,st); attr(o,'rust',lambda c,_:.75*ss(.0,.95,.7*fb(c,70,z*99)+.6*fb(c,320,4,6)+.12))
        def lid(u,v): c,n=rr(u,W,D,r); q=v; e=z-s*(.0030-.0011*ss(.80,.84,q)*ss(.93,.89,q)-.0009*ss(.50,.54,q)*ss(.66,.62,q)); return Vector((c.x*k*q,c.y*k*q,e if q<.985 else z))
        o=sheet('ふた',lid,160,44,st); attr(o,'rust',lambda c,_:.62*ss(.10,1.0,.8*fb(c,50,z*31+4)+.6*fb(c,300,2,6)))
        if s<0: o.data.flip_normals()
    # 巻き取り鍵：ふたに点付けした針金の持ち手と、差し込みの割れ目。胴の帯の端の舌
    y=h+.0006; tube('鍵',[(-.030,.0,y),(-.012,.0,y),(-.004,.0006,y+.0004)]+[(.010+.013*math.cos(t),.0105*math.sin(t),y+.0006) for t in[math.pi+2*math.pi*i/30*.97 for i in range(31)]]+[(-.003,-.0016,y+.0014),(-.010,-.0018,y+.0012)],.00125,st,res=4); box('鍵の先',.012,.0030,.0011,st,(-.030,0,y),.0004); box('鍵の付け根',.006,.005,.0012,st,(.021,0,h-.0014),.0005)
    join([o for o in CUR.objects],(0,0,math.radians(-17)))
def meat_slice(i):
    m=flecks(mat(f'肉{i}',(.55,.20,.15),.42,0,.22,60,.5,300,dirt=.3,sss=.25,coat=.35),(.78,.60,.50),240,.10,.34,.75); n=140; o=loft('薄切り',[[(lambda c,q:Vector((c.x*k,c.y*k,z))+q*.0006*fb(c,60,i))(*rr(j/n,.082,.050,.014)) for j in range(n)] for z,k in((0,.985),(.0008,1),(.0060,1),(.0068,.985))],m,50); return o

# ---- 桃（札の絵）
def peach_half(i):
    m=mat(f'桃{i}',(.86,.42,.075),.24,0,.12,30,.12,240,dirt=.15,sss=.35,coat=.9); layer(m,'pit',(.62,.10,.035)); R=.032
    def f(u,v):
        a=2*math.pi*u
        if v<.36: q=v/.36; r=.0125*math.sin(q*math.pi/2); z=-.0100*math.cos(q*math.pi/2)
        elif v<.58: q=(v-.36)/.22; r=.0125+(R-.0125)*q; z=.0004*math.sin(q*9)-.0016*ss(.86,1,q)
        else: q=(v-.58)/.42; r=R*math.cos(q*math.pi/2); z=-.0016-.0245*math.sin(q*math.pi/2)
        k=1+.05*math.cos(a)+.012*noise.noise(Vector((math.cos(a),math.sin(a),i))); z+=.0016*fb((r*math.cos(a),r*math.sin(a),i),90)*(v<.40); return Vector((r*k*math.cos(a),r*math.sin(a),z))
    o=sheet('桃',f,120,110,m); attr(o,'pit',lambda c,_:ss(.021,.011,math.hypot(c.x,c.y)+.004*fb((math.atan2(c.y,c.x)*4,0,i),1.5))*(c.z>-.012)*.9); return o

# ---- オート麦：口の開いた紙箱、内袋、こぼれた粒
def flake(i):
    m=bpy.data.materials.get('押し麦') or mat('押し麦',(.67,.50,.29),.78,0,.24,160,.5,700,dirt=.35,sss=.12)
    o=ball('粒',.0046,m,(1,.76,.17),0,1,i,1 if LITE else 3)
    return move(o,lambda c,_:Vector((c.x*(1+.12*noise.noise(Vector((c.x*300,c.y*300,i*3)))),c.y,c.z+.0011*noise.noise(Vector((c.x*190,c.y*190,i*7)))-.0005*math.exp(-(c.y/.0007)**2)*(c.z>0))))
def oats():
    W,D,H=.112,.068,.176; pr=mat('麦の箱',(1,1,1),.58,0,tex='oats_box.png',bump=.25,bs=200,dirt=.40,coat=.10,worn=.50); kr=mat('箱の裏',(.40,.33,.235),.92,0,.12,60,.4,600,dirt=.45); bg=mat('内袋',(.66,.61,.50),.32,0,.06,40,.15,160,dirt=.25,trans=.0,coat=.3,sss=.05); r=.0016
    def wall(u,v,dn=0):
        c,n=rr(u,W,D,r); s=c.x/(W/2) if abs(n.y)>.7 else c.y/(D/2); b=(.0034 if abs(n.y)>.7 else .0019)*max(0,1-s*s)*math.sin(math.pi*min(1,v*1.02))**.8; z=H*v; cr=0
        for X,Y,Z,d,w in((-W/2,-D/2,.010,.0052,.013),(W/2,-D/2,H*.62,.0040,.012),(W/2,D/2,.02,.004,.012)): cr+=d*math.exp(-((c.x-X)**2+(c.y-Y)**2+(z-Z)**2)/w**2)
        q=c+n*(b-cr-dn+.0005*fb((c.x,c.y,z),22,1)); q.z=z; return q
    o=sheet('箱',wall,280,70,pr); sheet('箱の内側',lambda u,v:wall(1-u,.80+.20*v,.0006),140,14,kr)
    sheet('底',lambda u,v:Vector((W/2*(1-2*u)*.985,D*(v-.5)*.985,.0006)),2,2,kr)
    def flap(n,w,L,at,ang,ax,up,bend=.0,tuck=0):
        """縁で折れた、ふたの板。表は箱の印刷、裏は紙の地"""
        def g(u,v,e):
            y=L*v; a=ang+bend*v*v; p=Vector(((u-.5)*w*(1-.10*v*(tuck==0)),y*math.cos(a),y*math.sin(a)+.0010*fb((u*3,v*3,w*50),1)))
            if tuck and v>.80: q=(v-.80)*L; b=a-tuck; y=.80*L; p=Vector(((u-.5)*w*(1-.05*(v-.8)*5),y*math.cos(a)+q*math.cos(b),y*math.sin(a)+q*math.sin(b)))
            return Matrix.Rotation(up,3,'Z')@(p+Vector((0,-math.sin(a),math.cos(a)))*e)+Vector(at)
        a,b=sheet(n+'表',lambda u,v:g(u,v,.0003),24,30,pr,(.02,.965,.28,.999)),sheet(n+'裏',lambda u,v:g(1-u,v,-.0003),24,30,kr); return a,b
    # 後ろの縁で折れたふた（差し込み付き）は半分開き、左右の小さい板は立ったまま、手前の板は外へ折れている
    flap('大ぶた',W*.985,D*1.24,(0,D/2-.0006,H-.0003),math.radians(118),'x',math.pi,.22,1.15); flap('左板',D*.93,.030,(-W/2+.001,0,H-.0005),math.radians(66),'x',math.pi/2,.30); flap('右板',D*.93,.030,(W/2-.001,0,H-.0005),math.radians(44),'x',-math.pi/2,.45)
    # 内袋：口を巻いてしわの寄った蝋引き紙
    def bag(u,v): c,n=rr(u,W*.955,D*.93,.012); a=2*math.pi*u; k=1-.26*v**1.6; fd=abs(math.sin(a*9+1.4*noise.noise(Vector((math.cos(a)*2,math.sin(a)*2,v*1.2))))); w=.0040*(fd**.7-.6)*ss(.05,.8,v)+.0014*noise.noise(Vector((math.cos(a)*5,math.sin(a)*5,v*5)))+.0005*abs(noise.noise(Vector((math.cos(a)*14,math.sin(a)*14,v*11)))); p=Vector((c.x*k*(1-.10*v),c.y*k,H*.84+.047*v+(.0045*noise.noise(Vector((math.cos(a)*1.6,math.sin(a)*1.6,8)))+.0018*math.sin(a*9))*v)); return p+n*w
    sheet('内袋',bag,220,36,bg); q=sheet('袋の内側',lambda u,v:bag(1-u,v)-rr(1-u,W*.955,D*.93,.012)[1]*.0005,220,36,bg)
    gm=bpy.data.materials.get('押し麦') or mat('押し麦',(.67,.50,.29),.78,0,.24,160,.5,700,dirt=.35,sss=.12)
    sheet('中の麦',lambda u,v:(lambda c:Vector((c.x*v,c.y*v,H*.885+.006*(1-v*v)+.0016*fb((c.x*v,c.y*v,0),220,2))))(rr(u,W*.86,D*.80,.012)[0]),90,24,gm).data.flip_normals()
    for i in range(16 if LITE else 34): a=rnd.random()*6.28; q=math.sqrt(rnd.random()); f=flake(i); f.location=(W*.36*q*math.cos(a),D*.33*q*math.sin(a),H*.885+.0075*(1-q*q)+.0012); f.rotation_euler=(rnd.uniform(-.5,.5),rnd.uniform(-.5,.5),a*3)
    for i in range(18 if LITE else 46):
        a=rnd.gauss(-1.15,.42); q=.012+abs(rnd.gauss(0,.021)); k=max(0,1-q/.030); f=flake(100+i); f.location=(.030+q*math.cos(a)*1.5,-D/2-.012+q*math.sin(a)*.9,.0011+.0055*k*rnd.random()); f.rotation_euler=(rnd.uniform(-.55,.55)*(.3+k),rnd.uniform(-.55,.55)*(.3+k),a*5)
    join([o for o in CUR.objects],(0,0,math.radians(-27)))

# ---- はちみつ：布をかぶせて麻ひもで結んだ瓶
def honey():
    R=.0335; h=.088; gl=mat('びんのガラス',(.80,.86,.80),.05,0,.03,12,.03,60,dirt=0,trans=.75,alpha=.16,coat=1); hn=mat('蜜の色',(.50,.150,.006),.08,0,.12,16,.04,60,dirt=0,sss=.10,trans=.25,coat=1); layer(hn,'deep',(.15,.034,.003)); layer(hn,'white',(.86,.60,.24)); lb=mat('蜜の札',(1,1,1),.62,0,tex='honey_label.png',bump=.35,bs=260,dirt=.30); ln=mat('麻布',(1,1,1),.92,0,tex='linen_check.png',bump=.4,bs=700,dirt=.45,weave=0,sss=.05); st=mat('麻ひも',(.36,.27,.15),.95,0,.25,120,.8,900,dirt=.6)
    O=[(0,.0035),(R*.62,.0030),(R*.72,0),(R*.90,.0004),(R,.0055),(R,.064),(R*.97,.0705),(R*.86,.0765),(R*.835,.080),(R*.835,h-.003)]
    I=[(0,.0065),(R*.72,.0060),(R*.92,.0085),(R*.972,.0125),(R*.972,.064),(R*.93,.0690),(R*.82,.0725),(0,.0718)]
    if not LITE: lathe('びん',rnds(O,.004,6),gl,160)
    o=lathe('蜜',rnds([(r*(1/.972 if LITE and r else 1),z) for r,z in I],.0025),hn,128); attr(o,'deep',lambda c,_:ss(.030,.004,c.z)*.75+.2*fb(c,30)); attr(o,'white',lambda c,_:ss(.0650,.0715,c.z)*.55*(1 if math.hypot(c.x,c.y)<R else .7)*(.7+.5*fb(c,120,3)))
    if LITE: lathe('びんの肩',rnds([(R*.90,.0685),(R*.97,.0705),(R*.86,.0765),(R*.835,.080),(R*.835,h-.003)],.003),mat('肩のガラス',(.60,.47,.26),.08,0,.05,30,.02,60,dirt=.2,coat=1),64)
    # 札：胴の約6割を回る紙。角が少し浮く
    def lab(u,v): a=math.radians(-90)+(u-.5)*2.76; z=.0150+.0312*v; e=ss(.90,1,u)*ss(.62,1,v); r=R+.00035+.0026*e*e+.00010*fb((a*4,z*150,0),1); return Vector((r*math.cos(a),r*math.sin(a),z-.0008*e))
    sheet('札',lab,150,32,lb); sheet('札の裏',lambda u,v:lab(1-u,v)*.9995 if u>.10 else (lambda p:Vector((p.x*.996,p.y*.996,p.z)))(lab(1-u,v)),150,32,mat('札の裏',(.62,.56,.44),.9,0,dirt=.3))
    # 金属のふたの丸みに沿って垂れるひだ。縁は波打つ
    Rl=R*.955; T=h+.0065
    def cl(u,v):
        a=2*math.pi*u; s=.0555*v*(1+.035*math.cos(4*a+.6)); q=Vector((math.cos(a),math.sin(a),0)); top=Rl-.004
        if s<top: return q*s+Vector((0,0,T+.0010*(1-(s/top)**2)+.0004*fb((q.x*s,q.y*s,0),70)))
        d=s-top; b=min(d/.0062,1); r=top+.0040*math.sin(b*math.pi/2); z=T-.0040*(1-math.cos(b*math.pi/2)); e=max(0,d-.0062)
        w=math.sin(13*a+1.6*noise.noise(Vector((q.x*2,q.y*2,1))))+.45*math.sin(29*a+2*noise.noise(Vector((q.x*3,q.y*3,4)))); neck=math.exp(-((e-.0100)/.0042)**2)
        r+=-.0024*neck+ss(.012,.030,e)*.0085+w*(.0030*ss(.0,.028,e)+.0007)*(1-.55*neck); z-=e*.93; return q*r+Vector((0,0,z+.0012*fb((q.x*2,q.y*2,2),2)*ss(.01,.03,e)))
    o=sheet('布のふた',cl,360,70,ln); n=o.data.uv_layers[0]
    for lp in o.data.loops: j,i=divmod(lp.vertex_index,361); a=2*math.pi*i/360; k=.0555*j/70; n.data[lp.index].uv=(.5+k*math.cos(a)*7.0,.5+k*math.sin(a)*7.0)
    q=o.modifiers.new('厚み','SOLIDIFY'); q.thickness=.0007; zt=T-.0040-.0100*.93
    for k in(-1,0,1): tube('結びひも',[((Rl-.0012)*math.cos(t)*1.012,(Rl-.0012)*math.sin(t)*1.012,zt+k*.0017+.0004*math.sin(t*3+k)) for t in[2*math.pi*i/90 for i in range(90)]],.00100,st,True)
    y=-(Rl+.0008); tube('蝶結び左',[(-.0015,y,zt)]+[(-.011+.0105*math.cos(t),y-.0030-.0035*math.sin(t/2),zt-.0035+.0052*math.sin(t)-.0010*t) for t in[.3+5.2*i/24 for i in range(25)]]+[(-.0005,y-.001,zt)],.00095,st); tube('蝶結び右',[(.0015,y,zt)]+[(.011-.0100*math.cos(t),y-.0030-.0035*math.sin(t/2),zt-.0030+.0050*math.sin(t)-.0010*t) for t in[.3+5.2*i/24 for i in range(25)]]+[(.0005,y-.001,zt)],.00095,st); ball('結び目',.0021,st,(1.2,.9,1),.0003,400,1,3).location=(0,y-.0012,zt)
    for s,l in((-1,.015),(1,.019)): tube('ひもの端',[(s*(.001+.0075*t+.0010*math.sin(t*7)),y-.0020-.0024*math.sin(t*2.6),zt-l*t) for t in[i/14 for i in range(15)]],.0009,st)
    join([o for o in CUR.objects],(0,0,math.radians(9)))

# ---- 干しソーセージ：網にかけた太い一本と、切った二枚
def cured_sausage():
    sk=mat('腸の皮',(.235,.075,.042),.62,0,.34,40,.9,420,wear=(.40,.18,.10),dirt=.6,sss=.06,coat=.10); layer(sk,'mold',(.62,.55,.46)); shine(sk,'mold',.95); cut=mat('切り口',(.34,.050,.034),.30,0,.22,120,.35,400,dirt=.3,sss=.18,coat=.45); flecks(cut,(.82,.68,.55),300,.12,.36,.92); flecks(cut,(.05,.03,.02),130,.0,.075,.9); st=mat('綿ひも',(.62,.55,.42),.95,0,.2,140,.8,900,dirt=.65); L=.232; R=.0225; ties=[.17,.35,.53,.71,.88]
    bend=lambda x:Vector((x,-.018*(1-(2*x/L)**2)*-1,0))
    def rad(t,a): b=min(abs(t-k) for k in ties); r=R*(1-.35*ss(.13,0,t)**2*1.0)*(1-.075*math.exp(-(b/.013)**2)); r*=1+.018*math.sin(9*a+2.2*fb((math.cos(a),math.sin(a),t*3),1.4))*(.4+.6*math.exp(-(b/.05)**2)); return r+.0011*fb((t*L,math.cos(a)*R,math.sin(a)*R),70,3)+.0005*fb((t*L*.4,math.cos(a)*R*3,math.sin(a)*R*3),130,5)
    def tip(t): return math.sqrt(max(0,1-(1-min(1,t/.075))**2)) if t<.075 else 1
    def skin(u,v): t=.004+.996*u; a=2*math.pi*v; r=rad(t,a)*tip(t)+.0012; c=bend((t-.5)*L); return c+Vector((0,r*math.cos(a),r*math.sin(a)+R))
    o=sheet('皮',skin,240,84,sk); o.data.flip_normals(); attr(o,'mold',lambda c,_:.60*ss(-.25,.85,.75*fb(c,42,2)+.75*fb(c,210,6,6))*(.35+.65*ss(.008,.040,c.z)))
    def disc(cx,x0,m,n=1):
        e=sheet('切り口',lambda u,v:(lambda a,r:bend(x0)+Vector((n*(.0012*(1-v)+.0004*fb((math.cos(a)*v,math.sin(a)*v,x0*9),6)),r*math.cos(a),r*math.sin(a)+R)))(2*math.pi*u,(rad(1,2*math.pi*u)+.0012)*v),84,26,m); e.data.flip_normals() if n>0 else None; return e
    disc(0,L/2,cut)
    # 端の結び：しぼった皮の房と、つり下げる輪
    e=bend(-L/2)+Vector((-.002,0,R)); q=sheet('しぼり',lambda u,v:(lambda a:e+Vector((.004-.024*v,(.0046-.0010*math.sin(v*math.pi)+.0040*v**2*(1+.5*math.sin(5*a)))*math.cos(a),(.0046-.0010*math.sin(v*math.pi)+.0034*v**2*(1+.5*math.sin(4*a+1)))*math.sin(a)-.004*v)))(2*math.pi*u),48,20,sk); q.data.flip_normals(); attr(q,'mold',lambda c,_:.3)
    for k in range(4): tube('結び',[(e.x-.005-.0012*k,.0050*math.cos(t),R+.0050*math.sin(t)-.001) for t in[2*math.pi*i/20 for i in range(20)]],.0010,st,True)
    tube('つり輪',[(e.x-.007-.030*math.sin(t)**1.0,.013*math.sin(2*t)*.9+.002,max(.0012,R-.004-.0195*ss(0,.7,math.sin(t)))) for t in[math.pi*i/36 for i in range(37)]],.0010,st)
    P=lambda t,a,k=0:bend((t-.5)*L)+Vector((0,(rad(t,a)+.0012+k)*math.cos(a),(rad(t,a)+.0012+k)*math.sin(a)+R))
    for t in ties: tube('横ひも',[P(t+.004*math.sin(2*a+t*9),a,.0002) for a in[2*math.pi*i/56 for i in range(56)]],.00095,st,True)
    for a0 in(1.15,3.3,5.2): tube('縦ひも',[P(t,a0+.10*math.sin(t*16+a0),.0004) for t in[.02+.965*i/80 for i in range(81)]],.00085,st)
    for i,(x,y,rz,tl) in enumerate([(.086,-.040,.4,0),(.124,-.022,1.4,.155)]):
        n0=set(CUR.objects); T=.0052; f=lambda a:rad(.97,a)*1.0+.0008
        for z,s in((T,1),(0,-1)): d=sheet('輪切り',lambda u,v:(lambda a:Vector((f(a)*v*math.cos(a),f(a)*v*math.sin(a),z+s*.0005*fb((math.cos(a)*v,math.sin(a)*v,i),5))))(2*math.pi*u),72,18,cut); (d.data.flip_normals() if s>0 else None)
        d=sheet('輪切りの皮',lambda u,v:Vector((f(2*math.pi*u)*math.cos(2*math.pi*u),f(2*math.pi*u)*math.sin(2*math.pi*u),T*v))*1.0,72,3,sk); attr(d,'mold',lambda c,_:.5*ss(0,.5,fb(c,60))); group(n0,(x,y,.0006+(.0040 if tl else 0)),(0,tl,rz))
    join([o for o in CUR.objects],(0,0,math.radians(20)))

# ---- 袋。まわりを熱で閉じた2枚の面を、布の計算でふくらませて本物のしわを出す
def pouch(name,W,H,seal,step,m,press,start=.965,frames=34,stiff=3,plump=.006,sd=1,load=()):
    nx,ny=round(W/step),round(H/step); N=(nx+1)*(ny+1); X=lambda i:(i/nx-.5)*W; Y=lambda j:(j/ny-.5)*H; edge=lambda i,j:min(X(i)+W/2,W/2-X(i),Y(j)+H/2,H/2-Y(j))<seal*1.02; id_=lambda i,j:j*(nx+1)+i; V=[(X(i),Y(j),0) for j in range(ny+1) for i in range(nx+1)]; bk={}
    for j in range(ny+1):
        for i in range(nx+1):
            if not edge(i,j): bk[id_(i,j)]=len(V); V.append((X(i),Y(j),-.0015))
    b=lambda k:bk.get(k,k); F=[]; 
    for j in range(ny):
        for i in range(nx):
            q=(id_(i,j),id_(i+1,j),id_(i+1,j+1),id_(i,j+1)); F.append(q); r=tuple(b(k) for k in q[::-1])
            if set(r)!=set(q): F.append(r)
    me=bpy.data.meshes.new(name); me.from_pydata(V,[],F); o=link(bpy.data.objects.new(name,me)); o.shape_key_add(name='型紙'); k=o.shape_key_add(name='縮み'); k.value=1
    for i,c in enumerate(V): up=1 if i<N else -1; e=max(0,min(1,(min(W/2-abs(c[0]),H/2-abs(c[1]))-seal)/.02)); k.data[i].co=(c[0]*start,c[1]*start,.016+up*.0040*e+.0022*fb((c[0],c[1],0),13,sd)+.0007*fb((c[0],c[1],up),45,sd))
    md=o.modifiers.new('布','CLOTH'); s=md.settings; s.quality=8; s.mass=.25; s.tension_stiffness=s.compression_stiffness=40; s.shear_stiffness=20; s.bending_stiffness=stiff; s.air_damping=4; s.rest_shape_key=o.data.shape_keys.key_blocks['型紙']; s.use_pressure=True; s.uniform_pressure_force=press
    md.collision_settings.use_self_collision=False; md.collision_settings.distance_min=.0015; md.point_cache.frame_end=frames; bpy.ops.mesh.primitive_plane_add(size=4); fl=bpy.context.object
    for c in list(fl.users_collection): c.objects.unlink(fl)
    CUR.objects.link(fl); fl.modifiers.new('c','COLLISION'); fl.collision.cloth_friction=15; S.frame_end=frames
    for f in range(1,frames+1): S.frame_set(f)
    q=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); C=[v.co.copy() for v in q.vertices]; bpy.data.objects.remove(o); bpy.data.objects.remove(fl); S.frame_set(1)
    zl=min(c.z for c in C); T=.0005; up=[C[i]-Vector((0,0,zl-T)) for i in range(N)]; dn=[(C[bk[i]] if i in bk else C[i]-Vector((0,0,T)))-Vector((0,0,zl-T)) for i in range(N)]
    for i in range(N):      # 中身の角ばり：上の面だけ、箱の形をやわらかく浮き出させる
        x,y=V[i][:2]
        for cx,cy,w,h_,d,rz in load: c,s_=math.cos(rz),math.sin(rz); a,b_=(x-cx)*c+(y-cy)*s_,-(x-cx)*s_+(y-cy)*c; up[i].z+=d*ss(w/2+.008,w/2-.002,abs(a))*ss(h_/2+.008,h_/2-.002,abs(b_))*(i in bk)
    for i in range(N):
        if i not in bk: continue
        x,y=V[i][:2]; e=max(0,min(W/2-abs(x),H/2-abs(y))-seal); t=.0016*ss(0,.004,e)+plump*ss(0,.035,e)**.7; dn[i].z=max(T*.2,min(dn[i].z,up[i].z-.0009)); up[i].z=max(up[i].z,dn[i].z+.0009)+t
    me=bpy.data.meshes.new(name); FF=[(id_(i,j),id_(i+1,j),id_(i+1,j+1),id_(i,j+1)) for j in range(ny) for i in range(nx)]; G=FF+[tuple(a+N for a in f[::-1]) for f in FF]; rim=[id_(i,0) for i in range(nx)]+[id_(nx,j) for j in range(ny)]+[id_(i,ny) for i in range(nx,0,-1)]+[id_(0,j) for j in range(ny,0,-1)]; G+=[(b_,a,a+N,b_+N) for a,b_ in zip(rim,rim[1:]+rim[:1])]
    me.from_pydata([tuple(p) for p in up+dn],[],G); me.materials.append(m); u=me.uv_layers.new(name='元')
    for p in me.polygons:
        back=p.index>=len(FF)
        for l in p.loop_indices: v=me.loops[l].vertex_index; x,y=V[v%N][:2]; s_,t=x/W+.5,y/H+.5; u.data[l].uv=(.5+.5*(1-s_) if back else .5*s_,t)
        p.use_smooth=True
    o=link(bpy.data.objects.new(name,me)); d=o.modifiers.new('なめらか','SUBSURF'); d.levels=d.render_levels=1; print('POUCH',name,[round(v,3) for v in o.dimensions]); return o
def ration_pack():
    m=mat('携行食の袋',(1,1,1),.46,.0,tex='ration_print.png',height='ration_h.png',hs=.35,bump=.18,bs=300,dirt=.45,coat=.22,worn=.35); o=pouch('袋',.150,.215,.010,.0034,m,2.2,.955,36,1.6,.0095,sd=4,load=((-.018,.030,.072,.095,.0060,.05),(.030,-.052,.062,.060,.0085,-.12),(-.036,-.058,.040,.052,.0050,.2)))
    join([o],(0,0,math.radians(12)))
def rehydration_salts():
    m=mat('補水の小袋',(1,1,1),.36,.12,tex='salts_sachet.png',height='salts_h.png',hs=.30,bump=.12,bs=300,dirt=.30,coat=.35,worn=.25); L=[]
    for i,(x,y,rz,z,ry) in enumerate([(-.040,.006,.30,0,0),(.004,-.004,.02,.0066,.050),(.046,-.012,-.27,.0132,.065)]):
        n0=set(CUR.objects); pouch(f'小袋{i}',.078,.108,.0075,.0030,m,.9,.972,26,2.2,.0022,sd=9+i*5,load=((.004*i-.004,-.016,.046,.050,.0026,.1*i),)); L.append(group(n0,(x,y,z),(0,ry,rz)))
    join(L,(0,0,math.radians(-4)))

# ---- にんじん
def carrot():
    n0=set(CUR.objects); sk=mat('人参の皮',(.72,.225,.030),.52,0,.20,46,.55,420,wear=(.80,.38,.10),dirt=.5,sss=.14,coat=.12); layer(sk,'soil',(.095,.062,.036)); shine(sk,'soil',.95); layer(sk,'top',(.17,.20,.045)); gr=mat('茎',(.17,.27,.055),.50,0,.30,80,.3,300,dirt=.35,sss=.12); lf=mat('葉',(.075,.17,.030),.58,0,.40,90,.3,300,dirt=.25,sss=.12); hr=mat('ひげ根',(.50,.24,.085),.8,0,.3,90,.3,300,dirt=.3)
    def one(L,R,sd,loc,rz,roll,nst):
        n1=set(CUR.objects); rg=random.Random(sd); G=[(rg.uniform(.05,.93),rg.uniform(0,6.28),rg.uniform(.5,1.5),rg.uniform(.0004,.0011)) for _ in range(46)]
        ax=lambda t:Vector((L*t,.012*math.sin(t*2.4+sd)*t+.0035*noise.noise(Vector((t*4,sd,0))),.006*t*t*math.cos(sd)))
        def rad(t,a):
            r=R*min(1,(t/.035+.05)**.5)*(1-.80*ss(.02,1,t)**.92)*max(.03,1-ss(.90,1.0,t))**.5
            for g,ga,gw,gd in G: r-=gd*(R/.018)*math.exp(-((t-g-.002*math.sin(a*2+ga))/.0050)**2)*ss(gw+.5,gw*.4,abs((a-ga+math.pi)%6.2832-math.pi))*(1-.6*t)
            return max(.0004,r*(1+.045*noise.noise(Vector((math.cos(a)*1.2,math.sin(a)*1.2,t*5+sd))))+.0003*fb((t*L,a*.004,0),220,sd))
        o=sheet('根',lambda u,v:ax(u)+Vector((0,rad(u,2*math.pi*v)*math.cos(2*math.pi*v),rad(u,2*math.pi*v)*math.sin(2*math.pi*v))),240,60,sk); o.data.flip_normals()
        attr(o,'soil',lambda c,_:.62*ss(.02,.95,.8*fb(c,60,sd)+.75*fb(c,260,sd,6)+.42*ss(.045,0,c.x)+.10)); attr(o,'top',lambda c,_:.9*ss(.010,.001,c.x)*(math.hypot(c.y,c.z)<R*1.1))
        for k in range(5 if LITE else 15):
            t=rg.uniform(.12,.95); a=rg.uniform(0,6.28); p=ax(t); r=rad(t,a); d=Vector((rg.uniform(.1,.7),math.cos(a),math.sin(a))).normalized(); l=rg.uniform(.006,.016); tube('ひげ',[tuple(p+Vector((0,r*math.cos(a),r*math.sin(a)))*.96+d*l*s+Vector((.3*l*s*s,0,-.25*l*s*s))) for s in(0,.35,.7,1)],.00035 if not LITE else .0005,hr,res=1)
        tube('先の根',[tuple(ax(.985)+Vector((.030*s,.004*math.sin(s*5),-.002*s))) for s in[i/8 for i in range(9)]],.00065,hr,res=1)
        for k in range(nst):
            a=2.4*k; q=.0046*math.sqrt(k/nst)*R/.018; l=rg.uniform(.050,.105); dy,dz=rg.uniform(-.38,.38),rg.uniform(-.05,.42); C=lambda s:Vector((-l*s,q*math.cos(a)+dy*l*s+.10*l*s*s*math.sin(a),q*math.sin(a)+dz*l*s-.45*l*s*s)); w=.0019*rg.uniform(.75,1.1)
            sheet('茎',lambda u,v:C(u)+Vector((0,w*(1.5-.8*u)*math.cos(6.2832*v),w*(1.2-.6*u)*math.sin(6.2832*v))),12,8,gr)
            if l<.066: continue
            for j in range(6 if LITE else 11):      # 羽の形に2度枝分かれした葉。小葉は先ほど短い
                s=.45+.55*j/(5 if LITE else 10); b=C(min(s,1)); sd_=1 if j%2 else -1; ln=(.030*(1.30-s)+.004)*rg.uniform(.85,1.2); dr=Vector((-.62,sd_*.70,rg.uniform(-.25,.35))).normalized(); up=Vector((.15,.1*sd_,1)).normalized(); sdv=dr.cross(up).normalized()
                tube('葉の軸',[tuple(b+dr*ln*g_-Vector((0,0,.12*ln*g_*g_))) for g_ in(0,.5,1)],.00055 if not LITE else .0008,gr,res=1)
                for m_ in range(3 if LITE else 7):
                    h=.18+.82*m_/(2 if LITE else 6); p=b+dr*ln*h-Vector((0,0,.12*ln*h*h))
                    for w_ in((-1,1) if h<.99 else (0,)):
                        d2=(dr+sdv*w_*.95).normalized(); l2=(.0105*(1.15-h)+.0032)*(1.7 if LITE else 1.15); n2=d2.cross(up).normalized(); tw=rg.uniform(-.4,.4)
                        sheet('小葉',lambda u,v:p+d2*l2*v+n2*(u-.5)*l2*.62*math.sin(math.pi*min(1,v*.86+.10))*(1+.45*math.sin(v*17+m_))+up*(tw*(u-.5)*l2*.4-.25*l2*v*v),2 if LITE else 4,2 if LITE else 7,lf)
        e=group(n1,loc,(roll,0,rz)); return e
    A=one(.178,.0185,3,(-.055,.012,.0182),-.10,.4,9); B=one(.140,.0150,11,(-.040,-.030,.0150),-.42,2.0,7); join([A,B],(0,0,math.radians(24)))

# ---- きのこ：傘・裏のひだ穴・ふくらんだ柄
def shroom(R,hs,rs,sd,cook=False,stem=True):
    n0=set(CUR.objects); tag='焼' if cook else '生'; g=bpy.data.materials.get
    cp=g('傘'+tag) or mat('傘'+tag,(.20,.088,.034) if not cook else (.155,.066,.026),.42 if not cook else .36,0,.26,30,.4,260,wear=(.42,.24,.11),dirt=.4,sss=.10,coat=.25 if not cook else .5); po=g('裏'+tag) or mat('裏'+tag,(.62,.52,.29) if not cook else (.36,.215,.085),.85,0,.14,60,.9,1500,dirt=.5,sss=.16); sm=g('柄'+tag) or mat('柄'+tag,(.62,.52,.38) if not cook else (.42,.27,.13),.72,0,.18,40,.7,420,wear=(.80,.72,.58),dirt=.5,sss=.18)
    if 'pale' not in [x.attribute_name for x in cp.node_tree.nodes if x.type=='ATTRIBUTE']:
        layer(cp,'pale',(.46,.29,.14) if not cook else (.34,.17,.06)); layer(sm,'soil',(.085,.048,.022)); shine(sm,'soil',.95); [layer(x,'char',(.030,.018,.011)) for x in(cp,po,sm)] if cook else None
    dome=.62 if not cook else .55; wr=.0010 if not cook else .0030; ch=lambda c,_:.88*ss(-.10,.85,.75*fb(c,50,sd)+.45*fb(c,240,sd,6)+.50*math.exp(-((c.x-.012*math.sin(sd))/.0050)**2)+.45*math.exp(-((c.x+.014)/.0042)**2)-.05)
    def top(u,v): a=6.2832*u; t=v*1.12; q=t*math.pi/2; r=R*math.sin(min(q,math.pi/2))-(R*.055*(1-math.cos((q-math.pi/2)*5)) if q>math.pi/2 else 0); z=R*dome*math.cos(q)-(R*.05 if q>math.pi/2 else 0)*0; k=1+.05*noise.noise(Vector((math.cos(a)*1.3,math.sin(a)*1.3,sd)))+(.05*math.sin(5*a+sd)*v**3 if cook else 0); p=Vector((r*k*math.cos(a),r*k*math.sin(a),z)); return p+Vector((0,0,1))*(wr*fb(p,60,sd)-R*.10*v**4*(.5+.5*noise.noise(Vector((math.cos(a)*1.5,math.sin(a)*1.5,sd+5)))))
    o=sheet('傘',top,130,56,cp); o.data.flip_normals(); attr(o,'pale',lambda c,_:.75*ss(R*.80,R*1.02,math.hypot(c.x,c.y)+.004*fb(c,60,sd))+.35*ss(.15,.5,fb(c,24,sd+3))); cook and attr(o,'char',ch); ze=[top(i/130,1) for i in range(131)]
    def under(u,v): e=ze[min(130,round(u*130))]; a=6.2832*u; r0=math.hypot(e.x,e.y); r=r0*(1-v)+rs*.72*v; z=e.z*(1-v)+(-R*.10)*v-R*.17*math.sin(math.pi*v**.7); return Vector((r*math.cos(math.atan2(e.y,e.x)),r*math.sin(math.atan2(e.y,e.x)),z+.0006*fb((r*math.cos(a),r*math.sin(a),0),220,sd)))
    o=sheet('裏',under,130,24,po); o.data.flip_normals(); cook and attr(o,'char',ch)
    if stem:
        def st(u,v): a=6.2832*u; z=-R*.12-hs*v; b=rs*(.80+.62*math.sin(math.pi*(v*.80+.02))**1.4*(.45+.9*v))*(max(0,1-((v-.86)/.14)**2)**.5 if v>.86 else 1); b*=1+.07*noise.noise(Vector((math.cos(a),math.sin(a),v*2+sd))); return Vector((b*math.cos(a)+.05*hs*math.sin(v*2+sd),b*math.sin(a),z+.0004*fb((math.cos(a)*2,math.sin(a)*2,v*9),4,sd)))
        o=sheet('柄',st,70,50,sm); o.data.flip_normals(); attr(o,'soil',lambda c,_:0 if cook else .90*ss(.0,1.0,1.1*ss(-R*.12-hs*.50,-R*.12-hs,c.z)-.25+.75*fb(c,60,sd,3)+.12)); cook and attr(o,'char',ch)
    return n0
def mushroom():
    L=[]; f=lambda n0,loc,rot:L.append(group(n0,loc,rot))
    f(shroom(.036,.050,.0125,2),(-.014,.012,.0560),(.10,-.16,.3)); f(shroom(.0245,.036,.0110,7),(.034,.020,.0400),(-.12,.34,1.2)); f(shroom(.030,.044,.0118,12),(.024,-.036,.0265),(math.radians(-116),.10,.62))
    ms=mat('こけ',(.085,.13,.025),.95,0,.45,160,1,900,dirt=.7,sss=.1); nd=mat('松の葉',(.21,.12,.045),.75,0,.3,90,.3,400,dirt=.3); so=mat('土',(.050,.034,.021),.98,0,.35,90,1,600,dirt=.6)
    for i,(x,y,r) in enumerate([(-.016,.010,.017),(.040,.026,.013)]): b=ball('土',r,so,(1.1,1,.36),.0042,90,i+3,5); b.location=(x,y,.002)
    rg=random.Random(5)
    for i in range(16 if LITE else 90): a=rg.uniform(0,6.28); r=.018*math.sqrt(rg.random()); c=Vector((-.018+r*math.cos(a),.006+r*math.sin(a)*.8,.0035)); d=Vector((math.cos(a)*.4,math.sin(a)*.4,1)).normalized(); ln=rg.uniform(.004,.010); tube('こけ',[tuple(c),tuple(c+d*ln*.6),tuple(c+d*ln+Vector((.001*math.cos(a),0,-.0005)))],.00055 if not LITE else .0012,ms,res=1)
    for i,(x,y,a,l) in enumerate([(-.040,-.018,.5,.034),(-.030,-.030,-.35,.040),(.058,-.004,1.9,.030),(.004,.040,2.7,.036)]): tube('針葉',[(x+(s-.5)*l*math.cos(a),y+(s-.5)*l*math.sin(a),.0012+.0022*math.sin(math.pi*s)) for s in[k/8 for k in range(9)]],.00050,nd,res=1)
    join([o for o in CUR.objects if o.parent is None],(0,0,math.radians(-8)))
def grilled_mushroom():
    wd=mat('串',(.40,.265,.135),.85,0,.25,70,.5,600,dirt=.5,wear=(.62,.47,.28)); layer(wd,'char',(.020,.015,.012)); L=[]
    for i,(x,R,tl,rl,ry) in enumerate([(-.064,.0245,.15,.05,.10),(-.022,.0270,-.25,.0,-.12),(.022,.0230,.35,.08,.05),(.060,.0215,-.10,-.05,.16)]): L.append(group(shroom(R,R*.95,R*.42,20+i*3,True),(x,0,.0220+.001*i),(rl+(.55 if i%2 else -.40),ry,tl)))
    X=lambda t:-.128+.252*t; q=sheet('串',lambda u,v:(lambda w:Vector((X(u),.0018*math.sin(u*7)+w*math.cos(6.2832*v),.0190+.0012*math.sin(u*5)+w*math.sin(6.2832*v))))(.0023*(ss(1.0,.90,u)*.93+.07)*(1+.10*noise.noise(Vector((u*22,1,0))))),90,14,wd); q.data.flip_normals(); attr(q,'char',lambda c,_:ss(.075,.118,c.x+.01*fb(c,90))*.95+.35*ss(.1,.5,fb(c,60))*(c.x>-.07)); join(L+[q],(0,0,math.radians(20)))

# ---- 骨付きのもも肉（わなの獲物）。生と焼きで同じ骨格、焼くと縮んで骨が出る
def haunch(cook):
    k=1 if not cook else .93; L=.150*k; base=(.30,.030,.024) if not cook else (.205,.082,.034); m=mat('肉',base,.34 if not cook else .40,0,.28,38,.55,330,dirt=.40,sss=.14,coat=.45 if not cook else .42); layer(m,'fat',(.80,.63,.47) if not cook else (.50,.245,.075)); layer(m,'film',(.58,.33,.32) if not cook else (.33,.155,.062)); layer(m,'dark',(.115,.010,.012) if not cook else (.032,.017,.010)); shine(m,'dark',.30 if not cook else .72)
    bn=mat('骨',(.72,.62,.49) if not cook else (.50,.37,.22),.50,0,.14,60,.4,400,wear=(.82,.75,.63),dirt=.55,sss=.12,coat=.15); layer(bn,'red',(.34,.050,.035) if not cook else (.070,.040,.022))
    ax=lambda t:Vector((-.085+L*t,.012*math.sin(t*2.6)-.006,.040-.013*t)); A=lambda t:.0400*k*(ss(-.10,.24,t)*.42+.58)*(1-.80*ss(.36,.98,t)); Bz=lambda t:.0385*k*(ss(-.12,.24,t)*.38+.62)*(1-.78*ss(.38,1,t)); C=[(.55,.55),(1.75,-.35),(2.9,.5),(4.1,-.45),(5.3,.35)]
    def pt(u,v,cap=None):
        t=u; a=6.2832*v; e=1
        if t<.055: e=math.sqrt(max(0,1-(1-t/.055)**2))*.12+.88
        if t>.955: e=max(.30,1-ss(.955,1,t)*.70)
        g=sum(math.exp(-(((a-c-s*(t-.4)*1.6-.12*math.sin(t*9+c)+math.pi)%6.2832-math.pi)/.085)**2)*(.55+.45*math.sin(t*5+c)) for c,s in C)
        q=1-.105*g*(1-.4*t)+.055*math.sin(2*a+.8)+.05*noise.noise(Vector((math.cos(a)*1.2,math.sin(a)*1.2,t*3.2))); p=ax(t)+Vector((0,A(t)*q*e*math.cos(a),Bz(t)*q*e*math.sin(a))); w=.0011 if not cook else .0026; f=fb((p.x*.35,p.y,p.z),75,2)*w+fb((p.x*.5,p.y,p.z),190,6)*w*.22; p+=Vector((0,math.cos(a),math.sin(a)))*f; p.z=max(p.z,.0012+.0025*ss(.012,-.01,p.z)); return p
    o=sheet('もも',pt,190,130,m); o.data.flip_normals(); Av=lambda c:math.atan2(c.z-.034,c.y)
    attr(o,'fat',lambda c,_:.90*ss(.05,.62,.8*fb((c.x*.55,c.y,c.z),26,4)+.35*fb((c.x*.5,c.y,c.z),150,1,6)+.55*ss(.010,.036,c.y)*ss(.03,-.05,c.x)-.06)); attr(o,'film',lambda c,_:.50*ss(-.05,.70,fb((c.x*.16,c.y*1.3,c.z*1.3),70,9,6)+.45*ss(-.01,.06,c.x))); attr(o,'dark',lambda c,_:(.70*ss(.12,.55,fb((c.x*.5,c.y,c.z),40,14)) if not cook else .92*ss(-.15,.95,.75*fb(c,36,14)+.55*fb(c,190,3,6)+.38*ss(.045,.078,c.z)+.30*ss(.02,.065,c.x)-.02)))
    # 切り口：筋肉の束の境と、骨の輪、髄
    R0=[pt(0,i/130) for i in range(131)]; c0=sum(R0[:-1],Vector())/130
    def face(u,v): e=R0[min(130,round(u*130))]; p=c0.lerp(e,v); a=6.2832*u; return p+Vector((-.0030*(1-v*v)*ss(1,.8,v)+.0011*fb((p.y,p.z,0),130,2)-.0012*abs(math.sin(a*2.5+v*3))*v*(1-v)*4*-1,0,0))
    o=sheet('切り口',face,130,44,m); o.data.flip_normals() if False else None; gap=lambda c:abs(noise.noise(Vector((c.y*48,c.z*48,3))))
    attr(o,'fat',lambda c,_:.92*ss(.085,.020,gap(c))+.5*ss(.0300,.0400,math.hypot(c.y-c0.y,c.z-c0.z))); attr(o,'film',lambda c,_:.30*ss(0,.5,fb(c,120,5))); attr(o,'dark',lambda c,_:.35*ss(.1,.5,fb(c,60,2)) if not cook else .55*ss(0,.5,fb(c,50,2)))
    b0=c0+Vector((-.0036,.004,.004)); r=.0085; bo=sheet('骨の輪',lambda u,v:(lambda a:b0+Vector((([.0004,-.0010,-.0014,-.0008,.0030][min(4,int(v*4+.01))]),[.0045,.0052,.0068,.0082,.0088][min(4,int(v*4+.01))]*math.cos(a)*(1+.08*math.cos(2*a)),[.0045,.0052,.0068,.0082,.0088][min(4,int(v*4+.01))]*math.sin(a))))(6.2832*u),40,4,bn); attr(bo,'red',lambda c,_:.25)
    mr=mat('髄',(.40,.10,.065) if not cook else (.16,.075,.035),.5,0,.3,120,.8,500,dirt=.3,sss=.2); sheet('髄',lambda u,v:b0+Vector((.0002-.0005*(1-v),.0050*v*math.cos(6.2832*u),.0050*v*math.sin(6.2832*u))),30,6,mr)
    # すねの骨：細くなって、先が二つのこぶになる
    e=ax(1); d=Vector((1,.10,-.16)).normalized(); s0=e-d*.020; le=.046 if not cook else .060; tip=e+d*le; tip.z=max(tip.z,.011); g=melt('すねの骨',[(s0,e+(tip-e)*.75,.0066,.0056,1),(e+(tip-e)*.70,tip,.0056,.0078,1),(tip+Vector((.002,-.0056,0)),tip+Vector((.005,-.0060,0)),.0072,.0066,1),(tip+Vector((.001,.0058,.0006)),tip+Vector((.004,.0062,.0006)),.0074,.0068,1)],bn,.0011,7); rough3(g,.0004,150); attr(g,'red',lambda c,_:.85*ss(.012,-.004,(c-e).dot(d)-.006*fb(c,90))+.55*ss(.15,.5,fb(c,55,8)))
    # 骨の根元に残った筋の端
    for i in range(7): a=i*.9; q=e+Vector((-.004,.0088*math.cos(a),.0085*math.sin(a))); ln=.010+.006*math.sin(i*2.2); t=sheet('筋',lambda u,v:q+d*ln*u+Vector((0,-math.cos(a)*.0036*u+(v-.5)*.0052*(1-u*.8)*-math.sin(a),-math.sin(a)*.0036*u+(v-.5)*.0052*(1-u*.8)*math.cos(a)))+Vector((0,math.cos(a),math.sin(a)))*.0010*math.cos((v-.5)*3),10,5,m); t.modifiers.new('厚み','SOLIDIFY').thickness=.0010; [attr(t,n,lambda c,_,w=w:w) for n,w in(('fat',.15),('film',.75),('dark',.2 if not cook else .45))]
    join([o for o in CUR.objects],(0,0,math.radians(47)))
def raw_meat(): haunch(False)
def grilled_meat(): haunch(True)
FOOD=[peach_can,meat_can,oats,honey,cured_sausage,ration_pack,rehydration_salts,carrot,mushroom,grilled_mushroom,raw_meat,grilled_meat]
VIEW.update(dict(peach_can=(19,0),meat_can=(26,0),oats=(24,0),honey=(16,0),cured_sausage=(44,0),ration_pack=(66,0),rehydration_salts=(66,0),carrot=(54,0),mushroom=(24,0),grilled_mushroom=(38,0),raw_meat=(30,0),grilled_meat=(30,0))); MORE+=FOOD
