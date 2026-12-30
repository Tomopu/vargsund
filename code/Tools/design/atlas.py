"""画面の絵と品物の小さい絵を、それぞれ1枚にまとめる（描画の切り替えを減らすため）。 /usr/bin/python3 atlas.py
export.mjs と finish.py の後に実行する。出力: Assets/_Project/Art/UI/Resources/ui_atlas, items_atlas（.png と .json）"""
import json, os
from PIL import Image
R=os.path.dirname(os.path.abspath(__file__))+'/../../Assets/_Project/Art/'; O=os.environ.get('ATLAS_OUT') or R+'UI/Resources/'; os.makedirs(O,exist_ok=True); PAD=8
MOST=2048
def pack(name,L,W=2048,later=lambda n:False):
    """入りきらない分は name_2, name_3… に分ける。later が真の絵は後回し（同じ画面で使う物を1枚目に寄せるため）。読む側は UiArt.Read"""
    assert max(i.size[1] for _,i,_ in L)+PAD*2<=MOST,name; k=1
    while L:
        sheet=name if k==1 else name+'_%d'%k; L=one(sheet,L,W,later); k+=1
    while os.path.exists(O+name+'_%d.png'%k):      # 減って要らなくなった分を片付ける
        for e in('.png','.json','.png.meta','.json.meta'):
            if os.path.exists(O+name+'_%d'%k+e): os.remove(O+name+'_%d'%k+e)
        k+=1
def one(name,L,W,later):
    # 高い順に、入る中でいちばん低い所へ置く（下の空きも使う）。入らなかった絵を返す
    L=sorted(L,key=lambda e:(later(e[0]),-e[1].size[1],-e[1].size[0])); sky=[PAD]*W; P=[]; top=0; rest=[]
    for n,i,d in L:
        w,h=i.size; best=None
        for x in range(PAD,W-w-PAD+1,8):
            y=max(sky[x:x+w+PAD])
            if best is None or y<best[0]: best=(y,x)
        y,x=best
        if y+h+PAD>MOST: rest.append((n,i,d)); continue
        P.append((n,i,d,x,y)); top=max(top,y+h+PAD)
        for k in range(max(0,x-PAD),min(W,x+w+PAD)): sky[k]=max(sky[k],y+h+PAD)
    H=1
    while H<top: H*=2
    A=Image.new('RGBA',(W,H),(255,255,255,0)); out=[]
    for n,i,d,x,y in P:
        a=i.split()[3]; c=Image.new('RGBA',i.size,(255,255,255,0)) if d.get('tint') else i.copy()
        if d.get('tint'): c.putalpha(a)
        A.paste(c,(x,y)); f=d.get('fill',{})
        out.append(dict(n=n,x=x,y=H-y-i.size[1],w=i.size[0],h=i.size[1],s=d.get('scale',1),b=d.get('border',0),empty=f.get('empty',0),full=f.get('full',1)))
    A.save(O+name+'.png'); json.dump(dict(sprites=out),open(O+name+'.json','w'),separators=(',',':')); print(name,A.size,len(out)); return rest
def center(n,i):
    """アイコンを見た目の中心に寄せる。外枠の中心と重心の中間を枠の中央に合わせ、枠からは出さない。"""
    if not n.startswith('icon/'): return i
    a=i.split()[3]; w,h=i.size; d=a.tobytes(); t=sum(d); b=a.point(lambda v:255 if v>50 else 0).getbbox(); full=a.getbbox()
    cx=sum((k%w+.5)*v for k,v in enumerate(d))/t; cy=sum((k//w+.5)*v for k,v in enumerate(d))/t
    dx=round(w/2-(cx+(b[0]+b[2])/2)/2); dy=round(h/2-(cy+(b[1]+b[3])/2)/2)
    dx=max(-full[0],min(w-full[2],dx)); dy=max(-full[1],min(h-full[3],dy))
    o=Image.new('RGBA',i.size,(255,255,255,0)); o.paste(i,(dx,dy)); return o
exec(open(os.path.dirname(os.path.abspath(__file__))+'/hear.py').read(),{'__file__':os.path.abspath(__file__)})      # 音の向きの弧。export.mjs は一覧を書き直すので、毎回足す
import subprocess; subprocess.run(['/usr/bin/python3',os.path.dirname(os.path.abspath(__file__))+'/map_paper.py'],check=True)      # 地図の印も同じ
J=json.load(open(R+'UI/index.json'))
pack('ui_atlas',[(n,center(n,Image.open(R+'UI/'+d['file']).convert('RGBA')),d) for n,d in J['images'].items() if n.split('/')[0] in('icon','pad','gauge','stick','frame') and n not in('stick/ring','stick/base','stick/knob')],2048,lambda n:n.startswith('pad/'))      # 前の版の操作棒は使っていない
for n in J['items']:
    f=R+'Items/Small/'+n+'.png'
    if not os.path.exists(f): Image.open(R+'Items/'+n+'.png').convert('RGBA').resize((192,192),Image.LANCZOS).save(f); print('補った',n)
art=lambda n:R+'Items/'+('Wide/' if os.path.exists(R+'Items/Wide/'+n+'.png') else 'Small/')+n+'.png'      # 長い物は横長の細かい絵
L=[(n,Image.open(art(n)).convert('RGBA'),dict(scale=3)) for n in J['items']]; more=int(os.environ.get('ATLAS_TRY',0)); L+=[('try_%d'%k,L[k%len(L)][1],dict(scale=3)) for k in range(more)]      # ATLAS_TRY：増えた時の試し。ATLAS_OUT と一緒に使う
pack('items_atlas',L,2048)
# 体の図：右の腕と脚は左を裏返して使う
def shrink(i,k): return i.resize((round(i.size[0]*k),round(i.size[1]*k)),Image.LANCZOS)
pack('body_atlas',[(n,shrink(Image.open(R+'UI/'+J['images'][n]['file']).convert('RGBA'),.62),dict(scale=1.86,tint=1)) for n in J['images'] if n.startswith('body/') and '/r' not in n],2048)
# コントローラー正面：濃さが焼き込まれた絵なので、線形で重ねる端末でも同じ見え方になるよう直す（UiArt の Tone.Fix と同じ式。後ろの明るさは 0.09）
def linear(i,back=.09):
    L=lambda s:s/12.92 if s<=.04045 else ((s+.055)/1.055)**2.4; T={}; o=i.copy(); p=o.load()
    for y in range(i.size[1]):
        for x in range(i.size[0]):
            r,g,b,a=p[x,y]
            if a in(0,255): continue
            k=round((r*.2126+g*.7152+b*.0722)/4)*4
            if (k,a) not in T:
                s,q=min(1,k/255),a/255; T[k,a]=a if abs(s-back)<.05 else round(255*max(0,min(1,(L(s*q+back*(1-q))-L(back))/(L(s)-L(back)))))
            p[x,y]=(r,g,b,T[k,a])
    return o
linear(Image.open(R+'UI/controller/front.png').convert('RGBA')).save(O+'controller_front.png')
