"""枝・草・低木の絵（2048 の1枚）を、Poly Haven の細かい形と自作の枝から撮影して作る。"""
import sys, pathlib, math; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *
from mathutils import Matrix, Vector
TMP = PREV / 'tmp'; S = SRC / 'models'
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = False
    sc.render.film_transparent = True; sc.cycles.max_bounces = 0; sc.cycles.transparent_max_bounces = 32; sc.cycles.filter_width = .8
    w = bpy.data.worlds.new('w'); sc.world = w; c = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); c.data.type = 'ORTHO'; sc.collection.objects.link(c); sc.camera = c; return sc
def mat_mode(mode):
    for m in bpy.data.materials:
        m.use_nodes = True; nt = m.node_tree; out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None) or nt.nodes.new('ShaderNodeOutputMaterial')
        em = nt.nodes.new('ShaderNodeEmission'); src = None
        if mode == 'normal':
            g = nt.nodes.new('ShaderNodeNewGeometry'); v = nt.nodes.new('ShaderNodeVectorTransform'); v.vector_type = 'NORMAL'; v.convert_from = 'WORLD'; v.convert_to = 'CAMERA'
            a = nt.nodes.new('ShaderNodeVectorMath'); a.operation = 'MULTIPLY_ADD'; a.inputs[1].default_value = (.5, .5, -.5); a.inputs[2].default_value = (.5,) * 3
            nt.links.new(g.outputs['Normal'], v.inputs[0]); nt.links.new(v.outputs[0], a.inputs[0]); src = a.outputs[0]
        else:
            b = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if b and b.inputs['Base Color'].is_linked: src = b.inputs['Base Color'].links[0].from_socket
            elif m.get('col'): em.inputs[0].default_value = (*m['col'], 1)
        if mode != 'normal':   # 1本ごとに明るさを変える
            oi = nt.nodes.new('ShaderNodeObjectInfo'); mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs[3].default_value = .50; mr.inputs[4].default_value = 1.32; nt.links.new(oi.outputs['Random'], mr.inputs[0]); mu = nt.nodes.new('ShaderNodeVectorMath'); mu.operation = 'SCALE'; nt.links.new(mr.outputs[0], mu.inputs['Scale'])
            if src: nt.links.new(src, mu.inputs[0])
            else: mu.inputs[0].default_value = tuple(em.inputs[0].default_value)[:3]
            src = mu.outputs[0]
        if src: nt.links.new(src, em.inputs[0])
        nt.links.new(em.outputs[0], out.inputs[0])
        if m.name.startswith('grass'):   # 元の絵は背景が黒。黒い所を切り抜く
            b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); t = b.inputs['Base Color'].links[0].from_socket
            g = nt.nodes.new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = .006; nt.links.new(t, g.inputs[0]); mx = nt.nodes.new('ShaderNodeMixShader'); tr = nt.nodes.new('ShaderNodeBsdfTransparent')
            nt.links.new(g.outputs[0], mx.inputs[0]); nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(em.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs[0])
def shoot(name, w, h, cx, cz, sx, sz, top=False):
    """正面（または真上）から幅 sx、高さ sz の範囲を撮る。戻り値 (色+透明, 法線)。"""
    w *= Q; h *= Q; sc = bpy.context.scene; c = sc.camera; R = sc.render; R.resolution_x = w; R.resolution_y = h; R.pixel_aspect_x = 1; R.pixel_aspect_y = 1
    c.data.clip_end = 200; c.data.sensor_fit = 'HORIZONTAL'; c.data.ortho_scale = sx; asp = (sz / h) / (sx / w)
    if asp >= 1: R.pixel_aspect_y = asp
    else: R.pixel_aspect_x = 1 / asp
    c.matrix_world = Matrix.Translation((cx, cz, 50)) if top else Matrix.Translation((cx, -50, cz)) @ Matrix.Rotation(math.pi / 2, 4, 'X'); out = []
    for mode, vt in (('color', 'Standard'), ('normal', 'Raw')):
        mat_mode(mode); sc.view_settings.view_transform = vt; f = TMP / f'{name}_{mode}.png'; R.filepath = str(f); R.image_settings.file_format = 'PNG'; R.image_settings.color_mode = 'RGBA'; bpy.ops.render.render(write_still=True); out.append(load(f))
    return out
def gltf(n, keep=None):
    bpy.ops.import_scene.gltf(filepath=str(S / n / f'{n}.gltf')); obs = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in obs:
        if keep and not any(o.name.startswith(k) for k in keep): bpy.data.objects.remove(o)
    return [o for o in bpy.data.objects if o.type == 'MESH']
def bbox(obs):
    P = [o.matrix_world @ Vector(c) for o in obs for c in o.bound_box]; a = np.array(P); return a.min(0), a.max(0)
def mesh(name, V, F, col):
    me = bpy.data.meshes.new(name); me.from_pydata(V, [], F); m = bpy.data.materials.new(name); m['col'] = col; me.materials.append(m); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o
def tube(V, F, a, b, r0, r1, n=5):
    a, b = Vector(a), Vector(b); d = (b - a).normalized(); s = d.orthogonal().normalized(); t = d.cross(s); k = len(V)
    for p, r in ((a, r0), (b, r1)):
        for i in range(n): q = 2 * math.pi * i / n; V.append(p + (s * math.cos(q) + t * math.sin(q)) * r)
    for i in range(n): j = (i + 1) % n; F.append((k + i, k + j, k + n + j, k + n + i))
def needles(V, F, p, d, n, L, spread, rng, w=.0035):
    d = Vector(d).normalized(); s = d.orthogonal().normalized(); t = d.cross(s)
    for _ in range(n):
        q = rng.uniform(0, 6.283); e = spread * math.sqrt(rng.uniform(.05, 1)); v = (d * math.cos(e) + (s * math.cos(q) + t * math.sin(q)) * math.sin(e)).normalized(); l = L * rng.uniform(.75, 1.1); o = v.cross(Vector((rng.normal(), rng.normal(), rng.normal()))).normalized() * w
        k = len(V); b = Vector(p) + d * rng.uniform(-.03, .03); V += [b - o, b + o, b + v * l * .6 + o, b + v * l, b + v * l * .6 - o]; F.append((k, k + 1, k + 2, k + 3, k + 4))
def twig(V, F, p, d, L, r, depth, rng, up=.12):
    p = Vector(p); d = Vector(d).normalized(); n = 5
    for i in range(n):
        q = p + d * L / n; tube(V, F, p, q, r * (1 - i / n * .7), r * (1 - (i + 1) / n * .7), 4 if depth else 3); p = q
        if depth and i >= 1:
            for sgn in ((1, -1) if rng.uniform() < .6 else (rng.choice([-1, 1]),)):
                a = rng.uniform(.4, .8) * sgn; x = Vector((d.x * math.cos(a) - d.z * math.sin(a), rng.uniform(-.35, .35), d.x * math.sin(a) + d.z * math.cos(a))); twig(V, F, p, x, L * rng.uniform(.38, .58) * (1.1 - i / n * .5), r * .45, depth - 1, rng, up)
        d = (d + Vector((rng.uniform(-.16, .16), rng.uniform(-.1, .1), rng.uniform(-.1, .16) + up * .3))).normalized()

Q = 2; A = np.zeros((2048 * Q, 2048 * Q, 4), np.float32); B = np.zeros((2048 * Q, 2048 * Q, 4), np.float32); B[..., :3] = (.5, .5, 1)
def fill(c, n):
    """透明部分に近くの色を広げ、縮小時の黒い縁を防ぐ。"""
    a = c[..., 3:4]; out = c.copy(); outn = n.copy(); todo = 1 - np.clip(a * 1.0, 0, 1)
    acc = c[..., :3] * a; accn = n[..., :3] * a; w = a[..., 0] + 1e-5; r = acc.copy() ; rn = accn.copy(); ww = w.copy()
    for s in (3, 9, 30, 120):
        b = blur(w, s); k = np.clip(1 - ww * 4, 0, 1)
        for ch in range(3): r[..., ch] += k * blur(acc[..., ch], s); rn[..., ch] += k * blur(accn[..., ch], s)
        ww = ww + k * b
    ww = np.maximum(ww, 1e-4)[..., None]; out[..., :3] = np.where(a > .02, c[..., :3] * a + r / ww * (1 - a), r / ww); outn[..., :3] = np.where(a > .02, n[..., :3] * a + rn / ww * (1 - a), rn / ww); return out, outn
def put(x, y, res, grade=None):
    c, n = res
    if grade: c = c.copy(); c[..., :3] = grade(c[..., :3])
    c, n = fill(c, n); h, w = c.shape[:2]; m = 3 * Q; x *= Q; y *= Q; c[:m, :, 3] = 0; c[-m:, :, 3] = 0; c[:, -m:, 3] = 0
    A[y:y + h, x:x + w] = c; B[y:y + h, x:x + w, :3] = n[..., :3]; B[y:y + h, x:x + w, 3] = 1
def rot(res): # 上向き → 右向き（根元が左）
    c, n = [np.rot90(q, -1).copy() for q in res]; nx, ny = n[..., 0].copy(), n[..., 1].copy(); n[..., 0] = ny; n[..., 1] = 1 - nx; return c, n
def g_fir(c): l = c.mean(-1, keepdims=True); return np.clip((c * .55 + l * np.array([.36, .50, .38])) * 1.05, 0, 1)
def g_dry(c): l = c.mean(-1, keepdims=True); return np.clip(c * .35 + l * np.array([1.02, .84, .50]), 0, 1)
def g_dull(c): l = c.mean(-1, keepdims=True); return np.clip(c * .6 + l * np.array([.42, .38, .24]), 0, 1)

for i in range(3):   # 0,0〜: トウヒの枝 3 種（2:1）。背骨の左右に、実寸の小枝を互い違いに付ける
    reset(); src = {k: gltf('fir_sapling', ['fir_sapling_' + k]) and [o for o in bpy.data.objects if o.name.startswith('fir_sapling_' + k)][0] for k in 'a'}; src = list(src.values()); r1 = np.random.default_rng(60 + i); dup = []; L = 2.9
    def add(o, x, z, y, ang, s, roll): q = o.copy(); bpy.context.scene.collection.objects.link(q); q.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(ang, 4, 'Y') @ Matrix.Rotation(roll, 4, 'Z') @ Matrix.Diagonal((s, s, s, 1)); dup.append(q)
    for n in range(17):
        t = .05 + .90 * n / 16
        for sg in (-1, 1):
            w = (.86 * (1 - t) ** .72 + .16) * min(1, .45 + t * 2.2) * r1.uniform(.78, 1.12); add(src[0], sg * .012, L * (t + r1.uniform(-.02, .02)), r1.uniform(-.05, .05), sg * (1.02 - .38 * t + r1.uniform(-.12, .12)), w / 1.3 * .98, r1.uniform(0, 6.3))
    for t in (.80, .60, .40, .20): add(src[0], 0, L * t, .02, r1.uniform(-.06, .06), .48, r1.uniform(0, 6.3))
    V, F = [], []; tube(V, F, (0, 0, 0), (0, 0, L * .95), .020, .004, 6); wd = mesh('spine', V, F, (.055, .042, .032)); [bpy.data.objects.remove(o) for o in src]; bpy.context.view_layer.update(); lo, hi = bbox(dup); put([0, 1024, 0][i], [0, 0, 512][i], rot(shoot(f'fir{i}', 512, 1024, 0, hi[2] * .5, 1.5, hi[2] * 1.01)), g_fir)
rng = np.random.default_rng(5)
for i in range(2):              # 松の葉の房。小枝の先ごとに分け、間から空が見える
    reset(); V, F = [], []; tips = []
    for q in range(8 + i * 2):
        a = -1.2 + 2.4 * (q + .5) / (8 + i * 2) + rng.uniform(-.1, .1); L = rng.uniform(.20, .46); e = Vector((math.sin(a) * L, rng.uniform(-.10, .10), math.cos(a) * L * .92)); tube(V, F, (0, 0, 0), e, .007, .003); tips += [e, e * .62]
    mesh('w', V, F, (.13, .085, .055))
    for q, e in enumerate(tips):
        Vn, Fn = [], []; [needles(Vn, Fn, e + e.normalized() * o, e.normalized() + Vector((0, 0, .1)), 15, .085, 1.15, rng, .0022) for o in (-.03, 0, .03)]; mesh('n%d' % q, Vn, Fn, (.066, .108, .052))
    put(1024 + 512 * i, 512, shoot(f'pine{i}', 512, 512, 0, .29, 1.12, .62))
for i in range(2):              # 葉の落ちた白樺の枝先
    reset(); V, F = [], []; twig(V, F, (0, 0, 0), (.15 if i else -.1, 0, 1), 1.0, .013, 3, rng); mesh('b', V, F, (.085, .05, .045)); lo, hi = np.min([tuple(v) for v in V], 0), np.max([tuple(v) for v in V], 0); W = max(-lo[0], hi[0]) * 2.04
    put(512 * i, 1024, shoot(f'birch{i}', 512, 512, 0, hi[2] / 2, W, hi[2] * 1.02), None)
G = [(1024, 1024, ['grass_medium_01_tall_a', 'grass_medium_01_tall_b', 'grass_medium_01_tall_c'], 1.0), (1536, 1024, ['grass_medium_01_mid_a', 'grass_medium_01_mid_b', 'grass_medium_01_tall_b'], .8), (0, 1536, ['grass_medium_01_large_a', 'grass_medium_01_large_b'], .8)]
for i, (x, y, k, d) in enumerate(G):
    reset(); obs = gltf('grass_medium_01', k); r2 = np.random.default_rng(i); allq = []
    for j in range(30 if i < 2 else 7):
        o = obs[j % len(obs)]; q = o.copy(); bpy.context.scene.collection.objects.link(q); s = r2.uniform(.75, 1.15); q.matrix_world = Matrix.Translation((r2.uniform(-.17, .17), r2.uniform(-.1, .1), 0)) @ Matrix.Rotation(r2.uniform(0, 6.3), 4, 'Z') @ Matrix.Diagonal((s, s, s, 1)); allq.append(q)
    for o in obs: bpy.data.objects.remove(o)
    bpy.context.view_layer.update(); lo, hi = bbox(allq); W = max(-lo[0], hi[0]) * 2; put(x, y, shoot(f'grass{i}', 512, 512, 0, hi[2] / 2, W, hi[2] * 1.02), g_dry if i == 0 else (lambda c: g_dry(c) * .5 + g_dull(c) * .5))
for i, (x, n, k, top) in enumerate([(1536, 'shrub_04', None, False)]):
    reset(); obs = gltf(n, k)
    for o in obs: o.matrix_world = Matrix.Identity(4)
    if n == 'shrub_04':
        for a in (.8, 1.7, 2.6):
            q = obs[0].copy(); bpy.context.scene.collection.objects.link(q); q.matrix_world = Matrix.Rotation(a, 4, 'Z'); obs.append(q)
    bpy.context.view_layer.update(); lo, hi = bbox(obs); W = max(-lo[0], hi[0]) * 2; H = max(-lo[1], hi[1]) * 2
    put(x, 1536, shoot(n + str(i), 512, 512, 0, 0 if top else hi[2] / 2, max(W, H) if top else W, max(W, H) if top else hi[2] * 1.02, top), g_dull)
for i, x in enumerate((512,)):   # 枯れたワラビ: 0 = 葉1枚（下から上）、1 = 株を横から
    reset(); r3 = np.random.default_rng(40 + i); C = [(.092, .066, .038), (.120, .090, .052), (.070, .052, .032)]
    for f in range(1 if i == 0 else 9):
        V, F = [], []; a = 0 if i == 0 else r3.uniform(0, 6.283); lean = 0 if i == 0 else r3.uniform(.5, 1.1); H = 1 if i == 0 else r3.uniform(.8, 1.1); side = Vector((1, 0, 0)) if i == 0 else Vector((-math.sin(a), math.cos(a), 0)); out = Vector((0, 0, 0)) if i == 0 else Vector((math.cos(a), math.sin(a), 0))
        P = lambda t: out * lean * t * t * .75 + Vector((0, 0, (t - (.42 * t * t * lean)) * H)); T = np.linspace(0, 1, 13)
        for q in range(12): tube(V, F, P(T[q]), P(T[q + 1]), .010 * (1.05 - T[q]), .010 * (1.05 - T[q + 1]), 4)
        mesh('stem%d' % f, V, F, (.10, .062, .030)); pn = 0
        for t in np.linspace(.20, .985, 15):
            l = .30 * (1 - t) ** .8 * min(1, (t - .1) * 4) + .012; d = (P(min(t + .02, 1)) - P(t - .02)).normalized()
            for sg in (-1, 1):
                V, F = [], []; pn += 1
                v = (side * sg + d * .45 + Vector((0, 0, r3.uniform(-.25, .05)))).normalized(); n = max(3, int(l * 30))
                n = max(5, int(l * 46)); side2 = (d - v * d.dot(v)).normalized(); lift = r3.uniform(-.03, .03); prev = None   # 軸からつながる羽片。縁は小さな歯
                for q in range(n * 2 + 1):
                    u = q / (n * 2); c = P(t) + v * l * u + Vector((0, 0, lift * u)); w = min(.021, l * .10) * (1 - u) ** .62 * (1.0 if q % 2 else .52) + .0015; k = len(V); V += [c - side2 * w, c + side2 * w + v * w * .5]
                    if prev is not None: F.append((prev, k, k + 1, prev + 1))
                    prev = k
                mesh('p%d_%d' % (f, pn), V, F, C[(f + pn) % 3])
    obs = [o for o in bpy.data.objects if o.type == 'MESH']; bpy.context.view_layer.update(); lo, hi = bbox(obs); W = max(-lo[0], hi[0]) * 2.02; put(x, 1536, shoot(f'fern{i}', 512, 512, 0, hi[2] / 2, W, hi[2] * 1.02))
reset(); r4 = np.random.default_rng(90)   # 打ち上げられた海藻を真上から
for q in range(64):
    p = Vector((r4.normal() * .13, r4.uniform(-.92, .92), r4.uniform(0, .1))); a = r4.uniform(0, 6.28); V, F = [], []; w = r4.uniform(.010, .034); n = 9; L = r4.uniform(.03, .07)
    for k in range(n + 1):
        d = Vector((math.cos(a), math.sin(a), 0)); s2 = Vector((-d.y, d.x, 0)); ww = w * (1 - (k / n) ** 3) * (1 + .3 * math.sin(k * 2.3)); V += [p - s2 * ww, p + s2 * ww]; p = p + d * L; p.x = max(-.42, min(.42, p.x)); a += r4.normal() * .38
    F = [(2 * k, 2 * k + 1, 2 * k + 3, 2 * k + 2) for k in range(n)]; mesh('k%d' % q, V, F, [(.050, .038, .016), (.030, .030, .014), (.085, .052, .020), (.030, .042, .020)][q % 4])
put(1024, 1536, shoot('kelp', 256, 512, 0, 0, 1.0, 2.0, True))
save_png(OUT / 'Textures/veg_albedo.png', A); save_png(OUT / 'Textures/veg_normal.png', B)
save_png(TMP / 'veg_atlas.png', (A[..., :3] * A[..., 3:] + np.array([.55, .6, .65]) * (1 - A[..., 3:]))[::4, ::4]); print('veg ok')
# この後に birch_far.py を動かす（遠い段の白樺の小枝を空き枠に置く）
