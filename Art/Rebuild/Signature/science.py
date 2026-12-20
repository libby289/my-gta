"""East and west main blocks, lower teaching wings and the two glazed cross-links."""
from fabric import S,D,UV,Face,perimeter,sub


def main_block(g,side,height):
    a,b=sorted((side*13.25,side*55.65))
    y0,y1=-3.75,27.22
    g.section=('01 West' if side<0 else '02 East')+' tower'
    ctr=(a+b)/2
    stone='TowerStone'
    # Keep the lower hall, both links and podium at their surveyed thresholds. The
    # 17 repeated levels between the two-storey base and crown define the skyline.
    deck = height-5.65
    pitch = (deck-6.85)/17
    for k,f in enumerate(perimeter(a,b,y0,y1)):
        front=k in (0,2)
        L=f.length
        start=16.15 if k==0 else 0.
        if not start:
            f.wall(g,S+'socle','Foundation',0,.59)
            g.ribbon(f,.59,6.07,round(L/1.57),depth=1.26,glass='GlassDark',frame='Frame',transom=.58)
            for j in range(6):
                p=(L-.92)*j/5+.46
                f.bar(g,S+'colonnade','StoneMid',p-.46,p+.46,.08,6.46,-1.34,.11)
                for h in (1.2,2.4,3.6,4.8):
                    f.panel(g,D+'pier courses','Shadow',p-.46,p+.46,h,h+.018,.118)
            f.bar(g,S+'piano nobile',stone,0,L,6.07,6.85,-1.31,.16)
        mirrored=(k==0 and side>0) or (k==2 and side<0) or (k==1 and side<0) or (k==3 and side>0)
        # Each inner side has a broad service blade, a separate slit and a double rib.
        n=16 if front else 10
        throat=8.55 if front else 9.2
        outer=1.85 if front else 3.1
        lo,hi=outer,L-throat
        def pair(p,q): return (L-q,L-p) if mirrored else (p,q)
        for p,q in [(0,lo),(hi,hi+2.1),(hi+3.62,L)]:
            u,v=pair(p,q)
            g.courses(sub(f,u,v),stone,max(start,6.85),height,1.45,1.29)
            f.bar(g,S+'return blades',stone,u+.024,v-.024,deck-.05,height-.078,-1.12,-.042)
        bands=[(lo,hi,n),(hi+2.1,hi+3.62,1)]
        for p,q,count in bands:
            u,v=pair(p,q)
            # The clerestory is really open. Roof sits below it, with an inner edge and flashing.
            f.bar(g,S+'floating crown',stone,u,v,height-2.92,height,-1.08,0)
            f.bar(g,S+'crown reveal','GraniteCool',u,v,height-2.96,height-2.885,-1.1,.02)
            f.bar(g,S+'slot sill',stone,u,v,deck-.09,deck+.37,-1.04,.04)
            for j in range(count+1):
                t=u+j*(v-u)/count
                fin=.13 if j%4 else .18
                f.bar(g,S+'limestone fins',stone,t-fin,t+fin,max(6.77,start),deck+.15,-.48,.14)
                if j%2==0 or j==count:
                    f.bar(g,S+'crown ribs',stone,t-fin,t+fin,deck+.15,height,-.72,.14)
                else:
                    f.bar(g,D+'crown seam','StoneMid',t-.02,t+.02,height-2.9,height-.02,0,.04)
            for row in range(17):
                bot=6.85+row*pitch
                top=bot+pitch
                if top<=start: continue
                lip=max(bot,start)
                if lip < bot+.52:
                    f.panel(g,S+'opaque spandrel','GraniteCool',u,v,lip,bot+.52,-.34)
                    f.bar(g,S+'floor edge',stone,u,v,bot+.42,bot+.58,-.44,-.20)
                for j in range(count):
                    x=u+j*(v-u)/count
                    t=x+(v-u)/count
                    mat=('GlassSmoke','Glass','GlassDark','GlassSmoke','Glass')[((j*7+row*3+k*5+side)%13)%5]
                    f.panel(g,S+'vision glass',mat,x,t,max(bot+.52,start),top,-.41,UV)
                f.panel(g,D+'fanlights','Frame',u,v,top-.86,top-.79,-.33)
                f.panel(g,D+'window head','Frame',u,v,top-.084,top,-.33)
            for j in range(count):
                t=u+(j+.5)*(v-u)/count
                f.panel(g,D+'split mullions','Frame',t-.033,t+.033,max(6.86,start),deck,-.365)
        f.bar(g,D+'cap flashing','RoofZinc',-.04,L+.04,height-.053,height,-1.13,.045)
    g.box(S+'tower terrace','RoofZinc',a+.12,b-.12,y0+.12,y1-.12,deck-.37,deck+.07)
    g.box(S+'lift motor room','StoneMid',a+10,b-10,5,18,deck+.05,deck+2.11,.16)
    g.box(D+'lift coping','RoofMuted',a+9.78,b-9.78,4.8,18.2,deck+2.11,deck+2.22)
    for s in (-1,1):
        g.plant(ctr+s*6,22.1,deck+.07,8)
        g.plant(ctr+s*5,.8,deck+.07,6)
    for i in range(-2,3):
        g.box(D+'roof conduit','Alloy',ctr+i*.42-.08,ctr+i*.42+.08,1.5,21,deck+.11,deck+.27)


def wing(g,side):
    g.section='03 West wing' if side<0 else '04 East wing'
    x0,x1=sorted((side*12.5,side*95.82))
    plan=[(12.5,-27.32),(95.82,-27.32),(95.82,27.32),(55.65,27.32),
          (55.65,-3.66),(13.25,-3.66),(12.5,-3.66)]
    if side<0: plan=[(-x,y) for x,y in reversed(plan)]
    g.extrude(S+'wing terrace','RoofMuted',plan,15.72,16.16)
    # The front corners are proud of the ground floor curtain wall.
    front=Face((x0,-27.32),(x1,-27.32))
    outer=Face((95.82,-27.32),(95.82,27.32)) if side>0 else Face((-95.82,27.32),(-95.82,-27.32))
    rear=Face((95.82,27.32),(55.65,27.32)) if side>0 else Face((-55.65,27.32),(-95.82,27.32))
    inner=Face((side*12.5,-3.66),(side*12.5,-27.32)) if side>0 else Face((-12.5,-27.32),(-12.5,-3.66))
    for k,f in enumerate([front,outer,rear,inner]):
        n=(10,7,5,3)[k]
        L=f.length
        w=L/n
        f.wall(g,S+'footing','Foundation',0,.52)
        g.ribbon(f,.52,5.42,n*5,depth=1.4,glass='GlassDark',frame='Frame',transom=.62,spandrel=.31)
        f.bar(g,S+'beam','TowerStone',0,L,5.42,6.52,-1.44,.16)
        f.bar(g,S+'beam reveal','Shadow',0,L,5.45,5.54,-1.43,.17)
        g.ribbon(f,6.52,9.55,n*5,depth=.71,glass='GlassSmoke',frame='Frame',transom=.34)
        for i in range(n+1):
            t=.49+(L-.98)*i/n
            f.bar(g,S+'giant order','StoneMid',t-.49,t+.49,.02,5.45,-1.47,.11)
            f.bar(g,S+'loggia piers','TowerStone',t-.45,t+.45,6.5,9.68,-.74,.08)
            for h in (1.42,2.72,4.02,7.56,8.63):
                off=.116 if h<5 else .085
                f.panel(g,D+'pier reveals','Foundation',t-.445,t+.445,h,h+.022,off)
        f.bar(g,S+'upper architrave','TowerStone',0,L,9.55,10.61,-.85,.17)
        f.bar(g,D+'drip','GraniteCool',0,L,9.56,9.68,-.11,.18)
        g.ribbon(f,10.61,15.33,n*4,depth=.46,glass='Glass',frame='Frame',transom=.52,spandrel=.25)
        for j in range(n*4+1):
            t=L*j/(n*4)
            f.bar(g,S+'attic fins','TowerStone',t-.168,t+.168,10.55,15.35,-.49,.085)
        f.bar(g,S+'roof frieze','TowerStone',0,L,15.33,16.62,-.54,.148)
        f.bar(g,D+'perimeter coping','Alloy',0,L,16.61,16.70,-.54,.165)
        for j in range(1,n*4):
            t=j*w/4
            for h1,h2 in ((5.42,6.52),(9.55,10.61),(15.33,16.61)):
                f.panel(g,D+'facade joints','StoneMid',t-.015,t+.015,h1,h2,.174)
    # Close inner corner returns below the podium cornice.
    x=side*12.68
    g.box(S+'court return','StoneMid',x-.17,x+.17,-27.31,-26.02,.05,9.53)
    for j,x in enumerate((18.3,67.0,88.4)):
        X=x*side
        w=4.4 if j==0 else 3.0
        # Bookend service cores in darker cladding, continued above the roof.
        g.box(S+'wing cores','StoneMid',X-w,X+w,-27.424,-17,5.96,18.74,.085)
        f=Face((X-w+.09,-27.446),(X+w-.09,-27.446))
        g.courses(f,'StoneMid',6.04,18.7,1.45,1.1,.012)
        g.box(D+'core top','RoofZinc',X-w,X+w,-27.458,-17,18.74,18.82)
        for t in (0,1):
            f.bar(g,S+'core vents','Frame',w-1.55,w+1.55,16.88+t*.58,17.29+t*.58,.017,.038)
        if j>0:
            f.bar(g,S+'stair slit','GlassDark',w-.73,w+.73,6.72,15.4,.016,.084)
            for i in range(6):
                f.bar(g,D+'stair rail','Alloy',w-.76,w+.76,7+i*1.43,7.09+i*1.43,.078,.13)
    for i in range(3):
        g.plant(side*(29+11*i),-10.3,16.16,7.2)
        g.plant(side*76,2+i*8,16.16,8.8)
    for i in range(4):
        g.box(D+'roof drains','RoofZinc',x0+1,x1-1,-15.5+i*2.55,-15.42+i*2.55,16.16,16.19)


def bridges(g):
    g.section='05 Cross links'
    for idx,(a,b,near,far,lo,hi,n) in enumerate(((-12.6,12.6,-27.31,-16.6,9.55,16.62,20),
                                               (-13.3,13.3,13.4,26.52,8.0,15.13,16))):
        g.box(S+'bridge soffit','StoneMid',a,b,near,far,lo,lo+.91)
        g.box(S+'bridge roof','TowerStone',a,b,near,far,hi-1.24,hi)
        g.box(S+'zinc roof','RoofZinc',a+.05,b-.05,near+.32,far-.32,hi,hi+.04)
        for k,f in enumerate(perimeter(a,b,near,far)):
            if k not in (0,2): continue
            g.ribbon(f,lo+.91,hi-1.24,n,depth=.36,glass='Glass',transom=.51)
            for j in range(0,n+1,2):
                t=j*f.length/n
                f.bar(g,S+'link frames','TowerStone',t-.14,t+.14,lo+.82,hi-1.1,-.46,.08)
            f.bar(g,S+'crossbar','Alloy',0,f.length,lo+3.26,lo+3.42,-.41,.09)
            f.bar(g,S+'central pier','StoneMid',f.length*.5-.63,f.length*.5+.63,lo+.76,hi-1.13,-.42,.085)

# The south link spans two separate lobbies, not a glazed wall across the axis.
# Coordinates shared with CampusSciencePassage. The west lobby opens into the arcade.
FLOOR=.078
HALF=6.25
DOOR_Z=-22.


def paving(g):
    g.section='06 Paved court'
    g.box(S+'granite slab','StoneMid',-12.5,12.5,-27.5,27.5,0,FLOOR)
    # One continuous slab carries the controller. The slightly raised inlays are visual only.
    def inset(name,mat,x0,x1,y0,y1,h):
        g.face(D+name,mat,[(x0,y0,h),(x1,y0,h),(x1,y1,h),(x0,y1,h)])
    for i in range(-9,10):
        x=i*1.25
        inset('bed joints','Foundation',x-.009,x+.009,-27.5,27.5,.081)
    for i in range(-21,22):
        y=i*1.25
        inset('cross joints','Foundation',-12.5,12.5,y-.009,y+.009,.082)
    for side in (-1,1):
        g.box(S+'tower plinth','GraniteCool',*sorted((side*12.5,side*13.25)),-3.66,27.32,0,FLOOR)
        for x,w,mat in [(3.75,.18,'Foundation'),(4.04,.032,'TowerStone'),(4.35,.05,'Foundation')]:
            inset('parallel borders',mat,side*x-w,side*x+w,-27.5,27.5,.085)
        for i in range(-5,6):
            y=i*5
            inset('court bands','Foundation',*sorted((side*4.4,side*12.5)),y-.14,y+.14,.084)
        for i in range(-11,11):
            y=i*2.5
            inset('drains','Frame',side*5.62-.08,side*5.62+.08,y+.03,y+2.47,.086)
            for j in range(1,16):
                t=y+j*.15625
                inset('drain slots','Alloy',side*5.62-.08,side*5.62+.08,t-.018,t+.018,.089)


def arcade(g,sign):
    g.section='07 South undercroft'
    # Retain the clerestory and inscription, with the lowest structure well above pedestrians.
    g.box(S+'south transfer beam','TowerStone',-12.5,12.5,-27.5,-16.5,5.88,6.54)
    for f in (Face((-12.5,-27.5),(12.5,-27.5)),Face((12.5,-16.5),(-12.5,-16.5))):
        g.ribbon(f,6.54,9.56,18,depth=.32,glass='GlassDark',frame='Frame',transom=.62)
        f.bar(g,S+'beam trim','GraniteCool',0,25,5.91,6.03,-.04,.05)
    g.box(S+'inscription bed','Frame',-6.2,6.2,-27.56,-27.08,6.04,7.89)
    sign(g,'翡 翠 科 教 楼',(0,-27.606,7.08),1.04,'Gilt',max_span=11.7)
    sign(g,'S C I E N C E   C E N T R E',(0,-27.61,6.32),.212,'SignIvory',max_span=6.15)
    for side in (-1,1):
        x=side*18.3
        g.box(S+'wayfinding totem','Frame',x-1,x+1,-27.58,-27.48,7.3,9.28,.03)
        sign(g,'A' if side<0 else 'B',(x,-27.635,8.29),1.45,'SignIvory')
        a,b=sorted((side*HALF,side*12.5))
        for f in (Face((a,-27.5),(b,-27.5)),Face((b,-16.5),(a,-16.5))):
            f.wall(g,S+'skirting','Foundation',0,.46)
            g.ribbon(f,.46,5.9,5,depth=.25,glass='GlassDark',frame='Frame',transom=.6)
        for y in (-27.,-17.):
            pier(g,side*6.79,y,5.9)
        # Face normals point into the passage. Leave the west doorway clear down to grade.
        x=side*HALF
        f=Face((x,-27.5),(x,-16.5)) if side<0 else Face((x,-16.5),(x,-27.5))
        for lo,hi in ([(0,4.2),(6.8,11)] if side<0 else [(0,11)]):
            edge=sub(f,lo,hi)
            edge.wall(g,S+'sill','Foundation',0,.35)
            g.ribbon(edge,.35,3.3,3 if side<0 else 8,depth=.16,glass='GlassDark',frame='Frame',transom=.7)
        g.ribbon(f,3.71,5.90,8,depth=.16,glass='GlassSmoke',frame='Frame',transom=0)
        f.bar(g,S+'fascia','StoneMid',0,11,3.3,3.71,-.20,.016)
        if side<0:
            f.bar(g,S+'entry header','Frame',2.76,8.24,2.49,3.54,-.24,.076)
            # The door leaves, vestibule and their collision shapes are generated in Unity.
            f.bar(g,D+'light strip','Glow',2.83,8.17,2.47,2.51,.08,.12)
    for idx,(near,far,h,w) in enumerate(((-27.5,-16.5,5.88,6.25),(13.4,26.52,8.,13.25))):
        g.section='08 South soffit' if idx==0 else '09 North soffit'
        for i in range(1,15):
            t=near+(far-near)*i/15
            g.box(D+'ceiling joints','Foundation',-w,w,t-.018,t+.018,h-.023,h)
        for x in (-4.5,-2.25,0,2.25,4.5):
            g.box(D+'recessed channels','Frame',x-.115,x+.115,near+.18,far-.18,h-.069,h-.012)
            for j in range(3):
                t=near+.56+j*(far-near-1.12)/3
                g.box(D+'linear lighting','Glow',x-.062,x+.062,t,t+(far-near-1.12)/3-.18,h-.088,h-.067)
        for y in (near+.28,far-.28):
            g.box(S+'architrave','TowerStone',-w,w,y-.22,y+.22,h-.44,h)
            g.box(D+'architrave reveal','GraniteCool',-w,w,y-.235,y+.235,h-.39,h-.335)
    for s in (-1,1):
        for y in (14.1,25.82):pier(g,s*9.3,y,8.)


def pier(g,x,y,top):
    g.box(S+'limestone piers','TowerStone',x-.49,x+.49,y-.49,y+.49,FLOOR,top,.06)
    g.box(S+'granite plinths','Foundation',x-.54,x+.54,y-.54,y+.54,FLOOR,.55,.06)
    for i in range(1,int(top)):
        g.box(D+'pier joints','GraniteCool',x-.496,x+.496,y-.496,y+.496,i,i+.025,.06)
    g.box(D+'base reveal','Alloy',x-.52,x+.52,y-.52,y+.52,.55,.59,.06)


def build(g,b,sign):
    for s in (-1,1):
        main_block(g,s,b.height)
        wing(g,s)
    bridges(g)
    paving(g)
    arcade(g,sign)
