#!/bin/zsh
# 本体の最新を自分の複製へ写し、自分の持ち場の変更だけを残す。本体は読むだけ
V=${0:A:h:h:h}; ST=~/Library/Caches/VargsundItemStage; M=$ST/_mine
rsync -a $V/Assets $V/Packages $V/ProjectSettings $ST/ --exclude-from=$M/keep.txt
