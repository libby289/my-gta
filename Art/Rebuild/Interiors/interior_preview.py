"""Blender render stages for the interior art kit, with original graphics only."""
from math import radians

import bpy
from mathutils import Vector

from interior_mesh import Workshop


def scene_base(name, samples):
    if name in bpy.data.scenes:
        scene = bpy.data.scenes[name]
    else:
        scene = bpy.data.scenes.new(name)
    scene.unit_settings.system = 'METRIC'
    scene.world = bpy.data.worlds.new(name + ' | ambient')
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get('Background')
    bg.inputs['Color'].default_value = (.45,.57,.69,1)
    bg.inputs['Strength'].default_value = .30
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = .035
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 8
    scene.cycles.transmission_bounces = 6
    scene.render.image_settings.file_format = 'PNG'
    scene.render.resolution_x = 1520
    scene.render.resolution_y = 950
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    return scene


def stage_props(scene, material):
    workshop = Workshop('Preview architecture | ' + scene.name, material)
    workshop.collection.asset_clear()
    workshop.collection.use_fake_user = False
    scene.collection.children.link(workshop.collection)
    return workshop


def place(scene, kit, name, at, scale=(1,1,1), yaw=0):
    ob = bpy.data.objects.new(name, None)
    ob.empty_display_type = 'PLAIN_AXES'
    ob.empty_display_size = .085
    ob.instance_type = 'COLLECTION'
    ob.instance_collection = kit[name]
    ob.location = at
    ob.scale = scale
    ob.rotation_euler[2] = radians(yaw)
    scene.collection.objects.link(ob)
    return ob


def area(scene, name, at, target, color, energy, size, height):
    light = bpy.data.lights.new(name, 'AREA')
    light.shape = 'RECTANGLE'
    light.energy, light.color, light.size, light.size_y = energy, color, size, height
    ob = bpy.data.objects.new(name, light)
    scene.collection.objects.link(ob)
    ob.location = at
    ob.rotation_euler = (Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()


def camera(scene, at, target, lens, shift_y=0):
    cam = bpy.data.cameras.new(scene.name)
    ob = bpy.data.objects.new(scene.name + ' | camera', cam)
    scene.collection.objects.link(ob)
    ob.location = at
    ob.rotation_euler = (Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()
    cam.lens = lens
    cam.clip_end = 70
    cam.shift_y = shift_y
    scene.camera = ob
    return ob


def lettering(w, label, at, size, color, sidewall=False):
    # Keep the small editorial signage editable as Blender text.
    material = bpy.data.materials.get('Preview | ' + color)
    if material is None:
        material = bpy.data.materials.new('Preview | ' + color)
        material.diffuse_color = tuple(int(color[i:i+2],16)/255 for i in (0,2,4))+(1,)
        material.use_nodes = True
        def linear(v): return v/12.92 if v < .04045 else ((v + .055)/1.055)**2.4
        material.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value = tuple(linear(a) for a in material.diffuse_color[:3])+(1,)
    curve = bpy.data.curves.new(label, 'FONT')
    curve.body, curve.size, curve.extrude, curve.space_character = label, size, .0007, 1.08
    ob = bpy.data.objects.new(label, curve)
    ob.data.materials.append(material)
    ob.location = at
    ob.rotation_euler = (radians(90),0,radians(90 if sidewall else 0))
    w.collection.objects.link(ob)


def library(kit, material, samples):
    scene = scene_base('01 Reading room', samples)
    w = stage_props(scene, material)
    w.box('Terrazzo slab',(0,0,-.14),(14.2,15.6,.26),'Terrazzo',.007)
    for j in range(38):
        x = -5.86 + j*.316
        for k in range(4):
            y = -5.21 + k*3.32 + ((j%3)-1)*.61
            u = .07+(j*7+k*13)%17*.01
            w.box('Quarter-sawn floorboard',(x,y,-.025),(.313,3.313,.049),'Ash',.001,patch=(u,.04+u*.6,.60,.56))
    w.box('North plaster wall',(0,5.46,2.17),(12.4,.13,4.39),'Porcelain',.010)
    w.box('East plaster wall',(6.05,0,2.20),(.12,12.17,4.42),'Linen',.010)
    w.box('Acoustic band',(0,5.377,.53),(12.0,.038,1.047),'Veneer',.007)
    w.box('Skirting',(5.98,0,.104),(.035,11.94,.206),'Jade',.004)
    w.box('Ceiling',(0,.78,4.43),(12.2,10.05,.22),'Linen',.010)
    for i in range(26):
        x = (i-12.5)*.461
        w.box('Acoustic ash ceiling batten',(x,2.23,4.28),(.071,6.27,.118),'Ash',.006)
    wall = -6.04
    w.box('Daylight wall skirt',(wall,.09,.51),(.15,11.22,1.02),'Stone',.012)
    w.box('Window wall head',(wall,.09,4.23),(.161,11.22,.43),'Linen',.012)
    for i in range(7):
        w.box('Full-height window mullion',(wall,-5.51+i*1.844,2.389),(.094,.095,3.124),'Ink',.009)
    w.box('Window sill',(wall,.06,1.01),(.266,11.20,.096),'Gasket',.012)
    w.box('Window head frame',(wall,.06,3.965),(.14,11.20,.071),'Ink',.008)
    for s in (-1,1):
        for row in range(2):
            y = -1.14+row*3.00
            place(scene,kit,'StudyTable',(s*2.49,y,0),(1.025,1.115,1))
            for i in (-1,1):
                place(scene,kit,'StudyChair',(s*2.49+i*.64,y-.985,0),yaw=4*i-7*row)
                place(scene,kit,'StudyChair',(s*2.49+i*.64,y+.986,0),yaw=180+5*i)
            place(scene,kit,'DeskLamp',(s*2.49-.81,y+.20,.808),yaw=13-7*row)
            place(scene,kit,'OpenNotebook',(s*2.49+.40,y-.31,.808),yaw=2+row*15)
            place(scene,kit,'BookStack',(s*2.49+.69,y+.30,.809),yaw=-7*row+16)
        place(scene,kit,'CeilingLight',(s*2.50,-1.15,3.96))
        place(scene,kit,'CeilingLight',(s*2.50,2.03,3.96))
        place(scene,kit,'Planter',(s*5.26,4.77,0),yaw=s*21)
        place(scene,kit,'BookshelfA' if s<0 else 'BookshelfB',(s*3.41,4.98,0))
    place(scene,kit,'LibraryCounter',(.08,3.47,0),(.64,.95,1))
    place(scene,kit,'ClosedPoster',(5.94,1.12,2.23),(.81,.8,.81),90)
    w.box('Reading room sign',(0,5.355,3.11),(3.82,.069,.618),'Ink',.018,segments=2)
    w.box('Wayfinding rule',(0,5.312,2.92),(3.47,.009,.016),'Brass',.002)
    lettering(w,'READING ROOM',(-1.48,5.306,3.115),.280,'F5E8CA')
    area(scene,'Diffuse north daylight',(-5.85,-1.40,3.52),(-.4,1.52,.57),(.78,.87,1),1150,5.8,3.9)
    area(scene,'End of glazing',(-5.80,3.37,3.25),(1.34,2.70,1.04),(.91,.95,1),570,2.9,2.6)
    area(scene,'Pendant bounce',(1.5,2.17,3.91),(1.2,2.13,.3),(1,.83,.66),183,3.3,1.8)
    area(scene,'Foreground bounce',(3.31,-2.35,3.98),(3.06,-.96,.55),(1,.89,.74),230,3.5,2.4)
    camera(scene,(4.73,-5.19,1.91),(-.42,3.65,1.50),28,.035)
    return scene


def gallery(kit, material, samples):
    scene = scene_base('02 Teaching exhibition', samples)
    w = stage_props(scene, material)
    w.box('Galley stone slab',(0,.32,-.086),(12.1,12.4,.17),'Terrazzo')
    for i in range(13):
        for j in range(13):
            w.box('Honed floor panel',((i-6)*.85,(j-6)*.89,-.021),(.847,.887,.043),'Terrazzo',.0016,
                  patch=(.055+(i*3+j)%7*.031,.04+(i+j*3)%6*.033,.57,.59))
    w.box('Long matte gallery wall',(5.78,.42,2.20),(.19,11.87,4.38),'Stone',.015)
    w.box('Back wall',(0,5.52,2.26),(11.69,.14,4.54),'Porcelain',.014)
    w.box('Dark ceiling tile plane',(0,1.34,4.23),(11.72,8.59,.13),'Ink',.008)
    for i in range(29):
        x = (i-14)*.41
        w.box('Open-cell longitudinal member',(x,1.28,4.145),(.024,8.21,.064),'Graphite',.002)
    for i in range(20):
        y = -2.63+i*.41
        w.box('Open-cell cross member',(0,y,4.145),(11.51,.024,.064),'Graphite',.002)
    for x in (-5.75,5.68):
        for i in range(4):
            y = -2.22+i*2.39
            w.box('Gallery wall pilaster',(x,y,2.13),(.43,.44,4.26),'Stone',.006)
    for s in (-1,1):
        for row in range(2):
            y = -.92+row*3.21
            x = s*(2.45+row*.27)
            choice = ((2,1),(0,2))[0 if s<0 else 1][row]
            key = ('GalleryVase','GalleryBronze','GalleryModel')[choice]+'Large'
            place(scene,kit,key,(x,y,0))
            if choice != 1:
                place(scene,kit,'VitrineLarge',(x,y,0))
            place(scene,kit,'CeilingLight',(s*2.88,y,3.827),(.80,.80,1),yaw=90)
            area(scene,'Exhibit pool',(x-.26,y-.30,3.72),(x,y,1.00),(1,.91,.77),190,1.16,.75)
    for j in range(3):
        place(scene,kit,'ClosedPoster' if j!=1 else 'OpenPoster',(5.658,-1.25+j*2.21,2.01),(1.13,1,1.13),yaw=-90)
    for j in range(5):
        place(scene,kit,'OpenPoster' if j%2 else 'ClosedPoster',(-3.47+j*1.74,5.401,1.92))
    w.box('Gallery title band', (0,5.419,3.031),(7.91,.058,.631),'Ink',.013,segments=2)
    lettering(w,'STUDIES IN FORM & PLACE',(-3.51,5.383,2.972),.321,'F7E8D2')
    area(scene,'Large doorway fill',(-5.9,-1.44,3.61),(0,.5,1.05),(.76,.87,1),1020,4.13,3.45)
    area(scene,'Rear bounced light',(0,4.3,3.97),(.2,1.32,.4),(1,.95,.86),160,5.5,2.3)
    camera(scene,(4.73,-4.68,1.72),(-.74,3.78,1.47),26,.04)
    return scene

