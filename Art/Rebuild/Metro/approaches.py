"""Lay out pedestrian links in the survey plane. Run with Shapely 2.1+ before build_walks.py."""
from pathlib import Path
from math import dist, atan2, degrees
import json
import re
import sys

sys.dont_write_bytecode = True
from shapely import affinity, union_all, get_parts, constrained_delaunay_triangles, set_precision
from shapely.geometry import Point, Polygon, LineString, box
from shapely.ops import nearest_points
from shapely.geometry.polygon import orient
from palette import PROJECT, HERE

research=HERE.parent/'Survey/research'
sys.path.insert(0,str(research))
import survey_geo

scratch=PROJECT/'FeicuiCampus/Logs/FrogPass/MetroStudy'
scratch.mkdir(exist_ok=True,parents=True)
world=PROJECT/'FeicuiCampus/Assets/FeicuiCampus/Scripts/World'
source=(world/'CampusMetro.cs').read_text('utf8')
anchors={k:(float(x),float(z)) for k,x,z in re.findall(r'Vector3 (\w+) = new\(([-.\d]+)f, 0f, ([-.\d]+)f\);',source)}
sites={int(i):(*anchors['Exit'+i],float(yaw)) for i,yaw in re.findall(r'Place\((\d), Exit\1, ([-.\d]+)f\)',source)}
assert len(sites)==3
sites[0]=(137,-413,-52)
assert 'new CampusGate("南门", At(137, -413), -52, 18f)' in (world/'CampusSitePlan.cs').read_text('utf8')


def locate(i,shape,inverse=False):
    x,z,yaw=sites[i]
    if inverse:
        return affinity.rotate(affinity.translate(shape,-x,-z),yaw,origin=(0,0))
    return affinity.translate(affinity.rotate(shape,-yaw,origin=(0,0)),x,z)


def xz(point):
    return [round(v,3) for v in point.coords[0]]


raw=json.loads((research/'raw/osm_highways.json').read_text('utf8'))
ways={e['id']:LineString(survey_geo.Element(e).lines[0]) for e in raw['elements']
      if e['type']=='way' and 'highway' in e['tags'] and 'geometry' in e}
apron=locate(0,box(-11.5,-15,11.5,10))
links=[]
local={1:[],2:[],3:[]}
# Widths supplied by the owner of Survey/plan.py. Offsets measured to a single carriageway.
widths={493388198:10.5,324769654:10.5,324909396:10.5,1209387188:9.6,1209387189:9.6,
        1209387190:9.6,1209387191:9.6,1545613928:5.2}


def tie(i,label,points,key,width=4.0):
    line=locate(i,LineString(points))
    start=Point(line.coords[-1])
    edge=0
    if key:
        road=ways[key]
        foot=nearest_points(road,start)[0]
        edge=widths[key]*.5+2.2
        terminal=LineString([foot,start]).interpolate(edge)
        assert abs(terminal.distance(road)-edge)<.001
    else:
        terminal=nearest_points(apron,start)[0]
    line=LineString([*line.coords,terminal.coords[0]])
    local[i].append((locate(i,line,True),width))
    links.append(dict(id=label,exit=i,way=key,width=width,points=[xz(Point(p)) for p in line.coords],
                      sidewalkEdge=xz(terminal),offsetFromCentre=edge,keepClearAlongStreet=3.0))


tie(1,'Jinxiu',[(0,-6),(5.3,-6),(5.3,11.5)],1209387189)
tie(1,'FeicuiEast',[(0,-6),(7,-6)],493388198)
tie(2,'FeicuiSW',[(0,-6),(-6,-6)],493388198)
tie(2,'FeicuiNE',[(-6,-6),(-6,12)],493388198)
tie(2,'Service',[(0,-6),(2,-6)],1545613928,3.6)
tie(3,'FeicuiCampus',[(0,-5.5),(-4.4,-5.5)],324769654)
tie(3,'SouthGate',[(0,-5.5),(2.45,-4.45),(4.75,-2.5),(5.3,0),(5.3,11.5),
                   (9.3,18.3),(12.8,26.5),(12.8715,29.35)],0,4.4)
print('Sidewalk contacts',[(v['id'],v['sidewalkEdge']) for v in links])
data=dict(units='campus-local metres [X east, Z north]',attribution='© OpenStreetMap contributors / ODbL 1.0',
          osmBase=raw['osm3s']['timestamp_osm_base'],paths=links)
if __name__=='__main__':
    linkfile=HERE/'WalkLinks.json'
    encoded=json.dumps(data,ensure_ascii=False,indent=2)+'\n'
    if not linkfile.exists() or linkfile.read_text('utf8')!=encoded:
        linkfile.write_text(encoded,encoding='utf8')
    if '--links-only' in sys.argv:
        sys.exit(0)

# Planar geometry is cut before export. No Unity mesh rebuilding or runtime road raycasts.
shore=(world/'CampusOsmShoreline.cs').read_text('utf8')
boundary=Polygon([(float(x),float(z)) for x,z in re.findall(
    r'Vector2\(([-.\d]+)f, ([-.\d]+)f\)',shore.split('Boundary =')[1].split('};')[0])])
roadData=json.loads((PROJECT/'FeicuiCampus/Logs/Survey/surface.json').read_text('utf8'))['meshes']


def surface(names):
    triangles=[]
    for name in names:
        for tri in roadData[name]:
            if max(v[1] for v in tri)<-615 or min(v[1] for v in tri)>-353:
                continue
            if max(v[0] for v in tri)<70 or min(v[0] for v in tri)>300:
                continue
            triangles.append(Polygon([p[:2] for p in tri]))
    return union_all(triangles,grid_size=.001)


curbs=surface(['RoadAsphalt','RoadMarking','RoadGranite'])
walk=surface(['RoadWalkSlabs','RoadSetts'])
buildings=[affinity.rotate(box(x-w/2,z-h/2,x+w/2,z+h/2),a,use_radians=True).buffer(.22)
    for k,x,z,w,h,a,t in json.loads((research.parent/'district.json').read_text('utf8'))['blocks']
    if 0<x<340 and -645<z<-300]
pad=box(-3.43,-3.09,3.43,9.85)
# Allow for the map cabinet, edge rails, and the back panel.
structure=union_all([box(-2.45,-.25,2.45,9.3),box(2.3,-.31,3.38,.33),box(-2.04,-1.55,2.04,-.22)])
canopy=box(-2.65,-1.68,2.65,9.58).union(box(2.26,-.31,3.42,.33))
post=Point(anchors['SouthGateSign'])
gatePier=locate(0,union_all([box(8.75,-2.7,13.45,2.7),box(13.25,-.75,26.2,2.1),box(27.9,3.5,29,4.7)]))
footprints={'Tree':(1.88,1.88),'Lamp':(.42,.42),'Bench':(2.14,.68),'Bin':(1.04,.51)}


def fixtures(i):
    section=source.split(f'case {i}:',1)[1].split('break;',1)[0]
    for name,x,z,val in re.findall(r'(Tree|Shrub|Lamp|Bench|Bin)\(([-.\d]+)f, ([-.\d]+)f, ([-.\d]+)f\);',section):
        yield name,float(x),float(z),float(val)


def footprint(name,x,z,value):
    if name=='Shrub':
        return Point(x,z).buffer(value*1.2)
    w,d=footprints[name]
    return affinity.rotate(box(x-w/2,z-d/2,x+w/2,z+d/2),-value if name!='Tree' else 0)


def clipped_box(x0,z0,x1,z1,r):
    return box(x0+r,z0+r,x1-r,z1-r).buffer(r,quad_segs=2)


def polyline(line,width,overhang):
    a,b=line.coords[-2:]
    length=dist(a,b)
    out=(b[0]+overhang*(b[0]-a[0])/length,b[1]+overhang*(b[1]-a[1])/length)
    return LineString([*line.coords[:-1],out]).buffer(width/2,cap_style='flat',join_style='round',quad_segs=6)


def court(i):
    # Keep the front tablet's sight line and leave both sides of the approach open.
    rect={1:(-8.95,-9.10,9.82,13.3),2:(-10.48,-9.56,4.12,13.86),3:(-5.73,-9.94,9.81,14.0)}[i]
    parts=[clipped_box(*rect,1.07)]
    if i==3:
        parts += [clipped_box(-5.5,11,-2.76,15.2,.42),locate(i,post,True).buffer(.88)]
    for line,w in local[i]:
        parts.append(polyline(line,w,.15))
    # A narrow shoulder carries each seat, lamp socket and tree grate, outside the travel lanes.
    base=union_all(parts)
    for name,x,z,val in fixtures(i):
        if name=='Shrub':
            continue
        extent=footprint(name,x,z,val)
        if base.contains(extent.buffer(.20)):
            continue
        pos=Point(x,z)
        r=1.27 if name=='Tree' else .66
        near=nearest_points(pos,base)[1]
        parts.append(extent.buffer(.31,quad_segs=3))
        if pos.distance(near)>.02:
            parts.append(LineString([near,pos]).buffer(r,quad_segs=3,cap_style='square'))
    area=union_all(parts,grid_size=.001).buffer(.48,quad_segs=4).buffer(-.48,quad_segs=4)
    if i==3:
        area=area.difference(locate(i,boundary.buffer(1.18),True))
        area=area.difference(locate(i,apron.buffer(-.14,join_style='mitre'),True))
    return set_precision(area,.002)


def review(i,area):
    world_area=locate(i,area)
    assert area.geom_type=='Polygon' and area.contains(pad) and area.contains(Point(0,-5.1))
    assert not world_area.intersects(curbs) and not world_area.intersects(gatePier)
    assert min(b.distance(world_area) for b in buildings)>2
    assert world_area.distance(boundary)>1.15
    assert walk.intersection(world_area).difference(walk.boundary.buffer(.19)).area<.005
    print('Court',i,'m2',round(area.area-pad.area,1),'road clearance',round(world_area.distance(curbs),2),
          'campus boundary',round(world_area.distance(boundary),2),'sidewalk seam m2',round(world_area.intersection(walk).area,2))
    for line,w in local[i]:
        end=locate(i,Point(line.coords[-1]))
        surface=walk if end.distance(apron)>1 else apron
        assert surface.boundary.distance(end)<.035, (i,xz(end),surface.boundary.distance(end))
        section=world_area.intersection(surface).intersection(end.buffer(w*.5+.12))
        assert section.area>.095*w, (i,xz(end),section.area)
        assert area.buffer(.01).covers(line)
    objects=[]
    path=union_all([line for line,w in local[i]])
    for item in fixtures(i):
        name,x,z,value=item
        shape=footprint(*item)
        if name!='Shrub':
            assert area.buffer(.002).contains(shape),(i,item,shape.difference(area).area)
        if name=='Tree':
            assert Point(x,z).distance(canopy)>value*.64,(i,item)
        assert shape.distance(Point(0,-5.1))>1.55 and shape.distance(structure)>.4,(item,shape.distance(structure))
        assert min([3]+[p.distance(shape) for p in objects])>.05,(i,item)
        assert shape.distance(path)>1.35,(i,item,shape.distance(path))
        if name!='Shrub':
            objects.append(shape)
    if i==3:
        assert locate(3,path).distance(post)>1.85
    print('  nearest furnishing to centreline',round(path.distance(union_all(objects)),3))
    return world_area


areas={i:court(i) for i in sites if i}
for i,area in areas.items():
    review(i,area)

def joint_points(i):
    junctions=[[(0,-6),(5.3,-6)],[(0,-6),(-6,-6),(-6,12)],[(0,-5.5),(4.75,-2.5),(5.3,11.5),(12.8,26.5)]]
    result=[(x,y,0) for x,y in junctions[i-1]]
    for line,w in local[i]:
        end=line.interpolate(line.length-.58)
        v,w=line.coords[-2:]
        result.append((*end.coords[0],degrees(atan2(w[1]-v[1],w[0]-v[0]))))
    return result


def polygons(geom):
    return [p for p in get_parts(geom) if p.geom_type=='Polygon' and p.area>1e-6]


def floor(i,area):
    from shapely.ops import substring
    items=list(fixtures(i))
    pits=union_all([footprint(*v) for v in items if v[0]=='Tree'])
    seats=union_all([footprint(*v).buffer(.28,join_style='mitre') for v in items if v[0] in ('Bench','Bin')])
    joints=joint_points(i)
    stops=union_all([affinity.rotate(box(x-.258,y-.258,x+.258,y+.258),ang) for x,y,ang in joints])
    # Thin raised bars terminate at the orientation pads, away from door rails and kerbs.
    # Node the shared first segment only once, despite floating point noise from the two rotations.
    ribbons=union_all([substring(line,0,line.length-.56) for line,w in local[i]],grid_size=.001)
    tactile=ribbons.buffer(.16,cap_style='flat',join_style='mitre').union(stops)
    bands=ribbons.buffer(.236,cap_style='flat',join_style='mitre').union(stops.buffer(.052,join_style='mitre'))
    assert tactile.distance(pits)>.6 and area.contains(tactile) and not tactile.intersects(pad)
    ribs=[]
    for seg in get_parts(ribbons):
        for shift in [-.105,-.035,.035,.105]:
            line=seg.offset_curve(shift,join_style='mitre')
            strip=line.buffer(.014,cap_style='flat',join_style='mitre').difference(stops.buffer(.014,join_style='mitre'))
            ribs.extend(polygons(strip))
    ribs=polygons(union_all(ribs,grid_size=.001))
    assert all(p.is_valid and not p.interiors for p in ribs)
    # Continuous paving substrate, separate materials share exact cut edges. UVs are in metres.
    surfaces={}
    free=set_precision(area,0).difference(pad).difference(pits)
    initial=free.area
    triangles=0

    def use(layer,region):
        nonlocal free,triangles
        # Snap the pattern, then keep intersections in double precision. Re-snapping the
        # remainder at each cut creates hairline overlaps on long diagonal joints.
        mask=set_precision(set_precision(region,.001),0).intersection(free)
        if mask.is_empty:
            return
        free=free.difference(mask)
        tris=surfaces.setdefault(layer,[])
        for p in constrained_delaunay_triangles(mask).geoms:
            if p.area<.000001:
                continue
            triangles+=1
            tris.append([list(point) for point in list(orient(p,1).exterior.coords)[:3]])

    def rim(region,width):
        return region.difference(region.buffer(-width,join_style='mitre'))

    use('grip',tactile)
    use('slate',bands)
    use('granite',rim(area,.145))
    use('slate',rim(area,.196))
    use('setts',rim(area,.576))
    use('granite',pad.buffer(.128,join_style='mitre'))
    use('slate',pad.buffer(.179,join_style='mitre'))
    use('setts',seats)
    # Granite panels at each approach end and a narrow transition at the front of the forecourt.
    for line,w in local[i]:
        for t in (1.37,1.61):
            cross=substring(line,line.length-t,line.length-t+.092)
            use('granite',cross.buffer(w*.5,cap_style='flat'))
    use('slabs',area)
    tiles=[Polygon(t) for tris in surfaces.values() for t in tris]
    actual=sum(tile.area for tile in tiles)
    assert abs(actual-initial)<.00001 and abs(union_all(tiles).area-actual)<.00001
    print('Ground triangles',triangles,'surface',round(actual,2))
    return dict(faces=surfaces,outer=list(area.exterior.coords),stops=joints,
                ribs=[list(orient(p,1).exterior.coords)[:-1] for p in ribs],
                items=items,site=sites[i])


def export():
    payload={str(i):floor(i,area) for i,area in areas.items()}
    # Site context is used only in the preview, never linked into the exported game model.
    context={}
    for i,area in areas.items():
        region=locate(i,area).buffer(55)
        context[str(i)]={name:[list(orient(p,1).exterior.coords)[:-1] for p in
                          constrained_delaunay_triangles(locate(i,shp.intersection(region),True)).geoms if p.area>.0001]
                        for name,shp in [('road',curbs),('slabs',walk),('sand',apron)]}
    (scratch/'courts.json').write_text(json.dumps(dict(courts=payload,context=context),
                                                       separators=(',',':')),encoding='utf8')


if __name__=='__main__':
    export()
