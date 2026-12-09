"""Blender authoring helpers. Metres, +Z up and -Y forward."""
from math import cos, pi, sin, sqrt
from mathutils import Vector
from mathutils.noise import noise_vector
import bpy


def tone(h):
    h = h.lstrip('#')
    s = [int(h[i:i+2], 16) / 255 for i in (0, 2, 4)]
    return tuple(c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in s)


def mix(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def scale(color, factor):
    return tuple(max(0, min(1, v * factor)) for v in color)


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t*t*(3-2*t)


def catmull(points, resolution=4):
    """Interpolate supplied control points without adding end-point overshoot."""
    pts = list(map(Vector, points))
    if len(pts) < 3:
        return pts
    result = []
    for i in range(len(pts)-1):
        p0, p1, p2, p3 = pts[max(i-1, 0)], pts[i], pts[i+1], pts[min(i+2, len(pts)-1)]
        for j in range(resolution):
            t = j / resolution
            result.append(.5*(2*p1 + (-p0+p2)*t + (2*p0-5*p1+4*p2-p3)*t*t + (-p0+3*p1-3*p2+p3)*t*t*t))
    return result + [pts[-1]]


def position(x, front, z):
    return (x, -front, z)


PIVOTS = {'Hips': ((0, 0, .88), None), 'Chest': ((0, 0, .975), 'Hips'),
          'Head': ((0, -.018, 1.450), 'Chest'), 'Pack': ((0, .12, 1.255), 'Chest')}
for side, sign in (('L', -1), ('R', 1)):
    PIVOTS.update({f'Arm.{side}': ((sign*.215, 0, 1.333), 'Chest'),
                   f'Elbow.{side}': ((sign*.215, 0, 1.094), f'Arm.{side}'),
                   f'Thigh.{side}': ((sign*.112, 0, .88), 'Hips'),
                   f'Knee.{side}': ((sign*.112, 0, .473), f'Thigh.{side}'),
                   f'Foot.{side}': ((sign*.112, 0, .090), f'Knee.{side}')})


def band(height, middle, radius, below, above):
    return {below: 1-smooth(middle-radius, middle+radius, height),
            above: smooth(middle-radius, middle+radius, height)}


class Character:
    def __init__(self, spec):
        self.spec = spec
        self.collection = bpy.data.collections.new(spec['id'])
        bpy.context.scene.collection.children.link(self.collection)
        data = bpy.data.armatures.new(spec['id'] + ' • deform skeleton')
        self.rig = bpy.data.objects.new('FC_Skeleton', data)
        self.collection.objects.link(self.rig)
        bpy.context.view_layer.objects.active = self.rig
        bpy.ops.object.mode_set(mode='EDIT')
        for name, (point, parent) in PIVOTS.items():
            b = data.edit_bones.new('FC_' + name)
            b.head = point
            b.tail = Vector(point) + Vector((0, 0, -.09 if name.startswith(('Arm', 'Elbow', 'Knee', 'Thigh')) else .09))
            if parent:
                b.parent = data.edit_bones['FC_' + parent]
        bpy.ops.object.mode_set(mode='OBJECT')
        self.rig.select_set(False)
        self.rig.show_in_front = True
        self.rig.hide_set(True)
        self.parts = []
        self.paint = self.make_material()

    def make_material(self):
        mat = bpy.data.materials.new('Surface • ' + self.spec['id'])
        mat.use_nodes = True
        mat.diffuse_color = (*tone(self.spec['tint']), 1)
        nodes, link = mat.node_tree.nodes, mat.node_tree.links.new
        bs = nodes.get('Principled BSDF')
        bs.inputs['Specular IOR Level'].default_value = .30
        vc = nodes.new('ShaderNodeVertexColor')
        vc.layer_name = 'ArtistColor'
        vc.location = (-680, 310)
        dye = nodes.new('ShaderNodeMixRGB')
        dye.blend_type = 'MULTIPLY'
        dye.inputs[2].default_value = (*tone(self.spec['tint']), 1)
        dye.location = (-420, 310)
        link(vc.outputs['Color'], dye.inputs[1])
        link(vc.outputs['Alpha'], dye.inputs[0])
        link(dye.outputs[0], bs.inputs['Base Color'])
        uv = nodes.new('ShaderNodeUVMap')
        uv.uv_map = 'Finish'
        uv.location = (-680, -50)
        channels = nodes.new('ShaderNodeSeparateXYZ')
        channels.location = (-435, -30)
        link(uv.outputs[0], channels.inputs[0])
        link(channels.outputs['X'], bs.inputs['Roughness'])
        link(channels.outputs['Y'], bs.inputs['Metallic'])
        wrap = nodes.new('ShaderNodeMapRange')
        wrap.inputs['From Min'].default_value = .55
        wrap.inputs['From Max'].default_value = .69
        wrap.inputs['To Min'].default_value = .0
        wrap.inputs['To Max'].default_value = .12
        wrap.location = (-230, -90)
        link(channels.outputs['X'], wrap.inputs['Value'])
        link(wrap.outputs[0], bs.inputs['Subsurface Weight'])
        bs.inputs['Subsurface Radius'].default_value = (1, .43, .26)
        bs.inputs['Subsurface Scale'].default_value = .008
        noise = nodes.new('ShaderNodeTexNoise')
        noise.inputs['Scale'].default_value = 820
        noise.inputs['Detail'].default_value = 2
        noise.location = (-460, -300)
        coords = nodes.new('ShaderNodeTexCoord')
        coords.location = (-680, -300)
        link(coords.outputs['Object'], noise.inputs['Vector'])
        bump = nodes.new('ShaderNodeBump')
        bump.location = (-205, -330)
        bump.inputs['Strength'].default_value = .24
        bump.inputs['Distance'].default_value = .00027
        link(noise.outputs['Fac'], bump.inputs['Height'])
        link(bump.outputs[0], bs.inputs['Normal'])
        return mat

    def mesh(self, name, verts, faces, color, weights, roughness=.6, metallic=0, dye=0, pack=False):
        """Make a semantic editable part and assign complete skin weights and surface attributes."""
        verts = tuple(map(Vector, verts))
        data = bpy.data.meshes.new(name)
        data.from_pydata(verts, [], faces)
        data.update()
        obj = bpy.data.objects.new(name, data)
        self.collection.objects.link(obj)
        obj.data.materials.append(self.paint)
        obj.parent = self.rig
        obj['optional_pack'] = pack
        self.parts.append(obj)
        tint_mask = dye
        rgba = data.color_attributes.new(name='ArtistColor', type='FLOAT_COLOR', domain='POINT')
        vals = []
        groups = {}
        for i, v in enumerate(verts):
            c = color(v, i) if callable(color) else color
            a = tint_mask(v, i) if callable(tint_mask) else tint_mask
            vals.extend((*c[:3], a))
            influence = weights(v) if callable(weights) else weights
            if isinstance(influence, str):
                influence = {influence: 1.0}
            for key, weight in influence.items():
                if weight <= 1e-5:
                    continue
                if key not in groups:
                    groups[key] = obj.vertex_groups.new(name='FC_' + key)
                groups[key].add([i], weight, 'REPLACE')
        rgba.data.foreach_set('color', vals)
        data.color_attributes.active_color = rgba
        uv = data.uv_layers.new(name='Finish')
        finish = []
        for loop in data.loops:
            i = loop.vertex_index
            finish.extend((roughness(verts[i], i) if callable(roughness) else roughness, metallic))
        uv.data.foreach_set('uv', finish)
        for poly in data.polygons:
            poly.use_smooth = True
        mod = obj.modifiers.new('Preserve volume while posing', 'ARMATURE')
        mod.object = self.rig
        mod.use_deform_preserve_volume = True
        return obj

    def continuous_cloth(self, name, shells, color, weights, voxel, roughness, dye=0):
        """Stitch intersecting garment pattern pieces into one deforming fabric shell."""
        vertices, faces = [], []
        for shell in shells:
            n = len(vertices)
            vertices.extend(v.co.copy() for v in shell.data.vertices)
            faces.extend(tuple(n+i for i in face.vertices) for face in shell.data.polygons)
        mesh = bpy.data.meshes.new('Temporary sewing form')
        mesh.from_pydata(vertices, [], faces)
        mesh.update()
        form = bpy.data.objects.new('Temporary sewing form', mesh)
        self.collection.objects.link(form)
        bpy.ops.object.select_all(action='DESELECT')
        bpy.context.view_layer.objects.active = form
        form.select_set(True)
        form.data.remesh_voxel_size = voxel
        form.data.use_remesh_preserve_volume = True
        bpy.ops.object.voxel_remesh()
        smoothing = form.modifiers.new('Smooth seam weld', 'SMOOTH')
        smoothing.iterations = 7
        smoothing.factor = .60
        bpy.ops.object.modifier_apply(modifier=smoothing.name)
        reduction = form.modifiers.new('Game-weight topology', 'DECIMATE')
        reduction.ratio = .16
        bpy.ops.object.modifier_apply(modifier=reduction.name)
        unified = self.mesh(name, [v.co for v in form.data.vertices], [tuple(f.vertices) for f in form.data.polygons],
                            color, weights, roughness=roughness, dye=dye)
        for item in [form]+shells:
            item_mesh = item.data
            if item in self.parts:
                self.parts.remove(item)
            bpy.data.objects.remove(item, do_unlink=True)
            if item_mesh.users == 0:
                bpy.data.meshes.remove(item_mesh)
        return unified

    def orient(self, obj):
        """Recalculate an outward normal on closed shells, independent of loop winding."""
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()
        return obj

    def radial(self, name, count, rows, shape, color, weights, caps=True, **finish):
        vertices = [shape(i, j, 2*pi*j/count) for i in range(rows) for j in range(count)]
        faces = [(i*count+j, i*count+(j+1)%count, (i+1)*count+(j+1)%count, (i+1)*count+j)
                 for i in range(rows-1) for j in range(count)]
        if caps:
            faces += [tuple(reversed(range(count))), tuple(range((rows-1)*count, rows*count))]
        obj = self.mesh(name, vertices, faces, color, weights, **finish)
        return self.orient(obj) if caps else obj

    def ball(self, name, center, axes, color, weights, sides=18, rows=11, basis=None, **finish):
        cx, cy, cz = center
        frame = basis or (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
        def shape(i, j, phi):
            theta = pi * (.002 + .996*i/(rows-1))
            return Vector((cx, cy, cz)) + frame[0]*(axes[0]*sin(theta)*cos(phi)) + frame[1]*(axes[1]*sin(theta)*sin(phi)) + frame[2]*(axes[2]*cos(theta))
        return self.radial(name, sides, rows, shape, color, weights, **finish)

    def cord(self, name, points, radius, color, weights, sides=6, resolution=4, taper=False, oval=1, **finish):
        path = catmull(points, resolution) if resolution > 1 else list(map(Vector, points))
        # Transport the normal along the curve so tightly bent seams do not twist.
        frames = []
        last = None
        for i, point in enumerate(path):
            t = (path[min(i+1,len(path)-1)] - path[max(0,i-1)]).normalized()
            n = last or Vector((0, 1, 0))
            n = n - t*n.dot(t)
            if n.length < .01:
                n = Vector((1, 0, 0)) - t*t.x
            last = n.normalized()
            frames.append((last, t.cross(last).normalized()))
        def shape(i, j, phi):
            t = i/(len(path)-1)
            r = radius(t) if callable(radius) else radius
            if taper:
                r *= .1 + .9*sin(pi*t)**.47
            return path[i] + frames[i][0]*(r*cos(phi)) + frames[i][1]*(r*oval*sin(phi))
        return self.radial(name, sides, len(path), shape, color, weights, **finish)

    def smooth_paint(self, color, amount=.09, frequency=42):
        return lambda p, _: scale(color, 1+noise_vector(p*frequency)[0]*amount)
