#!/bin/zsh
# ほかの担当が書きかけのファイルで変換に失敗した時だけ、少し待ってやり直す（最大8回）。
P=${0:A:h:h}; name=$1
for i in {1..8}; do
  out=$($P/Tools/unity.sh "$@" 2>&1); r=$?
  if ! grep -q 'error CS' <<< "$out"; then print -r -- "$out"; exit $r; fi
  print -r -- "変換できない（$i 回目）: $(grep -oE 'Assets/[^(]+\([0-9]+' <<< "$out" | sort -u | head -3 | tr '\n' ' ')"
  # 自分の受け持ちのファイルが原因なら、待っても直らない
  grep 'error CS' <<< "$out" | grep -qE 'Scripts/(App|Core|Game)/|Tests/|Editor/(SoundBank|AppBuild)' && { print -r -- "$out"; exit 3; }
  sleep 45
done
exit 4
