"""銃・照準器・弾。銃と照準器は、ゲームに入っている形（Art/Guns, Art/Sights の fbx と画像）をそのまま描く。items.py から読み込まれる"""
GAME=ROOT+'/Assets/_Project/Art/'
def game(folder,name,skip=('far',),turned=0.,glass=(.03,.07,.09)):
    """ゲームの fbx を読み、銃口を右・上を上にして置く。画像は Albedo / Normal / Mask（R=金属 G=陰 A=なめらかさ）"""
    b=set(bpy.data.objects); D=f'{GAME}{folder}/{name}/'; bpy.ops.import_scene.fbx(filepath=D+name+'.fbx'); n=fresh(b); bpy.context.view_layer.update()
    m=bpy.data.materials.new(name); m.use_nodes=True; N,l=m.node_tree.nodes,m.node_tree.links; B=N['Principled BSDF']
    def img(k,nc): t=N.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(f'{D}{name}_{k}.png',check_existing=True); t.image.alpha_mode='CHANNEL_PACKED'; t.image.colorspace_settings.name='Non-Color' if nc else 'sRGB'; return t
    c=img('Albedo',0); k=img('Mask',1); q=img('Normal',1); s=N.new('ShaderNodeSeparateColor'); l.new(k.outputs[0],s.inputs[0]); inv=N.new('ShaderNodeMath'); inv.operation='SUBTRACT'; inv.inputs[0].default_value=1; l.new(k.outputs[1],inv.inputs[1]); nm=N.new('ShaderNodeNormalMap'); l.new(q.outputs[0],nm.inputs[1])
    l.new(c.outputs[0],B.inputs['Base Color']); l.new(s.outputs[0],B.inputs['Metallic']); l.new(inv.outputs[0],B.inputs['Roughness']); l.new(nm.outputs[0],B.inputs['Normal'])
    g=bpy.data.materials.new('レンズ'); g.use_nodes=True; I=g.node_tree.nodes['Principled BSDF'].inputs; I['Base Color'].default_value=(*glass,1); I['Roughness'].default_value=.04; I['Metallic'].default_value=.35; I['Coat Weight'].default_value=1
    mark={o.name.split('.')[0]:o.matrix_world.translation.copy() for o in n}; out=[]
    for o in n:
        k=o.name.split('.')[0]
        if o.type!='MESH' or k in skip: continue
        w=o.matrix_world.copy(); o.parent=None; o.matrix_world=w; out.append(o)
        for sl in o.material_slots: sl.material=g if sl.material and 'lens' in sl.material.name.lower() else m
        if not o.material_slots: o.data.materials.append(m)
        if 'lens' in k.lower(): [setattr(sl,'material',g) for sl in o.material_slots]
    for o in n:
        if o not in out: bpy.data.objects.remove(o)
    print('GAME',name,[o.name for o in out],{k:[round(x,3) for x in v] for k,v in mark.items() if k in('muzzle','grip','eye','rail')},flush=True)
    a=mark.get('muzzle'); f=(a-mark['grip']) if a and 'grip' in mark else Vector((0,-1,0)); e=join(out); e.rotation_euler=(0,0,-math.atan2(f.y,f.x)+math.radians(turned)); return e
def pistol(): game('Guns','pistol')
def rifle(): game('Guns','rifle')
def assault_ak(): game('Guns','assault_ak')
def pistol_45(): game('Guns','pistol_45')
def revolver(): game('Guns','revolver')
def dot_sight(): game('Sights','dot_sight',turned=-38,glass=(.10,.025,.03))
def scope_4x(): game('Sights','scope_4x',turned=-24)
def scope_8x(): game('Sights','scope_8x',turned=-24)
def case(P,bullet,cu,br,st,primer=.0024):
    """1発。P は薬莢の断面、bullet は弾頭の断面（どちらも (半径, 高さ)、m）"""
    return join([lathe('薬莢',rnds(P,.00025),br,64),lathe('雷管',rnds([(0,-.0001),(primer,-.0001),(primer+.0002,.0006)],.0003),st,32),lathe('弾頭',bullet,cu,64)])
def lay(make,stand,flat,rim):
    for x,y in stand: e=make(); e.location=(x,y,0); e.rotation_euler=(0,0,rnd.random()*6)
    for x,y,a in flat: e=make(); e.location=(x,y,rim); e.rotation_euler=(math.pi/2,0,math.radians(a))
def round_762():
    """7.62×39：先細りの短い薬莢（全長 56mm、薬莢 38.7mm、底 11.35mm）。うす緑がかった塗り鋼の薬莢"""
    br=mat('塗り鋼の薬莢',(.175,.185,.125),.36,.75,.20,120,.10,500,wear=(.48,.46,.38),dirt=.4); cu=mat('銅の弾頭',(.62,.29,.14),.27,1,.12,120,.08,500,dirt=.3); st=mat('雷管',(.55,.36,.20),.3,1,.1,90)
    P=[(0,.0006),(.0050,.0006),(.0054,0),(.00567,.0004),(.00567,.0014),(.0048,.0018),(.0048,.0028),(.00562,.0036),(.00505,.0305),(.0043,.0335),(.0043,.0387),(.0040,.0387)]
    b=[(.00396,.0375),(.00396,.0410)]+[(.00396*max(0,1-(t/18)**1.9)**.86+(.0004 if t<18 else 0),.0410+.0150*t/18) for t in range(1,19)]
    lay(lambda:case(P,b,cu,br,st),((-.013,.006),(0,.010),(.013,.005)),((-.036,-.014,82),(-.022,-.032,98)),.0057)
def round_45():
    """.45：太く短い薬莢（全長 32mm、薬莢 22.8mm、底 12.2mm）と、丸い先の銅の弾頭"""
    br=mat('真鍮',(.72,.46,.16),.24,1,.18,120,.10,500,wear=(.9,.7,.35),dirt=.5); cu=mat('銅',(.62,.27,.13),.28,1,.12,120,.08,500,dirt=.3); st=mat('雷管',(.62,.58,.48),.3,1,.1,90)
    P=[(0,.0006),(.0055,.0006),(.0058,0),(.0061,.0004),(.0061,.0013),(.0051,.0018),(.0051,.0027),(.0060,.0035),(.00595,.0228),(.0058,.0228)]; b=[(.00573,.0215)]+[(.00573*max(0,1-math.sin(t)**2.25)**.5,.0236+.0084*math.sin(t)) for t in[i*math.pi/2/30 for i in range(31)]]
    lay(lambda:case(P,b,cu,br,st,.0027),((-.0145,.006),(0,.011),(.0145,.004)),((-.030,-.013,84),(.012,-.016,58)),.0061)
def round_357():
    '''.357：縁の張り出した長い薬莢（全長 40mm、薬莢 32.8mm、縁 11.2mm）と、先の平らな鉛の弾頭'''
    br=mat('真鍮',(.72,.46,.16),.24,1,.18,120,.10,500,wear=(.9,.7,.35),dirt=.5); ld=mat('鉛の弾頭',(.25,.25,.26),.46,1,.14,120,.12,500,dirt=.35); st=mat('雷管',(.62,.58,.48),.3,1,.1,90)
    P=[(0,.0006),(.0050,.0006),(.0053,0),(.0056,.0003),(.0056,.0013),(.0048,.0016),(.00481,.0320),(.0046,.0328)]; b=[(.00454,.0318),(.00454,.0345),(.0043,.0365),(.0038,.0385),(.0031,.0400),(.0026,.0403),(0,.0403)]
    lay(lambda:case(P,rnds(b,.0006),ld,br,st,.0022),((-.0135,.006),(0,.0105),(.0135,.0045)),((-.031,-.013,84),(.010,-.017,60)),.0056)
VIEW.update(dict(revolver=(6,0),round_357=(24,0),pistol=(6,0),rifle=(6,0),assault_ak=(6,0),pistol_45=(6,0),dot_sight=(20,0),scope_4x=(16,0),scope_8x=(16,0),round_762=(24,0),round_45=(24,0)))
MORE=[f for f in MORE if f.__name__ not in('pistol','rifle')]+[pistol,rifle,assault_ak,pistol_45,revolver,dot_sight,scope_4x,scope_8x,round_762,round_45,round_357]
