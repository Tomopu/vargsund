"""世界の素材づくりの共通関数。Blender 付属の Python（numpy 入り）で動かす。"""
import pathlib, struct, json
import numpy as np, bpy
ROOT = pathlib.Path(__file__).resolve().parents[2]
SRC = ROOT / 'SourceAssets/polyhaven'
OUT = ROOT / 'Assets/_Project/Art/World'
PREV = ROOT / 'Preview/world'

def save_png(path, a):
    """a: HxWx3/4 の 0..1（上の行が先）。"""
    a = np.clip(np.asarray(a, np.float32), 0, 1); h, w = a.shape[:2]
    if a.ndim == 2: a = np.repeat(a[..., None], 3, 2)
    if a.shape[2] == 3: a = np.concatenate([a, np.ones((h, w, 1), np.float32)], 2)
    im = bpy.data.images.new('t', w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'
    im.alpha_mode = 'CHANNEL_PACKED'
    im.pixels.foreach_set(np.ascontiguousarray(a[::-1]).ravel()); im.filepath_raw = str(path); im.file_format = 'PNG'
    pathlib.Path(path).parent.mkdir(parents=True, exist_ok=True); im.save(); bpy.data.images.remove(im)

def load(path, size=None):
    im = bpy.data.images.load(str(path)); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
    if size and tuple(im.size) != (size, size): im.scale(size, size)
    w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im)
    return a.reshape(h, w, 4)[::-1].copy()

def noise(n, beta=2.0, seed=0, ax=1.0, ay=1.0, lo=1):
    """つなぎ目の無い雑音。ax/ay を大きくすると、その向きに細かくなる。平均0・標準偏差1。"""
    r = np.random.default_rng(seed); f = np.fft.rfft2(r.standard_normal((n, n)))
    fy = np.fft.fftfreq(n)[:, None] * n / ay; fx = np.fft.rfftfreq(n)[None] * n / ax
    k = np.sqrt(fx * fx + fy * fy); k[0, 0] = 1; amp = k ** (-beta / 2); amp[k < lo] = 0; amp[0, 0] = 0
    v = np.fft.irfft2(f * amp, (n, n)); return ((v - v.mean()) / v.std()).astype(np.float32)

def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def blur(a, s):
    n = a.shape[0]; fy = np.fft.fftfreq(n)[:, None]; fx = np.fft.rfftfreq(a.shape[1])[None]
    return np.fft.irfft2(np.fft.rfft2(a) * np.exp(-2 * (np.pi * s) ** 2 * (fx * fx + fy * fy)), a.shape).astype(np.float32)

def normal(h, strength):
    """h: 画素単位の高さ。戻り値は OpenGL 向き（上が +Y）の xy、0..1。"""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .5 * strength; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .5 * strength
    l = np.sqrt(dx * dx + dy * dy + 1); return np.stack([-dx / l * .5 + .5, dy / l * .5 + .5], -1)

def mix(a, b, t):
    t = np.asarray(t)
    if t.ndim == 2: t = t[..., None]
    return np.asarray(a) * (1 - t) + np.asarray(b) * t

def sheet(tiles, cols, rows):
    s = tiles[0].shape[0]; out = np.zeros((rows * s, cols * s, 4), np.float32); out[..., 3] = 1
    for i, t in enumerate(tiles): y, x = divmod(i, cols); out[y * s:y * s + s, x * s:x * s + s, :t.shape[2]] = t
    return out

def agree(p):
    """面の向きと頂点法線を必ず一致させる。葉（両面描画）は並びを、ほかは荒れた法線を面の法線に直す。"""
    P = np.asarray(p['pos'], np.float64).reshape(-1, 3); N = np.asarray(p['nrm'], np.float64).reshape(-1, 3); I = np.asarray(p['idx'], int).reshape(-1, 3).copy(); f = -np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); d = np.einsum('ij,ikj->ik', f, N[I]); L = np.linalg.norm(f, axis=1) + 1e-12
    if p['name'] == 'leaf': b = d.sum(1) < 0; I[b] = I[b][:, ::-1]; return dict(p, idx=I)
    keep = L > 1e-9; I, f, d, L = I[keep], f[keep], d[keep], L[keep]; bad = np.where((d.sum(1) <= 0) | (d.min(1) < -.35 * L))[0]
    if len(bad) == 0: return dict(p, idx=I)
    n = len(P); src = I[bad].ravel(); I[bad] = np.arange(n, n + 3 * len(bad)).reshape(-1, 3); q = dict(p, idx=I, pos=np.concatenate([P, P[src]]), nrm=np.concatenate([N, np.repeat(f[bad] / L[bad][:, None], 3, 0)]))
    for k, c in (('uv', 2), ('uv2', 2), ('col', 4)):
        if p.get(k) is not None: a = np.asarray(p[k], np.float64).reshape(-1, c); q[k] = np.concatenate([a, a[src]])
    return q
def write_mesh(path, parts):
    """独自形式: parts = [{name,pos,nrm,uv,uv2?,col?,idx}]。座標は Blender（z 上）。三角形は表から見て時計回り。Unity 側で y と z を入れ替え、並びはそのまま読む。"""
    path = pathlib.Path(path); path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, 'wb') as f:
        f.write(b'VMSH' + struct.pack('<i', len(parts)))
        for p in map(agree, parts):
            nm = p['name'].encode(); pos = np.asarray(p['pos'], '<f4').reshape(-1, 3); n = len(pos); idx = np.asarray(p['idx'], '<i4').ravel()
            uv2 = np.asarray(p['uv2'], '<f4').reshape(n, 2) if p.get('uv2') is not None else np.zeros((n, 2), '<f4')
            col = np.asarray(p['col'], '<f4').reshape(n, 4) if p.get('col') is not None else np.ones((n, 4), '<f4')
            f.write(struct.pack('<i', len(nm)) + nm + struct.pack('<ii', n, len(idx)))
            for a in (pos, np.asarray(p['nrm'], '<f4').reshape(n, 3), np.asarray(p['uv'], '<f4').reshape(n, 2), uv2, col): f.write(a.astype('<f4').tobytes())
            f.write(idx.tobytes())

def read_mesh(path):
    b = open(path, 'rb').read(); o = 8; out = []
    for _ in range(struct.unpack_from('<i', b, 4)[0]):
        k, = struct.unpack_from('<i', b, o); nm = b[o + 4:o + 4 + k].decode(); o += 4 + k; n, m = struct.unpack_from('<ii', b, o); o += 8; d = dict(name=nm)
        for key, c in (('pos', 3), ('nrm', 3), ('uv', 2), ('uv2', 2), ('col', 4)): d[key] = np.frombuffer(b, '<f4', n * c, o).reshape(n, c); o += n * c * 4
        d['idx'] = np.frombuffer(b, '<i4', m, o).reshape(-1, 3); o += m * 4; out.append(d)
    return out
