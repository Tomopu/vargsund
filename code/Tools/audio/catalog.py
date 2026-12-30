"""ゲームから種類ごとに引ける一覧 Assets/_Project/Audio/catalog.json を作る。publish.py が呼ぶ。
volume は推奨音量、pitchMin/pitchMax は毎回乱数で選ぶ高さ、maxVoices はその種類を同時に鳴らす上限、
minDistance までは弱まらず maxDistance で消える（m）。spatial が false の音は距離を使わない（0）。"""
import json
from build import OUT
CALL = {"chaffinch":(15,60),"warbler":(15,60),"thrush_far":(60,150),"tit":(8,35),"goldcrest":(8,30),"woodpecker":(40,140),"crow":(40,150),"gull":(30,150),"oystercatcher":(20,90),"curlew_far":(80,200),"owl_far":(60,180),"owl_short":(25,80),"fox_far":(100,250),"deer_far":(80,200),"cricket":(3,12),"twig":(15,50),"wings":(5,40)}
INF = {"idle":(2,20,3),"alert":(4,40,3),"chase":(3,35,3),"attack":(3,25,3),"hurt":(3,25,3),"death":(3,30,2)}
WPN = {"wpn_pistol9_shot":(10,600,4),"wpn_pistol_45_shot":(10,600,4),"wpn_revolver_shot":(12,700,4),"wpn_smg_shot":(10,600,4),"wpn_shotgun_pump_shot":(14,800,4),"wpn_shotgun_double_shot":(14,800,4),"wpn_rifle308_shot":(15,1000,4),"wpn_sniper_shot":(15,1000,4),"wpn_assault_ak_shot":(14,900,4),"wpn_assault_ar_shot":(14,900,4),
 **{f"wpn_{g}_{k}":(12,800,n) for g in ("smg","assault_ak","assault_ar") for k, n in (("auto",6),("tail",2))}, **{f"wpn_indoor_{f}":(8,300,6) for f in ("pistol","rifle","shotgun")},
 **{f"wpn_far_{f}_{s}":(a,b,4) for f in ("pistol","rifle","shotgun") for s, a, b in ((100,60,250),(300,250,700),(800,700,1600))}, **{f"wpn_{k}":(1,12,4) for k in ("casing_dirt","casing_wood","casing_stone","shell_drop")},
 "wpn_pistol_shot":(10,600,4),"wpn_pistol_indoor":(8,400,4),"wpn_rifle_shot":(15,1000,4),"wpn_axe_hit_wood":(3,40,2),"wpn_axe_hit_body":(2,20,2),"wpn_bat_hit_body":(2,20,2)}
OBJ = {"obj_door_open":(2,15),"obj_door_close":(2,20),"obj_door_locked":(2,12),"obj_cupboard":(2,10),"obj_can_open":(1,8),"obj_match":(1,8)}
SPOT = {"amb_waves":(10,80),"amb_campfire":(2,12)}
# 遊びの追加分: (高さの揺れ, 同時に鳴らす数, 3D か, 弱まらない距離, 届く距離)
PLAY = {"sea_wave_small":(.06,2,1,8,60),"sea_wave_mid":(.06,2,1,12,120),"sea_wave_big":(.06,2,1,18,180),
 "door_pound":(.05,3,1,3,45),"door_crack":(.05,2,1,3,35),"door_burst":(.03,1,1,4,60),"thunder_far":(.05,2,0,0,0),"thunder_near":(.04,1,0,0,0),"water_scoop":(.04,1,1,1,8),"water_hands":(.05,1,1,1,8),
 "fish_cast":(.04,1,1,1,12),"fish_pull":(.05,1,1,1,15),"fire_light":(.03,2,1,1,10),"fire_add":(.05,2,1,1,12),"fire_out":(.03,2,1,1,12),"boil":(.03,2,1,1,8),"cook_sizzle":(.03,2,1,1,9),
 "lamp_on":(.02,1,1,1,5),"lamp_off":(.02,1,1,1,5),"vault_grab":(.04,1,1,1,12),"vault_land":(.05,2,1,1,15),"body_m_effort":(.02,1,1,1,12),"body_m_hurt":(.02,1,1,1,18),"body_m_death":(.01,1,1,1,12),
 "inf_step":(.06,6,1,1.5,18),"inf_step_run":(.06,6,1,2,30),"inf_body_fall":(.05,3,1,2,22),"wind_gust":(.05,2,0,0,0),"ui_open":(.02,1,0,0,0),"ui_close":(.02,1,0,0,0),"sleep_in":(.02,1,0,0,0)}
def spec(n, loop):
    """(高さの揺れ, 同時に鳴らす数, 3D か, 弱まらない距離, 届く距離, 個体ごとに高さを固定するか)"""
    if n in PLAY: p, k, s, a, b = PLAY[n]; return (round(1-p,2),round(1+p,2)), k, bool(s), a, b, False
    if n.startswith("inf_"): a, b, k = INF[n.split("_")[2]]; return (.92,1.06), k, True, a, b, True
    if n in WPN: a, b, k = WPN[n]; p = .02 if n.endswith("_shot") or "indoor" in n or "_far_" in n else .01 if n.endswith(("_auto","_tail")) else .05; return (1-p,1+p), k, True, a, b, False
    if n.startswith("wpn_"): return ((.95,1.05) if "swing" in n else (.98,1.02)), 1, True, 1, 10, False
    if n.startswith("foot_"): return (.95,1.05), 4, True, 1, (25 if n.endswith("run") else 12), False
    if n.startswith("call_"): a, b = CALL[n[5:]]; return (.95,1.05), 1, True, a, b, False
    if n in SPOT: return (1,1), (3 if n == "amb_campfire" else 1), True, *SPOT[n], False
    if loop or n.startswith("ui_"): return (1,1), (2 if n.startswith("ui_") else 1), False, 0, 0, False
    if n in OBJ: return (.97,1.03), 2, True, *OBJ[n], False
    if n.startswith("gear_"): return (.95,1.05), 2, True, 1, 12, False
    if "cough" in n or "vomit" in n: return (.98,1.02), 1, True, 2, 20, False
    return (.98,1.02), 1, True, 1, 8, False
def write(grp, info):
    out = []
    for n, rs in grp.items():
        p, k, s, a, b, fix = spec(n, rs[0]["loop"]); folder = rs[0]["file"].split("/")[3]
        out.append(dict(id=n, category=folder, label=info[n][0], note=info[n][2], files=[r["file"] for r in rs], seconds=[r["sec"] for r in rs], volume=info[n][1], pitchMin=p[0], pitchMax=p[1], pitchPerActor=fix, maxVoices=k, spatial=s, minDistance=a, maxDistance=b, loop=bool(rs[0]["loop"])))
    (OUT/"catalog.json").write_text(json.dumps(dict(version=10, maxVoicesTotal=24, sounds=out), ensure_ascii=False, indent=1)); return out
