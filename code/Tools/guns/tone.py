"""渡された銃の画像 4 枚から、ゲーム用の色と Mask だけを作り直す。元の画像は読むだけ。
blender -b -P tone.py -- 名前 元のフォルダ 出力フォルダ
金属は 1/8 の高さの帯ごとに材質が分かれている。帯どうしの明るさの差を縮めて黒染めの鉄の反射に上げ、帯の中のむらは残す。"""
import bpy, sys, pathlib, numpy as np
name, src, out = sys.argv[sys.argv.index('--') + 1:][:3]; src, out = pathlib.Path(src), pathlib.Path(out)
# target: 鉄の反射率（リニア） / keep: 帯どうしの差を残す割合 / metal: 金属らしさ / wood: 木の (彩度, 明るさ, 色の掛け率)
# 帯の番号は下から 0〜7（Blender の画像は下の行が先）。面取りは上から3本目 = 5、真ちゅうは上から5本目 = 3
# edge: 面取りの帯の (明るさ, つやの上限) / tint: 鉄の色み / keepband: 鉄として扱わない帯（真ちゅう） / grain: 木目の濃さ / patch: 区画の (反射率, つや, 金属らしさ)
P = dict(assault_ak=dict(target=.084, keep=.42, metal=.87, wood=None, patch=dict(sight=(.020, .26, .35))),
         pistol_45=dict(target=.080, keep=.20, metal=.88, wood=(.92, 1.45, (.98, 1.02, .90)), edge=(.80, .32), tint=(.93, 1.0, 1.12), patch=dict(sight=(.020, .26, .35), pin=(.135, .50, .9), dark=(.006, .15, 0))),
         pistol=dict(target=.078, keep=.30, metal=.88, wood=None, edge=(.55, .16), tint=(.985, 1.0, 1.02), keepband=(7,), poly=(.35, .92), patch=dict(sight=(.020, .26, .35))),
         revolver=dict(target=.080, keep=.12, metal=.88, wood=(.74, .66, (.94, 1.02, .90)), edge=(.42, .12), tint=(.95, 1.0, 1.08), keepband=(3,), grain=.65, patch=dict(sight=(.020, .26, .35))))[name]
def px(n): im = bpy.data.images.load(str(src / n)); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)
lin = lambda s: np.where(s <= .04045, s / 12.92, ((s + .055) / 1.055) ** 2.4); srgb = lambda l: np.where(l <= .0031308, l * 12.92, 1.055 * np.maximum(l, 1e-6) ** (1 / 2.4) - .055)
L = np.array([.2126, .7152, .0722], np.float32); c, met, rgh = lin(px(f'{name}_BaseColor.png')[..., :3]), px(f'{name}_Metallic.png')[..., 0], px(f'{name}_Roughness.png')[..., 0]; h, w = met.shape; iron = met > .5; y = c @ L; mid = np.median(y[iron]); sm = 1 - rgh
# 大きなむら（つや用）: 粗い乱数をなめらかに広げる
def noise(n, seed):
    g = np.random.default_rng(seed).random((n + 1, n + 1)); g[-1] = g[0]; g[:, -1] = g[:, 0]; t = np.linspace(0, n, w, endpoint=False); i = t.astype(int); f = t - i; f = f * f * (3 - 2 * f); a = g[i] * (1 - f)[:, None] + g[i + 1] * f[:, None]; return a[:, i] * (1 - f) + a[:, i + 1] * f
nz = noise(24, 3) * .6 + noise(90, 4) * .4 - .5
for b in range(8):
    r = slice(b * h // 8, (b + 1) * h // 8); k = iron[r]
    if not k.any() or b in P.get('keepband', ()): continue
    m = np.median(y[r][k]); t = P['target'] * (m / mid) ** P['keep']; d = np.clip((y[r] / max(m, 1e-4)), .35, 2.6) ** .6; hue = c[r] / np.maximum(y[r], 1e-4)[..., None]; hue = 1 + (np.clip(hue, .6, 1.5) - 1) * .45
    if P.get('tint'): hue = hue * .25 + np.array(P['tint'], np.float32) * .75
    if b == 5 and P.get('edge'): t *= P['edge'][0]
    new = np.clip(t * d, .024, .4)[..., None] * hue; c[r] = np.where(k[..., None], new, c[r]); print('@@ 帯', b, 'もと %.3f → %.3f' % (m, t), 'つや %.2f' % np.median(sm[r][k]))
sm = np.where(iron, np.clip(sm * .84 + nz * .12, .30, .60), sm); met = np.where(iron, met * P['metal'], met)
if P.get('edge'): e = slice(5 * h // 8, 6 * h // 8); q = iron[e]; sm[e] = np.where(q, np.minimum(sm[e], P['edge'][1] + nz[e] * .04), sm[e])
if P.get('grain'):   # 木目の縞を弱める: まわりの明るさとの差だけを縮める
    def blur(a, r): a = np.pad(a, r, mode='edge').cumsum(0).cumsum(1); a = np.pad(a, ((1, 0), (1, 0))); k = 2 * r + 1; return (a[k:, k:] - a[:-k, k:] - a[k:, :-k] + a[:-k, :-k]) / k / k
    W0 = int(np.argmax(iron[h // 2])); m = np.dstack([blur(c[:, :W0, i].astype(np.float64), 40) for i in range(3)]); c[:, :W0] = m * np.clip(c[:, :W0] / np.maximum(m, 1e-4), .05, 4) ** P['grain']; y = c @ L
if P['wood']:
    s, v, q = P['wood']; g = y[..., None]; wd = (g + (c - g) * s) * v * np.array(q, np.float32); c = np.where(iron[..., None], c, wd)
if P.get('poly'):   # 樹脂（左の握りの面と、下から2本目の帯）: 茶色みを抜き、わずかに暖かい濃い灰色へ
    s, v = P['poly']; W0 = int(np.argmax(iron[h // 2])); pm = ~iron; pm[:, W0:] &= (np.arange(h) // (h // 8) == 1)[:, None]; g = (c @ L)[..., None]; c = np.where(pm[..., None], (g + (c - g) * s) * v, c); sm = np.where(pm, np.minimum(sm, .46), sm)
def save(a, n, pack): im = bpy.data.images.new('o', w, h, alpha=pack); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED' if pack else 'NONE'; im.pixels.foreach_set(a.astype(np.float32).ravel()); im.filepath_raw = str(out / n); im.file_format = 'PNG'; im.save()
nrm = None; pf = out / 'patch.json'
if pf.exists():
    import json
    for k, (x, y0, s) in json.load(open(pf)).items():
        g = 1 / 128; a, b = [slice(int((q - g) * w), int((q + s + g) * w)) for q in (y0, x)]; v, gl, mt = P['patch'][k]; c[a, b] = np.array(P.get('tint', (.97, 1, 1.03)), np.float32) * v * (1 + nz[a, b, None] * .25); sm[a, b] = gl + nz[a, b] * .05; met[a, b] = mt; nrm = px(f'{name}_Normal.png') if nrm is None else nrm; nrm[a, b, :3] = (.5, .5, 1); print('@@ 区画', k, x, y0)
one = np.ones_like(met); save(np.dstack([np.clip(srgb(c), 0, 1), one]), f'{name}_Albedo.png', False); save(np.dstack([met, one, met * 0, sm]), f'{name}_Mask.png', True); print('@@ 色', name)
if nrm is not None: save(np.dstack([nrm[..., :3], one]), f'{name}_Normal.png', False)
