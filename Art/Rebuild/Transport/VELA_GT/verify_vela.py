"""Reopen shipped and revised FBX in Blender and compare their imported transforms, meshes and materials."""
import argparse
from pathlib import Path
import sys

import bpy
from mathutils import Vector

sys.path.insert(0,str(Path(__file__).resolve().parent))
from vela_fbx_patch import TARGETS, compare_with_aperture, parse_fbx


def snapshot(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    assert bpy.ops.import_scene.fbx(filepath=str(path)) == {'FINISHED'}
    bpy.context.view_layer.update()
    report = {}
    for ob in bpy.context.scene.objects:
        hierarchy = []
        parent = ob.parent
        while parent:
            hierarchy.append(parent.name)
            parent = parent.parent
        transform = tuple(tuple(row) for row in ob.matrix_world)
        materials = tuple(m.name for m in ob.data.materials) if ob.type == 'MESH' else ()
        bounds = tuple(tuple(v) for v in ob.bound_box) if ob.type == 'MESH' else ()
        triangles = 0
        if ob.type == 'MESH':
            ob.data.calc_loop_triangles()
            triangles = len(ob.data.loop_triangles)
        report[ob.name] = (ob.type, hierarchy, transform, materials, bounds, triangles)
    debug = {ob.name: tuple(ob.matrix_world.translation) for ob in bpy.context.scene.objects
             if ob.name.startswith(('Door_', 'Carrier_','Wheel_'))}
    return report, debug


def verify(source_path, output_path):
    source, v0 = parse_fbx.parse(str(source_path))
    output, v1 = parse_fbx.parse(str(output_path))
    assert v0 == v1
    removed = compare_with_aperture(source, output)
    prior, _ = snapshot(source_path)
    updated, pivots = snapshot(output_path)
    assert prior.keys() == updated.keys()
    added = 0
    for node in prior:
        before, after = prior[node], updated[node]
        assert before[:4] == after[:4], f'Imported contract changed for {node}'
        if node not in TARGETS:
            assert before[4:] == after[4:], f'Original mesh or bounds changed for {node}'
            continue
        diff = after[-1]-before[-1]+(removed if node == "Body" else 0)
        assert diff > 0, node
        added += diff
        # New detail must stay in the envelope, with small allowances for trim already inside the car.
        bounds0 = [Vector(v) for v in before[4]]
        bounds1 = [Vector(v) for v in after[4]]
        for j in range(3):
            for agg in (min,max):
                allowance = .09 if node == "Cabin" and j == 0 else .004
                assert abs(agg(v[j] for v in bounds1)-agg(v[j] for v in bounds0)) < allowance, (node, j)
    for axle in ('FL','FR','RL','RR'):
        center = f'Carrier_{axle}_Export'
        roller = f'Wheel_{axle}_Export'
        assert updated[roller][1][0] == center
        assert tuple(pivots[roller]) == tuple(pivots[center])
        assert updated['Geometry_Carrier_'+axle][1][0] == center
        assert updated['Geometry_Wheel_'+axle][1][0] == roller
    for side in ('L','R'):
        assert updated['Geometry_Door_'+side][1][0] == 'Door_'+side+'_Export'
    assert 'Tail_Light' in updated and updated['Tail_Light'][3] == ('Vela_TailLight',)
    total = sum(record[-1] for record in updated.values())
    print(f'FBX reimport OK. {len(updated)} nodes, {sum(r[0]=="MESH" for r in updated.values())} meshes, '
          f'{total:,} triangles ({added:,} added, {removed:,} cleared inside the cabin).', flush=True)
    for pivot, coord in sorted(pivots.items()):
        print(f'{pivot}: {tuple(round(c, 4) for c in coord)} (Blender imported FBX axes)', flush=True)


if __name__=='__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('original',type=lambda p: Path(p).resolve())
    p.add_argument('candidate',type=lambda p: Path(p).resolve())
    args = p.parse_args(sys.argv[sys.argv.index('--')+1:])
    verify(args.original,args.candidate)
