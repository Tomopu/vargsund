"""確認用: blender -b -P shot.py -- 出力 名前..."""
import sys, pathlib; sys.path.insert(0, str(pathlib.Path(__file__).parent)); import bpy, math
bpy.ops.wm.read_factory_settings(use_empty=True)
from kit import *; import importlib
out, *names = sys.argv[sys.argv.index('--') + 1:]; three = '3d' in names; left = 'left' in names; PX = next((int(n[2:]) for n in names if n.startswith('px')), 1900); names = [n for n in names if n not in ('3d', 'left') and not n.startswith('px')]
materials(); import time; T0 = time.time(); mods = [importlib.import_module(m) for m in ('trio', 'handguns', 'longguns', 'rifles') if (pathlib.Path(__file__).parent / (m + '.py')).exists()]; G = []
for n in names: f = next(getattr(m, n) for m in mods if hasattr(m, n)); g = f().finish(); a, b = g.bounds(); print('形', n, '全長 %.1f 高さ %.1f 幅 %.1f' % tuple((b - a)[i] for i in (0, 2, 1)), '三角形', g.tris()); G.append((g, a, b)); print('  秒 %.0f' % (time.time() - T0), flush=True)
z = 0; W = max((b - a).x for _, a, b in G) * 1.08; H = 0
for g, a, b in G:
    for o in g.parts.values(): o.location = (-(a.x + b.x) / 2, 0, z - b.z)
    if left:
        for o in g.parts.values(): o.rotation_euler = (0, 0, math.pi); o.location.x *= -1
    z -= (b.z - a.z) + W * .04
H = -z; SC = max(W, H * 1.04); w = int(PX * min(1, W / SC)); h = int(PX * H * 1.04 / SC) + 8; W0 = W; W = SC
if three: g, a, b = G[0]; L = (b - a).length; c = (0, 0, (a.z - b.z) / 2); studio(1900, 1150, L * 1.1, (0, c[2]), 20, ((L * .75, -L * 1.25, L * .55 + c[2]), c, 55))
else: studio(w, h, W, (0, -H / 2 + W0 * .02), 16)
bpy.context.scene.render.filepath = out; bpy.ops.render.render(write_still=True)
