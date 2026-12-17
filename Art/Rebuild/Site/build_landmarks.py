"""Build the Feicui landmark meshes and their Blender look-development scene.

Blender: blender -b -t 6 --python build_landmarks.py -- <repository> [--render]
Geometry coordinates are east, north, up; vertical distances are metres.
"""
import json
import math
import random
import sys
from collections import defaultdict
from pathlib import Path

import bpy
from mathutils import Vector, Matrix
from mathutils.geometry import tessellate_polygon

REPO = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
SOURCE = REPO/'Art/Rebuild/Site'
GAME = REPO/'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Site'
PREVIEW = REPO/'Previews/Rebuild/Site'
RENDER = '--render' in sys.argv
PI = math.pi
TAU = math.tau
PALETTE = {}


def mix(a,b,t):
    return a+(b-a)*t


def sequence(a,b,n):
    return [mix(a,b,i/n) for i in range(n+1)]


def color_foundry(name, hex_value, roughness=.57, metal=0, emission=0):
    rgb = [int(hex_value[i:i+2],16)/255 for i in (0,2,4)]
    linear = [c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in rgb]
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*linear, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = mat.diffuse_color
    shader.inputs['Roughness'].default_value = roughness
    shader.inputs['Metallic'].default_value = metal
    shader.inputs['Emission Color'].default_value = (*linear,1)
    shader.inputs['Emission Strength'].default_value = emission
    PALETTE[name] = {'srgb':hex_value, 'smoothness':1-roughness, 'metallic':metal, 'emission':emission}
    return mat


def relief(mat, scale, strength, distance):
    nt=mat.node_tree
    tex=nt.nodes.new('ShaderNodeTexNoise')
    coord=nt.nodes.new('ShaderNodeTexCoord')
    tex.inputs['Scale'].default_value=scale
    bump=nt.nodes.new('ShaderNodeBump')
    bump.inputs['Strength'].default_value=strength
    bump.inputs['Distance'].default_value=distance
    nt.links.new(coord.outputs['Object'],tex.inputs['Vector'])
    nt.links.new(tex.outputs['Fac'],bump.inputs['Height'])
    nt.links.new(bump.outputs['Normal'],nt.nodes.get('Principled BSDF').inputs['Normal'])


class Assembly:
    def __init__(self,name):
        self.name=name
        self.geometry=defaultdict(lambda:([],[]))
        self.layer=bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(self.layer)

    def mesh(self,label,mat,verts,faces,smooth=False):
        vertices, polygons=self.geometry[(label,mat,smooth)]
        offset=len(vertices)
        vertices.extend(tuple(v) for v in verts)
        polygons.extend([tuple(offset+i for i in f) for f in faces])

    def box(self,label,mat,loc,dim,rotation=None):
        a,b,c=(d*.5 for d in dim)
        vectors=[(-a,-b,-c),(a,-b,-c),(a,b,-c),(-a,b,-c),(-a,-b,c),(a,-b,c),(a,b,c),(-a,b,c)]
        rot=rotation if rotation is not None else Matrix.Identity(3)
        self.mesh(label,mat,[Vector(loc)+rot@Vector(v) for v in vectors],
                  [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])

    def tube(self,label,mat,points,radius,segments=10,closed=False):
        points=[Vector(v) for v in points]
        vertices=[]
        for i,point in enumerate(points):
            tangent=(points[(i+1)%len(points)]-points[(i-1)%len(points)] if closed else
                     points[min(i+1,len(points)-1)]-points[max(i-1,0)]).normalized()
            normal=tangent.cross(Vector((0,1,0)))
            if normal.length<.12:
                normal=tangent.cross(Vector((1,0,0)))
            normal.normalize()
            binormal=tangent.cross(normal).normalized()
            r=radius if isinstance(radius,(int,float)) else radius[i]
            vertices.extend(point+r*(math.cos(a)*normal+math.sin(a)*binormal) for a in sequence(0,TAU,segments)[:-1])
        faces=[]
        count=len(points)
        for i in range(count if closed else count-1):
            for j in range(segments):
                n=(j+1)%segments
                nxt=(i+1)%count
                faces.append((i*segments+j,i*segments+n,nxt*segments+n,nxt*segments+j))
        if not closed:
            faces += [tuple(reversed(range(segments))),tuple(range((count-1)*segments,count*segments))]
        self.mesh(label,mat,vertices,faces,True)

    def bar(self,label,mat,a,b,dims):
        a,b=Vector(a),Vector(b)
        direction=b-a
        horizontal=Vector((0,0,1)).cross(direction)
        if horizontal.length<.0001:
            horizontal=Vector((1,0,0))
        horizontal.normalize()
        depth=direction.normalized().cross(horizontal)
        rotation=Matrix((horizontal,depth,direction.normalized())).transposed()
        self.box(label,mat,(a+b)/2,(*dims,direction.length),rotation)

    def ellipsoid(self,label,mat,center,radii,segments=20,rings=12):
        x,y,z=center
        v=[(x,y,z+radii[2])]
        for polar in sequence(0,PI,rings)[1:-1]:
            for local_angle in sequence(0,TAU,segments)[:-1]:
                v.append((x+radii[0]*math.sin(polar)*math.cos(local_angle),
                          y+radii[1]*math.sin(polar)*math.sin(local_angle),
                          z+radii[2]*math.cos(polar)))
        v.append((x,y,z-radii[2])); f=[]
        for i in range(segments):
            j=(i+1)%segments
            f.append((0,1+i,1+j))
            for ri in range(rings-2):
                k=1+ri*segments
                f.append((k+i,k+segments+i,k+segments+j,k+j))
            k=1+(rings-2)*segments
            f.append((k+j,k+i,len(v)-1))
        self.mesh(label,mat,v,f,True)

    def extrude(self,label,mat,outline,low,high,axis=2):
        outline=[Vector(p) for p in outline]
        n=len(outline)
        def vector(p,d):
            return (p.x,d,p.y) if axis==1 else (p.x,p.y,d)
        vertices=[vector(v,w) for w in (low,high) for v in outline]
        polys=[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        for ids in tessellate_polygon([outline]):
            ix=[j if isinstance(j,int) else outline.index(j) for j in ids]
            polys.extend([tuple(reversed(ix)),tuple(i+n for i in ix)])
        if axis==1:
            polys=[f[::-1] for f in polys]
        self.mesh(label,mat,vertices,polys)

    def publish(self,base_offset=(0,0,0)):
        # Preserve named assemblies for the Blender file. Export one object per assembly
        # with material slots, reducing Unity's scene traversal overhead.
        export_group=bpy.data.collections.new(self.name+'_Export')
        bpy.context.scene.collection.children.link(export_group)
        data=bpy.data.meshes.new(self.name)
        out_v=[]; out_f=[]; mats=[]; slots=[]; shades=[]
        for (label,mat,smooth),(vertices,faces) in self.geometry.items():
            if not vertices:
                continue
            mesh=bpy.data.meshes.new(label)
            mesh.from_pydata(vertices,[],faces)
            mesh.materials.append(mat)
            obj=bpy.data.objects.new(label,mesh)
            self.layer.objects.link(obj)
            obj.location=base_offset
            for f in mesh.polygons:
                f.use_smooth=smooth
            obj['Source']='Original Blender mesh'
            base=len(out_v)
            mesh.calc_loop_triangles()
            out_v.extend(vertices)
            if mat not in mats: mats.append(mat)
            slot=mats.index(mat)
            for tri in mesh.loop_triangles:
                out_f.append(tuple(base+i for i in tri.vertices))
                slots.append(slot)
                shades.append(smooth)
        data.from_pydata(out_v,[],out_f)
        for mat in mats: data.materials.append(mat)
        for face,slot,smooth in zip(data.polygons,slots,shades):
            face.material_index=slot; face.use_smooth=smooth
        obj=bpy.data.objects.new(self.name,data)
        export_group.objects.link(obj)
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active=obj
        out=GAME/(self.name+'.fbx')
        bpy.ops.export_scene.fbx(filepath=str(out),use_selection=True,bake_anim=False,
                                 add_leaf_bones=False,apply_scale_options='FBX_SCALE_UNITS',
                                 axis_forward='-Z',axis_up='Y',mesh_smooth_type='FACE')
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.collections.remove(export_group)
        bpy.data.meshes.remove(data)
        self.layer['Triangles']=len(out_f)
        print(out.name,len(out_f),'triangles')


def catmull(values,samples=9):
    p=[Vector(co) for co in values]
    result=[]
    for i in range(len(p)-1):
        a,b,c,d=p[max(i-1,0)],p[i],p[i+1],p[min(i+2,len(p)-1)]
        for t in sequence(0,1,samples)[:-1]:
            result.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
    return result+[p[-1]]


bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
stone=color_foundry('FC_RoughGranite','767D79',.82)
arch=color_foundry('FC_ArchGranite','555F5D',.67)
mortar=color_foundry('FC_Mortar','505551',.88)
white=color_foundry('FC_WhiteGranite','D3D4CD',.62)
chalk=color_foundry('FC_GreyGranite','B7B9AF',.64)
light=color_foundry('FC_PavingIvory','D1C9BA',.64)
plazagrey=color_foundry('FC_Promenade','A5AAA7',.73)
rose=color_foundry('FC_RoseGranite','AC7776',.61)
seat=color_foundry('FC_RoseRiser','AB4E3F',.72)
sail=color_foundry('FC_CanopyCloth','F4E8CB',.63)
binding=color_foundry('FC_CanopyWebbing','D9CCAC',.7)
steel=color_foundry('FC_PowderAluminum','D9E0DD',.36,.21)
galvanized=color_foundry('FC_Cables','758585',.45,.58)
black=color_foundry('FC_CharcoalIron','303A3B',.42,.48)
bronze=color_foundry('FC_AnodizedBronze','A4743F',.36,.72)
bronze_light=color_foundry('FC_AnodizedHighlight','C59554',.34,.68)
glass=color_foundry('FC_BlueSteelGlass','577885',.19,.28)
glass_dark=color_foundry('FC_BlueSteelShadow','46616C',.20,.35)
asphalt=color_foundry('FC_RoughAsphalt','535956',.86)
lantern=color_foundry('FC_OpalLamp','FBCD8F',.24,0,.36)
orange=color_foundry('FC_RescueOrange','E96839',.41)
wood=[color_foundry('FC_Cedar'+str(i),v,.65) for i,v in enumerate(('925D3F','A66F4B','AA7653','876047','B07A58'))]
for m in [stone,arch,white,chalk,light,rose,seat,*wood]: relief(m,13,.21,.013)


def bridge():
    b=Assembly('WhiteEgretBridge')
    start,end=-144.,54.6
    middle=(start+end)*.5
    width=2.10
    footing=-1.75
    arches=[(middle-36.5,15.4,3.43),(middle,20.5,4.64),(middle+36.5,15.4,3.43)]
    def deck(x):
        return 2.05*(1-math.cos(TAU*(x-start)/(end-start)))
    def lower(x):
        for cx,half,rise in arches:
            if abs(x-cx)<=half:
                radius=(half**2+rise**2)/(2*rise)
                return footing+rise-radius+math.sqrt(radius**2-(x-cx)**2)
        return footing
    xs=set(sequence(start,end,260))
    for cx,h,r in arches: xs.update((cx-h,cx+h))
    xs=sorted(xs)
    for a,c in zip(xs,xs[1:]):
        d,e=deck(a),deck(c)
        sa,sb=lower(a),lower(c)
        b.mesh('Vaulted deck bedding', mortar,[(a,-width,sa),(c,-width,sb),(c,-width,e),(a,-width,d),
                                                (a,width,sa),(c,width,sb),(c,width,e),(a,width,d)],
               [(0,1,2,3),(5,4,7,6),(4,5,1,0)])
        for side in (-1,1):
            b.bar('Dressed string course',arch,(a,side*2.09,d-.085),(c,side*2.09,e-.085),(.20,.18))
    for a,c in zip(sequence(start,end,186),sequence(start,end,186)[1:]):
        for j in range(5):
            u=mix(-width,width,j/5)+.009
            v=mix(-width,width,(j+1)/5)-.009
            q1,q2=a+.009,c-.009
            face=[(q1,u,deck(q1)+.004),(q2,u,deck(q2)+.004),(q2,v,deck(q2)+.004),(q1,v,deck(q1)+.004)]
            b.mesh('Blue-grey river stone flags', (chalk,light,stone)[(j+int(a*2))%3] if j in (0,4) else light, face,[(0,1,2,3)])
    b.mesh('Deck joint backing', chalk,[(x,y,deck(x)-.012) for x in xs for y in (-width,width)],
           [(2*i,2*i+2,2*i+3,2*i+1) for i in range(len(xs)-1)])
    rng=random.Random(1982)
    facets=[stone,chalk,arch,stone]
    # Recessed mortar and staggered polygonal ashlar, clipped to the three openings.
    for row in range(10):
        h=footing+.45*row
        x=start-.8*(row%2)
        while x<end:
            length=rng.uniform(.54,1.15)
            a,c=max(x+.021,start),min(x+length-.021,end)
            if c-a>.12:
                mid=(a+c)*.5
                lip=max(lower(a),lower(c),lower(mid))+.07
                floor=max(h,lip)
                ceiling=min(h+.40, deck(a)-.19, deck(c)-.19)
                if ceiling-floor>.12:
                    bevel=.045
                    points=[(a+bevel,floor),(c-bevel,floor),(c,floor+bevel),(c,ceiling-bevel),
                            (c-bevel,ceiling),(a+bevel,ceiling),(a,ceiling-bevel),(a,floor+bevel)]
                    for side in (-1,1):
                        out=width+rng.uniform(.025,.067)
                        b.extrude('Staggered weathered ashlar',rng.choice(facets),points,
                                  min(side*width,side*out),max(side*width,side*out),axis=1)
            x+=length
    for cx,half,rise in arches:
        r=(half*half+rise*rise)/(2*rise)
        sweep=math.asin(half/r)
        centre=footing+rise-r
        for i in range(29):
            a= mix(-sweep,sweep,i/29)+.017/r
            d= mix(-sweep,sweep,(i+1)/29)-.017/r
            ring=[(cx+p*math.sin(q),centre+p*math.cos(q)) for p,q in [(r,a),(r,d),(r+.37,d),(r+.37,a)]]
            for side in (-1,1):
                b.extrude('Radial arch voussoirs',arch if i%4 else stone,ring,
                          min(side*2.075,side*2.22),max(side*2.075,side*2.22), axis=1)
        for side in (-1,1):
            x=cx; z=lower(x)+.205
            b.box('Raised keystone',stone,(x,side*2.247,z),(.24,.095,.44))
    posts=sequence(start+.30,end-.30,66)
    for side in (-1,1):
        y=side*1.91
        for i,x in enumerate(posts):
            z=deck(x)
            b.box('Stone baluster socket',chalk,(x,y,z+.075),(.39,.38,.15))
            b.box('Stone baluster',white,(x,y,z+.48),(.28,.31,.81))
            b.box('Dressed post cap',white,(x,y,z+.91),(.39,.39,.105))
            for face in (-1,1):
                b.box('Recessed vertical post inlay',chalk,(x,y+face*.157,z+.46),(.12,.018,.53))
            if i < len(posts)-1:
                next_x=posts[i+1]
                nz=deck(next_x)
                for elevation,cross,mat in ((.10,(.27,.15),white),(.75,(.31,.14),white)):
                    b.bar('Parapet coping',mat,(x,y,z+elevation),(next_x,y,nz+elevation),cross[::-1])
                a,c=x+.20,next_x-.20
                b.bar('Recessed stone railing screen',white,(a,y,deck(a)+.325),(c,y,deck(c)+.325),(.43,.235))
                for xx in (mix(a,c,.21),mix(a,c,.78)):
                    b.box('Screen muntin',white,(xx,y,deck(xx)+.565),(.16,.24,.23))
                for face in (-1,1):
                    b.bar('Inset railing panel',chalk,(a+.10,y+face*.124,deck(a)+.321),(c-.10,y+face*.124,deck(c)+.321),(.23,.014))
            if i % 8 == 4:
                b.tube('Bridge lantern upright',white,[(x,y,z+.01),(x,y,z+2.16)],[.052,.041],10)
                b.tube('Bridge lantern finial',black,[(x,y,z+2.10),(x,y,z+2.33)],[.081,.117],10)
                b.ellipsoid('Warm opal lantern',lantern,(x,y,z+2.43),(.139,.139,.186))
                b.tube('Bridge lantern canopy',black,[(x,y,z+2.54),(x,y,z+2.60),(x,y,z+2.65)],[.18,.194,.091],10)
                for angle in sequence(0,TAU,4)[:-1]:
                    pos=Vector((x,y,z)); d=Vector((math.cos(angle),math.sin(angle),0))
                    b.tube('Lantern cage',black,[pos+.093*d+Vector((0,0,2.24)),pos+.154*d+Vector((0,0,2.515)),pos+.178*d+Vector((0,0,2.56))],.014,6)
    x=middle+.91
    for y in (-2.15,2.15):
        z=deck(x)+.49
        for i in range(16):
            pts=[(x+.289*math.cos(a),y,z+.289*math.sin(a)) for a in sequence(i*TAU/16,(i+1)*TAU/16,5)]
            b.tube('Lifesaver and reflective bands',white if i%4==0 else orange,pts,.052,8)
    return b


def plaza():
    p=Assembly('DongfengPlaza')
    h,r,tread,step=.075,10.6,.91,.152
    def at(radius,a,z):
        return (radius*math.cos(a),radius*math.sin(a),z)
    def ring(a,b,inside,outside,z0,z1,mat,label):
        p.mesh(label,mat,[at(inside,a,z0),at(outside,a,z0),at(outside,b,z1),at(inside,b,z1)],[(0,1,2,3)])
    angles=sequence(0,TAU,160)
    band_edges=[0.,2.46,2.70,5.04,5.28,7.62,7.86,10.37,10.60]
    for si,(a,b) in enumerate(zip(angles,angles[1:])):
        for j,(inside,outside) in enumerate(zip(band_edges,band_edges[1:])):
            ring(a,b,inside,outside,h,h,(rose if j%2!=0 else light),'Circular granite and rose inlay')
        p.mesh('Stone stage coping',seat,[at(r,a,-.77),at(r,b,-.77),at(r,b,h),at(r,a,h)],[(0,1,2,3)])
    for a in sequence(0,TAU,12)[:-1]:
        w=.005
        ring(a-w,a+w,2.58,r-.12,h+.002,h+.002,rose,'Radial rose granite inlay')
    for row in range(7):
        rj=1.21+row*1.32
        for a,b in zip(angles,angles[1:]):
            ring(a,b,rj,rj+.004,h+.0025,h+.0025,seat,'Stone floor expansion joints')
    for i in range(11):
        a=i*TAU/11
        for sign in (-1,1):
            p.bar('Paving block radial joints',seat,at(.1,a+sign*.045,h+.0018),at(r-.12,a+sign*.045,h+.0018),(.014,.007))
    def taper(a):
        deg=math.degrees(a)
        # Same smooth taper and dimensions as the ramp's walkable collision shell.
        return max(0,min(1,min(deg-5,175-deg)/15.))
    angles=sequence(math.radians(5),math.radians(175),96)
    for i,(a,b) in enumerate(zip(angles,angles[1:])):
        ta,tb=taper(a),taper(b)
        for j in range(6):
            inner=r+j*tread
            z0,z1=h+(j+1)*ta*step,h+(j+1)*tb*step
            ring(a,b,inner,inner+tread,z0,z1,seat if i%24 not in (0,1,2) else light,'Fan-shaped terracotta seating')
            ring(a,b,inner+.018,inner+.114,z0+.006,z1+.006,rose,'Rose nosing strips')
            p.mesh('Sculpted amphitheatre risers',seat,[at(inner,a,z0-step*ta),at(inner,b,z1-step*tb),
                   at(inner,b,z1),at(inner,a,z0)],[(0,1,2,3)])
            if i%3==0:
                p.bar('Radial tread block seam',seat,at(inner+.15,a,z0+.002),at(inner+tread,a,z0+.002),(.011,.005))
        rim=r+6*tread
        za,zb=h+6*step*ta,h+6*step*tb
        ring(a,b,rim,rim+1.14,za,zb,light,'Upper seating concourse')
        p.mesh('Promenade ramps',plazagrey,[at(rim+1.14,a,za),at(rim+4.62,a,h),
                                          at(rim+4.62,b,h),at(rim+1.14,b,zb)],[(0,1,2,3)])
    # Laced triangular masts and load-bearing cables reproduce the visible structure
    # in the university aerial reference. Collision uses the same foot coordinates.
    feet=[(-15.2,6.1,.56),(-5.3,15,.96),(4.7,15.25,.96),(15.15,6.15,.65)]
    tips=[(-14.6,3.7,10.85),(-6.3,10.95,12.9),(5.65,10.95,13.45),(14.6,3.7,12.1)]
    lows=[(-12.1,15.7,.37,3.0),(-1.85,19.1,.37,2.55),(11.,15.55,.49,2.9)]
    guy=[(-19.46,8.5,.17),(-9.,20.25,.18),(8.,21.,.18),(19.5,9.1,.18)]
    for foot,tip,anchor in zip(feet,tips,guy):
        a,top=Vector(foot),Vector(tip)
        p.box('Inlaid granite mast footing',chalk,a,(.76,.76,.30))
        a=a+Vector((0,0,.10))
        tangent=(top-a).normalized()
        wing=tangent.cross(Vector((0,1,0))).normalized(); normal=tangent.cross(wing).normalized()
        arms=[math.cos(t)*wing+math.sin(t)*normal for t in sequence(0,TAU,3)[:-1]]
        for side,arm in enumerate(arms):
            p.tube('Triangular mast chords',steel,[a+arm*.28, top+arm*.102],[.047,.039],10)
            other=arms[(side+1)%3]
            def point(t,v):
                return a.lerp(top,t)+mix(.28,.102,t)*v
            levels=sequence(.02,.97,15)
            for ma,mb in zip(levels,levels[1:]):
                p.tube('Mast diagonal lattice',steel,[point(ma,arm),point(mb,other)],.027,7)
                p.tube('Mast horizontal ties',steel,[point(mb,arm),point(mb,other)],.023,7)
        p.tube('Mast crown ferrule',steel,[top-.18*tangent,top+.17*tangent],[.11,.076],12)
        land=Vector(anchor)
        p.box('Tension cable granite anchor',chalk,land,(.46,.44,.22))
        for s in (-.13,.13):
            v=land+Vector((s,0,.14))
            p.tube('Stainless guy under load',galvanized,[top+.07*wing,v],.014,7)
            middle=v.lerp(top,.10)
            p.tube('Cable turnbuckle',steel,[v,middle],.025,9)
    low_tips=[]
    for x,y,z,height in lows:
        base=Vector((x,y,z)); tip=base+Vector((0,0,height)); low_tips.append(tip)
        for t in sequence(0,TAU,3)[:-1]:
            p.tube('Low crown support tripod',steel,[base+Vector((.43*math.cos(t),.43*math.sin(t),0)),tip],[.035,.027],8)
        p.tube('Eye of turnbuckle',steel,[tip+Vector((0,0,-.07)),tip+Vector((0,0,.10))],[.079,.046],10)
    # The middle two valleys are continuous with the high points. Alternate the
    # triangular gores to reproduce the scalloped red-grandstand canopy.
    gores=list(zip(tips,tips[1:],low_tips))
    gores.extend((low_tips[i],low_tips[i+1],tips[i+1]) for i in range(2))
    for idx,(a,b,c) in enumerate(gores):
        a,b,c=Vector(a),Vector(b),Vector(c)
        centroid=(a+b+c)/3
        def point(u,v):
            w=1-u-v
            return a*w+b*u+c*v + .49*(u*v*(centroid-(a+b)*.5)+v*w*(centroid-(a+c)*.5)+u*w*(centroid-(b+c)*.5)) - Vector((0,0,(2.2+idx*.27)*(u*v+u*w+v*w)))
        n=34
        def vadd(x,y,z): return (x,y,z)
        vert=[]; lookup={}; polys=[]
        for i in range(n+1):
            for j in range(n+1-i):
                lookup[i,j]=len(vert)
                vert.append(point(i/n,j/n))
        for i in range(n):
            for j in range(n-i):
                polys.append(tuple(lookup[x,y] for x,y in ((i,j),(i+1,j),(i,j+1))))
                if i+j<n-1:
                    polys.append(tuple(lookup[x,y] for x,y in ((i+1,j),(i+1,j+1),(i,j+1))))
        top=polys if Vector(vert[polys[0][1]]-vert[0]).cross(Vector(vert[polys[0][2]]-vert[0])).z>0 else [f[::-1] for f in polys]
        m=len(vert)
        p.mesh('Cut and tensioned ivory textile',sail,vert+[v-Vector((0,0,.007)) for v in vert],
               top+[tuple(m+i for i in f[::-1]) for f in top],True)
        for f in (lambda t: (0,t),lambda t: (t,0),lambda t:(t,1-t)):
            p.tube('Reinforced sail perimeter',binding,[point(*f(t))+Vector((0,0,.008)) for t in sequence(0,1,42)],.043,7)
        for u in (.28,.53,.76):
            p.tube('Fabric panel welded lap seam',binding,[point(u*t,1-t)+Vector((0,0,.011)) for t in sequence(.09,1,31)],.012,6)
    plaque=(2.85,20.75,.35)
    p.box('Inclined red granite inscription plinth',seat,plaque,(3.30,.66,.52))
    p.box('Polished red granite face',rose,(2.85,20.75,.625),(3.52,.77,.085))
    return p


def north_gate():
    gate=Assembly('NorthGateway')
    top,depth,front=8.,5.60,-2.8
    gate.box('Warm granite gate lintel',white,(0,0,7.41),(32.25,depth,1.13))
    gate.box('Powder-coated parapet cap',steel,(0,0,8.03),(32.45,depth+.19,.12))
    gate.box('Shadow line under lintel',black,(0,front,6.86),(32.04,.058,.075))
    for i in range(-12,13):
        for sign in (-1,1):
            gate.box('Grouted granite lintel joints',chalk,(i*1.285,sign*2.801,7.43),(.019,.013,1.02))
    for side in (-1,1):
        x=side*7.83
        gate.box('Stone gateway pier',white,(x,0,3.45),(2.44,depth,6.9))
        for zz in sequence(.51,6.65,7):
            for sign in (-1,1):
                gate.box('Recessed pillar bed joint',chalk,(x,sign*2.803,zz),(2.42,.018,.024))
        wing=side*13.05
        gate.box('Wing retaining core',black,(wing,.11,3.37),(7.08,depth-.20,6.70))
        gate.box('Granite kick plate',white,(wing,0,.26),(7.29,depth+.06,.52))
        for i in range(7):
            px=wing+(i-3)*.985
            for j in range(5):
                for face in (-1,1):
                    gate.box('Curtain wall tempered glass',glass if (i+j)%3 else glass_dark,
                             (px,face*2.672,1.14+j*1.18),(.944,.041,1.125))
            for face in (-1,1):
                gate.box('Curtain wall mullions',steel,(px-.485,face*2.709,3.48),(.058,.087,5.90))
        for row in range(6):
            for face in (-1,1):
                gate.box('Curtain wall inset transom',steel,(wing,face*2.711,.55+row*1.18),(7.15,.073,.050))
        gate.box('Capping corner',white,(side*16.06,0,3.43),(.71,depth,6.86))
        gate.box('Tactile stone inset at gate',chalk,(side*5.59,-4.81,.039),(1.46,2.0,.045))
        for i in range(8):
            gate.box('Yellow tactile strips',bronze_light,(side*5.59,-5.73+.24*i,.066),(1.27,.037,.018))
    for i in range(-3,4):
        for d in (-1.55,1.55):
            gate.box('Downlight gasket',black,(i*1.62,d,6.822),(.26,.15,.043))
            gate.box('Opal entrance downlight',lantern,(i*1.62,d,6.797),(.19,.10,.02))
    return gate


def side_gate(name,width,service):
    gate=Assembly(name)
    half=width*.5; height=3.15 if service else 4.2; depth=.78 if service else 1.28
    for sign in (-1,1):
        x=sign*(half+.44)
        gate.box('Granite wall column',white,(x,0,height/2),(.88,depth,height))
        for z in sequence(.35,height-.2,6):
            for face in (-1,1):
                gate.box('Granite joint',chalk,(x,face*(depth/2+.006),z),(.87,.022,.017))
        gate.box('Plinth',chalk,(x,0,.15),(1.04,depth+.20,.30))
        gate.box('Coping',black,(x,0,height+.11),(1.33,depth+.32,.22))
        cabin=x+sign*.98
        gate.box('Booth stone base',chalk,(cabin,-1.04,.305),(.97,1.78,.61))
        gate.box('Booth roof',steel,(cabin,-1.04,2.22),(1.09,1.94,.15))
        gate.box('Tinted booth glazing',glass,(cabin,-1.04,1.44),(.93,1.75,1.45))
        for ky in (-1,1):
            for kx in (-1,1):
                gate.box('Booth structural window frame',black,(cabin+kx*.466,-1.04+ky*.86,1.45),(.040,.06,1.46))
        for i in range(5):
            px=x+sign*(.92+i*.42)
            gate.tube('Steel pedestrian fence spindles',black,[(px,.03,.16),(px,.03,1.33)],.035,8)
        for z in (.25,1.19):
            gate.bar('Pedestrian fence rails',black,(x+sign*.86,.03,z),(x+sign*2.65,.03,z),(.055,.055))
    if service:
        gate.box('Chamfered charcoal name slab',black,(half+.75,-depth*.56,2.7),(2.42,.15,.60))
    else:
        gate.box('Gate overhead lintel',white,(0,0,height),(width+1.88,1.45,.74))
        gate.box('Lintel coping',steel,(0,0,height+.43),(width+2.15,1.65,.15))
    gate.box('Set stone approach pavement',light,(0,0,.029),(width,21.5,.055))
    for x in sequence(-width*.47,width*.47,9):
        gate.box('Paving block seams',chalk,(x,0,.056),(.020,21.37,.004))
    return gate


def sculpture():
    stage=Assembly('NorthGateRibbon')
    for y in (-.52,.52):
        stage.box('Engraved polished red granite',rose,(0,y,.24),(2.2,.035,.39))
    stage.box('Red granite plinth',seat,(0,0,.235),(2.29,1.04,.47))
    stage.box('Granite plinth drip cap',rose,(0,0,.472),(2.33,1.09,.084))
    design=catmull([(0.20,0,.47),(-.14,0,1.14),(-.50,0,1.94),(-.59,0,2.61),(-.27,0,3.07),
        (.29,0,3.04),(.60,0,2.63),(.54,0,2.20),(.14,0,2.03),(-.42,0,2.24),(-.84,0,2.77),
        (-.98,0,3.47),(-.75,0,4.03),(-.15,0,4.20),(.72,0,4.02),(1.84,0,3.80)],8)
    for i in range(6):
        pts=[v+Vector((0,(i-2.5)*.118,0)) for v in design[:len(design)-(i%3+abs(i-3))*2]]
        faces=[]; verts=[]
        for j,v in enumerate(pts):
            t=(pts[min(j+1,len(pts)-1)]-pts[max(0,j-1)]).normalized()
            width=.13+.14*(1-j/len(pts))
            q=Vector((t.z,0,-t.x))*width
            r=Vector((0,.057,0))
            verts.extend([v-q-r,v+q-r,v+q+r,v-q+r])
            if j:
                for k in range(4):
                    end=(k+1)%4
                    faces.append((4*(j-1)+k,4*(j-1)+end,4*j+end,4*j+k))
        faces.extend([(3,2,1,0),tuple(range(len(verts)-4,len(verts)))])
        stage.mesh('Bronze scroll ribbon fins',bronze if i in (1,3,4) else bronze_light,verts,faces,True)
    return stage


def lookout():
    o=Assembly('ShoreLookout')
    o.box('Limestone pad',white,(0,0,-.088),(12,6.3,.19))
    for i in range(34):
        x=-5.54+i*.336
        o.box('Individual hardwood deck boards',wood[i%len(wood)],(x,0,.022),(.326,5.9,.071))
        for y in (-2.7,2.7):
            o.tube('Recessed bronze deck fasteners',bronze,[(x,y,.054),(x,y,.062)],.014,8)
    for y in (-2.37,2.37):
        for side in (-1,1):
            x=5.13*side
            o.box('Blackened steel column shoe',black,(x,y,.12),(.32,.32,.24))
            o.box('Laminated cedar posts',wood[3],(x,y,1.72),(.22,.22,3.42))
            o.bar('Pergola knee bracing',wood[3],(x,y,2.49),(x-side*.82,y,3.38),(.13,.126))
        o.box('Twin cedar cross beam',wood[3],(0,y,3.38),(11.42,.27,.25))
    for i in range(-10,11):
        o.box('Shading rafters',wood[i%len(wood)],(i*.55,0,3.54),(.27,6.1,.16))
    o.box('Lookout sign backing',black,(0,-2.99,3.05),(3.19,.12,.52))
    return o


def scene_camera(name,camera_at,focus,lens):
    data=bpy.data.cameras.new(name)
    camera=bpy.data.objects.new(name,data)
    scene.collection.objects.link(camera)
    camera.location=camera_at
    camera.rotation_euler=(Vector(focus)-camera.location).to_track_quat('-Z','Y').to_euler()
    data.lens=lens
    return camera


if '--plaza-only' in sys.argv:
    study=plaza()
    study.publish((-18,238,0))
    for ob in study.layer.objects:ob.scale=(1.85,1.85,1)
    bpy.context.preferences.filepaths.save_version=0
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.shading.color_type='MATERIAL'
            view.region_3d.view_location=(-18,246,4)
            view.region_3d.view_distance=70
            view.region_3d.view_rotation=Vector((.4,1,-.45)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE.parent/'Survey/Dongfeng.blend'),compress=True)
    sys.exit(0)

bridge_study=bridge()
bridge_study.publish((0,168,0))
plaza_study=plaza()
plaza_study.publish((-30,354.9,0))
for ob in plaza_study.layer.objects:
    ob.scale=(1.85,1.85,1)
gateway_study=north_gate()
gateway_study.publish((50,530,0))
for name,w,service,location in [('NorthSideGate',7.2,False,(-22,524,0)),('WestGate',7.2,True,(-57,524,0)),
                                ('EastGate',8.8,False,(-22,541,0)),('SouthEastGate',8.2,True,(-57,541,0))]:
    side_gate(name,w,service).publish(location)
sculpture().publish((48,518,0))
lookout().publish((-156,226,.14))

sys.dont_write_bytecode = True
sys.path.insert(0, str(SOURCE))
from site_details import build_details
for model, offset in build_details(Assembly, color_foundry, relief):
    model.publish(offset)

# Only the authoring views include a lighting rig and context surfaces. FBXs above contain just model geometry.
for ob in gateway_study.layer.objects:
    ob.rotation_euler.z=PI
lakes=color_foundry('Preview water','4E726C',.18,.31)
ground=color_foundry('Preview park green','6B7757',.82)
relief(lakes,.68,.36,.16)
relief(ground,2.3,.29,.07)
ctx=Assembly('Render context')
ctx.box('Park terrain plinth',ground,(-35,305,-.32),(330,480,.32))
ctx.box('Lake study surface',lakes,(-44.7,171,-.50),(158,94,.065))
ctx.box('Water under bridge arch',lakes,(-44.7,171,-.33),(155,94,.069))
# Clip the ground above the lake so the bridge's silhouette reads in the study.
for (label,mat,smooth),(vertices,faces) in ctx.geometry.items():
    if label=='Park terrain plinth':
        continue
    mesh=bpy.data.meshes.new(label); mesh.from_pydata(vertices,[],faces); mesh.materials.append(mat)
    o=bpy.data.objects.new(label,mesh); ctx.layer.objects.link(o)
for y,depth in ((295,154),(100,24),(470,155),(555,20)):
    b=Assembly('Study ground '+str(y))
    b.box('Park ground',ground,(-40,y,-.16),(340,depth,.32))
    for (label,mat,smooth),(vertices,faces) in b.geometry.items():
        mesh=bpy.data.meshes.new(label); mesh.from_pydata(vertices,[],faces); mesh.materials.append(mat)
        ob=bpy.data.objects.new(label,mesh); b.layer.objects.link(ob)
world=bpy.data.worlds.new('Bright overcast / early autumn'); world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.52,.64,.81,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.51
scene.world=world
sun=bpy.data.lights.new('Afternoon key','SUN'); sun.energy=2.75; sun.angle=.055
sun.color=(1.,.87,.70)
so=bpy.data.objects.new('Afternoon key',sun); scene.collection.objects.link(so); so.rotation_euler=(.45,-.51,-.37)
views={
 'dongfeng_plaza':scene_camera('01 | Dongfeng Plaza',(-67,430,40),(-28,368,2.2),41),
 'white_egret_bridge':scene_camera('02 | White Egret Bridge',(-80,115,6.6),(-44.7,170,2.05),47),
 'north_gateway':scene_camera('03 | North gateway',(84,574,7.1),(49,530,3.),60),
 'north_gate_ribbon':scene_camera('04 | Bronze Ribbon',(53.0,507.5,2.9),(48,518,2.10),70)
}
scene.camera=views['dongfeng_plaza']
scene.render.engine='CYCLES'; scene.cycles.samples=22; scene.cycles.use_denoising=True
scene.render.resolution_x=1340; scene.render.resolution_y=880; scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.view_settings.view_transform='AgX'
scene.render.filepath='//../../Previews/Rebuild/Site/dongfeng_plaza.png'
scene['Model source']='HFUT campus ten views, historic exterior photographs and game-space geometry contracts. See REFERENCES.md.'
notes=bpy.data.texts.new('Landmark dimensions and sources')
notes.write('Feicui Campus / landmark meshes\nWhite Egret deck and amphitheatre match the existing walkable profiles.\nEvery export uses metre-scale geometry. FBX files keep named SRP remap materials.\nSee REFERENCES.md beside the source.\n')
for frame,(name,cam) in enumerate(views.items(),1):
    m=scene.timeline_markers.new(name,frame=frame); m.camera=cam
scene.frame_set(1)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.overlay.show_overlays=False
scene.frame_end=len(views)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'FeicuiLandmarks.blend'),compress=True)
(SOURCE/'landmark_palette.json').write_text(json.dumps({k:v for k,v in PALETTE.items() if not k.startswith('Preview ')},indent=2)+'\n',encoding='utf-8')
if RENDER:
    prefs=bpy.context.preferences.addons['cycles'].preferences
    try:
        prefs.compute_device_type='OPTIX'; prefs.get_devices()
        for d in prefs.devices: d.use=d.type=='OPTIX'
        scene.cycles.device='GPU'
    except Exception:
        scene.cycles.device='CPU'
    for frame,name in enumerate(views,1):
        scene.frame_set(frame)
        scene.render.filepath=str(PREVIEW/(name+'.png'))
        bpy.ops.render.render(write_still=True)
