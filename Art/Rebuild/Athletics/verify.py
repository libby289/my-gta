"""Read back the delivered files in a clean Blender session without launching Unity."""
import bpy, json, re, math, itertools
from pathlib import Path
from mathutils import Vector
import numpy as np
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
GAME=ROOT/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Athletics'
PRE=ROOT/'Previews/Survey/Athletics'
cs=(GAME.parents[2]/'Scripts/World/CampusAthletics.cs').read_text('utf-8-sig')
plots=[('Track400',284,488,102,165),('Track400',513,488,102,165),('WestPitch',-476,90,74,112),
       ('VolleyballPark',404,430,100,90),('NorthBasketball',-483,171,84,33)]
hall=('reserved',403,534,110,48)
info={};guids={}
for f in GAME.iterdir():
    if f.suffix=='.meta': continue
    meta=(GAME/(f.name+'.meta')).read_text('utf8');guid=re.search('guid: ([a-f0-9]{32})',meta)[1]
    assert guid not in guids;guids[guid]=f.name
for f in [*GAME.glob('*.mat'),*GAME.glob('*.fbx.meta')]:
    for link in re.findall(r'fileID: (?:2800000|2100000), guid: ([a-f0-9]+)',f.read_text('utf8')):assert link in guids
bpy.ops.wm.open_mainfile(filepath=str(HERE/'CampusAthletics.blend'))
assert all(i.packed_file for i in bpy.data.images if i.source=='FILE')
assert all(abs(bpy.data.collections[name]['Centre east north'][i]-p)<1e-5 for name,x,y,w,h in plots if x!=513 for i,p in enumerate((x,y)))
q=bpy.data.collections['Track400'].objects
lane=next(o for o in q if o.name=='Surface | Lane 1')
# Reconstruct the measuring line from the actual lane strip quads, independent of the solver.
pts=[]
for f in lane.data.polygons:
    a,e=[lane.data.vertices[i].co for i in f.vertices[:2]];assert abs((a-e).length-1.22)<.00002
    pts.append(a.lerp(e,.30/1.22))
length=sum((pt-pts[i-1]).length for i,pt in enumerate(pts));assert abs(length-400)<.002
print('Lane one readback:',round(length,5))
for name,x,y,w,d in plots:
    assert f'Place(parent, "{name}", {x}, {y}'+(', 180f);' if x==513 else ');') in cs
    if name in info: continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    result=bpy.ops.import_scene.fbx(filepath=str(GAME/(name+'.fbx')),use_image_search=False)
    assert result=={'FINISHED'}
    obs=[obj for obj in bpy.context.scene.objects if obj.type=='MESH'];assert any(o.name.startswith('Surface_') for o in obs)
    meta=(GAME/(name+'.fbx.meta')).read_text('utf8')
    coords=[];tri=0;degen=0
    for o in obs:
        m=o.data;assert m.uv_layers.active
        for mat in m.materials:assert ('name: '+mat.name+'\n') in meta,mat.name
        coords.extend([tuple(o.matrix_world@v.co) for v in m.vertices]);tri+=len(m.loop_triangles)
        degen+=sum(1 for t in m.loop_triangles if t.area<1e-10)
    v=np.array(coords);assert np.isfinite(v).all()
    assert np.allclose(v.min(0)[:2],[-w/2,-d/2],atol=.001) and np.allclose(v.max(0)[:2],[w/2,d/2],atol=.001)
    solids=json.loads((GAME/(name+'Solids.json')).read_text('utf8'))['fixtures']
    for box in solids:
        c,s=box['center'],box['size'];assert min(s.values())>0 and abs(c['x'])+s['x']/2<=w/2+.001 and abs(c['z'])+s['z']/2<=d/2+.001
        assert c['y']-s['y']/2>=-.001 and s['x']*s['z']<500
    info[name]=dict(metres=[w,d],triangles=tri,degenerates=degen,meshes=len(obs),solid_boxes=len(solids),height=round(float(v.max(0)[2]),3))
    print(name,info[name],flush=True)
gaps=[]
for a,b in itertools.combinations(plots+[hall],2):
    dist=math.hypot(*(max(0,abs(a[i]-b[i])-(a[i+2]+b[i+2])/2) for i in (1,2)))
    assert dist>0
    if b==hall and a[1]>0:gaps.append(dist)
assert sorted(gaps)==[4,13,35]
report=dict(assets=info,first_lane_metres=round(length,5),hall_clearances_m=gaps,instances=len(plots),total_boxes=sum(info[a[0]]['solid_boxes'] for a in plots),total_triangles=sum(info[a[0]]['triangles'] for a in plots))
(PRE/'validation.json').write_text(json.dumps(report,indent=2)+'\n','utf8')
print('PASS',report)
