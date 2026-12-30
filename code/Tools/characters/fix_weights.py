"""保存済みの人物の全 LOD で、重みを1頂点4本・合計1に整え、FBX を書き出し直す（画像はそのまま）。"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from rb import *
def tidy(o):
    bpy.context.view_layer.objects.active = o; [x.select_set(x == o) for x in bpy.data.objects]
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4); bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
def export(name, arm, L):
    [o.select_set(o == arm or o in L) for o in bpy.data.objects]
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/{name}/{name}.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False, mesh_smooth_type='OFF', use_tspace=False,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL')
if __name__ == '__main__':
    for n in sys.argv[sys.argv.index('--') + 1:]:
        f = f'{ROOT}/Tools/characters/work/{n}.blend'; bpy.ops.wm.open_mainfile(filepath=f); arm = bpy.data.objects['Rig']; L = [o for o in bpy.data.objects if o.type == 'MESH']
        for o in L: tidy(o)
        bpy.ops.wm.save_as_mainfile(filepath=f, compress=True); export(n, arm, L); print('@@', n, len(L))
