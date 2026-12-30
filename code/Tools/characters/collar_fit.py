"""上着の襟（身頃と別の部品）の重みを、真下の身頃に合わせる。腕を上げた時に、身頃が襟を突き抜けないようにするため。首に近い所は元のまま。twist_bones.py から、肩の骨に分ける前に呼ぶ。"""
import numpy as np
import tailor as T
from mathutils.kdtree import KDTree

def islands(me):
    par = list(range(len(me.vertices)))
    def f(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    for e in me.edges: a, b = map(f, e.vertices); par[a] = b
    G = {}
    for i in range(len(par)): G.setdefault(f(i), []).append(i)
    return sorted(G.values(), key=len, reverse=True)

def fit(o):
    """直した点の数を返す。"""
    if not any(k in o.name for k in ('wool_coat', 'oilskin')): return 0
    c = T.co_of(o.data); I = islands(o.data); body = I[0]; top = c[body][:, 2].max(); kd = KDTree(len(body)); [kd.insert(c[i], i) for i in body]; kd.balance(); W = [{g.group: g.weight for g in v.groups if g.weight > 0} for v in o.data.vertices]; n = 0
    for J in I[1:]:
        q = c[J]
        if len(J) < 100 or q[:, 2].max() < top - .02 or q[:, 2].min() < top - .16: continue      # 襟は、身頃の上の端にある大きめの部品
        for i in J:
            k = float(np.clip((abs(c[i][0]) - .055) / .045, 0, 1)); k = k * k * (3 - 2 * k)
            if k <= 0: continue
            near = kd.find_n(c[i], 4); s = [1 / (d + .002) for _, _, d in near]; tot = sum(s); mix = {}
            for (_, j, _), u in zip(near, s):
                for g, w in W[j].items(): mix[g] = mix.get(g, 0) + w * u / tot
            old = W[i]; new = {g: old.get(g, 0) * (1 - k) + mix.get(g, 0) * k for g in set(old) | set(mix)}; keep = sorted(new, key=lambda g: -new[g])[:4]; t = sum(new[g] for g in keep); n += 1
            for g in old:
                if g not in keep: o.vertex_groups[g].remove([i])
            for g in keep: o.vertex_groups[g].add([i], new[g] / t, 'REPLACE')
    return n
