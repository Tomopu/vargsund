"""炭酸の缶。泡を主役にした層と、開ける音・飲み込む音を重ねる。素材は build2.g() で取り出すので、小さすぎる部品は歯止めにかかる。"""
import numpy as np
from scipy import signal
from build import kweight, limit, loud
from measure import SR
LP = lambda x, f: signal.sosfiltfilt(signal.butter(1, f, fs=SR, output="sos"), x)
def steady(m):
    """泡の素材の大きさの波をならし、飛び抜けた一粒だけを抑える（粒の細かさは残す）"""
    e = np.sqrt(LP(m**2, 1.5).clip(1e-12)); m = m*np.clip(np.median(e)/e, .3, 3); return limit(m, float(np.quantile(np.abs(m), .9985)))
def bed(g, names, sec):
    """粒のはじける素材を、つなぎ目が分からないように重ねて並べる"""
    n = int(sec*SR); y = np.zeros(n); x = int(.6*SR); t = 0
    for f, a, b in names:
        m = steady(g(f, a, b, 700, fo=.01)); w = np.ones(len(m)); r = np.sin(np.linspace(0, np.pi/2, x))
        if t: w[:x] = r
        w[-x:] = r[::-1]; m = (m*w/np.sqrt((m**2).mean()))[:max(0, n-t)]; y[t:t+len(m)] += m; t += len(m)-x
    assert t+x >= n, "泡の素材が足りない"; return y
def mean(m): return 10*np.log10((kweight(m)**2).mean()+1e-12)
def db(v): return 10**(v/20)
def parts(g, opener, foam, rise, gulps, sec, gap, surge, half):
    """opener (元,始,終)、foam 素材の並び、rise 立ち上がりの厚み、gulps [(秒, 波形)]、gap 飲む音より何dB小さいか、surge 開けた直後に何dB強いか、half 勢いが半分になる秒数"""
    n = int(sec*SR); t = np.arange(n)/SR; o = g(*opener, 200, fo=.15) if opener else None; y = np.zeros(n); drink = np.zeros(n); t0 = .06 if opener else 0
    for s, m in gulps: i = int(s*SR); m = m*db(-20-loud(m)); drink[i:i+len(m)] += m[:n-i]
    first = gulps[0][0] if gulps else sec; last = gulps[-1][0]+.5 if gulps else sec*.5; f = bed(g, foam, sec)
    env = surge*np.exp(-np.maximum(0, t-t0-.35)*np.log(2)/half); env -= np.interp(t, [last, sec], [0, 16]) ; shape = db(env)*np.clip((t-t0)/.12, 0, 1)*np.clip((sec-t)/.6, 0, 1)
    f = f*shape; z = slice(int(first*SR), int(last*SR)); f *= db(-20-gap-mean(f[z])) if gulps else db(-20-gap+surge-mean(f[int(.2*SR):int(.9*SR)]))
    if rise: r = steady(g(*rise, 700, fo=.4)); r = r*np.clip(np.arange(len(r))/SR/.08, 0, 1); i = int(t0*SR); r = r*db(mean(f[int(.2*SR):int(.9*SR)])-7-mean(r)); f[i:i+len(r)] += r[:n-i]
    if o is not None: o = o*db(-13-loud(o)); y[:len(o)] += o
    return y+drink+f, dict(drink=drink, fizz=f, zone=(first, last))
