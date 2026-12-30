"""建物を組み立てる道具。1棟 = 建具つきの外殻 + 家具 + ガラス + 扉 + 当たり判定 + 目印。z 上、z=0 が地面。"""
from common import *
import math
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
BATTEN, CLAP, RAW, FLOOR, PANEL, PLASTER, CORR, SLATE, CONC, STONE, PLATE, CANVAS, LOG, LINO, TURF, PLAIN, SPRIG, DIAMOND, TILES, STEEL = range(20)
TILE = [1.6, 1.5, 1.5, 1.5, 1.6, 3, 1.25, 2.4, 3, 2.2, 4, 2, 1.8, 1.8, 2.5, 1.5, 1.5, 1.4, 1.5, 1.2]
RED, OCHRE, WHITE, GREY, GREEN, BLUE = (.36, .075, .05), (.62, .38, .12), (.78, .76, .70), (.42, .43, .42), (.16, .22, .17), (.17, .25, .31)
CREAM, SAGE, DUSK, BLACK, WARM = (.70, .66, .54), (.42, .47, .38), (.40, .46, .50), (.05, .05, .055), (.55, .45, .33)
PROPS = json.load(open(OUT / 'Meshes/props.json'))
def deco(fn):
    """室内の小物。近い時だけ描く部品（clutter）へ入れる。"""
    def g(s, *a, **k):
        n = len(s.f); fn(s, *a, **k)
        for f in s.f[n:]: f['deco'] = True
    return g
def rigid(fn):
    """家具と小物: 棟を広げても大きさは変えず、位置だけ動かす。机や棚の上の物は、その家具からのずれを保つ。"""
    def g(s, *a, **k):
        if s.k == 1: return fn(s, *a, **k)
        p = a[0] if isinstance(a[0], (tuple, list)) else a[1:3] if isinstance(a[0], str) else a[:2]; o, k0 = s.M, s.k; s.M = s.fixed(float(p[0]), float(p[1])); s.k = 1
        try: return fn(s, *a, **k)
        finally: s.M, s.k = o, k0
    return g
def holds(half):
    """上に物を載せる家具。half(引数) = (半幅, 半奥行き)"""
    def d(fn):
        def g(s, *a, **k):
            i = 1 if isinstance(a[0], str) else 0
            if s.k != 1 and s.top: s.size = (*half(a, k), math.radians(a[i + 2] if len(a) > i + 2 else k.get('yaw', 0)))
            r = fn(s, *a, **k)
            if s.k != 1 and s.top: x, y, w = float(a[i]), float(a[i + 1]), math.radians(a[i + 2] if len(a) > i + 2 else k.get('yaw', 0)); hx, hy = half(a, k); c = s.spot(x, y, hx, hy, w); s.anchors.append((x, y, hx, hy, w, c.x, c.y))
            return r
        return g
    return d
class Bld:
    def __init__(s, name, k=1.):
        s.boot(name); s.k = s.K = k; s.anchors = []; s.lines = []; s.size = None; s.M = Matrix.Diagonal((k, k, 1, 1))
    @property
    def top(s): return all(abs(v) < 1e-9 for v in (s.M[0][3], s.M[1][3], s.M[0][1]))
    def fixed(s, x, y):
        """(x, y) に置く物の、伸び縮みしない置き方"""
        size, s.size = s.size, None; c = s.M @ Vector((x, y, 0))
        if s.top and size: c = s.spot(x, y, *size)
        elif s.top:
            c = s.spot(x, y, .06, .06, 0)
            for ax, ay, hx, hy, w, mx, my in reversed(s.anchors):
                dx, dy = x - ax, y - ay; u, v = dx * math.cos(w) + dy * math.sin(w), -dx * math.sin(w) + dy * math.cos(w)
                if abs(u) <= hx and abs(v) <= hy: c = Vector((mx + dx, my + dy, 0)); break
        return Matrix.Translation(c) @ s.M.to_3x3().normalized().to_4x4() @ Matrix.Translation((-x, -y, 0))
    def spot(s, x, y, hx, hy, w):
        """広げた後の場所。壁ぎわの物は、壁からの離れ方を広げる前のまま保つ（壁との間にすき間を作らない）"""
        k = s.K; ex = abs(hx * math.cos(w)) + abs(hy * math.sin(w)); ey = abs(hx * math.sin(w)) + abs(hy * math.cos(w)); best = [(.30, 0), (.30, 0)]
        for x0, y0, x1, y1 in s.lines:
            if abs(x0 - x1) < .01 and min(y0, y1) - .1 < y < max(y0, y1) + .1: g = abs(x - x0) - ex; best[0] = min(best[0], (g, (x0 - x) * (k - 1))) if g > -.2 else best[0]
            if abs(y0 - y1) < .01 and min(x0, x1) - .1 < x < max(x0, x1) + .1: g = abs(y - y0) - ey; best[1] = min(best[1], (g, (y0 - y) * (k - 1))) if g > -.2 else best[1]
        return Vector((x * k + best[0][1], y * k + best[1][1], 0))
    def boot(s, name): s.name = name; s.f = []; s.glass = []; s.boxes = []; s.doors = []; s.marks = []; s.props = []; s.rooms = []; s.M = Matrix.Identity(4); s.plugs = []
    # --- 面。tag: e = 近・遠の両方、d = 近だけ、f = 遠だけ
    def poly(s, P, sl, tint=(1, 1, 1), tag='d', sub=1.3, swap=False, out=None, two=False, uvs=None, g=None, edge=False):
        P = [Vector(p) for p in P]; n = (P[1] - P[0]).cross(P[2] - P[0]).normalized()
        if out is not None and n.dot(Vector(out)) < 0: P = P[::-1]; n = -n; uvs = uvs[::-1] if uvs else None; g = g[::-1] if g else None
        t = Vector((1, 0, 0)) if abs(n.z) > .75 else Vector((-n.y, n.x, 0)).normalized(); b = n.cross(t); T = TILE[sl]
        def uv(p): p = Vector((p.x * s.k, p.y * s.k, p.z)); u, v = p.dot(t) / T, p.dot(b) / T; return (v, u) if swap else (u, v)
        NM = s.M.to_3x3().inverted().transposed(); s.f.append(dict(P=[s.M @ p for p in P], n=(NM @ n).normalized(), uv=uvs or [uv(p) for p in P], sl=sl, c=tint, tag=tag, sub=sub, g=g or [0] * len(P), edge=edge, two=two))
        if two: s.f.append(dict(P=[s.M @ p for p in P[::-1]], n=-(NM @ n).normalized(), uv=uvs[::-1] if uvs else [uv(p) for p in P[::-1]], sl=sl, c=tint, tag=tag, sub=sub, g=(g or [0] * len(P))[::-1], edge=edge))
    def raw(s, P, uv, N, cv, sl, tag='d', two=False, g=None):
        """なめらかな面を頂点ごとの色つきで置く。向きは法線に合わせる。"""
        P = [Vector(p) for p in P]; N = [Vector(n) for n in N]; g = g or [0] * len(P); n = (P[2] - P[0]).cross(P[-1] - P[1])
        if n.length < 1e-9: return
        if n.dot(sum(N, Vector())) < 0: P, uv, N, cv, g = [q[::-1] for q in (P, uv, N, cv, g)]; n = -n
        if two: s.raw(P[::-1], uv[::-1], [-q for q in N[::-1]], cv[::-1], sl, tag, False, g[::-1]); s.f[-1]['two'] = True
        R = s.M.to_3x3().inverted().transposed(); s.f.append(dict(P=[s.M @ p for p in P], n=(R @ n).normalized(), uv=list(uv), sl=sl, c=cv[0], cv=[tuple(min(1, max(0, float(x))) for x in c) for c in cv], tag=tag, sub=9, g=list(g), edge=False, two=two, sm=[(R @ q).normalized() for q in N]))
    def box(s, a, b, sl, tint=(1, 1, 1), tag='d', col=False, skip='', sub=1.6):
        a, b = [min(q) for q in zip(a, b)], [max(q) for q in zip(a, b)]
        if s.k != 1 and s.top and max(b[0] - a[0], b[1] - a[1]) < .75 and s.held((a[0] + b[0]) / 2, (a[1] + b[1]) / 2): return s.small(a, b, sl, tint, tag, col, skip, sub)
        x0, y0, z0 = a; x1, y1, z1 = b; dx, dy, dz = x1 - x0, y1 - y0, z1 - z0; g = sl in (RAW, PLAIN, BATTEN, PANEL)
        F = {'x': ([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], (-1, 0, 0), dy > dz), 'X': ([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], (1, 0, 0), dy > dz), 'y': ([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], (0, -1, 0), dx > dz), 'Y': ([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], (0, 1, 0), dx > dz), 'z': ([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, -1), dx > dy), 'Z': ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], (0, 0, 1), dx > dy)}
        for k, (P, o, w) in F.items():
            if k not in skip: s.poly(P, sl, tint, tag, sub, g and w, o)
        if col: s.col(a, b)
    def held(s, x, y): return any(abs((x - ax) * math.cos(w) + (y - ay) * math.sin(w)) <= hx and abs(-(x - ax) * math.sin(w) + (y - ay) * math.cos(w)) <= hy for ax, ay, hx, hy, w, *_ in s.anchors)
    def small(s, a, b, *r):
        o, k0 = s.M, s.k; s.M = s.fixed((a[0] + b[0]) / 2, (a[1] + b[1]) / 2); s.k = 1; s.box(a, b, *r); s.M, s.k = o, k0
    def col(s, a, b, kind='wall'):
        a, b = Vector(a), Vector(b); c = s.M @ ((a + b) / 2); m3 = s.M.to_3x3(); q = m3.normalized().to_quaternion(); s.boxes.append(dict(c=list(c), s=[abs(v) * m3.col[i].length for i, v in enumerate(b - a)], q=[q.x, q.y, q.z, q.w], k=kind))
    def ramp(s, a, b, w, th=.1):
        """a から b へ上る当たり用の板。a, b は上面の中心線。"""
        a, b = Vector(a), Vector(b); d = b - a; L = d.length; x = d.normalized(); y = Vector((-x.y, x.x, 0)).normalized(); z = x.cross(y); m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = (a + b) / 2 - z * th / 2; o = s.M; s.M = o @ m; s.col((-L / 2, -w / 2, -th / 2), (L / 2, w / 2, th / 2), 'ramp'); s.M = o
    def at(s, x=0, y=0, z=0, yaw=0, pitch=0, roll=0): return _At(s, Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(pitch), 4, 'X') @ Matrix.Rotation(math.radians(roll), 4, 'Y'))
    def wall(s, a, b, z0, z1, th, mo, mi, ops=(), ext=True, trim=WHITE, sub=1.3):
        """a→b の左側が外（mo）、右側が内（mi）。ops = [(中心までの距離, 幅, 下端, 高さ, 種類, 追加)]。mo/mi = (画像, 色)。"""
        s.lines += [(a[0], a[1], b[0], b[1])] if s.top else []; a, b = Vector((*a, 0)), Vector((*b, 0)); L = (b - a).length; ang = math.degrees(math.atan2(b.y - a.y, b.x - a.x)); h = th / 2
        with s.at(a.x, a.y, 0, ang):
            X = sorted({0, L, *[q for o in ops for q in (o[0] - o[1] / 2, o[0] + o[1] / 2)]}); Z = sorted({z0, z1, *[q for o in ops for q in (z0 + o[2], z0 + o[2] + o[3])]})
            for x0, x1 in zip(X, X[1:]):
                for q0, q1 in zip(Z, Z[1:]):
                    if any(o[0] - o[1] / 2 < (x0 + x1) / 2 < o[0] + o[1] / 2 and z0 + o[2] < (q0 + q1) / 2 < z0 + o[2] + o[3] for o in ops): continue
                    under = [z0 + o[2] for o in ops if o[4] == 'win' and abs(o[0] - (x0 + x1) / 2) < o[1] / 2 and z0 + o[2] >= q1 - .01]; gr = (lambda z, t=min(under): max(0, 1 - (t - z) / 1.1)) if under else (lambda z: 0)
                    if ext and mo[0] in (BATTEN, CLAP, LOG): s.relief(x0, x1, q0, q1, h, mo, gr)
                    else: s.poly([(x0, h, q0), (x1, h, q0), (x1, h, q1), (x0, h, q1)], mo[0], mo[1], 'd', sub * (1.6 if ext else .8), False, (0, 1, 0), g=[gr(q0), gr(q0), gr(q1), gr(q1)], edge=not ext)
                    s.skin(x0, x1, q0, q1, -h, -1, mi, sub, z0, z1)
                    if not ext and s.rooms: s.f.pop(-1 - s.lastskin) if s.room(x0, x1, q0, h) else None; s.skin(x0, x1, q0, q1, h, 1, mo, sub, z0, z1) if s.room(x0, x1, q0, h) else None
            if ext: s.poly([(0, h, z0), (L, h, z0), (L, h, z1), (0, h, z1)], mo[0], mo[1], 'f', 9, False, (0, 1, 0))
            cuts = sorted(ops, key=lambda o: o[0]); x = 0
            for o in cuts:
                l, r = o[0] - o[1] / 2, o[0] + o[1] / 2
                if l > x + .01: s.col((x, -h, z0), (l, h, z1))
                if o[2] > .02: s.col((l, -h, z0), (r, h, z0 + o[2]))
                if z0 + o[2] + o[3] < z1 - .02: s.col((l, -h, z0 + o[2] + o[3]), (r, h, z1), 'lintel')
                x = r; s.opening(o, z0, h, ext, trim, mi)
            if x < L - .01: s.col((x, -h, z0), (L, h, z1))
    def room(s, x0, x1, z, y):
        """壁の面の少し内側がどの部屋か。"""
        p = s.M @ Vector(((x0 + x1) / 2, y + (.2 if y > 0 else -.2), z + .1)); return next((r for r in s.rooms if r['box'][0] * s.K < p.x < r['box'][1] * s.K and r['box'][2] * s.K < p.y < r['box'][3] * s.K), None)
    def skin(s, x0, x1, q0, q1, y, sg, mi, sub, z0, z1):
        """室内の壁1区画。部屋の決まり（腰板・壁紙・幅木・見切り・廻り縁）があればそれに従う。"""
        n0 = len(s.f); cut = [x0, x1]; inv = s.M.inverted()
        for r in s.rooms:   # 外壁が2部屋にまたがる所で分ける
            a, b, c, d = [v * s.K for v in r['box']]
            for P in ((a, c), (b, d), (a, d), (b, c)):
                q = inv @ Vector((*P, 0)); cut += [q.x] if x0 + .02 < q.x < x1 - .02 and abs(q.y - y) < .4 else []
        cut = sorted({round(c, 4) for c in cut}); cut = [c for i, c in enumerate(cut) if i == 0 or c - cut[i - 1] > .02]
        for a, b in zip(cut, cut[1:]):
            r = s.room(a, b, q0, y); F4 = lambda z, w, sl, c, sb=.8: s.poly([(a, y, z), (b, y, z), (b, y, w), (a, y, w)], sl, c, 'd', sub * sb, False, (0, sg, 0), edge=True)
            if not r: F4(q0, q1, *mi); continue
            zr = z0 + r.get('h', 0); up, lo = r['up'], r.get('low')
            if lo and q0 < zr - .01 < q1 - .01 and zr < q1 - .01: F4(q0, zr, *lo); F4(zr, q1, *up)
            else: F4(q0, q1, *(lo if lo and q1 <= zr + .01 else up))
            bar = lambda z, w, t, c: s.box((a, min(y, y + sg * t), z), (b, max(y, y + sg * t), w), PLAIN, c, sub=9, skip='xX' + ('y' if sg > 0 else 'Y') + ('z' if z < z0 + .01 else ''))
            if q0 < z0 + .01: bar(z0, z0 + r.get('base', .11), .016, r['trim'])   # 幅木
            if lo and q0 <= zr < q1: bar(zr - .012, zr + .028, .026, r['trim'])   # 見切り
            if q1 > z1 - .01 and r.get('top', .07): bar(z1 - r.get('top', .07), z1, .030, r['trim'])   # 廻り縁
        s.lastskin = len(s.f) - n0
    def beams(s, xs, y0, y1, z, w=.12, d=.14, c=(.8, .75, .7)): [s.box((x - w / 2, y0, z - d), (x + w / 2, y1, z), FLOOR, c, skip='Z') for x in xs]   # 天井の梁
    @rigid
    def pendant(s, x, y, z, drop=.62, c=(.12, .20, .17), r=.17):
        """天井から下がる電灯。琺瑯のかさは外が色つき、内側が白。"""
        n0 = len(s.f); s.cyl((x, y, z - .035), .05, .05, .035, PLAIN, (.62, .60, .54), 10); s.poly([(x + .05 * math.cos(k * .6283), y + .05 * math.sin(k * .6283), z - .035) for k in range(10)], PLAIN, (.62, .60, .54), 'd', 9, out=(0, 0, -1)); s.tube([(x, y, z), (x + .006, y, z - drop * .5), (x, y, z - drop + .10)], .006, BLACK, n=4); s.cyl((x, y, z - drop + .055), .028, .022, .055, PLAIN, (.10, .10, .10), 8)
        P = [(.030, .060), (.075, .042), (r * .82, -.020), (r, -.065)]; R = [(math.cos(2 * math.pi * k / 14), math.sin(2 * math.pi * k / 14)) for k in range(15)]
        for (r0, h0), (r1, h1) in zip(P, P[1:]):
            for (a, b), (e, f) in zip(R, R[1:]):
                q = [(x + a * r0, y + b * r0, z - drop + h0), (x + e * r0, y + f * r0, z - drop + h0), (x + e * r1, y + f * r1, z - drop + h1), (x + a * r1, y + b * r1, z - drop + h1)]; m = Vector((a + e, b + f, .8)); nn = [(a, b, .5), (e, f, .5), (e, f, .5), (a, b, .5)]; u = [(.1, .1), (.2, .1), (.2, .2), (.1, .2)]
                s.raw(q, u, nn, [c] * 4, PLAIN, two=False); s.raw([Vector(p) - Vector((0, 0, .003)) for p in q], u, [(-i, -j, -k) for i, j, k in nn], [(.74, .73, .66)] * 4, PLAIN); s.f[-1]['two'] = s.f[-2]['two'] = True
        s.cyl((x, y, z - drop - .045), .020, .030, .055, PLAIN, (.80, .78, .68), 8); s.cyl((x, y, z - drop - .062), .012, .020, .017, PLAIN, (.80, .78, .68), 8, cap=False)
        for f in s.f[n0:]: f['deco'] = True
    @rigid
    def tube_light(s, x, y, z, yaw, L=1.2):
        """診療所の天井灯。白い樋に2本の管。"""
        n0 = len(s.f)
        with s.at(x, y, z, yaw): s.box((-L / 2, -.075, -.055), (L / 2, .075, 0), PLAIN, (.68, .69, .66), skip='Z', sub=9); [s.box((q - .02, -.075, -.095), (q + .02, .075, -.055), PLAIN, (.60, .61, .58), sub=9) for q in (-L / 2 + .02, L / 2 - .02)]; o = s.M; s.M = o @ Matrix.Translation((-L / 2 + .03, 0, -.078)) @ Matrix.Rotation(math.pi / 2, 4, 'Y'); [s.cyl((0, q, 0), .014, .014, L - .06, PLAIN, (.86, .87, .84), 6, cap=False) for q in (-.036, .036)]; s.M = o
        for f in s.f[n0:]: f['deco'] = True
    def relief(s, x0, x1, q0, q1, h, mo, gr=lambda z: 0, top=None):
        """外壁の板を形で作る。目板 = 縦の細板、下見板 = 下端が前に出る重なり、丸太 = 丸み。top(x) は妻壁の斜めの上端。"""
        sl, c = mo; T = TILE[sl]; tp = top or (lambda x: q1); ox = s.M @ Vector((0, 0, 0)); off = round((ox.x * .37 + ox.y * .73) % 1, 3)
        if sl == BATTEN:
            n = max(1, math.ceil((x1 - x0) / 1.4)) if not top else 2
            for k in range(n): a, b = x0 + (x1 - x0) * k / n, x0 + (x1 - x0) * (k + 1) / n; s.poly([(a, h, q0), (b, h, q0), (b, h, tp(b)), (a, h, tp(a))], sl, c, 'd', 1.4 if not top else 9, False, (0, 1, 0), uvs=[(a / T, q0 / T + off), (b / T, q0 / T + off), (b / T, tp(b) / T + off), (a / T, tp(a) / T + off)], g=[gr(q0), gr(q0), gr(tp(b)), gr(tp(a))])
            k0 = math.ceil((x0 + .03) / .2)
            while k0 * .2 < x1 - .03:
                x = k0 * .2; w = .024; e = h + .021; u = (k0 * .618 % 1 * 8 // 1 + .30) / 8; k0 += 1; t = tp(x) - (0 if not top else .02)
                if t - q0 < .04: continue
                v0, v1 = q0 / T + x * .3, t / T + x * .3
                for a, b, n2 in (((x - w, e), (x + w, e), (0, 1, 0)), ((x - w, h), (x - w, e), (-1, 0, 0)), ((x + w, e), (x + w, h), (1, 0, 0))): s.poly([(*a, q0), (*b, q0), (*b, t), (*a, t)], sl, c, 'd', 1.8, False, n2, uvs=[(u, v0), (u + .035, v0), (u + .035, v1), (u, v1)], g=[gr(q0), gr(q0), gr(t), gr(t)])
        else:
            step = .15 if sl == CLAP else .2; k = math.floor(q0 / step + 1e-4)
            while k * step < q1 - .005:
                a, b = max(q0, k * step), min(q1, (k + 1) * step); xl, xr = x0, x1
                if top: xl, xr = top((a + b) / 2) if False else s.span(top, x0, x1, (a + b) / 2)
                k += 1
                if xr - xl < .04 or b - a < .004: continue
                n = max(1, math.ceil((xr - xl) / 2.4)); f = lambda z: (z - (k - 1) * step) / step
                pr = [(h + .021 * (1 - f(a)) + .003, a), (h + .021 * (1 - f(b)) + .003, b)] if sl == CLAP else [(h - .02 + .10 * math.sqrt(max(0, 1 - (2 * f(z) - 1) ** 2)), z) for z in (a, a + (b - a) * .14, a + (b - a) * .5, a + (b - a) * .86, b)]
                for m in range(n):
                    p, q = xl + (xr - xl) * m / n, xl + (xr - xl) * (m + 1) / n; uo = off + (k * .37) % 1
                    for (y0, z0), (y1, z1) in zip(pr, pr[1:]): s.poly([(p, y0, z0), (q, y0, z0), (q, y1, z1), (p, y1, z1)], sl, c, 'd', 9, False, (0, 1, 0), uvs=[(p / T + uo, z0 / T), (q / T + uo, z0 / T), (q / T + uo, z1 / T), (p / T + uo, z1 / T)], g=[gr(z0), gr(z0), gr(z1), gr(z1)])
                    if sl == CLAP and a - k * step + step < .01: s.poly([(p, h - .002, a), (q, h - .002, a), (q, pr[0][0], a), (p, pr[0][0], a)], RAW, (.5, .5, .5), 'd', 9, False, (0, 0, -1))
    def span(s, top, x0, x1, z):
        X = [x0 + (x1 - x0) * i / 200 for i in range(201)]; I = [x for x in X if top(x) >= z]; return (min(I), max(I)) if I else (0, 0)
    def tube(s, P, r, tint, sl=PLAIN, n=6, tag='d'):
        """折れ線に沿う管（雨どいの縦管、配管、取っ手）。"""
        P = [Vector(p) for p in P]; R = []; a = None
        for i, p in enumerate(P):   # 断面の向きを前の節から引き継ぎ、ねじれを防ぐ
            d = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized(); a = d.orthogonal() if a is None else a - d * a.dot(d); a = (a if a.length > .05 else d.orthogonal()).normalized(); b = d.cross(a); R.append([p + (a * math.cos(2 * math.pi * k / n) + b * math.sin(2 * math.pi * k / n)) * r for k in range(n)])
        for u, v, p, q in zip(R, R[1:], P, P[1:]):
            for k in range(n): j = (k + 1) % n; o = (u[k] + u[j] + v[k] + v[j]) / 4 - (p + q) / 2; s.poly([u[k], u[j], v[j], v[k]], sl, tint, tag, 3, False, o)
    def gutter(s, x0, x1, y, z, sg, ground=-.3, wally=None, c=(.30, .32, .33), down=(1,), og=.35):
        r = .062; N = 5; pts = [(y + sg * (r - r * math.cos(math.pi * k / N)), z - r * math.sin(math.pi * k / N)) for k in range(N + 1)]
        for (a, b), (d, e) in zip(pts, pts[1:]): s.poly([(x0, a, b), (x1, a, b), (x1, d, e), (x0, d, e)], PLATE, c, 'd', 9, two=True)
        for x in (x0, x1): s.poly([(x, a, b) for a, b in pts], PLATE, c, 'd', 9, two=True)
        k = x0 + .3
        while k < x1: s.box((k - .012, min(y, y + sg * 2 * r) - .004, z - .008), (k + .012, max(y, y + sg * 2 * r) + .004, z + .006), PLAIN, (.2, .2, .2)); k += .9
        for d in down:
            x = x1 - og - .16 if d > 0 else x0 + og + .16; yc = y + sg * r; yw = wally + sg * .075; s.tube([(x, yc, z - r), (x, yc, z - .14), (x, yw, z - .50), (x, yw, ground + .22), (x, yw + sg * .14, ground + .12)], .036, c, PLATE, 7)
            for h in (z - .8, z - 1.7): s.box((x - .05, min(wally, yw + sg * .042), h), (x + .05, max(wally, yw + sg * .042), h + .03), PLAIN, (.2, .2, .2))
    @rigid
    def chimney(s, x, y, z0, z1, w=.62, d=.62):
        s.box((x - w / 2, y - d / 2, z0), (x + w / 2, y + d / 2, z1), STONE, tag='e', skip='zZ', sub=2); s.box((x - w / 2 - .06, y - d / 2 - .06, z1 - .10), (x + w / 2 + .06, y + d / 2 + .06, z1), CONC, tag='e'); s.box((x - w / 2 - .03, y - d / 2 - .03, z1 - .26), (x + w / 2 + .03, y + d / 2 + .03, z1 - .18), STONE); s.cyl((x, y, z1), .13, .115, .30, PLAIN, (.33, .17, .11), 10, 'e', False); s.cyl((x, y, z1 + .02), .10, .10, .24, PLAIN, BLACK, 8, cap=True)
        s.box((x - w / 2 - .05, y - d / 2 - .05, z0), (x + w / 2 + .05, y + d / 2 + .05, z0 + .12), PLATE, (.28, .29, .30), skip='z')
    @rigid
    def lamp(s, x, y, z, yaw):
        with s.at(x, y, z, yaw): s.tube([(0, 0, 0), (0, .16, .05), (0, .24, 0)], .012, BLACK); s.cyl((0, .24, -.10), .13, .03, .11, PLAIN, (.10, .16, .13), 12, cap=False); s.cyl((0, .24, -.13), .035, .045, .07, PLAIN, (.8, .78, .65), 8); s.box((-.05, 0, -.07), (.05, .02, .07), PLAIN, BLACK)
    @rigid
    def inlet(s, x, y, z, yaw):   # 電線の引き込み。目印 wire の位置へ C# が電線を張る
        with s.at(x, y, z, yaw):
            s.box((-.03, 0, -.25), (.03, .03, .35), PLATE, (.3, .3, .3)); s.tube([(0, .03, .25), (0, .28, .30)], .014, (.3, .3, .3)); [s.cyl((q, .28, .27), .03, .024, .09, PLAIN, (.62, .60, .55), 7) for q in (-.09, .09)]; s.box((-.11, .27, .26), (.11, .295, .285), PLATE, (.3, .3, .3)); s.tube([(.09, .27, .28), (.10, .10, .05), (.05, .03, -.3), (.05, .03, -1.5)], .011, BLACK, n=5); s.box((-.12, 0, -1.95), (.18, .12, -1.5), PLATE, (.38, .41, .40)); s.mark('wire', 'inlet', 0, .28, .36)
    def emblem(s, x, y, z, R, c):
        """VARGSUND の手当ての印。切れ目のある輪としずく（この作品だけの形）。-y を向く。"""
        n = 28; P = lambda a, r: (x + math.sin(a) * r, y, z + math.cos(a) * r)
        for k in range(n):
            a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            if k in (6, 7, 20, 21): continue
            s.poly([P(a, R), P(b, R), P(b, R * .82), P(a, R * .82)], PLAIN, c, 'd', 9, out=(0, -1, 0))
        dr = [(math.sin(t) * R * .34 * (1 if t > 1.2 and t < 5.08 else math.sin(min(t, 6.283 - t) / 1.2 * 1.571) ** 1.4), (math.cos(t) * .42 + (.26 if t < 1.2 or t > 5.08 else 0) * (1 - min(t, 6.283 - t) / 1.2)) * R - R * .08) for t in np.linspace(0, 6.283, 19)[:-1]]; [s.poly([(x, y, z - R * .1), (x + a[0], y, z + a[1]), (x + b[0], y, z + b[1])], PLAIN, c, 'd', 9, out=(0, -1, 0)) for a, b in zip(dr, dr[1:] + dr[:1])]
    # --- 生活の跡
    @rigid
    @deco
    def frame(s, x, y, z, yaw, w=.34, h=.44, c=(.25, .27, .24), tilt=0):
        with s.at(x, y, z, yaw, 0, tilt): s.box((-w / 2, 0, -h / 2), (w / 2, .022, h / 2), FLOOR); s.box((-w / 2 + .03, .022, -h / 2 + .03), (w / 2 - .03, .026, h / 2 - .03), CANVAS, c, skip='y')
    @rigid
    def paper(s, x, y, z, how, yaw, w, h, seed, c=(.68, .64, .53)):
        """手書きの紙。少し反り、字の列がある。how = table（上向き）/ wall（-y 向き）。w, h は半分の大きさ。"""
        r = np.random.default_rng(900 + seed); n0 = len(s.f); m = Matrix.Translation((x, y, z)) @ (Matrix.Rotation(math.radians(yaw), 4, 'Z') if how == 'table' else Matrix.Rotation(math.radians(90), 4, 'X') @ Matrix.Rotation(math.radians(yaw), 4, 'Z')); o = s.M; s.M = o @ m; lift = lambda u, v: .003 + .010 * max(0, u - .55) ** 2 * 4 * max(0, v) + .006 * max(0, -u - .5) ** 2 * 4 + .0015 * math.sin(v * 5 + seed)
        P = lambda u, v, up=0: Vector((u * w, v * h, lift(u, v) + up)); NX, NY = 4, 5
        for i in range(NX):
            for j in range(NY): u0, u1, v0, v1 = -1 + 2 * i / NX, -1 + 2 * (i + 1) / NX, -1 + 2 * j / NY, -1 + 2 * (j + 1) / NY; s.poly([P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1)], PLASTER, c, 'd', 9, out=(0, 0, 1))
        v = .78; ink = (.055, .06, .085)
        while v > -.80:
            u = -.80; end = r.uniform(.2, .82) if r.uniform() < .3 else .82
            while u < end: l = min(r.uniform(.07, .30), end - u); th = .012; s.poly([P(u, v + r.uniform(-.008, .008) - th, .0006), P(u + l, v - th, .0006), P(u + l, v + th + r.uniform(0, .012), .0006), P(u, v + th, .0006)], PLAIN, ink, 'd', 9, out=(0, 0, 1)); u += l + .045
            v -= .125 if r.uniform() > .16 else .22
        s.M = o
    @rigid
    @deco
    def coat(s, x, y, z, yaw, c):
        """釘に掛かった上着と布。肩から裾へ広がり、縦のひだと袖がある。"""
        with s.at(x, y, z, yaw):
            s.box((-.35, 0, 0), (.35, .02, .10), RAW); [s.tube([(q, .02, .05), (q, .07, .04), (q, .08, .08)], .007, BLACK, n=4) for q in (-.25, 0, .25)]
            def body(cx, L, w0, w1, dp, n):
                def f(u, v): a = (u - .5) * math.pi * 1.05; k = min(1, v * 5); w = (w0 + (w1 - w0) * v ** .7) * (.25 + .75 * math.sin(k * math.pi / 2)); fd = 1 + .16 * v * math.sin(u * n * 6.28 + v * 1.5); return (cx + math.sin(a) * w * fd, .022 + math.cos(a) * dp * (.45 + .55 * v) * fd + .02 * (1 - v), .06 - L * v - .035 * abs(math.sin(a)) * (1 - v) + .012 * v * math.sin(u * 17))
                return f
            s.grid(body(-.25, .96, .15, .215, .13, 3.5), 14, 9, CANVAS, c, 1, True)
            for sg in (-1, 1):
                def sleeve(u, v, sg=sg): a = u * 2 * math.pi; r = .052 - .012 * v; return (-.25 + sg * (.135 + .055 * v) + math.cos(a) * r, .075 + .02 * v + math.sin(a) * r * .8 + .008 * math.sin(v * 15), -.02 - .60 * v)
                s.grid(sleeve, 8, 6, CANVAS, tuple(v * .92 for v in c), 1, True)
            s.grid(body(.25, .62, .035, .12, .075, 4), 12, 7, CANVAS, tuple(min(1, v * 1.5 + .1) for v in c), 1, True)
    @rigid
    @deco
    def books(s, x, y, z, yaw, w, seed):
        """棚に並んだ本。高さ・厚み・色・傾きを変え、所々抜けている。"""
        r = np.random.default_rng(seed); C = [(.32, .07, .05), (.09, .14, .22), (.17, .22, .13), (.44, .36, .22), (.22, .13, .08), (.50, .47, .38), (.12, .12, .13), (.34, .20, .09)]
        with s.at(x, y, z, yaw):
            q = -w / 2
            while q < w / 2 - .05:
                t = r.uniform(.016, .05); h = r.uniform(.16, .25); d = r.uniform(.11, .16); c = C[int(r.integers(len(C)))]
                if r.uniform() < .12: q += r.uniform(.05, .12); continue
                lean = r.uniform(6, 16) if r.uniform() < .12 else 0
                with s.at(q + t / 2, 0, 0, 0, 0, lean): s.box((-t / 2, -d, 0), (t / 2, 0, h), PLAIN, c, sub=9); s.box((-t / 2 + .003, -d + .004, .004), (t / 2 - .003, .003, h - .005), PLASTER, (.72, .68, .56), sub=9); s.box((-t / 2 - .0008, -d - .0008, h * .72), (t / 2 + .0008, -d + .01, h * .80), PLAIN, tuple(min(1, v * 2.2 + .1) for v in c), sub=9)
                q += t + .002 + math.sin(math.radians(lean)) * h
    @rigid
    @deco
    def mug(s, x, y, z, yaw, c=(.62, .60, .52), r=.04, h=.09):
        with s.at(x, y, z, yaw): s.cyl((0, 0, 0), r * .92, r, h, PLAIN, c, 14, cap=False); s.cyl((0, 0, h - .012), r * .9, r * .9, .001, PLAIN, (.05, .035, .02), 14); s.tube([(r * .95, 0, h * .82), (r * 1.6, 0, h * .78), (r * 1.7, 0, h * .4), (r * .95, 0, h * .22)], .006, c, PLAIN, 6)
    @rigid
    @deco
    def pan(s, x, y, z, yaw, r=.13, lid=False):
        with s.at(x, y, z, yaw): s.cyl((0, 0, 0), r * .86, r, .055 if not lid else .13, PLAIN, (.045, .045, .05) if not lid else (.22, .30, .34), 18, cap=lid); s.cyl((0, 0, .006), r * .84, r * .84, .001, PLAIN, (.03, .028, .026), 18); (s.tube([(r, 0, .045), (r + .10, 0, .06), (r + .20, 0, .065)], .010, (.05, .05, .055), PLAIN, 6) if not lid else [s.cyl((0, 0, .13), .018, .024, .03, PLAIN, BLACK, 8)] + [s.tube([(q * r, -.03, .10), (q * (r + .035), 0, .105), (q * r, .03, .10)], .007, BLACK, PLAIN, 5) for q in (-1, 1)])
    @rigid
    @deco
    def kettle(s, x, y, z, yaw, c=(.30, .10, .07)):
        with s.at(x, y, z, yaw):
            s.grid(lambda u, v: (.095 * math.cos(u * 6.283) * math.sin(.35 + v * 2.45) ** .6, .095 * math.sin(u * 6.283) * math.sin(.35 + v * 2.45) ** .6, .075 - .075 * math.cos(.25 + v * 2.7)), 16, 9, PLAIN, c); s.cyl((0, 0, .145), .035, .012, .02, PLAIN, c, 12); s.cyl((0, 0, .165), .012, .012, .015, PLAIN, BLACK, 8); s.tube([(.08, 0, .06), (.125, 0, .10), (.15, 0, .15)], .014, c, PLAIN, 7); s.tube([(-.07, 0, .13), (-.075, 0, .21), (0, 0, .245), (.07, 0, .21), (.065, 0, .13)], .006, BLACK, PLAIN, 6)
    @rigid
    @deco
    def photo(s, x, y, z, yaw, seed=0, w=.13, h=.17):
        """卓上の写真立て。中は輪郭だけの独自の絵（浜と舟、岬の家など）。"""
        r = np.random.default_rng(seed)
        with s.at(x, y, z, yaw, 0, 0):
            with s.at(0, 0, 0, 0, 12): s.box((-w / 2, -.006, 0), (w / 2, .008, h), FLOOR, (.8, .7, .6), sub=9); a, b = -w / 2 + .014, w / 2 - .014; sk = (.42, .40, .34); s.box((a, -.0075, .014), (b, -.006, h - .014), PLASTER, sk, sub=9); s.box((a, -.0082, .014), (b, -.0075, h * .38), PLASTER, (.22, .20, .16), sub=9); m = r.uniform(-.02, .02); s.poly([(m - .025, -.0088, h * .36), (m + .025, -.0088, h * .36), (m + .018, -.0088, h * .62), (m - .018, -.0088, h * .62)], PLASTER, (.13, .115, .09), out=(0, -1, 0), sub=9); s.cyl((m, -.0088, h * .68), .013, .013, .0006, PLASTER, (.16, .14, .11), 10, axis='y')
            s.box((-.012, .02, 0), (.012, .055, .004), FLOOR, sub=9)
    @rigid
    @deco
    def lantern(s, x, y, z, yaw=0):
        with s.at(x, y, z, yaw): s.cyl((0, 0, 0), .065, .06, .055, PLATE, (.24, .30, .26), 14); s.cyl((0, 0, .055), .038, .048, .06, PLAIN, (.42, .43, .38), 12, cap=False); s.cyl((0, 0, .115), .048, .034, .06, PLAIN, (.42, .43, .38), 12, cap=False); s.cyl((0, 0, .175), .046, .022, .05, PLATE, (.24, .30, .26), 12); [s.tube([(q * .058, 0, .05), (q * .066, 0, .13), (q * .045, 0, .20)], .005, (.24, .30, .26), PLATE, 5) for q in (-1, 1)]; s.tube([(-.06, 0, .18), (-.05, 0, .27), (0, 0, .30), (.05, 0, .27), (.06, 0, .18)], .003, BLACK, PLAIN, 5)
    @rigid
    @deco
    def tools(s, x, y, z, yaw, w=1.1, seed=0):
        """壁の板に掛けた工具。のこ、金づち、釘抜き、縄、やすり。"""
        ir, wd = (.26, .25, .24), (.40, .28, .16)
        with s.at(x, y, z, yaw):
            s.box((-w / 2, 0, -.04), (w / 2, .02, .05), RAW); [s.tube([(q, .02, 0), (q, .06, .005), (q, .065, .03)], .004, BLACK, PLAIN, 5) for q in np.linspace(-w / 2 + .1, w / 2 - .1, 6)]; q = list(np.linspace(-w / 2 + .1, w / 2 - .1, 6)); r = np.random.default_rng(seed); r.shuffle(q)
            a = q[0]; s.box((a - .012, .03, -.30), (a + .012, .05, .01), FLOOR, sub=9); s.box((a - .055, .025, -.005), (a + .05, .055, .03), PLATE, ir, sub=9); a = q[1]; s.poly([(a - .055, .042, -.10), (a + .055, .042, -.10), (a + .02, .042, -.56), (a - .02, .042, -.56)], PLATE, (.40, .38, .36), two=True, sub=9); s.box((a - .06, .03, -.10), (a + .06, .053, .02), FLOOR, sub=9)
            a = q[2]; s.tube([(a, .04, .02), (a, .04, -.34), (a + .03, .045, -.40), (a + .07, .05, -.39)], .009, (.32, .07, .04), PLATE, 6); a = q[3]; s.grid(lambda u, v: (a + math.cos(u * 6.283) * (.09 + .022 * math.cos(v * 6.283)), .05 + .022 * math.sin(v * 6.283), -.10 + math.sin(u * 6.283) * (.12 + .022 * math.cos(v * 6.283))), 18, 7, CANVAS, (.44, .37, .24)); a = q[4]; s.box((a - .014, .035, -.24), (a + .014, .042, -.02), PLATE, ir, sub=9); s.box((a - .013, .028, -.05), (a + .013, .05, .06), FLOOR, sub=9)
    @rigid
    @deco
    def throw(s, x, y, z, yaw, w, d, hang, c, seed=0):
        """椅子や長椅子に掛けた毛布。手前へ垂れ、縁に縞がある。"""
        r = np.random.default_rng(seed); ph = r.uniform(0, 6, 4)
        def f(u, v):
            k = v * (d + hang); fold = .014 * math.sin(u * 13 + ph[0] + v * 2) + .008 * math.sin(u * 29 + ph[1]); px = (u - .5) * w * (1 + .05 * math.sin(v * 5 + ph[2]))
            return (px, -k, .012 + fold * .6) if k < d else (px, -d - .03 * min(1, (k - d) * 12) - fold - .01, .012 - (k - d) * (1 + .08 * math.sin(u * 6 + ph[3])))
        with s.at(x, y, z, yaw):
            for v0, v1, q in ((0, .10, .55), (.10, .16, 1.9), (.16, .84, 1), (.84, .90, 1.9), (.90, 1, .55)): s.grid(lambda u, v, v0=v0, v1=v1: f(u, v0 + (v1 - v0) * v), 14, max(2, int((v1 - v0) * 14)), CANVAS, tuple(min(1, t * q) for t in c), 1, True)
    @deco
    def litter(s, x0, x1, y0, y1, z, n, seed, kinds='pbcg'):
        """床や机に散らばった物。p 紙、b 瓶、c 缶、g ガラス片、t 布、w 木切れ、o 本、d 皿。"""
        r = np.random.default_rng(seed)
        for i in range(n):
            k = kinds[int(r.integers(len(kinds)))]; x, y, a = r.uniform(x0, x1), r.uniform(y0, y1), r.uniform(0, 360)
            with s.at(x, y, z, a):
                if k == 'p':
                    w = r.uniform(.07, .11); c = (.72, .70, .62) if r.uniform() < .6 else (.55, .50, .38); m = r.uniform(.004, .03); s.poly([(-w, -w * 1.4, .003), (0, -w * 1.4, .003 + m * .3), (0, w * 1.4, .003 + m * .3), (-w, w * 1.4, m)], PLASTER, c, 'd', 9, out=(0, 0, 1)); s.poly([(0, -w * 1.4, .003 + m * .3), (w, -w * 1.4, m * .8), (w, w * 1.4, .003), (0, w * 1.4, .003 + m * .3)], PLASTER, c, 'd', 9, out=(0, 0, 1))
                elif k == 'b':
                    c = [(.05, .10, .05), (.14, .07, .02), (.30, .34, .32)][int(r.integers(3))]
                    if r.uniform() < .5: s.cyl((0, 0, 0), .036, .036, .17, PLAIN, c, 9, cap=False); s.cyl((0, 0, .17), .036, .013, .05, PLAIN, c, 9, cap=False); s.cyl((0, 0, .22), .013, .014, .06, PLAIN, c, 7)
                    else: s.cyl((0, -.1, .036), .036, .036, .17, PLAIN, c, 9, axis='y'); s.cyl((0, .07, .036), .036, .013, .11, PLAIN, c, 9, axis='y')
                elif k == 'c': (s.cyl((0, 0, 0), .037, .037, .10, PLATE, (.55, .53, .48), 9) if r.uniform() < .4 else s.cyl((0, -.05, .037), .037, .037, .10, PLATE, (.45, .20, .14), 9, axis='y'))
                elif k == 'g': [s.poly([(q, w, .004), (q + r.uniform(.02, .07), w + r.uniform(-.02, .03), .008), (q + r.uniform(-.01, .04), w + r.uniform(.03, .08), .004)], PLAIN, (.34, .40, .40), 'd', 9, out=(0, 0, 1)) for q, w in r.uniform(-.13, .13, (5, 2))]
                elif k == 't':   # 脱ぎ捨てた布。縁は床に着き、中に数本のひだ
                    c = [(.16, .18, .22), (.24, .11, .08), (.30, .27, .20)][int(r.integers(3))]; ph = r.uniform(0, 6, 5); W2, D2 = r.uniform(.20, .32), r.uniform(.16, .26)
                    def rag(u, v, ph=ph, W2=W2, D2=D2):
                        a, b = u * 2 - 1, v * 2 - 1; e = max(0, 1 - max(abs(a), abs(b)) ** 3); rr = 1 + .16 * math.sin(math.atan2(b, a) * 3 + ph[0]) + .09 * math.sin(math.atan2(b, a) * 5 + ph[1]); return (a * W2 * rr, b * D2 * rr, .004 + e * (.018 + .030 * abs(math.sin(a * 4.2 + b * 1.6 + ph[2])) + .022 * abs(math.sin(b * 6.1 - a * 2.2 + ph[3]))))
                    s.grid(rag, 13, 12, CANVAS, c)
                elif k == 'w': L = r.uniform(.12, .45); s.box((-L, -.025, .0), (L, .025, .02), RAW)
                elif k == 'o': c = [(.30, .08, .06), (.10, .15, .22), (.20, .24, .14), (.45, .38, .24)][int(r.integers(4))]; s.box((-.07, -.10, 0), (.07, .10, .028), PLAIN, c); s.box((-.066, -.096, .004), (.073, .096, .024), PLASTER, (.75, .72, .62))
                else: s.cyl((0, 0, 0), .06, .10, .018, PLAIN, (.74, .73, .68), 12, cap=False); s.cyl((0, 0, 0), .06, .06, .004, PLAIN, (.70, .69, .64), 12)
    def opening(s, o, z0, h, ext, trim, mi):
        c, w, b, hh, kind = o[:5]; s.plugs += [[s.M @ Vector(p) for p in ((o[0] - o[1] / 2, y, z0 + o[2]), (o[0] + o[1] / 2, y, z0 + o[2]), (o[0] + o[1] / 2, y, z0 + o[2] + o[3]), (o[0] - o[1] / 2, y, z0 + o[2] + o[3]))] for y in (0,)]; ex = o[5] if len(o) > 5 else {}; l, r, q0, q1 = c - w / 2, c + w / 2, z0 + b, z0 + b + hh; j = .045; e = h + (.025 if ext else .015); i = h + .015
        s.box((l, -i, q0), (l + j, e, q1), PLAIN, trim); s.box((r - j, -i, q0), (r, e, q1), PLAIN, trim); s.box((l + j, -i, q1 - j), (r - j, e, q1), PLAIN, trim)   # 枠
        for y0, y1 in ((h, e + .012), (-i - .012, -h)):   # 額縁
            s.box((l - .09, y0, q0 - (.09 if kind == 'win' and y0 < 0 else 0)), (l + .02, y1, q1 + .09), PLAIN, trim); s.box((r - .02, y0, q0 - (.09 if kind == 'win' and y0 < 0 else 0)), (r + .09, y1, q1 + .09), PLAIN, trim); s.box((l + .02, y0, q1 - .02), (r - .02, y1, q1 + .09), PLAIN, trim)
        if kind == 'win':
            s.box((l + j, -i, q0), (r - j, e, q0 + j), PLAIN, trim); s.box((l - .12, h, q0 - .045), (r + .12, e + .06, q0), PLAIN, trim); s.box((l - .09, h, q0 - .15), (r + .09, e + .008, q0 - .045), PLAIN, trim); s.box((l - .02, -h - .06, q0 - .03), (r + .02, -i + .01, q0), PLAIN, trim); nx = ex.get('nx', 2); ny = ex.get('ny', 2); s.poly([(l, h + .012, q0), (r, h + .012, q0), (r, h + .012, q1), (l, h + .012, q1)], PLAIN, (.05, .06, .07), 'f', 9, False, (0, 1, 0))
            for k in range(1, nx): x = l + w * k / nx; s.box((x - .02, -.025, q0 + j), (x + .02, .025, q1 - j), PLAIN, trim)
            for k in range(1, ny): z = q0 + hh * k / ny; s.box((l + j, -.022, z - .018), (r - j, .022, z + .018), PLAIN, trim)
            s.col((l, -.03, q0), (r, .03, q1), 'glass')
            for a in range(nx):
                for d in range(ny):
                    if (a, d) in ex.get('broken', ()): continue
                    x0, x1 = l + w * a / nx, l + w * (a + 1) / nx; y0, y1 = q0 + hh * d / ny, q0 + hh * (d + 1) / ny; s.glass.append([s.M @ Vector(p) for p in ((x0, 0, y0), (x1, 0, y0), (x1, 0, y1), (x0, 0, y1))])
            if ex.get('boards'):
                for k, t in enumerate((.18, .5, .8)):
                    with s.at(c, e + .03, q0 + hh * t, 0, 0, [6, -8, 4][k]): s.box((-w / 2 - .16, -.014, -.075), (w / 2 + .16, .014, .075), RAW)
            if ex.get('curtain'):
                s.tube([(l - .14, -i - .085, q1 + .06), (r + .14, -i - .085, q1 + .06)], .011, (.25, .22, .18)); [s.box((q - .012, -i - .10, q1 + .045), (q + .012, -h, q1 + .075), PLAIN, (.25, .22, .18)) for q in (l - .10, r + .10)]
                for x0, x1 in ((l - .06, l + w * .28), (r - w * .28, r + .06)):
                    N = 6
                    for k in range(N): u0, u1 = x0 + (x1 - x0) * k / N, x0 + (x1 - x0) * (k + 1) / N; s.poly([(u0, -i - .07 - .03 * (k % 2), q0 - .12), (u1, -i - .07 - .03 * ((k + 1) % 2), q0 - .12), (u1, -i - .07 - .03 * ((k + 1) % 2), q1 + .06), (u0, -i - .07 - .03 * (k % 2), q1 + .06)], CANVAS, ex['curtain'], 'd', 3, two=True)
        elif kind == 'door':
            col = ex.get('col', GREEN); s.doors.append(dict(m=s.M @ Matrix.Translation((l + j + .004, 0, q0 + .012)), w=(w - 2 * j - .008) * s.k, h=hh - j - .018, col=col, ext=ext, open=ex.get('open', False), glass=ex.get('glass', False), rev=ex.get('rev', False)))
            if ext: s.poly([(l, h + .012, q0), (r, h + .012, q0), (r, h + .012, q1), (l, h + .012, q1)], PANEL, col, 'f', 9, False, (0, 1, 0))
    def gable(s, x0, x1, y0, y1, z, pitch, sl, tint=(1, 1, 1), over=.45, og=.35, th=.13, trim=WHITE, wall=(BATTEN, RED), wth=.18, inner=None, gut=True, raft=.62):
        """棟が x 方向の切妻屋根と妻壁。戻り値は棟の高さ。"""
        ym = (y0 + y1) / 2; hs = (y1 - y0) / 2; k = math.tan(math.radians(pitch)); zr = z + hs * k; ov = over; c = math.cos(math.radians(pitch)); t = th / c; trim_r = (.9, .88, .84)
        for sg in (-1, 1):
            ye = ym + sg * (hs + ov); ze = z - ov * k; a = x0 - og; b = x1 + og; s.poly([(a, ye, ze + t), (b, ye, ze + t), (b, ym, zr + t), (a, ym, zr + t)], sl, tint, 'e', 2.4, False, (0, sg * .3, 1)); s.poly([(a, ye, ze), (b, ye, ze), (b, ym, zr), (a, ym, zr)], RAW, (1, 1, 1), 'd', 1.6, False, (0, 0, -1))
            s.poly([(a, ye, ze - .03), (b, ye, ze - .03), (b, ye, ze + t), (a, ye, ze + t)], PLAIN, trim, 'e', 3, True, (0, sg, 0))
            for xx, o in ((a, -1), (b, 1)): s.poly([(xx, ye, ze - .05), (xx, ym, zr - .05), (xx, ym, zr + t + .02), (xx, ye, ze + t + .02)], PLAIN, trim, 'e', 3, True, (o, 0, 0)); s.poly([(xx - o * .03, ye, ze - .05), (xx - o * .03, ym, zr - .05), (xx - o * .03, ym, zr), (xx - o * .03, ye, ze)], PLAIN, trim, 'd', 3, True, (-o, 0, 0))
            if raft:
                q = a + .12
                while q < b: s.poly([(q - .035, ye + sg * -.02, ze - .13), (q - .035, ym + sg * (hs - .02), z - .13), (q - .035, ym + sg * (hs - .02), z), (q - .035, ye - sg * .02, ze)], RAW, trim_r, 'd', 9, True, (-1, 0, 0)); s.poly([(q + .035, ye + sg * -.02, ze - .13), (q + .035, ym + sg * (hs - .02), z - .13), (q + .035, ym + sg * (hs - .02), z), (q + .035, ye - sg * .02, ze)], RAW, trim_r, 'd', 9, True, (1, 0, 0)); s.poly([(q - .035, ye - sg * .02, ze - .13), (q + .035, ye - sg * .02, ze - .13), (q + .035, ym + sg * (hs - .02), z - .13), (q - .035, ym + sg * (hs - .02), z - .13)], RAW, trim_r, 'd', 9, True, (0, 0, -1)); q += raft
            if gut: s.gutter(a, b, ye + sg * .005, ze + t * .45, sg, 0, ym + sg * (hs + wth / 2), down=(1,) if sg > 0 else (-1,), og=og)
            y = (ye + ym) / 2; L = math.hypot(hs + ov, zr - ze); m = s.M; s.M = m @ Matrix.Translation(((a + b) / 2, y, (ze + zr) / 2 + t / 2)) @ Matrix.Rotation(-sg * math.radians(pitch), 4, 'X'); s.col(((a - b) / 2, -L / 2, -th / 2), ((b - a) / 2, L / 2, th / 2), 'roof'); s.M = m
        for xx, o in ((x0, -1), (x1, 1)):
            h = wth / 2; rel = wall[0] in (BATTEN, CLAP, LOG); s.poly([(xx + o * h, y0 - h, z), (xx + o * h, y1 + h, z), (xx + o * h, ym, zr + h * k)], wall[0], wall[1], 'f' if rel else 'e', 2.4, False, (o, 0, 0))
            if rel:
                W2 = hs + h
                with s.at(xx, ym, 0, -90 * o): s.relief(-W2, 0, z, zr + h * k, h, wall, top=lambda x: z + (W2 + x) * k); s.relief(0, W2, z, zr + h * k, h, wall, top=lambda x: z + (W2 - x) * k)
            if inner: s.poly([(xx - o * h, y0, z), (xx - o * h, y1, z), (xx - o * h, ym, zr)], inner[0], inner[1], 'd', 1.6, False, (-o, 0, 0))
            s.col((xx - h, ym - hs * .5, z), (xx + h, ym + hs * .5, z + hs * k * .5), 'roof')
        s.box((x0 - og, ym - .09, zr + t - .05), (x1 + og, ym + .09, zr + t + .04), PLAIN, (.2, .2, .21), 'e'); return zr + t
    def slab(s, x0, x1, y0, y1, zf, sl, tint=(1, 1, 1), found=STONE, deep=1.6, out=.09):
        s.poly([(x0, y0, zf), (x1, y0, zf), (x1, y1, zf), (x0, y1, zf)], sl, tint, 'd', .9, False, (0, 0, 1), edge=True); s.box((x0 - out, y0 - out, -deep), (x1 + out, y1 + out, zf - .06), found, (1, 1, 1), 'e', sub=3, skip='zZ'); s.poly([(x0 - out, y0 - out, zf - .06), (x1 + out, y0 - out, zf - .06), (x1 + out, y1 + out, zf - .06), (x0 - out, y1 + out, zf - .06)], found, (1, 1, 1), 'd', 3, False, (0, 0, 1)); s.col((x0 - out, y0 - out, -deep), (x1 + out, y1 + out, zf), 'floor')
    def ceil(s, x0, x1, y0, y1, z, sl=PANEL, tint=CREAM): s.poly([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], sl, tint, 'd', 1.1, False, (0, 0, -1), edge=True); s.col((x0, y0, z), (x1, y1, z + .06), 'ceil')
    @rigid
    def steps(s, x, y, yaw, zf, w=1.5, n=2, sl=RAW, run=.32, rail=False, land=.9):
        """扉の前の踏み板。yaw=0 で +y へ下りる。下りた先は地面より深くまで続ける。"""
        with s.at(x, y, 0, yaw):
            s.box((-w / 2, 0, zf - .12), (w / 2, land, zf - .02), sl, tag='d'); s.box((-w / 2 + .05, .06, -1.2), (-w / 2 + .17, land - .06, zf - .12), sl); s.box((w / 2 - .17, .06, -1.2), (w / 2 - .05, land - .06, zf - .12), sl); s.col((-w / 2, 0, -1.2), (w / 2, land, zf - .02), 'floor'); N = n + 4; dz = zf / (n + 1)
            for k in range(1, N): z = zf - .02 - dz * k; s.box((-w / 2, land + run * (k - 1), z - .09), (w / 2, land + run * k + .03, z), sl)
            for sx in (-1, 1): x0 = sx * (w / 2 - .05); s.poly([(x0, land, zf - .1), (x0, land + run * N, zf - .1 - dz * N), (x0, land + run * N, zf - .42 - dz * N), (x0, land, zf - .42)], sl, two=True)
            s.ramp((0, land + run * N, zf - .02 - dz * N), (0, land - .02, zf - .02), w)
    def corners(s, x0, x1, y0, y1, z0, z1, t=.09, c=WHITE):
        for x in (x0 - t, x1 + t):
            for y in (y0 - t, y1 + t): s.box((x - .06, y - .06, z0), (x + .06, y + .06, z1), PLAIN, c, 'e', skip='zZ', sub=4)
    @holds(lambda a, k: tuple(q * k.get('scale', 1) / 2 + .03 for q in PROPS[a[0]]['size'][:2]))
    @rigid
    def prop(s, n, x, y, yaw=0, z=0, col=True, scale=1):
        s.props.append((n, s.M @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Scale(scale, 4))); d = [q * scale for q in PROPS[n]['size']]
        if col:
            with s.at(x, y, z, yaw): s.col((-d[0] / 2, -d[1] / 2, 0), (d[0] / 2, d[1] / 2, d[2]), 'prop')
    def loot(s, kind, x, y, z, yaw=0): p = (s.M if s.k == 1 else s.fixed(x, y)) @ Vector((x, y, z + .01)); s.marks.append(dict(t='loot', k=kind, p=list(p), yaw=yaw))
    def infected(s, kind, x, y, z=.35): p = s.M @ Vector((x, y, z)); s.marks.append(dict(t='infected', k=kind, p=list(p), yaw=0))
    def mark(s, t, k, x, y, z, yaw=0): p = s.M @ Vector((x, y, z)); s.marks.append(dict(t=t, k=k, p=list(p), yaw=yaw))
    def cyl(s, p, *a, **k): return (s._cylr if s.k != 1 and k.get('axis', 'z') == 'z' and (len(a) < 9 or a[8] == 'z') else s._cyl)(p, *a, **k)
    @rigid
    def _cylr(s, p, *a, **k): return s._cyl(p, *a, **k)
    def _cyl(s, p, r0, r1, h, sl, tint=(1, 1, 1), n=10, tag='d', cap=True, axis='z'):
        if sl == LOG: sl = PLAIN; tint = tuple(q * k for q, k in zip(tint, (.36, .27, .20)))   # 皮をむいた丸太。木目を軸に沿わせる
        with s.at(*p, *( (0, 0, 90) if axis == 'x' else (0, -90, 0) if axis == 'y' else (0, 0, 0))):
            R = [(math.cos(2 * math.pi * k / n), math.sin(2 * math.pi * k / n)) for k in range(n)]
            for k in range(n): a, b = R[k], R[(k + 1) % n]; s.poly([(a[0] * r0, a[1] * r0, 0), (b[0] * r0, b[1] * r0, 0), (b[0] * r1, b[1] * r1, h), (a[0] * r1, a[1] * r1, h)], sl, tint, tag, 2, axis != 'z', (a[0] + b[0], a[1] + b[1], 0)); s.f[-1]['sm'] = [(s.M.to_3x3() @ Vector((*q, 0))).normalized() for q in (a, b, b, a)] if s.f[-1]['P'][0] == s.M @ Vector((a[0] * r0, a[1] * r0, 0)) else [(s.M.to_3x3() @ Vector((*q, 0))).normalized() for q in (a, b, b, a)][::-1]
            if cap: s.poly([(x * r1, y * r1, h) for x, y in R], sl, tint, tag, 9, False, (0, 0, 1))
    # --- 自作の家具
    def grid(s, fn, nu, nv, sl, tint, uvs=1.0, two=False, planar=False):
        """曲がった布や詰め物。fn(u, v) → 位置。法線はなめらか。"""
        P = [[Vector(fn(i / nu, j / nv)) for i in range(nu + 1)] for j in range(nv + 1)]; N = [[None] * (nu + 1) for _ in range(nv + 1)]
        for j in range(nv + 1):
            for i in range(nu + 1): a = P[j][min(i + 1, nu)] - P[j][max(i - 1, 0)]; b = P[min(j + 1, nv)][i] - P[max(j - 1, 0)][i]; n = a.cross(b); N[j][i] = n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))
        R = s.M.to_3x3(); T = TILE[sl] / uvs
        for j in range(nv):
            for i in range(nu):
                q = [(j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i)]; p = [P[a][b] for a, b in q]
                if (p[2] - p[0]).cross(p[3] - p[1]).length < 1e-9: continue
                s.poly(p, sl, tint, 'd', 9, uvs=[(b / nu * (P[0][nu] - P[0][0]).length / T + .13, a / nv * (P[nv][0] - P[0][0]).length / T) for a, b in q] if not planar else [(k.x / T + .31, (k.y + k.z * .6) / T) for k in p]); f = s.f[-1]; f['sm'] = [(R @ N[a][b]).normalized() for a, b in q]
                if two: s.poly(p[::-1], sl, tint, 'd', 9, uvs=f['uv'][::-1]); g = s.f[-1]; g['sm'] = [-(R @ N[a][b]).normalized() for a, b in q[::-1]]; f['two'] = g['two'] = True
    @holds(lambda a, k: (.52, 1.08))
    @rigid
    @deco
    def bed(s, x, y, yaw, z, blanket=DUSK, iron=False):
        """枕・敷布団・折り返したシーツ・垂れてしわの寄った毛布。"""
        e = int(abs(x * 131 + y * 57 + yaw)); r = np.random.default_rng(e); ph = r.uniform(0, 6.3, 6); sq = lambda t, k: math.copysign(abs(t) ** k, t)
        with s.at(x, y, z, yaw):
            c = (.75, .74, .7) if iron else (1, 1, 1); m = PLAIN if iron else RAW
            if iron:
                for sy, h in ((-1.0, .72), (1.0, 1.0)):
                    s.tube([(-.44, sy, 0), (-.44, sy, h - .10), (-.36, sy, h), (.36, sy, h), (.44, sy, h - .10), (.44, sy, 0)], .017, (.70, .70, .66), PLATE, 7); s.tube([(-.44, sy, .46), (.44, sy, .46)], .011, (.70, .70, .66), PLATE, 5); [s.tube([(q, sy, .46), (q, sy, h - .01)], .008, (.70, .70, .66), PLATE, 5) for q in (-.22, 0, .22)]
                [s.tube([(q, -1.0, .30), (q, 1.0, .30)], .016, (.70, .70, .66), PLATE, 6) for q in (-.42, .42)]
            else:
                for sx in (-.45, .45):
                    for sy in (-1, 1): s.box((sx - .03, sy - .03, 0), (sx + .03, sy + .03, .95 if sy > 0 else .62), m, c)
                s.box((-.45, -.99, .20), (-.41, .99, .32), m, c); s.box((.41, -.99, .20), (.45, .99, .32), m, c); s.box((-.43, -1.01, .40), (.43, -.985, .56), m, c)
                for zz in (.5, .72): s.box((-.43, .985, zz), (.43, 1.012, zz + .11), m, c)
            def pad(cx, cy, cz, hx, hy, hz, k, dent=0):   # 角の丸い詰め物
                def f(u, v):
                    a, b = u * 2 * math.pi, (v - .5) * math.pi; cb = sq(math.cos(b), k); px, py, pz = sq(math.cos(a), k) * cb, sq(math.sin(a), k) * cb, sq(math.sin(b), .75); d = dent * math.exp(-(px * px * 3 + py * py * 5)) * (pz > 0); return (cx + px * hx, cy + py * hy, cz + pz * hz - d + .004 * math.sin(px * 9 + ph[0]) * math.cos(py * 7 + ph[1]))
                return f
            s.grid(pad(0, 0, .40, .435, .965, .085, .34), 20, 8, CANVAS, (.66, .63, .55), planar=True); py = .70 + r.uniform(-.03, .03)
            with s.at(r.uniform(-.05, .05), py, .535, r.uniform(-9, 9), 8): s.grid(pad(0, 0, 0, .31, .19, .070, .55, .035), 16, 8, CANVAS, (.76, .75, .70), planar=True)
            top = lambda v: .502 + .010 * math.sin(v * 6 + ph[2])
            def drape(y0, y1, off, hang, amp):   # 上面から両脇へ落ちる布。u = 横、v = 頭から足
                def f(u, v):
                    t = (u - .5) * 2; W = .455 + off; a = abs(t); yy = y0 + (y1 - y0) * v; fold = amp * (math.sin(v * 13 + ph[3] + t * 2.2) * .6 + math.sin(v * 27 + ph[4] - t * 3) * .4)
                    if a < .62: px = t / .62 * (W - .03); pz = top(v) + off + fold * .55 + .010 * math.sin(px * 11 + v * 5 + ph[5]) - .012 * a
                    else: k = (a - .62) / .38; q = min(1, k * 3); px = math.copysign(W - .03 + .03 * math.sin(q * math.pi / 2) + fold * k * 1.3, t); pz = top(v) + off - .012 - (.03 * (1 - math.cos(q * math.pi / 2)) + hang * k * (1 + .22 * math.sin(v * 7 + ph[1] + (t > 0) * 2)))
                    return (px, yy, pz)
                return f
            s.grid(drape(.42, -.955, .012, .19, .015), 14, 16, CANVAS, blanket, 1.0, True); s.grid(drape(.50, .27, .026, .13, .008), 14, 4, CANVAS, (.76, .75, .70), 1.0, True); s.col((-.48, -1.02, 0), (.48, 1.02, .55), 'prop')
    @rigid
    @deco
    def stove(s, x, y, yaw, z, top):
        with s.at(x, y, z, yaw):
            s.box((-.42, -.36, 0), (.42, .36, .035), STONE); s.box((-.29, -.24, .17), (.29, .24, .74), PLAIN, BLACK)
            s.box((-.33, -.28, .74), (.33, .28, .785), PLAIN, (.08, .08, .085)); s.box((-.18, -.265, .32), (.18, -.235, .60), PLAIN, (.10, .10, .105)); s.box((.09, -.30, .44), (.12, -.26, .50), PLAIN, (.4, .36, .3))
            for a in (-.25, .25):
                for b in (-.2, .2): s.box((a - .025, b - .025, .03), (a + .025, b + .025, .18), PLAIN, BLACK)
            s.cyl((0, .1, .78), .065, .065, top - z - .78, PLAIN, BLACK, 8, cap=False); s.col((-.33, -.28, 0), (.33, .28, .79), 'prop')
    def basin(s, x0, x1, y0, y1, z=.90, bx=(-.29, .27), by=(-.23, .16), dp=.19):
        """天板に穴を開け、くぼんだ金属の槽・縁・水切りの溝・排水口・曲がった蛇口をつける。"""
        a, b = bx; c, d = by
        for p, q, e, f in ((x0, a, y0, y1), (b, x1, y0, y1), (a, b, y0, c), (a, b, d, y1)): s.poly([(p, e, z), (q, e, z), (q, f, z), (p, f, z)], FLOOR, (1, 1, 1), 'd', 1.0, True, (0, 0, 1))
        s.poly([(x0, y0, z - .04), (x1, y0, z - .04), (x1, y0, z), (x0, y0, z)], FLOOR, (1, 1, 1), 'd', 1.0, True, (0, -1, 0)); [s.poly([(x, y0, z - .04), (x, y1, z - .04), (x, y1, z), (x, y0, z)], FLOOR, (1, 1, 1), 'd', 1.0, True, (x, 0, 0)) for x in (x0, x1)]; s.poly([(x0, y0, z - .04), (x1, y0, z - .04), (x1, -.28, z - .04), (x0, -.28, z - .04)], FLOOR, (.6, .6, .6), 'd', 9, True, (0, 0, -1))
        ST = (1, 1, 1); N8 = 5; rd = .06   # 角の丸い槽: 上から縁・壁・底
        def ring(gx, gy, r, zz): return [(cx + r * math.cos(t), cy + r * math.sin(t), zz) for cx, cy, t0 in ((b - gx - r, d - gy - r, 0), (a + gx + r, d - gy - r, 1), (a + gx + r, c + gy + r, 2), (b - gx - r, c + gy + r, 3)) for t in [(t0 + k / (N8 - 1)) * math.pi / 2 for k in range(N8)]]
        L = [ring(-.022, -.022, rd + .02, z + .001), ring(-.018, -.018, rd + .018, z + .006), ring(.004, .004, rd, z + .004), ring(.012, .012, rd, z - .02), ring(.022, .022, rd, z - dp + .04), ring(.050, .050, rd, z - dp + .004), ring(.13, .10, .05, z - dp)]; n = len(L[0]); C = Vector(((a + b) / 2, (c + d) / 2, z - dp * .3))
        for i, (P, Q) in enumerate(zip(L, L[1:])):
            for k in range(n):
                m = (k + 1) % n; q = [P[k], P[m], Q[m], Q[k]]; nn = [((C - Vector(p)) * (1 if i > 1 else 0) + Vector((0, 0, (.05, .3, .25, .10, .12, .4)[i]))).normalized() for p in q]; s.raw(q, [(p[0] / 1.2 + p[2] * .3, p[1] / 1.2 + p[2] * .3) for p in q], nn, [ST] * 4, STEEL)
        s.poly([(*p[:2], p[2]) for p in L[-1]], STEEL, ST, 'd', 9, out=(0, 0, 1)); mx, my = (a + b) / 2, (c + d) / 2; s.cyl((mx, my, z - dp), .034, .034, .003, STEEL, (1, 1, 1), 12); s.cyl((mx, my, z - dp + .003), .022, .022, .001, PLAIN, (.02, .02, .02), 10)
        [s.box((b + .05, c + .03 + k * .052, z), (b + .36, c + .045 + k * .052, z + .005), FLOOR, (.75, .7, .65), sub=9, skip='z') for k in range(7) if b + .4 < x1]   # 水切りの溝
        s.cyl((mx, d + .085, z), .030, .026, .045, STEEL, ST, 10); s.tube([(mx, d + .085, z + .04), (mx, d + .085, z + .22), (mx, d + .06, z + .28), (mx, d - .01, z + .305), (mx, d - .08, z + .285), (mx, d - .10, z + .235)], .012, ST, STEEL, 8)
        for sg, cc in ((-1, (.30, .10, .07)), (1, (.16, .24, .32))): s.cyl((mx + sg * .085, d + .085, z), .017, .017, .05, STEEL, ST, 8); s.box((mx + sg * .085 - .030, d + .078, z + .05), (mx + sg * .085 + .030, d + .092, z + .062), PLAIN, cc, sub=9); s.box((mx + sg * .085 - .007, d + .055, z + .05), (mx + sg * .085 + .007, d + .115, z + .062), PLAIN, cc, sub=9)
    @holds(lambda a, k: ((a[4] if len(a) > 4 else k.get('w', 2.0)) / 2 + .02, .40))
    @rigid
    @deco
    def counter(s, x, y, yaw, z, w=2.0, c=SAGE, sink=True, upper=True):
        with s.at(x, y, z, yaw):
            s.box((-w / 2, -.28, .0), (w / 2, .36, .86), PANEL, c, skip='Z' if sink else '')
            if not sink: s.box((-w / 2 - .02, -.33, .86), (w / 2 + .02, .36, .90), FLOOR)
            else: s.basin(-w / 2 - .02, w / 2 + .02, -.33, .36)
            n = max(2, round(w / .5))
            for k in range(n): a = -w / 2 + w * k / n; s.box((a + .02, -.298, .12), (a + w / n - .02, -.28, .83), PLAIN, c); s.box((a + w / n - .08, -.318, .55), (a + w / n - .06, -.298, .67), PLAIN, (.3, .28, .25))
            if 0: s.box((-.27, -.22, .895), (.27, .18, .915), PLAIN, (.55, .56, .56)); s.box((-.23, -.18, .90), (.23, .14, .918), PLAIN, (.10, .10, .10)); s.box((-.015, .20, .9), (.015, .23, 1.14), PLAIN, (.5, .5, .5)); s.box((-.015, .06, 1.12), (.015, .23, 1.15), PLAIN, (.5, .5, .5))
            if upper:
                for zz in (1.45, 1.78): s.box((-w / 2, .10, zz), (w / 2, .36, zz + .03), RAW)
                r = np.random.default_rng(int(abs(x * 91 + y * 37)))
                for zz in (1.48, 1.81):
                    for k in range(int(w / .2)):
                        if r.uniform() < .5: a = -w / 2 + .1 + k * .2; h = r.uniform(.08, .2); s.cyl((a, .2, zz), .04, .038, h, PLAIN, [(.45, .42, .36), (.25, .16, .10), (.50, .50, .48), (.22, .28, .24)][int(r.integers(4))], 7)
            s.col((-w / 2, -.33, 0), (w / 2, .30, .9), 'prop')
    @deco
    def rug(s, x, y, z, w, d, c): s.box((x - w / 2, y - d / 2, z), (x + w / 2, y + d / 2, z + .012), CANVAS, c, skip='z'); s.box((x - w / 2 + .12, y - d / 2 + .12, z + .012), (x + w / 2 - .12, y + d / 2 - .12, z + .016), CANVAS, tuple(q * .6 for q in c), skip='z')

    # --- 書き出し
    def tess(s, f, lod):
        P, UV, N = f['P'], [(*u, g) for u, g in zip(f['uv'], f['g'])], f.get('sm') or [f['n']] * len(f['P'])
        if lod or f['tag'] == 'f' or len(P) != 4 or f['sub'] > 8: return [(p, n, u) for p, n, u in zip(P, N, UV)], [(0, k + 1, k + 2) for k in range(len(P) - 2)]
        e0 = max((P[1] - P[0]).length, (P[2] - P[3]).length); e1 = max((P[3] - P[0]).length, (P[2] - P[1]).length); a = max(1, math.ceil(e0 / f['sub'])); b = max(1, math.ceil(e1 / f['sub'])); V = []
        def cuts(L, n): c = [i / n for i in range(n + 1)]; q = .22 / L; return sorted({round(x, 5) for x in [0, q, 1 - q, 1] + [x for x in c if q * 1.6 < x < 1 - q * 1.6]}) if f['edge'] and L > .7 else c
        cu, cw = cuts(e0, a), cuts(e1, b); a, b = len(cu) - 1, len(cw) - 1
        for j in range(b + 1):
            for i in range(a + 1):
                u, v = cu[i], cw[j]; w = ((1 - u) * (1 - v), u * (1 - v), u * v, (1 - u) * v); V.append((sum((P[k] * w[k] for k in range(4)), Vector()), sum((N[k] * w[k] for k in range(4)), Vector()).normalized(), tuple(sum(UV[k][q] * w[k] for k in range(4)) for q in (0, 1, 2))))
        T = []
        for j in range(b):
            for i in range(a): k = j * (a + 1) + i; T += [(k, k + 1, k + a + 2), (k, k + a + 2, k + a + 1)]
        return V, T
    def build(s, rays=72, bounce=.80):
        """空の見え方と2回の照り返しを頂点に焼く。"""
        rng = np.random.default_rng(1); u = rng.uniform(size=(rays, 2)); ph = 2 * np.pi * u[:, 0]; rr = np.sqrt(u[:, 1]); D = [Vector((float(r * math.cos(p)), float(r * math.sin(p)), float(math.sqrt(max(0, 1 - r * r))))) for r, p in zip(rr, ph)]; out = {}
        for lod in (0, 1):
            V, T, C, S2, CEN, two, spans = [], [], [], [], [], set(), []
            for f in s.f:
                if f['tag'] == ('f' if lod == 0 else 'd'): continue
                v, t = s.tess(f, lod); k = len(V); spans.append((f, len(T), len(T) + len(t))); V += v; CEN += [sum(f['P'], Vector()) / len(f['P'])] * len(v); T += [(a + k, b + k, c + k) for a, b, c in t]; C += f['cv'] if f.get('cv') and len(f['cv']) == len(v) else [f['c']] * len(v); S2 += [f['sl']] * len(v); two |= set(range(k, k + len(v))) if f.get('two', True) else set()
            PV = []; PT = []
            for n, M in s.props:   # 家具
                if lod: continue
                q = read_mesh(OUT / f'Meshes/p_{n}_LOD0.bytes')[0]; R = M.to_3x3(); k = sum(len(x['pos']) for x in PV); m4 = np.array(M); pos = q['pos'] @ m4[:3, :3].T + m4[:3, 3]; nr = q['nrm'] @ np.array(R).T; nr /= np.linalg.norm(nr, axis=1, keepdims=True); PV.append(dict(pos=pos, nrm=nr, uv=q['uv'], uv2=q['uv2'])); PT.append(q['idx'] + k)
            if not V: continue
            bvh = BVHTree.FromPolygons([v[0] for v in V], T); allp = [(v[0] + (q - v[0]) * min(.5, .13 / max((q - v[0]).length, .01)), v[1]) for v, q in zip(V, CEN)] + [(Vector(p), Vector(n)) for q in PV for p, n in zip(q['pos'], q['nrm'])]; W = np.zeros((len(allp), rays), np.float32); H = np.full((len(allp), rays), -1, np.int32)
            for i, (p, n) in enumerate(allp):
                a = n.orthogonal().normalized(); b = n.cross(a); o = p + n * .012
                for r, d in enumerate(D):
                    w = a * d.x + b * d.y + n * d.z; h = bvh.ray_cast(o, w, 40)
                    if h[2] is None: W[i, r] = 1.0 if w.z > 0 else .22 * min(1, .35 + .65 * min(1, abs(o.z + .5) / 1.0) ) 
                    else: H[i, r] = h[2]
            TT = np.array(T); base = W.mean(1); val = base.copy()
            for _ in range(3): tri = val[:len(V)][TT].mean(1); val = base + (np.where(H >= 0, tri[H], 0) * bounce).mean(1)
            val = np.sqrt(np.clip(val, 0, 1)); nV = len(V); col = np.array([(*c, 1) for c in C], np.float32); col[:, 3] = val[:nV]; parts = [dict(name='arch', pos=[tuple(v[0]) for v in V], nrm=[tuple(v[1]) for v in V], uv=[v[2][:2] for v in V], uv2=[(x, v[2][2]) for x, v in zip(S2, V)], col=col, idx=TT[:, ::-1])]
            dt = np.zeros(len(TT), bool)
            for f, t0, t1 in spans: dt[t0:t1] = bool(f.get('deco'))
            if dt.any():
                q = parts[0]; cut = lambda m, nm: (lambda u: dict(name=nm, pos=np.array(q['pos'])[u], nrm=np.array(q['nrm'])[u], uv=np.array(q['uv'])[u], uv2=np.array(q['uv2'])[u], col=q['col'][u], idx=np.searchsorted(u, q['idx'][m])))(np.unique(q['idx'][m])); parts = [cut(~dt, 'arch'), cut(dt, 'clutter')]
            if PV: P0 = np.concatenate([q['pos'] for q in PV]); pc = np.ones((len(P0), 4), np.float32); pc[:, 3] = val[nV:]; parts.append(dict(name='props', pos=P0, nrm=np.concatenate([q['nrm'] for q in PV]), uv=np.concatenate([q['uv'] for q in PV]), uv2=np.concatenate([q['uv2'] for q in PV]), col=pc, idx=np.concatenate(PT)))
            if lod == 0: s.check(V, TT, PV, two)
            if s.glass and lod == 0: g = [p for q in s.glass for p in q]; n = [((q[1] - q[0]).cross(q[2] - q[0])).normalized() for q in s.glass for _ in q]; parts.append(dict(name='glass', pos=[tuple(p) for p in g], nrm=[tuple(x) for x in n], uv=[(0, 0), (1, 0), (1, 1), (0, 1)] * len(s.glass), idx=[(k * 4 + a, k * 4 + b, k * 4 + c) for k in range(len(s.glass)) for a, b, c in ((0, 2, 1), (0, 3, 2))]))
            write_mesh(OUT / f'Meshes/b_{s.name}_LOD{lod}.bytes', parts); out[f'lod{lod}'] = {p['name']: len(p['idx']) for p in parts}
        doors = []
        for d in s.doors: m = d.pop('m'); q = m.to_3x3().normalized().to_quaternion(); doors.append(dict(p=list(m.translation), q=[q.x, q.y, q.z, q.w], **d))
        A = np.array([p for f in s.f for p in f['P']]); meta = dict(name=s.name, lo=A.min(0).tolist(), hi=A.max(0).tolist(), boxes=s.boxes, doors=doors, marks=s.marks, tris=out, k=s.K, anchors=[v for a in s.anchors for v in a]); json.dump(meta, open(OUT / f'Meshes/b_{s.name}.json', 'w')); print(s.name, out, 'doors', len(doors), 'boxes', len(s.boxes), 'marks', len(s.marks), flush=True)
    def check(s, V, T, PV, two=()):
        """穴・裏返り・浮いた部品を数える。室内の目印の目の高さから四方へ光線を飛ばす。"""
        P = [v[0] for v in V]; bad = 0; where0 = None; C0 = {i: tuple(round(x, 2) for x in v[1]) for i, v in enumerate(V)}
        for a, b, c in T: q = (P[b] - P[a]).cross(P[c] - P[a]).dot(V[a][1] + V[b][1] + V[c][1]) < -1e-9; bad += q; where0 = (tuple(round(x, 2) for x in P[a]), C0[a]) if q else where0
        n0 = len(P); VV = P + [p for q in s.plugs for p in q]; TT = [tuple(t) for t in T] + [(n0 + 4 * k + a, n0 + 4 * k + b, n0 + 4 * k + c) for k in range(len(s.plugs)) for a, b, c in ((0, 1, 2), (0, 2, 3))]; bv = BVHTree.FromPolygons(VV, TT); r = np.random.default_rng(3); D = r.normal(size=(3000, 3)); D /= np.linalg.norm(D, axis=1, keepdims=True); hole = back = 0; pts = [Vector(m['p']) + Vector((0, 0, 1.5)) for m in s.marks if m['t'] == 'infected'] if s.name in CLOSED else []; where = []
        for o in pts:
            for d in D:
                d = Vector(d); h = bv.ray_cast(o, d, 60)
                if h[2] is None: hole += 1; where.append([round(float(x), 2) for x in o + d * 3])
                elif h[2] < len(T) and int(T[h[2]][0]) not in two and (P[T[h[2]][1]] - P[T[h[2]][0]]).cross(P[T[h[2]][2]] - P[T[h[2]][0]]).dot(d) > 0: back += 1; where.append([round(float(x), 2) for x in h[0]])
        F = [f for f in s.f if f['tag'] != 'f']; lo = np.array([np.min([tuple(p) for p in f['P']], 0) for f in F]) - .012; hi = np.array([np.max([tuple(p) for p in f['P']], 0) for f in F]) + .012
        if PV: lo = np.concatenate([lo, [q['pos'].min(0) - .012 for q in PV]]); hi = np.concatenate([hi, [q['pos'].max(0) + .012 for q in PV]])
        n = len(lo); lab = np.full(n, -1); sizes = []
        for i in range(n):
            if lab[i] >= 0: continue
            lab[i] = len(sizes); st = [i]; c = 0
            while st:
                j = st.pop(); c += 1; t = np.where((lab < 0) & np.all(lo <= hi[j], 1) & np.all(hi >= lo[j], 1))[0]; lab[t] = lab[j]; st += list(t)
            sizes.append(c)
        m = int(np.argmax(sizes)); fl = [k for k in range(len(sizes)) if k != m]; low = [k for k in fl if hi[lab == k].max(0)[2] < 0 or lo[lab == k].min(0)[2] <= .02]; fl = [k for k in fl if k not in low]
        s.report = dict(name=s.name, flipped=int(bad), holes=hole, backfaces=back, floating=len(fl), at=[np.round(lo[lab == k].min(0), 2).tolist() for k in fl][:6], where=where[:4], flip_at=where0); print('  検査', s.report, flush=True)
CLOSED = ('cottage_a', 'cottage_a2', 'cottage_a3', 'cottage_b', 'cottage_b2', 'clinic', 'cabin')
class _At:
    def __init__(s, b, m): s.b = b; s.m = m
    def __enter__(s): s.o = s.b.M; s.b.M = s.o @ s.m; return s.b
    def __exit__(s, *a): s.b.M = s.o
