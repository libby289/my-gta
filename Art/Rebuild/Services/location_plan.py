"""Draw a plan for the map maintainer using the same archive and measured FBX bounds as the audit."""
from pathlib import Path
import json
import sys
from PIL import Image, ImageDraw, ImageFont
sys.dont_write_bytecode=True
import check_sites as geo

here=Path(__file__).resolve().parent
fonts=Path("C:/Windows/Fonts")
body=Image.new("RGB",(1780,1270),"#FCFBF5")
d=ImageDraw.Draw(body)
ink="#183C40"
muted="#4E6769"
background="#F2F4EA"
gold="#C28030"
outline="#73958A"
green="#166958"
blue="#216582"
red="#9D5730"


def text(draw,xy,s,sz,c=ink,bold=False,anchor="lm"):
    font=ImageFont.truetype(str(fonts/("msyhbd.ttc" if bold else "msyh.ttc")),sz)
    draw.text(xy,s,font=font,fill=c,anchor=anchor)


def pt(x,z):
    return (round((x-25)*8),round((502-z)*8))


def box(coords,fill,line=None,thick=2):
    a,b,c,e=coords
    g.rectangle([pt(a,e),pt(c,b)],fill,line,width=thick)


def symbol(draw,p,col):
    x,y=p
    draw.ellipse((x-8,y-8,x+8,y+8),fill="#FFFDF4",outline=col,width=4)


def dashed(draw,a,b,colour):
    dist=max(1,round(geo.math.dist(a,b)))
    for i in range(0,dist,13):
        draw.line([tuple(x+(y-x)*min(j/dist,1) for x,y in zip(a,b)) for j in (i,i+7)],colour,2)


plan=Image.new("RGB",(1144,1024),background)
g=ImageDraw.Draw(plan)
for x in range(30,170,10):
    g.line((pt(x,370),pt(x,505)),"#E3E9DB",1)
for z in range(380,510,10):
    g.line((pt(25,z),pt(170,z)),"#E3E9DB",1)
for a,b,r,road in geo.routes():
    g.line((pt(*a),pt(*b)), "#B9BEB6" if road else "#D9D4C4",width=round(r*16))
for x,z,width,depth,title in [
        (74,451,48,24,""),(93,414,75,40,"综合服务南楼"),(119,467,18,27,"游客中心"),
        (91,535,81,70,"")]:
    box((x-width/2,z-depth/2,x+width/2,z+depth/2),"#D1DED7","#758E89")
    if title:
        text(g,pt(x,z),title,20 if width>25 else 17,muted,True,"mm")
text(g,pt(74,444),"综合服务北楼",19,muted,True,"mm")
text(g,pt(97,487),"一食堂广场",18,muted,False,"mm")
# The two 13.4 m wide approaches and their threshold centres.
for x,z,s in [(74,463,1),(93,394,-1)]:
    box((x-6.7,min(z,z+s*7.3),x+6.7,max(z,z+s*7.3)),"#E9CE9D",None)
    g.line((pt(x-1.2,z),pt(x+1.2,z)),red,7)
    g.polygon([pt(x-1.2,z+s*3.4),pt(x+1.2,z+s*3.4),pt(x,z+s*1.36)],red)

archive=geo.archive("landuse_poi")
info=json.loads(geo.read(geo.AUDIT))
places=[("Post","邮政服务",green,(58,468)),("Market","教育超市","#547035",(89,468)),
        ("Books","书店",blue,(104,448)),("Clinic","校医院",blue,(63,389))]
for key,name,colour,tag in places:
    poi=archive[geo.SOURCES[key]]
    if "geometry" in poi:
        ring=[pt(*geo.xz(p)) for p in poi["geometry"]]
        for a,b in zip(ring,ring[1:]):
            dashed(g,a,b,outline)
    c=geo.centre(poi)
    x,z,_=info[key]["origin"]
    h=info[key]["high"][0]
    a,b=pt(*c),pt(x,z)
    dashed(g,a,b,colour)
    symbol(g,a,colour)
    if key=="Books":
        g.line((pt(x,z-h),pt(x,z+h)),colour,10)
    else:
        g.line((pt(x-h,z),pt(x+h,z)),colour,10)
    lx,ly=pt(*tag)
    g.line((b,(lx,ly)),colour,2)
    w=12+len(name)*10
    g.rounded_rectangle((lx-w,ly-17,lx+w,ly+17),6,colour)
    text(g,(lx,ly-1),name,19,"white",True,"mm")

for z in range(380,501,20):
    text(g,(9,pt(25,z)[1]),str(z),14,muted)
for x in range(40,161,20):
    text(g,(pt(x,374)[0],1008),str(x),14,muted,anchor="mm")
g.polygon([(1051,40),(1039,86),(1051,79),(1063,86)],ink)
text(g,(1051,104),"北",17,ink,True,"mm")
g.line([(805,957),(965,957)],ink,5)
for x in (805,885,965):
    g.line([(x,949),(x,963)],ink,3)
text(g,(885,933),"20 m",16,ink,True,"mm")
body.paste(plan,(46,142))
text(d,(46,51),"综合楼生活服务窗位",40,ink,True)
text(d,(47,104),"翡翠湖校区   /   东向 X，北向 Z，单位为米    ·    竖线与横线间距 10 米",21,muted)
text(d,(1230,56),"定位参考",27,green,True)
text(d,(1230,101),"OSM 资料与游戏落位   /   2026.12.16",19,muted)
for i,(key,name,colour,_) in enumerate(places):
    y=169+164*i
    c=geo.centre(archive[geo.SOURCES[key]])
    pos=info[key]["origin"]
    d.line([(1230,y-23),(1725,y-23)],"#CCD7CF",2)
    text(d,(1230,y+11),name,24,colour,True)
    text(d,(1400,y+11),("东向" if key=="Books" else "南向" if key=="Clinic" else "北向")+"橱窗",18,muted)
    text(d,(1230,y+57),"资料点    %.2f,  %.2f"%c,20,muted)
    text(d,(1230,y+99),"墙面点    %.2f,  %.2f"%tuple(pos[:2]),21,ink,True)
d.line([(1230,807),(1725,807)],"#CCD7CF",2)
symbol(d,(1248,850),green)
text(d,(1286,850),"OSM 面心或节点",19)
dashed(d,(1230,901),(1268,901),outline)
text(d,(1286,901),"OSM 服务范围及投影连线",19)
d.line([(1232,952),(1265,952)],green,10)
text(d,(1286,952),"原楼内的估算窗位",19)
d.rectangle((1231,994,1266,1013),"#E9CE9D")
text(d,(1286,1004),"原主入口铺装，保持通行",19)
d.line([(1230,1049),(1725,1049)],"#CCD7CF",2)
text(d,(1230,1090),"连线只表示位置差异，不代表通行方向。",18,muted)
text(d,(1230,1133),"四处均无新增入口或交互。",18,muted)
text(d,(46,1217),"© OpenStreetMap contributors  ·  ODbL 1.0  ·  openstreetmap.org/copyright     |     楼体及路幅来自 CampusLayout 与 CampusOsmShoreline，供项目定位使用。",18,muted)
body.save(here/"Location.png")
