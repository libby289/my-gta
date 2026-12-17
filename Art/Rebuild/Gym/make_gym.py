"""Independent twin-hall exterior for the Feicui Lake sports precinct.

Use Blender 5.3 in background with factory startup. No shared generator runs here.
"""
from pathlib import Path
from math import sin, cos, pi
import sys

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from workshop import Part, SOURCE, root, letters

TILE, RED, DARK, METAL = 'SportTile', 'SportRed', 'Frame', 'Alloy'
BLUE, LIP = 'GymAzure', 'SportBlue'
STONE, DUST = 'Foundation', 'Shadow'


def span(a, b, n):
    return [a+(b-a)*i/n for i in range(n+1)]


def curve(x, v):
    # Two slightly crowned leaves, with an independent clerestory in their valley.
    t = (abs(x)-29.) / 26.
    return (x, v*(24-.32*t*t)/24, 14.-2.19*t*t-.55*(v/24)**2)


def vault(side, label):
    group = root(label + '  /  书页网架 · space roof')
    deck = Part(group, '双曲金属屋面 · ' + label)
    fold = Part(group, '弧形蓝色包檐 · ' + label)
    seam = Part(group, '直立锁边及收口 · ' + label, 'Fittings')
    web = Part(group, '外弦三角腹杆 · ' + label)
    brace = Part(group, '内弦腹杆及节点 · ' + label, 'Fittings')
    beam = Part(group, '网架弧形圈梁 · ' + label)
    lo, hi = sorted((3*side, 55*side))
    xs, vs = span(lo,hi,32), span(-24,24,8)
    for x0,x1 in zip(xs, xs[1:]):
        for v0,v1 in zip(vs, vs[1:]):
            pts = [curve(x0,v0), curve(x1,v0), curve(x1,v1), curve(x0,v1)]
            deck.face(BLUE, pts)
            deck.face('RoofZinc', [(x,y,h-.16) for x,y,h in pts[::-1]])
    # Slender folded caps run down the fall, below the 14 m central crown.
    for v in span(-23,23,38):
        for x0,x1 in zip(xs,xs[1:]):
            a,b = curve(x0,v), curve(x1,v)
            p,q = [(x,y,min(13.999,h+.018)) for x,y,h in (a,b)]
            seam.face('SportEdge', [(a[0],a[1]-.033,a[2]-.003),(b[0],b[1]-.033,b[2]-.003),q,p])
            seam.face('SportEdge', [p,q,(b[0],b[1]+.033,b[2]-.003),(a[0],a[1]+.033,a[2]-.003)])
    # CCW perimeter, so the reveal and soffit return naturally on the end faces.
    edges = [
        (lambda t: (lo+52*t,-24), 16,  0, 1),
        (lambda t: (hi,-24+48*t), 14, -1, 0),
        (lambda t: (hi-52*t,24), 16,  0,-1),
        (lambda t: (lo,24-48*t), 14,  1, 0),
    ]
    for path, n, dx,dy in edges:
        def pt(t, inset, drop):
            x,y,h = curve(*path(t))
            # Mitre both offsets at each corner.
            run = inset*(1-2*t)
            return (x + dx*inset + dy*run, y + dy*inset - dx*run, h-drop)
        def strip(obj, mat, t0,t1, a,b):
            obj.face(mat,[pt(t0,*a), pt(t0,*b), pt(t1,*b), pt(t1,*a)])
        for i in range(2*n):
            t0,t1 = i/(2*n), (i+1)/(2*n)
            # Hem, deep vertical folded panel, drip, dark recess and fascia liner.
            profile = [(0,0), (.002,.048), (.017,.084), (.017,.603),
                       (.004,.628), (.026,.662), (.21,.662), (.21,.16)]
            for mat,a,b in zip((METAL, BLUE, BLUE, BLUE, BLUE, LIP, DARK), profile, profile[1:]):
                strip(fold,mat,t0,t1,a,b)
            if i:
                strip(seam,'SportEdge',t0-.00032,t0+.00032,(.006,.067),(.006,.624))
            # Curved concrete ring under the steel, glass backing in the shadow.
            strip(beam,TILE,t0,t1,(.42,2.09),(.42,2.51))
            strip(beam,DUST,t0,t1,(.42,2.51),(1.19,2.51))
            strip(beam,'RoofZinc',t0,t1,(1.19,2.09),(.42,2.09))
            strip(beam,DARK,t0,t1,(1.19,2.51),(1.19,2.09))
            recess = 3.43 if side>0 and dy==1 else 1.56
            strip(beam,'GlassDark',t0,t1,(recess,.11),(recess,2.56))
            if i%2 == 0:
                for inset,drop in ((.30,.57),(.59,2.05)):
                    web.rod(DARK, pt(t0,inset,drop), pt(t1+1/(2*n),inset,drop), .073, 6)
        for i in range(n):
            u,v,w = i/n,(i+.5)/n,(i+1)/n
            bottom = pt(v,.59,2.05)
            for t in (u,w):
                web.rod(DARK,pt(t,.30,.57),bottom,.049,5)
                brace.rod('RoofZinc',pt(t,1.36,.22),bottom,.042,5)
            brace.rod(DARK,pt(u,.30,.57),pt(u,1.36,.22),.041)
            brace.rod(DARK,pt(u,1.36,.22),pt(w,1.36,.22),.055)
            brace.rod(METAL,pt(v,.59,2.14),pt(v,.59,1.975),.112,7,True)
    for part in (deck,fold,seam,web,brace,beam):
        part.finish()


class Wall:
    """Coordinates on a perimeter elevation, positive offset toward the viewer."""
    def __init__(self, a, b):
        self.a = Vector(a)
        d = Vector(b)-self.a
        self.length = d.length
        self.dir = d.normalized()
        self.out = Vector((self.dir.y, -self.dir.x))

    def at(self, u, z, v=0):
        p = self.a + self.dir*u + self.out*v
        return p.x,p.y,z

    def panel(self, part, mat, a,b, base,head, v=0, glaze=False):
        uv = [(0,0),(1,0),(1,1),(0,1)] if glaze else None
        part.face(mat,[self.at(a,base,v),self.at(b,base,v),self.at(b,head,v),self.at(a,head,v)],uv)

    def bar(self, part, mat, a,b, base,head, back,front, bevel=0):
        p,q = self.at(a,0,back),self.at(b,0,front)
        part.box(mat,*sorted([p[0],q[0]]),*sorted([p[1],q[1]]),base,head,bevel)

    def opening(self, glass, trim, a,b,z,h, n, tone, *, div=None, depth=.13, louver=False):
        """Glazing recessed behind four returns. Individual UVs per light."""
        outer = [self.at(u,t) for u,t in ((a,z),(b,z),(b,h),(a,h))]
        inner = [self.at(u,t,-depth) for u,t in ((a,z),(b,z),(b,h),(a,h))]
        for i,j in ((0,1),(1,2),(2,3),(3,0)):
            glass.face(DUST,[outer[i],outer[j],inner[j],inner[i]])
        steps = span(a,b,n)
        for i,(l,r) in enumerate(zip(steps,steps[1:])):
            self.panel(glass, tone, l,r,z,h,-depth,True)
        for i,u in enumerate(steps):
            a0,b0 = max(a,u-.024), min(b,u+.024)
            self.panel(trim,METAL,a0,b0,z,h,.006)
        for line in div or []:
            self.panel(trim,METAL,a,b,line-.022,line+.022,-.018)
        self.bar(trim,METAL,a-.021,b+.021,z-.047,z+.015,-depth-.005,.048)
        if louver:
            for v in span(z+.115,h-.07,9):
                trim.face('RoofZinc',[self.at(a,v-.028,.014),self.at(b,v-.028,.014),
                                     self.at(b,v+.03,-.084),self.at(a,v+.03,-.084)])


def elevation(group, name, wall, n, *, arcade=False, ends=False, north=False, inner=False):
    stone = Part(group,name+' · 瓷板与基座')
    frame = Part(group,name+' · 柱墩圈梁')
    glass = Part(group,name+' · 窗洞玻璃')
    trim = Part(group,name+' · 竖梃窗台', 'Fittings')
    joints = Part(group,name+' · 分格与雨水管', 'Fittings')
    length = wall.length
    cap = 8.56
    def crown(u):
        x,y,_ = wall.at(u,0)
        return curve(x, y if ends else 24)[2] - 2.37
    pier = Wall(wall.at(0,0,3.38)[:2],wall.at(length,0,3.38)[:2]) if arcade else wall
    step = length/n
    wall.bar(stone,STONE,0,length,0,.62,-.32,.061)
    wall.bar(joints,DUST,0,length,.59,.65,-.015,.076)
    wall.bar(stone,TILE,0,length,3.46,4.02,-.24,.11)
    wall.bar(joints,STONE,0,length,4.02,4.078,-.09,.14)
    wall.bar(stone,TILE,0,length,8.23,cap,-.21,.092)
    wall.bar(joints,DUST,0,length,8.22,8.265,-.04,.11)
    wall.bar(frame,TILE,0,length,4.02,4.09,-.10,.015)
    for i in range(n):
        a,b = i*step,(i+1)*step
        # Discontinuous tall ground openings and occasional recessed service doors.
        door = (north and i in (1,n-2)) or (ends and not inner and i==n//2) or (arcade and i in (0,5))
        if door:
            mid = (a+b)*.5
            for l,r in ((a,mid-1.19),(mid+1.19,b)):
                wall.panel(stone,TILE,l,r,.62,3.46)
            wall.opening(glass,trim,mid-1.19,mid+1.19,.62,3.26,2,'GlassDark',div=[2.81])
            wall.panel(stone,TILE,mid-1.19,mid+1.19,3.26,3.46)
            for u in (mid-.115,mid+.115):
                trim.rod(METAL,wall.at(u,1.42,.014),wall.at(u,1.94,.014),.023,6,True)
            wall.bar(trim,'BlueTrim',mid-1.44,mid+1.44,3.24,3.36,-.015,.38)
            wall.bar(stone,STONE,mid-1.24,mid+1.24,.14,.62,.06,.17)
        else:
            count = 3 if inner else 4
            pad = step/count
            wall.panel(stone,TILE,a,b,.62,.85)
            wall.panel(stone,TILE,a,b,3.26,3.46)
            for j in range(count):
                mid = a+(j+.5)*pad
                l,r = mid-pad*.312,mid+pad*.312
                wall.panel(stone,TILE,a+j*pad,l,.85,3.26)
                wall.panel(stone,TILE,r,a+(j+1)*pad,.85,3.26)
                wall.opening(glass,trim,l,r,.85,3.26,1,'GlassDark',
                             div=[1.51,2.64], louver=(j==1 and i in (1,n-2) and not inner))
        # The narrow glass legs continue into a high ribbon of transom lights.
        l,r = a+.74, b-.74
        wall.panel(stone,TILE,l,r,4.09,7.02)
        for u,v in ((a,l),(r,b)):
            wall.opening(glass,trim,u,v,4.09,7.02,1,'GlassDark',div=[4.94,6.19])
        wall.opening(glass,trim,a,b,7.02,8.23,12 if not inner else 8,'GlassSmoke',
                     div=[7.83],louver=(ends and i%3==1))
        wall.bar(joints,METAL,l-.025,r+.025,6.974,7.023,-.012,.04)
        # A wall behind the truss stays recessed on the east porch.
        points = span(a,b,4)
        for u,v in zip(points,points[1:]):
            stone.face(TILE, [wall.at(u,cap),wall.at(v,cap),
                              wall.at(v,crown(v)),wall.at(u,crown(u))])
        if not inner:
            for s in (1,2):
                k = a+step*s/3
                wall.panel(joints,STONE,k-.008,k+.008,4.09,7.02,.008)
            wall.panel(joints,STONE,l,r,5.47,5.49,.008)
        if arcade:
            wall.bar(frame,TILE,a,b,8.48,8.84,.03,3.48)
            wall.bar(frame,'RoofZinc',a,b,8.39,8.48,.08,3.25)
            if i >= 2:
                wall.bar(frame,TILE,a,b,3.59,4.07,.06,3.49)
                wall.bar(frame,STONE,a,b,4.07,4.12,.07,3.5)
                wall.bar(frame,STONE,a,b,.09,.19,.05,3.50)
                # Visible curb coincides with the non-traversable edge of this gallery.
                wall.bar(stone,STONE,a,b,.13,.43,3.11,3.51)
                wall.bar(joints,METAL,a,b,.41,.455,3.09,3.54)
    for i in range(n+1):
        u = i*step
        w = .263 if i in (0,n) else .223
        base,top = .015, crown(u)+.19
        if inner:
            top = min(top,9.63)
        pier.bar(frame,TILE,u-w,u+w,base,top,-.34,.245,.018)
        pier.bar(joints,STONE,u-w-.024,u+w+.024,.018,.68,-.31,.251,.022)
        pier.bar(joints,DUST,u-w-.025,u+w+.025,.645,.702,-.32,.263)
        for z in (3.5,7.015,8.51):
            pier.panel(joints,STONE,u-w+.014,u+w-.014,z,z+.016,.25)
        if arcade:
            wall.bar(frame,TILE,u-w,u+w,8.01,8.54,.05,3.32)
            if i>2:
                wall.bar(frame,TILE,u-w,u+w,3.31,3.64,.03,3.42)
        if i in (0,n) and not inner:
            p = u+(.354 if i==0 else -.354)
            for j in (0,.143) if not ends else (0,):
                k = p+(j if i==0 else -j)
                joints.rod(METAL,pier.at(k,.24,.158),pier.at(k,top,.158),.062,8,True)
                for h in (.63,3.96,7.76):
                    joints.rod(DARK,pier.at(k,h,.158),pier.at(k,h+.053,.158),.074,8,True)
    for part in (stone,frame,glass,trim,joints):
        part.finish()


def connector():
    group = root('05  /  采光中庭 · gallery')
    bridge = Part(group,'跨馆平台及女儿墙')
    sky = Part(group,'坡面夹胶玻璃')
    grid = Part(group,'采光顶龙骨')
    cable = Part(group,'点支拉杆及压条','Fittings')
    guard = Part(group,'平台栏杆','Fittings')
    # The gallery reads as a long, open slot. Recess the end wall above the bridge.
    bridge.box(TILE,-3.78,3.78,-23.42,23.35,3.56,4.06)
    bridge.box('RoofZinc',-3.72,3.72,-23.44,23.37,4.06,4.12)
    bridge.box(STONE,-3.73,3.73,-20.84,23.31,0,3.56)
    for x in (-2.52,2.52):
        bridge.box(STONE,x-1.21,x+1.21,-23.34,-20.84,0,3.56)
    bridge.box(TILE,-3.79,3.79,16.32,16.63,4.1,8.96)
    for y in (-23.28,22.95):
        bridge.box('GlassDark',-3.58,3.58,y-.046,y+.046,4.12,4.73)
        for u in span(-3.53,3.53,13):
            guard.rod(METAL,(u,y,4.12),(u,y,5.08),.026,6)
        for h in (4.73,4.89,5.08):
            guard.rod(METAL,(-3.59,y,h),(3.59,y,h),.032,6)
    # At the north end the lower connection is closed, with recessed service glazing.
    rear = Wall((3.78,23.35),(-3.78,23.35))
    rear.bar(bridge,STONE,0,7.56,0,.72,-.06,.13)
    rear.bar(bridge,TILE,0,7.56,.72,3.56,-.11,.09)
    rear.panel(bridge,'GlassDark',.35,7.21,.96,3.31,.11,True)
    for u in span(.35,7.21,9):
        rear.bar(guard,METAL,u-.024,u+.024,.94,3.35,.105,.17)
    for u in (-3.53,3.53):
        bridge.box(TILE,u-.17,u+.17,-23.47,-19.64,3.93,8.91)
        for y in (-22.96,-19.95):
            grid.rod(DARK,(u,y,8.42),(u,y,9.22),.083,6)
    # Pitched glass and a lightweight triangulated beam grid supported off the inner walls.
    def roof(x,y):
        return 9.47 - .123*abs(x) + .092*(y+22.94)/45.89
    xx, yy = span(-3.72,3.72,6), span(-22.94,22.95,23)
    for x in xx:
        grid.rod(METAL,(x,yy[0],roof(x,yy[0])),(x,yy[-1],roof(x,yy[-1])),.048,6,True)
    for l,r in zip(xx,xx[1:]):
        for a,b in zip(yy,yy[1:]):
            pts = [(x,y,roof(x,y)) for x,y in ((l,a),(r,a),(r,b),(l,b))]
            sky.face('Canopy',pts)
            sky.face('Canopy',[(x,y,h-.014) for x,y,h in pts[::-1]])
    for i,y in enumerate(yy):
        h = roof(0,y)-.93
        for x in (-3.72,3.72):
            grid.rod('RoofZinc',(0,y,roof(0,y)),(x,y,roof(x,y)),.064,6)
        if i%2 and i<len(yy)-1:
            continue
        grid.rod(DARK,(-3.73,y,h),(3.73,y,h),.052,6)
        for a,b in zip(xx,xx[1:]):
            for x in (a,b):
                cable.rod(METAL,(x,y,roof(x,y)-.025),((a+b)*.5,y,h),.024,5)
        for x in (-3.55,3.55):
            cable.box('BlueTrim',x-.12,x+.12,y-.12,y+.12,h-.18,h+.065)
    for part in (bridge,sky,grid,cable,guard):
        part.finish()


def portal():
    group = root('06  /  南门 · main entrance')
    mass = Part(group,'南门侧墙与雨棚')
    face = Part(group,'门框及固定玻璃')
    trim = Part(group,'雨棚收边及细部','Fittings')
    lamps = Part(group,'嵌入式筒灯','Fittings')
    sign = Part(group,'南门金属底白字 · 体育馆')
    # Match the landing/open door geometry made by CampusArchitecture at runtime.
    # Omit the corridor, parked sliding leaves, floor, paving and approach ramp here.
    mass.box('BlueTrim',-5.05,5.05,-27.03,-23.75,3.025,3.335,.035)
    mass.box(TILE,-3.82,3.82,-24.097,-23.28,2.973,3.59)
    for side in (-1,1):
        x = side*4.35
        mass.box(TILE,x-.25,x+.25,-26.35,-25.85,0,3.05,.035)
        trim.box(STONE,x-.25,x+.25,-26.35,-25.85,.125,.48,.023)
        trim.box(METAL,x-.242,x+.242,-26.353,-25.847,.478,.511,.02)
        a,b = sorted([1.31*side,3.81*side])
        mass.box(STONE,a,b,-24.15,-23.28,0,.596)
        mass.box(TILE,a,b,-24.105,-23.28,.593,2.973)
        glass = Wall((a,-24.197),(b,-24.197))
        glass.bar(face,DARK,0,2.5,.59,2.989,-.11,.012)
        glass.panel(face,'GlassMid',.047,2.453,.655,2.858,.021,True)
        for u in (.036,1.245,2.464):
            glass.bar(trim,METAL,u-.021,u+.021,.626,2.867,.017,.046)
        for h in (.63,2.27,2.853):
            glass.bar(trim,METAL,.022,2.478,h-.022,h+.022,.016,.038)
    face.box(DARK,-1.32,1.32,-24.225,-24.022,2.961,3.028)
    trim.box(METAL,-4.98,4.98,-27.026,-23.77,3.33,3.367,.029)
    trim.box(DARK,-4.97,4.97,-27.03,-26.992,3.072,3.151)
    for k in range(-5,6):
        x = k*.84
        trim.box(METAL,x-.009,x+.009,-26.93,-24.22,3.012,3.029)
        if k%2==0:
            lamps.rod(DARK,(x,-26.54,3.006),(x,-26.54,3.03),.117,12,True)
            lamps.rod('Glow',(x,-26.54,3.001),(x,-26.54,3.009),.088,12,True)
    mass.box(DARK,-3.77,3.77,-26.96,-26.715,3.335,4.368,.046)
    mass.box('BlueTrim',-3.7,3.7,-26.972,-26.939,3.421,4.303,.012)
    for h in (3.405,4.307):
        trim.box(METAL,-3.69,3.69,-26.985,-26.96,h,h+.016)
    letters(sign)
    for part in (mass,face,trim,lamps,sign):
        part.finish()


def east_stair():
    group = root('07  /  东馆南廊 · stair and annex')
    slab = Part(group,'外挂楼梯与挑台')
    parapet = Part(group,'梯段侧板')
    rail = Part(group,'扶手与踏步防滑条','Fittings')
    pavilion = Part(group,'赭红附馆')
    louver = Part(group,'附馆散热百叶','Fittings')
    # A straight pair of flights and a half-landing in the sheltered east arcade.
    # Both flights stay north of the collision line and out of the south approach.
    y0,y1 = -22.94,-20.58
    slab.box(TILE,3.78,5.81,-23.39,-20.31,3.59,4.08)
    slab.box(STONE,3.78,5.81,-23.40,-20.30,4.08,4.12)
    slab.box(TILE,9.32,10.66,y0,y1,1.91,2.13)
    slab.box(TILE,9.77,10.21,-22.28,-21.83,0,1.935,.023)
    slab.box(STONE,3.78,16.52,-23.44,-20.40,.023,.14)
    slab.box(STONE,14.2,16.51,-23.35,-20.44,.132,.154)
    for a,b,top,bottom in ((5.81,9.32,4.12,2.13),(10.66,14.2,2.13,.154)):
        for i in range(12):
            x = a+(b-a)*i/12
            r = a+(b-a)*(i+1)/12
            h = top+(bottom-top)*i/12
            slab.box(TILE,x,r,y0,y1,h-.212,h)
            rail.box(STONE,r-.047,r-.009,y0+.071,y1-.071,h-.004,h+.009)
        def slope(part, mat, lo,hi, start,end):
            # Looking north, CCW in XZ gives the normal toward the front.
            p = [(a,top+lo),(b,bottom+lo),(b,bottom+hi),(a,top+hi)]
            part.skin(mat,[(x,end,z) for x,z in p],[(x,start,z) for x,z in p])
        slope(slab,TILE,-.276,-.032,y0,y1)
        for y in (y0,y1):
            slope(parapet,'BlueTrim',-.242,.614,y-.058,y+.058)
            slope(rail,METAL,.604,.646,y-.072,y+.072)
            for t in span(0,1,4):
                x,z = a+(b-a)*t,top+(bottom-top)*t
                rail.rod(METAL,(x,y,z+.64),(x,y,z+1.047),.026,6)
            for h in (.805,1.047):
                rail.rod(METAL,(a,y,top+h),(b,y,bottom+h),.033,7)
    for a,b,h in ((3.77,5.81,4.12),(9.32,10.66,2.13)):
        for y in (y0,y1):
            parapet.box('BlueTrim',a,b,y-.058,y+.058,h-.211,h+.611)
            for dz in (.644,.805,1.047):
                rail.rod(METAL,(a,y,h+dz),(b,y,h+dz),.033,7)
            rail.rod(METAL,(a,y,h+.61),(a,y,h+1.047),.026,6)
    # Deepening the red termination locally preserves the open bays to its west.
    pavilion.box(RED,20.35,26.9,-22.73,-20.25,.29,7.05,.075)
    pavilion.box(STONE,20.31,26.93,-22.81,-20.24,.022,.62,.055)
    pavilion.box('RoofZinc',20.25,26.98,-22.82,-20.27,7.033,7.166,.026)
    for w in (Wall((20.45,-22.73),(26.8,-22.73)), Wall((20.35,-20.42),(20.35,-22.64))):
        for z,h in ((1.15,2.47),(5.02,6.1)):
            a,b = .39,w.length-.39
            w.bar(pavilion,DARK,a,b,z,h,-.04,.061)
            for k in span(z+.104,h-.054,9):
                w.bar(louver,'RoofZinc',a+.05,b-.05,k,k+.037,.055,.123)
            for u in span(a,b,round(w.length/1.3)):
                w.bar(louver,METAL,u-.028,u+.028,z,h,.055,.13)
    for part in (slab,parapet,rail,pavilion,louver):
        part.finish()


def services():
    group = root('08  /  设备细节 · condenser banks')
    cabinets = Part(group,'空调外机及底座','Fittings')
    fans = Part(group,'格栅与管线','Fittings')
    for x, y, tiers in [(-9.01,-23.88,1),(-18.32,-23.88,1),(18.02,-23.38,2),
                        (19.02,-23.38,2),(37.81,-23.38,2),(38.88,-23.38,1)]:
        cabinets.box(STONE,x-.447,x+.447,y-.052,y+.47,.015,.466,.018)
        for i in range(tiers):
            h = .83 + i*.711
            cabinets.box(TILE,x-.421,x+.421,y,y+.361,h-.321,h+.321,.024)
            fans.rod(DUST,(x-.079,y-.016,h),(x-.079,y+.012,h),.26,18,True)
            fans.rod(METAL,(x-.079,y-.045,h),(x-.079,y-.012,h),.067,8,True)
            for k in range(9):
                d = .239*cos(2*pi*k/9)
                s = .239*sin(2*pi*k/9)
                fans.rod(METAL,(x-.079,y-.032,h),(x-.079+d,y-.032,h+s),.008,4)
            for k in span(h-.183,h+.22,7):
                fans.box(DUST,x+.234,x+.371,y-.006,y+.006,k,k+.026)
            for p in (-.274,.274):
                cabinets.box(METAL,x+p-.043,x+p+.043,y+.02,y+.34,h-.38,h-.29)
            fans.rod(METAL,(x+.397,y+.23,h),(x+.49,y+.23,h-.14),.034,6)
            fans.rod(METAL,(x+.49,y+.23,h-.14),(x+.49,y+.23,.11),.034,6)
    cabinets.finish()
    fans.finish()


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    scene.name = '合工大 · 翡翠湖校区 · 体育馆'
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.length_unit = 'METERS'
    scene['Footprint (m)'] = [110.,48.,14.]
    scene['Unity pivot'] = [403.,0.,534.]
    scene['Axes'] = '+X east, +Y north, +Z up. South approach supplied in game.'
    scene['FBX'] = 'FCX_sport / Shell + Fittings'
    for s, name in ((-1,'01 西馆'),(1,'02 东馆')):
        vault(s,name)
        group = root(('03 西馆' if s<0 else '04 东馆')+'  /  外立面 · walls')
        x0,x1 = sorted((3.78*s,54.72*s))
        front,back = (-23.68 if s<0 else -20.30),23.65
        suffix = ' · '+name
        elevation(group,'南廊'+suffix,Wall((x0,front),(x1,front)),8,arcade=s>0)
        elevation(group,'北侧'+suffix,Wall((x1,back),(x0,back)),8,north=True)
        elevation(group,'东侧'+suffix,Wall((x1,front),(x1,back)),7,ends=True,inner=s<0)
        elevation(group,'西侧'+suffix,Wall((x0,back),(x0,front)),7,ends=True,inner=s>0)
    connector()
    portal()
    east_stair()
    services()
    bpy.context.view_layer.update()
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                view = area.spaces.active
                view.overlay.show_floor = False
                view.shading.color_type = 'MATERIAL'
                view.shading.show_cavity = True
                view.shading.cavity_type = 'WORLD'
                view.region_3d.view_location = (0,0,5)
                view.region_3d.view_distance = 96
                view.region_3d.view_rotation = Vector((-28,109,-38)).to_track_quat('-Z','Y')
    for key in ('Shell','Fittings'):
        objs = [o for o in scene.objects if o['export']==key]
        print(key, len(objs), 'parts', sum(len(o.data.loop_triangles) for o in objs), 'tris')
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE),compress=True)


if __name__ == '__main__':
    build()
