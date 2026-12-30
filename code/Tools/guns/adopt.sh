#!/bin/zsh
# adopt.sh 名前 元のフォルダ : 完成品の銃を、変換 → プレハブ → 検査 → 撮影まで進める。結果は写しの Preview/guns。本体へは stage.sh publish で入れる
G=${0:A:h}; n=$1; s=${2:A}; T=~/Library/Caches/VargsundWorldStage; A=$T/Assets/_Project/Art/Guns/$n
[[ -f $s/$n.blend ]] || { echo "無い $s/$n.blend"; exit 2; }
[[ -n $VARGSUND_HEAVY ]] || exec $G/../heavy.sh $0 $n $s
cd $T; zsh Tools/world/stage.sh pull; W=$(mktemp -d); blender -b --disable-autoexec --python-exit-code 1 $s/$n.blend -P $G/adopt.py -- $n $s $W 2>&1 | grep -aE '^@@|Error|line [0-9]'; [[ -f $W/$n.fbx ]] || exit 3
[[ -z $RAW ]] && grep -q "$n=dict" $G/tone.py && blender -b --python-exit-code 1 -P $G/tone.py -- $n $s $W 2>&1 | grep -aE '^@@|Error|line [0-9]' # ゲーム用の色（鉄の明るさ・木の色）
mkdir -p $A; rm -f $W/patch.json; cp $W/* $A/; rm -r $W; for m in GunBuilder GunShots; do zsh Tools/world/stage.sh unity ${m}_$n -executeMethod Vargsund.World.EditorTools.$m.Run -gun $n -quit; done; grep $n Preview/guns/check_$n.txt; echo ADOPTED $n
