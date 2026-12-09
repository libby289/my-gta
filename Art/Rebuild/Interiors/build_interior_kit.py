"""Build the reusable Blender library and the matching Unity Resources assets.

blender --background --factory-startup --python-exit-code 1 --python build_interior_kit.py -- --render
"""
import argparse
import json
from pathlib import Path
import re
import sys
import uuid

import bpy
from mathutils import Matrix

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE))

from interior_atlas import make_atlases, make_material
from interior_furniture import bench, cabinet, chair, counter, dorm_bed, lamp, locker, shelf, table
from interior_fixtures import (acoustic_bay, board, bracket, ceiling_grid, easel, equipment, hoop, luminaire, menu, monitor, planter,
                                plinth, poster, rail, sports_rack, study_notes, vitrine)
from interior_mesh import Workshop
from interior_preview import gallery, library

ROOT = HERE.parents[2]
BASE = ROOT / 'FeicuiCampus/Assets/FeicuiCampus'
RES = BASE / 'Resources'
KIT_DIR = RES / 'Rebuild/Interiors'
PREVIEW = ROOT / 'Previews/Rebuild/Interiors'

ASSETS = {
    'BookshelfA': (shelf, (0,)), 'BookshelfB': (shelf, (1,)),
    'StudyTable': (table, ('study',)), 'LectureTable': (table, ('lecture',)),
    'LabTable': (table, ('lab',)), 'CafeTable': (table, ('cafe',)), 'OfficeDesk': (table, ('office',)),
    'StudyChair': (chair, ('study',)), 'LectureChair': (chair, ('lecture',)), 'LabChair': (chair, ('lab',)),
    'CafeChair': (chair, ('cafe',)), 'LobbyChair': (chair, ('lobby',)),
    'LibraryCounter': (counter, ('library',)), 'ServiceCounter': (counter, ('service',)),
    'CafeCounter': (counter, ('cafe',)), 'TeachingPodium': (counter, ('lecture',)),
    'JadeSettee': (bench, ('JadeFabric',)), 'SandSettee': (bench, ('SandFabric',)),
    'RustSettee': (bench, ('RustFabric',)), 'NavySettee': (bench, ('NavyFabric',)),
    'CollectionsCabinet': (cabinet, ()), 'DeskLamp': (lamp, ()), 'CeilingLight': (luminaire, ()),
    'OpenNotebook': (study_notes, ('open',)), 'BookStack': (study_notes, ('stack',)),
    'Planter': (planter, ()), 'MonitorStation': (monitor, ()), 'Chalkboard': (board, ('chalk',)),
    'Whiteboard': (board, ('white',)), 'WorkshopEasel': (easel, ()),
    'ClosedPoster': (poster, (0,)), 'OpenPoster': (poster, (1,)),
    'GalleryVase': (plinth, (0,)), 'GalleryBronze': (plinth, (1,)), 'GalleryModel': (plinth, (2,)),
    'GalleryVaseLarge': (plinth, (3,)), 'GalleryBronzeLarge': (plinth, (4,)), 'GalleryModelLarge': (plinth, (5,)),
    'Vitrine': (vitrine, (False,)), 'VitrineLarge': (vitrine, (True,)),
    'DormBedNavy': (dorm_bed, ('NavyFabric',)), 'DormBedJade': (dorm_bed, ('JadeFabric',)),
    'DormLocker': (locker, ()), 'BasketballHoop': (hoop, ()), 'SportsRack': (sports_rack, ()),
    'StairHandrail': (rail, ()), 'StairBracket': (bracket, ()), 'CanteenMenu': (menu, ()),
    'MakerStation': (equipment, ('maker',)), 'MicroscopeStation': (equipment, ('microscope',)),
    'GalleryCeiling': (ceiling_grid, ()), 'AcousticBay': (acoustic_bay, ()),
}


def guid(key):
    return uuid.uuid5(uuid.NAMESPACE_URL, 'feicui-campus/interiors/' + key).hex


def meta(path, body=''):
    # Generated properties are reproduced while Unity identity remains stable after import.
    sidecar = path.with_name(path.name + '.meta')
    existing = re.search(r'(?m)^guid: (\w+)$', sidecar.read_text(encoding='utf-8')) if sidecar.exists() else None
    file_guid = existing[1] if existing else guid(path.name)
    sidecar.write_text(f'fileFormatVersion: 2\nguid: {file_guid}\n{body}', encoding='utf-8', newline='\n')
    return file_guid


def material_assets():
    reference_texture = (RES / 'Surfaces/Wood_Color.jpg.meta').read_text(encoding='utf-8')
    reference_texture = reference_texture[reference_texture.index('TextureImporter:'):]
    texture_guid = {}
    for usage in ('Color', 'Surface', 'Normal', 'Glow'):
        texture = KIT_DIR / f'Interior_{usage}.png'
        text = reference_texture.replace('maxTextureSize: 2048','maxTextureSize: 1024')
        for axis in 'UVW':
            text = text.replace(f'wrap{axis}: 0',f'wrap{axis}: 1')
        if usage in ('Surface','Normal'):
            text = text.replace('sRGBTexture: 1','sRGBTexture: 0')
        if usage == 'Normal':
            text = text.replace('textureType: 0','textureType: 1')
        texture_guid[usage] = meta(texture, text)
    template = (RES / 'FeicuiLitTextured.mat').read_text(encoding='utf-8')
    default_texture = r'        m_Texture: \{[^\n]*\}'
    def with_texture(source, prop, key):
        return re.sub(r'(    - '+prop+r':\n)'+default_texture,
                      r'\g<1>        m_Texture: {fileID: 2800000, guid: '+texture_guid[key]+', type: 3}',source)
    main = template.replace('m_Name: FeicuiLitTextured','m_Name: Interior Finishes').replace(
        '  - _NORMALMAP\n','  - _EMISSION\n  - _METALLICSPECGLOSSMAP\n  - _NORMALMAP\n').replace('m_LightmapFlags: 4','m_LightmapFlags: 2')
    for prop, key in (('_BaseMap','Color'),('_MainTex','Color'),('_BumpMap','Normal'),
                      ('_MetallicGlossMap','Surface'),('_EmissionMap','Glow')):
        main = with_texture(main, prop, key)
    main = re.sub(r'(- _Smoothness: )[^\n]+',r'\g<1>1',main)
    main = re.sub(r'(- _BumpScale: )[^\n]+',r'\g<1>0.65',main)
    main = re.sub(r'(- _EmissionColor: )[^\n]+',r'\g<1>{r: 1.2, g: 1.2, b: 1.2, a: 1}',main)
    path = KIT_DIR / 'InteriorFinishes.mat'
    path.write_text(main,encoding='utf-8',newline='\n')
    meta(path,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    glass = (RES / 'FeicuiLit.mat').read_text(encoding='utf-8').replace('m_Name: FeicuiLit','m_Name: Interior Museum Glass')
    glass = glass.replace('  m_ValidKeywords: []', '  m_ValidKeywords:\n  - _SURFACE_TYPE_TRANSPARENT').replace(
        '  m_CustomRenderQueue: -1', '  m_CustomRenderQueue: 3000').replace('RenderType: Opaque','RenderType: Transparent')
    for k, val in dict(Surface=1, Blend=0, Cull=2, SrcBlend=5, DstBlend=10, ZWrite=0,
                       Smoothness=.91, BlendModePreserveSpecular=0, AlphaToMask=0).items():
        glass = re.sub(r'(- _'+k+r': )[^\n]+',r'\g<1>'+str(val),glass)
    glass = re.sub(r'(- _BaseColor: )[^\n]+',r'\g<1>{r: 0.66, g: 0.87, b: 0.81, a: 0.13}',glass)
    path = KIT_DIR / 'InteriorMuseumGlass.mat'
    path.write_text(glass,encoding='utf-8',newline='\n')
    meta(path,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')


def model_meta(path):
    velo = (BASE/'Models/VELA_GT/VELA_GT.fbx.meta').read_text(encoding='utf-8')
    velo = velo[velo.index('ModelImporter:'):]
    velo = re.sub(r'  externalObjects:\n.*?(?=  materials:)', '  externalObjects: {}\n', velo, flags=re.S)
    for previous, new in (('materialImportMode: 1','materialImportMode: 0'), ('importBlendShapes: 1','importBlendShapes: 0'),
                          ('animationType: 2','animationType: 0'), ('tangentImportMode: 2','tangentImportMode: 3')):
        velo = velo.replace(previous,new)
    return meta(path,velo)


def glass_material():
    material = bpy.data.materials.new('Museum glass | low-iron')
    material.use_nodes = True
    shader = material.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = (.88,.97,.95,1)
    shader.inputs['IOR'].default_value = 1.46
    shader.inputs['Roughness'].default_value = .065
    shader.inputs['Transmission Weight'].default_value = 1
    return material


def export_kit(works, output):
    export = bpy.data.collections.new('Temporary export')
    scene = bpy.context.scene
    scene.collection.children.link(export)
    rows = []
    for work in works:
        obj = work.export_mesh()
        export.objects.link(obj)
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        mesh = obj.data
        coords = [v.co for v in mesh.vertices]
        bounds = [[round(e(v[axis] for v in coords),4) for axis in range(3)] for e in (min,max)]
        rows.append({'asset':work.collection.name,'vertices':len(mesh.vertices),
                     'triangles':len(mesh.loop_triangles),'blender_bounds':bounds})
    bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             use_mesh_modifiers=False, use_triangles=True, mesh_smooth_type='OFF',
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    for obj in list(export.objects):
        mesh = obj.data
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(mesh)
    bpy.data.collections.remove(export)
    return rows


def configure_gpu(mode, scenes):
    if mode == 'CPU':
        return
    prefs = bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type = mode
    prefs.refresh_devices()
    devices = [dev for dev in prefs.devices if dev.type == mode]
    if not devices:
        raise RuntimeError('No Cycles device found for ' + mode)
    for dev in prefs.devices:
        dev.use = dev in devices
    for scene in scenes:
        scene.cycles.device = 'GPU'
    print('Cycles', mode, [d.name for d in devices],flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--render', action='store_true', help='Render the two example rooms.')
    parser.add_argument('--device', default='CPU', choices=('CPU','OPTIX','CUDA'))
    parser.add_argument('--samples', type=int, default=48)
    parser.add_argument('--percent', type=int, default=100, choices=range(10,101), metavar='10–100')
    args = parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    for folder in (KIT_DIR,PREVIEW):
        folder.mkdir(parents=True, exist_ok=True)
    if not KIT_DIR.with_name('Interiors.meta').exists():
        meta(KIT_DIR,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.name = '01 Reading room'
    bpy.context.scene.unit_settings.system = 'METRIC'
    make_atlases(KIT_DIR)
    material_assets()
    atlas, glass = make_material(KIT_DIR), glass_material()
    work = []
    for name, (builder, params) in ASSETS.items():
        prop = Workshop(name, glass if name.startswith('Vitrine') else atlas)
        builder(prop,*params)
        work.append(prop)
    fbx = KIT_DIR/'CampusInteriorKit.fbx'
    inventory = export_kit(work,fbx)
    # FBX node names come from Object names. Ensure all exported prototypes are unique.
    assert len({row['asset'] for row in inventory}) == len(ASSETS)
    model_meta(fbx)
    (HERE/'inventory.json').write_text(json.dumps(inventory,indent=2)+'\n', encoding='utf-8',newline='\n')
    kit = {w.collection.name:w.collection for w in work}
    rooms = [library(kit,atlas,args.samples), gallery(kit,atlas,args.samples)]
    outputs = ['Library_ReadingRoom.png','Gallery_Exhibits.png']
    for room, output in zip(rooms,outputs):
        room.render.filepath = '//../../../Previews/Rebuild/Interiors/' + output
    for screen in bpy.data.screens:
        for view in (a.spaces.active for a in screen.areas if a.type == 'VIEW_3D'):
            view.region_3d.view_perspective = 'CAMERA'
            view.shading.color_type = 'TEXTURE'
            view.overlay.show_overlays = False
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Campus_Interior_Kit.blend'),compress=True)
    print(f'Interior kit: {len(inventory)} prototypes, {sum(x["triangles"] for x in inventory):,} total triangles',flush=True)
    if args.render:
        configure_gpu(args.device,rooms)
        for room, output in zip(rooms,outputs):
            room.render.resolution_percentage = args.percent
            room.render.filepath = str(PREVIEW/output)
            bpy.ops.render.render(write_still=True,scene=room.name)


if __name__ == '__main__':
    main()
