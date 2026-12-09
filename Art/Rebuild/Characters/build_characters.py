"""Regenerate source .blend, game FBXs and studio renders with Blender's background CLI."""
import argparse
from math import radians
import os
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT))

import bpy
from mathutils import Vector
from anatomy import create_anatomy
from meshcraft import Character, PIVOTS, tone
from wardrobe import tailor

PRESETS = [
    dict(id='Courier', style='courier', tint='3C8277', secondary='344F50', contrast='CEC7A0', pants='444C53', bag='B27E41',
         skin='BD8567', lip='9D655C', mouth_line='633B37', iris='89583A', hair='302A27', brow='493630',
         face_scale=(.109,.112,.112), lip_width=.030, brow_width=.0062, freckles=39, frames=False, seed=16,
         morphs={'asian-male-young':.89,'caucasian-male-young':.11,'head-oval':.16,'nose-greek-incr':.17,
                 'mouth-angles-up':.29,'mouth-lowerlip-volume-incr':.23,'chin-width-incr':.12}),
    dict(id='Studio', style='studio', tint='95636F', secondary='5C4450', contrast='D8C4A5', pants='5E5159', bag='A27959',
         skin='D19E83', lip='AA6965', mouth_line='713F3F', iris='865339', hair='332422', brow='58372D',
         face_scale=(.110,.111,.119), lip_width=.0260, brow_width=.0058, freckles=27, frames=True, seed=48,
         morphs={'asian-female-young':.96,'caucasian-female-young':.04,'head-oval':.28,'nose-scale-horiz-decr':.21,
                 'mouth-angles-up':.18,'chin-width-decr':.26,'mouth-upperlip-volume-incr':.22}),
    dict(id='Field', style='field', tint='797B62', secondary='525545', contrast='ADA275', pants='454D4D', bag='567479',
         skin='A97153', lip='8E5549', mouth_line='5C3830', iris='765037', hair='332923', brow='51382C',
         face_scale=(.109,.108,.106), lip_width=.031, brow_width=.0070, freckles=8, frames=False, seed=73,
         morphs={'asian-male-young':.57,'caucasian-male-young':.19,'african-male-young':.24,'head-square':.23,
                 'nose-flaring-incr':.18,'mouth-scale-horiz-incr':.22,'chin-width-incr':.29}),
    dict(id='Track', style='track', tint='687E99', secondary='354A58', contrast='D4C4A4', pants='3C5151', bag='7B7A63',
         skin='B98570', lip='A26562', mouth_line='6E4140', iris='825C45', hair='342D2B', brow='463932',
         face_scale=(.115,.112,.111), lip_width=.028, brow_width=.0066, freckles=26, frames=False, seed=88,
         morphs={'asian-female-young':.73,'caucasian-female-young':.17,'african-female-young':.10,'head-round':.24,
                 'mouth-angles-up':.25,'mouth-lowerlip-volume-incr':.13,'nose-greek-incr':.13}),
]


def select(*objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    if objects:
        bpy.context.view_layer.objects.active = objects[0]


def export_actor(actor, out):
    out.mkdir(parents=True, exist_ok=True)
    merged = []
    actor.rig.hide_set(False)
    # Each detail level has one body and one optional bag renderer. The authored
    # objects remain intact in the .blend source.
    levels = ((False,'FC_Body',False), (True,'FC_Bag',False),
              (False,'FC_Body_LOD1',True), (True,'FC_Bag_LOD1',True))
    omit_at_distance = ('Brow fiber','Hair guide sweep','Side tread siping','Nail plate','Yoke lock-stitch',
                        'Webbing edge stitch','Interlocking zip coil','Cuff knit channel','Neck binding stitch',
                        'Bag embroidery','Button crossed thread','Shoe lace bow loop','Ginkgo raised leaf')
    for optional, name, low in levels:
        copies = []
        for part in actor.parts:
            if part['optional_pack'] != optional or (low and part.name.startswith(omit_at_distance)):
                continue
            copy = part.copy()
            copy.data = part.data.copy()
            actor.collection.objects.link(copy)
            copies.append(copy)
        select(*copies)
        if len(copies)>1:
            bpy.ops.object.join()
        joined = copies[0]
        joined.name = name
        joined.data.name = name
        if low:
            reduction = joined.modifiers.new('Reduced detail for distant characters', 'DECIMATE')
            reduction.ratio = .18
            bpy.ops.object.modifier_move_up(modifier=reduction.name)
            bpy.ops.object.modifier_apply(modifier=reduction.name)
            normalize_weights(joined)
        joined.data.calc_loop_triangles()
        for vert in joined.data.vertices:
            if abs(sum(g.weight for g in vert.groups)-1)>1e-3 or not 1 <= len(vert.groups) <= 4:
                raise ValueError(f'{actor.spec["id"]}/{name}: invalid weights on vertex {vert.index}')
        if len(joined.data.color_attributes) != 1 or not joined.data.uv_layers.get('Finish'):
            raise ValueError(f'{actor.spec["id"]}/{name}: invalid surface attributes')
        print(f'MESH {actor.spec["id"]}/{name}: {len(joined.data.vertices)} vertices, {len(joined.data.loop_triangles)} triangles',flush=True)
        merged.append(joined)
    select(actor.rig, *merged)
    path = out / (actor.spec['id']+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward='-Z', axis_up='Y',
                             global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             bake_space_transform=False, add_leaf_bones=False, use_armature_deform_only=True,
                             object_types={'MESH','ARMATURE'}, use_mesh_modifiers=False, mesh_smooth_type='OFF',
                             colors_type='LINEAR', bake_anim=False, path_mode='STRIP')
    for joined in merged:
        data = joined.data
        bpy.data.objects.remove(joined,do_unlink=True)
        if not data.users:
            bpy.data.meshes.remove(data)
    actor.rig.hide_set(True)


def normalize_weights(obj):
    for v in obj.data.vertices:
        values = sorted([(g.group,g.weight) for g in v.groups if g.weight>1e-6],key=lambda g:g[1],reverse=True)
        if not values:
            raise ValueError(f'{obj.name}: LOD simplification removed skin weights for vertex {v.index}')
        total = sum(x[1] for x in values[:4])
        for i, value in values[:4]:
            obj.vertex_groups[i].add([v.index],value/total,'REPLACE')
        for i, _ in values[4:]:
            obj.vertex_groups[i].remove([v.index])


def empty_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system = 'METRIC'
    s.unit_settings.length_unit = 'METERS'
    s.render.engine = 'CYCLES'
    s.cycles.samples = 48
    s.cycles.use_denoising = True
    try:
        c = bpy.context.preferences.addons['cycles'].preferences
        c.compute_device_type = 'OPTIX'
        c.refresh_devices()
        for d in c.devices:
            d.use = d.type == 'OPTIX'
        if any(d.use for d in c.devices):
            s.cycles.device='GPU'
    except (TypeError, RuntimeError, KeyError):
        pass
    s.view_settings.view_transform='AgX'
    s.view_settings.look = 'AgX - Medium High Contrast'
    s.view_settings.exposure = .18
    s.render.image_settings.file_format='PNG'
    s.render.image_settings.color_mode='RGB'
    s.render.resolution_percentage=100
    bpy.context.preferences.filepaths.save_version = 0
    return s


def studio(scene):
    stage=bpy.data.collections.new('Studio lighting and review cameras')
    scene.collection.children.link(stage)
    def attach(obj):
        stage.objects.link(obj)
        return obj
    world = bpy.data.worlds.new('Studio world')
    scene.world=world
    world.use_nodes=True
    world.node_tree.nodes['Background'].inputs[0].default_value=(*tone('BBD3DD'),1)
    world.node_tree.nodes['Background'].inputs[1].default_value=.21
    floor_mesh=bpy.data.meshes.new('Cyclorama ground')
    from math import cos, pi, sin
    profile = [(-40,-.0002)] + [(2.6+3.8*sin(i*pi/36), 3.8*(1-cos(i*pi/36))) for i in range(19)] + [(6.4,20)]
    floor_vertices = [(x,y,z) for y,z in profile for x in (-28,28)]
    floor_mesh.from_pydata(floor_vertices,[],[(i,i+1,i+3,i+2) for i in range(0,len(floor_vertices)-2,2)])
    for face in floor_mesh.polygons:
        face.use_smooth=True
    floor=attach(bpy.data.objects.new('Cyclorama ground',floor_mesh))
    mat=bpy.data.materials.new('Slate studio backdrop')
    mat.use_nodes=True
    b=mat.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value=(*tone('496064'),1)
    b.inputs['Roughness'].default_value=.86
    floor.data.materials.append(mat)
    def aim(obj,target):
        obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()
    def area(name, location, target, power, color, size, height=None):
        source=bpy.data.lights.new(name,'AREA')
        source.color=color
        source.energy=power
        source.shape='RECTANGLE' if height else 'DISK'
        source.size=size
        if height:
            source.size_y=height
        lamp=attach(bpy.data.objects.new(name,source))
        lamp.location=location
        aim(lamp,target)
    area('Key • warm window',(-2.1,-3.10,3.15),(0,0,1.28),280,(1,.84,.74),2.35,1.8)
    area('Fill • silk',(2.32,-2.75,2.63),(0,0,1.15),109,(.73,.86,1),2.4)
    area('Hair and shoulders • strip',(.75,2.35,3.0),(0,0,1.37),206,(.92,.98,1),2.95,1.85)
    area('Catchlight',(.61,-2.0,1.94),(0,0,1.59),32,(1,.94,.88),.61)
    def camera(name, location, target, lens):
        data=bpy.data.cameras.new(name)
        data.lens=lens
        data.clip_start=.01
        obj=attach(bpy.data.objects.new(name,data))
        obj.location=location
        aim(obj,target)
        return obj
    return camera


def dress_lineup(actors):
    rows = [(-.83,.14,7,1.000),(-.288,-.04,-3,.965),(.292,.08,11,1.026),(.835,-.105,-12,.949)]
    for actor, (x,y,yaw,scale) in zip(actors,rows):
        actor.rig.location=(x,y,0)
        actor.rig.rotation_euler.z=radians(yaw)
        actor.rig.scale=(scale,)*3


def rest_pose(actor):
    for b in actor.rig.pose.bones:
        b.rotation_mode='QUATERNION'
        b.rotation_quaternion=(1,0,0,0)


def pose(actor, name, x=0, y=0, z=0):
    from mathutils import Euler
    bone=actor.rig.pose.bones['FC_'+name]
    frame=bone.bone.matrix_local.to_quaternion()
    bone.rotation_mode='QUATERNION'
    bone.rotation_quaternion=frame.inverted() @ Euler((radians(x),radians(y),radians(z)),'XYZ').to_quaternion() @ frame


def pose_for_portrait(actor):
    rest_pose(actor)
    pose(actor,'Head',x=-1.5,z=-4.5)
    pose(actor,'Chest',y=-1.9,z=4)
    pose(actor,'Arm.L',y=-6,x=-8,z=-1)
    pose(actor,'Arm.R',y=5,x=5,z=1)
    pose(actor,'Elbow.L',x=-16)
    pose(actor,'Elbow.R',x=-10)


def review_scene(scene, actors, dest, resolution, mode):
    make_camera=studio(scene)
    lineup=make_camera('01 • full-body lineup',(0,-5.5,1.47),(0,0,.897),69)
    cpos=Vector((.265,-1.55,1.643))
    cfocus=Vector((0,0,1.565))
    portrait=make_camera('02 • portrait',cpos,cfocus,101)
    stages={}
    scene.camera=lineup
    scene.render.resolution_x=1594
    scene.render.resolution_y=1146
    # Open the project in the default lineup, with editable objects and neutral binding available.
    if mode != 'render-only':
        for area in bpy.context.screen.areas if bpy.context.screen else []:
            if area.type=='VIEW_3D':
                area.spaces.active.region_3d.view_perspective='CAMERA'
    def render(name,w,h,camera):
        scene.camera=camera
        scene.render.resolution_x=w
        scene.render.resolution_y=h
        scene.render.resolution_percentage=resolution
        scene.render.filepath=str(dest/(name+'.png'))
        bpy.ops.render.render(write_still=True)
    def isolate(keep):
        for a in actors:
            a.collection.hide_render=(a is not keep)
        keep.rig.location=(0,0,0)
        keep.rig.scale=(1,1,1)
        keep.rig.rotation_euler=(0,0,0)
    return render,isolate,lineup,portrait,make_camera


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--fbx-dir', type=Path)
    parser.add_argument('--preview-dir', type=Path)
    parser.add_argument('--blend', type=Path,default=ROOT/'Campus_Characters.blend')
    parser.add_argument('--only',choices=[x['id'] for x in PRESETS])
    parser.add_argument('--percent',type=int,default=100)
    parser.add_argument('--samples',type=int,default=48)
    parser.add_argument('--cpu',action='store_true')
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    scene=empty_scene()
    scene.cycles.samples=args.samples
    if args.cpu:
        scene.cycles.device='CPU'
    preview_dir=args.preview_dir
    actors=[]
    for spec in PRESETS:
        if args.only and args.only!=spec['id']:
            continue
        actor=Character(spec)
        create_anatomy(actor)
        tailor(actor)
        if args.fbx_dir:
            export_actor(actor,args.fbx_dir)
        actor.rig.name = spec['id']+' • pose rig'
        actor.rig['preview_style'] = spec['style']
        actors.append(actor)
        print('AUTHORED',spec['id'],len(actor.parts),'editable parts',flush=True)
    render,isolate,lineup,portrait,make_camera=review_scene(scene,actors,preview_dir,args.percent,'source')
    if len(actors)>1:
        dress_lineup(actors)
    for actor in actors:
        pose_for_portrait(actor)
    scene['provenance']='See PROVENANCE.md next to this file. Neutral bind via Pose > Clear Transform > All.'
    scene['coordinates']='Meters, +Z up, -Y forward. Unity rotates the imported rig to +Z using 14 anchors.'
    if args.blend:
        args.blend.parent.mkdir(parents=True, exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=str(args.blend),compress=True)
    if preview_dir:
        preview_dir.mkdir(parents=True,exist_ok=True)
        if len(actors)>1:
            render('Campus_Character_Lineup',1594,1146,lineup)
        for actor in actors:
            isolate(actor)
            render(actor.spec['id']+'_Portrait',1070,1290,portrait)
        if actors[0].spec['id']=='Courier':
            actor=actors[0]
            isolate(actor)
            review=make_camera('Hand and garment detail',(-.72,-.87,.940),(-.098,-.120,.864),73)
            render('Courier_Wardrobe_Hands',1100,1024,review)


if __name__=='__main__':
    main()
