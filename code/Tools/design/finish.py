"""描画した絵の余白と見た目の重さをそろえ、暗い画面で沈まない明るさに整える。 /usr/bin/python3 finish.py"""
import os,glob,sys
import numpy as np
from PIL import Image, ImageFilter
H=os.path.dirname(os.path.abspath(__file__)); O=os.environ.get('OUT',H+'/../../Assets/_Project')+'/Art/Items/'
AREA,MAX=.34,.90          # 面積は枠の34%、長い辺は枠の90%まで
WIDE=dict(pistol=360,pistol_45=360,revolver=360,rifle=640,assault_ak=640,scope_4x=360,scope_8x=360)      # 何マスも使う長い物は、余白の無い横長の絵にする（幅の画素）
os.makedirs(O+'Small',exist_ok=True); os.makedirs(O+'Wide',exist_ok=True)
ONLY=set(sys.argv[1:])      # 名前を渡すと、その品物だけ整える
for f,N,D in [(f,512,O) for f in sorted(glob.glob(H+'/render/*.png'))]+[(f,192,O+'Small/') for f in sorted(glob.glob(H+'/render_small/*.png'))]+[(H+f'/render/{n}.png',w,O+'Wide/') for n,w in WIDE.items() if os.path.exists(H+f'/render/{n}.png')]:
    if ONLY and os.path.basename(f)[:-4] not in ONLY: continue
    i=Image.open(f).convert('RGBA'); a=np.asarray(i)[...,3]/255.; ys,xs=np.where(a>.03); i=i.crop((xs.min(),ys.min(),xs.max()+1,ys.max()+1))
    wide=D.endswith('Wide/'); k=(N-8)/i.size[0] if wide else min(MAX*N/max(i.size),(AREA*N*N/a.sum())**.5); i=i.resize([max(1,round(v*k)) for v in i.size],Image.LANCZOS)
    c=np.asarray(i).astype(float)/255; m=c[...,3]>.5; y=(c[...,:3]@[.2126,.7152,.0722])[m]; g=np.clip(np.log(.40)/np.log(max(.05,np.percentile(y,60))),.70,1.10); c[...,:3]**=g
    b=np.asarray(Image.fromarray((np.pad(c[...,3],8)*255).astype('uint8')).filter(ImageFilter.GaussianBlur((192 if wide else N)/130)))[8:-8,8:-8]/255.; e=np.clip((1-b)*2.2,0,1)*np.clip(1.15-c[...,:3].mean(-1)*1.7,0,1)*.62; c[...,:3]+=(np.array([.86,.92,.96])-c[...,:3])*e[...,None]      # 縁の光
    M=i.size[1]+8 if wide else N; q=Image.new('RGBA',(N,M),(0,0,0,0)); q.paste(Image.fromarray((np.clip(c,0,1)*255).astype('uint8')),((N-i.size[0])//2,(M-i.size[1])//2)); q.save(D+os.path.basename(f)); print(os.path.basename(f),i.size,round(float(g),2))
