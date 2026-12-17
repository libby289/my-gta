"""Blender 5.3 background authoring. Pass -- path/to/plan.json after the script name."""
import sys
import math
import random
import json
from collections import defaultdict
from pathlib import Path

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
import bpy
from mathutils import Vector
from groves import HERE, ASSETS, DEST, leaves, grove

COLORS={'Promenade':'b7b7ab','Kerbs':'838885','Deck':'af875c','Rails':'6b4734',
        'Piers':'bdb7a3','Fittings':'454f50','Stone':'8e8876','JadeWater':'467f76'}


def material(name):
    mat=bpy.data.materials.new(name)
    mat.diffuse_color=tuple((int(COLORS[name][i:i+2],16)/255)**2.2 for i in (0,2,4))+(1.,)
    mat.roughness=.19 if name=='JadeWater' else .73
    return mat


def object_mesh(name,verts,faces,uv,collection):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    assert len(mesh.polygons)==len(faces)
    mesh.uv_layers.new(name='Bank distance' if name=='JadeWater' else 'Stone and timber')
    mesh.uv_layers.active.data.foreach_set('uv',[a for pair in uv for a in pair])
    mesh.materials.append(material(name))
    obj=bpy.data.objects.new(name,mesh)
    collection.objects.link(obj)
    return obj


class Batch:
    def __init__(self):
        self.verts,self.faces,self.uv=[],[],[]

    def face(self,points):
        n=len(self.verts)
        self.verts.extend(points)
        self.faces.append(tuple(range(n,n+len(points))))
        a,b,c=map(Vector,points[:3])
        normal=(b-a).cross(c-a)
        # Orthogonal projection along the dominant face normal for tiled PBR surfaces.
        axis=max(range(3),key=lambda k:abs(normal[k]))
        i,j=((1,2),(0,2),(0,1))[axis]
        self.uv.extend((p[i],p[j]) for p in points)

    def place(self,name,group):
        return object_mesh(name,self.verts,self.faces,self.uv,group)

    def beam(self,sections):
        self.face(sections[0][::-1])
        for a,b in zip(sections,sections[1:]):
            for i in range(4):
                j=(i+1)%4
                self.face([a[i],a[j],b[j],b[i]])
        self.face(sections[-1])

    def block(self,p,across,halfwidth,depth,bottom,top):
        f=Vector((-across.y,across.x,0))
        self.beam([[p+f*t+across*x+Vector((0,0,z)) for x,z in
                    ((-halfwidth,top),(halfwidth,top),(halfwidth,bottom),(-halfwidth,bottom))]
                   for t in (-depth,depth)])


def bridge(data,spine,half,index):
    # Follow every original bend. Densify for the shallow camber and evenly spaced rails.
    pts=[Vector((*p,0)) for p in spine]
    distances=[0]
    for p,q in zip(pts,pts[1:]):distances.append(distances[-1]+(q-p).length)
    total=distances[-1]
    points=[]
    for k,(p,q) in enumerate(zip(pts,pts[1:])):
        n=max(1,round((q-p).length/2.28))
        for j in range(n):
            t=j/n
            points.append((p.lerp(q,t),distances[k]+(q-p).length*t))
    points.append((pts[-1],total))
    sections=[]
    for i,(p,d) in enumerate(points):
        before=(p-points[i-1][0]).normalized() if i else (points[1][0]-p).normalized()
        after=(points[i+1][0]-p).normalized() if i<len(points)-1 else before
        tangent=(before+after).normalized()
        across=Vector((tangent.y,-tangent.x,0))
        crown=(2.42 if index==0 else 1.12)*math.sin(math.pi*d/total)
        sections.append((p+Vector((0,0,.045+crown)),across/tangent.dot(before),d))

    def rail(name,x0,x1,h0,h1):
        data[name].beam([[p+n*x+Vector((0,0,h)) for x,h in
                          ((x0,h1),(x1,h1),(x1,h0),(x0,h0))] for p,n,d in sections])

    rail('Deck',-half,half,-.19,0.)
    for side in (-1,1):
        x=side*(half-.15)
        rail('Kerbs',x-.13,x+.13,-.025,.11)
        rail('Rails',x-.067,x+.067,1.035,1.136)
        rail('Rails',x-.041,x+.041,.33,.40)
        rail('Fittings',x-.024,x+.024,.63,.68)
        rail('Fittings',x-.024,x+.024,.83,.88)
        rail('Fittings',x*.67-.13,x*.67+.13,-.45,-.19)
        for i,(p,n,d) in enumerate(sections):
            center=p+x*n
            along=Vector((-n.y,n.x,0)).normalized()
            if i==0:center+=along*.14
            if i==len(sections)-1:center-=along*.14
            data['Rails'].block(center,n,.073,.073,.105,1.19)
            data['Fittings'].block(center,n,.096,.096,.11,.23)
            data['Fittings'].block(center,n,.089,.089,1.19,1.23)
    # Stone abutments and paired piers. No underwater wall along the span.
    last=-1
    for i,(p,n,d) in enumerate(sections):
        if i in (0,len(sections)-1):
            along=Vector((-n.y,n.x,0)).normalized()
            c=p+(.27 if i==0 else -.27)*along
            data['Piers'].block(c,n,half-.04,.26,-1.18,-.19)
        elif d<total-6 and d-last>=13.6:
            last=d
            data['Piers'].block(p,n,1.45,.46,-.76,-.45)
            for side in (-1,1):
                data['Piers'].block(p+n*side*.94,n,.305,.37,-p.z-2.10,-.76)
                data['Piers'].block(p+n*side*.94,n,.39,.42,-1.02,-.76)


def stone(batch,x,y,z,size,angle,rng):
    # Asymmetric, weathered granite at the slope break. The foot penetrates the bank.
    layers=[]
    for r,h in ((.84,-.74),(1,-.08),(.67,.34)):
        layer=[]
        for i in range(7):
            theta=math.tau*i/7
            u=size*r*math.cos(theta)*rng.uniform(.91,1.08)
            v=size*r*math.sin(theta)*rng.uniform(.59,.83)
            layer.append((x+u*math.cos(angle)-v*math.sin(angle),
                          y+u*math.sin(angle)+v*math.cos(angle),z+size*(h+rng.uniform(-.075,.075))))
        layers.append(layer)
    for a,b in zip(layers,layers[1:]):
        for i in range(len(a)):
            batch.face([a[i-1],a[i],b[i],b[i-1]])
    batch.face(layers[-1])
    batch.face(layers[0][::-1])


def export(file,objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.hide_set(False)
        obj.hide_render=False
        obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    result=bpy.ops.export_scene.fbx(filepath=str(DEST/file),use_selection=True,bake_anim=False,
        add_leaf_bones=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
        use_triangles=True,mesh_smooth_type='FACE',object_types={'MESH','EMPTY'},path_mode='STRIP')
    assert 'FINISHED' in result
    print(file,len(objects),'objects',sum(len(o.data.loop_triangles) for o in objects if o.type=='MESH'),'triangles')


def build(data):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.name='翡翠湖公园 · Jade Lake'
    scene.unit_settings.system='METRIC'
    scene['Survey']='© OpenStreetMap contributors / ODbL 1.0, relations 1300837 and 20701240'
    scene['Frame']='East=X North=Y Elevation=Z. No terrain. Mesh water exported at zero; runtime offset -0.58.'
    def collection(name):
        out=bpy.data.collections.new(name)
        scene.collection.children.link(out)
        return out
    wet=collection('01  Reservoir and island opening')
    paths=collection('02  Park walks and timber footbridges')
    greens=collection('03  Groves and reed margins')
    verts,faces=data['water']
    water=object_mesh('JadeWater',[(x,y,0) for x,y,d in verts],faces,
                      [(verts[v][2],0.) for f in faces for v in f],wet)
    water['OSM']='1300837 • outer 87472951 • inner 87474066'
    export('JadeWater.fbx',[water])
    water.location.z=-.58

    batches=defaultdict(Batch)
    for layer,mat in [('field','Promenade'),('kerbs','Kerbs')]:
        for face in data[layer]:batches[mat].face([(x,y,.045) for x,y in face])
    for index,line in enumerate(data['bridges']):
        bridge(batches,line,data['halfDeck'],index)
    rng=random.Random(1300837)
    for p in data['stones']:stone(batches['Stone'],*p,rng)
    for key,batch in batches.items():batch.place(key,paths)

    foliage=leaves('JadeLeaf',ASSETS/'Nature/CampusFoliage.png')
    canopy=leaves('JadeCanopy',DEST/'JadeCanopy.png')
    tiles=defaultdict(lambda:dict(trees=[],bushes=[],reeds=[]))
    for key in ('trees','bushes','reeds'):
        for p in data[key]:
            tile=tuple(math.floor(a/data['tile']) for a in p[:2])
            tiles[tile][key].append(p)
    # Pair small edge patches with the nearest tree cell. No independent object per plant.
    full=[key for key in tiles if tiles[key]['trees']]
    for key in list(tiles):
        if key in full:continue
        for typ in ('bushes','reeds'):
            for p in tiles[key][typ]:
                nearest=min(full,key=lambda k:math.dist((p[0]/data['tile'],p[1]/data['tile']),(k[0]+.5,k[1]+.5)))
                tiles[nearest][typ].append(p)
    for j,key in enumerate(sorted(full)):
        grove(j,tiles[key],(foliage,canopy),greens)
    export('JadePark.fbx',list(paths.objects)+list(greens.objects))
    for obj in greens.objects:
        if obj.name.endswith('_Far'):
            obj.hide_render=True
            obj.hide_set(True)
    for image in bpy.data.images:
        if image.source=='FILE' and image.has_data:image.pack()
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            v=area.spaces.active
            v.clip_end=8000
            v.shading.color_type='MATERIAL'
            v.region_3d.view_distance=1920
            v.region_3d.view_location=(-866,50,0)
            v.region_3d.view_rotation=Vector((-.42,.26,-1)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'JadeLake.blend'),compress=True)
    print(len(full),'tree cells.')


if __name__=='__main__':
    source=Path(sys.argv[sys.argv.index('--')+1])
    build(json.loads(source.read_text('utf8')))
