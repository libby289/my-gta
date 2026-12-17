"""Compare gameplay block outlines to the bundled OSM data. Does not measure accuracy on site."""
import json
from pathlib import Path
import re

from PIL import Image, ImageDraw, ImageFont
from shapely import Polygon, LineString, union_all
from research.survey_geo import load
from residence import Court, OSM_IDS

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
WORLD=ROOT/'FeicuiCampus/Assets/FeicuiCampus/Scripts/World'


def audit():
    snapshot={e.id:e for e in load()[1] if e.id in OSM_IDS}
    layout=(WORLD/'CampusLayout.cs').read_text('utf8')
    matches=re.findall(r'new CampusBuilding\("(dorm-[a-m])", "[^"]+", "[^"]+", (.*?), CampusBuildingKind.Residence',layout)
    blocks={k:[float(v.strip(' f')) for v in fields.split(',')] for k,fields in matches}
    assert len(blocks)==len(OSM_IDS)==13
    roads=[]
    routes=(WORLD/'CampusOsmShoreline.cs').read_text('utf8')
    for width,points in re.findall(r'new CampusRoute\(([.\d]+)f, true, (.*)\), //',routes):
        line=LineString([(float(x),float(z)) for x,z in re.findall(r'new Vector2\(([-.\d]+)f, ([-.\d]+)f\)',points)])
        roads.append(line.buffer(float(width)*.5))
    asphalt=union_all(roads)
    models=[]
    intersections=total=0
    results=[]
    for i,(key,ident) in enumerate(zip(sorted(blocks),OSM_IDS,strict=True)):
        e=snapshot[ident]
        ref=Polygon(e.poly[0][1],[p for sign,p in e.poly if sign<0])
        x,z,w,d,h,yaw=blocks[key]
        assert yaw==0
        court=Court(key,w,d)
        game=court.plot(x,z)
        solid=court.plot(x,z,roof=False)
        assert ref.is_valid and game.is_valid and solid.is_valid
        assert len(ref.interiors)==len(game.interiors)==(1 if court.closed else 0)
        assert game.intersection(asphalt).area < .001,(key,"asphalt overlap")
        assert all(game.distance(q)>0 for _,q in models),(key,'other residence')
        mid=z+court.span*.5
        sign=1 if court.closed else -1
        assert LineString([(x,mid),(x+sign*(w*.5+3),mid)]).distance(solid)>2.5
        overlap=ref.intersection(game).area
        whole=ref.union(game).area
        intersections+=overlap
        total+=whole
        results.append(dict(number=i+1,osm=f"{e.type}/{ident}",gameKey=key,
            sourceArea=round(ref.area,1),modelArea=round(game.area,1),
            intersectionOverUnion=round(overlap/whole,5),
            centroidDeltaMetres=round(ref.centroid.distance(game.centroid),2),
            distanceToCarriageway=round(game.distance(asphalt),2)))
        models.append((ref,game))
    report=dict(attribution='© OpenStreetMap contributors / ODbL 1.0',
        description='Simplified roof plans from residence.py against the supplied OSM snapshot, excluding balconies and canopies. Not survey accuracy.',
        combinedIntersectionOverUnion=round(intersections/total,5),
        residences=results)
    (HERE/'residences.json').write_text(json.dumps(report,indent=2,ensure_ascii=False)+'\n','utf8')
    return results,models


def render(results,models):
    image=Image.new('RGB',(1800,1368),'#F7F6F1')
    draw=ImageDraw.Draw(image)
    def font(n):return ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',n)
    def text(x,y,s,size=24,c='#143646'):draw.text((x,y),s,font=font(size),fill=c)
    text(69,43,'翡翠湖校区    /    13 栋学生公寓平面复核',42)
    text(71,116,'以相同坐标和比例叠放两份轮廓，数字为交集面积除以并集面积（IoU）。',25,'#46606A')
    for i,((source,model),row) in enumerate(zip(models,results,strict=True)):
        x=69+(i%5)*340
        y=196+(i//5)*348
        draw.rounded_rectangle((x,y,x+307,y+315),13,'#FFFFFF')
        text(x+19,y+11,f"{i+1} 号公寓",23)
        text(x+201,y+11,f"{100*row['intersectionOverUnion']:.1f}%",22,'#157367')
        for geometry,fill,edge in [(source,'#A0D8C7','#197768'),(model,None,'#B35627')]:
            def pixel(coord):
                return (round(x+154+(coord[0]-source.centroid.x)*3.21),round(y+169-(coord[1]-source.centroid.y)*3.21))
            draw.polygon(list(map(pixel,geometry.exterior.coords)),fill,edge,width=3)
            for inner in geometry.interiors:
                draw.polygon(list(map(pixel,inner.coords)),'#FFFFFF' if fill else None,edge,width=3)
        text(x+20,y+277,f"形心相距 {row['centroidDeltaMetres']:.2f} 米",19,'#62777F')
    x=1090
    text(x,934,'■  OpenStreetMap 建筑轮廓',28,'#197768')
    text(x,990,'□  游戏模型的主体轮廓',28,'#B35627')
    text(x,1067,'5 号楼在弯道处为车道和铺装留出空间。',22)
    text(x,1113,'13 号楼向西开口，楼号为位置推断。',22)
    text(x,1159,'本图不衡量楼高、外立面或现场精度。',22)
    text(70,1282,'地图数据 © OpenStreetMap contributors  ·  ODbL 1.0     /     北向上，墨绿色含内院边界，橙色不含阳台和雨棚。',20,'#426269')
    image.save(ROOT/'Previews/Survey/Residences.png')


if __name__=='__main__':
    results,models=audit()
    for v in results:
        print(v['number'],v['intersectionOverUnion'],v['centroidDeltaMetres'],v['distanceToCarriageway'])
    render(results,models)
