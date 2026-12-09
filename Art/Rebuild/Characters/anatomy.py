"""Individualized anatomy, pigment and hair groom. Source terms in PROVENANCE.md."""
from collections import defaultdict
from functools import lru_cache
from math import atan2, cos, exp, pi, sin, sqrt
from pathlib import Path
from random import Random
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.noise import noise_vector
from meshcraft import band, mix, scale, smooth, tone

SOURCES = Path(__file__).resolve().parent / 'Sources' / 'MakeHuman'


@lru_cache(None)
def obj_data(name):
    vertices, groups = [], defaultdict(list)
    group = 'mesh'
    for line in (SOURCES / name).read_text().splitlines():
        if line.startswith('v '):
            vertices.append(Vector(tuple(map(float, line.split()[1:4]))))
        elif line.startswith('g '):
            group = line.split()[1]
        elif line.startswith('f '):
            groups[group].append(tuple(int(word.split('/')[0])-1 for word in line.split()[1:]))
    return vertices, groups


@lru_cache(None)
def morph_data(name):
    return [(int(i), Vector((float(x), float(y), float(z))))
            for line in (SOURCES / (name + '.target')).read_text().splitlines()
            if (p := line.split()) and not line.startswith('#') for i, x, y, z in [p]]


def centroid(points):
    return sum(points, Vector((0, 0, 0))) / len(points)


def subset(faces):
    indices = sorted({i for face in faces for i in face})
    remap = {i: j for j, i in enumerate(indices)}
    return indices, [tuple(remap[i] for i in f) for f in faces]


def create_anatomy(actor):
    original, groups = obj_data('base.obj')
    points = [v.copy() for v in original]
    for name, strength in actor.spec['morphs'].items():
        for i, delta in morph_data(name):
            points[i] += delta * strength

    def joint(name):
        return centroid([points[i] for i in {i for f in groups['joint-' + name] for i in f}])

    eye = joint('l-eye')
    eye_height, eye_depth = 1.625, .085
    sx, sy, sz = actor.spec['face_scale']
    def xform(v):
        # A unified rig with per-person proportions and a small original facial asymmetry.
        above_eye = v.y-eye.y
        foremost = smooth(.48, 1.32, v.z)
        asym = .0014 * foremost * sin(7*v.x + 3.4*v.y) * exp(-((above_eye+.40)/.66)**2)
        return Vector((v.x*sx, -eye_depth-(v.z-eye.z)*sy+asym, eye_height+above_eye*sz+asym*.44))

    transformed = list(map(xform, points))
    head_faces = [f for f in groups['body'] if min(transformed[i].z for i in f) > 1.383
                  and max(abs(transformed[i].x) for i in f) < .139]
    ids, faces = subset(head_faces)
    def neck_fit(v):
        # Keep the buried cut edge inside the collar even when the head turns.
        t = smooth(1.502, 1.565, v.z)
        # Smooth limit based on neck height. This eliminates the remnant of the source shoulders.
        limit = .043 + .020*smooth(1.459, 1.533, v.z) + t*.069
        center = -.021-.014*t
        radial = sqrt(v.x*v.x + ((v.y-center)*.87)**2)
        if radial > limit:
            front = smooth(.018,.059,center-v.y)
            chin_clearance = front*smooth(1.469,1.506,v.z)
            shrink = 1 - (1-limit/radial)*(1-chin_clearance)
            return Vector((v.x*shrink, center+(v.y-center)*shrink, v.z))
        return v.copy()
    head = [neck_fit(transformed[i]) for i in ids]
    bvh = BVHTree.FromPolygons(head, faces)
    skin = tone(actor.spec['skin'])
    lip_color = tone(actor.spec['lip'])
    lip_line = tone(actor.spec['mouth_line'])
    mouth = transformed[520]
    eyelid = xform(eye)
    rng = Random(actor.spec['seed'])
    freckles = [(rng.choice([-1, 1])*rng.uniform(.022, .065), eye_height-rng.uniform(.014,.043),
                 rng.uniform(.0007,.00175), rng.uniform(.09,.34)) for _ in range(actor.spec['freckles'])]

    def skin_color(v, i):
        x, y, z = v
        front = -y
        pore = noise_vector(v*650)[0]
        base = scale(skin, 1+ .065*noise_vector(v*39)[1] + .026*pore)
        jaw = exp(-((z-1.520)/.035)**2)*smooth(.008, .095, abs(x))
        base = mix(base, scale(skin,.78), jaw*(.30 if actor.spec['style'] in ('courier','field') else .10))
        cheek = exp(-((abs(x)-.053)/.026)**2 -((z-eye_height+.031)/.027)**2)*smooth(.053,.098,front)
        base = mix(base, tone('BD7970'), cheek*.32)
        lid = exp(-((abs(x)-eyelid.x)/.023)**2 -((z-eyelid.z-.006)/.014)**2)*smooth(.055,.114,front)
        base = mix(base, scale(skin, .61), lid*.36)
        ear = smooth(.070,.106,abs(x))*exp(-((z-eye_height+.025)/.040)**2)
        base = mix(base, tone('A45D4D'), .27*ear)
        # Cupid's bow/chin transition follows the underlying authored face geometry.
        xx = abs(x)/(actor.spec['lip_width'])
        lip_z = mouth.z + .0034*xx**1.65 + .00075*sin(17*xx)
        u = (z-lip_z) / (.0132 if z > lip_z else .0145)
        pigment = (1-smooth(.48,1.11, sqrt(xx*xx+u*u))) * smooth(-mouth.y-.014,-mouth.y+.0040,front)
        base = mix(base, lip_color, pigment * .86)
        line = (1-smooth(.00027,.0020,abs(z-lip_z))) * (1-smooth(.72,.99,xx))
        base = mix(base, lip_line, line*pigment*.70)
        nostril = exp(-((abs(x)-.014)/.0040)**2-((z-transformed[317].z)/.0045)**2)*smooth(.102,.122,front)
        base = mix(base, scale(skin,.38), nostril*.37)
        if cheek > .16:
            for fx,fz,r,amount in freckles:
                if (x-fx)**2+(z-fz)**2 < 5*r*r:
                    base = mix(base, scale(skin,.57), amount*exp(-((x-fx)**2+(z-fz)**2)/(r*r))*cheek)
        return base

    actor.mesh('01 Head, neck and external ear anatomy', head, faces, skin_color,
               lambda p: band(p.z, 1.458, .049, 'Chest', 'Head'),
               roughness=lambda p,i: .62 - .14 * exp(-((p.z-mouth.z)/.015)**2- (p.x/.031)**2)*smooth(.08,.12,-p.y))

    eye_surface = eyes(actor, points, xform)
    for sign, side in ((-1,'r'),(1,'l')):
        if actor.spec['style'] == 'courier':
            upper_lid_border(actor, bvh, eye_surface, xform(joint(side+'-eye')), skin_color)
            brows(actor, bvh, eyelid, sign)
            continue
        group = groups['helper-' + side + '-eyelashes-2']
        selection, triangles = subset(group)
        lash_color = tone('433334') if actor.spec['style']=='studio' else tone('54403B')
        def lash_gradient(p, i):
            t = (abs(p.x)-eyelid.x)/.019
            rim = eyelid.z+.0015+.0050*(1-t*t)
            return mix(skin_color(p,i),lash_color,.38+.52*exp(-((p.z-rim)/.0032)**2))
        lash = actor.mesh('03 Upper lash line ' + side, [transformed[i] for i in selection],
                          triangles, lash_gradient, 'Head', roughness=.68)
        if sum(f.normal.y for f in lash.data.polygons)>0:
            lash.data.flip_normals()
        brows(actor, bvh, eyelid, sign)

    if actor.spec.get('frames'):
        eyewear(actor, bvh, eyelid)
    if actor.spec['style'] in ('studio','track'):
        for sign in (-1,1):
            hits = [p for p in head if sign*p.x>.074 and -.05<p.y<.015 and 1.57<p.z<1.60]
            if hits:
                earlobe = min(hits,key=lambda v:v.z)
                actor.ball('Small enamel earring stud', earlobe+Vector((sign*.0008,-.0015,.0014)),
                           (.0025,.0024,.0025), tone('B3A17C' if actor.spec['style']=='studio' else 'BDD1CA'),
                           'Head', sides=12, rows=8, roughness=.34, metallic=.46)
    scalp(actor, bvh, max(v.z for v in head))
    hands(actor, points, groups['body'], joint, skin)
    return eyelid.z


def eyes(actor, points, xform):
    verts, groups = obj_data('high-poly.obj')
    fit = []
    bind = (SOURCES / 'high-poly.mhclo').read_text().split('verts 0\n')[1]
    scale_ids = ((5399,11998,1.6482),(791,881,2.7213),(962,5320,2.2795))
    factors = [abs(points[a][i]-points[b][i])/reference for i,(a,b,reference) in enumerate(scale_ids)]
    for line in bind.splitlines():
        s = line.split()
        if not s:
            continue
        a,b,c = map(int,s[:3])
        wa,wb,wc,x,y,z = map(float,s[3:])
        fit.append(points[a]*wa + points[b]*wb + points[c]*wc + Vector((x*factors[0],y*factors[1],z*factors[2])))
    if len(fit) != len(verts):
        raise ValueError('Eye proxy mapping does not match vertex count')
    iris = tone(actor.spec['iris'])
    dark = tone('32221D')
    sclera = tone('DDD6CA')
    def pigment(v, i):
        a = verts[i]
        dx, dy = a.x- (.282 if a.x>0 else -.282), a.y-15.744
        t = atan2(dy,dx)
        r = sqrt(dx*dx+dy*dy)
        if a.z < 1.414 or r > .079:
            return mix(sclera, tone('A4817B'), smooth(.073,.151,r)*.54)
        fibers = sin(t*22 + r*93)*.15 + sin(t*37-r*114)*.09 + sin(t*13)*.13
        p = mix(dark, iris, smooth(.020,.047,r) * (1-.70*smooth(.060,.077,r)))
        p = scale(p, 1+fibers)
        p = mix(tone('140E0E'), p, smooth(.022,.035,r))
        return mix(p, sclera, smooth(.066,.080,r))
    def roughness(v,i):
        return .19 if verts[i].z > 1.426 else .28
    surfaces = [xform(v) for v in fit]
    actor.orient(actor.mesh('02 Fitted corneas, iris striations and pupils', surfaces,
                            groups['mesh'], pigment, 'Head', roughness=roughness))
    return BVHTree.FromPolygons(surfaces, groups['mesh'])


def upper_lid_border(actor, skin_surface, eyes_surface, eye, skin_color):
    """Paint a tapered upper-lid border against the visible eyeball aperture."""
    forward = Vector((0, 1, 0))
    def ray(surface, x, z):
        return surface.ray_cast(Vector((x,-.36,z)), forward, .34)[0]

    def eye_visible(x, z):
        iris = ray(eyes_surface,x,z)
        if iris is None:
            return False
        skin = ray(skin_surface,x,z)
        return skin is None or iris.y < skin.y-.0001

    samples = []
    for col in range(51):
        x = eye.x + (col-25)*.00065
        previous_z = eye.z + .014
        for row in range(1,29):
            z = eye.z+.014-row*.001
            if eye_visible(x,z):
                shallow, high = z, previous_z
                for _ in range(6):
                    mid = (shallow+high)*.5
                    if eye_visible(x,mid):
                        shallow = mid
                    else:
                        high = mid
                samples.append((x,high))
                break
            previous_z = z

    vertices = []
    for col, (x, z) in enumerate(samples):
        envelope = sin(pi*(col+.5)/len(samples))**.63
        start = z+.00009
        for value in (.01,.24,.57,1.0):
            height = start + value*(.00028+.00112*envelope)
            hit = ray(skin_surface,x,height)
            if hit is None:
                raise ValueError('Upper eyelid border could not be fitted to its surface')
            vertices.append(hit+Vector((0,-.00023,0)))
    faces = [(i,i+4,i+5,i+1) for i in range(len(vertices)-4) if (i+1)%4]
    pigment = tone('785247')
    def color(point,i):
        taper = sin(pi*(i//4+.5)/len(samples))**.5
        return mix(skin_color(point,i),pigment,(.66,.56,.28,.05)[i%4]*taper)
    border = actor.mesh('03 Tapered upper eyelid border',vertices,faces,color,'Head',roughness=.66)
    if border.data.polygons[len(faces)//2].normal.y>0:
        border.data.flip_normals()


def face_point(bvh, x, height, offset=.0010):
    hit, normal, *_ = bvh.ray_cast(Vector((x,-.36,height)),Vector((0,1,0)),.54)
    return hit+Vector((0,-offset,0)) if hit else Vector((x,-.10,height))


def brows(actor, bvh, eye, sign):
    rng = Random(actor.spec['seed']+sign*17)
    hair = tone(actor.spec['brow'])
    thick = actor.spec['brow_width']
    skin = tone(actor.spec['skin'])
    def point(t, w, offset):
        x = sign * (eye.x + (t-.42)* .054)
        z = eye.z + .021 + .0064*sin(pi*t) - .0068*t + (w-.5)*thick*sin(pi*t)**.54
        return face_point(bvh,x,z,offset)
    verts = [point(i/27,w,.00055) for i in range(28) for w in (.02,.23,.54,.8,.98)]
    faces = [(r+1,r+6,r+5,r) for r in range(len(verts)-5) if r%5 != 4]
    if sign>0:
        faces = [s[::-1] for s in faces]
    brow = actor.mesh('04 Layered brow ' + str(sign), verts, faces,
               lambda p,i: mix(skin, hair, (.27,.77,.91,.72,.29)[i%5] * sin(pi*(i//5+.4)/28)**.36), 'Head', roughness=.83)
    if brow.data.polygons[len(faces)//2].normal.y>0:
        brow.data.flip_normals()
    for i in range(39):
        t = .037+i*.0234
        tilt = rng.uniform(.025,.067)*(1+t*.7)
        strand = [point(min(.999,t+tilt*k/3),.10+.81*k/3,.0007+ .00024*sin(pi*k/3)) for k in range(4)]
        actor.cord('Brow fiber', strand, rng.uniform(.00013,.00029), scale(hair,rng.uniform(.98,1.36)),
                   'Head', sides=4, resolution=1, taper=True, roughness=.63)


def eyewear(actor,bvh,eye):
    frame = tone('372824')
    bronze = tone('A77B58')
    rings = []
    for s in (-1,1):
        path = []
        for i in range(49):
            a = 2*pi*i/48
            x = s*(eye.x+.001+.029*cos(a))
            z = eye.z+.003+ .0195*sin(a)*(.93+.07*cos(a))
            depth = -.133+ .022*(abs(x)/.075)**2
            path.append((x,depth,z))
        actor.cord('Tortoiseshell glasses, rolled rim',path,.00155,
                   actor.smooth_paint(frame,.35,105),'Head',sides=8,resolution=1,roughness=.25)
        h = path[0]
        actor.cord('Glasses temple arm',[h,(s*.079,-.083,h[2]),(s*.081,-.052,h[2]+.001),(s*.084,-.018,h[2]-.006)],
                   .0017,frame,'Head',roughness=.33)
        actor.ball('Eyewear hinge', (s*(abs(h[0])+.002),h[1]+.002,h[2]),(.0021,.0032,.0014),bronze,'Head',sides=10,rows=6,metallic=.54)
        rings.append(path[24])
    actor.cord('Glasses bridge',[rings[0],(-.009,-.135,eye.z+.010),(.009,-.135,eye.z+.010),rings[1]],
               .00125,frame,'Head',roughness=.28)


def scalp(actor,bvh,top):
    style = actor.spec['style']
    hair = tone(actor.spec['hair'])
    crown = Vector((-.002,-.009,top-.109))
    cap_width = 144
    cap_rings = 28
    def cap_point(t,phi):
        # One hairline, governed by brow, temple, ear, and nape anchors.
        frontness = (1+cos(phi))*.5
        angle = abs(atan2(sin(phi),cos(phi)))
        sideburn = exp(-((angle-.94)/.12)**2)
        above_ear = exp(-((angle-1.50)/.33)**2)
        edge = 2.00 - .90*frontness**2.20 + .16*sideburn - .46*above_ear
        if style == 'studio':
            edge += .07+.24*sin(phi-.2)*frontness
        elif style == 'track':
            edge += .02+.16*sin(phi+.32)*frontness
        elif style == 'field':
            edge -= .045
        twist = (-1.38 if style in ('courier','studio') else .71)*(1-t)*sin(t*pi*.82)
        yaw = phi + twist
        wave = (.014*sin(phi*8-.9)+.009*sin(phi*17)) * smooth(.72,1,t)
        a = .016+t*(edge+wave)
        d = Vector((sin(yaw)*sin(a),-cos(yaw)*sin(a),cos(a)))
        hit,*_ = bvh.ray_cast(crown+d*.42,-d,.43)
        if hit is None:
            hit = crown+ d*.096
        lock = .5+.5*sin(13*phi+sin(t*4.8+phi*2)*1.85)
        strand = .5+.5*sin(61*phi+3.7*sin(t*3.4+phi*2))
        ridge = sin(pi*t*.92)**.60
        edge_fade = 1-smooth(.86,1.02,t)
        quiff = (.019 if style in ('courier','field') else .011)*exp(-((t-.57)/.26)**2)*frontness**2*(.66+.34*sin(yaw+.63))
        depth = .0012 + edge_fade*(.004+.006*ridge + (quiff + lock*.0026)*ridge) + strand*.00078*ridge
        if style == 'field':
            depth += edge_fade*.003*cos(25*phi + 6*sin(t*6.1))**4
        return hit+d*depth, depth, lock, strand

    def surface(i, j, phi):
        return cap_point(i/(cap_rings-1),phi)[0]

    def paint(p,i):
        t,j = divmod(i,cap_width)
        _, d, lock, strand = cap_point(t/(cap_rings-1),j*2*pi/cap_width)
        edge = smooth(.965,1,t/(cap_rings-1))
        return mix(scale(hair,.52+ lock*.42+strand*.39+3*d),tone(actor.spec['skin']),edge*.07)

    obj = actor.radial('05 Sculpted scalp with combed wave and hairline',cap_width,cap_rings,
                       surface,paint,'Head',caps=False,roughness=.67 if style=='courier' else .49)
    # This is an open scalp shell. Ensure its face winding is outward.
    if obj.data.polygons[len(obj.data.polygons)//2+17].normal.dot(obj.data.polygons[len(obj.data.polygons)//2+17].center-crown)<0:
        obj.data.flip_normals()
    rng = Random(actor.spec['seed']*979)
    for i in range(60):
        phi = i*2*pi/60+rng.uniform(-.03,.03)
        start = rng.uniform(.15,.39)
        end = rng.uniform(.86,.999)
        path = []
        for j in range(13):
            t = start+(end-start)*j/12
            hit = cap_point(t,phi+.019*sin(t*3+i))[0]
            path.append(hit+(hit-crown).normalized()*rng.uniform(.00027,.00061))
        actor.cord('Hair guide sweep',path,rng.uniform(.00016,.00039),scale(hair,rng.uniform(.71,1.56)),
                   'Head',sides=4,resolution=1,taper=True,roughness=.72 if style=='courier' else .53)

    if style == 'studio':
        # Layered, sculpted lob with an unobstructed face and no cloth intersections at rest.
        for side in (-1,1):
            for j in range(11):
                phi = side*(1.32+j*.151)
                root = cap_point(.85,phi)[0]
                end = Vector((side*(.076+ .023*cos(j*.23)),.070+.054*sin(j*.25),1.442+.012*cos(j*.49)))
                path = [root, root.lerp(end,.37)+Vector((side*.014,.006,.004)),
                        root.lerp(end,.75)+Vector((side*.012,.011,0)),end]
                actor.cord('Sculpted layered lob lock',path,lambda t:.0118*(1-.45*t),scale(hair,.72+.043*j),
                           'Head',sides=8,resolution=4,taper=True,oval=.61,roughness=.42)
    elif style == 'track':
        tie = cap_point(.73,pi)[0]
        actor.ball('Ponytail hair elastic',tie+Vector((0,.011,-.002)),(.021,.019,.020),tone('365D58'),'Head',sides=18,rows=9,roughness=.72)
        for j in range(14):
            a = j*2*pi/14
            start = tie+Vector((.014*sin(a), .020,.014*cos(a)))
            end = Vector((.028+.009*cos(a),.118+.012*sin(a),1.409+.008*cos(a)))
            path = [start, start.lerp(end,.30)+Vector((.003+.008*sin(a),.038,.018)),
                    start.lerp(end,.59)+Vector((.013,.051+.015*cos(a),.007)),end]
            actor.cord('Brushed high ponytail',path,lambda t:.013*(1-.55*t),scale(hair,.77+.05*(j%7)),
                       'Head',sides=8,resolution=5,taper=True,oval=.9,roughness=.38)


def hands(actor, points, body_faces, joint, skin):
    for sign, side in ((-1,'L'),(1,'R')):
        # Source OBJ left is on positive X. Preserve topology including the nails.
        key = 'l' if sign>0 else 'r'
        start = joint(key+'-hand')
        tips = [joint(f'{key}-finger-{i}-1') for i in range(2,6)]
        down = (centroid(tips)-start).normalized()
        thumb = (joint(key+'-finger-1-2')-centroid(tips)).normalized()
        thumb = (thumb-down*thumb.dot(down)).normalized()
        broad = down.cross(thumb).normalized()
        wrist = Vector((sign*.220,-.026,.889))
        down_to = Vector((sign*.05,-.13,-1)).normalized()
        thumb_to = Vector((sign*-.24,-1,.08))
        thumb_to = (thumb_to-down_to*thumb_to.dot(down_to)).normalized()
        broad_to = down_to.cross(thumb_to)
        scale_m = .111 if actor.spec['style'] in ('courier','field') else .115
        def fit(v):
            relative = v-start
            return wrist + scale_m*(down_to*relative.dot(down) + thumb_to*relative.dot(thumb) + broad_to*relative.dot(broad))
        faces = [f for f in body_faces if all(points[i].x*sign > abs(start.x)-.48 and (points[i]-start).dot(down)>-.18 for i in f)]
        ids, surface = subset(faces)
        # Toenails are outside this subset. Fingertip pigment, knuckles and palm creases
        # are anchored to the actual fitting points for each individual.
        nails = [joint(f'{key}-finger-{d}-4') for d in range(1,6)]
        def detail(v,i):
            src = points[ids[i]]
            knuck = max(exp(-((src-p).length/.105)**2) for p in tips)
            paleness = smooth(-.01,.19,(src-start).dot(broad)*sign)
            base = mix(scale(skin,1+.09*noise_vector(src*48)[0]),tone('DBA994'),.18*paleness+.13*knuck)
            nail = max(exp(-((src-p).length/.094)**2) for p in nails)
            return mix(base,tone('D4A499'),.24*nail*(1-.6*paleness))
        hand_vertices = [fit(points[i]) for i in ids]
        actor.mesh('06 Finger and palm anatomy ' + side, hand_vertices, surface, detail,'Elbow.'+side,roughness=.59)
        hand_bvh = BVHTree.FromPolygons(hand_vertices,surface)
        dorsal = -sign*broad_to
        for d, tip in enumerate(nails,1):
            end = fit(tip)
            bend = fit(joint(f'{key}-finger-{d}-3'))
            direction = (end-bend).normalized()
            across = direction.cross(dorsal).normalized()
            center = end.lerp(bend, .23)
            distance = min(.0102, (end-bend).length*.52)
            radius = (.0061 if d<5 else .00435) * (1 if d!=1 else 1.21)
            def locate(a,b):
                start_point = center+across*a+direction*b+dorsal*.020
                hit, normal, *_ = hand_bvh.ray_cast(start_point,-dorsal,.024)
                return hit + normal*.00045 if hit else None
            point = locate(0,0)
            ring = [locate(radius*sin(t*2*pi/18), distance*cos(t*2*pi/18)) for t in range(18)]
            if point is None or any(v is None for v in ring):
                continue
            faces = [(0,1+j,1+(j+1)%len(ring)) for j in range(len(ring))]
            base = mix(skin,tone('DCAE9F'),.56)
            obj = actor.mesh('Nail plate', [point]+ring, faces,
                             lambda p,i: mix(base,tone('DFBFAD'),.30*smooth(.22,1,(p-center).dot(direction)/distance)),
                             'Elbow.'+side, roughness=.40)
            if obj.data.polygons[0].normal.dot(dorsal)<0:
                obj.data.flip_normals()
