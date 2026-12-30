"""声の点検。声の高さがはっきり続く割合（voiced）と、音量の山の周期性（period、0〜1）を測る。
うめき・息の音が「喘ぎ」に聞こえないための目安: voiced 25% 以下、いちばん長い有声区間 0.35 秒以下、period 0.45 以下。
使い方: voice_check.py ファイル..."""
import sys, pathlib, numpy as np
from measure import load, SR, env
def check(m):
    m = m[::4]; sr = SR//4; n = int(.05*sr); h = int(.01*sr); e = np.array([np.sqrt((m[i:i+n]**2).mean()) for i in range(0, len(m)-n, h)])
    on = e > e.max()*.06; v = []
    for k, i in enumerate(range(0, len(m)-n, h)):
        x = m[i:i+n]-m[i:i+n].mean(); a = np.correlate(x, x, "full")[n-1:]; lo, hi = int(sr/700), int(sr/70)
        v.append(bool(on[k] and a[0] > 0 and a[lo:hi].max()/a[0] > .6))
    v = np.array(v); run = best = 0
    for f in v: run = run+1 if f else 0; best = max(best, run)
    q = np.convolve(e, np.ones(9)/9, "same"); q = q-q.mean(); a = np.correlate(q, q, "full")[len(q)-1:]; a = a/(a[0]+1e-12)*len(q)/np.arange(len(q), 0, -1)
    seg = a[30:max(31, min(250, len(a)*2//3))]; pk = [seg[i] for i in range(1, len(seg)-1) if seg[i] > seg[i-1] and seg[i] >= seg[i+1]]
    return round(100*v.sum()/max(1, on.sum())), round(best*.01, 2), round(max(pk, default=0), 2)
if __name__ == "__main__":
    for f in sys.argv[1:]: print(pathlib.Path(f).stem, *check(load(f).mean(1)))
