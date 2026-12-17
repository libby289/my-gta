"""Unity ModelImporter/material assets for the original Blender exports."""
from pathlib import Path
from hashlib import sha256
import re

from facade_materials import COLORS, rgb


def guid(key):
    return sha256(('FeicuiCampus/Architecture/'+key).encode()).hexdigest()[:32]


def save(path, text):
    # Existing GUIDs are kept across regeneration and Unity imports.
    path.write_text(text,encoding='utf-8',newline='\n')


def folder_meta(folder):
    target=folder.with_name(folder.name+'.meta')
    if not target.exists():
        save(target, f'fileFormatVersion: 2\nguid: {guid(folder.name+"/")}\nfolderAsset: yes\n'
                     'DefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')


def texture_guid(name):
    return guid('Textures/'+name+'.png')


def mat_guid(name):
    return guid('Materials/FCX_'+name+'.mat')


def srgb_form(hex_value,alpha=1.,factor=1.):
    r,g,b=(c*factor for c in rgb(hex_value))
    return f'{{r: {r:.6f}, g: {g:.6f}, b: {b:.6f}, a: {alpha:.6f}}}'


def unity_surfaces(project, destination):
    assets=project / 'Assets/FeicuiCampus'
    template=(assets/'Resources/FeicuiLit.mat').read_text(encoding='utf8').split('--- !u!114',1)[0]
    mat_folder=destination/'Materials'
    tex_folder=destination/'Textures'
    mat_folder.mkdir(exist_ok=True)
    tex_folder.mkdir(exist_ok=True)
    for f in (destination,mat_folder,tex_folder):
        folder_meta(f)
    texture_seed=next(f for f in (assets/'Resources/Surfaces').glob('Brick_Color.jpg.meta'))
    texture_seed=texture_seed.read_text(encoding='utf8')
    for path in sorted(tex_folder.glob('*.png')):
        data=re.sub(r'(?m)^guid: .*$',f'guid: {texture_guid(path.stem)}',texture_seed)
        if path.stem.endswith('_Normal'):
            data=re.sub(r'(?m)^    sRGBTexture: 1$','    sRGBTexture: 0',data)
            data=re.sub(r'(?m)^    textureType: 0$','    textureType: 1',data)
            data=re.sub(r'(?m)^    normalMapFilter: 0$','    normalMapFilter: 1',data)
            data=re.sub(r'(?m)^  textureType: 0$','  textureType: 1',data)
        save(path.with_name(path.name+'.meta'),data)
    for name, surface in COLORS.items():
        s=template.replace('m_Name: FeicuiLit','m_Name: FCX_'+name)
        s=re.sub(r'(?m)^    - _BaseColor: .*$',f'    - _BaseColor: {srgb_form(surface.color,surface.alpha)}',s)
        s=re.sub(r'(?m)^    - _Color: .*$',f'    - _Color: {srgb_form(surface.color,surface.alpha)}',s)
        floats={'_Smoothness':1-surface.roughness,'_Metallic':surface.metal}
        keys=[]
        if surface.alpha<1:
            floats.update(_Surface=1,_SrcBlend=5,_DstBlend=10,_SrcBlendAlpha=1,_DstBlendAlpha=10,_ZWrite=0,
                          _ScreenSpaceReflectionsContributeTransparent=0)
            s=s.replace('m_CustomRenderQueue: -1','m_CustomRenderQueue: 3000').replace('RenderType: Opaque','RenderType: Transparent')
            s=s.replace('  - MOTIONVECTORS','  - MOTIONVECTORS\n  - DepthOnly\n  - SHADOWCASTER')
            keys.append('_SURFACE_TYPE_TRANSPARENT')
        if surface.emissive:
            keys.append('_EMISSION')
            s=s.replace('m_LightmapFlags: 4','m_LightmapFlags: 2')
            s=re.sub(r'(?m)^    - _EmissionColor: .*$',
                     f'    - _EmissionColor: {srgb_form(surface.color,factor=surface.emissive)}',s)
        relief=bool(surface.texture) and surface.texture!='Window'
        if relief:
            keys.append('_NORMALMAP')
        if surface.texture=='Window':
            # Keep the emission variant compiled in the player; glass tints are driven per time of day.
            keys.append('_EMISSION')
            s=s.replace('m_LightmapFlags: 4','m_LightmapFlags: 2')
            s=re.sub(r'(?m)^    - _EmissionColor: .*$','    - _EmissionColor: {r: 0.000000, g: 0.000000, b: 0.000000, a: 1.000000}',s)
        if keys:
            s=s.replace('  m_ValidKeywords: []','  m_ValidKeywords:\n'+ '\n'.join('  - '+x for x in keys))
        if surface.texture:
            for slot in ('_BaseMap','_MainTex'):
                s=s.replace(f'    - {slot}:\n        m_Texture: {{fileID: 0}}',
                            f'    - {slot}:\n        m_Texture: {{fileID: 2800000, guid: {texture_guid(surface.texture)}, type: 3}}')
            # Glass shares the graded Window map for night emission; opaque surfaces get tangents-space relief.
            if relief:
                s=s.replace('    - _BumpMap:\n        m_Texture: {fileID: 0}',
                            f'    - _BumpMap:\n        m_Texture: {{fileID: 2800000, guid: {texture_guid(surface.texture+"_Normal")}, type: 3}}')
                s=re.sub(r'(?m)^    - _BumpScale: .*$','    - _BumpScale: 1',s)
            elif surface.texture=='Window':
                s=s.replace('    - _EmissionMap:\n        m_Texture: {fileID: 0}',
                            f'    - _EmissionMap:\n        m_Texture: {{fileID: 2800000, guid: {texture_guid(surface.texture)}, type: 3}}')
        for key,value in floats.items():
            s=re.sub(rf'(?m)^    - {key}: .*$',f'    - {key}: {value:.6f}',s)
        path=mat_folder/f'FCX_{name}.mat'
        save(path,s)
        save(path.with_name(path.name+'.meta'),f'fileFormatVersion: 2\nguid: {mat_guid(name)}\n'
             'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')


def fbx_meta(project, pathname, used):
    path=pathname.with_name(pathname.name+'.meta')
    source=project/'Assets/FeicuiCampus/Models/VELA_GT/VELA_GT.fbx.meta'
    text=source.read_text(encoding='utf8')
    importer=re.split(r'^  materials:',text,maxsplit=1,flags=re.M)[1]
    importer=importer.replace('  animationType: 2','  animationType: 0').replace('    importBlendShapes: 1','    importBlendShapes: 0')
    pre=f'fileFormatVersion: 2\nguid: {guid(pathname.name)}\nModelImporter:\n  serializedVersion: 24600\n  internalIDToNameTable: []\n  externalObjects:\n'
    for name in sorted(used):
        pre+=f'  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: FCX_{name}\n'
        pre+=f'    second: {{fileID: 2100000, guid: {mat_guid(name)}, type: 2}}\n'
    save(path,pre+'  materials:'+importer)
