"""木（近・中・遠の板）と下草の形、樹皮の画像、8方向の遠景画像を作る。座標は Blender の z 上。"""
import sys, pathlib, math; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *
from mathutils import Matrix, Vector
CELL = {'firA': (0, 0, 2), 'firB': (2, 0, 2), 'firC': (0, 1, 2), 'pine0': (2, 1, 1), 'pine1': (3, 1, 1), 'birch0': (0, 2, 1), 'birch1': (1, 2, 1), 'grassT': (2, 2, 1), 'grassM': (3, 2, 1), 'grassL': (0, 3, 1), 'frond': (1, 3, 1), 'fern': (2, 3, 1), 'shrub': (3, 3, 1), 'kelp': (2, 3, .5), 'birchF0': (2.5, 3, .5), 'birchF1': (2.5, 3.5, .5)}   # birchF = 遠い段専用（birch_far.py が作る）
def uvr(k):  # Unity の UV（下が0）
    x, y, w = CELL[k]; e = .004; return x / 4 + e, 1 - (y + min(w, 1)) / 4 + e, (x + w) / 4 - e, 1 - y / 4 - e
class M:
    def __init__(s): s.p = []; s.n = []; s.u = []; s.u2 = []; s.c = []; s.i = []
    def v(s, p, n, u, c, u2=(0, 0)): s.p.append(tuple(p)); s.n.append(tuple(Vector(n).normalized())); s.u.append(u); s.c.append(c); s.u2.append(u2); return len(s.p) - 1
    def part(s, name): return dict(name=name, pos=s.p, nrm=s.n, uv=s.u, uv2=s.u2, col=s.c, idx=s.i)
def trunk(m, pts, rad, sides, sl, vs=.5, col=(1, 1, 1), wind=lambda z: 0, cols=None):
    """uv2.x = 樹皮の番号。pts は中心線。cols = 節ごとの色。"""
    rows = []; L = 0
    for j, p in enumerate(pts):
        p = Vector(p); d = (Vector(pts[min(j + 1, len(pts) - 1)]) - Vector(pts[max(j - 1, 0)])).normalized(); s = d.cross(Vector((0, 1, 0))).normalized(); t = d.cross(s)
        if j: L += (p - Vector(pts[j - 1])).length
        row = []
        for k in range(sides + 1):
            q = 2 * math.pi * k / sides; n = s * math.cos(q) + t * math.sin(q); r = rad[j] * (1 + (.22 * math.cos(q * 5) if j == 0 and sides > 6 else 0)); row.append(m.v(p + n * r, n, (k / sides * max(1, round(2 * math.pi * rad[0] / 1.0)), L * vs), (*(cols[j] if cols else col), 1), (sl, 0)))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for k in range(sides): m.i += [a[k], b[k + 1], a[k + 1], a[k], b[k], b[k + 1]]
def fir_branch(m, root, yaw, L, W, up, droop, key, axis, H, segs=2, ao=.4, fold=.6, roll=0):
    """背骨で折った屋根形の枝。葉の法線は木の外側へ向け、陰影をなめらかにする。"""
    x0, y0, x1, y1 = uvr(key); d = Vector((math.cos(yaw), math.sin(yaw), 0)); s = Vector((-math.sin(yaw), math.cos(yaw), 0)); rows = []; r0 = Vector(root)
    for j in range(segs + 1):
        t = j / segs; c = r0 + d * L * t * (1 - .12 * t * droop) + Vector((0, 0, L * (up * t - droop * t * t))); w = W * (.62 + .38 * t if t < .4 else 1.02 - .3 * t); a = ao + (1 - ao) * min(1, t * 1.15); row = []
        for g, q in ((-1, 0), (0, .5), (1, 1)):
            p = c + s * g * w * .5 * math.cos(fold) - Vector((0, 0, abs(g) * w * .5 * math.sin(fold))) + Vector((0, 0, g * roll * w * .5)); o = Vector((p.x - axis[0], p.y - axis[1], 0)); o = o.normalized() if o.length > .05 else d
            n = o * .8 + Vector((0, 0, .75)) + s * g * .35; row.append(m.v(p, n, (x0 + (x1 - x0) * t, y0 + (y1 - y0) * q), (a, .15 + .85 * t * t, (yaw * 1.7 + root[2] * .37) % 1, min(1, .15 + p.z / H * .7 + t * .2))))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for k in (0, 1): m.i += [a[k], b[k], b[k + 1], a[k], b[k + 1], a[k + 1]]
def card(m, base, up, side, w, h, key, axis, ao0=.5, ao1=1., H=16, wind=(.2, 1), nup=.6, flip=False, v0=0):
    x0, y0, x1, y1 = uvr(key); y0 += (y1 - y0) * v0; up = Vector(up).normalized(); side = Vector(side).normalized(); b = Vector(base); k = []
    for sx, sy in ((-.5, 0), (.5, 0), (.5, 1), (-.5, 1)):
        p = b + side * w * sx + up * h * sy; o = p - Vector(axis); o = Vector((o.x, o.y, max(0, o.z) * nup)); o = o.normalized() if o.length > .01 else Vector((0, 0, 1)); u = sx + .5; u = 1 - u if flip else u
        k.append(m.v(p, o + Vector((0, 0, nup)), (x0 + (x1 - x0) * u, y0 + (y1 - y0) * sy), (ao0 + (ao1 - ao0) * sy, wind[0] + (wind[1] - wind[0]) * sy, (b.x * 1.3 + b.z * .7) % 1, min(1, .15 + p.z / H * .8))))
    m.i += [k[0], k[2], k[1], k[0], k[3], k[2]]

def spruce(seed, H, R, lod, bare=.07, dens=1.):
    r = np.random.default_rng(seed); T, F = M(), M(); lean = [(r.normal() * .05, r.normal() * .05, 0)]; Z = [0, .02, .2, .45, .72, 1] if lod == 0 else [0, .35, 1]; rad = lambda z: (.20 * H / 16) * (1 - z) ** .85 + .012 + (.10 if z == 0 else 0)
    trunk(T, [(lean[0][0] * z * H * .1, 0, z * H * .985 - (.25 if z == 0 else 0)) for z in Z], [rad(z) for z in Z], 9 if lod == 0 else 5, 0, wind=lambda z: 0)
    lev = int((29 if lod == 0 else 15) * dens); per = 7 if lod == 0 else 5
    for l in range(lev):
        f = l / (lev - 1); z = H * (bare + (1 - bare - .035) * f ** .92); prof = (1 - f) ** .80 * (1 - .35 * math.exp(-f * 14)); n = max(3, round(per * (1 - .45 * f))); y0 = r.uniform(0, 6.283)
        for b in range(n):
            yaw = y0 + b * 2 * math.pi / n + r.normal() * .22; L = max(.42, R * prof * r.uniform(.78, 1.16)); wk = 1.0 if lod == 0 else 1.35; dr = .42 - .32 * f + r.uniform(-.05, .08); up = -.02 + .62 * f + r.uniform(-.06, .06)
            fir_branch(F, (0, 0, z + r.uniform(-.5, .5) * H / lev * .8), yaw, L, max(.75, L * wk), up, dr, ['firA', 'firB', 'firC'][int(r.integers(3))], (0, 0), H, 2 if lod == 0 and f < .72 else 1, .30 + .3 * f, r.uniform(.75, 1.15) - .2 * f, r.uniform(-.25, .25))
    for a in (0, math.pi / 2) if lod == 0 else (0,):   # 梢
        x0, y0, x1, y1 = uvr('firA'); s = Vector((math.cos(a), math.sin(a), 0)); k = [F.v(s * sx * .5 + Vector((0, 0, H * .955 + sz * 1.05 - .3)), s * sx * 2 + Vector((0, 0, 1)), (x0 + (x1 - x0) * (.25 + .75 * sz), y0 + (y1 - y0) * (sx + .5)), (.9, .6, .3, 1)) for sx, sz in ((-.5, 0), (.5, 0), (.5, 1), (-.5, 1))]; F.i += [k[0], k[2], k[1], k[0], k[3], k[2]]
    return T, F
def pine(seed, H, lod):
    r = np.random.default_rng(seed); T, F = M(), M(); bx, by = r.normal() * .5, r.normal() * .5; ctr = lambda z: Vector((bx * z * z + .18 * math.sin(z * 5), by * z * z, z * H)); Z = np.linspace(0, .97, 8 if lod == 0 else 4); P = [ctr(z) for z in Z]; P[0].z -= .25
    trunk(T, P, [.23 * (1 - z) ** .7 + .02 + (.08 if z == 0 else 0) for z in Z], 9 if lod == 0 else 5, 1); N = 17 if lod == 0 else 9
    for l in range(N):
        f = l / (N - 1); z = .50 + .47 * f; c = ctr(z); yaw = l * 2.399 + r.uniform(-.3, .3); L = 2.7 * (1 - f) ** .6 * (.65 + .35 * min(1, f * 5)) * r.uniform(.7, 1.15) + .3; up = .12 + .5 * f; d = Vector((math.cos(yaw), math.sin(yaw), up)).normalized(); e = c + d * L
        if lod == 0: trunk(T, [c, c + d * L * .55 + Vector((0, 0, -.06 * L)), e], [.055 * (1 - f * .6), .035 * (1 - f * .5), .01], 4, 1)
        K = (5 if lod == 0 else 2) + (1 if L > 1.6 else 0)
        for q in range(K):
            t = 1 - q / K * .62; g = c + d * L * t + Vector((r.normal() * .22, r.normal() * .22, r.normal() * .10)) * (L * .45); w = (1.35 if lod == 0 else 2.2) * r.uniform(.8, 1.15); a = r.uniform(0, 3.14)
            for x in range(2):
                s = Vector((math.cos(a + x * 1.57), math.sin(a + x * 1.57), 0)); card(F, g - Vector((0, 0, w * .16)), d * .45 + Vector((0, 0, 1)), s, w, w * .62, 'pine%d' % ((q + x + l) % 2), (c.x, c.y, H * .55), .42, 1, H, nup=.7)
    return T, F
def birch(seed, H, lod):
    r = np.random.default_rng(seed); T, F = M(), M(); bx, by = r.normal() * .7, r.normal() * .7; ctr = lambda z: Vector((bx * z * z + .15 * math.sin(z * 6), by * z + .1 * math.sin(z * 4) - by * z * .5, z * H)); Z = np.linspace(0, .95, 8 if lod == 0 else 4); P = [ctr(z) for z in Z]; P[0].z -= .25   # lod 0 = 近い形、1 = 遠い形（枝の数と位置は近い形と同じ。枝はまっすぐ1節、小枝は2枚）、2 = 影だけの形
    trunk(T, P, [.125 * (1 - z) ** .8 + .012 + (.04 if z == 0 else 0) for z in Z], (8, 4, 3)[lod], 2, 1.0); N = 20
    # 立体の枝は1か所から1本だけ。小枝の絵は、枝の途中と先から出す（幹から直接は出さない。枝が2本に見えるため）
    TW = (.19, .115, .10); mixc = lambda k: tuple(a + (b - a) * k for a, b in zip((.62, .55, .52), TW))
    def spray(p, d, h, k, tag): s = d.cross(Vector((0, 0, 1))); s = s.normalized() if s.length > .1 else Vector((1, 0, 0)); s = Matrix.Rotation(k, 3, d) @ s; c = ctr(min(.9, p.z / H)); card(F, p - d * h * .02, d, s, h * .80, h * .76, ('birchF%d' if lod else 'birch%d') % (tag % 2), (c.x, c.y, 0), .9, 1, H, nup=.5, flip=bool(tag // 2 % 2), v0=.24)   # 絵の下の太い幹は使わない。枝が2本に見えるため
    for l in range(N):
        f = l / (N - 1); z = .26 + .66 * f; c = ctr(z); yaw = l * 2.399 + r.uniform(-.4, .4); L = (2.5 * (1 - f) ** .7 + .7) * r.uniform(.8, 1.15); hz = Vector((math.cos(yaw), math.sin(yaw), 0)); up = .75 + .9 * f; sd = Vector((-hz.y, hz.x, 0)) * r.uniform(-.12, .12)
        at = lambda t: c + (hz * t + sd * math.sin(t * 3.1)) * L * .74 + Vector((0, 0, 1)) * L * .74 * up * (t * .80 + .25 * t * t); q0 = .034 * (1.12 - f); T0 = [0, .4, .75, 1] if lod == 0 else [0, 1]; use = lod < 2 or l % 2 == 0
        if lod: a0, a1 = at(0), at(1); at = lambda t, a0=a0, a1=a1: a0 + (a1 - a0) * t   # 小枝も同じ直線の上に置き、浮かせない
        lod < 2 and trunk(T, [at(t) for t in T0], [q0 * (1 - .80 * t) for t in T0], 4 if lod == 0 else 3, 2, cols=[mixc(min(1, t * 2)) for t in T0])
        tip = lambda t: (at(min(1, t + .02)) - at(t - .02)).normalized(); k0 = r.uniform(0, 3.1); use and (spray(at(.93), tip(.95), L * (.58 if lod == 0 else .80), k0, l) if lod < 2 else spray(at(.12), tip(.4), L * 1.1, k0, l))
        for x, t in enumerate((.50, .60, .70, .79, .88)):   # 乱数は段によらず同じだけ使い、枝の位置をそろえる
            d = tip(t); o = d.cross(Vector((0, 0, 1))).normalized() * (1 if (x + l) % 2 else -1); q = (at(t), (d * .8 + o * r.uniform(.65, .95) + Vector((0, 0, r.uniform(-.15, .25)))).normalized(), L * (.66 - .24 * t) * r.uniform(.85, 1.15) * (1 if lod == 0 else 1.40), r.uniform(-.6, .6) + .9 * (x % 2), l + x + 1)
            if use and (lod == 0 or lod == 1 and x == 2): spray(*q)
    e = P[-1]; d = (P[-1] - P[-2]).normalized(); [spray(e, (d + Vector((math.cos(k), math.sin(k), 0)) * .12).normalized(), 1.0, k, q) for q, k in enumerate((.3, 1.9))]
    return T, F
def dead(seed, H, lod):
    r = np.random.default_rng(seed); T, F = M(), M(); Z = np.linspace(0, 1, 6 if lod == 0 else 3); P = [(.2 * math.sin(z * 4) * z, 0, z * H - (.25 if z == 0 else 0)) for z in Z]; trunk(T, P, [.17 * (1 - z) ** .6 + .02 + (.06 if z == 0 else 0) for z in Z], 8 if lod == 0 else 5, 3)
    for l in range(24 if lod == 0 else 9):
        z = r.uniform(.22, .96); yaw = l * 2.399; L = 1.5 * (1 - z) + .35; c = Vector((.2 * math.sin(z * 4) * z, 0, z * H)); d = Vector((math.cos(yaw), math.sin(yaw), -.25)); trunk(T, [c, c + d * L * r.uniform(.5, 1)], [.022, .006], 3, 3, col=(.7, .66, .62))
    return T, F
def clump(key, n, w, h, spread, seed, H=.6, tilt=.18):
    r = np.random.default_rng(seed); m = M()
    for q in range(n):
        a = math.pi * q / n + r.uniform(-.2, .2); s = Vector((math.cos(a), math.sin(a), 0)); p = Vector((r.uniform(-spread, spread), r.uniform(-spread, spread), -.03)); card(m, p, Vector((r.normal() * tilt, r.normal() * tilt, 1)), s, w * r.uniform(.85, 1.15), h * r.uniform(.85, 1.15), key, (0, 0, -1), .45, 1, 1, (0, 1), 1.6)
    return m

def tuft(key, n, w, h, spread, seed):
    """画像の左右半分だけを使う細い板を、向きと高さを変えて散らした束。同じ輪郭の繰り返しを減らす。"""
    r = np.random.default_rng(seed); m = M(); x0, y0, x1, y1 = uvr(key)
    for q in range(n):
        a = r.uniform(0, 3.14); s = Vector((math.cos(a), math.sin(a), 0)); p = Vector((r.uniform(-spread, spread), r.uniform(-spread, spread), -.03)); up = Vector((r.normal() * .22, r.normal() * .22, 1)).normalized(); hw = w * .5 * r.uniform(.42, .62); hh = h * r.uniform(.6, 1.2); half = q % 2; u0 = x0 + (x1 - x0) * .5 * half; u1 = u0 + (x1 - x0) * .5; (u0, u1) = (u1, u0) if r.uniform() < .5 else (u0, u1)
        v = [m.v(p + s * g * hw + up * hh * t, up + s * g * .3, (u0 if g < 0 else u1, y0 + (y1 - y0) * t), (.45 + .55 * t, t, (q * .37) % 1, t)) for t in (0, 1) for g in (-1, 1)]; m.i += [v[0], v[3], v[1], v[0], v[2], v[3]]
    return m
def bracken(seed, n=6, L=.66):
    """株の中心から弓なりに広がって先が垂れるワラビ。1枚の葉 = 3 節。"""
    r = np.random.default_rng(seed); m = M(); x0, y0, x1, y1 = uvr('frond')
    for q in range(n):
        yaw = 2 * math.pi * q / n + r.uniform(-.35, .35); d = Vector((math.cos(yaw), math.sin(yaw), 0)); s = Vector((-d.y, d.x, 0)); l = L * r.uniform(.8, 1.15); up = r.uniform(.75, 1.25); W = l * .62; tw = r.uniform(-.25, .25); rows = []
        for j in range(4):
            t = j / 3; c = d * l * (.08 * t + .74 * t * t) + Vector((0, 0, l * up * (1.60 * t - 1.02 * t * t) - .03)); sl = Vector((0, 0, tw)) ; row = []
            for g in (-1, 1): row.append(m.v(c + (s + sl) * g * W * .5, Vector((0, 0, 1)) + d * .3 * t + s * g * .2, (x0 + (x1 - x0) * (g * .5 + .5), y0 + (y1 - y0) * t), (.45 + .55 * t, t * .8, (yaw * .3) % 1, t * .7)))
            rows.append(row)
        for a, b in zip(rows, rows[1:]): m.i += [a[0], b[1], a[1], a[0], b[0], b[1]]
    return m
OUTM = OUT / 'Meshes'; stats = {}; OLDINFO = json.load(open(OUTM / 'trees.json'))['impostor'] if (OUTM / 'trees.json').exists() else {}
def emit(name, parts):
    parts = [q for q in parts if q['idx']]; write_mesh(OUTM / f'{name}.bytes', parts); stats[name] = [len(q['idx']) // 3 for q in parts]
TREES = {'spruceA': lambda l: spruce(11, 16, 3.0, l), 'spruceB': lambda l: spruce(23, 11.5, 2.5, l, .03, .9), 'pine': lambda l: pine(7, 15, l), 'birch': lambda l: birch(9, 11, l), 'dead': lambda l: dead(3, 10, l)}
geo = {}
for k, f in TREES.items():
    for l in (0, 1): T, F = f(l); geo[k, l] = (T, F); emit(f'{k}_LOD{l}', [T.part('bark'), F.part('leaf')])
T, F = birch(9, 11, 2); emit('birch_shade', [T.part('bark'), F.part('leaf')])
ONLY = '--birch-impostor' in sys.argv
if '--meshes-only' in sys.argv: print('@@ 木の形だけ', stats); sys.exit(0)   # 近い形が同じなら、遠景の画像は作り直さなくてよい
def drift(seed, L, r, kind):
    """波に洗われて白くなった流木。0 = 曲がった丸太、1 = 枝つき、2 = 根つき、3 = 細い枝。"""
    g = np.random.default_rng(seed); T = M(); n = 8; a1, a2 = g.uniform(.05, .20) * L * .3, g.uniform(0, 6); P = [((i / n - .5) * L, math.sin(i / n * 3.6 + a2) * a1, r * .55 + .06 * L * .3 * math.sin(i / n * 2.5 + a2) ** 2) for i in range(n + 1)]; R = [r * (1.12 - .55 * i / n) * g.uniform(.88, 1.1) for i in range(n + 1)]; R[-1] *= .45; R[0] *= .8; tone = (g.uniform(.80, 1.1),) * 3; trunk(T, P, R, 8, 3, 1.2, tone)
    def limb(p, d, l, q, k): p = Vector(p); d = Vector(d).normalized(); a = p + d * l * .5 + Vector((g.uniform(-.1, .1), g.uniform(-.1, .1), g.uniform(-.05, .12))) * l; e = a + (d + Vector((g.uniform(-.5, .5), g.uniform(-.5, .5), g.uniform(-.2, .4)))).normalized() * l * .5; trunk(T, [p, a, e], [q, q * .7, q * .22], 5, 3, 1.2, tone); (limb(a, d + Vector((g.uniform(-.9, .9), g.uniform(-.9, .9), .3)), l * .55, q * .55, k - 1) if k else None)
    if kind == 1:
        for i in (3, 4, 5, 6, 7): sg = 1 if i % 2 else -1; limb(P[i], (.55, sg * g.uniform(.5, 1), g.uniform(.05, .75)), L * g.uniform(.16, .32), R[i] * .42, 1)
    if kind == 2:
        for i in range(11): a = i / 11 * 6.283 + g.uniform(-.2, .2); limb(P[0], (-g.uniform(.35, .9), math.cos(a), math.sin(a) * .9 + .15), r * g.uniform(2.6, 4.6), r * g.uniform(.22, .40), 1)
    if kind == 3: [limb(P[i], (.6, (-1) ** i * .8, .2), L * .2, R[i] * .5, 0) for i in (3, 5)]
    return T
for nm, a in {'drift0': (31, 3.6, .17, 0), 'drift1': (32, 3.1, .15, 1), 'drift2': (33, 2.7, .21, 2), 'drift3': (34, 1.7, .055, 3), 'drift4': (35, 5.2, .24, 0)}.items(): emit(nm, [drift(*a).part('bark')])
for nm, sd, cnt in (('twigs', 41, 9), ('twigs2', 42, 5)):
    g = np.random.default_rng(sd); T = M()
    for k in range(cnt): a = g.uniform(0, 6.28); l = g.uniform(.10, .34) * (1 if nm == 'twigs' else 1.4); q = g.uniform(.004, .009) * (1 if nm == 'twigs' else 1.9); c = Vector((g.uniform(-.5, .5), g.uniform(-.5, .5), .058 + q)); d = Vector((math.cos(a), math.sin(a), g.uniform(-.03, .06))); e = Vector((-d.y, d.x, 0)) * l * g.uniform(-.18, .18); trunk(T, [c - d * l, c + e, c + d * l], [q, q * .9, q * .4], 4, [0, 3, 3][k % 3], 2, (.42, .37, .32)); (trunk(T, [c + e, c + e + (d + Vector((-d.y, d.x, .2))) * l * .5], [q * .7, q * .3], 3, 3, 2, (.42, .37, .32)) if k % 2 else None)
    emit(nm, [T.part('bark')])
emit('grassTall', [clump('grassT', 3, .85, .62, .22, 1).part('leaf')]); emit('grassMid', [clump('grassM', 3, .75, .45, .2, 2).part('leaf')]); emit('grassTall2', [tuft('grassT', 5, .85, .72, .30, 21).part('leaf')]); emit('grassMid2', [tuft('grassM', 5, .75, .50, .28, 22).part('leaf')]); emit('grassLow', [clump('grassL', 3, .55, .26, .16, 3).part('leaf')])
emit('fern', [bracken(4).part('leaf')]);
def kelp(seed, count=7, n=8):
    """打ち上げられた海藻: 幅のそろった長い帯が、からまって重なる。先は丸く、縁は細かく波打つ。"""
    g = np.random.default_rng(seed); T = M(); TN = [(.060, .042, .018), (.044, .038, .018), (.078, .050, .020), (.034, .034, .018)]
    for b in range(count):
        L = g.uniform(.8, 1.45); W = g.uniform(.024, .048); z = .003 + .004 * b; a = g.uniform(0, 6.28); k0 = g.uniform(-3.2, 3.2); p = Vector((g.uniform(-.28, .28), g.uniform(-.28, .28), 0)); p -= Vector((math.cos(a), math.sin(a), 0)) * L * .35; ph = g.uniform(0, 6); tone = TN[int(g.integers(4))]; rows = []
        for k in range(n + 1):
            t = k / n; d = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-d.y, d.x, 0)); w = W * (.45 if k == 0 else .62 if k == n else 1.0 + .22 * math.sin(k * 2.1 + ph)); h = .060 + z * (1 - .5 * t * t) + .004 * math.sin(k * 1.7 + ph); r = .009 * math.sin(k * 2.9 + ph); q = p + s * W * .35 * math.sin(k * 2.5 + ph); c = [x * (.9 + .25 * math.sin(k * 1.3 + ph)) for x in tone]
            rows.append([T.v(q + s * w * u + Vector((0, 0, h - (.009 if u else 0) + (r * u if u else 0))), Vector((0, 0, 1)) + s * u * (.38 + 9 * r * -u * u) + d * .12 * math.cos(k * 1.7 + ph), (.31 + u * .012, .22 + t * .05), (*(max(.01, x * (1.12 if u == 0 else .74)) for x in c), 1), (SL, 0)) for u in (-1, 0, 1)])
            a += k0 / n + g.uniform(-.30, .30); p = p + d * L / n
        for A, B in zip(rows, rows[1:]):
            for u in (0, 1): T.i += [A[u], B[u + 1], A[u + 1], A[u], B[u], B[u + 1]]
    return T
SL = float(np.asarray(read_mesh(OUT / 'Meshes/p_pebbleS_LOD0.bytes')[0]['uv2'])[0][0])   # 石の画像の番号（頂点色が乗る）
emit('kelp', [kelp(8).part('leaf')]); emit('kelpFar', [kelp(8, 5, 4).part('leaf')]); emit('shrub', [clump('shrub', 4, .95, .55, .2, 5).part('leaf')]); emit('reed', [clump('grassT', 4, .8, 1.45, .25, 6).part('leaf')])

# 樹皮 4 種（512 角、2x2）
n = 1024; src = load(SRC / 'models/fir_sapling/textures/fir_sapling_branches_diff_1k.jpg', n)[..., :3]; sn = load(SRC / 'models/fir_sapling/textures/fir_sapling_branches_nor_gl_1k.jpg', n); lum = src.mean(-1); Y, X = np.mgrid[0:n, 0:n] / n
def bark(base, dark, seed, plate): # 縦割れの深い樹皮
    g = noise(n, 1.9, seed, ax=9, ay=2.4); p = noise(n, 2.2, seed + 1, ax=5, ay=2.0); h = np.abs(g) * .8 + np.abs(p) * plate; h = np.clip(h, 0, 1.6); c = mix(np.array(dark), np.array(base), np.clip(h * .8, 0, 1)) * (.55 + lum * 1.6)[..., None]; return c, h * 9 + lum * 9
def pk(c, h, r): q = normal(h, .9); return np.dstack([np.clip(c, 0, 1), np.zeros((n, n))]), np.dstack([q, np.full((n, n), r), np.clip(.55 + (h - h.min()) / (h.max() - h.min()) * .6, 0, 1)])
bs = [pk(*bark((.43, .38, .33), (.17, .145, .125), 1, .5), .92), pk(*bark((.46, .35, .27), (.17, .125, .10), 5, .9), .9)]
g = noise(n, 1.5, 9, ax=1.6, ay=26); l = smooth(1.35, 1.9, g + noise(n, 2.4, 10) * .5); k = smooth(1.6, 2.3, noise(n, 2.6, 12, lo=2)); c = mix(np.dstack([.72 + noise(n, 2.4, 11) * .035] * 3) * [1, .975, .93], [.13, .115, .105], np.clip(l * .85 + k * .9, 0, 1)); bs.append(pk(c, -l * 2.4 - k * 5 + noise(n, 1.5, 13) * .3, .8))
g = noise(n, 1.7, 15, ax=24, ay=1.2); c = mix([.44, .42, .39], [.20, .185, .17], np.clip(.4 + g * .28, 0, 1)); bs.append(pk(c, g * 1.6, .9))
save_png(OUT / 'Textures/bark_albedo.png', sheet([b[0] for b in bs], 2, 2)); save_png(OUT / 'Textures/bark_normal.png', sheet([b[1] for b in bs], 2, 2))

# 8 方向の遠景画像: 列 = 向き、行 = 樹種。LOD0 の形を平行投影で撮る

bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 32; sc.cycles.max_bounces = 0; sc.cycles.transparent_max_bounces = 64; sc.cycles.use_denoising = False; sc.render.film_transparent = True; sc.world = bpy.data.worlds.new('w')
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); cam.data.type = 'ORTHO'; cam.data.clip_end = 300; sc.collection.objects.link(cam); sc.camera = cam
def img(path, srgb): i = bpy.data.images.load(str(path)); i.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'; return i
def material(leaf, mode, sl=0):
    m = bpy.data.materials.new('m'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N = nt.nodes.new; L = nt.links.new; out = N('ShaderNodeOutputMaterial'); em = N('ShaderNodeEmission'); vc = N('ShaderNodeVertexColor'); vc.layer_name = 'Col'
    t = N('ShaderNodeTexImage'); t.image = img(OUT / f'Textures/{"veg" if leaf else "bark"}_albedo.png', True)
    if mode == 'color':
        mx = N('ShaderNodeVectorMath'); mx.operation = 'MULTIPLY'; L(t.outputs[0], mx.inputs[0])
        if leaf: s = N('ShaderNodeSeparateColor'); L(vc.outputs[0], s.inputs[0]); L(s.outputs[0], mx.inputs[1])
        else: L(vc.outputs[0], mx.inputs[1])
        L(mx.outputs[0], em.inputs[0])
    else:
        g = N('ShaderNodeAttribute'); g.attribute_name = 'nrm'; v = N('ShaderNodeVectorTransform'); v.vector_type = 'NORMAL'; v.convert_from = 'WORLD'; v.convert_to = 'CAMERA'; a = N('ShaderNodeVectorMath'); a.operation = 'MULTIPLY_ADD'; a.inputs[1].default_value = (.5, .5, -.5); a.inputs[2].default_value = (.5,) * 3; L(g.outputs[1], v.inputs[0]); L(v.outputs[0], a.inputs[0]); L(a.outputs[0], em.inputs[0])
    if leaf: mx = N('ShaderNodeMixShader'); tr = N('ShaderNodeBsdfTransparent'); gt = N('ShaderNodeMath'); gt.operation = 'GREATER_THAN'; gt.inputs[1].default_value = .4; L(t.outputs[1], gt.inputs[0]); L(gt.outputs[0], mx.inputs[0]); L(tr.outputs[0], mx.inputs[1]); L(em.outputs[0], mx.inputs[2]); L(mx.outputs[0], out.inputs[0])
    else: L(em.outputs[0], out.inputs[0])
    return m
def obj(m, leaf):
    me = bpy.data.meshes.new('o'); me.from_pydata(m.p, [], [m.i[i:i + 3] for i in range(0, len(m.i), 3)]); u = me.uv_layers.new(name='UVMap'); li = [l.vertex_index for l in me.loops]
    def q(v, s): return v if leaf else ((v[0] % 1 if False else v[0]) * .5 + (int(s) % 2) * .5, 0)
    for k, i in enumerate(li):
        a, b = m.u[i]
        if not leaf: s = int(m.u2[i][0]); a = (a * .49) % .5 + (s % 2) * .5; b = .5 * ((b * .37) % 1) + (.5 if s < 2 else 0)
        u.data[k].uv = (a, b)
    c = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT'); c.data.foreach_set('color', np.asarray(m.c, np.float32).ravel()); at = me.attributes.new('nrm', 'FLOAT_VECTOR', 'POINT'); at.data.foreach_set('vector', np.asarray(m.n, np.float32).ravel()); o = bpy.data.objects.new('o', me); sc.collection.objects.link(o); return o
kp = {}; CW, CH = 256, 512; IA = np.zeros((2048, 2048, 4), np.float32); IN = np.zeros((2048, 2048, 4), np.float32); IN[..., :3] = (.5, .5, 1); info = {}
from birch_far import grow
if ONLY: A0, N0 = load(OUT / 'Textures/impostor_albedo.png'), load(OUT / 'Textures/impostor_normal.png'); IA[:], IN[:] = A0, N0; info = OLDINFO
for row, k in enumerate(['spruceA', 'spruceB', 'pine', 'birch']):
    if ONLY and k != 'birch': continue
    T, F = geo[k, 0]; P = np.array(T.p + F.p); rad = float(np.quantile(np.hypot(P[:, 0], P[:, 1]), .995)); h = float(P[:, 2].max()); info[k] = (rad * 2.04, h * 1.01); T, F = geo[k, 1] if k == 'birch' else (T, F); os = [obj(T, False), obj(F, True)]
    for mode, vt in (('color', 'Standard'), ('normal', 'Raw')):
        for o, lf in zip(os, (False, True)): o.data.materials.clear(); o.data.materials.append(material(lf, mode))
        sc.view_settings.view_transform = vt; W, Hh = info[k]; R = sc.render; R.resolution_x = CW; R.resolution_y = CH; cam.data.sensor_fit = 'HORIZONTAL'; cam.data.ortho_scale = W; asp = (Hh / CH) / (W / CW); R.pixel_aspect_x = 1 if asp >= 1 else 1 / asp; R.pixel_aspect_y = max(asp, 1)
        for v in range(8):
            a = v / 8 * 2 * math.pi; cam.matrix_world = Matrix.Rotation(a, 4, 'Z') @ Matrix.Translation((0, -60, Hh / 2)) @ Matrix.Rotation(math.pi / 2, 4, 'X'); f = PREV / 'tmp/imp.png'; R.filepath = str(f); R.image_settings.file_format = 'PNG'; R.image_settings.color_mode = 'RGBA'; bpy.ops.render.render(write_still=True); q = load(f); y, x = row * CH, v * CW
            if k == 'birch':   # 細い枝を消えない濃さにし、幹につながらないかけら（宙に浮く点）を捨てる
                q[..., 3] = np.clip(q[..., 3] * 1.7, 0, 1)
                if mode == 'color': m = q[..., 3] > .36; sd = np.zeros_like(m); sd[int(CH * .75):] = True; kp[v] = grow(sd, m)
                q[..., 3] *= np.maximum(kp[v], 0)
            if mode == 'color': IA[y:y + CH, x:x + CW] = q
            else: IN[y:y + CH, x:x + CW, :3] = q[..., :3] * (q[..., 3:] > .05) + np.array([.5, .5, 1]) * (q[..., 3:] <= .05)
    for o in os: bpy.data.objects.remove(o)
a = IA[..., 3:4]; acc = IA[..., :3] * a; w = a[..., 0].copy(); r = acc.copy(); ww = w.copy()
for s in (2, 6, 24):
    b = blur(w, s); kk = np.clip(1 - ww * 4, 0, 1); ww = ww + kk * b
    for ch in range(3): r[..., ch] += kk * blur(acc[..., ch], s)
IA[..., :3] = np.where(a > .3, IA[..., :3], r / np.maximum(ww, 1e-4)[..., None])
IA[::512, :, 3] = 0; IA[511::512, :, 3] = 0; IA[:, ::256, 3] = 0; IA[:, 255::256, 3] = 0
IN[..., 3] = 1
if ONLY: IA[:1536], IN[:1536] = A0[:1536], N0[:1536]   # ほかの木の行は元の画素のまま
save_png(OUT / 'Textures/impostor_albedo.png', IA); save_png(OUT / 'Textures/impostor_normal.png', IN)
save_png(PREV / 'tmp/impostor.png', (IA[..., :3] * a + np.array([.62, .66, .7]) * (1 - a))[::2, ::2])
json.dump({'impostor': info, 'tris': stats}, open(OUTM / 'trees.json', 'w'), indent=1); print(stats, info)
