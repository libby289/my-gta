"""Extract a licensed campus subset and transfer the mapped shoreline into game coordinates.

Run with Python 3: python fit_site.py <OSM map XML>
The source may be downloaded from the bounding-box endpoint in REFERENCES.md.
"""
import bisect
import json
import math
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[2]
WORLD = PROJECT/'FeicuiCampus/Assets/FeicuiCampus/Scripts/World'
ORIGIN = (117.19785, 31.77148)
FACTOR = (111195*math.cos(math.radians(ORIGIN[1])), 111195)
OUTER_LAKE = '87494667'
ISLAND = '89416274'
BOUNDARY = '20701543'

# Game cross-sections that keep the plaza, photo objective, crossings and footpaths on land.
SHORE = [(x*3,z*3) for x,z in [(-37,98),(-29,108),(-16,114),(-4,113),(9,108),(17,98),(18,86),
    (15,72),(12,60),(10,46),(12,33),(13,22),(11,12),(12,1),(17,-12),(20,-21),(27,-33),(31,-65),
    (36,-78),(39,-93),(36,-110),(30,-122),(20,-132),(9,-134),(2,-127),(-2,-115),(-4,-104),(-12,-92),
    (-18,-76),(-19,-63),(-15,-49),(-11,-39),(-11,-28),(-17,-16),(-21,-5),(-20,7),(-24,18),(-27,31),
    (-34,43),(-40,53),(-46,65),(-47,78),(-43,90)]]


def closed(points):
    return [*points, points[0]] if points[0] != points[-1] else points


def area(points):
    return sum(a[0]*b[1]-a[1]*b[0] for a,b in zip(points,points[1:]+points[:1]))*.5


def clockwise(points):
    return points if area(points)<0 else list(reversed(points))


def xyz(coordinate):
    return tuple((a-b)*s for a,b,s in zip(coordinate, ORIGIN, FACTOR))


def intersects_horizontal(points, north):
    spans = [x+(u-x)*(north-y)/(v-y) for (x,y),(u,v) in zip(points,points[1:]+points[:1])
             if (y>north) != (v>north)]
    return (min(spans), max(spans)) if spans else None


def contains(points, q):
    east,north=q
    return sum(1 for (x,y),(u,v) in zip(points,points[1:]+points[:1])
               if (y>north)!=(v>north) and east<x+(u-x)*(north-y)/(v-y))%2==1


def lerp(a,b,t):
    return a+(b-a)*t


def remap(anchors, x):
    i=max(0,min(len(anchors)-2,bisect.bisect_right([k[0] for k in anchors],x)-1))
    a,b=anchors[i:i+2]
    return lerp(a[1],b[1],(x-a[0])/(b[0]-a[0]))


def smooth_ring(points):
    return [tuple(lerp(x,y,t) for x,y in zip(a,b)) for a,b in zip(points,points[1:]+points[:1]) for t in (.24,.76)]


def join_boundary(members):
    pending = [list(points) for points in members]
    result=pending.pop(0)
    while pending:
        for i,line in enumerate(pending):
            if result[-1]==line[-1]: line=line[::-1]
            if result[-1]==line[0]:
                result.extend(line[1:]); pending.pop(i); break
        else: raise ValueError('OSM campus outer ring does not close')
    assert result[0]==result[-1]
    return result


def main(xml_path):
    osm=ET.parse(xml_path).getroot()
    nodes={n.get('id'):(float(n.get('lon')), float(n.get('lat'))) for n in osm.findall('node')}
    tags=lambda item:{t.get('k'):t.get('v') for t in item.findall('tag')}
    ways={w.get('id'):(w,[nodes[n.get('ref')] for n in w.findall('nd')]) for w in osm.findall('way')}
    boundary_rel=osm.find(f"relation[@id='{BOUNDARY}']")
    boundary=join_boundary([ways[m.get('ref')][1] for m in boundary_rel.findall('member') if m.get('role')=='outer'])
    lake=ways[OUTER_LAKE][1]
    island=ways[ISLAND][1]
    features=[]
    def feature(osm_id, element, points, kind, polygon=False):
        meta={k:v for k,v in tags(element).items() if k in ('name','building','building:levels','height','highway','bridge','leisure','sport','surface','barrier','natural')}
        meta.update({'osm':osm_id,'version':int(element.get('version')), 'kind':kind})
        if kind=='gate': geometry={'type':'Point','coordinates':points[0]}
        elif polygon: geometry={'type':'Polygon','coordinates':[closed(points)]}
        else: geometry={'type':'LineString','coordinates':points}
        features.append({'type':'Feature','properties':meta,'geometry':geometry})
    feature('relation/'+BOUNDARY,boundary_rel,boundary,'campus',True)
    feature('way/'+OUTER_LAKE,ways[OUTER_LAKE][0],lake,'lake',True)
    feature('way/'+ISLAND,ways[ISLAND][0],island,'island',True)
    for ident,(way,points) in ways.items():
        if len(points)<2 or ident in (OUTER_LAKE,ISLAND): continue
        meta=tags(way)
        if not any(contains(boundary,p) for p in points) and ident!='324750784': continue
        kind=('plaza' if ident=='324750784' else 'building' if (meta.get('building') and meta['building']!='no')
              else 'sports' if meta.get('leisure') in ('pitch','track','stadium')
              else 'bridge' if meta.get('bridge')=='yes' else 'path' if meta.get('highway') else '')
        if kind: feature('way/'+ident,way,points,kind,kind in ('building','sports','plaza') and points[0]==points[-1])
    for n in osm.findall('node'):
        t=tags(n)
        if t.get('barrier')=='gate' and contains(boundary,nodes[n.get('id')]):
            feature('node/'+n.get('id'),n,[nodes[n.get('id')]],'gate')
    reference={'type':'FeatureCollection','attribution':'© OpenStreetMap contributors',
               'license':'https://opendatacommons.org/licenses/odbl/1-0/',
               'coordinates':'WGS84 longitude and latitude',
               'source':'https://www.openstreetmap.org/copyright','features':features}
    (HERE/'osm_feicui_reference.geojson').write_text(json.dumps(reference,ensure_ascii=False,separators=(',',':'))+'\n',encoding='utf-8')

    lat_min=min(y for x,y in lake); lat_max=max(y for x,y in lake)
    latitude=[(-402,lat_min),(0,31.77027),(168,31.771436),(342,lat_max)]
    reverse_lat=[(b,a) for a,b in latitude]
    old=SHORE
    # Use a broad lateral registration, then preserve traversable bridge and approach anchors.
    mid_anchors=[]
    for z in (-397,-300,-170,0,168,262,330):
        observed=intersects_horizontal(lake,remap(latitude,z))
        prior=intersects_horizontal(old,z)
        center=((sum(prior)*.5)-xyz((sum(observed)*.5,ORIGIN[1]))[0])
        mid_anchors.append((z,center))
    west=[]; east=[]
    for i in range(81):
        z=lerp(-400.,339.,i/80)
        real=intersects_horizontal(lake,remap(latitude,z))
        design=intersects_horizontal(old,z)
        clearance=min(1.,abs(z)/31.,abs(z-168)/32.,abs(z-227)/27.,abs(z-342)/21.,abs(z+402)/19.)
        constrain=remap(mid_anchors,z)
        bank=[]
        for lon,prior in zip(real,design):
            measured=xyz((lon,ORIGIN[1]))[0]+constrain
            correction=max(-19.,min(19.,(measured-prior)*.69))*clearance
            bank.append((round(prior+correction,3),round(z,3)))
        west.append(bank[0]); east.append(bank[1])
    chosen=smooth_ring(clockwise([(27.,-402.),*west,(-48.,342.),*reversed(east)]))
    fitted_island=[]
    for lon,lat in island[:-1]:
        z=remap(reverse_lat,lat)
        fitted_island.append((xyz((lon,ORIGIN[1]))[0]+remap(mid_anchors,z),z))
    fitted_island=smooth_ring(clockwise(fitted_island))
    assert all(contains(chosen,point) for point in fitted_island)
    game={'shore':chosen, 'island':fitted_island,'alignment':latitude,'origin_lon_lat':ORIGIN,
          'articulation':'Waterline warped into existing game crossings. Survey reference is a separate collection.'}
    (HERE/'game_site.json').write_text(json.dumps(game,ensure_ascii=False,separators=(',',':'))+'\n',encoding='utf-8')
    def vector_source(points):
        return '\n'.join('            '+', '.join(f'new({x:.3f}f, {z:.3f}f)' for x,z in points[i:i+4])+',' for i in range(0,len(points),4))
    header='''// Generated by Art/Rebuild/Site/fit_site.py. Adjust the source algorithm, then regenerate.
// Waterline geometry adapted from OpenStreetMap contributors (ODbL). See Art/Rebuild/Site/REFERENCES.md.
using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusOsmShoreline
    {
'''
    result=header
    for name,points in (('Outer',chosen),('Island',fitted_island)):
        result+=f'        internal static readonly Vector2[] {name} =\n        {{\n{vector_source(points)}\n        }};\n\n'
    (WORLD/'CampusOsmShoreline.cs').write_text(result+'    }\n}\n',encoding='utf-8')
    from collections import Counter
    print(len(chosen),'shoreline nodes and',len(fitted_island),'island nodes in playable space')
    print(Counter(f['properties']['kind'] for f in features))


if __name__=='__main__':
    main(Path(sys.argv[1]))
