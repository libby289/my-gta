"""Huancui west entrance. Metres, +X screen right from the road, +Y into campus.
Run this file (not build.py) in background Blender for a west-only replacement.
"""
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from gate_mesh import Gate, HERE, OUT, PORTAL, guid, materials, meta, refs, write


DECK = .081
CONCRETE = OUT / 'HuancuiConcrete.mat'
ALBEDO = OUT.parent / 'Civil/Stone_Albedo.png'
NORMAL = OUT.parent / 'Roads/RoadGranite_Normal.png'
# The quieter stone texture is already warm. Compensate its tint rather than
# multiplying it by the darker tint used with the old white mineral aggregate.
TINT = (.958, .965, 1)
BUMP = .14


def palette_west():
    # Bind the already-authored finishes in Perimeter.blend without running palette(),
    # which publishes shared materials. A full build has already populated these keys.
    for prefix, folder, keys in (
        ('Danxia', PORTAL, 'Alloy Ashlar Basalt Enamel Flame Gilt Glass Ochre Opal Road Shadow Transom'),
        ('Gate', OUT, 'Garnet Grey Iron Leaves Sign'),
    ):
        for key in keys.split():
            name = prefix + key
            materials[key] = bpy.data.materials[name]
            refs[name] = guid(folder / (name + '.mat'))
    mat = bpy.data.materials.get(CONCRETE.stem)
    if mat is None:
        mat = materials['Ashlar'].copy()
        mat.name = CONCRETE.stem
    # Refresh the existing west-only node tree on incremental exports as well.
    mat.diffuse_color = (*(v ** 2.2 for v in TINT), 1)
    mat.roughness = .79
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    mix = next(n for n in nodes if n.type == 'MIX_RGB')
    mix.inputs[1].default_value = mat.diffuse_color
    bsdf = nodes['Principled BSDF']
    bsdf.inputs['Roughness'].default_value = mat.roughness
    albedo = mix.inputs[2].links[0].from_node
    normal = nodes.get('West normal')
    if normal is None:
        normal = nodes.new('ShaderNodeNormalMap')
        normal.name = 'West normal'
        normal.location = (-310, -130)
        tex = nodes.new('ShaderNodeTexImage')
        tex.location = (-660, -130)
        links.new(tex.outputs['Color'], normal.inputs['Color'])
        links.new(normal.outputs['Normal'], bsdf.inputs['Normal'])
    normal.inputs['Strength'].default_value = BUMP
    for node, path in ((albedo, ALBEDO), (normal.inputs['Color'].links[0].from_node, NORMAL)):
        image = bpy.data.images.load(str(path), check_existing=True)
        if path == NORMAL:
            image.colorspace_settings.name = 'Non-Color'
        if not image.packed_file:
            image.pack()
        node.image = image
    materials['Concrete'] = mat


def publish_concrete():
    # Only the west gate needs this low-sheen non-paver finish. Reuse the existing
    # aggregate and normal textures; no copies, no changes to shared assets.
    roads = OUT.parent / 'Roads'
    text = (roads / 'RoadGranite.mat').read_text('utf8')
    text = text.replace('m_Name: RoadGranite', 'm_Name: HuancuiConcrete')
    text = text.replace(guid(roads / 'RoadGranite_Albedo.png'), guid(ALBEDO))
    text = text.replace('_Smoothness: 0.28', '_Smoothness: 0.21').replace('_BumpScale: 1', f'_BumpScale: {BUMP}')
    tint = '{r: %s, g: %s, b: %s, a: 1}' % TINT
    for key in ('_Color', '_BaseColor'):
        text = text.replace(key + ': {r: 1, g: 1, b: 1, a: 1}', key + ': ' + tint)
    assert '_NORMALMAP' in text and guid(NORMAL) in text and text.count(guid(ALBEDO)) == 2
    if not CONCRETE.exists() or CONCRETE.read_text('utf8') != text:
        meta(CONCRETE, 'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000')
        write(CONCRETE, text)
    refs[CONCRETE.stem] = guid(CONCRETE)


class Huancui(Gate):
    def object(self, label, parts, collection):
        obj = super().object(label, parts, collection)
        data = obj.data
        slot = data.materials.find(CONCRETE.stem)
        if slot >= 0:
            # Vary the aggregate phase and angle across individual pours, keeping
            # it continuous along each panel. The saw cuts separate the UV islands.
            uv = data.uv_layers.active.data
            for p in data.polygons:
                if p.material_index != slot:
                    continue
                a = .19 + 1.17 * (p.index % 13)
                ca, sa = math.cos(a), math.sin(a)
                scale = 3.56 + .16 * (p.index % 7)
                for loop in p.loop_indices:
                    x, y, _ = data.vertices[data.loops[loop].vertex_index].co
                    uv[loop].uv = ((ca*x - sa*y) / scale, (sa*x + ca*y) / scale)
        return obj

    def publish(self, offset):
        publish_concrete()
        super().publish(offset)
        # The side-gate importer defaults to no tangents. Only this apron uses a normal map.
        path = OUT / 'Huancui.fbx.meta'
        text = path.read_text('utf8').replace('tangentImportMode: 2', 'tangentImportMode: 3')
        assert 'tangentImportMode: 3' in text
        write(path, text)


def apron(g):
    g.group = 'W01 | Cast concrete fan and recessed saw cuts'
    # The curb turns at the junction. Coordinates read from CampusRoadNetwork in
    # the inverse West frame (90.65 degrees). The buried road has tops at .024,
    # .045, .059 m. Begin the small bevel on the asphalt side of the curb.
    edge = [(-15.6, -34.32), (-9.6, -32.86), (-4.252, -31.57), (0, -30.12),
            (4.352, -28.323), (9.45, -26.06), (14.3, -23.91)]
    def row(y, left, right, slope=0, shift=0):
        return [(x, y + slope*x) for x in (left, left*.643, left*.326, shift,
                                           right*.326, right*.643, right)]
    rows = [[(x, y - .085) for x,y in edge], row(-26.4, -11.55, 10.93, .29),
            row(-22.22, -9.97, 10.05, .181), row(-18.1, -9.72, 9.74, .083),
            row(-14.17, -9.72, 9.72), row(-10.15, -9.72, 9.72),
            row(-6.08, -9.72, 9.72), row(-2.11, -9.72, 9.72),
            row(1.83, -9.72, 9.72), row(5.37, -7.19, 6.65, 0, -.19),
            [(x, 8.46) for x in (-6.94,-4.37,-3.61,-.43,2.92,3.5,6.19)]]
    # Matching boundary positions. No coplanar lines, extra asphalt slab, brick
    # sidewalk or per-panel collider. Each joint is cut into the surface itself.
    for j, (before, after) in enumerate(zip(rows, rows[1:])):
        for i in range(6):
            corners = [Vector(q) for q in (before[i], before[i+1], after[i+1], after[i])]
            def ring(inset, depth):
                points = []
                for k, p in enumerate(corners):
                    delta = (corners[k-1]-p).normalized() + (corners[(k+1)%4]-p).normalized()
                    points.append((*(p + inset*delta), DECK - depth))
                return points
            last = ring(0, .006)
            for inset, depth, mat in [(.005, .0045, 'Road'), (.012, 0, 'Grey')]:
                top = ring(inset, depth)
                g.mesh(mat, last+top, [(k,(k+1)%4,4+(k+1)%4,4+k) for k in range(4)])
                last = top
            g.mesh('Concrete', last, [(0,1,2,3)])
    def connect(a, b):
        for i in range(len(a)-1):
            g.mesh('Concrete', [a[i],a[i+1],b[i+1],b[i]], [(0,1,2,3)])
    toe = [(x,y-.47,.038) for x,y in edge]
    back = [(x,9.92, .044 if -4.0 < x < 3.3 else .075) for x,_ in rows[-1]]
    grid = [[(*p, DECK-.006) for p in q] for q in rows]
    # Smooth apron for feet and wheel contacts. Never collide with individual saw cuts.
    g.deck = [toe] + [[(*p, DECK) for p in q] for q in rows] + [back]
    connect(toe, grid[0]); connect(grid[-1], back)
    outline = toe + [q[-1] for q in grid] + back[::-1] + [q[0] for q in grid[::-1]]
    for a,b in zip(outline, outline[1:]+outline[:1]):
        g.mesh('Grey', [a, (*a[:2],-.012), (*b[:2],-.012), b], [(0,1,2,3)])


class Face:
    """U increases left to right as seen from the road. Positive D faces the viewer."""
    def __init__(self, g, xy, angle=0):
        self.g, self.xy, self.angle = g, Vector(xy), angle
        self.rot = Matrix.Rotation(angle, 3, 'Z')
        self.u = Vector((math.cos(angle), math.sin(angle)))
        self.normal = Vector((self.u.y, -self.u.x))

    def at(self, u, d):
        return self.xy + self.u*u + self.normal*d

    def box(self, mat, u,d,z,w,t,h, cut=0):
        self.g.box(mat, *self.at(u,d), z,w,t,h,cut,self.rot)

    def text(self, body, mat, u,d,z,w,h):
        self.g.letters(body,mat,*self.at(u,d),z,w,h,.011,self.angle)

    def plate(self, mat, shape, d, thickness=.009):
        # A solid with its outward normal pointing to the street, not two decals.
        def ring(v): return [(*self.at(u,v),z) for u,z in shape]
        self.g.prism(mat, ring(d), ring(d+thickness))


def rail(g, start, end, panels, median=False, skip_first=False):
    a,b = Vector(start),Vector(end)
    length = (b-a).length
    frame = Face(g, (a+b)*.5, math.atan2((b-a).y, (b-a).x))
    top = .805 if median else 1.183
    for i in range(int(skip_first), panels+1):
        u = length*(i/panels-.5)
        x,y = frame.at(u,0)
        frame.box('Basalt',u,0,.123,.218,.388,.084,.038)
        frame.box('Enamel',u,0,(top+.16)/2,.068,.073,top-.16,.008)
        frame.box('Sign',u,0,.262,.073,.078,.105)
        g.turn('Enamel',x,y,[(top-.06,.044),(top+.016,.044),(top+.03,.056),
                               (top+.071,.039),(top+.082,.012)],10)
    for z in (.269,top-.057):
        frame.box('Enamel',0,0,z,length,.049,.051)
    count = max(2, round(length/.149/panels))
    for k in range(panels):
        for i in range(1,count):
            u = length*((k+i/count)/panels-.5)
            frame.box('Enamel',u,0,(top+.21)*.5,.028,.029,top-.326)
            if not median and i%3==1:
                frame.box('Sign',u,0,.416,.032,.034,.149)
        if median:
            frame.box('Sign',length*((k+.5)/panels-.5),0,.528,length/panels-.072,.045,.162)
    g.wall('Median rail' if median else 'Pedestrian railing',start,end,top+.064,.117 if median else .19)
    return frame, length


def banner(g, f):
    # A stretched cloth with a loose lower hem. Deform the gold letters with
    # the cloth, rather than standing rigid glyphs proud of the folds.
    w, h = 5.89, .788
    def deform(u,z):
        t = u/w+.5
        load = max(0, 4*t*(1-t))
        ripple = math.sin(7.2*u + z*1.7) + .33*math.cos(13*u-z*2.6)
        return .021*load + ripple*.008, -.065*load + .008*math.sin(5.8*u)
    def point(u, d, z):
        ripple, sag = deform(u,z)
        return (*f.at(u, d+ripple), z+sag)
    bottom = .358
    n=80
    # Front/back and folded-over edges share one continuous silhouette.
    for d,flip in ((.12,False),(.107,True)):
        levels = (bottom,bottom+.016,bottom+h-.016,bottom+h)
        for j,(lo,hi) in enumerate(zip(levels,levels[1:])):
            verts = [point(w*(i/n-.5), d,z) for i in range(n+1) for z in (lo,hi)]
            quads = [(i,i+2,i+3,i+1) for i in range(0,2*n,2)]
            g.mesh('Garnet' if j==1 else 'Flame', verts,[q[::-1] if flip else q for q in quads],True)
    for z in (bottom,bottom+h):
        verts = [point(w*(i/n-.5),d,z) for i in range(n+1) for d in (.107,.12)]
        quads=[(i,i+2,i+3,i+1) for i in range(0,2*n,2)]
        g.mesh('Garnet',verts,[q[::-1] if z>bottom else q for q in quads],True)
    for sign in (-1,1):
        f.box('Flame',sign*w/2,.114,bottom+h/2,.024,.031,h)
        for z in (bottom+.053,bottom+h-.053):
            p = point(sign*(w/2-.068),.127,z)
            g.bar('Alloy',p,(*f.at(sign*(w/2+.14),.01),z+.008),.014)
            g.box('Gilt',*p,.063,.019,.059,.009,f.rot)
    f.text('文明出行  注意安全','Gilt',0,.133,.756,5.36,.488)
    for v in g.parts[g.group][-1][1]:
        u = (v.xy-f.xy).dot(f.u)
        off,sag = deform(u,v.z)
        v.xy += f.normal*off
        v.z += sag


def direction_sign(g,f):
    w,h,z=5.14,.947,.728
    f.box('Alloy',0,.087,z,w,.081,h,.021)
    f.box('Sign',0,.134,z,w-.033,.026,h-.034,.01)
    for s in (-1,1):
        f.box('Enamel',0,.15,z+s*(h/2-.047),w-.09,.009,.015)
        f.box('Enamel',s*(w/2-.047),.15,z,.015,.009,h-.09)
        for dz in (-.32,.32):
            f.box('Alloy',s*(w/2-.095),.154,z+dz,.039,.014,.039,.006)
        f.box('Grey',0,.039,z+s*.244,w-.14,.046,.056)
    f.text('临时车辆出入口(西门)','Enamel',0,.155,.904,4.608,.344)
    # Counterclockwise in (U,Z). The tip must have the lowest local and world X.
    f.plate('Enamel',[(-1.92,.527),(-1.29,.367),(-1.29,.457),(1.82,.457),
                      (1.82,.597),(-1.29,.597),(-1.29,.687)],.149)


def railings(g):
    g.group='W02 | White enamel splays and blue median rail'
    for s in (-1,1):
        knee = (s*4.69, -4.14)
        rail(g,(s*4.69,-.54),knee,2)
        rail(g,knee,(s*9.36,-13.11),5,skip_first=True)
    rail(g,(0,-2.995),(0,-13.17),5,median=True)
    # Hazard endboard and diagonal strips clipped to a rectangular face.
    f = Face(g,(0,-13.17))
    f.box('Alloy',0,.067,.482,.47,.084,.774,.025)
    f.box('Iron',0,.112,.482,.436,.023,.735)
    for i in range(-2,5):
        a=i*.223+.133
        outline=[(-.206,.126),(.206,.126),(.206,.839),(-.206,.839)]
        for intercept,side in ((a,1),(a+.114,-1)):
            clipped=[]
            for p,q in zip(outline,outline[1:]+outline[:1]):
                u,v = [side*(z-x-intercept) for x,z in (p,q)]
                if u>=0: clipped.append(p)
                if u*v<0: clipped.append(tuple(x+(y-x)*u/(u-v) for x,y in zip(p,q)))
            outline=clipped
        if len(outline)>2: f.plate('Ochre',outline,.124)
    g.fixture('Median reflector',0,-13.236,.473,.472,.16,.807)
    tilt = math.atan2(8.97,4.67)
    g.group='W03 | Westbound safety banner and eyelets'
    banner(g,Face(g,(-7.025,-8.625),tilt))
    g.group='W04 | Temporary vehicle sign and left arrow'
    direction_sign(g,Face(g,(7.025,-8.625),-tilt))


def kiosk(g,x,y,width,depth,roof,main):
    # The frame is 26–37 mm folded stainless sheet, not a white concrete grid.
    # Dark sill, recessed wraparound glass, door returns, thin overhanging drip edge.
    base = .158 if main else .11
    sill = 1.056 if main else .955
    cap = roof-.118
    g.box('Basalt',x,y,base,width+.087,depth+.096,.152,.052)
    g.box('Shadow',x,y,base+.074,width+.044,depth+.052,.062,.025)
    g.box('Alloy',x,y,(base+.098+sill)*.5,width,depth,sill-base-.098,.038)
    g.box('Iron',x,y,(sill+cap)*.5,width-.052,depth-.052,cap-sill,.023)
    g.box('Shadow',x,y,sill,width+.078,depth+.078,.057,.023)
    g.box('Alloy',x,y,sill+.015,width+.097,depth+.097,.019,.027)
    for sx in (-1,1):
        for sy in (-1,1):
            g.turn('Alloy',x+sx*(width*.5-.026),y+sy*(depth*.5-.026),
                   [(base+.081,.042),(cap+.014,.042)],12)
    for angle,span,dist in [(0,width,depth),(math.pi,width,depth),
                            (math.pi/2,depth,width),(-math.pi/2,depth,width)]:
        f=Face(g,(x+math.sin(angle)*dist/2,y-math.cos(angle)*dist/2),angle)
        side = span==depth
        steps = 3 if side and main else 2 if side else 1
        for j in range(steps):
            pitch=(span-.087)/steps
            u=(j+.5-steps*.5)*pitch
            # Narrow shaded transom and a single uninterrupted front pane.
            f.box('Shadow',u,-.023,cap-.135,pitch-.035,.016,.194)
            f.box('Alloy',u,-.004,cap-.246,pitch,.03,.024)
            f.box('Glass',u,-.011,cap-.208,pitch-.041,.014,.03)
            for dz in (0,.023):
                f.box('Grey',u,.004,base+.161+dz,pitch-.065,.011,.007)
            if j:
                f.box('Alloy',u-pitch/2,-.002,(sill+cap)*.5,.028,.043,cap-sill)
                f.box('Grey',u-pitch/2,.004,(sill+base+.095)*.5,.013,.011,sill-base-.1)
            if side and j==0:
                for k in range(5): f.box('Shadow',u,.003,.524+k*.024,pitch*.51,.011,.011)
            if side and j==steps-1:
                for s in (-1,1):
                    f.box('Alloy',u+s*(pitch/2-.043),.014,1.19,.028,.035,1.92)
                    f.box('Alloy',u+.21,.054,1.289+s*.112,.032,.082,.029)
                f.box('Alloy',u+.21,.094,1.289,.026,.028,.252,.01)
            elif side:
                f.box('Alloy',u,.056,sill+.011,pitch-.06,.147,.021)
            else:
                f.box('Alloy',u,.011,sill+.336,pitch-.048,.022,.018)
                f.box('Shadow',u,.018,.955,pitch-.11,.014,.023)
        if angle==0 and main:
            # A small louvred intercom set into the metal apron.
            f.box('Basalt',-.342,.012,.78,.167,.032,.223,.011)
            for i in range(5): f.box('Iron',-.342,.033,.793+.011*i,.108,.014,.005)
            f.box('Alloy',-.342,.037,.731,.058,.027,.032,.01)
    over=.326 if main else .222
    g.box('Shadow',x,y,cap+.011,width+over,depth+over,.057,.032)
    g.box('Alloy',x,y,roof-.045,width+over+.043,depth+over+.046,.083,.038)
    g.box('Basalt',x,y,roof+.005,width+over+.059,depth+over+.064,.019,.042)
    g.box('Alloy',x,y,roof+.021,width+over-.045,depth+over-.05,.018,.036)
    g.box('Opal',x,y-depth*.5-over*.29,cap-.024,width*.72,.049,.022)
    g.lamp(x,y-depth*.5-.32,cap-.055)
    g.fixture('Porter lodge',x,y,roof*.5,width+.058,depth+.058,roof)


def controls(g):
    g.group='W05 | Narrow stainless island, front light and booth'
    g.box('Grey',0,-.754,.137,1.607,4.471,.169,.32)
    g.box('Ashlar',0,-.754,.213,1.57,4.425,.058,.302)
    g.fixture('Low refuge island',0,-.754,.121,1.586,4.424,.242)
    kiosk(g,0,-.48,1.192,2.608,2.68,True)
    g.group='W06 | Raised booms, cabinets, reader heads and rubber humps'
    for s in (-1,1):
        x,y=s*.921,-2.32
        g.box('Iron',x,y,.142,.318,.451,.134,.029)
        g.box('Ochre',x,y,.702,.286,.393,1.094,.03)
        g.box('Shadow',x,y,1.102,.297,.406,.346,.024)
        g.box('Alloy',x,y,1.287,.311,.421,.032,.024)
        g.box('Iron',x,y-.204,.68,.221,.021,.289)
        g.box('Opal',x,y-.218,.746,.153,.014,.032)
        g.box('Glass',x,y-.219,.65,.082,.017,.071)
        for i in range(4): g.box('Iron',x,y-.2,.29+.026*i,.16,.013,.013)
        g.fixture('Boom cabinet',x,y,.649,.312,.445,1.297)
        # Near-vertical lifting arms: even at the tips they remain over the refuge
        # margin. No physics shape on the arm or on the rubber strips below.
        pivot=Vector((x+s*.098,y-.268,1.115))
        axis=Vector((s*.107,0,.99426)).normalized()
        rot=Matrix.Rotation(math.asin(axis.x),3,'Y')
        g.box('Iron',*(pivot-axis*.127),.147,.112,.447,.017,rot)
        g.box('Alloy',*(pivot+Vector((0,-.076,0))),.097,.059,.097,.024)
        for k in range(9):
            g.box('Enamel' if k%2==0 else 'Flame',*(pivot+axis*(.091+(k+.5)*.338)),
                  .083,.052,.338,.007,rot)
        g.box('Iron',*(pivot+axis*3.164),.09,.063,.063,.009,rot)
        # Interlocking, curved speed cushion modules, chamfered ends and bolt heads.
        profile=[(-.209,.078),(.209,.078),(.205,.087),(.154,.103),(.086,.118),
                 (0,.124),(-.086,.118),(-.154,.103),(-.205,.087)]
        for i in range(13):
            u=s*(.294+i*.332)
            def face(q): return [(q,-4.732+v,z) for v,z in profile]
            g.prism('Iron' if i%2==0 else 'Ochre',face(u-.165),face(u+.165))
            if i%2==0:
                for v in (-.11,.11): g.turn('Grey',u+v,-4.732,[(.119,.02),(.126,.017)],8)
            else:
                for v in (-.13,.13): g.box('Gilt',u,-4.732+v,.109,.175,.034,.011,.005)


def post(g,x):
    w,d,h=.374,.454,2.456
    g.box('Basalt',x,0,(h+.068)/2,w,d,h-.068,.026)
    g.box('Shadow',x,0,.183,w+.041,d+.049,.241,.023)
    for z in (.327,.867,1.402,1.937,2.358):
        g.box('Iron',x,0,z,w+.004,d+.005,.011,.025)
    g.box('Iron',x,0,h-.021,w+.023,d+.028,.044,.023)
    g.box('Basalt',x,0,h+.031,w+.069,d+.074,.066,.027)
    g.fixture('Basalt pier',x,0,1.26,w+.045,d+.05,2.52)


def grille(g,a,b,recess=0,wicket=False):
    span=b-a
    bottom=.157 if wicket else .139
    h=2.058 if wicket else 2.26
    pitch=round(span/.108)
    for i in range(pitch+1):
        end = i in (0,pitch)
        x=a+span*i/pitch
        t=.054 if end else .023
        g.box('Iron',x,recess,(bottom+h)*.5,t,t,h-bottom)
    for z in (bottom+.042,.793,.901,h-.179,h-.047):
        g.box('Iron',(a+b)/2,recess,z,span,.067,.042 if z>.905 else .033)
    if wicket:
        for z in (.36,1.778):
            g.turn('Alloy',b,recess-.05,[(z-.089,.021),(z+.089,.021)],10)
        g.box('Shadow',a+.126,recess-.03,1.082,.201,.06,.209,.012)
        g.box('Alloy',a+.139,recess-.115,1.098,.184,.039,.026,.008)
        g.box('Alloy',a+.073,recess-.084,1.088,.037,.087,.054,.008)
        g.box('Flame',(a+b)/2,recess-.057,1.523,.752,.051,.296,.021)
        g.letters('小心车辆','Gilt',(a+b)/2,recess-.089,1.523,.635,.147,.012)
    else:
        for z in (.397,1.737):
            g.box('Shadow',a+.061,recess-.041,z,.207,.057,.071)
    g.wall('Pedestrian wicket' if wicket else 'Iron leaf',(a,recess),(b,recess),h,.103)


def gates(g):
    g.group='W07 | Basalt gate posts, dense grilles and folded leaves'
    for s in (-1,1):
        post(g,s*10.1); post(g,s*5.375)
        for j in range(3):
            x=s*(5.112-.13*j)
            for k in range(19):
                w=.051 if k in (0,18) else .024
                g.box('Iron',x,.073+.108*k,1.185,w,w,2.112)
            for z in (.193,.802,.908,2.049,2.196): g.box('Iron',x,1.045,z,.057,1.994,.042)
            for z in (.455,1.736):
                g.box('Shadow',x+s*.055,.078 if j%2==0 else 2.015,z,.151,.081,.098,.013)
            g.box('Basalt',x,1.879,.143,.059,.143,.127,.021)
        g.fixture('Stacked iron leaves',s*4.986,1.05,1.13,.41,2.105,2.26)
    grille(g,-9.891,-7.74); grille(g,-7.688,-5.582)
    grille(g,5.583,6.086); grille(g,7.38,8.239)
    # Blue pedestrian marker faces outward, with a white walking figure above the text.
    x=-5.38
    g.box('Alloy',x,-.259,1.45,.374,.052,1.447,.017)
    g.box('Sign',x,-.297,1.45,.352,.029,1.426,.012)
    for j,ch in enumerate('行人通道'):
        g.letters(ch,'Enamel',x,-.318,1.649-j*.253,.207,.198,.011)
    g.box('Enamel',x+.017,-.321,2.069,.064,.016,.064,.008)
    for a,b in [((0,2.02),(-.022,1.917)),((0,2.006),(-.079,1.941)),
                ((0,2.006),(.085,1.945)),((-.022,1.917),(-.098,1.83)),
                ((-.022,1.917),(.069,1.822))]:
        g.bar('Enamel',(x+a[0],-.32,a[1]),(x+b[0],-.32,b[1]),.022)
    g.group='W08 | Framed wicket and return wall'
    grille(g,6.186,7.283,-.063,True)
    for x in (6.132,7.333): g.box('Iron',x,0,1.18,.074,.116,2.18)
    g.box('Iron',6.73,0,2.122,1.24,.119,.079)
    for i in range(9): g.box('Iron',6.233+i*.125,0,2.201,.024,.027,.119)
    g.box('Iron',6.73,0,2.244,1.222,.064,.041)
    g.box('Ochre',7.813,-.079,1.246,.489,.053,.294,.017)
    g.letters('慢行','Iron',7.813,-.113,1.249,.339,.153,.011)
    g.box('Grey',9.084,.074,.849,1.676,.375,1.644,.027)
    for z in (.331,.802,1.273):g.box('Basalt',9.084,-.117,z,1.64,.012,.012)
    g.box('Basalt',9.084,.074,1.693,1.706,.445,.099,.023)
    g.fixture('West return wall',9.084,.074,.869,1.694,.423,1.74)
    g.group='W09 | Recessed watch box behind masonry'
    kiosk(g,9.153,2.729,1.173,1.749,2.241,False)


def gardens(g):
    g.group='W10 | Staggered clipped hedges and curb stones'
    # Outside these beds the runtime fence returns along X = +/-10.1, including
    # 680 mm pier caps. Put the trees behind the fence, not in it or in the rail.
    for s,low in [(-1,.616),(1,1.026)]:
        x=8.81*s
        for section in range(2):
            y=-2.543-section*3.943
            h=low+.084*section
            g.box('Grey',x,y,.175,1.172,3.925,.194,.058)
            g.box('Basalt',x,y,.282,1.107,3.853,.037,.029)
            g.box('Leaves',x,y,.28+h*.334,.994,3.775,h*.66,.104)
            for j in range(8):
                k=section*8+j+3*s
                u=x+.063*math.sin(k*3.912)
                t=y+(j-3.5)*.456
                g.bush(u,t,.276+h*.656,.53,.421,h*(.344+.071*math.sin(k*7.55)),seed=k)
                g.bush(u-s*.318,t+.057,.282+h*.569,.239,.295,h*.277,seed=100+k)
            g.fixture('Raised hedge',x,y,(h+.283)/2,1.16,3.914,h+.283)
    for x,y,h in [(-12.37,-19.64,6.52),(-13.82,-13.91,7.61),(-12.24,-8.43,6.97),
                  (-13.14,-2.57,8.21),(-10.91,4.89,7.49),(-15.76,6.23,9.55),
                  (12.67,-12.04,9.76),(14.31,-7.55,10.92),(12.35,-2.18,9.37),
                  (13.19,4.13,11.35),(8.48,8.65,9.59),(17.26,7.02,10.53)]:
        g.tree(x,y,h)


def stone_bollards(g):
    g.group = 'W11 | Reflective granite balls at the right rail end'
    # Street side of the end shoe at (9.36, -13.11), inside the curb at X=9.72.
    y, z, r, n = -13.79, .435, .29, 32
    for x in (8.28, 9.28):
        g.turn('Grey', x, y, [(DECK-.003,.244), (.119,.244), (.136,.231),
                              (.165,.176), (.192,.163)], n)
        # The red reflector replaces the equatorial faces, not an overlapping decal.
        for mat, bottom, top in [('Grey',-8,-1), ('Flame',-1,1), ('Grey',1,11)]:
            points, faces = [], []
            for j in range(bottom,top+1):
                a = j * math.pi / 24
                w, h = r*math.cos(a), z+r*math.sin(a)
                for i in range(n):
                    t = i*math.tau/n
                    points.append((x+w*math.cos(t), y+w*math.sin(t), h))
                    if j < top:
                        k = (j-bottom)*n
                        p, q = k+i, k+(i+1)%n
                        faces.append((p,q,q+n,p+n))
            if top == 11:
                pole = len(points)
                points.append((x,y,z+r))
                faces.extend((pole-n+i,pole-n+(i+1)%n,pole) for i in range(n))
            g.mesh(mat,points,faces,True)
        g.fixture('Granite sphere', x,y,z, 2*r,2*r,2*r)


def west():
    palette_west()
    g = Huancui('Huancui')
    for build in (apron, railings, controls, gates, gardens, stone_bollards):
        build(g)
    return g


def replace_west():
    if not bpy.app.background:
        raise RuntimeError('Use a separate background Blender process.')
    path = HERE / 'Perimeter.blend'
    bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False)
    bpy.context.preferences.filepaths.save_version = 0
    old = bpy.data.collections['Huancui']
    offset, = {tuple(o.location) for o in old.objects}
    assert not old.children and all(o.type=='MESH' and len(o.users_collection)==1 for o in old.objects)
    group = west()
    for o in list(old.objects):
        mesh = o.data
        bpy.data.objects.remove(o,do_unlink=True)
        if not mesh.users:
            bpy.data.meshes.remove(mesh)
    bpy.data.collections.remove(old)
    group.publish(offset[:2])
    bpy.ops.wm.save_as_mainfile(filepath=str(path), compress=True, relative_remap=False)


if __name__ == '__main__':
    replace_west()
