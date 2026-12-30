"""全部の音の傷を調べる。再生はしない。使い方: audit.py [出力.json]
a 雑音の段差: 6〜15kHz の一様な雑音が 80ms 以内に 12dB 以上増減し、その後（前）200ms 以上ほぼ同じ大きさで続く。
  一番大きい音より 24dB 以上小さい所（背景）だけを見る。布のこすれや声そのものの強弱は数えない
b 波形の飛び: まわり 3ms の動きの 10 倍を超える 1 点だけの段差
c 途切れ: 鳴っている途中の 3ms 以上の完全な無音
d 水っぽさ: 続く雑音の中で、細かい帯域が消えたり出たりする割合
e 終わり方: 最大から 12dB 以内の大きさから、60ms 未満で終わる（0.25秒より長い音だけ）
n 背景の雑音: floor.py の計算で、背景が -52dBFS より大きく、最大との差が 38dB 未満"""
import json, sys, wave, collections, numpy as np
from scipy import signal
from build import ROOT
from measure import load, SR
def read(p):
    if p.suffix == ".wav":
        with wave.open(str(p)) as w: x = np.frombuffer(w.readframes(w.getnframes()), "<i2").astype(float)/32768; return x.reshape(-1, w.getnchannels())[:,0]
    return load(p)[:,0]
D = lambda v: 20*np.log10(np.maximum(v, 1e-7))
def audit(m, loop=False, bed=False):
    out = {}; pk = np.abs(m).max(); H = 220; N = 512
    if len(m) < 2048: m = np.pad(m, (0, 2048-len(m)))
    f, t, Z = signal.stft(m, SR, nperseg=N, noverlap=N-H, boundary=None, padded=False); A = np.abs(Z); hf = (f > 6000) & (f < 15000)
    B = A[hf]; e = D(np.sqrt((B**2).mean(0))); flat = np.exp(np.log(B**2+1e-16).mean(0))/((B**2).mean(0)+1e-16)
    w = 16; fl = np.array([np.percentile(e[i:i+w], 20) for i in range(max(1, len(e)-w+1))]); sd = np.array([e[i:i+w].std() for i in range(len(fl))]); ft = np.array([flat[i:i+w].mean() for i in range(len(fl))])
    top = D(pk); steps = []
    if not bed:
        for i in range(w+4, len(fl)):
            a, b = i-w-4, i   # 前の80ms と、後の80ms
            up, dn = fl[b]-fl[a], fl[a]-fl[b]
            for g, k, s in ((up, b, "増"), (dn, a, "減")):
                W = 40; seg = e[k:k+W] if s == "増" else e[max(0,k+w-W):k+w]
                if g > 12 and len(seg) == W and seg.std() < 2.6 and ft[k] > .42 and seg.mean() > -88 and D(np.sqrt((A[:, k:k+w]**2).sum(0).mean())) < D(np.sqrt((A**2).sum(0).max()))-24 and (not steps or i*H/SR-steps[-1][0] > .15): steps.append((round(i*H/SR,2), s, round(float(g))))
    if steps: out["a"] = steps
    d = np.abs(np.diff(m)); r = 132; loc = signal.fftconvolve(d, np.ones(2*r+1), "same")-signal.fftconvolve(d, np.ones(5), "same"); loc = np.maximum(loc/(2*r-4), 2e-4)
    j = np.flatnonzero((d > 10*loc) & (d > .04)); j = [int(k) for k in j if 40 < k < len(m)-40 and d[k] > 4*max(d[k-3:k-1].max(), d[k+2:k+4].max())]
    if j: out["b"] = [round(k/SR,3) for k in j[:5]]
    z = np.abs(m) < 2/32768; edge = np.flatnonzero(np.diff(np.concatenate([[0], z.astype(int), [0]]))).reshape(-1,2); q = []
    for a, b in edge:
        if b-a > 132 and a > 300 and b < len(m)-300 and max(np.abs(m[a-90:a]).max(), 0) > .006 and np.abs(m[b:b+90]).max() > .006: q.append((round(a/SR,2), round((b-a)/SR*1000)))
    if q: out["c"] = q[:5]
    if not bed and not loop:
        hop = int(.01*SR); ev = np.array([np.abs(m[i:i+hop]).max() for i in range(0, len(m)-hop+1, hop)]); last = np.flatnonzero(D(ev) > top-12)[-1]; left = (len(ev)-1-last)*10
        if left < 60 and len(m) > .25*SR: out["e"] = left
        n = len(ev); act = ev[1:-3] if n > 8 else ev; act = act[act > 1e-4]; floor = D(np.percentile(act, 8)); out["snr"] = round(float(top-floor)); out["floor"] = round(float(floor))
    mid = (f > 3000) & (f < 12000); M = D(A[mid]); act = M.mean(0) > M.mean(0).max()-25
    if act.sum() > 12: J = np.abs(np.diff(M[:,act], axis=1)); out["wet"] = round(float((J > 22).mean()*100),1)
    return out
def main():
    rows = json.loads((ROOT/"SourceAssets/audio/built.json").read_text()); res = {}
    for r in rows: res[r["file"]] = audit(read(ROOT/r["file"]), r["loop"], r["name"].startswith(("bed_","amb_")))
    import floor
    for x in floor.run():
        if x[3] > -52 and x[4] < 38: k = next(k for k in res if k.endswith("/"+x[0])); res[k]["n"] = (x[3], x[4])
    wet = np.array([v.get("wet",0) for v in res.values()]); lim = float(np.percentile(wet, 50)+4*(np.percentile(wet,75)-np.percentile(wet,50)))
    for v in res.values():
        if v.get("wet",0) > max(lim, 6): v["d"] = v["wet"]
    c = collections.defaultdict(collections.Counter)
    for k, v in res.items():
        g = k.split("/")[3]; c[g]["全数"] += 1; hit = [x for x in "abcden" if x in v]
        for x in hit: c[g][x] += 1
        if hit: c[g]["傷あり"] += 1
    print("水っぽさの境", round(lim,1)); print("分類", *("全数 傷あり a段差 b飛び c途切れ d水っぽい e終わり n背景".split()))
    for g, v in c.items(): print(g, *(v[x] for x in ("全数","傷あり","a","b","c","d","e","n")))
    if len(sys.argv) > 1: open(sys.argv[1],"w").write(json.dumps(res, ensure_ascii=False, indent=0, default=float))
    return res
if __name__ == "__main__":
    for k, v in main().items():
        h = {x: v[x] for x in "abcden" if x in v}
        if h: print(k.split("/")[-1], h)
