"""Assemble editable Blender exteriors and export one Unity FBX Model Prefab per plot.

Example from the repository root:
  blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Architecture/build_exteriors.py
"""
import argparse
import json
import os
from pathlib import Path
import re
import sys

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from facade_designs import Building, make_building
from facade_materials import blender_materials, textures
from facade_unity import fbx_meta, unity_surfaces

ROOT = HERE.parents[2]
PROJECT = ROOT / 'FeicuiCampus'
DEST = PROJECT / 'Assets/FeicuiCampus/Resources/Rebuild/Architecture'
LAYOUT = PROJECT / 'Assets/FeicuiCampus/Scripts/World/CampusLayout.cs'


def options():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--font', type=Path, help='Optional Chinese font used for baked sign geometry')
    argv = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    return parser.parse_args(argv)


def read_layout():
    pattern = re.compile(r'new CampusBuilding\("([^"]+)", "([^"]+)", "([^"]+)",\s*([^\n]+?),\s*CampusBuildingKind\.(\w+)\)')
    buildings = []
    for id, chinese, english, numeric_data, kind in pattern.findall(LAYOUT.read_text(encoding='utf-8-sig')):
        _, _, width, depth, height, yaw = (float(n.strip().rstrip('f')) for n in numeric_data.split(','))
        buildings.append(Building(id, chinese, english, width, depth, height, kind, yaw))
    if not buildings or len({b.id for b in buildings}) != len(buildings):
        raise RuntimeError('CampusLayout contains no buildings or has duplicate exterior IDs')
    return buildings


def sign_sculptor(font_path):
    fonts = Path(os.environ.get('WINDIR', 'C:/Windows')) / 'Fonts'
    primary_font = font_path or fonts / 'simhei.ttf'
    if not primary_font.exists():
        raise FileNotFoundError('Pass --font with a Chinese OpenType font to sculpt mesh signage.')
    main = bpy.data.fonts.load(str(primary_font))
    serif_path = fonts / 'simkai.ttf'
    serif_font = bpy.data.fonts.load(str(serif_path)) if serif_path.exists() else main

    def sign(geo, text, origin, height, material, *, max_span=None, serif=False):
        curve = bpy.data.curves.new('Outline · '+text,'FONT')
        curve.body = text
        curve.font = serif_font if serif else main
        curve.align_x = 'CENTER'
        curve.align_y = 'CENTER'
        curve.resolution_u = 3
        curve.extrude = .010
        obj = bpy.data.objects.new('Temporary font outlines',curve)
        bpy.context.scene.collection.objects.link(obj)
        evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
        mesh = evaluated.to_mesh()
        if not mesh or not mesh.vertices:
            raise ValueError(f'Could not convert sign {text!r} into mesh')
        mesh.calc_loop_triangles()
        limits = [(min(v.co[n] for v in mesh.vertices),max(v.co[n] for v in mesh.vertices)) for n in (0,1)]
        width, current_height = (v-u for u,v in limits)
        scale = height / current_height
        if max_span:
            scale = min(scale, max_span/width)
        x, z, up = origin
        center_x, center_y = ((u+v)*.5 for u,v in limits)
        points = [(x+(v.co.x-center_x)*scale,z-v.co.z*scale,up+(v.co.y-center_y)*scale) for v in mesh.vertices]
        for triangle in mesh.loop_triangles:
            if triangle.area > 1e-8:
                geo.face('Shell | sculpted lettering',material,[points[i] for i in triangle.vertices])
        evaluated.to_mesh_clear()
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.curves.remove(curve)
    return sign


def new_collection(parent, name):
    collection = bpy.data.collections.new(name)
    parent.children.link(collection)
    return collection


def author_offset(building_id, index):
    showcase = {'library':(0,0),'science':(146,0),'sport':(117,85),'innovation':(177,85)}
    if building_id in showcase:
        return (*showcase[building_id], 0)
    return ((index%6)*78.-96, (index//6)*52.+154, 0.)


def author_building(scene, group, b, geo, materials, offset):
    collection = new_collection(group,'FCX_'+b.id)
    origin = bpy.data.objects.new(b.chinese,None)
    collection.objects.link(origin)
    origin.empty_display_type='PLAIN_AXES'
    origin.empty_display_size=.6
    origin.location = offset
    origin['Building ID'] = b.id
    origin['CampusLayout dimensions (W/D/H)'] = (b.width,b.depth,b.height)
    origin['CampusLayout yaw'] = b.yaw
    origin['Export orientation'] = 'X = Blender X, depth = Blender Y, height = Blender Z'
    for name, faces in sorted(geo.parts.items()):
        obj = geo.object_for(name,faces,materials,collection)
        obj.parent = origin
    return collection


def export_building(scene, b, geo, materials):
    name = 'FCX_'+b.id
    path = DEST / (name+'.fbx')
    temporary = new_collection(scene.collection, 'Unity export')
    root = bpy.data.objects.new(name,None)
    temporary.objects.link(root)
    root.empty_display_type='PLAIN_AXES'
    exported = [root]
    breakdown = {}
    used = set()
    for prefix, node in (('Shell','Shell'),('Detail','Fittings'),('Glass','Canopy')):
        faces = [face for part, elements in geo.parts.items() if part.startswith(prefix+' | ') for face in elements]
        if not faces:
            continue
        child = geo.object_for(node,faces,materials,temporary)
        child.parent = root
        exported.append(child)
        used.update(face[0] for face in faces)
        child.data.calc_loop_triangles()
        breakdown[node] = len(child.data.loop_triangles)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in exported:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,axis_forward='-Z',axis_up='Y',
                             apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,
                             object_types={'EMPTY','MESH'},mesh_smooth_type='OFF',bake_anim=False,
                             use_mesh_modifiers=False,embed_textures=False,path_mode='STRIP')
    fbx_meta(PROJECT,path,used)
    for obj in reversed(exported):
        bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.collections.remove(temporary)
    return breakdown, len(used)


def main():
    args=options()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    scene.name='Feicui Campus · exterior models'
    scene.unit_settings.system='METRIC'
    scene.unit_settings.length_unit='METERS'
    DEST.mkdir(parents=True,exist_ok=True)
    textures(DEST/'Textures')
    materials=blender_materials(DEST/'Textures')
    unity_surfaces(PROJECT,DEST)
    buildings=read_layout()
    sign=sign_sculptor(args.font)
    major={'library','science','sport','innovation'}
    groups={name:new_collection(scene.collection,name) for name in (
        '01 · Library, science, sport and engineering','02 · Teaching blocks',
        '03 · Student residences','04 · Dining, arts and services')}
    index=0
    stats={}
    for b in buildings:
        geometry=make_building(b,sign)
        if b.id in major:
            group = '01 · Library, science, sport and engineering'
        elif b.kind=='Lecture':
            group = '02 · Teaching blocks'
        elif b.kind=='Residence':
            group = '03 · Student residences'
        else:
            group = '04 · Dining, arts and services'
        author_building(scene,groups[group],b,geometry,materials,author_offset(b.id,index))
        if b.id not in major:
            index+=1
        counts, slots=export_building(scene,b,geometry,materials)
        stats[b.id]={'Chinese':b.chinese,'Width':b.width,'Depth':b.depth,'Height':b.height,'Yaw':b.yaw,
                     'Triangles':counts,'Materials':slots}
        print(f"ARCH_EXPORT {b.id} {sum(counts.values()):,} tris / {slots} materials",flush=True)
    (HERE/'inventory.json').write_text(json.dumps(stats,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    bpy.data.orphans_purge(do_recursive=True)
    for workspace in bpy.data.workspaces:
        for screen in workspace.screens:
            for area in screen.areas:
                if area.type=='VIEW_3D':
                    view=area.spaces.active
                    view.shading.color_type='MATERIAL'
                    view.clip_end=3000
                    view.region_3d.view_location=(12,98,6)
                    view.region_3d.view_distance=366
                    view.region_3d.view_rotation=Vector((-1.05,.55,-1.40)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Feicui_Exteriors.blend'),compress=True)


if __name__ == '__main__':
    main()
