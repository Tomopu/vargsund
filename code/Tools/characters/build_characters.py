"""生存者2人と感染者5種を Rocketbox (MIT) から作る。
  blender -b --python Tools/characters/build_characters.py -- [名前 ...]
体と顔の組み合わせ替え、痩せた体つき・こけた頬・口元の変形、服の追加（防水の前掛け、中綿ベスト、長袖）、
名札・工具・ヘルメットの削除、1024 の1組の画像への焼き込み、LOD 3段、骨の整理（80→55本＋持ち物用の3点）を行う。"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from rb import *
import bmesh, random
from bpy_extras import mesh_utils
SIZE = int(os.environ.get('BAKE', 1024))     # 体と顔それぞれの画像の大きさ
SRC = 1024     # 元画像を読む大きさ
FACE = ('Eyebrow', 'Blink', 'Lip', 'lip', 'Mouth', 'Masseter', 'Caninus', 'Cheek', 'Nose', 'Tongue')

# ---------- 画像 ----------
def load(path, size=SRC, data=False):
    im = bpy.data.images.load(path)
    if data: im.colorspace_settings.name = 'Non-Color'
    im.scale(size, size)
    a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im)
    return a.reshape(size, size, 4)

def image(name, px, data=False):
    im = bpy.data.images.new(name, px.shape[1], px.shape[0], alpha=True, float_buffer=False)
    if data: im.colorspace_settings.name = 'Non-Color'
    im.pixels.foreach_set(np.clip(px, 0, 1).astype(np.float32).ravel()); im.pack(); return im

def sm(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def lum(p): return p[..., 0] * .3 + p[..., 1] * .59 + p[..., 2] * .11
def blur(m, n=2):
    for _ in range(n):
        for ax in (0, 1): m = (np.roll(m, 1, ax) + 2 * m + np.roll(m, -1, ax)) / 4
    return m
def rect(x0, y0, x1, y1, n=SRC):
    """左上を原点にした割合で四角の範囲を作る。"""
    m = np.zeros((n, n), np.float32); m[int((1 - y1) * n):int((1 - y0) * n), int(x0 * n):int(x1 * n)] = 1; return m
def tint(px, m, rgb, keep=.8, flat=0):
    """範囲 m の布を rgb に染める。しわの陰影は残す。"""
    L = lum(px); s = m > .5
    if not s.any(): return
    med = np.median(L[s]); r = np.power(np.clip(L / max(med, .02), .05, 3), keep)
    c = np.clip(r[..., None] * np.array(rgb, np.float32), 0, 1)
    px[..., :3] = px[..., :3] * (1 - m[..., None]) + c * m[..., None]

def crease(px, mk, nrm, rng_seed, wear, grime):
    """法線の画像から山と谷を求め、布の山は擦れて白く、谷には汚れをためる。"""
    x, y = nrm[..., 0] * 2 - 1, nrm[..., 1] * 2 - 1; d = (np.roll(x, -1, 1) - np.roll(x, 1, 1)) + (np.roll(y, -1, 0) - np.roll(y, 1, 0)); fine = d; big = blur(d, 6) * 3; cv = np.clip(fine * .6 + big * 1.3, -1, 1)
    n = px.shape[0]; rng = np.random.default_rng(rng_seed); g = blur(np.repeat(np.repeat(rng.random((n // 4, n // 4)).astype(np.float32), 4, 0), 4, 1), 3); cl = mk[..., 1] * (px[..., 3] > .5); L = lum(px)[..., None]
    up = np.clip(cv - .06, 0, .5) * 2 * cl * (.4 + g) * wear; px[..., :3] = px[..., :3] * (1 - up[..., None] * .55) + (L * 1.25 + .10) * np.array([1., .97, .90]) * up[..., None] * .55
    dn = np.clip(-cv - .03, 0, .5) * 2 * cl * (.5 + g * .8) * grime; px[..., :3] *= 1 - dn[..., None] * np.array([.55, .62, .70]); mk[..., 2] = np.clip(mk[..., 2] + up * .10, 0, 1)

def fill_alpha(px):
    """髪の画像の透明部分へ近くの髪の色を広げ、縁が黒くならないようにする。"""
    w = (px[..., 3] > .5).astype(np.float32); c = px[..., :3] * w[..., None]; out = px.copy()
    acc, aw = c, w
    for k in range(9):
        s = 2 ** k
        for ax in (0, 1):
            acc = acc + np.roll(acc, s, ax) + np.roll(acc, -s, ax); aw = aw + np.roll(aw, s, ax) + np.roll(aw, -s, ax)
        m = aw.max(); acc /= m; aw /= m
        hole = (w < .5) & (aw > 1e-5)
        out[hole, :3] = acc[hole] / aw[hole][:, None]; w = np.maximum(w, hole)
    return out

ISL = []
def island_masks(me, hem=None):
    """元の UV の島ごとに、体での位置と面を覚えておく（色分けの範囲を正確に取るため）。"""
    ISL.clear(); d = me.data; at = d.attributes.new('hem', 'INT', 'FACE'); uv = d.uv_layers['src'].data
    for I in mesh_utils.mesh_linked_uv_islands(d):
        if 'body' not in d.materials[d.polygons[I[0]].material_index].name: continue
        c = np.array([d.vertices[v].co for f in I for v in d.polygons[f].vertices]); 
        if hem and hem(c.min(0), c.max(0), len(I)):
            for f in I: at.data[f].value = 1
        ISL.append((c.min(0), c.max(0), len(I), [np.array([uv[l].uv for l in d.polygons[f].loop_indices]) for f in I]))

def isl(pred, n=SRC, grow=3):
    """pred(下限, 上限, 面数) に合う島を塗った範囲。"""
    m = np.zeros((n, n), np.float32)
    for lo, hi, k, F in ISL:
        if not pred(lo, hi, k): continue
        for q in F:
            q = q * n
            for i in range(1, len(q) - 1):
                a, b, c = q[0], q[i], q[i + 1]; x0, y0 = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0); x1, y1 = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int), n - 1)
                y, x = np.mgrid[y0:y1 + 1, x0:x1 + 1]; D = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
                if abs(D) < 1e-9: continue
                u = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / D; v = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / D
                m[y0:y1 + 1, x0:x1 + 1] = np.maximum(m[y0:y1 + 1, x0:x1 + 1], (u >= -.02) & (v >= -.02) & (u + v <= 1.02))
    for _ in range(grow):
        for ax in (0, 1): m = np.maximum(m, np.maximum(np.roll(m, 1, ax), np.roll(m, -1, ax)))
    return m
def shoes(n=SRC): return isl(lambda lo, hi, k: hi[2] < .125, n)

# ---------- 形 ----------
def pairs(me):
    """同じ位置に重なっている別々の頂点の組。変形の後で離れていないかを測るのに使う。"""
    d = {}
    for i, c in enumerate(np.round(coords(me.data), 5)): d.setdefault(tuple(c), []).append(i)
    return [(v[0], j) for v in d.values() for j in v[1:]]

def weld_gap(me, pr, J, fix=True):
    """重なっていた頂点の離れ（mm）を口まわりと全体で返す。離れていれば中間へ寄せて閉じる。"""
    c = coords(me.data)
    if not pr: return 0., 0., 0
    a = np.array(pr); g = np.linalg.norm(c[a[:, 0]] - c[a[:, 1]], axis=1) * 1000; m = np.linalg.norm(c[a[:, 0]] - np.array(J['MUpperLip']), axis=1) < .05
    if fix and g.max() > 0:
        for i, j in pr: c[j] = c[i]
        setco(me.data, c)
    return float(g[m].max()) if m.any() else 0., float(g.max()), int(m.sum())

def trim_hands(me, ratio):
    """見えにくい手と靴の面を減らし、その分を顔の輪郭へ回す。"""
    g = me.vertex_groups.new(name='_t'); w = np.clip(weights(me, lambda n: 'Hand' in n or 'Finger' in n or 'Toe' in n), 0, 1)
    for i, x in enumerate(w): g.add([i], float(x > .9), 'REPLACE')
    n = sum(1 for p in me.data.polygons if all(w[v] > .9 for v in p.vertices)); t = len(me.data.polygons); m = me.modifiers.new('t', 'DECIMATE'); m.vertex_group = '_t'; m.ratio = 1 - n * (1 - ratio) / t; m.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = me
    with bpy.context.temp_override(object=me, active_object=me): bpy.ops.object.modifier_move_to_index(modifier='t', index=0); bpy.ops.object.modifier_apply(modifier='t')
    me.vertex_groups.remove(me.vertex_groups['_t'])

def round_mesh(me, J, budget):
    """折れが目立つ長い辺を曲面（PN 三角形と同じ式）に沿って割り、顔・手・肩・服の輪郭を丸くする。目と口の穴の近くと縁は動かさない。"""
    done = 0
    for step in range(3):
        bm = bmesh.new(); bm.from_mesh(me.data); bm.normal_update(); names = [s.material.name for s in me.material_slots]
        e0 = [Vector(J['LEye']), Vector(J['REye'])]; mo = Vector(J['MUpperLip']); cand = []
        for e in bm.edges:
            if len(e.link_faces) != 2 or any(v.is_boundary for v in e.verts): continue
            n = names[e.link_faces[0].material_index]; hd = 'head' in n; L = e.calc_length(); c = (e.verts[0].co + e.verts[1].co) / 2
            if hd and (c.z < J['Neck'][2] or min((c - q).length for q in e0) < .024 or (c - mo).length < .026): continue
            hand = abs(c.x) > J['L Hand'][0] - .01
            if L < (.007 if hd or hand else .02) or c.z < .11: continue
            a = math.degrees(e.verts[0].normal.angle(e.verts[1].normal, 0)); fa = math.degrees(e.calc_face_angle(0))
            if a < 6 or fa > 80: continue
            cand.append((a * L * (3.2 if hd else 2.6 if 'opacity' in n else 2.0 if hand else 3.4 if c.z > 1.30 and abs(c.x) > .10 else 1.4 if c.z > 1.2 else 1.), e))
        cand.sort(key=lambda x: -x[0]); E = [e for _, e in cand[:max(0, (budget - done) // 2 // (3 - step))]]
        if not E: bm.free(); break
        P0 = {}
        for e in E:
            a, b = e.verts; o = (a.normal * (b.co - a.co).dot(a.normal) + b.normal * (a.co - b.co).dot(b.normal)) * -.125; lim = min(.006, e.calc_length() * .16); P0[((a.co + b.co) / 2).to_tuple(6)] = o if o.length < lim else o.normalized() * lim
        old = set(bm.verts); t0 = len(bm.faces); bmesh.ops.subdivide_edges(bm, edges=E, cuts=1, use_grid_fill=False, use_single_edge=True)
        for v in bm.verts:
            if v not in old:
                o = P0.get(v.co.to_tuple(6))
                if o is not None: v.co += o
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(me.data); done += len(bm.faces) - t0; bm.free()
    return done

def strands(me, arm, J, skin, n, length, rng, line=0):
    """細い毛束を頭皮から外へ向けて足す。つむじから放射状に流し、先を浮かせて板の縁を隠す。絵は全部で1か所を共有する。"""
    if not n and not line: return 0
    d = me.data; uv = d.uv_layers['src'].data; names = [s.material.name for s in me.material_slots]; N_ = skin.shape[0]; crown = Vector((0, J['Head'][1] + .055, J['LEye'][2] + .105)); eye = Vector(J['LEye']); F = []; A = []; E_ = []; c0_ = (Vector(J['LEye']) + Vector(J['REye'])) / 2 + Vector((0, .085, .012))
    for p in d.polygons:
        c = p.center
        if 'opacity' in names[p.material_index]:
            if c.z > eye.z + .02 and p.normal.dot(c - c0_) > 0 and p.area > 2.5e-5: F.append(p); A.append(p.area * 1.1)
            continue
        if 'head' not in names[p.material_index]: continue
        q_ = [skin[int(uv[l].uv[1] * (N_ - 1)), int(uv[l].uv[0] * (N_ - 1))] for l in p.loop_indices]
        if c.z > eye.z + .032 and min(q_) < .5 and max(q_) > .55: E_.append((p, q_))
        u = np.mean([uv[l].uv[:] for l in p.loop_indices], 0)
        if c.z < eye.z - .035 or (c.y < eye.y + .035 and c.z < eye.z + .05) or skin[int(u[1] * (N_ - 1)), int(u[0] * (N_ - 1))] > .25: continue
        F.append(p); A.append(p.area)
    if not F: return 0
    bm = bmesh.new(); bm.from_mesh(d); ul = bm.loops.layers.uv['src']; dl = bm.verts.layers.deform.verify(); hi = me.vertex_groups['Bip01 Head'].index; mi = len(me.material_slots); A = np.cumsum(A) / sum(A)
    for it in range(n + (line if E_ else 0)):
        thin = it >= n
        if thin:                                                             # 生え際：肌と髪の境い目から
            p, q_ = E_[rng.randrange(len(E_))]; W_ = [rng.random() * (.55 + (.0 if v > .5 else .6)) for v in q_]; W_ = [x / sum(W_) for x in W_]; q = sum((d.vertices[v].co * x for v, x in zip(p.vertices, W_)), Vector())
        else:
            p = F[int(np.searchsorted(A, rng.random()))]; W_ = [-math.log(max(rng.random(), 1e-6)) for _ in p.vertices]; W_ = [x / sum(W_) for x in W_]; q = sum((d.vertices[v].co * x for v, x in zip(p.vertices, W_)), Vector())
        nn = p.normal.copy(); t = q - crown + Vector([rng.uniform(-.02, .02) for _ in range(3)]) + Vector((0, 0, -.02)); t -= nn * t.dot(nn)
        if t.length < 1e-4: continue
        t.normalize(); L = length * rng.uniform(.75, 1.15) * (.6 if thin and n else 1); w = rng.uniform(.0030, .0050) if thin else rng.uniform(.0055, .0085); lift = rng.uniform(.0008, .0022) if thin else rng.uniform(.0028, .0060); s_ = nn.cross(t).normalized(); row = []
        for k in range(4):
            f = k / 3; curl = s_ * math.sin(f * 2.2 + rng.random()) * .003; pt = q - t * L * .25 + t * L * f + nn * (lift * (.55 + .7 * f) - L * .55 * f * f * .42) + curl; ww = w * (1 - .25 * f); row.append((bm.verts.new(pt - s_ * ww), bm.verts.new(pt + s_ * ww), f))
        for a, b in row and [(v, x) for v, _, x in row] + [(v, x) for _, v, x in row]: a[dl][hi] = 1.
        c0 = rng.choice((0, .25, .5, .75))
        for (a, b, f), (c, e, g) in zip(row, row[1:]):
            fc = bm.faces.new((a, b, e, c)); fc.material_index = mi; fc.smooth = True
            for l, (x, y) in zip(fc.loops, ((0, f), (1, f), (1, g), (0, g))): l[ul].uv = (c0 + .01 + x * .23, .01 + y * .98)
    d.materials.append(bpy.data.materials.new('x_strand')); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(d); bm.free(); return n

def strand_image(rgb, n=512):
    """毛束の絵：根元は密、先はばらける。4種類を横に並べる。"""
    rng = np.random.default_rng(4); a = np.zeros((n, n), np.float32); c = np.zeros((n, n), np.float32); y = np.arange(n) / n; w = n // 4
    for k in range(4):
        tipx = rng.uniform(.35, .65) * w
        for _ in range(22):
            x0 = rng.uniform(.08, .92) * w; end = rng.uniform(.66, 1.0) if _ else 1.; tone = rng.uniform(.62, 1.5); half = rng.uniform(1.6, 3.2); wob = rng.uniform(-1, 1) * w * .05
            xs = x0 + (tipx - x0) * (y ** 1.5) * .92 + wob * np.sin(y * 5)
            for j in range(n):
                if y[j] > end: break
                h = half * min(1, (end - y[j]) * 2.6) * min(1, .35 + y[j] * 5); i0 = int(max(0, xs[j] - 5)); i1 = int(min(w - 1, xs[j] + 5)); i = np.arange(i0, i1 + 1); v = np.clip(h + .5 - np.abs(i - xs[j]), 0, 1); m = v > a[j, k * w + i] * .8
                c[j, k * w + i] = np.where(m, tone, c[j, k * w + i]); a[j, k * w + i] = np.maximum(a[j, k * w + i], v)
    px = np.zeros((n, n, 4), np.float32); px[..., :3] = np.clip(np.where(c > 0, c, 1.)[..., None] * np.array(rgb), .01, 1); px[..., 3] = a; return px

def soft_normals(o, J, idx):
    """髪の板の法線を頭の丸みに沿わせる。板ごとに光が途切れず、1つの髪の塊として見える。"""
    d = o.data; d.shade_smooth(); N0 = [(0., 0., 0.)] * len(d.loops); c = (Vector(J['LEye']) + Vector(J['REye'])) / 2 + Vector((0, .085, .012)); hit = False; at = d.attributes.get('card'); cards = np.zeros(len(d.polygons), np.int32)
    if at: at.data.foreach_get('value', cards)
    for p in d.polygons:
        if p.material_index == idx and cards[p.index]:
            for l in p.loop_indices: v = d.vertices[d.loops[l].vertex_index].co - c; N0[l] = tuple(Vector((v.x, v.y, v.z * .9)).normalized()); hit = True
    if hit: d.normals_split_custom_set(N0)


def coords(me):
    a = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', a); return a.reshape(-1, 3)
def setco(me, c): me.vertices.foreach_set('co', c.ravel()); me.update()
def world_apply(arm, me):
    """縮尺 0.01 と回転を取り除き、メートルで扱えるようにする。"""
    M = me.matrix_world.copy(); me.parent = None; me.matrix_world = M
    for o in bpy.data.objects: o.select_set(False)
    for o in (arm, me):
        o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); o.select_set(False)

def weights(me, pred):
    ids = {g.index for g in me.vertex_groups if pred(g.name)}
    return np.array([sum(g.weight for g in v.groups if g.group in ids) for v in me.data.vertices])

def drop_faces(me, fn):
    bm = bmesh.new(); bm.from_mesh(me.data); uv = bm.loops.layers.uv.active
    names = [s.material.name for s in me.material_slots]
    kill = [f for f in bm.faces if fn(names[f.material_index], f, uv)]
    bmesh.ops.delete(bm, geom=kill, context='FACES'); bm.to_mesh(me.data); bm.free(); return len(kill)

def single_cards(me, J):
    """元の髪は同じ板が表裏で2枚重なっている。内向きの1枚と面積 0 の面を消し、両面表示の1枚にする。"""
    c0 = (Vector(J['LEye']) + Vector(J['REye'])) / 2 + Vector((0, .085, .012)); names = [s.material.name for s in me.material_slots]; bm = bmesh.new(); bm.from_mesh(me.data); g = {}; kill = []
    for f in bm.faces:
        if f.calc_area() < 2e-8: kill.append(f); continue
        if 'opacity' in names[f.material_index]: g.setdefault(tuple(sorted(v.co.to_tuple(4) for v in f.verts)), []).append(f)
    for F in g.values():
        F.sort(key=lambda f: -f.normal.dot(f.calc_center_median() - c0)); kill += F[1:]
    bmesh.ops.delete(bm, geom=kill, context='FACES'); fl = 0; uv = bm.loops.layers.uv.active; flat = 0
    for f in bm.faces:
        if 'opacity' in names[f.material_index] and f.normal.dot(f.calc_center_median() - c0) < 0: f.normal_flip(); fl += 1
        q = [l[uv].uv.copy() for l in f.loops]; a = abs(sum(q[i].cross(q[(i + 1) % len(q)]) for i in range(len(q)))) / 2
        if a < 1.5e-7:                                                       # UV がつぶれた面は接線が定まらず黒くなる
            flat += 1; m = sum(q, Vector((0, 0))) / len(q)
            for i, l in enumerate(f.loops): t = math.tau * i / len(q); l[uv].uv = m + Vector((math.cos(t), math.sin(t))) * .0015
    print('@@ 外向きに直した髪', fl, 'UV がつぶれた面', flat); bm.to_mesh(me.data); bm.free(); return len(kill)

def join(a, b):
    for o in bpy.data.objects: o.select_set(o in (a, b))
    bpy.context.view_layer.objects.active = a; bpy.ops.object.join(); return a

def pose_face(arm, me, moves):
    """顔の骨を動かした形を、そのまま基本の形にする。moves: 骨 -> (世界座標の移動 m, 世界軸の回転 度)"""
    pb = arm.pose.bones
    for b, (t, r) in moves.items():
        b = 'Bip01 ' + b
        if b not in pb: continue
        m = arm.data.bones[b].matrix_local.copy(); p = m.translation.copy()
        R = Matrix.Rotation(math.radians(r[0]), 4, 'X') @ Matrix.Rotation(math.radians(r[1]), 4, 'Y') @ Matrix.Rotation(math.radians(r[2]), 4, 'Z')
        pb[b].matrix = Matrix.Translation(p + Vector(t)) @ R @ Matrix.Translation(-p) @ m
        bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get(); ev = me.evaluated_get(dg); c = coords(ev.data).copy(); setco(me.data, c)
    for b in pb: b.matrix_basis = Matrix()

def dent(c, at, r, d, sel=None):
    """at を中心に半径 r のなだらかな範囲を d だけ動かす。"""
    w = np.exp(-((c - np.array(at)) ** 2).sum(1) / (2 * r * r))
    if sel is not None: w = w * sel
    c += w[:, None] * np.array(d)

def gaunt(arm, me, body, neck, cheek, eyes, seed):
    """痩せた体・こけた頬・落ちくぼんだ目。body は手足と胴を骨の軸へ寄せる割合。"""
    J = {b.name[6:]: np.array(b.head_local) for b in arm.data.bones}; c = coords(me.data); rng = random.Random(seed)
    def slim(a, b, bones, k):
        w = weights(me, lambda n: n in ['Bip01 ' + x for x in bones]); ax = J[b] - J[a]; L = np.linalg.norm(ax); ax /= L
        t = np.clip((c - J[a]) @ ax, 0, L); q = J[a] + t[:, None] * ax; prof = .35 + .65 * np.sin(np.pi * np.clip(t / L, .02, .98)); c[:] = c + (q - c) * (w * k * prof)[:, None]
    for s in 'LR':
        slim(f'{s} UpperArm', f'{s} Forearm', [f'{s} UpperArm'], body * 1.2); slim(f'{s} Forearm', f'{s} Hand', [f'{s} Forearm'], body)
        slim(f'{s} Thigh', f'{s} Calf', [f'{s} Thigh'], body); slim(f'{s} Calf', f'{s} Foot', [f'{s} Calf'], body * .7)
    slim('Spine', 'Spine2', ['Spine', 'Spine1'], body * .9); slim('Neck', 'Head', ['Neck'], neck)
    skin = weights(me, lambda n: n in ('Bip01 Head', 'Bip01 MJaw') or any(f in n for f in FACE) or 'Eye' in n)
    e = J['LEye']; h = J['LMouthCorner']; ck = J['LCheek']; ms = J['LMasseter']
    for sx in (1, -1):
        m = np.array([sx, 1, 1]); k = cheek * rng.uniform(.85, 1.2)
        dent(c, (ck * .35 + ms * .65 + [.004, .012, -.002]) * m, .015, np.array([-.0105, .006, .001]) * k * m, skin)          # 頬
        dent(c, (ck + [.012, .012, .006]) * m, .010, np.array([.0006, -.0008, 0]) * k * m, skin)                                 # 頬骨
        dent(c, (e + [.030, -.002, .020]) * m, .016, np.array([-.005, .002, 0]) * k * m, skin)                                 # こめかみ
        dent(c, e * m, .017, np.array([0, .0045, 0]) * eyes, skin)                                                             # 眼窩
        dent(c, (e + [-.006, -.02, -.012]) * m, .008, np.array([0, .0025, 0]) * eyes, skin)                                    # 目の下
    setco(me.data, c)

def cut_lines(me, planes, arm=None):
    """服の縁になる線で体の面を切り分ける。planes: [(点, 法線, 面を選ぶ関数)]。三角形の並びに左右されず、縁がまっすぐそろう。"""
    bm = bmesh.new(); bm.from_mesh(me.data); names = [s.material.name for s in me.material_slots]
    for co, no, where in planes:
        F = [f for f in bm.faces if 'body' in names[f.material_index] and where(f.calc_center_median())]; bmesh.ops.bisect_plane(bm, geom=F + list({e for f in F for e in f.edges}) + list({v for f in F for v in f.verts}), dist=1e-4, plane_co=co, plane_no=no)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(me.data); bm.free()

def shell(me, pick, off, name, rim=.9, puff=None, hide=None, keep=False):
    """体の面 pick を写して外側へ off ずらし、上に着る服を作る。縁は内側へ折り込む。"""
    bm = bmesh.new(); bm.from_mesh(me.data); bm.normal_update(); bm.verts.ensure_lookup_table()
    faces = [f for f in bm.faces if pick(f)]
    if hide:                                                              # 上の服で完全に隠れる下の面は消す（突き抜けない）。縁から2周りは残す
        S_ = set(faces); edge = {v for f in faces for v in f.verts if any(g not in S_ for g in v.link_faces)}
        for _ in range(1): edge |= {e.other_vert(v) for v in list(edge) for e in v.link_edges}
        gone = [f for f in faces if hide(f.calc_center_median()) and not any(v in edge for v in f.verts)]
    d = bmesh.ops.duplicate(bm, geom=faces); nf = [x for x in d['geom'] if isinstance(x, bmesh.types.BMFace)]
    vs = {v for f in nf for v in f.verts}
    bmesh.ops.remove_doubles(bm, verts=list(vs), dist=.0004); nf = [f for f in nf if f.is_valid]
    bmesh.ops.recalc_face_normals(bm, faces=[]) ; bm.normal_update(); vs = {v for f in nf for v in f.verts}
    n0 = {v: sum((f.normal * f.calc_area() for f in v.link_faces), Vector()).normalized() for v in vs}
    for _ in range(3):                                                    # しわの細かな凹凸をならして、厚い布にする
        n0 = {v: (n0[v] + sum((n0[e.other_vert(v)] for e in v.link_edges if e.other_vert(v) in n0), Vector())).normalized() for v in vs}
    for v in vs: v.co += n0[v] * (off + (puff(v.co) if puff else 0))
    bmesh.ops.smooth_vert(bm, verts=[v for v in vs if not v.is_boundary], factor=.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    ed = [e for e in {e for f in nf for e in f.edges} if e.is_boundary]
    ex = bmesh.ops.extrude_edge_only(bm, edges=ed); ev = [x for x in ex['geom'] if isinstance(x, bmesh.types.BMVert)]
    for v in ev:
        o = next((e.other_vert(v) for e in v.link_edges if e.other_vert(v) in n0), None)
        if o: v.co -= n0[o] * (off * rim + (puff(o.co) if puff else 0))
    mi = len(me.material_slots); nf += [x for x in ex['geom'] if isinstance(x, bmesh.types.BMFace)]
    ul = bm.loops.layers.uv.active
    for f in nf:
        f.material_index = mi
        for l in f.loops: l[ul].uv = l[ul].uv + Vector((3, 0))                # 下の服と画像の場所が重ならないようにする
    n_ = len(nf)
    if hide: bmesh.ops.delete(bm, geom=gone, context='FACES')
    m = bpy.data.materials.new(name); bm.to_mesh(me.data); bm.free(); me.data.materials.append(m); return n_

def reproportion(arm, me, stature, heads, leg=1., arm_=1., shoulder=1., neckL=1., neckR=1., hand=1., foot=1., torso=1., girth=1., crotch=.48):
    """骨の位置と皮膚を同じ式で動かし、体の比率を変える。頭は首の重みでなめらかにつながるので段差は出ない。"""
    from proportions import measure
    B = {b.name: np.array(b.head_local) for b in arm.data.bones}; Tl = {b.name: np.array(b.tail_local) for b in arm.data.bones}; q = lambda n: 'Bip01 ' + n; par = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
    for s_ in 'LR': par[q(f'{s_} Clavicle')] = q('Spine2'); par[q(f'{s_} Thigh')] = q('Pelvis')
    def solve(h):
        S = {}
        def ax(a, b, kl, kr): d = B[q(b)] - B[q(a)]; d = d / np.linalg.norm(d); D = np.outer(d, d); return kl * D + kr * (np.eye(3) - D)
        for n in B: S[n] = np.eye(3)
        for a, b in (('Spine', 'Spine1'), ('Spine1', 'Spine2'), ('Spine2', 'Neck')): S[q(a)] = ax(a, b, torso, girth)
        S[q('Pelvis')] = np.diag([girth, girth, 1.]); S[q('Neck')] = ax('Neck', 'Head', neckL, neckR)
        for s_ in 'LR':
            S[q(f'{s_} Clavicle')] = ax(f'{s_} Clavicle', f'{s_} UpperArm', shoulder, 1.); S[q(f'{s_} UpperArm')] = ax(f'{s_} UpperArm', f'{s_} Forearm', arm_, girth); S[q(f'{s_} Forearm')] = ax(f'{s_} Forearm', f'{s_} Hand', arm_, 1.); S[q(f'{s_} Thigh')] = ax(f'{s_} Thigh', f'{s_} Calf', leg * 1.045, girth); S[q(f'{s_} Calf')] = ax(f'{s_} Calf', f'{s_} Foot', leg * .945, 1.)
            for n in B:
                if n.startswith(q(f'{s_} Hand')) or n.startswith(q(f'{s_} Finger')): S[n] = np.eye(3) * hand
                if n.startswith(q(f'{s_} Foot')) or n.startswith(q(f'{s_} Toe')): S[n] = np.eye(3) * foot
        X = {}
        def where(n):
            if n in X: return X[n]
            p = par[n]; X[n] = B[n].copy() if p is None else where(p) + S[p] @ (B[n] - B[p]); return X[n]
        for n in B:                                                          # 顔の骨は頭と一体
            p = n
            while p and p != q('Head'): p = par[p]
            if p: S[n] = np.eye(3) * h
        for n in B: where(n)
        return S, X
    c0 = coords(me.data); before = measure(arm, me); gi = {g.index: g.name for g in me.vertex_groups}; W = [[(gi[g.group], g.weight) for g in v.groups if g.weight > 0 and gi[g.group] in B] for v in me.data.vertices]
    def apply(S, X, k):
        c = np.zeros_like(c0)
        for i, w in enumerate(W):
            t = sum(x for _, x in w)
            c[i] = sum((x / t) * (X[n] + S[n] @ (c0[i] - B[n])) for n, x in w) if t > 0 else c0[i]
        z = c[:, 2].min(); return (c - [0, 0, z]) * k, z
    S, X = solve(1.); c, z = apply(S, X, 1.); setco(me.data, c); jz = X[q('Head')][2] - z; top = float(c[:, 2].max()); H0 = measure_top(me, c); a = before['頭']; t = H0 - jz; h = (H0 - t) / (heads * a - t)
    S, X = solve(h); c, z = apply(S, X, 1.); H1 = measure_top(me, c); k = stature / H1; c = c * k
    # ズボンの股の位置を引き上げる：中央に近い所だけ、ひざ〜股〜腰の高さの割り振りを変える
    wl = np.array([sum(x for n, x in w if 'Thigh' in n or 'Calf' in n or n in (q('Pelvis'), q('Spine'))) for w in W]); knee = (X[q('L Calf')][2] - z) * k; hip = (X[q('L Thigh')][2] - z) * k; waist = hip + .13; setco(me.data, c); e = np.array([x.vertices[:] for x in me.data.edges]); a_, b_ = c[e[:, 0]], c[e[:, 1]]; m_ = (a_[:, 0] * b_[:, 0] <= 0) & (wl[e[:, 0]] > .5) & (wl[e[:, 1]] > .5) & (np.abs(a_[:, 0] - b_[:, 0]) > 1e-7); t_ = a_[m_, 0] / (a_[m_, 0] - b_[m_, 0]); zz = a_[m_, 2] + t_ * (b_[m_, 2] - a_[m_, 2]); zz = zz[zz > knee]; zc = float(zz.min()) if len(zz) else hip - .08; zt = crotch * stature
    if zt > zc:
        Z = c[:, 2]; low = np.clip((Z - knee) / (zc - knee), 0, 1); up = np.clip((Z - zc) / (waist - zc), 0, 1); nz = np.where(Z < zc, knee + low ** 1.15 * (zt - knee), zt + up * (waist - zt)); ax_ = np.abs(c[:, 0]); u_ = np.clip((.105 - ax_) / .075, 0, 1); w_ = u_ * u_ * (3 - 2 * u_) * np.clip(wl, 0, 1) * ((Z > knee) & (Z < waist)); c[:, 2] = Z + (nz - Z) * w_
        gap = w_ * ((c[:, 2] < zt - .012) & (c[:, 2] > knee)) * .008; c[:, 0] += np.sign(c[:, 0]) * gap
    setco(me.data, c)
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
    for b in arm.data.edit_bones: b.use_connect = False
    for b in arm.data.edit_bones: n = b.name; ro = b.roll; hd = (X[n] - [0, 0, z]) * k; tl = (X[n] + S[n] @ (Tl[n] - B[n]) - [0, 0, z]) * k; b.head = hd; b.tail = tl; b.roll = ro
    bpy.ops.object.mode_set(mode='OBJECT'); bpy.context.view_layer.update(); return before, measure(arm, me), round(h, 3)

def measure_top(me, c):
    """頭皮の最高点から床までの高さ。髪の板と帽子の厚みは数えない。"""
    names = [s.material.name for s in me.material_slots]; bad = {v for p in me.data.polygons if 'opacity' in names[p.material_index] for v in p.vertices}; ok = np.array([i not in bad for i in range(len(c))]); return float(c[ok, 2].max() - c[:, 2].min())

# ---------- 材質 ----------
class N:
    """節点を短く書くための小道具。"""
    def __init__(s, nt): s.nt = nt; nt.nodes.clear()
    def node(s, t, **k):
        n = s.nt.nodes.new(t)
        for a, v in k.items(): setattr(n, a, v)
        return n
    def put(s, v, sock):
        if isinstance(v, bpy.types.NodeSocket): s.nt.links.new(v, sock)
        elif isinstance(v, (int, float)) and sock.type == 'RGBA': sock.default_value = (v, v, v, 1)
        elif v is not None: sock.default_value = v if not isinstance(v, tuple) or len(v) != 3 or sock.type != 'RGBA' else (*v, 1)
    def m(s, op, a, b=None, c=None):
        n = s.node('ShaderNodeMath', operation=op); [s.put(v, n.inputs[i]) for i, v in enumerate((a, b, c)) if v is not None]; return n.outputs[0]
    def mix(s, f, a, b, mode='MIX'):
        n = s.node('ShaderNodeMix', data_type='RGBA', blend_type=mode); s.put(f, n.inputs[0]); s.put(a, n.inputs[6]); s.put(b, n.inputs[7]); return n.outputs[2]
    def ramp(s, x, a, b, lo=0., hi=1.):
        n = s.node('ShaderNodeMapRange', interpolation_type='SMOOTHSTEP'); [s.put(v, n.inputs[i]) for i, v in enumerate((x, a, b, lo, hi))]; return n.outputs[0]
    def noise(s, scale, det=4, off=0., rough=.55, dist=0.):
        t = s.node('ShaderNodeVectorMath', operation='ADD'); s.put(s.pos, t.inputs[0]); t.inputs[1].default_value = (off, off * .7, off * 1.3)
        n = s.node('ShaderNodeTexNoise'); s.put(t.outputs[0], n.inputs['Vector']); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = det
        n.inputs['Roughness'].default_value = rough; n.inputs['Distortion'].default_value = dist; return n.outputs[0]
    def blob(s, at, r, k=(1, 1, 1)):
        q = s.node('ShaderNodeVectorMath', operation='MULTIPLY'); s.put(s.pos, q.inputs[0]); q.inputs[1].default_value = k
        d = s.node('ShaderNodeVectorMath', operation='DISTANCE'); s.put(q.outputs[0], d.inputs[0]); d.inputs[1].default_value = [a * b for a, b in zip(at, k)]
        return s.ramp(d.outputs['Value'], r * .25, r, 1., 0.)
    def img(s, im, uv='src'):
        u = s.node('ShaderNodeUVMap', uv_map=uv); n = s.node('ShaderNodeTexImage', image=im); s.nt.links.new(u.outputs[0], n.inputs[0]); return n.outputs

def material(mat, spec, J, imgs):
    """元画像の上に、物の座標で汚れ・まだら・水の跡を重ねる。継ぎ目が出ないよう UV ではなく位置で決める。"""
    mat.use_nodes = True; n = N(mat.node_tree); g = n.node('ShaderNodeNewGeometry'); n.pos = g.outputs['Position']
    x = n.node('ShaderNodeSeparateXYZ'); n.nt.links.new(n.pos, x.inputs[0]); Z = x.outputs[2]
    c = n.img(imgs['color']); col, alpha = c[0], c[1]; sk = n.node('ShaderNodeSeparateColor'); n.nt.links.new(n.img(imgs['mask'])[0], sk.inputs[0])
    skin, cloth, gloss = sk.outputs[0], sk.outputs[1], sk.outputs[2]; part = imgs['part']; inf = spec['infected']; o = spec['seed'] * 3.1
    rough = n.m('SUBTRACT', .92, n.m('MULTIPLY', gloss, .75)); height = None
    if part == 'shell':
        w = n.noise(9, 5, o, .6, .4); col = n.mix(n.ramp(w, .35, .7), spec['shell_rgb'][0], spec['shell_rgb'][1]); rough = n.ramp(w, .3, .7, *spec['shell_rough']); cloth = 1.
        if spec['shell_kind'] == 'quilt':
            q = n.m('ABSOLUTE', n.m('SINE', n.m('MULTIPLY', Z, math.pi / .062))); height = n.m('ADD', n.m('MULTIPLY', n.m('POWER', q, .45), .011), n.m('MULTIPLY', n.noise(38, 3, o, .5, 1.), .005))
            col = n.mix(n.ramp(q, .0, .28, .55, 0.), col, (.02, .02, .022), 'MIX')
        elif spec['shell_kind'] == 'strap': height = n.m('MULTIPLY', n.noise(60, 4, o, .6, .6), .0022)
        elif spec['shell_kind'] == 'knit':                                    # うね編み：頭のまわりに縦のうね
            X_, Y_ = x.outputs[0], x.outputs[1]; e_ = J['LEye']; an = n.m('ARCTAN2', X_, n.m('SUBTRACT', Y_, e_[1] + .088)); rib = n.m('ABSOLUTE', n.m('SINE', n.m('MULTIPLY', an, 34.))); st = n.m('SINE', n.m('ADD', n.m('MULTIPLY', Z, math.tau / .0052), n.m('MULTIPLY', rib, 2.)))
            height = n.m('ADD', n.m('ADD', n.m('MULTIPLY', rib, .0036), n.m('MULTIPLY', st, .0005)), n.m('MULTIPLY', n.noise(300, 2, o), .0008)); col = n.mix(n.ramp(rib, .05, .55, .62, 0.), col, (.030, .042, .054)); col = n.mix(n.m('MULTIPLY', n.noise(420, 2, o + 3), .30), col, (.26, .30, .33))
        elif spec['shell_kind'] in ('wool', 'wax'):                           # 上着：前の合わせ、肩と裾の縫い目。毛織りは細かな毛羽、防水は大きい折れじわ
            X_, Y_ = x.outputs[0], x.outputs[1]; wax = spec['shell_kind'] == 'wax'; fr = n.ramp(Y_, -.04, -.02, 1., 0.); aX = n.m('ABSOLUTE', X_); line = lambda v, c, w: n.ramp(n.m('ABSOLUTE', n.m('SUBTRACT', v, c)), w, w * 2.2, 1., 0.); hem_ = J['Pelvis'][2] - (.115 if wax else .085); side_ = J['L UpperArm'][0]
            A_, E_ = J['L UpperArm'], J['L Forearm']; dv = np.array(E_) - np.array(A_); dv = dv / np.linalg.norm(dv); along = n.m('ADD', n.m('MULTIPLY', n.m('SUBTRACT', aX, A_[0]), float(dv[0])), n.m('MULTIPLY', n.m('SUBTRACT', Z, A_[2]), float(dv[2]))); hole = n.m('MULTIPLY', line(along, .006, .0008), n.ramp(Z, A_[2] - .13, A_[2] - .10)); seam = n.m('MAXIMUM', hole, n.m('MULTIPLY', fr, line(aX, .021, .0008) if wax else line(X_, .068, .0009)));  seam = n.m('MAXIMUM', seam, n.m('MULTIPLY', n.ramp(aX, side_ - .02, side_, 1., 0.), n.m('MAXIMUM', line(Z, hem_ + .022, .0007), line(Z, J['Spine2'][2] + .055, .0008) if wax else 0.)))
            if wax: height = n.m('ADD', n.m('ADD', n.m('MULTIPLY', n.noise(5, 3, o, .5, .7), .022), n.m('MULTIPLY', n.noise(17, 3, o + 4, .5, .5), .0045)), n.m('MULTIPLY', seam, -.0030)); col = n.mix(n.m('MULTIPLY', seam, .65), col, (.085, .042, .006)); rough = n.m('ADD', rough, n.m('MULTIPLY', n.noise(30, 4, o + 7), .16))
            else: height = n.m('ADD', n.m('ADD', n.m('MULTIPLY', n.noise(5, 3, o, .5, 1.4), .020), n.m('MULTIPLY', n.noise(420, 3, o + 4, .7), .0012)), n.m('MULTIPLY', seam, -.0028)); col = n.mix(n.m('MULTIPLY', n.noise(520, 2, o + 3, .7), .30), col, (.075, .098, .130)); col = n.mix(n.m('MULTIPLY', seam, .7), col, (.008, .012, .020))
        elif spec['shell_kind'] in ('patch', 'leather', 'twill', 'shoe', 'rubber'): import gear; col, rough, height = gear.surface_nodes(n, spec['shell_kind'], x, spec, J, o, col, rough)
        elif spec['shell_kind'] == 'canvas':                                  # 厚い帆布：ゆるいしわ、前のファスナー、縫い目
            X_ = x.outputs[0]; Y_ = x.outputs[1]; fr = n.ramp(Y_, -.02, .0, 1., 0.); fr = n.m('MULTIPLY', fr, n.ramp(Z, J['Spine2'][2] + .012, J['Spine2'][2] + .016, 1., 0.)); zip_ = n.m('MULTIPLY', fr, n.ramp(n.m('ABSOLUTE', X_), .0045, .0065, 1., 0.)); teeth = n.ramp(n.m('SINE', n.m('MULTIPLY', Z, math.tau / .006)), -.2, .4); col = n.mix(zip_, col, n.mix(teeth, (.02, .018, .015), (.28, .25, .20))); rough = n.mix(zip_, rough, .42)
            sew = n.m('MULTIPLY', n.m('MULTIPLY', fr, n.ramp(n.m('ABSOLUTE', n.m('SUBTRACT', n.m('ABSOLUTE', X_), .017)), .0008, .0018, 1., 0.)), n.ramp(n.m('SINE', n.m('MULTIPLY', Z, math.tau / .008)), .0, .3)); col = n.mix(n.m('MULTIPLY', sew, .7), col, (.40, .34, .24))
            height = n.m('ADD', n.m('ADD', n.m('MULTIPLY', n.noise(8, 3, o, .55, 1.8), .016), n.m('MULTIPLY', n.noise(24, 3, o + 4, .55, 1.2), .005)), n.m('MULTIPLY', zip_, -.003))
        else: height = n.m('ADD', n.m('MULTIPLY', n.noise(7, 3, o, .5, 1.6), .022), n.m('MULTIPLY', n.noise(26, 3, o + 4, .5, 1.), .005))
    dirt = n.noise(5.5, 7, o, .62, .3); fine = n.noise(34, 5, o + 9, .7)
    if inf:
        # 皮膚：大小の斑、指先と目・口のまわりの暗い変色、薄く透ける血管、白い塩のこびり付き
        mot = n.ramp(n.noise(17, 5, o + 2, .6, .5), .47, .66); col = n.mix(n.m('MULTIPLY', n.m('MULTIPLY', skin, mot), .62), col, n.mix(1., col, (.62, .50, .56), 'MULTIPLY'))
        mot2 = n.ramp(n.noise(46, 4, o + 5, .6), .52, .68); col = n.mix(n.m('MULTIPLY', n.m('MULTIPLY', skin, mot2), .42), col, n.mix(1., col, (.70, .72, .58), 'MULTIPLY'))
        v = n.node('ShaderNodeTexVoronoi', feature='DISTANCE_TO_EDGE'); wn = n.node('ShaderNodeTexNoise'); n.nt.links.new(n.pos, wn.inputs['Vector']); wn.inputs['Scale'].default_value = 22
        wv = n.node('ShaderNodeMix', data_type='VECTOR'); wv.inputs[0].default_value = .035; n.nt.links.new(n.pos, wv.inputs[4]); n.nt.links.new(wn.outputs[1], wv.inputs[5]); n.nt.links.new(wv.outputs[1], v.inputs['Vector']); v.inputs['Scale'].default_value = 26
        vein = n.m('MULTIPLY', n.ramp(v.outputs['Distance'], .0, .055, 1., 0.), n.ramp(n.noise(9, 2, o + 11), .47, .60))
        col = n.mix(n.m('MULTIPLY', n.m('MULTIPLY', skin, vein), .26), col, (.105, .10, .155))
        e, mc = J['LEye'], J['MUpperLip']
        for sx in (1, -1): col = n.mix(n.m('MULTIPLY', n.m('MULTIPLY', skin, n.blob((e[0] * sx, e[1] - .014, e[2] - .003), .034)), .78), col, n.mix(1., col, (.34, .22, .26), 'MULTIPLY'))
        col = n.mix(n.m('MULTIPLY', n.m('MULTIPLY', skin, n.blob((mc[0], mc[1], mc[2] - .006), .032)), .62), col, n.mix(1., col, (.42, .33, .42), 'MULTIPLY'))
        sc = n.node('ShaderNodeVectorMath', operation='MULTIPLY'); n.put(n.pos, sc.inputs[0]); sc.inputs[1].default_value = (1, .35, .16); keep_ = n.pos; n.pos = sc.outputs[0]; ck1, ck2 = n.noise(330, 3, o + 21, .6, .8), n.noise(140, 2, o + 25, .5, .5); n.pos = keep_      # 唇に縦に走る細いひび
        lip = n.m('MULTIPLY', n.blob((mc[0], mc[1] - .003, mc[2] - .009), .031, (1, 1, 1.9)), skin); fis = n.m('MULTIPLY', n.m('MAXIMUM', n.ramp(n.m('ABSOLUTE', n.m('SUBTRACT', ck1, .5)), .0, .035, 1., 0.), n.ramp(n.m('ABSOLUTE', n.m('SUBTRACT', ck2, .5)), .0, .018, 1., 0.)), lip)
        col = n.mix(n.m('MULTIPLY', lip, .35), col, n.mix(1., col, (.80, .66, .66), 'MULTIPLY')); col = n.mix(n.m('MULTIPLY', fis, .60), col, (.075, .032, .032)); crust = lip; h0 = n.m('MULTIPLY', fis, -.0009); height = n.m('ADD', height, h0) if height is not None else h0
        for s_ in 'LR':
            for f in ('Finger1', 'Finger2', 'Finger3', 'Finger4', 'Finger0'): p = J[f'{s_} {f}2']; col = n.mix(n.m('MULTIPLY', n.blob(tuple(p), .042), .72), col, n.mix(1., col, (.22, .17, .18), 'MULTIPLY'))
        # 擦り切れ：布が破れて下の肌がのぞく所。縁はほつれて暗い
        for (p, r) in spec.get('rips', ()):
            f_ = n.m('SUBTRACT', n.blob(p, r, (.7, .7, 2.3)), n.m('MULTIPLY', n.noise(24, 6, o + 31, .75, .6), 1.08)); hole = n.m('MULTIPLY', n.ramp(f_, .03, .05), cloth); edge = n.m('MULTIPLY', n.ramp(f_, -.09, .025), cloth)
            pale_ = n.mix(.6, col, (.42, .40, .35)); fray = n.ramp(n.noise(190, 2, o + 3), .42, .60); under = n.m('MULTIPLY', n.ramp(f_, .06, .28), 1.)
            col = n.mix(n.m('MULTIPLY', edge, .8), col, n.mix(fray, n.mix(1., col, (.35, .31, .28), 'MULTIPLY'), pale_))                         # ほつれて白けた縁
            wz = n.m('ADD', Z, n.m('MULTIPLY', n.noise(40, 2, o + 8), .012)); weft = n.m('MULTIPLY', n.ramp(n.m('SINE', n.m('MULTIPLY', wz, math.tau / .0085)), .55, .85), n.ramp(n.noise(21, 2, o + 17), .46, .58))   # 残った横糸
            col = n.mix(hole, col, n.mix(n.m('MULTIPLY', weft, .75), n.mix(under, (.010, .008, .008), (.135, .115, .10)), pale_))                      # 奥は影、中央だけ肌がのぞく
            h_ = n.m('MULTIPLY', n.m('SUBTRACT', hole, n.m('MULTIPLY', n.m('MULTIPLY', hole, weft), .7)), -.006); height = n.m('ADD', height, h_) if height is not None else h_
    k = spec['grime']
    # 布の汚れ：全体のくすみ、裾の泥、ひざ・腹・袖の濃い汚れ、水に浸かった線
    d1 = n.m('MULTIPLY', n.ramp(dirt, .40, .70), k); col = n.mix(n.m('MULTIPLY', d1, n.m('ADD', n.m('MULTIPLY', cloth, .72), n.m('MULTIPLY', skin, .32))), col, n.mix(1., col, (.36, .30, .22), 'MULTIPLY'))
    mud = n.m('MULTIPLY', n.ramp(n.m('ADD', Z, n.m('MULTIPLY', dirt, -.55)), -.22, .16, 1., 0.), min(1., k * 1.15)); col = n.mix(n.m('MULTIPLY', mud, .82), col, n.mix(fine, (.045, .035, .024), (.10, .082, .058)))
    if inf:
        zl = n.m('ADD', Z, n.m('MULTIPLY', n.noise(6, 3, o + 40), .22)); L = spec['tide'] + .11
        wet = n.m('MULTIPLY', n.ramp(zl, L - .012, L, 1., 0.), cloth); col = n.mix(n.m('MULTIPLY', wet, .46), col, n.mix(1., col, (.40, .38, .33), 'MULTIPLY'))
        salt = n.m('MULTIPLY', n.m('MULTIPLY', n.ramp(n.m('ABSOLUTE', n.m('SUBTRACT', zl, L + .008)), .001, .012, 1., 0.), n.ramp(fine, .42, .62)), cloth); col = n.mix(n.m('MULTIPLY', salt, .16), col, (.42, .40, .35))
    e, mc, ns = J['LEye'], J['MUpperLip'], J['MNose']; thin = .22
    if part == 'head':
        oil = n.m('MAXIMUM', n.blob((0, ns[1], ns[2] + .002), .035), n.m('MULTIPLY', n.blob((0, e[1] - .02, e[2] + .045), .07), .75)); sk_r = n.m('SUBTRACT', .60, n.m('MULTIPLY', oil, .15)); sk_r = n.m('ADD', sk_r, n.m('MULTIPLY', n.m('SUBTRACT', fine, .5), .22))
        lipw = n.m('MULTIPLY', n.blob((mc[0], mc[1] - .003, mc[2] - .008), .026, (1, 1, 1.6)), .26 if not inf else .16); sk_r = n.m('SUBTRACT', sk_r, lipw)
        for sx in (1, -1): sk_r = n.m('SUBTRACT', sk_r, n.m('MULTIPLY', n.blob((e[0] * sx, e[1] - .016, e[2]), .021, (1, 1, 1.5)), .24))                 # まぶたの縁の湿り
        if inf: sk_r = n.m('SUBTRACT', sk_r, n.m('MULTIPLY', n.ramp(n.noise(75, 4, o + 61, .7), .54, .66), .17)); sk_r = n.m('ADD', sk_r, n.m('MULTIPLY', crust, .20))   # 冷や汗と乾いた塩
        rough = n.mix(skin, rough, sk_r)
        ear = J['Head']; thin = n.m('MAXIMUM', .22, n.m('MULTIPLY', n.blob((0, ns[1] - .004, ns[2] - .004), .022), .75))
        for sx in (1, -1): thin = n.m('MAXIMUM', thin, n.blob((.088 * sx, e[1] + .085, e[2] - .020), .040))
        if not inf:                                                           # 生きた肌の赤み：頬・鼻・耳・まぶた
            red = n.m('MULTIPLY', n.blob((0, ns[1], ns[2]), .034), .55)
            for sx in (1, -1): red = n.m('MAXIMUM', red, n.m('MULTIPLY', n.blob((J['LCheek'][0] * sx * 1.12, J['LCheek'][1] + .006, J['LCheek'][2] - .004), .036), n.ramp(n.noise(40, 4, o + 66), .30, .65))); red = n.m('MAXIMUM', red, n.m('MULTIPLY', n.blob((.088 * sx, e[1] + .085, e[2] - .02), .045), .7))
            col = n.mix(n.m('MULTIPLY', n.m('MULTIPLY', red, skin), .5), col, n.mix(1., col, (1.10, .72, .68), 'MULTIPLY'))
    elif part == 'body': rough = n.mix(skin, rough, n.m('ADD', .56, n.m('MULTIPLY', n.m('SUBTRACT', fine, .5), .25)))
    rough = n.m('MINIMUM', n.m('ADD', rough, n.m('MULTIPLY', n.m('ADD', d1, mud), .18)), 1.)
    b = n.node('ShaderNodeBsdfPrincipled'); n.put(rough, b.inputs['Roughness']); n.put(col, b.inputs[0])
    nrm = None
    if imgs.get('normal') and part != 'shell': k_ = n.node('ShaderNodeNormalMap', uv_map='src'); n.nt.links.new(n.img(imgs['normal'])[0], k_.inputs[1]); nrm = k_.outputs[0]; k_.inputs[0].default_value = 1.1
    if height is not None:
        bp = n.node('ShaderNodeBump'); n.put(height, bp.inputs['Height']); bp.inputs['Distance'].default_value = 1.; bp.inputs['Strength'].default_value = .8
        if nrm: n.nt.links.new(nrm, bp.inputs['Normal'])
        nrm = bp.outputs[0]
    if nrm: n.nt.links.new(nrm, b.inputs['Normal'])
    em = n.node('ShaderNodeEmission'); out = n.node('ShaderNodeOutputMaterial'); n.nt.links.new(b.outputs[0], out.inputs[0])
    A = alpha if part in ('opacity', 'strand') else None
    if (spec.get('hem') and part == 'body') or (spec.get('shell_hem') and part == 'shell'):                                   # 裾：縦の織り目に沿って長さのそろわない裂け目
        z0, z1 = (spec['hem'] if part == 'body' else spec['shell_hem'])[:2]; hm = n.img(imgs['hem'])[0] if part == 'body' else 1.; sv = n.node('ShaderNodeVectorMath', operation='MULTIPLY'); n.put(n.pos, sv.inputs[0]); sv.inputs[1].default_value = (1, 1, .10); keep = n.pos
        n.pos = sv.outputs[0]; big, thin = n.noise(13, 2, o + 51, .5), n.noise(150, 2, o + 57, .6); n.pos = keep
        t = n.m('ADD', n.m('MULTIPLY', n.ramp(big, .40, .72), (z1 - z0) * .85), n.m('MULTIPLY', thin, .030)); up = n.m('SUBTRACT', n.m('SUBTRACT', Z, z0), t); A = n.m('MAXIMUM', n.ramp(up, -.002, .002), n.m('SUBTRACT', 1., hm))
        band = n.m('MULTIPLY', n.ramp(up, .0, .028, 1., 0.), n.m('MULTIPLY', hm, n.ramp(Z, z1 + .02, z1 + .05, 1., 0.))); col = n.mix(n.m('MULTIPLY', band, .6), col, n.mix(n.ramp(thin, .42, .58), n.mix(1., col, (.32, .27, .22), 'MULTIPLY'), n.mix(.35, col, (.40, .37, .31))))
        n.put(col, b.inputs[0])
    return dict(skin=skin if part in ('head', 'body') else 0., thin=n.m('MULTIPLY', thin, skin) if part in ('head', 'body') else 0., hair=1. if part in ('opacity', 'strand') else 0., n=n, bsdf=b, em=em, out=out, color=col, rough=rough, alpha=A if A is not None else 1.)

# ---------- UV と焼き込み ----------
def sp_face(sp): return sp.get('face_v', .33)

def pack(me, head_w, spec):
    d = me.data; print('@@ UV', [u.name for u in d.uv_layers]); d.uv_layers.new(name='atlas'); d.update(); src, at = d.uv_layers['src'], d.uv_layers['atlas']; d.uv_layers.active = at; at.active_render = True
    names = [s.material.name for s in me.material_slots]; uv = np.empty(len(d.loops) * 2); src.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    hand = weights(me, lambda n: 'Hand' in n or 'Finger' in n); face = weights(me, lambda n: any(f in n for f in FACE) or 'Eye' in n or 'Jaw' in n)
    ew = weights(me, lambda n: n in ('Bip01 LEye', 'Bip01 REye')); flat = set(); ref = {}; skip = set(); vc = coords(d); isl = mesh_utils.mesh_linked_uv_islands(d)
    for I in isl:
        a3 = a2 = 0; ls = []; hw = fw = nv = 0
        for fi in I:
            p = d.polygons[fi]; a3 += p.area; L = list(p.loop_indices); ls += L; q = uv[L]; a2 += abs(sum(q[i][0] * q[(i + 1) % len(q)][1] - q[(i + 1) % len(q)][0] * q[i][1] for i in range(len(q)))) / 2
            for v in p.vertices: hw += hand[v]; fw += face[v]; nv += 1
        mat = names[d.polygons[I[0]].material_index]; w = 1.
        if 'head' in mat: w = head_w if len(I) > 300 else 1.15 if nv and fw / nv > .5 else .8
        elif 'opacity' in mat: w = 1.05
        if 'head' in mat and nv and ew[[v for fi in I for v in d.polygons[fi].vertices]].mean() > .5: w = 3.0      # 眼球
        elif 'strand' in mat: w = 1.6
        elif hw / nv > .5: w = 1.3
        if 'strand' in mat:
            k = int(uv[ls][:, 0].mean() * 4)
            if k in ref: skip.update(I); continue
            ref[k] = I; uv[ls] = (uv[ls] - uv[ls].mean(0)) * .24 * np.array([2.6, 1.]) + .5; continue
        s = w * math.sqrt(max(a3, 1e-9) / max(a2, 1e-9)); s = min(s, 6.)
        if a2 < 2e-6: s = .01; flat.update(ls)
        q = uv[ls]
        if 'head' in mat and len(I) > 300:                                    # 顔の中央へ画素を寄せる（後頭部と首は控えめ）
            fc = np.array([.5, 1 - sp_face(spec)]); v_ = q - fc; r_ = np.linalg.norm(v_, axis=1, keepdims=True); q = fc + v_ * (1 + .95 * np.exp(-(r_ / .23) ** 2))
        uv[ls] = (q - q.mean(0)) * s * .5 + .5
    import uvpack
    L_ = []
    for I in isl:
        if I[0] in skip: continue
        ls = [l for f in I for l in d.polygons[f].loop_indices]; at_ = {l: i for i, l in enumerate(ls)}; T_ = [[at_[list(d.polygons[f].loop_indices)[k]] for k in (0, i, i + 1)] for f in I for i in range(1, len(d.polygons[f].loop_indices) - 1)]; L_.append((ls, uv[ls].copy(), np.array(T_)))
    for ls, q, t in sorted(L_, key=lambda x: -np.ptp(x[1], 0).max())[:5]: print('@@ 大きい部品', np.ptp(q, 0).round(3), len(t), names[d.polygons[next(p.index for p in d.polygons if ls[0] in p.loop_indices)].material_index])
    P_, use, sc_ = uvpack.pack(L_)
    if os.environ.get('PACKONLY') and sc_: print('@@ 倍率', sc_)
    for (ls, _, _), q in zip(L_, P_): uv[ls] = q
    print('@@ 画像の使用率（置いた後の画素）', round(use, 3), '部品', len(L_)); d.uv_layers['atlas'].data.foreach_set('uv', uv.ravel()); d.update()
    src, at = d.uv_layers['src'], d.uv_layers['atlas']; uv_ = np.empty(len(d.loops) * 2); at.data.foreach_get('uv', uv_); uv_ = uv_.reshape(-1, 2); by = {}
    for l in d.loops:
        if l.index not in flat: by.setdefault(l.vertex_index, l.index)
    if ref:                                                                   # 残りの毛束は、基準の4本と同じ場所へ正確に重ねる
        so = np.empty(len(d.loops) * 2); src.data.foreach_get('uv', so); so = so.reshape(-1, 2); A = {}
        for k, I in ref.items(): L = [l for f in I for l in d.polygons[f].loop_indices]; A[k] = np.linalg.lstsq(np.c_[so[L], np.ones(len(L))], uv_[L], rcond=None)[0]
        for p in d.polygons:
            if 'strand' in names[p.material_index]: L = list(p.loop_indices); uv_[L] = np.c_[so[L], np.ones(len(L))] @ A[int(so[L][:, 0].mean() * 4)]
    for l in flat:
        k = by.get(d.loops[l].vertex_index)
        if k is not None: uv_[l] = uv_[k]
    at.data.foreach_set('uv', uv_.ravel()); print('@@ つぶれた UV の角', len(flat)); return uv_

def gpu(s):
    try:
        p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'METAL'; p.get_devices()
        for d in p.devices: d.use = d.type == 'METAL'
        s.cycles.device = 'GPU'
    except Exception as e: print('@@ GPU を使わない', e)

def bake(me, mats, name, kinds=('color', 'alpha', 'rough', 'normal', 'ao')):
    if os.environ.get('SHAPE'): return {k: np.full((SIZE, SIZE, 3), {'color': .16, 'alpha': 1., 'rough': .8, 'ao': 1., 'skin': 0., 'thin': 0., 'hair': 0.}.get(k, .5), np.float32) if k != 'normal' else np.dstack([np.full((SIZE, SIZE), v, np.float32) for v in (.5, .5, 1.)]) for k in kinds}       # 形だけを見る時は焼かない
    s = bpy.context.scene; s.render.engine = 'CYCLES'; gpu(s); s.cycles.use_denoising = False; s.render.bake.margin = 8; s.render.bake.use_selected_to_active = False
    [o.select_set(o == me) for o in bpy.data.objects]; bpy.context.view_layer.objects.active = me; res = {}
    for k in kinds:
        im = bpy.data.images.new(f'{name}_{k}', SIZE, SIZE, alpha=False, float_buffer=True); im.colorspace_settings.name = 'Non-Color'
        for M in mats.values():
            n = M['n']; t = n.node('ShaderNodeTexImage', image=im); u = n.node('ShaderNodeUVMap', uv_map='atlas'); n.nt.links.new(u.outputs[0], t.inputs[0]); n.nt.nodes.active = t; [setattr(z, 'select', z == t) for z in n.nt.nodes]
            if k in ('normal', 'ao'): n.nt.links.new(M['bsdf'].outputs[0], M['out'].inputs[0])
            else:
                for l in list(M['em'].inputs[0].links): n.nt.links.remove(l)
                v = M[k]
                if isinstance(v, bpy.types.NodeSocket): n.nt.links.new(v, M['em'].inputs[0])
                else: M['em'].inputs[0].default_value = (v, v, v, 1)
                n.nt.links.new(M['em'].outputs[0], M['out'].inputs[0])
        s.cycles.samples = 32 if k == 'ao' else 8 if k in ('color', 'normal', 'alpha') else 2
        if s.world is None: s.world = bpy.data.worlds.new('w')
        s.world.light_settings.distance = .35
        bpy.ops.object.bake(type={'normal': 'NORMAL', 'ao': 'AO'}.get(k, 'EMIT'), margin=8, use_clear=True, **({'normal_space': 'TANGENT'} if k == 'normal' else {}))
        a = np.empty(SIZE * SIZE * 4, np.float32); im.pixels.foreach_get(a); res[k] = a.reshape(SIZE, SIZE, 4)[..., :3].copy(); bpy.data.images.remove(im)
    return res

def srgb(x): x = np.clip(x, 0, 1); return np.where(x < .0031308, x * 12.92, 1.055 * np.power(x, 1 / 2.4) - .055)
def save(px, path, data=False):
    im = bpy.data.images.new('o', px.shape[1], px.shape[0], alpha=px.shape[2] == 4, float_buffer=False)
    if data: im.colorspace_settings.name = 'Non-Color'
    if px.shape[2] == 3: px = np.dstack([px, np.ones(px.shape[:2], np.float32)])
    im.pixels.foreach_set(np.clip(px, 0, 1).astype(np.float32).ravel()); im.filepath_raw = path; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)

# ---------- 骨 ----------
def soften(me, rounds=5):
    """わきと股の重みをなだらかにする。腕を上げた時・脚を開いた時に、境いの三角形だけが伸びるのを防ぐ。"""
    gi = {g.index: g.name for g in me.vertex_groups}; V = me.data.vertices; W = [{gi[g.group]: g.weight for g in v.groups if g.weight > 0} for v in V]; nb = [[] for _ in V]
    for e in me.data.edges: a, b = e.vertices; nb[a].append(b); nb[b].append(a)
    T, A = ('Spine', 'Clavicle', 'Pelvis'), ('UpperArm', 'Thigh'); near = {i for i, w in enumerate(W) if any(any(k in n for k in T) for n in w) and any(any(k in n for k in A) for n in w)}
    for _ in range(2): near |= {j for i in near for j in nb[i]}
    near = [i for i in near if not any(any(k in n for k in ('Head', 'Neck', 'Jaw', 'Eye', 'Calf', 'Forearm', 'Hand')) and x > .05 for n, x in W[i].items())]
    for _ in range(rounds):
        N = {}
        for i in near:
            w = {n: x * .5 for n, x in W[i].items()}
            for j in nb[i]:
                for n, x in W[j].items(): w[n] = w.get(n, 0) + .5 * x / len(nb[i])
            N[i] = w
        for i, w in N.items(): W[i] = w
    for i in near:
        t = sorted(W[i].items(), key=lambda q: -q[1])[:4]; s_ = sum(x for _, x in t)
        for g in list(V[i].groups): me.vertex_groups[g.group].remove([i])
        for n, x in t: me.vertex_groups[n].add([i], x / s_, 'REPLACE')
    return len(near)

def tidy_rig(arm, me):
    """表情の細かい骨を頭へまとめ、脚と鎖骨の親を直し、1頂点4本までにして、持ち物の取り付け点を足す。"""
    gi = {g.name: g for g in me.vertex_groups}; drop = [b.name for b in arm.data.bones if any(f in b.name for f in FACE)]
    for b in drop:
        if b not in gi: continue
        to = 'Bip01 MJaw' if any(k in b for k in ('BottomLip', 'MouthBottom', 'Tongue')) else 'Bip01 Head'
        t = gi.get(to) or me.vertex_groups.new(name=to); gi[to] = t; idx = gi[b].index
        for v in me.data.vertices:
            for g in v.groups:
                if g.group == idx and g.weight > 0: t.add([v.index], g.weight, 'ADD')
        me.vertex_groups.remove(gi[b])
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
    for b in drop: eb.remove(eb[b])
    for s in 'LR':
        eb[f'Bip01 {s} Thigh'].parent = eb['Bip01 Pelvis']; eb[f'Bip01 {s} Clavicle'].parent = eb['Bip01 Spine2']
        h = eb[f'Bip01 {s} Hand']; f2, f4 = eb[f'Bip01 {s} Finger1'].head, eb[f'Bip01 {s} Finger4'].head
        k = eb.new(f'Socket_{s}Hand'); k.parent = h; grip(k, h.head, f2, f4, eb[f'Bip01 {s} Finger2'].head, s)
    k = eb.new('Socket_Back'); k.parent = eb['Bip01 Spine2']; p = eb['Bip01 Spine2'].head; k.head = p + Vector((0, .14, .02)); k.tail = k.head + Vector((0, 0, .1)); k.roll = 0
    for b in eb: b.use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.context.view_layer.objects.active = me; [o.select_set(o == me) for o in bpy.data.objects]
    at = me.data.attributes.get('card'); hv = {v for p in me.data.polygons if at.data[p.index].value for v in p.vertices}; hv -= {v for p in me.data.polygons if not at.data[p.index].value for v in p.vertices}
    for g in me.vertex_groups: g.remove(list(hv))
    (me.vertex_groups.get('Bip01 Head')).add(list(hv), 1., 'REPLACE')
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4); bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)

def grip(k, hand, f1, f4, f2, side):
    """握った棒の軸：手のひらの中心を通り、小指側から人差し指側へ向く。骨の Y が棒の先、Z が手の甲から手のひらへ向く向き。"""
    ax = (f1 - f4).normalized(); fwd = ((f1 + f4) / 2 - hand).normalized(); palm = ax.cross(fwd).normalized() * (1 if side == 'L' else -1)
    if palm.x * (1 if side == 'L' else -1) > 0: palm = -palm            # 手のひらは体の内側を向く
    k.head = hand + ((f1 + f4) / 2 - hand) * .93 + palm * .032; k.tail = k.head + ax * .08; k.align_roll(palm)

# ---------- LOD ----------
def lod(me, name, target, near, J):
    """中・遠は面を減らす。遠用は毛束を捨て、体と顔を1枚にまとめた小さな画像を使う。"""
    o = me.copy(); o.data = me.data.copy(); o.name = o.data.name = name; bpy.context.scene.collection.objects.link(o); mid = name.endswith('LOD1')
    if not near or mid:
        rng = random.Random(1); bm = bmesh.new(); bm.from_mesh(o.data); at = bm.faces.layers.int['card']; bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[at] and (not near or f.calc_area() < 5.5e-5)], context='FACES'); bm.to_mesh(o.data); bm.free()
    t = tri(o)
    if t > target * 1.02:
        g = o.vertex_groups.new(name='_keep'); w = np.clip(weights(o, lambda n: n in ('Bip01 Head', 'Bip01 MJaw') or 'Eye' in n), 0, 1); c = coords(o.data); fr = np.exp(-((c - (np.array(J['MNose']) + [0, 0, .005])) ** 2).sum(1) / (2 * .045 ** 2))      # 目・鼻・口を守る
        for i, x in enumerate(w): g.add([i], 1 - ((.24 if mid else .45) * float(x) + .5 * float(fr[i] * x)), 'REPLACE')
        m = o.modifiers.new('d', 'DECIMATE'); m.vertex_group = '_keep'; m.vertex_group_factor = 1.; m.use_collapse_triangulate = True; lo, hi_ = 0., 1.
        for _ in range(9):
            m.ratio = (lo + hi_) / 2; ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); k = sum(len(p.vertices) - 2 for p in ev.data.polygons)
            if k > target: hi_ = m.ratio
            else: lo = m.ratio
        m.ratio = lo
        with bpy.context.temp_override(object=o, active_object=o): bpy.ops.object.modifier_move_to_index(modifier='d', index=0); bpy.ops.object.modifier_apply(modifier='d')
        o.vertex_groups.remove(o.vertex_groups['_keep'])
    if not near:
        d = o.data; uv = d.uv_layers[0].data
        for p in d.polygons:
            for l in p.loop_indices: u = uv[l].uv; uv[l].uv = (u[0] * .5 + (.5 if p.material_index else 0), u[1])
        d.materials.clear(); d.materials.append(bpy.data.materials.new(name[:-5] + '_Far')); d.polygons.foreach_set('material_index', np.zeros(len(d.polygons), np.int32))
    import fix_weights; fix_weights.tidy(o); soft_normals(o, J, 1 if near else -1); return o

from specs import SPECS

def build(name):
    sp = SPECS[name]; reset(); random.seed(sp['seed']); arm, me = import_avatar(sp['body']); world_apply(arm, me)
    drop = sp.get('drop', ())
    if drop: drop_faces(me, lambda mn, f, uv: mn.split('_')[-1] in drop)
    origin = {s.material.name: sp['body'] for s in me.material_slots}
    if sp.get('head'):                                                       # 別の人物の顔へ替える
        a2, m2 = import_avatar(sp['head']); world_apply(a2, m2)
        origin.update({s.material.name: sp['head'] for s in m2.material_slots if 'body' not in s.material.name})
        delta = arm.data.bones['Bip01 Head'].head_local - a2.data.bones['Bip01 Head'].head_local; print('@@ 首の差', tuple(round(x, 4) for x in delta))
        drop_faces(me, lambda mn, f, uv: 'body' not in mn); drop_faces(m2, lambda mn, f, uv: 'body' in mn); c = coords(m2.data) + np.array(delta); setco(m2.data, c)
        me.data.uv_layers.active.name = m2.data.uv_layers.active.name = 'src'
        for m in list(m2.modifiers): m2.modifiers.remove(m)
        join(me, m2); bpy.data.objects.remove(a2)
    me.data.uv_layers.active.name = 'src'; [me.data.uv_layers.remove(me.data.uv_layers[n]) for n in [u.name for u in me.data.uv_layers] if n != 'src']      # UV が複数ある素材は1組だけ残す
    island_masks(me, sp['hem'][2] if sp.get('hem') else None)
    if sp.get('body_plan'):
        zs = [me.data.vertices[v].co.z for p in me.data.polygons if me.data.attributes['hem'].data[p.index].value for v in p.vertices]
        rp = reproportion(arm, me, **sp['body_plan']); print('@@ 比率 前', rp[0]); print('@@ 比率 後', rp[1], '頭の倍率', rp[2])
        import json; os.makedirs(f'{ROOT}/Tools/characters/work', exist_ok=True); json.dump(rp[:2], open(f'{ROOT}/Tools/characters/work/{name}_prop.json', 'w'), ensure_ascii=False)
        if zs: z2 = [me.data.vertices[v].co.z for p in me.data.polygons if me.data.attributes['hem'].data[p.index].value for v in p.vertices]; dz = min(z2) - min(zs); sp = dict(sp, hem=(sp['hem'][0] + dz, sp['hem'][1] + dz, sp['hem'][2]))
    if sp.get('cut'): print('@@ 削った面', drop_faces(me, sp['cut']))
    J = {b.name[6:]: tuple(b.head_local) for b in arm.data.bones}
    print('@@ 重複した髪の面', single_cards(me, J))
    pr = pairs(me)
    if sp.get('face'): pose_face(arm, me, sp['face'])
    if sp.get('gaunt'): gaunt(arm, me, *sp['gaunt'], sp['seed'])
    if sp.get('shape'): c = coords(me.data); sp['shape'](c, me, J, weights); setco(me.data, c)
    print('@@ 重なった頂点の離れ 口/全体 mm（閉じる前）', weld_gap(me, pr, J), '（後）', weld_gap(me, pr, J))
    if sp.get('shell'): print('@@ 重ね着の面', sp['shell'](me, J, shell, weights))
    Wr = None
    if sp.get('wear_items'): import outfit; Wr = outfit.make(me, J, sys.modules[__name__], sp['wear_items'])
    WS = list(Wr.items()) if Wr else []
    # 画像の準備（顔→髪の順。髪の色を顔側に合わせる）
    ims = {}; HM_ = {}
    for mt in sorted([s.material for s in me.material_slots], key=lambda m: 'opacity' in m.name):
        part = 'shell' if mt.name == 'shell' else mt.name.split('_')[-1].split('.')[0]; av = origin.get(mt.name, sp['body']); im = {'part': part}
        if part == 'shell': px = np.full((8, 8, 4), .5, np.float32); mk = np.zeros((8, 8, 4), np.float32); mk[..., 1] = 1
        else:
            px = load(tex(av, part, 'color'), 2048); sx = tex(av, part, 'specular'); mk = np.zeros(px.shape, np.float32); mk[..., 3] = 1
            if part == 'opacity': px = fill_alpha(px)
            mk[..., 2] = np.clip(lum(load(sx, 2048, True)), 0, 1) if sx else .12; im['raw'] = px.copy() if sp.get('variants') and part == 'body' else None; im['rawmk'] = mk.copy() if im['raw'] is not None else None
            sp['paint'](part, px, mk, globals()); f = tex(av, part, 'normal')
            if f:
                nm = load(f, 2048, True); im['normal'] = image(f'{part}_n', nm, True); im['nm'] = nm if part == 'body' else None
                if part == 'body': crease(px, mk, nm, sp['seed'], sp.get('wear', 1.), sp['grime'])
        if sp.get('hem') and part == 'body': h1 = isl(sp['hem'][2], 2048); im['hem'] = image('hem_m', np.dstack([h1, h1, h1, np.ones_like(h1)]), True)
        im['color'] = image(f'{part}_c', px); im['mask'] = image(f'{part}_m', mk, True); im['px'] = px; im['mk'] = mk; ims[mt.name] = im
    import specs; hd = next(v for v in ims.values() if v['part'] == 'head'); hc = specs.HM.get('c', np.array([.12, .08, .06]))
    print('@@ 毛束', strands(me, arm, J, blur(hd['mk'][..., 0], 2), sp.get('strands', 0), sp.get('strand_len', .045), random.Random(sp['seed']), sp.get('hairline', 0)))
    if sp.get('strands') or sp.get('hairline'): px = strand_image(hc * 1.05); mk = np.zeros(px.shape, np.float32); mk[..., 2] = .10; mk[..., 3] = 1; ims['x_strand'] = dict(part='strand', color=image('strand_c', px), mask=image('strand_m', mk, True), px=px, mk=mk)
    print('@@ 輪郭に足した三角形', round_mesh(me, J, sp['lods'][0] - tri(me)), '→', tri(me))
    late = {}
    if Wr: import gear; late = gear.make(me, J, sys.modules[__name__]); WS += list(late.items()); limg = gear.cloth_images(ims, sys.modules[__name__])
    me.data.normals_split_custom_set([(0, 0, 0)] * len(me.data.loops)); me.data.shade_smooth()
    mats = {}
    for mt in [s.material for s in me.material_slots]: mats[mt.name] = material(mt, sp, J, ims[mt.name]); mats[mt.name]['im'] = ims[mt.name]
    names = [s.material.name for s in me.material_slots]; at = me.data.attributes.new('card', 'INT', 'FACE')
    at.data.foreach_set('value', np.array([int(any(k in names[p.material_index] for k in ('opacity', 'strand'))) for p in me.data.polygons], np.int32))
    # 顔と体を分けて、それぞれの画像へ焼く
    def only(o, keep, nm):
        q = o.copy(); q.data = o.data.copy(); q.name = nm; bpy.context.scene.collection.objects.link(q); drop_faces(q, lambda mn, f, uv: not keep(mn)); return q
    ishead = lambda mn: any(k in mn for k in ('head', 'opacity', 'strand')); B = only(me, lambda m: not ishead(m), 'B'); H = only(me, ishead, 'H'); bald = only(me, lambda m: 'head' in m, 'bald'); bpy.data.objects.remove(me)
    d = os.path.join(STAGE, name); os.makedirs(d, exist_ok=True); done = d + '/ready'; os.path.exists(done) and os.remove(done); info = {}; res = {}
    for _, wo in WS:
        wo.data.normals_split_custom_set([(0, 0, 0)] * len(wo.data.loops)); wo.data.shade_smooth()
        for mt in [s.material for s in wo.material_slots]:
            key = mt.name[6:].split('.')[0] if mt.name.startswith('shell_') else None
            if key is None: im = limg[mt.name.split('.')[0]]; mats[mt.name] = material(mt, sp, J, im); mats[mt.name]['im'] = im; continue
            px = np.full((8, 8, 4), .5, np.float32); mk = np.zeros((8, 8, 4), np.float32); mk[..., 1] = 1; im = dict(part='shell', color=image(mt.name + '_c', px), mask=image(mt.name + '_m', mk, True), px=px, mk=mk); mats[mt.name] = material(mt, dict(sp, patches=gear.PATCH.get(key, ()), **outfit.LOOK[key]), J, im); mats[mt.name]['im'] = im
    for tag, o in [('Body', B), ('Head', H)] + WS:
        for q in [B, H, bald] + [w for _, w in WS]: q.hide_render = q != o
        pack(o, 1.75, sp); o.data.uv_layers.active = o.data.uv_layers['atlas']; r = bake(o, mats, f'{name}{tag}', ('color', 'alpha', 'rough', 'normal', 'skin', 'thin') + (('hair',) if tag == 'Head' else ()))
        wear = tag not in ('Body', 'Head'); B.hide_render = wear; H.hide_render = True; bald.hide_render = wear
        if wear:                                                     # 服は1着ずつ陰を焼く（重ねた服の影が、脱いだ後に残らないように）
            ao = 0; o.hide_render = True
            for it in [s.material.name for s in o.material_slots]: q = only(o, lambda m, it=it: m == it, 'w1'); q.hide_render = False; a_ = bake(q, mats, name, ('ao',))['ao'][..., 0]; ao = np.maximum(ao, np.where(a_ > 0, np.maximum(a_, .38), 0)); bpy.data.objects.remove(q)      # ポケットの下などが真っ黒にならない下限
            r['ao'] = np.dstack([ao] * 3)
        elif tag == 'Body':
            r['ao'] = bake(B, mats, name, ('ao',))['ao']; ao = r['ao'][..., 0]
            if sp.get('shell'):                                                # 上に着た布が動いて下の服が見えた時、真っ黒にならないよう、布を外した陰を下限にする
                B.hide_render = True; q = only(B, lambda m: 'shell' not in m, 'b1'); q.hide_render = False; ao = np.maximum(ao, .62 * bake(q, mats, name, ('ao',))['ao'][..., 0]); bpy.data.objects.remove(q); B.hide_render = False; r['ao'] = np.dstack([ao] * 3)
        else:
            bc = only(H, lambda m: 'head' in m, 'baldH'); bc.hide_render = False; bald.hide_render = True; r['ao'] = bake(bc, mats, name, ('ao',))['ao']; bpy.data.objects.remove(bc); hr = r['hair'][..., 0]; ao = r['ao'][..., 0] * (1 - hr) + .8 * hr
        ao = np.clip(ao * 1.12, 0, 1); al = r['alpha'][..., 0]; shade = (.72 + .28 * ao)[..., None]; bad = r['normal'][..., 2] < .5; r['normal'][bad] = (.5, .5, 1.)
        save(np.dstack([srgb(r['color'] * shade), al]), f'{d}/{name}_{tag}_Albedo.png'); save(r['normal'], f'{d}/{name}_{tag}_Normal.png', True)
        save(np.dstack([r['skin'][..., 0], ao, r['thin'][..., 0], 1 - r['rough'][..., 0]]), f'{d}/{name}_{tag}_Mask.png', True); res[tag] = (shade, al, r)
        u = np.empty(len(o.data.loops) * 2); o.data.uv_layers['atlas'].data.foreach_get('uv', u); u = u.reshape(-1, 2); q = []
        for p in o.data.polygons:
            v = u[list(p.loop_indices)]; a2 = abs(np.cross(v[1] - v[0], v[2] - v[0])) / 2 if len(v) == 3 else 0
            if a2 > 1e-8: q.append(math.sqrt(p.area / a2))
        mpu = round(float(np.median(q)), 3)
        if wear and tag != 'Wear': info.setdefault('sheets', []).append(f'{tag}:{mpu}')
        else: info[f'{tag.lower()}MetersPerUv'] = mpu
    far = lambda k: [res[t][k] for t in ('Body', 'Head')]
    def half(a): return (a[0::2, 0::2] + a[1::2, 0::2] + a[0::2, 1::2] + a[1::2, 1::2]) / 4
    def farmap(col): F = np.concatenate([half(half(np.dstack([srgb(c_), 1 - res[t][2]['rough'][..., 0]]))) for t, c_ in col], 1); return F
    save(farmap([(t, res[t][2]['color'] * res[t][0]) for t in ('Body', 'Head')]), f'{d}/{name}_Far_Albedo.png')
    for vn, fn in sp.get('variants', {}).items():                            # 色違い：布だけ染め直して焼く
        for M in mats.values():
            I_ = M['im']
            if I_.get('raw') is None: continue
            px, mk = I_['raw'].copy(), I_['rawmk'].copy(); fn(I_['part'], px, mk, globals()); sp['paint_skin'](px, mk, globals()); crease(px, mk, I_['nm'], sp['seed'], sp.get('wear', 1.), sp['grime']); i_ = I_['color']; i_.pixels.foreach_set(np.clip(px, 0, 1).astype(np.float32).ravel()); i_.update(); i_.pack()
        if 'shell_rgb' in sp: mt = bpy.data.materials['shell']; im = mats['shell']['im']; mats['shell'] = material(mt, dict(sp, shell_rgb=sp['shell_variants'][vn]), J, im); mats['shell']['im'] = im
        for q in (B, H, bald): q.hide_render = q != B
        q = bake(B, mats, name, ('color',)); save(np.dstack([srgb(q['color'] * res['Body'][0]), res['Body'][1]]), f'{d}/{name}_Body_Albedo_{vn}.png'); save(farmap([('Body', q['color'] * res['Body'][0]), ('Head', res['Head'][2]['color'] * res['Head'][0])]), f'{d}/{name}_Far_Albedo_{vn}.png')
    # 素材は体と顔の2つ。面ごとの印を残して1つの形へ戻す
    bpy.data.objects.remove(bald)
    if Wr: ov = outfit.over(Wr['Wear'], Wr['wool_coat'])
    for o, tag in [(B, 'Body'), (H, 'Head')] + [(w, t) for t, w in WS] + ([(ov, 'Wear')] if Wr else []):
        n0 = [s.material.name for s in o.material_slots]; o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get(f'{name}_{tag}') or bpy.data.materials.new(f'{name}_{tag}')); o.data.polygons.foreach_set('material_index', np.zeros(len(o.data.polygons), np.int32)); o.data.uv_layers.remove(o.data.uv_layers['src']); o.data.uv_layers[0].name = 'UVMap'
    me = join(B, H)
    for w in ([w for _, w in WS] + [ov] if Wr else []): me = join(me, w)
    if Wr:                                                                    # 帽子をかぶると、顔のまつ毛と眉以外の髪の板を隠す
        cd = me.data.attributes['card'].data; cv = me.data.attributes['cover'].data; e_ = J['LEye']
        for p in me.data.polygons:
            if cd[p.index].value and p.material_index == 1 and not (p.center.y < e_[1] + .045 and p.center.z < e_[2] + .035): cv[p.index].value |= outfit.BIT['wool_cap']
    me.name = name; tidy_rig(arm, me); print('@@ なだらかにした頂点', soften(me));
    if Wr: print('@@ 服の重みを写した頂点', outfit.fit(me))
    if True: arm.name = arm.data.name = 'Rig'
    if Wr:
        import fix_weights; fix_weights.tidy(me); soft_normals(me, J, 1); print('@@ 長靴に入れる裾', gear.tuck(me, J)); L = outfit.split(me, name); info['outfit'] = True
    else: L = [lod(me, f'{name}_LOD{i}', t, i < 2, J) for i, t in enumerate(sp['lods'])]; bpy.data.objects.remove(me)
    for o in L:
        o.parent = arm
        for m in list(o.modifiers):
            if m.type != 'ARMATURE': o.modifiers.remove(m)
        o.modifiers[0].object = arm; print('@@', o.name, 'LOD' if Wr else '', tri(o), '三角形', len(o.data.vertices), '頂点', '素材', len(o.material_slots), '骨', len(arm.data.bones))
    info['triangles'] = [sum(tri(o) for o in L)] if Wr else [tri(o) for o in L]; info['parts'] = [f'{o.name}:{tri(o)}' for o in L] if Wr else []; info['cutBody'] = bool(sp.get('hem') or sp.get('shell_hem')); info['infected'] = sp['infected']; info['sheetOf'] = [f'{k}:{v}' for k, v in gear.SHEET.items()] if Wr else []; info['variants'] = list(sp.get('variants', {})); import json; json.dump(info, open(f'{d}/{name}.json', 'w'))
    bpy.data.orphans_purge(do_recursive=True); os.makedirs(f'{ROOT}/Tools/characters/work', exist_ok=True); bpy.ops.wm.save_as_mainfile(filepath=f'{ROOT}/Tools/characters/work/{name}.blend', compress=True)
    [o.select_set(o == arm or o in L) for o in bpy.data.objects]
    bpy.ops.export_scene.fbx(filepath=f'{d}/{name}.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False, mesh_smooth_type='OFF', use_tspace=False,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL')
    if 'BAKE' not in os.environ and 'SHAPE' not in os.environ: open(done, 'w').close()                      # BAKE で小さく焼いた時は形の確認だけ。Assets へは移さない

if __name__ == '__main__':
    for n in (sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []) or list(SPECS): build(n)
