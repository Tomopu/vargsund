"""アプリのアイコン3案。ゲームの中で撮った正方形の絵から切り出し、背景を沈めて形を立てる。 /usr/bin/python3 icon.py
出力: docs/design/icon/案N/{標準,暗い,色づけ}.png（1024）と、並べた1枚 docs/design/icon/3案.png"""
import numpy as np, os
from PIL import Image, ImageFilter, ImageDraw, ImageFont
H=os.path.dirname(os.path.abspath(__file__)); R=H+'/../../..'; S=R+'/SourceAssets/icon/'; O=R+'/docs/design/icon/'; N=1024
load=lambda n,box:np.asarray(Image.open(S+n+'.png').convert('RGB').crop(box).resize((N,N),Image.LANCZOS)).astype(float)/255
y,x=np.mgrid[0:N,0:N]/N; L=lambda c:(c@[.2126,.7152,.0722]); st=lambda a,b,v:np.clip((v-a)/(b-a),0,1)**2*(3-2*np.clip((v-a)/(b-a),0,1))
blur=lambda a,r:np.asarray(Image.fromarray((np.clip(a,0,1)*255).astype('uint8')).filter(ImageFilter.GaussianBlur(r))).astype(float)/255
glow=lambda cx,cy,r,p=2:np.exp(-(np.hypot(x-cx,y-cy)/r)**p)[...,None]
def poly(pts,r=0):
    m=Image.new('L',(N*2,N*2),0); ImageDraw.Draw(m).polygon([(a*N*2,b*N*2) for a,b in pts],fill=255); m=m.resize((N,N),Image.LANCZOS); return np.asarray(m.filter(ImageFilter.GaussianBlur(r)) if r else m).astype(float)[...,None]/255
def grade(c,gain,gamma,tint,sat):
    l=L(c)[...,None]; c=l+(c-l)*sat; return np.clip(c*gain,0,1)**gamma*np.array(tint)
def sharp(c,k): return np.clip(c+(c-blur(c,3))*k,0,1)
AMBER=np.array([1.,.66,.28])
def ship():
    c=load('ship',(225,270,1375,1420)); c=sharp(c,.7); g=glow(.56,.40,.40); a=grade(c,1.45,1.95,(.90,1.,1.04),.62)*(.20+.88*g)
    for w,p in WIN: m=poly(w); a=a*(1-m)+m*(AMBER*1.05+.12)*p; a+=poly(w,26)*AMBER*.62*p+poly(w,90)*AMBER*.34*p
    return np.clip(a,0,1)
def man():
    c=load('man',(300,170,1190,1060)); c=sharp(c,.6); g=glow(.52,.30,.40); a=grade(c,1.85,1.55,(.95,1.,1.02),.55); return np.clip(a*(.20+.78*g),0,1)
def fire():
    c=load('fire',(300,330,1300,1330)); a=grade(c,1.02,1.22,(1.05,.98,.92),1.1); warm=np.maximum(st(.02,.22,c[...,0]-c[...,2]),st(.62,.86,L(c)))[...,None]; g=glow(.46,.55,.44); a=a*(.10+.90*np.maximum(warm*(.25+.75*g),.32*g)); return np.clip(a,0,1)
def dark(a,cx,cy,r): return np.clip(a*.92*(.02+.98*glow(cx,cy,r*.84,3))*np.array([1,1,1]),0,1)
def tint(a,cx,cy,r,hi): l=np.clip(L(dark(a,cx,cy,r))/hi,0,1)**.85; return np.repeat(l[...,None],3,2)
WIN=[([(.5704,.4409),(.6030,.4396),(.6052,.4861),(.5743,.4883)],1.)]
SET=[('1','霧の座礁船',ship,(.56,.50,.56),.46),('2','生き延びた一人',man,(.50,.50,.60),.42),('3','夜の焚き火',fire,(.47,.55,.52),.95)]
im=lambda a:Image.fromarray((np.clip(a,0,1)*255).astype('uint8'))
def rounded(i,px,s=1):
    q=px*4; m=Image.new('L',(q,q),0); d=ImageDraw.Draw(m); n=5.0; k=np.linspace(0,2*np.pi,720); r=q/2      # iOS に近い、連続した丸み
    d.polygon([(r+r*np.sign(np.cos(t))*abs(np.cos(t))**(2/n),r+r*np.sign(np.sin(t))*abs(np.sin(t))**(2/n)) for t in k],fill=255); o=i.resize((px,px),Image.LANCZOS).convert('RGBA'); o.putalpha(m.resize((px,px),Image.LANCZOS)); return o
if __name__=='__main__':
    V={}
    for k,name,fn,g,hi in SET:
        a=fn(); v=dict(標準=im(a),暗い=im(dark(a,*g)),色づけ=im(tint(a,*g,hi))); V[k]=v; os.makedirs(O+'案'+k,exist_ok=True)
        for t,i in v.items(): i.save(O+f'案{k}/{t}.png')
    F=lambda s,b=0:ImageFont.truetype('/System/Library/Fonts/ヒラギノ角ゴシック W%d.ttc'%(6 if b else 3),s); P=3; W,HH=1800,2010; o=Image.new('RGB',(W,HH),(236,237,239)); d=ImageDraw.Draw(o); wall=im(blur(load('ship',(0,0,1536,1536)),60))
    for c,(k,name,*_) in enumerate(SET):
        x0=60+c*580; d.text((x0,44),f'案{k}　{name}',font=F(34,1),fill=(24,27,30)); o.paste(rounded(V[k]['標準'],520),(x0,110),rounded(V[k]['標準'],520))
        yy=690
        for t,bg,fg in(('標準',(203,209,216),(30,34,38)),('暗い',(16,18,20),(235,236,238)),('色づけ',(16,18,20),(235,236,238))):
            d.rounded_rectangle((x0,yy,x0+520,yy+380),28,fill=bg); d.text((x0+24,yy+18),{'標準':'標準の表示','暗い':'暗い表示','色づけ':'色づけ表示'}[t],font=F(24,1),fill=fg); i=V[k][t]
            if t=='色づけ': i=im(np.asarray(i).astype(float)/255*np.array([.55,.80,1.0]))
            for j,(pt,lab) in enumerate(((60,'60pt'),(29,'29pt'))): px=pt*P; q=rounded(i,px); X=x0+50+j*270; Y=yy+80+(180-px)//2; o.paste(q,(X,Y),q); d.text((X,yy+80+196),lab,font=F(22),fill=fg)
            yy+=410
    d.text((60,HH-60),'小さい方は iPhone の画素数（3倍）で並べています。色づけの色は例です。',font=F(24),fill=(80,84,88)); o.save(O+'3案.png'); print('ok')
