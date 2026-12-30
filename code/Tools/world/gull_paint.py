"""とまるカモメの画像を描く。素材の画像は単色の塗り分けなので、色の区分けだけを受け取り、羽の列・羽毛のむら・脚の陰を、体の上の位置（m）から描き足す。"""
import numpy as np
def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def rnd(*k):   # 整数の組から 0〜1
    h = np.zeros(np.broadcast(*k).shape); [h := h + np.asarray(q) * m for q, m in zip(k, (127.1, 311.7, 74.7))]; return np.modf(np.abs(np.sin(h) * 43758.5453))[0]
def noise(p):
    i = np.floor(p); f = p - i; f = f * f * (3 - 2 * f); o = 0
    for c in range(8): d = np.array([c & 1, c >> 1 & 1, c >> 2]); o = o + rnd(*(i + d).T) * np.prod(np.where(d, f, 1 - f), 1)
    return o
def where_on_body(P, N, U, I, S):
    """画素ごとの体の上の位置と向き"""
    pos = np.zeros((S, S, 3), np.float32); nrm = pos.copy(); hit = np.zeros((S, S), bool)
    for t in I:
        a, b, c = U[t] * S; d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-6: continue
        lo = np.floor(np.min((a, b, c), 0) - 1).astype(int).clip(0, S - 1); hi = np.ceil(np.max((a, b, c), 0) + 1).astype(int).clip(0, S - 1); x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1) + .5, np.arange(lo[1], hi[1] + 1) + .5)
        w1 = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / d; w2 = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / d; m = (w1 > -.02) & (w2 > -.02) & (w1 + w2 < 1.02); w = np.stack([1 - w1 - w2, w1, w2], -1)[m]; yy, xx = (y[m] - .5).astype(int), (x[m] - .5).astype(int); pos[yy, xx] = w @ P[t]; nrm[yy, xx] = w @ N[t]; hit[yy, xx] = True
    return pos, nrm, hit
def feathers(t, b, L, w, seed, curve=.5):
    """屋根がわらのように重なる羽。前の列が後ろの列の上に載る。戻り値 = (羽の先からの長さ, 羽の幅の中の位置 -1〜1, 前の羽の先からの長さ, 羽ごとの乱数)"""
    q = t / L; i = np.floor(q); tip = np.full(t.shape, np.nan); fu = tip.copy(); rn = tip.copy(); over = np.full(t.shape, 9.)
    for r in (i - 1, i, i + 1):
        u = b / w + np.where(r % 2 == 0, 0, .5) + rnd(r, r * 0 + seed) * .3; j = np.floor(u); f = (u - j - .5) * 2; e = r + 1 + (rnd(r, j, r * 0 + seed) - .5) * .22 - curve * f * f; own = np.isnan(tip) & (e > q); tip = np.where(own, e - q, tip); fu = np.where(own, f, fu); rn = np.where(own, rnd(r, j, r * 0 + seed + 5), rn); past = np.isnan(tip); over = np.where(past, np.minimum(over, q - e), over)
    return np.nan_to_num(tip, nan=1.), np.nan_to_num(fu), over, np.nan_to_num(rn, nan=.5)
def paint(P, N, U, I, img):
    S = img.shape[0]; pos, nrm, hit = where_on_body(P, N, np.stack([U[:, 0], 1 - U[:, 1]], 1), I, S); p = pos[hit].astype(np.float64); a = img[hit].astype(np.float64); hi, lo = a.max(1), a.min(1); sat = (hi - lo) / np.maximum(hi, 1e-3); l = a.mean(1); x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    warm = sat > .45; body = ~warm & (z > .12); gr = body & (l > .28) & (l < .60) & (y < .12) & (z < .47); dk = body & (l < .20) & (y < -.12)
    rng = np.random.default_rng(3); k = rng.choice(np.flatnonzero(body), 3500, replace=False); K = p[k].astype(np.float32); G, D = gr[k].astype(np.float32), dk[k].astype(np.float32); jit = np.stack([noise(p * 160 + o) for o in (0, 31, 77)], 1) - .5; Q = (p + jit * .012).astype(np.float32); g, d = np.zeros(len(p)), np.zeros(len(p))
    for c in range(0, len(p), 15000):
        r = ((Q[c:c + 15000, None] - K[None]) ** 2).sum(-1); w = np.exp(-r / (2 * .0085 ** 2)) + 1e-12; s = w.sum(1); g[c:c + 15000] = (w * G).sum(1) / s; d[c:c + 15000] = (w * D).sum(1) / s
    dark = smooth(.35, .65, d); wing = smooth(.30, .70, g + d) * (1 - dark)
    # 翼の軸（肩から先へ）と、それに直角の向き
    ax = np.array([-.91, -.41]); t = (y - .10) * ax[0] + (z - .40) * ax[1]; b = -(y - .10) * ax[1] + (z - .40) * ax[0] * -1 - x * .8; wob = noise(p * 45) - .5; b = b + wob * .003; t = t + wob * .004
    barb = noise(np.stack([b * 1500, t * 70, x * 0], 1)) - .5; fine = noise(p * 420) - .5; big = noise(p * 28) - .5
    out = np.ones((len(p), 3)) * .5; shade = lambda f, edge, dep: 1 - dep * np.exp(-np.clip(f[2], 0, 9) / edge)
    # 灰色の翼: 小さい雨覆い → 中くらい → 長い風切り
    base = np.array([.47, .48, .495]); W = np.zeros((len(p), 3)); m1, m2 = smooth(.13, .15, t), smooth(.23, .26, t)
    for (L, w, sd, cv, rim), m in zip(((.017, .015, 1, .55, .13), (.030, .019, 2, .50, .10), (.085, .015, 3, .30, .045)), ((1 - m1), m1 * (1 - m2), m2)):
        f = feathers(t, b, L, w, sd, cv); v = (1 + (f[3] - .5) * .16) * shade(f, .16, .30) * (1 - .12 * smooth(.3, 1, np.abs(f[1]))) * (1 + barb * .16); c = base * v[:, None]; e = (1 - smooth(rim * .4, rim * 1.6, f[0]))[:, None] * .42; sh = (np.exp(-(f[1] / .07) ** 2) * .10)[:, None]; W += (c * (1 - e) + np.array([.74, .75, .76]) * e) * (1 - sh) * m[:, None]
    # 白い体: 小さい羽毛の重なりと、下側の淡い陰
    f = feathers(-(y * .75 - z * .65) + wob * .006, x * 1.3 + z * .75 + y * .65, .012, .011, 7, .6); under = smooth(.2, -.8, nrm[hit][:, 2] / np.maximum(np.linalg.norm(nrm[hit], axis=1), 1e-6)); streak = noise(np.stack([(z + y) * 900, (y - z) * 160, x * 500], 1)) - .5; hd = smooth(.42, .47, z)
    v = .83 * (1 - .09 * np.exp(-f[2] / .18) * (1 - hd * .6)) * (1 + (f[3] - .5) * .05 * (1 - hd)) * (1 + streak * .09 + fine * .05 + big * .07) * (1 - under * .16); B = v[:, None] * np.array([.985, .99, 1.]); B = B * (1 - (under * .05)[:, None] * np.array([0, .2, .6]))
    # 黒い羽先: 1 枚ずつの縁と、先の白い斑
    f = feathers(t, b, .058, .024, 11, .22); v = .050 * (1 + (f[3] - .5) * .5) * (1 + barb * .5) * shade(f, .08, .45); T = v[:, None] * np.array([1, 1, 1.08]); s1 = (1 - smooth(.09, .19, f[0])) * smooth(1.0, .7, np.abs(f[1])) * (f[3] > .25); s2 = np.exp(-((f[0] - .42) / .10) ** 2) * smooth(.85, .55, np.abs(f[1])) * (f[3] > .8); s = np.clip(s1 + s2, 0, 1)[:, None] * .92; T = T * (1 - s) + np.array([.80, .81, .82]) * s
    lip = np.clip(4 * wing * (1 - wing), 0, 1) * .10; out = B * (1 - wing - dark)[:, None] + W * wing[:, None] + T * dark[:, None]; out *= (1 - lip)[:, None]
    # 目・くちばし・脚は素材の色を元にする
    eye = warm & (a[:, 1] > a[:, 0] * .80); keep = (z > .44) & (y > .06) & ((sat > .30) | (l < .30)); out[keep | eye] = a[keep | eye]
    leg = (warm | (z < .12)) & (z < .24) & ~eye; claw = leg & (l < .16); q = p[leg]; zz, yy = q[:, 2], q[:, 1]; tone_ = np.array([.60, .405, .155]); n_ = nrm[hit][leg]; n_ = n_ / np.maximum(np.linalg.norm(n_, axis=1, keepdims=True), 1e-6)
    v = (1 + (noise(q * 260) - .5) * .22 + (noise(q * 70) - .5) * .20) * (1 - .30 * np.exp(-((zz - .052) / .010) ** 2)) * (1 - .34 * smooth(.145, .185, zz)) * (1 - .22 * smooth(.2, -.6, n_[:, 2]))   # かかとの節・体のきわ・下向きの陰
    ring = np.abs(np.modf(zz / .0052)[0] - .5) * 2; v *= 1 - .20 * smooth(.78, 1, ring) * smooth(.05, .065, zz)   # すねのうろこ
    web = (zz < .030) & (n_[:, 2] > .25); v *= np.where(web, 1 - .30 * smooth(.35, .75, noise(np.stack([q[:, 0] * 230, yy * 60, zz * 0], 1))), 1); c = tone_ * v[:, None]; c = c * (1 - .12 * smooth(.02, .0, zz))[:, None]; c[claw[leg]] = [.035, .032, .03]; out[leg] = c
    bk = keep & warm & ~eye; gm = out[bk].mean(1, keepdims=True); out[bk] = (gm + (out[bk] - gm) * .86) * (1 + (noise(p[bk] * 220) - .5) * .16)[:, None]
    im = np.zeros((S, S, 3)); im[hit] = np.clip(out, .01, .95); ok = hit.copy()
    for _ in range(14):   # 縁の外へ色を延ばす（縮小した時のにじみ止め）
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)): s_ = np.roll(ok, (dy, dx), (0, 1)) & ~ok; im[s_] = np.roll(im, (dy, dx), (0, 1))[s_]; ok |= s_
    im[~ok] = .6; return im.astype(np.float32)
