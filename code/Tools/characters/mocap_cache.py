"""Rocketbox の動き27個を、骨ごとの世界の向き＋腰の位置＋前進量にして work/mocap/*.npz へ保存する。"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from rb import *
D = f'{ROOT}/Tools/characters/work/mocap'; os.makedirs(D, exist_ok=True)
for f in sorted(glob.glob(f'{RB}/Animations/*/*.fbx')):
    n = os.path.basename(f)[:-8]; reset(); bpy.ops.import_scene.fbx(filepath=f); a = bpy.data.objects['Bip01']; h = bpy.data.objects.get('MotionExtractionHelper'); s = bpy.context.scene
    f0, f1 = map(int, a.animation_data.action.frame_range); names = [b.name for b in a.pose.bones if b.name.startswith('Bip01')]; R = np.zeros((f1 - f0 + 1, len(names), 3, 3), np.float32); X = np.zeros((f1 - f0 + 1, len(names), 3), np.float32); H = np.zeros((f1 - f0 + 1, 4), np.float32)
    for i, fr in enumerate(range(f0, f1 + 1)):
        s.frame_set(fr); W = a.matrix_world
        for j, b in enumerate(names): m = W @ a.pose.bones[b].matrix; R[i, j] = np.array(m.to_3x3().normalized()); X[i, j] = m.translation
        if h: H[i, :3] = h.matrix_world.translation; H[i, 3] = h.matrix_world.to_euler().z
    np.savez_compressed(f'{D}/{n}.npz', names=np.array(names), R=R, X=X, H=H); print('@@', n, R.shape, H[-1].round(2))
