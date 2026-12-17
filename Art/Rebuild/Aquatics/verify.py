"""Offline asset and clearance check, in a fresh Blender 5.3 process. Writes nothing."""
from pathlib import Path
import json
import math
import re
import sys
import uuid
import bpy
import numpy as np

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
ASSETS = ROOT/'FeicuiCampus/Assets'
RB = ASSETS/'FeicuiCampus/Resources/Rebuild'
GAME = RB/'Aquatics'
SCRIPT = ASSETS/'FeicuiCampus/Scripts/World/CampusAquatics.cs'
RAW = HERE.parent/'Survey/research/raw'
read = lambda f: f.read_text(encoding='utf-8-sig')

def meta(f):
    return f.with_name(f.name+'.meta')

def check_assets():
    ours = [GAME,SCRIPT]+[p for p in GAME.iterdir() if p.suffix!='.meta']
    modes = {'.cs':'MonoImporter', '.mat':'NativeFormatImporter', '.shader':'ShaderImporter',
             '.png':'TextureImporter', '.fbx':'ModelImporter', '':'DefaultImporter'}
    ids = {}
    for p in ours:
        guid = uuid.uuid5(uuid.NAMESPACE_URL, 'feicui-campus.local/rebuild/aquatics/'+p.name).hex
        content = read(meta(p))
        assert 'guid: '+guid+'\n' in content and modes[p.suffix]+':' in content, p
        assert guid not in ids
        ids[guid] = p
    for p in GAME.glob('*.meta'):
        assert p.with_suffix('').exists(), p
    for p in ASSETS.rglob('*.meta'):
        with p.open('rb') as stream:
            match = re.search(rb'(?m)^guid: ([0-9a-f]{32})',stream.read(256))
        if match and match[1].decode() in ids:
            assert p == meta(ids[match[1].decode()]), 'GUID collision: '+str(p)
    refs = set()
    fbx = read(meta(GAME/'EastPool.fbx'))
    assert 'addColliders: 0' in fbx and 'bakeAxisConversion: 1' in fbx
    bindings = dict(re.findall(r'name: (Aq\w+)\s+second: \{fileID: 2100000, guid: (\w+)',fbx))
    for name,guid in bindings.items():
        mat = ids[guid]
        assert mat.name == name+'.mat'
        for link in re.findall(r'\{fileID: (?:2800000|4800000), guid: (\w+)',read(mat)):
            if link!='933532a4fcc9baf4fa0491de14d08ed7': # package Lit
                refs.add(ids[link].name)
    assert refs == {f.name for f in GAME.iterdir() if f.suffix in ('.png','.shader')}
    assert 'sRGBTexture: 0' in read(meta(GAME/'AqRipple.png'))
    assert 'textureType: 1' in read(meta(GAME/'AqDeck_Normal.png'))
    print('Unique GUIDs:',len(ids),'  mapped materials:',sorted(bindings))
    return bindings

def import_model(key):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    result = bpy.ops.import_scene.fbx(filepath=str(RB/(key+'.fbx')),use_image_search=False,use_anim=False)
    assert result=={'FINISHED'}
    return list(bpy.context.scene.objects)

def vertices(ob):
    return np.array([tuple(ob.matrix_world @ v.co) for v in ob.data.vertices])

def verify_model():
    bindings = check_assets()
    bpy.ops.wm.open_mainfile(filepath=str(HERE/'EastPool.blend'),load_ui=False,use_scripts=False)
    source = {o.name:len(o.data.loop_triangles) for o in bpy.context.scene.objects}
    images = [i for i in bpy.data.images if i.source=='FILE']
    assert len(images)==5 and all(i.packed_file and i.size[0] and i.size[1] for i in images)
    for img in images:
        if (GAME/img.name).exists():
            assert img.packed_file.data == (GAME/img.name).read_bytes(), img.name
    objects = import_model('Aquatics/EastPool')
    script = read(SCRIPT)
    assert set(source)==set(re.findall(r'Mesh\("(Aq\w+)"\)',script))=={o.name for o in objects}
    assert 'new(497f, 0f, 312.2f)' in script and 'Quaternion.Euler(0f, .2104f, 0f)' in script
    assert 'HalfWidth = 13.2f, HalfLength = 22.8f' in script
    assert 'isTrigger = true' not in script
    slots = set()
    counts = {}
    for obj in objects:
        assert obj.type=='MESH' and not obj.parent, obj.name
        mesh = obj.data
        mesh.calc_loop_triangles()
        vs = vertices(obj)
        assert np.isfinite(vs).all()
        assert np.all(np.abs(vs[:,:2]) <= [13.2001,22.8001])
        assert vs[:,2].min() >= -.0801 and vs[:,2].max() <= 2.5801
        assert min(t.area for t in mesh.loop_triangles)>1e-10
        assert len(mesh.loop_triangles)==source[obj.name]
        uv = np.array([tuple(item.vector) for item in mesh.uv_layers.active.uv])
        assert np.isfinite(uv).all()
        tri_uv = uv[np.array([tuple(t.loops) for t in mesh.loop_triangles])]
        a,b = tri_uv[:,1]-tri_uv[:,0],tri_uv[:,2]-tri_uv[:,0]
        assert np.min(np.abs(a[:,0]*b[:,1]-a[:,1]*b[:,0]))>1e-12
        slots.update(m.name for m in mesh.materials)
        counts[obj.name] = len(mesh.loop_triangles)
        if obj.name == 'AqSurface':
            assert np.allclose(vs.min(0),[-12.2,-20.5,.09],atol=.0001)
            assert np.allclose(vs.max(0),[12.2,20.5,.09],atol=.0001)
            for poly in mesh.polygons:
                assert (obj.matrix_world.to_3x3() @ poly.normal).z > .99
            for i,loop in enumerate(mesh.loops):
                assert np.allclose(vs[loop.vertex_index,:2],(uv[i]-.5)*[24.4,41],atol=.0001)
        if obj.name == 'AqGate':
            assert vs[:,1].min()>22.48
            assert abs(.5*(vs[:,0].min()+vs[:,0].max())-1.62)<.001
        print(obj.name,'triangles',counts[obj.name],'min',vs.min(0).round(4),'max',vs.max(0).round(4))
    assert slots==set(bindings)
    near = sum(counts.values())-counts['AqDistant']
    print('Near / middle / distant',near,near-counts['AqNear'],counts['AqSurface']+counts['AqDistant'])

def osm(name,key):
    doc = json.loads(read(RAW/(name+'.json')))
    w = next(e for e in doc['elements'] if e['type']=='way' and e['id']==key)
    assert w['tags']['access']=='no' and w['tags']['leisure']=='swimming_pool'
    return [((p['lon']-117.19785)*111195*math.cos(math.radians(31.77148)),
             (p['lat']-31.77148)*111195) for p in w['geometry'][:-1]]

def rectangle(x,z,w,length,yaw):
    a = math.radians(yaw)
    return [(x+u*math.cos(a)+v*math.sin(a), z+v*math.cos(a)-u*math.sin(a))
            for u,v in ((-w/2,length/2),(w/2,length/2),(w/2,-length/2),(-w/2,-length/2))]

def edges(points):
    return zip(points,points[1:]+points[:1])

def signed(a,b,p):
    return (b[0]-a[0])*(p[1]-a[1])-(b[1]-a[1])*(p[0]-a[0])

def separation(boundary,tri):
    # Separating axes work even for vertical faces projected to a segment.
    gaps = []
    for a,b in (*edges(boundary),*edges(tri)):
        length = math.dist(a,b)
        if length<1e-8: continue
        r = [signed(a,b,p) for p in boundary]
        t = [signed(a,b,p) for p in tri]
        gaps.append(max(min(r)-max(t),min(t)-max(r))/length)
    return max(gaps)

def nearby_triangles(model,offset=(0,0),collision=False):
    for obj in import_model(model):
        if obj.type!='MESH' or (collision and not obj.name.endswith('_Collision')): continue
        vs = vertices(obj)[:,:2]+offset
        if np.any(vs.max(axis=0)<[470,278]) or np.any(vs.min(axis=0)>[530,353]):continue
        obj.data.calc_loop_triangles()
        tris = vs[np.array([tuple(t.vertices) for t in obj.data.loop_triangles])]
        near = np.all(tris.max(axis=1)>[470,278],axis=1)&np.all(tris.min(axis=1)<[530,353],axis=1)
        for tri in tris[near]:
            yield tri.tolist()

def route_clearances(boundary):
    src = read(SCRIPT.with_name('CampusOsmShoreline.cs'))
    routes = re.findall(r'new CampusRoute\(([\d.]+)f?, (true|false), (.+?)\),? // (.*)',src)
    assert len(routes)==src.count('new CampusRoute(')
    gaps = []
    for width,paved,points,tag in routes:
        pts = [(float(x),float(z)) for x,z in re.findall(r'new Vector2\(([-\d.]+)f?, ([-\d.]+)f?\)',points)]
        assert len(pts)>=2
        half = float(width)/2 + (2.2 if paved=='true' else 0)
        for a,b in zip(pts,pts[1:]):
            # Test the complete strip, including round endcaps. The SAT gap is conservative.
            gaps.append((separation(boundary,[a,b])-half,tag,a,b))
    walk = min(gaps)
    print('Narrowest route setback',walk,'of',len(gaps),'segments')
    assert walk[0]>.9
    assert any(row[1]=='931362744' for row in gaps)

def check_fit():
    original = osm('osm_leisure_sport',325191847)
    assert original == osm('landuse_poi',325191847)
    boundary = rectangle(497,312.2,26.4,45.6,.2104)
    print('Outer corners NW NE SE SW', np.array(boundary).round(4))
    roads = list(nearby_triangles('Roads/CampusRoadNetwork'))
    shell = list(nearby_triangles('Colleges/Fitness',(498.817,352.699),True))
    gate = (498.7495,345.5753)
    direction = math.atan2(gate[0]-498.7101,gate[1]-341.4455)
    ramp = rectangle(gate[0]-5.47*math.sin(direction),gate[1]-5.47*math.cos(direction),
                     12.7,2.5,math.degrees(direction))
    route_clearances(boundary)
    # Current Survey/plan.py cuts the north apron against the oriented pool
    # footprint with a 15 mm buffer. Its edge is a seam, not a path centreline.
    seam = min(separation(boundary,t) for t in roads)
    building = min(separation(boundary,t) for t in shell)
    approach = separation(boundary,ramp)
    print('Paving seam, ramp, Fitness collision shell (m)',seam,approach,building)
    assert seam>0 and approach>3.8 and building>6.38

verify_model()
check_fit()
print('EastPool verification passed')
