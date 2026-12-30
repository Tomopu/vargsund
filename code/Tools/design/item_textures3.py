"""薪と魚の下絵。すべて計算で描く。 /usr/bin/python3 item_textures3.py"""
import numpy as np, os
from PIL import Image, ImageFilter
O=os.path.dirname(os.path.abspath(__file__))+'/textures/'; rng=np.random.default_rng(23)
def noise(W,H,sx,sy,o=5):
    """横 sx・縦 sy の細かさのむら。左右はつながる"""
    a=np.zeros((H,W))
    for i in range(o):
        kx,ky=max(2,int(sx*2**i)),max(2,int(sy*2**i)); g=rng.random((ky,kx)); g=np.concatenate([g,g[:,:2]],1)
        a+=np.asarray(Image.fromarray((g*255).astype('uint8')).resize((int(W*(kx+2)/kx),H),3))[:,:W]/255*.5**i
    a-=a.min(); return a/a.max()
def save(n,a): Image.fromarray((np.clip(a,0,1)*255).astype('uint8')).save(O+n+'.png')
S=lambda a,b,x:np.clip((x-a)/(b-a),0,1)**2*(3-2*np.clip((x-a)/(b-a),0,1))
C=lambda *c:np.array(c)[None,None]
def mix(a,b,t): return a*(1-t[...,None])+b*t[...,None]
# 魚：横が頭から尾、縦は 0 が背、1 が腹
W,H=1536,512; x,y=np.meshgrid(np.linspace(0,1,W),np.linspace(0,1,H)); n1,n2,n3=noise(W,H,9,5),noise(W,H,40,16),noise(W,H,150,60,3)
back=mix(C(.17,.185,.12),C(.36,.33,.19),S(.3,.7,n1)); belly=mix(C(.74,.73,.68),C(.86,.85,.80),n2); t=S(.34,.66,y+(n1-.5)*.18); c=mix(back,belly,t)
spot=S(.56,.66,n2*.55+n3*.45)*(1-S(.42,.62,y)); c=mix(c,C(.10,.095,.055)*np.ones_like(c),spot*.75)
lat=.40-.13*np.exp(-((x-.30)/.12)**2); c=mix(c,C(.80,.79,.70)*np.ones_like(c),np.exp(-((y-lat)/.011)**2)*S(.16,.22,x)*.75)      # 体の横を走る白い線
sc=(np.sin(x*W/3.1+np.floor(y*H/7)%2*np.pi)*.5+.5)*(np.sin(y*H/7*2*np.pi)*.5+.5); c*=(1-.10*sc*S(.2,.3,x))[...,None]; c=mix(c,C(.50,.27,.22)*np.ones_like(c),np.exp(-((x-.205)/.012)**2)*S(.25,.4,y)*(1-S(.8,.95,y))*.5); save('fish_raw',c)
# 焼いた魚：黄金色から焦げ茶。斜めの網の焼き目と、皮のはぜ
g=mix(mix(C(.40,.21,.075),C(.24,.115,.045),S(.3,.75,n1)),C(.64,.42,.18)*np.ones((H,W,3)),t*.75); bars=np.cos((x*5.6+y*1.0+.10*np.sin(x*23)+.12*(n1-.5))*2*np.pi); char=S(.74,1.02,bars+(n2-.5)*.7+(n1-.5)*.5)*(1-.4*S(.8,1,y))*S(.16,.26,x); g=mix(g,C(.045,.030,.022)*np.ones_like(g),char*.88)
edge=S(.62,.80,n1*.5+n3*.3+.25*(np.abs(x-.5)*2)**3); g=mix(g,C(.06,.040,.028)*np.ones_like(g),edge*.7); burst=S(.70,.76,noise(W,H,26,7))*S(.3,.4,x)*(1-S(.75,.85,x)); g=mix(g,C(.80,.68,.46)*np.ones_like(g),burst*.85*(1-char)); g*=(1-.12*sc)[...,None]; save('fish_grilled',g); save('fish_grilled_h',.5+.25*(n3-.5)-.25*burst+.10*n2)
# 薪：割れ目の面（木目は横に走る）、樹皮、小口
W,H=1024,512; x,y=np.meshgrid(np.linspace(0,1,W),np.linspace(0,1,H)); f=noise(W,H,3,60,4); f2=noise(W,H,6,150,3); w=noise(W,H,3,3,3); c=mix(C(.56,.43,.285),C(.76,.63,.455),S(.25,.75,f)); c=mix(c,C(.40,.275,.165)*np.ones_like(c),S(.62,.80,f2)*.6); c=mix(c,C(.46,.30,.17)*np.ones_like(c),S(.55,.8,w)*.45)
k=np.exp(-(((x-.63)/.035)**2+((y-.42)/.06)**2)); c=mix(c,C(.20,.105,.05)*np.ones_like(c),k*.9); save('wood_split',c); save('wood_split_h',.5+.5*(f-.5)+.4*(f2-.5)-.2*k)
r=noise(W,H,5,26,4); q=noise(W,H,14,40,4); cr=S(.42,.60,r*.6+q*.4); c=mix(C(.17,.135,.105),C(.46,.40,.325),cr); c=mix(c,C(.58,.55,.48)*np.ones_like(c),S(.66,.85,q)*.6); c=mix(c,C(.26,.30,.17)*np.ones_like(c),S(.62,.78,noise(W,H,5,4,5))*.4); save('wood_bark',c); save('wood_bark_h',cr*.8+q*.2)
W=H=512; x,y=np.meshgrid(np.linspace(-1,1,W),np.linspace(-1,1,H)); n=noise(W,H,4,4,4); R=np.hypot(x,y)*(1+.10*(n-.5)); A=np.arctan2(y,x); ring=np.sin(R*62+3*n)*.5+.5; c=mix(C(.71,.53,.32),C(.49,.31,.155),ring**2*.65); c=mix(c,C(.55,.35,.18)*np.ones_like(c),(1-S(.15,.5,R))*.5)
ck=np.zeros_like(R)
for a in(.5,2.2,3.9,5.3): ck=np.maximum(ck,np.exp(-((np.angle(np.exp(1j*(A-a-.10*np.sin(R*9))))*R)/.012)**2)*S(.1,.3,R)*(1-S(.75,.95,R)))
c=mix(c,C(.09,.05,.028)*np.ones_like(c),ck*.9); c*=(.86+.28*noise(W,H,70,70,2))[...,None]; save('wood_end',c)
# 畳んだ地図の面：等高線・海・川・道を持つ古い紙。横に4つ折りぶん並ぶ
W,H=2048,1024; x,y=np.meshgrid(np.linspace(0,1,W),np.linspace(0,1,H)); h=noise(W,H,4,3,5)*1.25-.18-.45*np.clip(.42-y,0,1); p1,p2=noise(W,H,5,3,5),noise(W,H,120,70,3)
c=mix(C(.70,.63,.47),C(.80,.74,.59),p1); sea=S(.012,-.012,h-.18) if False else np.clip((.20-h)/.012,0,1); c=mix(c,C(.50,.60,.60)*np.ones_like(c),sea*.75); wood=S(.50,.56,noise(W,H,7,4,4))*(1-sea); c=mix(c,C(.55,.60,.40)*np.ones_like(c),wood*.55)
gy,gx=np.gradient(h); gr=np.hypot(gx,gy)+1e-6
def iso(v,w): return np.clip(w-np.abs(h-v)/gr,0,1)
for k in range(1,18): c=mix(c,C(.46,.31,.18)*np.ones_like(c),iso(.20+k*.045,1.5 if k%4 else 2.4)*(.55 if k%4 else .8)*(1-sea))
c=mix(c,C(.16,.25,.28)*np.ones_like(c),iso(.20,2.6)*.9); rd=.5+.17*np.sin(x*9.5+.6)+.05*np.sin(x*27); c=mix(c,C(.62,.22,.13)*np.ones_like(c),np.clip(5-np.abs(y-rd)*H,0,1)*(1-sea)*.9)
f=np.zeros_like(h)
for k in(1,2,3): d=(x-k/4)*W; f+=.20*np.exp(-(d/3)**2)-.10*np.exp(-((d+5)/6)**2)
c=c*(1-f[...,None]*.9); c=mix(c,C(.42,.30,.17)*np.ones_like(c),np.clip(p1*1.4-.85,0,1)*.5); c*=(.93+.12*p2)[...,None]; e=np.minimum(np.minimum(x*2,(1-x)*2),np.minimum(y,1-y)); c*=(1-.30*np.exp(-e/.02))[...,None]; save('map_sheet',c)
