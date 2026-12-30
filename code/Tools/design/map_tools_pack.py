"""map_tools.py の層を、画面で重ねられる絵にする。 blender -b -P Tools/design/map_tools_pack.py
色は映り込みと物の色（足す分）、アルファは下の紙をどれだけ隠すか。影は隠し具合をぼかして作る。"""
import bpy,os,math,numpy as np
H=os.path.dirname(os.path.abspath(__file__)); I=H+'/tools_render/'; O=H+'/../../Assets/_Project/Art/UI/Resources/'
def load(n): i=bpy.data.images.load(I+n+'.exr'); w,h=i.size; a=np.array(i.pixels[:],np.float32).reshape(h,w,4)[...,:3]; bpy.data.images.remove(i); return a
def srgb(x): x=np.clip(x,0,1); return np.where(x<=.0031308,x*12.92,1.055*x**(1/2.4)-.055)
def save(n,rgb,a): h,w=a.shape; i=bpy.data.images.new(n,w,h,alpha=True); i.alpha_mode='CHANNEL_PACKED'; i.pixels.foreach_set(np.dstack([rgb,a]).astype(np.float32).ravel()); i.filepath_raw=O+n+'.png'; i.file_format='PNG'; i.save(); print('PACK',n,w,h)
def blur(a,s):
    k=np.exp(-.5*(np.arange(-3*s,3*s+1)/s)**2); k/=k.sum(); f=lambda r:np.convolve(np.pad(r,3*s,mode='constant'),k,'valid'); return np.apply_along_axis(f,0,np.apply_along_axis(f,1,a))
def box(x,y,x0,y0,x1,y1,r):      # 角の丸い四角の縁までの距離。中が負
    cx,cy=(x0+x1)/2,(y0+y1)/2; qx,qy=np.abs(x-cx)-(x1-x0)/2+r,np.abs(y-cy)-(y1-y0)/2+r; return np.hypot(np.maximum(qx,0),np.maximum(qy,0))+np.minimum(np.maximum(qx,qy),0)-r
S=lambda a,b,x:np.clip((x-a)/(b-a),0,1)**2*(3-2*np.clip((x-a)/(b-a),0,1))
def finish(n,b,a):
    '''真上からの絵では、透明な樹脂の縁とガラスの照りがほとんど写らない。形から計算して足す。光は左上から'''
    h,w=a.shape
    if n in('plate','ruler'):
        k=4.4 if n=='plate' else 6.6; y,x=np.mgrid[0:h,0:w]; x=(x+.5)/w*k-k/2; y=((y+.5)-h/2)/w*k; R=(-1.16,-1.30,1.16,2.02,.20) if n=='plate' else (-3.2,-.30,3.2,.30,.06); d=box(x,y,*R); e=.01; gx,gy=box(x+e,y,*R)-d,box(x,y+e,*R)-d; g=np.hypot(gx,gy)+1e-6; up=(-gx+gy*1.2)/g/1.56      # 左上を向いた縁が 1
        t=1. if n=='plate' else .62; rim=S(-.055*t,-.028*t,d)*S(.004,-.004,d); core=S(-.030*t,-.016*t,d)*S(.004,-.004,d); inner=S(-.085*t,-.055*t,d)*S(-.028*t,-.050*t,d); face=(d<0)*1.; hole=1.
        if n=='plate': hole=S(.985,1.0,np.hypot(x,y)); rim*=hole; core*=hole; inner*=hole; face*=hole
        lit=np.clip(up,0,1); low=np.clip(-up,0,1); sheen=face*(.022+.060*np.exp(-((x*.8+y-.95)/.20)**2)+.035*np.exp(-((x*.8+y-.50)/.07)**2))
        add=rim*(.16+.52*lit)+core*.20*lit+inner*.10*low+sheen; hide=rim*(.30+.42*low)+inner*.16*lit+face*.035; tint=np.array([.93,1.,.96])
        b=b+add[...,None]*tint*(1-a[...,None]*.6); a=1-(1-a)*(1-np.clip(hide,0,.85)); a=np.maximum(a,np.clip(add*.75,0,1))
    if n=='glass':
        y,x=np.mgrid[0:h,0:w]; x=(x+.5)/w*4.4-2.2; y=(y+.5)/h*4.4-2.2; r=np.hypot(x,y); t=np.arctan2(y,x); inside=S(.80,.785,r)
        u,v=(x*.80+y*.60),(-x*.60+y*.80); bow=v-.42-.16*u*u+.0*u; pane=S(-.40,-.37,u)*S(.30,.27,u)*S(-.115,-.09,bow)*S(.125,.10,bow)*(1-.75*(np.abs(u+.05)<.013))*(1-.75*(np.abs(bow-.005)<.010))      # 窓の四角い映り込み
        arc=np.exp(-((r-.735)/.022)**2)*(np.clip(np.cos(t-math.radians(128)),0,1)**5*.55+np.clip(np.cos(t-math.radians(-50)),0,1)**7*.26); veil=.035*np.clip((y-x)*.6+.4,0,1); g=inside*(pane*.20+arc+veil); b=g[...,None]*np.array([.96,.985,1.]); a=np.clip(g*.8+inside*S(.60,.79,r)*.12,0,1)
    return np.clip(b,0,1),np.clip(a,0,1)
A={}
for n in('plate','ring','bowl','needle','glass','ruler'):
    if not os.path.exists(I+n+'_white.exr'): continue
    b,w=load(n+'_black'),load(n+'_white'); t=np.clip((w-b).mean(-1),0,1); a=1-t; a[a<.012]=0; b[a==0]=0; b=np.minimum(b,a[...,None]*.92+.01*(a[...,None]>0)); b,a=finish(n,b,a); A[n]=a; save('tool_'+n,srgb(b),a)
half=lambda a:a[:a.shape[0]//2*2,:a.shape[1]//2*2].reshape(a.shape[0]//2,2,a.shape[1]//2,2).mean((1,3))
if 'ring' in A:
    p=half(A['plate']); r=half(A['ring']); n=r.shape[0]; y,x=np.mgrid[0:n,0:n]/n*4.4-2.2; disc=(np.hypot(x,y)<1).astype(np.float32); s=np.clip(blur(np.clip(p*1.3,0,1),5)*.50+blur((p>.02)*1.,16)*.13+blur(disc,11)*.42,0,.72); save('tool_plate_shadow',np.zeros((n,n,3)),s)
    s=blur(half(A['needle']),5)*.55; save('tool_needle_shadow',np.zeros((n,n,3)),s)
if 'ruler' in A: p=half(A['ruler']); save('tool_ruler_shadow',np.zeros((*p.shape,3)),np.clip(blur(np.clip(p*1.3,0,1),5)*.5+blur((p>.02)*1.,12)*.16,0,.6))
