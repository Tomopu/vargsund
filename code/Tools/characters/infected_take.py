"""届いた感染者の動きを取り込む。元は読むだけで、FBX を写し、長さ・速さ・当たる時刻を clips.json へ足す。
  python3 infected_take.py <届いたフォルダー> <Animations フォルダー> [名前 ...]"""
import json, os, shutil, sys
src, dst, *pick = sys.argv[1:]; new = json.load(open(f'{src}/clips.json')); new = new['clips'] if isinstance(new, dict) else new
have = {c['name']: c for c in json.load(open(f'{dst}/clips.json'))['clips']}
for c in new:
    if pick and c['name'] not in pick: continue
    shutil.copyfile(f"{src}/{c['name']}.fbx", f"{dst}/{c['name']}.fbx"); ev = [e if isinstance(e, str) else str(e) for e in c.get('events', [])]
    have[c['name']] = dict(name=c['name'], sec=round(c['sec'], 3), loop=c['loop'], speed=c['speed'], hits=c.get('hits', []), events=ev, weapon='', slip=0.0, slipBefore=0, root=[]); print(c['name'])
json.dump({'clips': list(have.values())}, open(f'{dst}/clips.json', 'w'), ensure_ascii=False, indent=0)
