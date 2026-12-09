"""Open the exterior source and render deterministic architectural study views."""
import argparse
from pathlib import Path
from math import cos, sin, tau
import sys

import bpy
from mathutils import Vector

HERE=Path(__file__).resolve().parent
OUTPUT=HERE.parents[2]/'Previews/Rebuild/Architecture'
CAMERAS={
    'library':('01-library', (18,-100,24), (0,1,8.9), 43, 315),
    'science':('02-science',(-42,-122,45),(0,1,13),46,290),
    'sport':('03-sport',(43,-58,25),(0,.2,6),47,158),
    'innovation':('04-engineering',(34,-52,21),(0,.2,7.15),44,140),
    'teach-8':('05-teaching-08',(46,-66,22),(0,0,7.4),45,158),
    'dorm-c':('06-residence-03',(35,-55,18),(0,0,8.3),44,142),
    'east-cafe':('07-canteen-04',(43,-60,19),(0,0,4.6),45,151),
    'west-cafe':('08-north-services',(40,-63,18),(0,0,5.4),45,157),
    'lakeside':('09-lakeside-bookshop',(17,-32,13),(0,0,3.1),41,74),
    'library-rear':('10-library-rear',(-47,91,34),(0,1,8.8),45,314),
    'library-entry':('11-library-entry',(-12,-23,4.25),(0,0,3.15),36,88),
}


def args():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--size',type=int,default=1400)
    parser.add_argument('--samples',type=int,default=32)
    parser.add_argument('--device',choices=['AUTO','CPU','CUDA','OPTIX'],default='CPU')
    parser.add_argument('buildings',nargs='*',choices=None)
    return parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])


def plan(view, offset=None):
    x,z,y=view
    return Vector((x,z,y))+(offset or Vector())


def mesh_object(collection,name,points,faces,material):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(points,[],faces)
    mesh.materials.append(material)
    obj=bpy.data.objects.new(name,mesh)
    collection.objects.link(obj)
    return obj


def point_at(obj, target):
    obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()


def simple_mat(name,color,roughness):
    material=bpy.data.materials.new(name)
    material.diffuse_color=(*color,1)
    material.use_nodes=True
    nodes=material.node_tree.nodes
    nodes.clear()
    shader=nodes.new('ShaderNodeBsdfPrincipled')
    output=nodes.new('ShaderNodeOutputMaterial')
    material.node_tree.links.new(shader.outputs[0],output.inputs['Surface'])
    shader.inputs['Base Color'].default_value=material.diffuse_color
    shader.inputs['Roughness'].default_value=roughness
    return material


def stage_setup(scene):
    stage=bpy.data.collections.new('Preview lighting and slate')
    scene.collection.children.link(stage)
    material=simple_mat('Preview · limestone plaza',(.375,.366,.328),.74)
    nodes=material.node_tree.nodes
    links=material.node_tree.links
    coord=nodes.new('ShaderNodeTexCoord')
    noise=nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value=2.8
    noise.inputs['Detail'].default_value=3.0
    links.new(coord.outputs['Object'],noise.inputs['Vector'])
    diffuse=nodes.new('ShaderNodeValToRGB')
    diffuse.color_ramp.elements[0].color=(.326,.326,.306,1)
    diffuse.color_ramp.elements[1].color=(.429,.410,.365,1)
    links.new(noise.outputs['Fac'],diffuse.inputs['Fac'])
    links.new(diffuse.outputs['Color'],next(node for node in nodes if node.type=='BSDF_PRINCIPLED').inputs['Base Color'])
    ground=mesh_object(stage,'Limestone stage',((-1,-1,-.05),(1,-1,-.05),(1,1,-.05),(-1,1,-.05)),((0,1,2,3),),material)
    light=bpy.data.lights.new('Late morning sun','SUN')
    light.energy=2.1
    light.color=(1.0,.91,.78)
    light.angle=.10
    key=bpy.data.objects.new('Late morning sun',light)
    stage.objects.link(key)
    key.location=plan((-80,-90,135))
    point_at(key,Vector())
    world=bpy.data.worlds.new('Hazy sky')
    world.use_nodes=True
    nodes=world.node_tree.nodes
    nodes.clear()
    background=nodes.new('ShaderNodeBackground')
    output=nodes.new('ShaderNodeOutputWorld')
    world.node_tree.links.new(background.outputs[0],output.inputs['Surface'])
    background.inputs[0].default_value=(.53,.68,.85,1)
    background.inputs[1].default_value=.56
    scene.world=world
    cam=bpy.data.cameras.new('Facade camera')
    camera=bpy.data.objects.new('Facade camera',cam)
    stage.objects.link(camera)
    camera.data.clip_end=2000
    scene.camera=camera
    return stage,ground,camera


def human_form(stage, origin, size, material):
    # Diagrammatic human-size markers in the preview only.
    offset=plan(origin)
    specs=((0,0,.83,.17,.33),(0,0,1.26,.21,.23),(0,0,1.638,.105,.120),
           (-.095,0,.44,.073,.42),(.095,.03,.44,.073,.42),(-.23,.024,1.11,.057,.29),(.23,.024,1.11,.057,.29))
    points=[]
    faces=[]
    for x,z,h,rad,vertical in specs:
        base=len(points)
        count=10
        for f in range(1,6):
            wa=-.5*tau/2+tau*.5*f/6
            for i in range(count):
                a=tau*i/count
                dr=rad*cos(wa)
                points.append(offset+plan(((x+cos(a)*dr)*size,(z+sin(a)*dr*.7)*size,(h+vertical*sin(wa))*size)))
        for row in range(4):
            for c in range(count):
                j=(c+1)%count
                i=base+row*count
                faces.append((i+c,i+j,i+j+count,i+c+count))
        faces.extend((tuple(base+i for i in range(count-1,-1,-1)),tuple(base+4*count+i for i in range(count))))
    asset=mesh_object(stage,'1.8 m scale figure',points,faces,material)
    for poly in asset.data.polygons:
        poly.use_smooth=True
    return asset


def main():
    cfg=args()
    scene=bpy.context.scene
    scene.render.engine='CYCLES'
    scene.cycles.samples=cfg.samples
    scene.cycles.use_denoising=True
    scene.cycles.max_bounces=5
    if cfg.device!='CPU':
        addon=bpy.context.preferences.addons.get('cycles')
        if addon:
            pref=addon.preferences
            for label in (('OPTIX','CUDA') if cfg.device=='AUTO' else (cfg.device,)):
                try:
                    pref.compute_device_type=label
                    pref.get_devices()
                    devices=[d for d in pref.devices if d.type==label]
                    if devices:
                        for device in pref.devices: device.use=device in devices
                        scene.cycles.device='GPU'
                        break
                except (ValueError,RuntimeError):
                    pass
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    scene.render.resolution_x=cfg.size
    scene.render.resolution_y=round(cfg.size*.548)
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    stage,ground,camera=stage_setup(scene)
    cast=(simple_mat('Scale figure · slate',(.087,.105,.133),.86),
          simple_mat('Scale figure · terracotta',(.296,.117,.064),.85))
    OUTPUT.mkdir(parents=True,exist_ok=True)
    for key in cfg.buildings or CAMERAS:
        id='library' if key.startswith('library-') else key
        group=bpy.data.collections['FCX_'+id]
        for collection in bpy.data.collections:
            if collection.name.startswith('FCX_'):
                collection.hide_render=(collection!=group)
        origin=next(obj for obj in group.objects if obj.type=='EMPTY')
        width,depth,height=origin['CampusLayout dimensions (W/D/H)']
        offset=origin.location.copy()
        name,eye,target,lens,plane=CAMERAS[key]
        if key=='library-entry':
            eye=(eye[0],eye[1]-depth/2,eye[2])
            target=(target[0],target[1]-depth/2,target[2])
        ground.location=offset
        ground.scale=(plane,plane,1)
        camera.location=plan(eye,offset)
        camera.data.lens=lens
        point_at(camera,plan(target,offset))
        figures=[]
        if key!='library-rear':
            for point,scale,mat in (((-width*.22,-depth/2-6.6,0),1,cast[0]),
                                   ((3.2,-depth/2-4.1,.60 if id=='library' else 0),.94,cast[1]),
                                   ((4.8,-depth/2-4.44,.45 if id=='library' else 0),1.03,cast[0])):
                if key=='library-entry' and point[0]<-7:
                    continue
                figures.append(human_form(stage,point,scale,mat))
                figures[-1].location=offset
        scene.render.filepath=str(OUTPUT/(name+'.png'))
        print('ARCH_RENDER',key,scene.render.filepath,flush=True)
        bpy.ops.render.render(write_still=True)
        for obj in figures:
            mesh=obj.data
            bpy.data.objects.remove(obj,do_unlink=True)
            bpy.data.meshes.remove(mesh)


if __name__=='__main__':
    main()
