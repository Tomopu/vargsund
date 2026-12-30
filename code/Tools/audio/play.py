"""遊びの追加分（扉、雷、水、釣り、火、料理、懐中電灯、乗り越え、主人公の声、感染者の足音、突風、画面、就寝）。build2.py が呼ぶ。
部品はすべて build2.g() / ev() で取り出すので、小さすぎる区間は歯止めにかかる。"""
import numpy as np
from build import hp, limit, loud
from measure import SR
def build(b):
    g, mix, C, put, T = b.g, b.mix, b.C, b.put, b.T; q = "play"; rng = np.random.default_rng(77)
    def tame(m, k=.998, most=10):
        """飛び抜けた一瞬だけを抑える（最大 most dB）"""
        c = float(np.quantile(np.abs(m), k))*1.6; return limit(m, max(c, np.abs(m).max()*10**(-most/20)))
    def ramp(m, i=.03, o=.1):
        m = m.copy(); a, z = int(i*SR), int(o*SR); m[:a] *= np.sin(np.linspace(0,np.pi/2,a))**2; m[-z:] *= np.cos(np.linspace(0,np.pi/2,z))**2; return m
    # 扉: 一打ずつに分けて、間と強さを不ぞろいに並べ直す
    H = {"a1":("e_pound_a_01",.42,.72),"a2":("e_pound_a_01",.95,1.22),"a3":("e_pound_a_02",.27,.55),"a4":("e_pound_a_02",.85,1.1),"a5":("e_pound_a_03",.48,.76),"a6":("e_pound_a_03",1.5,2.0),"a7":("e_pound_a_04",.2,.46),"a8":("e_pound_a_04",.72,1.35),"a9":("e_pound_a_02",1.6,2.1),
         "b1":("e_pound_b_01",.95,1.6),"b2":("e_pound_b_02",1.05,1.7),"b3":("e_pound_b_03",.75,1.35),"b4":("e_pound_b_04",1.85,2.5)}
    hit = lambda k, db=0: g(*H[k], 35, db=db, fo=.2)
    for_door = [((0,"a7",-3),(.31,"a2",-5),(.5,"a8",0)),((0,"b1",0),(.74,"a5",-6),(.98,"a6",-3)),((0,"a3",-6),(.22,"a4",-4),(.71,"b3",0)),((0,"b2",-1),(.92,"b4",0)),((0,"a1",-5),(.43,"a9",-2),(.62,"a5",-5),(1.21,"b1",-1)),((0,"b3",-2),(.38,"a2",-6),(1.05,"a8",-1))]
    put("door_pound","Objects",[C(lambda s=s: mix(*[(t, hit(k, d)) for t, k, d in s])) for s in for_door], -14, q, .2, 5, -36, -50)
    put("door_crack","Objects",[C(lambda n=n,a=a,z=z: g(n,a,z,50,fo=.25)) for n,a,z in (("e_crack_02",.18,1.3),("e_crack_03",.1,1.1),("e_crack_04",.2,1.35))], -14, q, .2, 5, -36, -54)
    put("door_burst","Objects",[C(lambda n=n,a=a,z=z: g(n,a,z,35,fo=.5)) for n,a,z in (("e_burst_01",.12,2.7),("e_burst_02",0,2.7))], -11, q, .4, 5, -36, -56)
    # 雷: 低音をつぶさないため、抑えるのは 2dB まで
    put("thunder_far","Nature",[C(lambda n=n,a=a: ramp(g(n,a,None,28),.25,1.5)) for n,a in (("e_thfar_a_02",.6),("e_thfar_a_03",.5),("e_thfar_a_04",.5),("e_thfar_b_02",.6),("e_thfar_b_04",.4))], -23, q, 1.2, 2, -40, -60)
    put("thunder_near","Nature",[C(lambda n=n,a=a: ramp(g(n,a,None,28),.01,1.2)) for n,a in (("e_thnear_02",.3),("e_thnear_03",.3),("e_thnear_04",.25))], -13, q, 1., 2, -40, -60)
    # 水
    G = {1:("e_scoop_01",.3,1.0),2:("e_scoop_02",.45,1.4),3:("e_scoop_03",.3,1.0),4:("e_scoop_04",.25,1.0)}
    glug = lambda k, p, db=0: g(*G[k],140,pitch=p,db=db)
    put("water_scoop","Life",[C(lambda o=o,h=h: mix((0,ramp(g(f"e_hands_0{h}",0,.6,200,db=-12),.05,.3)),(.12,glug(o[0],.96)),(.78,glug(o[1],1.03)),(1.5,glug(o[2],1.12,-1)))) for o,h in (((1,2,3),2),((3,4,2),4),((4,3,1),1))], -21, q, .15)
    put("water_hands","Life",[C(lambda k=k,z=z: ramp(g(f"e_hands_0{k}",0,z,120,fo=.4),.04,.3)) for k,z in ((1,1.6),(2,1.6),(3,1.75))], -21, q, .3, start=-42, end=-52)
    # 釣り: 投げる音は控えめ、錘の落ちる水音を足す
    put("fish_cast","Life",[C(lambda n=n,a=a,z=z,t=t,f=f: mix((0,g(n,a,z,250,db=-7,fo=.4)),(t,g(*f,130,db=0,fo=.2)))) for n,a,z,t,f in (("e_cast_01",.35,2.1,1.25,("e_fish_04",.98,1.4)),("e_cast_02",.18,1.9,1.4,("e_fish_04",1.18,1.6)),("e_cast_04",.45,2.2,1.2,("e_fish_03",1.4,1.75)))], -23, q, .2)
    put("fish_pull","Life",[C(lambda s=s,c=c: mix((0,g(*c,400,db=-15,fo=.3)),(.85,ramp(g(*c,400,db=-15,fo=.3),.3,.3)),(1.6,ramp(g(*c,400,db=-16,fo=.3),.3,.3)),*[(t,g(*f,120,db=d,fo=.2)) for t,f,d in s])) for s,c in ((((.25,("e_fish_04",.98,1.9),0),(1.45,("e_fish_03",1.4,2.2),-3)),("e_cast_03",1.0,2.3)),(((.2,("e_fish_01",.75,1.5),-1),(1.3,("e_fish_04",1.0,1.6),0),(1.95,("e_fish_03",1.4,1.95),-5)),("e_cast_01",.9,2.1)),(((.3,("e_fish_03",1.4,2.2),0),(1.25,("e_fish_01",.8,1.4),-2),(2.0,("e_fish_04",1.2,1.8),-1)),("e_cast_02",.6,1.8)))], -20, q, .2)
    # 火と料理
    put("fire_light","Life",[C(lambda n=n,a=a,z=z: tame(g(n,a,z,60,fo=.5))) for n,a,z in (("e_light_01",0,3.2),("e_light_02",0,3.2),("e_light_04",.05,3.3))], -23, q, .5, 6, -42, -60)
    put("fire_add","Life",[C(lambda n=n,a=a,z=z,c=c: mix((0,g(n,a,z,60,db=-3,fo=.2)),(.12,tame(g(*c,120,db=-7,fo=.7))))) for n,a,z,c in (("e_add_01",.36,.8,("e_light_01",.35,2.4)),("e_add_02",.15,.6,("e_light_02",.5,2.6)),("e_add_03",.26,.8,("e_light_02",1.2,3.1)))], -21, q, .5, 6, -42, -60)
    put("fire_out","Life",[C(lambda n=n,a=a: ramp(g(n,a,None,120),.02,.8)) for n,a in (("e_out_02",.42),("e_out_04",.25))], -22, q, .6, 6, -42, -60)
    put("boil","Life",[C(lambda n=n,a=a: ramp(tame(g(n,a,a+6.0,90)),.3,.5)) for n,a in (("e_boil_03",.2),("e_boil_04",.2))], -25, q, .5, 6, -50, -60)
    put("cook_sizzle","Life",[C(lambda n=n,a=a: ramp(tame(g(n,a,a+7.0,150),.9985),.3,.6)) for n,a in (("e_sizzle_01",.2),("e_sizzle_03",.2))], -27, q, .6, 6, -50, -60)
    # 懐中電灯
    put("lamp_on","Life",[C(lambda n=n,a=a: g(n,a,a+.16,300,fo=.06)) for n,a in (("e_lampon_04",.3),("e_lampon_02",.35))], -25, q, .04)
    put("lamp_off","Life",[C(lambda: g("e_lampoff_03",0,.17,200,fo=.07)), C(lambda: g("e_lampon_01",.29,.45,250,pitch=.84,fo=.06))], -26, q, .04)
    # 乗り越え
    put("vault_grab","Body",[C(lambda k=k,a=a,w=w,e=e: mix((0,g(f"e_grab_0{k}",a,a+.35,70,db=-2)),(.06,ramp(g(f"zip_jacket_wear_0{w}",.25,1.05,180,db=-6),.06,.3)),(.2,g(f"e_effort_b_0{e}",0,.6,120,db=-9)))) for k,a,w,e in ((1,.38,1,2),(2,.27,2,4),(3,.12,3,1),(4,.33,4,3))], -21, q, .2)
    put("vault_land","Body",[C(lambda k=k,a=a: g(f"e_land_0{k}",a,a+.5,45,fo=.2)) for k,a in ((1,.12),(2,.22),(4,.27))], -19, q, .12)
    # 主人公の声: 声の質には手を加えない（低い空気の揺れだけ取る）
    put("body_m_effort","Body",[C(lambda n=n: g(n,cut=90)) for n in ("e_effort_b_01","e_effort_b_02","e_effort_b_04","e_effort_a_02","e_effort_a_03")], -22, q, .12)
    put("body_m_hurt","Body",[C(lambda n=n,a=a,z=z: g(n,a,z,110)) for n,a,z in (("e_hurt_a_01",0,.32),("e_hurt_a_02",.16,.55),("e_hurt_a_03",.36,.8),("e_hurt_a_04",.1,.5),("e_hurt_b_02",.18,.55),("e_hurt_b_04",.26,.6))], -18, q, .1)
    put("body_m_death","Body",[C(lambda n=n: g(n,cut=90)) for n in ("e_last_01","e_last_02","e_last_04")], -24, q, .5, end=-52)
    # 感染者の足音と倒れる音
    S = [("e_step_01",1.8,2.7),("e_step_01",3.5,4.4),("e_step_03",3.15,4.0),("e_step_03",1.9,2.4),("e_step_04",2.9,3.8)]
    put("inf_step","Infected",[C(lambda s=s: tame(g(*s,60,fo=.18),.999,8)) for s in S]+[C(lambda: mix((0,g("e_step_02",.6,.85,60,db=-3)),(.16,g("e_step_04",.65,1.2,60,fo=.2))))], -21, q, .15)
    cand = []
    for n in T("e_steprun",1,2,3,4): cand += [(n, m[:int(.21*SR)]) for _, m in b.split(hp(b.raw(n), 60), .3, .16)]   # 次の一歩が入る前で切る
    lv = np.array([loud(m) for _, m in cand]); o = np.argsort(np.abs(lv-np.percentile(lv, 72)))[:6]
    for i in o: b.guard(cand[i][0], cand[i][1], 60, "走りの一歩")
    put("inf_step_run","Infected",[(cand[i][1],[cand[i][0]]) for i in sorted(o)], -18, q, .1)
    put("inf_body_fall","Infected",[C(lambda k=k,a=a,j=j,c=c: mix((0,g(f"e_fall_0{j}",c,c+.3,50,db=-9)),(.26,g(f"e_fall_0{k}",a,a+.75,40,fo=.25)))) for k,a,j,c in ((1,.42,2,.37),(2,.37,4,.52),(3,.37,1,.42),(4,.52,3,.37))], -17, q, .2)
    # 突風
    put("wind_gust","Nature",[C(lambda k=k: ramp(tame(g(f"e_gust_0{k}",.2,None,40),.997),.4,1.)) for k in (1,2,3,4)], -20, q, .8, 4, -50, -60)
    # 画面の開閉
    put("ui_open","UI",[C(lambda n=n: g(n,0,.5,220,fo=.15)) for n in ("e_uiopen_03","e_uiopen_01")], -31, q, .1)
    put("ui_close","UI",[C(lambda n=n,a=a: tame(g(n,a,a+.3,220,fo=.12),.995,6)) for n,a in (("e_uiclose_03",.08),("e_uiclose_01",.17))], -31, q, .08)
    put("sleep_in","Body",[C(lambda n=n: ramp(tame(g(n,.3,None,90),.999,8),.15,.6)) for n in ("e_sleep_01","e_sleep_04")], -27, q, .5, start=-42, end=-52)
