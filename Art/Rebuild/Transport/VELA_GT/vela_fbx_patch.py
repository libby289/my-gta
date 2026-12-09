"""Append Blender detail triangles to the original binary FBX without changing its model contracts."""
from array import array
from collections import defaultdict
from hashlib import sha256
from math import isfinite

import bpy
from mathutils import Vector
from io_scene_fbx import encode_bin, parse_fbx

BASE_SHA256 = 'f5b4c0d9b46b9f073c174b4f4d97f247279841b860276d1aa3c8b402b2340247'
TARGETS = {'Body', 'Cabin', 'Geometry_Door_L', 'Geometry_Door_R'}


def child(node, name):
    return next(entry for entry in node.elems if entry.id == name)


def name(node):
    return node.props[1].split(b'\x00', 1)[0].decode()


def arrays(geometry):
    normal_layer = child(geometry, b'LayerElementNormal')
    material_layer = child(geometry, b'LayerElementMaterial')
    if [e.id for e in geometry.elems if e.id != b'Properties70'] != [b'GeometryVersion', b'Vertices',
                                         b'PolygonVertexIndex', b'Edges',
                                         b'LayerElementNormal', b'LayerElementMaterial', b'Layer']:
        raise ValueError('Unexpected mesh layers in '+name(geometry))
    assert child(normal_layer, b'MappingInformationType').props == [b'ByPolygonVertex']
    assert child(normal_layer, b'ReferenceInformationType').props == [b'IndexToDirect']
    assert child(material_layer, b'MappingInformationType').props == [b'ByPolygon']
    assert child(material_layer, b'ReferenceInformationType').props == [b'IndexToDirect']
    return (child(geometry, b'Vertices'), child(geometry, b'PolygonVertexIndex'), child(geometry, b'Edges'),
            child(normal_layer, b'Normals'), child(normal_layer, b'NormalsIndex'), child(material_layer, b'Materials'))


def format_geometry(root):
    nodes = {entry.props[0]: entry for entry in child(root, b'Objects').elems}
    connections = defaultdict(list)
    for entry in child(root, b'Connections').elems:
        kind, source, target, *_ = entry.props
        if kind == b'OO' and source in nodes:
            connections[target].append(nodes[source])
    for model_id, model in nodes.items():
        if model.id != b'Model' or name(model) not in TARGETS:
            continue
        geometry, = [n for n in connections[model_id] if n.id == b'Geometry']
        slots = [name(n) for n in connections[model_id] if n.id == b'Material']
        yield name(model), geometry, slots



def is_cockpit_cover(point, normal):
    x, y, z = point
    return -1.195 < x < .700 and abs(y) < .753 and .756 < z < .831 and normal.z > .90


def unpack_index(index):
    return ~index if index < 0 else index


def body_keep_faces(geometry, paint_slot):
    vertices, indices, _, _, _, slots = (e.props[0] for e in arrays(geometry))
    mask = [True]*len(slots)
    for i, slot in enumerate(slots):
        if slot != paint_slot:
            continue
        a, b, c = (unpack_index(idx)*3 for idx in indices[3*i:3*i+3])
        x = (vertices[a+1]+vertices[b+1]+vertices[c+1])/3
        y = -(vertices[a]+vertices[b]+vertices[c])/3
        z = (vertices[a+2]+vertices[b+2]+vertices[c+2])/3
        if not (-1.195 < x < .700 and abs(y) < .753 and .756 < z < .831):
            continue
        p, q, r = (Vector(vertices[index:index+3]) for index in (a,b,c))
        assert max(abs(v.x) for v in (p,q,r)) < .82, 'Cut reached the exterior shoulders'
        if is_cockpit_cover((x,y,z), (q-p).cross(r-p).normalized()):
            mask[i] = False
    assert 50 < mask.count(False) < 15000, 'Unexpected cabin trim size'
    return mask


def clear_body_fbx(geometry, paint_slot):
    mask = body_keep_faces(geometry, paint_slot)
    _, indices, edges, _, normal_ids, slots = arrays(geometry)
    edges_new = array(edges.props[0].typecode)
    edge_keys = set()
    indices_new = array(indices.props[0].typecode)
    normals_new = array(normal_ids.props[0].typecode)
    slots_new = array(slots.props[0].typecode)
    original_indices = indices.props[0]
    for i, keep in enumerate(mask):
        if not keep:
            continue
        face = original_indices[i*3:i*3+3]
        corners = [unpack_index(v) for v in face]
        for j in range(3):
            key = tuple(sorted((corners[j], corners[(j+1)%3])))
            if key not in edge_keys:
                edge_keys.add(key)
                edges_new.append(len(indices_new)+j)
        indices_new.extend(face)
        normals_new.extend(normal_ids.props[0][i*3:i*3+3])
        slots_new.append(slots.props[0][i])
    for entry, replacement in ((indices,indices_new),(edges,edges_new),(normal_ids,normals_new),(slots,slots_new)):
        entry.props[0] = replacement
    return mask.count(False)

def fbx_coords(value):
    # Original export_vela_unity.py rotated source +90 degrees about Z before writing local mesh coordinates.
    return -value.y, value.x, value.z


def append_pieces(geometry, slots, pieces, deps):
    vertices, indices, edges, normals, normal_index, materials = (e.props[0] for e in arrays(geometry))
    ntri = len(materials)
    for source in pieces:
        triangular_edges = set()
        evaluated = source.evaluated_get(deps)
        mesh = evaluated.to_mesh()
        try:
            mesh.calc_loop_triangles()
            world = evaluated.matrix_world.copy()
            origin = source.parent.matrix_world.translation if source.parent else Vector((0,0,0))
            normals_to_world = world.to_3x3().inverted().transposed()
            base = len(vertices)//3
            slot = slots.index(source['VELA FBX finish'])
            for v in mesh.vertices:
                coords = fbx_coords(world @ v.co - origin)
                assert all(map(isfinite, coords))
                vertices.extend(coords)
            for tri in mesh.loop_triangles:
                if tri.area < 1e-12:
                    continue
                face = tuple(base + i for i in tri.vertices)
                for i in range(3):
                    key = tuple(sorted((face[i],face[(i+1)%3])))
                    if key not in triangular_edges:
                        triangular_edges.add(key)
                        edges.append(len(indices)+i)
                indices.extend((face[0],face[1],~face[2]))
                for loop in tri.loops:
                    normal = (normals_to_world @ mesh.corner_normals[loop].vector).normalized()
                    assert .99 < normal.length < 1.01
                    normal_index.append(len(normals)//3)
                    normals.extend(fbx_coords(normal))
                materials.append(slot)
        finally:
            evaluated.to_mesh_clear()
    return len(materials)-ntri


_WRITERS = {'Z': 'int8', 'Y': 'int16', 'B': 'bool', 'C': 'char', 'I': 'int32', 'L': 'int64',
            'F': 'float32', 'D': 'float64', 'R': 'bytes', 'S': 'string', 'd': 'float64_array',
            'f': 'float32_array', 'i': 'int32_array', 'l': 'int64_array', 'b': 'bool_array', 'c': 'byte_array'}


def encode(parsed):
    node = encode_bin.FBXElem(parsed.id)
    for kind, value in zip(parsed.props_type, parsed.props):
        writer = getattr(node, 'add_'+_WRITERS[chr(kind)])
        writer(value)
    node.elems = [encode(entry) for entry in parsed.elems]
    return node


def compare(original, result):
    """Require exact tree equality except for appended geometry arrays in our four named meshes."""
    # Normalize a copy of the original static body against the documented aperture edit.
    additions = {geometry.props[0]: (model, arrays(geometry), len(slots))
                 for model, geometry, slots in format_geometry(original)}
    edited = set()

    def check(before, after, editable=None):
        assert before.id == after.id and before.props_type == after.props_type and len(before.elems) == len(after.elems)
        if before.id == b'Geometry' and before.props[0] in additions:
            model, allowed, slot_count = additions[before.props[0]]
            editable = {id(entry) for entry in allowed}
            new_vertex, new_index, new_edges, new_normals, new_normal_ids, new_slots = (e.props[0] for e in arrays(after))
            old_vertex, old_index, old_edges, old_normals, old_normal_ids, old_slots = (e.props[0] for e in allowed)
            assert len(new_index)==3*len(new_slots)==len(new_normal_ids)
            assert len(new_normals)%3 == len(new_vertex)%3 == 0
            assert all(0<=i<len(new_normals)//3 for i in new_normal_ids)
            assert all(0<=i<len(new_index) for i in new_edges)
            assert all(0<=i<slot_count for i in new_slots)
            assert all(len(old_vertex)//3<=(~i if i<0 else i)<len(new_vertex)//3 for i in new_index[len(old_index):])
            assert len(new_slots) > len(old_slots)
            edited.add(model)
        if editable and id(before) in editable:
            (old,), (new,) = before.props, after.props
            assert isinstance(old, array) and old == new[:len(old)]
        else:
            assert before.props == after.props, before.id
        for left, right in zip(before.elems, after.elems):
            check(left,right,editable)

    check(original,result)
    assert edited == TARGETS, edited
    print('Verified exact FBX node IDs, names, transforms, hierarchy, material connections and original mesh data outside the cockpit opening.', flush=True)


def compare_with_aperture(original, result):
    for model, geometry, slots in format_geometry(original):
        if model == 'Body':
            removed = clear_body_fbx(geometry, slots.index('Vela_Paint'))
    compare(original, result)
    return removed


def patch_fbx(source, destination, objects):
    assert sha256(source.read_bytes()).hexdigest() == BASE_SHA256, 'Use the original unpolished VELA_GT.fbx as the baseline'
    assert source.resolve() != destination.resolve(), 'Write a staged FBX separately from the baseline'
    original, version = parse_fbx.parse(str(source))
    modified, _ = parse_fbx.parse(str(source))
    assert version == 7400
    targets = defaultdict(list)
    for obj in objects:
        targets[obj['VELA FBX bucket']].append(obj)
    assert set(targets) == TARGETS
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    total = 0
    for model, geometry, slots in format_geometry(modified):
        if model == "Body":
            removed = clear_body_fbx(geometry, slots.index("Vela_Paint"))
            print(f"Body: cleared {removed:,} interior cover triangles", flush=True)
        count = append_pieces(geometry, slots, targets[model], deps)
        print(f'{model}: +{count:,} triangles', flush=True)
        total += count
    print(f'Total detail triangles: {total:,}', flush=True)
    tmp = destination.with_suffix('.tmp')
    try:
        # Preserve source file metadata. Blender's encoder normally writes constant FileId and CreationTime fields.
        write_timestamp = encode_bin._write_timedate_hack
        try:
            encode_bin._write_timedate_hack = lambda node: None
            encode_bin.write(str(tmp), encode(modified), version)
        finally:
            encode_bin._write_timedate_hack = write_timestamp
        verified, output_version = parse_fbx.parse(str(tmp))
        assert output_version == version
        compare_with_aperture(original, verified)
        tmp.replace(destination)
    finally:
        tmp.unlink(missing_ok=True)

