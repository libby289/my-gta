"""Landmark designs fitted to the existing exterior and doorway contracts."""
from math import ceil, cos, pi, sin, sqrt

from facade_geometry import Face, perimeter
from facade_designs import ground_bays, parapet, plant, plinth, portal, roof, downpipes


def library(b, geo, sign):
    w, front, height = b.width*.5, b.front, b.height
    rear = -front
    landing, recess = 1.20, front+1.94
    core_front = front+4.45
    lintel = landing + (height-landing)*.72
    deck = height-2.24
    title = lintel + (height-lintel)*.53
    panel_count = 40
    cheek = 4
    opening_half = w-2*w*cheek/panel_count
    span = 2*w/panel_count

    def bow(x):
        return front-.53+1.93*(x/w)**2

    for i in range(panel_count):
        x0 = -w+i*span
        x1 = x0+span
        side = i < cheek or i >= panel_count-cheek
        low = -.045 if side else lintel
        face = Face((x0,bow(x0)),(x1,bow(x1)))
        # Individual stone courses, with below-surface seams instead of decals.
        rows = [low, *[h*.680 for h in range(1,ceil(height/.680)) if low + .11 < h*.680 < height-.085], height]
        face.wall(geo,'Shell | curved stone backing','Foundation',low,height,-.032)
        for row,(bottom,top) in enumerate(zip(rows,rows[1:])):
            colored = 'GraniteCool' if side and row%13==6 else ('Granite' if (i*11+row*7)%9 else 'StoneLight')
            face.panel(geo,'Shell | ashlar courses',colored,.015,face.length-.015,bottom+.012,top-.012)
        poly = [(x0,bow(x0)+.031),(x1,bow(x1)+.031),(x1,core_front+.019),(x0,core_front+.019)]
        geo.extrude('Shell | portico masonry','Granite',poly,low,height-.028)
        face.bar(geo,'Shell | curved stone belt','GraniteCool',-.003,face.length+.003,title-.16,title-.032,-.013,.056)
        face.bar(geo,'Shell | parapet coping','StoneLight',-.016,face.length+.016,height-.106,height+.036,-.12,.107)
    title_x = opening_half*.54
    for x, glyph in ((-title_x,'图'),(0,'书'),(title_x,'馆')):
        sign(geo,glyph,(x,bow(x)-.115,title+.42),1.76,'Gilt',serif=True)

    for side in (-1,1):
        for x,radius,z in ((side*11.90,.47,front-.12),(side*6.13,.35,recess+.17)):
            high = lintel if radius>.40 else lintel-4.21
            geo.rod('Shell | granite round columns','Granite',(x,z,landing),(x,z,high),radius,24)
            geo.rod('Detail | stone bases','StoneMid',(x,z,landing),(x,z,landing+.13),radius+.065,24)
            for ring in range(1,ceil(high-landing)):
                y=landing+ring*.99
                if y<high-.025:
                    geo.rod('Detail | column joints','GraniteCool',(x,z,y),(x,z,y+.014),radius+.004,24)
    trussed_canopy(geo, opening_half*.947, front-4.28, recess+.10, landing+(lintel-landing)*.68)

    # Three recessed horizontal window courses. The first is split around the doors.
    screen = opening_half-.18
    wings = ((-screen,-3.10),(3.10,screen))
    for a,c in wings:
        strips(geo,Face((a,recess),(c,recess)),landing+.21,lintel-.09,
               ((landing+.39,landing+3.67),(landing+5.18,landing+7.11),(landing+9.66,lintel-.41)),
               'GraniteCool',max(7,round((c-a)/2.0)),depth=.22)
    center_face=Face((-3.10,recess),(3.10,recess))
    center_face.wall(geo,'Shell | entry overhang','GraniteCool',landing+3.61,landing+5.18)
    strips(geo,center_face,landing+5.18,lintel-.09,
           ((landing+5.20,landing+7.11),(landing+9.66,lintel-.41)),'GraniteCool',3)
    backing=Face((-w,core_front),(w,core_front))
    backing.wall(geo,'Shell | inner core','Shadow',-.035,deck)
    for side in (-1,1):
        x=side*(screen+2.5)
        geo.prism('Shell | deep portico returns','Granite',(x,recess+.42,7.5),(4.7,1.14,14.95),.04)
    for face in (Face((w,core_front),(w,rear)),Face((-w,rear),(-w,core_front))):
        plinth(geo,(face,),landing+.48)
        strips(geo,face,landing+.48,deck,
               ((2.7,5.2),(6.7,9.3),(10.7,13.2),(14.7,deck-.65)),
               'Granite',round(face.length/3.45),depth=.21)

    # Shallow back arc and the side service tower read clearly from the lakeside.
    def arc(x):
        return rear+.14+.61*(1-(x/w)**2)
    back_count=32
    tower_x=-w+2*w*.42
    for i in range(back_count):
        a=w-i*2*w/back_count
        c=w-(i+1)*2*w/back_count
        face=Face((a,arc(a)),(c,arc(c)))
        plinth(geo,(face,),landing+.49)
        rows=((2.26,deck-1.51),) if c>=tower_x+5.20 else ((2.48,5.3),(6.7,9.5),(10.85,13.35),(14.68,deck-.67))
        strips(geo,face,landing+.49,deck,rows,'Granite',1,depth=.20,glass='GlassSmoke')
    tower_left,tower_right=tower_x-4.1,tower_x+4.1
    tower_back=rear+.93
    tower_top=height+1.07
    for face in perimeter(tower_left,tower_right,rear-3.15,tower_back):
        plinth(geo,(face,),landing+.39)
        strips(geo,face,landing+.39,tower_top-.22,
               ((2.26,deck-.25),(deck+.37,tower_top-.58)),
               'GraniteCool',max(1,round(face.length/2.9)),depth=.19,glass='GlassSmoke')
    roof(geo,tower_left,tower_right,rear-3.15,tower_back,tower_top-.22,lip=.225,machinery=False)
    roof(geo,-w,w,core_front,rear,deck,top='RoofMuted',perimeter_mat='Granite',lip=.38)
    for x in (-w*.51,w*.47):
        geo.prism('Shell | library roof clerestory','GraniteCool',(x,rear*.13,deck+.72),
                  (w*.45,(rear-core_front)*.25,1.42),.11)
        plant(geo,x-2.6,rear*.15,deck+1.43,3.6)
    # Stone treads mirror the eight Unity box colliders at the protected landing.
    stair_width=b.width-2.10
    for level in range(8):
        y=.15*(level+1)
        near=front-6.20+level*.69
        far=recess+.18 if level==7 else near+.69
        geo.prism('Shell | library stairs','Granite',(0,(near+far)*.5,y*.5),
                  (stair_width,far-near,y))
        geo.prism('Detail | stair nosing','GraniteCool',(0,near+.052,y+.005),(stair_width,.038,.010))
        for i in range(1,20):
            x=stair_width*((i+.38*(level%2))/20-.5)
            geo.prism('Detail | stair joints','GraniteCool',(x,(near+far)*.5,y+.004),(.015,far-near-.023,.008))


def strips(geo, face, low, high, rows, clad, count, depth=.22, glass='GlassSmoke'):
    last=low
    for bottom,top in rows:
        if top<=bottom or bottom<last:
            raise ValueError(f'Invalid strip rows {rows}')
        face.wall(geo,'Shell | masonry spandrels',clad,last,bottom)
        face.bar(geo,'Detail | sill flashings','Alloy',0,face.length,bottom-.089,bottom-.057,-.035,.071)
        bay_width=face.length/count
        for i in range(count):
            a=i*bay_width
            reveal=min(.16,bay_width*.11)
            face.panel(geo,'Shell | masonry spandrels',clad,a,a+reveal,bottom,top)
            face.panel(geo,'Shell | masonry spandrels',clad,a+bay_width-reveal,a+bay_width,bottom,top)
            tone='Glass' if i%7==3 else glass
            face.glazed(geo,a+reveal,a+bay_width-reveal,bottom,top,glass=tone,
                        frame='Alloy',depth=depth,divisions=1,transom=.74,sill=False,border=.046)
        last=top
    face.wall(geo,'Shell | masonry spandrels',clad,last,high)


def trussed_canopy(geo, half, near, far, top):
    def point(x,z,h=0):
        return x,z,top-.24*(far-z)/(far-near)+h
    count=20
    for i in range(count):
        x0=-half+i*2*half/count
        x1=-half+(i+1)*2*half/count
        for j in range(4):
            za=near+(far-near)*j/4
            zb=near+(far-near)*(j+1)/4
            corners=tuple(point(x,z) for x,z in ((x0+.014,za+.012),(x1-.014,za+.012),
                                                (x1-.014,zb-.012),(x0+.014,zb-.012)))
            # Alpha glass gets its own renderer and never casts shadows in Unity.
            geo.sheet('Glass | canopy panes','Canopy',corners,.023)
            geo.rod('Shell | steel canopy truss','Steel',point(x0,za),point(x1,za),.034,7)
        geo.rod('Shell | steel canopy truss','Steel',point(x0,near),point(x0,far),.044,7)
        geo.rod('Shell | steel canopy truss','Steel',point(x0,near),point(x1,near),.058,8)
        geo.rod('Shell | steel canopy truss','Steel',point(x0,far),point(x1,far),.050,8)
        node=point((x0+x1)*.5,(near+far)*.5,-1.10)
        for x,z in ((x0,near),(x1,near),(x0,far),(x1,far)):
            geo.rod('Shell | steel canopy truss','Steel',node,point(x,z),.035,7)
        if i>0:
            geo.rod('Shell | steel canopy truss','Steel',last,node,.045,7)
        last=node
        if i%3==1:
            geo.prism('Detail | hanging lights','Frame',(node[0],node[1],node[2]-.068),(.23,.23,.16),.017)
            geo.prism('Detail | hanging lights','Glow',(node[0],node[1],node[2]-.155),(.17,.17,.018),.012)
    geo.rod('Shell | steel canopy truss','Steel',point(half,near),point(half,far),.044,7)


def science(b,geo,sign):
    w,front,h=b.width*.5,b.front,b.height
    back=-front
    lower=11.15
    base_faces=perimeter(-w,w,front,back)
    for i,face in enumerate(base_faces):
        ground_bays(geo,face,.58,3.61,'TowerStone',doorway=i==0,
                    glass='GlassDark',pitch=5.3,panel_fraction=.74)
        count=round(face.length/4.5)
        rhythm=face.length/count
        for bay in range(count):
            a=bay*rhythm
            if i==0 and abs(a+rhythm*.5-w) < w*.291:
                x0=a+.22
                x1=a+rhythm-.24
                face.opening(geo,'TowerStone',a,a+rhythm,3.61,lower,x0,x1,3.84,lower-.68,
                             glass='Glass',depth=.57,divisions=2,transom=.71,sill=False)
                if abs(a+.02-w)>1.7:
                    face.bar(geo,'Shell | double-height portico','TowerStone',a-.14,a+.21,.57,lower-.12,-.23,.33)
            else:
                face.opening(geo,'TowerStone',a,a+rhythm,3.61,lower,a+.64,a+rhythm-.70,4.37,lower-.88,
                             glass='GlassSmoke',depth=.36,divisions=3,transom=.61,sill=True)
        face.bar(geo,'Shell | podium architrave','TowerStone',-.17,face.length+.17,lower-.30,lower+.24,-.22,.26)
    roof(geo,-w,w,front,back,lower,top='RoofZinc',perimeter_mat='TowerStone',lip=.48,machinery=False)
    # Two stepped penthouse caps above tall slit-window towers, and two shallower
    # wings under them. The school reports four masses, fitted here to 33 metres.
    specs = ((-w+.65,-w*.19,front+1.10,back*.37,h-.17,0),
             (w*.16,w-.65,front+1.54,back*.45,h,1),
             (-w+.73,-w*.23,back*.39,back-.65,h*.805,2),
             (w*.22,w-.73,back*.47,back-.65,h*.85,3))
    for x0,x1,z0,z1,top,index in specs:
        science_tower(geo,x0,x1,z0,z1,lower+.02,top,index)
    cp=perimeter(-w*.21,w*.18,front+3.1,back*.91)
    for face in cp:
        strips(geo,face,lower,lower+6.57,((lower+.20,lower+5.88),),
               'TowerStone',max(2,round(face.length/1.98)),depth=.17,glass='Glass')
    roof(geo,-w*.21,w*.18,front+3.1,back*.91,lower+6.59,top='RoofZinc',perimeter_mat='TowerStone',lip=.34,machinery=False)
    portal(geo,b,sign,material='Frame',accent='TowerStone',title=('翡翠科教楼','SCIENCE CENTRE'))
    geo.prism('Shell | science name header','TowerStone',(0,front-.235,8.97),(w*.60,.55,1.57),.08)
    sign(geo,'翡翠科教楼',(0,front-.529,9.05),1.00,'Gilt')
    for label,x in (('A',-w*.48),('B',w*.49)):
        sign(geo,label,(x,front-.018,3.21),.66,'SignIvory')


def science_tower(geo,x0,x1,z0,z1,low,top,index):
    cap=top-3.32 if index<2 else top-1.81
    faces=perimeter(x0,x1,z0,z1)
    for i,face in enumerate(faces):
        bay_count=max(5,round(face.length/(1.88 if index<2 else 2.13)))
        step=face.length/bay_count
        floor_count=8 if index<2 else 6
        for bay in range(bay_count):
            a=bay*step
            width=step*(.37 if (bay+i)%3==0 else .46)
            left=a+(step-width)*.5
            right=left+width
            face.panel(geo,'Shell | tower piers','TowerStone',a,left,low,cap)
            face.panel(geo,'Shell | tower piers','TowerStone',right,a+step,low,cap)
            face.glazed(geo,left,right,low+.035,cap-.036,glass='GlassDark' if bay%3 else 'Glass',
                        frame='Frame',depth=.31,divisions=1,transom=0,sill=False,border=.047)
            for f in range(1,floor_count):
                v=low+(cap-low)*f/floor_count
                face.bar(geo,'Shell | shadow spandrels','TowerStone',left,right,v-.103,v+.14,-.26,-.16)
                if (f*7+bay*5+index+i)%37==3:
                    face.bar(geo,'Detail | projecting window boxes','GraniteCool',left-.11,right+.08,v+.12,v+.25,-.19,.21)
                    face.bar(geo,'Detail | projecting window boxes','Frame',left,right,v+.25,v+.66,-.12,.12)
            face.bar(geo,'Shell | stone fins','TowerStone',a+.015,a+.090,low+.14,cap-.09,-.035,.10)
            if (bay + i*2)%5 in (1,2) and index<2:
                face.opening(geo,'TowerStone',a,a+step,cap,top,left,right,cap+.66,top-.62,
                             depth=.32,divisions=1,transom=.58,glass='GlassSmoke',sill=False)
            else:
                face.panel(geo,'Shell | upper roof screen','TowerStone',a,a+step,cap,top)
        face.bar(geo,'Detail | crown coping','RoofZinc',-.08,face.length+.08,top-.072,top+.036,-.12,.16)
    roof(geo,x0,x1,z0,z1,top-.125,top='RoofMuted',lip=0,machinery=index<2)


def sport(b,geo,sign):
    w,z,h=b.width*.5,b.front,b.height
    wall_height=h-3.12
    roof_edge=wall_height+.21
    a=-w-.57
    c=w+.57
    split=w*.046
    shells=((a,split,.05),(split,c,.18))

    def curve(x):
        left,right,skew=shells[0] if x<=split else shells[1]
        t=(x-left)/(right-left)
        return roof_edge+(2.87+skew)*sin(pi*t)*(.93+.07*sin(pi*t))
    faces=perimeter(-w,w,z,-z)
    for i,face in enumerate(faces):
        ground_bays(geo,face,.57,3.55,'SportTile',doorway=i==0,glass='GlassDark',pitch=4.3,panel_fraction=.57)
        n=max(6,round(face.length/4.05))
        span=face.length/n
        for p in range(n):
            t=p*span
            clad='SportRed' if i in (0,1) and (p>=n-3 or (p==2 and i==1)) else 'SportTile'
            face.opening(geo,clad,t,t+span,3.55,wall_height,
                         t+.24,t+span-.24,wall_height-2.79,wall_height-.97,
                         depth=.32,glass='GlassSmoke',divisions=4,transom=0,sill=False)
            line=face.point(t,0)[0]
            cap=curve(line)-.19 if i in (0,2) else roof_edge-.18
            face.bar(geo,'Shell | pale concrete posts','SportTile',t-.105,t+.115,.53,cap,-.11,.26)
            face.bar(geo,'Detail | column footings','Foundation',t-.151,t+.159,.036,.70,-.15,.235)
        face.bar(geo,'Shell | upper concrete transoms','SportTile',0,face.length,wall_height-1.03,wall_height-.85,-.07,.145)
        face.bar(geo,'Shell | upper concrete transoms','SportTile',0,face.length,3.41,3.62,-.07,.145)
        if i in (0,2):
            for t0,t1,_ in shells:
                for p in range(18):
                    x0=max(-w,min(w,t0+(t1-t0)*p/18)); x1=max(-w,min(w,t0+(t1-t0)*(p+1)/18))
                    if x1-x0<.003:
                        continue
                    y0=max(wall_height+.015,curve(x0)-.29)
                    y1=max(wall_height+.015,curve(x1)-.29)
                    z_side=z if i==0 else -z
                    pts=((x0,z_side,wall_height-.055),(x1,z_side,wall_height-.055),(x1,z_side,y1),(x0,z_side,y0))
                    geo.face('Shell | dark spandrel clerestory','GlassSmoke',pts if i==0 else pts[::-1])
    for t0,t1,_ in shells:
        for band in range(22):
            x0=t0+(t1-t0)*band/22
            x1=t0+(t1-t0)*(band+1)/22
            y0,y1=curve(x0),curve(x1)
            near,far=z-1.28,-z+1.28
            geo.sheet('Shell | blue vaulted roof','SportBlue',((x0,near,y0),(x1,near,y1),(x1,far,y1),(x0,far,y0)),.16)
            for z_side in (near,far):
                geo.rod('Shell | blue vault fascias','SportEdge',(x0,z_side,y0-.064),(x1,z_side,y1-.064),.080,6)
                geo.rod('Shell | blue vault fascias','RoofZinc',(x0,z_side,y0-.216),(x1,z_side,y1-.216),.054,6)
            geo.rod('Detail | roof seams','SportEdge',(x0,near,y0+.015),(x0,far,y0+.015),.020,5)
        for x in (t0,t1):
            geo.rod('Shell | blue vault gutters','SportEdge',(x,z-1.27,roof_edge-.10),(x,-z+1.27,roof_edge-.10),.096,7)
    portal(geo,b,sign,material='BlueTrim',accent='SportTile')
    for x in (-w*.49,w*.51):
        face=Face((x-2.35,z-.19),(x+2.35,z-.19))
        face.bar(geo,'Detail | sport hall signage','BlueTrim',0,4.70,3.87,4.49,-.08,.025)
        sign(geo,'体育馆',(x,z-.222,4.18),.43,'SignIvory')


def innovation(b,geo,sign):
    w,z,h=b.width*.5,b.front,b.height
    podium=4.07
    top=h-2.32
    for i,face in enumerate(perimeter(-w,w,z,-z)):
        ground_bays(geo,face,.59,podium,'StoneLight',doorway=i==0,
                    glass='Glass',pitch=3.65,panel_fraction=.90,depth=.39)
        n=round(face.length/(8.65 if i%2==0 else 6.2))
        step=face.length/n
        for bay in range(n):
            a=bay*step
            panel_h = top+(.33 if (bay+i)%2 else -.13)
            face.opening(geo,'StoneLight',a,a+step,podium,panel_h,a+.68,a+step-.68,
                         podium+.21,panel_h-1.17,depth=.55,glass='GlassMid',divisions=5,transom=.62,sill=False)
            face.bar(geo,'Shell | white framed bays','Ivory',a+.21,a+step-.22,panel_h-1.16,panel_h-.05,-.24,.42)
            for offset in (.43,step-.72):
                face.bar(geo,'Shell | white framed bays','Ivory',a+offset,a+offset+.25,podium+.21,panel_h-.45,-.17,.35)
            for slat in (.19,.23,.27):
                pos=a+step*slat
                face.bar(geo,'Shell | aluminum sunscreens','BlueTrim',pos-.038,pos+.038,podium+.59,panel_h-1.02,-.10,.175)
            if bay%2==0 or i==1:
                face.bar(geo,'Shell | warm horizontal fins','Copper',a+step*.45,a+step*.85,
                         podium+4.45,podium+4.59,-.02,.51)
        face.bar(geo,'Shell | entry deck soffit','Alloy',-.13,face.length+.13,podium-.31,podium+.11,-.10,.33)
    roof(geo,-w,w,z,-z,top-.11,top='RoofZinc',perimeter_mat='StoneLight',lip=.37)
    x0,x1=w*.30,w*.90
    tower_top=h+.03
    for face in perimeter(x0,x1,-z*.16,-z*.85):
        strips(geo,face,top-.11,tower_top,((top+.18,tower_top-.36),),
               'TowerStone',max(3,round(face.length/1.38)),depth=.19,glass='GlassDark')
    roof(geo,x0,x1,-z*.16,-z*.85,tower_top,top='RoofMuted',lip=.17,machinery=False)
    portal(geo,b,sign,material='Frame',accent='Copper',title=('工程训练中心','ENGINEERING TRAINING'))
