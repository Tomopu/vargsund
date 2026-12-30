"""UV の部品を画素の形どうしで突き合わせて詰める。重なりが無いことと実際の使用率を、置いた後の画素で確かめる。"""
import numpy as np
def raster(tris, n):
    m = np.zeros((n, n), bool)
    for a, b, c in tris:
        x0, y0 = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0); x1, y1 = np.minimum(np.floor(np.maximum(np.maximum(a, b), c)).astype(int), n - 1)
        if x1 < x0 or y1 < y0: continue
        y, x = np.mgrid[y0:y1 + 1, x0:x1 + 1]; X, Y = x + .5, y + .5; D = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(D) > 1e-9:
            u = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / D; v = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / D; e = .75 / max(np.sqrt(abs(D)), .5); m[y0:y1 + 1, x0:x1 + 1] |= (u >= -e) & (v >= -e) & (u + v <= 1 + e)
        for q in (a, b, c): i = np.clip(np.floor(q).astype(int), 0, n - 1); m[i[1], i[0]] = True
    return m
def grow(m, k=1):
    m = np.pad(m, k)
    for _ in range(k): m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    return m
def rotate(p, k): c, s = [(1, 0), (0, 1), (-1, 0), (0, -1)][k]; return p @ np.array([[c, s], [-s, c]])
def pack(islands, n=384, steps=12):
    """islands: [(角の番号の列, 角ごとの座標, 三角形(角の列内の番号))]。返り値は 0〜1 の新しい座標の列と使用率。"""
    order = sorted(range(len(islands)), key=lambda i: -np.prod(np.ptp(islands[i][1], 0) + 1e-6)); tot = sum(abs(np.cross(np.c_[p[t[:, 1]] - p[t[:, 0]], np.zeros(len(t))], np.c_[p[t[:, 2]] - p[t[:, 0]], np.zeros(len(t))])[:, 2]).sum() / 2 for _, p, t in islands)
    def attempt(sc):
        occ = np.zeros((n, n), np.float32); out = [None] * len(islands); F = None
        for i in order:
            _, p, t = islands[i]; best = None
            if F is None: F = np.fft.rfft2(occ, (2 * n, 2 * n))
            for k in range(4 if len(t) > 6 else 2):
                q = rotate(p, k) * sc * n; q = q - q.min(0); w = np.ceil(q.max(0)).astype(int) + 1
                if max(w) > n - 2: continue
                m = grow(raster(q[t], max(w)))[:w[1] + 2, :w[0] + 2]; h_, w_ = m.shape
                if h_ > n or w_ > n: continue
                hit = np.fft.irfft2(F * np.conj(np.fft.rfft2(m.astype(np.float32), (2 * n, 2 * n))), (2 * n, 2 * n))[:n - h_ + 1, :n - w_ + 1] < .5
                if not hit.any(): continue
                y, x = np.where(hit); s = np.maximum(y + h_, x + w_) * 1000 + y + x; j = int(s.argmin())
                if best is None or s[j] < best[0]: best = (s[j], y[j], x[j], m, q)
            if best is None: return None
            _, y, x, m, q = best; occ[y:y + m.shape[0], x:x + m.shape[1]] += m; out[i] = (q + [x + 1, y + 1]) / n; F = None
        return out, float((occ > 0).mean()), float(occ.max())
    lo, hi, best = 0., 1 / max(np.ptp(p, 0).max() for _, p, _ in islands), None      # 絵を共有する部品は面積が重なるので、長さで上限を決める
    for _ in range(steps):
        mid = (lo + hi) / 2; r = attempt(mid)
        if r: lo, best = mid, r
        else: hi = mid
    assert best and best[2] < 1.5, '部品が重なっている'
    return best[0], best[1], lo
