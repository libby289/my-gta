"""Blender 5.3, background, factory-startup. All geometry is east, north, up in metres."""
import sys, math, json, re, hashlib
from pathlib import Path
from collections import Counter
sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
ASSETS = REPO / 'FeicuiCampus/Assets/FeicuiCampus'
OUT = ASSETS / 'Resources/Rebuild/Colleges'
RESEARCH = HERE.parent/'Survey/research'
sys.path[:0] = [str(HERE.parent / p) for p in ('Site','Architecture')]
from fit_site import xyz, area, ORIGIN
from facade_materials import blender_materials
import bpy
from mathutils import Vector
from mathutils.geometry import tessellate_polygon
import numpy as np

# Name, sign, ways, storeys, entrance (part, original edge index, fraction), clear width.
LOTS = [
 ('Design','建艺馆',[324908686],[6],(0,1,.40),16.8),
 ('Lab01','1号实验楼',list(range(330067524,330067529)),[5,4,4,5,3],(1,3,.5),7.5),
 ('Lab02','2号实验楼',list(range(330067529,330067534)),[5,4,4,5,3],(1,3,.5),7.5),
 ('Lab05','5号实验楼',[330067534],[5],(0,3,.5),9.8),
 ('Food','食品与生物工程学院',[1487843459],[6],(0,7,.50),12.2),
 ('CollegeA','新工训大楼 A 座',[1488748974],[3],(0,11,.5),10.6),
 ('CollegeB','新工训大楼 B 座',[1488748975],[9],(0,2,.5),10.6),
 ('Fitness','体测中心',[325191848],[2],(0,1,.5),8.8),
 ('Lab03','3号实验楼',[330067522],[5],(0,2,.5),7.5),
 ('Lab04','4号实验楼',[330067520],[5],(0,2,.5),7.5)]
# Raw relation geometry has a closing point, and no guaranteed orientation.
# Keep the source order for door indices. Reorient only while building walls.
COURTS={'Lab03':(4625669,330067523),'Lab04':(4625668,330067521)}
TRAINING={'CollegeA':22.9,'CollegeB':42.5}
CHANGED=set(COURTS)|set(TRAINING)
LINK_X=369.5
HALF_PASSAGE=3.0
DATA = json.loads((RESEARCH/'overpass_campus.json').read_text('utf8'))
IDS = [i for _,_,ways,*_ in LOTS for i in ways]
def osm_ring(feature):
    p=feature['geometry']
    assert p[0]==p[-1]
    return [xyz((v['lon'],v['lat'])) for v in p[:-1]]

RINGS={f['id']:osm_ring(f) for f in DATA['elements'] if f['type']=='way' and f['id'] in IDS}
RELATIONS={e['id']:e for e in json.loads((RESEARCH/'raw/relations.json').read_text('utf8'))['elements']
           if e['type']=='relation'}
for kind,title,ways,*_ in LOTS:
    if kind not in COURTS:continue
    rel,hole=COURTS[kind]
    survey=next(e for e in DATA['elements'] if e['type']=='relation' and e['id']==rel)
    assert survey['tags']['name']==title and survey['members']==RELATIONS[rel]['members']
    assert {m['role']:m['ref'] for m in survey['members']}=={'outer':ways[0],'inner':hole}
    for member in survey['members']: RINGS[member['ref']]=osm_ring(member)
assert len(RINGS)==20 and len(set(IDS))==18
OUT.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
SCENE = bpy.context.scene
SCENE.unit_settings.system='METRIC'
bpy.context.preferences.filepaths.save_version=0
MAT = blender_materials(OUT.parent/'Architecture/Textures')
FONT = bpy.data.fonts.load('C:/Windows/Fonts/simhei.ttf')
CUBE = [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
UV = [(0,0),(1,0),(1,1),(0,1)]

def edges(ring): return zip(ring,ring[1:]+ring[:1])
def segment(a,b): return tuple(sorted((a,b)))

class Batch:
    def __init__(self):
        self.verts=[]; self.faces=[]; self.slots=[]; self.materials={}; self.uv=[]
    def add(self,mat,points,faces):
        offset=len(self.verts); self.verts.extend(points)
        slot=self.materials.setdefault(mat,len(self.materials))
        for face in faces:
            self.faces.append(tuple(i+offset for i in face)); self.slots.append(slot)
            if mat.startswith('Glass') and len(face)==4: self.uv.extend(UV)
            else:
                a,b,c=(points[i] for i in face[:3]); d=2.4 if mat!='Wood' else 1.8
                if abs(a[2]-b[2])+abs(a[2]-c[2])<.0001: u,v=0,1
                else: u,v=(0,2) if abs(a[0]-b[0])+abs(a[0]-c[0])>abs(a[1]-b[1])+abs(a[1]-c[1]) else (1,2)
                self.uv.extend((points[i][u]/d,points[i][v]/d) for i in face)
    def prism(self,mat,ring,z0,z1):
        r=ring if area(ring)>0 else ring[::-1]; n=len(r)
        vs=[(*p,z) for z in (z0,z1) for p in r]
        tris=tessellate_polygon([[Vector((*p,0)) for p in r]])
        assert len(tris)==n-2,(r,tris)
        faces=[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        for a,b,c in tris:
            if area([r[a],r[b],r[c]])<0: b,c=c,b
            faces.extend([(a,c,b),(a+n,b+n,c+n)])
        self.add(mat,vs,faces)
    def wells(self,mat,outline,holes,z0,z1):
        # Triangulate all loops together. Standalone cutout prisms would fill the wells.
        loops=[outline]+[r[::-1] for r in holes]
        assert area(outline)>0 and all(area(r)<0 for r in loops[1:])
        points=[p for loop in loops for p in loop]
        n=len(points); faces=[]; offset=0
        for r in loops:
            for i in range(len(r)):
                a=offset+i; b=offset+(i+1)%len(r)
                faces.append((a,b,b+n,a+n))
            offset+=len(r)
        tris=tessellate_polygon([[Vector((*p,0)) for p in loop] for loop in loops])
        assert len(tris)==n-2+2*len(holes),len(tris)
        total=0
        for a,b,c in tris:
            signed=area([points[a],points[b],points[c]])
            total+=abs(signed)
            if signed<0: b,c=c,b
            faces.extend([(a,c,b),(a+n,b+n,c+n)])
        assert abs(total-sum(map(area,loops)))<.001
        self.add(mat,[(*p,z) for z in (z0,z1) for p in points],faces)
    def obj(self,name,collection,origin):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata([(x-origin[0],y-origin[1],z) for x,y,z in self.verts],[],self.faces)
        for k in self.materials: mesh.materials.append(MAT[k])
        mesh.polygons.foreach_set('material_index',np.asarray(self.slots,dtype='i'))
        mesh.uv_layers.new(name='UVMap').uv.foreach_set('vector',np.array(self.uv,'f').ravel())
        mesh.update(); assert not mesh.validate(verbose=False),name
        obj=bpy.data.objects.new(name,mesh); collection.objects.link(obj)
        obj.location=(*origin,0)
        return obj

class Edge:
    # Along a CCW perimeter, u is screen right and positive d is outside.
    def __init__(self,a,b):
        self.a=a; self.L=math.dist(a,b); self.dx=(b[0]-a[0])/self.L; self.dy=(b[1]-a[1])/self.L
    def p(self,u,d,z): return (self.a[0]+self.dx*u+self.dy*d,self.a[1]+self.dy*u-self.dx*d,z)
    def box(self,batch,mat,u,d,z,w,depth,h):
        assert min(w,depth,h)>0,(mat,u,w,depth,h)
        v=[self.p(u+i*w/2,d+j*depth/2,z+k*h/2) for k in (-1,1) for i,j in ((-1,1),(1,1),(1,-1),(-1,-1))]
        batch.add(mat,v,CUBE)
    def pane(self,batch,mat,u,d,z,w,h):
        batch.add(mat,[self.p(u+i*w/2,d,z+k*h/2) for i,k in ((-1,-1),(1,-1),(1,1),(-1,1))],[(0,1,2,3)])
    def text(self,word,u,d,z,width,height,mat='SignIvory'):
        curve=bpy.data.curves.new('Letterforms','FONT'); curve.font=FONT; curve.body=word
        curve.resolution_u=3; curve.extrude=.015; curve.space_character=1.18
        obj=bpy.data.objects.new('Sign',curve); SCENE.collection.objects.link(obj)
        dg=bpy.context.evaluated_depsgraph_get(); ev=obj.evaluated_get(dg); m=ev.to_mesh()
        a=np.asarray([v.co[:] for v in m.vertices]); span=np.ptp(a,axis=0); a-=(a.min(axis=0)+a.max(axis=0))/2
        s=min(width/span[0],height/span[1]); verts=[self.p(u+x*s,d+t*s,z+y*s) for x,y,t in a]
        detail.add(mat,verts,[tuple(f.vertices) for f in m.polygons]); ev.to_mesh_clear()
        bpy.data.objects.remove(obj,do_unlink=True); bpy.data.curves.remove(curve)

def solid(e,mat,u,d,z,w,t,h):
    for batch in (base,hull): e.box(batch,mat,u,d,z,w,t,h)

def entry(e,u,w,word,design,training=False):
    B=e.box; D=5.4 if design else 3.65; H=8.65 if design else 4.3
    # Flat threshold and three shallow, walkable granite treads.
    for j in range(3):
        h=.12*(j+1); depth=D+.66-j*.35
        solid(e,'Granite',u,depth/2,h/2-.014,w+1.6-.35*j,depth,h+.028)
        B(detail,'Steel',u,depth-.052,h+.004,w+1.42-.35*j,.035,.008)
    B(base,'Frame',u,.07,H/2,w-.3,.2,H)
    for j in range(10):
        pitch=(w-.64)/10; x=u+(j-4.5)*pitch
        e.pane(base,'GlassDark',x,.183,1.76,pitch-.07,2.8)
        e.pane(base,'Glass',x,.187,(3.28+H)/2,pitch-.07,H-3.28)
        B(detail,'Alloy',x-pitch/2,.214,H/2,.06,.09,H)
        if j in (3,4,5,6):
            B(detail,'Alloy',x,.246,1.34,pitch-.04,.05,.09)
            B(detail,'Gilt',x+(.34 if j%2 else -.34)*pitch,.30,1.49,.048,.08,.76)
        else: B(detail,'SignIvory',x,.201,1.54,pitch-.10,.015,.052)
    B(detail,'Alloy',u,.235,3.21,w-.5,.16,.13)
    for s in (-1,1):
        x=u+s*(w/2-.20)
        solid(e,'StoneLight',x,D*.49,H*.5,.63 if design else .49,D*.98 if design else .76,H)
        if not design: solid(e,'Steel',x,D-.48,H*.5,.26,.26,H)
        B(detail,'Steel',x,D-.09 if design else D-.48,.56,.69 if design else .32,.25 if design else .32,.40)
        B(detail,'Glow',x,D+.003 if design else D-.318,2.27,.1,.055,1.03)
    solid(e,'RoofZinc',u,D*.50,H,w+.9,D+.16,.38)
    B(base,'Terracotta' if design else 'Frame' if training else 'BlueTrim',u,D+.05,H-.12,w+1,.16,.69)
    B(detail,'Alloy',u,D+.144,H+.218,w+1.08,.065,.06)
    for j in range(int(w/.32)):
        x=u-w/2+.24+j*.32
        B(detail,'Terracotta' if design else 'Wood',x,D*.53,H-.254,.104,D*.89,.14)
    for j in (-.31,0,.31): B(detail,'Glow',u+j*w,D*.55,H-.34,.089,D*.63,.04)
    e.text(word,u,D+.16,H-.12,w*.88,.47)
    if design:
        for j in range(1,4): B(detail,'Alloy',u,.27,3.1+j*1.37,w-.48,.21,.105)
        for j in range(15): B(detail,'Copper',u+(j-7)*1.1,D*.48,H+.58,.09,D*.87,.84)
    return e.p(u,.18,0)[:2],e.p(u,D+.66,0)[:2]


def art_facade(e,side,door,w,roof):
    # intro10 / intro15: pale blades, narrow slit windows, interrupted runs of deep studio fins.
    L=e.L; B=e.box; count=round((L-4)/2.15); pitch=(L-4)/count
    crown=4.5
    for end in (0,1):
        length=L*(.37 if end==0 else .255)
        ctr=length*.5 if not end else L-length*.5
        solid(e,'StoneMid',ctr,-3.92,roof+crown*.5,length,8,crown)
        B(base,'Granite',ctr,-3.92,roof+crown+.07,length+.16,8.12,.14)
        for j in range(int(length/1.94)):
            if (j*7+side*3)%11 in (1,3,5,6): continue
            x=ctr-length/2+1.1+j*1.94
            B(base,'Frame',x,.113,roof+2.19,.82,.11,2.77)
            e.pane(base,'GlassDark',x,.176,roof+2.19,.65,2.55)
            for h in (1.68,2.82): B(detail,'Alloy',x,.206,roof+h,.68,.074,.065)
    for i in range(count):
        x=2+(i+.5)*pitch; skip=door is not None and abs(x-door)<w/2+pitch*.43
        foot=9.5 if skip else .84
        top=roof-.36
        B(base,'Frame',x,.049,(top+foot)*.5,1.02,.14,top-foot)
        for k in range(6):
            bot=max(foot,.72+4.4*k); cap=min(top,4.96+4.4*k)
            if bot>cap-.5: continue
            h=cap-bot; z=(bot+cap)*.5
            e.pane(base,['GlassDark','Glass','GlassSmoke','GlassDark'][(i+k//2+side)%4],x,.13,z,.886,h-.13)
            B(detail,'Steel',x,.168,cap-.83,.922,.064,.064)
            B(detail,'Alloy',x,.184,bot+.4,.957,.08,.053)
            B(detail,'Steel',x,.167,z,.042,.073,h)
            if k in (1,2,3,4) and (i*11+k*7+side)%13 in (0,1) and not skip:
                # Service boxes and split louvers mounted off the south/west window plane.
                B(detail,'Alloy',x,.49,bot+.03,1.24,.72,.69)
                for n in range(5): B(detail,'Frame',x,.864,bot-.19+n*.11,1.07,.049,.057)
                for s in (-1,1): B(detail,'Steel',x+s*.4,.47,bot-.376,.082,.8,.097)
        if i>0:
            x-=pitch*.5; bottom=foot if not door or abs(x-door)>w/2+.6 else 9.52
            limit=min(roof-.25,10.45+((i//2*7+i*2+side)%9)*1.88)
            projection=.48+((i//2+side)%4)*.155
            B(base,'StoneLight',x,.25,(top+bottom)/2,pitch-1.04,.54,top-bottom)
            if limit>bottom+.6:
                B(base,'Ivory',x,.37+projection*.5,(limit+bottom)/2,.62,projection+.40,limit-bottom)
                B(detail,'Alloy',x,.39+projection*.5,limit+.04,.7,projection+.48,.093)
                if bottom<2: B(hull,'Ivory',x,.37+projection*.5,(limit+bottom)/2,.62,projection+.40,limit-bottom)
    for x in (.88,L-.88):
        B(base,'StoneMid',x,.17,roof/2,1.77,.43,roof)
        for j in range(1,23): B(detail,'StoneMid',x,.393,j*1.17,1.73,.018,.018)
    if door is not None:
        # Steel sign rail stands in the lower part of the stepped roofline.
        for j in range(10): B(detail,'Steel',door+(j-4.5)*1.94,-.70,roof+1.32,.1,.14,2.64)
        for z in (1.05,2.48): B(detail,'Alloy',door,-.60,roof+z,18.2,.16,.08)
        e.text('建筑与艺术学院',door,-.44,roof+1.82,18,1.86,'Terracotta')


def facade(e,kind,part,side,doors,w,levels,roof,step):
    B=e.box; L=e.L; mid=L/2
    lab=kind in ('Lab01','Lab02'); sport=kind=='Fitness'; food=kind=='Food'; five=kind=='Lab05'
    accent={'Food':'DiningJade','Lab05':'BlueTrim','Fitness':'SportBlue'}.get(kind,'BlueTrim')
    band='RoofBlue' if lab else ('StoneMid' if food else accent)
    B(base,'Foundation',mid,.085,.36,L,.18,.77)
    B(detail,'Granite',mid,.117,.774,L,.26,.075)
    if L<2.9:return
    n=max(1,round((L-.8)/(4.05 if lab else 3.68 if not sport else 4.7)))
    pitch=(L-.88)/n
    for k in range(levels):
        z=.5+k*step; height=step*(.64 if lab else .665 if not sport else .72)
        if k==0 and doors is not None:
            for a,b in ((0,doors-w*.5-.22),(doors+w*.5+.22,L)):
                if b-a>.1: B(base,band,(a+b)/2,.055,z+.48,b-a,.16,.87)
        else: B(base,band,mid,.055,z+.48,L,.16,.87 if lab else .70)
        B(detail,'Granite',mid,.137,z+step-.09,L+.05,.31,.16)
        for j in range(n):
            x=.44+pitch*(j+.5); selected=doors is not None and abs(x-doors)<(w+pitch)*.5
            if selected and k==0: continue
            stair=(j==0 or j==n-1) and n>=5 and ((side+part+j)%3==0)
            curtain=(food or five) and selected
            if stair:
                B(base,'StoneMid',x,.28,z+step*.5,pitch-.17,.6,step)
                for a in (-.17,.17):
                    B(base,'Frame',x+a*pitch,.6,z+step*.51,.51,.11,step-.66)
                    e.pane(base,'GlassDark',x+a*pitch,.66,z+step*.51,.41,step-.77)
                    B(detail,'Alloy',x+a*pitch,.70,z+step*.62,.5,.08,.065)
                continue
            W=pitch-(.36 if lab else .55); H=height; Z=z+step*.535+.22
            if curtain: W=pitch-.065; H=step-.13; Z=z+step/2
            if sport and k==0: H*=.87; Z+=.18
            B(base,'Frame',x,.142,Z,W,.14,H)
            glass=('Glass','GlassSmoke','GlassDark','Glass','GlassMid')[(side*5+k*2+part+j//2)%5]
            if curtain: glass='GlassDark' if k%3 else 'GlassSmoke'
            e.pane(base,glass,x,.218,Z,W-.148,H-.142)
            B(detail,'Alloy',x,.25,Z+H*.23,W-.09,.09,.064)
            panes=4 if W>3.4 else 3
            for col in range(1,panes): B(detail,'Alloy',x+W*(col/panes-.5),.26,Z,.060,.11,H-.11)
            B(detail,'StoneLight',x,.232,Z-H*.5-.037,W+.14,.49,.095)
            if (j+k*5+side*3+part)%9 in (0,1):
                for nblind in range(4): B(detail,'GraniteCool',x,.237,Z+H*.46-.075*nblind,W-.20,.032,.05)
            if (food or five) and k>0:
                B(detail,'Alloy',x,.43,Z+H*.31,W+.11,.69,.078)
                for a in (-.35,.35): B(detail,'Steel',x+a*W,.42,Z+H*.31+.073,.063,.65,.092)
    for j in range(n+1):
        x=.44+j*pitch
        if doors is not None and abs(x-doors)<w/2+.30: low=4.65
        else: low=.07
        if lab or j%3==0 or j in (0,n):
            W=.42 if lab else .53; d=.68 if lab else .52
            B(base,'Ivory' if not sport else 'Plaster',x,d*.48,(low+roof+.27)/2,W,d,roof+.27-low)
            if low<1: B(hull,'Plaster',x,d*.48,(low+roof+.27)/2,W,d,roof+.27-low)
            B(detail,'Alloy',x,d*.5,roof+.31,W+.05,d+.09,.078)
    if L>8:
        x=.12
        B(detail,'Steel',x,.33,roof*.5,.097,.10,roof)
        for k in range(levels):B(detail,'Alloy',x,.23,1.17+step*k,.14,.36,.082)
    if sport or five:
        B(base,accent,mid,.44,roof-.34,L+.54,1.06,.51)
        B(detail,'Alloy',mid,.93,roof-.60,L+.56,.16,.092)
    if doors is not None and not sport:
        B(base,accent,doors,.61,roof-1.36,w+1,.59,1.58)
        e.text(word,doors,.963,roof-1.34,w-.36,.92)


def rooftop(x,y,z,width,deep,vent=True):
    e=Edge((x,y),(x+1,y)); B=e.box
    solid(e,'StoneMid',0,0,z+1.38,width,deep,2.76)
    B(base,'RoofMuted',0,0,z+2.9,width+.56,deep+.4,.29)
    B(detail,'Alloy',0,0,z+3.1,width+.67,deep+.52,.105)
    for s in (-1,1):
        B(detail,'Steel',-.31*width,s*(deep*.5+.065),z+1.15,1.18,.14,2.32)
        B(detail,'Frame',.14*width,s*(deep*.5+.04),z+1.45,width*.47,.13,1.36)
        for i in range(8): B(detail,'Alloy',.14*width,s*(deep*.5+.13),z+.87+i*.16,width*.45,.12,.068)
    if vent:
        for j in range(3):
            X=width*.5+1.75+j*2.22
            solid(e,'RoofZinc',X,0,z+.66,1.88,deep-.1,1.32)
            B(detail,'Alloy',X,0,z+1.37,1.99,deep+.03,.11)
            for d in (-deep*.21,deep*.21):
                for radius,h,mat in ((.72,1.45,'Steel'),(.61,1.50,'Frame'),(.16,1.56,'Alloy')):
                    ring=[e.p(X+radius*math.cos(i*math.pi/7),d+radius*math.sin(i*math.pi/7),0)[:2] for i in range(14)]
                    detail.prism(mat,ring,z+h-.08,z+h)
                for m in range(7): B(detail,'Alloy',X+(m-3)*.167,d,z+1.53,.026,1.18-.052*(m-3)**2,.042)
            for m in range(5): B(detail,'Steel',X,deep/2,z+.34+m*.19,1.71,.12,.081)


def equipment(kind,heights):
    if kind=='Design':
        for x in (-229,-207):
            for y in (50,84): rooftop(x,y,heights[0],9,5)
        for x in (-226,-205):
            e=Edge((x,67),(x+1,67))
            solid(e,'Frame',0,0,heights[0]+.54,13,14,1.08)
            for i in range(6):
                for j in range(5): e.box(base,'Glass',i*2.12-5.30,j*2.74-5.48,heights[0]+1.13,2.01,2.60,.12)
    elif kind in ('Lab01','Lab02'):
        dy=0 if kind=='Lab01' else 62.43
        rooftop(349,69+dy,heights[0],8,4.1); rooftop(380,69+dy,heights[0],6,4.1)
        rooftop(349,38.5+dy,heights[2],8,4.2); rooftop(393.9,40+dy,heights[4],4,3.8,False)
    else:
        places={'Food':[(353,-52),(373,-64)],'Fitness':[(482,352)],'Lab05':[(441,234),(481,234)]}
        for x,y in places[kind]: rooftop(x,y,heights[0],7.7,4.6,kind!='Fitness')
        if kind in ('Food','Lab05'):
            x,y=places[kind][0]; e=Edge((x,y+4.6),(x+1,y+4.6))
            for i in range(9):
                h=3.6+(i%3)*.40
                e.box(detail,'Steel',1.4*i,0,heights[0]+h/2,.41,.45,h)
                e.box(detail,'Alloy',1.4*i,0,heights[0]+h,.75,.78,.28)
                e.box(detail,'RoofZinc',1.4*i,0,heights[0]+.60,1.2,1.3,1.2)

def shell(mat,r,z0,z1):
    for batch in (base,hull): batch.prism(mat,r,z0,z1)


def lab_windows(e,side,court,kind,top,opening=None,door=False):
    """Low blue spandrels and white vertical frames. Keep the entire passage clear."""
    B=e.box; L=e.L
    trim='RoofBlue' if kind=='Lab03' else 'BlueTrim'
    if opening:
        u,w=opening
        runs=[(0,u-w/2),(u+w/2,L)]
    else: runs=[(0,L)]
    for a,b in runs:
        B(base,'Foundation',(a+b)/2,.062,.345,b-a,.156,.71)
        B(detail,'Granite',(a+b)/2,.115,.72,b-a,.26,.08)
    for level in range(5):
        y=.58+3.96*level
        spans=runs if not level or (opening and not door and not court and level==1) else [(0,L)]
        for lo,hi in spans:
            width=hi-lo; mid=(lo+hi)/2
            n=max(1,round((width-.8)/(4.08 if kind=='Lab03' else 4.4)))
            pitch=(width-.84)/n
            B(base,trim if level%2==0 or not court else 'StoneLight',mid,.072,y+.50,width,.18,.91)
            B(detail,'Granite',mid,.122,y+3.86,width,.28,.145)
            for j in range(n):
                x=lo+.42+(j+.5)*pitch
                stair=not court and n>4 and ((j==0 and side%2) or (j==n-1 and side%2==0))
                z=y+2.40; w=pitch-.43
                if stair:
                    B(base,'StoneLight',x,.105,y+1.94,pitch-.08,.235,3.84)
                    for s in (-1,1):
                        u=x+s*.52
                        B(base,'Frame',u,.25,y+1.98,.76,.10,3.59)
                        e.pane(base,'GlassDark',u,.305,y+1.98,.63,3.45)
                        B(detail,'Alloy',u,.34,y+1.53,.73,.08,.065)
                    continue
                B(base,'Frame',x,.127,z,w,.14,2.53)
                glass=('Glass','GlassSmoke','GlassDark','GlassSmoke')[(j//2+side+level//2)%4]
                e.pane(base,glass,x,.205,z,w-.14,2.38)
                B(detail,'Alloy',x,.234,z+.62,w,.075,.061)
                for s in (-1,0,1): B(detail,'Alloy',x+s*w*.25,.24,z,.055,.08,2.48)
                B(detail,'StoneLight',x,.182,z-1.30,w+.07,.415,.099)
                if not court and (level*3+side+j)%9==0:
                    for k in range(3): B(detail,'Granite',x,.227,z+1.05-.09*k,w-.21,.027,.053)
    # Continuous piers, including the returns on the passage. No sill across an opening.
    for lo,hi in runs:
        n=max(1,round((hi-lo-.8)/(4.08 if kind=='Lab03' else 4.4)))
        for j in range(n+1):
            if j and j!=n and opening: continue
            x=lo+.22+(hi-lo-.44)*j/n
            solid(e,'Plaster',x,.244,top/2,.42,.52,top)
            B(detail,'Alloy',x,.23,top+.048,.45,.60,.10)
    if opening:
        u,w=opening
        if door:
            B(base,trim,u,.43,top-1.54,w+.42,.56,1.69)
            e.text(word,u,.77,top-1.54,w-.55,.96)
        else:
            B(base,'StoneLight',u,.25,4.36,w+.25,.65,.57)
            B(detail,trim,u,.59,4.19,w+.3,.071,.17)
    solid(e,'Plaster',L/2,-.13,top+.25,L,.33,.55)
    B(detail,'Alloy',L/2,-.10,top+.56,L,.48,.084)


def connect_courts():
    # One model owns the complete overhead span. No supports in the cross-walk.
    # Its ends extend into both facade planes. The passage below stays outdoors.
    e=Edge((LINK_X,194.95),(LINK_X+1,194.95)); B=e.box
    span=22.63
    solid(e,'Frame',0,-span/2,6.58,4.42,span,3.84)
    for sign in (-1,1):
        edge=Edge((LINK_X+sign*2.21,194.95 if sign>0 else 217.58),
                  (LINK_X+sign*2.21,217.58 if sign>0 else 194.95))
        for j in range(12):
            x=(j+.5)*span/12
            edge.pane(base,'GlassSmoke',x,.012,6.80,span/12-.055,2.65)
            edge.box(detail,'Alloy',x,.073,7.52,span/12,.11,.065)
        for j in range(7):
            edge.box(base,'Plaster',j*span/6,.085,6.59,.30,.27,3.99)
        for y,h in ((5.06,.8),(8.32,.45)):
            edge.box(base,'RoofBlue',span/2,.055,y,span,.21,h)
            edge.box(detail,'Alloy',span/2,.138,y+h*.5,span,.18,.093)
    B(base,'RoofMuted',0,-span/2,8.57,4.87,span,.16)
    for j in range(6): B(detail,'Glow',0,-(j+.5)*span/6,4.63,1.72,.12,.07)
    # Threshold returns under the span, flush with the two passages. Stop at
    # the 4 m transverse path centred on Z=205. No posts on either approach.
    for z0,z1 in ((195.34,203.02),(206.98,217.06)):
        center=(z0+z1)/2
        solid(e,'Granite',0,194.95-center,.001,5.44,z1-z0,.056)
        for s in (-1,1):
            B(base,'RoofBlue',s*2.52,194.95-center,.035,.14,z1-z0,.011)


def court_ground(kind,hole,mouth):
    # 32 mm above terrain, below the first step. Low seating flanks a clear central walk.
    shell('Granite',hole,-.09,.032)
    shell('Granite',mouth,-.09,.032)
    e=Edge((LINK_X,0),(LINK_X+1,0)); B=e.box
    center=sum(p[1] for p in hole)/4
    near,far=sorted((sum(p[1] for p in mouth[i:i+2])/2 for i in (0,2)))
    for s in (-1,1):
        panel=Edge(*sorted((p for p in mouth if (p[0]-LINK_X)*s>0),key=lambda p:s*p[1],reverse=True))
        # Each jamb faces into the covered alley.
        solid(panel,'Foundation',panel.L*.5,.035,.36,panel.L,.17,.72)
        for y,h,mat in ((.77,.09,'Granite'),(3.31,.36,'RoofBlue')):
            panel.box(base,mat,panel.L*.5,.045,y,panel.L,.18,h)
        for j in range(3):
            u=panel.L*(j+.5)/3
            panel.box(detail,'Frame',u,.076,2.04,1.8,.10,1.62)
            panel.box(detail,'GlassSmoke',u,.135,2.04,1.64,.044,1.45)
            for k in range(3): panel.box(detail,'Alloy',u+(k-1)*.41,.17,2.04,.032,.04,1.46)
        x=s*7.45
        solid(e,'StoneLight',x,-center,.24,1.12,5.9,.43)
        for j in range(6): B(detail,'Wood',x+(j-2.5)*.177,-center,.482,.156,5.83,.054)
        for t in (-1,1): B(detail,'Steel',x,-center+t*2.32,.49,1.13,.073,.068)
        B(base,'RoofBlue',s*2.52,-(near+far)*.5,.038,.14,far-near,.012)
        B(base,'RoofBlue',s*2.52,-center,.038,.14,17 if kind=='Lab04' else 19,.012)
    for j in range(4):
        z=near+(.5+j)*(far-near)/4
        B(base,'Frame',0,-z,4.017,5.85,.31,.074)
        B(detail,'Glow',0,-z,3.971,2.5,.15,.025)
    # A flush stone compass in the middle of the walk. Two distinct inlaid patterns.
    for radius,y,mat in ((2.2,.041,'RoofBlue'),(2.03,.048,'StoneLight'),(.52,.054,'RoofBlue')):
        r=[(LINK_X+radius*math.cos(i*math.tau/32),center+radius*math.sin(i*math.tau/32)) for i in range(32)]
        detail.prism(mat,r,y-.008,y)
    for j in range(12):
        t=j*math.tau/12
        spoke=Edge((LINK_X,center),(LINK_X+math.cos(t),center+math.sin(t)))
        length=.51+.80*(j%(4 if kind=='Lab03' else 3)==0)
        spoke.box(detail,'RoofBlue',1.95-length/2,0,.052,length,.085,.008)


def court_east(kind,hole):
    # The Lab03 second-floor diagram has an inward arc on the east side.
    # Its section is unknown. Treat it as a shallow glazed bay, not a door.
    a,b=sorted(sorted(hole,reverse=True)[:2],key=lambda p:-p[1])
    e=Edge(a,b); mid=e.L/2
    if kind=='Lab03':
        curve=[e.p(mid-4.74*math.cos(k*math.pi/14),.23+2.81*math.sin(k*math.pi/14),0)[:2]
               for k in range(15)]
        # Wrap the existing fins at the two sides so the end reveals are not open.
        r=curve+[e.p(mid+4.74,-.12,0)[:2],e.p(mid-4.74,-.12,0)[:2]]
        shell('Frame',r,4.45,8.44)
        for z in (4.47,8.38):
            lip=[e.p(mid-4.95*math.cos(k*math.pi/14),.31+3.06*math.sin(k*math.pi/14),0)[:2]
                 for k in range(15)]
            shell('StoneLight',lip,z-.14,z+.14)
        for p,q in zip(curve,curve[1:]):
            f=Edge(p,q)
            f.pane(base,'GlassSmoke',f.L/2,.035,6.58,f.L-.069,3.15)
            f.box(base,'RoofBlue',f.L/2,.044,4.81,f.L+.02,.12,.40)
            f.box(detail,'Alloy',0,.074,6.58,.088,.12,3.31)
            f.box(detail,'Steel',f.L/2,.067,7.44,f.L,.086,.10)
    else:
        # Four square returns shade the inner facade of the wider court.
        for j in range(4):
            u=mid+(j-1.5)*3.26
            for level in (4.48,8.44):
                solid(e,'BlueTrim',u,.99,level,3.20,2.09,.26)
                e.box(detail,'Alloy',u,2.03,level+.03,3.22,.081,.086)
                for s in (-1,1):
                    f=Edge(e.p(u+s*1.23,.38,0)[:2],e.p(u+s*1.23,1.91,0)[:2])
                    f.box(detail,'Steel',f.L/2,0,level-.16,f.L,.077,.16)
            solid(e,'Plaster',u-1.57,1.61,6.46,.18,.64,3.77)
            for n in range(4):
                e.box(detail,'Alloy',u,1.66,4.89+n*.21,3.23,.072,.057)


def lab_model(kind,ring,roof,width):
    hole=RINGS[COURTS[kind][1]]
    # Four paired quadrilaterals rather than a closed prism. All roof, fascia
    # and collision faces follow the same inner ring, even at skewed corners.
    assert len(ring)==len(hole)==4
    if area(ring)*area(hole)<0: hole=hole[::-1]
    first=min(range(4),key=lambda j:math.dist(ring[0],hole[j]))
    hole=hole[first:]+hole[:first]
    for i,((a,b),(c,d)) in enumerate(zip(edges(ring),edges(hole))):
        assert math.dist(a,c)==min(math.dist(a,v) for v in hole)
        if area(ring)<0: a,b,c,d=b,a,d,c
        wing=[a,b,d,c]
        front,back=Edge(a,b),Edge(d,c)
        entrance=i==2
        through=i==3  # Lab03 north and Lab04 south
        outside=inside=None
        if entrance:
            gate,link=entry(front,front.L/2,width,word,False)
            normal=(front.dy,-front.dx)
            outside=(front.L/2,width+1.04)
        if through:
            def split(edge):
                mid=(LINK_X-edge.a[0])/edge.dx
                half=HALF_PASSAGE/abs(edge.dx)
                assert half<mid<edge.L-half
                return (mid,half*2),edge.p(mid-half,0,0)[:2],edge.p(mid+half,0,0)[:2]
            outside,p,q=split(front)
            inside,r,s=split(back)
            mouth=[p,q,r,s]
            shell('Plaster',[a,p,s,c],-.60,roof)
            shell('Plaster',[q,b,d,r],-.60,roof)
            shell('Plaster',mouth,4.05,roof)
            court_ground(kind,hole,mouth)
        else: shell('Plaster',wing,-.60,roof)
        base.prism('RoofMuted',wing,roof+.001,roof+.045)
        lab_windows(front,i,False,kind,roof,outside,entrance)
        lab_windows(back,i,True,kind,roof,inside)
    if kind=='Lab03': connect_courts()
    court_east(kind,hole)
    for x,z in ([(346,187),(346,164)] if kind=='Lab03' else [(339,248),(339,228)]):
        rooftop(x,z,roof,6.6,4.3,False)
    return gate,link,normal,mouth


def training_base(e,side,door,width,low):
    # Recessed glazed plinth under the ring volumes, with taller stone uprights
    # on B. Split at the existing porch so no wall, grille or post crosses it.
    H=6.96 if low else 8.24
    B=e.box; L=e.L
    spans=[(0,L)] if door is None else [(0,door-width/2-.52),(door+width/2+.52,L)]
    for a,b in spans:
        w=b-a; mid=(a+b)/2
        B(base,'Foundation',mid,.064,.22,w,.16,.47)
        n=max(1,round(w/2.14)); pitch=w/n
        for j in range(n):
            x=a+pitch*(j+.5)
            for k,(lo,hi) in enumerate(((.47,3.76),(3.88,H-.24))):
                e.pane(base,'GlassDark' if (j+k+side)%4 else 'GlassSmoke',x,.112,(lo+hi)/2,pitch-.092,hi-lo)
                B(detail,'Steel',x,.16,hi-.68,pitch,.095,.063)
            B(detail,'Alloy',x-pitch/2,.149,H*.5,.068,.116,H-.30)
        B(base,'Steel',mid,.138,3.82,w,.17,.12)
        for j in range(0,n+1,3 if low else 2):
            x=a+.20+j*(w-.4)/n
            solid(e,'Frame' if low else 'StoneLight',x,.237,H/2,.39 if low else .48,.51,H)
            B(detail,'Alloy',x,.505,.55,.42,.08,.22)
        if low and w>12.0:
            # Short perforated screens flank the shaded glazing. Project visuals
            # inform these panels. Temporary construction boards are not copied.
            count=2 if w>32 else 1
            for end in range(count):
                size=min(w*.26,7.45)
                x=a+size*.5+.32 if (end==0) != (side in (2,4,6)) else b-size*.5-.32
                solid(e,'Frame',x,.51,2.86,size,.28,5.74)
                for j in range(11):
                    B(detail,'Steel',x,.692,.41+j*.51,size,.11,.20)
                for j in range(round(size/.54)):
                    B(detail,'Steel',x-size*.5+.24+j*.54,.67,2.86,.22,.12,5.68)
    if door is not None:
        for j in range(6):
            pitch=(width+1.04)/6
            x=door+(j-2.5)*pitch
            e.pane(base,'GlassSmoke',x,.112,(4.56+H)/2,pitch-.09,H-4.56)
            B(detail,'Steel',x-pitch/2,.14,(4.56+H)/2,.073,.11,H-4.56)
    B(base,'Frame',L/2,.33,H-.06,L,.77,.32)


def training_a(ring,top,plinth):
    # CEEC handover photo: four staggered pale rectangular rings with inset
    # roof courts. Exact well and louvre dimensions are photographic estimates.
    wells=[]
    for x,z in ((255.83,-244.16),(272.94,-217.26),(289.72,-190.57),(306.01,-162.82)):
        wells.append([(x+u+.027*v,z+v-.016*u) for u,v in ((-9.8,-9),(9.8,-9),(9.8,9),(-9.8,9))])
    shell('Frame',plinth,-.60,7.04)
    for batch in (base,hull): batch.wells('RoofZinc',ring,wells,7.04,top-.53)
    for k,r in enumerate(wells):
        base.prism('RoofMuted',r,7.04,7.10)
        for j,(a,b) in enumerate(edges(r)):
            e=Edge(b,a); B=e.box; w=e.L
            solid(e,'StoneLight',w/2,0,top-.30,w+.22,.31,.58)
            B(detail,'Alloy',w/2,0,top-.019,w+.30,.38,.038)
            for floor in (0,1):
                h=10.76+floor*7.06
                for col in range(8):
                    x=(col+.5)*w/8
                    e.pane(base,'GlassSmoke',x,.055,h,w/8-.15,5.26)
                    B(detail,'Steel',x,.110,h+1.03,w/8-.12,.125,.075)
                B(base,'StoneLight',w/2,.23,h+2.93,w,.58,.57)
            if j%2==1:
                # Recessed modular shades just inside the well lip.
                solid(e,'Frame',w/2,1.33,top-1.56,w-.30,2.74,.26)
                for col in range(10):
                    B(detail,'GlassDark',(col+.5)*w/10,1.33,top-1.38,w/10-.11,2.52,.13)
                for col in range(11):
                    B(detail,'Alloy',col*w/10,1.33,top-1.33,.044,2.62,.10)
    for i,(a,b) in enumerate(edges(ring)):
        e=Edge(a,b); B=e.box; L=e.L
        # Most of each long end is a single deep frame. The shorter returns
        # use paired corners, with three dark slots at the solid end.
        end=L>32; left=i in (1,3,5,7,9,11,13,15)
        solid(e,'Plaster',L*.5,.32,7.74,L+.07,.94,1.47)
        solid(e,'Plaster',L*.5,.32,top-.69,L+.07,.94,1.38)
        for j in (0,1):
            size=(L*.211 if end else 5.88 if (j==0)==left else .70)
            x=size/2 if j==0 else L-size/2
            solid(e,'Plaster',x,.34,14.99,size,.95,13.07)
            if size>5:
                for s in (-1,0,1):
                    u=x+size*.207*s
                    B(base,'Frame',u,.829,15.00,.73,.072,12.60)
                    e.pane(base,'GlassDark',u,.87,15.00,.49,12.43)
                    for r in (11.62,14.99,18.36): B(detail,'Alloy',u,.891,r,.64,.047,.07)
        start=L*.211 if end else 5.88 if left else .7
        stop=L*.789 if end else L-.7 if left else L-5.88
        span=stop-start; mid=(start+stop)/2
        B(base,'Frame',mid,.033,15.00,span,.12,13.13)
        n=max(4,round(span/2.03)); pitch=span/n
        for j in range(n):
            x=start+(j+.5)*pitch
            for floor in (0,1):
                y=11.73+6.50*floor
                e.pane(base,'GlassDark' if j%4 else 'GlassSmoke',x,.104,y,pitch-.086,6.24)
                for t in (-1,1): B(detail,'Alloy',x,.138,y+t*1.13,pitch,.08,.089)
            B(detail,'Alloy',x,.133,15.0,.063,.085,12.86)
        B(base,'Frame',mid,.151,14.99,span,.28,.43)
        # Offset russet metal ribbons and fine horizontal rails, kept legible
        # at the envelope LOD instead of depending on the near-only overlay.
        for j in range(1,n):
            u=start+j*pitch
            for k in range(4):
                x=u+(.29 if (j+k)%2 else -.29)
                B(base,'Terracotta',x,.383,10.12+3.244*k,.184,.43,3.35)
                B(detail,'Copper',x+.084,.57,10.12+3.244*k,.081,.11,3.35)
                if k<3: B(detail,'Terracotta',u,.418,11.74+3.244*k,.7,.33,.157)
        for y in (8.48,21.49): B(detail,'Alloy',L/2,.8,y,L+.12,.11,.105)
        for j in range(1,round(L/2.2)):
            for y in (7.75,top-.68): B(detail,'StoneLight',L*j/round(L/2.2),.803,y,.028,.033,1.28)


def training_b(ring,top):
    # Two bright frames around a dark, lower central slot. Retain the NW
    # indentation and the north-facing threshold. Nine facade tiers are inferred.
    shell('Frame',ring,-.60,top-3.28)
    base.prism('RoofZinc',ring,top-3.28,top-3.22)
    def split(a,b,x):
        return (x,a[1]+(b[1]-a[1])*(x-a[0])/(b[0]-a[0]))
    a,b,c,d,f,g=ring
    west=[a,split(a,b,323.2),split(d,c,323.2),d,f,g]
    east=[split(a,b,333.44),b,c,split(d,c,333.44)]
    for r,cap in ((west,top),(east,top-.86)):
        shell('RoofBlue',r,top-3.28,cap-.52)
        for p,q in edges(r):
            e=Edge(p,q)
            solid(e,'StoneLight',e.L*.5,-.15,cap-.31,e.L+.08,.4,.60)
            e.box(detail,'Alloy',e.L*.5,-.15,cap-.039,e.L+.12,.52,.077)
    for i,(a,b) in enumerate(edges(ring)):
        e=Edge(a,b); B=e.box; L=e.L
        if i==4:
            B(base,'StoneMid',L/2,.06,24.93,L,.15,33.41)
            continue
        if i in (0,2):
            cuts=sorted([0,L]+[(x-a[0])/e.dx for x in (323.2,333.44)])
        else: cuts=[0,L]
        for start,end in zip(cuts,cuts[1:]):
            mid=(start+end)/2; w=end-start
            x=e.p(mid,0,0)[0]
            west=x<323.2; slot=not west and x<333.44
            cap=top if west else top-3.22 if slot else top-.86
            light='Plaster' if not west else 'StoneLight'
            n=max(3,round(w/(2.08 if west else 2.57)))
            pitch=w/n
            bottom=8.36
            step=(cap-1.03-bottom)/7
            for k in range(7):
                y=bottom+step*(k+.5)
                for j in range(n):
                    u=start+(j+.5)*pitch
                    e.pane(base,'GlassDark' if j%3 else 'GlassSmoke',u,.06,y,pitch-.123,step-.32)
                    B(detail,'Alloy',u,.105,y+.72,pitch-.085,.12,.085)
                    B(detail,'Steel',u,.103,y,.065,.12,step-.24)
                    if (j+k)%5==2:
                        B(detail,'Alloy',u,.205,y+.91,pitch-.14,.43,.11)
                band='StoneLight' if slot else 'Steel' if west else 'Granite'
                B(base,band,mid,.161,y-step/2,w,.40,.88 if slot else .56)
            if not slot:
                B(base,light,mid,.342,cap-.62,w,.96,1.24)
                B(base,light,mid,.342,bottom+.1,w,.96,1.06)
                for j in range(n+1):
                    u=start+j*pitch
                    thick=.74 if j in (0,n) else .32 if west else .48
                    solid(e,light,u,.427,(cap+bottom)/2,thick,1.01,cap-bottom)
                    B(detail,'Alloy',u,.944,cap-.59,thick+.045,.06,.136)
                    if not west:
                        for k in (1,3,5):
                            B(detail,'StoneLight',u+.22*pitch,.60,bottom+k*step,.57*pitch,.45,.30)
                if west:
                    for j in range(n):
                        B(base,'StoneLight',start+(j+.5)*pitch,.37,cap-5.71,.155,.72,10.13)
        B(base,'Steel',L*.5,.387,8.09,L+.1,.844,.23)
        B(detail,'Alloy',L*.5,.768,8.04,L+.2,.26,.09)
    # Screen the lower plant trough without raising the 42.50 m silhouette.
    e=Edge((328.25,-114),(329.25,-114))
    solid(e,'Steel',0,0,40.05,6.42,13,1.66)
    for i in range(15): e.box(detail,'Alloy',0,6.39-i*.91,40.91,6.51,.144,.16)


def training_model(kind,ring,top,door,width):
    plinth=list(ring)
    if kind=='CollegeA':
        # The southeast point is only 1.75 m from the curved carriageway.
        # Retain the upper OSM silhouette but splay the lowest glazed corner.
        a,b,c=ring[:3]
        plinth[1:2]=[Edge(b,a).p(2.48,0,0)[:2],Edge(b,c).p(2.48,0,0)[:2]]
        training_a(ring,top,plinth)
    else: training_b(ring,top)
    for i,(a,b) in enumerate(edges(plinth)):
        e=Edge(a,b)
        location=None
        if a==ring[door[1]]:
            location=e.L*door[2]
            gate,link=entry(e,location,width,word,False,True)
            normal=(e.dy,-e.dx)
        side=i if kind!='CollegeA' or i<2 else i-1
        training_base(e,side,location,width,kind=='CollegeA')
    return gate,link,normal,plinth


def write(path,s):
    path.write_text('\n'.join(line.rstrip() for line in s.splitlines())+'\n',encoding='utf8',newline='\n')

def guid(name): return hashlib.sha256(('FeicuiCampus/Colleges/'+name).encode()).hexdigest()[:32]

def publish_meta(name,used):
    seed=(OUT.parent/'Site/AthleticsTrack.fbx.meta').read_text('utf8')
    mapping='  externalObjects:\n'
    for k in sorted(used):
        metadata=(OUT.parent/f'Architecture/Materials/FCX_{k}.mat.meta').read_text('utf8')
        g=re.search('guid: ([0-9a-f]{32})',metadata)[1]
        mapping+=f'  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: FCX_{k}\n    second: {{fileID: 2100000, guid: {g}, type: 2}}\n'
    seed=re.sub('guid: [0-9a-f]{32}','guid: '+guid(name+'.fbx'),seed,count=1)
    seed=seed.replace('  externalObjects: {}\n',mapping).replace('animationType: 2','animationType: 0').replace('importBlendShapes: 1','importBlendShapes: 0')
    # The Windows player needs CPU access to cook the separate hull at runtime.
    seed, count = re.subn(r'(?m)^( +isReadable: )[01]$', r'\g<1>1', seed)
    if count != 1: raise ValueError('Expected one isReadable setting in the FBX template')
    write(OUT/(name+'.fbx.meta'),seed)


def export(name,objects,origin,collection):
    root=bpy.data.objects.new(name,None); collection.objects.link(root)
    helpers=[root]
    for tag,xyz_ in [('North',(0,1,0)),('Up',(0,0,1))]:
        h=bpy.data.objects.new(tag,None); collection.objects.link(h); h.parent=root; h.location=xyz_; helpers.append(h)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.location=(0,0,0); obj.parent=root
    for obj in objects+helpers: obj.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,object_types={'EMPTY','MESH'},mesh_smooth_type='OFF',
        bake_anim=False,use_mesh_modifiers=False,embed_textures=False,path_mode='STRIP')
    for obj in objects: obj.parent=None; obj.location=(*origin,0)
    for obj in helpers[::-1]: bpy.data.objects.remove(obj,do_unlink=True)
    publish_meta(name,set(base.materials)|set(detail.materials)|set(hull.materials))


def build(kind,title,ways,floors,door,width):
    global base,detail,hull,word
    word=title
    base,detail,hull=Batch(),Batch(),Batch()
    counts=Counter(segment(a,b) for way in ways for a,b in edges(RINGS[way]))
    points=[p for i in ways for p in RINGS[i]]
    origin=[round((min(c)+max(c))*.5,3) for c in zip(*points)]
    step={'Design':4.4,'Fitness':4.28,'Food':4.18,'Lab05':4.23}.get(kind,3.96)
    heights=[step*k+.58 for k in floors]
    extra={}
    if kind in COURTS:
        rel,hole=COURTS[kind]
        gate,link,normal,mouth=lab_model(kind,RINGS[ways[0]],heights[0],width)
        extra=dict(relation=rel,innerWays=[hole],outer=RINGS[ways[0]],holes=[RINGS[hole]],
                   ramp=[p+8.16*n for p,n in zip(gate,normal)],passage=mouth)
    elif kind in TRAINING:
        heights=[TRAINING[kind]]
        gate,link,normal,plinth=training_model(kind,RINGS[ways[0]],heights[0],door,width)
        if kind=='CollegeA':extra['plinth']=plinth
    for j,way in enumerate(ways if kind not in CHANGED else []):
        ring=RINGS[way]; roof=heights[j]
        for batch in (base,hull): batch.prism('Plaster' if kind!='Design' else 'StoneMid',ring,-.60,roof)
        base.prism('RoofMuted',ring,roof+.001,roof+.045)
        for i,(a,b) in enumerate(edges(ring)):
            if counts[segment(a,b)]>1: continue
            reverse=area(ring)<0
            edge=Edge(b,a) if reverse else Edge(a,b)
            loc=None
            if (j,i)==door[:2]:
                loc=(1-door[2] if reverse else door[2])*edge.L
                gate,link=entry(edge,loc,width,title,kind=='Design'); normal=(edge.dy,-edge.dx)
            L=edge.L
            if kind=='Design': art_facade(edge,i,loc,width,roof)
            else: facade(edge,kind,j,i,loc,width,floors[j],roof,step)
            solid(edge,'StoneLight',L/2,-.105,roof+.37,L,.30,.74)
            edge.box(detail,'Alloy',L/2,-.097,roof+.77,L+.04,.42,.098)
    if kind not in CHANGED: equipment(kind,heights)
    collection=bpy.data.collections.new(kind+' · '+title); SCENE.collection.children.link(collection)
    collection['OSM ways']=', '.join(map(str,ways)); collection['Entrance EN']=gate
    objects=[b.obj(kind+'_'+label,collection,origin) for b,label in ((base,'Envelope'),(detail,'Fittings'),(hull,'Collision'))]
    if kind in COURTS: collection['OSM relation / inner way']=list(COURTS[kind])
    if kind in CHANGED or '--all-colleges' in sys.argv: export(kind,objects,origin,collection)
    objects[-1].hide_render=True; objects[-1].hide_set(True); objects[-1].display_type='WIRE'
    tri=[len(o.data.loop_triangles) for o in objects]
    print(kind,origin,gate,link,tri,flush=True)
    return dict(model=kind,name=title,ways=ways,pivot=origin,door=gate,approach=link,normal=normal,heights=heights,triangles=tri,**extra)


def vec(v): return 'new Vector2('+', '.join(f'{n:.4f}f' for n in v)+')'

def publish(data):
    script=ASSETS/'Scripts/World/CampusColleges.cs'
    fields=['        // OSM © OpenStreetMap contributors (ODbL). Metres relative to fit_site.ORIGIN.']
    fields+=['        internal static readonly Vector2[][] Footprints =','        {']
    for i in IDS:
        fields.append(f'            // way/{i}')
        fields.append('            new[] { '+', '.join(vec(v) for v in RINGS[i])+' },')
    fields+=['        };','']
    fields.append(f'        private const int FirstCourtRing = {len(IDS)-len(COURTS)};')
    fields.append(f'        private const float LinkX = {LINK_X}f, LinkHalfWidth = {HALF_PASSAGE}f;')
    fields+=['        internal static readonly Vector2[][] Courtyards =','        {']
    for rel,hole in COURTS.values():
        fields.append(f'            // relation/{rel} inner way/{hole}')
        fields.append('            new[] { '+', '.join(vec(v) for v in RINGS[hole])+' },')
    fields+=['        };','']
    for label,key in [('Entrances','door'),('Approaches','approach'),('Pivots','pivot')]:
        access='private' if key=='pivot' else 'internal'
        fields.extend([f'        {access} static readonly Vector2[] {label} =','        {'])
        for d in data: fields.append('            '+vec(d[key])+', // '+d['name'])
        fields.extend(['        };',''])
    fields.append('        private static readonly string[] Models = { '+', '.join('"'+q['model']+'"' for q in data)+' };')
    write(HERE/'survey.json',json.dumps(dict(origin=ORIGIN,source='© OpenStreetMap contributors (ODbL)',buildings=data),indent=2,ensure_ascii=False))
    template=(HERE/'CampusColleges.cs.in').read_text('utf8')
    assert template.count('        // SURVEY')==1
    write(script,template.replace('        // SURVEY', '\n'.join(fields)))

if __name__=='__main__':
    data=[build(*params) for params in LOTS]
    publish(data)
    if (HERE/'views.py').exists(): exec((HERE/'views.py').read_text('utf8'))
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Colleges.blend'),compress=True)
