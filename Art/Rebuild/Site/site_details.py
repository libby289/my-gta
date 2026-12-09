"""Assets built around the Feicui runtime sports and activity anchors."""
import math
import random

from mathutils import Matrix, Vector


def build_details(assembly, color, relief):
    red = color('FC_RunningRubber', 'A96353', .87)
    green = color('FC_PitchGrass', '6D815A', .86)
    dark_green = color('FC_PitchGrassAlt', '677B54', .88)
    court = color('FC_AcrylicCourt', '597B6C', .78)
    curb = color('FC_SportsCurb', 'ABAFA4', .72)
    white = color('FC_WhiteFieldPaint', 'E8E4D9', .61)
    nylon = color('FC_GoalNet', 'EBEBE0', .80)
    grey = color('FC_EquipmentSteel', '606967', .45, .35)
    jade = color('FC_FestivalJade', '42746D', .56)
    green_textile = color('FC_AwningJade', '44746A', .83)
    white_textile = color('FC_AwningCream', 'EDE0BE', .86)
    wood = [color('FC_CounterWood' + str(i), v, .62) for i,v in enumerate(('946B47','AD835B','9F7650','B08A5D'))]
    brass = color('FC_HardwareBronze', 'B98A52', .34, .60)
    glass = color('FC_HandsetGlass', '35505A', .23, .23)
    phone_edge = color('FC_HandsetEdges', '303B3F', .31, .34)
    screen = color('FC_HandsetScreen', '92B5BD', .64, 0, .23)
    paper = color('FC_BookPaper', 'EEE2CE', .8)
    cover = color('FC_BookCloth', '496D6D', .83)
    print_ink = color('FC_BookInk', '776F5E', .77)
    glow = color('FC_MarkerRay', 'EBBB5F', .36, .09, .52)
    for material, scale in [(red,53),(green,21),(dark_green,22),(white_textile,35),(paper,74)]:
        relief(material,scale,.18,.009)
    for material in wood:
        relief(material,38,.16,.009)

    def raised_strip(model, label, material, a, b, width):
        a,b=Vector(a),Vector(b)
        delta=b-a
        if delta.length<.0001:
            return
        n=Vector((-delta.y,delta.x,0)).normalized()*width*.5
        model.mesh(label,material,[a-n,b-n,b+n,a+n],[(0,1,2,3)])

    def line(model, a,b,y=.061,w=.064,label='Painted field markings'):
        raised_strip(model,label,white,(*a,y),(*b,y),w)

    def outline(model, left,right,bottom,top,z):
        points=[(left,bottom),(right,bottom),(right,top),(left,top)]
        for a,b in zip(points,points[1:]+points[:1]): line(model,a,b,z)

    def circle(model, radius, center,z,m=1,start=0,end=math.tau, count=64):
        coords=[(center[0]+radius*math.cos(a),center[1]+radius*math.sin(a)) for a in steps(start,end,count)]
        for a,b in zip(coords,coords[1:]): line(model,a,b,z,m*.057)

    def oval(radius, straight, samples=60, z=.036):
        output=[]
        for north, angle in ((straight,0.),(-straight,math.pi)):
            for a in steps(angle,angle+math.pi,samples):
                output.append((radius*math.cos(a),north+radius*math.sin(a),z))
        return output

    def ring(model, label, material, outer, inner):
        n=len(outer)
        model.mesh(label,material,inner+outer,
                   [(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)])

    def steps(a,b,n):
        return [a+(b-a)*i/n for i in range(n+1)]

    def field():
        v=assembly('AthleticsTrack')
        perimeter=oval(51.,31.5,z=.036)
        ring(v,'Running track · rubber lanes',red,perimeter,oval(42.30,31.5,z=.036))
        ring(v,'Track exterior drainage curb',curb,oval(51.12,31.5,z=.054),oval(50.98,31.5,z=.054))
        ring(v,'Painted aluminium inside rail',white,oval(42.45,31.5,z=.051),oval(42.30,31.5,z=.047))
        inners=oval(42.35,31.5,z=.040)
        verts=[(0,0,.040)]+inners
        v.mesh('Infield turf base',green,verts,[(0,1+i,1+(i+1)%len(inners)) for i in range(len(inners))])
        for j in range(14):
            if j%2 != 0: continue
            a=-55.+7.85*j
            b=a+7.85
            verts=[(-29,a,.048),(29,a,.048),(29,b,.048),(-29,b,.048)]
            v.mesh('Alternating artificial turf strip',dark_green,verts,[(0,1,2,3)])
        for lane in range(7):
            width=50.75-lane*1.38
            points=oval(width,31.5,z=.043)
            for a,b in zip(points,points[1:]+points[:1]):
                raised_strip(v,'Six painted lane rails',white,a,b,.056)
            for sign in (-1,1):
                if lane==6:continue
                x=sign*(width-.70)
                for j in range(4):
                    yy=-16.4+j*.65+lane*.31
                    line(v,(x-.17,yy),(x+.17,yy),.044,.038,'Staggered lap markings')
        outline(v,-27.5,27.5,-46.,46.,.057)
        line(v,(-27.5,0),(27.5,0),.057)
        circle(v,8,(0,0),.057)
        circle(v,.11,(0,0),.058,1.6,count=18)
        for sign in (-1,1):
            goal_line=sign*46.
            box_line=sign*33.6
            short_line=sign*41.0
            for half,y in [(13.3,box_line),(7.1,short_line)]:
                for side in (-1,1): line(v,(side*half,goal_line),(side*half,y),.057)
                line(v,(-half,y),(half,y),.057)
            circle(v,.105,(0,sign*36.4),.058,1.6,count=18)
            net_bottom=.061
            back=goal_line+sign*1.78
            roof=goal_line+sign*.72
            h=2.44
            for side in (-1,1):
                x=side*3.66
                v.tube('Powder coated goal posts',white,[(x,goal_line,net_bottom),(x,goal_line,h)],.049,12)
                v.tube('Galvanized goal profile',grey,[(x,goal_line,net_bottom),(x,back,net_bottom),(x,roof,h),(x,goal_line,h)],.036,9)
                for t in steps(.07,.94,11):
                    space=goal_line+(back-goal_line)*t
                    top=h if t<.405 else h*(1-(t-.405)/.595)
                    v.tube('Tied side net',nylon,[(x,space,net_bottom),(x,space,top)],.0048,5)
                for z in steps(.19,h-.13,13):
                    back_y=back+(roof-back)*(z/h)
                    v.tube('Tied side net',nylon,[(x,goal_line,z),(x,back_y,z)],.0048,5)
            v.tube('Powder coated goal crossbar',white,[(-3.66,goal_line,h),(3.66,goal_line,h)],.049,12)
            for j,x in enumerate(steps(-3.66,3.66,39)):
                bend=.083*(1-(x/3.66)**2)
                v.tube('Knotted nylon rear strands',nylon,[(x,goal_line,h),(x,roof,h-.037),(x,back+sign*bend,net_bottom)],.0046,5)
            for z in steps(.072,h-.09,15):
                y=back+(roof-back)*(z/h)
                v.tube('Knotted nylon cross strands',nylon,[(-3.66,y,z),(0,y+sign*.065,z-.047),(3.66,y,z)],.0046,5)
        return v

    def basketball():
        v=assembly('BasketballCourts')
        v.box('Three cushioned acrylic courts',court,(0,0,.021),(29,101,.05))
        for i in (-1,0,1):
            c=i*30.3
            outline(v,-11.75,11.75,c-13.45,c+13.45,.053)
            line(v,(0,c-13.45),(0,c+13.45),.054)
            circle(v,1.80,(0,c),.054)
            for side in (-1,1):
                for y in (c-2.42,c+2.42): line(v,(side*11.75,y),(side*5.97,y),.054)
                line(v,(side*5.97,c-2.42),(side*5.97,c+2.42),.054)
                circle(v,1.80,(side*5.97,c),.054,start=(math.pi/2 if side==1 else -math.pi/2),end=(math.pi*1.5 if side==1 else math.pi/2),count=32)
                circle(v,6.48,(side*10.16,c),.055,start=(math.pi/2 if side==1 else -math.pi/2),end=(math.pi*1.5 if side==1 else math.pi/2))
        return v

    def kiosk():
        v=assembly('FestivalKiosk')
        for x in (-2.56,2.56):
            for y in (-1.98,1.98):
                v.box('Aluminium square post',grey,(x,y,1.32),(.112,.112,2.58))
                v.box('Recessed footing plate',grey,(x,y,.044),(.204,.204,.078))
                for ox,oy in ((-.072,-.072),(.072,.072),(-.072,.072),(.072,-.072)):
                    v.tube('Post footing bolts',brass,[(x+ox,y+oy,.082),(x+ox,y+oy,.104)],.016,8)
        for a,b in (((-2.65,-2.16,2.54),(2.65,-2.16,2.54)),((-2.65,2.16,2.54),(2.65,2.16,2.54)),
                    ((-2.56,-2.16,2.56),(-2.56,2.16,2.56)),((2.56,-2.16,2.56),(2.56,2.16,2.56)),
                    ((0,-2.2,2.89),(0,2.2,2.89))):
            v.bar('Bolted compact canopy members',grey,a,b,(.067,.072))
        divisions=steps(-2.76,2.76,13)
        def roof(x,y):
            z=2.62+.30*(1-(abs(x)/2.76)**1.67)-.038*(abs(y)/2.2)**2
            return x,y,z
        for i,(a,b) in enumerate(zip(divisions,divisions[1:])):
            ys=steps(-2.23,2.23,18)
            verts=[roof(x,y) for y in ys for x in (a,b)]
            faces=[(2*j,2*j+1,2*j+3,2*j+2) for j in range(len(ys)-1)]
            bx=len(verts)
            v.mesh('Striped hemmed canvas',green_textile if i%2==0 else white_textile,verts+[(x,y,z-.014) for x,y,z in verts],
                   faces+[tuple(bx+k for k in f[::-1]) for f in faces],True)
            v.tube('Canopy canvas lap seam',jade,[roof(a,y) for y in ys],.009,6)
            for side in (-1,1):
                edges=[roof(x,side*2.23) for x in steps(a,b,9)]
                verts=[(x,y,z-.081*math.sin(math.pi*j/8)-.095) for j,(x,y,z) in enumerate(edges)]
                faces=[(j,j+1,10+j,9+j) for j in range(8)]
                v.mesh('Scalloped valance',green_textile if i%2==0 else white_textile,edges+verts,faces+[f[::-1] for f in faces])
        v.box('Jade counter carcass',jade,(0,0,.61),(3.78,1.03,1.105))
        v.box('Recessed kickboard',grey,(0,0,.104),(3.64,1.086,.14))
        for i,x in enumerate(steps(-1.735,1.735,23)):
            v.box('Individual oiled wood fluted panels',wood[i%len(wood)],(x,-.527,.65),(.126,.068,.88))
        for x in (-1.80,1.80):
            v.box('Corner protection beading',brass,(x,-.568,.65),(.017,.019,.94))
        for i,y in enumerate(steps(-.47,.47,6)):
            v.box('Hardwood counter-edge detail',wood[i%len(wood)],(0,y,1.157),(4.04,.164,.085))
        v.box('Festival plaque backing',jade,(0,-2.22,2.46),(3.37,.09,.41))
        for side in (-1,1):
            v.box('Mitered sign frame',grey,(side*1.702,-2.246,2.46),(.05,.058,.452))
            for x in (-1.52,1.52):
                v.tube('Sign rivet',brass,[(x,-2.271,2.46+side*.144),(x,-2.280,2.46+side*.144)],.014,10)
        return v

    def phone():
        v=assembly('ResidentPhone')
        def rounded_rectangle(width,height,radius):
            pts=[]
            for (x,y),a in [((width/2-radius,height/2-radius),0),((-width/2+radius,height/2-radius),math.pi/2),
                            ((-width/2+radius,-height/2+radius),math.pi),((width/2-radius,-height/2+radius),math.pi*1.5)]:
                pts.extend((x+radius*math.cos(t),y+radius*math.sin(t)) for t in steps(a,a+math.pi/2,6))
            return pts
        # Phone faces +Unity Z. Coordinates below are Blender X/north/up.
        def screen_panel(label, mat, width,height,radius,start,end):
            v.extrude(label,mat,rounded_rectangle(width,height,radius),start,end,axis=1)
        screen_panel('Aluminium phone shell',phone_edge,.080,.145,.009,-.010,.010)
        screen_panel('Chamfered display glass',glass,.076,.141,.008,.010,.013)
        screen_panel('Lit messaging surface',screen,.069,.130,.007,.013,.014)
        for i in range(7):
            value=(-1 if i%2==0 else 1)
            v.box('Chat bubble',white if i%3 else jade,(value*.009,.0145,.047-i*.015),(.038,.001,.007))
        v.box('Recessed earpiece',phone_edge,(0,.015,.057),(.017,.002,.004))
        for x in (-.024,-.012):
            v.tube('Recessed camera glass',glass,[(x,-.011,.053),(x,-.014,.053)],.0065,12)
        return v

    def brochure():
        v=assembly('ResidentBooklet')
        for side in (-1,1):
            x=side*.051
            rotation=Matrix.Rotation(side*.075,3,'Z')
            v.box('Festival brochure cover',cover,(x,-.009,0),(.100,.004,.177),rotation)
            v.box('Cream book block',paper,(x,.000,0),(.096,.012,.166),rotation)
            v.box('Printed page title',jade,(x,.009,.060),(.060,.002,.005),rotation)
            for i in range(9):
                off=(.011 if i%2==0 else -.013)
                v.box('Microprint lines',print_ink,(x+off*.25,.0095,.040-i*.0128),(.064+off,.0012,.00135),rotation)
        v.tube('Sewn book spine',brass,[(0,-.011,-.083),(0,-.011,.083)],.0051,9)
        return v

    def objective():
        ring=assembly('ObjectiveRing')
        for i in range(48):
            a=math.tau*i/48
            b=math.tau*(i+.79)/48
            ring.tube('Chamfered marker inlay',glow,[(.86*math.cos(t),.86*math.sin(t),.044) for t in steps(a,b,5)],.021,7)
        core=assembly('ObjectiveCrystal')
        verts=[(0.,0.,.36),(.195,0.,0.),(0.,.195,0.),(-.195,0.,0.),(0.,-.195,0.),(0.,0.,-.36)]
        core.mesh('Faceted amber wayfinding light',glow,verts,[(i,1+i%4,0) for i in range(1,5)]+[(1+i%4,i,5) for i in range(1,5)])
        return ring,core

    placements=[(field(),(260,460,0)),(basketball(),(365,435,0)),(kiosk(),(-27,407,0)),
                (phone(),(-33,404,1.28)),(brochure(),(-32.5,404,1.28))]
    return placements+[(v,(-31,405,0)) for v in objective()]
