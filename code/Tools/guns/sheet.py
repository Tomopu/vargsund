"""10 丁の並びと近接を撮る: blender -b -P sheet.py -- 出力フォルダ [line|close|check ...]"""
import sys, pathlib, json, time; sys.path.insert(0, str(pathlib.Path(__file__).parent)); import bpy, math
bpy.ops.wm.read_factory_settings(use_empty=True)
from kit import *; import handguns as H, longguns as L, rifles as R, sights as SI, trio as TR
H.pistol_45, H.revolver, R.assault_ak = TR.pistol_45, TR.revolver, TR.assault_ak   # 作り直した版
out = pathlib.Path(sys.argv[sys.argv.index('--') + 1]); what = sys.argv[sys.argv.index('--') + 2:] or ['line', 'close', 'check']; out.mkdir(exist_ok=True)
ROW = [[H.pistol, H.pistol_45, H.revolver], [L.smg, L.shotgun_double], [R.assault_ar, L.shotgun_pump], [R.assault_ak, R.rifle], [None, R.sniper]]
materials(); G = {}
EX = {f.__name__: f().finish() for f in (SI.dot_sight, SI.scope_4x, SI.scope_8x)} if 'eye' in what or 'sights' in what else {}
[setattr(o, 'hide_render', True) for g in EX.values() for o in g.parts.values()]
for f in ([TR.pistol_45, TR.revolver, TR.assault_ak] if 'trio' in what else [f for r in ROW for f in r if f]): g = f().finish(); G[g.name] = g
bpy.context.view_layer.update()
if 'check' in what:
    # 出来た形から測り直す。照準は、柱の先と照門の高さを形そのものから読む
    dg = bpy.context.evaluated_depsgraph_get(); info = {}
    def topz(g, x, y, r=2.2):
        z = [-1e9]
        for o in g.parts.values():
            for v in o.data.vertices:
                if abs(v.co.x - x) < r and abs(v.co.y - y) < 2.1: z.append(v.co.z)
        return max(z)
    for n, g in G.items():
        a, b = g.bounds(); sp = g.spec; m = {'全長': b.x - a.x, '高さ': b.z - a.z, '幅': b.y - a.y, '三角形': g.tris()}; print('検査', n, '全長 %.1f（目標 %s, 差 %+.1f%%）' % (m['全長'], sp['全長'], (m['全長'] / sp['全長'] - 1) * 100), '銃身 %.1f' % g.barrel, '高さ %.1f' % m['高さ'] + (f"（目標 {sp['高さ']}）" if '高さ' in sp else ''), '幅 %.1f' % m['幅'], '三角形', m['三角形'], end=' ')
        if 'sight_front' in g.marks and 'sight_rear' in g.marks: q, p = g.marks['sight_front'], g.marks['sight_rear']; print('照準線の傾き %.3f 度、前の先端 %.2f / 目印 %.2f' % (math.degrees(math.atan2(q.z - p.z, q.x - p.x)), topz(g, q.x + 1, 0), q.z), end='')
        print(); info[n] = {**{k: round(v, 1) for k, v in m.items()}, '目標': sp, '銃身': g.barrel}
    (out / 'info.json').write_text(json.dumps(info, ensure_ascii=False))
# 作っている 3 丁だけなら、ほかは組まない
def clear(): [bpy.data.objects.remove(o) for o in list(bpy.context.scene.collection.objects) if o.type in ('LIGHT', 'CAMERA')]
def show(names): [setattr(o, 'hide_render', n not in names) for n, g in G.items() for o in g.parts.values()]
def shoot(name): bpy.context.scene.render.filepath = str(out / f'{name}.png'); bpy.ops.render.render(write_still=True); print('撮影', name, flush=True)
if 'line' in what:
    show(G); z = 0; WW = 2430; pos = {}
    for r in ROW:
        ns = [(f.__name__ if f else None) for f in r]; hh = max((G[n].bounds()[1].z - G[n].bounds()[0].z) for n in ns if n)
        cols = [WW * .17, WW * .5, WW * .83] if len(r) == 3 else [WW * .245, WW * .745]
        if r[0] is None: cols = [0, WW * .5]
        for c, n in zip(cols, ns):
            if not n: continue
            g = G[n]; a, b = g.bounds(); dz = z - hh / 2 - (a.z + b.z) / 2; [setattr(o, 'location', (c - (a.x + b.x) / 2, 0, dz)) for o in g.parts.values()]; pos[n] = (c, z - hh / 2, (b.x - a.x), (b.z - a.z))
        z -= hh + 100
    Ht = -z + 30; clear(); studio(3000, round(3000 * Ht / WW), WW, (WW / 2, -Ht / 2 + 65), 20); shoot('line'); (out / 'pos.json').write_text(json.dumps(dict(W=WW, H=Ht, top=65, pos=pos)))
    [setattr(o, 'location', (0, 0, 0)) for g in G.values() for o in g.parts.values()]
if 'close' in what:
    only = [w for w in what if w in G] or list(G)
    for n in only:
        g = G[n]; show([n]); small = n in ('pistol', 'pistol_45', 'revolver'); t0, t1 = g.bounds('trigger'); t = (t0 + t1) / 2; gm = g.marks['grip']; f = g.marks.get('sight_front', g.marks['muzzle']); mz = g.marks['muzzle']; rr = g.marks.get('sight_rear') or g.marks.get('rail'); ej = g.marks['eject']
        def view(k, c, d, dist): c = Vector(c); d = Vector(d).normalized(); clear(); studio(900, 600, dist * .62, (c.x, c.z), 20, (c + d * dist, c, 85)); shoot(f'{n}_{k}')
        view('a', ((t.x + gm.x) / 2, 0, (t.z + gm.z) / 2 + (6 if small else 8)), (.28, -1, .10), 330 if small else 430)
        view('b', ((min(f.x, mz.x) + mz.x) / 2 - 12, 0, f.z / 2), (.85, -1, .32), 230 if small else 330 if n in ('assault_ak', 'smg') else 260) if n != 'assault_ar' else view('b', (745, 0, 26), (.75, -1, .28), 460)
        cx = (rr.x + ej.x) / 2 if abs(rr.x - ej.x) < 230 else ej.x; view('c', (cx, 0, max(rr.z, 0) * .5), (-.75, -1, .62), 300 if small else max(430, abs(rr.x - ej.x) * 2.2 + 220))

if 'eye' in what or 'see' in what:
    # スコープは、後ろの口から前まで空いているか、光線で確かめる
    for n, gg in EX.items():
        dg = bpy.context.evaluated_depsgraph_get(); e = gg.marks['eye']; hit = [o.name for o in gg.parts.values() if 'lens' not in o['group'] for y, z in ((0, 0), (5, 0), (-5, 0), (0, 5), (0, -5)) if o.ray_cast(Vector((e.x, y, e.z + z)), Vector((1, 0, 0)), depsgraph=dg)[0]]; print('検査', n, '筒の見通し', '合格' if not hit else '不合格 ' + ' '.join(sorted(set(hit))))
if 'eye' in what:
    # 目の位置から覗いた画。照準の無い狙撃銃は 8 倍のスコープを載せて見る
    for n in ([w for w in what if w in G] or list(G)):
        g = G[n]; show([n]); e = g.marks['eye']; to = (g.marks['sight_front'] - g.marks['sight_rear']).normalized() if 'sight_front' in g.marks and n not in ('shotgun_pump', 'shotgun_double') else Vector((1, 0, 0)); ex = None
        if n in ('shotgun_pump', 'shotgun_double'): to = (g.marks['sight_front'] - e).normalized()
        if n == 'sniper': ex = EX['scope_8x']; r = g.marks['rail']; [(setattr(o, 'location', r), setattr(o, 'hide_render', 'lens' in o['group'])) for o in ex.parts.values()]; e = r + ex.marks['eye']
        clear(); studio(900, 600, 700, (e.x + 250, e.z), 24, (e, e + to * 100, 52)); bpy.context.scene.camera.data.clip_start = 2; shoot(f'{n}_d')
        if ex: [setattr(o, 'hide_render', True) for o in ex.parts.values()]
if 'sights' in what:
    show([]); x = 0
    for n, g in EX.items():
        a, b = g.bounds(); [(setattr(o, 'location', (x - a.x, 0, 0)), setattr(o, 'hide_render', False)) for o in g.parts.values()]; print('検査', n, '全長 %.1f 三角形 %d' % (b.x - a.x, g.tris())); x += b.x - a.x + 45
    clear(); studio(1800, 620, 900, (x / 2, 35), 24, ((x / 2 + 330, -1500, 480), (x / 2 - 10, 0, 32), 62)); shoot('sights')

if 'trio' in what:
    for n in ([w for w in what if w in G] or list(G)):
        g = G[n]; show([n]); a, b = g.bounds(); c = (a + b) / 2; L = b.x - a.x; Ht = b.z - a.z; dst = L * (3.1 if n != 'assault_ak' else 2.6)
        def view(k, d, w, h, lens, off=(0, 0, 0), dist=None): q = c + Vector(off); d = Vector(d).normalized(); clear(); studio(w, h, L * 1.1, (q.x, q.z), 32, (q + d * (dist or dst), q, lens)); shoot(f'{n}_t{k}')
        clear(); studio(1500, round(1500 * max(Ht * 1.12 / (L * 1.08), .30)), L * 1.08, (c.x, c.z), 40); shoot(f'{n}_t1')
        def flip(d): cam = bpy.context.scene.camera; cam.location = c + d * L * 2; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        clear(); studio(900, round(900 * max(Ht * 1.12 / (L * 1.08), .30)), L * 1.08, (c.x, c.z), 32); flip(Vector((0, 1, 0))); [setattr(o, 'location', Vector((o.location.x, -o.location.y, o.location.z))) or setattr(o, 'rotation_euler', (Vector((c.x, 0, c.z)) - o.location).to_track_quat('-Z', 'Y').to_euler()) for o in bpy.context.scene.collection.objects if o.type == 'LIGHT']; shoot(f'{n}_t2')
        clear(); studio(900, 300 if n != 'assault_ak' else 260, L * 1.08, (c.x, c.z), 32); cam = bpy.context.scene.camera; cam.location = (c.x, 0, c.z + L * 2); cam.rotation_euler = (0, 0, 0); shoot(f'{n}_t3')
        view(4, (.80, -1, .34), 900, 600, 85); view(5, (-.85, -1, .55), 900, 600, 85)
        e = g.marks['eye']; to = (g.marks['sight_front'] - g.marks['sight_rear']).normalized(); clear(); studio(900, 600, 700, (e.x + 250, e.z), 32, (e, e + to * 100, 70 if n != 'assault_ak' else 60)); bpy.context.scene.camera.data.clip_start = 2; shoot(f'{n}_t6')
