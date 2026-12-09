"""Fittings and exhibit pieces for the shared campus rooms."""
from math import cos, pi, sin
from random import Random

from mathutils import Vector

from interior_furniture import book


def luminaire(w):
    # Suspended 3.12m fixture, positioned using its mounting-plane origin.
    w.box('Powder-coated extruded shell',(0,0,-.025),(3.12,.329,.102),'Ink',.026,segments=2)
    w.box('Anodized lower bezel',(0,0,-.080),(3.09,.302,.049),'Gasket',.012)
    w.box('Regressed prismatic diffuser',(0,0,-.108),(2.871,.216,.023),'Luminous',.010)
    for y in (-.103,.103):
        w.box('Diffuser stop',(0,y,-.109),(2.881,.009,.015),'Porcelain',.004)
    for x in (-1.19,1.19):
        w.box('Small end shield',(x*1.258,0,-.08),(.110,.282,.042),'Graphite',.009)
        w.rod('Suspension cable',(x,0,.072),(x,0,.310),.0055,'Steel',8)
        w.box('Mounting canopy',(x,0,.318),(.13,.16,.035),'Porcelain',.008)


def monitor(w):
    w.box('Cast stand foot',(0,.021,.017),(.304,.252,.030),'Ink',.013,segments=2)
    w.strut('Monitor riser',(0,.076,.033),(0,.113,.323),.075,.052,'Steel',.008)
    w.box('Monitor housing',(0,.071,.376),(.864,.090,.488),'Ink',.018,segments=2)
    w.box('Lower control fascia',(0,.022,.151),(.828,.018,.039),'Graphite',.007)
    w.box('Screen coating',(0,.019,.389),(.819,.018,.437),'Screen',.005)
    w.rod('Power LED',(.346,.012,.151),(.346,.006,.151),.005,'Celadon',8)
    w.tube('Cable loop',[(.019,.117,.307),(.068,.135,.276),(.086,.157,.175),(.069,.140,.032),(.137,.234,.014)],.006,'Rubber',7)
    w.box('Keyboard lower case',(0,-.368,.014),(.620,.201,.025),'Graphite',.011,segments=2)
    w.box('Keyboard keys',(0,-.371,.027),(.576,.172,.010),'Keys',.003)
    w.cushion('Mouse',( .412,-.353,.024),(.078,.115,.037),'Ink',.031,crown=.008)
    w.box('Mouse wheel',(.412,-.385,.044),(.009,.021,.014),'Gasket',.004)


def board(w, surface):
    panel_w = 4.8
    actual = 'Chalk' if surface=='chalk' else 'DryBoard'
    w.box('Wall cleat',(0,.042,0),(panel_w-.14,.057,1.83),'Ink',.008)
    w.box('Writing panel',(0,-.021,0),(panel_w-.12,.035,1.77),actual,.006)
    for x in (-2.38,2.38):
        w.box('Vertical aluminum channel',(x,-.024,0),(.055,.064,1.86),'Steel',.009)
    for z in (-.916,.916):
        w.box('Horizontal aluminum channel',(0,-.024,z),(panel_w,.073,.055),'Steel',.009)
    w.box('Extruded pen tray',(0,-.100,-.930),(panel_w-.18,.187,.031),'Graphite',.008)
    w.box('Tray return',(0,-.188,-.916),(panel_w-.20,.013,.028),'Steel',.004)
    for i in range(3):
        w.rod('Chalk' if surface=='chalk' else 'Dry marker',(-.39+i*.22,-.147,-.900),(-.31+i*.22,-.150,-.899),.0087,
               ['Porcelain','Ochre','SkyBlue'][i],10)
    w.box('Felt eraser',(1.40,-.141,-.888),(.146,.061,.042),'Veneer',.007)


def poster(w, variant):
    w.box('Shadow box frame',(0,.014,0),(1.53,.096,1.18),'Ink',.014,segments=2)
    w.box('Linen mat',(0,-.039,0),(1.445,.019,1.09),'Linen',.006)
    w.box('Print',(0,-.051,.063),(1.206,.009,.861),'Print' if variant==0 else 'PaintStudy',.001)
    w.label('Exhibit caption',(0,-.053,-.444),.41,.076,'Paper','Ink')


def easel(w):
    for side in (-1,1):
        w.strut('Splayed beech upright',(side*.43,-.28,.029),(side*.152,.086,1.987),.060,.063,'Ash',.007)
        w.box('Rubber foot',(side*.426,-.276,.033),(.087,.086,.056),'Rubber',.009)
    w.strut('Hinged rear leg',(0,.409,.027),(0,.112,1.839),.068,.065,'Ash',.007)
    w.strut('Brace',(-.303,-.106,.802),(.303,-.106,.802),.039,.042,'Cherry')
    w.strut('Rear hinge stay',(0,.224,.932),(0,-.071,.886),.034,.033,'Steel')
    w.box('Canvas tray',(0,-.092,1.008),(.847,.158,.059),'Cherry',.009)
    w.box('Tray lip',(0,-.166,1.050),(.851,.022,.042),'Ash',.004)
    w.box('Mounted canvas',(0,-.065,1.441),(.829,.050,.798),'Linen',.007,tilt=-9)
    w.box('Original study on canvas',(0,-.094,1.438),(.770,.006,.745),'PaintStudy',.001,tilt=-9)
    w.box('Tension screw housing',(0,-.016,1.839),(.152,.119,.046),'Cherry',.009)
    w.rod('Tension screw',(0,-.079,1.840),(0,-.109,1.840),.018,'Brass',12)


def plinth(w, variant):
    wide = 1.50 if variant>=3 else 1.22
    depth = 1.42 if variant>=3 else 1.22
    stand = 1.04 if variant>=3 else 1.0
    w.box('Shadow-gap floor shoe',(0,0,.055),(wide-.11,depth-.11,.103),'Ink',.011)
    w.box('Honed exhibition pedestal',(0,0,stand*.53),(wide,depth,stand*.94),'Stone',.029,segments=2)
    w.box('Dark seating pad',(0,0,stand+.028),(.63,.62,.057),'Ink',.017)
    w.label('Museum object label',(0,-depth*.501,stand*.78),.28,.127,'Porcelain','Graphite')
    shape = variant % 3
    if shape == 0:
        profile = [(.148,0),(.19,.057),(.215,.145),(.234,.268),(.216,.353),(.16,.422),(.092,.482),(.089,.59),(.118,.613),
                   (.123,.633),(.101,.648),(.082,.633),(.072,.616),(.069,.486),(.106,.402),(.163,.315),(.161,.175),(.128,.039),(.110,.016)]
        w.turned('Wheel-thrown celadon vase',profile,(0,0,stand+.052),'Celadon',28,
                 warp=lambda r,z,a: (r*cos(a)*(1+.022*cos(11*a)),r*sin(a)*(1+.022*cos(11*a)),z))
    elif shape == 1:
        path = []
        for i in range(44):
            a = i*pi/35
            path.append((.26*cos(a),.12*sin(a)*cos(a)+.081*sin(3*a),stand+.33+.273*sin(a)))
        w.tube('Looped bronze study', path, .047,'Brass',12)
        w.turned('Bronze shoe',[(.079,0),(.074,.078)],(.234,.018,stand+.057),'Brass',16)
        w.turned('Bronze shoe',[(.076,0),(.059,.060)],(-.248,.017,stand+.057),'Brass',16)
    else:
        # Small interpretive model of a Huizhou-style courtyard façade.
        w.box('Model site',(0,0,stand+.089),(.87,.724,.056),'Cherry',.012)
        w.box('Masonry walls',(0,.062,stand+.242),(.698,.425,.257),'Porcelain',.009)
        w.box('Courtyard wall',(0,-.26,stand+.203),(.647,.049,.180),'Porcelain',.005)
        for side in (-1,1):
            x = side*.364
            for j in range(3):
                yy = -.157+j*.149
                zz = stand+.272+j*.066
                w.box('Stepped gable wall',(x,yy,zz),(.048,.161,.321-j*.03),'Porcelain',.004)
                w.box('Dark tile coping',(x,yy,zz+.160-j*.015),(.077,.170,.022),'Ink',.004)
            w.box('Pitched roof',(.0,.066+side*.105,stand+.408),(.699,.257,.041),'Graphite',.006,tilt=-side*23)
            for i in range(11):
                x = (i-5)*.061
                w.rod('Roof tile seam',(x,.066+side*.222,stand+.363),(x,.066,stand+.449),.009,'Ink',7)
            w.box('Timber shutters',(x*.46,-.154,stand+.272),(.076,.018,.099),'Cherry',.005)
        w.box('Recessed door',(0,-.157,stand+.213),(.077,.017,.143),'Ink',.003)


def planter(w):
    rng = Random(618)
    profile = [(.187,0),(.188,.017),(.218,.035),(.28,.416),(.284,.444),(.28,.47),(.262,.47),(.257,.444),(.254,.425),(.211,.036),(.179,.036)]
    w.turned('Thrown stoneware planter',profile,(0,0,0),'Terracotta',24)
    w.turned('Visible soil',[(.242,.399),(.247,.425)],(0,0,0),'Soil',18)
    for i in range(13):
        a = i*2.39996
        r = .18+.20*rng.random()
        base = Vector((r*.58*cos(a),r*.58*sin(a),.59+.37*rng.random()))
        stem = base.copy()
        stem.x *= .45
        stem.y *= .45
        stem.z = .44+(base.z-.44)*.52
        w.tube('Stem',[(.014*cos(a),.014*sin(a),.424),stem,base],.005,'Moss',6)
        length = rng.uniform(.17,.35)
        width = length*rng.uniform(.27,.43)
        along = Vector((cos(a),sin(a),rng.uniform(-.08,.47))).normalized()
        lateral = Vector((-sin(a),cos(a),0))
        vertices, uv, faces = [], [], []
        for j in range(7):
            t = j/6
            for k in range(3):
                s = k-1
                point = base + along*(length*t) + lateral*(s*width*max(.022,sin(t*pi))**.73*.63)
                point.z += length*.23*sin(t*pi) - abs(s)*.16*width*sin(t*pi) - .033*t*t
                vertices.append(point)
                uv.append((k*.5,t))
        midpoint = len(vertices)
        vertices += [v-Vector((0,0,.0015)) for v in vertices]
        uv += uv[:]
        for j in range(6):
            for k in range(2):
                a = j*3+k
                face = (a,a+3,a+4,a+1)
                faces += [face,tuple(reversed([v+midpoint for v in face]))]
        w.shape('Curved leaf',vertices,faces,'NewLeaf' if i%4==0 else 'Leaf',smooth=True,custom_uv=uv)


def hoop(w):
    # Anchored at the former backboard's floor projection. Points toward +Y.
    for x in (-.68,.68):
        w.box('Mount backplate',(x,-.154,2.570),(.21,.071,1.24),'Graphite',.012)
        w.box('Wall anchor plate',(x,-1.78,3.56),(.24,.088,.33),'Ink',.013)
        w.strut('Wall-to-board outrigger',(x,-1.74,3.57),(x,-.149,2.61),.068,.058,'Steel',.007)
        w.strut('Triangular steel stay',(x,-.994,3.12),(x,-.149,2.18),.044,.048,'Graphite')
    w.box('Composite backboard',(0,0,2.563),(1.80,.085,1.230),'Porcelain',.022,segments=2)
    for side in (-1,1):
        w.box('Black backboard outline',(side*.869,.045,2.563),(.019,.004,1.181),'Ink',.001)
        w.box('Target upright',(side*.285,.045,2.321),(.035,.004,.466),'Terracotta',.001)
    for z in (2.087,2.554):
        w.box('Target bar',(0,.045,z),(.605,.004,.036),'Terracotta',.001)
    w.box('Impact protection',(0,.002,1.967),(1.798,.150,.097),'Jade',.017)
    w.box('Cantilevered mount',(0,.396,1.992),(.181,.878,.089),'Graphite',.010)
    w.box('Breakaway rim mount',(0,.678,1.999),(.284,.106,.119),'Terracotta',.009)
    w.tube('Open regulation-style rim',[(.326*cos(i*2*pi/36),.99+.326*sin(i*2*pi/36),1.991) for i in range(36)],.015,'Terracotta',10,True)
    for i in range(12):
        a = i*2*pi/12
        for side in (-1,1):
            w.tube('Knotless net cord',[(r*cos(a+b*side), .99+r*sin(a+b*side), z) for r,z,b in ((.311,1.986,0),(.263,1.860,.13),(.206,1.717,.243),(.194,1.644,.254))],.0039,'Linen',5)
    for z,r in [(1.861,.264),(1.717,.208),(1.644,.195)]:
        w.tube('Concentric net weave',[(r*cos(i*2*pi/36),.99+r*sin(i*2*pi/36),z) for i in range(36)],.0027,'Linen',5,True)


def ball(w, at, size, color):
    r = size
    w.turned('Pebbled training ball',[(max(.0003,r*sin(i*pi/12)),-r*cos(i*pi/12)) for i in range(13)],at,color,24)
    origin = Vector(at)
    for plane in ('xz','yz','xy'):
        pts=[]
        for i in range(24):
            a=i*2*pi/24
            p=[0,0,0]
            for q,angle in zip(plane,(cos(a),sin(a))): p['xyz'.index(q)]=(r+.0006)*angle
            pts.append(origin+Vector(p))
        w.tube('Inset ball seam',pts,.0038,'Rubber',5,True)


def sports_rack(w):
    # Preserve original 0.72 x 2.64 gameplay footprint.
    for x in (-.283,.283):
        for y in (-1.20,1.20):
            w.box('Welded upright',(x,y,.465),(.069,.068,.885),'Ink',.010)
            w.box('Rack floor cap',(x,y,.035),(.086,.090,.065),'Rubber',.010)
    for z in (.184,.504,.858):
        for x in (-.227,.227):
            w.rod('Rounded ball cradle',(x,-1.236,z),(x,1.236,z),.029,'Steel',12)
        for y in (-1.2,1.2):
            w.box('Formed cross support',(0,y,z),(.57,.053,.059),'Graphite',.007)
    for j in range(3):
        ball(w,(0,(j-1)*.73,1.036),.198,'CourtBall' if j!=1 else 'Ochre')
    w.box('Folded towel',(0,-.68,.554),(.412,.313,.092),'Linen',.020)
    for y in (.18,.48,.78):
        w.box('Training block',(0,y,.283),(.425,.216,.134),'SkyBlue',.013)


def rail(w):
    # X-axis rail. The game scales length and pitches it along the existing route.
    w.box('Sealed ash handrail',(0,0,0),(1,.084,.071),'Cherry',.017,segments=2)
    w.box('Underside grip return',(0,0,-.025),(1,.061,.029),'Veneer',.008)


def bracket(w):
    w.box('Concealed mounting plate',(0,0,0),(.105,.074,.088),'Steel',.012)
    w.box('Dark mounting gasket',(0,0,.039),(.088,.063,.012),'Gasket',.004)
    for dx in (-.029,.029):
        w.rod('Socket fastener',(dx,0,-.046),(dx,0,-.039),.007,'Graphite',8)


def menu(w):
    w.box('Hanging menu body',(0,0,0),(1.19,.343,.532),'Ink',.020)
    w.box('Replaceable ink display',(0,-.174,0),(1.075,.018,.427),'Menu',.009)
    w.box('Warm menu key line',(0,-.186,-.157),(.886,.008,.013),'Luminous',.002)
    for j in range(3):
        w.label('Menu item',(-.168,-.187,.095-j*.089),.425,.054,'Bone','Ink')
    for x in (.217,.355):
        w.turned('Ceramic pictogram',[(.036,0),(.036,.006)],(x,-.186,.070),'Ochre',12,
                 Vector((0,-1,0)).to_track_quat('Z','Y'))
    for x in (-.446,.446):
        w.box('Hanging cleat',(x,.094,.291),(.055,.061,.069),'Steel',.008)


def equipment(w, kind):
    if kind == 'maker':
        w.box('Protection mat',(0,0,.013),(1.38,.84,.026),'Rubber',.012)
        w.box('Printer base',(-.283,.030,.062),(.53,.50,.068),'Graphite',.016)
        for x in (-.51,-.05):
            w.box('Aluminum extrusion',(x,.207,.294),(.041,.046,.531),'Steel',.009)
        w.box('Aluminum upper brace',(-.282,.207,.563),(.514,.048,.044),'Steel',.008)
        w.box('Traversing head',(-.268,.092,.373),(.136,.127,.119),'Jade',.014)
        w.box('Upper drive rail',(-.282,.168,.396),(.499,.031,.046),'Ink',.005)
        w.box('Print bed',(-.282,-.022,.144),(.431,.392,.034),'Ink',.006)
        w.turned('Sample part',[(.065,0),(.07,.043),(.044,.095)],(-.273,-.031,.166),'Ochre',16)
        w.turned('Filament spool',[(.112,0),(.114,.017),(.075,.021),(.075,.074),(.113,.078),(.113,.090)],
                 (.359,.192,.215),'Oxide',20,Vector((1,0,0)).to_track_quat('Z','Y'))
        w.box('Spool cradle',(.40,.184,.072),(.242,.231,.124),'Graphite',.013)
    else:
        w.box('Microscope base',(0,0,.040),(.438,.472,.072),'Graphite',.026)
        w.tube('Cast microscope arm',[(0,.134,.074),(0,.16,.208),(0,.128,.371),(0,.039,.478)],.063,'Porcelain',12)
        w.box('Mechanical stage',(0,-.016,.202),(.34,.251,.033),'Ink',.008)
        w.rod('Objective',(0,-.043,.228),(0,-.043,.340),.034,'Steel',14)
        w.rod('Eyepiece tube',(0,-.051,.355),(0,-.147,.516),.042,'Ink',14)
        w.rod('Rubber eyecup',(0,-.147,.516),(0,-.167,.552),.060,'Rubber',14)
        for side in (-1,1):
            w.rod('Focus wheel',(.068*side,.152,.224),(.109*side,.152,.224),.052,'Rubber',14)
            w.box('Slide clamp',(.092*side,-.03,.229),(.026,.105,.019),'Steel',.005)
        w.box('Sample slide',(0,-.054,.226),(.118,.088,.008),'SkyBlue',.002)
        book(w,.31,-.017,.008,.192,.275,.029,'Indigo',horizontal=True,labels=False)


def vitrine(w, large):
    width, depth = (1.36,1.28) if large else (1.09,1.08)
    deck = 1.04 if large else 1.0
    top = deck + .758
    w.box('Top glass', (0,0,top), (width,depth,.006), 'Porcelain', edge=0)
    height = top-deck
    for s in (-1,1):
        w.box('Tall glass face',(0,s*depth*.5,deck+height*.5),(width,.005,height),'Porcelain',edge=0)
        w.box('Glass return',(s*width*.5,0,deck+height*.5),(.005,depth,height),'Porcelain',edge=0)


def study_notes(w, style):
    if style == 'open':
        w.box('Notebook cover',(0,0,.009),(.418,.292,.015),'Indigo',.004,angle=6)
        for side in (-1,1):
            x = .102*side
            points = [(x+.105*u,y,.022+.010*cos(pi*u)) for u in (-1,-.7,-.25,.25,.7,1) for y in (-.137,.137)]
            faces = [(i+1,i,i+2,i+3) for i in range(0,10,2)]
            points = [(px*cos(.105)-py*sin(.105),px*sin(.105)+py*cos(.105),pz) for px,py,pz in points]
            w.shape('Folded reading pages',points,faces,'Paper',smooth=True)
            for i in range(6):
                yy = -.088+i*.035
                w.box('Printed rule',(x-yy*.104,yy+x*.104,.034),(.138-(i%3)*.010,.0027,.0014),'Graphite',edge=0,angle=6)
        w.rod('Pencil',(.231,-.043,.009),(.255,.140,.009),.0056,'Ochre',8)
    else:
        for k, (dx,dy) in enumerate(((0,0),(.012,.012),(-.012,.014))):
            book(w,dx,dy,k*.037,.260-k*.021,.325-k*.021,.037,('Indigo','Ochre','Moss')[k],spin=k*12-12,horizontal=True)


def ceiling_grid(w):
    # The art-school reference shows a dark open-cell ceiling above the white plinths.
    w.box('Dark plenum lining',(0,0,.055),(23.10,17.93,.075),'Ink',.002)
    for i in range(56):
        w.box('Longitudinal grid member',((i-27.5)*.412,0,-.019),(.021,17.89,.094),'Graphite',.002)
    for i in range(44):
        w.box('Transverse grid member',(0,(i-21.5)*.412,-.017),(23.08,.021,.091),'Graphite',.002)


def acoustic_bay(w):
    for x in (-4.15,0,4.15):
        w.box('Recessed suspension track',(x*.77,0,.025),(.037,14.82,.039),'Ink',.003)
    for i in range(21):
        # Across each bank of tables. An open central strip carries the wayfinding sightline.
        w.box('Ash veneer acoustic blade',((i-10)*.408,0,-.018),(.060,14.75,.105),'Ash',.008)
