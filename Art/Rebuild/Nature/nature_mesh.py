"""Blender meshes and the compact, axis-explicit Feicui Unity mesh export."""
import math
import struct
from pathlib import Path

import bpy
from mathutils import Vector

TAU = math.tau
UP = Vector((0, 0, 1))
RIGHT = Vector((1, 0, 0))


def vec(x, y, z):
    return Vector((x, y, z))


def radial(angle):
    return vec(math.cos(angle), math.sin(angle), 0)


def sample_curve(points, steps):
    """Sample a Catmull–Rom chain while retaining the spans' exact end points."""
    result = []
    for i in range(len(points) - 1):
        a, b, c, d = (points[max(0, i - 1)], points[i], points[i + 1],
                      points[min(i + 2, len(points) - 1)])
        for step in range(steps):
            t = step / steps
            result.append(b + .5 * t * ((c - a) + t * (2*a - 5*b + 4*c - d + t*(-a + 3*b - 3*c + d))))
    return result + [points[-1]]


def interpolate(stops, t):
    k = max(0, min(1, t)) * (len(stops) - 1)
    i = min(int(k), len(stops) - 2)
    return stops[i] + (stops[i + 1] - stops[i]) * (k - i)


def tile_uv(tile, u, v):
    # 5% tile border for filtered mip levels. PNG coordinates below use Blender's bottom origin.
    return ((tile % 4 + .05 + .90 * u) / 4, (tile // 4 + .05 + .90 * v) / 4)


class Sculpture:
    def __init__(self):
        self.vertices = []
        self.faces = []
        self.uvs = []
        self.slots = []

    def vertex(self, point):
        self.vertices.append(tuple(point))
        return len(self.vertices) - 1

    def face(self, indices, tile, uv, slot=0):
        self.faces.append(indices)
        self.uvs.append([tile_uv(tile, *pair) for pair in uv])
        self.slots.append(slot)

    def tube(self, points, radii, sides, tile=0, slot=0, fluting=0.0, bark=False, whitewash=False):
        """A swept, optionally fluted circular cross section. Radius may also be (r, ry/r)."""
        frame = None
        rings = []
        lengths = [0.0]
        for i, point in enumerate(points):
            if i:
                lengths.append(lengths[-1] + (point - points[i - 1]).length)
            tangent = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            if frame is None or abs(frame.dot(tangent)) > .97:
                frame = RIGHT if abs(tangent.x) < .95 else UP
            frame = (frame - frame.dot(tangent) * tangent).normalized()
            other = tangent.cross(frame)
            radius, aspect = radii[i] if isinstance(radii[i], tuple) else (radii[i], 1.0)
            ring = []
            for j in range(sides):
                angle = TAU * j / sides
                warp = 1 + fluting * (math.sin(5 * angle + 1.7 * lengths[-1])
                                      + .38 * math.cos(3 * angle - 1.25 * lengths[-1]))
                offset = math.cos(angle) * frame + math.sin(angle) * other * aspect
                ring.append(self.vertex(point + radius * warp * offset))
            rings.append(ring)
        for i in range(len(rings) - 1):
            if bark:
                v0 = (lengths[i] * .55) % 1
                v1 = min(1, v0 + (lengths[i + 1] - lengths[i]) * .55)
            else:
                v0 = lengths[i] / lengths[-1]
                v1 = lengths[i + 1] / lengths[-1]
            face_tile = 1 if whitewash and points[i + 1].z <= .87 else tile
            if whitewash and face_tile == 1:
                v0 = max(0, points[i].z / .78)
                v1 = min(1, points[i + 1].z / .78)
            for j in range(sides):
                k = (j + 1) % sides
                self.face((rings[i][j], rings[i][k], rings[i+1][k], rings[i+1][j]), face_tile,
                          ((j/sides, v0), ((j+1)/sides, v0), ((j+1)/sides, v1), (j/sides, v1)), slot)
        # Tips of tiny twigs are below a pixel, but closing every tube keeps silhouettes clean.
        end_uv = [(.5 + .22 * math.cos(TAU*j/sides), .5 + .22 * math.sin(TAU*j/sides)) for j in range(sides)]
        self.face(tuple(reversed(rings[0])), tile, list(reversed(end_uv)), slot)
        self.face(tuple(rings[-1]), tile, end_uv, slot)

    def loft(self, sections, sides, tile, slot=0, tile_for_strip=None):
        """Sections give forward position, mid-height, half-width and half-height."""
        rings = []
        for forward, height, width, depth in sections:
            ring = [self.vertex(vec(width * math.cos(TAU * j / sides), forward,
                                    height - depth * math.sin(TAU * j / sides))) for j in range(sides)]
            rings.append(ring)
        for i in range(len(rings) - 1):
            strip_tile = tile_for_strip(i) if tile_for_strip else tile
            for j in range(sides):
                k = (j + 1) % sides
                self.face((rings[i][j], rings[i][k], rings[i+1][k], rings[i+1][j]), strip_tile,
                          ((j/sides, i/(len(rings)-1)), ((j+1)/sides, i/(len(rings)-1)),
                           ((j+1)/sides, (i+1)/(len(rings)-1)), (j/sides, (i+1)/(len(rings)-1))), slot)
        end_uv = [(.5 + .21 * math.cos(TAU*j/sides), .5 + .21 * math.sin(TAU*j/sides)) for j in range(sides)]
        self.face(tuple(reversed(rings[0])), tile, list(reversed(end_uv)), slot)
        self.face(tuple(rings[-1]), tile, end_uv, slot)

    def card(self, center, across, stem, width, length, tile, bow=.06, segments=2):
        """A cupped, open foliage spray. Broad cards shade from the same face on both sides."""
        normal = across.cross(stem).normalized()
        rows = []
        for i in range(segments + 1):
            t = i / segments
            pivot = center + stem * length * (t - .5) + normal * (bow * math.sin(math.pi*t))
            rows.append((self.vertex(pivot - across * width / 2), self.vertex(pivot + across * width / 2)))
        for i in range(segments):
            t0, t1 = i / segments, (i+1) / segments
            self.face((*rows[i], rows[i+1][1], rows[i+1][0]), tile, ((0, t0), (1, t0), (1, t1), (0, t1)))

    def object(self, name, collection, materials, pivot=None):
        origin = pivot if pivot is not None else vec(0, 0, 0)
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([Vector(p) - origin for p in self.vertices], [], self.faces)
        mesh.update()
        layer = mesh.uv_layers.new(name="Atlas")
        for material in materials:
            mesh.materials.append(material)
        uv_flat = [value for face in self.uvs for pair in face for value in pair]
        layer.data.foreach_set('uv', uv_flat)
        for polygon, slot in zip(mesh.polygons, self.slots):
            polygon.use_smooth = True
            polygon.material_index = slot
        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)
        obj.location = origin
        return obj


def jointed_tube(sculpture, path, radius, sides, steps, **kwargs):
    points = sample_curve(path, steps)
    radii = [max(.003, interpolate(radius, i/(len(points)-1))) for i in range(len(points))]
    sculpture.tube(points, radii, sides, **kwargs)
    return points


def export_mesh(obj, directory, name):
    mesh = obj.data
    mesh.calc_loop_triangles()
    vertices, indices, addresses = [], [], {}
    uv = mesh.uv_layers.active.data
    normals = mesh.corner_normals
    for tri in mesh.loop_triangles:
        # Blender (right, forward, up) -> Unity (right, up, forward), with winding reversal.
        for loop in (tri.loops[0], tri.loops[2], tri.loops[1]):
            v = mesh.loops[loop].vertex_index
            x, y, z = mesh.vertices[v].co
            nx, ny, nz = normals[loop].vector
            u, w = uv[loop].uv
            key = (v, round(nx, 5), round(nz, 5), round(ny, 5), round(u, 6), round(w, 6))
            index = addresses.get(key)
            if index is None:
                index = len(vertices)
                addresses[key] = index
                vertices.append((x, z, y, nx, nz, ny, u, w))
            indices.append(index)
    assert 0 < len(vertices) <= 65535 and len(indices) % 3 == 0
    path = Path(directory) / (name + '.bytes')
    data = (struct.pack('<4sII', b'FCM1', len(vertices), len(indices))
            + b''.join(struct.pack('<8f', *row) for row in vertices)
            + struct.pack(f'<{len(indices)}H', *indices))
    path.write_bytes(data)
    print(f'{name}: {len(vertices):,} vertices, {len(indices)//3:,} triangles, {len(data):,} bytes', flush=True)
    return {'vertices': len(vertices), 'triangles': len(indices)//3, 'bytes': len(data)}
