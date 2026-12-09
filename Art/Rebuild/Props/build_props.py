"""Build the Feicui Campus furnishing library from metres in Unity game coordinates."""

import argparse
import math
import struct
import sys
import uuid
import zlib
from collections import defaultdict
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon


ROOT = Path(__file__).resolve().parents[3]
ART = Path(__file__).resolve().parent
RESOURCES = ROOT / "FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Props"
PREVIEWS = ROOT / "Previews/Rebuild/Props"
TILE = 128
WIDTH, HEIGHT = 1024, 512

# These are sRGB paint samples. The atlas also stores each finish's physical response.
FINISHES = {
    "bronze": ("827565", .62, .53, "brushed"),
    "cedar": ("925D3A", .0, .49, "wood"),
    "cedarLight": ("A6734B", .0, .48, "wood"),
    "cedarDark": ("744B35", .0, .45, "wood"),
    "basalt": ("99978F", .0, .25, "stone"),
    "edge": ("AFAEA4", .0, .33, "stone"),
    "silver": ("B1B7B4", .63, .50, "brushed"),
    "charcoal": ("344249", .26, .42, "paint"),
    "seagrass": ("295D53", .24, .52, "paint"),
    "jade": ("358071", .12, .53, "paint"),
    "blueSlate": ("426871", .18, .44, "paint"),
    "occluded": ("222C2B", .0, .18, "paint"),
    "porcelain": ("E3DECA", .0, .39, "paint"),
    "oranges": ("CC6544", .14, .57, "paint"),
    "ochre": ("BA9C54", .10, .54, "paint"),
    "steel": ("68797F", .58, .58, "brushed"),
    "iron": ("3D4546", .38, .30, "cast"),
    "ironEdges": ("687172", .46, .51, "cast"),
    "rubber": ("282B2B", .0, .20, "cast"),
    "rubberEdge": ("494844", .0, .23, "cast"),
    "enamel": ("243F43", .08, .41, "paint"),
    "globe": ("E7C48D", .0, .48, "opal"),
    "optic": ("DFDDC7", .0, .59, "opal"),
    "glass": ("64878A", .12, .73, "glass"),
    "glassStripe": ("8DACAA", .04, .54, "paint"),
    "rope": ("DFDBC7", .0, .27, "paint"),
    "retroRed": ("982F26", .10, .76, "opal"),
    "creamPaint": ("D1D8D5", .18, .62, "paint"),
    "black": ("1D282C", .24, .35, "paint"),
    "redEarth": ("AB5B47", .22, .48, "paint"),
}
SLOTS = {finish: i for i, finish in enumerate(FINISHES)}


def srgb(hex_color):
    return tuple(int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4))


def png(path, pixels):
    """Write a lossless PNG. The atlas is built with Y increasing from the bottom."""
    pixels = np.ascontiguousarray(pixels[::-1])
    height, width, channels = pixels.shape

    def chunk(tag, data):
        return (struct.pack(">I", len(data)) + tag + data
                + struct.pack(">I", zlib.crc32(tag + data)))

    rows = b"".join(b"\x00" + row.tobytes() for row in pixels)
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(
        ">IIBBBBB", width, height, 8, 2 if channels == 3 else 6, 0, 0, 0))
        + chunk(b"IDAT", zlib.compress(rows, 8)) + chunk(b"IEND", b""))


def make_atlas():
    rng = np.random.default_rng(192045)
    base = np.zeros((HEIGHT, WIDTH, 3), dtype=np.uint8)
    normal = np.full((HEIGHT, WIDTH, 3), (128, 128, 255), dtype=np.uint8)
    mask = np.zeros((HEIGHT, WIDTH, 4), dtype=np.uint8)
    emission = np.zeros_like(base)
    y, x = np.mgrid[0:TILE, 0:TILE] / TILE
    for tone, (hex_color, metallic, smoothness, style) in FINISHES.items():
        slot = SLOTS[tone]
        left, bottom = TILE * (slot % 8), TILE * (slot // 8)
        tile = np.s_[bottom:bottom + TILE, left:left + TILE]
        micro = rng.normal(0, 1, (TILE, TILE))
        broad = np.cos((x * 2.3 + .12 * np.sin(y * 12)) * math.tau) * np.cos(y * 19)
        structure, rough = .024 * micro + .012 * broad, .065 * micro
        height = .16 * micro
        if style == "wood":
            # Long contours, narrow pores, and two stretched knots per sample.
            wave = y + .027 * np.sin(x * 10.8 + y * 7.5) + .014 * np.cos(x * 30 + y * 17)
            for kx, ky in [(.26, .63), (.79, .25)]:
                oval = ((x - kx) / .135) ** 2 + ((y - ky) / .12) ** 2
                wave += .042 * np.exp(-oval) * np.cos(oval * 3.6)
            grain = np.sin(wave * 111) * .5 + np.sin(wave * 265) * .25
            pores = (np.cos(wave * 395) * .5 + .5) ** 12
            structure = .18 * grain - .12 * pores + .018 * micro + .032 * broad
            height = .60 * grain - .37 * pores + .10 * micro
        elif style in ("stone", "cast"):
            aggregate = np.maximum(0, .6 * micro + .7 * broad)
            fleck = np.maximum(0, -micro - 1.35)
            structure = (.14 if style == "stone" else .072) * aggregate - .105 * fleck + .025 * broad
            height = .21 * aggregate - .26 * fleck
        elif style == "brushed":
            thin = np.sin(y * 152.0 + .33 * broad) + .45 * micro
            structure = .043 * thin + .02 * broad
            height = .12 * thin
        elif style in ("opal", "glass"):
            structure = .027 * broad + .006 * micro
            height = .018 * micro
        dy, dx = np.gradient(height)
        n = np.stack((-dx, -dy, np.ones_like(dx)), axis=-1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        base[tile] = np.clip(np.array(srgb(hex_color)) * (1 + structure[:, :, None]) * 255, 0, 255).astype(np.uint8)
        normal[tile] = np.clip((n * .5 + .5) * 255, 0, 255).astype(np.uint8)
        channels = (np.full_like(x, metallic), np.zeros_like(x), np.zeros_like(x),
                    np.clip(smoothness + rough * .1, 0, 1))
        mask[tile] = (np.stack(channels, axis=-1) * 255).astype(np.uint8)
        if tone == "globe":
            emission[tile] = (175, 127, 73)
        if tone == "optic":
            emission[tile] = (129, 115, 83)

    paths = {"Albedo": base, "Normal": normal, "MetalSmooth": mask, "Emission": emission}
    for channel, pixels in paths.items():
        png(RESOURCES / f"Props_{channel}.png", pixels)
    return tuple(paths)


def bl(p):
    # Blender's FBX Bake Space Transform + Unity Bake Axis Conversion give Unity X,Z,Y.
    return Vector((p[0], p[2], p[1]))


def rounded(width, depth, radius, arcs=2):
    radius = min(radius, width * .49, depth * .49)
    if radius <= 0:
        return [(sx * width / 2, sz * depth / 2) for sx, sz in
                [(1, 1), (-1, 1), (-1, -1), (1, -1)]]
    result = []
    for i, (sx, sz) in enumerate([(1, 1), (-1, 1), (-1, -1), (1, -1)]):
        for j in range(arcs + 1):
            theta = (i + j / arcs) * math.pi * .5
            result.append((sx * (width * .5 - radius) + radius * math.cos(theta),
                           sz * (depth * .5 - radius) + radius * math.sin(theta)))
    return result


def loop_faces(count, levels, cap=True):
    faces = [(r * count + i, r * count + (i + 1) % count, (r + 1) * count + (i + 1) % count,
              (r + 1) * count + i) for r in range(levels - 1) for i in range(count)]
    if cap:
        faces.extend([tuple(range(count - 1, -1, -1)), tuple(range((levels - 1) * count, levels * count))])
    return faces


class Prop:
    def __init__(self, name):
        self.name = name
        self.groups = defaultdict(list)
        self.group = "Assembly"
        self.turn = 0
        self.offset = Vector((0, 0, 0))

    def part(self, name):
        self.group = name

    def set_instance(self, origin=(0, 0, 0), yaw=0):
        self.offset = Vector(origin)
        self.turn = math.radians(yaw)

    def surface(self, points, faces, skin, smooth=None, uv_axes=None):
        ox, oy, oz = self.offset
        co, si = math.cos(self.turn), math.sin(self.turn)
        verts = [bl((x * co + z * si + ox, y + oy, -x * si + z * co + oz)) for x, y, z in points]
        self.groups[self.group].append((points, verts, faces, skin, smooth or set(), uv_axes))

    def box(self, p, size, skin, edge=0, radius=0, arc=2, yaw=0, pitch=0):
        # A box with real edge breaks and (optionally) rounded plan corners.
        w, h, d = size
        bevel = min(edge, w * .24, h * .24, d * .24)
        loops = [(-h / 2, bevel), (h / 2, bevel)] if not bevel else [
            (-h / 2, bevel), (-h / 2 + bevel, 0), (h / 2 - bevel, 0), (h / 2, bevel)]
        verts = []
        sy, cy = math.sin(yaw), math.cos(yaw)
        sp, cp = math.sin(pitch), math.cos(pitch)
        for height, inset in loops:
            ring = rounded(w - 2 * inset, d - 2 * inset, max(.0002, radius - inset) if radius else 0, arc)
            for x, z in ring:
                ry, rz = height * cp - z * sp, height * sp + z * cp
                verts.append((p[0] + x * cy + rz * sy, p[1] + ry, p[2] - x * sy + rz * cy))
        self.surface(verts, loop_faces(len(ring), len(loops)), skin,
                     uv_axes=(0, None) if skin.startswith("cedar") else None)

    def lathe(self, p, rings, skin, n=14, axis="Y", cap=True):
        result = []
        for q, r in rings:
            for i in range(n):
                a = i * math.tau / n
                u, v = r * math.cos(a), r * math.sin(a)
                local = (u, q, v) if axis == "Y" else ((q, u, v) if axis == "X" else (u, v, q))
                result.append(tuple(k + t for k, t in zip(p, local)))
        self.surface(result, loop_faces(n, len(rings), cap), skin,
                     smooth=set(range(n * (len(rings) - 1))))

    def tube(self, coords, radii, skin, sides=8, caps=True, closed=False):
        path = list(map(Vector, coords))
        if isinstance(radii, (int, float)):
            radii = [radii] * len(path)
        verts = []
        for i, (p, radius) in enumerate(zip(path, radii)):
            before, after = ((path[i - 1], path[(i + 1) % len(path)]) if closed
                             else (path[max(0, i - 1)], path[min(i + 1, len(path) - 1)]))
            tangent = (after - before).normalized()
            guide = Vector((1, 0, 0)) if abs(tangent.x) < .94 else Vector((0, 0, 1))
            u = (guide - tangent * guide.dot(tangent)).normalized()
            v = tangent.cross(u).normalized()
            for j in range(sides):
                a = j * math.tau / sides
                verts.append(p + radius * (u * math.cos(a) + v * math.sin(a)))
        faces = loop_faces(sides, len(path), caps and not closed)
        if closed:
            last = (len(path) - 1) * sides
            faces.extend((last + j, last + (j + 1) % sides, (j + 1) % sides, j) for j in range(sides))
        self.surface(verts, faces, skin, smooth=set(range(sides * (len(path) if closed else len(path) - 1))))

    def torus(self, p, major, radial, thickness, skin, axis="Y", sides=24, section=6):
        verts = []
        for i in range(sides):
            angle = math.tau * i / sides
            for j in range(section):
                phi = math.tau * j / section
                r = major + radial * math.cos(phi)
                q, u, v = thickness * math.sin(phi), r * math.cos(angle), r * math.sin(angle)
                local = (u, q, v) if axis == "Y" else ((q, u, v) if axis == "X" else (u, v, q))
                verts.append(tuple(k + t for k, t in zip(p, local)))
        faces = [tuple(((i + di) % sides) * section + (j + dj) % section for di, dj in
                       [(0, 0), (1, 0), (1, 1), (0, 1)]) for i in range(sides) for j in range(section)]
        self.surface(verts, faces, skin, smooth=set(range(len(faces))))

    def vertical_badge(self, points, z, skin, depth=.0015):
        # Front-facing emblem. The sides keep it closed and allow normals to be recalculated.
        n = len(points)
        verts = [(x, y, z + dz) for dz in (-depth, 0) for x, y in points]
        triangles = tessellate_polygon([[Vector((x, y, 0)) for x, y in points]])
        # Blender 5.3 returns indices into the outline for the concave caps.
        faces = loop_faces(n, 2, cap=False)
        for tri in triangles:
            faces.append(tuple(reversed(tri)))
            faces.append(tuple(n + i for i in tri))
        self.surface(verts, faces, skin)

    def mesh(self, assemblies, name, material):
        vertices, faces, uv_per_face, smooth_faces = [], [], [], []
        for points, verts, part_faces, skin, smooth, uv_axes in assemblies:
            start = len(vertices)
            vertices.extend(verts)
            low = [min(p[a] for p in points) for a in range(3)]
            span = [max(max(p[a] for p in points) - low[a], .0001) for a in range(3)]
            tile_left, tile_bottom = SLOTS[skin] % 8 * TILE + 9, SLOTS[skin] // 8 * TILE + 9
            usable = TILE - 18
            for i, f in enumerate(part_faces):
                faces.append([start + j for j in f])
                smooth_faces.append(i in smooth)
                a, b, c = (Vector(points[j]) for j in f[:3])
                normal = (b - a).cross(c - a)
                dominant = max(range(3), key=lambda axis: abs(normal[axis]))
                u, v = [(2, 1), (0, 2), (0, 1)][dominant]
                if uv_axes and u != 0 and v == 0:
                    u, v = v, u
                uv_per_face.append([((tile_left + usable * (points[j][u] - low[u]) / span[u]) / WIDTH,
                                     (tile_bottom + usable * (points[j][v] - low[v]) / span[v]) / HEIGHT) for j in f])
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(vertices, [], faces)
        mesh.materials.append(material)
        uv_layer = mesh.uv_layers.new(name="FurnishingAtlas")
        for poly, uvs, smooth in zip(mesh.polygons, uv_per_face, smooth_faces):
            poly.use_smooth = smooth
            for loop, uv in zip(poly.loop_indices, uvs):
                uv_layer.data[loop].uv = uv
        editing = bmesh.new()
        editing.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(editing, faces=list(editing.faces))
        editing.to_mesh(mesh)
        editing.free()
        mesh.update()
        return mesh


def bench(p):
    p.part("Cast-metal frames and granite feet")
    for side in (-1, 1):
        x = side * .79
        p.box((x, .064, .003), (.222, .128, .552), "basalt", .017, .048)
        p.box((x, .143, .012), (.17, .038, .469), "charcoal", .007, .036)
        for z in (-.17, .185):
            p.lathe((x, 0, z), [(.162, .025), (.170, .025), (.175, .019)], "bronze", 6)
        p.tube([(x, .153, -.17), (x, .24, -.16), (x, .385, -.202), (x, .427, -.178),
                (x, .441, -.115), (x, .441, .144), (x, .389, .189), (x, .27, .178),
                (x, .16, .162)], [.048, .048, .047, .042, .035, .035, .045, .048, .048], "charcoal", 10)
        p.tube([(x, .387, .13), (x, .47, .176), (x, .55, .208), (x, .75, .254),
                (x, .876, .282), (x, .917, .278)], [.043, .040, .034, .031, .03, .024], "charcoal", 10)
        p.tube([(x, .446, -.217), (x, .527, -.246), (x, .618, -.225), (x, .648, -.173),
                (x, .656, .04), (x, .634, .129), (x, .592, .19)], .026, "charcoal", 9)
        p.box((x, .666, -.09), (.077, .027, .219), "cedarDark", .004, .024)
    p.box((0, .375, .122), (1.59, .076, .055), "charcoal", .008)
    p.part("Routed cedar slats")
    for index, z in enumerate([-.278, -.165, -.052, .061, .174]):
        skin = ["cedar", "cedarLight", "cedar", "cedarDark", "cedar"][index]
        pitch = -.08 if index == 0 else 0
        p.box((0, .463 + (.018 if index == 0 else 0), z), (2.13, .054, .098), skin, .009, .024, pitch=pitch)
        for x in (-.79, .79):
            p.lathe((x, .49 if index else .509, z), [(0, .009), (.0024, .009)], "bronze", 6)
    for index in range(3):
        y, z = .650 + .117 * index, .188 + .028 * index
        p.box((0, y, z), (2.10, .099, .062), ["cedarDark", "cedar", "cedarLight"][index], .008, .019, pitch=.233)
        for x in (-.79, .79):
            p.lathe((x, y, z - .033), [(-.001, .010), (.002, .010)], "bronze", 6, axis="Z")
    p.box((.62, .475, -.327), (.145, .020, .005), "bronze", .001, .007)


def street_lamp(p):
    p.part("Anchors, plinth, galvanized column")
    p.box((0, .06, 0), (.38, .12, .38), "basalt", .014, .037)
    p.box((0, .131, 0), (.315, .028, .315), "silver", .006, .025)
    for x in (-.108, .108):
        for z in (-.108, .108):
            p.lathe((x, .149, z), [(0, .027), (.004, .027), (.005, .020), (.017, .020), (.020, .016)], "steel", 6)
    p.lathe((0, 0, 0), [(.198, .113), (.212, .113), (.22, .111)], "steel", 16)
    p.box((0, .57, -.096), (.118, .238, .033), "silver", .006, .024)
    p.box((0, .57, -.115), (.080, .194, .009), "steel", .002, .017)
    for y in (.498, .642):
        p.lathe((0, y, -.120), [(-.002, .009), (.002, .009)], "bronze", 6, axis="Z")
    p.part("Swept arm and elliptical LED head")
    arm = [(0, y, 0) for y in (.144, .178, .21, .61, .73, 1.98, 3.55)]
    arm += [(0, 3.81, .005), (0, 4.03, .035), (0, 4.17, .094), (0, 4.28, .19),
            (0, 4.362, .32), (0, 4.423, .495), (0, 4.46, .69), (0, 4.472, .91)]
    radii = [.119, .12, .109, .103, .09, .074, .062, .059, .056, .053, .050, .047, .043, .040, .035]
    p.tube(arm, radii, "silver", 16)
    p.tube([(0, 4.459, .676), (0, 4.468, .768), (0, 4.468, .84)], [.045, .049, .062], "steel", 12)
    p.box((0, 4.455, 1.071), (.334, .113, .638), "charcoal", .025, .114, arc=4, pitch=-.06)
    p.box((0, 4.511, 1.079), (.276, .053, .51), "blueSlate", .012, .102, arc=4, pitch=-.06)
    p.box((0, 4.397, 1.085), (.245, .029, .485), "steel", .006, .087, arc=4, pitch=-.06)
    p.box((0, 4.379, 1.085), (.210, .014, .427), "optic", .003, .078, arc=4, pitch=-.06)
    for z in (1.018, 1.076, 1.134, 1.190):
        p.box((0, 4.37 - .06 * (z - 1.085), z), (.142, .0025, .004), "porcelain", .0005, .001)


def bridge_lantern(p):
    p.part("Silver mast")
    p.lathe((0, 0, 0), [(0, .095), (.039, .095), (.055, .066), (.21, .055), (2.12, .041)], "creamPaint", 12)
    p.lathe((0, 0, 0), [(2.045, .042), (2.15, .06), (2.21, .094), (2.24, .145), (2.266, .148)], "black", 16)
    p.part("Warm globe, four woven braces, and crown")
    p.lathe((0, 0, 0), [(2.246, .072), (2.265, .125), (2.305, .152), (2.39, .166),
                         (2.472, .167), (2.526, .154), (2.556, .112), (2.572, .055)], "globe", 20)
    for i in range(4):
        a = (i + .5) * math.pi / 2
        p.tube([(r * math.cos(a), y, r * math.sin(a)) for r, y in
                [(.125, 2.206), (.155, 2.294), (.188, 2.432), (.188, 2.521), (.168, 2.579)]], .015, "black", 7)
    p.lathe((0, 0, 0), [(2.547, .160), (2.568, .195), (2.594, .208), (2.62, .204),
                         (2.64, .170), (2.665, .064), (2.671, .029)], "black", 20)
    p.lathe((0, 0, 0), [(2.648, .048), (2.674, .041), (2.683, .028)], "bronze", 10)


def waste_pair(p):
    for x, skin, accent in ((-.264, "seagrass", "jade"), (.264, "charcoal", "blueSlate")):
        p.set_instance((x, 0, 0))
        p.part("Recycling module" if x < 0 else "General litter module")
        p.box((0, .038, 0), (.474, .076, .395), "black", .010, .044)
        p.box((0, .351, 0), (.474, .564, .419), skin, .015, .042)
        p.box((0, .369, -.210), (.395, .484, .033), "occluded", .004, .029)
        p.box((0, .367, -.222), (.374, .460, .028), skin, .006, .027)
        p.box((0, .541, -.238), (.365, .056, .005), accent, .001, .012)
        for bolt_x in (-.153, .153):
            p.lathe((bolt_x, .541, -.241), [(-.002, .008), (.001, .008)], "silver", 7, axis="Z")
        p.box((0, .634, -.012), (.460, .033, .362), "occluded", .006, .036)
        p.box((0, .666, -.177), (.457, .037, .085), "silver", .007, .020, pitch=-.04)
        p.box((0, .797, .162), (.47, .292, .103), skin, .011, .035)
        for rail_x in (-.204, .204):
            p.box((rail_x, .795, -.020), (.064, .310, .370), skin, .009, .020)
            p.box((rail_x, .814, -.206), (.052, .282, .024), accent, .003, .014)
        p.box((0, .762, .095), (.368, .165, .015), "occluded", .004, .019, pitch=-.17)
        p.box((0, .936, -.019), (.496, .108, .455), skin, .020, .049, arc=3, pitch=.07)
        p.box((0, .986, -.015), (.457, .037, .418), accent, .008, .043, arc=3, pitch=.07)
        p.box((0, .905, -.222), (.401, .030, .047), "silver", .006, .019, pitch=.07)
        for hinge_x in (-.132, .132):
            p.lathe((hinge_x, .904, .186), [(-.035, .022), (.035, .022)], "steel", 8, axis="X")
        p.lathe((.127, .46, -.239), [(-.002, .012), (.003, .012)], "silver", 8, axis="Z")
        p.box((.127, .46, -.242), (.010, .003, .002), "occluded")
        if x < 0:
            for index in range(3):
                a = index * math.tau / 3
                arrow = [(-.030, .037), (-.034, .066), (.011, .070), (.011, .084),
                         (.046, .053), (.011, .025), (.012, .041)]
                pts = [(u * math.cos(a) - v * math.sin(a), .363 + u * math.sin(a) + v * math.cos(a))
                       for u, v in arrow]
                p.vertical_badge(pts, -.239, "porcelain")
        else:
            p.vertical_badge([(-.051, .407), (-.041, .318), (.041, .318), (.051, .407)], -.239, "porcelain")
            p.box((0, .425, -.240), (.116, .016, .003), "porcelain", .001, .005)
            p.box((0, .437, -.240), (.056, .012, .003), "porcelain", .001, .004)
            for line in (-.019, .019):
                p.box((line, .361, -.243), (.006, .056, .0025), "charcoal", .00035, .001)
    p.set_instance()


def drain(p):
    p.part("Recessed cast-steel grate")
    p.box((0, -.018, 0), (.579, .021, .271), "occluded", .002, .012)
    for z in (-.117, .117):
        p.box((0, -.004, z), (.575, .025, .037), "iron", .004, .010)
    for x in (-.267, .267):
        p.box((x, -.003, 0), (.042, .026, .218), "iron", .004)
    for i in range(-5, 6):
        p.box((i * .045, -.001, 0), (.019, .022, .21), "ironEdges", .004, pitch=-.033)
    p.box((0, -.0002, 0), (.523, .019, .015), "iron", .0025)
    for x in (-.267, .267):
        for z in (-.084, .084):
            p.lathe((x, .010, z), [(0, .010), (.002, .008)], "ironEdges", 6)


def cover(p):
    p.part("Cast utility lid with recessed seating ring")
    p.lathe((0, 0, 0), [(-.024, .316), (-.020, .325), (-.008, .325), (-.003, .319)], "iron", 24)
    p.lathe((0, 0, 0), [(-.010, .300), (.001, .300), (.006, .292)], "ironEdges", 24)
    p.lathe((0, 0, 0), [(.004, .280), (.009, .273)], "iron", 24)
    p.torus((0, .0097, 0), .234, .005, .002, "ironEdges", sides=24, section=4)
    p.torus((0, .0097, 0), .103, .005, .002, "ironEdges", sides=20, section=4)
    for ix in range(-4, 5):
        for iz in range(-4, 5):
            x = ix * .046 + (.023 if iz % 2 else 0)
            z = iz * .045
            length = math.hypot(x, z)
            if not .115 < length < .220:
                continue
            p.box((x, .0105, z), (.026, .0055, .012), "ironEdges",
                  yaw=math.radians(45 if (ix + iz) % 2 == 0 else -45))
    for x in (-.141, .141):
        p.box((x, .013, 0), (.027, .005, .051), "occluded", .001, .007)
    # Raised water-service mark in the protected center.
    for x in (-.065, .065):
        for z, angle in [(-.025, .53), (.025, -.53)]:
            p.box((x * .66, .013, z), (.067, .005, .010), "ironEdges", .001, yaw=angle * (1 if x > 0 else -1))
    p.box((0, .013, 0), (.012, .005, .126), "ironEdges", .001)


def wayfind(p):
    p.part("Granite plinth and enamel post")
    p.box((0, .101, 0), (.32, .202, .32), "basalt", .018, .042)
    p.box((0, 1.116, 0), (.104, 2.229, .104), "steel", .008, .019)
    p.box((0, 2.211, 0), (.119, .063, .119), "charcoal", .007, .024)
    p.box((0, 2.242, 0), (.100, .014, .100), "bronze", .003, .019)
    p.part("Double-faced wayfinding board")
    p.box((0, 1.720, 0), (2.68, .61, .108), "enamel", .009, .045, arc=3)
    for z in (-.055, .055):
        p.box((0, 1.72, z), (2.59, .542, .010), "seagrass", .002, .031)
        p.box((0, 1.968, z * 1.12), (2.48, .009, .007), "bronze", .001, .002)
        p.box((0, 1.469, z * 1.12), (2.48, .009, .007), "bronze", .001, .002)
        for x in (-1.266, 1.266):
            for y in (1.512, 1.928):
                p.lathe((x, y, z * 1.12), [(-.004, .009), (.004, .009)], "bronze", 8, axis="Z")
    for x in (-.31, .31):
        p.box((x, 1.502, .061), (.214, .068, .046), "charcoal", .004, .011)


def shuttle(p):
    p.part("Welded posts, anchor plates and fascia")
    for x in (-.95, .95):
        for z in (-2.78, 2.78):
            p.box((x, .022, z), (.23, .042, .23), "silver", .004, .020)
            p.box((x, 1.32, z), (.098, 2.64, .098), "charcoal", .008, .018)
            p.box((x, .22, z), (.119, .37, .119), "steel", .005, .024)
            for dx in (-.075, .075):
                for dz in (-.075, .075):
                    p.lathe((x + dx, .045, z + dz), [(0, .017), (.007, .016)], "steel", 6)
    p.box((0, 2.638, 0), (2.455, .151, 6.18), "charcoal", .021, .113, arc=4)
    p.box((0, 2.730, 0), (2.34, .091, 6.13), "creamPaint", .016, .105, arc=4)
    for x in (-.81, -.49, -.17, .17, .49, .81):
        p.box((x, 2.781, 0), (.013, .019, 5.97), "silver", .003, .006)
    for x in (-.98, .98):
        p.box((x, 2.55, 0), (.113, .037, 5.97), "steel", .007, .013)
    p.box((0, 2.541, .1), (.063, .035, 4.87), "silver", .006, .02)
    p.box((0, 2.52, .1), (.049, .013, 4.71), "optic", .003, .019)
    p.box((0, 2.38, -2.984), (2.36, .36, .105), "enamel", .006, .037, arc=3)
    p.box((0, 2.52, -3.038), (2.21, .010, .006), "bronze", .001, .003)
    p.box((0, 2.23, -3.038), (2.21, .010, .006), "bronze", .001, .003)
    p.part("Inset shelter screen and cedar service bench")
    for y in (.139, 1.867, 2.394):
        p.box((.946, y, 0), (.081, .062, 5.52), "charcoal", .006, .018)
    for z in (-1.37, 0, 1.37):
        p.box((.947, 1.26, z), (.073, 2.21, .066), "charcoal", .006, .016)
    for z in (-2.067, -.683, .683, 2.067):
        p.box((.957, 1.006, z), (.024, 1.669, 1.318), "glass", .003, .018)
        p.box((.957, 2.137, z), (.024, .471, 1.318), "glass", .003, .018)
        for y in (.88, .976, 1.625):
            p.box((.941, y, z), (.006, .034 if y < 1 else .020, 1.315), "glassStripe", .001)
    for z in (-1.83, -.37, 1.19):
        p.box((.603, .245, z), (.156, .49, .085), "charcoal", .008, .025)
        p.box((.63, .433, z), (.57, .078, .067), "charcoal", .006, .025)
    for x in (.353, .493, .633, .773):
        p.box((x, .488, -.27), (.114, .058, 3.62), "cedar", .009, .019)


def bicycle_rack(p):
    p.part("Galvanized inverted-U hoop and anchor bases")
    for x in (-.146, .146):
        p.box((x, .012, 0), (.104, .024, .116), "steel", .004, .017)
        for z in (-.033, .033):
            p.lathe((x, .022, z), [(0, .014), (.008, .013)], "silver", 6)
    p.tube([(-.146, .026, 0), (-.146, .554, 0), (-.126, .626, 0), (-.073, .67, 0),
            (0, .688, 0), (.073, .67, 0), (.126, .626, 0), (.146, .554, 0), (.146, .026, 0)],
           .027, "silver", 10)
    p.tube([(-.146, .315, 0), (.146, .315, 0)], .019, "silver", 8)
    p.box((0, .318, -.020), (.137, .044, .009), "ochre", .002, .012)


def bicycle(p, color):
    p.part("Double-wall rims, spokes, mudguards and road tires")
    for z in (-.546, .546):
        hub = (0, .329, z)
        p.torus(hub, .299, .028, .023, "rubber", axis="X", sides=32, section=8)
        p.torus(hub, .271, .013, .014, "steel", axis="X", sides=28, section=6)
        for rim in (-.022, .022):
            p.torus((rim, .329, z), .288, .003, .0025, "rubberEdge", axis="X", sides=28, section=4)
        p.lathe(hub, [(-.069, .016), (-.045, .023), (.045, .023), (.069, .016)], "silver", 12, axis="X")
        for i in range(14):
            a = i * math.tau / 14
            o = .006 * (-1 if i % 2 else 1)
            p.tube([(-o * 3.5, .329 + .011 * math.sin(a + .81), z + .011 * math.cos(a + .81)),
                    (o, .329 + .267 * math.sin(a), z + .267 * math.cos(a))], .0018, "silver", 4)
        p.box((0, .33, z + (-.160 if z > 0 else .163)), (.007, .066, .022), "ochre", .001, .005)
        p.tube([(0, .329 + .342 * math.cos(a), z + .342 * math.sin(a)) for a in
                [(-1.37 + i * .259) if z < 0 else (-.99 + i * .210) for i in range(11)]],
               .022, "charcoal", 8)
        for s in (-1, 1):
            p.tube([(s * .047, .348, z), (s * .025, .627, z + (.137 if z > 0 else -.124))], .004, "steel", 5)
    p.part("Welded frame, drivetrain, saddle and handlebar")
    bb, seat, head_top, head_low = (0, .316, -.073), (0, .755, -.267), (0, .79, .360), (0, .633, .420)
    for a, b, radius in [(bb, seat, .026), (bb, head_low, .023), ((0, .609, -.209), head_top, .023),
                          (head_top, head_low, .032)]:
        p.tube([a, b], radius, color, 10)
    for s in (-1, 1):
        p.tube([seat, (s * .035, .577, -.391), (s * .051, .328, -.550)], [.017, .015, .014], color, 8)
        p.tube([bb, (s * .037, .315, -.188), (s * .051, .328, -.550)], [.020, .016, .013], color, 8)
        p.tube([head_low, (s * .028, .584, .446), (s * .046, .402, .491), (s * .056, .33, .546)],
               [.025, .021, .017, .014], color, 9)
    p.tube([head_low, (0, .666, .39), (0, .905, .305), (0, .944, .333)], [.022, .021, .016, .024], "silver", 9)
    p.tube([(-.241, .927, .240), (-.157, .941, .273), (-.092, .957, .320), (0, .937, .343),
            (.092, .957, .320), (.157, .941, .273), (.241, .927, .240)], .013, "silver", 8)
    for s in (-1, 1):
        p.tube([(s * .170, .941, .273), (s * .242, .927, .240)], .0215, "rubber", 9)
        p.tube([(s * .157, .948, .288), (s * .172, .949, .318), (s * .232, .936, .321)], .0065, "ironEdges", 6)
    p.tube([seat, (0, .830, -.284)], .017, "silver", 8)
    p.box((0, .838, -.267), (.169, .047, .216), "rubber", .008, .052, arc=3, pitch=-.049)
    p.box((0, .829, -.184), (.100, .034, .105), "rubber", .006, .033, arc=3)
    p.box((0, .802, -.374), (.062, .027, .033), "retroRed", .004, .009)
    p.box((0, .784, .403), (.092, .074, .090), "charcoal", .010, .028)
    p.box((0, .782, .452), (.070, .043, .022), "optic", .005, .018)
    p.lathe((.050, .316, -.073), [(-.025, .077), (.015, .078), (.025, .066)], "charcoal", 22, axis="X")
    p.lathe((.057, .329, -.546), [(-.008, .043), (.008, .043)], "iron", 14, axis="X")
    p.tube([(.054, .385, -.076), (.054, .367, -.545), (.054, .290, -.545), (.054, .245, -.074)], .004, "iron", 5)
    for s in (-1, 1):
        p.tube([bb, (s * .10, .316 + s * .101, -.073 + s * .03)], .010, "steel", 6)
        p.box((s * .139, .316 + s * .103, -.073 + s * .031), (.094, .024, .061), "rubber", .004, .010)
    p.tube([(-.052, .386, -.323), (-.143, .014, -.467)], .008, "steel", 6)
    p.box((0, .671, .400), (.033, .027, .006), "porcelain", .001, .003, pitch=.19)


def hoop(p):
    p.part("Structural frame, pad and anchors")
    p.box((0, .048, 0), (.64, .096, .58), "basalt", .015, .06)
    p.box((0, .099, 0), (.438, .049, .411), "silver", .008, .037)
    for x in (-.159, .159):
        for z in (-.146, .146):
            p.lathe((x, .128, z), [(0, .033), (.021, .027), (.024, .022)], "steel", 6)
    p.tube([(0, .102, 0), (0, 1.57, 0), (0, 2.475, -.082), (0, 3.26, -.82), (0, 3.40, -1.03)],
           [.107, .107, .101, .093, .085], "seagrass", 12)
    for s in (-1, 1):
        p.tube([(s * .081, 2.550, -.10), (s * .47, 3.405, -.958)], .029, "steel", 8)
    p.box((0, .713, .009), (.327, 1.19, .306), "blueSlate", .024, .065)
    for y in (.207, 1.204):
        p.box((0, y, .011), (.335, .066, .312), "seagrass", .005, .063)
    p.part("Chamfered backboard, orange rim and interlaced cord")
    p.box((0, 3.42, -1.052), (1.80, 1.05, .095), "steel", .012, .047)
    p.box((0, 3.42, -1.099), (1.742, .986, .046), "creamPaint", .005, .041)
    for x in (-.285, .285):
        p.box((x, 3.26, -1.124), (.034, .435, .007), "redEarth", .002)
    for y in (3.059, 3.46):
        p.box((0, y, -1.124), (.597, .034, .007), "redEarth", .002)
    p.box((0, 3.051, -1.134), (.226, .115, .030), "oranges", .006, .017)
    p.box((0, 3.049, -1.185), (.145, .058, .093), "oranges", .005, .014)
    for side in (-1, 1):
        p.tube([(side * .054, 3.005, -1.146), (side * .071, 3.034, -1.19)], .012, "oranges", 6)
    center = (0, 3.049, -1.365)
    p.torus(center, .229, .013, .013, "oranges", sides=28, section=8)
    rows = [(.228, 3.04, 0), (.207, 2.953, .18), (.183, 2.853, .39),
            (.152, 2.747, .59), (.126, 2.643, .80)]
    for strand in range(12):
        angle = strand * math.tau / 12
        for winding in (-1, 1):
            path = [(radius * math.cos(angle + winding * twist), height,
                     center[2] + radius * math.sin(angle + winding * twist)) for radius, height, twist in rows]
            p.tube(path, .0031, "rope", 4, caps=False)
    p.torus((0, 2.643, center[2]), .125, .004, .004, "rope", sides=24, section=4)


MODELS = {
    "Bench": bench,
    "StreetLamp": street_lamp,
    "BridgeLantern": bridge_lantern,
    "WastePair": waste_pair,
    "Drain": drain,
    "Manhole": cover,
    "Wayfinding": wayfind,
    "ShuttleShelter": shuttle,
    "BikeRack": bicycle_rack,
    "BicycleJade": lambda p: bicycle(p, "jade"),
    "BicycleRust": lambda p: bicycle(p, "oranges"),
    "BicycleSlate": lambda p: bicycle(p, "blueSlate"),
    "BicycleOchre": lambda p: bicycle(p, "ochre"),
    "BasketballHoop": hoop,
}


def textfile(path, value):
    path.write_text(value.strip() + "\n", encoding="utf-8", newline="\n")


def guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, "feicui-campus.local/rebuild/props/" + name).hex


def write_meta(file, asset_importer):
    lines = f"fileFormatVersion: 2\nguid: {guid(file.name)}\n" + asset_importer
    textfile(file.with_name(file.name + ".meta"), lines)


def asset_metadata(channels):
    write_meta(RESOURCES, "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}")
    for channel in channels:
        file = RESOURCES / f"Props_{channel}.png"
        # Color, normal, and linear metallic/smoothness require different importer settings.
        is_color = channel in ("Albedo", "Emission")
        is_normal = channel == "Normal"
        write_meta(file, f"""TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {int(is_color)}
  bumpmap:
    convertToNormalMap: 0
  isReadable: 0
  streamingMipmaps: 0
  textureType: {int(is_normal)}
  textureShape: 1
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 4
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  alphaUsage: {int(channel == "MetalSmooth")}
  alphaIsTransparency: 0
  maxTextureSize: 1024
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 60
    overridden: 0
""")
    textures = {"_BaseMap": "Albedo", "_MainTex": "Albedo", "_BumpMap": "Normal",
                "_MetallicGlossMap": "MetalSmooth", "_EmissionMap": "Emission"}
    bindings = "".join(f"""    - {prop}:
        m_Texture: {{fileID: 2800000, guid: {guid(f'Props_{channel}.png')}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
""" for prop, channel in textures.items())
    textfile(RESOURCES / "FurnishingAtlas.mat", f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: FurnishingAtlas
  m_Shader: {{fileID: 4800000, guid: 933532a4fcc9baf4fa0491de14d08ed7, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ValidKeywords:
  - _EMISSION
  - _METALLICSPECGLOSSMAP
  - _NORMALMAP
  m_InvalidKeywords: []
  m_LightmapFlags: 0
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap:
    RenderType: Opaque
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
{bindings}    m_Ints: []
    m_Floats:
    - _BumpScale: 0.68
    - _Cull: 2
    - _SpecularHighlights: 1
    - _EnvironmentReflections: 1
    - _OcclusionStrength: 1
    - _Smoothness: 1
    - _WorkflowMode: 1
    - _Surface: 0
    - _ZWrite: 1
    - _ReceiveShadows: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
    - _Color: {{r: 1, g: 1, b: 1, a: 1}}
    - _EmissionColor: {{r: 1.32, g: 1.32, b: 1.32, a: 1}}
  m_BuildTextureStacks: []
""")
    write_meta(RESOURCES / "FurnishingAtlas.mat", "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000")


def model_metadata(file):
    write_meta(file, f"""ModelImporter:
  serializedVersion: 24200
  internalIDToNameTable: []
  externalObjects:
  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: FurnishingAtlas
    second: {{fileID: 2100000, guid: {guid('FurnishingAtlas.mat')}, type: 2}}
  materials:
    materialImportMode: 1
    materialName: 0
    materialSearch: 1
    materialLocation: 1
    searchTexturesGlobally: 0
  animations:
    isReadable: {int(file.stem in ("Drain", "Manhole"))}
  meshes:
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    importBlendShapes: 0
    importCameras: 0
    importLights: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 1
    preserveHierarchy: 0
    generateMeshLods: 0
    importVertexColors: 0
    generateSecondaryUV: 0
    useFileScale: 1
  tangentSpace:
    normalImportMode: 0
    tangentImportMode: 3
  importAnimation: 0
  animationType: 0
  avatarSetup: 0
""")


def blender_material():
    mat = bpy.data.materials.new("FurnishingAtlas")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    shader = nodes.get("Principled BSDF")
    nodes.get("Material Output").location = (550, 140)
    shader.location = (240, 140)
    maps = {}
    for i, channel in enumerate(("Albedo", "Normal", "MetalSmooth", "Emission")):
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(str(RESOURCES / f"Props_{channel}.png"), check_existing=True)
        tex.image.colorspace_settings.name = "sRGB" if channel in ("Albedo", "Emission") else "Non-Color"
        tex.image.pack()
        tex.label = channel
        tex.location = (-620, 510 - 265 * i)
        tex.extension = "EXTEND"
        maps[channel] = tex
    links.new(maps["Albedo"].outputs["Color"], shader.inputs["Base Color"])
    links.new(maps["Emission"].outputs["Color"], shader.inputs["Emission Color"])
    shader.inputs["Emission Strength"].default_value = 1.32
    n = nodes.new("ShaderNodeNormalMap")
    n.location = (0, -5)
    n.inputs["Strength"].default_value = .68
    links.new(maps["Normal"].outputs["Color"], n.inputs["Color"])
    links.new(n.outputs["Normal"], shader.inputs["Normal"])
    separate = nodes.new("ShaderNodeSeparateColor")
    separate.location = (-265, -315)
    links.new(maps["MetalSmooth"].outputs["Color"], separate.inputs["Color"])
    links.new(separate.outputs["Red"], shader.inputs["Metallic"])
    rough = nodes.new("ShaderNodeMath")
    rough.operation = "SUBTRACT"
    rough.inputs[0].default_value = 1.0
    rough.location = (-30, -428)
    links.new(maps["MetalSmooth"].outputs["Alpha"], rough.inputs[1])
    links.new(rough.outputs[0], shader.inputs["Roughness"])
    return mat


def export(prop, mat):
    mesh = prop.mesh([p for items in prop.groups.values() for p in items], prop.name, mat)
    bpy.context.scene.collection.objects.link(obj := bpy.data.objects.new(prop.name, mesh))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    file = RESOURCES / (prop.name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=str(file), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                             axis_forward="-Z", axis_up="Y", bake_anim=False, path_mode="STRIP",
                             mesh_smooth_type="OFF", use_triangles=True)
    model_metadata(file)
    mesh.calc_loop_triangles()
    bounds = [tuple(round(f(v.co[i] for v in mesh.vertices), 4) for i in (0, 2, 1)) for f in (min, max)]
    print(f"PROP {prop.name}: {len(mesh.loop_triangles)} triangles, {len(mesh.vertices)} control points, bounds (Unity) {bounds}", flush=True)
    bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.meshes.remove(mesh)


def scene_settings(scene):
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.length_unit = "METERS"
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"


def editable(prop, parent, origin, yaw, material):
    collection = bpy.data.collections.new(prop.name)
    parent.children.link(collection)
    anchor = bpy.data.objects.new(prop.name + " | ground pivot", None)
    collection.objects.link(anchor)
    anchor.empty_display_type = "PLAIN_AXES"
    anchor.empty_display_size = .14
    anchor.location = bl(origin)
    anchor.rotation_euler.z = -math.radians(yaw)
    for group, assemblies in prop.groups.items():
        mesh = prop.mesh(assemblies, group, material)
        obj = bpy.data.objects.new(group, mesh)
        collection.objects.link(obj)
        obj.parent = anchor
    return collection


def studio_rgb(hex_color):
    return tuple(c / 12.92 if c < .04045 else ((c + .055) / 1.055) ** 2.4 for c in srgb(hex_color))


def stage_material(name, color, roughness=.73):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    material.diffuse_color = (*studio_rgb(color), 1)
    shader = material.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = material.diffuse_color
    shader.inputs["Roughness"].default_value = roughness
    return material


def aim(obj, target):
    obj.rotation_euler = (bl(target) - obj.location).to_track_quat('-Z', 'Y').to_euler()


def make_studio(scene, camera_pos, target, ortho, floor_material, position=(0, 0, 0)):
    scene_settings(scene)
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 5
    scene.cycles.transparent_max_bounces = 3
    scene.render.resolution_x, scene.render.resolution_y = (1500, 1000)
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    world = bpy.data.worlds.new(scene.name + " soft ambient")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.56, .69, .82, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = .27
    scene.world = world
    z = -.012
    mesh = bpy.data.meshes.new("Studio matte sweep")
    mesh.from_pydata([bl((x, z, y)) for x, y in [(-200, -200), (200, -200), (200, 200), (-200, 200)]], [], [(0, 1, 2, 3)])
    mesh.materials.append(floor_material)
    scene.collection.objects.link(bpy.data.objects.new("Backdrop | preview only", mesh))
    camera = bpy.data.cameras.new(scene.name + " camera")
    cam_obj = bpy.data.objects.new("Camera", camera)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = bl(camera_pos)
    camera.type, camera.ortho_scale = 'ORTHO', ortho
    aim(cam_obj, target)
    scene.camera = cam_obj
    for name, p, energy, size, tint in [
        ("Warm morning key", (-5, 8, -5), 2250, 5.5, (1, .82, .66)),
        ("Skylight fill", (5, 5.8, -2), 990, 5.2, (.71, .85, 1)),
        ("White bounce behind", (3, 8, 5), 2750, 4.6, (1, .94, .84)),
    ]:
        lp = tuple(a + b for a, b in zip(p, position))
        data = bpy.data.lights.new(name, "AREA")
        data.energy, data.shape, data.size, data.color = energy, "DISK", size, tint
        scene.collection.objects.link(light := bpy.data.objects.new(name, data))
        light.location = bl(lp)
        aim(light, target)


SHOWCASES = [
    ("Furnishing", (5.5, 4.6, -9.5), (.04, 2.32, .1), 9.45, "809393", [
        ("Bench", (-1.87, 0, -.44), -9), ("StreetLamp", (-3.95, 0, .43), 16),
        ("BridgeLantern", (1.76, 0, 1.2), 0), ("WastePair", (1.44, 0, -1.23), -10),
        ("Wayfinding", (.25, 0, 1.04), -15), ("Drain", (-.06, .014, -1.40), -10),
        ("Manhole", (-.79, .013, -1.50), 0)]),
    ("Bike_Shelter", (8.8, 4.2, -9.4), (.24, 1.24, 0), 9.20, "8C9994", [
        ("ShuttleShelter", (-1.49, 0, .45), -77), ("BikeRack", (1.94, 0, -.06), 54),
        ("BikeRack", (3.77, 0, -.43), 45), ("BicycleJade", (1.47, 0, -.43), 54),
        ("BicycleRust", (3.35, 0, -.84), 45)]),
    ("Small_Details", (5.5, 6.9, -9.9), (.16, .42, .0), 4.39, "84918A", [
        ("Bench", (-.78, 0, .50), -13), ("WastePair", (1.24, 0, -.15), -14),
        ("Drain", (-.84, .015, -.71), 5), ("Manhole", (-.08, .013, -.86), 8)]),
    ("Athletics", (5.5, 4.3, -8.1), (0, 1.96, -.34), 6.97, "859896", [
        ("BasketballHoop", (0, 0, 0), -13)]),
]


def add_showroom_text(scene, body, tag, at, height, yaw, font, material):
    curve = bpy.data.curves.new(tag, 'FONT')
    if font:
        curve.font = font
    curve.body = body
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    curve.size = height
    curve.materials.append(material)
    obj = bpy.data.objects.new(tag + " | preview only", curve)
    scene.collection.objects.link(obj)
    anchor, ox, oy, oz = at
    a = math.radians(yaw)
    obj.location = bl((anchor[0] + math.cos(a) * ox + math.sin(a) * oz,
                       anchor[1] + oy, anchor[2] - math.sin(a) * ox + math.cos(a) * oz))
    # Text local X advances to Unity +X, with the normal pointing out of the -Z face.
    obj.rotation_euler = (math.pi / 2, 0, -a)
    # Store outlines for the review scene without bundling an OS font.
    evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = bpy.data.meshes.new_from_object(evaluated)
    outline = bpy.data.objects.new(obj.name, mesh)
    scene.collection.objects.link(outline)
    outline.location = obj.location
    outline.rotation_euler = obj.rotation_euler
    bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.curves.remove(curve)


def create_art(props, material, render):
    library = bpy.context.scene
    library.name = "00 Editable Campus Prop Library"
    scene_settings(library)
    layout = {
        "Bench": (-5.4, 0, 2.4), "StreetLamp": (-2.6, 0, 2.4), "BridgeLantern": (-.85, 0, 2.4),
        "WastePair": (.65, 0, 2.4), "Wayfinding": (3.0, 0, 2.4), "BasketballHoop": (5.45, 0, 2.4),
        "Drain": (-5.87, 0, .35), "Manhole": (-4.96, 0, .35), "BikeRack": (-3.76, 0, .35),
        "BicycleJade": (-2.44, 0, -.10), "BicycleRust": (-1.10, 0, -.10),
        "BicycleSlate": (.24, 0, -.10), "BicycleOchre": (1.58, 0, -.10), "ShuttleShelter": (4.7, 0, -2.8)
    }
    for name, prop in props.items():
        editable(prop, library.collection, layout[name], 0, material)
    ui = bpy.context.window
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                view = area.spaces.active
                view.clip_end = 150
                view.shading.color_type = "TEXTURE"
                view.overlay.show_floor = False
                view.overlay.show_axis_x = False
                view.overlay.show_axis_y = False
                view.region_3d.view_location = bl((0, 1.55, .1))
                view.region_3d.view_rotation = (bl((0, 1.55, .1)) - bl((9, 8.7, -15))).to_track_quat('-Z', 'Y')
                view.region_3d.view_distance = 16.0
    if not render:
        bpy.ops.wm.save_as_mainfile(filepath=str(ART / "Feicui_Prop_Library.blend"), compress=True)
        return

    font_path = Path("C:/Windows/Fonts/msyh.ttc")
    font = bpy.data.fonts.load(str(font_path)) if font_path.is_file() else None
    marker = stage_material("Preview only | signage ivory", "EEDDBB", .58)
    english_marker = stage_material("Preview only | signage green", "B8D0C9", .58)
    scenes = []
    for name, camera_pos, target, ortho, color, items in SHOWCASES:
        scene = bpy.data.scenes.new(name)
        studio_group = bpy.data.collections.new(name + " showcase models")
        scene.collection.children.link(studio_group)
        make_studio(scene, camera_pos, target, ortho, stage_material(name + " studio matte", color))
        ui.scene = scene
        for model, origin, yaw in items:
            editable(props[model], studio_group, origin, yaw, material)
            if model == "Wayfinding" and font:
                add_showroom_text(scene, "励人湖 · 东风广场", "Destination", (origin, 0, 1.84, -.061), .228, yaw, font, marker)
                add_showroom_text(scene, "LIREN LAKE / DONGFENG PLAZA", "English", (origin, 0, 1.61, -.061), .110, yaw, None, english_marker)
            if model == "ShuttleShelter" and font:
                add_showroom_text(scene, "校 园 电 车 · 南 门 站", "Shuttle destination", (origin, 0, 2.40, -3.05), .156, yaw, font, marker)
        scene.render.filepath = str(PREVIEWS / f"Feicui_{name}.png")
        scenes.append(scene)
    if font:
        bpy.data.fonts.remove(font)
    ui.scene = library
    bpy.ops.wm.save_as_mainfile(filepath=str(ART / "Feicui_Prop_Library.blend"), compress=True)
    for scene in scenes:
        bpy.ops.render.render(scene=scene.name, write_still=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--render", action="store_true", help="Also save studio scenes and render PNG previews")
    parser.add_argument("--render-only", action="store_true", help="Use the exported atlas, save studio scenes, and render previews")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    RESOURCES.mkdir(parents=True, exist_ok=True)
    PREVIEWS.mkdir(parents=True, exist_ok=True)
    scene_settings(bpy.context.scene)
    if not args.render_only:
        channels = make_atlas()
        asset_metadata(channels)
    material = blender_material()
    props = {}
    for name, make in MODELS.items():
        prop = Prop(name)
        make(prop)
        props[name] = prop
        if not args.render_only:
            export(prop, material)
    create_art(props, material, args.render or args.render_only)


if __name__ == "__main__":
    main()
