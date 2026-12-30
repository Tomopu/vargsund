"""VARGSUND の建物一式。間取りも外形もこの作品のために決めたもの。引数に名前を渡すとその棟だけ作る。"""
import sys, pathlib; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from arch import *
F = .35; H = 2.45; TH = .18
def shell(b, x0, x1, y0, y1, ops, mo, mi, h=H, trim=WHITE, floor=FLOOR, ceil=True, f=F, th=TH, zt=None):
    """外周の壁。ops = {'S','N','W','E'}: 左下（外から見た右）からの距離ではなく、各辺の座標値で指定。"""
    b.slab(x0, x1, y0, y1, f, floor); t = th / 2; z1 = f + h
    def cv(o, k): return (k(o[0]), *o[1:])
    b.wall((x1, y0), (x0, y0), f, z1, th, mo, mi, [cv(o, lambda v: x1 - v) for o in ops.get('S', ())], True, trim)
    b.wall((x0, y1), (x1, y1), f, z1, th, mo, mi, [cv(o, lambda v: v - x0) for o in ops.get('N', ())], True, trim)
    b.wall((x0, y0), (x0, y1), f, z1, th, mo, mi, [cv(o, lambda v: v - y0) for o in ops.get('W', ())], True, trim)
    b.wall((x1, y1), (x1, y0), f, z1, th, mo, mi, [cv(o, lambda v: y1 - v) for o in ops.get('E', ())], True, trim)
    if trim is not None: b.corners(x0, x1, y0, y1, f - .06, z1, t, trim)
    if ceil: b.ceil(x0, x1, y0, y1, z1)
def inner(b, a, c, ops, m1, m2, h=H, f=F, trim=CREAM): b.wall(a, c, f, f + h, .11, m1, m2, ops, False, trim)
W = lambda p, w=1.0, z=.85, h=1.15, **k: (p, w, z, h, 'win', k)
D = lambda p, w=1.06, **k: (p, w, 0, 2.1, 'door', k)
G = lambda p, w=1.1, h=2.15: (p, w, 0, h, 'gap')

def R(x0, x1, y0, y1, up, low=None, trim=CREAM, h=.95, **k): return dict(box=(x0, x1, y0, y1), up=up, low=low, trim=trim, h=h, **k)   # 部屋ごとの壁の決まり
def cottage_a(b, v=0):   # 台所兼居間 + 寝室 7.4 x 6.0。v で壁の色・家具・暮らしの跡が変わる
    mo, mi, m2 = (BATTEN, RED), ((PANEL, CREAM), (PANEL, (.50, .60, .55)), (PANEL, (.66, .58, .42)))[v], ((PANEL, DUSK), (PANEL, (.70, .62, .48)), (PANEL, (.55, .50, .58)))[v]; S = 100 * v
    b.rooms = [[R(-3.8, 1.0, -3.1, 3.1, (SPRIG, (.74, .68, .50)), (PANEL, (.46, .54, .46)), (.62, .62, .52)), R(1.0, 3.8, -3.1, 3.1, (PANEL, DUSK), None, (.66, .66, .60))],
               [R(-3.8, 1.0, -3.1, 3.1, (PLASTER, (.66, .72, .64)), (PANEL, (.66, .64, .56)), (.70, .68, .60), 1.05), R(1.0, 3.8, -3.1, 3.1, (DIAMOND, (.76, .62, .40)), None, (.58, .50, .38), base=.14)],
               [R(-3.8, 1.0, -3.1, 3.1, (PANEL, (.66, .58, .42)), None, (.40, .28, .18), base=.14), R(1.0, 3.8, -3.1, 3.1, (SPRIG, (.62, .60, .70)), (PANEL, (.62, .60, .56)), (.66, .64, .58), .85)]][v]
    shell(b, -3.7, 3.7, -3, 3, {'S': [D(-.6, col=(GREEN, BLUE, (.34, .10, .07))[v], glass=v != 2), W(-2.5, 1.1, curtain=(WARM, (.50, .20, .14), (.36, .42, .34))[v]), W(2.3, 1.1, broken=((0, 1),) if v == 0 else (), curtain=((.35, .40, .45), (.62, .58, .46), (.30, .22, .28))[v])], 'N': [W(-1.6, 1.3), W(2.4, .9)], 'W': [W(.4, 1.0, broken=((1, 0),) if v == 1 else ())], 'E': [W(0, 1.0, boards=v != 1)]}, mo, mi)
    inner(b, (1.0, -3), (1.0, 3), [D(2.0, col=CREAM, open=True)], mi, m2); b.gable(-3.7, 3.7, -3, 3, F + H, 38, SLATE, wall=mo); b.steps(-.6, -3.09, 180, F, 1.6); b.stove(.45, 2.35, 0, F, F + H); b.chimney(.45, 1.5, F + H + 1.0, 6.05); b.lamp(.15, -3.09, F + 2.15, 180); b.inlet(-3.79, -1.2, 3.0, 90); b.beams((-2.9, -1.5, -.1), -2.91, 2.91, F + H); b.beams((2.3,), -2.91, 2.91, F + H, .10, .11); b.pendant(((-2.3, .1), (-2.75, -.2), (-1.9, .35))[v][0], ((-2.3, .1), (-2.75, -.2), (-1.9, .35))[v][1], F + H, .66, ((.12, .20, .17), (.40, .12, .08), (.16, .24, .32))[v]); b.pendant(2.75, .1, F + H, .42, (.62, .58, .46), .14)
    b.box((-3.60, 2.895, F + .91), (-2.30, 2.91, F + 1.40), TILES, ((1, 1, .96), (.78, .92, .90), (.96, .90, .78))[v], sub=2)
    b.box((-1.25, -2.75, F), (.05, -2.05, F + .018), RAW, (.55, .50, .42)) if v == 1 else b.rug(-.6, -2.35, F, 1.0, .62, ((.24, .22, .17), 0, (.30, .15, .10))[v])
    b.counter(-2.2, 2.55, 0, F, 2.4, (SAGE, (.62, .60, .50), (.24, .32, .38))[v], upper=False); zc = F + .9   # 台所
    for zz in (1.45, 1.80): b.box((-3.4, 2.66, F + zz), (-2.32, 2.91, F + zz + .025), RAW); [b.box((x - .012, 2.72, F + zz - .10), (x + .012, 2.91, F + zz), PLATE, BLACK) for x in (-3.25, -2.45)]
    g = np.random.default_rng(300 + v)
    for zz, items in ((1.475, 'mmtjj' if v != 1 else 'jjmtm'), (1.825, 'jbjjt' if v != 2 else 'ttbjj')):
        for k, it in enumerate(items):
            x = -3.3 + k * .20 + g.uniform(-.03, .03); y = 2.79 + g.uniform(-.03, .03); z = F + zz
            if it == 'm': b.mug(x, y, z, g.uniform(0, 360), [(.62, .60, .52), (.24, .32, .38), (.48, .16, .10)][int(g.integers(3))])
            elif it == 't': b.cyl((x, y, z), .045, .045, g.uniform(.10, .17), PLATE, [(.44, .30, .12), (.20, .30, .26), (.46, .12, .08)][int(g.integers(3))], 12); b.cyl((x, y, z + .001), .046, .046, .09, PLASTER, (.60, .54, .40), 12, cap=False)
            elif it == 'j': h = g.uniform(.10, .16); b.cyl((x, y, z), .042, .042, h, PLAIN, [(.30, .20, .08), (.42, .40, .32), (.26, .10, .07), (.24, .28, .14)][int(g.integers(4))], 12, cap=False); b.cyl((x, y, z + h), .044, .044, .018, PLATE, (.50, .46, .36), 12)
            else: b.cyl((x, y, z), .075, .10, .06, PLAIN, (.58, .57, .50), 16, cap=False); b.cyl((x, y, z + .02), .08, .08, .001, PLAIN, (.45, .44, .38), 16)
    if v == 0: b.kettle(-1.35, 2.6, zc, 30); b.pan(-3.05, 2.5, zc, 200); [b.cyl((-1.75, 2.62, zc + k * .012), .10, .115, .012, PLAIN, (.70, .69, .62), 16) for k in range(6)]; b.box((-2.75, 2.35, zc), (-2.45, 2.62, zc + .018), FLOOR); b.box((-2.70, 2.47, zc + .018), (-2.5, 2.49, zc + .022), PLATE, (.5, .5, .48))
    if v == 1: b.pan(-1.45, 2.6, zc, 0, .14, True); b.pan(-3.05, 2.55, zc, 120, .11); b.mug(-1.85, 2.42, zc, 10); b.mug(-1.75, 2.56, zc, 100, (.24, .32, .38)); b.lantern(-3.25, 2.75, zc)
    if v == 2: b.kettle(-3.1, 2.55, zc, 140, (.24, .32, .34)); b.pan(-1.5, 2.55, zc, 250, .12); [b.pan(-2.95 + k * .30, 2.84, F + 1.12, 90, .09 + k * .012) for k in (0,)]; [b.cyl((-1.9 + k * .05, 2.66 - k * .02, zc + k * .012), .10, .115, .012, PLAIN, (.46, .52, .54), 16) for k in range(4)]
    b.throw(-2.55, 2.27, F + .84, 0, .30, .03, .34, ((.62, .58, .48), (.40, .14, .10), (.32, .38, .44))[v], v); b.loot('kitchen', -2.5, 2.5, zc); b.loot('kitchen', -1.6, 2.4, zc); b.loot('food', -2.6, 2.79, F + 1.475)
    zt = F + .767   # 食卓
    if v == 0:
        b.prop('table', -2.3, .1, 88, F); b.prop('chair', -1.55, .3, -80, F, False); b.prop('chair', -3.05, -.3, 95, F, False)
        with b.at(-1.35, -1.35, F + .22, 40, 88): b.prop('chair', 0, 0, 0, -.2, False)
        T0 = (-2.3, .1)
    elif v == 1: b.prop('table', -2.75, -.2, 0, F, scale=.86); zt = F + .66; b.prop('chair', -2.4, .62, 175, F, False); b.prop('chair', -2.95, -1.02, 8, F, False); T0 = (-2.75, -.2)
    else: b.prop('table', -1.9, .35, 24, F, scale=.92); zt = F + .706; b.prop('chair', -1.35, 1.0, 150, F, False); b.prop('chair', -2.3, -.42, 12, F, False); b.prop('chair', -3.25, 1.6, 100, F, False); T0 = (-1.9, .35)
    for k, (dx, dy) in enumerate(((-.22, .33), (.20, -.30))): b.cyl((T0[0] + dx, T0[1] + dy, zt), .075, .118, .018, PLAIN, ((.70, .69, .62), (.46, .52, .54))[(k + v) % 2], 18, cap=False); b.cyl((T0[0] + dx, T0[1] + dy, zt + .003), .10, .10, .002, PLAIN, (.42, .36, .26), 18); b.box((T0[0] + dx + .15, T0[1] + dy - .09, zt), (T0[0] + dx + .165, T0[1] + dy + .09, zt + .004), PLATE, (.50, .49, .46)); b.mug(T0[0] + dx * .2 + .02 * k, T0[1] + dy * 1.25, zt, 60 * k, ((.62, .60, .52), (.48, .16, .10))[k])
    b.lantern(T0[0], T0[1] + .02, zt) if v != 1 else b.photo(T0[0] + .1, T0[1] + .05, zt, 20, 5); b.litter(T0[0] - .2, T0[0] + .2, T0[1] - .1, T0[1] + .15, zt, 2, 8 + S, 'op'); b.loot('food', T0[0], T0[1] + .12, zt)
    if v != 2: b.prop('sofa', -2.6, -2.45, 180, F); b.throw(-2.95, -2.62, F + .50, 180, .62, .36, .22, ((.22, .28, .20), (.44, .30, .12))[v], 4 + v); b.loot('clothing', -2.4, -2.4, F + .45)
    else: b.bed(-3.15, -1.9, 180, F, (.36, .28, .14)); b.loot('clothing', -2.86, -1.9, F + .55); b.prop('crate', -2.2, -2.62, 90, F, scale=.8); b.photo(-2.2, -2.62, F + .375, 200, 7); b.mug(-2.05, -2.55, F + .375, 40)
    b.bed(2.9, 1.7, 0, F, ((.30, .12, .11), (.16, .24, .32), (.30, .30, .18))[v], v == 2); b.loot('clothing', 2.62, 1.2, F + .55); b.throw(2.9, -.05 + .92, F + .53, 0, .86, .05, .20, ((.52, .46, .34), (.42, .16, .12), (.20, .28, .30))[v], 9 + v)   # 寝室
    cx = 1.75; b.prop('cabinet', cx, -2.6, 180, F); zb = F + 1.182; b.books(cx - .22, -2.68, zb, 180, .52, 20 + S); b.photo(cx + .30, -2.55, zb, 196, 1 + v); b.lantern(cx + .47, -2.68, zb) if v == 2 else b.mug(cx + .47, -2.6, zb, 80, (.24, .32, .38)); b.loot('bedroom', cx + .1, -2.5, zb)
    b.box((2.05, 2.30, F), (2.40, 2.72, F + .52), RAW, col=True); b.box((2.02, 2.27, F + .52), (2.43, 2.75, F + .545), FLOOR); b.photo(2.16, 2.62, F + .545, 12, 3 + v); b.mug(2.33, 2.40, F + .545, 200); b.litter(2.12, 2.28, 2.36, 2.46, F + .545, 1, 60 + S, 'o'); [b.tube([(q, y, F + .05), (q, y - .24, F + .05)], .045, ((.09, .07, .05), (.16, .10, .06), (.06, .07, .08))[v], CANVAS, 8) for q, y in ((2.30, .55), (2.18, .50))]
    b.rug((2.0, 2.2, 1.9)[v], .4, F, 1.3, 1.9, ((.33, .13, .10), (.18, .24, .28), (.30, .27, .16))[v]); b.prop('carton', 3.3, -.6, 20 + 40 * v, F); b.loot('bedroom', 3.3, -.6, F + .35)
    b.box((2.55, -2.93, F + 1.55), (3.55, -2.72, F + 1.575), RAW) if 0 else None; b.box((3.40, -2.4, F + 1.45), (3.61, -1.3, F + 1.475), RAW); b.books(3.60, -1.62, F + 1.475, -90, .5, 40 + S); b.photo(3.52, -2.15, F + 1.475, -70, 11 + v); [b.box((3.45, y - .012, F + 1.35), (3.61, y + .012, F + 1.45), PLATE, BLACK) for y in (-2.25, -1.45)]
    b.frame(-3.61, -1.5, F + 1.55, -90, .42, .32, ((.20, .27, .30), (.40, .34, .22), (.18, .22, .16))[v], 0 if v else 4); b.frame(-3.61, 1.55, F + 1.6, -90, .28, .36, (.33, .28, .20), 5); b.frame(3.61, 1.75, F + 1.7, 90, .30, .38, (.28, .16, .13)); b.coat(.94, (-2.35, -1.9, -2.5)[v], F + 1.72, 90, ((.13, .17, .20), (.30, .24, .12), (.22, .10, .08))[v]); b.tools(.94, 1.0, F + 1.5, 90, .9, v) if v == 1 else None
    b.litter(-1.4, .5, -1.9, 1.6, F, 8, 3 + S, 'pbgtc'); b.litter(1.3, 2.4, -1.8, 2.2, F, 5, 5 + S, 'pto'); b.litter(.1, .7, 1.6, 1.9, F, 4, 70 + S, 'w'); (b.litter(2.0, 2.9, -.6, .4, F, 2, 11, 'g') if v == 0 else None)
    b.infected('resident', -.9, .9, F); b.infected('resident', 2.0, 0, F); b.mark('shelter', 'home', -1, 0, F)
def cottage_a2(b): cottage_a(b, 1)
def cottage_a3(b): cottage_a(b, 2)
def cottage_b(b, v=0):   # 廊下と3部屋 9.6 x 6.8、下見板
    mo, mi, m2 = (CLAP, OCHRE), ((PLASTER, (.62, .66, .58)), (PLASTER, (.70, .63, .50)))[v], ((PLASTER, (.68, .60, .50)), (PLASTER, (.52, .58, .62)))[v]
    b.rooms = [R(-4.9, -.8, -3.5, .6, (DIAMOND, ((.58, .66, .54), (.74, .60, .44))[v]), (PANEL, ((.60, .60, .52), (.42, .34, .26))[v]), ((.66, .66, .58), (.42, .34, .26))[v], .90), R(-4.9, -.8, .6, 3.5, (PLASTER, ((.72, .70, .58), (.60, .68, .70))[v]), (PANEL, ((.42, .52, .46), (.68, .66, .58))[v]), (.66, .64, .56), 1.10),
               R(-.8, .8, -3.5, 3.5, (PANEL, ((.66, .62, .50), (.48, .56, .54))[v]), None, (.36, .26, .18), base=.14), R(.8, 4.9, 0, 3.5, (SPRIG, ((.68, .56, .50), (.60, .68, .64))[v]), None, (.68, .66, .60), base=.14), R(.8, 4.9, -3.5, 0, (PLASTER, ((.52, .60, .66), (.72, .62, .46))[v]), None, (.62, .60, .54))]
    shell(b, -4.8, 4.8, -3.4, 3.4, {'S': [D(0, col=(.20, .10, .07), glass=True), W(-3, 1.3, curtain=(.62, .60, .52)), W(3, 1.3, curtain=(.45, .20, .15))], 'N': [W(-3.2, 1.0), D(-1.2, col=GREY), W(2.6, 1.3, broken=((1, 0), (1, 1)))], 'W': [W(-1.6, 1.0), W(1.8, 1.0)], 'E': [W(1.6, 1.0), W(-1.6, 1.0, boards=True)]}, mo, mi)
    inner(b, (-.8, -3.4), (-.8, 3.4), [G(1.4), D(5.4, col=CREAM, open=True)], mi, mi); inner(b, (.8, 3.4), (.8, -3.4), [D(1.5, col=CREAM), D(5.2, col=CREAM, open=True)], mi, m2); inner(b, (4.8, 0), (.8, 0), [], m2, m2); inner(b, (-.8, .6), (-4.8, .6), [G(2.4)], mi, mi); inner(b, (-.8, 1.0), (.8, 1.0), [D(.8, col=CREAM, open=True)], mi, mi)
    b.gable(-4.8, 4.8, -3.4, 3.4, F + H, 36, SLATE, wall=mo); b.steps(0, -3.49, 180, F, 1.7); b.steps(-1.2, 3.49, 0, F, 1.4)
    b.beams((-3.8, -2.8, -1.8), -3.31, .54, F + H); b.beams((1.9, 3.0, 4.1), .06, 3.31, F + H, .10, .11); b.beams((1.9, 3.0, 4.1), -3.31, -.06, F + H, .10, .11); b.pendant(-3.0, -1.5, F + H, .62, ((.12, .20, .17), (.44, .30, .12))[v]); b.pendant(-3.1, 1.6, F + H, .62, (.62, .60, .54)); b.pendant(0, -1.6, F + H, .36, (.16, .22, .26), .13); b.pendant(2.9, 1.5, F + H, .40, (.60, .54, .42), .14); b.pendant(2.9, -1.7, F + H, .40, (.42, .16, .12), .14)
    b.box((-4.60, 3.295, F + .91), (-3.72, 3.31, F + 1.40), TILES, ((1, 1, .96), (.80, .92, .94))[v], sub=2); b.box((-2.68, 3.295, F + .91), (-2.48, 3.31, F + 1.40), TILES, ((1, 1, .96), (.80, .92, .94))[v], sub=2)
    b.counter(-3.55, 2.95, 0, F, 2.1); b.loot('kitchen', -3.9, 2.9, F + .9); b.loot('food', -3.1, 3.05, F + 1.48); b.prop('table', -4.36, 1.45, 90, F, scale=.75); b.loot('kitchen', -4.36, 1.45, F + .58)   # 台所と居間の間の通り口をふさがない
    b.prop('sofa', -1.80, -.05, 0, F); b.stove(-1.25, -2.9, -90, F, F + H); b.chimney(-1.25, -1.6, F + H + 1.0, 6.2); b.prop('cabinet', -4.45, -2.3, 90, F); b.loot('home', -4.45, -2.3, F + 1.19); b.rug(-3, -1.5, F, 2.2, 1.5, (.18, .24, .28)); b.loot('clothing', -1.80, -.05, F + .45)
    b.bed(4.2, 2.3, 0, F, (.22, .30, .24)); b.loot('clothing', 4.2, 1.8, F + .55); b.prop('chair', 1.4, 3.0, 160, F, False); b.prop('shelf', 1.15, .35, 0, F, scale=.9) if 0 else None; b.bed(4.2, -1.15, 0, F, (.40, .33, .20)); b.prop('cabinet', 2.4, -3.0, 180, F); b.loot('bedroom', 2.4, -3.0, F + 1.19); b.rug(2.7, -1.5, F, 1.3, 1.8, (.30, .24, .14))
    b.lamp(.8, -3.49, F + 2.15, 180); b.inlet(4.89, .3, 3.0, -90); b.frame(-4.71, -.6, F + 1.6, -90, .5, .38, (.16, .22, .25)); b.frame(-2.0, .545, F + 1.6, 180, .3, .4, (.36, .30, .20)); b.frame(-4.2, .545, F + 1.65, 180, .3, .4, (.30, .18, .14), -6); b.coat(-.74, -2.6, F + 1.7, -90, (.20, .19, .14))
    b.litter(-4.3, -1.4, -2.4, -.7, F, 9, 21, 'obpd'); b.litter(-4.56, -4.16, 1.15, 1.75, F + .578, 5, 22, 'dbc'); b.litter(-3.8, -1.5, .9, 2.3, F, 7, 23, 'cgpw'); b.litter(1.2, 3.5, .5, 2.8, F, 6, 24, 'tpo'); b.litter(1.2, 3.5, -2.5, -.4, F, 6, 25, 'tptb'); b.litter(2.0, 2.8, -3.1, -2.9, F + 1.182, 3, 26, 'ob')
    zt = F + .578; b.mug(-4.44, 1.66, zt, 20); b.mug(-4.28, 1.22, zt, 200, (.24, .32, .38)); b.lantern(-4.36, 1.44, zt) if v == 0 else b.kettle(-4.36, 1.40, zt, 60, (.24, .32, .34)); b.pan(-4.2, 2.85, F + .9, 30, .13, v == 1); b.pan(-2.85, 2.85, F + .9, 200)
    zb = F + 1.182; b.books(-4.52, -2.5, zb, 90, .5, 81 + 9 * v); b.photo(-4.40, -2.05, zb, 70, 21 + v); b.books(2.15, -3.1, zb, 180, .45, 91 + 9 * v); b.photo(2.75, -2.95, zb, 170, 25 + v); b.throw(-1.50, .12, F + .50, 0, .6, .36, .22, ((.40, .16, .12), (.20, .30, .26))[v], 31 + v); b.throw(4.2, 1.50, F + .53, 0, .86, .05, .22, ((.52, .46, .34), (.40, .18, .12))[v], 33); b.throw(4.2, -1.95, F + .53, 0, .86, .05, .22, ((.24, .30, .36), (.46, .38, .20))[v], 34)
    b.box((3.42, 2.75, F), (3.75, 3.2, F + .5), RAW, col=True); b.photo(3.58, 3.08, F + .5, 0, 28 + v); b.mug(3.62, 2.86, F + .5, 90); b.tools(-.855, 2.9, F + 1.5, -90, .8, 7 + v) if v == 0 else b.coat(-.855, 2.9, F + 1.7, -90, (.30, .24, .12))
    b.infected('resident', 0, -1, F); b.infected('resident', 2.4, 1.6, F); b.infected('resident', -2.6, -.6, F); b.mark('shelter', 'home', -2.5, -1, F)
def cottage_b2(b): cottage_b(b, 1)
def boathouse(b):   # 海に開いた舟小屋 6 x 9
    mo, mi = (RAW, (1, 1, 1)), (RAW, (1, 1, 1)); shell(b, -3, 3, -4.5, 4.5, {'S': [(0, 3.4, 0, 2.35, 'gap')], 'N': [D(1.4, col=BLUE)], 'W': [W(1.5, .8, 1.1, .8, nx=2, ny=1)], 'E': [W(-1, .8, 1.1, .8, nx=2, ny=1, boards=True)]}, mo, mi, h=2.7, trim=BLUE, ceil=False)
    with b.at(yaw=90): b.gable(-4.5, 4.5, -3, 3, F + 2.7, 40, CORR, (.45, .22, .16), wall=mo, trim=BLUE, inner=(RAW, (1, 1, 1)))
    for y in (-2.8, -.9, 1.0, 2.9): b.box((-3, y - .07, F + 2.62), (3, y + .07, F + 2.8), RAW); b.box((-.06, y - .06, F + 2.8), (.06, y + .06, F + 5.0), RAW)
    b.steps(1.4, 4.59, 0, F, 1.4)
    with b.at(0, -4.59, 0, 180):
        for k in range(16): b.box((-1.7, .28 * k, F - .06 - .085 * k), (1.7, .28 * k + .24, F - .01 - .085 * k), RAW)
        for sx in (-1.2, 1.2): b.poly([(sx, 0, F - .06), (sx, 4.5, F - 1.42), (sx, 4.5, F - 1.62), (sx, 0, F - .3)], RAW, two=True)
        b.ramp((0, 4.4, F - 1.36), (0, 0, F - .01), 3.4)
    rowboat(b, -.9, -1.2, 0, F + .25, 4); [(b.box((-1.5, y - .05, F + .16), (-.3, y + .05, F + .25), RAW), b.box((-1.4, y - .06, F), (-1.28, y + .06, F + .16), RAW), b.box((-.52, y - .06, F), (-.4, y + .06, F + .16), RAW)) for y in (-2.3, -.2)]; b.prop('drum', 2.5, 3.8, 0, F); b.prop('crate', 2.4, 1.6, 0, F); b.loot('fishing', 2.4, 1.6, F + .47); b.prop('crate', 2.45, .2, 8, F); b.loot('fishing', 2.45, .2, F + .47); b.prop('shelf', -2.0, 4.1, 0, F); b.loot('tool', -2.2, 4.1, F + .9); b.loot('fishing', -1.8, 4.1, F + 1.4); b.prop('jerrycan', 1.9, 3.95, 20, F); b.loot('fuel', 1.5, 3.4, F)
    for k in range(3): b.cyl((2.85, -2.2 - k * .5, F + 1.5), .16, .16, .1, CANVAS, (.45, .33, .16), 10, axis='x')
    b.infected('fisher', .9, .4, F); b.mark('shelter', 'shed', 0, 2, F)
def rowboat(b, x, y, yaw, z, L=4.0, c=WHITE):
    with b.at(x, y, z, yaw):
        n = 8; R = []
        for i in range(n + 1): t = i / n * 2 - 1; w = .68 * (1 - abs(t) ** 2.6 * .93); k = .10 * t * t * 2; R.append([(-w, t * L / 2, .52 + .16 * t * t), (-w * .72, t * L / 2 * .97, .20 + k), (0, t * L / 2 * .93, k), (w * .72, t * L / 2 * .97, .20 + k), (w, t * L / 2, .52 + .16 * t * t)])
        for p, q in zip(R, R[1:]):
            for j in range(4):
                o = Vector(p[j]) + Vector(p[j + 1]) + Vector(q[j]) + Vector(q[j + 1]); o = Vector((o.x, 0, -.6)); b.poly([p[j], p[j + 1], q[j + 1], q[j]], CLAP if j in (0, 3) else RAW, c if j in (0, 3) else (1, 1, 1), 'd', 9, j in (0, 3), o); b.poly([p[j], p[j + 1], q[j + 1], q[j]], RAW, (1, 1, 1), 'd', 9, False, -o)
        for t in (-.55, .05, .6): w = .62 * (1 - abs(t) ** 2.6); b.box((-w, t * L / 2 - .13, .36), (w, t * L / 2 + .13, .39), RAW)
        b.box((-.03, -L / 2 * .9, -.10), (.03, L / 2 * .9, .04), RAW); b.col((-.65, -L / 2, 0), (.65, L / 2, .5), 'prop')
def store(b):   # 港の魚倉庫 13 x 8、事務所つき
    mo, mi = (CLAP, WHITE), (RAW, (1.05, 1, .95)); hh = 3.3; b.rooms = [R(3.4, 6.6, -4.1, 4.1, (PLASTER, (.70, .70, .58)), (PANEL, SAGE), (.40, .44, .36), 1.05, top=0)]; shell(b, -6.5, 6.5, -4, 4, {'S': [(-2, 2.6, 0, 2.6, 'gap'), W(2.0, 1.2, 1.2, 1.0, nx=3), W(5, 1.1, 1.0, 1.1)], 'N': [W(-4, 1.2, 1.5, .8, nx=3, ny=1), W(-1, 1.2, 1.5, .8, nx=3, ny=1), D(2.6, col=GREY)], 'W': [W(0, 1.2, 1.4, .9, nx=3)], 'E': [D(-2.4, col=GREEN, glass=True), W(1.5, 1.2, 1.0, 1.1)]}, mo, mi, h=hh, trim=BLUE, floor=CONC, ceil=False)
    inner(b, (3.4, -4), (3.4, 4), [D(5.2, col=GREY, open=True)], mi, (PANEL, SAGE), h=hh); b.ceil(3.4, 6.5, -4, 4, F + 2.7); b.pendant(5.1, 2.2, F + 2.7, .70, (.12, .20, .17)); b.pendant(5.1, -1.6, F + 2.7, .55, (.12, .20, .17)); [b.pendant(x, 0, F + hh + .1, .95, (.36, .38, .38), .21) for x in (-4.4, .4)]; b.gable(-6.5, 6.5, -4, 4, F + hh, 27, CORR, (.34, .36, .37), wall=mo, trim=BLUE, inner=(RAW, (1, 1, 1)))
    for x in (-4.4, -2.0, .4, 2.6): b.box((x - .08, -4, F + hh - .06), (x + .08, 4, F + hh + .14), RAW); b.box((x - .07, -.07, F + hh + .1), (x + .07, .07, F + hh + 1.9), RAW)
    b.steps(2.6, 4.09, 0, F, 1.4); b.steps(6.59, -2.4, -90, F, 1.5)
    with b.at(-2, -4.09, 0, 180): b.box((-1.6, 0, -.9), (1.6, 3.6, F - .5), CONC, skip='z'); b.poly([(-1.6, 0, F - .01), (1.6, 0, F - .01), (1.6, 3.2, -.35), (-1.6, 3.2, -.35)], CONC, out=(0, 0, 1)); [b.poly([(sx, 0, F - .01), (sx, 3.2, -.35), (sx, 0, -.9)], CONC, two=True) for sx in (-1.6, 1.6)]; b.ramp((0, 3.2, -.35), (0, -.02, F - .01), 3.2)
    for x, y, a in ((-5.6, 3.0, 5), (-5.6, 1.6, -4), (-3.7, 3.25, 90), (-5.6, -2.8, 0)): b.prop('crate', x, y, a, F); b.loot('fishing', x, y, F + .47)
    b.prop('crate', -5.55, 2.4, 3, F + .47); b.prop('shelf', .2, 3.65, 0, F); b.prop('shelf', -1.0, 3.65, 0, F); b.loot('tool', .2, 3.6, F + .95); b.loot('food', -1.0, 3.6, F + 1.45); b.prop('drum', 2.7, -3.3, 0, F); b.prop('drum2', 2.0, -3.4, 40, F); b.loot('fuel', 1.3, -3.4, F); b.prop('desk', 5.3, 2.9, 180, F); b.loot('office', 5.1, 2.9, F + .67); b.prop('chair', 5.3, 2.0, 0, F, False); b.prop('cabinet', 5.75, -.4, -90, F); b.loot('office', 5.8, -.4, F + 1.19)
    b.box((-3.2, -.45, F + .82), (.6, .45, F + .88), PLAIN, (.55, .57, .57)); [b.box((x - .04, y - .04, F), (x + .04, y + .04, F + .82), PLAIN, (.4, .4, .4)) for x in (-3.0, -1.3, .4) for y in (-.38, .38)]; b.col((-3.2, -.45, F), (.6, .45, F + .88), 'prop'); b.loot('food', -2.2, 0, F + .88); b.loot('tool', -.3, 0, F + .88)
    b.litter(-5.8, 2.6, -3.3, 2.8, F, 17, 51, 'wwpcbt'); b.litter(3.8, 6.1, -2, 2.2, F, 8, 52, 'ppo'); b.litter(4.8, 5.8, 2.7, 3.1, F + .672, 4, 53, 'pob'); b.coat(3.47, -2.6, F + 1.75, -90, (.45, .33, .08)); b.frame(6.4, .3, F + 1.7, 90, .7, .5, (.40, .47, .48)); b.inlet(6.6, 3.2, 3.4, -90)
    b.infected('fisher', -4, -1.2, F); b.infected('fisher', 1.6, 1.6, F); b.infected('resident', 5, 0, F); b.mark('shelter', 'shed', 0, 1, F)
def clinic(b):   # 平屋の診療所 17 x 11、中廊下と6室
    mo, mi, mg = (PLASTER, (.80, .80, .75)), (PLASTER, (.72, .75, .72)), (PANEL, (.45, .58, .55)); hh = 2.7; tr = (.24, .36, .38)
    wh, gr, ln = (PLASTER, (.76, .78, .74)), (PLASTER, (.34, .48, .46)), (.24, .36, .38)
    b.rooms = [R(-8.6, 8.6, -.9, .9, wh, gr, ln, 1.25, top=0), R(-8.6, -4.4, .9, 5.6, (PLASTER, (.78, .76, .66)), (PLASTER, (.52, .58, .50)), ln, 1.2, top=0), R(-4.4, 0, .9, 5.6, wh, (TILES, (1, 1, .97)), ln, 1.5, top=0), R(0, 4.4, .9, 5.6, wh, (TILES, (.80, .92, .90)), ln, 1.5, top=0), R(4.4, 8.6, .9, 5.6, (PLASTER, (.74, .68, .54)), None, (.36, .26, .18), top=0),
               R(-8.6, -5, -5.6, -.9, wh, (TILES, (1, 1, .97)), ln, 1.5, top=0), R(-5, -1.6, -5.6, -.9, (PLASTER, (.70, .76, .78)), (PLASTER, (.40, .50, .56)), ln, 1.2, top=0), R(-1.6, 1.6, -5.6, -.9, wh, gr, ln, 1.25, top=0), R(1.6, 5, -5.6, -.9, (PLASTER, (.76, .72, .60)), (PANEL, (.50, .46, .36)), (.42, .36, .28), 1.0, top=0), R(5, 8.6, -5.6, -.9, (PLASTER, (.70, .76, .78)), (PLASTER, (.40, .50, .56)), ln, 1.2, top=0)]
    shell(b, -8.5, 8.5, -5.5, 5.5, {'S': [(0, 1.7, 0, 2.2, 'gap'), W(-6.5, 1.6, .9, 1.2, nx=3), W(-3.4, 1.6, .9, 1.2, nx=3, broken=((0, 0),)), W(3.4, 1.6, .9, 1.2, nx=3), W(6.5, 1.6, .9, 1.2, nx=3, boards=True)], 'N': [W(-6.6, 1.6, .9, 1.2, nx=3), W(-2.4, 1.6, .9, 1.2, nx=3), W(2.0, 1.6, .9, 1.2, nx=3, broken=((2, 1), (1, 1))), W(6.6, 1.6, .9, 1.2, nx=3)], 'W': [D(0, col=tr, glass=True)], 'E': [D(0, col=tr, glass=True, open=True)]}, mo, mi, h=hh, trim=tr, floor=LINO)
    L = lambda *a: inner(b, *a, h=hh, trim=tr)
    L((-8.5, .9), (8.5, .9), [D(1.9, col=WHITE, open=True), D(6.4, col=WHITE), D(10.9, col=WHITE, open=True), D(15.1, col=WHITE)], mi, mi); L((8.5, -.9), (1.6, -.9), [D(1.9, col=WHITE, open=True), D(5.2, col=WHITE)], mi, mi); L((-1.6, -.9), (-8.5, -.9), [D(1.7, col=WHITE), D(5.1, col=WHITE, open=True)], mi, mi)
    L((1.6, -5.5), (1.6, -.9), [], mi, mi); L((-1.6, -.9), (-1.6, -5.5), [], mi, mi); L((-5, -5.5), (-5, -.9), [], mi, mi); L((5, -.9), (5, -5.5), [], mi, mi); [L((x, 5.5), (x, .9), [], mi, mi) for x in (-4.4, 0, 4.4)]
    [b.tube_light(x, 0, F + hh, 0) for x in (-6, -2, 2, 6)]; [b.tube_light(x, y, F + hh, 90) for x, y in ((-6.5, 3.2), (-2.2, 3.2), (2.2, 3.2), (6.4, 3.2), (-6.7, -3.2), (-3.3, -3.2), (0, -3.2), (3.3, -3.2), (6.7, -3.2))]
    b.gable(-8.5, 8.5, -5.5, 5.5, F + hh, 16, CORR, (.30, .33, .35), wall=mo, trim=tr, over=.6)
    for x in (-1.5, 1.5): b.box((x - .06, -7.4, -.8), (x + .06, -7.28, F + 2.5), PLAIN, tr, 'e'); b.col((x - .06, -7.4, 0), (x + .06, -7.28, 2.5))
    b.box((-1.9, -7.6, F + 2.5), (1.9, -5.5, F + 2.62), CORR, (.30, .33, .35), 'e'); b.box((-1.9, -7.5, -1.4), (1.9, -5.58, F - .01), CONC, tag='e'); b.col((-1.9, -7.5, -1.4), (1.9, -5.58, F - .01), 'floor')
    with b.at(0, -7.5, 0, 180): b.poly([(-1.5, 0, F - .01), (1.5, 0, F - .01), (1.5, 3.6, -.4), (-1.5, 3.6, -.4)], CONC, out=(0, 0, 1)); [b.poly([(sx, 0, F - .01), (sx, 3.6, -.4), (sx, 0, -1)], CONC, two=True) for sx in (-1.5, 1.5)]; b.ramp((0, 3.6, -.4), (0, -.02, F - .01), 3.0)
    b.steps(-8.59, 0, 90, F, 1.6, sl=CONC); b.steps(8.59, 0, -90, F, 1.6, sl=CONC)
    b.box((-.09 - .9, -7.63, F + 2.55), (.09 + .9, -7.6, F + 3.2), PLAIN, WHITE); b.emblem(0, -7.636, F + 2.875, .24, tr)
    b.box((.2, -3.6, F), (1.5, -3.1, F + 1.08), PANEL, (.45, .58, .55)); b.box((.15, -3.65, F + 1.08), (1.5, -3.05, F + 1.12), FLOOR); b.col((.15, -3.65, F), (1.5, -3.05, F + 1.12), 'prop'); b.loot('office', .9, -3.35, F + 1.12); [b.prop('chair', -1.25, y, 90, F, False) for y in (-4.6, -4.0, -3.4)]
    def exam(x, y, yaw):
        with b.at(x, y, F, yaw): b.box((-.34, -.95, .52), (.34, .95, .60), CANVAS, (.33, .42, .42)); b.box((-.34, .5, .60), (.34, .95, .68), CANVAS, (.33, .42, .42)); [b.box((a - .02, c - .02, 0), (a + .02, c + .02, .52), PLAIN, (.62, .63, .62)) for a in (-.3, .3) for c in (-.85, .85)]; b.col((-.36, -.97, 0), (.36, .97, .62), 'prop')
    exam(-7.7, -4.2, 0); b.prop('desk', -5.95, -5.0, 0, F, scale=.8); b.loot('medical', -5.9, -5.0, F + .54); b.loot('medical', -7.7, -4.2, F + .6); b.prop('shelf', -5.35, -2.0, 90, F); b.loot('medical', -5.35, -2.0, F + .95)
    b.prop('cabinet', -2.2, -4.6, -90, F); b.loot('medical', -2.2, -4.6, F + 1.19); b.bed(-4.4, -4.3, 180, F, (.62, .65, .62), True); b.loot('medical', -4.4, -4.0, F + .55)
    for x in (-7.8, -5.3): b.bed(x, 4.3, 0, F, (.62, .65, .62), True)
    b.loot('medical', -7.8, 3.7, F + .55); b.prop('medbox', -6.5, 5.1, 0, F); b.loot('medical', -6.5, 4.5, F); b.prop('shelf', -3.9, 5.1, 0, F); b.prop('shelf', -2.7, 5.15, 0, F) if 0 else None; b.loot('medical', -3.9, 5.1, F + .95); b.loot('medical', -3.7, 5.1, F + 1.45); b.prop('carton', -.6, 4.9, 12, F); b.prop('carton', -.65, 4.35, -15, F); b.loot('medical', -.6, 4.9, F + .35)
    b.counter(3.0, 5.05, 0, F, 2.2, (.45, .58, .55)); b.loot('medical', 2.6, 5.0, F + .9); exam(1.0, 2.6, 0); b.prop('desk', 7.2, 4.95, 180, F, scale=.85) if 0 else None; b.prop('desk', 7.6, 2.2, 90, F, scale=.85); b.loot('office', 7.6, 2.2, F + .57); b.prop('shelf', 5.1, 5.1, 0, F); b.loot('medical', 5.1, 5.1, F + .95)
    b.bed(7.7, -4.3, 180, F, (.62, .65, .62), True); b.prop('chair', 6.4, -4.9, 30, F, False); b.loot('clothing', 7.7, -4.2, F + .55); b.prop('cabinet', 2.15, -4.4, 90, F); b.loot('medical', 2.15, -4.4, F + 1.19); b.prop('table', 3.7, -3.2, 90, F, scale=.8); b.loot('food', 3.7, -3.2, F + .62)
    for x, y, k in ((-6.4, -3, 'patient'), (-3, -2.5, 'patient'), (-6.5, 2.4, 'patient'), (-2, 2.8, 'medic'), (3, 3, 'medic'), (6.2, 3.4, 'patient'), (5, 0, 'patient'), (-4, 0, 'patient')): b.infected(k, x, y, F)
    b.litter(-8, 8, -.6, .6, F, 16, 31, 'pppgt'); b.litter(-8, -5.4, 1.3, 3.2, F, 6, 32, 'tpp'); b.litter(-4, -.5, 1.3, 4.5, F, 11, 33, 'pbbg'); b.litter(.4, 4, 1.3, 4.5, F, 9, 34, 'ppbt'); b.litter(4.8, 7.6, 1.3, 4.6, F, 10, 35, 'ppo'); b.litter(-8, -5.3, -5.2, -1.2, F, 8, 36, 'pptb'); b.litter(-1.2, 1.4, -5.2, -1.2, F, 9, 37, 'ppp'); b.litter(5.3, 8.1, -5.2, -1.2, F, 7, 38, 'tcd')
    [b.frame(x, .845 if n else -.845, F + 1.55, 180 if n else 0, .42, .58, c) for x, n, c in ((-2.2, 0, (.48, .52, .46)), (4.4, 0, (.50, .42, .30)), (5.3, 0, (.36, .46, .50)))]; b.frame(1.53, -2.4, F + 1.5, 90, .6, .8, (.55, .53, .44)); b.coat(-8.405, 2.6, F + 1.75, -90, (.20, .24, .22)); b.inlet(8.6, 3.6, 3.0, -90); b.lamp(0, -5.6, F + 2.42, 180)
    b.mark('shelter', 'clinic', 0, 0, F)
def sawmill(b):   # 壁の無い製材所 22 x 10
    f = .22; b.slab(-11, 11, -5, 5, f, CONC, found=CONC); hh = 4.1; tint = (.33, .34, .33)
    for x in (-10.8, -5.4, 0, 5.4, 10.8):
        for y in (-4.8, 4.8): b.box((x - .13, y - .13, f), (x + .13, y + .13, f + hh), RAW, tag='e', col=True, skip='zZ', sub=2.4)
        b.box((x - .10, -5, f + hh - .28), (x + .10, 5, f + hh), RAW); b.box((x - .08, -.08, f + hh), (x + .08, .08, f + hh + 2.0), RAW)
        for y, s in ((-4.8, 1), (4.8, -1)):
            with b.at(x, y + s * .55, f + hh - .75, 0, s * 45): b.box((-.06, -.06, -.75), (.06, .06, .75), RAW)
    for y in (-4.8, 4.8): b.box((-11, y - .09, f + hh - .02), (11, y + .09, f + hh + .2), RAW)
    b.wall((-11, 4.8), (0, 4.8), f, f + hh, .1, (RAW, (1, 1, 1)), (RAW, (1, 1, 1)), [W(3, 1.2, 1.5, .9, nx=3, ny=1), W(8, 1.2, 1.5, .9, nx=3, ny=1, boards=True)], True, tint); b.wall((-11, -5), (-11, 4.8), f, f + hh, .1, (RAW, (1, 1, 1)), (RAW, (1, 1, 1)), [G(3, 2.6, 2.6)], True, tint)
    b.gable(-11, 11, -5, 5, f + hh, 22, CORR, (.42, .25, .19), wall=(RAW, (1, 1, 1)), trim=(.25, .25, .24), inner=(RAW, (1, 1, 1)), over=.7)
    # 送り台と丸のこ
    b.box((-7, -.55, f + .72), (6.5, -.45, f + .80), PLATE, (.35, .37, .36)); b.box((-7, .45, f + .72), (6.5, .55, f + .80), PLATE, (.35, .37, .36)); [b.box((x - .05, y - .05, f), (x + .05, y + .05, f + .72), PLATE, (.35, .37, .36)) for x in np.arange(-6.8, 6.6, 1.65) for y in (-.5, .5)]
    for x in np.arange(-6.6, 6.5, .82): b.cyl((x, -.45, f + .74), .06, .06, .9, PLAIN, (.42, .43, .42), 7, axis='y', cap=False) if 0 else b.box((x - .05, -.45, f + .70), (x + .05, .45, f + .80), PLAIN, (.42, .43, .42))
    with b.at(0, .0, f + .95): b.cyl((-.012, .0, 0), .62, .62, .024, PLATE, (.55, .56, .55), 22, axis='x'); b.poly([(-.013, .62 * math.cos(k * 2 * math.pi / 22), .62 * math.sin(k * 2 * math.pi / 22)) for k in range(22)], PLATE, (.55, .56, .55), out=(-1, 0, 0), sub=9)
    b.box((-.5, .62, f), (.6, 1.5, f + 1.15), PLATE, (.16, .28, .22)); b.col((-.5, .55, f), (.6, 1.5, f + 1.15), 'prop'); b.col((-7, -.55, f), (6.5, .55, f + .85), 'prop'); b.loot('tool', .1, 1.1, f + 1.15)
    logs(b, -4.5, 0, f + .81, 90, 3.2, 1); planks(b, 4.5, 0, f + .81, 90, 3); planks(b, 7.8, 3.2, f, 90, 9); planks(b, 3.2, 3.4, f, 90, 6); planks(b, -7.8, -3.4, f, 90, 7); b.prop('drum', 10.2, -4.2, 0, f); b.prop('drum2', 9.5, -4.3, 0, f); b.loot('fuel', 8.8, -4.1, f); b.prop('crate', -9.8, 3.9, 90, f); b.loot('tool', -9.8, 3.9, f + .47); b.prop('shelf', -3, 4.4, 0, f); b.loot('tool', -3, 4.4, f + .95); b.loot('tool', -2.8, 4.4, f + 1.45); b.loot('tool', 7.6, 2.78, f + .62)
    for x, y in ((-8, 1.5), (2, -2.6), (7, 1.2), (-3, -3)): b.infected('logger', x, y, f)
    b.litter(-9, 9, -3.8, 3.2, f, 46, 61, 'wwwwwpc'); b.mark('shelter', 'roof', 0, 3, f)
def logs(b, x, y, z, yaw, L=4.5, rows=3, r=.19):
    with b.at(x, y, z, yaw):
        n = rows + 2 if rows > 1 else 1
        for q in range(rows):
            for k in range(n - q): rr = r * (1 + .12 * math.sin(k * 7 + q * 3)); xx = (k - (n - q - 1) / 2) * r * 2.08; b.cyl((xx, -L / 2, r + q * r * 1.75), rr, rr * .88, L, LOG, (1, 1, 1), 8, axis='y'); 
        if rows > 1: b.col((-n * r, -L / 2, 0), (n * r, L / 2, rows * r * 1.8), 'prop')
def planks(b, x, y, z, yaw, n, L=3.6, w=1.1):
    with b.at(x, y, z, yaw):
        g = np.random.default_rng(n)
        for k in range(n):
            o = g.uniform(-.03, .03)
            for q in range(5): a = -w / 2 + q * w / 5; b.box((a + .008, -L / 2 + g.uniform(-.06, .06), k * .068 + .06), (a + w / 5 - .008, L / 2 + g.uniform(-.06, .06), k * .068 + .108), RAW, (1.25, 1.12, .92))
            for yy in (-1.3, 0, 1.3): b.box((-w / 2, yy - .03, k * .068 + .108), (w / 2, yy + .03, k * .068 + .128), RAW)
        b.box((-w / 2, -1.4, 0), (w / 2, -1.25, .06), RAW); b.box((-w / 2, 1.25, 0), (w / 2, 1.4, .06), RAW); b.col((-w / 2, -L / 2, 0), (w / 2, L / 2, n * .068 + .1), 'prop')
def cabin(b):   # 丸太と芝屋根の見張り小屋 5.4 x 4.6
    mo, mi = (LOG, (1, 1, 1)), (LOG, (1.25, 1.2, 1.1)); hh = 2.3; shell(b, -2.7, 2.7, -2.3, 2.3, {'S': [D(.9, col=(.22, .17, .12)), W(-1.2, 1.1, .8, .9)], 'N': [W(-.8, .8, .9, .8)], 'W': [W(0, 1.1, .8, .9)], 'E': [W(.6, .8, .9, .8)]}, mo, mi, h=hh, trim=(.40, .34, .26), th=.24, ceil=False)
    for x in (-2.95, 2.95):
        for y in (-2.55, 2.55): b.box((x - .10, y - .10, F), (x + .10, y + .10, F + hh), LOG, tag='e', skip='zZ')
    b.gable(-2.7, 2.7, -2.3, 2.3, F + hh, 28, TURF, over=.75, og=.6, th=.2, wall=mo, wth=.24, trim=(.30, .26, .20), inner=mi, gut=False)
    for x in (-1.6, 0, 1.6): b.box((x - .07, -2.3, F + hh - .02), (x + .07, 2.3, F + hh + .13), LOG)
    b.box((-3, -4.2, F - .16), (3, -2.55, F - .04), RAW, sub=1.2); b.col((-3, -4.2, -1.2), (3, -2.3, F - .04), 'floor'); [b.box((x - .08, -4.15, -1.4), (x + .08, -3.99, F + 2.1), LOG, tag='e', col=True) for x in (-2.8, 0, 2.8)]; b.box((-3.1, -4.2, F + 2.1), (3.1, -4.0, F + 2.26), LOG, tag='e')
    b.poly([(-3.3, -4.6, F + 2.12), (3.3, -4.6, F + 2.12), (3.3, -2.5, F + hh + .28), (-3.3, -2.5, F + hh + .28)], RAW, out=(0, -.2, 1), tag='e', two=True); b.box((-2.8, -4.12, F + .75), (-.1, -4.02, F + .84), LOG); b.col((-2.8, -4.12, F), (-.1, -4.02, F + .9)); b.steps(1.4, -4.2, 180, F, 1.4, land=.1)
    b.pendant(-.02, -.1, F + hh, .42, (.20, .18, .12), .15)
    b.stove(2.15, 1.75, 0, F, 5.2); b.bed(-2.1, 1.05, 0, F, (.18, .24, .18)); b.loot('clothing', -2.1, .8, F + .55); b.prop('table', -1.5, -1.65, 0, F, scale=.7); b.loot('hunting', -1.6, -1.65, F + .54); b.prop('chair', -.55, -1.4, -70, F, False); b.prop('milcrate', .6, 1.95, 180, F); b.loot('hunting', .6, 1.95, F + .3); b.loot('food', -1.2, -1.6, F + .54); b.rug(.4, 0, F, 1.6, 1.1, (.26, .22, .16)); b.litter(-1.9, 1.9, -1.2, 1.2, F, 6, 41, 'wwpb'); b.litter(-2.0, -1.0, -1.85, -1.5, F + .538, 4, 42, 'pcob'); b.coat(2.57, -1.2, F + 1.7, 90, (.17, .20, .13)); b.frame(-.0, 2.17, F + 1.55, 180, .6, .45, (.42, .40, .28)); b.infected('ranger', .3, .4, F); b.mark('shelter', 'home', 0, 0, F); b.mark('note', 'letter', -1.8, -1.7, F + .55)
def lighthouse(b):   # 中を登れる灯台。内径 4.4m、展望台 z=11
    n = 20; R, r, zt = 3.0, 2.35, 11.0; prof = lambda z: 1 - .20 * z / zt; ang = [2 * math.pi * k / n for k in range(n + 1)]; dk = 15; pt = lambda k, rad, z: (rad * math.cos(ang[k]), rad * math.sin(ang[k]), z); Z = np.linspace(.35, zt, 8)
    for k in range(n):
        a = (ang[k] + ang[k + 1]) / 2; o = (math.cos(a), math.sin(a), 0); door = k == dk or k == dk - 1; seg = 2 * R * math.sin(math.pi / n)
        for z0, z1 in zip(Z, Z[1:]):
            if door and z0 < 2.4: continue
            win = k in (2, 9, 16) and abs(z0 - Z[1 + (k // 7) * 2]) < .1; c = RED if 2 <= list(Z).index(z0) <= 3 or 6 <= list(Z).index(z0) else WHITE
            if win: b.glass.append([b.M @ Vector(pt(k, R * prof(z0) - .2, z0)), b.M @ Vector(pt(k + 1, R * prof(z0) - .2, z0)), b.M @ Vector(pt(k + 1, R * prof(z1) - .2, z1)), b.M @ Vector(pt(k, R * prof(z1) - .2, z1))]); [b.poly([pt(q, R * prof(z0), z0), pt(q, r * prof(z0) + .05, z0), pt(q, r * prof(z1) + .05, z1), pt(q, R * prof(z1), z1)], PLASTER, WHITE, two=True) for q in (k, k + 1)]; b.poly([pt(k, R * prof(z0), z0), pt(k + 1, R * prof(z0), z0), pt(k + 1, r * prof(z0), z0), pt(k, r * prof(z0), z0)], PLASTER, WHITE, out=(0, 0, 1)); b.poly([pt(k, R * prof(z1), z1), pt(k + 1, R * prof(z1), z1), pt(k + 1, r * prof(z1), z1), pt(k, r * prof(z1), z1)], PLASTER, WHITE, out=(0, 0, -1)); continue
            b.poly([pt(k, R * prof(z0), z0), pt(k + 1, R * prof(z0), z0), pt(k + 1, R * prof(z1), z1), pt(k, R * prof(z1), z1)], CLAP, c, 'e', 1.6, False, o); b.f[-1]['sm'] = [Vector((p[0], p[1], 0)).normalized() for p in b.f[-1]['P']]; b.poly([pt(k, r * prof(z0), z0), pt(k + 1, r * prof(z0), z0), pt(k + 1, r * prof(z1), z1), pt(k, r * prof(z1), z1)], PLASTER, (.72, .74, .70), 'd', 1.2, False, tuple(-q for q in o))
        b.poly([pt(k, R + .12, -2), pt(k + 1, R + .12, -2), pt(k + 1, R + .05, .35), pt(k, R + .05, .35)], STONE, tag='e', out=o)
        if not door:
            with b.at(0, 0, 0, math.degrees(a)): b.col((r * .8, -seg / 2 - .03, 0), (R, seg / 2 + .03, zt))
    b.poly([pt(k, R + .05, .35) for k in range(n)], CONC, tag='d', out=(0, 0, 1), sub=9); b.box((-2.9, -2.9, -2), (2.9, 2.9, .34), STONE, tag='x'); b.col((-2.1, -2.1, -1.5), (2.1, 2.1, .35), 'floor'); b.col((-3, -1.1, -1.5), (3, 1.1, .35), 'floor'); b.col((-1.1, -3, -1.5), (1.1, 3, .35), 'floor')
    am = ang[dk]; z1 = Z[2]; seg = 2 * R * math.sin(math.pi / n)
    with b.at(0, 0, 0, math.degrees(am) + 90):   # 入口（-y 側を向く厚い枠）
        w = seg * .97; b.box((-w, -R - .05, .35), (-.55, -r + .12, z1), PLASTER, WHITE, col=True); b.box((.55, -R - .05, .35), (w, -r + .12, z1), PLASTER, WHITE, col=True); b.box((-.55, -R - .05, 2.47), (.55, -r + .12, z1), PLASTER, WHITE, col=True); b.opening((0, 1.1, 0, 2.12, 'door', dict(col=GREEN)), .35, .2, False, GREEN, None) if 0 else None; b.box((-1.1, -4.4, -1.5), (1.1, -R + .3, .34), CONC, tag='e'); b.col((-1.1, -4.4, -1.5), (1.1, -R + .5, .35), 'floor'); b.steps(0, -4.4, 180, .35, 2.0, sl=CONC, land=.05); b.poly([(-w, -R - .06, .35), (w, -R - .06, .35), (w, -R - .06, z1), (-w, -R - .06, z1)], PLASTER, (.2, .2, .2), 'f', 9, out=(0, -1, 0))
        b.doors.append(dict(m=b.M @ Matrix.Translation((-.53, -R + .15, .362)), w=1.05, h=2.08, col=GREEN, ext=True, open=False, glass=False, rev=False))
    # らせん階段: 中心の柱のまわりを 1.75 周
    pole = .20; b.cyl((0, 0, .35), pole, pole, zt - .35, PLAIN, (.30, .32, .32), 10); b.col((-.15, -.15, .35), (.15, .15, zt), 'wall'); N = 54; turn = 2 * math.pi * 1.82; a0 = am + math.pi * .55; rw = 1.80; RI = lambda z: r * prof(z) - .02
    for k in range(N):
        z = .35 + (zt - .35) * (k + 1) / N; q0, q1 = a0 + turn * k / N, a0 + turn * (k + 1.12) / N; P = lambda q, rad, zz: (rad * math.cos(q), rad * math.sin(q), zz); ro = RI(z); b.poly([P(q0, pole, z), P(q0, ro, z), P(q1, ro, z), P(q1, pole, z)], PLATE, (.34, .36, .36), out=(0, 0, 1), sub=9); b.poly([P(q0, pole, z - .04), P(q0, ro, z - .04), P(q1, ro, z - .04), P(q1, pole, z - .04)], PLATE, (.34, .36, .36), out=(0, 0, -1), sub=9); b.poly([P(q0, pole, z - .20), P(q0, ro, z - .20), P(q0, ro, z), P(q0, pole, z)], PLATE, (.34, .36, .36), two=True, sub=9)
        if k % 2 == 0:
            q = a0 + turn * (k + 1) / N; zc = .35 + (zt - .35) * (k + 1.0) / N; dz = 2 * (zt - .35) / N; m = (pole + ro) / 2; da = turn * 2 / N * 1.25; d = Vector((-math.sin(q), math.cos(q), 0)); c = Vector((m * math.cos(q), m * math.sin(q), zc)); L = 1.62 * da * .5; b.ramp(c - d * L - Vector((0, 0, dz * .62)), c + d * L + Vector((0, 0, dz * .62)), ro - pole, .06)
    e = a0 + turn; hole = lambda a: ((e - a) % (2 * math.pi)) < math.pi * .62; Rg = 3.35
    for k in range(n):   # 展望台の床。階段の上だけ開ける
        a = (ang[k] + ang[k + 1]) / 2; ri = RI(zt) if hole(a) else .0; P = [pt(k, max(ri, .001), zt), pt(k + 1, max(ri, .001), zt), pt(k + 1, Rg, zt), pt(k, Rg, zt)]; b.poly(P, PLATE, (.34, .36, .36), 'd', 9, out=(0, 0, 1)); b.poly([(p[0], p[1], zt - .15) for p in P], PLATE, (.30, .32, .32), 'e', 9, out=(0, 0, -1)); b.poly([pt(k, Rg, zt - .15), pt(k + 1, Rg, zt - .15), pt(k + 1, Rg, zt), pt(k, Rg, zt)], PLATE, (.3, .32, .32), 'e', 9, out=(math.cos(a), math.sin(a), 0)); s2 = 2 * Rg * math.sin(math.pi / n)
        with b.at(0, 0, 0, math.degrees(a)): b.col((max(ri, .1), -s2 / 2, zt - .15), (Rg, s2 / 2, zt), 'floor'); b.col((Rg - .06, -s2 / 2, zt), (Rg, s2 / 2, zt + 1.1), 'wall'); [b.box((Rg - .05, -s2 / 2, zt + h), (Rg - .02, s2 / 2, zt + h + .03), PLAIN, WHITE) for h in (.35, .7, 1.05)]; b.box((Rg - .055, -s2 / 2 - .02, zt), (Rg - .015, -s2 / 2 + .02, zt + 1.08), PLAIN, WHITE)
    for k in range(n):   # 灯室は柱とガラスと屋根だけ
        a = (ang[k] + ang[k + 1]) / 2; q = 2.45
        if k % 2 == 0: b.cyl(pt(k, q, zt), .045, .045, 2.35, PLAIN, RED, 6, 'e', False); b.boxes.append(dict(c=[b.K * q * math.cos(ang[k]), b.K * q * math.sin(ang[k]), zt + 1.1], s=[.1, .1, 2.2], q=[0, 0, 0, 1], k='wall'))
        b.poly([pt(k, 2.75, zt + 2.35), pt(k + 1, 2.75, zt + 2.35), (0, 0, zt + 3.7)], PLATE, RED, 'e', 9, out=(math.cos(a), math.sin(a), .5)); b.poly([pt(k, 2.75, zt + 2.35), pt(k + 1, 2.75, zt + 2.35), (0, 0, zt + 2.35)], PLAIN, WHITE, 'e', 9, out=(0, 0, -1))
    a = e + math.pi * .75; b.cyl((1.15 * math.cos(a), 1.15 * math.sin(a), zt), .38, .30, .75, PLAIN, (.3, .32, .32), 12); b.cyl((1.15 * math.cos(a), 1.15 * math.sin(a), zt + .75), .36, .36, .85, PLAIN, (.75, .78, .72), 12); b.col((1.15 * math.cos(a) - .35, 1.15 * math.sin(a) - .35, zt), (1.15 * math.cos(a) + .35, 1.15 * math.sin(a) + .35, zt + 1.6), 'prop')
    b.cyl((0, 0, zt + 3.65), .12, .06, .5, PLAIN, RED, 8, 'e'); a = e + math.pi * 1.25; b.loot('military', 1.6 * math.cos(a), 1.6 * math.sin(a), zt); b.loot('tool', 1.5 * math.cos(am + 1.2), 1.5 * math.sin(am + 1.2), .35); b.infected('keeper', .9 * math.cos(am), .9 * math.sin(am), .35); b.mark('shelter', 'tower', .9 * math.cos(am), .9 * math.sin(am), .35); b.mark('lamp', 'lighthouse', 0, 0, zt + 1.4)
def tent(b):   # 検疫隊の天幕 5 x 7
    ol = (.27, .29, .19); w, l, hw, hr = 2.5, 3.5, 1.75, 2.75
    for sg in (-1, 1):
        N = 6
        for k in range(N):
            y0, y1 = -l + 2 * l * k / N, -l + 2 * l * (k + 1) / N; s0, s1 = (.05 if k % 2 else 0), (0 if k % 2 else .05); b.poly([(sg * (w + .05), y0, hw - s0), (sg * (w + .05), y1, hw - s1), (0, y1, hr - s1 * .5), (0, y0, hr - s0 * .5)], CANVAS, ol, 'e', 1.2, two=True); b.poly([(sg * (w + .12 + s0), y0, -.25), (sg * (w + .12 + s1), y1, -.25), (sg * (w + .05), y1, hw - s1), (sg * (w + .05), y0, hw - s0)], CANVAS, ol, 'e', 1.2, two=True)
        b.col((sg * w - .06, -l, 0), (sg * w + .06, l, hw)); m = b.M; b.M = m @ Matrix.Translation((sg * w / 2, 0, (hw + hr) / 2)) @ Matrix.Rotation(sg * math.atan2(hr - hw, w), 4, 'Y'); b.col((-1.36, -l, -.03), (1.36, l, .03), 'roof'); b.M = m
        for y in (-l, 0, l): b.box((sg * w - .03, y - .03, 0), (sg * w + .03, y + .03, hw), PLAIN, (.4, .38, .32)); a, c = Vector((sg * (w + .1), y, hw - .05)), Vector((sg * (w + 1.5), y, -.1)); b.poly([a, a + Vector((0, .015, 0)), c + Vector((0, .015, 0)), c], PLAIN, (.55, .52, .44), two=True, sub=9)
    b.poly([(-w, l, -.25), (w, l, -.25), (w, l, hw), (0, l, hr), (-w, l, hw)], CANVAS, ol, 'e', 9, two=True); b.col((-w, l - .05, 0), (w, l + .05, hr))
    for sg in (-1, 1): b.poly([(sg * w, -l, -.25), (sg * 1.05, -l - .25, -.25), (sg * .75, -l - .1, hr - .45), (sg * w, -l, hw)], CANVAS, ol, 'e', 9, two=True); b.col((sg * 1.05, -l - .1, 0), (sg * w, -l + .05, hw))
    for P in ([(0, -l, hr), (-w, -l, hw), (-.75, -l - .1, hr - .45)], [(0, -l, hr), (-.75, -l - .1, hr - .45), (.75, -l - .1, hr - .45)], [(0, -l, hr), (.75, -l - .1, hr - .45), (w, -l, hw)]): b.poly(P, CANVAS, ol, 'e', 9, two=True)
    for y in (-l + .1, l - .1): b.box((-.035, y - .035, 0), (.035, y + .035, hr), PLAIN, (.4, .38, .32), col=y > 0)
    b.poly([(-w, -l, .025), (w, -l, .025), (w, l, .025), (-w, l, .025)], CANVAS, (.22, .23, .18), 'd', 1.2, out=(0, 0, 1))
    for x, y in ((-1.8, 1.9), (1.8, 1.9), (-1.8, -.7)): b.bed(x, y, 0, .02, (.28, .30, .20), True)
    b.prop('milcrate', 1.8, -.4, 90, .02); b.loot('military', 1.8, -.4, .32); b.prop('milcrate', 1.8, -1.5, 80, .02); b.loot('military', 1.8, -1.5, .32); b.loot('medical', -1.8, 1.9, .55); b.prop('medbox', .3, 2.9, 0, .02); b.loot('medical', .75, 2.7, .02); b.litter(-1.1, 1.1, -3, 2.4, .03, 9, 71, 'tpcb'); b.infected('soldier', .2, .6, .02); b.mark('shelter', 'tent', 0, 0, .02)
def hull_w(t):   # 甲板の高さでの半幅。船尾は丸く、船首は細く
    a = 3.4 * (1 - max(0, (t - .56) / .44) ** 2.3 * .985); return a * (.80 + .20 * math.sin(min(1, t / .10) * math.pi / 2))
KN = ((.02, 0), (.60, .22), (.92, 1.2), (.98, 2.6), (1.0, 4.1))
def hull_p(t, p):
    """船体の外側。t = 船尾から船首、p = 竜骨 0 から船べり 4。"""
    k = min(3, int(p)); f = p - k; q = [KN[max(0, k - 1)], KN[k], KN[k + 1], KN[min(4, k + 2)]]; cr = lambda a: .5 * (2 * q[1][a] + (q[2][a] - q[0][a]) * f + (2 * q[0][a] - 5 * q[1][a] + 4 * q[2][a] - q[3][a]) * f * f + (3 * q[1][a] - q[0][a] - 3 * q[2][a] + q[3][a]) * f ** 3)
    x, z = cr(0), cr(1); b = max(0, (t - .58) / .42); v = z / 4.1; x = x * (1 - b) + b * (.04 + .52 * v + .44 * v ** 3); sheer = 1.15 * max(0, t - .45) ** 1.6 * 2.3 + .25 * max(0, .2 - t) * 5 * .3
    return Vector((hull_w(t) * x, -12 + 24 * t + 1.7 * b * b * v ** 1.15 - .35 * (1 - v) * max(0, 1 - t / .12) * -1, z * (1 + sheer / 4.1) + 1.0 * max(0, (t - .74) / .26) ** 2 * (1 - v)))
def hull_n(t, p):
    e = .006; a = hull_p(min(1, t + e), p) - hull_p(max(0, t - e), p); c = hull_p(t, min(4, p + .03)) - hull_p(t, max(0, p - .03)); n = a.cross(c); n = n if n.x > 0 else -n; return n.normalized() if n.length > 1e-9 else Vector((0, 1, 0))
def wreck(b):   # 浜に乗り上げた避難船。横腹の裂け目から船倉へ入れる
    rg = np.random.default_rng(5); N = 13; L = 24.; NT = 40; ROW = [0, .65, 1.25, 2.0, 2.5, 3.0, 3.72, 4]; low, hull, white, rust = [Vector(c) for c in ((.33, .085, .05), (.125, .20, .25), (.62, .60, .54), (.30, .125, .05))]
    ns = lambda y, z, k=0: .5 + .5 * math.sin(y * 1.9 + z * 2.3 + k) * math.sin(y * .77 - z * 1.1 + 2 * k + 1)
    def paint(P, s, fade=0):   # 船底の赤、水線のさび、青い船腹、白い帯
        z = P.z + .10 * math.sin(P.y * 1.3 + s) ; c = low.lerp(hull, min(1, max(0, (z - 2.05) / .16))); c = c.lerp(rust, .75 * math.exp(-((z - 2.0) / .28) ** 2) * (.45 + .55 * ns(P.y, 0, s)) + .5 * max(0, ns(P.y, z, 3 + s) - .62) * 2); top = hull_p(min(1, max(0, (P.y + 12) / 24)), 4).z; c = c.lerp(white, .8 * (1 if top - P.z < .30 else 0)); return tuple(c * (.88 + .24 * ns(P.y * 2.1, P.z * 1.7, 5)))
    tear = lambda y, p, s: s > 0 and -4 < y < 0 and p < 3
    def skin(s, nt, rows, tag, dent):
        SK = {}
        for i in range(nt + 1):
            for j, p in enumerate(rows):
                t = i / nt; P = hull_p(t, p); n = hull_n(t, p); d = dent * (.030 if i % 2 and 0 < j < len(rows) - 1 else 0) * (.3 + ns(P.y, p, 7)); d += .16 * dent * math.exp(-((P.y - 5.5) / .9) ** 2 - ((p - 2.0) / .6) ** 2) * (s < 0) + .12 * dent * math.exp(-((P.y + 8) / 1.1) ** 2 - ((p - 2.6) / .5) ** 2); P = P - n * d; SK[i, j] = (Vector((s * P.x, P.y, P.z)), Vector((s * n.x, n.y, n.z)))
        if dent:
            H = {}
            for (i, j), (P, n) in SK.items(): a = SK[min(i + 1, nt), j][0] - SK[max(i - 1, 0), j][0]; c = SK[i, min(j + 1, len(rows) - 1)][0] - SK[i, max(j - 1, 0)][0]; m = a.cross(c); m = m if m.x * s > 0 else -m; H[i, j] = (P, (m.normalized() if m.length > 1e-9 else n))
            SK = H
        for i in range(nt):
            for j in range(len(rows) - 1):
                if tear(-12 + 24 * (i + .5) / nt, (rows[j] + rows[j + 1]) / 2, s): continue
                Q = [SK[i, j], SK[i + 1, j], SK[i + 1, j + 1], SK[i, j + 1]]; b.raw([q[0] for q in Q], [((q[0].y + .5) / 4, (q[0].z + abs(q[0].x) * (.8 if q[0].z < 1.3 else 0)) / 4 + .06) for q in Q], [q[1] for q in Q], [paint(q[0], s) for q in Q], PLATE, tag, g=[max(0, 1 - q[0].z / 1.6) for q in Q])
        return SK
    prof = [[tuple(hull_p(i / (N - 1), p)) for p in range(5)] for i in range(N)]
    for s in (-1, 1):
        SK = skin(s, NT, ROW, 'd', 1); skin(s, 12, [0, 1.2, 2.2, 2.45, 3.70, 3.80, 4], 'f', 0); P = [[Vector((s * p[0], p[1], p[2])) for p in r] for r in prof]
        for i in range(N - 1):
            for j in range(4):
                if tear(-11 + 2 * i, j + .5, s): continue
                q = [P[i][j], P[i + 1][j], P[i + 1][j + 1], P[i][j + 1]]; hullbox(b, q, s); o = (-s, 0, .6 if j == 0 else 0); b.poly([Vector((p.x * (.08 if p.y > 8.5 else .5 if p.y > 6.5 else .82 if p.y > 4.2 else .93) - s * .03, max(-11.86, p.y), p.z + (.07 if j == 0 else 0))) for p in q], PLATE, (.32, .30, .26), 'd', 2.6, out=o)
            if (i != 5 or s < 0) and i < 9:   # 肋骨
                for j in range(4): a, c = P[i][j], P[i][j + 1]; v = Vector((-s * .30, 0, .06)); b.poly([a, c, c + v, a + v], PLATE, (.27, .17, .12), two=True, sub=9)
        # 船べりの縁、防舷材。水を切る線が船の形を見せる
        for p, r, c, m in ((4, .055, (.55, .53, .47), 13), (3.42, .060, (.17, .18, .18), 12)): b.tube([Vector((s * q.x, q.y, q.z)) + Vector((s * (.03 if p == 4 else .075), 0, 0)) for q in (hull_p(i / m, p) for i in range(m + 1))], r, c, PLATE, 3, 'e' if p == 4 else 'd')
        # 垂れたさび: 船体の色から始まり、中央だけ濃い細い帯
        for k in range(11):
            y = -11 + k * 2.05 + rg.uniform(-.5, .5); t = (y + 12) / 24; p0 = [3.36, 3.92, 2.95][k % 3]; ln = rg.uniform(.7, 1.9); w = rg.uniform(.05, .15) / 24; K = 2; col = []
            if tear(y - .3, 1, s) or tear(y + .3, 1, s): continue
            for a in range(K + 1):
                p = p0 - ln * a / K; f = (1 - a / K) ** .8; r = []
                for u in (-1, 0, 1): tt = min(1, max(0, t + u * w * (1 - .35 * a / K) + .0008 * math.sin(a * 2 + k))); q = hull_p(tt, p); n = hull_n(tt, p); q = q + n * (.012 if u else .016); c0 = Vector(paint(q, s)); r.append((Vector((s * q.x, q.y, q.z)), Vector((s * n.x, n.y, n.z)), tuple(c0.lerp(Vector((.26, .095, .03)), (.95 * f if u == 0 else 0)))))
                col.append(r)
            for A, B in zip(col, col[1:]):
                for u in (0, 1): Q = [A[u], A[u + 1], B[u + 1], B[u]]; b.raw([q[0] for q in Q], [((q[0].y + .5) / 4, q[0].z / 4 + .06) for q in Q], [q[1] for q in Q], [q[2] for q in Q], PLATE)
        for y in (-9.6, -7.4, -5.6, 1.6, 3.8, 6.0):   # 舷窓: 枠と奥まった黒いガラス
            t = (y + 12) / 24; c = hull_p(t, 3.18); n = hull_n(t, 3.18); c, n = Vector((s * c.x, c.y, c.z)), Vector((s * n.x, n.y, n.z)); u = Vector((0, 1, 0)); u = (u - n * u.dot(n)).normalized(); v = n.cross(u); M12 = 8; ring = lambda r, d: [c + n * d + (u * math.cos(6.2832 * k / M12) + v * math.sin(6.2832 * k / M12)) * r for k in range(M12)]; A, B, C = ring(.215, -.02), ring(.195, .055), ring(.145, .045); bc = (.42, .36, .24)
            for k in range(M12): m = (k + 1) % M12; b.poly([A[k], A[m], B[m], B[k]], PLAIN, bc, 'd', 9, out=(A[k] - c)); b.poly([B[k], B[m], C[m], C[k]], PLAIN, bc, 'd', 9, out=n)
            b.poly(ring(.150, .036), PLAIN, (.012, .018, .022), 'd', 9, out=n); b.poly(ring(.19, .05)[::2], PLAIN, (.02, .025, .03), 'f', 9, out=n)
        for i0 in (13, 20):   # 裂け目のめくれた鉄板。外へ反り、縁は不揃い
            if s < 0: continue
            sg = 1 if i0 == 13 else -1
            for j in range(5):
                a, c = SK[i0, j][0], SK[i0, j + 1][0]; m = (a + c) / 2 + Vector((rg.uniform(.10, .42), sg * rg.uniform(.18, .62), rg.uniform(-.1, .12))); h = (a + c) / 2 + Vector((.05, sg * .16, 0)); [b.poly(q, PLATE, (.30, .13, .07), two=True, sub=9) for q in ([a, c, h], [a, h, m], [h, c, m])]
        if s > 0:
            for i in range(13, 20): a, c = SK[i, 5][0], SK[i + 1, 5][0]; b.poly([a, c, (a + c) / 2 + Vector((rg.uniform(.05, .3), rg.uniform(-.3, .3), -rg.uniform(.12, .5)))], PLATE, (.28, .12, .07), two=True, sub=9)
    r = [hull_p(0, p) for p in ROW]; T = [Vector((s * p[0], p[1], p[2])) for s, R in ((1, r), (-1, r[::-1])) for p in R]; Z = [(p, Vector((0, -1, 0))) for p in T]; mid = len(r)
    for k in range(mid - 1): Q = [T[k], T[k + 1], T[-2 - k], T[-1 - k]]; b.raw(Q, [(p.x / 4 + .1, p.z / 4 + .06) for p in Q], [(0, -1, 0)] * 4, [paint(p, 1) for p in Q], PLATE, 'e', g=[max(0, 1 - p.z / 1.6) for p in Q], two=k < 2); b.raw([p + Vector((0, .1, 0)) for p in Q], [(p.x / 4, p.z / 4) for p in Q], [(0, 1, 0)] * 4, [(.3, .28, .25)] * 4, PLATE, 'd')
    b.poly([(1.6, -4.6, .3), (1.6, .6, .3), (1.6, .6, 3.6), (1.6, -4.6, 3.6)], PLATE, (.05, .045, .04), 'f', 9, out=(1, 0, 0))   # 遠景: 裂け目の奥の暗がり
    b.col((-3, -L / 2 - .08, 0), (3, -L / 2 + .08, 4.1))
    b.tube([hull_p(1, p) + Vector((-hull_p(1, p).x, .03, 0)) for p in (0, .7, 1.4, 2.2, 3, 4)], .085, tuple(hull * .8), PLATE, 7, 'e')   # 船首材
    b.box((-.05, -12.95, .15), (.05, -11.80, 2.3), PLATE, (.28, .10, .06), 'e'); b.cyl((0, -12.55, 2.3), .07, .07, .9, PLATE, (.28, .12, .07), 8)   # 舵
    with b.at(0, -12.02, .95, 0, 90): b.cyl((0, 0, -.05), .13, .09, .34, PLAIN, (.33, .25, .12), 10)
    for k in range(4):
        a = k * math.pi / 2 + .5; e = Vector((math.cos(a), 0, math.sin(a))); f = Vector((-math.sin(a), 0, math.cos(a))); o = Vector((0, -12.22, .95)); b.poly([o + e * .1 - f * .07 + Vector((0, .05, 0)), o + e * .55 - f * .24 + Vector((0, .1, 0)), o + e * .68 + f * .02, o + e * .5 + f * .22 - Vector((0, .1, 0)), o + e * .1 + f * .07 - Vector((0, .05, 0))], PLAIN, (.33, .25, .12), two=True, sub=9)
    # 錨: 右の船首の穴から鎖で垂れ、砂に刺さる
    c = hull_p(.90, 3.45); n = hull_n(.90, 3.45); [b.tube([c + n * .03 + (Vector((0, 1, 0)) * math.cos(q) + Vector((0, 0, 1)) * math.sin(q)) * .17 for q in np.linspace(0, 6.2832, 11)], .045, (.16, .15, .14), PLATE, 5)]
    p0 = c + n * .10; p1 = Vector((c.x + .9, c.y + .35, .55)); C = [p0.lerp(p1, k / 14) + Vector((.22 * math.sin(k / 14 * math.pi), 0, -.35 * math.sin(k / 14 * math.pi))) for k in range(15)]
    for k, (a, e) in enumerate(zip(C, C[1:])):
        d = (e - a).normalized(); w = (d.cross(Vector((0, 1, 0))).normalized() if k % 2 else Vector((0, 1, 0))) * .042; h = d.cross(w).normalized() * .014; a, e = a - d * .02, e + d * .02
        for o, w2, h2 in ((h, w, h), (-h, w, -h), (w, h, w), (-w, h, -w)): b.poly([a - w2 + h2, e - w2 + h2, e + w2 + h2, a + w2 + h2], PLAIN, (.15, .075, .045), 'd', 9, out=o)
    with b.at(p1.x, p1.y, p1.z - .12, 25, 24):
        b.box((-.05, -.045, -.75), (.05, .045, .15), PLATE, (.20, .13, .09), 'e'); b.box((-.24, -.12, -.90), (.24, .12, -.72), PLATE, (.20, .12, .08), 'e'); b.tube([(-.10, 0, .13), (-.07, 0, .24), (.07, 0, .24), (.10, 0, .13)], .022, (.2, .13, .09), PLATE, 5)
        for q in (-1, 1): b.poly([(q * .16, -.10, -.80), (q * .32, -.10, -.80), (q * .27, .10, -.18)], PLATE, (.20, .12, .08), 'e', 9, two=True); b.poly([(q * .16, .06, -.80), (q * .32, .06, -.80), (q * .27, .10, -.18)], PLATE, (.20, .12, .08), 'd', 9, two=True); b.poly([(q * .32, -.10, -.80), (q * .32, .06, -.80), (q * .27, .10, -.18)], PLATE, (.20, .12, .08), 'd', 9, two=True); b.poly([(q * .16, -.10, -.80), (q * .16, .06, -.80), (q * .27, .10, -.18)], PLATE, (.20, .12, .08), 'd', 9, two=True)
    zf = .62; zd = 4.05
    b.poly([(-2.0, -L / 2 + .1, zf), (2.0, -L / 2 + .1, zf), (2.0, 3.6, zf), (-2.0, 3.6, zf)], RAW, out=(0, 0, 1), sub=2.4, two=True); b.col((-2.4, -L / 2, zf - .3), (2.4, 3.8, zf), 'floor')
    b.poly([(2.0, -4.0, zf), (2.0, 0, zf), (4.6, 0, -.55), (4.6, -4.0, -.55)], PLATE, (.35, .18, .12), out=(0, 0, 1), two=True); b.ramp((4.6, -2, -.55), (1.9, -2, zf), 3.4)
    ew = lambda y: hull_p((y + 12) / 24, 4).x - .03; top = lambda y: max(zd, hull_p((y + 12) / 24, 4).z - .32)
    def deck(y0, y1, l, r, zz, tag='e'):
        q = [(l(y0), y0, zz(y0)), (r(y0), y0, zz(y0)), (r(y1), y1, zz(y1)), (l(y1), y1, zz(y1))]; b.poly(q, RAW, (.9, .88, .85), tag, 2.6, out=(0, 0, 1)); b.poly([(p[0], p[1], p[2] - .1) for p in q], PLATE, (.34, .30, .26), 'd', 2.6, out=(0, 0, -1))
    flat = lambda y: zd
    for y0, y1 in ((-11.9, -11.2), (-11.2, -9.6), (-9.6, -7.2)): deck(y0, y1, lambda y: -ew(y), ew, flat)
    deck(-7.2, -3.2, lambda y: -ew(y), lambda y: -1.1, flat); deck(-7.2, -3.2, lambda y: 1.1, ew, flat); deck(-3.2, .4, lambda y: -ew(y), ew, flat); deck(.4, 3.6, lambda y: -ew(y), ew, flat)
    fw = lambda y: ew(y) if y < 3.7 else max(.04, hull_p((min(y, 11.8) + 12) / 24, 3.45).x - .10) * (1 if y < 12 else .2)   # 船首は上へ開くので、甲板の高さの幅に合わせる
    YF = [3.6, 5.2, 6.8, 8.4, 9.8, 11.0, 12.6]
    for y0, y1 in zip(YF, YF[1:]): deck(y0, y1, lambda y: -fw(y), fw, lambda y: top(min(y, 11.8)))   # 船首の甲板
    for y0, y1 in zip(YF[:4], YF[1:5]): b.ramp((0, y0, top(y0)), (0, y1, top(y1)), 2 * ew(y1))
    for x0, x1, y0, y1 in ((-3.15, 3.15, -L / 2 + .1, -7.2), (-3.2, -1.1, -7.2, -3.2), (1.1, 3.2, -7.2, -3.2), (-3.2, 3.2, -3.2, 3.6)): b.col((x0, y0, zd - .1), (x1, y1, zd), 'floor')
    for x0, x1, y0, y1 in ((-1.1, 1.1, -7.25, -7.2), (-1.1, 1.1, -3.2, -3.15), (-1.15, -1.1, -7.2, -3.2), (1.1, 1.15, -7.2, -3.2)): b.box((x0, y0, zd - .1), (x1, y1, zd + .42), PLATE, (.55, .53, .46), col=True)
    HR = [i / 14 for i in range(15)]; hp = lambda t, s, h: (lambda q: Vector((s * max(.02, q.x - .07), q.y, q.z + h)))(hull_p(t, 4)); rc = (.60, .58, .52)   # 手すり: 丸い管。右舷は渡し板の所で切れ、1区間は外へ折れている
    for s in (-1, 1):
        for i, (t0, t1) in enumerate(zip(HR, HR[1:])):
            y = -12 + 24 * (t0 + t1) / 2
            if s > 0 and -6.3 < y < -3.6: continue
            bent = s > 0 and i in (9, 10); lean = lambda t, h: Vector((s * .55 * h * math.sin(min(1, max(0, (t - HR[9]) / (HR[11] - HR[9]))) * math.pi), 0, -.25 * h * math.sin(min(1, max(0, (t - HR[9]) / (HR[11] - HR[9]))) * math.pi))) if bent else Vector()
            for h in (.50, .97): b.tube([hp(t0, s, h) + lean(t0, h), hp(t1, s, h) + lean(t1, h)], .020 if h < .9 else .026, rc, PLAIN, 3)
            b.tube([hp(t0, s, 0), hp(t0, s, .97) + lean(t0, .97)], .022, rc, PLAIN, 3)
            for h in (.5, .95): b.poly([hp(t0, s, h), hp(t1, s, h), hp(t1, s, h + .04), hp(t0, s, h + .04)], PLAIN, rc, 'f', 9, two=True)
            if i % 2 == 0: b.poly([hp(t0, s, 0), hp(t0, s, .97), hp(t0, s, .97) + Vector((0, .05, 0)), hp(t0, s, 0) + Vector((0, .05, 0))], PLAIN, rc, 'f', 9, two=True)
    for h in (.32, .64, .97): b.tube([hp(0, -1, h), hp(0, 1, h)], .022, rc, PLAIN, 3)
    # 船首の巻き上げ機、係留の柱、通風筒
    zb = top(8.2); [b.box((q - .06, 7.9, zb), (q + .06, 8.5, zb + .62), PLATE, (.22, .27, .24), 'e') for q in (-.55, .55)]; o = b.M; b.M = o @ Matrix.Translation((-.8, 8.2, zb + .42)) @ Matrix.Rotation(math.pi / 2, 4, 'Y'); b.cyl((0, 0, 0), .10, .10, 1.6, PLATE, (.24, .16, .11), 10); b.cyl((0, 0, .35), .22, .22, .9, CANVAS, (.40, .33, .22), 9, 'e'); [b.cyl((0, 0, q), .30, .30, .05, PLATE, (.22, .27, .24), 9) for q in (.32, 1.22)]; b.M = o
    for s in (-1, 1):
        for y in (6.2, 6.55): b.cyl((s * 1.35, y, top(y)), .08, .08, .38, PLATE, (.12, .13, .13), 6); b.cyl((s * 1.35, y, top(y) + .38), .105, .105, .04, PLATE, (.12, .13, .13), 6)
        b.tube([(s * 1.9, 1.2, zd), (s * 1.9, 1.2, zd + .85), (s * 1.9, 1.27, zd + 1.02), (s * 1.9, 1.42, zd + 1.08)], .14, (.62, .60, .54), PLATE, 6, 'e'); b.cyl((s * 1.9, 1.2, zd), .20, .20, .08, PLATE, (.35, .34, .30), 6)
    G0, G1 = Vector((3.05, -5.0, zd + .02)), Vector((11.6, -5.0, -1.35)); dG = (G1 - G0)   # 浜から甲板へ渡した板
    for k in range(26): t0, t1 = k / 26, (k + .93) / 26; p, q = G0 + dG * t0, G0 + dG * t1; b.poly([(p.x, -5.9, p.z), (q.x, -5.9, q.z), (q.x, -4.1, q.z), (p.x, -4.1, p.z)], RAW, (.95, .92, .88), 'd', 9, True, (.5, 0, 1), two=True); b.poly([(q.x, -5.9, q.z), (q.x, -4.1, q.z), (q.x, -4.1, q.z - .07), (q.x, -5.9, q.z - .07)], RAW, (.9, .88, .84), 'd', 9, True, out=(1, 0, 0))
    for y in (-5.82, -4.18):
        [b.poly([(G0.x, y + o, G0.z - .03), (G1.x, y + o, G1.z - .03), (G1.x, y + o, G1.z - .36), (G0.x, y + o, G0.z - .36)], RAW, tag='e', out=(0, o, 0)) for o in (-.07, .07)]; b.poly([(G0.x, y - .07, G0.z - .36), (G1.x, y - .07, G1.z - .36), (G1.x, y + .07, G1.z - .36), (G0.x, y + .07, G0.z - .36)], RAW, tag='e', out=(0, 0, -1))
        for k in range(5): p = G0 + dG * (.04 + k * .19); b.box((p.x - .045, y - .045, p.z - .3), (p.x + .045, y + .045, p.z + .95), RAW, tag='e')
        b.tube([G0 + dG * .04 + Vector((0, y + 5, .92)), G0 + dG * .80 + Vector((0, y + 5, .92))], .04, (.62, .55, .44), PLAIN, 6, 'e')
    b.ramp(tuple(G1), tuple(G0 - dG.normalized() * .1), 1.75)
    with b.at(0, -L / 2 + 2.6, zd):   # 操舵室
        mo, mi = (PLATE, (.72, .70, .64)), (PANEL, (.45, .40, .32)); w = [(1.0, 1.0, 1.0, .85, 'win', dict(nx=1, ny=1, broken=((0, 0),))), (2.4, 1.0, 1.0, .85, 'win', dict(nx=1, ny=1)), (3.8, 1.0, 1.0, .85, 'win', dict(nx=1, ny=1))]; b.wall((-2.4, 1.7), (2.4, 1.7), 0, 2.3, .1, mo, mi, w, True, (.3, .32, .3), 6); b.wall((2.4, -1.7), (-2.4, -1.7), 0, 2.3, .1, mo, mi, [], True, (.3, .32, .3), 6); b.wall((-2.4, -1.7), (-2.4, 1.7), 0, 2.3, .1, mo, mi, [G(1.0, .95, 1.95)], True, (.3, .32, .3), 6); b.wall((2.4, 1.7), (2.4, -1.7), 0, 2.3, .1, mo, mi, [G(2.4, .95, 1.95)], True, (.3, .32, .3), 6); b.box((-2.6, -1.9, 2.3), (2.6, 2.0, 2.4), PLATE, (.62, .60, .54), 'e', col=True); b.box((-1.6, 1.0, 0), (1.6, 1.55, .95), PANEL, (.30, .24, .17)); b.col((-1.6, 1.0, 0), (1.6, 1.55, .95), 'prop'); b.loot('tool', 0, 1.2, .95); b.cyl((1.2, -1.2, 2.4), .36, .32, 1.7, PLATE, (.42, .09, .06), 10, 'e'); b.cyl((1.2, -1.2, 3.72), .35, .345, .18, PLATE, (.62, .60, .54), 10); b.cyl((1.2, -1.2, 4.08), .36, .36, .05, PLATE, (.07, .06, .06), 10); wheel_extra(b)
        with b.at(-1, -1, 2.4, 0, 9): b.cyl((0, 0, 0), .06, .03, 4.2, PLAIN, (.6, .58, .52), 6, 'e'); b.box((-.7, -.02, 2.6), (.7, .02, 2.66), PLAIN, (.6, .58, .52), 'e')
    ar = lambda P: sum((((P[k] - P[0]).cross(P[k + 1] - P[0])).length for k in range(1, len(P) - 1)), 0) / 2; b.f = [f for f in b.f if not (tuple(f['c']) == (.3, .32, .3) and ar(f['P']) < .03)]   # 見えない細さの窓枠の側面は省く
    b.prop('crate', -1.3, -8.2, 10, zf); b.loot('food', -1.3, -8.2, zf + .47); b.prop('crate', -1.2, -6.8, -12, zf); b.prop('carton', .9, -9.6, 30, zf); b.loot('clothing', .9, -9.6, zf + .35); b.prop('drum', -1.4, 1.6, 0, zf); b.prop('drum2', -1.5, 2.4, 0, zf); b.loot('starter', -.6, .4, zf); b.loot('medical', .2, -10.6, zf); b.mark('note', 'manifest', 1.2, -8.4, zf); b.mark('shelter', 'hull', 0, -8, zf)
def wheel_extra(b):   # 操舵室の屋根と壁: 手すり、ひさし、探照灯、救命浮環、下を回る帯
    rc = (.60, .58, .52); C = [(-2.5, -1.8), (2.5, -1.8), (2.5, 1.9), (-2.5, 1.9), (-2.5, -1.8)]
    b.tube([(x, y, 3.0) for x, y in C], .022, rc, PLAIN, 3); [b.tube([(x, y, 2.4), (x, y, 3.0)], .02, rc, PLAIN, 3) for x, y in C[:4] + [(0, 1.9), (0, -1.8)]]
    b.poly([(-2.6, 2.0, 2.36), (2.6, 2.0, 2.36), (2.6, 2.42, 2.22), (-2.6, 2.42, 2.22)], PLATE, (.55, .53, .47), 'e', 9, two=True)
    b.cyl((-1.7, 1.5, 2.4), .05, .05, .32, PLATE, (.3, .3, .28), 7); b.tube([(-1.7, 1.36, 2.86), (-1.7, 1.62, 2.88)], .15, (.42, .41, .37), PLATE, 10); b.poly([(-1.7 + .14 * math.cos(a), 1.625, 2.88 + .14 * math.sin(a)) for a in np.linspace(0, 6.2832, 11)[:-1]], PLAIN, (.35, .38, .38), 'd', 9, out=(0, 1, 0))
    for y in (1.3,):   # 救命浮環: 右の壁
        P = [(2.47, y - .52 + .29 * math.cos(a), 1.35 + .29 * math.sin(a)) for a in np.linspace(0, 6.2832, 13)]
        for k in range(12): b.tube(P[k:k + 2], .062, (.62, .17, .05) if k % 3 else (.70, .68, .62), CANVAS, 4)
    for s in (-1, 1): b.box((s * 2.4 - .07, -1.75, 0), (s * 2.4 + .07, -1.62, 2.3), PLATE, (.5, .48, .43))
    b.box((-2.42, 1.74, .78), (2.42, 1.79, .86), PLATE, (.30, .13, .08))
def hullbox(b, q, s):
    c = sum(q, Vector()) / 4; x = ((q[1] - q[0]) + (q[2] - q[3])).normalized(); z = ((q[3] - q[0]) + (q[2] - q[1])); z = (z - x * z.dot(x)).normalized(); y = z.cross(x); m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = c; o = b.M; b.M = o @ m; a = max((q[1] - q[0]).length, (q[2] - q[3]).length); e = max((q[3] - q[0]).length, (q[2] - q[1]).length); b.col((-a / 2, -.07, -e / 2), (a / 2, .07, e / 2), 'wall'); b.M = o
def outhouse(b):
    mo = (BATTEN, RED); shell(b, -.75, .75, -.75, .75, {'S': [D(0, 1.0, col=(.30, .24, .16), open=True)]}, mo, (RAW, (1, 1, 1)), h=2.15, f=.18, th=.08, ceil=False); b.gable(-.75, .75, -.75, .75, 2.33, 30, CORR, (.35, .36, .36), over=.2, og=.2, th=.06, gut=False, wall=mo, wth=.08, inner=(RAW, (1, 1, 1))); b.box((-.7, .15, .18), (.7, .7, .62), RAW, col=True); b.cyl((0, .42, .62), .17, .17, .02, PLAIN, WHITE, 12); b.loot('home', .4, .4, .62); b.steps(0, -.79, 180, .18, 1.1, 1, land=.1)
def bridge(b):   # 川に渡す木の橋 14 x 4
    b.box((-7, -2, -.10), (7, 2, 0), RAW, tag='f')
    for k in range(56): x = -7 + k * .25; b.box((x + .01, -2 - .04 * (k % 3), -.09), (x + .24, 2 + .03 * (k % 4), 0), RAW, sub=9)
    for y in (-1.6, 0, 1.6): b.box((-7, y - .14, -.5), (7, y + .14, -.09), RAW, tag='e', sub=3.5)
    b.col((-7, -2, -.5), (7, 2, 0), 'floor')
    for x in (-3.2, 3.2):
        for y in (-1.6, 1.6): b.cyl((x, y, -4), .17, .15, 3.6, LOG, n=8, tag='e', cap=False)
        b.box((x - .13, -2, -.75), (x + .13, 2, -.5), RAW, tag='e')
    for y in (-1.95, 1.95):
        for x in np.linspace(-6.9, 6.9, 8): b.box((x - .06, y - .06, -.4), (x + .06, y + .06, 1.02), RAW)
        b.box((-7, y - .05, .92), (7, y + .05, 1.06), RAW, tag='e'); b.box((-7, y - .03, .48), (7, y + .03, .60), RAW); b.col((-7, y - .06, 0), (7, y + .06, 1.05))
def pier(b):   # 桟橋 3 x 22。+y が沖
    for k in range(76):
        if k in (31, 58, 59): continue
        y = k * .29; b.box((-1.5 - .05 * (k % 3), y + .01, -.07), (1.5 + .04 * (k % 4), y + .275, 0), RAW, sub=9)
    b.box((-1.5, 0, -.08), (1.5, 22, -.02), RAW, tag='f')
    for x in (-1.2, 1.2): b.box((x - .1, 0, -.34), (x + .1, 22, -.07), RAW, tag='e', sub=4)
    for y in np.arange(1, 22, 3.4):
        for x in (-1.45, 1.45): b.cyl((x, y, -5), .135, .115, 5.55, LOG, n=12, tag='e')
        b.box((-1.5, y - .09, -.55), (1.5, y + .09, -.34), RAW)
    b.col((-1.5, 0, -.35), (1.5, 22, 0), 'floor'); b.prop('crate', -.9, 14, 15, 0); b.loot('fishing', -.9, 14, .47); b.prop('drum2', .95, 20.6, 0, 0); b.infected('fisher', 0, 17, 0); pier_life(b)
    b.tube([(.8 + (.31 - t * .0035) * math.cos(t), 11.6 + (.31 - t * .0035) * math.sin(t), .025 + (t // 12.566) * .036 + .004 * math.sin(t * 3)) for t in np.linspace(0, 50, 190)], .019, (.40, .35, .24), CANVAS, 6)   # 巻いた綱
def pier_life(b):
    r = np.random.default_rng(61)
    for y in (3.2, 9.4, 15.8): b.cyl((-1.28, y, 0), .10, .085, .42, PLAIN, (.17, .125, .09), 12); b.cyl((-1.28, y, .42), .105, .10, .03, PLATE, (.24, .22, .20), 12); b.tube([(-1.28 + .115 * math.cos(t), y + .115 * math.sin(t), .14 + t * .0042) for t in np.linspace(0, 19, 60)], .014, (.44, .37, .24), CANVAS, 6); b.tube([(-1.18, y + .05, .20), (-1.0, y + .5, .03), (-.85, y + .9, .02), (-1.05, y + 1.3, .02)], .014, (.44, .37, .24), CANVAS, 6)
    def net(u, v): a, q = u * 2 - 1, v * 2 - 1; a, q = a * math.sqrt(1 - q * q / 2), q * math.sqrt(1 - a * a / 2); e = max(0, 1 - (a * a + q * q) ** 2) ** .7; rr = 1 + .12 * math.sin(math.atan2(q, a) * 4 + 1) + .07 * math.sin(math.atan2(q, a) * 7); return (.98 + a * .40 * rr, 6.3 + q * .72 * rr, .012 + e * (.11 + .055 * abs(math.sin(a * 5 + q * 2.2)) + .045 * abs(math.sin(q * 7 - a * 3)) + .03 * math.sin(a * 11 + q * 9)))
    b.grid(net, 20, 26, CANVAS, (.045, .055, .048))   # 畳んだ漁網: 暗い山の上に、網目のひもを斜めに渡す
    for k in range(30):
        for sg in (1, -1):
            c0 = -1 + k / 14.5; Q = [(t, c0 + sg * t) for t in np.linspace(0, 1, 21)]; Q = [q for q in Q if 0 <= q[1] <= 1]
            for (u0, v0), (u1, v1) in zip(Q, Q[1:]): p0, p1 = Vector(net(u0, v0)), Vector(net(u1, v1)); up = Vector((0, 0, .010)); w = (p1 - p0).cross(Vector((0, 0, 1))).normalized() * .0045; b.poly([p0 + up - w, p1 + up - w, p1 + up + w, p0 + up + w], CANVAS, (.17, .23, .19), 'd', 9, out=(0, 0, 1))
    for qx, qy in ((-.30, -.62), (-.36, -.44), (-.40, -.25), (.34, .50), (.38, .66)): b.grid(lambda u, v, qx=qx, qy=qy: (.98 + qx + .042 * math.cos(u * 6.283) * math.sin(v * math.pi), 6.3 + qy + .062 * math.sin(u * 6.283) * math.sin(v * math.pi), .045 - .042 * math.cos(v * math.pi)), 10, 7, PLAIN, (.20, .085, .035))   # くすんだ浮き
    b.box((.35, 12.95, .06), (1.05, 13.4, .10), RAW); [b.box((.35 + k * .001, y, .10), (1.05, y + .02, .34), RAW) for k, y in ((0, 12.95), (1, 13.38))]; [b.box((x, 12.97, .10), (x + .02, 13.38, .34), RAW) for x in (.35, 1.03)]; b.box((.33, 12.93, 0), (1.07, 13.42, .06), RAW); b.tools(0, 0, -99, 0) if 0 else None; b.lantern(-.95, 10.6, 0); b.mug(-.6, 14.2, .47, 30); b.litter(-1.2, 1.2, 2, 20, .002, 14, 62, 'wwtc')
    for k in range(76):
        if k in (31, 58, 59): continue
        for x in (-1.2, 1.2): b.box((x - .011, k * .29 + .13, 0), (x + .011, k * .29 + .152, .006), PLATE, (.20, .11, .07), sub=9)
def rack(b):   # 魚を干す棚 3.4 x 8
    for y in np.arange(-4, 4.1, 2.0):
        for s in (-1, 1):
            with b.at(s * 1.0, y, 1.45, 0, 0, -s * 34): b.cyl((0, 0, -1.75), .05, .04, 3.5, LOG, n=6, cap=False)
        b.cyl((-1.3, y, 1.0), .04, .04, 2.6, LOG, n=6, axis='x')
    g = np.random.default_rng(4)
    for x, z in ((0, 2.84), (-.6, 2.05), (.6, 2.05), (-1.27, 1.05), (1.27, 1.05)):
        b.cyl((x, -4.3, z), .04, .035, 8.6, LOG, n=6, axis='y')
        for y in np.arange(-4, 4, .2):
            if g.uniform() < .62: h = g.uniform(.38, .55); a = g.uniform(-.05, .05); b.poly([(x + .06, y - .02, z), (x + .06 + a, y + .05, z - h * .3), (x + .06 + a, y + .02, z - h), (x + .06, y - .07, z - h * .4)], CANVAS, (.52, .43, .28), two=True, sub=9)
    b.box((-1, -4, 1.0), (1, 4, 2.7), CANVAS, (.40, .34, .24), 'f', skip='zZ'); b.col((-1.3, -4.2, 0), (1.3, 4.2, 2.6), 'prop'); b.loot('fish', 1.3, 0, 0)
def pole(b): b.cyl((0, 0, -1), .13, .09, 8.4, LOG, (.85, .82, .78), 8, 'e'); b.box((-.85, -.05, 6.75), (.85, .05, .10 + 6.75), RAW, tag='e'); [b.cyl((x, 0, 6.85), .045, .03, .16, PLAIN, (.35, .22, .15), 6) for x in (-.75, 0, .75)]; b.col((-.12, -.12, 0), (.12, .12, 7))
def fence(b):   # 金網 1 枚 = 3m。網は別材質
    for x in (-1.5,): b.cyl((x, 0, -.8), .035, .035, 3.0, PLAIN, (.45, .46, .46), 7)
    for z in (.08, 2.12): b.cyl((-1.5, 0, z), .02, .02, 3.0, PLAIN, (.45, .46, .46), 5, axis='x', cap=False)
    b.col((-1.5, -.05, -.5), (1.5, .05, 2.2), 'fence'); b.mark('wire', 'wire', 0, 0, 0)
def gate(b): # 検疫所の門。壁と監視台
    for x in (-4.2, 4.2): b.box((x - .3, -.3, -1), (x + .3, .3, 3.4), CONC, tag='e', col=True)
    with b.at(-3.9, 0, 1.05, 0, 0, -38): b.box((0, -.05, -.05), (7.2, .05, .06), PLAIN, WHITE, 'e'); [b.box((k * 1.2 + .3, -.055, -.055), (k * 1.2 + .8, .055, .065), PLAIN, RED) for k in range(6)]
    b.box((-4.5, -.06, 3.4), (4.5, .06, 4.1), PLATE, (.62, .58, .30), 'e'); b.box((-1.2, -.075, 3.52), (1.2, -.06, 3.98), PLAIN, BLACK)
def van(b):   # 乗り捨てられた古い配達用の箱形バン。この作品のために起こした形
    c = (.30, .38, .36); dk = (.05, .05, .055); W, L = .86, 4.5
    P = [(-2.22, .42), (-2.25, .78), (-2.18, 1.02), (-1.52, 1.16), (-1.02, 1.80), (-.82, 1.92), (2.10, 1.98), (2.24, 1.86), (2.27, .42)]; tw = lambda z: W - max(0, z - 1.0) * .10
    for (y0, z0), (y1, z1) in zip(P, P[1:]): b.poly([(-tw(z0), y0, z0), (tw(z0), y0, z0), (tw(z1), y1, z1), (-tw(z1), y1, z1)], PLATE, c, 'e', 1.4, uvs=[(0, (y0 + z0) / 4), (.42, (y0 + z0) / 4), (.42, (y1 + z1) / 4), (0, (y1 + z1) / 4)], out=(0, (y0 + y1) / 2 * (.4 if z0 < 1.8 else 0), 1 if z1 > 1.1 and y1 > -1.6 else .1))
    b.poly([(-W, -2.22, .42), (W, -2.22, .42), (W, 2.27, .42), (-W, 2.27, .42)], PLATE, dk, 'e', 9, out=(0, 0, -1))
    for s in (-1, 1):
        lo = [(-2.22, .42), (-2.25, .78), (-2.18, 1.02), (2.255, 1.02), (2.27, .42)]; hi = [(-2.18, 1.02), (-1.52, 1.16), (-1.02, 1.80), (-.82, 1.92), (2.10, 1.98), (2.24, 1.86), (2.255, 1.02)]
        for Q in (lo, hi): m = (sum(q[0] for q in Q) / len(Q), sum(q[1] for q in Q) / len(Q)); [b.poly([(s * tw(m[1]), *m), (s * tw(p[1]), *p), (s * tw(q[1]), *q)], PLATE, c, 'e', 9, out=(s, 0, .1), uvs=[(k[0] / 4 + .5, k[1] / 4) for k in (m, p, q)]) for p, q in zip(Q, Q[1:] + Q[:1])]
        x = s * (tw(1.45) + .006); b.poly([(s * (tw(1.2) + .008), -1.38, 1.20), (s * (tw(1.2) + .008), -.62, 1.20), (s * (tw(1.74) + .008), -.62, 1.74), (s * (tw(1.74) + .008), -.97, 1.74)], PLAIN, (.035, .045, .05), 'e', 9, out=(s, 0, 0))
        for y in (-1.45, -.55, .85, 2.0): b.box((s * W - .012, y - .008, .50), (s * W + .006, y + .008, 1.12), PLAIN, dk)
        b.box((s * (W + .012) - .012, -.72, 1.02), (s * (W + .012) + .012, -.60, 1.05), PLATE, (.4, .4, .38)); b.box((s * (W + .004) - .01, -2.1, .60), (s * (W + .004) + .014, 2.2, .66), PLAIN, dk); b.box((s * (W + .12) - .06, -1.30, 1.22), (s * (W + .12) + .06, -1.26, 1.38), PLAIN, dk); b.box((s * (tw(1.3) - .02), -1.29, 1.27), (s * (W + .08), -1.27, 1.29), PLAIN, dk)
        for y, fl in ((-1.42, 0), (1.42, .05 if s > 0 else 0)):
            arch = [(y + .42 * math.cos(t), .36 + .42 * math.sin(t)) for t in np.linspace(-.12, math.pi + .12, 10)]; b.poly([(s * (W + .007), *q) for q in arch], PLAIN, (.02, .02, .022), 'e', 9, out=(s, 0, 0))
            with b.at(s * .80, y, .32 - fl, 0): b.cyl((-.09, 0, 0), .32, .32, .20 if s > 0 else .20, PLAIN, (.045, .045, .048), 14, 'e', axis='x'); b.poly([(s * .115, .32 * math.cos(k * .4488), .32 * math.sin(k * .4488)) for k in range(14)], PLAIN, (.045, .045, .048), 'e', 9, out=(s, 0, 0)); b.poly([(s * .122, .19 * math.cos(k * .6283), .19 * math.sin(k * .6283)) for k in range(10)], PLATE, (.42, .42, .40), 'e', 9, out=(s, 0, 0))
        b.box((s * .62 - .12, -2.285, .74), (s * .62 + .12, -2.23, .93), PLAIN, (.70, .70, .62)); b.box((s * .74 - .07, 2.25, .80), (s * .74 + .07, 2.29, 1.05), PLAIN, (.30, .04, .03))
    b.poly([(-.74, -1.50, 1.20), (.74, -1.50, 1.20), (.70, -1.075, 1.745), (-.70, -1.075, 1.745)], PLAIN, (.035, .045, .05), 'e', 9, out=(0, -1, .6)); [b.box((q - .30, 2.262 - .02, 1.30), (q + .30, 2.262 + .012, 1.68), PLAIN, (.035, .045, .05)) for q in (-.40, .40)]; b.box((-.012, 2.25, .5), (.012, 2.285, 1.85), PLAIN, dk)
    b.box((-.46, -2.28, .74), (.46, -2.235, .92), PLAIN, dk); [b.box((-.44, -2.292, .765 + k * .035), (.44, -2.27, .78 + k * .035), PLATE, (.4, .4, .38)) for k in range(4)]; b.box((-.92, -2.36, .44), (.92, -2.22, .58), PLATE, (.32, .32, .30), 'e'); b.box((-.92, 2.24, .44), (.92, 2.36, .58), PLATE, (.32, .32, .30), 'e'); b.box((-.24, -2.372, .455), (.24, -2.36, .565), PLAIN, WHITE)
    b.col((-.88, -2.3, 0), (.88, 2.3, 1.15), 'prop'); b.col((-.80, -1.1, 1.15), (.80, 2.2, 1.95), 'prop'); b.loot('tool', 1.25, 1.2, 0); b.loot('fuel', -1.25, 2.0, 0)
def flotsam(b, seed=0):   # 船から流れ着いた板・浮き・綱・布・救命浮き輪
    r = np.random.default_rng(80 + seed)
    for k in range(11):
        with b.at(r.uniform(-1.7, 1.7), r.uniform(-1.3, 1.3), r.uniform(.03, .10), r.uniform(-28, 28) + 90 * (k % 4 == 0), 0, r.uniform(-7, 7)): L = r.uniform(.5, 1.35); b.box((-L, -.09, -.02), (L, .09, .025), RAW, (.95, .93, .9) if k % 3 else (.50, .62, .66)); b.box((L * .8 - .012, -.05, .025), (L * .8 + .012, -.03, .045), PLAIN, BLACK)
    for k in range(5): x, y = r.uniform(-1.6, 1.6), r.uniform(-1.4, 1.4); b.grid(lambda u, v, x=x, y=y, q=r.uniform(.10, .16): (x + q * math.cos(u * 6.283) * math.sin(v * math.pi), y + q * math.sin(u * 6.283) * math.sin(v * math.pi), q * .85 - q * math.cos(v * math.pi)), 10, 7, PLAIN, [(.62, .20, .06), (.60, .56, .44), (.12, .20, .24)][k % 3])
    a, q = r.uniform(0, 6), (.9, -.7); b.grid(lambda u, v: (q[0] + math.cos(u * 6.283) * (.29 + .065 * math.cos(v * 6.283)), q[1] + math.sin(u * 6.283) * (.29 + .065 * math.cos(v * 6.283)), .07 - .065 * math.sin(v * 6.283) + .05 * math.cos(u * 6.283)), 20, 8, CANVAS, (.66, .22, .07))
    b.tube([(-1.3 + .42 * math.cos(t) * (1 - t * .03), .5 + .34 * math.sin(t) * (1 - t * .03), .03 + t * .006) for t in np.linspace(0, 17, 46)], .018, (.46, .38, .24), CANVAS, 5); b.grid(lambda u, v: (-.3 + (u - .5) * 1.7, -.2 + (v - .5) * 1.1 + .1 * math.sin(u * 5), .05 + .09 * abs(math.sin(u * 7 + v * 3)) * math.sin(v * 3.1) + .05 * math.sin(u * 3.14)), 14, 9, CANVAS, (.34, .36, .30), 1, True)
def flotsam_b(b): flotsam(b, 1)
def signpost(b): b.box((-.05, -.05, -.6), (.05, .05, 2.3), RAW, tag='e', col=True); [b.poly([(-.1, -.065, z), (.95, -.065, z), (1.12, -.065, z + .12), (.95, -.065, z + .24), (-.1, -.065, z + .24)], RAW, (1.3, 1.25, 1.15), 'e', 9, True, two=True) if k % 2 == 0 else b.poly([(.1, .065, z), (-.95, .065, z), (-1.12, .065, z + .12), (-.95, .065, z + .24), (.1, .065, z + .24)], RAW, (1.3, 1.25, 1.15), 'e', 9, True, two=True) for k, z in enumerate((1.95, 1.62))]; b.mark('sign', 'sign', 0, 0, 1.8)
def woodpile(b): logs(b, 0, 0, 0, 0, 5.0, 4, .21); [b.cyl((x, y, -.5), .06, .05, 2.0, LOG, n=6) for x in (-1.35, 1.35) for y in (-1.7, 1.7)]; b.loot('wood', 1.6, 0, 0)
def pump(b):   # 手押しポンプ。石を敷いた台、鋳物の胴、長い柄、受けの桶
    iron, dk = (.105, .15, .13), (.075, .072, .07); b.box((-.75, -.65, -.5), (.75, .85, .08), CONC, (.95, .95, .92), 'e', col=True); b.box((-.80, -.70, -.5), (.80, .90, .035), STONE, tag='e', skip='z')
    b.cyl((0, 0, .08), .16, .14, .05, PLAIN, iron, 14); b.cyl((0, 0, .13), .065, .06, .52, PLAIN, iron, 12, 'e'); b.cyl((0, 0, .62), .095, .095, .05, PLAIN, iron, 14); b.cyl((0, 0, .67), .088, .098, .34, PLAIN, iron, 14, 'e'); b.cyl((0, 0, 1.01), .118, .118, .035, PLAIN, iron, 14); b.cyl((0, 0, 1.045), .10, .035, .07, PLAIN, iron, 14); [b.cyl((.10 * math.cos(q), .10 * math.sin(q), 1.03), .012, .012, .025, PLAIN, dk, 6) for q in np.linspace(0, 6.2832, 7)[:-1]]
    b.tube([(0, .06, .90), (0, .17, .92), (0, .27, .90), (0, .315, .83), (0, .32, .77)], .034, iron, PLAIN, 9); b.cyl((0, .32, .755), .043, .043, .022, PLAIN, dk, 10)   # 吐き口
    b.box((-.018, -.10, 1.0), (.018, -.055, 1.30), PLAIN, iron); b.tube([(0, 0, 1.10), (0, -.005, 1.31)], .010, (.42, .42, .40), PLAIN, 6); b.tube([(0, .03, 1.315), (0, -.08, 1.30), (0, -.28, 1.20), (0, -.46, 1.02), (0, -.56, .80), (0, -.585, .70)], .017, iron, PLAIN, 7, 'e'); b.tube([(0, -.585, .72), (0, -.60, .60)], .024, (.30, .20, .12), PLAIN, 8)   # 柄
    with b.at(.03, .33, .08):   # 桶: たがの付いた木の桶。水が少し残る
        n = 14; R = lambda k, r, z: (r * math.cos(6.2832 * k / n), r * math.sin(6.2832 * k / n), z)
        for k in range(n): o = R(k + .5, 1, 0); b.poly([R(k, .145, 0), R(k + 1, .145, 0), R(k + 1, .178, .29), R(k, .178, .29)], RAW, (1, .95, .85), 'd', 9, True, o); b.poly([R(k, .130, .01), R(k + 1, .130, .01), R(k + 1, .162, .29), R(k, .162, .29)], RAW, (.7, .66, .6), 'd', 9, True, tuple(-q for q in o)); b.poly([R(k, .162, .29), R(k + 1, .162, .29), R(k + 1, .178, .29), R(k, .178, .29)], RAW, (1, .95, .85), 'd', 9, out=(0, 0, 1)); [b.poly([R(k, r + .003, z), R(k + 1, r + .003, z), R(k + 1, r + .007, z + .028), R(k, r + .007, z + .028)], PLAIN, dk, 'd', 9, out=o) for r, z in ((.150, .05), (.171, .22))]
        b.poly([R(k, .152, .19) for k in range(n)], PLAIN, (.035, .045, .045), 'd', 9, out=(0, 0, 1)); b.tube([(-.178, 0, .27), (-.17, .05, .10), (-.12, .14, .02)], .006, dk, PLAIN, 5)
    b.poly([(-.42, .10, .084), (.42, .10, .084), (.46, .80, .084), (-.40, .80, .084)], CONC, (.45, .46, .44), 'd', 9, out=(0, 0, 1)); b.col((-.14, -.14, .08), (.14, .14, 1.15), 'prop'); b.mark('water', 'well', 0, .45, .1)
def noticeboard(b):   # 検問所の伝言板。貼られた紙はどれも読めないほど濡れて乾いた跡
    r = np.random.default_rng(77)
    for x in (-.78, .78): b.box((x - .045, -.045, -.6), (x + .045, .045, 2.12), RAW, tag='e', col=True)
    b.box((-.735, -.018, .92), (.735, .018, 1.92), PANEL, (.34, .36, .30), 'e'); b.col((-.735, -.03, .9), (.735, .03, 1.95)); [b.box((-.78, -.032, z), (.78, -.016, z + .05), RAW) for z in (.90, 1.89)]; b.box((-.95, -.20, 2.12), (.95, .16, 2.15), CORR, (.36, .37, .36), 'e')
    for k in range(13): x, z = r.uniform(-.62, .62), r.uniform(1.02, 1.80); w, h = r.uniform(.07, .11), r.uniform(.09, .14); (b.paper(x, -.020 - k * .0009, z, 'wall', r.uniform(-9, 9), w, h, int(k), (.60, .57, .47) if k % 3 else (.52, .56, .54)) if abs(x - .05) > w + .13 or abs(z - 1.45) > h + .16 else None)
def note_table(b): b.paper(0, 0, .002, 'table', 0, .105, .148, 5)
def note_wall(b): b.box((-.13, .001, -.175), (.13, .012, .175), RAW, (.9, .85, .8)); b.paper(0, -.0015, 0, 'wall', 0, .105, .148, 6)
def door_broken(b):   # 破られた扉。蝶番の側に残った板。原点は扉と同じ
    w, h, t = .962, 2.037, .021; c = (1, 1, 1); iron = (.10, .10, .11); r = np.random.default_rng(12); n = 7; Z = [2.03, 2.0, 1.62, .98, .55, .34, 0]
    def plank(x0, x1, z0, z1, jag0=False, jag1=True):
        m = 5; X = [x0 + (x1 - x0) * k / m for k in range(m + 1)]; hi = [z1 - (r.uniform(0, .24) if jag1 else 0) for _ in X]; lo = [z0 + (r.uniform(0, .20) if jag0 else 0) for _ in X]
        for k in range(m):
            for y in (-1, 1): b.poly([(X[k], y * t, lo[k]), (X[k + 1], y * t, lo[k + 1]), (X[k + 1], y * t, hi[k + 1]), (X[k], y * t, hi[k])], PANEL, c, 'd', 9, out=(0, y, 0))
            b.poly([(X[k], -t, hi[k]), (X[k + 1], -t, hi[k + 1]), (X[k + 1], t, hi[k + 1]), (X[k], t, hi[k])], RAW, (1.0, .86, .66), 'd', 9, out=(0, 0, 1)); b.poly([(X[k], -t, lo[k]), (X[k + 1], -t, lo[k + 1]), (X[k + 1], t, lo[k + 1]), (X[k], t, lo[k])], RAW, (1.0, .86, .66), 'd', 9, out=(0, 0, -1))
        for x, z2, z3 in ((x0, lo[0], hi[0]), (x1, lo[-1], hi[-1])): b.poly([(x, -t, z2), (x, t, z2), (x, t, z3), (x, -t, z3)], PANEL, c, 'd', 9, out=(x - (x0 + x1) / 2, 0, 0))
    with b.at(0, 0, .02, 0, 0, 5):   # 上の蝶番が外れ、下がって傾く
        for k in range(n - 1): plank(w * k / n + .002, w * (k + 1) / n - .002, 0, Z[k])
        for y in (-1, 1):
            for z, x1 in ((.20, .70), (.98, .44), (1.84, .22)): b.box((.03, y * t, z), (x1, y * (t + .022), z + .12), PLAIN, c); b.poly([(x1, y * t, z), (x1 + .10, y * (t + .012), z + .03), (x1 + .02, y * (t + .022), z + .12)], RAW, (1.0, .86, .66), two=True)
        b.box((-.01, t + .022, .238), (.46, t + .028, .282), PLATE, iron); b.cyl((-.004, t + .022, .205), .011, .011, .11, PLATE, iron, 7)
    with b.at(.10, t + .012, 1.70, 0, 4, 38): b.box((-.02, 0, -.022), (.34, .006, .022), PLATE, iron)   # 外れてぶら下がる帯金
def door_debris(b):   # 床に散った板と木くず。+y の側へ飛ぶ
    c = (1, 1, 1); r = np.random.default_rng(19)
    for x, y, a, L, w, tilt in ((.78, .62, 24, .92, .13, 0), (.42, 1.02, 8, .66, .13, 0), (.98, 1.12, -41, .58, .13, 3), (.30, .42, 71, .36, .12, 2), (.62, 1.48, 33, .44, .12, 0), (1.12, .36, -12, .27, .12, 0)):
        with b.at(x, y, .022 + tilt * .006, a, 0, tilt):
            b.box((-L / 2, -w / 2, -.021), (L / 2, w / 2, .021), PANEL, c, skip='xX')
            for s in (-1, 1):
                A = [Vector((s * L / 2, y1, z1)) for y1, z1 in ((-w / 2, -.021), (w / 2, -.021), (w / 2, .021), (-w / 2, .021))]; tip = Vector((s * (L / 2 + r.uniform(.03, .12)), r.uniform(-w / 3, w / 3), 0)); mid = Vector((s * L / 2, 0, 0))
                for p, q in zip(A, A[1:] + A[:1]): b.poly([p, q, tip], RAW, (1.0, .86, .66), 'd', 9, out=(p + q) / 2 - mid)
    for k in range(26):
        x, y, a, L = r.uniform(.05, 1.15), r.uniform(.12, 1.5), r.uniform(0, 180), r.uniform(.04, .16)
        with b.at(x, y, .004, a): b.poly([(-L / 2, -.006, 0), (L / 2, -.002, .006), (L / 2 * .8, .008, .003)], RAW, (1.0, .86, .66), out=(0, 0, 1))
def boat(b): rowboat(b, 0, 0, 0, 0, 4.4, (.62, .64, .60)); b.loot('fishing', 0, .5, .15)
def watchtower(b):   # 検疫隊の見張り台。はしごの代わりに急な階段
    z = 4.2; w = 1.5
    for x in (-w, w):
        for y in (-w, w): b.box((x - .08, y - .08, -1), (x + .08, y + .08, z + 2.4), RAW, tag='e', col=True)
        for a in (30, -30):
            with b.at(x, 0, z / 2, 0, a): b.box((-.04, -.05, -2.3), (.04, .05, 2.3), RAW)
    b.box((-w - .15, -w - .15, z - .14), (w + .15, w + .15, z), RAW, tag='e'); b.col((-w - .15, -w - .15, z - .14), (w + .15, w + .15, z), 'floor'); b.box((-w - .3, -w - .3, z + 2.4), (w + .3, w + .3, z + 2.5), CORR, (.3, .33, .28), 'e', col=True)
    for a, b0 in ((0, 0), (90, 0), (180, 0), (270, 1)):
        with b.at(0, 0, 0, a):
            if b0: b.box((-w, w - .03, z), (-.55, w + .03, z + 1.0), RAW, tag='e', col=True); continue
            b.box((-w, w - .03, z), (w, w + .03, z + 1.0), RAW, tag='e', col=True)
    N = 20; L = 4.4
    for k in range(N): t = k / N; b.box((w + .1 + L * t, -.45 - .15, z - z * t - .06), (w + .1 + L * (t + 1 / N) + .05, .45 + .15, z - z * t - .02), RAW)
    [b.poly([(w + .1, y, z), (w + .1 + L, y, 0), (w + .1 + L, y, -.35), (w + .1, y, z - .3)], RAW, two=True, tag='e') for y in (-.62, .62)]; b.ramp((w + .1 + L, 0, -.02), (w + .08, 0, z - .01), 1.2); b.loot('military', -.8, .8, z); b.infected('soldier', 0, 0, z)
def door(b, kind):   # 標準 0.962 x 2.037。原点は蝶番側の下
    w, h, t = .962, 2.037, .021; c = (1, 1, 1); iron = (.10, .10, .11)
    def pane(x0, x1, z0, z1): b.glass.append([Vector(p) for p in ((x0, 0, z0), (x1, 0, z0), (x1, 0, z1), (x0, 0, z1))])
    if kind == 'plank' or kind == 'glazed':
        g0 = 1.22 if kind == 'glazed' else 9; n = 7
        for k in range(n):
            x0, x1 = w * k / n + .002, w * (k + 1) / n - .002; mid = kind == 'glazed' and 1 <= k < n - 1; b.box((x0, -t, 0), (x1, t, g0 if mid else h), PANEL, c, skip='Z' if not mid else '')
            if mid: b.box((x0, -t, 1.86), (x1, t, h), PANEL, c)
        for y in (-1, 1):
            zs = (.20, .98, 1.88) if y > 0 else (.24, 1.02)
            for z in zs: b.box((.03, y * t, z), (w - .03, y * (t + .022), z + .12), PLAIN, c)
        with b.at(w / 2, -(t + .011), .66, 0, 0, 52): b.box((-.50, -.011, -.055), (.50, .011, .055), PLAIN, c)
        if kind == 'glazed':
            x0, x1 = w / n, w * (n - 1) / n; pane(x0, x1, g0, 1.86); [b.box((a - .018, -t - .012, g0), (a + .018, t + .012, 1.86), PLAIN, c) for a in (x0 + .018, w / 2, x1 - .018)]; [b.box((x0, -t - .012, z - .018), (x1, t + .012, z + .018), PLAIN, c) for z in (g0 + .018, (g0 + 1.86) / 2, 1.842)]
    else:
        b.box((0, -.012, 0), (w, .012, h), PLAIN, c); [b.box((a, -t, 0), (a + .11, t, h), PLAIN, c) for a in (0, w - .11)]; [b.box((.11, -t, z), (w - .11, t, z + d), PLAIN, c) for z, d in ((0, .2), (.92, .14), (h - .12, .12))]; b.box((w / 2 - .05, -t, .2), (w / 2 + .05, t, h - .12), PLAIN, c)
        for y in (-1, 1):
            for x0, x1 in ((.15, w / 2 - .09), (w / 2 + .09, w - .15)): [b.box((x0, y * .012, z0), (x1, y * .018, z1), PLAIN, c) for z0, z1 in ((.25, .87), (1.11, h - .17))]
    for z in (.26, 1.72):
        e = t + (.022 if kind != 'panel' else 0)
        if kind != 'panel': b.box((-.01, e, z - .022), (.46, e + .006, z + .022), PLATE, iron); b.poly([(.46, e + .006, z - .022), (.53, e + .004, z), (.46, e + .006, z + .022)], PLATE, iron, out=(0, 1, 0)); [b.box((q - .008, e + .006, z - .008), (q + .008, e + .011, z + .008), PLAIN, iron) for q in (.05, .20, .36)]
        b.cyl((-.004, e, z - .055), .011, .011, .11, PLATE, iron, 7)
    x = w - .075
    for y in (-1, 1): b.box((x - .022, y * t, .93), (x + .022, y * (t + .028), 1.13), PLATE, (.24, .22, .18)); b.tube([(x, y * (t + .02), 1.06), (x, y * (t + .062), 1.06), (x - .11, y * (t + .066), 1.055)], .009, (.42, .38, .30), PLATE, 7)
def door_plank(b): door(b, 'plank')
def door_glazed(b): door(b, 'glazed')
def door_panel(b): door(b, 'panel')
# 広げる倍率（横だけ）。体の幅 0.6m の主人公が、どの部屋でもすれ違えて向きを変えられる広さにする
WIDER = dict(cottage_a=1.22, cottage_a2=1.22, cottage_a3=1.22, cottage_b=1.22, cottage_b2=1.22, cabin=1.30, clinic=1.16, store=1.10, boathouse=1.14, lighthouse=1.34, tent=1.12, outhouse=1.15, sawmill=1.06)
ALL = [door_plank, door_glazed, door_panel, door_broken, door_debris, pump, noticeboard, note_table, note_wall, cottage_a, cottage_a2, cottage_a3, cottage_b, cottage_b2, boathouse, store, clinic, sawmill, cabin, lighthouse, tent, wreck, outhouse, bridge, pier, rack, pole, fence, gate, signpost, woodpile, boat, watchtower, van, flotsam, flotsam_b]
if __name__ == '__main__':
    want = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    for f in ALL:
        if want and f.__name__ not in want: continue
        b = Bld(f.__name__, WIDER.get(f.__name__, 1.)); f(b); b.f = [q for q in b.f if q['tag'] != 'x']; b.build(); rp = PREV / 'checks'; rp.mkdir(parents=True, exist_ok=True); json.dump(b.report, open(rp / f'{b.name}.json', 'w'), default=float)
