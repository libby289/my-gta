"""Blender background round-trip and static corridor checks. Does not open Unity."""
import math, re
from pathlib import Path
import bpy
import numpy as np

root = Path(__file__).resolve().parents[3]
assets = root/'FeicuiCampus/Assets/FeicuiCampus'
folder = assets/'Resources/Rebuild/Portal'
world = assets/'Scripts/World'
source = (world/'CampusGateModels.cs').read_text('utf8').split('internal static void BuildSideGates')[0]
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
        assert min(v[1] for v in points if v[2]<2.4 and abs(v[0])<3.5 and v[2]>1.4)<-.5
    meta = path.with_name(path.name+'.meta').read_text('utf8')
    assert 'addColliders: 0' in meta and 'bakeAxisConversion: 1' in meta
    for mat in data.materials:
        m = folder/(mat.name+'.mat.meta')
        assert m.is_file() and m.with_suffix('').is_file()
        guid = re.search(r'guid: (\w+)',m.read_text('utf8'))[1]
        assert ('name: '+mat.name+'\n    second: {fileID: 2100000, guid: '+guid) in meta
    report(name,len(tri),'triangles,',len(data.materials),'URP slots, XYZ bounds',points.min(0).round(3),points.max(0).round(3))


def numbers(text):
    return [float(v.strip().rstrip('f')) for v in text.split(',')]

boxes = 0
for row in re.findall(r'Box\("[^"\n]+", ([^\)]+)\);',source):
    x,y,z,w,h,d = numbers(row)
    check(x-w/2,x+w/2,y-h/2)
    boxes += 2
for centre,size in re.findall(r'Collider\(root, "[^"]+", new Vector3\(([^)]+)\), new Vector3\(([^)]+)\)',source):
    x,y,z = numbers(centre)
    w,h,d = numbers(size)
    check(x-w/2,x+w/2,y-h/2)
    boxes += 1
assert boxes==20 and 'new Vector3(3.64f, 1.13f, 1.92f)' in source
report('Checked',boxes,'portal boxes and 1 sculpture plinth. No conflict in either lane or footway.')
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
