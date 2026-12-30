"""銃の部品づくりの共通関数。単位 mm、前が +X、上が +Z、左が +Y。銃身の中心線を z = 0 にする。"""
import bpy, bmesh, math
from mathutils import Vector, Matrix
rad = math.radians
def spl(P, k=6, closed=False):
    """点を通るなめらかな線"""
    P = [tuple(map(float, p)) for p in P]; n = len(P); out = []; seg = n if closed else n - 1
    for i in range(seg):
        a, b, c, d = (P[(i + j) % n] if closed else P[min(n - 1, max(0, i + j))] for j in (-1, 0, 1, 2))
        for q in range(k): t = q / k; out.append(tuple(.5 * (2 * b[m] + (c[m] - a[m]) * t + (2 * a[m] - 5 * b[m] + 4 * c[m] - d[m]) * t * t + (3 * b[m] - a[m] - 3 * c[m] + d[m]) * t ** 3) for m in range(len(b))))
    return out if closed else out + [P[-1]]
def itp(T, x):
    """(位置, 値) の表を、行き過ぎの無い曲線で読む"""
    T = sorted(T); X = [t[0] for t in T]; Y = [t[1] for t in T]; n = len(X)
    if x <= X[0]: return Y[0]
    if x >= X[-1]: return Y[-1]
    h = [X[i + 1] - X[i] for i in range(n - 1)]; d = [(Y[i + 1] - Y[i]) / h[i] for i in range(n - 1)]; m = [d[0]] + [0 if d[i - 1] * d[i] <= 0 else 2 * d[i - 1] * d[i] / (d[i - 1] + d[i]) for i in range(1, n - 1)] + [d[-1]]
    i = max(j for j in range(n - 1) if X[j] <= x); t = (x - X[i]) / h[i]; return Y[i] * (1 + 2 * t) * (1 - t) ** 2 + m[i] * h[i] * t * (1 - t) ** 2 + Y[i + 1] * t * t * (3 - 2 * t) + m[i + 1] * h[i] * t * t * (t - 1)
def arc(x, z, r, a0, a1, k=10): return [(x + r * math.cos(rad(a0 + (a1 - a0) * i / k)), z + r * math.sin(rad(a0 + (a1 - a0) * i / k))) for i in range(k + 1)]
class Gun:
    Q = 1
    @classmethod
    def num(c, n, lo=8): return n if c.Q >= .9 or n <= lo else max(lo, int(n * c.Q / 2) * 2)
    def __init__(s, name): s.name = name; s.parts = {}; s.marks = {}; s.spec = {}; s.group = 'body'; s.col = bpy.data.collections.new(name); bpy.context.scene.collection.children.link(s.col)
    # ---- 外形（横から見た線）。点は (x, z) か (x, z, 角の丸み)
    @staticmethod
    def line(pts, seg=5):
        out = []; n = len(pts); seg = seg if Gun.Q >= 1 else max(2, round(seg * Gun.Q))
        for i, p in enumerate(pts):
            r = p[2] if len(p) > 2 else 0; b = Vector(p[:2])
            if r <= 0: out.append(b); continue
            a, c = Vector(pts[i - 1][:2]), Vector(pts[(i + 1) % n][:2]); u, v = (a - b).normalized(), (c - b).normalized(); ang = u.angle(v)
            if ang > math.pi - .02: out.append(b); continue
            d = min(r / math.tan(ang / 2), (a - b).length * .49, (c - b).length * .49); r = d * math.tan(ang / 2); m = (u + v).normalized(); o = b + m * (r / math.sin(ang / 2)); s, e = b + u * d - o, b + v * d - o; k = max(2, round(seg * (math.pi - ang) / (math.pi / 2)) + 1); t = s.angle_signed(e)
            for q in range(k + 1): w = -t * q / k; out.append(o + Vector((s.x * math.cos(w) - s.y * math.sin(w), s.x * math.sin(w) + s.y * math.cos(w))))
        res = [out[0]]
        for p in out[1:]:
            if (p - res[-1]).length > .02: res.append(p)
        return res if (res[0] - res[-1]).length > .02 else res[:-1]
    def add(s, bm, mat, bev=.5, seg=2, group=None, smooth=35):
        me = bpy.data.meshes.new(s.name); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(f'{s.name}_{group or s.group}_{len(s.parts)}', me); s.col.objects.link(o); me.materials.append(bpy.data.materials[mat]); o['bev'] = bev; o['seg'] = seg; o['group'] = group or s.group; o['smooth'] = smooth; s.parts[o.name] = o; return o
    def ext(s, pts, w, mat='steel', bev=.5, y=0, seg=2, taper=None, group=None, fil=5):
        """横顔を幅 w で押し出す。taper = 上へ行くほど細くする量 (z0, z1, 比)"""
        bm = bmesh.new(); L = s.line(pts, fil); a = [bm.verts.new((p.x, y - w / 2, p.y)) for p in L]; b = [bm.verts.new((p.x, y + w / 2, p.y)) for p in L]; bm.faces.new(a); bm.faces.new(b[::-1]); n = len(L)
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
        if taper:
            z0, z1, k = taper
            for v in bm.verts: t = min(1, max(0, (v.co.z - z0) / (z1 - z0))); v.co.y = y + (v.co.y - y) * (1 + (k - 1) * t)
        return s.add(bm, mat, bev, seg, group)
    def top(s, pts, z0, z1, mat='steel', bev=.5, seg=2, group=None):
        """上から見た線 (x, y) を z0〜z1 に立てる"""
        bm = bmesh.new(); L = s.line(pts); a = [bm.verts.new((p.x, p.y, z0)) for p in L]; b = [bm.verts.new((p.x, p.y, z1)) for p in L]; bm.faces.new(a); bm.faces.new(b[::-1]); n = len(L)
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
        return s.add(bm, mat, bev, seg, group)
    def front(s, pts, x0, x1, mat='steel', bev=.5, seg=2, group=None, fil=5):
        """前から見た線 (y, z) を x0〜x1 に伸ばす"""
        bm = bmesh.new(); L = s.line(pts, fil); a = [bm.verts.new((x0, p.x, p.y)) for p in L]; b = [bm.verts.new((x1, p.x, p.y)) for p in L]; bm.faces.new(a); bm.faces.new(b[::-1]); n = len(L)
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
        return s.add(bm, mat, bev, seg, group)
    def box(s, a, b, mat='steel', bev=.5, group=None, seg=2): return s.ext([(a[0], a[2]), (b[0], a[2]), (b[0], b[2]), (a[0], b[2])], b[1] - a[1], mat, bev, (a[1] + b[1]) / 2, seg, group=group)
    def lathe(s, pr, mat='steel', z=0, y=0, n=40, bev=.4, bore=0, group=None, axis='x', at=(0, 0, 0)):
        """回転体。pr = [(位置, 半径)...]。bore = 穴の半径（前の端から見える深さまで抜く）"""
        n = s.num(n, 10); bm = bmesh.new(); R = []
        P = list(pr) + ([(pr[-1][0], bore), (pr[-1][0] - min(60, (pr[-1][0] - pr[0][0]) * .8), bore)] if bore else [])
        for x, r in P: R.append([bm.verts.new((x, r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n))) for k in range(n)])
        for a, b in zip(R, R[1:]):
            for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
        bm.faces.new(R[0][::-1]); bm.faces.new(R[-1])
        m = Matrix.Identity(4) if axis == 'x' else Matrix.Rotation(rad(90), 4, 'Z') if axis == 'y' else Matrix.Rotation(rad(-90), 4, 'Y'); bmesh.ops.transform(bm, matrix=Matrix.Translation((at[0], at[1] + y, at[2] + z)) @ m, verts=bm.verts); return s.add(bm, mat, bev, 2, group)
    def cyl(s, x0, x1, r, mat='steel', z=0, y=0, n=32, bev=.4, bore=0, group=None): return s.lathe([(x0, r), (x1, r)], mat, z, y, n, bev, bore, group)
    def pin(s, x, z, r, w, mat='steel', y=0, group=None, n=20, bev=.35, slot=False):
        """左右に通るピンやねじ。w = 端から端"""
        o = s.lathe([(-w / 2, r), (w / 2, r)], mat, 0, 0, n, bev, 0, group, 'y', (x, y, z))
        if slot:
            for q in (-1, 1): s.cut(o, s.cbox((x - r * .95, y + q * w / 2 - .7, z - .45), (x + r * .95, y + q * w / 2 + .7, z + .45)))
        return o
    def loftx(s, st, mat='wood', n=28, bev=0, group=None, y=0, smooth=50):
        """前後に伸びる形。st = [(x, 上の z, 下の z, 半幅, 角ばり 2=楕円 4=四角)]。角ばりは (上, 下) でもよい"""
        n = s.num(n, 14); bm = bmesh.new(); R = []
        for q in st:
            x, zt, zb, hw = q[:4]; e = q[4] if len(q) > 4 else 2.4; et, eb = e if isinstance(e, tuple) else (e, e); zc = (zt + zb) / 2; yy = y + (q[5] if len(q) > 5 else 0); ring = []
            for k in range(n): t = 2 * math.pi * (k + .5) / n; c, d = math.cos(t), math.sin(t); ee = et if d > 0 else eb; ring.append(bm.verts.new((x, yy + hw * math.copysign(abs(c) ** (2 / ee), c), zc + (zt - zb) / 2 * math.copysign(abs(d) ** (2 / ee), d))))
            R.append(ring)
        for a, b in zip(R, R[1:]):
            for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
        bm.faces.new(R[0][::-1]); bm.faces.new(R[-1]); return s.add(bm, mat, bev, 2, group, smooth)
    def stock(s, top, bot, wid, mat='wood', n=40, e=(2.3, 2.6), group=None, ring=32, xs=None, bev=0, yo=0):
        """上の線・下の線・半幅の表から、一続きの銃床を作る"""
        n = s.num(n, 10) if n > 10 else n; x0, x1 = max(top[0][0], bot[0][0]), min(top[-1][0], bot[-1][0]); return s.loftx([(x, itp(top, x), itp(bot, x), itp(wid, x), e) for x in (xs or [x0 + (x1 - x0) * i / n for i in range(n + 1)])], mat, ring, bev, group, yo)
    def grip(s, front, back, wid, mat='polymer', n=26, e=2.7, tilt=0, group=None, ring=32):
        """前の線・後ろの線 (z, x) と半幅 (z, y) から握りを作る。tilt = 下の端の傾き"""
        n = s.num(n, 12); z0, z1 = min(front)[0], max(front)[0]; ee = e if callable(e) else (lambda z: e); return s.loftz([(z0 + (z1 - z0) * i / n, itp(front, z0 + (z1 - z0) * i / n), itp(back, z0 + (z1 - z0) * i / n), itp(wid, z0 + (z1 - z0) * i / n), ee(z0 + (z1 - z0) * i / n), tilt * (1 - i / n) ** 2) for i in range(n + 1)], mat, ring, 0, group)
    def strip(s, pts, th, w, mat='steel', bev=.6, y=0, group=None, k=6, seg=2):
        """曲線に沿った帯（用心金・引き金）。pts = [(x, z)] か [(x, z, 厚み)]"""
        k = k if Gun.Q >= 1 else max(2, round(k * Gun.Q * .7)); P = spl([(p[0], p[1], p[2] if len(p) > 2 else th) for p in pts], k); L, R = [], []
        for i, p in enumerate(P):
            a, b = P[max(0, i - 1)], P[min(len(P) - 1, i + 1)]; d = Vector((b[0] - a[0], b[1] - a[1])).normalized(); L.append((p[0] - d.y * p[2] / 2, p[1] + d.x * p[2] / 2)); R.append((p[0] + d.y * p[2] / 2, p[1] - d.x * p[2] / 2))
        return s.ext(L + R[::-1], w, mat, bev, y, seg, group=group)
    def rail(s, x0, x1, z, mat='alloy', w=21.2, group=None, base=None):
        """20mm 幅の台座。10mm ごとの溝。z = 上の面"""
        o = s.front([(-w / 2, z - 2.8), (-w / 2 + 2.7, z), (w / 2 - 2.7, z), (w / 2, z - 2.8), (w / 2 - 2.9, z - 5.7), (7.8, base if base is not None else z - 9), (-7.8, base if base is not None else z - 9), (-w / 2 + 2.9, z - 5.7)], x0, x1, mat, .3, 1, group); x = x0 + 5
        while x < x1 - 7: s.cut(o, s.cbox((x, -20, z - 3.0), (x + 5.23, 20, z + 2))); x += 10.01
        return o
    def screw(s, x, z, r, y, side=-1, mat='steel', hexa=False):
        """見える面のねじの頭"""
        o = s.lathe([(0, r), (1.1, r), (1.6, r * .82)], mat, bev=.15, n=24, axis='y', at=(x, y, z)) if side > 0 else s.lathe([(-1.6, r * .82), (-1.1, r), (0, r)], mat, bev=.15, n=24, axis='y', at=(x, y, z)); yy = y + side * 1.6
        s.cut(o, s.cpin(x, z, r * .5, 1.8, yy, 6) if hexa else s.cbox((x - r * 1.1, yy - .7, z - r * .14), (x + r * 1.1, yy + .7, z + r * .14))); return o
    def loftz(s, st, mat='polymer', n=28, bev=0, group=None, y=0, smooth=50):
        """上下に伸びる握り。st = [(z, 前の x, 後ろの x, 半幅, 角ばり, 端の傾き)]。傾き = 前端を後端より何 mm 上げるか"""
        n = s.num(n, 14); bm = bmesh.new(); R = []
        for q in st:
            z, xf, xb, hw = q[:4]; e = q[4] if len(q) > 4 else 2.6; tl = q[5] if len(q) > 5 else 0; xc = (xf + xb) / 2; ring = []
            for k in range(n): t = 2 * math.pi * (k + .5) / n; c, d = math.cos(t), math.sin(t); u = math.copysign(abs(c) ** (2 / e), c); ring.append(bm.verts.new((xc + (xf - xb) / 2 * u, y + hw * math.copysign(abs(d) ** (2 / e), d), z + tl * u / 2)))
            R.append(ring)
        for a, b in zip(R, R[1:]):
            for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
        bm.faces.new(R[0][::-1]); bm.faces.new(R[-1]); return s.add(bm, mat, bev, 2, group, smooth)
    def tube(s, pts, r, mat='steel', n=12, group=None, flat=1, bev=0):
        """曲がった棒。pts = [(x, y, z)]。flat = 上下のつぶし"""
        bm = bmesh.new(); R = []; P = [Vector(p) for p in pts]; rr = r if isinstance(r, (list, tuple)) else [r] * len(P); up = Vector((0, 1, 0))
        for i, p in enumerate(P):
            d = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized(); a = d.cross(up); a = d.cross(Vector((0, 0, 1))) if a.length < .2 else a; a.normalize(); b = d.cross(a).normalized(); R.append([bm.verts.new(p + a * math.cos(2 * math.pi * k / n) * rr[i] * flat + b * math.sin(2 * math.pi * k / n) * rr[i]) for k in range(n)])
        for a, b in zip(R, R[1:]):
            for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
        bm.faces.new(R[0][::-1]); bm.faces.new(R[-1]); return s.add(bm, mat, bev, 2, group, 60)
    # ---- 削る
    def _tool(s, o): s.parts.pop(o.name); o.hide_render = True; o.hide_set(True); o['tool'] = 1; return o
    def cbox(s, a, b): return s._tool(s.box(a, b, bev=0))
    def cext(s, pts, w, y=0, fil=5): return s._tool(s.ext(pts, w, bev=0, y=y, fil=fil))
    def ccyl(s, x0, x1, r, z=0, y=0, n=32): return s._tool(s.cyl(x0, x1, r, 'steel', z, y, n))
    def cpin(s, x, z, r, w, y=0, n=24): return s._tool(s.pin(x, z, r, w, y=y, n=n))
    def cut(s, o, *tools, op='DIFFERENCE'):
        for t in tools: m = o.modifiers.new('b', 'BOOLEAN'); m.object = t; m.operation = op; m.solver = 'EXACT'
        return o
    def join(s, o, *others):
        for t in others: s._tool(t)
        return s.cut(o, *others, op='UNION')
    def check(s, side, y, us, vs, at, inside, mat, h=.55, size=2.0, group=None):
        """細かい滑り止め。小さな四角錐を並べた1つの形。at(u, v) = (x, z)、y は面の位置（関数でもよい）"""
        if Gun.Q < 1: return None   # 軽い形では画像に焼く
        bm = bmesh.new(); u0, u1 = us; v0, v1 = vs; nu, nv = max(1, int((u1 - u0) / size)), max(1, int((v1 - v0) / size)); yy = y if callable(y) else (lambda x, z: y)
        for j in range(nv + 1):
            for i in range(nu + 1):
                u, v = u0 + (i + .5 * (j % 2)) * size, v0 + j * size; x, z = at(u, v)
                if not inside(x, z): continue
                q = [bm.verts.new((*(lambda p: (p[0], side * (yy(*p) - .12), p[1]))(at(u + a * size * .52, v + b * size * .98)),)) for a, b in ((-1, 0), (0, -1), (1, 0), (0, 1))]; t = bm.verts.new((x, side * (yy(x, z) + h), z))
                for k in range(4): bm.faces.new((q[k], q[(k + 1) % 4], t))
        o = s.add(bm, mat, 0, 1, group, 10); o['chk'] = 1; return o
    def ribs(s, o, x0, x1, n, z0, z1, w, depth=.8, lean=0, duty=.5, side=0):
        """側面の滑り止めの溝。side: 0 = 両側, 1 = 左, -1 = 右。w = その部品の幅"""
        p = (x1 - x0) / n
        for sd in ((1, -1) if side == 0 else (side,)):
            for i in range(n): x = x0 + p * i; s.cut(o, s.cext([(x, z0), (x + p * duty, z0), (x + p * duty + lean, z1), (x + lean, z1)], depth * 2, sd * w / 2))
        return o
    def mark(s, n, x, y, z): s.marks[n] = Vector((x, y, z))
    def finish(s):
        """削りと面取りを確定する"""
        dg = bpy.context.evaluated_depsgraph_get(); bpy.context.view_layer.update(); bad = []
        for o in s.parts.values():
            if o['bev'] > 0: m = o.modifiers.new('v', 'BEVEL'); m.width = o['bev']; m.segments = o['seg'] if Gun.Q >= 1 else (2 if o['bev'] >= 2 else 1); m.limit_method = 'ANGLE'; m.angle_limit = rad(32); m.harden_normals = False; m.miter_outer = 'MITER_ARC'
        dg = bpy.context.evaluated_depsgraph_get(); done = {}
        for k, o in s.parts.items(): done[k] = bpy.data.meshes.new_from_object(o.evaluated_get(dg), depsgraph=dg)
        for k, o in s.parts.items():
            o['mx'] = float(s.marks['muzzle'].x) if 'muzzle' in s.marks else 1e6
            o.modifiers.clear(); o.data = done[k]
            if len(o.data.polygons) == 0: bad.append(k)
            o.data.polygons.foreach_set('use_smooth', [True] * len(o.data.polygons)); o.data.set_sharp_from_angle(angle=rad(o['smooth']))
            w = o.modifiers.new('n', 'WEIGHTED_NORMAL'); w.keep_sharp = True
        for o in list(s.col.objects):
            if o.get('tool'): bpy.data.objects.remove(o)
        if bad: print('!! 空の部品', s.name, bad)
        return s
    def bounds(s, group=None):
        P = [v.co for o in s.parts.values() if group is None or o['group'] == group for v in o.data.vertices]; return Vector([min(p[i] for p in P) for i in range(3)]), Vector([max(p[i] for p in P) for i in range(3)])
    def tris(s): return sum(len(p.vertices) - 2 for o in s.parts.values() for p in o.data.polygons)

def materials():
    """形の段階の材質。角だけ地金が出る黒染め・樹脂・木・地金・ゴム・真ちゅう"""
    def new(n): m = bpy.data.materials.new(n); m.use_nodes = True; t = m.node_tree; return m, t, t.nodes['Principled BSDF'], t.nodes, t.links
    def tex(t, l, scale, stretch=(1, 1, 1), det=6, rough=.6):
        c = t.nodes.new('ShaderNodeTexCoord'); mp = t.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = stretch; nz = t.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = scale; nz.inputs['Detail'].default_value = det; nz.inputs['Roughness'].default_value = rough; l.new(c.outputs['Object'], mp.inputs[0]); l.new(mp.outputs[0], nz.inputs['Vector']); return nz.outputs['Fac']
    def ramp(t, l, src, stops):
        r = t.nodes.new('ShaderNodeValToRGB'); e = r.color_ramp.elements
        while len(e) < len(stops): e.new(.5)
        for q, (p, c) in zip(e, stops): q.position = p; q.color = (*c, 1) if len(c) == 3 else c
        l.new(src, r.inputs[0]); return r.outputs[0]
    def edge(t, l, r, noise):
        g = t.nodes.new('ShaderNodeNewGeometry'); b = t.nodes.new('ShaderNodeBevel'); b.samples = 6; b.inputs['Radius'].default_value = r; d = t.nodes.new('ShaderNodeVectorMath'); d.operation = 'DOT_PRODUCT'; l.new(g.outputs['Normal'], d.inputs[0]); l.new(b.outputs[0], d.inputs[1]); m = t.nodes.new('ShaderNodeMath'); m.operation = 'MULTIPLY_ADD'; l.new(noise, m.inputs[0]); m.inputs[1].default_value = .05; l.new(d.outputs['Value'], m.inputs[2]); return ramp(t, l, m.outputs[0], [(.93, (1, 1, 1)), (1.0, (0, 0, 0))])
    def math_(t, l, op, a, b_=None, c=None):
        m = t.nodes.new('ShaderNodeMath'); m.operation = op
        for k, v in enumerate((a, b_, c)):
            if v is None: continue
            if isinstance(v, (int, float)): m.inputs[k].default_value = v
            else: l.new(v, m.inputs[k])
        return m.outputs[0]
    def mix(t, l, f, a, b_):
        m = t.nodes.new('ShaderNodeMix'); m.data_type = 'RGBA'; l.new(f, m.inputs[0])
        for k, v in ((6, a), (7, b_)):
            if isinstance(v, tuple): m.inputs[k].default_value = (*v, 1)
            else: l.new(v, m.inputs[k])
        return m.outputs[2]
    def soot(t, l):
        """銃口から 45mm ほどのすす。物に付けた mx（銃口の x）を読む"""
        a = t.nodes.new('ShaderNodeAttribute'); a.attribute_type = 'OBJECT'; a.attribute_name = 'mx'; c = t.nodes.new('ShaderNodeTexCoord'); x = t.nodes.new('ShaderNodeSeparateXYZ'); l.new(c.outputs['Object'], x.inputs[0]); d = math_(t, l, 'SUBTRACT', a.outputs['Fac'], x.outputs[0]); k = math_(t, l, 'MULTIPLY_ADD', d, -1 / 45, 1.0); k = math_(t, l, 'MULTIPLY', math_(t, l, 'MAXIMUM', k, 0), math_(t, l, 'MULTIPLY_ADD', tex(t, l, .12), 1.6, -.2)); return math_(t, l, 'MINIMUM', math_(t, l, 'MAXIMUM', k, 0), .85)
    def metal(n, base, worn, rough, grain=(.9, (1, 1, 1), .05), edge_r=.7, k=.8, cloud=.12, scratch=.35):
        """grain = (細かさ, 伸び, 強さ)。加工の跡を法線に、手の脂と擦れをつやと色に"""
        m, t, b, N, l = new(n); big, mid, fine = tex(t, l, .035), tex(t, l, .16), tex(t, l, .8); sc = tex(t, l, .55, (.06, 1, 1), 3); e = math_(t, l, 'MULTIPLY', edge(t, l, edge_r, fine), k)
        scr = math_(t, l, 'MULTIPLY', ramp(t, l, sc, [(.70, (0, 0, 0)), (.76, (1, 1, 1))]), math_(t, l, 'MULTIPLY', ramp(t, l, mid, [(.50, (0, 0, 0)), (.68, (1, 1, 1))]), scratch)); wear = math_(t, l, 'MINIMUM', math_(t, l, 'ADD', e, scr), 1)
        c0 = mix(t, l, big, tuple(q * (1 - cloud * 1.6) for q in base), tuple(q * (1 + cloud * 1.6) for q in base)); c1 = mix(t, l, wear, c0, worn); st = soot(t, l); l.new(mix(t, l, st, c1, (.012, .011, .010)), b.inputs['Base Color']); b.inputs['Metallic'].default_value = 1
        r0 = math_(t, l, 'MULTIPLY_ADD', big, .16, rough - .08); r1 = math_(t, l, 'MULTIPLY_ADD', ramp(t, l, mid, [(.42, (0, 0, 0)), (.62, (1, 1, 1))]), -.05, r0); r2 = math_(t, l, 'MULTIPLY_ADD', wear, -.10, r1); l.new(math_(t, l, 'MULTIPLY_ADD', st, .38, r2), b.inputs['Roughness'])
        bp = N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = grain[2]; bp.inputs['Distance'].default_value = .12; l.new(math_(t, l, 'MULTIPLY_ADD', wear, -.35, tex(t, l, grain[0], grain[1], 4)), bp.inputs['Height']); l.new(bp.outputs[0], b.inputs['Normal'])
    metal('steel', (.066, .075, .094), (.44, .43, .41), .31, (1.1, (.05, 1, 1), .08), .6, .75, .06, .40)      # 青みのある染め。前後の研ぎ目
    metal('park', (.082, .084, .083), (.30, .29, .27), .56, (2.2, (1, 1, 1), .30), .6, .62, .16, .35)          # リン酸塩。灰色で艶が無い
    metal('dark', (.034, .035, .037), (.24, .23, .22), .50, (1.8, (1, 1, 1), .22), .5, .55, .14, .25)
    metal('bare', (.50, .49, .47), (.72, .71, .69), .25, (1.4, (.05, 1, 1), .12), .6, .7, .10, .6)
    metal('alloy', (.030, .031, .034), (.42, .42, .42), .45, (2.6, (1, 1, 1), .16), .5, .60, .10, .22)         # アルミの黒染め
    metal('brass', (.62, .42, .16), (.85, .66, .34), .28); metal('copper', (.55, .25, .12), (.8, .5, .3), .30)
    m, t, b, N, l = new('polymer'); f = tex(t, l, 1.5, det=3); bg = tex(t, l, .05); e = edge(t, l, .8, tex(t, l, .6)); v = N.new('ShaderNodeTexVoronoi'); v.inputs['Scale'].default_value = 1.25; c = N.new('ShaderNodeTexCoord'); l.new(c.outputs['Object'], v.inputs['Vector']); l.new(mix(t, l, math_(t, l, 'MULTIPLY', e, .5), mix(t, l, bg, (.017, .0175, .019), (.026, .027, .028)), (.075, .076, .076)), b.inputs['Base Color']); l.new(math_(t, l, 'MULTIPLY_ADD', e, -.18, math_(t, l, 'MULTIPLY_ADD', bg, .18, .47)), b.inputs['Roughness']); bp = N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = .20; bp.inputs['Distance'].default_value = .14; l.new(math_(t, l, 'MULTIPLY_ADD', f, .5, v.outputs['Distance']), bp.inputs['Height']); l.new(bp.outputs[0], b.inputs['Normal'])
    m, t, b, N, l = new('rubber'); g_ = tex(t, l, .9); l.new(mix(t, l, g_, (.011, .011, .011), (.022, .021, .020)), b.inputs['Base Color']); b.inputs['Roughness'].default_value = .78
    for n, c in (('wood', ((.040, .015, .006), (.120, .048, .018), (.215, .098, .040))), ('wood_red', ((.060, .017, .006), (.155, .050, .016), (.26, .098, .034)))):
        # 導管の細い線、油のしみた暗がり、角の擦れ、当たり傷
        m, t, b, N, l = new(n); g = tex(t, l, .050, (.10, 1, 1), 9, .64); pores = tex(t, l, .85, (.030, 1, 1), 3); fig = tex(t, l, .020, (.35, 1, 1), 3); oil = tex(t, l, .028); a = math_(t, l, 'MULTIPLY_ADD', pores, .20, math_(t, l, 'MULTIPLY_ADD', fig, .35, math_(t, l, 'MULTIPLY', g, .75))); col = ramp(t, l, a, [(.44, c[0]), (.64, c[1]), (.86, c[2])]); por = ramp(t, l, pores, [(.30, (1, 1, 1)), (.40, (0, 0, 0))]); col = mix(t, l, math_(t, l, 'MULTIPLY', por, .55), col, tuple(q * .30 for q in c[0])); col = mix(t, l, math_(t, l, 'MULTIPLY', ramp(t, l, oil, [(.46, (0, 0, 0)), (.66, (1, 1, 1))]), .50), col, tuple(q * .8 for q in c[0]))
        e = edge(t, l, 1.4, tex(t, l, .3)); dent = ramp(t, l, tex(t, l, .075, det=2), [(.66, (0, 0, 0)), (.71, (1, 1, 1))]); l.new(mix(t, l, math_(t, l, 'MULTIPLY', e, .55), col, tuple(min(1, q * 1.35) for q in c[2])), b.inputs['Base Color']); l.new(math_(t, l, 'MULTIPLY_ADD', oil, .26, .27), b.inputs['Roughness']); b.inputs['Coat Weight'].default_value = .10; b.inputs['Coat Roughness'].default_value = .25
        bp = N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = .22; bp.inputs['Distance'].default_value = .16; l.new(math_(t, l, 'MULTIPLY_ADD', por, -1, math_(t, l, 'MULTIPLY', dent, -1.4)), bp.inputs['Height']); l.new(bp.outputs[0], b.inputs['Normal'])
    m, t, b, N, l = new('glass'); b.inputs['Base Color'].default_value = (.02, .05, .07, 1); b.inputs['Roughness'].default_value = .04; b.inputs['Coat Weight'].default_value = 1
    m, t, b, N, l = new('white'); b.inputs['Base Color'].default_value = (.8, .8, .76, 1)
    m, t, b, N, l = new('hull'); b.inputs['Base Color'].default_value = (.32, .02, .015, 1); b.inputs['Roughness'].default_value = .42

def studio(w, h, ppmm_or_scale, center=(0, 0), samples=48, persp=None):
    """写真のような照明。右側面（-Y 側）から見る。scale = 横に写る mm"""
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.render.resolution_x = w; sc.render.resolution_y = h; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.view_settings.exposure = .35
    try:
        p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'METAL'; p.get_devices(); [setattr(d, 'use', True) for d in p.devices]; sc.cycles.device = 'GPU'
    except Exception as e: print('GPU 無し', e)
    wd = bpy.data.worlds.new('w'); sc.world = wd; wd.use_nodes = True; bg = wd.node_tree.nodes['Background']; bg.inputs[0].default_value = (.115, .122, .130, 1); bg.inputs[1].default_value = 1
    S = ppmm_or_scale
    def area(loc, to, sx, sy, e, c=(1, 1, 1)): L = bpy.data.lights.new('l', 'AREA'); L.shape = 'RECTANGLE'; L.size = sx; L.size_y = sy; L.energy = e; L.color = c; o = bpy.data.objects.new('l', L); sc.collection.objects.link(o); o.location = loc; o.rotation_euler = (Vector(to) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); return o
    cx, cz = center; area((cx, -S * .55, cz + S * .75), (cx, 0, cz), S * 1.5, S * .30, S * S * 11); area((cx - S * .7, -S * .8, cz + S * .1), (cx, 0, cz), S * .25, S * .9, S * S * 3.2, (.86, .93, 1)); area((cx + S * .3, S * .5, cz + S * .6), (cx, 0, cz), S * 1.4, S * .2, S * S * 6); area((cx, -S * .9, cz - S * .55), (cx, 0, cz), S * 1.6, S * .45, S * S * 2.4, (1, .97, .93))
    c = bpy.data.cameras.new('c'); o = bpy.data.objects.new('c', c); sc.collection.objects.link(o); sc.camera = o; c.clip_end = 20000
    if persp: loc, to, lens = persp; o.location = loc; o.rotation_euler = (Vector(to) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); c.lens = lens
    else: c.type = 'ORTHO'; c.ortho_scale = S; o.location = (cx, -S * 2, cz); o.rotation_euler = (rad(90), 0, 0)
    return o
