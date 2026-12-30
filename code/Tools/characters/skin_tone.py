"""焼いた肌の色を、日なたでも平らに見えないよう仕上げる：むらを強め、しわと指の間の陰を入れる。元は Skin_Albedo_raw.png に残す。 python3 skin_tone.py フォルダー"""
import sys, shutil
from PIL import Image, ImageChops, ImageEnhance, ImageStat
d = sys.argv[1].rstrip('/') + '/'; shutil.copy(d + 'Skin_Albedo.png', d + 'Skin_Albedo_raw.png'); a = Image.open(d + 'Skin_Albedo_raw.png').convert('RGB'); ao = Image.open(d + 'Skin_Mask.png').split()[1]; med = ImageStat.Stat(a, a.convert('L').point(lambda v: 255 if v > 14 else 0)).median
v = Image.merge('RGB', [c.point([min(255, int(m * min(3, max(.05, v / m)) ** 1.45 * .86)) for v in range(256)]) for c, m in zip(a.split(), med)]); v = ImageEnhance.Color(v).enhance(1.08); k = ao.point(lambda q: int(255 * (.42 + .58 * (q / 255) ** .9))); ImageChops.multiply(v, Image.merge('RGB', (k, k, k))).save(d + 'Skin_Albedo.png'); print('@@ 肌の仕上げ', med)
