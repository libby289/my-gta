"""Build the editable stairwell modules and export their visual-only FBX.

blender --background --factory-startup --python-exit-code 1 --python build_interior_structure.py -- --render
"""
import argparse
from math import cos, pi, sin, sqrt
from pathlib import Path
import sys

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE))

from build_interior_kit import KIT_DIR, PREVIEW, configure_gpu, export_kit, model_meta
from interior_atlas import make_material
from interior_mesh import Workshop
from interior_preview import area, camera, place, scene_base, stage_props

# Metres. These are the visual contract in CampusInterior.Stairs.cs.
# In the source, +Z is up and -Y is forward from the start of a flight.
LANE, RISE, RUN, STEPS = 2.50, 2.50, 5.10, 16
SHAFT_WIDTH, SLAB_DEPTH = 5.00, .24
LEVEL_DEPTH, TURN_DEPTH, FOUNDATION_DEPTH = 3.85, 2.35, 7.45
RAIL_HEIGHT, RAIL_INSET = 1.03, .19
DOOR_WIDTH, DOOR_HEIGHT = 2.40, 3.05


def at(x, along, height):
    return (x, -along, height)


def extrude_profile(work, name, width, profile, swatch):
    """Extrude a CCW profile in (forward distance, height) across the stair."""
    count = len(profile)
    vertices = [at(x, distance, height) for x in (-width / 2, width / 2) for distance, height in profile]
    sides = [(i, i + count, (i + 1) % count + count, (i + 1) % count) for i in range(count)]
    faces = [tuple(range(count)), tuple(range(count * 2 - 1, count - 1, -1)), *sides]
    return work.shape(name, vertices, faces, swatch)


def flight(work):
    going, riser = RUN / STEPS, RISE / STEPS
    # The folded underside is a single piece. Each stone cap and nosing is separately editable.
    profile = [(0, -.254), (RUN, RISE - .254)]
    for i in reversed(range(STEPS)):
        top = (i + 1) * riser - .046
        right = (i + 1) * going + (.024 if i < STEPS - 1 else 0)
        profile.extend(((right, top), (i * going + .024, top)))
    profile.append((0, 0))
    extrude_profile(work, 'Folded concrete carriage', LANE - .012, profile, 'Graphite')

    for i in range(STEPS):
        front, top = i * going, (i + 1) * riser
        label = f'Tread {i + 1:02d}'
        # The stone pad and thin perimeter trim meet at the top of the original riser.
        work.box(label + ' | stone cap', at(0, front + (.066 + going) / 2, top - .03),
                 (LANE, going - .067, .060), 'Stone', edge=.0035, segments=2)
        riser_top, riser_bottom = top - .047, top - riser - .009
        work.box(label + ' | terrazzo riser', at(0, front + .014, (riser_top + riser_bottom) / 2),
                 (LANE - .010, .024, riser_top - riser_bottom), 'Terrazzo', edge=.0015)
        nosing = [(.001, -.046), (.067, -.046), (.067, -.003), (.057, -.003),
                  (.057, -.006), (.014, -.006), (.010, 0), (.004, -.002), (.001, -.006)]
        extrude_profile(work, label + ' | rebated brass nosing', LANE - .008,
                        [(front + s, top + y) for s, y in nosing], 'Brass')
        grip = 'Celadon' if i in (0, STEPS - 1) else 'Rubber'
        for j in range(3):
            work.box(label + f' | traction ridge {j + 1}', at(0, front + .022 + .014 * j, top - .005),
                     (LANE - .23, .009, .009), grip, edge=.0015)

    for sign in (-1, 1):
        x = sign * (LANE / 2 - RAIL_INSET)
        side = 'L' if sign < 0 else 'R'
        ends = [.026, RUN - .026]
        work.tube(f'{side} | lacquered cherry handrail',
                  [at(x, s, RAIL_HEIGHT + s * RISE / RUN) for s in ends], .043, 'Cherry', sides=16)
        for end, height in [(0, RAIL_HEIGHT), (RUN, RISE + RAIL_HEIGHT)]:
            inset = .033 if end == 0 else -.033
            work.tube(f'{side} | rail end ferrule', [at(x, end, height), at(x, end + inset, height + inset * RISE / RUN)],
                      .044, 'Steel', sides=16)
        for i in range(5):
            s = .14 + (RUN - .28) * i / 4
            y = RAIL_HEIGHT + s * RISE / RUN
            wall_x = sign * 1.140
            work.box(f'{side} | escutcheon {i + 1}', at(wall_x, s, y - .127),
                     (.030, .105, .152), 'Graphite', edge=.012, segments=2)
            work.tube(f'{side} | bent bracket {i + 1}',
                      [at(wall_x, s, y - .127), at(x + sign * .021, s, y - .127),
                       at(x + sign * .006, s, y - .106), at(x, s, y - .035)], .016, 'Steel', sides=10)
            for dy in (-.037, .037):
                work.rod(f'{side} | flush screw', at(wall_x, s, y - .127 + dy),
                         at(wall_x - sign * .02, s, y - .127 + dy), .006, 'Steel', sides=8)


def slab(work, depth, rows):
    # Origin at slab center, matching the collider transform used by StairSlab.
    half = SLAB_DEPTH / 2
    edge = .095
    work.box('Slab core and recessed joints', (0, 0, -.008), (SHAFT_WIDTH - .002, depth - .002, SLAB_DEPTH - .016),
             'Graphite', edge=.003)
    for sign in (-1, 1):
        work.box('Stone edge | short', at(0, sign * (depth - edge) / 2, half - .016),
                 (SHAFT_WIDTH, edge, .032), 'Stone', edge=.0035)
        work.box('Stone edge | long', at(sign * (SHAFT_WIDTH - edge) / 2, 0, half - .016),
                 (edge, depth - 2 * edge - .005, .032), 'Stone', edge=.0035)
    inner_width, inner_depth = SHAFT_WIDTH - 2 * edge, depth - 2 * edge
    step = inner_width / 5
    course = inner_depth / rows
    for row in range(rows):
        start = -inner_width / 2
        cuts = [start, *(start + (i + (.5 if row % 2 else 0)) * step
                          for i in range(0 if row % 2 else 1, 5)), -start]
        for col, (left, right) in enumerate(zip(cuts, cuts[1:])):
            # Vary atlas offsets without changing the overall stone color.
            patch = (.11 * ((row + col) % 3), .07 * ((row + col * 2) % 3), .77, .82)
            work.box(f'Terrazzo | course {row + 1}, tile {col + 1}',
                     at((left + right) / 2, -inner_depth / 2 + (row + .5) * course, half - .016),
                     (right - left - .005, course - .005, .032), 'Terrazzo', edge=.0025, patch=patch)


def turn_rail(work):
    half = SHAFT_WIDTH / 2 - RAIL_INSET
    far = TURN_DEPTH - RAIL_INSET
    corner = .20
    points = [at(-half, -.006, RAIL_HEIGHT), at(-half, far - corner, RAIL_HEIGHT)]
    for sense in (-1, 1):
        for i in range(9):
            angle = (i if sense < 0 else 8 - i) * pi / 16
            if sense < 0 and i == 0:
                continue
            points.append(at(sense * (half - corner + corner * cos(angle)),
                             far - corner + corner * sin(angle), RAIL_HEIGHT))
    points.append(at(half, -.006, RAIL_HEIGHT))
    work.tube('Continuous radiused cherry handrail', points, .043, 'Cherry', sides=16)

    posts = [(x, z) for x in (-half, half) for z in (.23, 1.32)]
    posts += [(x, far) for x in (-1.67, -.56, .56, 1.67)]
    for i, (x, z) in enumerate(posts):
        work.box(f'Baluster {i + 1} | powder-coated steel', at(x, z, .499),
                 (.047, .040, .994), 'Graphite', edge=.005)
        work.box(f'Baluster {i + 1} | stainless shoe', at(x, z, .009),
                 (.110, .105, .018), 'Steel', edge=.005)
        for dx in (-.031, .031):
            work.rod('Recessed anchor', at(x + dx, z, .018), at(x + dx, z, .022), .008, 'Graphite', sides=8)
        work.box(f'Baluster {i + 1} | handrail saddle', at(x, z, .989),
                 (.077, .060, .028), 'Steel', edge=.005)


def portal(work):
    jamb = .14
    for side in (-1, 1):
        x = side * (DOOR_WIDTH + jamb) / 2
        work.box('Aluminium jamb | deep rebated casing', (x, 0, DOOR_HEIGHT / 2),
                 (jamb, .390, DOOR_HEIGHT), 'Ink', edge=.006, segments=2)
        for face in (-1, 1):
            work.box('Jamb | narrow brushed stop', (x + side * .038, face * .192, DOOR_HEIGHT / 2),
                     (.016, .016, DOOR_HEIGHT - .045), 'Steel', edge=.002)
            work.box('Jamb | ceramic level marker', (x - side * .016, face * .197, 1.58),
                     (.039, .012, .63), 'Celadon', edge=.002)
            work.box('Jamb | kick plate', (x, face * .192, .15),
                     (jamb - .028, .015, .25), 'Graphite', edge=.003)
    work.box('Rebated header | continuous casing', (0, 0, DOOR_HEIGHT + .06),
             (DOOR_WIDTH + 2 * jamb, .390, .120), 'Ink', edge=.006, segments=2)
    for face in (-1, 1):
        work.box('Header | brushed seam', (0, face * .193, DOOR_HEIGHT + .035),
                 (DOOR_WIDTH + 2 * jamb - .035, .013, .014), 'Steel', edge=.002)
    work.box('Machined flush threshold', (0, 0, .012), (DOOR_WIDTH, .370, .018), 'Graphite', edge=.006)
    for y in (-.136, .136):
        work.box('Threshold | tactile seam', (0, y, .020), (DOOR_WIDTH - .024, .014, .002), 'Steel', edge=.0008)


MODULES = {
    'StructureStairFlight': (flight, ()),
    'StructureStairLevel': (slab, (LEVEL_DEPTH, 5)),
    'StructureStairTurn': (slab, (TURN_DEPTH, 3)),
    'StructureStairFoundation': (slab, (FOUNDATION_DEPTH, 9)),
    'StructureStairTurnRail': (turn_rail, ()),
    'StructureStairPortal': (portal, ()),
}


def previews(kit, material, samples):
    stairwell = scene_base('01 Stairwell', samples)
    stage = stage_props(stairwell, material)
    place(stairwell, kit, 'StructureStairLevel', at(0, -LEVEL_DEPTH / 2, -.12))
    place(stairwell, kit, 'StructureStairFoundation', at(0, (RUN + TURN_DEPTH) / 2, -.12))
    place(stairwell, kit, 'StructureStairFlight', at(-LANE / 2, 0, 0))
    place(stairwell, kit, 'StructureStairTurn', at(0, RUN + TURN_DEPTH / 2, RISE - .12))
    place(stairwell, kit, 'StructureStairTurnRail', at(0, RUN, RISE))
    place(stairwell, kit, 'StructureStairFlight', at(LANE / 2, RUN, RISE), yaw=180)
    place(stairwell, kit, 'StructureStairPortal', at(-SHAFT_WIDTH / 2 - .03, -1.80, 0), yaw=90)
    stage.box('Study hall floor', (-4.42, 1.54, -.13), (3.65, 6, .26), 'Ash')
    stage.box('Front wall', at(0, -4.03, 2.50), (5.25, .22, 5), 'Stone')
    for y, depth in [(3.47, .94), (-3.47, 8.14)]:
        stage.box('Stair opening wall segment', (-2.57, y, 2.50), (.20, depth, 5), 'Porcelain')
    stage.box('Stair opening lintel', (-2.57, 1.80, 4.025), (.20, 2.40, 1.95), 'Porcelain')
    stage.box('Divider wall', at(0, RUN / 2, 2.50), (.22, RUN, 5), 'Stone')
    stage.box('Closed lower stair bay', at(1.25, .13, 1.55), (2.5, .26, 3.10), 'Porcelain')
    stage.box('Shaft side wall', at(2.56, 1.80, 2.50), (.22, 11.5, 5), 'Porcelain')
    stage.box('Front landing skirting', at(1.18, -.005, .11), (2.14, .021, .18), 'Graphite')
    stage.box('Rear wall under light slot', at(0, RUN + TURN_DEPTH, 1.78), (5.25, .22, 3.56), 'Porcelain')
    stage.box('Rear wall above light slot', at(0, RUN + TURN_DEPTH, 4.85), (5.25, .22, .30), 'Porcelain')
    for x in (-2.47, 0, 2.47):
        stage.box('Light slot mullion', at(x, RUN + TURN_DEPTH, 4.13), (.10, .24, 1.14), 'Ink')
    area(stairwell, 'Cool window key', (0, -7.6, 4.15), (-.8, -2.5, 1.0), (.82, .92, 1), 950, 4.7, 1.22)
    area(stairwell, 'Warm hall bounce', (-3.2, 2.0, 3.0), (-.85, -.4, 1.2), (1, .83, .66), 165, 2.0, 2.7)
    area(stairwell, 'Overhead diffuse', (.18, -2.0, 6.4), (0, -1.5, 0), (1, .93, .83), 620, 3.6, 5.0)
    camera(stairwell, (-2.20, 3.45, 1.56), (-.89, -1.30, 1.86), 23)

    details = scene_base('02 Stone and metalwork', samples)
    stage = stage_props(details, material)
    place(details, kit, 'StructureStairFlight', at(0, 0, 0))
    place(details, kit, 'StructureStairLevel', at(0, -LEVEL_DEPTH / 2, -.12))
    stage.box('Sidewall sample', at(1.28, 1.70, 1.25), (.30, 4.4, 3.0), 'Porcelain')
    area(details, 'Broad warm key', (-1.2, .40, 3.5), (.8, -.6, .5), (1, .88, .74), 300, 2.9, 2.3)
    area(details, 'Raking cool fill', (1.5, -2.0, 3.2), (1, -.85, .8), (.73, .87, 1), 200, 1.6, 1.6)
    camera(details, (-.82, 1.69, 1.21), (.56, -.64, .63), 35)
    return [(stairwell, 'Stairwell_Structure.png'), (details, 'Stair_Tread_Detail.png')]


def write_fbx(works):
    fbx = KIT_DIR / 'CampusInteriorStructure.fbx'
    rows = export_kit(works, fbx)
    model_meta(fbx)
    for row in rows:
        print(row, flush=True)


def export_edited_blend(path):
    """Use the saved edit meshes in module-local coordinates, keeping the source file intact."""
    bpy.ops.wm.open_mainfile(filepath=str(path.resolve()))
    bpy.context.window.scene = bpy.data.scenes['03 Editable modules']
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    material = bpy.data.materials['Feicui interiors | material atlas']
    works = []
    for name in MODULES:
        source = bpy.data.collections[name]
        # Reserve the exact FBX node names in the scratch session, including names used by preview instances.
        source.name = name + ' | source'
        if name in bpy.data.objects:
            bpy.data.objects[name].name = name + ' | source object'
        work = Workshop(name, material)
        for obj in source.objects:
            if obj.type == 'MESH':
                work.collection.objects.link(obj)
        works.append(work)
    write_fbx(works)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    operation = parser.add_mutually_exclusive_group()
    operation.add_argument('--render', action='store_true')
    operation.add_argument('--export-edits', type=Path, metavar='BLEND', help='Export saved Blender edits without regenerating the source.')
    parser.add_argument('--device', default='CPU', choices=('CPU', 'OPTIX', 'CUDA'))
    parser.add_argument('--samples', type=int, default=32)
    parser.add_argument('--percent', type=int, default=100, choices=range(10, 101), metavar='10–100')
    args = parser.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [])
    if args.export_edits:
        export_edited_blend(args.export_edits)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    shop = bpy.context.scene
    shop.name = '03 Editable modules'
    shop.unit_settings.system = 'METRIC'
    material = make_material(KIT_DIR)
    works, kit = [], {}
    for name, (build, params) in MODULES.items():
        work = Workshop(name, material)
        work.collection.asset_data.description = 'Feicui Campus stairwell module. Metric. Gameplay anchor at origin.'
        build(work, *params)
        works.append(work)
        kit[name] = work.collection

    write_fbx(works)
    for work, offset in zip(works, [(0, 0, 0), (5, -2, 0), (11, -2, 0), (17, -2, 0), (5, 2, 0), (11, 2, 0)]):
        # Separate the directly editable parts on the workshop sheet. Instances cancel the offset.
        anchor = bpy.data.objects.new(work.collection.name + ' | origin', None)
        work.collection.objects.link(anchor)
        for obj in work.collection.objects:
            if obj != anchor:
                obj.parent = anchor
        anchor.location = offset
        work.collection.instance_offset = Vector(offset)
        shop.collection.children.link(work.collection)
    render_scenes = previews(kit, material, args.samples)
    bpy.context.window.scene = render_scenes[0][0]
    for screen in bpy.data.screens:
        for area_view in (a for a in screen.areas if a.type == 'VIEW_3D'):
            view = area_view.spaces.active
            view.region_3d.view_perspective = 'CAMERA'
            view.shading.color_type = 'TEXTURE'
            view.overlay.show_overlays = False
    for scene, image in render_scenes:
        scene.render.filepath = '//../../../Previews/Rebuild/Interiors/' + image
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE / 'Campus_Interior_Structure.blend'), compress=True)
    if args.render:
        PREVIEW.mkdir(parents=True, exist_ok=True)
        configure_gpu(args.device, [scene for scene, _ in render_scenes])
        for scene, image in render_scenes:
            scene.render.resolution_percentage = args.percent
            scene.render.filepath = str(PREVIEW / image)
            bpy.ops.render.render(write_still=True, scene=scene.name)


if __name__ == '__main__':
    main()
