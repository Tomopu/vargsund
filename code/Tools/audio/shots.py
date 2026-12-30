"""銃声の作り直し。ElevenLabs の生成音だけを使い、合成は重ねない。長さも切り詰めない。
やること: 頭をそろえる、低い揺れを取る、尾の後ろへ行くほど高い側をなだらかに落とす（空気で減る分。混ざった小さなカチッという音と雑音も減る）、
頭の飛び抜けた山を抑えて響きが聞こえる大きさにする、最後をなめらかに消す。
本人が選ぶまでは Assets に入れず、Preview/audio/mix に聴き比べ用の WAV だけを作る。"""
import json, sys, numpy as np
from scipy import signal
from build import ROOT, RAW, hp, limit, loud, wav
from measure import load, SR
from shot_check import look
PICK = {("pistol9","open"):["open_b_02","open_b_04","open_a_02"], ("pistol9","wood"):["wood_b_03","wood_b_04","wood_b_01"], ("rifle308","open"):["open_b_03","open_b_02","open_b_04"],
 ("rifle308","wood"):["wood_b_01","wood_b_02","wood_b_04"], ("ak","open"):["open_b_03","open_b_02","open_a_02"], ("ak","wood"):["wood_b_03","wood_a_03","wood_b_02"]}
NOW = {"pistol9":"wpn_pistol9_shot","rifle308":"wpn_rifle308_shot","ak":"wpn_assault_ak_shot"}
LEN = {"pistol9":4.0,"rifle308":5.0,"ak":4.5}; LV = {"pistol9":-13,"rifle308":-11,"ak":-12}; HOLD = {"pistol9":9,"rifle308":8,"ak":8}   # 音量、頭の山を抑える最大 dB
SM = lambda x, f: signal.sosfiltfilt(signal.butter(1, f, fs=SR, output="sos"), x, axis=0)
def finish(gun, src):
    x = hp(load(RAW/f"r_{gun}_{src}.mp3"), 32); m = x.mean(1) if np.corrcoef(*x.T)[0,1] > -.1 else x[:, int(np.argmax((x**2).sum(0)))]; pk = np.abs(m).max(); i = max(0, int(np.argmax(np.abs(m) > .12*pk))-int(.003*SR)); x, m = x[i:], m[i:]
    n = min(len(m), int(LEN[gun]*SR)); x, m = x[:n], m[:n]; t = np.arange(n)/SR; sd = (x[:,0]-x[:,1])/2; r = min(1, .8*np.sqrt((m**2).mean()/max((sd**2).mean(), 1e-12))); w = np.interp(t, [0,.03,.25,1], [.15,.25,.8,1])*r   # 頭は真ん中、響きは左右へ広がる
    y = np.stack([m+sd*w, m-sd*w], 1); mid, dark = SM(y, 5000), SM(y, 1500); a = np.interp(t, [0,.45,1.1], [0,0,1])[:,None]; b = np.interp(t, [0,1.2,2.2], [0,0,1])[:,None]; y = (y*(1-a)+mid*a)*(1-b)+dark*b
    k = int(.001*SR); y[:k] *= np.linspace(0, 1, k)[:,None]; f = int(1.3*SR); y[-f:] *= np.cos(np.linspace(0, np.pi/2, f))[:,None]**2
    y = y*10**((LV[gun]-loud(y.mean(1)))/20); over = 20*np.log10(np.abs(y).max()/10**(-1.5/20))
    if over > HOLD[gun]: y *= 10**(-(over-HOLD[gun])/20)
    return limit(y), round(max(0, min(over, HOLD[gun])), 1)
def burst(shots, rpm=600, n=5, seed=4):
    """連射: 1発ごとの頭だけを重ね、長い尾は撃ち終わりに1回だけ鳴らす"""
    r = np.random.default_rng(seed); out = np.zeros((int(6.2*SR), 2)); t = 0.; last = -1
    for j in range(n):
        k = int(r.choice([q for q in range(len(shots)) if q != last])); last = k; y = shots[k]; i = int(t*SR); g = 10**(r.uniform(-1.2, .6)/20); p = r.uniform(.985, 1.015); y = signal.resample_poly(y, 1000, int(1000*p), axis=0)
        if j < n-1: h = np.interp(np.arange(len(y))/SR, [0,.035,.11,.36], [1,1,.42,0]); y = (y*h[:,None])[:int(.42*SR)]
        y = y[:len(out)-i]; out[i:i+len(y)] += y*g; t += 60/rpm*r.uniform(.975, 1.03)
    return limit(out*.8)
def main():
    D = ROOT/"Preview/audio/mix"; rows = json.loads((ROOT/"SourceAssets/audio/built.json").read_text())
    for gun, nm in NOW.items():
        p = next(ROOT/r["file"] for r in rows if r["name"] == nm); y = load(p); y = y*10**((LV[gun]-loud(y.mean(1)))/20); wav(D/f"shot_{gun}_now.wav", limit(y)); print("今", gun, look(y.mean(1)))
    for (gun, pl), src in PICK.items():
        S = []
        for k, s in enumerate(src, 1): y, red = finish(gun, s); S.append(y); wav(D/f"shot_{gun}_{pl}_{k}.wav", y); q = look(y.mean(1)); print(gun, pl, k, s, "抑え", red, {a: q[a] for a in ("立ち上がり","落ち20","落ち40","落ち60","帯域","二発目","鳴り","揺れ","欠け")}, "左右相関", round(float(np.corrcoef(*y.T)[0,1]), 2))
        if gun == "ak": wav(D/f"shot_{gun}_{pl}_burst.wav", burst(S))
if __name__ == "__main__": main()
