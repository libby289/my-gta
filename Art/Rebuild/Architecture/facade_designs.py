"""Editable assembly for each CampusLayout exterior."""
from dataclasses import dataclass
from math import ceil, cos, pi, sin

from facade_geometry import Face, Geometry, falls_between, perimeter


@dataclass(frozen=True)
class Building:
    id: str
    chinese: str
    english: str
    width: float
    depth: float
    height: float
    kind: str
    yaw: float

    @property
    def front(self):
        return -self.depth * .5

    @property
    def entry_width(self):
        return min(7.8, self.width * .36)


# Stair riser locations and roof splits reflect the reference plan's relative
# groupings, fitted entirely inside the existing game footprint.
TEACHING = {
    'teach-a': (1, -1, 5.2), 'teach-b': (2, 1, 4.9), 'teach-c': (3, 1, 4.6),
    'teach-4': (4, -1, 4.8), 'teach-5': (5, -1, 4.6), 'teach-6': (6, 1, 5.0),
    'teach-7': (7, -1, 4.9), 'teach-8': (8, 1, 4.5), 'teach-9': (9, -1, 4.9),
    'teach-10': (10, 1, 4.8), 'teach-11': (11, 1, 5.0), 'teach-12': (12, -1, 4.9),
}


def parapet(geo, faces, low, top, material='StoneLight'):
    for face in faces:
        face.bar(geo, 'Shell | parapet', material, -.09, face.length+.09, low, top, -.10, .14)
        face.bar(geo, 'Detail | coping', 'RoofZinc', -.18, face.length+.18, top-.064, top+.027, -.16, .19)


def roof(geo, x0, x1, z0, z1, height, *, top='RoofZinc', perimeter_mat='StoneLight', lip=.36, machinery=True):
    geo.prism('Shell | roof deck', top, ((x0+x1)*.5, (z0+z1)*.5, height-.13),
              (x1-x0, z1-z0, .26))
    if lip:
        parapet(geo, perimeter(x0,x1,z0,z1), height-.075, height+lip, perimeter_mat)
    if machinery:
        plant(geo, x0+(x1-x0)*.73, z0+(z1-z0)*.68, height+.01, (x1-x0)*.16)


def plant(geo, x, z, y, span):
    span = max(2., min(6.2, span))
    geo.prism('Detail | rooftop equipment', 'Frame', (x,z,y+.075), (span+.20,1.45,.15), .04)
    geo.prism('Detail | rooftop equipment', 'Alloy', (x,z,y+.52), (span,1.23,.85), .06)
    geo.prism('Detail | rooftop equipment', 'RoofZinc', (x,z,y+.98), (span+.14,1.36,.12), .06)
    geo.prism('Detail | rooftop equipment', 'Shadow', (x,z-.628,y+.52), (span-.29,.034,.59))
    for i in range(7):
        geo.prism('Detail | rooftop equipment', 'Alloy', (x,z-.665,y+.27+i*.081), (span-.34,.068,.026))
    for end in (-1,1):
        cx=x+span*.27*end
        geo.rod('Detail | rooftop equipment', 'Frame', (cx,z,y+1.04), (cx,z,y+1.10), .33, 12)
        for angle in range(4):
            dz=(angle-1.5)*.145
            half=(.31**2-dz*dz)**.5
            geo.rod('Detail | rooftop equipment', 'Alloy', (cx-half,z+dz,y+1.11), (cx+half,z+dz,y+1.11), .012, 5)


def plinth(geo, faces, height=.63):
    for face in faces:
        face.wall(geo, 'Shell | foundation', 'Foundation', -.045, height, -.018)
        if height >= .45:
            face.bar(geo, 'Detail | foundation trim', 'StoneMid', 0, face.length,
                     height-.095, height-.025, -.012, .047)


def ground_bays(geo, face, low, top, material, *, doorway=False, glass='GlassDark',
                pitch=4.6, panel_fraction=.63, depth=.29):
    center=face.length*.5
    opening=1.30
    face.panel(geo, 'Shell | foundation', 'Foundation', 0, center-opening if doorway else face.length, -.045, low)
    if doorway:
        face.panel(geo, 'Shell | foundation', 'Foundation', center+opening, face.length, -.045, low)
        face.panel(geo, 'Shell | panels', material, center-opening, center+opening, 2.96, top)
    ranges=((0,center-opening),(center+opening,face.length)) if doorway else ((0,face.length),)
    for start, end in ranges:
        count=max(1, round((end-start)/pitch))
        bw=(end-start)/count
        for i in range(count):
            xa=start+bw*i
            s=(1-panel_fraction)*bw*.5
            if bw < 2.3:
                face.panel(geo,'Shell | panels',material,xa,xa+bw,low,top)
                continue
            face.opening(geo, material, xa, xa+bw, low, top, xa+s, xa+bw-s,
                         low+.28, top-.37, glass=glass, depth=depth, sill=False)
    if doorway:
        for side in (-1,1):
            u=center+side*opening
            fine=geo.face
            edge=[face.point(u,h,v) for h,v in ((low,0),(low,-.26),(2.96,-.26),(2.96,0))]
            fine('Shell | entrance lining','Shadow',edge if side < 0 else edge[::-1])


def portal(geo, b, sign, *, material='RoofZinc', accent='Alloy', lettering='SignIvory', title=None):
    # This stays in sync with the common Unity entry collision. The middle bay
    # is unobstructed from the ramp through the world transition plane.
    width=b.entry_width
    z=b.front
    h=4.0 if b.kind=='Library' else 3.05
    center=z-1.39
    geo.prism('Shell | entry canopy',material,(0,center,h+.13),(width+2.3,3.28,.31),.035)
    geo.prism('Detail | entry metalwork',accent,(0,center,h+.296),(width+2.21,3.21,.055),.035)
    geo.prism('Detail | entry metalwork','Frame',(0,z-2.982,h+.09),(width+2.24,.09,.076),.02)
    for x in (-width*.5-.45,width*.5+.45):
        geo.prism('Shell | entry columns',accent,(x,z-2.10,h*.5),(.50,.50,h),.037)
        geo.prism('Detail | entry metalwork','Foundation',(x,z-2.10,.157),(.53,.53,.31),.047)
    for i in range(5):
        x=(i-2)*width*.183
        geo.prism('Detail | entrance lighting','Glow',(x,z-2.29,h-.037),(.49,.09,.029),.016)
    geo.prism('Shell | entrance signboard',material,(0,z-2.82,h+.616),(width+.44,.23,.69),.05)
    geo.prism('Detail | entrance signboard',accent,(0,z-2.950,h+.31),(width+.27,.025,.027),.008)
    cn, en=title or (b.chinese,b.english)
    sign(geo, cn, (0,z-2.954,h+.721), .50, lettering, max_span=width-.35)
    sign(geo, en, (0,z-2.955,h+.462), .184, lettering, max_span=width-.39)
    face=Face((-width*.5,z-.159),(width*.5,z-.159))
    center=face.length*.5
    for a,c in ((.16,center-1.31),(center+1.31,face.length-.16)):
        face.bar(geo,'Shell | tile portal','Frame',a,c,.55,2.87,-.047,.025)
        face.glazed(geo,a+.12,c-.12,.63,2.78,glass='GlassMid',frame='Alloy',depth=-.032,
                     divisions=2,transom=.73,sill=False)
    face.bar(geo,'Shell | tile portal','Frame',.16,face.length-.16,2.953,3.02,-.11,.11)


def hip(geo, x0, x1, z0, z1, eave, rise, material='RoofBlue', standing=False):
    ridge_z=(z0+z1)*.5
    inset=min((z1-z0)*.38,(x1-x0)*.29)
    a=(x0,z0,eave); b=(x1,z0,eave); c=(x1,z1,eave); d=(x0,z1,eave)
    l=(x0+inset,ridge_z,eave+rise); r=(x1-inset,ridge_z,eave+rise)
    for roof_face in ((a,b,r,l),(b,c,r),(c,d,l,r),(d,a,l)):
        geo.sheet('Shell | roof forms',material,roof_face,.12)
    for p,q in ((a,b),(b,c),(c,d),(d,a)):
        geo.rod('Shell | eave trim','RoofZinc',(p[0],p[1],p[2]-.065),(q[0],q[1],q[2]-.065),.076,6)
    geo.rod('Detail | roof seams','RoofZinc',l,r,.042,6)
    if standing:
        for n in range(1,19):
            t=n/19
            for front, back in ((a,b),(d,c)):
                p=tuple(k+(v-k)*t for k,v in zip(front,back))
                q=tuple(k+(v-k)*t for k,v in zip(l,r))
                geo.rod('Detail | roof seams','RoofBlue',(p[0],p[1],p[2]+.016),(q[0],q[1],q[2]+.016),.019,5)


def classroom(b, geo, sign):
    w,z,h=b.width*.5,b.front,b.height
    deck=h-1.30
    number, direction,pitch=TEACHING[b.id]
    faces=perimeter(-w,w,z,-z)
    for face_id, face in enumerate(faces):
        ground_bays(geo,face,.53,3.47,'StoneMid',doorway=face_id==0,
                    glass='GlassDark',pitch=pitch,panel_fraction=.68)
        count=max(3,round(face.length/(pitch if face_id%2==0 else 4.25)))
        run=face.length/count
        floors=4
        for floor in range(floors):
            low=3.47+floor*(deck-3.47)/floors
            high=3.47+(floor+1)*(deck-3.47)/floors
            for bay in range(count):
                a=run*bay
                end=(direction<0 and bay<2) or (direction>0 and bay>=count-2)
                stair=(face_id%2==0 and end and number>2)
                width=run*(.64 if stair else (.70 if number%3 else .77))
                window_low=low+(.35 if stair else .68)
                window_high=high-(.26 if stair else .44)
                face.opening(geo,'Plaster' if not stair else 'Ivory',a,a+run,low,high,
                             a+(run-width)*.5,a+(run+width)*.5,window_low,window_high,
                             glass='GlassMid' if (bay+floor+number)%6==0 else 'GlassDark',
                             depth=.23 if stair else .29,divisions=3 if width>3.5 else 2,
                             transom=.67 if stair else .74)
                if face_id%2==0 and (bay+1)%3==0 and not stair:
                    face.bar(geo,'Detail | pilaster strips','Ivory',a+run-.22,a+run-.15,
                             low+.12,high-.055,.009,.055)
                if stair:
                    face.bar(geo,'Shell | blue sun baffles','BlueTrim',a+run*.18,a+run*.22,
                             low+.06,high-.02,-.014,.21)
                elif (bay*3+floor*7+number)%17==3 and face_id!=0:
                    unit(face,geo,a+run*.67,low+.48)
            face.bar(geo,'Detail | slab edges','StoneLight',0,face.length,low,low+.094,-.035,.104)
        face.bar(geo,'Shell | blue eaves','BlueTrim',-.15,face.length+.15,deck-.18,deck+.29,-.13,.21)
        if face_id%2==0:
            downpipes(geo,face,deck,(-.45,))
    geo.prism('Shell | roof deck','RoofBlue',(0,0,deck-.07),(w*2,-z*2,.14))
    if number in (1,2,9,10):
        hip(geo,-w-.23,w+.23,z-.22,-z+.22,deck+.19,1.03, standing=True)
    else:
        wingw=min(w*.40,9.8)
        seam=(w-wingw)*direction
        left,right=sorted((seam, w*direction))
        longleft,longright=sorted((-w*direction,seam-direction*.35))
        hip(geo,longleft-.18,longright+.18,z-.22,-z+.20,deck+.19,.72,standing=True)
        hip(geo,left-.15,right+.15,z-.32,-z+.32,deck+.37,.89)
        geo.prism('Shell | stair head', 'Plaster', ((left+right)*.5, z*.14, deck+.37),
                  (right-left-.12,-z*1.55,.51))
    plant(geo,-direction*w*.38,-z*.42,deck+.10,b.width*.093)
    portal(geo,b,sign,material='BlueTrim',accent='StoneLight')
    id_x=-w+2.84
    geo.prism('Detail | department sign','BlueTrim',(id_x,z-.13,2.56),(2.20,.18,.95),.042)
    sign(geo,f'{number:02}',(id_x,z-.228,2.59),.75,'SignIvory')


def downpipes(geo, face, top, offsets):
    for offset in offsets:
        u=face.length+offset if offset<0 else offset
        geo.rod('Detail | pipework','BlueTrim',face.point(u,.22,.137),face.point(u,top-.14,.137),.049,8)
        for y in range(2,int(top),3):
            geo.rod('Detail | pipework','Alloy',face.point(u,y-.028,.136),face.point(u,y+.028,.136),.061,8)


def unit(face,geo,x,y):
    face.bar(geo,'Detail | service grills','StoneMid',x-.37,x+.37,y,y+.48,.030,.236)
    for n in range(4):
        face.bar(geo,'Detail | service grills','Shadow',x-.28,x+.28,y+.09+n*.075,y+.116+n*.075,.232,.246)


def residence(b,geo,sign):
    z,w,h=b.front,b.width*.5,b.height
    index=ord(b.id[-1])-ord('a')+1
    top=h-1.02
    stone='SandPlaster' if index%4 in (1,2) else 'Ivory'
    accent='DormSand' if index%4==1 else 'DormGray' if index%4==2 else 'DormSage' if index%4==3 else 'DormBrick'
    faces=perimeter(-w,w,z,-z)
    for face_id,face in enumerate(faces):
        ground_bays(geo,face,.58,3.25,stone,doorway=face_id==0,glass='GlassDark',pitch=4.25)
        count=max(3,round(face.length/(3.70+(index%3)*.25)))
        run=face.length/count
        balconies=face_id%2==0
        for floor in range(5):
            low=3.25+floor*(top-3.25)/5
            high=3.25+(floor+1)*(top-3.25)/5
            face.bar(geo,'Shell | slab bands',stone,0,face.length,low,low+.19,-.52,.17 if balconies else .08)
            if balconies:
                face.bar(geo,'Shell | gallery rails','Frame',.05,face.length-.05,low+1.125,low+1.185,.075,.15)
                face.bar(geo,'Detail | gallery rails','Alloy',.05,face.length-.05,low+.36,low+.413,.08,.137)
            for bay in range(count):
                a=bay*run
                if balconies and bay not in (0,count-1):
                    face.bar(geo,'Shell | gallery spandrels',accent,a,a+run,high-.28,high,-.72,.045)
                    face.bar(geo,'Shell | gallery piers',stone,a-.02,a+.27,low+.17,high-.27,-.68,.12)
                    face.bar(geo,'Shell | gallery walls','DormGray',a+.27,a+run,low+.19,low+.32,-.69,-.64)
                    Face(face.point(a+.27,0,-.69)[:2],face.point(a+run,0,-.69)[:2]).opening(
                        geo,stone,0,run-.27,low+.32,high-.28,.26,run-.56,low+.64,high-.49,
                        depth=.14,glass='GlassMid' if (floor+bay+index)%4==0 else 'GlassDark',divisions=2,sill=False)
                    for picket in range(1,7):
                        u=a+run*picket/7
                        face.bar(geo,'Detail | gallery rails','Frame',u-.019,u+.019,low+.36,low+1.146,.083,.122)
                    if (floor*3+bay+index)%7==1:
                        unit(face,geo,a+.65,low+.37)
                else:
                    width=run*.60
                    face.opening(geo, accent if bay in (0,count-1) else stone, a,a+run,low+.19,high,
                                 a+(run-width)*.5,a+(run+width)*.5,low+.71,high-.52,
                                 depth=.30 if balconies else .19,transom=.72)
        face.bar(geo,'Shell | gallery cornice','StoneLight',-.12,face.length+.12,top-.09,top+.26,-.19,.21)
        if balconies:
            downpipes(geo,face,top,(.38,-.38))
    if index%3==2:
        roof(geo,-w,w,z,-z,top+.26,lip=.26,perimeter_mat=stone)
    else:
        hip(geo,-w-.22,w+.22,z-.25,-z+.25,top+.24,.84,material='RoofMuted')
        geo.prism('Shell | stair bulkhead',accent,(-w*.35,-z*.39,top+.53),(5.3,5.1,1.21),.09)
    portal(geo,b,sign,material='Frame',accent='StoneLight')
    x=-w+2.6 if index%2 else w-2.6
    geo.prism('Detail | residence sign',accent,(x,z-.12,2.69),(2.16,.16,.91),.043)
    sign(geo,f'{index:02}',(x,z-.211,2.71),.73,'SignIvory')


def general(b,geo,sign):
    styles={
        # wall, accent, frame, bay rhythm, rooftop and envelope treatments
        'welcome': ('Ivory','Copper','RoofZinc',3,'loggia'),
        'hall': ('Plaster','DormGray','RoofZinc',4,'arts'),
        'east-cafe': ('SandPlaster','DiningJade','Frame',4,'food'),
        'west-cafe': ('Ivory','DormSand','RoofZinc',4,'food'),
        'north': ('SandPlaster','Copper','RoofZinc',4,'food'),
        'cafe-five': ('StoneLight','BlueTrim','Frame',4,'bath'),
        'lakeside': ('StoneLight','Wood','Frame',3,'books'),
        'studio': ('Plaster','BlueTrim','Frame',4,'studio'),
        'training': ('Plaster','DormSage','RoofZinc',4,'loggia'),
    }
    wall,accent,edge,nominal,style=styles[b.id]
    z,w,h=b.front,b.width*.5,b.height
    lowered=1.19 if style in ('books','studio','arts') else .62
    deck=h-lowered
    faces=perimeter(-w,w,z,-z)
    for face_id,face in enumerate(faces):
        first=3.87 if b.kind=='Library' else 3.60
        ground_bays(geo,face,.55,first,wall,doorway=face_id==0,glass='GlassDark' if style=='bath' else 'GlassMid',
                    pitch=3.75 if style=='books' else 5.15,panel_fraction=.83 if style in ('food','books','loggia') else .68)
        floors=max(1,round((deck-first)/(3.35 if style not in ('books','arts') else 3.9)))
        count=max(3,round(face.length/(nominal+.45 if face_id%2==0 else nominal)))
        run=face.length/count
        for floor in range(floors):
            low=first+floor*(deck-first)/floors
            high=first+(floor+1)*(deck-first)/floors
            for bay in range(count):
                a=bay*run
                if style=='arts' and (bay==0 or (bay+floor*2+face_id)%6 in (0,1)):
                    # Staggered double-width solid gallery panels between the taller slots.
                    face.panel(geo,'Shell | panels',wall,a,a+run,low,high)
                    for panel in range(1,3):
                        u=a+run*panel*.31
                        face.bar(geo,'Detail | cladding seams','StoneMid',u,u+.018,low+.025,high-.025,.001,.018)
                    continue
                if style=='bath':
                    # High clerestory glazing, metal exhaust grilles and stone spandrels.
                    face.opening(geo,wall,a,a+run,low,high,a+.48,a+run-.48,
                                 low+(high-low)*.57,high-.38,depth=.16,glass='GlassMid',divisions=3)
                    for j in range(3):
                        y=low+.40+j*.16
                        face.bar(geo,'Detail | exhaust louvres','Alloy',a+.59,a+run-.59,y,y+.094,-.06,.13)
                    face.bar(geo,'Shell | blue stringer',accent,a,a+run,high-.17,high,-.06,.17)
                    continue
                wide=.83 if style in ('books','food','studio') else .73
                glazed='GlassWarm' if style in ('food','books') and (bay+floor)%4==2 else ('GlassMid' if (bay+face_id)%3 else 'Glass')
                face.opening(geo, wall,a,a+run,low,high,a+run*(1-wide)*.5,a+run*(1+wide)*.5,
                             low+(.41 if style=='books' else .63),high-.42,glass=glazed,
                             depth=.32 if style!='arts' else .44,divisions=3 if style in ('studio','food') else 2,
                             transom=.73,sill=style not in ('books','loggia'))
                if style in ('studio','arts','books'):
                    for divider in range(1,3 if style=='books' else 2):
                        p=a+run*divider/(2 if style!='books' else 3)
                        face.bar(geo,'Shell | sun screen',accent,p-.050,p+.05,low+.13,high-.21,-.045,.225)
                if style in ('food','loggia') and (floor==0 or bay%2==0):
                    face.bar(geo,'Shell | brise soleil',accent,a+.08,a+run-.08,high-.332,high-.186,-.008,.43)
                    for blade in range(3):
                        p=a+(blade+.5)*run/3
                        face.bar(geo,'Detail | screen brackets',edge,p-.033,p+.033,high-.41,high-.181,.029,.43)
            face.bar(geo,'Detail | slab edges',accent,-.04,face.length+.04,low+.025,low+.16,-.045,.12)
        face.bar(geo,'Shell | fascia',accent,-.12,face.length+.12,deck-.26,deck+.155,-.145,.204)
        if face_id in (0,2):
            downpipes(geo,face,deck,(.30,-.30))
    if style=='books':
        geo.prism('Shell | roof deck','RoofZinc',(0,0,deck-.05),(2*w,-2*z,.10))
        hip(geo,-w-.49,w+.49,z-.55,-z+.55,deck+.12,1.07,standing=True)
    elif style=='studio':
        roof(geo,-w,w,z,-z,deck,top='RoofMuted',perimeter_mat=accent)
        for i in range(3):
            dim=(2*w-2.2)/3
            x=-w+1.1+(i+.5)*dim
            roof(geo,x-dim*.42,x+dim*.42,z*.72,-z*.46,deck+.73,top='RoofBlue',perimeter_mat=wall,lip=.18,machinery=False)
            Face((x-dim*.42,z*.72),(x+dim*.42,z*.72)).glazed(geo,.10,dim*.84-.10,deck+.11,deck+.72,
                                                          divisions=4,sill=False,depth=.02)
    else:
        roof(geo,-w,w,z,-z,deck,top='RoofZinc',perimeter_mat=wall)
        if style=='arts':
            wing=1 if b.id=='hall' else -1
            for start,end,y in ((.24,.91,1.12),(-.71,-.11,.67)):
                x0,x1=sorted((w*wing*start,w*wing*end))
                geo.prism('Shell | rooftop volumes',wall,((x0+x1)*.5,-z*.12,deck+y*.50),(x1-x0,-z*1.22,y),.10)
                roof(geo,x0,x1,z*.49,-z*.73,deck+y,top='RoofZinc',perimeter_mat=accent,lip=.115,machinery=False)
    short_titles={
        'west-cafe':('综合北楼 · 第一、第二食堂','NORTH WING / CANTEENS 01 · 02'),
        'east-cafe':('第三、第四、第五食堂','CANTEENS 03 / 04 / 05'),
        'north':('综合楼 · 生活服务','CAMPUS SERVICES'),
        'training':('综合南楼 · 大学生活动中心','SOUTH WING / STUDENT CENTRE'),
        'cafe-five':('学生浴室','STUDENT BATHHOUSE'),
    }
    portal(geo,b,sign,material=edge,accent=accent,title=short_titles.get(b.id))
    if style in ('food','loggia'):
        for side in (-1,1):
            x=side*(w*.68)
            # Shaded clerestory with blade ends and metal-framed awning.
            geo.prism('Shell | side awnings',accent,(x,z-.42,3.29),(w*.37,1.0,.14),.06)
            geo.prism('Detail | awning soffits','Glow',(x,z-.53,3.206),(w*.27,.055,.033))


def make_building(b,sign):
    geo=Geometry()
    if b.id=='library':
        from facade_landmarks import library
        library(b,geo,sign)
    elif b.id=='science':
        from facade_landmarks import science
        science(b,geo,sign)
    elif b.id=='sport':
        from facade_landmarks import sport
        sport(b,geo,sign)
    elif b.id=='innovation':
        from facade_landmarks import innovation
        innovation(b,geo,sign)
    elif b.kind=='Lecture':
        classroom(b,geo,sign)
    elif b.kind=='Residence':
        residence(b,geo,sign)
    else:
        general(b,geo,sign)
    return geo
