"""地図の上に置く方位磁石と定規を、真上から層に分けて描く。  blender -b -P Tools/design/map_tools.py -- [層の名前...]
黒い紙と白い紙の上で2回描き、差から「どれだけ下が透けるか」を求める。映り込みは足し算、透けは掛け算で、画面でそのまま重なる。
仕上げは map_tools_pack.py。形・数字・配色はこのゲームのために決めた物で、実在の製品を写していない。"""
import bpy, sys, os, math, bmesh
from mathutils import Vector
ARG=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []; H=os.path.dirname(os.path.abspath(__file__)); OUT=H+'/tools_render/'; R=1.0      # 輪の半径を 1 とする
bpy.ops.wm.read_factory_settings(use_empty=True); S=bpy.context.scene; S.render.engine='CYCLES'; S.cycles.samples=96; S.cycles.use_denoising=True; S.cycles.max_bounces=14; S.cycles.transparent_max_bounces=16; S.view_settings.view_transform='Raw'; S.render.image_settings.file_format='OPEN_EXR'; S.render.image_settings.color_depth='16'
P=bpy.context.preferences.addons['cycles'].preferences
try: P.compute_device_type='METAL'; P.get_devices(); [setattr(d,'use',d.type=='METAL') for d in P.devices]; S.cycles.device='GPU'
except Exception as e: print('GPU なし',e)
def mat(n,col,rough=.3,metal=0,trans=0,ior=1.45,alpha=1,coat=0,bump=0,scale=60,emit=0):
    m=bpy.data.materials.new(n); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']; I=b.inputs; I['Base Color'].default_value=(*col,1); I['Roughness'].default_value=rough; I['Metallic'].default_value=metal; I['Transmission Weight'].default_value=trans; I['IOR'].default_value=ior; I['Alpha'].default_value=alpha; I['Coat Weight'].default_value=coat
    if bump:
        x=t.nodes.new('ShaderNodeTexNoise'); x.inputs['Scale'].default_value=scale; x.inputs['Detail'].default_value=6; p=t.nodes.new('ShaderNodeBump'); p.inputs['Strength'].default_value=bump; p.inputs['Distance'].default_value=.01; t.links.new(x.outputs[0],p.inputs['Height']); t.links.new(p.outputs[0],I['Normal']); r=t.nodes.new('ShaderNodeMapRange'); r.inputs[3].default_value=max(0,rough-.10); r.inputs[4].default_value=rough+.14; t.links.new(x.outputs[0],r.inputs[0]); t.links.new(r.outputs[0],I['Roughness'])
    return m
acr=mat('透明な樹脂',(.965,.985,.975),.045,0,1,1.49,coat=.4,bump=.02,scale=9); blk=mat('黒い樹脂',(.018,.019,.021),.42,0,coat=.15,bump=.30,scale=150); wht=mat('白い刻み',(.88,.87,.80),.55); red=mat('赤い塗り',(.60,.030,.022),.38,coat=.3); dark=mat('黒い印刷',(.02,.02,.022),.5); brs=mat('真ちゅう',(.62,.45,.20),.24,1,bump=.12,scale=90); stl=mat('針の鋼',(.80,.80,.78),.30,.9); liq=mat('液',(.955,.985,.965),.0,0,1,1.36); lum=mat('夜に光る塗り',(.62,.74,.50),.6)
def add(me,m,name): o=bpy.data.objects.new(name,me); me.materials.append(m); S.collection.objects.link(o); return o
def slab(name,pts,z0,z1,m,bv=.03,holes=(),seg=3):
    c=bpy.data.curves.new(name,'CURVE'); c.dimensions='2D'; c.fill_mode='BOTH'; c.extrude=max(1e-4,(z1-z0)/2-bv); c.bevel_depth=bv; c.bevel_resolution=seg; c.offset=-bv
    for P in [pts]+list(holes): s=c.splines.new('POLY'); s.points.add(len(P)-1); [setattr(q,'co',(*p,0,1)) for q,p in zip(s.points,P)]; s.use_cyclic_u=True
    c.materials.append(m); o=bpy.data.objects.new(name,c); o.location=(0,0,(z0+z1)/2); S.collection.objects.link(o); return o
def rounded(x0,y0,x1,y1,r,n=10):
    o=[]
    for cx,cy,a in((x1-r,y1-r,0),(x0+r,y1-r,90),(x0+r,y0+r,180),(x1-r,y0+r,270)): o+=[(cx+r*math.cos(math.radians(a+90*i/n)),cy+r*math.sin(math.radians(a+90*i/n))) for i in range(n+1)]
    return o
circ=lambda r,n=160:[(r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n)) for i in range(n)]
def turn(prof,m,name,n=256,wave=0,k=0):
    v=[];f=[];q=len(prof)
    for i in range(n):
        a=2*math.pi*i/n
        for r,z in prof: w=1+wave*(.5+.5*math.cos(a*k))*(1 if r>R*.97 else 0); v.append((r*w*math.cos(a),r*w*math.sin(a),z))
    for i in range(n):
        for j in range(q-1): a,b=i*q+j,((i+1)%n)*q+j; f.append((a,b,b+1,a+1))
    me=bpy.data.meshes.new(name); me.from_pydata(v,[],f); [setattr(p,'use_smooth',True) for p in me.polygons]; o=add(me,m,name); o.data.set_sharp_from_angle(angle=math.radians(38)) if hasattr(o.data,'set_sharp_from_angle') else None; return o
FONT=bpy.data.fonts.load('/System/Library/Fonts/Supplemental/Arial Narrow Bold.ttf')
def text(s,size,x,y,z,rot,m,h=.004):
    c=bpy.data.curves.new('字','FONT'); c.body=s; c.size=size; c.align_x='CENTER'; c.align_y='CENTER'; c.extrude=h; c.font=FONT; c.materials.append(m); o=bpy.data.objects.new('字',c); o.location=(x,y,z); o.rotation_euler=(0,0,rot); S.collection.objects.link(o); return o
def bar(x,y,w,l,z,rot,m,h=.004): me=bpy.data.meshes.new('線'); a=[(-w/2,-l/2),(w/2,-l/2),(w/2,l/2),(-w/2,l/2)]; me.from_pydata([(p[0],p[1],h) for p in a]+[(p[0],p[1],-h) for p in a],[],[(0,1,2,3),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)]); o=add(me,m,'線'); o.location=(x,y,z); o.rotation_euler=(0,0,rot); return o

# ---- 層
def plate():      # 透明な台。上が進む向き
    slab('台',rounded(-1.16,-1.30,1.16,2.02,.20),.02,.15,acr,.035,[circ(1.0)],4)
    slab('向きの矢',[(0,1.86),(.17,1.60),(.055,1.60),(.055,1.12),(-.055,1.12),(-.055,1.60),(-.17,1.60)],.150,.156,red,.0005)
    for s in(-1,1): bar(s*.40,1.44,.012,.70,.154,0,dark,.002)
    for i in range(31):
        l=.17 if i%10==0 else .12 if i%5==0 else .075; y=-1.10+i*.1; bar(1.13-l/2,y,l,.010,.153,0,dark,.002)
        if i%10==0 and abs(y)>.55: text(str(i//10),.12,.87,y,.153,0,dark,.002)
    for i in range(25):
        l=.16 if i%8==0 else .11 if i%4==0 else .07; bar(-1.13+l/2,-1.10+i*.125,l,.010,.153,0,dark,.002)
    slab('読む印',[(0,1.045),(.055,1.115),(-.055,1.115)],.155,.165,wht,.001); turn([(.045,.02),(.045,.155),(.075,.165),(.085,.155),(.085,.02)],brs,'ひも穴',64).location=(-.88,-1.08,0)
def ring():       # 目盛りの回る輪。北は上
    turn([(.795,.10),(.800,.235),(.815,.262),(.930,.262),(.965,.245),(.995,.200),(1.0,.12),(.985,.09),(.80,.09)],blk,'輪',360,.016,36)
    for d in range(0,360,2):
        a=math.radians(d); b=d%30==0; m=d%10==0; l=.050 if b else .036 if m else .022; r=.812+l/2+.002; bar(r*math.sin(a),r*math.cos(a),.0085 if m else .0055,l,.2632,-a,wht,.0015)
        if b: text({0:'N',90:'E',180:'S',270:'W'}.get(d,str(d)),.112 if d%90==0 else .078,.914*math.sin(a),.914*math.cos(a),.2632,-a,red if d==0 else wht,.0018)
def bowl():       # 液の入った皿。底に北へ合わせる線
    turn([(0,.085),(.80,.085),(.80,.075),(0,.075)],liq,'底',128)
    for x in(-.36,-.18,.18,.36): h=math.sqrt(.74**2-x*x); bar(x,0,.010,2*h,.088,0,red if abs(x)<.2 else dark,.0015)
    slab('北の枠',[(0,.66),(.115,.44),(.060,.44),(.060,-.52),(-.060,-.52),(-.060,.44),(-.115,.44)],.0865,.0885,red,.0005,[[(-.040,-.50),(-.040,.455),(-.078,.455),(0,.615),(.078,.455),(.040,.455),(.040,-.50)]])
    turn([(.775,.09),(.795,.15),(.80,.24),(.785,.24),(.765,.10)],blk,'ふち',160)
def needle():
    v=[(0,.68),(.062,0),(-.062,0),(0,-.68)]
    for tip,m in((.68,red),(-.68,wht)):
        me=bpy.data.meshes.new('針'); me.from_pydata([(0,tip,.140),(.064,0,.140),(-.064,0,.140),(0,0,.158),(0,tip*.98,.146)],[],[(0,1,3,4),(0,4,3,2)]); add(me,m,'針')
    slab('光る印',[(0,.55),(.020,.40),(-.020,.40)],.150,.156,lum,.0005); turn([(0,.200),(.020,.196),(.050,.182),(.058,.165),(.058,.145),(0,.145)],brs,'軸',64)
def glass():      # ふた。ゆるく盛り上がったガラスだけ
    turn([(0,.290)]+[(.80*math.sin(t*math.pi/2/14),.225+.065*math.cos(t*math.pi/2/14)) for t in range(1,15)]+[(.79,.215),(0,.270)],mat('ガラス',(1,1,1),.0,0,1,1.18,coat=0),'ガラス',160)
def ruler():      # 定規。真ん中の 1.0 が繰り返しの単位（5 mm × 10）
    slab('定規',rounded(-3.2,-.30,3.2,.30,.06),.02,.10,acr,.03,seg=4)
    for i in range(-60,61):
        l=.20 if i%10==0 else .145 if i%5==0 else .085; bar(i*.05,.285-l/2,.009,l,.103,0,dark,.0018)
    bar(0,-.17,6.2,.007,.103,0,red,.0015)
LAYERS=dict(plate=(plate,4.4,1280),ring=(ring,4.4,1280),bowl=(bowl,4.4,1280),needle=(needle,4.4,1280),glass=(glass,4.4,1280),ruler=(ruler,6.6,1980))

def light():
    w=bpy.data.worlds.new('空'); S.world=w; w.use_nodes=True; n=w.node_tree.nodes; l=w.node_tree.links; bg=n['Background']; g=n.new('ShaderNodeTexGradient'); t=n.new('ShaderNodeTexCoord'); r=n.new('ShaderNodeValToRGB'); mp=n.new('ShaderNodeMapping'); mp.inputs['Rotation'].default_value=(0,math.radians(-90),0); l.new(t.outputs['Generated'],mp.inputs[0]); l.new(mp.outputs[0],g.inputs[0]); l.new(g.outputs[0],r.inputs[0]); r.color_ramp.elements[0].color=(.10,.11,.12,1); r.color_ramp.elements[1].color=(.62,.68,.74,1); l.new(r.outputs[0],bg.inputs[0]); bg.inputs[1].default_value=.55
    def area(p,s,e,c,sy=None):
        d=bpy.data.lights.new('窓','AREA'); d.shape='RECTANGLE'; d.size=s; d.size_y=sy or s; d.energy=e; d.color=c; o=bpy.data.objects.new('窓',d); o.location=p; o.rotation_euler=(Vector((0,0,0))-Vector(p)).to_track_quat('-Z','Y').to_euler(); S.collection.objects.link(o); return o
    area((-3.6,4.4,6.2),1.5,330,(1,.965,.90),2.6); area((4.5,-1.5,5),2.4,60,(.80,.88,1)); return area
def camera(size):
    c=bpy.data.cameras.new('c'); c.type='PERSP'; c.lens=200; c.sensor_width=36; d=size*200/36; o=bpy.data.objects.new('c',c); o.location=(0,0,d); c.clip_end=200; S.collection.objects.link(o); S.camera=o
for name,(make,size,px) in LAYERS.items():
    if ARG and name not in ARG: continue
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    make(); area=light(); camera(size); S.render.resolution_x=px; S.render.resolution_y=px if name!='ruler' else px*3//22; S.render.resolution_percentage=100
    me=bpy.data.meshes.new('紙'); me.from_pydata([(-20,-20,0),(20,-20,0),(20,20,0),(-20,20,0)],[],[(0,1,2,3)]); paper=bpy.data.objects.new('紙',me); S.collection.objects.link(paper)
    for tone in('black','white'):
        m=bpy.data.materials.new(tone); m.use_nodes=True; n=m.node_tree.nodes; e=n.new('ShaderNodeEmission'); e.inputs[0].default_value=(0,0,0,1) if tone=='black' else (1,1,1,1); m.node_tree.links.new(e.outputs[0],n['Material Output'].inputs[0]); me.materials.clear(); me.materials.append(m); S.render.filepath=OUT+f'{name}_{tone}.exr'; bpy.ops.render.render(write_still=True)
    print('TOOL',name,flush=True)
