"""Render the same six Blender tree prototypes into a small cutout sheet for long views."""
import sys
from pathlib import Path
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from groves import *

bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=5
scene.cycles.use_denoising=False
scene.cycles.max_bounces=1
scene.cycles.transparent_max_bounces=28
scene.render.film_transparent=True
scene.render.image_settings.file_format='PNG'
scene.render.image_settings.color_mode='RGBA'
scene.render.resolution_x=2048
scene.render.resolution_y=1024
scene.render.resolution_percentage=100
scene.view_settings.view_transform='Standard'
scene.world=bpy.data.worlds.new('Diffuse daylight')
scene.world.color=(1.2,1.2,1.2)
m=leaves('JadeLeaf',ASSETS/'Nature/CampusFoliage.png')
# Bake albedo with a restrained crown-to-trunk gradient. URP supplies actual sun and fog.
nodes,links=m.node_tree.nodes,m.node_tree.links
texture=next(n for n in nodes if n.type=='TEX_IMAGE')
coord=nodes.new('ShaderNodeTexCoord')
z=nodes.new('ShaderNodeSeparateXYZ')
links.new(coord.outputs['Generated'],z.inputs[0])
gain=nodes.new('ShaderNodeMath')
gain.operation='MULTIPLY_ADD'
gain.inputs[1].default_value=.56
gain.inputs[2].default_value=.58
links.new(z.outputs['Z'],gain.inputs[0])
glow=nodes.new('ShaderNodeEmission')
links.new(texture.outputs['Color'],glow.inputs['Color'])
links.new(gain.outputs[0],glow.inputs['Strength'])
mix=nodes.new('ShaderNodeMixShader')
links.new(texture.outputs['Alpha'],mix.inputs[0])
links.new(nodes.new('ShaderNodeBsdfTransparent').outputs[0],mix.inputs[1])
links.new(glow.outputs[0],mix.inputs[2])
links.new(mix.outputs[0],nodes['Material Output'].inputs['Surface'])
for i in range(8):
    mesh=prototype(i if i<6 else (0 if i==6 else 4))
    obj=mesh.object('Tree '+str(i),scene.collection,[m])
    obj.scale=(1/SIDE,)*3
    obj.location=(i%4-1.5,0,i//4-.5-(.5/SIDE if i<6 else 0))
    if i>=6:obj.rotation_euler.x=pi*.5
bpy.ops.object.camera_add(location=(0,-7,0),rotation=(pi/2,0,0))
camera=scene.camera=bpy.context.object
camera.data.type='ORTHO'
camera.data.ortho_scale=4
scene.render.filepath=str(DEST/'JadeCanopy.png')
bpy.ops.render.render(write_still=True)
