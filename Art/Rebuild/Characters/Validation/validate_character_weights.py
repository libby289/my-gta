"""Validate the saved Blender body and the shipped FBX weight maps independently."""
import argparse
import json
from math import radians
from pathlib import Path
import sys

import bpy
from mathutils import Vector
import numpy as np


POSES = {
    'Walk': ((18, 0, -11), (-21, 0, 11), -23, -12, -26, 18, 23, 8, 5, -16),
    'Jump': ((-25, 0, -15), (-36, 0, 15), -37, -34, -31, -18, 47, 37, -9, -13),
    'Bicycle': ((-76, 0, -10), (-76, 0, 10), -24, -24, -52, -34, 58, 29, -8, 5),
    'Swim': ((-105, -12, -20), (41, 12, 20), -34, -49, 21, -12, 20, 27, 19, 19),
    'Phone': ((9, 0, -9), (-66, 0, -15), -12, -16, 0, 0, 3, 3, -2, -2),
}

EXPECTED_BONES = {'FC_' + label for label in ('Hips', 'Chest', 'Head', 'Pack',
    'Arm.L', 'Arm.R', 'Elbow.L', 'Elbow.R', 'Thigh.L', 'Thigh.R',
    'Knee.L', 'Knee.R', 'Foot.L', 'Foot.R')}
DESIGNS = ('Courier', 'Studio', 'Field', 'Track')


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def read_weight_map(obj, design):
    group_counts = {}
    influences = {group.index: group.name for group in obj.vertex_groups}
    worst = 0.0
    for vert in obj.data.vertices:
        total = 0.0
        present = 0
        for group in vert.groups:
            if group.weight <= 1e-6:
                continue
            name = influences[group.group]
            require(name in EXPECTED_BONES, f'{design}/{obj.name} has an unexpected weight group {name}')
            total += group.weight
            group_counts[name] = group_counts.get(name, 0) + 1
            present += 1
        require(1 <= present <= 4, f'{design}/{obj.name}: invalid bone count on vertex {vert.index}')
        worst = max(worst, abs(1-total))
    require(worst <= 1.4e-3, f'{design}/{obj.name} has unnormalized weights (max error {worst})')
    return group_counts, worst


def coordinates(data):
    array = np.empty(len(data.vertices)*3, dtype=np.float32)
    data.vertices.foreach_get('co', array)
    return array.reshape((-1,3))


def validate_source(blend):
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
    from build_characters import pose, rest_pose
    bpy.ops.wm.open_mainfile(filepath=str(blend))
    scene = bpy.context.scene
    summary = {}
    for design in DESIGNS:
        collection = scene.collection.children.get(design)
        require(collection is not None, f'{design} collection missing')
        rig = next(o for o in collection.objects if o.type == 'ARMATURE')
        require(set(rig.data.bones.keys()) == EXPECTED_BONES, f'{design}: body rig bones')
        rig.hide_set(False)
        rig.location = (0,0,0)
        rig.rotation_euler = (0,0,0)
        rig.scale = (1,1,1)
        actor = type('PoseTarget', (), {'rig': rig})()
        rest_pose(actor)
        objects = list(o for o in collection.objects if o.type=='MESH')
        union_counts = {}
        for obj in objects:
            require(obj.find_armature() is rig, f'{design}/{obj.name} not bound to its rig')
            counts, _ = read_weight_map(obj, design)
            for bone, count in counts.items():
                union_counts[bone] = union_counts.get(bone,0)+count
        require(all(union_counts.get(bone,0)>10 for bone in EXPECTED_BONES), f'{design} unused body joints')
        animated = {}
        for prefix in ('10 Continuous fitted jacket','15 Continuous fitted trousers',
                       '06 Finger and palm anatomy L','06 Finger and palm anatomy R',
                       '19 Canvas sneaker upper L','19 Canvas sneaker upper R'):
            obj = next(o for o in objects if o.name.startswith(prefix))
            reference = coordinates(obj.data)
            obj.data.calc_loop_triangles()
            edges = np.asarray([tuple(e.vertices) for e in obj.data.edges], dtype=np.int32)
            lengths = np.linalg.norm(reference[edges[:,0]]-reference[edges[:,1]],axis=1)
            animated[prefix] = (obj, reference, edges, lengths)
        poses = {}
        for key, angles in POSES.items():
            rest_pose(actor)
            pose(actor, 'Chest', x=27 if key=='Bicycle' else 62 if key=='Swim' else 5)
            pose(actor,'Head',x=-17 if key=='Bicycle' else -24 if key=='Swim' else 16 if key=='Phone' else -1)
            l_arm, r_arm, l_elbow, r_elbow, l_thigh, r_thigh, l_knee, r_knee, l_foot, r_foot = angles
            for name, euler in (('Arm.L',l_arm),('Arm.R',r_arm),('Elbow.L',(l_elbow,0,0)),('Elbow.R',(r_elbow,0,0)),
                    ('Thigh.L',(l_thigh,0,-3)),('Thigh.R',(r_thigh,0,3)),('Knee.L',(l_knee,0,0)),
                    ('Knee.R',(r_knee,0,0)),('Foot.L',(l_foot,0,0)),('Foot.R',(r_foot,0,0))):
                pose(actor,name,*euler)
            bpy.context.view_layer.update()
            graph = bpy.context.evaluated_depsgraph_get()
            largest_displacement = 0.0
            widest_edge_p99 = 0.0
            smallest_edge_p01 = 1.0
            for label, (obj, reference, edges, lengths) in animated.items():
                evaluated = obj.evaluated_get(graph)
                current = coordinates(evaluated.data)
                require(current.shape == reference.shape and np.isfinite(current).all(), f'{design}/{key}/{label} invalid deformed mesh')
                largest_displacement = max(largest_displacement, float(np.linalg.norm(current-reference,axis=1).max()))
                usable = lengths>.001
                ratios = np.linalg.norm(current[edges[:,0]]-current[edges[:,1]],axis=1)[usable]/lengths[usable]
                q01,q99 = np.quantile(ratios, [.01,.99])
                widest_edge_p99 = max(widest_edge_p99,float(q99))
                smallest_edge_p01 = min(smallest_edge_p01,float(q01))
                require(float(np.linalg.norm(current-reference,axis=1).max())<2.3 and ratios.max()<6,
                        f'{design}/{key}/{label} runaway deformation (max edge ratio {ratios.max():.3f})')
            require(largest_displacement>.1 and widest_edge_p99<2.3 and smallest_edge_p01>.26,
                    f'{design}/{key} unexpected deformation (edge percentiles {smallest_edge_p01:.3f}, {widest_edge_p99:.3f})')
            poses[key] = [round(largest_displacement,3),round(smallest_edge_p01,3),round(widest_edge_p99,3)]
        summary[design] = {'parts': len(objects), 'bone_coverage': union_counts, 'pose_data_m_p01_p99': poses}
        print(f'CHAR_SOURCE_OK {design} mesh_parts={len(objects)} poses={len(poses)}', flush=True)
    return summary


def validate_fbx(fbx_dir):
    summary = {}
    for design in DESIGNS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(fbx_dir / (design+'.fbx')),use_anim=False)
        rigs = [o for o in bpy.context.scene.objects if o.type=='ARMATURE']
        require(len(rigs)==1 and {b.name for b in rigs[0].data.bones} == EXPECTED_BONES, f'{design}: FBX rig')
        renderers = [o for o in bpy.context.scene.objects if o.type=='MESH']
        require({o.name for o in renderers}=={'FC_Body','FC_Bag','FC_Body_LOD1','FC_Bag_LOD1'}, f'{design}: FBX nodes')
        data = {}
        for obj in renderers:
            require(obj.find_armature()==rigs[0], f'{design}/{obj.name}: lost armature skin')
            groups, error = read_weight_map(obj, design)
            require(len(obj.data.color_attributes)>0 and len(obj.data.uv_layers)>0, f'{design}/{obj.name}: lost surface channels')
            if obj.name.startswith('FC_Body'):
                require(all(groups.get('FC_'+name,0)>5 for name in
                            ('Hips','Chest','Head','Arm.L','Elbow.L','Arm.R','Elbow.R','Thigh.L','Knee.L','Foot.L',
                             'Thigh.R','Knee.R','Foot.R')), f'{design}/{obj.name}: incomplete body coverage')
            else:
                require(groups.get('FC_Pack',0)>5, f'{design}/{obj.name}: bag lost pack weight')
            obj.data.calc_loop_triangles()
            data[obj.name] = {'vertices': len(obj.data.vertices), 'triangles':len(obj.data.loop_triangles),
                              'max_weight_sum_error':round(error,6)}
        summary[design] = data
        print(f'CHAR_FBX_OK {design} meshes={len(renderers)}', flush=True)
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--blend',type=Path,required=True)
    parser.add_argument('--fbx-dir',type=Path,required=True)
    parser.add_argument('--report',type=Path)
    args = parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    report = {'source':validate_source(args.blend),'fbx':validate_fbx(args.fbx_dir)}
    if args.report:
        args.report.write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    print('CHARACTER_WEIGHT_VALIDATION_PASS',flush=True)


if __name__=='__main__':
    main()
