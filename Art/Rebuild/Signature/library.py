"""Library entrance wall, separate south and north reading wings, lake beacon."""
from math import sin,cos,pi,tau,ceil
from fabric import S,D,UV,Face,Parts,perimeter,edges,sub
from facade_landmarks import trussed_canopy

FRONT=-63.
RECESS=FRONT+1.94
FLOOR=1.2
SIDE_FLOOR=.75
SIDE_HEAD=SIDE_FLOOR+2.30


def bow(x):
    return -63+3.88*(x/31.5)**2


def portico(g,sign):
    g.section='01 East portico'
    # A curved granite face in front of a recessed three-band window wall.
    for i in range(-15,15):
        a,b=i*2.1,(i+1)*2.1
        center=abs((a+b)/2)
        low=14.27 if center<21 else 0.
        f=Face((a,bow(a)),(b,bow(b)))
        end=f.length
        plan=[(a,bow(a)+.032),(b,bow(b)+.032),(b,-57.98),(a,-57.98)]
        g.extrude(S+'stone arch','Granite',plan,low,20.054)
        f.wall(g,S+'mortar','StoneMid',low,20.14,-.014)
        for j in range(24):
            h0=j*.84
            if h0+.84<=low:continue
            stone='StoneLight' if (j*2+i*3)%13 else 'Granite'
            if j==0:stone='Foundation'
            f.panel(g,S+'curved ashlar',stone,.017,end-.017,max(h0+.011,low),h0+.826)
        for h in (2.3,6.97,11.63,16.5):
            if h>low: f.bar(g,S+'stone belt','GraniteCool',0,end,h,h+.21,-.05,.056)
        f.bar(g,S+'coping','Granite',-.01,end+.01,20.10,20.31,-.29,.061)
        if low:
            g.box(D+'downlights','Frame',(a+b)/2-.13,(a+b)/2+.13,bow((a+b)/2)+.85,bow((a+b)/2)+1.13,14.22,14.29,.035)
        if 24.5<center<27.35:
            # Full-height two-bay end windows on the curved cheeks.
            for j in range(3):
                h=1.6+j*4.4
                f.bar(g,S+'side lights','Frame',0,end,h,h+4.35,.013,.103)
                f.panel(g,S+'side glazing','GlassSmoke',.08,end-.08,h+.1,h+4.21,.112,UV)
                f.bar(g,D+'window bars','Alloy',0,end,h+2.99,h+3.08,.1,.18)
    for x,glyph in ((-11.9,'图'),(0,'书'),(11.9,'馆')):
        sign(g,glyph,(x,bow(x)-.262,16.98),2.06,'Gilt',serif=True)
    # C# supplies the central 5.70 m of sidelights/track and both sliding leaves.
    for s in (-1,1):
        a,b=sorted((2.85*s,21.1*s))
        f=Face((a,RECESS),(b,RECESS))
        g.ribbon(f,FLOOR,4.99,12,depth=.18,glass='GlassSmoke',transom=.72)
        f.wall(g,S+'reading spandrel','GraniteCool',4.99,6.88)
        for i in range(3):
            h=1.92+i*.73
            f.panel(g,D+'lobby rails','Alloy',0,f.length,h,h+.054,-.09)
        x=11.90*s
        for X,Y,r,h in ((x,FRONT-.12,.464,14.27),(6.13*s,RECESS+.17,.35,10.6)):
            g.drum(S+'round columns','StoneLight',X,Y,1.2,h,r,24)
            g.drum(D+'base collars','Alloy',X,Y,1.2,1.36,r+.056,24)
            for j in range(1,int(h-1.2)):
                g.drum(D+'column joints','GraniteCool',X,Y,1.2+j,1.219+j,r+.006,20)
        # Close the gaps between the simulated glazed doors and the portico glazing.
        x=s*2.85
        g.box(S+'door pilaster','GraniteCool',x-.098,x+.098,-61.09,-60.69,1.20,5.02)
    center=Face((-2.85,RECESS),(2.85,RECESS))
    g.ribbon(center,3.86,4.98,4,depth=.14,glass='GlassSmoke',transom=0)
    center.wall(g,S+'deep lintel','GraniteCool',4.98,6.88)
    g.box(S+'door return','GraniteCool',-2.91,2.91,-62.34,-60.86,3.86,3.98)
    F=Face((-21.05,RECESS),(21.05,RECESS))
    for lo,hi in ((6.88,9.14),(11.05,13.8)):
        g.ribbon(F,lo,hi,38,depth=.19,glass='GlassSmoke',transom=.61)
    for lo,hi in ((9.14,11.05),(13.8,14.32)):
        F.wall(g,S+'reading spandrel','StoneMid',lo,hi)
    g.box(S+'back wall','Shadow',-21.1,21.1,-58.53,-58.36,0,14.42)
    g.section='02 Steel space frame'
    trussed_canopy(g,20.3,FRONT-5.03,RECESS+.12,10.64)
    # Diagonal lower chords and suspended light cans, as seen from the landing.
    for i in range(20):
        x=-20.3+2.03*(i+.5)
        node=(x,-66.53,9.28)
        for s in (-1,1):
            g.rod(S+'front box truss','Steel',node,(x+s*1.015,-68.03,10.4),.042,6)
        g.rod(S+'lower chords','Alloy',node,(x,-62.5,9.52),.052,6)
        if i%2:
            g.drum(D+'pendant cups','Alloy',x,-66.53,8.92,9.30,.111,12)
            g.drum(D+'pendant glass','Glow',x,-66.53,8.81,8.92,.103,12)
    g.rod(S+'edge rail','Steel',(-19.285,-66.53,9.28),(19.285,-66.53,9.28),.052,7)
    g.section='03 Approach'
    for i in range(8):
        h=.15*(i+1)
        y=FRONT-6.20+.69*i
        end=y+.69 if i<7 else RECESS+.18
        g.box(S+'granite steps','Granite',-62.95,62.95,y,end,0,h)
        g.box(D+'nosings','StoneLight',-62.95,62.95,y-.01,y+.052,h-.031,h+.004)
        for j in range(-20,21):
            x=3.04*(j+.37*(i%2))
            g.face(D+'step seams','StoneMid',[(x-.012,y,h+.005),(x+.012,y,h+.005),
                  (x+.012,end,h+.005),(x-.012,end,h+.005)])
        for x in (-44,-15.9,15.9,44):
            g.box(D+'stone inlays','Foundation',x-.22,x+.22,y-.015,end,h-.033,h+.007)
    # The original stairs span the entire collider width, including the two side plazas.
    for s in (-1,1):
        x0,x1=sorted((s*21.02,s*62.95))
        g.box(S+'upper terrace','Granite',x0,x1,RECESS+.18,-58.56,0,FLOOR)
        for j in range(4):
            x=s*(34.4+j*7.42)
            g.box(S+'terrace seating','GraniteCool',x-2.37,x+2.37,-60.14,-59.22,FLOOR,1.68,.095)
            g.box(D+'seat cap','StoneLight',x-2.40,x+2.40,-60.17,-59.19,1.68,1.76,.098)


def beacon(g):
    g.section='07 Lake tower'
    x,y=42.5,-47.45
    r=5.08
    g.drum(S+'tower socle','Foundation',x,y,0,.78,r+.2,48)
    g.drum(S+'circular core','Granite',x,y,.73,35.72,r,48)
    g.drum(S+'neck','Steel',x,y,35.7,41.7,3.85,40)
    for j in range(6):
        g.drum(D+'neck louvers','Alloy',x,y,36.3+j*.87,36.39+j*.87,3.93,40)
    g.drum(S+'upper well','GlassSmoke',x,y,41.6,46.65,2.72,36)
    for i in range(1,25):
        h=i*1.42
        g.drum(D+'shaft courses','StoneMid',x,y,h,h+.036,r+.014,48)
    # A projecting lift bay faces northeast, the blade rises past both observation decks.
    a=-.73
    d=(cos(a),sin(a)); t=(-sin(a),cos(a))
    def pt(u,v,h): return (x+u*t[0]+v*d[0],y+u*t[1]+v*d[1],h)
    def solid(name,material,u1,u2,v1,v2,z1,z2):
        g.extrude(name,material,[pt(u,v,0)[:2] for u,v in [(u1,v2),(u2,v2),(u2,v1),(u1,v1)]],z1,z2)
    solid(S+'vertical blade','StoneLight',-5.28,-4.2,-4.08,1.32,.2,47.42)
    solid(S+'vertical shadow','GraniteCool',-5.37,-5.27,-3.43,-2.71,.68,47.23)
    for i in range(14):
        solid(D+'shaft slit','Frame',-5.39,-5.27,-1.2,-.45,1.6+2.79*i,3.49+2.79*i)
    for i in range(6):
        th1=a-.46+.92*i/6
        th2=th1+.92/6
        F=Face((x+5.17*cos(th1),y+5.17*sin(th1)),(x+5.17*cos(th2),y+5.17*sin(th2)))
        for j in range(12):
            h=1.13+2.16*j
            F.wall(g,S+'liftway','GlassSmoke' if i%3 else 'Glass',h,h+2.16)
            F.panel(g,D+'liftway rail','Steel',0,F.length,h,h+.084,.033)
        F.bar(g,S+'vertical trim','Steel',-.044,.044,1.10,27.05,-.22,.08)
    # Cantilevered glass box flares out toward its top, with a dark cap and articulated returns.
    solid(S+'cabin seat','Steel',-3.21,3.21,2,7.52,27.68,28.22)
    solid(S+'cabin roof','Steel',-3.55,3.55,1.1,9.41,40.26,40.77)
    for side in (-1,0,1):
        def point(u,v):
            w=3.17+.31*v
            face=7.4+1.89*v
            if not side:return pt((2*u-1)*w,face,28.18+12.1*v)
            return pt(side*w,2.1+(face-2.1)*(1-u if side>0 else u),28.18+12.1*v)
        for i in range(4):
            for j in range(8):
                P=[point(u/4,v/8) for u,v in [(i,j),(i+1,j),(i+1,j+1),(i,j+1)]]
                g.face(S+'flared lantern','Glass' if (i+j)%5 else 'GlassSmoke',P,UV)
        for i in range(5):
            g.rod(S+'cabin frames','Frame',point(i/4,0),point(i/4,1),.085,6)
        for j in range(9):
            g.rod(S+'cabin rails','Steel',point(0,j/8),point(1,j/8),.068,6)
    for z,r1 in ((41.7,4.92),(45.01,5.07)):
        g.drum(S+'observation deck','Granite',x,y,z,z+.52,r1,48)
        g.drum(S+'shadow joint','Frame',x,y,z+.52,z+.75,r1+.03,48)
        g.drum(S+'observation glazing','GlassSmoke',x,y,z+.75,z+1.41,r1-.08,48)
        g.drum(S+'handrail','Alloy',x,y,z+1.41,z+1.53,r1,48)
        for j in range(32):
            ang=tau*j/32
            g.drum(D+'rail posts','Steel',x+(r1-.04)*cos(ang),y+(r1-.04)*sin(ang),z+.72,z+1.42,.04,5)
    for z1,z2,rad,m in ((46.5,47.5,1.01,'Alloy'),(47.4,60.1,.195,'Steel'),
                        (60.0,61.8,.89,'GlassSmoke'),(59.95,60.26,1.35,'Frame'),(61.33,61.68,1.32,'Alloy'),
                        (61.65,67,.11,'Steel'),(66.89,67.26,.17,'Glow')):
        g.drum(S+'aerial',m,x,y,z1,z2,rad,16)


def court_lobby(g):
    """Door coordinates in metres: X across, Y into the room, Z above the lawn."""
    g.section='10 Northwest vestibule'
    floor,head=SIDE_FLOOR,SIDE_HEAD
    # The foundation below the lobby ends at .72. Carry the top tread through to the inner screen.
    g.box(S+'vestibule paving','Granite',-2.68,2.68,0,3.90,.72,floor)
    g.box(S+'soffit','StoneLight',-1.32,1.32,.14,3.90,3.25,3.37)
    g.box(S+'display backing','Frame',-1.32,1.32,3.78,3.90,floor,3.25)
    g.box(S+'display plinth','GraniteCool',-1.20,1.20,3.50,3.78,floor,1.13)
    g.box(S+'display crown','GraniteCool',-1.20,1.20,3.50,3.78,2.87,3.25)
    g.box(D+'display light','Glow',-1.16,1.16,3.484,3.50,2.92,3.01)
    g.box(S+'illuminated niche','StoneLight',-.44,.44,3.65,3.78,1.13,2.87)
    book_emblem(g,3.608,2.08,.76,'Gilt')
    g.box(D+'inset mat','Shadow',-1.03,1.03,.18,1.94,floor,floor+.006,.055)
    for i in range(13):
        y=.27+.13*i
        g.box(D+'mat ribs','Steel',-.99,.99,y,y+.022,floor+.006,floor+.009)
    for y in (.72,2.56):
        g.box(D+'ceiling lights','Glow',-.86,.86,y-.048,y+.048,3.222,3.25)
    g.box(S+'sliding head','Frame',-2.67,2.67,-.14,.14,head,head+.19)
    g.box(D+'track trim','Alloy',-2.62,2.62,-.163,-.14,head+.035,head+.073)
    g.box(D+'motion sensor','Steel',-.134,.134,-.191,-.142,head+.076,head+.17,.023)
    g.box(D+'sensor lens','Shadow',-.081,.081,-.201,-.191,head+.093,head+.151)
    g.box(D+'threshold','Alloy',-1.2,1.2,-.087,.087,floor,floor+.011)
    transom=Face((-2.64,0),(2.64,0))
    g.ribbon(transom,head+.19,4.41,4,depth=.132,glass='GlassSmoke',frame='Frame',transom=0)
    # An open pair of glazed sliding leaves, handles and two contrasting safety bands.
    for s in (-1,1):
        def pair(x0,x1):
            return (x0,x1) if s>0 else (-x1,-x0)
        def bar(part,mat,a,b,y0,y1,lo,hi):
            g.box(part,mat,*pair(a,b),y0,y1,lo,hi)
        bar(S+'stone jamb','StoneLight',2.62,3.70,-.50,.11,floor,4.45)
        bar(S+'jamb plinth','GraniteCool',2.60,3.72,-.52,.13,floor,1.02)
        for i in range(1,5):
            z=1.02+i*.67
            bar(D+'jamb joints','StoneMid',2.63,3.69,-.509,-.50,z,z+.016)
        bar(S+'lantern housing','Frame',3.002,3.318,-.628,-.50,1.60,3.26)
        bar(D+'opal light','Glow',3.048,3.272,-.65,-.626,1.68,3.18)
        for z in (1.69,3.13):
            bar(D+'brass ferrule','Gilt',3.022,3.298,-.666,-.648,z,z+.038)
        bar(S+'lintel return','Frame',1.20,1.30,-.103,.14,floor,head)
        bar(S+'frame','Alloy',2.50,2.62,-.103,.14,floor,head)
        bar(S+'fixed sidelight backing','Frame',1.3,2.62,.39,.45,floor,head+.19)
        for i in range(6):
            x=1.375+i*.21
            bar(D+'recess fins','Alloy',x,x+.048,.30,.39,floor,head)
        bar('Glass | fixed lights','Canopy',1.3,2.50,.082,.102,floor,head)
        bar('Glass | parked leaves','Canopy',1.355,2.445,-.085,-.062,floor+.14,head-.095)
        for x in (1.30,2.445):
            bar(S+'door stiles','Frame',x,x+.055,-.113,-.032,floor+.026,head-.03)
        for a,b in ((floor+.026,floor+.14),(head-.095,head-.03)):
            bar(S+'door rails','Alloy',1.355,2.445,-.113,-.032,a,b)
        for z,h,mat in ((1.69,.024,'Gilt'),(1.77,.079,'StoneLight')):
            bar(D+'safety bands',mat,1.355,2.445,-.091,-.085,z,z+h)
        x=s*1.49
        g.rod(D+'pulls','Gilt',(x,-.188,1.48),(x,-.188,2.17),.025,10)
        for z in (1.55,2.10):
            g.rod(D+'handle mounts','Alloy',(x,-.19,z),(x,-.075,z),.024,8)
        bar(S+'inner jamb','StoneLight',1.20,1.32,.14,3.78,1.496,3.25)
        bar(S+'wainscot','GraniteCool',1.20,1.32,.14,3.78,floor,1.47)
        bar(S+'brass dado','Gilt',1.20,1.32,.14,3.78,1.47,1.496)
        bar(D+'cove','Glow',1.184,1.20,.22,3.50,3.12,3.166)
        # A shallow book display beyond the transfer plane, framed by recessed light strips.
        bar(S+'display uprights','Alloy',.44,.49,3.50,3.78,1.13,2.87)
        bar(D+'niche lights','Glow',.399,.44,3.594,3.65,1.13,2.87)
        covers=('Granite','Steel','Gilt','Frame','StoneLight','GraniteCool')
        for row in range(5):
            h=1.13+row*.348
            bar(D+'shelves','Alloy',.49,1.20,3.505,3.78,h,h+.033)
            bar(D+'shelf lights','Glow',.51,1.18,3.512,3.533,h+.321,h+.348)
            for i in range(10):
                key=7*i+row*5+s
                x=.51+i*.066
                top=h+.225+.011*(key%8)
                bar(D+'book spines',covers[key%6],x,x+.06,3.555+.009*(key%4),3.76,h+.033,top)


def book_emblem(g,depth,height,scale,mat):
    def line(x0,h0,x1,h1):
        g.rod(D+'open book',mat,(x0*scale,depth,height+h0*scale),
              (x1*scale,depth,height+h1*scale),.018*scale,7)
    for s in (-1,1):
        x=.436*s
        for h in (-.25,-.15,-.05):
            line(0,h,x,h+.12)
        line(x,.07,x,.256)
        line(x,.256,0,.14)
    line(0,-.25,0,.14)


def court_canopy(g,sign):
    g.section='11 Northwest canopy'
    # A shallow suspended glass roof with a perimeter gutter and stainless tie rods.
    def roof(x,y):
        return x,y,4.32+.044*y
    for i in range(9):
        x=(i-4)*1.24
        g.rod(S+'glazing bars','Steel',roof(x,-3.80),roof(x,-.04),.061,8)
        if i==4:
            g.box(S+'downlight rail','Frame',-.125,.125,-3.78,0,4.017,4.141)
        if i==8:continue
        for y in (-3.78,-1.91):
            corners=[roof(u,v) for u,v in ((x+.025,y+.026),(x+1.215,y+.026),
                                            (x+1.215,y+1.844),(x+.025,y+1.844))]
            g.sheet('Glass | rain canopy','Canopy',corners,.024)
    for y in (-1.91,-.056):
        g.rod(S+'cross rails','Alloy',roof(-5,y),roof(5,y),.057,8)
    for s in (-1,1):
        x=s*4.96
        g.box(S+'gutter','Frame',x-.08,x+.08,-3.83,0,4.02,4.33)
        for x in (s*2.48,s*4.96):
            g.box(S+'wall plates','Steel',x-.148,x+.148,-.17,.02,5.04,5.51,.028)
            g.rod(S+'tension stays','Alloy',(x,-.15,5.32),(x,-3.66,4.205),.036,9)
            g.rod(D+'turnbuckles','Steel',(x,-2.92,4.44),(x,-3.28,4.326),.064,10)
            g.rod(D+'tie anchors','Steel',(x,-3.68,4.15),(x,-3.68,4.3),.104,10)
    for x in (-3.72,-1.24,0,1.24,3.72):
        g.drum(D+'downlight cans','Frame',x,-2.12,3.96,4.228,.138,12)
        g.drum(D+'downlight lenses','Glow',x,-2.12,3.936,3.96,.106,12)
    # Backlit lettering and gold detailing echo the main portico.
    g.box(S+'sign tray','Frame',-5.04,5.04,-3.96,-3.73,3.66,4.60,.068)
    g.box(S+'top cap','Alloy',-5.075,5.075,-3.982,-3.705,4.60,4.645,.073)
    g.box(D+'light slot','Glow',-4.92,4.92,-3.968,-3.95,3.692,3.723)
    g.box(D+'gilt trim','Gilt',-4.93,4.93,-3.976,-3.957,4.528,4.555)
    for s in (-1,1):
        for j,ch in enumerate('图书馆' if s<0 else '西北门'):
            sign(g,ch,(s*2.09+.87*(j-1),-3.994,4.236),.467,'Glow')
        sign(g,'LIBRARY' if s<0 else 'NORTHWEST ENTRANCE',(s*2.09,-3.983,3.876),.123,'Gilt',max_span=2.65)
        g.box(D+'flanking line','Gilt',s*4.055-.661,s*4.055+.661,-3.976,-3.958,4.124,4.15)
    book_emblem(g,-3.992,4.14,1,'Gilt')


def court_steps(g):
    g.section='12 Northwest steps'
    for i in range(5):
        h=SIDE_FLOOR*(i+1)/5
        y=-5+i*.46
        end=y+.46 if i<4 else 0
        g.box(S+'granite flight','Granite',-4.30,4.30,y,end,0,h)
        g.box(D+'nosings','StoneLight',-4.30,4.30,y-.008,y+.045,h-.032,h+.003)
        g.box(D+'anti slip','Foundation',-4.03,4.03,y+.064,y+.095,h,h+.004)
        for j in range(-3,4):
            x=j*1.06+(.26 if i%2 else -.26)
            g.face(D+'tread joints','StoneMid',[(a,b,h+.002) for a,b in
                   ((x-.009,y+.045),(x+.009,y+.045),(x+.009,end),(x-.009,end))])
        for s in (-1,1):
            x=s*4.16
            g.box(D+'cheek stones','GraniteCool',x-.135,x+.135,y-.01,end,h-.082,h+.012)
            if i in (0,2,4):
                g.box(D+'step lights','Glow',x-.093,x+.093,y-.017,y-.01,h-.06,h-.027)
    for s in (-1,1):
        x=s*3.83
        posts=[(-4.89,.15),(-3.97,.45),(-3.05,.75),(-1.80,.75),(-.42,.75)]
        for y,h in posts:
            g.drum(D+'post shoes','Steel',x,y,h,h+.063,.086,10)
            g.drum(S+'stanchions','Alloy',x,y,h,h+.928,.031,8)
        for h,r in ((.49,.022),(.94,.042)):
            for (a,lo),(b,hi) in ((posts[0],posts[2]),(posts[2],posts[-1])):
                g.rod(S+'brushed rails','Alloy',(x,a,lo+h),(x,b,hi+h),r,10)
        g.rod(D+'safety return','Alloy',(x,-4.89,.64),(x,-4.89,1.09),.039,10)


def northwest_entry(g,wall,sign):
    # OSM way 324750777 identifies the court, not a measured doorway. Keep the placement
    # and clearances in sync with CampusLibrarySide. The original east entry stays independent.
    local=Parts()
    court_lobby(local)
    court_canopy(local,sign)
    court_steps(local)
    def place(p):
        x,depth,h=p
        return wall.point(wall.length*.5+x,h,-depth)
    for name,records in local.parts.items():
        for mat,points,uv,smooth in records:
            g.parts[name].append((mat,tuple(map(place,points)),uv,smooth))


def wings(g,sign):
    # Adapted to the game entry. The notched rear, southern stem and convex lake side
    # follow the turns of OSM way/324750777 after local X=north, Y=west conversion.
    north=[(31.5,bow(31.5)),(42.5,-47.45)]
    north += [(4.13+59.53*cos(-.82+i*.068),-5.3+57.78*sin(-.82+i*.068)) for i in range(1,19)]
    back=[(58.2,17.2),(24.5,-11.9),(.6,8.4),(1.7,54.6),(-16.1,62.81),(-19.5,38.7),
          (-36.7,39.2),(-36.7,45.1),(-55.7,51.6),(-56.2,20.8),(-63.58,19.3),(-63.58,-11.4)]
    south=[(-62.6,-17.8),(-60.1,-25.1),(-56.33,-32.7),(-52.0,-39.3),(-47.0,-45.7),
           (-41.2,-51.32),(-35.4,-55.9),(-31.5,bow(31.5))]
    plan=north+back+south
    g.section='04 Reading room'
    g.extrude(S+'main roof','RoofMuted',plan,19.73,20.08)
    g.extrude(S+'base','Foundation',plan,0,.72)
    g.section='05 North crescent'
    for i,f in enumerate(edges(plan)[:-1]):
        n=max(1,round(f.length/1.7))
        L=f.length
        cap=20.28
        if i==0:
            g.section='04 Reading room'
            for j in range(4):
                h=.72+j*4.72
                g.ribbon(f,h,h+2.64,n,depth=1.1 if j<3 else .68,glass='GlassSmoke',frame='Frame')
                f.bar(g,S+'gallery apron','Granite',0,L,h+2.64,h+4.72,-1.2,.115)
                for q in range(3):
                    f.bar(g,S+'open loggia','Granite',q*L/3,q*L/3+.39,h,h+2.68,-1.13,.05)
        elif i<len(north):
            g.section='05 North crescent'
            f.wall(g,S+'reading base','GraniteCool',.72,1.97)
            if i<=12:
                g.ribbon(f,1.97,15.26,3,depth=.34,glass='GlassSmoke',transom=0,frame='Steel',rhythm=i)
                for j in range(1,6):
                    h=1.97+j*2.215
                    f.panel(g,D+'muntins','Alloy',0,L,h,h+.067,-.23)
                f.bar(g,S+'curtain ribs','Alloy',-.11,.11,1.89,15.46,-.44,.19)
                if i%3==1:
                    f.bar(g,S+'reading room piers','StoneLight',0,.46,1.37,15.57,-.51,.025)
            else:
                for j in range(3):
                    h=1.97+j*4.43
                    g.ribbon(f,h,h+2.28,3,depth=.28,glass='GlassSmoke',transom=.68)
                    f.wall(g,S+'reading apron','Granite',h+2.28,h+4.43)
            f.bar(g,S+'crescent fascia','Granite',0,L,15.26,17.89,-.57,.22)
            g.ribbon(f,17.89,19.14,1,depth=.62,glass='GlassSmoke',frame='Frame',transom=0,border=False)
            f.bar(g,S+'clerestory piers','StoneMid',0,.32,17.88,19.2,-.71,.18)
            f.bar(g,S+'floating cornice','StoneLight',0,L,19.14,cap,-.76,.23)
        elif i<len(north)+len(back)-1:
            g.section='06 West stacks'
            # L-shaped service court, three ribbon courses and a smaller raised archive.
            j=i-len(north)
            if j in (3,4,8,9):
                g.courses(f,'Granite',.72,cap,2.6,1.2)
                for u in (.20,.68):
                    f.bar(g,S+'stair windows','GlassSmoke',u*L,u*L+L*.122,1.91,18.85,.035,.09)
                    for z in (4.32,8.6,12.9,17.22):
                        f.bar(g,D+'stair rails','Alloy',u*L,u*L+L*.122,z,z+.12,.08,.16)
            else:
                for k in range(4):
                    h=.72+k*4.89
                    # The five-bay diagonal, not the neighbouring long north or west wing.
                    # Replace only the middle four panes and their apron on the ground floor.
                    if j==1 and k==0:
                        count=n//2-2
                        cut=L*count/n
                        for flank,phase in ((sub(f,0,cut),0),(sub(f,L-cut,L),n-count)):
                            flank.wall(g,S+'reading apron','Granite',h,h+1.18)
                            g.ribbon(flank,h+1.18,h+3.69,count,depth=.36,glass='GlassSmoke',frame='Alloy',rhythm=phase)
                        northwest_entry(g,f,sign)
                    else:
                        f.wall(g,S+'reading apron','Granite',h,h+1.18)
                        g.ribbon(f,h+1.18,h+3.69,n,depth=.36,glass='GlassSmoke',frame='Alloy',rhythm=k)
                    f.wall(g,S+'reading apron','Granite',h+3.69,h+4.89)
                for k in range(max(1,round(L/6))):
                    u=L*k/max(1,round(L/6))
                    f.bar(g,S+'bay breaks','StoneLight',u,u+.38,.72,cap,-.42,.13)
        else:
            g.section='08 South crescent'
            f.wall(g,S+'sill','Granite',.72,1.65)
            g.ribbon(f,1.65,14.3,n,depth=.51,glass='GlassSmoke',frame='Alloy',transom=0)
            for h in (5.43,9.68):
                f.bar(g,S+'stack bands','StoneLight',0,L,h,h+.76,-.54,.06)
            f.bar(g,S+'colonnade','Granite',0,.42,1.64,14.36,-.53,.19)
            g.courses(f,'Granite',14.3,cap,2.1,.84)
        f.bar(g,D+'edge cap','RoofZinc',0,L,cap-.027,cap+.087,-.24,.265)
    g.section='09 Roofscape'
    # Stepped roof with a glazed lantern, a separate stack penthouse and roof ventilation.
    for a,b,c,d,top in ((-38,26,-43,-16,23.72),(-52,-19,-4,29,22.08),(-14,-2,14,52,23.84)):
        for j,f in enumerate(perimeter(a,b,c,d)):
            g.ribbon(f,20.08,top-.74,max(2,round(f.length/2.44)),depth=.17,glass='GlassSmoke',transom=0)
            f.bar(g,S+'attic belt','Granite',0,f.length,top-.74,top,-.38,.1)
        g.box(S+'upper terrace','RoofZinc',a,b,c,d,top-.31,top-.03)
        for k in range(1,7):
            x=a+(b-a)*k/7
            g.box(D+'standing seams','Alloy',x-.04,x+.04,c+.4,d-.4,top-.03,top+.014)
    for x,y in ((-11,-11),(-24,-11),(-37,-11),(32,-24),(35,-32),(-45,34)):
        g.plant(x,y,20.08,7)


def build(g,b,sign):
    portico(g,sign)
    wings(g,sign)
    beacon(g)
