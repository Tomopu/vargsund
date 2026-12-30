"""アイテムの質感の下絵。手持ち素材の複写から商標風の札と刻印を消し、自作の物の布目・札・縫い目を描く。 /usr/bin/python3 item_textures.py（numpy と PIL が要る）"""
import numpy as np, os
from PIL import Image, ImageDraw, ImageFilter
H=os.path.dirname(os.path.abspath(__file__)); M=H+'/../../SourceAssets/polyhaven/models/'; O=H+'/textures/'
rng=np.random.default_rng(4)
def patch(name,box,dx,dy):
    x0,y0,x1,y1=box; w,h=x1-x0,y1-y0
    m=Image.new('L',(w,h),0); ImageDraw.Draw(m).rounded_rectangle((7,7,w-7,h-7),12,fill=255); m=m.filter(ImageFilter.GaussianBlur(4))
    for k in('diff','arm','nor_gl'):
        i=Image.open(f'{M}{name}/textures/{name}_{k}_1k.jpg').convert('RGB'); i.paste(i.crop((x0+dx,y0+dy,x1+dx,y1+dy)),(x0,y0),m); i.save(f'{O}{name}_{k}.png')
patch('modified_thermos',(272,768,360,908),-120,-10); patch('hatchet',(480,958,542,1022),-110,-40)
def noise(n,s,octs=5):
    a=np.zeros((n,n))
    for o in range(octs):
        k=max(2,int(s*2**o)); g=rng.random((k,k)); a+=np.asarray(Image.fromarray((g*255).astype('uint8')).resize((n,n),3))/255*.5**o
    a-=a.min(); return a/a.max()
def save(a,n): Image.fromarray(np.clip(a*255,0,255).astype('uint8')).save(O+n)
N=2048
# 魚の缶の札：文字は入れず、魚と帯だけ
S=2; im=Image.new('RGB',(4096,820),(58,92,108)); d=ImageDraw.Draw(im)
d.rectangle((0,0,4096,70),fill=(206,196,168)); d.rectangle((0,750,4096,820),fill=(206,196,168)); d.rectangle((0,88,4096,98),fill=(206,196,168)); d.rectangle((0,722,4096,732),fill=(206,196,168))
for cx in(700,2060,3420):
    d.ellipse((cx-430,160,cx+430,660),fill=(206,196,168))
    b=[(cx-330,410),(cx-230,330),(cx-60,285),(cx+90,310),(cx+210,385),(cx+330,300),(cx+300,410),(cx+330,520),(cx+210,435),(cx+90,510),(cx-60,535),(cx-230,490)]
    t=Image.new('L',im.size,0); ImageDraw.Draw(t).polygon(b,fill=255); t=t.filter(ImageFilter.GaussianBlur(9)).point(lambda v:255 if v>127 else 0); im.paste((52,70,80),(0,0),t); d=ImageDraw.Draw(im)
    d.ellipse((cx-262,380,cx-236,406),fill=(206,196,168)); d.arc((cx-250,320,cx-150,500),-70,70,fill=(206,196,168),width=10)
    for i in range(5): d.arc((cx-150+i*62,340,cx-90+i*62,480),-80,80,fill=(122,136,138),width=6)
im=im.filter(ImageFilter.GaussianBlur(1.2)); a=np.asarray(im)/255.
n1=np.asarray(Image.fromarray((noise(N,6)*255).astype('uint8')).resize((4096,820)))/255.; n2=np.asarray(Image.fromarray((noise(N,60)*255).astype('uint8')).resize((4096,820)))/255.
a=a*(.72+.4*n1[...,None]); w=np.clip((n2*n1-.40)*14,0,1)*.75; a=a*(1-w[...,None])+np.array([.62,.58,.48])*w[...,None]
st=np.clip((n1-.68)*5,0,1)[...,None]; a=a*(1-st*.6)+np.array([.25,.13,.06])*st*.6; save(a,'can_label.png')
# 薬びんの札：しずくの印と罫線だけ
im=Image.new('RGB',(2048,900),(214,208,190)); d=ImageDraw.Draw(im); d.rectangle((0,40,2048,64),fill=(120,38,40)); d.rectangle((0,836,2048,860),fill=(120,38,40))
for cx in(512,1536):
    d.polygon([(cx,190),(cx-112,430),(cx+112,430)],fill=(120,38,40)); d.ellipse((cx-128,360,cx+128,616),fill=(120,38,40)); d.arc((cx-80,420,cx+70,570),100,180,fill=(214,208,190),width=16)
    for y,l in((680,300),(726,300),(772,190)): d.rectangle((cx-150,y,cx-150+l,y+10),fill=(120,114,102))
a=np.asarray(im.filter(ImageFilter.GaussianBlur(1.5)))/255.; n1=np.asarray(Image.fromarray((noise(N,4)*255).astype('uint8')).resize((2048,900)))/255.
st=np.clip((n1-.55)*3.2,0,1)[...,None]; save(a*(.86+.18*n1[...,None])*(1-st*.35*np.array([.3,.7,1.])),'bottle_label.png')
# マッチ箱の上面：灯台
im=Image.new('RGB',(1500,1000),(150,48,34)); d=ImageDraw.Draw(im); c=(216,200,160); d.rectangle((60,60,1440,940),outline=c,width=14); d.ellipse((430,180,1070,820),fill=c)
d.polygon([(690,720),(810,720),(786,390),(714,390)],fill=(40,52,58)); d.rectangle((704,336,796,384),fill=(40,52,58)); d.polygon([(694,336),(806,336),(750,280)],fill=(40,52,58)); d.polygon([(712,560),(788,560),(792,620),(708,620)],fill=c)
for s in(-1,1): d.polygon([(750+s*50,350),(750+s*270,290),(750+s*270,420)],fill=(150,48,34))
for y in(730,760,790): d.arc((470,y-40,1030,y+60),20,160,fill=(40,52,58),width=9)
a=np.asarray(im.filter(ImageFilter.GaussianBlur(1.5)))/255.; q=np.asarray(Image.fromarray((noise(N,5)*255).astype('uint8')).resize((1500,1000)))/255.; q2=np.asarray(Image.fromarray((noise(N,90)*255).astype('uint8')).resize((1500,1000)))/255.
e=np.minimum.reduce([*np.meshgrid(np.minimum(np.arange(1500),np.arange(1500)[::-1]),np.minimum(np.arange(1000),np.arange(1000)[::-1]))]); w=np.clip((q2+np.exp(-e/14.)*.55-.78)*7,0,1)[...,None]
save((a*(.75+.35*q[...,None]))*(1-w)+np.array([.62,.54,.42])*w,'matchbox.png')
# 雨着：平らに置いた形の上に、縫い目・前立て・ポケットを描く（x -0.75..0.75, y -0.55..0.55 m）
W,Hh=3072,2253; px=lambda x,y:((x+.75)/1.5*W,(.55-y)/1.1*Hh)
h=Image.new('L',(W,Hh),110); d=ImageDraw.Draw(h); c=Image.new('L',(W,Hh),0); dc=ImageDraw.Draw(c)
def poly(p,v): d.polygon([px(*q) for q in p],fill=v)
def seam(p,off=True):
    q=[px(*z) for z in p]; d.line(q,fill=60,width=9,joint='curve')
    for s in(-1,1):
        if not off and s<0: continue
        for a,b in zip(p,p[1:]):
            L=np.hypot(b[0]-a[0],b[1]-a[1]); nx,ny=-(b[1]-a[1])/L*.007*s,(b[0]-a[0])/L*.007*s
            for k in range(int(L/.007)):
                t0,t1=k*.007/L,(k*.007+.0045)/L; A,B=[px(a[0]+(b[0]-a[0])*t+nx,a[1]+(b[1]-a[1])*t+ny) for t in(t0,t1)]; d.line([A,B],fill=170,width=5); dc.line([A,B],fill=255,width=4)
def rect(x0,y0,x1,y1): return [(x0,y0),(x1,y0),(x1,y1),(x0,y1),(x0,y0)]
poly(rect(-.03,-.42,.035,.27),170); seam([(.035,-.42),(.035,.27)],0); seam([(-.03,.27),(-.03,-.42)],0)
for s in(-1,1):
    poly(rect(s*.08,-.30,s*.235,-.12),150); seam(rect(s*.08,-.30,s*.235,-.12)); poly(rect(s*.072,-.15,s*.243,-.085),210); seam(rect(s*.072,-.15,s*.243,-.085))
    seam([(s*.285,.05),(s*.262,.13),(s*.262,.2),(s*.225,.30)]); seam([(s*.30,.16),(s*.04,.155)])
seam([(-.32,-.385),(.32,-.385)],0)
for s in(-1,1): seam([(s*.585,-.235),(s*.685,-.19)],0)
save(np.asarray(h.filter(ImageFilter.GaussianBlur(2.2)))/255.,'oilskin_height.png')
n1=np.asarray(Image.fromarray((noise(N,5)*255).astype('uint8')).resize((W,Hh)))/255.; n2=np.asarray(Image.fromarray((noise(N,70)*255).astype('uint8')).resize((W,Hh)))/255.; hh=np.asarray(h.filter(ImageFilter.GaussianBlur(7)))/255.
col=np.array([.60,.40,.12])*(.72+.5*n1[...,None]); ed=np.abs(np.asarray(h.filter(ImageFilter.GaussianBlur(3)))/255.-hh); w=np.clip(ed*9*(.4+n2),0,1)[...,None]
col=col*(1-w*.5)+np.array([.70,.56,.32])*w*.5; Y=np.linspace(0,1,Hh)[:,None]; g=np.clip((n1*.7+n2*.35+Y*.35-.86)*1.5,0,.5)[...,None]; col=col*(1-g)+np.array([.10,.075,.045])*g
t=(np.asarray(c)/255.)[...,None]; save(col*(1-t*.7)+np.array([.16,.13,.09])*t*.7,'oilskin_color.png')
