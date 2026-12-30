"""服の仕立て。体に着せて重力で落とし（Blender の布の計算）、しわのできた細かい形を作る。計算は腕を下ろした自然な姿勢で行い、結果を基準の姿勢（腕を斜めに開いた形）へ戻す。
  blender -b work/SurvivorM.blend --python tailor.py -- coat 出力.blend"""
import bpy, bmesh, math, os, sys, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector as V, Matrix, Quaternion
from mathutils.bvhtree import BVHTree
import outfit
B_ = 'Bip01 '

def rig(): return next(o for o in bpy.data.objects if o.type == 'ARMATURE')
def joints(arm): return {b.name[6:]: tuple(b.head_local) for b in arm.data.bones}

def body_of(arm, drop=('_n',)):
    """分かれている体の部品を1つに戻した、当たり判定用の体。"""
    P = [o for o in bpy.data.objects if o.type == 'MESH' and '_Body_' in o.name and not any(o.name.rsplit(d, 1)[-1].isdigit() and d in o.name for d in drop)]; bm = bmesh.new(); names = [g.name for g in P[0].vertex_groups]; O = bpy.data.objects.new('body', bpy.data.meshes.new('body')); bpy.context.scene.collection.objects.link(O); ix = {}
    for o in P:
        q = o.data.copy(); m = bmesh.new(); m.from_mesh(q); dl = m.verts.layers.deform.verify(); mp = {}
        out = bm.verts.layers.deform.verify()
        for v in m.verts:
            w = bm.verts.new(v.co); mp[v] = w
            for g, x in v[dl].items(): n = o.vertex_groups[g].name; w[out][ix.setdefault(n, len(ix))] = x
        for f in m.faces:
            try: bm.faces.new([mp[v] for v in f.verts])
            except ValueError: pass
        m.free()
    for n in sorted(ix, key=ix.get): O.vertex_groups.new(name=n)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.0002); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); [setattr(f, 'smooth', True) for f in bm.faces]; bm.to_mesh(O.data); bm.free(); O.data.materials.append(bpy.data.materials.new('body')); return O

def smooth_body(body, names, voxel=.011, soft=14):
    """襟や裾の段を消した、布を載せるための体。重みは元の体から写す。"""
    o = body.copy(); o.data = body.data.copy(); o.name = 'form'; bpy.context.scene.collection.objects.link(o); m = o.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel; m = o.modifiers.new('s', 'SMOOTH'); m.factor = .5; m.iterations = soft; bpy.context.view_layer.update(); q = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = q; o.vertex_groups.clear()
    bind(o, names, spread(co_of(body.data), weights_of(body, names), polys(body.data), co_of(q), edges(q), 4)); return o

def weights_of(o, names):
    W = np.zeros((len(o.data.vertices), len(names))); ix = {n: i for i, n in enumerate(names)}; gn = {g.index: g.name for g in o.vertex_groups}
    for v in o.data.vertices:
        for g in v.groups:
            if gn[g.group] in ix: W[v.index, ix[gn[g.group]]] = g.weight
    return W / np.maximum(W.sum(1, keepdims=True), 1e-9)

def co_of(m): c = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', c); return c.reshape(-1, 3)
def set_co(m, c): m.vertices.foreach_set('co', c.ravel()); m.update()

def pose(arm, turns):
    """turns: [(骨, 世界の軸, 角度)]。親から順に回す。"""
    for n, ax, deg in turns:
        p = arm.pose.bones[B_ + n]; p.rotation_mode = 'QUATERNION'; h = p.matrix.to_translation(); p.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, V(ax)) @ Matrix.Translation(-h) @ p.matrix; bpy.context.view_layer.update()

def relaxed(J):
    """腕を下ろし、ひじを軽く曲げた立ち姿。"""
    T = []
    for s, q in ((1, 'L'), (-1, 'R')):
        A, E = (np.array(J[f'{q} {k}']) for k in ('UpperArm', 'Forearm')); d = (E - A) / np.linalg.norm(E - A); now = math.degrees(math.atan2(abs(d[0]), -d[2])); T += [(f'{q} UpperArm', (0, 1, 0), s * (now - 13)), (f'{q} Forearm', (1, 0, 0), -24), (f'{q} Forearm', (0, 1, 0), s * 2)]
    return T

def key(arm, f):
    for p in arm.pose.bones: p.rotation_mode = 'QUATERNION'; p.keyframe_insert('rotation_quaternion', frame=f); p.keyframe_insert('location', frame=f)

def skin_mats(arm, names): return np.array([np.array(arm.pose.bones[n].matrix @ arm.data.bones[n].matrix_local.inverted()) for n in names])

def move(c, W, M, back=False):
    """重みで動かす。back は動いた後の形を元の姿勢へ戻す。"""
    A = np.einsum('vb,bij->vij', W, M); A = np.linalg.inv(A) if back else A; return np.einsum('vij,vj->vi', A[:, :3, :3], c) + A[:, :3, 3]

def spread(me_c, me_w, me_f, pts, smooth_e=None, it=0):
    """体の面から重みを補間して写し、布の上でならす。"""
    from mathutils.interpolate import poly_3d_calc
    tree = BVHTree.FromPolygons([V(p) for p in me_c], me_f); W = np.zeros((len(pts), me_w.shape[1]))
    for i, p in enumerate(pts):
        q, _, f, _ = tree.find_nearest(V(p)); F = me_f[f]; k = np.clip(poly_3d_calc([V(me_c[a]) for a in F], q), 0, None); W[i] = (me_w[F] * k[:, None]).sum(0)
    return blur(W, smooth_e, it)

def blur(W, e, it, k=.5):
    if e is None: return W
    deg = np.maximum(np.bincount(e.ravel(), minlength=len(W)), 1)[:, None]
    for _ in range(it): t = np.zeros_like(W); np.add.at(t, e[:, 0], W[e[:, 1]]); np.add.at(t, e[:, 1], W[e[:, 0]]); W = W * (1 - k) + k * t / deg
    return W

def edges(m): e = np.empty(len(m.edges) * 2, np.int64); m.edges.foreach_get('vertices', e); return e.reshape(-1, 2)
def polys(m): return [list(p.vertices) for p in m.polygons]

def drape(arm, body, cloth, turns, pin, grow=0., frames=70, settle=30, mass=.35, tension=30, bend=6., fric=12, gap=.004, quality=9, selfc=False, pressure=0, shear=.4, pattern=None):
    """体を動かしながら布を落とす。pin は点ごとの固定の強さ(0〜1)。grow は布の余り（0.06 で 6% 長い）。最後の形の座標を返す。"""
    sc = bpy.context.scene; sc.frame_start = 1; sc.frame_end = frames; [setattr(sc.gravity, a, g) for a, g in zip('xyz', (0, 0, -9.81))]
    for p in arm.pose.bones: p.matrix_basis = Matrix()
    bpy.context.view_layer.update(); key(arm, 1); pose(arm, turns); key(arm, settle)
    if not any(m.type == 'ARMATURE' for m in body.modifiers): m = body.modifiers.new('a', 'ARMATURE'); m.object = arm
    c = body.modifiers.new('c', 'COLLISION'); body.collision.thickness_outer = .006; body.collision.thickness_inner = .03; body.collision.cloth_friction = fric; body.collision.damping = .5
    if pattern is not None:                                                   # 型紙：計算を始める形より丈の長い布として扱う
        cloth.shape_key_add(name='Basis'); sk = cloth.shape_key_add(name='pattern'); sk.data.foreach_set('co', pattern.ravel()); sk.value = 0
    g = cloth.vertex_groups.new(name='pin'); [g.add([i], float(w), 'REPLACE') for i, w in enumerate(pin) if w > 0]
    a = cloth.modifiers.new('a', 'ARMATURE'); a.object = arm; m = cloth.modifiers.new('cloth', 'CLOTH'); s = m.settings; s.quality = quality; s.mass = mass; s.air_damping = 1.; s.tension_stiffness = s.compression_stiffness = tension; s.shear_stiffness = tension * shear; s.bending_model = 'ANGULAR'; s.bending_stiffness = bend; s.tension_damping = s.compression_damping = 12; s.shear_damping = 8; s.bending_damping = 1.; s.vertex_group_mass = 'pin'; s.pin_stiffness = 1.; s.shrink_min = -grow
    if pattern is not None: s.rest_shape_key = cloth.data.shape_keys.key_blocks['pattern']
    if pressure: s.use_pressure = True; s.uniform_pressure_force = pressure
    k = m.collision_settings; k.distance_min = gap; k.collision_quality = 5; k.use_self_collision = selfc; k.self_distance_min = .003; k.self_friction = 5; m.point_cache.frame_start = 1; m.point_cache.frame_end = frames; t0 = time.time()
    for f in range(1, frames + 1):
        sc.frame_set(f)
        if f % 10 == 0: print('@@ 布', f, round(time.time() - t0, 1), '秒', flush=True)
    ev = cloth.evaluated_get(bpy.context.evaluated_depsgraph_get()); return co_of(ev.data).copy()

def shell(me, J, gap, hem, sleeve=(.016, .020), voxel=.0085, cuff=1.0, hull=.65, loose=1., closed=False):
    """体を包む胴と袖の筒を溶かし合わせ、裾・袖口・首を開けた細かい面。"""
    T = outfit.trunk_rows(me, J, None, gap, hem, hull, loose); P, nr, ncy, ax, cy, zn, sh, el, wr = (T[k] for k in ('P', 'nr', 'ncy', 'ax', 'cy', 'zn', 'sh', 'el', 'wr')); arms = []; axis = {}; low = [[p + V((0, 0, -.035)) for p in P[0]]]
    for s in (1, -1):
        A, E, W = (V((q[0] * s, q[1], q[2])) for q in (sh, el, wr)); d0 = (E - A).normalized(); st = A - d0 * .050; path = [(st + (E - st) * t, d0) for t in np.linspace(0, 1, 9)] + [(E + (W - E) * t, (W - E).normalized()) for t in np.linspace(.14, 1.14, 9)]; NS = 24
        arm_ = outfit.surface(me, None, lambda w, m, q='L' if s > 0 else 'R': sum(x for n, x in w.items() if q + ' ' in n and any(k in n for k in ('UpperArm', 'Forearm', 'Hand', 'Finger'))) > .35); RR = []; FR = []
        for i, (c, d) in enumerate(path):
            if 0 < i < len(path) - 1: d = (path[i + 1][0] - path[i - 1][0]).normalized()
            u = d.cross(V((0, 1, 0))).normalized(); v = u.cross(d).normalized(); FR.append((c, u, v)); RR.append([min(outfit.cast([arm_], c, (u * math.cos(a) + v * math.sin(a)).normalized(), .16) or 0, .092) for a in np.arange(NS) / NS * math.tau])
        RR = np.array(RR); cut = len(path) - 3; RR[cut:] = RR[cut - 1]; RR[RR < .02] = np.nan; med = np.nanmedian(RR, 1); med = np.where(np.isnan(med), np.nanmedian(med), med); RR = np.where(np.isnan(RR), med[:, None], RR); RR = outfit.ring_smooth(RR, 3)
        for _ in range(3): RR[1:-1] = (RR[:-2] + 2 * RR[1:-1] + RR[2:]) / 4
        RR = np.maximum(RR, RR.mean(1, keepdims=True) * .92) + np.linspace(*sleeve, len(RR))[:, None]; RR[0] *= .80; RR[1] *= .92; arms.append([[c + (u * math.cos(a) + v * math.sin(a)) * RR[i][j] for j, a in enumerate(np.arange(NS) / NS * math.tau)] for i, (c, u, v) in enumerate(FR)]); axis[s] = (A, E, W, d0)
    near = lambda p: max(0., 1 - max(0., min((V(p) - (axis[s][0] + axis[s][3] * .012)).length for s in (1, -1)) - .055) / .075); m = outfit.melt([low + P] + arms, voxel, 10 ** 7, near); bm = bmesh.new(); bm.from_mesh(m); bpy.data.meshes.remove(m)
    if closed: bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); O = bpy.data.objects.new('form', bpy.data.meshes.new('form')); bpy.context.scene.collection.objects.link(O); bm.to_mesh(O.data); bm.free(); return O, T
    def cut_(co, no, F):
        F = [f for f in bm.faces if F(f.calc_center_median())]
        for v in {v for f in F for v in f.verts}:
            d = (v.co - co).dot(no)
            if abs(d) < voxel * .55: v.co -= no * d
        bmesh.ops.bisect_plane(bm, geom=F + list({e for f in F for e in f.edges}) + list({v for f in F for v in f.verts}), dist=1e-4, plane_co=co, plane_no=no)
    cut_(V((0, 0, hem)), V((0, 0, 1)), lambda c: c.z < hem + .06 and abs(c.x) < .30); gone = [f for f in bm.faces if f.calc_center_median().z < hem and abs(f.calc_center_median().x) < .30]
    for s in (1, -1): A, E, W, _ = axis[s]; d = (W - E).normalized(); co = E + (W - E) * cuff; cut_(co, d, lambda c: (c - co).length < .13); gone += [f for f in bm.faces if (f.calc_center_median() - co).dot(d) > 0 and (f.calc_center_median() - co).length < .2]
    gone += [f for f in bm.faces if math.hypot(f.calc_center_median().x, f.calc_center_median().y - ncy) < nr * .97 and f.calc_center_median().z > zn - .055 and f.normal.z > .5]; bmesh.ops.delete(bm, geom=list(set(gone)), context='FACES'); bmesh.ops.dissolve_degenerate(bm, dist=voxel * .12, edges=bm.edges[:]); [setattr(f, 'smooth', True) for f in bm.faces]; bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    O = bpy.data.objects.new('cloth', bpy.data.meshes.new('cloth')); bpy.context.scene.collection.objects.link(O); bm.to_mesh(O.data); bm.free(); return O, dict(T, axis=axis, hem=hem)

def legs(me, J, slim, gap, waist, foot, voxel, closed=False, shoe=.22):
    """腰と両脚の筒を溶かし合わせた形。slim は元のズボンの太さに掛ける割合、gap は布の余裕。"""
    pel = J['Pelvis']; torso = outfit.surface(me, None, lambda w, m: sum(x for n, x in w.items() if any(k in n for k in ('Pelvis', 'Thigh', 'Spine'))) > .5 and sum(x for n, x in w.items() if any(k in n for k in ('Hand', 'Finger', 'Forearm'))) < .1); NS = 32; ang = np.arange(NS) / NS * math.tau; D = [V((math.sin(t), math.cos(t), 0)) for t in ang]; tubes = []
    hip = []
    for z in np.linspace(waist, pel[2] - .045, 8):
        C = V((0, pel[1], z)); R = np.array([outfit.cast([torso], C, d, .4) or .12 for d in D]); R = outfit.ring_smooth(R[None], 4)[0]; hip.append([C + d * (R[i] - (.014 if closed else 0) + gap) for i, d in enumerate(D)])
    tubes.append(hip[::-1])
    for s in (1, -1):
        q = 'L' if s > 0 else 'R'; leg = outfit.surface(me, None, lambda w, m, q=q: sum(x for n, x in w.items() if q + ' ' in n and any(k in n for k in ('Thigh', 'Calf', 'Foot'))) > .5); H, K, F = (V((J['L ' + k][0] * s, J['L ' + k][1], J['L ' + k][2])) for k in ('Thigh', 'Calf', 'Foot')); rows = []; RR = []; CC = []
        for z in np.linspace(pel[2] - .02, foot, 26):
            t = (z - K.z) / (H.z - K.z) if z > K.z else (z - F.z) / (K.z - F.z); c = K.lerp(H, t) if z > K.z else F.lerp(K, max(t, -.4)); c = V((c.x, c.y, z)); CC.append(c); RR.append([outfit.cast([leg], c, d, .2) or np.nan for d in D])
        RR = np.array(RR); med = np.nanmedian(RR, 1); med = np.where(np.isnan(med), np.nanmedian(med), med); RR = np.where(np.isnan(RR), med[:, None], RR); RR = np.minimum(RR, np.median(RR, 1, keepdims=True) * 1.25); RR = outfit.ring_smooth(RR, 5)
        for _ in range(4): RR[1:-1] = (RR[:-2] + 2 * RR[1:-1] + RR[2:]) / 4
        for i, c in enumerate(CC): k = slim(c.z) if callable(slim) else slim; k *= 1 + (shoe * float(np.clip((.105 - c.z) / .05, 0, 1)) if closed else 0); rows.append([V((max(p.x * s, .006) * s, p.y, p.z)) if c.z < pel[2] - .09 else p for p in [c + d * (RR[i][j] * k + gap) for j, d in enumerate(D)]])
        tubes.append(rows[::-1])
    crotch = V((0, pel[1], pel[2] - .09)); m = outfit.melt(tubes, voxel, 10 ** 7, lambda p: max(0., 1 - (V(p) - crotch).length / .20)); bm = bmesh.new(); bm.from_mesh(m); bpy.data.meshes.remove(m); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if not closed:
        for z, up in ((waist - .012, True), (foot + .012, False)):
            for v in bm.verts:
                if abs(v.co.z - z) < voxel * .5: v.co.z = z
            bmesh.ops.bisect_plane(bm, geom=bm.faces[:] + bm.edges[:] + bm.verts[:], dist=1e-4, plane_co=V((0, 0, z)), plane_no=V((0, 0, 1)), clear_outer=up, clear_inner=not up)
        bmesh.ops.dissolve_degenerate(bm, dist=voxel * .12, edges=bm.edges[:])
    [setattr(f, 'smooth', True) for f in bm.faces]; O = bpy.data.objects.new('form' if closed else 'cloth', bpy.data.meshes.new('legs')); bpy.context.scene.collection.objects.link(O); bm.to_mesh(O.data); bm.free(); return O

def bind(cloth, names, W):
    for n in names: cloth.vertex_groups.get(n) or cloth.vertex_groups.new(name=n)
    for j, n in enumerate(names):
        g = cloth.vertex_groups[n]
        for i in np.where(W[:, j] > .002)[0]: g.add([int(i)], float(W[i, j]), 'REPLACE')

def rest(arm):
    arm.animation_data_clear()
    for p in arm.pose.bones: p.matrix_basis = Matrix()
    bpy.context.view_layer.update()

if __name__ == '__main__':
    what, out = sys.argv[sys.argv.index('--') + 1:][:2]; arm = rig(); J = joints(arm); body = body_of(arm); names = [g.name for g in body.vertex_groups]
    if what == 'coat':
        a_ = dict(x.split('=') for x in sys.argv[sys.argv.index('--') + 3:]); G = lambda k, d: float(a_.get(k, d)); form, _ = shell(body, J, .002, J['Pelvis'][2] - .30, (.001, .001), voxel=.010, hull=.35, loose=0., closed=True); bind(form, names, spread(co_of(body.data), weights_of(body, names), polys(body.data), co_of(form.data), edges(form.data), 6)); C, T = shell(body, J, G('gap', .022), J['Pelvis'][2] - .125, (.020, .024), voxel=G('voxel', .014)); print('@@ 布の点', len(C.data.vertices), flush=True); e = edges(C.data); c0 = co_of(C.data); Wb = weights_of(body, names); W = spread(co_of(body.data), Wb, polys(body.data), c0, e, 14); bind(C, names, W)
        nk = np.hypot(c0[:, 0], c0[:, 1] - T['ncy']); pin = np.clip(1 - (nk - T['nr']) / .030, 0, 1) * (c0[:, 2] > T['zn'] - .07); x = drape(arm, form, C, relaxed(J), pin, grow=G('grow', .012), bend=G('bend', 40), mass=G('mass', .5), tension=G('tension', 40), frames=int(G('frames', 80)), quality=int(G('q', 10))); M = skin_mats(arm, names); b = move(x, W, M, True)
        posed = C.copy(); posed.data = C.data.copy(); posed.modifiers.clear(); posed.name = 'posed'; bpy.context.scene.collection.objects.link(posed); set_co(posed.data, x); C.modifiers.clear(); pit = np.min([np.linalg.norm(c0 - (np.array(J[q + ' UpperArm']) + [(.045 if q == 'L' else -.045), 0, -.085]), axis=1) for q in 'LR'], 0); k = np.clip(1 - (pit - .055) / .075, 0, 1)[:, None]; d = b - c0; b = c0 + d * (1 - k) + blur(d, e, 60, .8) * k      # 脇の下の潰れをならす
        set_co(C.data, b); C.name = 'bindshape'; at = C.data.attributes.new('flat', 'FLOAT_VECTOR', 'POINT'); at.data.foreach_set('vector', c0.astype(np.float32).ravel()); pb = body.copy(); pb.data = body.data.copy(); pb.modifiers.clear(); pb.name = 'posedbody'; bpy.context.scene.collection.objects.link(pb); set_co(pb.data, move(co_of(body.data), Wb, M)); rest(arm)
    if what == 'trousers':
        a_ = dict(x.split('=') for x in sys.argv[sys.argv.index('--') + 3:]); G = lambda k, d: float(a_.get(k, d)); wz = J['Pelvis'][2] + .085; vx = G('voxel', .012)
        form = legs(body, J, .80, 0, wz + .03, .045, .010, True); C = legs(body, J, lambda z: .97 if z > J['L Calf'][2] else .93, .006, wz, .022, vx); Wb = weights_of(body, names); bc, bp = co_of(body.data), polys(body.data); bind(form, names, spread(bc, Wb, bp, co_of(form.data), edges(form.data), 6)); c0 = co_of(C.data); W = spread(bc, Wb, bp, c0, edges(C.data), 12); bind(C, names, W); print('@@ 布の点', len(c0), flush=True)
        pin = np.clip((c0[:, 2] - (wz - .050)) / .06, 0, 1); kz = J['L Calf'][2]; pat = c0.copy(); z = pat[:, 2]; low = np.clip(kz + .10 - z, 0, None); pat[:, 2] = z - low * G('long', .07) - np.clip(.20 - z, 0, None) * G('hem', .16)
        turns = [('L Thigh', (1, 0, 0), -16), ('R Thigh', (1, 0, 0), -9), ('L Calf', (1, 0, 0), 30), ('R Calf', (1, 0, 0), 20)]; x = drape(arm, form, C, turns, pin, grow=G('grow', .035), bend=G('bend', 10), mass=G('mass', .35), tension=G('tension', 35), frames=int(G('frames', 80)), quality=10, pattern=pat); M = skin_mats(arm, names); b = move(x, W, M, True)
        C.shape_key_clear(); posed = C.copy(); posed.data = C.data.copy(); posed.modifiers.clear(); posed.name = 'posed'; bpy.context.scene.collection.objects.link(posed); set_co(posed.data, x); C.modifiers.clear(); set_co(C.data, b); C.name = 'bindshape'; rest(arm)
    bpy.ops.wm.save_as_mainfile(filepath=out)
