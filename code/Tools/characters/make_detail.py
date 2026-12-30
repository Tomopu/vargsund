"""繰り返し用の細部の法線を作る（RG=毛穴と細かなしわ、BA=布の織り目）。素材画像は使わず計算だけで描く。"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from rb import *
n = 512; rng = np.random.default_rng(3); y, x = np.mgrid[0:n, 0:n] / n
def nrm(h, k): dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k; l = np.sqrt(dx * dx + dy * dy + 1); return np.clip(-dx / l * .5 + .5, 0, 1), np.clip(-dy / l * .5 + .5, 0, 1)
g = 26; P = (np.stack(np.meshgrid(np.arange(g), np.arange(g)), -1) + rng.uniform(.1, .9, (g, g, 2))) / g; pts = P.reshape(-1, 2); sz = rng.uniform(.5, 1.2, len(pts)); d1 = np.full((n, n), 9.); d2 = d1.copy(); w1 = np.ones((n, n))
for (a, b), s in zip(pts, sz):
    dx = (x - a + .5) % 1 - .5; dy = (y - b + .5) % 1 - .5; d = np.hypot(dx, dy); m = d < d1; d2 = np.where(m, d1, np.minimum(d2, d)); w1 = np.where(m, s, w1); d1 = np.where(m, d, d1)
pore = -np.exp(-(d1 / (.0085 * w1)) ** 2) * w1; fold = -np.exp(-((d2 - d1) / .006) ** 2) * .38; bump = sum(np.sin(2 * np.pi * (a * x + b * y) + c) for a, b, c in zip(rng.integers(-60, 60, 40), rng.integers(-60, 60, 40), rng.uniform(0, 6, 40))) / 40
r, gg = nrm(pore + fold + bump * .35, 3.2)
t = 40; u, v = x * t, y * t; phase = np.sin(2 * np.pi * (x * 3 + np.sin(2 * np.pi * y * 2) * .1)) * .12; tw = (np.floor(u) + np.floor(v)) % 4
warp = np.abs(np.sin(np.pi * u)); weft = np.abs(np.sin(np.pi * v)); over = np.where(tw < 2, warp * (.75 + .25 * weft) + .22, weft * (.75 + .25 * warp)); irr = np.repeat(np.repeat(rng.uniform(.8, 1.15, (t, 1)), n // t + 1, 0)[:n], n, 1); fz = rng.normal(0, .05, (n, n))
b, a = nrm(over * irr + fz + phase, 1.25)
im = bpy.data.images.new('d', n, n, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(np.dstack([r, gg, b, a]).astype(np.float32).ravel()); im.filepath_raw = f'{OUT}/Shared/Character_Detail.png'; im.file_format = 'PNG'; im.save()
