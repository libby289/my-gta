"""Derive both the authoring plan and the Unity collision shell from OSM way 330067535.
No Blender, Unity, downloads or third-party packages needed to refresh the layout.
"""
from pathlib import Path
from collections import Counter
import sys, math, hashlib, json

sys.dont_write_bytecode=True
HERE=Path(__file__).resolve().parent
REPO=HERE.parents[2]
WORLD=REPO/'FeicuiCampus/Assets/FeicuiCampus/Scripts/World'
INPUT=HERE.parent/'Survey/research'
sys.path.insert(0,str(HERE.parent/'Site'))
from fit_site import xyz, area, ORIGIN

WAY=330067535
def source(path):
    data=json.loads(path.read_text('utf8'))
    item=next(e for e in data['elements'] if e['type']=='way' and e['id']==WAY)
    assert item['tags']['name']=='工培中心' and item['geometry'][0]==item['geometry'][-1]
    return [xyz((p['lon'],p['lat'])) for p in item['geometry'][:-1]]

OUTLINE=source(INPUT/'overpass_campus.json')
assert OUTLINE==source(INPUT/'raw/buildings.json') and len(OUTLINE)==22 and area(OUTLINE)<0
# Door axis through the midpoint of edge 17. The pivot deliberately differs
# from both the polygon centroid and the centre of its bounding box.
WALL,NORTH=[(a+b)/2 for a,b in zip(OUTLINE[17],OUTLINE[18])]
WIDTH=154.6166
DEPTH=82.877
PIVOT=(469.602,119.7292)
FRONT=-DEPTH*.5
assert abs(PIVOT[0]+FRONT-WALL)<.0001 and abs(PIVOT[1]-NORTH)<.0001
HALF=1.30
HEAD=2.96
BACK=FRONT+3.10
BASE=-.22
# The letter-to-wing mapping is unknown. Only compass directions are used here.
# Indices follow the original, clockwise, unclosed OSM ring.
PARTS=[
    ('north',   [0,1,2,3,20,21],14.12),
    ('link_n',  [3,4,19,20],8.22),
    ('middle',  [4,5,6,7,16,17,18,19],18.00),
    ('link_s',  [7,8,15,16],8.22),
    ('south',   [8,9,10,11,12,13,14,15],13.42),
]
def local(p):return (PIVOT[1]-p[1],p[0]-PIVOT[0])
def world(p):return (PIVOT[0]+p[1],PIVOT[1]-p[0])
def pairs(seq):return zip(seq,seq[1:]+seq[:1])
PLAN=list(map(local,OUTLINE))
def jamb(x):
    a,b=PLAN[17:19]
    return (x,a[1]+(b[1]-a[1])*(x-a[0])/(b[0]-a[0]))
L,R=jamb(-HALF),jamb(HALF)
DOOR=[R,(HALF,BACK),(-HALF,BACK),L]
assert area(DOOR)>0
assert abs(sum(area([PLAN[i] for i in ids]) for _,ids,_ in PARTS)-area(PLAN))<1e-5

def cross(a,b,c):return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])

def triangles(ring):
    """Ear clipping, preserving boundary vertices on straight edges."""
    r=ring[:] if area(ring)>0 else ring[::-1]
    while len(r)>3:
        for i,p in enumerate(r):
            a,b,c=r[i-1],p,r[(i+1)%len(r)]
            if cross(a,b,c)<1e-7:continue
            if any(min(cross(a,b,v),cross(b,c,v),cross(c,a,v))>=-1e-7
                   for v in r if v not in (a,b,c)):continue
            yield a,b,c
            r.pop(i)
            break
        else: raise ValueError('Invalid ring')
    assert cross(*r)>1e-7
    yield tuple(r)


def hull():
    # A single watertight shell. No vertical triangle closes either court.
    verts={}; tris=[]
    def face(a,b,c):
        # Local authoring axes (x,depth,height) become (x,height,depth).
        # Reverse winding when swapping the final two axes.
        tris.append(tuple(verts.setdefault(p,len(verts)) for p in (a,c,b)))
    def cap(ring,y,top):
        for a,b,c in triangles(ring):
            if not top:b,c=c,b
            face((*a,y),(*b,y),(*c,y))
    def wall(a,b,y0,y1):
        face((*a,y1),(*b,y1),(*b,y0))
        face((*a,y1),(*b,y0),(*a,y0))
    lower=PLAN[:18]+DOOR+PLAN[18:]
    cap(lower,BASE,False)
    cap(DOOR,HEAD,False)
    for a,b in pairs(lower):wall(a,b,BASE,HEAD)
    for part,ids,top in PARTS:
        ring=[PLAN[i] for i in ids]
        if part=='middle':
            at=ids.index(18)
            ring[at:at]=[R,L]
        cap(ring,top,True)
        for i,j in pairs(ids):
            if (i+1)%len(PLAN)!=j:
                # Exposed end above the lower roof of the adjacent link.
                if not part.startswith('link'):wall(PLAN[i],PLAN[j],8.22,top)
                continue
            points=[PLAN[i],R,L,PLAN[j]] if i==17 else [PLAN[i],PLAN[j]]
            for p,q in zip(points,points[1:]):
                wall(p,q,HEAD,8.22)
                if top>8.22:wall(p,q,8.22,top)
    edges=Counter(e for tri in tris for e in pairs(tri))
    assert all(n==1 and edges[(b,a)]==1 for (a,b),n in edges.items())
    assert len(verts)-len(edges)//2+len(tris)==2
    return list(verts),tris


def write(file,text):
    s=text.strip()+'\n'
    if not file.exists() or file.read_text('utf8')!=s:file.write_text(s,'utf8',newline='\n')


def publish():
    v,f=hull()
    survey=dict(source='© OpenStreetMap contributors (ODbL)',way=WAY,origin=ORIGIN,
                outline=OUTLINE,pivot=PIVOT,width=WIDTH,depth=DEPTH,height=18,yaw=90,
                parts=[dict(part=name,outlineIndices=ids,height=h) for name,ids,h in PARTS],
                wall=[WALL,NORTH],threshold=world((0,FRONT-.25)),entrance=world((0,FRONT-1.53)),
                ramp=world((0,FRONT-7.25)),collisionTriangles=len(f))
    write(HERE/'survey.json',json.dumps(survey,ensure_ascii=False,indent=2))
    def rows(seq,n,indent):
        return '\n'.join(' '*indent+' '.join(seq[i:i+n]) for i in range(0,len(seq),n))
    code=(HERE/'CampusWorkshop.cs.in').read_text('utf8')
    code=code.replace('            // OUTLINE',rows([f'new({x:.5f}f, {z:.5f}f),' for x,z in OUTLINE],2,12))
    code=code.replace('                // VERTICES',rows([f'new({x:.5f}f, {y:.2f}f, {z:.5f}f),' for x,z,y in v],2,16))
    code=code.replace('                // TRIANGLES',rows([f'{a}, {b}, {c},' for a,b,c in f],5,16))
    file=WORLD/'CampusWorkshop.cs'
    metadata=file.with_suffix('.cs.meta')
    if not metadata.exists():
        guid=hashlib.sha256(b'FeicuiCampus/Workshop/CampusWorkshop.cs').hexdigest()[:32]
        write(metadata,'fileFormatVersion: 2\nguid: '+guid)
    write(file,code)
    print('Workshop',len(v),'vertices',len(f),'collision triangles, area',abs(area(PLAN)))

if __name__=='__main__':publish()
