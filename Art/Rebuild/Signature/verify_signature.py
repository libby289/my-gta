"""Read the exported FBX in a fresh scene, test the contract and render study views."""
import sys,json,math,hashlib
from pathlib import Path
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_signature import PLOTS,DEST,HERE,PREVIEW,check_meta,blender_materials,science
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def inspect(key):
    b,center,guid,_=PLOTS[key]
    path=DEST/f'FCX_{key}.fbx'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path),use_anim=False,use_image_search=False)
    bpy.context.view_layer.update()
    root=bpy.data.objects['FCX_'+key]
    expected={'Fittings','Shell'} | ({'Canopy'} if key=='library' else set())
    assert {o.name for o in root.children}==expected
    assert root.matrix_world.translation.length<.001
    points=[]
    used=set()
    triangles={}
    trees=[]
    structure=None
    for obj in root.children:
        me=obj.data
        assert me.uv_layers and not me.validate()
        me.calc_loop_triangles()
        verts=[obj.matrix_world @ v.co for v in me.vertices]
        points.extend(verts)
        used.update(m.name for m in me.materials)
        triangles[obj.name]=len(me.loop_triangles)
        trees.append(BVHTree.FromPolygons(verts,[tuple(t.vertices) for t in me.loop_triangles],all_triangles=True))
        if obj.name=='Shell': structure=trees[-1]
    check_meta(key,used)
    bounds=[[round(fn(p[i] for p in points),3) for i in range(3)] for fn in (min,max)]
    print(key,'bounds',bounds,'triangles',triangles,flush=True)
    assert abs(bounds[0][0]+b.width/2)<.5 and abs(bounds[1][0]-b.width/2)<.5
    assert abs(bounds[1][1]-b.depth/2)<.5 and abs(bounds[0][2])<.1
    assert abs(bounds[1][2]-(67.26 if key=='library' else b.height))<.01
    floor=1.2 if key=='library' else science.FLOOR
    # Intersect the walking clearance with the imported triangles. Begin over the approach
    # and continue through the vestibule, stopping before the C# rear lining.
    def clear(a,b,c,d,l,h):
        verts=[(x,y,z) for z in (l,h) for y in (c,d) for x in (a,b)]
        faces=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)]
        envelope=BVHTree.FromPolygons(verts,faces)
        assert not any(t.overlap(envelope) for t in trees),(a,b,c,d,l,h)
        assert not any(a<v.x<b and c<v.y<d and l<v.z<h for v in points)
    z=-b.depth*.5
    clear(-1.2,1.2,z-7.3,z+(3.69 if key=='library' else 2.99),floor+.012,floor+2.30)
    treads=[]
    if key=='library':
        for i in range(8):
            y=z-6.2+.69*i+.34
            for x in (-1.,0.,1.):
                h=structure.ray_cast((x,y,2),(0,0,-1),3)[0].z
                assert abs(h-.15*(i+1))<.0001
                if x==0: treads.append(round(h,3))
    else:
        # The entire arcade must be open at human height in the exported art, not just in physics.
        clear(-5.9,5.9,-28,28,.10,5.3)
        clear(-science.HALF-3,-science.HALF+2,science.DOOR_Z-1.2,science.DOOR_Z+1.2,floor+.02,floor+2.3)
        for x in (-5.,-2.,0.,2.,5.):
            for y in range(-27,28):
                hit=structure.ray_cast((x,y,2),(0,0,-1),3)[0]
                assert hit and abs(hit.z-floor)<.001,(x,y,hit)
    return dict(fbx=path.name,sha256=hashlib.sha256(path.read_bytes()).hexdigest(),guid=guid,
                center_xz=center,yaw=b.yaw,body_wdh=[b.width,b.depth,b.height],bounds_x_depth_height=bounds,
                triangles=triangles,materials=sorted(used),uv0=True,entry_clear_m=[2.4,2.3],
                threshold_depth=-62.4 if key=='library' else science.DOOR_Z,landing_m=floor,
                approach='8 steps' if treads else 'level west door from N-S passage',step_heights_m=treads,
                **({} if treads else dict(threshold_x=-science.HALF,door_yaw=-90,
                                        tested_passage_width_height_m=[11.8,5.2],deck_samples=275)))


VIEWS={
'science': [('south',(-81,-250,60),(-6,-1,32),42),('north',(115,238,79),(8,0,31),42),
            ('portal',(10,-67,4.0),(0,-20,7.9),41),('passage',(-1,12,2.35),(0,-24,3.6),37)],
'library': [('east',(109,-218,65),(0,-5,24),41),('lake',(198,49,36),(12,-8,29),40),
            ('west',(-140,195,105),(0,0,23),41),('portico',(-5,-116,2.35),(0,-62,9.8),44)]}


def render(key,only):
    scene=bpy.context.scene
    # Replace FBX basic preview shaders by the same packed Architecture materials used in source.
    for mat in list(bpy.data.materials):mat.name='raw.'+mat.name
    mats=blender_materials(DEST/'Textures')
    for o in scene.objects:
        if o.type!='MESH':continue
        for i,mat in enumerate(o.data.materials):o.data.materials[i]=mats[mat.name[8:]]
    scene.render.engine='CYCLES'
    scene.cycles.samples=5
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    scene.render.resolution_percentage=100
    scene.render.resolution_x=1520
    scene.render.resolution_y=880
    scene.render.image_settings.file_format='PNG'
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    world=scene.world=bpy.data.worlds.new('Daylight')
    world.use_nodes=True
    bg=world.node_tree.nodes.get('Background')
    bg.inputs[0].default_value=(.61,.78,1,1)
    bg.inputs[1].default_value=.85
    bpy.ops.mesh.primitive_plane_add(size=4000,location=(0,0,-.014))
    mat=bpy.data.materials.new('Studio paving')
    mat.diffuse_color=(.46,.48,.46,1)
    bpy.context.object.data.materials.append(mat)
    bpy.ops.object.light_add(type='SUN')
    sun=bpy.context.object
    sun.data.energy=3.45
    sun.data.color=(1,.885,.758)
    sun.data.angle=.085
    bpy.ops.object.camera_add()
    cam=scene.camera=bpy.context.object
    cam.data.clip_end=3500
    for tag,eye,at,lens in VIEWS[key]:
        if only and tag not in only:continue
        sun.rotation_euler=Vector((-.72 if eye[0]<0 else .72,1.14 if eye[1]<0 else -1.14,-1.21)).to_track_quat('-Z','Y').to_euler()
        cam.location=eye
        cam.rotation_euler=(Vector(at)-Vector(eye)).to_track_quat('-Z','Y').to_euler()
        cam.data.lens=lens
        scene.render.filepath=str(PREVIEW/f'{key}_{tag}.png')
        bpy.ops.render.render(write_still=True)


if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    PREVIEW.mkdir(exist_ok=True,parents=True)
    results={k:inspect(k) for k in PLOTS}
    (HERE/'verification.json').write_text(json.dumps(results,indent=2)+'\n',encoding='utf8')
    print('Verified both local FBX exports',flush=True)
    if '--render' in args:
        for k in PLOTS:
            inspect(k)
            render(k,args[args.index('--render')+1:])
