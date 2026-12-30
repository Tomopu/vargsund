"""形の検査。全 LOD で、基本・口を開ける・首をひねる・腕を下ろす の各姿勢について、
辺が元の3倍より伸びた三角形、髪の三角形で頭以外の骨に影響されるもの、UV が画像上で異常に長い三角形を数える。"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from preview_characters import *
bad_all = 0
for name in sys.argv[sys.argv.index('--') + 1:]:
    bpy.ops.wm.open_mainfile(filepath=f'{ROOT}/Tools/characters/work/{name}.blend'); arm = bpy.data.objects['Rig']
    def turn(b, a, ax): pb = arm.pose.bones['Bip01 ' + b]; m = pb.matrix.copy(); p = m.translation.copy(); pb.matrix = Matrix.Translation(p) @ Matrix.Rotation(math.radians(a), 4, ax) @ Matrix.Translation(-p) @ m; bpy.context.view_layer.update()
    for i in range(3):
        o = bpy.data.objects[f'{name}_LOD{i}']; d = o.data; T = np.array([list(p.vertices)[:3] for p in d.polygons]); c0 = np.array([v.co[:] for v in d.vertices]); L0 = np.stack([np.linalg.norm(c0[T[:, a]] - c0[T[:, b]], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 1); gi = {g.index: g.name for g in o.vertex_groups}
        at = d.attributes.get('card'); card = np.array([x.value for x in at.data]) > 0 if at else np.zeros(len(T), bool); hv = set(T[card].ravel()); hb = sum(1 for t in T[card] if any(gi[g.group] != 'Bip01 Head' and g.weight > .001 for v in t for g in d.vertices[v].groups))
        wbad = sum(1 for v in d.vertices if abs(sum(q.weight for q in v.groups) - 1) > .002 or len([q for q in v.groups if q.weight > 0]) > 4); uv = np.array([x.uv[:] for x in d.uv_layers[0].data]); U = np.array([[uv[l] for l in list(p.loop_indices)[:3]] for p in d.polygons]); U0 = np.stack([np.linalg.norm(U[:, a] - U[:, b], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 1); ratio = U0.max(1) / np.maximum(L0.max(1), 1e-6); uvbad = int(((ratio > np.median(ratio[~card]) * 12) & ~card).sum()); out = {}
        for pn, mv in (('基本', ()), ('口', (('MJaw', 16, 'X'),)), ('首', (('Neck', 25, 'Z'), ('Head', 30, 'Z'))), ('腕', (('L UpperArm', 40, 'Y'), ('R UpperArm', -40, 'Y')))):
            for b in arm.pose.bones: b.matrix_basis = Matrix()
            bpy.context.view_layer.update(); [turn(*q) for q in mv]; e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data; c = np.array([v.co[:] for v in e.vertices]); L1 = np.stack([np.linalg.norm(c[T[:, a]] - c[T[:, b]], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 1); w = ((L1 > 3 * L0) & (L1 > .004)).any(1); lip = np.linalg.norm(c0[T].mean(1) - np.array(arm.data.bones['Bip01 MJaw'].head_local) - [0, -.09, -.01], axis=1) < .045; out[pn] = int((w & ~lip).sum()); inner = int((w & lip).sum()); out[pn] = (out[pn], inner) if inner else out[pn]
        for b in arm.pose.bones: b.matrix_basis = Matrix()
        bad_all += wbad + sum(v[0] if isinstance(v, tuple) else v for v in out.values()) + hb + uvbad; print('@@', o.name, '3倍超の伸び（組の2つ目は唇の内側＝口が開く所）', out, '頭以外に動く髪', hb, 'UV の異常', uvbad, '重みの合計が1でない頂点', wbad)
print('@@ 合計', bad_all)
