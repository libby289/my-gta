"""Deterministic PBR tiles, material remaps and Blender FBX export for campus paving."""
import datetime
from dataclasses import dataclass
from hashlib import sha256
from pathlib import Path
import struct
from tempfile import NamedTemporaryFile
import uuid
import zlib

import bpy
import numpy as np
from io_scene_fbx import export_fbx_bin, fbx_utils


@dataclass(frozen=True)
class Finish:
    colour: str
    metres: float
    smoothness: float
    has_normal: bool = True


SURFACES = {
    'RoadAsphalt': Finish('4A5155', 3.20, .19),
    'RoadSetts': Finish('ACA99E', 2.16, .23),
    'RoadWalkSlabs': Finish('B9B7AA', 2.40, .27),
    'RoadGranite': Finish('969D9A', 1.56, .28),
    'RoadMarking': Finish('D9DBD1', 1.20, .25, False),
}


def rgb(hex_colour):
    return np.array([int(hex_colour[i:i + 2], 16) for i in (0, 2, 4)], dtype=float)


def srgb_to_linear(colour):
    return np.where(colour > .04045, ((colour + .055) / 1.055) ** 2.4, colour / 12.92)


def ease(value):
    value = np.clip(value, 0, 1)
    return value * value * (3 - 2 * value)


def texture(kind, finish):
    size = 256 if kind == 'RoadMarking' else 512
    # All signals wrap in both directions, including the mortar gradients and normal map.
    rng = np.random.default_rng(2905 + list(SURFACES).index(kind))
    x, y = np.meshgrid((np.arange(size) + .5) / size, (np.arange(size) + .5) / size)

    def noise(frequency):
        grid = rng.uniform(-1, 1, (frequency, frequency))
        a, b = x * frequency, y * frequency
        col, row = a.astype(int), b.astype(int)
        v, w = ease(a - col), ease(b - row)
        upper_col, upper_row = (col + 1) % frequency, (row + 1) % frequency
        low = grid[row, col] * (1 - v) + grid[row, upper_col] * v
        high = grid[upper_row, col] * (1 - v) + grid[upper_row, upper_col] * v
        return low * (1 - w) + high * w

    base = rgb(finish.colour)
    grain = rng.uniform(-1, 1, (size, size))
    macro, cloud, chips = noise(4), noise(16), noise(125)
    if kind == 'RoadMarking':
        pinholes = rng.random((size, size)) < .017
        return base + (5 * grain + 6 * cloud - pinholes * 49)[..., None], None
    if kind == 'RoadAsphalt':
        pebbles = (chips > .58) * rng.uniform(3, 20, (size, size))
        tint = macro * 2.3 + cloud * 4.0 + chips * 11 + grain * 4.0 + pebbles
        relief = .00125 * chips + .00040 * grain + .00040 * cloud
        return base + tint[..., None], normal_map(relief, finish.metres)
    if kind == 'RoadGranite':
        milky = (chips > .50) * 17
        feldspar = (chips < -.45) * 25
        tint = 5 * macro + 7 * cloud + 6 * grain + milky - feldspar
        relief = .00075 * chips + .00055 * grain
        return base + tint[..., None], normal_map(relief, finish.metres)

    # Staggered 270x180 mm pavers and 600x400 mm cut slabs have different scales and joints.
    setts = kind == 'RoadSetts'
    columns, rows = (8, 12) if setts else (4, 6)
    grid_y = y * rows
    row = grid_y.astype(int)
    grid_x = x * columns + ((row % 2) * .5 if setts else 0)
    col = grid_x.astype(int)
    u, v = grid_x - col, grid_y - row
    edge_x = np.minimum(u, 1 - u) * finish.metres / columns
    edge_y = np.minimum(v, 1 - v) * finish.metres / rows
    edge = np.minimum(edge_x, edge_y) + chips * (.0015 if setts else .0008)
    face = ease((edge - (.0045 if setts else .0038)) / (.008 if setts else .006))
    shade = rng.uniform(-1, 1, (rows, columns))[row, col % columns]
    stone = base + (shade * (17 if setts else 9) + 7 * cloud + 4.5 * chips + 3 * grain)[..., None]
    stone += shade[..., None] * np.array([4, 0, -4])
    mortar = rgb('696961' if setts else '777A72') + (5 * cloud + 6 * grain)[..., None]
    colour = stone * face[..., None] + mortar * (1 - face[..., None])
    relief = face * ((.0046 if setts else .0032) + .0011 * shade + .00040 * chips + .00035 * grain)
    return colour, normal_map(relief, finish.metres)


def normal_map(height, metres):
    divisor = 2 * metres / height.shape[0]
    du = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) / divisor
    dv = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) / divisor
    normal = np.stack((-du, -dv, np.ones_like(du)), axis=-1)
    normal /= np.linalg.norm(normal, axis=-1)[..., None]
    return (normal * .5 + .5) * 255


def png_rgb(data):
    """Encode RGB with PNG Sub filtering, with row zero at Blender's v=1."""
    data = np.rint(np.clip(data, 0, 255)).astype(np.uint8)[::-1]
    height, width, _ = data.shape
    scanlines = np.empty((height, 1 + width * 3), dtype=np.uint8)
    scanlines[:, 0] = 1
    scanlines[:, 1:] = data.reshape(height, -1)
    scanlines[:, 4:] -= data[:, :-1].reshape(height, -1)

    def chunk(name, value):
        return struct.pack('>I', len(value)) + name + value + struct.pack('>I', zlib.crc32(name + value))

    header = struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0)
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', header) + chunk(b'IDAT', zlib.compress(scanlines.tobytes(), 9)) + chunk(b'IEND', b'')


def create_materials():
    materials = {}
    for name, finish in SURFACES.items():
        material = bpy.data.materials.new(name)
        color = (*srgb_to_linear(rgb(finish.colour) / 255), 1)
        material.diffuse_color = color
        material.roughness = 1 - finish.smoothness
        material.use_nodes = True
        shader = material.node_tree.nodes['Principled BSDF']
        shader.inputs['Base Color'].default_value = color
        shader.inputs['Roughness'].default_value = material.roughness
        materials[name] = material
    return materials


def pack_textures(materials, assets):
    for name, material in materials.items():
        nodes, links = material.node_tree.nodes, material.node_tree.links
        shader = nodes['Principled BSDF']
        shader.location = (165, 80)
        nodes['Material Output'].location = (500, 80)

        def image_node(path, location, colour_space):
            node = nodes.new('ShaderNodeTexImage')
            node.image = bpy.data.images.load(str(path), check_existing=True)
            node.image.colorspace_settings.name = colour_space
            node.image.pack()
            node.location = location
            return node

        albedo = image_node(assets / f'{name}_Albedo.png', (-520, 215), 'sRGB')
        links.new(albedo.outputs['Color'], shader.inputs['Base Color'])
        if SURFACES[name].has_normal:
            image = image_node(assets / f'{name}_Normal.png', (-520, -100), 'Non-Color')
            normal = nodes.new('ShaderNodeNormalMap')
            normal.location = (-165, -100)
            links.new(image.outputs['Color'], normal.inputs['Color'])
            links.new(normal.outputs['Normal'], shader.inputs['Normal'])


def export_fbx(path, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    # Blender's built-in exporter normally writes the clock and hash-randomized IDs.
    original_header = export_fbx_bin.fbx_header_elements
    original_id = fbx_utils._key_to_uuid

    def fixed_header(root, scene_data):
        original_header(root, scene_data, time=datetime.datetime(2000, 1, 1))

    def stable_id(used, key):
        if not isinstance(key, int):
            key = int.from_bytes(sha256(str(key).encode()).digest()[:8], 'big') & ((1 << 63) - 1)
        return original_id(used, key)

    try:
        export_fbx_bin.fbx_header_elements = fixed_header
        fbx_utils._key_to_uuid = stable_id
        result = bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH'},
            apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
            mesh_smooth_type='OFF', use_triangles=True, bake_anim=False, path_mode='STRIP')
        if result != {'FINISHED'}:
            raise RuntimeError(f'Could not export {path.name}')
    finally:
        export_fbx_bin.fbx_header_elements = original_header
        fbx_utils._key_to_uuid = original_id


def guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, 'feicui-campus.local/rebuild/roads/' + name).hex


def header(name):
    return f'fileFormatVersion: 2\nguid: {guid(name)}\n'


def texture_meta(name, normal):
    return header(name) + f'''TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: 1
    sRGBTexture: {int(not normal)}
  bumpmap:
    convertToNormalMap: 0
    flipGreenChannel: 0
  isReadable: 0
  maxTextureSize: 512
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    wrapU: 0
    wrapV: 0
    wrapW: 0
  alphaUsage: 0
  nPOTScale: 0
  textureType: {int(normal)}
  textureShape: 1
'''


def material_yaml(name, finish):
    def binding(slot, png):
        return f'''    - {slot}:
        m_Texture: {{fileID: 2800000, guid: {guid(png)}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
'''
    maps = binding('_BaseMap', name + '_Albedo.png')
    if finish.has_normal:
        maps += binding('_BumpMap', name + '_Normal.png')
    return f'''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &114000000
MonoBehaviour:
  m_ObjectHideFlags: 11
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: d0353a89b1f911e48b9e16bdc9f2e058, type: 3}}
  m_Name:
  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Editor::UnityEditor.Rendering.Universal.AssetVersion
  version: 10
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: 933532a4fcc9baf4fa0491de14d08ed7, type: 3}}
  m_ValidKeywords: {'[_NORMALMAP]' if finish.has_normal else '[]'}
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_CustomRenderQueue: -1
  stringTagMap:
    RenderType: Opaque
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
{maps}    m_Ints: []
    m_Floats:
    - _BumpScale: 1
    - _Cull: 2
    - _Metallic: 0
    - _ReceiveShadows: 1
    - _Smoothness: {finish.smoothness}
    - _Surface: 0
    - _WorkflowMode: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
    - _Color: {{r: 1, g: 1, b: 1, a: 1}}
  m_BuildTextureStacks: []
'''


def model_meta(name, surfaces):
    remaps = ''.join(f'''  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: {surface}
    second: {{fileID: 2100000, guid: {guid(surface + '.mat')}, type: 2}}
''' for surface in sorted(surfaces))
    return header(name) + f'''ModelImporter:
  serializedVersion: 24600
  internalIDToNameTable: []
  externalObjects:
{remaps}  materials:
    materialImportMode: 1
    materialName: 0
    materialSearch: 1
    materialLocation: 1
    searchTexturesGlobally: 0
  animations:
    isReadable: 0
  meshes:
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    importBlendShapes: 0
    importCameras: 0
    importLights: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 1
    preserveHierarchy: 0
    generateMeshLods: 0
    importVertexColors: 0
    generateSecondaryUV: 0
    useFileScale: 1
  tangentSpace:
    normalImportMode: 0
    tangentImportMode: 3
  importAnimation: 0
  animationType: 0
  avatarSetup: 0
'''


def write_assets(output, models):
    def write(name, contents):
        (output / name).write_text(contents, encoding='utf8', newline='\n')

    write('Roads.meta', header('Roads') + 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
    for name, finish in SURFACES.items():
        albedo, normal = texture(name, finish)
        for suffix, data in [('Albedo', albedo), ('Normal', normal)]:
            if data is None:
                continue
            filename = f'{name}_{suffix}.png'
            (output / filename).write_bytes(png_rgb(data))
            write(filename + '.meta', texture_meta(filename, suffix == 'Normal'))
        write(name + '.mat', material_yaml(name, finish))
        write(name + '.mat.meta', header(name + '.mat') + 'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n')
    for model, tiles in models.items():
        filename = model + '.fbx'
        materials = {material.name for tile in tiles for material in tile.data.materials}
        write(filename + '.meta', model_meta(filename, materials))


def write_if_changed(path, data):
    if path.is_file() and path.read_bytes() == data:
        return
    with NamedTemporaryFile(dir=path.parent, prefix='road-build-', suffix='~', delete=False) as buffer:
        buffer.write(data)
        temporary = Path(buffer.name)
    try:
        temporary.replace(path)
    finally:
        temporary.unlink(missing_ok=True)
