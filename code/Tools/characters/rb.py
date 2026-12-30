"""Rocketbox の読み込みと確認用の描画。人物・動きの両方のスクリプトから使う。"""
import glob, math, os
import bpy, numpy as np
from mathutils import Vector, Matrix
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
RB = os.path.join(ROOT, 'SourceAssets', 'rocketbox', 'Assets')
OUT = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Characters')
STAGE = os.path.join(ROOT, 'Tools', 'characters', 'work', 'stage')   # 作りかけはここに置き、Unity の CharacterBuilder.Build がまとめて Assets へ移す
PREV = os.path.join(ROOT, 'Preview', 'characters')

def avatar_dir(n): return glob.glob(f'{RB}/Avatars/*/{n}')[0]

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30

def import_avatar(n):
    """人物を読み込み、縮尺と向きを適用した (armature, mesh) を返す。前は -Y、上は Z、単位は m。"""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=f'{avatar_dir(n)}/Export/{n}.fbx')
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == 'ARMATURE'); me = next(o for o in new if o.type == 'MESH')
    arm.animation_data_clear()
    for o in new:
        if o.type == 'EMPTY': bpy.data.objects.remove(o)
    return arm, me

def tex(n, part, kind):
    c = glob.glob(f'{avatar_dir(n)}/Textures/*_{part}_{kind}.tga')
    return c[0] if c else None

def studio(engine='BLENDER_EEVEE', res=(700, 1000), bg=(.32, .34, .36)):
    s = bpy.context.scene
    s.render.engine = engine
    s.render.resolution_x, s.render.resolution_y = res
    s.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (*bg, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .75
    for n, rot, e, c, a in (('key', (52, 0, -38), 3.2, (1, .96, .9), .06), ('rim', (62, 0, 150), 2.2, (.75, .86, 1), .1), ('fill', (70, 0, 60), .7, (.85, .92, 1), .5)):
        l = bpy.data.lights.new(n, 'SUN'); l.energy = e; l.color = c; l.angle = a
        o = bpy.data.objects.new(n, l); o.rotation_euler = [math.radians(x) for x in rot]; s.collection.objects.link(o)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); s.collection.objects.link(cam); s.camera = cam
    return cam

def look(cam, eye, at, lens=60, ortho=None):
    cam.location = eye; cam.rotation_euler = (Vector(at) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = lens
    if ortho: cam.data.type = 'ORTHO'; cam.data.ortho_scale = ortho
    else: cam.data.type = 'PERSP'

def shot(path, res=None):
    s = bpy.context.scene
    if res: s.render.resolution_x, s.render.resolution_y = res
    s.render.filepath = path; s.render.image_settings.file_format = 'PNG'
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.render.render(write_still=True)

def tri(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
