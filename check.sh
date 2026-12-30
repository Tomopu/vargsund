#!/bin/zsh
# 公開する前の検査：配布できない種類のファイル、個人のパス、鍵らしい文字列が無いかを見る
cd ${0:A:h}; r=0
b=$(find . -path ./.git -prune -o -type f -print | grep -iE '\.(wav|mp3|ogg|m4a|flac|fbx|blend|glb|gltf|unity|prefab|asset|ttf|otf|p12|mobileprovision|env)$'); [[ -n $b ]] && { echo "入れてはいけないファイル:"; echo "$b"; r=1; }
p=$(grep -rnIE '/Users/|/private/tmp/|@gmail\.com|sk-[A-Za-z0-9]{16}|xi-api-key: *[A-Za-z0-9]{8}' --exclude-dir=.git --exclude=check.sh .); [[ -n $p ]] && { echo "個人の情報や鍵:"; echo "$p" | cut -c1-200; r=1; }
f=$(find . -path ./.git -prune -o -type f -size +95M -print); [[ -n $f ]] && { echo "GitHub に置けない大きさ:"; echo "$f"; r=1; }
[[ $r == 0 ]] && echo "問題は見つからなかった"; exit $r
