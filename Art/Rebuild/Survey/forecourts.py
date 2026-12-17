"""Pedestrian squares and stone inlays in the OSM frame. © OpenStreetMap contributors.

Polygons and courtyards are sourced. Stone patterns, colours, joints and door
approaches are interpretations of the library and lake photographs. No photo textures.
"""
from shapely import LineString, Point, Polygon, box, get_parts, union_all
from research.survey_geo import load

def mapped():
    elements = {e.id:e for e in load()[1] if e.type=='relation'}
    result={}
    for key in (20321034,20701625,4625688):
        rings=elements[key].poly
        assert sum(s>0 for s,_ in rings)==1
        area=Polygon(rings[0][1],[q for s,q in rings if s<0])
        assert area.is_valid
        result[key]=area
    return result


def stone_bands(area, origin, pitch, width):
    x0,z0,x1,z1=area.bounds
    stripes=[]
    for i in range(-12,13):
        x=origin[0]+i*pitch
        z=origin[1]+i*pitch
        if x0<x<x1: stripes.append(box(x-width,z0-1,x+width,z1+1))
        if z0<z<z1: stripes.append(box(x0-1,z-width,x1+1,z+width))
    return union_all(stripes).intersection(area)


def paving(features):
    library=features[20321034]
    south=features[4625688]
    spine=features[20701625]
    # Warm stone border, a semicircular fan and two concentric bands on the south side.
    anchor=Point(-163.9,-160.0)
    bands=[library.boundary.buffer(.30), south.boundary.buffer(.27)]
    for radius,width in [(54,.20),(57,.64),(59,.16),(74,.47),(81,.25)]:
        bands.append(anchor.buffer(radius,quad_segs=50).exterior.buffer(width,quad_segs=3).intersection(library))
    bands.append(stone_bands(south,(69,-357),6.4,.18))
    # Frame the long east-west pedestrian axis. Leave driveways and bridge decks unpainted.
    for z in (-8.65,-.43):
        bands.append(LineString([(-425,z+2.15),(-275,z+.26),(-86,z)]).buffer(.13).intersection(spine))
    bands.append(spine.boundary.buffer(.23))
    fill=union_all([library,south,spine])
    border=union_all(bands,grid_size=.01).intersection(fill)
    return [('RoadTerracotta',.045,border),('RoadWalkSlabs',.045,fill)]
