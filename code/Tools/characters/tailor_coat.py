"""毛織りの上着（ピーコート）の仕上げ：布の計算でできた形に、折り返し・前立て・襟・ポケットの蓋・縫い目・ボタンを厚みのある形で付ける。
  blender -b coat.blend --python tailor_coat.py -- 出力.blend      （高い形 'high' を作る。色分けの印 kind: 0 布 1 裏 2 ボタン 3 縫い糸）"""
import bpy, bmesh, math, os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector as V, noise
from mathutils.bvhtree import BVHTree
import tailor as T

def tree_of(o): bm = bmesh.new(); bm.from_mesh(o.data); bm.normal_update(); t = BVHTree.FromBMesh(bm); bm.free(); return t
def link(n, bm): bm.normal_update(); O = bpy.data.objects.new(n, bpy.data.meshes.new(n)); bpy.context.scene.collection.objects.link(O); [setattr(f, 'smooth', True) for f in bm.faces]; bm.to_mesh(O.data); bm.free(); return O
def mod(o, kind, **k):
    m = o.modifiers.new('m', kind); [setattr(m, a, b) for a, b in k.items()]; bpy.context.view_layer.update(); q = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = q
def inside(p, poly):
    r = False; j = len(poly) - 1
    for i in range(len(poly)):
        (x0, y0), (x1, y1) = poly[i], poly[j]; r ^= (y0 > p[1]) != (y1 > p[1]) and p[0] < (x1 - x0) * (p[1] - y0) / (y1 - y0) + x0; j = i
    return r
def edge(p, poly, skip=()):
    """縁までの距離。skip の辺（縫い付ける側）は数えない。"""
    d = 9.
    for i in range(len(poly)):
        if i in skip: continue
        a, b = np.array(poly[i]), np.array(poly[(i + 1) % len(poly)]); t = np.clip(np.dot(p - a, b - a) / max(np.dot(b - a, b - a), 1e-9), 0, 1); d = min(d, np.linalg.norm(a + (b - a) * t - p))
    return d

def panel(name, tree, poly, thick, step=.0045, front=-1, sewn=(), lift=0., pucker=.0006, stitch=.007, coarse=False):
    """前（または後ろ）から見た多角形を、布に沿わせた厚い布片にする。縁は丸く落とし、内側に縫い目の溝を入れる。sewn は身頃に縫い込む辺で、厚みを 0 へ落とす。"""
    from mathutils.geometry import delaunay_2d_cdt
    step = .022 if coarse else step; pucker = 0 if coarse else pucker; P = [np.array(p, float) for p in poly]; pts = []; seg = []                  # 角を少し丸めた輪郭を等間隔に打ち、内側へは縁に平行な列と格子を置く
    for i, p in enumerate(P):
        a, c = P[i - 1], P[(i + 1) % len(P)]; ra, rc = (min(.004, np.linalg.norm(q - p) * .3) for q in (a, c)); A, C = p + (a - p) / np.linalg.norm(a - p) * ra, p + (c - p) / np.linalg.norm(c - p) * rc
        for t in ((0, 1) if coarse else (0, .33, .67, 1)): pts.append((1 - t) ** 2 * A + 2 * t * (1 - t) * p + t * t * C)
        n_ = P[(i + 1) % len(P)]; e_ = n_ + (p - n_) / np.linalg.norm(p - n_) * min(.004, np.linalg.norm(p - n_) * .3); m = max(1, int(np.linalg.norm(e_ - C) / step)); pts += [C + (e_ - C) * t for t in np.linspace(0, 1, m + 1)[1:-1]]
    ring = [p.tolist() for p in pts]; n = len(ring); area = sum(ring[i - 1][0] * ring[i][1] - ring[i][0] * ring[i - 1][1] for i in range(n)); inn = []
    for d in ((.0042,) if coarse else (.0011, .0024, .0042, stitch - .0012, stitch, stitch + .0012)):
        for i in range(n):
            t = np.array(ring[(i + 1) % n]) - np.array(ring[i - 1]); t /= max(np.linalg.norm(t), 1e-9); q = np.array(ring[i]) + np.array([-t[1], t[0]]) * (d if area > 0 else -d)
            if inside(q, ring) and edge(q, ring) > d * .93: inn.append(q.tolist())
    lo, hi = np.min(ring, 0), np.max(ring, 0)
    for x in np.arange(lo[0], hi[0], step):
        for z in np.arange(lo[1], hi[1], step):
            if inside((x, z), ring) and edge(np.array([x, z]), ring) > (.014 if coarse else stitch + .003): inn.append([x, z])
    co, _, tris, *_ = delaunay_2d_cdt([V(p) for p in ring + inn], [(i, (i + 1) % n) for i in range(n)], [], 1, 1e-6); bm = bmesh.new(); up = []
    hit = [tree.ray_cast(V((p[0], front, p[1])), V((0, -front, 0))) for p in co]; nb = [set() for _ in co]      # 下に段があっても裂けないよう、厚い布として高さをならす（下へは沈めない）
    for f in tris:
        for i in range(3): nb[f[i]] |= {f[i - 1], f[(i + 1) % 3]}
    y0 = {i: h[0].y for i, h in enumerate(hit) if h[0] is not None}; y = dict(y0)
    for _ in range(14): y = {i: min(y0[i], sum(y[j] for j in nb[i] if j in y) / max(1, len([j for j in nb[i] if j in y])) if nb[i] else y0[i]) if front < 0 else y0[i] for i in y0}
    for q_, p in enumerate(co):
        p = np.array(p); h = tree.ray_cast(V((p[0], front, p[1])), V((0, -front, 0)))
        if h[0] is None: up.append(None); continue
        c, nn = V((h[0].x, y[q_], h[0].z)), h[1]; es = edge(p, poly, sewn); sew = min([edge(p, [poly[a], poly[(a + 1) % len(poly)]]) for a in sewn] + [9]); r = min(1., max(es, 0) / .0040); free = math.sqrt(max(0, 1 - (1 - r) ** 2))
        s = 0 if coarse else -.0010 * math.exp(-((es - stitch) / .0010) ** 2); hold = 1. if sew > .012 else .30 + .70 * sew / .012
        base = -.0015 if sew < .012 else .0030; up.append(bm.verts.new(c + nn * (base + (thick - base) * free * hold + s + lift * (min(sew, .06) / .06 if sewn else 0) ** 2 + pucker * noise.noise(V((p[0], 0, p[1])) * 55))))
    for f in tris:
        q = [up[i] for i in f]
        if None in q or len(set(q)) < 3: continue
        f = bm.faces.new(q); f.normal_update()
        if f.normal.y * front < 0: f.normal_flip()
    bm.normal_update(); N = {v: v.normal.copy() for v in bm.verts}; rim = bmesh.ops.extrude_edge_only(bm, edges=[e for e in bm.edges if e.is_boundary])['geom']
    for v in rim:
        if isinstance(v, bmesh.types.BMVert): o_ = min((e.other_vert(v) for e in v.link_edges if e.other_vert(v) in N), key=lambda q: (q.co - v.co).length); v.co += V((0, -front, 0)) * .009
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); return link(name, bm)

def ribbon(name, tree, rows, off, thick):
    """点の列（列ごとに、布の上の道筋）から、布に触れない厚い帯を作る。"""
    bm = bmesh.new(); Q = [[bm.verts.new(p) for p in r] for r in rows]
    for a, b in zip(Q, Q[1:]):
        for i in range(len(a) - 1): bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    return link(name, bm)

def groove(o, path, w, depth, tree=None):
    """縫い目：path の点の近くの面を沈め、両わきを少し盛り上げて引きつれを付ける。"""
    from mathutils.kdtree import KDTree
    kd = KDTree(len(path)); [kd.insert(p, i) for i, p in enumerate(path)]; kd.balance(); c = T.co_of(o.data); n = np.empty(len(c) * 3); o.data.vertices.foreach_get('normal', n); n = n.reshape(-1, 3)
    for i, p in enumerate(c):
        _, k, d = kd.find(V(p))
        if d < w * 6: c[i] = p + n[i] * (-depth * math.exp(-(d / w) ** 2) + depth * .55 * math.exp(-((d - w * 2.6) / (w * 1.3)) ** 2) * (.7 + .6 * noise.noise(V(p) * 60)))
    T.set_co(o.data, c)

def trace(tree, A, B_, out, n=500):
    """A から B_ への直線を、向き out の側から面へ落とした道筋。"""
    r = []
    for t in np.linspace(0, 1, n):
        p = V(A).lerp(V(B_), t); h = tree.ray_cast(p + V(out) * .35, -V(out), .6)
        if h[0] is not None: r.append(h[0])
    return r

def collar_grid(cloth, all_, Ct, n, A=math.radians(146)):
    """襟の面。首の縫い目から立ち上がって折れ、下の布（身頃・下襟）の表面を首から外へたどった道に沿って載る。返り値は 列（首まわり）×行（縫い目→縁）の点。"""
    ang = np.linspace(-A, A, n); ray = lambda tr, a, f: (lambda q: (q, tr.ray_cast(Ct + q * .5, -q, .5)))(V((math.sin(a) * math.sin(f), math.cos(a) * math.sin(f), math.cos(f)))); blur = lambda x, m: [x := np.r_[x[:1], (x[:-2] + 2 * x[1:-1] + x[2:]) / 4, x[-1:]] for _ in range(m)][-1]
    seam = np.array([next((f for f in np.radians(np.arange(8, 80, .5)) if ray(cloth, a, f)[1][0] is not None), math.radians(35)) for a in ang]); seam = blur(np.array([np.median(seam[max(0, i - 6):i + 7]) for i in range(n)]), 60) + .03
    F = np.arange(0, 150) * math.radians(.4); D = np.full((n, len(F)), np.nan)      # 表面までの距離（首まわり×外への角度）
    for i, a in enumerate(ang):
        for j, f in enumerate(F):
            q, h = ray(all_, a, seam[i] + f)
            if h[0] is not None: D[i, j] = (h[0] - Ct).length
    for i in range(n): ok = np.isfinite(D[i]); D[i] = np.interp(F, F[ok], D[i][ok])
    top = D.copy()
    for _ in range(40): D = np.maximum(top - .001, np.vstack([D[:1], (D[:-2] + 2 * D[1:-1] + D[2:]) / 4, D[-1:]]))      # 下襟の段をまたぐ所は、なだらかに渡す（沈めない）
    for _ in range(6): D[:, 1:-1] = np.maximum(top[:, 1:-1] - .001, (D[:, :-2] + 2 * D[:, 1:-1] + D[:, 2:]) / 4)
    ss = lambda x: (lambda t: t * t * (3 - 2 * t))(min(1., max(0., x))); G = np.zeros((n, 12, 3))
    for i, a in enumerate(ang):
        dirs = [V((math.sin(a) * math.sin(seam[i] + f), math.cos(a) * math.sin(seam[i] + f), math.cos(seam[i] + f))) for f in F]; P = np.array([np.array(Ct + q * float(D[i, j])) for j, q in enumerate(dirs)]); arc = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; at = lambda x: V([np.interp(x, arc, P[:, k]) for k in range(3)]); up = lambda x: (at(x) - Ct).normalized()
        b = (1 + math.cos(a)) / 2; H = .012 + .024 * ss(b); w = .068 + .018 * ss(abs(a) / A); out = V((math.sin(a), math.cos(a), 0)); base = at(0); z = V((0, 0, 1)); row = [base + z * (H * t - .004) + out * (.001 + .003 * t) for t in (0, .35, .7)] + [base + z * (H + .001) + out * .008]
        for t in (.06, .13, .22, .34, .50, .66, .84, 1.): x = t * w; q = at(x + .012); row.append(q + up(x + .012) * .0030 + z * (H * (1 - ss(x / .042))))
        G[i] = [tuple(p) for p in row]
    for _ in range(4): G[1:-1] = (G[:-2] + 2 * G[1:-1] + G[2:]) / 4
    return G

def sheet(name, G):
    bm = bmesh.new(); Q = [[bm.verts.new(p) for p in c] for c in G]
    for a, b in zip(Q, Q[1:]):
        for i in range(len(a) - 1): bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    bm.normal_update(); mid = Q[len(Q) // 2][-3]
    if mid.normal.z < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    return link(name, bm)

def button(at, n, r=.0125):
    bm = bmesh.new(); u = n.cross(V((0, 0, 1))).normalized(); v = u.cross(n); prof = [(0, .0052), (r * .50, .0050), (r * .62, .0060), (r * .86, .0064), (r, .0046), (r * .98, .0020), (r * .55, .0006)]; R = []
    for a, h in prof: R.append([bm.verts.new(at + n * h + (u * math.cos(t) + v * math.sin(t)) * max(a, 1e-4)) for t in np.arange(28) / 28 * math.tau])
    for a, b in zip(R, R[1:]):
        for i in range(28): bm.faces.new((a[i], b[i], b[(i + 1) % 28], a[(i + 1) % 28]))
    # 中央の4つ穴と糸
    for k in range(4):
        c = at + n * .0050 + u * (.0027 * (1 if k & 1 else -1)) + v * (.0027 * (1 if k & 2 else -1)); g = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=.0011)['verts']
        for w in g: w.co += c
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=2e-5); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); return link('button', bm)

def build(arm, C):
    J = T.joints(arm); sh, neck, pel = J['L UpperArm'], J['Neck'], J['Pelvis']; k = sh[0] / .20; hem = min(v.co.z for v in C.data.vertices if abs(v.co.x) < .25); zn = neck[2] - .012; nr = .082 * k + .006; ncy = neck[1] - .012; parts = []
    def pair(name, tree, poly, thick, **k):
        h = panel(name, tree, poly, thick, **k); k.pop('stitch', 0); l = panel('x', tree, poly, thick, coarse=True, **k); l.name = h.name + '_low'; l.hide_render = True; return h
    lo = C.copy(); lo.data = C.data.copy(); lo.name = 'bindshape_low'; bpy.context.scene.collection.objects.link(lo); mod(lo, 'SMOOTH', factor=.4, iterations=2)
    mod(C, 'SUBSURF', levels=2, render_levels=2); mod(C, 'SMOOTH', factor=.4, iterations=3); t = tree_of(C); front, side = V((0, -1, 0)), V((1, 0, 0))
    # 身頃の縫い目：肩、袖ぐり、背の中心、脇、袖の内側の線
    for s in (1, -1):
        A, E, W = (V((q[0] * s, q[1], q[2])) for q in (sh, J['L Forearm'], J['L Hand'])); d = (E - A).normalized(); u = d.cross(V((0, 1, 0))).normalized(); v = u.cross(d); c0 = A - d * .004; ring = []
        for a in np.linspace(0, math.tau, 900):
            r = (u * math.cos(a) + v * math.sin(a)).normalized(); h = t.ray_cast(c0 + r * .20, -r, .2)
            if h[0] is not None and (h[0] - c0).length < .19: ring.append(h[0])
        groove(C, ring, .0022, .0026); groove(C, trace(t, (s * nr * .9, sh[1] + .012, zn), (s * (sh[0] - .01), sh[1] + .012, zn), (0, 0, 1)), .0018, .0018)
        groove(C, trace(t, (s * .02, sh[1] + .02, sh[2] - .15), (s * .02, sh[1] + .02, hem), (s, 0, 0)), .0018, .0018); back = [V((s * (.085 * k + .035 * math.cos((z - hem) / (sh[2] - hem) * 2.4)), 0, z)) for z in np.linspace(hem, sh[2] - .02, 600)]; groove(C, [h[0] for h in (t.ray_cast(p + V((0, .4, 0)), V((0, -1, 0))) for p in back) if h[0] is not None], .0016, .0014)
        el = [(E + (W - E) * x, (W - E).normalized()) for x in np.linspace(0, .97, 260)] + [(A + (E - A) * x, d) for x in np.linspace(.25, 1, 260)]; groove(C, [h[0] for h in (t.ray_cast(c + V((0, .16, 0)), V((0, -1, 0)), .2) for c, _ in el) if h[0] is not None], .0016, .0014)
        cuff = E + (W - E) * .80; dd = (W - E).normalized(); uu = dd.cross(V((0, 1, 0))).normalized(); vv = uu.cross(dd); groove(C, [h[0] for h in (t.ray_cast(cuff + (uu * math.cos(a) + vv * math.sin(a)) * .15, -(uu * math.cos(a) + vv * math.sin(a)), .15) for a in np.linspace(0, math.tau, 500)) if h[0] is not None], .0016, .0018)
    groove(C, trace(t, (0, 0, hem), (0, 0, zn - .01), (0, 1, 0), 600), .0018, .0018); groove(C, [h[0] for h in (t.ray_cast(V((math.sin(a) * .5, math.cos(a) * .5, hem + .026)), V((-math.sin(a), -math.cos(a), 0))) for a in np.linspace(0, math.tau, 1500)) if h[0] is not None], .0013, .0012); t = tree_of(C)
    # 前立て：左の身頃が右へかぶさる。上は襟の折り返しの下へ入る
    L_ = -.082 * k; brk = pel[2] + .30 * (zn - pel[2]) + .12; parts.append(pair('placket', t, [(L_, hem + .001), (L_, brk), (L_ - .012, zn - .075), (.075, zn - .05), (.12, hem + .001)], .0050, sewn=(3,))); tp = tree_of(parts[-1])
    def onto(*trees):
        def f(o, d, far=9.): hs = [h for h in (x.ray_cast(o, d, far) for x in trees) if h[0] is not None]; return min(hs, key=lambda h: h[3]) if hs else (None,) * 4
        return type('Q', (), dict(ray_cast=staticmethod(f)))
    t2 = onto(t, tp)
    # 下襟（返り）：大きく折れて胸に載る。刻みの下の角がとがる
    for s in (1, -1): x = lambda a: a * k * s; parts.append(pair('lapel', t2, [(x(.012), brk + .015), (x(.050), zn - .035), (x(.078), zn - .024), (x(.142), zn - .052), (x(.122), zn - .105), (x(.075), brk + .055)], .0062, sewn=(0, 1), lift=.0085, stitch=.0075))
    tl = [tree_of(p) for p in parts[1:]]
    # 上襟：首の後ろに立ち、折れて肩へかぶさる
    tq = onto(t, tp, *tl); fine = collar_grid(t, tq, V((0, neck[1], zn - .16)), 161); col = sheet('collar', fine); mod(col, 'SUBSURF', levels=2, render_levels=2, subdivision_type='SIMPLE'); mod(col, 'SOLIDIFY', thickness=.0050, offset=1., use_even_offset=False, use_rim=True); mod(col, 'BEVEL', width=.0014, segments=2, limit_method='ANGLE'); edge_ = [V(p) + (V(p) - V((0, neck[1], zn - .16))).normalized() * .005 for p in (*fine[2:-2, -2], *fine[2, 5:-1], *fine[-3, 5:-1])]; groove(col, [a.lerp(b, x) for a, b in zip(edge_, edge_[1:]) if (a - b).length < .02 for x in np.linspace(0, .9, 10)], .0020, .0009); parts.append(col)
    pick = np.unique(np.r_[0, 2, np.arange(8, 153, 8), 158, 160]); g_ = fine[pick][:, [0, 2, 3, 4, 6, 8, 10, 11]]; lowc = sheet('collar_low', g_); run = lambda q: np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]; gu, gv = run(g_[:, 5]), run(g_[len(g_) // 2]); lowc['gu'] = np.repeat(gu, len(gv)).tolist(); lowc['gv'] = np.tile(gv, len(gu)).tolist(); mod(lowc, 'SOLIDIFY', thickness=.0054, offset=1., use_even_offset=False, use_rim=True); lowc.hide_render = True
    # 斜めの手入れポケットの口布と、腰の蓋つきポケット
    for s in (1, -1):
        x = lambda a: a * k * s; z0 = pel[2] + .030; parts.append(pair('welt', t2, [(x(.118), z0 + .165), (x(.142), z0 + .160), (x(.166), z0 + .035), (x(.142), z0 + .030)], .0040, sewn=(3,), stitch=.006))
        z1 = pel[2] - .005; parts.append(pair('flap', t2, [(x(.066), z1), (x(.176), z1 - .004), (x(.178), z1 - .052), (x(.120), z1 - .064), (x(.064), z1 - .050)], .0052, sewn=(0,), lift=.004))
    # ボタン 2列
    tb = onto(t, tp, *tl)
    for z in np.linspace(hem + .085, brk - .010, 4):
        for x in (L_ + .024, .058 * k):
            h = tb.ray_cast(V((x, -1, z)), V((0, 1, 0))); parts.append(button(h[0], h[1]))
    # 裾・袖口・首の折り返し：布の厚みと裏地
    mod(C, 'SOLIDIFY', thickness=.0038, offset=-1., use_rim=True); C.name = 'cloth_hi'
    return [C] + parts

if __name__ == '__main__':
    out = sys.argv[sys.argv.index('--') + 1]; arm = T.rig(); L = build(arm, bpy.data.objects['bindshape'])
    for o in L: print('@@', o.name, len(o.data.polygons))
    [setattr(o, 'hide_render', o not in L) for o in bpy.data.objects]; c = bpy.data.collections.new('high'); bpy.context.scene.collection.children.link(c); [c.objects.link(o) for o in L]; bpy.ops.wm.save_as_mainfile(filepath=out)
