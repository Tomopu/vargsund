"""撮った画像に寸法と名前を入れて、見せる形にまとめる: python3 compose.py 撮影フォルダ 出力フォルダ"""
import sys, json, pathlib
from PIL import Image, ImageDraw, ImageFont
S, O = map(pathlib.Path, sys.argv[1:3]); F = lambda n, w=3: ImageFont.truetype(f'/System/Library/Fonts/ヒラギノ角ゴシック W{w}.ttc', n)
T = dict(pistol='9mm 拳銃（樹脂の枠）', pistol_45='.45 拳銃（金属の枠）', revolver='.357 回転式拳銃', smg='9mm 短機関銃', shotgun_pump='散弾銃（ポンプ式）', shotgun_double='散弾銃（水平二連）', rifle='猟銃（ボルト式）', sniper='狙撃銃（ボルト式）', assault_ak='7.62mm 突撃銃', assault_ar='5.56mm 突撃銃')
if len(sys.argv) > 3 and sys.argv[3] == 'trio':
    WW = 2400; P = []; y = 80; V = [('1', '右', 0, 1500), ('2', '左', 1516, 884), ('3', '上', 1516, 884), ('4', '斜め前', 0, 792), ('5', '斜め後ろ', 804, 792), ('6', '覗いた画', 1608, 792)]; im = Image.new('RGB', (WW, 6000), (33, 35, 38)); d = ImageDraw.Draw(im); d.text((24, 18), '作り直した 3 丁（形と材質の途中）', font=F(38, 6), fill=(236, 237, 238)); info = json.loads((S / 'info.json').read_text())
    for n in ('pistol_45', 'revolver', 'assault_ak'):
        d.text((24, y + 6), T[n], font=F(34, 6), fill=(236, 237, 238)); d.text((24 + d.textlength(T[n], font=F(34, 6)) + 30, y + 13), f"全長 {info[n]['全長']:.0f} mm　銃身 {info[n]['銃身']:.0f} mm　高さ {info[n]['高さ']:.0f} mm", font=F(26), fill=(176, 182, 188)); y += 58; I = {}
        for k, lab, x, w in V: q = Image.open(S / f'{n}_t{k}.png').convert('RGB'); I[k] = q.resize((w, round(q.height * w / q.width)), Image.LANCZOS)
        h1 = max(I['1'].height, I['2'].height + 12 + I['3'].height); pos = {'1': y, '2': y, '3': y + I['2'].height + 12, '4': y + h1 + 12, '5': y + h1 + 12, '6': y + h1 + 12}
        for k, lab, x, w in V: im.paste(I[k], (x, pos[k])); d.text((x + 16, pos[k] + 12), lab, font=F(24, 6), fill=(236, 237, 238))
        y = pos['4'] + I['4'].height + 34
    im.crop((0, 0, WW, y)).save(O / 'fix1.png'); sys.exit()
info = json.loads((S / 'info.json').read_text()); W, G = (236, 237, 238), (176, 182, 188)
im = Image.open(S / 'line.png').convert('RGB'); p = json.loads((S / 'pos.json').read_text()); k = im.width / p['W']; UP, DN = 90, 80; bg = Image.new('RGB', (im.width, im.height + UP + DN), im.getpixel((5, 5))); bg.paste(im.crop((0, im.height - 3, im.width, im.height)).resize((im.width, DN + 2)), (0, UP + im.height - 2)); bg.paste(im.crop((0, 0, im.width, 3)).resize((im.width, UP + 2)), (0, 0)); bg.paste(im, (0, UP)); im = bg; d = ImageDraw.Draw(im)
for n, (x, z, w, h) in p['pos'].items():
    cx, y = x * k, (p['top'] - z + h / 2) * k + 26 + UP; a, b = cx - w * k / 2, cx + w * k / 2; d.line((a, y, b, y), fill=G, width=2); [d.line((q, y - 9, q, y + 9), fill=G, width=2) for q in (a, b)]; d.text((cx, y + 12), T[n], font=F(30, 6), fill=W, anchor='ma'); d.text((cx, y + 50), f"全長 {info[n]['全長']:.0f} mm　銃身 {info[n]['銃身']:.0f} mm", font=F(25), fill=G, anchor='ma')
d.text((44, 34), '銃 10 丁　形の段階（同じ縮尺）', font=F(40, 6), fill=W); im.save(O / 'lineup.png')
def grid(names, keys, heads, out, cw=720):
    ch = cw * 2 // 3; L = 60; im = Image.new('RGB', (cw * len(keys), L + (ch + 6) * len(names)), (33, 35, 38)); d = ImageDraw.Draw(im); [d.text((i * cw + 20, 15), h, font=F(26, 6), fill=W) for i, h in enumerate(heads)]
    for r, n in enumerate(names):
        for c, q in enumerate(keys): im.paste(Image.open(S / f'{n}_{q}.png').convert('RGB').resize((cw, ch), Image.LANCZOS), (c * cw, L + r * (ch + 6)))
        d.text((20, L + r * (ch + 6) + ch - 44), T[n], font=F(26, 6), fill=W)
    im.save(O / out)
N = list(T); H = ['引き金と握り', '銃口と前の照準', '後ろの照準と遊底']; grid(N[:5], 'abc', H, 'parts_1.png'); grid(N[5:], 'abc', H, 'parts_2.png')
im = Image.new('RGB', (1920, 60 + 4 * 426), (33, 35, 38)); d = ImageDraw.Draw(im); d.text((20, 15), '目の位置から覗いた画（狙撃銃は 8 倍スコープを載せた状態。レンズは外している）', font=F(26, 6), fill=W)
for i, n in enumerate(N): x, y = i % 3 * 640, 60 + i // 3 * 426; im.paste(Image.open(S / f'{n}_d.png').convert('RGB').resize((636, 422), Image.LANCZOS), (x, y)); d.text((x + 16, y + 12), T[n], font=F(24, 6), fill=W)
im.paste(Image.open(S / 'sights.png').convert('RGB').resize((1226, 422), Image.LANCZOS), (694, 60 + 3 * 426)); d.text((710, 72 + 3 * 426), '照準器: 小型ドット・4 倍・8 倍', font=F(24, 6), fill=W); im.save(O / 'aim.png')
