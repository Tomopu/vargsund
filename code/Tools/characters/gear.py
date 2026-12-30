"""主人公の手袋・ズボン・靴。体の手・脚・靴の面を写して別の布や革に置き換え、下の面は消す。骨の重みが体と同じなので、動かしても下から突き抜けない。
画像は Legs（ズボン2種）と Feet（手袋・長靴・短靴）の2組。"""
import bpy, bmesh, math, numpy as np
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
from mathutils.geometry import intersect_point_line
from mathutils.interpolate import poly_3d_calc
from bpy_extras import mesh_utils
import outfit
from outfit import BIT, COATS, attr, patch, grid, cast, solid

TROUSERS, FOOT = BIT['thick_trousers'] | BIT['worn_trousers'], BIT['rubber_boots'] | BIT['worn_shoes']
SHEET = {'thick_trousers': 'Legs', 'worn_trousers': 'Legs', 'work_gloves': 'Feet', 'rubber_boots': 'Feet', 'worn_shoes': 'Feet'}
CLOTH = {'legs_thick': ((.300, .312, .280), .42, .03), 'legs_worn': ((.400, .462, .545), .95, .05)}          # 色、元の布の濃淡をどれだけ残すか、つや
outfit.LOOK.update({
    'patchgreen': dict(shell_kind='patch', shell_rgb=((.038, .046, .036), (.052, .062, .049)), shell_rough=(.86, .95)),
    'patchbrown': dict(shell_kind='patch', shell_rgb=((.190, .108, .048), (.255, .150, .070)), shell_rough=(.84, .94)),
    'patchdark': dict(shell_kind='patch', shell_rgb=((.014, .015, .020), (.022, .024, .031)), shell_rough=(.86, .95)),
    'glove': dict(shell_kind='leather', shell_rgb=((.235, .128, .046), (.330, .190, .078)), shell_rough=(.50, .72)),
    'cuff': dict(shell_kind='twill', shell_rgb=((.019, .032, .052), (.030, .047, .072)), shell_rough=(.86, .95)),
    'seam': dict(shell_kind='strap', shell_rgb=((.46, .40, .29), (.56, .50, .38)), shell_rough=(.80, .92)),
    'lace': dict(shell_kind='strap', shell_rgb=((.40, .38, .33), (.52, .50, .44)), shell_rough=(.85, .95)),
    'shoe': dict(shell_kind='shoe', shell_rgb=((.115, .060, .034), (.180, .100, .060)), shell_rough=(.46, .66)),
    'boot': dict(shell_kind='rubber', shell_rgb=((.0085, .0230, .0180), (.0130, .0330, .0260)), shell_rough=(.24, .38))})

def name_of(me): return [s.material.name for s in me.material_slots]

def take(me, F, name, tidy=True):
    """体から F の面だけを写した物。重み・隠れ方の印・元の画像の座標を引き継ぐ。"""
    O = me.copy(); O.data = me.data.copy(); O.name = O.data.name = name; bpy.context.scene.collection.objects.link(O); S = set(F); bm = bmesh.new(); bm.from_mesh(O.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in S], context='FACES'); bm.to_mesh(O.data); bm.free(); return O

def fresh(me, bm, name, mats):
    O = bpy.data.objects.new(name, bpy.data.meshes.new(name)); bpy.context.scene.collection.objects.link(O); [O.vertex_groups.new(name=g.name) for g in me.vertex_groups]; bm.to_mesh(O.data); bm.free(); [O.data.materials.append(bpy.data.materials.new(m)) for m in mats]; return O

def remat(O, mats):
    O.data.materials.clear(); [O.data.materials.append(bpy.data.materials.new(m)) for m in mats]; O.data.polygons.foreach_set('material_index', np.zeros(len(O.data.polygons), np.int32))

def swell(O, off, rounds=3, relax=0., cuts=0.):
    """面の向きをならしてから外へ厚みを足す。"""
    bm = bmesh.new(); bm.from_mesh(O.data)
    if cuts:
        for _ in range(2):
            L = [e for e in bm.edges if e.calc_length() > cuts and not e.is_boundary]
            if L: bmesh.ops.subdivide_edges(bm, edges=L, cuts=1, smooth=.6); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.normal_update(); at = {}
    for v in bm.verts: at.setdefault(tuple(round(q, 4) for q in v.co), []).append(v)                       # 画像の切れ目で分かれた点を、同じ向きへ動かす
    N = {k: sum((v.normal for v in g), V()).normalized() for k, g in at.items()}; key = {v: k for k, g in at.items() for v in g}; nb = {k: {key[e.other_vert(v)] for v in g for e in v.link_edges} for k, g in at.items()}
    for _ in range(rounds): N = {k: (n + sum((N[o] for o in nb[k]), V()) / max(1, len(nb[k]))).normalized() for k, n in N.items()}
    P = {k: g[0].co.copy() for k, g in at.items()}
    if relax: P = {k: p.lerp(sum((P[o] for o in nb[k]), V()) / len(nb[k]), relax) if nb[k] else p for k, p in P.items()}
    for k, g in at.items():
        for v in g: v.co = P[k] + N[k] * (off(P[k]) if callable(off) else off)
    bm.to_mesh(O.data); bm.free()

def skin(O, me, F, only=None, smooth=0):
    """O の重みを、体の面 F の最も近い所から補間して写す。"""
    d = me.data; ix = {}; idx = [[ix.setdefault(v, len(ix)) for v in d.polygons[f].vertices] for f in F]; back = list(ix); co = [d.vertices[v].co.copy() for v in back]; W = [{g.group: g.weight for g in d.vertices[v].groups} for v in back]; tree = BVHTree.FromPolygons(co, idx)
    bm = bmesh.new(); bm.from_mesh(O.data); dl = bm.verts.layers.deform.verify(); vs = [v for v in bm.verts if only is None or only(v)]; R = {}
    for v in vs:
        p, _, i, _ = tree.find_nearest(v.co); w = {}
        for a, k in zip(idx[i], poly_3d_calc([co[a] for a in idx[i]], p)):
            for g, x in W[a].items(): w[g] = w.get(g, 0) + max(k, 0) * x
        R[v] = w
    for _ in range(smooth):
        N = {}
        for v in vs:
            nb = [e.other_vert(v) for e in v.link_edges if e.other_vert(v) in R]; w = {g: x * .5 for g, x in R[v].items()}
            for o in nb:
                for g, x in R[o].items(): w[g] = w.get(g, 0) + .5 * x / len(nb)
            N[v] = w
        R = N
    for v, w in R.items():
        w = sorted(w.items(), key=lambda q: -q[1])[:4]; s = sum(x for _, x in w) or 1; v[dl].clear()
        for g, x in w: v[dl][g] = x / s
    bm.to_mesh(O.data); bm.free()

def cord(bm, ul, tree, pts, d, w, h, off, mi):
    """面に沿わせた細いひも。pts を d の向きに落とし、かまぼこ形の帯にする。"""
    P = []
    for p in pts:
        q = tree.ray_cast(p - d * .10, d, .2)
        if q[0] is not None: P.append((q[0], q[1]))
    if len(P) < 3: return
    R = []; L = 0
    for i, (p, n) in enumerate(P):
        t = (P[min(i + 1, len(P) - 1)][0] - P[max(i - 1, 0)][0]).normalized(); s = n.cross(t).normalized(); L += (p - P[i - 1][0]).length if i else 0; R.append(([bm.verts.new(p + s * w * a + n * h * b) for a, b in ((-1, -.3), (-.55, .8), (.55, .8), (1, -.3))], L))
    for (a, la), (b, lb) in zip(R, R[1:]):
        for i in range(3):
            f = bm.faces.new((a[i], a[i + 1], b[i + 1], b[i])); f.material_index = mi; f.smooth = True; f.normal_update()
            if f.normal.dot(d) > 0: f.normal_flip()
            for l in f.loops: r = a if l.vert in a else b; l[ul].uv = (off + r.index(l.vert) * w * .8, la if r is a else lb)

def applique(G, xc, z0, z1, w, thick, off, nx=10, nz=13):
    """布に縫い付けた当て布。面全体を布から浮かせ、縁だけを下へ折り込む（下の布の角が突き抜けない）。"""
    bm = bmesh.new(); bm.from_mesh(G.data); tree = BVHTree.FromBMesh(bm); ul = bm.loops.layers.uv['src']; pl = bm.verts.layers.int.get('patch') or bm.verts.layers.int.new('patch'); bm.verts.layers.deform.verify()
    def at(u, v):
        h = tree.ray_cast(V((xc + (u - .5) * w, -1, z0 + v * (z1 - z0))), V((0, 1, 0))); return (h[0], h[1]) if h[0] is not None else None
    us = [-.012] + list(np.linspace(0, 1, nx + 1)) + [1.012]; vs = [-.010] + list(np.linspace(0, 1, nz + 1)) + [1.010]; H = [[at(min(max(u, 0), 1), min(max(v, 0), 1)) for u in us] for v in vs]; R = []
    for j, v in enumerate(vs):
        row = []
        for i, u in enumerate(us):
            if H[j][i] is None: row.append(None); continue
            rim = i in (0, len(us) - 1) or j in (0, len(vs) - 1); nb = [H[b][a] for b in range(max(0, j - 1), min(len(vs), j + 2)) for a in range(max(0, i - 1), min(len(us), i + 2)) if H[b][a]]; p, _ = H[j][i]; n = sum((q[1] for q in nb), V()).normalized(); lift = max((q[0] - p).dot(n) for q in nb) * .5
            x = bm.verts.new(p + n * (thick + lift - (thick + lift + .004 if rim else 0)) + V(((u - min(max(u, 0), 1)) * w, 0, (v - min(max(v, 0), 1)) * (z1 - z0)))); x[pl] = 1; row.append(x)
        R.append(row)
    for a, b in zip(R, R[1:]):
        for i in range(len(us) - 1):
            q = (a[i], a[i + 1], b[i + 1], b[i])
            if None in q: continue
            f = bm.faces.new(q); f.smooth = True; f.normal_update()
            if f.normal.y > 0: f.normal_flip()
            for l in f.loops: l[ul].uv = (off + l.vert.co.x - xc, l.vert.co.z)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(G.data); bm.free()

def unwrap(O):
    for o in bpy.data.objects: o.select_set(o == O)
    bpy.context.view_layer.objects.active = O; O.data.uv_layers.active = O.data.uv_layers['src']; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.004); bpy.ops.object.mode_set(mode='OBJECT')

def mark(O, i, cover=None):
    n = len(O.data.polygons); attr(O, 'wear').data.foreach_set('value', np.full(n, BIT[i], np.int32)); a = attr(O, 'cover')
    if cover is not None: a.data.foreach_set('value', np.full(n, cover, np.int32) if np.isscalar(cover) else np.array(cover, np.int32))

def parts(me):
    """元の画像の部品の位置から、脚と靴の面を見分ける。"""
    nm = name_of(me); legs, feet = [], []
    for I in mesh_utils.mesh_linked_uv_islands(me.data):
        if 'body' not in nm[me.data.polygons[I[0]].material_index]: continue
        z = [me.data.vertices[v].co.z for f in I for v in me.data.polygons[f].vertices]
        if max(z) < .125: feet += I
        elif min(z) < .30 and max(z) < 1.10 and np.mean(z) < .75: legs += I
    return legs, feet

def boot(J):
    """長靴の口の高さ、下のズボンを消す高さ、裾を絞り始める高さ。"""
    k = J['L Calf'][2]; top = k * .67; return top, top - .022, k - .090

def narrow_(J, z):
    """長靴をはいた時、ズボンの裾をすねに沿わせて細くする割合。"""
    top, zc, zk = boot(J); t = float(np.clip((z - zc) / (zk - zc), 0, 1)); return .71 + .29 * t * t * (3 - 2 * t)

def axis_at(P): return V(((min(p.x for p in P) + max(p.x for p in P)) / 2, (min(p.y for p in P) + max(p.y for p in P)) / 2, 0))

def tuck(me, J):
    """長靴の口より少し上のズボンを2通り持つ：ふだんの太さと、長靴に入れて絞った形。画像と重みは共有。"""
    N0 = np.empty(len(me.data.loops) * 3, np.float32); me.data.corner_normals.foreach_get('vector', N0); N0 = N0.reshape(-1, 3); st = [p.loop_start for p in me.data.polygons]; attr(me, 'from').data.foreach_set('value', np.arange(len(st), dtype=np.int32))
    bm = bmesh.new(); bm.from_mesh(me.data); tl, cl = bm.faces.layers.int['tuck'], bm.faces.layers.int['cover']; nl = bm.faces.layers.int.get('need') or bm.faces.layers.int.new('need'); F = [f for f in bm.faces if f[tl]]; R = BIT['rubber_boots']; top, zc, zk = boot(J); new = [f for f in bmesh.ops.duplicate(bm, geom=F)['geom'] if isinstance(f, bmesh.types.BMFace)]; C = {}
    for s in (1, -1): C[s] = axis_at([v.co for f in F for v in f.verts if v.co.x * s > 0 and v.co.z < zc + .03])
    for f in new: f[nl] = R
    for f in F: f[cl] |= R
    for v in {v for f in new for v in f.verts}: c = C[1 if v.co.x > 0 else -1]; k = narrow_(J, v.co.z); v.co.x = c.x + (v.co.x - c.x) * k; v.co.y = c.y + (v.co.y - c.y) * k
    bm.to_mesh(me.data); bm.free(); fr = np.empty(len(me.data.polygons), np.int32); me.data.attributes['from'].data.foreach_get('value', fr); me.data.shade_smooth(); me.data.normals_split_custom_set(np.concatenate([N0[st[i]:st[i] + p.loop_total] for i, p in zip(fr, me.data.polygons)]).tolist()); return len(new)      # 光の向きは元のまま保つ（境いに段を出さない）

def slab(bm, tree, c, z1, grow, NS=44):
    """靴の輪郭に沿う、平らで厚みのある靴底。"""
    dirs = [V((math.cos(t), math.sin(t), 0)) for t in np.arange(NS) / NS * math.tau]; R = np.array([max((.25 - h[3]) if (h := tree.ray_cast(c + V((0, 0, z)) + r * .25, -r, .25))[0] is not None else .03 for z in (.006, .012, .018, .024, .030)) for r in dirs]); R = outfit.ring_smooth(R[None], 2)[0] + grow; ul = bm.loops.layers.uv['src']; n = len(bm.faces)
    rows = [[c + r * (R[i] + a) + V((0, 0, z)) for i, r in enumerate(dirs)] for a, z in ((-.022, 0), (-.0035, 0), (0, .0030), (0, z1 - .0025), (-.0022, z1), (-.0140, z1 - .0005))]; VV = grid(bm, rows, ul, 90 + c.x * 9); m = bm.verts.new(c)
    for i in range(NS): f = bm.faces.new((VV[0][i], m, VV[0][(i + 1) % NS])); [setattr(l[ul], 'uv', (95 + c.x * 9 + l.vert.co.x - c.x, l.vert.co.y - c.y)) for l in f.loops]
    bm.faces.ensure_lookup_table()
    for f in bm.faces[n:]:
        f.normal_update(); q = f.calc_center_median(); out = V((0, 0, -1)) if q.z < .001 else V((0, 0, 1)) if q.z > z1 - .0015 else (q - c)
        if f.normal.dot(out) < 0: f.normal_flip()

def make(me, J, B):
    knee, wz = J['L Calf'][2], J['Pelvis'][2]; top, zc, zk = boot(J); narrow = lambda z: narrow_(J, z); arms = {s: [V((q[0] * s, q[1], q[2])) for q in (J['L Forearm'], J['L Hand'])] for s in (1, -1)}; out = {}
    def along(c, s): E, W = arms[s]; d = (W - E).normalized(); return (c - E).dot(d) - (W - E).length
    near = lambda c, s: c.x * s > 0 and abs(along(c, s)) < .09 and (c - arms[s][1]).length < .12
    B.cut_lines(me, [(V((0, 0, z)), V((0, 0, 1)), lambda c: c.z < zk + .12 and abs(c.x) < .30) for z in (zc, zk)] + [(arms[s][1] - (arms[s][1] - arms[s][0]).normalized() * k, (arms[s][1] - arms[s][0]).normalized(), lambda c, s=s: near(c, s)) for s in (1, -1) for k in (.030, .052)])
    legs, feet = parts(me); nm = name_of(me); P = me.data.polygons; ctr = [V(p.center) for p in P]; body = [i for i in range(len(P)) if 'body' in nm[P[i].material_index]]; cov = np.zeros(len(P), np.int32); attr(me, 'cover').data.foreach_get('value', cov)
    hands = {s: [i for i in body if ctr[i].x * s > .2 and along(ctr[i], s) > -.030 and (ctr[i] - arms[s][1]).length < .30] for s in (1, -1)}; wrist = {s: [i for i in body if ctr[i].x * s > .2 and -.20 < along(ctr[i], s) < .05] for s in (1, -1)}
    low = [i for i in legs if ctr[i].z < zc]; cov[low] |= BIT['rubber_boots']; tk = np.zeros(len(P), np.int32); tk[[i for i in legs if zc < ctr[i].z < zk]] = 1; attr(me, 'tuck').data.foreach_set('value', tk); attr(me, 'cover').data.foreach_set('value', cov); tri = {}

    # ---- ズボン ----
    ease = lambda t: (lambda c: t * float(np.clip((wz - .02 - c.z) / .12, 0, 1)))                         # 腰はシャツの下に収め、下へ行くほど厚みを足す
    def trousers(i, mat, thick, patches):
        O = take(me, legs, 'g_' + i); remat(O, [mat]); swell(O, ease(thick), 2); O.data.uv_layers.active = O.data.uv_layers['src']
        if mat == 'legs_worn':                                                # 元の画像の同じ所を使う2着が、焼く時に1枚へ重ならないようにずらす（画像は繰り返しなので絵は同じ）
            uv = np.empty(len(O.data.loops) * 2, np.float32); O.data.uv_layers['src'].data.foreach_get('uv', uv); uv[0::2] += 7; O.data.uv_layers['src'].data.foreach_set('uv', uv)
        for n, (x, z0, z1, w, t, _) in enumerate(patches):
            k0 = len(O.data.polygons); applique(O, x, z0, z1, w, t, 200 + 20 * n + (100 if mat == 'legs_worn' else 0)); O.data.materials.append(bpy.data.materials.new('shell_' + patches[n][5])); mi = np.zeros(len(O.data.polygons), np.int32); O.data.polygons.foreach_get('material_index', mi); mi[k0:] = len(O.data.materials) - 1; O.data.polygons.foreach_set('material_index', mi)
        pl = O.data.attributes.get('patch'); pk = [bool(q.value) for q in pl.data] if pl else [False] * len(O.data.vertices); skin(O, me, legs, lambda v: pk[v.index]); c = np.zeros(len(O.data.polygons), np.int32); attr(O, 'cover').data.foreach_get('value', c)
        for f in O.data.polygons:
            if pk[f.vertices[0]]: c[f.index] = 0; O.data.attributes['tuck'].data[f.index].value = 0
        mark(O, i, c & ~TROUSERS); return O
    kx = J['L Calf'][0]; PATCH.clear(); a = [(s * kx, knee - .085, knee + .080, .118, .0026, 'patchgreen') for s in (1, -1)]; b = [(kx + .004, knee - .078, knee + .070, .108, .0026, 'patchbrown'), (-kx - .010, knee + .045, knee + .092, .078, .0024, 'patchdark')]
    PATCH.update(patchgreen=a, patchbrown=b[:1], patchdark=b[1:]); T = B.join(trousers('thick_trousers', 'legs_thick', .0055, a), trousers('worn_trousers', 'legs_worn', .0025, b)); out['Legs'] = T; tri['ズボン2種'] = len(T.data.polygons)

    # ---- 手袋 ----
    G = None
    for s in (1, -1):
        E, W = arms[s]; d = (W - E).normalized(); L = (W - E).length; O = take(me, hands[s], 'g_glove'); remat(O, ['shell_glove', 'shell_cuff', 'shell_seam']); swell(O, .0019, 3, .12); q = 'L' if s > 0 else 'R'
        bm = bmesh.new(); bm.from_mesh(O.data); ul = bm.loops.layers.uv['src']; tree = BVHTree.FromBMesh(bm); n0 = len(bm.verts); f1, f4, f2 = (V(J[f'{q} Finger{k}']) for k in (1, 4, 2)); fw = (f2 - W).normalized(); back = fw.cross(f4 - f1).normalized(); back = back if back.x * s + back.z * .3 > 0 else -back
        for k in (1, 2, 3): e = V(J[f'{q} Finger{k}']); a_ = W + (e - W) * .30 + (e - f2) * .35; cord(bm, ul, tree, [a_.lerp(e - (e - W) * .06, t) for t in np.linspace(0, 1, 7)], -back, .0010, .0007, 30 + k + s * 5, 2)
        arm = outfit.surface(me, B, lambda w, m, q=q: 'body' in m and sum(x for n, x in w.items() if q + ' ' in n and any(z in n for z in ('Forearm', 'Hand', 'Finger'))) > .5); u = d.cross(V((0, 1, 0))).normalized(); v = u.cross(d); NS = 24; A = np.arange(NS) / NS * math.tau + math.atan2(-s * v.x, -s * u.x); dirs = [u * math.cos(t) + v * math.sin(t) for t in A]; ts = [.006, -.004, -.018, -.034, -.050, -.066, -.080]; R = np.array([[min(cast([arm], W + d * t, r, .10) or .03, .060) for r in dirs] for t in ts]); R = outfit.ring_smooth(R, 3)
        for _ in range(2): R[1:-1] = (R[:-2] + 2 * R[1:-1] + R[2:]) / 4
        R = np.maximum(R, R.mean(1, keepdims=True) * .92) + np.array([.0048, .0080, .0092, .0100, .0120, .0145, .0170])[:, None]; rows = [[W + d * t + r * R[i][j] for j, r in enumerate(dirs)] for i, t in enumerate(ts)]; rows += [[W + d * (-.0805) + r * (R[-1][j] - .0035) for j, r in enumerate(dirs)], [W + d * (-.060) + r * (R[-2][j] - .0045) for j, r in enumerate(dirs)]]
        m0 = len(bm.faces); grid(bm, rows, ul, 40 + s); bm.faces.ensure_lookup_table(); C = W - d * .04
        for f in bm.faces[m0:]:
            f.material_index = 1; f.normal_update(); c = f.calc_center_median(); r = (c - W) - d * (c - W).dot(d); inner = f in bm.faces[m0 + NS * (len(ts)):]
            if f.normal.dot(r) * (-1 if inner else 1) < 0: f.normal_flip()
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(O.data); bm.free(); skin(O, me, wrist[s] + hands[s], lambda v: v.index >= n0); mark(O, 'work_gloves', [COATS if p.material_index == 1 else 0 for p in O.data.polygons]); G = B.join(G, O) if G else O
        tri['手袋'] = len(G.data.polygons)

    # ---- 短靴 ----
    O = take(me, feet, 'g_shoe'); remat(O, ['shell_shoe', 'shell_lace']); swell(O, .0016, 3, .10, .020); bm = bmesh.new(); bm.from_mesh(O.data); mid = {s: V((J['L Foot'][0] * s, (J['L Foot'][1] + J['L Toe0'][1]) / 2, 0)) for s in (1, -1)}
    for v in bm.verts:
        s = 1 if v.co.x > 0 else -1; r = V((v.co.x - mid[s].x, (v.co.y - mid[s].y) * .5, 0))
        v.co.z = max(v.co.z, .003)
    bm.normal_update(); ul = bm.loops.layers.uv['src']; tree = BVHTree.FromBMesh(bm); n0 = len(bm.verts)
    side = {s: BVHTree.FromPolygons([v.co for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces if f.calc_center_median().x * s > 0]) for s in (1, -1)} if bm.verts.index_update() is None else None
    for s in (1, -1): slab(bm, side[s], axis_at([v.co for v in bm.verts if v.co.x * s > 0]), .0205, .0032)
    for s in (1, -1):
        a, t = V((J['L Foot'][0] * s, J['L Foot'][1], 0)), V((J['L Toe0'][0] * s, J['L Toe0'][1], 0)); f = (t - a).normalized(); w = V((-f.y, f.x, 0)); D = V((0, 0, -1)); st = lambda k: a + f * (.046 + .0145 * k); hw = lambda k: .0165 + .0016 * k
        for k in range(4):
            for g in (1, -1): cord(bm, ul, tree, [(st(k) + w * hw(k) * g).lerp(st(k + 1) - w * hw(k + 1) * g, x) + V((0, 0, .1)) for x in np.linspace(0, 1, 7)], D, .0021, .0024 if g > 0 else .0034, 50 + k * 2 + (g > 0) + s * 10, 1)
        for g in (1, -1): c = st(0) + w * .012 * g; cord(bm, ul, tree, [c + (w * g * math.sin(x) * .016 + f * (1 - math.cos(x)) * .010) + V((0, 0, .1)) for x in np.linspace(-.3, 5.6, 14)], D, .0018, .0036, 70 + g + s * 4, 1)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(O.data); bm.free(); skin(O, me, feet, lambda v: v.index >= n0); mark(O, 'worn_shoes', 0); tri['短靴'] = len(O.data.polygons); G = B.join(G, O)

    # ---- 長靴：靴の形とすねの筒を溶かし合わせる ----
    leg_t = outfit.surface(me, B, lambda w, m: 'body' in m and sum(x for n, x in w.items() if any(z in n for z in ('Thigh', 'Calf'))) > .5)
    for s in (1, -1):
        S = take(me, [i for i in feet if ctr[i].x * s > 0], 'tmp'); swell(S, .0050, 4, .15, .024); bm = bmesh.new(); bm.from_mesh(S.data); bpy.data.objects.remove(S); bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.0025); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
        an = V((J['L Foot'][0] * s, J['L Foot'][1] + .004, 0)); pts = [ctr[i] for i in legs if ctr[i].x * s > 0 and abs(ctr[i].z - top) < .05]; hi = V((np.mean([p.x for p in pts]), (min(p.y for p in pts) + max(p.y for p in pts)) / 2, 0)); NS = 28; dirs = [V((math.cos(t), math.sin(t), 0)) for t in np.arange(NS) / NS * math.tau]
        Rt = np.array([[cast([leg_t], hi + V((0, 0, top + z)), r, .16) or .06 for r in dirs] for z in (-.02, 0, .02)]).max(0); Rt = outfit.ring_smooth(Rt[None], 5)[0] * narrow(top) + .0065; ra = np.array([.047 + .010 * abs(r.y) for r in dirs]); rows = []
        for z in np.linspace(.030, top + .02, 14):
            h = float(np.clip((z - .075) / (top - .10 - .075), 0, 1)); h = h * h * (3 - 2 * h); c = an.lerp(hi, h); wob = .0016 * math.sin(z * 95 + s) * math.exp(-((z - .13) / .05) ** 2); rr = ra * (1 - h) + Rt * h + wob; rows.append([c + V((0, 0, z)) + r * rr[j] for j, r in enumerate(dirs)])
        solid(bm, rows); fd = V((J['L Toe0'][0] * s - an.x, J['L Toe0'][1] - an.y, 0)).normalized(); lat = V((-fd.y, fd.x, 0)); toe = max((ctr[i] - an).dot(fd) for i in feet if ctr[i].x * s > 0); rows = []      # 甲：足首からつま先へ下る丸い形
        for u in np.linspace(0, 1, 9): c = an + fd * (-.012 + (toe - .010) * u); h = .098 - .040 * u ** .8 - .016 * max(0, u - .75) * 4; w = (.040 + .010 * math.sin(math.pi * min(1, u * 1.25) * .9)) * (1 if u < .85 else 1 - (u - .85) * 2.2); rows.append([c + lat * math.cos(a) * w + V((0, 0, .008 + (h - .008) * (.5 + .5 * math.sin(a)))) for a in np.arange(20) / 20 * math.tau])
        solid(bm, rows); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); o = bpy.data.objects.new('melt', bpy.data.meshes.new('melt')); bpy.context.scene.collection.objects.link(o); bm.to_mesh(o.data); bm.free()
        def use(kind, **k): m = o.modifiers.new('m', kind); [setattr(m, a, b) for a, b in k.items()]; bpy.context.view_layer.update(); q = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = q
        use('REMESH', mode='VOXEL', voxel_size=.0052, use_smooth_shade=True); use('SMOOTH', factor=.5, iterations=16); use('DECIMATE', ratio=min(1, 1500 / max(1, 2 * len(o.data.polygons))), use_collapse_triangulate=True)
        bm = bmesh.new(); bm.from_mesh(o.data); bpy.data.objects.remove(o); seen = set(); best = []                                          # 溶かした時に中へ残った小さな殻を捨てる
        for v0 in bm.verts:
            if v0 in seen: continue
            comp = []; st_ = [v0]; seen.add(v0)
            while st_:
                v = st_.pop(); comp.append(v)
                for e in v.link_edges:
                    o2 = e.other_vert(v)
                    if o2 not in seen: seen.add(o2); st_.append(o2)
            best.append(comp)
        best.sort(key=len); bmesh.ops.delete(bm, geom=[v for c in best[:-1] for v in c], context='VERTS')
        for z in (top - .012, top): bmesh.ops.bisect_plane(bm, geom=bm.faces[:] + bm.edges[:] + bm.verts[:], dist=2e-3, plane_co=V((0, 0, z)), plane_no=V((0, 0, 1)), clear_outer=z == top)
        for v in bm.verts:
            if v.co.z > top - .0125: r = V((v.co.x - hi.x, v.co.y - hi.y, 0)).normalized(); v.co += r * .0028          # 口の縁の厚い帯
            if v.co.z > top - .0025: v.co.z = top
            v.co.z = max(v.co.z, .003)
        for o_, dz in ((-.0045, -.0008), (-.0030, -.035)):
            L = [e for e in bm.edges if e.is_boundary]; ex = bmesh.ops.extrude_edge_only(bm, edges=L)['geom']
            for v in [x for x in ex if isinstance(x, bmesh.types.BMVert)]: r = V((v.co.x - hi.x, v.co.y - hi.y, 0)).normalized(); v.co += r * o_ + V((0, 0, dz))
        bmesh.ops.dissolve_degenerate(bm, dist=.0008, edges=bm.edges[:]); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.loops.layers.uv.new('src'); slab(bm, BVHTree.FromBMesh(bm), axis_at([v.co for v in bm.verts if v.co.z < .05]), .0175, .0048); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); [setattr(f, 'smooth', True) for f in bm.faces]
        O = fresh(me, bm, 'g_boot', ['shell_boot']); skin(O, me, [i for i in legs + feet if ctr[i].x * s > 0 and ctr[i].z < top + .06], smooth=5); unwrap(O); mark(O, 'rubber_boots', 0); tri['長靴'] = tri.get('長靴', 0) + len(O.data.polygons); G = B.join(G, O)
    out['Feet'] = G
    # ---- 体の側の印 ----
    cov = np.zeros(len(me.data.polygons), np.int32); attr(me, 'cover').data.foreach_get('value', cov); cov[legs] |= TROUSERS; cov[feet] |= FOOT
    for s in (1, -1): cov[[i for i in body if ctr[i].x * s > .2 and along(ctr[i], s) > -.052 and (ctr[i] - arms[s][1]).length < .30]] |= BIT['work_gloves']
    attr(me, 'cover').data.foreach_set('value', cov); print('@@ 手袋・ズボン・靴', tri, '脚', len(legs), '靴', len(feet), '手', len(hands[1]), '長靴の高さ', round(top, 3)); return out

PATCH = {}
def cloth_images(ims, B):
    """ズボンの画像：体の脚の布を染め直し、折り目とほつれの凹凸はそのまま使う。"""
    b = next(v for v in ims.values() if v['part'] == 'body'); n = b['px'].shape[0]; m = B.isl(lambda lo, hi, k: lo[2] < .30 and hi[2] < 1.10 and hi[2] > .5 and (lo[2] + hi[2]) / 2 < .62, n); R = {}
    for k, (rgb, keep, gloss) in CLOTH.items():
        px, mk = b['px'].copy(), b['mk'].copy(); B.tint(px, m, rgb, keep); mk[..., 2] = np.where(m > .5, gloss, mk[..., 2]); mk[..., 0] = np.where(m > .5, 0, mk[..., 0]); mk[..., 1] = np.where(m > .5, 1, mk[..., 1]); R[k] = {**{q: w for q, w in b.items() if q not in ('raw', 'rawmk', 'hem')}, 'raw': None, 'color': B.image(k + '_c', px), 'mask': B.image(k + '_m', mk, True), 'px': px, 'mk': mk}
    return R

def surface_nodes(n, kind, x, spec, J, o, col, rough):
    """この品物だけの表面。(色, 荒さ, 高さ) を返す。"""
    X, Y, Z = x.outputs[0], x.outputs[1], x.outputs[2]; M = n.m; aX = M('ABSOLUTE', X); line = lambda v, c, w: n.ramp(M('ABSOLUTE', M('SUBTRACT', v, c)), w, w * 2, 1., 0.)
    if kind == 'patch':
        h = M('ADD', M('MULTIPLY', n.noise(26, 3, o, .55, 1.), .004), M('MULTIPLY', n.noise(620, 2, o + 3, .7), .0009)); sew = None
        for (xc, z0, z1, w, _, _) in spec['patches']:
            on = M('MULTIPLY', M('MULTIPLY', n.ramp(M('ABSOLUTE', M('SUBTRACT', X, xc)), w / 2, w / 2 + .002, 1., 0.), n.ramp(Z, z0 - .002, z0)), n.ramp(Z, z1, z1 + .002, 1., 0.)); dz, dx = (n.ramp(M('SINE', M('MULTIPLY', q, math.tau / .0068)), -.1, .15) for q in (Z, X)); e = .0085
            a = M('MULTIPLY', M('MAXIMUM', M('MULTIPLY', line(M('ABSOLUTE', M('SUBTRACT', X, xc)), w / 2 - e, .0006), dz), M('MULTIPLY', M('MAXIMUM', line(Z, z0 + e, .0006), line(Z, z1 - e, .0006)), dx)), on); sew = a if sew is None else M('MAXIMUM', sew, a)
        return n.mix(M('MULTIPLY', sew, .85), n.mix(M('MULTIPLY', n.noise(520, 2, o + 5, .7), .22), col, (.16, .16, .14)), (.42, .38, .28)), rough, M('ADD', h, M('MULTIPLY', sew, .0006))
    if kind == 'leather':
        c = n.noise(150, 4, o, .6, .4); w = n.ramp(n.noise(22, 4, o + 5, .6, .8), .45, .70); return n.mix(M('MULTIPLY', w, .55), n.mix(M('MULTIPLY', c, .35), col, (.42, .27, .13)), (.105, .058, .024)), M('ADD', rough, M('MULTIPLY', w, .10)), M('ADD', M('MULTIPLY', n.noise(30, 4, o + 2, .6, 1.4), .0050), M('MULTIPLY', c, .0011))
    if kind == 'twill': return n.mix(M('MULTIPLY', n.noise(560, 2, o + 3, .7), .28), col, (.075, .10, .14)), rough, M('ADD', M('MULTIPLY', n.noise(20, 3, o, .5, 1.2), .008), M('MULTIPLY', n.noise(600, 2, o + 4, .7), .0009))
    if kind == 'shoe':
        sole = n.ramp(Z, .0205, .0215, 1., 0.); groove = M('MULTIPLY', line(Z, .0215, .0008), .9); welt = line(Z, .0105, .0006); wear = n.ramp(n.noise(28, 5, o + 5, .65, .6), .48, .72); c = n.mix(M('MULTIPLY', wear, .5), col, (.052, .027, .016)); f = J['L Toe0']; cap = M('MULTIPLY', line(Y, f[1] - .022, .0007), M('SUBTRACT', 1., sole)); c = n.mix(M('MULTIPLY', cap, .7), c, (.03, .016, .010))
        c = n.mix(sole, c, n.mix(n.ramp(n.noise(40, 5, o + 9, .6), .40, .75), (.46, .44, .38), (.21, .185, .145))); c = n.mix(M('MAXIMUM', groove, M('MULTIPLY', welt, .45)), c, (.035, .028, .022)); return c, n.mix(sole, rough, .82), M('ADD', M('ADD', M('MULTIPLY', n.noise(34, 4, o + 2, .6, 1.2), .0040), M('MULTIPLY', n.noise(210, 3, o + 3), .0008)), M('MULTIPLY', M('MAXIMUM', M('MAXIMUM', groove, cap), welt), -.0014))
    top = boot(J)[0]; sole = n.ramp(Z, .0165, .0175, 1., 0.); band = M('MAXIMUM', line(Z, top - .0130, .0007), line(Z, .0175, .0008)); rib = M('MULTIPLY', line(Z, top - .034, .0016), 1.); scuff = n.ramp(n.noise(24, 5, o + 5, .68, .8), .54, .74)                       # 長靴
    c = n.mix(M('MULTIPLY', scuff, .45), col, (.045, .062, .052)); c = n.mix(sole, c, n.mix(n.noise(60, 4, o + 9), (.085, .060, .036), (.140, .105, .066))); c = n.mix(band, c, (.004, .008, .007)); return c, n.mix(sole, M('ADD', rough, M('MULTIPLY', scuff, .24)), .84), M('ADD', M('ADD', M('MULTIPLY', n.noise(13, 2, o + 2, .4, .8), .0060), M('MULTIPLY', rib, .0016)), M('MULTIPLY', band, -.0014))
