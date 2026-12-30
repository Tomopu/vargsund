"""書き出した実データ（clips.json・比率・三角形）から docs/CHARACTERS.md を作る。"""
import json, os, glob, re
R = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..')); A = R + '/Assets/_Project/Art/Characters'; C = json.load(open(A + '/Animations/clips.json'))['clips']
JP = dict(WorkFill='片ひざをついて水筒に汲む', WorkScoop='両手ですくって飲む', WorkFire='片ひざで火をつつく', WorkFish='立って糸を持ち、しゃくる', SitDown='腰を下ろす', SitIdle='座って火に手をかざす', StandUp='座った所から立つ', Torch_HoldR='懐中電灯を右手で構える（腕だけ）', Torch_HoldL='懐中電灯を左手で構える（腕だけ）', Inf_IdleStill='首を折って立ち尽くす', Inf_IdleRock='前へ傾いて揺れ続ける', Inf_IdleEat='しゃがみ込んで食べる', Inf_IdleListen='急に顔を上げ、音の方を向く', Vault='乗り越える', StepUp='段に上がる', Inf_HitHead='頭に当たる（上半身）', Inf_HitBody='胴に当たる（上半身）', Inf_HitArmL='左腕に当たる（上半身）', Inf_HitArmR='右腕に当たる（上半身）', Inf_HitLegL='左脚に当たり片ひざをつく', Inf_HitLegR='右脚に当たり片ひざをつく', Inf_PoundFists='扉を拳と前腕で叩く', Inf_PoundShoulder='扉へ肩からぶつかる', Inf_DeathSide='横へ倒れる', Inf_DeathKnees='ひざから崩れる', Inf_DeathRun='走った勢いで前へ倒れる', Idle='立つ', LookAround='見回す', Walk='歩く', WalkSlow='ゆっくり歩く', WalkFast='早歩き', Run='走る', Sprint='全力で走る', WalkInjured='けがをして歩く', RunInjured='けがをして走る', WalkStart='歩き出す', WalkStop='歩きから止まる', RunStart='走り出す', RunStop='走りから止まる', Turn180L='左へ振り向く', Turn180R='右へ振り向く', CrouchWalk='しゃがみ歩き', CrouchIdle='しゃがむ', CrouchIn='しゃがみ込む', CrouchOut='立ち上がる', Melee2H_Idle='両手持ちの構え', Melee2H_Swing='両手で横に振る', Melee2H_Overhead='両手で振り下ろす', Melee1H_Idle='片手持ちの構え', Melee1H_Swing='片手で振る', Pistol_Aim='拳銃を構える', Pistol_Fire='拳銃を撃つ', Pistol_Reload='拳銃の再装填', Rifle_Aim='猟銃を構える', Rifle_Ready='猟銃を下げて持つ', Rifle_Fire='猟銃を撃つ', Rifle_Bolt='遊底を動かす', Rifle_Reload='猟銃の再装填', PickUp='拾う', Drink='飲む', Bandage='包帯を巻く', Vomit='吐く', Cough='せき', HitFront='前から被弾', HitBack='後ろから被弾', DeathBack='死亡（あお向け）', DeathFront='死亡（うつ伏せ）', Inf_IdleA='ふらつくA', Inf_IdleB='ふらつくB', Inf_WalkA='さまようA', Inf_WalkB='さまようB', Inf_WalkC='早足', Inf_RunA='追うA', Inf_RunB='追うB', Inf_Sprint='全力で追う', Inf_Notice='気づく', Inf_AttackGrab='つかみかかる', Inf_AttackClaw='ひっかく', Inf_Stagger='のけぞる', Inf_DeathBack='倒れる（あお向け）', Inf_DeathFront='倒れる（うつ伏せ）')
N = [('SurvivorM', '主人公（男）'), ('SurvivorF', '主人公（女）'), ('InfectedFisher', '漁師'), ('InfectedMedic', '診療所の職員'), ('InfectedWoods', '森の作業員'), ('InfectedDrifter', '漂着者'), ('InfectedTowns', '町の住民')]
def table(rows): return '\n'.join('| ' + ' | '.join(map(str, r)) + ' |' for r in rows)
def clips(inf):
    out = [('名前', '内容', '秒', '繰り返し', '速さ m/s', '当たる時刻', '武器', '目印の時刻'), ('---',) * 8]
    for c in C:
        if c['name'].startswith('Inf_') == inf: out.append((f"`{c['name']}`", JP.get(c['name'], ''), f"{c['sec']:.2f}", '○' if c['loop'] else '', f"{c['speed']:.2f}" if c['speed'] else '', '、'.join(f'{h:.2f}' for h in c['hits']), {'bat': '両手（バット）', 'hatchet': '片手（斧）', 'pistol': '拳銃', 'rifle': '猟銃（左手に固定）', 'bottle': '容器'}.get(c['weapon'], ''), '、'.join(c['events'])))
    return table(out)
prop = [('人物', '身長 m', '頭身 前→後', '股下/身長 前→後', 'ひざ/身長 前→後', '下ろした手首/身長 前→後'), ('---',) * 6]; tri = [('人物', '近', '中', '遠'), ('---',) * 4]
wear = []
for n, j in N:
    p = f'{R}/Tools/characters/work/{n}_prop.json'
    if os.path.exists(p): b, a = json.load(open(p)); f = lambda k: f'{b[k]} → {a[k]}'; prop.append((f'{j} `{n}`', a['身長'], f('頭身'), f('股下比'), f('膝比'), f('下ろした手首比')))
    q = f'{A}/{n}/{n}.json'
    if os.path.exists(q): i = json.load(open(q)); T = dict(x.split(':') for x in i.get('parts', [])); tri.append((f'{j} `{n}`', *i['triangles']) if not T else (f'{j} `{n}`', sum(int(v) for k, v in T.items() if '_Wear_' not in k), '—', '—')); W = {}; [W.__setitem__(q, W.get(q, 0) + int(v)) for k, v in T.items() if '_Wear_' in k for q in [re.sub(r'_n\d+$|_h\d+$', '', re.sub(r'_n\d+$', '', k.split('_Wear_')[1]))]]; wear += [f'{k} {v}（{j}）' for k, v in W.items()]
open(R + '/docs/CHARACTERS.md', 'w').write(f'''# 人物と動き

人物・服・感染者・動きは、すべて VARGSUND のために作った独自のもの。素材の出どころは `docs/credits-characters.md`。

## 置き場所

- 人物: `Assets/_Project/Art/Characters/<名前>/<名前>.prefab`（色違いは `_B`、`_C`。主人公だけ）
- 動き: `Art/Characters/Animations/<名前>.fbx`、数値の一覧は `Animations/clips.json`
- 動かす表: `Animations/Survivor.controller`、`Animations/Infected.controller`（プレハブに設定済み）
- 武器: `Art/Characters/Weapons/`、姿の切り替え: `Art/Characters/Runtime/Outfit.cs`

## Animator の値

動きは体をその場で再生する。移動はゲーム側が行い、実際の速さを `Speed` に渡す（単位 m/s）。足の運びは速さに合わせて混ざる。

### 主人公（Survivor）

| 値 | 種類 | 意味 |
|---|---|---|
| `Speed` | float | 移動の速さ m/s |
| `Rate` | float | 足の運びの倍率（初めは 1）。立ちとしゃがみの移動に効く |
| `Crouch` / `Aim` | bool | しゃがむ／構える |
| `Weapon` | int | 0 素手、1 片手（斧など）、2 両手（バットなど）、3 拳銃、4 猟銃 |
| `Attack` | trigger | 振る（`Weapon` が 0〜2 の時） |
| `Fire` / `Reload` | trigger | 撃つ／再装填（`Weapon` が 3・4 の時）。猟銃は撃った後に遊底を自動で動かす |
| `Vault` / `StepUp` | trigger | 乗り越える／段に上がる。下の「越える・上がる」を参照 |
| `Hit` / `Die` / `Revive` | trigger | 被弾／死亡／立った姿勢へ戻す |
| `PickUp` / `Drink` / `Bandage` / `Vomit` / `Cough` | trigger | 生活の動き |

歩きながらの構え・射撃・殴り・飲む・包帯・せきは、上半身だけの層で重なる。

### 感染者（Infected）

| 値 | 種類 | 意味 |
|---|---|---|
| `State` | int | `InfectedState` と同じ番号。0 さまよう、1 気づく、2 追う、3 攻撃、4 探す、5 死亡 |
| `Speed` | float | 移動の速さ m/s |
| `Rate` | float | 足の運びの倍率（初めは 1）。さまよう・追うの移動に効く。値は下の表 |
| `Variant` | int | 0 と 1 で、さまよい方・最初の攻撃（つかむ／ひっかく）・倒れ方が変わる |
| `Attack` | trigger | `State` が 3 のまま攻撃を続ける時に、次の1回を最初から再生する |
| `Hit` / `Die` / `Revive` | trigger | のけぞる／倒れる／戻す。死亡は `State` ではなく `Die` で始まる |
| `HitPart` | int | `Hit` の前に入れる。0 頭、1 胴、2 左腕、3 右腕、4 左脚、5 右脚。-1（初めの値）は前からある全身ののけぞり |
| `DeathKind` | int | `Die` の前に入れる。0 後ろ、1 前、2 横（体の左へ）、3 ひざから、4 走った勢いで前へ。-1（初めの値）は `Variant` で後ろか前 |
| `Pound` / `PoundKind` | trigger / int | 扉を叩く。0 拳と前腕、1 肩から。どちらも全長 1.30 秒、0.55 秒で当たる |
| `Idle` | int | 立ち止まっている間（`State` 0、`Speed` 0.12 未満）の動き。0 立ち尽くす、1 揺れる、2 しゃがんで食べる、3 聞き耳。-1（初めの値）は前からある待機 |
| `Phase` | float | 0〜1。`Idle` の動きの始まる位置。個体ごとに乱数を入れると、並んでもそろわない |

`Idle` は立ち止まるたびに選び直す。歩き出す（`Speed` 0.2 超）と自動で抜ける。
頭・胴・腕の反応は上半身だけの層（`HitUpper`）で重なるので、走りや攻撃は止まらない。脚だけは全身で片ひざをつく（0.70 秒、0.24 秒で床）。
`DeathKind` 4 は、体が前へ約 1.7m 進む分を素材に含む（足もとの位置は動かない）。速さが 2.5 m/s を超える時に使うとつながりがよい。
扉を叩く間は `State` を 3 にしない（攻撃の動きへ移ってしまう）。2（追う）のままで、1回ごとに `Pound` を送る。扉の面は体の中心から前へ約 0.62m の想定。

攻撃は2種とも全長 1.30 秒、0.55 秒で手が最も前へ伸びる（`InfectedActor.HitMoment`、`SwingLength` と同じ）。

### 越える・上がる（主人公）

`PlayerMotor.Climb` の運び方に合わせた、その場の動き。**前進と体の上下は素材に含まない**。素材に入れたのは、腰の沈み・脚の引き上げ・手の位置だけ。

- `Vault`: 0.87 秒（`climbSeconds` 0.85）。0.24 秒で左手をつき、0.74 秒で右足から着地する。台の上面が、足もとの位置から見て最も近い時に +0.42m（`climbTop - 0.42`）になる前提で、足はその上を通る。
- `StepUp`: 0.73 秒（0.75）。0.28 秒で左足を掛け、そのひざに手を添える（台には手をつかない）。
- `Vaulted(over)` で、`over` が true なら `Vault`、false なら `StepUp` を送る。越えている間は `Outfit.Stowed = true` にすると、手の物がしまわれる。

### 作業・座る・懐中電灯（主人公）

| Animator の値 | 型 | 意味 |
|---|---|---|
| `Work` | Int | 0 なし、1 汲む、2 すくう、3 火の世話、4 釣り。入れている間は繰り返し、0 に戻すと立つ |
| `Sit` | Bool | true で腰を下ろして座り続け、false で立ち上がる |
| `Torch` | Int | 0 なし、1 右手、2 左手。`Outfit.ShowTorch` と同じ値を渡す |

- `Work` と `Sit` の間は、武器の構えと懐中電灯の腕を自動で外す。手の物は消えないので、`Outfit.Stowed = true` と `Outfit.ShowTorch(0)` を合わせて使う。
- 懐中電灯: 灯りがついている間 `int hand = Outfit.TorchHand(手の品物のID)` を求め、`Torch` と `ShowTorch(hand)` の両方に渡す。素手は右手、片手の武器と拳銃は左手、猟銃とバットは 0（持たない）。
- 光の出る所は `Outfit.TorchLens`（前 +Z が照らす向き）。0 の時は null なので、今までどおり胸の位置から照らす。

### 感染者の速さと足の運び

`InfectedActor` の速さを `Speed` に入れた時、混ざった動きの足が進む速さは次のとおり。ずれの分だけ足が滑るので、`Rate` を掛けて合わせる。

| 状態 | 移動の速さ m/s | 混ざる動き | 足の速さ m/s | 移動とのずれ | 合う `Rate` |
|---|---|---|---|---|---|
| さまよう（`Variant` 0） | 0.75 | 待機A＋歩きA | 0.60 | +26% | 1.26 |
| さまよう（`Variant` 1） | 0.75 | 歩きB＋歩きC | 0.75 | 0% | 1.00 |
| 探す（`Variant` 0） | 1.60 | 歩きC＋走りA | 1.48 | +8% | 1.08 |
| 探す（`Variant` 1） | 1.60 | 歩きC＋走りB | 1.45 | +10% | 1.10 |
| 追う | 5.10 | 走りA＋全力 | 4.96 | +3% | 1.03 |

足の速さは、混ぜる割合で歩幅と周期を平均した計算値。加速・減速の間は `Rate = 実際の速さ ÷ 足の速さ` で求める。

実際に動かして測った滑り（`InfectedFootTests`。着いた足先の水平の速さ ÷ 移動の速さ、平らな床）。「直した `Rate`」は、前後の偏りが 0 になるように上の表の値を直したもの。

| 状態 | 滑り | 前後の偏り | 横 | 測った時の `Rate` | 直した `Rate` |
|---|---|---|---|---|---|
| さまよう（`Variant` 0） | 9.0% | -1.8% | 5.2% | 1.26 | 1.24 |
| さまよう（`Variant` 1） | 4.4% | -4.1% | 0.6% | 1.00 | 0.96 |
| 探す（`Variant` 0） | 7.7% | -2.4% | 2.0% | 1.08 | 1.05 |
| 探す（`Variant` 1） | 9.7% | +5.2% | 2.4% | 1.10 | 1.16 |
| 追う | 5.5% | -1.8% | 1.3% | 1.03 | 1.01 |
| 曲がりながら追う（毎秒60度） | 18.2% | -2.7% | 17.0% | 1.03 | 1.01 |

曲がる時の横滑りは、体の向きが進む向きに平均 7.8 度遅れることが主な原因。

### 足の運びの位相

歩き・走りは、どれも左足で立つ真ん中を 0 にそろえてある。感染者の移動はすべて2歩み分（左右2回ずつ）の長さ。新しい移動の動きを足す時は `clips.py` の `align()` に名前を加える。

## 姿を変える（武器・袋・服）

`Outfit.Show(Inventory)` を持ち物が変わった時に呼ぶ。手・背中・腰の武器、袋、服が付け替わる。毎こま呼んでも、変わった時しか働かない。
拳銃・斧・バットは右手、猟銃は左手に固定する。バットは握りの端を両手で、猟銃は引き金の後ろの細い所を右手で持つ。猟銃は右手で遊底と弾倉を扱うため。袋を背負うと、背中の武器は袋の横へ移る。

| 使い方 | 意味 |
|---|---|
| `Show(Inventory)` | 持ち物の `Held` `Back` `Hip` `Bag` と、服の6か所から姿を決める |
| `Show(手, 背中, 腰, 袋, 服の印)` | 品物の名前で直接指定する。服の印は `Outfit.Bit("work_vest")` を足した数 |
| `Changed` | 姿が変わった時に呼ばれる。持ち物画面の絵を描き直す合図に使う |

今ある形（男女とも）: 袋 `canvas_bag`、ベスト `work_vest`、上着 `wool_coat`・`oilskin`、帽子 `wool_cap`、手袋 `work_gloves`、ズボン `thick_trousers`・`worn_trousers`、靴 `rubber_boots`・`worn_shoes`。

- 上着を着ている間、ベストと肩ひもは「上着の上に着る形」（部品名の末尾が `_over`）へ自動で替わり、背中の物は上着の厚み（`Outfit.coatDepth`）だけ後ろへずれる。
- 帽子をかぶると、頭の上の髪の板を隠す。
- 手袋・ズボン・靴は、体の手・脚・靴の面を写して作り、着けると元の面を消す（`gear.py`）。骨の重みが体と同じなので、下から突き抜けない。
- 長靴をはくと、ズボンの裾は長靴の中へ絞った形に替わる。上着を着ると、手袋の袖口は袖の中に隠れる。
- ズボン2種は `Legs`、手袋と靴2種は `Feet` の画像を共有する。
- 上着は1着ごとに画像を1組持つ（`<人物>_wool_coat_*.png` など）。ほかの服は `Wear` の1組を共有する。

主人公の部品の名前: `<人物>_Body_<隠す服の印の合計>`、`<人物>_Head_0`、`<人物>_Wear_<品物ID>`。末尾の `_h<印>` はその服を着ると消える部分、`_n<印>` はその服を着た時だけ出る部分（どちらも `_Body_` にも付く）。印の数は `Outfit.cs` と `Tools/characters/outfit.py` で同じ並びにする。

形だけを急いで確かめる時は `BAKE=256` を付けて `build_characters.py` を動かす。画像が小さい代わりに速く、Assets へは移らない。

## 主人公の動き

{clips(False)}

## 感染者の動き

{clips(True)}

## 体の比率

{table(prop)}

頭身は髪と帽子の厚みを除いて測った。目安（成人の頭身 約7.5、股下 46〜50%、ひざ 26〜28%）は依頼で示された範囲で、統計の原典とは照合していない。

## 三角形と距離

{table(tri)}

主人公は常にカメラの近くにいるので、近い形だけを持つ。上の数は服を足す前のもの。服の部品の三角形: {'、'.join(wear)}。体の部品は、服で隠れる分だけ減る。袋の本体は別に約 2,500。

感染者は約 3.2m で中、約 7.7m で遠へ切り替わる（画角 58 度、`QualitySettings.lodBias` 2 の時。倍率を変えると距離も比例して変わる）。素材は近・中が2つ、遠が1つ。

## 作り直す順番

作りかけは `Tools/characters/work/stage` に出る。Unity の `CharacterBuilder.Build` と `AnimationSetup.Run` が、材質とプレハブの作り直しの直前に Assets へまとめて移す。

```
blender -b --python Tools/characters/mocap_cache.py                       # 取得した動きを読む（1回だけ）
blender -b --python Tools/characters/build_characters.py -- [名前 ...]      # 人物
blender -b --python Tools/characters/rig_export.py -- SurvivorM            # 動きの基準の骨
blender -b --python Tools/characters/gear_from_design.py -- rifle:4200 hatchet:1400 bat:900
blender -b --python Tools/characters/build_anims.py -- export              # 動き（sheet で連続画像）
blender -b --python Tools/characters/check_mesh.py -- [名前 ...]            # 形の検査
Tools/unity.sh characters -executeMethod Vargsund.EditorTools.Characters.InfectedCheck.Run
python3 Tools/characters/make_docs.py
```
''')
print('ok', len(C))
