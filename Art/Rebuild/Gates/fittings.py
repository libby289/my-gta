"""Street furniture and hardware shared across the perimeter, not whole gates."""
from math import ceil, cos, sin, pi, atan2
from mathutils import Matrix, Vector


def ball(g,x,y,r=.275):
    g.turn('Grey',x,y,[(.05,.90*r),(.105,.90*r),(.15,.67*r),(.19,.53*r)],20)
    g.turn('Ashlar',x,y,[(.132+r*(1+sin(i*pi/14)),r*cos(i*pi/14)) for i in range(-6,7)],20)
    g.fixture('Granite sphere',x,y,.132+r,2*r,2*r,2*r)


def hedge(g,x,y,w,d,high=.82):
    g.box('Grey',x,y,.147,w,d,.21,.065)
    g.box('Basalt',x,y,.252,w-.16,d-.16,.045)
    g.box('Leaves',x,y,.25+high*.39,w-.13,d-.13,high*.78,.11)
    count=ceil(max(w,d)/.51)
    for i in range(count):
        s=(i+.5)/count-.5
        g.bush(x+(w*s if w>d else 0),y+(0 if w>d else d*s),.23+.62*high,
               .44 if w>d else w*.48,d*.48 if w>d else .44,high*(.36+.04*cos(3.6*i)),seed=i)
    g.fixture('Planted kerb',x,y,(high+.2)/2,w,d,high+.2)


def planter(g,x,y):
    g.turn('Enamel',x,y,[(.068,.31),(.13,.33),(.15,.25),(.22,.26),(.29,.39),(.46,.50),(.60,.52),(.64,.55),(.695,.55),(.70,.44)],28)
    g.turn('Basalt',x,y,[(.696,.425),(.71,.44)],20)
    for i in range(7):
        a=i*pi/3
        g.bush(x+cos(a)*.245,y+sin(a)*.245,.82,.26,.25,.23,seed=i)
    g.bush(x,y,.935,.34,.33,.23)
    g.fixture('Jardiniere',x,y,.52,.98,.98,1.04)


def barrier(g,a,b,panels,h=.97):
    a,b=Vector(a),Vector(b)
    u=(b-a).normalized(); length=(b-a).length; span=length/panels
    rot=Matrix.Rotation(atan2(u.y,u.x),3,'Z')
    for j in range(panels+1):
        x,y=a+u*(j*span)
        g.box('Basalt',x,y,.115,.23,.46,.09,.045,rot)
        g.box('Enamel',x,y,h*.5+.103,.079,.079,h,.009)
        g.turn('Enamel',x,y,[(h+.10,.053),(h+.16,.061),(h+.185,.028)],8)
        for z in (.32,h+.023): g.box('Grey',x,y,z,.084,.084,.044)
    for z in (.213,h+.056): g.box('Enamel',*((a+b)*.5),z,length,.052,.056,rot=rot)
    n=ceil(span/.155)
    for j in range(panels):
        for i in range(1,n):
            x,y=a+u*((j+i/n)*span)
            g.box('Enamel',x,y,h*.5+.135,.032,.032,h-.16)
            if i%3==0: g.box('Sign',x,y,.40,.035,.035,.26)
    g.wall('Pedestrian railing',a,b,h+.1,.11)


def sliding(g,start,end,y,pairs,h=1.57,placard=False):
    # Narrow U frames, scissor links, rubber tyres, drive casing and reflectors.
    step=(end-start)/pairs
    for i in range(pairs+1):
        x=start+step*i
        for side in (-1,1):
            a=y+side*.217
            g.bar('Iron',(x,a,.16),(x,y+side*.092,h-.075),.052,.048)
            g.bar('Alloy',(x-.014,a-.02,.25),(x-.014,y+side*.092-.02,h-.084),.011)
            if i%2==0:
                g.box('Iron',x,a,.16,.147,.072,.169,.033)
                g.box('Grey',x,a+side*.041,.16,.068,.012,.082,.008)
        g.box('Iron',x,y,h-.056,.055,.23,.064,.022)
        g.box('Alloy',x,y-.10,h-.116,.058,.051,.103,.012)
        if i==pairs:continue
        for base in (.20,.78):
            for s in (-1,1):
                g.bar('Shadow',(x,y-.14+.02*s,base+.271*s+.27),(x+step,y-.14+.02*s,base-.271*s+.27),.038,.031)
            g.box('Alloy',x+step*.5,y-.18,base+.27,.043,.016,.043)
    g.box('Shadow',end,y,h*.5+.08,.24,.575,h,.05)
    g.box('Alloy',end,y-.29,h*.5+.10,.20,.019,h-.16)
    for j in range(5):
        g.bar('Flame',(end-.081,y-.305,.25+j*.134),(end+.081,y-.305,.36+j*.134),.038,.015)
    g.box('Flame',end,y,h+.104,.11,.13,.093,.03)
    if placard:
        x=.5*(start+end)
        g.box('Flame',x,y-.27,.985,1.34,.066,.49,.015)
        g.letters('禁止通行','Enamel',x,y-.314,.99,1.10,.24)
    g.fixture('Folding gate',.5*(start+end),y,(h+.09)/2,abs(end-start)+.20,.56,h+.09)


def granite(g,x,y,w,d,h,mat='Grey'):
    g.box(mat,x,y,h*.5,w,d,h,.035)
    g.box('Basalt',x,y,.22,w+.035,d+.04,.35,.025)
    n=max(1,round(h/.49)); count=max(1,round(w/1.34))
    for j in range(1,n):
        g.box('Basalt',x,y,h*j/n,w+.007,d+.008,.012)
    for i in range(1,count):
        g.box('Basalt',x+w*(i/count-.5),y,h*.51,.012,d+.009,h*.98)
    g.box('Grey',x,y,h+.041,w+.07,d+.07,.082,.023)
    g.fixture('Masonry',x,y,h*.5,w,d,h+.085)


def wicket(g,a,b,y,h,arch=.17,spikes=True):
    n=ceil((b-a)/.17)
    def top(x):return h+arch*(1-((2*x-a-b)/(b-a))**2)
    for z in (.17,.75,.89): g.box('Iron',(a+b)*.5,y,z,b-a,.085,.056)
    for i in range(n+1):
        x=a+(b-a)*i/n
        height=top(x)
        w=.073 if i in (0,n) else .029
        g.box('Iron',x,y,(height+.08)*.5,w,w,height-.08)
        if spikes:g.turn('Iron',x,y,[(height-.042,.024),(height,.043),(height+.114,.006)],6)
        if i:
            p=a+(b-a)*(i-1)/n
            for d in (.13,.47):g.bar('Iron',(x,y,height-d),(p,y,top(p)-d),.052,.072)
    g.wall('Iron leaf',(a,y),(b,y),h+.03)


def booth(g,x,y,w,d,h,stone=False):
    # Recessed wraparound glazing, a real sill, independent overhang and shadow gap.
    m='Grey' if stone else 'Alloy'
    g.box('Basalt',x,y,.15,w+.14,d+.14,.29,.045)
    g.box(m,x,y,.62,w,d,.87,.012)
    g.box('Shadow',x,y,1.048,w+.121,d+.13,.071,.024)
    g.box('Glass',x,y,(h+.80)/2,w-.065,d-.065,h-1.26)
    for side in (-1,1):
        for axis in (0,1):
            span,depth=(w,d) if not axis else (d,w)
            def part(mat,i,z,dx,dz,pad=.035):
                a=side*(depth/2-.014)
                g.box(mat,x+(a if axis else i),y+(i if axis else a),z,pad if axis else dx,dx if axis else pad,dz)
            for z in (h-.28,h-.6):part(m,0,z,span,.068,.073)
            cols=3 if span>2.4 else 2
            for j in range(cols+1):
                part('Enamel' if stone else 'Alloy',span*(j/cols-.5),(h+.785)*.5,.06,h-1.26,.078)
            for j in range(cols):
                part('Transom',span*((j+.5)/cols-.5),h-.44,span/cols-.073,.239,.027)
    for a in (-1,1):
        for b in (-1,1):
            g.box(m,x+a*(w/2-.066),y+b*(d/2-.066),h*.5,.20 if stone else .122,.20 if stone else .122,h)
    g.box('Shadow',x,y,h-.138,w+.19,d+.18,.195,.025)
    g.box(m,x,y,h-.018,w+.43,d+.43,.16,.047)
    g.box('Basalt',x,y,h+.08,w+.49,d+.49,.054,.033)
    g.box('Opal',x,y-d*.5-.139,h-.125,w*.68,.068,.037)
    g.fixture('Porter lodge',x,y,h*.5,w+.04,d+.04,h+.1)
    g.lamp(x,y-d*.5-.52,h-.19)


def lamp(g,x,y,h=4.36):
    g.turn('Enamel',x,y,[(0,.13),(.25,.14),(.31,.078),(h-.25,.051),(h-.16,.16)],12)
    g.turn('Opal',x,y,[(h-.16,.16),(h-.072,.32)],20)
    g.turn('Alloy',x,y,[(h-.072,.35),(h-.042,.35),(h+.061,.043)],20)
    g.fixture('Lantern',x,y,h/2,.17,.17,h)
    g.lamp(x,y,h-.18)
