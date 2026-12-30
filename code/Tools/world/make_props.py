"""Poly Haven の小物を軽くして1つの画像配列（512 x 最大48枚）にまとめる。地面 8 層の画像も作る。"""
import sys, pathlib, math; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *
from mathutils import Matrix, Vector
S = SRC / 'models'
# 名前: (素材, 使う部品の頭, 近の三角形, 遠の三角形, 倍率)
P = {'sofa': ('Sofa_01', None, 1300, 300, 1), 'drum': ('barrel_03', None, 700, 140, 1), 'drum2': ('Barrel_01', None, 800, 140, 1), 'carton': ('cardboard_box_01', None, 700, 90, 1), 'barrier': ('concrete_road_barrier_02', None, 900, 120, 1),
 'car': ('covered_car', None, 4200, 700, 1), 'tyre': ('old_tyre', None, 560, 120, 1), 'utilbox': ('utility_box_01', None, 800, 110, 1), 'picnic': ('wooden_picnic_table', None, 1500, 260, 1), 'cabinet': ('painted_wooden_cabinet', None, 1300, 200, 1),
 'table': ('painted_wooden_table', None, 600, 150, .8), 'chair': ('painted_wooden_chair_01', None, 600, 150, 1), 'shelf': ('steel_frame_shelves_01', None, 2400, 300, .095), 'desk': ('metal_office_desk', None, 2200, 260, .85),
 'firepit': ('stone_fire_pit', None, 1500, 260, 1), 'crate': ('wooden_crate_02', None, 1300, 130, 1), 'milcrate': ('old_military_crate', ['old_military_crate_a', 'old_military_crate_lid_a', 'old_military_crate_latch_a'], 1700, 160, 1), 'jerrycan': ('metal_jerrycan_green', None, 1100, 130, 1), 'medbox': ('medical_box', None, 1100, 120, 1),
 'boulder': ('namaqualand_boulder_04', None, 1700, 260, 1), 'cliff': ('rock_face_01', None, 2200, 340, 1), 'stump': ('tree_stump_01', None, 1500, 240, .7), 'log': ('dead_tree_trunk', None, 1500, 220, 1.5),
 **{f'moss{i}': ('rock_moss_set_01', [f'rock_moss_set_01_rock0{i}'], 1200, 220, 1) for i in range(1, 7)}}
slices = []; tiles = []; info = {}
def slice_of(src, mat):
    k = (src, mat.name.split('.')[0])
    if k in slices: return slices.index(k)
    nt = mat.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    def im(sock):
        q = [sock.links[0].from_node] if sock.is_linked else []
        while q:
            n = q.pop()
            if n.type == 'TEX_IMAGE': return pathlib.Path(bpy.path.abspath(n.image.filepath))
            q += [l.from_node for i in n.inputs for l in i.links]
    d = load(im(b.inputs['Base Color']), 512)[..., :3]; r = im(b.inputs['Roughness']); a = load(r, 512) if r else np.ones((512, 512, 4)) * [1, .8, 0, 1]; nn = im(b.inputs['Normal']); n = load(nn, 512) if nn else np.ones((512, 512, 4)) * .5
    if src == 'medical_box':   # 十字と英字を消し、この作品の印（切れ目のある輪としずく）を描く
        g = d[330:345, 30:60].reshape(-1, 3).mean(0); yy, xx = np.mgrid[0:512, 0:512] / 512.; nz = noise(512, 1.6, 77)[..., None] * .012; hide = smooth(.012, .004, np.maximum(np.abs(xx - .155) - .115, np.abs(yy - .75) - .115)); d = mix(d, np.clip(g + nz, 0, 1), hide)
        q = np.hypot(xx - .16, yy - .75); an = np.arctan2(yy - .75, xx - .16); ring = smooth(.0025, 0, np.abs(q - .076) - .008) * (np.abs(np.sin(an)) > .30); dy = (yy - .765); w = np.where(dy > 0, np.sqrt(np.clip(.030 ** 2 - dy ** 2, 0, None)), .030 * np.clip(1 + dy / .062, 0, 1) ** .8); drop = smooth(.002, -.001, np.abs(xx - .16) - w) * (dy < .031) * (dy > -.062); d = mix(d, np.array([.70, .71, .67]) + nz * 3, np.maximum(ring, drop) * .92)
    if src == 'rock_07':   # 浜の小石: 赤みを抜き、乾いた灰色でつやを消す
        l = d.mean(-1, keepdims=True); d = np.clip((l * .85 + d * .15) * np.array([1.0, .99, .95]) * (.74 / max(float(l.mean()), .05)), 0, 1); a = a.copy(); a[..., 1] = np.clip(a[..., 1] * .4 + .58, 0, 1)
    d = d * {'covered_car': .92, 'metal_jerrycan_green': .92, 'painted_wooden_chair_01': .74}.get(src, 1)
    tiles.append((np.dstack([d, np.full((512, 512), 1. if src == 'rock_07' else 0.)]), np.dstack([n[..., 0], n[..., 1], a[..., 1], a[..., 0]]))); slices.append(k); return len(slices) - 1
def grab(o, target, scale, ctr):
    me = o.data; me.calc_loop_triangles(); n0 = len(me.loop_triangles)
    if target < n0:
        w = o.modifiers.new('w', 'WELD'); w.merge_threshold = 1e-5; m = o.modifiers.new('d', 'DECIMATE'); m.ratio = target / n0; m.use_collapse_triangulate = True
    dg = bpy.context.evaluated_depsgraph_get(); e = o.evaluated_get(dg).to_mesh(); e.calc_loop_triangles(); uv = e.uv_layers.active.data; nr = e.corner_normals; seen = {}; pos, nrm, uvs, sl, idx = [], [], [], [], []
    for t in e.loop_triangles:
        for l in t.loops:
            v = e.loops[l].vertex_index; u = uv[l].uv; n = nr[l].vector; k = (v, round(u[0], 4), round(u[1], 4), round(n[0], 2), round(n[1], 2), round(n[2], 2))
            if k not in seen: seen[k] = len(pos); c = e.vertices[v].co; pos.append(((c.x - ctr[0]) * scale, (c.y - ctr[1]) * scale, (c.z - ctr[2]) * scale)); nrm.append(tuple(n)); uvs.append((u[0], u[1])); sl.append((o['smap'][t.material_index], 0))
            idx.append(seen[k])
    o.evaluated_get(dg).to_mesh_clear(); o.modifiers.clear(); i = np.array(idx).reshape(-1, 3)[:, ::-1]; return dict(name='prop', pos=pos, nrm=nrm, uv=uvs, uv2=sl, idx=i)
for name, (src, keep, l0, l1, sc) in P.items():
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=str(S / src / f'{src}.gltf')); obs = [o for o in bpy.data.objects if o.type == 'MESH' and (not keep or o.name in keep)]
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.make_single_user(object=True, obdata=True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(obs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o['smap'] = [slice_of(src, m) for m in o.data.materials]
    v = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('co', v); v = v.reshape(-1, 3); lo, hi = v.min(0), v.max(0); ctr = ((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]); o.data.shade_smooth() if name in ('boulder', 'cliff', 'stump', 'log') or name.startswith('moss') else None
    parts = [grab(o, t, sc, ctr) for t in (l0, l1)]
    for l, q in enumerate(parts): write_mesh(OUT / f'Meshes/p_{name}_LOD{l}.bytes', [q])
    info[name] = dict(tris=[len(q['idx']) for q in parts], size=[round(float(x) * sc, 3) for x in (hi - lo)]); print(name, info[name], flush=True)
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=str(S / 'rock_07/rock_07.gltf')); o = [o for o in bpy.data.objects if o.type == 'MESH'][0]; bpy.context.view_layer.objects.active = o; o['smap'] = [slice_of('rock_07', m) for m in o.data.materials]; g = grab(o, 34, 1, (0, 0, 0)); base = np.array(g['pos']); bn = np.array(g['nrm']); hz = float(base[:, 2].max()); TONE = [(.42, .42, .41), (.33, .33, .34), (.50, .46, .40), (.40, .33, .26), (.52, .51, .47), (.55, .54, .52), (.28, .25, .23)]
for name, cnt, lo, hi, seed in (('pebbleS', 15, .10, .24, 12), ('pebbleSf', 6, .14, .26, 12), ('pebbleM', 7, .26, .50, 13), ('pebbleL', 3, .60, 1.15, 14)):   # 小石: 大きさ3段階。灰・茶・白を混ぜ、下半分は砂の中
    rr = np.random.default_rng(seed); Q = dict(name='prop', pos=[], nrm=[], uv=[], uv2=[], col=[], idx=[])
    for k in range(cnt):
        a, t = rr.uniform(0, 6.3), rr.uniform(-.35, .35); sc = rr.uniform(lo, hi) * np.array([rr.uniform(.8, 1.25), rr.uniform(.6, 1.0), rr.uniform(.7, 1.15)]); R = np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]]) @ np.array([[1, 0, 0], [0, math.cos(t), -math.sin(t)], [0, math.sin(t), math.cos(t)]]); n0 = len(Q['pos']); c = np.array(TONE[int(rr.integers(len(TONE)))]) * rr.uniform(.85, 1.15) * (1.0 if name.startswith('pebbleS') else .92)
        Q['pos'] += ((base - [0, 0, hz * .5]) * sc @ R.T + [rr.uniform(-.55, .55), rr.uniform(-.55, .55), .05 + hz * sc[2] * rr.uniform(-.12, .15)]).tolist(); m = bn / sc @ R.T; Q['nrm'] += (m / np.linalg.norm(m, axis=1, keepdims=True)).tolist(); Q['uv'] += list(g['uv']); Q['uv2'] += list(g['uv2']); Q['col'] += [(*np.clip(c, 0, 1), 1)] * len(base); Q['idx'] += (np.array(g['idx']) + n0).tolist()
    write_mesh(OUT / f'Meshes/p_{name}_LOD0.bytes', [Q]); print(name, len(Q['idx']))
print(len(tiles), 'slices'); assert len(tiles) <= 32
tiles += [tiles[-1]] * (32 - len(tiles)); save_png(OUT / 'Textures/prop_albedo.png', sheet([t[0] for t in tiles], 8, 4)); save_png(OUT / 'Textures/prop_normal.png', sheet([t[1] for t in tiles], 8, 4)); json.dump(info, open(OUT / 'Meshes/props.json', 'w'), indent=1)

# 地面 8 層: 冬の終わりの色へ寄せる。A = 高さ（混ぜ目に使う）
def grade(n, tint, sat, gain, hs=1.0, flat=.0):
    d = load(SRC / f'textures/{n}/Diffuse.jpg', 1024)[..., :3]; a = load(SRC / f'textures/{n}/arm.jpg', 1024); q = load(SRC / f'textures/{n}/nor_gl.jpg', 1024); l = d.mean(-1, keepdims=True); m = blur(l[..., 0], 90)[..., None]; l2 = l / np.maximum(m, .05) * l.mean() * flat + l * (1 - flat)
    c = (d * sat + l * (1 - sat)); c = c * (l2 / np.maximum(l, .02)); c = np.clip(c * np.array(tint) * gain, 0, 1); h = l2[..., 0]; h = (h - h.mean()) / h.std() * .16 + .5; h = np.clip(h * .7 + a[..., 0] * .3, 0, 1); return np.dstack([c, h]), np.dstack([(q[..., :2] - .5) * hs + .5, a[..., 1], a[..., 0]])
L = [grade('aerial_grass_rock', (1.10, 1.0, .76), .34, 1.22, 1, .6), grade('forrest_ground_01', (1.06, .92, .72), .34, .74, 1.1, .5), grade('rock_face_03', (.97, 1.0, 1.04), .16, .86, 1, .5), grade('coast_sand_01', (1.0, .98, .95), .55, .86, 1, .6),
     grade('forest_ground_04', (1.03, 1.0, .95), .35, 1.22, .9, .7), grade('gravel_road', (1.0, .97, .88), .20, .92, .35, .4), grade('rocky_terrain_02', (1.12, 1.0, .74), .30, 1.35, 1.0, .4), grade('asphalt_02', (1, 1, 1), 1, .95, 1, .5)]
save_png(OUT / 'Textures/ground_albedo.png', sheet([a for a, b in L], 4, 2)); save_png(OUT / 'Textures/ground_normal.png', sheet([b for a, b in L], 4, 2))
save_png(PREV / 'tmp/ground.png', sheet([a[..., :3] for a, b in L], 4, 2)[::2, ::2]); save_png(PREV / 'tmp/props_a.png', sheet([t[0][..., :3] for t in tiles], 8, 4)[::2, ::2])
w = load(S / 'modular_chainlink_fence/textures/modular_chainlink_fence_wire_diff_1k.jpg', 512); a = smooth(.05, .16, w[..., :3].max(-1)); w[..., :3] = np.maximum(w[..., :3], .30) * [.9, .95, .95]; w[..., 3] = a; save_png(OUT / 'Textures/wire.png', w); print('props ok')
import subprocess; subprocess.run([bpy.app.binary_path, '-b', '--python-exit-code', '1', '-P', str(pathlib.Path(__file__).parent / 'close_cliff.py')], check=True)   # 崖の岩は閉じた形に作り替える
