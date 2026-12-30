"""できあがりの中で、元の背景の雑音がどこまで大きくなっているかを計算する（背景 + 音量調整で上げた量）。
-52dBFS より大きく、しかも一番大きい音との差が 38dB 未満なら、無音の中で雑音が聞こえる可能性がある。"""
import json, collections, numpy as np
from build import ROOT, ID, hp
from build2 import ground, raw, rms10, CONT
from audit import read
D = lambda v: 20*np.log10(max(v, 1e-7))
def run():
    out = []
    for r in json.loads((ROOT/"SourceAssets/audio/built.json").read_text()):
        if r["name"].startswith(("bed_","amb_","ui_page")): continue
        m = read(ROOT/r["file"]); top = D(rms10(m).max()); worst = None
        for n in r["source"].split("+"):
            if n not in ID or n in CONT: continue
            pk, fl = ground(n, 150); e = D(rms10(hp(raw(n), 150)).max()); snr = e-D(fl); lift = top-e
            v = (round(D(fl)+lift), round(snr), round(lift), n)
            if worst is None or v[0] > worst[0]: worst = v
        if worst: out.append((r["file"].split("/")[-1], r["name"], r["file"].split("/")[3], *worst))
    return out
if __name__ == "__main__":
    o = run(); bad = [x for x in o if x[3] > -52 and x[4] < 38]; g = collections.defaultdict(list)
    for x in bad: g[x[1]].append(x[3:6])
    print(len(o), "個中", len(bad)); [print(k, [f"背景{a} 差{b} 上げ{c}" for a, b, c in v]) for k, v in g.items()]
