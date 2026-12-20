"""HFUT Danxia Road entrance. Run with Blender 5.3 -b -t 6 -P build_portal.py -- --render.
Local X points right as seen from outside the campus. +Y points into campus. Metres.
"""
from collections import defaultdict
from pathlib import Path
from math import sin, cos, tau, sqrt
import sys, uuid, re, json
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


def mineral_maps():
    # Both surfaces tile. Long, broken veins on the cheeks, fine aggregate on the plinth.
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
    def image(name, tex):
        path = OUT/(name+'.png')
        rgba = np.ones((size,size,4), dtype=np.float32)
        rgba[:,:,:3] = np.clip(tex,.12,1)[:,:,None]
        im = bpy.data.images.new(name, width=size, height=size, alpha=False)
        im.pixels.foreach_set(rgba.ravel())
        im.filepath_raw = str(path)
        im.file_format = 'PNG'
        im.save()
        im.pack()
        template = (OUT.parent/'Civil/Stone_Albedo.png.meta').read_text('utf8')
        write(path.with_name(path.name+'.meta'), re.sub(r'(?m)^guid: .*','guid: '+guid(path.name),template))
        return im
    mask = noise(165)+noise(512)*.50
    aggregate = image('Mineral', .83 + noise(9)*.023 + noise(47)*.044 + noise(512)*.042
                      + mask*.056 - (mask < -1.25)*.20 + (mask > 1.48)*.16)
    y,x = np.indices((size,size))/size
    warp = noise(4)*.037 + noise(10)*.015 + noise(21)*.007 + noise(60)*.003 + noise(143)*.0015
    marble = .957 + noise(5)*.017 + noise(46)*.009 + noise(512)*.012
    for phase, strength in [(2*y+x+warp*3,.31), (3*y-x+warp*2+.38,.145)]:
        vein = np.abs(np.sin(phase*tau*.5))
        marble -= strength*(np.exp(-vein*26)+.35*np.exp(-vein*5))*np.clip(.68+noise(6)*.30,0,1.1)
    return aggregate, image('Marble',marble)


aggregate, marble = mineral_maps()
turf = bpy.data.images.load(str(OUT.parents[1]/'Surfaces/Grass_Color.jpg'))
turf.pack()
materials = {}
mat_template = (OUT.parent/'Site/Materials/FC_RoseGranite.mat').read_text('utf8')


def material(key, color, rough=.5, metal=0, glow=0, stone=None):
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
        tex.image = stone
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
        ref = re.search(r'(?m)^guid: (\w+)',Path(stone.filepath+'.meta').read_text('utf8'))[1]
        for key in ('BaseMap','MainTex'):
            yaml = yaml.replace('- _'+key+':\n        m_Texture: {fileID: 0}', '- _'+key+':\n        m_Texture: {fileID: 2800000, guid: '+ref+', type: 3}')
    for field, value in fields.items():
        yaml = re.sub('(?m)^    - _'+field+': .*', '    - _'+field+': '+str(value),yaml)
    path = OUT/(name+'.mat')
    write(path,yaml)
    meta(path,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000')


material('Porphyry','74413E',.39,stone=aggregate)
material('Calacatta','FEFDFB',.37,stone=marble)
material('Turf','74C19A',.92,stone=turf)
material('Enamel','FAFAF6',.38,.045)
material('Flame','D1483A',.41,.12)
material('Ochre','DEB34F',.76,stone=aggregate)
material('Road','797976',.85,stone=aggregate)
material('Ashlar','D8D6CC',.58,0,0,stone=aggregate)
material('Basalt','4A4B4E',.50,0,0,stone=aggregate)
material('Gilt','FFD383',.32,.24)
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
        self.smooth = set()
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
        self.relief(curve,mat,x,y,z,w,h,depth,back)

    def relief(self,curve,mat,x,y,z,w,h,depth,back=False):
        s = curve.name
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
        smooth_ranges = []
        for part in parts:
            verts,faces,slots = self.parts[part]
            if part in self.smooth: smooth_ranges.append(range(len(f), len(f)+len(faces)))
            base = len(v)
            v.extend(verts)
            f.extend(tuple(i+base for i in tri) for tri in faces)
            keys.extend(slots)
        data = bpy.data.meshes.new(label)
        data.from_pydata(v,[],f)
        assert not data.validate(verbose=True),label
        for section in smooth_ranges:
            for i in section: data.polygons[i].use_smooth = True
        indices = dict.fromkeys(keys)
        for i,key in enumerate(indices):
            indices[key] = i
            data.materials.append(materials[key])
        uv = data.uv_layers.new(name='Metre projections')
        for poly,key in zip(data.polygons,keys):
            poly.material_index = indices[key]
            scale = 3.6 if key=='Turf' else 1.64
            if key=='Calacatta': scale = 2.58
            j = max(range(3),key=lambda i:abs(poly.normal[i]))
            for idx in poly.loop_indices:
                x,y,z = v[data.loops[idx].vertex_index]
                a,b = [(y,z),(x,z),(x,y)][j]
                uv.data[idx].uv = (a/scale,b/scale)
        obj = bpy.data.objects.new(label,data)
        self.layer.objects.link(obj)
        return obj

    def export(self, split=False):
        part_objects = {}
        for part in self.parts:
            part_objects[part] = self.object(part,[part])
            part_objects[part].location.y = self.offset
        obj = self.object(self.name,self.parts)
        data = obj.data
        data.calc_loop_triangles()
        self.layer['Triangle count'] = len(data.loop_triangles)
        print(self.name,len(data.loop_triangles),'triangles',len(data.materials),'surfaces')
        path = OUT/(self.name+'.fbx')
        if split:
            # The gate is one photogrammetry-style asset, but its playable parts must not
            # share one damage owner. Group the authored parts into four spatial objects:
            # the inscription wall, the two porter lodges with their canopies, and the
            # static forecourt paving / railings. The side names on the canopy are split
            # by which side of the wall their faces sit on.
            def region_of(label):
                if label in ('Lettering • 北门', 'Lettering • NORTH GATE'): return 'split'
                if label.startswith('E • '): return 'LodgeE'
                if label.startswith('W • '): return 'LodgeW'
                if label.startswith(('01 • ','02 • ','03 • ','Lettering • 合肥工业大学',
                                     'Lettering • HEFEI','Lettering • 厚德')): return 'NameWall'
                if label.startswith(('04 • ','05 • ','06 • ','07 • ','08 • ')): return 'Forecourt'
                raise ValueError('Unclassified gate part: '+label)
            buckets = defaultdict(list)
            for label, original in part_objects.items():
                region = region_of(label)
                signs = ((-1,'LodgeE'),(1,'LodgeW')) if region == 'split' else ((0,region),)
                for sign, target in signs:
                    cp = original.copy()
                    cp.data = original.data.copy()
                    self.layer.objects.link(cp)
                    if sign:
                        bm = bmesh.new()
                        bm.from_mesh(cp.data)
                        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().x*sign < 0],
                                         context='FACES')
                        bm.to_mesh(cp.data)
                        bm.free()
                        if not len(cp.data.polygons):
                            bpy.data.objects.remove(cp, do_unlink=True)
                            continue
                    buckets[target].append(cp)
            region_objects = []
            for region in ('NameWall','LodgeE','LodgeW','Forecourt'):
                copies = buckets[region]
                bpy.ops.object.select_all(action='DESELECT')
                for cp in copies: cp.select_set(True)
                bpy.context.view_layer.objects.active = copies[0]
                bpy.ops.object.join()
                joined = bpy.context.view_layer.objects.active
                joined.name = region
                joined.data.name = region
                region_objects.append(joined)
            bpy.ops.object.select_all(action='DESELECT')
            for cp in region_objects: cp.select_set(True)
            bpy.context.view_layer.objects.active = region_objects[0]
            bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH'},
                apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, axis_forward='-Z',axis_up='Y',
                bake_anim=False, path_mode='STRIP', mesh_smooth_type='OFF', use_triangles=True)
        else:
            bpy.ops.object.select_all(action='DESELECT')
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH'},
                apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, axis_forward='-Z',axis_up='Y',
                bake_anim=False, path_mode='STRIP', mesh_smooth_type='OFF', use_triangles=True)
        mappings = ''.join('  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: '+mat.name+
                           '\n    second: {fileID: 2100000, guid: '+guid(mat.name+'.mat')+', type: 2}\n' for mat in data.materials)
        template = (OUT.parent/'Site/NorthGateway.fbx.meta').read_text('utf8').split('ModelImporter:',1)[1]
        template = template.replace('  externalObjects: {}','  externalObjects:\n'+mappings.rstrip()).replace('animationType: 2','animationType: 0')
        meta(path,'ModelImporter:'+template)
        keep = set(part_objects.values()) | {obj}
        for extra in list(self.layer.objects):
            if extra not in keep:
                extra_mesh = extra.data
                bpy.data.objects.remove(extra, do_unlink=True)
                if extra_mesh is not None and extra_mesh.users == 0:
                    bpy.data.meshes.remove(extra_mesh)
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(data)


port = Model('DanxiaNorthGate')
epoch = Model('ETimes',28)


def inscription():
    # Rectified contours traced from the user's frontal photograph. Only the six
    # gold silhouettes (with their counters) are retained, not a raster or decal.
    curve = bpy.data.curves.new('合肥工业大学 · 丹霞路题字','CURVE')
    curve.dimensions = '2D'
    curve.fill_mode = 'BOTH'
    curve.extrude = .020
    for contour in json.loads((HERE/'inscription.json').read_text('utf8')):
        p = np.array(contour,dtype=float)
        # Corner cutting preserves stroke tips better than circular bevels at this scale.
        p = np.stack([.8*p+.2*np.roll(p,1,axis=0),.8*p+.2*np.roll(p,-1,axis=0)],axis=1).reshape(-1,2)
        line = curve.splines.new('POLY')
        line.points.add(len(p)-1)
        line.use_cyclic_u = True
        for vertex,(x,h) in zip(line.points,p): vertex.co = (x/200,-h/200,0,1)
    port.relief(curve,'Gilt',0,-.235,1.215,5.73,1.01,.052)


def memorial():
    # The reveal has to stay behind the polished faces, especially at grazing angles.
    b = port.box
    b('01 • Recessed footing','Basalt',0,0,.095,7.64,.60,.19,.024)
    b('01 • Drip rail','Alloy',0,0,.187,7.58,.468,.026,.014)
    b('02 • Wine granite monolith','Porphyry',0,0,1.06,7.55,.42,1.74,.018)
    for sign in (-1,1):
        b('03 • Marble flank','Calacatta',sign*4.44,.04,.78,1.38,.44,1.48,.018)
        b('03 • Marble foot','Basalt',sign*4.44,.04,.069,1.38,.458,.064,.012)
    inscription()
    port.text('HEFEI UNIVERSITY OF TECHNOLOGY','Gilt',0,-.226,.436,4.92,.213,'times.ttf',.034,spacing=1.035)
    port.text('厚德  笃学  崇实  尚新','Gilt',0,.226,1.08,5.20,.36,depth=.036,back=True,spacing=1.02)


def railing(x,start,end,height,panels):
    # Galvanised pickets with enamel rails, weighted shoes and a reflector on each post.
    group = '06 • White barrier / '+('island' if height<.7 else 'footway')
    b = port.box
    base = .088 if height < .7 else .045
    length = (end-start)/panels
    for i in range(panels+1):
        y = start+length*i
        b(group,'Shadow',x,y,base+.027,.238,.218,.054,.024)
        b(group,'Enamel',x,y,base+height/2,.056,.056,height,.008)
        b(group,'Enamel',x,y,base+height,.074,.074,.037,.013)
        for s in (-1,1):
            b(group,'Flame',x+s*.028,y,base+height-.116,.005,.036,.065)
        if i==panels: continue
        for h in (.134,height-.043):
            b(group,'Enamel',x,y+length*.5,base+h,.039,abs(length)-.044,.039)
        count = round(abs(length)/.163)
        for j in range(1,count):
            b(group,'Enamel',x,y+length*j/count,base+(height+.091)/2,.021,.021,height-.185)


def bollard(x,y,turn):
    # Two striped meridians are part of the sphere itself: no hovering torus,
    # co-planar decals or transparent geometry. Shear only the tape's stripe seams.
    n = 36
    for z0,z1,r0,r1 in [(.06,.101,.242,.242),(.101,.136,.242,.164),(.136,.174,.164,.15)]:
        v = [(x+r*cos(tau*j/n), y+r*sin(tau*j/n), z) for z,r in ((z0,r0),(z1,r1)) for j in range(n)]
        f = [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        port.mesh('07 • Turned stone feet','Ashlar',v,f)
    radius = .27
    rings = [-.267,-.258,-.24,-.215,-.18,-.15,-.107,-.066,0,.066,.107,.15,.18,.215,.24,.258,.267]
    v,f,slots = [],[],[]
    for i,u in enumerate(rings):
        r = sqrt(radius**2-u**2)
        for j in range(n):
            a = tau*j/n+(abs(u)-.107)*5.25
            q = r*sin(a)
            v.append((x+u*cos(turn)-q*sin(turn), y+u*sin(turn)+q*cos(turn),.383+r*cos(a)))
            if not i: continue
            k,l = (i-1)*n+j,(i-1)*n+(j+1)%n
            f.append((k,k+n,l+n,l))
            tape = .107 <= abs((rings[i-1]+u)*.5) <= .15
            slots.append(('Flame' if (j//2)%2 else 'Enamel') if tape else 'Ashlar')
    f.extend([tuple(range(n)), tuple(reversed(range(len(v)-n,len(v))))])
    slots.extend(['Ashlar','Ashlar'])
    label = '07 • Reflective stone spheres'
    port.smooth.add(label)
    port.mesh(label,slots,v,f)


def approach():
    # Paved vehicle apron up to the measured north sidewalk; do not paint
    # the car lanes. The cross-hatching is clipped to the inset yellow box.
    label = '08 • Keep clear'
    port.box(label,'Road',0,-19.30,.04,9.84,11.08,.056)
    x0,x1,y0,y1 = -4.86,4.86,-22.50,-17.10
    for x in (x0,x1): port.box(label,'Ochre',x,(y0+y1)/2,.071,.076,y1-y0+.076,.006)
    for y in (y0,y1): port.box(label,'Ochre',0,y,.071,x1-x0-.076,.076,.006)
    for sign in (-1,1):
        for i in range(-3,4):
            d = i*2.12
            x = max(x0+.049,d-(y1-y0)/2+.049)
            u = min(x1-.049,d+(y1-y0)/2-.049)
            y,v = [(y0+y1)/2+sign*(t-d) for t in (x,u)]
            a,c = sign*.026,-.026
            port.mesh(label,'Ochre',[(x+a,y+c,.072),(u+a,v+c,.072),(u-a,v-c,.072),(x-a,y-c,.072)],[(0,1,2,3)])
    # Flexible reflective posts on the left shoulder, as in the wide daytime view.
    for x in (-4.38,-3.57,-2.76):
        rings = [(0,.112),(.035,.112),(.062,.064),(.235,.062),(.308,.062),(.378,.061),(.451,.061),(.497,.061),(.507,.05)]
        n = 14
        vs = [(x+r*cos(tau*j/n),-16.83+r*sin(tau*j/n),.068+h) for h,r in rings for j in range(n)]
        faces,colors=[],[]
        for row in range(len(rings)-1):
            for j in range(n):
                p,q = n*row+j,n*row+(j+1)%n
                faces.append((p,q,q+n,p+n))
                colors.append('Ochre' if row in (3,5) else 'Flame')
        faces.append(tuple(range(len(vs)-n,len(vs))))
        port.mesh('08 • Reflective posts',colors+['Flame'],vs,faces)


def forecourt():
    # Survey ground: road +24 mm, pedestrian paving +45 mm. A nearly flush
    # apron avoids a step in the foot route. Keep the long striping on the edges.
    b = port.box
    b('04 • Joint bed','Basalt',0,-6.65,.054,9.82,14.1,.056,.018)
    b('04 • Front curb','Basalt',0,-13.69,.071,9.84,.12,.072,.018)
    b('05 • Clipped green','Turf',0,-3.22,.089,7.55,5.84,.058)
    for side in (-1,1):
        b('05 • Lawn trim','Basalt',side*3.80,-3.22,.086,.046,5.84,.046)
        railing(side*4.86, -1.05, -13.35, .55, 6)
        railing(side*14.45, -2.65, -16.65, 1.02, 7)
        bollard(side*4.42,-14.16,side*.48)
    # Stone paving with real joints, not a flat solid over the existing brick pattern.
    for col in range(26):
        x = (col-12.5)*.377
        inset = abs(x)<3.77
        start, count = (-6.14,10) if inset else (.40,19)
        width = (start+13.63)/count
        for row in range(count):
            y = start-width*(row+.5)
            key = 'Basalt' if col in (2,23) else 'Ashlar'
            b('04 • Sawn pavers',key,x,y,.082,.371,width-.007,.018)
    for i in range(-3,4):
        bollard(i*1.49,-16.4+.12*i*i,i*.085)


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
forecourt()
approach()
for side in (-1,1):
    kiosk(side)
sculpture()
# The ribbon should barely break the name wall silhouette at street level.
# Keep its real centreline and reduce the original 7.23 m study as one assembly.
for vertices,_,_ in epoch.parts.values():
    vertices[:] = [tuple(.38*c for c in v) for v in vertices]
port.export(split=True)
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
    bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,.043))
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
    views = [camera('01_Arrival',(.42,-12,1.67),(0,0,1.425),39,1560,790),
             camera('02_Frontage',(-5,-41,6.25),(0,-4,1.37),25,2020,725),
             camera('03_ETimes',(2.22,22.49,1.32),(.20,28,1.37),57,1060,1170),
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
        bpy.ops.object.light_add(type='AREA',location=(-.4,26.4,1.2))
        light = bpy.context.object
        light.rotation_euler = Vector((.26,1,.6)).to_track_quat('-Z','Y').to_euler()
        light.data.energy = 46
        light.data.size = 3
        frame(camera('05_Dusk',(-4.3,-12,1.55),(0,0,1.825),37,1460,756))
        bpy.ops.render.render(write_still=True)


presentation()
