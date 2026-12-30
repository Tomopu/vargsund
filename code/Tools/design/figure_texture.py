"""見本の人物の下絵：袖と胸を紺の上着、胴の外側を淡い茶の作業ベストに塗り替える。 /usr/bin/python3 figure_texture.py"""
import os; import numpy as np; from PIL import Image, ImageFilter
H0=os.path.dirname(os.path.abspath(__file__)); D=H0+'/../../Assets/_Project/Art/Characters/SurvivorM/'
a=np.asarray(Image.open(D+'SurvivorM_Body_Albedo.png').convert('RGB')).astype(float)/255; H,W=a.shape[:2]; y,x=np.mgrid[0:H,0:W]; y=y/H; x=x/W; L=a@[.3,.59,.11]; o=a.copy()
sl=(x>.60)&(y>.30)&~((x>.85)&(y>.6))&~((x>.88)&(y>.45))&~((x>.84)&(y<.37)); sl|=(x>.50)&(x<.61)&(y>.278)&(y<.60)&(L>.12)
g=(a[...,1]>a[...,0]*.99)&(a[...,1]>a[...,2]*1.03)&(L>.07)&(y<.56)&(x<.88)&~sl
g=np.asarray(Image.fromarray((g*255).astype('uint8')).filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.2)))/255.*(~sl)
v=(L[...,None]*1.75)*np.array([1.0,.82,.60]); o=o*(1-g[...,None])+v*g[...,None]; o[sl]=(L[sl][:,None]*.62)*np.array([.52,.66,.92])
Image.fromarray((np.clip(o,0,1)*255).astype('uint8')).save(H0+'/textures/survivor_coat_vest.png')
