"""人物の確認画像：全身（前・斜め後ろ）と顔、LOD。 blender -b --python ... -- 名前 ... """
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from rb import *
def tm(name, var=None):
    """Blender の確認用の材質。仕上がりの判定は Unity の描画で行う。"""
    for part in [m.name[len(name) + 1:] for m in bpy.data.materials if m.name.startswith(name + '_') and not m.name.endswith('_Far')]:
        m = bpy.data.materials.get(f'{name}_{part}'); d = f'{STAGE if os.path.exists(f"{STAGE}/{name}/{name}_{part}_Albedo.png") else OUT}/{name}/{name}_{part}'
        if not m: continue
        m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); L = nt.links.new; b = nt.nodes.new('ShaderNodeBsdfPrincipled'); o = nt.nodes.new('ShaderNodeOutputMaterial'); L(b.outputs[0], o.inputs[0])
        def im(s, data):
            t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(s); t.image.alpha_mode = 'CHANNEL_PACKED'
            if data: t.image.colorspace_settings.name = 'Non-Color'
            return t
        v = f'{d}_Albedo_{var}.png' if var else ''; c = im(v if v and os.path.exists(v) else f'{d}_Albedo.png', False); L(c.outputs[0], b.inputs[0]); n = im(f'{d}_Normal.png', True); k = nt.nodes.new('ShaderNodeNormalMap'); L(n.outputs[0], k.inputs[1]); L(k.outputs[0], b.inputs['Normal'])
        q = im(f'{d}_Mask.png', True); i = nt.nodes.new('ShaderNodeInvert'); L(q.outputs[1], i.inputs[1]); L(i.outputs[0], b.inputs['Roughness']); g = nt.nodes.new('ShaderNodeMapRange'); g.inputs[1].default_value = .3; g.inputs[2].default_value = .5; L(c.outputs[1], g.inputs[0]); L(g.outputs[0], b.inputs['Alpha'])
def openc(name, var=None):
    bpy.ops.wm.open_mainfile(filepath=f'{ROOT}/Tools/characters/work/{name}.blend'); tm(name, var); return bpy.data.objects['Rig']
def relax(arm, a=38):
    for s, k in (('L', 1), ('R', -1)):
        pb = arm.pose.bones[f'Bip01 {s} UpperArm']; m = pb.matrix.copy(); p = m.translation.copy(); pb.matrix = Matrix.Translation(p) @ Matrix.Rotation(math.radians(a * k), 4, 'Y') @ Matrix.Translation(-p) @ m
    bpy.context.view_layer.update()
if __name__ == '__main__':
    for name in sys.argv[sys.argv.index('--') + 1:]:
        arm = openc(name); relax(arm); D = f'{PREV}/models'
        def only(i):
            for o in bpy.data.objects:
                if o.type == 'MESH': o.hide_render = not o.name.endswith(f'LOD{i}')
        only(0); cam = studio(); z = 1.68 if name.endswith('M') or 'Infected' in name else 1.62
        if name == 'InfectedTowns': z = 1.62
        look(cam, (-1.1, -5, 1.05), (0, 0, .92), 85); shot(f'{D}/{name}_front.png', (560, 1000))
        look(cam, (2.6, 4.2, 1.2), (0, 0, .92), 85); shot(f'{D}/{name}_back.png', (560, 1000))
        def face(tag, x, y): look(cam, (x, y, z + .02), (0, -.03, z), 85); shot(f'{D}/{name}_{tag}.png', (560, 560))
        face('f0', 0, -.9); face('f1', -.55, -.72); face('f2', .55, -.72); face('f3', -.9, -.03)
        def turn(b, ang, ax):
            pb = arm.pose.bones['Bip01 ' + b]; m = pb.matrix.copy(); p = m.translation.copy(); pb.matrix = Matrix.Translation(p) @ Matrix.Rotation(math.radians(ang), 4, ax) @ Matrix.Translation(-p) @ m; bpy.context.view_layer.update()
        turn('MJaw', 16, 'X'); face('f4', -.35, -.83); turn('MJaw', -16, 'X'); turn('Neck', 25, 'Z'); turn('Head', 30, 'Z'); face('f5', 0, -.9); turn('Head', -30, 'Z'); turn('Neck', -25, 'Z')
        only(1); face('f6', -.35, -.83); only(2); face('f7', -.35, -.83); only(0)
        import subprocess; q = lambda a: f'{D}/{name}_{a}.png'
        subprocess.run(['magick', 'montage', *[q(f'f{i}') for i in range(8)], '-tile', '4x2', '-geometry', '+3+3', q('faces')]); [os.remove(q(f'f{i}')) for i in range(8)]
        look(cam, (0, -3, 1.0), (0, 0, .92), 50)
        for i in (0, 1, 2): only(i); look(cam, (-1.1, -5, 1.05), (0, 0, .92), 85); shot(f'{D}/{name}_lod{i}.png', (420, 760))
