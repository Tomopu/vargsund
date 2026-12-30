"""持ち物の小さい絵を1枚にまとめ直す（品物の分だけ。画面の絵には触らない）。 OUT=<Assets/_Project> /usr/bin/python3 icons.py [足す品物...]"""
import json,os,sys
from PIL import Image
H=os.path.dirname(os.path.abspath(__file__)); R=os.environ.get('OUT',H+'/../../Assets/_Project')+'/Art/'; O=R+'UI/Resources/'; PAD=8
s=open(H+'/../design/atlas.py').read(); i=s.index('MOST=2048'); j=s.index('def center('); exec(s[i:j])      # まとめ方は本体と同じ物を使う（1枚に入らない分は _2 へ）
J=json.load(open(R+'UI/index.json')); one_=next(iter(J['items'].values()))
for n in sys.argv[1:]: J['items'].setdefault(n,json.loads(json.dumps(one_).replace(next(iter(J['items'])),n)))
json.dump(J,open(R+'UI/index.json','w'),ensure_ascii=False,indent=1)
art=lambda n:R+'Items/'+('Wide/' if os.path.exists(R+'Items/Wide/'+n+'.png') else 'Small/')+n+'.png'
pack('items_atlas',[(n,Image.open(art(n)).convert('RGBA'),dict(scale=3)) for n in J['items']],2048)
