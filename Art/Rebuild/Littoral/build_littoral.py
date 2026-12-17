"""Blender 5.3 background authoring and FBX export. See README.md for commands."""
from pathlib import Path
from math import cos, sin, pi, tau
import json
import random
import sys

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
CAMPUS = HERE.parents[2]/'FeicuiCampus'
OUT = CAMPUS/'Assets/FeicuiCampus/Resources/Rebuild/Littoral'
LOG = CAMPUS/'Logs/Littoral'
PLAN = json.loads((LOG/'plants.json').read_text('utf8'))
WATER = PLAN['level']
UP = Vector((0, 0, 1))


def ray(a):
    return Vector((cos(a), sin(a), 0))


class Batch:
    """One material, continuous UVs within each blade or petal. Vertices are in bed space."""
    def __init__(self, fine):
        self.fine = fine
        self.vertices, self.uv, self.faces = [], [], []

    def vertex(self, p, tile, u, v):
        self.uv.append(((tile%4+.033+u*.934)*.25, (3-tile//4+.033+v*.934)*.25))
        self.vertices.append(p)
        return len(self.vertices)-1

    def join(self, a, b, loop=False):
        for j in range(len(a) if loop else len(a)-1):
            k = (j+1)%len(a)
            self.faces.extend(((a[j],a[k],b[j]),(b[j],a[k],b[k])))

    def sail(self, foot, head, width, yaw, tile):
        across = ray(yaw)*(.5*width)
        a, b, c, d = [self.vertex(p, tile, u, v) for p,u,v in
                      [(foot-across,0,0),(foot+across,1,0),(head-across,0,1),(head+across,1,1)]]
        self.faces.extend([(a,b,c),(c,b,d)])

    def pipe(self, a, b, radius, tile=11, sides=3, flare=.75):
        axis = (b-a).normalized()
        cross = axis.orthogonal().normalized()
        other = axis.cross(cross)
        def ring(p, r, t):
            return [self.vertex(p + r*(cross*cos(i*tau/sides)+other*sin(i*tau/sides)),
                                tile, .14+.72*i/sides, t) for i in range(sides)]
        base = ring(a,radius,.02)
        top = ring(b,radius*flare,.96)
        self.join(base,top,True)
        if sides>3:
            for j in range(1,sides-1):
                self.faces.append((top[0],top[j],top[j+1]))

    def rush(self, p, h, rng):
        bearing = rng.random()*tau
        dry = rng.random() < .28
        start = p-UP*.085
        for j in range(3 if self.fine else 2):
            az = bearing + j*1.09
            lean = ray(az+.8)*rng.uniform(-.075,.075)*h
            top = p + lean + UP*h*rng.uniform(.66,.90)
            self.sail(start, top, h*rng.uniform(.61,.74), az, 12+(j+dry)%2)
        if self.fine:
            for i in range(12):
                az = bearing + i*2.39996 + rng.uniform(-.17,.17)
                d, side = ray(az), ray(az-pi*.5)
                reach = rng.uniform(.10,.39)
                height = h*rng.uniform(.68,1.06)*(1-.72*reach)
                twist = rng.uniform(-.75,.75)
                width = h*rng.uniform(.014,.027)
                tile = rng.choice([4,4,5,5,7,6 if dry else 4])
                base = start+d*.035*h
                prev = None
                for t, w in [(0,.73),(.46,1),(.79,.57),(1,.035)]:
                    mid = base + d*h*reach*(.64*t*t+.36*t) + UP*(height+.08)*(t+reach*2.8*t*(1-t))
                    across = (side*cos(twist*t)+d*sin(twist*t))*width*w
                    row = [self.vertex(mid+across*sign, tile,u,t) for sign,u in [(-1,.02),(1,.98)]]
                    if prev:
                        self.join(prev,row)
                    prev = row
        else:
            # Keep a third, tall and narrow underlying silhouette in the distance.
            self.sail(start,p+UP*.99*h,h*.50,bearing+2.16,12)
        stalks = random.Random(int(bearing*1e6))
        for _ in range(stalks.choices([0,1,2,3],[38,34,21,7])[0]):
            az = stalks.uniform(0,tau)
            top = p+UP*stalks.uniform(.85,1.14)*h+ray(az)*stalks.uniform(.07,.28)*h
            tip = top+UP*h*stalks.uniform(.20,.31)+ray(az)*h*.103
            if self.fine:
                self.pipe(start,top,.0055*h)
            else:
                self.sail(start,top,.016*h,az+.8,11)
            for a in (az, az+pi*.5):
                self.sail(top-.03*h*UP,tip,.131*h,a,14)

    def pad(self, center, radius, az, tile, slope, lotus):
        # A radial notch distinguishes the flat water-lily from the cupped lotus shield.
        n = (17 if self.fine else 8) if lotus else (14 if self.fine else 7)
        root = self.vertex(center, tile, .5,.5)
        rings = [.54,1.] if lotus and self.fine else [1.]
        prev = []
        for r in rings:
            rim = []
            for j in range(n if lotus else n+1):
                f = tau*j/n if lotus else .163+(tau-.326)*j/n
                a = az+f
                flutter = .044*cos(5*a+az)+.023*sin(9*a)+.032*cos(3*a)
                z = (r*slope*sin(f+.7) + r*r*(.21+flutter*1.7)) if lotus else (r*.039+flutter*.49*r)
                q = center + ray(a)*(radius*r*(1+flutter*.65)) + UP*radius*z
                rim.append(self.vertex(q,tile,.5+.48*r*cos(f),.5+.48*r*sin(f)))
            if prev:
                self.join(prev,rim,lotus)
            else:
                for j in range(n):
                    self.faces.append((root,rim[j],rim[(j+1)%len(rim)]))
            prev = rim

    def blossom(self, pos, radius, angle, lotus, bud=False):
        # Alternate the calyx, spreading guard petals and the high inner bowl.
        if not self.fine:
            for az in [angle,angle+pi*.5]:
                self.sail(pos-UP*radius*.15,pos+UP*radius*1.13,radius*1.92,az,15)
            return
        whorls = [(7,.36,1.07,.23),(5,.22,1.15,.18)] if bud else [
            (9,.97,.50,.29),(7,.77,.86,.29),(6,.48,1.01,.235)]
        for ring,(count,reach,rise,width) in enumerate(whorls):
            for j in range(count):
                a = angle+j*tau/count+ring*2.01
                d, side = ray(a), ray(a-pi*.5)
                tile = 8 if lotus else 9
                if bud and ring==0 and j%2==0:
                    tile = 4
                prev = None
                for t,w in [(0,.22),(.44,.94),(.73,.83),(1,.035)]:
                    radial = .048+reach*(1.28*t-.28*t*t)
                    if bud:
                        radial *= 1.05-.9*t*t
                    z = rise*(.39*t+.61*t*t)*(1+.077*sin(a*7.3))+ring*.026
                    mid = pos+radius*(d*radial+UP*z)
                    row = []
                    for sign in [-1,0,1]:
                        fold = (UP*.64-d*.50)*(abs(sign)*w*.092)
                        row.append(self.vertex(mid+radius*(side*sign*w*width+fold),tile, .5+.44*sign,t))
                    if prev:
                        self.join(prev,row)
                    prev = row
        if not bud:
            self.pipe(pos, pos+UP*.54*radius, .12*radius,10,8,1.42)
            for j in range(17):
                d = ray(angle+j*tau/17)
                a = pos + d*radius*.096 + UP*radius*.10
                b = pos + d*radius*.285 + UP*radius*(.54+.085*cos(j*4.1))
                self.sail(a,b,.074*radius,angle+j*tau/17+pi*.5,10)

    def raft(self, p, scale, rng, lotus):
        angle = rng.random()*tau
        h = (.43 if lotus else .031)*scale
        flower = p + UP*h
        if lotus:
            flower += ray(angle)*.06
            if self.fine:
                self.pipe(p-UP*.084,flower,.007)
            else:
                self.sail(p-UP*.08,flower,.014,angle,11)
        blooming = lotus or rng.random()<.72
        if blooming:
            self.blossom(flower, (.119 if lotus else .078)*scale, angle, lotus)
        count = rng.randint(4,5) if lotus else rng.randint(5,7)
        for j in range(count):
            az = angle+(j+rng.uniform(-.17,.17))*tau/count
            size = scale*rng.uniform(.116,.185) if lotus else rng.uniform(.068,.115)*scale
            radial = rng.uniform(.18,.309) if lotus else rng.uniform(.146,.248)
            tile = rng.choice([1,2,2,0] if lotus else [0,0,1,3])
            high = lotus and j%3!=1
            z = (rng.uniform(.15,.37)*scale if high else .016+j*.0031)
            center = p+ray(az)*radial+UP*z
            if high:
                foot = p+ray(az)*radial*.55 - UP*.065
                if self.fine:
                    self.pipe(foot,center,.0056)
                else:
                    self.sail(foot,center,.012,az+.5,11)
            self.pad(center, size, az+rng.uniform(-.5,.5), tile, rng.uniform(-.36,.36), high)
        if lotus and rng.random()<.7:
            bud = p+ray(angle+1.45)*.18 + UP*h*1.26
            if self.fine:
                self.pipe(p-UP*.06,bud,.0055)
                self.blossom(bud,.064*scale,angle,True,True)

    def add(self, plant, origin):
        p = Vector((plant['x'],plant['y'],WATER))-origin
        rng = random.Random(plant['seed'])
        start = len(self.vertices)
        if plant['kind']=='rush':
            self.rush(p,plant['size'],rng)
        else:
            self.raft(p,plant['size'],rng,plant['kind']=='lotus')
        reach = max((v-p).xy.length for v in self.vertices[start:])
        assert reach <= plant['radius'], (plant,reach)

    def build(self, parent, collection, material):
        name = parent.name+('_Fine' if self.fine else '_Mass')
        data = bpy.data.meshes.new(name)
        data.from_pydata(self.vertices, [], self.faces)
        data.update()
        assert not data.validate() and len(data.polygons) == len(self.faces)
        data.materials.append(material)
        coords = [component for corner in data.loops for component in self.uv[corner.vertex_index]]
        data.uv_layers.new(name='UVMap').uv.foreach_set('vector',coords)
        data.polygons.foreach_set('use_smooth',[True]*len(data.polygons))
        # Upward-leaning normals give the thin, double-sided foliage a soft sky fill in URP.
        normals = [Vector((v.normal.x,v.normal.y,abs(v.normal.z)+.52)).normalized() for v in data.vertices]
        data.normals_split_custom_set_from_vertices(normals)
        obj = bpy.data.objects.new(name,data)
        collection.objects.link(obj)
        obj.parent = parent
        return obj


def shader():
    mat = bpy.data.materials.new('LirenBotanicals')
    mat.use_nodes = True
    mat.diffuse_color = (.18,.34,.115,1)
    tree = mat.node_tree
    surface = tree.nodes['Principled BSDF']
    surface.inputs['Roughness'].default_value = .72
    image = tree.nodes.new('ShaderNodeTexImage')
    image.image = bpy.data.images.load(str(OUT/'LirenBotanicals.png'))
    image.image.pack()
    image.location = (-620,250)
    tree.links.new(image.outputs['Color'],surface.inputs['Base Color'])
    cut = tree.nodes.new('ShaderNodeMath')
    cut.location = (-270,-120)
    cut.operation = 'GREATER_THAN'
    cut.inputs[1].default_value = .43
    tree.links.new(image.outputs['Alpha'],cut.inputs[0])
    tree.links.new(cut.outputs[0],surface.inputs['Alpha'])
    return mat


def export():
    # Include the per-bed pivots so Unity can switch every pair independently.
    bpy.ops.object.select_all(action='SELECT')
    bpy.context.view_layer.objects.active = bpy.context.scene.objects[0]
    result = bpy.ops.export_scene.fbx(filepath=str(OUT/'LirenBeds.fbx'), use_selection=True,
            object_types={'MESH','EMPTY'}, apply_scale_options='FBX_SCALE_UNITS',
            axis_forward='-Z',axis_up='Y', mesh_smooth_type='OFF',use_triangles=True,
            add_leaf_bones=False,bake_anim=False,path_mode='STRIP',use_custom_props=False)
    assert result=={'FINISHED'}


def studio(scene, beds):
    # The water, camera and sun exist in the authoring scene only, after FBX export.
    rig = bpy.data.collections.new('Preview only | water and daylight')
    scene.collection.children.link(rig)
    def make(name,data):
        obj = bpy.data.objects.new(name,data)
        rig.objects.link(obj)
        return obj
    water = bpy.data.meshes.new('Preview plane')
    water.from_pydata([(x,y,WATER) for x,y in [(-500,-550),(500,-550),(500,500),(-500,500)]],[],[(0,1,2,3)])
    mat = bpy.data.materials.new('Preview only | lake')
    mat.use_nodes=True
    mat.diffuse_color=(.046,.175,.176,1)
    nodes = mat.node_tree.nodes
    surface = nodes['Principled BSDF']
    surface.inputs['Base Color'].default_value = mat.diffuse_color
    surface.inputs['Roughness'].default_value = .23
    surface.inputs['Metallic'].default_value = .26
    wave = nodes.new('ShaderNodeTexNoise')
    wave.inputs['Scale'].default_value=6.7
    wave.inputs['Detail'].default_value=2.
    geo = nodes.new('ShaderNodeNewGeometry')
    bump = nodes.new('ShaderNodeBump')
    bump.inputs['Distance'].default_value=.012
    bump.inputs['Strength'].default_value=.32
    links = mat.node_tree.links
    links.new(geo.outputs['Position'],wave.inputs['Vector'])
    links.new(wave.outputs['Fac'],bump.inputs['Height'])
    links.new(bump.outputs['Normal'],surface.inputs['Normal'])
    water.materials.append(mat)
    make('Preview only | lake',water)
    sun = make('Late morning', bpy.data.lights.new('Sun','SUN'))
    sun.data.energy=3.1
    sun.data.angle=.16
    sun.data.color=(1,.91,.76)
    sun.rotation_euler=(.6,-.58,-.56)
    scene.world = bpy.data.worlds.new('Cool skylight')
    scene.world.use_nodes=True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.61,.77,1,1)
    scene.world.node_tree.nodes['Background'].inputs[1].default_value=.81
    cam = make('Pier garden detail',bpy.data.cameras.new('Normal lens'))
    scene.camera=cam
    cam.data.lens=53
    cam.data.clip_start=.025
    cam.data.clip_end=1600
    garden = next(b for b in beds if b['name']=='PierGarden')
    focus = [p for p in garden['plants'] if p['kind']=='lotus'][1]
    target = Vector((focus['x'],focus['y'],WATER+.23))
    cam.location = target+Vector((3.6,-2.3,1.39))
    cam.rotation_euler = (target-cam.location).to_track_quat('-Z','Y').to_euler()
    scene.render.engine='CYCLES'
    scene.cycles.samples=12
    scene.cycles.use_denoising=True
    scene.cycles.max_bounces=4
    scene.render.resolution_x,scene.render.resolution_y=1360,820
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.filepath='//../../../FeicuiCampus/Logs/Littoral/Detail.png'
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    for area in bpy.context.screen.areas:
        if area.type == 'VIEW_3D':
            view=area.spaces.active
            view.clip_end=1700
            view.clip_start=.03
            view.overlay.show_overlays=False
            view.shading.color_type='TEXTURE'
            view.region_3d.view_distance=4.5
            view.region_3d.view_location=target
            view.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
            view.region_3d.view_perspective='CAMERA'


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.name='励人湖 | littoral • metres'
    scene.unit_settings.system='METRIC'
    scene['source']='© OpenStreetMap contributors • ODbL 1.0 • shore 87494667 / island 89416274'
    scene['basis']='WGS84 117.19785 E, 31.77148 N | X east, Y north, Z up'
    mat=shader()
    groups=[]
    for name in ['Beds | survey pivots','Near | leaves and flowers','Far | grouped masses']:
        g=bpy.data.collections.new(name)
        scene.collection.children.link(g)
        groups.append(g)
    totals=[0,0]
    for bed in PLAN['beds']:
        plants=bed['plants']
        centers=[Vector((p['x'],p['y'],WATER)) for p in plants]
        center=sum(centers,Vector())/len(centers)
        pivot=bpy.data.objects.new(bed['name'],None)
        pivot.empty_display_size=.27
        pivot.location=center
        groups[0].objects.link(pivot)
        for index in [0,1]:
            batch=Batch(index==0)
            for plant in plants:
                batch.add(plant,center)
            obj=batch.build(pivot,groups[index+1],mat)
            totals[index]+=len(obj.data.polygons)
    print('Littoral totals',totals)
    bpy.context.view_layer.update()
    export()
    bpy.ops.object.select_all(action='DESELECT')
    groups[2].hide_render=True
    groups[2].hide_viewport=True
    studio(scene, PLAN['beds'])
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'LirenLittoral.blend'),compress=True)
    if '--preview' in sys.argv:
        scene.render.filepath=str(LOG/'Detail.png')
        bpy.ops.render.render(write_still=True)


if __name__=='__main__':
    main()
