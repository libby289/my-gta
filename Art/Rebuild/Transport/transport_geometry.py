"""Mesh, material and export tools for the original Feicui Campus transport assets.

Specifications are written as (right, height, forward) in metres. Blender stores
those coordinates as (-right, -forward, height). All source parts stay editable.
"""
from dataclasses import dataclass
from math import cos, pi, radians, sin
from pathlib import Path
import uuid

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.geometry import interpolate_bezier

REPO = Path(__file__).resolve().parents[3]
ART = Path(__file__).resolve().parent
ASSETS = REPO / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Transport'
PREVIEWS = REPO / 'Previews/Rebuild/Transport'


def xyz(point):
    x, height, forward = point
    return Vector((-x, -forward, height))


def srgb(hex_rgb):
    return tuple(int(hex_rgb[i:i+2], 16) / 255 for i in (0, 2, 4))


def linear(rgb):
    return tuple(c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in rgb)


@dataclass(frozen=True)
class Finish:
    hex_rgb: str
    rough: float
    metallic: float = 0
    emission: float = 0
    alpha: float = 1
    coat: float = 0


FINISHES = {
    'ShuttlePaint': Finish('3A827B', .30, .25, coat=.34),
    'BicyclePaint': Finish('329B91', .30, .16, coat=.32),
    'DeepJade': Finish('215652', .34, .18, coat=.23),
    'Ivory': Finish('EAE3CF', .32, .11, coat=.29),
    'Ink': Finish('213338', .47, .12),
    'DarkMetal': Finish('3C5052', .32, .63),
    'Alloy': Finish('ABBFC2', .28, .72),
    'Brass': Finish('C99E5F', .33, .50),
    'Rubber': Finish('22292C', .63),
    'Tread': Finish('30373A', .55),
    'Black': Finish('151E21', .42),
    'Fabric': Finish('727E68', .77),
    'Leather': Finish('895637', .59),
    'Stitch': Finish('C39B68', .61),
    'Glass': Finish('9ED1CC', .19, .08, alpha=.16),
    'Solar': Finish('17313B', .37, .23),
    'Mirror': Finish('C5D9DC', .11, .90),
    'WarmLED': Finish('FFEBC6', .24, emission=1.30),
    'Display': Finish('80DCC0', .35, emission=.80),
    'BrakeLens': Finish('D82E36', .25, .05, emission=.50),
    'Reflector': Finish('DD573B', .35, .17, emission=.13),
    'Amber': Finish('F2AD4F', .35, .16, emission=.18),
}
MATERIAL_PREFIX = 'FC_'


def collection(name):
    group = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(group)
    return group


def material(key):
    name = MATERIAL_PREFIX + key
    if existing := bpy.data.materials.get(name):
        return existing
    spec = FINISHES[key]
    rgb = linear(srgb(spec.hex_rgb))
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, spec.alpha)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    shader = nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = (*rgb, 1)
    shader.inputs['Metallic'].default_value = spec.metallic
    shader.inputs['Roughness'].default_value = spec.rough
    shader.inputs['Coat Weight'].default_value = spec.coat
    shader.inputs['Coat Roughness'].default_value = .21
    shader.inputs['Emission Color'].default_value = (*rgb, 1)
    shader.inputs['Emission Strength'].default_value = spec.emission
    if spec.alpha < 1:
        nodes.get('Material Output').location = (360, 80)
        layer = nodes.new('ShaderNodeMixShader')
        layer.location = (130, 80)
        layer.inputs[0].default_value = spec.alpha
        transparent = nodes.new('ShaderNodeBsdfTransparent')
        transparent.location = (-120, 210)
        transparent.inputs[0].default_value = (.86, .95, .96, 1)
        mat.node_tree.links.new(transparent.outputs[0], layer.inputs[1])
        mat.node_tree.links.new(shader.outputs[0], layer.inputs[2])
        mat.node_tree.links.new(layer.outputs[0], nodes.get('Material Output').inputs[0])
    return mat


# Author the FBX below a single basis node. Baked FBX space transforms disturb
# mesh-to-mesh parenting, so encode the metre-scale local axes here.
EXPORT_LOCAL = Matrix.Rotation(-pi/2, 4, 'X') @ Matrix.Rotation(pi, 4, 'Z')


def empty(group, name, center):
    obj = bpy.data.objects.new(name, None)
    group.objects.link(obj)
    obj.location = xyz(center)
    obj.empty_display_type = 'PLAIN_AXES'
    obj.empty_display_size = .055
    return obj


def attach(obj, parent):
    bpy.context.view_layer.update()
    world = obj.matrix_world.copy()
    obj.parent = parent
    obj.matrix_world = world


class Parts:
    def __init__(self, group, name, center=(0, 0, 0)):
        self.group = group
        self.center = center
        self.pivot = empty(group, name + ' source', center)
        self.objects = []

    def add(self, obj, key):
        obj.data.materials.append(material(key))
        obj.parent = self.pivot
        obj.matrix_parent_inverse = Matrix.Translation(-xyz(self.center))
        self.objects.append(obj)
        return obj

    def mesh(self, name, key, points, faces, smooth=False, closed=True):
        data = bpy.data.meshes.new(name)
        data.from_pydata([xyz(point) for point in points], [], faces)
        data.update()
        if closed:
            mesh = bmesh.new()
            mesh.from_mesh(data)
            bmesh.ops.recalc_face_normals(mesh, faces=list(mesh.faces))
            mesh.to_mesh(data)
            mesh.free()
        for face in data.polygons:
            face.use_smooth = smooth
        obj = bpy.data.objects.new(name, data)
        self.group.objects.link(obj)
        return self.add(obj, key)

    @staticmethod
    def bevel(obj, width, segments=2, weighted=True):
        if width > 0:
            bevel = obj.modifiers.new('Tool radius', 'BEVEL')
            bevel.width = width
            bevel.segments = segments
            bevel.affect = 'EDGES'
            bevel.harden_normals = True
        if weighted:
            normal = obj.modifiers.new('Panel normals', 'WEIGHTED_NORMAL')
            normal.keep_sharp = True
            normal.weight = 40
        return obj

    def box(self, name, key, center, size, bevel=.008, pitch=0, yaw=0, roll=0, segments=2):
        x, h, f = (d / 2 for d in size)
        obj = self.mesh(name, key, [(-x,-h,-f), (x,-h,-f), (x,h,-f), (-x,h,-f),
            (-x,-h,f), (x,-h,f), (x,h,f), (-x,h,f)],
            [(0,1,2,3), (4,7,6,5), (0,4,5,1), (3,2,6,7), (0,3,7,4), (1,5,6,2)], True)
        obj.location = xyz(center)
        obj.rotation_euler = (radians(pitch), -radians(roll), -radians(yaw))
        return self.bevel(obj, bevel, segments)

    def tube(self, name, key, points, radius, sides=9, closed=False, cap=True):
        # Make a smooth, compact swept mesh. Parallel-transport a radial basis at every ring.
        centers = [Vector(point) for point in points]
        radii = [radius] * len(centers) if isinstance(radius, (float, int, tuple)) else radius
        vertices = []
        normal = None
        for index, center in enumerate(centers):
            incoming = (center - centers[index - 1]).normalized() if index or closed else Vector()
            outgoing = ((centers[(index + 1) % len(centers)] - center).normalized()
                        if index + 1 < len(centers) or closed else Vector())
            tangent = (incoming + outgoing).normalized()
            if normal is None or abs(normal.dot(tangent)) > .99:
                normal = Vector((1, 0, 0)) if abs(tangent.x) < .89 else Vector((0, 1, 0))
            normal = (normal - tangent * normal.dot(tangent)).normalized()
            transverse = tangent.cross(normal)
            rad = radii[index]
            a, b = rad if isinstance(rad, tuple) else (rad, rad)
            for side in range(sides):
                theta = 2 * pi * side / sides
                vertices.append(tuple(center + normal * (a * cos(theta)) + transverse * (b * sin(theta))))
        faces = ring_faces(len(centers), sides, closed, cap)
        return self.mesh(name, key, vertices, faces, True, closed or cap)

    def cylinder(self, name, key, a, b, radius, sides=16):
        return self.tube(name, key, [a, b], radius, sides)

    def turn(self, name, key, center, profile, steps=48, start=0, sweep=360, axis='x'):
        # Revolve a closed axial/radial profile. Section ends are capped on partial turns.
        rings = steps if sweep == 360 else steps + 1
        vertices = []
        cx, ch, cf = center
        for index in range(rings):
            angle = radians(start + sweep * index / steps)
            for offset, radius in profile:
                if axis == 'x':
                    vertices.append((cx + offset, ch + cos(angle) * radius, cf + sin(angle) * radius))
                else:
                    vertices.append((cx + sin(angle) * radius, ch + cos(angle) * radius, cf + offset))
        return self.mesh(name, key, vertices, ring_faces(rings, len(profile), sweep == 360), True)

    def loft(self, name, key, levels, steps=5, bevel=0):
        vertices = []
        for h, half_width, back, front, radius in levels:
            vertices.extend((x, h, f) for x, f in rounded_outline(half_width, back, front, radius, steps))
        obj = self.mesh(name, key, vertices, ring_faces(len(levels), 4*(steps+1)), True)
        return self.bevel(obj, bevel) if bevel else obj

    def plate(self, name, key, outline, axis, inner, outer, bevel=0):
        if axis == 'x':
            vertices = [(plane, h, f) for plane in (inner, outer) for h, f in outline]
        else:
            vertices = [(x, h, plane) for plane in (inner, outer) for x, h in outline]
        obj = self.mesh(name, key, vertices, ring_faces(2, len(outline)), bool(bevel))
        return self.bevel(obj, bevel) if bevel else obj

    def label(self, value, key, center, size, normal=(0, 0, 1), spacing=1.11):
        data = bpy.data.curves.new(value, 'FONT')
        data.body = value
        data.align_x = 'CENTER'
        data.align_y = 'CENTER'
        data.resolution_u = 5
        data.size = size
        data.space_character = spacing
        obj = bpy.data.objects.new(value, data)
        self.group.objects.link(obj)
        obj.location = xyz(center)
        face = xyz(normal).normalized()
        right = Vector((0, 0, 1)).cross(face).normalized()
        up = face.cross(right)
        obj.rotation_euler = Matrix((right, up, face)).transposed().to_euler()
        return self.add(obj, key)


def ring_faces(rings, sides, loop=False, cap=True):
    faces = []
    for ring in range(rings if loop else rings-1):
        following = (ring + 1) % rings
        for side in range(sides):
            nxt = (side + 1) % sides
            faces.append((ring*sides+side, ring*sides+nxt, following*sides+nxt, following*sides+side))
    if not loop and cap:
        faces.extend((tuple(reversed(range(sides))), tuple(range((rings-1)*sides, rings*sides))))
    return faces


def rounded_outline(half_width, back, front, radius, steps):
    points = []
    for corner, (x, f) in enumerate(((half_width-radius, front-radius), (-half_width+radius, front-radius),
                                      (-half_width+radius, back+radius), (half_width-radius, back+radius))):
        for step in range(steps + 1):
            theta = pi / 2 * (corner + step / steps)
            points.append((x + radius * cos(theta), f + radius * sin(theta)))
    return points


def arc(center, radius, start, sweep, steps, axis='x'):
    x, h, f = center
    angles = [radians(start + sweep * index / steps) for index in range(steps+1)]
    if axis == 'x':
        return [(x, h + radius * cos(t), f + radius * sin(t)) for t in angles]
    return [(x + radius * sin(t), h + radius * cos(t), f) for t in angles]


def bezier(a, b, c, d, steps=9):
    return [tuple(point) for point in interpolate_bezier(Vector(a), Vector(b), Vector(c), Vector(d), steps)]


def spindle(x, center, theta, radius):
    return (x, center[1] + cos(theta) * radius, center[2] + sin(theta) * radius)


def duplicate_parts(parts, parent, rotation_degrees):
    for source in parts.objects:
        obj = source.copy()
        obj.name = source.name + ' linked'
        parts.group.objects.link(obj)
        obj.parent = parent
        obj.matrix_parent_inverse = Matrix.Rotation(radians(rotation_degrees), 4, 'Z') @ Matrix.Translation(-xyz(parts.center))


def pack_mesh(group, name, part, parent, center):
    """Combine evaluated source meshes by motion anchor, preserving material slots and split normals."""
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    positions, faces, normals, material_slots, face_materials = [], [], [], [], []
    for source in part.objects:
        evaluated = source.evaluated_get(graph)
        data = evaluated.to_mesh()
        if not data or not data.polygons:
            evaluated.to_mesh_clear()
            continue
        data.calc_loop_triangles()
        offset = len(positions)
        inverse_pivot = Matrix.Translation(-xyz(part.center))
        matrix = EXPORT_LOCAL @ inverse_pivot @ evaluated.matrix_world
        nmat = matrix.to_3x3().inverted().transposed()
        positions.extend(matrix @ vertex.co for vertex in data.vertices)
        for triangle in data.loop_triangles:
            finish = data.materials[triangle.material_index]
            if finish not in material_slots:
                material_slots.append(finish)
            faces.append(tuple(offset + i for i in triangle.vertices))
            face_materials.append(material_slots.index(finish))
            normals.extend((nmat @ data.corner_normals[i].vector).normalized() for i in triangle.loops)
        evaluated.to_mesh_clear()
    data = bpy.data.meshes.new(name)
    data.from_pydata(positions, [], faces)
    for finish in material_slots:
        data.materials.append(finish)
    for face, index in zip(data.polygons, face_materials):
        face.material_index = index
        face.use_smooth = True
    data.normals_split_custom_set(normals)
    data.update()
    obj = bpy.data.objects.new(name, data)
    group.objects.link(obj)
    obj.parent = parent
    obj.location = EXPORT_LOCAL @ xyz(center)
    return obj


def guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, 'FeicuiCampus/Resources/Rebuild/Transport/' + name).hex


def export_model(name, nodes):
    """Export a single Unity model. Node tuples are (name, parent name, local position, Parts or None)."""
    ASSETS.mkdir(parents=True, exist_ok=True)
    group = collection('FBX temporary assembly')
    bpy.ops.object.select_all(action='DESELECT')
    objects = {}
    used = set()
    sizes = {}
    for key, parent_key, local, source in nodes:
        parent = objects.get(parent_key)
        if source is None:
            obj = empty(group, key, local)
            obj.location = EXPORT_LOCAL @ obj.location
            obj.parent = parent
        else:
            obj = pack_mesh(group, key, source, parent, local)
            used.update(mat.name.removeprefix(MATERIAL_PREFIX) for mat in obj.data.materials)
            sizes[key] = len(obj.data.polygons)
        if parent is None:
            obj.rotation_euler.x = pi/2
        objects[key] = obj
        obj.select_set(True)
    bpy.context.view_layer.update()
    path = ASSETS / (name + '.fbx')
    bpy.context.view_layer.objects.active = next(iter(objects.values()))
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward='-Z', axis_up='Y',
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        object_types={'EMPTY', 'MESH'},
        mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False, use_custom_props=False)
    print('TRANSPORT_EXPORT', name, sizes, flush=True)
    for item in objects.values():
        bpy.data.objects.remove(item, do_unlink=True)
    bpy.data.collections.remove(group)
    write_unity_files(name, used)


def write_unity_files(model, keys):
    # Serialize external URP materials so the imported FBX also previews correctly on its own.
    materials_dir = ASSETS / 'Materials'
    materials_dir.mkdir(exist_ok=True)
    (ASSETS / 'Materials.meta').write_text(f'fileFormatVersion: 2\nguid: {guid("Materials")}\nfolderAsset: yes\n'
        'DefaultImporter:\n  externalObjects: {}\n', encoding='utf-8')
    (ASSETS.parent / 'Transport.meta').write_text(f'fileFormatVersion: 2\nguid: {guid("Transport")}\nfolderAsset: yes\n'
        'DefaultImporter:\n  externalObjects: {}\n', encoding='utf-8')
    remaps = []
    for key in sorted(keys):
        spec = FINISHES[key]
        mat_name = MATERIAL_PREFIX + key
        mat_guid = guid(mat_name)
        remaps.append(f'  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n'
                      f'      name: {mat_name}\n    second: {{fileID: 2100000, guid: {mat_guid}, type: 2}}')
        (materials_dir / f'{mat_name}.mat.meta').write_text(f'fileFormatVersion: 2\nguid: {mat_guid}\n'
            'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n', encoding='utf-8')
        (materials_dir / f'{mat_name}.mat').write_text(unity_material(mat_name, spec), encoding='utf-8')
    settings = (ART / 'model_importer_settings.yaml').read_text(encoding='utf-8')
    (ASSETS / f'{model}.fbx.meta').write_text(f'fileFormatVersion: 2\nguid: {guid(model)}\nModelImporter:\n'
        '  serializedVersion: 24300\n  internalIDToNameTable: []\n  externalObjects:\n' + '\n'.join(remaps) + '\n' + settings, encoding='utf-8')


def unity_material(name, spec):
    transparent = spec.alpha < 1
    keywords = (['_SURFACE_TYPE_TRANSPARENT'] if transparent else []) + (['_EMISSION'] if spec.emission else [])
    keyword_yaml = '\n' + '\n'.join('  - ' + word for word in keywords) if keywords else ' []'
    rgb = srgb(spec.hex_rgb)
    albedo = ', '.join(f'{k}: {c:.6f}' for k, c in zip('rgb', rgb))
    emission = ', '.join(f'{k}: {c*spec.emission:.6f}' for k, c in zip('rgb', rgb))
    return f'''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: 933532a4fcc9baf4fa0491de14d08ed7, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords:{keyword_yaml}
  m_InvalidKeywords: []
  m_LightmapFlags: {0 if spec.emission else 4}
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: {3000 if transparent else -1}
  stringTagMap:
    RenderType: {'Transparent' if transparent else 'Opaque'}
  disabledShaderPasses: {'[DepthOnly, SHADOWCASTER]' if transparent else '[]'}
  m_LockedProperties:
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs: []
    m_Ints: []
    m_Floats:
    - _AlphaClip: 0
    - _Blend: 0
    - _Cull: {0 if transparent else 2}
    - _DstBlend: {10 if transparent else 0}
    - _DstBlendAlpha: {10 if transparent else 0}
    - _Metallic: {spec.metallic}
    - _ReceiveShadows: {0 if transparent else 1}
    - _Smoothness: {1-spec.rough:.3f}
    - _SrcBlend: {5 if transparent else 1}
    - _SrcBlendAlpha: 1
    - _Surface: {1 if transparent else 0}
    - _WorkflowMode: 1
    - _ZWrite: {0 if transparent else 1}
    m_Colors:
    - _BaseColor: {{{albedo}, a: {spec.alpha}}}
    - _Color: {{{albedo}, a: {spec.alpha}}}
    - _EmissionColor: {{{emission}, a: 1}}
  m_BuildTextureStacks: []
'''