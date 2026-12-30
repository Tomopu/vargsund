"""銃の音の名前・推奨音量・鳴らし方（publish.py と arms_mix.py が使う）と、弱いと見ている点"""
A = {}
for g, t, v, h in (("pistol9","拳銃・9mm",.88,"録音はワルサー PPQ"),("pistol_45","拳銃・.45",.54,"録音は 1911"),("revolver","回転式拳銃・.357",.79,"録音は S&W 642（.38 口径）。低い側を 4dB 足した"),("smg","短機関銃・9mm",1,"録音はカール・グスタフ M45。1発だけ撃つ時"),
 ("shotgun_pump","散弾銃・ポンプ式 12番",1,"録音はベネリ・ノヴァ"),("shotgun_double","散弾銃・水平二連 12番",1,"録音はモスバーグ 190（1本銃身）。低い側を 4dB 足した"),("rifle308","狩猟用小銃・.308",.82,"録音はティッカ T3（.30-06）"),("sniper","狙撃銃・重い銃身 .308",.86,"録音は 1917 エンフィールド（.30-06）。低い側を 4dB 足した"),
 ("assault_ak","自動小銃・7.62×39",.82,"録音は AK-47。1発だけ撃つ時"),("assault_ar","自動小銃・5.56",.73,"録音は AR-15。1発だけ撃つ時")):
    A[f"wpn_{g}_shot"] = (t, v, h+"。屋外。反響は音の中に入っているので、足さない。平面で鳴らす")
    if g in ("smg","assault_ak","assault_ar"):
        s = {"smg":.075,"assault_ak":.1,"assault_ar":.08}[g]; A[f"wpn_{g}_auto"] = (t+"・連射の1発", v, f"{s}秒ごとに1回。前の音は切らずに重ねる（同時に5つ）"); A[f"wpn_{g}_tail"] = (t+"・撃ち終わりの反響", v, f"最後の発砲から {round(s*1.5,4)}秒後に1回")
OP = {"mag_out":"弾倉を抜く","mag_in":"弾倉を差す","rack":"遊底を引いて戻す","open":"開く","eject":"薬きょうを出す","load":"1発込める（1発ごとに1回）","close":"閉じる","hammer":"撃鉄を起こす","bolt_open":"ボルトを引く","bolt_close":"ボルトを戻す"}
OPS_OF = {"pistol9":("mag_out","mag_in","rack"),"pistol_45":("mag_out","mag_in","rack"),"smg":("mag_out","mag_in","rack"),"assault_ak":("mag_out","mag_in","rack"),"assault_ar":("mag_out","mag_in","rack"),"revolver":("open","eject","load","close","hammer"),"shotgun_pump":("load",),"shotgun_double":("open","eject","load","close"),"rifle308":("bolt_open","bolt_close","load"),"sniper":("bolt_open","bolt_close")}
SHORT = {"pistol9":"9mm 拳銃","pistol_45":".45 拳銃","smg":"短機関銃","assault_ak":"7.62×39","assault_ar":"5.56","revolver":"回転式","shotgun_pump":"ポンプ式","shotgun_double":"水平二連","rifle308":".308 小銃","sniper":"狙撃銃"}
for g, ps in OPS_OF.items():
    for p in ps: A[f"wpn_{g}_{p}"] = (f"{SHORT[g]}・{OP[p]}", .6, "手の動きに合わせて1回")
A["wpn_pump"] = ("ポンプ操作", .5, "撃った 0.42秒後。引く・戻すの一組。録音は Model 12")
A["wpn_dry_fire"] = ("空撃ち", .5, "弾が無い時。拳銃など小さい銃"); A["wpn_dry_fire_long"] = ("空撃ち・長い銃", .5, "弾が無い時。小銃・散弾銃")
for k, t, h in (("casing_dirt","薬きょう・土","0.5〜0.7秒"),("casing_wood","薬きょう・木の床","0.5〜0.6秒"),("casing_stone","薬きょう・砂利","0.5〜0.7秒"),("shell_drop","散弾の筒が落ちる","0.6秒、ポンプ操作の後")): A["wpn_"+k] = (t, .5, f"撃ってから{h}後、足もとで鳴らす")
for f, t, v in (("pistol","拳銃",(.6,.3,.18)),("rifle","小銃",(.9,.45,.25)),("shotgun","散弾銃",(.75,.42,.2))):
    for s, r, x in zip((100,300,800), ("50〜200m","200〜550m","550m より遠く"), v): A[f"wpn_far_{f}_{s}"] = (f"遠い銃声・{t} {s}m", x, f"{r}。光ってから、距離÷340 秒遅らせる")
    A[f"wpn_indoor_{f}"] = (f"屋内の銃声・{t}", {"pistol":.55,"rifle":.66,"shotgun":.72}[f], "屋根の下で撃った時。木の部屋の短い響き入り")
ARMS = A
WEAK_ARMS = {"wpn_revolver_shot":"元は .38 口径の小型銃。.357 の強さに足りるか要確認","wpn_shotgun_double_shot":"元は水平二連ではない。ポンプ式と似て聞こえる可能性","wpn_rifle308_shot":"0.11秒後に谷の跳ね返りが強めに入る。二発目に聞こえないか要確認","wpn_assault_ar_shot":"0.11秒後の跳ね返りが強め。二発目に聞こえないか要確認","wpn_sniper_shot":".308 小銃との違いは低い側の量が中心",
 "wpn_smg_shot":"同じ録音から5種を作ったので、続けると似て聞こえる可能性","wpn_pump":"元が小さい録音を大きく持ち上げた。背景の雑音が残る可能性","wpn_casing_dirt":"とても小さい音","wpn_revolver_hammer":"元の音が小さい","wpn_shotgun_double_close":"木より金属の響きが長い","wpn_indoor_pistol":"部屋の響きは計算で作った","wpn_indoor_rifle":"部屋の響きは計算で作った","wpn_indoor_shotgun":"部屋の響きは計算で作った","wpn_far_pistol_800":"反響の長さは計算で足した。風や波に似て聞こえる可能性","wpn_far_rifle_800":"反響の長さは計算で足した。雷に似て聞こえる可能性","wpn_far_shotgun_800":"反響の長さは計算で足した。雷に似て聞こえる可能性"}
