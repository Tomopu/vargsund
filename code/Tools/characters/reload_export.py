"""届いた再装填の手の形（SourceAssets/anim_astra_hold/out/reload/reload.json）を、ゲームで読む形の work/reload.json にする。元は読むだけ。  python3 reload_export.py"""
import json, os
H = os.path.dirname(os.path.abspath(__file__)); D = os.path.join(H, '..', '..', 'SourceAssets', 'anim_astra_hold', 'out', 'reload'); J = json.load(open(D + '/reload.json'))['poses']
v = lambda a: dict(x=a[0], y=a[1], z=a[2]); q = lambda a: dict(x=a[0], y=a[1], z=a[2], w=a[3]); out = []
# 元の名前 → (使う銃, ゲームでの名前, 動く部品, 作った時の部品の量)
USE = dict(rack_pistol=('pistol', 'rack', 'slide', 1), rack_45=('pistol_45', 'rack', 'slide', 1), mag_pistol=('pistol', 'mag', 'magazine', 1), mag_45=('pistol_45', 'mag', 'magazine', 1), seat=('pistol', 'seat', 'magazine', 0), seat_45=('pistol_45', 'seat', 'magazine', 0), mag_ak=('assault_ak', 'mag', 'magazine', 1), bolt_ak=('assault_ak', 'bolt', 'bolt', 0),
           bolt_rifle=('rifle', 'bolt', 'bolt', 0), bolt_rifle_lifted=('rifle', 'lifted', 'bolt', 0), bolt_rifle_drawn=('rifle', 'drawn', 'bolt', 1), round_rifle=('rifle', 'round', '', 0), open_revolver=('revolver', 'open', 'cylinder', 1), eject_revolver=('revolver', 'eject', 'cylinder', 1), round_revolver=('revolver', 'round', 'cylinder', 1), belt=('', 'belt', '', 0))
for k, p in J.items():
    who, n = k.split('/'); gun, shape, part, amount = USE[n]; w = p['wrist']['unity']; g = p['wristFromGun']['unity']; it = p['itemFromGun']['unity']
    out.append(dict(who=who, gun=gun, shape=shape, part=part, amount=amount, right=p['hand'] == 'R', pos=v(g['pos']), rot=q(g['rot']), item=v(it['pos']), itemRot=q(it['rot']), fore=v(w['forearmDirection']), fingers=[q(f) for f in w['fingers']], worldRot=q(p['worldFromGun']['unity']['rot'])))
json.dump(dict(shapes=out), open(H + '/work/reload.json', 'w')); print('書いた', len(out))
