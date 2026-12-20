"""A real hollow, one-place cockpit, including instrument glyphs visible from JetEye."""
from surfaces import *
from airframe import number,skin,cover,HALF


def cockpit():
    seat=Mesh('PilotSeat'); d=Mesh('FlightDeck'); hud=Mesh('SightCombiner')
    # seat pan top is 0.165 m. The broad headrest ends behind the pilot's head.
    tilt=Matrix.Rotation(.189,3,'X')
    seat.block((0,.988,.094),(.515,.477,.087),D,.019)
    seat.block((0,1.003,.141),(.433,.391,.048),B,.014)
    seat.block((0,.727,.374),(.488,.115,.554),D,.031,tilt)
    for i in range(6):
        seat.block((0,.832-.016*i,.219+.065*i),(.327,.064,.063),B,.012,tilt)
    seat.block((0,.658,.631),(.345,.128,.177),B,.033,tilt)
    seat.block((0,.671,.74),(.297,.124,.043),D,.013,tilt)
    seat.block((0,.738,.676),(.179,.017,.026),D,.004,tilt)
    for s,_ in SIDES:
        seat.block((s*.222,.995,.188),(.062,.414,.091),B,.022)
        seat.block((s*.187,.762,.412),(.073,.164,.423),B,.025,tilt)
        seat.block((s*.177,.68,.597),(.063,.104,.181),D,.014,tilt)
        seat.block((s*.173,.739,.599),(.041,.026,.116),A,.008,tilt)
        seat.rod((s*.177,.548,.123),(s*.177,.482,.628),.019,S,10)
        path=[(s*.095,.707,.679),(s*.106,.76,.626),(s*.111,.817,.547),(s*.108,.875,.353),
              (s*.152,.919,.188),(s*.18,1.013,.168)]
        seat.strip(path,.049,D,Y,.005)
        for delta in (-.017,.017):seat.strip([V(p)+X*delta for p in path],.0036,S,Y,.009)
        seat.block((s*.115,.843,.474),(.06,.021,.048),S,.003,tilt)
        seat.block((s*.115,.858,.474),(.041,.011,.028),D,.002,tilt)
        # Side consoles, toggles, guarded yellow lever, right stick, left throttle.
        d.block((s*.302,1.111,.152),(.116,.625,.213),D,.009)
        d.block((s*.302,1.05,.262),(.085,.381,.012),T,.004)
        for j in range(6):
            for k in range(2):
                v=V((s*(.284+.034*k),.888+j*.041,.268))
                d.rod(v,v+Z*(.014 if k else .011),.009,[C,D,S,A,S,S][j] if k else S,7)
        d.block((s*.301,1.301,.27),(.073,.119,.021),S,.003)
        d.block((s*.301,1.301,.283),(.035,.091,.012),T,.003)
        a=V((s*.3,1.297,.276)); b=V((s*.269,1.269,.369))
        d.rod(a,b,.017,S,9);d.rod(b,b+V((0,.021,.058)),.024,D,10)
        d.block(b+V((0,.018,.053)),(.059 if s==1 else .08,.055,.05),D,.01)
        d.block(b+V((s*.009,-.009,.065)),(.024,.013,.017),R if s>0 else A,.003)
    # Glareshield subtends 22 degrees below eye level; forward glass remains clear.
    lean=Matrix.Rotation(-.215,3,'X')
    origin=V((0,1.61,.338))
    def panel(x,z,l=.0):return origin+lean@V((x,-l,z))
    def key(x,z,w,h,mat,l=.014,depth=.006,b=0):
        d.block(panel(x,z,l),(w,depth,h),mat,b,lean)
    key(0,0,.617,.282,D,-.043,.121,.024)
    key(0,.135,.624,.037,T,.021,.193,.012)
    key(0,-.11,.465,.056,T,.022,.102,.008)
    # Three multifunction displays with layered bezels and luminous artificial horizon.
    for i,x in enumerate((-.19,0,.19)):
        key(x,0,.18,.177,B,.025,.034,.009)
        key(x,0,.151,.143,T,.044,.011,.003)
        for k in range(5):
            key(x-.051+.026*k,-.078,.017,.007,S,.046)
            key(x-.051+.026*k,.08,.014,.005,C if k<2 else S,.046)
        def line(x0,z0,x1,z1,mat=C,w=.003):
            d.strip([panel(x+x0,z0,.051),panel(x+x1,z1,.051)],w,mat,-Y)
        if i==1:
            for z in [-.035,-.018,0,.018,.035]:
                w=.048 if not z else .022
                line(-w,z,-.007,z);line(.007,z,w,z)
            line(0,-.007,0,.007,A);line(-.046,-.052,.046,-.052,S)
        elif i==0:
            for r in (.017,.032,.052):
                d.strip([panel(x+r*cos(a),r*sin(a),.051) for a in lin(0,tau,20)],.00165,C,-Y)
            line(0,0,.028,.04,E);line(-.037,-.024,-.007,-.004,A)
        else:
            for j in range(5):
                size=[.094,.072,.104,.053,.086][j]
                line(-.051,.044-j*.021,-.051+size,.044-j*.021,A if j==3 else C,.006)
        for t in (-1,1):
            for j in range(4):key(x+t*.083,-.044+j*.029,.006,.016,S,.046)
    for j in range(9):
        x=-.23+.054*j
        key(x,.106,.041,.012,T,.022)
        key(x,.106,.021,.006,A if j==3 else E if j==1 else S,.027)
    # Optical combiner is open through the middle; no opaque pane in the camera frustum.
    hud.block((0,1.638,.505),(.244,.162,.041),D,.009)
    for s,_ in SIDES:
        hud.rod((s*.115,1.651,.506),(s*.108,1.72,.635),.009,D,8)
        hud.rod((s*.11,1.656,.526),(s*.102,1.713,.626),.0035,S,7)
    # Segmented vector symbology rather than a bitmap that goes soft in first person.
    for i in range(24):
        r=.056 if i%3 else .052
        t=tau*i/24
        d.strip([panel(-.19+r*cos(t),r*sin(t),.0525),panel(-.19+.060*cos(t),.060*sin(t),.0525)],.00154,S,-Y)
    for x,z in [(-.172,.014),(-.219,.031),(-.185,-.041)]:
        key(x,z,.006,.004,A,.053,.001)
    for s,_ in SIDES:
        for i in range(11):
            z=-.047+i*.0094
            d.strip([panel(s*.063,z,.052),panel(s*(.056 if i%5==0 else .059),z,.052)],.0014,S,-Y)
        # Tapered flight pedals in the footwell and their transverse anti-slip ridges.
        x=s*.112;pedal=Matrix.Rotation(-.39,3,'X')
        d.rod((x,1.432,.021),(x,1.516,.146),.018,D,8)
        d.block((x,1.491,.087),(.137,.036,.107),B,.008,pedal)
        for j in range(4):
            d.block(V((x,1.491,.087))+pedal@V((0,-.02,-.033+j*.021)),(.102,.004,.006),T,0,pedal)
        # Side braces fix the MFD carrier to the tub. Service loops stay below the coaming.
        d.tube([(s*.271,1.401,.204),(s*.29,1.479,.255),(s*.285,1.519,.397),(s*.264,1.525,.425)],.011,D,8)
        d.tube([(s*.231,1.48,.263),(s*.239,1.431,.218),(s*.254,1.442,.181),(s*.252,1.504,.143)],.008,T,7)
        for i in range(3):
            xc=s*(.129+.038*i)
            a=panel(xc,-.112,.076);axis=lean@(-Y)
            d.lathe(a,axis,[(0,.013),(.006,.014),(.012,.012),(.017,.011)],lambda j,k:[S,D,B][j],10,True)
            d.rod(a+axis*.017,a+axis*.018,.0047,A if i==1 else S,7)
        for j in range(3):
            key(s*(.025+.031*j),-.11,.025,.018,B,.078,.008)
            key(s*(.025+.031*j),-.11,.014,.003,E if j==0 else S,.083,.002)
        # A projected ladder at the bottom of the combiner leaves the centre field clear.
        def cue(x,h):return V((s*x,1.681+(h-.568)*.39,h))
        for j in range(4):
            h=.562+.017*j
            hud.strip([cue(.082,h),cue(.052 if j%2==0 else .067,h)],.0017,C,-Y)
        hud.strip([cue(.087,.552),cue(.097,.552),cue(.097,.606)],.0021,S,-Y)
        hud.block((s*.117,1.668,.527),(.028,.07,.037),D,.006)
        d.rod((s*.285,1.196,.231),(s*.285,1.27,.322),.013,B,9)
        d.block((s*.262,1.234,.384),(.019,.023,.034),T,.005)
    # Recessed HUD projector, lens edge and arming marks.
    hud.block((0,1.647,.531),(.141,.076,.006),T,.002)
    hud.lathe((0,1.65,.534),Z,[(0,.031),(.002,.034),(.006,.031),(.006,.025)],D,24)
    hud.rod((0,1.65,.536),(0,1.65,.539),.026,C,20)
    for i in (-1,1):
        for j in range(3):hud.block((i*(.043+.009*j),1.631,.536),(.004,.018,.003),S)
    # External crew rescue stencil and registration on both cheeks.
    ink=Mesh('RescueMarks')
    for s,_ in SIDES:
        def cheek(y,z,l=.005):
            from airframe import HULL
            from math import acos
            _,h,a,b=curve(HULL,y)
            u=1 if z>=h else -1
            t=acos(clamp((z-h)/((a if u>0 else b)-h))**(1/1.15))
            return skin(s,y,t,u,l)
        number(ink,cheek,s*X,2.514,.107,.096,D,sign=s)
        for j in range(2):
            ink.strip([cheek(y,.01-j*.018) for y in lin(2.365,2.573-j*.059,6)],.008,D,s*X)
        pts=[(1.852,.211),(1.957,.211),(1.905,.123),(1.852,.211)]
        ink.strip([cheek(y,z) for y,z in pts],.012,A,s*X)
        ink.strip([cheek(1.905,.169),cheek(1.905,.199)],.008,D,s*X,.002)
        for j in range(3):
            ink.strip([cheek(y,.208-.021*j) for y in lin(2,2.132-j*.014,5)],.009,D,s*X)
