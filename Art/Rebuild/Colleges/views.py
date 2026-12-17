"""Run in the authoring scene. No preview geometry is included in exports."""
from mathutils import Vector
import math, bpy, sys
from pathlib import Path
PREV = Path(__file__).resolve().parents[3]/'FeicuiCampus/Logs/FrogPass/CollegeCourts'
sc=bpy.context.scene
sc.render.engine='CYCLES'; sc.cycles.samples=6; sc.cycles.max_bounces=3; sc.cycles.use_denoising=True
sc.render.resolution_x=1280; sc.render.resolution_y=800; sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGB'
sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'
sc.world=bpy.data.worlds.new('Overcast daylight'); sc.world.use_nodes=True
world=sc.world.node_tree; bg=next((n for n in world.nodes if n.type=='BACKGROUND'),None)
if not bg:
    bg=world.nodes.new('ShaderNodeBackground'); world.links.new(bg.outputs[0],world.nodes.new('ShaderNodeOutputWorld').inputs[0])
bg.inputs[0].default_value=(.69,.81,1,1); bg.inputs[1].default_value=.79
sun=bpy.data.lights.new('Winter sun','SUN'); sun.energy=3.8; sun.angle=.13; sun.color=(1,.89,.74)
light=bpy.data.objects.new('Sun',sun); sc.collection.objects.link(light)
cam=bpy.data.cameras.new('Survey'); obj=bpy.data.objects.new('Survey',cam); sc.collection.objects.link(obj); sc.camera=obj
cam.clip_end=2400; cam.lens=47
shots=[('Design',(-98,-7,11),(-214,68,14),37),('Lab01',(270,15,31),(366,54,10),41),('Food',(432,10,28),(370,-57,10),36),('Fitness',(537,282,12),(498,352,5),40),('Lab05',(371,164,31),(469,235,11),38),('CollegeA',(122,-111,97),(281,-203,11),36),('CollegeB',(279,-46,30),(329,-115,10),37),('Lab02',(302,61,89),(368,114,10),38),('DesignDoor',(-143,64,4),(-185,77,10),40)]
shots.extend([('Lab03',(311,146,28),(363,177,9),35),('Lab04',(294,204,34),(366,240,9),37),
              ('BothCourts',(269,207,71),(366,207,5),25),('Training',(340,-356,64),(285,-193,16),38)])
def setup(view):
    name,eye,target,lens=view
    obj.location=eye; obj.rotation_euler=(Vector(target)-Vector(eye)).to_track_quat('-Z','Y').to_euler(); cam.lens=lens
    light.rotation_euler=Vector((-1 if eye[0]>target[0] else 1,.6 if eye[1]<target[1] else -.6,-1.27)).to_track_quat('-Z','Y').to_euler()
setup(shots[-2]); sc.render.filepath='//../../../FeicuiCampus/Logs/FrogPass/CollegeCourts/BothCourts.png'
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':
        v=a.spaces.active; v.region_3d.view_perspective='CAMERA'; v.clip_end=3000; v.overlay.show_overlays=False; v.shading.color_type='MATERIAL'
if '--render' in sys.argv:
    PREV.mkdir(parents=True,exist_ok=True)
    bpy.ops.mesh.primitive_plane_add(size=3000,location=(0,0,-.012)); board=bpy.context.object
    mat=bpy.data.materials.new('Preview floor'); mat.diffuse_color=(.29,.33,.29,1); board.data.materials.append(mat)
    try:
        p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices()
        for device in p.devices: device.use=device.type=='OPTIX'
        if any(d.use for d in p.devices): sc.cycles.device='GPU'
    except Exception:pass
    for view in shots:
        if '--only' in sys.argv and view[0] not in sys.argv[sys.argv.index('--only')+1:]:continue
        setup(view); sc.render.filepath=str(PREV/(view[0]+'.png'))
        for c in sc.collection.children:
            key=c.name.split(' ')[0]
            c.hide_render=not (view[0].startswith(key) or
                (view[0]=='BothCourts' and key in ('Lab03','Lab04')) or
                (view[0]=='Training' and key in ('CollegeA','CollegeB')))
        bpy.ops.render.render(write_still=True)


