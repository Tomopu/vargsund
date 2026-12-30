"""焼いた上着（tailor_bake.py の出力）を人物に着せて、ゲーム用の fbx を書き出す。身頃は体から、襟・下襟・前立て・蓋・ボタンは真下の身頃から重みを写す（別々に動いて離れたり突き抜けたりしないように）。
  blender -b work/<人物>.blend --python coat_in.py -- <人物> <焼いた物の頭> <出力.fbx>"""
import bpy, os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils.kdtree import KDTree
import tailor as T, collar_fit as CF, twist_bones as TW, shoulder_bones as SB

def four(W):
    k = np.argsort(-W, 1)[:, 4:]; np.put_along_axis(W, k, 0, 1); return W / np.maximum(W.sum(1, keepdims=True), 1e-9)

def wear(who, head, item='wool_coat'):
    arm = T.rig(); o = bpy.data.objects[f'{who}_Wear_{item}']; body = T.body_of(arm); names = [g.name for g in body.vertex_groups]
    with bpy.data.libraries.load(head + '.blend') as (a, b): b.objects = ['low']
    d = b.objects[0].data.copy(); d.transform(b.objects[0].matrix_world); d.uv_layers[0].name = 'UVMap'; mat = o.data.materials[0]; d.materials.clear(); d.materials.append(mat); c = T.co_of(d); e = T.edges(d)
    W = T.spread(T.co_of(body.data), T.weights_of(body, names), T.polys(body.data), c, e, 10); I = CF.islands(d); trunk = I[0]; kd = KDTree(len(trunk)); [kd.insert(c[i], i) for i in trunk]; kd.balance(); small = 0
    for J in I[1:]:
        for i in J:
            near = kd.find_n(c[i], 4); s = np.array([1 / (q[2] + .003) for q in near]); W[i] = (W[[q[1] for q in near]] * s[:, None]).sum(0) / s.sum()
        if np.ptp(c[J], 0).max() < .035: W[J] = W[J].mean(0); small += 1      # ボタンは硬いまま動く
        else:
            on = np.zeros(len(c), bool); on[J] = True; q = e[on[e[:, 0]]]; W[J] = T.blur(W, q, 3)[J]
    print('@@ 着せた', len(c), '点', '部品', len(I), 'ボタン', small, flush=True); o.vertex_groups.clear(); o.data = d; T.bind(o, names, four(W)); bpy.data.objects.remove(body); return arm

if __name__ == '__main__':
    who, head, out = sys.argv[sys.argv.index('--') + 1:][:3]; arm = wear(who, head); J = T.joints(arm); L = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith(who + '_')]; [CF.fit(o) for o in L if 'wool_coat' not in o.name]; TW.bones(arm); SB.bones(arm); [TW.share(o, J) for o in L]
    for o in L: k, lost = SB.share(o, J); 'wool_coat' in o.name and print('@@ 肩', k, '点、落とした重みの最大', round(lost, 3), flush=True)
    TW.export(out, arm, L); print('@@ 書いた', out, len(L), '部品', flush=True)
