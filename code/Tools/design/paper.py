"""手紙の画面に敷く1枚の紙。四つ折りの跡と薄い染みだけを持つ。文字は画面側が書く。 /usr/bin/python3 paper.py"""
import numpy as np, os
from PIL import Image, ImageFilter
W,H=1024,1024; rng=np.random.default_rng(41)
def noise(s,o=5):
    a=np.zeros((H,W))
    for i in range(o): k=max(2,int(s*2**i)); a+=np.asarray(Image.fromarray((rng.random((k,k))*255).astype('uint8')).resize((W,H),3))/255*.5**i
    a-=a.min(); return a/a.max()
x,y=np.meshgrid(np.linspace(0,1,W),np.linspace(0,1,H)); n,f=noise(3),noise(110,3)
# 折り目：山の側が明るく、谷の側が暗い。面ごとにわずかに明るさが違う
wx=.5+.0035*(noise(5)[:,:1].T.repeat(H,0)-.5); wy=.5+.0030*(noise(5)-.5); v=np.ones((H,W))*.93
v*=1+.030*np.where(x<wx,1,-1)*np.where(y<wy,.4,1)+.018*np.where(y<wy,1,-1)
for d in(x-wx,y-wy): v+=.040*np.exp(-((d+.0040)/.0034)**2)-.050*np.exp(-((d-.0030)/.0046)**2)-.040*np.exp(-(d/.026)**2)
v*=.955+.05*n+.035*(f-.5); edge=np.minimum(np.minimum(x,1-x),np.minimum(y,1-y)); v*=1-.10*np.exp(-edge/.012)*(.5+n)
r=np.hypot((x-.80)*1.05,(y-.83)); s=noise(6); ring=np.exp(-((r-.080-.022*s)/.0060)**2)*.055*np.clip(noise(4)*2.2-.6,0,1)      # 濡れた器の跡
c=np.array([.80,.765,.685])[None,None]*v[...,None]; c=c*(1-(np.clip(n*1.2-.55,0,1)*.22)[...,None]*np.array([.4,.7,1.3])); c=c*(1-ring[...,None]*np.array([.6,1,1.5]))
# 縁はわずかに不ぞろい
e=edge+(noise(70,4)-.5)*.0045; a=np.clip((e-.0035)/.0016,0,1); im=np.dstack([np.clip(c,0,1),a]); O=os.path.dirname(os.path.abspath(__file__))+'/../../Assets/_Project/Art/UI/Resources/letter_paper.png'; Image.fromarray((im*255).astype('uint8')).save(O); print(im.shape)
