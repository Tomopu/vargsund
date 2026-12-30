"""起動画面。座礁船の影だけが浮かぶ暗い1枚。端は地の色 #090B0D に溶けるので、どの画面の形でも切れ目が出ない。 /usr/bin/python3 launch.py"""
import numpy as np, os
from PIL import Image, ImageFilter
H=os.path.dirname(os.path.abspath(__file__)); R=H+'/../../..'; W,HH=2732,2048; B=np.array([9,11,13])/255
c=np.asarray(Image.open(R+'/SourceAssets/icon/ship.png').convert('RGB').resize((2048,2048),Image.LANCZOS)).astype(float)/255
l=(c@[.2126,.7152,.0722])[...,None]; c=np.clip((l+(c-l)*.5)*1.25,0,1)**2.0*np.array([.90,1.,1.05])*.62
y,x=np.mgrid[0:2048,0:2048]/2048; d=np.hypot((x-.53)/.47,(y-.50)/.34); m=np.clip(1-d,0,1); m=(m*m*(3-2*m))[...,None]**.8
o=np.ones((HH,W,3))*B; X=(W-2048)//2; o[:,X:X+2048]=B*(1-m)+np.maximum(c,B*.6)*m
o+=(np.random.default_rng(3).random((HH,W,1))-.5)/255*1.6      # 暗い階調の縞を防ぐ
Image.fromarray((np.clip(o,0,1)*255).astype('uint8')).save(R+'/Assets/_Project/Art/UI/App/launch.png'); print('launch')
