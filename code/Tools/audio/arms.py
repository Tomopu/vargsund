"""銃10丁の仕上げ。build2.py arms で、この分だけを作り直す。
銃声は The Free Firearm Sound Library（CC0）の、近い録音と中距離の録音を、破裂の時刻をそろえて重ねる（本人が選んだ「本物②」）。合成の破裂や低音は足さない。
加工は、低い揺れ取り、低い側の量、破裂の後の鋭い小さな音を弱める、頭の山の抑え（最大9dB）、終わりの消し方だけ。
連射は、できた1発を時間で2つに分ける: auto（頭）+ tail（残りの反響）= 元の1発。"""
import json, shutil, subprocess, numpy as np
from scipy import signal
from scipy.ndimage import median_filter, maximum_filter1d, uniform_filter1d
from build import ROOT, OUT, hp, limit, wav
from measure import load, SR
from real_shots import rd, fires, add, L1, lv, narrow
LIBN = "The Free Firearm Sound Library（CC0）"
# 近い録音の番目, 中距離の録音の番目, 近い側 dB, 中距離側 dB, 低い側(150Hz以下)の増減 dB, 使う元
GUN = {"pistol9":("Walther PPQ/X_39P","Walther PPQ/X_31P",0,-2,0), "pistol_45":("1911/A_42P","1911/A_34P",0,-3,2), "revolver":("Smith & Wesson 642/V_27P","Smith & Wesson 642/V_22P",0,-1,4),
 "smg":("Carl Gustav M45/G_31P","Carl Gustav M45/G_20P",0,-2,0), "shotgun_pump":("Nova/O_21P","Nova/O_17P",0,-1,2), "shotgun_double":("Mossberg/N_30P","Mossberg/N_26P",0,0,4),
 "rifle308":("Tikka/W_29P","Tikka/W_24P",0,-2,0), "sniper":("1917/B_24P","1917/B_16P",0,0,4), "assault_ak":("AK-47/C_28P","AK-47/C_31P",0,-2,0), "assault_ar":("AR-15/D_32P","AR-15/D_24P",0,-2,-1)}
TAKES = [(0,0,1,1),(1,1,1,1),(0,1,.985,1.015),(1,0,1.02,.985),(2,0,.99,1.01)]   # 近い番目, 中距離の番目, それぞれの高さ
GAP = {"smg":.075,"assault_ak":.1,"assault_ar":.08}
RED = 9.; CEIL_DB = -1.5

def soften(y, a=.12, over=5.):
    """破裂から a 秒より後の、鋭い小さな音（着弾や近い物の反射）だけを、まわりの大きさ+over dB まで下げる。高い側だけに効かせ、反響の低い揺れは残す"""
    hi = signal.sosfiltfilt(signal.butter(2, 1800, "hp", fs=SR, output="sos"), y, axis=0); h = 44; n = len(y)//h
    e = 20*np.log10(np.sqrt((hi[:n*h]**2).mean(1).reshape(-1, h).mean(1))+1e-7); base = median_filter(e, 121); cut = np.maximum(0, e-base-over); cut[:int(a*SR/h)] = 0; cut = np.minimum(cut, 30)
    g = 10**(-uniform_filter1d(maximum_filter1d(cut, 9), 5)/20); g = np.interp(np.arange(len(y)), np.arange(n)*h+h/2, g); return y-hi*(1-g[:,None]), float(cut.max())
def take(f, i, sec=4., pitch=1.):
    """i 番目の1発を、反響が背景に埋もれる所か、次の物音（薬室の操作、次の発砲）の手前まで切り出す"""
    x = hp(rd(f), 38); o = fires(f); i %= len(o); a = int(o[i]*SR); b = min(len(x), int((o[i+1]-.12)*SR) if i+1 < len(o) else len(x), a+int(sec*SR)); y = x[max(0,a-int(.02*SR)):b]
    m = np.abs(y).max(1); j = int(np.argmax(m[:int(.05*SR)] > .15*m[:int(.05*SR)].max())); y = y[max(0,j-int(.002*SR)):]; h = 2205; n = len(y)//h
    D = lambda z: 20*np.log10(np.sqrt((z[:n*h]**2).mean(1).reshape(-1,h).mean(1))+1e-7); e, u = D(y), D(hp(y, 2500)); z = hp(rd(f), 38); k = len(z)//h; fl = np.percentile(20*np.log10(np.sqrt((z[:k*h]**2).mean(1).reshape(-1,h).mean(1))+1e-7), 8); end = n
    for k in range(20, n):
        if e[k:k+4].max() < fl+3: end = min(n, k+4); break
        if k*h/SR > 1.9 and u[k] > np.median(u[k-8:k-1])+6: end = k-1; break
    y = y[:end*h]; q = min(int(.9*SR), len(y)//2); y = y.copy(); y[-q:] *= np.cos(np.linspace(0, np.pi/2, q))[:,None]**2; k = int(.0005*SR); y[:k] *= np.linspace(0,1,k)[:,None]
    y, cut = soften(y); 
    if pitch != 1: y = signal.resample(y, int(len(y)/pitch))
    return y, cut
def shelf(y, db, f=150):
    if not db: return y
    return y+signal.sosfiltfilt(signal.butter(1, f, fs=SR, output="sos"), y, axis=0)*(10**(db/20)-1)
def shots():
    out = {}
    for g, (n, m, dn, dm, low) in GUN.items():
        T = TAKES if len(fires(n)) > 2 else TAKES[:4]; out[g] = []
        for a, c, p, q in T:
            (x, _), (y, k) = take(n, a, 3.6, p), take(m, c, 4.2, q); out[g].append((shelf(add((0, lv(narrow(x), -18+dn)), (0, lv(narrow(y, .8), -18+dm))), low), f"{n.split('/')[1]}#{a%len(fires(n))+1}+{m.split('/')[1]}#{c%len(fires(m))+1}", round(k,1)))
    return out
def even(Y, red=RED):
    """音の組を同じ大きさにそろえる。頭の山の抑えが red dB を超えない、いちばん大きい所"""
    t = min(L1(y)-(20*np.log10(np.abs(y).max())-CEIL_DB-red) for y in Y); Z = [limit(lv(y, t)) for y in Y]; s = min(map(L1, Z)); return [lv(z, s) for z in Z], s
def ir(sec, tau, lo, hi, seed, attack=0.):
    r = np.random.default_rng(seed); n = int(sec*SR); t = np.arange(n)/SR; x = signal.sosfilt(signal.butter(2, [lo, hi], "bp", fs=SR, output="sos"), r.standard_normal((n, 2)), axis=0)*np.exp(-t/tau)[:,None]
    return x*(np.minimum(1, t/attack)[:,None] if attack else 1)/np.sqrt((x**2).sum(0))
def conv(y, h): return np.stack([signal.fftconvolve(y[:,c], h[:,c]) for c in (0,1)], 1)
def far(y, stage, seed):
    """中距離の録音を遠ざける。高い音を削り、頭を丸め、反響を長くする"""
    fc, order, wet, tau, soft, sec = {100:(4200,1,-7,.35,.002,3.4),300:(1700,1,-2,.6,.008,4.4),800:(700,2,3,.95,.03,5.6)}[stage]
    d = signal.sosfilt(signal.butter(order, fc, fs=SR, output="sos"), y, axis=0); k = np.hanning(max(3, int(soft*SR))); d = np.stack([signal.fftconvolve(c, k/k.sum()) for c in d.T], 1)
    w = conv(d, ir(sec, tau, 45, fc*1.3, seed, .02+soft)); w = lv(w, L1(d)+wet); z = add((0, d), (.012, w))[:int(sec*SR)]; q = int(sec*.45*SR); z[-q:] *= np.cos(np.linspace(0, np.pi/2, q))[:,None]**2; return hp(z, 40)
def indoor(y, seed, tau, size):
    """木の部屋。壁・床・天井の早い反射と、短く強い響き"""
    r = np.random.default_rng(seed); d = y[:int(.3*SR)].copy(); q = int(.2*SR); d[-q:] *= np.cos(np.linspace(0, np.pi/2, q))[:,None]**2; p = [(0, d)]
    for k in range(7): t = size*(.004+.0042*k)*r.uniform(.85, 1.15); e = signal.sosfilt(signal.butter(1, 5200-450*k, fs=SR, output="sos"), d, axis=0); s = r.uniform(.5, 1); p.append((t, e*np.array([s, 1.5-s])*10**(-(7+1.6*k)/20)))
    w = conv(d, ir(1.1, tau, 110, 4600, seed+50, .003)); w = lv(w, L1(d)-2.5); z = add(*p, (.006, w))[:int(.95*SR)]; q = int(.4*SR); z[-q:] *= np.cos(np.linspace(0, np.pi/2, q))[:,None]**2; return z
def ogg(b, name, y, src, k, q=6, cut=None):
    y = y.copy(); y[0] = y[-1] = 0; tmp = b.RET.parent/"_arms.wav"; f = OUT/f"Weapons/{name}_{k:02d}.ogg"
    for _ in range(4):   # 圧縮すると頭の山が少しはみ出すので、書いた後の最大値が -1.4dB に収まるまで下げる
        wav(tmp, y); subprocess.run(["ffmpeg","-v","error","-y","-i",str(tmp),"-c:a","vorbis","-strict","-2","-q:a",str(q),str(f)], check=True); over = 20*np.log10(np.abs(load(f)).max())+1.4
        if over <= 0: break
        y = y*10**(-(over+.1)/20)
    b.rows.append(dict(name=name, file=str(f.relative_to(ROOT)), source=src, id=LIBN, prompt="本物の録音。生成していない", at=0, limited=0, loop=False, group="arms"))
def retire(b):
    """合成入りの前の銃声と、短く切れていた空撃ちを retired へ移す"""
    rj = b.RET/"retired.json"; gone = json.loads(rj.read_text()); old = json.loads((ROOT/"SourceAssets/audio/built.json").read_text())
    for r in old:
        if not (r.get("group") == "guns" or (r["name"] == "wpn_dry_fire" and "group" not in r)): continue
        p = ROOT/r["file"]; t = b.RET/p.name
        if p.exists() and not t.exists():
            shutil.move(p, t); m = p.with_name(p.name+".meta")
            if m.exists() and r["name"] != "wpn_dry_fire": shutil.move(m, b.RET/m.name)   # 空撃ちは同じ名前で置き換えるので、設定は残す
        if t.exists() and not any(q["file"] == str(t.relative_to(ROOT)) for q in gone): gone.append(dict(r, file=str(t.relative_to(ROOT))))
    rj.write_text(json.dumps(gone, ensure_ascii=False, indent=1))
# 再装填: 部位 → (元の番号, 始, 終)。x_<銃>_<部位>_番号 を使う
OPS = {"pistol9_mag_out":((1,.22,.62),(3,.4,.95),(4,.42,.98)),"pistol9_mag_in":((2,.3,.8),(4,.24,.72),(3,.7,1.)),"pistol_45_mag_out":((1,0,.8),(2,0,.95)),"pistol_45_mag_in":((1,.15,.62),(2,.1,.6),(3,.12,.5)),"pistol_45_rack":((1,0,.95),(2,0,1.),(4,.05,1.18)),
 "smg_mag_out":((1,0,.5),(2,0,.55),(3,0,.6)),"smg_mag_in":((2,.12,.65),(3,.25,.75),(4,.28,.9)),"smg_rack":((1,.3,.95),(3,.3,.98)),
 "assault_ak_mag_out":((2,.12,.98),(3,0,.6),(4,.1,.7)),"assault_ak_mag_in":((1,.06,.75),(2,.33,.85),(3,.38,.95)),"assault_ak_rack":((2,.48,1.1),(1,.35,.75),(3,.02,.5)),
 "assault_ar_mag_out":((1,.18,.5),(3,.3,.75)),"assault_ar_mag_in":((3,.45,.95),(4,.58,.98),(2,.76,1.)),"assault_ar_rack_b":((1,.06,1.1),(2,.08,.85),(4,.05,1.1)),
 "revolver_open":((2,.3,.8),(4,.33,.74),(3,.48,.74)),"revolver_eject":((1,.64,1.1),(3,.36,.85),(4,.68,1.1)),"revolver_load_b":((1,.56,.94),(2,.7,.95),(3,.25,.5),(4,.1,.6)),"revolver_close_b":((1,.13,.5),(2,.24,.55),(4,.25,.48)),"revolver_hammer":((3,.42,.64),(4,.28,.6)),
 "shotgun_pump_load":((1,.18,.78),(2,.22,.78),(3,0,.76),(4,.16,.72)),"shotgun_double_open":((1,.25,.65),(2,.35,.95),(3,.14,.75),(4,.14,.7)),"shotgun_double_eject":((1,.12,1.),(2,.27,1.),(4,.12,.98)),"shotgun_double_load":((1,0,.5),(3,.02,.5),(4,.05,.66)),"shotgun_double_close":((4,0,.85),(1,0,.85)),
 "rifle308_bolt_open":((1,.4,.85),(2,.36,.8),(3,.28,.75)),"rifle308_bolt_close":((1,.12,.66),(2,.14,.62),(3,.03,.7)),"rifle308_load":((1,.2,.7),(2,.5,.75),(3,.12,.62),(4,.38,.68)),"sniper_bolt_open":((1,.15,.98),(2,.12,.98),(3,.3,.95)),"sniper_bolt_close":((1,.35,.75),(2,.36,.8),(4,.32,.8)),
 "casing_dirt":((1,.03,.4),(3,.12,.45),(4,0,.35),(2,0,.35)),"casing_wood":((1,.12,1.05),(2,.12,1.2),(3,.03,1.),(4,.02,.98)),"casing_stone":((1,.13,.55),(2,.01,.4),(3,.22,.7),(4,.34,.78)),"shell_drop":((1,.04,.65),(2,.22,.7),(3,.18,.72),(4,.14,.72))}
LV = {"casing_dirt":-30,"casing_wood":-26,"casing_stone":-27,"shell_drop":-25,"revolver_hammer":-24,"revolver_load":-24,"rifle308_load":-22,"shotgun_double_load":-23,"shotgun_double_close":-17}
def build(b, dry=False):
    if not dry: retire(b)
    for k, P in OPS.items():
        n = k.removesuffix("_b"); n = n if n == "shell_drop" else n; b.put("wpn_"+n, "Weapons", [b.C(lambda i=i, s=s, e=e: b.g(f"x_{k}_{i:02d}", s, e, 90)) for i, s, e in P], LV.get(n, -20), "arms", .06, 6, -40, -52)
    b.put("wpn_pistol9_rack", "Weapons", [b.C(lambda i=i: b.g(f"wpn_c_slide_{i:02d}", cut=120)) for i in (1,2,3,4)], -20, "arms", .06, 6, -40, -52)
    dr = ((1,.0,.4,.53,.86),(2,.0,.36,.71,.99),(3,.0,.34,.41,.72),(4,.0,.36,.5,.86))   # 前半=引き金と撃鉄, 後半=戻る音
    b.put("wpn_dry_fire", "Weapons", [b.C(lambda i=i, s=s, e=e: b.g(f"wpn_dry_fire_{i:02d}", s, e, 120)) for i, s, e, _, _ in dr], -21, "arms", .06, 6, -40, -58)
    b.put("wpn_dry_fire_long", "Weapons", [b.C(lambda i=i, s=s, e=e: b.g(f"wpn_dry_fire_{i:02d}", s, e, 70, .86)) for i, _, _, s, e in dr], -20, "arms", .06, 6, -42, -58)
    if dry: return
    S = shots(); flat = [(g, y, s, k) for g in S for y, s, k in S[g]]; Z = []; cnt = {}
    for g in S: q, lev = even([y for y, _, _ in S[g]]); Z += q; print(f"{g} 大きさ {lev:.1f}")   # 同じ銃の中だけそろえる。銃どうしの差は catalog.json の volume で付ける
    for (g, _, s, k), z in zip(flat, Z):
        cnt[g] = i = cnt.get(g, 0)+1; ogg(b, f"wpn_{g}_shot", z, s, i); print(f"{g:15}{i} {len(z)/SR:.2f}秒 {s} 弱めた鋭い音 {k}dB")
        if g in GAP:   # 1発を、頭と残りの反響に分ける。足すと元に戻る
            T = int(GAP[g]*1.5*SR); F = int(.24*SR); w = np.ones(len(z)); w[T:T+F] = np.cos(np.linspace(0, np.pi/2, F))**2; w[T+F:] = 0; ogg(b, f"wpn_{g}_auto", (z*w[:,None])[:T+F], s, i); ogg(b, f"wpn_{g}_tail", (z*(1-w)[:,None])[T:], s, i)
    FAR = {"pistol":("Walther PPQ/X_31P","1911/A_34P","Smith & Wesson 642/V_22P"),"rifle":("Tikka/W_24P","AK-47/C_31P","1917/B_16P"),"shotgun":("Nova/O_17P","Mossberg/N_26P","Model 12/K_17P")}
    for j, (fam, F) in enumerate(FAR.items()):
        for st in (100, 300, 800):
            Q, _ = even([far(narrow(take(f, 0, 4.)[0], .8), st, 10*j+k+st) for k, f in enumerate(F)], 6)
            for k, (f, q) in enumerate(zip(F, Q), 1): ogg(b, f"wpn_far_{fam}_{st}", q, f.split("/")[1]+"#1", k, 4)
    IN = {"pistol":(("Walther PPQ/X_39P",0),("Walther PPQ/X_39P",1),("1911/A_42P",0),("Smith & Wesson 642/V_27P",1)),"rifle":(("Tikka/W_29P",0),("AK-47/C_28P",1),("AR-15/D_32P",0),("1917/B_24P",1)),"shotgun":(("Nova/O_21P",0),("Mossberg/N_30P",0),("Nova/O_21P",1),("Mossberg/N_30P",1))}
    for j, (fam, F) in enumerate(IN.items()):
        Q, _ = even([indoor(narrow(take(f, i, 1.5)[0]), 70+10*j+k, .085 if fam == "pistol" else .1, 1.2) for k, (f, i) in enumerate(F)])
        for k, ((f, i), q) in enumerate(zip(F, Q), 1): ogg(b, f"wpn_indoor_{fam}", q, f"{f.split('/')[1]}#{i+1}", k)
    def seg(f, s, e): y = hp(rd(f), 220)[int(s*SR):int(e*SR)].copy(); a, z = int(.012*SR), int(.035*SR); y[:a] *= np.linspace(0,1,a)[:,None]; y[-z:] *= np.cos(np.linspace(0,np.pi/2,z))[:,None]**2; return narrow(y)
    P = [((("Model 12/K_22P",4.205,4.39),("Model 12/K_22P",4.705,4.885)),.25), ((("Model 12/K_22P",3.27,3.425),("Model 12/K_22P",4.705,4.885)),.22), ((("Model 12/K_17P",3.09,3.2),("Model 12/K_17P",3.9,4.05)),.2)]
    Q, _ = even([add((0, lv(seg(*a), -20)), (t, lv(seg(*c), -18))) for (a, c), t in P], 6)
    for k, (((a, c), _), q) in enumerate(zip(P, Q), 1): ogg(b, "wpn_pump", lv(q, min(L1(q), -18)), f"{a[0].split('/')[1]} {a[1]}〜{a[2]}秒+{c[1]}〜{c[2]}秒", k)
