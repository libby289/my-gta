"""Headless Blender source for the Feicui Campus visual-only civil kit."""
import math
from pathlib import Path
import struct
import sys
import uuid
import zlib

import bpy
import numpy as np
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[3]
ART = Path(__file__).resolve().parent
GAME = ROOT / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Civil'
PREVIEWS = ROOT / 'Previews/Rebuild/Civil'
SURFACES = {
    'CivilFascia': ((0.45, 0.46, 0.43), 0.77, 0, 'Fascia'),
    'CivilLimestone': ((0.69, 0.67, 0.61), 0.68, 0, 'Stone'),
    'CivilPaving': ((0.63, 0.61, 0.57), 0.82, 0, 'Paving'),
    'CivilAsphalt': ((0.29, 0.32, 0.33), 0.88, 0, 'Asphalt'),
    'CivilSteel': ((0.19, 0.23, 0.23), 0.43, 0.34, None),
    'CivilMarking': ((0.71, 0.71, 0.64), 0.86, 0, None),
}
FASCIA, STONE, PAVING, ASPHALT, STEEL, MARK = SURFACES
MATERIALS = {}


def text(path, value):
    path.write_text(value.strip() + '\n', encoding='utf-8', newline='\n')


def guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, 'feicui-campus.local/rebuild/civil/' + name).hex


def meta(path, importer):
    text(path.with_name(path.name + '.meta'),
         f'fileFormatVersion: 2\nguid: {guid(path.name)}\n{importer}')


def write_png(path, pixels):
    height, width = pixels.shape[:2]
    def chunk(label, values):
        return (struct.pack('>I', len(values)) + label + values
                + struct.pack('>I', zlib.crc32(label + values)))
    header = struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0)
    scanlines = b''.join(b'\0' + row.tobytes() for row in pixels)
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', header)
                     + chunk(b'IDAT', zlib.compress(scanlines, 8)) + chunk(b'IEND', b''))


def texture(kind, rgb):
    size = 256
    random = np.random.default_rng({'Fascia': 54, 'Stone': 19, 'Paving': 37, 'Asphalt': 91}[kind])
    y, x = np.mgrid[:size, :size] / size
    def repeat_noise(frequency):
        grid = random.uniform(-1, 1, (frequency, frequency))
        column, row = (x * frequency).astype(int), (y * frequency).astype(int)
        u, v = x * frequency - column, y * frequency - row
        u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
        next_column, next_row = (column + 1) % frequency, (row + 1) % frequency
        return ((grid[row, column] * (1-u) + grid[row, next_column] * u) * (1-v)
                + (grid[next_row, column] * (1-u) + grid[next_row, next_column] * u) * v)

    cloud = repeat_noise(4) * 0.62 + repeat_noise(13) * 0.38
    grain = random.normal(0, 1, (size, size))
    if kind == 'Asphalt':
        grain = grain * 0.055 + cloud * 0.006
        grain += 0.09 * (random.random((size, size)) > 0.91)
    else:
        grain = grain * 0.027 + cloud * 0.024
        grain -= 0.083 * (random.random((size, size)) > 0.94)
        if kind in ('Paving', 'Fascia'):
            row = y >= 0.5
            across = (x + row * 0.5) % 1
            dx = np.minimum(across, 1 - across)
            dy = abs((y + 0.25) % 0.5 - 0.25)
            seam = np.minimum(dx, dy)
            grain -= np.clip((0.012 - seam) * 77, 0, 0.31)
            grain += np.clip((0.021 - abs(seam - 0.019)) * 0.93, 0, 0.014)
            grain += row * (0.024 if kind == 'Paving' else 0.01)
    path = GAME / (kind + '_Albedo.png')
    pixels = np.clip((grain[..., None] + np.array(rgb)) * 255.0, 0, 255).astype(np.uint8)
    write_png(path, pixels)
    meta(path, '''TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: 1
    sRGBTexture: 1
  textureType: 0
  textureShape: 1
  maxTextureSize: 256
  filterMode: 2
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    wrapU: 0
    wrapV: 0
    wrapW: 0
  alphaUsage: 0
  isReadable: 0''')
    return path


def linear(channel):
    return channel / 12.92 if channel <= 0.04045 else ((channel + 0.055) / 1.055) ** 2.4


def make_materials():
    for name, (rgb, roughness, metallic, pattern) in SURFACES.items():
        material = bpy.data.materials.new(name)
        material.diffuse_color = (*map(linear, rgb), 1)
        material.use_nodes = True
        nodes = material.node_tree.nodes
        links = material.node_tree.links
        shader = nodes.get('Principled BSDF')
        shader.inputs['Roughness'].default_value = roughness
        shader.inputs['Metallic'].default_value = metallic
        shader.inputs['Base Color'].default_value = material.diffuse_color
        bindings = '    m_TexEnvs: []'
        # Unity serializes Color properties in sRGB, while Blender node sockets use linear RGB.
        color = dict(zip('rgb', rgb))
        if pattern:
            path = texture(pattern, rgb)
            bitmap = nodes.new('ShaderNodeTexImage')
            bitmap.location = (-430, 190)
            bitmap.image = bpy.data.images.load(str(path))
            bitmap.image.pack()
            links.new(bitmap.outputs['Color'], shader.inputs['Base Color'])
            bump = nodes.new('ShaderNodeBump')
            bump.location = (-155, -85)
            bump.inputs['Strength'].default_value = 0.26
            bump.inputs['Distance'].default_value = 0.003 if pattern == 'Asphalt' else 0.006
            links.new(bitmap.outputs['Color'], bump.inputs['Height'])
            links.new(bump.outputs['Normal'], shader.inputs['Normal'])
            bindings = f'''    m_TexEnvs:
    - _BaseMap:
        m_Texture: {{fileID: 2800000, guid: {guid(path.name)}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}'''
            color = dict.fromkeys('rgb', 1)
        color_yaml = f'{{r: {color["r"]:.6f}, g: {color["g"]:.6f}, b: {color["b"]:.6f}, a: 1}}'
        material_path = GAME / (name + '.mat')
        text(material_path, f'''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: 933532a4fcc9baf4fa0491de14d08ed7, type: 3}}
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap:
    RenderType: Opaque
  m_SavedProperties:
    serializedVersion: 3
{bindings}
    m_Ints: []
    m_Floats:
    - _Cull: 2
    - _Smoothness: {1 - roughness:.3f}
    - _Metallic: {metallic:.3f}
    - _WorkflowMode: 1
    - _Surface: 0
    - _ZWrite: 1
    - _ReceiveShadows: 1
    m_Colors:
    - _BaseColor: {color_yaml}
    - _Color: {color_yaml}
  m_BuildTextureStacks: []''')
        meta(material_path, 'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000')
        MATERIALS[name] = material


class Assembly:
    """Component meshes in Blender XYZ. Blender Y becomes Unity +Z."""
    def __init__(self, name):
        self.name = name
        self.parts = {}

    def box(self, part, material, center, size, bevel=0):
        x, y, z = center
        a, b, c = (dimension * 0.5 for dimension in size)
        # Stack rectangular profiles for real cap chamfers at low triangle counts.
        e = min(bevel, a * 0.45, b * 0.45, c * 0.45)
        profiles = ((z-c, a-e, b-e), (z-c+e, a, b), (z+c-e, a, b), (z+c, a-e, b-e)) if e else (
            (z-c, a, b), (z+c, a, b))
        vertices = [(x + dx, y + dy, height) for height, half_x, half_y in profiles
                    for dx, dy in ((-half_x,-half_y), (half_x,-half_y),
                                   (half_x,half_y), (-half_x,half_y))]
        end = len(vertices) - 4
        faces = [(3,2,1,0), (end,end+1,end+2,end+3)]
        for j in range(0, end, 4):
            for i in range(4):
                n = (i + 1) % 4
                faces.append((j+i, j+n, j+n+4, j+i+4))
        data = self.parts.setdefault(part, ([], [], []))
        offset = len(data[0])
        data[0].extend(vertices)
        data[1].extend(tuple(offset + i for i in face) for face in faces)
        data[2].extend([material] * len(faces))

    def mesh(self, name, parts):
        vertices, faces, surfaces = [], [], []
        for part in parts:
            coords, polygons, materials = self.parts[part]
            offset = len(vertices)
            vertices.extend(coords)
            faces.extend(tuple(offset + i for i in face) for face in polygons)
            surfaces.extend(materials)
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(vertices, [], faces)
        assert not mesh.validate(), name
        mesh.update()
        slots = {material: index for index, material in enumerate(dict.fromkeys(surfaces))}
        for material in slots:
            mesh.materials.append(MATERIALS[material])
        uvs = mesh.uv_layers.new(name='Surface UV')
        for poly, surface in zip(mesh.polygons, surfaces):
            poly.material_index = slots[surface]
            axis = max(range(3), key=lambda i: abs(poly.normal[i]))
            for i in poly.loop_indices:
                x, y, z = vertices[mesh.loops[i].vertex_index]
                u, v = ((y, z), (x, z), (x, y))[axis]
                if surface == PAVING and axis == 2:
                    # Tile width .90 m along the walk and two rows across its 1.38 m width.
                    v -= math.copysign(4.58, v)
                    uvs.data[i].uv = (u / 0.90, v / 1.38)
                elif surface == FASCIA and axis != 2:
                    uvs.data[i].uv = (u / 1.25, v / 0.58)
                else:
                    repeat = 1.8 if surface == ASPHALT else 0.82
                    uvs.data[i].uv = (u / repeat, v / repeat)
        mesh.calc_loop_triangles()
        assert all(tri.area > 1e-9 for tri in mesh.loop_triangles), name
        return mesh


def garden():
    model = Assembly('GardenCrossing')
    put = model.box
    put('Deck – concrete slab', FASCIA, (0, 0, -0.26), (144, 12.50, 0.52), 0.016)
    put('Carriageway', ASPHALT, (0, 0, -0.005), (144, 9.20, 0.016))
    for x in range(-64, 68, 9):
        put('Road markings', MARK, (x, 0, 0.0036), (2.8, 0.095, 0.001))
    for side, label in ((-1, 'South'), (1, 'North')):
        def edge(part, material, x, y, z, size, bevel=0):
            put(f'{label} – {part}', material, (x, side * y, z), size, bevel)
        edge('Paved walk', PAVING, 0, 5.27, -0.004, (144, 1.38, 0.018))
        edge('Granite fascia', STONE, 0, 6.168, -0.050, (144, 0.164, 0.126), 0.014)
        edge('Darker drip course', FASCIA, 0, 6.183, -0.161, (144, 0.104, 0.034), 0.004)
        edge('Parapet foot', STONE, 0, 5.95, 0.055, (144, 0.220, 0.110), 0.010)
        edge('Dark handrail', STEEL, 0, 5.95, 0.825, (144, 0.070, 0.075), 0.011)
        for post in range(73):
            x = min(71.90, max(-71.90, -72 + post * 2.0))
            edge('Limestone posts', STONE, x, 5.95, 0.405, (0.160, 0.208, 0.810), 0.015)
            edge('Chamfered post caps', STONE, x, 5.95, 0.765, (0.200, 0.230, 0.084), 0.012)
        for bay in range(72):
            x = -71 + bay * 2.0
            edge('Recessed parapet panels', STONE, x, 5.95, 0.295, (1.825, 0.112, 0.400))
            edge('raised panel trim', STONE, x, 5.95, 0.525, (1.838, 0.174, 0.089), 0.008)
            # Shadow reveal along the foot, with the front face behind both cap and plinth.
            edge('Panel sill', FASCIA, x, 5.95, 0.135, (1.84, 0.147, 0.067))
            for offset in (-0.45, 0.45):
                edge('Upper metal infill', STEEL, x + offset, 5.95, 0.665, (0.038, 0.043, 0.244))
    return model


def fence():
    model = Assembly('PerimeterFence6m')
    put = model.box
    put('Coursed stone plinth', FASCIA, (0, 3, 0.28), (0.52, 6.0, 0.58), 0.018)
    put('Splayed coping', STONE, (0, 3, 0.616), (0.55, 6.0, 0.108), 0.017)
    put('Pier foot', FASCIA, (0, 0, 0.085), (0.632, 0.615, 0.176), 0.027)
    put('Limestone pier', STONE, (0, 0, 0.768), (0.578, 0.560, 1.264), 0.016)
    put('Pier cap – shadow course', FASCIA, (0, 0, 1.405), (0.606, 0.594, 0.062), 0.009)
    put('Pier cap – chamfered coping', STONE, (0, 0, 1.478), (0.680, 0.670, 0.104), 0.025)
    put('Powder-coated upper rail', STEEL, (0, 3, 1.37), (0.065, 6.0, 0.075), 0.006)
    put('Powder-coated lower rail', STEEL, (0, 3, 0.81), (0.060, 6.0, 0.061), 0.005)
    for i in range(15):
        depth = 0.44 + i * 0.377
        intermediate = (i % 2) != 0
        width = 0.023 if intermediate else 0.043
        put('Steel pickets', STEEL, (0, depth, 1.081), (width, width, 0.536))
        if not intermediate:
            put('Forged collars', STEEL, (0, depth, 1.143), (0.066, 0.063, 0.049), 0.007)
    return model


def shore():
    model = Assembly('LakeshoreRail3m')
    put = model.box
    put('Splayed stone sill', STONE, (0, 1.5, 0.062), (0.30, 2.984, 0.124), 0.017)
    put('Recessed limestone infill', STONE, (0, 1.5, 0.315), (0.115, 2.58, 0.406))
    put('Panel trim', STONE, (0, 1.5, 0.541), (0.184, 2.65, 0.079), 0.009)
    for depth in (0.115, 1.5, 2.885):
        put('Three stone uprights', STONE, (0, depth, 0.404), (0.222, 0.218, 0.808), 0.014)
        put('Post caps', STONE, (0, depth, 0.781), (0.269, 0.230, 0.094), 0.016)
    for depth in (0.79, 2.21):
        put('Dark metal open-work', STEEL, (0, depth, 0.695), (0.044, 0.043, 0.239), 0.004)
    put('Steel cap rail', STEEL, (0, 1.5, 0.844), (0.076, 3, 0.071), 0.011)
    return model


def place_editable(model, scene):
    collection = bpy.data.collections.new('EDIT | ' + model.name)
    scene.collection.children.link(collection)
    pivot = bpy.data.objects.new(model.name + ' [Game Pivot]', None)
    collection.objects.link(pivot)
    pivot.empty_display_type = 'PLAIN_AXES'
    pivot.empty_display_size = 0.65
    pivot['Unity placement'] = ('Deck top center, X along deck' if model.name == 'GardenCrossing'
                               else 'Ground start, +Z along module')
    for part in model.parts:
        obj = bpy.data.objects.new(part, model.mesh(part, [part]))
        collection.objects.link(obj)
        obj.parent = pivot
    return collection


def export(model):
    scene = bpy.context.scene
    mesh = model.mesh(model.name, model.parts)
    obj = bpy.data.objects.new(model.name, mesh)
    scene.collection.objects.link(obj)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    path = GAME / (model.name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH'},
                             apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', bake_anim=False, path_mode='STRIP',
                             mesh_smooth_type='OFF', use_triangles=True)
    materials = ''.join(f'''  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: {material.name}
    second: {{fileID: 2100000, guid: {guid(material.name + '.mat')}, type: 2}}
''' for material in mesh.materials)
    meta(path, f'''ModelImporter:
  serializedVersion: 24200
  internalIDToNameTable: []
  externalObjects:
{materials}  materials:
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
  avatarSetup: 0''')
    bounds = [tuple(round(fn(v.co[j] for v in mesh.vertices), 4) for j in (0, 2, 1))
              for fn in (min, max)]
    print(f'{model.name}: {len(mesh.loop_triangles)} triangles, {len(mesh.materials)} slots, Unity bounds {bounds}', flush=True)
    bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.meshes.remove(mesh)


def aim(obj, target):
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat('-Z', 'Y').to_euler()


def studio(scene, camera, target, studio_extent, crossing=False):
    collection = bpy.data.collections.new('RENDER | Camera and surroundings')
    scene.collection.children.link(collection)
    def add(name, data, position):
        obj = bpy.data.objects.new(name, data)
        collection.objects.link(obj)
        obj.location = position
        return obj
    floor = bpy.data.meshes.new('Preview ground')
    e = studio_extent
    floor.from_pydata([(-e,-e,0), (e,-e,0), (e,e,0), (-e,e,0)], [], [(0,1,2,3)])
    material = bpy.data.materials.new('Preview lake' if crossing else 'Preview gravel')
    material.use_nodes = True
    nodes = material.node_tree.nodes
    shader = nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = (0.024, 0.081, 0.078, 1) if crossing else (0.16, 0.166, 0.153, 1)
    shader.inputs['Roughness'].default_value = 0.29 if crossing else 0.76
    noise = nodes.new('ShaderNodeTexNoise')
    coord = nodes.new('ShaderNodeTexCoord')
    material.node_tree.links.new(coord.outputs['Object'], noise.inputs['Vector'])
    noise.inputs['Scale'].default_value = 2.1 if crossing else 23
    bump = nodes.new('ShaderNodeBump')
    bump.inputs['Strength'].default_value = 0.31
    bump.inputs['Distance'].default_value = 0.10 if crossing else 0.012
    material.node_tree.links.new(noise.outputs['Fac'], bump.inputs['Height'])
    material.node_tree.links.new(bump.outputs['Normal'], shader.inputs['Normal'])
    floor.materials.append(material)
    add('Presentation ground', floor, (0, 0, -0.43 if crossing else -0.010))
    cam = add('Detail camera', bpy.data.cameras.new('Detail camera'), camera)
    cam.data.lens = 39 if crossing else 49
    cam.data.clip_end = 650
    aim(cam, target)
    scene.camera = cam
    sun = add('Late afternoon key', bpy.data.lights.new('Low sun', type='SUN'), ((-12, -8, 11) if crossing else (7, -8, 11)))
    sun.data.energy = 2.7 if crossing else 2.35
    sun.data.angle = math.radians(9)
    sun.data.color = (1, 0.88, 0.72)
    aim(sun, (0, 0, 0))
    world = bpy.data.worlds.new('Blue sky fill')
    world.use_nodes = True
    world.node_tree.nodes.get('Background').inputs[0].default_value = (0.36, 0.49, 0.60, 1)
    world.node_tree.nodes.get('Background').inputs[1].default_value = 0.62
    scene.world = world
    scene.unit_settings.system = 'METRIC'
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 14
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 810
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    return collection


def main():
    for directory in (ART, GAME, PREVIEWS):
        directory.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    base = bpy.context.scene
    base.unit_settings.system = 'METRIC'
    meta(GAME, 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')
    make_materials()
    crossing, perimeter, lakeshore = garden(), fence(), shore()
    for model in (crossing, perimeter, lakeshore):
        export(model)
    base.name = '01 Garden Crossing'
    place_editable(crossing, base)
    studio(base, (-54, -17.3, 6.2), (-27, -0.6, 0.05), 330, crossing=True)
    fence_scene = bpy.data.scenes.new('02 Perimeter fence, 6 m')
    place_editable(perimeter, fence_scene)
    studio(fence_scene, (8.45, -2.75, 4.35), (0, 2.9, 0.66), 580)
    rail_scene = bpy.data.scenes.new('03 Lakeshore guardrail, 3 m')
    place_editable(lakeshore, rail_scene)
    studio(rail_scene, (4.95, -1.6, 2.65), (0, 1.48, 0.36), 580)
    for workspace in bpy.data.workspaces:
        for screen in workspace.screens:
            for area in screen.areas:
                if area.type == 'VIEW_3D':
                    area.spaces.active.region_3d.view_perspective = 'CAMERA'
    bpy.ops.wm.save_as_mainfile(filepath=str(ART / 'Feicui_Civil.blend'), compress=True)
    if '--render' in sys.argv:
        for scene, name in ((base, 'Garden_Crossing'), (fence_scene, 'Perimeter_Fence'),
                            (rail_scene, 'Lakeshore_Guardrail')):
            scene.render.filepath = str(PREVIEWS / (name + '.png'))
            bpy.ops.render.render(scene=scene.name, write_still=True)


if __name__ == '__main__':
    main()
