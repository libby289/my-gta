"""Feicui surroundings in the campus metric frame. © OpenStreetMap contributors, ODbL 1.0.

Centerlines come from the bundled Overpass snapshot. Lane widths, crossings, kerbs and
planting offsets are game design estimates, not road survey data. Preserve way direction.
"""
import math
from pathlib import Path
import json
from shapely import LineString, Polygon, Point, MultiLineString, box, line_merge, union_all, get_parts
from shapely.affinity import rotate
from shapely.ops import substring

from research.survey_geo import load

HERE = Path(__file__).resolve().parent
# Clip inside the playable terrain (702 by 690 m from origin) at all four edges.
EXTENT = box(-680, -664, 684, 670)
# Width per road surface. One continuous polyline per direction joins the OSM ways.
# The first entry supersedes the old straight north frontage.
STREETS = [
    ('丹霞西路', 6.6, (512460885, 868831722)),
    ('丹霞西路', 6.6, (868831723, 512460886, 512460891, 512460892)),
    ('翡翠路', 10.5, (303060222, 324769654, 324909396)),
    ('翡翠路', 10.5, (493388198,)),
    ('锦绣大道', 9.6, (1209387188, 1209387191)),
    ('锦绣大道', 9.6, (1209387190, 1209387189)),
    ('环翠路', 9.0, (89416277,)),
    ('照山路', 12.6, (779352888,)),
    ('百鸟路', 7.4, (87494435,)),
    ('引针路', 7.4, (87494445,)),
    ('经五路', 7.4, (333024145,)),
    ('棋枰路', 7.4, (333024147,)),
    ('光明顶路', 6.3, (512460880,)),
    ('光明顶路', 6.3, (512460881,)),
    ('光明顶路', 6.3, (512460890,)),
    ('南门西侧车道', 5.8, (1516037096,)),
    ('南门外', 8.6, (330067861,)),
    ('站南支路', 6.4, (1545613909,)),
    ('站南服务路', 5.2, (1545613928,)),
]

def approach_roads(campus):
    source = {e.id: e for e in load()[1] if e.type=='way'}
    district = json.loads((HERE/'district.json').read_text('utf8'))
    obstacles = [rotate(box(x-w/2,z-d/2,x+w/2,z+d/2), a, use_radians=True)
                 for k,x,z,w,d,a,t in district['blocks']]
    footprints = union_all([p for p in obstacles if EXTENT.intersects(p)])
    streets = []
    for name, width, ids in STREETS:
        lines = [source[k].lines[0] for k in ids]
        line = line_merge(MultiLineString(lines), directed=True).intersection(EXTENT)
        assert line.geom_type == 'LineString' and not line.is_empty, (ids, line)
        if ids == (330067861,):
            # Join at the exact endpoint used by the in-campus approach.
            inside = next(q for q,w,a,k in campus if k == 330067861)
            line = substring(line, line.project(Point(inside.coords[-1])), line.length)
        assert line.distance(footprints) > width/2 + 2.2, (name, ids, 'street/building overlap')
        streets.append((line, width, ids))
    return streets


def paint(streets, internal, arrow):
    """Lane boundaries and crossing bars clipped against junctions."""
    strokes = []
    all_roads = streets + internal
    for axis, width, ids in streets:
        if width < 6.1 or axis.length < 17: continue
        radius = width / 2
        branches = union_all([line.buffer(size/2 + 1.2, quad_segs=3)
                              for line,size,key in all_roads if key!=ids and axis.distance(line)<radius+size/2+2])
        # Keep the external edges clear of intersections. Narrow verges between
        # lanes are preserved where both surveyed ways run next to each other.
        for side in (-1,1):
            edge = axis.offset_curve(side*(radius-.27),quad_segs=4)
            strokes.append(edge.buffer(.061, cap_style='flat').difference(branches))
        lanes = 3 if width >= 9.5 and width < 12 else 4 if width >= 12 else 2
        for lane in range(1,lanes):
            separator = axis.offset_curve(width*(lane/lanes-.5), quad_segs=4)
            for line in get_parts(separator):
                if line.geom_type!='LineString': continue
                for d in range(4, int(line.length)-4, 9):
                    stroke = substring(line,d,d+3.8).buffer(.075,cap_style='flat')
                    if not branches.intersects(stroke): strokes.append(stroke)
        if ids[0] in (303060222,493388198,1209387188,1209387190,512460885,868831723):
            for lane in range(lanes):
                ref=axis.offset_curve(width*((lane+.5)/lanes-.5),quad_segs=4)
                if ref.geom_type!='LineString': continue
                for d in range(30,int(ref.length)-16,72):
                    if branches.distance(ref.interpolate(d))<7:continue
                    paint=arrow(ref,d)
                    if paint is not None: strokes.append(paint)
    # Crossing bars are an approximation aligned with the real road tangents.
    # Hints in this list must lie on one of the named roads near the gate/stop.
    for index,where in [
        (0,(148,613)),(1,(148,624)),(0,(196,610)),(1,(196,624)),
        (0,(36,610)),(1,(36,621)),(6,(-610,10)),(6,(-600,-14)),
        (2,(497,34)),(3,(520,34)),(2,(479,4)),(3,(508,4)),
        (2,(194,-426)),(3,(206,-438)),(2,(147,-471)),(3,(163,-477)),
        (4,(204,-491)),(5,(215,-479)),(6,(-573,382)),(6,(-568,415))]:
        line,w,ids = streets[index]
        d = line.project(Point(where))
        a,b,p = line.interpolate(d-1),line.interpolate(d+1),line.interpolate(d)
        dx,dy=(b.x-a.x)/a.distance(b),(b.y-a.y)/a.distance(b)
        across = int((w-.6)/.83)
        for i in range(across):
            offset=(i-(across-1)/2)*.83
            x,z=p.x-dy*offset,p.y+dx*offset
            strokes.append(LineString([(x-dx*1.9,z-dy*1.9),(x+dx*1.9,z+dy*1.9)]).buffer(.22,cap_style='flat'))
    return strokes
