"""銃声の測定。使い方: shot_check.py ファイル...
立ち上がり ms、-20/-40/-60dB に落ちるまでの秒、帯域ごとの割合の時間変化、二発目らしい山、金属的な鳴り、水っぽい揺れ、尾が一様な雑音かどうか。"""
import sys, pathlib, numpy as np
from scipy import signal
from measure import load, SR
D = lambda v: 20*np.log10(np.maximum(v, 1e-7))
def look(m):
    pk = np.abs(m).max(); i0 = int(np.argmax(np.abs(m) > .1*pk)); ip = i0+int(np.argmax(np.abs(m[i0:i0+int(.12*SR)]))); h = 220
    e = np.sqrt((m[i0:i0+(len(m)-i0)//h*h].reshape(-1, h)**2).mean(1)); s = D(signal.sosfiltfilt(signal.butter(2, 12, fs=SR/h, output="sos"), e).clip(1e-7)); s -= D(e.max()); fall = {}
    for d in (20, 40, 60): b = np.flatnonzero(s > -d); fall[d] = round((b[-1]+1)*h/SR, 2) if len(b) else 0
    band = [(20,150),(150,800),(800,3500),(3500,14000)]; prof = []
    for a, b in ((0,.05),(.05,.25),(.25,.8),(.8,2)):
        x = m[i0+int(a*SR):i0+int(b*SR)]
        if len(x) < 1000: break
        F, Q = signal.welch(x, SR, nperseg=min(2048, len(x))); prof.append([int(round(100*Q[(F>=u)&(F<v)].sum()/Q.sum())) for u, v in band])
    on = np.diff(D(e+1e-6), prepend=-120); hits = []   # 6dB 以上の急な立ち上がりで、直前より強く、最大から 14dB 以内
    for k in range(12, len(e)):
        a = e[max(0,k-8):k-1].max(); 
        if e[k] > e.max()*.2 and D(e[k])-D(a) > 7 and (not hits or k*h/SR-hits[-1][0] > .06): hits.append((round(k*h/SR, 2), int(D(e[k])-D(e.max()))))
    x = m[i0+int(.15*SR):i0+int(1.6*SR)]; F, Q = signal.welch(x, SR, nperseg=8192); q = 10*np.log10(Q+1e-14); u = (F > 500)&(F < 9000); med = signal.medfilt(q, 61); ring = float((q-med)[u].max()); rf = int(F[u][(q-med)[u].argmax()])
    f, t, Z = signal.stft(x, SR, nperseg=1024, noverlap=768); A = D(np.abs(Z[(f>2000)&(f<10000)])); wet = float((np.abs(np.diff(A, axis=1)) > 18).mean()*100)
    return dict(始=round(i0/SR,3), 立ち上がり=round((ip-i0)/SR*1000,1), 最大=round(float(D(pk)),1), 落ち20=fall[20], 落ち40=fall[40], 落ち60=fall[60], 帯域=prof, 二発目=hits, 鳴り=(round(ring,1), rf), 揺れ=round(wet,1), 欠け=int((np.abs(m) > .985).sum()))
if __name__ == "__main__":
    for p in sys.argv[1:]: print(pathlib.Path(p).stem, " ".join(f"{k}{v}" for k, v in look(load(p).mean(1)).items()))
