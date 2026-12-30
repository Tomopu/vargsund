# go.sh 出力名 引数... : 裏で描き、終わるまで（最大170秒）待つ
D=/tmp/vargsund/world_guns; cd ${0:A:h}; rm -f $D/$1.png $D/$1.log
nohup /path/to/Vargsund/Tools/heavy.sh blender -b --disable-autoexec --python-exit-code 1 -P shot.py -- $D/$1.png ${@:2} > $D/$1.log 2>&1 &
p=$!; for i in {1..85}; do kill -0 $p 2>/dev/null || break; sleep 2; done; grep -aE "^形|秒|!!|Error|line [0-9]+|使" $D/$1.log | cut -c1-200 | tail -30; ls -la $D/$1.png 2>/dev/null
