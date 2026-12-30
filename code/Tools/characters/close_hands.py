"""覗いて狙う時だけ使う、近接用の手と前腕。今の骨の関節の位置を基準に、骨・肉・腱・爪の厚みを式で重ねて細かい形を作る（外の素材は使わない）。
  blender -b work/SurvivorM.blend --python close_hands.py -- 出力.blend"""
import bpy, bmesh, math, os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector as V
import tailor as T
U = lambda v: np.asarray(v, float) / np.linalg.norm(v)

def frame(J):
    """左手の向き：f 指先、n 手の甲、a 人差し指から小指へ。"""
    P = {k[2:]: np.array(J[k]) for k in J if k.startswith('L ')}; W = P['Hand']; f = U(P['Finger2'] - W); a = P['Finger4'] - P['Finger1']; a = U(a - f * (a @ f)); n = np.cross(f, a); n = n if n[0] > 0 else -n; return P, W, f, n, a

PROF = np.array([  # 位置(付け根0・第二関節1・第一関節2・先3) 横 甲側 腹側
    (-.25, .0112, .0100, .0112), (0, .0108, .0104, .0108), (.35, .0097, .0088, .0108), (.65, .0095, .0082, .0104), (.88, .0101, .0092, .0090), (1.0, .0104, .0097, .0084), (1.12, .0100, .0091, .0087), (1.45, .0089, .0074, .0097), (1.75, .0087, .0072, .0088), (1.95, .0090, .0077, .0076), (2.08, .0089, .0074, .0078), (2.35, .0089, .0067, .0094), (2.62, .0087, .0063, .0094), (2.80, .0081, .0058, .0084), (2.92, .0070, .0050, .0068), (3.0, .0058, .0042, .0055)])
SIZE = {1: 1.0, 2: 1.03, 3: .97, 4: .85, 0: 1.17}

def chain(P, i, n, a, f, k):
    """指1本の関節と、甲の向き・横の向き。"""
    p = [P[f'Finger{i}'], P[f'Finger{i}1'], P[f'Finger{i}2']]; d = U(p[2] - p[1]); tip = p[2] + d * {0: .0285, 1: .0235, 2: .0250, 3: .0240, 4: .0205}[i] * k; p.append(tip)
    up = n if i else U(n * .50 - a * .86); up = U(up - d * (up @ d)); return p, up, U(np.cross(d, up))

def smin(a, b, k): h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b * (1 - h) + a * h - k * h * (1 - h)

class Field:
    def __init__(s, lo, hi, h): s.h, s.lo = h, np.array(lo); s.n = np.ceil((np.array(hi) - lo) / h).astype(int) + 1; s.d = np.full(s.n, .05, np.float32); print('@@ 格子', s.n, flush=True)
    def box(s, pts, pad):
        a = np.clip(((np.min(pts, 0) - pad - s.lo) / s.h).astype(int), 0, s.n - 1); b = np.clip(((np.max(pts, 0) + pad - s.lo) / s.h).astype(int) + 1, 1, s.n); g = np.stack(np.meshgrid(*[s.lo[i] + np.arange(a[i], b[i]) * s.h for i in range(3)], indexing='ij'), -1); return tuple(slice(x, y) for x, y in zip(a, b)), g
    def tube(s, pts, sec, up, k, pad=.03, blend=True):
        """折れ線に沿う、断面が横・甲側・腹側で違う管。sec(線の上の位置 0..本数) が太さを返す。"""
        sl, g = s.box(pts, pad); best = np.full(g.shape[:3], 9., np.float32); m = len(pts) - 1
        for i in range(m):
            a, b = pts[i], pts[i + 1]; e = b - a; L = np.linalg.norm(e); e = e / L; q = g - a; t = q @ e; u = np.clip(t / L, 0 if i else -9, 1 if i < m - 1 else 9); uc = np.clip(u, 0, 1); r = q - (uc * L)[..., None] * e; upv = up(i, uc) if callable(up) else up; upv = upv - e * (upv @ e)[..., None] if np.ndim(upv) > 1 else U(upv - e * (upv @ e)); side = np.cross(e, upv); y = (r * upv).sum(-1); x = (r * side).sum(-1); z = r @ e
            w, hd, hp = sec(i + uc); hh = np.where(y > 0, hd, hp); rr = np.sqrt((x / w) ** 2 + (y / hh) ** 2 + (z / np.minimum(w, hh)) ** 2); d = (rr - 1) * np.minimum(w, hh); best = np.minimum(best, d)
        s.d[sl] = smin(s.d[sl], best, k) if blend else np.minimum(s.d[sl], best)
    def ball(s, c, R, ax, k, carve=False):
        """傾いた楕円体。ax は3つの軸。carve は削る。"""
        sl, g = s.box([c], max(R) + .02); q = (g - c) @ np.array(ax).T; d = (np.sqrt(((q / np.array(R)) ** 2).sum(-1)) - 1) * min(R); s.d[sl] = -smin(-s.d[sl], d, k) if carve else smin(s.d[sl], d, k)
    def mesh(s, name, iso=0.):
        import openvdb as vdb
        g = vdb.FloatGrid(.05); g.copyFromArray(s.d); p, tri, quad = g.convertToPolygons(isovalue=iso, adaptivity=0.); m = bpy.data.meshes.new(name); m.from_pydata((p * s.h + s.lo).tolist(), [], [list(map(int, q)) for q in quad] + [list(map(int, q)) for q in tri]); o = bpy.data.objects.new(name, m); bpy.context.scene.collection.objects.link(o); m.shade_smooth(); v = np.array([x.co for x in m.vertices]); nn = nrm(o); assert ((v - v.mean(0)) * nn).sum(1).mean() > 0, '面が裏返し'; return o

def curve(pts, n=80):
    """なめらかな曲線（Catmull-Rom）。"""
    P = [np.array(p) for p in pts]; P = [2 * P[0] - P[1]] + P + [2 * P[-1] - P[-2]]; out = []
    for i in range(1, len(P) - 2):
        for t in np.linspace(0, 1, n // (len(P) - 3), endpoint=False): out.append(.5 * (2 * P[i] + (P[i + 1] - P[i - 1]) * t + (2 * P[i - 1] - 5 * P[i] + 4 * P[i + 1] - P[i + 2]) * t ** 2 + (3 * P[i] - P[i - 1] - 3 * P[i + 1] + P[i + 2]) * t ** 3))
    return np.array(out + [P[-2]])

def sculpt(J, k=1., slim=1., voxel=.0008, iso=0.):
    P, W, f, n, a = frame(J); E = P['Forearm']; fa = U(W - E); top = W - fa * .150; allp = [P[x] for x in P if x.startswith('Finger')] + [W, top]; F = Field(np.min(allp, 0) - .05, np.max(allp, 0) + .05, voxel); C = {}; R = lambda *v: tuple(np.array(v) * k * slim)
    na = U(n - fa * (n @ fa))
    # 前腕と手首：手首は平たく、ひじへ向かって筋肉が太る
    fs = np.array([(0, .0292, .0185, .0195), (1, .0278, .0190, .0200), (2, .0300, .0215, .0230), (3, .0345, .0260, .0285), (4, .0385, .0300, .0325)]) * [1, k * slim, k * slim, k * slim]
    F.tube([W + fa * .004] + [W - fa * d for d in (.022, .055, .100, .150)], lambda u: [np.interp(u, fs[:, 0], fs[:, j]) for j in (1, 2, 3)], na, .004)
    # 手のひら：4本の中手骨
    for i, (o_, w0) in enumerate(((-.0155, .0125), (-.0050, .0125), (.0060, .0115), (.0155, .0110))):
        q = P[f'Finger{i + 1}']; b = W + a * o_ * k - n * .0005; s_ = SIZE[i + 1]; mid = (b + q) / 2 + n * (.0018 - .0008 * i); F.tube([b, mid, q + n * .0002], lambda u, w0=w0, s_=s_: (np.interp(u, [0, 1, 2], R(w0, .0128, .0116 * s_)), np.interp(u, [0, 1, 2], R(.0125, .0098, .0098 * s_)), np.interp(u, [0, 1, 2], R(.0150, .0135, .0112 * s_))), n, .0085)
    c0, c1 = P['Finger0'], P['Finger01']; pal = -n
    F.ball(W + f * .036 * k - a * .0205 * k + pal * .0105 * k, R(.0310, .0150, .0125), (U(c1 - W), U(np.cross(U(c1 - W), n)), U(np.cross(np.cross(U(c1 - W), n), U(c1 - W)))), .016)          # 親指の付け根のふくらみ
    F.ball(W + f * .045 * k + a * .0200 * k + pal * .0085 * k, R(.0370, .0105, .0115), (f, a, n), .010); F.ball(W + f * .083 * k + pal * .0060 * k + a * .002, R(.0110, .0330, .0095), (f, a, n), .008)          # 小指側と、指の付け根のふくらみ
    F.ball(W + f * .052 * k + pal * .0215 * k + a * .002 * k, R(.0230, .0130, .0080), (f, a, n), .008, True)                                                                                                    # 手のひらのくぼみ
    F.ball(W - fa * .016 * k + a * .0185 * k + n * .0085 * k, R(.0130, .0090, .0085), (fa, a, n), .012)                                                                                                        # 手首の外の骨
    # 指
    for i in (1, 2, 3, 4, 0):
        p, up, side = chain(P, i, n, a, f, k); s_ = SIZE[i]; C[i] = (p, up, side); q = PROF.copy(); q[:, 1:] *= s_ * k * slim
        if i == 0: q[:, 1] *= np.interp(q[:, 0], [0, 1, 2, 2.5, 3], [1.08, .98, 1.02, 1.12, 1.05]); q[:, 2] *= .96
        F.tube(p, lambda u, q=q: [np.interp(u, q[:, 0], q[:, j]) for j in (1, 2, 3)], up, .0030 if i else .0075)
        if i: F.ball(p[0] + n * .0042 * k - f * .003, R(.0125, .0078, .0066), (U(p[1] - p[0]), a, n), .0080)      # 拳の骨
    web = lambda u, v, d: F.ball((P[u] + P[v]) / 2 - f * .001 + pal * .0025 * k, R(d, .0075, .0058), (U(P[v] - P[u]), f, n), .0050)
    for u, v in ((1, 2), (2, 3), (3, 4)): web(f'Finger{u}', f'Finger{v}', .0100)
    F.ball((c1 + P['Finger1']) / 2 - f * .016 * k + pal * .002, R(.0190, .0150, .0055), (U(P['Finger1'] - c1), U(np.cross(np.cross(P['Finger1'] - c1, f), P['Finger1'] - c1)), U(np.cross(P['Finger1'] - c1, f))), .0090)      # 親指と人差し指の間の水かき
    o = F.mesh('hand', iso); c = T.co_of(o.data); e = T.edges(o.data); c = T.blur(c, e, 6, .5); T.set_co(o.data, c); return o, dict(P=P, W=W, f=f, n=n, a=a, fa=fa, na=na, C=C, k=k, e=e, top=top)

def segd(c, pts):
    """曲線までの距離と、線の上の割合。"""
    from mathutils.kdtree import KDTree
    kd = KDTree(len(pts)); [kd.insert(p, i) for i, p in enumerate(pts)]; kd.balance(); r = [kd.find(p) for p in c]; return np.array([x[2] for x in r]), np.array([x[1] for x in r]) / (len(pts) - 1)

def nrm(o): n = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get('normal', n); return n.reshape(-1, 3)
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))

def detail(o, G, seed=1, veins=1., age=1.):
    """腱・血管・関節のしわ・手のひらの線・爪。頂点ごとの印（爪・しわ・血管・赤み）も残す。"""
    c = T.co_of(o.data); N = nrm(o); P, W, f, n, a, fa, na, C, k = (G[x] for x in ('P', 'W', 'f', 'n', 'a', 'fa', 'na', 'C', 'k')); rng = np.random.default_rng(seed); out = np.zeros(len(c)); tag = {x: np.zeros(len(c)) for x in ('nail', 'crease', 'vein', 'red', 'cut')}; dors = sm(.15, .65, N @ n)
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons([V(p) for p in c], [list(p.vertices) for p in o.data.polygons])
    def ridge(pts, w, h, mask, name=None, amt=1., away=None):
        away = n if away is None else away; L = []                            # 道筋を、手の甲（または手のひら）の側から肌の面へ落とす
        for p in pts:
            q = tree.ray_cast(V(p + away * .05), -V(away), .09)
            if q[0] is not None: L.append(np.array(q[0]))
        if len(L) < 4: return
        pts = np.array(L)
        near = np.linalg.norm(c - pts.mean(0), axis=1) < np.ptp(pts, 0).max() + .02; d = np.full(len(c), 9.); t = np.zeros(len(c)); d[near], t[near] = segd(c[near], pts); g = np.exp(-(d / w) ** 2) * mask * sm(0, .25, t) * sm(1, .78, t); out[:] += g * h
        if name: tag[name][:] = np.maximum(tag[name], g * amt)
    for i in (1, 2, 3, 4): q = P[f'Finger{i}']; ridge(curve([W + f * .012 + a * (-.0125 + .0050 * i) * k, W + (q - W) * .50 + a * (i - 2.5) * .0008, q - f * .004], 160), .0030, .00070 * age, dors)      # 腱
    ve = [[(.013, -.030), (.0125, .006), (.0165, .034), (.0135, .066)], [(-.016, .010), (-.0095, .036), (-.0065, .064)], [(.0145, .020), (.006, .038), (.0045, .062)], [(-.010, -.085), (-.014, -.050), (-.0165, -.012)], [(.014, -.092), (.009, -.062), (.013, -.030)]]
    for v in ve: ridge(curve([W + (a * x + (f if y > 0 else fa) * y) * k for x, y in v], 160), .0017, .00042 * veins, dors, 'vein', .9)
    warp = lambda s: .0006 * np.sin(c @ np.array([731., 517., 613.]) * s)
    for i, (p, up, side) in C.items():
        s_ = SIZE[i] * k; ds, pm = sm(.0, .55, N @ up), sm(.05, .60, -(N @ up))
        for j, (L, cnt, gap, dep) in ((1, (.95, 5, .0021, .00042)), (2, (.62, 3, .0017, .00028))):
            q = p[j]; e = U(p[min(j + 1, 3)] - p[j - 1]); r = c - q; t = r @ e; x = r @ side; near = (np.linalg.norm(r, axis=1) < .017 * s_); own = near & (np.abs(x) < .0125 * s_)
            for m in range(cnt):                                                                          # 甲側：弧を描く横じわ
                o_ = (m - (cnt - 1) / 2) * gap * s_; bow = np.sign(o_ or 1) * (x / (.010 * s_)) ** 2 * -.0016 * s_; w = .00036 + .00012 * rng.random(); g = np.exp(-((t - o_ - bow - warp(.6 + m * .13)) / w) ** 2) * ds * own * sm(.0098 * s_, .0050 * s_, np.abs(x)) * (1 - .35 * abs(m - (cnt - 1) / 2) / cnt); out -= g * dep * L * age; tag['crease'] = np.maximum(tag['crease'], g)
            g = np.exp(-(t / (.0058 * s_)) ** 2) * ds * own; out += g * .00022; tag['red'] = np.maximum(tag['red'], g * .9)
            for o_ in ((-.0011, .0011) if j == 1 else (0,)): g = np.exp(-((t - o_ * s_ - warp(.8)) / .00042) ** 2) * pm * own; out -= g * .00055 * age; tag['crease'] = np.maximum(tag['crease'], g)      # 腹側の曲げじわ
        if i: q = p[0] + f * .013 * s_; t = (c - q) @ U(p[1] - p[0]); own = (np.linalg.norm(c - q, axis=1) < .016 * s_); g = np.exp(-((t - warp(.7)) / .00045) ** 2) * pm * own; out -= g * .00055; tag['crease'] = np.maximum(tag['crease'], g); g = np.exp(-(np.linalg.norm(c - p[0] - n * .012, axis=1) / (.0085 * s_)) ** 2) * dors; tag['red'] = np.maximum(tag['red'], g)
        d = U(p[3] - p[2]); tag['red'] = np.maximum(tag['red'], .75 * sm(.017 * s_, .004 * s_, np.linalg.norm(c - p[3] + up * .003, axis=1)) * sm(-.2, .5, -(N @ up)))
        # 爪：平たい板、根元の甘皮の段、両わきの溝、先の白い所
        vary = np.random.default_rng(seed * 17 + i).uniform(-1, 1, 4); ln, wn = (.0106 if i else .0132) * s_ * (1 + .07 * vary[0]), (.0066 if i else .0084) * s_; b = p[2] + d * (np.linalg.norm(p[3] - p[2]) - ln * 1.02 - .0012 * s_); r = c - b; t = r @ d; x = r @ side; y = r @ up; on = (y > -.001) & (np.linalg.norm(r, axis=1) < ln * 1.5); half = wn * (1 - .10 * sm(.5, 1, t / ln)); root = -.0002 + .0022 * s_ * (x / wn) ** 2; inx, iny = half - np.abs(x), t - root; ed = np.minimum(inx, iny); plate = on * sm(-.00025, .00025, ed) * sm(ln * 1.12, ln * 1.00, t + .0030 * s_ * (x / wn) ** 2 + .00025 * np.sin(x * 1900 + vary[3] * 7)); fold = on * np.exp(-((ed + .00075) / .00062) ** 2) * (t < ln * .98); gut = on * np.exp(-((ed) / .00028) ** 2) * (t < ln * 1.0)
        flat = .0060 * s_ * (1.02 if i else 1.06) * np.sqrt(np.clip(1 - (x / (wn * 1.42)) ** 2, .1, 1)) - .10 * np.clip(t - ln * .55, 0, None); out += plate * (.00022 + .00006 * np.sin(x * 9000)) + fold * .00042 - gut * .00052; tag['nail'] = np.maximum(tag['nail'], plate * (1 + sm(ln * (.83 + .05 * vary[1]), ln * (.93 + .05 * vary[1]), t + .0026 * s_ * (x / wn) ** 2 + .00022 * np.sin(x * 2600 + vary[2] * 9) + .00016 * np.sin(x * 6100 + vary[3] * 9)))); tag['cut'] = np.maximum(tag['cut'], fold)
    # 手のひらの三本の線と、手首の横じわ
    pm = sm(.1, .6, -(N @ n)); pq = lambda x, y: W + (a * x + f * y) * k - n * .015
    for L in ([(-.028, .072), (-.012, .066), (.006, .046), (.014, .026)], [(-.026, .070), (-.014, .058), (-.006, .036), (-.006, .012)], [(.030, .068), (.014, .066), (-.004, .074), (-.012, .086)]): ridge(curve([pq(*q) for q in L], 160), .00060, -.00080, pm, 'crease', 1., -n)
    for y in (-.002, -.007, .003): t = (c - W) @ fa - y; g = np.exp(-((t - warp(.4) * 1.5) / .0005) ** 2) * sm(.0, .5, -(N @ na)) * (np.linalg.norm(c - W, axis=1) < .034); out -= g * .00016; tag['crease'] = np.maximum(tag['crease'], g * .30)
    T.set_co(o.data, c + N * out[:, None]); o.data.update()
    for x, v in tag.items(): at = o.data.attributes.get(x) or o.data.attributes.new(x, 'FLOAT', 'POINT'); at.data.foreach_set('value', v.astype(np.float32))
    return o

def glove(o, G, seed=5):
    """革の手袋：関節の太い折れ、指の側面と甲の縫い目、手首のゴムの絞り。"""
    c = T.co_of(o.data); N = nrm(o); P, W, f, n, a, fa, C, k = (G[x] for x in ('P', 'W', 'f', 'n', 'a', 'fa', 'C', 'k')); out = np.zeros(len(c)); tag = {x: np.zeros(len(c)) for x in ('seam', 'crease', 'worn')}; warp = lambda s: np.sin(c @ np.array([431., 317., 513.]) * s) + .6 * np.sin(c @ np.array([-811., 617., 283.]) * s)
    for i, (p, up, side) in C.items():
        s_ = SIZE[i] * k
        for j, L in ((1, 1.), (2, .7)):
            q = p[j]; e = U(p[j + 1] - p[j - 1]); r = c - q; t = r @ e; own = (np.linalg.norm(r, axis=1) < .021 * s_); pal = sm(.2, -.5, N @ up)
            for o_ in (-.0052, -.0008, .0038): g = np.exp(-((t - o_ * s_ - warp(1.) * .0009) / .0010) ** 2) * own; out -= g * (.00045 + .00065 * pal) * L; tag['crease'] = np.maximum(tag['crease'], g)
            out += np.exp(-(t / (.0085 * s_)) ** 2) * own * .00045
        r = c - p[0]; e = U(p[3] - p[0]); t = r @ e; m = (t > .004) & (t < np.linalg.norm(p[3] - p[0]) + .002); d = np.min([np.linalg.norm(c - p[z] - np.clip((c - p[z]) @ (p[z + 1] - p[z]) / ((p[z + 1] - p[z]) @ (p[z + 1] - p[z])), 0, 1)[:, None] * (p[z + 1] - p[z]), axis=1) for z in range(3)], 0) < .017 * s_; y = N @ up
        g = np.exp(-((y - .05) / .075) ** 2) * m * d; out += g * .00055; tag['seam'] = np.maximum(tag['seam'], g); tag['worn'] = np.maximum(tag['worn'], np.exp(-(np.linalg.norm(c - p[3], axis=1) / .011) ** 2) + .8 * np.exp(-(np.linalg.norm(c - p[1] - up * .01, axis=1) / .008) ** 2))
    dors = sm(.2, .6, N @ n)
    for i in (1, 2, 3): A, B_ = W + f * .030 * k + a * (-.010 + .0095 * (i - 1)) * k, (P[f'Finger{i}'] + P[f'Finger{i + 1}']) / 2 - f * .010; e = U(B_ - A); r = c - A; t = r @ e; lat = r - t[:, None] * e; lat -= (lat @ n)[:, None] * n; g = np.exp(-(np.linalg.norm(lat, axis=1) / .0011) ** 2) * dors * (t > 0) * (t < np.linalg.norm(B_ - A)); out += g * .0010; tag['seam'] = np.maximum(tag['seam'], g)
    t = (c - W) @ fa; g = np.exp(-((t + .004) / .008) ** 2); out -= g * (.0016 + .0009 * np.abs(np.sin(np.arctan2((c - W) @ a, (c - W) @ n) * 13))); out += np.exp(-((t + .001) / .0016) ** 2) * .0004
    out += .00035 * np.sin(warp(.28) * 2.2) * (1 - g); T.set_co(o.data, c + N * out[:, None]); o.data.update()
    for x, v in tag.items(): at = o.data.attributes.new(x, 'FLOAT', 'POINT'); at.data.foreach_set('value', v.astype(np.float32))
    return o

def sleeve(J, G, kind, fine=True):
    """前腕の袖。手首の口からひじの手前まで。cloth: knit(黒い編みの下着) wool oil cuff(手袋の袖口)。"""
    P, W, fa, na, k = (G[x] for x in ('P', 'W', 'fa', 'na', 'k')); L = np.linalg.norm(W - P['Forearm']); sd = np.cross(fa, na); o_ = dict(knit=(.0022, .004, -.002, L * .74), wool=(.0135, .012, -.004, L * .78), oil=(.0150, .013, -.002, L * .78), cuff=(.0062, .016, .004, .088))[kind]; nu, nv = (640, 620) if fine else (56, 34 if kind != 'cuff' else 16); fs = np.array([(0, .0292, .0185, .0195), (.022, .0278, .0190, .0200), (.055, .0300, .0215, .0230), (.100, .0345, .0260, .0285), (.150, .0385, .0300, .0325), (.22, .0425, .0345, .0375)]); th = np.arange(nu) / nu * math.tau; d = np.linspace(o_[2], o_[3], nv); D, A = np.meshgrid(d, th, indexing='ij'); x, y = np.sin(A), np.cos(A); sl = G.get('slim', 1.)
    w, hd, hp = (np.interp(np.clip(D, 0, 1), fs[:, 0], fs[:, j]) * k * sl for j in (1, 2, 3)); hh = np.where(y > 0, hd, hp); R = 1 / np.sqrt((x / w) ** 2 + (y / hh) ** 2); gap = o_[0] + (o_[1] - o_[0]) * np.clip(D / o_[3], 0, 1) if kind != 'cuff' else np.interp(D, [0, .015, .088], [.0040, .0070, .0150]); q = W[None, None] - fa * D[..., None]; rnd = np.random.default_rng({'knit': 3, 'wool': 7, 'oil': 11, 'cuff': 5}[kind]); H_ = np.zeros_like(D)
    amp, cnt = dict(knit=(.0007, 26), wool=(.0042, 20), oil=(.0052, 30), cuff=(.0016, 9))[kind]
    for _ in range(cnt):                                                      # 腕をななめに巻く折れ。片側が急で片側がゆるい
        d0, a0, sl_, wd, ext = rnd.uniform(.03, o_[3]), rnd.uniform(0, math.tau), rnd.uniform(-.020, .020), rnd.uniform(.0035, .0085) * (1 if kind != 'knit' else .5), rnd.uniform(.6, 1.5); da = (A - a0 + math.pi) % math.tau - math.pi; t = (D - d0 - sl_ * da - .004 * np.sin(da * 3 + a0)) / wd; H_ += rnd.uniform(.35, 1) * np.exp(-np.where(t > 0, t * 1.7, t * .8) ** 2) * np.exp(-(da / ext) ** 2)
    H_ = np.tanh(H_ * .8) * amp * np.clip((D - o_[2]) / .035, .12, 1); hem = dict(knit=.030, wool=.028, oil=.032, cuff=.010)[kind]; e = D - o_[2]
    if fine:
        H_ += np.where(e < hem, .0007 if kind != 'knit' else .0003, 0) - .0010 * np.exp(-((e - hem) / .0009) ** 2)
        if kind in ('wool', 'oil', 'cuff'): H_ -= .0006 * np.exp(-((e - .0055) / .0007) ** 2) * (.6 + .4 * np.sin(A * 190))
        if kind == 'knit': pass
        if kind in ('wool', 'oil'): H_ += .0007 * np.exp(-(((A - math.pi * .5 + math.pi) % math.tau - math.pi) / .035) ** 2) - .0010 * np.exp(-(((A - math.pi * .5 + math.pi) % math.tau - math.pi) / .012) ** 2)
    Rr = R + gap + H_; p = q + sd * (x * Rr)[..., None] + na * (y * Rr)[..., None]; rows = [p[i] for i in range(nv)]; inn = [q[0] + sd * (x[0] * (Rr[0] - t))[:, None] + na * (y[0] * (Rr[0] - t))[:, None] - fa * z for t, z in ((.0016 if kind != 'knit' else .0008, -.0012), (.0036 if kind != 'knit' else .0014, .0015), (.0042 if kind != 'knit' else .0016, .018))]; rows = inn[::-1] + rows; bm = bmesh.new(); ul = bm.loops.layers.uv.new('src'); Q = [[bm.verts.new(v) for v in r] for r in rows]; dl = [-.026, -.008, -.003] + list(d - d[0]); m = len(inn)
    for i in range(len(rows) - 1):
        for j in range(nu):
            j2 = (j + 1) % nu; F = bm.faces.new((Q[i][j], Q[i][j2], Q[i + 1][j2], Q[i + 1][j])); F.smooth = True; F.normal_update()
            for l, (u, v) in zip(F.loops, ((j, i), (j + 1, i), (j + 1, i + 1), (j, i + 1))): l[ul].uv = (u / nu * .24, dl[v])
            out_ = F.calc_center_median(); ax = V(W - fa * ((np.array(out_) - W) @ -fa)); 
            if (F.normal.dot(out_ - ax) < 0) != (i < m - 1): F.normal_flip()
    o = bpy.data.objects.new('sleeve_' + kind, bpy.data.meshes.new('sleeve')); bpy.context.scene.collection.objects.link(o); bm.to_mesh(o.data); bm.free(); return o

def sleeve_weights(c, G): W, fa = G['W'], G['fa']; h = sm(-.024, .010, (c - W) @ fa) * .55; R = np.zeros((len(c), 2)); R[:, 1] = h; R[:, 0] = 1 - h; return ['Forearm', 'Hand'], R

def weights(c, G):
    """骨への割り当て。関節の前後で決まった幅だけ混ぜるので、曲げた時に節が保たれる。"""
    P, W, f, n, a, fa, C, k = (G[x] for x in ('P', 'W', 'f', 'n', 'a', 'fa', 'C', 'k')); names = ['Forearm', 'Hand'] + [f'Finger{i}{s}' for i in range(5) for s in ('', '1', '2')]; R = np.zeros((len(c), len(names))); D = []
    for i in range(5):
        p = C[i][0]; best = np.full(len(c), 9.)
        for j in range(3): e = p[j + 1] - p[j]; t = np.clip(((c - p[j]) @ e) / (e @ e), 0 if j else .12, 1); best = np.minimum(best, np.linalg.norm(c - p[j] - t[:, None] * e, axis=1) / SIZE[i])
        D.append(best)
    D = np.array(D).T; hand = np.full(len(c), 9.)
    for i in range(1, 5): q = P[f'Finger{i}'] - f * .004; e = q - W; t = np.clip(((c - W) @ e) / (e @ e), 0, 1); hand = np.minimum(hand, np.linalg.norm(c - W - t[:, None] * e, axis=1))
    s = np.exp(-D / .0016); s /= s.sum(1, keepdims=True); 
    for i in range(5):
        p = C[i][0]; b = [sm(-.0062, .0062, (c - p[j]) @ U(U(p[j + 1] - p[j]) + U(p[j] - (p[j - 1] if j else W)))) for j in range(3)]; w0 = b[0] if i else sm(-.010, .012, (c - p[0]) @ U(p[1] - p[0])) * sm(.030, .016, D[:, 0]); m = s[:, i]; R[:, 1] += m * (1 - w0); R[:, 2 + 3 * i] += m * w0 * (1 - b[1]); R[:, 3 + 3 * i] += m * w0 * b[1] * (1 - b[2]); R[:, 4 + 3 * i] += m * w0 * b[1] * b[2]
    h = sm(-.016, .012, (c - W) @ fa)[:, None]; R *= h; R[:, 0] = 1 - h[:, 0]; return names, R / R.sum(1, keepdims=True)

if __name__ == '__main__':
    out = sys.argv[sys.argv.index('--') + 1]; arm = T.rig(); J = T.joints(arm); fem = 'SurvivorF' in ' '.join(o.name for o in bpy.data.objects); L = np.linalg.norm(np.array(J['L Finger2']) - J['L Hand']); k = L / .1035; o, G = sculpt(J, k, .88 if fem else 1.); print('@@ 点', len(o.data.vertices), '手の倍率', round(k, 3), flush=True); detail(o, G, veins=.35 if fem else 1., age=.6 if fem else 1.); nm, R = weights(T.co_of(o.data), G); T.bind(o, ['Bip01 L ' + x for x in nm], R); bpy.ops.wm.save_as_mainfile(filepath=out)
