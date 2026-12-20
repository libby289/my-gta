"""Build only FCX_science and FCX_library. Run from the repository root via Blender -b -P."""
import sys, re, json
from pathlib import Path
import bpy
from mathutils import Vector

sys.dont_write_bytecode=True
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
DEST=ROOT/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Architecture'
PREVIEW=ROOT/'Previews/Survey/Signature'
sys.path[:0]=[str(HERE),str(HERE.parent/'Architecture')]
from build_exteriors import sign_sculptor, new_collection
from facade_materials import blender_materials
from facade_designs import Building
from fabric import Parts
import library, science

PLOTS={
    'science':(Building('science','翡翠科教楼','SCIENCE CENTRE',192,55,72.85,'Science',0),
               (168,210),'5d9a186ef3c557c3ed18a9374774153e',science.build),
    'library':(Building('library','翡翠湖图书馆','FEICUI LIBRARY',128,126,24,'Library',-90),
               (-164,-139),'1229fdea567c6f074743d95e5d62debe',library.build),
}


def check_meta(key,used):
    text=(DEST/f'FCX_{key}.fbx.meta').read_text('utf8')
    assert text.splitlines()[1]=='guid: '+PLOTS[key][2]
    remap=dict(re.findall(r'name: (FCX_\w+)\s+second: \{fileID: 2100000, guid: (\w+),',text))
    for name in used:
        assert name in remap, name
        mat=DEST/'Materials'/(name+'.mat')
        assert mat.is_file() and 'guid: '+remap[name] in (mat.with_suffix('.mat.meta')).read_text('utf8'),name
    assert 'bakeAxisConversion: 1' in text and 'preserveHierarchy: 1' in text
    return PLOTS[key][2]


def author(key):
    b,center,guid,generate=PLOTS[key]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.name='FCX_'+key
    scene.unit_settings.system='METRIC'
    scene.unit_settings.length_unit='METERS'
    mats=blender_materials(DEST/'Textures')
    g=Parts()
    generate(g,b,sign_sculptor(None))
    root=bpy.data.objects.new('FCX_'+key,None)
    scene.collection.objects.link(root)
    root['Campus center XZ']=center
    root['Campus yaw']=b.yaw
    root['Body width depth height']=(b.width,b.depth,b.height)
    if key=='science':
        root['Side threshold X, depth, floor']=(-science.HALF,science.DOOR_Z,science.FLOOR)
        root['Side entrance yaw in Unity']=-90.
    else:
        root['Threshold depth and floor']=(-62.4,1.2)
    root['Orientation']='Blender -Y is Unity local -Z. Placement and doors supplied at runtime.'
    root['Source geometry']='OpenStreetMap contributors / ODbL 1.0, adapted. See Signature/README.md.'
    # Consolidate for runtime, leaving quads and split assemblies in the authoring source.
    temp=new_collection(scene.collection,'Export only')
    used=set()
    for prefix,node in [('Shell','Shell'),('Detail','Fittings'),('Glass','Canopy')]:
        faces=[f for part,records in g.parts.items() if part.startswith(prefix+' | ') for f in records]
        if not faces: continue
        obj=g.object_for(node,faces,mats,temp)
        obj.parent=root
        used.update(m.name for m in obj.data.materials)
    check_meta(key,used)
    bpy.ops.object.select_all(action='SELECT')
    bpy.context.view_layer.objects.active=root
    result=bpy.ops.export_scene.fbx(filepath=str(DEST/f'FCX_{key}.fbx'),use_selection=True,
        axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,
        object_types={'EMPTY','MESH'},mesh_smooth_type='OFF',bake_anim=False,
        use_mesh_modifiers=False,embed_textures=False,path_mode='STRIP')
    assert 'FINISHED' in result
    for obj in list(temp.objects):
        mesh=obj.data
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(mesh)
    bpy.data.collections.remove(temp)
    groups={}
    for part,records in sorted(g.parts.items()):
        prefix,desc=part.split(' | ',1)
        section,name=desc.split(' / ',1)
        if section not in groups: groups[section]=new_collection(scene.collection,section)
        obj=g.object_for(section[:2]+' · '+prefix+' · '+name,records,mats,groups[section])
        obj.parent=root
        obj['Renderer']={'Shell':'Shell','Detail':'Fittings','Glass':'Canopy'}[prefix]
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type!='VIEW_3D':continue
            space=area.spaces.active
            space.shading.color_type='MATERIAL'
            space.shading.show_cavity=True
            space.clip_end=2000
            space.overlay.show_floor=False
            space.region_3d.view_location=(0,0,24)
            space.region_3d.view_distance=202
            space.region_3d.view_rotation=Vector((-.43,1,-.28)).to_track_quat('-Z','Y')
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/(scene.name+'.blend')),compress=True)
    print('Built',key,len(groups),'sections',len(g.parts),'editable meshes',flush=True)


if __name__=='__main__':
    for key in (sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else PLOTS):author(key)
