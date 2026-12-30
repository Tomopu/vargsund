"""札に印刷する料理の絵。自作の立体から描くので、出どころは自分たちの物だけ。 blender -b -P photo.py -- [peach meat oats]"""
import sys,os
WANT=sys.argv[sys.argv.index('--')+1:]; H=os.path.dirname(os.path.abspath(__file__)); D=H+'/../design'
src=open(D+'/items.py').read().split('\ncols={}')[0]; sys.argv=['x','--','none']; G=globals(); G['__file__']=D+'/items.py'; exec(compile(src,'items.py','exec'),G)


S.cycles.samples=200; S.render.resolution_x,S.render.resolution_y=1400,1000
def bowl(R,h,c): 
    w=mat('器',c,.18,0,.04,20,.02,60,dirt=.15,coat=.8); return lathe('器',rnds([(0,.004),(R*.45,.004),(R*.48,0),(R*.55,0),(R*.57,.004),(R*.86,h*.55),(R,h),(R-.003,h+.001),(R*.84,h*.58),(R*.55,.009),(0,.008)],.0025),w,128)
def peach():
    bowl(.095,.042,(.80,.82,.80))
    for i,(x,y,z,rx,ry,rz) in enumerate([(-.034,-.012,.040,.42,-.30,.3),(.034,-.022,.041,.50,.28,2),(.004,.036,.046,.75,.05,4),(-.045,.040,.040,2.7,.4,1),(.052,.038,.040,2.8,-.3,2.4)]): o=peach_half(i); o.location=(x,y,z); o.rotation_euler=(rx,ry,rz)
    sy=mat('シロップ',(.90,.52,.12),.03,0,.05,20,.03,40,dirt=0,trans=.7,coat=1); d=lathe('蜜',[(0,.0305),(.078,.0305)],sy,96)
def meat():
    w=mat('皿',(.10,.13,.12),.25,0,.06,20,.03,60,dirt=.2,coat=.6); lathe('皿',rnds([(0,.004),(.07,.004),(.105,.014),(.107,.016),(.068,.008),(0,.007)],.002),w,128)
    for i in range(5): o=meat_slice(i); o.location=(-.040+i*.019,.006,.034-.002*i); o.rotation_euler=(0,math.radians(-58+i*2),math.radians(4*noise.noise(Vector((i*3,1,0)))))
    gr=mat('香草',(.06,.19,.04),.5,0,.4,90,.3,200,dirt=.2,sss=.1)
    for k in range(26):
        a=k*2.4; r=.010*math.sqrt(k/26)+.004; f=sheet('葉',lambda u,v:Vector(((u-.5)*.016*math.sin(math.pi*min(1,v*.9+.1))*(1+.35*math.sin(v*22)),.024*v,.008*v*v+.004*math.sin(u*9))),8,14,gr); f.location=(.062+r*math.cos(a),-.040+r*math.sin(a),.014+.007*(k%4)*.6); f.rotation_euler=(.5+.02*k,0,a)
def oats():
    bowl(.088,.046,(.055,.12,.30)); mk=mat('麦がゆ',(.66,.57,.42),.35,0,.10,60,.8,240,dirt=.2,sss=.25,coat=.35); o=sheet('かゆ',lambda u,v:Vector((.078*v*math.cos(u*6.2832),.078*v*math.sin(u*6.2832),.036+.004*(1-v*v)+.0022*fb((v*math.cos(u*6.2832),v*math.sin(u*6.2832),0),7)+.0011*fb((v*math.cos(u*6.2832),v*math.sin(u*6.2832),3),30))),120,60,mk)
    for i in range(170): a=rnd.random()*6.28; r=.074*math.sqrt(rnd.random()); f=flake(i); f.location=(r*math.cos(a),r*math.sin(a),.0415-.004*(r/.078)**2); f.rotation_euler=(rnd.uniform(-.4,.4),rnd.uniform(-.4,.4),rnd.random()*6)
    bl=mat('青い実',(.045,.06,.16),.42,0,.35,60,.2,300,dirt=.35,coat=.1); rd=mat('赤い実',(.45,.02,.02),.22,0,.25,60,.1,300,dirt=.3,coat=.6)
    for i in range(15): a=i*2.4+.5; r=.0052*math.sqrt(i)*1.25; b=ball('実',.0056 if i%3 else .0046,bl if i%3 else rd,(1,1,.9),.0002,300,i,4); b.location=(-.018+r*math.cos(a),-.010+r*math.sin(a),.046)
VI=dict(peach=30,meat=30,oats=42)
for k in WANT or VI:
    CUR=bpy.data.collections.new(k); S.collection.children.link(CUR); G['CUR']=CUR; G[k](); bpy.context.view_layer.update()
    P=[o.matrix_world@Vector(c) for o in CUR.objects if o.type=='MESH' for c in o.bound_box]; lo=Vector(min(p[i] for p in P) for i in range(3)); hi=Vector(max(p[i] for p in P) for i in range(3)); c=(lo+hi)/2; size=max(hi-lo)
    for o in RIG.objects:
        if o.type=='LIGHT':
            if 'p' not in o: o['p']=list(o.location); o['e']=o.data.energy; o['a'],o['b']=o.data.size,o.data.size_y
            o.location=c+Vector(o['p'])*size; o.data.energy=o['e']*size*size/8; o.data.size,o.data.size_y=o['a']*size,o['b']*size
    a=math.radians(VI[k]); d=Vector((0,-math.cos(a),math.sin(a))); cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler(); cam.location=c+d*size*4; cd.clip_start=.01; cd.clip_end=9; bpy.context.view_layer.update(); co,_=cam.camera_fit_coords(bpy.context.evaluated_depsgraph_get(),[x for p in P for x in p]); cam.location=co
    S.render.filepath=H+'/photo/'+k+'.png'; bpy.ops.render.render(write_still=True); CUR.hide_render=True; print('PHOTO',k,flush=True)
