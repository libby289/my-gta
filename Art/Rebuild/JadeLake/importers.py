"""Write only the independent JadeLake asset import settings. Keep existing asset GUIDs."""
import re
import uuid
from shore import DEST, ASSETS

NATURE = ASSETS/'Resources/Rebuild/Nature'


def meta(p):
    return p.with_name(p.name+'.meta')


def guid(p):
    if meta(p).exists():
        return re.search(r'(?m)^guid: ([a-f0-9]{32})$',meta(p).read_text('utf-8-sig'))[1]
    return uuid.uuid5(uuid.NAMESPACE_URL,'FeicuiCampus/Rebuild/JadeLake/'+p.name).hex


def write(p,text):
    assert p.parent == DEST or p == DEST
    if not p.is_file() or p.read_text('utf8') != text:
        p.write_text(text,'utf8')


def setup():
    DEST.mkdir(exist_ok=True)
    if not meta(DEST).is_file():
        meta(DEST).write_text('fileFormatVersion: 2\nguid: '+guid(DEST)+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n','utf8')
    png = DEST/'JadeCanopy.png'
    mat = DEST/'JadeCanopy.mat'
    leaf = NATURE/'CampusFoliageLit.mat'
    atlas = NATURE/'CampusFoliage.png'
    for src,dst in ((atlas,png),(leaf,mat)):
        write(meta(dst),meta(src).read_text('utf8').replace(guid(src),guid(dst)))
    template = leaf.read_text('utf8').replace(guid(atlas),guid(png)).replace('m_Name: CampusFoliageLit','m_Name: JadeCanopy')
    assert template.count(guid(png))>=1 and guid(atlas) not in template
    write(mat,template)
    for model in ('JadeWater','JadePark'):
        path = DEST/(model+'.fbx')
        park = int(model=='JadePark')
        remap = ''
        if park:
            for name,src in [('JadeLeaf',leaf),('JadeCanopy',mat)]:
                remap += '\n  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: '+name
                remap += '\n    second: {fileID: 2100000, guid: '+guid(src)+', type: 2}'
        write(meta(path),f'''fileFormatVersion: 2
guid: {guid(path)}
ModelImporter:
  serializedVersion: 24600
  internalIDToNameTable: []
  externalObjects:{remap or ' []'}
  materials:
    materialImportMode: {park}
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    isReadable: {1 if park else 0}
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
    preserveHierarchy: {park}
    generateMeshLods: 0
    importVertexColors: 0
    generateSecondaryUV: 0
    useFileScale: 1
  tangentSpace:
    normalImportMode: 0
    tangentImportMode: {3 if park else 2}
  importAnimation: 0
  animationType: 0
  avatarSetup: 0
''')


if __name__ == '__main__':
    setup()
