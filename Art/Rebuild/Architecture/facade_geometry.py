"""Geometry in building-local metres: X along the frontage, Z toward the rear, H up.

Keep the parts editable in the authoring file. The export step consolidates them
into shell, small fittings, and canopy glazing without changing their origins.
"""
from collections import defaultdict
from dataclasses import dataclass
from math import cos, sin, tau

import bpy
from mathutils import Vector


def blender_point(point):
    x, z, h = point
    # Verified with the preserved FBX root (-Z forward / Y up): (X, H, depth).
    return (x, z, h)


class Geometry:
    def __init__(self):
        self.parts = defaultdict(list)

    def face(self, part, material, points, uv=None, smooth=False):
        self.parts[part].append((material, tuple(points), uv, smooth))

    def prism(self, part, material, ctr, size, cut=0):
        x, z, y = ctr
        a, b, c = (length * .5 for length in size)
        if min(a, b, c) <= .001:
            raise ValueError(f"Invalid prism size: {part}, {size}")
        points = [(x-a, z-b), (x+a, z-b), (x+a, z+b), (x-a, z+b)]
        if cut:
            rim = min(cut, a * .5, b * .5)
            points = [(x-a+rim, z-b), (x+a-rim, z-b), (x+a, z-b+rim),
                      (x+a, z+b-rim), (x+a-rim, z+b), (x-a+rim, z+b),
                      (x-a, z+b-rim), (x-a, z-b+rim)]
        self.extrude(part, material, points, y-c, y+c)

    def extrude(self, part, material, plan, low, high):
        lower, upper = [tuple((x, z, h) for x, z in plan) for h in (low, high)]
        self.face(part, material, lower[::-1])
        self.face(part, material, upper)
        for i in range(len(plan)):
            j = (i + 1) % len(plan)
            self.face(part, material, (lower[i], lower[j], upper[j], upper[i]))

    def rod(self, part, material, start, end, radius, sides=8):
        direction = Vector(end) - Vector(start)
        if direction.length < .001:
            return
        axis = direction.normalized()
        guide = Vector((0, 0, 1)) if abs(axis.z) < .91 else Vector((0, 1, 0))
        arm = guide.cross(axis).normalized() * radius
        other = axis.cross(arm)
        rings = []
        for point in (start, end):
            rings.append([tuple(Vector(point) + arm*cos(tau*k/sides) + other*sin(tau*k/sides))
                          for k in range(sides)])
        low, high = rings
        for i in range(sides):
            j = (i + 1) % sides
            self.face(part, material, (low[i], low[j], high[j], high[i]), smooth=sides >= 12)
        self.face(part, material, tuple(reversed(low)))
        self.face(part, material, high)

    def sheet(self, part, material, points, thickness):
        # Points are in plan CCW order. The offset forms a closed thin roof skin.
        self.face(part, material, points)
        bottom = [(x, z, h-thickness) for x, z, h in points]
        self.face(part, material, bottom[::-1])
        for i in range(len(points)):
            j = (i+1) % len(points)
            self.face(part, material, (bottom[i], bottom[j], points[j], points[i]))

    def object_for(self, name, faces, materials, collection):
        positions, indices, records, used_materials = [], [], [], []
        indexed = {}
        polygon_keys = set()
        for material, points, uv, smooth in faces:
            polygon = []
            for pt in points:
                index = indexed.get(pt)
                if index is None:
                    index = indexed[pt] = len(positions)
                    positions.append(blender_point(pt))
                polygon.append(index)
            # Abutting solids can share an internal cap at a module boundary.
            # Suppress the repeated polygon so the export retains a valid mesh.
            polygon_key = tuple(sorted(polygon))
            if polygon_key in polygon_keys:
                continue
            polygon_keys.add(polygon_key)
            indices.append(polygon)
            if material not in used_materials:
                used_materials.append(material)
            records.append((used_materials.index(material), uv, smooth))
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(positions, [], indices)
        mesh.update()
        if mesh.validate(verbose=True):
            raise ValueError(f"Invalid mesh in {name}")
        if any(poly.area < 1e-8 for poly in mesh.polygons):
            raise ValueError(f"Degenerate polygon in {name}")
        for key in used_materials:
            mesh.materials.append(materials[key])
        uv_layer = mesh.uv_layers.new(name="UV0 facade metres")
        values = [(0., 0.)] * len(mesh.loops)
        for polygon, (slot, uv, smooth) in zip(mesh.polygons, records):
            polygon.material_index = slot
            polygon.use_smooth = smooth
            if uv is None:
                axes = sorted(range(3), key=lambda axis: abs(polygon.normal[axis]))[:2]
                u, v = sorted(axes)
                uv = [(positions[i][u] / 2.4, positions[i][v] / 2.4) for i in polygon.vertices]
            for idx, value in zip(polygon.loop_indices, uv):
                values[idx] = value
        uv_layer.data.foreach_set('uv', [component for pair in values for component in pair])
        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)
        return obj


@dataclass(frozen=True)
class Face:
    start: tuple
    end: tuple

    @property
    def length(self):
        return ((self.end[0]-self.start[0])**2+(self.end[1]-self.start[1])**2)**.5

    def point(self, u, h, projection=0):
        x, z = self.start
        tx = (self.end[0]-x) / self.length
        tz = (self.end[1]-z) / self.length
        return x + tx*u + tz*projection, z + tz*u - tx*projection, h

    def panel(self, geo, part, mat, a, b, low, high, v=0, uv=None):
        if b-a > .001 and high-low > .001:
            geo.face(part, mat, (self.point(a, low, v), self.point(b, low, v),
                                 self.point(b, high, v), self.point(a, high, v)), uv)

    def wall(self, geo, part, mat, low, high, v=0):
        self.panel(geo, part, mat, 0, self.length, low, high, v)

    def bar(self, geo, part, mat, a, b, low, high, back, front):
        if b-a < .002 or high-low < .002 or front-back < .002:
            return
        shape = [self.point(a, 0, front), self.point(b, 0, front),
                 self.point(b, 0, back), self.point(a, 0, back)]
        geo.extrude(part, mat, [p[:2] for p in shape], low, high)

    def reveal(self, geo, frame, a, b, low, high, depth):
        inner = [self.point(u, h, -depth) for u, h in ((a, low), (b, low), (b, high), (a, high))]
        outer = [self.point(u, h) for u, h in ((a, low), (b, low), (b, high), (a, high))]
        for i in range(4):
            j = (i+1) % 4
            geo.face('Shell | reveals', frame, (outer[j], outer[i], inner[i], inner[j]))

    def glazed(self, geo, a, b, low, high, *, glass='Glass', frame='Alloy',
               depth=.20, divisions=2, transom=.73, sill=True, border=.054):
        self.reveal(geo, 'Shadow', a, b, low, high, depth)
        v = -depth+.011
        self.panel(geo, 'Shell | glazing', glass, a, b, low, high, -depth,
                   ((0, 0), (1, 0), (1, 1), (0, 1)))
        for u in (a, b):
            self.bar(geo, 'Shell | window frames', frame, u-border*.5, u+border*.5, low, high, v, v+border)
        for h in (low, high):
            self.bar(geo, 'Shell | window frames', frame, a, b, h-border*.5, h+border*.5, v, v+border)
        for i in range(1, divisions):
            u = a+(b-a)*i/divisions
            self.bar(geo, 'Detail | mullions', frame, u-.026, u+.026, low+border*.5, high-border*.5, v, v+.043)
        if 0 < transom < 1:
            h = low+(high-low)*transom
            self.bar(geo, 'Detail | mullions', frame, a+border*.5, b-border*.5, h-.023, h+.023, v, v+.041)
        if sill:
            self.bar(geo, 'Detail | slab edges', 'StoneMid', a-.075, b+.075, low-.078, low-.021, -depth, .105)

    def opening(self, geo, material, a, b, low, high, inset_a, inset_b, window_low, window_top, **glazing):
        for l, r, lo, hi in ((a, b, low, window_low), (a, b, window_top, high),
                             (a, inset_a, window_low, window_top), (inset_b, b, window_low, window_top)):
            self.panel(geo, 'Shell | panels', material, l, r, lo, hi)
        self.glazed(geo, inset_a, inset_b, window_low, window_top, **glazing)


def perimeter(x0, x1, z0, z1):
    points = [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
    return tuple(Face(p, points[(i+1)%4]) for i, p in enumerate(points))


def falls_between(a, b, center, radius):
    return a < center + radius and b > center - radius
