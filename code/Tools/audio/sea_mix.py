"""海の聴き比べの見本（各60秒）を Preview/audio/mix に作る。ゲームでの鳴らし方と、距離ごとの音量の表も、ここの値が元。再生はしない。"""
import json, numpy as np
from scipy import signal
from build import ROOT, limit, wav, kweight
from measure import load, SR
# 水ぎわからの距離 m: (近い波, 土台の低い響き, 高い音を削る境目 Hz)
NEAR = [(0,1.0,.55,20000),(8,.92,.6,16000),(15,.78,.65,11000),(30,.5,.7,6500),(50,.28,.68,3800),(80,.12,.58,2200),(120,.04,.42,1400),(180,0,.22,1000),(260,0,0,800)]
# 場面: 波の大きさの割合（小, 中, 大）、間隔 秒、波の音量、土台、風
SCENE = {"A_day":((.68,.32,0),(7,12),1,.7,.15),"A_night":((.82,.18,0),(8,14),.75,.65,.1),"B_day":((.12,.5,.38),(7,13),1,1,.35),"B_wind":((.05,.42,.53),(7,10),1.15,1.2,1)}
VOL = dict(small=.6, mid=.7, big=.8, low=.8, wash=.6, wind=.6)
def at(d, k): return float(np.interp(d, [r[0] for r in NEAR], [r[k] for r in NEAR]))
def shore(by, L, name, sec=60, seed=3, dist=lambda t: 6):
    r = np.random.default_rng(seed); n = sec*SR; W, (lo, hi), wv, low, wind = SCENE[name]; t = np.arange(n); y = np.zeros((n+16*SR, 2)); log = []
    g = np.interp(t, np.arange(0, n+SR, SR), [at(dist(i), 2) for i in range(sec+1)])
    q = np.interp(t, np.arange(0, n+SR, SR), [at(dist(i), 1)**1.5 for i in range(sec+1)])   # 細かい水音は、近い波より早く消える
    for k, v in (("low", low), ("wash", wv), ("wind", wind)): x = L(by[f"bed_sea_{k}"][0]); y[:n] += x[(int(r.integers(len(x)))+t) % len(x)]*v*VOL[k]*{"low": g, "wash": q, "wind": np.ones(n)}[k][:,None]
    s, last = 1.2, {}
    while s < sec-3:
        k = ("small","mid","big")[int(r.choice(3, p=W))]; o = [i for i in range(len(by[f"sea_wave_{k}"])) if i not in last.get(k, [])]; i = int(r.choice(o)); last[k] = (last.get(k, [])+[i])[-3:]
        m = L(by[f"sea_wave_{k}"][i])[:,0]; p = r.uniform(.94, 1.06); m = signal.resample_poly(m, 1000, int(1000*p)); d = dist(s+2); c = min(at(d, 3), 20000)
        if c < 19000: m = signal.sosfilt(signal.butter(1, c, fs=SR, output="sos"), m)
        m = m*wv*VOL[k]*at(d, 1)*10**(r.uniform(-3, 1.5)/20); a = r.uniform(.25, .75)*np.pi/2; j = int(s*SR); m = m[:len(y)-j]; y[j:j+len(m), 0] += m*np.cos(a)*1.41; y[j:j+len(m), 1] += m*np.sin(a)*1.41; log.append((round(s, 1), k, i+1)); s += r.uniform(lo, hi)
    return y[:n], log
def main():
    rows = json.loads((ROOT/"SourceAssets/audio/built.json").read_text()); by = {}; [by.setdefault(x["name"], []).append(ROOT/x["file"]) for x in rows]; cache = {}
    def L(p):
        if p not in cache: cache[p] = load(p)
        return cache[p]
    V = {s["id"]: s["volume"] for s in json.loads((ROOT/"Assets/_Project/Audio/catalog.json").read_text())["sounds"]}; n = np.arange(60*SR)
    now = lambda q: sum(L(by[k][0])[(n+int(o*SR)) % len(L(by[k][0]))]*V[k]*v for k, o, v in q)
    out = {"sea_now_day": now([("bed_sea_far",3,1),("bed_shore",11,1),("bed_coast_breeze",20,.85)]), "sea_now_night": now([("bed_sea_far",3,1),("bed_night_shore",11,1),("bed_coast_breeze",20,.85),("bed_night_air",30,1)])}
    for k, sd in (("A_day",3),("B_day",4),("A_night",5),("B_wind",12)): out[f"sea_{k}"], g = shore(by, L, k, seed=sd); print(k, g)
    walk, g = shore(by, L, "B_day", seed=21, dist=lambda t: 3+max(0, t-8)*2.6)
    out["sea_walk"] = walk
    for k, y in out.items():   # 同じ大きさ（60秒の平均）にそろえる
        y = y*10**(-26/20)/np.sqrt(np.mean([np.mean(kweight(c)**2) for c in y.T])); y = limit(y); f = int(.5*SR); y[:f] *= np.linspace(0,1,f)[:,None]; y[-2*f:] *= np.linspace(1,0,2*f)[:,None]
        wav(ROOT/f"Preview/audio/mix/{k}.wav", y); e = np.sqrt((y.mean(1)[:len(y)//4410*4410].reshape(-1,4410)**2).mean(1)); s = signal.sosfiltfilt(signal.butter(2,.5,fs=10,output="sos"), 20*np.log10(e+1e-7))[10:-15]
        print(f"{k:14} 平均 {10*np.log10(np.mean([np.mean(kweight(c)**2) for c in y.T])):.1f} 最大 {20*np.log10(np.abs(y).max()):.1f} 強弱 {np.percentile(s,95)-np.percentile(s,5):.1f}dB")
if __name__ == "__main__": main()
