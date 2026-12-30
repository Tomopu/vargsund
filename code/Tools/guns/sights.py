from kit import *
# 原点は台座の下面の中央。前 +X、上 +Z。筒は空洞で、レンズは別の物
def _shell(g, outer, inner, mat='alloy', z=0, n=56, bev=.5, group='body'):
    """外と内の線から作る、前後に抜けた筒"""
    bm = bmesh.new(); P = list(outer) + list(inner)[::-1]; R = [[bm.verts.new((x, r * math.cos(2 * math.pi * k / n), z + r * math.sin(2 * math.pi * k / n))) for k in range(n)] for x, r in P]
    for a, b in zip(R, R[1:] + R[:1]):
        for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    return g.add(bm, mat, bev, 2, group)
def _knurl(g, x0, x1, r, z, n=36, mat='alloy', axis='x', at=(0, 0, 0)):
    P = [(x0, r - .5), (x0 + .8, r), (x1 - .8, r), (x1, r - .5)]; o = _shell(g, P, [(x0, r - 2), (x1, r - 2)], mat, z, n * 4, 0) if axis == 'x' else g.lathe(P, mat, 0, n=n * 4, bev=0, axis=axis, at=at)   # 前後に抜けた輪。ふたを付けると筒がふさがる
    for v in o.data.vertices:
        c = Vector((v.co.x, 0, z)) if axis == 'x' else Vector((at[0], at[1], v.co.z)) if axis == 'z' else Vector((at[0], v.co.y, at[2])); d = v.co - c
        if d.length > r - .3: a = math.atan2(d.z, d.y) if axis == 'x' else math.atan2(d.y, d.x) if axis == 'z' else math.atan2(d.z, d.x); v.co = c + d.normalized() * (r - (.7 if math.sin(a * n) < 0 else 0))
    return o
def _ribbed(g, x0, x1, r, axis, at, n=30, depth=1.0, mat='alloy', sign=1):
    """指で回すつまみ。縦の溝が並ぶ筒と、面取りした天面"""
    bm = bmesh.new(); N = n * 6; P = [(x0, r - .8, 0), (x0 + 1.0, r, 0), (x0 + 2.6, r, 0), (x0 + 3.4, r, 1), (x1 - 3.6, r, 1), (x1 - 2.8, r, 0), (x1 - 1.4, r, 0), (x1, r - 1.6, 0)]; R = []
    for x, q, cut in P:
        R.append([bm.verts.new((x * sign, (q - depth * cut * (1 if k % 6 in (0, 1, 2) else 0)) * math.cos(2 * math.pi * k / N), (q - depth * cut * (1 if k % 6 in (0, 1, 2) else 0)) * math.sin(2 * math.pi * k / N))) for k in range(N)])
    for a, b in zip(R, R[1:]):
        for k in range(N): bm.faces.new((a[k], a[(k + 1) % N], b[(k + 1) % N], b[k]))
    bm.faces.new(R[0][::-1]); bm.faces.new(R[-1]); m = Matrix.Rotation(rad(90), 4, 'Z') if axis == 'y' else Matrix.Rotation(rad(-90), 4, 'Y'); bmesh.ops.transform(bm, matrix=Matrix.Translation(at) @ m, verts=bm.verts); return g.add(bm, mat, .12, 1, smooth=28)
def _mount(g, x, zc, r, w=20):
    """レールを左右から挟む台座と、上下に割れた輪。下の爪はレールの張り出しの下へ回り込む"""
    h = w / 2; lo = -5.6
    g.front([(-7.6, 0), (-10.8, -2.6), (-8.2, lo), (-11.6, lo - .2, .8), (-15.4, -3.2, 1.2), (-15.4, 6.6, 1.6), (-10.5, 11.5, 3), (-9.5, zc - r - 3), (9.5, zc - r - 3), (10.5, 11.5, 3), (15.4, 6.6, 1.6), (15.4, -3.2, 1.2), (11.6, lo - .2, .8), (8.2, lo), (10.8, -2.6), (7.6, 0)], x - h, x + h, 'alloy', .7)
    _shell(g, [(x - h, r + 4.2), (x + h, r + 4.2)], [(x - h, r - .3), (x + h, r - .3)], z=zc, bev=.8)
    for sd in (-1, 1):
        o = g.box((x - h + .5, sd * (r + 4.4) - 4.2, zc - 6.4), (x + h - .5, sd * (r + 4.4) + 4.2, zc + 6.4), 'alloy', 1.1); g.cut(o, g.cbox((x - h - 1, sd * (r + 4.4) - 9, zc - .35), (x + h + 1, sd * (r + 4.4) + 9, zc + .35)), g.ccyl(x - h - 2, x + h + 2, r - .2, zc))
        for q in (-h * .5, h * .5): c = g.lathe([(0, 2.7), (2.4, 2.7)], 'steel', axis='z', at=(x + q, sd * (r + 5.0), zc + 6.0), n=24, bev=.3); g.cut(c, g._tool(g.lathe([(0, 1.45), (3, 1.45)], 'steel', axis='z', at=(x + q, sd * (r + 5.0), zc + 7.3), n=6, bev=0)))
    g.lathe([(0, 7.2), (1.2, 7.2)], 'steel', axis='y', at=(x, 15.4, 1.6), n=28, bev=.3); g.lathe([(0, 6.2), (6.6, 6.2)], 'steel', axis='y', at=(x, 16.4, 1.6), n=6, bev=.7); g.lathe([(0, 3.0), (3.2, 3.0)], 'steel', axis='y', at=(x, 22.6, 1.6), n=20, bev=.4); g.lathe([(-1.8, 4.6), (0, 4.6)], 'steel', axis='y', at=(x, -15.2, 1.6), n=24, bev=.4)
def _scope(name, L, tube, obj, eye, zc, knob):
    """後ろの端 a から、接眼部・倍率の輪・台座・調整部・台座・対物部。覗いた時、輪の上と左右につまみ、下に台座とレールが見える並び"""
    g = Gun(name); t = tube / 2; a = -108; b = a + L; g.spec = dict(全長=L); T = a + 106; q = obj - t
    _shell(g, [(a, eye - 1.6), (a + 2.4, eye), (a + 18, eye), (a + 19, eye - 1), (a + 36, eye - 1.6), (a + 50, eye - 3), (a + 58, t + .6), (a + 62, t), (b - 74 - q * 1.6, t), (b - 74, obj - 1.4), (b - 5, obj), (b, obj - .6)], [(a, eye - 3.2), (a + 6, eye - 3.6), (a + 44, eye - 5.4), (a + 58, t - 2), (b - 74 - q * 1.6, t - 2), (b - 74, obj - 3.4), (b, obj - 2.4)], z=zc, n=80)
    _knurl(g, a + 3, a + 16, eye + .8, zc, 44, 'rubber'); _knurl(g, a + 38, a + 50, eye - .2, zc, 30, 'rubber'); g.ext([(a + 40, zc + eye - 1), (a + 48, zc + eye - 1), (a + 47, zc + eye + 3.4, 1.2), (a + 41.4, zc + eye + 3.4, 1.2)], 5, 'alloy', .7)
    # 調整部。筒より一回り太い胴に、上・左・右のつまみ
    o = g.loftx([(T - 21, zc + t + .4, zc - t - .4, t + .4, 2), (T - 16, zc + t + 4, zc - t - 3, t + 4, 3.2), (T + 16, zc + t + 4, zc - t - 3, t + 4, 3.2), (T + 21, zc + t + .4, zc - t - .4, t + .4, 2)], 'alloy', 48, .6); g.cut(o, g.ccyl(T - 30, T + 30, t - 1.4, zc))
    k0 = t + 3.4
    for axis, at, sg in (('z', (T, 0, zc + k0), 1), ('y', (T, k0, zc), 1), ('y', (T, -k0, zc), -1)):
        base = [(0, knob - 1.4), (3.2, knob - 1.4), (3.2, knob + .6), (6.6, knob + .6)]; g.lathe([(p * sg, r) for p, r in (base if sg > 0 else base)], 'alloy', axis=axis, at=at, n=56, bev=.35); _ribbed(g, 7.2, 27.5, knob, axis, at, sign=sg); g.lathe([(27.2 * sg, knob - 4.6), (28.4 * sg, knob - 4.6)], 'dark', axis=axis, at=at, n=40, bev=.3)
        for i in range(0, 40): an = 2 * math.pi * i / 40; big = i % 5 == 0; r = knob + .62; c, d = math.cos(an) * r, math.sin(an) * r; z0 = (4.0 if not big else 3.5) * sg; g.box((at[0] + c - .22, at[1] + d - .22, at[2] + z0), (at[0] + c + .22, at[1] + d + .22, at[2] + 6.2), 'white', 0) if axis == 'z' else g.box((at[0] + c - .22, at[1] + min(z0, 6.2 * sg), at[2] + d - .22), (at[0] + c + .22, at[1] + max(z0, 6.2 * sg), at[2] + d + .22), 'white', 0)
    m1, m2 = a + 73, a + 143; [_mount(g, x, zc, t) for x in (m1, m2)]
    for n, x, r in (('lens_rear', a + 5, eye - 3.7), ('lens_front', b - 6, obj - 2.9)): g.group = n; g.lathe([(x, r), (x + .8, r)], 'glass', z=zc, n=64, bev=0)
    g.mark('mount', 0, 0, 0); g.mark('eye', a + 5 - 190, 0, zc); g.barrel = 0; return g
def scope_4x(): return _scope('scope_4x', 252, 30, 21.5, 21.5, 35, 14.5)
def scope_8x(): return _scope('scope_8x', 322, 34, 28, 22.5, 38, 15.5)
def rail_base():
    """レールの無い機関部へ、ねじで留めるレール。上の面が z = 0"""
    g = Gun('rail_base'); g.rail(-86, 76, 0, 'alloy', base=-9.4); g.front([(-9, -6), (9, -6), (10.5, -13, 1), (8, -13)] + arc(0, -26.4, 15.2, 58, 122, 8) + [(-8, -13), (-10.5, -13, 1)], -86, 76, 'alloy', .4); [g.lathe([(0, 2.6), (1.2, 2.6)], 'steel', axis='z', at=(x, 0, -3.1), n=20, bev=.2) for x in (-73.3, 66.8)]; g.mark('mount', 0, 0, 0); g.barrel = 0; return g
def dot_sight():
    """筒形の小型ドット。台座でレールを挟み、上と右に調整つまみ、左に電池と明るさのつまみ"""
    g = Gun('dot_sight'); g.spec = dict(全長=74); zc = 31; t = 16.5
    _shell(g, [(-37, t - 1), (-35.4, t), (-26, t), (-24, t - 1.4), (24, t - 1.4), (26, t), (35.4, t), (37, t - 1)], [(-37, t - 2.2), (-24, t - 2.9), (24, t - 2.9), (37, t - 2.2)], z=zc, n=72, bev=.4); _knurl(g, -35, -27, t + .5, zc, 40, 'rubber'); _knurl(g, 27, 35, t + .5, zc, 40, 'rubber')
    lo = -5.6; g.front([(-7.6, 0), (-10.8, -2.6), (-8.2, lo), (-11.6, lo - .2, .8), (-15.4, -3.2, 1.2), (-15.4, 6.0, 1.6), (-9.6, 10.6, 3), (-8.4, zc - t - .6), (8.4, zc - t - .6), (9.6, 10.6, 3), (15.4, 6.0, 1.6), (15.4, -3.2, 1.2), (11.6, lo - .2, .8), (8.2, lo), (10.8, -2.6), (7.6, 0)], -20, 20, 'alloy', .8)
    for x in (-11, 11): g.lathe([(0, 6.2), (6.0, 6.2)], 'steel', axis='y', at=(x, 15.2, 1.6), n=6, bev=.7); g.lathe([(0, 3.0), (2.8, 3.0)], 'steel', axis='y', at=(x, 20.8, 1.6), n=20, bev=.4); g.lathe([(-1.8, 4.6), (0, 4.6)], 'steel', axis='y', at=(x, -15.2, 1.6), n=24, bev=.4)
    g.lathe([(0, 9.6), (3, 9.6)], 'alloy', axis='z', at=(-2, 0, zc + t - 2), n=44, bev=.4); _ribbed(g, 3, 13, 8.6, 'z', (-2, 0, zc + t - 2), 22, .8); g.lathe([(0, 9.6), (-3, 9.6)], 'alloy', axis='y', at=(-2, -(t - 2), zc), n=44, bev=.4); _ribbed(g, 3, 12, 8.6, 'y', (-2, -(t - 2), zc), 22, .8, sign=-1); g.lathe([(0, 11.4), (4, 11.4)], 'alloy', axis='y', at=(-2, t - 2, zc), n=44, bev=.4); _ribbed(g, 4, 17, 10.8, 'y', (-2, t - 2, zc), 26, .8)
    for n, x in (('lens_rear', -32), ('lens_front', 31)): g.group = n; g.lathe([(x, t - 2.5), (x + .8, t - 2.5)], 'glass', z=zc, n=56, bev=0)
    g.mark('mount', 0, 0, 0); g.mark('eye', -32 - 190, 0, zc); g.barrel = 0; return g
