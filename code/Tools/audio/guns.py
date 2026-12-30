"""銃ごとの音。build2.py guns で、この分だけを作り直す。
銃声は、生成した音（芯）に、頭の破裂と低い一押し（合成）を銃ごとに違う高さと長さで重ねる。残響の尾は入れない（別の音で重ねる）。
同じ音量にそろえて書き出し、銃どうしの音量差は catalog.json の volume で付ける。
今ある wpn_pistol_shot / wpn_rifle_shot とぶつからないよう、9mm 拳銃は pistol9、狩猟用の小銃は rifle308 とする。"""
import numpy as np
from scipy import signal
from measure import SR
# 芯の素材（元, 高さ）、低域カット、芯が 1/e になる秒、破裂（低, 高, 大きさ, 秒）、低い一押し（始, 終Hz, 大きさ, 秒）、遊底の音 dB、長さ秒
GUN = {
 "pistol9":(("pistol_b_03",1),("pistol_b_01",1),("pistol_b_02",1.08),("pistol_b_03",1.06),("pistol_b_01",1.08)), "pistol_45":(("pistol_45_01",1),("pistol_45_02",.96),("pistol_45_04",1),("pistol_45_01",.93),("pistol_45_02",.91)),
 "revolver":(("revolver_01",1),("revolver_02",1),("revolver_03",1),("revolver_04",1),("revolver_02",1.05)), "smg":(("smg_b_02",1.03),("smg_02",1.1),("smg_b_04",1.06),("smg_b_02",1.1),("smg_02",1.17)),
 "shotgun_pump":(("shotgun_pump_01",1),("shotgun_pump_02",1),("shotgun_pump_03",1),("shotgun_pump_04",1),("shotgun_pump_02",.95)), "shotgun_double":(("shotgun_double_01",.96),("shotgun_double_02",.95),("shotgun_double_03",.95),("shotgun_double_04",.97),("shotgun_double_01",.9)),
 "rifle308":(("rifle_01",1),("rifle_02",1),("rifle_04",1),("rifle_01",.95),("rifle_04",.95)), "sniper":(("sniper_01",1),("sniper_02",.97),("sniper_03",.97),("sniper_04",1),("sniper_04",.94)),
 "assault_ak":(("assault_ak_01",1),("assault_ak_02",1),("assault_ak_03",.95),("assault_ak_04",1),("assault_ak_04",.94)), "assault_ar":(("assault_ar_01",1.03),("assault_ar_04",1.03),("assault_ar_b_04",1.1),("assault_ar_b_03",1.1),("assault_ar_01",1.09))}
TONE = {
 "pistol9":(120,.035,(1600,9000,.75,.007),(190,95,.35,.025),-20,.2), "pistol_45":(55,.075,(600,4500,.45,.012),(115,58,1.0,.06),-22,.3), "revolver":(80,.06,(2000,12000,1.1,.010),(150,70,.6,.04),None,.32),
 "smg":(150,.022,(1300,7500,.7,.006),(200,110,.3,.018),-13,.15), "shotgun_pump":(35,.10,(400,5000,.5,.018),(92,44,1.25,.085),None,.4), "shotgun_double":(30,.13,(250,3200,.4,.028),(74,36,1.4,.11),None,.4),
 "rifle308":(60,.075,(1500,12000,1.2,.013),(125,52,.75,.055),None,.38), "sniper":(38,.12,(800,8000,.95,.016),(84,38,1.2,.09),None,.4), "assault_ak":(65,.045,(550,5200,.8,.012),(135,62,.8,.04),-15,.24), "assault_ar":(170,.028,(2600,13000,1.0,.006),(210,120,.25,.02),-18,.18)}
def shot(b, gun, k, rng):
    cut, tau, (lo, hi, amp, ct), (f0, f1, low, lt), mech, L = TONE[gun]; n = int(L*SR); t = np.arange(n)/SR; src, p = GUN[gun][k]
    m = b.g("s_"+src, 0, min(.6, L*p+.05), cut, p, fo=.05)[:n]; m = np.pad(m, (0, n-len(m)))
    i = int(np.argmax(np.abs(m) > .35)); m = np.roll(m, -max(0, i-20)); m[n-max(0, i-20):] = 0   # 頭をそろえる
    core = m*np.exp(-t/tau); core /= np.abs(core).max()
    c = signal.sosfilt(signal.butter(2, [lo, hi], "bp", fs=SR, output="sos"), rng.standard_normal(n)); c = c/np.abs(c[:300]).max()*np.exp(-t/ct)*np.minimum(1, t/.0002)
    f = (f1+(f0-f1)*np.exp(-t/.018))*rng.uniform(.97, 1.03); d = np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-t/(lt*.33))*np.minimum(1, t/.0012)   # 1〜2周期で消し、音程に聞こえないようにする
    r = signal.sosfilt(signal.butter(2, [f1*.8, f0*2.6], "bp", fs=SR, output="sos"), rng.standard_normal(n+4000))[4000:]; r = r/np.abs(r).max()*np.exp(-t/(lt*.75))*np.minimum(1, t/.002)   # 低い空気の揺れ（音程のない雑音）
    y = core+amp*c+low*(.55*d+.5*r)
    if mech is not None: s = b.g(b.T("wpn_c_slide",3,4)[k%2], .1, .2, 900, db=mech-9, fo=.08); s = s*np.exp(-np.arange(len(s))/SR/.03); a = int(.03*SR); y[a:a+len(s)] += s[:n-a]*np.abs(y).max()
    y[-int(.4*n):] *= np.cos(np.linspace(0, np.pi/2, int(.4*n)))**2; return np.tanh(1.15*y/np.abs(y).max())
def build(b):
    for j, gun in enumerate(GUN):
        rng = np.random.default_rng(500+j)
        b.put(f"wpn_{gun}_shot", "Weapons", [b.C(lambda k=k: shot(b, gun, k, rng)) for k in range(5)], -12, "guns", .05, 9, -40, -60)
