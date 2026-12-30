"""変換した鳥の形を、近く・横・上から並べて描く（確認用。ゲームには入らない）: blender -b -P preview_birds.py -- 出力.png"""
import sys, pathlib, math; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; out = sys.argv[sys.argv.index('--') + 1]
for r, n in enumerate(('crow_perch', 'crow_fly', 'gull_perch', 'gull_fly')):
    for f, far in enumerate(('', '_far')):
        p = read_mesh(OUT / f'Meshes/{n}{far}.bytes'); p = p[0] if isinstance(p, list) else list(p.values())[0]; P = np.asarray(p['pos'], float); I = np.asarray(p['idx']).reshape(-1, 3); U = np.asarray(p['uv'], float)
        im = bpy.data.images.load(str(OUT / f'Textures/{n}_albedo.png'), check_existing=True); m = bpy.data.materials.new(n); m.use_nodes = True; t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = im; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = .6; m.node_tree.links.new(t.outputs[0], b.inputs['Base Color'])
        for k, rot in enumerate(((0, 0, math.radians(215)), (0, 0, math.radians(90)), (math.radians(68), 0, math.radians(180)))):
            me = bpy.data.meshes.new('b'); me.from_pydata([tuple(v) for v in P - (P.max(0) + P.min(0)) / 2], [], [tuple(map(int, i)) for i in I]); u = me.uv_layers.new(); [setattr(u.data[l.index], 'uv', U[l.vertex_index]) for l in me.loops]; me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); me.materials.append(m)
            o = bpy.data.objects.new('b', me); s = .92 / max(P.max(0) - P.min(0)); o.scale = (s,) * 3; o.rotation_euler = rot; o.location = ((f * 3 + k) * 1.05, 0, -r * 1.0); sc.collection.objects.link(o)
c = bpy.data.objects.new('c', bpy.data.cameras.new('c')); c.data.type = 'ORTHO'; c.data.ortho_scale = 6.3; c.location = (2.62, -12, -1.5); c.rotation_euler = (math.pi / 2, 0, 0); sc.collection.objects.link(c); sc.camera = c
l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'SUN')); l.data.energy = 3; l.rotation_euler = (math.radians(50), math.radians(-20), 0); sc.collection.objects.link(l); w = bpy.data.worlds.new('w'); w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .6, .66, 1); sc.world = w
sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.render.resolution_x = 2016; sc.render.resolution_y = 1290; sc.view_settings.view_transform = 'Standard'; sc.render.filepath = out; bpy.ops.render.render(write_still=True); print('@@ 描いた')
