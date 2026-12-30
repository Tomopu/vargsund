"""前腕のねじれ用の補助の骨を2本ずつ足し、前腕の重みを、ひじから手首へ少しずつ移す。画像は焼き直さない。
  体と服: blender -b work/<人物>.blend --python twist_bones.py -- <人物>      （work/stage/<人物>/<人物>.fbx と ready を出す）"""
import bpy, os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tailor as T
PARTS = ((1, .45), (2, .90))          # 骨の番号と、前腕の中の場所（＝手首の回転を受け持つ割合）。ForearmTwist.cs と同じ値

def bones(arm):
    if 'Bip01 L ForeTwist1' in arm.data.bones: return
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); E = arm.data.edit_bones
    for s in 'LR':
        f, h = E[f'Bip01 {s} Forearm'], E[f'Bip01 {s} Hand']; a, d = f.head.copy(), h.head - f.head
        for i, t in PARTS: b = E.new(f'Bip01 {s} ForeTwist{i}'); b.head = a + d * t; b.tail = b.head + (f.tail - f.head).normalized() * .03; b.roll = f.roll; b.parent = f; b.use_connect = False; b.use_deform = True
    bpy.ops.object.mode_set(mode='OBJECT')

def share(o, J):
    """前腕の重みを、場所に応じて 前腕・補助1・補助2 に分ける。"""
    n = 0; c = T.co_of(o.data)
    for s in 'LR':
        g = o.vertex_groups.get(f'Bip01 {s} Forearm')
        if g is None: continue
        A, W = np.array(J[f'{s} Forearm']), np.array(J[f'{s} Hand']); d = W - A; G = [o.vertex_groups.get(f'Bip01 {s} ForeTwist{i}') or o.vertex_groups.new(name=f'Bip01 {s} ForeTwist{i}') for i, _ in PARTS]; P = [0.] + [t for _, t in PARTS]
        for v in o.data.vertices:
            w = next((x.weight for x in v.groups if x.group == g.index), 0)
            if w <= 0: continue
            t = float(np.clip((c[v.index] - A) @ d / (d @ d), 0, P[-1])); k = np.interp(t, P, [0, 1, 2]); q = [max(0, 1 - abs(k - i)) * w for i in range(3)]; n += 1
            g.add([v.index], q[0], 'REPLACE') if q[0] > 1e-4 else g.remove([v.index]); [G[i].add([v.index], q[i + 1], 'REPLACE') for i in range(2) if q[i + 1] > 1e-4]
    return n

def export(path, arm, L):
    [o.select_set(o == arm or o in L) for o in bpy.data.objects]; bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False, mesh_smooth_type='OFF', use_tspace=False, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL')

if __name__ == '__main__':
    n = sys.argv[-1]; d = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'work', 'stage', n); os.makedirs(d, exist_ok=True); arm = T.rig(); J = T.joints(arm); L = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith(n + '_')]; import shoulder_bones as SB, collar_fit as CF; [print('@@ 襟', o.name, k, '点', flush=True) for o in L if (k := CF.fit(o))]; bones(arm); SB.bones(arm); print('@@', n, '部品', len(L), '移した点', sum(share(o, J) for o in L), '骨', len(arm.data.bones), flush=True)
    for o in L: k, lost = SB.share(o, J); k and print('@@ 肩', o.name, k, '点、4本に絞って落とした重みの最大', round(lost, 3), flush=True)
    export(f'{d}/{n}.fbx', arm, L); open(d + '/ready', 'w').close()
