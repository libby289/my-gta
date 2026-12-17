"""Local frame in metres. Blender (east, north, up) = Unity (X, Z, Y). No live Unity dependency."""
from bisect import bisect_right
from math import asin, ceil, cos, hypot, pi, sin
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5
import re

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[2]
OUT = PROJECT/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/StoneBridge'
SCRIPT = PROJECT/'FeicuiCampus/Assets/FeicuiCampus/Scripts/World/CampusStoneBridge.cs'
BASE = 60.0
LENGTHS = {'Span60': BASE, 'Span5896': 58.96}
SCALE = BASE/198.6
FOOT = -1.75*.88
WATER = -.58
ARCHES = [(-36.5,15.4,3.43),(0,20.5,4.64),(36.5,15.4,3.43)]
STONE, METAL, LIGHT = 'LirenGranite','LirenIron','LirenLantern'
# (left, top, width, height) in a guttered 2048 atlas. The lowest strips bake both elevations.
TILES = {name:(i%4*512+10,i//4*512+10,492,492) for i,name in enumerate(
    ['flag','border','white','relief','arch','soffit','charcoal','marble','grey','ochre','sage','wet'])}
TILES.update(south=(18,1547,2012,177),north=(18,1745,2012,177))
HARDWARE = {'iron':'262D2F','bronze':'A68351','zinc':'657277','pole':'C3C9C5',
            'amber':'FFDA94','float':'F45D24','tape':'F3EEDB','rope':'DEB884',
            'orange':'D64414','joint':'515951','stoneLip':'BAC0B8','dark':'1D292A'}
for i,name in enumerate(HARDWARE):
    TILES[name]=(12+168*i,1948,144,89)


def guid(path):
    meta=Path(str(path)+'.meta')
    if meta.exists():
        return re.search(r'(?m)^guid: ([0-9a-f]{32})$',meta.read_text('utf-8-sig'))[1]
    return uuid5(NAMESPACE_URL,'feicui/stone-bridge/v1/'+path.name).hex


def sample():
    # Same arcs, sample counts, end spans and straight piers as CampusLakeLandmarks.AddArch.
    trace=[(-30.,FOOT)]
    cuts=[]
    def footing(end):
        start=trace[-1][0]
        count=ceil((end-start)/(2*SCALE))
        trace.extend((start+(end-start)*i/count,FOOT) for i in range(1,count+1))
    for cx,h,d in ARCHES:
        r=(h*h+d*d)/(2*d)
        a=asin(h/r)
        footing((cx-h)*SCALE)
        start=len(trace)-1
        for i in range(1,26):
            t=a*(i*2/25-1)
            trace.append(((cx+r*sin(t))*SCALE,FOOT+.88*(d-r+r*cos(t))) if i<25
                         else ((cx+h)*SCALE,FOOT))
        cuts.append(trace[start:])
    footing(30.)
    assert len(trace)==126
    return trace,cuts


TRACE, VAULTS = sample()
SECTIONS=sorted(TRACE+[(0.,VAULTS[1][12][1])])
X=[v[0] for v in SECTIONS]
HEIGHT=[1.804*(1+cos(pi*x/30)) for x in X]
BAY=(BASE-.36)/42
POSTS=[i*BAY for i in range(-21,22)]
LAMPS=[i*BAY for i in (-16,-8,0,8,16)]
RING_X=BAY*.5


def deck(x):
    # Interpolate along the actual collision chords. The extra sample at 0 sets the design crown.
    i=max(0,min(len(X)-2,bisect_right(X,x)-1))
    return HEIGHT[i]+(HEIGHT[i+1]-HEIGHT[i])*(x-X[i])/(X[i+1]-X[i])


def arch_bands(arc):
    # Work in final metres, with a joint normal to the opening. Taper the buried courses
    # where neighbouring arches converge at the foot of each pier.
    core,edge,trim=[],[],[]
    thick=.43 if arc==VAULTS[1] else .38
    for i,(x,z) in enumerate(arc):
        a,b=arc[max(0,i-1)],arc[min(len(arc)-1,i+1)]
        dx,dz=b[0]-a[0],b[1]-a[1]
        length=hypot(dx,dz)
        s=min(1.,max(.115,(z-FOOT)/.72))
        for band,offset in [(core,0.),(edge,thick),(trim,thick+.082)]:
            band.append((x-offset*s*dz/length,z+offset*s*dx/length))
    return core,edge,trim


def perimeter():
    low=[(-30,FOOT)]
    for arc in VAULTS:
        low.extend(arch_bands(arc)[2])
    return low+[(30,FOOT)]+[(x,z-.174) for x,z in reversed(list(zip(X,HEIGHT)))]


def elev_uv(x,z):
    return (x+30)/60,(z-FOOT)/(3.608-FOOT)
