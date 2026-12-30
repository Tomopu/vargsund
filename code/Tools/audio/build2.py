"""追加分と作り直し分を組み立てる。build.py の後に実行する。
外す音は消さずに SourceAssets/audio/retired へ移す（.meta も一緒に）。再生はしない。"""
import json, shutil, sys, subprocess, functools, numpy as np
from scipy import signal
from build import ROOT, RAW, OUT, ID, mono, hp, trim, fades, level, split, limit, loud, kweight, wav
from measure import load, SR
from voices import CHOSEN, FIRST, settle
import soda, play, arms, sea
RET = ROOT/"SourceAssets/audio/retired"
SUP = ROOT/"SourceAssets/audio/superseded"
rng = np.random.default_rng(20)
RETIRE = ["inf_m_idle","inf_f_idle","inf_m_alert","inf_f_alert","inf_m_chase","inf_f_chase","inf_m_attack","inf_f_attack","inf_m_hurt","inf_f_hurt","inf_m_death","inf_f_death",
          "foot_water_walk","wpn_pistol_shot","body_shiver","body_bandage","body_breath_loop","obj_can_pick","ui_page","wpn_dry_fire"]
rows, src_used = [], []

@functools.lru_cache(None)
def raw(n): return mono(load(RAW/f"{n}.mp3"))
MAX_LIFT, MIN_SNR = 12, 25   # 部品の歯止め: 元の一番大きい音からの持ち上げは 12dB まで、背景との差は 25dB 以上
# 鳴り続ける素材で、静かな所が無く背景を測れない（持ち上げは 0dB で、雑音の拡大は起きない）。画像で確かめて例外にした
CONT = {"inf_c_attack_03","inf_c_attack_04","part_fizz_02","part_fizz_03","eat_raw_open_01","body_c_breath_01","e_sizzle_01","e_sizzle_03"}
faults = []
def rms10(x): n = 441; k = max(1, len(x)//n); return np.sqrt((x[:k*n].reshape(k, -1)**2).mean(1)+1e-14)
@functools.lru_cache(None)
def ground(n, cut):
    """元のファイルの最大値と、背景の大きさ（静かな方から 5%。完全な無音は除く）"""
    x = hp(raw(n), cut); e = rms10(x); e = e[e > 1e-5]; return np.abs(x).max(), np.percentile(e, 5) if len(e) else 1e-6
def guard(n, m, cut, where):
    """小さすぎる区間を持ち上げて雑音を大きくしないための確認。下回ったら記録し、main が書き出す前に止める"""
    pk, fl = ground(n, cut); lift = 20*np.log10(pk/np.abs(m).max()); snr = 20*np.log10(rms10(m).max()/fl)
    if lift > MAX_LIFT or (snr < MIN_SNR and n not in CONT): faults.append((n, where, round(float(lift),1), round(float(snr),1)))
def g(n, a=0, b=None, cut=60, pitch=1.0, db=0, fo=.12):
    """元の一部分を取り出す。pitch>1 で高く短く"""
    src_used.append(n); m = hp(raw(n), cut); m = m[int(a*SR): int(b*SR) if b else None]; guard(n, m, cut, f"{a}〜{b or '終わり'}秒")
    h = m[:int(.02*SR)]; soft = np.abs(h).max() < .03*np.abs(m).max()   # 静かに始まる部品は、背景が急に現れないようにゆっくり入れる
    m = fades(m, min(.05, len(m)/SR*.2) if soft else .004, min(fo if b else .05, len(m)/SR*.3)); m = m/np.abs(m).max()
    if pitch != 1: m = signal.resample(m, int(len(m)/pitch))
    return m*10**(db/20)
def ev(n, k=0, maxlen=.4, **kw):
    """元の k 番目のまとまり"""
    x = hp(raw(n), kw.get("cut", 60)); p = split(x, maxlen, .12); src_used.append(n)
    if p: m = p[min(k, len(p)-1)][1]
    else: i = int(np.argmax(np.abs(x))); m = x[max(0, i-int(.03*SR)): i+int(maxlen*SR)]   # まとまりが見つからない時は、いちばん大きい瞬間の前後
    guard(n, m, kw.get("cut", 60), f"まとまり{k}")
    m = fades(trim(m, -36, -40), .003, .04); return m/np.abs(m).max()*10**(kw.get("db", 0)/20)
def mix(*parts):
    """(開始秒, 波形) を重ねる"""
    n = max(int(t*SR)+len(m) for t, m in parts); y = np.zeros(n)
    for t, m in parts: i = int(t*SR); y[i:i+len(m)] += m
    return y
def seq(*parts, gap=.08):
    out, t = [], 0
    for p in parts: out.append((t, p)); t += len(p)/SR+(gap() if callable(gap) else gap)
    return mix(*out)
def put(name, folder, clips, target, group, fout=.06, most=6, start=-36, end=-46):
    if name in FIRST: return   # 聴いて「最初の版」が選ばれた音。voices.py が retired から戻す
    d = OUT/folder; d.mkdir(parents=True, exist_ok=True)
    for i, c in enumerate(clips, 1):
        m, used = c if isinstance(c, tuple) else (c, [])
        m = trim(m, start, end); fo = min(fout, len(m)/SR*.35); h = int(.01*SR); e = np.abs(m[:len(m)//h*h]).reshape(-1, h).max(1)
        if len(e) > 25 and len(e)-1-np.flatnonzero(e > e.max()*.25)[-1] < 9: fo = max(fo, min(.18, len(m)/SR*.4))   # 大きいまま終わる音は、長めに消す
        y, red = level(fades(m, .002, fo), target, most); y = fades(y, .001, .004)
        f = d/f"{name}_{i:02d}.wav"; long = (folder in ("Nature","Food","Medical") or group in ("play","sea","arms")) and len(y) > 1.1*SR
        if long:   # 長めの単発は容量のため OGG。内蔵の圧縮は2chだけなので左右同じ音にする（Unity では Force To Mono）
            tmp = RET.parent/"_clip.wav"; wav(tmp, y); o = f.with_suffix(".ogg")
            subprocess.run(["ffmpeg","-v","error","-y","-i",str(tmp),"-af","pan=stereo|c0=c0|c1=c0","-c:a","vorbis","-strict","-2","-q:a","5",str(o)], check=True)
            for old in (f, f.with_name(f.name+".meta")):
                if old.exists(): SUP.mkdir(exist_ok=True); old.rename(SUP/old.name)   # 前の版は消さずに退避
            f = o
        else: wav(f, y)
        used = list(dict.fromkeys(used))
        rows.append(dict(name=name, file=str(f.relative_to(ROOT)), source="+".join(used) or "合成", id="+".join(ID[u]["id"] for u in used) or "なし（波形を合成）",
            prompt="<br>".join(dict.fromkeys(ID[u]["prompt"] for u in used)) or "—", at=0, limited=round(red,1), loop=False, group=group))
def C(f):
    """作った波形と、使った元の名前を組にする"""
    src_used.clear(); m = f(); return m, list(src_used)
def each(names, cut=80, maxlen=9., a=0): return [C(lambda n=n: g(n, a, a+maxlen, cut)) for n in names]
T = lambda n, *k: [f"{n}_{i:02d}" for i in k]

def infected():
    q = "redo"
    put("inf_m_idle","Infected",[
        C(lambda: mix((0,g("inf_c_gurgle_01",0,2.4,pitch=.93,fo=.5)),(2.3,g("inf_c_teeth_04",.55,1.0,pitch=.93,db=-7)))), C(lambda: mix((0,g("inf_c_gurgle_02",.3,3.4,pitch=.9)),(3.0,g("inf_c_click_04",2.45,2.8,db=-8)))),
        C(lambda: mix((0,g("inf_c_teeth_03",pitch=.95,db=-5)),(1.35,g("inf_c_gurgle_04",.9,2.2,pitch=.9)))),
        C(lambda: mix((0,g("inf_c_click_02",1.1,3.4,pitch=.9,db=-3)),(.35,g("inf_c_gurgle_03",.9,1.6,pitch=.9)),(2.1,g("inf_c_gurgle_01",1.5,2.2,pitch=.88,db=-5)))),
        C(lambda: mix((0,g("inf_c_teeth_01",pitch=.93)),(1.9,g("inf_c_gurgle_02",1.6,2.5,pitch=.92,db=-3))))], -22, q)
    put("inf_f_idle","Infected",[
        C(lambda: g("inf_c_gurgle_04",pitch=1.08)), C(lambda: mix((0,g("inf_c_gurgle_03",.6,2.1,pitch=1.1)),(1.75,g("inf_c_teeth_02",1.1,2.4,pitch=1.08,db=-5)))),
        C(lambda: mix((0,g("inf_c_gurgle_02",.5,1.5,pitch=1.12)),(1.3,g("inf_c_teeth_03",.8,2.0,pitch=1.1,db=-6)))),
        C(lambda: mix((0,g("inf_c_click_03",.9,3.0,pitch=1.12,db=-3)),(1.2,g("inf_c_gurgle_01",.6,1.3,pitch=1.12)))),
        C(lambda: mix((0,g("inf_c_teeth_01",.2,1.7,pitch=1.12,db=-4)),(.95,g("inf_c_gurgle_03",1.4,2.8,pitch=1.12))))], -22, q)
    snap = lambda p: ev("inf_c_teeth_04", 1, .15, db=-6)
    put("inf_m_alert","Infected",[C(lambda: mix((0,g("inf_c_alert_02",.3,1.1,pitch=.95)),(.82,snap(1)))), C(lambda: g("inf_c_alert_03",.35,1.3,pitch=.9)),
        C(lambda: g("inf_c_chase_02",.5,1.5,pitch=.95)), C(lambda: mix((0,snap(1)),(.12,g("inf_c_chase_04",.5,1.5,pitch=.93))))], -16, q)
    put("inf_f_alert","Infected",[C(lambda: mix((0,g("inf_c_alert_02",.3,1.1,pitch=1.12)),(.7,snap(1)))), C(lambda: g("inf_c_alert_03",.35,1.3,pitch=1.1)),
        C(lambda: g("inf_c_chase_small_01",.7,1.7)), C(lambda: mix((0,snap(1)),(.12,g("inf_c_chase_small_04",.7,1.8))))], -16, q)
    put("inf_m_chase","Infected",[C(lambda n=n: g(n,.3,None,pitch=.97)) for n in T("inf_c_chase",1,2,3,4)], -18, q)
    put("inf_f_chase","Infected",[C(lambda n=n: g(n,.3,None,pitch=1.03)) for n in T("inf_c_chase_small",1,2,3,4)], -18, q)
    put("inf_m_attack","Infected",[C(lambda n=n: g(n,0,.95,pitch=.95)) for n in T("inf_c_attack",1,2,3,4)], -15, q, .15)
    put("inf_f_attack","Infected",[C(lambda n=n: g(n,0,1.06,pitch=1.12)) for n in T("inf_c_attack",2,4,1,3)], -15, q, .15)
    put("inf_m_hurt","Infected",[C(lambda: g("inf_c_attack_02",.3,.65,pitch=.95)), C(lambda: g("inf_c_chase_02",.6,1.0,pitch=.95)), C(lambda: g("inf_c_alert_03",.4,.75,pitch=.92)), C(lambda: g("inf_c_chase_04",.8,1.2,pitch=.95))], -16, q, .12)
    put("inf_f_hurt","Infected",[C(lambda: g("inf_c_chase_small_02",.75,1.15)), C(lambda: g("inf_c_chase_small_01",.95,1.3)), C(lambda: g("inf_c_alert_03",.4,.75,pitch=1.15)), C(lambda: g("inf_c_chase_small_04",1.4,1.75))], -16, q, .12)
    put("inf_m_death","Infected",[C(lambda: mix((0,g("inf_c_chase_01",.6,1.7,pitch=.92)),(.95,g("inf_c_gurgle_01",1.6,3.3,pitch=.85,db=-6)))), C(lambda: mix((0,g("inf_c_chase_02",1.4,2.6,pitch=.9)),(1.0,g("inf_c_death_01",.6,2.2,db=-6)))),
        C(lambda: mix((0,g("inf_c_gurgle_02",.5,2.2,pitch=.85)),(1.8,g("inf_c_death_03",.7,2.2,db=-8))))], -18, q, .25)
    put("inf_f_death","Infected",[C(lambda: mix((0,g("inf_c_chase_small_01",.7,1.7)),(.9,g("inf_c_gurgle_04",1.4,3.0,pitch=1.02,db=-6)))), C(lambda: mix((0,g("inf_c_chase_small_02",.7,1.6)),(.85,g("inf_c_death_04",.3,2.2,db=-6)))),
        C(lambda: mix((0,g("inf_c_gurgle_03",.7,2.3,pitch=1.02)),(1.5,g("inf_c_death_02",.4,2.0,db=-7))))], -18, q, .25)

def redo():
    q = "redo"
    put("foot_water_walk","Footsteps", each(T("foot_c_water_walk_b",1,2,3,4)+T("foot_c_water_walk_a",1,2,3,4), 90, 1.0), -19, q)
    put("foot_water_run","Footsteps", each(T("foot_c_water_run_a",2,3,4,1)+T("foot_c_water_run_b",1,2,3,4), 80, .6), -17, q)
    # 拳銃: 破裂（録音の立ち上がり+合成）、低音、遊底、残響を重ねる。破裂のあとに同じ強さの山を作らない
    def noise(sec, lo, hi, tau):
        n = int(sec*SR); x = signal.sosfilt(signal.butter(2,[lo,hi],"bp",fs=SR,output="sos"), rng.standard_normal(n)); return x/np.abs(x).max()*np.exp(-np.arange(n)/SR/tau)
    def thump(sec=.16, f0=170, f1=58, tau=.045):
        t = np.arange(int(sec*SR))/SR; f = f1+(f0-f1)*np.exp(-t/.022); return np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-t/tau)
    def shot(k, indoor):
        s = ["wpn_pistol_shot_02","wpn_pistol_shot_04","wpn_pistol_shot_b_04","wpn_pistol_shot_b_02"][k]; c = g(s, 0, .05, 100); c = c*np.exp(-np.arange(len(c))/SR/.012)
        p = [(0,c),(0,noise(.12,900,9000,.011)*.9),(.001,noise(.2,180,1600,.028)*.75),(.001,thump(f0=165+8*k)*.8),(.034+.003*k,g(T("wpn_c_slide",3,4)[k%2],.1,.3,900,db=-19))]
        if indoor:
            ir = noise(.55,150,5200,.085+.008*k); w = signal.fftconvolve(mix(*p[:3]), ir); p.append((.006, w/np.abs(w).max()*10**(-11/20)))
        else:
            t = g(f"wpn_c_tail_0{k+1}", 0, 1.9, 90); t = t*np.minimum(1, np.arange(len(t))/SR/.05); p.append((.02, t*10**(-15/20)))
        return mix(*p)
    put("wpn_pistol_shot","Weapons",[C(lambda k=k: shot(k,False)) for k in range(4)], -10, q, .4, 9, -30, -56)
    put("wpn_pistol_indoor","Weapons",[C(lambda k=k: shot(k,True)) for k in range(4)], -10, q, .2, 9, -30, -56)
    rng.uniform(0, 1, (4, 14))   # 後の音の乱数を前の版とそろえるために引いておく（震えは最初の版に確定。voices.py）
    b = {"pull":(T("med_bandage_pull",1,2,3,4),1.1),"wrap":(T("med_bandage_wrap",1,2,3,4),2.2),"tighten":(T("med_bandage_tighten",1,3,4,2),1),"tear":(T("med_bandage_tear",1,2,3),.62)}
    for k, (n, L) in b.items(): put(f"med_bandage_{k}","Medical", each(n, 120, L, .12 if k == "tear" else 0), -21, q, .08)
    put("obj_can_pick","Objects", [C(lambda k=k, a=a, b=b: g(f"obj_c_can_pick_0{k}", a, b, 150)) for k, a, b in ((1,0,.3),(2,.26,.62),(3,0,.3),(4,0,.3))], -20, q)
    # UI 画面の切り替え 3案（合成）
    def tone(f, sec, tau): t = np.arange(int(sec*SR))/SR; return np.sin(2*np.pi*f*t)*np.exp(-t/tau)*np.minimum(1,t/.004)
    a = mix((0,tone(294,.16,.035)),(0,.35*tone(588,.12,.018)))
    n = int(.17*SR); air = signal.sosfilt(signal.butter(2,[700,3200],"bp",fs=SR,output="sos"), rng.standard_normal(n))*np.sin(np.linspace(0,np.pi,n))**2
    c = mix((0,tone(392,.12,.03)),(.055,tone(523,.16,.04)*.8))
    for k, y in (("a",a),("b",air),("c",c)): put(f"ui_page_{k}","UI",[y], -29, q, .04)

def nature():
    q = "calls"
    B = {"chaffinch":((1,2,4),1200,-22),"warbler":((1,2,3,4),1200,-22),"thrush_far":((1,2,3,4),900,-26),"tit":((1,2,3,4),1500,-23),"goldcrest":((1,2,3,4),1800,-26),"woodpecker":((1,2,3,4),180,-22),
         "crow":((1,2,3,4),350,-20),"gull":((1,2,3,4),450,-22),"curlew_far":((1,2,3,4),600,-26),"owl_far":((1,2,3,4),180,-24),"owl_short":((1,2,4,5),250,-24),"fox_far":((1,2,3,4),250,-25),
         "deer_far":((1,2,3,4),150,-24),"cricket":((2,3,4),2500,-32),"twig":((1,2,3,4),200,-24),"wings":((1,2,3,4),200,-23)}
    for n, (k, cut, lv) in B.items():
        clips = each(T(f"call_{n}",*k), cut)
        if len(clips) == 3: clips.append(C(lambda: g(f"call_{n}_{k[1]:02d}", cut=cut, pitch=.95)))
        put(f"call_{n}","Nature", clips, lv, q, .5, start=-34, end=-44)
    # ミヤコドリ: 一声ずつの素材を、間をばらして並べる
    put("call_oystercatcher","Nature",[C(lambda c=c: seq(*[ev(f"call_oystercatcher_0{i}",0,.35,cut=1000)*10**(rng.uniform(-5,0)/20) for i in c], gap=lambda: rng.uniform(.06,.2))) for c in ((1,4,2),(2,4,1,4,2),(3,),(4,2,3,1))], -23, q, .2)
    q = "gear"
    for n, k, cut, L in (("zip_bag_open_slow",4,120,2),("zip_bag_open_fast",4,150,.8),("zip_bag_close_slow",4,120,2),("zip_bag_close_fast",4,150,.8),("zip_jacket_open",4,200,1.2),("zip_jacket_close",4,200,1.2),("zip_buckle",4,250,.35),("zip_jacket_wear",4,150,1.7)):
        put(n,"Gear", each(T(n,*range(1,k+1)), cut, 9), -21, q, .08)
    for kind, base in (("cloth",-23),("rattle",-24),("strap",-26),("heavy",-20)):
        for gait, L in (("walk",.42),("run",.3)):
            cand = []
            for f in T(f"gear_{kind}_{gait}",1,2,3): cand += [(f, m) for _, m in split(hp(raw(f), 90 if kind == "heavy" else 220), L, .2)]
            lv = np.array([loud(m) for _, m in cand]); far = np.array([20*np.log10(rms10(m).max()/ground(f, 220)[1]) for f, m in cand])   # 背景との差
            o = np.argsort(np.abs(lv-np.percentile(lv,60))+np.where((far < 36) & (kind == "cloth"), 100, 0))[:8]   # 背景が近い一歩は後回し
            put(f"gear_{kind}_{gait}","Gear",[(cand[i][1],[cand[i][0]]) for i in sorted(o)], base+(2 if gait == "run" else 0), q, .08)

def food():
    q = "food"
    for n, k, cut, lv in (("eat_can_open",(1,2,3,4),100,-20),("eat_can_eat",(1,2,3,4),150,-23),("eat_can_end",(1,2,3),150,-21),("eat_crunch_open",(1,2,3),150,-21),("eat_crunch_eat",(1,2,3,4),150,-23),
        ("eat_fruit_open",(1,2,3),150,-25),("eat_fruit_eat",(1,2,3,4),150,-23),("eat_soft_open",(1,2,3),200,-22),("eat_soft_eat",(1,2,3,4),200,-25),("eat_dry_open",(1,2,3,4),150,-21),("eat_dry_eat",(1,2,3),250,-26),
        ("eat_raw_open",(1,2,3),200,-24),("eat_raw_eat",(1,2,3),150,-23),("eat_end_hands",(1,2,3,4),200,-26),("eat_end_wrapper",(2,3,1),250,-23),
        ("drink_flask_open",(1,2,3),250,-22),("drink_flask_drink",(1,2,3,4),100,-22),("drink_flask_end",(1,2,3),200,-22),("drink_bottle_open",(1,2,3),250,-22),("drink_bottle_drink",(1,2,3,4),110,-23),("drink_bottle_end",(1,2,3),150,-22),
        ):
        put(n,"Food", each(T(n,*k), cut), lv, q, .1, start=-42)
    # 炭酸の缶: 泡を主役の層にする（soda.py）。元の飲む音は 20dB 以上小さいので、飲み込む音は別の自作の部品
    sip = {1:(.05,.6),2:(.3,.8),3:(.55,1.0),4:(.25,.7)}; gulp = lambda k: g(f"med_c_swallow_0{k}",*sip[k],130)
    F = {1:("fizz_foam_01",1.3,4.7),2:("fizz_foam_02",1.0,4.0),3:("fizz_foam_03",.5,4.3),4:("fizz_foam_04",.9,4.9)}; O = {1:("fizz_open_01",.55,1.0),2:("fizz_open_03",.85,1.35),3:("fizz_open_04",.92,1.45)}
    full = [(O[1],(F[1],F[4]),("fizz_tablet_02",.45,1.6),((1.5,4),(2.4,1),(3.3,3)),6.0,4.5,6,1.6),(O[2],(F[2],F[3]),("fizz_tablet_01",.5,1.5),((1.3,2),(2.3,3)),4.9,5.5,5,1.1),(O[3],(F[4],F[2]),("fizz_tablet_03",.6,2.0),((1.8,3),(2.6,4),(3.6,1)),6.4,4,7,2.2)]
    strong = (O[3],(F[1],F[3],F[2]),("fizz_tablet_02",.4,2.0),((2.0,4),(2.9,2),(3.8,3)),7.2,3,8,2.8)
    def can(o, foam, rise, gs, sec, gap, surge, half, keep=lambda y, q: y): return C(lambda: keep(*soda.parts(g, o, foam, rise, [(t, gulp(k)) for t, k in gs], sec, gap, surge, half)))
    put("drink_can_full","Food",[can(*v) for v in full], -19, q, .3, start=-42, end=-60)
    put("drink_can_strong","Food",[can(*strong)], -18, q, .3, start=-42, end=-60)
    put("drink_can_open","Food",[can(o, f, r, (), sec, 0, su, .5) for o, f, r, sec, su in ((O[1],(F[4],),("fizz_tablet_02",.45,1.6),1.9,0),(O[2],(F[3],),("fizz_tablet_01",.5,1.5),1.5,0),(O[3],(F[1],),("fizz_tablet_03",.6,2.0),2.3,0))], -19, q, .3, start=-42, end=-60)
    put("drink_can_drink","Food",[can(None, f, None, gs, sec, gap, 1.5, 2.5) for f, gs, sec, gap in (((F[4],),((.35,4),(1.15,1)),2.6,4.5),((F[2],),((.3,2),(1.2,3)),2.5,5),((F[1],),((.4,3),(1.2,4)),2.8,4))], -21, q, .3, start=-42, end=-60)
    put("drink_can_end","Food", each(T("part_crush",1,2,3), 120), -21, q)
    q = "medical"
    pop = lambda k: ev(f"med_blister_pop_0{k}", 0, .3, cut=300)
    put("med_blister_pop","Medical",[C(lambda k=k: pop(k)) for k in (1,2,3,4)], -21, q)
    sw = lambda k: g(f"med_c_swallow_0{k}", cut=180, db=-3)
    put("med_blister","Medical",[C(lambda a=a, b=b, t=t: mix((0,pop(a)),(t,sw(b)))) for a, b, t in ((1,1,.75),(2,2,.6),(3,4,.85),(2,3,.7))], -22, q, .1)
    put("med_pillbottle","Medical",[C(lambda k=k: mix((0,g(f"part_pills_0{k}",cut=250,db=-3)),(1.25,g(f"med_pillbottle_0{k}",.3,1.9,250)))) for k in (1,2,3,4)], -22, q, .1)
    fl = lambda db: ev("part_flick_02",0,.12,cut=400,db=db)
    prep = lambda k: ev(f"med_injection_prep_0{k}",0,.25,cut=250)
    push = lambda k: g(f"med_injection_push_0{k}",.6,None,250,db=-5)
    tick = lambda k: g(f"med_bandage_tighten_0{k}",*((.3,.72) if k == 3 else (.25,.33)),900,db=-14)
    put("med_injection_prep","Medical",[C(lambda k=k, d=d: mix((0,prep(k)),(.5,fl(-8)),(.5+d,fl(-10)))) for k, d in ((1,.17),(2,.21),(4,.15))], -22, q)
    put("med_injection_use","Medical",[C(lambda k=k: mix((0,tick(1)),(.12,push(k)),(.95,tick(3)*.7))) for k in (1,2,3)], -24, q)
    put("med_injection","Medical",[C(lambda k=k, j=j, d=d: mix((0,prep(k)),(.5,fl(-8)),(.5+d,fl(-10)),(1.15,tick(1)),(1.3,push(j)),(2.15,tick(3)*.7))) for k, j, d in ((1,1,.17),(2,3,.21),(4,2,.15))], -22, q, .08)
    cap = lambda k: g(f"med_disinfect_pour_0{k}",.35,1.35,250,db=-4)
    sting = lambda k: g(f"med_disinfect_sting_0{k}",.2,.55,1500,db=-15)
    put("med_disinfect","Medical",[C(lambda k=k, p=p, s=s: mix((0,cap(k)),(1.1,g(f"part_pour_0{p}",cut=180)),(2.05,sting(s)))) for k, p, s in ((1,1,1),(2,2,2),(4,4,1))], -22, q, .1)
    tie = lambda k: g(f"med_splint_tie_0{k}",.3,None,150,db=-2)
    put("med_splint","Medical",[C(lambda k=k: mix((0,g(f"med_splint_place_0{k}",.1,.75,90)),(.85,tie(k)),)) for k in (1,2,3,4)], -21, q, .1)
    full = [(1,1,1,1),(2,2,3,2),(3,4,4,1)]
    put("med_bandage","Medical",[C(lambda a=a,b=b,c=c,d=d: seq(g(f"med_bandage_pull_0{a}",cut=120),g(f"med_bandage_wrap_0{b}",cut=120),g(f"med_bandage_tighten_0{c}",cut=120,db=-1),g(f"med_bandage_tear_0{d}",.12,.7,150,db=-3),gap=-.2)) for a,b,c,d in full], -22, "redo", .08)

# 層: (元, できあがり秒, 低域カット, 平均音量, 山をならす強さ)
BEDS = {"bed_canopy":(T("bed_canopy",1,2,3),47,60,-30,.5),"bed_leaves":(T("bed_leaves",2,1,3),61,150,-36,.6),"bed_air":(T("bed_air",1,3,4,2),73,55,-35,.7),"bed_sea_far":(T("bed_sea_far",1,2,3),67,60,-33,.5),
 "bed_shore":(T("bed_shore",1,2,3),53,80,-33,.35),"bed_coast_breeze":(T("bed_coast_breeze",1,2,3),71,70,-34,.5),"bed_meadow_grass":(T("bed_meadow_grass",1,3,2),59,150,-34,.5),"bed_meadow_insects":(T("bed_meadow_insects",1,3,2),43,900,-41,.6),
 "bed_night_air":(T("bed_night_air",1,2,3,4),79,60,-37,.7),"bed_night_branches":(T("bed_night_branches",3,2,1),57,120,-39,.7),"bed_night_insects":(T("bed_night_insects",1,2),49,1500,-41,.6),"bed_night_shore":(T("bed_night_shore",1,3,2),63,80,-35,.4)}
def beds():
    d = OUT/"Ambience"; d.mkdir(parents=True, exist_ok=True)
    for name, (src, sec, cut, lv, even) in BEDS.items():
        L = int(sec*SR)//1024*1024; k = len(src); xf = int((5 if k == 2 else 6)*SR); xs = []
        for s in src:
            x = load(RAW/f"{s}.mp3"); n = len(x); x = hp(np.concatenate([x[-SR:],x,x[:SR]]), cut)[SR:SR+n]
            x = x/np.sqrt(np.mean(x**2)); e = np.sqrt(signal.sosfiltfilt(signal.butter(1,.5,fs=SR,output="sos"), (x**2).mean(1)).clip(1e-6)); x = x/(e/np.median(e))[:,None]**even
            xs.append(limit(x, float(np.quantile(np.abs(x), .9995))*1.3))
        step = L/k; seg = int(step)+xf; assert seg <= min(map(len, xs)), (name, seg)
        y = np.zeros((L,2)); w = np.ones(seg); r = np.sin(np.linspace(0,np.pi/2,xf)); w[:xf] = r; w[-xf:] = r[::-1]
        for i, x in enumerate(xs):   # 輪の上に等しい力で重ねるので、終わりと始まりも同じように重なる
            a = int(rng.integers(0, len(x)-seg+1)); idx = (int(i*step)+np.arange(seg)) % L; np.add.at(y, idx, x[a:a+seg]*w[:,None])
        if "shore" not in name:   # 一瞬だけ飛び出す所は、繰り返しの目印になるので抑える（波打ち際は波の強弱を残す）
            w3 = int(.3*SR); e = np.sqrt(signal.fftconvolve(np.concatenate([p2 := (y**2).mean(1)]*3), np.hanning(w3)/np.hanning(w3).sum(), "same")[L:2*L].clip(1e-12))
            gn = np.minimum(1, np.median(e)*10**(4/20)/e); gn = signal.fftconvolve(np.concatenate([gn]*3), np.hanning(w3)/np.hanning(w3).sum(), "same")[L:2*L]; y *= gn[:,None]
        y *= 10**(lv/20)/np.sqrt(np.mean([np.mean(kweight(c)**2) for c in y.T])); y = limit(y)
        tmp = RET.parent/"_bed.wav"; wav(tmp, y); f = d/f"{name}.ogg"
        subprocess.run(["ffmpeg","-v","error","-y","-i",str(tmp),"-c:a","vorbis","-strict","-2","-q:a","4",str(f)], check=True)
        rows.append(dict(name=name, file=str(f.relative_to(ROOT)), source="+".join(src), id="+".join(ID[s]["id"] for s in src), prompt=ID[src[0]]["prompt"], at=0, limited=0, loop=True, samples=L, group="beds"))
def breath():
    """荒い息: 聴いた人が「前の方が良い」と選んだ最初の版を、そのまま戻す"""
    r = next(dict(r) for r in json.loads((RET/"retired.json").read_text()) if r["name"] == "body_breath_loop"); f = OUT/"Body/body_breath_loop.wav"
    shutil.copyfile(ROOT/r["file"], f); r.update(file=str(f.relative_to(ROOT)), group="redo", loop=True, samples=len(load(f))); rows.append(r)

def check_parts():
    """音を書き出さずに、使う部品だけを調べる"""
    global put, rng; keep, put, rng = (put, rng), lambda *a, **k: None, np.random.default_rng(20); faults.clear()
    infected(); redo(); nature(); food(); play.build(sys.modules[__name__]); arms.build(sys.modules[__name__], dry=True); sea.build(sys.modules[__name__], dry=True); put, rng = keep; return sorted(set(faults))
def main():
    bad = check_parts()
    if bad: print("止めました。小さすぎる、または雑音に近い部品があります（元, 場所, 持ち上げdB, 背景との差dB）"); [print(" ", *b) for b in bad]; sys.exit(1)
    bj = ROOT/"SourceAssets/audio/built.json"; old = [r for r in json.loads(bj.read_text()) if "group" not in r]
    RET.mkdir(exist_ok=True); rj = RET/"retired.json"; gone = json.loads(rj.read_text()) if rj.exists() else []
    for r in [r for r in old if r["name"] in RETIRE]:
        p = ROOT/r["file"]; t = RET/p.name
        if p.exists() and not t.exists():
            p.rename(t); m = p.with_name(p.name+".meta")
            if m.exists(): m.rename(RET/m.name)
        if not any(q['file'] == str(t.relative_to(ROOT)) for q in gone): gone.append(dict(r, file=str(t.relative_to(ROOT))))
    rj.write_text(json.dumps(gone, ensure_ascii=False, indent=1))
    infected(); redo(); nature(); food(); play.build(sys.modules[__name__]); arms.build(sys.modules[__name__]); beds(); breath(); sea.build(sys.modules[__name__])
    rows[:], log = settle(rows); [print(*x) for x in log]
    keep = [r for r in old if r["name"] not in RETIRE]; bj.write_text(json.dumps(keep+rows, ensure_ascii=False, indent=1))
    live = {r["file"] for r in keep+rows}
    for p in [p for p in OUT.rglob("*") if p.suffix in (".wav",".ogg") and str(p.relative_to(ROOT)) not in live]:
        SUP.mkdir(exist_ok=True); t = SUP/p.name; t = t if not t.exists() else SUP/f"{p.stem}_old{p.suffix}"; p.rename(t); m = p.with_name(p.name+".meta"); print("使わない音を退避:", p.name)
        if m.exists(): m.rename(SUP/(t.name+".meta"))
    import collections; print(collections.Counter(r["group"] for r in rows), len(keep), "+", len(rows), "外した", len(gone))
def only(part):
    """追加分だけを作り直す（ほかの音のファイルには触らない）。使い方: build2.py play / arms / sea"""
    me = sys.modules[__name__]; mod = {"play": play, "arms": arms, "sea": sea}[part]; global put; keep = put; put = lambda *a, **k: None; faults.clear(); mod.build(me, **({"dry": True} if part in ("sea","arms") else {})); put = keep
    if faults: print("止めました（元, 場所, 持ち上げdB, 背景との差dB）"); [print(" ", *b) for b in sorted(set(faults))]; sys.exit(1)
    bj = ROOT/"SourceAssets/audio/built.json"; old = json.loads(bj.read_text()); mod.build(me)
    bj.write_text(json.dumps([r for r in old if r.get("group") != part and r["name"] not in {q["name"] for q in rows} and not (part == "arms" and r.get("group") == "guns")]+rows, ensure_ascii=False, indent=1)); print(len(rows), "個を書き出し")
if __name__ == "__main__": only(sys.argv[1]) if len(sys.argv) > 1 else main()
