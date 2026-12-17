"""Re-import and inspect actual FBXs. Optional Cycles previews go in a dedicated Logs directory."""
from pathlib import Path
import sys
import math
import json
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent/"Architecture"))
import model_windows as windows
import unity_assets as u
from facade_materials import blender_materials

TEMP = HERE.parents[2] / "FeicuiCampus/Logs/FrogPass/ServiceStudy_0836"
TEMP.mkdir(exist_ok=True,parents=True)
sites = {"Clinic":("training",-24.57143,-20,0), "Post":("north",9.8125,-12,0),
         "Market":("north",-9.8125,-12,0), "Books":("north",-24,-4.8,90)}
hosts = {"training":(93,414,0),"north":(74,451,180),"welcome":(119,467,-90)}


def pose(x,z,yaw):
    return Matrix.Translation((x,z,0)) @ Matrix.Rotation(-math.radians(yaw),4,'Z')


def import_meshes(path, transform, surfaces):
    previous=set(bpy.data.objects)
    bpy.ops.wm.fbx_import(filepath=str(path))
    bpy.context.view_layer.update()
    objects=[]
    for ob in set(bpy.data.objects)-previous:
        if ob.type!='MESH':
            continue
        world=ob.matrix_world.copy()
        ob.parent=None
        ob.matrix_world=transform @ world
        for slot in ob.material_slots:
            name=slot.material.name.split('.')[0]
            assert name in surfaces,(name,path)
            slot.material=surfaces[name]
        objects.append(ob)
    bpy.context.view_layer.update()
    return objects


def geometry(ob, inv=None):
    mat=ob.matrix_world
    if inv is not None:
        mat=inv @ mat
    return [mat @ p.co for p in ob.data.vertices]


def bvh(ob):
    return BVHTree.FromPolygons(geometry(ob),[p.vertices[:] for p in ob.data.polygons],epsilon=.0001)


def validate():
    if not bpy.app.background:
        raise RuntimeError("Run this script in a separate Blender background process.")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    old=blender_materials(u.ARCH/"Textures")
    host_materials={m.name:m for m in old.values()}
    inserts={m.name:m for m in windows.materials()}
    buildings={}
    for name,coords in hosts.items():
        buildings[name]=import_meshes(u.ARCH/("FCX_"+name+".fbx"),pose(*coords),host_materials)
    bs={name:[bvh(m) for m in objs] for name,objs in buildings.items()}
    info={}
    for name,(host,x,z,yaw) in sites.items():
        matrix=pose(*hosts[host]) @ pose(x,z,yaw)
        inverse=matrix.inverted()
        objs=import_meshes(u.SERVICES/(name+".fbx"),matrix,inserts)
        assert len(objs)==2
        assert {o.active_material.name for o in objs}==set(u.SURFACES)
        pts,faces=[],0
        for ob in objs:
            pts+=geometry(ob,inverse)
            mesh=ob.data
            assert mesh.uv_layers.active and len(mesh.uv_layers.active.data)==len(mesh.loops)
            mesh.calc_loop_triangles()
            faces+=len(mesh.loop_triangles)
            assert min(f.area for f in mesh.loop_triangles)>1e-10
            mesh_bvh=bvh(ob)
            for body in bs[host]:
                assert not body.overlap(mesh_bvh),(name,ob.name,"intersection with FCX host")
        low=[round(min(a),5) for a in zip(*pts)]
        high=[round(max(a),5) for a in zip(*pts)]
        # Match the original polygon in situ, rather than assuming the FBX follows the generator.
        panes=[]
        for ob in buildings[host]:
            v=geometry(ob,inverse)
            for f in ob.data.polygons:
                if ob.data.materials[f.material_index].name!="FCX_GlassMid":continue
                corners=[v[i] for i in f.vertices]
                if max(abs(p.y-.29) for p in corners)<.001 and min(p.z for p in corners)<.84:
                    if min(p.x for p in corners)<0<max(p.x for p in corners):
                        panes.append(corners)
        assert len(panes)==1,(name,panes)
        corners=panes[0]
        gaps=(low[0]-min(c.x for c in corners),max(c.x for c in corners)-high[0],
              low[2]-min(c.z for c in corners),max(c.z for c in corners)-high[2])
        assert min(gaps)>.03 and low[1]>.002 and high[1]<.211
        print(name,"triangles",faces,"bounds",low,high,"jamb and sill margins (mm)",[round(x*1000) for x in gaps])
        info[name]=dict(triangles=faces,low=low,high=high,
                        origin=[round(a,4) for a in matrix.to_translation()],
                        gaps_mm=[round(x*1000) for x in gaps])
    (TEMP/"audit.json").write_text(json.dumps(info,indent=2),encoding="utf8")
    return sites


def setup():
    sc=bpy.context.scene
    sc.render.engine='CYCLES'
    sc.cycles.device='CPU'
    sc.cycles.samples=8
    sc.cycles.use_denoising=True
    sc.cycles.max_bounces=3
    sc.render.threads_mode='FIXED'
    sc.render.threads=5
    sc.render.resolution_percentage=100
    sc.render.image_settings.file_format='PNG'
    sc.render.image_settings.color_mode='RGB'
    sc.view_settings.view_transform='AgX'
    sc.view_settings.look='AgX - Medium High Contrast'
    sc.view_settings.exposure=.48
    sc.world=bpy.data.worlds.new("Open shade")
    sc.world.color=(.68,.76,.87)
    bpy.ops.object.light_add(type='SUN', location=(0,0,30))
    sun=bpy.context.object
    sun.data.energy=2.3
    sun.data.angle=.16
    sun.data.color=(1,.877,.73)
    sun.rotation_euler=Vector((-.52,-.4,-1)).to_track_quat('-Z','Y').to_euler()
    bpy.ops.mesh.primitive_plane_add(size=260, location=(90,444,-.007))
    paving=bpy.data.materials.new("Reference floor")
    paving.diffuse_color=(.25,.26,.238,1)
    bpy.context.object.data.materials.append(paving)
    bpy.ops.object.camera_add()
    sc.camera=bpy.context.object
    return sc


def photograph(sc,name,eye,target,lens,w=1260,h=728):
    camera=sc.camera
    camera.location=eye
    camera.rotation_euler=(Vector(target)-Vector(eye)).to_track_quat('-Z','Y').to_euler()
    camera.data.lens=lens
    camera.data.clip_end=300
    sc.render.resolution_x=w
    sc.render.resolution_y=h
    sc.render.filepath=str(TEMP/(name+".png"))
    bpy.ops.render.render(write_still=True)


if __name__=="__main__":
    validate()
    if "--render" in sys.argv:
        scene=setup()
        for name,(host,x,z,yaw) in sites.items():
            m=pose(*hosts[host]) @ pose(x,z,yaw)
            offset=-.79 if name in ("Post","Books") else .68
            distance=windows.openings[name]*1.05
            photograph(scene,name,m@Vector((offset,-distance,1.64)),
                       m@Vector((0,.04,2.01)),30)
        photograph(scene,"North",(74,484,1.71),(74,463,2.8),26,1600,540)
