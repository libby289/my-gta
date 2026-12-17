"""Author low-detail surrounding building blocks using the oriented OSM bounds."""
import bpy, json, math, random
from pathlib import Path
from collections import defaultdict
from mathutils import Vector
HERE=Path(__file__).resolve().parent
DEST=HERE.parents[2]/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Site'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.name='合肥 · 翡翠湖校区周边'
scene['source']='© OpenStreetMap contributors / ODbL 1.0; floor counts estimated'
scene.unit_settings.system='METRIC'
palette=[]
for name,color in [('DistrictWarm','f0d6b6'),('DistrictCool','ccd9e0'),('DistrictIvory','f9eee4'),('DistrictSlate','697b86')]:
    m=bpy.data.materials.new(name);m.diffuse_color=(*[(int(color[j:j+2],16)/255)**2.2 for j in (0,2,4)],1);palette.append(m)
blocks=json.loads((HERE/'district.json').read_text('utf8'))['blocks']
tiles=defaultdict(list)
for osm,x,z,w,d,yaw,kind in blocks:
    tile=tiles[(math.floor(x/290),math.floor(z/290))]
    rng=random.Random(osm)
    floors={'residential':rng.choice((7,12,16,18,24,25)), 'apartments':rng.choice((13,18,24)), 'commercial':12,'hotel':13,'house':3,'school':5,'retail':3}.get(kind,6)
    if min(w,d)<12:floors=min(floors,7)
    if max(w,d)>88:floors=min(floors,10)
    def slab(cx,cy,a,b,h0,h1,material):
        def vertex(rx,ry,h):return (x+(cx+rx)*math.cos(yaw)-(cy+ry)*math.sin(yaw),z+(cx+rx)*math.sin(yaw)+(cy+ry)*math.cos(yaw),h)
        corners=[(-a/2,-b/2),(a/2,-b/2),(a/2,b/2),(-a/2,b/2)]
        tile.append((3,[vertex(*v,h1) for v in corners],1,1))
        for i,(v,u) in enumerate(zip(corners,corners[1:]+corners[:1])):
            tile.append((material,[vertex(*v,h0),vertex(*u,h0),vertex(*u,h1),vertex(*v,h1)],max(1,round((b if i%2 else a)/3.35))/8,round((h1-h0)/3.1)/8))
    h=floors*3.1
    slab(0,0,w,d,-.25,h,rng.randrange(3));slab(0,0,w+.44,d+.44,h,h+.56,3)
    if floors>5:slab(0,0,w*.36,d*.48,h+.56,h+3.6,3)
    if floors>=16:slab(0,0,w*.29,d*.41,h+3.6,h+5,3)
for (tx,tz),faces in tiles.items():
    name=f'District_{tx}_{tz}';mesh=bpy.data.meshes.new(name);obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj)
    mesh.from_pydata([v for _,corners,_,_ in faces for v in corners],[],[(i,i+1,i+2,i+3) for i in range(0,len(faces)*4,4)])
    for m in palette:mesh.materials.append(m)
    uv=mesh.uv_layers.new(name='Bay spacing')
    for p,(k,_,u,v) in zip(mesh.polygons,faces):
        p.material_index=k
        for idx,coord in zip(p.loop_indices,[(0,0),(u,0),(u,v),(0,v)]):uv.data[idx].uv=coord
    mesh.update()
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':
        v=a.spaces.active;v.clip_end=7000;v.shading.color_type='MATERIAL';v.region_3d.view_distance=2300;v.region_3d.view_rotation=Vector((.4,1,-.7)).to_track_quat('-Z','Y')
bpy.ops.export_scene.fbx(filepath=str(DEST/'District.fbx'),axis_forward='-Z',axis_up='Y',bake_anim=False,apply_scale_options='FBX_SCALE_UNITS',object_types={'MESH'},use_triangles=True)
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'District.blend'),compress=True)
print(len(blocks),'building envelopes in',len(tiles),'batches')
