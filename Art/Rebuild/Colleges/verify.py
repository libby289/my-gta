"""Independent Blender 5.3 read-back. Run with -b --factory-startup --python-exit-code 1."""
from pathlib import Path
import json, re, sys, math, bpy, bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.dont_write_bytecode=True
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent/'Site'))
from fit_site import xyz, area, ORIGIN
assets=here.parents[2]/'FeicuiCampus/Assets/FeicuiCampus'
out=assets/'Resources/Rebuild/Colleges'
source=(assets/'Scripts/World/CampusColleges.cs').read_text('utf8')
doors=(assets/'Scripts/World/CampusCollegeDoor.cs').read_text('utf8')
raw=json.loads((here.parent/'Survey/research/overpass_campus.json').read_text('utf8'))
ways={e['id']:e for e in raw['elements'] if e['type']=='way'}
for e in raw['elements']:
    if e['type']=='relation' and e['id'] in (4625668,4625669):
        for m in e['members']: ways[m['ref']]=m
survey=json.loads((here/'survey.json').read_text('utf8'))
assert tuple(survey['origin'])==ORIGIN
lots=survey['buildings']
assert [b['model'] for b in lots]==['Design','Lab01','Lab02','Lab05','Food','CollegeA','CollegeB','Fitness','Lab03','Lab04']
assert [b['relation'] for b in lots[8:]]==[4625669,4625668]
assert len({o['name'] for o in lots})==10
parts=['_Envelope','_Fittings','_Collision']
keys=set()
def geometry(o):
    return [o.matrix_world@v.co for v in o.data.vertices]
def tree(o):
    return BVHTree.FromPolygons(geometry(o),[tuple(f.vertices) for f in o.data.polygons])
def tops(trees,x,y,h=65.0):
    pts=[t.ray_cast((x,y,h),(0,0,-1),h+2)[0] for t in trees]
    return max((p.z for p in pts if p is not None),default=-1)
def vec(v):
    return f'new Vector2({v[0]:.4f}f, {v[1]:.4f}f)'
def close(a,b):return math.dist(a,b)<.00025

# Authoring meshes must agree with the imported assets, including the six
# existing exports deliberately left untouched.
bpy.ops.wm.open_mainfile(filepath=str(here/'Colleges.blend'),load_ui=False)
assert len(bpy.context.scene.collection.children)==len(lots)
for b in lots:
    for suffix,n in zip(parts,b['triangles']):
        obj=bpy.context.scene.objects[b['model']+suffix]
        assert len(obj.data.loop_triangles)==n and close(obj.location,(*b['pivot'],0))
        assert obj.hide_render==(suffix=='_Collision')
print('Authoring collections, pivots, mesh counts, hidden hulls OK',flush=True)

count=0
for i,b in enumerate(lots):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    name=b['model']; path=out/(name+'.fbx')
    assert f'new({i}, "{name}", "{b["name"]}",' in doors
    assert f', {count}, {len(b["ways"])})' in next(s for s in doors.splitlines() if f'new({i}, "{name}",' in s)
    count+=len(b['ways'])
    for key in ('pivot','door','approach'): assert vec(b[key]) in source
    bpy.ops.import_scene.fbx(filepath=str(path),use_image_search=False)
    objs=bpy.context.scene.objects
    assert {o.name for o in objs if o.type=='MESH'}=={name+s for s in parts}
    for k,direction in [('North',(0,1,0)),('Up',(0,0,1))]:
        assert close(objs[k].matrix_world.translation,direction)
    meshes=[objs[name+p] for p in parts]
    assert [len(o.data.loop_triangles) for o in meshes]==b['triangles']
    c=meshes[-1]; bm=bmesh.new(); bm.from_mesh(c.data)
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    assert bm.calc_volume(signed=True)>0 and all(f.calc_area()>1e-8 for f in bm.faces)
    bm.free()
    meta=path.with_suffix('.fbx.meta').read_text('utf8')
    assert re.search(r'(?m)^ +isReadable: 1$',meta)
    guid=re.search(r'(?m)^guid: ([a-f0-9]{32})$',meta)[1]
    assert guid not in keys
    keys.add(guid)
    for obj in meshes:
        for mat in obj.data.materials:
            ref=(out.parent/'Architecture/Materials'/(mat.name+'.mat.meta')).read_text('utf8')
            g=re.search(r'(?m)^guid: ([a-f0-9]{32})$',ref)[1]
            assert f'name: {mat.name}\n    second: {{fileID: 2100000, guid: {g},' in meta
    verts=geometry(c); px,py=b['pivot']
    for k,way in enumerate(b['ways']+b.get('innerWays',[])):
        ring=[xyz((p['lon'],p['lat'])) for p in ways[way]['geometry'][:-1]]
        if 'holes' in b:
            expected=b['outer'] if not k else b['holes'][k-1]
            assert len(expected)==len(ring) and all(close(p,q) for p,q in zip(ring,expected))
        for x,y in ring:
            assert vec((x,y)) in source
            # The low glazed corner of A is cut back under the original outline.
            z=7.04 if name=='CollegeA' and (x,y)==ring[1] else -.60
            q=Vector((x-px,y-py,z))
            assert min((v-q).length for v in verts)<.0002
    for x,y in b.get('plinth',[]):
        q=Vector((x-px,y-py,-.60))
        assert min((v-q).length for v in verts)<.0002
    if name in ('CollegeA','CollegeB','Lab03','Lab04'):
        vis=[tree(o) for o in meshes[:2]]
        phys=[tree(c)]
        # Inspect steps and the unobstructed tube above the runtime ramp/
        # transfer plane, for both detail levels and the separate FBX hull.
        nx,ny=b['normal']
        gx,gy=b['door'][0]-px,b['door'][1]-py
        def local(offset,side):
            return gx+nx*offset-ny*side,gy+ny*offset+nx*side
        for trees in (vis,phys):
            for lateral in (-.76,0,.76):
                for depth,expected in ((1.05,.36),(3.55,.24),(3.86,.12),(4.28,-1)):
                    assert abs(tops(trees,*local(depth,lateral),1.)-expected)<.016
                for offset in (.33,.67,1.72,2.9,3.54,4.1,6.5,8.2):
                    x,y=local(offset,lateral)
                    for t in trees:
                        assert t.ray_cast((x,y,.43),(0,0,1),2.46)[0] is None,(name,lateral,offset)
        if name.startswith('Lab'):
            # Continuous at walking height along the full length of each
            # opposing arch, under the bridge, and across the inter-building walk.
            x0=369.5-px
            for trees in (vis,phys):
                for t in trees:
                    for h in (.10,.93,1.9,3.5):
                        for dx in (-2.55,-1,0,1,2.55):
                            assert t.ray_cast((x0+dx,172-py,h),(0,1,0),71)[0] is None,(name,h,dx)
                        for y in (201,205,210):
                            assert t.ray_cast((320-px,y-py,h),(1,0,0),90)[0] is None
                # Downward through the exposed central court must reach paving.
                hole=b['holes'][0]; mid=sum(p[1] for p in hole)/len(hole)
                for dx in (-4.8,-2.,0,2.,4.8):
                    for dy in (-6.,0.,6.):
                        assert 0<=tops(trees,x0+dx,mid+dy-py)<.07
                entry=sum(p[1] for p in b['passage'])*.25
                assert abs(tops(trees,x0,entry-py,1.)-.032)<.01
                assert tops(trees,x0,entry-py)>19
                if name=='Lab03':
                    assert 8.45<tops(trees,x0,205-py)<8.7
            print(name,'open court',round(abs(area(b['holes'][0])),2),'m2; passages and crossing clear')
        else:
            target={'CollegeA':22.9,'CollegeB':42.5}[name]
            for obj in (meshes[0],c):
                assert abs(max(p.z for p in geometry(obj))-target)<.025
            assert max(p.z for p in geometry(meshes[1]))<=target+.002
            if name=='CollegeA':
                for x,y in ((255.83,-244.16),(272.94,-217.26),(289.72,-190.57),(306.01,-162.82)):
                    for trees in (vis,phys): assert 7.0<tops(trees,x-px,y-py)<7.2
            print(name,'confirmed height',target,'m')
    print(name,'OK',b['triangles'],flush=True)
assert count==18
print('PASS 10 FBXs, markers, remaps, closed hulls, 18 outer + 2 inner rings, 4 entrance tubes, 2 courtyards and link')
