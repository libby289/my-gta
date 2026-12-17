"""Western terrain, including the Jade Lake bed. Source shoreline © OpenStreetMap contributors.
The slope is the same smoothstep used at Liren Lake, not surveyed bathymetry.
"""
import json
from collections import Counter
from pathlib import Path
from shapely import (Polygon, LineString, box, constrained_delaunay_triangles, get_parts,
                     points, distance, contains_xy, polygonize, segmentize, union_all)
import numpy as np

SEAM = -354
LIMIT = 2200


def water():
    d = json.loads((Path(__file__).resolve().parents[1]/'JadeLake/shore.json').read_text('utf8'))
    lake = Polygon(d['outer'], [d['island']])
    assert lake.is_valid and lake.bounds[2]+8 < SEAM
    return lake


def smooth(t):
    t = np.clip(t,0.,1.)
    return t*t*(3.-2.*t)


def basin(lake):
    # Node all profile rings and the dry-ground grid together to avoid T-junctions.
    extent = box(-LIMIT, -LIMIT, SEAM, LIMIT)
    lines = [extent.boundary]
    for x in range(-2100, SEAM-24, 100):
        lines.append(LineString([(x, -LIMIT), (x, LIMIT)]))
    for z in range(-2100, LIMIT, 100):
        lines.append(LineString([(-LIMIT, z), (SEAM, z)]))
    for d in (3.25,2.45,1.65,.8,0,-.95,-2.05,-3.3,-4.45,-5.4):
        band = lake.buffer(d,quad_segs=5) if d else lake
        lines.append(segmentize(band.boundary, 3.2))
    all_edges = union_all(lines, grid_size=.01)
    parcels = polygonize(get_parts(all_edges))
    triangles = constrained_delaunay_triangles(parcels)
    indices = {}
    faces = []
    total = 0.
    for triangle in triangles.geoms:
        xyz = list(triangle.exterior.coords)[:3]
        (a,b),(c,d),(e,f) = xyz
        cross = (c-a)*(f-b)-(e-a)*(d-b)
        assert abs(cross) > 1e-6, xyz
        total += abs(cross)*.5
        face = tuple(indices.setdefault(p,len(indices)) for p in xyz)
        faces.append(face if cross > 0 else face[::-1])
    assert abs(total-extent.area)<.01
    edges = Counter(tuple(sorted((f[i-1],f[i]))) for f in faces for i in range(3))
    array = np.asarray(list(indices))
    x,z = array.T
    rim = (x==SEAM) | (x==-LIMIT) | (abs(z)==LIMIT)
    assert all(n==2 or (n==1 and rim[a] and rim[b]) for (a,b),n in edges.items())
    dist = distance(points(array),lake.boundary)
    height = np.where(contains_xy(lake,x,z), -.58 - 1.24*smooth(dist/5.4), -.58+.58*smooth(dist/3.25))
    assert np.all(height[rim]==0)
    xyz = np.column_stack([array,height.round(5)]).tolist()
    print('Jade Lake bed:',len(xyz),'vertices,',len(faces),'triangles, closed inner edges')
    return dict(seam=SEAM,vertices=xyz,faces=faces)

if __name__=='__main__':
    basin(water())
