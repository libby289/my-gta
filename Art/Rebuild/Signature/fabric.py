"""Shared local-metre construction. X frontage, Y depth, Z up. Unity reads X, Z, Y."""
from math import ceil, sin, cos, pi, tau
from facade_geometry import Face, Geometry, perimeter

S = 'Shell | '
D = 'Detail | '
UV = ((0,0),(1,0),(1,1),(0,1))


class Parts(Geometry):
    """Keep storeys/assemblies editable in the blend, collapse by renderer only on export."""
    section = 'Envelope'

    def face(self, part, material, points, uv=None, smooth=False):
        prefix, title = part.split(' | ',1)
        super().face(prefix+' | '+self.section+' / '+title,material,points,uv,smooth)

    def box(self, name, mat, x0, x1, y0, y1, bottom, top, cut=0):
        self.prism(name,mat,((x0+x1)/2,(y0+y1)/2,(bottom+top)/2),
                   (x1-x0,y1-y0,top-bottom),cut)

    def drum(self, name, mat, x, y, lo, hi, r, n=32):
        self.rod(name,mat,(x,y,lo),(x,y,hi),r,n)

    def ribbon(self, f, lo, hi, n, *, depth=.23, glass='GlassSmoke', frame='Alloy',
               jamb=.085, transom=.7, spandrel=0, border=True, rhythm=0):
        """Continuous recessed glazing. No repeated hidden box ends on small glazing bars."""
        end = f.length
        if depth>0: f.reveal(self,'Shadow',0,end,lo,hi,depth)
        w=end/n
        for i in range(n):
            a,b=i*w,(i+1)*w
            tone='Glass' if (i+rhythm)%9 in (2,6) else glass
            f.panel(self,S+'glazing',tone,a,b,lo,hi,-depth,UV)
        if spandrel:
            f.panel(self,S+'spandrel','Frame',0,end,lo,lo+spandrel,.018-depth)
        if transom:
            h=lo+transom*(hi-lo)
            f.panel(self,D+'transoms',frame,0,end,h-.035,h+.035,.05-depth)
        for i in range(n+1):
            a,b=max(0,i*w-jamb*.5),min(end,i*w+jamb*.5)
            f.panel(self,S+'jambs',frame,a,b,lo,hi,.065-depth)
        if border:
            for h in (lo,hi):
                f.bar(self,D+'flashings',frame,0,end,h-.038,h+.038,-depth,.036)

    def courses(self, f, mat, lo, hi, pitch=2.4, lift=.91, inset=.018):
        n=max(1,round(f.length/pitch))
        m=max(1,round((hi-lo)/lift))
        f.wall(self,S+'stone bed',mat,lo,hi)
        for i in range(1,n):
            u=i*f.length/n
            f.panel(self,D+'ashlar joints','Foundation',u-.012,u+.012,lo,hi,inset)
        for i in range(1,m):
            h=lo+(hi-lo)*i/m
            f.panel(self,D+'ashlar joints','Foundation',0,f.length,h-.013,h+.013,inset+.003)

    def plant(self,x,y,h,w=6):
        self.box(S+'vent plinth','Foundation',x-w/2-.12,x+w/2+.12,y-1.55,y+1.55,h,h+.23)
        self.box(S+'air handling','RoofMuted',x-w/2,x+w/2,y-1.4,y+1.4,h+.23,h+1.43,.12)
        for s in (-1,1):
            cy=y+s*1.405
            self.box(D+'vent','Shadow',x-w*.46,x+w*.46,cy-.02,cy+.02,h+.4,h+1.26)
            for i in range(4):
                z=h+.52+i*.19
                self.box(D+'louvers','Alloy',x-w*.46,x+w*.46,cy-.052,cy+.052,z,z+.04)
        for i in range(round(w/2.6)):
            xx=x-w/2+(i+.5)*w/round(w/2.6)
            self.drum(D+'extract','Frame',xx,y,h+1.415,h+1.52,.92,16)
            self.drum(D+'fan','Alloy',xx,y,h+1.51,h+1.55,.25,12)
            for j in range(4):
                a=pi*j/4
                self.rod(D+'grille','Alloy',(xx-.89*cos(a),y-.89*sin(a),h+1.545),
                         (xx+.89*cos(a),y+.89*sin(a),h+1.545),.024,5)


def span(a,b,t0,t1):
    f=Face(a,b)
    return Face(f.point(t0,0)[:2],f.point(t1,0)[:2])


def sub(f,t0,t1):
    return span(f.start,f.end,t0,t1)


def edges(outline):
    return [Face(a,b) for a,b in zip(outline,outline[1:]+outline[:1])]
