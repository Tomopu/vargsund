"""渡された完成品（前 +Y、上 +Z の blend と 2048 の画像 4 枚）を、ゲームの約束の fbx と画像にする。外の形は変えない。
blender -b --disable-autoexec 元.blend -P adopt.py -- 名前 元のフォルダ 出力フォルダ"""
import bpy, sys, math, pathlib, numpy as np
from mathutils import Matrix, Vector
name, src, out = sys.argv[sys.argv.index('--') + 1:][:3]; src, out = pathlib.Path(src), pathlib.Path(out); out.mkdir(parents=True, exist_ok=True); sc = bpy.context.scene
MARKS = ('grip', 'support', 'muzzle', 'eject', 'sight_rear', 'sight_front', 'eye', 'rail'); ms = [o for o in sc.objects if o.type == 'MESH' and not o.hide_render]; es = [o for o in sc.objects if o.type == 'EMPTY' and o.name in MARKS]; tri = lambda o: sum(len(p.vertices) - 2 for p in o.data.polygons)
print('@@ 部品', [(o.name, tri(o), [round(v * 1000, 1) for v in o.matrix_world.translation], 'mod' if o.modifiers else '') for o in ms]); print('@@ 目印', {o.name: [round(v * 1000, 1) for v in o.matrix_world.translation] for o in es}); print('@@ 計', sum(map(tri, ms)))
# 画像の同じ場所を使い回しているか（使い回していれば、陰は焼かない）
N = 512; g = np.zeros((N, N), np.int32)
for o in ms:
    u = o.data.uv_layers.active.data
    for p in o.data.polygons:
        c = sum((u[l].uv for l in p.loop_indices), Vector((0, 0))) / len(p.loop_indices); g[int(c.y % 1 * N), int(c.x % 1 * N)] += 1
print('@@ 同じ場所を使う面が多い升 %.0f%%' % ((g > 3).sum() / max(1, (g > 0).sum()) * 100))
def px(n): im = bpy.data.images.load(str(src / n)); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(h, w, 4)
met, rgh = px(f'{name}_Metallic.png')[..., 0], px(f'{name}_Roughness.png')[..., 0]; mk = np.dstack([met, np.ones_like(met), met * 0, 1 - rgh]).astype(np.float32); h, w = met.shape
im = bpy.data.images.new('m', w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(mk.ravel()); im.filepath_raw = str(out / f'{name}_Mask.png'); im.file_format = 'PNG'; im.save()
import shutil; shutil.copy(src / f'{name}_BaseColor.png', out / f'{name}_Albedo.png'); shutil.copy(src / f'{name}_Normal.png', out / f'{name}_Normal.png')
sys.path.insert(0, str(pathlib.Path(__file__).parent)); import gunfix; FX = gunfix.setup(name, ms, out)   # 作りの粗だけを消す。外の形は変えない
# 半回転して前を -Y に。部品の原点（軸）はそのまま運ぶ
R = Matrix.Rotation(math.pi, 4, 'Z'); dg = bpy.context.evaluated_depsgraph_get(); root = bpy.data.objects.new(name, None); sc.collection.objects.link(root); keep = [root]; copies = []
for o in ms:
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg); W = o.matrix_world.copy(); t = W.translation.copy(); gunfix.apply(FX, o.name, me, W.copy()); W.translation = (0, 0, 0); me.transform(R @ W); q = bpy.data.objects.new('p', me); nm = o.name; o.name = nm + '_src'; q.name = nm; sc.collection.objects.link(q); q.location = R @ t; q.parent = root; keep.append(q); copies.append(q)
for o in es: nm = o.name; t = Vector(gunfix.MARK.get(name, {}).get(nm) or o.matrix_world.translation); o.name = nm + '_src'; e = bpy.data.objects.new(nm, None); sc.collection.objects.link(e); e.location = R @ t; e.parent = root; keep.append(e)
bpy.context.view_layer.update(); bpy.ops.object.select_all(action='DESELECT'); fs = []
for q in copies: f = q.copy(); f.data = q.data.copy(); f.parent = None; sc.collection.objects.link(f); f.data.transform(Matrix.Translation(q.location)); f.location = (0, 0, 0); f.select_set(True); fs.append(f)
bpy.context.view_layer.objects.active = fs[0]; bpy.ops.object.join(); far = bpy.context.view_layer.objects.active; m = far.modifiers.new('d', 'DECIMATE'); m.ratio = 1500 / tri(far); m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); far.data.has_custom_normals and bpy.ops.mesh.customdata_custom_splitnormals_clear(); far.data.polygons.foreach_set('use_smooth', [True] * len(far.data.polygons)); far.data.set_sharp_from_angle(angle=math.radians(38)); far.name = 'far'; far.parent = root; keep.append(far); print('@@ 遠い形', tri(far))
bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in keep]; bpy.ops.export_scene.fbx(filepath=str(out / f'{name}.fbx'), use_selection=True, object_types={'MESH', 'EMPTY'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', use_tspace=True, add_leaf_bones=False, bake_anim=False); print('@@ 書き出し')
