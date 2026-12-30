"""元ファイル（SourceAssets/audio/raw）→ ゲーム用（Assets/_Project/Audio）。
短い音: モノラル WAV 44.1kHz 16bit。ループ: OGG（環境音はステレオ、体の音はモノラル）。再生はしない。"""
import json, pathlib, subprocess, wave, shutil, numpy as np
from scipy import signal
from measure import load, onsets, SR
ROOT = pathlib.Path(__file__).resolve().parents[2]
RAW, OUT = ROOT/"SourceAssets/audio/raw", ROOT/"Assets/_Project/Audio"
CEIL = 10**(-1.5/20)
G = json.loads((ROOT/"SourceAssets/audio/manifest.json").read_text())
ID = {r["file"][:-4]: r for r in G}

# 名前: (フォルダ, 元, 種類, 低域カットHz, 目標音量dB, 最長秒, 最大個数)
# 種類 one=1ファイル1音  split=音のまとまりごとに切り分け  first=最初のまとまりだけ
T = lambda n, *k: [f"{n}_{i:02d}" for i in k]
C = {}
for s in ("dirt", "grass", "gravel", "wood"):
    walk = T("foot_grass_walk_b",1,2,3) if s == "grass" else T(f"foot_{s}_walk",1,2)
    C[f"foot_{s}_walk"] = ("Footsteps", walk, "split", 60, -20, .5, 6)
    C[f"foot_{s}_run"] = ("Footsteps", T(f"foot_{s}_run",1,2), "split", 60, -18, .34, 6)
C["foot_water_walk"] = ("Footsteps", T("foot_water_walk",1,2,3), "split", 80, -19, .75, 6)
for g in "mf":
    for k, kind, ln, lv in (("idle","one",3.5,-22),("alert","one",1.3,-16),("chase","one",3,-18),("attack","one",1.2,-15),("hurt","split",.5,-16),("death","one",2.8,-18)):
        C[f"inf_{g}_{k}"] = ("Infected", T(f"inf_{g}_{k}",*range(1,4 if k=="death" else 5)), kind, 80, lv, ln, 4)
    C[f"body_{g}_cough"] = ("Body", T(f"body_{g}_cough",1,2,3,4), "one", 80, -17, 1.6, 4)
C.update({
 "wpn_pistol_shot": ("Weapons", T("wpn_pistol_shot_b",1,2,3,4), "one", 40, -9, 1.4, 4),
 "wpn_rifle_shot": ("Weapons", T("wpn_rifle_shot_b",1,2,3,4), "one", 35, -8, 2.1, 4),
 "wpn_dry_fire": ("Weapons", T("wpn_dry_fire",1,2,3,4), "first", 120, -20, .3, 3),
 "wpn_pistol_reload": ("Weapons", T("wpn_pistol_reload",1,2,3), "one", 80, -18, 2.5, 3),
 "wpn_rifle_bolt": ("Weapons", T("wpn_rifle_bolt",1,2,3), "one", 80, -18, 1.8, 3),
 "wpn_rifle_load": ("Weapons", T("wpn_rifle_load",1,2,4), "one", 100, -20, .6, 3),
 "wpn_axe_swing": ("Weapons", T("wpn_axe_swing",1,2,3,4), "one", 90, -19, .7, 4),
 "wpn_bat_swing": ("Weapons", T("wpn_bat_swing",1,2,4)+T("wpn_bat_swing_b",2), "one", 180, -20, .5, 4),
 "wpn_axe_hit_body": ("Weapons", T("wpn_axe_hit_body",1,2,3,4), "one", 60, -15, .5, 4),
 "wpn_axe_hit_wood": ("Weapons", T("wpn_axe_hit_wood",1,2,3,4), "one", 60, -15, .5, 4),
 "wpn_bat_hit_body": ("Weapons", T("wpn_bat_hit_body",1,2,3,4), "one", 60, -15, .5, 4),
 "body_vomit": ("Body", T("body_vomit",1,2,3), "one", 80, -17, 3, 3),
 "body_shiver": ("Body", T("body_shiver",1,2,3), "one", 120, -22, 4, 3),
 "body_drink": ("Body", T("body_drink",1,2), "one", 70, -20, 3, 2),
 "body_eat": ("Body", T("body_eat",1,2), "one", 80, -21, 3, 2),
 "body_bandage": ("Body", T("body_bandage",1,2), "one", 100, -21, 3, 2),
 "body_cloth_tear": ("Body", T("body_cloth_tear",2,3), "one", 100, -19, 1.3, 2),
 "obj_door_open": ("Objects", T("obj_door_open_b",1,2,3,4), "one", 80, -19, 2.5, 3),
 "obj_door_close": ("Objects", T("obj_door_close",1,2,3), "one", 50, -16, 1.2, 3),
 "obj_door_locked": ("Objects", T("obj_door_locked",1,2), "one", 70, -19, 1.2, 2),
 "obj_cupboard": ("Objects", T("obj_cupboard",1,2,3), "one", 70, -19, 1, 3),
 "obj_can_open": ("Objects", T("obj_can_open",1,2), "one", 80, -19, 2.4, 2),
 "obj_can_pick": ("Objects", T("obj_can_pick_b",1,2,4), "one", 150, -21, .45, 3),
 "obj_bag_open": ("Objects", T("obj_bag_open",1,2,3), "one", 90, -21, 1.2, 3),
 "obj_pickup": ("Objects", T("obj_pickup",1,2,3,4), "one", 100, -22, .7, 4),
 "obj_match": ("Objects", T("obj_match_b",1,2,3,4), "one", 90, -20, 1.0, 3),
 "ui_tap": ("UI", T("ui_tap",1,2,3,4), "peak", 250, -28, .12, 3),
 "ui_page": ("UI", T("ui_page",1,2,3,4), "one", 200, -28, .7, 3),
 "ui_confirm": ("UI", T("ui_confirm",1,2,4), "peak", 200, -26, .16, 3),
 "ui_deny": ("UI", T("ui_deny_b",2,3), "one", 120, -26, .45, 2),
})
# ループ: (フォルダ, 元, 低域カット, 平均音量dB, つなぎの重ね秒, ステレオか)
LOOPS = {
 "amb_forest_wind": ("Ambience", "amb_forest_wind_01", 45, -26, 2, True), "amb_rain_out": ("Ambience", "amb_rain_out_02", 60, -26, 2, True),
 "amb_rain_in": ("Ambience", "amb_rain_in_01", 60, -26, 2, True), "amb_waves": ("Ambience", "amb_waves_01", 45, -24, 2, True),
 "amb_night_forest": ("Ambience", "amb_night_forest_01", 60, -30, 2, True), "amb_campfire": ("Ambience", "amb_campfire_01", 100, -26, 1.5, True),
 "amb_cabin_creak": ("Ambience", "amb_cabin_creak_02", 50, -28, 2, True),
 "body_breath_loop": ("Body", "body_breath_loop_01", 90, -24, .02, False), "body_heart_loop": ("Body", "body_heart_loop_01", 28, -22, .02, False)}

def kweight(m):
    """BS.1770 に近い重み（低音を軽く、高音を少し重く数える）"""
    b, a = signal.butter(2, 60, "hp", fs=SR); h = signal.lfilter(b, a, m)
    b2, a2 = signal.butter(1, 1500, "hp", fs=SR); return h + .58*signal.lfilter(b2, a2, h)
def loud(m, win=.1):
    k = kweight(m)**2; n = min(int(win*SR), len(k)); c = np.concatenate([[0], np.cumsum(k)])
    return 10*np.log10((c[n:]-c[:-n]).max()/n + 1e-12)
def mono(x):
    L, R = x.T; c = np.corrcoef(L, R)[0,1] if L.std() and R.std() else 1
    if c < .5: return (L if (L**2).sum() > (R**2).sum() else R).copy()   # 混ぜると打ち消し合うので大きい側を使う
    return x.mean(1)
def hp(x, f): return signal.sosfiltfilt(signal.butter(2, f, "hp", fs=SR, output="sos"), x, axis=0)
def limit(m, ceil=CEIL):
    """先読み 2ms の簡易リミッタ"""
    from scipy.ndimage import minimum_filter1d, uniform_filter1d
    need = np.minimum(1, ceil/np.maximum(np.abs(m) if m.ndim == 1 else np.abs(m).max(1), 1e-9))
    g = uniform_filter1d(minimum_filter1d(need, 265), 133)
    y = m*(g if m.ndim == 1 else g[:,None]); return np.clip(y, -ceil, ceil)
def trim(m, start=-32, end=-48, pre=.006):
    e = signal.sosfiltfilt(signal.butter(1, 60, fs=SR, output="sos"), np.abs(m)); e = np.maximum(e, 0); pk = e.max()
    i = np.flatnonzero(e > pk*10**(start/20)); j = np.flatnonzero(e > pk*10**(end/20))
    return m[max(0, i[0]-int(pre*SR)): min(len(m), j[-1]+int(.02*SR))]
def fades(m, fin=.003, fout=.05):
    m = m.copy(); a = max(8, int(fin*SR)); b = min(len(m)//2, int(fout*SR))
    m[:a] *= np.linspace(0,1,a); m[-b:] *= np.cos(np.linspace(0,np.pi/2,b))**2; m[0] = m[-1] = 0; return m
QUIET_START = ("reload","bolt","can_open","cloth","door_open","match")   # 小さな前触れを残す
def level(m, target, most=6):
    g = target-loud(m); m = m*10**(g/20); over = 20*np.log10(np.abs(m).max()/CEIL)
    if over > most: m = m*10**(-(over-most)/20)   # リミッタで削るのは most dB まで。残りは音量を下げる
    return limit(m), max(0, min(over, most))
def split(m, maxlen, gap):
    o = [k*int(SR*.01) for k in onsets(m, gap=gap, drop=16)]; out = []
    for n, s in enumerate(o):
        e = min(s+int(maxlen*SR), o[n+1]-int(.03*SR) if n+1 < len(o) else len(m))
        if e-s > .12*SR: out.append((s, m[max(0, s-int(.012*SR)):e]))
    return out
def wav(p, m):
    d = np.random.default_rng(1).uniform(-.5,.5,(2,)+m.shape).sum(0)   # ディザ
    q = np.clip(np.round(m*32767+d*(np.abs(m)>0)), -32768, 32767).astype("<i2")
    with wave.open(str(p), "wb") as w: w.setnchannels(1 if m.ndim==1 else m.shape[1]); w.setsampwidth(2); w.setframerate(SR); w.writeframes(q.tobytes())

def main():
    rows = []
    for name, (folder, src, kind, cut, target, maxlen, count) in C.items():
        cand = []
        for s in src:
            m = hp(mono(load(RAW/f"{s}.mp3")), cut)
            if kind == "one": cand.append((s, 0, trim(m, -50 if any(q in name for q in QUIET_START) else -32)))
            elif kind == "peak":   # いちばん大きい瞬間の直前から。押してすぐ鳴るように
                k = int(np.argmax(np.abs(m))); cand.append((s, k/SR, m[max(0, k-int(.008*SR)):k+int(maxlen*SR)]))
            else:
                parts = split(m, maxlen, .28 if "walk" in name else .2)
                if kind == "first": parts = parts[:1]
                cand += [(s, a/SR, trim(p, end=-40)) for a, p in parts]
        cand = [(s, a, p[:int(maxlen*SR)]) for s, a, p in cand if len(p) > .04*SR]
        if kind == "split" and len(cand) > count:   # 音量と長さが中央値に近い順に選ぶ（そろった組にする）
            L = np.array([loud(p) for *_, p in cand]); D = np.array([len(p)/SR for *_, p in cand])
            sc = np.abs(L-np.percentile(L, 65))/4+np.abs(D-np.median(D))/.12
            cand = [cand[i] for i in sorted(np.argsort(sc)[:count])]
        cand = cand[:count]; d = OUT/folder; d.mkdir(parents=True, exist_ok=True)
        for n, (s, at, p) in enumerate(cand, 1):
            fout = min(.35*len(p)/SR, .25 if kind == "one" and maxlen > .5 else .08)
            y, red = level(fades(p, .003, fout), target, 9 if "shot" in name else 6); y = fades(y, .001, .004)
            f = d/f"{name}_{n:02d}.wav"; wav(f, y)
            rows.append(dict(name=name, file=str(f.relative_to(ROOT)), source=s, id=ID[s]["id"], at=round(at,2), prompt=ID[s]["prompt"], limited=round(red,1), loop=False))
    for name, (folder, s, cut, target, xf, stereo) in LOOPS.items():
        x = load(RAW/f"{s}.mp3"); x = x if stereo else mono(x)[:,None]
        if stereo: x = x[:(len(x)-int(xf*SR))//1024*1024+int(xf*SR)]   # できあがりを 1024 の倍数にする
        x = np.concatenate([x, x, x]); n = len(x)//3; x = hp(x, cut)[n:2*n]   # 輪としてフィルタ
        if "heart" in name: x = x/np.abs(x).max(); x = hp(np.tile(x+.5*np.tanh(6*x)*np.abs(x), (3,1)), 40)[n:2*n]   # 倍音を足し、小さいスピーカーでも聞こえるようにする
        c = int(xf*SR); t = np.linspace(0, np.pi/2, c)[:,None]; y = x[:-c].copy(); y[:c] = x[:c]*np.sin(t)+x[-c:]*np.cos(t)
        k = np.sqrt(np.mean([np.mean(kweight(ch)**2) for ch in y.T])); y = y*10**(target/20)/k
        three = np.concatenate([y]*3); y = limit(three)[len(y):2*len(y)]; y = y if stereo else y[:,0]
        d = OUT/folder; d.mkdir(parents=True, exist_ok=True); tmp = d/"_tmp.wav"; f = d/f"{name}.ogg"; wav(tmp, y)
        if not stereo:   # 拍のある短いループは、つなぎ目を正確に保つため WAV のまま
            f = d/f"{name}.wav"; tmp.rename(f)
        # ffmpeg 内蔵の vorbis は2chだけ対応
        if stereo: subprocess.run(["ffmpeg","-v","error","-y","-i",str(tmp),"-ac","2","-c:a","vorbis","-strict","-2","-q:a","6",str(f)], check=True); tmp.unlink()
        rows.append(dict(name=name, file=str(f.relative_to(ROOT)), source=s, id=ID[s]["id"], at=0, prompt=ID[s]["prompt"], limited=0, loop=True, samples=len(y)))
    (ROOT/"SourceAssets/audio/built.json").write_text(json.dumps(rows, ensure_ascii=False, indent=1)); print(len(rows), "個")
if __name__ == "__main__": main()
