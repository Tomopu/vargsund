# bakego.sh 名前... : 1 丁ずつ、順番待ちを通して焼く。並べて動かさない
D=/tmp/vargsund/world_guns; cd ${0:A:h}
for n in $@; do rm -f $D/bake_$n.log; ../heavy.sh blender -b --disable-autoexec --python-exit-code 1 -P bake.py -- $D/out/$n $n > $D/bake_$n.log 2>&1; touch $D/done_$n; done
