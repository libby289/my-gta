"""Blender background round-trip and static corridor checks. Does not open Unity."""
import math, re
from pathlib import Path
import bpy
from mathutils.bvhtree import BVHTree
import numpy as np

root = Path(__file__).resolve().parents[3]
assets = root/'FeicuiCampus/Assets/FeicuiCampus'
folder = assets/'Resources/Rebuild/Portal'
world = assets/'Scripts/World'
source = (world/'CampusGateModels.cs').read_text('utf8').split('private static void BuildSouthGate')[0]
plan = (world/'CampusSitePlan.cs').read_text('utf8')
assert 'At(171.5f, 580.8f)' in plan and 'Gate, 180, 51' in plan
assert 'new(0, .032f, 28)' in source
lines = []

def report(*args):
    lines.append(' '.join(map(str,args)))
    print(lines[-1])


def check(x0,x1,y0):
    for s in [-1,1]:
        a,b = (x0,x1) if s==1 else (-x1,-x0)
        assert not np.any((b>5.2)&(a<13.8)), 'traffic envelope'
        assert not np.any((b>18.10)&(a<23.82)&(y0<2.9)), 'pedestrian envelope'


def numbers(text):
    return [float(v.strip().rstrip('f')) for v in text.split(',')]

report('Blender',bpy.app.version_string,'| round-trip and static geometry checks, metres')
for name in ('DanxiaNorthGate','ETimes'):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    path = folder/(name+'.fbx')
    assert 'Rebuild/Portal/'+name in source
    bpy.ops.import_scene.fbx(filepath=str(path),use_image_search=False)
    obj, = [o for o in bpy.context.scene.objects if o.type=='MESH']
    points = np.array([(obj.matrix_world@v.co)[:] for v in obj.data.vertices])
    assert np.isfinite(points).all()
    data = obj.data
    data.calc_loop_triangles()
    tri = points[np.array([f.vertices[:] for f in data.loop_triangles])]
    check(tri[:,:,0].min(1),tri[:,:,0].max(1),tri[:,:,2].min(1))
    if name=='DanxiaNorthGate':
        assert abs(np.ptp(points[:,0])-51)<.001
        # Test the actual first surface visible from Danxia Road. A bulkier backing
        # plate used to hide the entire red stone face despite valid material slots.
        tree = BVHTree.FromPolygons(points.tolist(), [p.vertices[:] for p in data.polygons])
        def hit(at, direction, material):
            location, normal, index, distance = tree.ray_cast(at, direction)
            assert index is not None, at
            slot = data.materials[data.polygons[index].material_index].name
            assert slot=='Danxia'+material, (at,slot,material)
            return location
        for x in (-3.5, -2.4, 0, 2.4, 3.5):
            assert abs(hit((x,-5,1.84),(0,1,0),'Porphyry').y+.21)<.002
        for x in (-4.45,4.45): hit((x,-2,1.18),(0,1,0),'Calacatta')
        for x in (-3.72,0,3.72):
            for y in (-.48,-2.5,-5.95):
                assert abs(hit((x,y,1),(0,0,-1),'Turf').z-.118)<.002
        assert 'AddComponent<SphereCollider>().radius = .27f' in source
        assert 'Bollard(i * 1.49f, -16.4f + .12f * i * i)' in source
        assert 'Bollard(side * 4.42f, -14.16f)' in source
        balls = [(i*1.49,-16.4+.12*i*i) for i in range(-3,4)] + [(-4.42,-14.16),(4.42,-14.16)]
        for x,y in balls:
            check(x-.27,x+.27,.113)
            crown = hit((x,y,1),(0,0,-1),'Ashlar')
            assert abs(crown.z-(.383+.27))<.005
        for x,y in [(-4.38,-16.83),(-3.57,-16.83),(-2.76,-16.83)]:
            assert abs(hit((x,y,1),(0,0,-1),'Flame').z-.575)<.002
            check(x-.112,x+.112,.068)
        for m in ('Turf','Calacatta','Porphyry'):
            tex = {'Turf': folder.parents[1]/'Surfaces/Grass_Color.jpg',
                   'Calacatta': folder/'Marble.png', 'Porphyry': folder/'Mineral.png'}[m]
            assert tex.is_file()
            texid = re.search(r'guid: (\w+)',Path(str(tex)+'.meta').read_text('utf8'))[1]
            assert ('_BaseMap:\n        m_Texture: {fileID: 2800000, guid: '+texid) in (folder/('Danxia'+m+'.mat')).read_text('utf8')
        rails = re.findall(r'Rail\(side \* ([0-9.]+)f, ([^)]+)\);',source)
        assert len(rails)==2
        for raw_x, row in rails:
            x = float(raw_x)
            start,end,height = numbers(row)
            check(x-.12,x+.12,.045)
            for side in (-1,1):
                assert abs(hit((side*x,(start+end)/2+.09,2),(0,0,-1),'Enamel').z-height)<.1
        report('Visible granite, marble, lawn, 9 striped bollards and 3 flexible posts: PASS.')
    else:
        plinth = points[points[:,2]<.426]
        assert np.allclose(np.ptp(plinth,axis=0)[:2],[1.3832,.7296],atol=.002)
        assert 2.65 < points[:,2].max() < 2.84, points[:,2].max()
        assert 'new Vector3(1.383f, .43f, .73f)' in source
    meta = path.with_name(path.name+'.meta').read_text('utf8')
    assert 'addColliders: 0' in meta and 'bakeAxisConversion: 1' in meta
    for mat in data.materials:
        m = folder/(mat.name+'.mat.meta')
        assert m.is_file() and m.with_suffix('').is_file()
        guid = re.search(r'guid: (\w+)',m.read_text('utf8'))[1]
        assert ('name: '+mat.name+'\n    second: {fileID: 2100000, guid: '+guid) in meta
    report(name,len(tri),'triangles,',len(data.materials),'URP slots, XYZ bounds',points.min(0).round(3),points.max(0).round(3))


boxes = 0
for row in re.findall(r'Box\("[^"\n]+", ([^\)]+)\);',source):
    x,y,z,w,h,d = numbers(row)
    check(x-w/2,x+w/2,y-h/2)
    boxes += 2
for centre,size in re.findall(r'Collider\(root, "[^"]+", new Vector3\(([^)]+)\), new Vector3\(([^)]+)\)',source):
    # Variable-sized instances (e.g. posts) have separate surface checks above.
    if not re.fullmatch(r'[0-9., +\-f]+', centre) or not re.fullmatch(r'[0-9., +\-f]+', size):
        continue
    x,y,z = numbers(centre)
    w,h,d = numbers(size)
    check(x-w/2,x+w/2,y-h/2)
    boxes += 1
assert boxes==20 and 'e Times granite plinth' in source
report('Checked',boxes,'portal boxes, 4 railings and 1 sculpture plinth. No conflict in either lane or footway.')
report('Traffic X [157.7,166.3] [176.7,185.3], open to sky. Walk X [147.68,153.40] [189.60,195.32] height >= 2.90.')
outline = (world/'CampusOsmShoreline.cs').read_text('utf8').split('Boundary =')[1].split('};')[0]
pts = np.array([numbers(p) for p in re.findall(r'new(?: Vector2)?\(([^)]+)\)',outline)])
skip = []
for a,b in zip(pts,np.roll(pts,-1,axis=0)):
    length = np.linalg.norm(b-a)
    for k in np.arange(0,length,6):
        c = a+(b-a)*k/length
        d = a+(b-a)*min(k+6,length)/length
        x,z = [171.5,580.8]-(c+d)/2
        dx,dz = abs(c-d)*.5
        if z-dz<=5.5 and z+dz>=-25 and abs(x)<25.5+dx:
            skip.extend([c,d])
        elif abs(z+20.6)<3:
            assert abs(x)-dx>=25.5
skip = np.array(skip)
assert skip[:,0].min()<=146 and skip[:,0].max()>=197
report('6 m perimeter segments excluded:',len(skip)//2,'bounds XZ',skip.min(0).round(3),skip.max(0).round(3))
report('PASS. Static checks only. Does not include Unity import, runtime physics or surrounding game objects.')
(root/'Previews/Survey/Portal/checks.txt').write_text('\n'.join(lines)+'\n','utf8')
