"""The ceremonial gate, separate from the access on Feicui Road."""
from math import pi,cos,sin
from gate_mesh import Gate
from fittings import planter, granite, sliding, barrier, hedge, ball


def flag(g,x,y):
    # A shallow wave in the cloth, and the five stars lie on that same surface.
    g.turn('Grey',x,y,[(.075,1.15),(.20,1.15),(.22,.91),(.34,.91),(.36,.53),(.68,.48)],32)
    g.turn('Alloy',x,y,[(.62,.159),(1,.153),(17.56,.069),(17.71,.105),(17.79,.02)],16)
    g.fixture('Flag plinth',x,y,.32,1.71,1.71,.64)
    g.fixture('Flag mast',x,y,8.9,.22,.22,17.8)
    def cloth(u,v,pad=0):return (x+.07+3.06*u,y+(.04+.14*u)*sin(10*u+v)+pad,17.53-2.04*v-.13*u+.08*sin(7*u)*u)
    v=[cloth(i/30,j/9) for j in range(10) for i in range(31)]
    f=[(i,i+31,i+32,i+1) for j in range(9) for i in range(j*31,j*31+30)]
    g.mesh('Flame',v,f,True)
    g.mesh('Flame',[(x,y+.004,z) for x,y,z in v],[face[::-1] for face in f],True)
    for a,b,r,ang in [(5,5,3,-pi/2),(10,2,1,2.60),(12,4,1,3.00),(12,7,1,3.42),(10,9,1,3.82)]:
        for s in (-1,1):
            v=[cloth(a/30,b/20,.015*s)]
            for j in range(10):
                t=ang+j*pi/5;rr=r*(.382 if j%2 else 1)
                v.append(cloth((a+rr*cos(t))/30,(b+rr*sin(t))/20,.015*s))
            g.mesh('Ochre',v,[(0,j+1,(j+1)%10+1)[::s] for j in range(10)])


def south():
    g=Gate('Jinxiu')
    g.slab('Paver',[(-21,-32),(22,-32),(26,-12),(26,7),(-26,7),(-26,-12)],-.014,.075)
    for j in range(-5,6):
        g.box('Grey',j*3.6,-19,.077,.048,24,.013)
    for i in range(6):g.box('Grey',0,-10-i*4,.077,40,.048,.013)
    g.group='02 Battered outer walls / horizontal bands'
    # OSM relation 20701545: 51.2 x 13.1 m. Outside faces are straight;
    # the inner edge flares from a 30.6 m opening to a full-width brow.
    for s in (-1,1):
        def side(z):
            inner=15.31+max(z-8.93,0)*(10.04/4.12)
            a,b=sorted((s*25.6,s*inner))
            return [(a,-6.50,z),(b,-6.50,z),(b,6.5,z),(a,6.5,z)]
        for lo,hi in [(0,.83),(.83,2.19),(2.19,2.56),(2.56,3.92),(3.92,4.29),(4.29,5.68),(5.68,6.05),(6.05,8.93),(8.93,13.05)]:
            g.prism('Enamel' if hi in (.83,2.56,4.29,6.05) else 'Shell',side(lo),side(hi))
        g.fixture('Wing pier',s*20.46,0,4.51,10.29,13,9.02)
        for z in (7.32,8.32,9.32,10.32):
            g.box('Enamel',s*23.82,-6.52,z,1.233,.061,.265)
            g.box('Opal',s*23.82,-6.557,z,1.051,.019,.089)
        for i in range(1,14):g.box('Grey',s*25.605,0,i*.93,.016,12.99,.013)
        for i in range(1,8):g.box('Grey',s*25.605,-6.5+i*1.625,6.48,.016,.018,12.93)
        for j in range(1,6):
            x=15.32+j*1.71
            g.box('Grey',s*x,-6.505,(8.9+j*.685)/2,.015,.014,8.9+j*.685)
    g.group='03 Recessed terracotta fascia, open comb, coffered soffit'
    def fascia(z):
        w=15.30+max(0,z-8.93)*2.437
        d=-4.76-(z-8.93)*.26
        return [(-w,d,z),(w,d,z),(w,6.499,z),(-w,6.499,z)]
    g.prism('Clay',fascia(8.93),fascia(13.05))
    g.box('Shell',0,0,13.26,51.2,13.13,.425,.047)
    g.box('Grey',0,0,13.512,51.31,13.19,.10,.03)
    g.box('Enamel',0,-4.82,8.854,30.73,.37,.246)
    g.box('Enamel',0,6.17,8.8,30.7,.662,.37)
    g.fixture('Overhead span',0,0,11.27,51.2,13.14,4.70)
    for j in range(1,5):
        z=8.93+j*.81
        g.box('Grey',0,-4.77-(z-8.93)*.26,z,30.55+j*3.93,.018,.014)
    for j in range(-11,12):
        z0=8.94+max(0,(abs(j)*1.87-15.29)/2.437)
        x=j*1.87
        g.bar('Grey',(x,-4.771-.26*(z0-8.93),z0),(x,-5.833,13.02),.012,.014)
    for j in range(-11,12):
        x=j*1.86
        g.box('Enamel',x,-6.211,12.36,.427,1.35,1.57,.024)
        g.box('Shell',x,-6.56,12.981,.451,.956,.43)
        if j<11:g.box('Opal',x+.93,-6.21,12.934,1.34,.65,.092)
    g.box('Shell',0,-6.614,13.21,51.16,.57,.51,.016)
    for i in range(23):g.box('Shell',-15+i*30/22,.85,8.824,.129,11.03,.243)
    for j in range(9):g.box('Shell',0,-4.64+j*1.365,8.829,30.62,.135,.239)
    for i in range(-4,5):
        x=i*3.12
        g.box('Alloy',x,-5.30,8.828,.084,.91,.081)
        g.box('Basalt',x,-5.76,8.863,.274,.25,.129,.028)
        g.box('Opal',x,-5.76,8.932,.218,.193,.016)
        # Three overlapping, unshadowed washes approximate the bank of nine fixtures.
        if i in (-2,0,2):g.wash((x,-8.38,8.82),(x,-5.19,10.51),6.92,10.7)
    g.group='04 Bronze calligraphic relief'
    g.school('Ink',2.83,-5.163,10.32,1.77,1.64,lean=.26)
    g.group='05 Inner four-column portico and tapering brackets'
    for s in (-1,1):
        for y in (-3.76,4.73):
            x=7.16*s
            granite(g,x,y,1.38,1.46,8.71,'Shell')
            g.box('Enamel',x,y,.66,1.45,1.51,1.30,.016)
            for t in (-1,1):
                def bracket(dx,z):
                    a,b=sorted((x+.63*t,x+dx*t))
                    return [(a,y-.47,z),(b,y-.47,z),(b,y+.47,z),(a,y+.47,z)]
                g.prism('Enamel',bracket(1.57,6.59),bracket(1.99,7.78))
            g.box('Enamel',x,y-1.01,7.31,.64,.71,1.28,.035)
        g.box('Shell',7.16*s,.50,7.15,1.145,8.57,1.13)
        g.box('Enamel',0,s*4.244+.485,7.18,12.955,.883,1.14)
        g.fixture('Inner lintel',0,s*4.244+.485,7.18,17.78,1.08,1.15)
        g.fixture('Longitudinal beam',s*7.16,.5,7.18,1.5,8.55,1.14)
        for i in range(-4,5):g.box('Grey',i*1.29,s*4.69+.485,7.18,.013,.014,1.12)
    g.box('Sign',-7.16,-4.516,2.01,.678,.05,.476,.017)
    g.letters('420','Enamel',-7.16,-4.551,2.02,.475,.217)
    g.group='06 Blue-green curtain wings / projecting frames'
    for s in (-1,1):
        x=14.23*s;w=9.32;d=6.21;y=-5.54
        g.box('Shell',x,y,.46,w+.23,d+.23,.92)
        g.box('Shadow',x,y,3.33,w-.129,d-.129,4.86)
        g.fixture('Curtain wall',x,y,2.99,w,d,5.98)
        for t in (-1,1):
            for axis in (0,1):
                width,count=(w,6) if not axis else (d,4)
                def part(mat,u,z,l,depth,h,offset=0):
                    v=t*((w if axis else d)/2+offset)
                    g.box(mat,x+(v if axis else u),y+(u if axis else v),z,depth if axis else l,l if axis else depth,h)
                for i in range(count):
                    for j in range(4):
                        color=['Cyan','Pane','Glass','Cyan'][(i+3*j+axis)%4]
                        part(color,width*((i+.5)/count-.5),1.472+j*1.185,width/count-.047,.078,1.14)
                for j in range(5):
                    part('Shadow',0,.888+j*1.185,width+.12,.19,.137,.04)
                    part('Transom',0,.958+j*1.185,width+.12,.17,.037,.064)
                    if not axis and t<0:part('Opal',0,.916+j*1.185,width,.028,.034,.166)
                for i in range(count+1):
                    heavy=i%2==0
                    part('Shadow',width*(i/count-.5),3.54 if heavy else 3.255,.14 if heavy else .05,.19 if heavy else .095,5.88 if heavy else 4.75,.081)
                    if heavy and not axis and t<0:part('Opal',width*(i/count-.5),3.283,.034,.018,4.779,.192)
                part('Shadow',0,6.477,width+.18,.145,.12,.058)
        planter(g,8.73*s,-7.28);planter(g,6.18*s,-6.13)
        planter(g,19.98*s,-8.24)
        for j in range(4):g.tree(s*(28.3+1.12*sin(j*2.3)),j*7.8-8,10.56+1.56*cos(j+s))
        for j in range(4):g.tree(s*(9.58+j*3.96),10.5+2*sin(j),8.5+1.66*cos(j+s))
        g.lamp(s*4.09,-2.38,8.48)
    g.group='07 Retractable leaves and walk-throughs'
    for s in (-1,1):
        sliding(g,s*6.39,s*4.1,-3.73,11,1.43)
        barrier(g,(s*8.13,-4.42),(s*8.13,-1.12),2)
    g.group='08 Forecourt island and five-star flag'
    for s in (-1,1):
        g.box('Grey',s*13.46,-23.87,.176,9.6,9.1,.218,.54)
        g.box('Turf',s*13.46,-23.87,.29,9.26,8.76,.052,.45)
        hedge(g,s*13.46,-28.07,9.27,.81,.429)
        for j in (-1,1):g.tree(s*13.46+j*2.53,-24.91,3.62+.53*s*j)
        for i in range(4):ball(g,s*(9.1+i*1.89),-30.1)
    flag(g,.21,-25.5)
    return g
