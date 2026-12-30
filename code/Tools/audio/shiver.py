"""震えの速さだけを遅くする。声の高さ・息の長さ・音の質は変えない。
元の音から「速い強弱」だけを取り出し、ゆっくりした強弱に置き換える（音そのものは引き伸ばさない）。"""
import numpy as np
from scipy import signal
from measure import SR
LP = lambda x, f, o=2: signal.sosfiltfilt(signal.butter(o, f, fs=SR, output="sos"), x)
def fast(m):
    """速い強弱（dB、1.6Hz より上）と、ゆっくりした息の大きさ（dB）"""
    e = 20*np.log10(np.maximum(LP(np.abs(m), 18), 10**(-70/20)*np.abs(m).max())); s = LP(e, 1.6); return e-s, s
def slow(m, hz, rng):
    """震えを 1 秒に約 hz 回へ。一回ごとに間隔（±18%）と深さ（5〜10dB）を変え、立ち上がりは速く、戻りはゆっくりにする"""
    n = len(m); _, s = fast(m); want = np.zeros(n); i = 0
    while i < n:
        L = int(SR/hz*rng.uniform(.82, 1.18)); u = np.arange(L)/L; a = rng.uniform(.28, .42)
        w = np.where(u < a, .5-.5*np.cos(np.pi*u/a), .5+.5*np.cos(np.pi*(u-a)/(1-a))); want[i:i+L] = (rng.uniform(5, 10)*(w-.55))[:n-i]; i += L
    open_ = np.clip((s-s.max()+26)/8, 0, 1)   # 息の無い所は触らない（背景を持ち上げない）
    for k in range(3): f, _ = fast(m); m = m*10**(LP(np.clip((want-f)*open_, -14, 9), 25)/20)
    return m
def speed(m):
    """震えの速さ（回/秒）、間隔のばらつき、深さ"""
    f, s = fast(m); f = np.where(s > s.max()-22, f, 0)[::441]; f = signal.sosfiltfilt(signal.butter(2, 9, fs=100, output="sos"), f)
    p, q = signal.find_peaks(f, prominence=2.5, distance=7); iv = np.diff(p)/100; iv = iv[iv < .7]
    F, Q = signal.welch(f, 100, nperseg=min(256, len(f)), nfft=2048); b = (F > 2) & (F < 9)
    return round(1/float(np.median(iv)), 1), round(float(iv.std()/iv.mean()), 2), round(float(np.median(q["prominences"])), 1), round(float((F[b]*Q[b]).sum()/Q[b].sum()), 1)
