"""12種の行を、最新の本体の言葉とコードへ差し込む。上書きはしない。 python3 merge.py <書き込み先の Assets/_Project>"""
import re,sys,os
D=sys.argv[1]+'/Scripts/'; V=os.path.dirname(os.path.abspath(__file__))+'/../../Assets/_Project/Scripts/'; M=os.path.expanduser('~/Library/Caches/VargsundItemStage/_mine/')
for f,p,a in(('Core/Words.cs','item','item.saline_shot'),('UI/UiWords.cs','desc','desc.worn_shoes')):
    base=open(V+f).read(); have=set(re.findall(r'\["([\w.]+)"\]',base)); add=[l for l in open(M+f).read().splitlines(True) if (m:=re.search(r'\["('+p+r'\.\w+)"\]',l)) and m[1] not in have]; i=base.index('\n',base.index(f'["{a}"]'))+1; open(D+f,'w').write(base[:i]+''.join(add)+base[i:]); print(f,'足した行',len(add))
B='/tmp/vargsund/VargsundCheck/Assets/_Project/Scripts/'
for f in('Core/Items.cs','Core/Hearth.cs','App/WorldLink.cs'):
    assert open(B+f).read()==open(V+f).read(),f+' は本体で変わっている'; open(D+f,'w').write(open(M+f).read()); print(f,'本体は変更前と同じなので差し込み')
