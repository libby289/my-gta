"""JadeJet skin tooling. Original flat pattern in texels (1024 per metre).

Everything is stamped on a torus, including the detail at the top/bottom join.
The same die drives height, finish, bare alloy and sealant occlusion.
"""
from math import ceil, cos, floor, hypot, sin, tau
from random import Random

import numpy as np
from PIL import Image, ImageDraw

N = 4096

# Stringers, looking down at the PNG. The last bay wraps back to the first.
RAILS = [
    [(0,170), (N,170)],
    [(0,754), (710,754), (880,654), (2130,654), (2312,754), (N,754)],
    [(0,1342), (1472,1342), (1604,1260), (3460,1260), (3600,1342), (N,1342)],
    [(0,1710), (N,1710)],
    [(0,2380), (287,2380), (431,2296), (2010,2296), (2154,2380), (N,2380)],
    [(0,3000), (2360,3000), (2560,2876), (3504,2876), (3698,3000), (N,3000)],
    [(0,3530), (1196,3530), (1304,3600), (2612,3600), (2720,3530), (N,3530)],
    [(0,N+170), (N,N+170)],
]
# x on the upper rail, optional dogleg points, x on the lower rail.
FRAMES = [
    [(338,338), (1306,(1306,407),(1434,515),1434), (2508,2390), (3280,(3280,362),(3370,452),3370)],
    [(338,(338,925),(482,1009),482), (1074,1074), (1840,1840), (2390,2390), (3370,(3370,1012),(3260,1122),3260)],
    [(832,732), (1840,1840), (2704,2704), (3772,3664)],
    [(504,504), (1340,(1340,1880),(1236,1984),1236), (2248,2248), (2740,2840), (3664,3664)],
    [(148,(148,2680),(250,2782),250), (912,912), (1672,1672), (2640,(2640,2556),(2440,2696),2440), (3392,3392)],
    [(744,620), (1672,1672), (2180,2180), (3212,(3212,3204),(3314,3306),3314)],
    [(338,338), (1306,1306), (2080,(2080,3864),(2212,3952),2212), (2936,2936), (3654,3654)],
]


def unit(a):
    return np.clip(a, 0., 1.)


def bell(x):
    return np.exp(-x*x)


def patch(x, y, w, h):
    """Indexed destination and local pixel centres, including across texture edges."""
    u = np.arange(floor(x-w), ceil(x+w)+1)
    v = np.arange(floor(y-h), ceil(y+h)+1)
    return np.ix_(v % N, u % N), u[None,:].astype('f')-x, v[:,None].astype('f')-y


def stamp(field, ij, mask):
    field[ij] = np.maximum(field[ij], np.rint(255*unit(mask)).astype('u1'))


def swipe(field, x, y, length, angle, width, bend, power):
    """Soft tapered parabolic trail, from a polish hairline to a broad oil streak."""
    a, b, l = cos(angle), sin(angle), length/2
    r = abs(bend)+width*2.5
    ij, u, v = patch(x, y, l*abs(a)+r*abs(b), l*abs(b)+r*abs(a))
    t = ((a*u+b*v)/l)**2
    d = -b*u+a*v-bend*t
    stamp(field, ij, power*unit(1-t)**.72 * bell(d/width))


def fillet(points, r, loop=False):
    """Small, tangent-continuous tool radii at changes of direction."""
    p = np.asarray(points, float)
    out = []
    for k, b in enumerate(p):
        if not loop and k in (0, len(p)-1):
            out.append(b)
            continue
        a, c = p[k-1]-b, p[(k+1)%len(p)]-b
        la, lc = hypot(*a), hypot(*c)
        radius = min(r, .48*la, .48*lc)
        for t in np.linspace(0, 1, 9):
            out.append(b+radius*((1-t)**2*a/la+t*t*c/lc))
    if loop:
        out.append(out[0])
    return [tuple(map(float, pt)) for pt in out]


def offset(points, x, y):
    return [(a+x, b+y) for a,b in points]


def arc(x, y, radius, n=64):
    return [(x+radius*cos(tau*i/n), y+radius*sin(tau*i/n)) for i in range(n+1)]


class Skin:
    def __init__(self):
        self.rng = Random(270914)
        self.panel = Image.new('L', (N,N), 128)
        self.pen = ImageDraw.Draw(self.panel)
        self.gap = np.full((N,N), 36., 'f')  # min distance normalized to cutter width
        self.press = np.zeros((N,N), 'f')    # fastener/handle height in texels
        self.cavity, self.metal, self.oil, self.nicks = (np.zeros((N,N), 'u1') for _ in range(4))
        self.count = 0

    def fill(self, points, tone):
        for dx in (0,-N):
            for dy in (0,-N):
                self.pen.polygon(offset(points,dx,dy), fill=tone)

    def cut(self, path, width):
        # Analytic distance, not a staircase of integer-width line draws. Union at T joints.
        margin = ceil(29*width)
        for (ax,ay), (bx,by) in zip(path, path[1:]):
            dx,dy = bx-ax,by-ay
            dd = dx*dx+dy*dy
            if dd < 1e-8:
                continue
            pieces = ceil(dd**.5/360)
            for k in range(pieces):
                t = (k+.5)/pieces
                ij,u,v = patch(ax+dx*t, ay+dy*t, abs(dx)*.5/pieces+margin, abs(dy)*.5/pieces+margin)
                s = np.clip((u*dx+v*dy)/dd, -.5/pieces, .5/pieces)
                d = np.hypot(u-s*dx, v-s*dy) / width
                self.gap[ij] = np.minimum(self.gap[ij], d)

    def stud(self, x, y, r=3.6, drive=''):
        """Painted flush rivet, or a countersunk silver quarter-turn/hex screw."""
        rand = self.rng.uniform
        ij,u,v = patch(x,y, r+9,r+9)
        if not drive and (self.gap[round(y)%N,round(x)%N] < 8 or self.cavity[ij].max() > 65):
            return
        self.count += 1
        d = np.hypot(u,v)
        ring = bell((d-r)/(.81 if not drive else .99))
        head = unit(r+.12-d)
        # A shallow dimple around the head and a polished crown, not proud studs.
        height = -.48*ring - .17*bell(d/(r+3.3)) + .21*bell(d/(.82*r))
        recess = .63*ring+.045*bell(d/(r+2))
        if drive:
            ang = rand(0,tau)
            a,b = abs(cos(ang)*u+sin(ang)*v),abs(cos(ang)*v-sin(ang)*u)
            if drive == 'hex':
                slot = unit(2.83-np.maximum(b, .866*a+.5*b))
            else:
                slot = unit(1.45-b)*unit(r-.55-a)
            height -= .81*slot
            recess += .97*slot
            polish = head*rand(.48,.91)*(1-slot)
        else:
            pop = bell(d/.78) * rand(.05,.28)
            height -= pop
            recess += pop
            polish = head*(.025+.64*self.rng.random()**4)
        self.press[ij] += height
        stamp(self.cavity, ij, recess)
        stamp(self.metal, ij, polish+.17*bell((d-r-1.3)/.9))
        if self.rng.random() < (.45 if drive else .13):
            length = rand(14,136)
            swipe(self.oil,x+.27*length,y,length,rand(-.022,.022),rand(2,6),rand(-1,1),rand(.13,.69))

    def row(self, path, pitch, side, r=3.5, drive='', trim=0):
        p = np.asarray(path)
        s = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
        length = s[-1]-2*trim
        n = max(1,round(length/pitch))
        ts = trim+(np.arange(n)+.5)*length/n
        # Interpolate positions along arc length; use a short secant for corner normals.
        def point(t):
            return np.interp(t,s,p[:,0]), np.interp(t,s,p[:,1])
        x,y = point(ts)
        u,v = np.subtract(point(ts+4),point(ts-4))
        k = side/np.hypot(u,v)
        for a,b in zip(x-v*k,y+u*k):
            self.stud(float(a),float(b),r,drive)

    def frame(self):
        def on(rail, x):
            return x, float(np.interp(x,*zip(*rail)))
        def between(rail, start, end):
            return [(x+k,y) for k in (0,N) for x,y in rail if start < x+k < end]
        rows = []
        for i,frames in enumerate(FRAMES):
            top,bottom = RAILS[i:i+2]
            divs = [fillet([on(top,a), *mid, on(bottom,b)], 14) for a,*mid,b in frames]
            for j,(a,b) in enumerate(zip(divs, divs[1:]+[offset(divs[0],N,0)])):
                plate = a + between(bottom,a[-1][0],b[-1][0]) + b[::-1] + between(top,a[0][0],b[0][0])[::-1]
                self.fill(plate, self.rng.randint(58,198))
                self.cut(a, (.94,1.15,.83,1.03)[(j+2*i)%4])
                rows.append((a, (52,63,48)[(i+j)%3], -14, 3.65, '', 17))
                if (j+i)%3 == 1:
                    rows.append((a,52,14,3.35,'',17))
            track = fillet(top,24)
            self.cut(track, (1.08,.93,1.12,.77,1.06,.94,.82)[i])
            pitch = (48,56,64,52,58,48,62)[i]
            rows.append((track,pitch,15))
            if i in (0,2,4,5):
                rows.append((track,pitch,-15))
        return rows
    def cover(self, x, y, outline, radius, tone, width=1.06):
        p = fillet(offset(outline,x,y), radius, True)
        self.fill(p, tone)
        self.cut(p, width)
        return p

    def latch(self, x, y, vertical=False):
        # Flush paddle with a relieved finger well and paired hinge pins.
        def pt(u,v):
            return (x-v,y+u) if vertical else (x+u,y+v)
        def path(pts, radius, w):
            loop = fillet([pt(a,b) for a,b in pts], radius, True)
            self.cut(loop, w)
        path([(-45,-15),(35,-15),(45,-6),(45,6),(35,15),(-45,15)],6,.74)
        path([(-32,-10),(14,-10),(14,10),(-32,10)],3,.52)
        self.cut([pt(24,-12),pt(24,12)],.61)
        ij,a,b = patch(x,y,20 if vertical else 50,50 if vertical else 20)
        u,v = (b,-a) if vertical else (a,b)
        well = unit(10.5-abs(v))*unit(5.8-abs(u-19))
        self.press[ij] -= 1.2*well
        stamp(self.cavity,ij,well*.63)
        stamp(self.metal,ij,unit(9-abs(v))*unit(22-abs(u+9))*.33)
        self.stud(*pt(-38,7),2.35,'slot')
        self.stud(*pt(-38,-7),2.35,'slot')

    def cap(self, x, y, r, n):
        self.fill(arc(x,y,r), 62)
        self.cut(arc(x,y,r,120), 1.17)
        self.cut(arc(x,y,r-23,96), .68)
        self.fill(arc(x,y,r-23), 157)
        for a in np.arange(n)*tau/n+tau/(2*n):
            self.stud(x+(r-12)*cos(a),y+(r-12)*sin(a),5.5,'hex')
        if r > 78:
            self.latch(x,y)
            self.cut([(x-12,y+27),(x+12,y+27)],.58)
            self.cut([(x-12,y-27),(x+12,y-27)],.58)
        else:
            self.cut(arc(x,y,25),.69)
            self.stud(x,y,12,'slot')

    def doors(self):
        # Inspection panel with swept nose, two recessed catches, aft hinge line.
        a = self.cover(2844,1000,[(-266,-57),(-154,-158),(196,-158),(268,-86),
                       (268,105),(215,158),(-198,158),(-266,90)],20,72,1.23)
        self.row(a,83,17,6.45,'slot')
        for off in (-68,68):
            self.latch(3041,1000+off,True)
        # A low, slotted hinge keeper with two machined feet.
        self.cover(2642,999,[(-7,-64),(7,-64),(7,64),(-7,64)],6,163,.54)
        self.cut([(2642,970),(2642,1028)],.62)
        for y in (964,1034):
            self.cut([(2635,y),(2649,y)],.51)
        for y in (953,1045):
            self.stud(2658,y,5.6,'hex')
        # Smaller faceted cover with integral service plug, and two oval fairings.
        a = self.cover(876,2012,[(-208,-52),(-70,-137),(151,-137),(207,-81),
                       (207,81),(151,137),(-70,137),(-208,52)],25,182,1.08)
        self.row(a,82,16,6,'hex')
        self.cap(928,2012,69,6)
        self.latch(796,2012,True)
        self.cap(2068,2624,107,10)
        self.cap(3824,474,64,6)
        for x,y,w,h in [(790,407,122,60),(2786,3278,168,73),(761,4067,142,55)]:
            self.cover(x,y,[(-w,-h),(w,-h),(w,h),(-w,h)],h*.94,101,.88)
            for side in (-1,1):
                for a in (-1,1):
                    self.stud(x+side*(w-40),y+a*(h-20),5.8,'slot')
                self.stud(x+side*(w-18),y,5.8,'slot')
            if w > 140:
                self.latch(x,y)
            else:
                self.stud(x,y,13,'hex')
        for x,y in [(1320,1514),(1404,1514),(3198,3910)]:
            self.cut(arc(x,y,21),.72)
            self.stud(x,y,9.6,'slot')

    def weather(self):
        rand = self.rng.uniform
        # Uneven streaks near the frame seals and old wipe marks, carried along U.
        for _ in range(200):
            x,y = rand(0,N),rand(0,N)
            length = rand(55,390)
            swipe(self.oil,x,y,length,rand(-.055,.055),rand(3,29),rand(-3,3),rand(.015,.20))
        # Scuff clusters are biased towards places touched by tools, not uniform grit.
        spots = [(2068,2624),(928,2012),(3824,474),(2786,3278),(3041,952),
                 (3041,1065),(796,2012),(761,4067),(1320,1514),(790,407)]
        for i in range(186):
            if i < 90:
                u,v = self.rng.choice(spots)
                x,y = u+rand(-102,102),v+rand(-85,85)
                angle = rand(-1.55,1.55)
            else:
                x,y = rand(0,N),rand(0,N)
                angle = rand(-.53,.53)
            # Most passes merely dull the finish; far fewer break through the paint.
            length0 = rand(9,52)
            strength = rand(.11,.57) if i%6 else rand(.5,.84)
            swipe(self.oil,x,y,length0*2.1,angle,rand(3.5,11),rand(-2,2),strength*.28)
            for _ in range(self.rng.randint(1,5)):
                length = 3+length0*rand(.24,1.4)
                swipe(self.nicks,x+rand(-21,21),y+rand(-9,9),length,angle+rand(-.13,.13),
                      rand(.49,1.25),rand(-.038,.038)*length,strength*rand(.41,1.13))

    def build(self):
        rows = self.frame()
        self.doors()
        for args in rows:
            self.row(*args)
        # Intermittent blind stringers; no engraved joint underneath these heads.
        for x0,x1,y in [(1490,2334,545),(2560,3256,412),(510,1798,1140),
                        (2780,3690,1482),(1390,2680,2102),(182,796,2650),
                        (2664,3372,2588),(3456,4592,3124),(1390,2106,3764)]:
            self.row([(x0,y),(x1,y)],61,0,3.1)
        self.weather()
        self.panel = np.asarray(self.panel)
        return self


def canopy():
    """Independent, continuous polishing arcs. No fuselage data or opaque framing."""
    rng = Random(9273)
    rand = rng.uniform
    haze = np.zeros((N,N),'u1')
    hair = np.zeros_like(haze)
    for _ in range(125):
        x,y = rand(0,N),rand(0,N)
        a,l = rand(-.45,.45),rand(165,737)
        curve = rand(-.07,.07)*l
        swipe(haze,x,y,l,a,rand(9,48),curve,rand(.09,.71))
        for _ in range(rng.randint(2,9)):
            swipe(hair,x+rand(-20,20),y+rand(-28,28),l*rand(.5,1),a+rand(-.011,.011),
                  rand(.49,1.24),curve,rand(.06,.33))
    for _ in range(232):
        x,y = rand(0,N),rand(0,N)
        a = rand(-1.5,1.5)
        for _ in range(rng.randint(1,4)):
            length = rand(7,152)
            swipe(hair,x+rand(-21,21),y+rand(-9,9),length,a+rand(-.11,.11),
                  rand(.55,1.42),rand(-.034,.034)*length,rand(.15,.94))
    return haze,hair
