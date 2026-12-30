#!/bin/zsh
# 遊びの釣り合いを、Unity を開かずに計算する（数秒）。使い方: Tools/play/run.sh [記録を出す人の番号] [分]
# SCRIPTS で別の場所の Core を使える（変える前と後を比べる時）。ONLY=Trial で試し運転だけ。
D=${0:A:h}; P=$D/../..; C=${SCRIPTS:-$P/Assets/_Project/Scripts}/Core; O=$(mktemp -d); trap 'rm -rf $O' EXIT
R=/Applications/Unity/Hub/Editor/6000.3.25f1/Unity.app/Contents/Resources/Scripting; M=$R/MonoBleedingEdge; A=$M/lib/mono/4.7.1-api
python3 $D/markers.py $O/m.tsv > /dev/null
for n in ${=ONLY:-Baseline Climate Trial}; do
  $R/NetCoreRuntime/dotnet $R/DotNetSdkRoslyn/csc.dll -nologo -langversion:9 -nostdlib -noconfig -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -out:$O/$n.exe $D/$n.cs $C/*.cs | grep error
  if [[ $n == Trial ]]; then $M/bin/mono $O/$n.exe $O/m.tsv OLD - ${2:-30}; $M/bin/mono $O/$n.exe $O/m.tsv NEW ${1:-3} ${2:-30}; else $M/bin/mono $O/$n.exe $O/m.tsv; fi
done
