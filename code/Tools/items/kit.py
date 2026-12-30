"""品物づくりの共通の部品。Tools/design/items.py の道具箱（mat, lathe, tube, ball …）の上に足す。items.py から読み込まれる"""
LITE=globals().get('LITE',False)
def sheet(name,fn,nu,nv,m,uv=(0,0,1,1),cu=False,smooth_=True):
    """fn(u,v) が返す点を並べた面。uv は画像の中の場所（左下と右上）。cu は横を輪にする"""
    v=[tuple(fn(i/nu,j/nv)) for j in range(nv+1) for i in range(nu+1)]; F=[(j*(nu+1)+i,j*(nu+1)+i+1,(j+1)*(nu+1)+i+1,(j+1)*(nu+1)+i) for j in range(nv) for i in range(nu)]
    me=bpy.data.meshes.new(name); me.from_pydata(v,[],F); me.materials.append(m); u=me.uv_layers.new(name='元')
    for lp in me.loops: j,i=divmod(lp.vertex_index,nu+1); u.data[lp.index].uv=(uv[0]+(uv[2]-uv[0])*i/nu,uv[1]+(uv[3]-uv[1])*j/nv)
    for p in me.polygons: p.use_smooth=smooth_
    return link(bpy.data.objects.new(name,me))
def attr(o,name,fn):
    a=o.data.attributes.get(name) or o.data.attributes.new(name,'FLOAT','POINT')
    for i,v in enumerate(o.data.vertices): a.data[i].value=max(0,min(1,fn(v.co,v.normal)))
def ss(a,b,v): t=min(1,max(0,(v-a)/(b-a))); return t*t*(3-2*t)
def fb(p,f,sd=0,o=4): return noise.fractal(Vector(p)*f+Vector((sd,sd*.7,0)),1,2,o)
def move(o,f):
    for v in o.data.vertices: v.co=f(v.co.copy(),v.normal.copy())
    o.data.update(); return o
def flecks(m,col,scale,a,b,amt=1,sq=(1,1,1)):
    """細かい粒の色（脂の粒・香辛料・カビ）を、下の色に重ねる"""
    n,l=m.node_tree.nodes,m.node_tree.links; I=n['Principled BSDF'].inputs['Base Color']; t=n.new('ShaderNodeTexCoord'); mp=n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=sq; l.new(t.outputs['Object'],mp.inputs[0])
    w=n.new('ShaderNodeTexNoise'); w.inputs['Scale'].default_value=scale*.8; l.new(mp.outputs[0],w.inputs[0]); ad=n.new('ShaderNodeVectorMath'); ad.operation='MULTIPLY_ADD'; ad.inputs[1].default_value=(.6/scale,)*3; l.new(w.outputs[1],ad.inputs[0]); l.new(mp.outputs[0],ad.inputs[2])
    z=n.new('ShaderNodeTexVoronoi'); z.inputs['Scale'].default_value=scale; l.new(ad.outputs[0],z.inputs[0]); r=n.new('ShaderNodeMapRange'); r.inputs[1].default_value=a; r.inputs[2].default_value=b; r.inputs[3].default_value=amt; r.inputs[4].default_value=0; l.new(z.outputs['Distance'],r.inputs[0])
    x=n.new('ShaderNodeMix'); x.data_type='RGBA'; l.new(r.outputs[0],x.inputs[0]); l.new(I.links[0].from_socket,x.inputs[6]); x.inputs[7].default_value=(*col,1); l.new(x.outputs[2],I); return m
def shine(m,at,rough):
    """値 at の所だけ、つやを変える"""
    n,l=m.node_tree.nodes,m.node_tree.links; I=n['Principled BSDF'].inputs['Roughness']; q=n.new('ShaderNodeAttribute'); q.attribute_name=at; x=n.new('ShaderNodeMix'); l.new(q.outputs['Fac'],x.inputs[0]); l.new(I.links[0].from_socket,x.inputs[2]); x.inputs[3].default_value=rough; l.new(x.outputs[0],I)
def group(n0,loc=(0,0,0),rot=(0,0,0),s=1):
    """n0 より後に作った物を1つにまとめて動かす"""
    e=bpy.data.objects.new('一つ',None); link(e)
    for q in list(CUR.objects):
        if q not in n0 and q!=e and q.parent is None: q.parent=e
    e.location=loc; e.rotation_euler=rot; e.scale=(s,s,s); return e
def rust(m): layer(m,'rust',(.20,.075,.028)); shine(m,'rust',.9); return m
def fibre(m,dark,pale,scale,sq,bump=.5):
    """向きのある筋。sq で伸ばす向きを決め、色の濃淡と細い溝の両方に効かせる"""
    n,l=m.node_tree.nodes,m.node_tree.links; b=n['Principled BSDF']; I=b.inputs['Base Color']; t=n.new('ShaderNodeTexCoord'); mp=n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=sq; l.new(t.outputs['Object'],mp.inputs[0])
    for k,(c,s,a,e,f) in enumerate(((dark,scale,.50,.68,.55),(pale,scale*1.7,.56,.72,.32))):
        z=n.new('ShaderNodeTexNoise'); z.inputs['Scale'].default_value=s; z.inputs['Detail'].default_value=5; l.new(mp.outputs[0],z.inputs[0]); r=n.new('ShaderNodeMapRange'); r.inputs[1].default_value=a; r.inputs[2].default_value=e; r.inputs[4].default_value=f; l.new(z.outputs[0],r.inputs[0]); x=n.new('ShaderNodeMix'); x.data_type='RGBA'; l.new(r.outputs[0],x.inputs[0]); l.new(I.links[0].from_socket,x.inputs[6]); x.inputs[7].default_value=(*c,1); l.new(x.outputs[2],I)
        if k==0: q=n.new('ShaderNodeBump'); q.inputs['Strength'].default_value=bump; q.inputs['Distance'].default_value=.0009; q.invert=True; l.new(r.outputs[0],q.inputs['Height']); l.new(b.inputs['Normal'].links[0].from_socket,q.inputs['Normal']); l.new(q.outputs[0],b.inputs['Normal'])
    return m
