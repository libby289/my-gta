"""Blender material setup, Unity URP remaps and the local preview proxy."""
from pathlib import Path
import sys
import uuid
import bpy
import numpy as np

HERE = Path(__file__).resolve().parent
GAME = HERE.parents[2]/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Aquatics'
sys.path.insert(0, str(HERE.parent/'Roads'))
import road_assets as urp

# Reuse the repository's deterministic FBX and URP serialization helpers in this process only.
def guid(key):
    return uuid.uuid5(uuid.NAMESPACE_URL, 'feicui-campus.local/rebuild/aquatics/'+key).hex

urp.guid = guid

def save(name, contents):
    path = GAME/name
    if path.exists() and path.read_text('utf8') == contents:
        return
    path.write_text(contents, encoding='utf8', newline='\n')

def water_yaml():
    return f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: AqBasin
  m_Shader: {{fileID: 4800000, guid: {guid('AqWater.shader')}, type: 3}}
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 0
  m_CustomRenderQueue: -1
  stringTagMap: {{}}
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _Ripple:
        m_Texture: {{fileID: 2800000, guid: {guid('AqRipple.png')}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats: []
    m_Colors: []
  m_BuildTextureStacks: []
"""

def texture(m, name, point, linear=False):
    node = m.node_tree.nodes.new('ShaderNodeTexImage')
    node.location = point
    node.image = bpy.data.images.load(str(GAME/(name+'.png')), check_existing=True)
    node.image.colorspace_settings.name = 'Non-Color' if linear else 'sRGB'
    if not node.image.packed_file:
        node.image.pack()
    return node

def preview_water(m, surface):
    # Packed Blender stand-in for the URP water pass. No extra editor texture is written.
    tree = m.node_tree
    y,x = np.indices((1024,640))
    p = (x+.5)*24.4/640 - 12.2
    q = (y+.5)*41/1024 - 20.5
    edge = np.minimum(12.2-abs(p),20.5-abs(q))
    end = 18.7-abs(q)
    lane = abs((p/2.8)%1-.5)*2.8
    ink = (((lane<.095)&(end>=0))|((abs(end)<.095)&(lane<.515)))&(abs(p)<10.6)
    fill = np.clip(edge/2.3,0,1)
    bed = (1-fill[...,None])*[.071,.264,.22]+fill[...,None]*[.024,.123,.1]
    seams = ((p*4)%1<.085)|((q*4)%1<.085)
    colour = bed*(1-ink*.25-seams*.12)[...,None]*(.86+.035*np.sin(.8*q))[...,None]
    tmp = HERE.parents[2]/'FeicuiCampus/Logs/FrogPass/Aquatics325191847'
    tmp.mkdir(parents=True,exist_ok=True)
    image_path = tmp/'EastPoolPreview.png'
    image_path.write_bytes(urp.png_rgb(255*colour))
    packed = bpy.data.images.load(str(image_path))
    packed.colorspace_settings.name = 'Non-Color'
    packed.pack()
    img = tree.nodes.new('ShaderNodeTexImage')
    img.location = (-420,280)
    img.image = packed
    tree.links.new(img.outputs[0],surface.inputs['Base Color'])
    uv = tree.nodes.new('ShaderNodeTexCoord')
    uv.location = (-1200,-100)
    repeat = tree.nodes.new('ShaderNodeVectorMath')
    repeat.location = (-980,-100)
    repeat.operation = 'MULTIPLY'
    repeat.inputs[1].default_value = (4.0,6.7,1)
    tree.links.new(uv.outputs['UV'],repeat.inputs[0])
    ripple = texture(m,'AqRipple',(-740,-110),True)
    tree.links.new(repeat.outputs[0],ripple.inputs[0])
    bump = tree.nodes.new('ShaderNodeBump')
    bump.location = (-395,-125)
    bump.inputs['Strength'].default_value = .46
    bump.inputs['Distance'].default_value = .023
    tree.links.new(ripple.outputs[0],bump.inputs['Height'])
    tree.links.new(bump.outputs[0],surface.inputs['Normal'])
    surface.inputs['IOR'].default_value = 1.333

def materials():
    for name in ('AqKit_Albedo.png','AqDeck_Albedo.png','AqDeck_Normal.png','AqRipple.png'):
        assert (GAME/name).is_file(), 'Run textures.py first'
        meta = urp.texture_meta(name,'Normal' in name)
        if name == 'AqKit_Albedo.png':
            meta = meta.replace('maxTextureSize: 512','maxTextureSize: 1024')
        if name == 'AqRipple.png':
            meta = meta.replace('sRGBTexture: 1','sRGBTexture: 0')
        save(name+'.meta',meta)

    mats = {}
    for name,albedo,smooth,metal in (
        ('AqDeck','AqDeck',.23,0), ('AqKit','AqKit',.37,.085),
        ('AqSteel','AqKit',.71,.69), ('AqBasin',None,.86,0)):
        m = mats[name] = bpy.data.materials.new(name)
        surface = m.node_tree.nodes['Principled BSDF']
        surface.inputs['Roughness'].default_value = 1 - smooth
        surface.inputs['Metallic'].default_value = metal
        if albedo:
            tile = urp.Finish('FFFFFF',2.,smooth,name=='AqDeck')
            yaml = urp.material_yaml(name,tile).replace('_Metallic: 0','_Metallic: '+str(metal))
            yaml = yaml.replace(guid(name+'_Albedo.png'),guid(albedo+'_Albedo.png'))
            tex = texture(m,albedo+'_Albedo',(-480,275))
            m.node_tree.links.new(tex.outputs[0], surface.inputs['Base Color'])
            if tile.has_normal:
                bm = texture(m,'AqDeck_Normal',(-760,-90),True)
                normal = m.node_tree.nodes.new('ShaderNodeNormalMap')
                normal.location = (-340,-90)
                m.node_tree.links.new(bm.outputs[0],normal.inputs['Color'])
                m.node_tree.links.new(normal.outputs[0],surface.inputs['Normal'])
        else:
            yaml = water_yaml()
            preview_water(m,surface)
        save(name+'.mat',yaml)
        save(name+'.mat.meta',urp.header(name+'.mat')+
             'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n')
    return mats
