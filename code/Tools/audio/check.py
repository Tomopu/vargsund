"""できあがりの検査。最大値、振り切れ、始まりと終わりの段差、ループのつなぎ目を測る。"""
import json, pathlib, numpy as np
from build import ROOT, loud, kweight
from measure import load, SR, db
rows = json.loads((ROOT/"SourceAssets/audio/built.json").read_text()); tot = 0
print("file sec peak loud clip start end below150% limited | loop: jump p99.9 leveldiff samples")
for r in rows:
    p = ROOT/r["file"]; x = load(p)*(1 if 'amb_' in p.name else 2**.5); m = x[:,0]   # モノラルを2chに広げると 3dB 下がる分を戻す
    tot += p.stat().st_size
    f = np.abs(np.fft.rfft(m))**2; fr = np.fft.rfftfreq(len(m), 1/SR)
    v = [round(len(m)/SR,2), round(db(np.abs(x).max()),1), round(loud(m),1), int((np.abs(x) >= .999).sum()), round(db(abs(m[0]))), round(db(abs(m[-1]))), round(100*f[fr<150].sum()/f.sum()), r["limited"]]
    if r["loop"]:
        d = np.abs(np.diff(m)); w = SR//4
        v += ["|", f"{abs(m[0]-m[-1]):.5f}", f"{np.quantile(d,.999):.5f}", round(db(np.sqrt((m[:w]**2).mean()))-db(np.sqrt((m[-w:]**2).mean())),1), len(m)-r["samples"]]
    r["sec"], r["peak"], r["loud"] = v[:3]; print(p.stem, *v)
(ROOT/"SourceAssets/audio/built.json").write_text(json.dumps(rows, ensure_ascii=False, indent=1))
print("合計", round(tot/1e6,1), "MB", len(rows), "個")
