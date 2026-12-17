"""Offline checks. Run with python -B from any directory. Only reads project files."""
import ast
from io import BytesIO
import json
import re
import struct
import sys
from math import dist, sqrt

import make_court as court
import numpy as np
from shapely import LineString, MultiLineString, Point, Polygon, box, line_merge, union_all
from shapely.affinity import affine_transform

sys.path.insert(0, str(court.HERE.parent / 'Littoral'))
from plan import survey as lake_survey

WORLD = court.ASSETS / 'Scripts/World'
CODE = WORLD / 'CampusGardenWater.cs'
RUNTIME = CODE.read_text('utf8')
RESOURCE = court.DEST.parent


def campus(shape):
    u, s = court.RIGHT, court.OUT
    return affine_transform(shape, [u[0], s[0], u[1], s[1], *court.ORIGIN])


def local_obstacles():
    # Read only the authored wing outline. The approximate rectangular lot encloses the whole court.
    source = (court.HERE.parent / 'Signature/library.py').read_text('utf8')
    points = ast.literal_eval(re.search(r'back=(\[.*?\])', source, re.S)[1])[:5]
    layout = (WORLD / 'CampusLayout.cs').read_text('utf8')
    assert '-164, -139, 128, 126, 24, -90' in layout
    wings = LineString([court.door(-164 - z, -139 + x) for x, z in points])
    assert dist(wings.coords[1], (-court.LENGTH/2, 0)) < .001
    assert dist(wings.coords[2], (court.LENGTH/2, 0)) < .001
    walk = Polygon([(-4.3,5),(-2.32,11),(-2.32,90),(2.32,90),(2.32,11),(4.3,5)])
    lamps = union_all([box(u-.2,s-.2,u+.2,s+.2) for u,s in court.LANTERNS])
    return wings, walk, lamps, box(-4.3,0,4.3,5)


def verify_mesh(water, base):
    raw = court.DEST.read_bytes()
    assert raw == court.encode(), 'Regeneration differs. Check survey, Python and GEOS versions.'
    f = BytesIO(raw)
    assert f.read(4) == b'GWC1'
    for i in range(5):
        n, m = struct.unpack('<II', f.read(8))
        assert 3 <= n <= 65535 and m % 3 == 0
        attrs = np.frombuffer(f.read(24*n), dtype='<f4').reshape(n,6)[:,:5].astype(float)
        faces = np.frombuffer(f.read(2*m), dtype='<u2').reshape(-1,3)
        assert faces.max() < n and np.isfinite(attrs).all()
        a, b, c = attrs[faces].transpose(1,0,2)
        u, v = b-a, c-a
        normal = np.cross(u[:,:3], v[:,:3])
        length = np.linalg.norm(normal, axis=1)
        assert length.min() > 1e-7
        if i != 3:
            assert min(normal[:,1] / length) > -.001
        if i < 3:
            assert min(abs(u[:,3]*v[:,4] - u[:,4]*v[:,3])) > 1e-7
            continue
        if i == 3:
            # Negative V selects the pool sheet. The rest must stay inside the coping.
            take = (attrs[faces,4] < 0).all(axis=1)
            assert np.allclose(attrs[faces[take],1], court.WATER)
            assert min(normal[take,1]) > 0
            assert all(water.contains(Point(x,-z)) for x,_,z,*_ in attrs[attrs[:,4] > 0])
            expected = water
        else:
            take = normal[:,1] > 1e-6
            assert set(np.round(attrs[faces[take],1].ravel(), 3)) == {court.GRADE, court.LIP}
            assert court.WATER < court.LIP < .20
            expected = base.difference(water)
        pieces = [Polygon([(x,-z) for x,_,z,*_ in tri]) for tri in attrs[faces[take]]]
        assert abs(sum(p.area for p in pieces) - expected.area) < .001
        assert union_all(pieces).symmetric_difference(expected).area < .001
    assert not f.read()


def surfaces():
    data = json.loads((court.GAME / 'Logs/Survey/surface.json').read_text('utf8'))
    # Include all triangles whose bounding boxes touch either study area and a 90 m margin.
    def near(t):
        return (min(p[0] for p in t) <= 133 and max(p[0] for p in t) >= -320 and
                min(p[1] for p in t) <= 20 and max(p[1] for p in t) >= -418)
    return {k: union_all([Polygon([(x,z) for x,z,y in t]) for t in tris if near(t)])
            for k,tris in data['meshes'].items()}


def check_anchor(name, xyz, level):
    value = re.search(name + r' = new\((.*?)\);', RUNTIME)[1].replace('CampusLayout.WaterHeight', str(level))
    assert dist(tuple(float(s.strip().rstrip('f')) for s in value.split(',')), xyz) < .0001


def verify_site(outline, water, base):
    wings, walk, lamps, steps = local_obstacles()
    coping = court.offset(water, .47)
    assert base.intersection(walk).area < 1e-6 and len(court.LANTERNS) == 12
    assert base.distance(lamps) > .009 and base.distance(steps) > 8.5 and base.distance(wings) > 5.6
    assert coping.distance(walk) > 1.95 and coping.distance(lamps) > 1.69
    print('Original walk overlap (m²)', round(outline.intersection(walk).area, 4))
    print('Coping to walk, lanterns, stairs, wing lines (m)',
          [round(coping.distance(p),3) for p in (walk,lamps,steps,wings)])
    print('Court to stairs, wing lines (m)', [round(base.distance(p),3) for p in (steps,wings)])

    _, lake, masks, level = lake_survey()
    raw = court.survey('relations.json','relation',1319910)
    shore = next(e for e in raw['members'] if e['ref'] == 87494667 and e['role'] == 'outer')
    ring = LineString([court.project(p) for p in shore['geometry']])
    assert ring.hausdorff_distance(lake.exterior) < .001
    node = court.survey('osm_leisure_sport.json','node',3318501503)
    jet = Point(court.project(node))
    assert node['tags']['amenity'] == 'fountain' and lake.contains(jet) and level == -.58
    assert jet.equals(Point(court.project(court.survey('landuse_poi.json','node',3318501503))))
    area, pool = campus(base), campus(coping)
    # Plantable rejects the library lot with an additional margin, and all lake water.
    assert box(-227,-203,-97,-75).buffer(1.1).contains(area)
    roads = json.loads((court.RAW/'osm_highways.json').read_text('utf8'))
    paths = [LineString([court.project(p) for p in e['geometry']]) for e in roads['elements']
             if e['type'] == 'way' and 'geometry' in e and e['id'] != 325190004]
    assert min(p.distance(pool) for p in paths) > 10
    check_anchor('LibraryPondCenter', (campus(water).centroid.x,court.WATER,campus(water).centroid.y), level)
    check_anchor('FountainCenter', (jet.x,level,jet.y), level)

    # Bound full launch speed, flight, random spread, shader wobble and billboard stretch.
    radius = .29 + 2.24 + 1.03
    # The soft central mist has wider sprites, with a separate launch range.
    assert 3.92 * 1.033**2 + .205 * sqrt(1 + 1.05**2) < 4.6
    assert .047 + .39 * 1.033**2 + .68 * 2 * sqrt(2*9.81*3.92)*1.033/9.81 + .051 + .30 < radius
    for start,reach,height,scatter in ((.047,.39,3.92,.44),(.29,2.24,1.63,.22),(2.53,0,.25,1.08)):
        speed = sqrt(2 * 9.81 * height) * 1.045
        assert height * 1.045**2 + .14 < 4.6
        assert start + reach*1.045**2 + scatter*2*speed/9.81 + .036*sqrt(2) + .12 < radius
    assert lake.boundary.distance(jet) > radius + 3.92
    for tag in ('road','walk','crossings','swans','buildings'):
        assert masks[tag].distance(jet) > radius
    assert masks['walk'].distance(area) > .7 and masks['road'].distance(area) > 41
    beds = json.loads((court.GAME / 'Logs/Littoral/plants.json').read_text('utf8'))['beds']
    closest = min(jet.distance(Point(p['x'],p['y']))-p['radius'] for b in beds for p in b['plants'])
    assert closest > radius
    print('Jet centre to shore, nearest planting, swan pocket (m)',
          [round(v,3) for v in (lake.boundary.distance(jet),closest,masks['swans'].distance(jet))])
    for ident in (20321034,20701625,4625688):
        members = court.survey('relations.json','relation',ident)['members']
        ring = line_merge(MultiLineString([[court.project(p) for p in m['geometry']]
                                          for m in members if m['role']=='outer']))
        assert ring.is_ring and Polygon(ring).disjoint(area) and Polygon(ring).distance(jet) > radius
    for name, terrain in surfaces().items():
        assert terrain.disjoint(area) and terrain.distance(jet) > radius, name
        if name == 'LakeWalk':
            assert terrain.contains(Point(47.239,-334.536).buffer(1.6))
        print(name, 'to court / coping / jet centre (m)', [round(terrain.distance(p),4) for p in (area,pool,jet)])


def verify_meta():
    expected = {CODE:'', RESOURCE:'folderAsset: yes', court.DEST:'TextScriptImporter:',
                RESOURCE/'GardenPool.shader':'ShaderImporter:', RESOURCE/'LakeFountain.shader':'ShaderImporter:'}
    ids = {}
    for path, importer in expected.items():
        assert path.exists()
        meta = path.with_name(path.name + '.meta')
        content = meta.read_text('utf-8-sig')
        assert importer in content and 'fileFormatVersion: 2' in content
        guid = re.search(r'(?m)^guid: ([a-f0-9]{32})$', content)[1]
        assert guid not in ids
        ids[guid] = meta
    for meta in (court.GAME/'Assets').rglob('*.meta'):
        match = re.search(rb'(?m)^guid: ([a-fA-F0-9]{32})\r?$', meta.read_bytes())
        if match and match[1].decode().lower() in ids:
            assert ids[match[1].decode().lower()] == meta, meta
    print('Verified',len(ids),'Unity .meta files against Assets')


if __name__ == '__main__':
    original, pond, court_area = court.plan()
    verify_mesh(pond, court_area)
    verify_site(original, pond, court_area)
    verify_meta()
    print('GardenWater offline checks passed.')
