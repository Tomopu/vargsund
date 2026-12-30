"""細かい服（コレクション high）から、ゲーム用の軽い形を作って画像へ焼く。
  blender -b high.blend --python tailor_bake.py -- 種類(wool) 出力の頭 画像の大きさ 三角形"""
import bpy, bmesh, math, os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector as V
import tailor as T, uvpack
from bpy_extras import mesh_utils

def tris(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
def reduce(src, n, name):
    o = src.copy(); o.data = src.data.copy(); o.name = name; bpy.context.scene.collection.objects.link(o)
    if tris(o) > n:
        m = o.modifiers.new('d', 'DECIMATE'); m.ratio = n / tris(o); m.use_collapse_triangulate = True; bpy.context.view_layer.update(); q = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = q
    return o

def unfold(o, A, E, W, off):
    """身頃と袖を、前・後ろ・袖の上下に切り分けて平らに開き、実寸にそろえる。"""
    d = o.data; dA, dE = (E - A).normalized(), (W - E).normalized(); lab = []
    for f in d.polygons:
        c = f.center; s = 1 if c.x > 0 else -1; m = V((c.x * s, c.y, c.z)); al = (m - A).dot(dA); arm = al > .010 and m.x > A.x - .01 and ((m - A) - dA * al).length < (.13 if al < .2 else .2); t = (m - E).dot(dE); ax = (E if t > 0 else A) + (dE * t if t > 0 else dA * al); lab.append((2 if c.x > 0 else 4) + (m.y > ax.y) if arm else int(c.y > A.y))
    by = {}; [by.setdefault(e, []).append(f.index) for f in d.polygons for e in f.edge_keys]; nb = [[] for _ in lab]; [(nb[q[0]].append(q[1]), nb[q[1]].append(q[0])) for q in by.values() if len(q) == 2]
    for _ in range(6): lab = [max(set(q), key=q.count) if (q := [lab[j] for j in nb[i]] + [lab[i]]) and q.count(lab[i]) < 2 else lab[i] for i in range(len(lab))]      # 飛び地をならす
    cut = {e for e, q in by.items() if len(q) == 2 and lab[q[0]] != lab[q[1]]}
    for e in d.edges: e.use_seam = tuple(sorted(e.vertices)) in cut
    for x in bpy.data.objects: x.select_set(x == o)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=.001); bpy.ops.object.mode_set(mode='OBJECT'); u = np.empty(len(d.loops) * 2); d.uv_layers['src'].data.foreach_get('uv', u); u = u.reshape(-1, 2); x = 0.
    for I in mesh_utils.mesh_linked_uv_islands(d):
        ls = [l for f in I for l in d.polygons[f].loop_indices]; q = np.array([u[list(d.polygons[f].loop_indices)] for f in I]); e1, e2 = q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]; flat = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]).sum() / 2; k = math.sqrt(sum(d.polygons[f].area for f in I) / max(flat, 1e-12)); v = (u[ls] - u[ls].min(0)) * k; u[ls] = v + (off + x, 0); x += v[:, 0].max() + .05; print('@@ 開いた面', len(I), '倍率', round(k, 3), flush=True)
    d.uv_layers['src'].data.foreach_set('uv', u.ravel())

def lowpoly(H, J, budget):
    """身頃と袖は計算の形から、付属の布は高い形から減らして作る。画像の座標は、胴は背の中心、袖は腕の下で切り開く。"""
    share = {'cloth_hi': .62, 'collar': .16, 'placket': .055, 'lapel': .035, 'flap': .02, 'welt': .012, 'button': .0120, 'cap': .02}; L = []; A, E, W = (V(J['L ' + k]) for k in ('UpperArm', 'Forearm', 'Hand')); cy = J['Spine2'][1] * .5; off = 0.
    for h in H:
        kind = h.name.split('.')[0]; src = bpy.data.objects['bindshape_low'] if kind == 'cloth_hi' else h; src = bpy.data.objects.get(h.name + '_low', src); o = reduce(src, 10 ** 9 if src.name == h.name + '_low' else int(budget * share.get(kind, .02)), 'low_' + h.name); d = o.data; off += 6
        bm = bmesh.new(); bm.from_mesh(d)
        if kind == 'cloth_hi':                                                # 裾・袖口・首は内側へ折り返して厚みを見せる
            bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.normal_update(); N = {v: v.normal.copy() for v in bm.verts}; ex = bmesh.ops.extrude_edge_only(bm, edges=[e for e in bm.edges if e.is_boundary])['geom']; new = [x for x in ex if isinstance(x, bmesh.types.BMVert)]; fold = set(new)
            for v in new:
                o_ = min((e.other_vert(v) for e in v.link_edges if e.other_vert(v) in N), key=lambda w: (w.co - v.co).length); s = 1 if v.co.x > 0 else -1; up = V((0, 0, 1)) if abs(v.co.x) < .3 and v.co.z < 1.2 else V((0, 0, -1)) if abs(v.co.x) < .3 else (V((E.x * s, E.y, E.z)) - V((W.x * s, W.y, W.z))).normalized(); v.co += -N[o_] * .009 + up * .026
        else: fold = set(); bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
        [bm.loops.layers.uv.remove(u) for u in list(bm.loops.layers.uv)]; ul = bm.loops.layers.uv.new('src'); dA, dE = (E - A).normalized(), (W - E).normalized(); bm.normal_update()
        if kind == 'collar':                                                  # 型紙の座標のまま開く：表・裏・厚みの面を、重ならない所へ
            gu, gv = list(src['gu']), list(src['gv']); n_ = len(gu); assert len(bm.verts) == n_ * 2, (len(bm.verts), n_); bm.verts.index_update()
            for f in bm.faces:
                f.smooth = True; I = [v.index for v in f.verts]; U = [gu[i % n_] for i in I]; W_ = [gv[i % n_] for i in I]; side = {i >= n_ for i in I}
                if len(side) == 1: q = [(a, b + (.25 if True in side else 0)) for a, b in zip(U, W_)]
                elif max(U) - min(U) < 1e-6: q = [(b + (.3 if U[0] > .01 else 0), .50 + (.006 if i >= n_ else 0)) for b, i in zip(W_, I)]
                else: q = [(a, .53 + (.02 if W_[0] > .01 else 0) + (.006 if i >= n_ else 0)) for a, i in zip(U, I)]
                for l, x in zip(f.loops, q): l[ul].uv = (off + x[0], x[1])
        for f in (bm.faces if kind != 'collar' else ()):
            f.smooth = True; c = f.calc_center_median(); s = 1 if c.x > 0 else -1; m = lambda p: V((p.x * s, p.y, p.z)); al = (m(c) - A).dot(dA); arm = kind == 'cloth_hi' and al > .010 and m(c).x > A.x - .01 and ((m(c) - A) - dA * al).length < (.13 if al < .2 else .2); Q = []
            for l in f.loops:
                p = m(l.vert.co)
                if arm:
                    t = (p - E).dot(dE); d_ = dE if t > 0 else dA; u = d_.cross(V((0, 1, 0))).normalized(); w = p - (E if t > 0 else A); a = math.atan2(w.dot(V((0, 1, 0))), w.dot(u)); Q.append([a * .075, ((E - A).length + t if t > 0 else (p - A).dot(dA)) + (.05 if l.vert in fold else 0), .075])
                elif kind == 'collar': q = l.vert.co; Q.append([math.atan2(q.x, -(q.y - J['Neck'][1])) * .10, (q.xy - V(J['Neck']).xy).length * 1.0 + (0 if f.normal.dot(V((q.x, q.y - J['Neck'][1], .02))) > 0 else .3), .10])
                elif kind == 'cloth_hi' and f.normal.z > .50 and c.z > A.z - .06: q = l.vert.co; Q.append([q.x + 14 + 2 * s, q.y, 0])      # 肩の上：縦の軸に巻くとつぶれるので、真上から
                elif kind == 'cloth_hi': q = l.vert.co; Q.append([math.atan2(q.x, q.y - cy) * .175, q.z - (.05 if l.vert in fold else 0), .175])
                else: q = l.vert.co; Q.append([q.x + (9 if f.normal.y > .2 else 0), q.z, 0])
            if Q[0][2]:
                lo = min(q[0] for q in Q)
                for q in Q:
                    if q[0] - lo > math.pi * q[2]: q[0] -= math.tau * q[2]
            for l, q in zip(f.loops, Q): l[ul].uv = (off + q[0] + (3 * s if arm else 0), q[1])
        bm.to_mesh(d); bm.free(); kind == 'cloth_hi' and unfold(o, A, E, W, off); d.materials.clear(); L.append(o)
    for o in bpy.data.objects: o.select_set(o in L)
    bpy.context.view_layer.objects.active = L[0]; bpy.ops.object.join(); o = L[0]; o.name = 'low'; d = o.data; d.shade_smooth(); print('@@ 軽い形', tris(o), '三角形', flush=True)
    isl = mesh_utils.mesh_linked_uv_islands(d); uv = np.empty(len(d.loops) * 2); d.uv_layers['src'].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); G = []
    for I in isl:
        ls = [l for f in I for l in d.polygons[f].loop_indices]; at = {l: i for i, l in enumerate(ls)}; G.append((ls, uv[ls].copy() - uv[ls].min(0), np.array([[at[l] for l in d.polygons[f].loop_indices] for f in I])))
    big = max(range(len(G)), key=lambda i: len(G[i][2])); keep = [g for g in G if len(g[2]) > 2 or np.ptp(g[1], 0).max() > .004]; P, use, _ = uvpack.pack(keep); out = np.zeros_like(uv)
    for (ls, _, _), q in zip(keep, P): out[ls] = q
    d.uv_layers['src'].data.foreach_set('uv', out.ravel()); d.uv_layers['src'].name = 'atlas'; print('@@ 部品', len(G), '使用率', round(use, 3), flush=True); return o

def wool(kind, J, hem):
    """紺の毛織り。毛羽と織り目、縫い目と縁の擦れ、肩の日焼け、裾の泥、毛玉。"""
    m = bpy.data.materials.new('wool_' + kind); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N = lambda t, **k: (lambda n: ([setattr(n, a, b) for a, b in k.items()], n)[1])(nt.nodes.new(t)); lk = nt.links.new; geo = N('ShaderNodeNewGeometry'); pos = geo.outputs['Position']; xyz = N('ShaderNodeSeparateXYZ'); lk(pos, xyz.inputs[0]); X, Y, Z = xyz.outputs
    def put(v, s): lk(v, s) if isinstance(v, bpy.types.NodeSocket) else setattr(s, 'default_value', v)
    def M(op, a, b=0., c=None): n = N('ShaderNodeMath', operation=op); put(a, n.inputs[0]); put(b, n.inputs[1]); c is not None and put(c, n.inputs[2]); return n.outputs[0]
    def noise(sc, det=3., rough=.5, dist=0., vec=None, off=0.): n = N('ShaderNodeTexNoise'); mp = N('ShaderNodeVectorMath', operation='ADD'); lk(vec or pos, mp.inputs[0]); mp.inputs[1].default_value = (off, off * .7, off * 1.3); lk(mp.outputs[0], n.inputs['Vector']); n.inputs['Scale'].default_value = sc; n.inputs['Detail'].default_value = det; n.inputs['Roughness'].default_value = rough; n.inputs['Distortion'].default_value = dist; return n.outputs[0]
    def ramp(v, a, b, lo=0., hi=1.): n = N('ShaderNodeMapRange', interpolation_type='SMOOTHSTEP'); put(v, n.inputs[0]); [setattr(n.inputs[i + 1], 'default_value', x) for i, x in enumerate((a, b, lo, hi))]; return n.outputs[0]
    def mix(f, a, b, mode='MIX'):
        n = N('ShaderNodeMix', data_type='RGBA', blend_type=mode); put(f, n.inputs[0]); [put(v if isinstance(v, bpy.types.NodeSocket) else (*v, 1.), n.inputs[i]) for i, v in ((6, a), (7, b))]; return n.outputs[2]
    pt = geo.outputs['Pointiness']; convex = ramp(pt, .505, .56); deep = ramp(pt, .495, .44); big, mid, fz, fine = noise(3.2, 4, .55, .6), noise(14, 5, .6, .4, off=3), noise(340, 3, .75, off=5), noise(900, 2, .7, off=8)
    if kind == 'button': col = mix(ramp(mid, .35, .7), (.030, .017, .009), (.075, .042, .020)); col = mix(M('MULTIPLY', convex, .5), col, (.16, .10, .055)); rough = ramp(noise(120, 3), .3, .7, .26, .44); height = M('MULTIPLY', noise(90, 3), .0002)
    else:
        col = mix(ramp(big, .32, .68), (.0125, .0185, .0290), (.0210, .0290, .0430)); col = mix(M('MULTIPLY', ramp(mid, .42, .72), .55), col, (.0290, .0370, .0500))            # 色むら
        col = mix(M('MULTIPLY', ramp(fz, .52, .74), .60), col, (.085, .100, .122)); col = mix(M('MULTIPLY', ramp(fine, .55, .8), .30), col, (.004, .006, .010))                      # 明るい毛と影
        col = mix(M('MULTIPLY', ramp(noise(1500, 1, off=11), .70, .80), .22), col, (.19, .17, .14)); wear = M('MULTIPLY', convex, ramp(noise(26, 5, .65, off=13), .34, .62)); col = mix(M('MULTIPLY', wear, .62), col, (.070, .078, .090)); col = mix(M('MULTIPLY', deep, .72), col, (.0045, .0062, .0100))     # 縁の擦れと縫い目の影
        fade = M('MULTIPLY', ramp(geo.outputs['Normal'] if False else Z, J['L UpperArm'][2] - .06, J['L UpperArm'][2] + .05), ramp(mid, .3, .7, .3, 1.)); col = mix(M('MULTIPLY', fade, .30), col, (.060, .064, .070))
        el = V(J['L Forearm']); ax = M('ABSOLUTE', X); de = N('ShaderNodeVectorMath', operation='DISTANCE'); cb = N('ShaderNodeCombineXYZ'); lk(ax, cb.inputs[0]); lk(Y, cb.inputs[1]); lk(Z, cb.inputs[2]); lk(cb.outputs[0], de.inputs[0]); de.inputs[1].default_value = (el.x, el.y + .06, el.z); rub = M('MULTIPLY', ramp(de.outputs['Value'], .035, .105, 1., 0.), ramp(noise(38, 5, .7, off=17), .36, .62)); col = mix(M('MULTIPLY', rub, .50), col, (.075, .080, .088))
        d_ = noise(7, 6, .62, .5, off=21); mud = M('MULTIPLY', ramp(M('ADD', Z, M('MULTIPLY', d_, -.26)), hem - .13, hem + .06, 1., 0.), ramp(noise(60, 5, .7, off=23), .28, .60)); col = mix(M('MULTIPLY', mud, .62), col, (.075, .058, .040)); spots = M('MULTIPLY', ramp(noise(19, 6, .7, 1.5, off=31), .63, .70), .5); col = mix(spots, col, mix(1., col, (.45, .42, .38), 'MULTIPLY'))
        rough = M('ADD', ramp(fz, .3, .7, .84, .98), M('MULTIPLY', M('ADD', wear, rub), -.12)); pill = ramp(noise(210, 1, off=41), .70, .78); height = M('ADD', M('ADD', M('MULTIPLY', fz, .00045), M('MULTIPLY', fine, .00018)), M('MULTIPLY', M('MULTIPLY', pill, ramp(mid, .45, .65)), .0006))
    b = N('ShaderNodeBsdfPrincipled'); put(col, b.inputs['Base Color']); put(rough, b.inputs['Roughness']); bp = N('ShaderNodeBump'); bp.inputs['Distance'].default_value = 1.; bp.inputs['Strength'].default_value = .9; put(height, bp.inputs['Height']); lk(bp.outputs[0], b.inputs['Normal']); em, out = N('ShaderNodeEmission'), N('ShaderNodeOutputMaterial'); lk(b.outputs[0], out.inputs[0]); return dict(mat=m, nt=nt, bsdf=b, em=em, out=out, color=col, rough=rough)
LOOKS = {'wool': wool}

def bake(H, low, mats, size, cage=.016, far=.045):
    import build_characters as B
    s = bpy.context.scene; s.render.engine = 'CYCLES'; B.gpu(s); s.cycles.use_denoising = False; s.world = s.world or bpy.data.worlds.new('w'); s.world.light_settings.distance = .12; bk = s.render.bake; bk.use_selected_to_active = True; bk.use_clear = True; bk.margin = 12; bk.cage_extrusion = cage; bk.max_ray_distance = far
    m = bpy.data.materials.new('target'); m.use_nodes = True; t = m.node_tree.nodes.new('ShaderNodeTexImage'); m.node_tree.nodes.active = t; low.data.materials.clear(); low.data.materials.append(m); [o.select_set(o in H or o == low) for o in bpy.data.objects]; bpy.context.view_layer.objects.active = low; R = {}
    for o in bpy.data.objects: o.hide_render = not (o in H or o == low)
    for k in ('normal', 'ao', 'color', 'rough'):
        im = bpy.data.images.new('b_' + k, size, size, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; t.image = im; s.cycles.samples = {'normal': 16, 'ao': 48, 'color': 8, 'rough': 4}[k]
        for M in mats:
            if k in ('normal', 'ao'): M['nt'].links.new(M['bsdf'].outputs[0], M['out'].inputs[0])
            else: M['nt'].links.new(M[k], M['em'].inputs[0]); M['nt'].links.new(M['em'].outputs[0], M['out'].inputs[0])
        bpy.ops.object.bake(type={'normal': 'NORMAL', 'ao': 'AO'}.get(k, 'EMIT'), margin=12); a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); R[k] = a.reshape(size, size, 4)[..., :3].copy(); print('@@ 焼き', k, flush=True)
    return R

def fill(R, reach=96):
    """焼く相手が見つからない画素と、裏地を拾って凹凸が裏を向いた画素（光が当たらず黒く見える）を、隣の布の値で外から順に埋める。"""
    ok = (R['color'].sum(2) > 1e-6) & (R['normal'][..., 2] > .62); n0 = int((~ok).sum())
    for _ in range(reach):
        if ok.all(): break
        w = np.zeros(ok.shape, np.float32); acc = {k: np.zeros_like(v) for k, v in R.items()}
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            m = np.roll(ok, (dy, dx), (0, 1)); w += m
            for k in R: acc[k] += np.roll(R[k], (dy, dx), (0, 1)) * m[..., None]
        new = ~ok & (w > 0)
        for k in R: R[k][new] = acc[k][new] / w[new][:, None]
        ok |= new
    n = R['normal'] * 2 - 1; R['normal'] = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6) * .5 + .5; print('@@ 埋めた画素', n0, '残り', int((~ok).sum()), flush=True); return R

if __name__ == '__main__':
    look, out, size, budget = sys.argv[sys.argv.index('--') + 1:][:4]; size, budget = int(size), int(budget); arm = T.rig(); J = T.joints(arm); H = [o for o in bpy.data.collections['high'].objects if not o.name.endswith('_low')]; hem = min(v.co.z for v in bpy.data.objects['bindshape_low'].data.vertices); low = lowpoly(H, J, budget); mats = {}
    for o in H:
        k = 'button' if o.name.startswith('button') else 'cloth'
        if k not in mats: mats[k] = LOOKS[look](k, J, hem)
        o.data.materials.clear(); o.data.materials.append(mats[k]['mat'])
    R = fill(bake(H, low, list(mats.values()), size)); import build_characters as B; ao = np.clip(.30 + .76 * R['ao'][..., 0], 0, 1); one = np.ones_like(ao)
    B.save(np.dstack([B.srgb(R['color'] * (.55 + .45 * ao)[..., None]), one]), out + '_Albedo.png'); B.save(R['normal'], out + '_Normal.png', True); B.save(np.dstack([one * 0, ao, one * 0, 1 - R['rough'][..., 0]]), out + '_Mask.png', True)
    [bpy.data.objects.remove(o) for o in list(bpy.data.objects) if o not in (low, arm)]; bpy.ops.wm.save_as_mainfile(filepath=out + '.blend')
