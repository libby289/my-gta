"""Offline Jade Lake mesh and planting layout, in metres east/north. No shared outputs.
Survey geometry © OpenStreetMap contributors, ODbL 1.0.
"""
import json
import math
import random
import sys
from pathlib import Path

from shore import HERE, GAME, SURVEY, features, outline
from shapely import (Point, Polygon, LineString, box, union_all, get_parts, prepare,
                     constrained_delaunay_triangles, set_precision)
from shapely.affinity import rotate
from shapely.geometry.polygon import orient
from shapely.ops import substring

# The two separate pedestrian bridges have shared endpoints with the land paths.
BRIDGES = (330070947, 835974847)
TRAILS = (330070948,835974846,1461533289,1461533290,541676137,541676138,541676139,541676140)
PLAZAS = (1461533288,1537049801)
RESERVED = (1461533285,1461533292,1516079416,1525687615,1537049788,1537049790,1537049791,1537049799)
HALF_DECK = 1.64
TILE = 132
WATER = -.58


def shapeparts(geom):
    return [g for g in get_parts(geom) if g.geom_type == 'Polygon' and g.area > 1.e-6]


def triangles(geom):
    for shape in shapeparts(geom):
        for tri in constrained_delaunay_triangles(shape).geoms:
            yield list(orient(tri,1).exterior.coords)[:3]


def zone(el):
    return union_all([Polygon(p) for s,p in el.poly if s==1]).difference(
           union_all([Polygon(p) for s,p in el.poly if s==-1]))


def read_site():
    els = features()
    shape = outline(els)
    assert json.loads(json.dumps(shape)) == json.loads((HERE/'shore.json').read_text('utf8'))
    water = Polygon(shape['outer'], [shape['island']])
    park = zone(els['relation',20701240])
    campus = zone(els['relation',20701543])
    way = lambda k: els['way',k]
    line = lambda k: LineString(way(k).lines[0])
    for k in TRAILS + BRIDGES:
        assert way(k).tags['highway']=='footway' and line(k).difference(park).length < .001
        assert (way(k).tags.get('bridge') == 'yes') == (k in BRIDGES)
    district = []
    blocks = json.loads((SURVEY/'district.json').read_text('utf8'))['blocks']
    for _,x,z,w,d,a,_ in blocks:
        if x > -125: continue
        # Include the roof's 22 cm overhang on each side.
        b = box(x-w*.5-.22,z-d*.5-.22,x+w*.5+.22,z+d*.5+.22)
        district.append(rotate(b, a, use_radians=True))
    for (kind,id),e in els.items():
        if kind=='way' and e.tags.get('building') and e.poly and e.point[0]<-125:
            district.append(Polygon(e.poly[0][1]).buffer(0))
    buildings = union_all(district)
    access = []
    for (kind,id),e in els.items():
        if kind!='way' or 'highway' not in e.tags or id in TRAILS + BRIDGES + PLAZAS: continue
        if not e.lines or len(e.lines[0])<2: continue
        axis = line(id)
        if axis.distance(park)>30: continue
        # Huancui Road is 9 m across plus two pavement reserves. Service widths inferred.
        half = {'primary':9.,'secondary':6.5,'tertiary':6.85,'unclassified':5.5,
                'service':3.35,'residential':4.5}.get(e.tags['highway'],2.2)
        access.append(axis.buffer(half,quad_segs=4))
    # Account for real intersections, lane markings and offsets of the built road network.
    source = GAME/'Logs/Survey/surface.json'
    if source.is_file():
        for kind,faces in json.loads(source.read_text('utf8'))['meshes'].items():
            if not kind.startswith('Road'): continue
            for tri in faces:
                if min(p[0] for p in tri)>-200: continue
                geom = Polygon([(x,z) for x,z,_ in tri])
                if geom.is_valid and geom.area>0 and geom.distance(park)<12:
                    access.append(geom)
    roads = union_all(access)
    reserves = union_all([zone(way(k)) for k in RESERVED]+[campus])
    blocked = union_all([roads.buffer(.22),buildings.buffer(1.0),reserves.buffer(.4)])
    bridges = [line(k) for k in BRIDGES]
    # Way 835974847 starts at the centreline of service way 87487193.
    # Stop the western abutment clear of the road, retaining the surveyed bearing.
    start = 0.
    original = bridges[1]
    while original.length-start > 78:
        bridges[1] = substring(original,start,original.length)
        if bridges[1].buffer(HALF_DECK+.04,cap_style='flat').disjoint(blocked): break
        start += .05
    bridge_area = union_all([c.buffer(HALF_DECK+.04, cap_style='flat', join_style='mitre') for c in bridges])
    assert park.contains(bridge_area) and blocked.disjoint(bridge_area)
    walks = [line(k).buffer(1.6 if k in (1461533289,1461533290) else 1.48,quad_segs=4)
             for k in TRAILS]
    squares = [zone(way(k)) for k in PLAZAS]
    paved = union_all(walks+squares).intersection(park).difference(blocked)
    paved = set_precision(paved.difference(water.buffer(3.5)).difference(bridge_area),.001)
    paved = union_all([s for s in shapeparts(paved) if s.area>2])
    assert roads.disjoint(paved) and buildings.disjoint(paved)
    # The western gate plaza is an OSM polygon. The granite rings are an aesthetic assumption.
    c = squares[0].centroid
    lines = [c.buffer(r,quad_segs=44).difference(c.buffer(r-width,quad_segs=44))
             for r,width in ((47.5,.72),(42.5,.24),(24.5,.42),(23.6,.16),(8,.65))]
    band = union_all(lines).intersection(paved)
    kerbs = paved.difference(paved.buffer(-.18,quad_segs=2)).union(band)
    return dict(water=water,park=park,campus=campus,roads=roads,buildings=buildings,reserves=reserves,
                bridges=bridges,bridge_area=bridge_area,paved=paved,kerbs=kerbs,
                field=paved.difference(kerbs),paths=[line(k) for k in TRAILS],squares=squares,huancui=line(89416277))


def water_mesh(poly):
    # UV.x follows LakeWater.shader: 1 at both banks, 0 at 4.1 m depth into the footprint.
    verts, faces, lookup = [], [], {}
    def vertex(p):
        if p not in lookup:
            lookup[p] = len(verts)
            shore = max(0,1-Point(p).distance(poly.boundary)/4.1)
            verts.append([*p,shore])
        return lookup[p]
    edge = poly
    for distance in (1.40,4.10,None):
        core = poly.buffer(-distance,quad_segs=4) if distance else Polygon()
        for tri in triangles(edge.difference(core)):
            faces.append([vertex(p) for p in tri])
        edge = core
    return [verts,faces]


def packing(site):
    lake,park = site['water'], site['park']
    keep = union_all([site[k] for k in ('roads','buildings','reserves','paved','bridge_area')])
    # Reserve openings on the eastern shore for views across the bays.
    views = [LineString(p).buffer(w) for p,w in (
             ([(-623,299),(-696,312)],8),([(-590,-7),(-815,-5)],11),
             ([(-537,-291),(-655,-340)],12),([(-392,-450),(-477,-578)],13),
             ([(-630,521),(-722,554)],8))]
    roots = park.difference(lake.buffer(3.75)).difference(keep.buffer(1.4)).difference(union_all(views))
    prepare(roots)
    sand = park.difference(keep.buffer(2.2))
    prepare(sand)
    rng = random.Random(1300837)
    trees, bushes, reeds, stones = [],[],[],[]
    occupied = {}
    def plant(p, will, size, spread, variant):
        x,z = p.coords[0]
        # Reserve room for the full leaf-card envelope. Only willow tips may reach over water.
        radius = (.65 if will else .575)*size*spread
        if not roots.contains(p) or keep.distance(p)<radius+1.25 or park.boundary.distance(p)<radius: return
        if not will and lake.distance(p)<radius: return
        ix,iz = math.floor(x/12),math.floor(z/12)
        for i in (ix-1,ix,ix+1):
            for j in (iz-1,iz,iz+1):
                if any(math.hypot(x-a,z-b)<.81*(radius+r) for a,b,r in occupied.get((i,j),())):return
        occupied.setdefault((ix,iz),[]).append((x,z,radius))
        trees.append([x,z,size,spread,variant,rng.uniform(0,math.tau)])
    # A paired, interrupted approach flanking the mapped paths and the entrance plaza.
    for i,path in enumerate(site['paths']):
        for d in range(8, int(path.length)-3, 12):
            p,q = path.interpolate(d),path.interpolate(d+.2)
            length = p.distance(q)
            for side in (-1,1):
                if rng.random()<.22:continue
                r = side*rng.uniform(7.8,9.3)
                plant(Point(p.x+(q.y-p.y)*r/length,p.y-(q.x-p.x)*r/length),False,
                      rng.uniform(6.7,9.),rng.uniform(.86,1.01),rng.randrange(4))
    for j in range(34):
        c = site['squares'][0].centroid
        a = j*math.tau/34
        plant(Point(c.x+61*math.cos(a),c.y+61*math.sin(a)),False,rng.uniform(7.5,10),.95,j%4)
    # Shore tangents. The CW outer ring and CCW island put dry land to the left.
    for edge in (lake.exterior,*lake.interiors):
        def offset(d,r):
            a,b = (edge.interpolate((d+t)%edge.length) for t in (-.4,.4))
            p = edge.interpolate(d%edge.length)
            return Point(p.x+(a.y-b.y)*r/a.distance(b),p.y+(b.x-a.x)*r/a.distance(b))
        d = 3.
        while d<edge.length:
            d += rng.uniform(9,24)
            p = offset(d,rng.uniform(4.8,9.2))
            if rng.random()<.72:
                will = rng.random()<.53
                plant(p,will,rng.uniform(6.9,10.7),rng.uniform(.84,1.04),
                      rng.choice((4,5)) if will else rng.randrange(4))
            if p.x < -1140 or p.y < -790 or p.y > 814: continue
            if not sand.contains(p):continue
            if rng.random()<.54:
                for k in range(rng.randint(8,21)):
                    q = offset(d+rng.uniform(-6,6),-rng.uniform(.29,1.04))
                    if not sand.contains(q) or not lake.contains(q) or lake.boundary.distance(q)>1.35:continue
                    reeds.append([q.x,q.y,rng.uniform(.66,1.29),rng.uniform(0,math.tau)])
            elif rng.random()<.68:
                for k in range(rng.randint(3,10)):
                    q = offset(d+rng.uniform(-4,4),rng.uniform(.28,2.15))
                    dist = lake.distance(q)
                    if not sand.contains(q) or not .2<dist<2.35:continue
                    t = dist/3.25
                    height = WATER*(1-t*t*(3-2*t))
                    stones.append([q.x,q.y,height,rng.uniform(.32,.93),rng.uniform(0,math.tau)])
    # Small groves, not uniform noise. The hotel parcel, parking, sports grounds and school stay clear.
    for j in range(740):
        x,z = rng.uniform(-1450,-265),rng.uniform(-968,1060)
        if not roots.contains(Point(x,z)):continue
        for k in range(rng.randrange(4,12)):
            a = rng.uniform(0,math.tau)
            r = rng.uniform(0,28)
            p = Point(x+r*math.cos(a),z+r*math.sin(a))
            plant(p,False,rng.uniform(6.8,13.7),rng.uniform(.77,1.02),rng.randrange(4))
    for x,z,h,_,_,_ in trees:
        if x < -1050 or rng.random()<.52:continue
        a = rng.uniform(0,math.tau)
        for j in range(rng.randint(3,7)):
            p = Point(x+math.cos(a)*3+rng.uniform(-2,2),z+math.sin(a)*3+rng.uniform(-2,2))
            if roots.contains(p) and keep.distance(p)>2 and park.boundary.distance(p)>2:
                bushes.append([p.x,p.y,rng.uniform(.8,1.65),rng.uniform(0,math.tau)])
    return dict(trees=trees,bushes=bushes,reeds=reeds,stones=stones)


def plan():
    site = read_site()
    data = packing(site)
    data['water'] = water_mesh(site['water'])
    data['bridges'] = [list(line.segmentize(7).coords) for line in site['bridges']]
    for key in ('field','kerbs'):
        data[key] = list(triangles(site[key]))
    data['tile'] = TILE
    data['halfDeck'] = HALF_DECK
    return site,data


if __name__ == '__main__':
    site,data = plan()
    out = Path(sys.argv[1])
    out.write_text(json.dumps(data,separators=(',',':')),'utf8')
    print('Water triangles',len(data['water'][1]),'walks',round(site['paved'].area,1),'m2')
    print({k:len(v) for k,v in data.items() if isinstance(v,list)})
