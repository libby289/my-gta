"""Build all dedicated bridge assets. Run with system Python from the project root."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
sys.dont_write_bytecode=True
from bridge_profile import HERE, OUT, SCRIPT, STONE, METAL, LIGHT, guid


def write(path,text):
    if not path.exists() or path.read_text('utf-8-sig')!=text:
        path.write_text(text,encoding='utf8',newline='\n')


def importer(path,body):
    file=Path(str(path)+'.meta')
    if path in (SCRIPT,OUT) and file.exists():
        return
    write(file,'fileFormatVersion: 2\nguid: '+guid(path)+'\n'+body.rstrip()+'\n')


def assets():
    importer(OUT,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')
    importer(SCRIPT,'''MonoImporter:
  externalObjects: {}
  serializedVersion: 2
  defaultReferences: []
  executionOrder: 0''')
    for is_normal in (0,1):
        name='StoneBridge_Normal.png' if is_normal else 'StoneBridge_Albedo.png'
        importer(OUT/name,f'''TextureImporter:
  serializedVersion: 13
  internalIDToNameTable: []
  externalObjects: {{}}
  mipmaps:
    enableMipMap: 1
    sRGBTexture: {1-is_normal}
  bumpmap:
    convertToNormalMap: 0
    flipGreenChannel: 0
  isReadable: 0
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    wrapU: 1
    wrapV: 1
    wrapW: 1
  alphaUsage: 0
  nPOTScale: 0
  textureType: {is_normal}
  textureShape: 1''')
    # Use this project's URP Lit version / shader. The template itself stays untouched.
    src=(OUT.parent/'Portal/DanxiaAlloy.mat').read_text('utf-8-sig')
    assert 'guid: 933532a4fcc9baf4fa0491de14d08ed7' in src
    slots=''
    for name,metal,smooth in ((STONE,.015,.215),(METAL,.47,.52),(LIGHT,0,.385)):
        asset=OUT/(name+'.mat')
        importer(asset,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000')
        text=src.replace('m_Name: DanxiaAlloy','m_Name: '+name)
        tex={'BaseMap':'Albedo','MainTex':'Albedo'}
        if name==STONE:
            tex['BumpMap']='Normal'
        if name==LIGHT:
            tex['EmissionMap']='Albedo'
            text=text.replace('m_LightmapFlags: 4','m_LightmapFlags: 0')
        key={STONE:'_NORMALMAP',LIGHT:'_EMISSION'}.get(name)
        if key:
            assert 'm_ValidKeywords: []' in text
            text=text.replace('m_ValidKeywords: []','m_ValidKeywords:\n  - '+key)
        for k,slot in tex.items():
            path=OUT/('StoneBridge_'+slot+'.png')
            ref='{fileID: 2800000, guid: '+guid(path)+', type: 3}'
            text,count=re.subn(r'(- _'+k+r':\s+m_Texture: )\{fileID: 0\}',r'\g<1>'+ref,text)
            assert count==1
        for k,v in [('BumpScale',.72),('Metallic',metal),('Smoothness',smooth),('Glossiness',smooth)]:
            text=re.sub(r'- _'+k+': .*','- _'+k+': '+str(v),text)
        for k in ['BaseColor','Color','EmissionColor']:
            v=(.96 if name==LIGHT else 0) if k=='EmissionColor' else 1
            text=re.sub(r'- _'+k+': .*','- _'+k+f': {{r: {v}, g: {v}, b: {v}, a: 1}}',text)
        write(asset,text)
        slots+=f'''  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: {name}
    second: {{fileID: 2100000, guid: {guid(asset)}, type: 2}}
'''
    importer(OUT/'StoneBridge.fbx','''ModelImporter:
  serializedVersion: 24600
  internalIDToNameTable: []
  externalObjects:
'''+slots+'''  materials:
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


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--blender',default=r'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe')
    p.add_argument('--verify-only',action='store_true')
    p.add_argument('--preview',action='store_true')
    p.add_argument('--preview-only',action='store_true')
    p.add_argument('--draft',action='store_true')
    args=p.parse_args()
    env=dict(os.environ,PYTHONDONTWRITEBYTECODE='1',PYTHONIOENCODING='utf8')
    env.pop('PYTHONPATH',None)
    def run(script,payload=b''):
        cmd=[args.blender,'--background','--factory-startup','--disable-autoexec','--python-exit-code','1',
             '--python',str(HERE/script),'--']
        if args.draft: cmd+=['--draft']
        subprocess.run(cmd,env=env,check=True,input=payload)
    if not args.verify_only and not args.preview_only:
        import quarry
        OUT.mkdir(parents=True,exist_ok=True)
        assets()
        data=quarry.generate()
        run('model.py',json.dumps(data,separators=(',',':')).encode('utf8'))
    if not args.preview_only:
        run('verify.py')
    if args.preview or args.preview_only:
        run('preview.py')
