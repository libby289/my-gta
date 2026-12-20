"""Metric surface builder for the JX-27. Axes in source: right, forward, up.
Each ruled patch is a continuous UV island. Loft seams and hard edges are independent.
"""
from math import sin, cos, pi, tau, sqrt, atan2
from pathlib import Path
from itertools import accumulate
import bpy
from mathutils import Vector as V, Matrix

HERE = Path(__file__).resolve().parent
UNITY = HERE.parents[2] / 'FeicuiCampus/Assets/FeicuiCampus/Resources/JadeJet'
FBX = UNITY / 'JadeJet.fbx'
BLEND = HERE / 'JadeJet.blend'
PREVIEWS = HERE / 'previews'
P,S,D,G,B,T,A,C,R,E = SLOTS = ('JetPaint','JetSilver','JetDark','JetGlass','JetSeatMat','JetTire',
                                 'JetAmber','JetCyan','JetRed','JetGreen')
X,Y,Z = V((1,0,0)), V((0,1,0)), V((0,0,1))
HALF = pi * .5
SIDES = [(-1, 'L'), (1, 'R')]
ATLAS = 12.0
PERIOD = 4.0
PADDING = .0062

def lin(a,b,n): return [a+(b-a)*i/n for i in range(n+1)]
def mix(a,b,t): return a+(b-a)*t
def lerp(a,b,t): return V(a).lerp(V(b),t)
def clamp(a,low=0,high=1): return max(low,min(high,a))
def samples(*args): return sorted({round(v,7) for a in args for v in a})

def curve(table,x,linear=False):
    """C1 monotonic slope-limited sections; columns are evaluated together."""
    if x<=table[0][0]: return table[0][1:]
    if x>=table[-1][0]: return table[-1][1:]
    i=0
    while table[i+1][0]<x: i+=1
    p,a,b,q=table[max(0,i-1)],table[i],table[i+1],table[min(i+2,len(table)-1)]
    L=b[0]-a[0]; t=(x-a[0])/L
    def slope(k,h,j,l):
        if j==h or l==j: return (b[k]-a[k])/L
        u=(j[k]-h[k])/(j[0]-h[0]); v=(l[k]-j[k])/(l[0]-j[0])
        return 2*u*v/(u+v) if u*v>0 else 0
    if linear: return tuple(mix(u,v,t) for u,v in zip(a[1:],b[1:]))
    return tuple(mix(a[k],b[k],t*t*(3-2*t))+L*t*(1-t)*((1-t)*slope(k,p,a,b)-t*slope(k,a,b,q)) for k in range(1,len(a)))

def chain(pts): return list(accumulate([(b-a).length for a,b in zip(pts,pts[1:])],initial=0.))

def basis(axis):
    n=V(axis).normalized(); u=n.orthogonal().normalized()
    return u,n.cross(u),n

def circle(u,v,angle): return u*cos(angle)+v*sin(angle)

def project(pts,n):
    u=max((pt-pts[0] for pt in pts),key=lambda d:d.length_squared).normalized(); v=n.normalized().cross(u)
    return [(p.dot(u),p.dot(v)) for p in pts]

class Chart:
    def __init__(self,group,uv):
        self.group=group
        self.x0=min(x for x,y in uv); self.y0=min(y for x,y in uv)
        self.w=max(x for x,y in uv)-self.x0; self.h=max(y for x,y in uv)-self.y0
        assert min(self.w,self.h)>1.e-7, (group,self.w,self.h)
        self.x=self.y=0; self.rot=False; self.reverse=False; self.density=1
    def map(self,point):
        u,v=point[0]-self.x0,point[1]-self.y0
        if self.group=='CanopyGlass': return .002+u/self.w*.996,.002+v/self.h*.996
        u*=self.density; v*=self.density
        if self.reverse: u,v=self.w-u,self.h-v
        if self.rot: u,v=self.h-v,u
        return ((self.x+u)/ATLAS,(self.y+v)/ATLAS)

class Mesh:
    all=[]
    def __init__(self,name,pivot=(0,0,0),gear=False):
        self.name=name; self.pivot=V(pivot); self.gear=gear
        self.pts=[]; self.faces=[]; self.smooth=[]; self.mats=[]; self.uv=[]; self.charts=[]
        self.all.append(self)
    def vert(self,p):
        self.pts.append(V(p)-self.pivot)
        return len(self.pts)-1
    def poly(self,pts,mat,hint,uv=None):
        pts=list(map(V,pts)); hint=V(hint)
        n=sum(((a-pts[0]).cross(b-pts[0]) for a,b in zip(pts[1:],pts[2:])),V((0,0,0)))
        assert n.length>1e-10, (self.name,pts)
        if uv is None: uv=project(pts,n)
        if n.dot(hint)<0: pts=pts[::-1]; uv=uv[::-1]
        chart=Chart(self.name,uv); self.charts.append(chart)
        self.face([self.vert(p) for p in pts],mat,False,chart,uv)
    def face(self,ids,mat,smooth,chart,uv):
        self.faces.append(ids); self.smooth.append(smooth); self.mats.append(mat)
        self.uv.append((chart,uv))
    def sheet(self,rows,mat,hint,mode='metric',smooth=True,weld=None):
        """Rows follow the U direction. Winding chosen from central cell normal."""
        rows=[list(map(V,row)) for row in rows]; n=len(rows); m=len(rows[0])
        assert all(len(r)==m for r in rows) and min(m,n)>1
        i=(n-1)//2; j=(m-1)//2
        a,b,c=rows[i][j],rows[i+1][j],rows[i][j+1]
        N=(b-a).cross(c-a)
        flip=N.dot(V(hint))<0 if not isinstance(hint,bool) else hint
        if weld is None: weld={}
        def vertex(p):
            key=tuple(round(f,7) for f in p)
            if key not in weld: weld[key]=self.vert(p)
            return weld[key]
        ids=[[vertex(p) for p in r] for r in rows]
        if callable(mode): grid=[[mode(p) for p in r] for r in rows]
        else:
            u=[sum(s)/m for s in zip(*(chain(col) for col in zip(*rows)))]
            vv=[chain(row) for row in rows]
            if mode=='metric': vv=[[sum(s)/n for s in zip(*vv)]]*n
            if mode=='outside': vv=[[r[-1]-v for v in r] for r in vv]
            grid=[[(uu,v) for v in vs] for uu,vs in zip(u,vv)]
        chart=Chart(self.name,[p for row in grid for p in row]); self.charts.append(chart)
        for i in range(n-1):
            for j in range(m-1):
                corners=((i,j),(i+1,j),(i+1,j+1),(i,j+1))
                if flip: corners=corners[::-1]
                face=[ids[a][b] for a,b in corners]
                uv=[grid[a][b] for a,b in corners]
                assert len(set(face))==4, (self.name,i,j,rows[i][j],rows[i+1][j+1])
                self.face(face,mat(i,j) if callable(mat) else mat,smooth,chart,uv)
    def lathe(self,center,axis,profile,mat,n=20,caps=False,smooth=True,phase=0):
        u,v,w=basis(axis); center=V(center)
        rows=[[center+w*d+circle(u,v,t)*r for t in lin(phase,phase+tau,n)] for d,r in profile]
        # Cross-section winds from u towards v. Outside of a rising profile is reversed.
        self.sheet(rows,mat,True,'metric',smooth)
        if caps:
            self.poly(rows[0][:-1],mat(0,0) if callable(mat) else mat,-w)
            self.poly(rows[-1][:-1],mat(len(rows)-2,0) if callable(mat) else mat,w)
    def rod(self,a,b,r,mat,n=10,r2=None,caps=True):
        d=V(b)-V(a)
        self.lathe(a,d,[(0,r),(d.length,r if r2 is None else r2)],mat,n,caps)
    def tube(self,pts,r,mat,n=6,caps=False):
        pts=list(map(V,pts)); loop=(pts[0]-pts[-1]).length<.000001
        rows=[]; v=None
        for i,p in enumerate(pts):
            prev=pts[i-1] if i else pts[-2] if loop else p
            nxt=pts[i+1] if i+1<len(pts) else pts[1] if loop else p
            d=(nxt-prev).normalized()
            if v is None: u,v,_=basis(d)
            else: u=v.cross(d).normalized(); v=d.cross(u)
            rows.append([p+circle(u,v,t)*r for t in lin(0,tau,n)])
        if loop: rows[-1]=rows[0]
        self.sheet(rows,mat,True)
        if caps:
            self.poly(rows[0][:-1],mat,pts[0]-pts[1]);self.poly(rows[-1][:-1],mat,pts[-1]-pts[-2])
    def block(self,loc,size,mat,b=0,rot=None):
        """Clipped corners and true bevels, no runtime modifiers."""
        c=V(loc); u,v,w=(X,Y,Z) if rot is None else tuple(rot@a for a in (X,Y,Z))
        x,y,z=[e/2 for e in size]; b=min(x*.78,y*.78,z*.78,b)
        def level(h,k):
            a=x-k; d=y-k; r=max(.00015,b-k*.75)
            xy=[(-a,-d),(a,-d),(a,d),(-a,d)] if not b else [(-a+r,-d),(a-r,-d),(a,-d+r),(a,d-r),(a-r,d),(-a+r,d),(-a,d-r),(-a,-d+r)]
            return [c+u*i+v*j+w*h for i,j in xy+[xy[0]]]
        rows=[level(-z,b),level(-z+b,0),level(z-b,0),level(z,b)] if b else [level(-z,0),level(z,0)]
        self.sheet(rows,mat,True,smooth=False)
        self.poly(rows[0][:-1],mat,-w);self.poly(rows[-1][:-1],mat,w)
    def strip(self,points,width,mat,normal,lift=0):
        pts=list(map(V,points)); rows=[]
        for i,p in enumerate(pts):
            d=pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]
            n=V(normal(p) if callable(normal) else normal).normalized(); cross=d.cross(n).normalized()*width*.5
            rows.append([p+lift*n-cross,p+lift*n+cross])
        self.sheet(rows,mat,n if not callable(normal) else normal(pts[len(pts)//2]))
    def finish(self,group,parent):
        mesh=bpy.data.meshes.new(self.name); mesh.from_pydata(self.pts,[],self.faces)
        slots=[s for s in SLOTS if s in self.mats]
        for s in slots: mesh.materials.append(bpy.data.materials[s])
        uv=mesh.uv_layers.new(name='JadeUV')
        coords=[v for chart,points in self.uv for pt in points for v in chart.map(pt)]
        uv.uv.foreach_set('vector',coords)
        mesh.polygons.foreach_set('material_index',[slots.index(s) for s in self.mats])
        mesh.polygons.foreach_set('use_smooth',self.smooth)
        mesh.update()
        if mesh.validate(verbose=True): raise ValueError(self.name+' failed mesh validation')
        obj=bpy.data.objects.new(self.name,mesh); group.objects.link(obj); obj.parent=parent; obj.location=self.pivot
        return obj


def pack():
    """Pack all non-glass charts into a single metric sheet, keeping long airframe U axes."""
    charts=[c for m in Mesh.all for c in m.charts if c.group!='CanopyGlass']
    pad=PADDING
    def take(name,limit):
        matches=[c for c in charts if c.group==name and min(c.w,c.h)>limit]
        for c in matches: charts.remove(c)
        return matches
    # Fit opposite swept planforms together without flipping texture handedness.
    # Between the two tips the lead-edge sum is maximal at the extremities.
    wings=take('CrankedWings',2)
    assert len(wings)==4
    y=0
    for a,b in zip(wings[::2],wings[1::2]):
        a.x=pad; b.x=7.7-b.w; a.y=b.y=y+pad; b.reverse=True
        y+=a.h+pad*2
    for c in take('Monocoque',.45):
        c.x=pad; c.y=y+pad; y+=c.h+2*pad
    right=7.80; h=0
    for c in take('TwinDucts',1):
        assert right+c.w+pad*2<ATLAS
        c.x=right+pad; c.y=h+pad; h+=c.h+pad*2
    bins=[(right,h,ATLAS-right,y-h),(0,y,ATLAS,ATLAS-y)]
    for c in charts:
        # Give the detailed mechanical trim its own smaller pitch. The outer skin,
        # inlet, tails, wings and all painted insignia keep the full 1,024 px/m.
        if c.group in ('LandingTrucks','BayDoors','CockpitTub','PilotSeat','FlightDeck','SightCombiner',
                       'TwinIris','HotSection','CanopyFrame'): c.density=.60
        if c.w>5 and c.group=='CrankedWings': c.density=.38 # buried wing end ribs
        c.w*=c.density; c.h*=c.density
    occupied=ATLAS**2-sum(t[2]*t[3] for t in bins)
    for c in sorted(charts,key=lambda c: (-max(c.w,c.h),-min(c.w,c.h))):
        w,h=c.w+2*pad,c.h+2*pad
        occupied+=w*h
        def choose(rot):
            W,H=(h,w) if rot else (w,h)
            return min(((min(B-W,F-H),max(B-W,F-H),i,rot) for i,(_,_,B,F) in enumerate(bins) if W<=B and H<=F),default=None)
        options=[choose(False)]
        if max(c.w,c.h)<1.4 or not options[0]:options.append(choose(True))
        best=min((o for o in options if o),default=None)
        assert best, ('Atlas overflow',c.group,w,h,occupied)
        _,_,idx,c.rot=best; x,y,W,H=bins.pop(idx)
        if c.rot: w,h=h,w
        c.x=x+pad;c.y=y+pad
        if W-w>H-h: remains=[(x+w,y,W-w,H),(x,y+h,w,H-h)]
        else: remains=[(x+w,y,W-w,h),(x,y+h,W,H-h)]
        bins.extend(t for t in remains if min(t[2:])>.0125)
    print('UV0:',len(charts)+12,'charts + glazing; padded boxes %.1f%% of %gm atlas'%(100*occupied/ATLAS**2,ATLAS),flush=True)
