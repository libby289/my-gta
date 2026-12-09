"""Editable step-through campus fleet bicycle. Visual anchors mirror the game rig."""
from math import cos, pi, radians, sin

from transport_geometry import Parts, arc, attach, bezier, collection, export_model, ring_faces, spindle, xyz

RADIUS = .355
FRONT = (0, RADIUS, .59)
REAR = (0, RADIUS, -.59)
HEAD = (0, .993, .386)
HEAD_BASE = (0, .785, .445)
CRANK = (0, .345, -.104)
SEAT = (0, 1.076, -.281)
LEFT = (-.184, 0, -.151)
RIGHT = (.184, 0, .151)


def make_bicycle():
    frame = Parts(collection('01  C2 • frame and cargo rack'), 'Frame')
    steer = Parts(collection('02  C2 • steering and front basket'), 'Steering', HEAD)
    front = Parts(collection('03  C2 • wheelsets'), 'Front roll', FRONT)
    rear = Parts(front.group, 'Rear roll', REAR)
    crank = Parts(collection('04  C2 • crankset and pedals'), 'Crank roll', CRANK)
    left = Parts(crank.group, 'Left pedal', offset(CRANK, LEFT))
    right = Parts(crank.group, 'Right pedal', offset(CRANK, RIGHT))
    make_frame(frame)
    make_controls(steer)
    make_wheel(front, False)
    make_wheel(rear, True)
    make_crank(crank, left, right)
    attach(front.pivot, steer.pivot)
    attach(left.pivot, crank.pivot)
    attach(right.pivot, crank.pivot)
    return frame, steer, front, rear, crank, left, right


def make_frame(frame):
    seat_top = (0,.887,-.287)
    # A broad low step and two shaped tubes rather than a traditional diamond frame.
    spine = bezier(CRANK,(0,.385,.111),(0,.562,.361),(0,.837,.422),steps=16)
    frame.tube('Hydroformed low-step down tube', 'BicyclePaint', spine,
        [(.041+.009*sin(i*pi/17),.040+.012*sin(i*pi/17)) for i in range(len(spine))], 14)
    frame.tube('Upper reinforcing bridge', 'BicyclePaint', [
        (0,.651,-.234),(0,.643,-.146),(0,.650,-.042),(0,.691,.096),(0,.761,.239),(0,.845,.402)],
        [(.025,.030),(.028,.032),(.027,.030),(.024,.027),(.021,.025),(.021,.023)], 12)
    frame.tube('Seat mast', 'BicyclePaint', [CRANK,(0,.516,-.168),(0,.675,-.233),seat_top],
        [.033,.032,.030,.028], 14)
    frame.cylinder('Oversized head tube', 'BicyclePaint', HEAD_BASE, HEAD, .040, 20)
    frame.cylinder('Upper headset seal', 'Ink', (0,.975,.391), HEAD, .043, 20)
    frame.cylinder('Lower headset seal', 'Ink', HEAD_BASE, (0,.809,.438), .042, 20)
    for side in (-1,1):
        drop = (side*.061,REAR[1],REAR[2])
        frame.tube('Tapered seat stay', 'BicyclePaint', [(side*.015,.759,-.261),
            (side*.046,.683,-.342),(side*.063,.510,-.482),drop], [.016,.015,.013,.012], 10)
        frame.tube('Boxed chain stay', 'BicyclePaint', [(side*.04,.347,-.127), (side*.065,.320,-.268),
            (side*.068,.320,-.464),drop], [(.014,.023),(.016,.021),(.014,.017),(.010,.014)], 10)
        frame.plate('Forged rear dropout', 'DarkMetal', [(.325,-.558),(.325,-.599),(.342,-.622),
            (.378,-.623),(.394,-.590),(.371,-.546)], 'x', side*.047, side*.068, .003)
        frame.cylinder('Wheel dropout screw cover', 'Alloy', (side*.061,RADIUS,-.59),(side*.078,RADIUS,-.59),.017, 12)
        frame.tube('Luggage rack rear strut', 'Alloy', [(side*.066,.379,-.598),(side*.096,.609,-.698),
            (side*.106,.759,-.731)], .007, 9)
    frame.cylinder('Bottom bracket housing', 'BicyclePaint', (-.068,.345,-.104),(.068,.345,-.104),.044, 20)
    frame.cylinder('Anodized telescoping seatpost', 'Alloy', seat_top, (0,1.011,-.294), .017, 15)
    frame.cylinder('Tamper-resistant seat collar', 'Ink', (0,.867,-.280),(0,.894,-.289), .034, 16)
    frame.box('Seat clamp screw housing', 'DarkMetal', (0,.883,-.321),(.038,.033,.040),bevel=.007)
    frame.cylinder('Seat clamp fastener', 'Alloy', (-.027,.882,-.327),(.027,.882,-.327),.008, 12)
    make_saddle(frame)
    make_mudguard(frame, REAR, False)

    # Rear rack, integrated frame lock and a face-height rear reflector.
    frame.tube('Rack perimeter tube', 'DarkMetal', [(-.103,.761,-.39),(-.107,.758,-.515),
        (-.107,.762,-.778),(-.083,.768,-.807),(.083,.768,-.807),(.107,.762,-.778),
        (.107,.758,-.515),(.103,.761,-.39)], .009, 10, closed=True)
    for f in (-.45,-.50,-.55,-.60,-.65,-.70,-.75):
        frame.cylinder('Rack crossbar', 'DarkMetal', (-.101,.76,f),(.101,.76,f), .0057, 8)
    frame.box('Shared-bike ring lock body', 'Ink', (0,.685,-.500),(.167,.058,.095),bevel=.019,segments=3)
    frame.box('Fleet ID tile', 'Ivory', (0,.725,-.497),(.061,.007,.045),bevel=.006)
    for x in (-.028,.028):
        frame.cylinder('Tamper-proof lock bolt', 'Alloy', (x,.721,-.526),(x,.727,-.526),.004, 7)
    frame.box('Rear reflector stock', 'Ink', (0,.689,-.793),(.102,.044,.033),bevel=.009,pitch=16)
    frame.box('Red rear prism', 'Reflector', (0,.690,-.812),(.086,.031,.014),bevel=.007,pitch=16)
    for x in (-.023,-.012,0,.012,.023):
        frame.box('Rear prism fluting', 'Amber', (x,.692,-.820),(.0025,.015,.002),bevel=0)
    frame.tube('Retracted stand', 'DarkMetal', [(-.065,.334,-.148),(-.105,.319,-.190),
        (-.108,.290,-.451),(-.115,.283,-.490)], .008, 9)
    frame.box('Kickstand shoe', 'Rubber', (-.116,.282,-.487),(.027,.023,.055),bevel=.005)
    make_caliper(frame, REAR, -1, -61)

    # Partial open guard leaves the two chain runs and the rear sprocket visible.
    outline = [(.276,-.460),(.267,-.284),(.248,-.166),(.250,-.084),(.271,-.028),(.311,.009),
        (.359,.023),(.404,.006),(.432,-.030),(.449,-.094),(.435,-.175),(.403,-.312),(.390,-.477),(.364,-.505)]
    frame.plate('Sculpted chain guard outer housing', 'Ivory', outline, 'x', .085,.104,.006)
    seam = [(.109,h,f) for h,f in outline[7:]]
    frame.tube('Gold pinstripe in chain guard', 'Brass', seam, .003, 7)
    frame.label('C2', 'DeepJade', (.110,.366,-.132), .053, (1,0,0))
    for f in (-.174,-.159,-.144):
        frame.box('Chain maintenance vent', 'Ink', (.108,.304,f),(.006,.021,.009),bevel=.002)
    chain(front=CRANK, back=REAR, parts=frame)


def make_saddle(parts):
    sections = [(-.428,.033,1.016,1.050),(-.413,.078,1.003,1.064),(-.390,.104,1.001,1.073),
        (-.351,.107,.996,1.076),(-.307,.097,.994,1.068),(-.268,.076,.994,1.072),
        (-.230,.053,.997,1.057),(-.194,.043,1.001,1.051),(-.155,.038,1.003,1.046),
        (-.131,.024,1.008,1.042),(-.120,.010,1.015,1.035)]
    points = [(w*sin(t*pi/8), (lo+hi)/2+(hi-lo)/2*cos(t*pi/8), f)
              for f,w,lo,hi in sections for t in range(16)]
    parts.mesh('Brown stitched saddle cover', 'Leather', points, ring_faces(len(sections),16), True)
    for side in (-1,1):
        seam = [(side*.91*w, (lo+hi)/2+.005, f) for f,w,lo,hi in sections]
        parts.tube('Saddle cover welt', 'Stitch', seam, .0018, 6)
        parts.tube('Saddle steel rail', 'DarkMetal', [(side*.041,.990,-.397),(side*.032,.967,-.334),
            (side*.028,.967,-.235),(side*.025,.989,-.174)], .006, 9)
    parts.box('Cradle under saddle rails', 'Ink', (0,.977,-.290),(.074,.029,.068),bevel=.010)


def make_controls(parts):
    parts.tube('Sealed fork crown', 'Ink', [(-.071,.754,.456),(-.041,.775,.449),(0,.779,.447),
        (.041,.775,.449),(.071,.754,.456)], .023, 12)
    for side in (-1,1):
        drop = (side*.063,.355,.59)
        parts.tube('Curved tapered front fork leg', 'BicyclePaint', [(side*.061,.767,.451),
            (side*.064,.718,.461),(side*.066,.635,.471),(side*.066,.548,.495),
            (side*.065,.454,.535),drop], [(.020,.022),(.021,.023),(.018,.020),(.016,.019),(.013,.017),(.011,.014)], 12)
        parts.cylinder('Fork bolt', 'Alloy', drop, (side*.075,.355,.59), .017, 12)
    make_mudguard(parts, FRONT, True)
    make_caliper(parts, FRONT, -1, -55)
    parts.tube('Stem with raised reach', 'Alloy', [HEAD, (0,1.075,.366),(0,1.111,.384),(0,1.116,.448)], .022, 12)
    parts.box('Four-bolt handlebar clamp', 'Ink', (0,1.115,.442),(.062,.057,.063),bevel=.012)
    for x in (-.020,.020):
        for f in (.427,.450):
            parts.cylinder('Recessed stem bolt', 'Alloy', (x,1.143,f),(x,1.146,f),.0045, 8)
    for side in (-1,1):
        root = (side*.209,1.141,.381)
        tip = (side*.309,1.139,.342)
        parts.tube('Swept commuter handlebar', 'Alloy', [(0,1.115,.448),(side*.080,1.120,.449),
            (side*.151,1.135,.429),root,tip], [.017,.017,.016,.014,.013], 12)
        parts.cylinder('Ribbed grip cover', 'Rubber', root, tip, .020, 14)
        for i in range(1,8):
            t = i / 9
            a = tuple(root[k]*(1-t)+tip[k]*t for k in range(3))
            b = (a[0]+side*.0023,a[1],a[2]-.0009)
            parts.cylinder('Grip ridge', 'Tread', a,b,.021,12)
        parts.cylinder('Handlebar end cap', 'DarkMetal', tip, (tip[0]+side*.006,tip[1],tip[2]-.002), .019, 14)
        parts.box('Brake perch', 'Ink', (side*.175,1.132,.417),(.041,.037,.039),bevel=.008,yaw=-side*14)
        parts.tube('Forged brake lever', 'Alloy', [(side*.176,1.125,.432),(side*.191,1.116,.455),
            (side*.237,1.110,.456),(side*.279,1.110,.435)], [.006,.008,.006,.008], 10)
        parts.tube('Brake cable housing', 'Rubber', bezier((side*.169,1.116,.440),(side*.118,1.101,.500),
            (side*.085,.990,.484),(side*.029,.894,.450),12), .0035, 7)
    parts.tube('Front lower hydraulic hose', 'Rubber', bezier((-.029,.894,.450),(-.064,.739,.451),
        (-.080,.551,.471),(-.065,.418,.482),10), .0034, 7)
    parts.cylinder('Bell collar', 'Ink', (-.114,1.137,.434),(-.114,1.156,.434),.022, 14)
    parts.tube('Bell push lever', 'Ink', [(-.121,1.153,.442),(-.151,1.152,.454),(-.159,1.151,.457)], .005, 8)
    parts.loft('Spun brass bell', 'Brass', [
        (1.149,.029,.405,.463,.028),(1.156,.033,.401,.467,.032),
        (1.170,.029,.405,.463,.028),(1.179,.017,.417,.451,.016),(1.181,.008,.426,.442,.007)], steps=4)
    # Move the independently editable bell shell to the bar.
    parts.objects[-1].location.x = xyz((-.114,0,0)).x
    make_basket(parts)
    parts.box('Lamp bracket below basket', 'DarkMetal', (0,.752,.614),(.078,.043,.077),bevel=.008)
    parts.cylinder('Hub dynamo lamp housing', 'Ink', (0,.747,.630),(0,.747,.672),.033,24)
    parts.cylinder('Lamp retaining ring', 'Alloy', (0,.747,.666),(0,.747,.678),.033,24)
    parts.cylinder('Round front lamp optic', 'WarmLED', (0,.747,.675),(0,.747,.682),.024,24)


def make_basket(parts):
    top = [(-.160,1.041,.544),(-.188,1.040,.559),(-.194,1.027,.756),(-.181,1.022,.813),
        (-.144,1.020,.838),(.144,1.020,.838),(.181,1.022,.813),(.194,1.027,.756),
        (.188,1.040,.559),(.160,1.041,.544)]
    floor = [(x*.77,.802,(f-.677)*.76+.677) for x,_,f in top]
    mid = [((a[0]+b[0])*.5,(a[1]+b[1])*.5,(a[2]+b[2])*.5) for a,b in zip(top,floor)]
    parts.tube('Rolled rim of cargo basket', 'Ink', top, .0084, 10, closed=True)
    parts.tube('Middle wire of cargo basket', 'DarkMetal', mid, .0037, 7, closed=True)
    parts.tube('Welded bottom basket rail', 'Ink', floor, .0058, 8, closed=True)
    floor_mesh = [(x,.801,f) for x,_,f in floor] + [(x,.795,f) for x,_,f in floor]
    parts.mesh('Cargo basket floor plate', 'Ink', floor_mesh, ring_faces(2,len(floor)))
    for i in range(len(top)):
        j = (i + 1) % len(top)
        intervals = 8 if i in (4,9) else (5 if i in (1,7) else 2)
        for k in range(intervals):
            t = k / intervals
            a = tuple(floor[i][p]*(1-t)+floor[j][p]*t for p in range(3))
            b = tuple(top[i][p]*(1-t)+top[j][p]*t for p in range(3))
            parts.cylinder('Welded vertical basket wire', 'DarkMetal', a,b,.0035,6)
    for side in (-1,1):
        parts.tube('Basket support stay', 'DarkMetal', [(side*.062,.758,.463),(side*.089,.775,.553),
            (side*.111,.797,.686)], .007, 8)
    parts.box('Front fleet badge plaque', 'BicyclePaint', (0,.960,.829),(.152,.069,.018),bevel=.014)
    parts.box('Head badge brass edge', 'Brass', (0,.961,.839),(.131,.049,.008),bevel=.009)
    parts.box('Head badge ivory face', 'Ivory', (0,.961,.844),(.119,.043,.006),bevel=.009)
    parts.label('FEICUI', 'Ink', (0,.961,.848), .026)


def make_mudguard(parts, center, front):
    start, sweep = (-106,170) if front else (-118,208)
    parts.turn('Rolled edge full mudguard', 'Ivory', center, [(-.034,.376),(-.033,.383),(-.026,.388),
        (0,.391),(.026,.388),(.033,.383),(.034,.376),(.029,.377),(.024,.384),(0,.387),(-.024,.384),(-.029,.377)],
        32, start, sweep)
    for side in (-1,1):
        seam = arc((side*.027,center[1],center[2]),.388,start+3,sweep-6,28)
        parts.tube('Mudguard painted pinstripe', 'BicyclePaint', seam, .0018, 6)
        outer = spindle(side*.033,center,radians(start+20 if front else start+8),.381)
        parts.cylinder('Chromed mudguard stay', 'Alloy', (side*.057,center[1]+.008,center[2]),outer,.0037,8)
    parts.turn('Flexible trailing splash flap','Rubber',center,[(-.030,.376),(-.026,.384),(.026,.384),
        (.030,.376)],5,start-12,16)


def make_caliper(parts, center, side, angle):
    theta = radians(angle)
    x = side*(.040 if side < 0 else .041)
    tip = spindle(x,center,theta,.084)
    parts.box('Non-rotating disc brake caliper', 'Ink', tip, (.029,.041,.051),bevel=.009,pitch=angle,segments=3)
    parts.box('Caliper bridge chamfer', 'Brass', (x+side*.015,tip[1],tip[2]),(.009,.026,.037),
        bevel=.005,pitch=angle)
    for shift in (-.011,.011):
        parts.cylinder('Brake housing bolt', 'Alloy', (x,tip[1]+shift,tip[2]),
            (x+side*.020,tip[1]+shift,tip[2]),.004,8)
    anchor = spindle(side*.061,center,theta,.037)
    parts.cylinder('Caliper drop-out mount', 'DarkMetal', anchor,tip,.008,9)


def make_wheel(parts, rear):
    center = parts.center
    _,h,f = center
    parts.turn('Semi-slick bicycle tyre', 'Rubber', center, [(-.019,.307),(-.026,.321),(-.029,.334),(-.025,.344),
        (-.017,.352),(-.008,.355),(.008,.355),(.017,.352),(.025,.344),(.029,.334),(.026,.321),(.019,.307)], 60)
    for side in (-1,1):
        parts.turn('Moulded sidewall groove highlight', 'Tread', center, [(side*.026,.337),(side*.029,.336),
            (side*.030,.330),(side*.028,.330)], 60)
        parts.turn('Machined tyre bead seat', 'Alloy', center, [(side*.019,.303),(side*.022,.304),
            (side*.022,.321),(side*.018,.324),(side*.017,.313)], 60)
    parts.turn('Anodized deep central rim', 'DarkMetal', center, [(-.021,.306),(-.013,.286),(-.007,.282),
        (.007,.282),(.013,.286),(.021,.306),(.018,.310),(-.018,.310)], 60)
    parts.cylinder('Sealed hub shell', 'DarkMetal', (-.043,h,f),(.043,h,f),.021,20)
    for side in (-1,1):
        parts.cylinder('Hub spoke flange', 'Alloy', (side*.024,h,f),(side*.031,h,f),.032,20)
        for j in range(12):
            t = j*2*pi/12 + (.11 if side > 0 else 0)
            spoke_a = spindle(side*.030,center,t,.028)
            spoke_b = spindle(side*.010,center,t+.28*(-1 if j%2 else 1),.299)
            parts.cylinder('J-bend tensioned stainless spoke', 'Alloy',spoke_a,spoke_b,.00185,6)
    for i in range(24):
        theta = 2*pi*i/24
        for side in (-1,1):
            t = theta + .028*side
            center_tread = spindle(side*.023,center,t,.3530)
            parts.box('Semi-slick diagonal shoulder lug', 'Tread', center_tread,(.012,.003,.016),bevel=0,
                pitch=t*180/pi,yaw=side*27)
    valve_base = spindle(.005,center,2.36,.287)
    valve_cap = spindle(.005,center,2.36,.267)
    parts.cylinder('Presta valve stem', 'Alloy',valve_base,valve_cap,.0035,8)
    parts.cylinder('Valve dust cap', 'Rubber',valve_cap,spindle(.005,center,2.36,.263),.0043,8)
    for reflector_angle in (1.03,4.17):
        where = spindle(.007,center,reflector_angle,.217)
        parts.box('Spoke reflector black clip', 'Ink',where,(.017,.024,.063),bevel=.004,pitch=reflector_angle*180/pi)
        for side in (-1,1):
            parts.box('Amber spoke reflector', 'Amber', (.007+side*.009,where[1],where[2]),(.006,.019,.053),
                bevel=.003,pitch=reflector_angle*180/pi)
    rotor(parts, -.043)
    if rear:
        toothed_ring(parts, 'Rear transmission sprocket', center, .081, .041, .054, 18, 'DarkMetal')


def rotor(parts, x):
    """A thin ventilated rotor. Leaving faces out of the middle band creates real apertures."""
    cx, h, f = parts.center
    steps = 48
    bands = (.024,.048,.066,.081)
    points = [spindle(cx+x+layer, (cx,h,f), 2*pi*i/steps, radius)
              for layer in (-.0019,.0019) for radius in bands for i in range(steps)]
    faces = []
    plane = steps*len(bands)
    for band in range(len(bands)-1):
        for i in range(steps):
            if (band == 0 and i % 8 >= 4) or (band == 1 and i % 8 in (2,3)):
                continue
            j = (i+1)%steps
            a,b,c,d = band*steps+i,band*steps+j,(band+1)*steps+j,(band+1)*steps+i
            faces.append((a,b,c,d))
            faces.append((plane+d,plane+c,plane+b,plane+a))
    # Close the perimeter of each hole, as well as the round edges of the rotor.
    perimeter = {}
    for face in faces[::2]:
        for a,b in zip(face,face[1:]+face[:1]):
            key = tuple(sorted((a,b)))
            perimeter[key] = (a,b) if key not in perimeter else None
    for edge in perimeter.values():
        if edge:
            a,b = edge
            faces.append((b,a,plane+a,plane+b))
    parts.mesh('Ventilated stainless disc rotor', 'Alloy',points,faces)
    for i in range(6):
        bolt = spindle(x,parts.center,i*2*pi/6,.030)
        parts.cylinder('Rotor mount button', 'DarkMetal',(x-.003,bolt[1],bolt[2]),(x+.003,bolt[1],bolt[2]),.004,8)


def toothed_ring(parts, name, center, x, outer, inner_teeth, teeth, key):
    contour = []
    # The silhouette alternates between the roller seat and the flattened tooth tips.
    for i in range(teeth):
        for fraction,r in ((0,inner_teeth),(.22,outer),(.65,outer),(.88,inner_teeth)):
            contour.append(spindle(x,center,2*pi*(i+fraction)/teeth,r)[1:])
    parts.plate(name,key,contour,'x',x-.004,x+.004)


def chain(front, back, parts):
    a = (front[1],front[2])
    b = (back[1],back[2])
    x = .085
    lower = bezier((x,a[0]-.091,a[1]),(x,.253,-.25),(x,.291,-.47),(x,b[0]-.041,b[1]),steps=20)
    upper = bezier((x,b[0]+.041,b[1]),(x,.405,-.43),(x,.434,-.26),(x,a[0]+.091,a[1]),steps=20)
    track = lower + arc((x,b[0],b[1]),.041,190,162,14)[1:-1] + upper + arc((x,a[0],a[1]),.091,8,163,18)[1:-1]
    parts.tube('Roller chain foundation', 'DarkMetal', track, (.0045,.0042), 6, closed=True)
    # Compact alternating plates read as a roller chain in a close-up.
    for i,point in enumerate(lower[1:-1]+upper[1:-1:2]):
        parts.box('Link plate', 'Alloy' if i%2 else 'DarkMetal', (x+.004,point[1],point[2]),
            (.003,.008,.013),bevel=.0017,segments=1)


def offset(a,b):
    return tuple(x+y for x,y in zip(a,b))


def relative(a,b):
    return tuple(x-y for x,y in zip(a,b))


def make_crank(parts,left,right):
    _,h,f = CRANK
    parts.cylinder('Crank axle', 'DarkMetal', (-.131,h,f),(.131,h,f),.018,18)
    toothed_ring(parts, 'Single-speed drive sprocket', CRANK, .081, .092, .084, 40, 'DarkMetal')
    for side,pedal in ((-1,left),(1,right)):
        end = (side*.133,h,pedal.center[2])
        parts.tube('Forged crank arm', 'Alloy', [(side*.103,h,f),(side*.124,h,f+side*.051),end],
            [(.017,.024),(.012,.019),(.012,.017)], 10)
        parts.cylinder('Pedal spindle', 'DarkMetal',end,(side*.233,h,pedal.center[2]),.0084,12)
        x,_,p = pedal.center
        for side_rail in (-1,1):
            pedal.box('Open cast platform side rail','Rubber',(x+side_rail*.047,h,p),(.020,.025,.090),bevel=.006)
            pedal.box('Pedal side prism socket','Ink',(x,h,p+side_rail*.039),(.089,.024,.018),bevel=.004)
            pedal.box('Amber pedal reflector','Amber',(x,h,p+side_rail*.049),(.075,.015,.008),bevel=.003)
        pedal.box('Pedal bearing housing','DarkMetal',(x,h,p),(.088,.023,.022),bevel=.005)
        for a in (-.045,-.022,.022,.045):
            for b in (-.033,.033):
                pedal.box('Positive-grip pedal cleat','Tread',(x+a,h+.012,p+b),(.011,.006,.007),bevel=.0015,segments=1)


def write_bicycle(parts):
    frame, steer, front, rear, crank, left, right = parts
    export_model('CampusBicycle', [('BicycleAssembly',None,(0,0,0),None),
        ('Frame','BicycleAssembly',(0,0,0),frame), ('SeatAnchor','BicycleAssembly',SEAT,None),
        ('SteeringHead','BicycleAssembly',HEAD,steer), ('FrontWheel','SteeringHead',relative(FRONT,HEAD),front),
        ('RearWheel','BicycleAssembly',REAR,rear), ('Crank','BicycleAssembly',CRANK,crank),
        ('LeftPedal','Crank',LEFT,left), ('RightPedal','Crank',RIGHT,right)])