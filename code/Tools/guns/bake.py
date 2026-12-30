"""ゲーム用に、軽い形へ細かい形を焼く: blender -b -P bake.py -- 出力フォルダ 名前
出力: 名前.fbx（部品ごとの物と目印、遠い形）と 名前_Albedo / _Normal / _Mask / _AO.png"""
import sys, pathlib, time; sys.path.insert(0, str(pathlib.Path(__file__).parent)); import bpy, math, numpy as np
bpy.ops.wm.read_factory_settings(use_empty=True)
from kit import *; import handguns, longguns, rifles, trio, sights
out = pathlib.Path(sys.argv[sys.argv.index('--') + 1]); name = sys.argv[sys.argv.index('--') + 2]; SZ = int((sys.argv[sys.argv.index('--') + 3:] or [2048])[0]); T0 = time.time(); log = lambda *a: print('@@', *a, '%.0f 秒' % (time.time() - T0), flush=True)
make = next(getattr(m, name) for m in (trio, handguns, longguns, rifles, sights) if hasattr(m, name)); sc = bpy.context.scene; materials()
def joined(q, tag):
    Gun.Q = q; g = make().finish(); bpy.context.view_layer.update(); obs = []
    for o in g.parts.values():
        at = o.data.attributes.new('grp', 'INT', 'FACE'); gi = G.index(o['group']) if o['group'] in G else (G.append(o['group']) or len(G) - 1); at.data.foreach_set('value', [gi] * len(o.data.polygons)); obs.append(o)
    bpy.ops.object.select_all(action='DESELECT'); dg = bpy.context.evaluated_depsgraph_get()
    for o in obs: m = bpy.data.meshes.new_from_object(o.evaluated_get(dg), depsgraph=dg); o.modifiers.clear(); o.data = m; o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.join(); o = bpy.context.view_layer.objects.active; o.name = tag; o['mx'] = float(g.marks['muzzle'].x) if 'muzzle' in g.marks else 1e6; return g, o
G = []; tri = lambda o: sum(len(p.vertices) - 2 for p in o.data.polygons)
for q in (.99, .86, .74, .62, .5):   # 20,000 三角形に収まる、一番細かい段階
    gl, lo = joined(q, 'low'); log('段階', q, tri(lo))
    if tri(lo) <= 20000 or q == .5: break
    bpy.data.objects.remove(lo); bpy.data.collections.remove(gl.col)
Gun.Q = 1; gh = make(); keep = [o for o in gh.parts.values() if o.get('chk')]; hi = None   # 滑り止めの山（画像にだけ焼く）
if keep:
    for o in keep: o['mx'] = 1e6
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in keep]; bpy.context.view_layer.objects.active = keep[0]; bpy.ops.object.join(); hi = bpy.context.view_layer.objects.active; log('滑り止め', tri(hi))
for o in list(gh.col.objects):
    if o is not hi: bpy.data.objects.remove(o)
def active(o): bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
# 三角形にそろえ、小さすぎる面を溶かす
active(lo); bm = bmesh.new(); bm.from_mesh(lo.data); bmesh.ops.dissolve_degenerate(bm, dist=.01, edges=bm.edges); xs = [v.co.x for v in bm.verts]; x0, x1 = min(xs), max(xs); CUTS = [x0 + (x1 - x0) * k / 4 for k in (1, 2, 3)] if x1 - x0 > 500 else []
for x in CUTS: bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(x, 0, 0), plane_no=(1, 0, 0), dist=1e-4)
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(lo.data); bm.free()
# 面を割り直すと、保存した面の向きがずれて放射状の筋になる。捨ててから付け直す（角の印はそのまま使う）
lo.data.has_custom_normals and bpy.ops.mesh.customdata_custom_splitnormals_clear(); m = lo.modifiers.new('n', 'WEIGHTED_NORMAL'); m.keep_sharp = True; bpy.ops.object.modifier_apply(modifier='n'); log('軽い形', tri(lo))
# 展開。隠れた面は画像を小さく、覗いた時に大きく見える後ろの面は大きく取る
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=rad(60), island_margin=0.0, area_weight=.3); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
from bpy_extras.mesh_utils import mesh_linked_uv_islands; from mathutils.bvhtree import BVHTree
me = lo.data
if CUTS:   # 区切りごとに uv をずらし、別の島にする
    ul = me.uv_layers.active.data
    for p in me.polygons:
        k = sum(p.center.x > x for x in CUTS)
        for l in p.loop_indices: ul[l].uv.x += 3 * k
tree = BVHTree.FromPolygons([v.co for v in me.vertices], [p.vertices for p in me.polygons]); uvd = me.uv_layers.active.data; ey = gl.marks.get('eye', Vector((-300, 0, 0))); rs = gl.marks.get('sight_rear') or gl.marks.get('rail') or Vector((0, 0, 20)); dirs = [Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) for e in (-1.1, -.45, .15, .7, 1.3) for a in [k * math.pi / 5 + e for k in range(10)]]; hid = big = 0
for isl in mesh_linked_uv_islands(me):
    vis = tot = near = 0
    for i in isl:
        p = me.polygons[i]; tot += p.area; o = p.center + p.normal * .15; open_ = any(d.dot(p.normal) > .12 and tree.ray_cast(o, d, 400)[0] is None for d in dirs); vis += p.area * open_; e = ey - p.center; near += p.area * (open_ and p.center.x < rs.x + 45 and e.length > 1 and e.normalized().dot(p.normal) > .05 and p.center.z > rs.z - 60)
    k = .22 if vis < tot * .06 else 1.75 if near > tot * .5 else 1.0; hid += k < 1; big += k > 1
    if k == 1: continue
    ls = [l for i in isl for l in me.polygons[i].loop_indices]; c = sum((uvd[l].uv for l in ls), Vector((0, 0))) / len(ls)
    for l in ls: uvd[l].uv = c + (uvd[l].uv - c) * k
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(margin=.0016, rotate=True); bpy.ops.object.mode_set(mode='OBJECT'); ua = 0; ud = me.uv_layers.active.data
for p in me.polygons: q = [ud[l].uv for l in p.loop_indices]; ua += abs((q[1] - q[0]).cross(q[2] - q[0])) / 2
log('展開 隠れた島', hid, '大きくした島', big, '画像の使用 %.0f%%' % (ua * 100))
sc.render.engine = 'CYCLES'; sc.cycles.samples = 12; sc.cycles.use_denoising = False
try: p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'METAL'; p.get_devices(); [setattr(d, 'use', True) for d in p.devices]; sc.cycles.device = 'GPU'
except Exception as e: print(e)
mats = list({m.material for m in lo.material_slots if m.material}); tns = []
for m in mats: t = m.node_tree.nodes.new('ShaderNodeTexImage'); m.node_tree.nodes.active = t; tns.append(t)
def bake(kind, key=None, over=False):
    im = bpy.data.images.new(kind + str(key), SZ, SZ, alpha=False, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; undo = []
    for t in tns: t.image = im
    if key:   # 材質の値をそのまま光として出し、焼く
        for m in mats:
            t = m.node_tree; b = t.nodes['Principled BSDF']; o = next(n for n in t.nodes if n.type == 'OUTPUT_MATERIAL'); e = t.nodes.new('ShaderNodeEmission'); s = b.inputs[key]
            if s.is_linked: t.links.new(s.links[0].from_socket, e.inputs[0])
            else: v = s.default_value; e.inputs[0].default_value = tuple(v) if hasattr(v, '__len__') else (v, v, v, 1)
            t.links.new(e.outputs[0], o.inputs[0]); undo.append((t, b, o, e))
    bpy.ops.object.select_all(action='DESELECT'); lo.select_set(True); bpy.context.view_layer.objects.active = lo; hi and hi.select_set(over)
    if over: bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=.9, max_ray_distance=1.3, margin=0, normal_space='TANGENT')
    else: bpy.ops.object.bake(type=kind, use_selected_to_active=False, margin=12, normal_space='TANGENT')
    for t, b, o, e in undo: t.links.new(b.outputs[0], o.inputs[0]); t.nodes.remove(e)
    a = np.empty(SZ * SZ * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); log('焼いた', kind, key or '', '重ね' if over else ''); return a.reshape(SZ, SZ, 4)
if hi: hi.hide_render = True
col = bake('EMIT', 'Base Color')[..., :3]; rgh = bake('EMIT', 'Roughness')[..., 0]; met = bake('EMIT', 'Metallic')[..., 0]; nrm = bake('NORMAL')[..., :3]
if hi:
    hi.hide_render = False; ov = bake('NORMAL', over=True)[..., :3]; hit = (ov[..., 2] > .55) & (np.abs(ov - np.array([.5, .5, 1], np.float32)).sum(-1) > .05); nrm[hit] = ov[hit]; dk = np.clip((ov[..., 2] - .62) / .3, 0, 1); col[hit] *= (.62 + .38 * dk)[hit][:, None]; rgh[hit] = np.clip(rgh[hit] + .08, 0, 1); hi.hide_render = True; log('滑り止めの画素 %.1f%%' % (hit.mean() * 100))
nrm[nrm[..., 2] < .35] = (.5, .5, 1); sc.cycles.samples = 48; w = bpy.data.worlds.new('w'); sc.world = w; w.light_settings.distance = 14; ao = bake('AO')[..., 0]
def save(n, a, srgb=False):
    a = np.clip(a, 0, 1); a = np.where(a < .0031308, a * 12.92, 1.055 * np.maximum(a, 1e-6) ** (1 / 2.4) - .055) if srgb else a
    if a.shape[2] == 3: a = np.dstack([a, np.ones(a.shape[:2], np.float32)])
    im = bpy.data.images.new('o', SZ, SZ, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(a.astype(np.float32).ravel()); im.filepath_raw = str(out / f'{name}_{n}.png'); im.file_format = 'PNG'; im.save()
out.mkdir(parents=True, exist_ok=True); ao = np.clip(ao * 1.05, 0, 1) ** 1.1; save('Albedo', col * (.55 + .45 * ao)[..., None], True); save('Normal', nrm); save('Mask', np.dstack([met, ao, met * 0, 1 - rgh])); log('画像')
# 部品ごとに分け、軸の位置を原点にする
g = gl; at = lo.data.attributes['grp']; ids = np.empty(len(lo.data.polygons), np.int32); at.data.foreach_get('value', ids); gp = g.marks.get('grip', Vector()); root = bpy.data.objects.new(name, None); sc.collection.objects.link(root); R = Matrix.Rotation(rad(-90), 4, 'Z') @ Matrix.Scale(.001, 4); conv = lambda v: (R @ (Vector(v) - gp).to_4d()).to_3d()
one = bpy.data.materials.new('gun'); lo.data.materials.clear(); lo.data.materials.append(one); lo.data.polygons.foreach_set('material_index', [0] * len(lo.data.polygons)); far = lo.copy(); far.data = lo.data.copy(); sc.collection.objects.link(far); active(far); m = far.modifiers.new('d', 'DECIMATE'); m.ratio = 1500 / tri(far); m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); far.data.has_custom_normals and bpy.ops.mesh.customdata_custom_splitnormals_clear(); far.data.polygons.foreach_set('use_smooth', [True] * len(far.data.polygons)); far.data.set_sharp_from_angle(angle=math.radians(38)); far.name = 'far'; far.data.transform(R @ Matrix.Translation(-gp)); far.parent = root; log('遠い形', tri(far))
info = {}
for i, n in enumerate(G):
    if not (ids == i).any(): continue
    o = lo.copy(); o.data = lo.data.copy(); o.name = n; sc.collection.objects.link(o); bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f, k in zip(bm.faces, ids) if k != i], context='FACES'); bm.to_mesh(o.data); bm.free(); V_ = np.array([v.co for v in o.data.vertices]); a, b = V_.min(0), V_.max(0); c = (a + b) / 2
    pv = getattr(g, 'pivot', {}).get(n) or {'body': tuple(gp), 'trigger': (c[0] - 2, 0, b[2] - 3), 'hammer': (b[0] - 5, 0, a[2] + 5), 'cylinder': (c[0], 0, c[2]), 'bolt': (c[0], 0, 0), 'barrel': (a[0], 0, 0), 'magazine': (c[0], 0, b[2]), 'barrels': tuple(g.marks.get('hinge', Vector(c))), 'lever': tuple(c), 'pump': (c[0], 0, c[2]), 'slide': (c[0], 0, 0)}.get(n, tuple(c))
    o.data.transform(R @ Matrix.Translation(-Vector(pv))); o.location = conv(pv); o.parent = root; info[n] = tri(o)
for n, p in g.marks.items(): e = bpy.data.objects.new(n, None); e.empty_display_size = .01; sc.collection.objects.link(e); e.location = conv(p); e.parent = root
for o in (hi, lo): o and bpy.data.objects.remove(o)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.fbx(filepath=str(out / f'{name}.fbx'), use_selection=True, object_types={'MESH', 'EMPTY'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', use_tspace=True, add_leaf_bones=False, bake_anim=False); log('書き出し', info)
