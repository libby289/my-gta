"""Paint stack and non-exported photographic setup for JadeJet.blend."""
from surfaces import *
from math import radians
import os

# sRGB enamel/linear lighting. Materials are also the portable FBX slot names.
FINISH={P:('00819B',.62,.24,.23,0),S:('C4D3DB',.83,.30,.14,0),D:('1E3040',.61,.34,.15,0),
        G:('46829B',.31,.095,.52,0),B:('4B5961',.06,.60,0,0),T:('101923',.07,.65,0,0),
        A:('FF9B31',.22,.23,.2,1.2),C:('41E7F5',.24,.19,.26,2.4),
        R:('FF2736',.22,.19,.26,3.6),E:('15FF9D',.22,.19,.26,3.6)}

def rgb(hex):
    def val(i):
        c=int(hex[i:i+2],16)/255
        return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
    return tuple(val(i) for i in (0,2,4))+(1,)

def make_materials():
    for name,(color,metal,rough,coat,emit) in FINISH.items():
        mat=bpy.data.materials.new(name); mat.use_nodes=True
        bs=mat.node_tree.nodes.get('Principled BSDF'); bs.location=(680,180)
        mat.node_tree.nodes.get('Material Output').location=(1010,180)
        c=rgb(color); alpha=.32 if name==G else 1
        mat.diffuse_color=(*c[:3],alpha); mat.roughness=rough; mat.metallic=metal
        for k,v in [('Base Color',c),('Metallic',metal),('Roughness',rough),('Coat Weight',coat),
                    ('Coat Roughness',.14),('Alpha',alpha),('Emission Color',c),('Emission Strength',emit)]:
            bs.inputs[k].default_value=v
        mat.use_backface_culling=name!=G

def textures():
    images={}
    for key in ['Albedo','MetallicSmoothness','AO','Normal','Wear','Glass']:
        file=UNITY/'Textures'/(key+'.png')
        image=bpy.data.images.load(str(file),check_existing=True)
        if key in ('MetallicSmoothness','Glass'): image.alpha_mode='CHANNEL_PACKED'
        image.colorspace_settings.name='sRGB' if key in ('Albedo','Glass') else 'Non-Color'
        assert tuple(image.size)==(4096,4096), file
        image.filepath_raw='//'+os.path.relpath(file,HERE).replace('\\','/')
        images[key]=image
    for slot in [P,S,G]:
        mat=bpy.data.materials[slot]; nt=mat.node_tree; link=nt.links.new
        bs=nt.nodes.get('Principled BSDF'); out=nt.nodes.get('Material Output')
        def node(kind,x,y,label):
            nd=nt.nodes.new('ShaderNode'+kind); nd.location=(x,y);nd.label=label;return nd
        def mathop(op,a,b,x,y,label):
            nd=node('Math',x,y,label); nd.operation=op; nd.use_clamp=True
            for i,v in enumerate((a,b)):
                if isinstance(v,(float,int)): nd.inputs[i].default_value=v
                else: link(v,nd.inputs[i])
            return nd.outputs[0]
        def blend(a,b,fac,op,x,y,label):
            nd=node('MixRGB',x,y,label); nd.blend_type=op
            for i,v in enumerate((fac,a,b)):
                if isinstance(v,(tuple,float,int)):nd.inputs[i].default_value=v
                else:link(v,nd.inputs[i])
            return nd.outputs[0]
        uv=node('UVMap',-1530,460,'JadeUV • 12 m'); uv.uv_map='JadeUV'; vector=uv.outputs[0]
        if slot!=G:
            scale=node('VectorMath',-1300,450,'4 m repeat · 1,024 px/m');scale.operation='SCALE'
            scale.inputs['Scale'].default_value=ATLAS/PERIOD;link(vector,scale.inputs[0]);vector=scale.outputs[0]
        def tex(k,y):
            t=node('TexImage',-1060,y,k); t.image=images[k]; link(vector,t.inputs['Vector']);return t.outputs
        def channel(texout,ix,y,label):
            nd=node('SeparateColor',-707,y,label);link(texout[0],nd.inputs[0]);return nd.outputs[ix]
        tint=rgb(FINISH[slot][0]);
        if slot!=G:
            albedo=tex('Albedo',840); ms=tex('MetallicSmoothness',520); ao=tex('AO',190); wear=tex('Wear',-122); nm=tex('Normal',-450)
            col=blend(albedo[0],tint,1,'MULTIPLY',-705,836,'Pigment × near-white enamel')
            col=blend(col,channel(ao,1,190,'G · ambient occlusion'),.75,'MULTIPLY',-442,830,'Recesses')
            factor=mathop('MULTIPLY',channel(wear,0,-122,'R · edge wear'),.34,-422,-98,'Bare alloy exposure')
            col=blend(col,rgb('C8D7DB'),factor,'MIX',-163,831,'Wear through lacquer')
            metallic=channel(ms,0,530,'R · metallic')
            if slot!=P:metallic=mathop('ADD',metallic,.205 if slot==S else -.073,-423,554,'Alloy trim')
            rough=mathop('SUBTRACT',1.,ms['Alpha'],-202,227,'1 − smoothness')
            if slot!=P:rough=mathop('ADD',rough,.045 if slot==S else .092,23,227,'Brushed finish')
            normal=node('NormalMap',-413,-440,'Tangent +Y'); normal.inputs['Strength'].default_value=.52
            normal.uv_map='JadeUV';link(nm[0],normal.inputs['Color']);link(normal.outputs[0],bs.inputs['Normal'])
            link(metallic,bs.inputs['Metallic']);link(rough,bs.inputs['Roughness']);link(col,bs.inputs['Base Color'])
        else:
            # Fresnel-weighted single skin with independent visibility. Glass.A is coating, NOT opacity.
            glass=tex('Glass',520);col=blend(glass[0],tint,1,'MULTIPLY',-645,567,'Optical tint'); link(col,bs.inputs[0])
            link(glass['Alpha'],bs.inputs['Coat Weight']);bs.inputs['Alpha'].default_value=1.
            bs.inputs['Coat Roughness'].default_value=.085
            fr=node('Fresnel',335,755,'AR clear film');fr.inputs['IOR'].default_value=1.46
            fac=mathop('ADD',fr.outputs[0],.225,626,756,'Angle-dependent opacity')
            trans=node('BsdfTransparent',675,482,'Sea blue absorption');trans.inputs[0].default_value=(.76,.89,.95,1)
            final=node('MixShader',1052,350,'Glass / reflection');out.location=(1315,349)
            facing=node('NewGeometry',-97,844,'Thin glass • inside AR')
            inside=mathop('MULTIPLY',facing.outputs['Backfacing'],.82,114,960,'Cockpit visibility')
            attenuation=mathop('SUBTRACT',1.,inside,360,1018,'View from inside')
            fac=mathop('MULTIPLY',fac,attenuation,876,760,'Independent optical depth')
            link(fac,final.inputs[0]);link(trans.outputs[0],final.inputs[1]);link(bs.outputs[0],final.inputs[2]);link(final.outputs[0],out.inputs[0])
            mat.surface_render_method='DITHERED'

SHOTS={
 'Hero':((8.5,10.4,5.25),(0,-.22,.115),63,1900,1200),
 'After':((-6.2,-11.7,4.0),(0,-.62,.23),56,1800,1110),
 'Profile':((12.4,2.6,1.71),(0,-.14,.185),49,1920,870),
 'Approach':((-3.61,10.47,1.53),(0,.70,.178),57,1800,1000),
 'Canopy':((2.71,2.78,1.57),(0,1.225,.445),51,1500,1020),
 'FlightDeck':((.037,.841,.726),(0,1.666,.327),25,1550,1060),
 'PilotEye':((0,1.31,.735),(0,2.31,.735),17,1600,1030),
 'Keel':((5.1,9.85,-6.61),(0,-.15,-.012),54,1620,1060),
 'Plan':((0,-.001,14),(0,0,0),8.72,1230,1640),
}

def studio():
    sc=bpy.context.scene
    sc.render.engine='CYCLES'; sc.cycles.samples=20;sc.cycles.use_denoising=True;sc.cycles.max_bounces=5
    sc.cycles.transparent_max_bounces=7; sc.cycles.diffuse_bounces=2
    sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.render.image_settings.color_mode='RGB'
    sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast';sc.view_settings.exposure=.1
    stage=bpy.data.collections.new('STUDIO | not exported');sc.collection.children.link(stage)
    def put(o,p):
        stage.objects.link(o);o.location=p;o.hide_set(True);return o
    def point(o,target):o.rotation_euler=(V(target)-o.location).to_track_quat('-Z','Y').to_euler()
    world=sc.world=bpy.data.worlds.new('Hangar • skylight');world.use_nodes=True
    bg=world.node_tree.nodes.get('Background');bg.inputs[0].default_value=(.32,.435,.555,1);bg.inputs[1].default_value=.55
    for name,p,target,watts,w,h,col in [
       ('A • port softbox',(-3.8,4.5,7.6),(0,.4,0),872,5.8,3.1,(1,.94,.84)),
       ('B • ceiling strip',(1.2,-.6,7),(0,0,.2),466,.94,7.7,(.77,.90,1)),
       ('C • horizon kicker',(4.9,-4.6,3.5),(0,-.5,.35),848,1.86,5.4,(.65,.84,1)),
       ('D • canopy reflection',(-5.3,-2.6,2.85),(0,.67,.53),547,.9,6.1,(.72,.86,1)),
       ('E • nose fill',(4.0,5.9,1.96),(0,1,.1),466,4,3.1,(.92,.97,1)),
       ('F • ground bounce',(-2,1,-4.2),(0,-.05,0),620,4.5,6,(.78,.89,1))]:
        data=bpy.data.lights.new(name,'AREA');data.energy=watts;data.shape='RECTANGLE';data.size=w;data.size_y=h;data.color=col
        light=put(bpy.data.objects.new(name,data),p);point(light,target)
    fill=bpy.data.lights.new('G | dashboard bounce','AREA');fill.energy=2.9;fill.shape='DISK';fill.size=.46;fill.color=(.74,.876,1.)
    work=put(bpy.data.objects.new('G | dashboard bounce',fill),(0,1.12,.82));point(work,(0,1.5,.34))
    # A sweep instead of an infinite plane keeps the horizon out of low-angle lenses.
    data=bpy.data.meshes.new('Seamless'); seg=96
    profile=[(13.,0.),(16.,0.)]+[(16+8*sin(t),8-8*cos(t)) for t in lin(0,HALF,15)[1:]]+[(24.,21.)]
    pts=[(r*cos(i*tau/seg),r*sin(i*tau/seg),z) for r,z in profile for i in range(seg)]
    faces=[tuple(range(seg))]
    for j in range(len(profile)-1):
        for i in range(seg):
            a,b=j*seg+i,j*seg+(i+1)%seg
            faces.append((a,a+seg,b+seg,b))
    data.from_pydata(pts,[],faces)
    for p in data.polygons:p.use_smooth=True
    ground=put(bpy.data.objects.new('Cyclorama',data),(0,0,-.6703))
    mat=bpy.data.materials.new('Studio | smoked basalt');mat.use_nodes=True;sh=mat.node_tree.nodes.get('Principled BSDF')
    sh.inputs['Base Color'].default_value=rgb('44525D');sh.inputs['Roughness'].default_value=.79;sh.inputs['Metallic'].default_value=.035
    sh.inputs['Specular IOR Level'].default_value=.18
    data.materials.append(mat)
    for name,(p,q,lens,w,h) in SHOTS.items():
        cam=bpy.data.cameras.new(name);obj=put(bpy.data.objects.new('Lens.'+name,cam),p);point(obj,q)
        cam.lens=lens;cam.clip_start=.015
        if name=='Plan':cam.type='ORTHO';cam.ortho_scale=lens
    sc.camera=bpy.data.objects['Lens.Hero'];sc.render.resolution_x=SHOTS['Hero'][3];sc.render.resolution_y=SHOTS['Hero'][4]
    sc.render.filepath='//previews/Hero.png'
    for a in bpy.context.screen.areas:
        if a.type=='VIEW_3D':
            space=a.spaces.active;space.overlay.show_overlays=False;space.shading.color_type='MATERIAL'
            space.shading.light='STUDIO';space.shading.show_cavity=True
            space.region_3d.view_rotation=sc.camera.rotation_euler.to_quaternion();space.region_3d.view_distance=9.2
            space.region_3d.view_location=(0,-.26,.12); space.clip_start=.012

def shoot(names,percent=100,samples=22):
    sc=bpy.context.scene
    pref=bpy.context.preferences.addons['cycles'].preferences
    try:
        pref.compute_device_type='OPTIX';pref.refresh_devices()
        for d in pref.devices:d.use=(d.type=='OPTIX')
        if any(d.use for d in pref.devices):sc.cycles.device='GPU'
    except Exception as exc: print('CPU rendering fallback:',exc)
    print('CYCLES',sc.cycles.device,flush=True)
    sc.render.resolution_percentage=percent;sc.cycles.samples=samples
    PREVIEWS.mkdir(exist_ok=True)
    for name in names:
        sc.camera=bpy.data.objects['Lens.'+name]; sc.render.resolution_x,sc.render.resolution_y=SHOTS[name][-2:]
        bpy.data.objects['B • ceiling strip'].hide_render=name in ['Plan','Profile']
        bpy.data.objects['Cyclorama'].hide_render=name=='Keel'
        sc.render.filepath=str(PREVIEWS/(name+'.png'))
        bpy.ops.render.render(write_still=True)
