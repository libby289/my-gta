"""Sculpted plants for the lake banks and campus plazas, in metres with base at Z=0."""
import math
import random

from nature_mesh import Sculpture, TAU, UP, jointed_tube, radial, vec


def bark(mesh, path, radii, lod, thickness=1, whitewash=False):
    jointed_tube(mesh, path, [r*thickness for r in radii], (9,7,5)[lod], (2,1,1)[lod],
                 bark=True, fluting=(.102,.070,.04)[lod], whitewash=whitewash)


def fine_bark(mesh, path, radii, thickness=1):
    jointed_tube(mesh, path, [r*thickness for r in radii], 5, 1, bark=True, fluting=.028)


def make_roots(mesh, rng, trunk, diameter, lod):
    if lod > 0:
        return
    for i in range(6):
        heading = radial(TAU*(i+.38*rng.random())/6)
        reach = diameter*rng.uniform(.86,1.37)
        path = [trunk+UP*diameter*.64, heading*reach*.30 + UP*diameter*.19,
                heading*reach*.72, heading*reach-UP*.082]
        bark(mesh, path, (.21*diameter,.20*diameter,.083*diameter,.010), lod)


def drop_spray(mesh, center, angle, length, width, tile, lod, slope=.08):
    bearing = radial(angle)
    stem = (-UP + slope*bearing).normalized()
    across = radial(angle+math.pi/2)
    mesh.card(center, across, stem, width, length, tile, .067*length, (3,2,1)[lod])


def willow(seed, lod):
    rng = random.Random(seed)
    mesh = Sculpture()
    lean = vec(rng.uniform(.54,1.02),rng.uniform(-.44,.39),0)
    height = rng.uniform(7.40,7.98)
    def center(z):
        return lean*(z/height)**1.37 + UP*z
    trunk = [vec(0,0,-.035),center(.36),center(.76),center(1.65),center(2.65),center(3.64),
             center(4.69)+vec(-.13,.08,0),center(5.76)+vec(-.25,.07,0),center(6.72)+vec(-.26,.09,0)]
    bark(mesh,trunk,(.42,.335,.29,.23,.183,.13,.093,.048,.015),lod)
    make_roots(mesh, random.Random(seed+3), trunk[1], .83, lod)
    base_angle = rng.uniform(-.7,.7)
    for limb in range(10):
        angle = limb*2.39996+base_angle+rng.uniform(-.19,.28)
        ray, tangent = radial(angle), radial(angle+math.pi/2)
        rise = (limb+.3*rng.random())/10
        attachment = 2.72+2.54*rise
        crest = height*(.75+.20*rise)+rng.uniform(-.60,.55)
        reach = rng.uniform(2.20,3.90)*(1-.45*rise)
        sweep = rng.uniform(-.48,.56)
        middle = center(attachment+1.08) + ray*reach*.38 + tangent*sweep
        shoulder = center(crest-.25) + ray*reach*.67 + tangent*sweep*.6
        tip = center(crest-.41) + ray*reach + tangent*sweep*.83
        base = center(attachment) + ray*.053
        thickness = (1-.64*rise)*rng.uniform(.83,1.2)
        bark(mesh,[base,middle,shoulder,tip],(.208,.118,.050,.0065),lod,thickness)
        for branch in range(5):
            t = .28 + .166*branch
            rng_b = random.Random(seed*29+limb*251+branch*31)
            attach = middle.lerp(tip,t) + UP*(.53*math.sin(math.pi*t))
            tilt = (1 if branch%2 else -1) * rng_b.uniform(.26,.82)
            direction = radial(angle+tilt)
            flare = rng_b.uniform(.61,1.17)*(1-.33*rise)
            top = attach + direction*flare + UP*rng_b.uniform(.26,.77)
            terminal = top + direction*rng_b.uniform(.22,.53) - UP*rng_b.uniform(.08,.32)
            if lod == 0 or (lod == 1 and branch % 2 == 0):
                fine_bark(mesh,[attach-UP*.10,top.lerp(attach,.43),top,terminal],(.067,.041,.014,.004),thickness)
            for stride in range((4,2,1)[lod]):
                across = radial(angle + math.pi/2)
                dangle = top.lerp(terminal, stride/max(1,(4,2,1)[lod]-1))
                dangle += across*rng_b.uniform(-.49,.49) + direction*rng_b.uniform(-.28,.33)
                dangle.z += rng_b.uniform(-.34,.43)
                length = rng_b.uniform(1.54,3.73) * (1+.14*(1-rise))
                length = min(length, dangle.z-.43)
                width = (.82,1.23,1.66)[lod]*rng_b.uniform(.8,1.23)
                tile = rng_b.choices((2,3,4,5),(1.2,3,2,1))[0]
                drop_spray(mesh, dangle - UP*length*.40, angle+tilt+.47*rng_b.random(), length,width,tile,lod, .17)
                drop_spray(mesh,dangle - UP*length*.36 + direction*.20,angle+tilt+1.35,length*.90,width*.92,tile,lod,.22)
            if branch in (1,3,4):
                inner = attach.lerp(top,.55) + UP*.23
                drop_spray(mesh,inner - UP*.34,angle+1.2,.97,1.27,4 if rise > .5 else 3,lod,.48)
    return mesh, height


def foliage_card(mesh, center, angle, elev, width, length, tile, lod):
    direction = radial(angle)
    axis = (direction*math.sin(elev) + UP*math.cos(elev)).normalized()
    across = radial(angle+math.pi/2)
    mesh.card(center, across, axis, width, length, tile, (.15,.10,.04)[lod]*length, (2,2,1)[lod])


def broadleaf(seed, lod):
    rng = random.Random(seed)
    mesh = Sculpture()
    height = rng.uniform(7.65,8.28)
    lean = vec(rng.uniform(-.42,.55), rng.uniform(-.25,.31), 0)
    def center(z):
        return lean*(z/height) + UP*z
    trunk = [vec(0,0,-.028),center(.32),center(.78),center(1.94),center(3.30),center(4.34),
             center(5.41)+vec(.13,-.17,0),center(6.74)+vec(.23,-.17,0)]
    bark(mesh,trunk,(.335,.265,.23,.184,.152,.112,.071,.013),lod,whitewash=seed%2==0)
    make_roots(mesh,random.Random(seed+17),trunk[1],.68,lod)
    angle_seed = rng.uniform(0,TAU)
    for b in range(13):
        rotation = b*2.39996 + angle_seed+rng.uniform(-.37,.37)
        ray = radial(rotation)
        offset = rng.uniform(1.65,2.85)*(1-.52*b/13)
        floor = height*(.31+.31*b/13)+rng.uniform(-.45,.30)
        crown = height*(.66+.18*b/13)+rng.uniform(-.43,.52)
        fork = center(floor) + ray*.08
        middle = center((floor+crown)*.49) + ray*offset*.51 + radial(rotation+math.pi/2)*rng.uniform(-.40,.40)
        terminal = center(crown) + ray*offset
        if lod < 2 or b%2==0:
            bark(mesh,[fork,middle,terminal],(.151,.083,.012),lod,1-.51*b/13)
        for c in range(4):
            layer = random.Random(seed*113+b*43+c*13)
            orientation = rotation + layer.uniform(-1.13,1.13)
            grow = radial(orientation)
            mount = middle.lerp(terminal, .28+.22*c)
            subcrown = mount + grow*layer.uniform(.43,1.07) + UP*layer.uniform(.56,1.20)
            if lod == 0:
                fine_bark(mesh,[mount,mount.lerp(subcrown,.54)-UP*.11,subcrown],(.044,.023,.004))
            for leaves in range((11,4,2)[lod]):
                bearing = leaves*2.39996 + layer.random()*math.pi*.54
                push = radial(bearing)
                ring = layer.uniform(.23,.94)
                top = subcrown + push * ring + UP * layer.uniform(-.43,.58)
                leaf_size = (1.22,1.54,1.93)[lod]*layer.uniform(.73,1.31)
                tile = layer.choices((6,7,8,9), (3,7,6,3) if top.z > height*.81 else (5,7,3,1))[0]
                foliage_card(mesh, top, bearing+layer.uniform(-.4,.4), layer.uniform(.18,1.43),
                             leaf_size * layer.uniform(.91,1.21), leaf_size, tile, lod)
    return mesh, height


def shrub(seed, lod):
    rng = random.Random(seed)
    mesh = Sculpture()
    for i in range((46,18,6)[lod]):
        angle = i*2.39996 + rng.uniform(-.5,.5)
        ring = math.sqrt((i+.4)/(46,18,6)[lod])
        wobble = rng.uniform(.87,1.12)
        point = radial(angle)*ring*.57*wobble + UP*(.165 + .48 * (1-ring**2))
        size = rng.uniform(.52,.72) * (1,1.18,1.4)[lod]
        tile = rng.choice((10,11,11,12))
        foliage_card(mesh,point,angle,.68+ring*.32,size,size*.97,tile,lod)
    for angle in (0,2.1,4.2):
        fine_bark(mesh,[vec(0,0,-.01),radial(angle)*.17+UP*.18,radial(angle)*.31+UP*.35],(.039,.023,.004))
    return mesh, .89


def reed(seed,lod):
    rng = random.Random(seed)
    mesh = Sculpture()
    for i in range((14,8,4)[lod]):
        angle = i*2.39996
        bearing = radial(angle)
        height = rng.uniform(.83,1.45)
        point = bearing*rng.uniform(.027,.48) + UP*height*.49
        foliage_card(mesh,point,angle,rng.uniform(.04,.24),rng.uniform(.52,.85),height,13,lod)
    return mesh, 1.35


VEGETATION = (("WillowA", willow, 3201), ("WillowB", willow, 1062),
              ("BroadleafA", broadleaf, 4210), ("BroadleafB", broadleaf, 4129),
              ("Shrub", shrub, 6111), ("Reed", reed, 4173))
