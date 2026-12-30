"""減らした時に裏へ折れた面をならし、焼いた肌で、まわりより極端に暗い三角形（光線が届かなかった面）を探し、隣の面の絵を使わせる。画像は変えず、形と UV だけを直して上書きする。
  blender -b <フォルダー>/new_Close_Skin_L.blend --python-exit-code 1 --python skin_patch.py -- <フォルダー>   （skin_tone.py の後に）"""
import bpy, bmesh, sys, numpy as np
d = sys.argv[-1].rstrip('/') + '/'; o = bpy.data.objects.get('Close_Skin_L')
if o is None:
    with bpy.data.libraries.load(d + 'new_Close_Skin_L.blend') as (a, b): b.objects = ['Close_Skin_L']
    o = b.objects[0]; bpy.context.scene.collection.objects.link(o)
m = o.data; bm = bmesh.new(); bm.from_mesh(m)
def folded(): bm.normal_update(); return [e for e in bm.edges if len(e.link_faces) == 2 and e.link_faces[0].normal.dot(e.link_faces[1].normal) < -.05]
first = folded(); print('@@ 折れた辺', len(first), [tuple(round(x, 3) for x in e.verts[0].co) for e in first[:8]], flush=True)
for k in range(120):
    E = folded()
    if not E: break
    vs = {v for e in E for f in e.link_faces for v in f.verts if not v.is_boundary}; new = {v: sum((e.other_vert(v).co for e in v.link_edges), v.co * 0) / len(v.link_edges) for v in vs}
    for v, c in new.items(): v.co = v.co.lerp(c, .5)
print('@@ ならした後', len(folded()), '回数', k, flush=True); bm.to_mesh(m); bm.free(); m.update(); im = bpy.data.images.load(d + 'Skin_Albedo.png'); w, h = im.size; px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(h, w, 4)[..., :3].mean(-1)
uv = np.empty(len(m.loops) * 2); L = m.uv_layers[0].data; L.foreach_get('uv', uv); uv = uv.reshape(-1, 2); B = np.array([(a, b, 1 - a - b) for a in (.12, .33, .55, .76) for b in (.12, .33, .55, .76) if a + b < .95])
def lum(q): p = B @ q; return px[np.clip((p[:, 1] * h).astype(int), 0, h - 1), np.clip((p[:, 0] * w).astype(int), 0, w - 1)].mean()
def flat(i): a, b, c = uv[F[i]]; return abs((b - a)[0] * (c - a)[1] - (b - a)[1] * (c - a)[0]) / 2 < .04 * dens * m.polygons[i].area      # UV がつぶれた面
F = [list(p.loop_indices) for p in m.polygons]; V = [list(p.vertices) for p in m.polygons]; v = np.array([lum(uv[f]) for f in F]); near = {}
for i, p in enumerate(m.polygons): [near.setdefault(tuple(sorted(e)), []).append(i) for e in p.edge_keys]
dens = np.median([abs((uv[f[1]] - uv[f[0]])[0] * (uv[f[2]] - uv[f[0]])[1] - (uv[f[1]] - uv[f[0]])[1] * (uv[f[2]] - uv[f[0]])[0]) / 2 / max(p.area, 1e-12) for f, p in zip(F, m.polygons)]); total = 0
for turn in range(4):
    bad = []
    for i, p in enumerate(m.polygons):
        N = [(j, e) for e in p.edge_keys for j in near[tuple(sorted(e))] if j != i]
        if N and p.area > 2e-7 and (flat(i) or v[i] < .52 * np.median([v[j] for j, _ in N])): bad.append((i, N))
    if not bad: break
    for i, N in bad:
        j, e = max(N, key=lambda x: (not flat(x[0]), v[x[0]])); at = {q: uv[l].copy() for q, l in zip(V[j], F[j])}; far = next(q for q in V[j] if q not in e)
        for q, l in zip(V[i], F[i]): uv[l] = at[q] if q in e else (at[e[0]] + at[e[1]]) / 2 * .15 + at[far] * .85      # 隣の面を折り返して使う
        v[i] = lum(uv[F[i]]); total += 1
L.foreach_set('uv', uv.ravel()); bpy.ops.wm.save_as_mainfile(filepath=d + 'new_Close_Skin_L.blend'); print('@@ 暗い三角形を直した', total, flush=True)
