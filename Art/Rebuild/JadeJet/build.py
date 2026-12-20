"""Build in a fresh Blender 5.3 process. No add-on, running DCC or Unity session is used."""
import sys, argparse, os
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from surfaces import *
import airframe, cockpit, systems, studio

# Source axes are Blender (+X right, +Y forward, +Z up). Project ModelImporter
# with bakeAxisConversion turns FBX (x,z,-y) into game (x,z,y), in metres.
ANCHORS={'JetSeat':(0,.99,.165), 'JetEye':(0,1.31,.735), 'JetBoard':(3.14,.99,-.67),
         'JetNose':(0,3.90,-.046), 'GearRoot':(0,0,0)}
for s,lr in SIDES:
    ANCHORS.update({'JetBomb'+lr:(s*1.369,-.533,-.215), 'JetNozzle'+lr:(s*.519,-3.697,.069),
                    'JetNav'+lr:(s*2.672,-.885,.14)})

def build():
    assert bpy.app.background, 'This builder only runs in a disposable background process.'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc=bpy.context.scene;sc.name='JX-27  |  JadeJet';sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
    bpy.context.preferences.filepaths.save_version=0
    studio.make_materials()
    group=bpy.data.collections.new('JX-27 | Flight assembly');sc.collection.children.link(group)
    def empty(name,pos,parent):
        ob=bpy.data.objects.new(name,None);group.objects.link(ob);ob.location=pos;ob.parent=parent
        ob.empty_display_type='PLAIN_AXES';ob.empty_display_size=.075;return ob
    root=empty('JadeJet',(0,0,0),None)
    markers={k:empty(k,v,root) for k,v in ANCHORS.items()}
    airframe.body();airframe.wings();systems.nacelles();systems.engines();systems.undercarriage();cockpit.cockpit()
    pack()
    for m in Mesh.all: m.finish(group,markers['GearRoot'] if m.gear else root)
    bpy.context.view_layer.update()
    print('AIRFRAME',len(Mesh.all),'meshes,',sum(sum(len(f)-2 for f in m.faces) for m in Mesh.all),'triangles',flush=True)
    return group,root

def export(group,root):
    from verify import inspect_fbx
    path=HERE/'JadeJet.stage.fbx'
    for ob in group.objects: ob.select_set(True)
    bpy.context.view_layer.objects.active=root
    # Export plain named PBR slots before building the richer paint shader. In
    # particular, no texture or temporary material files are emitted into Assets.
    # Bake geometry and local translations explicitly. Blender's recursive
    # bake_space_transform otherwise leaves a 90 degree rotation under nulls.
    convert=Matrix.Rotation(-HALF,4,'X'); source={}
    for ob in group.objects:
        if ob.type=='MESH':
            source[ob]=ob.data; ob.data=ob.data.copy();ob.data.transform(convert)
        ob.location=convert@ob.location
    root.rotation_euler.x=HALF
    bpy.context.view_layer.update()
    result=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,axis_forward='-Z',axis_up='Y',
        global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,object_types={'MESH','EMPTY'},use_triangles=True,mesh_smooth_type='OFF',
        use_tspace=True,use_mesh_modifiers=False,bake_anim=False,add_leaf_bones=False,path_mode='STRIP',
        embed_textures=False,use_custom_props=False)
    root.rotation_euler.x=0
    for ob in group.objects:
        if ob.type=='MESH':
            staging=ob.data;ob.data=source[ob];bpy.data.meshes.remove(staging)
        ob.location=convert.inverted()@ob.location
    bpy.context.view_layer.update()
    assert 'FINISHED' in result
    inspect_fbx(path,ANCHORS)
    UNITY.mkdir(exist_ok=True,parents=True)
    os.replace(path,FBX)
    print('Published',FBX,flush=True)
    bpy.ops.object.select_all(action='DESELECT')

def main():
    args=argparse.ArgumentParser()
    args.add_argument('--shots',nargs='+',default=[]);args.add_argument('--percent',type=int,default=100)
    args.add_argument('--samples',type=int,default=24);args.add_argument('--render-only',action='store_true')
    args.add_argument('--draft',action='store_true',help='Leave the installed FBX untouched')
    opt=args.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    if opt.render_only:bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    else:
        group,root=build()
        if not opt.draft: export(group,root)
        studio.textures();studio.studio()
        bpy.ops.wm.save_as_mainfile(filepath=str(BLEND),relative_remap=False,compress=True)
        for im in bpy.data.images:
            if im.source=='FILE' and im.filepath:
                assert im.filepath.startswith('//') and Path(bpy.path.abspath(im.filepath)).exists(), im.filepath
    if opt.shots: studio.shoot(opt.shots,opt.percent,opt.samples)

if __name__=='__main__': main()

