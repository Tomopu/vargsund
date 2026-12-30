"""銃の見本（ゲームには入れない）。銃どうしの音量差は catalog と同じ値で混ぜる。使い方: arms_mix.py"""
import json, numpy as np
from build import ROOT, wav
from measure import load, SR
from arms import GUN, GAP
from publish_arms import ARMS
rows = json.loads((ROOT/"SourceAssets/audio/built.json").read_text()); by = {}
for r in rows: by.setdefault(r["name"], []).append(ROOT/r["file"])
def L(n, k=0): p = by[n][k % len(by[n])]; x = load(p)*(1 if p.suffix == ".ogg" else 2**.5); return x*ARMS[n][1]
def lay(ev, sec):
    y = np.zeros((int(sec*SR), 2))
    for t, x in ev: i = int(t*SR); x = x[:len(y)-i]; y[i:i+len(x)] += x
    return y
def burst(g, n, t0, seed=3):
    """ゲームと同じ鳴らし方: 1発ごとに _auto、最後の発砲から 間隔×1.5 後に _tail"""
    r = np.random.default_rng(seed); ev, last = [], -1
    for i in range(n):
        k = int(r.integers(len(by[f"wpn_{g}_auto"]))); k = k+1 if k == last else k; last = k; ev.append((t0+i*GAP[g], L(f"wpn_{g}_auto", k)))
    return ev+[(t0+(n-1)*GAP[g]+GAP[g]*1.5, L(f"wpn_{g}_tail", last))]
def main():
    R = {}; ev = []; t = .1
    for g in GUN: ev.append((t, L(f"wpn_{g}_shot"))); t += 3.2
    R["mix_arms_all"] = lay(ev, t+.6)
    ev = [(.1, L("wpn_pistol9_shot",0)), (.75, L("wpn_pistol9_shot",1)), (1.3, L("wpn_pistol9_shot",4))]
    ev += [(4.0, L("wpn_rifle308_shot",0)), (4.65, L("wpn_rifle308_bolt_open",0)), (5.15, L("wpn_rifle308_bolt_close",0)), (6.9, L("wpn_rifle308_shot",1))]+burst("assault_ak", 4, 10.4)+burst("assault_ak", 9, 11.9, 5)
    R["mix_arms_scene"] = lay(ev, 17)
    for g in GAP: R[f"mix_arms_burst_{g}"] = lay(burst(g, 5, .1)+burst(g, 12, 3., 8), 3.+12*GAP[g]+4)
    R["mix_arms_far"] = lay([(.1+j*19+k*6, L(f"wpn_far_{f}_{s}", 0)) for j, f in enumerate(("pistol","rifle","shotgun")) for k, s in enumerate((100,300,800))], 57)
    for k, y in R.items():
        pk = 20*np.log10(np.abs(y).max()); y = y*10**(min(0, -1.5-pk)/20); y[-int(.3*SR):] *= np.linspace(1,0,int(.3*SR))[:,None]; wav(ROOT/f"Preview/audio/mix/{k}.wav", y); print(k, round(len(y)/SR,1), "秒 重ねた最大", round(pk,1), "dB")
if __name__ == "__main__": main()
