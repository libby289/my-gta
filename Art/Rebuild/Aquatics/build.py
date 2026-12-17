"""Blender 5.3, -b --factory-startup. Pool-local X east, Y north, Z height, metres."""
from pathlib import Path
from math import pi, sin, cos, tau
import sys
sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0,str(HERE))
import bpy
import numpy as np
from mathutils import Vector
from palette import region, SIGNS
from finishes import GAME, materials, save, urp

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene['Centre east north'] = [497.,312.2]
scene['Yaw clockwise'] = .2104
scene['Attribution'] = 'OSM way 325191847, © OpenStreetMap contributors, ODbL. See README.md for game fit.'
mats = materials()
up = Vector((0,0,1))
deck = .205
water = .09

class Batch:
    def __init__(self, name):
        self.name = name
        self.vertices, self.faces, self.uvs = [], [], []
        self.smooth, self.slots, self.indices = [], [], []
        self.lookup = {}

    def face(self, finish, points, uv=None, smooth=False):
        slot = {'deck':'AqDeck','water':'AqBasin','silver':'AqSteel','steel':'AqSteel'}.get(finish,'AqKit')
        if slot not in self.slots:
            self.slots.append(slot)
        self.indices.append(self.slots.index(slot))
        indices = []
        for p in points:
            key = tuple(round(v,6) for v in p)
            if key not in self.lookup:
                self.lookup[key] = len(self.vertices)
                self.vertices.append(key)
            indices.append(self.lookup[key])
        assert len(set(indices)) == len(points), (finish,points)
        self.faces.append(indices)
        self.smooth.append(smooth)
        if finish == 'deck':
            uv = [(p[0]/2,p[1]/2) for p in points]
        elif finish != 'water':
            left,top,right,bottom = region(finish)
            if finish not in SIGNS and min((p-points[k-1]).length for k,p in enumerate(points)) < .075:
                # Keep the mip footprint within a single swatch on thin bars.
                left,top,right,bottom = left+42,top+42,right-42,bottom-42
            if len(points) == 4:
                uv = [(0,0),(1,0),(1,1),(0,1)]
            else:
                uv = [(.5+.47*cos(tau*i/len(points)),.5+.47*sin(tau*i/len(points))) for i in range(len(points))]
            uv = [((left+(right-left)*u)/1024,1-(bottom+(top-bottom)*v)/1024) for u,v in uv]
        self.uvs.extend(uv)

    def mesh(self):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.vertices,[],self.faces)
        for name in self.slots:
            mesh.materials.append(mats[name])
        mesh.polygons.foreach_set('material_index',np.asarray(self.indices,dtype=np.int32))
        mesh.polygons.foreach_set('use_smooth',np.asarray(self.smooth,dtype=bool))
        mesh.uv_layers.new(name='Surface').uv.foreach_set('vector',np.array(self.uvs,dtype='f').ravel())
        assert not mesh.validate(), self.name
        mesh.update()
        obj = bpy.data.objects.new(self.name,mesh)
        scene.collection.objects.link(obj)
        print(self.name, len(mesh.vertices), 'vertices', len(mesh.loop_triangles), 'triangles', self.slots)
        return obj

body, fence, gate, detail, liquid, far = batches = [
    Batch('Aq'+n) for n in ('Bowl','Fence','Gate','Near','Surface','Distant')]

# Right-handed side frames. T runs along a side, N points out of the enclosure.
class Side:
    def __init__(self, x, y):
        self.t = Vector((y,-x,0))
        self.n = Vector((x,y,0))
        self.half, self.span = ((13.2,22.8) if x else (22.8,13.2))
        self.trough, self.run = ((12.2,20.5) if x else (20.5,12.2))
    def p(self, u, v, h):
        return self.t*u + self.n*v + up*h
    def box(self, batch, c, u, v, h, width, depth, height, bevel=0):
        assert min(width,depth,height) > 0 and 2*bevel < min(width,depth,height)
        def ring(z,b):
            return [self.p(u+i*(width/2-b),v+j*(depth/2-b),z) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))]
        rows = [ring(h-height/2,0)]
        if bevel:
            rows.append(ring(h+height/2-bevel,0))
        rows.append(ring(h+height/2,bevel))
        batch.face(c,rows[0][::-1])
        batch.face(c,rows[-1])
        for lo,hi in zip(rows,rows[1:]):
            for k in range(4):
                batch.face(c,[lo[k-1],lo[k],hi[k],hi[k-1]])
    def mat(self, batch, c, u, v, z, width, depth):
        batch.face(c,[self.p(u+i*width*.5,v+j*depth*.5,z) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))])
    def placard(self, batch, c, u, v, z, width, height):
        self.box(batch,'shadow',u,v-.017,z,width+.025,.032,height+.025,.005)
        batch.face(c,[self.p(u-i*width/2,v,z+j*height/2) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))])
        for a in (-1,1):
            for b in (-1,1):
                p = self.p(u+a*(width/2-.03),v,z+b*(height/2-.032))
                tube(detail,'steel',[p-self.n*.004,p+self.n*.006],.007,6)

north,east,south,west = sides = [Side(*n) for n in ((0,1),(1,0),(0,-1),(-1,0))]

def tube(batch, c, path, r, segments=8, closed=False):
    """Parallel transport for bent pool rails, round safety floats and cord."""
    rings = []
    for i,p in enumerate(path):
        a = path[i-1] if i or closed else p
        b = path[(i+1)%len(path)] if i+1 < len(path) or closed else p
        axis = (b-a).normalized()
        if i == 0:
            u = axis.orthogonal().normalized()
        else:
            u = (u-axis*u.dot(axis)).normalized()
        v = axis.cross(u)
        rings.append([p+r*(u*cos(k*tau/segments)+v*sin(k*tau/segments)) for k in range(segments)])
    if not closed:
        batch.face(c,rings[0][::-1])
        batch.face(c,rings[-1])
    for j in range(0 if closed else 1,len(rings)):
        colour = c(j) if callable(c) else c
        lo, hi = rings[j-1], rings[j]
        for k in range(segments):
            batch.face(colour,[lo[k-1],lo[k],hi[k],hi[k-1]],smooth=True)

def coping(s):
    edge,run = s.trough,s.run
    # The long and short strips meet at mitred corners without coincident top faces.
    def band(c,lo,hi,z,group=body):
        group.face(c,[s.p(-run-lo,edge+lo,z),s.p(run+lo,edge+lo,z),
                      s.p(run+hi,edge+hi,z),s.p(-run-hi,edge+hi,z)])
    band('deck',0,.90,deck)
    if s in (north,south):
        s.mat(body,'deck',0,22.02,deck,26.20,1.24)
    s.box(body,'edge',0,edge+.06,.115,run*2,.12,.19)
    # A waterline, bullnose coping and double slip grooves.
    s.box(body,'tile',0,edge+.023,.153,run*2,.050,.071)
    s.box(body,'cobalt',0,edge+.022,.185,run*2,.052,.017)
    band('lip',0,.285,.231)
    band('ivory',0,.024,.234)
    for d in (.076,.094):
        band('grout',d,d+.007,.233,detail)
    s.box(body,'ivory',0,edge+.017,.211,run*2,.04,.039,.005)
    s.box(body,'lip',0,edge+.269,.217,run*2+.497,.031,.024)
    band('joint',.285,.487,.210)
    band('grout',.487,.495,.207)
    count = round((2*run+.74)/1.05)
    length = (2*run+.74)/count
    for k in range(count):
        s.mat(body,'grate',-run-.37+(k+.5)*length,edge+.384,.216,length,.174)
    # Joint lines at 50 cm centres and fittings to secure removable lane ropes.
    for i in range(-round(run/.50)+1,round(run/.50)):
        s.mat(detail,'grout',i*.5,edge+.142,.235,.006,.28)
    if s in (north,south):
        for lane in range(-4,5):
            u = lane*2.8
            s.mat(detail,'joint',u,edge+.182,.236,.131,.125)
            s.mat(detail,'silver',u,edge+.182,.238,.113,.108)
            s.mat(detail,'black',u,edge+.182,.239,.057,.043)
            s.mat(detail,'steel',u,edge+.182,.241,.013,.06)
            s.box(detail,'cobalt',u,edge+.124,.234,.049,.244,.005)

def ladder(s,u):
    edge = s.trough
    for arm in (-1,1):
        x = u+.274*arm
        # Extend just below the opaque surface. The campus ground stays intact.
        p = [s.p(x,edge-.285,.052),s.p(x,edge-.285,.718)]
        # Anchor to the stone beyond the overflow grating, clear of every drain slot.
        for i in range(13):
            a = pi*i/12
            p.append(s.p(x,edge+.175-.46*cos(a),.832+.262*sin(a)))
        p.extend([s.p(x,edge+.635,.718),s.p(x,edge+.635,.208)])
        tube(detail,'silver',p,.023,10)
        for z,r,c in ((.204,.072,'joint'),(.215,.065,'silver'),(.226,.041,'steel')):
            tube(detail,c,[s.p(x,edge+.635,z),s.p(x,edge+.635,z+.012)],r,12)
    s.box(detail,'steel',u,edge-.285,.137,.545,.119,.033,.006)
    for j in (-1,0,1):
        s.mat(detail,'joint',u,edge-.285+j*.031,.155,.45,.017)

def hatch(s,u,v):
    s.mat(detail,'grout',u,v,.208,.86,.66)
    s.mat(detail,'cover',u,v,.211,.812,.615)
    for j in range(12):
        s.mat(detail,'joint',u,v+(j-5.5)*.044,.213,.65,.015)
    for a in (-1,1):
        for b in (-1,1):
            s.mat(detail,'silver',u+a*.372,v+b*.269,.216,.026,.026)

def masonry(s,u,v,wide=False):
    b = gate if wide else fence
    w = .338 if wide else .255
    top = 2.56 if wide else 2.107
    s.box(b,'fascia',u,v,(top-.12)/2,w,.249,top-.12,.012)
    s.box(b,'stone',u,v,.239,w+.036,.28,.467,.012)
    s.box(b,'cobalt',u,v,.492,w+.022,.265,.047)
    s.box(b,'shadow',u,v,top-.109,w+.017,.264,.061)
    s.box(b,'ivory',u,v,top-.046,w+.046,.298,.092,.018)
    s.box(b,'trim',u,v+.126,1.28,.035,.009,1.32)

def rails(s,start,stop,count):
    v = s.half-.16
    w = (stop-start)/count
    for i in range(1,count):
        u = start+i*w
        s.box(fence,'teal',u,v,1.193,.078,.079,1.737)
        s.box(fence,'trim',u,v,2.057,.095,.094,.046,.008)
        s.box(detail,'joint',u,v,.396,.182,.16,.022)
        s.box(detail,'teal',u,v,.44,.102,.109,.072,.009)
    for i in range(count):
        mid = start+w*(i+.5)
        # Thin vertical infill between the permanent posts. No alpha-tested fence cards.
        bars = max(3,round(w/.126))
        for k in range(1,bars):
            u = mid+w*(k/bars-.5)
            s.box(detail,'teal',u,v,1.234,.019,.027,1.556)
        for z,h,d,c in ((.458,.064,.054,'teal'),(1.827,.035,.052,'trim'),(2.010,.069,.060,'teal')):
            s.box(fence,c,mid,v,z,w-.066,d,h)
        s.box(fence,'trim',mid,v,2.047,w-.066,.065,.012)
        for k in (-1,1):
            x = mid+k*(w*.5-.094)
            s.box(detail,'cover',x,v+.034,1.998,.119,.012,.066)
            s.box(detail,'silver',x,v+.043,1.998,.023,.008,.024)

def perimeter(s):
    v = s.half-.16
    end = s.span-.16
    # Continuous backing behind flamed stone units. A recessed toe meets the soil.
    runs = [(-end,-.08),(3.32,end)] if s == north else [(-end,end)]
    for start,stop in runs:
        width = stop-start
        mid = (stop+start)*.5
        s.box(fence,'grout',mid,v,.13,width,.238,.34)
        s.box(fence,'joint',mid,v,.31,width,.265,.025)
        pieces = round(width/1.32)
        step = width/pieces
        for k in range(pieces):
            u = start+(k+.5)*step
            s.box(fence,'stone' if k%7 == 3 else 'fascia',u,v+.125,.168,step-.009,.019,.265)
            s.box(fence,'lip',u,v,.354,step-.005,.30,.074,.011)
    if s in (north,south):
        for u in (-end,end):
            masonry(s,u,v)
    if s == north:
        rails(s,-end,-.08,5)
        rails(s,3.32,end,4)
    else:
        rails(s,-end,end,18 if s in (east,west) else 10)
    if s in (east,west,south):
        # Fitted to the outside of the rails, inset from the coping's outer projection.
        u = ({east:-6.27,west:6.27,south:1.304})[s]
        s.placard(fence,'warning',u,v+.068,1.412,.74,.419)

def entry():
    s = north
    v,c = 22.64,1.62
    s.box(gate,'stone',c,v,.086,3.4,.30,.244,.010)
    s.mat(detail,'joint',c,v+.095,.211,3.04,.017)
    for sign in (-1,1):
        masonry(s,c+sign*1.7,v,True)
        x = c+sign*.759
        s.box(gate,'teal',x,v,.529,1.494,.075,.572,.006)
        for i in range(8):
            s.box(gate,'trim',x+(i-3.5)*.18,v+.04,.532,.025,.022,.498)
        for j in range(1,12):
            s.box(gate,'teal',x+1.49*(j/12-.5),v,1.416,.023,.033,1.222)
        for i in (-1,1):
            s.box(gate,'teal',x+i*.719,v,1.162,.061,.079,1.844)
        for z in (.831,1.798,2.047):
            s.box(gate,'teal',x,v,z,1.493,.08,.064)
        for z in (.64,1.88):
            pin = c+sign*1.504
            tube(gate,'cover',[s.p(pin,v+.04,z-.092),s.p(pin,v+.04,z+.092)],.035)
            s.box(gate,'teal',pin,v+.054,z,.235,.017,.109)
        tube(detail,'silver',[s.p(c+.092*sign,v+.067,z) for z in (1.093,1.407)],.016)
        for z in (1.112,1.388):
            s.box(detail,'cover',c+.092*sign,v+.045,z,.026,.05,.037)
    # Locked gates, enamel lintel and recessed edge drip. All hardware stays in the plot.
    s.box(gate,'cobalt',c,v,2.323,3.601,.26,.465,.013)
    s.box(gate,'trim',c,v,2.552,3.84,.299,.056,.012)
    s.box(gate,'shadow',c,v,2.093,3.434,.28,.036)
    s.placard(gate,'title',c,v+.151,2.321,2.544,.417)
    s.placard(gate,'closed',c-.75,v+.077,1.375,1.017,.36)
    s.box(detail,'cover',c,v+.066,1.005,.328,.026,.058)
    s.box(detail,'brass',c-.02,v+.089,.953,.059,.038,.072,.006)
    tube(detail,'silver',[s.p(c-.04,v+.09,.98),s.p(c-.04,v+.09,1.03),
                          s.p(c-.02,v+.09,1.043),s.p(c,v+.09,1.03),s.p(c,v+.09,.98)],.006)

def lifering(s,u):
    # A segmented float with four retroreflective wraps and a loose perimeter cord.
    v = s.half-.32
    center = s.p(u,v,1.262)
    def point(a,d):
        return center + (s.t*cos(a)+up*sin(a))*d
    ring = [point(i*tau/48,.302) for i in range(48)]
    tube(detail,lambda j:'tape' if j%12 in (0,1,11) else 'ring',ring,.073,10,True)
    cord = [point(a,.371+.078*sin(a*2)**2) for a in np.arange(72)*tau/72]
    tube(detail,'rope',cord,.008,5,True)
    for dx in (-.125,.125):
        s.box(detail,'cover',u+dx,v+.064,1.473,.038,.177,.039)
        s.box(detail,'silver',u+dx,v-.022,1.516,.04,.016,.117)

def distant(s):
    # At a small projected size retain only the sill, apron, rails and gate mass.
    d = s.half - s.trough
    run = s.run + (1 if s in (north,south) else 0)
    s.mat(far,'cream',0,s.trough+d/2,deck,run*2,d)
    s.box(far,'fascia',0,s.half-.16,.16,2*s.span-.3,.295,.42)
    s.box(far,'teal',0,s.half-.16,2.01,2*s.span-.3,.075,.095)
    spans = 8 if s in (east,west) else 5
    for k in range(spans):
        s.box(far,'teal',(s.span-.16)*(k*2/spans-1),s.half-.16,1.2,.095,.095,1.72)
    if s == north:
        s.box(far,'cobalt',1.62,22.64,2.345,3.84,.29,.47)
        for x in (-.08,3.32):
            s.box(far,'ivory',x,22.64,1.1,.33,.26,2.3)

liquid.face('water',[(-12.2,-20.5,water),(12.2,-20.5,water),
                     (12.2,20.5,water),(-12.2,20.5,water)],[(0,0),(1,0),(1,1),(0,1)])
for s in sides:
    coping(s)
    perimeter(s)
    distant(s)
    if s in (west,east):
        for u in (-16.3,16.3):
            ladder(s,u)
    else:
        # Expansion joints, removable access covers and contrasting perimeter trim.
        hatch(s,9.82,21.78)
        s.mat(body,'edge',0,22.325,deck+.004,25.75,.088)
        for u in (-7.6,0,7.6):
            s.mat(detail,'grout',u,21.922,deck+.002,.017,1.104)
entry()
lifering(north,5.26)
lifering(south,4.36)

objects = [batch.mesh() for batch in batches]
for obj in objects:
    for x,y,z in obj.bound_box:
        assert abs(x)<=13.2001 and abs(y)<=22.8001 and z<=2.581, (obj.name,x,y,z)
name = 'EastPool.fbx'
save(name+'.meta',urp.model_meta(name,mats.keys()))
urp.export_fbx(GAME/name, objects)
objects[-1].hide_render = True
objects[-1].hide_set(True)
for image in bpy.data.images:
    if image.source == 'FILE':
        assert image.packed_file, image.name
        image.filepath_raw = '//'+Path(image.filepath).name
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'EastPool.blend'), compress=True, relative_remap=False)
