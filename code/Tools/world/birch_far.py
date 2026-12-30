"""遠い段専用の白樺の小枝の絵。画面で点になる細い先を除き、残りを少し太らせて、植物の画像の空き枠 2 つに置く。
blender -b -P birch_far.py（make_veg_atlas.py の後に 1 回。何度動かしても同じ結果）"""
import sys, pathlib; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *
def grow(seed, mask):
    """seed から mask の中をたどって届く所だけを残す（つながっていないかけらを捨てる）。"""
    r = seed & mask
    while True:
        q = r.copy(); q[1:] |= r[:-1]; q[:-1] |= r[1:]; q[:, 1:] |= q[:, :-1].copy(); q[:, :-1] |= q[:, 1:].copy(); q &= mask
        if (q == r).all(): return r
        r = q
if __name__ == '__main__':
    pa, pn = OUT / 'Textures/veg_albedo.png', OUT / 'Textures/veg_normal.png'; A, B = load(pa), load(pn); assert A.shape[0] == 4096
    for i in (0, 1):
        s = A[2048:3072, 1024 * i:1024 * (i + 1)]; a = s[..., 3]; core = blur((a > .4).astype(np.float32), 1.6) > .62; link = blur(core.astype(np.float32), 2.0) > .12
        seed = np.zeros_like(core); seed[900:1010] = True; keep = grow(seed, link) & (blur(core.astype(np.float32), 2.2) > .20); c = s[..., :3][a > .8].mean(0)
        k = keep.astype(np.float32).reshape(512, 2, 512, 2).mean((1, 3)); k[:3] = k[-3:] = 0; k[:, :3] = k[:, -3:] = 0; y, x = 3072 + 512 * i, 2560; A[y:y + 512, x:x + 512, :3] = c; A[y:y + 512, x:x + 512, 3] = k; B[y:y + 512, x:x + 512] = (.5, .5, 1, 1); print('@@ 小枝', i, '残した割合 %.2f' % (k.sum() * 4 / (a > .4).sum()))
    save_png(pa, A); save_png(pn, B)
