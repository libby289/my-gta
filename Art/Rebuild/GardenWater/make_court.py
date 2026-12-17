"""Survey geometry for CampusGardenWater. Coordinates here are door-right, outwards, up.
Run with CPython and Shapely >= 2.1. Does not rebuild any other campus resource.
© OpenStreetMap contributors, ODbL 1.0. Sources and artistic estimates in README.md.
"""
from math import cos, sin, pi, tau, hypot, dist
from pathlib import Path
import json
import random
import struct
import sys

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[2]
GAME = PROJECT / 'FeicuiCampus'
ASSETS = GAME / 'Assets/FeicuiCampus'
RAW = HERE.parent / 'Survey/research/raw'
DEST = ASSETS / 'Resources/Rebuild/GardenWater/LibraryCourt.bytes'
sys.path.insert(0, str(GAME / 'Logs/Survey/packages'))
from shapely import (Point, Polygon, box, union_all, get_parts,
                     set_precision, constrained_delaunay_triangles)
from shapely.affinity import translate
from shapely.geometry.polygon import orient

# CampusLibrarySide: mid-point of the diagonal, rotated with the library (-90 degrees).
ORIGIN = (-162.25, -126.45)
LENGTH = hypot(20.3, 23.9)
RIGHT = (-20.3 / LENGTH, -23.9 / LENGTH)
OUT = (RIGHT[1], -RIGHT[0])
GRADE = .045
WATER = .115
# NPCs step up 0.20 m, players 0.29 m. Even the inside face starts at terrain grade.
LIP = .19
SHIFT = (6., -1.)
LANTERNS = [(u, s) for u in (-2.56, 2.56) for s in range(11, 77, 13)]


def survey(file, kind, ident):
    raw = json.loads((RAW / file).read_text('utf8'))
    return next(e for e in raw['elements'] if e['type'] == kind and e['id'] == ident)


def project(p):
    return ((p['lon'] - 117.19785) * 111195 * cos(31.77148 * pi / 180),
            (p['lat'] - 31.77148) * 111195)


def door(x, z):
    dx, dz = x - ORIGIN[0], z - ORIGIN[1]
    return (dx * RIGHT[0] + dz * RIGHT[1], dx * OUT[0] + dz * OUT[1])


def world(u, s):
    return (ORIGIN[0] + RIGHT[0] * u + OUT[0] * s,
            ORIGIN[1] + RIGHT[1] * u + OUT[1] * s)


def plan():
    pond = survey('landuse_poi.json', 'way', 325190005)
    assert pond['tags'].get('water') == 'pond'
    outline = Polygon([door(*project(p)) for p in pond['geometry']])
    water = translate(outline, *SHIFT)
    # Only the missing part of way 325190004 inside the rectangular Survey/plan.py
    # exclusion. Existing RoadSetts, the granite walk to the portal and its lights stay intact.
    area = survey('osm_highways.json', 'way', 325190004)
    outer = Polygon([project(p) for p in area['geometry']])
    # Recess the joint by 1 mm to tolerate rounding to the door-space mm grid.
    cut = outer.intersection(box(-226.999, -140, -160, -74.981))
    court = Polygon([door(*p) for p in cut.exterior.coords])
    walk = box(-2.32, 0, 2.32, 90)
    lamps = union_all([box(x-.21, y-.21, x+.21, y+.21) for x, y in LANTERNS])
    base = set_precision(court.difference(union_all([walk, lamps])), .001)
    assert abs(outline.area - 188.434) < .002 and base.contains(water.buffer(1.28))
    return outline, orient(water, 1), base


def offset(poly, amount):
    return set_precision(poly.buffer(amount, join_style='mitre'), .001)


class Mesh:
    """Little-endian Unity positions, UV and sRGB bytes. Only the physics block shares all edges."""
    def __init__(self, collision=False):
        self.vertices, self.indices, self.cache = [], [], {}
        self.collision = collision

    def vertex(self, p, color='ffffff', uv=None):
        u, s, h = p
        a, b = uv if uv is not None else (u, s)
        if self.collision:
            a = b = 0.
        data = struct.pack('<5f', u, h, -s, a, b) + bytes.fromhex(color) + b'\xff'
        if data not in self.cache:
            self.cache[data] = len(self.vertices)
            self.vertices.append(data)
        return self.cache[data]

    def face(self, points, color='ffffff', uv=None):
        ids = [self.vertex(p, color, uv[i] if uv else None) for i, p in enumerate(points)]
        for i in range(1, len(ids)-1):
            self.indices.extend((ids[0], ids[i], ids[i+1]))

    def flat(self, shape, h, pool=None):
        for tri in constrained_delaunay_triangles(shape).geoms:
            pts = list(orient(tri, 1).exterior.coords)[:3]
            # Negative V identifies the still water sheet in GardenPool. Positive V is planting.
            uv = ([(min(1., Point(p).distance(pool.exterior) / 1.35), -1.) for p in pts]
                  if pool is not None else [(x,-y) for x,y in pts])
            self.face([(x,y,h) for x,y in pts], uv=uv)

    def write(self, out):
        n = len(self.vertices)
        assert 3 <= n <= 65535 and len(self.indices) % 3 == 0
        out.write(struct.pack('<II', n, len(self.indices)))
        out.write(b''.join(self.vertices))
        out.write(struct.pack(f'<{len(self.indices)}H', *self.indices))


def walls(mesh, poly, bottom, top):
    # CCW outer contour. For inner faces swap bottom and top.
    for shape in get_parts(poly):
        for ring in (orient(shape, 1).exterior, *orient(shape, 1).interiors):
            pts = list(ring.coords)
            for p,q in zip(pts, pts[1:]):
                d = dist(p,q)
                mesh.face([(*p,bottom),(*q,bottom),(*q,top),(*p,top)],
                          uv=[(0,bottom),(d,bottom),(d,top),(0,top)])


def paving(stone, rose, dark, floor, base, water):
    # Two stone colours around a continuous, low, chamfered coping. Use coplanar
    # inlays cut from the pavement, avoiding floating decals and distant z-fighting.
    outer = offset(water, .47)
    plaza = base.difference(outer)
    lines = [box(x-.105,0,x+.105,88) for x in (-6.5,6.5,19.5,32.5)]
    lines += [box(-20,s-.105,55,s+.105) for s in (17.5,30.5,43.5,56.5,69.5)]
    inlay = union_all(lines).difference(offset(water, 1.22))
    inlay = inlay.union(offset(water,1.02).difference(offset(water,.77)))
    margin = offset(base,-.18)
    dark_strip = plaza.difference(margin).union(offset(water,.61).difference(outer))
    dark.flat(dark_strip, GRADE)
    field = plaza.difference(dark_strip)
    rose.flat(field.intersection(inlay), GRADE)
    stone.flat(field.difference(inlay), GRADE)
    walls(dark, base, -.012, GRADE)
    floor.flat(plaza, GRADE)

    walls(dark, outer, GRADE, LIP-.058)
    walls(dark, water, LIP-.058, -.012)
    # Dress the capping stones individually with a 9 mm recessed joint and a short bevel.
    a = list(orient(water,1).exterior.coords)[:-1]
    b = []
    for i,p in enumerate(a):
        prev,nxt = a[i-1],a[(i+1)%len(a)]
        before,after = dist(prev,p),dist(p,nxt)
        n = ((p[1]-prev[1])/before,(prev[0]-p[0])/before)
        t = ((nxt[1]-p[1])/after,(p[0]-nxt[0])/after)
        k = .47/(1+n[0]*t[0]+n[1]*t[1])
        b.append((p[0]+k*(n[0]+t[0]), p[1]+k*(n[1]+t[1])))
    dark.flat(outer.difference(water), LIP-.016)
    def blend(p,q,t):
        return tuple(x+(y-x)*t for x,y in zip(p,q))
    for i in range(len(a)):
        d = dist(a[i-1],a[i])
        count = max(1,round(d/1.04))
        for j in range(count):
            def at(t,r,h):
                inner,outer_pt = blend(a[i-1],a[i],t),blend(b[i-1],b[i],t)
                return (*blend(inner,outer_pt,r),h)
            start,end = j/count+.0045/d, (j+1)/count-.0045/d
            # Cross section from the pool wall up over the cap and down its outer face.
            profile = [(0,LIP-.058),(0,LIP-.017),(.035,LIP),(.965,LIP),(1,LIP-.017),(1,LIP-.058)]
            # Stone ends face the dark mortar in each joint.
            for t, section in ((start, profile[::-1]), (end, profile)):
                stone.face([at(t,r,h) for r,h in section], uv=[(r*.47,h) for r,h in section])
            v = 0.
            for (r0,h0),(r1,h1) in zip(profile,profile[1:]):
                next_v = v + hypot((r1-r0)*.47,h1-h0)
                stone.face([at(start,r0,h0),at(start,r1,h1),at(end,r1,h1),at(end,r0,h0)],
                           uv=[(0,v), (0,next_v), (d/count,next_v), (d/count,v)])
                v = next_v
    # The shell is deliberately stepable from either side, even from the actual terrain at Y=0.
    floor.flat(outer.difference(water), LIP)
    walls(floor, outer, GRADE, LIP)
    walls(floor, water, LIP, 0.)


def garden(mesh, water):
    # A distance band, not view-dependent depth sampling. Keep the water footprint identical
    # to the surveyed polygon, including its two long straight sides.
    prev = water
    for width in (.17, .62, 1.35):
        inner = offset(water, -width)
        mesh.flat(prev.difference(inner), WATER, water)
        prev = inner
    mesh.flat(prev, WATER, water)

    rng = random.Random(325190005)
    def polar(p, angle, rad, h):
        return (p[0]+rad*cos(angle), p[1]+rad*sin(angle), WATER+h)

    def leaf(p, radius, direction):
        # Notched, gently cupped floating pads with a paler midrib.
        h = rng.uniform(.008,.021)
        center = (*p,WATER+h)
        tone = rng.choice(('547344','457253','628347','788e51','557856'))
        points = []
        for i in range(17):
            a = direction + .138 + (tau-.276)*i/16
            edge = polar(p,a,radius*(.94+.06*cos(a*3)), h+.011+.006*sin(3*a))
            points.append(edge)
        for i in range(16):
            mesh.face([center,points[i],points[i+1]], tone)
        mesh.face([polar(p,direction+pi*.5,radius*.052,h+.003),
                   polar(p,direction+pi,radius*.84,h+.021),
                   polar(p,direction-pi*.5,radius*.052,h+.003)],'8e9e5b')

    def flower(p, size):
        # Two whorls of pointed petals around a raised yellow receptacle.
        for layer,n in enumerate((9,7)):
            for j in range(n):
                angle = tau*j/n+layer*.36
                tip = polar(p,angle,size*(1-layer*.29),.044+size*(.54+layer*.31))
                root = polar(p,angle,size*.09,.032)
                left = polar(p,angle-.43,size*.54,.039+size*.22)
                right = polar(p,angle+.43,size*.54,.039+size*.22)
                ridge = polar(p,angle,size*.52,.043+size*.31)
                mesh.face([root,left,ridge],'e7a9a8')
                mesh.face([root,ridge,right],'f2c5bc')
                mesh.face([ridge,left,tip],'fff3db')
                mesh.face([right,ridge,tip],'fbe5d2')
        for k in range(9):
            mesh.face([(*p,WATER+.032+size*.49),polar(p,k*tau/9,size*.27,.045),
                       polar(p,(k+1)*tau/9,size*.27,.045)],'e9aa3e')

    def reeds(p):
        for i in range(19):
            a = i*2.39996
            h = rng.uniform(.28,.89)
            spread = rng.uniform(.11,.38)
            color = rng.choice(('52704b','788c50','698446','879354'))
            def blade(t,side):
                width = .019*(1-t*t)
                v = polar(p,a,spread*(.23+t*t),h*t-.004)
                return (v[0]-side*sin(a)*width,v[1]+side*cos(a)*width,v[2])
            mesh.face([blade(0,-1),blade(0,1),blade(.54,1),blade(.54,-1)],color)
            mesh.face([blade(.54,-1),blade(.54,1),blade(1,0)],color)

    # Chosen vegetated corners only. Reserve most of the water as an open reflecting surface.
    occupied = []
    for i in (0,2,3,5,6):
        u,s = water.exterior.coords[i]
        c = water.centroid
        d = hypot(u-c.x,s-c.y)
        center = (u+(c.x-u)*1.16/d,s+(c.y-s)*1.16/d)
        if i in (0,3,5):
            reeds(center)
            occupied.append((center,.35))
        made = 0
        for j in range(100):
            p = polar(center,rng.uniform(0,tau),rng.uniform(.22,1.89),0)[:2]
            r = rng.uniform(.105,.278)
            if not water.contains(Point(p)) or water.exterior.distance(Point(p)) < r+.06:
                continue
            if any(dist(p,q)<r+other+.019 for q,other in occupied):
                continue
            if made in (2,8):
                flower(p,.13 if made == 2 else .098)
            else:
                leaf(p,r,rng.uniform(0,tau))
            occupied.append((p,r))
            made += 1
            if made >= 14: break


def generate():
    outline, water, base = plan()
    stone, rose, dark, plants, floor = Mesh(), Mesh(), Mesh(), Mesh(), Mesh(True)
    paving(stone, rose, dark, floor, base, water)
    garden(plants, water)
    groups = (stone, rose, dark, plants, floor)
    print('Original pond',world(*outline.centroid.coords[0]),'area',water.area)
    print('Adjusted pond',world(*water.centroid.coords[0]),'court incl pond',base.area)
    print('Triangles (stone, rose, dark, garden, walkable):', [len(g.indices)//3 for g in groups])
    return groups


def encode():
    from io import BytesIO
    result = BytesIO()
    result.write(b'GWC1')
    for part in generate():
        part.write(result)
    return result.getvalue()


if __name__ == '__main__':
    DEST.write_bytes(encode())
