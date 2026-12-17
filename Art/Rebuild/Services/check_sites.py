"""Cross-check the four overlays against the original OSM downloads and project files. No Unity."""
from pathlib import Path
import collections
import json
import math
import re
import sys
sys.dont_write_bytecode = True
import unity_assets as u

RAW = u.ART.parent / "Survey/research/raw"
AUDIT = u.ART.parents[2] / "FeicuiCampus/Logs/FrogPass/ServiceStudy_0836/audit.json"
WORLD = u.SCRIPT.parent
SOURCES = {"Clinic":325194787, "Post":3358997891, "Market":325194785, "Books":325194786}


def read(path):
    return path.read_text(encoding="utf-8-sig")


def archive(name):
    data=json.loads(read(RAW/(name+".json")))
    print(name,data["osm3s"]["timestamp_osm_base"])
    return {item["id"]: item for item in data["elements"]}


def xz(p):
    return ((p["lon"]-117.19785)*111195*math.cos(math.radians(31.77148)),
            (p["lat"]-31.77148)*111195)


def centre(item):
    if item["type"]=="node":
        return xz(item)
    ring=list(map(xz,item["geometry"]))
    assert ring[0]==ring[-1]
    area=east=north=0
    for (x,z),(a,b) in zip(ring,ring[1:]):
        k=x*b-z*a
        area+=k
        east+=(x+a)*k
        north+=(z+b)*k
    return east/(3*area),north/(3*area)


def distance(p,a,b):
    v,w=b[0]-a[0],b[1]-a[1]
    t=((p[0]-a[0])*v+(p[1]-a[1])*w)/max(v*v+w*w,1e-12)
    t=min(1,max(0,t))
    return math.dist(p,(a[0]+t*v,a[1]+t*w))


def routes():
    lines=read(WORLD/"CampusOsmShoreline.cs").splitlines()
    for line in lines:
        match=re.search(r"new CampusRoute\(([\d.]+)f, (true|false),",line)
        if not match: continue
        pts=[(float(x),float(z)) for x,z in re.findall(r"new Vector2\(([-\d.]+)f, ([-\d.]+)f\)",line)]
        assert len(pts)>1
        for a,b in zip(pts,pts[1:]):
            yield a,b,float(match[1])/2,match[2]=="true"


def compare():
    models=json.loads(read(AUDIT))
    layout=read(WORLD/"CampusLayout.cs")
    source=read(u.SCRIPT)
    lines=list(routes())
    assert len(lines)>100
    print(len(lines),"route segments")
    hostdata={}
    for name in ("training","north"):
        line=next(s for s in layout.splitlines() if 'new CampusBuilding("'+name+'"' in s)
        hostdata[name]=list(map(float,line.split('", ')[-1].split(", CampusBuildingKind")[0].split(", ")))
    b=archive("buildings")
    p=archive("landuse_poi")
    old=archive("old_ids_meta")
    roads=archive("osm_highways")
    for name,id in SOURCES.items():
        poi=p[id] if id in p else b[id]
        if id in b and id in p:
            assert b[id]["geometry"]==p[id]["geometry"]
        if id in old:
            print("  archived way edit",old[id].get("timestamp"))
        host="training" if name=="Clinic" else "north"
        X,Z,width,depth,height,yaw=hostdata[host]
        call=re.search(r'Place\(group, (north|south), "'+name+r'", ([-.\d]+)f, ([-.\d]+)f, ([-.\d]+)f\)',source)
        assert call and call[1]==("south" if host=="training" else "north")
        x,z,turn=map(float,call.groups()[1:])
        sign=1 if yaw==0 else -1
        assert yaw in (0,180)
        item=models[name]
        dst=(X+sign*x,Z+sign*z)
        assert math.dist(dst,item["origin"][:2])<.0001
        half=max(abs(item["low"][0]),abs(item["high"][0]))
        if turn==0:
            assert z==-depth/2
            portal=abs(x)-half-6.7
            assert portal>.78
        else:
            assert name=="Books" and turn==90 and x==-width/2
            portal=width/2-item["high"][1]-6.7
        # A circle enclosing the entire insert gives a conservative route-edge lower bound.
        radius=math.hypot(half,item["high"][1])
        clear=[min(distance(dst,a,c)-r-radius for a,c,r,t in lines if t==road) for road in (False,True)]
        assert min(clear)>0
        osm=centre(poi)
        measure=min(distance(dst,xz(a),xz(c)) for item in roads.values() if "highway" in item.get("tags",{})
                    for a,c in zip(item.get("geometry",[]),item.get("geometry",[])[1:]))
        print(name,poi["type"],id,poi["tags"].get("name"),"OSM",tuple(round(t,3) for t in osm),
              "wall",dst,"offset %.3f apron %.3f walk >=%.3f road >=%.3f OSM centreline %.3f"%
              (math.dist(osm,dst),portal,*clear,measure))


def resources():
    paths=[u.SCRIPT,u.SERVICES]+[f for f in u.SERVICES.iterdir() if f.suffix!=".meta"]
    ids={u.guid(p) for p in paths}
    assert len(ids)==len(paths)==10
    assert len({p.stem for p in paths})==len(paths)
    count=collections.Counter()
    for meta in u.ASSETS.parent.rglob("*.meta"):
        with meta.open(encoding="utf-8-sig",errors="ignore") as stream:
            head=stream.read(2048)
        match=re.search(r"(?m)^guid: ([a-f0-9]{32})$",head)
        if match and match[1] in ids:
            count[match[1]]+=1
    assert set(count)==ids and set(count.values())=={1},count
    for name in u.NAMES:
        meta=read(u.SERVICES/(name+".fbx.meta"))
        assert "addColliders: 0" in meta and "importLights: 0" in meta
        for mat in u.SURFACES:
            assert "name: "+mat+"\n" in meta
            assert u.guid(u.SERVICES/(mat+".mat")) in meta
    mat=read(u.SERVICES/"ServiceJoinery.mat")
    assert "_EMISSION" in mat
    for image in ("ServiceEnamel.png","ServiceLight.png"):
        assert u.guid(u.SERVICES/image) in mat
    assert "ZWrite: 0" in read(u.SERVICES/"ServiceCover.mat")
    print(len(ids),"distinct unique GUIDs and matched material references")


if __name__=="__main__":
    compare()
    resources()
