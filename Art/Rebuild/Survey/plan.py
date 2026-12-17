"""Author one metric plan for Blender and Unity. Geometry © OpenStreetMap contributors, ODbL 1.0.
Run with Python 3, Shapely 2.1+ and Pillow. See README.md for conventions.
"""
from pathlib import Path
import math, re, json, sys
from collections import defaultdict
from shapely import (Polygon, LineString, Point, box, union_all, get_parts, set_precision,
                     line_merge, constrained_delaunay_triangles, segmentize)
from shapely.ops import nearest_points
from shapely.geometry.polygon import orient
from shapely.affinity import rotate
from PIL import Image,ImageDraw,ImageFont
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
GAME=ROOT/'FeicuiCampus'
OUT=GAME/'Logs/Survey'
OUT.mkdir(parents=True,exist_ok=True)
WORLD=GAME/'Assets/FeicuiCampus/Scripts/World'
sys.path.insert(0,str(HERE.parent/'Site'))
from fit_site import xyz
from residence import Court
import streets, forecourts, jade_terrain
F=json.loads((HERE.parent/'Site/osm_feicui_reference.geojson').read_text('utf8'))['features']
shapes={}
for feat in F:
    g,t=feat['geometry'],feat['properties']; c=g['coordinates']
    ident=int(t['osm'].split('/')[1])
    if g['type']=='Polygon': obj=Polygon(list(map(xyz,c[0]))).buffer(0)
    elif g['type']=='LineString': obj=LineString(list(map(xyz,c)))
    else:continue
    shapes[ident]=(obj,t)
site=shapes[20701543][0]
lake=shapes[87494667][0]
island=shapes[89416274][0]
# Retain the original shore vertices, adding sample points along the long straight runs.
def ring(poly):return list(orient(poly,sign=-1).exterior.coords)[:-1]
shore=ring(segmentize(lake,4.5))
walk=orient(lake.buffer(7.5,quad_segs=6),sign=-1).exterior
# Follow the offset ring itself around sharp bays. The closest bank point is needed by planting.
trail=ring(segmentize(lake.buffer(7.5,quad_segs=6),4.5))
bank=[nearest_points(Point(p),lake.exterior)[1].coords[0] for p in trail]
plots={}; entries={}; courts={}; roofs={}
for id,data in re.findall(r'new CampusBuilding\("([^"]+)", "[^"]+", "[^"]+", (.*?), CampusBuildingKind', (WORLD/'CampusLayout.cs').read_text('utf8')):
    x,z,w,d,h,yaw=[float(n.strip('f ')) for n in data.split(',')]
    plots[id]=rotate(box(x-w*.5,z-d*.5,x+w*.5,z+d*.5),-yaw)
    if id.startswith('dorm-'):
        assert yaw == 0
        court=Court(id,w,d)
        mid=z+court.span*.5
        plots[id]=court.plot(x,z,roof=False)
        roofs[id]=court.plot(x,z)
        side=-1 if court.closed else 1
        courts[id]=[(x+side*(w/2-court.link_width-2.5),mid),(x-side*(w/2+4.0),mid)]
    angle=math.radians(yaw); dx,dz=-math.sin(angle),-math.cos(angle)
    entries[id]=[(x+dx*(d*.5+pad),z+dz*(d*.5+pad)) for pad in (0,9 if id=='library' else 4.6)]
# Keep both eastern courtyards open. The insertion point is the west door axis.
workshop=next(e for e in streets.load()[1] if e.type=='way' and e.id==330067535)
plots['innovation']=Polygon(workshop.poly[0][1])
assert plots['innovation'].exterior.distance(Point(entries['innovation'][0]))<.001
assert len(entries)==38 and len(courts)==13
for id,(poly,t) in shapes.items():
    if id in [324908686,325191848,1487843459,1488748974,1488748975] or 330067524<=id<=330067534:plots[str(id)]=poly
colleges=json.loads((HERE.parent/'Colleges/survey.json').read_text('utf8'))['buildings']
# College exports retain the inner rings of both OSM multipolygons. Use the exact
# same source here so paving can't cross a façade or swallow a light well.
for college in colleges:
    if college.get('relation'):
        plot=Polygon(college['outer'],college['holes'])
        assert plot.is_valid and len(plot.interiors)==1
        plots[str(college['relation'])]=plot
for k in entries:
    p=plots[k]
    for k2,q in plots.items():
        if k!=k2 and p.intersection(q).area>.1:raise ValueError(f'overlap {k}, {k2}')
    if p.distance(lake)<3:raise ValueError(f'wet plot: {k}')
    assert site.covers(p), f"Outside site: {k}"
facades=union_all(list(plots.values()))
tracks=union_all([box(x-w/2,y-h/2,x+w/2,y+h/2) for x,y,w,h in [(284,488,102,165),(513,488,102,165),(404,430,100,90),(-476,90,74,112),(-483,171,84,33)]])
pool=rotate(box(483.8,289.4,510.2,335.0),-.2104)
obstacles=union_all([facades,tracks,pool])
bridges=[((-72.053,-4.715),(-12.081,-5.226)),((-75.797,-149.268),(-24.295,-120.569)),((-51.5,-272.4),(-27.6,-259.9)),((-64,210),(-49,214))]
roadtypes={'unclassified':8.6,'service':5.6,'living_street':7.4}
routes=[];plazas=[];source=set()
def add(line,width,paved=False,key='link'):
    if line.length<1:return
    if line.distance(obstacles)<width*.5-.01 and paved:print('tight road',key,round(line.distance(obstacles),1),[k for k,p in plots.items() if line.distance(p)<width*.5])
    for v in get_parts(line.difference(obstacles.buffer(width/2+.15)).difference(lake.buffer(2.8+width/2))):
        if v.geom_type=='LineString' and v.length>1.3:
            routes.append((v,width,paved,key));source.add(key)
for key,(p,t) in shapes.items():
    if t['kind']!='path':continue
    kind=t.get('highway'); road=kind in roadtypes
    if p.length>2500 or p.distance(site)>10 or not isinstance(p,LineString):continue
    if p.is_ring and kind=='pedestrian':
        plazas.append(Polygon(p.coords).buffer(0));continue
    width=roadtypes.get(kind,{'pedestrian':5.0,'steps':4.5,'cycleway':4.0,'path':2.45}.get(kind,3.1))
    if t.get('name') in ('香樟东路','香樟西路','合欢路'):width=9.0
    if t.get('name') in ('入口','出口'):width=8.6
    if kind=='unclassified' and p.length<20:width=6.2
    if key==324909345:
        # Ease this one bend away from dormitory 5. The original OSM lines overlap
        # its SE corner once we account for street and sidewalk widths.
        def beside_court(x,z):
            weight=max(0.,min(1.,1.45-math.hypot(x+118.1,z-252.4)/23.))
            return (x+weight*1.35,z-weight*1.4)
        p=LineString([beside_court(x,z) for x,z in p.coords])
    if key==324909354:width=5.2
    if key==324909357:p=LineString([(341,483),(455,483)])
    if key==931362732:p=LineString([(162,563),(139,563)])
    if key==931362733:p=LineString([(206,487),(227,487)])
    if p.bounds[3]<-400 or p.bounds[0]>600:continue
    # Only the gate approaches actually cross the playable campus perimeter.
    clearance = site.buffer(-8.2) if road and (t.get('name')=='广玉兰路' or (p.bounds[0]>195 and (p.bounds[2]>545 or -35<p.bounds[1]<-22 and p.bounds[2]>445))) else site.buffer(18)
    add(p.intersection(clearance),width,road,key)
# Complete missing paths across the west playing fields, dormitories and at the forecourts.
for chain in [ [(-431,-4),(-273,-4),(-128,-4),(-72,-4.8)], [(-12,-4.8),(25,-5),(169,-6),(308,-9)],
    [(169,125),(169,173)],[(74,125),(74,116),(262,116),(262,125)],[(66,243),(167,253),(261,248),(284,236)],
    [(-18,315),(-16,290),(-18,271)],[(-60,249),(-49,279),(-16,290),(20,279),(38,252),(54,236)],
    [(-132,240),(-117,196),(-117,156),(-114,125),(-97,80),(-72,26),(-72,-5)],
    [(-102,-139),(-76.4,-149.4)], [(-193,-4),(-193,-59),(-127,-59),(-87,-85),(-81,-134),(-76.4,-149.4)],
    [(-273,130),(-184,130),(-125,130)], [(-430,239),(-352,239),(-347,249),(-273,249)],
    [(-430,277),(-430,239),(-430,211)], [(-355,277),(-275,277),(-195,277)],
    [(-261,179),(-261,291)], [(-262,195),(-211,195),(-204,191)],
    [(-41,563),(-41,328)], [(-109,484),(32,484)], [(-109,445),(-42,445)],
    [(-121,335),(-186,335),(-186,253)], [(-346,164),(-275,164)],
    [(-422,138),(-352,138)], [(-422,246),(-353,246)],
    [(-273,343),(-273,370),(-115,370),(-45,370)], [(-430,230),(-355,230),(-355,341)],
    [(-535,277),(-431,277)], [(-533,197),(-430,197),(-355,197)], [(-445,199),(-445,278)],
    [(-195,328),(-115,328),(-46,328)], [(-116,489),(-40,489)], [(-115,400),(32,400)],
    [(35,387),(135,387)],[(36,489),(160,489)],[(35,434),(152,434)],[(130,416),(133,484)],[(150,500),(150,478)],
    [(407,119.7292),(428.16,119.7292)],[(445,149),(515,149),(515,92),(449,92)],
    [(313,80),(409,80)],[(309,145),(409,145)],[(411,216),(510,216)],
    [(295,205),(318,205),(410,205)],[(272,266),(322,266),(411,266)],
    [(318,145),(318,205),(318,266)],[(411,340),(498.7,340),(542,340)],
    [(35,596),(35,611)],[(100,435),(100,476),(100,489)],
    [(53,467),(100,467)],[(65,467),(65,489)],[(84,467),(84,489)],
    [(56,389),(75,389),(116,389),(130,389)],
    [(311,24),(340,23),(410,21)], [(-274,-34),(-241,-34),(-196,-58)],
    [(-275,-115),(-245,-126),(-238,-145),(-238,-199),(-215,-221)],[(106,-140),(106,-104),(169,-104),(260,-104)],
    [(169,-60),(56,-60),(41,-55)],[(169,-60),(287,-60),(303,-46)],[(169,44),(61,44),(28,44)],[(169,44),(282,44),(313,44)],
    [(53,76),(169,76),(279,76)],[(53,76),(53,11),(53,-8)],[(281,77),(291,77),(291,-11)] ]:add(LineString(chain),4.0)
for path in courts.values():
    add(LineString(path),3.2)
    outer=Point(path[-1]); links=[]
    for road,*_ in routes[:-1]:
        q=nearest_points(outer,road)[1]
        line=LineString([outer,q])
        if line.length < 35 and line.distance(obstacles)>1.85:links.append(line)
    if links:add(min(links,key=lambda l:l.length),3.2)
# Surveyed external streets are kept separate from the campus loop. The old flat
# north frontage has been superseded by both directions of West Danxia Road.
city=streets.approach_roads(routes)
# MetroWalks.fbx contains the detailed paving. Share its centerlines with the
# map and planting checks without generating a second coplanar road surface.
metro=json.loads((HERE.parent/'Metro/WalkLinks.json').read_text('utf8'))['paths']
for walk_link in metro:
    if not walk_link['way']:continue
    road,width,_=next(r for r in city if walk_link['way'] in r[2])
    error=abs(road.distance(Point(walk_link['sidewalkEdge']))-width/2-2.2)
    assert error < .04, (walk_link['id'],'incorrect sidewalk edge',error)
for a,b in bridges:
    for p in (a,b):
        q=nearest_points(Point(p),walk)[1].coords[0]
        if math.dist(p,q)>1:add(LineString([p,q]),3.4)
# Share the complete porch axes with Blender. Extend across the local walk
# and onto the nearest main avenue, including where the avenue curves west.
targets=dict(Design=(-130,76.6),Lab01=(314,53.8),Lab02=(314,116.2),
             Lab03=(301,175.6),Lab04=(282,239),Lab05=(411,235),Food=(368,-28),
             CollegeA=(246,-184),CollegeB=(331,-87),Fitness=(543,340))
assert set(targets)=={c['model'] for c in colleges}
for college in colleges:
    name=college['model']
    add(LineString([college['approach'],targets[name]]),4.4)
    if name in ('Lab03','Lab04'):
        plazas.append(LineString([college['door'],college['ramp']]).buffer(5.8,cap_style='square'))
# Connect the walkable passenger lanes and the apron to the service road.
plazas.extend([box(143.5,572,199.5,607.5),box(148.5,547,155.5,578),box(187,545,196,578),
    box(50,463,102.5,472),box(98,439,102.5,470),box(54,386,132,394),
    box(49,481,138,500),box(481,335,515,344),box(-340,283,-286,291)])
# Always connect the door to a nearby traversable route instead of ending in grass.
links=[]
base_routes=routes.copy()
for name,(door,start) in entries.items():
    add(LineString([door,start]),4.6)
    options=[]
    for route,*_ in base_routes:
        q=nearest_points(Point(start),route)[1].coords[0]
        if math.dist(start,q)<.08 or math.dist(start,q)>85:continue
        line=LineString([start,q])
        if line.distance(obstacles)>1.5 and line.distance(lake)>4.8:options.append(line)
    if options:
        best=min(options,key=lambda p:p.length);add(best,3.6);links.append((name,round(best.length,1)))
    elif min(l.distance(Point(start)) for l,*_ in base_routes)<.1:links.append((name,0))
    else:print('no link',name)
# Route and ground cover share the same geometry. Triangulate road markings into the surface.
def union(items):return union_all(list(items),grid_size=.01)
roads=[(l,w,k) for l,w,a,k in routes if a]
asphalt=union(l.buffer(w/2,quad_segs=6) for l,w,k in roads)
avenues=union(l.buffer(w/2,quad_segs=6) for l,w,k in city)
assert avenues.intersection(facades).area < .02
side=union([asphalt.buffer(1.95,quad_segs=4),avenues.buffer(2.2,quad_segs=4)])
asphalt=union([asphalt,avenues])
paths=union(l.buffer(w/2,quad_segs=4) for l,w,a,k in routes if not a)
promenade=walk.buffer(1.65,quad_segs=5)
plazas.extend([box(145,493,154,501),box(-24,283,-7,294),box(102,143,234,182.5),box(-103,-164,-83,-120),box(49,483,138,496),box(346,488,460,509),box(146,-19,192,7),box(132,485,154,501)])
for key,(door,start) in entries.items():plazas.append(LineString([door,start]).buffer(4.2,cap_style='square'))
markings=[]
def arrow_poly(line,d):
    if d<2 or d>line.length-2:return None
    a,b=line.interpolate(d-1.2),line.interpolate(d+1.2)
    tx,tz=b.x-a.x,b.y-a.y
    n=math.hypot(tx,tz)
    if n<1e-6:return None
    tx/=n;tz/=n
    base=line.interpolate(d)
    pts=[(-1.62,-.105),(.30,-.105),(.30,-.46),(1.28,0),(.30,.46),(.30,.105),(-1.62,.105)]
    return Polygon([(base.x+u*tx-v*tz,base.y+u*tz+v*tx) for u,v in pts])
for l,w,key in roads:
    if w<7 or l.length<16 or l.bounds[3]>601 and l.bounds[2]-l.bounds[0]<16:continue
    for i in range(6,int(l.length)-4,7):
        a,b=l.interpolate(i),l.interpolate(i+3.25)
        if any(v!=l and v.distance(a)<u/2+2 for v,u,_ in roads):continue
        markings.append(LineString([a,b]).buffer(.077,cap_style='flat'))
    # Continuous edge lines just inside the curb on both sides of the carriageway.
    for sign in (-1,1):
        try: edge=l.offset_curve(sign*(w/2-.36),quad_segs=4,join_style='round')
        except Exception: continue
        for part in (get_parts(edge) if not edge.is_empty else []):
            if part.geom_type in ('LineString','MultiLineString') and part.length>4:
                markings.append(part.buffer(.056,cap_style='flat'))
    # Lane arrows on the wider avenues, kept clear of junctions.
    if w>=9 and l.length>48:
        for d in range(27,int(l.length)-22,47):
            base=l.interpolate(d)
            if any(v!=l and v.distance(base)<u/2+4.2 for v,u,_ in roads):continue
            poly=arrow_poly(l,d)
            if poly is not None:markings.append(poly)
for x,z,yaw in [(161.9,568,-2),(181.6,568,0),(159.8,513,-1),(182.8,514,0),(29,115,-2),(314,111,0),(-273,12,0),(-274,-17,0),(26,10,0),(308,-24,2),(123,125,90),(226,125,90),(274,375,90),(411,245,0),(-446,-15,90)]:
    for s in range(-4,5):markings.append(rotate(box(x+s*.88-.21,z-1.65,x+s*.88+.21,z+1.65),yaw,origin=(x,z)))
markings.extend(streets.paint(city,roads,arrow_poly))
# A stone seam bounds each sidewalk and lakeside gravel path. Pedestrian crossings cut the curb.
squares=forecourts.mapped()
levels=[('RoadMarking',.024,union(markings).intersection(asphalt)),('RoadAsphalt',.024,asphalt),*forecourts.paving(squares),
        ('RoadSetts',.045,union(plazas)),('RoadSetts',.044,paths),('RoadGranite',.059,asphalt.buffer(.17)),
        ('RoadWalkSlabs',.045,side),('LakeWalk',.052,promenade),('LakeEdge',.059,promenade.buffer(.17))]
# Keep two grass panels under the privet lettering, with the centre walk unobstructed.
mask=union([obstacles.buffer(.015),lake.buffer(3.3),box(-55,219,19,266),
            box(-33.2,276.45,-18.1,283.7),box(-13.9,276.45,1.2,283.7)])
triangles=defaultdict(list);areas={};seen_faces=set()
for mat,y,area in levels:
    area=set_precision(area,.01).difference(mask,grid_size=.01)
    # Use a single centimetre grid for both the cut and the accumulated mask.
    # A subsequent 2 cm snap can recreate an asphalt face beneath a lane marking.
    area=set_precision(area,.01)
    mask=union([area,mask]);actual=0
    for tri in constrained_delaunay_triangles(area).geoms:
        if tri.area<.00035: continue
        vertices=[(round(x,3),round(z,3),y) for x,z in list(orient(tri,1).exterior.coords)[:3]]
        key=tuple(sorted(vertices))
        assert key not in seen_faces, ('Duplicate ground triangle',mat,key)
        seen_faces.add(key)
        triangles[mat].append(vertices);actual+=tri.area
    assert abs(area.area-actual)<.4,(area.area,actual)
    areas[mat]=round(areas.get(mat,0)+actual,1)
jade=jade_terrain.water()
assert jade.distance(site)>3.25 and jade.distance(asphalt)>3.25
west=jade_terrain.basin(jade)
(OUT/'surface.json').write_text(json.dumps(dict(shore=shore,island=ring(island),meshes=triangles,jadeTerrain=west),separators=(',',':')),'utf8')
# Code generation retains OSM way IDs for inspection in the game source.
def vec(p):return 'new Vector2(%.3ff, %.3ff)'%tuple(p)
def array(name,points):
    return '        internal static readonly Vector2[] '+name+' =\n        {\n'+'\n'.join('            '+', '.join(map(vec,points[i:i+4]))+',' for i in range(0,len(points),4))+'\n        };\n'
cs='''// Generated by Art/Rebuild/Survey/plan.py. © OpenStreetMap contributors, ODbL 1.0.
using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusOsmShoreline
    {
'''
# Use the same polygons for plant exclusion and the in-game plan. Keep all holes.
def rings(name,paths):
    lines=['        internal static readonly Vector2[][] '+name+' =','        {']
    for k,path in paths:
        lines.append('            // OSM relation '+str(k))
        lines.append('            new Vector2[] { '+', '.join(map(vec,path))+' },')
    return '\n'.join(lines+['        };',''])
cs+=rings('PedestrianSquares',[(k,ring(p)) for k,p in squares.items()])
cs+=rings('PedestrianBeds',[(k,list(inner.coords)[:-1]) for k,p in squares.items() for inner in p.interiors])
for key,points in [('Boundary',ring(site)),('Outer',shore),('Island',ring(island)),('Bank',bank),('Promenade',trail)]:cs+=array(key,points)
cs+='        internal static readonly CampusRoute[] Routes =\n        {\n'
for l,w,a,k in routes:cs+=f'            new CampusRoute({w}f, {str(a).lower()}, '+', '.join(map(vec,l.coords))+f'), // {k}\n'
cs+='        };\n        internal static readonly CampusRoute[] CityRoutes =\n        {\n'
for (l,w,ids),(name,_,_) in zip(city,streets.STREETS,strict=True):
    cs+=f'            new CampusRoute({w}f, true, '+', '.join(map(vec,l.coords))+f'), // {name} '+', '.join(map(str,ids))+'\n'
cs+='        };\n        internal static readonly string[] CityNames = { '+', '.join(json.dumps(name,ensure_ascii=False) for name,_,_ in streets.STREETS)+' };\n'
cs+='        internal static readonly CampusRoute[] MetroWalks =\n        {\n'
for walk_link in metro:
    cs+=f"            new CampusRoute({walk_link['width']}f, false, "+', '.join(map(vec,walk_link['points']))+f"), // {walk_link['id']}\n"
cs+='        };\n    }\n}\n';(WORLD/'CampusOsmShoreline.cs').write_text(cs,'utf8',newline='\n')
stats={'sourceFeatures':len(F),'waysUsed':sum(isinstance(i,int) for i in source),'segments':len(routes),'roadMetres':round(sum(l.length for l,w,k in roads)),'shoreMetres':round(lake.length),'jadeHectares':round(jade.area/10000,2),'jadePlayableHectares':round(jade.intersection(box(-702,-690,702,690)).area/10000,2),'siteHectares':round(site.area/10000,2),'lakeHectares':round((lake.area-island.area)/10000,2),'cityRoadMetres':round(sum(l.length for l,w,k in city)), 'cityWays':sum(len(k) for l,w,k in city),'pedestrianRelations':list(squares),'citySegments':len(city),'metroWalks':len(metro),'buildingsWithInteriors':len(entries)+len(colleges),'campusBuildings':len(entries),'collegeBuildings':len(colleges),'entranceLinks':len(links)+len(colleges),'externalDoors':len(entries)+len(colleges)+1,'surfaceSquareMetres':areas,'triangles':sum(map(len,triangles.values()))}
print(stats);(HERE/'survey.json').write_text(json.dumps(stats,indent=2)+'\n','utf8')
# A north-up printable check plan; all shapes below come from the live scene inputs.
S=2;im=Image.new('RGB',(1420*S,1500*S),'#f4f2eb');draw=ImageDraw.Draw(im)
def px(x,z):return int((x+720)*S),int((704-z)*S)
def font(n):return ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',n*S)
def poly(p,color):
    for g in get_parts(p):
        if g.geom_type!='Polygon':continue
        draw.polygon([px(*v) for v in g.exterior.coords],color)
        for hole in g.interiors:draw.polygon([px(*v) for v in hole.coords],'#e0ead4')
def label(x,z,name,n=15):draw.text(px(x,z),name,'#1f3b40',font(n),anchor='mm',stroke_width=S,stroke_fill='#f4f2eb')
poly(jade.intersection(box(-702,-690,702,690)),'#6fadb8');poly(site,'#e0ead4');poly(pool,'#66b4cd');poly(tracks,'#97c3a2');poly(lake,'#6fadb8');poly(island,'#93b786')
for mat,faces in triangles.items():
    for face in faces:draw.polygon([px(x,z) for x,z,_ in face],{'RoadAsphalt':'#7c9194','RoadGranite':'#adbab7','RoadSetts':'#f5f0e2','RoadTerracotta':'#d8875c'}.get(mat,'#fffbee'))
for walk_link in metro:draw.line([px(*p) for p in walk_link['points']],fill='#9bb4b8',width=4*S)
for a,b in bridges:draw.line((px(*a),px(*b)),fill='#a47444',width=4*S)
for k,v in plots.items():poly(roofs.get(k,v),'#738998' if k.startswith('dorm') else '#bf8768' if k.startswith('teach') else '#647579' if k.isdigit() else '#bd9c6b')
for k in entries:
    if k.startswith('dorm'):label(entries[k][0][0],entries[k][0][1]+7.5,str(ord(k[-1])-96),11)
    if k.startswith('teach'):label(*plots[k].centroid.coords[0],{'a':'1','b':'2','c':'3'}.get(k[6:],k[6:]),11)
for x,z,text in [(-635,-485,'翡翠湖'),(-161,-222,'图书馆广场'),(79,-350,'南湖广场'),(171,590,'北门'),(-313,312,'三至五食堂'),(-312,361,'学生浴室'),(-75,416,'生活区'),
    (93,533,'一、二食堂'),(74,451,'生活服务'),(93,413,'综合南楼'),(403,534,'体育馆'),(-475,88,'西操场'),
    (-215,70,'建艺馆'),(-163,-137,'图书馆'),(-18,250,'东风广场'),(-46,110,'励人湖'),(-42,-4,'白鹭桥'),(-44,-153,'图书馆东桥'),
    (165,210,'翡翠科教楼'),(455,124,'工培中心'),(167,-166,'教学区'),(-576,-1,'西门'),(465,21,'东门'),
    (132,-410,'南门'),(474,640,'丹霞西路'),(607,280,'翡翠路'),(306,-614,'锦绣大道'),(-597,135,'环翠路'),
    (497,310,'泳池'),(500,353,'体测中心'),(366,-56,'食品学院'),(279,-205,'工训 A'),(333,-114,'工训 B')]:label(x,z,text)
for i,(x,z) in enumerate([(370,54),(370,116),(366,175),(366,238),(467,235)],1):label(x,z,f'实验 {i}',12)
for i,(x,z) in enumerate([(240.265,-455.644),(132.8,-536.6),(183.971,-397.578)],1):
    draw.ellipse([px(x-4,z+4),px(x+4,z-4)],fill='#248884')
    label(x+33,z,f'地铁 {i} 口',12)
draw.rounded_rectangle((42*S,22*S,474*S,112*S),radius=7*S,fill='#f4f2eb')
draw.text((62*S,36*S),'翡翠湖校区    /    场景总平面',font=font(28),fill='#143d42');draw.text((64*S,86*S),'HEFEI UNIVERSITY OF TECHNOLOGY     •     FEICUI CAMPUS     /     01',font=font(12),fill='#40666c');label(653,650,'N ↑',21)
draw.line((px(460,-635),px(660,-635)),fill='#28505a',width=S*4);label(560,-660,'0                    100                  200 m',12)
draw.text((62*S,1434*S),'地图数据 © OpenStreetMap contributors  ·  ODbL 1.0    /    游戏建模示意，部分建筑与步道为估计位置',fill='#30575a',font=font(14))
im.resize((2130,2250),Image.Resampling.LANCZOS).save(ROOT/'Previews/Survey/CampusPlan.png');im.resize((994,1050),Image.Resampling.LANCZOS).save(OUT/'plan-check.png')
