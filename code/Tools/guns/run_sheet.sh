D=/tmp/vargsund/world_guns; cd ${0:A:h}; rm -f $D/sheet.log; nohup /path/to/Vargsund/Tools/heavy.sh blender -b --disable-autoexec --python-exit-code 1 -P sheet.py -- $D/sheet $@ > $D/sheet.log 2>&1 &
