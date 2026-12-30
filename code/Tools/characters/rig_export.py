import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from rb import *
bpy.ops.wm.open_mainfile(filepath=f'{ROOT}/Tools/characters/work/{sys.argv[-1]}.blend'); a = bpy.data.objects['Rig']; B = []
def walk(b):
    B.append(b); [walk(c) for c in b.children]
walk(next(b for b in a.data.bones if b.parent is None)); n = [b.name.replace('Bip01 ', '') for b in B]
np.savez(f'{ROOT}/Tools/characters/work/rig.npz', names=np.array(n), full=np.array([b.name for b in B]), par=np.array([-1 if b.parent is None else B.index(b.parent) for b in B]), head=np.array([(a.matrix_world @ b.matrix_local).translation[:] for b in B]), rest=np.array([np.array((a.matrix_world @ b.matrix_local).to_3x3().normalized()) for b in B]))
print('@@', len(B), [b.name for b in a.data.bones if b.parent is None])
for s in 'LR': m = a.data.bones[f'Socket_{s}Hand'].matrix_local; print('@@', s, 'grip', [round(x, 3) for x in m.translation], '棒の先', [round(x, 2) for x in m.col[1][:3]], '手のひら', [round(x, 2) for x in m.col[2][:3]])
