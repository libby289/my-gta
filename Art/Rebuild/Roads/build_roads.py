"""Build editable campus paving meshes and export two world-aligned Unity models."""
import argparse
from collections import Counter, defaultdict
from dataclasses import dataclass
import json
import math
from pathlib import Path
import re
import sys
from tempfile import TemporaryDirectory

import bpy
import numpy as np
from mathutils import Quaternion, Vector
from mathutils.geometry import delaunay_2d_cdt, tessellate_polygon

sys.dont_write_bytecode = True
SOURCE = Path(__file__).resolve().parent
sys.path.insert(0, str(SOURCE))
from road_assets import SURFACES, create_materials, export_fbx, pack_textures, write_assets, write_if_changed

REPO = SOURCE.parents[2]
WORLD = REPO / 'FeicuiCampus/Assets/FeicuiCampus/Scripts/World'
UNITY = REPO / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Roads'
PREVIEWS = REPO / 'Previews/Rebuild/Roads'
NETWORK = 'CampusRoadNetwork'
LAKESIDE = 'CampusLakesideWalk'
NUMBER = r'(-?(?:\d+(?:\.\d*)?|\.\d+))f?'


@dataclass(frozen=True)
class Surface:
    model: str
    material: str
    height: float
    priority: int


ASPHALT = Surface(NETWORK, 'RoadAsphalt', .024, 90)
# The dashes occupy their own faces in the asphalt, so no render offset is needed.
PAINT = Surface(NETWORK, 'RoadMarking', ASPHALT.height, 100)
CURB = Surface(NETWORK, 'RoadGranite', .062, 80)
SIDEWALK = Surface(NETWORK, 'RoadWalkSlabs', .047, 55)
WALK = Surface(NETWORK, 'RoadSetts', .046, 60)
ENTRANCE = Surface(NETWORK, 'RoadSetts', .052, 63)
FORECOURT = Surface(NETWORK, 'RoadSetts', .048, 62)
FESTIVAL = Surface(NETWORK, 'RoadSetts', .057, 65)
PROMENADE = Surface(LAKESIDE, 'RoadWalkSlabs', .050, 70)
LAKE_EDGE = Surface(LAKESIDE, 'RoadGranite', .064, 79)
BRIDGE_PATH = Surface(LAKESIDE, 'RoadSetts', .048, 72)
PLAZA_PATH = Surface(LAKESIDE, 'RoadSetts', .053, 73)


def capture(pattern, text):
    match = re.search(pattern, text)
    if match is None:
        raise RuntimeError(f'Cannot read gameplay layout from pattern: {pattern}')
    return match.groups()


def rectangle(center, right, forward, width, depth):
    return [center + right * x * width / 2 + forward * y * depth / 2
            for x, y in [(-1, -1), (1, -1), (1, 1), (-1, 1)]]


def signed_area(points):
    a, b, c = points
    return ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) * .5


class PavingPlan:
    def __init__(self):
        self.points = []
        self.faces = []
        self.surfaces = []
        self.guides = []
        self.areas = []

    def quad(self, surface, a, b, c, d):
        # Reproduce the original quad diagonal, including at tight shoreline bends.
        for triangle in [(a, b, c), (a, c, d)]:
            area = signed_area(triangle)
            if abs(area) < 1e-8:
                continue
            if area < 0:
                triangle = triangle[::-1]
            index = len(self.points)
            self.points.extend(triangle)
            self.faces.append((index, index + 1, index + 2))
            self.surfaces.append(surface)
            self.areas.append(abs(area))

    def strip(self, surface, a, b, width):
        direction = (b - a).normalized()
        side = Vector((direction.y, -direction.x)) * width / 2
        self.quad(surface, a + side, a - side, b - side, b + side)

    def ribbon(self, surface, points, width, offset=0, loop=False):
        # Replicate CampusEnvironment.Ribbon's clamped miter joins.
        normals = []
        for index, current in enumerate(points):
            before = points[(index - 1) % len(points)] if index or loop else current
            after = points[(index + 1) % len(points)] if index < len(points) - 1 or loop else current
            incoming = (current - before).normalized()
            outgoing = (after - current).normalized()
            tangent = (incoming + outgoing).normalized()
            reference = incoming if incoming.length_squared else outgoing
            if tangent.length_squared < .05:
                tangent = reference
            normals.append(Vector((tangent.y, -tangent.x)) / max(.64, tangent.dot(reference)))
        low, high = offset - width / 2, offset + width / 2
        for index in range(len(points) if loop else len(points) - 1):
            other = (index + 1) % len(points)
            self.quad(surface, points[index] + high * normals[index], points[index] + low * normals[index],
                      points[other] + low * normals[other], points[other] + high * normals[other])


def read_plan():
    site = (WORLD / 'CampusSitePlan.cs').read_text(encoding='utf8')
    layout = (WORLD / 'CampusLayout.cs').read_text(encoding='utf8')
    plaza = (WORLD / 'CampusPlaza.cs').read_text(encoding='utf8')
    shoreline = (WORLD / 'CampusOsmShoreline.cs').read_text(encoding='utf8')
    scale, = map(float, capture(r'const float Scale = ' + NUMBER, site))
    tail = site.split('CampusRoute[] Routes =', 1)[1].split('};', 1)[0]
    route_matches = re.findall(r'new CampusRoute\(' + NUMBER + r',\s*(true|false),\s*(.*?)\)(?=\s*(?:,\s*new CampusRoute|\Z))',
                               tail, re.S)
    plan = PavingPlan()
    routes = []
    for width_text, paved_text, coordinates in route_matches:
        points = [Vector((float(x) * scale, float(y) * scale))
                  for x, y in re.findall(r'P\(' + NUMBER + r',\s*' + NUMBER + r'\)', coordinates)]
        if len(points) < 2 or len(points) != coordinates.count('P('):
            raise RuntimeError(f'Incomplete route {len(routes) + 1}')
        routes.append((float(width_text), paved_text == 'true', points))
    if not routes or len(routes) != tail.count('new CampusRoute('):
        raise RuntimeError('Incomplete CampusSitePlan.Routes scan')
    for index, (width, paved, points) in enumerate(routes, 1):
        plan.guides.append((f'{"Road" if paved else "Walk"} {index:02d}', points, False))
        if not paved:
            plan.ribbon(WALK, points, width)
            continue
        plan.ribbon(ASPHALT, points, width)
        for side in (-1, 1):
            plan.ribbon(CURB, points, .26, side * (width / 2 + .08))
            plan.ribbon(SIDEWALK, points, 1.82, side * (width / 2 + 1.13))
        if width >= 9:
            for a, b in zip(points, points[1:]):
                direction = (b - a).normalized()
                distance = 7.0
                while distance < (b - a).length - 7:
                    plan.strip(PAINT, a + direction * distance, a + direction * (distance + 2.8), .095)
                    distance += 8.5

    buildings = re.findall(r'new CampusBuilding\("([\w-]+)",\s*"[^"]*",\s*"[^"]*",\s*'
                           + r',\s*'.join([NUMBER] * 6), layout)
    if not buildings or len(buildings) != layout.count('new CampusBuilding('):
        raise RuntimeError('Incomplete CampusLayout.Buildings scan')
    for name, x, y, width, depth, _, angle in buildings:
        yaw = math.radians(float(angle))
        forward = Vector((math.sin(yaw), math.cos(yaw)))
        right = Vector((math.cos(yaw), -math.sin(yaw)))
        door_local_z = -float(depth) / 2 + (.60 if name == 'library' else -.25)
        entrance = Vector((float(x) * scale, float(y) * scale)) + forward * (door_local_z - 1.28)
        plan.strip(ENTRANCE, entrance + forward, entrance - forward * 19, 4.45)
        if name == 'library':
            plan.quad(FORECOURT, *rectangle(entrance - forward * 8.5, right, forward, float(width) + 1, 10.2))

    event_x, event_y = map(float, capture(r'EventDesk = CampusSitePlan.At\(' + NUMBER + r',\s*' + NUMBER, layout))
    plan.quad(FESTIVAL, *rectangle(Vector((event_x * scale, event_y * scale + 1.25)),
                                 Vector((1, 0)), Vector((0, 1)), 19, 12.2))

    raw_shore = json.loads((SOURCE.parent / 'Site/game_site.json').read_text(encoding='utf8'))['shore']
    outer = shoreline.split('Vector2[] Outer =', 1)[1].split('};', 1)[0]
    shore = [Vector((float(x), float(y))) for x, y in re.findall(r'new\(' + NUMBER + r',\s*' + NUMBER, outer)]
    if len(raw_shore) != len(shore) or any((Vector(p) - q).length > .00075 for p, q in zip(raw_shore, shore)):
        raise RuntimeError('Fitted game_site.json and CampusOsmShoreline.Outer disagree')
    # Use the same millimetre-rounded game coordinates for matching rails and the trail.
    trail_width, = map(float, capture(r'ShoreTrailWidth = ' + NUMBER, site))
    trail_offset, = map(float, capture(r'ShoreTrail = OffsetClockwiseLoop\(LakeOutline, ' + NUMBER, site))
    path = []
    for index, position in enumerate(shore):
        tangent = (shore[(index + 1) % len(shore)] - shore[index - 1]).normalized()
        path.append(position + Vector((-tangent.y, tangent.x)) * trail_offset)
    plan.guides.append(('Liren Lake promenade', path, True))
    plan.ribbon(PROMENADE, path, trail_width, loop=True)
    plan.ribbon(LAKE_EDGE, path, .11, -1.92, loop=True)

    west, east, bridge_y = [float(capture(r'\b' + name + r' = ' + NUMBER + r' \* CampusSitePlan.Scale', layout)[0]) * scale
                           for name in ('BridgeWestX', 'BridgeEastX', 'BridgeZ')]
    plan.strip(BRIDGE_PATH, Vector((west - 4.2, bridge_y)), Vector((west, bridge_y)), 4.1)
    plan.strip(BRIDGE_PATH, Vector((east, bridge_y)), Vector((east + 8, bridge_y + 1)), 4.1)
    plaza_x, plaza_y = map(float, capture(r'Center = CampusSitePlan.At\(' + NUMBER + r',\s*' + NUMBER, plaza))
    plaza_scale, = map(float, capture(r'FootprintScale = ' + NUMBER, plaza))
    plan.strip(PLAZA_PATH, Vector((plaza_x * scale, plaza_y * scale + 19.95 * plaza_scale)),
              Vector((plaza_x * scale, plaza_y * scale + 23.3 * plaza_scale)), 3.45)
    print(f'Layout: {len(routes)} routes ({sum(paved for _, paved, _ in routes)} paved), '
          f'{len(buildings)} entrances, {len(path)} promenade points, 3 landmark connections')
    return plan, shore


def get_tile(model, point):
    return model, math.floor(point[0] / 200), math.floor(point[1] / 200)


def tessellate(plan):
    # Partition all surfaces together. Each point in the historical footprint gets one top face.
    # Roads keep priority over sidewalks and curbs at junctions, and markers win only on asphalt.
    constraints = [edge for a, b, c in plan.faces for edge in ((a, b), (b, c), (c, a))]
    points, _, triangles, _, _, _ = delaunay_2d_cdt(plan.points, constraints, [], 0, .0001, False)
    # Classify against the source triangles instead of relying on face flood-fill across
    # overlapping constraints (including centimetre-wide dashes and tight shore turns).
    source_points = np.asarray([tuple(point) for point in plan.points]).reshape(-1, 3, 2)
    lower, upper = source_points.min(axis=1), source_points.max(axis=1)
    source_edges = np.roll(source_points, -1, axis=1) - source_points
    tiles = defaultdict(list)
    boundary = defaultdict(list)
    covered = [0.0] * len(plan.faces)
    used = set()
    materials = Counter()
    covered_area = 0.0
    for triangle in triangles:
        coords = [points[index] for index in triangle]
        centre = np.asarray([tuple(point) for point in coords]).mean(axis=0)
        candidates = np.flatnonzero(((lower <= centre) & (centre <= upper)).all(axis=1))
        to_centre = centre - source_points[candidates]
        edges = source_edges[candidates]
        cross = edges[..., 0] * to_centre[..., 1] - edges[..., 1] * to_centre[..., 0]
        source_faces = candidates[(cross >= -1e-8).all(axis=1)]
        if not source_faces.size:
            continue
        area = signed_area(coords)
        if area < 0:
            triangle = triangle[::-1]
            coords = coords[::-1]
        if abs(area) < 1e-8:
            continue
        key = tuple(sorted(triangle))
        if key in used:
            raise RuntimeError('Duplicate road surface triangle')
        used.add(key)
        for source in source_faces:
            covered[source] += abs(area)
        covered_area += abs(area)
        surfaces = {plan.surfaces[source] for source in source_faces}
        if ASPHALT not in surfaces:
            surfaces.discard(PAINT)
        if not surfaces:
            # A tapered bend can put a dash tip just outside the driving surface.
            continue
        surface = max(surfaces, key=lambda entry: entry.priority)
        tile = get_tile(surface.model, centre)
        tiles[tile].append((surface.material, [(*point, surface.height) for point in coords], None))
        materials[surface.material] += 1
        for a, b in zip(triangle, triangle[1:] + triangle[:1]):
            boundary[min(a, b), max(a, b)].append((a, b, surface))
    worst = max(abs(a - b) for a, b in zip(plan.areas, covered))
    if worst > .02:
        raise RuntimeError(f'Legacy footprint coverage test failed: worst triangle error {worst:.6f} m²')
    skirts = 0
    for edge in boundary.values():
        if len(edge) > 2:
            raise RuntimeError('Non-manifold paving top')
        a, b, surface = max(edge, key=lambda item: item[2].height)
        bottom = min(item[2].height for item in edge) if len(edge) == 2 else -.095
        if bottom >= surface.height or surface == PAINT:
            continue
        start, end = points[a], points[b]
        span = end - start
        if span.length < .0005:
            continue
        # Visible curb/edge faces follow terrain without changing the walkable collider.
        tile = get_tile(surface.model, (start + end) / 2)
        height = surface.height
        tiles[tile].append((surface.material, [(*start, height), (*start, bottom),
                                               (*end, bottom), (*end, height)], span.normalized()))
        skirts += 1
    print(f'Geometry: {sum(materials.values())} top triangles, {skirts} edge faces, {len(tiles)} tiles; '
          f'{covered_area:.2f} m² before dash-tip clipping, max input coverage error {worst:.6f} m²')
    print('Top faces by surface:', dict(sorted(materials.items())))
    if set(materials) != set(SURFACES):
        raise RuntimeError('A road material has no visible faces')
    return tiles


def build_tile(collection, name, polygons, materials):
    vertices, faces, slots, uv_per_face = [], [], [], []
    lookup = {}
    data = bpy.data.meshes.new(name)
    for material, coords, direction in polygons:
        tile_size = SURFACES[material].metres
        indices = []
        uvs = []
        for point in coords:
            if point not in lookup:
                lookup[point] = len(vertices)
                vertices.append(point)
            indices.append(lookup[point])
            x, y, z = point
            u, v = (x, y) if direction is None else (x * direction.x + y * direction.y, z)
            uvs.append((u / tile_size, v / tile_size))
        faces.append(indices)
        uv_per_face.append(uvs)
        slot = data.materials.find(material)
        if slot == -1:
            slot = len(data.materials)
            data.materials.append(materials[material])
        slots.append(slot)
    data.from_pydata(vertices, [], faces)
    data.update()
    if data.validate(verbose=True):
        raise RuntimeError(f'Invalid Blender mesh: {name}')
    layer = data.uv_layers.new(name='RoadUV')
    for face, slot, uvs in zip(data.polygons, slots, uv_per_face):
        if face.area <= 0:
            raise RuntimeError(f'Degenerate export face in {name}')
        face.material_index = slot
        for index, uv in zip(face.loop_indices, uvs):
            layer.uv[index].vector = uv
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    return obj


def editable_guides(scene, guides):
    collection = bpy.data.collections.new('Alignment guides')
    scene.collection.children.link(collection)
    collection.hide_render = True
    for name, points, loop in guides:
        curve = bpy.data.curves.new(name, 'CURVE')
        curve.dimensions = '3D'
        spline = curve.splines.new('POLY')
        spline.points.add(len(points) - 1)
        for control, point in zip(spline.points, points):
            control.co = (*point, .10, 1)
        spline.use_cyclic_u = loop
        obj = bpy.data.objects.new(name, curve)
        collection.objects.link(obj)
        obj.hide_set(True)


def render_previews(scene, shore):
    def flat(name, color, vertices, faces):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(vertices, [], faces)
        obj = bpy.data.objects.new(name, mesh)
        context.objects.link(obj)
        material = bpy.data.materials.new(name)
        material.diffuse_color = (*color, 1)
        material.use_nodes = True
        material.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*color, 1)
        obj.data.materials.append(material)

    context = bpy.data.collections.new('Preview backdrop')
    scene.collection.children.link(context)
    flat('Meadow', (.145, .18, .105), [(-750, -750, -.012), (750, -750, -.012),
                                     (750, 750, -.012), (-750, 750, -.012)], [(0, 1, 2, 3)])
    polygon = [Vector((*point, -.004)) for point in reversed(shore)]
    indices = {tuple(point): index for index, point in enumerate(polygon)}
    lake_faces = [tuple(point if isinstance(point, int) else indices[tuple(point)] for point in face) for face in tessellate_polygon([polygon])]
    flat('Liren Lake diagram', (.058, .164, .178), polygon, lake_faces)
    scene.world.use_nodes = True
    background = scene.world.node_tree.nodes['Background']
    background.inputs['Color'].default_value = (.55, .66, .8, 1)
    background.inputs['Strength'].default_value = .52
    sun_data = bpy.data.lights.new('Afternoon sun', 'SUN')
    sun_data.energy = 2.1
    sun_data.color = (1, .88, .75)
    sun_data.angle = math.radians(8)
    sun = bpy.data.objects.new(sun_data.name, sun_data)
    context.objects.link(sun)
    sun.rotation_euler = (.60, -.88, -.12)
    camera = bpy.data.objects.new('Surface study', bpy.data.cameras.new('Surface study'))
    context.objects.link(camera)
    scene.camera = camera
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 20
    scene.cycles.use_denoising = True
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.view_settings.view_transform = 'AgX'
    PREVIEWS.mkdir(exist_ok=True)
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = 1320
    camera.data.clip_end = 3000
    camera.location = (-50, 108, 1300)
    camera.rotation_euler = (0, 0, 0)
    scene.render.resolution_x, scene.render.resolution_y = 1400, 1320
    scene.render.filepath = str(PREVIEWS / 'Campus_Road_Plan.png')
    bpy.ops.render.render(write_still=True)
    camera.data.type = 'PERSP'
    camera.data.lens = 35
    camera.location = (185.7, 10.7, 2.85)
    camera.rotation_euler = (Vector((192, 5, .03)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.resolution_x, scene.render.resolution_y = 1350, 840
    scene.render.filepath = str(PREVIEWS / 'Campus_Road_Detail.png')
    bpy.ops.render.render(write_still=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--verify', action='store_true', help='Compare regenerated Unity outputs without writing to the project.')
    mode.add_argument('--preview', action='store_true', help='Build and render the two presentation views.')
    args = parser.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.name = 'Feicui Campus | Outdoor paving'
    materials = create_materials()
    plan, shore = read_plan()
    tiles = tessellate(plan)
    collections = {name: bpy.data.collections.new(name) for name in (NETWORK, LAKESIDE)}
    models = defaultdict(list)
    for collection in collections.values():
        scene.collection.children.link(collection)
    for (model, x, y), polygons in sorted(tiles.items()):
        label = f'{model}_{x + 20:02d}_{y + 20:02d}'
        models[model].append(build_tile(collections[model], label, polygons, materials))
    with TemporaryDirectory(prefix='feicui-roads-') as temporary:
        staging = Path(temporary)
        for name, objects in sorted(models.items()):
            export_fbx(staging / (name + '.fbx'), objects)
        write_assets(staging, models)
        if args.verify:
            for path in sorted(staging.iterdir()):
                target = UNITY.parent / path.name if path.name == 'Roads.meta' else UNITY / path.name
                if path.read_bytes() != target.read_bytes():
                    raise RuntimeError(f'Stale road output: {target}')
            print('Verified reproducible Unity assets and import settings.')
            return
        UNITY.mkdir(exist_ok=True)
        # Publish stable GUIDs and material remaps ahead of the asset data.
        for path in sorted(staging.iterdir(), key=lambda path: (path.suffix != '.meta', path.name)):
            target = UNITY.parent / path.name if path.name == 'Roads.meta' else UNITY / path.name
            write_if_changed(target, path.read_bytes())
    pack_textures(materials, UNITY)
    editable_guides(scene, plan.guides)
    if scene.world is None:
        scene.world = bpy.data.worlds.new('Road study world')
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                area.spaces.active.clip_end = 5000
                region = area.spaces.active.region_3d
                region.view_location = (-60, 112, 0)
                region.view_distance = 1470
                region.view_perspective = 'ORTHO'
                region.view_rotation = Quaternion((1, 0, 0, 0))
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / 'Feicui_Road_Surfaces.blend'), compress=True)
    if args.preview:
        render_previews(scene, shore)


if __name__ == '__main__':
    main()
