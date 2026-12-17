"""Blender background checks. Only the optional placement evidence goes to Logs/FrogPass/MetroStudy."""
from pathlib import Path
import json
import sys

import bpy
import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from palette import OUT, PROJECT, HERE, SIGNS, MATS, PAVING, guid
from unity_assets import slot_id

scratch = PROJECT/'FeicuiCampus/Logs/FrogPass/MetroStudy'
evidence = {}


def meshes(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path), use_image_search=False, use_anim=False)
    objects = [o for o in bpy.context.scene.objects if o.type=='MESH']
    assert objects
    for obj in objects:
        data=obj.data
        pts = np.empty((len(data.vertices),3),dtype=np.float32)
        data.vertices.foreach_get('co',pts.ravel())
        world = np.asarray(obj.matrix_world)
        pts = pts@world[:3,:3].T+world[:3,3]
        assert np.isfinite(pts).all()
        data.calc_loop_triangles()
        indexes = np.empty((len(data.loop_triangles),3),dtype=np.int32)
        data.loop_triangles.foreach_get('vertices',indexes.ravel())
        yield obj, pts, pts[indexes]


def check_plate(obj, tri, n):
    data = obj.data
    if n:
        assert len(tri)==16
    sides = {}
    for t,face in zip(tri,data.loop_triangles):
        if data.materials[face.material_index].name!='MetroLightbox':
            continue
        uv = np.array([data.uv_layers.active.data[i].uv[:] for i in face.loops])
        px,py = np.array([0,2048])+uv.mean(axis=0)*np.array([2048,-2048])
        tile,=[k for k,(x,y,w,h) in SIGNS.items() if x<px<x+w and y<py<y+h]
        # dP/du must point to screen right and dP/dv to the sky.
        u,v = np.linalg.solve(uv[1:]-uv[0],t[1:]-t[0])
        normal = np.cross(t[1]-t[0],t[2]-t[0])
        normal /= np.linalg.norm(normal)
        assert abs(v[2])>.4 and v[2]>0 and np.dot(u,np.cross([0,0,1],normal))>.7
        assert np.dot(normal,t.mean(axis=0))>0
        sides.setdefault(tile,[]).append(tuple(np.rint(normal).astype(int)))
    if not n:
        assert sides['gateR']==[(0,-1,0)]*2 and sides['gateL']==[(0,1,0)]*2
        return
    assert set(sides)=={'head'+n,'number'+n,'map'+n}|({'towardsL','towardsR'} if n=='3' else {'crossing'})
    assert sides['head'+n].count((0,-1,0))==2 and sides['head'+n].count((0,1,0))==2
    if n=='3':
        assert sides['towardsL']==[(-1,0,0)]*2 and sides['towardsR']==[(1,0,0)]*2


def model(name):
    meta = (OUT/(name+'.fbx.meta')).read_text('utf8')
    assert all(k in meta for k in ['bakeAxisConversion: 1','addColliders: 0','globalScale: 1','importAnimation: 0'])
    vertices=[]
    for obj,pts,tri in meshes(OUT/(name+'.fbx')):
        if name=='MetroPavilion':
            assert obj.name in ('MetroPavilion_Main','MetroPavilion_Close')
        vertices.append(pts)
        cross = np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
        assert np.min(np.linalg.norm(cross,axis=1))>1e-7
        assert all(np.isfinite(v.uv[:]).all() for v in obj.data.uv_layers.active.data)
        for mat in obj.data.materials:
            assert ('name: '+mat.name+'\n    second: {fileID: 2100000, guid: '+slot_id(mat.name)) in meta
        if name.startswith('MetroExit'):
            check_plate(obj,tri,name[-1])
        if name=='MetroWalk':
            check_plate(obj,tri,None)
        if name=='MetroWalks':
            assert obj.name in ('Court1','Court2','Court3') and obj.parent is None
            assert np.allclose(obj.matrix_world.translation[:],0,atol=.00001)
            assert {m.name for m in obj.data.materials}=={'MetroStone','MetroAlloy',*(v[0] for v in PAVING.values())}
            # Check each visible layer independently, including raised tactile bars, studs and tree grilles.
            for height,tag in [(.036,''),(.042,'Ribs'),(.044,'Dots'),(.051,'Grilles')]:
                mask=np.max(np.abs(tri[:,:,2]-height),axis=1)<.00001
                assert mask.any() and (cross[mask,2]>0).all()
                evidence[obj.name+tag]=tri[mask,:,:2].astype(float).round(6).tolist()
        print(obj.name,len(tri),'tris',len(obj.data.materials),'materials')
    pts=np.vstack(vertices)
    lo,hi=pts.min(axis=0),pts.max(axis=0)
    evidence[name]=[lo.round(5).tolist(),hi.round(5).tolist()]
    if name=='MetroPavilion':
        assert len(vertices)==2 and np.allclose(np.ptp(pts,axis=0),[6.86,12.94,4.972],atol=.002)
    if name=='MetroWalk':
        assert np.allclose(hi,[1.44,.2115,2.955],atol=.004)
    if name=='MetroWalks':
        assert len(vertices)==3 and all('Court'+k in evidence for k in '123')
        # Tree well bed at 7 mm minus 24 mm half thickness, rim top at 53 + 35 mm.
        assert np.allclose([lo[2],hi[2]],[-.017,.088],atol=.0001), (lo,hi)
    print(name,'limits',lo.round(4),hi.round(4))


def nearby_geometry():
    for path in ('Roads/CampusRoadNetwork','Roads/CampusLakesideWalk','Site/CampusTerrain','Site/District'):
        shapes=[]
        for obj,pts,tris in meshes(OUT.parent/(path+'.fbx')):
            lo=tris.min(axis=1)
            hi=tris.max(axis=1)
            selection=(hi[:,0]>45)&(lo[:,0]<332)&(hi[:,1]>-640)&(lo[:,1]<-320)
            local=tris[selection]
            if not len(local):
                continue
            if path.endswith('Terrain'):
                local=local[(local[:,:,0].min(1)>100)&(local[:,:,1].max(1)<-382)]
                assert np.max(np.abs(local[:,:,2]))<.001
            if path.endswith('RoadNetwork'):
                for idx in np.flatnonzero(selection):
                    mat=obj.data.materials[obj.data.loop_triangles[idx].material_index].name
                    pedestrian=mat in ('RoadWalkSlabs','RoadSetts')
                    if pedestrian:
                        assert np.max(np.abs(tris[idx,:,2]-.045))<.0015
                    key='Sidewalk' if pedestrian else 'CarriagewayAndKerbs'
                    evidence.setdefault(key,[]).append(tris[idx,:,:2].round(4).tolist())
            for t in local:
                shapes.append(t[:,:2].round(4).tolist())
        evidence[path]=shapes
        print(path,len(shapes),'candidate faces')
    scratch.mkdir(exist_ok=True,parents=True)
    (scratch/'coverage.json').write_text(json.dumps(evidence,separators=(',',':')),encoding='utf8')


if __name__=='__main__':
    bpy.ops.wm.open_mainfile(filepath=str(HERE/'Metro.blend'),load_ui=False)
    assert all(im.packed_file for im in bpy.data.images if im.name.startswith('Metro'))
    for name,(atlas,_,_,_) in MATS.items():
        mat=(OUT/(name+'.mat')).read_text('utf8')
        assert 'guid: '+guid(atlas+'.png') in mat and 'm_Name: '+name in mat
    bpy.ops.wm.open_mainfile(filepath=str(HERE/'MetroWalks.blend'),load_ui=False)
    assert all(im.packed_file for im in bpy.data.images if im.source=='FILE' and im.filepath)
    for key in ('MetroPavilion','MetroExit1','MetroExit2','MetroExit3','MetroWalk','MetroWalks'):
        model(key)
    if '--site' in sys.argv:
        nearby_geometry()
    print('Metro FBX checks passed.')
