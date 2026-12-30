"""渡された銃の、作りの粗を消す（外の形は変えない）。adopt.py から使う。
・画像の空いた所に小さな区画を作り、照準・ピン・すき間の奥の面だけをそこへ移す（区画の色は tone.py が塗る）
・横から向こうが透けるすき間の内側に、暗い面を足す。座標は元の blend（前 +Y、上 +Z、メートル）"""
import bpy, bmesh, json, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
box = lambda x0, x1, y0, y1, z0, z1: lambda mn, mx: x0 <= (mn[0] + mx[0]) / 2 <= x1 and y0 <= (mn[1] + mx[1]) / 2 <= y1 and z0 <= (mn[2] + mx[2]) / 2 <= z1
RULE = {'assault_ak': {'body': [('sight', box(-20, 20, 214, 290, 72, 92)), ('sight', box(-20, 20, 570, 605, 71, 92)), ('sight', lambda mn, mx: abs(mn[1] - 218.6) < .4 and abs(mx[2] - 77.8) < .4)]},
        'pistol_45': {'frame': [('pin', lambda mn, mx: mx[0] - mn[0] < .6 and 10.3 < abs(mn[0] + mx[0]) / 2 < 11.1 and mx[1] - mn[1] < 6 and mx[2] - mn[2] < 6 and not (45 < mn[1] < 56))], 'slide': [('sight', box(-9, 9, 5, 30, 49.5, 57)), ('sight', box(-6, 6, 165, 193, 50, 57))]},
        'pistol': {'slide': [('sight', lambda mn, mx: mx[2] > 74 and mx[2] - mn[2] > 3.6 and mx[1] - mn[1] < 40 and ((mn[1] + mx[1]) / 2 < 5 or (mn[1] + mx[1]) / 2 > 125))]},
        'revolver': {'body': [('sight', box(-10, 10, 34, 41.5, 31, 38)), ('sight', box(-3, 3, 116, 149, 31.6, 38))]}}
FILL = {'pistol_45': 'frame'}
MARK = {'pistol': {'rail': (0, .016, .0746)}}   # 目印の置き直し（元の座標）。rail は照準器を載せる場所なので、下側の溝ではなく遊底の上へ
def parts(bm):
    seen = set()
    for f in bm.faces:
        if f.index in seen: continue
        st = [f]; seen.add(f.index); P = []
        while st:
            g = st.pop(); P.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen: seen.add(h.index); st.append(h)
        yield P
def patches(ms, names):
    """どの面も使っていない所から、名前ごとに 96x96 画素の区画を選ぶ。"""
    N = 128; o = np.zeros((N, N), bool)
    for m in ms:
        u = m.data.uv_layers.active.data
        for p in m.data.polygons: q = [u[l].uv for l in p.loop_indices]; a = [int(min(v[i] for v in q) * N) - 1 for i in (0, 1)]; b = [int(max(v[i] for v in q) * N) + 2 for i in (0, 1)]; o[max(0, a[1]):b[1], max(0, a[0]):b[0]] = True
    r = {}
    for n in names:
        for y in range(1, N - 9):
            x = next((x for x in range(50, N - 9) if not o[y:y + 8, x:x + 8].any()), None)
            if x: o[y:y + 8, x:x + 8] = True; r[n] = [(x + 1) / N, (y + 1) / N, 6 / N]; break
        else: raise RuntimeError('画像に空きが無い ' + n)
    return r
def gaps(ms):
    """x 方向に見通せる細いすき間を、行ごとの (z, y0, y1) で返す（mm）。"""
    V, F = [], []
    for o in ms: b = len(V); V += [o.matrix_world @ v.co for v in o.data.vertices]; F += [[b + i for i in p.vertices] for p in o.data.polygons]
    T = BVHTree.FromPolygons(V, F); hit = lambda y, z: T.ray_cast(Vector((-.1, y / 1000, z / 1000)), Vector((1, 0, 0)))[0] is not None
    def runs(y0, y1, z, st=.1):
        r = []; s = None
        for i in range(int((y1 - y0) / st) + 1):
            y = y0 + i * st; h = hit(y, z)
            if not h and s is None: s = y
            if h and s is not None: r.append((s, y)); s = None
        return [q for q in r if q[0] > y0]       # 左右とも形にはさまれた所だけ
    A = [(z, *max(q, key=lambda t: t[1] - t[0])) for z in np.arange(6.8, 17.7, .7) if (q := runs(-19, 8, z))]
    B = [(z, *q[0]) for z in np.arange(-12, 11, .8) if (q := [t for t in runs(56, 73, z) if t[1] - t[0] < 6.5])]
    return {'握りの安全装置': A, '引き金の後ろ': B, '遊底と枠の合わせ目': [(28.7, 5.6, 148.3), (29.5, 5.6, 148.3)]}
def setup(name, ms, out):
    R = RULE.get(name, {}); names = sorted({n for v in R.values() for n, _ in v} | ({'dark'} if name in FILL else set())); P = patches(ms, names) if names else {}; json.dump(P, open(out / 'patch.json', 'w')); G = gaps(ms) if name in FILL else {}
    for k, v in G.items(): print('@@ すき間', k, len(v), '行', 'z %.1f..%.1f 幅 最大 %.1f mm' % (v[0][0], v[-1][0], max(q[2] - q[1] for q in v)) if v else 'なし')
    return dict(rule=R, patch=P, gaps=G, name=name)
def apply(C, nm, me, W):
    """me = 部品の形（部品の座標）、W = 部品の位置。"""
    if nm not in C['rule'] and FILL.get(C['name']) != nm: return
    bm = bmesh.new(); bm.from_mesh(me); uv = bm.loops.layers.uv.active; bm.faces.index_update(); w = lambda v: (W @ v.co) * 1000; cnt = {}
    def put(faces, key):
        x, y, s = C['patch'][key]; c = [w(v) for f in faces for v in f.verts]; lo = [min(q[i] for q in c) for i in range(3)]; sz = max(max(q[i] for q in c) - lo[i] for i in range(3)) or 1
        for f in faces:
            n = f.normal; a = max(range(3), key=lambda i: abs(n[i])); i, j = [k for k in range(3) if k != a]
            for l in f.loops: q = w(l.vert); l[uv].uv = (x + (q[i] - lo[i]) / sz * s, y + (q[j] - lo[j]) / sz * s)
    for P in list(parts(bm)):
        vs = [w(v) for f in P for v in f.verts]; mn = [min(v[i] for v in vs) for i in range(3)]; mx = [max(v[i] for v in vs) for i in range(3)]
        for key, ok in C['rule'].get(nm, []):
            if ok(mn, mx): put(P, key); cnt[key] = cnt.get(key, 0) + 1; break
    if FILL.get(C['name']) == nm:
        I = W.inverted(); new = []
        for rows in C['gaps'].values():
            for a, b in zip(rows, rows[1:]):
                if b[0] - a[0] > 1.2: continue
                e = .5 if a[2] - a[1] < 100 else 0; q = [bm.verts.new(I @ (Vector((0, y, z)) / 1000)) for y, z in ((a[1] - e, a[0]), (a[2] + e, a[0]), (b[2] + e, b[0]), (b[1] - e, b[0]))]; r = [bm.verts.new(v.co) for v in q]; new += [bm.faces.new(q), bm.faces.new(r[::-1])]
        bm.normal_update(); put(new, 'dark'); cnt['すき間の面'] = len(new) * 2
    bm.to_mesh(me); bm.free(); me.update(); print('@@ 直した', nm, cnt)
