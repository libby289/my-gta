"""Editable mesh design for the electrified Feicui Loop E1 campus shuttle."""
from math import cos, pi, radians, sin

from transport_geometry import Parts, arc, bezier, collection, duplicate_parts, empty, export_model, spindle

RADIUS = .322
TRACK = .792
AXLE = 1.21


def wheel_arch(center, radius):
    return [(h, f) for _, h, f in arc((0, .322, center), radius, -88, 176, 20)]


def make_shuttle():
    body = Parts(collection('01  E1 • coachwork'), 'Coachwork')
    lights = Parts(collection('02  E1 • service brake'), 'Brake lenses')
    wheel = Parts(collection('03  E1 • wheel assembly'), 'Turbine wheel', (-TRACK, RADIUS, AXLE))

    body.loft('Electric battery case and floorpan', 'Ink', [(.273,.578,-1.81,1.78,.21),
        (.30,.637,-1.91,1.86,.19), (.43,.66,-1.95,1.96,.22), (.555,.665,-1.94,1.92,.21)], bevel=.014)
    body.loft('Coated passenger floor', 'Black', [(.504,.68,-1.86,1.53,.205),
        (.532,.71,-1.83,1.55,.194), (.561,.71,-1.83,1.55,.18)], bevel=.009)
    body.loft('Front cap with curved hood', 'ShuttlePaint', [(.408,.675,1.565,2.005,.12),
        (.465,.816,1.571,2.047,.162), (.57,.886,1.59,2.073,.182), (.663,.902,1.575,2.055,.185),
        (.752,.879,1.561,2.015,.185), (.872,.820,1.518,1.935,.165), (.948,.764,1.462,1.782,.108),
        (.975,.727,1.427,1.667,.098)], steps=7, bevel=.015)
    body.loft('Nose service hood', 'Ivory', [(.909,.635,1.483,1.914,.118),
        (.945,.642,1.478,1.855,.108), (.983,.616,1.464,1.755,.096), (.988,.602,1.47,1.719,.079)], steps=6, bevel=.009)
    body.loft('Rear tail gate and battery cover', 'ShuttlePaint', [(.412,.690,-2.003,-1.559,.133),
        (.47,.817,-2.046,-1.565,.16), (.561,.881,-2.061,-1.57,.181),
        (.672,.899,-2.045,-1.568,.177), (.763,.867,-2.006,-1.529,.155),
        (.817,.81,-1.962,-1.491,.142)], steps=7, bevel=.014)
    body.loft('Canopy ivory outer skin', 'Ivory', [(1.613,.721,-1.552,1.034,.191),
        (1.636,.751,-1.577,1.089,.208), (1.682,.747,-1.568,1.085,.207),
        (1.716,.677,-1.511,1.027,.198), (1.735,.606,-1.424,.929,.168)], steps=8, bevel=.012)
    body.loft('Canopy gasket and dark inner sheet', 'Ink', [(1.602,.689,-1.529,1.032,.18),
        (1.624,.733,-1.560,1.067,.189), (1.639,.742,-1.561,1.069,.198)], steps=7, bevel=.007)
    body.loft('Inset solar service panel', 'Solar', [(1.733,.526,-1.293,.765,.139),
        (1.742,.507,-1.275,.746,.136)], steps=6, bevel=.005)
    for x in (-.255, 0, .255):
        body.box('Thin solar panel bus bar', 'DarkMetal', (x,1.744,-.263), (.004,.003,1.90), bevel=.001)
    for f in (-1.01,-.77,-.53,-.29,-.05,.19,.43):
        body.box('Solar cell seam', 'DarkMetal', (0,1.744,f), (1.006,.003,.004), bevel=.001)

    # Open steps sit between the wheel arches. Each arch is cut into the skin profile.
    for side in (-1, 1):
        rear = wheel_arch(-AXLE, .371)
        front = wheel_arch(AXLE, .371)
        lower = [(.462,-1.953), (.397,-1.82), (.335,-1.63)] + rear + [(.346,-.775),
            (.372,-.69), (.372,.70), (.344,.776)] + front + [(.335,1.615), (.396,1.82), (.473,1.953)]
        belt = [(.724,1.937),(.809,1.742),(.827,1.558),(.76,1.38),(.721,.803),(.598,.754),
            (.596,-.736),(.736,-.803),(.775,-1.32),(.809,-1.63),(.754,-1.874),(.651,-1.976)]
        body.plate('Stamped quarter panels and open step sill', 'ShuttlePaint', lower + belt,
            'x', side*.838, side*.908, .014)
        for axle in (-AXLE, AXLE):
            body.turn('Rounded wheel opening flare', 'DeepJade', (side*.91,RADIUS,axle),
                [(-.009,.372),(-.003,.358),(.006,.358),(.015,.366),(.016,.390),(.008,.399),(-.011,.397)],
                22,-86,172)
            body.turn('Dark inner wheel arch', 'Black', (side*.794,RADIUS,axle),
                [(-.113,.347),(.113,.347),(.112,.358),(-.112,.358)],20,-88,176)
        body.box('Brushed step edge', 'Alloy', (side*.908,.532,.01), (.026,.067,1.44), bevel=.014)
        body.box('Stippled boarding step', 'Ink', (side*.826,.511,.01), (.191,.039,1.47), bevel=.016)
        for f in (-.56,-.39,-.22,-.05,.12,.29,.46,.63):
            body.box('Step anti-slip cleat', 'Rubber', (side*.845,.534,f), (.144,.007,.033), bevel=.002, segments=1)
        body.box('Recessed rocker accent', 'DeepJade', (side*.913,.457,.005), (.016,.055,1.405), bevel=.012)
        body.box('Rocker safety stripe', 'Ivory', (side*.923,.456,.005), (.005,.012,1.335), bevel=.003)
        # Painted body seam, marker and charging hatch.
        body.tube('Forward character line', 'Ivory', [(side*.907,.775,1.75),(side*.914,.794,1.617),
                (side*.918,.786,1.51),(side*.919,.760,1.39),(side*.918,.744,1.235),
                (side*.918,.728,1.006)], .010, 7)
        body.tube('Rear character line', 'Ivory', [(side*.909,.752,-1.83),(side*.917,.766,-1.68),
                (side*.919,.765,-1.55),(side*.920,.749,-1.35),(side*.920,.730,-.964)], .010, 7)
        body.box('Charge hatch seal', 'DeepJade', (side*.914,.637,-1.714), (.018,.123,.151), bevel=.019)
        body.box('Flush charge flap', 'ShuttlePaint', (side*.924,.638,-1.711), (.013,.101,.122), bevel=.015)
        body.box('Amber side marker', 'Amber', (side*.927,.608,1.752), (.018,.034,.097), bevel=.009)
        body.label('E1', 'Ivory', (side*.936,.687,1.748), .089, (side,0,0))
        body.label('FEICUI LOOP', 'Ivory', (side*.929,.406,.008), .044, (side,0,0), spacing=1.15)

    # Non-moving spindle/drive details live in the coachwork. The wheel's drum and rim roll.
    for f in (-AXLE, AXLE):
        body.cylinder('Axle tube behind enclosed brakes', 'DarkMetal', (-.685,RADIUS,f), (.685,RADIUS,f), .052)
        for side in (-1,1):
            body.cylinder('Enclosed brake backing plate', 'DarkMetal', (side*.648,RADIUS,f),
                (side*.679,RADIUS,f), .113, 24)
            body.tube('Suspension link', 'Ink', [(side*.647,RADIUS,f),
                (side*.62,.461,f+.15),(side*.542,.483,f+.261)], .022, 10)

    # Chrome-less individual lamp pods and rear brake lenses.
    for side in (-1, 1):
        body.box('Inset headlight housing', 'Ink', (side*.514,.699,2.035), (.421,.121,.062), bevel=.028, yaw=7*side, segments=3)
        body.box('Metallic headlight carrier', 'Alloy', (side*.508,.702,2.069), (.376,.085,.039), bevel=.024, yaw=7*side, segments=3)
        body.box('Smoked inner headlight mask', 'Black', (side*.508,.702,2.089), (.35,.069,.023), bevel=.024, yaw=7*side)
        for i in range(3):
            x = side * (.408 + .076*i)
            f = 2.107 - i*.010
            body.cylinder('Round LED projector bezel', 'Alloy', (x,.705,f-.012),(x,.705,f+.003), .027, 18)
            body.cylinder('Round LED optic', 'WarmLED', (x,.705,f+.001),(x,.705,f+.012), .019, 18)
        body.box('Continuous running light', 'WarmLED', (side*.517,.676,2.094), (.313,.008,.014), bevel=.003, yaw=7*side)
        body.box('Turn indicator in headlight corner', 'Amber', (side*.648,.707,2.072), (.037,.037,.031), bevel=.009, yaw=7*side)
        body.box('Rear tail pod', 'Ink', (side*.513,.675,-2.037), (.441,.119,.076), bevel=.023, yaw=-8*side, segments=3)
        body.box('Tail pod internal black mask', 'Black', (side*.517,.679,-2.078), (.413,.083,.032), bevel=.016, yaw=-8*side)
        for j in range(4):
            x = side * (.366 + j*.067)
            f = -2.108 + .14*(abs(x)-.513)
            lights.box('Red service brake optic', 'BrakeLens', (x,.683,f), (.059,.037,.016), bevel=.009, yaw=-8*side)
        body.box('Rear turn optic', 'Amber', (side*.672,.680,-2.089), (.064,.034,.023), bevel=.007, yaw=-8*side)
        body.box('Low road reflector', 'Reflector', (side*.621,.512,-2.054), (.088,.026,.017), bevel=.006, yaw=-8*side)
    body.box('Nose lower grille insert', 'Black', (0,.554,2.063), (1.284,.125,.091), bevel=.038, segments=3)
    for i in range(17):
        body.box('Grille cooling fin', 'DarkMetal', ((i-8)*.068,.552,2.107), (.018,.069,.008), bevel=.004, roll=-12)
    body.box('Front skid trim', 'DarkMetal', (0,.466,2.06), (1.055,.047,.082), bevel=.015)
    body.box('Front route plaque', 'Ink', (0,.757,2.034), (.245,.079,.046), bevel=.013)
    body.label('E1', 'Ivory', (0,.758,2.059), .065)
    body.box('Rear fleet marker plate', 'Ivory', (0,.520,-2.072), (.453,.091,.043), bevel=.012)
    body.label('FC  •  01', 'Ink', (0,.520,-2.096), .068, (0,0,-1))
    body.box('Rear upper brake carrier', 'Ink', (0,1.605,-1.551), (.442,.047,.022), bevel=.009)
    lights.box('High-mounted service brake strip', 'BrakeLens', (0,1.605,-1.564), (.393,.019,.013), bevel=.004)
    for z in range(5):
        body.box('Rear battery vent', 'DeepJade', (0,.64+z*.021,-2.064+z*.007), (.215,.008,.016), bevel=.003)

    # Calibrated to the existing 1.6 m cabin hull and 4.2 m nose-to-tail geometry.
    for side in (-1,1):
        body.tube('Raked front windscreen upright', 'Ink', [(side*.736,.919,1.565),
            (side*.716,1.061,1.468),(side*.681,1.434,1.186),(side*.643,1.626,1.014)], [.032,.033,.030,.030], 12)
        body.tube('Rear canopy stanchion', 'Ink', [(side*.766,.681,-1.678),(side*.756,.921,-1.632),
            (side*.714,1.441,-1.482),(side*.667,1.617,-1.395)], [.037,.035,.031,.028], 12)
        body.tube('Central structural stanchion', 'Ink', [(side*.767,.567,-.574),(side*.746,.896,-.579),
            (side*.722,1.500,-.574),(side*.711,1.603,-.579)], [.027,.027,.023,.023], 11)
        body.tube('Seat row safety hoop', 'Alloy', [(side*.724,.618,-.707), (side*.756,.764,-.785),
            (side*.752,.988,-.803),(side*.748,1.019,-.774),(side*.737,1.013,-.64),
            (side*.731,.965,-.611),(side*.700,.819,-.596)], .014, 10)
        body.tube('Boarding grab rail', 'Brass', bezier((side*.753,.900,-.558),(side*.892,.943,-.558),
            (side*.831,1.160,-.558),(side*.729,1.198,-.558)), .014, 10)
        body.tube('Rear passenger hold rail', 'Alloy', [(side*.697,.775,-1.276),(side*.774,.836,-1.307),
            (side*.769,.979,-1.312),(side*.759,1.015,-1.335),(side*.748,1.017,-1.52)], .014, 10)
        body.tube('Foldaway mirror arm', 'Ink', [(side*.702,1.220,1.303),(side*.811,1.211,1.338),
            (side*.868,1.254,1.335),(side*.876,1.285,1.321)], .014, 10)
        body.box('Rounded mirror casing', 'ShuttlePaint', (side*.870,1.326,1.327), (.158,.105,.069), bevel=.031, yaw=side*13, segments=4)
        body.box('Optical mirror', 'Mirror', (side*.872,1.327,1.288), (.124,.078,.012), bevel=.022, yaw=side*13)
        for f in (.43,-.71):
            body.box('Canopy reading light', 'WarmLED', (side*.428,1.609,f), (.087,.016,.151), bevel=.011)

    # A one-sided glazing surface avoids a double transparent layer in Unity.
    rows = [(.954,.724,1.556), (1.108,.712,1.434), (1.306,.692,1.279), (1.493,.666,1.123), (1.619,.644,1.026)]
    points = [(x*w, h, f+.045*(1-x*x)) for h,w,f in rows for x in (-1,-.67,-.33,0,.33,.67,1)]
    faces = [(a,a+1,a+8,a+7) for a in range(27) if a%7 != 6]
    body.mesh('Curved clear laminated windscreen', 'Glass', points, faces, True, False)
    body.tube('Lower screen rubber channel', 'Ink', [(x*.726,.953,1.558+.045*(1-x*x)) for x in (-1,-.8,-.6,-.4,-.2,0,.2,.4,.6,.8,1)], .019, 10)
    body.tube('Upper screen rubber channel', 'Ink', [(x*.643,1.618,1.026+.045*(1-x*x)) for x in (-1,-.8,-.6,-.4,-.2,0,.2,.4,.6,.8,1)], .015, 10)
    for side in (-1,1):
        body.tube('Wiper carrier', 'Black', [(side*.238,.971,1.607),(side*.274,1.037,1.559),
            (side*.483,1.090,1.519)], .007, 8)
        body.tube('Wiper blade', 'Black', [(side*.367,1.062,1.551),(side*.487,1.096,1.517),
            (side*.621,1.139,1.472)], .008, 8)
    body.box('Fleet route display frame', 'Ink', (0,1.537,1.128), (.586,.093,.055), bevel=.014)
    body.box('Fleet route display face', 'Black', (0,1.539,1.159), (.548,.069,.013), bevel=.010)
    body.label('E1  /  NORTH GATE', 'Display', (0,1.539,1.168), .047)

    # Textured-looking stitched upholstery and real, visible driver controls.
    for row, f in enumerate((.736,-.174,-1.084), start=1):
        body.box(f'Row {row} raised deck mount', 'Ink', (0,.604,f-.12), (1.09,.148,.347), bevel=.037)
        body.box(f'Row {row} tubular seat frame', 'DarkMetal', (0,.695,f-.06), (1.25,.070,.401), bevel=.021)
        for side in (-1,1):
            x = side*.325
            body.box(f'Row {row} padded seat base', 'Fabric', (x,.757,f), (.592,.114,.437), bevel=.051, segments=4)
            body.box(f'Row {row} stitched backrest', 'Fabric', (x,.966,f-.197), (.575,.343,.103), bevel=.049, pitch=-10, segments=4)
            body.box(f'Row {row} warm headrest', 'Leather', (x,1.151,f-.239), (.459,.096,.084), bevel=.037, pitch=-10, segments=4)
            for offset in (-.150, .15):
                body.tube('Backrest stitched welt seam', 'Stitch', [(x+offset,.831,f-.113),
                    (x+offset,.981,f-.138),(x+offset,1.086,f-.154)], .003, 6)
                body.tube('Seat stitched welt seam', 'Stitch', [(x+offset,.799,f-.152),
                    (x+offset,.815,f-.092),(x+offset,.815,f+.150),(x+offset,.796,f+.198)], .003, 6)
            body.box('Seat belt buckle', 'Ink', (x+side*.238,.800,f-.145), (.049,.051,.057), bevel=.009, pitch=-10)
            body.box('Seat belt release', 'Reflector', (x+side*.238,.829,f-.147), (.030,.008,.035), bevel=.004)
    body.loft('Dashboard binnacle', 'Ink', [(.859,.646,1.176,1.548,.136), (.949,.663,1.160,1.51,.117),
        (1.011,.651,1.209,1.475,.104)], bevel=.016)
    body.box('Jade dash fascia', 'DeepJade', (0,.956,1.165), (1.194,.085,.063), bevel=.020, pitch=12)
    body.box('Driver digital pod', 'Ink', (-.327,1.027,1.242), (.273,.050,.173), bevel=.018, pitch=12)
    body.box('Driver screen', 'Display', (-.328,1.049,1.229), (.215,.012,.102), bevel=.011, pitch=12)
    body.box('Glove box seam', 'Black', (.328,.972,1.180), (.361,.034,.022), bevel=.008)
    for i in range(5):
        body.box('Dashboard vent louver', 'DarkMetal', (.508-i*.025,.979,1.159), (.008,.027,.008), bevel=.002)
    body.box('Drive selector pedestal', 'Ink', (0,.759,1.15), (.142,.371,.207), bevel=.028)
    body.tube('Drive selector stalk', 'Alloy', [(0,.944,1.096),(0,.973,1.061),(0,.987,1.061)], .008, 8)
    body.box('Drive selector knob', 'Brass', (0,.997,1.061), (.049,.029,.046), bevel=.010)
    body.cylinder('Steering column', 'DarkMetal', (-.324,.879,1.230), (-.324,1.036,1.042), .031, 14)
    center = (-.324,1.045,1.029)
    wheel_outline = [(center[0]+.155*sin(t*2*pi/40),center[1]+.137*cos(t*2*pi/40),
                      center[2]+.072*cos(t*2*pi/40)) for t in range(40)]
    body.tube('Hand-wrapped steering wheel', 'Rubber', wheel_outline, .015, 9, closed=True)
    for t in (pi*.55,pi*1.05,pi*1.48):
        body.tube('Steering wheel spoke', 'DarkMetal', [center,(center[0]+.145*sin(t),
            center[1]+.13*cos(t),center[2]+.068*cos(t))], .019, 10)
    body.box('Steering wheel center pad', 'Ink', center, (.111,.072,.037), bevel=.017, pitch=-25)
    body.box('Horn insert', 'Brass', (-.324,1.048,1.002), (.033,.021,.016), bevel=.006, pitch=-25)
    for x, size in ((-.371,(.095,.020,.097)),(-.241,(.058,.020,.113))):
        body.tube('Pedal arm', 'Alloy', [(x,.777,1.34),(x,.608,1.26)], .009, 8)
        body.box('Pedal textured contact plate', 'Rubber', (x,.613,1.233), size, bevel=.007, pitch=26)
    body.box('Rear under-canopy destination plate', 'DarkMetal', (0,1.583,-1.49), (.559,.054,.024), bevel=.008)
    body.label('LAKESIDE  /  CAMPUS SERVICE', 'Ivory', (0,1.582,-1.506), .030, (0,0,-1))

    make_wheel(wheel)
    for x,f in ((TRACK,AXLE),(-TRACK,-AXLE),(TRACK,-AXLE)):
        pivot = empty(wheel.group, ('Left' if x < 0 else 'Right') + (' front' if f > 0 else ' rear') + ' wheel pivot', (x,RADIUS,f))
        duplicate_parts(wheel, pivot, 0)
    return body, lights, wheel


def make_wheel(parts):
    cx, h, f = parts.center
    center = parts.center
    parts.turn('Rounded tyre carcass', 'Rubber', center, [(-.113,.197),(-.121,.230),(-.119,.271),
        (-.108,.294),(-.084,.312),(-.047,.319),(.047,.319),(.084,.312),(.108,.294),(.119,.271),
        (.121,.230),(.113,.197),(.072,.192),(-.072,.192)], steps=48)
    for side in (-1,1):
        parts.turn('Moulded shoulder stripe', 'Tread', center, [(side*.116,.257),(side*.121,.259),
            (side*.121,.276),(side*.114,.278)], steps=48)
        parts.turn('Two-tone rim lip', 'Alloy', center, [(side*.096,.179),(side*.120,.173),
            (side*.128,.176),(side*.131,.198),(side*.124,.210),(side*.102,.214),(side*.096,.204)], steps=48)
        parts.turn('Rim inner barrel', 'DarkMetal', center, [(side*.021,.179),(side*.104,.180),
            (side*.112,.190),(side*.104,.199),(side*.020,.190)], steps=40)
        parts.cylinder('Wheel drum and hub', 'DarkMetal', (cx,h,f),(cx+side*.115,h,f), .112, 26)
        parts.cylinder('Machined hub cap', 'Alloy', (cx+side*.104,h,f),(cx+side*.141,h,f), .075, 28)
        parts.cylinder('Ochre fleet hub badge', 'Brass', (cx+side*.138,h,f),(cx+side*.147,h,f), .033, 20)
        for i in range(6):
            theta = i*pi/3
            a, b, c, d = (spindle(cx,center,theta+off,r)[1:] for off,r in ((-.31,.061),(.30,.057),(.23,.188),(-.04,.192)))
            parts.plate('Swept turbine spokes', 'Alloy', [a,b,c,d], 'x', cx+side*.088, cx+side*.119, .008)
            bolt = spindle(cx+side*.144,center,theta,.052)
            parts.cylinder('Wheel lug nut', 'Ink', bolt, (bolt[0]+side*.008,bolt[1],bolt[2]), .009, 6)
        valve_a = spindle(cx+side*.133,center,.47,.167)
        valve_b = spindle(cx+side*.149,center,.47,.156)
        parts.cylinder('Tubeless valve stem', 'Rubber', valve_a, valve_b, .006, 8)
    # Thin rubber blocks describe a staggered road tread without increasing the collider radius.
    for i in range(32):
        t = i*2*pi/32
        for side in (-1,1):
            theta = t + .034*side
            x = cx+side*.045
            where = spindle(x,center,theta,.3198)
            parts.box('Offset shoulder tread', 'Tread', where, (.069,.0034,.025), bevel=0,
                pitch=theta*180/pi, yaw=side*10)


def write_shuttle(parts):
    body, lights, wheel = parts
    export_model('CampusShuttle', [('ShuttleAssembly',None,(0,0,0),None),
        ('Coachwork','ShuttleAssembly',(0,0,0),body), ('BrakeLamps','ShuttleAssembly',(0,0,0),lights)])
    export_model('CampusShuttleWheel', [('WheelAssembly',None,(0,0,0),None),
        ('WheelMesh','WheelAssembly',(0,0,0),wheel)])