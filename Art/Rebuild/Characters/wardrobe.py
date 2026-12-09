"""Patterned clothing shells, seam allowances and small accessories."""
from math import cos, exp, pi, sin
from mathutils import Vector
from mathutils.noise import noise_vector
from meshcraft import band, catmull, mix, position, scale, smooth, tone


def signed_power(value, power):
    return (1 if value >= 0 else -1) * abs(value)**power


class Pattern:
    """A varying elliptical garment panel. Coordinates are (height, half-width, front, back, X, front offset)."""
    def __init__(self, sections, squareness=1, fold=.0, seed=0):
        self.rows = list(zip(catmull([s[:3] for s in sections], 3), catmull([s[3:] for s in sections],3)))
        self.square = squareness
        self.fold = fold
        self.seed = seed

    def ring(self, first, last, angle, expand=0):
        z,w,front = first
        rear,cx,cy = last
        s,c = signed_power(sin(angle),self.square), signed_power(cos(angle),self.square)
        crease = self.fold*(.56*sin(z*105 + 2.5*sin(angle*3.0)+self.seed) + .31*sin(z*239-angle*4.4))*sin(angle*2.4+2*z)
        return Vector(position(cx+s*(w+expand+crease),cy+c*((front if c>=0 else rear)+expand+crease),z))

    def near(self, height, angle, expand=0):
        i = 0
        while i < len(self.rows)-2 and self.rows[i+1][0][0]<height:
            i += 1
        a,b = self.rows[i],self.rows[i+1]
        t = max(0,min(1,(height-a[0][0])/(b[0][0]-a[0][0])))
        return self.ring(a[0].lerp(b[0],t),a[1].lerp(b[1],t),angle,expand)

    def model(self, actor, name, color, weights, count=40, **finish):
        return actor.radial(name,count,len(self.rows),lambda i,j,a:self.ring(*self.rows[i],a),color,weights,**finish)


def tailor(actor):
    spec = actor.spec
    style = spec['style']
    secondary = tone(spec['secondary'])
    contrast = tone(spec['contrast'])
    trousers = tone(spec['pants'])
    weave = tone('DFD9D1')
    shadow = tone('383738')
    metal = tone('B69864' if style in ('courier','studio') else '898F92')
    colors = (secondary, contrast, trousers, weave, shadow, metal)
    room = {'courier':1,'studio':.89,'field':1.04,'track':.94}[style]
    front = 1.0 if style != 'studio' else 1.06
    silhouette = Pattern([
        (.890,.147*room,.099,.095,0,0),(.907,.156*room,.101,.100,0,0),
        (.947,.171*room,.113,.102,0,0),(1.006,.157*room,.110,.102,0,0),
        (1.100,.160*room,.115,.106,0,0),(1.198,.186*room,.125*front,.104,0,.001),
        (1.281,.199*room,.114*front,.100,0,.003),(1.333,.191*room,.098,.091,0,.004),
        (1.367,.163*room,.077,.077,0,.004),(1.396,.085,.068,.065,0,.008),
        (1.419,.066,.065,.056,0,.014)], .86, .0028, spec['seed'])

    def cloth_weights(p):
        return band(p.z,.984,.107,'Hips','Chest')

    def chest_paint(p,i):
        panel = smooth(.11,.165,abs(p.x))*smooth(1.21,1.28,p.z)
        subtle = .86+.055*noise_vector(p*75)[0]+.043*sin(118*p.z+44*p.y)
        return scale(weave,subtle*(1+.16*panel))

    coat_shell = silhouette.model(actor,'10 Tailored outer garment pattern',chest_paint,cloth_weights,roughness=.81,dye=1)
    collar = Pattern([(1.389,.083,.074,.070,0,.006),(1.408,.078,.074,.064,0,.012),
                      (1.444,.067,.070,.057,0,.017),(1.453,.064,.065,.055,0,.017)],.91,.00035)
    collar_base = collar.model(actor,'11 Stand collar base pattern',chest_paint,cloth_weights,roughness=.79,dye=1)
    for z in (1.436,1.449):
        path = [collar.near(z,j*2*pi/40,.0009) for j in range(41)]
        actor.cord('Collar rim stitch',path,.0007,scale(contrast,.56),'Chest',sides=4,resolution=1,roughness=.85)

    hem = Pattern([(.883,.153*room,.106,.102,0,0),(.892,.164*room,.112,.110,0,0),
                   (.914,.171*room,.118,.115,0,0),(.927,.174*room,.121,.110,0,0),(.935,.174*room,.121,.113,0,0)],.85,.0010)
    hem.model(actor,'12 Ribbed waistband',actor.smooth_paint(secondary,.19,105),cloth_weights,count=36,roughness=.83)
    for side in (-1,1):
        seam = [silhouette.near(z,side*a,.001) for z,a in [( .930,1.21),(1.006,1.16),(1.093,1.18),(1.159,1.25),(1.259,1.23),(1.330,1.25)]]
        actor.cord('Visible flat-felled side seam',seam,.0010,scale(secondary,1.3),cloth_weights,roughness=.83)
        shoulder = [silhouette.near(z,side*a,.0018) for z,a in [(1.201,1.30),(1.237,.96),(1.260,.66),(1.276,.43),(1.285,.29)]]
        actor.cord('Contrast yoke topstitch',shoulder,.00128,contrast,cloth_weights,sides=5,roughness=.72)
        for j in range(13):
            p = silhouette.near(1.203+j*.00625,side*(1.28-j*.066),.0022)
            actor.cord('Yoke lock-stitch',(p+Vector((-.001,0,-.0006)),p+Vector((.001,0,.0004))),.00029,scale(contrast,1.1),cloth_weights,
                       sides=4,resolution=1,roughness=.84)
        pocket(actor,silhouette,side,style,cloth_weights,colors)

    # Separate tape/placket follows the shell, so the thin details also bend with the rig.
    placket_heights = (.923,.988,1.067,1.157,1.243) if style=='studio' else (.923,.988,1.067,1.157,1.245,1.334,1.417)
    centerline = [silhouette.near(z,0,.0023) for z in placket_heights]
    if style in ('studio','field'):
        actor.cord('Sewn button placket',centerline,.013,secondary,cloth_weights,sides=10,resolution=5,oval=1.10,roughness=.78)
        for j in range(4 if style=='studio' else 6):
            z = .984+j*.074
            p = silhouette.near(z,0,.014)
            actor.ball('Horn button',p,(.0078,.0037,.0078),metal,cloth_weights,sides=12,rows=6,metallic=.12,roughness=.34)
            thread = [p+Vector((x,-.0041,dz)) for x,dz in [(-.002,-.0015),(.002,.0015),(.002,-.0015),(-.002,.0015)]]
            actor.cord('Button crossed thread',thread,.00040,secondary,cloth_weights,sides=4,resolution=1,roughness=.85)
    else:
        actor.cord('Coil zip with storm guard tape',centerline,.0067,secondary,cloth_weights,sides=8,resolution=5,oval=1.2,roughness=.74)
        actor.cord('Zipper coil spine',[v+Vector((0,-.0050,0)) for v in centerline],.00145,metal,cloth_weights,sides=6,resolution=5,roughness=.44,metallic=.46)
        for j in range(41):
            p = silhouette.near(.952+j*.0109,0,.0084)
            actor.cord('Interlocking zip coil',(p+Vector((-.0023,0,-.0010)),p+Vector((.0023,0,.0010))),.00065,metal,cloth_weights,
                       sides=4,resolution=1,metallic=.45,roughness=.50)
        p = silhouette.near(1.358,0,.0121)
        actor.cord('Zipper pull loop',(p+Vector((0,0,.009)),p+Vector((-.006,-.007,-.010)),p+Vector((.001,-.008,-.017)),
                   p+Vector((.007,-.004,-.008)),p+Vector((0,0,.009))),.0021,metal,'Chest',roughness=.38,metallic=.64)

    # An original enamel ginkgo badge, modeled rather than mapped from a logo.
    badge = silhouette.near(1.257,.55,.003)
    actor.ball('Ginkgo enamel pin backing',badge, (.012,.0039,.012),secondary,'Chest',sides=18,rows=7,roughness=.41)
    for j in range(7):
        t = -.90+j*.30
        points = [badge+Vector((0,-.0041,-.006)),badge+Vector((sin(t)*.005,-.0048,.001)),badge+Vector((sin(t)*.008,-.0042,.007*cos(t)))]
        actor.cord('Ginkgo raised leaf',points,.00069,metal,'Chest',sides=5,resolution=3,taper=True,metallic=.40,roughness=.37)

    jacket_pieces = [coat_shell, collar_base]
    trousers_pieces = [waist(actor,style,colors)]
    for sign,side in ((-1,'L'),(1,'R')):
        jacket_pieces.append(sleeve(actor,sign,side,style,colors))
        trousers_pieces.append(pants(actor,sign,side,style,colors))
        shoes(actor,sign,side,style,colors)

    def jacket_weights(p):
        elbow = 1-smooth(1.03,1.176,p.z)
        s = abs(p.x)
        side = 'L' if p.x<0 else 'R'
        # The shoulder weight crosses the sewn armhole. It follows the underarm slightly
        # inward, then rolls over the deltoid on the way up to the shoulder cap.
        threshold = .176 + .030*smooth(1.251,1.374,p.z) - .013*(1-smooth(1.172,1.270,p.z))
        arm = smooth(threshold-.044,threshold+.040,s)
        arm *= 1-smooth(1.357,1.398,p.z) * (1-smooth(.181,.261,s))
        weight = {name:(1-arm)*amount for name, amount in cloth_weights(p).items()}
        weight.update({'Arm.'+side:arm*(1-elbow),'Elbow.'+side:arm*elbow})
        return weight

    jacket = actor.continuous_cloth('10 Continuous fitted jacket',jacket_pieces,chest_paint,jacket_weights,.0042,.78,1)
    outer_panels(actor, jacket, style, jacket_weights, colors)
    actor.continuous_cloth('15 Continuous fitted trousers',trousers_pieces,actor.smooth_paint(trousers,.13,80),trouser_weights,.0049,.83)
    bag(actor,style,colors)


def outer_panels(actor, jacket, style, weights, colors):
    from mathutils.bvhtree import BVHTree
    secondary,contrast,_,_,_,_=colors
    mesh = jacket.data
    surface = BVHTree.FromPolygons([v.co for v in mesh.vertices], [tuple(f.vertices) for f in mesh.polygons])

    def project(x,z,pad=.0015):
        hit, *_ = surface.ray_cast(Vector((x,-.30,z)),Vector((0,1,0)),.35)
        if hit is None:
            raise ValueError(f'Garment detail outside front panel: {x}, {z}')
        return hit+Vector((0,-pad,0))

    def panel(name, rows, color, roughness=.87):
        count = 17
        verts = [project(lo+(hi-lo)*j/(count-1),z) for z,lo,hi in rows for j in range(count)]
        faces = [(i,i+1,i+count+1,i+count) for i in range(len(verts)-count) if (i+1)%count]
        return actor.mesh(name,verts,faces,actor.smooth_paint(color,.12,180),weights,roughness=roughness)

    if style == 'studio':
        vneck = [(1.238+j*.011, -.008-j*.0028, .008+j*.0028) for j in range(19)]
        panel('Ivory knit underlayer at the V-neck',vneck,tone('DFD5BC'))
        for s in (-1,1):
            binding = [project(s*end,z,.003) for z,_,end in vneck]
            actor.cord('Overlocked cardigan V-neck binding',binding,.0040,secondary,weights,sides=7,resolution=1,oval=.82,roughness=.86)
            for j in range(2, len(binding)-1,2):
                p=binding[j]+Vector((0,-.0035,0))
                actor.cord('Neck binding stitch',(p+Vector((-.001,0,-.0011)),p+Vector((.001,0,.0011))),.00039,
                           contrast,weights,sides=4,resolution=1,roughness=.85)
    elif style == 'track':
        for s in (-1,1):
            rows = [(1.185+j*.006,*sorted([s*(.076+j*.0028),s*(.081+j*.0064)])) for j in range(1,10)]
            panel('Asymmetric woven athletic chevron',rows,scale(secondary,1.3),.73)
            path=[project(s*(.078+j*.0046),1.192+j*.006,.0020) for j in range(8)]
            actor.cord('Reflective chevron piping',path,.0011,contrast,weights,sides=5,resolution=1,roughness=.62)
    elif style == 'field':
        for s in (-1,1):
            rows = [(1.226+j*.004,*sorted((s*.050,s*.131))) for j in range(6)]
            panel('Overlapping chore-jacket shoulder tabs',rows,secondary,.76)
            p = project(s*.097,1.231,.0038)
            actor.ball('Pocket flap snap',p,(.0042,.003,.0042),tone('9B8B67'),weights,sides=10,rows=6,metallic=.55,roughness=.37)


def pocket(actor, torso, side, style, weights, colors):
    secondary,contrast,trousers,weave,shadow,metal = colors
    h = 1.023 if style != 'field' else 1.177
    left_to_right = [torso.near(h+z,side*a,.0032) for z,a in [(-.050,1.02),(-.007,.94),(.049,.74)]]
    actor.cord('Welt finish',left_to_right,.0050,secondary,weights,sides=7,oval=.89,roughness=.77)
    actor.cord('Pocket bartack',[left_to_right[0]+Vector((x,-.003,z)) for x,z in [(-.004,-.003),(.003,.003)]],
               .00095,contrast,weights,sides=5,resolution=1,roughness=.8)
    if style in ('studio','field'):
        # The patch pocket's lower corner rises into its own topstitched edge.
        coords = [(h+.052,.32),(h+.053,.88),(h-.051,.89),(h-.074,.72),(h-.074,.47),(h-.054,.34)]
        rim = [torso.near(z,side*a,.0054) for z,a in coords]
        p = sum(rim,Vector())/len(rim)+Vector((0,-.003,0))
        obj = actor.mesh('Patch pocket bag',rim+[p],[(j,(j+1)%len(rim),len(rim)) for j in range(len(rim))],
                         actor.smooth_paint(secondary if style=='field' else weave,.13),weights,roughness=.79,dye=int(style!='field'))
        if obj.data.polygons[0].normal.y>0:
            obj.data.flip_normals()
        actor.cord('Double stitched patch pocket',rim+[rim[0]],.00154,scale(secondary,1.34),weights,sides=5,resolution=2,roughness=.85)


def sleeve(actor,s,side,style,colors):
    secondary,contrast,_,weave,shadow,metal=colors
    size = 1.05 if style in ('field','track') else .93 if style=='studio' else 1.0
    arm,elbow = 'Arm.'+side,'Elbow.'+side
    def weights(p):
        if p.z>1.265:
            chest = smooth(1.265,1.401,p.z)*(1-smooth(.162,.250,abs(p.x)))*.81
            return {arm:1-chest,'Chest':chest}
        return band(p.z,1.094,.081,elbow,arm)
    a = Pattern([(.882,.031*size,.032,.025,s*.220,.026),(.918,.035*size,.037,.031,s*.220,.025),
                 (.976,.043*size,.044,.040,s*.218,.016),(1.058,.048*size,.047,.043,s*.218,.009),
                 (1.122,.051*size,.052,.047,s*.216,.001),(1.198,.059*size,.058,.050,s*.213,0),
                 (1.267,.063*size,.065,.056,s*.206,0),(1.318,.061*size,.066,.055,s*.194,-.003),
                 (1.349,.051*size,.055,.050,s*.177,-.003),(1.372,.024*size,.036,.036,s*.156,-.003)],
                .88,.0024,1+s*.4)
    sleeve_form = a.model(actor,'13 Sleeve pattern '+side,actor.smooth_paint(weave,.10,74),weights,count=33,roughness=.78,dye=1)
    cuff = Pattern([(.878,.035*size,.035,.029,s*.220,.025),(.890,.037*size,.038,.031,s*.220,.025),
                    (.921,.043*size,.042,.038,s*.220,.025),(.939,.040*size,.042,.039,s*.220,.022)],.84,.0009)
    cuff.model(actor,'14 Structured cuff '+side,actor.smooth_paint(secondary,.15,180),elbow,count=30,roughness=.87)
    for j in range(0,32,2):
        points = [cuff.near(z,j*2*pi/32,.00075) for z in (.883,.903,.924)]
        actor.cord('Cuff knit channel',points,.00057,scale(secondary,1.27),elbow,sides=4,resolution=1,roughness=.88)
    stitch = [a.near(z,s*1.24,.0018) for z in (.933,.984,1.053,1.113,1.183,1.244,1.305,1.354)]
    actor.cord('Sleeve topstitch',stitch,.00125,scale(secondary,1.45),weights,sides=5,roughness=.84)
    if style in ('courier','track'):
        stripe_by_style = 2 if style=='track' else 1
        for row in range(stripe_by_style):
            stripe = [a.near(z,s*(1.34+row*.18),.0021) for z in (1.112,1.168,1.24,1.306,1.35)]
            actor.cord('Woven sleeve stripe',stripe,.0027,contrast,weights,sides=5,oval=.60,roughness=.76)
    return sleeve_form


def waist(actor,style,colors):
    _,contrast,trousers,_,_,_ = colors
    z = Pattern([(.797,.121,.076,.080,0,0),(.823,.150,.096,.106,0,-.001),
                 (.876,.174,.103,.104,0,-.002),(.923,.163,.097,.099,0,-.002),
                 (.952,.153,.090,.091,0,0)],.86,.0018)
    def weights(p):
        amount = (1-smooth(.80,.902,p.z))*smooth(.035,.125,abs(p.x))
        return {'Hips':1-amount, 'Thigh.L' if p.x<0 else 'Thigh.R':amount}
    return z.model(actor,'15 Trouser seat pattern',actor.smooth_paint(trousers,.127,79),weights,count=40,roughness=.86)


def trouser_weights(point):
    side = 'L' if point.x < 0 else 'R'
    knee = 1 - smooth(.367, .579, point.z)
    waistband = smooth(.731, .939, point.z)
    # The crotch is one continuous mesh. Both legs must fade into the pelvis
    # across its centre so an edge spanning the centre cannot span two moving thighs.
    crotch = (1 - smooth(.015, .076, abs(point.x))) * smooth(.662, .755, point.z)
    hips = waistband + (1 - waistband) * crotch
    return {'Hips': hips, 'Thigh.' + side: (1 - hips) * (1 - knee),
            'Knee.' + side: (1 - hips) * knee}


def pants(actor,s,side,style,colors):
    secondary,contrast,trousers,_,shadow,_ = colors
    width = {'courier':1,'studio':1.12,'field':1.08,'track':.94}[style]
    a = Pattern([(.098,.050*width,.046,.038,s*.113,.004),(.123,.053*width,.049,.044,s*.113,.002),
                 (.160,.054*width,.054,.051,s*.112,.0),(.241,.061*width,.060,.060,s*.114,-.010),
                 (.352,.064*width,.064,.057,s*.114,-.011),(.448,.070*width,.068,.061,s*.112,.004),
                 (.501,.075*width,.075,.065,s*.112,.010),(.583,.079*width,.080,.078,s*.111,.001),
                 (.661,.083*width,.088,.086,s*.111,0),(.743,.094*width,.093,.096,s*.107,0),
                 (.832,.090*width,.096,.101,s*.104,0),(.908,.071*width,.091,.089,s*.100,-.002)],.84,.0034,s)
    def weave(p,i):
        highlight = .5+.5*cos(p.x*122 + s*1.6)*cos(3.47+p.y*24)
        return scale(trousers,.83+highlight*.34 + noise_vector(p*680)[0]*.10)
    leg_form = a.model(actor,'16 Shaped trouser-leg pattern '+side,weave,trouser_weights,count=36,roughness=.84)
    for j in (1.47,-1.42):
        p = [a.near(z,j*s,.0018) for z in (.112,.172,.304,.472,.596,.719,.834)]
        actor.cord('Trouser twill welt',p,.00113,scale(trousers,1.34),trouser_weights,sides=5,resolution=3,roughness=.88)
    hem = [a.near(.128,2*pi*j/36,.0016) for j in range(37)]
    actor.cord('Folded trouser hem',hem,.0020,scale(trousers,.78),trouser_weights,sides=5,resolution=1,roughness=.86)
    return leg_form


def shoes(actor,s,side,style,colors):
    secondary,contrast,trousers,weave,shadow,metal = colors
    foot = 'Foot.'+side
    cx = s*.112
    outsole = Pattern([(.009,.059,.130,.057,cx,.040),(.012,.066,.135,.064,cx,.039),
                       (.025,.069,.136,.065,cx,.039),(.030,.067,.132,.063,cx,.040)],.69,.0007)
    outsole.model(actor,'17 Rubber outsole '+side,actor.smooth_paint(shadow,.18,75),foot,count=32,roughness=.86)
    mid = Pattern([(.025,.068,.135,.065,cx,.038),(.029,.069,.136,.065,cx,.038),
                   (.044,.067,.130,.063,cx,.040),(.050,.062,.125,.059,cx,.040)],.72,.0004)
    mid.model(actor,'18 Laminated foam midsole '+side,actor.smooth_paint(tone('DBD3BE'),.08,93),foot,count=32,roughness=.78)
    for j in range(12):
        for k in (-1,1):
            phi = k*(.36+j*.192)
            p = outsole.near(.019,phi,.0018)
            actor.cord('Side tread siping', [p+Vector((0,0,-.0056)),p+Vector((s*.001,.001,.004))],.00126,scale(shadow,.64),foot,
                       sides=4,resolution=1,roughness=.83)
    top = Pattern([(.043,.061,.126,.055,cx,.041),(.057,.059,.120,.054,cx,.043),
                   (.076,.056,.099,.054,cx,.030),(.101,.048,.076,.052,cx,.013),
                   (.122,.043,.046,.042,cx,.006),(.130,.041,.036,.042,cx,.003)],.75,.0010)
    shoe_color = tone('637D76' if style=='courier' else '8B7868' if style=='field' else 'B0A99C' if style=='studio' else '566963')
    top.model(actor,'19 Canvas sneaker upper '+side,actor.smooth_paint(shoe_color,.19,102),foot,count=36,roughness=.81)
    for j in (-1,1):
        stripe = [top.near(z,j*a,.0027) for z,a in [(.054,2.25),(.095,1.75),(.097,1.27),(.066,.66)]]
        actor.cord('Suede sneaker overlay stitch',stripe,.0020,contrast,foot,sides=6,roughness=.76)
    for j in range(5):
        z = .088+j*.0066
        path = [top.near(z-.001,-.46,.003),top.near(z+.002,0,.006),top.near(z+.004,.46,.003)]
        actor.cord('Woven shoelace',path,.0020,tone('D6CDBA'),foot,sides=6,resolution=4,roughness=.90)
    for j in (-1,1):
        p = top.near(.120,j*.37,.006)
        bows = [p,p+Vector((j*.019,-.012,.008)),p+Vector((j*.016,.009,.007)),p]
        actor.cord('Shoe lace bow loop',bows,.0016,tone('D6CDBA'),foot,sides=6,resolution=3,roughness=.91)


def bag(actor,style,colors):
    secondary,contrast,trousers,weave,shadow,metal = colors
    messenger = style=='studio'
    shell = tone(actor.spec['bag'])
    strap = scale(shell,.51)
    widths = .154 if not messenger else .160
    pivot_z = 1.18 if not messenger else 1.031
    cx = 0 if not messenger else .094
    volume=Pattern([(pivot_z-.192,widths*.70,.043,.077,cx,-.147),(pivot_z-.172,widths*.93,.060,.084,cx,-.152),
                    (pivot_z-.132,widths,.063,.098,cx,-.155),(pivot_z+.001,widths,.061,.104,cx,-.157),
                    (pivot_z+.101,widths*.96,.052,.097,cx,-.150),(pivot_z+.144,widths*.82,.032,.073,cx,-.146),
                    (pivot_z+.158,widths*.57,.026,.051,cx,-.145)],.52,.0011)
    volume.model(actor,'20 Reinforced canvas bag',actor.smooth_paint(shell,.14,83),'Pack',count=40,pack=True,roughness=.80)
    seam = [volume.near(pivot_z+z,a,.003) for z,a in [(-.145,2.54),(-.13,3.12),(-.083,3.75),(.061,3.72),(.122,3.46),(.133,3.1),(.102,2.80),(.046,2.56),(-.145,2.54)]]
    actor.cord('Bag piping',seam,.0028,strap,'Pack',sides=7,resolution=3,pack=True,roughness=.81)
    zipper = [volume.near(pivot_z+z,a,.006) for z,a in [(.037,3.77),(.051,3.48),(.060,3.10),(.053,2.75),(.040,2.52)]]
    actor.cord('Reverse zip pocket',zipper,.0033,scale(strap,.58),'Pack',sides=6,resolution=4,pack=True,roughness=.65)
    p = zipper[-1]
    actor.cord('Zip knotted pull', [p,p+Vector((.003,.008,-.012)),p+Vector((.002,.012,-.032)),p+Vector((.010,.006,-.037))],
               .0031,metal,'Pack',sides=6,resolution=4,pack=True,roughness=.48,metallic=.26)
    handle_path = [(cx-.046,.153,pivot_z+.140),(cx-.034,.157,pivot_z+.188),(cx+.030,.157,pivot_z+.190),(cx+.046,.153,pivot_z+.140)]
    actor.cord('Canvas grab handle',handle_path,.0067,strap,'Pack',sides=8,resolution=7,pack=True,oval=.78,roughness=.84)
    badge = volume.near(pivot_z-.082,pi,.005)
    actor.ball('Bag woven patch',badge,(.029,.004,.014),weave,'Pack',sides=16,rows=7,pack=True,roughness=.79)
    for j in range(3):
        base = badge+Vector((-.013+j*.012,.004,-.004))
        mark = [base,base+Vector((.004,.001,.009)),base+Vector((.008,0,0))]
        actor.cord('Bag embroidery',mark,.0012,shell,'Pack',sides=4,resolution=2,pack=True,roughness=.95)
    if messenger:
        paths = [[(-.125,.097,1.208),(-.146,.024,1.389),(-.141,-.032,1.377),(-.112,-.103,1.311),
                  (-.061,-.125,1.208),(.021,-.122,1.117),(.130,-.076,1.001),(.227,.039,.972),(.186,.145,.932)]]
    else:
        paths = [[(s*.130,.150,1.177),(s*.137,.083,1.350),(s*.135,.025,1.389),(s*.133,-.043,1.382),
                  (s*.130,-.079,1.346),(s*.127,-.108,1.278),(s*.123,-.110,1.198),
                  (s*.125,-.102,1.120),(s*.155,-.064,1.045),(s*.163,.079,1.029),(s*.149,.148,1.017)] for s in (-1,1)]
    for path in paths:
        actor.cord('Shoulder webbing',path,.0151,strap,'Chest',sides=9,resolution=4,oval=.41,pack=True,roughness=.91)
        for shift in (-.0092,.0092):
            edge = [Vector(p)+Vector((shift,-.004,0)) for p in path[2:-1]]
            actor.cord('Webbing edge stitch',edge,.00081,scale(shell,1.12),'Chest',sides=4,resolution=4,pack=True,roughness=.92)
        p = Vector(path[5])+Vector((0,-.010,-.009))
        actor.cord('Adjuster buckle',[p+Vector((x,0,z)) for x,z in [(-.014,-.009),(-.014,.009),(.014,.009),(.014,-.009),(-.014,-.009)]],
                   .0015,metal,'Chest',sides=6,resolution=1,pack=True,roughness=.39,metallic=.52)
