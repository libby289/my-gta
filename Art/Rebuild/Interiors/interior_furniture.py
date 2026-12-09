"""Interior furniture in metres. Furniture faces local -Y, except chairs (+Y)."""
from math import cos, pi, sin
from random import Random

from mathutils import Vector

from interior_mesh import rotate


BOOK_COVERS = ('Indigo', 'Moss', 'Oxide', 'Ochre', 'Bone', 'Graphite', 'Jade')


def book(w, x, y, z, thick, depth, height, color, spin=0, horizontal=False, labels=True):
    if horizontal:
        w.box('Book jacket', (x, y, z+height*.5), (thick, depth, height), color, .003, spin)
        w.box('Paper block', (x, y, z+height*.5), (thick*.93, depth+.003, height*.62), 'Paper', .002, spin)
        p = Vector((x, y, z+height*.5+.001))
        w.box('Upper cover', p, (thick, depth, .004), color, .001, spin)
        if labels:
            w.box('Foil on cover', p+rotate((0,-depth*.14,.003),spin), (thick*.66,depth*.075,.0015), 'Bone', 0, spin)
            w.box('Cover imprint', p+rotate((0,-depth*.025,.003),spin), (thick*.44,depth*.028,.0015), 'Paper', 0, spin)
        return
    w.box('Jacket spine', (x, y-depth*.40, z+height*.5), (thick,.041,height), color, .0025)
    w.box('Bound pages', (x, y+.008, z+height*.5), (thick*.84,depth-.016,height*.94), 'Paper', .0015)
    for side in (-1, 1):
        w.box('Cloth cover', (x+side*(thick*.5-.002),y,z+height*.5), (.004,depth,height), color, .0009)
    if labels:
        w.box('Spine call number', (x,y-depth*.40-.021,z+.043), (thick*.76,.0018,.028), 'Paper', 0)
        w.box('Foil spine band', (x,y-depth*.40-.021,z+height*.79), (thick*.72,.0018,.0055), 'Bone', 0)


def shelf(w, variant=0):
    rng = Random(104 + variant * 676)
    w.box('Inset toe kick', (0,.034,.071), (2.47,.415,.139), 'Ink', .012)
    w.box('Back panel', (0,.224,1.31), (2.50,.046,2.48), 'Veneer', .009)
    w.box('Capped crown', (0,0,2.533), (2.60,.535,.074), 'Cherry', .012, segments=2)
    w.box('Crown shadow line', (0,-.253,2.483), (2.47,.011,.018), 'Veneer', .002)
    for x in (-1.261, 0, 1.261):
        depth = .542 if x else .486
        w.box('End cheek' if x else 'Center divider', (x,0,1.316), (.078 if x else .038,depth,2.396), 'Cherry', .008)
        w.box('Laminate edge', (x,-depth/2-.0015,1.312), (.045 if x else .021,.004,2.356), 'PlywoodEdge', .001)
    for tier in range(5):
        z = .202 + tier*.461
        w.box('Shelving board', (0,-.004,z), (2.49,.499,.039), 'Cherry', .004)
        w.box('Continuous shelf edge', (0,-.254,z-.002), (2.46,.011,.022), 'Ash', .002)
        for bay in (-1,1):
            left = bay*.63-.56
            cursor = left + rng.uniform(.025,.17)
            for i in range(rng.randrange(5,10)):
                thick = rng.uniform(.062,.125)
                if cursor+thick > left + 1.10: break
                if i == 3 and rng.random() < .4: cursor += .12
                if cursor+thick > left + 1.10: break
                d = rng.uniform(.20,.33)
                book(w,cursor+thick/2,rng.uniform(-.055,-.017),z+.020,thick,d,rng.uniform(.217,.374),
                     rng.choice(BOOK_COVERS),labels=(i+tier)%4 != 3)
                cursor += thick + rng.uniform(.012,.030)
            if cursor < left + .78 and (tier+variant+bay)%2 == 0:
                for k in range(3):
                    book(w,left+1,-.02,z+.022+k*.030,.21-k*.017,.25-k*.022,.029,
                         BOOK_COVERS[(k+tier+variant)%7],spin=(k-1)*7,horizontal=True,labels=False)
    w.label('Range index', (0,-.275,2.476), .31,.074,'Ink','Paper')
    w.label('Catalog tab', (1.255,-.276,1.91), .056,.138,'Paper','Indigo')


def table(w, kind):
    # Native 2.60 m × 1.30 m. Game chooses the exact width/depth used by its collider.
    half_w, half_d = 1.30, .65
    top = {'study':'Cherry','lecture':'Porcelain','lab':'Graphite','cafe':'Ash','office':'Stone'}[kind]
    metal = 'Steel' if kind == 'lab' else 'Ink'
    w.box('Beveled work surface', (0,0,.779), (2*half_w,2*half_d,.056), top, .015, segments=2)
    w.box('Shaded apron', (0,0,.745), (2.54,1.237,.026), 'Gasket' if kind=='lab' else 'PlywoodEdge', .005)
    for sx in (-1,1):
        x = sx*1.102
        if kind in ('lecture', 'office'):
            w.strut('Welded trestle upright', (x,.122,.077), (x,-.067,.735), .071,.068,metal)
            w.strut('Formed sled foot', (x,-.504,.057),(x,.516,.057),.073,.070,metal)
            for y in (-.442,.453):
                w.box('Floor glide',(x,y,.022),(.081,.135,.043),'Rubber',.010)
        else:
            for sy in (-1,1):
                y = sy*.477
                w.strut('Tapered leg', (1.045*sx,.438*sy,.737),(x,y,.062),.060,.060,metal,.009)
                w.box('Leveling glide', (x,y,.037),(.087,.084,.063),'Rubber',.012)
                w.box('Under-top mounting plate',(1.045*sx,.438*sy,.707),(.182,.156,.020),metal,.005)
        w.box('Leg-to-top bracket', (x,0,.685),(.069,1.055,.049),metal,.004)
    w.box('Long supporting rail', (0,.37,.669), (2.20,.058,.085), metal, .005)
    if kind == 'lecture':
        w.box('Modesty panel', (0,.475,.568), (2.11,.029,.211), 'Jade', .011)
        for i in range(12):
            w.box('Stamped panel rib', ((i-5.5)*.157,.492,.577), (.017,.008,.118), 'Gasket', .002)
        w.box('Bag ledge', (0,-.052,.540), (1.96,.44,.022), 'Graphite', .007)
    elif kind == 'study' or kind == 'lab':
        for x in (-.65,.65):
            w.turned('Cable grommet',[(.053,-.003),(.054,.002),(.049,.008)],(x,.49,.807), 'Ink', 14)
            w.box('Cable slot',(x,.49,.817),(.059,.011,.002),'Gasket',.001)
    elif kind == 'office':
        w.box('Storage drawer', (.748,.092,.612), (.393,.67,.23), 'Jade', .012)
        w.box('Drawer lip', (.748,-.257,.639), (.184,.034,.025), 'Brass', .006)


def chair(w, kind):
    back = {'study':'JadeFabric','lecture':'RedSeat','lab':'NavyFabric','cafe':'RedSeat','lobby':'SandFabric'}[kind]
    if kind == 'cafe':
        back = 'Cherry'
    frame = 'Steel' if kind in ('lab','cafe') else 'Ink'
    thick = .072 if kind in ('study','lobby') else .048
    w.cushion('Waterfall seat', (0,0,.46),(.443,.413,thick),back,.062,lean=-.08,crown=.007)
    w.box('Seat underplate', (0,-.013,.418), (.345,.291,.036), 'Graphite', .007)
    for side in (-1,1):
        x = side*.161
        w.tube('Bent back frame',[(x,.128,.425),(x,-.147,.430),(x,-.186,.472),(x,-.214,.672),(x,-.225,.809)],.017,frame,8)
        for row in (-1,1):
            foot = (side*.189,row*.177,.040)
            w.rod('Angled tube leg',foot,(x,row*.136,.430),.018,frame,10,end=.021)
            w.turned('Shoe',[(.023,0),(.025,.008),(.022,.030)],(foot[0],foot[1],.003),'Rubber',10)
        if kind == 'lobby':
            w.tube('Side arm',[(x*1.23,.095,.431),(x*1.32,.117,.582),(x*1.32,.081,.643),(x*1.30,-.169,.643)],.011,frame,8)
            w.box('Arm pad',(x*1.31,-.034,.650),(.041,.210,.033),'Cherry',.010)
    # Curved saddle back with separate edging and conforming upholstery.
    front = []
    for col in range(9):
        t = (col-4)/4
        for row in range(4):
            u = row/3
            width = .184+.019*sin(u*pi)-.013*u
            z = .565 + .283*u - .042*t*t*u
            y = -.178 - .052*u - .045*(1-t*t) + .014*sin(u*pi)
            front.append((t*width,y,z))
    vertices = front + [(x,y-.035,z) for x,y,z in front]
    faces = []
    for c in range(8):
        for r in range(3):
            i = c*4+r
            face = (i,i+1,i+5,i+4)
            faces += [face,tuple(reversed(tuple(j+36 for j in face)))]
    edge = list(range(4)) + [c*4+3 for c in range(1,9)] + [34,33,32] + [c*4 for c in range(7,0,-1)]
    for i,j in zip(edge,edge[1:]+edge[:1]):
        faces.append((j,i,i+36,j+36))
    w.shape('Formed backrest',vertices,faces,back,smooth=True)
    if kind in ('study','lobby'):
        w.tube('Stitched back welt',[(front[i][0],front[i][1]-.020,front[i][2]) for i in edge],.0030,
               'Jade' if kind=='study' else 'Bone',6,closed=True)
    for x in (-.151,.151):
        w.rod('Rear rivet',(x,-.254,.708),(x,-.268,.708),.008,'Graphite',8)


def lamp(w):
    w.turned('Weighted base',[(.102,.002),(.115,.010),(.117,.025),(.101,.036),(.075,.040)],(0,0,0),'Ink',20)
    w.turned('Switch',[(.012,0),(.013,.004),(.011,.011)],(.059,-.052,.035),'Brass',10)
    w.tube('Bent brass neck',[(0,.016,.035),(0,.026,.134),(0,.043,.262),(0,.026,.355),(0,-.022,.401),(0,-.098,.409)],.012,'Brass',10)
    profile = [(.093,-.034),(.092,-.027),(.083,.004),(.066,.034),(.035,.054),(.020,.056),(.018,.044),
               (.036,.044),(.070,.015),(.087,-.031),(.093,-.034)]
    w.turned('Enameled reading shade',profile,(0,-.114,.414),'Jade',26)
    w.turned('Warm reflector',[(.076,-.002),(.075,0),(.065,.005)],(0,-.114,.384),'Luminous',24)


def counter(w, kind):
    # Fixed height at the original gameplay height. C# only scales the width.
    width = 5.10
    top = 'Stone' if kind in ('service','cafe') else 'Cherry'
    body = 'Jade' if kind!='cafe' else 'Porcelain'
    w.box('Set-back plinth', (0,.022,.075),(width-.12,1.17,.15),'Ink',.017)
    w.box('Main carcass', (0,.018,.61),(width-.076,1.27,.986),body,.029,segments=2)
    w.box('Solid worktop', (0,.002,1.148),(width+.09,1.52,.089),top,.022,segments=2)
    w.box('Recessed under-counter trim', (0,-.638,1.087),(width-.15,.025,.024),'Brass',.005)
    if kind in ('library','service'):
        w.box('Inset fluted face', (0,-.638,.602),(width-.33,.026,.903),'Veneer' if kind=='library' else 'Jade',.011)
        for i in range(49):
            x = (i-24)*.093
            w.box('Fluted face rib', (x,-.655,.598),(.049,.027,.823),'Cherry' if kind=='library' else 'Jade',.010,segments=2)
        w.box('Center directory plate',(0,-.680,.709),(1.25,.032,.267),'Ink',.016)
        w.label('Service mark',(0,-.698,.716),.77,.099,'Bone','Jade')
        for x in (-.49,.49):
            w.rod('Plate screw',(x,-.697,.715),(x,-.704,.715),.013,'Brass',8)
    elif kind == 'cafe':
        for x in (-1.68,0,1.68):
            w.box('Cafeteria service panel',(x,-.643,.61),(1.61,.040,.81),'Jade',.013)
            w.box('Trim rail',(x,-.666,.363),(1.48,.021,.029),'Brass',.005)
            w.label('Service panel label',(x,-.670,.754),.385,.095,'Bone','Jade')
    else:
        w.box('Podium inset', (0,-.635,.621),(width-.53,.043,.818),'Veneer',.013)
        w.box('Under desk privacy rail',(0,-.659,.975),(width-.91,.021,.045),'Brass',.005)
    for x in (-2.04,-.76,.76,2.04):
        w.box('Cabinet door',(x,.672,.584),(.71,.046,.771),body,.009)
        w.box('Recessed pull',(x,.697,.808),(.185,.025,.04),'Ink',.006)


def bench(w, upholstery):
    width, depth = 3.15, .92
    w.box('Timber chassis', (0,0,.321),(width,depth,.350),'Veneer',.044,segments=2)
    for x in (-1.334,1.334):
        w.box('Recessed steel foot',(x,0,.097),(.098,.761,.182),'Ink',.011)
    for i in (-1,0,1):
        x = i*1.012
        w.cushion('Separate sewn seat', (x,.025,.535),(.974,.780,.145),upholstery,.081,lean=.05,crown=.008)
        w.cushion('Crown back bolster',(x,-.345,.770),(.985,.191,.444),upholstery,.079,lean=.12,crown=.013)
        w.tube('Front welt',[(x-.45,.377,.482),(x-.399,.408,.489),(x+.399,.408,.489),(x+.45,.377,.482)],.0038,'Bone',6)
    for x in (-1.452,1.452):
        w.box('Armrest', (x,.084,.651),(.195,.635,.213),'Cherry',.041,segments=2)


def cabinet(w):
    w.box('Collections base',(0,0,.135),(2.30,1.01,.245),'Ink',.020)
    w.box('Cabinet body',(0,0,.551),(2.44,1.16,.775),'Veneer',.022,segments=2)
    w.box('Stone display deck',(0,0,.971),(2.36,1.126,.075),'Stone',.013)
    for x in (-.8,0,.8):
        w.box('Specimen drawer',(x,-.583,.719),(.765,.044,.348),'Cherry',.010)
        w.box('Lower cupboard',(x,-.583,.423),(.765,.044,.234),'Cherry',.010)
        w.label('Brass drawer index',(x,-.608,.724),.173,.063,'Brass','Ink')
        w.box('Inset handle',(x,-.611,.448),(.164,.028,.024),'Brass',.006)
        book(w,x,.026,1.013,.355,.30,.043,'Oxide' if x else 'Ochre',spin=x*9,horizontal=True)


def dorm_bed(w, cover):
    w.box('Welded bed frame',(0,0,.414),(2.41,1.26,.164),'Graphite',.026)
    for x in (-1.06,1.06):
        for y in (-.50,.50):
            w.box('Square steel bed leg',(x,y,.227),(.084,.084,.443),'Ink',.009)
            w.box('Safety glide',(x,y,.019),(.094,.093,.035),'Rubber',.008)
    w.cushion('Bound mattress',(0,0,.566),(2.326,1.182,.161),'Linen',.085,crown=.006)
    w.cushion('Folded blanket',(-.271,0,.656),(1.740,1.198,.082),cover,.046,crown=.006)
    for y in (-.54,-.516):
        w.box('Woven blanket edge',(-.27,y,.700),(1.67,.013,.005),'Bone',.001)
    w.cushion('Pillow',(.757,-.026,.700),(.52,.77,.125),'Linen',.093,crown=.022)
    w.box('Timber headboard',(1.198,0,.541),(.102,1.35,1.04),'Cherry',.030,segments=2)
    w.box('Edge cap',(1.186,0,1.062),(.129,1.34,.037),'Ash',.006)


def locker(w):
    w.box('Folded powder-coated cabinet',(0,0,1.205),(.95,.831,2.393),'Jade',.027,segments=2)
    w.box('Inset floor plinth',(0,.02,.084),(.904,.753,.161),'Ink',.009)
    for j in range(2):
        z = .69+j*1.089
        w.box('Locker door',(0,-.417,z),(.86,.037,1.048),'SkyBlue' if j==0 else 'Jade',.014)
        for i in range(5):
            w.box('Louvre shadow',(0,-.438,z+.196+i*.041),(.45,.012,.017),'Ink',.0015)
            w.box('Louvre lip',(0,-.445,z+.204+i*.041),(.45,.004,.009),'Gasket',.002)
        w.label('Locker tag',(-.267,-.441,z+.336),.148,.058,'Bone')
        w.box('Recessed handle',(.290,-.443,z-.055),(.094,.014,.176),'Ink',.013)
        w.rod('Cylinder lock',(.290,-.453,z-.03),(.290,-.463,z-.03),.019,'Steel',10)
