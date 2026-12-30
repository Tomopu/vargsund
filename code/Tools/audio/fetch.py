"""ElevenLabs の状態 JSON から生成物を SourceAssets/audio/raw に保存し、台帳を作る。
使い方: python3 -I fetch.py 状態.json ...   （署名つき URL は台帳に残さない）"""
import json, sys, pathlib, urllib.request, concurrent.futures as cf
ROOT = pathlib.Path(__file__).resolve().parents[2]
RAW = ROOT / "SourceAssets/audio/raw"
KEYS = [  # (指示文の先頭, 名前)
 # 銃の操作と薬きょう（x）
 ("Loud clear foley of a semi-automatic","x_assault_ar_rack_b"),("Loud clear foley of a revolver cylinder","x_revolver_close_b"),("Loud clear foley of a brass cartridge","x_revolver_load_b"),
 ("Polymer handgun magazine release","x_pistol9_mag_out"),("Loaded handgun magazine pushed","x_pistol9_mag_in"),("Heavy all-steel pistol magazine","x_pistol_45_mag_out"),("Steel pistol magazine seated","x_pistol_45_mag_in"),("Heavy steel pistol slide","x_pistol_45_rack"),
 ("Long stamped steel submachine gun magazine unlatched","x_smg_mag_out"),("Long stamped steel submachine gun magazine pushed","x_smg_mag_in"),("Open bolt submachine gun","x_smg_rack"),
 ("Curved steel rifle magazine rocked","x_assault_ak_mag_out"),("Curved steel rifle magazine hooked","x_assault_ak_mag_in"),("Loose rugged rifle bolt carrier","x_assault_ak_rack"),
 ("Light aluminium carbine magazine released","x_assault_ar_mag_out"),("Light aluminium carbine magazine pushed","x_assault_ar_mag_in"),("Carbine charging handle","x_assault_ar_rack"),
 ("Revolver cylinder latch pressed","x_revolver_open"),("Revolver ejector rod","x_revolver_eject"),("One cartridge dropped into a revolver","x_revolver_load"),("Revolver cylinder pushed shut","x_revolver_close"),("Revolver hammer thumbed","x_revolver_hammer"),
 ("One plastic shotgun shell pushed","x_shotgun_pump_load"),("Old double barrel shotgun lever","x_shotgun_double_open"),("Two spent shotgun shells","x_shotgun_double_eject"),("Single shotgun shell dropped into","x_shotgun_double_load"),("Heavy double barrel shotgun snapped","x_shotgun_double_close"),
 ("Hunting rifle bolt handle lifted","x_rifle308_bolt_open"),("Hunting rifle bolt pushed forward","x_rifle308_bolt_close"),("One long rifle cartridge pressed","x_rifle308_load"),("Heavy precision rifle bolt unlocked","x_sniper_bolt_open"),("Heavy precision rifle bolt driven","x_sniper_bolt_close"),
 ("One empty brass case landing on soft","x_casing_dirt"),("Single empty brass case bouncing","x_casing_wood"),("Lone empty brass case","x_casing_stone"),("Spent plastic shotgun hull","x_shell_drop"),
 # 銃声の作り直し（響きつき、r）
 ("Field recording of a single 9mm pistol shot from","r_pistol9_open_a"),("Real outdoor range recording, one handgun","r_pistol9_open_b"),("Field recording of a single 9mm pistol shot inside","r_pistol9_wood_a"),("Real recording of one handgun","r_pistol9_wood_b"),("Field recording of a single .308 hunting rifle shot from","r_rifle308_open_a"),("Real outdoor recording, one powerful bolt","r_rifle308_open_b"),("Field recording of a single .308 hunting rifle shot inside","r_rifle308_wood_a"),("Real recording of one powerful bolt","r_rifle308_wood_b"),("Field recording of a single 7.62x39 rifle shot from","r_ak_open_a"),("Real outdoor recording, one old military","r_ak_open_b"),("Field recording of a single 7.62x39 rifle shot inside","r_ak_wood_a"),("Real recording of one old military","r_ak_wood_b"),
 # 海の作り直し（w）
 ("One small wave sliding","w_small_a"),("Gentle single swell","w_small_b"),("Medium ocean wave","w_mid_a"),("Lone wave rolling","w_mid_b"),("Big heavy ocean breaker","w_big"),("Low deep rumble of an open sea","w_low"),
 ("Single loud handgun","s_pistol_b"),("Single loud compact submachine","s_smg_b"),("Single loud small-bore","s_assault_ar_b"),
 # 銃ごとの銃声（s）
 ("Exactly one 9mm polymer","s_pistol"),("Exactly one .45 calibre","s_pistol_45"),("Exactly one .357 magnum","s_revolver"),("Exactly one 9mm submachine","s_smg"),("Exactly one 12 gauge pump","s_shotgun_pump"),("Exactly one double barrel","s_shotgun_double"),("Exactly one .308 bolt","s_rifle"),("Exactly one heavy barrel","s_sniper"),("Exactly one 7.62x39","s_assault_ak"),("Exactly one 5.56 carbine","s_assault_ar"),
 # 遊びの追加分（e）
 ("Heavy fists pounding","e_pound_a"),("Body and shoulder slamming","e_pound_b"),("Wooden door plank splitting","e_crack"),("Old wooden door smashed open, boards","e_burst"),
 ("Distant thunder rolling low","e_thfar_a"),("Faraway thunder grumbling","e_thfar_b"),("Close thunder strike","e_thnear"),("Metal flask held under a stream","e_scoop"),("Cupped hands scooping","e_hands"),
 ("Hand line fishing cast","e_cast"),("Fish thrashing at the water","e_fish"),("Dry kindling catching","e_light"),("Log dropped onto a burning","e_add"),("Campfire put out with","e_out"),("Small metal pot of water at","e_boil"),
 ("Fresh fish frying","e_sizzle"),("Small flashlight button","e_lampon"),("Pocket torch switch","e_lampoff"),("Climber's palms","e_grab"),("Both boots landing","e_land"),
 ("Man's short breathy effort","e_effort_a"),("Tired man pushing","e_effort_b"),("Man struck in the ribs","e_hurt_a"),("Adult man hit on the shoulder","e_hurt_b"),("Exhausted man's final","e_last"),
 ("Slow limping footsteps","e_step"),("Clumsy heavy sprinting","e_steprun"),("Limp clothed body","e_fall"),("Storm gust slamming","e_gust"),("Canvas flap lifted","e_uiopen"),("Cloth cover laid","e_uiclose"),("Person lying down in a sleeping","e_sleep"),
 ("Boot footsteps walking slowly on packed dirt","foot_dirt_walk"),("Boot footsteps running on packed dirt","foot_dirt_run"),
 ("Boot footsteps walking slowly through damp grass","foot_grass_walk"),("Boot footsteps running through damp grass","foot_grass_run"),
 ("Boot footsteps walking slowly on loose gravel","foot_gravel_walk"),("Boot footsteps running on loose gravel","foot_gravel_run"),
 ("Boot footsteps walking slowly on old hollow","foot_wood_walk"),("Boot footsteps running on hollow","foot_wood_run"),
 ("Footsteps wading","foot_water_walk"),
 ("Sick man's low dry moan","inf_m_idle"),("Sick woman's faint","inf_f_idle"),("Man's sudden sharp inhale","inf_m_alert"),
 ("Woman's sudden sharp gasp","inf_f_alert"),("Man running while panting","inf_m_chase"),("Woman panting in ragged","inf_f_chase"),
 ("Man's short violent","inf_m_attack"),("Woman's short violent","inf_f_attack"),("Man struck","inf_m_hurt"),("Woman struck","inf_f_hurt"),
 ("Man's last long","inf_m_death"),("Woman's last long","inf_f_death"),
 ("Single 9mm pistol","wpn_pistol_shot"),("Single hunting rifle","wpn_rifle_shot"),("Pistol dry fire","wpn_dry_fire"),
 ("Pistol magazine change","wpn_pistol_reload"),("Bolt-action rifle bolt","wpn_rifle_bolt"),("Rifle cartridge","wpn_rifle_load"),
 ("Heavy axe swung","wpn_axe_swing"),("Wooden baseball bat swung","wpn_bat_swing"),("Axe hitting a clothed","wpn_axe_hit_body"),
 ("Axe chopping","wpn_axe_hit_wood"),("Wooden bat hitting","wpn_bat_hit_body"),
 ("Man with flu","body_m_cough"),("Woman with flu","body_f_cough"),("Person retching","body_vomit"),("Person shivering","body_shiver"),
 ("Exhausted runner","body_breath_loop"),("Human heartbeat","body_heart_loop"),("Person drinking","body_drink"),("Person eating","body_eat"),
 ("Gauze bandage","body_bandage"),("Cotton cloth torn","body_cloth_tear"),
 ("Wind through a conifer","amb_forest_wind"),("Steady moderate rain","amb_rain_out"),("Steady rain on a wooden","amb_rain_in"),
 ("Cold sea waves","amb_waves"),("Quiet cold northern","amb_night_forest"),("Small campfire","amb_campfire"),("Old wooden cabin interior","amb_cabin_creak"),
 ("Old wooden door opening","obj_door_open"),("Old wooden door closing","obj_door_close"),("Locked door","obj_door_locked"),
 ("Wooden kitchen cupboard","obj_cupboard"),("Tin can lid","obj_can_open"),("Full tin can","obj_can_pick"),
 ("Canvas backpack","obj_bag_open"),("Small item grabbed","obj_pickup"),("Wooden match","obj_match"),
 ("Very soft fingertip","ui_tap"),("Single page of","ui_page"),("Small leather strap","ui_confirm"),("Dull low knuckle","ui_deny"),
 # 作り直し（b）と追加
 ("One loud handgun","wpn_pistol_shot_b"),("One loud high-powered","wpn_rifle_shot_b"),("Knuckle knocking twice","ui_deny_b"),
 ("Striking a wooden match","obj_match_b"),("Tin can tapped","obj_can_pick_b"),("Foley footsteps in tall","foot_grass_walk_b"),
 ("Rusty hinge","obj_door_open_b"),("Thin wooden stick","wpn_bat_swing_b"),("Person running through ankle","foot_water_run"),
 # 追加依頼：土台の環境音（bed）、単発の声（call）、ファスナー（zip）、荷物（gear）
 ("Gentle wind high in tall pine","bed_canopy"),("Birch leaves","bed_leaves"),("Quiet open countryside","bed_air"),("Distant sea surf","bed_sea_far"),
 ("Calm small waves","bed_shore"),("Light sea breeze","bed_coast_breeze"),("Wind brushing through tall dry","bed_meadow_grass"),("Faint daytime grasshoppers","bed_meadow_insects"),
 ("Still night air","bed_night_air"),("Sparse conifer","bed_night_branches"),("Distant night crickets","bed_night_insects"),("Slow dark water","bed_night_shore"),
 ("Single chaffinch","call_chaffinch"),("Single willow warbler","call_warbler"),("Distant song thrush","call_thrush_far"),("Great tit short","call_tit"),("Goldcrest","call_goldcrest"),
 ("Woodpecker","call_woodpecker"),("Hooded crow","call_crow"),("Herring gull","call_gull"),("Oystercatcher","call_oystercatcher"),("Distant curlew","call_curlew_far"),
 ("Distant tawny owl","call_owl_far"),("Tawny owl sharp","call_owl_short"),("Red fox","call_fox_far"),("Roe deer","call_deer_far"),("One bush cricket","call_cricket"),
 ("Dry twig","call_twig"),("Large bird taking","call_wings"),
 ("Large backpack zipper opened","zip_bag_open_slow"),("Backpack zipper yanked","zip_bag_open_fast"),("Large backpack zipper pulled closed","zip_bag_close_slow"),("Backpack zipper zipped","zip_bag_close_fast"),
 ("Jacket front metal zipper pulled down","zip_jacket_open"),("Jacket front metal zipper pulled up","zip_jacket_close"),("Plastic backpack buckle","zip_buckle"),("Heavy jacket put on","zip_jacket_wear"),
 ("Jacket and backpack fabric","gear_cloth_walk"),("Backpack bouncing","gear_cloth_run"),("Few small metal","gear_rattle_walk"),("Tin can and loose","gear_rattle_run"),
 ("Leather strap creaking","gear_strap_walk"),("Leather straps and buckles","gear_strap_run"),("Heavy overloaded","gear_heavy_walk"),("Heavy full rucksack","gear_heavy_run"),
 # 試聴後の作り直し（c）
 ("Low wet throat gurgle","inf_c_gurgle"),("Teeth grinding","inf_c_teeth"),("Trapped air","inf_c_valve"),("Small dry throat","inf_c_click"),
 ("Feral person's sudden","inf_c_alert"),("Feral person's ragged","inf_c_chase"),("Tight raspy","inf_c_chase_small"),("Feral person's single","inf_c_attack"),("Throat clogging","inf_c_death"),
 ("Tired hiker","body_c_breath"),("One boot step","foot_c_water_walk_a"),("Single slow boot","foot_c_water_walk_b"),("One hard running","foot_c_water_run_a"),("Runner's foot","foot_c_water_run_b"),
 ("Exactly one pistol","wpn_c_crack"),("Pistol slide","wpn_c_slide"),("Diffuse outdoor echo","wpn_c_tail"),("Teeth chattering","body_c_chatter"),("Jacket fabric trembling","body_c_tremble"),
 # 食べ物と飲み物
 ("Food can opened","eat_can_open"),("Metal spoon","eat_can_eat"),("Spoon dropped","eat_can_end"),("Foil ration","eat_crunch_open"),("Biting a hard dry","eat_crunch_eat"),
 ("Apple rubbed","eat_fruit_open"),("One crisp bite","eat_fruit_eat"),("Chocolate bar","eat_soft_open"),("Chocolate square","eat_soft_eat"),("Stiff dried fish","eat_dry_open"),("Slow quiet chewing","eat_dry_eat"),
 ("Dirt brushed","eat_raw_open"),("Biting a hard raw","eat_raw_eat"),("One quiet swallow","eat_end_hands"),("Empty food wrapper","eat_end_wrapper"),
 ("Metal flask cap unscrewed","drink_flask_open"),("Drinking from a metal","drink_flask_drink"),("Metal flask cap screwed","drink_flask_end"),
 ("Plastic water bottle","drink_bottle_open"),("Drinking from a plastic","drink_bottle_drink"),("Empty thin plastic","drink_bottle_end"),
 ("Soda can","drink_can_open"),("Drinking a fizzy","drink_can_drink"),("Empty aluminium","drink_can_end"),
 # 治療
 ("One pill","med_blister_pop"),("Swallowing a tablet","med_c_swallow"),("Plastic pill bottle","med_pillbottle"),("Syringe plastic cap","med_injection_prep"),("Syringe plunger","med_injection_push"),
 ("Small glass bottle","med_disinfect_pour"),("Short sharp air","med_disinfect_sting"),("Gauze strip","med_bandage_pull"),("Cotton bandage","med_bandage_wrap"),("Cloth strip pulled","med_bandage_tighten"),
 ("End of a thin","med_bandage_tear"),("Two wooden slats","med_splint_place"),("Cloth strip wrapped","med_splint_tie"),("Full food can lifted","obj_c_can_pick"),
 # 組み合わせ用の素材
 ("Tablets rattling","part_pills"),("Thin trickle","part_pour"),("Carbonated drink","part_fizz"),("Close-up of cold soda","fizz_dense"),("Fresh soda foam","fizz_surge"),("Sparse fine soda","fizz_sparse"),("Pressurised soda can","fizz_open"),("Popping candy","fizz_candy"),("Effervescent tablet","fizz_tablet"),("Cola poured","fizz_foam"),("Crushing an empty","part_crush"),("Fingernail flicking","part_flick")]
gens = {}
for f in sys.argv[1:]:
    d = json.loads(pathlib.Path(f).read_text())
    for g in d["generations"]:
        if g["id"] not in gens or g.get("content_url"): gens[g["id"]] = g
rows, count = [], {}
MAN = RAW.parent / "manifest.json"
old = {r["id"]: r for r in json.loads(MAN.read_text())} if MAN.exists() else {}   # 一度付けた番号は変えない
for r in old.values(): count[r["name"]] = max(count.get(r["name"], 0), r["take"])
for g in gens.values():
    name = next(n for p, n in KEYS if g["prompt"].startswith(p))
    if g["id"] in old: rows.append(dict(old[g["id"]], status=g["status"], duration=g.get("duration_secs"), url=g.get("content_url"))); continue
    count[name] = count.get(name, 0) + 1
    rows.append(dict(name=name, take=count[name], id=g["id"], prompt=g["prompt"], status=g["status"],
        duration=g.get("duration_secs"), credits=g["price"]["credits"], url=g.get("content_url"), file=f"{name}_{count[name]:02d}.mp3"))
def get(r):
    u = r.pop("url")
    if not u: return r["file"] + " " + r["status"]
    if not u.startswith("https://elevenlabsusercontent.com/"): return "想定外の配信元"
    p = RAW / r["file"]
    if not p.exists(): p.write_bytes(urllib.request.urlopen(urllib.request.Request(u, headers={"User-Agent": "curl/8"}), timeout=60).read())
RAW.mkdir(parents=True, exist_ok=True)
with cf.ThreadPoolExecutor(8) as ex: bad = [x for x in ex.map(get, rows) if x]
(RAW.parent / "manifest.json").write_text(json.dumps(rows, ensure_ascii=False, indent=1))
print(len(rows), "件", "合計", round(sum(r["credits"] for r in rows), 1), "未保存:", bad, "欠けた種類:", [n for _, n in KEYS if n not in count])
