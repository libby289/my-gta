"""Read a wider OSM extract and record the oriented footprints used for the horizon."""
import json, math, sys, xml.etree.ElementTree as ET
from pathlib import Path
from shapely.geometry import Polygon
from PIL import Image, ImageDraw
import random
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Site'))
from fit_site import xyz
osm=ET.parse(sys.argv[1]).getroot()
ns={n.get('id'):xyz((float(n.get('lon')),float(n.get('lat')))) for n in osm.findall('node')}
site=Polygon(list(map(xyz,json.loads((HERE.parent/'Site/osm_feicui_reference.geojson').read_text('utf8'))['features'][0]['geometry']['coordinates'][0])))
blocks=[]
for way in osm.findall('way'):
    t={tag.get('k'):tag.get('v') for tag in way.findall('tag')}
    if not t.get('building') or t.get('building')=='no':continue
    points=[ns[n.get('ref')] for n in way.findall('nd')]
    if len(points)<4 or points[-1]!=points[0]:continue
    q=Polygon(points).buffer(0)
    if q.area<90 or q.distance(site)>780:continue
    m=q.minimum_rotated_rectangle
    if m.distance(site)<28:continue
    coords=list(m.exterior.coords);x,z=m.centroid.coords[0];w=math.dist(*coords[:2]);d=math.dist(*coords[1:3])
    if max(w,d)>180 or min(w,d)<5:continue
    yaw=round(math.atan2(coords[1][1]-coords[0][1],coords[1][0]-coords[0][0]),5)
    blocks.append([int(way.get('id')),round(x,2),round(z,2),round(w,2),round(d,2),yaw,t['building']])
print(len(blocks))
(HERE/'district.json').write_text(json.dumps({'source':'© OpenStreetMap contributors / ODbL 1.0','fields':'way,east,north,width,depth,radians,building','blocks':blocks},ensure_ascii=False,separators=(',',':'))+'\n','utf8')
# Tiled painted facade. Windows occupy separate bays, with jambs, sills and recessed balcony bands.
r=random.Random(21)
im=Image.new('RGB',(512,512),'#dbd6ca');pen=ImageDraw.Draw(im)
for y in range(0,512,64):
    pen.rectangle((0,y,511,y+5),'#b6b2ad');pen.line((0,y+6,511,y+6),'#fcfaf6',2)
    for x in range(0,512,64):
        pen.rectangle((x+1,y+8,x+61,y+62),r.choice(['#dedbd0','#e3dfd2','#d4d1c6']))
        pen.rectangle((x+9,y+15,x+53,y+51),'#716d69');pen.rectangle((x+11,y+17,x+51,y+49),r.choice(['#536675','#6c848a','#a4b2b3','#475765','#40535f']))
        pen.rectangle((x+11,y+17,x+51,y+21),'#405565');pen.line((x+31,y+16,x+31,y+50),'#b6b6ab',2)
        pen.rectangle((x+7,y+52,x+55,y+54),'#eeeae4');pen.rectangle((x+7,y+55,x+55,y+57),'#a6a295')
        if x%256==0:
            pen.rectangle((x+5,y+39,x+58,y+53),'#a3a8a8');pen.line((x+5,y+40,x+58,y+40),'white',2)
            for u in range(x+5,x+58,6):pen.line((u,y+39,u,y+51),'#605e59')
im.save(HERE.parents[2]/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Site/Neighborhood.png')
