"""音の向きを示す小さな弧。端に向けて細く薄くなる。 /usr/bin/python3 hear.py のあと atlas.py"""
import json,math,os
from PIL import Image
R=os.path.dirname(os.path.abspath(__file__))+'/../../Assets/_Project/Art/UI/'; W,H,S,Q=64,16,3,4; r=104; im=Image.new('L',(W*S*Q,H*S*Q),0); p=im.load()
for y in range(im.size[1]):
    for x in range(im.size[0]):
        u,v=x/(S*Q)-W/2,H/2-y/(S*Q); a=math.atan2(u,r+v); d=math.hypot(u,r+v)-r; k=max(0,1-(abs(a)/.285)**2); w=1.9*k**.6+.01
        p[x,y]=round(255*max(0,min(1,(w-abs(d))*2+.5))*k**.5)
im=im.resize((W*S,H*S),Image.LANCZOS); o=Image.new('RGBA',im.size,(255,255,255,0)); o.putalpha(im); o.save(R+'frame/hear.png')
J=json.load(open(R+'index.json')); J['images']['frame/hear']=dict(file='frame/hear.png',size=[W,H],scale=S,tint=True,use='音の向き'); json.dump(J,open(R+'index.json','w'),ensure_ascii=False,indent=1)
