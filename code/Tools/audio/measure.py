"""元ファイルの測定。長さ、最大値、音量、立ち上がりの数、周波数の重心を出す。再生はしない。"""
import subprocess, sys, json, pathlib, numpy as np
from scipy import signal
SR = 44100
def load(p):
    b = subprocess.run(["ffmpeg","-v","error","-i",str(p),"-f","f32le","-ac","2","-ar",str(SR),"-"],capture_output=True,check=True).stdout
    return np.frombuffer(b, np.float32).reshape(-1, 2).astype(float)
db = lambda x: 20*np.log10(max(x, 1e-9))
def env(m, ms=10):
    n = int(SR*ms/1000); k = len(m)//n
    return np.sqrt((m[:k*n].reshape(k, n)**2).mean(1)+1e-12)
def onsets(m, gap=.22, drop=18):
    """音のまとまりの始まり（10ミリ秒単位）。最大から drop dB 以内で、直前より 8dB 以上大きくなった所。"""
    e = 20*np.log10(env(m)); pk = e.max(); out = []
    for i in range(len(e)):
        prev = e[max(0,i-6):i].min() if i else -120
        if e[i] > pk-drop and e[i]-prev > 8 and (not out or i-out[-1] > gap*100): out.append(i)
    return out
def stats(x):
    m = x.mean(1); e = env(m); f, p = signal.welch(m, SR, nperseg=4096)
    clip = int((np.abs(x) >= .999).sum()); L, R = x[:,0], x[:,1]
    corr = float(np.corrcoef(L, R)[0,1]) if L.std() and R.std() else 1
    floor = db(np.percentile(e, 5)); lead = int(np.argmax(e > e.max()*10**(-40/20)))*10
    return dict(sec=round(len(m)/SR,2), peak=round(db(np.abs(x).max()),1), rms=round(db(np.sqrt((m**2).mean())),1),
        floor=round(floor,1), clip=clip, corr=round(corr,2), cent=int((f*p).sum()/p.sum()),
        low=round(100*p[f<60].sum()/p.sum()), lead_ms=lead, on=len(onsets(m)), dc=round(float(m.mean()),4))
if __name__ == "__main__":
    raw = pathlib.Path(__file__).resolve().parents[2]/"SourceAssets/audio/raw"
    print("file sec peak rms floor clip corr cent low% lead on dc")
    for p in sorted(raw.glob("*.mp3")):
        print(p.stem, *stats(load(p)).values())
