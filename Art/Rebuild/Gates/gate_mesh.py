"""Builders for the side entrances. +X right from the street, +Y inward, Z up, metres."""
import json
import math
import re
import uuid
from collections import defaultdict
from pathlib import Path
import bpy
import bmesh
from mathutils import Vector, Matrix

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[2] / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Gates'
PORTAL = OUT.parent / 'Portal'
OUT.mkdir(exist_ok=True, parents=True)


def write(path, data):
    path.write_text('\n'.join(s.rstrip() for s in data.splitlines())+'\n', encoding='utf8', newline='\n')


def meta(path, body):
    uid = uuid.uuid5(uuid.NAMESPACE_URL, 'feicui-campus/rebuild/gates/'+path.name).hex
    write(Path(str(path)+'.meta'), f'fileFormatVersion: 2\nguid: {uid}\n'+body)


def guid(path):
    return re.search(r'(?m)^guid: (\w+)', Path(str(path)+'.meta').read_text('utf8'))[1]


# Reuse existing URP finishes by GUID, including their normal maps. The north
# entrance and its source, images, materials, and importers are read-only here.
materials, refs = {}, {}


def finish(key, template, tint=None, smooth=None, metal=None):
    path = PORTAL/('Danxia'+template+'.mat') if '/' not in template else OUT.parent/(template+'.mat')
    text = path.read_text('utf8')
    if tint:
        dest = OUT/('Gate'+key+'.mat')
        text = text.replace(path.stem, dest.stem)
        c = [int(tint[i:i+2],16)/255 for i in (0,2,4)]
        rgba = '{r: %.6f, g: %.6f, b: %.6f, a: 1}' % tuple(c)
        for field, value in [('Color',rgba),('BaseColor',rgba),('Smoothness',smooth),('Metallic',metal)]:
            if value is not None:
                text = re.sub(r'(?m)^    - _'+field+': .*','    - _'+field+': '+str(value),text)
        write(dest,text)
        meta(dest,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000')
        path = dest
    mat = bpy.data.materials.new(path.stem)
    materials[key] = mat
    refs[mat.name] = guid(path)
    rgb = [float(v) for v in re.findall(r'[rgb]: ([.\d]+)',re.search(r'_BaseColor: .*',text)[0])]
    mat.diffuse_color = (*[v**2.2 for v in rgb],1)
    mat.roughness = 1-float(re.search(r'_Smoothness: ([.\d]+)',text)[1])
    mat.metallic = float(re.search(r'_Metallic: ([.\d]+)',text)[1])
    if 'Mineral' not in bpy.data.images:
        img = bpy.data.images.load(str(PORTAL/'Mineral.png'))
        img.name = 'Mineral'
        img.pack()
    if guid(PORTAL/'Mineral.png') in text:
        mat.use_nodes = True
        tree = mat.node_tree
        img = tree.nodes.new('ShaderNodeTexImage'); img.image = bpy.data.images['Mineral']
        mix = tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'
        mix.inputs[0].default_value = 1; mix.inputs[1].default_value = mat.diffuse_color
        img.location = (-660,300); mix.location = (-310,320)
        tree.links.new(img.outputs[0],mix.inputs[2])
        tree.links.new(mix.outputs[0],tree.nodes.get('Principled BSDF').inputs['Base Color'])


def palette():
    meta(OUT,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')
    for k in ('Ashlar','Basalt','Alloy','Enamel','Gilt','Flame','Opal','Shadow','Glass','Transom','Ochre','Road','Turf'):
        finish(k,k)
    finish('Asphalt','Roads/RoadAsphalt')
    finish('Paver','Roads/RoadWalkSlabs')
    finish('Rose','Roads/RoadTerracotta')
    finish('Iron','Shadow','222B2D',.46,.38)
    finish('Grey','Ashlar','A9A29B',.34)
    finish('Shell','Ashlar','E8DCD4',.44)
    finish('Garnet','Porphyry','A14B42',.55)
    finish('Clay','Porphyry','F3B48A',.30)
    finish('Ink','Shadow','46281E',.47,.35)
    finish('Cyan','Glass','2992A2',.83,.29)
    finish('Pane','Glass','45ACAE',.82,.31)
    finish('Sign','Enamel','1B4980',.41)
    finish('Leaves','Turf','548E48',.11)


def xyz(x,y,z):
    return dict(x=round(x,4),y=round(z,4),z=round(y,4))


class Gate:
    def __init__(self,name):
        self.name = name
        self.parts = defaultdict(list)
        self.group = '01 Ground'
        self.fixtures, self.trees, self.lights, self.washes = [], [], [], []
        self.deck = []

    def mesh(self,m,points,faces,smooth=False):
        self.parts[self.group].append((m,list(points),list(faces),smooth))

    def prism(self,m,low,high):
        # Same winding for both rings, counterclockwise looking down.
        n = len(low)
        faces = [tuple(reversed(range(n))),tuple(range(n,2*n))]
        faces += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        self.mesh(m,low+high,faces)

    def slab(self,m,points,lo,hi):
        self.prism(m,[(x,y,lo) for x,y in points],[(x,y,hi) for x,y in points])

    def taper(self,m,a,b,c,d,near,far):
        # Bridge a raised apron to the road layer without a vertical lip across the lane.
        self.prism(m,[(x,y,-.016) for x,y in (a,b,c,d)],
                   [(*a,near),(*b,near),(*c,far),(*d,far)])

    def box(self,m,x,y,z,w,d,h,cut=0,rot=None):
        a,b,c = w*.5,d*.5,h*.5
        assert min(a,b,c)>0, (self.group,w,d,h)
        if cut:
            r = min(a*.94,b*.94,cut)
            xy = [(-a+r,-b),(a-r,-b),(a,-b+r),(a,b-r),(a-r,b),(-a+r,b),(-a,b-r),(-a,-b+r)]
        else:
            xy = [(-a,-b),(a,-b),(a,b),(-a,b)]
        def layer(k):
            if rot: return [Vector((x,y,z)) + rot @ Vector((i,j,k)) for i,j in xy]
            return [(x+i,y+j,z+k) for i,j in xy]
        self.prism(m,layer(-c),layer(c))

    def bar(self,m,a,b,w,d=None):
        a,b = Vector(a),Vector(b)
        self.box(m,*((a+b)*.5),w,d or w,(b-a).length,rot=(b-a).to_track_quat('Z','Y').to_matrix())

    def turn(self,m,x,y,profile,n=16):
        v = [(x+r*math.cos(i*math.tau/n),y+r*math.sin(i*math.tau/n),z) for z,r in profile for i in range(n)]
        f = [(j+i,j+(i+1)%n,j+(i+1)%n+n,j+i+n) for j in range(0,len(v)-n,n) for i in range(n)]
        f += [tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))]
        self.mesh(m,v,f,True)

    def bush(self,x,y,z,rx,ry,rz,mat='Leaves',seed=0):
        n=12
        rings=[-1.47,-1.03,-.55,0,.56,1.01,1.47]
        v=[]
        for k,lat in enumerate(rings):
            for i in range(n):
                a = (i+.29*k)*math.tau/n
                r = math.cos(lat)*(1+.075*math.sin(i*7.7+k*13.1+seed*17.2))
                v.append((x+r*rx*math.cos(a),y+r*ry*math.sin(a),z+rz*math.sin(lat)))
        f=[(j+i,j+(i+1)%n,j+(i+1)%n+n,j+i+n) for j in range(0,len(v)-n,n) for i in range(n)]
        f += [tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))]
        self.mesh(mat,v,f,True)

    def fixture(self,label,x,y,z,w,d,h,yaw=0):
        self.fixtures.append(dict(name=label,center=xyz(x,y,z),size=xyz(w,d,h),yaw=round(yaw,3)))

    def wall(self,label,a,b,h,d=.15):
        dx,dy=b[0]-a[0],b[1]-a[1]
        self.fixture(label,(a[0]+b[0])/2,(a[1]+b[1])/2,h/2,math.hypot(dx,dy),d,h,-math.degrees(math.atan2(dy,dx)))

    def tree(self,x,y,height):
        self.trees.append(xyz(x,y,height))

    def lamp(self,x,y,z):
        self.lights.append(xyz(x,y,z))

    def wash(self,origin,target,reach,power):
        self.washes.append(dict(origin=xyz(*origin),target=xyz(*target),reach=reach,power=power))

    def letters(self,body,m,x,y,z,w,h,depth=.022,turn=0,brush=None,lean=0):
        # The six handwritten silhouettes come from the project's own rectified trace.
        if brush is not None:
            curve=bpy.data.curves.new(body,'CURVE'); curve.dimensions='2D'; curve.fill_mode='BOTH'
            for line in brush:
                p = curve.splines.new('POLY'); p.use_cyclic_u=True; p.points.add(len(line)*2-1)
                for i,(a,b) in enumerate(line):
                    for j in (0,1):
                        u,v=line[(i+2*j-1)%len(line)]
                        p.points[2*i+j].co=((.8*a+.2*u)/200,-(.8*b+.2*v)/200,0,1)
        else:
            curve=bpy.data.curves.new(body,'FONT'); curve.body=body; curve.resolution_u=3
            font='simhei.ttf' if not body.isascii() else 'arialbd.ttf'
            curve.font=bpy.data.fonts.get(font) or bpy.data.fonts.load('C:/Windows/Fonts/'+font)
            curve.font.name=font
        curve.extrude=.013
        o=bpy.data.objects.new(body,curve); bpy.context.scene.collection.objects.link(o)
        bpy.context.view_layer.update()
        mesh=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bm=bmesh.new(); bm.from_mesh(mesh)
        bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.000008)
        bm.to_mesh(mesh);bm.free()
        lo,hi=[Vector(tuple(fn(v.co[j] for v in mesh.vertices) for j in range(3))) for fn in (min,max)]
        rot=Matrix.Rotation(turn,3,'Z'); v=[]
        for pt in mesh.vertices:
            a,b,c=[(pt.co[j]-lo[j])/(hi[j]-lo[j])-.5 for j in range(3)]
            v.append(Vector((x,y,z))+rot@Vector((a*w,-c*depth-lean*b*h,b*h)))
        self.mesh(m,v,[f.vertices[:] for f in mesh.polygons])
        bpy.data.objects.remove(o,do_unlink=True); bpy.data.meshes.remove(mesh); bpy.data.curves.remove(curve)

    def school(self,mat,spacing,y,z,w,h,lean=0):
        trace=json.loads((HERE.parent/'Portal/inscription.json').read_text('utf8'))
        for i,ch in enumerate('合肥工业大学'):
            l,r = (0,280,495,655,860,1030,1250)[i:i+2]
            curves=[c for c in trace if l<=c[0][0]<r]
            self.letters(ch,mat,(i-2.5)*spacing,y,z,w*(1.1,.93,.88,.96,1,.98)[i],
                         h*(.96,.92,.55,.88,.9,1)[i],.078,brush=curves,lean=lean)

    def object(self,label,parts,collection):
        v,f,slots,smooth=[],[],[],[]
        for m,pts,faces,soft in parts:
            n=len(v); v.extend(pts)
            f.extend(tuple(n+i for i in face) for face in faces)
            slots.extend([m]*len(faces)); smooth.extend([soft]*len(faces))
        data=bpy.data.meshes.new(label);data.from_pydata(v,[],f)
        assert not data.validate(verbose=True),label
        keys={s:i for i,s in enumerate(dict.fromkeys(slots))}
        for k in keys: data.materials.append(materials[k])
        uv=data.uv_layers.new(name='Metre projections')
        for p,mat,soft in zip(data.polygons,slots,smooth):
            p.material_index=keys[mat];p.use_smooth=soft
            axis=max(range(3),key=lambda j:abs(p.normal[j]))
            scale=3.2 if mat=='Asphalt' else 3.6 if mat in ('Paver','Turf','Rose') else 1.65
            for j in p.loop_indices:
                x,y,z=v[data.loops[j].vertex_index];a,b=((y,z),(x,z),(x,y))[axis]
                uv.data[j].uv=(a/scale,b/scale)
        o=bpy.data.objects.new(label,data);collection.objects.link(o)
        return o

    def publish(self,offset):
        layer=bpy.data.collections.new(self.name);bpy.context.scene.collection.children.link(layer)
        for label,parts in self.parts.items():
            self.object(label,parts,layer).location=(*offset,0)
        o=self.object(self.name,[part for group in self.parts.values() for part in group],layer)
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True);bpy.context.view_layer.objects.active=o
        path=OUT/(self.name+'.fbx')
        bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},bake_anim=False,
            apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',
            path_mode='STRIP',mesh_smooth_type='OFF',use_triangles=True)
        mappings=''.join('  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: '+m.name+
                         '\n    second: {fileID: 2100000, guid: '+refs[m.name]+', type: 2}\n' for m in o.data.materials)
        template=(OUT.parent/'Site/NorthGateway.fbx.meta').read_text('utf8').split('ModelImporter:',1)[1]
        meta(path,'ModelImporter:'+template.replace('  externalObjects: {}','  externalObjects:\n'+mappings.rstrip()).replace('animationType: 2','animationType: 0'))
        p=OUT/(self.name+'Layout.json')
        layout=dict(fixtures=self.fixtures,trees=self.trees,lights=self.lights,washes=self.washes)
        if self.deck:
            columns=len(self.deck[0])
            assert columns>1 and all(len(r)==columns for r in self.deck)
            layout.update(deckColumns=columns,deck=[xyz(*v) for row in self.deck for v in row])
        write(p,json.dumps(layout,ensure_ascii=False,indent=1))
        meta(p,'TextScriptImporter:\n  externalObjects: {}')
        mesh=o.data;mesh.calc_loop_triangles()
        print(self.name,len(mesh.loop_triangles),'triangles',len(self.fixtures),'colliders',len(self.trees),'trees',flush=True)
        bpy.data.objects.remove(o,do_unlink=True);bpy.data.meshes.remove(mesh)
