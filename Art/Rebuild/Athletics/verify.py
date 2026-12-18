"""Read back the delivered files in a clean Blender session without launching Unity."""
import bpy, json, re, math, itertools, sys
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
# Use the mapped stand, not the centre of the lower Track400 bleachers. Only
# the high-level canopy is allowed to overhang the adjoining sports ground.
sys.dont_write_bytecode=True
sys.path.insert(0,str(HERE.parent/'Site'))
from fit_site import xyz
features=json.loads((HERE.parent/'Site/osm_feicui_reference.geojson').read_text('utf8'))['features']
stand=next(f for f in features if f['properties']['osm']=='way/931362734')
outline=np.array([xyz(p) for p in stand['geometry']['coordinates'][0]])
# Area-weighted polygon centroid, not the slightly offset bounding-box centre.
a,e=outline[:-1],outline[1:]
cross=a[:,0]*e[:,1]-a[:,1]*e[:,0]
centre=((a+e)*cross[:,None]).sum(0)/(3*cross.sum())
cx,cy=bpy.data.collections['DanxiaStand']['Centre east north']
assert np.allclose([cx,cy],centre,atol=.05,rtol=0), (cx,cy,centre)
routes=(GAME.parents[2]/'Scripts/World/CampusOsmShoreline.cs').read_text('utf8')
road=next(line for line in routes.splitlines() if '// 931362733' in line)
assert '8.6f, true' in road and road.count('487.000f')==2, 'recheck stand underpass against changed road'
instances=plots+[('DanxiaStand',cx,cy,40,54)]

for name,x,y,w,d in instances:
    if name=='DanxiaStand':
        assert f'DanxiaStandCentre = new({x:.1f}f, {y:.1f}f);' in cs
        assert f'DanxiaStandCanopy = new({w}, {d});' in cs
        assert cs.count('Place(parent, "DanxiaStand", DanxiaStandCentre.x, DanxiaStandCentre.y);')==1
    else:
        assert f'Place(parent, "{name}", {x}, {y}'+(', 180f);' if x==513 else ');') in cs
    if name in info: continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    result=bpy.ops.import_scene.fbx(filepath=str(GAME/(name+'.fbx')),use_image_search=False)
    assert result=={'FINISHED'}
    obs=[obj for obj in bpy.context.scene.objects if obj.type=='MESH']
    assert any(o.name.startswith('Canopy_' if name=='DanxiaStand' else 'Surface_') for o in obs)
    meta=(GAME/(name+'.fbx.meta')).read_text('utf8')
    coords=[];tri=0;degen=0
    for o in obs:
        m=o.data;assert m.uv_layers.active
        for mat in m.materials:assert ('name: '+mat.name+'\n') in meta,mat.name
        coords.extend([tuple(o.matrix_world@v.co) for v in m.vertices]);tri+=len(m.loop_triangles)
        degen+=sum(1 for t in m.loop_triangles if t.area<1e-10)
    v=np.array(coords);assert np.isfinite(v).all()
    assert np.allclose(v.min(0)[:2],[-w/2,-d/2],atol=.001) and np.allclose(v.max(0)[:2],[w/2,d/2],atol=.001)
    if name=='DanxiaStand':
        assert v[:,2].min()<.035 and v[:,2].max()>20 and not degen
        body=v[(v[:,2]<10.8)&(v[:,2]>.05)]
        xy=body[:,:2]+[cx,cy]
        print('Wall extents',xy.min(0),xy.max(0),'mapped',outline.min(0),outline.max(0))
        # Louvres project 102.5 mm beyond the walls. Ground-bearing volumes
        # below are checked separately without this architectural trim allowance.
        assert (xy.min(0)>=outline.min(0)-.15).all() and (xy.max(0)<=outline.max(0)+.15).all()
    if name in ('DanxiaStand','Track400'):
        # Check entire triangle bounds, not just vertices; a single large face could
        # otherwise bridge across both returns and seal the actual service road.
        for o in obs:
            verts=np.array([tuple(o.matrix_world@vert.co) for vert in o.data.vertices])
            faces=verts[np.array([t.vertices[:] for t in o.data.loop_triangles])]
            low,high=faces.min(1),faces.max(1)
            blocked=(low[:,2]<4.8)&(high[:,2]>.1)&(low[:,1]+y<491.3)&(high[:,1]+y>482.7)&(low[:,0]+x<240)
            assert not blocked.any(), f'{o.name} cuts into the underpass'
        print(name,'8.6 x 4.8 m opening towards the track: PASS')
    solids=json.loads((GAME/(name+'Solids.json')).read_text('utf8'))['fixtures']
    for box in solids:
        c,s=box['center'],box['size'];assert min(s.values())>0 and abs(c['x'])+s['x']/2<=w/2+.001 and abs(c['z'])+s['z']/2<=d/2+.001
        assert c['y']-s['y']/2>=-.001 and s['x']*s['z']<500
        if name=='Track400' and c['x']+x-s['x']/2 < 240 and c['y']-s['y']/2 < 4.8:
            assert abs(c['z']+y-487)-s['z']/2 >= 4.3, 'low stand blocks the exit'
        if name=='DanxiaStand' and c['y']-s['y']/2<4.8:
            assert abs(c['z']+cy-487)-s['z']/2 >= 4.3, 'solid blocks service road'
            for axis,offset,lo,hi in zip('xz',(cx,cy),outline.min(0),outline.max(0)):
                assert lo-.05<=offset+c[axis]-s[axis]/2 and offset+c[axis]+s[axis]/2<=hi+.05
            assert c['x']+cx+s['x']/2 < 233, 'solid intrudes on low stand'
    info[name]=dict(metres=[w,d],triangles=tri,degenerates=degen,meshes=len(obs),solid_boxes=len(solids),height=round(float(v.max(0)[2]),3))
    if name=='DanxiaStand':
        info[name].update(osm='way/931362734',centre_xz=[cx,cy],service_road_clear_m=[8.6,4.8])
    print(name,info[name],flush=True)
gaps=[]
for a,b in itertools.combinations(plots+[hall],2):
    dist=math.hypot(*(max(0,abs(a[i]-b[i])-(a[i+2]+b[i+2])/2) for i in (1,2)))
    assert dist>0
    if b==hall and a[1]>0:gaps.append(dist)
assert sorted(gaps)==[4,13,35]
report=dict(assets=info,first_lane_metres=round(length,5),hall_clearances_m=gaps,instances=len(instances),total_boxes=sum(info[a[0]]['solid_boxes'] for a in instances),total_triangles=sum(info[a[0]]['triangles'] for a in instances))
(PRE/'validation.json').write_text(json.dumps(report,indent=2)+'\n','utf8')
print('PASS',report)
