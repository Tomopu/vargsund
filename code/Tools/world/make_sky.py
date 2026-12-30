"""空の雲の画像 clouds.png（512、つなぎ目なし）。R = もこもこした塊の厚み、G = 縁を削る細かい泡、B = 薄い筋雲。"""
import sys, pathlib; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *
N = 512; Y, X = np.mgrid[0:N, 0:N].astype(np.float32) / N
def cell(c, seed):   # 点までの近さ。1 = 点の真上
    r = np.random.default_rng(seed); P = r.uniform(.1, .9, (c, c, 2)); gx, gy = np.floor(X * c).astype(int), np.floor(Y * c).astype(int); d = np.full((N, N), 9., np.float32)
    for j in (-1, 0, 1):
        for i in (-1, 0, 1):
            q = P[(gy + j) % c, (gx + i) % c]; d = np.minimum(d, np.hypot(gx + i + q[..., 0] - X * c, gy + j + q[..., 1] - Y * c))
    return np.clip(1 - d, 0, 1)
u = lambda a: (a - a.min()) / (a.max() - a.min())
bill = cell(5, 1) * .50 + cell(10, 2) * .28 + cell(21, 3) * .15 + cell(42, 4) * .07; big = noise(N, 3.0, 11, lo=1)
r = u(u(bill) * .62 + u(blur(big, 3)) * .50 + noise(N, 2.2, 12, lo=4) * .012)
o = np.argsort(np.argsort(r.ravel())).reshape(N, N) / (N * N - 1.); r = .35 * r + .65 * o    # 値の偏りをならし、雲の量を 0〜1 で指定しやすくする
g = u(cell(16, 5) * .5 + cell(32, 6) * .3 + cell(64, 7) * .2); b = np.clip(.5 + noise(N, 2.4, 13, ax=1.0, ay=3.2, lo=2) * .2, 0, 1)
save_png(OUT / 'Textures/clouds.png', np.dstack([r, g, b])); print('sky ok')
