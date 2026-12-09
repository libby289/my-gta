"""Add authored VELA GT detail to the existing rig in background Blender."""
import argparse
from math import cos, pi, sin, tau
from pathlib import Path
import sys

import bpy
import bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from vela_fbx_patch import is_cockpit_cover, patch_fbx

POLISH = '08 | GT detail pass'
SCENE = bpy.context.scene
DETAILS = []
FACE_BACK = (0, -1, 0), (0, 0, 1)
FACE_TOP = (1, 0, 0), (0, 1, 0)
FACE_FRONT = (0, 1, 0), (0, 0, 1)
MATERIALS = {
    'BlackChrome': 'Black chrome', 'Shadow': 'Panel cavities', 'Steel': 'Inconel',
    'Carbon': 'Dry carbon', 'BronzeEdge': 'Champagne · diamond', 'LensDark': 'Lamp housing',
    'Leather': 'Seat · oxblood', 'LeatherDark': 'Cockpit', 'LeatherInsert': 'Seat · perforated',
    'Stitch': 'Upholstery', 'LightGuide': 'Lens light guide', 'TailPrism': 'Tail lights · dark',
}


def group(name, parent):
    layer = bpy.data.collections.new(name)
    parent.children.link(layer)
    return layer


def register(obj, target, mat, layer, hinge=None):
    layer.objects.link(obj)
    obj.data.materials.append(next(m for m in bpy.data.materials if m.name.startswith(MATERIALS[mat])))
    if hinge:
        obj.parent = hinge
        obj.matrix_parent_inverse = hinge.matrix_world.inverted()
    obj['VELA FBX bucket'] = target
    obj['VELA FBX finish'] = 'Vela_' + mat
    obj['VELA polish part'] = True
    DETAILS.append(obj)
    return obj


def mesh(name, vertices, faces, target, mat, layer, hinge=None, smooth=False):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    data.update()
    if smooth:
        for poly in data.polygons:
            poly.use_smooth = True
    return register(bpy.data.objects.new(name, data), target, mat, layer, hinge)


def rim(name, loops, target, mat, layer, hinge=None, cap=False, close=False, smooth=False):
    count = len(loops[0])
    faces = []
    for i in range(len(loops) if close else len(loops)-1):
        j = (i+1) % len(loops)
        for k in range(count):
            next_k = (k+1) % count
            faces.append((i*count+k, i*count+next_k, j*count+next_k, j*count+k))
    if cap:
        faces += [tuple(reversed(range(count))), tuple(range(len(loops)*count-count, len(loops)*count))]
    return mesh(name, [v for loop in loops for v in loop], faces, target, mat, layer, hinge, smooth)


def basis(axes):
    u, v = (Vector(a).normalized() for a in axes)
    return u, v, u.cross(v).normalized()


def capsule(w, h, r, arc=4):
    r = min(r, min(w, h)*.5-.0001)
    for x, y, angle in ((w/2-r, h/2-r, 0), (-w/2+r, h/2-r, pi/2),
                        (-w/2+r, -h/2+r, pi), (w/2-r, -h/2+r, 3*pi/2)):
        for i in range(arc+1):
            a = angle + pi/2*i/arc
            yield x+r*cos(a), y+r*sin(a)


def plate(name, pos, axes, w, h, r, depth, target, mat, layer, hinge=None, arc=4):
    u, v, n = basis(axes)
    c = Vector(pos)
    outline = list(capsule(w, h, r, arc))
    loops = [[c+u*x*scale+v*y*scale+n*z for x, y in outline]
             for z, scale in ((-depth, .96), (-min(depth*.36, .0015), 1), (0, .96))]
    return rim(name, loops, target, mat, layer, hinge, cap=True)


def wires(name, paths, radius, target, mat, layer, hinge=None, closed=False):
    if not paths:
        return None
    data = bpy.data.curves.new(name, 'CURVE')
    data.dimensions = '3D'
    data.resolution_u = 1
    data.bevel_depth = radius
    data.bevel_resolution = 0
    for points in paths:
        spline = data.splines.new('POLY')
        spline.points.add(len(points)-1)
        for p, point in zip(spline.points, points):
            p.co = (*point, 1)
        spline.use_cyclic_u = closed
    return register(bpy.data.objects.new(name, data), target, mat, layer, hinge)


def label(name, text, pos, size, target, mat, layer, axes=FACE_BACK, hinge=None):
    data = bpy.data.curves.new(name, 'FONT')
    data.body = text
    data.align_x = 'CENTER'
    data.align_y = 'CENTER'
    data.size = size
    data.resolution_u = 3
    obj = register(bpy.data.objects.new(name, data), target, mat, layer, hinge)
    obj.location = pos
    obj.rotation_euler = Matrix(basis(axes)).transposed().to_euler()
    return obj


def hit_surface(obj, deps):
    evaluated = obj.evaluated_get(deps)
    bvh = BVHTree.FromObject(obj, deps)
    world = evaluated.matrix_world.copy()
    inv = world.inverted()

    def hit(start, direction):
        pos, normal, _, _ = bvh.ray_cast(inv @ Vector(start), inv.to_3x3() @ Vector(direction))
        if pos is None:
            return None
        return world @ pos, (inv.to_3x3().transposed() @ normal).normalized()
    return hit


def exterior(layer, deps):
    for side, sign in (('L', -1), ('R', 1)):
        prefix = 'Headlamp ' + side
        seal = bpy.data.objects[prefix+' | lens seal']
        border = [seal.matrix_world @ p.co.to_3d() for p in seal.data.splines[0].points]
        center = sum(border, Vector()) / len(border)
        inner = [p.lerp(center, .052) + Vector((0, 0, .0033)) for p in border]
        wires(prefix+' | black inner cover seal', [inner], .0014, 'Body', 'BlackChrome', layer, closed=True)
        for number in range(1, 4):
            projector = prefix+f' | projector {number}'
            bezel = bpy.data.objects[projector+' bezel']
            edge = [bezel.matrix_world @ p.co.to_3d() for p in bezel.data.splines[0].points]
            c = sum(edge, Vector()) / len(edge)
            loops = [[c+(p-c)*scale+Vector((0, 0, z)) for p in edge]
                     for scale, z in ((1.0, -.0019), (1.10, .0005), (1.20, -.0022), (1.22, -.005))]
            if sign > 0:
                loops = [list(reversed(loop)) for loop in loops]
            rim(projector+' | stepped black optic carrier', loops, 'Body', 'LensDark', layer)
            ribs = [[edge[j].lerp(c, -.13)+Vector((0,0,-.0004)),
                     edge[j].lerp(c, -.21)+Vector((0,0,-.002))] for j in range(0,len(edge),6)]
            wires(projector+' | keying ribs', ribs, .0011, 'Body', 'Steel', layer)
        cast = hit_surface(bpy.data.objects[prefix+' | optical cavity'], deps)
        strakes = []
        for i in range(6):
            x = 1.805 + .019*i
            coords = [(x+.022*t, sign*(.786+.016*t-.004*i)) for t in (0, .25, .5, .75, 1)]
            hits = [cast((px, py, 1.1), (0,0,-1)) for px, py in coords]
            if all(hits):
                strakes.append([p + Vector((0,0,.0031)) for p, _ in hits])
        wires(prefix+' | optical baffle ribs', strakes, .00155, 'Body', 'Steel', layer)

        # The original tips already have a recessed black wall. Add a shallow machined ring at the rolled edge.
        tip = bpy.data.objects[f'Exhaust {side} | Inconel double wall']
        points = [tip.matrix_world @ v.co for v in tip.data.vertices]
        straight = [v.x-.012*sign*(v.y-sign*.604)/(.047*1.39) for v in points
                    if abs(((v.y-sign*.604)/1.39)**2+((v.z-.220)/.73)**2-.047**2)<.000002]
        face_x = min(straight)
        loops = [[(face_x+.012*sign*cos(a)-step, sign*.604+r*1.39*cos(a), .220+r*.73*sin(a))
                  for a in (tau*i/64 for i in range(64))]
                 for r, step in ((.0435,.0004),(.0448,.0021),(.0471,.0021),(.0480,.0004))]
        rim(f'Exhaust {side} | machined exit lip', loops, 'Body', 'Steel', layer, smooth=True)


def seats(layer, deps):
    for side, sign in (('Driver', -1), ('Passenger', 1)):
        y = sign*.421
        prefix = side+' seat | '
        cast = hit_surface(bpy.data.objects[prefix+'backrest insert'], deps)
        pleats = []
        seams = []
        for z in (.684, .727, .77, .813, .856, .899):
            offsets = [cast((-.40, y+.012*i, z+.014*(i/6)**2), (-1,0,0)) for i in range(-6,7)]
            pleats.append([p+Vector((.0014,0,0)) for hit in offsets if hit for p, _ in [hit]])
        for width in (-.077, .077):
            for i in range(11):
                z = .702 + i*.017
                hits = [cast((-.40,y+width,z+delta),(-1,0,0)) for delta in (0,.007)]
                if all(hits):
                    seams.append([p+Vector((.0022,0,0)) for p, _ in hits])
        wires(prefix+'upholstery panel breaks', [p for p in pleats if len(p)>1], .0015, 'Cabin', 'Leather', layer)
        wires(prefix+'backrest running stitch', seams, .00078, 'Cabin', 'Stitch', layer)
        head = hit_surface(bpy.data.objects[prefix+'integrated head restraint'], deps)
        pos, _ = head((-.50,y,1.039),(-1,0,0))
        badge_pos = (pos.x+.004,y,1.039)
        plate(prefix+'headrest inset', badge_pos, FACE_FRONT, .067, .026, .011, .006, 'Cabin', 'Leather', layer)
        label(prefix+'headrest embroidery', 'V E L A', (pos.x+.005,y,1.039), .014, 'Cabin', 'Stitch', layer, FACE_FRONT)
        # Buckles sit on the inboard sides of the two seats, next to the console.
        plate(prefix+'buckle stalk',(-.665,sign*.214,.616),FACE_TOP,.071,.037,.010,.101,'Cabin','LeatherDark',layer)
        plate(prefix+'buckle receiver',(-.665,sign*.214,.624),FACE_TOP,.048,.030,.008,.014,'Cabin','BlackChrome',layer)
        plate(prefix+'buckle release tab',(-.677,sign*.214,.626),FACE_TOP,.013,.022,.004,.003,'Cabin','Leather',layer)


def cockpit(layer):
    # A continuous smoked panel covers the original screen graphics and uses the same material slots.
    for name, y, z, w, h in (('Instrument cluster',-.433,.902,.312,.117), ('Infotainment',-.018,.867,.323,.099)):
        plate(name+' | satin bezel',(.207,y,z),FACE_BACK,w,h,.019,.027,'Cabin','Steel',layer)
        plate(name+' | inset glass',(.205,y,z),FACE_BACK,w-.009,h-.009,.016,.006,'Cabin','Shadow',layer)
    for y in (-.512,-.351):
        c = Vector((.202,y,.901))
        scale_arc = [[c+Vector((0,-r*cos(a),r*sin(a))) for a in (pi*(i/24)-.18 for i in range(25))] for r in (.035,.040)]
        wires('Cluster | scales',scale_arc,.0010,'Cabin','LightGuide',layer)
        ticks = [[c+Vector((0,-r*cos(a),r*sin(a))) for r in (.032,.038)] for a in (pi*i/10 for i in range(11))]
        wires('Cluster | scale divisions',ticks,.00065,'Cabin','LightGuide',layer)
    label('Cluster | speed at rest','0',(.201,-.511,.895),.029,'Cabin','LightGuide',layer)
    label('Cluster | gear at rest','P',(.201,-.350,.894),.025,'Cabin','LightGuide',layer)
    label('Cluster | units','km/h',(.201,-.511,.878),.009,'Cabin','LightGuide',layer)
    label('Cluster | marque','VELA',(.201,-.431,.917),.016,'Cabin','LightGuide',layer)
    label('Infotainment | status','VELA   /   GT',(.201,.047,.889),.019,'Cabin','LightGuide',layer)
    label('Infotainment | parked drive mode','COMFORT',(.201,.047,.860),.012,'Cabin','LightGuide',layer)
    label('Infotainment | climate temperature','22.0',(.201,-.111,.869),.024,'Cabin','LightGuide',layer)
    for dz in (-.027,-.034):
        wires('Infotainment | soft key line',[[(.202,y-.021,.867+dz),(.202,y+.021,.867+dz)] for y in (.06,-.011,-.082)],.00065,'Cabin','LightGuide',layer)

    for i, (y, w) in enumerate(((-.609,.116),(-.095,.133),(.051,.133),(.552,.177))):
        z = .775 if i in (0,3) else .793
        plate('HVAC vent | brushed lip',(.269,y,z),FACE_BACK,w,.048,.015,.031,'Cabin','Steel',layer)
        plate('HVAC vent | dark duct',(.267,y,z),FACE_BACK,w-.008,.04,.011,.012,'Cabin','Shadow',layer)
        for dz in (-.010,0,.010):
            plate('HVAC vent | directional vane',(.265,y,z+dz),FACE_BACK,w-.027,.0045,.0018,.006,'Cabin','BlackChrome',layer,arc=2)
        plate('HVAC vent | thumb tab',(.262,y,z),FACE_BACK,.023,.007,.002,.004,'Cabin','Steel',layer,arc=2)

    # Physical centre stack controls sit clear of the original selector.
    plate('Console | switch surround',(-.181,0,.747),FACE_TOP,.257,.131,.019,.016,'Cabin','BlackChrome',layer)
    for x in (-.275,-.231,-.187,-.143,-.099):
        plate('Console | rocker cap',(x,-.037,.752),FACE_TOP,.030,.033,.005,.008,'Cabin','Steel',layer,arc=3)
        plate('Console | press surface',(x,-.037,.753),FACE_TOP,.026,.030,.005,.003,'Cabin','LeatherDark',layer,arc=3)
        wires('Console | switch witness mark',[[(x-.004,-.047,.754),(x-.004,-.027,.754)]],.00068,'Cabin','LightGuide',layer)
    plate('Console | rotary controller',(-.177,.034,.765),FACE_TOP,.043,.043,.0215,.023,'Cabin','Steel',layer,arc=6)
    plate('Console | controller top',(-.177,.034,.768),FACE_TOP,.036,.036,.018,.007,'Cabin','BlackChrome',layer,arc=6)
    label('Console | mode selector','MODE',(-.239,.031,.75),.012,'Cabin','LightGuide',layer,FACE_TOP)
    for y, z, w, h in ((-.477,.498,.064,.086),(-.366,.495,.048,.106)):
        ax = ((0,-1,0),(.37,0,.929))
        plate('Pedal | forged plate',(.505,y,z),ax,w,h,.009,.013,'Cabin','Steel',layer)
        u, v, n = basis(ax)
        for i in range(5):
            p = Vector((.505,y,z))+v*(i-2)*.012+n*.001
            plate('Pedal | rubber grip',p,ax,w*.76,.0045,.002,.003,'Cabin','LeatherDark',layer,arc=2)


def door_cards(layer, deps):
    for side, sign, game_side in (('L', -1, 'R'), ('R', 1, 'L')):
        hinge = bpy.data.objects['Door_'+side]
        target = 'Geometry_Door_'+game_side
        prefix = 'Door '+side+' | '
        cast = hit_surface(bpy.data.objects[prefix+'interior panel'], deps)
        p, _ = cast((.535,0,.501),(0,sign,0))
        u = (sign,0,0)
        axes = u, (0,0,1)
        _, _, normal = basis(axes)
        c = p+normal*.016
        plate(prefix+'speaker | mounting bezel',c,axes,.163,.105,.034,.020,target,'Steel',layer,hinge)
        plate(prefix+'speaker | acoustic mesh',c+normal*.0012,axes,.153,.095,.031,.012,target,'BlackChrome',layer,hinge)
        u, v, n = basis(axes)
        paths = []
        for row in range(-4,5):
            for col in range(-7,8):
                x, z = .0094*(col+(row%2)*.5), .0092*row
                if (x/.072)**2+(z/.045)**2 < .96:
                    p2 = c+u*x+v*z+n*.0016
                    paths.append([p2-v*.0016, p2+v*.0016])
        wires(prefix+'speaker | perforation pattern',paths,.00092,target,'Shadow',layer,hinge)
        p, _ = cast((-.35,0,.457),(0,sign,0))
        # A shallow formed pocket with a raised edge. Its projection follows the door card.
        paths = []
        for x, z in capsule(.515,.097,.034,arc=5):
            sample = cast((p.x+x,0,p.z+z),(0,sign,0))
            assert sample, 'Door pocket beyond the original panel'
            paths.append(sample[0]+normal*.008)
        inner = [q.lerp(p,.067)+normal*.003 for q in paths]
        lip = [q+normal*.005 for q in paths]
        loops = [paths, lip, inner]
        if sign < 0:
            loops = [list(reversed(loop)) for loop in loops]
        rim(prefix+'door pocket | formed trim',loops,target,'LeatherDark',layer,hinge)
        wires(prefix+'door pocket | piping',[inner],.0013,target,'Leather',layer,hinge,closed=True)
        for x in (-.157,-.108):
            btn = (x,sign*.730,.668)
            plate(prefix+'window control | bezel',btn,FACE_TOP,.040,.033,.006,.009,target,'BlackChrome',layer,hinge)
            plate(prefix+'window control | satin edge',(x,sign*.730,.669),FACE_TOP,.028,.024,.004,.004,target,'Steel',layer,hinge)
        # The scuff plate remains with the chassis when the door swings out.
        c = (-.210,sign*.728,.459)
        plate('Sill '+side+' | satin scuff plate',c,FACE_TOP,.633,.077,.013,.012,'Cabin','BlackChrome',layer)
        plate('Sill '+side+' | brushed inlay',(-.210,sign*.728,.461),FACE_TOP,.494,.046,.008,.004,'Cabin','Steel',layer)
        orient = (0,sign*-1,0), (sign,0,0)
        label('Sill '+side+' | pressed lettering','V E L A   G T',(-.210,sign*.728,.462),.029,'Cabin','LeatherDark',layer,orient)



def clear_cockpit_cover():
    # The original exterior loft spans the cabin right through the seats and steering wheel.
    # Trim the hidden center deck only. The shoulders, doors, jambs and window geometry stay intact.
    shell = bpy.data.objects['Body shell | open door apertures']
    bm = bmesh.new()
    try:
        bm.from_mesh(shell.data)
        bm.normal_update()
        cut = [f for f in bm.faces if is_cockpit_cover(f.calc_center_median(), f.normal)]
        assert cut
        bmesh.ops.delete(bm, geom=cut, context='FACES')
        bm.to_mesh(shell.data)
        shell.data.update()
        print(f'Opened the cabin through {len(cut):,} static loft faces.', flush=True)
    finally:
        bm.free()

def add_cabin_camera():
    name = '05 | Open cockpit'
    data = bpy.data.cameras.new(name)
    data.lens = 27
    obj = bpy.data.objects.new(name,data)
    bpy.data.collections['CAMERAS | Front, rear and detail'].objects.link(obj)
    obj.location = (-.60,-.705,1.025)
    obj.rotation_euler = (Vector((.19,-.09,.760))-obj.location).to_track_quat('-Z','Y').to_euler()
    return obj


def render_previews(folder, cabin_camera, cpu):
    folder.mkdir(parents=True, exist_ok=True)
    if not cpu:
        prefs = bpy.context.preferences.addons['cycles'].preferences
        try:
            prefs.compute_device_type = 'OPTIX'
            prefs.refresh_devices()
            for device in prefs.devices:
                device.use = device.type == 'OPTIX'
            SCENE.cycles.device = 'GPU' if any(d.use for d in prefs.devices) else 'CPU'
        except (RuntimeError, TypeError):
            SCENE.cycles.device = 'CPU'
    else:
        SCENE.cycles.device = 'CPU'
    SCENE.render.resolution_x, SCENE.render.resolution_y = (1440, 900)
    SCENE.cycles.samples = 20
    SCENE.cycles.use_denoising = True
    shots = [(1,'01 | Front three-quarter','VELA_GT_Front'),
             (2,'02 | Rear three-quarter','VELA_GT_Rear'),
             (24,'04 | Door demonstration','VELA_GT_Open_Doors'),
             (24,cabin_camera.name,'VELA_GT_Cabin')]
    fill = bpy.data.objects['Cockpit fill']
    door_marker = next(marker for marker in SCENE.timeline_markers if marker.frame == 4)
    door_camera = door_marker.camera
    try:
        for frame, camera, filename in shots:
            shot_camera = bpy.data.objects[camera]
            if frame == 24:
                door_marker.camera = shot_camera
            SCENE.frame_set(frame)
            SCENE.camera = shot_camera
            fill.data.energy = 16 if frame == 24 else 5.5
            SCENE.render.filepath = str(folder/(filename+'.png'))
            bpy.ops.render.render(write_still=True)
            print('Rendered', filename, flush=True)
    finally:
        door_marker.camera = door_camera


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--baseline-fbx', type=Path, required=True)
    parser.add_argument('--out', type=Path, default=HERE)
    parser.add_argument('--previews', type=Path)
    parser.add_argument('--cpu', action='store_true')
    parser.add_argument('--render-existing', action='store_true', help='Render a previously saved polish blend')
    args = parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    if args.render_existing:
        render_previews(args.previews.resolve(), bpy.data.objects['05 | Open cockpit'], args.cpu)
        return
    assert bpy.data.collections.get(POLISH) is None, 'Open the original VELA_GT_Rigged.blend before generating'
    SCENE.frame_set(1)
    pivots = [ob for ob in bpy.data.collections['VELA GT'].all_objects if ob.type=='EMPTY']
    before = {frame: rig_snapshot(pivots, frame) for frame in (1,12,24,62)}
    SCENE.frame_set(1)
    body_layer = group(POLISH,bpy.data.collections['VELA GT'])
    deps = bpy.context.evaluated_depsgraph_get()
    exterior(group('Lighting and exhaust',body_layer),deps)
    cabin = group('Cockpit fittings',body_layer)
    cockpit(cabin)
    seats(cabin,deps)
    door_cards(group('Door furniture',body_layer),deps)
    clear_cockpit_cover()
    camera = add_cabin_camera()
    assert all(rig_snapshot(pivots,frame)==before[frame] for frame in before), 'Original rig pose changed'
    SCENE.frame_set(1)
    bpy.context.view_layer.update()
    for obj in DETAILS:
        if not obj.parent:
            continue
        pos_closed = obj.matrix_world.copy()
        SCENE.frame_set(24)
        assert obj.matrix_world != pos_closed, f'{obj.name} did not follow its hinge'
        SCENE.frame_set(1)
    args.out = args.out.resolve()
    args.out.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(args.out/'VELA_GT_Polished.blend'),compress=True)
    patch_fbx(args.baseline_fbx, args.out/'VELA_GT.fbx', DETAILS)
    if args.previews:
        render_previews(args.previews.resolve(),camera,args.cpu)


def rig_snapshot(pivots, frame):
    SCENE.frame_set(frame)
    return {ob.name: (ob.parent.name if ob.parent else None, tuple(tuple(row) for row in ob.matrix_world)) for ob in pivots}


if __name__=='__main__':
    main()
