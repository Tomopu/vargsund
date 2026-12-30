"""人物ごとの設計。色は sRGB（paint）と線形（shell_rgb）。"""
import math, numpy as np

def hue_masks(px, G):
    r, g, b = px[..., 0], px[..., 1], px[..., 2]; return r, g, b, G['lum'](px)

def skin_of(px, G, lo=1.22):
    """肌色らしさ 0〜1。"""
    r, g, b, L = hue_masks(px, G); sm = G['sm']
    return sm(lo, lo + .22, r / np.maximum(b, .02)) * sm(.24, .38, L) * sm(.98, 1.1, r / np.maximum(g, .02))

def R(px, G, x0, y0, x1, y1, n=None): return G['rect'](x0, y0, x1, y1, px.shape[0])

def pale(px, m, G, tone=(.60, .59, .54), keep=.95, blood=.30):
    """血の気の引いた肌。明暗の細部を残し、赤みだけを少し残す。"""
    L = G['lum'](px); s = m > .5
    if not s.any(): return
    med = np.median(L[s]); q = np.power(np.clip(L / med, .03, 2.2), keep)[..., None] * np.array(tone, np.float32); q = q * (1 - blood) + px[..., :3] * blood
    px[..., :3] = px[..., :3] * (1 - m[..., None]) + np.clip(q, 0, 1) * m[..., None]

def eye(px, mk, G, cx, cy, fog, infected=True):
    """目：白く濁らせ、虹彩はうっすら残す。cx,cy は左上基準の割合。"""
    n = px.shape[0]; y, x = np.mgrid[0:n, 0:n]; d = np.hypot(x / n - cx, (1 - y / n) - cy)
    m = G['sm'](.055, .04, d); r, g, b, L = hue_masks(px, G)
    if infected:
        ang = np.arctan2((1 - y / n) - cy, x / n - cx); rng = np.random.default_rng(5); wv = sum(np.sin(ang * k + rng.uniform(0, 6) + d * rng.uniform(60, 160)) for k in (7, 11, 17, 23)); ves = np.exp(-(wv / .16) ** 2) * G['sm'](.021, .042, d)      # 白目の血管
        base = np.stack([.66 - .10 * (1 - L), .635 - .10 * (1 - L), .55 - .07 * (1 - L)], -1); base = base * (1 - .55 * ves[..., None]) + np.array([.46, .17, .13]) * .55 * ves[..., None]
        ir = G['sm'](.0215, .0175, d)[..., None]; rim = (np.exp(-((d - .0185) / .0024) ** 2))[..., None]; fib = (.5 + .5 * np.sin(ang * 38 + np.sin(ang * 7) * 2))[..., None]; iris = np.array([.36, .40, .40]) * (.80 + .28 * fib); pup = G['sm'](.0092, .0060, d)[..., None]
        q = base * (1 - ir) + iris * ir; q = q * (1 - .42 * rim); q = q * (1 - pup) + np.array([.17, .185, .19]) * pup; milk = np.array([.60, .62, .59]); q = q * .80 + milk * .20 * ir + q * .20 * (1 - ir)      # 薄い濁りの奥に虹彩と瞳孔
        px[..., :3] = px[..., :3] * (1 - m[..., None] * fog) + q * m[..., None] * fog
    mk[..., 0] *= (1 - m); mk[..., 2] = mk[..., 2] * (1 - m) + (.72 if infected else .95) * m; return m

def hands(px, G, y=.845, w=.185): n = px.shape[0]; return np.maximum(R(px, G, 0, y, w, 1, n), R(px, G, 1 - w, y, 1, 1, n))

HM = {}
def hair_mean(px, m, G):
    global HM
    n = px.shape[0]; w = (m < .1) * (R(px, G, .06, .06, .94, .30, n) > 0) * (G['lum'](px) > .03); HM['c'] = px[..., :3][w > 0].mean(0)

def head_infected(cx, cy, tone, hair_dark=.62, lo=1.22):
    def f(px, mk, G):
        n = px.shape[0]; m = G['blur'](skin_of(px, G, lo), 3); inner = R(px, G, 0, .60, .13, 1, n) if cy > .8 else R(px, G, 0, 0, 0, 0, n); m *= 1 - inner; hair = 1 - m
        px[..., :3] = px[..., :3] * (1 - hair[..., None] * (1 - hair_dark)); pale(px, m, G, tone); mk[..., 0] = m; mk[..., 1] = 0; mk[..., 2] = np.clip(mk[..., 2] * .75 + .10 * m + .05, 0, 1); eye(px, mk, G, cx, cy, .93)
        hair_mean(px, m, G); px[..., :3] = px[..., :3] * (1 - inner[..., None]) + inner[..., None] * np.clip(px[..., :3] * np.array([1.35, 1.15, 1.0]), 0, 1)
    return f

def G_lum(p): return p[..., 0] * .3 + p[..., 1] * .59 + p[..., 2] * .11
def hair_paint(px, mk, k=.62):
    """髪の板の平均の色を、頭皮側に描かれた髪へ合わせる。毛束の明暗は残し、つやは抑える。"""
    m = px[..., 3] > .5; a = px[..., :3][m].mean(0); t = HM.get('c', a * k); px[..., :3] = np.clip(t + (px[..., :3] - a) * (t.mean() / a.mean()) * 1.35, .012, 1); q = G_lum(px) / max(float(t.mean()), .02); px[..., :3] *= np.where(q > 1.45, 1.45 / np.maximum(q, 1e-3), 1.)[..., None]; px[..., :3] = np.where((q > 1.45)[..., None], G_lum(px)[..., None] * t / t.mean(), px[..., :3]); mk[..., 2] = .06; mk[..., 0] = 0; mk[..., 1] = 0

# ---- 感染者 ----
def p_fisher(part, px, mk, G):
    if part == 'head': return head_infected(.268, .93, (.60, .585, .53))(px, mk, G)
    if part == 'opacity': return hair_paint(px, mk)
    h = hands(px, G); m = G['blur'](h * skin_of(px, G, 1.1)); tr = np.maximum(R(px, G, 0, 0, .285, .44), R(px, G, .715, 0, 1, .44)); boot = G['shoes'](px.shape[0]) * (1 - h)
    shirt = np.clip(1 - tr - h - boot, 0, 1); L = G['lum'](px)[..., None]
    px[..., :3] = px[..., :3] * (1 - shirt[..., None]) + shirt[..., None] * (px[..., :3] * .40 + L * .28) * np.array([1.08, .92, .78])     # 色あせた格子
    G['tint'](px, tr, (.33, .27, .13), .45); pale(px, m, G); mk[..., 0] = m; mk[..., 1] = 1 - m; mk[..., 2] = np.where(tr > .5, .42, mk[..., 2] * .4)

def p_medic(part, px, mk, G):
    if part == 'head': return head_infected(.268, .93, (.52, .53, .495))(px, mk, G)
    if part == 'opacity': return hair_paint(px, mk, .7)
    h = hands(px, G, .84, .21); m = G['blur'](h * skin_of(px, G, 1.1)); tr = np.maximum(R(px, G, 0, 0, .285, .42), R(px, G, .715, 0, 1, .42)); inner = G['isl'](lambda lo, hi, k: 60 < k < 110 and hi[0] < .11 and lo[0] > -.11 and hi[2] > 1.4, px.shape[0])
    boot = G['shoes'](px.shape[0]); coat = np.clip(1 - tr - h - inner - boot, 0, 1)
    G['tint'](px, coat, (.585, .58, .53), 1.7); G['tint'](px, tr, (.235, .31, .315), 1.3); G['tint'](px, inner, (.26, .33, .335), 1.2); G['tint'](px, boot * (G['lum'](px) > .25), (.20, .19, .18), 1.)
    pale(px, m, G, (.52, .53, .495)); mk[..., 0] = m; mk[..., 1] = 1 - m; mk[..., 2] *= .3

def p_woods(part, px, mk, G):
    n = px.shape[0]
    if part == 'head':
        cap = np.maximum(np.maximum(R(px, G, 0, 0, .335, .27, n), R(px, G, .665, 0, 1, .27, n)), R(px, G, .19, .70, 1, 1, n)); keep = px[..., :3].copy(); head_infected(.187, .713, (.545, .52, .465), .62, 1.3)(px, mk, G)
        L = G['lum'](keep)[..., None]; k = np.power(L / .7, 1.4) * np.array([.17, .115, .085]) * 1.35; px[..., :3] = px[..., :3] * (1 - cap[..., None]) + k * cap[..., None]; mk[..., 0] *= 1 - cap; mk[..., 1] = cap; mk[..., 2] = np.where(cap > .5, .06, mk[..., 2]); return
    h = hands(px, G); m = G['blur'](h * skin_of(px, G, 1.1)); tr = np.maximum(R(px, G, 0, 0, .30, .46), R(px, G, .70, 0, 1, .46)); belt = tr * G['sm'](1.25, 1.6, px[..., 0] / np.maximum(px[..., 2], .02))
    boot = G['shoes'](px.shape[0]) * (1 - h); shirt = np.clip(1 - tr - h - boot, 0, 1)
    G['tint'](px, shirt, (.215, .215, .165), 1.05); G['tint'](px, tr * (1 - belt), (.235, .20, .165), .9); px[..., :3] = np.where((np.maximum(belt, boot) > .5)[..., None], px[..., :3] * .5, px[..., :3])
    pale(px, m, G, (.545, .52, .465)); mk[..., 0] = m; mk[..., 1] = 1 - m; mk[..., 2] *= .35

def p_drifter(part, px, mk, G):
    if part == 'head': return head_infected(.263, .93, (.605, .59, .57))(px, mk, G)
    if part == 'opacity': return hair_paint(px, mk, .55)
    side = np.maximum(R(px, G, 0, 0, .30, 1), R(px, G, .70, 0, 1, 1)); shorts = side * np.maximum(R(px, G, 0, 0, 1, .252), 0); slv = side * R(px, G, 0, .43, 1, .622); shoe = G['shoes'](px.shape[0])
    limb = side * np.clip(1 - shorts - slv - shoe, 0, 1); m = G['blur'](limb * G['sm'](.12, .25, G['lum'](px))); torso = np.clip(1 - side - shoe, 0, 1)
    c = np.maximum(torso, slv); G['tint'](px, c, (.44, .43, .395), .95); G['tint'](px, shorts, (.215, .225, .235), .9); G['tint'](px, shoe * (G['lum'](px) > .12), (.33, .30, .26), .8)
    pale(px, m, G, (.595, .575, .555), blood=.22); mk[..., 0] = m; mk[..., 1] = 1 - m; mk[..., 2] *= .35

def p_towns(part, px, mk, G):
    if part == 'head': return head_infected(.263, .93, (.60, .59, .55), .8, 1.18)(px, mk, G)
    if part == 'opacity': return hair_paint(px, mk, .8)
    n = px.shape[0]; r, g, b, L = hue_masks(px, G); arm = np.maximum(R(px, G, .0, .27, .372, .54), R(px, G, .628, .27, 1, .54)); hd = np.maximum(R(px, G, 0, 0, .205, .27), R(px, G, .795, 0, 1, .27))
    tr = np.maximum(R(px, G, 0, .57, .335, 1), R(px, G, .665, .57, 1, 1)); shoe = G['shoes'](px.shape[0]) * (1 - hd); pur = G['blur'](G['sm'](1.15, 1.4, b / np.maximum(g, .02)) * G['sm'](.62, .78, b / np.maximum(r, .02)) * (L > .02), 2) * (1 - arm) * (1 - hd)
    chest = np.clip(1 - arm - hd - tr - shoe - (pur > .3), 0, 1) * R(px, G, .28, .24, .72, .56); m = G['blur'](np.maximum(hd * skin_of(px, G, 1.1), chest * (L > .12)))
    # 腕は手編みの上着の袖にする
    y, x = np.mgrid[0:n, 0:n] / n; ku, kv = x * 150, y * 150; knit = .93 + .07 * np.abs(np.sin(kv * np.pi + np.abs(((ku) % 1) - .5) * 2.2)) - .08 * (np.abs((ku % 1) - .5) > .40)
    # 入れ墨と腕輪を消してから編み目にする
    base = np.array([.30, .27, .235]); px[..., :3] = px[..., :3] * (1 - arm[..., None]) + (base * knit[..., None]) * arm[..., None]
    G['tint'](px, pur, (.42, .37, .34), .85); G['tint'](px, tr, (.17, .155, .15), .8); pale(px, m, G, (.60, .59, .55)); mk[..., 0] = m; mk[..., 1] = 1 - m; mk[..., 2] = np.where(arm > .5, .03, mk[..., 2] * .3)

def near(J, b, d): return tuple(np.array(J[b]) + np.array(d))
def slack(jaw, tw, lid, brow=0):
    """力の抜けた口元と、左右で違うまぶた。"""
    return {'MJaw': ((tw * .0005, .0, -.0005), (jaw, 0, tw * .5)), 'LMouthCorner': ((0, .001, -.0035), (0, 0, 0)), 'RMouthCorner': ((0, .001, -.0015), (0, 0, 0)), 'LEyeBlinkTop': ((0, 0, -.0032 * lid), (0, 0, 0)), 'REyeBlinkTop': ((0, 0, -.0018 * lid), (0, 0, 0)),
            'LEyeBlinkBottom': ((0, 0, -.0012), (0, 0, 0)), 'REyeBlinkBottom': ((0, 0, -.0014), (0, 0, 0)), 'LInnerEyebrow': ((0, 0, .003 * brow), (0, 0, 0)), 'RInnerEyebrow': ((0, 0, .003 * brow), (0, 0, 0)), 'LUpperlip': ((0, 0, .001), (0, 0, 0)), 'RUpperlip': ((0, 0, .0022), (0, 0, 0))}

def sleeve(c, me, J, W, off=.0075):
    """素肌の腕を、厚みのある袖の太さにふくらませる。"""
    for s in 'LR':
        a, b, h = (np.array(J[f'{s} {k}']) for k in ('UpperArm', 'Forearm', 'Hand')); w = np.clip(W(me, lambda n: n in (f'Bip01 {s} UpperArm', f'Bip01 {s} Forearm')), 0, 1)
        for p, q in ((a, b), (b, h)):
            d = q - p; L = np.linalg.norm(d); d /= L; t = (c - p) @ d; k = (t > 0) & (t < L) & (w > .5); o = p + t[:, None] * d; v = c - o; r = np.linalg.norm(v, axis=1); c[k] += (v / np.maximum(r, 1e-4)[:, None])[k] * off

def apron(me, J, shell, W):
    """漁師の防水の前掛け：胸当ては台形、腰から下は一周。縁の線で体を切ってから起こすので、左右がそろう。"""
    import build_characters as B; from mathutils import Vector
    top, bib, waist, hem = J['Neck'][2] - .115, J['Spine2'][2] - .045, J['Spine'][2] + .115, .60; x0, x1 = .108, .205; k = (x1 - x0) / (bib - waist); front = lambda c: c.y < .05 and c.z > waist - .02
    P = [(Vector((0, 0, top)), Vector((0, 0, 1)), front), (Vector((0, 0, bib)), Vector((0, 0, 1)), front), (Vector((0, 0, waist)), Vector((0, 0, 1)), lambda c: c.z > .8), (Vector((0, 0, hem)), Vector((0, 0, 1)), lambda c: c.z < .8)]
    for s in (1, -1): P += [(Vector((s * x0, 0, 0)), Vector((1, 0, 0)), lambda c: front(c) and c.z > bib - .02), (Vector((s * x0, 0, bib)), Vector((s, 0, k)).normalized(), lambda c: front(c) and c.z < bib + .02)]
    B.cut_lines(me, P); names = [s.material.name for s in me.material_slots]; arm = W(me, lambda n: 'Arm' in n or 'arm' in n or 'Hand' in n or 'Finger' in n)
    def pick(f):
        c = f.calc_center_median()
        if 'body' not in names[f.material_index] or not hem < c.z < top or max(arm[v.index] for v in f.verts) > .45: return False
        if c.z < waist: return True
        return c.y < .03 and (f.normal.y < .25) and abs(c.x) < (x0 if c.z > bib else x0 + (bib - c.z) * k)
    return shell(me, pick, .0125, 'shell', puff=lambda c: .020 * min(1, max(0, (waist - .10 - c.z) / .22)), hide=lambda c: c.z > hem + .115)      # 裾へ向けて脚から離す

def vest(me, J, shell, W):
    arm = W(me, lambda n: 'Arm' in n or 'Forearm' in n or 'Hand' in n or 'Finger' in n); names = [s.material.name for s in me.material_slots]
    def pick(f):
        c = f.calc_center_median(); return 'body' in names[f.material_index] and .955 < c.z < 1.43 and max(arm[v.index] for v in f.verts) < .42 and not (c.y < 0 and abs(c.x) < .012 + max(0, c.z - 1.24) * .28)
    return shell(me, pick, .013, 'shell', .95)

# ---- 生存者 ----
def tired(px, mk, G, cx, cy):
    m = G['blur'](skin_of(px, G), 3); inner = R(px, G, 0, .6, .13, 1, px.shape[0]); m *= 1 - inner; L = G['lum'](px)[..., None]; px[..., :3] = px[..., :3] * (1 - .16 * m[..., None]) + L * np.array([1.02, .97, .92]) * .16 * m[..., None]
    mk[..., 0] = m; mk[..., 1] = 0; mk[..., 2] = np.clip(mk[..., 2] * .8 + .05, 0, 1); hair_mean(px, m, G); eye(px, mk, G, cx, cy, 0, False)

def v_man(vest, sweater, trouser):
    def f(part, px, mk, G):
        if part != 'body': return
        r, g, b, L = hue_masks(px, G); side = np.maximum(R(px, G, 0, 0, .285, 1), R(px, G, .715, 0, 1, 1)); tr = side * R(px, G, 0, 0, 1, .43); slv = side * R(px, G, 0, .43, 1, .835); core = R(px, G, .285, 0, .715, .86); green = G['sm'](1.0, 1.12, g / np.maximum(r, .01)) * (L < .35)
        tan = G['blur'](core * G['sm'](1.25, 1.5, r / np.maximum(b, .02)) * G['sm'](.22, .32, L) * (1 - green)); G['tint'](px, np.maximum(slv, core * green), sweater, .85); G['tint'](px, tan, vest, 1.); G['tint'](px, tr, trouser, .9)
    return f

def hair_strokes(px, mk, n, count=2600):
    """生え際に短い毛を1本ずつ描く。肌と髪の境いから肌の側へ、向き・長さ・太さをばらつかせる。"""
    s = mk[..., 0]; k = n // 256; m = s[::k, ::k].copy()
    for _ in range(3): m = (np.roll(m, 1, 0) + np.roll(m, -1, 0) + np.roll(m, 1, 1) + np.roll(m, -1, 1) + 2 * m) / 6
    gy, gx = np.gradient(m); H = m.shape[0]; yy, xx = np.mgrid[0:H, 0:H] / H; up = 1 - yy; zone = (np.hypot(gx, gy) > .06) & (m > .25) & (m < .75) & (up > .10) & (up < .30) & (np.abs(xx - .5) < .285); P = np.argwhere(zone); rng = np.random.default_rng(11)
    if not len(P): print('@@ 生え際 見つからない'); return
    a = np.zeros((n, n), np.float32); base = HM['c']
    for i in rng.integers(0, len(P), count):
        r, c = P[i]; g = np.array([gy[r, c], gx[r, c]]); g /= np.linalg.norm(g) + 1e-9; t = rng.normal(0, .45); d = np.array([g[0] * math.cos(t) - g[1] * math.sin(t), g[0] * math.sin(t) + g[1] * math.cos(t)]); L = rng.uniform(14, 46) * n / 2048 * (1.5 if rng.random() < .12 else 1); p = (np.array([r, c]) + rng.random(2)) * k - d * L * .55; q = np.arange(0, 1, .5 / L); bend = rng.normal(0, .25); w = rng.uniform(.55, 1.)
        y = p[0] + d[0] * L * q - d[1] * bend * L * q * q; x = p[1] + d[1] * L * q + d[0] * bend * L * q * q; v = w * (1 - q) ** .6; yi, xi = y.astype(int), x.astype(int); ok = (yi >= 1) & (xi >= 1) & (yi < n - 1) & (xi < n - 1); yi, xi, v = yi[ok], xi[ok], v[ok]
        np.maximum.at(a, (yi, xi), v); np.maximum.at(a, (yi, xi + 1), v * .45)
    a = np.clip(a, 0, 1) * .88; px[..., :3] = px[..., :3] * (1 - a[..., None]) + base * .62 * a[..., None]; mk[..., 0] *= 1 - a * .8; print('@@ 生え際の毛', count, '境い', len(P))

def p_man(part, px, mk, G):
    if part == 'head':
        tired(px, mk, G, .268, .93); n = px.shape[0]; y, x = np.mgrid[0:n, 0:n] / n; y = 1 - y; rng = np.random.default_rng(8); f = G['blur'](np.repeat(np.repeat(rng.random((n // 16, n // 4)).astype(np.float32), 16, 0), 4, 1), 2)      # 頭皮に短い毛を描き、生え際の一直線を消す
        # 頭皮の明るい分け目を、すぐ下の短い髪の質感で埋める
        ax = np.abs(x - .5); zone = np.maximum(G['sm'](.012, -.010, y - (.128 + .040 * G['sm'](.085, .160, ax))), G['sm'](.165, .195, ax) * G['sm'](.235, .195, y)); L_ = G['blur'](G['lum'](px), 3); src = np.roll(px[..., :3], int(n * .060), 0); src = np.where((G['lum'](src) < .36)[..., None], src, HM['c'] * (.8 + .7 * f[..., None])); fill = G['blur'](zone * G['sm'](.255, .36, L_), 2)
        px[..., :3] = px[..., :3] * (1 - fill[..., None]) + src * fill[..., None]; mk[..., 0] *= 1 - fill
        hair_strokes(px, mk, n); return
        edge = .128 + .10 * np.abs(x - .5) ** 1.5 + .055 * (f - .5); sc = G['sm'](.022, -.022, y - edge) * (np.abs(x - .5) < .20) * mk[..., 0]; c = HM['c'] * (.75 + .6 * f[..., None]); px[..., :3] = px[..., :3] * (1 - .86 * sc[..., None]) + c * .86 * sc[..., None]; mk[..., 0] *= 1 - .8 * sc; return
    if part == 'opacity': return hair_paint(px, mk, .8)
    base_man((.40, .385, .34), (.275, .305, .345))(part, px, mk, G); man_skin(px, mk, G)

def base_man(shirt, trouser):
    """服を脱いだ時の土台：くたびれた長そでのシャツとズボン、革の靴。"""
    def f(part, px, mk, G):
        if part != 'body': return
        n = px.shape[0]; h = hands(px, G); side = np.maximum(R(px, G, 0, 0, .285, 1), R(px, G, .715, 0, 1, 1)); tr = side * R(px, G, 0, 0, 1, .435); shoe = G['shoes'](n) * (1 - h); fore = side * R(px, G, 0, .70, 1, .865) * G['blur'](skin_of(px, G, 1.1)) * (1 - shoe); sh = np.clip(1 - tr - shoe - side * R(px, G, 0, .70, 1, 1), 0, 1) ; sh = np.maximum(sh, side * R(px, G, 0, .435, 1, .75) * (1 - fore) * (1 - shoe))
        G['tint'](px, sh, shirt, .95); G['tint'](px, tr, trouser, .9); G['tint'](px, shoe, (.20, .125, .075), .8)
        rib = .90 + .10 * np.sin(np.arange(n)[None, :] / n * np.pi * 2 * 110); px[..., :3] = px[..., :3] * (1 - fore[..., None]) + fore[..., None] * np.array([.27, .265, .25]) * rib[..., None]      # まくった袖の先は肌着の袖
    return f

def man_skin(px, mk, G): px[..., :3] *= 1 - np.minimum(1, R(px, G, 0, .74, .06, .85, px.shape[0]))[..., None] * .75; m = G['blur'](hands(px, G) * skin_of(px, G, 1.1)); mk[..., 0] = m; mk[..., 1] = 1 - m; mk[..., 2] *= .45

def v_woman(shirt, jeans, hair=None):
    def f(part, px, mk, G):
        if part != 'body': return
        r, g, b, L = hue_masks(px, G); arm = np.maximum(R(px, G, .03, .29, .225, .485), R(px, G, .775, .29, .97, .485)); pink = G['blur'](G['sm'](1.0, 1.12, b / np.maximum(g, .02)) * G['sm'](1.25, 1.5, r / np.maximum(g, .02)) * (L > .05), 2) * (1 - arm)
        jn = np.maximum(R(px, G, 0, .565, .325, 1), R(px, G, .675, .565, 1, 1)) * (1 - pink); G['tint'](px, pink, shirt, .9); G['tint'](px, jn, jeans, .85)
    return f

def p_woman(part, px, mk, G):
    r, g, b, L = hue_masks(px, G); n = px.shape[0]
    if part == 'head':
        y, x = np.mgrid[0:n, 0:n] / n; y = 1 - y; face = np.maximum(G['sm'](1.0, .86, np.hypot((x - .5) / .235, (y - .33) / .285)), G['sm'](.40, .47, y) * (1 - R(px, G, 0, 0, 0, 0, n)) * (1 - R(px, G, .48, .62, 1, 1, n)))
        ears = np.maximum(G['sm'](.05, .03, np.hypot(x - .235, y - .375)), G['sm'](.05, .03, np.hypot(x - .765, y - .375))); hair = G['blur'](np.clip(1 - np.maximum(face, ears), 0, 1) * (1 - R(px, G, 0, .6, .38, 1, n)) * np.maximum(R(px, G, 0, 0, 1, .47, n), R(px, G, .48, .62, 1, 1, n) * (y > .80 - (x - .5) * .36)), 4)
        px[..., :3] = px[..., :3] * (1 - hair[..., None]) + (np.power(L, 1.35)[..., None] * np.array([.62, .42, .29])) * hair[..., None]; tired(px, mk, G, .263, .93); mk[..., 0] *= 1 - hair; return
    if part == 'opacity': px[..., :3] = np.power(L, 1.35)[..., None] * np.array([.62, .42, .29]); mk[..., 2] = .10; return
    v_woman((.44, .30, .235), (.225, .25, .285))(part, px, mk, G); woman_skin(px, mk, G)

def woman_skin(px, mk, G):
    """袖口から先に、うね編みの肌着の袖を描き、手と首だけを肌にする。"""
    r, g, b, L = hue_masks(px, G); n = px.shape[0]
    y, x = np.mgrid[0:n, 0:n] / n; arm = G['blur'](np.maximum(R(px, G, 0, .29, .232, .485), R(px, G, .768, .29, 1, .485)) * (skin_of(px, G, 1.15) > .2), 2); rib = .86 + .14 * np.sin(x * np.pi * 2 * 95) * 1; px[..., :3] = px[..., :3] * (1 - arm[..., None]) + arm[..., None] * np.array([.20, .20, .205]) * rib[..., None]
    hd = np.maximum(R(px, G, 0, 0, .215, .27), R(px, G, .785, 0, 1, .27)); m = G['blur'](np.maximum(hd, R(px, G, .40, .40, .60, .60)) * skin_of(px, G, 1.1) * (b < g)); mk[..., 0] = m; mk[..., 1] = 1 - m; mk[..., 2] *= .4

SL = (15000, 4000, 1000); IL = (12000, 3000, 900)
# 身長 m、頭身、各部の倍率（元の素材に対して）。全員を同じ体格にしない
PLAN = {
 'SurvivorM': dict(stature=1.77, heads=7.75, leg=1.13, torso=.94, arm_=1.05, shoulder=.985, neckL=1.12, neckR=.90, hand=1.05, foot=.96, crotch=.480),
 'SurvivorF': dict(stature=1.65, heads=7.45, leg=1.03, torso=.97, arm_=1.08, shoulder=1.04, neckL=1.05, neckR=.97, hand=1.0, foot=1.04, crotch=.476),
 'InfectedFisher': dict(stature=1.72, heads=7.35, leg=1.08, torso=.96, arm_=1.03, shoulder=1.04, neckL=1.0, neckR=.98, hand=1.07, foot=.97, girth=1.06, crotch=.465),
 'InfectedMedic': dict(stature=1.83, heads=7.8, leg=1.16, torso=.95, arm_=1.09, shoulder=.97, neckL=1.16, neckR=.86, hand=1.07, foot=.98, girth=.97, crotch=.492),
 'InfectedWoods': dict(stature=1.79, heads=7.6, leg=1.12, torso=.95, arm_=1.06, shoulder=1.03, neckL=1.08, neckR=.93, hand=1.06, foot=.96, crotch=.478),
 'InfectedDrifter': dict(stature=1.73, heads=7.5, leg=1.13, torso=.95, arm_=1.05, shoulder=.95, neckL=1.14, neckR=.87, hand=1.04, foot=.98, girth=.96, crotch=.484),
 'InfectedTowns': dict(stature=1.61, heads=7.3, leg=1.0, torso=.98, arm_=1.07, shoulder=1.01, neckL=1.04, neckR=.95, hand=1.0, foot=1.04, crotch=.470),
}
SPECS = {
 'SurvivorM': dict(body='Male_Adult_08', infected=False, seed=1, lods=SL, paint=p_man, paint_skin=man_skin, strands=0, hairline=0, grime=.34, tide=0, head_w=1.9,
    variants={'B': base_man((.30, .20, .165), (.235, .215, .175)), 'C': base_man((.235, .27, .30), (.165, .17, .165))}, wear_items=('work_vest', 'canvas_bag', 'wool_cap', 'wool_coat', 'oilskin')),
 'SurvivorF': dict(body='Female_Adult_01', infected=False, paint_skin=woman_skin, strands=0, hairline=0, seed=2, lods=SL, paint=p_woman, grime=.32, tide=0, wear_items=('work_vest', 'canvas_bag', 'wool_cap', 'wool_coat', 'oilskin'), shape=lambda c, me, J, W: sleeve(c, me, J, W, .0035),
    variants={'B': v_woman((.33, .335, .30), (.20, .19, .18)), 'C': v_woman((.215, .265, .31), (.27, .245, .20))}),
 'InfectedFisher': dict(body='Construction_Male_01', drop=('helmet', 'tools', 'opacity'), infected=True, seed=3, lods=IL, paint=p_fisher, grime=1.155, tide=.62, face=slack(2.5, 3, 1.), gaunt=(.10, .16, 1.0, 1.0), shell=apron, shell_hem=(.61, .69), shell_kind='oil', shell_rgb=((.19, .125, .03), (.10, .068, .022)), shell_rough=(.38, .66),
    rips=(((.40, .0, 1.235), .10), ((-.10, .12, 1.36), .085))),
 'InfectedMedic': dict(body='Medical_Male_01', infected=True, seed=4, lods=IL, paint=p_medic, strands=150, hairline=70, strand_len=.058, grime=.8, tide=.52, face=slack(4, -4, .4, .8), gaunt=(.14, .2, 1.1, 1.25), hem=(.655, .74, lambda lo, hi, k: .55 < lo[2] < .82 and max(abs(lo[0]), abs(hi[0])) < .45),
    cut=lambda mn, f, uv: 'body' in mn and all(.40 < l[uv].uv.x < .62 and l[uv].uv.y < .115 for l in f.loops), rips=(((-.47, -.02, 1.16), .11), ((.12, -.12, .50), .10))),
 'InfectedWoods': dict(body='Wood_Male_01', infected=True, seed=5, lods=IL, paint=p_woods, grime=.9, tide=.36, face=slack(2, 4, 1.6), gaunt=(.08, .13, .95, .9), rips=(((-.10, -.11, .50), .115), ((.30, .02, 1.34), .10), ((-.45, -.02, 1.17), .075))),
 'InfectedDrifter': dict(body='Male_Adult_01', infected=True, seed=6, lods=IL, paint=p_drifter, strands=130, hairline=60, strand_len=.05, grime=.85, tide=.74, face=slack(5.5, 2, .2, 1.), gaunt=(.17, .22, 1.35, 1.3), rips=(((.07, -.12, 1.16), .10), ((-.24, .03, 1.38), .08))),
 'InfectedTowns': dict(body='Female_Adult_03', infected=True, seed=7, lods=IL, paint=p_towns, strands=120, hairline=50, strand_len=.075, grime=.8, tide=.58, face=slack(3.5, -3, .8), gaunt=(.12, .15, 1.1, 1.1), shape=lambda c, me, J, W: sleeve(c, me, J, W, .009), rips=(((.36, .0, 1.22), .075), ((-.10, -.10, .50), .10), ((.05, -.12, 1.0), .08))),
}

for _n, _p in PLAN.items(): SPECS[_n]['body_plan'] = _p
