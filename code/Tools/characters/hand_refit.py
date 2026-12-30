"""焼き終えた近接の手と袖の、重みと隠れる面だけを直して書き出し直す（画像はそのまま使える）。
  blender -b work/stage_close/<人物>/close.blend --python hand_refit.py -- <人物>"""
import bpy, bmesh, os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tailor as T, close_hands as H, hand_bake as HB, twist_bones as TW
who = sys.argv[-1]; out = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'work', 'stage_close', who); arm = T.rig(); J = T.joints(arm); G = HB.setup(J, int(who.endswith('F'))); L = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith('Close_')]; assert len(L) == 12, len(L)
for part in ('Skin', 'Glove'):                                                # 1つだけ焼き直した形があれば、左右とも差し替える
    p = f'{out}/new_Close_{part}_L.blend'
    if not os.path.exists(p): continue
    with bpy.data.libraries.load(p) as (a, b): b.objects = [f'Close_{part}_L']
    q = b.objects[0]; bpy.context.scene.collection.objects.link(q)
    for side in 'LR': o = next(x for x in L if x.name == f'Close_{part}_{side}'); L.remove(o); bpy.data.objects.remove(o)
    q.name = q.data.name = f'Close_{part}_L'; q.data.uv_layers[0].name = 'UVMap'; r = HB.mirror(q); L += [q, r]
    for o in (q, r): o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get('m_' + part) or bpy.data.materials.new('m_' + part)); o.parent = arm; m = o.modifiers.new('a', 'ARMATURE'); m.object = arm; o.data.shade_smooth()
    print('@@ 差し替えた', part, flush=True)
BACK = dict(knit=.046, wool=.034, oil=.034, cuff=.022); FW = ((-.05, 0, .022, .055, .100, .150, .220, .30), (.0292, .0292, .0278, .0300, .0345, .0385, .0425, .0440))
for o in L:
    kind, side = o.name.split('_')[1:]; s = 1 if side == 'L' else -1
    if kind in BACK:                                                          # 腕を前へ伸ばすと袖は手首から上がる。引いた分だけ太い所へ来るので、腕の太さの比で広げる
        c = T.co_of(o.data); c[:, 0] *= s; r = c - G['W']; t = -(r @ G['fa']); ax = r + t[:, None] * G['fa']; k = np.interp(t + BACK[kind], FW[0], FW[1]) / np.interp(t, FW[0], FW[1]); c = G['W'] + ax * k[:, None] - G['fa'] * (t + BACK[kind])[:, None]; c[:, 0] *= s; T.set_co(o.data, c)
    c = T.co_of(o.data); c[:, 0] *= s; t = (c - G['W']) @ G['fa']; b = np.clip((t + .020) / .034, 0, 1); b = b * b * (3 - 2 * b)      # 手首の曲がりを、肌と袖で同じ式にして、曲げても間が開かないようにする
    if kind in ('Skin', 'Glove'):
        nm, R = H.weights(c, G); wrist = t < .014; R[wrist] = 0; R[wrist, 0], R[wrist, 1] = 1 - b[wrist], b[wrist]
    else: nm, R = ['Forearm', 'Hand'], np.c_[1 - b, b]
    o.vertex_groups.clear(); T.bind(o, [f'Bip01 {side} ' + x for x in nm], R)
    if kind in ('Skin', 'Glove'):                                             # 袖の口から 2cm より奥は、どの袖でも必ず隠れるので消す
        bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); lim = -.066 if kind == 'Skin' else -.062; bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(t[v.index] < lim for v in f.verts)], context='FACES'); bm.to_mesh(o.data); bm.free()
    if kind == 'knit':                                                        # 口まわりに、曲げた分のゆとり
        c = T.co_of(o.data); q = c.copy(); q[:, 0] *= s; r = q - G['W']; ax = r - (r @ G['fa'])[:, None] * G['fa']; k = np.exp(-((r @ G['fa'] + .052) / .026) ** 2); q += ax / np.maximum(np.linalg.norm(ax, axis=1), 1e-6)[:, None] * (.0016 * k)[:, None]; q[:, 0] *= s; T.set_co(o.data, q)
    print('@@', o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), flush=True)
TW.bones(arm); print('@@ ねじれの骨へ移した点', sum(TW.share(o, J) for o in L), flush=True)
[o.select_set(o in L or o == arm) for o in bpy.data.objects]
bpy.ops.export_scene.fbx(filepath=out + '/close.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False, mesh_smooth_type='OFF', apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL'); open(out + '/ready', 'w').close()
