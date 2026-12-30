"""手書きの書体を、ゲームで使う字だけに絞る。文章や地名を変えたら流し直す。  /usr/bin/python3 Tools/design/fonts.py
元の書体は SourceAssets/downloads/fonts（変えない）。出力は Assets/_Project/Art/Fonts の同じ名前のファイル。ライセンスは元のまま（OFL 1.1）。"""
import os,re,glob
from fontTools import subset
from fontTools.ttLib import TTFont
R=os.path.abspath(os.path.dirname(os.path.abspath(__file__))+'/../..')+'/'; SRC=R+'SourceAssets/downloads/fonts/'; OUT=R+'Assets/_Project/Art/Fonts/'
text=''.join(open(f,encoding='utf-8').read() for d in('Core','UI','Game','App','World','Characters') for f in glob.glob(R+f'Assets/_Project/Scripts/{d}/*.cs'))      # 手紙・地名・画面の言葉
use=set(text)|{chr(c) for c in range(0x20,0x7f)}|{chr(c) for c in range(0x3041,0x30ff)}|set('　、。・「」『』（）！？ー〜…‘’“”—–　℃°')|{chr(c) for c in range(0xff10,0xff1a)}
use={c for c in use if ord(c)>=0x20}
for name in('KleeOne-Regular','KleeOne-SemiBold','ZenKurenaido-Regular'):
    src=next(iter(glob.glob(SRC+f'**/{name}.ttf',recursive=True)),None); assert src,('元の書体が無い',name)
    o=subset.Options(); o.layout_features=[]; o.hinting=False; o.name_IDs=['*']; o.name_languages=['*']; o.notdef_outline=True; o.drop_tables+=['GSUB','GPOS','GDEF','vhea','vmtx','VORG']
    f=subset.load_font(src,o); s=subset.Subsetter(o); s.populate(unicodes=[ord(c) for c in use]); had=set(TTFont(src).getBestCmap()); s.subset(f); subset.save_font(f,OUT+name+'.ttf',o)
    lost=sorted(c for c in use if ord(c) not in had and '\u3040'<=c<='\u9fff'); print(name,len(f.getBestCmap()),'字',os.path.getsize(src)//1024,'KB →',os.path.getsize(OUT+name+'.ttf')//1024,'KB','元から無い字:',''.join(lost) or 'なし')
