"""建物用の画像 20 枚（各 1024）を手続きで作り、4 列 5 段の1枚にまとめる。
A = 色(RGB) + 塗装の残り(A。1 の所に頂点色の塗装色が乗る)、N = 法線xy + 粗さ + くぼみ。"""
import sys, pathlib; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *
import math
N = 1024; Y, X = np.mgrid[0:N, 0:N].astype(np.float32) / N
def fbm(s, b=2.2, **k): return noise(N, b, s, **k)
WOOD = np.array([.47, .43, .38]); DARK = np.array([.20, .175, .15])

def pack(col, paint, h, rough, ao, ns):
    a = np.dstack([np.clip(col, 0, 1), paint]); n = normal(h, ns)
    assert np.isfinite(a).all() and np.isfinite(n).all(), '画像に無効な値'
    return a.astype(np.float32), np.dstack([n, np.clip(rough, 0, 1) * np.ones((N, N)), np.clip(ao, 0, 1) * np.ones((N, N))]).astype(np.float32)

def boards(count, seed, vertical=True, gap=.035, lap=False, battens=False):
    """板の並び。u: 板の幅方向 0..1、i: 板の番号、g: 木目。"""
    A = X if vertical else Y; r = np.random.default_rng(seed)
    i = np.floor(A * count).astype(int) % count; u = A * count - np.floor(A * count)
    kw = dict(ax=60, ay=1.6) if vertical else dict(ax=1.6, ay=60)
    g = fbm(seed + 1, 1.6, **kw); g2 = fbm(seed + 2, 1.2, **{k: v * (3 if v > 9 else 1) for k, v in kw.items()})
    sh = r.integers(0, N, count)  # 板ごとに木目をずらす
    B = np.arange(N)
    for q in range(count):
        s = slice(q * N // count, (q + 1) * N // count)
        if vertical: g[:, s] = np.roll(g[:, s], sh[q], 0); g2[:, s] = np.roll(g2[:, s], sh[q], 0)
        else: g[s] = np.roll(g[s], sh[q], 1); g2[s] = np.roll(g2[s], sh[q], 1)
    e = np.minimum(u, 1 - u); tone = r.uniform(-1, 1, count)[i]
    if lap: h = (1 - u) * 1.0 if False else u * 1.0; gp = 1 - smooth(0, gap, u)       # 下見板: 下端が前に出る
    elif battens:
        b = smooth(.13, .10, e); h = b * 1.0; gp = smooth(.10, .13, e) * smooth(.20, .13, e)
    else: h = smooth(0, gap * 1.6, e); gp = 1 - smooth(gap * .3, gap, e)
    return dict(i=i, u=u, e=e, g=g, g2=g2, tone=tone, h=h, gap=gp, r=r)

def knots(b, count, vertical, seed, n=14):
    r = np.random.default_rng(seed); k = np.zeros((N, N), np.float32)
    for _ in range(n):
        cx = (r.integers(0, count) + r.uniform(.25, .75)) / count; cy = r.uniform(); s = r.uniform(.004, .009)
        dx = (X if vertical else Y) - cx; dy = np.abs((Y if vertical else X) - cy); dy = np.minimum(dy, 1 - dy)
        k = np.maximum(k, np.exp(-((dx / s) ** 2 + (dy / s / 1.6) ** 2)))
    return k

def wood_col(b, base, dark, k=0):
    c = mix(base, dark, np.clip(.32 + b['g'] * .16 + b['g2'] * .10 + b['tone'] * .16, 0, 1)); return mix(c, dark * .55, np.clip(k, 0, 1) * .85) if np.ndim(k) else c

def painted(count, seed, vertical=True, wear=.0, **k):
    b = boards(count, seed, vertical, **k); kn = knots(b, count, vertical, seed + 9)
    big = fbm(seed + 3, 2.6, lo=2); fine = fbm(seed + 4, 1.3)
    run = fbm(seed + 5, 2.0, ax=14, ay=1.0)                                    # 雨だれ
    p = big * .45 + fine * .28 + b['g'] * .5 + b['tone'] * .25 - b['gap'] * 1.2 - kn * .8 + 1.55 - wear
    paint = smooth(-.55, .35, blur(p, 1.1) + fine * .05); edge = smooth(.45, .0, np.abs(p - .1)) * paint; chalk = smooth(1.5, .2, p) * .10
    wood = wood_col(b, WOOD * 1.02, DARK * 1.25, kn)
    pc = np.clip(.80 + b['tone'] * .035 + big * .035 + run * .035 + fine * .018 + b['g'] * .02 + chalk, 0, 1)
    col = mix(wood * 1.12, np.dstack([pc] * 3), paint)
    ao = 1 - b['gap'] * .75; col = col * (1 - b['gap'] * .72)[..., None]
    h = b['h'] * 5 + b['g'] * .22 * (1.3 - paint) + paint * .5 + fine * .06
    nail(b, col, h, count, vertical)
    return pack(col, paint * (1 - b['gap'] * .3), h, .80 - paint * .16 + edge * .05 + fine * .02, ao, 1.0)

def nail(b, col, h, count, vertical):
    for q in range(count):
        for t in (.11, .61):
            for s in (.3, .7):
                a = int((q + s) / count * N); c = int(t * N); yy, xx = (c, a) if vertical else (a, c)
                col[yy - 2:yy + 3, xx - 2:xx + 3] *= .45; h[yy - 2:yy + 3, xx - 2:xx + 3] -= .8
                if vertical: col[yy + 3:yy + 46, xx - 1:xx + 2] *= np.linspace(.80, 1, 43)[:, None, None]

def raw(count, seed, vertical, base, dark, rough=.86, gap=.03, dirt=.5, ns=1.0):
    b = boards(count, seed, vertical, gap); kn = knots(b, count, vertical, seed + 9); big = fbm(seed + 3, 2.6, lo=2)
    col = wood_col(b, base, dark, kn) * (1 + big * .06)[..., None]; col = mix(col, DARK * .6, np.clip(big * .25 - .05, 0, 1) * dirt)
    ends = np.random.default_rng(seed + 7).uniform(0, 1, count)[b['i']]; L = np.abs((Y if vertical else X) - ends); seam = smooth(.0024, .0008, L)
    gp = np.maximum(b['gap'], seam); col = col * (1 - gp * .8)[..., None]
    h = b['h'] * 3.2 + b['g'] * .35 + b['g2'] * .12 - seam * 3; nail(b, col, h, count, vertical)
    return pack(col, np.zeros((N, N)), h, rough + b['g'] * .03, 1 - gp * .7, ns)

def plaster(seed):
    big = fbm(seed, 2.6, lo=2); f = fbm(seed + 1, 1.2); st = fbm(seed + 2, 2.2, ax=10); cr = np.abs(fbm(seed + 3, 2.4, lo=3)); crack = smooth(.022, .004, cr) * smooth(.2, 1.2, big)
    c = np.dstack([.80 + big * .03 + f * .012] * 3); damp = smooth(.7, 1.9, fbm(seed + 5, 2.8, lo=1)); c = mix(c, [.52, .47, .36], damp * .42); c *= (1 - crack * .55)[..., None]
    return pack(c, 1 - damp * .5, f * .35 + big * .5 - crack * 1.2, .86 + f * .02, 1 - crack * .4, .8)

def corrugated(seed):
    w = np.cos(X * 2 * np.pi * 16); big = fbm(seed, 2.4, lo=2); f = fbm(seed + 1, 1.4); run = fbm(seed + 2, 1.9, ax=22, ay=.9); lapj = smooth(.006, .0, np.abs(Y - .5)) + smooth(.006, 0, np.minimum(Y, 1 - Y))
    ru = smooth(.75, 1.5, big * .55 + run * .55 + f * .25 + lapj * .9); rc = mix([.36, .17, .08], [.20, .09, .05], np.clip(.5 + f * .3, 0, 1))
    c = mix(np.dstack([.74 + big * .03 + run * .03 + w * .02] * 3), rc, ru); h = w * 9 + ru * f * .4 - lapj * 2
    return pack(c * (1 - lapj * .4)[..., None], 1 - ru, h, .46 + ru * .42 + f * .02, .86 + w * .14, 1.0)

def roof_tile(seed):
    R, C = 12, 8; r = np.random.default_rng(seed); row = np.floor(Y * R).astype(int) % R; v = Y * R % 1; xs = X * C + (row % 2) * .5; col = np.floor(xs).astype(int) % C; u = xs % 1
    t = r.uniform(-1, 1, (R, C))[row, col]; f = fbm(seed + 1, 1.6); big = fbm(seed + 2, 2.6, lo=2); e = np.minimum(u, 1 - u); gp = np.maximum(smooth(.03, .008, e), smooth(.07, .0, v))
    c = mix([.21, .215, .23], [.30, .30, .31], np.clip(.4 + t * .4 + f * .12, 0, 1)); moss = smooth(.55, 1.5, big + f * .45 + gp * .5); c = mix(c, [.20, .23, .10], moss * .8)
    return pack(c * (1 - gp * .7)[..., None], np.zeros((N, N)), v * 5 - gp * 3 + f * .3 + moss * 1.2 + t * .6, .74 + moss * .2, 1 - gp * .6, 1.0)

def concrete(seed):
    big = fbm(seed, 2.5, lo=2); f = fbm(seed + 1, 1.1); m = fbm(seed + 2, 1.8); run = fbm(seed + 3, 2, ax=14); pit = smooth(2.2, 3.0, m); cr = smooth(.014, .003, np.abs(fbm(seed + 4, 2.5, lo=2))) * smooth(0, 1, fbm(seed + 6, 2.8))
    form = smooth(.003, .0008, np.abs(Y - .5)) + smooth(.003, .0008, np.minimum(X, 1 - X))
    c = np.dstack([.52 + big * .035 + f * .015 + m * .012] * 3) * [1, .985, .95]; c = mix(c, [.25, .24, .20], np.clip(run * .16 + big * .1, 0, .5)); c *= (1 - np.clip(cr * .6 + pit * .5 + form * .3, 0, .8))[..., None]
    return pack(c, np.ones((N, N)) * .6, f * .3 + m * .45 - pit * 2 - cr * 2 - form * 1.2, .84 + f * .02, 1 - np.clip(cr + pit, 0, 1) * .4, .9)

def masonry(seed):
    """割り石の土台。点のまわりの領域分け。"""
    r = np.random.default_rng(seed); R, C = 9, 6; P = [((c + .5 * (q % 2) + r.uniform(.12, .88) * .8) / C, (q + r.uniform(.25, .75)) / R) for q in range(R) for c in range(C)]
    d1 = np.full((N, N), 9., np.float32); d2 = d1.copy(); idx = np.zeros((N, N), int); wx = X + fbm(seed + 1, 2.2) * .005; wy = Y + fbm(seed + 2, 2.2) * .005
    for k, (px, py) in enumerate(P):
        dx = np.abs(wx - px % 1) % 1; dx = np.minimum(dx, 1 - dx) * .72; dy = np.abs(wy - py) % 1; dy = np.minimum(dy, 1 - dy) * 1.2; d = np.sqrt(dx * dx + dy * dy)
        n = d < d1; d2 = np.where(n, d1, np.minimum(d2, d)); idx = np.where(n, k, idx); d1 = np.minimum(d1, d)
    e = d2 - d1; f = fbm(seed + 3, 1.5); big = fbm(seed + 4, 2.2); t = r.uniform(0, 1, len(P))[idx]; w = r.uniform(-.02, .03, len(P))[idx]; mo = smooth(.022, .008, e)
    v = .27 + t * .2 + f * .035 + big * .02; c = np.dstack([v + w, v, v - w * .6]); c = mix(c, [.40, .385, .35], mo * .75); moss = smooth(.7, 1.6, big + mo * .7); c = mix(c, [.17, .20, .09], moss * .6)
    return pack(c, np.zeros((N, N)), smooth(0, .045, e) * 9 + f * .7, .86, 1 - mo * .5, 1.0)

def plate(seed):
    P = 4; u = X * P % 1; v = Y * P % 1; e = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v)) / P; big = fbm(seed, 2.3, lo=2); f = fbm(seed + 1, 1.4); run = fbm(seed + 2, 1.8, ax=18, ay=.8)
    seam = smooth(.004, .001, e); al = np.minimum(np.abs(u * 12 % 1 - .5), 9) / 12 / P; ac = np.minimum(np.abs(v * 12 % 1 - .5), 9) / 12 / P; ex = np.minimum(v, 1 - v) / P; ey = np.minimum(u, 1 - u) / P
    riv = np.maximum(smooth(.0042, .0028, np.hypot(al, ex - .012)), smooth(.0042, .0028, np.hypot(ac, ey - .012)))
    ru = smooth(.35, 1.1, big * .6 + run * .5 + f * .3 + seam * .7); rc = mix([.40, .19, .09], [.17, .08, .05], np.clip(.5 + f * .32 + big * .1, 0, 1))
    c = mix(np.dstack([.72 + big * .04 + run * .03] * 3), rc, ru) * (1 - seam * .55)[..., None]
    return pack(c, 1 - ru, riv * 2.2 - seam * 2 + ru * f * .8 + (1 - ru) * .7, .50 + ru * .4, 1 - seam * .5, 1.0)

def canvas(seed):
    w = np.sin(X * 2 * np.pi * 256) * np.sin(Y * 2 * np.pi * 256); big = fbm(seed, 2.6, lo=1); fold = fbm(seed + 1, 3.2, ax=2, ay=1, lo=2); f = fbm(seed + 2, 1.2); sm = smooth(.004, .001, np.minimum(X, 1 - X)); st = smooth(.6, 1.8, big)
    c = np.dstack([.74 + fold * .035 + f * .025 + w * .03] * 3); c = mix(c, [.40, .36, .27], st * .30)
    return pack(c, np.ones((N, N)), fold * 2.2 + w * .5, .92 + f * .02, np.ones((N, N)), .7)

def logs(seed):
    C = 9; r = np.random.default_rng(seed); i = np.floor(Y * C).astype(int) % C; v = Y * C % 1; rnd = np.sqrt(np.clip(1 - (v * 2 - 1) ** 2, 0, 1)); g = fbm(seed + 1, 1.7, ax=1.3, ay=34); f = fbm(seed + 2, 1.3); t = r.uniform(-1, 1, C)[i]; big = fbm(seed + 3, 2.4)
    ck = smooth(1.5, 2.4, fbm(seed + 4, 1.9, ax=1, ay=46)); gp = smooth(.5, .15, rnd); c = mix([.40, .33, .26], [.21, .165, .13], np.clip(.35 + g * .2 + t * .2 + big * .08, 0, 1)); moss = gp * smooth(-.2, 1, f + big); c = mix(c, [.24, .24, .13], moss * .6); c *= (1 - ck * .55 - gp * .45)[..., None]
    return pack(c, np.zeros((N, N)), rnd * 34 + g * .5 - ck * 2, .87, 1 - gp * .75, 1.0)

def lino(seed):
    C = 6; ch = (np.floor(X * C) + np.floor(Y * C)) % 2; u = X * C % 1; v = Y * C % 1; e = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v)); gp = smooth(.014, .004, e); f = fbm(seed, 1.1); big = fbm(seed + 1, 2.5); scr = smooth(2.2, 3.2, fbm(seed + 2, 1.4, ax=20, ay=1)) 
    c = mix([.63, .64, .58], [.40, .47, .45], ch) * (1 + f * .02)[..., None]; c = mix(c, [.27, .24, .19], np.clip(big * .28 + .05, 0, .7)); c *= (1 - gp * .5 - scr * .12)[..., None]
    return pack(c, np.zeros((N, N)), -gp * 1.4 + f * .1, .42 + np.clip(big * .16, 0, .5) + f * .02, 1 - gp * .3, .8)

def turf(seed):
    a = load(SRC / 'textures/forrest_ground_01/Diffuse.jpg', N)[..., :3]; f = fbm(seed, 1.4); big = fbm(seed + 1, 2.4); lum = a.mean(-1); c = mix(mix(a, np.repeat(lum[..., None], 3, 2) * [1.1, 1, .72], .55) * .9, [.30, .26, .16], np.clip(.35 + big * .2, 0, .8))
    return pack(c, np.zeros((N, N)), lum * 16 + f, .95, np.clip(.5 + lum, 0, 1), 1.0)

def plain(seed):   # 塗った木の細い材。木目は縦
    big = fbm(seed, 2.4); g = fbm(seed + 1, 1.6, ax=44, ay=1.3); f = fbm(seed + 2, 1.3); wr = smooth(.9, 2.1, blur(big * .6 + g * .55 + f * .35, 1.2)); w = mix(WOOD, DARK * 1.3, np.clip(.4 + g * .2, 0, 1)); pc = np.clip(.80 + big * .03 + g * .018 + f * .008, 0, 1); c = mix(np.dstack([pc] * 3), w, wr * .85)
    return pack(c, 1 - wr * .9, g * .16 - wr * .5, .60 + wr * .26 + f * .015, 1 - wr * .15, .8)

def leaf(u, v, cx, cy, a, l, w):   # 葉1枚の形。0..1
    c, s = math.cos(a), math.sin(a); du = (u - cx + .5) % 1 - .5; dv = (v - cy + .5) % 1 - .5; p = du * c + dv * s; q = -du * s + dv * c; t = np.clip(p / l, 0, 1); return smooth(.012, -.004, np.abs(q) - w * np.clip(np.sin(t * np.pi), 0, 1) ** .8) * (p > 0) * (p < l)
def aged(seed, pat, ink, ground, rep, relief=.25):
    """壁紙: 地の色は頂点色が決め、模様は控えめな色で刷る。継ぎ目、日焼け、しみ、はがれを足す。"""
    big = fbm(seed, 2.5, lo=1); f = fbm(seed + 1, 1.3); run = fbm(seed + 2, 1.9, ax=9, ay=.8); seam = smooth(.0035, .0008, np.minimum(X * 2 % 1, 1 - X * 2 % 1) / 2)
    peel = smooth(1.55, 1.85, big * .75 + run * .55 + f * .28 + seam * .5); c = np.dstack([ground + big * .025 + f * .02] * 3); c = mix(c, ink, pat * np.clip(.62 + f * .10 + big * .08, 0, 1)); st = smooth(.5, 1.9, run * .7 + big * .6); c = mix(c, [.50, .43, .30], st * .30); c *= (1 - seam * .35)[..., None]; c = mix(c, [.62, .59, .52], peel); ed = smooth(.35, .9, peel) * smooth(1, .55, peel)
    return pack(c * (1 - ed * .4)[..., None], (1 - pat * .85) * (1 - peel), (1 - peel) * 1.6 + pat * relief + f * .12, .88 - pat * .05, 1 - ed * .4 - seam * .2, .8)
def paper_sprig(seed):   # 細い縞と、互い違いの小枝
    R = 5; P = np.zeros((N, N), np.float32)
    for k in (0, 1):
        u = (X * R + k * .5) % 1; v = (Y * R + k * .5) % 1; stem = smooth(.012, .005, np.abs(u - .5 - .05 * np.sin(v * 7))) * (v > .24) * (v < .74); P = np.maximum(P, stem)
        for a, y, l in ((.55, .34, .17), (2.6, .42, .17), (.65, .52, .14), (2.5, .60, .13), (1.57, .72, .12)): P = np.maximum(P, leaf(u, v, .5 + .05 * math.sin(y * 7), y, a, l, .030))
    e = np.abs((X * R * 2) % 1 - .5); return aged(seed, np.maximum(P * .9, smooth(.030, .018, np.abs(e - .5 + .06)) * .45), np.array([.33, .36, .26]), .78, R)
def paper_diamond(seed):   # 菱形の格子の中に四枚の葉
    R = 7; u, v = X * R % 1, Y * R % 1; d = np.abs(u - .5) + np.abs(v - .5); g = smooth(.022, .010, np.abs(d - .5)); P = g * .6
    for ku, kv in ((.5, .5),):
        for a in range(4): P = np.maximum(P, leaf(u, v, ku, kv, a * math.pi / 2 + math.pi / 4, .20, .040))
    P = np.maximum(P, smooth(.045, .030, np.hypot(np.minimum(u, 1 - u), np.minimum(v, 1 - v)))); return aged(seed, P, np.array([.40, .31, .24]), .76, R)
def tiles(seed):   # 白い陶器のタイル。10 x 10
    C = 10; r = np.random.default_rng(seed); i = (np.floor(X * C) * 13 + np.floor(Y * C) * 37).astype(int) % 97; u, v = X * C % 1, Y * C % 1; e = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v)); gp = smooth(.030, .016, e); tn = r.uniform(-1, 1, 97)[i]; f = fbm(seed + 1, 1.3); big = fbm(seed + 2, 2.4)
    crk = (r.uniform(0, 1, 97)[i] < .07) * smooth(.012, .003, np.abs((u - .5) * r.uniform(-1, 1, 97)[i] + (v - .5) * r.uniform(-1, 1, 97)[i] + .012 * np.sin(u * 7 + i) + .006 * np.sin(u * 23 + i * 2))); c = np.dstack([.80 + tn * .025 + f * .008] * 3); c = mix(c, [.33, .30, .25], np.clip(gp * (.75 + big * .15), 0, 1)); c = mix(c, [.30, .25, .19], np.clip(crk * .8, 0, 1)); c = mix(c, [.46, .40, .28], smooth(.8, 2.2, big + gp * .5) * .35)
    return pack(c, 1 - gp, smooth(0, .07, e) * 3.2, .20 + gp * .65 + np.clip(big * .05, 0, .2), 1 - gp * .45, .9)
def steel(seed):   # 磨かれて擦り傷のついた流し台の金属
    b = fbm(seed, 1.2, ax=70, ay=1.2); f = fbm(seed + 1, 1.5); big = fbm(seed + 2, 2.4); sc = smooth(2.3, 3.0, fbm(seed + 3, 1.3, ax=1.5, ay=34)); st = smooth(.7, 1.9, big + f * .4)
    c = np.dstack([.60 + b * .025 + big * .03, .61 + b * .025 + big * .03, .61 + b * .025 + big * .025]); c = mix(c, [.42, .36, .27], st * .45) + (sc * .10)[..., None]; return pack(c, np.zeros((N, N)), b * .12 - sc * .25, .34 + b * .03 + st * .28, np.ones((N, N)), .5)

T = [painted(8, 10, True, .22), painted(10, 30, False, .1, lap=True, gap=.09), raw(9, 50, True, WOOD * .98, DARK), raw(11, 70, False, np.array([.45, .34, .23]), np.array([.24, .165, .105]), .66),
     painted(14, 90, True, -.55), plaster(110), corrugated(130), roof_tile(150), concrete(170), masonry(190), plate(210), canvas(230), logs(250), lino(270), turf(290), plain(310), paper_sprig(330), paper_diamond(350), tiles(370), steel(390)]
# 近くで重ねる細かい模様: R = 木目、G = ざらつき、BA = 木目の法線
g = fbm(501, 1.35, ax=46, ay=1.4) * .6 + fbm(502, 1.0, ax=80, ay=3) * .4; r2 = fbm(503, .9) * .6 + fbm(504, 1.8) * .4; nd = normal(g * 1.1 + r2 * .25, .8); save_png(OUT / 'Textures/detail.png', np.dstack([np.clip(.5 + g * .17, 0, 1), np.clip(.5 + r2 * .17, 0, 1), nd])[::2, ::2])
nz = np.dstack([np.clip(.5 + noise(512, b, 600 + i, lo=l) * .19, 0, 1) for i, (b, l) in enumerate(((2.6, 1), (2.2, 2), (1.8, 4)))]); save_png(OUT / 'Textures/noise.png', nz)
wv = sum(noise(512, 2.6, 700 + i, ax=a, ay=c, lo=3) * w for i, (a, c, w) in enumerate(((1, 1, .7), (2.2, .8, .5), (.7, 1.8, .4)))); wn = normal(wv * 5, .9); save_png(OUT / 'Textures/waves.png', np.dstack([wn, np.clip(.5 + wv * .2, 0, 1)]))
save_png(OUT / 'Textures/arch_albedo.png', sheet([t[0] for t in T], 4, 5)); save_png(OUT / 'Textures/arch_normal.png', sheet([t[1] for t in T], 4, 5))
s = sheet([t[0] for t in T], 4, 5); s[..., 3] = 1; save_png(PREV / 'tmp/arch_a.png', s[::2, ::2])
print('arch ok')
