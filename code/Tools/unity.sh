#!/bin/zsh
# Unity は1つのプロジェクトを同時に1つしか開けないので、順番待ちをしてから無人実行する。
# 使い方: Tools/unity.sh <ログ名> <Unity の引数...>   （-quit は必要な時だけ自分で付ける）
P=${0:A:h:h}; L=$P/Logs/unity.lock; mkdir -p $P/Logs
until mkdir $L 2>/dev/null; do
  o=$(cat $L/pid 2>/dev/null); [[ -n $o ]] && ! kill -0 $o 2>/dev/null && rm -rf $L
  sleep 3
done
echo $$ > $L/pid; trap 'rm -rf $L' EXIT INT TERM
while pgrep -f "Unity.*-projectPath $P( |$)" >/dev/null; do sleep 3; done
name=$1; shift
/Applications/Unity/Hub/Editor/6000.3.25f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath $P -buildTarget iOS -logFile $P/Logs/$name.log "$@"
r=$?; grep -E 'error CS|Exception' $P/Logs/$name.log | sort -u | head -20; echo "exit $r"; exit $r
