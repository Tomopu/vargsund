"""聴いて選ばれた版を固定し、混ざった感染者の声の音量と距離感をそろえる。声の高さ・長さ・質は変えない。
build2.py が最後に呼ぶ。CHOSEN を書き換えない限り、作り直しても選ばれた版が残る。"""
import json, numpy as np
from scipy import signal
from build import ROOT, OUT, fades, limit, kweight, wav
from measure import SR
CHOSEN = {"body_shiver":"最初の版",
 "inf_m_alert":"今の版","inf_m_chase":"最初の版","inf_m_attack":"最初の版","inf_m_hurt":"今の版","inf_m_death":"今の版",
 "inf_f_alert":"最初の版","inf_f_chase":"最初の版","inf_f_attack":"最初の版","inf_f_hurt":"最初の版","inf_f_death":"今の版"}
FIRST = {n for n, v in CHOSEN.items() if v == "最初の版"}
LEVEL = dict(alert=-19, chase=-22, attack=-18, hurt=-18, death=-23)   # 鳴っている部分の平均音量。男女で同じにする
def active(m):
    """鳴っている部分（一番大きい所から 15dB 以内）の平均音量"""
    k = kweight(m)**2; h = int(.02*SR); e = k[:len(k)//h*h].reshape(-1, h).mean(1); return 10*np.log10(e[e > e.max()*10**-1.5].mean())
def bright(m):
    """4kHz より上の量（dB）。距離が遠いほど小さくなる"""
    F, Q = signal.welch(m, SR, nperseg=2048); return 10*np.log10(Q[(F > 4000) & (F < 14000)].sum()/Q[(F > 150) & (F < 4000)].sum())
def tail(m):
    """最後に大きく鳴った所から 30dB 下がるまでの秒数（響きの長さの目安）"""
    h = 441; e = 20*np.log10(np.sqrt((m[:len(m)//h*h].reshape(-1, h)**2).mean(1))+1e-7); i = np.flatnonzero(e > e.max()-6)[-1]; j = np.flatnonzero(e[i:] < e.max()-36); return round((j[0] if len(j) else len(e)-i)*.01, 2)
def shelf(m, db): return m+(10**(db/20)-1)*signal.sosfiltfilt(signal.butter(1, 4000, "hp", fs=SR, output="sos"), m)
def clean(name, i, m):
    """最初の版の、途中から始まる所と終わりだけを整える"""
    if name == "inf_f_chase":
        if i == 3: m = m[:int(2.74*SR)]   # 最後の途切れた一息を外す
        if i == 2: t = np.arange(len(m))/SR; m = m*10**(np.interp(t, [.5,.68], [-8,0])/20)   # 一息目だけが 15dB 以上大きいので下げる（間の静かな所で戻す）
        return fades(m, .03, .15)
    return fades(m, .012 if np.abs(m[:441]).max() > .2*np.abs(m).max() else .002, .03)
def settle(rows):
    """rows から選ばれなかった版を除き、選ばれた版を書き出す"""
    from audit import read
    gone = json.loads((ROOT/"SourceAssets/audio/retired/retired.json").read_text()); rows = [r for r in rows if r["name"] not in FIRST]; todo = []
    for r in gone:
        if r["name"] not in FIRST: continue
        src = ROOT/r["file"]; dst = OUT/("Body" if r["name"].startswith("body") else "Infected")/src.name; r = dict(r, file=str(dst.relative_to(ROOT)), group="chosen", loop=False); rows.append(r)
        mt = src.with_name(src.name+".meta"); md = dst.with_name(dst.name+".meta")
        if mt.exists() and not md.exists(): md.write_bytes(mt.read_bytes())   # Unity の番号を最初の版のまま保つ
        if r["name"] == "body_shiver": dst.write_bytes(src.read_bytes()); continue   # 震えは一切変えない
        todo.append((r, clean(r["name"], int(src.stem[-2:]), read(src))))
    for r in rows:
        if r["name"] in CHOSEN and r["name"] not in FIRST: r["group"] = "chosen"; todo.append((r, read(ROOT/r["file"])))
    log = []
    for s in "mf":
        T = [(r, m) for r, m in todo if r["name"].startswith(f"inf_{s}_")]; mid = float(np.median([bright(m) for _, m in T]))
        for r, m in T:
            b = bright(m); d = float(np.clip((mid-b)*.7, -3.5, 3.5)); y = shelf(m, d); lv = LEVEL[r["name"].split("_")[2]]; g = lv-active(y); y = y*10**(g/20)
            y = limit(y); f = ROOT/r["file"]; wav(f, fades(y, .001, .004)); log.append((f.stem, "音量", round(active(m),1), "→", round(active(y),1), "高い音", round(b,1), "→", round(bright(y),1), "響き", tail(y), "最大", round(20*np.log10(np.abs(y).max()),1)))
    return rows, log
