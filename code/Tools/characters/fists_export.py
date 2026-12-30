"""素手の動き（SourceAssets/anim_astra/sh/mod/clips_fists.py）を、男女それぞれの骨組みで焼いて work/stage_fists/<M|F>/ へ出す。元の素材は読むだけ。
  SourceAssets/anim_astra の中で: PYTHONDONTWRITEBYTECODE=1 blender -b --factory-startup --python-exit-code 1 -P ../../Tools/characters/fists_export.py"""
import os, sys, types
OUT = os.path.abspath('../../Tools/characters/work/stage_fists')
src = open('sh/mod/clips_fists.py').read()
# 握りこぶし：根元の節をもう少し倒し、先の節を手のひらへ押し込む
for a, b in (('palm+(.032-.037*j)*f', 'palm+(-.10-.030*j)*f'), ('side*25)', 'side*58)')): assert src.count(a) == 1, a; src = src.replace(a, b)
sys.path[:0] = [os.path.abspath('src')]; import anim_core, clips
m_ = types.ModuleType('clips_fists'); sys.modules['clips_fists'] = m_; exec(compile(src, 'clips_fists', 'exec'), m_.__dict__)
code = open('work/export.py').read(); a = "OFF=os.path.abspath('out/fbx'+('/SurvivorF' if sex=='F' else ''))"; assert code.count(a) == 1
exec(code.replace(a, "OFF=OUT+'/'+sex"))
print('@@ 書き出し', sorted(os.listdir(OUT + '/M')), sorted(os.listdir(OUT + '/F')), flush=True)
