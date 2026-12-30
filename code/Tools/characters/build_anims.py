"""動きを骨へ焼き、1つ1ファイルの FBX と連続画像を書き出す。
  blender -b --python build_anims.py -- [export|sheet|all] [名前の一部 ...]   床へのめり込みと左右の手の間隔も測る。"""
import sys, os, json, subprocess; sys.path.insert(0, os.path.dirname(__file__))
from preview_characters import *
import clips as C, clips2 as C2, anim_core as AC
A = sys.argv[sys.argv.index('--') + 1:]; mode = A[0]; pick = A[1:]
z_ = np.load(f'{ROOT}/Tools/characters/work/rig.npz', allow_pickle=True); g = AC.Rig(f'{ROOT}/Tools/characters/work/rig.npz'); full = [str(x) for x in z_['full']]
NEW = mode == 'new'; mode = 'sheet' if NEW else mode                        # new: 追加した動きだけを作って見る
m = C.Make(g)
if not NEW: C.survivor(m); C.infected(m)
C2.survivor(m); C2.works(m); C2.infected(m)
if not NEW: m.align(['Walk', 'WalkSlow', 'WalkFast', 'Run', 'Sprint', 'WalkInjured', 'RunInjured', 'CrouchWalk']); m.align(['Inf_WalkA', 'Inf_WalkB', 'Inf_WalkC', 'Inf_RunA', 'Inf_RunB', 'Inf_Sprint'], 2)
CL = [c for c in m.out.values() if not pick or any(p == c.name or (p.endswith('*') and c.name.startswith(p[:-1])) for p in pick)]
GEAR = f'{ROOT}/Tools/characters/work/gear/game'; WEP = {'bat': (f'{GEAR}/bat.glb', 'R'), 'hatchet': (f'{GEAR}/hatchet.glb', 'R'), 'pistol': (f'{ROOT}/Tools/design/game/pistol.glb', 'R'), 'rifle': (f'{GEAR}/rifle.glb', 'L'), 'bottle': (f'{ROOT}/SourceAssets/polyhaven/models/plastic_bottle_gallon/plastic_bottle_gallon.gltf', 'R')}      # 形はデザイン担当の独自のもの
OFF = STAGE + '/Animations'; os.makedirs(OFF, exist_ok=True); LIVE = OUT + '/Animations'; rep = {}
def basis(st, i):
    p = g.par[i]; loc = st.R[i] if p < 0 else st.R[p].T @ st.R[i]; r0 = g.rest[i] if p < 0 else g.rest[p].T @ g.rest[i]; return r0.T @ loc
def bake(arm, c):
    if arm.animation_data: arm.animation_data_clear()
    act = bpy.data.actions.new(c.name); arm.animation_data_create(); arm.animation_data.action = act; prev = {}; pb = [arm.pose.bones[n] for n in full]
    for q in pb: q.rotation_mode = 'QUATERNION'; q.matrix_basis = Matrix()
    for k, st in enumerate(c.f):
        for i, q in enumerate(pb):
            if g.names[i].startswith('Socket'): continue
            r = Matrix(basis(st, i).tolist()).to_quaternion()
            if i in prev and prev[i].dot(r) < 0: r.negate()
            prev[i] = r.copy(); q.rotation_quaternion = r; q.keyframe_insert('rotation_quaternion', frame=k + 1)
        pb[0].location = (g.rest[0].T @ (st.pel - g.head[0])).tolist(); pb[0].keyframe_insert('location', frame=k + 1)
    s = bpy.context.scene; s.frame_start = 1; s.frame_end = len(c.f)
def grip_frame(st, k): i = g.idx[f'{k} Hand']; y, z, o = g.grip[k]; R = st.R[i]; return st.X[i] + R @ o, R @ y, R @ z
if mode in ('export', 'all'):
    bpy.ops.wm.open_mainfile(filepath=f'{ROOT}/Tools/characters/work/SurvivorM.blend'); arm = bpy.data.objects['Rig']
    for o in list(bpy.data.objects):
        if o != arm: bpy.data.objects.remove(o)
    keep = bpy.data.objects.new('Keep', None); bpy.context.scene.collection.objects.link(keep)      # 骨組みだけだと Unity が最上位の Rig を省き、人物側と階層が食い違って高さが 165 倍になる
    for c in CL:
        bake(arm, c); arm.select_set(True); keep.select_set(True); bpy.context.view_layer.objects.active = arm
        bpy.ops.export_scene.fbx(filepath=f'{OFF}/{c.name}.fbx', use_selection=True, object_types={'ARMATURE', 'EMPTY'}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1, bake_anim_simplify_factor=0, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL')
        rep[c.name] = dict(name=c.name, sec=round(c.sec, 3), loop=c.loop, speed=round(c.speed, 2), hits=[float(h) for h in c.hits], events=[f'{k}:{v}' for k, v in c.events.items()], weapon=c.weapon or '', slip=round(AC.slip(c.f, getattr(c, 'flow', c.speed))[1], 1), slipBefore=round(getattr(c, 'raw', (0, 0))[1], 1), root=[round(float(v), 4) for v in np.asarray(c.root).ravel()] if c.root is not None else [])
    old = {}
    if os.path.exists(f'{LIVE}/clips.json') and pick: old = {c['name']: c for c in json.load(open(f'{LIVE}/clips.json'))['clips']}
    old.update(rep); json.dump({'clips': list(old.values())}, open(f'{OFF}/clips.json', 'w'), ensure_ascii=False, indent=0); open(f'{OFF}/ready', 'w').close(); print('@@ 書き出し', len(CL))
if mode in ('sheet', 'all', 'pose'):
    for grp in (False, True):
        cs = [c for c in CL if c.name.startswith('Inf_') == grp]
        if not cs: continue
        nm = 'InfectedMedic' if grp else 'SurvivorM'; arm = openc(nm); LOD = bpy.data.objects.get(f'{nm}_LOD0') or bpy.data.objects[f'{nm}_Body_0']
        for o in bpy.data.objects:                                               # 主人公は服ごとの部品なので、体と頭を出す
            if o.type == 'MESH': o.hide_render = o != LOD and not (nm.startswith('Surv') and any(k in o.name for k in ('_Body_', '_Head_')))
        cam = studio(res=(300, 380), bg=(.42, .44, .46)); bpy.ops.mesh.primitive_plane_add(size=30); fl = bpy.context.object; mt = bpy.data.materials.new('fl'); mt.use_nodes = True; mt.node_tree.nodes[0].inputs[0].default_value = (.22, .23, .22, 1); fl.data.materials.append(mt); W = {}
        for k in {c.weapon for c in cs if c.weapon}:
            f = WEP[k][0]; b4 = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=f); e = bpy.data.objects.new('w_' + k, None); bpy.context.scene.collection.objects.link(e); bpy.context.view_layer.update(); L = [o for o in bpy.data.objects if o not in b4 and o != e]
            for o in L:
                o['h'] = 0
                if o.parent is None: M = o.matrix_world.copy(); o.parent = e; o.matrix_world = M
            W[k] = (e, L)
        def fwd(st, y): f = st.r('R Hand') @ g.rest[g.idx['R Hand']].T @ AC.unit(g.head[g.idx['R Finger2']] - g.head[g.idx['R Hand']]); return AC.unit(f - y * (f @ y))
        def place(k, st):
            e, _ = W[k]; p, y, z = grip_frame(st, WEP[k][1]); y, z = AC.unit(y), AC.unit(z); s = 1.
            if k == 'bat': X = np.stack([np.cross(z, y), z, y], 1); t = p + y * .21
            elif k == 'hatchet': f = fwd(st, y); X = np.stack([np.cross(-f, y), -f, y], 1); t = p + y * .01
            elif k == 'pistol': f = fwd(st, y); f = AC.unit(f * .97 + y * -.0); a = AC.unit(np.cross(f, y));  u = np.cross(a, f); X = np.stack([f, np.cross(u, f), u], 1); t = p
            elif k == 'rifle': X = np.stack([y, np.cross(z, y), z], 1); t = p - X @ np.array([.170, 0, -.023])     # 引き金の後ろの細い所を右手が握る
            else: X = np.stack([np.cross(z, y), z, y], 1); s = .42; t = p - y * .07
            e.matrix_world = Matrix.Translation(t.tolist()) @ Matrix(X.tolist()).to_4x4() @ Matrix.Scale(s, 4)
        for c in cs:
            bake(arm, c); n = len(c.f); fr = sorted({int(round(x)) for x in np.linspace(0, n - 1, 10)} | {int(round(h * 30)) for h in c.hits}) if not c.loop else [int(round(x)) for x in np.linspace(0, n - 1, 9)[:-1]]
            for k, (e, L) in W.items():
                for o in L: o.hide_render = bool(o['h']) or k != c.weapon
            if mode == 'pose':                                               # 手と持ち物の合い方を大きく見る
                T = []
                for f in ([0] if c.loop else [int(round(x)) for x in np.linspace(0, n - 1, 6)][1:5]):
                    bpy.context.scene.frame_set(f + 1)
                    if c.weapon: place(c.weapon, c.f[f])
                    ctr = Vector((-.05, -.25, 1.3))
                    for q, d in enumerate(((-1, -.25, .05), (.55, -1, .1), (-.15, .1, 1.2))): look(cam, ctr + Vector(d) * 4, ctr, 110); p = f'{PREV}/anims/_{c.name}{f}_{q}.png'; shot(p, (460, 460)); T.append(p)
                subprocess.run(['magick', 'montage', *T, '-tile', '6x', '-geometry', '+1+1', '-title', c.name, f'{PREV}/anims/pose_{c.name}.jpg']); [os.remove(x) for x in T]; continue
            T = []; low = 9; lowb = None; wide = 'Death' in c.name
            for j, f in enumerate(fr):
                bpy.context.scene.frame_set(f + 1)
                if c.weapon: place(c.weapon, c.f[f])
                bpy.context.view_layer.update(); ev = LOD.evaluated_get(bpy.context.evaluated_depsgraph_get()).data; co = np.empty(len(ev.vertices) * 3); ev.vertices.foreach_get('co', co); zz = co[2::3]; iv = int(zz.argmin()); lowb = (LOD.vertex_groups[max(LOD.data.vertices[iv].groups, key=lambda q: q.weight).group].name, round(f / 30, 2)) if zz[iv] < low else lowb; low = min(low, zz[iv])
                ctr = Vector((0, (.15 if 'Back' in c.name else -.5) if wide else -.1, .6 if wide else .92)); look(cam, ctr + Vector((-1, -.12, .25) if wide else (-.80, -.60, .10)) * 5, ctr, 52 if wide else 78); p = f'{PREV}/anims/_{c.name}{j}.png'; shot(p); q = p[:-4] + 'b.png'
                look(cam, ctr + Vector((.25, -1, .5) if wide else (.18, -1, .06)) * 5, ctr, 52 if wide else 78); shot(q); T.append((p, q, f / 30))
            a = []; [a.extend(['-label', f'{t[2]:.2f}s', t[0]]) for t in T]; a += ['-label', ''] + [t[1] for t in T]; subprocess.run(['magick', 'montage', *a, '-tile', f'{len(T)}x', '-geometry', '+1+1', '-title', c.name, f'{PREV}/anims/{c.name}.jpg']); [os.remove(x) for t in T for x in t[:2]]
            hv = ''
            if c.weapon in ('bat', 'pistol', 'rifle'): d = [np.linalg.norm(grip_frame(st, 'R')[0] - grip_frame(st, 'L')[0]) for st in c.f]; hv = f'両手の間隔 {min(d)*1000:.0f}〜{max(d)*1000:.0f}mm'
            if wide:                                                         # 倒れた後の背中と床のすき間
                gi_ = {q.index: q.name for q in LOD.vertex_groups}; tv = [v.index for v in LOD.data.vertices if any(gi_[q.group] in ('Bip01 Spine1', 'Bip01 Spine2', 'Bip01 Pelvis') and q.weight > .5 for q in v.groups)]; hv += f' 倒れた後の胴と床の間 {co.reshape(-1, 3)[tv, 2].min() * 1000:.0f}mm'
            if c.name.startswith(('Work', 'Sit')) and c.name != 'SitDown':      # 床や水に着くはずの所の高さ
                gi_ = {q.index: q.name for q in LOD.vertex_groups}; mw = [max(v.groups, key=lambda q: q.weight).group if len(v.groups) else -1 for v in LOD.data.vertices]; lows = {}
                for f in fr:
                    bpy.context.scene.frame_set(f + 1); bpy.context.view_layer.update(); ev = LOD.evaluated_get(bpy.context.evaluated_depsgraph_get()).data; z_v = np.empty(len(ev.vertices) * 3); ev.vertices.foreach_get('co', z_v); z_v = z_v[2::3]
                    for i, g_ in enumerate(mw):
                        n_ = gi_.get(g_, ''); k_ = '腰' if 'Pelvis' in n_ or 'Thigh' in n_ else '右すね' if n_ == 'Bip01 R Calf' else '右手' if 'R Hand' in n_ or 'R Finger' in n_ else None
                        if k_: lows[k_] = min(lows.get(k_, 9), z_v[i])
                hv += ' ' + '、'.join(f'{k_} {v_ * 1000:.0f}mm' for k_, v_ in lows.items())
            print('@@', c.name, '床との最小の高さ mm', round(low * 1000, 1), lowb, hv)
