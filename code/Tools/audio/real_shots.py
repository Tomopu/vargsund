"""本物の銃声（The Free Firearm Sound Library、CC0）を1発ずつ切り出し、聴き比べ用の案を Preview/audio/mix に作る。
元のファイルは読むだけ。加工は、頭そろえ、低い揺れ取り、音量、頭の飛び抜けた山の抑え、終わりの消し方だけ。
  near  近い録音だけ
  both  近い録音 + 中距離の録音（破裂の時刻をそろえて重ねる）
  mix_open / mix_wood  本物の破裂 + ElevenLabs の開けた所・森の響き（shots.py の音）"""
import pathlib, subprocess, warnings, numpy as np
from scipy import signal
from build import ROOT, hp, limit, loud, wav
from measure import load, SR
from shot_check import look
import shots
warnings.filterwarnings("ignore")
LIB = ROOT/"SourceAssets/downloads/firearm_cc0/x/Prepared SFX Library"
# (近い録音, 使う発砲の番目) / (中距離の録音, 番目)
GUN = {"pistol9":dict(near=[("Walther PPQ/X_39P",0),("Walther PPQ/X_39P",1),("Walther PPQ/X_39P",2)], mid=[("Walther PPQ/X_31P",0),("Walther PPQ/X_31P",1)]),
 "rifle308":dict(near=[("Tikka/W_29P",0),("Tikka/W_29P",1),("Mosin Nagant/M_21P",1)], mid=[("Tikka/W_24P",0),("Tikka/W_24P",1),("Mosin Nagant/M_26P",1)]),
 "ak":dict(near=[("AK-47/C_28P",0),("AK-47/C_28P",2),("SKS/U_14P",1)], mid=[("AK-47/C_31P",0),("AK-47/C_31P",1),("SKS/U_19P",1)])}
cache = {}
def rd(f):
    if f not in cache: r = subprocess.run(["ffmpeg","-v","error","-i",str(LIB/f"{f}.wav"),"-af","aresample=resampler=swr:filter_size=64:osf=flt","-f","f32le","-ac","2","-ar",str(SR),"-"], capture_output=True, check=True).stdout; cache[f] = np.frombuffer(r, "<f4").reshape(-1, 2).astype(float)
    return cache[f]
def fires(f, gap=1.2):
    """発砲の頭（秒）。gap 秒以内の山は、同じ発砲の反響とみなす"""
    m = np.abs(rd(f)).max(1); h = 44; e = m[:len(m)//h*h].reshape(-1, h).max(1); o = []
    for k in range(3, len(e)):
        if e[k] > .3*e.max() and e[k] > 4*e[max(0,k-12):k-1].mean()+1e-6 and (not o or (k-o[-1])*h/SR > gap): o.append(k)
    return [k*h/SR for k in o]
def flat(f, a):
    """元の 96kHz のまま、破裂の頭 50ms で最大値に張り付いている一番長い続き（ms）"""
    k = "raw"+f
    if k not in cache: cache[k] = np.frombuffer(subprocess.run(["ffmpeg","-v","error","-i",str(LIB/f"{f}.wav"),"-f","f32le","-"], capture_output=True, check=True).stdout, "<f4").reshape(-1, 2)
    x = cache[k]; y = np.abs(x[max(0,int((a-.005)*96000)):int((a+.05)*96000)]); best = 0
    for c in y.T:
        r = np.flatnonzero(np.diff(np.concatenate([[0], (c >= .995*np.abs(x).max()).astype(int), [0]]))); best = max([best, *np.diff(r)[::2]])
    return round(best/96, 2)
def cut(f, i, sec):
    """i 番目の1発。次の発砲の 0.25 秒前か、背景に埋もれる所か、途中で別の音が立ち上がる所の手前まで"""
    x = rd(f); o = fires(f); a = o[i]; b = min((o[i+1]-.25) if i+1 < len(o) else len(x)/SR, a+sec); y = hp(x[max(0,int((a-.4)*SR)):int(b*SR)], 38)[int(min(.4,a)*SR):]; m = np.abs(y).max(1); j = int(np.argmax(m[:int(.03*SR)] > .15*m[:int(.03*SR)].max())); y = y[max(0, j-int(.002*SR)):]
    h = 2205; e = 20*np.log10(np.sqrt((y[:len(y)//h*h]**2).mean(1).reshape(-1, h).mean(1))+1e-7); fl = np.percentile(20*np.log10(np.sqrt((hp(x,38)[:len(x)//h*h]**2).mean(1).reshape(-1,h).mean(1))+1e-7), 8); end = len(e)
    for k in range(16, len(e)):
        if e[k:k+4].max() < fl+2.5: end = k+4; break
        if e[k] > e[max(0,k-5):k].min()+9: end = k-1; break
    y = y[:min(len(y), end*h)]; n = min(int(.8*SR), len(y)//2); y[-n:] *= np.cos(np.linspace(0, np.pi/2, n))[:,None]**2; k = int(.0005*SR); y[:k] *= np.linspace(0, 1, k)[:,None]; return y, dict(長さ=round(len(y)/SR,2), 途中で止めた=end < len(e), 潰れms=flat(f, a))
def add(*p):
    n = max(int(t*SR)+len(y) for t, y in p); z = np.zeros((n, 2))
    for t, y in p: i = int(t*SR); z[i:i+len(y)] += y
    return z
L1 = lambda y: loud(y.mean(1)) if np.corrcoef(*y[:4410].T)[0,1] > .2 else max(loud(y[:,0]), loud(y[:,1]))-1.5
def lv(y, t): return y*10**((t-L1(y))/20)
def narrow(y, w=.6): m, s = y.mean(1), (y[:,0]-y[:,1])/2; return np.stack([m+w*s, m-w*s], 1)   # 左右に離したマイクなので、破裂が片側へ寄らないように少し寄せる
def fade(y, pts): return y*np.interp(np.arange(len(y))/SR, *pts)[:,None]
def echo(gun, pl, k): return shots.finish(gun, shots.PICK[(gun, pl)][k])[0]
def build():
    out = {}
    for g, G in GUN.items():
        O = {}; N = [cut(f, i, 3.5) for f, i in G["near"]]; M = [cut(f, i, 4) for f, i in G["mid"]]
        for (f, i), (_, q) in zip(G["near"]+G["mid"], N+M): print(g, f, i+1, "発目", q, "発砲", np.round(fires(f), 2).tolist())
        for k, (y, _) in enumerate(N): O[f"near{k+1}"] = narrow(y); O[f"both{k+1}"] = add((0, lv(narrow(y), -18)), (0, lv(M[k % len(M)][0], -20)))
        for pl in ("open","wood"): O[f"mix_{pl}"] = add((0, fade(lv(narrow(N[0][0]), -18), ([0,.05,.3],[1,1,0]))), (0, fade(lv(echo(g, pl, 0), -19), ([0,.012,.09],[0,.1,1]))))
        if g == "ak":   # 本物の連射。はじめの4発の後ろに、その連射の最後の1発（反響つき）をつなぐ
            f = "AK-47/C_27P"; x = hp(rd(f), 38); m = np.abs(rd(f)).max(1); h = 44; e = m[:len(m)//h*h].reshape(-1, h).max(1); o = []
            for k in range(3, int(2*SR/h)):
                if e[k] > .18*e.max() and e[k] > 3*e[max(0,k-12):k-1].mean() and (not o or k*h-o[-1] > .06*SR): o.append(k*h)
            a = o[0]-90; z = np.concatenate([x[a:o[4]-90], x[o[-1]-90:o[-1]+int(2.6*SR)]]); j = o[4]-90-a; q = 60; z[j-q:j] = z[j-q:j]*np.linspace(1,0,q)[:,None]+x[o[-1]-90-q:o[-1]-90]*np.linspace(0,1,q)[:,None]; z[-int(.9*SR):] *= np.cos(np.linspace(0,np.pi/2,int(.9*SR)))[:,None]**2
            T = [(v-o[0])/SR for v in o[:5]]; print("連射", f, "発数", len(o), "毎分", round(60*(len(o)-1)/((o[-1]-o[0])/SR))); z = lv(narrow(z), -18); O["burst_near"] = z; md = lv(M[0][0], -20)
            O["burst_both"] = add((0, z), *[(t, fade(md, ([0,.12,.4],[1,.8,0]))) for t in T[:4]], (T[4], md)); O["burst_mix"] = add((0, fade(z, ([0,T[4]+.05,T[4]+.3],[1,1,0]))), (T[4], fade(lv(echo(g,"open",0), -19), ([0,.012,.09],[0,.1,1]))))
        out[g] = O
    return out
def main():
    D = ROOT/"Preview/audio/mix"; R = build()
    for g, O in R.items():
        for n, src in [("now", f"shot_{g}_now")]+[(f"el_{p}{k}", f"shot_{g}_{p}_{k}") for p in ("open","wood") for k in (1,2,3)]+([(f"el_burst_{p}", f"shot_ak_{p}_burst") for p in ("open","wood")] if g == "ak" else []): O[n] = load(D/f"{src}.wav")
        t = min(-12., *[L1(y)-(20*np.log10(np.abs(y).max())+1.5-9) for y in O.values()])   # 頭の山を抑えるのは最大 9dB。全部が同じ大きさになる所まで下げる
        Z = {}
        for n, y in O.items(): y = lv(y, t); red = max(0, 20*np.log10(np.abs(y).max())+1.5); Z[n] = (limit(y), red)
        same = min(L1(z) for z, _ in Z.values())   # 山を抑えると少し小さくなるので、一番小さい物に全部をそろえる
        for n, (z, red) in Z.items():
            z = lv(z, same); wav(D/f"cmp_{g}_{n}.wav", z); q = look(z.mean(1)); print(f"{g:9} {n:14} {len(z)/SR:.2f}秒 大きさ {L1(z):.1f} 最大 {20*np.log10(np.abs(z).max()):.1f} 抑え {red:.1f} 立ち上がり {q['立ち上がり']}ms -20/40/60 {float(q['落ち20'])}/{float(q['落ち40'])}/{float(q['落ち60'])}")
if __name__ == "__main__": main()
