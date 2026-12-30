"""肩の補助の骨を片側3本ずつ足し、上腕の重みを分ける。画像は焼き直さない。twist_bones.py から呼ぶ。
  UpTwist1（付け根）・UpTwist2（中ほど）: UpperArm の子。上腕のねじれを、付け根では全部、中ほどでは半分戻す
  ShoulderSwing: Clavicle の子で、位置は上腕の頭。腕の振りの半分だけ回り、肩の丸みを保つ（ShoulderTwist.cs と組）"""
import bpy, numpy as np
import tailor as T
MOST = 4                                       # 1点に効く骨の本数

def bones(arm):
    if 'Bip01 L UpTwist1' in arm.data.bones: return
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); E = arm.data.edit_bones
    for s in 'LR':
        u = E[f'Bip01 {s} UpperArm']; c = E[f'Bip01 {s} Clavicle']; d = (u.tail - u.head).normalized() * .04
        for n, p in (('UpTwist1', u), ('UpTwist2', u), ('ShoulderSwing', c)): b = E.new(f'Bip01 {s} {n}'); b.head = u.head; b.tail = u.head + d; b.roll = u.roll; b.parent = p; b.use_connect = False; b.use_deform = True
    bpy.ops.object.mode_set(mode='OBJECT')

def share(o, J):
    c = T.co_of(o.data); name = {g.index: g.name for g in o.vertex_groups}; n = 0; lost = 0.
    if not any(f'Bip01 {s} UpperArm' in o.vertex_groups for s in 'LR'): return 0, 0.
    for s in 'LR':
        for x in ('UpTwist1', 'UpTwist2', 'ShoulderSwing'): o.vertex_groups.get(f'Bip01 {s} {x}') or o.vertex_groups.new(name=f'Bip01 {s} {x}')
    for v in o.data.vertices:
        W = {name[g.group]: g.weight for g in v.groups if g.weight > 1e-5 and g.group in name}; first = dict(W)
        for s in 'LR':
            U = f'Bip01 {s} UpperArm'; w = W.get(U, 0)
            if w <= 0: continue
            h, e = np.array(J[f'{s} UpperArm']), np.array(J[f'{s} Forearm']); d = e - h; t = float(np.clip(((c[v.index] - h) @ d / (d @ d) - .08) / .84, 0, 1)); a, z = max(0, 1 - 2 * t), max(0, 2 * t - 1); P = {f'Bip01 {s} UpTwist1': a, f'Bip01 {s} UpTwist2': 1 - a - z, U: z}
            B = {k: x for k, x in W.items() if any(q in k for q in ('Clavicle', 'Spine', 'Neck'))}; tb = sum(B.values()); x = .8 * min(w, tb)
            for k, q in P.items(): W[k] = (w - x) * q
            if x > 0:
                for k, q in B.items(): W[k] = q * (1 - x / tb)
                W[f'Bip01 {s} ShoulderSwing'] = 2 * x
        if W == first: continue
        K = sorted((k for k in W if W[k] > 1e-4), key=lambda k: -W[k]); cut = sum(W[k] for k in K[MOST:]); lost = max(lost, cut); K = K[:MOST]; tot = sum(W[k] for k in K); n += 1
        for k in first:
            if k not in K: o.vertex_groups[k].remove([v.index])
        for k in K: o.vertex_groups[k].add([v.index], W[k] / tot, 'REPLACE')
    return n, lost
