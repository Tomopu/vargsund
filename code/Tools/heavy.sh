#!/bin/zsh
# heavy.sh 命令... : 重い作業（Blender・Unity・組み立て）を、Mac 全体で同時に1つだけにする順番待ち。先に並んだ順。
# FIRST=1 を付けると、見せるための確認用として先に通す。持ち主が消えた札は自動で外れる。
[[ -n $VARGSUND_HEAVY ]] && { "$@"; exit $?; }     # 順番を取った中から呼ばれた時は、そのまま動かす
export VARGSUND_HEAVY=1
zmodload zsh/datetime; L=/tmp/vargsund/vargsund_heavy.lock; Q=/tmp/vargsund/vargsund_heavy.queue; mkdir -p $Q
me=$Q/$([[ -n $FIRST ]] && echo 1 || echo 5)_${EPOCHREALTIME/./}_$$; echo "$*" | cut -c1-160 > $me
trap 'rm -f $me; [[ $(cat $L/pid 2>/dev/null) == $$ ]] && { rm -f $L/pid $L/what; rmdir $L 2>/dev/null; }' EXIT; trap 'exit 130' INT TERM HUP
while true; do
  for q in $Q/*(N); do kill -0 ${q##*_} 2>/dev/null || rm -f $q; done
  first=($Q/*(N)); if [[ ${first[1]} == $me ]]; then
    mkdir $L 2>/dev/null && break
    o=$(cat $L/pid 2>/dev/null); if [[ -n $o ]] && ! kill -0 $o 2>/dev/null; then rm -f $L/pid $L/what; rmdir $L 2>/dev/null; continue; fi
  fi; sleep 1
done
echo $$ > $L/pid; echo "$*" | cut -c1-160 > $L/what; rm -f $me
"$@"
