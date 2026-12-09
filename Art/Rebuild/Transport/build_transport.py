"""Regenerate Feicui transport authoring scenes, Unity models and studio previews.

blender --background --factory-startup --python build_transport.py -- --asset all
Use --no-render to rebuild only the editable scenes and FBX assets.
"""
import argparse
from pathlib import Path
import sys

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from bicycle import make_bicycle, write_bicycle
from shuttle import make_shuttle, write_shuttle
from transport_geometry import ART, PREVIEWS, collection, linear, srgb, xyz

SHOTS = {
    'shuttle': (
        ('shuttle_front', (-5.7,3.35,7.0), (0,.78,.01), 5.17, (1440,940)),
        ('shuttle_rear', (5.8,3.15,-6.5), (0,.82,-.04), 5.15, (1440,940)),
        ('shuttle_cabin', (-3.18,2.04,.77), (-.10,1.00,.54), 2.22, (1360,900)),
    ),
    'bicycle': (
        ('bicycle_front', (3.0,1.80,2.45), (0,.565,.035), 2.24, (1440,940)),
        ('bicycle_drivetrain', (2.7,1.14,-.52), (.019,.52,-.14), 1.69, (1360,900)),
        ('bicycle_controls', (-2.3,1.63,2.20), (0,.745,.52), 1.45, (1360,900)),
    ),
}


def setup_studio(asset, cpu, quality):
    scene = bpy.context.scene
    scene.name = 'FEICUI LOOP E1' if asset == 'shuttle' else 'FEICUI C2'
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.length_unit = 'METERS'
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = quality
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 8
    scene.cycles.diffuse_bounces = 4
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.view_settings.exposure = -.30
    scene.world.use_nodes = True
    world_node = scene.world.node_tree.nodes.get('Background')
    world_node.inputs['Color'].default_value = (.46,.59,.67,1)
    world_node.inputs['Strength'].default_value = .26
    if not cpu:
        try:
            settings = bpy.context.preferences.addons['cycles'].preferences
            settings.compute_device_type = 'OPTIX'
            settings.refresh_devices()
            gpu = [device for device in settings.devices if device.type == 'OPTIX']
            if gpu:
                for device in settings.devices:
                    device.use = device in gpu
                scene.cycles.device = 'GPU'
        except (RuntimeError, TypeError, ValueError):
            pass
    print('TRANSPORT_RENDER_DEVICE', scene.cycles.device, flush=True)

    stage = collection('90  Studio • only in Blender')
    data = bpy.data.meshes.new('Seamless studio sweep')
    data.from_pydata([(-200,-200,-.006),(200,-200,-.006),(200,200,-.006),(-200,200,-.006)], [], [(0,1,2,3)])
    ground = bpy.data.objects.new('Seamless studio sweep', data)
    stage.objects.link(ground)
    mat = bpy.data.materials.new('Studio / flint green')
    mat.use_nodes = True
    mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value = (*linear(srgb('64706A')),1)
    mat.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value = .63
    ground.data.materials.append(mat)

    if asset == 'shuttle':
        lights = (( 'Key softbox',(-2.3,5.3,3.7),(0,.2,0),1450,5.3,(1,.92,.79)),
                  ('Long right fill',(4.2,3.0,.5),(0,.6,0),870,4.0,(.73,.91,1)),
                  ('Canopy rim',(-1.7,4.5,-4.0),(0,1,0),1600,4.7,(.87,1,.97)),
                  ('Level nose fill',(1.1,2.3,5.9),(0,.7,0),290,2.7,(1,.83,.64)))
    else:
        lights = (( 'Key softbox',(-1.6,3.8,2.7),(0,.2,0),720,3.7,(1,.92,.79)),
                  ('Right catchlight',(2.8,2.15,.4),(0,.55,0),410,2.6,(.73,.91,1)),
                  ('Rim strip',(-.8,2.65,-2.8),(0,.65,0),570,2.85,(.87,1,.97)))
    for name, eye, target, energy, size, color in lights:
        data = bpy.data.lights.new(name, 'AREA')
        obj = bpy.data.objects.new(name, data)
        stage.objects.link(obj)
        obj.location = xyz(eye)
        obj.rotation_euler = (xyz(target)-obj.location).to_track_quat('-Z','Y').to_euler()
        data.energy, data.size, data.color = energy, size, color
    cameras = []
    for name, eye, target, scale, resolution in SHOTS[asset]:
        data = bpy.data.cameras.new(name)
        camera = bpy.data.objects.new(name, data)
        stage.objects.link(camera)
        camera.location = xyz(eye)
        camera.rotation_euler = (xyz(target)-camera.location).to_track_quat('-Z','Y').to_euler()
        data.type = 'ORTHO'
        data.ortho_scale = scale
        cameras.append((camera, resolution))
    return cameras


def set_shot(scene, camera, resolution):
    scene.camera = camera
    scene.render.resolution_x, scene.render.resolution_y = resolution
    scene.render.resolution_percentage = 100
    scene.render.filepath = '//../../../Previews/Rebuild/Transport/' + camera.name + '.png'


def build(asset, args):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    if asset == 'shuttle':
        parts = make_shuttle()
        if not args.renders_only:
            write_shuttle(parts)
    else:
        parts = make_bicycle()
        if not args.renders_only:
            write_bicycle(parts)
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new('Soft gallery ambient')
    cameras = setup_studio(asset, args.cpu, args.samples)
    set_shot(scene, *cameras[0])
    bpy.ops.object.select_all(action='DESELECT')
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                area.spaces.active.region_3d.view_perspective = 'CAMERA'
                area.spaces.active.overlay.show_extras = False
                area.spaces.active.shading.color_type = 'MATERIAL'
    if not args.renders_only:
        bpy.ops.wm.save_as_mainfile(filepath=str(ART / ('CampusShuttle.blend' if asset == 'shuttle' else 'CampusBicycle.blend')))
    if not args.no_render:
        PREVIEWS.mkdir(parents=True, exist_ok=True)
        for camera, resolution in cameras:
            if args.shot and camera.name not in args.shot:
                continue
            set_shot(scene, camera, resolution)
            scene.render.filepath = str(PREVIEWS / (camera.name + '.png'))
            bpy.ops.render.render(write_still=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--asset', choices=('all','shuttle','bicycle'), default='all')
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--no-render', action='store_true')
    mode.add_argument('--renders-only', action='store_true')
    parser.add_argument('--shot', action='append')
    parser.add_argument('--cpu', action='store_true')
    parser.add_argument('--samples', type=int, default=40)
    args = parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    for asset in (('shuttle','bicycle') if args.asset == 'all' else (args.asset,)):
        build(asset, args)


if __name__ == '__main__':
    main()