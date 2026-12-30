"""新しい食べ物の札。銘柄・会社・住所・番号はすべて架空。料理の絵は photo.py で自作の立体から描いた物。 /usr/bin/python3 labels.py [名前...]"""
import os,sys,random,math,numpy as np
from pathlib import Path
from PIL import Image,ImageFilter
H=Path(__file__).resolve().parent; src=(H/'../../SourceAssets/labels/work/build_round2.py').read_text().split('def waves')[0]; exec(compile(src,'label','exec')); OUT=H/'labels'; WORK=H/'svg'; NAMES[0]='Energy'
def photo(n,w,box=None,sat=1.0):
    i=Image.open(H/'photo'/(n+'.png')).convert('RGBA'); i=i.crop(i.getbbox()); 
    i.resize((w,round(i.size[1]*w/i.size[0])),Image.LANCZOS).save(WORK/f'photo-{n}.png'); return i.size[1]/i.size[0]
def mixc(a,b,t): A,B=[[int(q[i:i+2],16) for i in(1,3,5)] for q in(a,b)]; return '#'+''.join(f'{round(u+(v-u)*t):02x}' for u,v in zip(A,B))
def shade(p,x,y,rx,ry,c,a=.5,n=14): [p.add(f'<ellipse cx="{x}" cy="{y}" rx="{rx*(1-i/n):.2f}" ry="{ry*(1-i/n):.2f}" fill="{c}" fill-opacity="{a*2/n:.3f}"/>') for i in range(n)]
def bands(p,x,y,w,h,a,b,n=60): [p.rect(x,round(y+h*i/n,2),w,round(h/n+.6,2),mixc(a,b,i/(n-1))) for i in range(n)]
def sp(p,x,y,s,z,c,f,w=0,b=True,rot=0):
    w=w*p.w/p.size[0]
    p.add(f'<text x="{x}" y="{y}" text-anchor="middle" font-family="{f}" font-size="{z}" font-weight="{"bold" if b else "normal"}" letter-spacing="{w}" fill="{c}"'+(f' transform="rotate({rot} {x} {y})"' if rot else '')+f'>{escape(s)}</text>')
def peach():      # 60年代の果物の缶：淡い緑の地に、朱色の太陽
    k=photo('peach',1500); p=Label('peach_label',(4096,1568),(1280,490),'#bcd3c0'); cr,co,gn,ye='#f6ecd2','#cf4a2b','#1f4a3d','#f0a93b'
    p.rect(0,0,1280,34,gn); p.rect(0,456,1280,34,gn); p.rect(0,34,1280,5,cr); p.rect(0,451,1280,5,cr); p.rect(0,42,1280,2,co); p.rect(0,446,1280,2,co)
    for cx in(397,1037):
        for i in range(32): a=i*math.pi/16; b=a+math.pi/32; R=212; p.path(f'M{cx} 268L{cx+R*math.cos(a):.1f} {268+R*.86*math.sin(a):.1f}L{cx+R*math.cos(b):.1f} {268+R*.86*math.sin(b):.1f}Z','#cfe0cd')
        p.circle(cx,262,132,co); p.circle(cx,262,124,ye); p.circle(cx,262,113,co); shade(p,cx,346,142,30,'#5b1509'); w=276; p.photo('peach',cx-w/2,366-w*k,w,w*k)
        p.path(f'M{cx-176} 66 Q{cx} 40 {cx+176} 66 L{cx+170} 132 Q{cx} 104 {cx-170} 132 Z',cr,gn,3); sp(p,cx,110,'ORRELUND',47,gn,'Rockwell',1.2); p.path(f'M{cx-150} 366 L{cx+150} 366 L{cx+136} 386 L{cx+150} 406 L{cx-150} 406 L{cx-136} 386 Z',co,cr,2); sp(p,cx,395,'PEACH HALVES',26,cr,'Rockwell',2); sp(p,cx,428,'in light syrup',17,gn,'Snell Roundhand',.3); p.text(cx+152,428,'NET 410 g',10,gn,'Rockwell',True,'end'); p.text(cx-152,428,'DRAINED 235 g',10,gn,'Rockwell',True)
    p.rect(606,66,222,366,cr,gn,1.5,5); nutrition(p,620,92,194,'205','g',[(276,65),.1,0,15.4,14.9,1.1,.4,.02],10.5,17,gn,'2 servings'); p.block(620,262,['!INGREDIENTS','Peaches (57%), water, sugar,','acidity regulator (citric acid).','!STORAGE','Store cool and dry. Once opened,','move to a covered dish, refrigerate','and use within 3 days.'],10,13.6,gn); p.stamp(620,374,['LOT OR251006','BEST BEFORE 06 OCT 2028'],10.5,gn); p.rec(620,402,'FE 40 · STEEL',gn)
    p.rect(12,66,166,366,cr,gn,1.5,5); p.block(26,92,['!PACKED BY','Orrelund Fruit Packers','8 Pier Street, Brattheim','Norway'],10.5,15,gn); p.barcode(28,166,20,1.18,74); p.block(26,292,['!SERVE','Chill, then spoon over','porridge or cake with','a little of the syrup.'],10.5,15,gn); sp(p,95,388,'Since 1931',22,co,'Snell Roundhand'); sp(p,95,412,'PULL RING TO OPEN',9.5,gn,'Rockwell',.6); p.reg(1262,300,[gn,co,ye],5); p.render()
def meat():      # 缶に直に刷った、実用一点張りの深緑と生成り
    k=photo('meat',1500); p=Label('meat_label',(4096,1043),(1100,280),'#e9dfc3'); gn,rd,cr,go='#1d3b2c','#a3261c','#f3ead0','#c79a3a'
    p.rect(0,0,1100,280,cr); p.rect(0,0,1100,58,gn); p.rect(0,246,1100,34,gn); p.rect(0,58,1100,4,go); p.rect(0,242,1100,4,go)
    for cx in(275,825):
        bands(p,cx-172,72,344,160,'#21513a','#122a1e'); p.rect(cx-172,72,344,160,'none',go,2.5); p.path(f'M{cx-166} 78 H{cx+166} V226 H{cx-166} Z','none',go,.8); shade(p,cx+58,206,106,18,'#050d09'); w=192; p.photo('meat',cx-22,222-w*k,w,w*k)
        p.path(f'M{cx-172} 84 L{cx+58} 84 L{cx+44} 107 L{cx+58} 130 L{cx-172} 130 Z',rd,cr,2); sp(p,cx-55,117,'STURMARK',27,cr,'Superclarendon',0); p.text(cx-134,158,'PRESSED',23,cr,'Superclarendon',True); p.text(cx-134,182,'BEEF',23,cr,'Superclarendon',True); p.text(cx-134,202,'with natural juices',11,go,'Georgia',False,'start',True); p.text(cx-134,219,'340 g',13,cr,'Superclarendon',True); sp(p,cx,38,'TURN THE KEY TO OPEN',15,cr,'Superclarendon',1)
    x=462; nutrition(p,x,82,176,'113','g',[(908,217),13,5.6,.6,.4,0,24.6,1.9],8.2,11.8,gn,'3 servings'); p.block(x,214,['!CAUTION  Cut edges are sharp.','Store cool and dry.'],8.8,11.6,rd)
    x=1012; p.block(x,82,['!INGREDIENTS','Beef (98%), salt,','sugar, preservative','(sodium nitrite).','!Sturmark Canning Co.','2 Holm Road, Tarnes','Norway'],8,10.6,gn); p.stamp(x,170,['L ST250914','BB 14 SEP 2029'],8.4,gn); p.barcode(8,80,21,.86,58); p.block(10,172,['Keep the key with','the can. Wind the','strip in one go.'],8.4,11,gn); p.reg(1088,206,[gn,rd,go],4); p.render()
    i=Image.open(OUT/'meat_label.png'); a=np.asarray(i); Image.fromarray(np.roll(a,-round((.25-.109)*a.shape[1]),1)).save(OUT/'meat_label.png')
def oats():      # 農協の売店にありそうな、青と白の大きな文字の箱
    k=photo('oats',1500); p=Label('oats_box',(4096,2017),(1440,709),'#f4efe2'); bl,ye,cr,rd='#1c3f7c','#e9b02f','#f7f1e2','#c23b22'
    F=[(0,438),(449,261),(721,438),(1170,261)]
    p.rect(0,0,1440,709,cr); p.rect(0,0,1440,44,bl); p.rect(0,652,1440,57,bl); p.rect(0,644,1440,4,ye)
    for x0 in(0,721):
        cx=x0+219; bands(p,x0,44,438,276,'#2a5aa6','#16305f'); p.path(f'M{x0} 286 Q{cx} 352 {x0+438} 286 V330 H{x0} Z',cr); p.path(f'M{x0} 288 Q{cx} 354 {x0+438} 288',stroke=ye,sw=5)
        sp(p,cx,102,'AKERMOOR',46,cr,'Futura',2); p.rect(cx-150,116,300,2,ye); sp(p,cx,200,'ROLLED',78,ye,'Futura',1); sp(p,cx,274,'OATS',82,cr,'Futura',3)
        shade(p,cx,590,190,26,'#7d6a45'); w=316; p.photo('oats',cx-w/2,600-w*k,w,w*k)
        for s in(-1,1):
            for i in range(9): X=cx+s*(186-i*3.2); Y=470-i*13; p.group(round(X,1),Y,1,s*(28-i)); p.ellipse(s*7,0,4.2,10,'#d9a441','#a8741f',.7); p.end()
            p.path(f'M{cx+s*192} 566 Q{cx+s*190} 470 {cx+s*158} 356',stroke='#a8741f',sw=2)
        p.group(cx+142,392,1,-10); p.circle(0,0,43,rd,cr,3); sp(p,0,-9,'WHOLE',15,cr,'Futura',1); sp(p,0,9,'GRAIN',15,cr,'Futura',1); sp(p,0,25,'ready in 5 min',9,cr,'Futura'); p.end(); sp(p,cx,634,'COARSE CUT  ·  NOTHING ADDED',13,bl,'Futura',1.4); sp(p,cx,688,'NET WEIGHT 500 g',21,cr,'Futura',2)
    x=463; p.text(x,84,'COOKING',24,bl,'Futura',True); 
    for i,(a,b,c) in enumerate([('1','One part oats, two','parts water, a pinch of salt.'),('2','Bring to the boil, then','simmer for five minutes.'),('3','Stir, cover, and leave it','to stand for two more.')]): y=130+i*62; p.circle(x+16,y,16,ye); sp(p,x+16,y+7,a,20,bl,'Futura'); p.text(x+42,y-3,b,12.5,bl,'Futura'); p.text(x+42,y+14,c,12.5,bl,'Futura')
    nutrition(p,x,330,234,'40','g',[(1562,370),6.9,1.3,58.7,1,10,13.5,.01],11.5,19,bl,'12 servings'); p.block(x,526,['!INGREDIENTS','Whole rolled OATS. May contain','traces of WHEAT, RYE and BARLEY.','!STORAGE  Keep dry and well closed.'],11,16,bl); p.rec(x,606,'PAP 21 · CARTON',bl)
    x=1184; p.text(x,84,'FROM THE MOOR',22,bl,'Futura',True); p.block(x,112,['Our oats are grown on nine farms along','the coast, dried slowly over beechwood','and rolled thick, so they keep their','bite and fill you up until noon.'],12,18,bl,'Futura')
    p.path(f'M{x} 330 Q{x+60} 262 {x+116} 300 T{x+234} 276 V356 H{x} Z','#d9a441'); p.path(f'M{x} 346 Q{x+80} 296 {x+150} 326 T{x+234} 312 V366 H{x} Z',ye); p.rect(x+150,262,34,40,rd); p.path(f'M{x+144} 264 L{x+167} 244 L{x+190} 264 Z',bl); p.rect(x+162,282,10,20,cr); p.circle(x+42,238,17,rd)
    p.barcode(x+34,392,22,1.5,92); p.block(x,540,['!Akermoor Mill Cooperative','31 Kiln Lane, Vestrand, Denmark'],11.5,16,bl); p.stamp(x,582,['LOT AK251120','BEST BEFORE 20 MAY 2027'],12,bl); p.reg(1424,560,[bl,ye,rd],6); p.render()
def honey():      # 農家が刷った小さな札：生成りの紙に、焦げ茶の一色刷りと金の縁
    p=Label('honey_label',(3072,1038),(640,216),'#efe2c0'); br,go='#3b2210','#a9791f'
    p.kraft(0,0,640,216); p.rect(6,6,628,204,'none',br,2.2,8); p.rect(11,11,618,194,'none',go,1,5); cx=320
    for r in range(5):      # 蜂の巣の地紋
        for c in range(-6,7): X=cx+c*19+(r%2)*9.5; Y=32+r*16.4; q=''.join(('L' if i else 'M')+f'{X+9.6*math.sin(i*math.pi/3):.1f} {Y+9.6*math.cos(i*math.pi/3):.1f}' for i in range(6)); p.path(q+'Z','none','#d8bd80',.8)
    p.group(cx,60,1.0); [p.path(d,f,br,1.1) for d,f in(('M-6 -4 C-34 -30 -52 -18 -40 -4 C-32 5 -14 4 -6 0 Z','#f6ecd0'),('M6 -4 C34 -30 52 -18 40 -4 C32 5 14 4 6 0 Z','#f6ecd0'),('M-6 1 C-26 4 -34 14 -24 18 C-16 20 -8 10 -5 4 Z','#f6ecd0'),('M6 1 C26 4 34 14 24 18 C16 20 8 10 5 4 Z','#f6ecd0'))]
    for q in(-38,-30,-22,22,30,38): p.path(f'M{q} -12 Q{q*.7} -4 {q*.3} -2',stroke=br,sw=.5)
    p.ellipse(0,-12,6.5,6,br); p.ellipse(0,-1,8,7.5,'#6a431c',br,1); p.path('M-8 5 C-12 18 -5 32 0 36 C5 32 12 18 8 5 Z',go,br,1.1); [p.path(f'M{-9.5+i*1.1:.1f} {10+i*7} Q0 {14+i*7} {9.5-i*1.1:.1f} {10+i*7}',stroke=br,sw=2.8) for i in range(4)]; p.path('M-3 -17 Q-8 -26 -13 -26',stroke=br,sw=1); p.path('M3 -17 Q8 -26 13 -26',stroke=br,sw=1); p.end()
    sp(p,cx,134,'LYNGTUN',36,br,'Baskerville',5); p.line(cx-108,143,cx+108,143,go,1.2); sp(p,cx,163,'HEATHER HONEY',16,br,'Baskerville',2.6); sp(p,cx,181,'raw · unfiltered · from one farm',12.5,br,'Hoefler Text',.2,False); sp(p,cx,198,'350 g',12.5,br,'Baskerville',1)
    p.line(196,22,196,194,go,.8); p.line(444,22,444,194,go,.8); p.block(26,38,['!KEEPS FOR YEARS','Honey may set in the cold.','Stand the jar in warm water','and it will run again.','!Not for infants','under 12 months.'],10.2,15,br,'Baskerville'); p.text(26,142,'Jar no.',10.5,br,'Baskerville',True); p.add(f'<text x="70" y="143" font-family="Snell Roundhand" font-weight="bold" font-size="19" fill="#27407a">217</text>'); p.text(26,166,'Filled',10.5,br,'Baskerville',True); p.add(f'<text x="66" y="167" font-family="Snell Roundhand" font-weight="bold" font-size="19" fill="#27407a">Aug. 2025</text>'); p.rec(26,178,'GL 70 · JAR',br)
    p.barcode(462,32,23,1.18,58); p.block(462,136,['!Lyngtun Farm','Upper Heath Road 4','Sandvollen, Norway'],10.2,14,br,'Baskerville'); p.stamp(462,186,['BB AUG 2030'],10.5,br); p.render()
def ration():      # 検疫隊の配給：くすんだ砂色に黒一色、型抜き文字
    p=Label('ration_print',(4200,3010),(1200,860),'#8d8462'); k='#23241c'
    for x0 in(0,600):
        r=Random(7+x0)
        for _ in range(500): p.circle(round(x0+r.uniform(0,600),1),round(r.uniform(0,860),1),round(r.uniform(.4,1.3),1),r.choice(['#99906d','#837a5a','#958b66']))
    cx=300; p.rect(58,70,484,86,k); sp(p,cx,134,'FIELD RATION',56,'#a59b75','DIN Condensed',7); sp(p,cx,192,'INDIVIDUAL  ·  24 HOURS  ·  2 980 kcal',21,k,'DIN Condensed',2.4)
    p.rect(58,212,484,3,k); p.text(58,296,'MENU',34,k,'DIN Condensed',True); p.add(f'<text x="136" y="318" font-family="DIN Condensed" font-weight="bold" font-size="124" fill="{k}">7</text>'); p.block(214,252,['!BEEF AND BARLEY STEW','CRISPBREAD · CHEESE SPREAD','OAT BAR · DRIED APPLE','INSTANT BROTH · SALT · SUGAR'],22,24.5,k,'DIN Condensed'); p.rect(58,344,484,3,k)
    p.group(cx,452,1.35); p.path('M0 -52 L45 -26 V26 L0 52 L-45 26 V-26 Z','none',k,5); p.path('M-24 14 L0 -26 L24 14 Z','none',k,5); p.path('M-30 26 H30',stroke=k,sw=5); p.end(); sp(p,cx,560,'NORTHERN QUARANTINE SERVICE',29,k,'DIN Condensed',3); sp(p,cx,588,'NOT FOR RESALE',20,k,'DIN Condensed',5)
    p.path('M96 640 H504',stroke=k,sw=2); [p.path(f'M{x} 640 l10 -7 v14 Z',k) for x in(96,)]; sp(p,cx,667,'TEAR HERE OR CUT WITH A KNIFE',19,k,'DIN Condensed',2); p.stamp(76,716,['PACKED 11 2025','INSPECT 11 2030','LOT NQS-7-0418'],19,k); p.text(524,716,'NSN 8970-00-417',19,k,MONO,False,'end'); p.text(524,740,'GROSS 0.68 kg',19,k,MONO,False,'end'); p.text(524,764,'1 / 12',19,k,MONO,True,'end')
    x=660; p.rect(x,70,484,48,k); sp(p,x+242,106,'HOW TO USE',34,'#a59b75','DIN Condensed',5)
    for i,(a,b) in enumerate([('1','Open the stew pouch. It can be eaten cold.'),('2','To heat, stand the pouch in hot water for 8 minutes.'),('3','Eat the crispbread and oat bar while on the move.'),('4','Drink at least one litre of water with this ration.')]): y=162+i*46; p.circle(x+18,y-7,18,k); sp(p,x+18,y+2,a,27,'#a59b75','DIN Condensed'); p.text(x+50,y,b,20,k,'DIN Condensed',True)
    nutrition(p,x,372,300,'680','g',[(1834,438),17,7.1,55,18,4.2,13,1.4],14,23,k); p.block(x+326,372,['!CONTAINS','WHEAT · RYE','BARLEY · OATS','MILK · CELERY'],19,24,k,'DIN Condensed'); p.barcode(x+330,480,24,1.1,56); p.block(x,618,['!WATER FROM RIVERS AND LAKES IS NOT SAFE.','!BOIL IT OR USE A PURIFICATION TABLET.'],23,28,k,'DIN Condensed'); p.rec(x,680,'C/PAP 84 · POUCH',k); p.stamp(x,744,['CARRY OUT ALL WASTE'],19,k); p.render()
def salts():      # 病院の備品らしい白と青緑、橙の印
    p=Label('salts_sachet',(3120,2160),(1040,720),'#f3f5f2'); t,o,n='#0f7c80','#e2762b','#15383f'; cx=260
    p.rect(50,50,420,142,t); p.text(76,92,'SALVORN MEDICAL',17,'#e8f4f2','Avenir Next',True); p.text(76,136,'Oral Rehydration',37,'#ffffff','Avenir Next',True); p.text(76,174,'Salts',37,'#ffffff','Avenir Next',True); p.rect(50,192,420,9,o)
    p.group(cx,322,1.0); p.path('M-62 -84 H62 L48 86 H-48 Z','#ffffff',t,6); p.path('M-55 -22 Q-26 -36 0 -22 T55 -22 L46.5 80 H-46.5 Z','#9fd3d2'); p.path('M-55 -22 Q-26 -36 0 -22 T55 -22',stroke=t,sw=4); [p.circle(x,y,r,'#ffffff') for x,y,r in((-22,24,6),(14,4,4.5),(24,42,7),(-6,54,4))]; p.path('M58 -108 L18 38',stroke=o,sw=8); p.path('M96 -72 q26 34 26 52 a26 26 0 0 1 -52 0 q0 -18 26 -52 Z',o); p.end()
    sp(p,cx,458,'1 sachet  +  200 mL safe water',23,n,'Avenir Next'); p.rect(76,476,368,1.5,t); p.block(76,504,['For fluid loss caused by diarrhoea or vomiting.','Stir until clear. Sip slowly. Drink within 1 hour.'],16,22,n,'Avenir Next'); p.text(76,566,'Orange flavour',18,o,'Avenir Next',True); p.text(444,566,'4.1 g',22,n,'Avenir Next',True,'end'); p.rect(50,590,420,64,t); sp(p,cx,630,'POWDER FOR ORAL SOLUTION',20,'#ffffff','Avenir Next',1.5)
    x=580; p.text(x,86,'Oral Rehydration Salts',26,t,'Avenir Next',True); p.line(x,98,x+400,98,o,3); p.block(x,128,['!EACH SACHET CONTAINS','Glucose','Sodium chloride','Trisodium citrate dihydrate','Potassium chloride'],16,25,n,'Avenir Next'); [p.text(x+400,153+i*25,s,16,n,'Avenir Next',False,'end') for i,s in enumerate(['2.7 g','0.52 g','0.58 g','0.30 g'])]
    p.block(x,274,['!DIRECTIONS','Use only water that has been boiled or purified.','Adults: one sachet after every loose stool.','Do not add sugar or salt. Do not boil the solution.','!WARNINGS','Get help if it lasts more than two days, or if you','feel faint. Keep out of reach of children.','!STORAGE  Below 25 °C, in a dry place.'],15.5,22.5,n,'Avenir Next'); p.barcode(x+226,476,25,1.45,74); p.stamp(x,500,['LOT SV251103','MFG 03 NOV 2025','EXP 03 NOV 2028'],16,n); p.rec(x,570,'C/PAP 84',n); p.block(x,622,['Salvorn Medical AS','14 Harbour Hill, Eidsund, Norway'],14,18,n,'Avenir Next'); p.render()
for k in sys.argv[1:] or ['peach','meat','oats','honey','ration','salts']: globals()[k](); print(k)
