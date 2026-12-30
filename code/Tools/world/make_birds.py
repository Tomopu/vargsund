"""カモメとカラス。骨は無し。1つの形に「飛ぶ姿」と「とまる姿」を持たせ、VBird.shader が行き来させる。
pos = 飛ぶ姿、uv = とまる姿の (横, 高さ)、uv2 = (とまる姿の前後, 翼の位置: 左は負・体は 0)、col = 色 + 首の重み。前は +y。"""
import sys, pathlib, math; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *

BLACK, SMOKE = (.017, .018, .023), (.105, .102, .098)
B = {
 'crow': dict(hb=.150, pitch=33, lift=(-.006, .010), body=[  # y, 高さのずれ, 横, 縦
        (.226, -.012, .002, .003, BLACK), (.206, -.004, .008, .012, BLACK), (.182, .000, .013, .017, BLACK), (.174, .003, .023, .025, BLACK), (.148, .010, .033, .035, BLACK), (.112, .007, .034, .036, BLACK), (.076, .002, .040, .042, SMOKE), (.028, 0, .054, .054, SMOKE), (-.034, -.002, .056, .058, SMOKE), (-.092, .002, .038, .040, SMOKE), (-.134, .006, .020, .016, BLACK)],
     tail=(-.125, -.265, .024, .062, BLACK), root=.030, L=.44, lead=[(0, .055), (.35, .088), (.70, .055), (1, .000)], trail=[(0, -.105), (.35, -.110), (.70, -.105), (1, -.080)], cut=.66, fingers=5, top=lambda s, c: BLACK, under=lambda s, c: (.030, .031, .036), fold=.285, leg=BLACK, foot=.034),
 'gull': dict(hb=.185, pitch=17, lift=(-.020, .046), body=[
        (.290, -.014, .002, .004, (.50, .20, .03)), (.274, -.008, .008, .012, (.58, .32, .04)), (.244, .000, .012, .016, (.60, .36, .05)), (.236, .003, .025, .027, (.45, .45, .44)), (.212, .010, .037, .038, (.46, .46, .45)), (.165, .008, .038, .040, (.46, .46, .45)), (.115, .002, .050, .052, (.46, .46, .45)), (.040, -.002, .070, .068, (.46, .46, .45)), (-.050, -.004, .070, .068, (.46, .46, .45)), (-.130, .002, .044, .044, (.46, .46, .45)), (-.185, .008, .022, .016, (.47, .47, .46))],
     tail=(-.175, -.300, .028, .070, (.48, .48, .47)), root=.042, L=.66, lead=[(0, .070), (.36, .130), (.70, .060), (1, -.095)], trail=[(0, -.100), (.36, -.055), (.70, -.060), (1, -.115)], cut=1, fingers=0, top=lambda s, c: (.026, .027, .030) if s > .80 else (.45, .46, .45) if c > .9 else (.070, .080, .092), under=lambda s, c: (.05, .05, .055) if s > .84 else (.54, .55, .54), fold=.40, leg=(.44, .25, .20), foot=.044)}

def lerp(t, x): return float(np.interp(x, [a for a, _ in t], [b for _, b in t]))
def make(name):
    q = B[name]; hb = q['hb']; a = math.radians(q['pitch']); P, N, U, U2, C, I = [], [], [], [], [], []
    ys = [b[0] for b in q['body']][::-1]; prof = lambda y, k: float(np.interp(y, ys, [b[k] for b in q['body']][::-1]))
    neck = q['body'][5][0] - .02
    def rot(y, z, a, py, pz): y -= py; z -= pz; return py + y * math.cos(a) - z * math.sin(a), pz + y * math.sin(a) + z * math.cos(a)
    def perch(p):   # 体を起こし、首から先は水平に戻して少し持ち上げる
        x, y, z = p; w = float(smooth(neck - .035, neck + .035, y)); y1, z1 = rot(y, z, a, -.01, hb); ny, nz = rot(neck, hb, a, -.01, hb); y2, z2 = rot(y1, z1, -a * .9 * w, ny, nz); return x, y2 + q['lift'][0] * w, z2 + q['lift'][1] * w
    def add(p, n, c, fold=None, s=0., head=None):
        f = perch(p) if fold is None else fold; P.append(p); N.append(n); U.append((f[0], f[2])); U2.append((f[1], s)); C.append((*c, float(smooth(neck - .02, neck + .035, p[1])) if head is None else head)); return len(P) - 1
    def tri(i, j, k):   # 法線に合う並びに揃える（表から見て時計回り）
        n = np.cross(np.subtract(P[j], P[i]), np.subtract(P[k], P[i])); m = np.add(np.add(N[i], N[j]), N[k])
        if np.linalg.norm(n) < 1e-12: return
        I.append((i, k, j) if np.dot(n, m) > 0 else (i, j, k))
    # 体
    K = 8; rows = []
    for m, (y, dz, rx, rz, c) in enumerate(q['body']):
        r = []
        for k in range(K):
            t = 2 * math.pi * (k + .5) / K; nx, nz = math.cos(t), math.sin(t); b0, b1 = q['body'][max(0, m - 1)], q['body'][min(len(q['body']) - 1, m + 1)]; ny = -(b0[2] - b1[2]) / max(1e-4, b0[0] - b1[0]); ln = math.sqrt(1 + ny * ny); cc = tuple(np.multiply(c, .82 + .18 * nz))
            r.append(add((nx * rx, y, hb + dz + nz * rz), (nx / ln, ny / ln if m else .9, nz / ln), cc))
        rows.append(r)
    for r0, r1 in zip(rows, rows[1:]):
        for k in range(K): a0, a1, b0, b1 = r0[k], r0[(k + 1) % K], r1[k], r1[(k + 1) % K]; tri(a0, a1, b1); tri(a0, b1, b0)
    # 尾: 薄い扇。上と下の面
    y0, y1, w0, w1, c = q['tail']; tz = hb + .006
    for sg in (1, -1):
        g = [[add((x * w, y, tz + sg * .004 + (1 - abs(x)) * .006), (x * .2, 0, sg), c) for x in (-1, -.5, 0, .5, 1)] for y, w in ((y0, w0), (y1 + .012, w1 * .8), )]; g.append([add((x * w1, y1 + abs(x) * .022, tz + (1 - abs(x)) * .006), (x * .2, 0, sg), c) for x in (-1, -.5, 0, .5, 1)])
        for r0, r1 in zip(g, g[1:]):
            for k in range(4): tri(r0[k], r0[k + 1], r1[k + 1]); tri(r0[k], r1[k + 1], r1[k])
    # 翼
    def wing(side, s, c, sg, y=None, x=None):
        le, tr = lerp(q['lead'], s), lerp(q['trail'], s); yy = le + (tr - le) * c if y is None else y; xx = q['root'] + s * q['L'] if x is None else x; edge = c in (0, 1) or s >= .999; th = 0 if edge else .006 * (1 - s * .7); z = hb + .022 + .016 * (1 - (2 * c - 1) ** 2) * (1 - s * .6) + sg * th
        fy = .056 + .026 * (1 - (2 * c - 1) ** 2) * (1 - s) - s * q['fold'] - (1 - c) * .012; fr = float(smooth(1.05, .45, s)); t = math.radians(-24 + (c * 88) * (.35 + .65 * fr) + (1 - fr) * 34); gap = .011 if name == 'crow' else .013; rx, rz = prof(fy, 2) + gap, prof(fy, 3) + gap; rx = max(rx, .016); rz = max(rz, .012); d = (sg - 1) * .0025 if not edge else 0
        fp = perch((side * (rx + d) * math.cos(t), min(fy, neck - .04), hb + prof(fy, 1) + (rz + d) * math.sin(t)))
        nn = np.array([side * .10 * s, (.5 - c) * .35, sg]); nn /= np.linalg.norm(nn); return add((side * xx, yy, z), tuple(nn), (q['top'] if sg > 0 else q['under'])(s, c), fp, side * (.02 + s), 0)
    S = [0, .16, .34, .50, .66, .82, .93, 1] if q['cut'] == 1 else [0, .16, .34, .50, q['cut']]; CH = (0, .45, 1)
    for side in (1, -1):
        for sg in (1, -1):
            g = [[wing(side, s, c, sg) for c in CH] for s in S]
            for r0, r1 in zip(g, g[1:]):
                for k in range(2): tri(r0[k], r0[k + 1], r1[k + 1]); tri(r0[k], r1[k + 1], r1[k])
            for f in range(q['fingers']):   # 風切羽の指。先ほど前へ開く
                n = q['fingers']; cm = (f + .5) / n; ang = math.radians(8 - 62 * cm); ln = q['L'] * (.40 - .16 * abs(cm - .30)); bx = q['root'] + q['cut'] * q['L']; le, tr = lerp(q['lead'], q['cut']), lerp(q['trail'], q['cut']); ym = le + (tr - le) * cm; w = abs(tr - le) / n * .46; pts = []
                for e, ww in ((-.02, 1.05), (.55, .92), (1, .30)):
                    for h in (1, -1): s = min(1, q['cut'] + (1 - q['cut']) * e * (1 - .35 * abs(cm - .3))); pts.append(wing(side, max(s, .5), cm - h * .07, sg, y=ym + math.sin(ang) * ln * e + math.cos(ang) * w * ww * h, x=bx + math.cos(ang) * ln * e - math.sin(ang) * w * ww * h))
                tri(pts[0], pts[1], pts[3]); tri(pts[0], pts[3], pts[2]); tri(pts[2], pts[3], pts[5]); tri(pts[2], pts[5], pts[4])
    # 脚: 飛ぶ時は腹の下で後ろへたたむ
    for side in (1, -1):
        lx = side * .024 * (hb / .15); top = perch((lx, -.03, hb - .035)); c = q['leg']; f = q['foot']; ring = []
        for p, w, e in ((top, .0075, 0), ((lx, -.012, .008), .0042, 1)):
            for k in range(3): t = 2 * math.pi * k / 3 + .5; ox, oy = math.cos(t) * w, math.sin(t) * w; ring.append(add((lx * .6 + ox * .5, -.05 - e * .085, hb - .030 + oy * .5 + e * .012), (math.cos(t), 0, math.sin(t)), c, (p[0] + ox, p[1] + oy, p[2]), 0, 0))
        for k in range(3): m = (k + 1) % 3; tri(ring[k], ring[m], ring[3 + m]); tri(ring[k], ring[3 + m], ring[3 + k])
        for t, l in ((-32, 1), (0, 1.1), (32, 1), (180, .7)):
            r = math.radians(t); dx, dy = math.sin(r), math.cos(r); w = .0065 if name == 'crow' else .012; o = (lx, -.012); fl = (lx * .6, -.135, hb - .020)
            tr = [add((fl[0] + u * .3, fl[1] - v * .3, fl[2]), (0, 0, 1), c, (o[0] + dx * v + dy * u, o[1] + dy * v - dx * u, .006 if v < .01 else .003), 0, 0) for u, v in ((-w * .5, 0), (w * .5, 0), (w * .5, f * l), (-w * .5, f * l))]; I.extend([(tr[0], tr[2], tr[1]), (tr[0], tr[3], tr[2]), (tr[0], tr[1], tr[2]), (tr[0], tr[2], tr[3])])
    # 目
    ey = q['body'][4][0] + .006; ez = hb + q['body'][4][1] + .007; er = .0062 if name == 'crow' else .0068
    for side in (1, -1):
        for rr, off, c in ((er, .0012, (.10, .085, .07) if name == 'crow' else (.62, .50, .16)), (er * .62, .0022, (.004, .004, .005))):
            x = side * (prof(ey, 2) * math.sqrt(max(0, 1 - ((ez - hb - prof(ey, 1)) / prof(ey, 3)) ** 2)) + off); o = add((x + side * .0012, ey, ez), (side, 0, .1), c); ri = [add((x - side * .0006, ey + math.cos(t) * rr, ez + math.sin(t) * rr), (side, 0, .1), c) for t in [k * math.pi / 3 for k in range(6)]]
            for k in range(6): tri(o, ri[k], ri[(k + 1) % 6])
    write_mesh(OUT / f'Meshes/bird_{name}.bytes', [dict(name='leaf', pos=P, nrm=N, uv=U, uv2=U2, col=C, idx=I)]); print('arch ok', name, len(P), '頂点', len(I), '三角形')
for n in B: make(n)
