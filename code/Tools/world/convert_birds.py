"""CC BY 4.0 の鳥 3 点（docs/CREDITS.md）を、ゲーム用に変える: Tools/heavy.sh blender -b --disable-autoexec -P convert_birds.py
出力は 4 つの形（crow/gull × perch/fly）と、それぞれの遠い形、画像。前 +y、上 +z、1 = 1m、とまる姿は足の裏が z = 0、飛ぶ姿は体の中心が原点。
頂点の付け足し: uv2 = (翼の位置 0〜1・左は負, 脚の重み・左は負)、col.rgb = 画像に掛ける色、col.a = 首の重み。羽ばたきと首の動きは VBird.shader。"""
import sys, pathlib, math; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *
import gull_paint
from mathutils import Vector, Matrix
SRC_ = pathlib.Path(sys.argv[sys.argv.index('--') + 1]) if '--' in sys.argv else ROOT / 'SourceAssets/downloads'; PX = 1024
def load_glb(n):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=str(next((SRC_ / n).glob('*.glb')))); return [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
def cook(obs, budget):
    """部品ごとに面を減らし、1 つの物にする。細かすぎる脚へ面を取られないよう、部品ごとの上限を渡す"""
    for o in obs:
        m = o.matrix_world.copy(); o.parent = None; o.data = o.data.copy(); o.data.transform(m); o.matrix_world = Matrix.Identity(4); t = sum(len(p.vertices) - 2 for p in o.data.polygons); lim = next(v for k, v in budget if k in o.name)
        if t > lim: w = o.modifiers.new('w', 'WELD'); w.merge_threshold = 1e-5; d = o.modifiers.new('d', 'DECIMATE'); d.ratio = lim / t; d.use_collapse_triangulate = True
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
        for q in [q.name for q in o.modifiers]: bpy.ops.object.modifier_apply(modifier=q)
    return obs
def image_of(o, socket='Base Color'):
    b = next(n for n in o.data.materials[0].node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); q = [b.inputs[socket].links[0].from_node] if b.inputs[socket].is_linked else []
    while q:
        n = q.pop()
        if n.type == 'TEX_IMAGE': return n.image
        q += [l.from_node for i in n.inputs for l in i.links]
def pix(im, size):
    if tuple(im.size) != (size, size): im = im.copy(); im.scale(size, size)
    a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(size, size, 4)[::-1].copy()
def gather(obs, tiles):
    """画像を 2x2 に並べ、uv を合わせて頂点の列にする"""
    pos, nrm, uv, idx, who = [], [], [], [], []
    for o in obs:
        c, r, k = tiles[o.name]; me = o.data; me.calc_loop_triangles(); U = me.uv_layers.active.data; cn = me.corner_normals; seen = {}
        for t in me.loop_triangles:
            for l in t.loops:
                v = me.loops[l].vertex_index; u = U[l].uv; n = cn[l].vector; key = (v, round(u[0], 4), round(u[1], 4), round(n[0], 1), round(n[1], 1), round(n[2], 1))
                if key not in seen: seen[key] = len(pos); pos.append(tuple(me.vertices[v].co)); nrm.append(tuple(n)); who.append(o.name); uv.append(((c + (u[0] % 1.0001) * .998 + .001) * k, 1 - (r + (1 - u[1] % 1.0001) * .998 + .001) * k))
                idx.append(seen[key])
    return np.array(pos), np.array(nrm), np.array(uv), np.array(idx).reshape(-1, 3), np.array(who)
def wing_param(P, root, span): s = np.clip((np.abs(P[:, 0]) - root) / (span - root), 0, 1); return np.where(np.abs(P[:, 0]) > root, np.sign(P[:, 0]) * (.02 + s * .98), 0)
def store(name, P, N, U, I, wing, head, leg=None, col=None):
    leg = wing * 0 if leg is None else leg; col = np.ones((len(P), 3)) if col is None else col
    I = I[:, ::-1]; write_mesh(OUT / f'Meshes/{name}.bytes', [dict(name='leaf', pos=P, nrm=N, uv=U, uv2=np.stack([wing, leg], 1), col=np.concatenate([col, head[:, None]], 1), idx=I)]); print('@@', name, len(P), '頂点', len(I), '三角形', '大きさ', np.round(P.max(0) - P.min(0), 3))
def aim(P, N, fwd):   # 素材の前の向きを +y に回す
    a = math.atan2(fwd[0], fwd[1]); c, s = math.cos(a), math.sin(a); R = np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]]); return P @ R.T, N @ R.T
def perch(name, src, budget, length, tone=None):
    for far, k in (('', 1), ('_far', .15)):
        bpy.ops.wm.read_factory_settings(use_empty=True); obs = cook(load_glb(src), [(a, max(16, int(b * k))) for a, b in budget]); ims = {o.name: image_of(o) for o in obs}; P, N, U, I, _ = gather(obs, {o.name: (0, 0, 1) for o in obs})
        P, N = aim(P, N, FACE[src]); s = length / (P[:, 1].max() - P[:, 1].min()); P = P * s; P[:, 0] -= (P[:, 0].max() + P[:, 0].min()) / 2; P[:, 2] -= P[:, 2].min(); foot = P[P[:, 2] < .02]; P[:, 1] -= foot[:, 1].mean(); y0, y1 = P[:, 1].min(), P[:, 1].max(); z1 = P[:, 2].max(); head = smooth(z1 * .60, z1 * .76, P[:, 2]) * smooth(y0 + (y1 - y0) * .55, y0 + (y1 - y0) * .72, P[:, 1]); hip = z1 * HIP[src]; store(name + far, P, N, U, I, P[:, 0] * 0, head, np.where(P[:, 0] < 0, -1, 1) * (1 - smooth(hip * .82, hip * 1.12, P[:, 2])) * (1 - smooth(length * .15, length * .20, np.abs(P[:, 1])))); print('@@ 脚の付け根', name, round(hip, 3))
        if not far:
            im = max(ims.values(), key=lambda i: i.size[0]); a = pix(im, PX)[..., :3]; save_png(OUT / f'Textures/{name}_albedo.png', tone(P, N, U, I, a) if tone else a); nm = image_of(obs[0], 'Normal'); nm and save_png(OUT / f'Textures/{name}_normal.png', pix(nm, PX)[..., :3])
def fly(name, budget, span, paint, tone, chord=1., wing_len=1.):
    """飛ぶ姿。体を水平に起こし、脚を後ろへたたむ。遠い形の羽は、近い形の輪郭から作る 1 枚の帯"""
    bpy.ops.wm.read_factory_settings(use_empty=True); obs = cook(load_glb('seagull_v1'), budget); names = []; [names.append(image_of(o).name) for o in obs if image_of(o).name not in names]; tl = {o.name: (names.index(image_of(o).name) % 3, names.index(image_of(o).name) // 3, 1 / 3) for o in obs}
    P, N, U, I, W = gather(obs, tl); P, N = aim(P, N, FACE['seagull_v1']); P[:, 0] -= (P[:, 0].max() + P[:, 0].min()) / 2; hw = P[:, 0].max(); root = hw * .085; feat = np.array(['wing' in n or 'feeather' in n for n in W]); foot = np.array(['feet' in n for n in W])
    # 上へ反った翼を水平に開く: 付け根から外の点を、付け根を中心に回す
    up = P[np.abs(P[:, 0]) > hw * .8]; rz = np.median(P[(np.abs(P[:, 0]) > root * .8) & (np.abs(P[:, 0]) < root * 1.3), 2]); a = math.atan2(np.median(up[:, 2]) - rz, np.median(np.abs(up[:, 0])) - root)
    out = (np.abs(P[:, 0]) > root) & ~foot; sg = np.sign(P[:, 0]); t = np.clip((np.abs(P[:, 0]) - root) / (hw * .10), 0, 1) * a; dx, dz = np.abs(P[:, 0]) - root, P[:, 2] - rz; c, s = np.cos(t), np.sin(t); X, Z = P[:, 0].copy(), P[:, 2].copy(); P[:, 0] = np.where(out, sg * (root + (dx * c + dz * s) * wing_len), X); P[:, 2] = np.where(out, rz - dx * s + dz * c, Z); nx, nz = N[:, 0] * sg, N[:, 2].copy(); N[:, 0] = np.where(out, sg * (nx * c + nz * s), N[:, 0]); N[:, 2] = np.where(out, -nx * s + nz * c, nz)
    my = np.median(P[out, 1]); P[:, 1] = np.where(out, my + (P[:, 1] - my) * (1 + (chord - 1) * np.clip(t / max(a, 1e-3), 0, 1)), P[:, 1]); k_ = span / (np.abs(P[:, 0]).max() * 2); P *= k_; root *= k_
    # 体の軸を測って水平に
    body = np.array(['body' in n for n in W]) & (np.abs(P[:, 0]) < root); Q = P[body][:, 1:] - P[body][:, 1:].mean(0); w, v = np.linalg.eigh(Q.T @ Q); ax = v[:, 1] * np.sign(v[0, 1]); lev = -math.atan2(ax[1], ax[0]) + math.radians(5); c, s = math.cos(lev), math.sin(lev); M_ = np.array([[c, -s], [s, c]]); o = P[body].mean(0); P[:, 1:] = (P[:, 1:] - o[1:]) @ M_.T; N[:, 1:] = N[:, 1:] @ M_.T; print('@@ 体の傾きを直した', name, round(math.degrees(lev), 1), '度')
    # 脚: 付け根を軸に後ろへたたむ（下ろす動きは VBird.shader。付け根の位置を記録に出す）
    if foot.any():
        F = P[foot]; top = F[F[:, 2] > np.quantile(F[:, 2], .93)].mean(0); low = F[F[:, 2] < np.quantile(F[:, 2], .3)].mean(0); now = math.atan2(low[2] - top[2], low[1] - top[1]); r = math.radians(-172) - now; c, s = math.cos(r), math.sin(r); m = np.array([[c, -s], [s, c]]); P[foot, 1:] = (F[:, 1:] - top[1:]) @ m.T + top[1:]; N[foot, 1:] = N[foot, 1:] @ m.T; print('@@ 脚の付け根', name, np.round(top, 3), '回した', round(math.degrees(r)), '度')
    # 羽の板は上向きの面しか無く、下や横から見ると消える。向きを返した裏の面を 1 枚ずつ付ける
    card = np.array(['feeather' in n for n in W]); f = I[card[I].all(1)]; q, inv = np.unique(f, return_inverse=True); n0 = len(P); I = np.concatenate([I, inv.reshape(-1, 3)[:, ::-1] + n0]); P, N, U, feat, foot = np.concatenate([P, P[q]]), np.concatenate([N, -N[q]]), np.concatenate([U, U[q]]), np.concatenate([feat, feat[q]]), np.concatenate([foot, foot[q]]); print('@@ 羽の裏', name, len(f), '三角形')
    leg = np.where(foot, np.where(P[:, 0] < 0, -1, 1), 0); store(name, P, N, U, I, np.where(foot, 0, wing_param(P, root, span / 2)), P[:, 0] * 0, leg, paint(P, N, feat, foot, root, span / 2))
    S = PX // 3 * 3; sh = np.zeros((S, S, 3), np.float32); sh[:] = .5
    for i, n in enumerate(names[:9]): q = pix(bpy.data.images[n], S // 3)[..., :3]; y, x = i // 3 * (S // 3), i % 3 * (S // 3); sh[y:y + S // 3, x:x + S // 3] = q
    save_png(OUT / f'Textures/{name}_albedo.png', tone(sh))
    # 遠い形: 羽と脚を除いて面を減らし、羽は 7 か所の前縁と後縁を結ぶ
    keep = ~(feat | foot)[I].any(1); me = bpy.data.meshes.new('f'); me.from_pydata([tuple(q) for q in P], [], [tuple(map(int, q)) for q in I[keep]]); u = me.uv_layers.new(); [setattr(u.data[l.index], 'uv', U[l.vertex_index]) for l in me.loops]; fo = bpy.data.objects.new('f', me); bpy.context.scene.collection.objects.link(fo); bpy.context.view_layer.objects.active = fo; w = fo.modifiers.new('w', 'WELD'); w.merge_threshold = 1e-4; d = fo.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, 190 / keep.sum()); d.use_collapse_triangulate = True; [bpy.ops.object.modifier_apply(modifier=q) for q in ('w', 'd')]
    me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); fo.data.materials.clear(); p2, n2, u2, i2, _ = gather([fo], {'f': (0, 0, 1)}); p2, n2, u2, i2 = [list(map(tuple, q)) for q in (p2, n2, u2, i2)]; wq = P[feat]; wu = U[feat]; X = np.linspace(root * 1.6, span / 2 * .985, 6)
    for side in (-1, 1):
        rows = []
        for x in X:
            q = np.abs(wq[:, 0] * side - x) < span * .035; z_ = wq[q]; y0, y1 = np.quantile(z_[:, 1], (.03, .97)); ym = (y0 + y1) / 2; h = [np.median(z_[np.abs(z_[:, 1] - y) < (y1 - y0) * .35, 2]) for y in (y0, y1)]; uu = wu[q][np.argmin(np.abs(z_[:, 1] - ym))]; rows.append([(side * x, y0, h[0], uu), (side * x, y1, h[1], uu)])
        rows.insert(0, [(side * root * .35, y, h_, q_) for _, y, h_, q_ in rows[0]])   # 付け根は、すぐ外の形をそのまま体の中へ延ばす
        for nz_ in (1, -1):
            for A_, B_ in zip(rows, rows[1:]):
                b_ = len(p2); [(p2.append(q[:3]), n2.append((0, 0, nz_)), u2.append(tuple(q[3]))) for q in (*A_, *B_)]; f = [(b_, b_ + 2, b_ + 3), (b_, b_ + 3, b_ + 1)]; f = f if side * nz_ > 0 else [t_[::-1] for t_ in f]; i2 += f
    p2, n2, u2, i2 = map(np.array, (p2, n2, u2, i2)); ft = np.abs(p2[:, 0]) > root; store(name + '_far', p2, n2, u2, i2, wing_param(p2, root, span / 2), p2[:, 0] * 0, None, paint(p2, n2, ft, ft & False, root, span / 2))
HIP = {'crow_zixisun': .22, 'seagull_stand': .30}   # 脚の付け根の高さ（背の高さに対して）
def grey(P, N, feat, foot, root, half):   # カモメ: 羽の上は灰色、先は黒、下と体は白
    c = np.ones((len(P), 3)); x = np.abs(P[:, 0]); up = np.where(feat, smooth(-.25, .25, N[:, 2]), 0)[:, None]; tip = np.where(feat, smooth(half * .80, half * .88, x), 0)[:, None]; c = c * (1 - up) + np.array([.185, .19, .205]) * up; return c * (1 - tip) + np.array([.035, .035, .04]) * tip
def plain(P, *_): return np.ones((len(P), 3))
def white(a):   # クリーム色を白に。くちばしと脚のだいだい色は残す
    hi, lo = a.max(-1, keepdims=True), a.min(-1, keepdims=True); k = smooth(.42, .62, (hi - lo) / np.maximum(hi, 1e-3)); l = a.mean(-1, keepdims=True); return np.clip(l / np.quantile(l, .80), .60, 1.04) * np.array([.92, .925, .93]) * (1 - k) + a * k
FACE = {'crow_zixisun': (0, -1), 'seagull_v1': (0, -1), 'seagull_stand': (0, -1)}   # 素材の頭の向き
def ink(a): l = a.mean(-1, keepdims=True); return np.clip(np.array([.060, .062, .074]) + (l - l.mean()) * np.array([.16, .17, .20]), .012, 1)   # 濃淡の模様だけを残し、青みのある黒い羽に
FLY = [('feet_feet1_0.001', 90), ('feet', 90), ('eye', 60), ('head', 420), ('body1_body', 420), ('wing', 900), ('feeathers', 700)]
if __name__ == '__main__':
    perch('crow_perch', 'crow_zixisun', [('defaultMaterial.001', 120), ('defaultMaterial', 2500)], .47); perch('gull_perch', 'seagull_stand', [('defaultMaterial', 2700)], .58, gull_paint.paint); fly('gull_fly', FLY, 1.42, grey, white); fly('crow_fly', FLY, .96, plain, ink, 1.32, .92)
