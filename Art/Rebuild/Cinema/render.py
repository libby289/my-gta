"""Light and photograph the campus assets; does not overwrite the source models.
Run in a NEW background Blender process (see README.md). Distances are metres.
"""
from pathlib import Path
from math import radians, cos, sin, pi
from random import Random
import argparse
import json
import sys

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
REBUILD = HERE.parent
ROOT = REBUILD.parents[1]
RES = ROOT / 'FeicuiCampus/Assets/FeicuiCampus/Resources'
OUT = ROOT / 'Previews/Cinema'
WORK = ROOT / 'FeicuiCampus/Logs'
parser = argparse.ArgumentParser()
parser.add_argument('--draft', action='store_true')
parser.add_argument('--shots', nargs='+', choices=['West', 'Hello', 'Vela'], default=['West', 'Hello', 'Vela'])
parser.add_argument('--save', action='store_true', help='save a self-contained lighting project')
args = parser.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [])
if not bpy.app.background:
    raise RuntimeError('Use a fresh background instance; do not reset an interactive session.')
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
rng = Random(918)
sc.render.engine = 'CYCLES'
sc.render.resolution_percentage = 100
sc.render.resolution_x, sc.render.resolution_y = (960, 540) if args.draft else (3840, 2160)
sc.render.image_settings.file_format = 'PNG'
sc.render.image_settings.color_mode = 'RGB'
sc.render.image_settings.color_depth = '8' if args.draft else '16'
sc.render.image_settings.compression = 25
sc.view_settings.view_transform = 'AgX'
sc.view_settings.look = 'AgX - Medium High Contrast'
sc.render.fps = 30
sc.cycles.max_bounces = 7
sc.cycles.diffuse_bounces = 3
sc.cycles.glossy_bounces = 4
sc.cycles.transparent_max_bounces = 24
sc.cycles.sample_clamp_indirect = 5
sc.cycles.samples = 8 if args.draft else 320
sc.cycles.use_adaptive_sampling = True
sc.cycles.adaptive_threshold = .09 if args.draft else .015
sc.cycles.adaptive_min_samples = 4 if args.draft else 24
sc.cycles.use_denoising = True
sc.cycles.denoiser = 'OPENIMAGEDENOISE'
sc.cycles.denoising_input_passes = 'RGB_ALBEDO_NORMAL'
sc.cycles.use_auto_tile = True
sc.cycles.tile_size = 1024
prefs = bpy.context.preferences.addons['cycles'].preferences
for api in ('OPTIX', 'CUDA'):
    try:
        prefs.compute_device_type = api
        prefs.refresh_devices()
        if not any(d.type == api for d in prefs.devices):
            continue
        for d in prefs.devices:
            d.use = d.type == api
            if d.use:
                print('Cycles device:', api, d.name, flush=True)
        sc.cycles.device = 'GPU'
        break
    except TypeError:
        pass


def group(label):
    g = bpy.data.collections.new(label)
    sc.collection.children.link(g)
    return g


def create(g, name, data, pos):
    obj = bpy.data.objects.new(name, data)
    g.objects.link(obj)
    obj.location = pos
    return obj


def material(name, rgb, roughness=.6, metallic=0):
    mat = bpy.data.materials.new(name)
    bs = mat.node_tree.nodes['Principled BSDF']
    bs.inputs['Base Color'].default_value = (*rgb, 1)
    bs.inputs['Roughness'].default_value = roughness
    bs.inputs['Metallic'].default_value = metallic
    return mat


def mesh(g, name, verts, faces, mat):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    data.materials.append(mat)
    return create(g, name, data, (0, 0, 0))


def box(g, name, pos, size, mat, bevel=0):
    v = [(x * size[0] / 2, y * size[1] / 2, z * size[2] / 2)
         for z in (-1, 1) for y in (-1, 1) for x in (-1, 1)]
    obj = mesh(g, name, v, [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4),
                            (1, 3, 7, 5), (3, 2, 6, 7), (2, 0, 4, 6)], mat)
    obj.location = pos
    if bevel:
        mod = obj.modifiers.new('Soft edges', 'BEVEL')
        mod.width, mod.segments = bevel, 3
    return obj


def texture(mat, scale, strength, size, wet=False):
    nt = mat.node_tree
    link = nt.links.new
    surf = nt.nodes['Principled BSDF']
    coords = nt.nodes.new('ShaderNodeTexCoord')
    noise = nt.nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value = scale
    noise.inputs['Detail'].default_value = 5
    noise.inputs['Roughness'].default_value = .68
    link(coords.outputs['Object'], noise.inputs['Vector'])
    bump = nt.nodes.new('ShaderNodeBump')
    bump.inputs['Strength'].default_value = strength
    bump.inputs['Distance'].default_value = size
    link(noise.outputs[0], bump.inputs['Height'])
    if surf.inputs['Normal'].is_linked:
        link(surf.inputs['Normal'].links[0].from_socket, bump.inputs['Normal'])
    link(bump.outputs[0], surf.inputs['Normal'])
    if wet:
        # Slightly damp aggregate in the hollows of the apron. No mirror plane.
        pools = nt.nodes.new('ShaderNodeTexNoise')
        pools.inputs['Scale'].default_value = .47
        pools.inputs['Detail'].default_value = 7
        link(coords.outputs['Object'], pools.inputs['Vector'])
        mask = nt.nodes.new('ShaderNodeValToRGB')
        a, b = mask.color_ramp.elements
        a.position, b.position = .43, .57
        a.color, b.color = (.06, .06, .06, 1), (.80, .80, .80, 1)
        link(pools.outputs[0], mask.inputs[0])
        link(mask.outputs[0], surf.inputs['Roughness'])
        darken = nt.nodes.new('ShaderNodeMixRGB')
        darken.blend_type = 'MULTIPLY'
        darken.inputs[0].default_value = .76
        link(surf.inputs['Base Color'].links[0].from_socket, darken.inputs[1])
        link(mask.outputs[0], darken.inputs[2])
        link(darken.outputs[0], surf.inputs['Base Color'])


street = group('02 · Huancui Road / set extension')
plants = group('03 · Plane trees, shrubs and autumn litter')
actors = group('04 · Cast')
lights = group('05 · Practical and photographic lights')
cameras = group('06 · Lenses')
with bpy.data.libraries.load(str(REBUILD/'Gates/Perimeter.blend')) as (src, dst):
    dst.collections = ['Huancui']
gate = dst.collections[0]
sc.collection.children.link(gate)
for obj in gate.objects:
    obj.location = (0, 0, 0)
    obj.hide_render = False
layout = json.loads((RES/'Rebuild/Gates/HuancuiLayout.json').read_text('utf-8'))
# Match viewport-only gate swatches to Cycles' Principled shader.
for mat in bpy.data.materials:
    if not mat.node_tree:
        continue
    shader = mat.node_tree.nodes.get('Principled BSDF')
    if shader:
        if not shader.inputs['Base Color'].is_linked:
            shader.inputs['Base Color'].default_value = mat.diffuse_color
        shader.inputs['Roughness'].default_value = mat.roughness
        shader.inputs['Metallic'].default_value = mat.metallic
        if mat.name == 'DanxiaOpal':
            shader.inputs['Emission Color'].default_value = mat.diffuse_color
            shader.inputs['Emission Strength'].default_value = 5
texture(bpy.data.materials['HuancuiConcrete'], 58, .27, .007, wet=True)
for key in ['DanxiaGlass', 'DanxiaTransom']:
    mat = bpy.data.materials.get(key)
    if mat:
        shader = mat.node_tree.nodes['Principled BSDF']
        shader.inputs['Metallic'].default_value = .47
        shader.inputs['Roughness'].default_value = .13
road = material('Fine basalt asphalt', (.061, .069, .072), .56)
texture(road, 48, .46, .018)
turf = material('Garden shadow', (.056, .083, .034), .89)
texture(turf, 14, .68, .044)
curb = material('Granite kerb', (.34, .32, .29))
box(street, 'Verge', (0, 30, -.05), (380, 320, .10), turf)
box(street, 'Campus lane', (0, 66, .001), (8.2, 117, .073), road)
box(street, 'Huancui Road', (0, -39, .005), (180, 18, .05), road)
for sign in (-1, 1):
    box(street, 'Kerbstone', (4.15*sign, 57, .074), (.19, 94, .16), curb, .02)
    box(street, 'Walk', (5.34*sign, 57, .047), (2.25, 94, .12), curb)
    for i in range(16):
        box(street, 'Lane dash', (.15*sign, 12+i*6, .04), (.095, 2.84, .003), curb)

# The assembled gate model ends at the piers. Continue the fence into the planting.
iron = bpy.data.materials['GateIron']
for sign in (-1, 1):
    x = 10.10*sign
    for i in range(8):
        y = -i * 3.12 - 1.56
        box(street, 'Low wall', (x,y,.23), (.34,3.12,.46), curb, .022)
        box(street, 'Stone cap', (x,y,.484), (.40,3.12,.07), curb, .018)
        box(street, 'End pier', (x,y-1.56,.68), (.51,.49,1.36), curb, .015)
        for z in (.60,1.17):
            box(street, 'Rail', (x,y,z), (.065,3.12,.063), iron)
        for k in range(17):
            box(street, 'Picket', (x,y-1.25+k*.156,.90), (.035,.036,.61), iron)

with bpy.data.libraries.load(str(REBUILD/'Nature/Campus_Vegetation.blend')) as (src, dst):
    dst.objects = [k for k in src.objects if k.endswith('LOD0')]
models = {o.name[:-4]:o for o in dst.objects}
foliage = models['BroadleafA'].data.materials[0]
nt = foliage.node_tree
leaf = nt.nodes['Principled BSDF']
# Thin leaf transmission also lets the live canopy cast a perforated shadow.
shade = nt.nodes.new('ShaderNodeBsdfTranslucent')
nt.links.new(leaf.inputs['Base Color'].links[0].from_socket, shade.inputs[0])
mix = nt.nodes.new('ShaderNodeMixShader')
nt.links.new(leaf.outputs[0], mix.inputs[1])
nt.links.new(shade.outputs[0], mix.inputs[2])
amount = nt.nodes.new('ShaderNodeMath')
amount.operation = 'MULTIPLY'
amount.inputs[1].default_value = .29
nt.links.new(leaf.inputs['Alpha'].links[0].from_socket, amount.inputs[0])
nt.links.new(amount.outputs[0], mix.inputs[0])
nt.links.new(mix.outputs[0], nt.nodes['Material Output'].inputs[0])


def plant(x, y, height, kind=None, z=0):
    key = kind or rng.choice(['BroadleafA', 'BroadleafB'])
    src = models[key]
    obj = create(plants, key, src.data, (x, y, z))
    scale = height / max(v[2] for v in src.bound_box)
    obj.scale = (rng.uniform(.86,1.15)*scale, rng.uniform(.86,1.15)*scale, scale)
    obj.rotation_euler = (0, 0, rng.random()*2*pi)


for tree in layout['trees']:
    plant(tree['x'],tree['z'],tree['y'])
for sign in (-1, 1):
    for i in range(16):
        y = 11 + 6.8*i
        plant(sign*rng.uniform(7.4, 9.1), y, rng.uniform(9, 15))
        if i % 2 == 0:
            plant(sign*rng.uniform(16,23), y, rng.uniform(12,18), 'WillowA')
    for i in range(9):
        plant(sign*rng.uniform(14,23), -24+i*5, rng.uniform(11,16))
    for i in range(75):
        plant(sign*rng.uniform(10.68,14.6), rng.uniform(-23,34), rng.uniform(.59,1.89), 'Shrub')
    for i in range(22):
        plant(sign*(8.81 + rng.uniform(-.22,.22)), rng.uniform(-8,-.97), rng.uniform(.45,.67), 'Shrub', .48 if sign<0 else .91)
    for i in range(30):
        plant(sign*rng.uniform(6.95,8.8), rng.uniform(10,42), rng.uniform(.61,1.41), 'Shrub')

# Past the vanishing point these two teaching blocks close the horizon. This is a
# film set, not a second copy of the georeferenced game map.
with bpy.data.libraries.load(str(REBUILD/'Architecture/Feicui_Exteriors.blend')) as (src, dst):
    dst.objects = list(src.objects)
for obj in dst.objects:
    if obj.parent and obj.parent.name in ('1号教学楼', '2号学生公寓', '9号学生公寓'):
        street.objects.link(obj)
for name, xyz, angle in [('1号教学楼', (0,143,0), 0), ('2号学生公寓', (-47,56,0), 1.43),
                         ('9号学生公寓', (51,31,0), -1.51)]:
    obj = bpy.data.objects[name]
    street.objects.link(obj)
    obj.location = xyz
    obj.rotation_euler.z = angle
for i in range(34):
    plant(rng.uniform(-38,38),rng.uniform(98,128),rng.uniform(8,16))
for i in range(24):
    plant(rng.choice((-1,1))*rng.uniform(20,37),rng.uniform(-14,35),rng.uniform(6,15))

# Scatter separate curved leaf blades rather than flat speckles on the concrete.
for j, rgb in enumerate(((.30,.13,.028), (.15,.058,.012), (.47,.275,.046), (.14,.152,.024))):
    vs, fs = [], []
    for _ in range(85):
        x = rng.choice((-1,1)) * 9.55 * (rng.random() ** .43)
        y, a, scale = rng.uniform(-24,-.6), rng.random()*pi*2, rng.uniform(.046,.104)
        idx = len(vs)
        for u,v,t in [(-.51,0,.07),(-.1,-.23,.06),(.58,0,.21),(-.1,.23,.095),(.1,0,0)]:
            vs.append((x+scale*(u*cos(a)-v*sin(a)), y+scale*(u*sin(a)+v*cos(a)), .082 + t*scale))
        for k in range(4):
            fs.append((idx+k,idx+(k+1)%4,idx+4))
    mesh(plants,'Fallen leaves',vs,fs,material('Autumn %d'%j,rgb,.47))

# Use the actual VELA body, brake assemblies, glazing and wheels; exclude its studio.
with bpy.data.libraries.load(str(REBUILD/'Transport/VELA_GT/VELA_GT_Polished.blend')) as (src, dst):
    dst.collections = ['VELA GT']
car = dst.collections[0]
sc.collection.children.link(car)
root = create(actors, 'GT · marks', None, (2.66,-8.15,.083))
root.rotation_euler.z = radians(-106)
for obj in car.all_objects:
    if obj.animation_data:
        obj.animation_data_clear()
    if not obj.parent:
        obj.parent = root
    if obj.type in ('LIGHT', 'CAMERA') or 'yclorama' in obj.name:
        obj.hide_render = True
print('Car:',len(car.all_objects))
with bpy.data.libraries.load(str(REBUILD/'MilkFrog/MilkFrog.blend')) as (src, dst):
    dst.objects = ['MilkFrog_Rig','MilkFrog_Body']
    dst.actions = ['Wave', 'Walk']
rig, body = dst.objects
for obj in (rig, body):
    actors.objects.link(obj)
rig.animation_data_create().action = dst.actions[0]
rig.scale = (1.57,)*3
rig.location = (1.34,-11.7,.083)
rig.rotation_euler.z = radians(-22)
bs = body.data.materials[0].node_tree.nodes['Principled BSDF']
bs.inputs['Subsurface Weight'].default_value = .093
bs.inputs['Subsurface Scale'].default_value = .016
bs.inputs['Sheen Weight'].default_value = .105
bs.inputs['Sheen Roughness'].default_value = .59
# Contact the ground after evaluating the full rig, not the bind pose.
skin = body.data.materials[0].node_tree
shine = skin.nodes.new('ShaderNodeMapRange')
shine.inputs['From Min'].default_value = .21
shine.inputs['From Max'].default_value = .52
shine.inputs['To Min'].default_value = .97
shine.inputs['To Max'].default_value = .04
skin.links.new(bs.inputs['Roughness'].links[0].from_socket, shine.inputs[0])
skin.links.new(shine.outputs[0], bs.inputs['Coat Weight'])
bs.inputs['Coat Roughness'].default_value = .075
sc.frame_set(27)
bpy.context.view_layer.update()
eval_body = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
rig.location.z += .0805 - min((eval_body.matrix_world @ v.co).z for v in eval_body.data.vertices)


def point_at(obj, target):
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()


def light(name, t, xyz, target, energy, colour, radius):
    data = bpy.data.lights.new(name,t)
    data.energy, data.color = energy, colour
    if t == 'AREA':
        data.volume_factor = .025  # no visible softbox-shaped hotspots in the mist
    if t=='AREA':
        data.shape='DISK'
        data.size=radius
    elif t=='SUN':
        data.angle=radians(radius)
    else:
        data.shadow_soft_size=radius
    obj=create(lights,name,data,xyz)
    point_at(obj,target)
    return data


world = bpy.data.worlds.new('Campus · sky fill')
sc.world = world
wn = world.node_tree
sky = wn.nodes.new('ShaderNodeTexEnvironment')
sky.image = bpy.data.images.load(str(RES/'Surfaces/CampusClouds.hdr'))
hue = wn.nodes.new('ShaderNodeMixRGB')
hue.blend_type = 'MULTIPLY'
hue.inputs[0].default_value = 1
hue.inputs[2].default_value = (.63,.79,1,1)
wn.links.new(sky.outputs[0], hue.inputs[1])
wn.links.new(hue.outputs[0], wn.nodes['Background'].inputs['Color'])
wn.nodes['Background'].inputs[1].default_value = .57
sun = light('Late sun', 'SUN', (-18,2.4,7.2), (0,0,0), 6.2, (1,.67,.36), 1.7)
light('Bounce · white card', 'AREA', (-1.5,-14.6,3.7), (1,-11,1), 89, (1,.88,.68), 2.1)
light('Rim · shoulder', 'AREA', (3.8,-10.2,3.7), (1,-11,1), 367, (1,.66,.34), 1.45)
light('Eyelight', 'AREA', (-1.06,-14.37,2.3), (1,-11.71,1.5), 19, (1,.96,.88), .35)
for i,lamp in enumerate(layout['lights']):
    x,y,z = lamp['x'],lamp['z'],lamp['y']
    light('Soffit %d'%i, 'AREA', (x,y-.07,z), (x,y-1,0), 46, (1,.72,.46), .84)


# A single, low density layer lends distance to the receding rows of trees.
sc.cycles.volume_bounces=1
haze = bpy.data.materials.new('Haze · Huancui after rain')
nt=haze.node_tree
out=nt.nodes.get('Material Output')
nt.nodes.remove(nt.nodes['Principled BSDF'])
mist=nt.nodes.new('ShaderNodeVolumeScatter')
mist.inputs['Density'].default_value = .0036
mist.inputs['Anisotropy'].default_value = .34
mist.inputs['Color'].default_value = (.74,.82,.96,1)
nt.links.new(mist.outputs[0],out.inputs['Volume'])
box(street, 'Distance haze', (0,39,11), (110,112,26), haze)

# Soft halation on the highest radiance lights only, before the AgX view transform.
post = bpy.data.node_groups.new('Optics · diffusion', 'CompositorNodeTree')
sc.compositing_node_group = post
post.interface.new_socket(name='Image', in_out='OUTPUT', socket_type='NodeSocketColor')
layers = post.nodes.new('CompositorNodeRLayers')
glow = post.nodes.new('CompositorNodeGlare')
glow.inputs['Type'].default_value = 'Fog Glow'
glow.inputs['Quality'].default_value = 'High'
glow.inputs['Threshold'].default_value = 1.5
glow.inputs['Size'].default_value = .34
glow.inputs['Strength'].default_value = .30
result = post.nodes.new('NodeGroupOutput')
layers.location = (-340, 0)
result.location = (340, 0)
post.links.new(layers.outputs['Image'], glow.inputs['Image'])
post.links.new(glow.outputs['Image'], result.inputs['Image'])

def lens(name, eye, aim, focal, stop, focus=None):
    data=bpy.data.cameras.new(name)
    ob=create(cameras,name,data,eye)
    data.lens=focal
    point_at(ob,aim)
    data.dof.use_dof=True
    data.dof.focus_distance=(Vector(focus or aim)-Vector(eye)).length
    data.dof.aperture_fstop=stop
    data.dof.aperture_blades=9
    return ob


shots = {
    'West': lens('01 · Ring road', (-2.6,-30.1,1.52), (0,-3,2.57), 31, 5.6),
    'Hello': lens('02 · Hello', (.52,-16.38,1.09), (1.79,-11.72,.829), 51, 2.05, (1.28,-11.9,1.49)),
    'Vela': lens('03 · Arrival', (5.44,-15.5,.73), (2.84,-8.96,.93), 48, 3.0, (2.54,-9.73,.8)),
}
sc.camera=shots['Hello']
sc.view_settings.exposure = .36
for area in (bpy.context.screen.areas if bpy.context.screen else []):
    if area.type=='VIEW_3D':
        area.spaces.active.region_3d.view_perspective='CAMERA'
        area.spaces.active.overlay.show_overlays=False
for image in bpy.data.images:
    if image.source=='FILE' and not image.packed_file:
        image.pack()
OUT.mkdir(parents=True,exist_ok=True)
WORK.mkdir(parents=True,exist_ok=True)
if args.save:
    bpy.context.preferences.filepaths.save_version=0
    sc.render.filepath='//../../../Previews/Cinema/Blender_Hello.png'
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'HuancuiLight.blend'), compress=True)
# The night setup is applied last, after the daylight masters are finished.
for name in (k for k in shots if k in args.shots):
    sc.camera=shots[name]
    rig.hide_render = body.hide_render = name == 'Vela'
    if name == 'Vela':
        glow.inputs['Threshold'].default_value = .95
        glow.inputs['Strength'].default_value = .54
        mist.inputs['Density'].default_value = .0027
        light('Tree wash', 'AREA', (4.74,3.0,4), (8,1,0), 278, (1,.38,.11), 2.35)
        light('Road wash', 'AREA', (-6.74,-2,4), (-3,-3,0), 290, (1,.51,.19), 2.35)
        light('Amber from behind', 'AREA', (1.37,-4.4,3.1), (2,-9,0), 257, (1,.43,.14), 1.15)
        sun.energy = .22
        sun.color = (.29,.52,1)
        wn.nodes['Background'].inputs[1].default_value = .115
        hue.inputs[2].default_value = (.35,.58,1,1)
        for obj in lights.objects:
            if obj.name.startswith('Soffit'):
                obj.data.energy *= 5
            if obj.name.startswith(('Bounce','Eyelight','Rim')):
                obj.data.energy = 0
        strip = light('Glancing light', 'AREA', (5.12,-8.9,4.8), (2,-8,0), 392, (1,.53,.21), 5.8)
        strip.shape = 'RECTANGLE'
        strip.size_y = .74
        strip = light('Cool street bounce', 'AREA', (.65,-10,4.1), (3,-8.6,.5), 320, (.32,.58,1), 4.6)
        strip.shape = 'RECTANGLE'
        strip.size_y = 1.2
        for x in (-.74,.74):
            src = root.matrix_world @ Vector((2.28,x,.59))
            lamp = light('LED dipped beam', 'SPOT', src, src+Vector((-.8,-4,-.7)), 104, (.72,.87,1), .07)
            lamp.spot_size = radians(42)
            lamp.spot_blend = .91
        for m in bpy.data.materials:
            if m.name.startswith(('Daytime lights', 'Lens light')):
                for n in m.node_tree.nodes:
                    if n.type == 'EMISSION':
                        n.inputs['Strength'].default_value = 16
                    elif n.type == 'BSDF_PRINCIPLED':
                        n.inputs['Emission Strength'].default_value = 16
        sc.view_settings.exposure = .30
    sc.render.filepath=str((WORK if args.draft else OUT)/('Blender_'+name+'.png'))
    print('Rendering',sc.render.filepath, flush=True)
    bpy.ops.render.render(write_still=True)
