"""届いた構え（SourceAssets/anim_astra_hold/out）から、ゲームで使う値だけを work/holds.json にまとめる。体と手の向きは holds.json、ひじ・ひざ・足の位置は fbx から取り、両者の手首の位置が合うことを確かめる。元の素材は読むだけ。
  blender -b --factory-startup --python-exit-code 1 -P hold_export.py -- rifle assault_ak"""
import bpy, json, os, sys
from mathutils import Vector as V, Quaternion as Q
H = os.path.dirname(os.path.abspath(__file__)); D = os.path.join(H, '..', '..', 'SourceAssets', 'anim_astra_hold', 'out'); J = json.load(open(D + '/holds.json'))['poses']; ids = sys.argv[sys.argv.index('--') + 1:]
BODY = ('Pelvis', 'Spine', 'Spine1', 'Spine2', 'Neck', 'Head', 'L Clavicle', 'R Clavicle'); JOINT = ('L UpperArm', 'L Forearm', 'L Hand', 'R UpperArm', 'R Forearm', 'R Hand', 'L Thigh', 'L Calf', 'L Foot', 'R Thigh', 'R Calf', 'R Foot')
xyz = lambda v: dict(x=round(v[0], 6), y=round(v[1], 6), z=round(v[2], 6)); quat = lambda q: dict(x=q[0], y=q[1], z=q[2], w=q[3]); out = []
for who in ('SurvivorM', 'SurvivorF'):
    for gun in ids:
        for mode in ('aim', 'ready'):
            key = f'{who}/Hold_{gun}_{mode}'
            if key not in J: continue
            p = J[key]; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{D}/fbx/{key}.fbx', use_anim=True); arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); bpy.context.scene.frame_set(1); bpy.context.view_layer.update()
            wf = p['worldFromGrip']['unity']; gp, gq = V(wf['pos']), Q((wf['rot'][3], *wf['rot'][:3])); at = {n: arm.matrix_world @ arm.pose.bones['Bip01 ' + n].head for n in JOINT}; uni = {n: V((-v.x, v.z, -v.y)) for n, v in at.items()}      # 人物の足もとから見た位置
            miss = max((uni[f'{s} Hand'] - (gp + gq @ V(p[k]['unity']['pos']))).length for s, k in (('R', 'right'), ('L', 'left'))) * 1000; print('@@', key, f'手首の食い違い {miss:.2f}mm', '肩幅', round((uni['L UpperArm'] - uni['R UpperArm']).length, 3), '足', [round(x, 3) for x in uni['L Foot']], [round(x, 3) for x in uni['R Foot']], flush=True); assert miss < 2, key
            r, l = p['right']['unity'], p['left']['unity']; body = [p['body'][n]['unity'] for n in BODY]
            out.append(dict(who=who, gun=gun, mode=mode, gunPos=xyz(gp), gunRot=quat(wf['rot']), bodyPos=[xyz(gp + gq @ V(b['pos'])) for b in body], bodyRot=[quat((lambda q: (q.x, q.y, q.z, q.w))(gq @ Q((b['rot'][3], *b['rot'][:3])))) for b in body], joints=[xyz(uni[n]) for n in JOINT], support=xyz(p['support']['unity']), eyeBack=p.get('eyeBackMm', 0) / 1000,
                            rightPos=xyz(r['pos']), rightRot=quat(r['rot']), rightFingers=[quat(q) for q in r['fingers']], safe=[quat(q) for q in r['safe']], leftPos=xyz(l['pos']), leftRot=quat(l['rot']), leftFingers=[quat(q) for q in l['fingers']]))
json.dump(dict(body=BODY, joint=JOINT, poses=out), open(H + '/work/holds.json', 'w')); print('@@ 書いた', len(out), flush=True)
