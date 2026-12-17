"""Blender 5.3 pass on the polished VELA GT. Export a left-hand-drive cabin with a pivotable rim.
Run after polish_vela.py with the complete polished scene open and -- --fbx <polished.fbx> --out <stage>.
The original FBX IDs, rig, lights, trim, bodywork and material assignments are retained.
"""
import argparse
from array import array
from copy import deepcopy
from pathlib import Path
import sys
import bpy
from mathutils import Vector
sys.path.insert(0, str(Path(__file__).resolve().parent))
import vela_fbx_patch as fbx

# The 5.3 exporter emits vertices in object order. Ranges refer to Cabin, checked before mutation.
# FBX +X is Unity's right. Blender's forward, left and up become +Y, -X and +Z in the file.
RIM = range(13153, 13865)
PARKED_GLYPHS = range(14681, 14725)
MOVES = ((13001,13105,.864), (13153,13865,.848), (13865,13985,.864),
         (14105,14831,.864), (17056,17536,.844))
COLUMN = .085

def compact(geometry, keep):
    layers = fbx.arrays(geometry)
    xyz, poly, _, normals, nidx, slots = (layer.props[0] for layer in layers)
    new_xyz, new_poly, edges, new_normals, new_nidx, new_slots = (array(x.props[0].typecode) for x in layers)
    verts, seen_normals, seen_edges = {}, {}, set()
    for triangle, slot in enumerate(slots):
        indices = [fbx.unpack_index(p) for p in poly[3*triangle:3*triangle+3]]
        assert len(set(i in RIM for i in indices)) == 1
        if not keep(indices[0]): continue
        start = len(new_poly)
        for corner, index in enumerate(indices):
            if index not in verts:
                verts[index] = len(new_xyz)//3
                new_xyz.extend(xyz[3*index:3*index+3])
            ni = nidx[3*triangle+corner]
            if ni not in seen_normals:
                seen_normals[ni] = len(new_normals)//3
                new_normals.extend(normals[3*ni:3*ni+3])
            new_nidx.append(seen_normals[ni])
            new_poly.append(~verts[index] if corner==2 else verts[index])
            pair = tuple(sorted((index, indices[(corner+1)%3])))
            if pair not in seen_edges:
                edges.append(start+corner)
                seen_edges.add(pair)
        new_slots.append(slot)
    for layer,buf in zip(layers,(new_xyz,new_poly,edges,new_normals,new_nidx,new_slots)):
        layer.props[0] = buf
    return len(new_slots)

def split_cabin(source, out):
    root, version = fbx.parse_fbx.parse(str(source))
    objects = fbx.child(root,b'Objects').elems
    links = fbx.child(root,b'Connections').elems
    model = next(o for o in objects if o.id==b'Model' and fbx.name(o)=='Cabin')
    _, geom, slots = next(g for g in fbx.format_geometry(root) if g[0]=='Cabin')
    verts,poly,_,_,_,mats = (a.props[0] for a in fbx.arrays(geom))
    assert len(verts)==19452*3 and len(mats)==35099 and version==7400
    assert all(.25<verts[3*i]<.60 and .02<verts[3*i+1]<.12 and .72<verts[3*i+2]<1.02 for i in RIM)
    for first,stop,dx in MOVES:
        for i in range(first,stop):
            assert verts[3*i] > .24
            verts[3*i] -= dx
            if i in RIM: verts[3*i+1] -= COLUMN
    wheel_model, wheel_geom = deepcopy(model), deepcopy(geom)
    ids = {model.props[0]: 800345710,geom.props[0]: 800345711}
    assert not set(ids.values()).intersection({o.props[0] for o in objects})
    for node,kind in ((wheel_model,b'Model'),(wheel_geom,b'Geometry')):
        node.props[0]=ids[node.props[0]]
        node.props[1]=b'VelaHandwheel\0\1'+kind
    wheel_count=compact(wheel_geom,lambda i:i in RIM)
    cabin_count=compact(geom,lambda i:i not in RIM and i not in PARKED_GLYPHS)
    assert 700 < wheel_count < 1800 and 0 < 35099-cabin_count-wheel_count < 100
    objects.extend([wheel_geom,wheel_model])
    for edge in list(links):
        if edge.props[0]!=b'OO' or not any(x in ids for x in edge.props[1:3]):continue
        copy = deepcopy(edge)
        for i in (1,2):
            copy.props[i]=ids.get(copy.props[i],copy.props[i])
        links.append(copy)
    defs=fbx.child(root,b'Definitions')
    fbx.child(defs,b'Count').props[0]+=2
    for obj in defs.elems:
        if obj.id==b'ObjectType' and obj.props[0] in (b'Model',b'Geometry'):
            fbx.child(obj,b'Count').props[0]+=1
    write_time=fbx.encode_bin._write_timedate_hack
    try:
        fbx.encode_bin._write_timedate_hack=lambda node:None
        fbx.encode_bin.write(str(out),fbx.encode(root),version)
    finally:
        fbx.encode_bin._write_timedate_hack=write_time
    copy, ver=fbx.parse_fbx.parse(str(out))
    old,_=fbx.parse_fbx.parse(str(source))
    other={o.props[0]:o for o in fbx.child(copy,b'Objects').elems}
    assert ver==version
    for obj in fbx.child(old,b'Objects').elems:
        if obj.props[0]!=geom.props[0]:assert obj==other[obj.props[0]]
    print(f'Verified: {wheel_count} steering triangles and {cabin_count} cabin triangles. All other nodes unchanged.')

def blend(out):
    scene=bpy.context.scene
    assert 'Steering wheel | flat-bottom grip' in bpy.data.objects
    group=bpy.data.collections.new('LHD • Steering rig')
    scene.collection.children.link(group)
    pivot=bpy.data.objects.new('VelaHandwheel',None)
    group.objects.link(pivot)
    pivot.location=(-.019,.424,.866)
    pivot.empty_display_type='ARROWS'
    pivot.empty_display_size=.09
    bpy.context.view_layer.update()
    # The binnacle lines were modelled as short separate curves in the base car.
    for ob in list(scene.objects):
        if ob.type not in ('MESH','CURVE','FONT'): continue
        is_rim = ob.name.startswith(('Steering wheel |','Steering badge'))
        dx=0
        if is_rim:dx=.848
        elif ob.name.startswith(('Cluster |','Instrument cluster |','Instrument binnacle')):dx=.864
        elif ob.name.startswith('Pedal |'):dx=.844
        elif ob.name.startswith('Dashboard OLED graphic'):
            c=sum((ob.matrix_world@Vector(v) for v in ob.bound_box),Vector())/8
            if c.y<-.23:dx=.864
        if not dx:continue
        world=ob.matrix_world.copy()
        world.translation+=Vector((-COLUMN if is_rim else 0,dx,0))
        if is_rim:ob.parent=pivot
        ob.matrix_world=world
    bpy.context.preferences.filepaths.save_version=0
    bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=str(out))

if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('--fbx',type=Path,required=True)
    ap.add_argument('--out',type=Path,required=True)
    args=ap.parse_args(sys.argv[sys.argv.index('--')+1:])
    args.out.mkdir(parents=True,exist_ok=True)
    assert args.fbx.resolve()!=(args.out/'VELA_GT.fbx').resolve()
    split_cabin(args.fbx,args.out/'VELA_GT.fbx')
    blend((args.out/'VELA_GT_Polished.blend').resolve())
