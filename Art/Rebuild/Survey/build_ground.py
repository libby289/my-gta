"""Generate the playable Blender terrain, water, footpaths and motor lanes from plan.py."""
from collections import defaultdict
from pathlib import Path
import bpy,sys,json,math
from mathutils import Vector
HERE=Path(__file__).resolve().parent
sys.path[:0]=[str(HERE.parent/name) for name in ('Site','Roads')]
import build_roads as roads
import build_terrain as ground
from road_assets import create_materials,export_fbx,Finish,write_assets,write_if_changed
from tempfile import TemporaryDirectory
# Keep survey-only materials out of the legacy Roads/build_roads.py generator.
roads.SURFACES['RoadTerracotta']=Finish('BD7055',2.4,.36)
src=json.loads((HERE.parents[2]/'FeicuiCampus/Logs/Survey/surface.json').read_text('utf8'))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.name='翡翠湖 | 地面与水岸 · 1 m'
scene.unit_settings.system='METRIC'
scene['source']='© OpenStreetMap contributors • ODbL 1.0 • WGS84 117.19785 E / 31.77148 N'
ground.SITE=src
if '--roads-only' in sys.argv:
    # The shoreline and lake bed did not change. Retain their existing FBX imports.
    ground.export = lambda obj: None
ground.build_terrain(scene)
for obj in scene.objects:obj['Data source']=scene['source']
mats=create_materials()
tiles=defaultdict(list)
for mat,triangles in src['meshes'].items():
    model=roads.LAKESIDE if mat.startswith('Lake') else roads.NETWORK
    mat={'LakeWalk':'RoadWalkSlabs','LakeEdge':'RoadGranite'}.get(mat,mat)
    for tri in triangles:
        x,y=[math.floor(sum(v[i] for v in tri)/360) for i in (0,1)]
        tiles[model,x,y].append((mat,[tuple(v) for v in tri],None))
for model in (roads.NETWORK,roads.LAKESIDE):
    group=bpy.data.collections.new(model);scene.collection.children.link(group);objs=[]
    for (name,x,y),polys in sorted(tiles.items()):
        if name!=model:continue
        objs.append(roads.build_tile(group,f'{model}_{x+20:02}_{y+20:02}',polys,mats))
    if '--roads-only' not in sys.argv or model==roads.NETWORK:
        export_fbx(roads.UNITY/(model+'.fbx'),objs)
        if model==roads.NETWORK:
            with TemporaryDirectory() as folder:
                staging=Path(folder)
                write_assets(staging,{model:objs})
                for path in staging.iterdir():
                    if path.name.startswith('RoadTerracotta') or path.name==model+'.fbx.meta':
                        write_if_changed(roads.UNITY/path.name,path.read_bytes())
    print(model,len(objs),sum(len(o.data.polygons) for o in objs))
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        v=area.spaces.active;v.clip_end=4500;v.shading.color_type='MATERIAL';v.overlay.show_overlays=False;v.region_3d.view_distance=1170;v.region_3d.view_perspective='ORTHO';v.region_3d.view_rotation=Vector((0,0,-1)).to_track_quat('-Z','Y')
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'CampusSurvey.blend'),compress=True)
