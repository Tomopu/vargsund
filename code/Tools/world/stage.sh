#!/bin/zsh
# 世界の作り直しを写しのプロジェクトで行い、できあがった物だけを本体へまとめて差し替える。
#   stage.sh pull             本体の最新（世界以外）を写しへ取り込む。写しが無ければ作る
#   stage.sh unity <ログ名> …  写しの Unity を動かす（本体の順番待ちはしない）
#   stage.sh build            写しで組み立てと検査
#   stage.sh publish          検査に通った写しの世界を本体へ差し替える（順番待ちの中で、名前の付け替えだけ）
# 世界の担当が持つのは OWN の場所だけ。編集は写しの中で行う。
emulate -L zsh; setopt err_return pipe_fail
P=${0:A:h:h:h}; [[ -f $P/.stage ]] && P=$(<$P/.stage); S=${VS_STAGE:-$HOME/Library/Caches/VargsundWorldStage}; A=Assets/_Project
OWN=($A/Art/World $A/Shaders/World $A/Scripts/World $A/Editor/World $A/Scenes/World.unity $A/Scenes/World.unity.meta $A/Settings/Mobile_RP.asset $A/Resources/Campfire.prefab $A/Resources/Campfire.prefab.meta $A/Art/Guns $A/Art/Guns.meta $A/Resources/Guns $A/Resources/Guns.meta Tools/world docs/WORLD.md docs/credits-world.md)
W=Vargsund.World.EditorTools; U=/Applications/Unity/Hub/Editor/6000.3.25f1/Unity.app/Contents/MacOS/Unity
lock() { L=$P/Logs/unity.lock; mkdir -p $P/Logs; until mkdir $L 2>/dev/null; do o=$(cat $L/pid 2>/dev/null || true); [[ -n $o ]] && ! kill -0 $o 2>/dev/null && rm -rf $L; sleep 1; done; echo $$ > $L/pid; trap 'rm -rf $L' EXIT INT TERM; while pgrep -f "Unity.*-projectPath $P( |$)" >/dev/null; do sleep 1; done }
sums() { (cd $1 && for o in $OWN; do [[ -e $o ]] || continue; find $o -type f ! -name .DS_Store ! -path '*__pycache__*' 2>/dev/null; done | sort | tr '\n' '\0' | xargs -0 shasum) }
unity() { n=$1; shift; mkdir -p $S/Logs; while pgrep -f "^$U .*-projectPath $S( |$)" >/dev/null; do sleep 2; done; r=0; $P/Tools/heavy.sh $U -batchmode -projectPath $S -buildTarget iOS -logFile $S/Logs/$n.log "$@" || r=$?; grep -E 'error CS' $S/Logs/$n.log | sort -u | head -12 || true; echo "$n exit $r"; return $r }
case $1 in
pull)
  mkdir -p $S
  if [[ ! -d $S/Library ]]; then lock; rm -rf $S/Library.tmp; cp -cR $P/Library $S/Library.tmp; rm -rf $S/Library.tmp/ilpp* ; mv $S/Library.tmp $S/Library; for o in $OWN; do mkdir -p $S/${o:h}; [[ -e $P/$o ]] && cp -cpR $P/$o $S/${o:h}/; done; sums $P > $S/.base; fi
  for d in Assets Packages ProjectSettings Tools docs; do ex=(); for o in $OWN; do [[ $o == $d/* ]] && ex+=(--exclude=/${o#$d/}); done; mkdir -p $S/$d; rsync -a --delete $ex $P/$d/ $S/$d/; done
  [[ -e $S/SourceAssets ]] || ln -s $P/SourceAssets $S/SourceAssets; mkdir -p $S/Preview/game; echo $P > $S/.stage; echo "取り込み済み $S" ;;
unity) shift; unity "$@" ;;
build)
  unity build -executeMethod $W.WorldBuilder.Run -quit; unity check -executeMethod $W.WorldChecks.Run -quit; grep -E '^\[check\] (建物|木・岩|経路|岩|扉|最大)' $S/Logs/check.log ;;
publish)
  trap 'echo "差し替えに失敗: 途中で止まった（終了 $?）"' ZERR
  now=$(mktemp); lock; sums $P > $now
  if ! cmp -s $now $S/.base; then echo "本体の世界が、写しを作った後に変わっている。差し替えない:"; diff $S/.base $now | head; exit 5; fi
  t0=$(perl -MTime::HiRes=time -e 'print time'); N=$P/.world_new; O=$P/.world_old; rm -rf $N $O; mkdir -p $N $O; for o in $OWN; do mkdir -p $N/${o:h} $O/${o:h}; if [[ -e $S/$o ]]; then cp -cpR $S/$o $N/${o:h}/; fi; done
  t1=$(perl -MTime::HiRes=time -e 'print time'); for o in $OWN; do [[ -e $N/$o ]] || continue; if [[ -e $P/$o ]]; then mv $P/$o $O/$o; fi; mkdir -p $P/${o:h}; mv $N/$o $P/$o; done; t2=$(perl -MTime::HiRes=time -e 'print time')
  rm -rf $N; sums $P > $S/.base; mkdir -p $P/Preview/world; [[ -d $S/Preview/world ]] && rsync -a $S/Preview/world/ $P/Preview/world/
  rm -rf $S/.last; mv $O $S/.last; printf '差し替え済み: 準備 %.1f 秒、入れ替え %.3f 秒。戻す時の控えは %s\n' $((t1-t0)) $((t2-t1)) $S/.last ;;
gun)   # gun 名前... : 銃だけを本体へ入れる。写しにある途中の世界は入れない
  shift; now=$(mktemp); lock; F=($A/Editor/World/GunBuilder.cs $A/Editor/World/GunBuilder.cs.meta $A/Editor/World/GunShots.cs $A/Editor/World/GunShots.cs.meta Tools/world/stage.sh); for n in "$@"; do [[ -f $S/$A/Resources/Guns/$n.prefab ]] || { echo "無い $n"; exit 6; }; F+=($A/Resources/Guns/$n.prefab $A/Resources/Guns/$n.prefab.meta); for f in $S/$A/Art/Guns/$n/*(.); do F+=($A/Art/Guns/$n/${f:t}); done; [[ -f $S/$A/Art/Guns/$n.meta ]] && F+=($A/Art/Guns/$n.meta); done
  for f in $F; do mkdir -p $P/${f:h}; cp -cp $S/$f $P/$f.new; mv -f $P/$f.new $P/$f; done; for f in $F; do grep -vF "  $f" $S/.base > $now || true; cp $now $S/.base; (cd $P && shasum $f) >> $S/.base; done; sort -k2 $S/.base -o $S/.base; echo "銃を入れた: $* （$#F ファイル）" ;;
*) sed -n 2,8p $0 ;;
esac
