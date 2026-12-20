"""Read the actual FBX nodes and vertex arrays, then reimport in a clean background scene."""
import sys, json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from surfaces import *
from io_scene_fbx import parse_fbx

def sub(e,k): return next(i for i in e.elems if i.id==k)
def props(e):return {p.props[0].decode():p.props[4:] for p in sub(e,b'Properties70').elems}
def name(e):return e.props[1].split(b'\x00')[0].decode()
def near(a,b):return len(a)==len(b) and all(abs(i-j)<.00005 for i,j in zip(a,b))

def inspect_fbx(path,anchors):
    root,ver=parse_fbx.parse(str(path)); axes=props(sub(root,b'GlobalSettings'))
    assert [axes[k][0] for k in ('UpAxis','UpAxisSign','FrontAxis','FrontAxisSign','CoordAxis','CoordAxisSign','UnitScaleFactor')]==[1,1,2,1,0,1,100.]
    ob=sub(root,b'Objects').elems
    nodes={name(e):e for e in ob if e.id==b'Model'}
    parents={j.props[1]:j.props[2] for j in sub(root,b'Connections').elems if j.props[0]==b'OO'}
    mats={name(e) for e in ob if e.id==b'Material'}
    assert mats==set(SLOTS),mats
    assert not any(e.id in [b'Video',b'Texture'] for e in ob)
    assert parents[nodes['JadeJet'].props[0]]==0
    for obj,n in nodes.items():
        info=props(n); rotation=info.get('Lcl Rotation',(0,0,0));scale=info.get('Lcl Scaling',(1,1,1))
        assert near(rotation,(0,0,0)) and near(scale,(1,1,1)),(obj,rotation,scale)
        if obj=='JadeJet':continue
        p='GearRoot' if obj in ('LandingTrucks','BayDoors') else 'JadeJet'
        assert parents[n.props[0]]==nodes[p].props[0],obj
    for k,(x,y,z) in anchors.items():
        assert nodes[k].props[2]==b'Null',k
        position=props(nodes[k]).get('Lcl Translation',(0,0,0))
        assert near(position,(x,z,-y)),(k,position,(x,z,-y))
    for geom in [e for e in ob if e.id==b'Geometry']:
        sub(geom,b'LayerElementUV');sub(geom,b'LayerElementNormal')
    print('FBX',ver,': 100 cm / unit, right +X, up +Y, forward -Z. Identity nodes and all mounts OK.',flush=True)

if __name__=='__main__':
    from build import ANCHORS
    inspect_fbx(FBX,ANCHORS)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(FBX),use_image_search=False,use_anim=False)
    bpy.context.view_layer.update()
    for k,v in ANCHORS.items():
        p=bpy.data.objects[k].matrix_world.translation
        assert near(p,v),(k,p,v)
    coords=[]; counts={};uv_min=1;uv_max=0;bad=0;tiny=0;names=set()
    for ob in bpy.context.scene.objects:
        if ob.type!='MESH':continue
        me=ob.data;assert me.uv_layers.active,ob.name
        names.update(m.name for m in me.materials)
        coords.extend(ob.matrix_world@v.co for v in me.vertices)
        counts[ob.name]=len(me.loop_triangles)
        uv=me.uv_layers.active.uv
        for tri in me.loop_triangles:
            a,b,c=[uv[i].vector for i in tri.loops]
            uv_min=min(uv_min,*a,*b,*c);uv_max=max(uv_max,*a,*b,*c)
            if abs((b-a).cross(c-a))<1.e-15:bad+=1
            if tri.area<1.e-11:tiny+=1
    assert names==set(SLOTS),names
    bounds=[[round(f(a),6) for a in zip(*coords)] for f in (min,max)]
    print('REIMPORT',bounds,'triangles',sum(counts.values()),'UV',uv_min,uv_max,'bad UV',bad,'tiny triangles',tiny)
    assert near((bounds[0][1],bounds[1][1],bounds[0][2]),(-3.89,3.90,-.67)),bounds
    assert 5.39<bounds[1][0]-bounds[0][0]<5.41
    assert 0<=uv_min<uv_max<=1 and bad==0 and tiny==0
    def unity(v):return [round(v[i],6) for i in (0,2,1)]
    report=dict(file=FBX.name,coordinates='Unity convention in metres; derived from FBX, not a Unity runtime test',bounds=[unity(v) for v in bounds],
                anchors={k:unity(bpy.data.objects[k].matrix_world.translation) for k in ANCHORS},triangles=sum(counts.values()),by_mesh=counts,
                material_slots=sorted(names),uv_min=uv_min,uv_max=uv_max,degenerate_uv=bad,degenerate_triangles=tiny)
    (HERE/'inspection.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf8')
