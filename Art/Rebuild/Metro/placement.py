"""Offline placement audit and illustration. Run after verify_metro.py -- --site.
No edits to the survey, game map or existing Unity assets.
"""
from pathlib import Path
from math import ceil, dist
import json
import re
import sys
from PIL import Image, ImageDraw, ImageFont
from shapely import affinity, union_all
from shapely.geometry import Polygon, Point, LineString, box
from shapely.ops import substring

sys.dont_write_bytecode = True
from palette import PROJECT, HERE
research=HERE.parent/'Survey/research'
sys.path.insert(0,str(research))
import survey_geo

world=PROJECT/'FeicuiCampus/Assets/FeicuiCampus/Scripts/World'
coverage=json.loads((PROJECT/'FeicuiCampus/Logs/FrogPass/MetroStudy/coverage.json').read_text('utf8'))
source=(world/'CampusMetro.cs').read_text('utf8')
shore=(world/'CampusOsmShoreline.cs').read_text('utf8')
gates=(world/'CampusSitePlan.cs').read_text('utf8')
assert 'new CampusGate("南门", At(137, -413), -52, 18f)' in gates
seed=json.loads((research/'raw/highways.json').read_text('utf8'))
newer=json.loads((research/'raw/osm_highways.json').read_text('utf8'))
nodes={e['id']:e for e in seed['elements'] if e['type']=='node'}
ways={e['id']:LineString(survey_geo.Element(e).lines[0]) for e in newer['elements']
      if e['type']=='way' and 'highway' in e['tags'] and 'geometry' in e}
all_els={e.id:e for e in survey_geo.load()[1]}
plaza=Polygon(all_els[4625688].lines[0])
boundary=Polygon([(float(x),float(z)) for x,z in re.findall(
    r'Vector2\(([-.\d]+)f, ([-.\d]+)f\)',shore.split('Boundary =')[1].split('};')[0])])
anchors={k:(float(x),float(z)) for k,x,z in re.findall(r'Vector3 (\w+) = new\(([-.\d]+)f, 0f, ([-.\d]+)f\);',source)}
sites=[(*anchors['Exit'+i],float(yaw)) for i,yaw in re.findall(r'Place\((\d), Exit\1, ([-.\d]+)f\)',source)]
assert len(sites)==3
assert 'SouthGateSign, Quaternion.Euler(0, -17f, 0)' in source
sites.append((*anchors['SouthGateSign'],-17))


def plan(name):
    return union_all([Polygon(t) for t in coverage[name] if Polygon(t).area>1e-5])


def envelope(name):
    a,b=coverage[name]
    return box(*a[:2],*b[:2])


def place(shape,site):
    x,z,yaw=site
    return affinity.translate(affinity.rotate(shape,-yaw,origin=(0,0)),x,z)


def fence_segments():
    # Match CampusEnvironment.Boundary() and the south opening in CampusGateModels.InOpening().
    points=list(boundary.exterior.coords)
    for a,b in zip(points,points[1:]):
        line=LineString([a,b])
        if line.distance(Point(160,-410))>100:
            continue
        for k in range(0,ceil(line.length),6):
            seg=LineString([line.interpolate(k),line.interpolate(min(k+6,line.length))])
            xl,zl,xr,zr=affinity.rotate(affinity.translate(seg,-137,413),-52,origin=(0,0)).bounds
            if xl<=26.7 and xr>=-26.7 and zl<=5.5 and zr>=-5.5:
                continue
            # Fence FBX x = ±0.34, y = -0.335 .. 6.0. This includes its end posts and collider.
            yield seg.buffer(.49)


land=plan('Site/CampusTerrain')
roads=plan('Roads/CampusRoadNetwork')
sidewalk=plan('Sidewalk')
street=plan('CarriagewayAndKerbs')
walk=plan('Roads/CampusLakesideWalk')
district=plan('Site/District')
fence=union_all(list(fence_segments()))
gate=(137,-413,-52)
apron=place(box(-11.5,-15,11.5,10),gate)
pillars=union_all([place(box(8.75,-2.7,13.45,2.7),gate),place(box(13.25,-.75,26.2,2.1),gate),
                   place(box(27.9,3.5,29,4.7),gate)])
parts=[place(envelope('MetroPavilion' if i!=3 else 'MetroWalk'),s) for i,s in enumerate(sites)]
core=union_all([box(-2.45,-.25,2.45,9.3),box(2.3,-.31,3.38,.33),box(-2.04,-1.55,2.04,-.22)])
post=place(box(-.24,-.22,.24,.22),sites[3])
links=json.loads((HERE/'WalkLinks.json').read_text('utf8'))['paths']
assert len(links)==7
courts=[]
for i,site in enumerate(sites[:3],1):
    key='Court'+str(i)
    for suffix in ('','Ribs','Dots','Grilles'):
        tris=[Polygon(t) for t in coverage[key+suffix]]
        layer=union_all(tris)
        assert abs(sum(p.area for p in tris)-layer.area)<.00005
        if not suffix:
            area=place(layer,site)
    assert land.covers(area) and area.distance(street)>1.85
    assert min(area.distance(g) for g in [pillars,fence,plaza,district,walk])>.65
    assert area.intersection(parts[i-1]).area<.001
    courts.append(area)
    print(key,'to street / fence / district / piers',[round(area.distance(g),3) for g in [street,fence,district,pillars]])
for link in links:
    area=courts[link['exit']-1]
    line=LineString(link['points'])
    end=Point(link['sidewalkEdge'])
    width=link['width']
    base=sidewalk if link['way'] else apron
    error=end.distance(base.boundary)
    seam=area.intersection(base).intersection(end.buffer(width*.5+.12)).area
    assert area.buffer(.001).covers(line) and error<.01 and .13*width<seam<.17*width
    print(link['id'],'length / endpoint deviation / joint area',round(line.length,3),round(error,5),round(seam,3))
route=LineString(next(link['points'] for link in links if link['id']=='SouthGate'))
front=route.project(Point(sites[3][:2]))
print('From the guide to exit 3 landing',round(substring(route,0,front).length,2),'m')
for shape in [fence,post,pillars,place(core,sites[2]),street]:
    assert route.distance(shape)>1.7

original=[]
for i,part in enumerate(parts):
    if i<3:
        item=nodes[8570567784+i]
        assert item['tags']['ref']==str(i+1) and item['tags']['railway']=='subway_entrance'
        xy=survey_geo.xyz(item['lon'],item['lat'])
        original.append(xy)
        assert dist(xy,sites[i][:2])<(.002 if i!=1 else 10.58)
    gaps=[shape.distance(part) for shape in (boundary,roads,walk,district,apron,pillars,plaza)]
    distance,key=min((way.distance(part),k) for k,way in ways.items())
    print(i+1,'boundary / roads / lake walk / district / apron / piers / plaza',
          [round(d,2) for d in gaps], 'nearest way',key,round(distance,2))
    assert land.covers(part) and roads.disjoint(part) and distance>6
    assert min(gaps[:1]+gaps[2:])>1.5

# This graphic is for placement review only. It is never imported into the game.
ink='#142E39'
green='#21624F'
mint='#DEF0DE'
gold='#C27930'
blue='#1C6B9A'
paper='#F6F6F1'
size=2
img=Image.new('RGB',(1780*size,1110*size),paper)
pen=ImageDraw.Draw(img)


def label(x,y,s,r=21,color=ink,anchor='lt',bg=None):
    f=ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc',size*r)
    pen.text((round(x*size),round(y*size)),s,font=f,anchor=anchor,fill=color,
             stroke_width=2*size if bg else 0,stroke_fill=bg)


def view(left,top,w,h,x0,z1,k):
    clip=box(x0,z1-h/k,x0+w/k,z1)
    def xy(x,z):
        return left+(x-x0)*k, top+(z1-z)*k
    def draw(shape,color,width=1):
        shape=shape.intersection(clip)
        def part(g):
            if g.is_empty:
                return
            if hasattr(g,'geoms'):
                for p in g.geoms:
                    part(p)
                return
            if g.geom_type in ('Polygon','LineString'):
                coords=g.exterior.coords if g.geom_type=='Polygon' else g.coords
                points=[tuple(round(a*size) for a in xy(*v)) for v in coords]
                if g.geom_type=='Polygon':
                    pen.polygon(points,fill=color)
                else:
                    pen.line(points,fill=color,width=max(1,round(width*size)),joint='curve')
        part(shape)
    draw(clip,'#EBEEE8')
    draw(boundary,mint)
    draw(district,'#D2D6D2')
    draw(sidewalk,'#D1CEC0')
    draw(street,'#B2C1C5')
    draw(apron,'#D1C7AD')
    draw(fence,'#62806F')
    for x in (-1,1):
        draw(place(box(9*x,-2.45,13.2*x,2.45),gate),'#875840')
        draw(place(box(13.3*x,-.6,25.8*x,1.9),gate),'#59878A')
    for i,s in enumerate(sites[:3]):
        draw(courts[i],'#AED4C3')
        draw(parts[i],'#97B997')
        draw(place(core,s),green)
        draw(place(LineString([(0,0),(0,-2.95)]),s),'#F4E184',3)
    draw(parts[3],gold)
    for link in links:
        draw(LineString(link['points']),blue,3.2)
        draw(Point(link['sidewalkEdge']).buffer(.56 if k>7 else 1.38),blue)
    label(left+w-34,top+15,'N',20,green,'mt')
    x,y=left+w-34,top+41
    pen.polygon([((x+dx)*size,(y+dy)*size) for dx,dy in ((0,0),(-9,28),(0,22),(9,28))],green)
    d=20 if k<7 else 5
    x,y=(left+w-90 if k>7 else left+26),top+h-24
    pen.line((x*size,y*size,(x+d*k)*size,y*size),ink,4*size)
    label(x,y-26,str(d)+' m',16)
    return xy,draw


label(48,32,'工大翡翠湖校区站   /   地面站口与南门步行核对',36)
label(1732,43,'3 号线     ·     HEFEI     /     2026.12',21,green,'rt')
label(48,106,'01    路网与站口   ·   蓝点为七处铺装接点',23,green)
label(926,106,'02    南门同侧放大   ·   沿校界接至 3 号口',23,green)
xy,plot=view(48,158,834,843,49,-337,3.46)
for i,pt in enumerate(original):
    if i==1:
        plot(LineString([pt,sites[i][:2]]),gold,3)
        plot(Point(pt).buffer(1.65),gold)
    x,y=xy(*sites[i][:2])
    label(x+18,y-18 if i!=1 else y-45,str(i+1)+' 号口',23,green,bg=paper)
label(*xy(144,-549),'原点   Δ 10.57 m',18,gold,bg=paper)
label(*xy(78,-369),'合肥工业大学',23,green)
label(*xy(95,-422),'南门',23,'#70462F',bg=paper)
center=all_els[3473112198].point
plot(Point(center).buffer(1.8),ink)
label(*xy(181,-453),'地下站心',17,ink,bg=paper)
label(*xy(77,-493),'翡翠路',21,bg=paper)
label(*xy(239,-516),'锦绣大道',20,bg=paper)
xy,plot=view(926,158,806,483,126,-381,9.62)
label(*xy(130,-394),'校内',18,green)
label(*xy(144,-389),'南门翼墙',18,ink,bg=mint)
label(*xy(135,-416),'南门',19,'#70462F',bg=paper)
label(*xy(152,-404),'导向牌',18,gold,bg=paper)
label(*xy(160,-418),'沿围栏侧步行约 40 m',18,blue,bg=paper)
label(*xy(187,-401),'3 号口',20,green,bg=paper)
label(926,684,'03    游戏锚点   /   X 向东，Z 向北，单位为米',23,green)
for i,(x,z,yaw) in enumerate(sites):
    y=744+47*i
    label(927,y,['1 号口','2 号口','3 号口','步行牌'][i],21,green if i!=3 else gold)
    label(1066,y,f'{x:.3f}    /    {z:.3f}',21)
    label(1348,y,f'Yaw  {yaw:.1f}°',20)
    label(1510,y,['原点','向西北移 10.57 m','原点','南门铺地外'][i],19,ink)
label(926,949,'浅绿为站口铺地，深绿为站棚，灰蓝为车道和路缘，米色为人行道。',18)
label(926,982,'蓝线为接驳中心线。六处接人行道，一处接南门前石材铺地。',18)
label(48,1052,'© OpenStreetMap contributors  ·  ODbL 1.0    /    2026-12-16 UTC     ·     以现有南门、道路及地形核对，站棚尺寸及朝向为估算。',18,green)
img.resize((1780,1110),Image.Resampling.LANCZOS).save(HERE/'Placement.png')
