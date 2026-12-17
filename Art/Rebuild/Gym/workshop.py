"""Blender tools for the independent sports hall. Metric X east, Y north, Z up."""
from pathlib import Path
from math import cos, sin, tau
import os
import re

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
DEST = HERE.parents[2] / "FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Architecture"
SOURCE = HERE / "Gymnasium.blend"
STAGE = HERE / "FCX_sport.fbx"
MODEL = DEST / STAGE.name


def palette(key):
    """Match each preview to the mapped URP material. Never write to its source."""
    name = "FCX_" + key
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    src = (DEST / "Materials" / (name + ".mat")).read_text(encoding="utf-8-sig")
    code = re.search(r"- _BaseColor: \{r: (.*?), g: (.*?), b: (.*?), a: (.*?)\}", src)
    linear = lambda x: ((x + .055) / 1.055)**2.4 if x > .04045 else x / 12.92
    color = tuple(linear(float(x)) for x in code.groups()[:3]) + (1.,)
    alpha = float(code[4])
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.diffuse_color = (*color[:3], alpha)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    ins = nodes.get('Principled BSDF').inputs
    ins['Base Color'].default_value = color
    ins['Roughness'].default_value = 1 - float(re.search(r'_Smoothness: ([\d.]+)', src)[1])
    ins['Metallic'].default_value = float(re.search(r'_Metallic: ([\d.]+)', src)[1])
    ins['Alpha'].default_value = alpha
    if alpha < 1:
        # Separate faces for the two viewing directions. Unity culls the back.
        geom = nodes.new('ShaderNodeNewGeometry')
        geom.location = (-550, 20)
        scalar = nodes.new('ShaderNodeMath')
        scalar.operation = 'SUBTRACT'
        scalar.inputs[0].default_value = alpha
        scalar.location = (-290, 20)
        links.new(geom.outputs['Backfacing'], scalar.inputs[1])
        links.new(scalar.outputs[0], ins['Alpha'])
        mat.use_backface_culling = True
    if key == 'Glow':
        ins['Emission Color'].default_value = color
        ins['Emission Strength'].default_value = .5
    bitmap = re.search(r'- _BaseMap:\s+m_Texture: \{fileID: 2800000, guid: (\w+)', src)
    if bitmap:
        folder = DEST / 'Textures'
        texture = next(p.with_suffix('') for p in folder.glob('*.png.meta')
                       if bitmap[1] in p.read_text(encoding='utf-8-sig'))
        img = bpy.data.images.load(str(texture), check_existing=True)
        if not img.packed_file:
            img.pack()
        tex = nodes.new('ShaderNodeTexImage')
        tex.location, tex.image = (-640, 230), img
        mix = nodes.new('ShaderNodeMixRGB')
        mix.location, mix.blend_type = (-315, 270), 'MULTIPLY'
        mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = color
        links.new(tex.outputs['Color'], mix.inputs[1])
        links.new(mix.outputs[0], ins['Base Color'])
        if texture.stem != 'Window':
            bump = nodes.new('ShaderNodeBump')
            bump.location = (-300, -60)
            bump.inputs['Distance'].default_value = .009
            bump.inputs['Strength'].default_value = .28
            links.new(tex.outputs['Color'], bump.inputs['Height'])
            links.new(bump.outputs[0], ins['Normal'])
    return mat


def root(name):
    group = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(group)
    return group


class Part:
    """One editable component. Adjacent faces share points and per-loop UVs."""
    def __init__(self, group, name, lod='Shell'):
        self.group, self.name, self.lod = group, name, lod
        self.indices, self.loops, self.attrs, self.slots = {}, [], [], {}
        self.seen = set()

    def face(self, mat, points, uv=None):
        vertices = tuple(self.indices.setdefault(tuple(round(x, 6) for x in p), len(self.indices))
                         for p in points)
        token = tuple(sorted(vertices))
        if token in self.seen:
            return
        if len(set(vertices)) != len(vertices):
            raise ValueError((self.name, 'coincident vertices', points))
        self.seen.add(token)
        self.loops.append(vertices)
        self.attrs.append((self.slots.setdefault(mat, len(self.slots)), uv))

    def skin(self, mat, bottom, top, caps=True):
        # CCW cross section, looking back along the sweep direction.
        if caps:
            self.face(mat, bottom[::-1])
            self.face(mat, top)
        for i in range(len(top)):
            j = (i+1) % len(top)
            self.face(mat, [bottom[i], bottom[j], top[j], top[i]])

    def box(self, mat, x0, x1, y0, y1, z0, z1, bevel=0):
        if min(x1-x0, y1-y0, z1-z0) < .0005:
            raise ValueError((self.name, (x0, x1, y0, y1, z0, z1)))
        r = min(bevel, .38*(x1-x0), .38*(y1-y0))
        if r:
            plan = [(x0+r,y0), (x1-r,y0), (x1,y0+r), (x1,y1-r),
                    (x1-r,y1), (x0+r,y1), (x0,y1-r), (x0,y0+r)]
        else:
            plan = [(x0,y0), (x1,y0), (x1,y1), (x0,y1)]
        self.skin(mat, [(x,y,z0) for x,y in plan], [(x,y,z1) for x,y in plan])

    def rod(self, mat, a, b, radius, count=5, caps=False):
        # Typically a tube ends inside a chord or a gusset. Cap exposed ends only.
        n = (Vector(b) - Vector(a)).normalized()
        s = n.cross(Vector((0,0,1) if abs(n.z)<.93 else (0,1,0))).normalized() * radius
        t = n.cross(s)
        ring = [s*cos(tau*i/count) + t*sin(tau*i/count) for i in range(count)]
        self.skin(mat, [Vector(a)+p for p in ring], [Vector(b)+p for p in ring], caps)

    def finish(self):
        if not self.loops:
            return
        mesh = bpy.data.meshes.new(self.name)
        pos = list(self.indices)
        mesh.from_pydata(pos, [], self.loops)
        mesh.update()
        if mesh.validate(verbose=True):
            raise ValueError(self.name)
        for mat in self.slots:
            mesh.materials.append(palette(mat))
        texcoords = mesh.uv_layers.new(name="UV0")
        data = []
        for poly, ids, (slot, uv) in zip(mesh.polygons, self.loops, self.attrs):
            poly.material_index = slot
            if uv is None:
                # Metre mapping. Keep ceramic modules aligned across every pier and floor.
                dominant = max(range(3), key=lambda d: abs(poly.normal[d]))
                u, v = [d for d in range(3) if d != dominant]
                scale = 1.60 if mesh.materials[slot].name in ('FCX_SportTile','FCX_SportRed') else 2.4
                uv = [(pos[i][u]/scale+.001, pos[i][v]/2.4+.001) for i in ids]
            for pair in uv:
                data.extend(pair)
        texcoords.data.foreach_set("uv", data)
        obj = bpy.data.objects.new(self.name, mesh)
        self.group.objects.link(obj)
        obj['export'] = self.lod
        return obj


def letters(part):
    """Only the lettering geometry is saved, never the font file."""
    font_path = Path(os.environ.get('WINDIR', 'C:/Windows')) / 'Fonts' / 'simhei.ttf'
    curve = bpy.data.curves.new("Letter outlines", "FONT")
    curve.body = '体育馆'
    curve.font = bpy.data.fonts.load(str(font_path))
    curve.space_character = 1.46
    curve.align_x, curve.align_y = 'CENTER', 'CENTER'
    curve.extrude, curve.resolution_u = .023, 3
    obj = bpy.data.objects.new('Temporary outlines', curve)
    bpy.context.scene.collection.objects.link(obj)
    baked = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = baked.to_mesh()
    mesh.calc_loop_triangles()
    xs, ys, _ = zip(*(v.co for v in mesh.vertices))
    s = .724 / (max(ys)-min(ys))
    cx, cy = .5*(min(xs)+max(xs)), .5*(min(ys)+max(ys))
    pts = [((v.co.x-cx)*s, -26.993-v.co.z*s, 3.865+(v.co.y-cy)*s) for v in mesh.vertices]
    for tri in mesh.loop_triangles:
        if tri.area > 1e-8:
            part.face('SignIvory', [pts[i] for i in tri.vertices])
    baked.to_mesh_clear()
    font = curve.font
    bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.curves.remove(curve)
    bpy.data.fonts.remove(font)
