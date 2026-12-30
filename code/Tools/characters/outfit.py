"""主人公の服の部品。体の面から布を起こし、体の各面に「どの服で隠れるか」の印を付ける。服は1人につき1枚の画像（Wear）にまとめる。"""
import bpy, bmesh, math, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

BIT = {'work_vest': 1, 'wool_coat': 2, 'oilskin': 4, 'wool_cap': 8, 'work_gloves': 16, 'thick_trousers': 32, 'worn_trousers': 64, 'rubber_boots': 128, 'worn_shoes': 256, 'canvas_bag': 512}
LOOK = {'work_vest': dict(shell_kind='canvas', shell_rgb=((.150, .112, .062), (.205, .158, .092)), shell_rough=(.84, .95)),
        'canvas_bag': dict(shell_kind='strap', shell_rgb=((.095, .050, .026), (.150, .082, .042)), shell_rough=(.52, .74)),
        'wool_cap': dict(shell_kind='knit', shell_rgb=((.085, .115, .140), (.135, .170, .198)), shell_rough=(.90, .98)),
        'wool_coat': dict(shell_kind='wool', shell_rgb=((.022, .031, .045), (.036, .048, .066)), shell_rough=(.88, .97)),
        'oilskin': dict(shell_kind='wax', shell_rgb=((.285, .150, .012), (.375, .205, .022)), shell_rough=(.34, .52)),
        'button': dict(shell_kind='strap', shell_rgb=((.230, .130, .055), (.330, .195, .090)), shell_rough=(.30, .45))}

def attr(me, n):
    a = me.data.attributes.get(n) or me.data.attributes.new(n, 'INT', 'FACE'); return a

def trunk_mesh(me, J, B, hem):
    """胴だけの面。下の服のしわ・すその重なりを拾わない。"""
    T = trunk_rows(me, J, B, 0., hem - .03, .35, 0.); bm = bmesh.new(); ul = bm.loops.layers.uv.new('src'); grid(bm, T['P'], ul, 0); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bmesh.ops.triangulate(bm, faces=bm.faces[:]); G = me.copy(); G.data = bpy.data.meshes.new('trunk'); bpy.context.scene.collection.objects.link(G); bm.to_mesh(G.data); bm.free(); G.data.materials.append(bpy.data.materials.new('trunk_body')); G.data.uv_layers.active = G.data.uv_layers['src']; return G

def piece(me, B, idn, planes, pick, off, margin=1, src=None):
    """体の写しから服を1着起こす。体の側には、縁から margin 周りを残して隠れる印を付ける。"""
    G = src or me.copy()
    if src is None: G.data = me.data.copy(); bpy.context.scene.collection.objects.link(G)
    G.name = 'g_' + idn; B.cut_lines(G, planes); names = [s.material.name for s in G.material_slots]; sh = []
    B.shell(G, lambda f: 'body' in names[f.material_index] and pick(f.calc_center_median(), f), off, 'shell_' + idn); k = len(G.material_slots) - 1
    B.drop_faces(G, lambda mn, f, uv: mn != 'shell_' + idn); mt = G.data.materials[k]; G.data.materials.clear(); G.data.materials.append(mt); G.data.polygons.foreach_set('material_index', np.zeros(len(G.data.polygons), np.int32))
    # 下の服が重なっている所（シャツのすそとズボンの腰など）では布が二重になる。外側だけを残す
    bm = bmesh.new(); bm.from_mesh(G.data); bm.normal_update(); tree = BVHTree.FromBMesh(bm); inner = []
    for f in bm.faces:
        c = f.calc_center_median(); d = Vector((c.x, c.y - .01, 0))
        if d.length < .03: continue
        d.normalize(); h = tree.ray_cast(c + d * .0025, d, .045)
        if h[0] is not None and abs(h[1].dot(d)) > .3 and not any(e.is_boundary for e in f.edges): inner.append(f)
    bmesh.ops.delete(bm, geom=inner, context='FACES'); bm.to_mesh(G.data); bm.free(); print('@@   二重の布を除いた面', len(inner))
    # 大きい三角形を割る。ポケットや体と同じ細かさで曲がるようにするため
    bm = bmesh.new(); bm.from_mesh(G.data)
    for _ in range(2):
        L = [e for e in bm.edges if e.calc_length() > .042]
        if L: bmesh.ops.subdivide_edges(bm, edges=L, cuts=1, smooth=.25); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.normal_update(); rim = [((e.verts[0].co + e.verts[1].co) / 2).copy() for e in bm.edges if e.is_boundary]; tree = BVHTree.FromBMesh(bm); bm.to_mesh(G.data); bm.free()
    from mathutils.kdtree import KDTree
    kd = KDTree(max(1, len(rim))); [kd.insert(p, i) for i, p in enumerate(rim)]; kd.balance()
    # 布のすぐ下にあり、縁から離れている体の面だけを隠す
    names = [s.material.name for s in me.material_slots]; bm = bmesh.new(); bm.from_mesh(me.data); bm.normal_update(); lay = bm.faces.layers.int.get('cover') or bm.faces.layers.int.new('cover'); n = 0
    def under(p, d): h = tree.ray_cast(p + d * .0005, d, .04); return h[0] is not None and (not rim or kd.find(p)[2] > .017)
    ok = {v: under(v.co, v.normal) for v in bm.verts}
    for f in bm.faces:
        if 'body' in names[f.material_index] and all(ok[v] for v in f.verts) and under(f.calc_center_median(), f.normal): f[lay] |= BIT[idn]; n += 1
    bm.to_mesh(me.data); bm.free(); print('@@ 服', idn, len(G.data.polygons), '面、隠れる体の面', n); return G

def patch(G, xc, z0, z1, w, thick, flap=.0, nx=7, nz=7, yaw=0., edge=.0045):
    """前から布に沿わせて、厚みのあるポケットを付ける。重みは下の布から写す。"""
    bm = bmesh.new(); bm.from_mesh(G.data); bm.faces.ensure_lookup_table(); tree = BVHTree.FromBMesh(bm); dl = bm.verts.layers.deform.verify(); ul = bm.loops.layers.uv.active; mi = 0; R = []; pl = bm.verts.layers.int.get('patch') or bm.verts.layers.int.new('patch')
    for j in range(nz + 1):
        row = []
        for i in range(nx + 1):
            u, v = i / nx, j / nz; x = xc + (u - .5) * w; z = z0 + v * (z1 - z0); h = tree.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))
            if h[0] is None: row.append(None); continue
            e = min(u, 1 - u, v, 1 - v) * 2; t = thick * min(1, e * 4.) * (.8 + .35 * math.sin(math.pi * v) * (1 - v)); t += (.0035 if v > 1 - flap and 0 < u < 1 else 0); p = h[0] + h[1] * (t - edge if e <= 0 else t - .0015); q = bm.verts.new(p); q[pl] = 1; f = bm.faces[h[2]]; s = min(f.verts, key=lambda a: (a.co - h[0]).length)
            for g_, x_ in s[dl].items(): q[dl][g_] = x_
            row.append(q)
        R.append(row)
    for a, b in zip(R, R[1:]):
        for i in range(nx):
            q = (a[i], a[i + 1], b[i + 1], b[i])
            if None in q: continue
            f = bm.faces.new(q); f.material_index = mi; f.smooth = True
            for l in f.loops: l[ul].uv = (5 + xc * 10 + (l.vert.co.x - xc) * 2, z0 * 10 + (l.vert.co.z - z0) * 2)
            if f.normal.y > 0: f.normal_flip()
    bm.normal_update(); bmesh.ops.recalc_face_normals(bm, faces=[]); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(G.data); bm.free()

def work_vest(me, J, B):
    """作業ベスト：厚い帆布、深い V 首、前のファスナー、胸と裾に4つのポケット。首まわりは襟の外側で切る。"""
    V = Vector; neck, sh, pel = J['Neck'][2], J['L UpperArm'], J['Pelvis'][2]; hem = pel + .005; vz = J['Spine2'][2] + .005; ax = sh[0] - .030; k = sh[0] / .20; cx, cz = .090 * k, neck - .050; slope = (cx - .010) / (cz - vz); n_ = V((1, 0, .30)).normalized(); arm = lambda s: V((n_.x * s, 0, n_.z)); up = lambda c: c.z > cz - .05
    P = [(V((0, 0, hem)), V((0, 0, 1)), lambda c: c.z < hem + .1), (V((0, 0, cz)), V((0, 0, 1)), lambda c: up(c) and abs(c.x) < cx + .02)] + [(V((s * cx * .45, 0, cz)), V((-s * .72, 0, 1)).normalized(), lambda c, s=s: up(c) and c.y > .02 and .3 * cx < c.x * s < cx + .02) for s in (1, -1)] + [(V((s * cx, 0, 0)), V((1, 0, 0)), up) for s in (1, -1)] + [(V((s * ax, 0, sh[2])), arm(s), lambda c, s=s: c.x * s > .06 and c.z > vz - .12) for s in (1, -1)] + [(V((s * .010, 0, vz)), V((s, 0, -slope)).normalized(), lambda c: c.y < 0 and c.z > vz - .02) for s in (1, -1)]
    def pick(c, f):
        s = 1 if c.x > 0 else -1; e = 1e-4
        if c.z < hem - e or (V((c.x, 0, c.z)) - V((s * ax, 0, sh[2]))).dot(arm(s)) > e or abs(c.x) > ax + .03: return False
        if abs(c.x) < cx - e and c.z > cz + (max(0, abs(c.x) - cx * .45) * .72 if c.y > .02 else 0) + e: return False
        return not (c.y < 0 and c.z > vz and abs(c.x) < .010 + (c.z - vz) * slope - e)
    G = piece(me, B, 'work_vest', P, pick, .0135, src=trunk_mesh(me, J, B, hem))
    for s in (1, -1): patch(G, s * .088 * k, vz - .055, vz + .045, .082 * k, .010, .30); patch(G, s * .092 * k, hem + .045, hem + .175, .112 * k, .015, .26, 8, 8)
    return G

def canvas_bag(me, J, B, over=()):
    """袋の肩ひも：肩を越えて前へ下り、わきの下から背中へ戻る帯。袋の本体は骨に付ける別の形。"""
    V = Vector; W_ = B.weights(me, lambda n: 'UpperArm' in n or 'Forearm' in n or 'Hand' in n or 'Finger' in n); bm = bmesh.new(); src = []
    for o in (me,) + tuple(over):
        q = bmesh.new(); q.from_mesh(o.data); q.verts.ensure_lookup_table(); names = [s.material.name for s in o.material_slots]
        if o == me: bmesh.ops.delete(q, geom=[f for f in q.faces if 'body' not in names[f.material_index] or max(W_[v.index] for v in f.verts) > .5], context='FACES')
        src.append((q, BVHTree.FromBMesh(q)))
    for q, _ in src: q.faces.ensure_lookup_table()
    O = bpy.data.objects.new('g_canvas_bag', bpy.data.meshes.new('g_canvas_bag')); bpy.context.scene.collection.objects.link(O); [O.vertex_groups.new(name=g.name) for g in me.vertex_groups]; sh = J['L UpperArm']; k = sh[0] / .20; dl = bm.verts.layers.deform.verify(); ul = bm.loops.layers.uv.new('src'); half = .019
    def hit(C, d):
        best = None
        for q, tree in src:
            h = tree.ray_cast(C + d * .45, -d)
            if h[0] is not None and (best is None or h[3] < best[0]): best = (h[3], h[0], h[2], q)
        return best
    top = sh[2] - .10; low = sh[2] - .235
    for s in (1, -1):
        # 道筋：背中の上→肩→胸を下る→わきの下を水平に回って背中へ。中心の点を先に決めてなめらかにしてから、幅の向きを出す
        way = []
        for t in np.linspace(0, 1, 13): a = math.radians(150 - 150 * t); way.append((V((s * .100 * k, .012, top)), V((0, -math.cos(a), math.sin(a)))))
        for t in np.linspace(.14, 1, 7): way.append((V((s * (.100 + .012 * t) * k, .012, top + (low - top) * t)), V((0, -1, 0))))
        for t in np.linspace(.08, 1, 13): a = math.radians(38 + 112 * t); way.append((V((0, .012, low - .030 * math.sin(math.pi * min(1, t * 1.2) / 2))), V((s * math.sin(a), -math.cos(a), 0))))
        H_ = [(C, d, hit(C, d)) for C, d in way]; H_ = [h for h in H_ if h[2]]; pts = np.array([h[2][1] for h in H_]); dirs = np.array([h[1] for h in H_]); raw = pts.copy()
        for _ in range(5):
            pts[1:-1] = (pts[:-2] + 2 * pts[1:-1] + pts[2:]) / 4; dirs[1:-1] = (dirs[:-2] + 2 * dirs[1:-1] + dirs[2:]) / 4; short = np.maximum(((raw - pts) * dirs).sum(1), 0); pts += dirs * short[:, None]      # 体より内側へは沈めない
        dirs /= np.linalg.norm(dirs, axis=1)[:, None]; tan = np.gradient(pts, axis=0); tan /= np.linalg.norm(tan, axis=1)[:, None]; R = []
        for p, d, t_ in zip(pts, dirs, tan):
            lat = np.cross(t_, d); lat /= np.linalg.norm(lat); d_ = V(np.cross(lat, t_)); d_ = d_ if d_.dot(V(d)) > 0 else -d_; row = []
            for w in (-half, -half * .8, half * .8, half):
                c = V(p + lat * w); b = hit(c - d_ * .06, d_); lift = .0085 if abs(w) < half * .9 else .0005; q0 = b[1] if b and (b[1] - c).length < .03 else c; g = max(0, min(.012, (q0 - c).dot(d_))); near = b or hit(V(p), V(d)); row.append((c + d_ * (g + lift), near[2], near[3], near[1]))
            R.append(row)
        U = []
        for r, row in enumerate(R):
            Q = []
            for p, fi, q, p0 in row:
                v = bm.verts.new(p); f = q.faces[fi]; a = min(f.verts, key=lambda z: (z.co - p0).length); dq = q.verts.layers.deform.active
                for g_, x_ in a[dq].items(): v[dl][g_] = x_
                Q.append(v)
            U.append(Q)
        for r, (a, b) in enumerate(zip(U, U[1:])):
            for m in range(3):
                f = bm.faces.new((a[m], a[m + 1], b[m + 1], b[m])); f.smooth = True
                for l, (x, y) in zip(f.loops, ((m, r), (m + 1, r), (m + 1, r + 1), (m, r + 1))): l[ul].uv = (9 + s + x * .013, y * .02)
    bm.normal_update()
    for f in bm.faces:
        m_ = f.calc_center_median(); o_ = V((m_.x * .5 if m_.z > low else 0, .012, min(m_.z, top)))
        if f.normal.dot(m_ - o_) < 0: f.normal_flip()
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(O.data); bm.free(); O.data.materials.append(bpy.data.materials.new('shell_canvas_bag')); print('@@ 服 canvas_bag 肩ひも', len(O.data.polygons)); return O

# ---- 上着・帽子：体の外側に沿わせた筒で作る ----
SHEETS = ('wool_coat', 'oilskin')          # 面積が広いので、1着ごとに自分の画像を持つ品物
COATS = BIT['wool_coat'] | BIT['oilskin']

def surface(me, B, keep):
    """keep(重みの表, 素材名) が真の面だけの、当たり判定用の面。"""
    gi = {g.index: g.name for g in me.vertex_groups}; bm = bmesh.new(); bm.from_mesh(me.data); dl = bm.verts.layers.deform.verify(); names = [s.material.name for s in me.material_slots]
    def share(f):
        w = {}
        for v in f.verts:
            for g, x in v[dl].items(): w[gi[g]] = w.get(gi[g], 0) + x / len(f.verts)
        return w
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not keep(share(f), names[f.material_index])], context='FACES'); t = BVHTree.FromBMesh(bm); bm.free(); return t

def cast(trees, C, d, far=.6):
    """外から内へ向けて打ち、いちばん外側の面までの、C からの距離を返す。"""
    r = None
    for t in trees:
        h = t.ray_cast(C + d * far, -d, far)
        if h[0] is not None: r = max(r or 0, far - h[3])
    return r

def ring_smooth(R, it=2, k=.5):
    for _ in range(it): R = R * (1 - k) + k * (np.roll(R, 1, 1) + np.roll(R, -1, 1)) / 2
    return R

def grid(bm, P, ul, off, close=True, mark=None, val=1, flip=False, scale=1.):
    """点の格子 P[行][列] を面にする。画像の座標は実寸の弧の長さ。"""
    rows, cols = len(P), len(P[0]); V = [[bm.verts.new(p) for p in r] for r in P]
    if mark is not None:
        for r in V:
            for v in r: v[mark] = val
    su = np.cumsum([0] + [np.mean([(P[r][(c + 1) % cols] - P[r][c]).length for r in range(rows)]) for c in range(cols)]); sv = np.cumsum([0] + [np.mean([(P[r + 1][c] - P[r][c]).length for c in range(cols)]) for r in range(rows - 1)])
    for r in range(rows - 1):
        for c in range(cols if close else cols - 1):
            d = (c + 1) % cols; q = [(V[r][c], c, r), (V[r][d], c + 1, r), (V[r + 1][d], c + 1, r + 1), (V[r + 1][c], c, r + 1)]
            if flip: q.reverse()
            f = bm.faces.new([a[0] for a in q]); f.smooth = True
            for l, (_, a, b) in zip(f.loops, q): l[ul].uv = (off + su[a] * scale, sv[b] * scale)
    return V

def trunk_rows(me, J, B, gap, hem, hull_=.65, loose=1.):
    """胴の外側に沿う輪の並び。裾から首の付け根まで。上着もベストもこの面から作る。"""
    V3 = Vector; armk = lambda w: sum(x for n, x in w.items() if any(k in n for k in ('UpperArm', 'Forearm', 'Hand', 'Finger')))
    torso = surface(me, B, lambda w, m: 'body' in m and armk(w) < .5); allb = surface(me, B, lambda w, m: 'body' in m); sh, el, wr = J['L UpperArm'], J['L Forearm'], J['L Hand']; neck, pel = J['Neck'], J['Pelvis']; ax = sh[0] - .012; cy = pel[1] * .5 + J['Spine2'][1] * .5; zn = neck[2] - .012; pit = sh[2] - .115; NC = 44
    th = np.arange(NC) / NC * math.tau; D = [V3((math.sin(t), math.cos(t), 0)) for t in th]        # 0 が背中の中心、π が前
    zs = np.concatenate([np.linspace(hem, pit, 13)]); R = np.zeros((len(zs), NC))
    for i, z in enumerate(zs):
        C = V3((0, cy, z)); row = [cast([torso], C, d) or 0 for d in D]; R[i] = row
        w_ = float(np.clip((z - (pit - .075)) / .075, 0, 1))
        if w_ > 0: R[i] = [max(a, a + (min(cast([allb], C, d) or 0, (ax + .004) / max(abs(d.x), 1e-3)) - a) * w_) if abs(d.x) > .45 else a for a, d in zip(R[i], D)]
    for i in range(len(zs)):
        bad = R[i] < .04
        if bad.any(): R[i][bad] = np.interp(np.where(bad)[0], np.where(~bad)[0], R[i][~bad]) if (~bad).any() else R[i + 1][bad]
        # 凹んだ所は布が渡る
        pts = np.array([[R[i][j] * math.sin(th[j]), R[i][j] * math.cos(th[j])] for j in range(NC)]); sup = [max(p @ np.array([math.sin(t), math.cos(t)]) for p in pts) for t in th]; hull = np.array([min(sup[j] / max(math.cos(th[j] - th[k]), .05) for j in range(NC) if math.cos(th[j] - th[k]) > .3) for k in range(NC)]); R[i] = R[i] * (1 - hull_) + hull * hull_
    for i in range(len(zs) - 2, -1, -1): R[i] = np.maximum(R[i], R[i + 1] * (.955 if zs[i] > pel[2] + .05 else .995))      # 腰から下はまっすぐ落ちる
    R = ring_smooth(R, 3) + gap + .012 * loose * np.clip((pel[2] + .06 - zs) / .12, 0, 1)[:, None] * (.35 + .65 * np.clip(-np.cos(th), 0, 1)); sx = np.abs(np.sin(th)); lim = (ax + .012) / np.maximum(sx, 1e-3); top = np.clip((zs - (pit - .10)) / .10, 0, 1)[:, None]; R = R * (1 - top) + np.minimum(R, lim) * top
    P = [[V3((R[i][j] * D[j].x, cy + R[i][j] * D[j].y, zs[i])) for j in range(NC)] for i in range(len(zs))]
    # 肩：わきの高さの輪から首の輪へ、体の丸みに沿って閉じる
    nr = .082 * sh[0] / .20 + .006; ncy = neck[1] - .012; N_ = [V3((nr * d.x, ncy + nr * 1.04 * d.y, zn - .030 * max(0, -d.y) ** 2)) for d in D]; C = V3((0, cy, pit - .06)); K = 9; S_ = []
    for k in range(1, K + 1):
        u = k / K; row = []
        for j in range(NC):
            b = P[-1][j].lerp(N_[j], u) if k < K else N_[j]; d = (b - C).normalized(); r = cast([allb], C, d); p = b if r is None or k == K else C + d * max(r + gap, 0)
            if abs(p.x) > ax + .012: p = C + (p - C) * ((ax + .012) / abs(p.x))
            if k < K and p.z > zn + .004: p = b + V3((0, 0, .012))
            row.append(p)
        S_.append(row)
    for _ in range(3):
        for k in range(K - 1): up = P[-1] if k == 0 else S_[k - 1]; S_[k] = [S_[k][j] * .4 + (up[j] + S_[k + 1][j] + S_[k][j - 1] + S_[k][(j + 1) % NC]) * .15 for j in range(NC)]
    P += S_; return dict(P=P, NC=NC, nr=nr, ncy=ncy, C=C, th=th, D=D, ax=ax, cy=cy, pit=pit, zn=zn, sh=sh, el=el, wr=wr, neck=neck, pel=pel, allb=allb)

def solid(bm, P, cap=True):
    """輪の並びを、両端をふさいだ立体にする。"""
    V = [[bm.verts.new(p) for p in r] for r in P]; n = len(P[0])
    for a, b in zip(V, V[1:]):
        for c in range(n): bm.faces.new((a[c], a[(c + 1) % n], b[(c + 1) % n], b[c]))
    for ring, rev in ((V[0], True), (V[-1], False)):
        c = bm.verts.new(sum((v.co for v in ring), Vector()) / n)
        for q in range(n): f = (ring[q], ring[(q + 1) % n], c); bm.faces.new(f[::-1] if rev else f)

def melt(solids, voxel, target, soft):
    """重なった立体を1つの面に溶かし合わせ、つなぎ目をならして軽くする。soft(点) は 0〜1 のならす強さ。"""
    bm = bmesh.new()
    for P in solids: solid(bm, P)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); o = bpy.data.objects.new('melt', bpy.data.meshes.new('melt')); bpy.context.scene.collection.objects.link(o); bm.to_mesh(o.data); bm.free()
    def use(kind, **k):
        m = o.modifiers.new('m', kind); [setattr(m, a, b) for a, b in k.items()]; bpy.context.view_layer.update(); q = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = q
    use('REMESH', mode='VOXEL', voxel_size=voxel, use_smooth_shade=True)
    n = len(o.data.vertices); co = np.empty(n * 3); o.data.vertices.foreach_get('co', co); co = co.reshape(-1, 3); e = np.empty(len(o.data.edges) * 2, np.int64); o.data.edges.foreach_get('vertices', e); e = e.reshape(-1, 2); w = np.array([soft(p) for p in co])[:, None]; deg = np.bincount(e.ravel(), minlength=n)[:, None]
    def lap(c): t = np.zeros_like(c); np.add.at(t, e[:, 0], c[e[:, 1]]); np.add.at(t, e[:, 1], c[e[:, 0]]); return t / np.maximum(deg, 1) - c
    for it in range(60): co = co + lap(co) * (.5 * (w if it >= 8 else np.maximum(w, .6))); co = co - lap(co) * (.515 * (1 - w) * .6 if it < 8 else 0)       # 全体は縮まないようにならし、肩だけを強く
    o.data.vertices.foreach_set('co', co.ravel()); o.data.update(); use('DECIMATE', ratio=min(1, target / max(1, 2 * len(o.data.polygons))), use_collapse_triangulate=True); m = o.data; bpy.data.objects.remove(o); return m

def coat(me, J, B, idn):
    V3 = Vector; hood = idn == 'oilskin'; gap = .017; hem = J['Pelvis'][2] - (.115 if hood else .085); T = trunk_rows(me, J, B, gap, hem); P, nr, ncy, C, ax, cy, pit, zn, sh, el, wr, allb = (T[k] for k in ('P', 'nr', 'ncy', 'C', 'ax', 'cy', 'pit', 'zn', 'sh', 'el', 'wr', 'allb')); low = [[p + V3((0, 0, -.035)) for p in P[0]]]; arms = []; axis_ = {}
    for s in (1, -1):
        A, E, W = (V3((q[0] * s, q[1], q[2])) for q in (sh, el, wr)); d0 = (E - A).normalized(); st = A - d0 * .050; path = [(st + (E - st) * t, d0) for t in np.linspace(0, 1, 9)] + [(E + (W - E) * t, (W - E).normalized()) for t in np.linspace(.14, 1.10, 9)]; NS = 20; arm_ = surface(me, B, lambda w, m, q='L' if s > 0 else 'R': 'body' in m and sum(x for n, x in w.items() if q + ' ' in n and any(k in n for k in ('UpperArm', 'Forearm', 'Hand', 'Finger'))) > .35); RR = []; FR = []
        for i, (c, d) in enumerate(path):
            if 0 < i < len(path) - 1: d = ((path[i + 1][0] - path[i - 1][0])).normalized()
            u = d.cross(V3((0, 1, 0))).normalized(); v = u.cross(d).normalized(); FR.append((c, u, v)); RR.append([min(cast([arm_], c, (u * math.cos(a) + v * math.sin(a)).normalized(), .16) or 0, .092) for a in np.arange(NS) / NS * math.tau])
        RR = np.array(RR); cut = (len(path) - 2); RR[cut:] = RR[cut - 1]; RR[RR < .02] = np.nan; med = np.nanmedian(RR, 1); med = np.where(np.isnan(med), np.nanmedian(med), med); RR = np.where(np.isnan(RR), med[:, None], RR); RR = ring_smooth(RR, 3)
        for _ in range(3): RR[1:-1] = (RR[:-2] + 2 * RR[1:-1] + RR[2:]) / 4
        RR = np.maximum(RR, RR.mean(1, keepdims=True) * .9) + np.linspace(.013, .016, len(RR))[:, None]; RR[0] *= .80; RR[1] *= .92; arms.append([[c + (u * math.cos(a) + v * math.sin(a)) * RR[i][j] for j, a in enumerate(np.arange(NS) / NS * math.tau)] for i, (c, u, v) in enumerate(FR)]); axis_[s] = (A, E, W, d0)
    near = lambda p: max(0., 1 - max(0., min((Vector(p) - (axis_[s][0] + axis_[s][3] * .012)).length for s in (1, -1)) - .055) / .075); m_ = melt([low + P] + arms, .0095, 4300, near); bm = bmesh.new(); bm.from_mesh(m_); bpy.data.meshes.remove(m_)
    # 裾・袖口・首を開ける
    def cut_(co, no, F):
        F = [f for f in bm.faces if F(f.calc_center_median())]
        for v in {v for f in F for v in f.verts}:                             # 線の近くの点は線へ寄せ、細い三角形を作らない
            d = (v.co - co).dot(no)
            if abs(d) < .0065: v.co -= no * d
        g = bmesh.ops.bisect_plane(bm, geom=F + list({e for f in F for e in f.edges}) + list({v for f in F for v in f.verts}), dist=1e-4, plane_co=co, plane_no=no)
    cut_(V3((0, 0, hem)), V3((0, 0, 1)), lambda c: c.z < hem + .06 and abs(c.x) < .30); gone = [f for f in bm.faces if f.calc_center_median().z < hem and abs(f.calc_center_median().x) < .30]
    for s in (1, -1): A, E, W, _ = axis_[s]; d = (W - E).normalized(); co = E + (W - E) * .985; cut_(co, d, lambda c: (c - co).length < .13); gone += [f for f in bm.faces if (f.calc_center_median() - co).dot(d) > 0 and (f.calc_center_median() - co).length < .2]
    gone += [f for f in bm.faces if math.hypot(f.calc_center_median().x, f.calc_center_median().y - ncy) < nr * .97 and f.calc_center_median().z > zn - .055 and f.normal.z > .5]; bmesh.ops.delete(bm, geom=list(set(gone)), context='FACES'); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    ul = bm.loops.layers.uv.new('src'); sl = bm.verts.layers.int.new('sleeve'); pl = bm.verts.layers.int.new('patch'); bm.normal_update()
    # 縁の点を切り口の線の上にそろえる
    for v in {v for e in bm.edges if e.is_boundary for v in e.verts}:
        if abs(v.co.x) > .45: s = 1 if v.co.x > 0 else -1; A, E, W, _ = axis_[s]; d = (W - E).normalized(); v.co -= d * (v.co - (E + (W - E) * .985)).dot(d)
        elif v.co.z < hem + .03: v.co.z = hem
    bmesh.ops.dissolve_degenerate(bm, dist=.0012, edges=[e for e in bm.edges if e.is_boundary]); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    # 裾と袖口は内へ折り返す
    for e_ in [e for e in bm.edges if e.is_boundary and (abs((e.verts[0].co.z + e.verts[1].co.z) / 2 - hem) < .003 or abs(e.verts[0].co.x) > .45)]: e_.tag = True
    L = [e for e in bm.edges if e.tag]
    for e in L: e.smooth = False                                              # 折り目は角として光らせる
    ex = bmesh.ops.extrude_edge_only(bm, edges=L)['geom']; nv = [x for x in ex if isinstance(x, bmesh.types.BMVert)]
    for v in nv:
        if abs(v.co.x) > .45: s = 1 if v.co.x > 0 else -1; A, E, W, _ = axis_[s]; d = (W - E).normalized(); c = E + d * (v.co - E).dot(d); v.co += (c - v.co).normalized() * .011 - d * .022
        else: v.co += V3((-v.co.x, cy - v.co.y, 0)).normalized() * .013 + V3((0, 0, .022))
    # 画像の座標：胴は背中の中心、袖は腕の下で切る。折り返しは、裾の下へ開いた位置に置いて表と重ねない
    fold = set(nv)
    for f in bm.faces:
        f.smooth = True; c = f.calc_center_median(); s = 1 if c.x > 0 else -1; A, E, W, d0 = axis_[s]; al_ = (c - A).dot(d0); arm = abs(c.x) > ax - .02 and al_ > .004 and ((c - A) - d0 * al_).length < (.112 if al_ < .16 else .2); Q = []
        for l in f.loops:
            p = l.vert.co
            if arm:
                t = (p - E).dot((W - E).normalized()); d = d0 if t < 0 else (W - E).normalized(); u = d.cross(V3((0, 1, 0))).normalized(); w_ = p - (E if t >= 0 else A); a = math.atan2(w_.dot(V3((0, 1, 0))), w_.dot(u)); v_ = (E - A).length + t if t >= 0 else (p - A).dot(d0); Q.append([a, v_ + (.046 if l.vert in fold else 0)])
            else: Q.append([math.atan2(p.x, p.y - cy), p.z - (.046 if l.vert in fold else 0)])
        r0 = .070 if arm else .175
        if arm: Q = [[(q[0] - (0 if s > 0 else 0)), q[1]] for q in Q]
        lo = min(q[0] for q in Q)
        for q in Q:
            if q[0] - lo > math.pi: q[0] -= math.tau
        for l, q in zip(f.loops, Q): l[ul].uv = ((4 * s if arm else 0) + q[0] * r0, q[1])
        if arm:
            for v in f.verts: v[sl] = s
    # 襟（毛織り）と、下ろしたフード（防水）
    ang = np.linspace(math.radians(17), math.tau - math.radians(17), 34); dirs = [V3((math.sin(a + math.pi), math.cos(a + math.pi), 0)) for a in ang]; base = [V3((nr * d.x, ncy + nr * 1.04 * d.y, zn - .030 * max(0, -d.y) ** 2)) for d in dirs]
    if not hood: prof = [(-.004, -.006), (-.006, .018), (-.001, .036), (.010, .040), (.020, .030), (.034, .006), (.052, -.016), (.066, -.032), (.058, -.036)]
    else: prof = [(-.004, -.006), (-.004, .022), (.000, .040), (.008, .042), (.014, .030), (.016, .006), (.012, -.012)]
    L_ = []
    for o_, z_ in prof:
        row = []
        for d, b in zip(dirs, base):
            f = max(0, -d.y); w = 1 + .18 * f if not hood else 1; p = b + d * (o_ * w) + V3((0, 0, z_ - (.012 * f if z_ > 0 else 0)))
            if o_ > .025:                                                # 折り返した先は肩と胸の上に載せる
                e = (p - C).normalized(); r = cast([allb], C, e); p = C + e * max((p - C).length, (r or 0) + gap + .013)
            row.append(p)
        L_.append(row)
    grid(bm, L_, ul, 9, close=False, mark=sl, val=2)
    if hood:                                                              # 首の後ろにたまる布
        G_ = []
        for i, a in enumerate(np.linspace(0, math.tau, 11)):
            row = []
            for t in np.linspace(-1, 1, 19):
                b_ = t * math.radians(118); d = V3((math.sin(b_), math.cos(b_), 0)); th_ = (.034 * math.cos(t * math.pi / 2) ** .6 + .004); c = V3((0, ncy, zn - .004)) + d * (nr + .020 + .012 * math.cos(t * 1.5)) + V3((0, 0, .004 - .030 * abs(t) ** 2)); row.append(c + d * math.cos(a) * th_ * 1.15 + V3((0, 0, 1)) * math.sin(a) * th_ * (1.15 if math.sin(a) > 0 else 1.7))
            G_.append(row)
        grid(bm, G_, ul, 12, close=False, flip=True, mark=sl, val=2)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.normal_update(); O = bpy.data.objects.new('g_' + idn, bpy.data.meshes.new('g_' + idn)); bpy.context.scene.collection.objects.link(O); [O.vertex_groups.new(name=g.name) for g in me.vertex_groups]; bm.to_mesh(O.data); bm.free(); O.data.materials.append(bpy.data.materials.new('shell_' + idn)); O.data.uv_layers.active = O.data.uv_layers['src']
    k = sh[0] / .20
    for s in (1, -1): patch(O, s * .098 * k, hem + .035, hem + (.165 if hood else .150), .118 * k, .009, .28, 7, 7)
    # ボタン：前に2列（毛織り）／1列の留め具（防水）
    bm = bmesh.new(); bm.from_mesh(O.data); tree = BVHTree.FromBMesh(bm); ul = bm.loops.layers.uv['src']; O.data.materials.append(bpy.data.materials.new('shell_button')); r = .0060 if hood else .0105; zt = zn - (.075 if hood else .130)
    for x in ((0,) if hood else (-.042, .042)):
        for z in np.linspace(hem + .05, zt, 5 if not hood else 6):
            h = tree.ray_cast(V3((x, -1, z)), V3((0, 1, 0)))
            if h[0] is None: continue
            n_ = h[1]; u = n_.cross(V3((0, 0, 1))).normalized(); v = u.cross(n_); c = bm.verts.new(h[0] + n_ * .0056); rim = [bm.verts.new(h[0] + n_ * .0060 + (u * math.cos(a) + v * math.sin(a)) * r) for a in np.arange(9) / 9 * math.tau]; low = [bm.verts.new(q.co - n_ * .009 + (q.co - c.co) * .08) for q in rim]
            for q in [c] + rim + low: q[bm.verts.layers.int['patch']] = 1
            for i in range(9):
                j = (i + 1) % 9
                for F in ((c, rim[i], rim[j]), (rim[i], low[i], low[j]), (rim[i], low[j], rim[j])):
                    f = bm.faces.new(F); f.material_index = 1; f.smooth = True; f.normal_update()
                    if f.normal.dot(n_ if F[0] == c else (rim[i].co + rim[j].co) / 2 - c.co) < 0: f.normal_flip()
                    for l in f.loops: w = l.vert.co - c.co; l[ul].uv = (15 + x * 3 + w.dot(u) * (1 if l.vert not in low else 1.4), z * 3 + w.dot(v) * (1 if l.vert not in low else 1.4))
    bm.to_mesh(O.data); bm.free(); hide_under(me, O, idn, .030, .09, skip=[V3((s * sh[0], sh[1], sh[2])) for s in (1, -1)], band=(hem + .040, zn - .034, wr[2] + .04), arms=[tuple(V3((q[0] * s, q[1], q[2])) for q in (sh, el, wr)) for s in (1, -1)]); print('@@ 服', idn, len(O.data.polygons)); return O

def hide_under(me, G, idn, rim_=.017, far=.06, skip=(), band=None, arms=()):
    """布のすぐ下にあり、縁から離れている体の面に、隠れる印を付ける。"""
    from mathutils.kdtree import KDTree
    bm = bmesh.new(); bm.from_mesh(G.data); bm.normal_update(); rim = [((e.verts[0].co + e.verts[1].co) / 2).copy() for e in bm.edges if e.is_boundary and not any((e.verts[0].co - k).length < .15 for k in skip)]; tree = BVHTree.FromBMesh(bm); bm.free(); kd = KDTree(max(1, len(rim))); [kd.insert(p, i) for i, p in enumerate(rim)]; kd.balance()
    names = [s.material.name for s in me.material_slots]; bm = bmesh.new(); bm.from_mesh(me.data); bm.normal_update(); lay = bm.faces.layers.int.get('cover') or bm.faces.layers.int.new('cover'); n = 0
    def under(p, d): h = tree.ray_cast(p + d * .0005, d, far); return h[0] is not None
    edge = lambda p: kd.find(p)[2] < rim_
    ok = {v: under(v.co, v.normal) and not edge(v.co) for v in bm.verts}
    for f in bm.faces:
        if 'body' in names[f.material_index] and all(ok[v] for v in f.verts) and under(f.calc_center_median(), f.normal): f[lay] |= BIT[idn]; n += 1
    if band:                                                                  # 閉じた上着の内側に入る胴は、すべて隠す（手は除く）
        gi = {g.index for g in me.vertex_groups if any(k in g.name for k in ('Forearm', 'Hand', 'Finger'))}; dl = bm.verts.layers.deform.verify()
        for f in bm.faces:
            if 'body' in names[f.material_index] and all(band[0] < v.co.z < band[1] for v in f.verts) and max(sum(x for g, x in v[dl].items() if g in gi) for v in f.verts) < .3: f[lay] |= BIT[idn]
    for A, E, W in arms:                                                      # 袖の中の腕は、手首の手前 4cm まで全部隠す。ひじを深く曲げた時に肌や下の袖が出ないように
        d = (W - E).normalized(); L_ = (W - E).length; u = (E - A).normalized()
        for f in bm.faces:
            if 'body' not in names[f.material_index]: continue
            def inside(p):
                t = (p - E).dot(d); a = (p - A).dot(u); return (t >= 0 and t < L_ - .040 and ((p - E) - d * t).length < .13) or (t < 0 and a > .02 and ((p - A) - u * a).length < .15)
            if all(inside(v.co) for v in f.verts): f[lay] |= BIT[idn]
    for f in bm.faces:                                                        # 肩まわりは、腕を下ろした時に下の服が出やすいので必ず隠す
        c = f.calc_center_median()
        if skip and 'body' in names[f.material_index] and any((c - k).length < .155 for k in skip) and math.hypot(c.x, c.y) > .092: f[lay] |= BIT[idn]
    bm.to_mesh(me.data); bm.free(); print('@@   隠れる体の面', n)

def wool_cap(me, J, B):
    """毛糸の帽子：頭の丸みに沿う筒。裾は二重に折り返す。"""
    V3 = Vector; head = surface(me, B, lambda w, m: 'head' in m); e = (V3(J['LEye']) + V3(J['REye'])) / 2; C = e + V3((0, .088, .010)); NC = 36; th = np.arange(NC) / NC * math.tau; low = lambda c: e.z + .017 - .030 * c; R = []; K = 11; dirs = []
    for k in range(K):
        row = []; dr = []
        for t in th:
            d = V3((math.sin(t), math.cos(t), 0)); rb = .098; a0 = math.atan2(low(d.y) - C.z, rb); a = a0 + (math.radians(86) - a0) * (k / (K - 1)) ** 1.08; q = (d * math.cos(a) + V3((0, 0, math.sin(a)))).normalized(); dr.append(q); row.append(cast([head], C, q, .3) or .1)
        R.append(row); dirs.append(dr)
    R = np.array(R); ear = np.clip((np.abs(np.sin(th)) - .55) / .2, 0, 1) * (np.cos(th) > -.75); R0 = R.copy(); R = np.where(ear > 0, np.minimum(R, np.median(R[:, ear == 0], 1, keepdims=True) * .92), R); R = ring_smooth(R, 4); R = np.maximum(R, np.where(ear > 0, 0, R0))      # 耳の出っ張りはならし、額と後頭部は縮めない
    for _ in range(2): R[1:-1] = (R[:-2] + 2 * R[1:-1] + R[2:]) / 4
    up = np.linspace(0, 1, K)[:, None]; R = R + .0085 + .010 * up ** 2; P = [[C + dirs[k][j] * R[k][j] for j in range(NC)] for k in range(K)]; fold = [[P[0][j].lerp(P[2][j], t) + (V3((P[0][j].x - C.x, P[0][j].y - C.y, 0))).normalized() * o for j in range(NC)] for t, o in ((.0, -.007), (-.03, .0), (.0, .0065), (.5, .0085), (.97, .0080), (1.06, .0035), (1.0, -.001))]
    bm = bmesh.new(); ul = bm.loops.layers.uv.new('src'); V = grid(bm, fold + P[3:], ul, 0); tip = bm.verts.new(C + V3((0, 0, R[-1].mean() + .001)))
    for j in range(NC):
        f = bm.faces.new((V[-1][j], V[-1][(j + 1) % NC], tip)); f.smooth = True
        for l in f.loops: l[ul].uv = (3 + (l.vert.co.x - C.x), (l.vert.co.y - C.y))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bmesh.ops.triangulate(bm, faces=bm.faces[:]); O = bpy.data.objects.new('g_wool_cap', bpy.data.meshes.new('g_wool_cap')); bpy.context.scene.collection.objects.link(O); [O.vertex_groups.new(name=g.name) for g in me.vertex_groups]; bm.to_mesh(O.data); bm.free(); O.vertex_groups['Bip01 Head'].add(range(len(O.data.vertices)), 1., 'REPLACE'); O.data.materials.append(bpy.data.materials.new('shell_wool_cap')); print('@@ 服 wool_cap', len(O.data.polygons)); return O

OVER = {'work_vest': 1 << 20, 'canvas_bag': 1 << 21}; BIT_ALL = {**BIT, **{k + '_over': v for k, v in OVER.items()}}

def over(Wr, coat_):
    """上着の上に着る形：ベストと肩ひもを、上着の外まで押し出した写し。画像は元と共有する。"""
    from mathutils.kdtree import KDTree
    O = Wr.copy(); O.data = Wr.data.copy(); O.name = 'over'; bpy.context.scene.collection.objects.link(O); bm = bmesh.new(); bm.from_mesh(O.data); wl = bm.faces.layers.int['wear']; pl = bm.verts.layers.int.get('patch'); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[wl] not in (BIT['work_vest'], BIT['canvas_bag'])], context='FACES'); bm.normal_update()
    def tree_of(o, pick=None): q = bmesh.new(); q.from_mesh(o.data); w = q.faces.layers.int.get('wear'); (pick is not None) and bmesh.ops.delete(q, geom=[f for f in q.faces if not pick(f, w)], context='FACES'); t = BVHTree.FromBMesh(q); q.free(); return t
    q = bmesh.new(); q.from_mesh(coat_.data); sl = q.verts.layers.int['sleeve']; full = BVHTree.FromBMesh(q); bmesh.ops.delete(q, geom=[f for f in q.faces if any(v[sl] for v in f.verts)], context='FACES'); coat_t = BVHTree.FromBMesh(q); bmesh.ops.delete(q, geom=q.faces[:], context='FACES'); q.free(); q = bmesh.new(); q.from_mesh(coat_.data); sl = q.verts.layers.int['sleeve']; bmesh.ops.delete(q, geom=[f for f in q.faces if any(abs(v[sl]) == 1 for v in f.verts)], context='FACES'); full = BVHTree.FromBMesh(q); q.free()
    def push(verts, trees, clear):
        lip = {v for v in verts if not (pl and v[pl]) and any(e.is_boundary for e in v.link_edges) and any(e.other_vert(v) in verts and not any(x.is_boundary for x in e.other_vert(v).link_edges) for e in v.link_edges)}; base = [v for v in verts if not (pl and v[pl]) and v not in lip]; kd = KDTree(len(base)); [kd.insert(v.co, i) for i, v in enumerate(base)]; kd.balance(); nb = {v: [e.other_vert(v) for e in v.link_edges if e.other_vert(v) in verts and e.other_vert(v) not in lip and not (pl and e.other_vert(v)[pl])] for v in base}; N = {}; G = {}
        for v in base: d = Vector((v.co.x, v.co.y - .01, max(0, v.co.z - 1.30) * .8)); N[v] = (d.normalized() if d.length > .02 else v.normal.copy())
        for v in base:
            n = N[v]; far = None
            for t in trees:
                h = t.ray_cast(v.co + n * .09, -n, .13)
                if h[0] is not None: far = max(far if far is not None else -1, .09 - h[3])
            G[v] = far
        for _ in range(40):                                                    # 当たらなかった所は、まわりの値で埋める
            miss = [v for v in base if G[v] is None]
            if not miss: break
            new = {v: [G[o] for o in nb[v] if G[o] is not None] for v in miss}
            for v, a in new.items(): G[v] = sum(a) / len(a) if a else None
        for v in base: G[v] = .018 if G[v] is None else G[v]
        raw = dict(G)
        for _ in range(8): G = {v: .4 * G[v] + .6 * (sum(G[o] for o in nb[v]) / len(nb[v]) if nb[v] else G[v]) for v in base}
        up = {v: max(0, raw[v] - G[v]) for v in base}
        for _ in range(3): up = {v: max(up[v], .75 * max([up[o] for o in nb[v]] or [0])) for v in base}
        mv = {v: N[v] * max(G[v] + min(up[v], .02) + clear, .004) for v in base}
        for v in verts:
            if v not in mv: mv[v] = mv[base[kd.find(v.co)[1]]]
        for v, d in mv.items(): v.co += d
    vest = {v for f in bm.faces if f[wl] == BIT['work_vest'] for v in f.verts}; strap = {v for f in bm.faces if f[wl] == BIT['canvas_bag'] for v in f.verts}; push(vest, [coat_t], .0065)
    for f in bm.faces: f[wl] = OVER['work_vest'] if f[wl] == BIT['work_vest'] else OVER['canvas_bag']
    bm.to_mesh(O.data); push(strap, [full, tree_of(O, lambda f, w: f[w] == OVER['work_vest'])], .008); bm.to_mesh(O.data); bm.free(); return O

MAKE = {'work_vest': work_vest, 'canvas_bag': canvas_bag, 'wool_cap': wool_cap, 'wool_coat': lambda me, J, B: coat(me, J, B, 'wool_coat'), 'oilskin': lambda me, J, B: coat(me, J, B, 'oilskin')}

def make(me, J, B, ids):
    """服を全部作り、画像の組ごとに1つの物（面の印 wear つき）にまとめて返す。"""
    attr(me, 'cover'); attr(me, 'wear'); W = {}
    for i in ids:
        G = MAKE[i](me, J, B, (W['Wear'],) if 'Wear' in W else ()) if i == 'canvas_bag' else MAKE[i](me, J, B); a = attr(G, 'wear'); a.data.foreach_set('value', np.full(len(G.data.polygons), BIT[i], np.int32)); c = attr(G, 'cover'); c.data.foreach_set('value', np.zeros(len(G.data.polygons), np.int32)); k = i if i in SHEETS else 'Wear'; W[k] = B.join(W[k], G) if k in W else G
    if all(c in ids for c in SHEETS):
        a = me.data.attributes['cover']; v = np.zeros(len(me.data.polygons), np.int32); a.data.foreach_get('value', v); both = (v & COATS) == COATS; v = np.where(both, (v & ~COATS) | COATS, v & ~COATS); v = np.where(both, v & ~BIT['work_vest'] | (v & BIT['work_vest']), v); a.data.foreach_set('value', v.astype(np.int32))
    return W

def fit(me):
    """服の重みを決め直す。布は体の表面から、ポケットは布の面から補間して写すので、曲げてもねじっても下と一緒に動く。"""
    from mathutils.interpolate import poly_3d_calc
    bm = bmesh.new(); bm.from_mesh(me.data); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); dl = bm.verts.layers.deform.verify(); wl = bm.faces.layers.int['wear']; pl = bm.verts.layers.int.get('patch'); sl = bm.verts.layers.int.get('sleeve'); gn = {g.index: g.name for g in me.vertex_groups}; ARM = ('UpperArm', 'Forearm', 'Hand', 'Finger'); arm = {i for i, n in gn.items() if any(k in n for k in ARM + ('Head', 'Jaw', 'Eye'))}; side = {q: {i for i, n in gn.items() if f' {q} ' in n and any(k in n for k in ARM + ('Clavicle',))} for q in 'LR'}
    part = lambda f, G: sum(x for v in f.verts for g, x in v[dl].items() if g in G) / len(f.verts); body = [f for f in bm.faces if not f[wl] and f.material_index == 0]; trunk = [f for f in body if part(f, arm) < .5]; of = lambda b: [f for f in bm.faces if f[wl] == b]; vs = lambda F: {v for f in F for v in f.verts}; pk = lambda v: bool(pl and v[pl]); done = []
    def copy(src, dst):
        ix = {}; idx = [[ix.setdefault(v, len(ix)) for v in f.verts] for f in src]
        if not idx: return
        tree = BVHTree.FromPolygons([v.co for v in ix], idx); new = {}
        for v in dst:
            p, _, i, _ = tree.find_nearest(v.co)
            if p is None: continue
            f = src[i]; w = {}
            for a, k in zip(f.verts, poly_3d_calc([a.co for a in f.verts], p)):
                for g, x in a[dl].items(): w[g] = w.get(g, 0) + max(k, 0) * x
            new[v] = w
        put(new); done.append(len(new))
    def put(new):
        for v, w in new.items():
            w = sorted(w.items(), key=lambda q: -q[1])[:4]; s = sum(x for _, x in w) or 1; v[dl].clear()
            for g, x in w: v[dl][g] = x / s
    def smooth(V, it):
        for _ in range(it):
            new = {}
            for v in V:
                w = {g: x * .5 for g, x in v[dl].items()}; nb = [e.other_vert(v) for e in v.link_edges]
                for o in nb:
                    for g, x in o[dl].items(): w[g] = w.get(g, 0) + .5 * x / len(nb)
                new[v] = w
            put(new)
    for b in (BIT['work_vest'], BIT['canvas_bag']):
        F = of(b); V = vs(F)
        if b == BIT['canvas_bag']: copy(trunk, V)
        else: copy(trunk, {v for v in V if not pk(v)}); copy([f for f in F if not any(pk(v) for v in f.verts)], {v for v in V if pk(v)})
    cloth = None
    for c in SHEETS:
        F = of(BIT[c]); V = vs(F)
        if not F: continue
        t = {v for v in V if not pk(v) and v[sl] in (0, 2)}; copy(trunk, t); lo_ = min(v.co.z for v in t); hi_ = max(v.co.z for v in t); up_ = {v for v in t if v[sl] == 0 and v.co.z > lo_ + (hi_ - lo_) * .60 and abs(v.co.x) > .085}; copy(body, up_); smooth({v for v in t if v.co.z < lo_ + .22}, 14)
        for q, s in (('L', 1), ('R', -1)): copy([f for f in body if part(f, side[q]) > .12 or f.calc_center_median().x * s > .13], {v for v in V if v[sl] == s})
        smooth({v for v in V if not pk(v)}, 5); smooth(up_ | {v for v in V if abs(v[sl]) == 1 and abs(v.co.x) < .30}, 8)
        copy([f for f in F if not any(pk(v) for v in f.verts)], {v for v in V if pk(v)}); cloth = cloth or [f for f in F if not any(pk(v) or v[sl] for v in f.verts)]
    for b in OVER.values():
        F = of(b); V = vs(F)
        if not F or not cloth: continue
        copy(cloth, {v for v in V if not pk(v)}); copy([f for f in F if not any(pk(v) for v in f.verts)], {v for v in V if pk(v)})
    bm.to_mesh(me.data); bm.free(); return done

def split(o, name):
    """仕上がった形を、頭・体（隠れ方ごと）・服ごとの部品に分ける。名前の後ろの数は隠れる服の印の合計。"""
    d = o.data; cov = np.zeros(len(d.polygons), np.int32); wear = cov.copy(); d.attributes['cover'].data.foreach_get('value', cov); d.attributes['wear'].data.foreach_get('value', wear); mi = np.array([p.material_index for p in d.polygons]); key = {}
    need = np.zeros(len(d.polygons), np.int32); 'need' in d.attributes and d.attributes['need'].data.foreach_get('value', need); nd = lambda i: f'_n{need[i]}' if need[i] else ''
    for i in range(len(d.polygons)): key.setdefault(('Wear', next(k for k, v in BIT_ALL.items() if v == wear[i]) + (f'_h{cov[i]}' if cov[i] else '') + nd(i)) if wear[i] else ('Head', int(cov[i])) if mi[i] == 1 else ('Body', str(cov[i]) + nd(i)), []).append(i)
    N = np.empty(len(d.loops) * 3, np.float32); d.corner_normals.foreach_get('vector', N); N = N.reshape(-1, 3); out = []
    for k, F in key.items():
        q = o.copy(); q.data = d.copy(); q.name = q.data.name = f'{name}_{k[0]}_{k[1]}'; bpy.context.scene.collection.objects.link(q); S_ = set(F); bm = bmesh.new(); bm.from_mesh(q.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in S_], context='FACES'); bm.to_mesh(q.data); bm.free()
        L = [l for i in F for l in d.polygons[i].loop_indices]; q.data.shade_smooth(); q.data.normals_split_custom_set(N[L].tolist())            # 分けた境いで光が途切れないよう、元の法線を保つ
        m = d.materials[d.polygons[F[0]].material_index]; q.data.materials.clear(); q.data.materials.append(m); q.data.polygons.foreach_set('material_index', np.zeros(len(F), np.int32)); out.append(q)
    bpy.data.objects.remove(o); return out
