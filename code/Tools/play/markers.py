import re,collections,json,sys
import os
# 世界の場面から目印の位置を取り出す。引数は書き出し先
P=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../Assets/_Project/')
guid=re.search(r'guid: (\w+)',open(P+'Scripts/World/WorldMarker.cs.meta').read()).group(1)
docs=re.split(r'^--- !u!',open(P+'Scenes/World.unity').read(),flags=re.M)[1:]
tr={};go2tr={};mk=[]
for d in docs:
    t,i=re.match(r'(\d+) &(-?\d+)',d).groups()
    if t=='4':
        g=lambda k,n:[float(x) for x in re.search(k+r': \{'+', '.join(f'{c}: ([^,}}]+)' for c in n)+r'\}',d).groups()]
        m=re.search(r'm_Father: \{fileID: (-?\d+)\}',d)
        tr[i]=(g('m_LocalRotation','xyzw'),g('m_LocalPosition','xyz'),g('m_LocalScale','xyz'),m.group(1) if m else '0')
        go=re.search(r'm_GameObject: \{fileID: (-?\d+)\}',d)
        if go: go2tr[go.group(1)]=i
    elif t=='114' and guid in d:
        f=lambda k:(re.search(r'^  '+k+r': ?(.*)$',d,re.M) or [0,''])[1].strip()
        mk.append((re.search(r'm_GameObject: \{fileID: (-?\d+)\}',d).group(1),int(f('type')),f('kind'),f('site'),int(f('tier') or 0),f('indoor')=='1'))
def rot(q,v):
    x,y,z,w=q;u=(x,y,z);c=lambda a,b:(a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
    t=[2*k for k in c(u,v)];s=c(u,t);return [v[k]+w*t[k]+s[k] for k in range(3)]
def world(i):
    p=[0,0,0]
    while i in tr:
        q,l,s,f=tr[i];p=[a*b for a,b in zip(p,s)];p=[a+b for a,b in zip(rot(q,p),l)];i=f
    return p
T='Loot Infected Shelter Note PlayerStart Water Site Lamp Sign'.split()
out=[]
for g,ty,k,s,t,ind in mk:
    if g not in go2tr: continue
    out.append(dict(type=T[ty],kind=k,site=s,tier=t,indoor=ind,p=world(go2tr[g])))
with open(sys.argv[1],'w') as f:
    for q in out:
        if q['type'] in ('Loot','Infected','PlayerStart','Water'): f.write('\t'.join([q['type'],q['kind'],q['site'],str(q['tier']),'1' if q['indoor'] else '0',*['%.2f'%v for v in q['p']]])+'\n')
print(len(mk),len(out))
for ty in T:
    c=collections.Counter((m['site'],m['kind']) for m in out if m['type']==ty);n=collections.Counter(m['site'] for m in out if m['type']==ty)
    print(ty,sum(c.values()),dict(n)); print('   ',dict(collections.Counter(m['kind'] for m in out if m['type']==ty)))
print([ [round(x) for x in m['p']] for m in out if m['type']=='PlayerStart'])
