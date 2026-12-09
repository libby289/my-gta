"""Build editable Blend files, gameplay mesh data, and proof renders in background Blender."""
import argparse
import json
import math
import os
from pathlib import Path
import sys

import bpy
from mathutils import Vector

BASE = Path(__file__).resolve().parent
ROOT = BASE.parents[2]
PREVIEWS = ROOT / 'Previews' / 'Rebuild' / 'Nature'
RESOURCES = ROOT / 'FeicuiCampus' / 'Assets' / 'FeicuiCampus' / 'Resources' / 'Rebuild' / 'Nature'
sys.path.insert(0, str(BASE))
sys.dont_write_bytecode = True
from black_swan import NECK_PIVOT, make_body, make_neck
from nature_atlas import swan_atlas, vegetation_atlas
from nature_mesh import export_mesh, vec
from vegetation import VEGETATION


def scene_base(name, draft):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    scene.name = name
    scene.unit_settings.system = 'METRIC'
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 14 if draft else 44
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = .065 if draft else .037
    scene.cycles.use_denoising = True
    scene.cycles.transparent_max_bounces = 28
    scene.cycles.max_bounces = 6
    scene.cycles.diffuse_bounces = 3
    scene.cycles.glossy_bounces = 3
    scene.render.threads_mode = 'FIXED'
    scene.render.threads = min(12, os.cpu_count() or 8)
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    scene.render.resolution_percentage = 65 if draft else 100
    scene.render.fps = 30
    world = bpy.data.worlds.new('Hazy morning · cool fill')
    world.use_nodes = True
    scene.world = world
    world.node_tree.nodes.get('Background').inputs['Color'].default_value = (.55,.67,.79,1)
    world.node_tree.nodes.get('Background').inputs['Strength'].default_value = .52
    return scene


def add_collection(name):
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    return c


def move_obj(obj, collection):
    for old in list(obj.users_collection):
        old.objects.unlink(obj)
    collection.objects.link(obj)


def atlas_material(name, image, roughness, transparent=False):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    material.diffuse_color = (.095,.135,.052,1) if transparent else (.049,.046,.048,1)
    nodes, links = material.node_tree.nodes, material.node_tree.links
    surface = nodes.get('Principled BSDF')
    surface.inputs['Roughness'].default_value = roughness
    surface.inputs['Specular IOR Level'].default_value = .26 if transparent else .18
    image_node = nodes.new('ShaderNodeTexImage')
    image_node.image = image
    image_node.extension = 'EXTEND'
    image_node.location = (-600,200)
    links.new(image_node.outputs['Color'], surface.inputs['Base Color'])
    if transparent:
        clip = nodes.new('ShaderNodeMath')
        clip.operation = 'GREATER_THAN'
        clip.inputs[1].default_value = .43
        clip.location = (-335,-110)
        links.new(image_node.outputs['Alpha'], clip.inputs[0])
        links.new(clip.outputs[0], surface.inputs['Alpha'])
    return material


def view_camera(collection, position, target, width):
    camera = bpy.data.objects.new('Asset inspection camera', bpy.data.cameras.new('Asset inspection'))
    collection.objects.link(camera)
    camera.location = position
    camera.rotation_euler = (Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = width
    camera.data.clip_end = 250
    bpy.context.scene.camera = camera


def area(collection, name, pos, target, energy, size, color):
    light = bpy.data.lights.new(name, 'AREA')
    light.energy, light.shape, light.size, light.color = energy, 'DISK', size, color
    obj = bpy.data.objects.new(name, light)
    collection.objects.link(obj)
    obj.location = pos
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()


def plane(collection, name, size):
    bpy.ops.mesh.primitive_plane_add(size=size)
    obj = bpy.context.object
    obj.name = name
    move_obj(obj, collection)
    return obj


def setting_plane(collection, water):
    floor = plane(collection,'Water for preview' if water else 'Ground for preview',100)
    mat = bpy.data.materials.new('Liren Lake · jade' if water else 'Clearing · moss and silt')
    mat.use_nodes = True
    floor.data.materials.append(mat)
    n = mat.node_tree.nodes
    link = mat.node_tree.links.new
    surface = n.get('Principled BSDF')
    coord = n.new('ShaderNodeTexCoord')
    texture = n.new('ShaderNodeTexNoise')
    texture.inputs['Scale'].default_value = 3.5 if water else .78
    texture.inputs['Detail'].default_value = 4.1
    link(coord.outputs['Object'],texture.inputs['Vector'])
    ramp = n.new('ShaderNodeValToRGB')
    # Two subtle shades avoid making the inspection backdrop flat or overpowering the subject.
    ramp.color_ramp.elements[0].color = (.047,.094,.080,1) if water else (.113,.136,.083,1)
    ramp.color_ramp.elements[1].color = (.091,.163,.127,1) if water else (.264,.268,.144,1)
    link(texture.outputs['Fac'],ramp.inputs[0])
    link(ramp.outputs[0],surface.inputs['Base Color'])
    bump = n.new('ShaderNodeBump')
    bump.inputs['Strength'].default_value = .22 if water else .5
    bump.inputs['Distance'].default_value = .063 if water else .105
    link(texture.outputs['Fac'],bump.inputs['Height'])
    link(bump.outputs[0],surface.inputs['Normal'])
    surface.inputs['Roughness'].default_value = .255 if water else .87
    if water:
        surface.inputs['IOR'].default_value = 1.333
        surface.inputs['Coat Weight'].default_value = .31
        surface.inputs['Coat Roughness'].default_value = .18
    floor.location.z = -.014 if water else -.020


def finish(scene, output, blend_name, focus_name, skip_render):
    # Show the cutout textures on open and select an editable model.
    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    focus = bpy.data.objects[focus_name]
    focus.select_set(True)
    bpy.context.view_layer.objects.active = focus
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                area.spaces.active.region_3d.view_perspective = 'CAMERA'
                area.spaces.active.clip_end = 250
    scene.render.filepath = str(output)
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE / blend_name))
    if not skip_render:
        bpy.ops.render.render(write_still=True)


def make_swan(output_dir, draft, skip_render):
    scene = scene_base('Black swan · Liren Lake', draft)
    scene.render.resolution_x, scene.render.resolution_y = 1620, 1080
    scene.frame_end = 90
    parts = add_collection('Black swan · sculpted hull, feathers and head')
    alternate = add_collection('Gameplay LOD1 · hidden inspection meshes')
    stage = add_collection('Lighting and water · previews only')
    atlas_path = output_dir / 'SwanPlumage.png'
    swan_atlas(atlas_path)
    image = bpy.data.images.load(str(atlas_path))
    image.name = 'Black swan · original sRGB atlas'
    image.pack()
    colors = [atlas_material(name,image,roughness) for name,roughness in (
        ('Charcoal plumage', .60), ('Coverts and curled scapulars', .64), ('Bill keratin',.38), ('Iris and pupil',.21))]
    metrics = {}
    for lod,collection in ((0,parts),(1,alternate)):
        body = make_body(lod).object('Black swan · hull' if lod==0 else 'SwanBodyLOD1',collection,colors)
        neck = make_neck(lod).object('Neck pivot · swan head and bill' if lod==0 else 'SwanNeckLOD1',collection,colors,NECK_PIVOT)
        neck.parent = body
        for obj, tag in ((body,'Body'),(neck,'Neck')):
            name = f'Swan{tag}LOD{lod}'
            metrics[name] = export_mesh(obj, output_dir,name)
        if lod == 0:
            body['Description'] = 'Waterline origin. Unity forward +Z, Blender forward +Y.'
            neck['Unity local pivot'] = [0,.25,.54]
            neck.rotation_mode = 'XYZ'
            for frame, rotation in ((1,(0,0,0)),(27,(2,-1,8)),(58,(-2,1,-7)),(90,(0,0,0))):
                neck.rotation_euler = tuple(math.radians(x) for x in rotation)
                neck.keyframe_insert('rotation_euler', frame=frame, group='Neck pivot')
            if neck.animation_data and neck.animation_data.action:
                neck.animation_data.action.name = 'Optional neck-pivot inspection cycle'
                neck.animation_data.action.use_fake_user = True
    alternate.hide_viewport = True
    alternate.hide_render = True
    scene.frame_set(1)
    setting_plane(stage,True)
    view_camera(stage, (4.62,1.9,1.97), (0,.025,.66), 3.06)
    area(stage,'Sun through cloud', (1.6,3.5,4.8),(0,0,.63), 520,3.8,(1,.87,.73))
    area(stage,'Long feather rim',(-2.5,-2.7,3.75),(0,.08,.68),660,3.5,(.76,.85,1))
    area(stage,'Water bounce',(3.1,-1.4,1.1),(0,0,.56),110,2.7,(.77,1,.89))
    if output_dir.resolve() != RESOURCES.resolve():
        (output_dir/'swan-metrics.json').write_text(json.dumps(metrics, indent=2)+'\n', encoding='utf-8')
    finish(scene, PREVIEWS / ('Black_Swan_draft.png' if draft else 'Black_Swan.png'), 'Black_Swan.blend','Black swan · hull',skip_render)


def make_vegetation(output_dir,draft,skip_render):
    scene = scene_base('Willows and broadleaf trees · Feicui Campus',draft)
    scene.render.resolution_x,scene.render.resolution_y = 1680, 1090
    hero = add_collection('Photo reference silhouettes · main view')
    alternate = add_collection('Alternate trees · hidden inspection meshes')
    gameplay = add_collection('Gameplay LOD1 and LOD2 · hidden inspection meshes')
    stage = add_collection('Lighting and ground · previews only')
    atlas_path = output_dir/'CampusFoliage.png'
    vegetation_atlas(atlas_path)
    image = bpy.data.images.load(str(atlas_path))
    image.name = 'Campus flora · original bark and leaves RGBA atlas'
    image.pack()
    mats = [atlas_material('Bark and foliage · two-sided cutout',image,.72,True)]
    main = {'WillowA': ((-4.05,.1,0), .55), 'BroadleafA': ((4.50,.55,0), .20),
            'Shrub': ((2.0,-2.35,0), .22), 'Reed': ((-4.72,-3.42,0), .25)}
    metrics, heights = {},{}
    for name,make,seed in VEGETATION:
        for lod in (0,1,2):
            collection = (hero if name in main else alternate) if lod == 0 else gameplay
            mesh,name_height = make(seed,lod)
            tag = f'{name}LOD{lod}'
            obj = mesh.object(tag,collection,mats)
            obj['Gameplay mesh'] = tag
            metrics[tag] = export_mesh(obj,output_dir,tag)
            if lod == 0:
                heights[name] = round(name_height,5)
                if name in main:
                    obj.location, obj.rotation_euler.z = main[name]
    gameplay.hide_render = True
    gameplay.hide_viewport = True
    alternate.hide_render = True
    alternate.hide_viewport = True
    setting_plane(stage,False)
    view_camera(stage, (5.18,-26,10.75),(0,.4,3.76),20.5)
    area(stage,'Sun through cloud',(-6,-9,13),(-1,0,4),2400,8,(1,.87,.67))
    area(stage,'Warm leaf rim',(6,7,13),(0,0,5),3600,11,(1,.96,.80))
    area(stage,'Hazy fill',(10,-2,8),(1,0,4),1000,9,(.66,.80,1))
    if output_dir.resolve() != RESOURCES.resolve():
        (output_dir/'vegetation-metrics.json').write_text(json.dumps({'approx_heights_m':heights,'meshes':metrics},indent=2)+'\n', encoding='utf-8')
    finish(scene, PREVIEWS / ('Campus_Vegetation_draft.png' if draft else 'Campus_Vegetation.png'), 'Campus_Vegetation.blend','WillowALOD0',skip_render)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--asset',choices=['all','swan','vegetation'],default='all')
    ap.add_argument('--exports',type=Path,default=RESOURCES)
    ap.add_argument('--draft',action='store_true')
    ap.add_argument('--skip-render',action='store_true')
    args = ap.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    args.exports.mkdir(parents=True, exist_ok=True)
    PREVIEWS.mkdir(parents=True, exist_ok=True)
    if args.asset in ('all','swan'):
        make_swan(args.exports,args.draft,args.skip_render)
    if args.asset in ('all','vegetation'):
        make_vegetation(args.exports,args.draft,args.skip_render)


if __name__ == '__main__':
    main()
