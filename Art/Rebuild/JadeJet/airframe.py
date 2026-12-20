"""JX-27 Swift / 翡燕. Original blended lifting body, cranked wings and canted empennage."""
from surfaces import *
from math import asin

# Axial station, half beam, chine waterline, crown, keel. Empty space is left under
# the canopy instead of burying the cockpit under a closed hull or a glass sphere.
HULL=[(-3.66,.021,.116,.137,.100),(-3.50,.106,.119,.188,.049),(-3.14,.176,.12,.243,-.033),
 (-2.78,.324,.112,.281,-.115),(-2.46,.46,.105,.331,-.171),(-2.04,.517,.096,.377,-.224),
 (-1.31,.555,.073,.462,-.283),(-.62,.565,.063,.509,-.306),(-.18,.548,.064,.526,-.309),
 (.35,.516,.078,.509,-.306),(1.07,.464,.096,.467,-.284),(1.65,.431,.095,.425,-.242),
 (2.12,.393,.072,.358,-.183),(2.50,.348,.044,.292,-.142),(2.82,.30,.019,.233,-.125),
 (3.19,.229,-.003,.159,-.108),(3.54,.141,-.023,.079,-.085),(3.785,.057,-.039,.002,-.066),
 (3.872,.019,-.044,-.029,-.054),(3.9,.004,-.046,-.043,-.049)]
# hood station, edge half-width and crest height
HOOD=[(.055,.036,.535),(.115,.132,.598),(.26,.262,.717),(.48,.347,.82),(.74,.39,.888),
       (.99,.400,.906),(1.20,.398,.894),(1.47,.378,.849),(1.76,.332,.728),(1.98,.261,.58),
       (2.17,.164,.441),(2.30,.064,.351),(2.335,.022,.33)]
HA,HB=HOOD[0][0],HOOD[-1][0]
BOW=1.54
YS=samples([a[0] for a in HULL],[a[0] for a in HOOD],lin(-3.5,3.76,38),lin(1.825,2.59,10),[2.735,2.753,2.776,2.802,3.823, BOW])

def skin(s,y,t,up=1,lift=0):
    w,h,a,b=curve(HULL,y); k=a-h if up>0 else b-h
    return V((s*(w+lift)*sin(t),y,h+(k+up*lift)*max(0,cos(t))**1.15))

def rimangle(y): return asin(curve(HOOD,y)[0]/curve(HULL,y)[0]) if HA<=y<=HB else 0

def cover(y,t,lift=0):
    w,peak=curve(HOOD,y); z=skin(1,y,rimangle(y)).z
    return V(((w+lift)*sin(t),y,z+(peak-z+lift)*max(0,cos(t))**.96))

def body():
    m=Mesh('Monocoque'); d=Mesh('ServicePanels'); frame=Mesh('CanopyFrame'); glass=Mesh('CanopyGlass')
    pit=Mesh('CockpitTub'); weld={}
    for s,_ in SIDES:
        for side in (1,-1):
            def paint(i,j):
                f=YS[i]
                if f>=3.823 or 2.735<=f<2.753: return D
                if 2.753<=f<2.776:return P
                if f>=2.776:return S
                if f< -3.50:return D
                if side<0: return S if j<=10 else D if j==11 else P
                if j==12 and -2.78<f<2.35:return S
                if j==13 and 1.25<f<2.355:return D
                return P
            rows=[[skin(s,y,t,side) for t in lin(rimangle(y) if side>0 else 0,HALF,15)] for y in YS]
            m.sheet(rows,paint,(s*.72,0,side),'outside',weld=weld)
        # Flush nose access panels with double seal and a conformal light-catching pinstripe.
        for y in (2.184,2.355,2.708,3.48,-3.23,-2.12,-1.52,-.98,-.46,-.15):
            for up in (-1,1):
                if y>3 and up==-1: continue
                d.sheet([[skin(s,f,t,up,.0017) for t in lin(rimangle(f) if up==1 else 0, HALF,14)] for f in (y-.003,y+.003)],D,(s,0,up))
        for a,b in [(1.825,2.139),(2.395,2.656)]:
            for z in (.19,.61):
                for y in (a+.018,b-.018):
                    t=1.60+z
                    p=skin(s,y,pi-t,-1,.002)
                    d.rod(p,p+V((s,0,-z))*.0018,.009,D,8,caps=True)
        # Spine service panels and dorsal aerials.
        def dorsal(y,x,lift=.003): return skin(s,y,asin(x/curve(HULL,y)[0]),1,lift)
        for a,b,w in [(-2.09,-1.54,.194),(-1.46,-1.03,.246),(-.935,-.49,.184)]:
            path=[(0,a),(w-.035,a),(w,a+.052),(w,b-.052),(w-.035,b),(0,b)]
            d.strip([dorsal(y,x) for x,y in path],.009,D,Z,.001)
        for i in range(7):
            y=-1.423+i*.053
            d.sheet([[dorsal(f,x,.005) for x in [.065,.114,.182]] for f in [y,y+.026]],D,Z)
            d.strip([dorsal(y+.025,x,.01) for x in [.065,.114,.182]],.009,S,Z)
        # Shoulder break line under the windscreen, continuing into a tapered silver slash.
        ys=lin(.25,2.732,32)
        for j,(a,b,mat) in enumerate([(0,.026,D),(.029,.096,S),(.106,.121,D)]):
            def slash(y,t):
                k=.13+.87*sin(pi*(y-.248)/2.49)**.76
                return skin(s,y,1.38-.11*cos(y*2.1)+t*k,1,.003)
            d.sheet([[slash(y,a),slash(y,b)] for y in ys],mat,X*s)
    for y,n in [(YS[0],-Y),(YS[-1],Y)]:
        contour=[skin(1,y,t) for t in lin(0,HALF,15)][:-1]+[skin(1,y,t,-1) for t in lin(HALF,0,15)][:-1]
        m.poly(contour+[skin(-1,y,t,-1) for t in lin(0,HALF,15)][:-1]+[skin(-1,y,t) for t in lin(HALF,0,15)][:-1],D,n)
    # Glass and aluminum rails have a common station list. The bow is far ahead of the pilot.
    ys=[y for y in YS if HA<=y<=HB]; angles=lin(-HALF,HALF,32)
    glass.sheet([[cover(y,t) for t in angles] for y in ys],G,Z)
    for s,_ in SIDES:
        sill=[cover(y,s*HALF) for y in ys]
        frame.tube(sill,.024,D,10,True)
        frame.tube([p+V((s*.017,0,.006)) for p in sill],.011,S,7)
        for y in lin(.524,1.983,12):
            p=cover(y,s*HALF); frame.rod(p+V((s*.022,0,.009)),p+V((s*.029,0,.009)),.0058,D,7)
        # Recessed coamings, no opaque polygons in the eyeline.
        pit.sheet([[p,p+V((-s*.025,0,-.044)),V((p.x*.78,p.y,.004))] for p in sill],D,-s*X)
        pit.sheet([[V((p.x*.78,p.y,.004)),V((0,p.y,.004))] for p in sill],T,Z)
    for y,wd in [(HA+.029,.032),(BOW,.027),(HB-.026,.027)]:
        for start,end,mat in [(-wd,-wd*.6,S),(-wd*.6,wd*.73,D),(wd*.73,wd,S)]:
            frame.sheet([[cover(f,t,.007) for t in angles] for f in (y+start,y+end)],mat,Z)
        frame.tube([cover(y,t,-.005) for t in angles],.015,D,7)
    for y,n in [(HA,-Y),(HB,Y)]:
        frame.poly([cover(y,t) for t in angles],D,n)
    # Dorsal blade antenna and aft dielectric teardrop.
    for y0,l,h in [(-.52,.241,.143),(-2.24,.207,.089)]:
        z=curve(HULL,y0)[2]
        for s,_ in SIDES:
            d.poly([(s*.009,y0-l,z-.026),(s*.009,y0,z-.026),(s*.004,y0-l*.54,z+h),(s*.004,y0-l*.86,z+h)],S,s*X)
        for off,k,normal in [(1,.86,-Y),(0,.54,Y)]:
            d.poly([(-.009,y0-l*off,z-.026),(.009,y0-l*off,z-.026),(.004,y0-l*k,z+h),(-.004,y0-l*k,z+h)],D,normal)
        d.rod((0,y0-l*.86,z+h),(0,y0-l*.54,z+h),.007,D,7)
    return d

# Planform table: span station, leading/trailing coordinates, incidence datum, half thickness.
WING=[(.28,2.62,-2.92,.143,.152),(.377,2.374,-2.913,.151,.154),(.505,2.151,-2.89,.171,.153),(.69,1.901,-2.77,.182,.142),
 (.864,1.595,-2.67,.189,.119),(1.014,1.283,-2.31,.182,.107),(1.158,.888,-2.045,.169,.094),
 (1.295,.665,-1.962,.151,.083),(1.832,.087,-1.786,.124,.063),(2.442,-.573,-1.587,.111,.044),
 (2.608,-.746,-1.49,.111,.031),(2.65,-.804,-1.421,.112,.018)]
TAIL=[(.618,-1.71,-3.519,.044,.072),(.93,-2.098,-3.655,.03,.068),
 (1.21,-2.37,-3.753,.014,.055),(1.79,-2.977,-3.89,-.032,.026),(1.838,-3.055,-3.824,-.035,.015)]
FIN=[(.267,-1.182,-3.045,.643,.078),(.412,-1.531,-3.104,.687,.078),(.55,-1.854,-3.162,.738,.069),
      (1.268,-2.607,-3.452,1.035,.035),(1.41,-2.777,-3.505,1.095,.028),(1.435,-2.832,-3.46,1.105,.015)]
FOIL=[(0,0),(.008,.32),(.026,.57),(.075,.78),(.17,.933),(.283,1),(.4,.965),(.575,.775),(.73,.529),(.952,.156),(1,.067)]

def foil(profile,s,x,r,up=1,lift=0):
    lead,trail,base,half=curve(profile,x,True)
    y=mix(lead,trail,r); depth=half*curve(FOIL,r)[0]
    if profile is WING:
        # The forward glove thins to a knife edge, then flows down into the nose chine.
        # Trim the buried root to keep it completely out of the pilot tub.
        def smooth(a,b):
            k=clamp((y-a)/(b-a)); return k*k*(3-2*k)
        glove=smooth(-.10,1.54)
        depth*=1.-glove*(.62+.24*clamp(.94-x))
        base-=glove*(.017+.081*smooth(1.46,2.645))
        if HA<y<HB and x<.425:
            x+=max(0,curve(HOOD,y)[0]-.293)*clamp((.425-x)/.145)
    z=base+up*(depth+lift)
    if profile is FIN: return V((s*z,y,x))
    return V((s*x,y,z+.014*sin(pi*r)-.014*r))

def plan(profile,s,x,y,up=1,lift=0):
    a,b,_,_=curve(profile,x,True)
    return foil(profile,s,x,(y-a)/(b-a),up,lift)

def symbol(m,p,n,x0,y0,r,mat,back):
    """Divided kingfisher: hollow kite, swept feathers and forked tail."""
    def design(coords,slot,z):
        m.poly([p(x0+x*r,y0+y*r,z) for x,y in coords],slot,n)
    for k in (-1,1):
        design([(k*x,y) for x,y in [(0,.99),(.37,.10),(.29,-.36),(.158,.066)]],mat,.006)
        design([(k*x,y) for x,y in [(.96,.395),(.54,-.328),(.186,-.785),(.40,-.035)]],mat,.006)
    design([(0,.376),(.125,.013),(0,-.65),(-.125,.013)],back,.007)

# Numerals are geometry, not an extra decal texture or a dependency on installed fonts.
GLYPHS={'2':[[(0,1),(.62,1),(.62,.84),(0,.84)],[(.46,.84),(.62,.84),(.62,.453),(.46,.453)],
            [(.0,.583),(.52,.583),(.49,.422),(0,.422)],[(0,.45),(.16,.45),(.16,.135),(0,.135)],[(0,.16),(.62,.16),(.62,0),(0,0)]],
        '7':[[(0,1),(.62,1),(.62,.84),(0,.84)],[(.44,.84),(.62,.84),(.23,0),(.03,0)]]}

def number(m,p,n,x,y,h,mat,sign=1):
    for j,char in enumerate('27'):
        for outline in GLYPHS[char]:
            m.poly([p(x+sign*(a+j*.78+.145*b-.76)*h,y+b*h,.007) for a,b in outline],mat,n)

def wings():
    m=Mesh('CrankedWings'); detail=Mesh('WingInlays'); fin=Mesh('RakedFins'); lights=Mesh('FormationLamps')
    for s,lr in SIDES:
        tail=Mesh('Elevator'+lr,(s*.879,-2.645,.027))
        for profile,obj in [(WING,m),(TAIL,tail),(FIN,fin)]:
            wing=profile is WING; vertical=profile is FIN
            lo=profile[0][0]; hi=profile[-1][0]
            xs=samples([p[0] for p in profile],lin(lo,hi,16 if wing else 10),
                       [1.22,1.269,1.356,1.535,2.096,2.295,2.359,2.58] if wing else [1.239,1.327,1.36] if vertical else [1.42,1.555,1.601])
            rs=samples([p[0] for p in FOIL],[.044,.048,.088,.29,.315,.47,.653,.657,.72,.738,.748,.86,.946,.964,.989])
            weld={}
            def slot(i,j):
                x=xs[i]; r=rs[j]
                if wing and x<1.158 and r<.044: return S if r<.026 else D
                if r<.044: return S
                if r<.048: return D
                if vertical and x>=1.327: return S if x<1.36 else D
                if r>=.964: return S if r<.989 else D
                if .738<=r<.748 or .653<=r<.657 and wing:return D
                if r>=.748 and not vertical and x>1.356 and x<1.535:return S
                if wing and x>=2.58:return D
                if wing and x>=2.295 and x<2.359:return S
                if not vertical and not wing and 1.42<=x<1.555:return S
                if vertical and 1.239<=x<1.268:return S
                return P
            # Projection keeps both wing surfaces and both sides of each fin at the same texel pitch.
            for up in (-1,1):
                normal=X*(up*s) if vertical else Z*up
                rows=[[foil(profile,s,x,r,up) for r in rs] for x in xs]
                mode=(lambda v:(v.y,v.z)) if vertical else (lambda v:(v.y,abs(v.x)))
                obj.sheet(rows,slot,normal,mode,weld=weld)
            obj.sheet([[foil(profile,s,x,1,u) for u in (-1,1)] for x in xs],D,-Y,smooth=False)
            for x,norm in [(lo,-Z if vertical else -s*X),(hi,Z if vertical else s*X)]:
                obj.poly([foil(profile,s,x,r,1) for r in rs]+[foil(profile,s,x,r,-1) for r in rs[:0:-1]],D,norm)
        # Staggered access bays, restrained split lines and flap actuators.
        def wp(x,y,z=.003):return plan(WING,s,x,y,1,z)
        for x in (1.368,1.811,2.265,2.524):
            rr=lin(.745,.967,6) if x==2.265 else lin(.056,.967,19)
            detail.strip([foil(WING,s,x,r,1,.0031) for r in rr],.007,D,Z)
            for r in (.764,.829):
                a=foil(WING,s,x,r,-1);detail.rod(a,a-Z*.043,.026,S,8)
            v=foil(WING,s,x,.738,-1)
            detail.lathe(v-Y*.255-Z*.019,Y,[(0,.007),(.128,.026),(.29,.031),(.375,.008)],D,8,True)
        for x in (1.571,1.692):
            path=[wp(x+.048*cos(a),-.81+.086*sin(a)) for a in lin(0,tau,18)]
            detail.strip(path,.007,D,Z,.001)
        for start,end,mat in [(.084,.105,D),(.105,.18,S),(.18,.198,D)]:
            q=lin(1.17,2.575,22)
            detail.sheet([[foil(WING,s,x,.075+(r-.075)*clamp((x-1.143)*1.6),1,.0027) for r in (start,end)] for x in q],mat,Z)
        # The crests are used as blank decals on a low-curvature part of each airfoil.
        symbol(detail,wp,Z,2.058,-.942,.228,S,D)
        # Matched tapered scallops run along the body-wing join. An inboard dash and
        # two narrow silver traces read well at game camera distances.
        for lo,hi,mat in [(0,.045,D),(.05,.66,S),(.69,.82,P),(.84,1,D)]:
            def scallop(y,r):
                k=(y+1.447)/2.344
                x=.752+(.385-.112*k)*sin(k*pi*.902)+.143*(1-k)
                return wp(x+.112*r*(.068+sin(pi*k)),y,.0054)
            detail.sheet([[scallop(y,v) for v in (lo,hi)] for y in lin(-1.447,.897,31)],mat,Z)
        for j in range(4):
            y=-.12+j*.063
            detail.strip([wp(x,y-(x-1.314)*.36,.005) for x in lin(1.302,1.48,6)],.024,D,Z)
        for x in (1.338,1.677,2.401):
            for i in range(3):
                r=.594+.021*i
                detail.strip([foil(WING,s,t,r,1,.005) for t in lin(x,x+(.081 if i==0 else .057),3)],.007,S,Z)
        for a,b,c in [(1.325,1.507,.493),(1.872,1.985,.597),(1.349,1.759,.547)]:
            detail.strip([foil(WING,s,t,c,1,.003) for t in lin(a,b,9)],.007,D,Z)
        # Double-line maintenance stencil follows the trailing edge.
        for x in (1.448,1.94,2.343):
            for t in (.772,.8):
                detail.strip([foil(WING,s,u,t,1,.004) for u in lin(x,x+.069,3)],.008,D,Z)

        for x in (1.41,1.81,2.264):
            for r in (.197,.629,.793,.902):
                v=foil(WING,s,x+.02,r,1,.003)
                detail.rod(v,v+Z*.002,.0073,D,6,caps=True)
        # Straight datum rail with clipped tip, and separate red/green lenses.
        tip=V((s*2.655,0,.115)); nav=R if s<0 else E
        lights.lathe(tip,Y,[(-1.598,.011),(-1.536,.029),(-1.404,.041),(-.846,.044),(-.743,.038),(-.616,.005)],
                     lambda i,j:[S,D,S,D,S][i],12,True)
        lights.lathe((s*2.672,0,.14),Y,[(-1.005,.011),(-.953,.027),(-.827,.027),(-.767,.009)],nav,10,True)
        # Swept fin lightning flash, squadron number, trim stripes and rudder hinge.
        def fp(y,h,z=.003): return plan(FIN,s,h,y,1,z)
        for up in (-1,1):
            N=s*up*X
            for start,end,mat in [(.135,.149,D),(.15,.244,S),(.244,.265,D)]:
                fin.sheet([[foil(FIN,s,x,r,up,.0037) for r in (start,end)] for x in lin(.45,1.323,16)],mat,N)
            fin.strip([foil(FIN,s,.678,r,up,.0035) for r in lin(.275,.738,10)],.009,D,N)
            for x in (.598,1.186):
                fin.strip([foil(FIN,s,x,r,up,.004) for r in lin(.742,.96,6)],.01,D,N)
        symbol(fin,lambda a,b,c:fp(-a,b,c+.005),s*X,2.904,1.053,.167,S,D)
        number(fin,fp,s*X,-2.57,.72,.166,S,sign=s)
        for j in range(2):
            fin.strip([fp(y,.623-.043*j,.005) for y in lin(-2.846,-2.409+j*.103,9)],.018,S,s*X)
        for j in range(4):
            v=foil(FIN,s,.662+j*.175,.742,1,.004)
            fin.rod(v,v+X*s*.003,.0125,D,8)
        # Elevator outlines follow the moving surfaces, not the fixed tail fairing.
        tail.strip([foil(TAIL,s,x,.163,1,.003) for x in lin(.85,1.803,16)],.009,D,Z)
        tail.strip([foil(TAIL,s,1.62,r,1,.0026) for r in lin(.09,.918,12)],.009,D,Z)
        tail.rod((s*.739,-2.645,.027),(s*.98,-2.645,.027),.063,D,14)

