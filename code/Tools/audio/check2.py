"""追加分の検査。使い方: check2.py [group...]"""
import json, sys, collections, numpy as np
from build import ROOT, loud
from measure import load, SR, db, onsets
from voice_check import check
bj = ROOT/"SourceAssets/audio/built.json"; rows = json.loads(bj.read_text()); want = sys.argv[1:]; bad = []; tot = 0
for r in rows:
    p = ROOT/r["file"]; tot += p.stat().st_size
    if "group" not in r or (want and r["group"] not in want): continue
    x = load(p)*(1 if p.suffix == ".ogg" else 2**.5); m = x[:,0]; n = np.sort(np.abs(m[:len(m)//441*441]).reshape(-1,441).max(1))
    r["sec"], r["peak"], r["loud"] = round(len(m)/SR,2), round(db(np.abs(x).max()),1), round(loud(m),1)
    v = [r["sec"], r["peak"], r["loud"], "静かな所", round(db(n[len(n)//10])-r["peak"])]
    if "/Infected/" in r["file"] or "breath" in r["name"] or "shiver" in r["name"]: v += ["声の割合/最長/周期", *check(m)]
    if "pistol" in r["name"]: v += ["山の数", len(onsets(m, gap=.05, drop=14))]
    if r["loop"]:
        d = np.abs(np.diff(m)); w = SR//2; v += ["つなぎ目", f"{abs(m[0]-m[-1]):.5f}", "通常99.9%", f"{np.quantile(d,.999):.5f}", "音量差", round(db(np.sqrt((m[:w]**2).mean()))-db(np.sqrt((m[-w:]**2).mean())),1), "長さのずれ", len(m)-r["samples"]]
    if r["peak"] > -1.0 or (np.abs(x) >= .999).any(): bad.append(p.name)
    print(p.stem, *v)
bj.write_text(json.dumps(rows, ensure_ascii=False, indent=1)); print("合計", round(tot/1e6,1), "MB", len(rows), "個", "振り切れ:", bad)
