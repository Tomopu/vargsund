"""近接用の手を、軽い形（片手 約7,500 三角形）へ減らし、2048 の画像へ焼く。左手を作り、右手は鏡写しにする。
  blender -b hand.blend --python hand_bake.py -- 出力の頭 大きさ 三角形 女性か(0/1)"""
import bpy, bmesh, math, os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector as V
import tailor as T, close_hands as H, uvpack
from bpy_extras import mesh_utils

def lowpoly(hi, G, n):
    """指先・爪・関節を細かく残して減らす。甲と手のひらの境いで切り開き、指は1本ずつ広げる。"""
    o = hi.copy(); o.data = hi.data.copy(); o.name = 'low'; bpy.context.scene.collection.objects.link(o); c = T.co_of(o.data); g = o.vertex_groups.new(name='_k'); tag = lambda x: np.array([v.value for v in hi.data.attributes[x].data]); keep = np.clip(tag('nail') * .5 + tag('cut') * .8 + tag('crease') * .5, 0, 1); tip = np.max([np.exp(-(np.linalg.norm(c - G['C'][i][0][j], axis=1) / .016) ** 2) for i in range(5) for j in (1, 2, 3)], 0); arm = H.sm(.010, .060, (G['W'] - c) @ G['fa']); w = np.clip(.28 + .28 * keep + .72 * tip - .6 * arm, .02, 1)
    for i, x in enumerate(w): g.add([i], float(1 - x), 'REPLACE')
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = n / (2 * len(o.data.polygons)); m.vertex_group = '_k'; m.vertex_group_factor = 1.; m.use_collapse_triangulate = True; bpy.context.view_layer.update(); q = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = q; o.vertex_groups.remove(o.vertex_groups['_k'])
    bm = bmesh.new(); bm.from_mesh(o.data)                                    # 減らした時に裏返り気味になった面を、まわりへならして直す
    for _ in range(8):
        bm.normal_update(); bad = {v for e in bm.edges if len(e.link_faces) == 2 and e.link_faces[0].normal.dot(e.link_faces[1].normal) < 0 for v in e.verts}
        if not bad: break
        bmesh.ops.smooth_vert(bm, verts=list(bad), factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    print('@@ 裏返り気味の残り', len(bad), flush=True); bm.to_mesh(o.data); bm.free()
    names, R = H.weights(T.co_of(o.data), G); o.vertex_groups.clear(); T.bind(o, ['Bip01 L ' + x for x in names], R); P, W, f, nn, a, fa, C = (G[x] for x in ('P', 'W', 'f', 'n', 'a', 'fa', 'C')); c = T.co_of(o.data); fin = np.stack([R[:, 2 + 3 * i:5 + 3 * i].sum(1) for i in range(5)], 1); d = o.data
    while d.uv_layers: d.uv_layers.remove(d.uv_layers[0])
    ul = d.uv_layers.new(name='src'); uv = np.zeros((len(d.loops), 2))
    # 区分け（指0〜4・前腕5・甲6・手のひら7）。まわりと違う区分けの離れた三角形は、まわりに合わせる（そこだけ陰が黒く焼けるため）
    kind = np.empty(len(d.polygons), np.int32); near = {}
    for p in d.polygons:
        v = list(p.vertices); q = fin[v].mean(0); i = int(q.argmax()); kind[p.index] = i if q[i] > .5 else 5 if (c[v].mean(0) - W) @ fa < -.004 else 6 if np.array(p.normal) @ nn > 0 else 7
        for e in p.edge_keys: near.setdefault(e, []).append(p.index)
    nb = [[j for e in p.edge_keys for j in near[e] if j != p.index] for p in d.polygons]
    for _ in range(6):
        old = kind.copy()
        for j, q in enumerate(nb):
            if sum(old[x] == old[j] for x in q) <= 1 and q: u, n_ = np.unique(old[q], return_counts=True); kind[j] = u[n_.argmax()] if n_.max() >= 2 else old[j]
        if (old == kind).all(): break
    for p in d.polygons:
        v = list(p.vertices); m_ = c[v].mean(0); g_ = int(kind[p.index]); i = min(g_, 4); no = np.array(p.normal)
        if g_ < 5:                                                            # 指：腹の中心で切り、円筒に開く
            pp, up, side = C[i]; e = H.U(pp[3] - pp[0]); q = c[v] - pp[0]; j = np.clip(((m_ - pp[0]) @ e) / np.linalg.norm(pp[3] - pp[0]) * 3, 0, 2.99); th = []
            for x in v:
                k = min(range(3), key=lambda k: np.linalg.norm(c[x] - pp[k] - np.clip((c[x] - pp[k]) @ (pp[k + 1] - pp[k]) / ((pp[k + 1] - pp[k]) @ (pp[k + 1] - pp[k])), 0, 1) * (pp[k + 1] - pp[k]))); ed = H.U(pp[k + 1] - pp[k]); r = c[x] - pp[k]; th.append([math.atan2(r @ side, r @ up), sum(np.linalg.norm(pp[z + 1] - pp[z]) for z in range(k)) + r @ ed])
            th = np.array(th); th[:, 0] = np.where(th[:, 0] - th[:, 0].min() > math.pi, th[:, 0] - math.tau, th[:, 0]); q = np.c_[th[:, 0] * .0098, th[:, 1]] + [i + 1, 0]
            if m_ @ H.U(pp[3] - pp[2]) > pp[3] @ H.U(pp[3] - pp[2]) - .0035 and no @ H.U(pp[3] - pp[2]) > .72: q = np.c_[(c[v] - pp[3]) @ side, (c[v] - pp[3]) @ up] + [i + 11, 0]
        elif g_ == 5:                                           # 前腕：手のひら側の中心で切る
            r = c[v] - W; sd = np.cross(fa, G['na']); t = np.arctan2(r @ sd, r @ G['na']); t = np.where(t - t.min() > math.pi, t - math.tau, t); q = np.c_[t * .027, r @ fa] + [21, 0]
        else: r = c[v] - W; q = np.c_[r @ a * (1 if g_ == 6 else -1), r @ f] + [31 if g_ == 6 else 41, 0]
        uv[list(p.loop_indices)] = q
    ul.data.foreach_set('uv', uv.ravel()); isl = mesh_utils.mesh_linked_uv_islands(d); G_ = []
    for I in isl:
        ls = [l for q in I for l in d.polygons[q].loop_indices]; at = {l: i for i, l in enumerate(ls)}; k = .55 if 20 < uv[ls].mean(0)[0] < 24 else 1.; G_.append((ls, (uv[ls] - uv[ls].min(0)) * k, np.array([[at[l] for l in d.polygons[q].loop_indices] for q in I])))
    P_, use, _ = uvpack.pack(G_); out = np.zeros_like(uv)
    for (ls, _, _), q in zip(G_, P_): out[ls] = q
    ul = d.uv_layers['src']; ul.data.foreach_set('uv', out.ravel()); ul.name = 'atlas'; d.shade_smooth(); print('@@ 軽い手', len(d.polygons), '部品', len(isl), '使用率', round(use, 3), flush=True); return o

def skin(o, J, fem):
    """肌：下の血の色のむら、関節と指先の赤み、血管の青み、爪の下の色、しわの汚れ、小さな傷とそばかす。"""
    m = bpy.data.materials.new('skin'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); lk = nt.links.new
    def N(t, **k): n = nt.nodes.new(t); [setattr(n, a, b) for a, b in k.items()]; return n
    def put(v, s): lk(v, s) if isinstance(v, bpy.types.NodeSocket) else setattr(s, 'default_value', v)
    def M(op, a, b=0.): n = N('ShaderNodeMath', operation=op); put(a, n.inputs[0]); put(b, n.inputs[1]); return n.outputs[0]
    pos = N('ShaderNodeNewGeometry').outputs['Position']; geo = N('ShaderNodeNewGeometry')
    def noise(sc, det=3., rough=.5, off=0., dist=0., st=None):
        n = N('ShaderNodeTexNoise'); mp = N('ShaderNodeMapping'); lk(pos, mp.inputs[0]); mp.inputs['Location'].default_value = (off, off * .7, off * 1.3)
        if st: mp.inputs['Scale'].default_value = st
        lk(mp.outputs[0], n.inputs['Vector']); [setattr(n.inputs[a], 'default_value', b) for a, b in (('Scale', sc), ('Detail', det), ('Roughness', rough), ('Distortion', dist))]; return n.outputs[0]
    def ramp(v, a, b, lo=0., hi=1.): n = N('ShaderNodeMapRange', interpolation_type='SMOOTHSTEP'); put(v, n.inputs[0]); [setattr(n.inputs[i + 1], 'default_value', x) for i, x in enumerate((a, b, lo, hi))]; return n.outputs[0]
    def mix(f, a, b, mode='MIX'): n = N('ShaderNodeMix', data_type='RGBA', blend_type=mode); put(f, n.inputs[0]); [put(v if isinstance(v, bpy.types.NodeSocket) else (*v, 1.), n.inputs[i]) for i, v in ((6, a), (7, b))]; return n.outputs[2]
    at = lambda x: N('ShaderNodeAttribute', attribute_name=x).outputs['Fac']; nail, crease, vein, red, cut, palm = (at(x) for x in ('nail', 'crease', 'vein', 'red', 'cut', 'palm')); plate = ramp(nail, .35, .65); white = ramp(nail, 1.25, 1.85)
    b0, b1 = ((.470, .262, .185), (.560, .335, .245)) if fem else ((.400, .205, .135), (.490, .270, .185)); mot = noise(55, 5, .6, 3, .6); col = mix(ramp(noise(16, 3, .5), .35, .65), b0, b1); col = mix(M('MULTIPLY', ramp(mot, .46, .68), .42), col, (.52, .205, .150)); col = mix(M('MULTIPLY', ramp(noise(85, 4, .6, 9), .52, .72), .25), col, (.58, .40, .28)); col = mix(M('MULTIPLY', palm, .55), col, (.590, .300, .225))
    col = mix(M('MULTIPLY', red, .46), col, (.560, .180, .130)); col = mix(M('MULTIPLY', vein, .30 if fem else .42), col, (.235, .205, .190)); col = mix(M('MULTIPLY', crease, .30), col, (.300, .130, .090))
    frk = N('ShaderNodeTexVoronoi'); frk.inputs['Scale'].default_value = 170; lk(pos, frk.inputs['Vector']); col = mix(M('MULTIPLY', M('MULTIPLY', ramp(frk.outputs['Distance'], .08, .20, 1., 0.), ramp(noise(60, 2, .5, 14), .70, .76)), .20), col, (.290, .140, .085))
    scr = M('MULTIPLY', ramp(M('ABSOLUTE', M('SUBTRACT', noise(48, 1, .4, 31, .2, (1, 3.2, .5)), .5)), .0, .0045, 1., 0.), ramp(noise(26, 2, .5, 37), .70, .74)); col = mix(M('MULTIPLY', M('MULTIPLY', scr, M('SUBTRACT', 1., M('MAXIMUM', plate, palm))), .45), col, (.36, .095, .070))          # 細い引っかき傷
    dirt = M('MULTIPLY', ramp(noise(40, 6, .68, 21, .8), .50, .74), .34); col = mix(M('MULTIPLY', dirt, M('SUBTRACT', 1., M('MULTIPLY', plate, .6))), col, (.150, .098, .062)); col = mix(M('MULTIPLY', M('MULTIPLY', crease, ramp(noise(120, 3, .6, 41), .35, .6)), .30), col, (.085, .055, .036))
    chap = M('MULTIPLY', ramp(M('ADD', M('MULTIPLY', crease, .40), M('MULTIPLY', red, .50)), .30, .85), ramp(noise(72, 5, .65, 101, .8), .50, .66)); col = mix(M('MULTIPLY', chap, .24), col, (.440, .115, .085)); col = mix(M('MULTIPLY', M('MULTIPLY', chap, ramp(noise(330, 3, .7, 107), .60, .74)), .22), col, (.200, .050, .040))          # 寒さによる赤みと、節のあかぎれ
    dry = M('MULTIPLY', ramp(noise(210, 5, .75, 111), .56, .74), M('SUBTRACT', 1., palm)); col = mix(M('MULTIPLY', dry, .20), col, (.640, .500, .430)); rough = None
    nc = mix(ramp(noise(150, 3, .5, 51, 0, (1, 1, .15)), .3, .7), (.560, .285, .225), (.660, .385, .310)); nc = mix(M('MULTIPLY', white, .55), nc, (.520, .420, .310)); nc = mix(M('MULTIPLY', white, ramp(noise(330, 3, .7, 57), .38, .70, .10, .72)), nc, (.120, .080, .052)); col = mix(plate, col, nc); col = mix(M('MULTIPLY', cut, .40), col, (.520, .200, .150)); col = mix(M('MULTIPLY', M('MULTIPLY', cut, ramp(noise(300, 2, .6, 61), .5, .65)), .4), col, (.12, .075, .05))
    pore = N('ShaderNodeTexVoronoi', feature='DISTANCE_TO_EDGE'); pore.inputs['Scale'].default_value = 1900; lk(pos, pore.inputs['Vector']); cell = ramp(pore.outputs['Distance'], .0, .22); prn = M('SINE', M('MULTIPLY', noise(95, 2, .4, 71, .5), 260.)); bump = M('ADD', M('MULTIPLY', M('MULTIPLY', cell, M('SUBTRACT', 1., plate)), M('SUBTRACT', .000042, M('MULTIPLY', palm, .000026))), M('MULTIPLY', M('MULTIPLY', prn, palm), .000028)); bump = M('ADD', bump, M('MULTIPLY', M('MULTIPLY', noise(520, 4, .65, 81), .00007), M('SUBTRACT', 1., plate))); bump = M('SUBTRACT', bump, M('MULTIPLY', scr, .00008))
    rough = M('ADD', M('SUBTRACT', ramp(noise(130, 4, .6, 91), .3, .7, .66, .80), M('MULTIPLY', red, .10)), M('MULTIPLY', dirt, .22)); rough = M('ADD', rough, M('MULTIPLY', palm, .05)); rn = N('ShaderNodeMix', data_type='FLOAT'); lk(plate, rn.inputs[0]); lk(rough, rn.inputs[2]); rn.inputs[3].default_value = .46; rough = rn.outputs[0]
    b = N('ShaderNodeBsdfPrincipled'); put(col, b.inputs['Base Color']); put(rough, b.inputs['Roughness']); bp = N('ShaderNodeBump'); bp.inputs['Distance'].default_value = 1.; put(bump, bp.inputs['Height']); lk(bp.outputs[0], b.inputs['Normal']); em, out = N('ShaderNodeEmission'), N('ShaderNodeOutputMaterial'); lk(b.outputs[0], out.inputs[0]); return dict(mat=m, nt=nt, bsdf=b, em=em, out=out, color=col, rough=rough)

def cloth(kind):
    """近接用の布と革。革は使いこんだ艶と縫い糸、編みはうね、毛織りは毛羽、防水は折れの白み。"""
    m = bpy.data.materials.new(kind); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); lk = nt.links.new
    def N(t, **k): n = nt.nodes.new(t); [setattr(n, a, b) for a, b in k.items()]; return n
    def put(v, s): lk(v, s) if isinstance(v, bpy.types.NodeSocket) else setattr(s, 'default_value', v)
    def M(op, a, b=0.): n = N('ShaderNodeMath', operation=op); put(a, n.inputs[0]); put(b, n.inputs[1]); return n.outputs[0]
    geo = N('ShaderNodeNewGeometry'); pos = geo.outputs['Position']; uvn = N('ShaderNodeUVMap', uv_map='src'); sep = N('ShaderNodeSeparateXYZ'); lk(uvn.outputs[0], sep.inputs[0]); U_, V_ = sep.outputs[0], sep.outputs[1]
    def noise(sc, det=3., rough=.5, off=0., dist=0.): n = N('ShaderNodeTexNoise'); mp = N('ShaderNodeVectorMath', operation='ADD'); lk(pos, mp.inputs[0]); mp.inputs[1].default_value = (off, off * .7, off * 1.3); lk(mp.outputs[0], n.inputs['Vector']); [setattr(n.inputs[a], 'default_value', b) for a, b in (('Scale', sc), ('Detail', det), ('Roughness', rough), ('Distortion', dist))]; return n.outputs[0]
    def ramp(v, a, b, lo=0., hi=1.): n = N('ShaderNodeMapRange', interpolation_type='SMOOTHSTEP'); put(v, n.inputs[0]); [setattr(n.inputs[i + 1], 'default_value', x) for i, x in enumerate((a, b, lo, hi))]; return n.outputs[0]
    def mix(f, a, b): n = N('ShaderNodeMix', data_type='RGBA'); put(f, n.inputs[0]); [put(v if isinstance(v, bpy.types.NodeSocket) else (*v, 1.), n.inputs[i]) for i, v in ((6, a), (7, b))]; return n.outputs[2]
    pt = geo.outputs['Pointiness']; up, dn = ramp(pt, .505, .55), ramp(pt, .495, .45); big, fz = noise(14, 5, .6, 3, .5), noise(900, 3, .7, 5); at = lambda x: N('ShaderNodeAttribute', attribute_name=x).outputs['Fac']; wv = lambda f: M('MULTIPLY', M('SINE', M('MULTIPLY', U_, f)), M('SINE', M('MULTIPLY', V_, f)))
    if kind == 'glove':
        seam, cr, worn = at('seam'), at('crease'), at('worn'); g = N('ShaderNodeTexVoronoi', feature='DISTANCE_TO_EDGE'); g.inputs['Scale'].default_value = 1150; lk(pos, g.inputs['Vector']); grain = ramp(g.outputs['Distance'], 0., .22); col = mix(ramp(big, .3, .7), (.205, .112, .042), (.300, .172, .072)); col = mix(M('MULTIPLY', cr, .55), col, (.085, .044, .018)); col = mix(M('MULTIPLY', M('MINIMUM', worn, 1.), ramp(noise(70, 4, .6, 9), .3, .65, .15, .75)), col, (.120, .070, .032)); col = mix(M('MULTIPLY', up, .30), col, (.40, .26, .13)); st = M('MULTIPLY', ramp(seam, .55, .85), ramp(M('SINE', M('MULTIPLY', noise(3, 0, 0, 0), 0.)), -1, 1, 1., 1.)); col = mix(M('MULTIPLY', st, .55), col, (.42, .35, .23)); col = mix(M('MULTIPLY', ramp(noise(33, 6, .7, 21, 1.), .55, .72), .5), col, (.060, .040, .024)); rough = M('SUBTRACT', ramp(fz, .3, .7, .75, .83), M('MULTIPLY', M('MINIMUM', worn, 1.), .16)); bump = M('ADD', M('MULTIPLY', grain, .00006), M('MULTIPLY', fz, .00005))
    elif kind == 'knit': col = mix(ramp(big, .3, .7), (.010, .010, .011), (.019, .019, .021)); col = mix(M('MULTIPLY', ramp(fz, .5, .75), .35), col, (.060, .060, .062)); col = mix(M('MULTIPLY', dn, .5), col, (.003, .003, .004)); rough = ramp(fz, .3, .7, .82, .96); rib = M('ABSOLUTE', M('SINE', M('MULTIPLY', U_, math.pi * 178 / .24))); st_ = M('SINE', M('ADD', M('MULTIPLY', V_, math.tau / .00105), M('MULTIPLY', rib, 2.2))); bump = M('ADD', M('ADD', M('MULTIPLY', rib, .00013), M('MULTIPLY', st_, .000028)), M('MULTIPLY', fz, .00010))
    elif kind == 'wool': col = mix(ramp(big, .3, .7), (.0125, .0185, .0290), (.0230, .0310, .0450)); col = mix(M('MULTIPLY', ramp(fz, .5, .74), .60), col, (.090, .105, .128)); col = mix(M('MULTIPLY', ramp(noise(1700, 1, .5, 11), .70, .80), .3), col, (.20, .18, .15)); col = mix(M('MULTIPLY', up, .45), col, (.080, .088, .100)); col = mix(M('MULTIPLY', dn, .6), col, (.0045, .0062, .010)); rough = ramp(fz, .3, .7, .86, .98); bump = M('ADD', M('MULTIPLY', fz, .00030), M('MULTIPLY', wv(3000.), .00005))
    elif kind == 'oil': col = mix(ramp(big, .3, .7), (.270, .142, .012), (.370, .205, .024)); col = mix(M('MULTIPLY', up, .50), col, (.520, .380, .170)); col = mix(M('MULTIPLY', dn, .55), col, (.120, .058, .006)); col = mix(M('MULTIPLY', ramp(noise(30, 6, .7, 21, 1.), .54, .72), .55), col, (.115, .072, .032)); rough = M('ADD', ramp(noise(45, 4, .6, 13), .3, .7, .32, .48), M('MULTIPLY', up, .16)); bump = M('ADD', M('MULTIPLY', wv(2600.), .00003), M('MULTIPLY', noise(120, 4, .6, 17), .00025))
    else: col = mix(ramp(big, .3, .7), (.018, .030, .050), (.030, .046, .072)); col = mix(M('MULTIPLY', ramp(fz, .5, .75), .4), col, (.085, .105, .140)); col = mix(M('MULTIPLY', up, .4), col, (.090, .110, .145)); col = mix(M('MULTIPLY', dn, .6), col, (.006, .010, .018)); rough = ramp(fz, .3, .7, .82, .95); bump = M('ADD', M('MULTIPLY', M('SINE', M('MULTIPLY', M('ADD', U_, V_), 4600.)), .00006), M('MULTIPLY', fz, .00008))
    b = N('ShaderNodeBsdfPrincipled'); put(col, b.inputs['Base Color']); put(rough, b.inputs['Roughness']); bp = N('ShaderNodeBump'); bp.inputs['Distance'].default_value = 1.; put(bump, bp.inputs['Height']); lk(bp.outputs[0], b.inputs['Normal']); em, out = N('ShaderNodeEmission'), N('ShaderNodeOutputMaterial'); lk(b.outputs[0], out.inputs[0]); return dict(mat=m, nt=nt, bsdf=b, em=em, out=out, color=col, rough=rough)

def fill(R):
    """光線が届かなかった所は、まわりの色と法線で埋める。"""
    hole = R['color'].sum(-1) < .004
    for key in ('color', 'rough', 'ao', 'normal'):
        v = R[key].copy(); known = (~hole).astype(np.float32); v[hole] = 0
        for _ in range(40):
            if known.min() > 0: break
            acc, cnt = np.zeros_like(v), np.zeros_like(known)
            for ax, d_ in ((0, 1), (0, -1), (1, 1), (1, -1)): acc += np.roll(v * known[..., None], d_, ax); cnt += np.roll(known, d_, ax)
            new = (known == 0) & (cnt > 0); v[new] = acc[new] / cnt[new][:, None]; known[new] = 1
        R[key] = v
    return R

def write(R, path, skin_, lo=.8):
    import build_characters as B
    R = fill(R); ao = np.clip(R['ao'][..., 0], 0, 1); one = np.ones_like(ao); B.save(np.dstack([B.srgb(R['color'] * (lo + (1 - lo) * ao)[..., None]), one]), path + '_Albedo.png'); B.save(R['normal'], path + '_Normal.png', True); B.save(np.dstack([one * skin_, ao, one * .25 * skin_, 1 - R['rough'][..., 0]]), path + '_Mask.png', True)

def setup(J, fem):
    k = np.linalg.norm(np.array(J['L Finger2']) - J['L Hand']) / .1035; P, W, f, nn, a = H.frame(J); fa = H.U(W - P['Forearm']); return dict(P=P, W=W, f=f, n=nn, a=a, fa=fa, na=H.U(nn - fa * (nn @ fa)), k=k, slim=.88 if fem else 1., C={i: H.chain(P, i, nn, a, f, k) for i in range(5)})

def mirror(o):
    """左を鏡写しにして右を作る。骨の名前も入れ替える。"""
    q = o.copy(); q.data = o.data.copy(); q.name = q.data.name = o.name[:-1] + 'R'; bpy.context.scene.collection.objects.link(q); c = T.co_of(q.data); c[:, 0] *= -1; T.set_co(q.data, c); bm = bmesh.new(); bm.from_mesh(q.data); bmesh.ops.reverse_faces(bm, faces=bm.faces[:]); bm.to_mesh(q.data); bm.free(); [setattr(g, 'name', g.name.replace(' L ', ' R ')) for g in q.vertex_groups]; return q

if __name__ == '__main__':
    import tailor_bake as TB
    out, size, n, fem = sys.argv[sys.argv.index('--') + 1:][:4]; only_ = (sys.argv[sys.argv.index('--') + 5:] or [''])[0]; size, n, fem = int(size), int(n), int(fem); os.makedirs(out, exist_ok=True); arm = T.rig(); J = T.joints(arm); G = setup(J, fem); [bpy.data.objects.remove(o) for o in list(bpy.data.objects) if o != arm]; L = []
    def only(): return [o for o in bpy.data.objects if o.type == 'MESH' and o not in L]
    def keep(o, name):                                                       # 1つだけ焼き直した時は、その形だけを別に残す（hand_refit.py が差し替える）
        o.name = o.data.name = name; o.parent = None; o.modifiers.clear(); [bpy.data.objects.remove(q) for q in list(bpy.data.objects) if q != o]; bpy.data.orphans_purge(do_recursive=True); bpy.ops.wm.save_as_mainfile(filepath=f'{out}/new_{name}.blend'); print('@@ 残した', name, flush=True); sys.exit(0)
    if only_ == 'knit':
        hi, low = H.sleeve(J, G, 'knit'), H.sleeve(J, G, 'knit', False); ul = low.data.uv_layers['src']; uv = np.empty(len(low.data.loops) * 2); ul.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); uv = (uv - uv.min(0)) / np.ptp(uv, 0) * .976 + .012; ul.data.foreach_set('uv', uv.ravel()); ul.name = 'atlas'; M = cloth('knit'); hi.data.materials.clear(); hi.data.materials.append(M['mat']); write(TB.bake([hi], low, [M], size // 2, .006, .014), f'{out}/knit', 0., .7); print('@@ 編みの袖を焼いた', flush=True); sys.exit(0)
    # 素手
    hi, _ = H.sculpt(J, G['k'], G['slim']); H.detail(hi, G, veins=.35 if fem else 1., age=.6 if fem else 1.); Nn = H.nrm(hi); c = T.co_of(hi.data); _, R = H.weights(c, G); pm = R[:, 1] * H.sm(.05, .6, -(Nn @ G['n']))
    for i in range(5): pm += R[:, 2 + 3 * i:5 + 3 * i].sum(1) * H.sm(.05, .6, -(Nn @ G['C'][i][1]))
    hi.data.attributes.new('palm', 'FLOAT', 'POINT').data.foreach_set('value', pm.astype(np.float32)); low = lowpoly(hi, G, n); M = skin(hi, J, fem); hi.data.materials.clear(); hi.data.materials.append(M['mat']); write(TB.bake([hi], low, [M], size, .0025, .006), out + '/Skin', 1.); low.name = 'Close_Skin_L'; only_ == 'skin' and keep(low, 'Close_Skin_L'); L.append(low); [bpy.data.objects.remove(o) for o in only()]
    # 手袋
    hi, _ = H.sculpt(J, G['k'], G['slim'], iso=.0016); H.glove(hi, G); [hi.data.attributes.new(x, 'FLOAT', 'POINT') for x in ('nail', 'cut')]; low = lowpoly(hi, G, n); M = cloth('glove'); hi.data.materials.clear(); hi.data.materials.append(M['mat']); write(TB.bake([hi], low, [M], size, .003, .007), out + '/Glove', 0., .7); low.name = 'Close_Glove_L'; L.append(low); [bpy.data.objects.remove(o) for o in only()]
    # 袖
    for kind in ('knit', 'wool', 'oil', 'cuff'):
        hi, low = H.sleeve(J, G, kind), H.sleeve(J, G, kind, False); ul = low.data.uv_layers['src']; uv = np.empty(len(low.data.loops) * 2); ul.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); uv = (uv - uv.min(0)) / np.ptp(uv, 0) * .976 + .012; ul.data.foreach_set('uv', uv.ravel()); ul.name = 'atlas'; M = cloth(kind); hi.data.materials.clear(); hi.data.materials.append(M['mat']); write(TB.bake([hi], low, [M], size // 2, .006, .014), f'{out}/{kind}', 0., .7)
        nm, R = H.sleeve_weights(T.co_of(low.data), G); T.bind(low, ['Bip01 L ' + x for x in nm], R); low.name = f'Close_{kind}_L'; L.append(low); [bpy.data.objects.remove(o) for o in only()]
    L += [mirror(o) for o in list(L)]
    for o in L:
        o.data.name = o.name; o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get('m_' + o.name[6:-2]) or bpy.data.materials.new('m_' + o.name[6:-2])); o.modifiers.clear(); o.parent = arm; m = o.modifiers.new('a', 'ARMATURE'); m.object = arm; o.data.uv_layers[0].name = 'UVMap'; o.data.shade_smooth(); print('@@', o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), '三角形', flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=out + '/close.blend'); [o.select_set(True) for o in L + [arm]]
    bpy.ops.export_scene.fbx(filepath=out + '/close.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False, mesh_smooth_type='OFF', apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL'); open(out + '/ready', 'w').close()
