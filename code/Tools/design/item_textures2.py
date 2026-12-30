"""厚手の雨着の下絵：太い縫い目、前立て、大きなふた付きポケット。 /usr/bin/python3 item_textures2.py"""
import numpy as np, os, math
from PIL import Image, ImageDraw, ImageFilter
O=os.path.dirname(os.path.abspath(__file__))+'/textures/'; rng=np.random.default_rng(11); W,H=3072,2253
def noise(s,o=5):
    a=np.zeros((H,W))
    for i in range(o): k=max(2,int(s*2**i)); a+=np.asarray(Image.fromarray((rng.random((k,k))*255).astype('uint8')).resize((W,H),3))/255*.5**i
    a-=a.min(); return a/a.max()
px=lambda x,y:((x+.75)/1.5*W,(.55-y)/1.1*H); h=Image.new('L',(W,H),100); d=ImageDraw.Draw(h)
def flap(p,v):
    q=[px(*z) for z in p]; d.polygon(q,fill=v); d.line(q+[q[0]],fill=40,width=10); seam([(x*.985+sum(a for a,_ in p)/len(p)*.015,y*.985+sum(b for _,b in p)/len(p)*.015) for x,y in p]+[(p[0][0]*.985+sum(a for a,_ in p)/len(p)*.015,p[0][1]*.985+sum(b for _,b in p)/len(p)*.015)],0)
def seam(p,ditch=1):
    if ditch: d.line([px(*z) for z in p],fill=45,width=11,joint='curve')
    for a,b in zip(p,p[1:]):
        L=math.hypot(b[0]-a[0],b[1]-a[1]) or 1; nx,ny=-(b[1]-a[1])/L*.009*ditch,(b[0]-a[0])/L*.009*ditch
        for k in range(int(L/.010)): A,B=[px(a[0]+(b[0]-a[0])*t+nx,a[1]+(b[1]-a[1])*t+ny) for t in(k*.010/L,(k*.010+.006)/L)]; d.line([A,B],fill=175,width=6)
flap([(-.038,-.425),(.048,-.425),(.048,.29),(-.038,.29)],165)
for s in(-1,1):
    m=lambda p:[(s*x,y) for x,y in p]
    flap(m([(.085,-.33),(.255,-.33),(.255,-.13),(.085,-.13)]),145); flap(m([(.075,-.19),(.265,-.19),(.265,-.10),(.075,-.10)]),205)
    seam(m([(.285,.05),(.262,.15),(.225,.30)])); seam(m([(.30,.14),(.05,.135)])); seam(m([(.32,-.385),(.05,-.385)])); flap(m([(.565,-.245),(.60,-.29),(.705,-.22),(.68,-.175)]),150)
b=np.asarray(h.filter(ImageFilter.GaussianBlur(2.8)))/255.; Image.fromarray((b*255).astype('uint8')).save(O+'oilskin_height.png')
n1,n2=noise(3),noise(60); a=np.array([.64,.44,.145])*(.84+.26*n1[...,None]); e=np.clip((np.asarray(h.filter(ImageFilter.GaussianBlur(10)))/255.-b)*3,0,1)[...,None]; a=a*(1-e*.55); r=np.clip((b-np.asarray(h.filter(ImageFilter.GaussianBlur(10)))/255.)*2.4*(.3+n2),0,.5)[...,None]; a=a*(1-r)+np.array([.66,.53,.31])*r
g=(np.clip(n1*.8+np.linspace(0,1,H)[:,None]*.5-.86,0,1)*1.7)[...,None]; a=a*(1-g)+np.array([.10,.08,.055])*g; Image.fromarray(np.clip(a*255,0,255).astype('uint8')).save(O+'oilskin_color.png')
