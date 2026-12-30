"""動きの土台：骨の向きの計算、手足の逆運動学、武器と手の位置合わせ、曲線、測定。
座標は前=-Y、上=+Z、体の左=+X、単位 m。角度は度。pitch+ は前へ倒す、yaw+ は左へ回す、roll+ は左へ傾ける。"""
import numpy as np, math, os
HERE = os.path.dirname(os.path.abspath(__file__)); FPS = 30
v3 = lambda *a: np.array(a, float)
def unit(v): return v / max(np.linalg.norm(v), 1e-9)
def rx(a): c, s = math.cos(math.radians(a)), math.sin(math.radians(a)); return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])
def ry(a): c, s = math.cos(math.radians(a)), math.sin(math.radians(a)); return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
def rz(a): c, s = math.cos(math.radians(a)), math.sin(math.radians(a)); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])
def rot(p, y, r): return rz(y) @ rx(p) @ ry(r)
def axis(a, deg):
    a = unit(a); t = math.radians(deg); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]]); return np.eye(3) + math.sin(t) * K + (1 - math.cos(t)) * K @ K
def between(a, b):
    a, b = unit(a), unit(b); c = np.cross(a, b); s = np.linalg.norm(c)
    if s < 1e-8: return np.eye(3)
    return axis(c, math.degrees(math.atan2(s, a @ b)))
def frame(d, p):
    """d を第1軸、p を第2軸の手がかりにした直交座標。"""
    d = unit(d); p = unit(p - d * (p @ d)); return np.stack([d, p, np.cross(d, p)], 1)
def ortho(R): u, _, w = np.linalg.svd(R); return u @ np.diag([1, 1, np.sign(np.linalg.det(u @ w))]) @ w
def slerp(A, B, t):
    D = A.T @ B; an = math.acos(np.clip((np.trace(D) - 1) / 2, -1, 1))
    if an < 1e-6: return A.copy()
    if an > math.pi - 1e-3: return ortho(A * (1 - t) + B * t)
    ax = np.array([D[2, 1] - D[1, 2], D[0, 2] - D[2, 0], D[1, 0] - D[0, 1]]); return A @ axis(ax, math.degrees(an) * t)

class K:
    """鍵となる値をなめらかにつなぐ曲線。行き過ぎない3次補間（単調）。山と谷で必ず速さが 0 になり、加速と減速が付く。"""
    def __init__(s, *keys):
        s.t = np.array([k[0] for k in keys], float); s.v = np.array([np.atleast_1d(k[1]) for k in keys], float); n = len(s.t); s.m = np.zeros_like(s.v)
        if n > 1:
            h = np.diff(s.t)[:, None]; d = np.diff(s.v, axis=0) / h
            for i in range(1, n - 1):
                a, b = d[i - 1], d[i]; w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
                with np.errstate(divide='ignore', invalid='ignore'): m = (w1 + w2) / (w1 / a + w2 / b)
                s.m[i] = np.where(a * b > 0, m, 0)
    def __call__(s, t):
        if t <= s.t[0]: r = s.v[0]
        elif t >= s.t[-1]: r = s.v[-1]
        else:
            i = int(np.searchsorted(s.t, t, 'right') - 1); h = s.t[i + 1] - s.t[i]; u = (t - s.t[i]) / h; r = (2 * u ** 3 - 3 * u ** 2 + 1) * s.v[i] + (u ** 3 - 2 * u ** 2 + u) * h * s.m[i] + (-2 * u ** 3 + 3 * u ** 2) * s.v[i + 1] + (u ** 3 - u ** 2) * h * s.m[i + 1]
        return r if len(r) > 1 else float(r[0])
def noise(t, seed, f=1., n=3):
    """なめらかな揺らぎ（-1〜1 くらい）。"""
    r = np.random.default_rng(seed); return sum(math.sin(2 * math.pi * f * k * t * r.uniform(.8, 1.2) + r.uniform(0, 6.28)) / k for k in range(1, n + 1)) / 1.6
def loopnoise(t, T, seed, n=4):
    """T 秒でちょうど元へ戻る揺らぎ。"""
    r = np.random.default_rng(seed); return sum(math.sin(2 * math.pi * k * t / T + r.uniform(0, 6.28)) * r.uniform(.4, 1) / k for k in range(1, n + 1)) / 1.4

class Rig:
    def __init__(s, npz):
        z = np.load(npz, allow_pickle=True); s.names = list(z['names']); s.par = list(z['par']); s.head = z['head']; s.rest = z['rest']; s.idx = {n: i for i, n in enumerate(s.names)}; s.n = len(s.names)
        s.off = [None if p < 0 else s.rest[p].T @ (s.head[i] - s.head[p]) for i, p in enumerate(s.par)]; s.desc = {i: np.array([j for j in range(s.n) if s._under(j, i)]) for i in range(s.n)}
        s.pp = np.maximum(np.array(s.par), 0); s.offm = np.array([np.zeros(3) if o is None else o for o in s.off]); s.grip = {}
        for k in 'LR':                                                       # 手の中の棒の向き Y・手のひら Z・位置
            i, h = s.idx[f'Socket_{k}Hand'], s.idx[f'{k} Hand']; s.grip[k] = (s.rest[h].T @ s.rest[i][:, 1], s.rest[h].T @ s.rest[i][:, 2], s.off[i])
        s.sole = {k: min(0, 0) for k in 'LR'}; s.ankle = s.head[s.idx['L Foot']][2]
    def _under(s, j, i):
        while j >= 0:
            if j == i: return True
            j = s.par[j]
        return False

FREE = [False]     # 素手の動きの間だけ True。手首の回る範囲に収める
class St:
    """1こまの姿勢。R は各骨の世界の向き、pel は腰の位置。"""
    def __init__(s, rig, R, pel): s.g, s.R, s.pel = rig, R.copy(), np.array(pel, float); s.fk()
    def copy(s): return St(s.g, s.R, s.pel)
    def fk(s):
        g = s.g; s.X = np.zeros((g.n, 3)); d = np.einsum('nij,nj->ni', s.R[g.pp], g.offm)
        for i, p in enumerate(g.par): s.X[i] = s.pel if p < 0 else s.X[p] + d[i]
        return s
    def x(s, b): return s.X[s.g.idx[b]]
    def r(s, b): return s.R[s.g.idx[b]]
    def turn(s, b, Q, fk=True):
        j = s.g.desc[s.g.idx[b]]; s.R[j] = Q @ s.R[j]
        if fk: s.fk()
    def set(s, b, R): s.turn(b, R @ s.r(b).T)
    def limb(s, a, b, c, target, pole, endR=None, twist=0.):
        """a-b-c の2節の手足を target へ届かせる。pole は膝や肘の向く方向。"""
        g = s.g; ia, ib, ic = g.idx[a], g.idx[b], g.idx[c]; A = s.X[ia]; L1, L2 = np.linalg.norm(g.off[ib]), np.linalg.norm(g.off[ic]); v = target - A; D = np.linalg.norm(v); d = min(D, (L1 + L2) * .998); d = max(d, abs(L1 - L2) + .02); n = unit(v)
        p = pole - n * (pole @ n); p = unit(p) if np.linalg.norm(p) > 1e-4 else unit(np.cross(n, v3(1, 0, 0))); ca = (L1 ** 2 + d * d - L2 ** 2) / (2 * L1 * d); k = A + n * L1 * ca + p * L1 * math.sqrt(max(0, 1 - ca * ca)); e = A + n * d
        h = g.head; r0 = h[ib] - (h[ia] + (h[ic] - h[ia]) * .5); rp = r0 if np.linalg.norm(np.cross(unit(h[ib] - h[ia]), unit(r0))) > .02 else v3(0, -1, 0)
        E = s.r(c).copy() if endR is None else endR; s.set(a, frame(k - A, p) @ frame(h[ib] - h[ia], rp).T @ g.rest[ia]); F = frame(e - k, p) @ frame(h[ic] - h[ib], rp).T @ g.rest[ib]
        if twist:                                                            # 手首のねじれを前腕へ分ける
            ax = unit(e - k); H0 = F @ g.rest[ib].T @ g.rest[ic]; q = E @ H0.T; w = np.array([q[2, 1] - q[1, 2], q[0, 2] - q[2, 0], q[1, 0] - q[0, 1]]); an = (math.degrees(2 * math.atan2(w @ ax, 1 + np.trace(q))) + 180) % 360 - 180
            if FREE[0]: a2 = an if abs(an) < 95 else np.sign(an) * 95 * (180 - abs(an)) / 85; E = axis(ax, a2 - an) @ E; an = a2
            u = np.clip((abs(an) - 115) / 65, 0, 1); F = axis(ax, an * twist * (1 - u * u * (3 - 2 * u))) @ F      # 真裏（180度）で向きが飛ばないよう、手前で0へ戻す
        s.set(b, F); s.set(c, E); return max(0., D - (L1 + L2) * .998)
    def leg(s, k, ankle, footR=None, pole=v3(0, -1, 0)): return s.limb(f'{k} Thigh', f'{k} Calf', f'{k} Foot', ankle, pole, footR)
    def hand(s, k, pos, stick, palm, pole):
        """手の中の棒の中心を pos、棒の先を stick、手のひらを palm へ向ける。"""
        y, z, o = s.g.grip[k]; H = frame(stick, palm) @ frame(y, z).T; return s.limb(f'{k} UpperArm', f'{k} Forearm', f'{k} Hand', pos - H @ o, pole, H, .55)
    def fingers(s, k, curl, thumb=None, spread=0.):
        """curl 0=伸ばす 1=握る。数または指ごとの4つの値。基準の向きからやり直す。"""
        g = s.g; h = s.r(f'{k} Hand'); hi = g.idx[f'{k} Hand']; Q0 = h @ g.rest[hi].T; ax = h @ g.grip[k][0]; pm = h @ g.grip[k][1]; c4 = np.broadcast_to(np.atleast_1d(np.asarray(curl, float)), (4,)); thumb = c4[0] if thumb is None else thumb
        for f in range(1, 5):
            d = Q0 @ (g.head[g.idx[f'{k} Finger{f}1']] - g.head[g.idx[f'{k} Finger{f}']]); sg = 1 if np.cross(ax, d) @ pm > 0 else -1; q = axis(ax, sg * spread * (f - 2.5) * 0); tot = 0
            for sfx, deg in (('', 62), ('1', 78), ('2', 42)): tot += deg * c4[f - 1]; i = g.idx[f'{k} Finger{f}{sfx}']; s.R[i] = q @ axis(ax, sg * tot) @ Q0 @ g.rest[i]
        d = unit(Q0 @ (g.head[g.idx[f'{k} Finger02']] - g.head[g.idx[f'{k} Finger0']])); a2 = np.cross(d, unit(pm + .55 * unit(Q0 @ (g.head[g.idx[f'{k} Finger2']] - g.head[hi])))); tot = 0
        for sfx, deg in (('', 26), ('1', 32), ('2', 34)): tot += deg * thumb; i = g.idx[f'{k} Finger0{sfx}']; s.R[i] = axis(a2, tot) @ Q0 @ g.rest[i]
        s.fk()
    def jaw(s, deg): s.turn('MJaw', axis(s.r('Head') @ s.g.rest[s.g.idx['Head']].T @ v3(1, 0, 0), deg))

def on_floor(s, w=1.):
    """倒れた姿勢を床の上に収める。胴・頭・手・ひじ・ひざの太さぶん、骨を床から離す。"""
    g = s.g; lift = max([0.] + [r - s.x(b)[2] for b, r in (('Pelvis', .095), ('Spine1', .095), ('Spine2', .10), ('Neck', .07), ('Head', .055))]); s.pel = s.pel + v3(0, 0, lift * w); s.fk()
    for k in 'LR':
        H, W_ = s.x(f'{k} UpperArm').copy(), s.x(f'{k} Hand').copy(); E = s.x(f'{k} Forearm').copy(); W2 = W_.copy(); W2[2] = max(W2[2], .045)
        if E[2] < .055 or W2[2] != W_[2]:
            p0 = E - (H + W_) / 2; R = s.r(f'{k} Hand').copy()
            for m in np.linspace(0, 1, 9):
                s.limb(f'{k} UpperArm', f'{k} Forearm', f'{k} Hand', W2, unit(p0 + 1e-3) * (1 - m) + v3(0, 0, 1) * m, R)
                if s.x(f'{k} Forearm')[2] >= .055: break
        H, A = s.x(f'{k} Thigh').copy(), s.x(f'{k} Foot').copy(); N = s.x(f'{k} Calf').copy()
        if N[2] < .068 or A[2] < .050:
            p0 = unit(N - (H + A) / 2 + 1e-4); R = s.r(f'{k} Foot').copy(); T = s.r(f'{k} Toe0').copy(); d = A - H; d[2] = 0; d = unit(d); L = np.linalg.norm(g.off[g.idx[f'{k} Calf']]) + np.linalg.norm(g.off[g.idx[f'{k} Foot']]); A2 = A.copy(); A2[2] = max(A[2], .055); r0 = (A2 - H) @ d; r1 = math.sqrt(max(.01, (L * .992) ** 2 - (A2[2] - H[2]) ** 2))
            for m in np.linspace(0, 1, 13):
                t = A2 + d * (r1 - r0) * m; s.leg(k, t, R, p0); s.set(f'{k} Toe0', T)
                if s.x(f'{k} Calf')[2] >= .068: break
    return s

class Clip:
    def __init__(s, name, frames, loop=False, speed=0., hits=(), root=None, events=None, weapon=None, note=''):
        s.name, s.f, s.loop, s.speed, s.hits, s.root, s.events, s.weapon, s.note = name, frames, loop, speed, hits, root, events or {}, weapon, note
    @property
    def sec(s): return (len(s.f) - 1) / FPS

def load_mocap(rig, n):
    z = np.load(f'{HERE}/work/mocap/{n}.npz'); z = {k: z[k] for k in z.files}; nm = [x.replace('Bip01 ', '') for x in z['names']]; out = []; H = z['H']
    leg = rig.head[rig.idx['L Thigh']][2] / .895      # 体の高さの違いを腰の高さで合わせる
    J = [nm.index(b) if b in nm else -1 for b in rig.names]; pi = nm.index('Pelvis')
    for i in range(len(z['R'])):
        R = np.stack([z['R'][i, j] if j >= 0 else np.eye(3) for j in J]).astype(float)
        for q, j in enumerate(J):
            if j < 0: p = rig.par[q]; R[q] = R[p] @ rig.rest[p].T @ rig.rest[q]
        out.append((R, z['X'][i, pi].astype(float) * leg, H[i].astype(float) * [leg, leg, leg, 1]))
    return out

def blend(a, b, t):
    if t <= 0: return a.copy()
    if t >= 1: return b.copy()
    return St(a.g, np.stack([slerp(x, y, t) for x, y in zip(a.R, b.R)]), a.pel * (1 - t) + b.pel * t)

def seam(frames, k=8):
    """終わりの数こまを始まりへ寄せて、繰り返しのつぎ目を消す。"""
    f = list(frames); n = len(f); D = [f[0].R[i] @ f[-1].R[i].T for i in range(f[0].g.n)]; dp = f[0].pel - f[-1].pel
    for q in range(k):
        t = (q + 1) / k; t = t * t * (3 - 2 * t); s = f[n - k + q]; s.R = np.stack([slerp(np.eye(3), D[i], t) @ s.R[i] for i in range(s.g.n)]); s.pel = s.pel + dp * t; s.fk()
    return f

def flow_of(speed, n): return speed if isinstance(speed, np.ndarray) else np.arange(n)[:, None] * v3(0, speed / FPS, 0)
def foot_lock(frames, speed, thr=.035, blend_f=3):
    """接地中の足を床（その場再生なら後ろへ一定速度で流れる床）に固定し、滑りを取り除く。"""
    g = frames[0].g; n = len(frames)
    for k in 'LR':
        toe = np.array([f.x(f'{k} Toe0') for f in frames]); ank = np.array([f.x(f'{k} Foot') for f in frames]); base = toe[:, 2].min(); ab = ank[:, 2].min(); down = (toe[:, 2] < base + thr) & (ank[:, 2] < ab + .10); wt = np.zeros((n, 3)); w = np.zeros(n); i = 0; flow = flow_of(speed, n)
        while i < n:
            if not down[i]: i += 1; continue
            j = i
            while j + 1 < n and down[j + 1]: j += 1
            if j - i >= 2:
                loc = toe[i:j + 1] - flow[i:j + 1]; anc = np.median(loc[len(loc) // 4: max(len(loc) * 3 // 4, len(loc) // 4 + 1)], 0)
                for q in range(i, j + 1): wt[q, :2] = (anc + flow[q] - toe[q])[:2]; w[q] = 1
            i = j + 1
        dx = wt.copy(); has = w > 0
        if not has.any(): continue
        idx = np.where(has)[0]
        for q in range(n):
            if has[q]: continue
            a = idx[idx < q]; b = idx[idx > q]; da = q - a[-1] if len(a) else 99; db = b[0] - q if len(b) else 99; v = np.zeros(3)
            if len(a) and len(b): t = da / (da + db); t = t * t * (3 - 2 * t); v = wt[a[-1]] * (1 - t) + wt[b[0]] * t
            elif len(a): v = wt[a[-1]]
            elif len(b): v = wt[b[0]]
            dx[q] = v
        for q, f in enumerate(frames): knee = f.x(f'{k} Calf') - (f.x(f'{k} Thigh') + f.x(f'{k} Foot')) / 2; f.leg(k, f.x(f'{k} Foot') + dx[q], f.r(f'{k} Foot').copy(), knee + hips(f) * .07)
    return frames

def lock_loop(frames, speed, thr=.035):
    """繰り返しの動きを3周つなげて足を固定し、中央の1周を使う。端でもつながる。"""
    n = len(frames) - 1; t = [f.copy() for f in frames[:-1]] * 1 + [f.copy() for f in frames[:-1]] + [f.copy() for f in frames]; foot_lock(t, speed, thr); m = t[n:2 * n]; return m + [m[0].copy()]
def hips(f):
    """腰の前の向き。脚がほぼ伸びた時にひざの向きが暴れないよう、少し混ぜる。"""
    d = f.r('Pelvis') @ f.g.rest[f.g.idx['Pelvis']].T @ v3(0, -1, 0); d[2] = 0; return unit(d)
def slip(frames, speed, thr=.012):
    """接地中（つま先が最も低い位置から thr 以内）のつま先の、床に対する速さと、1歩あたりのずれ（mm）。"""
    out = []
    for k in 'LR':
        t = np.array([f.x(f'{k} Toe0') for f in frames]); t = t - flow_of(speed, len(t)); z = t[:, 2]; d = z < z.min() + thr; i = 0
        while i < len(d):
            if d[i]:
                j = i
                while j + 1 < len(d) and d[j + 1]: j += 1
                if j - i >= 2: q = t[i:j + 1, :2]; out.append(np.linalg.norm(q - q.mean(0), axis=1).max() * 2000)
                i = j
            i += 1
    return (float(np.mean(out)), float(np.max(out))) if out else (0., 0.)

def spikes(frames):
    """骨の回転が1こまで跳ぶ量の最大（度）。"""
    m = (0, '', 0)
    for a in range(1, len(frames)):
        D = np.einsum('nij,nik->njk', frames[a - 1].R, frames[a].R); an = np.degrees(np.arccos(np.clip((np.trace(D, axis1=1, axis2=2) - 1) / 2, -1, 1))); i = int(an.argmax())
        if an[i] > m[0]: m = (float(an[i]), frames[0].g.names[i], a)
    return m
def seam_gap(frames):
    a, b = frames[0], frames[-1]; D = np.einsum('nij,nik->njk', a.R, b.R); return float(np.degrees(np.arccos(np.clip((np.trace(D, axis1=1, axis2=2) - 1) / 2, -1, 1))).max()), float(np.linalg.norm(a.pel - b.pel) * 1000)
