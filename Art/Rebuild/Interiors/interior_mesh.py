"""Editable part meshes and the compact export mesh for each furnishing."""
from math import atan2, cos, pi, sin

import bmesh
import bpy
from mathutils import Quaternion, Vector

from interior_atlas import uv


def rotate(v, angle):
    a = angle * pi / 180
    return Vector((v[0] * cos(a) - v[1] * sin(a), v[0] * sin(a) + v[1] * cos(a), v[2]))


def projection(mesh):
    """Project XY on tops, XZ on fronts and YZ on sides, with readable front UVs."""
    low = [min(v.co[i] for v in mesh.vertices) for i in range(3)]
    span = [max(v.co[i] for v in mesh.vertices) - low[i] for i in range(3)]
    coords = []
    for p in mesh.polygons:
        face = max(range(3), key=lambda d: abs(p.normal[d]))
        a, b = ((1, 2), (0, 2), (0, 1))[face]
        for loop in p.loop_indices:
            pnt = mesh.vertices[mesh.loops[loop].vertex_index].co
            u = (pnt[a] - low[a]) / max(span[a], .0001)
            v = (pnt[b] - low[b]) / max(span[b], .0001)
            if face == 1 and p.normal.y > 0 or face == 0 and p.normal.x < 0:
                u = 1-u
            coords.append((loop, u, v))
    return coords


class Workshop:
    def __init__(self, name, material):
        self.collection = bpy.data.collections.new(name)
        self.collection.use_fake_user = True
        self.collection.asset_mark()
        self.collection.asset_data.description = 'Feicui Campus interior prop. Metric. Origin matches the game placement anchor.'
        self.material = material

    def link(self, name, mesh, swatch, at=(0, 0, 0), rotation=None, texture_box=(0, 0, 1, 1), custom_uv=None):
        texture = mesh.uv_layers.new(name='AtlasUV')
        coords = projection(mesh) if custom_uv is None else (
            (i, *custom_uv[loop.vertex_index]) for i, loop in enumerate(mesh.loops))
        u0, v0, uw, vh = texture_box
        for i, u, v in coords:
            texture.data[i].uv = uv(swatch, u0 + uw * u, v0 + vh * v)
        obj = bpy.data.objects.new(name, mesh)
        self.collection.objects.link(obj)
        obj.location = at
        if rotation:
            obj.rotation_mode = 'QUATERNION'
            obj.rotation_quaternion = rotation
        mesh.materials.append(self.material)
        return obj

    def shape(self, name, vertices, faces, swatch, at=(0, 0, 0), smooth=False, rotation=None, custom_uv=None):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(vertices, [], faces)
        mesh.update()
        for p in mesh.polygons:
            p.use_smooth = smooth
        return self.link(name, mesh, swatch, at, rotation, custom_uv=custom_uv)

    def box(self, name, at, size, swatch, edge=.007, angle=0, tilt=0, patch=(0, 0, 1, 1), segments=1):
        mesh = bpy.data.meshes.new(name)
        if edge > 0:
            bm = bmesh.new()
            bmesh.ops.create_cube(bm, size=1.0)
            for v in bm.verts:
                for i in range(3):
                    v.co[i] *= size[i]
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(edge, min(size)*.46), segments=segments, affect='EDGES')
            bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
            bm.to_mesh(mesh)
            bm.free()
        else:
            a, b, c = (s*.5 for s in size)
            mesh.from_pydata([(-a,-b,-c),(a,-b,-c),(a,b,-c),(-a,b,-c),(-a,-b,c),(a,-b,c),(a,b,c),(-a,b,c)],
                             [], [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
        mesh.update()
        q = Quaternion((0, 0, 1), angle*pi/180) @ Quaternion((1, 0, 0), tilt*pi/180)
        return self.link(name, mesh, swatch, at, q, patch)

    def strut(self, name, a, b, width, depth, swatch, edge=.005):
        a, b = Vector(a), Vector(b)
        delta = b-a
        ob = self.box(name, (a+b)/2, (width, depth, delta.length), swatch, edge)
        ob.rotation_quaternion = delta.to_track_quat('Z', 'Y')
        return ob

    def turned(self, name, profile, at, swatch, sides=20, direction=None, warp=None):
        """Lathe an r/z profile. The first and last rings close by caps unless they meet."""
        vertices = []
        for r, z in profile:
            for i in range(sides):
                a = i*2*pi/sides
                vertices.append((r*cos(a), r*sin(a), z) if warp is None else warp(r, z, a))
        faces = []
        for j in range(len(profile)-1):
            off = j*sides
            for i in range(sides):
                n = (i+1) % sides
                faces.append((off+i, off+n, off+sides+n, off+sides+i))
        if profile[0] != profile[-1]:
            faces.insert(0, tuple(reversed(range(sides))))
            end = (len(profile)-1)*sides
            faces.append(tuple(range(end, end+sides)))
        obj = self.shape(name, vertices, faces, swatch, at, True, direction)
        for p in obj.data.polygons:
            if len(p.vertices) > 4:
                p.use_smooth = False
        return obj

    def rod(self, name, a, b, radius, swatch, sides=10, end=None):
        a, b = Vector(a), Vector(b)
        d = b-a
        tip = radius if end is None else end
        return self.turned(name, [(radius, 0), (tip, d.length)], a, swatch, sides, d.to_track_quat('Z', 'Y'))

    def tube(self, name, points, radius, swatch, sides=8, closed=False):
        points = [Vector(p) for p in points]
        vertices = []
        for i, p in enumerate(points):
            prev = points[i-1] if i or closed else p
            nxt = points[(i+1) % len(points)] if i < len(points)-1 or closed else p
            axis = (nxt - prev).normalized()
            up = Vector((0, 0, 1)) if abs(axis.z) < .91 else Vector((1, 0, 0))
            right = axis.cross(up).normalized()
            up = axis.cross(right)
            for j in range(sides):
                ang = j*2*pi/sides
                vertices.append(p+radius*(right*cos(ang)+up*sin(ang)))
        faces = []
        for i in range(len(points) if closed else len(points)-1):
            a, b = i*sides, ((i+1) % len(points))*sides
            for j in range(sides):
                k = (j+1) % sides
                faces.append((a+j, a+k, b+k, b+j))
        if not closed:
            faces += [tuple(reversed(range(sides))), tuple(range(len(vertices)-sides, len(vertices)))]
        return self.shape(name, vertices, faces, swatch, smooth=True)

    def cushion(self, name, at, size, swatch, corner, lean=0, crown=.006):
        """Rounded seams plus a slightly crowned top, with a shallow bevel ring."""
        w, d, h = size
        vertices = []
        for z, inset in [(-.5, .009), (-.25, 0), (.30, 0), (.5, .012), (.5, min(w,d)*.21)]:
            r = max(.001,corner-inset*.5)
            hw, hd = w*.5-inset, d*.5-inset
            for i, (sx, sy) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
                for j in range(4):
                    a = (i+j/3)*pi*.5
                    x = sx*(hw-r)+r*cos(a)
                    y = sy*(hd-r)+r*sin(a)
                    zz = z*h + lean*y + (crown if inset > .02 else 0)
                    vertices.append((x,y,zz))
        faces = [tuple(reversed(range(16)))]
        for row in range(4):
            for i in range(16):
                a, b = i, (i+1)%16
                faces.append((16*row+a,16*row+b,16*(row+1)+b,16*(row+1)+a))
        faces.append(tuple(range(64,80)))
        obj = self.shape(name, vertices, faces, swatch, at, True)
        obj.data.polygons[0].use_smooth = False
        return obj

    def label(self, name, at, width, height, ink='Paper', backing='Graphite', angle=0):
        ob = self.box(name, at, (width,.006,height), ink, .001, angle=angle)
        location = Vector(at)
        for i in range(2):
            self.box('Printed rule', location+rotate((-width*.10,-.0035,height*(.15-i*.30)),angle),
                     (width*(.54-.15*i),.0008,max(.002,height*.075)), backing, 0, angle)
        return ob

    def export_mesh(self):
        """Merge part meshes without losing normals or atlas seams. No Unity hierarchy transforms."""
        vertices, faces, normals, uv_values, smooth = [], [], [], [], []
        for obj in self.collection.objects:
            mesh = obj.data
            matrix = obj.matrix_basis
            rotation = matrix.to_3x3().inverted().transposed()
            offset = len(vertices)
            vertices.extend(matrix @ vert.co for vert in mesh.vertices)
            uv_layer = mesh.uv_layers.active.data
            for p in mesh.polygons:
                loops = list(p.loop_indices)
                faces.append(tuple(mesh.loops[i].vertex_index + offset for i in loops))
                smooth.append(p.use_smooth)
                uv_values.extend(tuple(uv_layer[i].uv) for i in loops)
                normals.extend((rotation @ mesh.corner_normals[i].vector).normalized() for i in loops)
        name = self.collection.name
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(vertices, [], faces)
        mesh.update()
        texture = mesh.uv_layers.new(name='AtlasUV')
        for i, (u, v) in enumerate(uv_values):
            texture.data[i].uv = (u, v)
        for p, s in zip(mesh.polygons, smooth):
            p.use_smooth = s
        mesh.normals_split_custom_set(normals)
        # A single material slot keeps each prop one draw and supports atlas remapping.
        mesh.materials.append(self.material)
        mesh.calc_loop_triangles()
        return bpy.data.objects.new(name, mesh)
