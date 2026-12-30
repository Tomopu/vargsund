"""海の作り直し。鳴り続ける土台（遠い低い響き、風）と、1回ずつの波（小・中・大）を分ける。build2.py sea で、この分だけを作り直す。
波は 寄せる → 砕ける → 小石を引いて戻る の順に部品を重ねる。場所はゲーム側で決めるので、波はモノラル。"""
import subprocess, numpy as np
from scipy import signal
from build import ROOT, RAW, OUT, ID, hp, limit, wav, kweight
from measure import load, SR
# (元, 始, 終, 始まる秒, dB) の重ね
SMALL = [[("w_small_a_01",1.1,4.2,0,0),("w_small_b_02",2.2,7,1.9,-9)],[("w_small_a_03",1.1,4.6,0,0),("w_small_b_04",3,7.2,2.1,-9)],[("w_small_a_04",1.2,5,0,0),("w_small_b_01",2.8,7.2,2.6,-9)],
 [("w_small_b_02",.8,7.4,0,0),("w_small_a_02",2.6,3.7,2.6,-7)],[("w_small_b_03",.7,7.4,0,0),("w_small_a_01",2.8,3.8,2.7,-8)],[("w_small_b_04",.8,7.4,0,0),("w_small_a_03",3,4.4,3.1,-8)]]
MID = [[("w_mid_a_03",1.6,9.4,0,0)],[("w_mid_a_04",1.2,7.2,0,0),("w_mid_a_01",6.3,9,4.3,-7),("w_small_a_04",3.4,4.8,5.6,-13)],[("w_mid_b_03",1.2,9.8,0,0),("w_mid_b_01",4.2,7.2,4.4,-10)],
 [("w_mid_b_02",1.2,8.6,0,0),("w_mid_b_04",5.2,8.4,6.4,-8)],[("w_mid_a_02",1.6,9,0,0),("w_mid_b_01",4,7.4,6.2,-9),("w_small_a_03",2.9,4.4,7.6,-14)],[("w_mid_b_04",.8,8.8,0,0),("w_mid_a_03",6.6,9,7.2,-9)]]
BIG = [[("w_mid_b_01",.9,4.4,0,-15),("w_big_01",.35,12.5,2.6,0)],[("w_big_02",.6,13.2,0,0)],[("w_big_03",1.2,13.4,0,0)],[("w_big_04",.4,13.2,0,0)],[("w_mid_a_04",1,4.2,0,-16),("w_big_02",1.7,12.8,2.2,0,.92),("w_mid_a_02",6.3,9,7.2,-13)]]
def wave(b, parts):
    out = []
    for n, a, z, t, db, *p in parts:
        m = b.g(n, a, z, 45, *(p or [1]), db=db, fo=1.2); k = min(int(.7*SR), len(m)//3); m[:k] *= np.sin(np.linspace(0, np.pi/2, k))**2 if t or "big" not in n else 1; out.append((t, m))
    y = b.mix(*out); k = int(.25*SR); y[:k] *= np.linspace(0, 1, k); k = int(1.6*SR); y[-k:] *= np.cos(np.linspace(0, np.pi/2, k))**2; return y
def bed(b, name, src, sec, lo, hi, lv, width, even, gust=0, seed=0):
    """輪につないだ土台。左右を少し寄せ、高い側をなだらかに落とす。強弱は消さない"""
    r = np.random.default_rng(seed); L = int(sec*SR)//1024*1024; k = len(src); xf = 6*SR; step = L/k; seg = int(step)+xf; y = np.zeros((L, 2)); w = np.ones(seg); q = np.sin(np.linspace(0, np.pi/2, xf)); w[:xf] = q; w[-xf:] = q[::-1]
    for i, s in enumerate(src):
        x = load(RAW/f"{s}.mp3")[int(1.5*SR):-int(2.5*SR)]; x = hp(x, lo); x = signal.sosfiltfilt(signal.butter(1, hi, fs=SR, output="sos"), x, axis=0); M, D = x.mean(1), (x[:,0]-x[:,1])/2; D *= width*M.std()/max(D.std(), 1e-9); x = np.stack([M+D, M-D], 1)
        assert len(x) >= seg, (name, s, len(x)/SR, seg/SR); e = np.sqrt(signal.sosfiltfilt(signal.butter(1, .2, fs=SR, output="sos"), (x**2).mean(1)).clip(1e-9)); x = x/x.std()/(e/np.median(e))[:,None]**even
        o = int(r.integers(0, len(x)-seg+1)); np.add.at(y, (int(i*step)+np.arange(seg)) % L, x[o:o+seg]*w[:,None])
    if gust:   # 風のむら。整数回で一周するので、つなぎ目で途切れない
        t = np.arange(L)/L*2*np.pi; y *= 10**(gust*sum(np.sin(c*t+r.uniform(0, 6.28))*a for c, a in ((3,.5),(7,.35),(11,.25)))/20)[:,None]
    y *= 10**(lv/20)/np.sqrt(np.mean([np.mean(kweight(c)**2) for c in y.T])); y = limit(y); tmp = b.RET.parent/"_bed.wav"; wav(tmp, y); f = OUT/f"Ambience/{name}.ogg"
    subprocess.run(["ffmpeg","-v","error","-y","-i",str(tmp),"-c:a","vorbis","-strict","-2","-q:a","4",str(f)], check=True)
    b.rows.append(dict(name=name, file=str(f.relative_to(ROOT)), source="+".join(src), id="+".join(ID[s]["id"] for s in src), prompt=ID[src[0]]["prompt"], at=0, limited=0, loop=True, samples=L, group="sea"))
def build(b, dry=False):
    for n, W, lv in (("small",SMALL,-28),("mid",MID,-24),("big",BIG,-19)): b.put(f"sea_wave_{n}", "Nature", [b.C(lambda w=w: wave(b, w)) for w in W], lv, "sea", 1., 4, -46, -58)
    if not dry:
        bed(b, "bed_sea_low", ["w_low_03","w_low_02","w_low_01"], 47, 32, 900, -33, .55, .1, seed=4)
        bed(b, "bed_sea_wash", ["bed_shore_01","bed_shore_03","bed_shore_02"], 59, 180, 7000, -40, .6, .75, 2, seed=9)   # 水ぎわの細かい水音。波の間が無音にならないように薄く敷く
        bed(b, "bed_sea_wind", ["bed_coast_breeze_01","bed_coast_breeze_02","bed_coast_breeze_03"], 53, 70, 1100, -36, .6, .6, 4, seed=6)
