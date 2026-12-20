"""Read-only Huancui FBX checks. No Unity editor, scene writes, or mesh generator."""
from itertools import pairwise
import math
from pathlib import Path
import sys

import bpy
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from verify import HERE, OUT, check_fbx, check_layout, guid


def check_lanes(layout, triangles):
    # Project every rotated box onto the lateral axis. This is conservative for a
    # straight sweep of arbitrary length in either direction, including at the bends.
    intervals = []
    for f in layout['fixtures']:
        x, size, yaw = f['center']['x'], f['size'], math.radians(f['yaw'])
        half = (abs(math.cos(yaw))*size['x'] + abs(math.sin(yaw))*size['z']) / 2
        intervals.append((x-half, x+half, f['name']))
    for p in layout['trees']:
        intervals.append((p['x']-.16, p['x']+.16, 'tree trunk'))
    # Worst-case width of either CampusVehicle hull and CampusPlayer capsule.
    for side in (-1,1):
        left, right = sorted((side*1.45, side*4.25))
        for a,b,name in intervals:
            assert b < left or a > right, (name,a,b)
        occupied = ((triangles[:,:,0].max(1) >= left) & (triangles[:,:,0].min(1) <= right))
        # Only the low rubber strips and pavement are allowed under these sweeps.
        high = triangles[occupied,:,2].max()
        assert high < .13, high
        for width in (.65,1.72,1.76):
            for centre in (2.4,2.85,3.25):
                assert 1.45 <= centre-width/2 and centre+width/2 <= 4.25
        print(f'Open sweep X [{left:.2f}, {right:.2f}] m; highest surface {high:.3f} m')
    hedges = [f for f in layout['fixtures'] if f['name']=='Raised hedge']
    assert len(hedges)==4
    assert max(abs(f['center']['x'])+f['size']['x']/2 for f in hedges) < 10.1-.34
    assert all(abs(p['x'])>10.1+.6 or p['z']>3 for p in layout['trees'])


def check_signs(tree, names):
    # Test the actual street-facing FBX surfaces, including the asymmetric arrowhead.
    for side in (-1,1):
        right = Vector((4.67,-side*8.97,0)).normalized()
        normal = Vector((right.y,-right.x,0))
        def surface(u,z):
            pos=Vector((side*7.025,-8.625,z))+right*u+normal*.42
            _,n,i,_=tree.ray_cast(pos,-normal,.42)
            assert i is not None, (u,z)
            return names[i], n.dot(normal)
        if side==1:
            for u,z in ((-1.39,.409),(-1.39,.64),(-1.72,.53),(1.39,.53)):
                material,n=surface(u,z)
                assert material=='DanxiaEnamel' and n>.95, (u,z,material,n)
            for z in (.409,.64):
                assert surface(1.39,z)[0]=='GateSign'
        target = 'DanxiaEnamel' if side==1 else 'DanxiaGilt'
        ink = sum(surface(i/20,j/100)[0]==target for i in range(-44,45)
                  for j in (range(75,107,2) if side==1 else range(49,90,2)))
        assert ink>90, (target,ink)
    print('Street-facing signs: gold and white text surfaces, left arrowhead and shaft OK')


def check_bollards(layout, tree, names):
    balls = [f for f in layout['fixtures'] if f['name']=='Granite sphere']
    assert len(balls)==2
    eye = Vector((-3.8,-29.5,2.44))  # ProbeAirLookWest, expressed in Blender axes
    spans = []
    for ball in balls:
        c = ball['center']
        center = Vector((c['x'],c['z'],c['y']))
        diameter, = set(ball['size'].values())
        r = diameter/2
        assert 7.9 < center.x-r and center.x+r < 9.72
        assert -14.17 < center.y-r and center.y+r < -13.11-.22  # clear of the rail foot
        spans.append((center.x-r,center.x+r))
        # The first visible surfaces must be grey stone / red reflector / grey stone.
        front = (eye-center).to_2d().normalized().to_3d()
        for dz,mat in ((-.13,'GateGrey'),(0,'DanxiaFlame'),(.13,'GateGrey')):
            target = center + front*math.sqrt(r*r-dz*dz) + Vector((0,0,dz))
            hit,n,i,_ = tree.ray_cast(eye,(target-eye).normalized())
            assert i is not None and names[i]==mat and n.dot(front)>.8, (ball,dz,i)
            assert (hit-target).length < .004, (hit,target)
    left, right = sorted(spans)
    assert left[1] < right[0]
    print(f'Right rail: two visible red-banded stone balls, {left[0]-4.25:.2f} m clear of lane')


def check_concrete_uv(mesh, triangles, names):
    # Recover metres per texture repeat from the exported triangles, not the generator.
    uv = mesh.uv_layers.active.data
    scales = []
    for face,tri,name in zip(mesh.loop_triangles,triangles,names):
        if name != 'HuancuiConcrete': continue
        a,b,_ = face.loops
        scales.append(np.linalg.norm(tri[1,:2]-tri[0,:2]) / (uv[b].uv-uv[a].uv).length)
    assert 3.55 < min(scales) < max(scales) < 4.53
    print(f'Concrete: {min(scales):.2f}–{max(scales):.2f} m per repeat, normal strength 0.14')


def overlap_height(panel, road):
    # Clip a sloped panel triangle against the horizontal road triangle in XY.
    # Separation is affine; its minimum over their intersection is at a vertex.
    poly=list(panel)
    for a,b in pairwise([*road,road[0]]):
        dx,dy,_ = b-a
        def distance(p): return dx*(p[1]-a[1])-dy*(p[0]-a[0])
        out=[]
        for p,q in pairwise(poly+[poly[0]]):
            v,w = distance(p),distance(q)
            if v>=0: out.append(p)
            if v*w<0: out.append(p+(q-p)*(v/(v-w)))
        if not out: return math.inf
        poly=out
    return min(v[2] for v in poly)-max(road[:,2])


def check_road(deck):
    # West anchor and yaw from CampusSitePlan. The street is not normal to the entry.
    origin=Vector((-570.09,-2.8,0))
    rot=Matrix.Rotation(math.radians(90.65),3,'Z')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(OUT.parent/'Roads/CampusRoadNetwork.fbx'),use_image_search=False)
    lo,hi = deck[:,:,:2].min(1),deck[:,:,:2].max(1)
    minima={}
    for obj in bpy.context.scene.objects:
        if obj.type!='MESH': continue
        def local(q): return rot @ (obj.matrix_world @ q - origin)
        box=np.array([local(Vector(v))[:] for v in obj.bound_box])
        if (box.max(0)[:2]<lo.min(0)).any() or (box.min(0)[:2]>hi.max(0)).any(): continue
        vertices=np.array([local(v.co)[:] for v in obj.data.vertices])
        for f in obj.data.loop_triangles:
            r=vertices[list(f.vertices)]
            if np.cross(r[1]-r[0],r[2]-r[0])[2]<=1e-8:continue
            kind=obj.data.materials[f.material_index].name
            candidates=(lo<=r[:,:2].max(0)).all(1) & (hi>=r[:,:2].min(0)).all(1)
            for tri in deck[candidates]:
                delta=overlap_height(tri,r)
                if delta<minima.get(kind,math.inf): minima[kind]=delta
    assert {'RoadWalkSlabs','RoadAsphalt','RoadGranite','RoadMarking'} <= set(minima)
    print('Minimum road clearances (mm):', {k:round(d*1000,2) for k,d in minima.items()})
    assert min(minima.values())>.010, minima


def verify():
    assert bpy.app.background
    bpy.ops.wm.open_mainfile(filepath=str(HERE/'Perimeter.blend'),load_ui=False)
    source=bpy.data.collections['Huancui']
    assert {o.location[:] for o in source.objects} == {(40.,6.,0.)}
    pts=np.array([v.co[:] for o in source.objects for v in o.data.vertices])
    assert guid(OUT/'Huancui.fbx')=='1c2c97bafb4b5841968e3d42e5abe7d0'
    assert guid(OUT/'HuancuiLayout.json')=='dee8065f71f359abb87f2fbbedc47bb8'
    meta=(OUT/'Huancui.fbx.meta').read_text('utf8')
    assert 'addColliders: 0' in meta and 'tangentImportMode: 3' in meta
    material=(OUT/'HuancuiConcrete.mat').read_text('utf8')
    assert material.count(guid(OUT.parent/'Civil/Stone_Albedo.png')) == 2
    assert guid(OUT.parent/'Roads/RoadGranite_Normal.png') in material
    assert '_NORMALMAP' in material and '_BumpScale: 0.14\n' in material
    nodes = bpy.data.materials['HuancuiConcrete'].node_tree.nodes
    assert abs(nodes['West normal'].inputs['Strength'].default_value-.14)<1e-5
    assert {n.image.name for n in nodes if n.type=='TEX_IMAGE' and n.image.packed_file} == {
        'Stone_Albedo.png', 'RoadGranite_Normal.png'}
    check_fbx('Huancui',[pts.min(0),pts.max(0)])
    obj,=[o for o in bpy.context.scene.objects if o.type=='MESH']
    mesh=obj.data
    assert not {'RoadAsphalt','RoadWalkSlabs'}.intersection(m.name for m in mesh.materials)
    points=np.array([(obj.matrix_world @ v.co)[:] for v in mesh.vertices])
    faces=np.array([f.vertices[:] for f in mesh.loop_triangles])
    names=[mesh.materials[f.material_index].name for f in mesh.loop_triangles]
    triangles=points[faces]
    layout = check_layout('Huancui')
    tree = BVHTree.FromPolygons(points.tolist(),faces.tolist(),all_triangles=True)
    check_concrete_uv(mesh, triangles, names)
    check_lanes(layout, triangles)
    check_bollards(layout, tree, names)
    check_signs(tree, names)
    # Isolate upward pavement, excluding downward caps on the rail and planter feet.
    top=np.isin(names, ('HuancuiConcrete','GateGrey','DanxiaRoad'))
    top &= (triangles[:,:,2].min(1)>.03) & (triangles[:,:,2].max(1)<.082)
    top &= np.cross(triangles[:,1]-triangles[:,0],triangles[:,2]-triangles[:,0])[:,2]>0
    paving=BVHTree.FromPolygons(points.tolist(),faces[top].tolist(),all_triangles=True)
    # Recreate the exact two triangles per cell used by CampusGateModels.
    deck=layout['deck']
    stride=layout['deckColumns']
    verts=[(p['x'],p['z'],p['y']) for p in deck]
    tris=[]
    for a in range(len(verts)-stride):
        if a%stride==stride-1:continue
        b=a+stride
        tris.extend([(a,b,a+1),(a+1,b,b+1)] if verts[b][2]>verts[b+1][2] else [(a,b,b+1),(a,b+1,a+1)])
    collision=BVHTree.FromPolygons(verts,tris,all_triangles=True)
    count=0
    for x in np.arange(-9.55,9.56,.1):
        start=np.interp(x,[-15.6,-4.252,0,4.352,14.3],[-34.32,-31.57,-30.12,-28.323,-23.91])
        end=1.8 if abs(x)>6.15 else 9.91
        for y in np.arange(start,end,.1):
            v,n,_,_=paving.ray_cast((x,y,.17),(0,0,-1),.15)
            assert v is not None and n.z>.6, (x,y,v,n)
            h,normal,_,_=collision.ray_cast((x,y,.17),(0,0,-1),.15)
            assert h is not None and normal.z<-.9 and abs(v.z-h.z)<.009,(x,y,v,h,normal)
            count+=1
    print('Pavement coverage:', count, 'ray samples')
    check_road(triangles[top])
    print('PASS: Huancui readback, static geometry only')


if __name__=='__main__':
    verify()
