"""光線が届かなかった隠れた面の法線を、平らな値で埋める: python3 fixn.py 法線の画像..."""
import sys; from PIL import Image
for p in sys.argv[1:]:
    a = Image.open(p).convert('RGB'); m = a.getchannel('B').point(lambda v: 255 if v < 90 else 0); a.paste((128, 128, 255), mask=m); a.save(p); print(p.split('/')[-1], '埋めた %.1f%%' % (m.histogram()[255] / (a.width * a.height) * 100))
