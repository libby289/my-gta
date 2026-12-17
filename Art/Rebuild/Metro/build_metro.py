"""Blender 5.3, background.  X right, +Y into the closed pavilion, Z up, units in metres."""
import sys
from pathlib import Path
from math import radians, pi, sin, cos
from collections import defaultdict

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from palette import HERE, OUT, MATS, TILES, SIGNS, PAVING, material
import unity_assets


class Kit:
    """Indexed solids grouped by trade in the .blend, merged by distance tier for FBX."""
    def __init__(self, name):
        self.name = name
        self.sections = defaultdict(list)
        self.part = 'Structure'
        self.detail = False

    def section(self, part, detail=False):
        self.part, self.detail = part, detail

    def solid(self, tile, vertices, faces):
        self.sections[self.detail, self.part].append((tile,vertices,faces))

    def box(self,tile,x,y,z,w,d,h,ch=0):
        a,b = w/2,d/2
        assert min(w,d,h)>0 and 0<=ch<min(a,b)
        p = [(-a,-b),(a,-b),(a,b),(-a,b)]
        if ch:
            p = [(-a+ch,-b),(a-ch,-b),(a,-b+ch),(a,b-ch),
                 (a-ch,b),(-a+ch,b),(-a,b-ch),(-a,-b+ch)]
        self.prism(tile,[(x+dx,y+dy,z-h/2) for dx,dy in p], (0,0,h))

    def prism(self,tile,p,offset):
        # CCW cap as viewed from the extrusion end.
        n = len(p)
        pts = list(p)+[tuple(Vector(v)+Vector(offset)) for v in p]
        faces = [list(reversed(range(n))),list(range(n,2*n))]
        faces += [(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]
        self.solid(tile,pts,faces)

    def tube(self,tile,a,b,r,count=10):
        delta = Vector(b)-Vector(a)
        u = delta.orthogonal().normalized()*r
        v = delta.normalized().cross(u)
        ring = [tuple(Vector(a) + cos(i*2*pi/count)*u + sin(i*2*pi/count)*v) for i in range(count)]
        self.prism(tile,ring,delta)

    def sign(self,tile,x,y,z,w,h,side='front'):
        # A separate, outward-wound face on each side keeps both languages readable.
        dx,dy = {'front':(1,0),'back':(-1,0),'right':(0,1),'left':(0,-1)}[side]
        pts = [(x+dx*a*w/2,y+dy*a*w/2,z+b*h/2) for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]]
        self.solid(tile,pts,[(0,1,2,3)])

    def object(self, label, keys, collection):
        pts, faces, tiles = [],[],[]
        for key in keys:
            for tile,verts,polys in self.sections[key]:
                start = len(pts)
                pts.extend(verts)
                faces.extend(tuple(start+i for i in p) for p in polys)
                tiles.extend([tile]*len(polys))
        data = bpy.data.meshes.new(label)
        data.from_pydata(pts,[],faces)
        data.update()
        assert not data.validate(verbose=True)
        slots = sorted({material(t) for t in tiles})
        for slot in slots:
            data.materials.append(bpy.data.materials[slot])
        uv = data.uv_layers.new(name='Metro')
        for face,tile in zip(data.polygons,tiles):
            face.material_index = slots.index(material(tile))
            if tile in PAVING:
                scale=PAVING[tile][1]
                for i,k in zip(face.loop_indices,face.vertices):
                    uv.data[i].uv = (pts[k][0]/scale,pts[k][1]/scale)
                continue
            if tile in SIGNS:
                x,y,w,h = SIGNS[tile]
                coords = [(0,0),(1,0),(1,1),(0,1)]
                scale = 2048
            else:
                x,y,w,h = TILES[tile]
                scale = 1024
                axis = max(range(3),key=lambda i:abs(face.normal[i]))
                axes = [(1,2),(0,2),(0,1)][axis]
                u,v = ([pts[k][i] for k in face.vertices] for i in axes)
                def unit(values):
                    lo,s = min(values), max(values)-min(values)
                    return [(a-lo)/max(s,.000001) for a in values]
                coords = zip(unit(u),unit(v))
            for i,(u,v) in zip(face.loop_indices,coords):
                uv.data[i].uv = ((x+u*w)/scale,1-(y+(1-v)*h)/scale)
        obj = bpy.data.objects.new(label,data)
        collection.objects.link(obj)
        return obj

    def export(self,visible,offset):
        group = bpy.data.collections.new(self.name)
        scene.collection.children.link(group)
        for key in self.sections:
            obj = self.object(key[1], [key],group)
            obj.location.x = offset
        group.hide_render = not visible
        bpy.ops.object.select_all(action='DESELECT')
        objects = []
        for close in (False,True):
            keys = [k for k in self.sections if k[0]==close]
            if not keys:
                continue
            obj = self.object(self.name+('_Close' if close else '_Main'),keys,scene.collection)
            objects.append(obj)
            obj.select_set(True)
        bpy.context.view_layer.objects.active = objects[0]
        unity_assets.remap(self.name, {m.name for o in objects for m in o.data.materials})
        bpy.ops.export_scene.fbx(filepath=str(OUT/(self.name+'.fbx')),use_selection=True,
            object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
            bake_space_transform=True,use_triangles=True,mesh_smooth_type='OFF',
            path_mode='STRIP',bake_anim=False,add_leaf_bones=False)
        for obj in objects:
            mesh = obj.data
            mesh.calc_loop_triangles()
            print(obj.name,len(mesh.loop_triangles),'triangles',len(mesh.materials),'slots')
            bpy.data.objects.remove(obj,do_unlink=True)
            bpy.data.meshes.remove(mesh)


def materials():
    for name,(atlas,metal,gloss,light) in MATS.items():
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        tree = mat.node_tree
        bsdf = tree.nodes.get('Principled BSDF')
        tex = tree.nodes.new('ShaderNodeTexImage')
        tex.location = (-550,270)
        tex.image = bpy.data.images.load(str(OUT/(atlas+'.png')),check_existing=True)
        if not tex.image.packed_file:
            tex.image.pack()
        tree.links.new(tex.outputs[0],bsdf.inputs['Base Color'])
        bsdf.inputs['Metallic'].default_value = metal
        bsdf.inputs['Roughness'].default_value = 1-gloss
        if light:
            tree.links.new(tex.outputs[0],bsdf.inputs['Emission Color'])
            bsdf.inputs['Emission Strength'].default_value = light


def paving(p):
    b = p.box
    p.section('01 · Setts and flamed stone threshold')
    # Thin, collision-free landing, with the outer edge bedded 3 cm into the grass.
    b('slate',0,3.38,-.012,6.86,12.94,.048,.16)
    for i in range(9):
        for j in range(14):
            if 2<=i<=6 and 4<=j<=12:
                continue
            b('sand' if i in (0,8) else 'granite',(i-4)*.76,3.38+(j-6.5)*.92,.021,
              .749,.908,.022)
    b('slate',0,4.485,.067,4.74,9.31,.17,.055)
    p.section('02 · Drain channels and warning pavers',True)
    b('ink',0,-2.36,.038,4.45,.178,.024)
    for i in range(61):
        b('steel',(i-30)*.072,-2.36,.052,.048,.15,.014)
    for j in range(12):
        x=(j-5.5)*.295
        b('grip',x,-1.76,.038,.289,.29,.018)
        for r in (-1,0,1):
            for i in (-1,0,1):
                b('grip',x+.085*i,-1.76+.085*r,.052,.046,.046,.012,.009)
    # Three bevelled nosings rise only to the closed shutter. No underground geometry.
    for i in range(3):
        b('sand',0,-1.071+i*.36,.05+i*.019,4.12,.358,.052+i*.04)
        b('slate',0,-1.206+i*.36,.077+i*.039,4.09,.024,.006)
    for s in (-1,1):
        x = s*1.902
        for y in (-1.435,-.48):
            p.tube('steel',(x,y,.04),(x,y,1.0),.032)
            p.tube('bright',(x,y,.032),(x,y,.165),.067)
        for h in (.61,.994):
            p.tube('bright',(x,-1.505,h),(x,-.235,h+.063),.033)
            p.tube('steel',(x,-1.505,h),(x,-1.505,h-.114),.032)
            p.tube('bright',(x,-1.505,h-.114),(x,-1.43,h-.114),.031)
            p.tube('steel',(x,-.235,h+.063),(x,-.235,h-.075),.032)
        p.tube('grip',(x,-1.476,.996),(x,-1.358,1.001),.035)

def crown(x,y):
    return 3.765-.064*y-.054*x*x


def envelope(p):
    b = p.box
    p.section('03 · Granite plinth, copings and rear spandrel')
    b('slate',0,4.505,.498,4.64,9.14,.81,.05)
    for s in (-1,1):
        for i in range(9):
            b('granite',2.325*s,.475+1.01*i,.546,.066,.995,.605)
        b('sand',s*2.312,4.505,.915,.186,9.29,.077,.02)
    for i in range(5):
        b('granite',.925*(i-2),9.08,.546,.91,.08,.605)
    b('sand',0,9.073,.915,4.72,.142,.077)
    b('ink',0,4.56,1.812,4.405,8.943,2.09)
    p.section('04 · Thermally broken window bays')
    for s in (-1,1):
        for i in range(6):
            a = i*1.5+.048
            z = a+1.408
            low = .955
            # Bottom and top edges both follow the six-bay grid. Only the soffit pitches.
            p.prism('glass' if i!=4 else 'smoke',
                    [(2.246*s-.024,y,h) for y,h in [(a,low),(z,low),(z,crown(2.25,z)-.11),(a,crown(2.25,a)-.11)]],
                    (.048,0,0))
        for i in range(7):
            y = i*1.5
            h = crown(2.25,y)-.08
            b('bright',s*2.282,y,(h+.933)/2,.159,.114,h-.933)
        b('steel',s*2.263,4.5,1.342,.137,9.06,.047)
        b('ink',s*2.307,4.5,1.337,.048,9,.019)
        b('steel',s*2.26,4.5,2.364,.133,9.06,.053)
        # End bay machine room louvres.
        b('ink',s*2.297,6.75,1.844,.061,1.10,.786)
        for j in range(9):
            b('steel',s*2.35,6.75,1.52+j*.082,.095,1.08,.024)
    for i in range(4):
        x = (i-1.5)*1.105
        b('glass',x,9.026,1.747,1.067,.078,1.64)
    for i in range(5):
        b('steel',(i-2)*1.105,9.048,1.753,.08,.124,1.61)
    b('bright',0,9.056,1.339,4.55,.122,.049)
    for y in (.018,8.996):
        for s in (-1,1):
            b('pearl',s*2.245,y,1.576,.287,.407,3.121 if y<1 else 2.632,.035)
            b('slate',s*2.245,y,.259,.328,.449,.424,.036)
    p.section('05 · End racks and rain leaders',True)
    for s in (-1,1):
        for j in range(6):
            b('gasket',s*2.30,.755+j*1.5,.976,.062,1.372,.04)
            for i in (-1,1):
                b('steel',s*2.365,.755+j*1.5+i*.47,.693,.024,.042,.093)
        x = s*2.39
        p.tube('steel',(x,8.712,.179),(x,8.712,2.84),.057)
        p.tube('steel',(x,8.712,.19),(x+s*.125,8.712,.066),.058)
        for z in (.461,1.54,2.492):
            p.tube('bright',(x,8.712,z),(x,8.712,z+.052),.068)

def canopy(p):
    b = p.box
    p.section('06 · Barrel roof, standing seams and curved steel ribs')

    def shell(mat,x0,x1,y0,y1,h,t):
        p.prism(mat,[(x,y,crown(x,y)+h) for x,y in [(x0,y0),(x1,y0),(x1,y1),(x0,y1)]],(0,0,t))

    rows = [-1.57,0,1.5,3,4.5,6,7.5,9.0,9.41]
    for i in range(10):
        x = (i-5)*.52
        for j,(a,y) in enumerate(zip(rows,rows[1:])):
            tile = 'skylight' if 3<=i<=6 and 1<=j<=6 else 'pearl'
            shell(tile,x,x+.52,a,y,-.132,.132)
        for j,y in enumerate(rows):
            width = .175 if j in (0,8) else .069
            shell('steel' if j in (0,8) else 'bright',x,x+.52,y-width/2,y+width/2,-.194,.243)
        for y in (-1.586,9.438):
            edge = y+(-.08 if y<0 else .08)
            shell('jade',x,x+.52,edge-.026,edge+.026,-.169,.075)
        if i>0:
            shell('steel',x-.018,x+.018,rows[0],rows[-1],-.012,.043)
        # Speckled dark soffit shadow behind the rear branding and front overhang.
        for y in (-.064,9.026):
            bottom = (2.79 if y<0 else 2.41)
            p.prism('gasket',[(x,y,bottom),(x,y,crown(x,y)-.101),
                            (x+.52,y,crown(x+.52,y)-.101),(x+.52,y,bottom)],(0,.083,0))

    for s in (-1,1):
        a,bx = sorted((2.41*s,2.622*s))
        shell('steel',a,bx,-1.64,9.484,-.228,.266)
        shell('pine',a-.009,bx+.009,-1.634,9.477,-.192,.126)
        shell('jade',a-.015,bx+.015,-1.638,9.477,-.174,.07)
        shell('bright',a,bx,-1.651,9.493,.02,.022)
        p.tube('steel',(s*2.24,-.142,2.289),(s*2.24,-1.303,3.32),.048)
        p.tube('bright',(s*2.24,-.142,2.51),(s*2.24,-.73,3.318),.035)
        for y in (-.98,-.38):
            b('gasket',1.18*s,y,crown(1.18,y)-.217,1.10,.174,.064)
            b('lamp',1.18*s,y,crown(1.18,y)-.256,1.012,.10,.025)
        # Projecting sign carrier fastened to the lower side mullions.
        b('ink',s*2.348,2.25,2.238,.138,2.518,.509,.018)
        b('steel',s*2.333,2.25,2.505,.154,2.556,.041)
    b('pine',0,-1.468,3.057,4.97,.325,.778,.034)
    b('ink',0,-1.586,3.057,4.875,.127,.709)
    b('bright',0,-1.479,2.662,4.988,.322,.044)
    b('ink',0,9.329,2.56,4.673,.45,.68,.024)
    b('steel',0,9.318,2.209,4.67,.459,.043)
    for x in (-1.65,-.64,.64,1.65):
        b('steel',x,-1.444,3.534,.056,.168,.24)
        b('steel',x,9.236,2.941,.054,.143,.144)

    p.section('07 · Coffer battens and front fascia fixings',True)
    for i in range(19):
        x = (i-9)*.224
        shell('steel',x-.022,x+.022,-1.338,-.12,-.188,.058)
    for s in (-1,1):
        for i in range(6):
            for j in (.116,1.382):
                y=1.5*i+j
                b('steel',s*2.377,y,crown(2.37,y)-.147,.082,.102,.143)
        for z in (.582,1.164,1.746,2.328):
            for dx in (-.075,.075):
                p.tube('steel',(s*2.245+dx,-.181,z),(s*2.245+dx,-.206,z),.018,8)

def portal(p):
    b = p.box
    p.section('08 · Closed shutter, tension guides and visitor notice')
    b('shutter',0,.013,1.469,4.28,.122,2.72)
    b('slate',0,-.098,.232,4.20,.122,.152)
    for s in (-1,1):
        b('steel',s*2.079,-.095,1.421,.114,.136,2.596)
        b('gasket',s*2.033,-.104,1.5,.043,.073,2.62)
    b('ink',0,-.073,2.783,4.256,.304,.31,.024)
    b('bright',0,-.22,2.773,4.06,.036,.199)
    b('steel',0,-.141,1.452,2.286,.104,.57,.032)
    b('ink',0,-.198,1.452,2.237,.024,.527)
    p.sign('notice',0,-.215,1.452,2.19,.478)
    p.section('09 · Rolled slats, centre lock, key switch and edge seals',True)
    for i in range(30):
        z=.315+.076*i
        b('gasket',0,-.061,z,4.09,.031,.018)
        b('steel',0,-.087,z+.018,4.098,.022,.026)
    for s in (-1,1):
        b('steel',s*.89,-.128,.424,.257,.073,.095)
        b('gasket',s*.89,-.167,.426,.154,.018,.044)
    b('bright',0,-.138,.367,.109,.093,.20)
    p.tube('ink',(0,-.18,.399),(0,-.199,.399),.029)
    b('ink',-2.229,-.214,1.363,.168,.069,.321,.016)
    p.tube('steel',(-2.23,-.247,1.313),(-2.23,-.271,1.313),.038)
    b('lamp',-2.23,-.251,1.446,.065,.021,.022)


def pylon(p):
    b = p.box
    p.section('10 · Pylon, train pictogram and visitor maps')
    x=2.844
    b('slate',x,-.006,.164,1.04,.588,.284,.052)
    b('steel',x,-.006,.381,.947,.442,.186,.034)
    b('pine',x,.012,1.382,.887,.38,1.935,.031)
    b('ink',x,-.181,1.398,.855,.051,1.348)
    b('bright',x,.024,3.149,.307,.273,1.94,.039)
    b('jade',x,-.107,3.11,.089,.026,1.85)
    b('ink',x,.012,2.49,.941,.424,.487,.033)
    p.sign('stripe',x,-.207,2.495,.89,.222)
    b('steel',x,.012,4.336,1.104,.398,1.125,.052)
    b('ink',x,.012,4.336,1.038,.435,1.042,.017)
    b('jade',x,.012,4.913,1.097,.399,.046,.022)
    b('ink',0,9.159,1.366,.976,.226,1.55,.031)
    b('bright',0,9.208,.556,1.018,.198,.104)
    b('steel',0,9.217,2.158,1.018,.198,.063)
    # Generic train icon on the back of the blade. No operator seal or fare terminal.
    b('ink',x,.205,1.427,.823,.041,.942)
    b('pearl',x,.237,1.474,.487,.023,.568)
    b('pine',x,.254,1.533,.389,.017,.224)
    for s in (-1,1):
        p.tube('lamp',(x+s*.129,.248,1.304),(x+s*.129,.268,1.304),.041)
        p.tube('bright',(x+s*.118,.248,1.206),(x+s*.206,.248,1.079),.027)
    b('ink',x,.26,1.69,.156,.023,.03)


def faces(n):
    p=Kit('MetroExit'+n)
    p.section('Exit '+n+' · headers, map boards and direction panels')
    p.sign('head'+n,0,-1.657,3.057,4.786,.634)
    p.sign('head'+n,0,9.562,2.563,4.554,.603,'back')
    p.sign('number'+n,2.844,-.212,4.336,.985,.985)
    p.sign('number'+n,2.844,.236,4.336,.985,.985,'back')
    p.sign('map'+n,2.844,-.213,1.398,.81,1.261)
    p.sign('map'+n,0,9.28,1.368,.914,1.423,'back')
    # Looking at +X, screen-right follows local +Y, towards the south gate for exit 3.
    p.sign('towardsR' if n=='3' else 'crossing',2.425,2.25,2.238,2.425,.435,'right')
    p.sign('towardsL' if n=='3' else 'crossing',-2.425,2.25,2.238,2.425,.435,'left')
    return p

def fingerpost():
    p=Kit('MetroWalk')
    b=p.box
    p.section('South gate · two-sided pedestrian marker')
    b('slate',0,0,.077,.476,.423,.208,.065)
    b('steel',0,0,.217,.35,.32,.094,.038)
    b('pine',0,0,1.421,.172,.161,2.39,.03)
    b('steel',0,0,.494,.19,.178,.48,.033)
    for s in (-1,1):
        b('jade',0,s*.082,1.495,.046,.012,1.316)
        b('steel',s*.423,0,2.321,.068,.105,.228)
        p.tube('steel',(s*.071,0,2.09),(s*.43,0,2.276),.024)
    for z in (.751,.812,2.225):
        b('bright',0,0,z,.196,.197,.032,.036)
    b('steel',0,0,2.628,2.872,.225,.594,.044)
    b('ink',0,0,2.624,2.807,.255,.531,.025)
    b('jade',0,0,2.936,2.879,.22,.038,.025)
    p.sign('gateR',0,-.135,2.624,2.74,.477)
    p.sign('gateL',0, .135,2.624,2.74,.477,'back')
    return p


def walk_preview():
    # Shift the real placement by a common offset to stay close to the camera origin.
    scene.collection.children['MetroWalk'].hide_render=False
    for group,x,y,yaw in [('MetroPavilion',183.971,-397.578,-136.4),
                          ('MetroExit3',183.971,-397.578,-136.4),('MetroWalk',153.7,-407.75,-17)]:
        for obj in scene.collection.children[group].objects:
            obj.location=(x-150,y+415,0)
            obj.rotation_euler.z=radians(-yaw)
    cam=scene.camera
    cam.location=(.35,.5,1.6)
    cam.rotation_euler=Vector((1,1,.041)).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=31
    scene.render.resolution_x,scene.render.resolution_y=1600,820
    scene.render.filepath=str(HERE/'Walk.png')
    bpy.ops.render.render(write_still=True)


def studio(only_walk=False):
    # Preview-only objects are created after export and are never saved in the production kit.
    bpy.ops.mesh.primitive_plane_add(size=500,location=(0,0,0))
    ground=bpy.context.object
    matte=bpy.data.materials.new('Test ground')
    matte.diffuse_color=(.255,.294,.262,1)
    ground.data.materials.append(matte)
    world=bpy.data.worlds.new('Spring daylight')
    world.use_nodes=True
    world.node_tree.nodes['Background'].inputs[0].default_value=(.69,.84,1,1)
    world.node_tree.nodes['Background'].inputs[1].default_value=.84
    scene.world=world
    bpy.ops.object.light_add(type='SUN')
    sun=bpy.context.object
    sun.data.energy=2.8
    sun.data.angle=.109
    sun.rotation_euler=Vector((.4,.5,-.78)).to_track_quat('-Z','Y').to_euler()
    bpy.ops.object.camera_add()
    scene.camera=bpy.context.object
    scene.render.engine='CYCLES'
    scene.cycles.samples=9
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    scene.render.resolution_percentage=100
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    if only_walk:
        walk_preview()
        return
    for name,eye,target,lens,w,h in [
        ('Entrance',(-10,-12,5.55),(0,2.02,1.96),45,1440,900),
        ('Threshold',(.65,-9.85,1.74),(.29,-.17,2.42),36,1280,800),
        ('Return',(-9,18,3.62),(.2,6,1.85),42,1280,800),
    ]:
        cam=scene.camera
        cam.location=eye
        cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
        cam.data.lens=lens
        scene.render.resolution_x,scene.render.resolution_y=w,h
        scene.render.filepath=str(HERE/(name+'.png'))
        bpy.ops.render.render(write_still=True)
    walk_preview()


if __name__=='__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.name='Line 3 · 工大翡翠湖校区站'
    scene.unit_settings.system='METRIC'
    unity_assets.surfaces()
    materials()
    pavilion=Kit('MetroPavilion')
    for work in (paving,envelope,canopy,portal,pylon):
        work(pavilion)
    pavilion.export(True,0)
    for i,offset in [(3,0),(1,11),(2,20)]:
        faces(str(i)).export(i==3,offset)
    fingerpost().export(False,-8)
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            v=area.spaces.active
            v.shading.color_type='TEXTURE'
            v.overlay.show_overlays=False
            v.region_3d.view_location=(0,2.74,1.957)
            v.region_3d.view_distance=16
            v.region_3d.view_rotation=Vector((.59,.93,-.32)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Metro.blend'),compress=True)
    if '--preview' in sys.argv:
        studio()
