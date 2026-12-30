"""デザイン担当の独自の形（Tools/design/items*.py）から、体に付ける・手に持つ軽い形を作る。元のファイルは読むだけで変えない。
  blender -b --python gear_from_design.py -- canvas_bag:2600 rifle:4200 hatchet:1400 bat:900      出力 work/gear/<名前>.blend と画像"""
import sys, os, bpy
ME = os.path.dirname(os.path.abspath(__file__)); D_ = os.path.join(ME, '..', 'design'); want = [a.split(':') for a in sys.argv[sys.argv.index('--') + 1:]]; OUT_ = ME + '/work/gear'; os.makedirs(OUT_ + '/game', exist_ok=True)
src = open(D_ + '/items.py', encoding='utf-8').read(); cut = src.index('for fn in ITEMS:'); head = src[:cut]; sys.argv = ['x', '--'] + [w[0] for w in want]; __file__ = D_ + '/items.py'; sys.path.insert(0, D_)
exec(compile(head, __file__, 'exec'), globals())
def join(obs, rot=(0, 0, 0)): pass                       # 絵のための傾きは付けない
fns = {f.__name__: f for f in ITEMS}
for k, lim in want:
    CUR = bpy.data.collections.new(k); S.collection.children.link(CUR); fns[k](); bpy.context.view_layer.update(); HERE = OUT_; before = set(bpy.data.objects)
    keep = bpy.data.objects.remove
    game(k, int(lim)); print('@@', k)
