#!/bin/zsh
# 品物を最後まで作る： OUT=<Assets/_Project の場所> Tools/items/run.sh <品物...>。重い所は1つずつ順番待ちする
H=${0:A:h}; V=${H:h:h}; export OUT=${OUT:-$V/Assets/_Project}; w='DONE|LOOT|EXAM|PACK|Error|rror:|line [0-9]'
$V/Tools/heavy.sh blender -b -P $V/Tools/design/items.py -- "$@" 2>&1 | grep -E $w
/usr/bin/python3 $V/Tools/design/finish.py "$@"; /usr/bin/python3 $H/icons.py "$@"
$V/Tools/heavy.sh blender -b -P $H/bake.py -- loot "$@" 2>&1 | grep -E $w
$V/Tools/heavy.sh blender -b -P $H/bake.py -- examine "$@" 2>&1 | grep -E $w
$V/Tools/heavy.sh blender -b -P $H/pack_loot.py -- 3 2>&1 | grep -E $w
