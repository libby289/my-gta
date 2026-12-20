"""Swept inlet ramps, nacelles, segmented hot ends, stores fairings and landing gear."""
from surfaces import *
from airframe import foil, WING, skin, number

# Duct section: forward station, lateral offset, vertical offset, a, b, exponent, rake.
COWL=[(-2.925,.519,.069,.375,.375,1.,0),(-2.807,.52,.069,.405,.395,.99,0),
      (-2.52,.526,.063,.423,.398,.966,0),(-2.13,.543,.048,.443,.395,.91,0),
      (-1.5,.57,.03,.465,.383,.84,0),(-.85,.603,.007,.464,.351,.79,0),
      (-.32,.643,-.02,.431,.322,.72,0),(.08,.685,-.048,.386,.286,.6,.045),
      (.51,.729,-.082,.317,.233,.47,.32),(.89,.747,-.1,.284,.21,.403,.69),
      (1.027,.752,-.102,.274,.207,.398,.835),(1.123,.752,-.102,.272,.207,.395,.96),
      (1.149,.752,-.102,.268,.205,.395,1)]

def signed(a,n): return (1 if a>=0 else -1)*abs(a)**n if abs(a)>1e-9 else 0.

def duct(s,section,t,lift=0):
    y,x,z,w,h,e,r=section
    a,b=signed(cos(t),e),signed(sin(t),e)
    offset=(w+lift)*a+(1-e)*.103*b
    return V((s*(x+offset),y+r*(.096*b-.564*offset),z+(h+lift)*b))

def nacelles():
    m=Mesh('TwinDucts'); throat=Mesh('InletRamps'); d=Mesh('NacelleHardware')
    for s,lr in SIDES:
        ys=samples([c[0] for c in COWL],lin(-2.83,1.015,17),[-2.762,-2.673,-2.638,-2.461,-2.443,-.238,.408])
        ys=[y for y in ys if abs(y-1.027)>.0001 or y==1.027]
        weld={}; tc=lin(0,tau,40)
        def slot(i,j):
            y=ys[i]
            if y< -2.762:return S
            if y< -2.673:return D
            if y< -2.638:return S
            if -2.461<=y< -2.443:return D
            if y>=1.027:return S
            if y>=.89:return D
            return P if j<=10 else S
        for start,top in [(0,True),(20,False)]:
            def paint(i,j):
                if 1.027<=ys[i] or ys[i]<-2.638 or .89<=ys[i] or -2.461<=ys[i]<-2.443:return slot(i,j)
                if top:return P
                return D if j==17 else P if j>17 else S
            rows=[[duct(s,(y,*curve(COWL,y)),t) for t in tc[start:start+21]] for y in ys]
            m.sheet(rows,paint,Z if top else -Z,'metric',weld=weld)
        # Fold the lip back on itself and reduce section into a dark intake, with no front cap.
        inner=[COWL[-1],(1.165,.753,-.102,.261,.197,.396,1), (1.167,.753,-.102,.247,.181,.402,1),
               (1.147,.753,-.102,.231,.169,.411,.98),(1.005,.752,-.103,.218,.158,.464,.79),
               (.767,.745,-.095,.198,.143,.54,.45),(.392,.721,-.075,.155,.130,.84,.05)]
        throat.sheet([[duct(s,row,t) for t in tc] for row in inner],lambda i,j:[S,S,D,D,T,T][i],s<0)
        throat.poly([duct(s,inner[-1],t) for t in tc[:-1]],T,Y)
        for q in (-1,1):
            # Two thin vertical splitter vanes, following the sweep of the lip.
            x=.748+q*.086; f=1.099-q*.056
            throat.sheet([[(s*(x+off),f+k+.075*t,-.102+.17*t) for off,k in [(-.010,-.165),(-.006,0),(.006,0),(.010,-.165)]] for t in (-1,1)],
                         lambda i,j: S if j==1 else D,Y,smooth=False)
        for i in range(5):
            z=-.191+.045*i
            throat.rod((s*.556,.63,z),(s*.915,.63,z),.006,D,6,caps=False)
        # Transverse panel joints are conformal rather than through-body primitives.
        for y in (-2.38,-1.85,-1.332,-.787,-.354,.295,.765):
            for a,b in [(-1.88,.55),(.55,2.13)]:
                tmid=(a+b)/2
                d.sheet([[duct(s,(f,*curve(COWL,f)),t,.0024) for t in lin(a,b,18)] for f in (y-.004,y+.004)],D,(s*cos(tmid),0,sin(tmid)))
        def surf(y,t,l=.004):return duct(s,(y,*curve(COWL,y)),t,l)
        for a,b in [(-2.371,-1.863),(-1.289,-.87),(-.723,-.41),(-.305,.22)]:
            for t in (-.43, -.16):
                d.sheet([[surf(f,k) for k in (t-.013,t+.013)] for f in lin(a,b,8)],D,s*X)
        for k in range(9):
            y=.311+k*.054
            d.sheet([[surf(f,t,.006) for t in lin(-.427,.014,6)] for f in [y,y+.033]],D,X*s)
            d.sheet([[surf(f,t,.008) for t in lin(-.422,.0,6)] for f in [y,y+.007]],S,X*s)
        for k in range(6):
            y=-2.604+k*.068
            d.sheet([[surf(f,t,.004) for t in lin(1.304,1.774,8)] for f in [y,y+.035]],D,Z)
        for y in (-2.577,-2.434,-1.801,-1.304,-.403,.29,.806):
            for t in (-1.088,-.6,-.05,.224,.982,1.578):
                p=surf(y,t,.0035); n=V((s*cos(t),0,sin(t)))
                d.rod(p,p+n*.0025,.008,D,6)
        # Small amber intake chevron and two wide dark detents.
        for k in range(3):
            y=.806+.042*k
            d.strip([surf(y+.015*t,.32*t-.208,.006) for t in lin(-1,1,5)],.017,A if k==0 else D,s*X)
        # Lower wing station: canoe fairing, chamfered shoe and keyed release sockets.
        x=s*1.369
        prof=[(-1.19,.012,.045),(-1.06,.053,-.056),(-.888,.061,-.135),(-.188,.051,-.135),(.096,.028,-.03),(.159,.006,.066)]
        for q in (-1,1):
            d.sheet([[(x+q*w*.43,y,z),(x+q*w,y,z+.04),(x+q*w,y,.134)] for y,w,z in prof],lambda i,j:D if j==0 else S,q*X)
        d.sheet([[(x+q*w*.43,y,z) for q in (-1,1)] for y,w,z in prof],D,-Z)
        d.block((x,-.533,-.142),(.116,.709,.044),D,.008)
        for y in (-.287,-.762):
            d.block((x,y,-.17),(.148,.109,.033),S,.006)
            d.rod((x,y,-.183),(x,y,-.205),.027,D,10)


def engines():
    m=Mesh('TwinIris'); f=Mesh('HotSection')
    for s,lr in SIDES:
        center=V((s*.519,-2.92,.069))
        def p(y,r,t):return center+V((r*cos(t),-y,r*sin(t)))
        def ring(profile,mat,n=40,reverse=True):
            m.sheet([[p(y,r,t) for t in lin(0,tau,n)] for y,r in profile],mat,reverse)
        ring([(-.018,.375),(.035,.376),(.047,.383),(.125,.383),(.143,.367),(.19,.362),(.259,.366),
              (.32,.354),(.342,.354),(.373,.341),(.562,.301),(.725,.287),(.750,.285),(.75,.257),
              (.683,.253),(.514,.246),(.365,.24),(.318,.221),(.29,.211)],
              lambda i,j:[D,D,S,D,D,S,D,S,D,D,T,D,S,T,D,T,S,D][i])
        # Indexed heat shield panels. Alternate bright rims and carbon overlap strips.
        for i in range(18):
            a=i*tau/18
            def plate(y,r,lo,hi,offset=0):return [p(y,r,a+(t+offset)*tau/18) for t in (lo,(lo+hi)/2,hi)]
            normal=(cos(a+.17),0,sin(a+.17))
            m.sheet([plate(.148,.368,.055,.96),plate(.193,.377,.057,.96),plate(.305,.362,.116,.896),plate(.326,.359,.165,.847)],
                    lambda k,j:[S,D,S][k],normal,smooth=False)
            rows=[plate(.359,.351,.014,.973),plate(.408,.351,.038,.948),plate(.672,.31,.075,.916),
                  [p(.734+.034*(k==1),.296,a+(t+.072)*tau/18) for k,t in enumerate((.059,.454,.859))],
                  [p(.733+.034*(k==1),.270,a+(t+.072)*tau/18) for k,t in enumerate((.059,.454,.859))]]
            m.sheet(rows,lambda k,j: D if k in (1,2) else S,normal,smooth=False)
            m.sheet([plate(.419,.352,.036,.126),plate(.665,.313,.079,.169),plate(.726,.299,.126,.216)],S,normal,smooth=False)
            m.sheet([plate(.42,.243,.08,.86),plate(.576,.247,.08,.86),plate(.691,.255,.189,.75)],D,-V(normal),smooth=False)
            v=p(.237,.376,a+.172)
            m.rod(v,v+V(normal)*.004,.0105,S,7)
        # Deep radial turbine, separated annuli and individual pilot-light segments.
        f.rod(p(.23,0,0),p(.286,0,0),.224,T,32)
        f.lathe(center,-Y,[(.285,.093),(.315,.104),(.342,.086),(.395,.028)],lambda i,j:[D,S,D][i],24,True)
        for i in range(24):
            a=tau*i/24
            f.poly([p(y,r,a+t) for y,r,t in [(.299,.082,0),(.304,.189,.241),(.302,.201,.36),(.311,.101,.16)]],D,-Y)
            f.sheet([[p(.314,r,t) for t in (a+.014,a+.128,a+.248)] for r in (.185,.196)],A,-Y)
            # Ceramic flame-holder blocks, set behind the toothed exit rim.
            f.sheet([[p(y,r,t) for t in (a+.017,a+.13,a+.244)] for y,r in ((.45,.242),(.477,.229),(.493,.234))],
                    lambda j,k:S if j==0 else D,(-cos(a+.13),0,-sin(a+.13)),smooth=False)
            f.sheet([[p(y,r,t) for t in (a+.029,a+.121,a+.231)] for y,r in ((.495,.233),(.508,.234))],A,(-cos(a+.13),0,-sin(a+.13)))
            if i%3==0: f.sheet([[p(.35,r,t) for t in (a+.012,a+.119,a+.241)] for r in (.222,.229)],C,-Y)


def undercarriage():
    g=Mesh('LandingTrucks',gear=True); doors=Mesh('BayDoors',gear=True); belly=Mesh('KeelPanels')
    def wheel(pos,r,w,sgn):
        p=V(pos); w*=.5
        # Section includes sidewall beads, two rain grooves and a double-flanged hub.
        profile=[(-1,.55),(-1,.704),(-.91,.87),(-.681,.966),(-.506,1),(-.279,1),(-.244,.957),(-.185,1),(.185,1),(.244,.957),(.279,1),(.506,1),(.681,.966),(.91,.87),(1,.704),(1,.55)]
        g.lathe(p,X,[(a*w,b*r) for a,b in profile],T,24)
        g.lathe(p,X,[(-1.035*w,.483*r),(-w,.61*r),(-.96*w,.645*r),(.96*w,.645*r),(w,.61*r),(1.035*w,.483*r)],S,20,True)
        ax=X*sgn
        g.lathe(p,ax,[(1.038*w,.493*r),(1.087*w,.471*r),(1.09*w,.259*r),(1.16*w,.215*r)],lambda i,j:[D,D,S][i],20,True)
        for i in range(8):
            off=circle(Y,Z,tau*i/8)*r*.36
            g.rod(p+off+ax*1.085*w,p+off+ax*1.145*w,r*.054,S,6)
    for s,_ in SIDES:
        p=V((s*.962,-.795,-.514)); wheel(p,.156,.114,s)
        base=V((s*.622,-.473,-.214)); hub=p-X*s*.09
        mid=lerp(base,hub,.55)
        g.rod(p,hub,.043,S,12);g.rod(hub,base,.032,S,12)
        g.rod(base,mid,.052,D,12);g.rod(mid,lerp(base,hub,.675),.044,S,12)
        g.rod(lerp(base,hub,.824),hub,.046,D,12)
        g.rod((s*.673,-1.19,-.201),lerp(base,hub,.808),.022,S,9)
        g.rod((s*.421,-.639,-.235),mid,.018,S,9)
        pivot=mid+V((0,.082,-.072)); g.rod(pivot,hub,.014,D,7);g.rod(pivot,mid,.015,S,7)
        g.rod(pivot-X*.034,pivot+X*.034,.019,S,9)
        # Navy interior, folded silver door and a thin exposed amber latch.
        rot=Matrix.Rotation(-s*.51,3,'Y')
        doors.block((s*.718,-.78,-.377),(.028,.497,.242),S,.008,rot)
        doors.block((s*.734,-.78,-.365),(.021,.425,.173),D,.006,rot)
        doors.block((s*.748,-.698,-.399),(.02,.067,.023),A,.003,rot)
        # Fixed flush inspection plates stay with the keel when the landing trucks are hidden.
        for t in (.51,.81):
            belly.strip([skin(s,y,t,-1,.005) for y in lin(-1.41,.29,21)],.009,D,-Z)
        for y in (-1.41,-1.014,-.24,.29,.34,.86,1.23,1.637,2.21):
            belly.strip([skin(s,y,t,-1,.005) for t in lin(0,.974,12)],.009,D,-Z)
        wheel((s*.058,1.892,-.56),.11,.071,s)
        # Recessed wheel-door badge, scissor linkage and brake line.
        pivot=V((s*.129,1.872,-.312)); fold=Matrix.Rotation(-s*.24,3,'Y')
        doors.block(pivot,(.018,.455,.163),S,.005,fold)
        def panel(y,z,offset=.0): return pivot+fold@V((s*(.0095+offset),y,z))
        doors.poly([panel(-.205,-.065),panel(.164,-.065),panel(.207,-.006),panel(.207,.056),panel(-.205,.056)],D,s*X)
        doors.poly([panel(-.196,-.054,.001),panel(.148,-.054,.001),panel(.195,-.004,.001),panel(.195,.046,.001),panel(-.196,.046,.001)],S,s*X)
        number(doors,panel,s*X,.107,-.045,.081,D,s)
        for j in range(4):
            doors.strip([panel(-.162+j*.037,-.028,.003),panel(-.13+j*.037,.021,.003)],.017,D,s*X)
        g.tube([(s*.077,1.861,-.556),(s*.079,1.806,-.511),(s*.032,1.765,-.421),(s*.05,1.735,-.294),(s*.058,1.702,-.184)],.0065,T,6)
        g.tube([(s*.99,-.75,-.51),(s*.948,-.679,-.456),(s*.836,-.64,-.404),
                (s*.803,-.58,-.331),(s*.747,-.543,-.205)],.008,T,6)
        # Flush angular keel inserts and vent slots.
        for k in range(5):
            y=.498+.073*k
            belly.sheet([[skin(s,f,t,-1,.005) for t in (.129,.293,.419)] for f in (y,y+.038)],D,-Z)
        for k in range(3):
            y=-.698+k*.15
            belly.sheet([[skin(s,f,t,-1,.0035) for t in (.199,.304,.371)] for f in (y,y+.047)],D,-Z)
        belly.strip([skin(s,y,.423,-1,.004) for y in lin(.316,1.218,15)],.015,P,-Z)
        for y in (1.075,1.375,1.556,2.278,2.614):
            v=skin(s,y,.429,-1,.004)
            belly.rod(v,v-Z*.003,.011,D,8)

    g.rod((0,1.892,-.56),(0,1.892,-.454),.026,D,10)
    g.rod((0,1.892,-.46),(0,1.743,-.15),.03,S,12)
    g.rod((0,1.848,-.378),(0,1.733,-.123),.045,D,12)
    g.rod((0,1.854,-.412),(0,2.191,-.14),.018,S,9)
    g.rod((-.062,1.892,-.56),(.062,1.892,-.56),.026,S,10)
    g.lathe((0,1.858,-.347),Y,[(0,.054),(.034,.059),(.049,.053),(.051,.045)],S,14,True)
    g.rod((0,1.909,-.347),(0,1.915,-.347),.043,C,14)

