"""地図の紙（折り目と染み）と、鉛筆で付ける印。地形は Unity の MapBaker が重ねる。 /usr/bin/python3 map_paper.py"""
import numpy as np, os, json, math
from PIL import Image, ImageFilter
H=os.path.dirname(os.path.abspath(__file__)); U=H+'/../../Assets/_Project/Art/UI/'; N=2048; rng=np.random.default_rng(77)
def noise(s,o=5,n=N):
    a=np.zeros((n,n))
    for i in range(o): k=max(2,int(s*2**i)); a+=np.asarray(Image.fromarray((rng.random((k,k))*255).astype('uint8')).resize((n,n),3))/255*.5**i
    a-=a.min(); return a/a.max()
y,x=np.mgrid[0:N,0:N]/N; n,f,w=noise(3),noise(200,3),noise(6); v=np.ones((N,N))*.95
for k in range(4): v*=1+(.022 if k%2 else -.014)*((x>=k/4)&(x<(k+1)/4))
v*=1+.020*np.where(y<.5,1,-1)
for d in[x-k/4+.0012*(w-.5) for k in(1,2,3)]+[y-.5+.0012*(n-.5)]: v+=.075*np.exp(-((d+.0016)/.0014)**2)-.095*np.exp(-((d-.0012)/.0019)**2)-.035*np.exp(-(d/.014)**2)
for i in(1,2,3): r=np.hypot(x-i/4,y-.5); v-=.16*np.exp(-(r/.010)**2)*(.4+w)      # 折り目の交わる所はすり切れる
v*=.95+.06*n+.03*(f-.5); e=np.minimum(np.minimum(x,1-x),np.minimum(y,1-y)); v*=1-.16*np.exp(-e/.012)*(.5+n)
c=np.array([.845,.79,.655])[None,None]*v[...,None]; c=c*(1-(np.clip(n*1.3-.6,0,1)*.26)[...,None]*np.array([.5,.8,1.3])); a=np.clip((e+(noise(90,4)-.5)*.0032-.0024)/.0009,0,1)
Image.fromarray((np.clip(np.dstack([c,a]),0,1)*255).astype('uint8')).save(U+'Map/paper.png')
# 印：色鉛筆の丸と×。線の太さと濃さが揺れる
S=3; q=36*S*4; Y,X=np.mgrid[0:q,0:q]/q*2-1; g=noise(60,3,q); lo=noise(5,3,q)
A=np.arctan2(Y,X); R=np.hypot(X,Y); o=np.abs(R-(.66+.05*np.sin(A*2+.6)+.03*np.sin(A*3)))
def stroke(p0,p1,b): t=np.clip(((X-p0[0])*(p1[0]-p0[0])+(Y-p0[1])*(p1[1]-p0[1]))/((p1[0]-p0[0])**2+(p1[1]-p0[1])**2),0,1); return np.hypot(X-(p0[0]+(p1[0]-p0[0])*t+b*np.sin(t*3.1)*(p1[1]-p0[1])*-.5),Y-(p0[1]+(p1[1]-p0[1])*t+b*np.sin(t*3.1)*(p1[0]-p0[0])*.5))
xx=np.minimum(stroke((-.62,-.66),(.66,.60),.10),stroke((.60,-.68),(-.64,.66),-.08)); J=json.load(open(U+'index.json'))
for name,d in(('mark_o',o),('mark_x',xx)):
    m=np.clip((.105+.03*(lo-.5)-d)/.035,0,1)*np.clip(.62+g*.75,0,1); i=Image.fromarray((np.clip(m,0,1)*255).astype('uint8')).resize((36*S,36*S),Image.LANCZOS); z=Image.new('RGBA',i.size,(255,255,255,0)); z.putalpha(i); z.save(U+f'frame/{name}.png'); J['images']['frame/'+name]=dict(file=f'frame/{name}.png',size=[36,36],scale=S,tint=True,use='地図の印')
json.dump(J,open(U+'index.json','w'),ensure_ascii=False,indent=1)
