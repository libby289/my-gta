"""Liren Lake black swan. X is right, +Y is the bill, and Z=0 is the waterline."""
import math
import random

from nature_mesh import Sculpture, sample_curve, vec

NECK_PIVOT = vec(0, .54, .25)
# (forward, mid-height, width, depth). The breast and stern are a single loft.
HULL = [(-1.178,.185,.025,.034),(-1.09,.165,.135,.113),(-.94,.155,.263,.205),
        (-.68,.160,.376,.244),(-.39,.172,.465,.279),(-.10,.173,.484,.313),
        (.18,.170,.447,.315),(.41,.165,.360,.290),(.58,.185,.266,.251),
        (.715,.218,.179,.183),(.789,.203,.069,.077),(.806,.198,.009,.021)]


def section(y):
    for a, b in zip(HULL, HULL[1:]):
        if y <= b[0]:
            t = max(0, (y-a[0])/(b[0]-a[0]))
            return [low + (high-low)*t for low, high in zip(a[1:], b[1:])]
    return HULL[-1][1:]


def cape_point(y, angle, side, relief):
    center, width, depth = section(y)
    return vec(side * (width + relief) * math.sin(angle), y,
               center + (depth + relief) * math.cos(angle))


def cape_feather(mesh, y0, y1, angle0, angle1, angular_width, relief, curl, side, tile, lod):
    steps = (8, 5)[lod]
    cross_stops = (-1, -.55, 0, .55, 1) if lod == 0 else (-1, 0, 1)
    rows = []
    for i in range(steps+1):
        t = i/steps
        # Vane has oval shoulders, a ridged rachis and slightly upturned free tips.
        width = angular_width*(.11 + .89*math.sin(math.pi*t**1.25)**.65) * (1-.40*t)
        angle = angle0 + (angle1-angle0)*t + .07*math.sin(math.pi*t)
        y = y0 + (y1-y0)*t
        row = []
        for u in cross_stops:
            loft = relief * math.sin(math.pi * min(.90,t))**.72
            loft += .017 * (1-abs(u)) * math.sin(math.pi*t) + curl*t**4*(.45+.55*(1-abs(u)))
            y_curved = y + abs(u)**1.9 * .025*t
            row.append(mesh.vertex(cape_point(y_curved, angle+width*u, side, loft)))
        rows.append(row)
    for i in range(steps):
        for j in range(len(cross_stops)-1):
            quad = (rows[i][j], rows[i][j+1], rows[i+1][j+1], rows[i+1][j])
            t0, t1 = i/steps, (i+1)/steps
            u0, u1 = (cross_stops[j]+1)/2, (cross_stops[j+1]+1)/2
            uv = ((u0,t0),(u1,t0),(u1,t1),(u0,t1))
            if side > 0:
                quad, uv = tuple(reversed(quad)), tuple(reversed(uv))
            mesh.face(quad, tile, uv, 1)


def free_feather(mesh, start, tip, width, curve, tile, lod):
    span = tip-start
    across = vec(-span.y, span.x, 0).normalized()
    cross_stops = (-1, -.44, 0, .44, 1) if lod == 0 else (-1, 0, 1)
    points = []
    steps = (8, 5)[lod]
    for i in range(steps+1):
        t = i/steps
        vane_width = width * (.085 + .915*math.sin(math.pi*t**1.65)**.71) * (1-.18*t)
        row = []
        for u in cross_stops:
            camber = .035 * (1-u*u) * math.sin(math.pi*t)
            curl = curve * t**4 * (.75+.25*abs(u))
            barb_tip = vec(0, .039 * abs(u) * t, camber+curl)
            row.append(mesh.vertex(start + span*t + across * (vane_width*u) + barb_tip))
        points.append(row)
    for i in range(steps):
        for j in range(len(cross_stops)-1):
            u0, u1 = (cross_stops[j]+1)/2, (cross_stops[j+1]+1)/2
            mesh.face((points[i][j], points[i+1][j], points[i+1][j+1], points[i][j+1]),
                      tile, ((u0,i/steps),(u0,(i+1)/steps),(u1,(i+1)/steps),(u1,i/steps)), 1)


def make_body(lod):
    mesh = Sculpture()
    mesh.loft(HULL if lod == 0 else HULL[::2]+HULL[-1:], (40,22)[lod], 0)
    rng = random.Random(549)
    # Long primaries first, then three offset courses of progressively shorter coverts.
    courses = ((.182,-1.06,.26,1.29,9,.155,.033,.022),
               (.378,-.72,.32,1.43,10,.143,.039,.019),
               (.459,-.43,.38,1.42,10,.132,.051,.014),
               (.456,-.12,.37,1.36,8,.144,.054,.009))
    for side in (-1,1):
        for y0, y1, a0, a1, count, width, relief, curl in courses[:(4,3)[lod]]:
            count = count if lod == 0 else (count + 1)//2
            for i in range(count):
                t = i / (count-1)
                a = a0 + (a1-a0)*t + rng.uniform(-.018,.018)
                tile = 3 if (i + side) % 4 == 0 else 2
                cape_feather(mesh, y0 - .21*t + rng.uniform(-.033,.028),
                             y1 - .08*t + rng.uniform(-.05,.044), a + .07, a + .12,
                             width * rng.uniform(.94,1.16) * (1 if lod == 0 else 1.7),
                             relief * rng.uniform(.81,1.16), curl * rng.uniform(.61,1.34), side, tile, lod)
        for i in range((5,3)[lod]):
            p = i/((5,3)[lod]-1)
            start = vec(side*(.07+p*.23), -.54-.16*p, .407-.073*p)
            tip = vec(side*(.065+p*.27), -1.155+.26*p, .242+.121*p)
            free_feather(mesh, start, tip, .075 if lod == 0 else .10, rng.uniform(.038,.101), 2+(i%3 == 0), lod)
    # Small overlapping dorsal feathers continue the wing arcs across the back.
    for side in (-1,1):
        for i in range((6,3)[lod]):
            y0 = .353 - .189 * i * (1 if lod == 0 else 1.8)
            cape_feather(mesh,y0,y0-.39,.10,.15,.145,.031,.016,side,2 + (i%3==1),lod)
    # Tail fan sits just below the curled scapulars, with independently tapered ends.
    for i in range((9,5)[lod]):
        spread = i / ((9,5)[lod]-1) * 2 - 1
        start = vec(spread*.16, -.866 + .03*abs(spread), .263 - abs(spread)*.03)
        tip = vec(spread*.24, -1.276 + abs(spread)*.15, .177 + (1-abs(spread))*.035)
        free_feather(mesh, start, tip, .056, .033, 2, lod)
    return mesh


def lens(mesh, center, dimensions, sides, tile, slot):
    w, length, h = dimensions
    rings = []
    for angle in (-1.54,-1.18,-.67,0,.67,1.18,1.54):
        c = math.cos(angle)
        rings.append((center.y+length*math.sin(angle),center.z,w*c,h*c))
    # Move the resulting rounds sideways while retaining the same ring winding.
    before = len(mesh.vertices)
    mesh.loft(rings, sides, tile, slot)
    mesh.vertices[before:] = [(x+center.x, y, z) for x,y,z in mesh.vertices[before:]]


def make_neck(lod):
    mesh = Sculpture()
    # Real black swan proportions: the slender upper S flows from a wider chest.
    sections = [(.306,.137,.159,.89),(.431,.224,.179,.91),(.539,.310,.161,.97),
                (.646,.422,.132,1.02),(.721,.564,.105,1.04),(.727,.727,.091,1.04),
                (.693,.909,.080,1.01),(.649,1.075,.074,1.01),(.663,1.232,.079,1.01),
                (.714,1.340,.089,1.02),(.788,1.399,.101,.96),(.849,1.421,.121,.82),
                (.898,1.424,.131,.74),(.948,1.417,.126,.70),(.995,1.401,.100,.68),
                (1.033,1.390,.073,.64),(1.063,1.388,.027,.66)]
    steps = (3,2)[lod]
    curve = sample_curve([vec(f,z,r) for f,z,r,_ in sections], steps)
    aspects = []
    for a, b in zip(sections, sections[1:]):
        aspects.extend(a[3] + (b[3]-a[3])*i/steps for i in range(steps))
    aspects.append(sections[-1][3])
    radii = [(q.z, aspect) for q, aspect in zip(curve, aspects)]
    mesh.tube([vec(0,q.x,q.y) for q in curve], radii, (30,16)[lod], tile=1)
    # The pale band is a strip of the bill surface encircling both mandibles.
    bill = [(.974,1.401,.065,.043),(1.001,1.387,.096,.052),(1.038,1.380,.095,.049),
            (1.081,1.373,.081,.041),(1.116,1.364,.069,.033),(1.155,1.354,.062,.030),
            (1.183,1.346,.057,.027),(1.217,1.341,.048,.024),(1.237,1.338,.034,.018),
            (1.245,1.337,.012,.009)]
    mesh.loft(bill, (36,18)[lod], 4, 2, lambda i: 5 if i in (6,7) else (9 if i > 7 else 4))
    for sign in (-1, 1):
        # Sculpted lower-bill slit, recessed nostril, russet iris and glossy pupil.
        path = [vec(sign*w*.995,f,z-.008) for f,z,w,_ in bill[1:-1]]
        mesh.tube(path, [.0017,.0026,.0027,.0021,.0018,.0014,.0013,.0011], (8,5)[lod], tile=7, slot=2)
        lens(mesh, vec(sign*.079,1.070,1.393),(.011,.017,.007),(14,8)[lod],7,2)
        lens(mesh, vec(sign*.111,.946,1.444),(.019,.032,.026),(18,10)[lod],7,3)
        lens(mesh, vec(sign*.127,.946,1.444),(.007,.024,.020),(18,10)[lod],6,3)
        lens(mesh, vec(sign*.132,.950,1.445),(.004,.016,.015),(14,8)[lod],7,3)
        if lod == 0:
            lens(mesh, vec(sign*.136,.953,1.451),(.0008,.0026,.0030),8,8,3)
    return mesh
