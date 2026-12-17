"""Survey-constrained planting plan for Liren Lake. Run with CPython, Shapely 2 and Pillow.
Map data © OpenStreetMap contributors, ODbL 1.0. Never writes to Survey or Site.
"""
from pathlib import Path
import json
import math
import random
import re
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
GAME = ROOT / 'FeicuiCampus'
LOG = GAME / 'Logs/Littoral'
WORLD = GAME / 'Assets/FeicuiCampus/Scripts/World'
ASSETS = GAME / 'Assets/FeicuiCampus/Resources/Rebuild/Littoral'
sys.path.insert(0, str(GAME / 'Logs/Survey/packages'))
sys.path.insert(0, str(HERE.parent / 'Site'))
from shapely import LineString, Polygon, Point, box, union_all
from shapely.affinity import rotate, scale
from shapely.geometry.polygon import orient
from fit_site import xyz

# Art-directed focal points snapped to a bank. Width in metres along the shore.
# The last three fields control tuft density, floating crowns and emergent lotus.
BEDS = [
    ('WestInlet',    -96, 183, 13, .95, 1, 0),
    ('IslandReach', -105, 135, 17, .66, 4, 0),
    ('IslandTip',    -70, 131,  9, 1.0, 1, 0),
    ('EastWindow',    -4,  75, 14, .51, 3, 0),
    ('WillowBend',   -66,  62, 18, .85, 2, 0),
    ('EgretNorth',   -16,  18, 10, .60, 1, 0),
    ('EgretSouth',   -56, -34, 15, .86, 2, 0),
    ('LibraryCove',  -89, -83, 18, .72, 3, 2),
    ('GardenBend',   -28, -96, 14, .75, 1, 0),
    ('WestMarsh',    -74,-190, 21, 1.0, 2, 2),
    ('PierGarden',   -56,-241, 20, .88, 5, 3),
    ('EastReeds',     47,-207, 15, 1.1, 0, 0),
    ('EastLotus',     70,-252, 17, .73, 3, 3),
    ('SouthReach',   -32,-300, 16, .75, 2, 1),
    ('LastPool',      19,-366, 18, .86, 4, 1),
]


def numbers(text):
    return [float(n) for n in re.findall(r'-?\d*\.?\d+', text)]


def vectors(text):
    return [tuple(numbers(v)) for v in re.findall(r'new Vector2\(([^)]+)\)', text)]


def survey():
    features = json.loads((HERE.parent/'Site/osm_feicui_reference.geojson').read_text('utf8'))['features']
    groups = {}
    for feat in features:
        geom, tags = feat['geometry'], feat['properties']
        pts = geom['coordinates']
        if geom['type'] == 'Polygon':
            shape = Polygon(list(map(xyz, pts[0]))).buffer(0)
        elif geom['type'] == 'LineString':
            shape = LineString(list(map(xyz, pts)))
        else:
            continue
        groups.setdefault(tags['kind'], {})[tags['osm']] = shape
    outer = orient(groups['lake']['way/87494667'], sign=-1).exterior
    island = orient(groups['island']['way/89416274'], sign=1).exterior
    lake = Polygon(outer, [island])
    cs = (WORLD/'CampusOsmShoreline.cs').read_text('utf8')
    def ring(name):
        points = vectors(cs.split(f' {name} =', 1)[1].split('};', 1)[0])
        return LineString(points + points[:1])
    assert outer.hausdorff_distance(ring('Outer')) < .001
    assert island.hausdorff_distance(ring('Island')) < .001
    runtime = Polygon(ring('Outer'), [ring('Island')])
    layout = (WORLD/'CampusLayout.cs').read_text('utf8')
    def value(name):
        return float(re.search(rf'\b{name} = (-?[\d.]+)f', layout)[1])
    level = value('WaterHeight')
    routes = {True: [], False: [ring('Promenade').buffer(1.65)]}
    for width, paved, path in re.findall(r'new CampusRoute\(([.\d]+)f, (true|false), (.*?)\), //', cs):
        drive = paved == 'true'
        routes[drive].append(LineString(vectors(path)).buffer(float(width)*.5 + (1.95 if drive else 0)))
    assert sum(map(len, routes.values())) == cs.count('new CampusRoute(') + 1
    structures = list(groups['building'].values())
    for data in re.findall(r'new CampusBuilding\("[^"]+", "[^"]+", "[^"]+", (.*?), CampusBuildingKind', layout):
        x, y, w, d, h, yaw = numbers(data)
        structures.append(rotate(box(x-w/2, y-d/2, x+w/2, y+d/2), -yaw))
    egret = LineString([(value(k), value('BridgeZ')) for k in ('BridgeWestX','BridgeEastX')])
    bridges = [egret.buffer(2.1)] + [v.buffer(2.2) for v in groups['bridge'].values()]
    spans = (WORLD/'CampusPrecincts.cs').read_text('utf8').split('[] Decks =', 1)[1].split('};', 1)[0]
    for line in spans.splitlines():
        if '(new(' in line:
            x, y, u, v, w = numbers(line)
            bridges.append(LineString([(x, y), (u, v)]).buffer(w/2))
    assert len(bridges) == 4 + len(groups['bridge'])
    # Enclose even the discarded / shrunken ellipses with the full original swan pockets.
    birds = (WORLD/'CampusSwans.cs').read_text('utf8')
    lo, south, hi, north = runtime.bounds
    w, h = hi-lo, north-south
    flock = []
    for pocket in re.findall(r'new Vector4\(([^)]+)\)', birds):
        x, y, a, b = numbers(pocket)
        disk = Point(lo+x*w, south+y*h).buffer(1.001, quad_segs=48)
        flock.append(scale(disk, min(13.5,a*w), min(15,b*h)))
    assert len(flock) == 6 and '13.5f' in birds and '15f' in birds
    px, py, _ = numbers(layout.split('PavilionView = CampusSitePlan.At(')[1].split(')')[0])
    masks = {
        'walk': union_all(routes[False]), 'road': union_all(routes[True]),
        'crossings': union_all(bridges), 'buildings': union_all(structures),
        'plaza_lookout': union_all([*groups['plaza'].values(), box(-56,218,20,278),
                                     box(px-5,py-3.5,px+8,py+3.5)]),
        'swans': union_all(flock),
    }
    return lake, runtime, masks, level


MARGINS = dict(walk=1.5, road=2., crossings=6., buildings=2., plaza_lookout=3., swans=3.)


def planting(lake, masks):
    # Root positions and reserved radii are sampled in metres, with a separate
    # exclusion for each crown. No scattering or collision queries at runtime.
    beds = []
    for idx, (name, east, north, length, rush, lilies, lotus) in enumerate(BEDS):
        rng = random.Random(31177 + idx*409)
        edge = lake.interiors[0] if name == 'IslandTip' else lake.exterior
        along = edge.project(Point(east, north))
        plants = []
        def offer(kind, t, offset, size, radius):
            s = (along+t) % edge.length
            a = edge.interpolate((s-.5) % edge.length)
            b = edge.interpolate((s+.5) % edge.length)
            p = edge.interpolate(s)
            yaw = math.atan2(b.y-a.y, b.x-a.x)
            x = p.x + offset*math.sin(yaw)
            y = p.y - offset*math.cos(yaw)
            pos = Point(x, y)
            if not lake.contains(pos) or not radius+.11 < lake.boundary.distance(pos) < 2.94-radius:
                return False
            if any(zone.distance(pos) < MARGINS[k]+radius for k, zone in masks.items()):
                return False
            for other in plants:
                distance = math.hypot(x-other['x'], y-other['y'])
                spacing = .54 if kind == other['kind'] == 'rush' else .91
                if distance < spacing*(radius+other['radius']):
                    return False
            plants.append(dict(kind=kind, x=x, y=y, size=size, radius=radius,
                               yaw=yaw, seed=rng.randrange(100000000)))
            return True
        # Vary density and height together. Leave full-depth breaks between runs.
        count = 3 if length < 14 else 4
        for j in range(count):
            center = ((j+.5)/count-.5)*length + rng.uniform(-.55,.55)
            width = length/count*rng.uniform(.25,.50)
            vigor = rng.uniform(.66,1.04)*min(1.06, .62+.46*rush)
            for i in range(round(width*9*rush)):
                t = rng.uniform(-1,1)
                height = vigor*(1-t*t*.38)*rng.uniform(.66,1.02)
                offer('rush', center+width*t, rng.uniform(.59,1.16), height, .45*height+.055)
        # Rafts expand out from a shared centre. More than one radial size prevents tiling.
        for kind, total in [('lotus',lotus),('lily',lilies)]:
            for j in range(total):
                for attempt in range(12):
                    center = (j+rng.uniform(.18,.82))/total*length - length*.5
                    depth = rng.uniform(1.43,2.03) if kind == 'lotus' else rng.uniform(1.1,2.32)
                    if offer(kind, center, depth, rng.uniform(.87,1.16), .57 if kind=='lotus' else .40):
                        break
        assert len(plants) >= 3, name
        beds.append(dict(name=name, plants=plants))
    return beds


if __name__ == '__main__':
    LOG.mkdir(parents=True,exist_ok=True)
    lake, runtime, masks, level = survey()
    beds = planting(lake, masks)
    for b in beds:
        print(b['name'], *(sum(p['kind']==k for p in b['plants']) for k in ('rush','lily','lotus')))
    data = dict(beds=beds, level=level, shore=list(lake.exterior.coords), island=list(lake.interiors[0].coords))
    (LOG/'plants.json').write_text(json.dumps(data,indent=1),'utf8')
