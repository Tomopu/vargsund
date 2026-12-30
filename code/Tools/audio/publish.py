"""試聴ページ（Preview/audio/index.html）と docs/AUDIO.md を作る。"""
import json, html, collections
from catalog import write as write_catalog
from voices import CHOSEN
from build import ROOT
rows = json.loads((ROOT/"SourceAssets/audio/built.json").read_text())
# 名前: (日本語名, 推奨音量 0〜1, 鳴らし方)
I = {}
for k, j in dict(dirt="土", grass="草", gravel="砂利", wood="木の床").items():
    I[f"foot_{k}_walk"] = (f"足音・{j}・歩き", .45, "足が着いた瞬間。同じ番号を続けない。高さ±5%。しゃがみは音量半分")
    I[f"foot_{k}_run"] = (f"足音・{j}・走り", .7, "足が着いた瞬間。同じ番号を続けない。高さ±5%")
I["foot_water_walk"] = ("足音・浅い水・歩き", .5, "足が着いた瞬間。同じ番号を続けない。高さ±5%")
I["foot_water_run"] = ("足音・浅い水・走り", .7, "足が着いた瞬間。同じ番号を続けない。高さ±5%")
for g, j in dict(m="男", f="女").items():
    for k, n, v, h in (("idle","うめき",.5,"6〜15秒おきに不規則。3D、20mで消える"),("alert","気づき",.85,"見つけた瞬間に1回。3D、40m"),
        ("chase","追跡",.75,"追っている間、間を0.2〜0.8秒あけて続ける。同時に3体まで"),("attack","攻撃",.9,"腕を振り出す瞬間。3D、25m"),
        ("hurt","被弾",.8,"当たった瞬間。命中音と重ねる"),("death","死亡",.8,"倒れ始めに1回。他の声を止める")):
        I[f"inf_{g}_{k}"] = (f"感染者（{j}）・{n}", v, h+"。個体ごとに高さを0.92〜1.06で固定")
    I[f"body_{g}_cough"] = (f"せき（{j}）", .7, "インフルエンザの間、20〜50秒おき。感染者に聞こえる扱い")
I.update({
 "wpn_pistol_shot":("拳銃・発射",1,"2D+3D。鳴った間は環境音を0.3秒だけ6dB下げる。高さ±2%"),"wpn_pistol_indoor":("拳銃・発射（屋内）",1,"屋根のある場所で撃った時。屋外用と切り替える"),"wpn_rifle_shot":("小銃・発射",1,"拳銃と同じ。遠くの銃声は高域を削り、距離分だけ遅らせる"),
 "wpn_dry_fire":("空撃ち",.5,"弾が無い時"),"wpn_pistol_reload":("拳銃・再装填",.6,"動きの長さに合わせて番号を選ぶ"),"wpn_rifle_bolt":("小銃・ボルト操作",.6,"撃った後"),
 "wpn_rifle_load":("小銃・弾込め",.55,"1発ごと"),"wpn_axe_swing":("斧・振り",.6,"振り始め。高さ±5%"),"wpn_bat_swing":("バット・振り",.6,"振り始め。高さ±5%"),
 "wpn_axe_hit_body":("斧・体に命中",.85,"当たった瞬間"),"wpn_axe_hit_wood":("斧・木に命中",.8,"木、扉、壁。まき割り"),"wpn_bat_hit_body":("バット・体に命中",.85,"当たった瞬間"),
 "body_vomit":("嘔吐",.75,"Survivor.Vomited が呼ばれた時"),"body_shiver":("震え",.4,"体温35.5度未満で8〜15秒おき"),"body_breath_loop":("荒い息（ループ）",.45,"スタミナ30未満で0.5秒かけて出し入れ"),
 "body_heart_loop":("心音（ループ）",.5,"体力30未満か血液40未満。悪いほど速さを1.0→1.35"),"body_drink":("飲む",.55,"飲む動きに合わせる"),"body_eat":("食べる",.5,"食べる動きに合わせる"),
 "body_cloth_tear":("布を裂く",.6,"布から包帯を作る時"),
 "amb_forest_wind":("針葉樹の風（ループ）",.35,"昼の森。風の強さで0.2〜0.6"),"amb_rain_out":("雨・屋外（ループ）",.45,"雨の強さで0.15〜0.6"),"amb_rain_in":("雨・屋内（ループ）",.4,"屋内に入ったら1秒で切り替える"),
 "amb_waves":("波（ループ）",.4,"海岸からの距離で弱める。80mで消える"),"amb_night_forest":("夜の森（ループ）",.3,"夜。風と2秒で入れ替える"),"amb_campfire":("たき火（ループ）",.5,"3D、12mで消える"),"amb_cabin_creak":("小屋のきしみ（ループ）",.35,"木造の屋内"),
 "obj_door_open":("扉を開ける",.6,"3D、15m"),"obj_door_close":("扉を閉める",.65,"3D、20m"),"obj_door_locked":("鍵のかかった扉",.55,"開かない時"),"obj_cupboard":("棚を開ける",.55,"棚、引き出し"),
 "obj_can_open":("缶を開ける",.55,"缶切りやナイフを使う時"),"obj_can_pick":("缶を拾う",.5,"金属の物"),"obj_bag_open":("鞄を開ける",.5,"持ち物の画面を開く時"),"obj_pickup":("物を拾う",.5,"金属以外の物"),"obj_match":("マッチを擦る",.55,"着火の動き"),
 "ui_tap":("UI・押す",.4,"通常のボタン"),"ui_page_a":("UI・画面の切り替え（案A 低くやわらかい一音）",.4,"3案から1つ選ぶ"),"ui_page_b":("UI・画面の切り替え（案B 短い空気の音）",.4,"3案から1つ選ぶ"),"ui_page_c":("UI・画面の切り替え（案C 控えめな二音）",.4,"3案から1つ選ぶ"),"ui_confirm":("UI・決定、装備",.45,"装備した時、作った時"),"ui_deny":("UI・できない",.4,"使えない時")})
# 追加分
for k, (n, v, h) in {
 "chaffinch":("ズアオアトリのさえずり",.32,"昼の森。18〜50秒おき、15〜60m"),"warbler":("キタヤナギムシクイのさえずり",.26,"昼の森と草地。22〜60秒おき、15〜60m"),"thrush_far":("ウタツグミ・遠い声",.3,"朝夕に多く。30〜80秒おき、60〜150m"),
 "tit":("シジュウカラの仲間・地鳴き",.24,"昼の森。12〜38秒おき、8〜35m"),"goldcrest":("キクイタダキ・細い地鳴き",.2,"針葉樹。25〜70秒おき、8〜30m"),"woodpecker":("キツツキのドラミング",.28,"昼の森。45〜110秒おき、40〜140m"),
 "crow":("カラス",.22,"昼。50〜120秒おき、40〜150m"),"gull":("カモメ",.3,"海岸の昼と明け方。15〜45秒おき、30〜150m"),"oystercatcher":("ミヤコドリ",.25,"海岸。30〜90秒おき、20〜90m"),"curlew_far":("ダイシャクシギ・遠い声",.28,"海岸と草地の明け方。50〜130秒おき、80〜200m"),
 "owl_far":("フクロウ・遠い声",.34,"夜。28〜75秒おき、60〜180m"),"owl_short":("フクロウ・短い声",.24,"夜。50〜120秒おき、25〜80m"),"fox_far":("キツネ・遠い声",.22,"夜。70〜160秒おき、100〜250m"),"deer_far":("ノロジカ・遠い声",.2,"夜と明け方。80〜170秒おき、80〜200m"),
 "cricket":("草むらの虫",.3,"夏の夜の草地と林の縁。9〜28秒おき、3〜12m。気温5度未満では鳴らさない"),"twig":("枝の折れる音",.14,"夜の森。40〜110秒おき、15〜50m。感染者の足音と紛らわしいので控えめに"),"wings":("羽ばたき",.12,"鳥の近くで銃声か走る音がした時と、70〜160秒おき")}.items(): I[f"call_{k}"] = (n, v, h)
for k, (n, v, h) in {"canopy":("土台・高い梢の風",.8,"昼の森"),"leaves":("土台・葉擦れ",.8,"昼の森"),"air":("土台・遠くの空気",.8,"昼の森と草地"),"sea_far":("土台・遠い波",.8,"海辺の昼夜。海から200mまで"),"shore":("土台・波打ち際",.8,"明け方の海辺"),
 "coast_breeze":("土台・海風",.8,"海辺"),"meadow_grass":("土台・草の風",.8,"昼の草地"),"meadow_insects":("土台・昼の虫",.7,"昼の草地。15度以上"),"night_air":("土台・夜の空気",.9,"夜の森と海辺"),"night_branches":("土台・夜の枝",.9,"夜の森"),
 "night_insects":("土台・夜の虫",.6,"夜の森と草地。5度以上"),"night_shore":("土台・夜の波打ち際",.8,"夜の海辺")}.items(): I[f"bed_{k}"] = (n, v, h+"。ほかの層と始まりをずらして繰り返す")
I.update({"zip_bag_open_slow":("背負い袋を開ける・ゆっくり",.5,"しゃがみ中、静かに開ける時"),"zip_bag_open_fast":("背負い袋を開ける・速い",.6,"ふつうに開ける時。感染者に8mまで聞こえる"),"zip_bag_close_slow":("背負い袋を閉める・ゆっくり",.5,"しゃがみ中"),"zip_bag_close_fast":("背負い袋を閉める・速い",.6,"ふつうに閉める時"),
 "zip_jacket_open":("服の前を開ける",.45,"脱ぎ始め"),"zip_jacket_close":("服の前を閉める",.45,"着終わり"),"zip_buckle":("バックルを留める",.5,"背負い袋を背負った時、外す時"),"zip_jacket_wear":("服を着る",.45,"着る動き。前を閉める音と続ける")})
for k, n in dict(walk="歩き", run="走り").items():
    v = 1 if k == "run" else .7
    I[f"gear_cloth_{k}"] = (f"荷物・布のこすれ・{n}", round(.45*v,2), "背負い袋か厚い服の時、一歩ごと。足音と同時")
    I[f"gear_rattle_{k}"] = (f"荷物・中の物のかちゃかちゃ・{n}", round(.4*v,2), "缶・金具・弾を持つ時だけ。0.02〜0.05秒遅らせ、鳴る確率は中身の量で30〜90%")
    I[f"gear_strap_{k}"] = (f"荷物・革ひもとバックル・{n}", round(.35*v,2), "0.05秒遅らせ、確率30〜50%")
    I[f"gear_heavy_{k}"] = (f"荷物・重い背負い袋・{n}", round(.55*v,2), "重さが上限の6割を超えたら、布のこすれに足す。走る速さも落ちる")
F = "食べる動きの"
I.update({"eat_can_open":("缶詰・開ける",.55,F+"始め"),"eat_can_eat":("缶詰・さじで食べる",.45,F+"途中で1〜3回"),"eat_can_end":("缶詰・食べ終わり",.45,F+"終わり"),"eat_crunch_open":("堅パン・包みを破る",.5,F+"始め"),"eat_crunch_eat":("堅パン・かじる",.45,F+"途中"),
 "eat_fruit_open":("りんご・袖でふく",.4,F+"始め"),"eat_fruit_eat":("りんご・かじる",.45,F+"途中"),"eat_soft_open":("チョコ・包みを開く",.45,F+"始め"),"eat_soft_eat":("チョコと木の実・かむ",.4,F+"途中"),"eat_dry_open":("干し魚・ちぎる",.5,F+"始め"),"eat_dry_eat":("干し魚・かむ",.4,F+"途中"),
 "eat_raw_open":("生のいも・土を払う",.4,F+"始め"),"eat_raw_eat":("生のいも・かじる",.45,F+"途中"),"eat_end_hands":("食べ終わり・飲み込んで手を払う",.4,"りんご、干し魚、いもの終わり"),"eat_end_wrapper":("食べ終わり・包みを丸める",.4,"堅パン、チョコの終わり"),
 "drink_flask_open":("水筒・ふたを開ける",.45,"飲む動きの始め"),"drink_flask_drink":("水筒・飲む",.5,"飲む動きの途中"),"drink_flask_end":("水筒・ふたを閉める",.45,"飲む動きの終わり"),"drink_bottle_open":("ペットボトル・ふたを回す",.45,"飲む動きの始め"),"drink_bottle_drink":("ペットボトル・飲む",.5,"飲む動きの途中"),
 "drink_bottle_end":("ペットボトル・へこむ",.45,"飲み終わり"),"drink_can_full":("炭酸の缶・通し",.55,"開けてから飲み終わりまで通しで1回。開ける音が感染者に8mまで聞こえる"),"drink_can_strong":("炭酸の缶・通し（強め）",.55,"泡の勢いが強い版。通しの代わりに使う"),"drink_can_open":("炭酸の缶・開ける",.55,"飲む動きの始め。感染者に8mまで聞こえる"),"drink_can_drink":("炭酸の缶・飲む",.5,"飲む動きの途中"),"drink_can_end":("炭酸の缶・つぶす",.45,"飲み終わり"),
 "med_blister_pop":("錠剤・ぱちっと押し出す",.55,"押し出す瞬間だけ使う時"),"med_blister":("錠剤・押し出して水で飲む",.55,"抗菌薬、解熱剤、活性炭"),"med_pillbottle":("薬瓶・振って出す",.5,"瓶入りの薬"),"med_injection_prep":("注射・キャップを外してはじく",.5,"注射の始め"),"med_injection_use":("注射・刺して押し込み、抜く",.45,"注射の後半"),
 "med_injection":("注射・通し",.5,"通しで1回鳴らす時"),"med_disinfect":("消毒",.5,"Medicine.Disinfectant"),"med_bandage":("包帯・通し",.5,"Medicine.CleanBandage"),"med_bandage_pull":("包帯・引き出す",.5,"手当ての段階1"),"med_bandage_wrap":("包帯・巻く",.5,"段階2。巻く回数だけ"),"med_bandage_tighten":("包帯・締める",.5,"段階3"),"med_bandage_tear":("包帯・端を裂く",.5,"段階4"),
 "med_splint":("添え木を当てて縛る",.5,"Medicine.Splint")})
WEAK = {"inf_m_idle":"測定では規則的な呼吸も続く母音もない。舌打ちや歯の音が、人ではなく虫や機械に聞こえないか要確認","inf_f_idle":"男の声と同じ素材を高くした部分がある。かちかちした音が多すぎないか要確認","inf_m_attack":"獣の声に近い可能性","inf_f_chase":"2番は、大きすぎた一息目を下げ、残りを上げた",
 "drink_can_full":"開ける音、泡、飲み込む音を別々に作って重ねた","drink_can_strong":"泡が飲む音とほぼ並ぶ大きさ。長く感じないか要確認","foot_grass_run":"原音が小さく、増幅で雑音が目立つ可能性","foot_water_run":"しぶきが少なく、硬い音に寄る番号がある","wpn_pistol_shot":"破裂と低音は合成を重ねた。作り物っぽく聞こえないか要確認","wpn_pistol_indoor":"部屋の響きは合成","body_breath_loop":"8秒と短め。長く続くと繰り返しに気づく可能性",
 "wpn_axe_swing":"低音中心で iPhone では弱い可能性","wpn_bat_swing":"低音中心の原音から高域を残して使用","body_heart_loop":"iPhone のスピーカーでは弱い可能性","obj_pickup":"原音が小さい","obj_match":"炎の部分が短い","ui_page_a":"合成音。好みで選ぶ","ui_page_b":"合成音","ui_page_c":"合成音",
 "call_chaffinch":"4番は2番を少し低くした音","call_cricket":"4番は3番を少し低くした音。元が小さく背景の雑音が残る","call_gull":"元の音が小さめ","call_oystercatcher":"一声ずつの素材を並べて作った","call_wings":"羽音より布や紙をはたく音に近い可能性","bed_meadow_insects":"虫の声がごく薄い","bed_night_insects":"49秒と短く、虫の調子が耳に残る可能性",
 "gear_cloth_walk":"重なりが多く、一歩ずつの区切りが甘い番号がある","gear_strap_walk":"元の音が小さく、雑音が目立つ可能性","eat_dry_eat":"元の音が小さい","eat_end_hands":"手を払う音が弱く、飲み込む音が中心","drink_flask_open":"元の音が小さい","med_disinfect":"ふた・水・息を別々に作ってつないだ","med_injection":"部品をつないで作った。押し込む音が弱い","med_injection_use":"刺す・抜く音は布の音で控えめに表現","med_pillbottle":"振る音とふたの音をつないだ"}
NEW = {
 "door_pound":("扉を叩く（感染者）",.9,"外から叩くたび。1〜2.5秒の不ぞろいな間で。扉の位置で鳴らす"),"door_crack":("扉の板が割れ始める",.85,"扉の丈夫さが減った節目。叩く音に重ねる"),"door_burst":("扉が破られて開く",1,"壊れた瞬間に1回。叩く音は止める"),
 "thunder_far":("雷・遠い",.7,"嵐の間、20〜70秒おき。光ってから3〜10秒遅らせる"),"thunder_near":("雷・近い",1,"まれに。光ってから0.3〜1.5秒遅らせる。屋内では高い音を削る"),"wind_gust":("突風が建物に当たる",.75,"嵐の間、12〜40秒おき。屋内向け"),
 "water_scoop":("川で水筒に汲む",.5,"汲む動きの始め"),"water_hands":("手ですくう",.5,"手で飲む動きの始め。続けて飲む音"),"fish_cast":("釣り・仕掛けを投げる",.5,"投げた瞬間。錘が落ちるのは約1.2〜1.4秒後"),"fish_pull":("釣り・引き上げる",.6,"かかって引く間"),
 "fire_light":("火がつく",.5,"マッチの後。終わりにたき火のループを重ねて入れる"),"fire_add":("薪を足す",.55,"薪を置いた瞬間"),"fire_out":("火が消える",.55,"消した瞬間。たき火のループを0.5秒で止める"),"boil":("湯が沸く",.45,"沸いている間。2個を1秒重ねて交互に"),"cook_sizzle":("焼ける",.45,"焼いている間。2個を1秒重ねて交互に"),
 "lamp_on":("懐中電灯・つける",.4,"光がつく瞬間"),"lamp_off":("懐中電灯・消す",.4,"光が消える瞬間"),"vault_grab":("乗り越え・手をつく",.55,"手がついた瞬間"),"vault_land":("乗り越え・着地",.6,"足が着いた瞬間"),
 "body_m_effort":("主人公（男）・力む息",.45,"斧、乗り越え、重い物。毎回は鳴らさず半分ほど"),"body_m_hurt":("主人公（男）・殴られた声",.65,"当たった瞬間。0.6秒は重ねない"),"body_m_death":("主人公（男）・最後の息",.6,"倒れた後に1回。ほかの声を止める"),"sleep_in":("横になる",.45,"眠る画面の始め"),
 "inf_step":("感染者・引きずる足音",.45,"歩きの一歩ごと。声を出していない時の手がかりになる"),"inf_step_run":("感染者・走る足音",.7,"走りの一歩ごと"),"inf_body_fall":("感染者・倒れる",.75,"体が地面に当たる瞬間。最初の小さな音は膝、0.26秒後が胴"),
 "ui_open":("画面を開く",.4,"持ち物などを開く時"),"ui_close":("画面を閉じる",.4,"閉じる時")}
I.update(NEW)
SEA = {"sea_wave_small":("海・小さい波",.6,"水ぎわの場所で1回ずつ。7〜14秒ごとに不規則に"),"sea_wave_mid":("海・中くらいの波",.7,"水ぎわの場所で1回ずつ"),"sea_wave_big":("海・大きい波",.8,"外海だけ。水ぎわの場所で1回ずつ"),
 "bed_sea_low":("土台・海の低い響き",.8,"昼夜とも。水ぎわからの距離で音量を変える（表）"),"bed_sea_wash":("土台・水ぎわの細かい水音",.6,"波の間が無音にならないように薄く敷く。近い波の倍率の1.5乗で、早めに消す"),"bed_sea_wind":("土台・海の風",.6,"風の強さで音量を変える。穏やかな日はほとんど鳴らさない")}
I.update(SEA)
from publish_arms import ARMS, WEAK_ARMS, SHORT
I.update(ARMS)
WEAK.update({"wpn_shotgun_double_shot":"ポンプ式と音色が近い","wpn_smg_shot":"拳銃9mmと音色が近い（同じ弾）","wpn_sniper_shot":"散弾銃に近い低さ。小銃との違いが分かるか要確認","door_pound":"一打ずつの素材を不ぞろいに並べ直した","fish_cast":"水音は魚の素材の一部。錘にしては大きい可能性","fish_pull":"糸の音は投げる音の一部を小さく敷いた","fire_add":"置く音とぱちぱちを別々に作って重ねた","vault_grab":"手、服、息を別々に作って重ねた","lamp_off":"2番はつける音を低くした","body_m_hurt":"0.3秒前後と短い。うめきではなく息が詰まる声に聞こえるか要確認","body_m_effort":"喘ぎに聞こえないか要確認","sleep_in":"息の部分が寝息に聞こえるか要確認","wind_gust":"4番だけ、打ち付ける音のない風"})
for k in ("wpn_shotgun_double_shot","wpn_smg_shot","wpn_sniper_shot"): WEAK.pop(k, None)
WEAK.update(WEAK_ARMS)
CAT = [("Footsteps","足音"),("Infected","感染者"),("Weapons","武器"),("Body","体"),("Ambience","環境"),("Objects","物"),("UI","UI"),("Nature","鳥と夜の声"),("Gear","ファスナーと荷物"),("Food","食べ物と飲み物"),("Medical","治療"),("Life","暮らし（水・火・料理・明かり）")]
grp = collections.OrderedDict()
for r in rows: grp.setdefault(r["name"], []).append(r)
assert set(grp) == set(I), set(grp) ^ set(I)
size = sum((ROOT/r["file"]).stat().st_size for r in rows)/1e6
folder = lambda n: grp[n][0]["file"].split("/")[3]
gone = {}
for r in json.loads((ROOT/"SourceAssets/audio/retired/retired.json").read_text()): gone.setdefault(r["name"], []).append(r)
OLD = {**{k: k for k in gone}, "med_bandage": "body_bandage", "ui_page_a": "ui_page"}   # 新しい名前 → 聴き比べる前の音
MIX = [("mix_day_forest","昼の森・3分","風と葉の3層に、鳥を不規則に重ねた"),("mix_night_forest","夜の森・3分","夜の空気・枝・虫の3層に、フクロウや獣を不規則に重ねた"),("mix_run_light","背負い袋で走る・軽い荷物・30秒","足音、布、少しの金具"),("mix_run_heavy","背負い袋で走る・重い荷物・30秒","足音、布、重い袋、缶や道具")]
esc = html.escape
def btn(path, label, no, sec, v, loop): return f'<button data-src="../../{esc(path)}" data-vol="{v}" data-loop="{int(loop)}" aria-label="{esc(label)} {no}">{no}<small>{sec:.1f}秒</small></button>'
def row(n):
    t, v, how = I[n]; b = "".join(btn(r["file"], t, i, r["sec"], v, r["loop"]) for i, r in enumerate(grp[n], 1))
    if n in OLD and grp[n][0].get("group") == "redo": b = '<span class="cap">新しい音</span>'+b+'<span class="cap">前の音</span>'+"".join(btn(r["file"], "前の "+t, i, r["sec"], v, r["loop"]) for i, r in enumerate(gone[OLD[n]], 1))
    w = f'<p class="weak">{esc(WEAK[n])}</p>' if n in WEAK else ""
    return f'<div class="row"><div><h3>{esc(t)}</h3><p>{esc(how)}</p>{w}</div><div class="btns">{b}</div><label class="ng"><input type="checkbox" value="{esc(t)}（{n}）">直したい</label></div>'
G = lambda n: grp[n][0].get("group"); names = list(I)
ORDER = [f"inf_{g}_{k}" for g in "mf" for k in ("alert","chase","attack","hurt","death")]
def sample(k, t, d): return f'<div class="row"><div><h3>{t}</h3><p>{d}</p></div><div class="btns"><button data-src="mix/{k}.wav" data-vol="1" data-loop="0" aria-label="{t}">再生</button></div><label class="ng"><input type="checkbox" value="{t}（{k}）">直したい</label></div>'
OLD5 = lambda n: [btn(f"SourceAssets/audio/v5/{p.name}", "前の版 "+I[n][0], i, dur(p), I[n][1], False) for i, p in enumerate(sorted((ROOT/"SourceAssets/audio/v5").glob(n+"_*.ogg")), 1)]
def dur(p):
    from measure import load, SR
    return len(load(p))/SR
def new(n): return [btn(r["file"], I[n][0], i, r["sec"], I[n][1], r["loop"]) for i, r in enumerate(grp[n], 1)]
def group(t, how, name, parts, picks):
    b = "".join(f'<span class="cap">{c}</span>'+"".join(x) for c, x in parts); r = "".join(f'<label><input type="radio" name="{name}" value="{esc(t)}（{name}）：{p}">{p}</label>' for p in picks)
    return f'<div class="row"><div><h3>{esc(t)}</h3><p>{how}</p></div><div class="btns">{b}</div><div class="pick">{r}</div></div>'
def one(k, t, d): return f'<div class="row"><div><h3>{t}</h3><p>{d}</p></div><div class="btns"><button data-src="mix/{k}.wav" data-vol="1" data-loop="0" aria-label="{t}">再生</button></div><label class="ng"><input type="checkbox" value="{t}（{k}）">直したい</label></div>'
sec = '<section id="arms"><h2>銃10丁の仕上げ</h2><p><b>聴いてほしいこと：二発目のように聞こえる音が無いか。銃どうしの強さの順が自然か。連射がひとつながりに聞こえるか。</b></p><p>選んでもらった「本物②（近い録音＋中距離の録音）」の作り方で、10丁すべてを作りました。</p>'
sec += one("mix_arms_scene","拳銃 → 小銃 → 連射","拳銃を3発、小銃を1発撃ってボルトを操作し、もう1発。最後に自動小銃を4発と9発。ゲームと同じ音量の比です。")+one("mix_arms_all","10丁を続けて聴く","下の一覧の順に、1発ずつ。ゲームと同じ音量の比です。")
sec += '<h3 class="sub">1発ずつ</h3>'+"".join(row(f"wpn_{g}_shot") for g in ("pistol9","pistol_45","revolver","smg","shotgun_pump","shotgun_double","rifle308","sniper","assault_ak","assault_ar"))
sec += '<h3 class="sub">連射（5発、続けて12発）</h3>'+one("mix_arms_burst_smg","短機関銃","毎分800発")+one("mix_arms_burst_assault_ak","自動小銃・7.62×39","毎分600発")+one("mix_arms_burst_assault_ar","自動小銃・5.56","毎分750発")
sec += '<h3 class="sub">遠い銃声と屋内</h3>'+one("mix_arms_far","遠い銃声を続けて聴く","拳銃・小銃・散弾銃の順に、それぞれ 100m・300m・800m。")+"".join(row(n) for n in ARMS if "_far_" in n or "_indoor_" in n)
sec += '<h3 class="sub">再装填と操作、薬きょう</h3>'+"".join(row(n) for n in ARMS if not n.endswith(("_shot","_auto","_tail")) and "_far_" not in n and "_indoor_" not in n)
sec += '''</section><section id="sea"><h2>海の聴き比べ</h2><p>どれも60秒で、平均の大きさをそろえています。もう一度押すと止まります。</p>'''
seab = lambda k, t: f'<button data-src="mix/{k}.wav" data-vol="1" data-loop="0" aria-label="{t}">再生<small>60秒</small></button>'
sec += group("昼の海", "水ぎわから6mほどに立った時の音です。", "sea", [("今の音", [seab("sea_now_day","今の昼の海")]),("A 穏やかな入り江", [seab("sea_A_day","A 穏やかな入り江・昼")]),("B うねりのある外海", [seab("sea_B_day","B うねりのある外海・昼")])], ("A","B","場所で A と B を使い分ける","どれも違う"))
sec += one("sea_now_night","今の夜の海","")+one("sea_A_night","A 穏やかな入り江・夜","波を小さく、間を長く")+one("sea_B_wind","B 外海・風の強い日","大きい波を増やし、間を短く")+one("sea_walk","B 水ぎわから歩いて離れる","はじめの8秒は水ぎわ、そこから約140mまで離れます。近い波が消え、低い響きが残ります")
sec += '<h3 class="sub">部品をひとつずつ聴く</h3>'+"".join(map(row, SEA))+"</section>"
sec += '<section id="play"><h2>前回の新しい音</h2><p>扉、天気、火、水、主人公の声などの28種類です。</p>'+"".join(map(row, NEW))+'</section><section id="soda"><h2>炭酸</h2>'
sec += group("炭酸の缶", "泡の音を新しく作り、主役にしました。開ける、泡が立つ、飲む、泡が残って消える、の順に続けて鳴ります。", "drink_can", [("今回の3個", new("drink_can_full")),("強め", new("drink_can_strong")),("前の版（開ける）", OLD5("drink_can_open")),("前の版（飲む）", OLD5("drink_can_drink"))], ("今回の3個","強め","どちらも違う"))
sec += '<h3 class="sub">動きに合わせて分けて鳴らす用</h3>'+row("drink_can_open")+row("drink_can_drink")+'</section><section id="uipage"><h2>画面の切り替え音を選ぶ</h2>'
sec += group("UI・画面の切り替え", "3案から1つ選んでください。", "ui_page", [("案A 低くやわらかい一音", new("ui_page_a")),("案B 短い空気の音", new("ui_page_b")),("案C 控えめな二音", new("ui_page_c"))], ("案A","案B","案C","どれも違う"))
sec += '</section><section id="fixed"><h2>確定した感染者の声</h2>'
sec += sample("mix_voice_m","感染者（男）・続けて聴く","気づき→追跡→攻撃→被弾→死亡の順に鳴ります。")+sample("mix_voice_f","感染者（女）・続けて聴く","気づき→追跡→攻撃→被弾→死亡の順に鳴ります。")
sec += '<h3 class="sub">ひとつずつ聴く</h3>'+"".join(map(row, ORDER))+'<h3 class="sub">ほかに確定・修正した音</h3>'+"".join(map(row, ("body_shiver",)))+"</section>"
first = [n for n in names if G(n) == "redo" and not n.startswith("ui_page")]; first.sort(key=lambda n: not n.endswith("_idle"))
sec += f'<section id="redo"><h2>前回作り直した音</h2><p>前の音と聴き比べられます。</p>{"".join(map(row, first))}</section>'
sec += '<section id="new"><h2>前回の追加</h2><h3 class="sub">混ぜた見本</h3><p>本番の鳴らし方に近づけた見本です。本番では毎回、鳴る順番と間隔が変わります。</p>'
sec += "".join(f'<div class="row"><div><h3>{t}</h3><p>{d}</p></div><div class="btns"><button data-src="mix/{k}.wav" data-vol="1" data-loop="0" aria-label="見本 {t}">再生</button></div><label class="ng"><input type="checkbox" value="見本 {t}（{k}）">直したい</label></div>' for k, t, d in MIX)
for gk, t in (("calls","鳥と夜の声"),("gear","ファスナーと荷物"),("food","食べ物と飲み物"),("medical","治療"),("beds","土台の環境音（それだけでは静かです）")): sec += f'<h3 class="sub">{t}</h3>'+"".join(row(n) for n in names if G(n) == gk and not n.startswith(("drink_can_full","drink_can_strong","drink_can_open","drink_can_drink")))
sec += "</section>"
for f, j in CAT:
    ns = [n for n in names if folder(n) == f and G(n) is None]
    if ns: sec += f'<section id="{f}"><h2>{j}（最初の版のまま）</h2>'+"".join(map(row, ns))+"</section>"
page = f'''<!doctype html><html lang="ja"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>VARGSUND 効果音の試聴</title>
<style>:root{{color-scheme:dark}}body{{margin:0;background:#171a1b;color:#dfe3e1;font:16px/1.6 -apple-system,"Hiragino Sans",sans-serif}}main{{max-width:960px;margin:auto;padding:32px 20px 120px}}h1{{font-size:24px;margin:0 0 8px}}h2{{font-size:19px;margin:40px 0 8px}}h3{{font-size:16px;margin:0}}p{{margin:2px 0;color:#a3aca8;font-size:14px}}
nav a{{color:#dfe3e1;margin-right:16px}}.row{{display:grid;grid-template-columns:1fr minmax(0,340px) auto;gap:16px;align-items:center;padding:12px 0;border-top:1px solid #2b3032}}.btns{{display:flex;flex-wrap:wrap;gap:8px}}button{{min-width:48px;min-height:44px;border:1px solid #485053;border-radius:8px;background:#222728;color:inherit;font:inherit;cursor:pointer}}button small{{display:block;font-size:11px;color:#a3aca8}}button.on{{background:#c9d6cf;color:#111}}button.on small{{color:#333}}button.err{{border-color:#d0806a}}
.sub{{margin:28px 0 8px;font-size:17px}}.cap{{flex-basis:100%;font-size:12px;color:#a3aca8}}.weak{{color:#e0b27a}}.pick{{display:flex;flex-direction:column}}.pick label{{min-height:44px;display:flex;align-items:center;gap:8px;font-size:14px;white-space:nowrap}}.cap:empty{{display:none}}.ng{{white-space:nowrap;font-size:14px;min-height:44px;display:flex;align-items:center;gap:6px}}footer{{position:fixed;inset:auto 0 0;background:#101213;border-top:1px solid #2b3032;padding:10px 20px;display:flex;flex-wrap:wrap;gap:16px;align-items:center;justify-content:center}}footer button{{padding:0 16px}}@media(max-width:700px){{.row{{grid-template-columns:1fr}}}}</style>
<main><h1>VARGSUND 効果音の試聴</h1><p>番号を押すと鳴り、もう一度押すと止まります。環境音・荒い息・心音は繰り返します。自動では鳴りません。</p><p>橙色の文は、作り手が弱いと見ている点です。聴いての確認はまだです。</p>
<nav><a href="#arms">銃10丁</a><a href="#sea">海の聴き比べ</a><a href="#play">前回の新しい音</a><a href="#soda">炭酸</a><a href="#uipage">画面の切り替え音</a><a href="#fixed">確定した感染者の声</a><a href="#redo">前回作り直した音</a><a href="#new">前回の追加</a>{"".join(f'<a href="#{f}">{j}</a>' for f, j in CAT if f'<section id="{f}">' in sec)}</nav>{sec}</main>
<footer><label>全体の音量 <input id="vol" type="range" min="0" max="1" step=".01" value=".6"></label><label><input id="game" type="checkbox" checked>ゲーム内の推奨音量で鳴らす</label><button id="stop">止める</button><button id="copy">選んだ内容をコピー</button></footer>
<script>const a=new Audio();a.preload="none";let cur=null;const $=s=>document.querySelector(s);
const vol=()=>{{a.volume=$("#vol").value*($("#game").checked&&cur?+cur.dataset.vol:1)}};const stop=()=>{{a.pause();cur&&cur.classList.remove("on");cur=null}};
document.querySelectorAll("[data-src]").forEach(b=>b.onclick=()=>{{const same=cur===b;stop();if(same)return;cur=b;b.classList.add("on");a.src=b.dataset.src;a.loop=b.dataset.loop==="1";vol();a.play().catch(()=>{{if(cur===b){{b.classList.add("err");b.title="このブラウザでは再生できません";stop()}}}})}});
a.onended=stop;$("#vol").oninput=vol;$("#game").onchange=vol;$("#stop").onclick=stop;
$("#copy").onclick=async e=>{{const t=[...document.querySelectorAll(".ng input:checked")].map(x=>x.value).join("\\n");const b=e.currentTarget;try{{await navigator.clipboard.writeText(t?"直したい音:\\n"+t:"");b.textContent=t?"コピーしました":"選ばれていません"}}catch{{b.textContent="コピーできません"}}setTimeout(()=>b.textContent="「直したい」をコピー",1800)}};</script></html>'''
(ROOT/"Preview/audio").mkdir(parents=True, exist_ok=True); (ROOT/"Preview/audio/index.html").write_text(page)
md = f'''# 音

効果音は VARGSUND 用に ElevenLabs（`eleven_text_to_sound_v3`）で新しく作った。銃声とポンプ操作だけは、CC0 の実銃の録音（`docs/CREDITS.md`）から作った。既存作品の音や声は指定していない。音楽は入れていない。

- できあがり：{len(rows)} 個、{len(grp)} 種、{size:.1f}MB（`Assets/_Project/Audio`）。元の音：{len(list((ROOT/"SourceAssets/audio/raw").glob("*.mp3")))} 個（`SourceAssets/audio/raw`、台帳は `manifest.json`）
- フロー：`wjNSLKYsD4eItW2vLfbR`
- 聴感：**未確認**。波形・スペクトル・音量・最大値・つなぎ目の測定だけで判定した。試聴は `Preview/audio/listen12.html`
- 形式：短い音と体のループはモノラル WAV 44.1kHz 16bit。1.1秒より長い鳥・食べ物・治療の音は、左右が同じ OGG。環境音はステレオ OGG
- 最大値：全ファイル -1.4dBFS 以下、振り切れ 0

## Unity での設定

| 対象 | 読み込み方 | 圧縮 |
|---|---|---|
| 足音、武器、UI、感染者 | Decompress On Load | ADPCM |
| 1.5秒より長い体と物の音 | Compressed In Memory | Vorbis 70% |
| `body_*_loop` | Decompress On Load | PCM か ADPCM（つなぎ目を守る） |
| 環境音、土台 | Streaming | Vorbis 70% |
| `Nature`、`Food`、`Medical` の OGG | Compressed In Memory、**Force To Mono を入れる（Normalize は切る）** | Vorbis 70% |

同時に鳴らす数は 24 まで。優先は、銃声と感染者の気づき・攻撃 → 自分の体 → 足音 → 環境。

## 作り直し方

`Tools/audio` で `python3 build.py`（前回分の整音）→ `build2.py`（追加と作り直し。`build2.py play` で遊びの追加分だけ、`build2.py arms` と `arms_mix.py` で銃だけ、`build2.py sea` と `sea_mix.py` で海だけ）→ `check2.py`（検査）→ `mixes.py`（見本）→ `publish.py`（この文書と元のページ）→ `embed_page.py`（渡すページ `Preview/audio/listen12.html`）。numpy、scipy、ffmpeg が必要。`fetch.py` は生成結果の保存用で、新しい生成はしない。

## 銃の音

- 銃声は、近い録音と中距離の録音を、破裂の時刻をそろえて重ねた（`arms.py`）。合成の破裂や低音は足していない。反響は音の中に入っているので、ゲーム側で足さない。
- 連射は、1発ごとに `_auto`、最後の発砲から 間隔×1.5 後に `_tail`。同じ1発を時間で2つに分けた物なので、足すと元に戻る。
- 遠い銃声は、中距離の録音の高い音を削り、反響を計算で長くした。屋内は、近い録音に木の部屋の響きを計算で付けた。
- 銃声の左右の広がりを残すため、`_shot` `_auto` `_tail` `wpn_far_` `wpn_indoor_` `wpn_pump` は Force To Mono を切る。

## 小さい音を持ち上げないための歯止め

`build2.py` は、書き出す前に使う部品をすべて調べる。元の一番大きい音より 12dB を超えて小さい部品、背景の雑音との差が 25dB に満たない部品があると、**何も書き出さずに止まり**、場所を表示する。鳴り続けていて背景を測れない素材だけは `CONT` に書いて例外にする。できあがりは `audit.py`（段差、飛び、途切れ、水っぽさ、終わり方、背景）で調べる。

## 聴いて選ばれた版（固定）

`voices.py` の `CHOSEN` に書いてある。書き換えない限り、作り直しても選ばれた版が残る。

| 音 | 選ばれた版 |
|---|---|
{chr(10).join(f"| {I[n][0]}（`{n}`） | {v} |" for n, v in CHOSEN.items())}

「最初の版」は `SourceAssets/audio/retired` から戻す。感染者の声は、混ざった版がそろって聞こえるように、音量（鳴っている部分の平均）を男女同じ値にし、4kHz より上の量を男女それぞれの中央値へ最大 3.5dB 寄せる。高さと長さは変えない。響きは足していない（場所の響きはゲーム側で全員に同じようにかける）。震えは最初の版と同じファイル。

## ゲームからの引き方

`Assets/_Project/Audio/catalog.json` の `sounds` を `id` で引く。`files` から前回と違う番号を選び、高さは `pitchMin`〜`pitchMax` の乱数にする。`pitchPerActor` が true の音（感染者）は、個体ごとに一度だけ決めて固定する。`maxVoices` は種類ごとの上限、`maxVoicesTotal` は全体の上限。`spatial` が false の音は距離を使わない。距離の値は設計の目安で、ゲーム内での調整はまだ。


## 弱いと見ている音

''' + "\n".join(f"- {I[n][0]}：{w}" for n, w in WEAK.items()) + "\n"
md += """
## 環境音の鳴らし方

録音のように聞こえるかは、混ぜ方で決まる。土台は止めずに流し、声は一つずつ場所を決めて鳴らす。

### 時間帯と場所

| 場面 | 土台の層 | 単発の声 |
|---|---|---|
| 昼の森 | bed_canopy、bed_leaves、bed_air | chaffinch、warbler、tit、goldcrest、thrush_far、woodpecker、crow、wings |
| 明け方の海辺 | bed_sea_far、bed_shore、bed_coast_breeze | gull、oystercatcher、curlew_far |
| 昼の草地 | bed_meadow_grass、bed_meadow_insects、bed_air | warbler、curlew_far（朝）、crow |
| 夜の森 | bed_night_air、bed_night_branches、bed_night_insects | owl_far、owl_short、fox_far、deer_far、cricket、twig、wings |
| 夜の海辺 | bed_sea_far、bed_night_shore、bed_night_air | curlew_far（まれ）、owl_far（森側だけ） |

- 場面の切り替えは6〜10秒かけて入れ替える。層はそれぞれ違う位置から始める。長さが違うので、同じ重なりは戻りにくい。
- 層の音量は、20秒ほどかけて -3〜+2dB の間でゆっくり動かす。風が強い時は梢・葉・草を +3〜6dB。
- 明け方（日の出の前後1時間）は鳥の間隔を半分にする。昼は表のとおり、夕方は1.3倍。

### 天気

| 天気 | 土台 | 声 |
|---|---|---|
| 曇り | そのまま | そのまま |
| 弱い雨 | 雨を足し、葉を -3dB | 鳥の間隔を2倍 |
| 強い雨 | 雨を主にし、ほかを -8dB | 鳥と虫は止める。カラスとカモメだけ間隔を3倍で残す |
| 強い風 | 梢・草・海風を +6dB、小屋のきしみを足す | 声の間隔を2倍、聞こえる距離を6割に |
| 屋内 | 全体を -10dB、2kHz より上を削る | 距離を半分に。窓や扉が開いていれば -5dB |

### 声の決まり

- 間隔は「推奨音量と鳴らし方」の範囲から毎回乱数で決める。同じ番号を続けない。高さ±5%。
- 方向は自分の周り360度から選び、距離に合わせて高い音を削る。同じ種類は、続けて3回まで近い場所で鳴らし、その後は場所を変える。
- 銃声や感染者の気づきの後は、60〜120秒のあいだ、150m以内の鳥を止める。止まること自体が危険の合図になる。
- 同時に鳴らす声は3つまで。優先は、感染者・銃声 → 自分の体と足音 → 荷物 → 近い声 → 遠い声 → 土台。

### 荷物の音

足音とは別の層にし、一歩ごとに選んで鳴らす。続けて流すループにはしない。

| 状態 | 布 | かちゃかちゃ | 革ひも | 重い袋 |
|---|---|---|---|---|
| 荷物なし | 鳴らさない | 鳴らさない | 鳴らさない | 鳴らさない |
| 軽い（上限の6割まで） | 100% | 30〜75%（中の金属の数で決める） | 45% | 鳴らさない |
| 重い（6割を超える） | 100% | 80% | 60% | 100% |

しゃがみ歩きは歩きの音を半分の音量で。かちゃかちゃ鳴る荷物は、感染者に聞こえる距離を 3m 伸ばす。
"""
from sea_mix import NEAR, SCENE
md += "\n## 海の鳴らし方\n\n鳴り続けるのは低い響きと風だけにし、波は1回ずつ水ぎわで鳴らす。同じ大きさの中で、直前の3個は選ばない。高さは ±6%、音量は -3〜+1.5dB の乱数。\n\n| 水ぎわからの距離 | 近い波 | 低い響き（bed_sea_low） | 高い音を削る境目 |\n|---|---|---|---|\n"
md += "".join(f"| {d}m | {w:.2f} | {l:.2f} | {'削らない' if c >= 20000 else str(c)+'Hz'} |\n" for d, w, l, c in NEAR)
md += "\n| 場面 | 小・中・大の割合 | 間隔 | 波の倍率 | 低い響きの倍率 | 風の倍率 |\n|---|---|---|---|---|---|\n"
md += "".join(f"| {dict(A_day='A 入り江・昼',A_night='A 入り江・夜',B_day='B 外海・昼',B_wind='B 外海・強い風')[k]} | {'・'.join(f'{round(x*100)}%' for x in w)} | {a}〜{b}秒 | {v} | {l} | {g} |\n" for k, (w, (a, b), v, l, g) in SCENE.items())
for f, j in CAT:
    md += f"\n## {j}\n\n| 用途 | ファイル ← 生成ID | 指示文 | 推奨音量 | 鳴らし方 |\n|---|---|---|---|---|\n"
    for n in (n for n in I if folder(n) == f):
        t, v, how = I[n]; ids = "<br>".join(f'`{r["file"].split("/")[-1]}` ← `{r["id"]}`' for r in grp[n]); pr = "<br>".join(dict.fromkeys(r["prompt"] for r in grp[n]))
        md += f"| {t} | {ids} | {pr} | {v} | {how} |\n"
cat = write_catalog(grp, I)
md += "\n## 最終のファイル名の一覧\n\n| 種類（id） | ファイル | 音量 | 高さ | 同時 | 届く距離 |\n|---|---|---|---|---|---|\n"+"".join(f"| `{c['id']}` | {'<br>'.join('`'+f.split('Audio/')[1]+'`' for f in c['files'])} | {c['volume']} | {c['pitchMin']}〜{c['pitchMax']} | {c['maxVoices']} | {str(c['maxDistance'])+'m' if c['spatial'] else '—'} |\n" for c in cat)
(ROOT/"docs/AUDIO.md").write_text(md); print(len(rows), len(grp), round(size,1), collections.Counter(folder(r["name"]) for r in rows))
