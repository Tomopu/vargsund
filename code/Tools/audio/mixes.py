"""試聴用の見本（ゲームには入れない）。本番に近い鳴らし方で混ぜる。5分重ねた時の繰り返しと、足音に対する荷物の音量も測る。"""
import json, numpy as np
from scipy import signal
from build import ROOT, limit, loud, wav, kweight
from measure import load, SR
rows = json.loads((ROOT/"SourceAssets/audio/built.json").read_text()); by = {}
for r in rows: by.setdefault(r["name"], []).append(ROOT/r["file"])
cache = {}
def L(p):
    if p not in cache: x = load(p); cache[p] = x if p.suffix == ".ogg" else x*2**.5
    return cache[p]
# 環境ごとの層と、単発の声 (名前, 間隔の最短, 最長, 音量)
SCENE = {"day_forest":([("bed_canopy",1),("bed_leaves",1),("bed_air",1)],[("call_chaffinch",18,50,.32),("call_warbler",22,60,.26),("call_tit",12,38,.24),("call_goldcrest",25,70,.2),("call_thrush_far",30,80,.3),("call_woodpecker",45,110,.28),("call_crow",50,120,.22),("call_wings",70,160,.12)]),
 "night_forest":([("bed_night_air",1),("bed_night_branches",1),("bed_night_insects",.7)],[("call_owl_far",28,75,.34),("call_owl_short",50,120,.24),("call_fox_far",70,160,.22),("call_deer_far",80,170,.2),("call_cricket",9,28,.3),("call_twig",40,110,.14),("call_wings",90,180,.1)])}
def scene(name, sec, seed, calls=True):
    rng = np.random.default_rng(seed); n = int(sec*SR); y = np.zeros((n,2)); beds, ev = SCENE[name]
    for b, v in beds:
        x = L(by[b][0]); o = int(rng.integers(len(x))); slow = 10**(np.interp(np.arange(n), np.arange(0,n+20*SR,20*SR), rng.uniform(-3,2,len(range(0,n+20*SR,20*SR))))/20)
        y += x[(o+np.arange(n))%len(x)]*v*slow[:,None]
    if calls:
        for c, lo, hi, v in ev:
            t = rng.uniform(2, hi*.6); last = -1
            while t < sec-7:
                k = int(rng.integers(len(by[c]))); k = (k+1)%len(by[c]) if k == last else k; last = k
                m = L(by[c][k])[:,0]; p = rng.uniform(.95,1.05); m = signal.resample(m, int(len(m)/p)); pan = rng.uniform(.15,.85); far = rng.uniform(.45,1)
                m = signal.lfilter(*signal.butter(1, 3500+9000*far, fs=SR), m)*v*far; i = int(t*SR); m = m[:n-i]
                y[i:i+len(m),0] += m*np.cos(pan*np.pi/2)*1.3; y[i:i+len(m),1] += m*np.sin(pan*np.pi/2)*1.3; t += rng.uniform(lo,hi)
    f = SR; y[:f] *= np.linspace(0,1,f)[:,None]; y[-2*f:] *= np.linspace(1,0,2*f)[:,None]; return y
GEAR = {"light":[("gear_cloth_run",.5,1,0),("gear_rattle_run",.4,.75,.03),("gear_strap_run",.35,.45,.05)],"heavy":[("gear_cloth_run",.5,1,0),("gear_heavy_run",.55,1,.04),("gear_rattle_run",.5,.8,.02),("gear_strap_run",.45,.6,.06)]}
def run(kind, sec=30, seed=5, what=("foot","gear")):
    rng = np.random.default_rng(seed); n = int(sec*SR); y = np.zeros(n); t, last = .4, {}; step = .33 if kind == "light" else .37
    def pick(c):
        k = int(rng.integers(len(by[c]))); k = (k+1)%len(by[c]) if last.get(c) == k else k; last[c] = k; return L(by[c][k])[:,0]
    while t < sec-1.2:
        for c, v, prob, lag in [("foot_dirt_run",.7,1,0)]*("foot" in what)+GEAR[kind]*("gear" in what):
            if rng.random() > prob: continue
            m = pick(c); m = signal.resample(m, int(len(m)/rng.uniform(.94,1.06)))*v*10**(rng.uniform(-3,1)/20); i = int((t+lag+rng.uniform(0,.02))*SR); m = m[:n-i]; y[i:i+len(m)] += m
        t += step*rng.uniform(.96,1.04)
    return y
def main():
    out = ROOT/"Preview/audio/mix"; out.mkdir(parents=True, exist_ok=True); res = {}
    for nm in SCENE:
        y = scene(nm, 180, 7); res[f"mix_{nm}"] = y*10**((-24-20*np.log10(np.sqrt(np.mean([np.mean(kweight(c)**2) for c in y.T]))))/20)
    for k in GEAR: y = run(k); bed = scene("day_forest",30,11,False)*2; res[f"mix_run_{k}"] = bed+np.stack([y,y],1)*.8
    for g in "mf":   # 確定した声を、気づき→追跡→攻撃→被弾→死亡の順に。音量はゲーム内の推奨値の比
        parts = [np.concatenate([L(by[f"inf_{g}_{c}"][i])[:,0]*v, np.zeros(int(gap*SR))]) for c, i, v, gap in (("alert",0,.85,.5),("chase",0,.75,.35),("chase",3,.75,.3),("attack",0,.9,.45),("attack",2,.9,.5),("hurt",0,.8,.5),("hurt",3,.8,.5),("death",0,.8,.3))]
        y = np.concatenate(parts); res[f"mix_voice_{g}"] = np.stack([y,y],1)
    for k, y in res.items(): y = limit(y); wav(out/f"{k}.wav", y); print(k, round(len(y)/SR,1), "秒 最大", round(20*np.log10(np.abs(y).max()),1))
    print("— 5分重ねた時の繰り返し（1に近いほど同じ波形が戻る）")
    for nm in SCENE:
        for calls in (False, True):
            y = scene(nm, 300, 3, calls).mean(1); q = signal.resample_poly(y, 1, 10); q = q-q.mean(); f = np.fft.rfft(q, 2*len(q)); a = np.fft.irfft(np.abs(f)**2)[:len(q)]; a = a/a[0]*len(q)/np.arange(len(q),0,-1)
            lo, hi = int(5*SR/10), int(200*SR/10); i = lo+int(np.argmax(a[lo:hi])); print(nm, "声あり" if calls else "土台だけ", "最大", round(float(a[i]),2), "戻る間隔", round(i*10/SR,1), "秒")
    for k in GEAR: print("荷物", k, "足音", round(loud(run(k,what=("foot",))),1), "荷物", round(loud(run(k,what=("gear",))),1), "dB")
if __name__ == "__main__": main()
