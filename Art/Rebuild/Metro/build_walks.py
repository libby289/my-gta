"""Blender 5.3 background export for the separate pedestrian forecourts.
Each Court# FBX child uses the corresponding exit pivot in CampusMetro.
"""
import bpy
import json
import math
import struct
import sys
from pathlib import Path
from mathutils import Vector
import numpy as np

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from palette import HERE, PROJECT, OUT, PAVING
from build_metro import Kit, materials
import unity_assets

scratch=PROJECT/'FeicuiCampus/Logs/FrogPass/MetroStudy'
data=json.loads((scratch/'courts.json').read_text('utf8'))
grade=.036


def textured(name,src,alpha=False):
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    tree=mat.node_tree
    shader=tree.nodes.get('Principled BSDF')
    node=tree.nodes.new('ShaderNodeTexImage')
    node.location=(-460,330)
    node.image=bpy.data.images.load(str(src),check_existing=True)
    if not node.image.packed_file:
        node.image.pack()
    tree.links.new(node.outputs[0],shader.inputs['Base Color'])
    if alpha:
        tree.links.new(node.outputs[1],shader.inputs['Alpha'])
    shader.inputs['Roughness'].default_value=.76
    return mat


def top(p,tile,pts,z):
    p.solid(tile,[(x,y,z) for x,y in pts],[tuple(range(len(pts)))])


def tree_well(p,x,y):
    # Flush iron grille, an open central collar, and a low granite surround.
    b=p.box
    b('slate',x,y,.007,1.88,1.88,.048)
    b('gasket',x,y,.030,.86,.86,.013)
    for s in (-1,1):
        for dx,dy,a,c in [(0,.865*s,1.88,.15),(.865*s,0,.15,1.578)]:
            b('granite',x+dx,y+dy,.053,a,c,.07,.016)
        for dx,dy,a,c in [(0,.766*s,1.576,.044),(.766*s,0,.044,1.486),
                          (0,.394*s,.835,.039),(.394*s,0,.039,.749)]:
            b('ink',x+dx,y+dy,.045,a,c,.028)
        # Four combs meet the collar. Keep their ends disjoint even at the corners.
        for j in range(-10,11):
            t=j*.071
            length=.328 if abs(j)<6 else .359
            v=.744-length/2
            for dx,dy,w,d in [(t,v*s,.044,length),(v*s,t,length,.044)]:
                if w!=.044 and abs(j)>=6:
                    continue
                top(p,'steel',[(x+dx+a*w/2,y+dy+b*d/2) for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]],.051)
        for u in (-1,1):
            p.tube('steel',(x+.675*u,y+.766*s,.056),(x+.675*u,y+.766*s,.065),.015,6)


def ground(k,desc):
    p=Kit('Court'+k)
    p.section('Stonework')
    for tile,triangles in desc['faces'].items():
        for triangle in triangles:
            top(p,tile,triangle,grade)
    loop=desc['outer']
    signed=sum(x*y1-y*x1 for (x,y),(x1,y1) in zip(loop,loop[1:]))
    if signed<0:
        loop=loop[::-1]
    for a,b in zip(loop,loop[1:]):
        p.solid('slate',[(*a,-.012),(*b,-.012),(*b,grade),(*a,grade)],[(0,1,2,3)])
    p.section('Wayfinding')
    for ring in desc['ribs']:
        if len(ring)>2:
            p.prism('grip',[(x,y,grade-.001) for x,y in ring],(0,0,.007))
    for x,y,angle in desc['stops']:
        c=math.cos(math.radians(angle))*.095
        s=math.sin(math.radians(angle))*.095
        for i in range(-2,3):
            for j in range(-2,3):
                a,b=x+i*c-j*s,y+i*s+j*c
                p.tube('grip',(a,b,grade-.001),(a,b,grade+.008),.025,6)
    p.section('Tree grilles and equipment pads')
    for name,x,y,v in desc['items']:
        if name=='Tree':
            tree_well(p,x,y)
        if name=='Lamp':
            p.box('slate',x,y,.047,.46,.46,.039,.043)
            for a in (-.182,.182):
                for b in (-.182,.182):
                    p.tube('steel',(x+a,y+b,.064),(x+a,y+b,.077),.016,6)
    return p


def export(scene):
    objs=[]
    for k,desc in data['courts'].items():
        p=ground(k,desc)
        obj=p.object(p.name,p.sections.keys(),scene.collection)
        obj.data.calc_loop_triangles()
        print(p.name,len(obj.data.loop_triangles),'triangles',len(obj.data.materials),'materials')
        obj.select_set(True)
        objs.append(obj)
    bpy.context.view_layer.objects.active=objs[0]
    unity_assets.remap('MetroWalks',{m.name for o in objs for m in o.data.materials})
    bpy.ops.export_scene.fbx(filepath=str(OUT/'MetroWalks.fbx'),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
        use_triangles=True,mesh_smooth_type='OFF',path_mode='STRIP',bake_anim=False,add_leaf_bones=False)
    for i,obj in enumerate(objs):
        obj.location.x=(i-1)*58
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            v=area.spaces.active
            v.shading.color_type='TEXTURE'
            v.overlay.show_overlays=False
            v.region_3d.view_location=(0,5,0)
            v.region_3d.view_distance=120
            v.region_3d.view_rotation=Vector((0,.28,-1)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'MetroWalks.blend'),compress=True)


if __name__=='__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.unit_settings.system='METRIC'
    scene.name='Line 3 · station forecourts'
    materials()
    for name,_ in PAVING.values():
        textured(name,OUT.parent/'Roads'/(name+'_Albedo.png'))
    export(scene)
