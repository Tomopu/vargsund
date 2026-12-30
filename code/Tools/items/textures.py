"""札以外の下絵：麻の格子布、袋の熱で閉じた筋。 /usr/bin/python3 textures.py"""
import numpy as np,os
from PIL import Image
O=os.path.dirname(os.path.abspath(__file__))+'/../design/textures/'; r=np.random.default_rng(8); n=1024; y,x=np.mgrid[0:n,0:n]
sq=lambda v,p,w:((v%p)<w).astype(float); th=lambda v:.5+.5*np.sin(v*2*np.pi/8)
bx=np.maximum(sq(x,256,92),sq(x+40,256,10)); by=np.maximum(sq(y,256,92),sq(y+40,256,10)); over=((x//4+y//4)%2).astype(float); c=np.where(over>0,bx,by)[...,None]; base=np.array([.80,.76,.67]); blue=np.array([.145,.235,.36]); a=base*(1-c)+blue*c
sh=(.80+.20*np.where(over>0,th(y),th(x)))*(1+.10*(r.random((n,1))-.5))*(1+.10*(r.random((1,n))-.5)); a=a*sh[...,None]*(1+.05*(r.random((n,n,1))-.5)); Image.fromarray((np.clip(a,0,1)*255).astype('uint8')).save(O+'linen_check.png')
def seal(name,W,H,s,p,px):
    w,h=round(W*2*px),round(H*px); yy,xx=np.mgrid[0:h,0:w]/px; xx=xx%W; e=np.minimum(np.minimum(xx,W-xx),np.minimum(yy,H-yy)); side=np.minimum(xx,W-xx)<np.minimum(yy,H-yy); rid=.5+.5*np.sin(np.where(side,xx,yy)*2*np.pi/p); q=np.clip((s-e)/.0004,0,1); a=.5*(1-q)+q*(.35+.45*rid)*np.clip(e/.0008,0,1); Image.fromarray((np.clip(a,0,1)*255).astype('uint8')).save(O+name)
seal('ration_h.png',.150,.215,.010,.0020,7000); seal('salts_h.png',.078,.108,.0075,.0015,10000)
