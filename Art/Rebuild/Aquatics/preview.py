"""Read-only context render. No imported neighbour or render rig is saved in the source."""
import math
import re
import sys
from pathlib import Path
import bpy
from mathutils import Vector, Matrix

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
RB = ROOT/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild'
draft = '--draft' in sys.argv
out = ROOT/'FeicuiCampus/Logs/FrogPass/Aquatics325191847' if draft else HERE
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(HERE/'EastPool.blend'), load_ui=False, use_scripts=False)
sc = bpy.context.scene
for img in bpy.data.images:
    if img.source == 'FILE':
        print('packed',img.name,tuple(img.size),img.packed_file.size)
        assert img.packed_file and img.size[0]>0

def context_model(name,x,y):
    # Import in the detached Blender session, keeping the swimming pool at the origin.
    at = Matrix.Rotation(math.radians(.2104),4,'Z') @ Matrix.Translation((x-497,y-312.2,0))
    bpy.ops.import_scene.fbx(filepath=str(RB/(name+'.fbx')), use_anim=False, use_image_search=False)
    for obj in bpy.context.selected_objects:
        if obj.type!='MESH' or obj.name.endswith('_Collision'):
            obj.hide_render=True
            continue
        obj.matrix_world=at @ obj.matrix_world

context_model('Roads/CampusRoadNetwork',0,0)
context_model('Colleges/Fitness',498.817,352.699)
for mat in bpy.data.materials:
    if not mat.name.startswith(('FCX_','Road')):
        continue
    s=mat.node_tree.nodes.get('Principled BSDF')
    if not s: continue
    if mat.name.startswith('FCX_'):
        cfg=(RB/'Architecture/Materials'/(mat.name+'.mat')).read_text('utf8')
        rgb=re.search(r'_BaseColor: \{r: (.+?), g: (.+?), b: (.+?), a:',cfg)
        if rgb:
            s.inputs['Base Color'].default_value=(*[float(c)**2.2 for c in rgb.groups()],1)
        s.inputs['Roughness'].default_value=1-float(re.search(r'_Smoothness: (.*)',cfg)[1])
        s.inputs['Metallic'].default_value=float(re.search(r'_Metallic: (.*)',cfg)[1])
    else:
        image=mat.node_tree.nodes.new('ShaderNodeTexImage')
        image.image=bpy.data.images.load(str(RB/'Roads'/(mat.name+'_Albedo.png')))
        mat.node_tree.links.new(image.outputs[0],s.inputs['Base Color'])

sc.render.engine='CYCLES'
sc.cycles.device='CPU'
sc.cycles.samples=5 if draft else 16
sc.cycles.use_denoising=True
sc.cycles.max_bounces=4
sc.render.threads_mode='FIXED'
sc.render.threads=8
sc.render.resolution_percentage=56 if draft else 100
sc.render.image_settings.file_format='JPEG'
sc.render.image_settings.quality=94
sc.render.image_settings.color_mode='RGB'
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
sc.view_settings.exposure=.23
sc.world=bpy.data.worlds.new('Pool study')
sky=sc.world.node_tree
coord=sky.nodes.new('ShaderNodeTexCoord')
separate=sky.nodes.new('ShaderNodeSeparateXYZ')
sky.links.new(coord.outputs['Normal'],separate.inputs[0])
shade=sky.nodes.new('ShaderNodeValToRGB')
shade.color_ramp.elements[0].color=(.76,.87,1,1)
shade.color_ramp.elements[1].color=(.16,.34,.60,1)
sky.links.new(separate.outputs['Z'],shade.inputs[0])
sky.links.new(shade.outputs[0],sky.nodes['Background'].inputs['Color'])
sky.nodes['Background'].inputs['Strength'].default_value=.76
bpy.ops.object.light_add(type='SUN', location=(0,0,50))
sun=bpy.context.object
sun.data.energy=3.35
sun.data.color=(1,.847,.675)
sun.data.angle=.055
sun.rotation_euler=Vector((.585,.61,-.90)).to_track_quat('-Z','Y').to_euler()
bpy.ops.mesh.primitive_plane_add(size=640,location=(0,0,-.002))
grass=bpy.data.materials.new('Grass context')
bpy.context.object.data.materials.append(grass)
t=grass.node_tree
noise=t.nodes.new('ShaderNodeTexNoise')
coord=t.nodes.new('ShaderNodeTexCoord')
t.links.new(coord.outputs['Object'],noise.inputs[0])
noise.inputs['Scale'].default_value=2.1
noise.inputs['Detail'].default_value=6.
col=t.nodes.new('ShaderNodeValToRGB')
col.color_ramp.elements[0].color=(.039,.069,.029,1)
col.color_ramp.elements[1].color=(.27,.32,.104,1)
t.links.new(noise.outputs[0],col.inputs[0])
t.links.new(col.outputs[0],t.nodes['Principled BSDF'].inputs['Base Color'])
bpy.ops.object.camera_add()
sc.camera=bpy.context.object

def render(name,eye,look,lens,width,height):
    cam=sc.camera
    cam.location=eye
    cam.rotation_euler=(Vector(look)-Vector(eye)).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=lens
    cam.data.clip_end=300
    sc.render.resolution_x=width
    sc.render.resolution_y=height
    sc.render.filepath=str(out/(name+'.jpg'))
    bpy.ops.render.render(write_still=True)

render('Court',(32,-49,42),(0,1.7,0),38,1728,1240)
render('NorthGate',(3.7,28.02,1.69),(1.64,22.58,1.29),36,1600,916)
render('Coping',(9,12.6,2.27),(11.65,16.7,.50),43,1600,916)
render('Deck',(-6,-19.4,1.44),(3,21.4,1.37),38,1560,784)
