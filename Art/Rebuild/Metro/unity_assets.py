"""Write only Metro's import settings. Project URP and FBX templates are read only."""
from pathlib import Path
import re
from palette import OUT, MATS, PAVING, guid

PORTAL = OUT.parent / 'Portal'


def write(file, body):
    if not file.exists() or file.read_text('utf8') != body:
        file.write_text(body, encoding='utf8', newline='\n')


def meta(name, importer):
    path = OUT if name == 'Metro' else OUT/name
    file = path.with_name(path.name+'.meta')
    g = guid(name)
    if file.exists() and name == 'Metro':
        assert 'folderAsset: yes' in file.read_text('utf8')
        return
    write(file,'fileFormatVersion: 2\nguid: '+g+'\n'+importer.rstrip()+'\n')


def surfaces():
    meta('Metro','folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')
    for stem,size in [('MetroFinishes',1024),('MetroSigns',2048)]:
        template = OUT/(stem+'.png.meta')
        if not template.exists():
            template = PORTAL/'Mineral.png.meta'
        tex = template.read_text('utf8').split('TextureImporter:')[1]
        tex = re.sub(r'maxTextureSize: \d+','maxTextureSize: '+str(size),tex)
        tex = re.sub(r'wrap([UV]): -?\d+',r'wrap\1: 1',tex)
        tex = re.sub(r'filterMode: -?\d+','filterMode: 2',tex)
        tex = re.sub(r'aniso: -?\d+','aniso: 8',tex)
        if stem=='MetroSigns':
            tex = re.sub(r'textureCompression: \d+','textureCompression: 0',tex)
        assert (OUT/(stem+'.png')).is_file()
        meta(stem+'.png','TextureImporter:'+tex)
    tpl = (PORTAL/'DanxiaAlloy.mat').read_text('utf8')
    assert 'guid: 933532a4fcc9baf4fa0491de14d08ed7' in tpl
    for name,(atlas,metal,gloss,emission) in MATS.items():
        data = tpl.replace('m_Name: DanxiaAlloy','m_Name: '+name)
        path = '{fileID: 2800000, guid: '+guid(atlas+'.png')+', type: 3}'
        for key in ['BaseMap','MainTex']+(['EmissionMap'] if emission else []):
            data,count = re.subn(r'(- _'+key+r':\s+m_Texture: )\{fileID: 0\}',r'\g<1>'+path,data)
            assert count==1, key
        for k,v in [('Metallic',metal),('Smoothness',gloss),('Glossiness',gloss)]:
            data = re.sub(r'- _'+k+': .*','- _'+k+': '+str(v),data)
        for k,v in [('BaseColor',1),('Color',1),('EmissionColor',emission)]:
            data = re.sub(r'- _'+k+': .*','- _'+k+f': {{r: {v}, g: {v}, b: {v}, a: 1}}',data)
        if emission:
            data = data.replace('m_ValidKeywords: []','m_ValidKeywords:\n  - _EMISSION')
            data = data.replace('m_LightmapFlags: 4','m_LightmapFlags: 0')
        if not (OUT/(name+'.mat.meta')).exists():
            meta(name+'.mat','NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000')
        write(OUT/(name+'.mat'),data)


def slot_id(slot):
    if slot in MATS:
        return guid(slot+'.mat')
    assert slot in [name for name,_ in PAVING.values()]
    path=OUT.parent/'Roads'/(slot+'.mat.meta')
    return re.search(r'guid: ([a-f0-9]{32})',path.read_text('utf8'))[1]


def remap(name, materials):
    # Same axis and units as Roads and Portal, explicit material references, no generated collisions.
    template = (OUT.parent/'Roads/CampusRoadNetwork.fbx.meta').read_text('utf8')
    fields = template[template.index('  materials:\n'):]
    assert 'bakeAxisConversion: 1' in fields and 'addColliders: 0' in fields
    slots = ''.join('  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n'
                    f'      name: {slot}\n    second: {{fileID: 2100000, guid: {slot_id(slot)}, type: 2}}\n'
                    for slot in sorted(materials))
    meta(name+'.fbx','ModelImporter:\n  serializedVersion: 24600\n  internalIDToNameTable: []\n  externalObjects:\n'+slots+fields)
