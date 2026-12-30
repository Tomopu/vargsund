"""了承済みの素材だけを取得する。Rocketbox (MIT) / Poly Haven (CC0)。"""
import concurrent.futures as cf, hashlib, json, pathlib, sys, time, urllib.parse, urllib.request
ROOT = pathlib.Path(__file__).resolve().parent.parent / 'SourceAssets'
UA = {'User-Agent': 'asset-fetcher/1.0'}
MODELS = '''bolt_action_rifle_7_62 service_pistol baseball_bat hatchet machete crowbar_01 ammo_box medical_box medical_tape russian_food_cans_01 can_rusted long_life_food plastic_bottle_gallon modified_thermos vintage_flashlight plastic_jerrycan metal_jerrycan_green old_military_crate wooden_crate_02 barrel_03 Barrel_01 cardboard_box_01 covered_car old_tyre concrete_road_barrier_02 utility_box_01 wooden_picnic_table painted_wooden_cabinet painted_wooden_table painted_wooden_chair_01 old_bed_frame steel_frame_shelves_01 metal_office_desk Sofa_01 stone_fire_pit rock_07 rock_09 rock_face_01 rock_moss_set_01 namaqualand_boulder_04 tree_stump_01 dead_tree_trunk fern_02 shrub_03 shrub_04 weed_plant_02 fir_sapling grass_medium_01 modular_chainlink_fence modular_electricity_poles'''.split()
TEX = '''forest_ground_04 forrest_ground_01 grass_path_2 aerial_grass_rock brown_mud_leaves_01 rock_face_03 gravel_road asphalt_02 rocky_terrain_02 coast_sand_01'''.split()
AV = 'Male_Adult_01 Male_Adult_05 Male_Adult_08 Female_Adult_01 Female_Adult_03 Construction_Male_01 Medical_Male_01 Wood_Male_01'.split()
AN = 'm_crouch_idle m_crouch_in m_crouch_out m_drunk_gestic_02 m_idle_drunk_01 m_idle_drunk_02 m_idle_neutral_01 m_idle_look_around_01 m_run_fast_01 m_run_neutral_01 m_run_injured m_run_slow_01 m_run_start m_run_stop m_walk_bruised m_walk_drunk m_walk_neutral_01 m_walk_slow_01 m_walk_fast_01 m_walk_start m_walk_stop f_walk_injured f_walk_drunk f_run_injured f_idle_drunk_01 m_turn_left_180_to_walk m_turn_right_180_to_walk'.split()

def get(url):
    for i in range(4):
        try:
            return urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=120).read()
        except Exception:
            if i == 3: raise
            time.sleep(2 * (i + 1))

def save(job):
    url, dest, size, md5 = job
    base = ROOT.resolve(); dest = (ROOT / dest).resolve()
    assert dest.is_relative_to(base), dest
    if dest.exists() and dest.stat().st_size == size: return size
    data = get(url)
    if len(data) != size or (md5 and hashlib.md5(data).hexdigest() != md5):
        raise RuntimeError(f'内容が一致しない: {dest.name} {len(data)}/{size}')
    dest.parent.mkdir(parents=True, exist_ok=True); dest.write_bytes(data)
    return size

def poly(n):
    d = json.loads(get('https://api.polyhaven.com/files/' + n)); out = []
    if n in MODELS:
        g = d['gltf']['1k']['gltf']
        out.append((g['url'], f'polyhaven/models/{n}/{n}.gltf', g['size'], g.get('md5')))
        out += [(f['url'], f'polyhaven/models/{n}/{p}', f['size'], f.get('md5')) for p, f in g.get('include', {}).items()]
    else:
        for k in ('Diffuse', 'nor_gl', 'arm'):
            f = d[k]['1k']['jpg']; out.append((f['url'], f'polyhaven/textures/{n}/{k}.jpg', f['size'], f.get('md5')))
    return out

tree = json.load(open(sys.argv[1]))['tree']; jobs = []
for x in tree:
    p = x['path'].split('/')
    if x['type'] != 'blob': continue
    if (x['path'].startswith('Assets/Avatars/') and p[3] in AV) or (x['path'].startswith('Assets/Animations/') and p[-1].replace('.max.fbx', '') in AN) or x['path'].upper().startswith('LICENSE'):
        jobs.append(('https://raw.githubusercontent.com/microsoft/Microsoft-Rocketbox/master/' + urllib.parse.quote(x['path']), 'rocketbox/' + x['path'], x['size'], None))
with cf.ThreadPoolExecutor(5) as ex:
    for r in ex.map(poly, MODELS + TEX): jobs += r
    print(len(jobs), 'files', round(sum(j[2] for j in jobs) / 1e6), 'MB', flush=True)
    bad = 0; tot = 0
    for f in [ex.submit(save, j) for j in jobs]:
        try: tot += f.result()
        except Exception as e: bad += 1; print('NG', e, flush=True)
print('完了', round(tot / 1e6), 'MB 失敗', bad)
