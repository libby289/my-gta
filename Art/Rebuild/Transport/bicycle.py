"""Editable Feicui C2. Set FEICUI_C2_FIT=classic for the original adult bicycle."""
from math import asin, atan2, cos, hypot, pi, radians, sin, sqrt
import os

from transport_geometry import Parts, arc, attach, bezier, collection, empty, export_model, ring_faces, spindle, xyz

FIT = os.environ.get('FEICUI_C2_FIT', 'frog').lower()
if FIT not in ('frog', 'classic'):
    raise ValueError('FEICUI_C2_FIT must be frog or classic')
FROG = FIT == 'frog'

RADIUS = .355
FRONT = (0, RADIUS, .59)
REAR = (0, RADIUS, -.59)
HEAD = (0, .993, .386)
HEAD_BASE = (0, .785, .445)
KEEL = (0, .345, -.104)
SEAT = (0, .961, -.235) if FROG else (0, 1.076, -.281)
CRANK = (0, .6717, -.125) if FROG else KEEL
RIGHT = (.204, 0, .098) if FROG else (.184, 0, .151)
LEFT = tuple(-v for v in RIGHT)
PITCH = .0127
DRIVE_TEETH, REAR_TEETH = 39, 15
CHAIN_X = .087
BAR_RATIO = .4  # 37 degrees at the fork requires only 14.8 degrees at the grips.


def grip_ends(side):
    if FROG:
        return (side*.232,1.292,.275), (side*.334,1.286,.215)
    return (side*.209,1.141,.381), (side*.309,1.139,.342)


def grip_center(side):
    return tuple((a+b)*.5 for a,b in zip(*grip_ends(side)))


def make_bicycle():
    frame = Parts(collection('01  C2 • frame and cargo rack'), 'Frame')
    steer = Parts(collection('02  C2 • steering and front basket'), 'Steering', HEAD)
    front = Parts(collection('03  C2 • wheelsets'), 'Front roll', FRONT)
    rear = Parts(front.group, 'Rear roll', REAR)
    crank = Parts(collection('04  C2 • crankset and pedals'), 'Crank roll', CRANK)
    left = Parts(crank.group, 'Left pedal', offset(CRANK, LEFT))
    right = Parts(crank.group, 'Right pedal', offset(CRANK, RIGHT))
    make_frame(frame)
    bars = Parts(steer.group, 'Handlebar', HEAD) if FROG else steer
    make_controls(steer, bars)
    make_wheel(front, False)
    make_wheel(rear, True)
    extra = ()
    if FROG:
        freewheel = Parts(crank.group, 'Freewheel', REAR)
        upper, lower = make_drive(frame, crank, freewheel, left, right)
        attach(bars.pivot, steer.pivot)
        extra = (bars, freewheel, upper, lower)
    else:
        make_crank(crank, left, right)
    attach(front.pivot, steer.pivot)
    attach(left.pivot, crank.pivot)
    attach(right.pivot, crank.pivot)
    for name, parent, point in (('SeatAnchor', frame, SEAT), ('LeftGrip', bars, grip_center(-1)),
                                ('RightGrip', bars, grip_center(1))):
        marker = empty(parent.group, name + ' source', point)
        marker.empty_display_size = .024
        attach(marker, parent.pivot)
    if FROG:
        rig_bicycle(steer, crank, left, right, *extra)
    return frame, steer, front, rear, crank, left, right, *extra


def make_frame(frame):
    seat_top = (0,.809,-.249) if FROG else (0,.887,-.287)
    # A broad low step and two shaped tubes rather than a traditional diamond frame.
    # Leave space for the mudguard and the full sweep of the unchanged fork.
    spine = (bezier(KEEL,(0,.370,.100),(0,.680,.155),(0,.848,.413),steps=16) if FROG else
             bezier(KEEL,(0,.385,.111),(0,.562,.361),(0,.837,.422),steps=16))
    frame.tube('Hydroformed low-step down tube', 'BicyclePaint', spine,
        [(.041+.009*sin(i*pi/17),.040+.012*sin(i*pi/17)) for i in range(len(spine))], 14)
    frame.tube('Upper reinforcing bridge', 'BicyclePaint', [
        (0,.651,-.234),CRANK if FROG else (0,.643,-.146),(0,.650,-.042),(0,.691,.096),(0,.761,.239),(0,.845,.402)],
        [(.025,.030),(.028,.032),(.027,.030),(.024,.027),(.021,.025),(.021,.023)], 12)
    frame.tube('Seat mast', 'BicyclePaint', [KEEL,(0,.516,-.168),(0,.675,-.233),seat_top],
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
    if FROG:
        make_riser(frame, seat_top)
        make_frog_saddle(frame)
    else:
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
    if FROG:
        # An open shackle straddles the tyre; the rack carries the bridge above the mudguard.
        frame.box('Ring lock bridge','DarkMetal',(0,.749,-.495),(.137,.013,.068),bevel=.005)
        for side in (-1,1):
            frame.box('Shared-bike ring lock body','Ink',(side*.062,.697,-.498),(.041,.105,.090),
                      bevel=.014,segments=3)
            frame.box('Fleet ID tile','Ivory',(side*.082,.706,-.498),(.005,.042,.060),bevel=.002)
            frame.label('C2','DeepJade',(side*.0847,.706,-.498),.020,(side,0,0))
            frame.cylinder('Tamper-proof lock bolt','Alloy',(side*.081,.670,-.498),
                           (side*.085,.670,-.498),.005,8)
    else:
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

    if FROG:
        return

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


def make_riser(frame, seat_top):
    # The low junction still joins both chain stays. A gusset supports the new load path into the bridge.
    _,h,f = CRANK
    frame.tube('Drive cradle brace', 'BicyclePaint', [KEEL,(0,.418,-.090),(0,.556,-.085),CRANK],
               [(.030,.040),(.020,.025),(.019,.023),(.033,.042)], 14)
    frame.cylinder('Lower stay junction', 'BicyclePaint', (-.058,.345,-.104),(.058,.345,-.104),.044,24)
    frame.cylinder('Bottom bracket housing', 'BicyclePaint', (-.072,h,f),(.072,h,f),.046,28)
    for side in (-1,1):
        frame.cylinder('Cradle cover bezel', 'DeepJade', (side*.056,.345,-.104),(side*.062,.345,-.104),.033,24)
        frame.cylinder('Cradle cover', 'Ivory', (side*.062,.345,-.104),(side*.064,.345,-.104),.028,24)
        # A small enamel frog on the old lower junction distinguishes the short-reach C2.
        for eye in (-1,1):
            z = -.104+eye*.011
            frame.cylinder('Enamel eye','DeepJade',(side*.064,.353,z),(side*.0655,.353,z),.006,14)
            frame.cylinder('Gilt pupil','Brass',(side*.0655,.353,z),(side*.066,.353,z),.0026,10)
        frame.tube('Enamel smile','DeepJade',bezier((side*.0645,.342,-.120),(side*.0645,.329,-.112),
                   (side*.0645,.329,-.096),(side*.0645,.342,-.088),12),.0018,7)
        for x1,x2,r,key in ((.068,.074,.042,'DeepJade'),(.074,.077,.036,'Brass'),(.077,.080,.031,'Ink')):
            frame.cylinder('Sealed outboard bottom bracket cup',key,(side*x1,h,f),(side*x2,h,f),r,24)
        frame.tube('Rack front brace','DarkMetal',[(side*.022,.755,-.250),(side*.075,.745,-.332),
                   (side*.103,.761,-.398)],.006,9)
    frame.cylinder('Anodized telescoping seatpost','Alloy',seat_top,(0,.868,-.238),.017,16)
    frame.cylinder('Tamper-resistant seat collar','Ink',(0,.791,-.247),(0,.818,-.248),.034,20)
    frame.cylinder('Seatpost compression ferrule','Brass',(0,.818,-.248),(0,.822,-.247),.029,20)
    frame.box('Seat clamp screw housing','DarkMetal',(0,.805,-.279),(.040,.028,.036),bevel=.006)
    frame.cylinder('Seat clamp fastener','Alloy',(-.027,.805,-.287),(.027,.805,-.287),.007,10)
    for side in (-1,1):
        frame.cylinder('Socket screw','Ink',(side*.026,.805,-.287),(side*.028,.805,-.287),.004,6)
    # The rear hydraulic line runs inside the bridge and exits beside the left stay.
    end = spindle(-.055,REAR,radians(-61),.084)
    frame.tube('Rear hydraulic hose','Rubber',bezier((-.016,.711,-.255),(-.079,.662,-.351),
               (-.088,.469,-.539),end,16),.0034,8)


def make_frog_saddle(parts):
    # A short nose leaves room between the thighs. SeatAnchor lies exactly on the centre crown.
    sections = [(-.379,.032,.904,.942),(-.369,.082,.898,.957),(-.349,.111,.891,.966),
                (-.317,.122,.884,.968),(-.279,.106,.881,.964),(-.252,.083,.880,.962),
                (-.235,.070,.880,.961),(-.212,.058,.882,.946),(-.185,.045,.886,.934),
                (-.152,.039,.892,.928),(-.130,.027,.897,.923),(-.119,.013,.902,.919)]
    def skin(f,w,lo,hi,t):
        return (w*sin(t), (lo+hi)*.5+(hi-lo)*.5*cos(t), f)
    points = [skin(*s,j*pi/12) for s in sections for j in range(24)]
    parts.mesh('Brown stitched saddle cover','Leather',points,ring_faces(len(sections),24),True)
    for side in (-1,1):
        welt = [skin(*s,side*1.38) for s in sections]
        parts.tube('Saddle cover welt','Stitch',welt,.0018,7)
        # Hand seam follows the curved shoulder of the cover.
        ridge = [skin(*s,side*1.14) for s in sections]
        for a,b in zip(ridge,ridge[1:]):
            n = max(1,round(hypot(b[0]-a[0],b[2]-a[2])/.012))
            for j in range(n):
                ends = [tuple(x+(y-x)*(j+t)/n for x,y in zip(a,b)) for t in (.12,.79)]
                parts.cylinder('Waxed thread saddle stitch','Stitch',*ends,.00095,5)
        parts.tube('Saddle steel rail','DarkMetal',[(side*.064,.894,-.326),(side*.062,.872,-.315),
                   (side*.032,.853,-.276),(side*.028,.853,-.214),(side*.024,.897,-.153)],.006,10)
        for h,r,key in ((.876,.019,'DarkMetal'),(.881,.016,'Rubber'),(.890,.018,'Alloy')):
            parts.cylinder('Saddle elastomer isolator',key,(side*.063,h,-.320),(side*.063,h+.010,-.320),r,14)
        for index in (2,4,9):
            x,h,f=skin(*sections[index],side*1.72)
            parts.cylinder('Flush saddle rivet','Brass',(x-side*.002,h,f),(x+side*.002,h,f),.004,10)
    parts.box('Cradle under saddle rails','Ink',(0,.855,-.240),(.077,.032,.064),bevel=.009)
    parts.cylinder('Saddle tilt pivot','Alloy',(-.044,.854,-.24),(.044,.854,-.24),.009,12)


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


def make_controls(parts, bars):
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
    if FROG:
        make_frog_controls(parts, bars)
    else:
        make_classic_controls(parts)
    make_basket(parts)
    parts.box('Lamp bracket below basket', 'DarkMetal', (0,.752,.614),(.078,.043,.077),bevel=.008)
    parts.cylinder('Hub dynamo lamp housing', 'Ink', (0,.747,.630),(0,.747,.672),.033,24)
    parts.cylinder('Lamp retaining ring', 'Alloy', (0,.747,.666),(0,.747,.678),.033,24)
    parts.cylinder('Round front lamp optic', 'WarmLED', (0,.747,.675),(0,.747,.682),.024,24)


def make_frog_controls(fork, bars):
    # Split the stem on the steering axis. The geared neck permits full wheel lock clear of the belly.
    def neck(y):
        return (0,y,HEAD[2]+(y-HEAD[1])*(HEAD[2]-HEAD_BASE[2])/(HEAD[1]-HEAD_BASE[1]))
    for a,b,r,key in ((.993,1.035,.023,'Alloy'),(1.027,1.034,.039,'Ink'),
                      (1.034,1.078,.042,'DeepJade'),(1.078,1.083,.041,'Brass')):
        fork.cylinder('Steerer output sleeve',key,neck(a),neck(b),r,24)
    for a,b,r,key in ((1.083,1.090,.035,'Ink'),(1.090,1.104,.031,'Alloy'),(1.104,1.109,.029,'Brass')):
        bars.cylinder('Steerer input bearing',key,neck(a),neck(b),r,24)
    bars.tube('Stem with raised reach','Alloy',[neck(1.10),neck(1.174),neck(1.20),
              (0,1.224,.340),(0,1.235,.366),(0,1.237,.394)], [.022,.021,.021,.021,.020,.021],16)
    bars.box('Four-bolt handlebar clamp','Ink',(0,1.238,.393),(.071,.059,.064),bevel=.011)
    bars.box('Clamp faceplate','DarkMetal',(0,1.265,.393),(.068,.013,.061),bevel=.005)
    for x in (-.023,.023):
        for f in (.375,.411):
            bars.cylinder('Recessed stem bolt','Alloy',(x,1.270,f),(x,1.274,f),.005,10)
            bars.cylinder('Recessed hex socket','Ink',(x,1.274,f),(x,1.275,f),.0026,6)
    for side in (-1,1):
        root,tip = grip_ends(side)
        points = [(0,1.239,.394),(side*.064,1.241,.394),(side*.100,1.249,.389),
                  (side*.132,1.264,.369),(side*.164,1.280,.333),(side*.199,1.293,.295),root,tip]
        bars.tube('Swept commuter handlebar','Alloy',points,[.017,.017,.016,.016,.015,.014,.013,.012],16)
        def grip(t):
            return tuple(a+(b-a)*t for a,b in zip(root,tip))
        bars.cylinder('Ribbed grip cover','Rubber',root,tip,.020,20)
        for i in range(1,14):
            bars.cylinder('Grip ridge','Tread',grip(i/15),grip(i/15+.023),.0214,16)
        for a,b,r,key in ((-.035,.006,.021,'Ink'),(.006,.034,.0215,'Brass'),
                          (.941,.971,.021,'Brass'),(.971,1.02,.021,'DarkMetal'),(1.02,1.034,.012,'Ink')):
            bars.cylinder('Handlebar end cap',key,grip(a),grip(b),r,16)
        bars.box('Brake perch','Ink',(side*.209,1.292,.291),(.039,.040,.043),bevel=.009,yaw=side*34)
        bars.cylinder('Lever pivot','Brass',(side*.219,1.272,.306),(side*.219,1.310,.306),.006,12)
        bars.tube('Forged brake lever','Alloy',[(side*.218,1.282,.305),(side*.234,1.274,.322),
                  (side*.255,1.266,.318),(side*.289,1.259,.299),(side*.315,1.258,.279),
                  (side*.321,1.261,.277)],[.007,.009,.007,.006,.006,.008],10)
        bars.cylinder('Brake barrel adjuster','DarkMetal',(side*.190,1.287,.305),
                      (side*.178,1.279,.327),.008,10)
        bars.tube('Brake cable housing','Rubber',bezier((side*.180,1.280,.324),
                  (side*.114,1.244,.495),(side*.079,1.138,.454),neck(1.064),16),.0035,8)
    # Route both lines through the rotary union, then follow the fork and the frame respectively.
    fork.tube('Front lower hydraulic hose','Rubber',bezier(neck(1.062),(-.081,.850,.439),
              (-.081,.596,.454),spindle(-.055,FRONT,radians(-55),.084),18),.0034,8)
    fork.tube('Rear brake frame entry','Rubber',bezier(neck(1.060),(.080,.995,.356),
              (.062,.854,.426),(.007,.844,.399),10),.0034,8)
    bars.cylinder('Bell collar','Ink',(-.116,1.252,.380),(-.116,1.280,.380),.020,16)
    bars.tube('Bell push lever','Ink',[(-.120,1.272,.375),(-.150,1.284,.365),(-.166,1.292,.354)],.005,9)
    bars.box('Thumb button','Rubber',(-.166,1.292,.354),(.015,.012,.021),bevel=.004)
    bell = bars.loft('Spun brass bell','Brass',[
        (1.276,.030,.350,.410,.029),(1.282,.033,.347,.413,.032),(1.296,.029,.351,.409,.028),
        (1.305,.017,.363,.397,.016),(1.307,.008,.372,.388,.007)],steps=5)
    bell.location.x = xyz((-.116,0,0)).x
    bars.cylinder('Bell boss','DarkMetal',(-.116,1.307,.380),(-.116,1.312,.380),.005,10)


def make_classic_controls(parts):
    parts.tube('Stem with raised reach', 'Alloy', [HEAD, (0,1.075,.366),(0,1.111,.384),(0,1.116,.448)], .022, 12)
    parts.box('Four-bolt handlebar clamp', 'Ink', (0,1.115,.442),(.062,.057,.063),bevel=.012)
    for x in (-.020,.020):
        for f in (.427,.450):
            parts.cylinder('Recessed stem bolt', 'Alloy', (x,1.143,f),(x,1.146,f),.0045, 8)
    for side in (-1,1):
        root, tip = grip_ends(side)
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
    if rear and not FROG:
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


def sprocket(parts, teeth, drive):
    """A half-inch roller chain meshes with the pitch circle, between each pair of tips."""
    center = parts.center
    radius = PITCH/(2*sin(pi/teeth))
    root = radius-(.015 if drive else .013)
    contour = []
    for i in range(teeth):
        for phase,r in ((0,radius-.004),(.20,radius-.002),(.38,radius+.003),
                        (.62,radius+.003),(.80,radius-.002)):
            angle = 2*pi*(i+phase)/teeth
            for x,rad in ((-.002,root),(-.002,r),(.002,r),(.002,root)):
                contour.append(spindle(CHAIN_X+x,center,angle,rad))
    parts.mesh('Drive chainring 39T' if drive else 'Rear transmission sprocket 15T',
               'DarkMetal',contour,ring_faces(5*teeth,4,True))
    _,h,f = center
    if drive:
        # A forged five-arm spider with open windows, visible through the floating guard.
        for i in range(5):
            a = 2*pi*i/5
            points = [spindle(CHAIN_X,center,a+angle,r)[1:] for r,angle in
                      ((.015,-.38),(.045,-.03),(.067,.03),(.067,.29),(.042,.26),(.015,.37))]
            parts.plate('Swept chainring spider','DarkMetal',points,'x',.083,.091,.0015)
            _,y,z=spindle(0,center,a+.16,.055)
            parts.cylinder('Chainring bolt','Brass',(.091,y,z),(.095,y,z),.0055,10)
            parts.cylinder('Chainring hex recess','Ink',(.095,y,z),(.0955,y,z),.0027,6)
        parts.cylinder('Spider press fit','Alloy',(.081,h,f),(.103,h,f),.021,24)
    else:
        parts.cylinder('Freewheel ratchet body','DarkMetal',(.078,h,f),(.091,h,f),.020,30)
        parts.cylinder('Sprocket locknut','Alloy',(.091,h,f),(.098,h,f),.014,15)
        parts.cylinder('Axle socket','Ink',(.098,h,f),(.101,h,f),.008,6)
    return radius


def chain_run(group, name, a, b):
    """One moving mesh per straight span. End links disappear behind the two circular shields."""
    run = Parts(group,name,a)
    dy,dz = b[1]-a[1],b[2]-a[2]
    length = hypot(dy,dz)
    dy,dz = dy/length,dz/length
    run.advance = (0,dy*PITCH,dz*PITCH)
    count = int(length/PITCH)-1
    gap = (length-(count+1)*PITCH)*.5
    for i in range(count):
        y,z = a[1]+dy*(i*PITCH+gap),a[2]+dz*(i*PITCH+gap)
        outline = [(y+s*dy-w*dz,z+s*dz+w*dy) for s,w in
                   ((-.001,0),(.0015,-.004),(.00635,-.0028),(.0112,-.004),
                    (.0137,0),(.0112,.004),(.00635,.0028),(.0015,.004))]
        for x in (CHAIN_X-.004,CHAIN_X+.004):
            run.plate('Roller chain link plate','Alloy',outline,'x',x-.0007,x+.0007)
        run.cylinder('Hardened roller','DarkMetal',(CHAIN_X-.0035,y,z),(CHAIN_X+.0035,y,z),.0038,8)
        run.cylinder('Riveted chain pin','Ink',(CHAIN_X-.0054,y,z),(CHAIN_X+.0054,y,z),.0019,7)
    return run


def drive_shield(frame, center, radius, start, sweep):
    _,h,f = center
    # Fixed backplate at the bearing cup / rear dropout, clear of the spinning sprocket.
    frame.turn('Chain shield support','DarkMetal',(.076,h,f),
               [(-.003,radius*.46),(-.003,radius+.010),(.004,radius+.010),(.004,radius+.007),
                (.001,radius+.007),(.001,radius*.46)],24,start*180/pi,sweep*180/pi)
    # Return flange over the wrapped teeth, with both tangents open.
    frame.turn('Wraparound chain deflector','DeepJade',(CHAIN_X,h,f),
               [(-.008,radius+.007),(-.008,radius+.010),(.013,radius+.010),(.013,radius+.007)],
               36,start*180/pi,sweep*180/pi)
    frame.turn('Sculpted chain guard outer housing','Ivory',(.100,h,f),
               [(-.004,radius-.012),(-.004,radius+.010),(.001,radius+.012),(.004,radius+.009),
                (.004,radius-.011),(.002,radius-.014)],56)
    frame.turn('Gold pinstripe in chain guard','Brass',(.104,h,f),
               [(-.001,radius+.006),(.001,radius+.006),(.001,radius+.008),(-.001,radius+.008)],56)


def make_drive(frame, crank, freewheel, left, right):
    big,small = sprocket(crank,DRIVE_TEETH,True),sprocket(freewheel,REAR_TEETH,False)
    # Exact external tangents, including the height difference between spindle and rear axle.
    dy,dz = CRANK[1]-REAR[1],CRANK[2]-REAR[2]
    separation = hypot(dy,dz)
    slope,alpha = atan2(dy,dz),asin((big-small)/separation)
    top,bottom = -slope-alpha,pi-slope+alpha
    span = sqrt(separation**2-(big-small)**2)
    links = (2*span+big*(pi+2*alpha)+small*(pi-2*alpha))/PITCH
    assert abs(links-116)<.05, 'Check centre spacing for the 116-link chain'
    def wrap(center,r,start,end):
        return [spindle(CHAIN_X,center,start+(end-start)*i/32,r) for i in range(33)]
    drive = wrap(CRANK,big,top,bottom)
    rear = wrap(REAR,small,bottom,top+2*pi)
    frame.tube('Roller chain foundation','DarkMetal',drive+rear,(.0027,.0026),8,closed=True)
    upper = chain_run(crank.group,'Chain upper',rear[-1],drive[0])
    lower = chain_run(crank.group,'Chain return',drive[-1],rear[0])
    drive_shield(frame,CRANK,big,top,bottom-top)
    drive_shield(frame,REAR,small,bottom,2*pi+top-bottom)

    # Slim enamel finger guard over the tension side, leaving the lower run and spider exposed.
    def guard(s,w):
        return (drive[0][1]-s*dy/separation+w*dz/separation,
                drive[0][2]-s*dz/separation-w*dy/separation)
    outline = [guard(s,w) for s,w in ((.018,.009),(.104,.001),(.210,-.009),(.219,-.019),
               (.210,-.050),(.193,-.061),(.086,-.062),(.053,-.049),(.052,-.027),(.026,-.014))]
    frame.plate('Enamel chain guard extension','Ivory',outline,'x',.096,.103,.002)
    frame.tube('Inlaid brass edge','Brass',[(.104,*p) for p in outline[:4]],.0016,7)
    frame.label('C2','DeepJade',(.104,*guard(.119,-.030)),.032,(1,0,0))
    for s in (.164,.178,.192):
        frame.box('Chain maintenance vent','Ink',(.104,*guard(s,-.034)),(.003,.018,.006),bevel=.001)
    # The chainline is outboard of the stays, inboard of the arms and shoes.
    _,h,f = CRANK
    crank.cylinder('Crank axle','DarkMetal',(-.119,h,f),(.119,h,f),.015,24)
    for side,pedal in ((-1,left),(1,right)):
        x,_,z = pedal.center
        arm_x = side*.117
        end = (arm_x,h,z)
        crank.tube('Short forged crank arm','Alloy',[(side*.115,h,f),(arm_x,h,f+side*.035),end],
                   [(.009,.020),(.008,.013),(.008,.014)],14)
        for p,r in ((f,.020),(z,.014)):
            crank.cylinder('Forged crank eye','Alloy',(side*.107,h,p),(side*.126,h,p),r,20)
            crank.cylinder('Crank eye trim','DeepJade',(side*.126,h,p),(side*.128,h,p),r*.72,16)
            crank.cylinder('Crank hex socket','DarkMetal',(side*.128,h,p),(side*.129,h,p),r*.40,6)
        crank.cylinder('Pedal spindle','DarkMetal',end,(x+side*.057,h,z),.0075,14)
        for edge in (-1,1):
            pedal.box('Open cast platform side rail','Rubber',(x+edge*.057,h,z),(.016,.020,.115),bevel=.004)
            pedal.box('Pedal side prism socket','Ink',(x,h,z+edge*.051),(.119,.020,.017),bevel=.004)
            pedal.box('Amber pedal reflector','Amber',(x,h,z+edge*.060),(.093,.012,.005),bevel=.002)
            pedal.box('Foot support rib','DarkMetal',(x+edge*.022,h,z),(.012,.016,.102),bevel=.003)
        pedal.box('Pedal bearing housing','DarkMetal',(x,h,z),(.123,.020,.023),bevel=.005)
        for u in (-.055,-.022,.022,.055):
            for v in (-.050,0,.050):
                pedal.box('Positive-grip pedal cleat','Tread',(x+u,h+.011,z+v),(.012,.004,.008),bevel=.0015,segments=1)
    return upper,lower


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


def rig_bicycle(steer, crank, left, right, bars, freewheel, upper, lower):
    """Editable Blender controls. The game drives the same pivots directly, without animation clips."""
    def drive(obj, path, axis, source, control, expression):
        d = obj.driver_add(path,axis).driver
        var = d.variables.new()
        var.name = 'angle'
        var.type = 'SINGLE_PROP'
        var.targets[0].id = source
        var.targets[0].data_path = f'["{control}"]'
        d.expression = expression

    crank.pivot['Pedal degrees'] = 0.0
    crank.pivot.id_properties_ui('Pedal degrees').update(soft_min=0.0,soft_max=360.0)
    for obj,ratio in ((crank,1),(left,-1),(right,-1),(freewheel,DRIVE_TEETH/REAR_TEETH)):
        drive(obj.pivot,'rotation_euler',0,crank.pivot,'Pedal degrees',f'radians(angle)*{ratio}')
    for run in (upper,lower):
        for k,step in enumerate(xyz(run.advance)):
            if abs(step)>1e-7:
                drive(run.pivot,'location',k,crank.pivot,'Pedal degrees',
                      f'{run.pivot.location[k]} + ((angle*{DRIVE_TEETH}/360)%1)*{step}')
    steer.pivot['Fork degrees'] = 0.0
    steer.pivot.id_properties_ui('Fork degrees').update(min=-37.0,max=37.0)
    axis = xyz(relative(HEAD,HEAD_BASE)).normalized()
    for part,ratio in ((steer,1),(bars,BAR_RATIO-1)):
        part.pivot.rotation_mode = 'AXIS_ANGLE'
        part.pivot.rotation_axis_angle = (0,*axis)
        drive(part.pivot,'rotation_axis_angle',0,steer.pivot,'Fork degrees',f'-radians(angle)*{ratio}')


def write_bicycle(parts):
    frame, steer, front, rear, crank, left, right, *extra = parts
    nodes = [('BicycleAssembly',None,(0,0,0),None),
        ('Frame','BicycleAssembly',(0,0,0),frame), ('SeatAnchor','BicycleAssembly',SEAT,None),
        ('SteeringHead','BicycleAssembly',HEAD,steer), ('FrontWheel','SteeringHead',relative(FRONT,HEAD),front),
        ('RearWheel','BicycleAssembly',REAR,rear), ('Crank','BicycleAssembly',CRANK,crank),
        ('LeftPedal','Crank',LEFT,left), ('RightPedal','Crank',RIGHT,right)]
    if FROG:
        bars, freewheel, upper, lower = extra
        nodes += [('Handlebar','SteeringHead',(0,0,0),bars),('Freewheel','BicycleAssembly',REAR,freewheel)]
        for name,run in (('ChainUpper',upper),('ChainReturn',lower)):
            nodes += [(name,'BicycleAssembly',run.center,run),(name+'Pitch',name,run.advance,None)]
    for name,side in (('LeftGrip',-1),('RightGrip',1)):
        nodes.append((name,'Handlebar' if FROG else 'SteeringHead',relative(grip_center(side),HEAD),None))
    export_model('CampusBicycle',nodes)
