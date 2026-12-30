"""横から見た全体の釣り合いを、形から測って目安の表と比べる: blender -b -P balance.py -- 名前...
目安は、その種類の銃に広く共通する寸法（mm）。形から読むのは、部品の外形と、縦に切った時の上下の幅。"""
import sys, pathlib; sys.path.insert(0, str(pathlib.Path(__file__).parent)); import bpy, math
bpy.ops.wm.read_factory_settings(use_empty=True)
from kit import *; import handguns, longguns, rifles
WANT = {   # (項目, 目安, 許す差 %)。st = 銃床, gr = 握り, fo = 先台
 'sniper': dict(全長=(1180, 3), 銃身=(660, 3), 引き金まで=(345, 5), 肩当ての高さ=(135, 12), 機関部の高さ=(66, 15), 先台の高さ=(46, 15), 先台の先=(800, 6), 弾倉の前後=(76, 12), 弾倉の出=(52, 25), 握りの前後=(46, 15), 銃身の太さ=(22, 15)),
 'assault_ar': dict(全長=(838, 3), 銃身=(368, 3), 引き金まで=(340, 5), 肩当ての高さ=(132, 12), 機関部の高さ=(100, 12), 先台の高さ=(54, 15), 先台の先=(640, 6), 弾倉の前後=(62, 12), 弾倉の出=(118, 15), 握りの前後=(42, 18), 照準の高さ=(66, 5)),
 'smg': dict(全長=(680, 3), 銃身=(225, 3), 引き金まで=(318, 6), 肩当ての高さ=(122, 12), 機関部の高さ=(60, 15), 先台の高さ=(50, 15), 先台の先=(606, 6), 弾倉の前後=(40, 15), 弾倉の出=(140, 20), 握りの前後=(46, 18), 照準の高さ=(60, 8)),
 'shotgun_pump': dict(全長=(1029, 3), 銃身=(508, 3), 引き金まで=(356, 4), 肩当ての高さ=(130, 10), 機関部の高さ=(64, 10), 先台の高さ=(43, 12), 先台の先=(752, 6), くびれの太さ=(44, 22), 銃身の太さ=(21.5, 8)),
 'shotgun_double': dict(全長=(1130, 3), 銃身=(711, 3), 引き金まで=(368, 5), 肩当ての高さ=(127, 10), 機関部の高さ=(52, 15), 先台の高さ=(30, 25), 先台の先=(659, 6), くびれの太さ=(43, 20), 銃身の太さ=(21.5, 8)),
 'rifle': dict(全長=(1067, 3), 銃身=(559, 3), 引き金まで=(343, 5), 肩当ての高さ=(126, 10), 先台の先=(738, 8), くびれの太さ=(52, 25), 銃身の太さ=(17, 15))}
AT = {'sniper': dict(機関部=505, 握り=-105, 先台=640, 銃身=1000), 'assault_ar': dict(機関部=410, 握り=-100, 先台=550, 銃身=0), 'smg': dict(機関部=368, 握り=-100, 先台=530, 銃身=0), 'shotgun_pump': dict(機関部=440, 先台=666, くびれ=(280, 316), 銃身=900), 'shotgun_double': dict(機関部=414, 先台=560, くびれ=(270, 330), 銃身=1000), 'rifle': dict(先台=600, くびれ=(270, 325), 銃身=950)}
bad = 0; materials()
for n in sys.argv[sys.argv.index('--') + 1:]:
    g = next(getattr(m, n) for m in (handguns, longguns, rifles) if hasattr(m, n))().finish(); P = {}
    for o in g.parts.values(): P.setdefault(o['group'], []).append(o)
    def slab(x, gs=None, mats=None):   # x で切った時の下端と上端
        zs = []
        for o in g.parts.values():
            if (gs and o['group'] not in gs) or (mats and o.data.materials[0].name not in mats): continue
            for e in o.data.edges:
                a, b = (o.data.vertices[i].co for i in e.vertices)
                if (a.x - x) * (b.x - x) <= 0 and a.x != b.x: zs.append(a.z + (b.z - a.z) * (x - a.x) / (b.x - a.x))
        return (min(zs), max(zs)) if zs else (0, 0)
    def row(z, x0, x1):   # z で切った時の前後
        xs = [a.x + (b.x - a.x) * (z - a.z) / (b.z - a.z) for o in P['body'] for e in o.data.edges for a, b in [[o.data.vertices[i].co for i in e.vertices]] if (a.z - z) * (b.z - z) <= 0 and a.z != b.z]; xs = [x for x in xs if x0 < x < x1]; return max(xs) - min(xs)
    a, b = g.bounds(); w = WANT[n]; t = AT[n]; m = {'全長': b.x - a.x, '銃身': g.barrel}; q = g.bounds('trigger'); m['引き金まで'] = (q[0].x + q[1].x) / 2 - a.x; s = slab(a.x + 22); m['肩当ての高さ'] = s[1] - s[0]
    if '機関部' in t: s = slab(t['機関部'], ['body', 'bolt'], ('park',) if n == 'smg' else None); m['機関部の高さ'] = s[1] - s[0]
    if 'magazine' in P: q = g.bounds('magazine'); s = slab(0); lo = min(v.co.z for o in P['magazine'] for v in o.data.vertices); wl = {'sniper': -66, 'assault_ar': -62, 'smg': -48}[n]; m['弾倉の出'] = wl - lo; xs = [v.co.x for o in P['magazine'] for v in o.data.vertices if v.co.z > wl - 12]; m['弾倉の前後'] = max(xs) - min(xs)
    if '握り' in t: gx = g.marks['grip'].x; m['握りの前後'] = row(t['握り'], gx - 60, gx + 50)
    if '先台' in t:
        gs = ['pump'] if 'pump' in P else ['barrels'] if 'barrels' in P else ['body']; s = slab(t['先台'], gs, ('wood',) if n.startswith('shotgun') or n == 'rifle' else ('polymer',) if n in ('smg', 'assault_ar') else None); m['先台の高さ'] = s[1] - s[0]
        fo = [v.co.x for o in g.parts.values() if o['group'] in gs and o.data.materials[0].name in ('wood', 'polymer', 'alloy') for v in o.data.vertices if v.co.z < 15 and v.co.x < 830]; m['先台の先'] = max(fo)
    if 'くびれ' in t: m['くびれの太さ'] = min((lambda s: s[1] - s[0])(slab(x, ['body'], ('wood',))) for x in range(*t['くびれ'], 3))   # 一番細い所
    if t.get('銃身'): s = slab(t['銃身'], ['barrel', 'barrels']); m['銃身の太さ'] = s[1] - s[0]
    if 'sight_front' in g.marks: m['照準の高さ'] = g.marks['sight_front'].z
    for k, (v, tol) in w.items(): d = (m[k] / v - 1) * 100; ok = abs(d) <= tol; bad += not ok; print('釣り合い', n, k, '%.0f / 目安 %.0f（%+.0f%%）' % (m[k], v, d), '' if ok else '← 直す')
print('外れ', bad)
