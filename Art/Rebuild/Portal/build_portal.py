"""HFUT Danxia Road entrance. Run with Blender 5.3 -b -t 6 -P build_portal.py -- --render.
Local X points right as seen from outside the campus. +Y points into campus. Metres.
"""
from collections import defaultdict
from pathlib import Path
from math import sin, tau
import sys, uuid, re
import bpy, bmesh
import numpy as np
from mathutils import Vector

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Portal'
PREVIEW = ROOT/'Previews/Survey/Portal'
OUT.mkdir(exist_ok=True, parents=True)
PREVIEW.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1



def write(path, text):
    path.write_text('\n'.join(line.rstrip() for line in text.splitlines())+'\n', encoding='utf-8')


def guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, 'feicui-campus/rebuild/portal/'+name).hex


def meta(path, body):
    write(path.with_name(path.name+'.meta'), 'fileFormatVersion: 2\nguid: '+guid(path.name)+'\n'+body)


meta(OUT, 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')


def granite():
    # A tiling, multi-scale aggregate map. The dye is supplied by the material.
    path = OUT/'Mineral.png'
    size = 512
    random_map = np.random.default_rng(1937)
    def noise(n):
        a = random_map.standard_normal((n,n))
        for axis in (0,1):
            t = np.arange(size)*n/size
            i = t.astype(int)
            w = (t-i).reshape((-1,1) if axis==0 else (1,-1))
            w = w*w*(3-2*w)
            a = a.take(i,axis=axis)*(1-w)+a.take((i+1)%n,axis=axis)*w
        return a
    mask = noise(165)+noise(512)*.50
    tex = np.clip(.83 + noise(9)*.023 + noise(47)*.044 + noise(512)*.042
                  + mask*.056 - (mask < -1.25)*.20 + (mask > 1.48)*.16, .12, 1)
    rgba = np.ones((size,size,4), dtype=np.float32)
    rgba[:,:,:3] = tex[:,:,None]
    im = bpy.data.images.new('Flamed mineral', width=size, height=size, alpha=False)
    im.pixels.foreach_set(rgba.ravel())
    im.filepath_raw = str(path)
    im.file_format = 'PNG'
    im.save()
    im.pack()
    template = (OUT.parent/'Civil/Stone_Albedo.png.meta').read_text('utf8')
    write(path.with_name(path.name+'.meta'), re.sub(r'(?m)^guid: .*','guid: '+guid(path.name),template))
    return im


aggregate = granite()
materials = {}
mat_template = (OUT.parent/'Site/Materials/FC_RoseGranite.mat').read_text('utf8')


def material(key, color, rough=.5, metal=0, glow=0, stone=False):
    srgb = [int(color[i:i+2],16)/255 for i in (0,2,4)]
    rgb = [c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in srgb]
    name = 'Danxia'+key
    mat = bpy.data.materials.new(name)
    materials[key] = mat
    mat.use_nodes = True
    mat.diffuse_color = (*rgb,1)
    nt = mat.node_tree
    shader = nt.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = (*rgb,1)
    shader.inputs['Roughness'].default_value = rough
    shader.inputs['Metallic'].default_value = metal
    shader.inputs['Emission Color'].default_value = (*rgb,1)
    shader.inputs['Emission Strength'].default_value = glow
    yaml = mat_template.replace('FC_RoseGranite',name)
    def rgba(values):
        return '{r: %.6f, g: %.6f, b: %.6f, a: 1}' % tuple(values)
    fields = dict(BaseColor=rgba(srgb),Color=rgba(srgb),Metallic=metal,Smoothness=round(1-rough,4))
    if glow:
        fields['EmissionColor'] = rgba([v*glow for v in rgb])
        yaml = yaml.replace('m_ValidKeywords: []','m_ValidKeywords:\n  - _EMISSION').replace('m_LightmapFlags: 4','m_LightmapFlags: 2')
    if stone:
        tex = nt.nodes.new('ShaderNodeTexImage')
        tex.image = aggregate
        tex.location = (-650,260)
        mix = nt.nodes.new('ShaderNodeMixRGB')
        mix.blend_type = 'MULTIPLY'
        mix.inputs[0].default_value = 1
        mix.inputs[1].default_value = (*rgb,1)
        mix.location = (-270,260)
        nt.links.new(tex.outputs['Color'],mix.inputs[2])
        nt.links.new(mix.outputs[0],shader.inputs['Base Color'])
        bump = nt.nodes.new('ShaderNodeBump')
        bump.inputs['Distance'].default_value = .002
        bump.inputs['Strength'].default_value = .2
        bump.location = (-270,-40)
        nt.links.new(tex.outputs['Color'],bump.inputs['Height'])
        nt.links.new(bump.outputs[0],shader.inputs['Normal'])
        for key in ('BaseMap','MainTex'):
            yaml = yaml.replace('- _'+key+':\n        m_Texture: {fileID: 0}', '- _'+key+':\n        m_Texture: {fileID: 2800000, guid: '+guid('Mineral.png')+', type: 3}')
    for field, value in fields.items():
        yaml = re.sub('(?m)^    - _'+field+': .*', '    - _'+field+': '+str(value),yaml)
    path = OUT/(name+'.mat')
    write(path,yaml)
    meta(path,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000')


material('Porphyry','964636',.32,.07,stone=True)
material('Ashlar','DED9C6',.6,stone=True)
material('Basalt','595A5D',.44,stone=True)
material('Gilt','FFCB65',.265,.68,.15)
material('Alloy','C2C8C8',.295,.58)
material('Shadow','25353C',.42,.30)
material('Glass','436478',.145,.49)
material('Transom','718E9C',.2,.41)
material('Opal','FFEAC2',.21,0,2.15)
material('Lacquer','BE3C24',.25,.49)
material('Bronze','B46533',.32,.70)
material('Jade','447153',.54,.09)


class Model:
    def __init__(self,name,offset=0):
        self.name = name
        self.offset = offset
        self.parts = defaultdict(lambda: ([],[],[]))
        self.layer = bpy.data.collections.new(name)
        scene.collection.children.link(self.layer)

    def mesh(self,label,mat,v,f):
        verts,faces,slots = self.parts[label]
        base = len(verts)
        verts.extend(tuple(co) for co in v)
        faces.extend(tuple(i+base for i in face) for face in f)
        slots.extend(mat if isinstance(mat,list) else [mat]*len(f))

    def box(self,label,mat,x,y,z,w,d,h,cut=0,rot=None):
        a,b,c = w/2,d/2,h/2
        assert min(a,b,c)>0
        if cut:
            r = min(cut,.9*min(a,b))
            points = [(-a+r,-b),(a-r,-b),(a,-b+r),(a,b-r),(a-r,b),(-a+r,b),(-a,b-r),(-a,-b+r)]
        else:
            points = [(-a,-b),(a,-b),(a,b),(-a,b)]
        n = len(points)
        v = [(i,j,k) for k in (-c,c) for i,j in points]
        if rot: v = [rot@Vector(p) for p in v]
        v = [(i+x,j+y,k+z) for i,j,k in v]
        f = [tuple(reversed(range(n))),tuple(range(n,2*n))]
        f += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        self.mesh(label,mat,v,f)

    def bar(self,label,mat,a,b,w,d):
        a,b = Vector(a),Vector(b)
        self.box(label,mat,*((a+b)*.5),w,d,(b-a).length,rot=(b-a).to_track_quat('Z','Y').to_matrix())

    def text(self,s,mat,x,y,z,w,h,typ='STXINGKA.TTF',depth=.045,back=False,spacing=1.08):
        # Fit actual ink bounds rather than the font em square. No font dependency in Unity.
        font = bpy.data.fonts.get(typ)
        if not font:
            font = bpy.data.fonts.load('C:/Windows/Fonts/'+typ)
            font.name = typ
        curve = bpy.data.curves.new(s,'FONT')
        curve.font = font
        curve.body = s
        curve.space_character = spacing
        curve.resolution_u = 4
        curve.extrude = .02
        obj = bpy.data.objects.new(s,curve)
        self.layer.objects.link(obj)
        bpy.context.view_layer.update()
        mesh = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.000025)
        bm.to_mesh(mesh)
        bm.free()
        p = np.array([v.co[:] for v in mesh.vertices])
        low,high = p.min(axis=0),p.max(axis=0)
        p = (p-(low+high)*.5)/(high-low)
        face = -1 if back else 1
        self.mesh('Lettering • '+s,mat,[(x+face*a*w,y-face*c*depth,z+b*h) for a,b,c in p],
                  [poly.vertices[:] for poly in mesh.polygons])
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(mesh)
        bpy.data.curves.remove(curve)

    def object(self,label,parts):
        v,f,keys = [],[],[]
        for part in parts:
            verts,faces,slots = self.parts[part]
            base = len(v)
            v.extend(verts)
            f.extend(tuple(i+base for i in tri) for tri in faces)
            keys.extend(slots)
        data = bpy.data.meshes.new(label)
        data.from_pydata(v,[],f)
        assert not data.validate(verbose=True),label
        indices = dict.fromkeys(keys)
        for i,key in enumerate(indices):
            indices[key] = i
            data.materials.append(materials[key])
        uv = data.uv_layers.new(name='Metre projections')
        for poly,key in zip(data.polygons,keys):
            poly.material_index = indices[key]
            j = max(range(3),key=lambda i:abs(poly.normal[i]))
            for idx in poly.loop_indices:
                x,y,z = v[data.loops[idx].vertex_index]
                a,b = [(y,z),(x,z),(x,y)][j]
                uv.data[idx].uv = (a/1.64,b/1.64)
        obj = bpy.data.objects.new(label,data)
        self.layer.objects.link(obj)
        return obj

    def export(self):
        for part in self.parts:
            self.object(part,[part]).location.y = self.offset
        obj = self.object(self.name,self.parts)
        data = obj.data
        data.calc_loop_triangles()
        self.layer['Triangle count'] = len(data.loop_triangles)
        print(self.name,len(data.loop_triangles),'triangles',len(data.materials),'surfaces')
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        path = OUT/(self.name+'.fbx')
        bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH'},
            apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, axis_forward='-Z',axis_up='Y',
            bake_anim=False, path_mode='STRIP', mesh_smooth_type='OFF', use_triangles=True)
        mappings = ''.join('  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: '+mat.name+
                           '\n    second: {fileID: 2100000, guid: '+guid(mat.name+'.mat')+', type: 2}\n' for mat in data.materials)
        template = (OUT.parent/'Site/NorthGateway.fbx.meta').read_text('utf8').split('ModelImporter:',1)[1]
        template = template.replace('  externalObjects: {}','  externalObjects:\n'+mappings.rstrip()).replace('animationType: 2','animationType: 0')
        meta(path,'ModelImporter:'+template)
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(data)


port = Model('DanxiaNorthGate')
epoch = Model('ETimes',28)


def memorial():
    # Red polished tablets on the centre island, framed by the two sloping granite cheeks.
    b = port.box
    b('01 • Recessed footing','Basalt',0,0,.105,9.8,2.30,.21,.25)
    b('01 • Recessed footing','Ashlar',0,0,.256,9.68,2.20,.105,.22)
    b('01 • Recessed footing','Basalt',0,0,.356,9.48,1.90,.10,.12)
    b('02 • Expansion joints','Shadow',0,0,1.26,7.45,.777,1.93)
    b('02 • Heart of granite','Porphyry',0,0,1.27,7.46,.77,1.958,.036)
    for i in range(8):
        for j in range(3):
            for side in [-1,1]:
                b('03 • Polished red panels','Porphyry',(i-3.5)*.93,side*.414,.6525+.631*j,.924,.058,.625,.005)
    b('04 • Chamfered coping','Porphyry',0,0,2.261,7.49,.924,.077,.029)
    for sign in (-1,1):
        # Stepped splayed returns, with individual bed joints wrapping round the wall.
        for i in range(4):
            h = .443
            width = 1.1-i*.084
            b('05 • Cut-stone abutments','Ashlar',sign*(3.675+width*.5),0,.538+i*.451,width,1.265-i*.097,h,.065)
            if i<3:
                b('05 • Cut-stone abutments','Basalt',sign*4.08,0,.764+i*.451,.807,1.13-i*.097,.012)
        b('05 • Cut-stone abutments','Ashlar',sign*4.10,0,2.157,.913,1.055,.095,.055)
        b('05 • Cut-stone abutments','Basalt',sign*3.719,0,1.272,.095,1.075,1.956,.017)
        for y in (-1,1):
            for i in range(3):
                b('06 • End incisions','Basalt',sign*4.12,y*(.633-.0485*i),.55+.451*i,.398,.016,.035)
            for i in range(10):
                b('07 • Forecourt setts','Ashlar',sign*(.222+i*.444),y*.819,.33,.439,.427,.046,.01)
            for i in range(3):
                x = sign*(i+.5)*1.175
                b('08 • Recessed wall washers','Shadow',x,y*.84,.373,.604,.131,.052,.02)
                b('08 • Recessed wall washers','Opal',x,y*.84,.403,.563,.075,.012,.012)
            for i in range(2):
                x = sign*(3.94+i*.355)
                b('08 • Recessed wall washers','Alloy',x,y*.866,.394,.155,.155,.082,.042)
                b('08 • Recessed wall washers','Opal',x,y*.866,.437,.112,.112,.008,.035)
    # Small pinned stand-off on the gold lettering. The back carries the university motto.
    port.text('合肥工业大学','Gilt',0,-.489,1.566,6.57,.945,depth=.103,spacing=1.135)
    port.text('HEFEI UNIVERSITY OF TECHNOLOGY','Gilt',0,-.464,.811,5.64,.195,'timesbd.ttf',.048,spacing=1.087)
    port.text('厚德  笃学  崇实  尚新','Gilt',0,.477,1.381,6.16,.716,depth=.077,back=True)


def kiosk(s):
    """The outer volumes are fitted to playable walkways, rather than surveyed dimensions."""
    side = 'E • ' if s<0 else 'W • '
    def b(part,mat,x,y,z,w,d,h,cut=0):
        port.box(side+part,mat,x*s,y,z,w,d,h,cut)
    b('Porter lodge','Basalt',16,0,.135,3.14,3.9,.27,.12)
    b('Porter lodge','Ashlar',16,0,.54,3.035,3.755,.55,.075)
    b('Porter lodge','Shadow',16,0,1.829,2.929,3.60,2.066,.072)
    for z in (.346,.484,.622):
        b('Ribbon moulding','Basalt',16,0,z,3.045,3.762,.013,.078)
    for z in (.823,2.67):
        b('Ribbon moulding','Alloy',16,0,z,3.123,3.84,.087,.095)
    for face in [-1,1]:
        for x in [14.556,17.444]:
            b('Corner flutes','Alloy',x,face*1.794,1.756,.134,.138,1.82,.03)
        # Dual mullion system and recessed sliding leaves.
        for i in range(3):
            x = 16+(i-1)*.92
            b('Low-e glazing','Glass',x,face*1.816,1.537,.876,.019,1.271)
            b('Low-e glazing','Transom',x,face*1.816,2.419,.879,.019,.364)
            b('Glazing bars','Alloy',x-.459,face*1.84,1.746,.035,.057,1.748)
            b('Glazing bars','Alloy',x+.46,face*1.84,1.75,.023,.053,1.745)
            b('Frit bands','Transom',x,face*1.829,1.17,.871,.009,.09)
            b('Frit bands','Alloy',x,face*1.829,1.24,.871,.009,.012)
        for z in (.903,2.20,2.60):
            b('Glazing bars','Alloy',16,face*1.84,z,2.78,.066,.044)
        b('Service shelf','Alloy',16,face*1.927,.88,1.955,.28,.056,.026)
        for j in range(4):
            y = (j-1.5)*.852
            b('Side windows','Glass',16+face*1.471,y,1.547,.021,.805,1.278)
            b('Side windows','Transom',16+face*1.471,y,2.418,.021,.805,.362)
            b('Side windows','Alloy',16+face*1.49,y-.422,1.746,.058,.046,1.74)
        for z in (.909,2.2,2.61):
            b('Side windows','Alloy',16+face*1.49,0,z,.055,3.429,.047)
        # Travertine jambs, blade lights and a cap at the exact ends of the 51 m property cut.
        b('End jambs','Basalt',24.965,face*1.34,.156,1.07,1.036,.312,.073)
        b('End jambs','Ashlar',24.965,face*1.34,1.78,.932,.918,2.983,.087)
        b('End jambs','Shadow',24.965,face*1.806,1.85,.195,.046,2.45,.018)
        b('End jambs','Opal',24.965,face*1.838,1.85,.062,.033,2.364,.01)
        for i in range(1,6):
            b('Cross joints','Basalt',24.965,face*1.34,.325+i*.49,.94,.926,.021,.084)
    b('End jambs','Shadow',24.99,0,1.24,.083,1.815,2.467)
    for j in range(11):
        b('Louvred return','Alloy',24.86,(j-5)*.157,1.305,.226,.056,2.495)
    # Thin glazed shelter, projecting metal fins and luminaires like the school night photograph.
    b('Fascia','Shadow',19.86,0,3.227,11.28,4.375,.24,.088)
    b('Fascia','Alloy',19.86,0,3.379,11.28,4.472,.079,.08)
    b('Fascia','Ashlar',19.858,0,3.062,11.219,4.34,.141,.06)
    b('Fascia','Shadow',16,0,2.882,3.116,3.964,.239,.078)
    b('Fascia','Jade',16,-2.013,2.824,3.114,.102,.404,.018)
    port.text('北门','Opal',s*16-.595,-2.079,2.821,.61,.241,'simhei.ttf',.033)
    port.text('NORTH GATE','Opal',s*16+.414,-2.079,2.816,1.024,.136,'arialbd.ttf',.033)
    for j in range(13):
        x=14.48+j*.894
        b('Soffit ribs','Alloy',x,0,2.969,.061,4.333,.069)
        for f in (-1,1):
            b('Soffit ribs','Alloy',x,2.25*f,3.115,.055,.267,.226)
            if j%2 and j>3:
                b('Light strips','Opal',x+.446,f*1.58,2.977,.577,.10,.048,.022)
    for f in (-1,1):
        b('Light strips','Opal',19.885,2.194*f,3.156,10.91,.019,.039)
        b('Light strips','Alloy',19.885,2.213*f,3.086,10.93,.056,.059)
        # Tall slim shelter stays flank the passage on the lodge side.
        b('Posts','Shadow',17.807,f*1.667,1.49,.185,.197,2.98,.029)
        b('Posts','Alloy',17.807,f*1.667,.19,.284,.289,.38,.046)
    for x in [17.87,24.045]:
        b('Reader posts','Basalt',x,0,.077,.446,1.85,.154,.106)
        b('Reader posts','Alloy',x,0,.599,.319,1.73,.919,.078)
        b('Reader posts','Shadow',x,0,1.101,.33,1.746,.117,.074)
        for f in (-1,1):
            b('Reader posts','Jade',x,.655*f,1.163,.218,.218,.016,.03)
            b('Reader posts','Opal',x,.862*f,.897,.224,.024,.043)
            b('Reader posts','Shadow',x,.578*f,1.309,.045,.064,.301)
            b('Reader posts','Glass',x,.578*f,1.523,.222,.082,.301,.024)
    # Only the housings are installed at the lane edge. No arm crosses either road.
    b('Lane bollard','Basalt',14.284,-1.197,.091,.43,.573,.182,.049)
    b('Lane bollard','Shadow',14.284,-1.197,.66,.307,.418,.985,.048)
    for z in (.49,.81):
        b('Lane bollard','Gilt',14.284,-1.197,z,.311,.425,.076,.047)
    b('Lane bollard','Opal',14.284,-1.197,1.163,.257,.347,.065,.054)


def sculpture():
    # The five oblique tapered leaves curl around a single counter. The outermost two
    # tips finish early and expose the edges of the bronze laminations at eye level.
    b = epoch.box
    b('Pedestal • reveal','Basalt',0,0,.122,3.64,1.92,.244,.109)
    b('Pedestal • granite','Porphyry',0,0,.614,3.38,1.688,.748,.04)
    b('Pedestal • coping','Basalt',0,0,.997,3.455,1.745,.065,.043)
    b('Pedestal • coping','Porphyry',0,0,1.075,3.55,1.815,.11,.047)
    b('Pedestal • foot plate','Bronze',.199,0,1.145,1.025,1.24,.074,.11)
    for face in (-1,1):
        epoch.text('e 时代','Gilt',0,.854*face,.626,1.128,.382,depth=.033,back=face>0)
        for s in (-1,1):
            b('Pedestal • edging','Gilt',1.08*s,.846*face,.59,.568,.016,.015)
    # Cubic Bezier handles taken from an original profile sketch. Front-most side is -Y.
    outline = [((.23,1.114),(-.52,2.62),(-1.126,3.985),(-.821,4.79)),
               ((-.821,4.79),(-.387,5.887),(1.202,5.749),(1.193,4.488)),
               ((1.193,4.488),(1.168,3.336),(-.281,3.021),(-1.018,4.128)),
               ((-1.018,4.128),(-1.931,5.497),(-1.836,6.934),(-.408,7.039)),
               ((-.408,7.039),(.417,7.119),(1.736,6.841),(2.891,6.572))]
    for layer in range(5):
        rings = []
        for segment,coords in enumerate(outline):
            a,c,d,e = (Vector(p) for p in coords)
            steps = [16,20,20,24,18][segment]
            for j in range(steps+(segment==4)):
                t = j/steps
                if segment==4 and j>[12,15,18,16,13][layer]: break
                u = 1-t
                p = u**3*a+3*t*u*u*c+3*t*t*u*d+t**3*e
                direction = (u*u*(c-a)+2*t*u*(d-c)+t*t*(e-d)).normalized()
                norm = Vector((direction.y,-direction.x))
                half = [.357,.185,.15,.155,.204,.14]
                w = (half[segment]*u+half[segment+1]*t)*(1-.013*abs(layer-2))
                # Split the crossings in depth. It reads as a loop, not a solid disc.
                q = (segment+t)/5
                y = (layer-2)*.231 + .37*sin(tau*q)
                if segment==4:
                    p.y += .048*(layer-2)*t
                ring = []
                for dx,dy in ((-w+.023,-.11),(w-.023,-.11),(w,-.09),(w,.09),(w-.023,.11),(-w+.023,.11),(-w,.09),(-w,-.09)):
                    r = p+dx*norm
                    ring.append((r.x,y+dy,1.144 if not rings else r.y))
                rings.append(ring)
        vertices = [v for row in rings for v in row]
        faces,slots = [tuple(reversed(range(8)))],['Bronze']
        for k in range(len(rings)-1):
            for j in range(8):
                a,b = k*8+j,k*8+(j+1)%8
                faces.append((a,b,b+8,a+8))
                slots.append('Bronze' if j in (1,3,5,7) else 'Lacquer')
        faces.append(tuple(range(len(vertices)-8,len(vertices))))
        slots.append('Bronze')
        epoch.mesh('Ribbon • lamination %02d'%(layer+1),slots,vertices,faces)


memorial()
for side in (-1,1):
    kiosk(side)
sculpture()
port.export()
epoch.export()


def presentation():
    # The photographic stand and the lights are never selected for export.
    studio = bpy.data.collections.new('Preview • no exported geometry')
    scene.collection.children.link(studio)
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 10
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.cycles.transparent_max_bounces = 1
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.world = bpy.data.worlds.new('Afternoon • studio')
    world = scene.world
    world.use_nodes = True
    nt = world.node_tree
    env = nt.nodes.new('ShaderNodeTexEnvironment')
    env.location = (-380,180)
    env.image = bpy.data.images.load(str(OUT.parents[1]/'Surfaces/CampusClouds.hdr'))
    env.image.filepath = bpy.path.relpath(env.image.filepath,start=str(HERE))
    nt.links.new(env.outputs[0],nt.nodes.get('Background').inputs[0])
    nt.nodes.get('Background').inputs[1].default_value = .57
    def layer(obj):
        for c in list(obj.users_collection): c.objects.unlink(obj)
        studio.objects.link(obj)
    bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,-.006))
    floor = bpy.context.object
    layer(floor)
    floor.name = 'Preview only • matte ground'
    mat = bpy.data.materials.new('Preview only • ground')
    mat.use_nodes = True
    mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.165,.173,.174,1)
    floor.data.materials.append(mat)
    bpy.ops.object.light_add(type='SUN', location=(-22,-24,24))
    sun = bpy.context.object
    layer(sun)
    sun.rotation_euler = Vector((.66,.74,-.88)).to_track_quat('-Z','Y').to_euler()
    sun.data.angle = .06
    sun.data.energy = 3.6
    sun.data.color = (1,.85,.72)
    def camera(name,pos,aim,lens,w,h):
        data = bpy.data.cameras.new(name)
        data.lens = lens
        obj = bpy.data.objects.new(name,data)
        studio.objects.link(obj)
        obj.location = pos
        obj.rotation_euler = (Vector(aim)-Vector(pos)).to_track_quat('-Z','Y').to_euler()
        return (obj,w,h)
    views = [camera('01_Arrival',(2.8,-15.5,1.64),(0,0,1.843),40,1560,790),
             camera('02_Frontage',(-3,-46,5.75),(0,0,1.37),26,2020,570),
             camera('03_ETimes',(5.84,13.5,3.48),(.52,28,3.6),57,1060,1170),
             camera('04_Passage',(10.92,-10.93,1.62),(19.4,0,1.73),34,1380,745)]
    def frame(shot):
        scene.camera,scene.render.resolution_x,scene.render.resolution_y = shot
        scene.render.filepath = str(PREVIEW/(scene.camera.name+'.png'))
    frame(views[0])
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = None
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective = 'CAMERA'
            area.spaces.active.overlay.show_overlays = False
            area.spaces.active.shading.color_type = 'MATERIAL'
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'DanxiaNorthGate.blend'),compress=True,relative_remap=False)
    if '--render' in sys.argv:
        for view in views:
            frame(view)
            bpy.ops.render.render(write_still=True)
        # Preview-only wall washes help judge the gold relief in low light.
        sun.data.energy = .035
        nt.nodes.get('Background').inputs[1].default_value = .042
        for x in (-2.92,-1.76,-.59,.59,1.76,2.92):
            bpy.ops.object.light_add(type='AREA',location=(x,-.9,.474))
            light = bpy.context.object
            light.data.shape = 'RECTANGLE'
            light.data.size = .68
            light.data.size_y = .107
            light.rotation_euler = Vector((0,.34,1)).to_track_quat('-Z','Y').to_euler()
            light.data.energy = 16
            light.data.color = (1,.837,.684)
        bpy.ops.object.light_add(type='AREA',location=(-1,24,3))
        light = bpy.context.object
        light.rotation_euler = Vector((.26,1,.6)).to_track_quat('-Z','Y').to_euler()
        light.data.energy = 320
        light.data.size = 3
        frame(camera('05_Dusk',(-4.3,-12,1.55),(0,0,1.825),37,1460,756))
        bpy.ops.render.render(write_still=True)


presentation()
