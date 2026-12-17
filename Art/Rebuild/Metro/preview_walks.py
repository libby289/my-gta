"""Read-only Blender assembly for line-of-sight checks, not exported. Mirrors FestivalCheck 26."""
from pathlib import Path
import json
import sys
import math
import re
import struct
import bpy
import numpy as np
from mathutils import Vector

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from palette import HERE,PROJECT,OUT
from build_walks import data, textured, scratch
from build_metro import Kit

props=OUT.parent/'Props'
nature=OUT.parent/'Nature'


def plant(shape,mat):
    blob=(nature/(shape+'LOD0.bytes')).read_bytes()
    magic,n,m=struct.unpack_from('<III',blob)
    assert magic==0x314D4346
    v=np.frombuffer(blob,dtype='<f4',offset=12,count=n*8).reshape(n,8)
    idx=np.frombuffer(blob,dtype='<u2',offset=12+n*32).reshape(-1,3)
    mesh=bpy.data.meshes.new(shape)
    mesh.from_pydata(v[:,[0,2,1]].tolist(),[],idx[:,::-1].tolist())
    mesh.materials.append(mat)
    uv=mesh.uv_layers.new()
    for loop in mesh.loops:
        uv.data[loop.index].uv=v[loop.vertex_index,6:8]
    mesh.update()
    return mesh,max(v[:,1])


def read_mesh(name,src,mat):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.import_scene.fbx(filepath=str(src/(name+'.fbx')),use_image_search=False,use_anim=False)
    obj,=list(bpy.context.selected_objects)
    mesh=obj.data.copy()
    mesh.transform(obj.matrix_world)
    if mat:
        mesh.materials.clear()
        mesh.materials.append(mat)
    bpy.data.objects.remove(obj,do_unlink=True)
    return mesh


def local(point,origin):
    x,y,yaw=origin
    s,c=math.sin(math.radians(yaw)),math.cos(math.radians(yaw))
    dx,dy=point[0]-x,point[1]-y
    return c*dx-s*dy,s*dx+c*dy


def compose(scene,k):
    desc=data['courts'][k]
    sx,sy,yaw=desc['site']
    for obj in list(scene.objects):
        if obj.name!='Court'+k:
            bpy.data.objects.remove(obj,do_unlink=True)
        else:
            obj.location.x=0
    with bpy.data.libraries.load(str(HERE/'Metro.blend')) as (a,b):
        b.collections=['MetroPavilion','MetroExit'+k]+(['MetroWalk'] if k=='3' else [])
    for layer in b.collections:
        scene.collection.children.link(layer)
        layer.hide_render=False
        for obj in layer.objects:
            if layer.name=='MetroWalk':
                obj.location=(*local((153.7,-407.75),desc['site']),0)
                obj.rotation_euler.z=math.radians(yaw+17)
            else:
                obj.location.x=0
    atlas=textured('Furnishing',props/'Props_Albedo.png')
    foliage=textured('Foliage',nature/'CampusFoliage.png',True)
    foliage.surface_render_method='DITHERED'
    plants={name:plant(name,foliage) for name in ['BroadleafA','BroadleafB','Shrub']}
    objects={name:read_mesh(tag,props,atlas) for name,tag in [('Bench','Bench'),('Lamp','StreetLamp'),('Bin','WastePair')]}
    s,c=math.sin(math.radians(yaw)),math.cos(math.radians(yaw))
    for name,x,y,val in desc['items']:
        if name in ('Tree','Shrub'):
            kind=1 if name=='Tree' else 2
            a,b=round((sx+x*c+y*s)*32),round((sy-x*s+y*c)*32)
            h=(a*0x8DA6B343 ^ b*0xD8163841 ^ (kind+1)*0xCB1AB31F)&0xFFFFFFFF
            h^=h>>16
            h=h*0x7FEB352D&0xFFFFFFFF
            h^=h>>15
            objmesh,height=plants[('BroadleafB' if h&1 else 'BroadleafA') if kind==1 else 'Shrub']
            obj=bpy.data.objects.new(name,objmesh)
            scale=val/height
            w=scale*(.91+((h>>3)&31)*.20/31)
            obj.scale=(w,w,scale)
            obj.rotation_euler.z=math.radians(yaw-(h>>8)/16777216*360)
        else:
            obj=bpy.data.objects.new(name,objects[name])
            obj.rotation_euler.z=math.radians(-val)
        obj.location=(x,y,.036 if name!='Shrub' else 0)
        scene.collection.objects.link(obj)
    # Use only the already generated survey surfaces as a context layer.
    test=Kit('Context')
    for tile,faces in data['context'][k].items():
        test.section(tile)
        for tri in faces:
            material='slate' if tile=='road' else tile
            h={'road':.024,'slabs':.045,'sand':.052}[tile]
            test.solid(material,[(x,y,h) for x,y in tri],[(0,1,2)])
    test.object('Existing context',test.sections.keys(),scene.collection)
    if k=='3':
        fence=read_mesh('PerimeterFence6m', OUT.parent/'Civil',None)
        shoreline=(PROJECT/'FeicuiCampus/Assets/FeicuiCampus/Scripts/World/CampusOsmShoreline.cs').read_text('utf8')
        pts=[tuple(map(float,q)) for q in re.findall(r'Vector2\(([-.\d]+)f, ([-.\d]+)f\)',shoreline.split('Boundary =')[1].split('};')[0])]
        for a,b in zip(pts,pts[1:]):
            if math.dist(a,(sx,sy))>45 or a[0]<159 or b[0]<159:
                continue
            p,q=Vector(local(a,desc['site'])),Vector(local(b,desc['site']))
            d=(q-p).normalized()
            for r in range(0,math.ceil((q-p).length),6):
                obj=bpy.data.objects.new('Existing fence',fence)
                obj.location=(*(p+d*r),0)
                obj.rotation_euler.z=math.atan2(-d.x,d.y)
                obj.scale.y=min(1,((q-p).length-r)/6)
                scene.collection.objects.link(obj)


def render(k):
    bpy.ops.wm.open_mainfile(filepath=str(HERE/'MetroWalks.blend'),load_ui=False)
    scene=bpy.context.scene
    compose(scene,k)
    bpy.ops.mesh.primitive_plane_add(size=320)
    ground=bpy.context.object
    mat=textured('Preview turf', OUT.parent.parent/'Surfaces/Grass_Color.jpg')
    for loop in ground.data.uv_layers.active.data:
        loop.uv*=320/4.6
    tree=mat.node_tree
    tint=tree.nodes.new('ShaderNodeMixRGB')
    tint.blend_type='MULTIPLY'
    tint.inputs[0].default_value=1
    tint.inputs[2].default_value=(.288,.509,.227,1)
    tree.links.new(tree.nodes['Image Texture'].outputs[0],tint.inputs[1])
    tree.links.new(tint.outputs[0],tree.nodes['Principled BSDF'].inputs['Base Color'])
    ground.data.materials.append(mat)
    world=bpy.data.worlds.new('Cool sky')
    world.use_nodes=True
    world.node_tree.nodes['Background'].inputs[0].default_value=(.64,.814,1,1)
    world.node_tree.nodes['Background'].inputs[1].default_value=.77
    scene.world=world
    bpy.ops.object.light_add(type='SUN')
    sun=bpy.context.object
    sun.data.energy=3.3
    sun.data.angle=.095
    sun.rotation_euler=Vector((.48,.34,-.8)).to_track_quat('-Z','Y').to_euler()
    bpy.ops.object.camera_add()
    scene.camera=cam=bpy.context.object
    scene.render.engine='CYCLES'
    scene.cycles.samples=6
    scene.cycles.max_bounces=3
    scene.cycles.transparent_max_bounces=12
    scene.cycles.use_denoising=True
    scene.render.resolution_percentage=100
    scene.render.resolution_x,scene.render.resolution_y=1120,630
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    for suffix,pos,target,fov in [
            ('front',(5.4,-9.3,2.45),(.25,.5,2.15),47),
            ('view',*{'1':((-13,-21,26),(5.2,1,.6),51),
                       '2':((-16,-22,21),(-7,1.9,0),48),
                       '3':((27,-6,24),(2.5,9.65,0),48)}[k])]:
        cam.location=pos
        cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
        cam.data.sensor_fit='VERTICAL'
        cam.data.lens=cam.data.sensor_height/(2*math.tan(math.radians(fov/2)))
        scene.render.filepath=str(scratch/(k+suffix+'.png'))
        bpy.ops.render.render(write_still=True)


for key in ['3','2','1']:
    render(key)
